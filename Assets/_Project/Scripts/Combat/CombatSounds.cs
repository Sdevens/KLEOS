using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Swings, dodges, kicks and what the blade meets, through the sound bank (Audio/Sfx ids; the clips here are only
    /// the fallback if the bank has nothing).
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    public class CombatSounds : MonoBehaviour
    {
        [SerializeField] private AudioClip _swing;
        [SerializeField] private AudioClip _hit;
        [SerializeField] private AudioClip _blocked;
        [SerializeField] private AudioClip _parried;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

        private PlayerCombat _combat;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
        }

        private void OnEnable()
        {
            _combat.ActionStarted += PlaySwing;
            _combat.BladeConnected += PlayImpact;
        }

        private void OnDisable()
        {
            _combat.ActionStarted -= PlaySwing;
            _combat.BladeConnected -= PlayImpact;
        }

        private void PlaySwing()
        {
            if (_combat.Action == CombatAction.Dodging)
            {
                SurvivalGame.Audio.Sfx.Play("sfx_dodge", transform.position + Vector3.up);
                SurvivalGame.Effects.Fx.Puff(transform.position + Vector3.up * 0.1f, 4, new Color(0.86f, 0.78f, 0.64f, 0.5f), 0.5f, 0.35f, 0.3f);
                return;
            }

            if (_combat.Action == CombatAction.Attacking)
            {
                AttackDefinition attack = _combat.CurrentAttack;
                bool heavy = attack != null && (attack.BreaksBlock || attack.Reaction >= HitReaction.Stagger);
                string id = attack != null && attack.Name.Contains("Kick") ? "sfx_swing_light" : heavy ? "sfx_swing_heavy" : "sfx_swing_light";
                if (!SurvivalGame.Audio.Sfx.TryPlay(id, transform.position + Vector3.up, 0.8f) && _swing != null)
                {
                    AudioSource.PlayClipAtPoint(_swing, transform.position, _volume * 0.5f);
                }
            }
        }

        private void PlayImpact(HitOutcome outcome, Vector3 position)
        {
            // The look of the blow plays next to its sound (Effects/Fx, every computer).
            AttackDefinition blow = _combat.CurrentAttack;
            SurvivalGame.Effects.Fx.Impact(outcome, position, transform.position + Vector3.up,
                blow != null && (blow.BreaksBlock || blow.Reaction >= HitReaction.Stagger));

            AttackDefinition attack = _combat.CurrentAttack;
            bool kick = attack != null && attack.Name.Contains("Kick");
            bool heavy = attack != null && (attack.BreaksBlock || attack.Reaction >= HitReaction.Stagger);
            string id = outcome switch
            {
                HitOutcome.Blocked => "sfx_block",
                HitOutcome.Parried => "sfx_parry",
                HitOutcome.GuardBroken => "sfx_hit_heavy",
                _ => kick ? "sfx_kick" : heavy ? "sfx_hit_heavy" : "sfx_hit_flesh",
            };

            if (SurvivalGame.Audio.Sfx.TryPlay(id, position))
            {
                return;
            }

            AudioClip clip = outcome switch
            {
                HitOutcome.Blocked => _blocked,
                HitOutcome.Parried => _parried,
                _ => _hit,
            };

            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, position, _volume);
            }
        }
    }
}
