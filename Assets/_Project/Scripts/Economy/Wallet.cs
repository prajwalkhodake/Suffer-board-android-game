using System;
using System.Collections.Generic;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Events;
using Skyrift.Core.Time;
using Skyrift.Data;

namespace Skyrift.Economy
{
    /// <summary>
    /// Dictionary-backed wallet with a complete in-memory audit ledger (TECH_DOC §4.13). Spends and
    /// grants are synchronous and deterministic; persistence reacts to the events and ledger cursor.
    /// </summary>
    public sealed class Wallet : IWallet
    {
        private readonly Dictionary<string, long> _balances = new Dictionary<string, long>(8, StringComparer.Ordinal);
        private readonly List<CurrencyBalance> _snapshot = new List<CurrencyBalance>(8);
        private readonly List<LedgerEntry> _ledger = new List<LedgerEntry>(64);

        private readonly IEventBus _bus;
        private readonly IClock _clock;
        private readonly ILog _log;

        private long _cursor;
        private bool _snapshotDirty = true;

        public IReadOnlyList<LedgerEntry> Ledger => _ledger;
        public long LedgerCursor => _cursor;
        public event Action<CurrencyChangedEvent> Changed;

        public Wallet(IEventBus bus = null, IClock clock = null, ILog log = null)
        {
            _bus = bus;
            _clock = clock;
            _log = log;
        }

        public long Get(string currencyId)
        {
            if (string.IsNullOrEmpty(currencyId)) return 0L;
            return _balances.TryGetValue(currencyId, out long amount) ? amount : 0L;
        }

        public bool TrySpend(string currencyId, long amount, SpendReason reason, out TransactionId tx)
        {
            tx = TransactionId.None;
            if (string.IsNullOrEmpty(currencyId) || amount <= 0) return false;

            long balance = Get(currencyId);
            if (balance < amount) return false;

            long after = balance - amount;
            _balances[currencyId] = after;
            _snapshotDirty = true;

            _cursor++;
            tx = new TransactionId(_cursor);
            var entry = new LedgerEntry(tx, currencyId, -amount, after, false, reason, GrantReason.Unknown, NowTicks());
            _ledger.Add(entry);

            Publish(new CurrencyChangedEvent(currencyId, -amount, after, reason, GrantReason.Unknown));
            return true;
        }

        public TransactionId Grant(string currencyId, long amount, GrantReason reason)
        {
            if (string.IsNullOrEmpty(currencyId) || amount <= 0) return TransactionId.None;

            long after = Get(currencyId) + amount;
            _balances[currencyId] = after;
            _snapshotDirty = true;

            _cursor++;
            var tx = new TransactionId(_cursor);
            var entry = new LedgerEntry(tx, currencyId, amount, after, true, SpendReason.Unknown, reason, NowTicks());
            _ledger.Add(entry);

            Publish(new CurrencyChangedEvent(currencyId, amount, after, SpendReason.Unknown, reason));
            return tx;
        }

        public IReadOnlyList<CurrencyBalance> Snapshot()
        {
            if (!_snapshotDirty) return _snapshot;

            _snapshot.Clear();
            foreach (KeyValuePair<string, long> pair in _balances)
                _snapshot.Add(new CurrencyBalance(pair.Key, pair.Value));

            // Stable order makes saves reproducible regardless of dictionary insertion history.
            _snapshot.Sort((a, b) => string.CompareOrdinal(a.CurrencyId, b.CurrencyId));
            _snapshotDirty = false;
            return _snapshot;
        }

        public void Restore(IEnumerable<CurrencyAmount> balances, long ledgerCursor)
        {
            _balances.Clear();
            if (balances != null)
            {
                foreach (CurrencyAmount row in balances)
                {
                    if (row.amount <= 0 || string.IsNullOrEmpty(row.currencyId)) continue;
                    _balances[row.currencyId] = row.amount;
                }
            }

            _cursor = ledgerCursor < 0 ? 0 : ledgerCursor;
            _snapshotDirty = true;
        }

        private void Publish(CurrencyChangedEvent evt)
        {
            _bus?.Publish(evt);
            try
            {
                Changed?.Invoke(evt);
            }
            catch (Exception e)
            {
                _log?.Error(LogChannel.Economy, $"Wallet Changed handler threw: {e.GetType().Name}: {e.Message}");
            }
        }

        private long NowTicks()
        {
            return _clock != null ? (long)_clock.NowUtcTicks : DateTime.UtcNow.Ticks;
        }
    }
}
