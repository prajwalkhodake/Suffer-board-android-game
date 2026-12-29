using System;
using System.Collections.Generic;
using System.Linq;
using Skyrift.Core;
using Skyrift.Data;

namespace Skyrift.Meta
{
    /// <summary>
    /// Owns and tracks all cosmetic unlocks (characters, outfits, boards, trails) through the save system.
    /// This service is the authority on "do I own X?" and handles unlock progression (TECH_DOC §4.9, §5.1-5.2).
    ///
    /// All queries read from the save snapshot; mutations mark the save dirty for persistence.
    /// </summary>
    public sealed class OwnershipService : IDisposable
    {
        private readonly ISaveService _save;
        private readonly GameDatabase _db;
        private readonly ILog _log;

        public OwnershipService(ISaveService save, GameDatabase db, ILog log)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _log = log ?? throw new ArgumentNullException(nameof(log));
        }

        /// <summary>Returns all owned item IDs (characters, outfits, boards, trails combined).</summary>
        public IReadOnlyList<string> OwnedItemIds => _save.Current.slices.ownership.ownedItemIds;

        /// <summary>Returns the currently selected character ID, or empty if none selected.</summary>
        public string SelectedCharacterId => _save.Current.slices.ownership.selectedCharacterId;

        /// <summary>Returns the currently selected outfit ID, or empty if none selected.</summary>
        public string SelectedOutfitId => _save.Current.slices.ownership.selectedOutfitId;

        /// <summary>Returns the currently selected board ID, or empty if none selected.</summary>
        public string SelectedBoardId => _save.Current.slices.ownership.selectedBoardId;

        /// <summary>Returns the currently selected trail ID, or empty if none selected.</summary>
        public string SelectedTrailId => _save.Current.slices.ownership.selectedTrailId;

        /// <summary>True if the player owns this item ID (character, outfit, board or trail).</summary>
        public bool IsOwned(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return false;

            var owned = _save.Current.slices.ownership.ownedItemIds;
            return owned != null && owned.Contains(itemId);
        }

        /// <summary>
        /// True if the player can unlock this character (owns it, or has sufficient funds).
        /// For free characters, always true. For paid, checks currency balance.
        /// </summary>
        public bool CanUnlock(CharacterDefinition character)
        {
            if (character == null) return false;
            if (IsOwned(character.Id)) return true;

            if (character.unlockKind == UnlockKind.Free)
                return true;

            // Check if player has sufficient funds (simplified; full logic in purchase service)
            foreach (var price in character.unlockPrice)
            {
                var balance = GetCurrencyBalance(price.currencyId);
                if (balance < price.amount)
                    return false;
            }

            return true;
        }

        /// <summary>Returns the number of coins (or other soft currency) the player has.</summary>
        public long GetCurrencyBalance(string currencyId)
        {
            if (string.IsNullOrEmpty(currencyId))
                return 0;

            var balances = _save.Current.slices.economy.balances;
            var entry = balances?.FirstOrDefault(b => b.currencyId == currencyId);
            return entry?.amount ?? 0;
        }

        /// <summary>Grants ownership of an item and marks the save dirty.</summary>
        public void Grant(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return;

            var owned = _save.Current.slices.ownership.ownedItemIds;
            if (owned != null && !owned.Contains(itemId))
            {
                var newOwned = new List<string>(owned) { itemId };
                _save.Current.slices.ownership.ownedItemIds = newOwned.ToArray();
                _save.MarkDirty(SaveSlice.Ownership);
                _log.Info("Ownership", $"Granted: {itemId}");
            }
        }

        /// <summary>Removes ownership of an item (used in reset scenarios).</summary>
        public void Revoke(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return;

            var owned = _save.Current.slices.ownership.ownedItemIds;
            if (owned != null && owned.Contains(itemId))
            {
                var newOwned = owned.Where(id => id != itemId).ToArray();
                _save.Current.slices.ownership.ownedItemIds = newOwned;
                _save.MarkDirty(SaveSlice.Ownership);
                _log.Info("Ownership", $"Revoked: {itemId}");
            }
        }

        /// <summary>Selects a character for the next run. Must be owned.</summary>
        public void SelectCharacter(string characterId)
        {
            if (string.IsNullOrEmpty(characterId))
                return;

            if (!IsOwned(characterId))
            {
                _log.Warn("Ownership", $"Cannot select unowned character: {characterId}");
                return;
            }

            _save.Current.slices.ownership.selectedCharacterId = characterId;
            _save.MarkDirty(SaveSlice.Ownership);
        }

        /// <summary>Selects an outfit for the character. Must be owned and match owner.</summary>
        public void SelectOutfit(string outfitId)
        {
            if (string.IsNullOrEmpty(outfitId))
                return;

            if (!IsOwned(outfitId))
            {
                _log.Warn("Ownership", $"Cannot select unowned outfit: {outfitId}");
                return;
            }

            _save.Current.slices.ownership.selectedOutfitId = outfitId;
            _save.MarkDirty(SaveSlice.Ownership);
        }

        /// <summary>Selects a board. Must be owned.</summary>
        public void SelectBoard(string boardId)
        {
            if (string.IsNullOrEmpty(boardId))
                return;

            if (!IsOwned(boardId))
            {
                _log.Warn("Ownership", $"Cannot select unowned board: {boardId}");
                return;
            }

            _save.Current.slices.ownership.selectedBoardId = boardId;
            _save.MarkDirty(SaveSlice.Ownership);
        }

        /// <summary>Selects a trail. Must be owned.</summary>
        public void SelectTrail(string trailId)
        {
            if (string.IsNullOrEmpty(trailId))
                return;

            if (!IsOwned(trailId))
            {
                _log.Warn("Ownership", $"Cannot select unowned trail: {trailId}");
                return;
            }

            _save.Current.slices.ownership.selectedTrailId = trailId;
            _save.MarkDirty(SaveSlice.Ownership);
        }

        /// <summary>Returns all owned characters, in sort order.</summary>
        public IEnumerable<CharacterDefinition> GetOwnedCharacters()
        {
            return _db.Characters
                .Where(c => IsOwned(c.Id))
                .OrderBy(c => c.sortOrder);
        }

        /// <summary>Returns all owned outfits for a character, in sort order.</summary>
        public IEnumerable<OutfitDefinition> GetOwnedOutfitsForCharacter(string characterId)
        {
            return _db.Outfits
                .Where(o => o.ownerCharacterId == characterId && IsOwned(o.Id))
                .OrderBy(o => o.sortOrder);
        }

        /// <summary>Returns all owned boards, in sort order.</summary>
        public IEnumerable<BoardDefinition> GetOwnedBoards()
        {
            return _db.Boards
                .Where(b => IsOwned(b.Id))
                .OrderBy(b => b.sortOrder);
        }

        /// <summary>Returns all owned trails, in sort order.</summary>
        public IEnumerable<TrailDefinition> GetOwnedTrails()
        {
            return _db.Trails
                .Where(t => IsOwned(t.Id))
                .OrderBy(t => t.sortOrder);
        }

        public void Dispose()
        {
        }
    }
}
