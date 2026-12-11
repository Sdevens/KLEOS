using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The quick "swoosh into the pouch" effect when something is picked up: a small copy of the
    /// item flies from where it lay to the player's chest, curving up and shrinking away.
    /// Looks only, made on every screen and gone in a fraction of a second.
    /// </summary>
    public class PouchSwoosh : MonoBehaviour
    {
        private const float Duration = 0.3f;
        private const float StartScale = 0.8f;
        private const float ArcHeight = 0.5f;
        private const float ChestHeight = 1.1f;

        private Transform _target;
        private Vector3 _from;
        private float _age;

        /// <summary>Starts the effect. The target is followed, so it still lands if they keep running.</summary>
        public static void Play(ItemDefinition item, Vector3 from, Transform target)
        {
            SurvivalGame.Audio.Sfx.Play("sfx_pickup", from, 0.8f);
            GameObject effect = new GameObject("Pouch swoosh");
            effect.transform.position = from;
            if (item.Model != null)
            {
                GameObject model = Instantiate(item.Model, effect.transform);
                model.transform.localPosition = Vector3.zero;
            }

            PouchSwoosh swoosh = effect.AddComponent<PouchSwoosh>();
            swoosh._target = target;
            swoosh._from = from;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_target == null || _age >= Duration)
            {
                Destroy(gameObject);
                return;
            }

            // Starts slowly and speeds up, like being sucked in.
            float t = _age / Duration;
            float eased = t * t;
            Vector3 to = _target.position + Vector3.up * ChestHeight;
            transform.position = Vector3.Lerp(_from, to, eased) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * ArcHeight);
            transform.localScale = Vector3.one * (StartScale * (1f - eased));
            transform.Rotate(0f, 720f * Time.deltaTime, 0f);
        }
    }
}
