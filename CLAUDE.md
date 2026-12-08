# Survival Game

## Project
- Multiplayer, solo developer, stylized low-poly survival game, Unity 6 (URP).
- Networking approach: not yet chosen.
- Do not build any gray box features beyond the player controller until networking is decided. Write new code assuming it will later need to be networked.
- Currently in the gray box phase: capsules and cubes only, no art.

## Working with me
- Explain changes to me in plain language; I'm learning Unity as we go.
- Always write complete files, never partial snippets.
- Commit to Git after each working feature with a clear message.

## Code style
- C#, one class per file.
- PascalCase public members, _camelCase private fields.
- `[SerializeField]` instead of public fields.
- Tunable values exposed in the Inspector.
- Use the new Input System.
- Never use FindObjectOfType or GetComponent inside Update; cache references.

## Architecture
- Keep systems decoupled: inventory, crafting, combat, magic, AI, survival stats each in their own folder and namespace.

## Gray box build order
1. Player controller
2. Harvestable resource node
3. 8-slot inventory UI
4. One craftable weapon tier step
5. One enemy with chase/attack state machine
6. Melee combat with damage and death
7. One spell that costs a resource
8. Day/night cycle plus hunger bar
