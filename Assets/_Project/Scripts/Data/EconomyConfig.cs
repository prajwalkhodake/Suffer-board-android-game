using System;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>
    /// Economy-wide tuning that is not part of a single item (TECH_DOC §5.13): the list of known currency
    /// ids, daily deal slots, reroll base cost and the XP curve used for player level. Adding a currency is
    /// a new id here plus grants that reference it — no code change in the wallet.
    /// </summary>
    [CreateAssetMenu(fileName = "EconomyConfig", menuName = "Skyrift/Config/Economy")]
    public sealed class EconomyConfig : DefinitionBase
    {
        [Tooltip("Every currency id the UI and validation know how to display.")]
        public string[] currencyIds = { CurrencyIds.Coins, CurrencyIds.Keys, CurrencyIds.Gems };

        [Tooltip("Key cost schedule for continues (mirrors ContinueConfig; used for validation/telemetry).")]
        public int[] continueKeyCosts = { 1, 2 };

        [Tooltip("How many shop entries may become daily deals.")]
        [Range(1, 6)] public int dailyDealSlots = 3;

        [Tooltip("Default daily deal discount percentage before Remote Config caps it.")]
        [Range(0, 90)] public int dailyDealDiscountPercent = 25;

        [Tooltip("Base soft-currency cost to reroll a mission set (used from M4).")]
        [Min(0)] public long rerollCostBase = 50;

        [Header("Progression")]
        [Tooltip("XP granted per metre run.")]
        [Min(0f)] public float xpPerMetre = 0.25f;

        [Tooltip("XP granted per coin collected.")]
        [Min(0f)] public float xpPerCoin = 1f;

        [Tooltip("XP needed to advance from level 1 to level 2.")]
        [Min(1f)] public float levelXpBase = 300f;

        [Tooltip("Multiplier applied to the XP requirement of each subsequent level.")]
        [Range(1f, 3f)] public float levelXpGrowth = 1.25f;

        [Min(1)] public int maxLevel = 99;

        [Header("Daily reward")]
        [Tooltip("Soft-currency reward on streak day 1.")]
        [Min(0)] public long dailyRewardBaseCoins = 50;

        [Tooltip("Extra coins added for each consecutive claim day.")]
        [Min(0)] public long dailyRewardPerStreakStep = 25;

        [Tooltip("Streak day at which the reward stops growing.")]
        [Min(1)] public int dailyRewardStreakCap = 7;

        /// <summary>Total XP required to reach <paramref name="level"/> from level 1.</summary>
        public float TotalXpForLevel(int level)
        {
            if (level <= 1) return 0f;
            float total = 0f;
            float need = levelXpBase;
            for (int l = 1; l < level; l++)
            {
                total += need;
                need *= levelXpGrowth;
            }
            return total;
        }

        /// <summary>Level for a lifetime XP total, clamped to <see cref="maxLevel"/>.</summary>
        public int LevelForXp(double xp)
        {
            if (xp <= 0d) return 1;
            int level = 1;
            double total = 0d;
            double need = levelXpBase;
            while (level < maxLevel && xp >= total + need)
            {
                total += need;
                need *= levelXpGrowth;
                level++;
            }
            return level;
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(EconomyConfig);

            if (currencyIds == null || currencyIds.Length == 0)
                report.Error(t, Id, "currencies", "At least one currency id is required.");
            else
            {
                var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < currencyIds.Length; i++)
                {
                    if (string.IsNullOrEmpty(currencyIds[i]))
                        report.Error(t, Id, "currency_id", $"currencyIds[{i}] is empty.");
                    else if (!seen.Add(currencyIds[i]))
                        report.Error(t, Id, "currency_unique", $"Duplicate currency id '{currencyIds[i]}'.");
                }

                for (int i = 0; i < currencyIds.Length; i++)
                {
                    string id = currencyIds[i];
                    if (id == CurrencyIds.Coins || id == CurrencyIds.Keys || id == CurrencyIds.Gems) continue;
                    report.Warn(t, Id, "currency_display", $"Currency '{id}' has no display name in LocKeys; it will render as its raw id.");
                }
            }

            if (dailyDealSlots < 1 || dailyDealSlots > 6)
                report.Error(t, Id, "daily_deal_slots", "dailyDealSlots must be within 1..6.");
            if (dailyDealDiscountPercent < 0 || dailyDealDiscountPercent > 90)
                report.Error(t, Id, "daily_deal_discount", "dailyDealDiscountPercent must be within 0..90.");
            if (rerollCostBase < 0) report.Error(t, Id, "reroll_cost", "rerollCostBase must be >= 0.");
            if (levelXpBase < 1f) report.Error(t, Id, "level_xp_base", "levelXpBase must be >= 1.");
            if (levelXpGrowth < 1f || levelXpGrowth > 3f) report.Error(t, Id, "level_xp_growth", "levelXpGrowth must be within 1..3.");
            if (maxLevel < 1) report.Error(t, Id, "max_level", "maxLevel must be >= 1.");
        }
    }
}
