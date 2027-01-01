# Online play

Unity 6000.3.2f1, Netcode for GameObjects 2.14.0, Multiplayer Services 2.6.0 (sessions + Relay).

- **Topology:** one player hosts, up to 8 in total, everybody connects through Unity Relay. When the host leaves, the game ends for everyone.
- **Entry:** `Online` (create, join by code, quick join, leave). `Assets/Resources/NetworkManager.prefab` is created on first use, so offline play does not touch the network.
- **Players:** the `Player` object in the scene stays local. `NetPlayer` sends its state 20 times a second; others show it with `RemoteBody`, 120 ms behind.
- **Who decides what:**

| What | Who |
| --- | --- |
| Movement, weapon, disguise, abilities | the player's own computer |
| Hit or miss | the shooter |
| Health and death | the player who was hit |
| Kills and deaths count | the host |
| Animals on the map (`NetHerd`, 10 times a second) | the host |

This trusts the players: fine for games with friends, not protected against cheating.

- **Protocol:** DTLS over UDP, or secure WebSocket in the browser. Both kinds of players can share one game.

## Testing on one computer

Run two copies with different profiles, otherwise both get the same player id:

```
FarmWarfare.exe -profile second
```

`-websockets` makes a desktop build connect the way the browser does.

## Known gaps

- An egg may explode at a slightly different spot on other screens; damage is counted only by the thrower.
- The fox decoy runs separately on every computer: shooting it removes it only for the shooter.
- A swarm picks its target again on every computer; if two are equally close to the crosshair, others may see it chase the wrong one. Damage is counted only by the bee.
- A player who joins later does not see burrows or clouds that already exist.
- Reloading and the dust of a galloping horse are not shown to others.
- No match end or winner yet.
