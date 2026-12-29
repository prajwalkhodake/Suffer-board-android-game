using Skyrift.Core.Pooling;
using Skyrift.Data;
using Skyrift.Track;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>
    /// One pooled pickup in the world (TECH_DOC §4.9). Parented to the chunk that spawned it, so it rides
    /// the chunk's re-basing on origin shifts and is returned to the pool when the chunk recycles or the
    /// player collects it. It carries no collider: pickup detection is an analytic radius check.
    /// </summary>
    public sealed class CollectibleInstance : PooledEntity, IAttractorSink
    {
        public CollectibleDefinition Definition { get; private set; }
        public ChunkRoot Chunk { get; private set; }
        public bool IsCollected { get; private set; }
        public bool IsAttracted { get; private set; }
        public int Lane { get; private set; }

        /// <summary>Absolute run distance this pickup sits at when spawned (chunk start + local Z).</summary>
        public double SpawnDistance { get; private set; }

        public void Bind(CollectibleDefinition definition, ChunkRoot chunk, int lane, Vector3 localPosition, double spawnDistance)
        {
            Definition = definition;
            Chunk = chunk;
            Lane = lane;
            SpawnDistance = spawnDistance;
            IsCollected = false;
            IsAttracted = false;

            Transform t = CachedTransform != null ? CachedTransform : transform;
            t.localPosition = localPosition;
            t.localRotation = Quaternion.identity;
        }

        public void MarkCollected()
        {
            IsCollected = true;
        }

        /// <summary>Moves this pickup toward a world-space target by at most <paramref name="strength"/> metres.</summary>
        public void AttractTo(Vector3 target, float strength)
        {
            if (IsCollected || strength <= 0f) return;

            Transform t = CachedTransform != null ? CachedTransform : transform;
            Transform parent = t.parent;
            Vector3 localTarget = parent != null ? parent.InverseTransformPoint(target) : target;
            t.localPosition = Vector3.MoveTowards(t.localPosition, localTarget, strength);
            IsAttracted = true;
        }

        public override void OnSpawned()
        {
            IsCollected = false;
            IsAttracted = false;
            Definition = null;
            Chunk = null;
            Lane = 0;
            SpawnDistance = 0d;
        }

        public override void OnDespawned()
        {
            IsCollected = false;
            IsAttracted = false;
            Definition = null;
            Chunk = null;
            Lane = 0;
            SpawnDistance = 0d;
        }
    }
}
