using System;
using System.Collections.Generic;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Core.Randomization;
using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>
    /// The shipped power-up engine (TECH_DOC §4.10). It interprets the data-defined stacking rules and
    /// aggregates active contributions per well-known channel; priority resolves conflicts on a channel.
    ///
    /// It is also the bridge from channels to the systems that consume them: jump and speed modifiers on
    /// the motor, the shield provider for crash absorption, invulnerability, pickup radius for the magnet,
    /// and the score multiplier. None of those systems know that power-ups exist — they only see their
    /// existing seam interfaces.
    ///
    /// Allocation: every array and wrapping object is created in the constructor or on first activation
    /// of a slot. Tick, channel reads and Snapshot are allocation-free.
    /// </summary>
    public sealed class PowerUpService : IPowerUpService, IPowerUpContext, IShieldProvider, IInvulnerabilityProvider,
        IPickupRadiusModifier, IJumpModifier, ISpeedModifier
    {
        private const int ChannelCount = 7;

        private readonly struct QueuedActivation
        {
            public readonly bool HasValue;
            public readonly ActivationSource Source;

            public QueuedActivation(bool hasValue, ActivationSource source)
            {
                HasValue = hasValue;
                Source = source;
            }
        }

        private sealed class Slot
        {
            public PowerUpDefinition Definition;
            public StableId Id;
            public bool Active;
            public int Level;
            public ActivationSource Source;
            public float DurationSeconds;
            public float ElapsedSeconds;
            public float RemainingSeconds;
            public int Charges;
            public int MaxCharges;
            public QueuedActivation Queued;
            public PowerUpEffectBehaviour Behaviour;
            public PowerUpRuntime Runtime;
        }

        private readonly IGameDatabase _database;
        private readonly IEventBus _bus;
        private readonly ILog _log;
        private readonly IScoreCalculator _score;
        private readonly BalanceConfig _balance;
        private readonly IDictionary<string, PowerUpEffectBehaviour> _behaviourOverrides;

        private readonly Slot[] _slots;
        private readonly Dictionary<StableId, int> _slotById;
        private readonly int[] _channelWinner = new int[ChannelCount];
        private readonly ActivePowerUpEntry[] _snapshotBuffer;

        private readonly Dictionary<string, IActivationCondition> _conditions =
            new Dictionary<string, IActivationCondition>(StringComparer.Ordinal);

        private IPowerUpUpgradeCurve _upgradeCurve = LevelTableUpgradeCurve.Instance;
        private IPlayerMotor _motor;
        private IRandomProvider _random;
        private bool _motorAttached;
        private int _snapshotCount;
        private float _lastScoreMultiplier = 1f;

        public PowerUpService(IGameDatabase database, IEventBus bus, ILog log, IScoreCalculator score = null,
            IDictionary<string, PowerUpEffectBehaviour> behaviourOverrides = null, IRandomProvider random = null)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
            _bus = bus;
            _log = log;
            _score = score;
            _balance = database.Balance;
            _behaviourOverrides = behaviourOverrides;
            _random = random ?? new XorshiftRandom(0x51A7u);

            int count = database.PowerUps != null ? database.PowerUps.Count : 0;
            _slots = new Slot[count];
            _slotById = new Dictionary<StableId, int>(count);
            _snapshotBuffer = new ActivePowerUpEntry[Mathf.Max(1, count)];

            for (int c = 0; c < ChannelCount; c++) _channelWinner[c] = -1;

            IReadOnlyList<PowerUpDefinition> all = database.PowerUps != null ? database.PowerUps.All : null;
            for (int i = 0; i < count; i++)
            {
                PowerUpDefinition def = all[i];
                _slots[i] = new Slot
                {
                    Definition = def,
                    Id = def.Id,
                    Runtime = new PowerUpRuntime(),
                    Behaviour = ResolveBehaviour(def)
                };
                _slotById[def.Id] = i;
            }

            if (_balance == null)
                _log?.Error(LogChannel.Gameplay, "PowerUpService constructed without a BalanceConfig; magnet and jump scaling fall back to 1.");
        }

        // ── Public configuration seams ───────────────────────────────────────────────────────────────

        public IPowerUpUpgradeCurve UpgradeCurve
        {
            get => _upgradeCurve;
            set => _upgradeCurve = value ?? LevelTableUpgradeCurve.Instance;
        }

        /// <summary>Inject the motor whose modifiers this service drives (TECH_DOC §4.4, §4.10).</summary>
        public void AttachMotor(IPlayerMotor motor)
        {
            if (_motorAttached && _motor != null)
            {
                _motor.RemoveJumpModifier(this);
                _motor.RemoveSpeedModifier(this);
            }

            _motor = motor;
            _motorAttached = motor != null;
        }

        public void RegisterCondition(string id, IActivationCondition condition)
        {
            if (string.IsNullOrEmpty(id) || condition == null) return;
            _conditions[id] = condition;
        }

        public void RegisterBehaviour(string addressOrPowerUpId, PowerUpEffectBehaviour behaviour)
        {
            if (string.IsNullOrEmpty(addressOrPowerUpId) || behaviour == null) return;
            if (_slotById.TryGetValue(addressOrPowerUpId, out int index)) _slots[index].Behaviour = behaviour;
            else if (_behaviourOverrides != null) _behaviourOverrides[addressOrPowerUpId] = behaviour;
        }

        public void SetRandom(IRandomProvider random)
        {
            if (random != null) _random = random;
        }

        // ── IPowerUpService ──────────────────────────────────────────────────────────────────────────

        public bool TryActivate(StableId powerUpId, ActivationSource source)
        {
            if (!_slotById.TryGetValue(powerUpId, out int index)) return false;
            return TryActivateSlot(_slots[index], source);
        }

        public void Deactivate(StableId powerUpId, DeactivationReason reason)
        {
            if (!_slotById.TryGetValue(powerUpId, out int index)) return;
            DeactivateSlot(_slots[index], reason, consumeQueue: true);
        }

        public bool IsActive(StableId powerUpId)
        {
            return _slotById.TryGetValue(powerUpId, out int index) && _slots[index].Active;
        }

        public float RemainingDuration(StableId powerUpId)
        {
            return _slotById.TryGetValue(powerUpId, out int index) && _slots[index].Active
                ? _slots[index].RemainingSeconds
                : 0f;
        }

        public int Charges(StableId powerUpId)
        {
            return _slotById.TryGetValue(powerUpId, out int index) && _slots[index].Active
                ? _slots[index].Charges
                : 0;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;

            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active) continue;

                slot.ElapsedSeconds += dt;
                slot.RemainingSeconds -= dt;

                PowerUpRuntime rt = slot.Runtime;
                rt.ElapsedSeconds = slot.ElapsedSeconds;
                rt.RemainingSeconds = slot.RemainingSeconds > 0f ? slot.RemainingSeconds : 0f;

                if (slot.Behaviour != null) slot.Behaviour.OnTick(rt, dt);

                if (slot.RemainingSeconds <= 0f)
                {
                    DeactivateSlot(slot, DeactivationReason.Expired, consumeQueue: true);
                }
            }

            PushScoreMultiplier();
            RebuildSnapshot();
        }

        public void ResetForRun()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                if (slot.Active) DeactivateSlot(slot, DeactivationReason.Reset, consumeQueue: false);
                slot.Queued = default;
            }

            RecomputeChannels();
            _lastScoreMultiplier = -1f; // force a publish of the baseline multiplier
            PushScoreMultiplier();
            if (_motorAttached && _motor != null)
            {
                // PlayerMotor.ResetForRun clears its modifier lists, so a run start must re-register the
                // bridge after the motor itself has been reset. RunController calls this method in that order.
                _motor.AddJumpModifier(this);
                _motor.AddSpeedModifier(this);
            }
            RebuildSnapshot();
        }

        public ActivePowerUpSnapshot Snapshot => new ActivePowerUpSnapshot(_snapshotBuffer, _snapshotCount);

        // ── Channel aggregation ──────────────────────────────────────────────────────────────────────

        /// <summary>Speed bonus as a fraction of base speed (0.25 = +25%).</summary>
        public float SpeedBonus => GetChannelValue(PowerUpChannel.Speed);

        /// <summary>Jump height bonus as a fraction of <see cref="BalanceConfig.jumpHeight"/>.</summary>
        public float JumpHeightBonusFraction => GetChannelValue(PowerUpChannel.JumpHeight);

        public float PickupRadiusBonus => GetChannelValue(PowerUpChannel.PickupRadius);
        public float ScoreMultiplier => Mathf.Max(0f, GetChannelValue(PowerUpChannel.ScoreMultiplier, 1f));
        public float CrashAbsorb => GetChannelValue(PowerUpChannel.CrashAbsorb);
        public float Invulnerability => GetChannelValue(PowerUpChannel.Invulnerability);
        public float FxIntensity => GetChannelValue(PowerUpChannel.FxIntensity);

        /// <summary>
        /// Evaluates the winning contribution for a channel at its current normalised life. Priority decides
        /// conflicts: higher <c>priority</c> wins, and catalog validation rejects ties on conflicting channels.
        /// </summary>
        public float GetChannelValue(PowerUpChannel channel, float defaultValue = 0f)
        {
            int c = (int)channel;
            if (c < 0 || c >= ChannelCount) return defaultValue;

            int winner = _channelWinner[c];
            if (winner < 0) return defaultValue;

            Slot slot = _slots[winner];
            PowerUpChannelContribution[] channels = slot.Definition.channels;
            if (channels == null || channels.Length == 0) return defaultValue;

            float value = defaultValue;
            bool found = false;
            for (int i = 0; i < channels.Length; i++)
            {
                PowerUpChannelContribution contribution = channels[i];
                if (contribution == null || contribution.channel != channel) continue;
                float evaluated = contribution.Evaluate(slot.Runtime.NormalizedLife);
                if (!found || evaluated > value)
                {
                    value = evaluated;
                    found = true;
                }
            }

            return found ? value : defaultValue;
        }

        // ── IShieldProvider / IInvulnerabilityProvider ───────────────────────────────────────────────

        public bool HasShield => FindShieldSlot() >= 0;

        public bool TryConsume()
        {
            int index = FindShieldSlot();
            if (index < 0) return false;

            Slot slot = _slots[index];
            if (slot.Charges <= 0) return false;

            slot.Charges--;
            slot.Runtime.Charges = slot.Charges;
            _bus?.Publish(new PowerUpChargeConsumedEvent(slot.Id));

            if (slot.Charges <= 0)
            {
                DeactivateSlot(slot, DeactivationReason.Consumed, consumeQueue: true);
            }
            else
            {
                RebuildSnapshot();
            }

            return true;
        }

        public bool IsInvulnerable => Invulnerability > 0f;

        private int FindShieldSlot()
        {
            int c = (int)PowerUpChannel.CrashAbsorb;
            int index = _channelWinner[c];
            if (index < 0) return -1;
            Slot slot = _slots[index];
            if (!slot.Active || slot.Charges <= 0) return -1;
            return slot.Definition.channels != null && ContainsChannel(slot.Definition, PowerUpChannel.CrashAbsorb)
                ? index
                : -1;
        }

        private static bool ContainsChannel(PowerUpDefinition definition, PowerUpChannel channel)
        {
            PowerUpChannelContribution[] channels = definition.channels;
            if (channels == null) return false;
            for (int i = 0; i < channels.Length; i++)
                if (channels[i] != null && channels[i].channel == channel) return true;
            return false;
        }

        // ── IPickupRadiusModifier ────────────────────────────────────────────────────────────────────

        public float BonusRadius => Mathf.Max(0f, PickupRadiusBonus);

        public float AttractRange
        {
            get
            {
                float bonus = BonusRadius;
                if (bonus <= 0f) return 0f;
                float scale = _balance != null ? Mathf.Max(1f, _balance.magnetRangeScale) : 1.75f;
                return bonus * scale;
            }
        }

        public float AttractSpeed => _balance != null ? _balance.pickupAttractSpeed : 18f;

        // ── IJumpModifier / ISpeedModifier ───────────────────────────────────────────────────────────

        public float HeightBonus
        {
            get
            {
                float fraction = JumpHeightBonusFraction;
                if (fraction <= 0f) return 0f;
                float baseHeight = _balance != null ? _balance.jumpHeight : 2.6f;
                return baseHeight * fraction;
            }
        }

        public float AirTimeScale => 1f;

        public float Modify(float baseSpeed, float distanceMetres)
        {
            float bonus = SpeedBonus;
            return bonus <= 0f ? baseSpeed : baseSpeed * (1f + bonus);
        }

        // ── Activation / stacking ────────────────────────────────────────────────────────────────────

        private bool TryActivateSlot(Slot slot, ActivationSource source)
        {
            PowerUpDefinition def = slot.Definition;
            if (def == null) return false;

            if (!string.IsNullOrEmpty(def.activationConditionId) &&
                _conditions.TryGetValue(def.activationConditionId, out IActivationCondition condition) &&
                !condition.CanActivate(def, this))
            {
                return false;
            }

            int level = ResolveLevel(def);
            float duration = def.baseDurationSeconds * Mathf.Max(0.01f, _upgradeCurve.DurationMultiplier(def, level));
            int charges = Mathf.Clamp(1 + _upgradeCurve.ChargeBonus(def, level), 1, Mathf.Max(1, def.maxCharges));

            if (!slot.Active)
            {
                ActivateSlot(slot, source, level, duration, charges);
                return true;
            }

            switch (def.stackingRule)
            {
                case StackingRule.RefreshDuration:
                    slot.Level = Mathf.Max(slot.Level, level);
                    slot.Source = source;
                    slot.DurationSeconds = duration;
                    slot.ElapsedSeconds = 0f;
                    slot.RemainingSeconds = duration;
                    slot.Charges = Mathf.Max(slot.Charges, charges);
                    SyncRuntime(slot);
                    RecomputeChannels();
                    PublishActivated(slot, source);
                    return true;

                case StackingRule.ExtendDuration:
                    slot.Level = Mathf.Max(slot.Level, level);
                    slot.DurationSeconds += duration;
                    slot.RemainingSeconds += duration;
                    slot.Charges = Mathf.Max(slot.Charges, charges);
                    SyncRuntime(slot);
                    PublishActivated(slot, source);
                    return true;

                case StackingRule.ReplaceWithLonger:
                    if (duration > slot.RemainingSeconds)
                    {
                        slot.Level = level;
                        slot.Source = source;
                        slot.DurationSeconds = duration;
                        slot.ElapsedSeconds = 0f;
                        slot.RemainingSeconds = duration;
                        slot.Charges = charges;
                        SyncRuntime(slot);
                        RecomputeChannels();
                        PublishActivated(slot, source);
                    }
                    return true;

                case StackingRule.AddCharges:
                {
                    int max = Mathf.Max(1, def.maxCharges);
                    if (slot.Charges >= max) return false;
                    slot.Charges = Mathf.Min(max, slot.Charges + charges);
                    slot.Level = Mathf.Max(slot.Level, level);
                    SyncRuntime(slot);
                    RebuildSnapshot();
                    return true;
                }

                case StackingRule.IgnoreWhileActive:
                    return false;

                case StackingRule.QueueUntilExpired:
                    if (slot.Queued.HasValue) return false;
                    slot.Queued = new QueuedActivation(true, source);
                    return true;

                default:
                    return false;
            }
        }

        private void ActivateSlot(Slot slot, ActivationSource source, int level, float duration, int charges)
        {
            slot.Active = true;
            slot.Level = level;
            slot.Source = source;
            slot.DurationSeconds = duration;
            slot.ElapsedSeconds = 0f;
            slot.RemainingSeconds = duration;
            slot.Charges = charges;
            slot.MaxCharges = Mathf.Max(1, slot.Definition.maxCharges);
            slot.Queued = default;

            SyncRuntime(slot);
            _motorAttachIfNeeded();

            RecomputeChannels();
            if (slot.Behaviour != null) slot.Behaviour.OnActivated(slot.Runtime, this);
            PublishActivated(slot, source);
            PushScoreMultiplier();
            RebuildSnapshot();
        }

        private void _motorAttachIfNeeded()
        {
            if (_motorAttached && _motor != null)
            {
                _motor.AddJumpModifier(this);
                _motor.AddSpeedModifier(this);
            }
        }

        private void DeactivateSlot(Slot slot, DeactivationReason reason, bool consumeQueue)
        {
            if (!slot.Active) return;

            slot.Active = false;
            slot.Runtime.IsActive = false;

            if (slot.Behaviour != null) slot.Behaviour.OnDeactivated(slot.Runtime, reason);
            _bus?.Publish(new PowerUpDeactivatedEvent(slot.Id, reason));

            QueuedActivation queued = consumeQueue ? slot.Queued : default;
            slot.Queued = default;
            slot.DurationSeconds = 0f;
            slot.ElapsedSeconds = 0f;
            slot.RemainingSeconds = 0f;
            slot.Charges = 0;
            slot.Runtime.ElapsedSeconds = 0f;
            slot.Runtime.RemainingSeconds = 0f;
            slot.Runtime.Charges = 0;

            RecomputeChannels();
            PushScoreMultiplier();
            RebuildSnapshot();

            // QueueUntilExpired: the next activation begins the moment the previous one ends, with no gap.
            if (queued.HasValue) TryActivateSlot(slot, queued.Source);
        }

        private void PublishActivated(Slot slot, ActivationSource source)
        {
            _bus?.Publish(new PowerUpActivatedEvent(slot.Id, source, slot.Level));
        }

        private void SyncRuntime(Slot slot)
        {
            PowerUpRuntime rt = slot.Runtime;
            rt.Definition = slot.Definition;
            rt.Source = slot.Source;
            rt.Level = slot.Level;
            rt.DurationSeconds = slot.DurationSeconds;
            rt.ElapsedSeconds = slot.ElapsedSeconds;
            rt.RemainingSeconds = slot.RemainingSeconds;
            rt.Charges = slot.Charges;
            rt.MaxCharges = slot.MaxCharges;
            rt.IsActive = slot.Active;
        }

        private int ResolveLevel(PowerUpDefinition definition)
        {
            int maxLevel = definition.levelTable != null ? Mathf.Max(1, definition.levelTable.MaxLevel) : 1;
            // M2 has no upgrade UI yet; progression supplies the level through SetPowerUpLevel or a
            // custom IPowerUpUpgradeCurve. A power-up that has not been upgraded is level 1.
            int level = _levelOverrides != null && _levelOverrides.TryGetValue(definition.Id, out int configured)
                ? configured
                : _levelProvider != null ? _levelProvider(definition.Id) : 1;
            return Mathf.Clamp(level, 1, maxLevel);
        }

        private Func<StableId, int> _levelProvider;
        private Dictionary<StableId, int> _levelOverrides;

        public void SetLevelProvider(Func<StableId, int> provider)
        {
            _levelProvider = provider;
        }

        public void SetLevel(StableId powerUpId, int level)
        {
            _levelOverrides ??= new Dictionary<StableId, int>(4);
            _levelOverrides[powerUpId] = level;
        }

        public int GetUpgradeCost(StableId powerUpId, int level)
        {
            return _slotById.TryGetValue(powerUpId, out int index)
                ? _upgradeCurve.UpgradeCost(_slots[index].Definition, level)
                : 0;
        }

        // ── Channel bookkeeping ──────────────────────────────────────────────────────────────────────

        private void RecomputeChannels()
        {
            for (int c = 0; c < ChannelCount; c++) _channelWinner[c] = -1;

            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active) continue;

                PowerUpChannelContribution[] channels = slot.Definition.channels;
                if (channels == null) continue;

                for (int k = 0; k < channels.Length; k++)
                {
                    PowerUpChannelContribution contribution = channels[k];
                    if (contribution == null) continue;
                    int c = (int)contribution.channel;
                    if (c < 0 || c >= ChannelCount) continue;

                    int current = _channelWinner[c];
                    if (current < 0 || slot.Definition.priority > _slots[current].Definition.priority)
                        _channelWinner[c] = i;
                }
            }
        }

        private void PushScoreMultiplier()
        {
            if (_score == null) return;

            float multiplier = ScoreMultiplier;
            if (Mathf.Abs(multiplier - _lastScoreMultiplier) <= 1e-4f) return;

            _lastScoreMultiplier = multiplier;
            _score.OnPowerUpMultiplierChanged(multiplier);
        }

        private void RebuildSnapshot()
        {
            _snapshotCount = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Active) continue;

                _snapshotBuffer[_snapshotCount++] = new ActivePowerUpEntry(
                    slot.Id, slot.Source, slot.Level, slot.RemainingSeconds > 0f ? slot.RemainingSeconds : 0f,
                    slot.DurationSeconds, slot.Charges, slot.MaxCharges);
            }
        }

        private PowerUpEffectBehaviour ResolveBehaviour(PowerUpDefinition definition)
        {
            if (definition == null) return null;

            if (!string.IsNullOrEmpty(definition.Id.Value))
            {
                if (_behaviourOverrides != null && _behaviourOverrides.TryGetValue(definition.Id.Value, out PowerUpEffectBehaviour byId) && byId != null)
                    return byId;
            }

            if (!string.IsNullOrEmpty(definition.effectBehaviourAddress))
            {
                if (_behaviourOverrides != null &&
                    _behaviourOverrides.TryGetValue(definition.effectBehaviourAddress, out PowerUpEffectBehaviour byAddress) &&
                    byAddress != null)
                    return byAddress;

                // M2 resolves content from the local catalog, which carries no Addressables group yet.
                // A designer using the behaviour extension point registers it by id or address before the
                // run starts (RegisterBehaviour); an unresolved address is reported rather than fatal.
                _log?.Warn(LogChannel.Gameplay,
                    $"Power-up '{definition.Id.Value}' references effect behaviour '{definition.effectBehaviourAddress}', " +
                    "which is not registered in M2. Channel contributions still apply.");
            }

            return null;
        }

        // ── IPowerUpContext ──────────────────────────────────────────────────────────────────────────

        public IGameDatabase Database => _database;
        public IEventBus Bus => _bus;
        public IPlayerMotor Motor => _motor;
        public IScoreCalculator Score => _score;
        public IPowerUpService PowerUps => this;
        public IRandomProvider Random => _random;
        public ILog Log => _log;
    }
}
