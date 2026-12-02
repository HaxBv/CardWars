# Abilities and passives
## CONFIRMED terminology
Evolution: play a troop atop another compatible troop to activate its special ability (formerly called Ascension). Ascension: convert a troop into its Divine version via a specific condition/effect. Transform: general conversion, not necessarily upgrade. Audit existing naming before migration; no blind global rename.
## Existing design to preserve and verify
- Overstrike, DoubleAttack, Frenzy, PiercingAttack, AreaDamage, Lethal, Break, Freeze, Poison, BleedingAttack, Burn, Hunter, Charm, Team and terrain passives.
- Break: valid blow destroys entire shield, ignores Armor and ShieldArmor; excess beyond original shield damages HP (max(0, damage - shieldBefore)). No shield: full damage to HP. HP-only OnDamaged.
- Frost stacks max 3, replaces basic Stun; basic Stun nonstacking. Attack opportunity consumes Frost; verify Overstrike and extra attack exceptions before migration.
- Poison: 1 pure damage per period, duration based on initial attack; cap 10 previously discussed, verify. BleedingAttack triggers once on next actual lane movement, damage based on distance. Burn increases next damage and is consumed; verify interactions.
- Frenzy extra attack on kill, not merely shield break. Lethal requires effective HP damage. AntiSpell/AntiAbility immunity planned.
- Normal exchange damage reactions deferred until both granted attacks resolve, before DoubleAttack. No self-buff/heal for dead killer. Exact ordering and conditions must be tested against current scripts.
- SummonCard, GenerateCard, ShuffleCard and transformation effects do not spend mana or weight; obey board legality.
## OPEN
Full passive parity, Team ordering, special targeting, trigger timing and pending abilities must be documented from current code before authoritative gameplay migration. This file is not a complete executable combat specification. Never invent missing details.
