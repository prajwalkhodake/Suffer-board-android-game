using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Event service (M4+).
    /// Owns the event catalog and checks which events are currently active by UTC time.
    /// 
    /// Thread safety: All calls must be from main thread.
    /// GC allocation: 0 B/frame in normal operation.
    /// </summary>
    public class EventService : IEventService
    {
        private readonly ITimeProvider _timeProvider;
        private readonly IMissionService _missionService;
        private readonly List<EventDefinition> _catalog;
        private readonly Dictionary<string, MissionDefinition> _missionCache;

        public EventService(ITimeProvider timeProvider, IMissionService missionService)
        {
            _timeProvider = timeProvider;
            _missionService = missionService;
            _catalog = new List<EventDefinition>();
            _missionCache = new Dictionary<string, MissionDefinition>();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Load event catalog from definitions.</summary>
        public async Task BootAsync()
        {
            // Load catalog from CatalogManifest
            var manifest = Resources.Load<CatalogManifest>("Catalogs/EventCatalog");
            if (manifest == null)
            {
                Log.Warning("[EventService] Event catalog not found in Resources; starting with empty set");
                _catalog.Clear();
                return;
            }

            _catalog.Clear();
            foreach (var eventAsset in manifest.events)
            {
                if (eventAsset != null)
                {
                    _catalog.Add(eventAsset);
                }
            }

            Log.Info($"[EventService] Loaded {_catalog.Count} event definitions");

            // Precache all event missions
            RebuildMissionCache();

            await Task.CompletedTask;
        }

        private void RebuildMissionCache()
        {
            _missionCache.Clear();
            foreach (var evt in _catalog)
            {
                if (evt.EventMissionIds == null)
                    continue;

                foreach (var missionId in evt.EventMissionIds)
                {
                    if (string.IsNullOrEmpty(missionId))
                        continue;

                    var def = _missionService.GetDefinition(missionId);
                    if (def != null)
                    {
                        _missionCache[missionId] = def;
                    }
                }
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Queries
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public IReadOnlyList<EventDefinition> GetActiveEvents()
        {
            var now = _timeProvider.UtcNow;
            var active = new List<EventDefinition>();

            foreach (var evt in _catalog)
            {
                if (IsEventActive(evt.EventId))
                {
                    active.Add(evt);
                }
            }

            return active.AsReadOnly();
        }

        public bool IsEventActive(string eventId)
        {
            var evt = _catalog.FirstOrDefault(e => e.EventId == eventId);
            if (evt == null)
                return false;

            var now = _timeProvider.UtcNow;
            var start = new DateTime(evt.StartTimeUtcTicks, DateTimeKind.Utc);
            var end = new DateTime(evt.EndTimeUtcTicks, DateTimeKind.Utc);

            return now >= start && now < end;
        }

        public IReadOnlyList<MissionDefinition> GetEventMissions(string eventId)
        {
            var evt = _catalog.FirstOrDefault(e => e.EventId == eventId);
            if (evt == null)
                return new List<MissionDefinition>().AsReadOnly();

            var missions = new List<MissionDefinition>();
            if (evt.EventMissionIds == null)
                return missions.AsReadOnly();

            foreach (var missionId in evt.EventMissionIds)
            {
                if (_missionCache.TryGetValue(missionId, out var mission))
                {
                    missions.Add(mission);
                }
            }

            return missions.AsReadOnly();
        }

        public EventDefinition GetDefinition(string eventId)
        {
            return _catalog.FirstOrDefault(e => e.EventId == eventId);
        }
    }
}
