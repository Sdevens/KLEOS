---
paths:
  - "Assets/_Project/Scripts/Player/**"
  - "Assets/_Project/Scripts/Inventory/**"
  - "Assets/_Project/Scripts/Crafting/**"
  - "Assets/_Project/Scripts/CameraRig/**"
  - "Assets/_Project/Scripts/Characters/**"
  - "Assets/_Project/Scripts/Combat/PlayerVisuals.cs"
---
# Player: controls, inventory, movement, body, crafting

(Moved from CLAUDE.md; loaded automatically when matching files are touched.)

## Inventory (built)
- Everything picked up (walk over it, or E) goes into the **pouch**: unlimited, and **identical items always share one stack** (weapons and armor too; they carry no state of their own).
- **Auto-equip** (`PlayerInventory.Add(item, count, autoEquip = true)`, host): a new item first goes where it is useful *if that place is empty*: armor is worn on an empty body part, a weapon takes an empty loadout slot that fits (a second weapon of the same kind only goes into the other melee slot when the two make a dual-wield pair), a heal tops up the same heal in a slot or takes an empty heal slot, a sigil takes a free spell slot (`PlayerInventory.ServerItemAdded` -> `PlayerMagic.HandleItemAdded`). Nothing equipped is ever replaced. Pass `autoEquip: false` when putting something back (sigil unequip does).
- The **quick loadout** is filled only by the player dragging from the pouch: slots 1-2 melee weapons, slot 3 one long-range weapon, slots 4-5 heals. `ItemDefinition.FitsLoadoutSlot` and `LoadoutSlots` decide what fits where. Drag a loadout item onto the pouch to put it away, out of the window to drop it. Right-click splits a stack.
- The pickup "swoosh" effect is `PouchSwoosh`.
- Item squares (hotbar, pouch) show `ItemDefinition.ShortName` (`_shortName`, else the full name): give a long name a
  short one ("Herb Bundle", sharpened weapons "Dagger+", sigils by their god ("Hephaestus"; `MagicBuilder` sets it),
  "Blessing", leather armor "Helmet", "Chestplate", "Leggings", "Boots") so it fits the hotbar's one-line label. The QA
  suite checks every item's short name fits.
- **Hotbar size:** the scene draws the squares smaller; `HudLayout.ArrangeSceneHud` (`SizeHotbarSlot`) grows them to
  `HudLayout.HotbarSlot` (108 px at 1080p, centres `HotbarStep` 116 apart, axe at `HotbarAxeX`) and keeps the name
  between `HotbarNameMin` 13.5 and `HotbarNameMax` 18 px. Move or resize the hotbar there, not in the scene.
- **Ground item labels** (`PickupVisuals`): the name's letters stay between `_labelMinPixels` 16 and `_labelMaxPixels`
  26 px tall on screen (1080p) whatever the distance, x1.15 when E would take it, so they never fill the screen up close.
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
- If something else turns the body during a mantle, vault or climb (`PlayerController.IsScriptedMove`), the camera is **not** carried: it stays where the player put it.

