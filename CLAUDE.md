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

## TestMap, mobs and spawning (built)
- `Scenes/TestMap` is the main scene (first in Build Settings; open it to play). 200 x 200 m, walled. Three gray-box zones side by side: **Forest** (west, 150+ choppable trees), **Ruins** (middle, broken walls and columns), **Fields** (east, rocks and fences). `Sandbox` is kept for the training dummies and still uses the old fixed `MobSpawner`.
- **Armories** (`Scripts/World/Armory`, prefab `Armory`): one ruined stone armory in each corner. Every player or bot starts inside one (`Armory.TryGetSpawn`; seats go round the four armories, 4 spawn points each; maps without armories fall back to the circle). Each holds an `ArmoryChest` (`LootChest` with `_kits`: one dagger, short sword or valid dual pair at random, plus 1 Healing Herb Bundle), a bow and a quiver of 15 arrows on wall shelves (E only, no walk-over pickup: `ItemPickup.Place(..., interactOnly)`), and a helmet and chest piece on the floor. The host restocks them each round (`Armory.RestockAll`, called from `MatchManager.ClearArena`).
- **Mob roles and shapes.** Players are slim human proxy characters (see Character body below), tinted by seat color. Bots add a cone hat and floating "BOT" label (`Player/BotMarker`). **Spartoi** (hostile, thin white boxy skeleton, prefab `Spartoi`, the old satyr melee AI) are the only hostile mob. **Satyrs** (`AI/SatyrBrain`, small green cylinder with horns) are neutral and rare: `AI/SatyrSpawner` makes exactly `_count` (default 1) per match at a random spot in Forest or Fields (not near armories), beside a **Magic Source** (`World/MagicSource`, glowing green stone, does nothing yet). A satyr flees at speed when anyone is within 40 m or looking at it (70 m, 14 degrees, line of sight), vanishes once out of sight, never attacks, can't be hurt, and does not return that match. The Magic Source stays.
- **Spawning** (`AI/MobSpawnManager`, `AI/SpawnZone`): each zone lists allowed mobs and a density (share of the mobs). Hostile total = `_mobsPerPlayer` (3) x characters in the match (min `_minTotal`). A slot refills only 90 s after its mob died AND with nobody (alive player or bot) within 50 m of its spawn point. All tunable on the `World Spawning` object. Satyrs are never respawned.
- **Multiplayer lethality** (`AI/MobLethality`, on the Match object): with 2 or more characters (people or bots), mob damage x0.5 and a mob hit can't take anyone below 15 HP. One human alone (no bots) takes full damage. Applied in `MobMelee.Swing`.
- **Bots and mobs:** bots always prefer the nearest player or bot. They fight a mob only if it is chasing or attacking them or standing in the way of where they are walking (`BotBrain.FindMobThreat`), then go back to hunting. Bots hunt after 10 s (`_huntAfter`) and roam 85 m.
- Dev panel: "Spawn Spartoi" and "Spawn satyr + Magic Source".

