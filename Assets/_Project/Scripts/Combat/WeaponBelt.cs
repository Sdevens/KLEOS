using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Shows the weapons a character is not holding, each in the right holster: daggers in sheaths
    /// and swords in scabbards at the hips, angled down and back; the axe through a loop at the back of the belt;
    /// spear, staff and bow across the back. Slot 1's weapon sits on the right, slot 2's on the left (mirrored).
    /// Stowed models are drawn smaller than in the hand so they fit the slim body. A weapon being drawn or
    /// stowed travels between its holster and the hand (see <see cref="PlayerVisuals"/>), and
    /// appears here again once it is away. Looks only, and works for other players too.
    /// </summary>
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(WeaponSwitcher))]
    [RequireComponent(typeof(PlayerController))]
    public class WeaponBelt : MonoBehaviour
    {
        private static readonly Color Leather = new Color(0.27f, 0.17f, 0.1f);
        private static readonly Color Wood = new Color(0.45f, 0.3f, 0.16f);
        private static readonly Color String = new Color(0.85f, 0.8f, 0.7f);

        // The slots that can show a stowed weapon: the two melee slots, the bow and the axe.
        private const int TrackedSlots = 6;

        [Tooltip("Where the bow rests when stowed, relative to the feet. It hangs on the back.")]
        [SerializeField] private Vector3 _bowPosition = new Vector3(0f, 1.15f, -0.32f);
        [SerializeField] private Vector3 _bowAngles = new Vector3(0f, 0f, 22f);

        [Tooltip("Stowed blades and the axe are drawn this much smaller than in the hand (the hand model is enlarged " +
            "for reach), so they fit the body.")]
        [SerializeField, Range(0.4f, 1f)] private float _stowedScale = 0.72f;
        [Tooltip("The same for the spear and staff on the back.")]
        [SerializeField, Range(0.4f, 1f)] private float _stowedPoleScale = 0.8f;

        private readonly ItemDefinition[] _shownItems = new ItemDefinition[TrackedSlots];
        private readonly Transform[] _models = new Transform[TrackedSlots];
        private readonly Transform[] _holsters = new Transform[TrackedSlots];
        private readonly SwordPose[] _poses = new SwordPose[TrackedSlots];
        private readonly bool[] _usesPose = new bool[TrackedSlots];

        private PlayerHotbar _hotbar;
        private PlayerInventory _inventory;
        private WeaponSwitcher _switcher;
        private PlayerController _controller;
        private Transform _parent;

        /// <summary>
        /// Where a weapon sits when stowed in a slot. Slot 2's side is the mirror of slot 1's. This
        /// is also where it is drawn from and put back to.
        /// </summary>
        public static SwordPose GetHolsterPose(MeleeWeapon weapon, int slot)
        {
            return slot == LoadoutSlots.MeleeB ? weapon.HolsterPose.Mirrored() : weapon.HolsterPose;
        }

        private void Awake()
        {
            _hotbar = GetComponent<PlayerHotbar>();
            _inventory = GetComponent<PlayerInventory>();
            _switcher = GetComponent<WeaponSwitcher>();
            _controller = GetComponent<PlayerController>();
            _parent = transform.Find("Model");
        }

        private void LateUpdate()
        {
            if (_parent == null || _hotbar == null || !_hotbar.IsSpawned)
            {
                return;
            }

            ShowSlot(LoadoutSlots.MeleeA);
            ShowSlot(LoadoutSlots.MeleeB);
            ShowSlot(LoadoutSlots.Ranged);
            ShowSlot(_inventory.AxeSlot);
        }

        private void ShowSlot(int slot)
        {
            ItemDefinition item = _hotbar.GetWeaponInSlot(slot);
            if (item != _shownItems[slot])
            {
                _shownItems[slot] = item;
                Rebuild(slot, item);
            }

            if (_models[slot] == null)
            {
                return;
            }

            // Hidden while it is in the hands or on its way to or from them.
            WeaponSwitcher.Loadout hands = _switcher.Phase == SwitchPhase.Stow ? _switcher.From : _switcher.To;
            bool isHidden = hands.MainSlot == slot || hands.OffSlot == slot;
            _models[slot].gameObject.SetActive(!isHidden);
            if (_holsters[slot] != null)
            {
                _holsters[slot].gameObject.SetActive(true);
            }

            if (_usesPose[slot])
            {
                Place(_models[slot], _poses[slot]);
                Place(_holsters[slot], _poses[slot]);
            }
        }

        // Crouching lowers everything with the body.
        private void Place(Transform piece, SwordPose pose)
        {
            Vector3 position = pose.HandPosition;
            position.y *= _controller.HeightFraction;
            piece.SetLocalPositionAndRotation(position, Quaternion.Euler(pose.BladeAngles));
        }

        private void Rebuild(int slot, ItemDefinition item)
        {
            if (_models[slot] != null)
            {
                Destroy(_models[slot].gameObject);
            }

            if (_holsters[slot] != null)
            {
                Destroy(_holsters[slot].gameObject);
            }

            _models[slot] = null;
            _holsters[slot] = null;
            _usesPose[slot] = false;
            if (item == null || item.Type != ItemType.Weapon)
            {
                return;
            }

            if (item.WeaponType == WeaponType.Bow)
            {
                _models[slot] = BuildBow();
                return;
            }

            if (item.MeleeWeapon == null)
            {
                return;
            }

            _poses[slot] = GetHolsterPose(item.MeleeWeapon, slot);
            _usesPose[slot] = true;
            _models[slot] = WeaponModelBuilder.BuildWeapon(item.MeleeWeapon, _parent, null);
            _holsters[slot] = BuildHolster(item.WeaponType, item.MeleeWeapon);

            // Smaller than the in-hand model, holster and all, so a stowed weapon sits at the hip or across the back
            // instead of reaching the ground.
            bool isPole = item.WeaponType == WeaponType.Spear || item.WeaponType == WeaponType.Staff;
            float scale = (isPole ? _stowedPoleScale : _stowedScale) * item.MeleeWeapon.VisualScale;
            _models[slot].localScale = Vector3.one * scale;
            _holsters[slot].localScale = Vector3.one * scale;
        }

        // The sheath, scabbard or loop that holds the weapon. It stays when the weapon is drawn.
        private Transform BuildHolster(WeaponType type, MeleeWeapon weapon)
        {
            Transform root = new GameObject(type + " Holster").transform;
            root.SetParent(_parent, false);
            float length = weapon.BladeLength;

            switch (type)
            {
                case WeaponType.Dagger:
                    Add(root, PrimitiveType.Cube, new Vector3(0f, 0f, length * 0.4f),
                        new Vector3(0.085f, 0.07f, length * 0.9f), Leather);
                    break;
                case WeaponType.ShortSword:
                case WeaponType.Sword:
                    Add(root, PrimitiveType.Cube, new Vector3(0f, 0f, length * 0.5f),
                        new Vector3(0.11f, 0.06f, length * 0.95f), Leather);
                    break;
                default:
                    // Axe, spear and staff hang from a small loop.
                    Add(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.05f), new Vector3(0.12f, 0.1f, 0.14f),
                        Leather);
                    break;
            }

            return root;
        }

        // A simple stand-in for the bow on the back: two limbs and a string.
        private Transform BuildBow()
        {
            Transform root = new GameObject("Bow Stowed").transform;
            root.SetParent(_parent, false);
            root.SetLocalPositionAndRotation(_bowPosition, Quaternion.Euler(_bowAngles));
            Add(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.07f, 0.26f, 0.07f), Leather);
            Add(root, PrimitiveType.Cube, new Vector3(0f, 0.3f, -0.05f), new Vector3(0.05f, 0.4f, 0.05f), Wood,
                Quaternion.Euler(-14f, 0f, 0f));
            Add(root, PrimitiveType.Cube, new Vector3(0f, -0.3f, -0.05f), new Vector3(0.05f, 0.4f, 0.05f), Wood,
                Quaternion.Euler(14f, 0f, 0f));
            Add(root, PrimitiveType.Cube, new Vector3(0f, 0f, -0.2f), new Vector3(0.012f, 1.0f, 0.012f), String);
            return root;
        }

        private static void Add(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
        {
            Add(parent, shape, position, scale, color, Quaternion.identity);
        }

        private static void Add(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale, Color color,
            Quaternion rotation)
        {
            WeaponModelBuilder.CreatePart(shape, parent, position, rotation, scale, color);
        }
    }
}
