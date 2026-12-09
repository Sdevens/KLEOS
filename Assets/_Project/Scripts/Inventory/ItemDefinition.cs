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

        [Header("Consumables only")]
        [Tooltip("Health restored in total.")]
        [SerializeField, Min(0f)] private float _healAmount;
        [Tooltip("The health arrives evenly over this many seconds.")]
        [SerializeField, Min(0.1f)] private float _healDuration = 3f;

        public string DisplayName => _displayName;
        public string Description => _description;
        public Color Color => _color;
        public Sprite Icon => _icon;
        public GameObject Model => _model;
        public ItemType Type => _type;
        public int MaxStack => _maxStack;
        public WeaponType WeaponType => _weaponType;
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
                case WeaponType.Sword:
                    return slot == LoadoutSlots.MeleeA || slot == LoadoutSlots.MeleeB;
                case WeaponType.Bow:
                    return slot == LoadoutSlots.Ranged;
                default:
                    return false;
            }
        }
    }
}
