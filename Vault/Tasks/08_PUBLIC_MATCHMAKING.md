# Task 08 — Public PvP Quick Join

Use existing Authentication, Profile, Multiplayer Services and Relay in `development`. Implement public two-player Quick Join with automatic public creation if no compatible session exists. Keep invitation-code private sessions isolated. Use distinct authenticated identities, prevent overlapping searches and session admissions, and handle timeout, failure, cancellation and cleanup. Provide Find Match, Cancel Search and Leave Session, explicit occupancy and NGO readiness, and the existing host-authoritative counter in an isolated `PvpMatchmakingTest` scene.

## Scope and evidence
- Read Vault continuity, roadmap and confirmed GameDesign. Preserve previous scenes, network flows, profiles and gameplay. No ranked rewards, trophy filters, gameplay integration, production changes, unauthorized cloud writes or Task 09.
- User-reported Task 07: Seat A and Seat B independently loaded Protected profiles in `development`, with approved starter inventory, 300 Coins and 3 Universal Packs each. Automatic provisioning is deferred. Ignore and leave intact Seat B's accidental Default profile. Do not infer authorization, persistence or concurrency tests.
- Run local validation and regression, update Vault, and deliver `08_PUBLIC_MATCHMAKING_RESULT.md`. Distinguish live results from offline checks. Do not commit or push.
