# ADR-0016 — M2 contract reconciliation: collectibles, power-ups, scoring, continue, rewards

- **Status:** Accepted
- **Date:** 2026-12-29
- **Contract:** `TECH_DOC.md` §4.9, §4.10, §4.11, §4.12, §4.13, §5.6, §5.7, §5.8, §5.9, §5.9.1 (revision 1.0.3)
- **Refines:** ADR-0008 (power-up engine), ADR-0002 (assembly modularity)

## Context

M2 implemented the collectible, power-up, scoring, reward and continue contracts written in revision 1.0.2.
Building them surfaced five places where the contract text and the code that actually ships disagree. Left
uncorrected, every future module and assistant would bind to signatures that do not exist or to dependency
arrows the assembly graph forbids.

1. **Currency ids.** §4.13 typed `currencyId` as `StableId`. The wallet, ledger, reward bundles and
   `CurrencyChangedEvent` are keyed by plain string ids (`CurrencyIds.Coins/Keys/Gems`, stored in JSON as
   keys). Wrapping them in `StableId` would add a struct to every ledger row and save key for no consumer
   benefit: currency ids are validated by the reward/catalog layer, not by the wallet.
2. **Where the reward contracts live.** §4.13 placed `IRewardGranter` in Economy while also saying Gameplay
   consumes it. The assembly DAG (§3.3) makes Gameplay → Economy illegal. Rewards therefore live in
   `Skyrift.Data`; Economy implements them and `IRewardTableResolver` alongside the wallet. `IRewardGranter`
   also needs a synchronous single-currency and bundle path: the per-coin collection call cannot allocate a
   `Task<Result>`, and mystery boxes/word events grant synchronously inside the collect tick.
3. **`PowerUpDefinition.effectBehaviourAddress`.** §5.8 marked it required, while §7.2 says a power-up whose
   channels suffice needs no behaviour class at all. M2's five power-ups are channel-only; an empty address
   must be legal. The validator warns (not errors) when an unresolved address is present.
4. **Where the production continue policy lives.** §4.12 says the controller "only asks
   `IContinueOfferPolicy`", but the real policy spends keys through `IWallet` and shows a rewarded ad —
   neither of which Gameplay may reference. The policy interface stays in Gameplay; the shipped
   `EconomyContinueOfferPolicy` lives in `Skyrift.Bootstrap`, which is allowed to see Economy and Services,
   and takes `IContinueAdProvider` as the ad seam. The greybox-only `DebugContinueOfferPolicy` remains behind
   the dev/editor switch and is never selected in a release build.
5. **Collectible pipeline detail.** The shipped collect path needs a context bundle and two extension
   seams that §4.9 only named in prose: `CollectContext` (readonly struct carrying services, RNG, award
   amount and the letter tracker), `ICollectibleKindBehaviour` / `ICollectibleAwardPolicy` (award routing per
   kind and amount resolution), `ICollectionEventTracker` (word progress), `ICollectibleEmit` (pattern sink),
   plus the radius/invulnerability seams the spawner and sensor consume. `CollectibleCollectedEvent` carries
   an optional third field, `CollectibleId`. Scoring gains `Multiplier`, `BreakCombo`,
   `SetMissionSetsCompleted` and contributor/modifier registration on `IScoreCalculator` — the §4.11 list
   was the minimum, not the full surface. The wording event schema (`CollectionEventDefinition`) was
   implied by §4.9 but had no table; it is added as §5.9.1. `ChunkDefinition.collectiblePatterns` rows and
   pattern parameter keys are spelled out in §5.7.

## Decision

1. Currency ids are strings (`Skyrift.Data.CurrencyIds`). `IWallet` exposes `Get`, `TrySpend`, `Grant`,
   `Snapshot`, `Ledger`, `LedgerCursor`, `Restore` and `Changed` over string ids. Ledger rows and events
   carry string ids.
2. `RewardBundle`, `RewardGrant`, `IRewardGranter`, `IRewardTableResolver` and `IRewardItemSink` live in
   `Skyrift.Data`. `IRewardGranter` offers `GrantCurrency`, `GrantBundle` and `GrantAsync`; the resolver
   offers `RollAndGrant` and the non-granting preview `TryRollBundle`. Economy owns the implementations;
   Gameplay never sees Economy.
3. `effectBehaviourAddress` is optional. A power-up with no custom mechanics declares only `channels` (and a
   level table); a power-up with new mechanics sets the address to a `PowerUpEffectBehaviour` asset and the
   service logs a warning when it cannot resolve one.
4. `IContinueOfferPolicy` stays the Gameplay-side port. The production implementation is
   `EconomyContinueOfferPolicy` in `Skyrift.Bootstrap` (wallet spend, escalating cost, Remote Config scale,
   `IContinueAdProvider`). A debug/free policy is selectable only under the editor/development switch.
5. The collectible contracts in §4.9, the `IScoreCalculator` surface in §4.11, the field tables in §5.6–§5.9
   and the new §5.9.1 `CollectionEventDefinition` table are the shipped API. Pattern implementation ids are
   `line`, `arc`, `over_obstacle` (with alias `over-obstacle`), `zigzag`, `cluster`; unknown ids are a
   catalog error.

No assembly edge, save schema version or published event name changes. All changes are additive or correct
the type/owner of an existing contract.

## Consequences

### Positive

- Gameplay awards pickups and word rewards with no reference to Economy, preserving the DAG.
- A channel-only power-up is genuinely data-only; §7.2's playbook is true again.
- The production continue policy can spend keys and call an ad adapter without leaking Services into
  Gameplay.
- The collect tick stays allocation-free on the coin path while boxes/words may allocate.

### Trade-off

- Currency ids are not `StableId`-checked at the wallet boundary; bad ids are caught by validation and by
  `TrySpend`/`Grant` returning zero rather than throwing on the hot path.
- `IScoreCalculator` is wider than the original five-method sketch, so test doubles implement more members.
- Bootstrap now owns one gameplay-facing policy class, so a continue-pricing change touches Bootstrap wiring
  rather than only Economy.

## Alternatives rejected

- **Move Economy below Data so Gameplay can reference it directly.** Inverts the DAG and drags ledger/save
  concerns into the gameplay simulation; rejected.
- **Keep `IRewardGranter` in Economy and let Gameplay reference Economy.** Violates ADR-0002 and would make
  the gameplay assembly depend on persistence-facing types.
- **Make `effectBehaviourAddress` mandatory and ship empty behaviour assets for the five M2 power-ups.**
  Adds assets that do nothing and contradicts §7.2's "stop, it is done" rule.
- **Put the real continue policy in Gameplay with a callback for keys.** Leaks pricing/payment semantics into
  the run controller, which §4.12 explicitly keeps out.

## Review trigger

Revisit if a power-up needs a non-channel effect that cannot be expressed by an existing `PowerUpChannel`
or `PowerUpEffectBehaviour`, if a second continue currency route is added, or if Gameplay ever needs wallet
reads outside `IRewardGranter` (that would be a DAG change, not a widening of these seams).
