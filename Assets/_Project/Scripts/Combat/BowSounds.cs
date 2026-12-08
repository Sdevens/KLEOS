using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Plays placeholder sounds for shots and arrow hits.
    /// </summary>
    [RequireComponent(typeof(PlayerBow))]
    public class BowSounds : MonoBehaviour
    {
        [SerializeField] private AudioClip _shot;
        [SerializeField] private AudioClip _hit;
        [SerializeField] private AudioClip _blocked;
        [SerializeField] private AudioClip _parried;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.7f;

        private PlayerBow _bow;

        private void Awake()
        {
            _bow = GetComponent<PlayerBow>();
        }

        private void OnEnable()
        {
            _bow.Fired += PlayShot;
            _bow.ArrowHit += PlayImpact;
        }

        private void OnDisable()
        {
            _bow.Fired -= PlayShot;
            _bow.ArrowHit -= PlayImpact;
        }

        private void PlayShot()
        {
            AudioSource.PlayClipAtPoint(_shot, transform.position, _volume * 0.6f);
        }

        private void PlayImpact(HitOutcome outcome, Vector3 position, bool isHeadshot)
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
