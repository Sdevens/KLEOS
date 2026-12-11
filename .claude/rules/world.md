---
paths:
  - "Assets/_Project/Scripts/World/**"
  - "Assets/_Project/Scripts/AI/**"
  - "Assets/_Project/Scripts/Editor/*Builder*.cs"
  - "Assets/_Project/Scripts/Editor/WorldAudit.cs"
  - "Assets/_Project/Scripts/Editor/PlacementRules.cs"
  - "Assets/_Project/Scripts/Editor/IslandPlan.cs"
  - "Assets/_Project/Scripts/Editor/CityDistricts.cs"
  - "Assets/_Project/Scenes/**"
---
# World: island, placement, towns, spawning, sky

(Moved from CLAUDE.md; loaded automatically when matching files are touched.)

## TestMap, mobs and spawning (built)
- `Scenes/TestMap` is the main scene (first in Build Settings; open it to play). 200 x 200 m, walled. Three gray-box zones side by side: **Forest** (west, 150+ choppable trees), **Ruins** (middle, broken walls and columns), **Fields** (east, rocks and fences). `Sandbox` is kept for the training dummies and still uses the old fixed `MobSpawner`. Its Match object also has a Trial Manager, but trials only run on the island map (`TrialManager.IsIslandMap`: the scene has a `WorldLayout`); elsewhere no trial scene is loaded and all map sections stay open (loading the Outskirts there once left whole towns floating in the sky).
- **Armories** (`Scripts/World/Armory`, prefab `Armory`): one ruined stone armory in each corner. Every player or bot starts inside one (`Armory.TryGetSpawn`; seats go round the four armories, 4 spawn points each; maps without armories fall back to the circle). Each holds an `ArmoryChest` (`LootChest` with `_kits`: one dagger, short sword or valid dual pair at random, plus 1 Healing Herb Bundle), a bow and a quiver of 15 arrows on wall shelves (E only, no walk-over pickup: `ItemPickup.Place(..., interactOnly)`), and a helmet and chest piece on the floor. The host restocks them each round (`Armory.RestockAll`, called from `MatchManager.ClearArena`).
- **Mob roles and shapes.** Players are slim human proxy characters (see Character body below), tinted by seat color. Bots add a cone hat and floating "BOT" label (`Player/BotMarker`). **Spartoi** (hostile, thin white boxy skeleton, prefab `Spartoi`, the old satyr melee AI) are the only hostile mob. **Satyrs** (`AI/SatyrBrain`, small green cylinder with horns) are neutral and rare: `AI/SatyrSpawner` makes exactly `_count` (default 1) per match at a random spot in Forest or Fields (not near armories), beside a **Magic Source** (`World/MagicSource`, glowing green stone, does nothing yet). A satyr flees at speed when anyone is within 40 m or looking at it (70 m, 14 degrees, line of sight), vanishes once out of sight, never attacks, can't be hurt, and does not return that match. The Magic Source stays.
- **Spawning** (`AI/MobSpawnManager`, `AI/SpawnZone`): each zone lists allowed mobs and a density (share of the mobs). Hostile total = `_mobsPerPlayer` (3) x characters in the match (min `_minTotal`). A slot refills only 90 s after its mob died AND with nobody (alive player or bot) within 50 m of its spawn point. All tunable on the `World Spawning` object. Satyrs are never respawned.
- **Multiplayer lethality** (`AI/MobLethality`, on the Match object): with 2 or more characters (people or bots), mob damage x0.5 and a mob hit can't take anyone below 15 HP. One human alone (no bots) takes full damage. Applied in `MobMelee.Swing`.
- **Bots and mobs:** bots always prefer the nearest player or bot. They fight a mob only if it is chasing or attacking them or standing in the way of where they are walking (`BotBrain.FindMobThreat`), then go back to hunting. Bots hunt after 10 s (`_huntAfter`) and roam 85 m.
- Dev panel: "Spawn Spartoi" and "Spawn satyr + Magic Source".

## Placement rules and world audit (built)

- **One set of rules** (`Scripts/Editor/PlacementRules`): the playable ring ends at r=586 (the invisible edge wall is at 603), Outskirts structures keep out of the city wall (r>=412), build ground between -35 and 40 m and no steeper than the structure allows, a footprint may rise at most a few meters, nothing floats more than 0.6 m, city houses stay between r=140 and 372. The builders place by these rules (`IslandContentBuilder.TrySpot`, `Usable`, `CityBuilder.BuildHouses`).

- **Building pads:** `IslandContentBuilder.LevelPad` flattens the terrain under every armory, house and ruin (flat under the footprint, easing back over 6 to 10 m) so a floor sits flush with the ground and the door is a plain step. Without it a house on a slope had a plinth taller than anyone can step up, which sealed its inside off. Pads change the terrain asset, so always run the build in order from `BuildIsland` (it resets the terrain).

- **Runtime guards:** `WorldLayout.IsPlayable` (`_playableRadius` 586) and `SpawnZone.TryRandomPoint` refuse any spawn or loot point past the playable ring. The NavMesh is baked with `minRegionArea` 200, so small walled-off or isolated patches (table tops, ledges, sealed rooms) have no NavMesh and nothing spawns there.

