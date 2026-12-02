# Card Wars architecture

## Current boundaries

The project is a local Unity battle prototype. The active scene composes the system through serialized references and scene singletons; there is no independent player model, gameplay service or match bootstrap. `GameManager` is a reference hub. `PhasesSystem` owns round, period, step and priority; `GameManager.AllyHasPriority` maps first priority to the left/ally side. That mapping does not authorize deployment. The one `DeckHandManager` owns a list for the deck and uses the active children of a `RectTransform` as its hand. Card cost and weight exist in data and are displayed; there is no mana/crystal ledger, spend check or resource generation.

```mermaid
flowchart LR
    DB[CardDataBase and card assets] --> Hand[DeckHandManager]
    DB --> Registry[Ability pipeline]
    Hand --> Drag[CardDrag]
    Drag --> Lane[LandLane slots]
    Lane <--> Board[BoardManager registry and pool]
    Lane --> Troop[TroopInGame]
    Phase[PhasesSystem] --> Hand
    Phase --> Combat[CombatManager]
    Phase --> Queue[BattleResolver]
    Combat --> Queue
    Combat --> Display[TroopDisplay Animator]
    Display -->|AttackImpact| Damage[CombatDamageResolver]
    Damage --> Troop
    Damage --> Portal[Portals]
    Troop --> Queue
    Board --> Queue
    Queue --> Registry
    Registry --> Select[TargetResolver and SelectionManager]
    Registry --> Troop
    Select --> Board
```

## Data, board and presentation

- **Authoring:** Odin-serialized `CardDataBase` has ID, rarity, family and cost indexes across all cards and per category. `CardData` stores metadata and lists of `AbilityData`/`EffectData`. `TroopCardData` adds base stats, passives and presentation assets. Spell/domain types are authoring-only specializations. `AbilityAsset` makes an ability separately referenceable. `TroopIconDatabase` is presentation data.
- **In-match data:** `CardInstanceFactory` creates a generic or troop-specific instance. Mutable card attributes live on `CardInstance`/`TroopCardInstance`; live HP, shields, ATK and marks reside on `TroopInGame`. Ability-data objects are referenced, not deep cloned. In-match stat modification and permanent ability grants do not imply account progression or card leveling.
- **Board:** Eight ordered lanes, two logical slots per side; Land unrestricted, Aquatic/Highground require matching passive or AllTerrain. Team normally permits sharing and displacement when a side has one troop. Runtime occupancy sits in `LandLane`; `BoardManager` indexes root, lane, side and original card data. Movement uses detach/attach and rollback. Death leaves holes; no automatic compaction. The second-only deployment exception and mismatched slot comments need rule-parity tests before extraction.
- **Portals:** Two `Portals` components own health, shields and TMP health display. Attacks locate them from lane-specific opposite-side anchors. Portal destruction and mega-card request are emitted but have no listeners in the project source.
- **Presentation:** uGUI/TMP hand, inspector, buttons, status icon/number overlays and portal labels; the board swaps map art for Alba/Ocaso. Drag uses lane/slot colliders, and target selection uses outlines and hover markers. Two LIFO pools store rendered card roots and troop roots with no preload configuration. Hand layout and animations are coroutine-driven. `CombatMovement` is visual movement; Hunter/Charm/Move change actual occupancy.
- **Utilities:** Odin debug buttons on multiple systems; separate `OnDeployScanner` editor menu logs and copies an asset report. `SelectionTester` is scene-wired. No project persistence, account data, backend client, cloud auth, saved decks, telemetry integration or production match UI found. Enablement of built-in engine tooling is not evidence of a service integration.

## Scheduling and rules coverage

| Layer | Working path | Gaps / vocabulary only |
|---|---|---|
| Phase/period | Round 1 random first priority, alternated by round; same priority through Alba and Ocaso; two troop steps, two spell/domain steps, automatic combat per period | Spell/domain steps do not cast/place anything; phase/lane combat trigger enums have no gameplay producer |
| Trigger registration | Per-form owner and trigger indexes, dynamic reindexing on ability list change; lane → priority side → slot 2 then 1 → authored ability index per dispatch | `OnDeploy`, `OnUnitSummoned`, round/period/day/night start/end emitted. `OnDamaged`/`OnDeath`/`OnKill` currently log; `OnHit`, `OnPortalHit`, `OnLaneChanged`, `OnUnitDeath`, `OnDraw`, lane-entry, fusion/ascension etc. have no normal ability dispatch. `AbilitySystem` empty. |
| Filters | None, Self (also temporal), NotSelf, ally/enemy units and family variants, summoned family | Filter is on event context; not a substitute for target-side validation |
| Conditions | None, Damaged, HasArmor, HasShield, terrain, allied/enemy lane counts with radius and family/self filters | Fury, Bleed/TargetBleed, AlliedFamilyCount, CardsInHand, SecondHit, environment, IsNight/IsDay etc. fail as unsupported. Temporal triggers are a separate mechanism. |
| Targets | Self; selected/random ally/enemy; all allies/enemies/all troops; family, rarity, self exclusion and stat comparisons; move destination validation | No portal/player/card/contextual/special-ranked targets, nor generic effect lane-radius use |
| Effects | Transform, GrantAbility (Permanent), seven stat modifiers (WhileInPlay), Heal, Destroy, Move (own/random/selected lane) | No generic duration engine or scaling/quantity; many enum effects unhandled, including direct authored `DealDamage`, `Execute`, resources, draw/summon/return, spell/domain-specific flows and passive grants. Troop API can directly execute/debug damage independently of effects. |
| Passives / status | Team, terrain, Overstrike, DoubleAttack, Frenzy, Piercing, AreaDamage, Break, Lethal, Freeze, Burn, Poison, BleedingAttack, Hunter, Charm. Numeric armor/shield in troop damage. | No combat implementation observed for AntiSpell, AntiAbility, LifeSteal or TripleAttack. Icon metadata is not mechanic support. |

`BattleResolver` runs a coroutine reaction scheduler rather than a pure state machine. Normal attacks bypass the ordinary pending-action queue; their attack window defers extra attacks and holds normal deaths while leaving reactions eligible. Combat resolves via animator frame callbacks. Exact ordering and rule details: [gameplay flow](GAMEPLAY_FLOW.md). Source seams and proposed boundaries: [async readiness](ASYNC_MULTIPLAYER_READINESS.md).
