using SurvivalGame.Combat;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// One kind of item. Each item in the game is an asset made from this, so new items need
    /// no new code. Remember to add new ones to the Item Database.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Item", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string _displayName = "Item";
        [Tooltip("Optional shorter name for the small item squares (hotbar, pouch), when the full name is too long to fit.")]
        [SerializeField] private string _shortName;
        [Tooltip("Shown in the inventory and on the pickup prompt.")]
        [SerializeField, TextArea] private string _description;
        [Tooltip("The item's colour, used for its name.")]
        [SerializeField] private Color _color = Color.white;
        [SerializeField] private Sprite _icon;
        [Tooltip("What it looks like lying on the ground or in the hand. Looks only, no colliders.")]
        [SerializeField] private GameObject _model;
        [SerializeField] private ItemType _type = ItemType.Material;
        [Tooltip("Most of this item in one loadout slot (heals). The pouch has no limit.")]
        [SerializeField, Min(1)] private int _maxStack = 20;

        [Header("Weapons only")]
        [SerializeField] private WeaponType _weaponType = WeaponType.None;
        [Tooltip("The weapon's stats and moveset. Melee weapons need one; the bow does not.")]
        [SerializeField] private MeleeWeapon _meleeWeapon;

        [Header("Armor only")]
        [SerializeField] private ArmorSlot _armorSlot = ArmorSlot.None;
        [Tooltip("Fraction of damage taken that this piece removes. 0.1 is 10%.")]
        [SerializeField, Range(0f, 0.9f)] private float _damageReduction;
        [Tooltip("Gray-box model worn on the body. Looks only.")]
        [SerializeField] private WeaponShapePart[] _wornShape;

        [Header("Sharpening (blade weapons)")]
        [Tooltip("What this becomes when sharpened at the crafting panel. Leave empty if it can't be sharpened.")]
        [SerializeField] private ItemDefinition _sharpenedVersion;
        [Tooltip("Multiplies the damage this weapon deals. Sharpened weapons use 1.1.")]
        [SerializeField, Min(0.1f)] private float _damageMultiplier = 1f;

        [Header("Sigils only")]
        [SerializeField] private SurvivalGame.Magic.God _god;
        [SerializeField] private SurvivalGame.Magic.SigilClass _sigilClass;

        [Header("Consumables only")]
        [Tooltip("Health restored in total.")]
        [SerializeField, Min(0f)] private float _healAmount;
        [Tooltip("The health arrives evenly over this many seconds.")]
        [SerializeField, Min(0.1f)] private float _healDuration = 3f;

        public string DisplayName => _displayName;

        /// <summary>The name on small item squares: the short name if one is set, else the full name.</summary>
        public string ShortName => string.IsNullOrEmpty(_shortName) ? _displayName : _shortName;
        public string Description => _description;
        public Color Color => _color;
        public Sprite Icon => _icon;
        public GameObject Model => _model;
        public ItemType Type => _type;
        public int MaxStack => _maxStack;
        public WeaponType WeaponType => _weaponType;
        public MeleeWeapon MeleeWeapon => _meleeWeapon;
        public ArmorSlot ArmorSlot => _armorSlot;
        public float DamageReduction => _damageReduction;
        public WeaponShapePart[] WornShape => _wornShape;
        /// <summary>Average height of the worn shape, so a pickup can be centred on its anchor.</summary>
        public float WornShapeCenterY()
        {
            if (_wornShape == null || _wornShape.Length == 0)
            {
                return 0f;
            }

            float total = 0f;
            foreach (WeaponShapePart part in _wornShape)
            {
                total += part.Position.y;
            }

            return total / _wornShape.Length;
        }

        public bool IsArmor => _type == ItemType.Armor && _armorSlot != ArmorSlot.None;
        public ItemDefinition SharpenedVersion => _sharpenedVersion;
        public float DamageMultiplier => _damageMultiplier;
        public bool IsSigil => _type == ItemType.Sigil && _god != SurvivalGame.Magic.God.None;
        public SurvivalGame.Magic.God God => _god;
        public SurvivalGame.Magic.SigilClass SigilClass => _sigilClass;
        public float HealAmount => _healAmount;
        public float HealDuration => _healDuration;

        /// <summary>
        /// Whether this can go in the quick loadout at all. Materials and ammo live only in the
        /// pouch, and the wood axe has no slot because every player always has it.
        /// </summary>
        public bool CanBeEquipped => (_type == ItemType.Weapon && _weaponType != WeaponType.Axe &&
            _weaponType != WeaponType.None) || _type == ItemType.Consumable;

        /// <summary>Whether this item may sit in the given loadout slot.</summary>
        public bool FitsLoadoutSlot(int slot)
        {
            if (_type == ItemType.Consumable)
            {
                return slot == LoadoutSlots.HealA || slot == LoadoutSlots.HealB;
            }

            if (_type != ItemType.Weapon)
            {
                return false;
            }

            switch (_weaponType)
            {
                case WeaponType.Bow:
                    return slot == LoadoutSlots.Ranged;
                default:
                    // Every melee weapon but the axe goes in slot 1 or 2.
                    return _weaponType.IsLoadoutMelee() && (slot == LoadoutSlots.MeleeA || slot == LoadoutSlots.MeleeB);
            }
        }
    }
}
