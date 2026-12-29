using System;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;

namespace Skyrift.Data
{
    /// <summary>Settings keys carried by <see cref="SettingsChangedEvent"/>.</summary>
    public static class SettingsKeys
    {
        public const string MusicVolume = "musicVolume";
        public const string SfxVolume = "sfxVolume";
        public const string QualityTier = "qualityTier";
        public const string Locale = "locale";
        public const string Haptics = "haptics";
        public const string Notifications = "notifications";
        public const string ReducedMotion = "reducedMotion";
        public const string ColorblindMode = "colorblindMode";
        public const string AnalyticsConsent = "analyticsConsent";
        public const string AdsPersonalizationConsent = "adsPersonalizationConsent";
        public const string All = "all";
    }

    /// <summary>
    /// Published whenever a persisted setting changes (TECH_DOC §4.19). Lives in Data so Audio, Meta and UI
    /// can all observe it without referencing each other.
    /// </summary>
    public readonly struct SettingsChangedEvent : IGameEvent
    {
        public readonly string Key;

        public SettingsChangedEvent(string key)
        {
            Key = key ?? string.Empty;
        }
    }

    /// <summary>Which collection an ownable item belongs to (TECH_DOC §4.14, §5.1, §5.2).</summary>
    public enum OwnableKind
    {
        Character = 0,
        Outfit,
        Board,
        Trail,
        PowerUp
    }

    /// <summary>
    /// A typed reference to something the player can own. <see cref="IOwnershipService.Owns(OwnableRef)"/>
    /// takes this rather than a bare string so a character id and a board id can never be confused.
    /// </summary>
    public readonly struct OwnableRef : IEquatable<OwnableRef>
    {
        public readonly string Id;
        public readonly OwnableKind Kind;

        public OwnableRef(string id, OwnableKind kind)
        {
            Id = id ?? string.Empty;
            Kind = kind;
        }

        public StableId StableId => Id;
        public bool IsValid => !string.IsNullOrEmpty(Id);

        public static OwnableRef Character(StableId id) => new OwnableRef(id.Value, OwnableKind.Character);
        public static OwnableRef Outfit(StableId id) => new OwnableRef(id.Value, OwnableKind.Outfit);
        public static OwnableRef Board(StableId id) => new OwnableRef(id.Value, OwnableKind.Board);
        public static OwnableRef Trail(StableId id) => new OwnableRef(id.Value, OwnableKind.Trail);
        public static OwnableRef PowerUp(StableId id) => new OwnableRef(id.Value, OwnableKind.PowerUp);

        public bool Equals(OwnableRef other) => Kind == other.Kind && string.Equals(Id, other.Id, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is OwnableRef other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ (Id == null ? 0 : StringComparer.Ordinal.GetHashCode(Id));
        public static bool operator ==(OwnableRef a, OwnableRef b) => a.Equals(b);
        public static bool operator !=(OwnableRef a, OwnableRef b) => !a.Equals(b);
        public override string ToString() => $"{Kind}:{Id}";
    }

    /// <summary>
    /// Persisted-settings contract implemented in Meta (TECH_DOC §4.14, §4.19). UI reads a snapshot and calls
    /// these setters; audio/analytics/haptics react through their own abstractions or the change event.
    /// </summary>
    public interface ISettingsService
    {
        SettingsSlice Current { get; }

        void SetMusicVolume(float volume01);
        void SetSfxVolume(float volume01);
        void SetQualityTier(int tier);
        void SetLocale(string locale);
        void SetHaptics(bool enabled);
        void SetNotifications(bool enabled);
        void SetReducedMotion(bool enabled);
        void SetColorblindMode(ColorblindMode mode);
        void SetAnalyticsConsent(bool allowed);
        void SetAdsPersonalizationConsent(bool allowed);

        event Action<SettingsChangedEvent> Changed;
    }

    /// <summary>Persisted stats contract implemented in Meta; fed by the gameplay-to-meta bridge.</summary>
    public interface IStatsService
    {
        StatsSlice Current { get; }
        long HighestScore { get; }

        void RecordRunStarted();
        void RecordRunEnded(long score, double distanceMetres, int coins, int keys, double durationSeconds,
            int continuesUsed, string crashCause, bool completed);
        event Action Changed;
    }

    /// <summary>Read-only profile snapshot exposed to UI and run start (TECH_DOC §4.14).</summary>
    public sealed class ProfileSnapshot
    {
        public StableId SelectedCharacterId = StableId.None;
        public StableId SelectedBoardId = StableId.None;
        public StableId SelectedOutfitId = StableId.None;
        public StableId SelectedTrailId = StableId.None;
        public int PlayerLevel = 1;
        public double Xp;
        public long HighestScore;
        public bool TutorialCompleted;
        public int OwnedCount;
    }

    public interface IProfileService
    {
        ProfileSnapshot Current { get; }
        void SetSelectedCharacter(StableId id);
        void SetSelectedBoard(StableId id);
        void Refresh();
        event Action Changed;
    }

    /// <summary>Persisted progression: XP, highest score, power-up levels and tutorial completion.</summary>
    public interface IProgressionService
    {
        int PlayerLevel { get; }
        double Xp { get; }
        long HighestScore { get; }
        int GetPowerUpLevel(StableId powerUpId);
        void AddXp(double xp);
        void ReportScore(long score);
        void GrantPowerUpLevel(string powerUpId, GrantReason reason);
        void SetTutorialCompleted(bool completed);
        event Action Changed;
    }
}