- **World audit** (`Scripts/Editor/WorldAudit`, menu KLEOS > Audit World, report in `Logs/WorldAudit.txt`): checks every farm, ruined town, armory, boulder, tree, house, chest, loot patch, mob zone and the whole player start ring for being inside the playable ring, on suitable ground, not floating or buried, not inside furniture, on the NavMesh, and joined to where players arrive (the NavMesh is cut into connected pieces; Unity's own path query reports "partial" for long routes, so it is not used). `BakeNavigation` runs it automatically: anything removable that breaks a rule (houses, city chests, props, farms, towns, boulders) is deleted and the NavMesh is baked again, then it audits again and logs the result. Run the order `TrialWorldBuilder.BuildTunnelPrefab`, `IslandBuilder.BuildIsland`, `IslandContentBuilder.BuildOutskirts`, `BuildCity`, `BakeNavigation`, `LadderBuilder.BuildLadders` (last, because the audit may delete houses a ladder would lean on).

- **Bugs this found and fixed:** farms and ruined towns were built at twice their intended offset (their pieces used world positions as local ones, so many stood outside the island, in the sea or inside the city); platforms and foundations sampled the ground over twice their real footprint (`Grounded`, armories, houses), so they hovered; ruins could be sealed rooms; chests could stand inside beds and tables.


## Towns, wilds and districts (built)
- **One plan** (`Scripts/Editor/IslandPlan`): the fixed sites, the roads and how the ground is shaped for them. Angles are degrees from north (+z) turning clockwise. `IslandBuilder` levels each site and grades the roads into the terrain (`IslandPlan.Shape`, painted with the `Road` terrain layer). Roads: a **ring road** round the outside of the city wall (bends in round the mountain), a road out of each gate to it, a road to the forge town and to the farm village, the **Beacon Road** from the crossroads to the north-west cliff, and two graded **Sacred Ways** up the mountain to the sanctuary.
- **Four towns** (`Editor/TownBuilder`), one in each diagonal map section (1, 3, 5, 7), so any run of 2+ neighbouring sections has at least one. Each has a `World/Landmark` (name banner on entry, `World/PlaceNames`) and a `World/ShrineSpot` (god, clear radius) where that god's magic challenge will go (`ShrineSpot.Find(god)`). Town chests use `Data/Loot/TownChestLoot` (3 to 5 items, better odds than `ChestLoot`), 13 chests in all.
  - **Kaminos**, the forge town (NE, 45 deg, r 512, 36 m up): the Great Forge (open hall, 26 m chimney, smoke and glow), 6 smithies round a paved plaza with an anvil altar (Hephaestus shrine spot), a town wall with three gaps, slag heaps.
  - **Sitaria**, the farming village (SE, 138 deg, r 508): threshing floor with Demeter's altar (shrine spot), the Great Granary with 3 silos, 6 cottages, the Old Orchard, terraced fields on the hillside, a well, haystacks and a pen.
  - **Phoibeion**, Apollo's sanctuary (SW, 211 deg, r 476, on the mountain top at 44 m): round sun temple, the Sun Court altar (shrine spot), the 20 m Sun Column with a gold disc (seen from far), two marble treasuries, a balustrade with views, a laurel grove; reached by the two Sacred Ways.
  - **Triodos**, the crossroads market (NW, 315 deg, r 460, on the ring road): herm shrine at the junction (Hermes shrine spot), a 14 m waymarker pillar with wings, market stalls along both roads, the messenger's waystation (inn and stable).
- **Wilds** (`Editor/WildsBuilder`): sights to navigate by (Fallen Colossus N, Oracle's Grove E, South Watchtower S, Old Aqueduct W, Hermes' Beacon on the NW cliff; each a `Landmark` kind Sight, a toast on entry), herms every 80 m along the roads, about 9 **hidden grottos** (rock rings with one entrance, a roof slab, bushes, a chest; `Landmark` kind Secret, never announced; future puzzle spots), and filler features (outcrops, olive copses, drystone walls, shepherd huts, cairns, fallen columns) placed by an occupancy grid until no open stretch is wider than about 26 m.
- **City districts** (`Editor/CityDistricts`, `City/Districts`): **Agora** (NE, market square with two stoas, council house, founder's fountain), **Acropolis** (SE, a 12 m hill with a temple, a bronze guardian and a column gateway), **Theater** (SW, half-ring of 12 tiers, orchestra and altar, stage building), **Potters' Quarter** (NW, kilns and amphorae among the houses). Each is a District landmark with a name banner.
- **Bots** roam toward a town in an open section (Trial 1) or a district (Trial 2) 35% of the time (`TrialManager._landmarkRoamChance`).
- Roofs, the aqueduct channel and the grotto roofs are left out of the NavMesh (`TownBuilder.NoNavigationOnTops`), so nothing spawns on them.
- The world audit checks towns (buildings, chests, shrine spots, reach), wilds and districts too; it judges a chest or structure reachable from the ground beside it, and slopes under each piece of spread-out groups.

## Day and night, storms (built)
- `World/SkyClock` (network, on the Match object): one shared time of day (0 sunrise, 0.25 noon, 0.5 sunset, 0.75 midnight), about 15 min of day and 15 of night (`_halfCycleSeconds` 900). At the start of each match the host picks sunrise or sunset as the target and sets the clock so Trial 3 begins near it (`ServerPlanMatch`, re-aimed at each trial start by changing the rate within 0.35x to 3x, `ServerAim`). Static readers: `TimeOfDay`, `IsDay`, `IsNight`, `SunHeight`, `IsStorm`, `StormStrength`.
- `World/SkyVisuals` (every computer, made at startup): moves the sun and a cool moonlight, sky colours and ambient light (nights are dark blue but readable), and the storm (darker sky, fog, rain around the camera, lightning flashes, thunder). `World/SynthSounds` makes simple placeholder sounds in code (thunder, horn, owl, wail, chime, bellows, splash), some heard across the map.
- Trial 2 always has one storm (`TrialManager._stormSeconds` 150) starting at a random time in its first half.
- F1 > SKY: set time of day (8 buttons), force or end a storm.
