using SurvivalGame.Trials;
using SurvivalGame.UI;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The full map (M): a picture of the whole island taken from straight above when it opens (people and mobs are
    /// left out), with north up and drawn over it: N/E/S/W, the town, district and sight names, the city gates, the
    /// closed map sections (dark red), where this trial is fought (gold), the closing arena ring, important markers
    /// (<see cref="MapMarkers"/>) and you, an arrow showing which way you face. It never pauses the game; M or Esc
    /// closes it.
    /// </summary>
    public class MapScreen : MenuScreen
    {
        // Meters from the island's middle to the map's edge, and the map's size on screen (1920 x 1080 frame).
        private const float WorldRadius = 620f;
        private const float MapSize = 960f;
        private const int TextureSize = 1024;
        private const float RefreshSeconds = 20f;

        private static readonly Color ClosedTint = new Color(0.45f, 0.05f, 0.04f, 0.55f);
        private static readonly Color AreaTint = new Color(0.92f, 0.72f, 0.22f, 0.16f);
        private static readonly Color AreaEdge = new Color(0.92f, 0.72f, 0.22f, 0.9f);
        private static readonly Color RingFire = new Color(1f, 0.4f, 0.15f, 0.95f);

        /// <summary>
        /// Developer builds only: set by the developer tools, called with the world x and z of a right-click on the map.
        /// The map closes after it.
        /// </summary>
        public static System.Action<Vector2> DevClicked { get; set; }

        // The part of the island on screen: its middle (world x, z) and how many meters from the middle to the edge.
        private Vector2 _center;
        private float _viewRadius = WorldRadius;
        private bool _dragging;
        private Vector2 _dragLast;
        private RectTransform _view;
        private RawImage _picture;
        private RectTransform _map;
        private RectTransform _overlay;
        private RectTransform _labels;
        private ArrowGraphic _you;
        private Text _legend;
        private RingGraphic _arenaRing;
        private InputAction _toggle;
        private RenderTexture _texture;
        private float _renderedAt = -999f;
        private TrialStage _renderedStage = (TrialStage)255;
        private int _openedFrame;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.82f);
            _toggle = GameSettings.Actions != null ? GameSettings.Actions.FindAction("Player/Map") : null;

            _map = UiKit.Rect(root, "Map");
            _map.anchorMin = _map.anchorMax = _map.pivot = new Vector2(0.5f, 0.5f);
            _map.anchoredPosition = new Vector2(0f, 10f);
            _map.sizeDelta = new Vector2(MapSize, MapSize);

            // The sea behind the island picture, then the picture, then everything drawn over it.
            Image sea = UiKit.Box(_map, "Sea", new Color(0.08f, 0.16f, 0.24f, 1f));
            UiKit.Stretch(sea.rectTransform);
            _view = UiKit.Rect(_map, "View");
            UiKit.Stretch(_view);
            _view.gameObject.AddComponent<RectMask2D>();
            _picture = new GameObject("Island", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _picture.transform.SetParent(_view, false);
            _picture.raycastTarget = false;
            UiKit.Stretch(_picture.rectTransform);
            UiKit.Frame(sea, UiKit.GoldDim, 3f);

            _overlay = UiKit.Rect(_view, "Overlay");
            UiKit.Stretch(_overlay);
            _labels = UiKit.Rect(_view, "Labels");
            UiKit.Stretch(_labels);

            Compass(root);

            // The map fills the screen's height, so the title and the close hint sit in the left column, clear of N and S.
            Text title = UiKit.Label(root, "THE ISLAND", 40, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(380f, 50f));

            _legend = UiKit.Label(root, string.Empty, 20, FontStyle.Normal, HudLayout.Parchment, TextAnchor.UpperLeft);
            UiKit.Place(_legend.rectTransform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(380f, 520f));
            _legend.supportRichText = true;

            Text close = UiKit.Label(root, string.Empty, 20, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Place(close.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -92f), new Vector2(380f, 30f));
            close.text = Debug.isDebugBuild ? "M or Esc to close, scroll to zoom, drag to move   (dev: right-click teleports)" : "M or Esc to close, scroll to zoom, drag to move";

            _you = new GameObject("You", typeof(RectTransform), typeof(ArrowGraphic)).GetComponent<ArrowGraphic>();
            _you.transform.SetParent(_view, false);
            _you.color = new Color(0.3f, 0.95f, 1f);
            _you.raycastTarget = false;
            _you.rectTransform.sizeDelta = new Vector2(26f, 32f);
            Outline outline = _you.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        // N, E, S, W just outside the map's edges.
        private void Compass(RectTransform root)
        {
            string[] letters = { "N", "E", "S", "W" };
            Vector2[] offsets = { new Vector2(0f, 1f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(-1f, 0f) };
            for (int i = 0; i < 4; i++)
            {
                Text letter = UiKit.Label(_map, letters[i], 40, FontStyle.Bold, i == 0 ? UiKit.Bad : UiKit.Gold, TextAnchor.MiddleCenter);
                RectTransform rect = letter.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(60f, 50f);
                rect.anchoredPosition = offsets[i] * (MapSize * 0.5f + 30f);
            }
        }

        public override void OnShown()
        {
            _openedFrame = Time.frameCount;
            _toggle?.Enable();
            FitView();
            RenderIsland();
            _renderedAt = Time.unscaledTime;
            DrawOverlay();
        }

        public override void Tick()
        {
            if (_toggle != null && Time.frameCount != _openedFrame && _toggle.WasPressedThisFrame() && !KeybindRow.IsBusy)
            {
                MenuManager.Instance.Pop();
                return;
            }

            if (DevClicked != null && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame &&
                TryMapToWorld(Mouse.current.position.ReadValue(), out Vector2 world))
            {
                MenuManager.Instance.Pop();
                DevClicked(world);
                return;
            }

            HandleZoomAndPan();
            UpdateYou();
            if (_arenaRing != null && TrialManager.Instance != null)
            {
                _arenaRing.SetShape(ToMap(TrialManager.Instance.ArenaRadius), 3f);
            }
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }

        // ---------- Which part of the island is shown ----------

        // Opens zoomed onto the part of the island the current game mode uses (the whole island when it uses all of it).
        private void FitView()
        {
            TrialManager trials = TrialManager.Instance;
            bool running = trials != null && trials.Phase != TrialPhase.Inactive;
            _center = Vector2.zero;
            _viewRadius = WorldRadius;
            if (!running)
            {
                return;
            }

            if (trials.Stage == TrialStage.City)
            {
                _viewRadius = 376f * 1.08f;
            }
            else if (trials.Stage != TrialStage.Outskirts)
            {
                _viewRadius = 75f * 1.35f;
            }
            else if (MapSections.Restricted)
            {
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                float from = MapSections.StartAngle;
                float to = MapSections.EndAngle;
                for (int step = 0; step <= 24; step++)
                {
                    float angle = Mathf.Lerp(from, to, step / 24f) * Mathf.Deg2Rad;
                    foreach (float radius in new[] { MapSections.CityRadius, 586f })
                    {
                        Vector2 point = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                        min = Vector2.Min(min, point);
                        max = Vector2.Max(max, point);
                    }
                }

                _center = (min + max) * 0.5f;
                _viewRadius = Mathf.Clamp(Mathf.Max(max.x - min.x, max.y - min.y) * 0.5f * 1.12f, 80f, WorldRadius);
            }
        }

        private void HandleZoomAndPan()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 pointer = mouse.position.ReadValue();
            Canvas canvas = _map.GetComponentInParent<Canvas>();
            Camera eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            bool inside = RectTransformUtility.ScreenPointToLocalPointInRectangle(_map, pointer, eye, out Vector2 local) &&
                          Mathf.Abs(local.x) <= MapSize * 0.5f && Mathf.Abs(local.y) <= MapSize * 0.5f;
            bool changed = false;
            float scroll = mouse.scroll.ReadValue().y;
            if (inside && Mathf.Abs(scroll) > 0.01f)
            {
                // Zoom toward the pointer: the spot under it stays under it.
                Vector2 under = local / Scale + _center;
                _viewRadius = Mathf.Clamp(_viewRadius * Mathf.Pow(0.85f, Mathf.Sign(scroll)), 40f, WorldRadius);
                _center = under - local / Scale;
                changed = true;
            }

            if (inside && mouse.leftButton.wasPressedThisFrame)
            {
                _dragging = true;
                _dragLast = local;
            }
            else if (!mouse.leftButton.isPressed)
            {
                _dragging = false;
            }

            if (_dragging && local != _dragLast)
            {
                _center -= (local - _dragLast) / Scale;
                _dragLast = local;
                changed = true;
            }

            if (changed)
            {
                _center = Vector2.ClampMagnitude(_center, WorldRadius);
                RenderIsland();
                DrawOverlay();
            }
        }

        // ---------- The picture ----------

        // One render from straight above, lit evenly (no fog, bright ambient) so night and storms still read.
        private void RenderIsland()
        {
            if (_texture == null)
            {
                _texture = new RenderTexture(TextureSize, TextureSize, 24) { name = "Island Map" };
            }

            GameObject holder = new GameObject("Map Camera");
            Camera camera = holder.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = _viewRadius;
            camera.aspect = 1f;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 1200f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.16f, 0.24f, 1f);
            camera.cullingMask = ~LayerMask.GetMask("Character", "UI");
            camera.targetTexture = _texture;
            holder.transform.SetPositionAndRotation(new Vector3(_center.x, 700f, _center.y), Quaternion.Euler(90f, 0f, 0f));

            // From straight above the ocean shader only shows glare: a flat deep blue stands in for it in this picture.
            System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Material> kept = new System.Collections.Generic.List<Material>();
            Material sea = StylizedShader.Make(new Color(0.1f, 0.3f, 0.5f), "Map sea");
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (renderer.name == "Ocean" || renderer.name == "Ocean Surface")
                {
                    kept.Add(renderer.sharedMaterial);
                    renderer.sharedMaterial = sea;
                    hidden.Add(renderer);
                }
            }

            SceneShell.Show(true);
            bool fog = RenderSettings.fog;
            AmbientMode mode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor;
            Color equator = RenderSettings.ambientEquatorColor;
            Color ground = RenderSettings.ambientGroundColor;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(1f, 0.98f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.85f, 0.82f, 0.75f);
            RenderSettings.ambientGroundColor = new Color(0.6f, 0.58f, 0.52f);
            try
            {
                UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest { destination = _texture };
                if (RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    RenderPipeline.SubmitRenderRequest(camera, request);
                }
                else
                {
                    camera.Render();
                }
            }
            finally
            {
                RenderSettings.fog = fog;
                RenderSettings.ambientMode = mode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                SceneShell.Show(false);
                camera.targetTexture = null;
                Destroy(holder);
                for (int i = 0; i < hidden.Count; i++)
                {
                    if (hidden[i] != null)
                    {
                        hidden[i].sharedMaterial = kept[i];
                    }
                }
                Destroy(sea);
            }

            _picture.texture = _texture;
        }

        // ---------- Drawn over the picture ----------

        // Map pixels per meter at the current zoom.
        private float Scale => MapSize * 0.5f / _viewRadius;

        private float ToMap(float meters)
        {
            return meters * Scale;
        }

        private Vector2 ToMap(Vector3 world)
        {
            return (new Vector2(world.x, world.z) - _center) * Scale;
        }

        private void DrawOverlay()
        {
            Clear(_overlay);
            Clear(_labels);
            _arenaRing = null;
            TrialManager trials = TrialManager.Instance;
            TrialStage stage = trials != null ? trials.Stage : TrialStage.Outskirts;
            bool running = trials != null && trials.Phase != TrialPhase.Inactive;

            // Closed sections (Trial 1 with fewer than 8 in play).
            if (MapSections.Restricted)
            {
                for (int s = 0; s < MapSections.Total; s++)
                {
                    if (!MapSections.IsActiveSection(s))
                    {
                        float from = s * MapSections.SectionDegrees - MapSections.SectionDegrees * 0.5f;
                        Sector("Closed " + s, MapSections.CityRadius, MapSections.OuterRadius, from, from + MapSections.SectionDegrees, ClosedTint);
                    }
                }
            }

            // Where this trial is fought.
            string area;
            if (!running)
            {
                area = "The whole island";
            }
            else if (stage == TrialStage.Outskirts)
            {
                area = MapSections.Restricted ? "The Outskirts, open sections only" : "The Outskirts (outside the city wall)";
                if (MapSections.Restricted)
                {
                    Sector("Area", MapSections.CityRadius, 586f, MapSections.StartAngle, MapSections.EndAngle, AreaTint);
                }
                else
                {
                    Sector("Area", MapSections.CityRadius, 586f, 0f, 360f, AreaTint);
                }
            }
            else if (stage == TrialStage.City)
            {
                area = "The city (inside the wall)";
                Sector("Area", 125f, 376f, 0f, 360f, AreaTint);
            }
            else
            {
                area = "The colosseum arena";
                Sector("Area", 0f, 75f, 0f, 360f, AreaTint);
                if (trials.ArenaClosing)
                {
                    _arenaRing = Ring("Arena Ring", trials.ArenaRadius, 3f, RingFire);
                    area += " - the fire ring is closing";
                }
            }

            // Landmark rings for scale: island edge, city wall, colosseum.
            Ring("Island Edge", 586f, 2f, new Color(1f, 1f, 1f, 0.35f));
            Ring("City Wall", 400f, 3f, new Color(0.95f, 0.9f, 0.75f, 0.7f));
            Ring("Colosseum", 125f, 2f, new Color(0.95f, 0.85f, 0.6f, 0.6f));
            if (running && stage == TrialStage.City)
            {
                Ring("Trial Edge", 376f, 3f, AreaEdge);
            }

            // Sections' dividing walls.
            if (MapSections.Restricted)
            {
                Spoke(MapSections.StartAngle, UiKit.Bad);
                Spoke(MapSections.EndAngle, UiKit.Bad);
            }

            // The four city gates.
            for (int i = 0; i < 4; i++)
            {
                Vector3 gate = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward * 400f;
                Label("Gate", gate, 15, new Color(0.95f, 0.9f, 0.75f), FontStyle.Italic);
            }

            foreach (Landmark landmark in Landmark.All)
            {
                if (landmark == null || landmark.Kind == LandmarkKind.Secret)
                {
                    continue;
                }

                bool town = landmark.Kind == LandmarkKind.Town;
                int size = town ? 24 : landmark.Kind == LandmarkKind.District ? 20 : 17;
                Color color = town ? UiKit.Gold : landmark.Kind == LandmarkKind.District ? new Color(0.98f, 0.85f, 0.55f) : HudLayout.Parchment;
                Dot(landmark.transform.position, color, town ? 10f : 7f);
                Label(landmark.DisplayName, landmark.transform.position + Vector3.back * 16f, size, color,
                    town ? FontStyle.Bold : FontStyle.Normal);
            }

            foreach (MapMarkers.Marker marker in MapMarkers.All)
            {
                Dot(marker.Position, marker.Color, 16f);
                Label(marker.Label, marker.Position + Vector3.forward * 22f, 17, marker.Color, FontStyle.Bold);
            }

            _you.transform.SetAsLastSibling();
            UpdateYou();

            string sections = MapSections.Restricted ? $"{MapSections.Count} of {MapSections.Total} sections open" : "All sections open";
            _legend.text =
                $"<b><color=#EBB838>TRIAL AREA</color></b>\n{area}\n\n" +
                $"<b><color=#EBB838>SECTIONS</color></b>\n{sections}\n<color=#C0463B>Dark red</color>: closed by the gods' mist\n\n" +
                "<b><color=#EBB838>KEY</color></b>\n<color=#4DF2FF>Arrow</color>: you, pointing where you face\n" +
                "<color=#EBB838>Gold</color>: towns    <color=#FAD98C>Pale gold</color>: city districts\nWhite: sights\n" +
                "Big dots: signals and challenges you found";
        }

        private void UpdateYou()
        {
            Transform me = LocalBody();
            Camera main = Camera.main;
            if (me == null && main == null)
            {
                _you.gameObject.SetActive(false);
                return;
            }

            _you.gameObject.SetActive(true);
            Vector3 position = me != null ? me.position : main.transform.position;
            float yaw = main != null ? main.transform.eulerAngles.y : me.eulerAngles.y;
            Vector2 point = ToMap(position);
            float edge = MapSize * 0.5f - 12f;
            _you.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(point.x, -edge, edge), Mathf.Clamp(point.y, -edge, edge));
            _you.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        }

        // A screen point on the map to the world's x and z; false outside the map square.
        private bool TryMapToWorld(Vector2 screen, out Vector2 world)
        {
            world = Vector2.zero;
            Canvas canvas = _map.GetComponentInParent<Canvas>();
            Camera eye = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_map, screen, eye, out Vector2 local) ||
                Mathf.Abs(local.x) > MapSize * 0.5f || Mathf.Abs(local.y) > MapSize * 0.5f)
            {
                return false;
            }

            world = local / Scale + _center;
            return true;
        }

        private static Transform LocalBody()
        {
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject mine = network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            return mine != null ? mine.transform : null;
        }

        private void Sector(string name, float inner, float outer, float from, float to, Color color)
        {
            SectorGraphic sector = new GameObject(name, typeof(RectTransform), typeof(SectorGraphic)).GetComponent<SectorGraphic>();
            sector.transform.SetParent(_overlay, false);
            sector.raycastTarget = false;
            sector.color = color;
            sector.rectTransform.anchoredPosition = ToMap(Vector3.zero);
            sector.rectTransform.sizeDelta = Vector2.zero;
            sector.SetShape(ToMap(inner), ToMap(outer), from, to);
        }

        private RingGraphic Ring(string name, float meters, float thickness, Color color)
        {
            RingGraphic ring = new GameObject(name, typeof(RectTransform), typeof(RingGraphic)).GetComponent<RingGraphic>();
            ring.transform.SetParent(_overlay, false);
            ring.raycastTarget = false;
            ring.color = color;
            ring.rectTransform.anchoredPosition = ToMap(Vector3.zero);
            ring.rectTransform.sizeDelta = Vector2.zero;
            ring.SetShape(ToMap(meters), thickness);
            return ring;
        }

        private void Spoke(float compassDegrees, Color color)
        {
            Image line = UiKit.Box(_overlay, "Wall", color);
            RectTransform rect = line.rectTransform;
            rect.pivot = new Vector2(0.5f, 0f);
            float inner = ToMap(MapSections.CityRadius);
            float outer = ToMap(MapSections.OuterRadius);
            rect.sizeDelta = new Vector2(4f, outer - inner);
            float radians = compassDegrees * Mathf.Deg2Rad;
            rect.anchoredPosition = ToMap(Vector3.zero) + new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * inner;
            rect.localRotation = Quaternion.Euler(0f, 0f, -compassDegrees);
        }

        private void Dot(Vector3 world, Color color, float size)
        {
            RingGraphic dot = new GameObject("Dot", typeof(RectTransform), typeof(RingGraphic)).GetComponent<RingGraphic>();
            dot.transform.SetParent(_labels, false);
            dot.raycastTarget = false;
            dot.color = color;
            dot.rectTransform.anchoredPosition = ToMap(world);
            dot.rectTransform.sizeDelta = Vector2.zero;
            dot.SetShape(size * 0.5f, size * 0.5f);
            Outline outline = dot.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        private void Label(string text, Vector3 world, int size, Color color, FontStyle style)
        {
            Text label = UiKit.Label(_labels, text, size, style, color, TextAnchor.MiddleCenter);
            RectTransform rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(240f, 30f);
            rect.anchoredPosition = ToMap(world);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Outline outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
