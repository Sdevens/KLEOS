using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Characters
{
    /// <summary>
    /// The character's whole look: a bean built from <see cref="BeanRig"/>, dressed by <see cref="BeanOutfit"/> and moved
    /// by the one <see cref="BeanAnimator"/>. This component is the only door between the visuals and the rest of the game.
    /// Gameplay (movement, hit checks, combat timing, networking, inventory, bots) never reads a visual transform to decide
    /// anything, and the visuals only read gameplay state; nothing flows back.
    /// <para>
    /// <b>What the visuals read</b> (every computer, so other players and bots look right): the body's real movement
    /// (<c>transform</c>), <see cref="PlayerController"/> (crouch height, grounded), <see cref="PlayerCombat"/> (action, attack
    /// timing, hit reaction, dodge), <see cref="Health"/> (dead), <see cref="WeaponVisuals"/> (where each hand's grip is, the bow),
    /// <see cref="PlayerInventory"/> (armor worn), <c>PlayerHitTarget.WasHit</c> (hit, block, parry), <c>PlayerMagic.CastPose</c>
    /// (casting), <c>PlayerTraversal</c> (ladder, mantle, vault via <see cref="BeanAnimator.SetTraversal"/>).
    /// </para>
    /// <para>
    /// <b>What other code may use</b>: <see cref="SetColor"/> (seat colour), <see cref="HeadTop"/> (hats, labels),
    /// <see cref="GetShoulder"/> and <see cref="GetHand"/> (where the arms are), <see cref="PlayWork"/> (the bow-over of
    /// crafting), <see cref="IntroLift"/> (the match intro lifts the body), <see cref="FlashRenderers"/> (hit flash), and the
    /// gait read-outs on <see cref="Animator"/> (speed, gait, stride phase, airborne: footsteps use them).
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(90)]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerIdentity))]
    public class CharacterVisuals : MonoBehaviour
    {
        private static readonly ArmorSlot[] Slots = { ArmorSlot.Helmet, ArmorSlot.Chest, ArmorSlot.Legs, ArmorSlot.Boots };

        [Tooltip("The colour until the seat colour is known.")]
        [SerializeField] private Color _defaultColor = new Color(0.20f, 0.45f, 0.95f);

        private BeanRig _rig;
        private BeanOutfit _outfit;
        private BeanAnimator _animator;
        private PlayerInventory _inventory;
        private Color _color;

        /// <summary>The one animation driver. Also reads out the gait (speed, stride phase) for sounds.</summary>
        public BeanAnimator Animator
        {
            get
            {
                Build();
                return _animator;
            }
        }

        public BeanRig Rig
        {
            get
            {
                Build();
                return _rig;
            }
        }

        /// <summary>The top of the head: a hat or a label sits here. Follows squash and stretch.</summary>
        public Transform HeadTop => Rig.HeadTop;

        /// <summary>The body's hip joint: everything hangs from it.</summary>
        public Transform Hips => Rig.Hips;

        /// <summary>The shoulder joint of one arm (0 left, 1 right); the arm points from here to the hand.</summary>
        public Transform GetShoulder(int side) => Rig.Arms[side];

        /// <summary>The hand of one arm (0 left, 1 right): where that hand is this frame (it holds the weapon).</summary>
        public Transform GetHand(int side) => Rig.Hands[side];

        /// <summary>Everything that flashes when the character is hit.</summary>
        public System.Collections.Generic.IReadOnlyList<Renderer> FlashRenderers => Rig.SkinRenderers;

        /// <summary>The player's colour.</summary>
        public Color Color => _color;

        /// <summary>
        /// Looks only: lifts the body this far above the character (the match intro lowers everyone onto their spawn on a
        /// golden thread). Zero the rest of the time.
        /// </summary>
        public float IntroLift { get; set; }

        /// <summary>Visual only: a bow over the work (crafting), for this long in seconds.</summary>
        public void PlayWork(float seconds)
        {
            Build();
            _animator.PlayWork(seconds);
        }

        /// <summary>Paints the bean in the player's colour (the tunic trim and the cape follow).</summary>
        public void SetColor(Color color)
        {
            Build();
            _color = color;
            _rig.SetColor(color);
            _outfit.SetSeatColor(color);
        }

        private void Awake()
        {
            Build();
        }

        /// <summary>QA: every part of the bean hangs from the hips and nothing is broken or missing.</summary>
        public bool IsAssembled
        {
            get
            {
                if (Rig == null || _rig.Hips == null || _rig.Body == null)
                {
                    return false;
                }

                for (int side = 0; side < 2; side++)
                {
                    foreach (Transform part in new[] { _rig.Legs[side], _rig.Ankles[side], _rig.Arms[side], _rig.Hands[side],
                                 _rig.Eyes[side], _rig.Pupils[side] })
                    {
                        if (part == null || !part.IsChildOf(_rig.Hips) || float.IsNaN(part.position.x) || float.IsNaN(part.position.y))
                        {
                            return false;
                        }
                    }
                }

                return _rig.Mouth.IsChildOf(_rig.Body) && _rig.HeadTop.IsChildOf(_rig.Body);
            }
        }

        /// <summary>QA: no old proxy body, mannequin or second animator is left on the character.</summary>
        public bool HasOnlyTheBean =>
            transform.Find("Model/Body") == null && transform.Find("Model/Body Pivot") == null &&
            transform.Find("Model/Legs") == null && GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 0 &&
            GetComponents<BeanAnimator>().Length == 1;

        // Safe to call more than once; other scripts may ask before this one wakes up.
        private void Build()
        {
            if (_rig != null)
            {
                return;
            }

            Transform model = transform.Find("Model");
            if (model == null)
            {
                model = transform;
            }

            _inventory = GetComponent<PlayerInventory>();
            _color = _defaultColor;
            _rig = BeanRig.Build(model, _color);
            _outfit = new BeanOutfit(_rig, _color);

            HitFlash flash = GetComponent<HitFlash>();
            if (flash != null)
            {
                flash.SetRenderers(_rig.SkinRenderers);
            }

            _animator = GetComponent<BeanAnimator>();
            if (_animator == null)
            {
                _animator = gameObject.AddComponent<BeanAnimator>();
            }

            _animator.Init(this, _rig, _outfit, model);
            if (GetComponent<SurvivalGame.Audio.FootstepAudio>() == null)
            {
                gameObject.AddComponent<SurvivalGame.Audio.FootstepAudio>();
            }
        }

        // Whatever is worn shows at once; there is no put-on animation.
        private void LateUpdate()
        {
            if (_outfit == null || _inventory == null || !_inventory.IsSpawned)
            {
                return;
            }

            foreach (ArmorSlot slot in Slots)
            {
                _outfit.Show(slot, _inventory.GetWorn(slot));
            }
        }
    }
}
