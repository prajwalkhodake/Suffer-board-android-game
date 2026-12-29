using System;
using UnityEngine;
using UnityEngine.UI;
using TextMeshPro = TMPro;
using Suffer.Data;
using Suffer.Services;

namespace Suffer.UI
{
    /// <summary>
    /// Daily reward screen (M4+).
    /// Displays the 7-day reward wheel, current streak, and claim button.
    /// 
    /// Layout:
    /// - Header: "DAILY REWARD", streak counter
    /// - Spinning wheel visualization (placeholder: grid of 7 tiles)
    /// - Current day highlight + reward preview
    /// - Streak countdown (days until reset)
    /// - [CLAIM NOW] or [AVAILABLE HH:MM] button
    /// - Navigation menu
    /// </summary>
    public class DailyRewardScreen : BaseScreen
    {
        [SerializeField] private TextMeshPro.TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _streakText;
        [SerializeField] private Transform _wheelContainer;
        [SerializeField] private DailyRewardTilePrefab _tilePrefab;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _currentRewardText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _streakCountdownText;
        [SerializeField] private Button _claimButton;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _claimButtonText;
        [SerializeField] private Button _backButton;

        private IDailyRewardService _dailyRewardService;
        private ILocalizationService _localizationService;
        private DailyRewardTileUI[] _wheelTiles;
        private float _claimTimerUpdate;
        private const float CLAIM_TIMER_UPDATE_INTERVAL = 1f; // Update every second

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public override void OnInit()
        {
            _claimButton.onClick.AddListener(OnClaimClicked);
            _backButton.onClick.AddListener(OnBackClicked);
        }

        public override void OnShow()
        {
            // Inject services
            _dailyRewardService = ServiceLocator.Get<IDailyRewardService>();
            _localizationService = ServiceLocator.Get<ILocalizationService>();

            RefreshUI();
            _claimTimerUpdate = 0f;
        }

        public override void OnHide()
        {
            // Cleanup
        }

        public override void OnUpdate()
        {
            _claimTimerUpdate += Time.deltaTime;
            if (_claimTimerUpdate >= CLAIM_TIMER_UPDATE_INTERVAL)
            {
                UpdateClaimButtonState();
                UpdateStreakCountdownText();
                _claimTimerUpdate = 0f;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // UI Refresh
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void RefreshUI()
        {
            RefreshHeader();
            RefreshWheel();
            RefreshRewardPreview();
            UpdateStreakCountdownText();
            UpdateClaimButtonState();
        }

        private void RefreshHeader()
        {
            _titleText.text = _localizationService.Get(LocKeys.UiDailyTitle);

            var state = _dailyRewardService.GetState();
            _streakText.text = $"{_localizationService.Get(LocKeys.UiDailyStreak)}: {state.StreakDays} 🔥";
        }

        private void RefreshWheel()
        {
            // Create 7 day tiles in a grid/circular layout
            var state = _dailyRewardService.GetState();
            const int DAYS_IN_CYCLE = 7;

            // Clear existing tiles
            if (_wheelTiles != null)
            {
                foreach (var tile in _wheelTiles)
                {
                    Destroy(tile.gameObject);
                }
            }

            _wheelTiles = new DailyRewardTileUI[DAYS_IN_CYCLE];

            for (int day = 1; day <= DAYS_IN_CYCLE; day++)
            {
                var tileGo = Instantiate(_tilePrefab.gameObject, _wheelContainer);
                var tileUI = tileGo.GetComponent<DailyRewardTileUI>();
                if (tileUI != null)
                {
                    bool isCurrent = (day == state.CurrentDayNumber);
                    bool isClaimed = (day < state.CurrentDayNumber || (day == DAYS_IN_CYCLE && state.StreakDays > 0));
                    
                    tileUI.Setup(day, isCurrent, isClaimed, _dailyRewardService, _localizationService);
                    _wheelTiles[day - 1] = tileUI;
                }
            }
        }

        private void RefreshRewardPreview()
        {
            var currentReward = _dailyRewardService.GetCurrentReward();
            var state = _dailyRewardService.GetState();

            // Calculate coins with streak bonus if applicable
            int coins = currentReward.RewardCoins;
            if (state.StreakDays > 0)
            {
                // 10% bonus per streak day (1.1^streakDays)
                float multiplier = Mathf.Pow(1.1f, state.StreakDays);
                coins = Mathf.RoundToInt(coins * multiplier);
            }

            string rewardStr = $"Day {state.CurrentDayNumber}: {coins} 🪙";
            if (currentReward.RewardKeys > 0)
                rewardStr += $" + {currentReward.RewardKeys} 🔑";

            _currentRewardText.text = rewardStr;
        }

        private void UpdateStreakCountdownText()
        {
            int remaining = _dailyRewardService.GetStreakDaysRemaining();
            if (remaining == int.MaxValue)
            {
                _streakCountdownText.text = "No streak reset"; // Unlimited streak
            }
            else
            {
                _streakCountdownText.text = $"Streak resets in {remaining} days";
            }
        }

        private void UpdateClaimButtonState()
        {
            bool canClaim = _dailyRewardService.CanClaimToday();

            if (canClaim)
            {
                _claimButton.interactable = true;
                _claimButtonText.text = _localizationService.Get(LocKeys.UiCommonClaim);
            }
            else
            {
                _claimButton.interactable = false;

                var timeUntilClaim = _dailyRewardService.GetTimeUntilNextClaim();
                int hours = (int)timeUntilClaim.TotalHours;
                int minutes = timeUntilClaim.Minutes;
                _claimButtonText.text = $"Available in {hours}h {minutes}m";
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Actions
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnClaimClicked()
        {
            if (!_dailyRewardService.CanClaimToday())
                return;

            _dailyRewardService.ClaimReward();

            // Refresh UI to show new day and streak
            RefreshUI();

            // Play reward animation (M6+ VFX)
            // TODO: Play coin pop animation, streak increment animation, etc.
        }

        private void OnBackClicked()
        {
            UINavigator.Instance.Pop();
        }
    }

    /// <summary>
    /// Single tile in the 7-day reward wheel.
    /// </summary>
    public class DailyRewardTileUI : MonoBehaviour
    {
        [SerializeField] private Image _tileImage;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _dayText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _rewardText;
        [SerializeField] private Image _checkmarkImage;

        private int _dayNumber;
        private IDailyRewardService _dailyRewardService;
        private ILocalizationService _localizationService;

        public void Setup(int dayNumber, bool isCurrent, bool isClaimed, IDailyRewardService dailyRewardService, ILocalizationService localizationService)
        {
            _dayNumber = dayNumber;
            _dailyRewardService = dailyRewardService;
            _localizationService = localizationService;

            // Visual state
            if (isCurrent)
            {
                _tileImage.color = new Color(1, 0.84f, 0); // Golden highlight
            }
            else if (isClaimed)
            {
                _tileImage.color = new Color(0.5f, 0.5f, 0.5f); // Muted
            }
            else
            {
                _tileImage.color = Color.white; // Normal
            }

            _checkmarkImage.enabled = isClaimed;

            _dayText.text = $"Day {dayNumber}";

            // Show reward preview
            // Note: This is a simplified version; real implementation would load actual tier
            _rewardText.text = dayNumber == 7 ? "Bonus!" : $"{dayNumber * 10} 🪙";
        }
    }

    /// <summary>
    /// Prefab reference for daily reward tile.
    /// </summary>
    public class DailyRewardTilePrefab : MonoBehaviour
    {
        // Marker component
    }
}
