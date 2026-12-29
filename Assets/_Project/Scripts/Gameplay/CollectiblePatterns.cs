using Skyrift.Core.Ids;
using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>Stable ids of the shipped <see cref="ICollectiblePattern"/> implementations (TECH_DOC §4.9).</summary>
    public static class CollectiblePatternIds
    {
        public const string Line = "line";
        public const string Arc = "arc";
        public const string OverObstacle = "over_obstacle";
        public const string OverObstacleAlias = "over-obstacle";
        public const string Zigzag = "zigzag";
        public const string Cluster = "cluster";
    }

    /// <summary>Helpers shared by shipped and custom patterns.</summary>
    public static class CollectiblePatternUtil
    {
        /// <summary>Clamps an authored item count to a bounded range so a bad JSON value cannot flood a chunk.</summary>
        public const int MaxItemsPerLane = 32;

        public static int ClampCount(in PatternContext ctx)
        {
            int count = ctx.Params != null ? ctx.Params.count : 1;
            return Mathf.Clamp(count, 1, MaxItemsPerLane);
        }

        public static float Spacing(in PatternContext ctx)
        {
            float spacing = ctx.Params != null ? ctx.Params.spacing : 2f;
            float min = ctx.Pattern != null ? ctx.Pattern.minSpacingMetres : 0f;
            return Mathf.Max(0.1f, Mathf.Max(spacing, min));
        }

        /// <summary>Picks one collectible id from the pattern's weighted list, consuming one RNG draw when needed.</summary>
        public static StableId PickCollectible(in PatternContext ctx)
        {
            string[] ids = ctx.Pattern != null ? ctx.Pattern.collectibleIds : null;
            if (ids == null || ids.Length == 0) return StableId.None;
            if (ids.Length == 1) return ids[0];

            float[] weights = ctx.Params != null ? ctx.Params.weights : null;
            bool weighted = weights != null && weights.Length == ids.Length;

            float total = 0f;
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i])) continue;
                float weight = weighted ? Mathf.Max(0f, weights[i]) : 1f;
                total += weight;
            }

            if (total <= 0f)
            {
                for (int i = 0; i < ids.Length; i++)
                    if (!string.IsNullOrEmpty(ids[i])) return ids[i];
                return StableId.None;
            }

            float roll = ctx.Random != null ? ctx.Random.Value01() * total : 0f;
            float accumulated = 0f;
            StableId last = StableId.None;
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i])) continue;
                float weight = weighted ? Mathf.Max(0f, weights[i]) : 1f;
                if (weight <= 0f) continue;
                last = ids[i];
                accumulated += weight;
                if (roll < accumulated) return ids[i];
            }

            return last;
        }

        public static int RandomLane(in PatternContext ctx)
        {
            if (ctx.LaneCount <= 1) return 0;
            return ctx.Random != null ? ctx.Random.Range(0, ctx.LaneCount) : ctx.ClampLane(ctx.BaseLane);
        }

        public static bool TryPlaceZ(in PatternContext ctx, float z, out float clamped)
        {
            float maxZ = Mathf.Max(0.5f, ctx.ChunkLength - 0.5f);
            if (z < 0.5f || z > maxZ)
            {
                clamped = Mathf.Clamp(z, 0.5f, maxZ);
                return false;
            }

            clamped = z;
            return true;
        }
    }

    /// <summary>Common lane fan-out for the linear shapes. Each lane receives its own row/arc of pickups.</summary>
    internal static class LinearPatternEmitter
    {
        internal enum Shape
        {
            Line = 0,
            Arc,
            OverObstacle
        }

        internal static void Emit(in PatternContext ctx, ICollectibleEmit sink, Shape shape)
        {
            switch (ctx.LaneMode)
            {
                case CollectibleLaneMode.AllLanes:
                    for (int lane = 0; lane < ctx.LaneCount; lane++)
                        EmitLane(in ctx, sink, shape, lane);
                    break;

                case CollectibleLaneMode.RandomLane:
                    EmitLane(in ctx, sink, shape, CollectiblePatternUtil.RandomLane(in ctx));
                    break;

                default:
                    EmitLane(in ctx, sink, shape, ctx.ClampLane(ctx.BaseLane));
                    break;
            }
        }

        private static void EmitLane(in PatternContext ctx, ICollectibleEmit sink, Shape shape, int lane)
        {
            int count = CollectiblePatternUtil.ClampCount(in ctx);
            float spacing = CollectiblePatternUtil.Spacing(in ctx);
            float z0 = ctx.ZOffset + (ctx.Params != null ? ctx.Params.zStart : 0f);
            float height = ctx.Params != null ? ctx.Params.height : 0f;
            float peak = height > 0f ? height : (shape == Shape.Arc ? 2f : 2.4f);

            for (int i = 0; i < count; i++)
            {
                float z = z0 + i * spacing;
                if (!CollectiblePatternUtil.TryPlaceZ(in ctx, z, out float placedZ)) break;

                float y;
                switch (shape)
                {
                    case Shape.Arc:
                    {
                        float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                        y = peak * Mathf.Sin(Mathf.PI * t);
                        break;
                    }

                    case Shape.OverObstacle:
                    {
                        // Flat-topped arch: sqrt(sin) keeps the pickups above the obstacle's roof for longer
                        // than a pure sine, so the line reads as "jump over this", not "touch the apex".
                        float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                        y = peak * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)));
                        break;
                    }

                    default:
                        y = height;
                        break;
                }

                StableId id = CollectiblePatternUtil.PickCollectible(in ctx);
                if (!id.IsValid) continue;
                sink.Emit(id, lane, placedZ, y);
            }
        }
    }

    /// <summary>A straight row of pickups along the lane; optional constant height.</summary>
    public sealed class LineCollectiblePattern : ICollectiblePattern
    {
        public void Emit(in PatternContext ctx, ICollectibleEmit sink)
        {
            if (sink == null) return;
            LinearPatternEmitter.Emit(in ctx, sink, LinearPatternEmitter.Shape.Line);
        }
    }

    /// <summary>A sine-shaped trail peaking at <see cref="CollectiblePatternParams.height"/>.</summary>
    public sealed class ArcCollectiblePattern : ICollectiblePattern
    {
        public void Emit(in PatternContext ctx, ICollectibleEmit sink)
        {
            if (sink == null) return;
            LinearPatternEmitter.Emit(in ctx, sink, LinearPatternEmitter.Shape.Arc);
        }
    }

    /// <summary>An arch that holds its peak height over an obstacle before descending.</summary>
    public sealed class OverObstacleCollectiblePattern : ICollectiblePattern
    {
        public void Emit(in PatternContext ctx, ICollectibleEmit sink)
        {
            if (sink == null) return;
            LinearPatternEmitter.Emit(in ctx, sink, LinearPatternEmitter.Shape.OverObstacle);
        }
    }

    /// <summary>Pickups alternating between the base lane minus and plus <see cref="CollectiblePatternParams.laneSpan"/>.</summary>
    public sealed class ZigzagCollectiblePattern : ICollectiblePattern
    {
        public void Emit(in PatternContext ctx, ICollectibleEmit sink)
        {
            if (sink == null) return;

            int count = CollectiblePatternUtil.ClampCount(in ctx);
            float spacing = CollectiblePatternUtil.Spacing(in ctx);
            float z0 = ctx.ZOffset + (ctx.Params != null ? ctx.Params.zStart : 0f);
            float height = ctx.Params != null ? ctx.Params.height : 0f;
            int span = ctx.Params != null ? Mathf.Max(0, ctx.Params.laneSpan) : 1;

            int baseLane;
            switch (ctx.LaneMode)
            {
                case CollectibleLaneMode.AllLanes:
                case CollectibleLaneMode.RandomLane:
                    baseLane = CollectiblePatternUtil.RandomLane(in ctx);
                    break;
                default:
                    baseLane = ctx.ClampLane(ctx.BaseLane);
                    break;
            }

            for (int i = 0; i < count; i++)
            {
                float z = z0 + i * spacing;
                if (!CollectiblePatternUtil.TryPlaceZ(in ctx, z, out float placedZ)) break;

                int delta = span > 0 ? ((i & 1) == 0 ? -span : span) : 0;
                int lane = ctx.ClampLane(baseLane + delta);
                StableId id = CollectiblePatternUtil.PickCollectible(in ctx);
                if (!id.IsValid) continue;
                sink.Emit(id, lane, placedZ, height);
            }
        }
    }

    /// <summary>
    /// A compact grid of pickups: <see cref="CollectiblePatternParams.columns"/> lanes wide and
    /// <c>ceil(count / columns)</c> rows deep.
    /// </summary>
    public sealed class ClusterCollectiblePattern : ICollectiblePattern
    {
        public void Emit(in PatternContext ctx, ICollectibleEmit sink)
        {
            if (sink == null) return;

            int count = CollectiblePatternUtil.ClampCount(in ctx);
            float spacing = CollectiblePatternUtil.Spacing(in ctx);
            float z0 = ctx.ZOffset + (ctx.Params != null ? ctx.Params.zStart : 0f);
            float height = ctx.Params != null ? ctx.Params.height : 0f;
            int columns = Mathf.Clamp(ctx.Params != null ? ctx.Params.columns : 1, 1, Mathf.Max(1, ctx.LaneCount));

            int baseLane = ctx.LaneMode == CollectibleLaneMode.RandomLane
                ? CollectiblePatternUtil.RandomLane(in ctx)
                : ctx.ClampLane(ctx.BaseLane);

            int startLane = Mathf.Clamp(baseLane - (columns - 1) / 2, 0, Mathf.Max(0, ctx.LaneCount - columns));

            for (int i = 0; i < count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                float z = z0 + row * spacing;
                if (!CollectiblePatternUtil.TryPlaceZ(in ctx, z, out float placedZ)) break;

                int lane = ctx.ClampLane(startLane + column);
                StableId id = CollectiblePatternUtil.PickCollectible(in ctx);
                if (!id.IsValid) continue;
                sink.Emit(id, lane, placedZ, height);
            }
        }
    }
}
