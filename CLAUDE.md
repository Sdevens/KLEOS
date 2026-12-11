# KLEOS

## Project
KLEOS (working title) is a third-person PvP survival brawler with hostile mobs, Greek mythology theme. Cute but epic.
Solo developer, AI-assisted; the developer is learning Unity, so explain changes in plain language. Unity 6000.6.12f1,
URP, Netcode for GameObjects. Main scene `Scenes/TestMap` (first in Build Settings).

## Where the details live (read the one for what you touch)
Subsystem notes are path-scoped rules in `.claude/rules/`; Claude Code loads each automatically when you work on
matching files. Read one by hand when a task spans systems.

| File | Read when working on |
|---|---|
| `.claude/rules/world.md` | the island, builders, placement rules and world audit, towns, spawning, sky and storms |
| `.claude/rules/trials.md` | the three trials, tunnels and their hidden corridors, map sections, the closing arena |
| `.claude/rules/match.md` | match flow, bots, solo mode and the Minotaur, match stats, lag simulation |
| `.claude/rules/player.md` | controls detail, inventory, movement and traversal, ladders, character body, crafting, axe and trees |
| `.claude/rules/combat.md` | weapons, attacks, hit reactions, dual wield, armor, bow |
| `.claude/rules/magic.md` | sigils, spells, Favor, god challenges, magic visuals |
| `.claude/rules/economy.md` | credits, the merchant and black markets |
| `.claude/rules/ui.md` | menus, game navigation, settings, HUD layout, messages, journal |
| `.claude/rules/fates.md` | the Fates narrator |
| `.claude/rules/devtools.md` | F1 panel, Dev API, QA suite, testing lists |
| `.claude/rules/art-audio.md` | placeholders, look book, shaders, sky, terrain, nature, architecture kit, audio, performance probe |

Other docs: `ART_DIRECTION.md` (judge art against it), `VISUAL_AUDIO_PLAN.md` (phases), `PLACEHOLDERS.md` (generated),
`TEST_PLAN.md` (what the suite covers), `TESTING.md` (what a person must check), `LICENSES.md` (every external asset),
`DEV_NOTES.md` (append-only log of judgment calls: only ever append a dated line, never read or edit it).

## How to verify work (exact commands)
Drive the open Editor with the Unity CLI (official Unity plugin, package `com.unity.pipeline`). Run from the project
folder; add `--caller plugin --skill unity-pipeline` to each `unity command`.
- **Compile:** `unity command script recompile`, then repeat `unity command script recompile_status` until
  `completed`/`up_to_date`; `failed: true` lists `errors`. Console: `unity command console status` (consoleErrors 0).
- **Smoke check (seconds, no play mode):** `unity command script eval "return SurvivalGame.EditorTools.QaMenu.SmokeCheck();"`
  (menu text keys, placeholder registry, sound ids). The **Stop hook** (`Tools/agent/stop_check.py`, in
  `.claude/settings.json`) runs compile + smoke automatically whenever a `.cs` file changed and blocks the turn on failure.
- **Test only what your changes could affect.** Bug fixes get only the checks for those bugs and their direct dependencies (`QaMenu.RunStages("<stage name>")`, or an ad-hoc script in `Tools/agent/`). Never run the full suite unless the user asks or a task explicitly calls for a final complete check. The Stop hook already only compiles and runs the smoke check; leave it that way. In every report, list which checks you ran and why they were relevant.
- **Full QA suite (about 3 min, only when asked or a task calls for a final complete check):**
  `unity command script eval "SurvivalGame.EditorTools.QaMenu.RunSuite(); return 1;"` (`RunSuiteWithAudit` after world
  changes). Wait with `unity command script eval --file Tools/agent/Status.cs` until `playing=False`, then read
  `Logs/QA/qa_report.txt` and look at `Logs/QA/shots`. One stage only: `QaMenu.RunStages("<stage name>")`.
