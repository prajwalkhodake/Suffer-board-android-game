using System;

namespace Skyrift.Data
{
    /// <summary>
    /// A localization key (TECH_DOC §4.19, §5). A wrapper rather than a bare string so a data field, an
    /// event payload or a UI binding can never be confused with an id or an asset address at the call site.
    /// The implicit conversion keeps authored assets and tests readable; an empty key is valid as a value
    /// and resolves to an empty string, which <see cref="ILocalizationKeyCatalog"/> validation reports.
    /// </summary>
    public readonly struct LocalizationKey : IEquatable<LocalizationKey>
    {
        public readonly string Value;

        public LocalizationKey(string value)
        {
            Value = value ?? string.Empty;
        }

        public bool IsEmpty => string.IsNullOrEmpty(Value);

        public static implicit operator LocalizationKey(string value) => new LocalizationKey(value);
        public static implicit operator string(LocalizationKey key) => key.Value ?? string.Empty;

        public bool Equals(LocalizationKey other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is LocalizationKey other && Equals(other);
        public override int GetHashCode() => Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value);
        public override string ToString() => Value ?? string.Empty;

        public static bool operator ==(LocalizationKey a, LocalizationKey b) => a.Equals(b);
        public static bool operator !=(LocalizationKey a, LocalizationKey b) => !a.Equals(b);
    }

    /// <summary>
    /// Interface used by validation to prove a string table exists (TECH_DOC §5.14 rule 2). It lives in
    /// Data so editors and the compact validator can reason about keys without referencing the Services
    /// assembly, which owns the runtime localization implementation.
    /// </summary>
    public interface ILocalizationKeyCatalog
    {
        bool HasKey(string key, string locale);
        string FallbackLocale { get; }
    }

    /// <summary>
    /// Every key referenced from code (UI labels, tutorial prompts, settings, errors) as a compile-time
    /// constant. Data-authored keys (definition display names, descriptions) live on the assets themselves
    /// and are validated against the <c>en</c> table by <c>CatalogValidator</c>; keys only ever used from
    /// C# belong here so a typo is a compile error rather than a missing-string report at runtime.
    /// </summary>
    public static class LocKeys
    {
        // ── App / flow ───────────────────────────────────────────────────────────────────────────────
        public const string AppTitle = "app.title";
        public const string UiMaintenanceTitle = "ui.maintenance.title";
        public const string UiMaintenanceBody = "ui.maintenance.body";
        public const string UiBootFailed = "ui.boot_failed";
        public const string UiLoading = "ui.loading";
        public const string UiCommonBack = "ui.common.back";
        public const string UiCommonUnlock = "ui.common.unlock";
        public const string UiCommonSelect = "ui.common.select";
        public const string UiCommonSelected = "ui.common.selected";
        public const string UiCommonOwned = "ui.common.owned";
        public const string UiCommonLocked = "ui.common.locked";
        public const string UiCommonBuy = "ui.common.buy";
        public const string UiCommonClaim = "ui.common.claim";
        public const string UiCommonResume = "ui.common.resume";
        public const string UiCommonQuit = "ui.common.quit";
        public const string UiCommonOn = "ui.common.on";
        public const string UiCommonOff = "ui.common.off";

        // ── Home ─────────────────────────────────────────────────────────────────────────────────────
        public const string UiHomePlay = "ui.home.play";
        public const string UiHomeCharacters = "ui.home.characters";
        public const string UiHomeShop = "ui.home.shop";
        public const string UiHomeSettings = "ui.home.settings";
        public const string UiHomeDaily = "ui.home.daily";
        public const string UiHomeEvents = "ui.home.events";
        public const string UiHomeLeaderboards = "ui.home.leaderboards";
        public const string UiHomeCoins = "ui.home.coins";
        public const string UiHomeKeys = "ui.home.keys";

        // ── Characters ───────────────────────────────────────────────────────────────────────────────
        public const string UiCharactersTitle = "ui.characters.title";
        public const string UiCharactersPerk = "ui.characters.perk";
        public const string UiCharactersPrice = "ui.characters.price";
        public const string UiCharactersUnlocked = "ui.characters.unlocked";
        public const string UiCharactersUnlockFailed = "ui.characters.unlock_failed";

        // ── Shop ─────────────────────────────────────────────────────────────────────────────────────
        public const string UiShopTitle = "ui.shop.title";
        public const string UiShopPrice = "ui.shop.price";
        public const string UiShopRewarded = "ui.shop.rewarded";
        public const string UiShopLimitReached = "ui.shop.limit_reached";
        public const string UiShopNotEnough = "ui.shop.not_enough";
        public const string UiShopUnavailable = "ui.shop.unavailable";
        public const string UiShopStoreDisabled = "ui.shop.store_disabled";
        public const string UiShopPurchased = "ui.shop.purchased";
        public const string UiShopFailed = "ui.shop.failed";
        public const string UiShopDiscount = "ui.shop.discount";

