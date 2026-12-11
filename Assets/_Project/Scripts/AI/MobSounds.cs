using SurvivalGame.Combat;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// A mob's voice, swipe, hurt and death sounds and what its swipe hits, through the sound bank (the kind comes
    /// from the object's name: Spartoi, Hoplite, Harpy; the Minotaur has its own). The clips are only the fallback.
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
        private string _kind;
        private float _nextVoice;

        private void Awake()
        {
            _brain = GetComponent<MobBrain>();
            _melee = GetComponent<MobMelee>();
            string name = gameObject.name;
            _kind = name.Contains("Hoplite") ? "hoplite" : name.Contains("Harpy") ? "harpy" : name.Contains("Minotaur") ? "minotaur" : "spartoi";
            _nextVoice = Time.time + Random.Range(4f, 12f);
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
            if (_brain.State == MobState.Dead && _kind != "minotaur")
            {
                SurvivalGame.Audio.Sfx.Play(_kind == "harpy" ? "sfx_harpy_screech" : "sfx_spartoi_death", transform.position + Vector3.up, 1f, _kind == "hoplite" ? 0.8f : 1f);
            }
            else if (_brain.State == MobState.Stagger)
            {
                SurvivalGame.Audio.Sfx.Play(_kind == "harpy" ? "sfx_harpy_screech" : "sfx_spartoi_hurt", transform.position + Vector3.up, 0.8f);
            }
        }

        // The whoosh comes when the swipe starts, not when the wind-up does.
        private void Update()
        {
            if (_swingPending && _brain.StateTime >= _melee.Windup)
            {
                _swingPending = false;
                string id = _kind == "hoplite" || _kind == "minotaur" ? "sfx_hoplite_swing" : _kind == "harpy" ? "sfx_harpy_screech" : "sfx_spartoi_swing";
                if (!SurvivalGame.Audio.Sfx.TryPlay(id, transform.position + Vector3.up, 0.8f) && _swing != null)
                {
                    AudioSource.PlayClipAtPoint(_swing, transform.position, _volume * 0.5f);
                }
            }

            // Now and then a living Spartoi's bones rattle while it hunts.
            if (_kind == "spartoi" && Time.time >= _nextVoice)
            {
                _nextVoice = Time.time + Random.Range(5f, 12f);
                if (_brain.State == MobState.Chase || _brain.State == MobState.Idle)
                {
                    SurvivalGame.Audio.Sfx.Play("sfx_spartoi_rattle", transform.position + Vector3.up, 0.5f);
                }
            }
        }

        private void PlayImpact(HitOutcome outcome, Vector3 position)
        {
            SurvivalGame.Effects.Fx.Impact(outcome, position, transform.position + Vector3.up, _kind == "minotaur" || _kind == "hoplite");

            string id = outcome switch
            {
                HitOutcome.Blocked => "sfx_block",
                HitOutcome.Parried => "sfx_parry",
                _ => _kind == "minotaur" ? "sfx_hit_heavy" : "sfx_hit_flesh",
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
