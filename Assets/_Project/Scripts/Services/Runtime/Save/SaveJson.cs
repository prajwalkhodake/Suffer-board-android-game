using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skyrift.Data;

namespace Skyrift.Services.Save
{
    /// <summary>
    /// Canonical JSON and hashing helpers for save files (TECH_DOC §8.1: checksum = SHA-256 over canonical
    /// JSON with sorted keys). Determinism here is what makes a checksum comparable across devices and
    /// across a save/load round-trip.
    /// </summary>
    public static class SaveJson
    {
        public static string Canonicalize(JToken token)
        {
            if (token == null) return "null";

            switch (token.Type)
            {
                case JTokenType.Object:
                {
                    var obj = (JObject)token;
                    var sorted = new JObject();
                    foreach (JProperty property in obj.Properties().OrderBy(p => p.Name, StringComparer.Ordinal))
                        sorted.Add(property.Name, SortToken(property.Value));
                    return sorted.ToString(Formatting.None);
                }
                case JTokenType.Array:
                {
                    var arr = (JArray)token;
                    var sorted = new JArray();
                    for (int i = 0; i < arr.Count; i++) sorted.Add(SortToken(arr[i]));
                    return sorted.ToString(Formatting.None);
                }
                default:
                    return token.ToString(Formatting.None);
            }
        }

        private static JToken SortToken(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Object:
                {
                    var sorted = new JObject();
                    foreach (JProperty property in ((JObject)token).Properties().OrderBy(p => p.Name, StringComparer.Ordinal))
                        sorted.Add(property.Name, SortToken(property.Value));
                    return sorted;
                }
                case JTokenType.Array:
                {
                    var sorted = new JArray();
                    foreach (JToken child in (JArray)token) sorted.Add(SortToken(child));
                    return sorted;
                }
                default:
                    return token.DeepClone();
            }
        }

