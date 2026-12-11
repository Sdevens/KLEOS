---
paths:
  - "Assets/_Project/Scripts/Combat/**"
  - "Assets/_Project/Scripts/Weapons/**"
  - "Assets/_Project/Data/Weapons/**"
---
# Combat, weapons, dual wield, armor

(Moved from CLAUDE.md; loaded automatically when matching files are touched.)

## Combat (later)
- Dodging is manual only (Left Ctrl). There is no auto-dodge, for players or bots.
- **Close-range bow** (`PlayerBow.IsEnemyTooClose`, tunable `_closeRange`, default 1.5 m): a living enemy (player, bot or mob) that close **and in front of you** (within `_closeAimAngle`, 55 degrees either side of where you face) means the bow can't be drawn (any draw is cancelled, host refuses it) and left click does blunt bow strikes instead (`BowBashWeapon.asset`, low damage, short reach, causes a Flinch). Bots follow the same rule: they can't draw, so they switch to their melee weapon.
- **Hit reactions** (`HitReaction`): None, Flinch (tiny interrupt, ~0.18 s), Stagger (~0.7 s), Knockdown (fall, ~1.6 s). Each `AttackDefinition` stores its `_reaction` (light attacks and the bow bash flinch, heavy attacks and running charges stagger; kicks should stagger and a fully charged spear thrust should knock down when those exist). A block lowers it one level (`Reduced()`); a parry staggers the attacker; a broken guard staggers the blocker. The host applies it in `PlayerCombat.React`, using the `Staggered` action; a small reaction never replaces a bigger one, and a stagger or knockdown gives 0.4 s of immunity to new reactions afterwards. The body motion is `Characters/BeanAnimator` (flinch jolt, stagger wobble, knockdown fall and pop-up), driven only by reaction level and progress.
- Sword swing and block arcs are wide (swing ~235 degrees, block 200 degrees) but reach is unchanged.
- Bow as main ranged weapon with movement-based sway and near-perfect focused aim when crouched or aiming.
- Deep melee (daggers, swords) where movement changes the attack: lunge, slash, charge, plunge, sweep, plus parry, dodge, kick, feint.

## Weapons, dual wield and armor (built)
- **Combat effects (Step 4):** every hit, block, parry and guard break plays `Effects/Fx.Impact` next to its sound (`CombatSounds`, `MobSounds`, `BowSounds`): warm white sparks and a small puff for a hit (no blood), cool blue sparks and a ring for a block, a big gold flash, ring and spray for a parry, red-orange for a broken guard; heavier blows are bigger. Arrows into stone or wood puff dust; dodges kick up dust. `Combat/WeaponTrail` (added by `WeaponVisuals`) draws a short arc from the blade tip (`BladeLength` along the hand's forward axis) from late wind-up to the end of the active window, both hands for two-blade attacks, wider and warmer for heavy ones. Placeholder `vfx_weapon_trail`.
- Every weapon is a `MeleeWeapon` ScriptableObject (`Data/Weapons`): swing speed, arc width, reach (`_bladeLength`), block strength/angle, backstab, close-range rule, switch time, holster pose, gray-box shape, and the attack list (light combo, heavy, running charge, chop, plunge, low sweep, kick, throw). Each attack has damage, stamina, knockback, hit reaction, timing, poses, and optional `_clip`/`_animationState` so real animations can replace placeholders without code changes.
- **Reach bonus:** every weapon (and kick) reaches `MeleeWeapon.SlimBodyReachBonus` (0.12 m) further than its `_bladeLength` and models are drawn `VisualScale` larger (about the grip), to give back what the slimmer collider (radius 0.38, was 0.5) took. Change the constant if the body changes again. Mob reach was not compensated.
- Weapons: Dagger (fastest, shortest, x2 from behind, middle mouse throws it; it lands as a pickup), Short Sword (fast, balanced), Sword (best one-hand block), Spear (two hands, longest reach, half damage under 1.5 m, charged thrust knocks down), Staff (two hands, big knockback).
- Movement attacks are automatic: attacking in the air = plunge, attacking while crouched = low sweep. Extra keys: **X kick, V feint, middle mouse dagger throw**. Q, G, R, F and I stay reserved.
- Dual wield: `Data/Weapons/WeaponPairTable` lists the allowed pairs (dagger+dagger, short sword+dagger, short sword+short sword). If loadout slots 1 and 2 hold a valid pair, selecting either wields both with that pair's moveset. Two-handed weapons never pair. Bots pick pairs too (`BotBrain.FindMeleeSlot`).
- Equip/stow: `WeaponSwitcher` plays stow then draw using each weapon's `_switchTime` (0.4-0.6 s). It is time-based, so taking a hit does not interrupt it. While switching, attacks are blocked (dodge is allowed).
- **Dual wield effects:** `WeaponVisuals` collects the blade renderers of both hands (`CollectBlades`), so the heavy-attack charge glow lights both weapons of a pair. No other effect is tied to one hand.
- **Stowed weapons:** one-hand blades hang at the hips angled down and back (holster `BladeAngles` about (125 to 142, 0, 90), the second melee slot mirrored), the wood axe at the back of the belt, spear and staff crossed on the back, the bow on the back. `WeaponBelt._stowedScale` (0.72) and `_stowedPoleScale` (0.8) shrink stowed models so they don't poke through the body or each other.
- `WeaponBelt` shows stowed weapons on the body for everyone (`PlayerHotbar` shares a `WeaponLoadoutView`); `Characters/BeanOutfit` builds the tunic, belt, pouch and cape. Models are built from `WeaponShapePart` data by `WeaponModelBuilder`.
- Armor (`ItemType.Armor`, `ArmorSlot` Helmet/Chest/Legs/Boots): Leather Helmet -10%, Chestplate -20%, Leggings -10%, Boots -5% damage taken (additive, capped 90%, host-applied in `PlayerHitTarget`). Shift+click or drag from the pouch onto its square; drag/Shift+click back to remove. Worn armor is shown on the bean (`Characters/BeanOutfit`: helmet, chest plate, leggings and boots as shells 3 cm off the body); putting a piece on or taking it off changes the slot at once, with no animation. Armories hold all four pieces.
- **Weapon switching:** you may choose a weapon at any moment, even mid-switch (the stow/draw animation restarts from what is shown), but the new weapon can't swing or block until the draw animation ends (`WeaponSwitcher.BlocksUse`). Animation lengths are unchanged.
- **Aim sensitivity:** while aiming the bow, mouse look is 0.5x normal (`PlayerBow._aimSensitivity`).
- **Body and stance:** see `.claude/rules/player.md` (Character body). The bean stays on its toes in a fight (an enemy within 10 m or a recent swing); weapons stay straight ahead because the host checks hits along the same paths, so only the body moves.
- Bots do not use plunge or low sweep yet.
- **Wood axe size and hold (fix):** the model is a 0.85 m haft with a small head (`WoodAxeWeapon._shape`), `_bladeLength` 1.0 (reach), rest pose hand (0.45, 0.95, 0.3) with the blade 25 degrees up, holster at the back of the belt (-0.2, 0.98, -0.1, 118 degrees down). Swords and the rest were checked on the skinned body (contact sheet) and left as they were.
- **Mob death:** walkers (not the Harpy) play the library's `Death01` once and stay down (`AI/MobLook`; `PlaysDeath` tells `MobVisuals` and `BossVisuals` to skip the old tip-over); the weapon stays in the hand. The Harpy and any gray-box mob still tip over.
