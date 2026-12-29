using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Skyrift.Core;
using Skyrift.Data;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>
    /// File-backed cloud save mock (TECH_DOC §4.17). Stores the same snapshot JSON the Firestore adapter
    /// will store, behind the same pull/push/delete contract, so cloud conflict logic is testable offline.
    /// </summary>
    public sealed class LocalCloudSaveService : ICloudSaveService
    {
        private readonly string _directory;
        private readonly string _filePath;

        public bool IsAvailable { get; set; } = true;
        public string FilePath => _filePath;

        public LocalCloudSaveService(string directory)
        {
            _directory = string.IsNullOrEmpty(directory) ? throw new ArgumentException("Directory required.", nameof(directory)) : directory;
            _filePath = Path.Combine(_directory, "cloud_save.json");
        }

        public Task<Result<CloudSaveRecord>> PullAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result<CloudSaveRecord>.Fail(ErrorCodes.Cancelled));
            if (!IsAvailable) return Task.FromResult(Result<CloudSaveRecord>.Fail(ErrorCodes.NotAvailable, "Cloud save unavailable."));
            if (!File.Exists(_filePath)) return Task.FromResult(Result<CloudSaveRecord>.Fail(ErrorCodes.NotFound, "No cloud save."));

            try
            {
                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                SaveSnapshot snapshot = JsonConvert.DeserializeObject<SaveSnapshot>(json);
                if (snapshot == null) return Task.FromResult(Result<CloudSaveRecord>.Fail(ErrorCodes.NotFound, "Cloud save is empty."));

                var record = new CloudSaveRecord
                {
                    PayloadJson = json,
                    SchemaVersion = snapshot.schemaVersion,
                    Revision = snapshot.revision,
                    UpdatedAtUtcTicks = snapshot.updatedAtUtcTicks,
                    DeviceIdHash = snapshot.deviceIdHash
                };
                return Task.FromResult(Result<CloudSaveRecord>.Ok(record));
            }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException)
            {
                return Task.FromResult(Result<CloudSaveRecord>.Fail(ErrorCodes.SystemError, e.Message));
            }
        }

        public Task<Result> PushAsync(SaveSnapshot snapshot, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (!IsAvailable) return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "Cloud save unavailable."));
            if (snapshot == null) return Task.FromResult(Result.Fail(ErrorCodes.InvalidArgument));

            try
            {
                Directory.CreateDirectory(_directory);
                string json = JsonConvert.SerializeObject(snapshot, Formatting.None);
                string temp = _filePath + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(_filePath)) File.Delete(_filePath);
                File.Move(temp, _filePath);
                return Task.FromResult(Result.Ok());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Task.FromResult(Result.Fail(ErrorCodes.SystemError, e.Message));
            }
        }

        public Task<Result> DeleteAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (!IsAvailable) return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "Cloud save unavailable."));
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
                return Task.FromResult(Result.Ok());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return Task.FromResult(Result.Fail(ErrorCodes.SystemError, e.Message));
            }
        }
    }
}
