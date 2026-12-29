using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>Which lane(s) a pattern emits into (TECH_DOC §5.7).</summary>
    public enum CollectibleLaneMode
    {
        SingleLane = 0,
        AllLanes,
        RandomLane
    }

    /// <summary>
    /// A reusable collectible layout (TECH_DOC §5.7). <see cref="patternId"/> selects an
    /// <c>ICollectiblePattern</c> implementation; the layout numbers live in <see cref="paramsJson"/> and
    /// are parsed once at composition time, never on the spawn path.
    /// </summary>
    [CreateAssetMenu(fileName = "CollectiblePatternDefinition", menuName = "Skyrift/Collectibles/Pattern")]
    public sealed class CollectiblePatternDefinition : DefinitionBase
    {
        [Tooltip("Resolves to an ICollectiblePattern implementation (line, arc, over_obstacle, zigzag, cluster).")]
        public string patternId = "line";

        [Tooltip("Collectible definitions this pattern emits; one is chosen by the pattern's own weighting.")]
        public string[] collectibleIds = Array.Empty<string>();

        public CollectibleLaneMode laneMode = CollectibleLaneMode.SingleLane;

        [Tooltip("Minimum spacing between emitted pickups in metres.")]
        [Min(0.5f)] public float minSpacingMetres = 1.6f;

        [Tooltip("Pattern parameter JSON (e.g. {\"count\":5,\"zStart\":8,\"spacing\":2.2,\"height\":2.0}).")]
        [TextArea] public string paramsJson = "{\"count\":5,\"zStart\":8,\"spacing\":2.2,\"height\":0}";

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(CollectiblePatternDefinition);

            if (string.IsNullOrEmpty(patternId)) report.Error(t, Id, "pattern_id", "patternId is required.");
            if (collectibleIds == null || collectibleIds.Length == 0)
                report.Error(t, Id, "collectibles", "At least one collectible id is required.");
            if (minSpacingMetres <= 0f) report.Error(t, Id, "spacing", "minSpacingMetres must be > 0.");

            if (!string.IsNullOrEmpty(paramsJson) && !IsValidJson(paramsJson))
                report.Error(t, Id, "params_json", "paramsJson must be valid JSON.");
        }

        private static bool IsValidJson(string json)
        {
            try
            {
                JToken.Parse(json);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>One place a chunk references a pattern (TECH_DOC §5.4 <c>collectiblePatterns</c>).</summary>
    [Serializable]
    public sealed class CollectiblePatternRef
    {
        [Tooltip("CollectiblePatternDefinition id.")]
        public string patternId;

        [Tooltip("Lane used by SingleLane patterns. Ignored by AllLanes/RandomLane.")]
        [Range(0, 7)] public int lane = 1;

        [Tooltip("Extra offset in metres from the chunk's start edge, added to the pattern's zStart.")]
        [Min(0f)] public float zOffset;

        [Tooltip("Required refs always spawn; optional refs roll spawnChance.")]
        public bool required = true;

        [Range(0f, 1f)] public float spawnChance = 1f;
    }

    /// <summary>
    /// Parsed pattern parameters, built once when the catalog loads. Absent keys fall back to the
    /// defaults here so a definition can omit parameters it does not use.
    /// </summary>
    public sealed class CollectiblePatternParams
    {
        public int count = 5;
        public float zStart = 8f;
        public float spacing = 2.2f;
        public float height;
        public int laneSpan = 1;
        public int columns = 3;
        public float[] weights;

        private static readonly string[] Fields = { "count", "zStart", "spacing", "height", "laneSpan", "columns", "weights" };

        /// <summary>Parses a definition's JSON. Called at composition time; may allocate.</summary>
        public static CollectiblePatternParams Parse(string json)
        {
            var result = new CollectiblePatternParams();
            if (string.IsNullOrEmpty(json)) return result;

            try
            {
                JObject obj = JObject.Parse(json);
                result.count = Mathf.Max(1, obj.Value<int?>("count") ?? result.count);
                result.zStart = obj.Value<float?>("zStart") ?? result.zStart;
                result.spacing = Mathf.Max(0.1f, obj.Value<float?>("spacing") ?? result.spacing);
                result.height = obj.Value<float?>("height") ?? result.height;
                result.laneSpan = Mathf.Max(0, obj.Value<int?>("laneSpan") ?? result.laneSpan);
                result.columns = Mathf.Max(1, obj.Value<int?>("columns") ?? result.columns);

                JArray weightArray = obj["weights"] as JArray;
                if (weightArray != null && weightArray.Count > 0)
                {
                    result.weights = new float[weightArray.Count];
                    for (int i = 0; i < weightArray.Count; i++)
                        result.weights[i] = Mathf.Max(0f, weightArray[i].Value<float>());
                }
            }
            catch
            {
                // Validation already reported invalid JSON; the defaults keep the run alive in PROD.
            }

            return result;
        }
    }
}
