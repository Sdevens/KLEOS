# Kleos

## Project
Kleos (working title) is a third-person PvP survival brawler with hostile mobs, Greek mythology theme. Cute but epic. Solo developer, AI-assisted. Currently gray box: capsules and cubes only.

## Match
- Last player standing wins.
- Three stages, each in a smaller walled-off area. At the end of a stage a world event opens entrances to the next stage; passages between stages hold a merchant where players spend credits earned in the stage.
- Loot quality rises each stage.
- Solo mode (player vs mobs) has more and tougher mobs and escalating difficulty.
- 1v1 must play well.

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
Use Multiplayer Play Mode to test with multiple players in one editor.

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
