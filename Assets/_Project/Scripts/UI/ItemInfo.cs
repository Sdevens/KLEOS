using System.Text;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Writes the item card in the inventory's details column (rich text): what the item is for, stat bars for
    /// weapons (damage, speed, reach, block, heavy, mobility) measured against every other weapon in the game, its
    /// strengths and weaknesses, whether and with what it can be dual wielded, and how it compares with what is
    /// equipped now (green is better, red is worse).
    /// </summary>
    public static class ItemInfo
    {
        private const string Gold = "#E8B84A";
        private const string Dim = "#8F887A";
        private const string Up = "#74D07E";
        private const string Down = "#E26A5C";
        private const int BarCells = 10;

        private struct Stats
        {
            public float Damage;
            public float Speed;
            public float Reach;
            public float Block;
            public float Heavy;
            public float Mobility;
        }

        private static ItemDatabase _rangesFor;
        private static Stats _min;
        private static Stats _max;

        /// <summary>The card for an item, with comparisons against what this inventory has equipped.</summary>
        public static string Describe(ItemDefinition item, PlayerInventory inventory, BowWeapon bow, bool isEquipped)
        {
            StringBuilder text = new StringBuilder();
            if (!string.IsNullOrEmpty(item.Description))
            {
                text.Append(item.Description).Append('\n');
            }

            if (item.Type == ItemType.Weapon && item.MeleeWeapon != null && item.WeaponType != WeaponType.Axe)
            {
                DescribeMelee(text, item, inventory, isEquipped);
            }
            else if (item.Type == ItemType.Weapon && item.WeaponType == WeaponType.Bow)
            {
                DescribeBow(text, bow);
            }
            else if (item.WeaponType == WeaponType.Axe && item.MeleeWeapon != null)
            {
                AppendTraits(text, item.MeleeWeapon);
            }
            else if (item.IsArmor)
            {
                DescribeArmor(text, item, inventory, isEquipped);
            }
            else if (item.Type == ItemType.Consumable && item.HealAmount > 0f)
            {
                text.Append($"\nHeals <b>{item.HealAmount:0}</b> health over {item.HealDuration:0} s. Goes in slot 4 or 5.\n");
            }

            return text.ToString().TrimEnd('\n');
        }

        // ---------- Melee ----------

        private static void DescribeMelee(StringBuilder text, ItemDefinition item, PlayerInventory inventory, bool isEquipped)
        {
            MeleeWeapon weapon = item.MeleeWeapon;
            EnsureRanges(inventory != null ? inventory.Database : null);
            Stats stats = Measure(item);

            if (!string.IsNullOrEmpty(weapon.Playstyle))
            {
                text.Append($"\n<i><color={Gold}>{weapon.Playstyle}</color></i>\n");
            }

            // The weapon to compare with: the other melee weapon equipped (not this one).
            ItemDefinition other = null;
            if (inventory != null && !isEquipped)
            {
                ItemDefinition a = inventory.GetItem(LoadoutSlots.MeleeA);
                ItemDefinition b = inventory.GetItem(LoadoutSlots.MeleeB);
                other = a != null && a.MeleeWeapon != null ? a : b != null && b.MeleeWeapon != null ? b : null;
            }

            bool compare = other != null && other != item;
            Stats theirs = compare ? Measure(other) : default;
            text.Append('\n');
            Bar(text, "Damage", stats.Damage, _min.Damage, _max.Damage, $"{stats.Damage:0.#}/hit",
                compare ? stats.Damage - theirs.Damage : 0f, "0.#");
            Bar(text, "Speed", stats.Speed, _min.Speed, _max.Speed, $"{stats.Speed:0.0}/s",
                compare ? stats.Speed - theirs.Speed : 0f, "0.0'/s'");
            Bar(text, "Reach", stats.Reach, _min.Reach, _max.Reach, $"{stats.Reach:0.0} m",
                compare ? stats.Reach - theirs.Reach : 0f, "0.0' m'");
            Bar(text, "Block", stats.Block, _min.Block, _max.Block, $"{stats.Block * 100f:0}%",
                compare ? (stats.Block - theirs.Block) * 100f : 0f, "0'%'");
            Bar(text, "Heavy", stats.Heavy, _min.Heavy, _max.Heavy, $"{stats.Heavy:0}",
                compare ? stats.Heavy - theirs.Heavy : 0f, "0");
            Bar(text, "Mobility", stats.Mobility, _min.Mobility, _max.Mobility, $"{stats.Mobility * 100f:0}%",
                compare ? (stats.Mobility - theirs.Mobility) * 100f : 0f, "0'%'");
            if (compare)
            {
                text.Append($"<size=12><color={Dim}>compared with your {other.DisplayName}</color></size>\n");
            }

            AppendTraits(text, weapon);
            AppendPairing(text, item, inventory);
        }

        private static void AppendTraits(StringBuilder text, MeleeWeapon weapon)
        {
            if (!string.IsNullOrEmpty(weapon.Strengths))
            {
                text.Append('\n');
                foreach (string line in weapon.Strengths.Split('\n'))
                {
                    if (line.Trim().Length > 0)
                    {
                        text.Append($"<color={Up}>+</color> {line.Trim()}\n");
                    }
                }
            }

            if (!string.IsNullOrEmpty(weapon.Weaknesses))
            {
                foreach (string line in weapon.Weaknesses.Split('\n'))
                {
                    if (line.Trim().Length > 0)
                    {
                        text.Append($"<color={Down}>-</color> {line.Trim()}\n");
                    }
                }
            }
        }

        private static void AppendPairing(StringBuilder text, ItemDefinition item, PlayerInventory inventory)
        {
            WeaponType type = item.WeaponType;
            text.Append('\n');
            if (type.CanDualWield())
            {
                text.Append($"<color={Gold}><b>DUAL WIELD:</b></color> pairs with a Dagger or a Short Sword. " +
                    "Put both in slots 1 and 2 to wield them together.");
                ItemDefinition a = inventory != null ? inventory.GetItem(LoadoutSlots.MeleeA) : null;
                ItemDefinition b = inventory != null ? inventory.GetItem(LoadoutSlots.MeleeB) : null;
                if (a != null && b != null && WeaponTypeRules.IsValidPair(a.WeaponType, b.WeaponType))
                {
                    text.Append($" <color={Up}>Your slots 1 and 2 are a pair now.</color>");
                }

                text.Append('\n');
            }
            else if (type.IsTwoHanded())
            {
                text.Append($"<color={Dim}>Two-handed: can't be dual wielded.</color>\n");
            }
            else
            {
                text.Append($"<color={Dim}>One-handed, but too heavy to dual wield.</color>\n");
            }
        }

        private static Stats Measure(ItemDefinition item)
        {
            MeleeWeapon weapon = item.MeleeWeapon;
            return new Stats
            {
                Damage = weapon.AverageLightDamage * item.DamageMultiplier,
                Speed = weapon.LightAttacksPerSecond,
                Reach = weapon.BladeLength,
                Block = weapon.BlockReduction,
                Heavy = weapon.GetAttack(weapon.HeavyId).Damage * item.DamageMultiplier,
                Mobility = weapon.MoveSpeed,
            };
        }

        // The bars are measured against every weapon in the game, so a full bar means the best there is.
        private static void EnsureRanges(ItemDatabase database)
        {
            if (database == null || database == _rangesFor)
            {
                return;
            }

            _rangesFor = database;
            bool first = true;
            foreach (ItemDefinition item in database.Items)
            {
                if (item == null || item.Type != ItemType.Weapon || item.MeleeWeapon == null ||
                    !item.WeaponType.IsLoadoutMelee())
                {
                    continue;
                }

                Stats s = Measure(item);
                if (first)
                {
                    _min = s;
                    _max = s;
                    first = false;
                    continue;
                }

                _min.Damage = Mathf.Min(_min.Damage, s.Damage);
                _max.Damage = Mathf.Max(_max.Damage, s.Damage);
                _min.Speed = Mathf.Min(_min.Speed, s.Speed);
                _max.Speed = Mathf.Max(_max.Speed, s.Speed);
                _min.Reach = Mathf.Min(_min.Reach, s.Reach);
                _max.Reach = Mathf.Max(_max.Reach, s.Reach);
                _min.Block = Mathf.Min(_min.Block, s.Block);
                _max.Block = Mathf.Max(_max.Block, s.Block);
                _min.Heavy = Mathf.Min(_min.Heavy, s.Heavy);
                _max.Heavy = Mathf.Max(_max.Heavy, s.Heavy);
                _min.Mobility = Mathf.Min(_min.Mobility, s.Mobility);
                _max.Mobility = Mathf.Max(_max.Mobility, s.Mobility);
            }
        }

        private static void Bar(StringBuilder text, string name, float value, float min, float max, string shown,
            float difference, string format)
        {
            // Never empty: the weakest weapon still shows a sliver.
            float share = max > min ? Mathf.Clamp01((value - min) / (max - min)) : 1f;
            int cells = Mathf.Clamp(Mathf.RoundToInt(1f + share * (BarCells - 1)), 1, BarCells);
            // The bar comes first, so the bars line up in a column whatever the names' widths.
            text.Append($"<color={Gold}>{new string('■', cells)}</color>");
            text.Append($"<color=#3A3630>{new string('■', BarCells - cells)}</color>  {name} <color={Dim}>{shown}</color>");
            if (Mathf.Abs(difference) >= 0.05f)
            {
                string sign = difference > 0f ? "+" : string.Empty;
                text.Append($"  <color={(difference > 0f ? Up : Down)}>{(difference > 0f ? "▲" : "▼")}{sign}" +
                    $"{difference.ToString(format)}</color>");
            }

            text.Append('\n');
        }

        // ---------- Bow, armor ----------

        private static void DescribeBow(StringBuilder text, BowWeapon bow)
        {
            text.Append($"\n<i><color={Gold}>Draw, aim, release. Hold right mouse to aim; crouch to steady it.</color></i>\n\n");
            if (bow != null)
            {
                text.Append($"<color={Dim}>Damage</color>  {bow.MinDamage:0} to {bow.MaxDamage:0}, by how far it is drawn\n");
                text.Append($"<color={Dim}>Headshot</color>  x{bow.HeadshotMultiplier:0.#}\n");
                text.Append($"<color={Dim}>Full draw</color>  {bow.DrawTime:0.0} s\n");
            }

            text.Append($"\n<color={Up}>+</color> Hits from far away\n");
            text.Append($"<color={Up}>+</color> Headshots hurt a lot\n");
            text.Append($"<color={Down}>-</color> Needs arrows (craft: Wood + Feather)\n");
            text.Append($"<color={Down}>-</color> Can't be drawn with an enemy right in front of you: it bashes instead\n");
            text.Append($"\n<color={Dim}>Goes in slot 3 (long range).</color>\n");
        }

        private static void DescribeArmor(StringBuilder text, ItemDefinition item, PlayerInventory inventory, bool isEquipped)
        {
            text.Append($"\nStops <b>{item.DamageReduction * 100f:0}%</b> of the damage you take ({item.ArmorSlot}).\n");
            ItemDefinition worn = inventory != null ? inventory.GetWorn(item.ArmorSlot) : null;
            if (isEquipped)
            {
                return;
            }

            if (worn == null)
            {
                text.Append($"<color={Up}>Nothing worn there: +{item.DamageReduction * 100f:0}% protection.</color>\n");
            }
            else if (worn != item)
            {
                float difference = (item.DamageReduction - worn.DamageReduction) * 100f;
                string color = difference >= 0f ? Up : Down;
                text.Append($"<color={color}>{(difference >= 0f ? "+" : string.Empty)}{difference:0}% compared with your {worn.DisplayName}.</color>\n");
            }
        }
    }
}
