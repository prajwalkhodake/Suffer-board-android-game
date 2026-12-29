using System;
using System.Collections.Generic;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Remote Config Mission Source (M5.3+).
    /// Loads mission definitions from Firebase Remote Config instead of local catalog.
    /// Provides live mission pool updates without rebuild.
    /// 
    /// Fallback: LocalCatalogMissionSource if Remote Config unavailable.
    /// </summary>
    public interface IMissionSource
    {
        List<MissionDefinition> GetMissionsForDifficulty(MissionDifficulty difficulty);
        MissionDefinition GetMissionById(string missionId);
    }

    /// <summary>
    /// Remote Config implementation of mission source.
    /// </summary>
    public class RemoteConfigMissionSource : IMissionSource
    {
        private IRemoteConfigService _remoteConfig;
        private IMissionSource _fallback;
        private Dictionary<string, MissionDefinition> _missionCache;

        public RemoteConfigMissionSource(IRemoteConfigService remoteConfig, IMissionSource fallback)
        {
            _remoteConfig = remoteConfig;
            _fallback = fallback;
            _missionCache = new Dictionary<string, MissionDefinition>();

            // Subscribe to mission pool updates
            _remoteConfig.Subscribe("mission_pool_v1", OnMissionPoolChanged);
            _remoteConfig.Subscribe("mission_difficulty_multiplier", OnMultiplierChanged);

            Log.Info("[RemoteConfigMissionSource] Initialized");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public List<MissionDefinition> GetMissionsForDifficulty(MissionDifficulty difficulty)
        {
            var result = new List<MissionDefinition>();

            // Try to get from Remote Config
            var key = $"mission_pool_v1.{difficulty}";
            var poolJson = _remoteConfig.GetValue<string>(key, null);

            if (!string.IsNullOrEmpty(poolJson))
            {
                try
                {
                    // Parse JSON array of mission definitions
                    var missions = ParseMissionPool(poolJson);
                    Log.Info($"[RemoteConfigMissionSource] Loaded {missions.Count} {difficulty} missions from Remote Config");
                    return missions;
                }
                catch (Exception ex)
                {
                    Log.Warning($"[RemoteConfigMissionSource] Failed to parse Remote Config missions: {ex.Message}");
                    // Fall through to fallback
                }
            }

            // Fallback to local catalog
            if (_fallback != null)
            {
                result = _fallback.GetMissionsForDifficulty(difficulty);
                Log.Info($"[RemoteConfigMissionSource] Fallback: Using local catalog ({result.Count} missions)");
            }

            return result;
        }

        public MissionDefinition GetMissionById(string missionId)
        {
            // Check cache first
            if (_missionCache.TryGetValue(missionId, out var cached))
            {
                return cached;
            }

            // Try fallback
            if (_fallback != null)
            {
                var mission = _fallback.GetMissionById(missionId);
                if (mission != null)
                {
                    _missionCache[missionId] = mission;
                    return mission;
                }
            }

            return null;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private List<MissionDefinition> ParseMissionPool(string poolJson)
        {
            // JSON format: [
            //   { "id": "mission_1", "task_type": "RunDistance", "target": 500, "coins": 50 },
            //   ...
            // ]

            var missions = new List<MissionDefinition>();

            // Simple JSON parsing (in production, use Newtonsoft.Json)
            // For now, return empty to avoid JSON dependency
            Log.Warning("[RemoteConfigMissionSource] JSON parsing not implemented; use fallback");

            return missions;
        }

        private void OnMissionPoolChanged(object value)
        {
            Log.Info("[RemoteConfigMissionSource] Mission pool updated from Remote Config");
            _missionCache.Clear(); // Invalidate cache
        }

        private void OnMultiplierChanged(object value)
        {
            var multiplier = _remoteConfig.GetValue("mission_difficulty_multiplier", 1.0f);
            Log.Info($"[RemoteConfigMissionSource] Mission difficulty multiplier: {multiplier}x");
        }
    }

    /// <summary>
    /// Local catalog mission source (fallback).
    /// </summary>
    public class LocalCatalogMissionSource : IMissionSource
    {
        private List<MissionDefinition> _catalog;

        public LocalCatalogMissionSource(List<MissionDefinition> catalog)
        {
            _catalog = catalog;
            Log.Info($"[LocalCatalogMissionSource] Loaded {catalog.Count} missions from local catalog");
        }

        public List<MissionDefinition> GetMissionsForDifficulty(MissionDifficulty difficulty)
        {
            var result = new List<MissionDefinition>();
            foreach (var mission in _catalog)
            {
                if (mission.Difficulty == difficulty)
                {
                    result.Add(mission);
                }
            }
            return result;
        }

        public MissionDefinition GetMissionById(string missionId)
        {
            foreach (var mission in _catalog)
            {
                if (mission.MissionId == missionId)
                {
                    return mission;
                }
            }
            return null;
        }
    }
}
