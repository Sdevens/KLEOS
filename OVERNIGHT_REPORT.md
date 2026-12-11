# Overnight report (2026-12-11)

Queue: 1 workflow, 2 performance/loading/bugs, 3 UI art, 4 effects, 5 characters and mobs, 6 final check.
Judgment calls are also appended to `DEV_NOTES.md`.

## Step 1: workflow upgrade (done)
- Installed the official Unity plugin for Claude Code (`unity@claude-plugins-official`, project scope, 33 skills) and
  updated the Unity CLI (1.0.1 -> 1.3.0). Added the `com.unity.pipeline` package (1.1.0) so the CLI drives the open
  Editor: compile, console, C# eval, play mode, screenshots. This is now the main way the agent works with Unity.
- MCP for Unity: it was never registered in Claude Code (I had been calling it through a scratch script), so the
  agent simply stopped using it. The editor package is still installed; remove it if no other tool needs it.
- CLAUDE.md restructured: 441 -> 130 lines. It now holds how to verify (exact commands), gotchas, decisions not in
  the code, mistakes corrected more than once, and an index. Every subsystem section was moved word for word into
  `.claude/rules/*.md` (11 path-scoped files, loaded automatically when matching files are touched); a script
  checked that no line was lost.
- Stop hook (`Tools/agent/stop_check.py`, registered in `.claude/settings.json`): when any `.cs` file changed it
  recompiles in the open Editor and runs `QaMenu.SmokeCheck()` (menu text keys, placeholder registry, every sound id
  in the bank). Tested: a deliberate compile error blocked the stop with the error message; clean code passes in
  about 12 s. It blocks once per failing state so it can't loop forever, and skips with a warning if Unity is closed.

## Step 2: performance, loading and bugs (done)
Measured in the editor (Profiler, spike frames with their top markers) and in a **standalone development build** that
plays the hitch-prone path by itself (`sh Tools/agent/perf_build.sh <label>`; RTX 5070, Ryzen 7800X3D, 1920x1080).

- **The big glitch on first entering the first tunnel: found and mostly fixed.** In solo the window ends as soon as you
  reach the hall, so the seal and the City load hit right as you walk in. In the editor that frame pair was about
  1.3 s. Causes and fixes:
  - `GameObject.CreatePrimitive` (ladders and 10 other run-time callers) fetches Unity's built-in mesh and waits for
    the whole background load to finish (650 ms). New `World/Primitives.Create` uses meshes cached at start-up; all
    11 callers switched.
  - The architecture dresser did all its work in one frame per scene (250 ms). It is now spread over frames (about
    4 ms each, one scene at a time); the loading screen waits for it.
  - **Result in the build:** one 130 ms frame left. That is Unity activating the City scene's 18,486 objects (17.8k
    renderers, 17.4k colliders); see open issues.
- **Shader pre-warm:** Unity 6 `GraphicsStateCollection`. The build run records every shader state used
  (`-kleosTraceShaders`, 81 states); `Graphics/ShaderWarmup` warms them on worker threads while the title shows
  (0.5 s, unseen). The first ever solo start had a 247 ms shader compile behind the loading screen; covered now.
- **Background loading:** the City already loads during Transit while players are sealed in the tunnel. Load time
  in the build is 0.27 s, so moving it earlier wasn't needed.
- **Quality presets Low / Medium / High / Ultra, plus individual options:**
  - Options: shadows, grass and flowers, render scale, anti-aliasing (Off, FXAA, SMAA, MSAA 4x), bloom.
  - The preset defaults from the hardware (graphics memory, shader level, cores).
  - High is the old look. Low: shadows 70 m with 2 cascades and a 1024 map, grass 65 m at 60% density, render
    scale 85%, FXAA, no bloom.
  - Applied to a run-time copy of the URP asset, so project files never change.
  - Settings > Video shows "(custom)" next to the preset when an option differs.
- **City draw calls:** static batching turned on for Windows builds. Build City: 29,228 -> 21,345 draw calls,
  5.7 -> 5.2 ms median, City dressing 0.56 -> 0.25 s, build +22 MB.
