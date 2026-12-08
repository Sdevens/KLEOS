using SurvivalGame.Combat;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Plays placeholder sounds for a mob's swipe and what it hits.
    /// </summary>
    [RequireComponent(typeof(MobBrain))]
    [RequireComponent(typeof(MobMelee))]
    public class MobSounds : MonoBehaviour
    {
        [SerializeField] private AudioClip _swing;
        [SerializeField] private AudioClip _hit;
        [SerializeField] private AudioClip _blocked;
        [SerializeField] private AudioClip _parried;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

        private MobBrain _brain;
        private MobMelee _melee;
        private bool _swingPending;

        private void Awake()
        {
            _brain = GetComponent<MobBrain>();
            _melee = GetComponent<MobMelee>();
        }

        private void OnEnable()
        {
            _brain.StateChanged += HandleStateChanged;
            _melee.Connected += PlayImpact;
        }

        private void OnDisable()
        {
            _brain.StateChanged -= HandleStateChanged;
            _melee.Connected -= PlayImpact;
        }

        private void HandleStateChanged()
        {
            _swingPending = _brain.State == MobState.Attack;
        }

        // The whoosh comes when the swipe starts, not when the wind-up does.
        private void Update()
        {
            if (_swingPending && _brain.StateTime >= _melee.Windup)
            {
                _swingPending = false;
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
