# Task 04 — PvP network foundation and isolated connection smoke test

## Context and scope
Read AGENTS.md, Vault/07_REGLAS_VIGENTES.md, Vault/09_ROADMAP_PVP.md and the Task 03 result. Card Wars is a synchronous two-human turn-based PvP game inspired by PvZ Heroes. The offline-defense requirement of Lab 09 is separate and deferred. Task 03 passed 17 Edit Mode tests and a limited Play Mode component smoke test. Preserve all existing gameplay and the default legacy SampleScene. Do not re-audit all scripts.

## A. Package setup
Inspect the actual Unity version (expected 6000.3.9f1), package manifest and lock, Git baseline, and existing UGS project linkage. Use Unity Package Manager / MCP to resolve compatible stable versions of:
- com.unity.netcode.gameobjects
- com.unity.services.multiplayer (unified sessions SDK)
- com.unity.multiplayer.playmode (local multi-instance testing)
Verify that Authentication and Unity Transport dependencies are installed; add compatible direct packages only if required. Do not install legacy standalone Lobby/Relay SDKs or unrelated services. Do not upgrade Unity or unrelated packages. Record exact resolved versions and any package resolution failures. Recompile and report console errors. Do not use guessed API signatures; inspect installed package documentation/source and official documentation appropriate to resolved versions.

## B. Isolated connection test
Create a dedicated network test scene (e.g. Assets/CardWars/Scenes/PvpConnectionTest.unity) and new scripts under Assets/CardWars/Scripts/Networking/. Do not edit SampleScene, existing gameplay scripts, card assets, prefabs, combat, passives or animation controllers. Do not connect MatchState or change the command handler in this task.

Set up NetworkManager and UnityTransport using the installed NGO API. Provide a simple test-only UI for Start Host, Start Client, Disconnect, address/port, connection status and connected participant count. For loopback use 127.0.0.1 and a configurable port. Limit the test session to two participants. Use a host-authoritative test message or counter that both peers can observe; reject unauthorized client state mutation. No gameplay synchronization yet. Prefer clean shutdown, clear connection error feedback and no repeated event subscriptions. Local test transport is not public internet matchmaking.

If the project is already linked to a valid UGS project and an existing authorized test environment is available, inspect the prerequisites for Authentication and Multiplayer Services sessions with Relay; document the intended API flow for create private session, join by code and public Quick Join. Do not create cloud projects, change access controls, publish cloud resources, expose credentials, or incur costs without explicit user approval. If project linkage/sign-in is needed, give exact manual editor steps and stop only the cloud portion; finish the local smoke test. Do not claim internet/Relay works based on loopback. Do not implement public matchmaking or join codes in this increment.

## C. Verification
Run existing CardWars.Match.EditModeTests (expected 17 passing before changes). Verify compilation and scene references. If possible, use Multiplayer Play Mode with two independent peers, or editor plus a temporary build outside tracked source; do not treat two UI panels in one process as two peers. Verify host/client connection, shared test state, rejection of a third client where feasible, disconnect and reconnect. Record exact tests performed, observed results and limitations. Restore test Play Mode state; preserve user changes and existing deletions. If the editor cannot run multiple peers via MCP, give short manual steps instead; do not invent a passing result. Do not commit or push.

## D. Deliverable
Write Vault/Tasks/04_PVP_NETWORK_SETUP_RESULT.md with package versions, project linkage status (no secrets), files changed, test scene setup, test results, manual instructions, risks, and next steps for internet Relay/private session and production gameplay integration. Update continuity and today's bitacora. Keep the existing local mode untouched. Stop after this task. Next gameplay increment remains transactional deployment and phase ownership; do not implement it now.
