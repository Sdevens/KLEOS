using System;
using UnityEngine;

namespace SurvivalGame.Placeholders
{
    /// <summary>
    /// Marks a stand-in look that a final model can replace. If <c>Resources/Replace/Models/&lt;id&gt;</c> exists, it is
    /// placed under this object (same position, rotation and scale as the stand-in's frame, then <see cref="_scale"/>)
    /// and the stand-in's renderers are hidden. Colliders, scripts and everything gameplay reads stay as they are, so a
    /// replacement can never change how the game plays. Looks only, every computer.
    /// </summary>
    public class ModelSlot : MonoBehaviour
    {
        [SerializeField] private string _id;
        [SerializeField] private float _scale = 1f;

        /// <summary>Raised when a replacement is placed (the character code uses it to feed an Animator).</summary>
        public static event Action<ModelSlot, GameObject> Replaced;

        public string Id => _id;
        public GameObject Replacement { get; private set; }

        /// <summary>Adds a slot to a code-built stand-in and swaps it at once if a replacement exists.</summary>
        public static ModelSlot AddTo(GameObject standIn, string id, float scale = 1f)
        {
            ModelSlot slot = standIn.GetComponent<ModelSlot>();
            if (slot == null)
            {
                slot = standIn.AddComponent<ModelSlot>();
            }

            slot._id = id;
            slot._scale = scale;
            slot.Apply();
            return slot;
        }

        private void Start()
        {
            Apply();
        }

        private void Apply()
        {
            if (Replacement != null || string.IsNullOrEmpty(_id))
            {
                return;
            }

            GameObject prefab = Replaceable.Model(_id);
            if (prefab == null)
            {
                return;
            }

            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            Replacement = Instantiate(prefab, transform, false);
            Replacement.name = prefab.name + " (final)";
            Replacement.transform.localScale *= _scale;
            foreach (Collider collider in Replacement.GetComponentsInChildren<Collider>(true))
            {
                // Gameplay shapes belong to the stand-in.
                Destroy(collider);
            }

            Replaced?.Invoke(this, Replacement);
        }
    }
}