- **Build hitch run (the real measure for load times and hitches):** `sh Tools/agent/perf_build.sh <label>` builds a
  development player, plays the hitch-prone path by itself and writes `Logs/QA/perf_build_<label>.txt`.
- **Look book / performance (by hand, visual and perf work):** `QaMenu.RunLookBook("<label>")` writes `Overhaul/<label>/`;
  `QaMenu.RunPerformance("<label>")` writes `Logs/QA/perf_<label>.txt`.
- **Without a running Editor:** `"C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data/DotNetSdk/dotnet.exe" build Assembly-CSharp-Editor.csproj`
  (new files must be in the generated .csproj list first; new scripts need a `.meta`).
- Put agent helper C# for `script eval --file` / `script run` in `Tools/agent/` (outside Assets, never compiled by Unity).
- New features: add them to `TEST_PLAN.md` and to the suite (`Scripts/DevTools/QA`); only feel, look, sound and fun go to
  `TESTING.md`. Update the matching `.claude/rules/` file when a system changes.

## Non-obvious gotchas
- **Bots are owned by the host**, so `IsOwner` is not "the person at this screen": use `PlayerIdentity.IsLocalHuman` for
  camera, UI, cursor and keyboard. Bots only press `PlayerControls` buttons; every new ability reads its input there.
- **Who may fight** is decided only by `PlayerIdentity.IsEnemyOf` (keeps teams possible later).
- **Network-time deadlines** must push themselves back by `GamePause.PausedDelta` while paused (solo pauses).
- **Damage off** (`Health.DamageEnabled`) during windows and countdowns; `Health.Kill()` ignores it on purpose.
- **Anything that belongs to one trial goes in that trial's scene** (Outskirts or City), never TestMap.
- **World rebuild order:** `TrialWorldBuilder.BuildTunnelPrefab`, `IslandBuilder.BuildIsland`, `IslandContentBuilder.BuildOutskirts`,
  `BuildCity`, `BakeNavigation` (audits and deletes rule breakers), then `LadderBuilder.BuildLadders`; then `SceneShellBuilder.BuildAll` (KLEOS > Art > Build Scene Shells: the map and intro pictures of the unloaded City/Outskirts); then rerun
  KLEOS > Art > Plant Grass and Flowers. Pads change the terrain asset, so always start from `BuildIsland`.
- **Every tunnel spot comes from `TunnelLayout`;** bump `TunnelLayout.Version` after a change (prefabs rebuild once).
- **Glowing materials** only through `World/GlowMaterial.Apply` (URP drops emission otherwise). Builder materials through
  `World/StylizedShader.Make`, never `Shader.Find("Universal Render Pipeline/Lit")`.
- **New HUD element:** add its zone to `UI/HudLayout` first; code canvases via `HudLayout.CreateCanvas`, never nested in the
  scene canvas (1280 x 720 scaler).
- **Placeholder ids:** any `sfx_ music_ amb_ char_ tex_ ...` id used in code must have a registry row (QA fails otherwise).
  Audio rows come from `WIP/tools/audio_rows.py` + `build_registry.py`; visual rows from `visual_rows.py`.
- **Steps** under `PlayerController._stepHeight` (0.62 m) are walked up; keep new steps lower.
- **No `GameObject.CreatePrimitive` at run time** (it stalls on background scene loads): use `World/Primitives.Create`.
  Per-scene work on `sceneLoaded` is spread over frames (see `ArchitectureDresser`), never one long frame.
- **Unity 6:** `Scene.handle` is a SceneHandle; use `scene.handle.GetRawData()`, not an int.
- **Editor game-view screenshots lag** a few frames: render a camera to a texture for reliable shots.
- **Keys Q, G, R, F, I, M, J are reserved**; on-screen hints read live bindings through `UI/KeyNames`.
- **Never disable `safety_checks`** or other guardrails on editor code execution.

## Decisions not visible in the code
- v1 is solo only (no teams or duos), up to 8 per room; never hard-code limits that block 16.
- Host-based Netcode + Relay; movement owner-authoritative; damage, health, loot, inventory and credits server-authoritative.
  Every feature works networked from the start; looks-only systems run on every computer.
