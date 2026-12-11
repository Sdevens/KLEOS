using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine.Rendering.Universal;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The match intro, played during the round countdown on the island (<see cref="MatchManager.CountdownIsIntro"/>,
    /// about 7.5 s). Every computer times it from the countdown's end in network time, so everyone sees it in step:
    ///   1. a sweep over the island toward your own spawn while the Fates speak (an extra camera drawn over the
    ///      player camera);
    ///   2. the last <see cref="DescentSeconds"/>: every character comes down onto their spawn on a golden thread from
    ///      the sky (looks only: the body is lifted with <see cref="SurvivalGame.Characters.CharacterVisuals.IntroLift"/>; the character itself
    ///      already stands there, frozen by the countdown).
    /// Made by <see cref="FatesBootstrap"/>.
    /// </summary>
    public class MatchIntro : MonoBehaviour
    {
        /// <summary>How long the descent lasts, at the end of the countdown.</summary>
        public const float DescentSeconds = 3f;

        /// <summary>How high above their spawn characters start.</summary>
        public const float DescentHeight = 18f;

        private static readonly Color ThreadColor = new Color(1f, 0.8f, 0.3f, 0.95f);

        private Camera _camera;
        private Material _threadMaterial;
        private class Entry
        {
            public LineRenderer Thread;
            public bool Landed;
            public SurvivalGame.Characters.CharacterVisuals Visuals;
        }

        private readonly Dictionary<PlayerIdentity, Entry> _entries = new Dictionary<PlayerIdentity, Entry>();
        private bool _active;
        private float _sweepAngle;

        /// <summary>True while the intro runs on this computer.</summary>
        public static bool Playing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Playing = false;
        }

        private void LateUpdate()
        {
            MatchManager match = MatchManager.Instance;
            NetworkManager network = NetworkManager.Singleton;
            bool running = match != null && match.IsSpawned && network != null && match.State == MatchState.Countdown &&
                match.CountdownIsIntro;
            if (!running)
            {
                if (_active)
                {
                    Stop();
                }

                return;
            }

            float length = match.CountdownLength;
            float t = length - (float)(match.CountdownEndsAt - network.ServerTime.Time);
            if (!_active)
            {
                _active = true;
                Playing = true;
                _sweepAngle = Random.Range(0f, 360f);
                SceneShell.Show(true);
            }

            float descentStart = length - DescentSeconds;
            UpdateSweep(t, descentStart);
            UpdateDescent(t, descentStart, length - 0.3f);
        }

        // ---------- The sweep ----------

        private void UpdateSweep(float t, float end)
        {
            Camera cam = IntroCamera();
            bool show = t < end;
            if (cam.enabled != show)
            {
                cam.enabled = show;
            }

            if (!show)
            {
                return;
            }

            float p = Mathf.Clamp01(t / Mathf.Max(0.5f, end));
            float eased = Mathf.SmoothStep(0f, 1f, p);

            // Round the island, closing in on your own spawn's side.
            PlayerIdentity local = LocalPlayer();
            float targetAngle = local != null
                ? Mathf.Atan2(local.transform.position.x, local.transform.position.z) * Mathf.Rad2Deg
                : _sweepAngle + 90f;
            float angle = Mathf.LerpAngle(targetAngle - 95f, targetAngle - 15f, eased);
            float radius = Mathf.Lerp(820f, 520f, eased);
            float height = Mathf.Lerp(320f, 150f, eased);
            Vector3 orbit = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius + Vector3.up * height;
            Vector3 look = new Vector3(0f, 20f, 0f);

            // The last third dives toward your spawn, looking down on it.
            float dive = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, p));
            if (local != null && dive > 0f)
            {
                Vector3 spot = local.transform.position;
                Vector3 outward = new Vector3(spot.x, 0f, spot.z).normalized;
                if (outward.sqrMagnitude < 0.01f)
                {
                    outward = Vector3.back;
                }

                Vector3 close = spot + outward * 26f + Vector3.up * 30f;
                orbit = Vector3.Lerp(orbit, close, dive);
                look = Vector3.Lerp(look, spot + Vector3.up * 6f, dive);
            }

            cam.transform.SetPositionAndRotation(orbit, Quaternion.LookRotation(look - orbit));
        }

        private Camera IntroCamera()
        {
            if (_camera == null)
            {
                GameObject go = new GameObject("Fates Intro Camera");
                go.transform.SetParent(transform, false);
                _camera = go.AddComponent<Camera>();
                _camera.nearClipPlane = 0.5f;
                _camera.farClipPlane = 4000f;
                _camera.fieldOfView = 55f;
                _camera.enabled = false;
                UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.volumeLayerMask = ~0;
            }

            ViewCamera.Override = _camera;

            // Drawn over the player camera, like it.
            Camera main = Camera.main;
            if (main != null && main != _camera)
            {
                _camera.depth = main.depth + 5f;
                _camera.cullingMask = main.cullingMask;
                _camera.clearFlags = main.clearFlags;
                _camera.backgroundColor = main.backgroundColor;
            }

            return _camera;
        }

        // ---------- The descent ----------

        private void UpdateDescent(float t, float start, float land)
        {
            float p = Mathf.Clamp01((t - start) / Mathf.Max(0.1f, land - start));

            // Fast at first, gentle at the end, like being lowered.
            float lowered = 1f - (1f - p) * (1f - p) * (1f - p);
            float lift = DescentHeight * (1f - lowered);
            float afterLanding = Mathf.Max(0f, t - land);
            float threadAlpha = t < start ? 0f : Mathf.Clamp01(1f - afterLanding / 0.3f) * Mathf.Clamp01((t - start) / 0.25f);

            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player == null || player.Parts == null)
                {
                    continue;
                }

                Entry entry = EntryFor(player);
                bool dead = player.Parts.Health.IsDead;
                if (entry.Visuals != null)
                {
                    entry.Visuals.IntroLift = dead ? 0f : lift;
                }

                LineRenderer thread = entry.Thread;
                bool show = !dead && threadAlpha > 0.01f;
                thread.enabled = show;
                if (show)
                {
                    Vector3 head = player.transform.position + Vector3.up * (lift + 1.75f);
                    thread.SetPosition(0, head);
                    thread.SetPosition(1, head + Vector3.up * 140f);
                    Color c = new Color(ThreadColor.r, ThreadColor.g, ThreadColor.b, ThreadColor.a * threadAlpha);
                    thread.startColor = c;
                    thread.endColor = new Color(c.r, c.g, c.b, 0f);
                }

                // Glitter along the thread while lowering, and a soft gold ring and dust where the feet touch down.
                if (show && afterLanding <= 0f && Random.value < 0.35f)
                {
                    SurvivalGame.Effects.Fx.Motes(player.transform.position + Vector3.up * (lift + 2f + Random.value * 8f), 1,
                        ThreadColor, 0.05f, -0.3f, 0.6f);
                }

                if (afterLanding <= 0f)
                {
                    entry.Landed = false;
                }
                else if (!entry.Landed && !dead)
                {
                    entry.Landed = true;
                    Vector3 feet = player.transform.position + Vector3.up * 0.1f;
                    SurvivalGame.Effects.Fx.Ring(feet + Vector3.up * 0.4f, ThreadColor, 2.2f, 0.45f);
                    SurvivalGame.Effects.Fx.Puff(feet, 5, new Color(0.86f, 0.78f, 0.64f, 0.5f), 0.55f, 0.5f, 0.3f);
                    SurvivalGame.Effects.Fx.Motes(feet, 8, ThreadColor, 0.5f, 1.2f, 1f);
                }
            }
        }

        private Entry EntryFor(PlayerIdentity player)
        {
            if (_entries.TryGetValue(player, out Entry entry) && entry.Thread != null)
            {
                return entry;
            }

            if (_threadMaterial == null)
            {
                _threadMaterial = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
            }

            GameObject go = new GameObject("Golden Thread");
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _threadMaterial;
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.045f;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            entry = new Entry { Thread = line, Visuals = player.GetComponent<SurvivalGame.Characters.CharacterVisuals>() };
            _entries[player] = entry;
            return entry;
        }

        private void Stop()
        {
            _active = false;
            Playing = false;
            SceneShell.Show(false);
            if (_camera != null)
            {
                _camera.enabled = false;
            }

            foreach (KeyValuePair<PlayerIdentity, Entry> pair in _entries)
            {
                if (pair.Key != null && pair.Value.Visuals != null)
                {
                    pair.Value.Visuals.IntroLift = 0f;
                }

                if (pair.Value.Thread != null)
                {
                    Destroy(pair.Value.Thread.gameObject);
                }
            }

            _entries.Clear();
        }

        private static PlayerIdentity LocalPlayer()
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    return player;
                }
            }

            return null;
        }
    }
}
