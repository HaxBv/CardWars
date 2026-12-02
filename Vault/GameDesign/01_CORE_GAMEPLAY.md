# Core gameplay
## CONFIRMED
- Two players, independent hands, decks, resources and ownership. Eight lanes: Heights 1–2, Land 3–6, Water 7–8; portals in central Land lanes.
- Each round has Alba (day) and Ocaso (night). Initial priority random; alternates each round, remains the same in both periods of that round.
- Each period: troop phase (priority player then rival), spell/domain phase (priority player then rival), automatic combat. Global lane order 1–8.
- Combat: Early Domains → Overstrike → normal exchange (priority first) → DoubleAttack → Late Domains. Normal exchange permits a troop at zero HP to perform an already granted attack except terminal portal destruction or Destroy/Execute. No automatic team-slot compaction.
- First opposing portal destroyed immediately ends the match; cancel unresolved attacks and reactions. No double-portal draw window. Logical results determine winner, not animation timing.
- Host-authoritative command validation and deterministic rules; animations present committed logical outcomes. Private hand/deck contents never sent to opponent. Accepted commands atomic and idempotent, invalid commands do not spend resources.
## OPEN
Portal starting HP, mega-card behavior, exact team slot rules where existing code conflicts with documentation, spell/domain execution details and complete combat parity require verification before migration.
