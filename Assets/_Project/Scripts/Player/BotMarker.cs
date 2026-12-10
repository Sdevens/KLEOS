using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Makes bots easy to tell from people: a cone-shaped hat and a floating "BOT" label. It
    /// builds them when the character spawns and only for bots. Looks only; runs everywhere.
    /// </summary>
    [RequireComponent(typeof(PlayerIdentity))]
    [RequireComponent(typeof(PlayerController))]
    public class BotMarker : NetworkBehaviour
    {
        [SerializeField, Min(0.1f)] private float _hatHeight = 0.55f;
        [SerializeField, Min(0.1f)] private float _hatRadius = 0.34f;
        [SerializeField] private Color _hatColor = new Color(0.45f, 0.2f, 0.7f);
        [SerializeField] private Color _labelColor = new Color(1f, 0.85f, 0.2f);
        [Tooltip("How far above the hat the label floats, in meters.")]
        [SerializeField, Min(0f)] private float _labelLift = 0.35f;

        private Transform _label;
        private Transform _hat;
        private Transform _camera;
        private PlayerController _controller;

        public override void OnNetworkSpawn()
        {
            PlayerIdentity identity = GetComponent<PlayerIdentity>();
            if (!identity.IsBot)
            {
                enabled = false;
                return;
            }

            _controller = GetComponent<PlayerController>();
            float top = _controller.Height;
            BuildHat(top);
            BuildLabel(top + _hatHeight + _labelLift);
        }

        private void LateUpdate()
        {
            if (_label == null)
            {
                return;
            }

            // Hat and label ride on top of the head, which sinks when the bot crouches.
            float top = _controller.Height;
            _hat.localPosition = Vector3.up * top;
            _label.localPosition = Vector3.up * (top + _hatHeight + _labelLift);

            if (_camera == null && Camera.main != null)
            {
                _camera = Camera.main.transform;
            }

            if (_camera != null)
            {
                // Face the camera with the front of the canvas, so the text is not mirrored.
                _label.rotation = Quaternion.LookRotation(_label.position - _camera.position, _camera.up);
            }
        }

        private void BuildHat(float baseHeight)
        {
            GameObject hat = new GameObject("Bot Hat");
            hat.transform.SetParent(transform, false);
            _hat = hat.transform;
            hat.transform.localPosition = Vector3.up * baseHeight;

            hat.AddComponent<MeshFilter>().sharedMesh = MakeCone(_hatRadius, _hatHeight, 16);

            // Borrow the body's material so the hat uses a shader that is certainly in the build.
            Renderer body = GetComponentInChildren<Renderer>();
            Material material = new Material(body != null ? body.sharedMaterial : null) { color = _hatColor };
            hat.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void BuildLabel(float height)
        {
            GameObject root = new GameObject("Bot Label");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = Vector3.up * height;

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rect = root.GetComponent<RectTransform>();

            // Adding the canvas swaps the plain Transform for a RectTransform, so only keep the new one.
            _label = rect;
            rect.sizeDelta = new Vector2(200f, 60f);
            root.transform.localScale = Vector3.one * 0.01f;

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(root.transform, false);
            Text text = textObject.AddComponent<Text>();
            text.text = "BOT";
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.fontSize = 48;
            text.color = _labelColor;
            text.raycastTarget = false;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            // Hidden behind walls like everything else.
            SurvivalGame.UI.WorldLabel.Attach(root, transform);
        }

        private static Mesh MakeCone(float radius, float height, int sides)
        {
            Vector3[] vertices = new Vector3[sides + 2];
            int[] triangles = new int[sides * 6];

            vertices[0] = new Vector3(0f, height, 0f);
            vertices[1] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                vertices[i + 2] = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                int t = i * 6;

                // The sloping side, then the flat underside.
                triangles[t] = 0;
                triangles[t + 1] = next + 2;
                triangles[t + 2] = i + 2;
                triangles[t + 3] = 1;
                triangles[t + 4] = i + 2;
                triangles[t + 5] = next + 2;
            }

            Mesh mesh = new Mesh { name = "Cone", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
