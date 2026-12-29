using System;
using Skyrift.Core.Ids;
using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>Default award policy: one pickup grants <see cref="CollectibleDefinition.baseValue"/> units.</summary>
    public sealed class DefaultCollectibleAwardPolicy : ICollectibleAwardPolicy
    {
        public static readonly DefaultCollectibleAwardPolicy Instance = new DefaultCollectibleAwardPolicy();

        public int ResolveAmount(CollectibleDefinition definition, in CollectContext context)
        {
            return definition != null ? Mathf.Max(0, definition.baseValue) : 0;
        }
    }

    /// <summary>Credits a currency pickup (coin, key, gem) through the reward granter (TECH_DOC §4.9).</summary>
    public sealed class CurrencyCollectibleBehaviour : ICollectibleKindBehaviour
    {
        public bool CanHandle(CollectibleDefinition definition)
        {
            return definition != null && definition.IsCurrencyKind;
        }

        public void OnCollected(CollectibleInstance instance, in CollectContext context)
        {
            CollectibleDefinition def = instance != null ? instance.Definition : null;
            if (def == null || context.Rewards == null || string.IsNullOrEmpty(def.currencyId)) return;
            if (context.AwardAmount <= 0) return;

            context.Rewards.GrantCurrency(def.currencyId, context.AwardAmount, GrantReason.Collectible);
        }
    }

    /// <summary>Activates the power-up named by the pickup (TECH_DOC §4.10).</summary>
    public sealed class PowerUpCollectibleBehaviour : ICollectibleKindBehaviour
    {
        public bool CanHandle(CollectibleDefinition definition)
        {
            return definition != null && definition.kind == CollectibleKind.PowerUpPickup;
        }

        public void OnCollected(CollectibleInstance instance, in CollectContext context)
        {
            CollectibleDefinition def = instance != null ? instance.Definition : null;
            if (def == null || context.PowerUps == null || string.IsNullOrEmpty(def.powerUpId)) return;

            context.PowerUps.TryActivate(def.powerUpId, ActivationSource.Pickup);
        }
    }

    /// <summary>Rolls the mystery box's reward table and publishes the result (TECH_DOC §4.9, §5.9).</summary>
    public sealed class MysteryBoxCollectibleBehaviour : ICollectibleKindBehaviour
    {
        public bool CanHandle(CollectibleDefinition definition)
        {
            return definition != null && definition.kind == CollectibleKind.MysteryBox;
        }

        public void OnCollected(CollectibleInstance instance, in CollectContext context)
        {
            CollectibleDefinition def = instance != null ? instance.Definition : null;
            if (def == null || context.RewardTables == null || string.IsNullOrEmpty(def.rewardTableId)) return;

            RewardGrant[] grants = context.RewardTables.RollAndGrant(
                def.rewardTableId, GrantReason.MysteryBox, context.Random, out _);

            context.Bus?.Publish(new MysteryBoxOpenedEvent(def.rewardTableId, grants));
        }
    }

    /// <summary>Advances the active letter/word collection event (TECH_DOC §4.9).</summary>
    public sealed class LetterCollectibleBehaviour : ICollectibleKindBehaviour
    {
        public bool CanHandle(CollectibleDefinition definition)
        {
            return definition != null && definition.kind == CollectibleKind.Letter;
        }

        public void OnCollected(CollectibleInstance instance, in CollectContext context)
        {
            if (instance == null) return;
            context.LetterEvents?.TryCollectLetter(instance, in context);
        }
    }

    /// <summary>
    /// Chooses one enabled <see cref="CollectionEventDefinition"/> per run (weighted by
    /// <c>selectionWeight</c>) and tracks sequential letter progress. Completion rolls the event's reward
    /// table once and publishes <see cref="WordCompletedEvent"/>.
    /// </summary>
    public sealed class CollectionEventTracker : ICollectionEventTracker
    {
        private readonly IGameDatabase _database;
        private CollectionEventDefinition _active;
        private int _nextIndex;

        public CollectionEventTracker(IGameDatabase database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public CollectionEventDefinition ActiveEvent => _active;
        public StableId NextExpectedCollectibleId
        {
            get
            {
                if (_active == null || _active.letterCollectibleIds == null) return StableId.None;
                if (_nextIndex < 0 || _nextIndex >= _active.letterCollectibleIds.Length) return StableId.None;
                return _active.letterCollectibleIds[_nextIndex];
            }
        }

        public bool IsCompleted => _active != null && _active.letterCollectibleIds != null &&
                                   _nextIndex >= _active.letterCollectibleIds.Length;

        /// <summary>Current number of letters collected for the active event (test/debug view).</summary>
        public int CollectedLetters => _nextIndex;

        /// <summary>Selects the run's event. Called once per run with the run's collectible RNG stream.</summary>
        public void SelectForRun(Skyrift.Core.Randomization.IRandomProvider random)
        {
            _active = null;
            _nextIndex = 0;

            if (_database.CollectionEvents == null || _database.CollectionEvents.Count == 0) return;

            float total = 0f;
            for (int i = 0; i < _database.CollectionEvents.Count; i++)
            {
                CollectionEventDefinition e = _database.CollectionEvents.All[i];
                if (e == null || !e.enabled || e.selectionWeight <= 0f) continue;
                if (e.letterCollectibleIds == null || e.letterCollectibleIds.Length == 0) continue;
                total += e.selectionWeight;
            }

            if (total <= 0f) return;

            float roll = random != null ? random.Value01() * total : 0f;
            float accumulated = 0f;
            CollectionEventDefinition last = null;
            for (int i = 0; i < _database.CollectionEvents.Count; i++)
            {
                CollectionEventDefinition e = _database.CollectionEvents.All[i];
                if (e == null || !e.enabled || e.selectionWeight <= 0f) continue;
                if (e.letterCollectibleIds == null || e.letterCollectibleIds.Length == 0) continue;
                last = e;
                accumulated += e.selectionWeight;
                if (roll < accumulated)
                {
                    _active = e;
                    return;
                }
            }

            _active = last;
        }

        public bool TryCollectLetter(CollectibleInstance instance, in CollectContext context)
        {
            if (_active == null || IsCompleted || instance == null || instance.Definition == null) return false;
            if (_active.letterCollectibleIds == null) return false;

            StableId expected = _active.letterCollectibleIds[_nextIndex];
            if (instance.Definition.Id != expected) return false;

            _nextIndex++;

            if (!IsCompleted) return true;

            // Word complete: grant the event reward table once and announce it. The reward table resolver
            // routes the grant through the wallet, so the event pays out through the same economy path as
            // every other reward.
            if (!string.IsNullOrEmpty(_active.rewardTableId) && context.RewardTables != null)
                context.RewardTables.RollAndGrant(_active.rewardTableId, GrantReason.WordEvent, context.Random, out _);

            context.Bus?.Publish(new WordCompletedEvent(_active.Id, _active.word));
            return true;
        }

        public void Clear()
        {
            _active = null;
            _nextIndex = 0;
        }
    }
}
