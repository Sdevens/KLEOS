# KLEOS test plan

Every feature, what "working" means, and who checks it. **Auto** = the automated QA suite checks it (KLEOS > QA > Run
Full Suite, or F1 > AUTOMATED QA SUITE; report in `Logs/QA/qa_report.txt`, screenshots in `Logs/QA/shots`). **Human** =
feel, look, sound or fun: only a person can judge it (listed, with steps, at the top of `TESTING.md`). **Auto + Human** =
the suite checks the facts, a person judges the feel.

Rules
- Run the suite after every change, and it must pass, before reporting the change done.
- A new feature gets a row here and a check in the suite (`Scripts/DevTools/QA`, one stage per place/state, listed in
  `QaPlan`). Anything with an objective answer is automated; only feel, look, sound and fun go to the human list.
- The suite only uses the dev API (`DevTools/Dev`): teleports, skips timers, forces events; it never waits out a real
  timer, and runs game time at most 3x (physics stays reliable).

## The order (one pass covers the most)

| # | Stage (suite name) | Place and state | Covers |
|---|---|---|---|
| 0 | Editor checks | edit mode | every menu text key exists; optional world audit |
| 1 | Menus | title screen, no game | title, Play, Settings, Profile, Credits screens; settings persist |
| 2 | Solo Trial 1 world | solo run, Outskirts | solo rules, 2 sections, spawn, starting kit, mob and loot counts and where, satyr, mist wall, teleport tour (towns, sights, grottos, challenges, gates), Trial 1 challenges open/shut by section and won, day/night, storm |
| 2b | World looks | same run | sky is KLEOS/Sky, fog, atmosphere volume, animated ocean, painted terrain, grass and flowers planted and drawn, every choppable tree stylized, no gray-box crowns left, ambient life, architecture kit dressed, no gray-box columns, night fires placed, audio mixer, music and ambience playing, every sound event has a sound |
| 3 | Solo player systems | same run | auto-equip rules, armor %, crafting, a real fight with a Spartoi (mob hurts you, attack button kills it, +15 credits), a spell cast, solo pause holds the clock, inventory, map (+ right-click teleport), journal |
| 4 | Window 1, tunnel, merchant | same run, gates open | damage off, tunnels open, walking a tunnel swaps into the hidden corridor, the hall, merchant buy/sell/screen, sealing, City loads and Outskirts unload, far exit opens, walking out into the city, Trial 2 starts, +40 credits, +1 Favor |
| 5 | Solo Trial 2 city | same run, City | storm planned, mob count and kinds (Hoplite/Harpy), mobs inside the wall, district tour, Zeus only in a storm, the four city challenges won |
| 6 | Window 2, colosseum tunnel | same run | as 4 for the colosseum tunnels and black market 2, out into the arena, Trial 3 starts |
| 7 | Solo Trial 3 Minotaur | same run, colosseum | boss appears alone, no shrinking ring, it hurts you, phases 2 and 3, Spartoi summoned, death = victory, +300, post-match screen, stats file |
| 8 | Bot match | offline lobby + 3 bots | lobby screen, 4 sections, mob damage halved, bots move, deaths, early gates, bots reach a tunnel in the window, your death card, a bot wins, the Tapestry |
| 9 | Practice | Sandbox | training yard loads with no trials or island; leaving returns to the title |

Every stage also fails on any console error or exception, and every screenshot is checked for cut-off, off-screen,
tiny (under 12 px at 1080p) or overlapping text. Screenshots are then looked at by Claude for clipping, visual leaks
and layout.

## Features

### Menus and session
| Feature | Working means | Check |
|---|---|---|
| Title screen | circling island shot, buttons, no doubled world | Auto (opens, readable) + Human (look) |
| Play / Settings / Profile / Credits screens | open, readable, Back returns | Auto |
| Settings persist | a changed value reads back; survives restart | Auto (read back) + Human (restart Play) |
| Key remapping | new key works in game, hints follow it | Human |
| Controller in menus | stick/d-pad/A/B reach everything | Human (needs a gamepad) |
| Solo / offline lobby / practice start | each loads, no internet needed | Auto |
| Host / Join through Relay | room code, second editor joins | Human (needs internet, two editors) |
| Leave to title, second game | title returns, next game starts clean | Auto |
| Loading screen | shown, never stuck | Auto (games start) + Human (look) |
| Pause (solo) | time stops, trial clock holds, resume restores | Auto |
| Pause (with others) | never pauses | Human (two editors) |
| Death card | shown on your death with others | Auto |
| Post-match / Tapestry | shown at the end, solo victory too | Auto + Human (look) |

### Solo run
| Feature | Working means | Check |
|---|---|---|
| Solo rules | 2 sections, full damage, solo flags | Auto |
| Mob escalation | T1 about 8, T2 about 13 incl. Hoplite/Harpy | Auto |
| Minotaur | alone in the arena, hurts, phases at 66/33%, summons in phase 3, death wins, +300 | Auto |
| Minotaur telegraphs, parry stun, charge into wall | fair, readable, rewarding | Human |