        public static string Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                return ToHex(hash);
            }
        }

        public static string ToHex(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return string.Empty;
            var sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++) sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        public static bool TryParseObject(string json, out JObject obj)
        {
            obj = null;
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                obj = JObject.Parse(json);
                return obj != null;
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }

    /// <summary>Mutable JSON document handed to migration steps (TECH_DOC §4.15, §8.1).</summary>
    public sealed class SaveDocument : ISaveDocument
    {
        private readonly Dictionary<string, JObject> _slices = new Dictionary<string, JObject>(StringComparer.Ordinal);

        public int SchemaVersion { get; set; }

        public IReadOnlyDictionary<string, JObject> Slices => _slices;

        public SaveDocument(int schemaVersion)
        {
            SchemaVersion = schemaVersion;
        }

        public bool TryGetSlice(string sliceName, out JObject slice)
        {
            if (string.IsNullOrEmpty(sliceName))
            {
                slice = null;
                return false;
            }
            return _slices.TryGetValue(sliceName, out slice);
        }

        public void SetSlice(string sliceName, JObject slice)
        {
            if (string.IsNullOrEmpty(sliceName)) return;
            if (slice == null) _slices.Remove(sliceName);
            else _slices[sliceName] = slice;
        }

        public bool RemoveSlice(string sliceName)
        {
            return !string.IsNullOrEmpty(sliceName) && _slices.Remove(sliceName);
        }

        public IEnumerable<string> SliceNames => _slices.Keys;
    }

    /// <summary>Envelope-level data read from a save file before decryption.</summary>
    public sealed class SaveEnvelope
    {
        public int SchemaVersion;
        public long Revision;
        public long UpdatedAtUtcTicks;
        public string DeviceIdHash = string.Empty;
        public int EncVersion;
        public string Checksum = string.Empty;
        public Dictionary<string, string> EncryptedSlices = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Canonical checksum over everything except the checksum field itself.</summary>
        public string ComputeChecksum()
        {
            var payload = new JObject
            {
                ["format"] = SaveFileFormat.Envelope,
                ["schemaVersion"] = SchemaVersion,
                ["revision"] = Revision,
                ["updatedAtUtcTicks"] = UpdatedAtUtcTicks,
                ["deviceIdHash"] = DeviceIdHash ?? string.Empty,
                ["encVersion"] = EncVersion
            };
            var slices = new JObject();
            foreach (KeyValuePair<string, string> pair in EncryptedSlices.OrderBy(p => p.Key, StringComparer.Ordinal))
                slices[pair.Key] = pair.Value;
            payload["slices"] = slices;
            return SaveJson.Sha256Hex(SaveJson.Canonicalize(payload));
        }

        public JObject ToJson()
        {
            Checksum = ComputeChecksum();
            var slices = new JObject();
            foreach (KeyValuePair<string, string> pair in EncryptedSlices.OrderBy(p => p.Key, StringComparer.Ordinal))
                slices[pair.Key] = pair.Value;

            return new JObject
            {
                ["format"] = SaveFileFormat.Envelope,
                ["schemaVersion"] = SchemaVersion,
                ["revision"] = Revision,
                ["updatedAtUtcTicks"] = UpdatedAtUtcTicks,
                ["deviceIdHash"] = DeviceIdHash ?? string.Empty,
                ["encVersion"] = EncVersion,
                ["slices"] = slices,
                ["checksum"] = Checksum
            };
        }

        public static bool TryParse(string json, out SaveEnvelope envelope, out string error)
        {
            envelope = null;
            error = null;

            if (!SaveJson.TryParseObject(json, out JObject root))
            {
                error = "unparseable_json";
                return false;
            }

            if ((string)root["format"] != SaveFileFormat.Envelope)
            {
                error = "unknown_format";
                return false;
            }

            var parsed = new SaveEnvelope
            {
                SchemaVersion = root.Value<int?>("schemaVersion") ?? 0,
                Revision = root.Value<long?>("revision") ?? 0L,
                UpdatedAtUtcTicks = root.Value<long?>("updatedAtUtcTicks") ?? 0L,
                DeviceIdHash = root.Value<string>("deviceIdHash") ?? string.Empty,
                EncVersion = root.Value<int?>("encVersion") ?? 0,
                Checksum = root.Value<string>("checksum") ?? string.Empty
            };

            if (root["slices"] is JObject slices)
            {
                foreach (JProperty property in slices.Properties())
                {
                    if (property.Value.Type == JTokenType.String)
                        parsed.EncryptedSlices[property.Name] = property.Value.Value<string>();
                }
            }

            if (parsed.SchemaVersion <= 0)
            {
                error = "invalid_schema_version";
                return false;
            }

            string expected = parsed.ComputeChecksum();
            if (!string.Equals(expected, parsed.Checksum, StringComparison.Ordinal))
            {
                error = "checksum_mismatch";
                return false;
            }

            envelope = parsed;
            return true;
        }
    }

    public static class SaveFileFormat
    {
        public const string Envelope = "skyrift.save/2";
        public const string FileName = "save.json";
        public const string BackupFileName = "save.bak";
        public const string TempFileName = "save.tmp";
    }

    /// <summary>
    /// AES-256-GCM slice protection (TECH_DOC §8.1). Wire layout: 12-byte nonce || 16-byte tag || ciphertext.
    /// The key is derived from the device-stable identifier, the app secret and <see cref="EncVersion"/> so a
    /// key rotation is a version bump plus a migration rather than a data loss.
    /// </summary>
    public sealed class AesGcmSaveEncryption : ISaveEncryptionProvider
    {
        private const int NonceBytes = 12;
        private const int TagBytes = 16;
        private const int KeyBytes = 32;

        private readonly byte[] _key;

        public int EncVersion { get; }

        /// <summary>Production provider: device-stable identifier + app secret, versioned by <paramref name="encVersion"/>.</summary>
        public static AesGcmSaveEncryption ForDevice(string deviceIdHash, int encVersion = 1)
        {
            string material = $"skyrift.save|{(deviceIdHash ?? string.Empty)}|{ApplicationSecret}|v{encVersion}";
            using (SHA256 sha = SHA256.Create())
            {
                byte[] key = sha.ComputeHash(Encoding.UTF8.GetBytes(material));
                return new AesGcmSaveEncryption(key, encVersion);
            }
        }

        /// <summary>Test/rotation seam: derive a key from an explicit passphrase.</summary>
        public AesGcmSaveEncryption(string passphrase, int encVersion = 1)
        {
            using (SHA256 sha = SHA256.Create())
                _key = sha.ComputeHash(Encoding.UTF8.GetBytes(passphrase ?? string.Empty));
            EncVersion = encVersion;
        }

        public AesGcmSaveEncryption(byte[] key, int encVersion)
        {
            if (key == null || key.Length != KeyBytes) throw new ArgumentException("AES-256 requires a 32-byte key.", nameof(key));
            _key = key;
            EncVersion = encVersion;
        }

        /// <summary>
        /// App-side salt. Not a substitute for device protection (that is the OS keystore's job in M5), but
        /// it keeps a copied save file from being decrypted by an unrelated app that guesses the format.
        /// </summary>
        private const string ApplicationSecret = "skyrift.m3.local-save.v1";

        public byte[] Protect(byte[] plain)
        {
            if (plain == null) throw new ArgumentNullException(nameof(plain));

            byte[] output = new byte[NonceBytes + TagBytes + plain.Length];
            byte[] nonce = output;                 // first 12 bytes
            byte[] tag = new byte[TagBytes];
            byte[] cipher = new byte[plain.Length];

            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(nonce, 0, NonceBytes);

            using (var aes = new AesGcm(_key))
            {
                aes.Encrypt(
                    new ReadOnlySpan<byte>(nonce, 0, NonceBytes),
                    new ReadOnlySpan<byte>(plain),
                    new Span<byte>(cipher),
                    new Span<byte>(tag, 0, TagBytes));
            }

            Buffer.BlockCopy(tag, 0, output, NonceBytes, TagBytes);
            Buffer.BlockCopy(cipher, 0, output, NonceBytes + TagBytes, cipher.Length);
            return output;
        }

        public bool TryUnprotect(byte[] data, out byte[] plain)
        {
            plain = null;
            if (data == null || data.Length < NonceBytes + TagBytes) return false;

            int cipherLength = data.Length - NonceBytes - TagBytes;
            byte[] output = new byte[cipherLength];
            try
            {
                using (var aes = new AesGcm(_key))
                {
                    aes.Decrypt(
                        new ReadOnlySpan<byte>(data, 0, NonceBytes),
                        new ReadOnlySpan<byte>(data, NonceBytes, TagBytes),
                        new ReadOnlySpan<byte>(data, NonceBytes + TagBytes, cipherLength),
                        new Span<byte>(output));
                }
                plain = output;
                return true;
            }
            catch (CryptographicException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}
