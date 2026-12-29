using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TextMeshPro = TMPro;
using Suffer.Data;
using Suffer.Services;

namespace Suffer.UI
{
    /// <summary>
    /// Missions screen (M4+).
    /// Displays 3 active missions with progress bars, rewards, and claim buttons.
    /// 
    /// Layout:
    /// - Header: "MISSIONS", completion bonus %, refresh timer
    /// - 3 mission cards (vertical scroll if needed)
    ///   - Each card: title, task description, progress bar, coins/keys, [CLAIM] or [IN PROGRESS]
    /// - Bottom: navigation menu
    /// </summary>
    public class MissionsScreen : BaseScreen
    {
        [SerializeField] private TextMeshPro.TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _bonusText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _refreshTimerText;
        [SerializeField] private Transform _missionsContainer;
        [SerializeField] private MissionCardPrefab _missionCardPrefab;
        [SerializeField] private Button _backButton;

        private IMissionService _missionService;
        private ILocalizationService _localizationService;
        private List<MissionCardUI> _missionCards;
        private float _updateTimer;
        private const float UPDATE_INTERVAL = 1f; // Update timer every second

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public override void OnInit()
        {
            _missionCards = new List<MissionCardUI>();
            
            _backButton.onClick.AddListener(OnBackClicked);
        }

        public override void OnShow()
        {
            // Inject services (composition root would do this in real app)
            _missionService = ServiceLocator.Get<IMissionService>();
            _localizationService = ServiceLocator.Get<ILocalizationService>();

            RefreshUI();
            _updateTimer = 0f;
        }

        public override void OnHide()
        {
            // Cleanup subscriptions if any
        }

        public override void OnUpdate()
        {
            _updateTimer += Time.deltaTime;
            if (_updateTimer >= UPDATE_INTERVAL)
            {
                UpdateTimerDisplay();
                _updateTimer = 0f;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // UI Refresh
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void RefreshUI()
        {
            RefreshHeader();
            RefreshMissions();
        }

        private void RefreshHeader()
        {
            // Title
            _titleText.text = _localizationService.Get(LocKeys.UiMissionsTitle);

            // Completion bonus
            int bonus = _missionService.GetCompletionBonus();
            _bonusText.text = $"{_localizationService.Get(LocKeys.UiMissionsBonus)}: +{bonus}%";

            // Refresh timer
            UpdateTimerDisplay();
        }

        private void UpdateTimerDisplay()
        {
            var timeUntilRefresh = _missionService.GetTimeUntilRefresh();
            string timerText;

            if (timeUntilRefresh.TotalSeconds <= 0)
            {
                timerText = _localizationService.Get(LocKeys.UiMissionsRefreshTime) + ": Ready!";
            }
            else
            {
                int hours = (int)timeUntilRefresh.TotalHours;
                int minutes = timeUntilRefresh.Minutes;
                timerText = $"{_localizationService.Get(LocKeys.UiMissionsRefreshTime)}: {hours}h {minutes}m";
            }

            _refreshTimerText.text = timerText;
        }

        private void RefreshMissions()
        {
            // Clear existing cards
            foreach (var card in _missionCards)
            {
                Destroy(card.gameObject);
            }
            _missionCards.Clear();

            // Create new cards for active missions
            var activeMissions = _missionService.GetActiveMissions();
            foreach (var missionState in activeMissions)
            {
                var def = _missionService.GetDefinition(missionState.MissionId);
                if (def == null)
                    continue;

                var cardGo = Instantiate(_missionCardPrefab.gameObject, _missionsContainer);
                var cardUI = cardGo.GetComponent<MissionCardUI>();
                if (cardUI != null)
                {
                    cardUI.Setup(missionState, def, _missionService, _localizationService);
                    _missionCards.Add(cardUI);
                }
            }
        }

        private void OnBackClicked()
        {
            UINavigator.Instance.Pop();
        }
    }

    /// <summary>
    /// Single mission card UI component.
    /// </summary>
    public class MissionCardUI : MonoBehaviour
    {
        [SerializeField] private TextMeshPro.TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _descriptionText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _progressText;
        [SerializeField] private Slider _progressBar;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _rewardText;
        [SerializeField] private Button _claimButton;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _claimButtonText;

        private MissionState _state;
        private MissionDefinition _definition;
        private IMissionService _missionService;
        private ILocalizationService _localizationService;

        public void Setup(MissionState state, MissionDefinition def, IMissionService missionService, ILocalizationService localizationService)
        {
            _state = state;
            _definition = def;
            _missionService = missionService;
            _localizationService = localizationService;

            _claimButton.onClick.AddListener(OnClaimClicked);

            RefreshUI();
        }

        private void RefreshUI()
        {
            // Title with difficulty indicator
            string difficultyStr = GetDifficultyString(_definition.Difficulty);
            _titleText.text = $"{difficultyStr} {_localizationService.Get(_definition.TitleKey)}";

            // Description
            _descriptionText.text = _localizationService.Get(_definition.DescriptionKey);

            // Progress bar
            _progressBar.value = _state.Progress;

            // Progress text
            _progressText.text = $"{Mathf.RoundToInt(_state.Progress * 100)}%";

            // Reward
            int bonus = _missionService.GetCompletionBonus();
            int bonusCoins = Mathf.RoundToInt(_definition.RewardCoins * bonus / 100f);
            _rewardText.text = $"{_definition.RewardCoins} 🪙";
            if (bonusCoins > 0)
                _rewardText.text += $" +{bonusCoins}";
            if (_definition.RewardKeys > 0)
                _rewardText.text += $" +{_definition.RewardKeys} 🔑";

            // Claim button state
            UpdateClaimButtonState();
        }

        private void UpdateClaimButtonState()
        {
            bool isComplete = _state.IsCompleted;
            bool isClaimed = _state.IsClaimed;

            _claimButton.interactable = isComplete && !isClaimed;

            if (isClaimed)
            {
                _claimButtonText.text = _localizationService.Get(LocKeys.UiMissionsCompleted);
                _claimButton.interactable = false;
            }
            else if (isComplete)
            {
                _claimButtonText.text = _localizationService.Get(LocKeys.UiCommonClaim);
                _claimButton.interactable = true;
            }
            else
            {
                _claimButtonText.text = _localizationService.Get(LocKeys.UiMissionsProgress);
                _claimButton.interactable = false;
            }
        }

        private void OnClaimClicked()
        {
            if (!_state.IsCompleted || _state.IsClaimed)
                return;

            _missionService.ClaimMission(_state.MissionId);
            RefreshUI();
        }

        private string GetDifficultyString(MissionDifficulty difficulty)
        {
            return difficulty switch
            {
                MissionDifficulty.Easy => "🟢",
                MissionDifficulty.Normal => "🟡",
                MissionDifficulty.Hard => "🔴",
                _ => "❓"
            };
        }
    }

    /// <summary>
    /// Prefab reference for mission card instantiation.
    /// </summary>
    public class MissionCardPrefab : MonoBehaviour
    {
        // This component is a marker; the actual card prefab is defined in the scene or addressables
    }
}