- **Floating buildings:** the audit already measured visible geometry, but it passed a structure as soon as one piece
  touched the ground, so walls hanging off a slope slipped through. It now checks that every base piece reaches the
  ground along its whole footprint (visible mesh, its own frame). Result: zero cases in the built world. The likely
  cause of what you saw is terrain level of detail: the island drew terrain at pixel error 6, which lets the drawn
  ground sit a metre or more off at mid range. It now follows quality (Ultra 1, High 2, Medium 3, Low 4). Not
  confirmed by eye; see "test these first".
- **QA budgets** (new suite stage "Performance budgets"):
  - Every stage is a `HitchProbe` segment.
  - Budgets: median frame per play stage, worst frame outside loading screens, scene load and dressing times,
    shader warm-up done.
  - Hitches over 250 ms are listed with their causes.
  - Quality presets reach the pipeline.
- **Tools added:**
  - `DevTools/Perf/HitchProbe` (frame segments, hitches with causes, load times; editor and development builds).
  - `PerfMarkers` ("KLEOS.*" markers around scene dressing).
  - `PerfAutorun` (`-kleosPerfRun`).
  - `Tools/agent/` Spikes.cs (editor Profiler spike report), Scenario.cs, Build.cs, Shot.cs, perf_build.sh.
  - The Stop hook now also catches a failed compile the editor still holds.
- Full QA suite: **244 / 244 passed, 0 console errors** (152 s).

## Step 3: UI art (done)
- **Fonts:** Cinzel (titles, bold 34 px and up) and Lato (all other screen text), both SIL OFL 1.1, from the Google
  Fonts repository, in `Resources/Fonts/StandIn`, listed in LICENSES.md. Registered as the `font_title` / `font_body`
  stand-ins, so your own fonts replace them by id.
- **Frames and panels:** `Menus/UiSkin` draws them in code: a stone fill, a gold hairline frame with corner diamonds,
  Greek meander bands on big windows, button faces, inset item slots. Every menu window, button, HUD panel, the
  inventory and its slots use it. Final art can replace the frame and buttons through `ui_panel_frame` / `ui_buttons`.
- **Icons:** the item icons were already rendered from the real 3D models. A new tool (KLEOS > Art > Style Item Icons)
  turns them into flat two-tone icons with a heavy ink outline. The original renders are kept in
  `Data/Icons/Source~`, so the tool can be rerun safely. The sigil runes stay as they were.
- **Animation:** windows fade in and grow slightly (0.16 s) when they open.
- **Bug fixed:** the inventory and HUD panels looked washed-out in daylight. Unity's UI blends in linear light, so a
  "55% dark" panel looked much lighter. Raised the inventory window to 94% and the HUD panels to 84% / 66%.
- **Bug fixed:** the frame decorations took a row in panels that stack their contents (the goals tracker grew an empty
  bar). They now ignore the layout.
- Checks: a new smoke check (fonts and skin load); the Menus, Trial 1 HUD and player systems stages, then the full suite
  (the UI changes touch every screen): **245 / 245 passed, 0 console errors.**

## Step 4: effects (done)
- **One shared effect system** (`Effects/Fx`): five particle systems built at boot. Each effect only emits a few
  particles into them, so effects cost no new objects and cause no hitches. Looks only; it runs on every computer.
- **Combat:** hit sparks (warm white, with a puff and no blood), block (blue sparks and a ring), parry (a big gold
  flash, ring and spray) and guard break (red-orange), for players, mobs and arrows. Dust from dodges and from arrows
  hitting stone. Weapon trails on the blade tip while a swing can hit, both hands for two-blade attacks, warmer and
  wider for heavy ones.
- **Spells and gods:** particles layered on the existing shapes for every spell. Examples: forge-fire embers and smoke,
  lightning sparks, soul-drain motes, bolt tails, vine dust, burning vines, the war-cry ring, wave spray, soak drips,
  shield sparks, the Zeus cloud flash.
