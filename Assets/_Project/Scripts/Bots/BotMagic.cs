using SurvivalGame.Combat;
using SurvivalGame.Magic;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// How a bot uses sigils: it equips what it finds, then in a fight picks the spell that suits the distance and
    /// presses the same R and T buttons a person would (<see cref="PlayerControls.CastSpell"/>). Flames up close,
    /// vines then flames, sun bolts from afar, lightning in mid range and a blink to get away when hurt.
    /// Called by <see cref="BotBrain"/> on the host.
    /// </summary>
    [RequireComponent(typeof(BotBrain))]
    public class BotMagic : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float _decideEvery = 0.25f;
        [SerializeField] private LayerMask _sightMask = ~0;

        private PlayerMagic _magic;
        private PlayerControls _controls;
        private PlayerController _controller;
        private Health _health;
        private float _nextDecide;
        private bool _holding;
        private float _lastVines;

        private void Awake()
        {
            _magic = GetComponent<PlayerMagic>();
            _controls = GetComponent<PlayerControls>();
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
        }

        /// <summary>Equips any sigil in the pouch into a free slot (a duplicate god is skipped).</summary>
        public void Equip()
        {
            if (_magic == null || !_magic.IsSpawned || !_magic.IsServer)
            {
                return;
            }

            var inventory = _magic.Inventory;
            for (int i = 0; i < inventory.PouchCount; i++)
            {
                var item = inventory.Database.Get(inventory.GetPouchStack(i).ItemId);
                if (item != null && item.IsSigil && _magic.FindSlot(item.God) < 0 && _magic.FindSlot(God.None) >= 0)
                {
                    _magic.ServerEquip(item);
                    return;
                }
            }
        }

        public void Stop()
        {
            if (_holding)
            {
                _holding = false;
                _controls.CastSpell.Hold(false);
            }
        }

        /// <summary>Every frame: the enemy being fought (or null) and whether the bot is running away.</summary>
        public void Tick(HitTarget enemy, bool retreating)
        {
            if (_magic == null || !_magic.IsSpawned || _health.IsDead)
            {
                Stop();
                return;
            }

            if (enemy == null || enemy.Health == null || enemy.Health.IsDead || !Health.DamageEnabled)
            {
                Stop();
                return;
            }

            Vector3 origin = transform.position + Vector3.up * 1.3f;
            Vector3 center = enemy.LatestPosition + Vector3.up * (enemy.Height * 0.5f);
            _magic.BotAimPoint = center;

            // Keep holding the beam we picked; the choice is only remade a few times a second.
            if (_holding)
            {
                int held = _magic.SelectedSlot;
                float range = SpellBook.Get(_magic.GetGod(held)).Range;
                if ((center - origin).magnitude > range || !HasSight(origin, center, enemy))
                {
                    Stop();
                }
            }

            if (Time.time < _nextDecide)
            {
                return;
            }

            _nextDecide = Time.time + _decideEvery;
            float distance = Vector3.Distance(origin, center);
            bool sight = HasSight(origin, center, enemy);

            // Hurt and running: blink away from the enemy.
            int hermes = _magic.FindSlot(God.Hermes);
            if (retreating && hermes >= 0 && distance < 9f && _magic.Ichor >= 22f && _magic.GetCooldownLeft(hermes) <= 0f)
            {
                Cast(hermes);
                return;
            }

            if (!sight)
            {
                Stop();
                return;
            }

            // Vines first from range, then fire to burn them: the combo.
            int demeter = _magic.FindSlot(God.Demeter);
            int hephaestus = _magic.FindSlot(God.Hephaestus);
            if (demeter >= 0 && distance > 3f && distance < 24f && Time.time - _lastVines > 7f &&
                _magic.Ichor >= 30f && _magic.GetCooldownLeft(demeter) <= 0f)
            {
                _lastVines = Time.time;
                Cast(demeter);
                return;
            }

            // Close-range tacticals: the wave, the war cry, the shield.
            if (TryTactical(God.Poseidon, distance < 10f) || TryTactical(God.Ares, distance < 5f) ||
                TryTactical(God.Athena, distance < 3.5f))
            {
                return;
            }

            int zeus = _magic.FindSlot(God.Zeus);
            int hades = _magic.FindSlot(God.Hades);
            if (hephaestus >= 0 && distance < 9f && _magic.Ichor > 10f)
            {
                Hold(hephaestus);
            }
            else if (hades >= 0 && distance < 13f && _magic.Ichor > 10f)
            {
                Hold(hades);
            }
            else if (zeus >= 0 && distance < 28f && _magic.Ichor > 10f)
            {
                Hold(zeus);
            }
            else
            {
                Stop();
                if (distance > 4f && distance < 60f && !TryTactical(God.Artemis, distance > 6f))
                {
                    TryTactical(God.Apollo, true);
                }
            }
        }

        // Casts a tap spell if it is equipped, affordable, off cooldown and `when` holds.
        private bool TryTactical(God god, bool when)
        {
            int slot = _magic.FindSlot(god);
            if (!when || slot < 0 || _magic.Ichor < SpellBook.Get(god).Cost || _magic.GetCooldownLeft(slot) > 0f)
            {
                return false;
            }

            Cast(slot);
            return true;
        }

        private void Cast(int slot)
        {
            Stop();
            _magic.Select(slot);
            _controls.CastSpell.Tap();
        }

        private void Hold(int slot)
        {
            _magic.Select(slot);
            _holding = true;
            _controls.CastSpell.Hold(true);
        }

        private bool HasSight(Vector3 from, Vector3 to, HitTarget enemy)
        {
            return !Physics.Linecast(from, to, out RaycastHit hit, _sightMask, QueryTriggerInteraction.Ignore) ||
                hit.collider.transform.IsChildOf(transform) || hit.collider.transform.IsChildOf(enemy.transform);
        }
    }
}
