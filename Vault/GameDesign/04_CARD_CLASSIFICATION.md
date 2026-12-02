# Card classification
## CONFIRMED
Card type: Troop, Spell, Domain. Family (Food, Hero, Structure, Monster etc.), Role (Support, Fighter, Tank, Summoner etc.), Rarity, Origin.
Origin identifies narrative universe. Collection is an independent thematic grouping across universes; many-to-many membership. Shadow and Smiling Shade originate in different universes but may share a shadow-themed collection. Do not duplicate card IDs for collection membership.

| Rarity | Deck eligible | Packs/crafting |
|---|---|---|
|Common|Yes|Yes|
|Rare|Yes|Yes|
|Epic|Yes|Yes|
|Mythic|Yes|Yes|
|Legendary|Yes|Yes|
|Divine (Natural)|Yes|Yes|
|Divine (Ascended)|No|No|
|Secret|No|No|
|Token|No|No|

Secret: ritual/event/sequence-specific generation; concealed in almanac until first successful discovery, then persist discovery in account. Discovery does not grant deck ownership. Token: effect-generated auxiliary card, visible in almanac, not collectible. Divine variants share rarity; acquisition eligibility separate metadata.
Rarity indicates complexity and identity, not guaranteed superiority. Cards never level up.
## Implementation direction
Extend existing card catalog, not parallel replacement. CollectionData references stable card IDs; PackData defines eligible pools and guarantees. Exact origin names and memberships remain content decisions.