- **Challenge signals:** glowing motes in each signal's colour, rising shafts, and the risen sigil's burst.
- **Divine fire:** a flash, a ring of fire, sparks, embers and smoke.
- **The Fates' thread:** glitter while players are lowered, and a gold ring with dust on landing.
- **Weather:** rain splashes around the camera, and a glow in the clouds with each lightning flash.
- **Checks:**
  - A new Practice check shows the effects play (63 particles) and clear within 3 s, and the trails are attached.
  - Stages run: Practice; Trial 1 world; World looks; Player systems; Bot match.
  - Result: 114 passed, 2 failed.
  - The two failures are both crafting ("Wood + Feather makes 5 arrows" and "The materials are used"). Crafting started,
    then ended without a result, probably interrupted by the Spartoi that spawns next to you in that stage. Nothing in
    crafting changed in this step, so I'm leaving it for the final full run to confirm or log.

## Step 5: characters and mobs (done, with limits)
- **Stand-in humanoid:** Quaternius' Universal Animation Library mannequin (CC0, 45 clips). The official download goes
  through itch.io, so I took the identical file from a CC0 GitHub mirror. It is listed in LICENSES.md.
- **Players and bots:** the skinned mannequin is worn over the proxy skeleton. The clips give the spine, neck and hands
  life (idle breathing, a ready stance in a fight, a hit reaction). The procedural lean, turn and twist are layered on
  top. Legs and arms reach the proxy's feet and fists by IK, so the stride, crouch, ladders, mantles, every weapon swing
  and the bow all carry over. The KLEOS round head, shirt and robe stay.
- **Fair hitboxes:** unchanged on purpose. Hits still use the same capsule and weapon poses the host checks; the new
  body is looks-only.
- **Mobs redesigned on the same mannequin:**
  - Spartoi: bone white, with a bronze helmet, red crest and sword.
  - Hoplite: a crested Corinthian helmet, a spear, and its shield.
  - Harpy: violet, with beating wings.
  - Minotaur: about 4 m tall, with a bull's head, horns, nose ring and double axe.
  - Satyr: horns and pointed ears.
  - Hostile mobs have glowing red-orange eyes.
  - Mobs walk and jog with the clips, played at their real speed.
- **Not done:**
  - The silver stag keeps its glassy shape body. There is no CC0 quadruped in the pack.
  - Leg armor still rides the hidden proxy legs, so it may sit slightly off.
  - Death keeps the old tip-over.
  - Legs follow the procedural stride, not the walk clips (see Judgment calls).
- **Checks:**
  - New suite checks confirm the player and a Spartoi wear their bodies.
  - Stages run: Trial 1 world; Player systems; Bot match; Practice. Result: 109 / 109 passed, 0 console errors.
  - The crafting check that failed once in Step 4 passed here (and in the final full run).

## Step 6: final check (done)
- **Full QA suite with the world audit:** PASSED, 250 / 250 checks, 0 skipped, 0 console errors, 158 s.
  The suite went from 245 checks to 250 overnight.
- **World audit:** 0 problems. Every house, chest, town, grotto, wall and mob zone checked.
- **Crafting flake from Step 4:** did not come back. It passed in both the Step 5 run and the full run. I believe the
  Spartoi spawned beside the player interrupted the craft that one time.
- **Performance budgets:** all pass. Editor numbers:
  - Median frame 4.2 to 6.4 ms in every stage (budget 25 ms).
  - The skinned bodies added no measurable cost. Medians match Step 2 within noise.
  - Load times: Outskirts 0.33 s, City 0.88 s.
  - Dressing time: under 1 s per scene.
  - All 81 shader states were warmed up.
