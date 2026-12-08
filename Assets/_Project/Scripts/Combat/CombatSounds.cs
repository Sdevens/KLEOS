using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Plays placeholder sounds for swings and hits.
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
            if (_combat.Action == CombatAction.Attacking)
            {
                AudioSource.PlayClipAtPoint(_swing, transform.position, _volume * 0.5f);
            }
        }

        private void PlayImpact(HitOutcome outcome, Vector3 position)
        {
            AudioClip clip = outcome switch
            {
                HitOutcome.Blocked => _blocked,
                HitOutcome.Parried => _parried,
                _ => _hit,
            };

            AudioSource.PlayClipAtPoint(clip, position, _volume);
        }
    }
}
