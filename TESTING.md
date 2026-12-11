# KLEOS testing checklist

## What needs you (short list, most important first)

Everything with an objective answer (does it open, load, pay, swap, spawn, fit on screen, throw no errors) is now
checked by the automated QA suite: **KLEOS > QA > Run Full Suite** (about 3 minutes; report in
`Logs/QA/qa_report.txt`, screenshots in `Logs/QA/shots`). Last full run: 2026-12-11 (245 checks), all checks passed, no console
errors, world audit clean. The list below is only what a person has to judge: feel, look, sound and fun, and the few
things the suite can't reach (real keys and mouse, a second computer, a 720p window).

**Getting around fast** (all in the F1 panel, editor or development build):
- **F1 > TRAVEL**: a button for every town, district, sight, grotto, shrine, challenge, gate (outside, inside, far side),
  both black markets, the armories and the colosseum. **Fly** and **Noclip** (QUICK block too) with a speed slider:
  WASD, Space up, C down, Shift x3. "Back to where I was" undoes the last jump.
- **M map, right-click** anywhere: you are put on the ground there.
- **F1 > TRIALS**: "Solo at Trial 1 / 2 / 3", "End this step now", timer length 0.25x. **F1 > SKY AND CHALLENGES**: time of
  day, storm, open / go to / win any challenge. **VIEW AND PLAYER**: game speed 0.25x to 4x, god mode.

### Characters and mobs (the bean rebuild)
- Walk, run, sprint, jump, land, crouch, turn quickly, climb a ladder, mantle a ledge, vault, swing every weapon, draw the
  bow, cast: do the arms and legs stay attached to the bean at all times (no part detached, spinning or stretched wrongly,
  no feet through the ground)? Do the hands hold the grips?
- Feel of the animation: is the waddle, bounce, squash and stretch fun without being silly? Anything too strong or too
  frantic (legs at a sprint, landing squash, hit wobble, idle fidget)? All strengths are Inspector values on `BeanAnimator`.
- Hit reactions (flinch, stagger, knockdown, death flop) and the face (blink, open mouth when hurt, shut eyes when down).
- Armor on and off (helmet, chest plate, leggings, boots) over the tunic, belt, pouch and cape: no clipping, and a piece
  appears at once when equipped. Look from the front, side and back, standing and running. Can you tell players, bots
  and mobs apart from far away?
- Wood axe: size and hold now look right in the hand and on the belt? Every other weapon: held at the grip, not stiff?
- Leg armor and boots: fitted to the stubby bean legs. The helmet sits above the eyes and hides the hair tuft.
- Minimap (top right): shows terrain, roads, buildings and walls around you (90 m), like a slice of the M map. Check at night.
- Fireflies and pollen are small soft glowing dots, never squares. The mist walls at the map section edges look like
  drifting mist, with no flat pale rectangle in the sky.
- Item icons: wood axe, leggings and boots were redrawn. Do all the inventory icons read at 48 px?
- Mob death: Spartoi, Hoplite, Satyr and the Minotaur fall with an animation and stay down (the Harpy still tips over).
- Mobs (F1 spawn, or solo Trial 1 and 2): Spartoi, Hoplite, Harpy, the Minotaur and a satyr. Readable at 20 m and at night
  (glowing eyes)? Does the walk speed match the clip (no moonwalking)? The silver stag should still look like a stag.


### Effects (new: Step 4)
- Practice yard: swing at a dummy with each weapon. Do the swing arcs follow the blade tip (not the hand or the air
  beside it)? Hit (white pop), block (blue), parry (big gold), guard break (orange): can you tell them apart at a glance?
- Cast every spell (F1 > magic): fire embers, lightning sparks, bolt tails, vines, wave spray, war cry, aegis. Readable,
  not noisy? Do the effects hide the opponent in a 1v1?
- The Fates' intro: glitter on the golden threads and a gold ring when you land. Divine fire on someone outside the
  ring: flash, ring of fire, embers. Storm (F1 > SKY): rain splashes and a glow in the clouds with each flash.
- In daylight the white hit sparks are the faintest effect (they add light); say if hits need to read more.

### UI art (new: Step 3)
- Title, Settings, Pause, Journal, Map, inventory (Tab) and the merchant, at noon and at night: do the gold frames,
  meander bands and Cinzel titles feel Greek and cohesive? Is any text harder to read than before (Lato body)?
- Do windows opening with a short fade and slight grow feel snappy, not slow?
- Item icons (inventory, hotbar, merchant): do the outlined two-tone renders read at a glance? Sigil runes are unchanged.
- Fonts and frames are stand-ins (`font_title`, `font_body`, `ui_panel_frame`, `ui_buttons`): swap in your own later.

### Loading and hitches (new: Step 2)
- Start a solo run and walk into the first tunnel in Window 1 (the old "big glitch"): it should now be a short blip at most
  (about 0.13 s in a build, while you are sealed in). Then the City: does anything look undressed (gray-box) for a moment?
- Settings > Video: Graphics quality Low / Medium / High / Ultra, then Shadows, Grass and flowers, Render scale,
  Anti-aliasing, Bloom one by one. Does each change what it says at once? Does Low still look like KLEOS?
- Walk past a town on a slope (Sitaria, Kaminos) from 50 to 100 m away: do any walls still look like they float? If so,
  note the place (F1 > TRAVEL name or map spot) and the quality preset.

### Looks (new: visual overhaul)
- Play solo and walk the Outskirts at noon, then F1 > SKY > night, sunset and a storm. Is everything still easy to
  read (players, mobs, items, paths)? Is anything too bright, too dark or too busy? Does the grass sway feel calm?
