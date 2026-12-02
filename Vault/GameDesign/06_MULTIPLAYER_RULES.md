# Multiplayer rules
## CONFIRMED design
- Synchronous online two-player PvP. Guest and permanent username/password accounts, guest linking preserves PlayerID. Independent authenticated identities. Private invite code and public matchmaking.
- Modes: Competitive (ranked rewards), Casual (lower Coins/XP, no trophies), Private (no economic rewards), Training (AI/test board, no economic rewards). Secret discovery allowed across modes in principle; debug/custom rule abuse prevention OPEN.
- Mulligan 30 s; troop phase 45 s per acting player; spell/domain phase 45 s per acting player; target selection 15 s; automatic combat no decision timer. Pause active timer during mandatory animations and separate target selection. End phase button; timeout passes; target timeout chooses valid random target (authoritative RNG).
- Disconnect pauses match and clocks; 60 seconds cumulative per player per match to reconnect, restore exact state; expiration loses. Voluntary surrender immediate loss.
## OPEN / technical blockers
Current Relay test supports private sessions, not host migration or durable reconnection. Host failure, simultaneous disconnect, no valid target, and secure persistence/authority of ranked results require design and tests. Relay alone is not a trusted server. Never grant economy rewards from unverified client claims.
## FUTURE
Casual, AI training, custom private rules and reconnect implementation are later scoped tasks. Do not implement all at once.
