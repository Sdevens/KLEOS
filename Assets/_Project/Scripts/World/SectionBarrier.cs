using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.World
{
    /// <summary>
    /// Closes off the sections that are not in play with two walls of divine storm-mist, one at each end of the
    /// open run. Each wall is made of short pieces; a piece has a solid collider (everyone's computer builds it,
    /// since movement is owned by each player), a carving NavMesh obstacle (so bots and mobs plan around it) and a
    /// drifting mist look. Also draws the section boundaries for the developer panel. Lives on the Match object.
    /// </summary>
    public class SectionBarrier : MonoBehaviour
    {
        private const float PieceLength = 52f;
        private const float Thickness = 3f;
        private const float WallStart = 396f;
        private const float BoxHeight = 160f;
        private const float BoxCenterY = 40f;

        private static Texture2D _softDot;
        private static Material _mistMaterial;
        private static Material _lineMaterial;

        private Transform _wallRoot;
        private Transform _debugRoot;
        private readonly List<Transform> _labels = new List<Transform>();
        private string _wallKey = string.Empty;
        private string _debugKey = string.Empty;

        private void Update()
        {
            string wallKey = MapSections.Restricted ? $"{MapSections.Start}:{MapSections.Count}" : string.Empty;
            if (wallKey != _wallKey)
            {
                _wallKey = wallKey;
                RebuildWalls();
            }

            string debugKey = MapSections.ShowBoundaries ? $"{MapSections.Start}:{MapSections.Count}" : string.Empty;
            if (debugKey != _debugKey)
            {
                _debugKey = debugKey;
                RebuildDebug();
            }

            FaceLabels();
        }

        private void OnDestroy()
        {
            if (_wallRoot != null)
            {
                Destroy(_wallRoot.gameObject);
            }

            if (_debugRoot != null)
            {
                Destroy(_debugRoot.gameObject);
            }
        }

        // ---------- The walls ----------

        private void RebuildWalls()
        {
            if (_wallRoot != null)
            {
                Destroy(_wallRoot.gameObject);
                _wallRoot = null;
            }

            if (_wallKey.Length == 0)
            {
                return;
            }

            _wallRoot = new GameObject("Section Walls").transform;
            BuildWall(MapSections.StartAngle);
            BuildWall(MapSections.EndAngle);
        }

        private void BuildWall(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            int pieces = Mathf.CeilToInt((MapSections.OuterRadius - WallStart) / PieceLength);
            for (int i = 0; i < pieces; i++)
            {
                float distance = WallStart + PieceLength * (i + 0.5f);
                GameObject piece = new GameObject("Section Wall");
                piece.transform.SetParent(_wallRoot, false);
                piece.transform.SetPositionAndRotation(direction * distance + Vector3.up * BoxCenterY,
                    Quaternion.LookRotation(direction));

                Vector3 size = new Vector3(Thickness, BoxHeight, PieceLength);
                piece.AddComponent<BoxCollider>().size = size;

                NavMeshObstacle obstacle = piece.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = size;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = true;

                AddMist(piece.transform);
            }
        }

        private static void AddMist(Transform piece)
        {
            // A faint curtain, so the line reads even where the mist is thin.
            GameObject curtain = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(curtain.GetComponent<Collider>());
            curtain.transform.SetParent(piece, false);
            curtain.transform.localPosition = new Vector3(0f, -BoxCenterY + 30f, 0f);
            curtain.transform.localScale = new Vector3(0.4f, 110f, PieceLength);
            Renderer curtainRenderer = curtain.GetComponent<Renderer>();
            curtainRenderer.sharedMaterial = LineMaterial(new Color(0.62f, 0.68f, 0.95f, 0.07f));
            curtainRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            curtainRenderer.receiveShadows = false;

            GameObject mist = new GameObject("Mist");
            mist.transform.SetParent(piece, false);
            mist.transform.localPosition = new Vector3(0f, -BoxCenterY + 25f, 0f);
            ParticleSystem system = mist.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(16f, 30f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.82f, 1f, 0.16f), new Color(0.58f, 0.52f, 0.85f, 0.13f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 140;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 16f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Thickness, 70f, PieceLength);

            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.2f, 1.2f);
            velocity.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);

            ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            ParticleSystemRenderer particleRenderer = mist.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = MistMaterial();
            particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;

            system.Play();
        }

        // ---------- Developer view: where the boundaries are ----------

        private void RebuildDebug()
        {
            if (_debugRoot != null)
            {
                Destroy(_debugRoot.gameObject);
                _debugRoot = null;
            }

            _labels.Clear();
            if (_debugKey.Length == 0)
            {
                return;
            }

            _debugRoot = new GameObject("Section Boundaries").transform;
            for (int section = 0; section < MapSections.Total; section++)
            {
                // The line between this section and the next one round.
                bool here = MapSections.IsActiveSection(section);
                bool next = MapSections.IsActiveSection(section + 1);
                Color color = !MapSections.IsAssigned ? new Color(0.4f, 0.8f, 1f)
                    : here && next ? new Color(0.3f, 1f, 0.4f)
                    : here || next ? new Color(1f, 0.25f, 0.2f)
                    : new Color(0.55f, 0.55f, 0.55f);
                AddBoundaryLine(section * MapSections.SectionDegrees + MapSections.SectionDegrees * 0.5f, color);
                AddLabel(section);
            }
        }

        private void AddBoundaryLine(float degrees, Color color)
        {
            float angle = degrees * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            const float step = 12f;
            int points = Mathf.CeilToInt((MapSections.OuterRadius - MapSections.CityRadius) / step) + 1;

            GameObject line = new GameObject("Boundary");
            line.transform.SetParent(_debugRoot, false);
            LineRenderer renderer = line.AddComponent<LineRenderer>();
            renderer.useWorldSpace = true;
            renderer.positionCount = points;
            renderer.widthMultiplier = 1.4f;
            renderer.sharedMaterial = LineMaterial(Color.white);
            renderer.startColor = color;
            renderer.endColor = color;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < points; i++)
            {
                Vector3 flat = direction * Mathf.Min(MapSections.CityRadius + i * step, MapSections.OuterRadius);
                renderer.SetPosition(i, new Vector3(flat.x, WorldLayout.GroundHeight(flat) + 2f, flat.z));
            }

            // A tall pole at the outer end and halfway, so the line can be seen from far away.
            foreach (float distance in new[] { 500f, 580f })
            {
                Vector3 flat = direction * distance;
                float ground = WorldLayout.GroundHeight(flat);
                GameObject pole = new GameObject("Pole");
                pole.transform.SetParent(_debugRoot, false);
                LineRenderer poleLine = pole.AddComponent<LineRenderer>();
                poleLine.useWorldSpace = true;
                poleLine.positionCount = 2;
                poleLine.widthMultiplier = 1.4f;
                poleLine.sharedMaterial = LineMaterial(Color.white);
                poleLine.startColor = color;
                poleLine.endColor = color;
                poleLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                poleLine.SetPosition(0, new Vector3(flat.x, ground, flat.z));
                poleLine.SetPosition(1, new Vector3(flat.x, ground + 70f, flat.z));
            }
        }

        private void AddLabel(int section)
        {
            float angle = section * MapSections.SectionDegrees * Mathf.Deg2Rad;
            Vector3 flat = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 500f;
            GameObject label = new GameObject($"Label {section}");
            label.transform.SetParent(_debugRoot, false);
            label.transform.position = new Vector3(flat.x, WorldLayout.GroundHeight(flat) + 45f, flat.z);

            TextMesh text = label.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            bool active = MapSections.IsActiveSection(section);
            text.text = $"{section}  {MapSections.SectionName(section)}\n{(!MapSections.IsAssigned ? "open" : active ? "IN PLAY" : "closed")}";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 3f;
            text.fontSize = 48;
            text.color = !MapSections.IsAssigned ? Color.white : active ? new Color(0.5f, 1f, 0.55f) : new Color(1f, 0.5f, 0.45f);
            _labels.Add(label.transform);
        }

        private void FaceLabels()
        {
            if (_labels.Count == 0)
            {
                return;
            }

            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            foreach (Transform label in _labels)
            {
                if (label != null)
                {
                    label.rotation = Quaternion.LookRotation(label.position - view.transform.position);
                }
            }
        }

        // ---------- Materials ----------

        private static Shader Unlit()
        {
            // Plain alpha-blended, unlit and double-sided: works for particles, cubes and lines in the URP.
            return Shader.Find("Sprites/Default");
        }

        private static Material LineMaterial(Color color)
        {
            if (_lineMaterial == null)
            {
                _lineMaterial = new Material(Unlit());
            }

            Material copy = new Material(_lineMaterial);
            copy.color = color;
            return copy;
        }

        private static Material MistMaterial()
        {
            if (_mistMaterial == null)
            {
                if (_softDot == null)
                {
                    _softDot = MakeSoftDot();
                }

                _mistMaterial = new Material(Unlit()) { mainTexture = _softDot };
            }

            return _mistMaterial;
        }

        private static Texture2D MakeSoftDot()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.5f);
                    float alpha = Mathf.Clamp01(1f - distance);
                    alpha *= alpha;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return texture;
        }
    }
}