- Compare `Overhaul/Before_LookBook` with the newest `Overhaul/Phase*` folder. Which places still feel flat?
- Chop a tree with the axe: it still falls and regrows, with the new look.
- **Buildings (Phase 3).** F1 > TRAVEL > Towns: Kaminos, Sitaria, Phoibeion, Triodos; then City districts (Agora,
  Acropolis, Theater, Potters' Quarter) and the colosseum. Does each town feel different? Do the columns, roofs and
  mosaics look right up close? Anything floating, z-fighting or poking through? F1 > SKY > night: are the braziers and
  torches lit, warm and not too bright?

### Sound (new: audio foundation, all stand-ins)
- Settings > Audio: move Master, Music, Ambience, Effects, Interface and Narrator; each should change only its own sounds.
- Walk on grass, road, sand and a temple floor: do footsteps change? Fight a Spartoi with each weapon and the bow, cast
  each spell (F1 > MAGIC), open a chest, chop a tree, craft, buy at the merchant. Anything missing, too loud or annoying?
- Music: title, exploring (plays, then rests), combat near an enemy, the tunnels, the colosseum, the Minotaur. Do the
  changes feel right and not too frequent? Ambience: Outskirts by day and night, the coast, a storm, the city, a tunnel.
- The whole list of what each sound should become, with generator prompts, is in PLACEHOLDERS.md.

### Solo (do these first)
1. [ ] **Combat feel.** Play > Solo. Q for the axe, then F1 > GIVE ITEM: Dagger, Short Sword, Spear, Staff, Hunting Bow +
   arrows. F1 "Spawn Spartoi in front of me". Try each weapon: light combo, hold for heavy, running charge, jump attack
   (plunge), crouch attack (sweep), X kick, V feint, middle mouse dagger throw, right click block / parry, Left Ctrl dodge.
   Is the timing readable, do hits feel like hits, is the Spartoi fair?
2. [ ] **Boss fight.** F1 > TRIALS > "Solo at Trial 3". Fight the Minotaur without god mode: are the floor warnings
   (Cleave fan, Slam circle, Charge line) readable in time, is parrying the Cleave and luring the Charge into a wall
   rewarding, do the phase roars feel dramatic? "Skip boss phase" to see phases 2 and 3 quickly.
3. [ ] **Tunnels by eye.** F1 > TRIALS > "End this step now" until GATES OPEN, F1 > TRAVEL > Gates and tunnels > a gate
   "outside", walk in. At the middle of the long leg you are moved into the hidden corridor: no flicker, jump or camera
   snap? Walk the hall past the merchant (E to trade), then on through the far exit when it opens: same check. Repeat at a
   colosseum gate in Trial 2 (F1 "Solo at Trial 2", End this step now).
4. [ ] **Movement feel.** Walk, run (Shift), sprint (double-tap W), crouch (C), jump, dodge, auto-run (Caps Lock).
   Mantle onto a ledge and vault a fence (F1 > TRAVEL > Towns > Sitaria has pens and walls). Climb a ladder (Travel to
   South Watchtower). Do the legs, lean and landing look right?
5. [ ] **Narration.** A solo run from Play > Solo through Trial 1: do the Fates' subtitles read well, are they spaced
   out, and is the hum (no voices recorded yet) acceptable? (Lines and timing are tested; only taste is left.)
6. [ ] **Look of the world.** Fly (F1 QUICK) over each town and district (TRAVEL buttons): nothing floating or sunk,
   towns readable from the road. F1 > SKY: midnight (dark blue but readable) and a storm (dark, rain, fog). The
   suite's screenshots `town_*`, `district_*`, `night`, `storm` are a quick first look.
7. [ ] **Title screen and menus by hand.** The circling island shot, hover and keyboard selection, every Settings tab,
   key remapping (Settings > Controls), a **720p window** (Game view 1280x720): nothing cut off.
8. [ ] **Real keys.** E, M, J, Tab, G, R, F, Esc, F1 with keyboard and mouse in a normal solo run: each does what the
   on-screen hint says. Esc pauses solo (title says "Paused").

### Multiplayer (after the solo list)
9. [ ] **Two editors.** Multiplayer Play Mode, host + 1 client (F1 > LAG SIMULATION on the client, 100 ms): movement,
   combat, the match intro, narration and the kill feed match on both. Esc must not pause with another person.
10. [ ] **Bots in a full match by eye.** Lobby, Fill to 4 (or add 7 bots), Start: do bots fight sensibly, use tunnels
   and shop, and does an 8-player match feel busy but fair? (Bot routes and shopping are tested; behaviour quality isn't.)

Below are the older, longer checklists, kept for reference. Most of their objective items are now in the suite (see
`TEST_PLAN.md` for which).

---

## 0000000. The Fates: narrator, thread motif and match intro (new) [script]
Checked in play mode by script on 2026-12-10 (solo run, then a match with 4 bots; screenshots of the subtitles, the
thread row, the kill feed, the intro sweep and the golden-thread descent). No recordings exist yet, so every line plays
the soft placeholder hum. What still needs ears, eyes and keys is marked **By hand**.

### Lines, subtitles and goals
1. Play > Solo. During the intro (about 7.5 s) "The Fates" speak a match-start line; when Trial I begins Clotho speaks,
   and the goals panel (top left) gets "Trial I: arm yourself".
   - Expected: small subtitle in the lower third, the speaker's name in letter-spaced capitals over the line;
     Clotho silver, Lachesis gold, Atropos crimson, all three pale gold. It fades in and out. Two lines never overlap.
   - Script: match start, then Trial I, then (with bots) the gates line, then the first-death line, each in turn.
2. Every line also lands in the journal (J): `Lachesis: "..."`.
3. Settings > Accessibility > Narration subtitles off: no subtitle (the hum still plays). Settings > Audio >
   Narrator voice (the Fates): changes the narration volume only.
4. **By hand, ears:** while a Fate speaks, the rest of the game (thunder, swords) dips to about 40% and comes back.
5. F1 > THE FATES (NARRATOR): every line of the script is a button. Click one: it plays at once with its subtitle
   (no goal is set from here). "Queue it with the rules" sends it through the normal queue instead. Host: "Send to
   everyone" plays it on every computer. "Snip" plays the scissor sound. A `*` marks lines that have a recording.

### Rules worth checking
1. **Deaths** (4 bots, F1 "Kill 1 bot" a few times): every death plays a soft snip on every computer. The first
   death always gets "The first thread is cut. It begins." After that a death line at most every 20 s; the last
   three deaths (3, 2, 1 left) always get a line. With 3+ starters, reaching 2 alive: "Two threads. One loom."
   - Script: two bots killed at once: snip, then (after the critical gates line) the first-death line, then another.
2. **Your death:** let a mob or a bot kill you: Atropos speaks to you only ("Your thread is cut..."). Left outside
   when the gates close: "We warned you." In solo: "Even heroes are cut short."
3. **Priority and spacing:** critical lines (gates open, 10 s left, the tunnel, the countdown, the arena fire) go
   first and are never held back; other lines start at most once every 10 s, and a line that waited too long is
   dropped.
4. **Gates:** F1 "End this step now" to the window: Lachesis "The labyrinth opens...", the goal "Enter a tunnel".
   Stay outside: with 10 s left Atropos says "Your thread grows short. Run." (only to you, only if outside).
5. **Tunnel:** walk into the hidden corridor once the exits wait: "Rest, little threads..." (only to you), goal
   "Rest in the passage".
6. **Hints:** halfway through Trial I (timer 0.25x helps), up to two hints for challenges still open and possible
   now (Artemis only at night, Apollo only by day without a storm); each one also becomes that challenge's goal.
7. **Sigils:** win a challenge (F1 CHALLENGES, Win) and pick up the sigil: everyone else hears a claim line
   (Zeus, Poseidon, Hades have their own), you hear "The gods have noticed you."
8. **Low health:** drop under 25% health: "Your thread frays." (heal past half to hear it again, 45 s apart).
9. **Sky:** F1 SKY "Force a storm now": "Father Zeus stirs." The sky passing sunrise or sunset: "The light is turning."
10. **Trial III:** "The final trial..." (not in solo), the ring starting to close: "The loom tightens." Winner:
    "Your thread is woven into legend..." Solo Trial III: the Minotaur wakes (Atropos), first roar (Lachesis),
    victory (all three).
11. Variants rotate: the same event does not repeat a line until its others have been heard, across matches too.

### Thread motif
1. Start a match with 4 bots. The status panel's alive count is a row of golden threads (one per contestant) with
   the number beside it; "N of M alive" (or "gates open at N") under it.
2. Kill a bot: a thread snaps from the right, the lower part falls and fades, the crimson stub swings and keeps
   dangling.
   - Script: two snapped stubs seen after two deaths.
3. The kill feed at the top right, under credits: "Killer [scissors] Victim (weapon)", newest on top, fades after
   7 s. Your own name is gold as killer and crimson as victim.
4. The post-match screen is headed "THE TAPESTRY".
5. Solo: the panel still says SOLO RUN (no threads).

### Match intro
1. Play > Solo, or start any match on the island: the camera sweeps round the island and dives toward your spawn
   (about 4.5 s), then everyone comes down onto their spawn on a golden thread from the sky (3 s). The 3, 2, 1
   numbers show only at the end. Then "Fight!".
   - Script: screenshots of the sweep over the colosseum and of the descent with the thread.
2. Practice (Sandbox) and bot-only batches keep the old short countdown.
3. **By hand, Multiplayer Play Mode:** both editors see the same moment of the intro and the same lines.

---

## 000000. Movement feel and traversal (new) [script]
Checked in play mode by script on 2026-12-10 (keys driven from code, side-view frame strips). What still needs real keys
and eyes is marked **By hand**.

### Walk and run look
1. Practice (Play > Practice). Walk (W), run (hold Shift), sprint (double-tap W (stays on until stopped)), each for a few seconds,
   watching from the side (turn the camera).
   - Expected: knees bend; the front foot lands and the back foot pushes off; feet do not slide on the ground; the
     body leans more the faster you go, rocks a little over the foot that is down, and the free arm swings against
     the legs, elbow tucked at a run. Start and stop: a small springy lean, no snap.
   - Script: walk and run frame strips looked right (heel strike, passing pose, knee drive, lean).
   - **Legs under the body (fixed 2026-12-10):** at run and sprint the planted foot lands under or just ahead of the
     hips, the back foot pushes off only a little behind, and the heel folds up under the body as the leg swings
     through. The legs must never trail out behind a forward-tipped torso; the torso bends at the hips. Feet are
     small (0.25 m long, 0.12 m wide, about a seventh of the height), not blocks.
   - Script: side and back renders at 4, 7.5 and 11 m/s (unspawned Player copies moved at fixed speed on a flat
     floor) showed the foot ahead of the hip at contact and the torso sitting on the legs.
2. Crouch (C) standing and walking: the knees bend, the legs are not squashed.
3. Jump and land from a ledge: legs tuck in the air, a short knee dip on landing.
4. Wear the leather leggings and boots (F1 give item, or the armory): knee pads and shin guards bend with the shin.
5. **By hand:** watch a bot or a second player (Multiplayer Play Mode) walk and run: same motion on their screen.

### Mantle and vault
Practice yard, or any wall: set up blocks with F1 if needed (a crate, a farm wall, a temple step block).
1. Walk into a ledge about chest high (1.3 m) and keep pushing: you pull yourself up onto it in under half a second.
   - Script: 1.3 m block mantled (walking and running), ended on top.
2. Jump at a higher ledge (1.9 m): you grab it and pull up. A 2.6 m wall: nothing.
3. Run (Shift) at a low fence (0.8 to 1.0 m): you hurdle it without slowing. Walking into one also vaults it.
4. A 1.3 m block under a low roof (no room to stand): nothing happens.
5. Crouched, or while blocking or swinging: no mantle.
6. **By hand:** does it feel predictable? Too eager on crates and chests (it climbs anything you push into for 0.12 s)?
   Tune `PlayerTraversal._pushTime` and the heights on the Player prefab.
7. **By hand:** bots in a match climb over low walls and fences on their own when they bump into them.

### Ladders
F1 > CHALLENGES or the map to get around; ladders are in the Outskirts (South Watchtower south of the city, a granary
silo at Sitaria, the Great Forge and a smithy at Kaminos, a treasury at Phoibeion, the stable at Triodos, a cottage at
Sitaria) and in the City (two stoas, 14 tall houses).
1. Walk into the foot of the South Watchtower ladder: you grab it. W climbs (about 4 s for 21 m), you step out on top.
   - Script: up 21 m in 3.6 s + 0.4 s step-out; ended on the top.
2. On top, walk off the edge onto the ladder (looking away from the wall): you grab it and W takes you down.
   - Script: down 21 m in 3.6 s, landed at the foot, camera unchanged.
3. Halfway up press Space: you push off backwards and fall. Halfway up press C: you let go and drop.
4. On the ladder, look around with the mouse: the camera turns freely, the body stays facing the wall.
5. Get hit by a Spartoi while climbing: you are knocked off.
6. **By hand:** the views from the watchtower, the silo and a city rooftop; can a bow user hold a roof? Mobs and bots
   cannot follow you up (expected for now).

### Faster travel
1. Solo: double-tap W (stays on until stopped) across open ground with no mobs near: the stamina bar drains slowly (about 3 a
   second). Near a mob or after a fight: it drains fast (12 a second).
   - Script: edge (r 586) to the city wall (r 400): 16.2, 16.7 and 18.5 s sprinting, 24.3 s running. Away from mobs
     the sprint ended with about half the bar left; on a line that passed mobs it got down to 11%.
2. Run along a road (the ring road round the city wall, a gate road, the roads to the towns): noticeably faster.
   - Script: ring road sprint 12.2 m/s against 10.2 just off it; run 8.5 against 7.2.
3. City (F1 Trial 2): the four main avenues between the column rows are fast too; the side streets are not.
4. **By hand:** does the sprint feel good? Is the fight drain harsh enough to keep stamina meaningful in duels?

### Pickup list beside the inventory
1. Open the inventory (Tab) and pick something up (chop a tree: "+5 Wood"): the pickup list shows left of the window,
   not over it. Close the inventory: the list is back on the right.
   - Script (1440p): rows at x 60 to 540, window starts at 562.
2. **By hand:** a 720p window and a 4:3 or ultrawide window.

## 00000. Playtest fixes: bugs, information and navigation (new) [script]
Checked in play mode by script on 2026-12-10 (solo runs with 2, 4 and 8 sections, driven from code with screenshots):
practice yard, title backdrop and no doubled objects, challenge availability and sections, owl riddle rule, blessing
spacing, the Sun Temple steps (climbed 3 steps of 0.4 m without jumping), toasts, goals box and journal, the Zeus timer in
the goals box, map (Trial 1 and 2), compass, solo pause (trial clock and sky held), tunnel Loop and on-time walk
(both swaps, hall, door, exit), merchant buy, crafting Make / All, F1 panel. Found and fixed then: challenges opening
behind the mist walls, the owl always using its fallback riddle, a blessing on the owl's perch, the stag's home at
the city wall, the win toast's direction, the merchant trade spot left at the old hall (14 m from the route; now 2.6 m;
tunnel layout 3), the map title and close hint under N and S, the see-through F1 panel.
**Still by hand:** real keys and mouse (E, M, J, Esc, F1 clicks), a 720p window, bots in the tunnels, multiplayer
(Esc must not pause), and the messenger timer and Minotaur under pause.

### Bugs
- [ ] **Practice**: Play > Practice. The training yard has no towns or trees floating in the sky, no mist walls, no trial clock.
- [ ] **Title backdrop**: the title screen shows "Raising the island..." briefly, then the circling shot shows towns, the city
  houses and the colosseum inside the wall. Then start Solo, Host (or the F1 offline lobby) and Practice from it: each starts
  normally, with no doubled chests, mobs or towns.
- [ ] **Artemis**: by day, walk to Phoibeion's Sun Court: only the mirror hint appears, not the stag. At night (F1 > SKY AND
  CHALLENGES > Midnight) walk round the mountain's slope (about 80 m from the summit, halfway down): the stag hint and the stag.
