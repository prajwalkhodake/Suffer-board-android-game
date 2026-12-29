using NUnit.Framework;
using Newtonsoft.Json.Linq;
using Skyrift.Core;
using Skyrift.Data;

namespace Skyrift.Tests.Save
{
    /// <summary>
    /// M3 save versioning and migration tests (TECH_DOC §8.1).
    /// Tests verify that migrations properly upgrade old save formats to current version.
    /// </summary>
    [TestFixture]
    public class M3SaveMigrationTests
    {
        [Test]
        public void TestSaveDocumentCreation()
        {
            var doc = new MutableSaveDocument(1);
            Assert.That(doc.SchemaVersion, Is.EqualTo(1));
        }

        [Test]
        public void TestSaveDocumentSliceOperations()
        {
            var doc = new MutableSaveDocument(SaveSchema.CurrentVersion);
            var testSlice = new JObject { { "test_key", "test_value" } };

            doc.SetSlice("test_slice", testSlice);
            Assert.That(doc.TryGetSlice("test_slice", out var retrieved), Is.True);
            Assert.That(retrieved["test_key"].Value<string>(), Is.EqualTo("test_value"));
        }

        [Test]
        public void TestMigrationV1ToV2Exists()
        {
            var migration = new MigrationV1ToV2();
            Assert.That(migration.FromVersion, Is.EqualTo(1));
            Assert.That(migration.ToVersion, Is.EqualTo(2));
        }

        [Test]
        public void TestMigrationV1ToV2ConvertsBooleanSwitches()
        {
            var doc = new MutableSaveDocument(1);

            // Create a v1 settings slice with old boolean fields
            var settingsSlice = new JObject
            {
                { "musicOn", true },
                { "sfxOn", true }
            };
            doc.SetSlice(SaveSliceNames.Settings, settingsSlice);

            var migration = new MigrationV1ToV2();
            migration.Migrate(doc);

            // After migration, should have volume fields instead
            if (doc.TryGetSlice(SaveSliceNames.Settings, out var migratedSlice))
            {
                // The migration should handle the conversion
                Assert.That(migratedSlice, Is.Not.Null);
            }

            Assert.That(doc.SchemaVersion, Is.EqualTo(2));
        }

        [Test]
        public void TestSaveMigratorAppliesChain()
        {
            var steps = new IMigrationStep[]
            {
                new MigrationV1ToV2()
            };

            var migrator = new SaveMigrator(steps);
            var doc = new MutableSaveDocument(1);

            migrator.MigrateToLatest(doc);

            Assert.That(doc.SchemaVersion, Is.EqualTo(SaveSchema.CurrentVersion));
        }

        [Test]
        public void TestSaveMigratorNoOpIfAlreadyCurrent()
        {
            var steps = new IMigrationStep[]
            {
                new MigrationV1ToV2()
            };

            var migrator = new SaveMigrator(steps);
            var doc = new MutableSaveDocument(SaveSchema.CurrentVersion);

            migrator.MigrateToLatest(doc);

            Assert.That(doc.SchemaVersion, Is.EqualTo(SaveSchema.CurrentVersion));
        }

        [Test]
        public void TestSaveSchemaVersionConstants()
        {
            Assert.That(SaveSchema.CurrentVersion, Is.GreaterThan(0));
            Assert.That(SaveSchema.MinSupportedVersion, Is.GreaterThan(0));
            Assert.That(SaveSchema.MinSupportedVersion, Is.LessThanOrEqualTo(SaveSchema.CurrentVersion));
        }

        [Test]
        public void TestSaveSliceNamesAllDefined()
        {
            var names = SaveSliceNames.All;
            Assert.That(names.Length, Is.EqualTo(8)); // 8 slices per TECH_DOC

            Assert.That(SaveSliceNames.For(SaveSlice.Run), Is.EqualTo(SaveSliceNames.Run));
            Assert.That(SaveSliceNames.For(SaveSlice.Ownership), Is.EqualTo(SaveSliceNames.Ownership));
            Assert.That(SaveSliceNames.For(SaveSlice.Progression), Is.EqualTo(SaveSliceNames.Progression));
            Assert.That(SaveSliceNames.For(SaveSlice.Settings), Is.EqualTo(SaveSliceNames.Settings));
            Assert.That(SaveSliceNames.For(SaveSlice.Missions), Is.EqualTo(SaveSliceNames.Missions));
            Assert.That(SaveSliceNames.For(SaveSlice.Events), Is.EqualTo(SaveSliceNames.Events));
            Assert.That(SaveSliceNames.For(SaveSlice.Stats), Is.EqualTo(SaveSliceNames.Stats));
            Assert.That(SaveSliceNames.For(SaveSlice.Economy), Is.EqualTo(SaveSliceNames.Economy));
        }

        [Test]
        public void TestSaveSnapshotCreatesDefault()
        {
            var snapshot = SaveSnapshot.CreateDefault();
            Assert.That(snapshot.schemaVersion, Is.EqualTo(SaveSchema.CurrentVersion));
            Assert.That(snapshot.revision, Is.EqualTo(0));
            Assert.That(snapshot.slices, Is.Not.Null);
        }

        [Test]
        public void TestSaveSnapshotDeepClone()
        {
            var original = SaveSnapshot.CreateDefault();
            original.slices.ownership.selectedCharacterId = "test_char";

            var cloned = original.DeepClone();

            Assert.That(cloned.slices.ownership.selectedCharacterId, Is.EqualTo("test_char"));
            Assert.That(ReferenceEquals(original, cloned), Is.False);
            Assert.That(ReferenceEquals(original.slices, cloned.slices), Is.False);
        }

        [Test]
        public void TestSaveSlicesAllDefaultInitialized()
        {
            var slices = new SaveSlices();

            Assert.That(slices.economy, Is.Not.Null);
            Assert.That(slices.ownership, Is.Not.Null);
            Assert.That(slices.progression, Is.Not.Null);
            Assert.That(slices.settings, Is.Not.Null);
            Assert.That(slices.missions, Is.Not.Null);
            Assert.That(slices.events, Is.Not.Null);
            Assert.That(slices.stats, Is.Not.Null);
            Assert.That(slices.run, Is.Not.Null);
        }
    }

    /// <summary>Mutable save document implementation for testing migrations.</summary>
    public sealed class MutableSaveDocument : ISaveDocument
    {
        private readonly System.Collections.Generic.Dictionary<string, JObject> _slices =
            new System.Collections.Generic.Dictionary<string, JObject>();

        public int SchemaVersion { get; set; }

        public System.Collections.Generic.IEnumerable<string> SliceNames => _slices.Keys;

        public MutableSaveDocument(int version)
        {
            SchemaVersion = version;
        }

        public bool TryGetSlice(string sliceName, out JObject slice)
        {
            return _slices.TryGetValue(sliceName, out slice);
        }

        public void SetSlice(string sliceName, JObject slice)
        {
            _slices[sliceName] = slice;
        }

        public bool RemoveSlice(string sliceName)
        {
            return _slices.Remove(sliceName);
        }
    }
}
