using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// What every character wears: a weapon belt with a pouch, a Greek-style tunic and a cloak that
    /// streams out behind when running, plus any armor put on from the inventory (helmet, chest
    /// piece, leg armor and boots). Putting a piece on plays a quick fitting animation. Everything is
    /// gray-box shapes. Looks only, and works for other players too.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(WeaponMotion))]
    [RequireComponent(typeof(FightStance))]
    public class PlayerAttire : MonoBehaviour
    {
        private static readonly Color Cream = new Color(0.92f, 0.87f, 0.72f);
        private static readonly Color Trim = new Color(0.15f, 0.32f, 0.58f);
        private static readonly Color Leather = new Color(0.27f, 0.17f, 0.1f);
        private static readonly Color Gold = new Color(0.85f, 0.68f, 0.2f);
        private static readonly Color Crimson = new Color(0.55f, 0.1f, 0.14f);

        private static readonly ArmorSlot[] Slots = { ArmorSlot.Helmet, ArmorSlot.Chest, ArmorSlot.Legs, ArmorSlot.Boots };

        // One piece of armor on the body: what is shown, its model(s), and its fitting animation.
        private class Worn
        {
            public ItemDefinition Item;
            public readonly List<Transform> Models = new List<Transform>();
            public float FitStart = float.NegativeInfinity;
            public Vector3 From;

            // Armor is drawn for a taller, slimmer body; this squeezes each piece onto the chunky one.
            public Vector3 BasePosition;
            public Vector3 BaseScale = Vector3.one;
        }

        [Header("Cloak")]
        [Tooltip("How far the cloak streams back at a full run, in degrees.")]
        [SerializeField, Range(0f, 80f)] private float _cloakRunAngle = 35f;
        [SerializeField, Min(0.01f)] private float _cloakSmoothTime = 0.15f;

        [Header("Putting armor on")]
        [Tooltip("How long the fitting animation takes, in seconds.")]
        [SerializeField, Min(0.1f)] private float _fitTime = 0.5f;
        [Tooltip("How far a piece starts away from its place, in meters.")]
        [SerializeField, Min(0f)] private float _fitDistance = 0.7f;
        [Tooltip("How much bigger it starts, so it seems to snap on.")]
        [SerializeField, Min(0f)] private float _fitPop = 0.25f;

        private readonly Worn[] _worn = new Worn[Slots.Length];

        private PlayerInventory _inventory;
        private PlayerController _controller;
        private WeaponMotion _motion;
        private FightStance _stance;
        private Transform _model;
        private Transform _staticRoot;
        private Transform _armorRoot;
        private Transform _cloak;
        private float _cloakAngle;
        private float _cloakVelocity;
        private bool _hasSeenArmor;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _controller = GetComponent<PlayerController>();
            _motion = GetComponent<WeaponMotion>();
            _stance = GetComponent<FightStance>();
            _model = transform.Find("Model");
            if (_model == null)
            {
                enabled = false;
                return;
            }

            for (int i = 0; i < _worn.Length; i++)
            {
                _worn[i] = new Worn();
            }

            // Everything below sits on the torso, so it turns with the stance and squashes when crouching.
            Transform pivot = _stance.Pivot;
            _staticRoot = new GameObject("Attire").transform;
            _staticRoot.SetParent(pivot, false);
            _armorRoot = new GameObject("Armor").transform;
            _armorRoot.SetParent(pivot, false);

            BuildTunic();
            BuildBelt();
            BuildCloak();
        }

        // Everything below is drawn for the chunky body: legs 0 to 0.45 m, a barrel torso from 0.45 to 1.2 m
        // (about 0.95 m wide, widest at 0.83 m) and a head above it. The player's color is the torso.
        private void BuildTunic()
        {
            // A short skirt (the robe's hem) from the belt down with a blue border; the stubby legs show below it.
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.66f, 0f), new Vector3(1.04f, 0.16f, 1.04f), Cream);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.51f, 0f), new Vector3(1.06f, 0.02f, 1.06f), Trim);

            // A sash across the chest, like a draped chiton.
            Part(PrimitiveType.Cube, new Vector3(0f, 1.0f, 0.4f), new Vector3(0.16f, 0.62f, 0.1f), Cream,
                Quaternion.Euler(-12f, 0f, 38f));
        }

        private void BuildBelt()
        {
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(1.0f, 0.04f, 1.0f), Leather);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.8f, 0.5f), new Vector3(0.14f, 0.11f, 0.04f), Gold);

            // The pouch hangs on the back left of the belt, facing outward.
            Vector3 position = new Vector3(-0.3f, 0.7f, -0.38f);
            Quaternion facing = Quaternion.LookRotation(new Vector3(position.x, 0f, position.z));
            Part(PrimitiveType.Cube, position, new Vector3(0.24f, 0.24f, 0.14f), Leather, facing);
            Part(PrimitiveType.Cube, position + new Vector3(0f, 0.1f, 0f) + facing * Vector3.forward * 0.02f,
                new Vector3(0.26f, 0.07f, 0.16f), Gold, facing);
        }

        private void BuildCloak()
        {
            // The cloak hangs from the shoulders and swings about its top edge.
            _cloak = new GameObject("Cloak").transform;
            _cloak.SetParent(_staticRoot, false);
            _cloak.localPosition = new Vector3(0f, 1.14f, -0.3f);
            WeaponModelBuilder.CreatePart(PrimitiveType.Cube, _cloak, new Vector3(0f, -0.38f, -0.03f), Quaternion.identity,
                new Vector3(0.75f, 0.78f, 0.06f), Crimson);

            // A gold clasp at the shoulder.
            Part(PrimitiveType.Sphere, new Vector3(0.3f, 1.08f, 0.26f), Vector3.one * 0.12f, Gold);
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
            Vector3 squash = new Vector3(1f, _controller.StandingFraction, 1f);
            _staticRoot.localScale = squash;
            _armorRoot.localScale = squash;

            float target = _cloakRunAngle * _motion.Run;
            _cloakAngle = Mathf.SmoothDamp(_cloakAngle, target, ref _cloakVelocity, _cloakSmoothTime);
            _cloak.localRotation = Quaternion.Euler(_cloakAngle, 0f, 0f);

            bool dressed = false;
            for (int i = 0; i < Slots.Length; i++)
            {
                dressed |= UpdateSlot(Slots[i], _worn[i]);
            }

            // Whatever was already worn when this character appeared just shows; only new pieces animate.
            _hasSeenArmor = true;
            if (dressed)
            {
                _stance.PlayDress(_fitTime);
            }
        }

        // Shows or removes a piece of armor when what is worn changes, and slides a new one into place.
        // Returns true when a piece was just put on.
        private bool UpdateSlot(ArmorSlot slot, Worn worn)
        {
            ItemDefinition item = _inventory.GetWorn(slot);
            bool justPutOn = false;
            if (item != worn.Item)
            {
                worn.Item = item;
                foreach (Transform model in worn.Models)
                {
                    Destroy(model.gameObject);
                }

                worn.Models.Clear();
                if (item != null)
                {
                    BuildArmor(slot, item, worn);
                    if (_hasSeenArmor)
                    {
                        worn.FitStart = Time.time;
                        worn.From = GetFitDirection(slot) * _fitDistance;
                        justPutOn = true;
                    }
                    else
                    {
                        worn.FitStart = float.NegativeInfinity;
                    }
                }
            }

            if (worn.Models.Count > 0)
            {
                ApplyFit(worn);
            }

            return justPutOn;
        }

        // Armor pieces are authored for the old tall body. Each kind is shrunk and moved onto the chunky one:
        // helmets onto the big round head, chest pieces onto the barrel torso, legs and boots onto the stubby legs.
        private void BuildArmor(ArmorSlot slot, ItemDefinition item, Worn worn)
        {
            worn.BasePosition = Vector3.zero;
            worn.BaseScale = Vector3.one;

            if (slot == ArmorSlot.Legs || slot == ArmorSlot.Boots)
            {
                // One copy on each leg, so the armor swings and steps with it. Pieces are drawn for the right leg.
                worn.Models.Add(BuildOnLeg(item, _stance.GetLeg(true), 1f));
                worn.Models.Add(BuildOnLeg(item, _stance.GetLeg(false), -1f));
                worn.BaseScale = new Vector3(1.4f, 0.64f, 1.4f);
            }
            else if (slot == ArmorSlot.Helmet)
            {
                // The cap was drawn around y = 1.85 for a head about 0.55 m wide; the new head is 0.72 m wide.
                Transform head = _stance.Rig.Head;
                worn.Models.Add(WeaponModelBuilder.BuildItem(item, head != null ? head : _armorRoot));
                float scale = _controller.HeadSize / 0.97f;
                worn.BaseScale = Vector3.one * scale;
                worn.BasePosition = new Vector3(0f, 0.04f - 1.85f * scale, 0f);
            }
            else
            {
                worn.Models.Add(WeaponModelBuilder.BuildItem(item, _armorRoot));
                worn.BaseScale = new Vector3(0.93f, 0.9f, 0.93f);
                worn.BasePosition = new Vector3(0f, -0.32f, 0f);
            }

            foreach (Transform model in worn.Models)
            {
                model.localPosition = worn.BasePosition;
                model.localScale = worn.BaseScale;
            }
        }

        private static Transform BuildOnLeg(ItemDefinition item, Transform leg, float side)
        {
            Transform root = new GameObject(item.DisplayName + " Model").transform;
            root.SetParent(leg, false);
            foreach (WeaponShapePart part in item.WornShape)
            {
                Vector3 position = part.Position;
                position.x *= side;
                Vector3 euler = part.Euler;
                euler.y *= side;
                euler.z *= side;
                WeaponModelBuilder.CreatePart(part.Shape, root, position, Quaternion.Euler(euler),
                    part.Scale == Vector3.zero ? Vector3.one * 0.1f : part.Scale, part.Color);
            }

            return root;
        }

        // Helmets come down from above, chest pieces in from the front, leg pieces and boots up from below.
        private static Vector3 GetFitDirection(ArmorSlot slot)
        {
            switch (slot)
            {
                case ArmorSlot.Helmet:
                    return Vector3.up;
                case ArmorSlot.Chest:
                    return new Vector3(0f, 0.3f, 1f).normalized;
                default:
                    return Vector3.down;
            }
        }

        private void ApplyFit(Worn worn)
        {
            float t = Mathf.Clamp01((Time.time - worn.FitStart) / _fitTime);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            Vector3 offset = worn.From * (1f - eased);
            float scale = 1f + _fitPop * (1f - eased);
            foreach (Transform model in worn.Models)
            {
                model.localPosition = worn.BasePosition + offset;
                model.localScale = worn.BaseScale * scale;
            }
        }
    }
}
