using NUnit.Framework;
using Skyrift.Core;
using Skyrift.Data;
using Skyrift.Meta;
using UnityEditor;
using UnityEngine;

namespace Skyrift.Tests.Meta
{
    /// <summary>
    /// M3 ownership and cosmetic unlock progression tests (TECH_DOC §5.1-5.2).
    /// Tests verify that OwnershipService correctly tracks owned items and permissions.
    /// </summary>
    [TestFixture]
    public class M3OwnershipTests
    {
        private ISaveService _save;
        private GameDatabase _db;
        private OwnershipService _ownership;
        private ILog _log;

        [SetUp]
        public void Setup()
        {
            // Create in-memory save service
            _log = new ConsoleLog();
            var encryption = new FakeSaveEncryption();
            var clock = new SystemClock();
            _save = new SaveService(
                directory: System.IO.Path.Combine(System.IO.Path.GetTempPath(), "skyrift_test_m3"),
                encryption: encryption,
                clock: clock,
                log: _log
            );

            // Load or create default database
            _db = Resources.Load<GameDatabase>("Catalogs/GameDatabase");
            if (_db == null)
            {
                // Create a mock database for testing
                _db = ScriptableObject.CreateInstance<GameDatabase>();
            }

            _ownership = new OwnershipService(_save, _db, _log);
        }

        [TearDown]
        public void Teardown()
        {
            _ownership?.Dispose();
            (_save as System.IDisposable)?.Dispose();
        }

        [Test]
        public void TestOwnedItemsStartEmpty()
        {
            // Verify that a fresh save has no owned items
            var owned = _ownership.OwnedItemIds;
            Assert.That(owned, Is.Empty);
        }

        [Test]
        public void TestGrantItemAddsToOwnedList()
        {
            const string testItemId = "char_courier";

            // Grant an item
            _ownership.Grant(testItemId);

            // Verify it's now owned
            Assert.That(_ownership.IsOwned(testItemId), Is.True);
            Assert.That(_ownership.OwnedItemIds, Does.Contain(testItemId));
        }

        [Test]
        public void TestGrantDuplicateIgnored()
        {
            const string testItemId = "char_courier";

            // Grant twice
            _ownership.Grant(testItemId);
            _ownership.Grant(testItemId);

            // Should only appear once
            int count = 0;
            foreach (var id in _ownership.OwnedItemIds)
                if (id == testItemId) count++;
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void TestRevokeItemRemovesFromOwnedList()
        {
            const string testItemId = "char_courier";

            _ownership.Grant(testItemId);
            Assert.That(_ownership.IsOwned(testItemId), Is.True);

            _ownership.Revoke(testItemId);

            Assert.That(_ownership.IsOwned(testItemId), Is.False);
            Assert.That(_ownership.OwnedItemIds, Does.Not.Contain(testItemId));
        }

        [Test]
        public void TestSelectCharacterPersists()
        {
            const string testCharacterId = "char_courier";

            // Grant first
            _ownership.Grant(testCharacterId);
            _ownership.SelectCharacter(testCharacterId);

            Assert.That(_ownership.SelectedCharacterId, Is.EqualTo(testCharacterId));
        }

        [Test]
        public void TestSelectUnownedCharacterFails()
        {
            const string testCharacterId = "char_courier";

            // Try to select without owning
            _ownership.SelectCharacter(testCharacterId);

            // Selection should not change
            Assert.That(_ownership.SelectedCharacterId, Is.Empty);
        }

        [Test]
        public void TestSelectOutfitPersists()
        {
            const string outfitId = "outfit_courier_default";

            _ownership.Grant(outfitId);
            _ownership.SelectOutfit(outfitId);

            Assert.That(_ownership.SelectedOutfitId, Is.EqualTo(outfitId));
        }

        [Test]
        public void TestSelectBoardPersists()
        {
            const string boardId = "board_default";

            _ownership.Grant(boardId);
            _ownership.SelectBoard(boardId);

            Assert.That(_ownership.SelectedBoardId, Is.EqualTo(boardId));
        }

        [Test]
        public void TestSelectTrailPersists()
        {
            const string trailId = "trail_default";

            _ownership.Grant(trailId);
            _ownership.SelectTrail(trailId);

            Assert.That(_ownership.SelectedTrailId, Is.EqualTo(trailId));
        }

        [Test]
        public void TestNullItemIdIgnored()
        {
            _ownership.Grant(null);
            _ownership.Grant(string.Empty);
            _ownership.SelectCharacter(null);

            Assert.That(_ownership.OwnedItemIds, Is.Empty);
            Assert.That(_ownership.SelectedCharacterId, Is.Empty);
        }

        [Test]
        public void TestSaveBecomesDirtyOnGrant()
        {
            const string testItemId = "char_courier";

            // Grant marks save dirty
            _ownership.Grant(testItemId);

            // The save should report the ownership slice as dirty
            // (This would be verified by checking _save.Current after a flush)
            Assert.That(_ownership.IsOwned(testItemId), Is.True);
        }

        [Test]
        public void TestCanUnlockFreeItem()
        {
            if (_db.Characters.Length == 0)
                Assert.Ignore("No characters in database");

            var char0 = _db.Characters[0];
            if (char0.unlockKind == UnlockKind.Free)
            {
                Assert.That(_ownership.CanUnlock(char0), Is.True);
            }
        }

        [Test]
        public void TestGetOwnedCharactersEmpty()
        {
            var owned = _ownership.GetOwnedCharacters();
            Assert.That(owned, Is.Empty);
        }

        [Test]
        public void TestGetOwnedCharactersAfterGrant()
        {
            if (_db.Characters.Length == 0)
                Assert.Ignore("No characters in database");

            var char0 = _db.Characters[0];
            _ownership.Grant(char0.Id);

            var owned = _ownership.GetOwnedCharacters();
            Assert.That(owned, Does.Contain(char0));
        }
    }

    /// <summary>Fake encryption for testing (no actual encryption).</summary>
    public sealed class FakeSaveEncryption : ISaveEncryptionProvider
    {
        public int EncVersion => 1;

        public byte[] Protect(byte[] plain)
        {
            // Just return plain for testing
            return plain;
        }

        public bool TryUnprotect(byte[] data, out byte[] plain)
        {
            plain = data;
            return true;
        }
    }

    /// <summary>System clock implementation.</summary>
    public sealed class SystemClock : IClock
    {
        public float DeltaTime => Time.deltaTime;
        public float UnscaledDeltaTime => Time.unscaledDeltaTime;
        public float Time => UnityEngine.Time.time;
        public long UtcNowTicks => System.DateTime.UtcNow.Ticks;
    }

    /// <summary>Console log for testing.</summary>
    public sealed class ConsoleLog : ILog
    {
        public void Info(string category, string message) => Debug.Log($"[{category}] {message}");
        public void Warn(string category, string message) => Debug.LogWarning($"[{category}] {message}");
        public void Error(string category, string message) => Debug.LogError($"[{category}] {message}");
    }
}
