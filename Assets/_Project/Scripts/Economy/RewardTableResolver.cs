using System;
using System.Collections.Generic;
using Skyrift.Core.Events;
using Skyrift.Core.Randomization;
using Skyrift.Data;

namespace Skyrift.Economy
{
    /// <summary>
    /// Weighted reward table resolver with guarantees, per-session caps and pity counters
    /// (TECH_DOC §5.9). All state is per session, so a new app launch resets caps and pity.
    /// </summary>
    public sealed class RewardTableResolver : IRewardTableResolver
    {
        private readonly IGameDatabase _database;
        private readonly IRewardGranter _granter;
        private readonly IEventBus _bus;
        private readonly Func<int> _playerLevel;

        private readonly Dictionary<string, int> _sessionCounts = new Dictionary<string, int>(16, StringComparer.Ordinal);
        private readonly Dictionary<string, int> _rollCounts = new Dictionary<string, int>(8, StringComparer.Ordinal);

        public RewardTableResolver(IGameDatabase database, IRewardGranter granter, IEventBus bus = null,
            Func<int> playerLevel = null)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _granter = granter ?? throw new ArgumentNullException(nameof(granter));
            _bus = bus;
            _playerLevel = playerLevel;
        }

        public RewardGrant[] RollAndGrant(string tableId, GrantReason reason, IRandomProvider random, out string bundleId)
        {
            bundleId = tableId;
            if (random == null || !_database.RewardTables.TryGet(tableId, out RewardTableDefinition table) || table == null)
                return Array.Empty<RewardGrant>();

            int level = _playerLevel != null ? _playerLevel() : 1;
            var rolledEntries = new List<RewardEntry>(6);

            // Pity first: a due forced entry takes the first weighted roll slot and resets its counter.
            // Every open advances the roll counter for this table, whether or not a rule forced an entry.
            RewardEntry forced = ResolveForcedEntry(table);
            if (forced != null) rolledEntries.Add(forced);

            int minRolls = MathfMax(1, table.rolls.x);
            int maxRolls = MathfMax(minRolls, table.rolls.y);
            int rolls = random.Range(minRolls, maxRolls + 1);
            int guard = 0;
            while (rolledEntries.Count < rolls && guard++ < 64)
            {
                RewardEntry picked = PickWeighted(table, level, random);
                if (picked == null) break;
                rolledEntries.Add(picked);
            }

            if (table.guaranteedEntryIds != null)
            {
                for (int i = 0; i < table.guaranteedEntryIds.Length; i++)
                {
                    if (TryFindEntry(table, table.guaranteedEntryIds[i], out RewardEntry guaranteed))
                        rolledEntries.Add(guaranteed);
                }
            }

            if (rolledEntries.Count == 0) return Array.Empty<RewardGrant>();

            var grants = new List<RewardGrant>(rolledEntries.Count * 2);
            for (int i = 0; i < rolledEntries.Count; i++)
            {
                RewardEntry entry = rolledEntries[i];

                // Every entry actually granted counts toward its maxPerSession, including forced and
                // guaranteed ones. Otherwise a guarantee or pity would bypass the cap the designer authored.
                IncrementSessionCount(table.Id.Value, entry.entryId);
                _bus?.Publish(new RewardTableRolledEvent(table.Id.Value, entry.entryId));
                RewardGrant[] entryGrants = _granter.GrantBundle(entry.bundle, reason);
                if (entryGrants != null) grants.AddRange(entryGrants);
            }

            if (grants.Count > 0) bundleId = table.Id.Value;
            return grants.ToArray();
        }

        public bool TryRollBundle(string tableId, IRandomProvider random, out string entryId, out RewardBundle bundle)
        {
            entryId = null;
            bundle = null;
            if (random == null || !_database.RewardTables.TryGet(tableId, out RewardTableDefinition table)) return false;

            // Preview/read-only path: does not advance pity, consume session caps or grant anything.
            int level = _playerLevel != null ? _playerLevel() : 1;
            RewardEntry entry = PickWeighted(table, level, random);
            if (entry == null) return false;

            entryId = entry.entryId;
            bundle = entry.bundle;
            return true;
        }

