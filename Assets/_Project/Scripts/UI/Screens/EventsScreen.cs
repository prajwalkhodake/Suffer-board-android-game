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
    /// Events screen (M4+).
    /// Displays active, upcoming, and past events with leaderboard integration.
    /// 
    /// Layout:
    /// - Header: "EVENTS"
    /// - Active events section (with leaderboard button for M5+)
    /// - Upcoming events section
    /// - Navigation menu
    /// </summary>
    public class EventsScreen : BaseScreen
    {
        [SerializeField] private TextMeshPro.TextMeshProUGUI _titleText;
        [SerializeField] private Transform _activeEventsContainer;
        [SerializeField] private Transform _upcomingEventsContainer;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _noEventsText;
        [SerializeField] private EventCardPrefab _eventCardPrefab;
        [SerializeField] private Button _backButton;

        private IEventService _eventService;
        private IMissionService _missionService;
        private ILocalizationService _localizationService;
        private List<EventCardUI> _eventCards;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public override void OnInit()
        {
            _eventCards = new List<EventCardUI>();
            _backButton.onClick.AddListener(OnBackClicked);
        }

        public override void OnShow()
        {
            // Inject services
            _eventService = ServiceLocator.Get<IEventService>();
            _missionService = ServiceLocator.Get<IMissionService>();
            _localizationService = ServiceLocator.Get<ILocalizationService>();

            RefreshUI();
        }

        public override void OnHide()
        {
            // Cleanup
        }

        public override void OnUpdate()
        {
            // No per-frame updates needed; events don't change mid-screen
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // UI Refresh
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void RefreshUI()
        {
            _titleText.text = _localizationService.Get(LocKeys.UiEventsTitle);

            ClearEventCards();

            var activeEvents = _eventService.GetActiveEvents();
            var allEvents = GetAllEventsInChronologicalOrder();

            // Separate active and upcoming
            var upcomingEvents = new List<EventDefinition>();
            var now = DateTime.UtcNow;

            foreach (var evt in allEvents)
            {
                var end = new DateTime(evt.EndTimeUtcTicks, DateTimeKind.Utc);
                if (end <= now)
                    continue; // Past event, skip

                var start = new DateTime(evt.StartTimeUtcTicks, DateTimeKind.Utc);
                if (start > now)
                    upcomingEvents.Add(evt);
            }

            // Show active events
            if (activeEvents.Count > 0)
            {
                foreach (var evt in activeEvents)
                {
                    var cardGo = Instantiate(_eventCardPrefab.gameObject, _activeEventsContainer);
                    var cardUI = cardGo.GetComponent<EventCardUI>();
                    if (cardUI != null)
                    {
                        cardUI.Setup(evt, _eventService, _missionService, _localizationService, isActive: true);
                        _eventCards.Add(cardUI);
                    }
                }
            }

            // Show upcoming events
            if (upcomingEvents.Count > 0)
            {
                foreach (var evt in upcomingEvents)
                {
                    var cardGo = Instantiate(_eventCardPrefab.gameObject, _upcomingEventsContainer);
                    var cardUI = cardGo.GetComponent<EventCardUI>();
                    if (cardUI != null)
                    {
                        cardUI.Setup(evt, _eventService, _missionService, _localizationService, isActive: false);
                        _eventCards.Add(cardUI);
                    }
                }
            }

            // Show "no events" message if empty
            _noEventsText.gameObject.SetActive(activeEvents.Count == 0 && upcomingEvents.Count == 0);
        }

        private List<EventDefinition> GetAllEventsInChronologicalOrder()
        {
            // TODO: This is a placeholder; real implementation would query event catalog
            // For now, return empty list
            return new List<EventDefinition>();
        }

        private void ClearEventCards()
        {
            foreach (var card in _eventCards)
            {
                Destroy(card.gameObject);
            }
            _eventCards.Clear();
        }

        private void OnBackClicked()
        {
            UINavigator.Instance.Pop();
        }
    }

    /// <summary>
    /// Single event card UI component.
    /// </summary>
    public class EventCardUI : MonoBehaviour
    {
        [SerializeField] private Image _backgroundImage;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _titleText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _durationText;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _missionCountText;
        [SerializeField] private Button _viewButton;
        [SerializeField] private TextMeshPro.TextMeshProUGUI _viewButtonText;

        private EventDefinition _definition;
        private IEventService _eventService;
        private IMissionService _missionService;
        private ILocalizationService _localizationService;
        private bool _isActive;

        public void Setup(EventDefinition definition, IEventService eventService, IMissionService missionService, ILocalizationService localizationService, bool isActive)
        {
            _definition = definition;
            _eventService = eventService;
            _missionService = missionService;
            _localizationService = localizationService;
            _isActive = isActive;

            _viewButton.onClick.AddListener(OnViewClicked);

            RefreshUI();
        }

        private void RefreshUI()
        {
            // Title
            _titleText.text = _localizationService.Get(_definition.TitleKey);

            // Duration
            var start = new DateTime(_definition.StartTimeUtcTicks, DateTimeKind.Utc);
            var end = new DateTime(_definition.EndTimeUtcTicks, DateTimeKind.Utc);
            _durationText.text = $"{start:MMM d} - {end:MMM d}";

            // Mission count
            var missions = _eventService.GetEventMissions(_definition.EventId);
            _missionCountText.text = $"{missions.Count} missions";

            // Visual state (active = highlighted, upcoming = muted)
            if (_isActive)
            {
                _backgroundImage.color = Color.white;
                _viewButtonText.text = "View Missions";
            }
            else
            {
                _backgroundImage.color = new Color(0.7f, 0.7f, 0.7f);
                _viewButtonText.text = "Coming Soon";
            }

            _viewButton.interactable = _isActive;
        }

        private void OnViewClicked()
        {
            if (!_isActive)
                return;

            // TODO: Show event missions screen (similar to Missions screen but filtered)
            // For now, just log
            Debug.Log($"[EventCardUI] Viewing event: {_definition.EventId}");
        }
    }

    /// <summary>
    /// Prefab reference for event card instantiation.
    /// </summary>
    public class EventCardPrefab : MonoBehaviour
    {
        // Marker component
    }
}
