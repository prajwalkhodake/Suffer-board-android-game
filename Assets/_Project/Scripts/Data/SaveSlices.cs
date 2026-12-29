using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Skyrift.Data
{
    // ── Economy ──────────────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class PurchaseCountRow
    {
        public string itemId;
        public string dayKey;
        public int count;
        public int lifetime;
    }

    [Serializable]
    public sealed class PendingGrantRow
    {
        public string transactionId;
        public string shopItemId;
        public string productId;
    }

    /// <summary>Economy slice (TECH_DOC §5.15). Purchase counters and IAP idempotency live alongside balances.</summary>
    [Serializable]
    public sealed class EconomySlice
    {
        public CurrencyAmount[] balances = Array.Empty<CurrencyAmount>();
        public long ledgerCursor;
        public PurchaseCountRow[] purchaseCounts = Array.Empty<PurchaseCountRow>();
        public string[] grantedTransactions = Array.Empty<string>();
        public PendingGrantRow[] pendingGrants = Array.Empty<PendingGrantRow>();

    }

    // ── Ownership ────────────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class OwnershipSlice
    {
        public string[] ownedItemIds = Array.Empty<string>();
        public string selectedCharacterId = string.Empty;
        public string selectedBoardId = string.Empty;
        public string selectedOutfitId = string.Empty;
        public string selectedTrailId = string.Empty;
    }

    // ── Progression ──────────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class MissionSetSave
    {
        public MissionProgressSave[] progress = Array.Empty<MissionProgressSave>();
        public bool completed;
    }

    [Serializable]
    public sealed class MissionProgressSave
    {
        public string missionId = string.Empty;
        public long value;
        public bool completed;
    }

    [Serializable]
    public sealed class ProgressionSlice
    {
        public int playerLevel = 1;
        public double xp;
        public long highestScore;
        public Dictionary<string, MissionSetSave> missions = new Dictionary<string, MissionSetSave>();
        public Dictionary<string, int> powerUpLevels = new Dictionary<string, int>();
        public Dictionary<string, int> characterLevels = new Dictionary<string, int>();
        public bool tutorialCompleted;
    }

    // ── Settings ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Colorblind-safe palette variant (TECH_DOC §4.19).</summary>
    public enum ColorblindMode
    {
        Off = 0,
        Protanopia,
        Deuteranopia,
        Tritanopia
    }

    [Serializable]
    public sealed class SettingsSlice
    {
        public float musicVolume = 0.8f;
        public float sfxVolume = 0.8f;
        public int qualityTier;
        public string locale = "en";
        public bool haptics = true;
        public bool notifications;
        public bool reducedMotion;
        public ColorblindMode colorblindMode = ColorblindMode.Off;
        public bool analyticsConsent = true;
        public bool adsPersonalizationConsent = true;
    }

    // ── Stats ────────────────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class CrashCountRow
    {
        public string cause = string.Empty;
        public long count;
    }

    [Serializable]
    public sealed class StatsSlice
    {
        public long runsStarted;
        public long runsCompleted;
        public double totalDistance;
        public long totalCoins;
        public long totalKeys;
        public CrashCountRow[] crashesByCause = Array.Empty<CrashCountRow>();
        public long continuesUsed;
        public double playSeconds;
    }

    // ── Missions ─────────────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class MissionProgressRow
    {
        public string missionId = string.Empty;
        public long value;
        public bool completed;
    }

    [Serializable]
    public sealed class MissionsSlice
    {
        public string activeSetId = string.Empty;
        public MissionProgressRow[] progress = Array.Empty<MissionProgressRow>();
        public long lastRerollUtcTicks;
        public int completedSetCount;
    }

    // ── Events / daily ───────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class EventProgressRow
    {
        public string eventId = string.Empty;
        public long progress;
    }

    [Serializable]
    public sealed class EventsSlice
    {
        public string activeEventId = string.Empty;
        public EventProgressRow[] eventProgress = Array.Empty<EventProgressRow>();
        public string claimId = string.Empty;
        public int dailyStreak;
        public long lastClaimUtcTicks;
        public DailyRewardState dailyRewardState;
    }

    // ── Run ──────────────────────────────────────────────────────────────────────────────────────────

    [Serializable]
    public sealed class RunSlice
    {
        public bool inProgress;
        public uint seed;
        public float distanceAtCrash;
        public int continueCount;
    }

    // ── Snapshot ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>All eight slices, detached from encoding (TECH_DOC §5.15).</summary>
    [Serializable]
    public sealed class SaveSlices
    {
        public EconomySlice economy = new EconomySlice();
        public OwnershipSlice ownership = new OwnershipSlice();
        public ProgressionSlice progression = new ProgressionSlice();
        public SettingsSlice settings = new SettingsSlice();
        public StatsSlice stats = new StatsSlice();
        public MissionsSlice missions = new MissionsSlice();
        public EventsSlice events = new EventsSlice();
        public RunSlice run = new RunSlice();
    }

    /// <summary>
    /// In-memory save state (TECH_DOC §4.15). A snapshot is mutable by its owning services through small,
    /// explicit mutations; the save service serializes it and codecs rebuild it from JSON.
    /// </summary>
    [Serializable]
    public sealed class SaveSnapshot
    {
        public int schemaVersion = SaveSchema.CurrentVersion;
        public long revision;
        public long updatedAtUtcTicks;
        /// <summary>UTC ticks of the last successful cloud sync; remote must be newer than this to win (§4.17.1).</summary>
        public long syncBaselineTicks;
        public string deviceIdHash = string.Empty;
        public SaveSlices slices = new SaveSlices();

        /// <summary>Deep copy through JSON, used for cloud merges and conflict resolution. Never per frame.</summary>
        public SaveSnapshot DeepClone()
        {
            string json = JsonConvert.SerializeObject(this);
            return JsonConvert.DeserializeObject<SaveSnapshot>(json) ?? CreateDefault();
        }

        public static SaveSnapshot CreateDefault()
        {
            return new SaveSnapshot
            {
                schemaVersion = SaveSchema.CurrentVersion,
                revision = 0,
                updatedAtUtcTicks = 0,
                deviceIdHash = string.Empty,
                slices = new SaveSlices()
            };
        }
    }
}
