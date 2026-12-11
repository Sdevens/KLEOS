---
paths:
  - "Assets/_Project/Scripts/DevTools/**"
  - "Assets/_Project/Scripts/Editor/QaMenu.cs"
  - "TEST_PLAN.md"
  - "TESTING.md"
---
# Developer tools, QA suite, testing

(Moved from CLAUDE.md; loaded automatically when matching files are touched.)

## Developer tools (built)
- F1 panel (`Scripts/DevTools`), editor and development builds only: spawn bot, spawn satyr, give item, refill health and stamina, god mode, 0.25x slow motion, show hitboxes. Changes to the game are host only.
- **Layout:** full screen height, scrolling, 380 wide. An always-open QUICK block (phase and clock, god mode, refill, End this step, Add 3 bots, Kill all bots, Spartoi), then collapsible categories (`DevPanel.Section`, open ones remembered in PlayerPrefs): the Fates (narrator), view and player, bots and mobs, trials, map sections, solo run and Minotaur, tunnels and merchant, magic, sky and challenges, give item, network/stats/batches. Put a new tool in its category; only the most-used go in QUICK.
- F1 also works on the title screen (start an offline lobby, lag simulation), and has sections LAG SIMULATION, MATCH STATS and BOT-ONLY BATCH (see below).
- Add a tool here when a new feature would be hard to test alone.
- **Dev API** (`DevTools/Dev`, static, editor and development builds): everything the panel does, as code, for the QA
  suite and scripts: `TeleportTo(place name | DevPlace | point)`, `TeleportToMap(x, z)`, `GroundNear`, `Places()`
  (`DevPlaces`: towns, districts, sights, grottos, shrines, challenges, every gate's outside/inside/far side, both black
  markets, armories, the Magic Source, the colosseum), `Flying`, `Noclip`, `FlySpeed`, `FlyInput`, `SetTimeScale` (sent to
  every computer), `GodMode`, `Refill`, `KillMe`, `Give`, `GiveSigil`, `AddCredits`, `StartAtTrial`, `EndStep`,
  `SkipTimer`, `SetTimerScale`, `SetTimeOfDay`, `Storm`, `OpenChallenge`, `WinChallenge`, `SpawnMob(kind, at)`, `AddBot`,
  `KillBots`, `RemoveAllBots`. F1 > TRAVEL lists every place by group, flying and noclip with a speed slider, x/z entry and
  "back to where I was"; QUICK has God mode, Fly, Noclip; VIEW AND PLAYER has game speed 0.25x to 4x. On the M map a
  right-click teleports there (dev builds: `MapScreen.DevClicked`).
- **Hooks for tests** (do not use in game code): `PlayerController.DevMover/DevNoclip` (flying replaces walking and
  gravity), `PlayerControls.TestMove` and `TestDriven` (the suite presses the person's own buttons like a bot's).
- **QA suite** (`DevTools/QA`): `QaRunner` runs the stages in `QaPlan` with a real-time limit each, records pass/fail per
  check plus every console error per stage; `QaContext` (checks, waits with time limits, screenshots), `QaUiAudit` (cut-off,
  off-screen, under 12 px at 1080p, or overlapping visible text; text under a higher canvas's opaque full-screen backdrop
  counts as hidden), `QaWalker` (walks your character with the move keys, follows tunnel way points), `QaGame` (start
  games, phases, mobs, pickups). Editor side `Editor/QaMenu` (also checks every `Loc.T/F` key has its text).

## Testing
- **The QA suite must be run, and pass, after every change before reporting it done** (KLEOS > QA > Run Full Suite; it
  enters play mode on TestMap, runs every stage, writes `Logs/QA/qa_report.txt` and screenshots in `Logs/QA/shots`, then
  leaves play mode; about 3 minutes). Read the report and look at the screenshots (overlap, clipping, missing or
  unreadable text, visual leaks). "Run Full Suite + World Audit" also runs the world audit first (after world changes).
- **New features get added to `TEST_PLAN.md` and to the suite** (`Scripts/DevTools/QA`: a check in the stage for its place
  and game state, or a new stage in `QaPlan`). Anything with an objective answer is tested by the suite; only feel, look,
  sound and fun go to the human list at the top of `TESTING.md`.
- I develop and test solo, with no other people available. Build tools so one person can test everything.
- Test alone with bots (Host, Fill to 4, Start round).
- Use Multiplayer Play Mode to test with multiple players in one editor.

## Testing list
- `TESTING.md` in the project root lists every feature to try by hand, with steps. **Keep it updated whenever something new is finished that the developer has to test.**


## Checking code without Unity
- Unity's own .NET SDK can compile the scripts when the editor bridge is down: `C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data/DotNetSdk/dotnet.exe build Assembly-CSharp-Editor.csproj`. The generated .csproj files list scripts one by one, so new files must be added to a copy of the list (or Unity must regenerate it) first. New scripts also need a `.meta` file.
