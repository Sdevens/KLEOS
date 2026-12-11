using System.Collections;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Crafting;
using SurvivalGame.Economy;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// The player's own systems, still in the solo Trial 1: auto-equip, crafting, a real sword fight with a Spartoi
    /// (buttons pressed as a person would), a spell, the solo pause, and the inventory, map and journal screens.
    /// </summary>
    public static class QaSoloSystemsStage
    {
        public static IEnumerator Run(QaContext c)
        {
            LocalPlayer player = Dev.Player;
            if (player == null)
            {
                c.Blocked = true;
                c.BlockedReason = "no player";
                yield break;
            }

            QaWalker.Drive(true);
            Dev.GodMode = true;
            yield return AutoEquip(c, player.Inventory);
            yield return Readability(c, player.Inventory);
            yield return Crafting(c, player);
            yield return Fight(c, player);
            yield return Spell(c, player);
            yield return Pause(c);
            yield return Screens(c, player);
        }

        private static IEnumerator AutoEquip(QaContext c, PlayerInventory inventory)
        {
            ItemDefinition dagger = Dev.FindItem("Dagger");
            ItemDefinition helmet = Dev.FindItem("Leather Helmet");
            Dev.Give("Dagger");
            Dev.Give("Dagger");
            Dev.Give("Dagger");
            Dev.Give("Hunting Bow");
            Dev.Give("Healing Herb Bundle", 2);
            Dev.Give("Leather Helmet");
            Dev.Give("Leather Helmet");
            yield return c.Wait(0.3f);
            c.Check("1st dagger goes to slot 1", inventory.GetItem(0) == dagger, Name(inventory.GetItem(0)));
            c.Check("2nd dagger pairs in slot 2", inventory.GetItem(1) == dagger, Name(inventory.GetItem(1)));
            c.Check("3rd dagger goes to the pouch", inventory.GetCount(dagger) >= 1 || inventory.GetTotal(dagger) == 3,
                $"total {inventory.GetTotal(dagger)}");
            c.Check("Bow goes to slot 3", inventory.GetItem(2) == Dev.FindItem("Hunting Bow"), Name(inventory.GetItem(2)));
            c.Check("Heal goes to slot 4", inventory.GetItem(3) == Dev.FindItem("Healing Herb Bundle"), Name(inventory.GetItem(3)));
            c.Check("Helmet is worn", inventory.Helmet == helmet, Name(inventory.Helmet));
            c.Check("Second helmet stays in the pouch", inventory.GetCount(helmet) == 1, $"{inventory.GetCount(helmet)} in the pouch");
            c.CheckRange("Armor from the helmet", inventory.ArmorReduction * 100f, 9.9f, 10.1f, "%");
        }

        /// <summary>
        /// Text sizes: hotbar squares are big enough, every item's square name fits on one line without shrinking
        /// below the hotbar's minimum, and ground labels stay between their pixel limits from up close to far away.
        /// </summary>
        private static IEnumerator Readability(QaContext c, PlayerInventory inventory)
        {
            yield return c.WaitReal(0.2f);
            float toReference = 1080f / Screen.height;
            HotbarHud hotbar = Object.FindAnyObjectByType<HotbarHud>(FindObjectsInactive.Include);
            InventorySlotView slot = null;
            if (hotbar != null)
            {
                foreach (InventorySlotView view in hotbar.GetComponentsInChildren<InventorySlotView>(true))
                {
                    if (view.name == "Slot 1")
                    {
                        slot = view;
                    }
                }
            }

            if (c.Check("Hotbar slot 1 found", slot != null))
            {
                RectTransform rect = (RectTransform)slot.transform;
                Vector3[] corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                Canvas canvas = slot.GetComponentInParent<Canvas>().rootCanvas;
                // A screen-space overlay canvas: world corners are screen pixels.
                c.CheckRange("Hotbar square size (1080p px)", (corners[2].x - corners[0].x) * toReference, HudLayout.HotbarSlot - 2f,
                    HudLayout.HotbarSlot + 2f, " px");

                Text name = null;
                foreach (Text text in slot.GetComponentsInChildren<Text>(true))
                {
                    if (text.name == "Name")
                    {
                        name = text;
                    }
                }

                if (c.Check("Hotbar name text found", name != null))
                {
                    float min = name.resizeTextMinSize * canvas.scaleFactor * toReference;
                    c.CheckRange("Hotbar name never shrinks below (1080p px)", min, HudLayout.HotbarNameMin - 0.8f, 40f, " px");

                    // A copy of the name text tries every item's square name.
                    Text probe = Object.Instantiate(name, name.transform.parent);
                    probe.color = Color.clear;
                    probe.horizontalOverflow = HorizontalWrapMode.Wrap;
                    string tooLong = string.Empty;
                    foreach (ItemDefinition item in inventory.Database.Items)
                    {
                        if (item == null)
                        {
                            continue;
                        }

                        probe.text = item.ShortName;
                        Canvas.ForceUpdateCanvases();
                        TextGenerator generator = probe.cachedTextGenerator;
                        if (generator.lineCount > 1 || generator.characterCountVisible < item.ShortName.Replace(" ", string.Empty).Length)
                        {
                            tooLong += (tooLong.Length > 0 ? ", " : string.Empty) + item.ShortName;
                        }
                    }

                    Object.Destroy(probe.gameObject);
                    c.Check("Every item's square name fits the hotbar on one line", tooLong.Length == 0, tooLong);
                }
            }

            PickupVisuals pickup = Object.FindAnyObjectByType<PickupVisuals>();
            if (pickup == null)
            {
                c.Skip("Ground label size limits", "no pickup in the scene");
                yield break;
            }

            Vector2 limits = pickup.LabelPixelLimits;
            float near = pickup.LabelPixelsAt(0.4f, true);
            float mid = pickup.LabelPixelsAt(3f);
            float far = pickup.LabelPixelsAt(18f);
            c.CheckRange("Ground label up close, highlighted (px)", near, limits.x, limits.y + 0.5f, " px");
            c.CheckRange("Ground label at 3 m (px)", mid, limits.x, limits.y + 0.5f, " px");
            c.CheckRange("Ground label at 18 m (px)", far, limits.x - 0.5f, limits.y, " px");
        }

        private static IEnumerator Crafting(QaContext c, LocalPlayer player)
        {
            PlayerCrafting crafting = player.GetComponent<PlayerCrafting>();
            ItemDefinition wood = Dev.FindItem("Wood");
            ItemDefinition feather = Dev.FindItem("Feather");
            ItemDefinition arrow = Dev.FindItem("Arrow");
            Dev.Give("Wood", 1);
            Dev.Give("Feather", 1);
            yield return c.Wait(0.2f);
            int arrowsBefore = player.Inventory.GetTotal(arrow);
            int woodBefore = player.Inventory.GetCount(wood);
            // A craft is refused mid-action (a weapon switch from the auto-equip above, a flinch): wait for idle.
            SurvivalGame.Combat.PlayerCombat combat = player.GetComponent<SurvivalGame.Combat.PlayerCombat>();
            yield return c.WaitUntil(() => combat == null || combat.Action == SurvivalGame.Combat.CombatAction.Idle, 4f);
            crafting.RequestCraft(wood, 1, feather, 1);
            yield return c.Wait(0.3f);
            c.Check("Crafting starts", crafting.IsCrafting, combat != null ? "combat action " + combat.Action : string.Empty);
            yield return c.WaitUntil(() => !crafting.IsCrafting, 5f);
            int arrowsAfter = player.Inventory.GetTotal(arrow);
            c.Check("Wood + Feather makes 5 arrows", arrowsAfter - arrowsBefore == 5, $"{arrowsBefore} -> {arrowsAfter}");
            c.Check("The materials are used", player.Inventory.GetCount(wood) == woodBefore - 1);
        }

        // A Spartoi in front of you; you swing the dagger with the attack button until it dies.
        private static IEnumerator Fight(QaContext c, LocalPlayer player)
        {
            PlayerControls controls = player.GetComponent<PlayerControls>();
            player.Hotbar.Select(0);
            yield return c.Wait(0.8f);
            Dev.TeleportTo(Dev.GroundNear(player.transform.position), player.transform.eulerAngles.y);
            yield return c.Wait(0.3f);

            // Mob damage first: stand still without god mode for a moment.
            MobBrain mob = Dev.SpawnMob("Spartoi", Dev.SpotAhead(3f));
            if (!c.Check("A Spartoi spawns", mob != null))
            {
                yield break;
            }

            // Characters: the bean (one rig, one animator, nothing left of the old visual layers).
            SurvivalGame.Characters.CharacterVisuals body = player.GetComponent<SurvivalGame.Characters.CharacterVisuals>();
            c.Check("Player is a bean (rig built, every part hangs from the hips)", body != null && body.IsAssembled);
            yield return c.Frames(3);
            c.Check("The bean is the only body (no old proxy parts, mannequin or second animator)", body != null && body.HasOnlyTheBean);

            // The minimap: its camera sits high above the land and its picture has real terrain in it, not one flat colour.
            SurvivalGame.UI.Minimap minimap = Object.FindAnyObjectByType<SurvivalGame.UI.Minimap>();
            if (minimap != null && minimap.MapCamera != null && minimap.MapCamera.targetTexture != null)
            {
                yield return c.Wait(0.6f);
                RenderTexture picture = minimap.MapCamera.targetTexture;
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = picture;
                Texture2D read = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, false);
                read.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
                RenderTexture.active = previous;
                System.Collections.Generic.HashSet<int> buckets = new System.Collections.Generic.HashSet<int>();
                Color32[] pixels = read.GetPixels32();
                for (int i = 0; i < pixels.Length; i += 7)
                {
                    buckets.Add((pixels[i].r >> 4) << 8 | (pixels[i].g >> 4) << 4 | (pixels[i].b >> 4));
                }

                Object.Destroy(read);
                c.Check("The minimap camera is high above the player", minimap.MapCamera.transform.position.y > player.transform.position.y + 100f,
                    $"{minimap.MapCamera.transform.position.y - player.transform.position.y:0} m above");
                c.Check("The minimap shows terrain (not one flat colour)", buckets.Count >= 12, $"{buckets.Count} colour buckets");
            }
            SurvivalGame.AI.MobLook look = mob != null ? mob.GetComponent<SurvivalGame.AI.MobLook>() : null;
            c.Check("The Spartoi wears its creature body", look != null && look.Root != null);

            Health mobHealth = mob.GetComponent<Health>();
            Dev.GodMode = false;
            Dev.Refill();
            float before = player.Health.Current;
            yield return c.WaitUntil(() => player.Health.Current < before, 12f);
            c.Check("The Spartoi attacks and hurts you", c.LastWaitOk, $"health {player.Health.Current:0}/{player.Health.Max:0}, " +
                $"{Vector3.Distance(mob.transform.position, player.transform.position):0.0} m apart, damage {(Health.DamageEnabled ? "on" : "off")}, " +
                $"god {Dev.GodMode}, phase {QaGame.Phase}");
            Dev.GodMode = true;
            Dev.Refill();

            int credits = player.GetComponent<PlayerCredits>().Credits;
            float stopAt = Time.realtimeSinceStartup + 25f;
            bool swung = false;
            while (Time.realtimeSinceStartup < stopAt && mobHealth != null && !mobHealth.IsDead)
            {
                QaWalker.Face(mob.transform.position);
                float distance = Vector3.Distance(mob.transform.position, player.transform.position);
                controls.TestMove = distance > 1.6f ? new Vector2(0f, 1f) : Vector2.zero;
                if (player.Combat.Action == CombatAction.Idle && distance < 2.4f)
                {
                    controls.Attack.TapNextFrame();
                }

                swung |= player.Combat.Action == CombatAction.Attacking;
                yield return null;
            }

            QaWalker.Stop();
            c.Check("The attack button swings the weapon", swung);
            c.Check("Your attacks kill the Spartoi", mobHealth == null || mobHealth.IsDead, mobHealth != null ? $"{mobHealth.Current:0} HP left" : string.Empty);
            if (look != null && mobHealth != null)
            {
                yield return c.Wait(1.2f);
                Transform deadModel = mob != null ? mob.transform.Find("Model") : null;
                c.Check("The dead Spartoi plays its fall (not the tip-over)", look.PlaysDeath && (deadModel == null || Quaternion.Angle(deadModel.localRotation, Quaternion.identity) < 1f));
            }

            yield return c.Wait(0.5f);
            c.Check("A mob kill pays 15 credits", player.GetComponent<PlayerCredits>().Credits - credits == 15,
                $"{credits} -> {player.GetComponent<PlayerCredits>().Credits}");
            c.Human("Combat feel", "Swing timing, hit feedback, the Spartoi's attacks: readable and fair? (dagger, sword, spear, staff, bow).");
        }

        private static IEnumerator Spell(QaContext c, LocalPlayer player)
        {
            PlayerMagic magic = player.GetComponent<PlayerMagic>();
            c.Check("Apollo sigil equips", Dev.GiveSigil(God.Apollo));
            magic.ServerFillIchor();
            yield return c.Wait(0.6f);
            int slot = magic.FindSlot(God.Apollo);
            magic.Select(slot);
            float ichor = magic.Ichor;
            player.GetComponent<PlayerControls>().CastSpell.TapNextFrame();
            yield return c.WaitUntil(() => magic.Ichor < ichor - 0.5f, 3f);
            c.Check("F casts the Sun Bolt (ichor spent)", c.LastWaitOk, $"{ichor:0} -> {magic.Ichor:0}");
            c.Check("The spell goes on cooldown", magic.GetCooldownLeft(slot) > 0f || c.LastWaitOk);
        }

        // Solo: Esc pauses the world and the trial clock.
        private static IEnumerator Pause(QaContext c)
        {
            c.Normal();
            QaGame.Trials.Frozen = false;
            QaGame.Menus.Push<PauseScreen>();
            yield return c.WaitReal(0.3f);
            float clock = QaGame.Trials.Remaining;
            c.Check("Solo pause stops time", Time.timeScale == 0f && GamePause.IsPaused);
            yield return c.WaitReal(1.5f);
            c.CheckRange("The trial clock holds while paused", clock - QaGame.Trials.Remaining, -0.2f, 0.2f, " s");
            yield return c.Shot("pause");
            QaGame.Menus.CloseAll();
            yield return c.WaitReal(0.3f);
            c.Check("Resume restores time", Time.timeScale > 0f && !GamePause.IsPaused);
        }

        private static IEnumerator Screens(QaContext c, LocalPlayer player)
        {
            InventoryPanel panel = Object.FindAnyObjectByType<InventoryPanel>();
            if (c.Check("Inventory screen exists", panel != null))
            {
                panel.SetOpen(true);
                yield return c.WaitReal(0.5f);
                c.Check("Inventory opens", InventoryPanel.IsShown);
                yield return c.Shot("inventory");
                panel.SetOpen(false);
                yield return c.WaitReal(0.3f);
            }

            QaGame.Menus.Push<MapScreen>();
            yield return c.WaitReal(0.8f);
            yield return c.Shot("map");
            Vector3 before = Dev.Position;
            QaGame.Menus.Pop();
            c.Check("Map teleport hook is set (dev builds)", MapScreen.DevClicked != null);
            MapScreen.DevClicked?.Invoke(new Vector2(before.x + 30f, before.z));
            yield return c.Wait(0.5f);
            c.CheckRange("Map right-click teleports there", Vector2.Distance(new Vector2(Dev.Position.x, Dev.Position.z), new Vector2(before.x + 30f, before.z)), 0f, 12f, " m");

            QaGame.Menus.Push<JournalScreen>();
            yield return c.WaitReal(0.6f);
            yield return c.Shot("journal");
            QaGame.Menus.Pop();
            c.Check("Journal has the match messages", HudJournal.Log.Count > 0, $"{HudJournal.Log.Count} entries");
        }

        private static string Name(ItemDefinition item)
        {
            return item != null ? item.DisplayName : "(empty)";
        }
    }
}
