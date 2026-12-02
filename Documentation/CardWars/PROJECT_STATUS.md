# Phase 00 — Project status

**CardWars** · Unity `6000.3.9f1` · build scene `Assets/CardWars/Scenes/SampleScene.unity` · local branch `main`. MCP connected to the editor; no Play Mode, scene load/save, package operation, build, compile/refresh request, game test or cloud resource creation performed. Findings describe source, serialized files, read-only editor observations and the latest existing compile log.

## What exists now

| Status | Systems |
|---|---|
| Implemented in the local prototype | Eight terrain lanes and mirrored slots, troop-only prototype deck/draw, drag deployment, Team and movement, round priority and Alba/Ocaso phases, automatic lane combat, portals and shield gates, troop damage/death/pooling, selected passives/statuses, target/slot choice, card inspector and stats UI |
| Partial | Player side/priority without per-player state or authorization; spell/domain data and phase without gameplay; trigger/effect vocabulary wider than implementation; transformations and permanent in-match grants; portal destruction and mega-card request without consumers; extra animation helpers and debug tools |
| Missing | Owned decks/hands, mana/resources and action transactions, playable spell/domain flows, end-to-end match outcome, persistence, authoritative rules/replay, authenticated accounts, matchmaking, defensive snapshots/AI, rewards/progression, leaderboards/trophies, Remote Config/LiveOps and telemetry |

No UGS SDK packages found in manifest/lockfile; built-in Multiplayer Center and Analytics engine module are present but no service integration was verified. The latest recorded compilation succeeded with four `CS0067` warnings: `BoardManager.OnTroopDeployed` (17), `OnTroopDied` (18), `OnCombatStarted` (22), `OnCombatEnded` (23). Live MCP Console error/warning query returned no entries; older log failures are not current results.

## Blockers and risks to investigate in a future implementation phase

| Priority | Finding | Evidence or follow-up |
|---|---|---|
| P0 for async | No authoritative action/state/outcome contract | Shared hand, free choice of board side, missing resources and no listener for portal destruction. Do not award rewards from the existing client loop. |
| P0 for parity | Gameplay damage depends on Animation Events and overlapping coroutines | `AttackExecutor`, `CombatAbilityResolver`, `CombatManager`, `TroopDisplay`; missing impact means no applied damage. Capture desired order with fixtures before extraction. |
| P1 | Unbounded selection and queue waits, no actor-specific decisions | `TargetResolver` waits until choice/cancel; `WaitUntilIdle` warns only. Establish deadlines, policy, and action-budget limits for server execution. |
| P1 | Authored capabilities exceed executed rules | Spell/domain content, unsupported effect/target/condition values and absent trigger producers; audit card fixtures before eligibility decisions. Preserve authored/incomplete features. |
| P1 | Content and runtime identity drift | Global/category IDs are different; no stable instance IDs. `TransformInto` leaves cached board card data and does not recheck terrain. Pool/controller reset and second-only Team semantics merit coverage. |
| P1 investigation | Player-build portability | `Assets/ScanOnDeploy.cs` has unguarded `UnityEditor` use outside `Editor/`; likely player-build issue, not verified by a build. MCP package manifest points at a local filesystem installation, so reproducibility on other machines needs attention. |
| P2 | Debug input and inspector wiring | Test selection may retain slot listener; public debug buttons and draw bypass player context; scene hand cap 999. These are prototype findings, not changes made in Phase 00. |

## Academic integration fit

Classification describes design fit, not installation or readiness. Lab handouts were not provided; this evaluation uses the stated lab objectives only.

| Lab | Directly compatible | Adaptable | Incompatible | Optional |
|---|---|---|---|---|
| **09 — Async multiplayer** | Playing against a real player's versioned defensive snapshot; matchmaking against published eligible decks | Snapshot deck data and sane visible metadata instead of example-specific unit fields; use authoritative action validator and defender policy. Needs match outcome, legal-action interface, separate players and pinned catalog. | Replacing the eight-lane board, terrain, phase/priority loop or automatic combat with an example's simplified battle rules; treating client-asserted outcome as authoritative | Real-time lobby/relay for this offline mode; cosmetic opponent preview |
| **10 — Account progression/rewards** | Account-only XP/levels and verified match rewards, ledgered once | Example upgrade currency becomes cosmetic rewards or equivalent approved account grants; progression derived from validated match outcomes. Any unlock must respect catalog/deck legality. | Individual card XP/levels or account-level increases to card base statistics | Cosmetic collection, badges, onboarding or reward streaks subject to game design |
| **11 — Global leaderboards/trophies** | Server-updated scores/trophies from accepted results | Map ranks and scoring to Card Wars outcomes; define defender credit, season/reset, tie and repeat-opponent policy. Needs identity, finalization, dedupe and abuse checks. | Ranking submitted as trusted client data; trophies that grant base stats | Separate defense or seasonal boards, display badges |
| **12 — Remote Config / scheduled events / LiveOps** | Feature flags, event surfaces, schedule metadata, cosmetic presentation | Pin schedule/config and approved ruleset version at match creation; server checks eligibility; failure/cached config policy. Reward modifiers can affect account grants without changing troop stats. | Mid-match remote changes to authoritative rules, account-based stat boosts or disabling core mechanics to mirror an example | Cosmetic variants, staged rollouts, analytics experiments outside rule authority |
| **13 — Analytics / custom telemetry** | Versioned match/phase/funnel events, performance diagnostics and aggregate outcomes | Source match outcome/reward truth from backend; measure deploy/choice/queue/combat reliability without exposing snapshots, hidden cards or personal identifiers. Set consent/retention policies in planned implementation. | Using telemetry uploads as authority for outcomes/rewards; logging private player data as example shortcuts | Cosmetic engagement and sampled detailed animation diagnostics |

## Constraints to carry forward

Preserve the eight lanes and terrain, troop/spell/domain/combat phases, priority and Alba/Ocaso cycles, existing troop/passive/trigger/combat semantics and room for incomplete mechanics. Cards have no individual XP or levels. Account progression must not alter base statistics. The academic examples are integration targets, not replacement gameplay specifications.

## Phase 00 verification scope

- Full handwritten source inventory cross-checked with files on disk: 43 entries, plus separate generated wrapper; deleted `Tropa.cs` excluded.
- Gameplay editor hierarchy, both prefabs, source, relevant serialized references, controller/clip data and global/category IDs inspected. Recovery and third-party scenes counted but not loaded; no exhaustive runtime animation transition, asset importer, build or gameplay verification. Package cache scans had some inaccessible long paths; relevant package GUIDs noted in the [asset audit](SCENES_PREFABS_AND_DATA.md) were resolved.
- Read-only Git comparison: `main...origin/main` (0 ahead, 0 behind); the original unstaged `Assets/CardWars/Scripts/Tropa.cs` and `Assets/CardWars/Scripts/Tropa.cs.meta` deletions were preserved. Final validation also found an unstaged deletion of `Assets/CardWars/Data/ScriptableObjects/Troop/troopInfor.zip` that was absent from the initial baseline. The archive's absence was confirmed; the cause was not established. Audit writes were limited to the six new Markdown files under `Documentation/CardWars/`. No staged changes.

Related: [inventory](SCRIPT_INVENTORY.md) · [architecture](ARCHITECTURE.md) · [gameplay flow](GAMEPLAY_FLOW.md) · [scenes, prefabs and data](SCENES_PREFABS_AND_DATA.md) · [async readiness](ASYNC_MULTIPLAYER_READINESS.md).
