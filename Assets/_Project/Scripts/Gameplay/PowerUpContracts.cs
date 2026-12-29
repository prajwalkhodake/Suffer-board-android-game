using System;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Core.Randomization;
using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>Who asked for a power-up activation (TECH_DOC §4.10, §10 analytics).</summary>
    public enum ActivationSource
    {
        None = 0,
        Pickup,
        Shop,
        Ad,
        Event,
        Reward,
        Continue,
        Debug
    }

    /// <summary>Why an active power-up ended.</summary>
    public enum DeactivationReason
    {
        Expired = 0,
        Consumed,
        Manual,
        Replaced,
        Reset,
        RunEnded
    }

    /// <summary>A power-up became active (or was re-activated under a stacking rule).</summary>
    public readonly struct PowerUpActivatedEvent : IGameEvent
    {
        public readonly StableId PowerUpId;
        public readonly ActivationSource Source;
        public readonly int Level;

        public PowerUpActivatedEvent(StableId powerUpId, ActivationSource source, int level)
        {
            PowerUpId = powerUpId;
            Source = source;
            Level = level;
        }

        public StableId Id => PowerUpId;
    }

    /// <summary>A power-up stopped being active.</summary>
    public readonly struct PowerUpDeactivatedEvent : IGameEvent
    {
        public readonly StableId PowerUpId;
        public readonly DeactivationReason Reason;

        public PowerUpDeactivatedEvent(StableId powerUpId, DeactivationReason reason)
        {
            PowerUpId = powerUpId;
            Reason = reason;
        }
    }

    /// <summary>One charge of a charge-based power-up (shield/absorb) was spent.</summary>
    public readonly struct PowerUpChargeConsumedEvent : IGameEvent
    {
        public readonly StableId PowerUpId;

        public PowerUpChargeConsumedEvent(StableId powerUpId)
        {
            PowerUpId = powerUpId;
        }
    }

    /// <summary>Allocation-free HUD row for one active power-up.</summary>
    public readonly struct ActivePowerUpEntry
    {
        public readonly StableId PowerUpId;
        public readonly ActivationSource Source;
        public readonly int Level;
        public readonly float RemainingSeconds;
        public readonly float DurationSeconds;
        public readonly int Charges;
        public readonly int MaxCharges;

        public ActivePowerUpEntry(StableId powerUpId, ActivationSource source, int level, float remainingSeconds,
            float durationSeconds, int charges, int maxCharges)
        {
            PowerUpId = powerUpId;
            Source = source;
            Level = level;
            RemainingSeconds = remainingSeconds;
            DurationSeconds = durationSeconds;
            Charges = charges;
            MaxCharges = maxCharges;
        }

        public float NormalizedRemaining => DurationSeconds > 0f ? Mathf.Clamp01(RemainingSeconds / DurationSeconds) : 0f;
    }

    /// <summary>
    /// Non-allocating view of the active power-ups (TECH_DOC §4.10). Backed by a buffer the service owns
    /// and rewrites in place; a consumer must not retain it across frames.
    /// </summary>
    public readonly struct ActivePowerUpSnapshot
    {
        private readonly ActivePowerUpEntry[] _buffer;
        private readonly int _count;

        public ActivePowerUpSnapshot(ActivePowerUpEntry[] buffer, int count)
        {
            _buffer = buffer;
            _count = count;
        }

        public int Count => _count;

        public ActivePowerUpEntry this[int index] => _buffer[index];

        public bool TryGet(StableId powerUpId, out ActivePowerUpEntry entry)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_buffer[i].PowerUpId == powerUpId)
                {
                    entry = _buffer[i];
                    return true;
                }
            }

            entry = default;
            return false;
        }
    }

    /// <summary>Live state of one active power-up, passed to a custom <see cref="PowerUpEffectBehaviour"/>.</summary>
    public sealed class PowerUpRuntime
    {
        public PowerUpDefinition Definition { get; internal set; }
        public StableId Id => Definition != null ? Definition.Id : StableId.None;
        public ActivationSource Source { get; internal set; }
        public int Level { get; internal set; }
        public float DurationSeconds { get; internal set; }
        public float ElapsedSeconds { get; internal set; }
        public float RemainingSeconds { get; internal set; }
        public int Charges { get; internal set; }
        public int MaxCharges { get; internal set; }
        public bool IsActive { get; internal set; }

        /// <summary>0 at activation, 1 at expiry — the X axis of a channel contribution curve.</summary>
        public float NormalizedLife => DurationSeconds > 0f ? Mathf.Clamp01(ElapsedSeconds / DurationSeconds) : 1f;

        public float NormalizedRemaining => 1f - NormalizedLife;

        internal void Clear()
        {
            Definition = null;
            Source = ActivationSource.None;
            Level = 0;
            DurationSeconds = 0f;
            ElapsedSeconds = 0f;
            RemainingSeconds = 0f;
            Charges = 0;
            MaxCharges = 0;
            IsActive = false;
        }
    }

    /// <summary>Everything a custom power-up effect may read (TECH_DOC §4.10, §4.14 extension points).</summary>
    public interface IPowerUpContext
    {
        IGameDatabase Database { get; }
        IEventBus Bus { get; }
        IPlayerMotor Motor { get; }
        IScoreCalculator Score { get; }
        IPowerUpService PowerUps { get; }
        IRandomProvider Random { get; }
        ILog Log { get; }
    }

    /// <summary>
    /// Pluggable power-up mechanic (TECH_DOC §4.10 extension point). A power-up touching only the
    /// well-known channels needs no behaviour at all; this exists for mechanics that require code.
    /// </summary>
    public abstract class PowerUpEffectBehaviour : ScriptableObject
    {
        public virtual void OnActivated(PowerUpRuntime rt, IPowerUpContext ctx) { }
        public virtual void OnTick(PowerUpRuntime rt, float dt) { }
        public virtual void OnDeactivated(PowerUpRuntime rt, DeactivationReason reason) { }
    }

    /// <summary>Gate that can refuse an activation from data (<c>PowerUpDefinition.activationConditionId</c>).</summary>
    public interface IActivationCondition
    {
        bool CanActivate(PowerUpDefinition definition, IPowerUpContext context);
    }

    /// <summary>Resolves level-scaled parameters (TECH_DOC §4.10 extension point).</summary>
    public interface IPowerUpUpgradeCurve
    {
        float DurationMultiplier(PowerUpDefinition definition, int level);
        int ChargeBonus(PowerUpDefinition definition, int level);
        int UpgradeCost(PowerUpDefinition definition, int level);
    }

    /// <summary>Default curve: reads the definition's authored <see cref="PowerUpLevelTable"/>.</summary>
    public sealed class LevelTableUpgradeCurve : IPowerUpUpgradeCurve
    {
        public static readonly LevelTableUpgradeCurve Instance = new LevelTableUpgradeCurve();

        public float DurationMultiplier(PowerUpDefinition definition, int level)
        {
            PowerUpLevelEntry entry = definition != null ? definition.levelTable?.EntryFor(level) : null;
            return entry != null && entry.durationMultiplier > 0f ? entry.durationMultiplier : 1f;
        }

        public int ChargeBonus(PowerUpDefinition definition, int level)
        {
            PowerUpLevelEntry entry = definition != null ? definition.levelTable?.EntryFor(level) : null;
            return entry != null ? Mathf.Max(0, entry.chargeBonus) : 0;
        }

        public int UpgradeCost(PowerUpDefinition definition, int level)
        {
            PowerUpLevelEntry entry = definition != null ? definition.levelTable?.EntryFor(level) : null;
            return entry != null ? Mathf.Max(0, entry.upgradeCost) : 0;
        }
    }

    /// <summary>The one activation/lifetime/stacking engine for every power-up (TECH_DOC §4.10).</summary>
    public interface IPowerUpService
    {
        bool TryActivate(StableId powerUpId, ActivationSource source);
        void Deactivate(StableId powerUpId, DeactivationReason reason);
        bool IsActive(StableId powerUpId);
        float RemainingDuration(StableId powerUpId);
        int Charges(StableId powerUpId);
        void Tick(float dt);
        void ResetForRun();
        ActivePowerUpSnapshot Snapshot { get; }
    }
}