## Movement and traversal (built)
- **Speeds** (`PlayerController`, also set on the Player prefab): walk 4, run 7.5 (hold Shift, free), sprint 11 (double-tap W (stays on until stopped)), crouch 2 m/s. **Roads** x1.2 (`_roadSpeedMultiplier`, eased in over 0.4 s, not crouched or in the air): the `Road` paint on `Island Terrain` and the city's four main avenues (|offset| <= 14 m along an axis, r 135 to 378), answered by `World/RoadMap.IsRoad` (the paint is read once into a grid). The city streets are not painted.
- **Stamina** (`SurvivalStats/Stamina`, host): sprinting drains 3/s while **travelling** (no living enemy player, bot or mob within 25 m, and no damage taken and no stamina spent on attacks, blocks or dodges in the last 6 s: `IsTravelling`) and 12/s in a fight. Regen 25/s after 0.6 s. `Combat/EnemyProximity` is the shared "enemy within N m" check (the fight stance uses it too).
- **Crossing time:** outer edge of the playable ring (r 586) to the city wall (r 400), about 186 m: about **16 to 18 s sprinting**, **24 s running** (was about 25 s and 28 s). Measured in play mode along three radial lines.
- **Mantle and vault** (`Player/PlayerTraversal`, owner-run, on the Player prefab; bots get it for free since they press the same move keys): moving into a ledge up to `_mantleHeight` 1.45 m above the feet for 0.12 s (or jumping at it) pulls you up onto it; from a jump, ledges up to 2.1 m above the ground you left. Running (5+ m/s) at an obstacle up to 1.2 m tall and 1.1 m thick hurdles it from 0.9 m away without stopping; walking into one with no room on top vaults it too. Every move checks for room first (standing room on top, a clear way up and over, ground on the far side of a vault no more than 2.5 m down), then plays a short set path with the collider off (`PlayerController.BeginScriptedMove / SetScriptedPose / EndScriptedMove`) and hands back speed. Mantle 0.24 s + 0.12 s per meter; vault 0.34 to 0.6 s at running speed. Crouching, attacking, blocking, being rooted or staggered stop it. No attacking during a move (`IActionLock`). A teleport cancels a move (`ScriptedMoveCancelled`). `World/NoMantle` on anything (or a parent) forbids it.
- **Ladders** (`World/Ladder`, placed by `Editor/LadderBuilder`, KLEOS > Build Ladders, saves Outskirts and City): walk into the foot (or jump at it) to grab, or walk off the roof edge onto the top (crouched works too). W/S climb at 5.5 m/s **toward where the camera looks** (facing the wall W is up; looking away, as when stepping off a roof, W is down). At the top the climber mantles onto the roof (`ExitDistance` past the wall). Space pushes off (3.5 m/s back, a small hop), C lets go, a hit or stagger knocks you off, S at the foot steps off. The ladder object stands at the foot against the wall, +z into the wall; rails and rungs are built at start-up without colliders (they never block shots, movement or the NavMesh). The builder tests each side of tall flat tops (`Tower` of the South Watchtower, `Silo Cap`, `Stoa Roof`, any flat `Roof`) for a solid face the whole way up (no doorway or window), room to climb, ground at the foot (on a base step if there is one) and room to stand on top with nothing in the way, then keeps ladders apart (Outskirts 55 m, City 45 m). Now: 7 in the Outskirts (South Watchtower 21 m, a Sitaria silo 13 m, the Great Forge 8.6 m, a Phoibeion treasury, a Kaminos smithy, the Triodos stable, a Sitaria cottage) and 16 in the City (two stoas, 14 three-storey houses, 13 m). **Bots do not climb ladders** (roofs are left out of the NavMesh), and mobs cannot follow you up.
- **Shown to everyone:** `PlayerTraversal` shares the move's kind (`TraversalKind`: None, Climb, Mantle, Vault) and length (owner-written network values); `Characters/BeanAnimator.SetTraversal` poses the body (hands reach onto the ledge and legs tuck for a mantle, a sideways hurdle for a vault, hand over hand on a ladder; the hand holding a weapon stays on its grip).
- **Steps:** `PlayerController._stepHeight` 0.62 m (overrides the prefab's 0.3): temple steps (0.4 to 0.6 m from the builders) are walked up without jumping. Keep new steps under it.
- Characters will later wobble and lean with momentum via animation, not ragdoll physics.

## Character body (built: the bean, rebuilt from scratch)
The whole visual layer is `Scripts/Characters/` (namespace `SurvivalGame.Characters`). The old proxy body, UAL mannequin on
players, procedural locomotion, fight stance, arm reaching and the old attire code were deleted; the gameplay layer
(controller, capsule, hit zones, combat timing, networking, inventory, bots, AI) was not touched. Mobs still wear the
UAL mannequin (`AI/MobLook`, helpers in `AI/MannequinTools`).
- **Look:** a slim, squishy bean in the spirit of Fall Guys (original design). One smooth lathe mesh from hips to head,
  1.24 m tall, 0.6 m wide at the widest, a little wider at the bottom, round dome on top (`BeanShape`); legs 0.42 m with round feet,
  rubber arms with a rounded shoulder blob where they join the body, two big eyes and a small mouth, a hair tuft (front and back read from afar). 1.66 m standing, 1.15 m crouched (`PlayerController._standingHeight` / `_crouchingHeight` match; speeds and jump unchanged),
  so the capsule (radius 0.38) and the arrow head zone (`PlayerController._headSize`, `HeadCenterHeight`) still fit.
- **One tree, one writer** (`BeanRig`): `Model > Bean > Hips` (the one joint everything hangs from: bounce, lean, waddle,
  turn; never scaled) with `Body` (squash and stretch; face, clothes, armor and cape are its children), `Leg L/R` (hip
  joints, ankle below) and `Arm L/R` (shoulder joints). Only `BeanAnimator` writes these transforms (and `Model` for falls
  and flips). Nothing else in the project moves a visual part.
- **`BeanAnimator`** (the only animation system; looks only, every computer, from replicated state): gait from real
  movement (`Speed`, `Gait`, `Phase` moves with distance so feet never skate, `Airborne`, `Traversal`; `FootstepAudio` and
  `PlayerTraversal` use these); waddle, bounce and a squash on each step; springs (`SoftSpring`) for squash and stretch
  (takeoff stretch, landing squash, hit wobble), lean into speed changes and turns; legs swing and stretch so the planted foot
  stays on the ground; crouch folds the legs and squashes the body to the capsule height; idle breathing, sway, blinks and a
  small fidget; on its toes when an enemy is within 10 m or in a fight. Squash and stretch is visual only: hit checks use
  the capsule and the weapon paths. Goofy but gentle (Fall Guys level, never frantic): all strengths are Inspector values.
- **Arms:** each arm is a rubber tube from its shoulder to its hand (it thins as it stretches). A hand holding a weapon is
  put exactly on the weapon's grip (`WeaponVisuals.MainHand/OffHand`, the bow and the nocked arrow), so swings, blocks, dual
  wield, the bow and the drawn string drag the arms along. A free hand swings with the stride, guards in a fight, climbs,
  pushes onto a ledge, reaches to cast or flails in the air and in a fall.
- **Combat poses:** wind-up coils the body against the swing and release stretches it (`ComposeAttack`, from the attack's
  windup/active/recovery); a kick aims the real leg at the attack's foot poses; charge trembles; block ducks; dodge stretches
  and flips (the Model tips); flinch, stagger (wobbles), knockdown (falls, lies limp, pops up) and death (a flop with a small
  bounce) from `PlayerCombat.Reaction`/`Health.IsDead`; hit/block/parry jolts and jiggles (`PlayerHitTarget.WasHit`) and
  `HitFlash` tints every body renderer; casting reaches the free hands forward (`PlayerMagic.CastPose`, an everyone-RPC:
  0 cast, 1 beam on, 2 beam off); crafting bows over the work (`CharacterVisuals.PlayWork`).
- **Clothing and armor, in layers cut from the body profile** (`BeanOutfit`, `BeanShape.BuildShell`): body 0 cm, clothing
  1 to 2 cm (cream tunic with a flared hem and a trim in the seat colour, belt with gold buckle, pouch), armor 3 cm (helmet
  full helm covering the face (dark eye slit and nose ridge, small plume), chest plate from above the belt to below the mouth with shoulder pads, leggings,
  boots with cuffs), cape 5 cm off the back. Each piece sits in its own height band, so nothing clips. Equipping replaces
  the slot at once (no put-on animation). Armor colour comes from the item's worn-shape colours. Weapons stowed on the body
  are `WeaponBelt` (unchanged, drawn on the Model).
- **The interface** is `CharacterVisuals` (on the Player prefab). Visuals read: transform movement, `PlayerController`
  (height, grounded), `PlayerCombat`, `Health`, `WeaponVisuals`, `PlayerInventory` (worn armor), `PlayerHitTarget.WasHit`,
  `PlayerMagic.CastPose`, `PlayerTraversal` (`SetTraversal`). Others may call `SetColor` (`PlayerColor`), `HeadTop`,
  `GetShoulder`, `GetHand`, `PlayWork`, `IntroLift`, `FlashRenderers`. `IsAssembled` and `HasOnlyTheBean` are the QA checks.
  `PlayerVisuals` (kept) only places the weapon holders through the weapon poses.
- **Testing the body without a match:** `Tools/agent/Bean.cs` (play mode; `sh Tools/agent/run.sh Bean.Practice`, then
  `BeanTests.*`, `BeanTraverse.Mantle`, `BeanPose.Hold`, `BeanGear.Armor`) renders front/side/back views and frame strips
  into `Logs/QA/bean/`. `BeanAnimator.TestTraversal` holds a ladder, mantle or vault pose for tests only.
- Placeholders: `char_player`, `anim_player_locomotion`, `prop_armor` (see `PLACEHOLDERS.md`).
- **Labels:** the floating health bar and the bot hat and "BOT" label follow `PlayerController.Height` (the top of the bean).

## Crafting (built)
- Two slots in, one result out, inside the inventory screen (Tab): a crafting column between the pouch and the details. No workbenches. Each slot holds one item type with a quantity. A recipe list is always visible: makeable recipes are bright, the rest dim with "Missing: ..." in red. Clicking a recipe fills the slots if the materials are in the pouch; you can also drag pouch items into the slots (one at a time, or a split amount), right-click takes one out, Shift+click empties a slot. Then press Craft (the button becomes Cancel while it runs).
- Recipes are `Crafting/Recipe` assets in `Data/Recipes`, listed in `RecipeBook` (add a recipe: make an asset, add it to the book). Materials come from the pouch only.
- **One-click crafting:** every recipe row has **Make** (one) and **All (N)** (`InventoryPanel.QuickCraft`: fills the squares, starts, then empties the squares so the whole list stays visible); recipes you can make are sorted first; ingredients show have/need in green or red (`DescribeHaveNeed`).
- Recipes: Wood+Feather = Arrows x5; Herb x2+String = Healing Herb Bundle; Wood x3+String x2 = Hunting Bow; Metal Scrap x2+Wood = Dagger; Metal Scrap x3+Wood = Short Sword; Wood x4+Metal Scrap = Spear; Wood x4 = Staff; Metal Scrap x2 + any blade weapon = its Sharpened version.
- **Quick-use:** Shift+click a **material** in the pouch sends it to crafting (adds 1 to the square already holding it, else the first empty square with the amount its first recipe needs). Shift+click a crafting square still empties it; Shift+click on anything else in the pouch still equips. The recipe list shows only recipes that use everything in the squares ("RECIPES WITH X + Y"). **Craft 1** and **Craft Max (N)**: Max queues N crafts on the owner's screen (`InventoryPanel._queueLeft`) and requests the next when `PlayerCrafting.Finished` (owner RPC, true when made, false when refused, cancelled or interrupted) says the last one ended; Cancel or any failure stops the queue.
- **Sharpened weapons** are separate items ("Sharpened Dagger", Short Sword, Bronze Sword, Spear): `ItemDefinition._sharpenedVersion` on the plain item points to them, and `_damageMultiplier` (1.1) on the sharpened one is applied in `PlayerCombat.CreateHit`. They can't be sharpened again, share the plain weapon's type (so dual wield pairs still work) and its moveset. Rarity variations will come later in the same way.
- `Crafting/PlayerCrafting` (host-run): a craft takes 1.5 s (`_craftTime`). During it the player walks at 50% speed (`PlayerCrafting._moveMultiplier`, no sprint) but can't attack, block, dodge, draw the bow, switch weapons or use a heal (`IActionLock`, `PlayerCombat.IsActionLocked`). Taking damage, a stagger or death cancels it and nothing is used up. Materials are taken, and the result given, only when it finishes. The bean does the bow-over animation (`CharacterVisuals.PlayWork`).
- **Sharpening** picks the weapon in hand first, then another in the loadout, then the pouch (`PlayerInventory.FindSharpenable`); the sharpened weapon takes the old one's place (`TrySwapWeapon`). Blade weapons count for crafting wherever they are carried (`CountForCrafting`); all other materials come from the pouch.
- **Bots craft** (`BotBrain` goal Craft): recipes marked `_botsCraft` (Arrows, Healing Herb Bundle) when the materials are in the pouch and no living enemy player, bot or mob is within 30 m (`_craftSafeDistance`). They stand still, and leaving the goal cancels the craft. Bots call `PlayerCrafting.RequestCraft` (the same call the inventory screen makes) instead of pressing a button. Bots do not sharpen.
- **Material sources on TestMap:** Wood from the 165 trees (and some ground piles); Feather, Herb, String and Metal Scrap as ground piles scattered by `World/MaterialSpawner` (object `Material Pickups`, per-zone pile counts in the Inspector, restocked every round from `MatchManager.ClearArena`); Spartoi and chests also drop all five.
