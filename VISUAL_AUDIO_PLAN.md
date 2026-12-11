# KLEOS visual and audio overhaul plan

Goal: make the island feel immersive, beautiful and alive, true to `ART_DIRECTION.md`, without hurting readability or
frame rate, and without breaking gameplay (colliders, the NavMesh, the world audit, tunnels and challenges are left as
they are; the overhaul changes how things look and sound).

Every stand-in is registered in the **placeholder registry** (`Assets/_Project/Resources/Placeholders/Registry.txt`,
window KLEOS > Placeholders > Registry, generated list `PLACEHOLDERS.md`). A final file dropped at the registered path
replaces the stand-in with no code change.

How each phase is checked: the QA suite (KLEOS > QA > Run Full Suite), plus the **look book** (KLEOS > QA > Look Book):
the same fixed views at dawn, noon, golden hour, night and in a storm, rendered into `Overhaul/<label>/`.

---

## Phase 1: art direction and rendering (now)
- Stylized world shader (`KLEOS/Stylized Lit`): soft two-band light, tinted shadows, sky/ground ambient, rim light,
  painterly color drift; replaces URP Lit on every opaque world material (KLEOS > Art > Apply Stylized Shading).
- A painted sky (`KLEOS/Sky`): gradient sky, sun with halo, moon with glow and phase, stars and a faint milky band at
  night, two layers of drifting stylized clouds, storm overcast; driven by `SkyVisuals` from `SkyClock`.
- Atmosphere: distance and height fog colored by the sky's horizon, thicker at dawn and in storms.
- Post-processing (`World/AtmosphereDirector`): a global volume built in code (tonemapping, bloom, color grading,
  white balance, vignette), with presets per time of day and per area (outskirts, city, colosseum, tunnels) blended
  by where the camera is.
- Dramatic sunrise and sunset: larger sun disc, stronger scatter and a special grade when the final trial meets the
  sunset or sunrise (the sky clock already aims Trial 3 at one).
- Stylized animated ocean (`KLEOS/Ocean`): waves, shallow-to-deep color by depth, shore foam on beach and cliff feet,
  sun glitter; beach and cliff colors tuned.

## Phase 2: terrain and nature (now)
- Terrain: stylized painted layers (grass, dry grass, dirt path, rock, sand) with soft blends, slope-based rock on
  cliffs (triplanar so cliffs don't stretch), road paint kept.
- Grass and wildflowers as terrain details with a wind shader (sway, color from root to tip, flower patches per area).
- Trees: procedural low-poly olive, cypress, stone pine; bushes; all sway in a shared wind. Existing choppable trees
  keep their colliders and logic, only the look changes.
- Rocks and natural props restyled.
- Ambient life: birds wheeling by day, butterflies near flowers, fireflies at night, drifting pollen and dust motes,
  seabirds over the cliffs. All cheap particles around the camera.
- Distinct surroundings: Kaminos (sooty, dry, rocky), Sitaria (golden fields, poppies), Phoibeion (laurel, white
  marble, lavender), Triodos (dusty roads, olive groves), the city (dust, plaster).

## Phase 3: architecture (now)
- A Greek architecture kit generated in code (`World/Architecture`): Doric and Ionic columns (fluted shaft, capital,
  base), entablature and pediment, terracotta roof tiles, plastered walls with trims, marble, mosaics, steps, arches,
  statues, pottery (amphorae, pithoi, kraters), market props (awnings, baskets, crates), braziers and torches.
  Weathered and ruined variants (broken columns, missing tiles, chipped blocks).
- Re-dress the four towns, the city districts, the city wall and the colosseum with it. Gray-box blocks keep their
  colliders (so layouts, navigation, challenges and tunnels are unchanged); the kit replaces what you see and adds
  non-blocking detail.
- Each town's character: Kaminos (soot-dark stone, forges glowing), Sitaria (whitewashed mudbrick, thatch, flowers),
  Phoibeion (white marble and gold), Triodos (painted market stalls and banners).
- Braziers and torches light at dusk and go out at dawn (shared lights budget).
- Re-run the world audit and the bot navigation checks.

## Audio foundation (now)
- `Audio/GameAudio`: an Audio Mixer with Master, Music, Ambience, Effects, UI and Voice groups; volume settings for
  each; narration ducks the rest through the mixer.
- `Audio/Sfx`: one call for every sound event, by id (`Sfx.Play("sfx_sword_swing", position)`), with variations,
  pitch and volume jitter, distance and voice limits. Every event in the game wired: footsteps by surface, each
  weapon's swings and impacts, blocks and parries, bow draw and release, every spell, pickups, crafting, merchant, UI,
  mobs and the Minotaur, challenge signals, weather, trial transitions.
- `Audio/AmbienceDirector`: beds per zone and time of day (wind, birds, cicadas, the sea, city echoes, night insects,
  owls, tunnel drips) crossfading by where you are.
- `Audio/MusicDirector`: exploring, combat, the labyrinth, the colosseum, the boss, victory and defeat, with stand-in
  tracks (generative lyre and drone pieces made in code) and crossfades.
- Stand-ins: CC0 recordings (Kenney, OpenGameArt) where they fit; synthesized sounds elsewhere. All in the registry
  with a generator prompt for the final version.

---

## Phase 4: characters and animation (later)
- Players are now code-built beans (`Scripts/Characters`, original Fall Guys-style design); a modeled, rigged final character
  can replace them (same collider and hit zones); armor sets as meshes; cloth cloak with simple physics.
- Animation set (now procedural in `BeanAnimator`, whose `Speed`, `Gait`, `Phase`, `Airborne` and `Traversal` could feed an Animator): idle, walk, run,
  sprint, crouch, jump, mantle, vault, climb, each weapon's light combo, heavy, charge, plunge, sweep, kick, block,
  parry, dodge, bow draw/aim/release, cast poses per spell type, hit reactions, deaths, emotes.
- Creatures: Spartoi, Hoplite, Harpy, Satyr, Minotaur, the silver stag, the owl, the merchant; each with its own
  animation set. The registry already lists every model and animation needed.

## Phase 5: effects (later)
- Hit sparks by material, blood-free stylized impact puffs, weapon trails, parry flash, block sparks, dodge dust.
- Spell VFX per god (flames, sun bolts, vines, lightning, tidal wave, soul drain), with flipbook textures.
- Footstep dust and splashes, landing puffs, item pickup sparkle, chest opening, crafting sparks.
- World: forge smoke and embers, chimney smoke, waterfalls and fountains, brazier fire, divine fire smite, sigil
  rising beam, gate opening dust, storm-mist walls.

## Phase 6: audio (later)
- Replace stand-ins with final recordings and composed music (the registry's prompts are the brief).
- Adaptive music stems (exploration intensity layers, combat stingers), final Fates voice lines, reverb zones per area
  (tunnels, colosseum, temples), occlusion.

## Phase 7: UI art (later)
- Final logo and key art; title screen composition.
- Final fonts (carved display face, humanist body face).
- Icon set for every item, spell, blessing and status; frames with meander borders; map art in an illustrated style;
  loading-screen art per trial; cursor.
