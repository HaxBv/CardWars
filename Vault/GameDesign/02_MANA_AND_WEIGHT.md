# Mana and weight
## CONFIRMED
Each player has independent resources. Round r starts at 1.
- Alba base mana = r.
- Ocaso base mana = ceil(r/2), plus min(5, unused Alba mana from round r-1). Round 1 has no prior saving.
- Mana resets at each period start; shared by troops and spells/domains in that period. No maximum mana. Night leftovers discarded. Day savings recovered once only, one round later; do not overwrite previous saving with current day saving before night recovery.
- Weight capacity is always 5, even in round 1. Used weight starts 0/5 and increases on play. Reset at start of troop phase and spell/domain phase separately for each player. Unused weight discarded.
- All voluntarily played cards pay both mana and weight. SummonCard, GenerateCard, ShuffleCard, Transform, movement, Bounce and other effect-generated actions do not pay card-play costs. A generated or bounced card subsequently played from hand pays normally. Death does not refund weight.
- Validate legality, ownership, terrain, available slots and both costs before committing a play; no partial deductions on rejection.

| Round | Day base | Night base | Max night from previous day base |
|---|---:|---:|---:|
|1|1|1|1|
|2|2|1|2|
|3|3|2|4|
|4|4|2|5|
|5|5|3|7|
|6|6|3|8|
|7|7|4|9|

## OPEN
Future effects modifying mana or weight, zero-cost cards and any separate action-count cap beyond weight require explicit design. Do not assume a second five-card limit.
