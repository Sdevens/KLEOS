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
- **Hit reactions** (`HitReaction`): None, Flinch (tiny interrupt, ~0.18 s), Stagger (~0.7 s), Knockdown (fall, ~1.6 s). Each `AttackDefinition` stores its `_reaction` (light attacks and the bow bash flinch, heavy attacks and running charges stagger; kicks should stagger and a fully charged spear thrust should knock down when those exist). A block lowers it one level (`Reduced()`); a parry staggers the attacker; a broken guard staggers the blocker. The host applies it in `PlayerCombat.React`, using the `Staggered` action; a small reaction never replaces a bigger one, and a stagger or knockdown gives 0.4 s of immunity to new reactions afterwards. The body motion is placeholder procedural code in `PlayerVisuals.UpdateReaction`, driven only by reaction level and progress, so real animations can replace it later.
- Sword swing and block arcs are wide (swing ~235 degrees, block 200 degrees) but reach is unchanged.
- Bow as main ranged weapon with movement-based sway and near-perfect focused aim when crouched or aiming.
- Deep melee (daggers, swords) where movement changes the attack: lunge, slash, charge, plunge, sweep, plus parry, dodge, kick, feint.

## Weapons, dual wield and armor (built)
- Every weapon is a `MeleeWeapon` ScriptableObject (`Data/Weapons`): swing speed, arc width, reach (`_bladeLength`), block strength/angle, backstab, close-range rule, switch time, holster pose, gray-box shape, and the attack list (light combo, heavy, running charge, chop, plunge, low sweep, kick, throw). Each attack has damage, stamina, knockback, hit reaction, timing, poses, and optional `_clip`/`_animationState` so real animations can replace placeholders without code changes.
- **Reach bonus:** every weapon (and kick) reaches `MeleeWeapon.SlimBodyReachBonus` (0.12 m) further than its `_bladeLength` and models are drawn `VisualScale` larger (about the grip), to give back what the slimmer collider (radius 0.38, was 0.5) took. Change the constant if the body changes again. Mob reach was not compensated.
- Weapons: Dagger (fastest, shortest, x2 from behind, middle mouse throws it; it lands as a pickup), Short Sword (fast, balanced), Sword (best one-hand block), Spear (two hands, longest reach, half damage under 1.5 m, charged thrust knocks down), Staff (two hands, big knockback).
- Movement attacks are automatic: attacking in the air = plunge, attacking while crouched = low sweep. Extra keys: **X kick, V feint, middle mouse dagger throw**. Q, G, R, F and I stay reserved.
- Dual wield: `Data/Weapons/WeaponPairTable` lists the allowed pairs (dagger+dagger, short sword+dagger, short sword+short sword). If loadout slots 1 and 2 hold a valid pair, selecting either wields both with that pair's moveset. Two-handed weapons never pair. Bots pick pairs too (`BotBrain.FindMeleeSlot`).
- Equip/stow: `WeaponSwitcher` plays stow then draw using each weapon's `_switchTime` (0.4-0.6 s). It is time-based, so taking a hit does not interrupt it. While switching, attacks are blocked (dodge is allowed).
- **Dual wield effects:** `WeaponVisuals` collects the blade renderers of both hands (`CollectBlades`), so the heavy-attack charge glow lights both weapons of a pair. No other effect is tied to one hand.
- **Stowed weapons:** one-hand blades hang at the hips angled down and back (holster `BladeAngles` about (125 to 142, 0, 90), the second melee slot mirrored), the wood axe at the back of the belt, spear and staff crossed on the back, the bow on the back. `WeaponBelt._stowedScale` (0.72) and `_stowedPoleScale` (0.8) shrink stowed models so they don't poke through the body or each other.
- `WeaponBelt` shows stowed weapons on the body for everyone (`PlayerHotbar` shares a `WeaponLoadoutView`); `PlayerAttire` builds the tunic, belt, pouch and cloak. Models are built from `WeaponShapePart` data by `WeaponModelBuilder`.
- Armor (`ItemType.Armor`, `ArmorSlot` Helmet/Chest/Legs/Boots): Leather Helmet -10%, Chestplate -20%, Leggings -10%, Boots -5% damage taken (additive, capped 90%, host-applied in `PlayerHitTarget`). Shift+click or drag from the pouch onto its square; drag/Shift+click back to remove. Worn armor is shown on the body (`PlayerAttire`); legs and boots are built on each leg and swing with it. Putting a piece on plays a 0.5 s fitting animation (slides in, character bows, `FightStance.PlayDress`). Armories hold all four pieces.
- **Weapon switching:** you may choose a weapon at any moment, even mid-switch (the stow/draw animation restarts from what is shown), but the new weapon can't swing or block until the draw animation ends (`WeaponSwitcher.BlocksUse`). Animation lengths are unchanged.
- **Aim sensitivity:** while aiming the bow, mouse look is 0.5x normal (`PlayerBow._aimSensitivity`).
- **Body, legs and fight stance** (`Combat/FightStance`): the torso is a wide barrel (`PlayerController`), the legs are short and thick (`_legLength` 0.45 m); gray-box legs and feet stand under it. In a fight (swinging or blocking, or an enemy player/bot/mob within 10 m, held 2.5 s after) the left foot steps forward, right foot back, and the torso turns 38 degrees sideways. Only the body moves; weapon poses and swing paths are untouched, because the host checks hits along them. Same for bots.
- Bots do not use plunge or low sweep yet.
