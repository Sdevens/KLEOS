# KLEOS testing checklist

How to read this file

- It lists everything that has been built and **needs a human to try it by hand**. No earlier list existed, so this one was
  put together from `CLAUDE.md` and the git history. Nothing in git says what you already tried yourself, so every feature is
  listed. Tick off what you have checked; the file is kept up to date whenever something new is finished.
- **[script]** after a heading means it was only checked by script (play mode driven from code, files read back, screenshots
  of rendered UI) and never by a person using keys and mouse. Treat those as the highest priority.
- **[not checked]** means it could not be checked at all without a second person, a gamepad, a real internet connection, or a
  real build.
- Last updated: 2026-12-09 (menus, stats, lag simulation).

Every test starts from the editor: open `Scenes/TestMap`, press Play. You land on the title screen.
**F1 opens the developer panel**, also on the title screen. Its "Start an offline lobby (no internet)" button is the quickest way
to test lobby features alone.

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
- [ ] WASD, Shift to run, double-tap Shift to sprint (uses stamina), Space jump, C crouch toggle, Left Ctrl dodge, Caps Lock auto-run (S or crouch cancels).
- [ ] Mouse turns the camera; standing still the body does not turn; moving it turns toward the run direction; attacking/blocking/aiming faces the camera.
- [ ] Left click attack, right click block or aim, E interact, G drop the item in hand, Q wood axe (press again to go back), 1 to 5 and the scroll wheel, Tab inventory, F kick, V feint, middle mouse throws a dagger.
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
- [ ] Equip sigils (Shift+click), dress animation, glow at the hip. T cycles, R casts.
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
