using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// What every character wears: a weapon belt with a pouch, a Greek-style tunic and a cloak that
    /// streams out behind when running, plus any armor put on from the inventory (helmet and chest
    /// piece). Everything is gray-box shapes. Looks only, and works for other players too.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(WeaponMotion))]
    public class PlayerAttire : MonoBehaviour
    {
        private static readonly Color Cream = new Color(0.92f, 0.87f, 0.72f);
        private static readonly Color Trim = new Color(0.15f, 0.32f, 0.58f);
        private static readonly Color Leather = new Color(0.27f, 0.17f, 0.1f);
        private static readonly Color Gold = new Color(0.85f, 0.68f, 0.2f);
        private static readonly Color Crimson = new Color(0.55f, 0.1f, 0.14f);

        [Header("Cloak")]
        [Tooltip("How far the cloak streams back at a full run, in degrees.")]
        [SerializeField, Range(0f, 80f)] private float _cloakRunAngle = 35f;
        [SerializeField, Min(0.01f)] private float _cloakSmoothTime = 0.15f;

        private PlayerInventory _inventory;
        private PlayerController _controller;
        private WeaponMotion _motion;
        private Transform _model;
        private Transform _staticRoot;
        private Transform _armorRoot;
        private Transform _cloak;
        private ItemDefinition _shownHelmet;
        private ItemDefinition _shownChest;
        private Transform _helmetModel;
        private Transform _chestModel;
        private float _cloakAngle;
        private float _cloakVelocity;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _controller = GetComponent<PlayerController>();
            _motion = GetComponent<WeaponMotion>();
            _model = transform.Find("Model");
            if (_model == null)
            {
                enabled = false;
                return;
            }

            // Everything below squashes with the body when crouching.
            _staticRoot = new GameObject("Attire").transform;
            _staticRoot.SetParent(_model, false);
            _armorRoot = new GameObject("Armor").transform;
            _armorRoot.SetParent(_model, false);

            BuildTunic();
            BuildBelt();
            BuildCloak();
        }

        private void BuildTunic()
        {
            // A short skirt from the belt to the knees, with a blue border.
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.63f, 0f), new Vector3(1.1f, 0.3f, 1.1f), Cream);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.34f, 0f), new Vector3(1.12f, 0.025f, 1.12f), Trim);
        }

        private void BuildBelt()
        {
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(1.06f, 0.04f, 1.06f), Leather);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.95f, 0.53f), new Vector3(0.12f, 0.1f, 0.03f), Gold);

            // The pouch hangs on the back left of the belt, facing outward.
            Vector3 position = new Vector3(-0.3f, 0.86f, -0.42f);
            Quaternion facing = Quaternion.LookRotation(new Vector3(position.x, 0f, position.z));
            Part(PrimitiveType.Cube, position, new Vector3(0.22f, 0.22f, 0.12f), Leather, facing);
            Part(PrimitiveType.Cube, position + new Vector3(0f, 0.09f, 0f) + facing * Vector3.forward * 0.02f,
                new Vector3(0.24f, 0.06f, 0.14f), Gold, facing);
        }

        private void BuildCloak()
        {
            // The cloak hangs from the shoulders and swings about its top edge.
            _cloak = new GameObject("Cloak").transform;
            _cloak.SetParent(_staticRoot, false);
            _cloak.localPosition = new Vector3(0f, 1.65f, -0.44f);
            WeaponModelBuilder.CreatePart(PrimitiveType.Cube, _cloak, new Vector3(0f, -0.6f, -0.03f), Quaternion.identity,
                new Vector3(0.85f, 1.2f, 0.05f), Crimson);

            // A gold clasp at the shoulder.
            Part(PrimitiveType.Sphere, new Vector3(0.32f, 1.62f, 0.38f), Vector3.one * 0.1f, Gold);
        }

        private void Part(PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
        {
            Part(shape, position, scale, color, Quaternion.identity);
        }

        private void Part(PrimitiveType shape, Vector3 position, Vector3 scale, Color color, Quaternion rotation)
        {
            WeaponModelBuilder.CreatePart(shape, _staticRoot, position, rotation, scale, color);
        }

        private void LateUpdate()
        {
            if (_model == null || !_inventory.IsSpawned)
            {
                return;
            }

            // Everything sits on the body, so crouching squashes it the same way.
            Vector3 squash = new Vector3(1f, _controller.HeightFraction, 1f);
            _staticRoot.localScale = squash;
            _armorRoot.localScale = squash;

            float target = _cloakRunAngle * _motion.Run;
            _cloakAngle = Mathf.SmoothDamp(_cloakAngle, target, ref _cloakVelocity, _cloakSmoothTime);
            _cloak.localRotation = Quaternion.Euler(_cloakAngle, 0f, 0f);

            ShowArmor(_inventory.Helmet, ref _shownHelmet, ref _helmetModel);
            ShowArmor(_inventory.Chest, ref _shownChest, ref _chestModel);
        }

        // Shows or removes a piece of armor when what is worn changes.
        private void ShowArmor(ItemDefinition item, ref ItemDefinition shown, ref Transform model)
        {
            if (item == shown)
            {
                return;
            }

            shown = item;
            if (model != null)
            {
                Destroy(model.gameObject);
            }

            model = item != null ? WeaponModelBuilder.BuildItem(item, _armorRoot) : null;
        }
    }
}
