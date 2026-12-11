using System.Collections;
using System.Collections.Generic;
using System.IO;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// The look book: the same fixed viewpoints (towns, forest, cliffs and sea, the city wall, city streets, the
    /// colosseum, a tunnel hall, a close-up of your character) at dawn, noon, golden hour, night and in a storm,
    /// rendered without the HUD into Overhaul/&lt;label&gt; (label from PlayerPrefs "KleosLookLabel", default "Latest").
    /// Run on its own (KLEOS > QA > Look Book); it is not part of the full suite. Used to compare looks before and after
    /// art changes and to judge readability at every time of day.
    /// </summary>
    public static class QaLookStage
    {
        public const string LabelKey = "KleosLookLabel";
        private const int Width = 1920;
        private const int Height = 1080;

        private const float Dawn = 0.015f;
        private const float Golden = 0.46f;

        private static int _number;

        public static string Folder =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Overhaul", PlayerPrefs.GetString(LabelKey, "Latest")));

        private readonly struct View
        {
            public View(string name, Vector3 eye, Vector3 target)
            {
                Name = name;
                Eye = eye;
                Target = target;
            }

            public string Name { get; }
            public Vector3 Eye { get; }
            public Vector3 Target { get; }
        }

        public static IEnumerator Run(QaContext c)
        {
            _number = 0;
            Directory.CreateDirectory(Folder);
            yield return QaGame.StartSolo(c);
            if (QaGame.Phase != TrialPhase.Trial1 || Dev.Player == null)
            {
                c.Blocked = true;
                c.BlockedReason = "the solo run did not start";
                yield break;
            }

            Dev.GodMode = true;
            List<View> outskirts = OutskirtsViews();
            c.Info("Look book", $"{outskirts.Count} Outskirts views into {Folder}");

            // Every Outskirts view at noon, the main ones at dawn, golden hour, night and in a storm.
            yield return Shoot(c, outskirts, SkyClock.Noon, "noon", false, 99);
            yield return Shoot(c, outskirts, Dawn, "dawn", false, 4);
            yield return Shoot(c, outskirts, Golden, "golden", false, 4);
            yield return Shoot(c, outskirts, SkyClock.Midnight, "night", false, 4);
            yield return Shoot(c, outskirts, SkyClock.Noon, "storm", true, 2);
            yield return CloseUp(c);

            // The City and colosseum: Trial 2.
            Dev.StartAtTrial(2);
            yield return c.WaitUntil(() => QaGame.Phase == TrialPhase.Trial2 && QaGame.IsSceneLoaded("City") && Dev.Player != null, 90f);
            if (!c.Check("Trial 2 reached for the city views", c.LastWaitOk, QaGame.Phase.ToString()))
            {
                yield break;
            }

            Dev.GodMode = true;
            yield return c.Wait(2f);
            List<View> city = CityViews();
            yield return Shoot(c, city, SkyClock.Noon, "noon", false, 99);
            yield return Shoot(c, city, Golden, "golden", false, 3);
            yield return Shoot(c, city, SkyClock.Midnight, "night", false, 3);
            yield return Shoot(c, city, SkyClock.Noon, "storm", true, 1);
            yield return CloseUp(c);
            c.Human("Look book by eye", "Overhaul/<label>: compare the views at every time of day.");
        }

        private static IEnumerator Shoot(QaContext c, List<View> views, float time, string label, bool storm, int count)
        {
            Dev.Storm(storm);
            Dev.SetTimeOfDay(time);
            yield return c.WaitReal(storm ? 4f : 0.6f);
            for (int i = 0; i < views.Count && i < count; i++)
            {
                View view = views[i];
                // Stand nearby so streaming, culling and local effects follow the view.
                Dev.SetTimeOfDay(time);
                yield return c.WaitReal(0.25f);
                Render(view.Eye, view.Target, $"{view.Name}_{label}");
            }
        }

        // Over your own shoulder, as in play: the character must read clearly against the world.
        private static IEnumerator CloseUp(QaContext c)
        {
            Dev.Storm(false);
            foreach (float time in new[] { SkyClock.Noon, SkyClock.Midnight })
            {
                Dev.SetTimeOfDay(time);
                yield return c.WaitReal(0.6f);
                Transform body = Dev.Player.transform;
                Vector3 eye = body.position - body.forward * 3.2f + body.right * 0.9f + Vector3.up * 2.1f;
                Render(eye, body.position + Vector3.up * 1.3f + body.forward * 4f,
                    $"player_{(QaGame.IsSceneLoaded("City") ? "city" : "outskirts")}_{(time == SkyClock.Noon ? "noon" : "night")}");
            }
        }

        private static List<View> OutskirtsViews()
        {
            List<View> views = new List<View>();
            // The approach to the city wall over open country, then each town, then the wilds and the coast.
            Vector3 approach = Dev.GroundNear(new Vector3(0f, 0f, -540f));
            views.Add(new View("wall_approach", approach + Vector3.up * 18f, new Vector3(0f, approach.y + 20f, -390f)));
            foreach (DevPlace place in Dev.Places())
            {
                if (place.Group == DevPlaces.Towns)
                {
                    views.Add(Around(place.Point, $"town_{place.Name}", 30f, 9f, 35f));
                }
            }

            ChoppableTree tree = Object.FindAnyObjectByType<ChoppableTree>();
            if (tree != null)
            {
                Vector3 at = tree.transform.position;
                Vector3 outward = new Vector3(at.x, 0f, at.z).normalized;
                Vector3 eye = Dev.GroundNear(at + outward * 22f) + Vector3.up * 2.2f;
                views.Insert(2, new View("forest", eye, at + Vector3.up * 3f));
            }

            Vector3 coast = new Vector3(0.42f, 0f, -0.9f).normalized;
            Vector3 rim = Dev.GroundNear(coast * 590f);
            Vector3 along = Quaternion.Euler(0f, 35f, 0f) * coast;
            views.Insert(3, new View("cliff_edge", rim + Vector3.up * 14f, along * 700f + Vector3.up * -70f));
            Vector3 sea = new Vector3(-0.8f, 0f, -0.6f).normalized * 760f;
            views.Add(new View("from_the_sea", new Vector3(sea.x, -55f, sea.z), new Vector3(0f, 0f, 0f)));
            foreach (DevPlace place in Dev.Places())
            {
                if (place.Group == DevPlaces.Sights)
                {
                    views.Add(Around(place.Point, $"sight_{place.Name}", 26f, 6f, 120f));
                }
            }

            return views;
        }

        private static List<View> CityViews()
        {
            List<View> views = new List<View>();
            Vector3 street = Dev.GroundNear(new Vector3(0f, 0f, 300f));
            views.Add(new View("city_avenue", street + Vector3.up * 2f, Dev.GroundNear(new Vector3(0f, 0f, 160f)) + Vector3.up * 20f));
            Vector3 stands = Dev.GroundNear(new Vector3(0f, 0f, 30f));
            views.Add(new View("colosseum", new Vector3(10f, stands.y + 58f, 112f), new Vector3(0f, stands.y + 2f, -10f)));
            foreach (DevPlace place in Dev.Places())
            {
                if (place.Group == DevPlaces.Districts)
                {
                    views.Add(Around(place.Point, $"district_{place.Name}", 28f, 8f, 200f));
                }
            }

            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel != null && tunnel.Group == TunnelGroup.CityWall)
                {
                    Vector3 hall = tunnel.HallPoint;
                    Vector3 next = tunnel.RoutePoint(tunnel.HallIndex + 1);
                    Vector3 back = tunnel.RoutePoint(tunnel.HallIndex - 1);
                    views.Add(new View("tunnel_hall", back + Vector3.up * 1.7f, next + Vector3.up * 1.2f));
                    break;
                }
            }

            Vector3 inner = Dev.GroundNear(new Vector3(260f, 0f, 260f) * 0.97f);
            Vector3 wallward = Quaternion.Euler(0f, 25f, 0f) * new Vector3(inner.x, 0f, inner.z).normalized;
            views.Add(new View("city_wall_inside", inner + Vector3.up * 2f, wallward * 398f + Vector3.up * (inner.y + 22f)));
            return views;
        }

        // A view of a place from `distance` away, `up` above the ground, from the side `bearing` degrees round it.
        private static View Around(Vector3 point, string name, float distance, float up, float bearing)
        {
            Vector3 outward = new Vector3(point.x, 0f, point.z);
            outward = outward.sqrMagnitude > 1f ? outward.normalized : Vector3.forward;
            Vector3 side = Quaternion.Euler(0f, bearing, 0f) * outward;
            Vector3 eye = Dev.GroundNear(point + side * distance) + Vector3.up * up;
            return new View(name.Replace(' ', '_').Replace("'", string.Empty), eye, point + Vector3.up * 4f);
        }

        private static void Render(Vector3 eye, Vector3 target, string name)
        {
            Camera main = Camera.main;
            GameObject go = new GameObject("Look Book Camera");
            Camera camera = go.AddComponent<Camera>();
            if (main != null)
            {
                camera.CopyFrom(main);
            }

            camera.fieldOfView = 55f;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 5000f;
            camera.cullingMask &= ~LayerMask.GetMask("UI");
            UniversalAdditionalCameraData data = go.AddComponent<UniversalAdditionalCameraData>();
            UniversalAdditionalCameraData mainData = main != null ? main.GetComponent<UniversalAdditionalCameraData>() : null;
            data.renderPostProcessing = mainData == null || mainData.renderPostProcessing;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            go.transform.position = eye;
            go.transform.rotation = Quaternion.LookRotation((target - eye).normalized, Vector3.up);

            RenderTexture texture = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(texture);
            File.WriteAllBytes(Path.Combine(Folder, $"{++_number:00}_{name}.png"), picture.EncodeToPNG());
            Object.Destroy(picture);
            Object.Destroy(go);
        }
    }
}
