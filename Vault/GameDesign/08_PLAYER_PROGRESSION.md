# Player progression
## CONFIRMED design; PROVISIONAL values
Account starts level 1, XP 0, trophies 0, Essence 0, Coins 300, 3 Universal Packs and starter deck of 40 cards (10 IDs x4). Grant exactly once, guest linking retains progress.
XP to next level from L = 100 + 50*(L-1). Unlimited account level, preserve excess XP across level-ups. Total XP to reach level N = 25*(N-1)*(N+2). No combat advantage.
Rewards on reaching levels: 50 Coins each level-up; additional Universal Pack every 5 levels; Origin or Collection Pack every 10; Special Pack every 25; exclusive title every 50. Rewards cumulative. Choice mechanism for Origin/Collection OPEN.
Profile: name, avatar, level, XP, trophies, Coins, Essence, owned collection count, matches, wins, losses, win rate, historical ranks and discoveries. Cosmetics purely visual: avatars, frames, titles, card backs, portals, emotes, boards.
## Integrity
Use protected authoritative progression and idempotent reward IDs; Cloud Save for persistent account data. No trusting client-submitted XP or rewards. Guest conversion must preserve identity and inventory. Account naming policy and exact profile fields visibility OPEN.
