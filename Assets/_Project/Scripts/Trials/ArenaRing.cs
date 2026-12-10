using SurvivalGame.Inventory;
using SurvivalGame.UI;
using UnityEngine;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// Draws Trial 3's closing ring on every computer: a curtain of the gods' fire round the colosseum floor that
    /// shrinks when the trial drags on, and a glowing line on the sand. It also tells the person at this screen
    /// when the ring starts to close and when they are outside it. The host does the damage
    /// (<see cref="TrialManager"/>); this is only the look and the warnings. Added by the trial manager.
    /// </summary>
    public class ArenaRing : MonoBehaviour
    {
        private const int Segments = 96;

        [SerializeField, Min(1f)] private float _curtainHeight = 18f;
        [SerializeField] private Color _color = new Color(1f, 0.45f, 0.12f, 0.5f);
        [Tooltip("The arena floor height the ring stands on.")]
        [SerializeField] private float _floorY = 0f;
        [Tooltip("Seconds before the ring starts to close that everyone is warned.")]
        [SerializeField, Min(0f)] private float _warnBefore = 30f;

        private TrialManager _trials;
        private GameObject _curtain;
        private LineRenderer _line;
        private Material _material;
        private bool _wasClosing;
        private bool _warned;
        private float _nextOutsideWarning;

        private void Awake()
        {
            _trials = GetComponent<TrialManager>();
        }

        private void OnDestroy()
        {
            if (_curtain != null)
            {
                Destroy(_curtain);
            }

            if (_material != null)
            {
                Destroy(_material);
            }
        }

        private void Update()
        {
            bool closing = _trials != null && _trials.ArenaClosing;
            float shrinksIn = _trials != null ? _trials.ArenaShrinksIn : 0f;
            bool soon = shrinksIn > 0f && shrinksIn <= _warnBefore;

            if (_trials == null || _trials.Phase != TrialPhase.Trial3)
            {
                _warned = false;
            }
            else if (soon && !_warned)
            {
                _warned = true;
                HudMessages.Announce("The arena will close", $"In {Mathf.CeilToInt(shrinksIn)} seconds the gods' fire closes in. Stay near the middle.", HudTone.Danger, 3.5f);
            }

            if (closing && !_wasClosing)
            {
                HudMessages.Announce("The arena is closing", "Stay inside the ring of fire", HudTone.Danger, 3.5f);
            }

            _wasClosing = closing;
            if (!closing && !soon)
            {
                if (_curtain != null)
                {
                    _curtain.SetActive(false);
                }

                return;
            }

            if (_curtain == null)
            {
                Build();
            }

            _curtain.SetActive(true);
            float radius = _trials.ArenaRadius;

            // Before it closes the ring only flickers at the arena's edge, as a warning.
            float alpha = closing ? 1f : 0.35f + 0.25f * Mathf.Sin(Time.time * 4f);
            _material.color = new Color(_color.r, _color.g, _color.b, _color.a * alpha);
            _curtain.transform.position = new Vector3(0f, _floorY, 0f);
            _curtain.transform.localScale = new Vector3(radius, _curtainHeight, radius);
            for (int i = 0; i < Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                _line.SetPosition(i, new Vector3(Mathf.Sin(a) * radius, _floorY + 0.15f, Mathf.Cos(a) * radius));
            }

            PlayerInventory local = PlayerInventory.Local;
            if (closing && local != null && _trials.IsOutsideArena(local.transform.position) && Time.unscaledTime >= _nextOutsideWarning)
            {
                _nextOutsideWarning = Time.unscaledTime + 3f;
                HudMessages.Notify("Outside the ring: the gods' fire burns you!", HudTone.Danger);
            }
        }

        private void Build()
        {
            _material = new Material(Shader.Find("Sprites/Default"));
            _curtain = new GameObject("Arena Ring");
            MeshFilter filter = _curtain.AddComponent<MeshFilter>();
            MeshRenderer renderer = _curtain.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            filter.sharedMesh = CurtainMesh();

            GameObject lineObject = new GameObject("Ring Line");
            lineObject.transform.SetParent(_curtain.transform, false);
            _line = lineObject.AddComponent<LineRenderer>();
            _line.loop = true;
            _line.positionCount = Segments;
            _line.useWorldSpace = true;
            _line.widthMultiplier = 0.45f;
            _line.sharedMaterial = _material;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // An open cylinder of radius 1 and height 1, both faces drawn, fading out toward the top.
        private static Mesh CurtainMesh()
        {
            Vector3[] vertices = new Vector3[(Segments + 1) * 2];
            Color[] colors = new Color[vertices.Length];
            int[] triangles = new int[Segments * 12];
            for (int i = 0; i <= Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                vertices[i * 2] = p;
                vertices[i * 2 + 1] = p + Vector3.up;
                colors[i * 2] = Color.white;
                colors[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
            }

            for (int i = 0; i < Segments; i++)
            {
                int b = i * 2, n = b + 2, k = i * 12;
                triangles[k] = b;
                triangles[k + 1] = b + 1;
                triangles[k + 2] = n;
                triangles[k + 3] = n;
                triangles[k + 4] = b + 1;
                triangles[k + 5] = n + 1;
                // The other side.
                triangles[k + 6] = b;
                triangles[k + 7] = n;
                triangles[k + 8] = b + 1;
                triangles[k + 9] = n;
                triangles[k + 10] = n + 1;
                triangles[k + 11] = b + 1;
            }

            Mesh mesh = new Mesh { name = "Arena Ring" };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
            return mesh;
        }
    }
}