- [ ] **Athena**: F1 > SKY AND CHALLENGES > Athena Go. The owl is at a sight (Colossus, Watchtower, Aqueduct) or a hidden grotto, never at a
  town or the beacon. Press E on the owl **before** reading the riddle: "The owl only stares at you". Read the riddle at the
  omphalos, then the owl gives the sigil.
- [ ] **Blessings**: at Trial 1 and 2 start, loose blessings never lie within about 40 m of a challenge (look on the map M: no
  sigil at a town altar, the Oracle's Grove, the beacon foot, or the district challenge spots).
- [ ] **Poseidon's valves** are on the north, south and west avenues; none on the Acropolis. The obol never lies in a district.
- [ ] **Steps**: walk and run up the temple steps (city temples, Phoibeion's sun temple, the herm step) without jumping. Check
  you can still not walk onto tables or crates you should have to jump onto (0.62 m step limit).

- [ ] **Closed sections**: with 2 or 4 sections (lobby or F1 MAP SECTIONS), only the challenges whose town lies in an open
  section show hints or goals; walk to a town behind the mist from inside: nothing. With 8 sections all six Trial 1
  challenges are there.

### Information
- [ ] Toasts stay up longer when longer (5 to 15 s); long ones wrap onto two lines; banners too.
- [ ] Come near a challenge: a goal appears in the **GOALS** box at the top left, with the hint. The sealed catacomb door,
  the riddle text, the message run etc. update the goal's line. A timer (bellows, messenger, Zeus) shows in red in the box.
- [ ] **Zeus in a storm**: the 25 s survival timer is in the top-left box, **not** a banner over the middle of the screen.
- [ ] **J** opens the journal: open goals in full on the left, the last 60 messages on the right (newest first). J or Esc
  closes it. It never pauses. J is listed under Settings > Controls and can be remapped.
- [ ] A goal leaves the box when the challenge is won (by you or someone else) or its trial ends; the log says so.

### Navigation
- [ ] **M** opens the full map: the island from above (readable at night and in a storm), N/E/S/W, town, district and sight
  names, the 4 gates, your arrow turning with the camera, closed sections in dark red with red wall lines (Trial 1 with
  fewer than 8 sections), the trial area in gold (Trial 2: the city ring; Trial 3: the arena, and the fire ring when it
  closes), challenge markers. M or Esc closes it. In an online lobby M still reopens the lobby screen.
- [ ] **Compass strip** at the top: turns with the camera, N in red, NE/E..., numbers every 15 degrees; a found challenge and a
  won challenge's signal (2 min) show as coloured dots with distance, stuck to the edge when behind you. The trial panel,
  objective line and boss bar sit under it without overlapping; nothing at the top is cut off at 720p.

### Quality of life
- [ ] **Solo pause**: Play > Solo, note the trial clock, Esc, wait 20 s, resume: the clock has not moved. Same with the
  messenger timer, the arena ring and the sky. With other people Esc still never pauses.
- [ ] **Tunnel**: enter on time (F1 > TRIALS > End this step now until the window). The hidden walk is short: a 28 m
  corridor, a 16 m hall with the merchant stall halfway across, a 10 m passage with its door, then the exit nook. Swaps
  are still invisible on the way in and out (Loop too). Bots still reach the hall, shop and come out. Both markets (city
  wall and colosseum). Run the world audit afterwards.
- [ ] **Crafting**: Tab. Each recipe has **Make** and **All (N)**; one click starts the craft; recipes you can make are at the
  top; ingredients show have/need in green/red; Cancel stops it. Slots, Craft 1, Craft Max, Shift+click still work.
- [ ] **F1 panel**: fits the screen at 720p and 1440p and scrolls; QUICK block at the top; categories open and close and stay
  as you left them after restarting Play; "Close all" folds everything.

---

## 0000. Magic acquisition, day/night and magic visuals (new) [script]
Checked by script in a solo run: every challenge opened in its trial and was won through its real steps (forge ore and
bellows, orchard water, mirrors set to the answer, stag struck at night, message delivered, owl found, valves, obol and door,
the duel guardian spawning, Zeus's lightning hurting in a storm); sigils rose and landed; signals (forge smoke) seen;
a new round reset everything; the floating sigils and the spell wheel turning on a spell change. **Never played by hand.**

**Day and night**
- [ ] Start a solo run. F1 > SKY shows the time. Each match starts at a different time so Trial 3 begins near sunrise or
      sunset. Try every "Set time of day" button: nights must be dark blue but readable, sunrise and sunset orange.
- [ ] Trial 1 is 7 min, Trial 2 is 7 min. In Trial 2 a storm comes (rain, fog, lightning flashes, thunder) for about 2.5
      min. "Force a storm now" / "End the storm" work.

**God challenges** (F1 > CHALLENGES: Open, Go (puts you there), Win). Each can be won once per match; the first to finish gets
the sigil, which rises from the altar in light and lands after about 2.5 s; everyone gets a toast with the direction and
sees or hears the signal. Trial 1 ones need the Outskirts (Trial 1); Trial 2 ones need the City (F1 "Start at Trial 2").
- [ ] **Hephaestus, Kaminos:** E on a glowing ore lump at a slag heap (it floats over your head), E on the crucible in the
      Great Forge; three times. Then E on the bellows and stay close 5 s (walk away: it resets). Signal: black smoke from the
      great chimney. Die while carrying: the ore goes back to its heap.
- [ ] **Demeter, Sitaria:** E at the well (water over your head), E on a dying tree (brown crown) in the orchard; three
      trees. Signal: the orchard turns pink with blossom.
- [ ] **Apollo, Phoibeion (day only):** three bronze mirrors on stone posts by the Sun Court (1 to 3 gold studs on each
      post), and Apollo's sun lens (a gold disc on a tall pole) that shines a steady shaft of sunlight onto mirror 1.
      The mirrors can't be moved, only turned. Walk to a mirror's post and press E on the bronze crank at hand height:
      you now hold it. Moving the mouse left/right turns the mirror, up/down tilts it; the camera stays still and you
      can't walk, fight or cast. The beam is drawn live as you turn, with a glowing spot where it lands, and the E
      prompt box says what it reaches ("mirror 2", "a wall or the ground", "the open sky", "THE ALTAR"). E again lets go
      (walking more than 4 m away also lets go). Aim 1 -> 2, then 2 -> 3, then 3 -> altar; the beam only counts bouncing
      in that order. Check: the marble screen blocks mirrors 1 and 2 from the altar; a mirror turned a few degrees off
      misses (the beam turns twice as far as the mirror); while you hold a mirror nobody else can grab another one.
      At night or in a storm the beam is gone. Signal: a light beam from the Sun Column. F1 > CHALLENGES > Win still
      solves it at once.
- [ ] **Glowing materials keep their glow:** select Embers, SunGold or a Sigil...Glow material in the Project window and
      look at it in the Inspector; then `git status`: no .mat file should change. If one ever loses its glow, KLEOS >
      Repair Glowing Materials fixes all of them (Unity also warns in the Console at start-up when one is broken).
- [ ] **Artemis, the mountain of Phoibeion (night only):** set Midnight. A see-through silver stag wanders the mountain and
      runs when you are near. Hit it once (sword, arrow, spell): it vanishes and the sigil appears. At dawn it fades.
- [ ] **Hermes, Triodos:** E on the scroll by the herm; a 30 s timer appears. Run to the brazier at the foot of Hermes'
      Beacon (north-west cliff) and press E. Too slow: the message is lost, take a new one. Signal: the beacon blazes.
- [ ] **Athena, Oracle's Grove:** E on the riddle stone: a toast gives a riddle naming a landmark. The owl sits on a post
      near it (F1 "Go" puts you by the owl). E on the owl. Signal: an owl cry.
- [ ] **Ares, the theater (Trial 2):** E on the red altar in the orchestra: a Hoplite with a red crest steps out. Kill it.
      Leave the theater or die: it vanishes and the duel can be tried again. Signal: a war horn.
- [ ] **Zeus, the Acropolis (Trial 2, storm only):** the altar stands in front of the temple. Without a storm it says it is
      silent. Force a storm, press E: for 25 s glowing circles appear near you and lightning strikes them (26 damage).
      Keep moving; leave (20 m) and it ends. Signal: thunder and a huge bolt.
- [ ] **Poseidon, the Agora (Trial 2):** three valves with blue lights far apart in the city streets (F1 "Go" goes to the
      first). E opens each; all three: the dry fountain erupts. Signal: a tall jet of water.
- [ ] **Hades, the Potters' Quarter (Trial 2):** a sealed stone door near the kilns. A glowing violet obol lies somewhere in
      the city streets (F1 "Go" goes to it). E takes it (it floats over your head), E on the door: it sinks. Signal: a wail
      and violet mist.
- [ ] Bots: add bots, Trial 1. Now and then a bot walks to the forge, orchard or herm and does it (watch the toasts).
- [ ] New round: all challenges are open again; old smoke and blossom are gone.

**New spells and blessings** (F1 > MAGIC, Give and equip)
- [ ] Artemis Silver Arrow (bolt): the target is outlined through walls for 6 s. Athena Aegis: a shield in front for 3 s
      stops arrows and spells, halves melee from the front. Ares War Cry: red aura, +30% melee, no stagger, nearby enemies
      flinch. Poseidon Tidal Wave: knocks back and down, soaks (lightning x2 on the soaked, puts out fire, washes vines
      away). Hades Soul Drain (hold): drains health and heals you half.
- [ ] Blessings share the 3 spell slots and are always on (R skips them): Heracles +15% weapon damage, Atalanta +12% speed,
      Asclepius slow healing, Hecate +40 ichor and faster refill. Found in hidden grottos and at landmarks; no sigils lie
      loose in the world or in chests any more.

**Floating sigils and the spell wheel**
- [ ] Equip two spells and a blessing. They float behind your shoulders; the chosen spell hovers over your head. R: the two
      swap with a spin and a flash. Other players and bots see the same.
- [ ] The spell bar is a vertical wheel right of the hotbar: chosen spell large in the middle with F on it, the next smaller
      and faded below, the previous above. R rolls it up. Blessings are small squares beside it under "BLESSINGS".
      With the inventory open, clicking a spell or blessing puts it back in the pouch.

## 000. UI fixes batch (new) [script]
Checked by script, with screenshots at 1920x1080 and 2560x1440: merchant and inventory layouts; a sell confirm on an
equipped item; Feather then Wood Shift+clicked into crafting; Craft Max making 6 arrow packs in a row; moving, unbinding,
equipping and dropping spells; both short swords glowing while charging; stowed weapons looked at from behind and the side;
the world audit's new wall check (0 gaps, and it finds a gap when one filler is hidden).

### Merchant screen
- [ ] F1 "Go to the merchant", E at the stall. Every buy row shows its price on the right in one straight column; every sell row shows "+N" (what you get).
- [ ] Nothing is cut off at the right edge of a row or at the bottom of the window; icons are whole; all text is easy to read.
- [ ] The big "BLACK MARKET" sign above the stall disappears while the screen is open and comes back when you close it.
- [ ] The window does not cover the hotbar or the spell bar. Credits appear once (top right of the window); the credits chip under the minimap hides while trading. The crosshair hides too.
- [ ] Sell list: "IN YOUR POUCH" first (one click sells one, Shift+click the stack), then "EQUIPPED IN YOUR LOADOUT". Clicking an equipped item once only turns the row amber and asks to confirm; clicking it again within 4 s sells it.
- [ ] A long list shows a scrollbar and a "more below - scroll down" strip at its bottom; the strip goes away at the end of the list.
- [ ] Try a smaller window (for example 1280x720 in the Game view): still fits.

### Crafting quick-use
- [ ] Tab, Shift+click a material in the pouch (Feather): it goes into the first empty crafting square. Shift+click it again: +1 in the same square. Shift+click Wood: it goes in the second square.
- [ ] With one material in a square the recipe list only shows recipes that use it ("RECIPES WITH FEATHER"); with both filled, only the matching one. Empty squares show every recipe.
- [ ] Shift+click a crafting square: it empties (unchanged). Shift+click a weapon, armor or heal in the pouch: still equips it.
- [ ] Craft 1 makes one. Craft Max (N) makes N one after another with the progress bar ("N more after this one"); Cancel stops the rest. Taking damage cancels.

### Spells in the inventory
- [ ] Tab: a SPELLS row under the loadout shows the 3 spell slots (sigil, spell name, the selected one in gold), with Favor, ichor and the R/F keys beside it.
- [ ] Hover a spell slot: the details column describes it. Drag a sigil from the pouch onto a spell slot: it is equipped there. Drag between spell slots: they swap. Drag one onto the pouch (or Shift+click it): it is unbound. Drag one out of the window: it drops on the ground.

### Dual wield charge glow
- [ ] Two short swords in slots 1 and 2, hold left click for a heavy attack: both blades glow as the charge builds.

### Gaps beside the city gates
- [ ] Walk along the outside of the city wall at each of the 4 gates: only the tunnel doorway is open; the stone either side of the gate block is solid, with no view through to the city.
- [ ] KLEOS > Audit World: "City wall" and "Colosseum wall" show 0 problems.

### Stowed weapons
- [ ] Two short swords in the loadout, holding the bow: they hang at both hips, angled down and back, not upright, not oversized, not through the body or each other.
- [ ] Dagger, bronze sword: same at the hip. Wood axe (when not in hand): at the back of the belt. Spear and staff: across the back. Bow: on the back.

---

## 00. World expansion and pacing [script]
Checked by script: the world audit reports 0 problems; each town was viewed from the air; a solo run started with a
12:00 clock; walking into Sitaria showed its name; a Trial 3 with 3 bots shrank the ring, burned the player outside it
and the bots walked inside the last 12 m. Nobody has walked the towns by hand yet.

- [ ] **Towns.** Start a solo run or a lobby with bots and walk (or F1 teleport) to each town. Look for: the name banner
  when you enter, every building enterable or walk-in, nothing floating, chests openable with better loot than usual.
  - Kaminos (north-east, up the Forge Road from the ring road): the big chimney is visible from far away.
  - Sitaria (south-east, up the Farm Road): granary silos, orchard, terraces.
  - Phoibeion (south-west, on the mountain): climb a Sacred Way from the ring road; the gold Sun Column marks it.
  - Triodos (north-west, on the ring road): stalls, waymarker pillar, the inn; follow the Beacon Road to the cliff.
- [ ] **Shrine spots.** Each town has an open space for its god's future challenge (forge plaza, threshing floor, Sun
  Court, herm at the crossroads). Check they feel like the heart of the town.
- [ ] **Sights.** Fallen Colossus (north), Oracle's Grove (east), South Watchtower (south), Old Aqueduct (west), Hermes'
  Beacon (north-west cliff). A small notice shows their name. Can you steer by them?
- [ ] **Hidden grottos.** About 9 rock rings with a roof and one entrance, in forests and on high ground, each with a
  chest. No name is shown. Are they hard but fair to find?
- [ ] **No empty stretches.** Run across the Outskirts between towns: there should always be cover or something to look
  at within about 30 m (walls, huts, cairns, olive copses, outcrops).
- [ ] **Roads.** The ring road round the city wall, roads out of each gate, the town roads. Walkable everywhere, including
  the steep Farm Road and the Sacred Ways.
- [ ] **Map sections.** With 1 bot (2 sections) check a town lies inside the open area; repeat a few rounds.
- [ ] **City districts** (F1 "Start a new match at Trial 2"): Agora (NE), Acropolis hill (SE, climb the gateway path),
  Theater (SW, walk the aisles up the tiers), Potters' Quarter (NW). Each shows its name.
- [ ] **Bots in the new areas.** Add bots and watch them (F1 or spectate): they sometimes head for a town or district,
  and none get stuck on terraces, theater tiers or the acropolis.
- [ ] **Trial lengths.** Trial 1 shows 12:00 and Trial 2 10:00; with bots, killing enough of them still opens the gates early.
- [ ] **Closing arena** (with bots, F1 "Start a new match at Trial 3"): the clock reads "arena shrinks in" 6:00. F1
  "Close the arena now": a warning, then a fire wall shrinks to 12 m over 4 min. Stand outside: 6 damage a second and a
  notice. Bots move inside. Solo Trial 3 (Minotaur) never shrinks.

## 0. HUD, messages and clarity pass [script]

Checked by script only: play mode driven from code with screenshots of the HUD (solo, Trial 1, then the gates-open window),
auto-equip read back from the inventory, and the camera tested in a tunnel corner. Nothing was played with keys and mouse.

### 0.1 Layout: nothing overlaps
- [ ] Play > Solo. Top centre: a panel with TRIAL I of III, FIGHT (red), the clock with "trial ends in" above it, SOLO RUN. A thin
  bar under it drains with the clock; one objective line under that.
- [ ] Top right: minimap. Under it: Credits. Pick up a bow or arrows: an Arrows row appears under Credits (not by the crosshair).
- [ ] Bottom left: health bar. Bottom centre: hotbar, stamina bar under it, the held-item hint above it, the E prompt above that.
- [ ] Settings > turn the minimap off: Credits and Arrows move up to the top right corner.
- [ ] Try different window sizes (Game view aspect 16:9, 16:10, 21:9): still no overlaps.
- [ ] Open the inventory (Tab): minimap, Credits and Arrows step aside; the banner hides; everything comes back on close.

### 0.2 Banner and messages
- [ ] Match start: "Fight!" then "Trial I: The Outskirts" one after the other in the banner (never on top of each other).
- [ ] F1 "End this step now": "The gates of the city open" (red) with a subtitle; the panel says GATES OPEN (amber), "gates close in",
  NO FIGHTING. The objective line tells you to get into a tunnel.
- [ ] Inside a tunnel during the window the objective changes to "You are in...". After sealing: THE PASSAGE (blue), "way opening..."
  then "tunnel closes in".
- [ ] Before Trials 2 and 3: a big 3, 2, 1 in the banner with "Trial II begins..." under it; the panel says GET READY.
- [ ] Last 10 seconds of any clock: it turns red and pulses.
- [ ] Favor change (F1 MAGIC, Favor 2): a short notice at the left middle, not in the centre.
- [ ] Die with bots in the match: "Eliminated" for 4 s; the top line says who you are watching.
- [ ] Solo Trial 3: boss name and bar sit under the objective line, the banner below them.
- [ ] Lobby (offline lobby): one status line at the top, no panel.

### 0.3 Controls (changed)
- [ ] **R** picks the next spell, **F** casts (hold for beams), **X** kicks. T does nothing now.
- [ ] Spell bar to the right of the hotbar: no numbers on the slots; the chosen slot has an F key cap; "R next spell" shows only with 2+
  spells; "hold F to channel" / "tap F to cast" above the right end; ichor under the slots; FAVOR in Roman numerals at the side.
- [ ] Settings > Controls: rebind Cast spell to another key: the F on the spell bar changes to the new key within a second.

### 0.4 Inventory: stacking and auto-equip
- [ ] Pick up two of the same weapon (or helmet): one pouch square with a count, not two squares.
- [ ] Empty loadout: pick up a dagger, it goes into slot 1; a second dagger goes into slot 2 (a pair: DUAL WIELD under slots 1-2);
  a third goes to the pouch. A spear with slot 2 free goes there; a second spear does not (two spears don't pair).
- [ ] A bow goes into slot 3 if empty; a heal tops up the same heal in slot 4/5, else takes an empty heal slot.
- [ ] Armor is worn if that body part is empty; a second helmet goes to the pouch.
- [ ] A sigil goes into a free spell slot; with three slots full it goes to the pouch. Unequipping a sigil (click its slot with the
  inventory open) puts it in the pouch and it stays there.
- [ ] Nothing already equipped is ever swapped out by a pickup.

### 0.5 Weapon clarity and feel
- [ ] Hover each weapon in the inventory: play style line, six stat bars, green/red differences from your equipped melee weapon,
  strengths (+) and weaknesses (-), and a dual wield line ("pairs with a Dagger or a Short Sword" / "Two-handed").
- [ ] Daggers and short swords show a gold PAIR tag on their squares (top right), also in the hotbar.
- [ ] Bow, armor and heal cards: bow damage range and headshot; armor compared with what you wear.
- [ ] Feel: dagger and short sword move a little faster, spear and staff a little slower. Parrying is easiest with the sword.
  Blocking a staff drains much more stamina. Spear hits at full reach deal more than hits at middle range (training dummies show numbers).

### 0.6 Visual leaks
- [ ] F1 "Go to the merchant": the BLACK MARKET sign is hidden when a wall is between you and it (walk back down the corridor and
  round the corner).
- [ ] Bot labels, health bars and pickup names vanish behind walls and hills.
- [ ] In tunnel nooks and corners, back into walls and turn the camera all round: the view never goes through a wall.
- [ ] In the city during Transit 1 and the countdown, and in the tunnels: no way to see into the colosseum arena.
- [ ] Anywhere (houses, ruins, trees): the camera never clips into walls.

---

## 1. Menus and game navigation (new) [script]

### 1.1 Title screen
- [ ] Press Play. A slow camera circles the island, KLEOS is on the left with Play, Practice, Settings, Profile, Credits, Quit.
- [ ] Arrow keys / Tab move the highlight, Enter selects. With a controller: stick or d-pad moves, A selects. Mouse hover and click work.
- [ ] Credits and Profile open and Back (button, Esc, or controller B) returns. Profile shows a name and career numbers (they grow as you finish matches).
- [ ] Quit stops Play mode in the editor (closes the game in a build).

### 1.2 Play menu
- [ ] Play: Solo, Host a match, Join a match, Quick match. Quick match is greyed out. Hover or select each: a one-line hint appears.
- [ ] **Solo**: a loading screen (title, tip, lore line) shows, then you spawn and the round starts at once, no lobby. No internet needed.
- [ ] **Host a match** (needs internet and the project linked to Unity Cloud): the loading screen shows "Creating the room", then the lobby opens with a join code. If it fails you stay on the Play menu with a red message.
- [ ] **Join a match**: type a code (letters and numbers only, shown in capitals), Enter or Join. A wrong code shows "Could not connect: no room found with that code."
- [ ] Two editors (Multiplayer Play Mode, or two copies): host in one, join in the other. Both reach the lobby.

### 1.3 Lobby
- [ ] Offline test: F1 on the title screen, "Start an offline lobby (no internet)".
- [ ] The player list shows you (host), bots with "Ready", and people with Ready or Not ready in green or orange.
- [ ] Host: Add bot, Remove bot, Fill to 4; Bot difficulty, Map sections (Auto, 2 to 8) and Trial timers (Normal, Short x0.5, Quick x0.25) can be changed with click or left/right.
- [ ] Start match is greyed out until every person is ready (bots are always ready). Then it starts the countdown.
- [ ] A second person: sees "Waiting for the host to start...", has a Ready up / Cancel ready button, and the host sees their state change.
- [ ] Join code row appears when hosting through Relay, with a Copy button that says "Copied!" (paste it somewhere to be sure).
- [ ] "Walk around" (or Esc) closes the lobby so you can practise in the armory. **M** opens it again. Leave asks "Leave the match?".
- [ ] After a match, the host's "Return to lobby" brings everyone back to this screen.

### 1.4 Esc menu in a match
- [ ] Esc during a match opens Resume / Settings / Leave match. The match keeps running behind it (check that mobs still move) when others are in the game.
- [ ] In a Solo or Practice game the world stops while the menu is open and resumes on Resume.
- [ ] Esc does **not** open this menu while the inventory (Tab) or the merchant screen is open: it closes those first.
- [ ] Leave match asks for confirmation (hosts with others connected get an extra warning), then shows the loading screen and the title screen.
- [ ] Settings opened from here is the same screen as from the title.
- [ ] After leaving, press Play again and start another game: it works (second game in the same editor session).

### 1.5 Death screen
- [ ] Start a lobby with 2 bots, start the match, let a bot (or F1) kill you. A card says "YOU DIED" and who killed you, and with what ("Slain by Atalanta (Short Sword)", "Slain by Spartoi", "Slain by the gods' fire").
- [ ] Spectate closes the card and follows a living player. **Left/Right arrows** (or controller bumpers, or left click) cycle between players. Esc opens the menu. Leave match works.
- [ ] A solo run does not show this card; it goes to the summary.

### 1.6 Post-match summary
- [ ] When a round ends, after about 2.5 s a summary appears: VICTORY / DEFEAT / DRAW, the winner highlight line, your placement, kills, damage, credits earned, trial reached and time, then a table of everyone (you in gold, the winner in green) with cause of death.
- [ ] Host: "Return to lobby" (solo: "Play again"). Everyone: "Main menu". Clients see "Waiting for the host...".
- [ ] A solo win (kill the Minotaur: F1 "Solo at Trial 3", then "Kill the Minotaur") shows VICTORY and "The Minotaur has fallen".
- [ ] The Profile screen's career numbers went up.

### 1.7 Loading screens
- [ ] Shown when a game starts, when you leave, and when a trial's scene loads (the tunnel transit into the City and the Colosseum). Each has a tip and a lore line, stays at least about 1.6 s and fades out. Check it does not get stuck or flash.

### 1.8 Settings (title and in match)
- [ ] **Video**: resolution, display mode (fullscreen/borderless/windowed), quality, frame cap, VSync. Only meaningful in a build; in the editor check the values stick.
- [ ] **Audio**: master, music, effects, voice sliders. Master changes loudness now (sword hits). Music, effects and voice are saved but nothing uses them yet (no music or voice exists).
- [ ] **Controls**: look sensitivity, aim (ADS) sensitivity, look angle limit (50 to 100% of the up/down range), invert Y: all take effect in the match straight away. Rebind a key: click it, press the new key. Esc cancels. A key already used shows "already used by ...". Reset tab puts everything back.
- [ ] Rebound keys work in the match (try Jump on another key) and are still set after stopping and starting Play.
- [ ] **Gameplay**: minimap, crosshair, floating health bars, damage numbers, interaction prompts can each be switched off and on.
- [ ] **Accessibility**: UI scale (menus change size), colorblind colors (open F1 > MAGIC, give and equip all gods, see the spell icons and effects change colors), subtitles (placeholder, does nothing yet).
- [ ] Settings are still there after restarting Play. They are stored in the editor's PlayerPrefs.
- [ ] Controller: every tab and every row reachable and changeable without the mouse. The row you move to scrolls into view in the Controls tab.
- [ ] Not built yet: controller buttons for the game itself (only the menus read the controller), "free look" as a mode (the setting is the up/down angle limit), voice and music sources, subtitles.

### 1.9 Practice
- [ ] Main menu > Practice loads the Sandbox (training dummies, archery range) with no internet. Esc > Leave match returns to the title screen.
- [ ] The Sandbox has no lobby screen (you can fight the dummies straight away).

---

## 2. Match statistics, lag simulation and batch matches (new) [script]

### 2.1 Stats files
- [ ] Play any match (solo is quickest: Play > Solo, let a mob or F1 kill you). A file appears in the stats folder (F1 shows the path and has "Open the stats folder"; on Windows it is under `AppData\LocalLow\<company>\<game>\MatchStats`).
- [ ] The file lists winner, length, seconds per trial, kills and damage by weapon or spell, credits earned and spent, items bought and, for each player, how they died.
- [ ] Kill a bot with a sword, a bow, a thrown dagger and a spell in one match: each shows up under its own name in `KillsBySource` and `DamageBySource`. Buy something at the merchant: it shows in `ItemsBought` and `CreditsSpent`.
- [ ] A match with more people (Host, Multiplayer Play Mode) writes the file on the host only.

### 2.2 Bot-only batches (F1 > BOT-ONLY BATCH)
- [ ] In a hosted game (offline lobby is enough) pick matches, bots, speed and timers, press "Run the batch". The game runs fast, you watch (you are not in the round, no death or summary screens pop up).
- [ ] When it finishes a text summary appears (average length, time per trial, kills and damage per weapon and spell, items bought, how they died, wins by name) and is saved as `batch_*.txt` next to the match files.
- [ ] "Stop and summarize" stops it early. Game speed returns to normal afterwards.
- [ ] Try 12x with 7 bots. Report if bots get stuck: that match is abandoned after 25 real minutes.

### 2.3 Lag simulation (F1 > LAG SIMULATION)
- [ ] With two editors (Multiplayer Play Mode), set 100 ms on the **client**: its movement and attacks on the host's screen arrive late, your own screen still feels instant (owner-authoritative movement). Try 200 ms and 10% loss: parries, dodges and spell hits should show how they feel for the person with lag and for the host.
- [ ] Setting it with no one else connected changes nothing you can feel; that is expected (the host has no network).
- [ ] The setting is kept for the next connection. Off returns to normal.
- [ ] It does nothing in release builds.

---

## 3. Core game, earlier work

### 3.1 Controls and camera (CLAUDE.md "Controls", "Camera and movement")
- [ ] WASD, Shift to run, double-tap W to sprint (uses stamina), Space jump, C crouch toggle, Left Ctrl dodge, Caps Lock auto-run (S or crouch cancels).
- [ ] Mouse turns the camera; standing still the body does not turn; moving it turns toward the run direction; attacking/blocking/aiming faces the camera.
- [ ] Left click attack, right click block or aim, E interact, G drop the item in hand, Q wood axe (press again to go back), 1 to 5 and the scroll wheel, Tab inventory, X kick, V feint, middle mouse throws a dagger.
- [ ] Teleports (tunnel swaps, respawn) carry the camera with you without a swing.

### 3.2 Body and look
- [ ] Slim human body, head, arms with fists, Greek robe, bot hat and "BOT" label, tint by seat color.
- [ ] Walk waddle, lean when starting and stopping, arm swing, guard pose in fights, crouch squashes the torso but not the head.
- [ ] Armor fits the body (all four pieces), and the 0.5 s fitting animation plays.
- [ ] Doorways, stairs and tunnels still fit the body; bots navigate them.

### 3.3 Combat
- [ ] Dagger (fast, x2 from behind, middle mouse throw lands as a pickup), Short Sword, Sword (best block), Spear (reach, charged thrust knocks down, half damage under 1.5 m), Staff (knockback).
- [ ] Light combos, heavy attack, running charge, plunge (attack in the air), low sweep (attack crouched), kick (breaks blocks), feint.
- [ ] Block, parry (staggers the attacker), guard break, dodge with invulnerability. No auto-dodge.
- [ ] Hit reactions: flinch, stagger, knockdown, and the 0.4 s immunity after a big one.
- [ ] Dual wield: dagger+dagger, short sword+dagger, short sword+short sword when both sit in slots 1 and 2. Two-handed weapons never pair.
- [ ] Weapon switching: you can change at any moment, the new weapon cannot swing until drawn.
- [ ] Bow: draw, aim (sway, crouch steadies), arrows, headshots, quiver; **close-range rule**: enemy within 1.5 m in front: no draw, clicks bash instead.
- [ ] Armor percentages add up and show on the inventory screen.

### 3.4 Inventory, crafting, loot
- [ ] Pouch (unlimited) and quick loadout (2 melee, 1 ranged, 2 heals), drag to fill, drag out of the window to drop, G to drop, right-click splits.
- [ ] A weapon of a new kind or a heal goes straight to its empty slot; everything else stays in the pouch.
- [ ] Shift+click equips or removes; the pickup "swoosh".
- [ ] Crafting: every recipe (Arrows, Healing Herb Bundle, Hunting Bow, Dagger, Short Sword, Spear, Staff, Sharpened versions). Takes 1.5 s, half speed while crafting, cancels when hit, nothing is used up if it is cancelled.
- [ ] Chests (20 credits on opening, loot from `ChestLoot`), armories (shelf items by E only, chest, helmet and chest piece), materials on the ground, Wood from trees.
- [ ] The wood axe: always in your inventory, Q swaps, trees fall (both animations), Wood drops, trees regrow, swords and arrows do not hurt trees.

### 3.5 Mobs
- [ ] Spartoi (hostile skeletons), Hoplite (shield blocks from the front, heavy hits and flanks get through), Harpy (fast, hit and run), Satyr (neutral, flees, vanishes, Magic Source stays).
- [ ] Spawning by zone and density, 4 per character, refill only after 90 s and with nobody within 50 m. Multiplayer damage halving and the 15 HP floor.
- [ ] Bots fight mobs only when attacked or blocked.

### 3.6 Bots
- [ ] Bots loot, roam, fight, retreat and heal, craft arrows and herb bundles when safe, use pairs, switch to melee when too close for the bow, equip sigils, shop in passing.
- [ ] Three difficulties noticeably differ.

### 3.7 World and trials
- [ ] The island: cliffs, edge wall, ocean, forest, farms, ruined towns, armories. The world audit (`KLEOS > Audit World`) reports no problems.
- [ ] Trial 1 (240 s, or earlier if enough players have died), entry window with the announcement, damage off, one-way tunnels, anyone left outside is smitten.
- [ ] Tunnel seamless swaps: Loop (you keep walking and come out of the same door), on-time entry into the hidden corridor and hall, exit nook and out of the inner door. Two players inside one tunnel.
- [ ] 90 s tunnel timer, countdown "Your next trial begins in 3...", Trial 2 (City, 180 s), second window and tunnels, Trial 3 (Colosseum). One player left wins at once.
- [ ] F1 TRIALS tools: start at trial 1/2/3, End this step now, skip/freeze timer, timer length, kill bots, walk me to the nearest tunnel.
- [ ] Map sections: 2, 4, 8 players give the right number of open slices; mist walls stop you, arrows and spells; spawns, loot, mobs, bots and gates respect them; "Show section boundaries".
- [ ] The colosseum shrink for slow Trial 3s is not built.

### 3.8 Credits and merchant
- [ ] Credits: kill 100, mob 15, chest 20, surviving a trial 40, Minotaur 300; shown top left with "+15" floating; reset on a new round.
- [ ] Merchant in each hidden hall (black market 1 in the city wall, 2 in the colosseum): stock differs per tunnel, prices vary a little, sell for 40%, armor must be taken off first, closes when you walk 8 m away.
- [ ] Bots buy as they pass.

### 3.9 Magic
- [ ] Equip sigils (Shift+click), dress animation, glow at the hip. R picks the next spell, F casts.
- [ ] Hephaestus flames (hold), Apollo bolt, Hermes blink, Demeter vines, Zeus thunder (stagger at full charge, arcs to a second target).
- [ ] Fire on vines burns them and hurts everyone caught. Ichor drains and refills, Favor 1 to 5 (trial starts, Blessing, Magic Source).
- [ ] Zeus is left once at the start of Trial 2 on a temple altar; the holder gets a storm cloud every 25 s.
- [ ] Sigils drop on death, merchants stock them, a blessing costs 120.

### 3.10 Solo run
- [ ] Mob counts and toughness scale per trial; Hoplites and Harpies from Trial 2.
- [ ] Minotaur: wake, Cleave (parry stuns), Slam (leave the circle), Charge (a wall stuns it), openings (+50% damage), poise, phase changes at 66% and 33%, Spartoi called in phase 3, boss bar.
- [ ] Winning pays 300. F1 SOLO RUN tools: Solo at Trial 1/2/3, spawn the Minotaur, skip phase, kill it.

### 3.11 Networking
- [ ] Host with Relay and join from another editor or another computer. Movement, combat, loot, inventory, trials, merchants and magic all behave the same on both.
- [ ] A client leaving mid-match, the host leaving (clients should land on the title screen with "You were disconnected.").
- [ ] More than two players. [not checked]

### Bean tweak, map zoom, orchard clue (look and feel)
- Bean: rounder head, wider shoulders, shorter body, longer legs; full helm covers the face. Does it still read well, and does the shorter capsule (1.66 m) feel right for aiming and doors?
- Map (M): opens zoomed to the game's area; scroll zooms toward the pointer; drag pans. Labels readable at every zoom?
- Orchard: can you spot a dying tree by its falling leaves, and does the map show them while you carry water?

### Sprint on W, orchard rocks, tunnel hitch
- Double-tap W: you sprint and keep going (like auto-run) until you press S, crouch or run out of stamina; Shift is still the free run. Does it feel right? Does it fight with the Caps Lock auto-run?
- Orchard: the three dying trees stand on rocks at the grove edge. Are they findable, reachable with one or two jumps, hard but fair? Can you water them?
- Window 1: walking into a tunnel no longer freezes; a short hitch may show when the gates open (the City loads then), and another when the Trial 2 countdown starts (the Outskirts unload).
- Quest beacons: columns of light over challenge props and the obol coin; check they are noticeable but not noisy. Music level 0.25: check it feels right.
- Poseidon: wave puddle slows mobs and carries lightning; check it looks like water. HUD: health bar under the hotbar is readable, top-left/top-right swap feels right, axe icon is not zoomed. Stalls, stoas and temples touch the ground.
