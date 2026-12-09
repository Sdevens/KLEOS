using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Times a weapon switch on every computer: first the old weapon is stowed, then the new one
    /// is drawn. A switch takes about 0.4 to 0.6 seconds depending on the weapon's size (set on
    /// each weapon). A new weapon can be chosen at any moment, even mid-switch (the animation then
    /// starts over from whatever is shown), but while it runs the player can't swing or block.
    /// Being hit does not interrupt it: nothing here listens to combat.
    /// </summary>
    [RequireComponent(typeof(PlayerHotbar))]
    public class WeaponSwitcher : MonoBehaviour
    {
        /// <summary>What was in the hands at one moment.</summary>
        public struct Loadout
        {
            public MeleeWeapon Weapon;
            public ItemDefinition Main;
            public ItemDefinition Off;
            public int MainSlot;
            public int OffSlot;

            public bool IsSame(Loadout other)
            {
                return Main == other.Main && Off == other.Off && MainSlot == other.MainSlot &&
                    OffSlot == other.OffSlot;
            }
        }

        [Tooltip("Share of a switch spent putting the old weapon away. The rest is drawing the new one.")]
        [SerializeField, Range(0f, 1f)] private float _stowShare = 0.4f;
        [Tooltip("Drawing the bow or a heal takes this long, in seconds.")]
        [SerializeField, Min(0f)] private float _otherSwitchTime = 0.4f;
        [Tooltip("Slot changes this soon after spawning are setting up, not switching, in seconds.")]
        [SerializeField, Min(0f)] private float _settleTime = 0.6f;

        private PlayerHotbar _hotbar;
        private Loadout _current;
        private Loadout _from;
        private bool _hasCurrent;
        private float _startTime;
        private float _stowEnd;
        private float _end;
        private float _enabledTime;

        /// <summary>What was in the hands before the current switch started.</summary>
        public Loadout From => _from;

        /// <summary>What is in the hands now (or being drawn).</summary>
        public Loadout To => _current;

        public bool IsSwitching => Time.time < _end;

        public SwitchPhase Phase => !IsSwitching ? SwitchPhase.None : Time.time < _stowEnd ? SwitchPhase.Stow : SwitchPhase.Draw;

        /// <summary>Progress through the current phase, from 0 to 1.</summary>
        public float PhaseProgress
        {
            get
            {
                switch (Phase)
                {
                    case SwitchPhase.Stow:
                        return Mathf.InverseLerp(_startTime, _stowEnd, Time.time);
                    case SwitchPhase.Draw:
                        return Mathf.InverseLerp(_stowEnd, _end, Time.time);
                    default:
                        return 1f;
                }
            }
        }

        /// <summary>What the hands show right now: the old weapon while stowing, the new one otherwise.</summary>
        public Loadout Displayed => Phase == SwitchPhase.Stow ? _from : _current;

        private void Awake()
        {
            _hotbar = GetComponent<PlayerHotbar>();
        }

        private void OnEnable()
        {
            _enabledTime = Time.time;
            _hotbar.Changed += HandleChanged;
        }

        private void OnDisable()
        {
            _hotbar.Changed -= HandleChanged;
        }

        /// <summary>True while a weapon is still being drawn, so it can't be used yet.</summary>
        public bool BlocksUse(float tolerance)
        {
            return Time.time < _end - tolerance;
        }

        private void HandleChanged()
        {
            Loadout now = new Loadout
            {
                Weapon = _hotbar.CurrentMelee,
                Main = _hotbar.MainHandItem,
                Off = _hotbar.OffHandItem,
                MainSlot = _hotbar.MainSlot,
                OffSlot = _hotbar.OffSlot,
            };

            if (!_hasCurrent || now.IsSame(_current))
            {
                _current = now;
                _hasCurrent = true;
                return;
            }

            bool isSettling = Time.time - _enabledTime < _settleTime;

            // Choosing again mid-switch stows whatever is shown right now.
            _from = IsSwitching ? Displayed : _current;
            _current = now;
            if (isSettling)
            {
                _end = 0f;
                return;
            }

            float stow = _from.Weapon != null ? _from.Weapon.SwitchTime * _stowShare : 0f;
            float drawTime = now.Weapon != null ? now.Weapon.SwitchTime : _otherSwitchTime;
            _startTime = Time.time;
            _stowEnd = _startTime + stow;
            _end = _stowEnd + drawTime * (1f - _stowShare);
        }
    }
}