### World and trials
| Feature | Working means | Check |
|---|---|---|
| Map sections | count = characters (2 solo, 4 with 3 bots); spawns, mobs, loot inside | Auto |
| Mist walls | stop you at the edge of the open run | Auto |
| Teleport tour | every town, sight, grotto, challenge, gate, district lands on walkable ground | Auto |
| World audit | no floating/buried/unreachable placements | Auto (Run Full Suite + World Audit) |
| Trials 1 to 3 flow | windows, transits, countdowns, scene loads/unloads | Auto |
| Early gates with deaths | Trial 1 ends at the right alive count | Auto |
| Closing arena ring (with others) | shrinks, burns outside | Human for now (needs a long Trial 3 with bots) |
| Day/night, storm | forced times give day/night; storm on/off | Auto + Human (look) |
| Towns, districts look | whole, nothing floating, readable | Human (screenshots help) |

### Tunnels and merchant
| Feature | Working means | Check |
|---|---|---|
| Seamless swap in | walking in reaches the hidden corridor and hall | Auto |
| Swap out | walking on reaches the exit nook and out into the next area | Auto |
| No visible flicker at a swap | | Human |
| Merchant | stock, buy (credits and item), sell (credits back), screen opens | Auto |
| Bots shop in passing | | Human (watch a bot match) |

### Player systems
| Feature | Working means | Check |
|---|---|---|
| Auto-equip | dagger -> slot 1, pair -> slot 2, extra -> pouch, bow -> slot 3, heal -> slot 4, armor worn, second helmet to pouch | Auto |
| Armor % | helmet 10% | Auto |
| Crafting | Wood + Feather = 5 arrows, materials used | Auto |
| Melee attack | attack button swings and kills a Spartoi | Auto |
| Mob attacks | a Spartoi hurts you | Auto |
| Credits | mob 15, trial survived 40, Minotaur 300, buy/sell | Auto |
| Spells | F casts (ichor spent, cooldown) | Auto |
| Combat feel (all weapons, block, parry, dodge, kick, feint, bow) | | Human |
| Movement feel (run, sprint, mantle, vault, ladders) | | Human |
| Inventory drag and drop, Shift+click, splitting | | Human |

### Magic and challenges
| Feature | Working means | Check |
|---|---|---|
| Trial 1 challenges | open where their town is in play, shut behind the mist, won -> Won + sigil at the altar | Auto |
| Trial 2 challenges | open, Zeus only in a storm, won -> sigil | Auto |
| Challenge steps by hand (ore, water, mirrors, stag, message, owl, duel, lightning, valves, obol) | each can be done and is fun | Human |
| Spell looks and feel | | Human |

### Bots and multiplayer
| Feature | Working means | Check |
|---|---|---|
| Bots move, fight, die | moved > 3 m in 12 s; deaths counted | Auto |
| Bots reach a tunnel in the window | nobody smitten, Transit starts | Auto |
| Mob damage halved with others | multiplayer flag on | Auto |
| Two editors (Multiplayer Play Mode), lag simulation | same on both screens | Human |

### HUD and UI
| Feature | Working means | Check |
|---|---|---|
| Text readable | no cut-off (also text shrunk to fit that still does not fit), off-screen, tiny or overlapping text, or words hidden under a button, on every screenshot; text on an opaque panel drawn on top (a "more below" strip) counts as covering | Auto |
| HUD zones | the banner clears the toast column and the minimap column (from `HudLayout` numbers) | Auto |
| Compass markers | distance labels never print over each other or off the strip's edge | Claude (screenshots) |
| Long item names | squares use the item's short name ("Herb Bundle", "Dagger+", sigils by god, "Helmet") so it fits; every item's short name fits a hotbar square on one line | Auto (text audit + solo systems) |
| Hotbar size | squares 108 px at 1080p; the name never shrinks below 13.5 px | Auto (solo systems) |
| Ground item labels | letters 16 to 26 px on screen (x1.15 when E would take it) from up close to the 18 m range | Auto (solo systems) + Human (look) |
| Death card | sized to its contents, clear of the Fates' subtitle band | Auto (bot match) + Claude (screenshot) |
| Journal | log lines wrap under their own first word, not under the time; Back keeps its width | Claude (screenshot) |
| HUD layout, toasts, banners, compass, goals | zones do not overlap | Auto (text) + Claude (screenshots) + Human (720p, ultrawide) |
| The Fates narration | lines in the journal | Auto (journal has entries) + Human (voices, subtitles feel) |

