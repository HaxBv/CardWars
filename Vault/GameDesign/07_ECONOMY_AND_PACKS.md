# Economy and packs
## CONFIRMED design; PROVISIONAL balance numbers
Coins purchase packs only; Essence crafts specific eligible cards. No direct coin purchase of individual cards, real money, premium currency or battle pass. Automatic recycle only when ownership exceeds 4; no voluntary recycling. Inventory max 4 per collectible ID.

| Rarity | Base odds per card | Excess Essence | Craft Essence |
|---|---:|---:|---:|
|Common|50%|5|20|
|Rare|28%|15|60|
|Epic|14%|50|200|
|Mythic|5%|125|500|
|Legendary|2.5%|250|1000|
|Natural Divine|0.5%|500|2000|

Secret, Token and Ascended Divine cannot appear in packs or be crafted. Each standard pack has 5 cards: 4 base rolls, 1 guaranteed Rare or higher with conditional relative odds (Rare 56%, Epic 28%, Mythic 10%, Legendary 5%, Natural Divine 1%).

| Pack | Coins | Pool |
|---|---:|---|
|Universal|100|All eligible cards|
|Origin|150|Specific universe|
|Collection|150|Theme across universes|
|Special|Variable|Event-defined|

Competitive win: 50 Coins, 100 XP, +25 trophies. Normal loss: 20 Coins, 50 XP, -20 trophies. Abandonment/disconnect loss: -20 trophies, no Coins/XP. Private/training no economic rewards. Casual reduced rewards, exact values OPEN.
## Integrity and OPEN
Pack opening, crafting, duplicate recycling and grants must be authoritative, atomic and idempotent. Define missing-rarity pool fallback and within-tier selection before implementation; never silently alter advertised odds. No crafting beyond 4 copies. Special pack odds/guarantees may differ but must be explicit. Starter grant one time only, not on account linking.
