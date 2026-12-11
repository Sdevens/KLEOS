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
            if (!SurvivalGame.Audio.Sfx.TryPlay("sfx_bow_release", transform.position + Vector3.up) && _shot != null)
            {
                AudioSource.PlayClipAtPoint(_shot, transform.position, _volume * 0.6f);
            }
        }

        private void PlayImpact(HitOutcome outcome, Vector3 position, bool isHeadshot)
        {
            if (outcome == HitOutcome.Ignored)
            {
                // Arrow into stone or wood: a little dust.
                SurvivalGame.Effects.Fx.Puff(position, 2, new Color(0.8f, 0.74f, 0.64f, 0.6f), 0.25f, 0.08f, 0.3f);
            }
            else
            {
                SurvivalGame.Effects.Fx.Impact(outcome, position, transform.position + Vector3.up, isHeadshot);
            }


            string id = outcome switch
            {
                HitOutcome.Blocked => "sfx_block",
                HitOutcome.Parried => "sfx_parry",
                HitOutcome.Ignored => "sfx_arrow_hit_stone",
                _ => "sfx_arrow_hit_flesh",
            };

            if (SurvivalGame.Audio.Sfx.TryPlay(id, position, isHeadshot ? 1f : 0.85f, isHeadshot ? 1.2f : 1f))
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