### Developer tools
| Feature | Working means | Check |
|---|---|---|
| Teleport to named places | lands on walkable ground | Auto (tour) |
| Map right-click teleport | lands where clicked | Auto |
| Fly / noclip | WASD + Space/C, through walls | Human (quick try) |


### Visual overhaul (looks)
| Feature | Working means | Check |
|---|---|---|
| Placeholder registry | every placeholder id used in code is registered, paths follow Replace/<Folder>/<id> | Auto (Editor checks) |
| Sky, sun, moon, stars, clouds | sky dome follows the clock; storms darken it | Auto (in place) + Human (look book) |
| Atmosphere and post-processing | one volume, graded by time, storm and area; night readable | Auto (in place) + Human (look book) |
| Ocean | animated waves and foam replace the flat plane; collider kept | Auto (in place) + Human |
| Painted terrain | KLEOS/Terrain on the island; rock on cliffs; regional colour | Auto (in place) + Human |
| Grass and wildflowers | planted in the Outskirts only, never on roads or slabs; sway | Auto (planted, drawn) + Human |
| Stylized trees | every choppable tree and builder plant restyled; chopping unchanged | Auto + Human |
| Ambient life | butterflies, pollen, fireflies at night, birds, gulls | Auto (running) + Human |
| Look book | views at dawn, noon, golden hour, night, storm into Overhaul/<label> | Run by hand (KLEOS > QA > Look Book) |
| Greek architecture kit | fluted columns (Doric, Ionic, Corinthian) replace the cylinders, pediments, ridge beams, mosaics, merlons, arches; colliders and NavMesh untouched | Auto (kit parts, no gray-box columns left) + Human (look book) |
| Town character | Kaminos soot-stained stone, Sitaria whitewash and blue, Phoibeion marble and gold, Triodos and Agora awnings, Potters' terracotta; ruins weathered | Human (look book) |
| Braziers and torches | placed at temples, shrines, town squares, gates and the colosseum; flames and lights at night only | Auto (at least 8 fires) + Human (night walk) |
| Performance probe | frame time and GPU time at fixed views with shadow and grass settings | Run by hand (KLEOS > QA > Performance), report in Logs/QA/perf_<label>.txt |
| Performance budgets | each play stage's median frame (25 ms editor) and worst frame outside loading screens (1 s editor), scene load times (8 s), scene dressing times (6 s), dressing finished, shader warm-up list warmed; hitches over 250 ms listed with their causes | Auto (stage "Performance budgets", from `HitchProbe` segments per stage) |
| Graphics quality | presets Low to Ultra reach the pipeline copy (Low: shadows 70 m, grass 65 m; Ultra: shadows 150 m) and the project asset is untouched; preset picked from the hardware on first start | Auto (budget stage) + Human (Settings > Video looks) |
| Build hitch run | a development build started with `-kleosPerfRun` plays start-up, solo start, Trial 1, walking into a tunnel, the City load and the City, then writes load times, frame times per segment, hitches with causes and City draw stats | Run by hand: `sh Tools/agent/perf_build.sh <label>` (Editor open) -> Logs/QA/perf_build_<label>.txt |
| World audit: hanging pieces | every piece starting at a structure's base reaches the ground along its whole footprint (visible mesh, its own frame) | Auto (world audit, report only) |

### Audio
| Feature | Working means | Check |
|---|---|---|
| Mixer and volumes | five buses (Music, Ambience, Effects, UI, Voice) with settings sliders | Auto (mixer loaded) + Human (sliders) |
| Sound bank | every sound event has a final file, a Kenney stand-in or a synth stand-in | Auto (every event has a sound) |
| Music | menu, explore (with rests), night, combat, labyrinth, colosseum, boss chosen by state, crossfaded | Auto (music playing) + Human |
| Ambience | layers by area, time of day, storm and coast | Auto (layers chosen) + Human |
| Event sounds | footsteps by surface, combat, bow, spells, mobs, Minotaur, chests, chopping, pickups, crafting, UI, match stingers | Human (listen) |
| UI skin | OFL fonts load (Lato body, Cinzel titles), code-drawn frame, fill, button and slot sprites build | Auto (smoke check) |
| UI art layout | every screen with the new fonts and frames: no cut-off or overlapping text | Auto (UI audit in Menus, HUD and inventory stages) + Human (look) |
| Effects | shared particle effects play (hit, block, parry, motes) and clear within 3 s; weapon trails attached to the player | Auto (Practice stage, screenshot `effects`) + Human (feel) |
| Bean characters | the player is a bean: every part hangs from the hips (`IsAssembled`), nothing of the old proxy body, mannequin or a second animator is left (`HasOnlyTheBean`); a spawned Spartoi wears its creature body and plays its death fall | Auto (Solo player systems) + Human (look, motion: `Tools/agent/Bean.cs` frame strips) |
| Minimap | its camera is 100 m+ above the player and the picture has real terrain colours (not flat green) | Auto (Solo player systems) |
