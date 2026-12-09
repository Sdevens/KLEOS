# KLEOS

## Project
KLEOS (working title) is a third-person PvP survival brawler with hostile mobs, Greek mythology theme. Cute but epic. Solo developer, AI-assisted. Currently gray box: capsules and cubes only.

## Match
- Last player standing wins.
- Three stages, each in a smaller walled-off area. At the end of a stage a world event opens entrances to the next stage; passages between stages hold a merchant where players spend credits earned in the stage.
- Loot quality rises each stage.
- Solo mode (player vs mobs) has more and tougher mobs and escalating difficulty.
- 1v1 must play well.
- v1 is solo only: no teams or duos. Don't build anything that blocks teams later (`PlayerIdentity.IsEnemyOf` is the one place that decides who may fight).

## Match rules (built)
- `Scripts/Match/MatchManager` (on the `Match` object in Sandbox, host-run): Lobby, Countdown, Playing, Finished. No respawns during a round; last standing wins; a trade is a draw. The arena resets each round.
- The lobby panel (`Scripts/UI/MatchHud`, M key) lets the host set bot difficulty, add or remove bots, start, play again or return to the lobby. In the lobby the dead respawn, for practice.
- Eliminated players spectate (`Scripts/CameraRig/SpectatorCamera`).

## Bot players (built)
- `Scripts/Bots`: a bot is the real Player prefab, spawned by the host (`BotSpawner`) and owned by it. Bots count as players for winning. Later they fill empty lobby seats.
- `BotBrain` decides (loot, roam, fight, retreat and heal, deal with satyrs); `BotBody`, `BotMelee` and `BotArcher` act. Difficulty numbers (`BotSkill`: reaction, aim error, parry chance and more) are on the Player prefab's Bot Brain.
- Bots only press the buttons in `PlayerControls`, the same ones a person's keys feed. Any new ability must read its input from `PlayerControls`, and bots should be taught to use it.
- A bot is owned by the host, so `IsOwner` is not "the person at this screen". Use `PlayerIdentity.IsLocalHuman` for camera, UI, cursor and keyboard code.

## Developer tools (built)
- F1 panel (`Scripts/DevTools`), editor and development builds only: spawn bot, spawn satyr, give item, refill health and stamina, god mode, 0.25x slow motion, show hitboxes. Changes to the game are host only.
- Add a tool here when a new feature would be hard to test alone.

## Players
Up to 8 per room for v1 (friends via join code). Do not hard-code limits that block 16 later.

## Networking
- Netcode for GameObjects + Unity Relay. Host-based for v1.
- Movement is owner-authoritative for now.
- All damage, health, loot and inventory changes must be server-authoritative.
- Every new feature must work networked from the start.

## Camera and movement
- Fortnite-style over-the-shoulder third person (Cinemachine).
- Walk, sprint, crouch, jump, with stamina.
- Characters will later wobble and lean with momentum via animation, not ragdoll physics.

## Combat (later)
- Bow as main ranged weapon with movement-based sway and near-perfect focused aim when crouched or aiming.
- Deep melee (daggers, swords) where movement changes the attack: lunge, slash, charge, plunge, sweep, plus parry, dodge, kick, feint.

## Magic (later)
Three spell slots (attack, heal, tactical) learned at god shrines each match.

## Crafting (later)
Two slots in, one result out. Recipes always visible.

## Testing
- I develop and test solo, with no other people available. Build tools so one person can test everything.
- Test alone with bots (Host, Fill to 4, Start round).
- Use Multiplayer Play Mode to test with multiple players in one editor.

## Code style
- C#, one class per file.
- PascalCase public members, _camelCase private fields.
- `[SerializeField]` instead of public fields.
- Tunable values exposed in the Inspector.
- Use the new Input System.
- Never use FindObjectOfType or GetComponent inside Update; cache references.
- Keep systems decoupled: inventory, crafting, combat, magic, AI, survival stats each in their own folder and namespace.
- Always write complete files, never partial snippets.

## Git and communication
- Commit to Git after each working feature with a clear message.
- Explain changes to me in plain language; I'm learning Unity as we go.