        // ── Settings ─────────────────────────────────────────────────────────────────────────────────
        public const string UiSettingsTitle = "ui.settings.title";
        public const string UiSettingsMusic = "ui.settings.music";
        public const string UiSettingsSfx = "ui.settings.sfx";
        public const string UiSettingsQuality = "ui.settings.quality";
        public const string UiSettingsLanguage = "ui.settings.language";
        public const string UiSettingsHaptics = "ui.settings.haptics";
        public const string UiSettingsNotifications = "ui.settings.notifications";
        public const string UiSettingsReducedMotion = "ui.settings.reduced_motion";
        public const string UiSettingsColorblind = "ui.settings.colorblind";
        public const string UiSettingsAnalytics = "ui.settings.analytics";
        public const string UiSettingsAdsPersonalization = "ui.settings.ads_personalization";
        public const string UiSettingsRestore = "ui.settings.restore";
        public const string UiSettingsPrivacy = "ui.settings.privacy";
        public const string UiSettingsDelete = "ui.settings.delete";
        public const string UiSettingsRestored = "ui.settings.restored";
        public const string UiSettingsDeleted = "ui.settings.deleted";
        public const string UiSettingsPrivacyText = "ui.settings.privacy_text";
        public const string UiQualityAuto = "ui.settings.quality_auto";
        public const string UiQualityLow = "ui.settings.quality_low";
        public const string UiQualityMedium = "ui.settings.quality_medium";
        public const string UiQualityHigh = "ui.settings.quality_high";
        public const string UiColorblindOff = "ui.settings.colorblind_off";
        public const string UiColorblindProtanopia = "ui.settings.colorblind_protanopia";
        public const string UiColorblindDeuteranopia = "ui.settings.colorblind_deuteranopia";
        public const string UiColorblindTritanopia = "ui.settings.colorblind_tritanopia";

        // ── Pause / Continue / Results ──────────────────────────────────────────────────────────────
        public const string UiPauseTitle = "ui.pause.title";
        public const string UiPauseQuit = "ui.pause.quit";
        public const string UiContinueTitle = "ui.continue.title";
        public const string UiContinueKeys = "ui.continue.keys";
        public const string UiContinueAd = "ui.continue.ad";
        public const string UiContinueAdUnavailable = "ui.continue.ad_unavailable";
        public const string UiContinueDecline = "ui.continue.decline";
        public const string UiContinueSeconds = "ui.continue.seconds";
        public const string UiResultsTitle = "ui.results.title";
        public const string UiResultsScore = "ui.results.score";
        public const string UiResultsBest = "ui.results.best";
        public const string UiResultsDistance = "ui.results.distance";
        public const string UiResultsCoins = "ui.results.coins";
        public const string UiResultsHome = "ui.results.home";
        public const string UiResultsPlayAgain = "ui.results.play_again";
        public const string UiResultsNewBest = "ui.results.new_best";

        // ── HUD ──────────────────────────────────────────────────────────────────────────────────────
        public const string UiHudDistance = "ui.hud.distance";
        public const string UiHudCoins = "ui.hud.coins";
        public const string UiHudKeys = "ui.hud.keys";
        public const string UiHudScore = "ui.hud.score";

        // ── Daily / Events / Leaderboards ───────────────────────────────────────────────────────────
        public const string UiDailyTitle = "ui.daily.title";
        public const string UiDailyStreak = "ui.daily.streak";
        public const string UiDailyAvailableSoon = "ui.daily.available_soon";
        public const string UiEventsTitle = "ui.events.title";
        public const string UiEventsNone = "ui.events.none";
        public const string UiEventsActive = "ui.events.active";
        public const string UiLeaderboardsTitle = "ui.leaderboards.title";
        public const string UiLeaderboardsEmpty = "ui.leaderboards.empty";
        public const string UiLeaderboardsLocal = "ui.leaderboards.local";
        public const string UiLeaderboardsSignIn = "ui.leaderboards.sign_in";

        // ── Missions (M4+) ──────────────────────────────────────────────────────────────
        public const string UiMissionsTitle = "ui.missions.title";
        public const string UiMissionsEasy = "ui.missions.easy";
        public const string UiMissionsNormal = "ui.missions.normal";
        public const string UiMissionsHard = "ui.missions.hard";
        public const string UiMissionsBonus = "ui.missions.bonus";
        public const string UiMissionsRefreshTime = "ui.missions.refresh_time";
        public const string UiMissionsCompleted = "ui.missions.completed";
        public const string UiMissionsProgress = "ui.missions.progress";
        public const string UiMissionsReward = "ui.missions.reward";
        public const string UiMissionsTaskDistance = "ui.missions.task.distance";
        public const string UiMissionsTaskCoins = "ui.missions.task.coins";
        public const string UiMissionsTaskCombo = "ui.missions.task.combo";
        public const string UiMissionsTaskPowerUp = "ui.missions.task.power_up";
        public const string UiMissionsTaskCharacter = "ui.missions.task.character";

        // ── Tutorial ─────────────────────────────────────────────────────────────────────────────────
        public const string UiTutorialJump = "ui.tutorial.jump";
        public const string UiTutorialDodgeLeft = "ui.tutorial.dodge_left";
        public const string UiTutorialDodgeRight = "ui.tutorial.dodge_right";
        public const string UiTutorialRoll = "ui.tutorial.roll";
        public const string UiTutorialDone = "ui.tutorial.done";

        // ── Tutorial step ids (completion event payloads / gate conditions) ────────────────────────
        public const string SignalRunStarted = "run_started";
        public const string SignalJump = "jump";
        public const string SignalRoll = "roll";
        public const string SignalLaneLeft = "lane_left";
        public const string SignalLaneRight = "lane_right";

        // ── Currency display names ──────────────────────────────────────────────────────────────────
        public const string CurrencyCoins = "currency.coins";
        public const string CurrencyKeys = "currency.keys";
        public const string CurrencyGems = "currency.gems";
    }
}
