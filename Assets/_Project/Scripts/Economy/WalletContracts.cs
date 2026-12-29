using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Events;
using Skyrift.Data;

namespace Skyrift.Economy
{
    /// <summary>Monotonic ledger id (TECH_DOC §4.13). Every wallet mutation returns one.</summary>
    public readonly struct TransactionId : IEquatable<TransactionId>
    {
        public readonly long Value;

        public TransactionId(long value)
        {
            Value = value;
        }

        public static readonly TransactionId None = new TransactionId(0);
        public bool IsValid => Value > 0;
        public bool Equals(TransactionId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is TransactionId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString();
    }

    /// <summary>Immutable balance row for snapshots and save hydration.</summary>
    public readonly struct CurrencyBalance
    {
        public readonly string CurrencyId;
        public readonly long Amount;

        public CurrencyBalance(string currencyId, long amount)
        {
            CurrencyId = currencyId ?? string.Empty;
            Amount = amount;
        }
    }

    /// <summary>Audit row. The ledger is the support trail and the basis for save diffing (§4.13).</summary>
    public readonly struct LedgerEntry
    {
        public readonly TransactionId Transaction;
        public readonly string CurrencyId;
        public readonly long Delta;
        public readonly long BalanceAfter;
        public readonly bool IsGrant;
        public readonly SpendReason SpendReason;
        public readonly GrantReason GrantReason;
        public readonly long UtcTicks;

        public LedgerEntry(TransactionId transaction, string currencyId, long delta, long balanceAfter,
            bool isGrant, SpendReason spendReason, GrantReason grantReason, long utcTicks)
        {
            Transaction = transaction;
            CurrencyId = currencyId;
            Delta = delta;
            BalanceAfter = balanceAfter;
            IsGrant = isGrant;
            SpendReason = spendReason;
            GrantReason = grantReason;
            UtcTicks = utcTicks;
        }
    }

    /// <summary>
    /// The single writer of currency balances (TECH_DOC §4.13). Nothing else mutates currency directly.
    /// </summary>
    public interface IWallet
    {
        long Get(string currencyId);
        bool TrySpend(string currencyId, long amount, SpendReason reason, out TransactionId tx);
        TransactionId Grant(string currencyId, long amount, GrantReason reason);
        IReadOnlyList<CurrencyBalance> Snapshot();
        IReadOnlyList<LedgerEntry> Ledger { get; }

        /// <summary>Hydrates balances from a save without emitting gameplay grants (M3 save load).</summary>
        void Restore(IEnumerable<CurrencyAmount> balances, long ledgerCursor);
        long LedgerCursor { get; }
        event Action<CurrencyChangedEvent> Changed;
    }

    /// <summary>Every balance mutation, as an event. Balance is the post-mutation value.</summary>
    public readonly struct CurrencyChangedEvent : IGameEvent
    {
        public readonly string CurrencyId;
        public readonly long Delta;
        public readonly long Balance;
        public readonly SpendReason SpendReason;
        public readonly GrantReason GrantReason;

        public CurrencyChangedEvent(string currencyId, long delta, long balance, SpendReason spendReason,
            GrantReason grantReason)
        {
            CurrencyId = currencyId ?? string.Empty;
            Delta = delta;
            Balance = balance;
            SpendReason = spendReason;
            GrantReason = grantReason;
        }
    }

    /// <summary>A reward bundle was granted through the reward granter.</summary>
    public readonly struct RewardGrantedEvent : IGameEvent
    {
        public readonly string BundleId;
        public readonly string Source;
        public readonly int GrantCount;

        public RewardGrantedEvent(string bundleId, string source, int grantCount)
        {
            BundleId = bundleId ?? string.Empty;
            Source = source ?? string.Empty;
            GrantCount = grantCount;
        }
    }

    /// <summary>Published by the reward table resolver when a table is rolled.</summary>
    public readonly struct RewardTableRolledEvent : IGameEvent
    {
        public readonly string TableId;
        public readonly string EntryId;

        public RewardTableRolledEvent(string tableId, string entryId)
        {
            TableId = tableId ?? string.Empty;
            EntryId = entryId ?? string.Empty;
        }
    }

    /// <summary>Result of a store purchase (TECH_DOC §4.13).</summary>
    public readonly struct PurchaseReceipt
    {
        public readonly string ShopItemId;
        public readonly long TotalPrice;
        public readonly string CurrencyId;
        public readonly string TransactionReference;

        public PurchaseReceipt(string shopItemId, long totalPrice, string currencyId, string transactionReference)
        {
            ShopItemId = shopItemId ?? string.Empty;
            TotalPrice = totalPrice;
            CurrencyId = currencyId ?? string.Empty;
            TransactionReference = transactionReference ?? string.Empty;
        }
    }

    public enum PurchaseBlocker
    {
        None = 0,
        NotFound,
        NotEnoughCurrency,
        LimitReached,
        Unavailable,
        StoreDisabled,
        AlreadyOwned
    }

    public interface IShopService
    {
        bool IsPurchasable(string shopItemId, out PurchaseBlocker blocker);
        Task<Result<PurchaseReceipt>> PurchaseAsync(string shopItemId, System.Threading.CancellationToken ct);
    }
}
