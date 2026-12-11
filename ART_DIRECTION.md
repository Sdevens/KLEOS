# KLEOS art direction

**Cute but epic.** A sunlit Greek myth told in soft, chunky shapes: Stardew Valley's warmth and readability built in
3D, with Elden Ring's sense of scale and awe in the big places (the city wall, the colosseum, the mountain sanctuary,
the final sunset). Stylized low-poly with a painterly finish: flat-ish faces, soft color shifts across a surface,
gentle gradients, no photographic texture noise.

The one rule above all: **you can always read the fight.** Characters, enemies, weapons, pickups and telegraphs stay
clear at every time of day and in every weather. Night is blue, not black; storms are moody, not blind; fog is
atmosphere, never a wall.

---

## 1. Palette

Colors are given as sRGB hex. World colors sit in the middle of the saturation range; the most saturated colors are
kept for things you must notice (players' seat colors, enemies' eyes, telegraphs, magic, loot glows, UI accents).

### Land
| Use | Sunlit | Shadow side |
|---|---|---|
| Meadow grass | `#8DB05A` | `#55703F` |
| Dry summer grass (fields, south slopes) | `#C2B66A` | `#7F7444` |
| Path earth / dirt | `#B48C5F` | `#7A5C40` |
| Beach sand | `#EAD7A6` | `#B7A27A` |
| Rock and cliff (warm limestone) | `#A99B86` | `#6C6459` |
| Dark rock (wet base of cliffs) | `#6E6A63` | `#45423F` |

### Plants
| Use | Color |
|---|---|
| Olive leaves (silvery green) | `#8E9E6C`, underside `#B9C29A` |
| Cypress (deep, cool) | `#2F4B36` |
| Stone pine canopy | `#46683F` |
| Bushes, laurel, myrtle | `#5E7E46` |
| Wildflowers | poppy `#D8453B`, daisy `#F4EEDC`, chamomile centre `#F2C84B`, lavender `#9C88C9`, cornflower `#4F78C4` |

### Built world
| Use | Color |
|---|---|
| Limestone blocks | `#E4D8BE` |
| Marble (temples, statues) | `#F1ECE2`, veins `#C9C3B8` |
| Lime plaster (houses) | `#EFE3CB`, aged `#D9C7A6` |
| Ochre wash | `#D9A441` |
| Terracotta tiles and pottery | `#C4643C`, dark `#8E4129` |
| Painted Aegean blue (doors, shutters, trims) | `#2F6FA8` |
| Painted crimson (cloth, banners) | `#A8323A` |
| Bronze | `#B07D3A`, verdigris `#5F9C8A` |
| Gold (divine, rewards) | `#E3B341` |
| Mudbrick and thatch (farms) | `#A9805A`, `#C9AE6B` |

### Sky and sea
| Use | Zenith | Horizon |
|---|---|---|
| Day | `#5E9FD8` | `#E9EEDB` warm haze |
| Golden hour | `#6F8FCB` | `#F7B26A` |
| Sunset peak | `#4D5A9C` | `#F2835A` into rose `#D86A7E` |
| Night | `#141E3D` | `#2E3F6B` (moonlit, never black) |
| Storm | `#4A525E` | `#7A818A` |

Sea: shallow turquoise `#4CCFC0`, mid `#2B8DB3`, deep `#173F70`, foam `#F5FBFF`.

### Readability colors (reserved)
- Player seat colors and the gold/red of the HUD keep the highest saturation in any frame.
- **Danger telegraphs** (boss floor shapes, lightning marks): amber `#FFB02E` to red `#E8322A`, always emissive.
- **Magic**: each god keeps its own hue (see `SpellBook`), emissive and bloomed.
- **Loot and interactables**: warm gold rim glow `#FFD36B`.
- Hostile mobs: bone white bodies with a red-orange eye glow; neutral creatures green.

---

## 2. Lighting moods

The sun crosses east to west, high in the south. Ambient light is three-tone (sky, horizon, ground) and always tinted;
shadows are never black but a cool blue-violet (`#3B4466` at noon, `#2A2F55` at night) so shaded faces keep their
shapes.