## Trials: Outskirts, City, Colosseum (built)
- A match is three trials (`Scripts/Trials/TrialManager`, on the `Match` object, host-run; phases `TrialPhase`: Trial1, Window1, Transit1, Trial2, Window2, Transit2, Trial3). Durations are tunable on the Trial Manager: Trial 1 240 s, Trial 2 180 s, entry window 60 s, far exits open no sooner than 15 s after sealing, 120 s tunnel limit, solo colosseum win 120 s.
- **Scenes:** `TestMap` (core: managers, Ground, boundary, the city wall and its 4 tunnels, never unloads), `Outskirts` (zones, armories, trees, props, its navmesh; loaded when the host starts and at every round start), `City` (streets, buildings, chests, mobs, the colosseum and its 4 tunnels, its navmesh; loaded when Trial 1's window closes). Both load additively through `NetworkSceneManager`, so everyone has the same scenes. All three are in Build Settings. Anything new that belongs only to one trial goes in that scene. `SpawnZone` has a stage (`TrialStage`) and a toughness; a zone outside its stage spawns nothing.
- **Layout (the island):** one round island about 1.25 km across (`Scripts/Editor/IslandBuilder`, `IslandContentBuilder` and `CityBuilder` generate it; rerun them to change it, in this order: `TrialWorldBuilder.BuildTunnelPrefab`, `IslandBuilder.BuildIsland`, `IslandContentBuilder.BuildOutskirts`, `BuildCity`, `BakeNavigation`). From the middle out: the **colosseum** (150 m arena, a 50 m thick, 50 m tall tiered wall with an arcaded outer face), a 250 m ring of the **city** (abandoned ancient Greek town on gently rolling ground), the **city wall** (24 m thick, 34 m tall, outer face at r=400, hides the city from outside), then the **Outskirts** about 230 m wide: terrain (`Island Terrain` in `TestMap`) with hills, hollows and a small mountain, forests (1100 trees), lone trees, 18 farms (drystone-walled crop fields, brown mudbrick barn with a thatch roof), ruined towns (limestone walls, marble columns), ruined armories and boulders, all placed at random on gentle ground. The edge is **cliffs 16 to 146 m tall** that drop to a beach and the sea (an `Ocean` plane); an invisible wall (`Island Edge`, radius 603 m) stops anyone reaching the drop. `WorldLayout` (object `World`) knows the spawn ring, `WorldLayout.GroundHeight` and the playable radius. The ground is levelled along the four main axes where the gatehouses are.
- **Structures follow the ground:** `IslandContentBuilder.Grounded` makes blocks that reach down to the lowest ground under their footprint, so nothing floats or sinks on a slope; armories stand on a stone platform, farm walls and crop rows are built in short pieces that follow the slope, boulders are half sunk, every house has a foundation. Style is ancient Greek: limestone, marble, terracotta, thatch, mudbrick.
- **Items by place:** armories are ruined, scattered stops with a chest and a half-empty stock (`Armory._stockChance` 0.4 per shelf item). Materials lie in small patches around their own places (`MaterialSpawner` spots point at patch `SpawnZone`s): farms give String, Feather, Herb; ruined towns and armories give Metal Scrap; forest and plains patches give Herb and Feather; Wood comes from trees. About 75 piles in the Outskirts, 12 in the City.
- **Zones:** `SpawnZone` can be a ring (`_radius`, `_innerRadius`) as well as a rectangle, and samples the terrain height. `Land` (Outskirts, mobs and the satyr), `City Streets`, `Colosseum Arena` hold the mobs. Mobs per player is 4.
- **City scene** (`CityBuilder`): the colosseum in the middle (sand arena, 7 seating tiers, outer wall with arches, piers and cornices, broken columns in the sand for cover, 4 tunnels); a plaza ring with victory columns and hasty barricades; a civic quarter with 4 temples (walk-in cella) and 4 stoas with market squares; 8 avenues (the 4 main ones lined with columns, some fallen); ring streets with about 420 houses in 7 rows. Houses are hollow and enterable (door, windows, 1 to 3 floors joined by ramp stairs, a roof, tables, beds and amphorae left lying about); some are ruins, some olive gardens; carts, crates and cold campfires lie about; 44 chests. Mobs are in `City Streets` (135 to 372 m) and `Colosseum Arena`.
- **Tunnels are long** (`Trials/Tunnel`, prefab `Tunnel`, built by `TrialWorldBuilder.BuildTunnelPrefab`; about 120 m from mouth to far exit, a 20 to 30 s walk): each is a big solid stone gatehouse block (88 m wide, 100 m deep, 30 m tall) with the passages cut in: a 56 m straight corridor, the corner, a 34 m wide hall (the merchant stall spot) and a 32 m passage to the far exit. All closed stone with no windows, so the city can never be seen from inside during phase one. The city gatehouses start at the wall's inner face (r=376) and stick out into the outskirts (mouths at r=476); the colosseum gatehouses start at the arena edge and stick out through the colosseum wall into the city (mouths at r=168). The far exit is 32 m to the side of the mouth's axis. Details:
- **Tunnels** (same): straight in, one turn left or right (random per tunnel each match, synced) into a wide hall along the inside face (the future merchant stall spot) with the far exit. Modes: Loop (a plug blocks the corner; reaching the corner puts a person, bot or mob back in the corridor, 7.5 m from the mouth, facing out, so they walk out the way they came, with a 0.2 s black dip for the local person, `ScreenFade`), Open (entrance open), Locked (entrance walled up), Through (far exit open). Each computer moves the characters it owns; the host moves mobs.
- **Flow** (`TrialManager`, host-run, all numbers tunable on the Trial Manager): Trial 1 (tunnels loop) ends when the clock runs out **or** the living players drop to `_trial1RemainingShare` (0.6) of the starting players (8: 5; at least 2; shown as "ends at N left"). Trial 2 ends the same way at `_trial2PlayersLeft` (3). The early end only fires if someone has actually died during that trial, and never in a solo match (one person, no bots: timers only). Then **Window** (`_windowSeconds` 60): an on-theme announcement ("Enough blood has been spilled / The gates of the city open. Enter a tunnel!"), **damage off for everyone and mobs stop attacking** (`Health.DamageEnabled`, set by the trial manager; `Health.Kill()` ignores it, so the divine fire still works), tunnels open and **one-way** (`KeepInside`: whoever went in is put back inside if they step out of the entrance). Bots head to a tunnel. The window closes when every living contestant is inside or time is up; anyone outside is smitten. Then **Transit** (entrances walled up, loose items and mobs cleared, the new area loads and the old one unloads, then the far exits open, `_minTunnelSeconds` 0 after loading): a **90 s** tunnel timer (`_tunnelLimitSeconds`) starts when the far exits open; walk through, keep moving, or stay (merchant stall not built yet; no merchant doors). When the timer ends anyone still in a tunnel is moved out of the far exit. When nobody is left inside: **Countdown2/Countdown3** (`_startCountdownSeconds` 3, still damage off), a big centre-screen "Your next trial begins in 3... 2... 1..." (`TrialHud`), then damage and mobs come back and Trial 2 or 3 starts. Trial 3 is last standing (solo: survive `_soloWinSeconds`). One player alive wins at once. `TrialPhase` has Inactive, Trial1, Window1, Transit1, Trial2, Window2, Transit2, Trial3, Countdown2, Countdown3.
- **On-screen help** (`TrialHud`, `TrialManager.Instruction`): title with clock and "Alive: N" at the top, a one-line instruction under it that changes with the phase and with whether you are inside a tunnel or have fallen, big announcements for 4 s at each phase, the big countdown in the middle.
- **Outskirts unload** now happens as soon as the entrances are sealed (right after the City loads), not after the tunnels.
- **Bots** (`BotBrain` goal Tunnel): during windows and transits they walk to the nearest mouth, then follow the tunnel's way points in straight lines and wait in the hall until the far exit opens. They never route through tunnel floors (tunnels are not on the navmesh). Roaming uses `TrialManager.PickRoamPoint` (Outskirts excluding the city, City, Colosseum).
- **HUD** (`Trials/TrialHud`, builds its own canvas): trial name and clock at the top, big announcement for each phase.
- The merchant stall is not built yet (the hall is empty). The colosseum shrink for slow Trial 3s is not built.


## Placement rules and world audit (built)

- **One set of rules** (`Scripts/Editor/PlacementRules`): the playable ring ends at r=586 (the invisible edge wall is at 603), Outskirts structures keep out of the city wall (r>=412), build ground between -35 and 40 m and no steeper than the structure allows, a footprint may rise at most a few meters, nothing floats more than 0.6 m, city houses stay between r=140 and 372. The builders place by these rules (`IslandContentBuilder.TrySpot`, `Usable`, `CityBuilder.BuildHouses`).

- **Building pads:** `IslandContentBuilder.LevelPad` flattens the terrain under every armory, house and ruin (flat under the footprint, easing back over 6 to 10 m) so a floor sits flush with the ground and the door is a plain step. Without it a house on a slope had a plinth taller than anyone can step up, which sealed its inside off. Pads change the terrain asset, so always run the build in order from `BuildIsland` (it resets the terrain).

- **Runtime guards:** `WorldLayout.IsPlayable` (`_playableRadius` 586) and `SpawnZone.TryRandomPoint` refuse any spawn or loot point past the playable ring. The NavMesh is baked with `minRegionArea` 200, so small walled-off or isolated patches (table tops, ledges, sealed rooms) have no NavMesh and nothing spawns there.

- **World audit** (`Scripts/Editor/WorldAudit`, menu KLEOS > Audit World, report in `Logs/WorldAudit.txt`): checks every farm, ruined town, armory, boulder, tree, house, chest, loot patch, mob zone and the whole player start ring for being inside the playable ring, on suitable ground, not floating or buried, not inside furniture, on the NavMesh, and joined to where players arrive (the NavMesh is cut into connected pieces; Unity's own path query reports "partial" for long routes, so it is not used). `BakeNavigation` runs it automatically: anything removable that breaks a rule (houses, city chests, props, farms, towns, boulders) is deleted and the NavMesh is baked again, then it audits again and logs the result. Run the order `TrialWorldBuilder.BuildTunnelPrefab`, `IslandBuilder.BuildIsland`, `IslandContentBuilder.BuildOutskirts`, `BuildCity`, `BakeNavigation`.

- **Bugs this found and fixed:** farms and ruined towns were built at twice their intended offset (their pieces used world positions as local ones, so many stood outside the island, in the sea or inside the city); platforms and foundations sampled the ground over twice their real footprint (`Grounded`, armories, houses), so they hovered; ruins could be sealed rooms; chests could stand inside beds and tables.


## Match rules (built)
- `Scripts/Match/MatchManager` (on the `Match` object in Sandbox, host-run): Lobby, Countdown, Playing, Finished. No respawns during a round; last standing wins; a trade is a draw. The arena resets each round.
- The lobby panel (`Scripts/UI/MatchHud`, M key) lets the host set bot difficulty, add or remove bots, start, play again or return to the lobby. In the lobby the dead respawn, for practice.
- Eliminated players spectate (`Scripts/CameraRig/SpectatorCamera`).

## Bot players (built)
- Run on TestMap: open `Scenes/TestMap`, Play, Host, press M, Fill/add 3 bots, Start round.
- `Scripts/Bots`: a bot is the real Player prefab, spawned by the host (`BotSpawner`) and owned by it. Bots count as players for winning. Later they fill empty lobby seats.
- `BotBrain` decides (loot, roam, fight, retreat and heal, deal with satyrs); `BotBody`, `BotMelee` and `BotArcher` act. Difficulty numbers (`BotSkill`: reaction, aim error, parry chance and more) are on the Player prefab's Bot Brain.
- Bots only press the buttons in `PlayerControls`, the same ones a person's keys feed. Any new ability must read its input from `PlayerControls`, and bots should be taught to use it.
- A bot is owned by the host, so `IsOwner` is not "the person at this screen". Use `PlayerIdentity.IsLocalHuman` for camera, UI, cursor and keyboard code.

## Trial testing tools (built, F1 panel, host only, "TRIALS" section)
- Shows the phase, clock, "Alive N of M", the early-end number and whether damage is ON/OFF.
- **Start a new match at Trial 1 / 2 / 3** (`TrialManager.DevStartAt`): from a running match it returns to the lobby first. Trials 2 and 3 load the City, unload the Outskirts and spread everyone alive over the City or the colosseum.
- **End this step now** (`DevForceEnd`: trial -> window -> sealed tunnels -> through -> countdown -> next trial), **Skip the timer**, **Freeze the trial timer**, **timer length 1x / 0.5x / 0.25x / 0.1x** (`DurationScale`, applies to timers that start after the change; bots need about 20 to 30 s to reach a tunnel, so 0.5x is the practical minimum for the windows with bots).
- Bots: **Add 3 bots, Kill 1 bot, Kill bots until N+1 are left** (one before the trigger), **Kill all bots**.
- Tunnels: **Walk me to the nearest tunnel mouth** and **Put me inside the nearest tunnel** (for the group in play).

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

## Controls
- WASD move, **hold Shift to run (free, no stamina), double-tap Shift and hold to sprint (faster, uses stamina)**, Space jump, **C crouch (a toggle: press to crouch, press again to stand)**, **Left Ctrl dodge**, **Caps Lock auto-run (keeps running forward with W released; S or crouch cancels it)**. Walk 4, run 6.5, sprint 9 m/s.
- Left click attack/draw/use, right click block/aim, E interact and pick up, **G drop the item in hand**, **Q wood axe (press again to go back)**.
- 1-5 loadout slots and scroll wheel; **Tab toggles the inventory (press to open, again to close; Escape also closes)**. I is unbound but stays reserved.
- Reserved, not built yet: **T cycles and R casts the spell hotbar** (3 slots). Keep T and R free.
- Q, G, T, R and I must not be given to anything else.

## Inventory (built)
- Everything picked up (walk over it, or E) goes into the **pouch**: unlimited, holds duplicate weapons, never auto-fills the loadout, except that a weapon of a kind you don't carry yet, or a heal you don't have equipped yet, goes straight into its empty slot. Weapons are one pouch entry each; other items stack.
- The **quick loadout** is filled only by the player dragging from the pouch: slots 1-2 melee weapons, slot 3 one long-range weapon, slots 4-5 heals. `ItemDefinition.FitsLoadoutSlot` and `LoadoutSlots` decide what fits where. Drag a loadout item onto the pouch to put it away, out of the window to drop it. Right-click splits a stack.
- The pickup "swoosh" effect is `PouchSwoosh`.
- Bots can't drag, so `BotBrain.EquipFromPouch` fills their empty slots.
- All inventory changes are host-run (`PlayerInventory` RPCs check the item is still where the owner thought).
- **Inventory screen** (`UI/InventoryPanel`) is built in code at startup (no scene wiring); it is drawn at 72% size, see-through, with no backdrop, on the right so you can walk and craft. Crafting squares: drag a pouch item anywhere over the crafting squares (a new item brings the amount its first recipe needs, an item already there adds one), click a square for +1, right-click for -1, drag a square out (anywhere) or Shift+click to empty it, drag between the two squares to swap. Layout: armor squares (helmet, chest, legs, boots) and total armor % on the left, loadout row and scrolling pouch grid in the middle, details on the right. **Shift+click** a pouch item equips it (armor is worn; weapons and heals go in the best fitting loadout square, `FindLoadoutTarget`); Shift+click an equipped item takes it off. Squares are made by `InventorySlotView.Create`.
- Dropping on G is allowed (the earlier "no drop key" rule was replaced); dragging out of the window still works too.

## Wood axe and trees (built)
- Every player and bot starts with only the wood axe. It is `PlayerInventory.AxeItem`, never takes a slot, and cannot be dropped or lost. Q switches to it and back to the slot you had in hand (`PlayerHotbar.ToggleAxe`; the axe is the virtual slot number `AxeSlot`, one past the loadout).
- Weaker and slower than the sword (`Data/WoodAxeWeapon.asset`). It has two separate placeholder animations: an ordinary attack combo, and a **chop** (overhead) used automatically when a tree is in front.
- Any swing of the axe, ordinary or chop, fells trees (`HitInfo.TreeDamage`). Swords and arrows hit a tree and stop at it but do no damage (`Scripts/World/ChoppableTree`, `IChoppable`). Both axe animations are side swings. A felled tree drops Wood piles and regrows after `_respawnSeconds`, or at the start of a round.

## Camera and movement
- **Fortnite-style camera and body** (`Player/PlayerLook`, `PlayerController`): the mouse turns the camera only (its own yaw, `PlayerLook.CameraYaw`; `CameraTarget` local yaw holds the offset from the body). Movement keys are relative to the camera. Standing still, the body does not turn. Moving, the body turns toward the run direction (`_moveTurnSpeed`, 720 deg/s; S turns it to face the camera). While attacking, blocking, drawing or aiming the bow, the body turns fast to face the camera (`_combatTurnSpeed`; snaps on the frame attack or block is pressed) and you strafe. Dodges and lunges use `PlayerController.BodyMoveInput` (keys in the body frame). Body yaw is the transform rotation, so other players see it through the NetworkTransform. Bots keep camera yaw equal to body yaw (`SetAim`). If something else turns the body (teleport, respawn) the camera is carried with it.
- Fortnite-style over-the-shoulder third person (Cinemachine).
- Walk, sprint, crouch, jump, with stamina.
- Characters will later wobble and lean with momentum via animation, not ragdoll physics.

## Combat (later)
- Dodging is manual only (Left Ctrl). There is no auto-dodge, for players or bots.
- **Close-range bow** (`PlayerBow.IsEnemyTooClose`, tunable `_closeRange`, default 1.5 m): a living enemy (player, bot or mob) that close **and in front of you** (within `_closeAimAngle`, 55 degrees either side of where you face) means the bow can't be drawn (any draw is cancelled, host refuses it) and left click does blunt bow strikes instead (`BowBashWeapon.asset`, low damage, short reach, causes a Flinch). Bots follow the same rule: they can't draw, so they switch to their melee weapon.
- **Hit reactions** (`HitReaction`): None, Flinch (tiny interrupt, ~0.18 s), Stagger (~0.7 s), Knockdown (fall, ~1.6 s). Each `AttackDefinition` stores its `_reaction` (light attacks and the bow bash flinch, heavy attacks and running charges stagger; kicks should stagger and a fully charged spear thrust should knock down when those exist). A block lowers it one level (`Reduced()`); a parry staggers the attacker; a broken guard staggers the blocker. The host applies it in `PlayerCombat.React`, using the `Staggered` action; a small reaction never replaces a bigger one, and a stagger or knockdown gives 0.4 s of immunity to new reactions afterwards. The body motion is placeholder procedural code in `PlayerVisuals.UpdateReaction`, driven only by reaction level and progress, so real animations can replace it later.
- Sword swing and block arcs are wide (swing ~235 degrees, block 200 degrees) but reach is unchanged.
- Bow as main ranged weapon with movement-based sway and near-perfect focused aim when crouched or aiming.
- Deep melee (daggers, swords) where movement changes the attack: lunge, slash, charge, plunge, sweep, plus parry, dodge, kick, feint.

## Magic (later)
Three spell slots (attack, heal, tactical) learned at god shrines each match.

## Crafting (built)
- Two slots in, one result out, inside the inventory screen (Tab): a crafting column between the pouch and the details. No workbenches. Each slot holds one item type with a quantity. A recipe list is always visible: makeable recipes are bright, the rest dim with "Missing: ..." in red. Clicking a recipe fills the slots if the materials are in the pouch; you can also drag pouch items into the slots (one at a time, or a split amount), right-click takes one out, Shift+click empties a slot. Then press Craft (the button becomes Cancel while it runs).
- Recipes are `Crafting/Recipe` assets in `Data/Recipes`, listed in `RecipeBook` (add a recipe: make an asset, add it to the book). Materials come from the pouch only.
- Recipes: Wood+Feather = Arrows x5; Herb x2+String = Healing Herb Bundle; Wood x3+String x2 = Hunting Bow; Metal Scrap x2+Wood = Dagger; Metal Scrap x3+Wood = Short Sword; Wood x4+Metal Scrap = Spear; Wood x4 = Staff; Metal Scrap x2 + any blade weapon = its Sharpened version.
- **Sharpened weapons** are separate items ("Sharpened Dagger", Short Sword, Bronze Sword, Spear): `ItemDefinition._sharpenedVersion` on the plain item points to them, and `_damageMultiplier` (1.1) on the sharpened one is applied in `PlayerCombat.CreateHit`. They can't be sharpened again, share the plain weapon's type (so dual wield pairs still work) and its moveset. Rarity variations will come later in the same way.
- `Crafting/PlayerCrafting` (host-run): a craft takes 1.5 s (`_craftTime`). During it the player walks at 50% speed (`PlayerCrafting._moveMultiplier`, no sprint) but can't attack, block, dodge, draw the bow, switch weapons or use a heal (`IActionLock`, `PlayerCombat.IsActionLocked`). Taking damage, a stagger or death cancels it and nothing is used up. Materials are taken, and the result given, only when it finishes. The character does the bow-over animation (`FightStance.PlayDress`).
- **Sharpening** picks the weapon in hand first, then another in the loadout, then the pouch (`PlayerInventory.FindSharpenable`); the sharpened weapon takes the old one's place (`TrySwapWeapon`). Blade weapons count for crafting wherever they are carried (`CountForCrafting`); all other materials come from the pouch.
- **Bots craft** (`BotBrain` goal Craft): recipes marked `_botsCraft` (Arrows, Healing Herb Bundle) when the materials are in the pouch and no living enemy player, bot or mob is within 30 m (`_craftSafeDistance`). They stand still, and leaving the goal cancels the craft. Bots call `PlayerCrafting.RequestCraft` (the same call the inventory screen makes) instead of pressing a button. Bots do not sharpen.
- **Material sources on TestMap:** Wood from the 165 trees (and some ground piles); Feather, Herb, String and Metal Scrap as ground piles scattered by `World/MaterialSpawner` (object `Material Pickups`, per-zone pile counts in the Inspector, restocked every round from `MatchManager.ClearArena`); Spartoi and chests also drop all five.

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


## Character body (built)
- **Proxy character, gray box, easy to replace:** a slim, human-proportioned body with a slightly oversized head (charming, not a pill). Total 1.8 m standing (1.25 m crouched), collider radius 0.38 m. From the ground up: legs 0.82 m (`FightStance`, 0.2 m thick, feet 0.2 x 0.32 m), a human torso 0.82 to 1.4 m (`Combat/TorsoMesh`, a generated mesh that replaces the old capsule: narrow waist, hips, broad chest 0.46 m wide and about 0.29 m deep, sloping shoulders, short neck; `PlayerController.ApplyHeight` sizes it, X/Z scale = chest width, Y = half the torso height; tinted by seat color through the same `Body` renderer as before), a round head 0.42 m wide with eyes, nose, ears and a hair tuft (`Combat/CharacterRig`, built under the body pivot by `FightStance`; never squashed, so it stays round when crouching) and two arms 0.13 m thick with fists (shoulders at the edge of the chest, 0.62 m hanging, reach up to 1.1 m). Greek robe: cream skirt with a blue hem (hip to mid-thigh), a chest sash, belt with gold buckle, pouch and a narrow crimson cloak (`PlayerAttire`).
- **Torso shape numbers** are the control points at the top of `TorsoMesh.cs` (height, width, depth per point). Tunables on `PlayerController`: `_legLength` 0.82, `_headSize` 0.42, `_neckHeight` 1.4 (top of the torso, the neck pokes into the head), `_torsoWidth` 0.46. `PlayerController.NeckHeight` and `TorsoWidth` are what the arms and clothes use.
- **Procedural motion** (`CharacterRig`, looks only): walk waddle (torso rocks over the stepping foot and bobs), a springy lean with momentum that wobbles when starting, stopping and turning, arms that swing with the walk, rise in a guard when in a fight, and reach for wherever each weapon's hand is (so swings, blocks, the bow and the drawn string drag the arms along). Arm length is a look only: weapon reach is the weapon's `_bladeLength`, and hits never read the arms.
- **Frames:** weapon poses, holsters and bow grips are still drawn for a 2 m body; `PlayerController.HeightFraction` (height / `ReferenceHeight` 2 m) scales their height, so they follow the shorter body. `StandingFraction` (height / standing height) squashes the torso, tunic and legs when crouching. Hit checks use the same scaled poses. Holster poses were pulled in from x 0.6 to about 0.34 (axe 0.26, bow on the back at z -0.32) so stowed weapons hang at the slim hips, not in the air.
- **Hit zones:** hits use the collider capsule (`PlayerHitTarget.Radius/Height`, radius 0.38). The arrow headshot zone is the real head, not a share of the body: `PlayerHitTarget._headZoneBelowCenter` (0.6 of the head radius below the head's middle, about 0.34 m: 1.46 to 1.8 m standing). `HitTarget.GetHeadZoneBottom` lets other targets keep the old share-of-height rule (mobs).
- **Armor** is authored for the old tall body; `PlayerAttire.BuildArmor` resizes each kind onto this one (helmet scaled, flattened and raised onto the head, chest piece squeezed onto the chest, leg pieces and boots stretched onto the legs). New armor can be drawn in the old 2 m frame and will fit.
- **Labels:** floating health bar (`FloatingHealthBar`) and bot hat and "BOT" label follow the top of the head, including when crouched. The bot label's `_label` used to be lost when its canvas was added (so it never faced the camera); fixed.
- **Fit:** the smaller collider (0.38 m) and lower height mean doorways, tunnels (corridors are wider than 2 m and taller than 3 m), stairs and the NavMesh (agent radius 0.5, height 2) all still fit. The hit flash only tints the torso.
- **Testing the body without a match:** in play mode a script can start the host, drop a flat floor under the spawn ring and wear armor with `PlayerInventory.WearArmor`; `PlayerControls.<button>.Unbind()` then `.Hold(true)` drives crouch like a bot would. Editor game-view screenshots lag a few frames, so render a camera to a texture for reliable shots.

## Git LFS (set up)
- `.gitattributes` sends scenes (`*.unity`), terrain and NavMesh data (`*Terrain*.asset`, `*NavMesh*.asset`, `LightingData.asset`), textures, models, audio, video, fonts and archives to Git LFS. Add a pattern there when a new big file type appears.
- Everyone who clones needs Git LFS installed (`git lfs install` once). Scripts, prefabs and small `.asset` files stay normal text so they diff and merge.
- History was not rewritten (the repo was only about 34 MB); big files became LFS pointers from the commit that added `.gitattributes`. `Assets/Screenshots/` is git-ignored.

## Weapons, dual wield and armor (built)
- Every weapon is a `MeleeWeapon` ScriptableObject (`Data/Weapons`): swing speed, arc width, reach (`_bladeLength`), block strength/angle, backstab, close-range rule, switch time, holster pose, gray-box shape, and the attack list (light combo, heavy, running charge, chop, plunge, low sweep, kick, throw). Each attack has damage, stamina, knockback, hit reaction, timing, poses, and optional `_clip`/`_animationState` so real animations can replace placeholders without code changes.
- **Reach bonus:** every weapon (and kick) reaches `MeleeWeapon.SlimBodyReachBonus` (0.12 m) further than its `_bladeLength` and models are drawn `VisualScale` larger (about the grip), to give back what the slimmer collider (radius 0.38, was 0.5) took. Change the constant if the body changes again. Mob reach was not compensated.
- Weapons: Dagger (fastest, shortest, x2 from behind, middle mouse throws it; it lands as a pickup), Short Sword (fast, balanced), Sword (best one-hand block), Spear (two hands, longest reach, half damage under 1.5 m, charged thrust knocks down), Staff (two hands, big knockback).
- Movement attacks are automatic: attacking in the air = plunge, attacking while crouched = low sweep. Extra keys: **F kick, V feint, middle mouse dagger throw**. Q, G, T, R and I stay reserved.
- Dual wield: `Data/Weapons/WeaponPairTable` lists the allowed pairs (dagger+dagger, short sword+dagger, short sword+short sword). If loadout slots 1 and 2 hold a valid pair, selecting either wields both with that pair's moveset. Two-handed weapons never pair. Bots pick pairs too (`BotBrain.FindMeleeSlot`).
- Equip/stow: `WeaponSwitcher` plays stow then draw using each weapon's `_switchTime` (0.4-0.6 s). It is time-based, so taking a hit does not interrupt it. While switching, attacks are blocked (dodge is allowed).
- `WeaponBelt` shows stowed weapons on the body for everyone (`PlayerHotbar` shares a `WeaponLoadoutView`); `PlayerAttire` builds the tunic, belt, pouch and cloak. Models are built from `WeaponShapePart` data by `WeaponModelBuilder`.
- Armor (`ItemType.Armor`, `ArmorSlot` Helmet/Chest/Legs/Boots): Leather Helmet -10%, Chestplate -20%, Leggings -10%, Boots -5% damage taken (additive, capped 90%, host-applied in `PlayerHitTarget`). Shift+click or drag from the pouch onto its square; drag/Shift+click back to remove. Worn armor is shown on the body (`PlayerAttire`); legs and boots are built on each leg and swing with it. Putting a piece on plays a 0.5 s fitting animation (slides in, character bows, `FightStance.PlayDress`). Armories hold all four pieces.
- **Weapon switching:** you may choose a weapon at any moment, even mid-switch (the stow/draw animation restarts from what is shown), but the new weapon can't swing or block until the draw animation ends (`WeaponSwitcher.BlocksUse`). Animation lengths are unchanged.
- **Aim sensitivity:** while aiming the bow, mouse look is 0.5x normal (`PlayerBow._aimSensitivity`).
- **Body, legs and fight stance** (`Combat/FightStance`): the torso is a wide barrel (`PlayerController`), the legs are short and thick (`_legLength` 0.45 m); gray-box legs and feet stand under it. In a fight (swinging or blocking, or an enemy player/bot/mob within 10 m, held 2.5 s after) the left foot steps forward, right foot back, and the torso turns 38 degrees sideways. Only the body moves; weapon poses and swing paths are untouched, because the host checks hits along them. Same for bots.
- Bots do not use plunge or low sweep yet.