        private RewardEntry PickWeighted(RewardTableDefinition table, int playerLevel, IRandomProvider random)
        {
            float total = 0f;
            for (int i = 0; i < table.entries.Length; i++)
            {
                RewardEntry entry = table.entries[i];
                if (!IsEligible(table, entry, playerLevel)) continue;
                total += entry.weight;
            }

            if (total <= 0f) return null;

            float roll = random.Value01() * total;
            float accumulated = 0f;
            RewardEntry last = null;
            for (int i = 0; i < table.entries.Length; i++)
            {
                RewardEntry entry = table.entries[i];
                if (!IsEligible(table, entry, playerLevel)) continue;
                last = entry;
                accumulated += entry.weight;
                if (roll < accumulated) return entry;
            }

            return last;
        }

        private bool IsEligible(RewardTableDefinition table, RewardEntry entry, int playerLevel)
        {
            if (entry == null || entry.weight <= 0f || entry.bundle == null || !entry.bundle.HasContent) return false;
            if (entry.minPlayerLevel > 0 && playerLevel < entry.minPlayerLevel) return false;
            if (entry.maxPerSession > 0 && SessionCount(table.Id.Value, entry.entryId) >= entry.maxPerSession) return false;
            return true;
        }

        private RewardEntry ResolveForcedEntry(RewardTableDefinition table)
        {
            string tableKey = table.Id.Value;
            _rollCounts.TryGetValue(tableKey, out int rollsSoFar);

            RewardEntry forced = null;
            string forcedCounterTable = null;

            if (table.pityRules != null)
            {
                for (int i = 0; i < table.pityRules.Length; i++)
                {
                    PityRule rule = table.pityRules[i];
                    if (rule == null || string.IsNullOrEmpty(rule.forcedEntryId) || rule.threshold <= 0) continue;

                    // Empty tableId means "count this table's rolls". A rule may also watch another table's
                    // roll counter, which is how a box chain can pity across several tables.
                    string counterTable = string.IsNullOrEmpty(rule.tableId) ? tableKey : rule.tableId;
                    int counter = counterTable == tableKey
                        ? rollsSoFar
                        : (_rollCounts.TryGetValue(counterTable, out int other) ? other : 0);

                    if (counter + 1 < rule.threshold) continue;
                    if (!TryFindEntry(table, rule.forcedEntryId, out RewardEntry candidate) || candidate == null) continue;
                    if (forced != null) continue;   // first authored rule wins if several become due at once

                    forced = candidate;
                    forcedCounterTable = counterTable;
                }
            }

            // Advance/consume counters only after the decision so multiple rules see the same pre-roll state.
            if (forced != null)
            {
                _rollCounts[forcedCounterTable ?? tableKey] = 0;
                // Any own-table counter was reset; other counters are untouched.
                if ((forcedCounterTable ?? tableKey) != tableKey) _rollCounts[tableKey] = rollsSoFar + 1;
            }
            else
            {
                _rollCounts[tableKey] = rollsSoFar + 1;
            }

            return forced;
        }

        private int SessionCount(string tableId, string entryId)
        {
            return _sessionCounts.TryGetValue(tableId + "/" + entryId, out int count) ? count : 0;
        }

        private void IncrementSessionCount(string tableId, string entryId)
        {
            string key = tableId + "/" + entryId;
            _sessionCounts.TryGetValue(key, out int count);
            _sessionCounts[key] = count + 1;
        }

        private static bool TryFindEntry(RewardTableDefinition table, string entryId, out RewardEntry entry)
        {
            if (table.entries != null && !string.IsNullOrEmpty(entryId))
            {
                for (int i = 0; i < table.entries.Length; i++)
                {
                    if (table.entries[i] != null && table.entries[i].entryId == entryId)
                    {
                        entry = table.entries[i];
                        return true;
                    }
                }
            }

            entry = null;
            return false;
        }

        private static int MathfMax(int a, int b) => a > b ? a : b;
    }
}