| Time | Sun | Ambient and shadows | Fog | Post |
|---|---|---|---|---|
| **Dawn** | low, pink-gold `#FFB38A` | lavender sky, cool shadows | light mist in hollows, pink | soft bloom, gentle warm/cool split |
| **Day** | warm white `#FFF4E0`, strong | blue sky fill, teal-blue shadows | thin warm haze far away only | clean, slightly saturated |
| **Golden hour** | deep amber `#FFA24D` | warm everything, long violet shadows | golden haze | stronger bloom, warm grade |
| **Sunset (final trial)** | red-orange `#FF7A45`, huge disc | rose and purple sky, hot rim light | rose haze | the most dramatic grade in the game |
| **Night** | moon `#AFC6FF` at about 40% of the sun | blue ambient bright enough to read | blue haze | stars, cool grade, lit braziers pop |
| **Storm** | dimmed, grey | flat cool ambient | grey fog (still 150 m+ view) | desaturated, lightning flashes |

### By area
| Area | Mood |
|---|---|
| **Outskirts** | open, airy, warm; the widest view distance; haze shows depth toward the city wall and the sea. |
| **City** | slightly warmer and dustier light bouncing off plaster; shade under colonnades. |
| **Colosseum** | high contrast, a stage: brighter sand, deeper stands, a stronger vignette; the arena is lit like a theatre at night (braziers on the walls). |
| **Tunnels / hidden halls** | torch-lit, warm pools of light in cool dark stone; close fog; the merchant's stall glows like a refuge. |
| **Sea and cliffs** | brightest point of the day; sun glitter on water. |

---

## 3. Materials and shapes

- **Shading:** one stylized lit shader for the world (`KLEOS/Stylized Lit`): soft two-band light (a smooth step, not a
  hard cel line), tinted shadows, a gentle sky-to-ground ambient gradient, a faint rim light, and a low-frequency
  painterly color drift across big surfaces (a wall never looks like one flat color). No shiny specular except metal,
  water and polished marble.
- **Textures:** few and soft. Large, low-contrast color variation; patterns (tiles, bricks, mosaics, wood grain) drawn
  big and simple. No photo noise at high frequency: it fights the shapes.
- **Shapes:** chunky and slightly exaggerated. Columns a bit fatter than real, roofs a bit steeper, doors a bit wider
  and taller than the body needs. Bevel big edges; keep silhouettes simple. Small detail clusters (pots, crates,
  flowers) beside big plain planes.
- **Wear:** ruins and old buildings show it at the edges (chipped corners, missing tiles, moss at the base), not as
  dirt all over.
- **Nature:** trees as a few big leaf clumps, not many small leaves; grass as soft tufts that sway; rocks as faceted
  boulders with a top tinted by moss or sun-bleaching.

---

## 4. Silhouettes and readability

- **Characters** read by silhouette first, color second: player proxies are slim with a big round head and a crimson
  cloak; Spartoi are thin and angular; Hoplites are broad with a round shield; Harpies small with wings; the Minotaur
  huge with horns. No two kinds share a silhouette.
- **Value contrast:** characters are kept one step brighter or darker than what is behind them. The world's mid-tones
  (plaster, grass, stone) sit in the 45 to 75% brightness band; characters get a rim light from the sky so they lift
  off dark backgrounds at night.
- **Clutter rule:** no decoration may look like a pickup, a weapon or an enemy. Pickups glow gold; decoration never
  glows gold.
- **Height cue:** walkable tops and ledges get a lighter top face (sun-bleached) so climbable edges read.
- **Night:** braziers, torches and windows mark streets and buildings so routes stay readable.

---

## 5. UI style

- Dark, see-through stone panels with thin gold rules, gold titles, parchment-white text (already in `HudLayout`).
- Greek key (meander) borders on large panels only, never on small chips.
- Roman numerals for trials and Favor; small-caps letter-spaced labels for names (the Fates' subtitles).
- Icons: flat, two-tone, heavy outline, drawn at 128 px, read at 48 px.
- Motion: things ease in and out; nothing snaps except danger warnings.
- Typography: a carved-Roman display face for titles, a clean humanist sans for body text (stand-ins until final fonts).