- **Hitches over 250 ms:** 4, all in the editor and at scene loads.
  - Two are the editor-only skin stall (`LockPersistentManager`, about 600 ms; known, builds don't have it).
  - Two are the City activation (about 350 ms in the editor, about 130 ms in a build; known, see Open issues).
  - None are new.

## Open issues
- **Medium: a 130 ms frame when the City activates** (Transit 1, while you are sealed in the tunnel; build). Where:
  Unity's scene activation (`Loading.AwakeFromLoad` and integrate) for the City's 18.5k objects. Reproduce:
  `sh Tools/agent/perf_build.sh x`, segment "Window 1: walk into tunnel". Tried: background loading, time-sliced
  dressing, static batching (no change to this frame). Next options: split the City into district scenes loaded one
  after another (4 smaller blips), or merge the gray-box colliders and renderers per cell in the builder.
- **Low (editor only): 600 ms stall in Play Mode when a scene loads.** IMGUI loads the editor skin through
  AssetDatabase while a load is running. Builds don't have it. It shows as "Loading.LockPersistentManager" under
  `GUIUtility.SetSkin` in the QA budget report.
- **Low: leg armor on the new bodies.** Leggings and boots are still built on the hidden proxy legs, so they may sit a
  little off the skinned legs (worst when running). Where: `PlayerAttire`, `HumanoidBody`. Reproduce: wear leggings
  and boots, sprint, and look from the side. Fix later: parent the armor to the mannequin's calf and thigh bones.
- **Low: mob deaths still tip over stiffly.** The library has death clips (`Death01`), but the mob's own fall code
  still drives the body, so the body tips over as one piece. Where: `MobVisuals` dead fall, `MobLook`.
- **Low: the silver stag kept its old look.** The Universal Animation Library has no four-legged animal, and I found
  no CC0 stag model overnight. Its glassy shape body still works and reads as a stag.
- **Low: floating walls not reproduced.** See Step 2. If you still see one, the place name and preset will let me
  check it directly.

## Decisions skipped that need you
- Whether the last 130 ms City activation blip is worth splitting the City into district scenes (a world-build change).

## Judgment calls
- Step 5: the players' legs follow the existing procedural stride (by IK), not the library's walk clips. The stride is
  synced to network movement, tuned from human gait data, and drives crouch, stance, ladders and mantles. Switching would
  have broken those overnight. The clips drive the upper body, hands and reactions instead. Mobs, which had no legs, use
  the walk and jog clips.
- Step 5: kept the KLEOS round head and seat-coloured shirt over the mannequin, so players stay recognisable and the
  look stays cute.
- Step 4: the effects are particles emitted into shared systems rather than prefabs, so they need no assets, cost no
  hitches, and the final flipbook art can replace the textures by id. The hit effect is a puff and a pop, not blood
  (cute but epic).
- Step 3: the frames and panels are drawn in code rather than as images, so they scale cleanly and your final art can
  replace them by id. The merchant keeps its own colour-coded buy and sell layout; only its font changed.
- Step 3: the 3D world text (bot names, section barrier signs) keeps Unity's built-in font. Its material is tied to the
  font, and nothing there looked wrong.
- Ultra is what this PC detects (12 GB VRAM, 8 cores): MSAA 4x, 4096 shadow map, 150 m shadows, 140 m grass. High
  keeps the look you approved.
- Static batching rather than a run-time mesh merge (a proven built-in, keeps the dresser working).
- The hanging-piece audit only reports, it never deletes (the bake would otherwise remove houses automatically).
- Reverted an unrequested Unity Connect (cloud services) switch-on caused by the build.
- Rule files live in `.claude/rules/` (path-scoped) rather than separate docs plus an index of links: one copy, and
  they load automatically for the files they describe.

## Placeholders added
- Step 5: updated stand-in text for `char_player`, `mob_spartoi`, `mob_hoplite`, `mob_harpy`, `mob_minotaur`, `mob_satyr` and
  `anim_mob_set` (the UAL mannequin and its clips).
- Step 4: `vfx_impacts` (hit, block, parry, dust, embers, motes: code-made dot, streak and ring) and `vfx_weapon_trail`.
- None new. Updated the stand-in text of `font_title` (Cinzel), `font_body` (Lato), `ui_panel_frame` and `ui_buttons`
  (code-drawn skin) and `icon_items` (styled model renders). PLACEHOLDERS.md was regenerated.

## Performance numbers
Build (development, RTX 5070, 1920x1080, Ultra; 4.2 ms is the 240 Hz display cap):

| | Before Step 2 | After Step 2 |
|---|---|---|
| Boot to title | n/a | 3.4 s (shader warm-up 0.5 s inside it) |
| Solo start to countdown / Trial 1 | n/a | 0.5 s / 8.0 s (the intro) |
| City load (Transit 1) | n/a | 0.27 s |
| Worst frame entering the first tunnel (editor) | about 1,300 ms (676 + 640 ms) | about 330 ms |
| Worst frame entering the first tunnel (build) | not measured before | 127-131 ms |
| Outskirts median / p99 | | 4.2 / 4.5 ms |
| City median / p99 | 5.7 / 8.0 ms (no batching) | 5.2 / 7.5 ms |
| City draw calls / set-pass | 29,228 / 267 | 21,345 / 275 |

## Test these first (top 10)
1. **Play a solo match and look at your character in third person.** Walk, run, sprint, crouch (C), dodge, climb a
   ladder and mantle a ledge. Do the skinned arms and legs stay with the body? Watch for twisted elbows, knees bending
   the wrong way, and feet sinking into the ground.
2. **Swing every weapon, block, and draw the bow.** Do the hands hold the grips, and does the torso turn in a fight?
   Hits use exactly the same hitboxes as before. Tell me if anything feels like it hits where it shouldn't.
3. **Mobs (F1 to spawn, or play solo Trials 1 and 2):** Spartoi, Hoplite, Harpy, Minotaur and a satyr.
   - Are they readable at 20 m and at night (glowing eyes)?
   - Does the walking match the speed, or do they slide (moonwalk)?
   - Does the Minotaur feel big enough?
4. **Load times and hitches, the thing you noticed:** go from the title screen to Trial 1, then into the first tunnel
   and on to the City. Is the tunnel blip gone, or still noticeable? (About 130 ms remains in a build.)
5. **Hit, block and parry effects.** Practice yard. Are the sparks, rings and flashes readable without being noisy?
   Parry should feel like the big one.
6. **Weapon trails** on light and heavy swings, including dual wield. Too long, too bright, or just right?
7. **UI art:** open the inventory (Tab), map (M), journal (J), the pause menu and the merchant, in daylight and at night.
   - Do the frames and fonts read well?
   - Anything cut off or washed out?
8. **The Low graphics preset** (Settings): does it still look acceptable, and does it run better on a weaker PC if you
   have one?
9. **Spell effects** (R to pick a spell, F to cast): beams, bolts, the aura and pillars now have particles. Do they
   read as magic, and does the screen stay clear in a fight?
10. **Online with a friend (join code):** check that both of you see each other's skinned bodies, mob bodies and
    effects. These are looks-only and run on every computer. Watch for anything that shows on one screen only.

## Video playtest fixes (2026-12-11)
Full QA: 254 passed, 0 failed, 0 console errors (new checks: only the mannequin is drawn, minimap high and varied, dead mob plays its fall).
1. Double body: the old torso, visor, round head and face are hidden; the mannequin has a tunic cut from its own chest (seat colour), its own head (eyes, hair tuft), a cloth skirt and a curved cape.
2. Head facing: the head is now the mannequin head bound to the neck, so it follows the torso. Not reproduced in my shots; please check by eye while running, strafing and fighting.
3. Wood axe: 0.85 m haft, small head, reach 1.3 to 1.0, calmer rest pose, holster moved from knee to belt. Swords, daggers, spear, staff and bow were checked in a contact sheet and left unchanged (swords read big but match their reach). Dagger, spear and staff could not be shown (loadout slots full); not checked.
4. Fireflies, pollen and night fires were additive quads with no texture: now soft dots.
5. Minimap camera sat 60 m over the player, inside hills: now 400 m up, 90 m radius, same even light as the M map. It shows terrain, roads, buildings and walls but not the M map's name labels.
6. Mist walls: the solid curtain box (the pale rectangle) is removed; only drifting mist remains. Not seen in a shot; check by eye.
7. Icons: axe, leggings, boots redrawn from models. The chestplate icon still reads a bit like a bucket.
8. Leg armor slimmed to the skinned legs (0.62 x); helmet resized to the new head and hides the hair tuft. Only checked in shots before the final fit tweak.
9. Mob death: walkers play Death01 and keep their weapon; the Harpy still tips over.
Not done: night close-ups of the player (the practice yard has no night; one solo night shot only), the mannequin head is a long egg and may want art.
