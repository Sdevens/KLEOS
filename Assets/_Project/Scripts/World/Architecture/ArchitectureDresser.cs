using System.Collections;
using System.Collections.Generic;
using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Rebuilds the look of the builders' gray-box architecture with <see cref="ArchKit"/> when a scene loads (looks
    /// only, every computer; colliders, names, positions and the NavMesh are untouched, so layouts, challenges, ladders
    /// and tunnels keep working):
    ///  - columns get a base, a fluted shaft and a capital in the order of their place (Doric in towns and stoas, Ionic
    ///    at temples and Phoibeion with gold capitals, Corinthian on the Acropolis); broken and fallen columns get
    ///    jagged fluted shafts;
    ///  - pitched roofs get gables (marble pediments with gold acroteria on temples) and a ridge; temple floors and the
    ///    Sun Court get mosaics; the colosseum gets arched bays, dentils and pilaster capitals; the city wall gets
    ///    merlons, a parapet and a string course; gates get a marble frame; amphorae become real jars;
    ///  - each town and district gets its own character (soot in Kaminos, whitewash and blue in Sitaria, bright marble
    ///    in Phoibeion, warm plaster and striped awnings in Triodos and the Agora, terracotta in the Potters' Quarter);
    ///    ruins are weathered;
    ///  - braziers and torches are placed at temples, shrines, town squares, gates and the colosseum, lit at night by
    ///    <see cref="NightFires"/>.
    /// Everything new is merged by <see cref="KitBatch"/> into a few meshes per area.
    /// </summary>
    public class ArchitectureDresser : MonoBehaviour
    {
        private sealed class Place
        {
            public string Key;
            public Vector3 Centre;
            public float Radius;
            public ColumnOrder Order = ColumnOrder.Doric;
            public bool GoldCapitals;
            public Color Stone = Color.white;
            public Color Plaster = Color.white;
            public Color Marble = Color.white;
            public Color? Wood;
            public Color? Mudbrick;
            public Color[] Awnings;
        }

        private static readonly HashSet<ulong> Dressed = new HashSet<ulong>();
        private static readonly Color[] MarketStripes =
        {
            new Color(0.72f, 0.2f, 0.16f), new Color(0.2f, 0.36f, 0.58f), new Color(0.86f, 0.62f, 0.2f),
            new Color(0.3f, 0.5f, 0.3f), new Color(0.88f, 0.84f, 0.74f),
        };

        private readonly List<Place> _places = new List<Place>();
        private readonly List<(Vector3 point, float size)> _fires = new List<(Vector3, float)>();
        [Tooltip("Milliseconds of dressing per frame while a scene is being dressed.")]
        [SerializeField] private float _frameBudgetMs = 4f;

        private readonly Queue<Scene> _queue = new Queue<Scene>();
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        private Coroutine _runner;
        private KitBatch _batch;
        private int _mask;

        /// <summary>How many pieces the last dressing added (for the QA suite).</summary>
        public static int LastParts { get; private set; }

        public static int ScenesDressed => Dressed.Count;

        /// <summary>True while a loaded scene is still being dressed (spread over frames).</summary>
        public static bool Busy { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Dressed.Clear();
            LastParts = 0;
            Busy = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Architecture Dresser");
            DontDestroyOnLoad(go);
            go.AddComponent<ArchitectureDresser>();
        }

        private void OnEnable()
        {
            _mask = ~LayerMask.GetMask("Character", "UI", "Ignore Raycast");
            SceneManager.sceneLoaded += HandleLoaded;
            SceneManager.sceneUnloaded += HandleUnloaded;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Dress(SceneManager.GetSceneAt(i));
            }
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleLoaded;
            SceneManager.sceneUnloaded -= HandleUnloaded;
        }

        private void HandleLoaded(Scene scene, LoadSceneMode mode)
        {
            using (SurvivalGame.DevTools.Perf.PerfMarkers.Architecture.Auto())
            {
                Dress(scene);
            }
        }

        private static void HandleUnloaded(Scene scene)
        {
            Dressed.Remove(scene.handle.GetRawData());
        }

        private void Dress(Scene scene)
        {
            if (!scene.isLoaded || !Dressed.Add(scene.handle.GetRawData()))
            {
                return;
            }

            // One scene at a time (the batch and the places are shared), a few milliseconds a frame: dressing a whole
            // area at once froze the game for about 250 ms on every scene load (the City loads while players walk the
            // tunnels). Scenes load behind the loading screen or out of sight, so a second of plain gray-box is unseen.
            _queue.Enqueue(scene);
            if (_runner == null)
            {
                _runner = StartCoroutine(RunQueue());
            }
        }

        private IEnumerator RunQueue()
        {
            Busy = true;
            while (_queue.Count > 0)
            {
                Scene scene = _queue.Dequeue();
                if (scene.isLoaded)
                {
                    yield return DressRoutine(scene);
                }
            }

            Busy = false;
            _runner = null;
        }

        private bool OverBudget()
        {
            return _clock.Elapsed.TotalMilliseconds >= _frameBudgetMs;
        }

        private IEnumerator DressRoutine(Scene scene)
        {
            float began = Time.realtimeSinceStartup;
            _clock.Restart();
            Physics.SyncTransforms();
            FindPlaces();
            _batch = new KitBatch();
            _fires.Clear();
            List<Transform> all = new List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root == null)
                {
                    continue;
                }

                root.GetComponentsInChildren(false, all);
                foreach (Transform t in all)
                {
                    if (t != null)
                    {
                        DressPiece(t);
                    }

                    if (OverBudget())
                    {
                        yield return null;
                        _clock.Restart();
                        if (!scene.isLoaded)
                        {
                            _batch = null;
                            yield break;
                        }
                    }
                }

                if (root == null)
                {
                    continue;
                }

                foreach (Tunnel tunnel in root.GetComponentsInChildren<Tunnel>())
                {
                    DressGate(tunnel);
                }

                foreach (ShrineSpot shrine in root.GetComponentsInChildren<ShrineSpot>())
                {
                    FlankWithBraziers(shrine.transform.position, 5f);
                }

                foreach (Landmark landmark in root.GetComponentsInChildren<Landmark>())
                {
                    if (landmark.Kind == LandmarkKind.Town || landmark.Kind == LandmarkKind.District)
                    {
                        RingOfBraziers(landmark.transform.position, 10f);
                    }
                }

                if (OverBudget())
                {
                    yield return null;
                    _clock.Restart();
                }
            }

            if (!scene.isLoaded)
            {
                _batch = null;
                yield break;
            }

            DressRoofs(scene);
            yield return null;
            StylePlaces(scene);
            yield return null;
            if (!scene.isLoaded)
            {
                _batch = null;
                yield break;
            }

            LastParts = _batch.Parts;
            GameObject built = _batch.Build(scene, "Architecture Kit");
            foreach ((Vector3 point, float size) in _fires)
            {
                NightFires.Add(scene, built.transform, point, size);
            }

            _batch = null;
            SurvivalGame.DevTools.Perf.HitchProbe.Load("Dress " + scene.name, Time.realtimeSinceStartup - began);
            yield return null;
        }

        // ---------------------------------------------------------------- places and styles

        private void FindPlaces()
        {
            _places.Clear();
            foreach (Landmark landmark in Landmark.All)
            {
                if (landmark == null || (landmark.Kind != LandmarkKind.Town && landmark.Kind != LandmarkKind.District))
                {
                    continue;
                }

                string name = landmark.DisplayName ?? landmark.name;
                Place place = new Place { Key = name, Centre = landmark.transform.position, Radius = Mathf.Max(landmark.Radius, 30f) };
                if (name.Contains("Kaminos"))
                {
                    place.Stone = new Color(0.86f, 0.83f, 0.8f);
                    place.Plaster = new Color(0.88f, 0.85f, 0.8f);
                    place.Marble = new Color(0.86f, 0.84f, 0.82f);
                    place.Wood = new Color(0.34f, 0.25f, 0.2f);
                }
                else if (name.Contains("Sitaria"))
                {
                    place.Plaster = new Color(1.1f, 1.1f, 1.08f);
                    place.Stone = new Color(1.04f, 1.02f, 0.98f);
                    place.Wood = new Color(0.3f, 0.47f, 0.64f);
                    place.Mudbrick = new Color(0.9f, 0.87f, 0.8f);
                }
                else if (name.Contains("Phoibeion"))
                {
                    place.Order = ColumnOrder.Ionic;
                    place.GoldCapitals = true;
                    place.Marble = new Color(1.1f, 1.08f, 1.04f);
                    place.Stone = new Color(1.06f, 1.04f, 1f);
                }
                else if (name.Contains("Triodos"))
                {
                    place.Plaster = new Color(1.04f, 0.92f, 0.76f);
                    place.Awnings = MarketStripes;
                }
                else if (name.Contains("Agora"))
                {
                    place.Plaster = new Color(1.04f, 0.95f, 0.82f);
                    place.Awnings = MarketStripes;
                }
                else if (name.Contains("Acropolis"))
                {
                    place.Order = ColumnOrder.Corinthian;
                    place.Marble = new Color(1.1f, 1.08f, 1.05f);
                }
                else if (name.Contains("Theater"))
                {
                    place.Order = ColumnOrder.Ionic;
                }
                else if (name.Contains("Potter"))
                {
                    place.Plaster = new Color(1.02f, 0.8f, 0.66f);
                    place.Stone = new Color(0.86f, 0.8f, 0.74f);
                }

                _places.Add(place);
            }
        }

        private Place PlaceAt(Vector3 point)
        {
            Place best = null;
            float bestDistance = float.MaxValue;
            foreach (Place place in _places)
            {
                float distance = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(place.Centre.x, place.Centre.z));
                if (distance < place.Radius * 1.15f && distance < bestDistance)
                {
                    best = place;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private static bool UnderName(Transform t, string part)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.name.Contains(part))
                {
                    return true;
                }
            }

            return false;
        }

        // Every renderer in a town or district takes that place's tints; ruins are weathered.
        private void StylePlaces(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!renderer.enabled || renderer.GetComponent<MeshFilter>() == null)
                    {
                        continue;
                    }

                    Place place = PlaceAt(renderer.transform.position);
                    bool ruin = UnderName(renderer.transform, "Ruined") || renderer.name == "Broken Wall";
                    if (place == null && !ruin)
                    {
                        continue;
                    }

                    Material[] materials = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        Material styled = Style(materials[i], place, ruin, renderer.name);
                        if (styled != null && styled != materials[i])
                        {
                            materials[i] = styled;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        renderer.sharedMaterials = materials;
                    }
                }
            }
        }

        private static Material Style(Material material, Place place, bool ruin, string pieceName)
        {
            if (material == null || material.shader == null || material.shader.name != StylizedShader.Name)
            {
                return null;
            }

            string name = material.name;
            Color tint = Color.white;
            string key = place != null ? place.Key : "ruin";
            if (place != null)
            {
                if (pieceName == "Awning")
                {
                    return null;
                }

                if (name == "Limestone" || name == "MapStone" || name == "MapStoneDark" || name == "Obstacle" || name == "Fence")
                {
                    tint = place.Stone;
                }
                else if (name == "Plaster" || name == "Ochre")
                {
                    tint = place.Plaster;
                }
                else if (name == "Marble")
                {
                    tint = place.Marble;
                }
                else if ((name == "Wood" || name == "MapWood") && place.Wood.HasValue)
                {
                    tint = Div(place.Wood.Value, material.color);
                }
                else if (name == "Soot" && !pieceName.Contains("Chimney") && !pieceName.Contains("Slag") && pieceName != "Mound")
                {
                    // The forge town's halls and paving: soot-stained stone, not black (chimneys and slag stay soot).
                    tint = Div(pieceName.Contains("Paving") ? new Color(0.56f, 0.51f, 0.46f) : new Color(0.5f, 0.45f, 0.41f), material.color);
                }
                else if (name == "Barn" && place.Mudbrick.HasValue)
                {
                    tint = Div(place.Mudbrick.Value, material.color);
                }
            }

            if (ruin)
            {
                tint *= new Color(0.86f, 0.87f, 0.8f);
            }

            if (Mathf.Abs(tint.r - 1f) + Mathf.Abs(tint.g - 1f) + Mathf.Abs(tint.b - 1f) < 0.01f)
            {
                return null;
            }

            return KitMaterials.Styled(material, tint, key + (ruin ? " weathered" : string.Empty));
        }

        // The tint that turns `from` into `to`.
        private static Color Div(Color to, Color from)
        {
            return new Color(to.r / Mathf.Max(from.r, 0.05f), to.g / Mathf.Max(from.g, 0.05f), to.b / Mathf.Max(from.b, 0.05f), 1f);
        }

        // ---------------------------------------------------------------- pieces

        private void DressPiece(Transform t)
        {
            switch (t.name)
            {
                case "Column":
                    DressColumn(t, -1);
                    break;
                case "Broken Column":
                    DressColumn(t, Mathf.Abs(Mathf.RoundToInt(t.position.x * 7f + t.position.z * 3f)) % 4);
                    break;
                case "Fallen Column":
                    DressFallen(t);
                    break;
                case "Amphora":
                    DressAmphora(t);
                    break;
                case "Arch":
                    DressArch(t);
                    break;
                case "Pier":
                    if (t.parent != null && t.parent.name == "Colosseum")
                    {
                        DressPier(t);
                    }

                    break;
                case "Cornice":
                    if (t.parent != null && t.parent.name == "Colosseum")
                    {
                        DressCornice(t);
                    }

                    break;
                case "Wall":
                    if (t.parent != null && t.parent.name == "City Wall")
                    {
                        DressCityWall(t);
                    }

                    break;
                case "Platform":
                    if (t.parent != null && t.parent.name == "Temple")
                    {
                        DressTempleFloor(t);
                    }

                    break;
                case "Court Paving":
                    MosaicOnTop(t, 0.45f);
                    break;
                case "Awning":
                    PaintAwning(t);
                    break;
            }
        }

        private static bool IsCylinder(Transform t, out MeshRenderer renderer)
        {
            renderer = t.GetComponent<MeshRenderer>();
            MeshFilter filter = t.GetComponent<MeshFilter>();
            return renderer != null && renderer.enabled && filter != null && filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("Cylinder");
        }

        private float GroundBelow(Vector3 from, float lowest)
        {
            return Physics.Raycast(from, Vector3.down, out RaycastHit hit, from.y - lowest + 1f, _mask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(hit.point.y, lowest)
                : lowest;
        }

        private void DressColumn(Transform t, int broken)
        {
            if (!IsCylinder(t, out MeshRenderer renderer) || Vector3.Dot(t.up, Vector3.up) < 0.95f)
            {
                return;
            }

            float d = Mathf.Max(t.lossyScale.x, 0.2f);
            float top = t.position.y + t.lossyScale.y;
            float cylinderBottom = t.position.y - t.lossyScale.y;
            float bottom = GroundBelow(t.position + new Vector3(d * 0.8f, t.lossyScale.y - 0.3f, 0f), cylinderBottom);
            if (top - bottom < d * 1.2f)
            {
                return;
            }

            // A short stump (cover in the arena, ruins) reads as a broken column, not a tiny whole one.
            if (broken < 0 && top - bottom < d * 3.2f)
            {
                broken = Mathf.Abs(Mathf.RoundToInt(t.position.x * 5f + t.position.z * 11f)) % 4;
            }

            Place place = PlaceAt(t.position);
            ColumnOrder order = place != null ? place.Order : ColumnOrder.Doric;
            if (place == null && (UnderName(t, "Temple") || UnderName(t, "Treasury")))
            {
                order = ColumnOrder.Ionic;
            }

            if (broken >= 0 && order == ColumnOrder.Corinthian)
            {
                order = ColumnOrder.Ionic;
            }

            Material stone = KitMaterials.Kit(renderer.sharedMaterial, Color.white);
            float vary = 0.96f + Mathf.Repeat(t.position.x * 0.37f + t.position.z * 0.71f, 0.08f);
            Color tint = Color.white * vary;
            float baseHeight = ArchKit.BaseHeight(order) * d;
            float capital = broken >= 0 ? 0f : ArchKit.CapitalHeight(order) * d;
            Vector3 foot = new Vector3(t.position.x, bottom, t.position.z);
            float yaw = Mathf.Atan2(t.position.x, t.position.z) * Mathf.Rad2Deg;
            if (baseHeight > 0f)
            {
                _batch.Add(ArchKit.Base(), Matrix4x4.TRS(foot, Quaternion.Euler(0f, yaw, 0f), Vector3.one * d), stone, tint);
            }

            float shaft = top - bottom - baseHeight - capital;
            _batch.Add(ArchKit.Shaft(broken), Matrix4x4.TRS(foot + Vector3.up * baseHeight, Quaternion.Euler(0f, yaw, 0f), new Vector3(d, shaft, d)), stone, tint);
            if (broken < 0)
            {
                Material capitalMaterial = place != null && place.GoldCapitals ? KitMaterials.Gold : stone;
                _batch.Add(ArchKit.Capital(order), Matrix4x4.TRS(foot + Vector3.up * (top - bottom - capital), Quaternion.Euler(0f, yaw, 0f), Vector3.one * d),
                    capitalMaterial, tint);
            }

            renderer.enabled = false;
        }

        private void DressFallen(Transform t)
        {
            if (!IsCylinder(t, out MeshRenderer renderer))
            {
                return;
            }

            float d = t.lossyScale.x, half = t.lossyScale.y;
            Material stone = KitMaterials.Kit(renderer.sharedMaterial, Color.white);
            // Two drums, the second broken off and lying a little apart.
            Matrix4x4 first = Matrix4x4.TRS(t.position - t.up * half, t.rotation, new Vector3(d, half * 1.15f, d));
            Matrix4x4 second = Matrix4x4.TRS(t.position + t.up * (half + 0.15f), t.rotation * Quaternion.Euler(180f, 25f, 0f), new Vector3(d, half * 0.8f, d));
            _batch.Add(ArchKit.Shaft(1), first, stone, Color.white * 0.95f);
            _batch.Add(ArchKit.Shaft(2), second, stone, Color.white * 0.95f);
            renderer.enabled = false;
        }

        private void DressAmphora(Transform t)
        {
            if (!IsCylinder(t, out MeshRenderer renderer))
            {
                return;
            }

            Material clay = KitMaterials.Kit(renderer.sharedMaterial, Color.white);
            float height = t.lossyScale.y * 2f;
            Vector3 foot = t.position - t.up * (height * 0.5f);
            float tone = 0.92f + Mathf.Repeat(t.position.x * 1.3f + t.position.z * 0.7f, 0.16f);
            _batch.Add(ArchKit.Amphora(), Matrix4x4.TRS(foot, t.rotation * Quaternion.Euler(0f, t.position.x * 40f, 0f), Vector3.one * height * 1.05f), clay, Color.white * tone);
            renderer.enabled = false;
        }

        private void DressArch(Transform t)
        {
            MeshRenderer renderer = t.GetComponent<MeshRenderer>();
            if (renderer == null || !renderer.enabled || t.GetComponent<Collider>() != null || t.parent == null || t.parent.name != "Colosseum")
            {
                return;
            }

            float width = t.lossyScale.x, height = t.lossyScale.y;
            // The wall face is where the old block began (it stood 0.3 m proud); the frame stands on the face.
            Vector3 face = t.position - t.forward * (t.lossyScale.z * 0.5f - 0.32f);
            Matrix4x4 frame = Matrix4x4.TRS(face, t.rotation, Vector3.one);
            _batch.Add(ArchKit.ArchRecess(width, height), frame, KitMaterials.Kit(renderer.sharedMaterial, Color.white), Color.white);
            _batch.Add(ArchKit.ArchFrame(width, height), frame, KitMaterials.Kit(StoneOf(t.parent, "Pier"), Color.white), Color.white);
            renderer.enabled = false;
        }

        private static Material StoneOf(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            MeshRenderer renderer = child != null ? child.GetComponent<MeshRenderer>() : null;
            return renderer != null ? renderer.sharedMaterial : KitMaterials.Stone;
        }

        private int _pierCount;

        private void DressPier(Transform t)
        {
            MeshRenderer renderer = t.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                return;
            }

            Material marble = KitMaterials.Kit(renderer.sharedMaterial, Color.white);
            Vector3 c = t.position;
            float bottom = c.y - t.lossyScale.y * 0.5f;
            foreach (float y in new[] { 15.3f, 32.3f, 49.3f })
            {
                KitMesh mesh = _batch.At(marble, c);
                mesh.Box(new Vector3(c.x, bottom + y, c.z) + t.forward * 0.15f, new Vector3(2.4f, 0.45f, 1.8f), t.rotation, Color.white);
                mesh.Box(new Vector3(c.x, bottom + y - 0.4f, c.z) + t.forward * 0.1f, new Vector3(2.1f, 0.35f, 1.6f), t.rotation, Color.white * 0.93f);
            }

            _batch.At(marble, c).Box(new Vector3(c.x, Mathf.Max(bottom, 0f) + 0.4f, c.z) + t.forward * 0.15f, new Vector3(2.4f, 0.8f, 1.8f), t.rotation, Color.white * 0.85f);

            // Every fourth pier carries a torch at head height (not over the gates' raised blocks).
            if (_pierCount++ % 4 == 0)
            {
                float ground = GroundBelow(c + t.forward * 3f + Vector3.up * 30f, bottom - 2f);
                Vector3 mount = new Vector3(c.x, ground + 3.6f, c.z) + t.forward * (t.lossyScale.z * 0.5f);
                AddTorch(mount, t.rotation);
            }
        }

        private void DressCornice(Transform t)
        {
            MeshRenderer renderer = t.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                return;
            }

            Material marble = KitMaterials.Kit(renderer.sharedMaterial, Color.white);
            KitMesh mesh = _batch.At(marble, t.position);
            float length = t.lossyScale.x, height = t.lossyScale.y, depth = t.lossyScale.z;
            Vector3 under = t.position - Vector3.up * (height * 0.5f + 0.17f) + t.forward * (depth * 0.5f - 0.35f);
            int count = Mathf.FloorToInt(length / 0.6f);
            for (int i = 0; i < count; i++)
            {
                float x = -length * 0.5f + 0.3f + i * 0.6f;
                mesh.Box(under + t.right * x, new Vector3(0.3f, 0.34f, 0.4f), t.rotation, Color.white * 0.9f);
            }
        }

        private void DressCityWall(Transform t)
        {
            MeshRenderer renderer = t.GetComponent<MeshRenderer>();
            if (renderer == null || !renderer.enabled)
            {
                return;
            }

            Material stone = KitMaterials.Kit(renderer.sharedMaterial, Color.white);
            KitMesh mesh = _batch.At(stone, t.position);
            float chord = t.lossyScale.x, thick = t.lossyScale.z;
            float top = t.position.y + t.lossyScale.y * 0.5f;
            bool plusIsOuter = t.TransformPoint(0f, 0f, 0.5f).sqrMagnitude > t.TransformPoint(0f, 0f, -0.5f).sqrMagnitude;
            Vector3 outward = (plusIsOuter ? t.forward : -t.forward);
            Vector3 centre = new Vector3(t.position.x, top, t.position.z);
            Vector3 outerFace = centre + outward * (thick * 0.5f);
            Vector3 innerFace = centre - outward * (thick * 0.5f);
            Quaternion facing = Quaternion.LookRotation(outward, Vector3.up);

            int merlons = Mathf.Max(1, Mathf.FloorToInt(chord / 3.6f));
            float step = chord / merlons;
            for (int i = 0; i < merlons; i++)
            {
                float x = -chord * 0.5f + step * (i + 0.5f);
                Color tone = Color.white * (0.93f + (i % 3) * 0.03f);
                mesh.Box(outerFace + t.right * x - outward * 0.6f + Vector3.up * 1.1f, new Vector3(step * 0.55f, 2.2f, 1.2f), facing, tone);
            }

            mesh.Box(innerFace + outward * 0.35f + Vector3.up * 0.55f, new Vector3(chord, 1.1f, 0.7f), facing, Color.white * 0.92f);
            // A string course under the top, and a heavier plinth course near the ground on the outside.
            mesh.Box(outerFace + outward * 0.3f - Vector3.up * 6.5f, new Vector3(chord + 0.1f, 0.7f, 0.7f), facing, Color.white * 1.03f);
            mesh.Box(outerFace + outward * 0.3f - Vector3.up * 7.1f, new Vector3(chord + 0.1f, 0.35f, 0.5f), facing, Color.white * 0.88f);
        }

        private void DressTempleFloor(Transform platform)
        {
            Vector3 size = platform.lossyScale;
            Vector3 top = platform.position + Vector3.up * (size.y * 0.5f + 0.015f);
            AddMosaic(top, platform.rotation, new Vector2(Mathf.Min(10.6f, size.x - 2f), Mathf.Min(22.6f, size.z - 2f)));

            // Braziers in front of the steps (the door faces -z of the temple frame).
            Vector3 front = platform.position - platform.forward * (size.z * 0.5f + 3.6f);
            foreach (int side in new[] { -1, 1 })
            {
                AddBrazier(front + platform.right * side * (size.x * 0.5f - 2f));
            }
        }

        private void MosaicOnTop(Transform t, float share)
        {
            MeshRenderer renderer = t.GetComponent<MeshRenderer>();
            if (renderer == null || !renderer.enabled)
            {
                return;
            }

            float side = Mathf.Min(t.lossyScale.x, t.lossyScale.z) * share;
            if (side < 2f)
            {
                return;
            }

            Vector3 top = new Vector3(t.position.x, renderer.bounds.max.y + 0.015f, t.position.z);
            AddMosaic(top, Quaternion.Euler(0f, t.eulerAngles.y, 0f), new Vector2(side, side));
        }

        private void AddMosaic(Vector3 centre, Quaternion rotation, Vector2 size)
        {
            Vector3 x = rotation * Vector3.right * (size.x * 0.5f), z = rotation * Vector3.forward * (size.y * 0.5f);
            _batch.At(KitMaterials.Mosaic, centre).TexturedQuad(centre - x - z, centre - x + z, centre + x + z, centre + x - z,
                new Vector2(size.x / 4f, size.y / 4f) * 1f, Color.white, Vector3.up);
        }

        private void PaintAwning(Transform t)
        {
            MeshRenderer renderer = t.GetComponent<MeshRenderer>();
            Place place = PlaceAt(t.position);
            if (renderer == null || renderer.sharedMaterial == null || place == null || place.Awnings == null)
            {
                return;
            }

            int pick = Mathf.Abs(Mathf.RoundToInt(t.position.x * 3.1f + t.position.z * 1.7f)) % place.Awnings.Length;
            Material source = renderer.sharedMaterial;
            renderer.sharedMaterial = KitMaterials.Styled(source, Div(place.Awnings[pick], source.color), $"awning {pick}");
        }

        // ---------------------------------------------------------------- roofs

        private static bool IsRoofName(string name)
        {
            return name == "Roof" || name == "Temple Roof" || name == "Barn Roof" || name == "Stoa Roof";
        }

        private void DressRoofs(Scene scene)
        {
            Dictionary<Transform, List<Transform>> byParent = new Dictionary<Transform, List<Transform>>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
                {
                    Transform t = renderer.transform;
                    if (!IsRoofName(t.name) || t.parent == null)
                    {
                        continue;
                    }

                    float tilt = Vector3.Angle(t.up, Vector3.up);
                    if (tilt < 6f || tilt > 55f)
                    {
                        continue;
                    }

                    if (!byParent.TryGetValue(t.parent, out List<Transform> list))
                    {
                        byParent[t.parent] = list = new List<Transform>();
                    }

                    list.Add(t);
                }
            }

            foreach (KeyValuePair<Transform, List<Transform>> pair in byParent)
            {
                List<Transform> slabs = pair.Value;
                for (int i = 0; i < slabs.Count; i++)
                {
                    for (int j = i + 1; j < slabs.Count; j++)
                    {
                        if (IsPair(slabs[i], slabs[j]))
                        {
                            Gable(pair.Key, slabs[i], slabs[j]);
                        }
                    }
                }
            }
        }

        private static bool IsPair(Transform a, Transform b)
        {
            if (Mathf.Abs(Vector3.Dot(a.forward, b.forward)) < 0.98f)
            {
                return false;
            }

            Vector3 tiltA = Vector3.ProjectOnPlane(a.up, Vector3.up), tiltB = Vector3.ProjectOnPlane(b.up, Vector3.up);
            float apart = Vector3.ProjectOnPlane(a.position - b.position, a.forward).magnitude;
            return Vector3.Dot(tiltA, tiltB) < 0f && apart < Mathf.Max(a.lossyScale.x, b.lossyScale.x) * 1.4f;
        }

        // Where a slab's underside reaches its high (ridge) and low (eave) edges.
        private static void Edges(Transform slab, out Vector3 high, out Vector3 low, out Vector3 highTop)
        {
            Vector3 across = slab.right * (slab.lossyScale.x * 0.5f);
            Vector3 under = -slab.up * (slab.lossyScale.y * 0.5f);
            Vector3 p1 = slab.position + across, p2 = slab.position - across;
            bool firstHigh = p1.y > p2.y;
            high = (firstHigh ? p1 : p2) + under;
            low = (firstHigh ? p2 : p1) + under;
            highTop = (firstHigh ? p1 : p2) - under;
        }

        private void Gable(Transform building, Transform a, Transform b)
        {
            Edges(a, out Vector3 highA, out Vector3 lowA, out Vector3 topA);
            Edges(b, out Vector3 highB, out Vector3 lowB, out Vector3 topB);
            Vector3 along = a.forward;
            float length = Mathf.Min(a.lossyScale.z, b.lossyScale.z);
            float inset = Mathf.Min(0.5f, length * 0.05f);
            Vector3 ridge = (highA + highB) * 0.5f;
            bool temple = UnderName(building, "Temple") || UnderName(building, "Treasury");
            MeshRenderer slabRenderer = a.GetComponent<MeshRenderer>();
            Material roof = KitMaterials.Kit(slabRenderer.sharedMaterial, Color.white);
            Material wall = temple ? KitMaterials.Kit(MaterialOfChild(building, "Platform", "Step", "Wall"), Color.white) : KitMaterials.Kit(MaterialOfChild(building, "Attic", "Wall", "Side Wall"), Color.white);
            KitMesh walls = _batch.At(wall, ridge);
            foreach (int end in new[] { -1, 1 })
            {
                Vector3 offset = along * end * (length * 0.5f - inset);
                Vector3 depth = -along * end * (temple ? 0.6f : 0.3f);
                walls.Gable(lowA + offset, lowB + offset, ridge + offset, depth, Color.white * (temple ? 1f : 0.96f));
                if (temple)
                {
                    // The horizontal cornice under the pediment, and gold acroteria at the apex and corners.
                    Vector3 eaveMid = (lowA + lowB) * 0.5f + offset;
                    float span = Vector3.Distance(lowA, lowB);
                    walls.Box(eaveMid - Vector3.up * 0.2f + along * end * 0.05f, new Vector3(span + 0.4f, 0.4f, 0.9f),
                        Quaternion.LookRotation(along, Vector3.up), Color.white * 1.02f);
                    KitMesh gold = _batch.At(KitMaterials.Gold, ridge);
                    Quaternion diamond = Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, 0f, 45f);
                    gold.Box((topA + topB) * 0.5f + offset + Vector3.up * 0.45f, new Vector3(0.6f, 0.6f, 0.2f), diamond, Color.white);
                    gold.Box(lowA + offset + Vector3.up * 0.3f, new Vector3(0.35f, 0.35f, 0.15f), diamond, Color.white);
                    gold.Box(lowB + offset + Vector3.up * 0.3f, new Vector3(0.35f, 0.35f, 0.15f), diamond, Color.white);
                }
            }

            // Ridge: a row of rounded cover tiles (a diamond-section beam reads as one at any distance).
            Vector3 ridgeTop = (topA + topB) * 0.5f;
            float ridgeSize = slabRenderer.sharedMaterial != null && slabRenderer.sharedMaterial.name.Contains("Thatch") ? 0.7f : 0.38f;
            _batch.At(roof, ridgeTop).Box(ridgeTop, new Vector3(ridgeSize, ridgeSize, length),
                Quaternion.LookRotation(along, Vector3.up) * Quaternion.Euler(0f, 0f, 45f), Color.white * 0.92f);
        }

        private static Material MaterialOfChild(Transform parent, params string[] names)
        {
            foreach (string name in names)
            {
                foreach (Transform child in parent)
                {
                    if (child.name == name && child.TryGetComponent(out MeshRenderer renderer) && renderer.sharedMaterial != null)
                    {
                        return renderer.sharedMaterial;
                    }
                }
            }

            return KitMaterials.Stone;
        }

        // ---------------------------------------------------------------- gates and fires

        private void DressGate(Tunnel tunnel)
        {
            Transform t = tunnel.transform;
            float thickness = t.InverseTransformPoint(tunnel.ExitOutside).z - 2.5f;
            Material marble = KitMaterials.Kit(MaterialNamed(t, "Marble"), Color.white);
            foreach (int face in new[] { 0, 1 })
            {
                // Outer doorway at z = 0 facing -z; inner doorway at z = thickness facing +z.
                Quaternion facing = t.rotation * Quaternion.Euler(0f, face == 0 ? 180f : 0f, 0f);
                Vector3 door = t.TransformPoint(0f, 0f, face == 0 ? 0f : thickness);
                Vector3 outward = facing * Vector3.forward;
                Vector3 right = facing * Vector3.right;
                KitMesh mesh = _batch.At(marble, door);
                float halfWidth = TunnelLayout.Width * 0.5f;
                float height = TunnelLayout.Height;
                for (int side = -1; side <= 1; side += 2)
                {
                    mesh.Box(door + right * side * (halfWidth + 0.45f) + Vector3.up * (height * 0.5f + 0.1f) + outward * 0.2f,
                        new Vector3(0.9f, height + 0.2f, 0.4f), facing, Color.white * 0.95f);
                    mesh.Box(door + right * side * (halfWidth + 0.45f) + Vector3.up * 0.25f + outward * 0.28f,
                        new Vector3(1.1f, 0.5f, 0.56f), facing, Color.white * 0.85f);
                }

                mesh.Box(door + Vector3.up * (height + 0.55f) + outward * 0.25f, new Vector3(halfWidth * 2f + 2.2f, 0.9f, 0.5f), facing, Color.white);
                mesh.Gable(door + Vector3.up * (height + 1f) - right * (halfWidth + 1.2f) + outward * 0.5f,
                    door + Vector3.up * (height + 1f) + right * (halfWidth + 1.2f) + outward * 0.5f,
                    door + Vector3.up * (height + 2.2f) + outward * 0.5f, -outward * 0.4f, Color.white * 1.02f);

                Vector3 ahead = door + outward * 3.5f;
                AddBrazier(ahead + right * 4.6f);
                AddBrazier(ahead - right * 4.6f);
            }
        }

        private static Material MaterialNamed(Transform t, string name)
        {
            foreach (MeshRenderer renderer in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.name == name)
                {
                    return renderer.sharedMaterial;
                }
            }

            return KitMaterials.Stone;
        }

        private void FlankWithBraziers(Vector3 centre, float distance)
        {
            Vector3 toMiddle = new Vector3(-centre.x, 0f, -centre.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, toMiddle);
            AddBrazier(centre + side * distance + toMiddle * 2f);
            AddBrazier(centre - side * distance + toMiddle * 2f);
        }

        private void RingOfBraziers(Vector3 centre, float radius)
        {
            for (int i = 0; i < 3; i++)
            {
                AddBrazier(centre + Quaternion.Euler(0f, 30f + i * 120f, 0f) * Vector3.forward * radius, 12f);
            }
        }

        // A brazier on open, level ground (skipped where it would stand in a wall or on a slope).
        private void AddBrazier(Vector3 near, float spacing = 2f)
        {
            Vector3 from = new Vector3(near.x, near.y + 6f, near.z);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, 60f, _mask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.88f)
            {
                return;
            }

            Vector3 foot = hit.point;
            if (Physics.CheckCapsule(foot + Vector3.up * 0.5f, foot + Vector3.up * 1.4f, 0.4f, _mask & ~(1 << hit.collider.gameObject.layer), QueryTriggerInteraction.Ignore) ||
                Physics.Raycast(foot + Vector3.up * 0.3f, Vector3.up, 3f, _mask, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            foreach ((Vector3 point, float _) in _fires)
            {
                if ((point - foot).sqrMagnitude < spacing * spacing)
                {
                    return;
                }
            }

            _batch.Add(ArchKit.Brazier(), Matrix4x4.TRS(foot, Quaternion.Euler(0f, foot.x * 30f, 0f), Vector3.one), KitMaterials.Bronze, Color.white);
            _batch.At(KitMaterials.Embers, foot).Lathe(new[] { new Vector2(0.4f, ArchKit.BrazierFire), new Vector2(0f, ArchKit.BrazierFire) }, 10,
                Matrix4x4.Translate(foot), Color.white, Color.white, false);
            _fires.Add((foot + Vector3.up * ArchKit.BrazierFire, 1f));
        }

        private void AddTorch(Vector3 mount, Quaternion facing)
        {
            Matrix4x4 m = Matrix4x4.TRS(mount, facing, Vector3.one);
            _batch.Add(ArchKit.Torch(), m, KitMaterials.Bronze, Color.white * 0.6f);
            Vector3 fire = m.MultiplyPoint3x4(ArchKit.TorchFire);
            _batch.At(KitMaterials.Embers, fire).Box(fire - Vector3.up * 0.05f, new Vector3(0.16f, 0.06f, 0.16f), Quaternion.identity, Color.white);
            _fires.Add((fire, 0.6f));
        }
    }
}
