using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Equipped sigils float behind the character so everyone can read them: carved stones in an arc behind the
    /// shoulders, lit in their god's colour. The chosen spell rises above the head; choosing another (R) swaps them
    /// with a short spin and flash. Blessings (passive sigils) are round and always stay behind. Looks only; it
    /// follows the networked slots and chosen slot on every computer.
    /// </summary>
    [RequireComponent(typeof(PlayerMagic))]
    public class SigilGlow : MonoBehaviour
    {
        [Tooltip("How quickly the stones glide to their places.")]
        [SerializeField, Min(0.5f)] private float _glide = 7f;
        [Tooltip("How far behind the back the arc floats (meters).")]
        [SerializeField, Min(0.1f)] private float _behind = 0.5f;
        [Tooltip("Height above the top of the head for the chosen spell (meters).")]
        [SerializeField, Min(0f)] private float _overHead = 0.35f;
        [Tooltip("Seconds of the swap spin when the chosen spell changes.")]
        [SerializeField, Min(0.05f)] private float _swapSeconds = 0.45f;

        private PlayerMagic _magic;
        private PlayerController _controller;
        private readonly Transform[] _stones = new Transform[PlayerMagic.SlotCount];
        private readonly Renderer[] _renderers = new Renderer[PlayerMagic.SlotCount];
        private readonly Light[] _lights = new Light[PlayerMagic.SlotCount];
        private readonly God[] _shownGod = new God[PlayerMagic.SlotCount];
        private readonly float[] _swapAt = new float[PlayerMagic.SlotCount];
        private int _lastChosen = -1;

        private void Awake()
        {
            _magic = GetComponent<PlayerMagic>();
            _controller = GetComponent<PlayerController>();
            for (int i = 0; i < _swapAt.Length; i++)
            {
                _swapAt[i] = -10f;
            }
        }

        private void Update()
        {
            float height = _controller != null ? _controller.Height : 1.8f;
            int chosen = _magic.ShownSlot;
            if (chosen < 0 || chosen >= PlayerMagic.SlotCount || !_magic.IsCastable(chosen))
            {
                chosen = -1;
            }

            // A new choice: both the stone going down and the one coming up spin.
            if (chosen != _lastChosen)
            {
                if (_lastChosen >= 0)
                {
                    _swapAt[_lastChosen] = Time.time;
                }

                if (chosen >= 0)
                {
                    _swapAt[chosen] = Time.time;
                }

                _lastChosen = chosen;
            }

            // Those behind the back share an arc, spread evenly.
            int behind = 0;
            for (int i = 0; i < PlayerMagic.SlotCount; i++)
            {
                if (_magic.GetGod(i) != God.None && i != chosen)
                {
                    behind++;
                }
            }

            int place = 0;
            float blend = 1f - Mathf.Exp(-_glide * Time.deltaTime);
            for (int i = 0; i < PlayerMagic.SlotCount; i++)
            {
                God god = _magic.GetGod(i);
                if (god == God.None)
                {
                    if (_stones[i] != null)
                    {
                        _stones[i].gameObject.SetActive(false);
                    }

                    continue;
                }

                bool passive = SpellBook.IsPassive(god);
                if (_stones[i] == null || _shownGod[i] != god)
                {
                    Build(i, god, passive);
                }

                Transform stone = _stones[i];
                bool fresh = !stone.gameObject.activeSelf;
                stone.gameObject.SetActive(true);

                Vector3 target;
                float bob = Mathf.Sin(Time.time * 2.2f + i * 1.7f) * 0.04f;
                if (i == chosen)
                {
                    target = new Vector3(0f, height + _overHead + bob, 0f);
                }
                else
                {
                    // Spread from left to right behind the shoulders, the middle one a little higher.
                    float t = behind > 1 ? place / (float)(behind - 1) - 0.5f : 0f;
                    target = new Vector3(t * 0.75f, height * 0.78f + (0.5f - Mathf.Abs(t)) * 0.16f + bob, -_behind);
                    place++;
                }

                stone.localPosition = fresh ? target : Vector3.Lerp(stone.localPosition, target, blend);

                // Slow turn; a fast spin and a flash of light while swapping.
                float swap = Mathf.Clamp01((Time.time - _swapAt[i]) / _swapSeconds);
                float spin = swap < 1f ? (1f - swap) * 900f : 60f;
                stone.localRotation = Quaternion.Euler(0f, (Time.time * spin + i * 120f) % 360f, 0f);
                float pop = swap < 1f ? 1f + Mathf.Sin(swap * Mathf.PI) * 0.45f : 1f;
                float size = i == chosen ? 1.15f : 1f;
                stone.localScale = BaseScale(passive) * size * pop;
                _lights[i].intensity = (i == chosen ? 0.6f : 0.25f) + (swap < 1f ? (1f - swap) * 2f : 0f);
            }
        }

        private static Vector3 BaseScale(bool passive)
        {
            return passive ? new Vector3(0.13f, 0.13f, 0.13f) : new Vector3(0.14f, 0.18f, 0.05f);
        }

        private void Build(int index, God god, bool passive)
        {
            if (_stones[index] != null)
            {
                Destroy(_stones[index].gameObject);
            }

            GameObject stone = SurvivalGame.World.Primitives.Create(passive ? PrimitiveType.Sphere : PrimitiveType.Cube);
            Destroy(stone.GetComponent<Collider>());
            stone.name = "Sigil Glow " + index;
            stone.transform.SetParent(transform, false);
            stone.SetActive(false);
            Renderer renderer = stone.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Color color = SpellBook.Get(god).Color;
            renderer.material = new Material(shader) { color = color };
            if (renderer.material.HasProperty("_BaseColor"))
            {
                renderer.material.SetColor("_BaseColor", color);
            }

            GameObject lightObject = new GameObject("Light");
            lightObject.transform.SetParent(stone.transform, false);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 1.6f;
            light.color = color;
            light.shadows = LightShadows.None;

            _stones[index] = stone.transform;
            _renderers[index] = renderer;
            _lights[index] = light;
            _shownGod[index] = god;
        }
    }
}
