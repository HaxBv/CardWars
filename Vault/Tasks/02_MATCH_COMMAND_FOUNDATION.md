# Task 02 — Implement the match command foundation

## Objective
Implement only the first incremental foundation from `Vault/Tasks/01_MATCH_FOUNDATION_PLAN_RESULT.md`, section 5, step 1. Create a small pure C# model and command validation boundary for two independent players. This is not the full asynchronous multiplayer implementation.

Read `AGENTS.md`, `Vault/06_ESTADO_Y_CONTINUIDAD.md`, the relevant rules in `Vault/07_REGLAS_VIGENTES.md`, and sections 1 and 5 of the plan result. Inspect the relevant current code before choosing signatures. Do not repeat Phase 00.

## Scope
- Proposed new files: `Assets/CardWars/Scripts/Match/MatchState.cs`, `MatchCommands.cs`, `MatchCommandHandler.cs`. Add small supporting types in this directory only if justified.
- Model independent player identity, side mapping, owned card instances, deck/hand zones, match revision, current phase/actor, and pending choice identity. Use match-local unique instance IDs distinct from catalog IDs. Keep Unity references out of these data contracts.
- Provide DeployTroop, Pass and Choose command contracts with match ID, expected revision and idempotency key. The caller's actor is supplied by trusted execution context, not by command payload. Implement common eligibility checks, including wrong actor, wrong phase, stale revision, wrong card ownership/zone and invalid choice. Expose legal actions through the same validation predicates. A retry of a successfully applied identical command must not duplicate mutation; a reused key with different content must reject.
- Use an explicit injected rule/placement boundary for terrain, Team, slot occupancy, resources and transition behavior that are not yet migrated. Do not accept unvalidated placements, pretend placeholders are gameplay rules or duplicate the full legacy engine. Where no real rule implementation exists, fail closed or use clearly labeled test fixtures only. Record the exact seam for the next integration task.
- Preserve confirmed card rules: no card levels or XP, no account stat scaling. Hand initialization and draw policy for later integration: four initial cards, one at each period end, configurable ordinary hand cap of eight, no draw when deck is exhausted, Bounce can exceed hand cap. No total deck-size cap for now. Prototype copy limits by rarity (Common 5, Rare 4, Epic 3, Mythic 2, Legendary 1, Token 0) are configurable test defaults only, not final deck-building rules. Do not invent mana, weight, action budgets, tie or timeout rules. Do not implement those gameplay transitions in this task.

## Restrictions
- Do not rewire the live scene, UI, DeckHandManager, PhasesSystem, combat, portals, abilities or animations yet. No behavior change to the existing playable scene.
- Do not install packages or configure UGS, change serialized enums/card IDs, commit, push, reset or restore user files. Preserve intentional Tropa.cs and Tropa.cs.meta deletions; do not touch troopInfor.zip.
- Keep the implementation minimal: no speculative networking stack, permanent second battle simulator, or generic framework unrelated to this increment.

## Validation
If an existing compatible test framework is available, add focused Edit Mode tests under `Assets/CardWars/Tests/EditMode/Match/` without changing unrelated assembly boundaries. Otherwise report the test runner blocker and use only a safe existing compilation/validation mechanism; do not install packages. Characterize tests for two independent hands, ownership, active actor, phase, pending choice, stale revision, no mutation on rejection, accepted command replay and inconsistent key reuse, and consistency between legal actions and validation. Test-only rule fixtures must be clearly identified. Do not claim a complete game or cloud-authoritative execution.

Check Unity compilation through MCP and inspect new errors/warnings, without opening Play Mode unless needed and explicitly justified. Check Git diff/status and verify that only authorized files changed (including Unity-generated metadata for new assets). Preserve pre-existing changes.

## Deliverables
Write `Vault/Tasks/02_MATCH_COMMAND_FOUNDATION_RESULT.md` in Spanish with:
1. Exact files and public APIs created.
2. Which rules are implemented and which remain integration seams.
3. Tests executed and actual outcomes; separately list tests not executed.
4. Compilation status and Git changes.
5. Any assumptions, blockers or decisions requiring the designer.
6. The smallest next step to integrate independent hands into the existing scene.

Update `Vault/06_ESTADO_Y_CONTINUIDAD.md` with a concise verified delta and add a dated bitacora entry. Do not rewrite historical audit files. Stop after this increment and await review.
