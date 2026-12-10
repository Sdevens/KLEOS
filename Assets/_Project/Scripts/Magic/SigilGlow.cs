using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Equipped sigils glow on the character so others can read them: a small stone floats near the off hand for each
    /// spell slot, lit in its god's colour. Looks only; it follows the networked slot list on every computer.
    /// </summary>
    [RequireComponent(typeof(PlayerMagic))]
    public class SigilGlow : MonoBehaviour
    {
        private PlayerMagic _magic;
        private readonly Transform[] _stones = new Transform[PlayerMagic.SlotCount];
        private readonly Renderer[] _renderers = new Renderer[PlayerMagic.SlotCount];
        private readonly Light[] _lights = new Light[PlayerMagic.SlotCount];

        private void Awake()
        {
            _magic = GetComponent<PlayerMagic>();
        }

        private void Update()
        {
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

                if (_stones[i] == null)
                {
                    Build(i);
                }

                Color color = SpellBook.Get(god).Color;
                _stones[i].gameObject.SetActive(true);
                _renderers[i].material.color = color;
                _lights[i].color = color;

                // They hang in an arc at the left hip, bobbing a little.
                float bob = Mathf.Sin(Time.time * 2.2f + i) * 0.03f;
                _stones[i].localPosition = new Vector3(-0.42f, 0.95f + i * 0.17f + bob, 0.05f);
                _stones[i].localRotation = Quaternion.Euler(0f, Time.time * 60f + i * 90f, 0f);
            }
        }

        private void Build(int index)
        {
            GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(stone.GetComponent<Collider>());
            stone.name = "Sigil Glow " + index;
            stone.transform.SetParent(transform, false);
            stone.transform.localScale = new Vector3(0.12f, 0.15f, 0.04f);
            Renderer renderer = stone.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            renderer.material = new Material(shader);

            GameObject lightObject = new GameObject("Light");
            lightObject.transform.SetParent(stone.transform, false);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3f;
            light.intensity = 1.2f;

            _stones[index] = stone.transform;
            _renderers[index] = renderer;
            _lights[index] = light;
        }
    }
}