- Players change only basic, camera and keybind settings; sway and gameplay tuning stay developer-only.
- Assets: free, commercial-use licenses only (CC0, OFL), each listed in `LICENSES.md`; no paid or API-key services.
- Final art and audio come from the developer later; everything stand-in is registered as a placeholder with a spec.
- Screenshots in `Overhaul/` stay local (git-ignored).

## Mistakes corrected more than once (don't repeat)
- Builders that used world positions as local ones (farms and towns placed twice as far out); always place children in
  the parent's local frame.
- Footprint and grounding sampled at the wrong size (floating platforms); sample exactly the real footprint.
- A fixed number left in place of a `TunnelLayout` value put things in the old spot.
- UI text overlapping or cut off: check with the QA UI audit, not by eye.
- Flat-shaded geometry with faces tilted down reads as a dark band (column entasis); keep faces vertical or smooth normals.

## Match
- Last player standing wins.
- Three stages, each in a smaller walled-off area. At the end of a stage a world event opens entrances to the next stage; passages between stages hold a merchant where players spend credits earned in the stage.
- Loot quality rises each stage.
- Solo mode (player vs mobs) has more and tougher mobs and escalating difficulty.
- 1v1 must play well.
- v1 is solo only: no teams or duos. Don't build anything that blocks teams later (`PlayerIdentity.IsEnemyOf` is the one place that decides who may fight).

## Players and networking
- Up to 8 per room for v1 (friends via join code). Do not hard-code limits that block 16 later.
- Netcode for GameObjects + Unity Relay. Host-based for v1.
- Movement is owner-authoritative for now.
- All damage, health, loot and inventory changes must be server-authoritative.
- Every new feature must work networked from the start.

## Controls
- WASD move, **hold Shift to run (free, no stamina), double-tap W to sprint (stays on like auto-run until S, crouch or no stamina) (faster, uses stamina)**, Space jump, **C crouch (a toggle: press to crouch, press again to stand)**, **Left Ctrl dodge**, **Caps Lock auto-run (keeps running forward with W released; S or crouch cancels it)**. Walk 4, run 7.5, sprint 11 m/s, x1.2 on roads. Moving into a ledge up to chest height climbs it; ladders: walk into one, W/S climb, Space push off, C let go (see `.claude/rules/player.md`).
- Left click attack/draw/use, right click block/aim, E interact and pick up, **G drop the item in hand**, **Q wood axe (press again to go back)**.
- 1-5 loadout slots and scroll wheel; **Tab toggles the inventory (press to open, again to close; Escape also closes)**. I is unbound but stays reserved.
- **M full map, J journal** (input actions `Map` and `Journal`, remappable; read in `MainMenuFlow.UpdateGameKeys`). In an online lobby M reopens the lobby screen instead.
- **R picks the next spell, F casts it** (hold for beams). **X kick, V feint, middle mouse dagger throw.** (Kick moved from F to X when F became cast; T is free.)
- Q, G, R, F, I, M and J must not be given to anything else. On-screen key hints read the live binding (`UI/KeyNames`), so they follow the player's remapping.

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
- Commit to Git after each working feature with a clear message, then push (origin Sdevens/KLEOS).
- Explain changes to me in plain language; I'm learning Unity as we go.

## Git LFS (set up)
- `.gitattributes` sends scenes (`*.unity`), terrain and NavMesh data (`*Terrain*.asset`, `*NavMesh*.asset`, `LightingData.asset`), textures, models, audio, video, fonts and archives to Git LFS. Add a pattern there when a new big file type appears.
- Everyone who clones needs Git LFS installed (`git lfs install` once). Scripts, prefabs and small `.asset` files stay normal text so they diff and merge.
- History was not rewritten (the repo was only about 34 MB); big files became LFS pointers from the commit that added `.gitattributes`. `Assets/Screenshots/` is git-ignored.
