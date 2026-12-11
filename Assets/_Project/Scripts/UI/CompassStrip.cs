using System.Collections.Generic;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A compass strip along the top of the screen (zone <see cref="HudLayout.CompassSize"/>): the heading the camera
    /// looks along scrolls past a fixed gold pointer, with N, NE, E... and degree numbers every 15 degrees, and the
    /// important places from <see cref="MapMarkers"/> (a challenge you found, a signal) as coloured dots with their
    /// distance. A marker behind you sits at the strip's edge on the side to turn toward. Shown while you are in a
    /// game and no menu is open. Created by <see cref="HudBootstrap"/>.
    /// </summary>
    public class CompassStrip : MonoBehaviour
    {
        private const float VisibleDegrees = 75f;
        private const int Step = 15;
        private const int MaxMarkers = 8;

        // How far apart two distance labels must be, and how far each extra marker at an edge steps inward (pixels).
        private const float LabelWidth = 60f;
        private const float EdgeStep = 14f;

        private readonly List<int> _order = new List<int>();
        private readonly List<float> _placed = new List<float>();

        private static readonly string[] Points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        private sealed class Tick
        {
            public RectTransform Root;
            public Image Line;
            public Text Label;
            public int Degrees;
        }

        private sealed class Pin
        {
            public RectTransform Root;
            public RingGraphic Dot;
            public Text Distance;
        }

        private readonly List<Tick> _ticks = new List<Tick>();
        private readonly List<Pin> _pins = new List<Pin>();
        private GameObject _panel;
        private RectTransform _strip;
        private bool _inGame;

        private float PixelsPerDegree => HudLayout.CompassSize.x * 0.5f / VisibleDegrees;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Compass", transform, 40);
            Image panel = HudLayout.ThemedPanel(canvas.transform, "Compass", HudLayout.PanelSoft);
            HudLayout.Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -HudLayout.CompassTop), HudLayout.CompassSize);
            _panel = panel.gameObject;

            _strip = new GameObject("Strip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            _strip.SetParent(panel.transform, false);
            HudLayout.Fill(_strip);

            for (int degrees = 0; degrees < 360; degrees += Step)
            {
                _ticks.Add(MakeTick(degrees));
            }

            for (int i = 0; i < MaxMarkers; i++)
            {
                _pins.Add(MakePin(i));
            }

            // The fixed pointer in the middle, poking just under the strip.
            ArrowGraphic pointer = new GameObject("Pointer", typeof(RectTransform), typeof(ArrowGraphic)).GetComponent<ArrowGraphic>();
            pointer.transform.SetParent(panel.transform, false);
            pointer.color = HudLayout.Gold;
            pointer.raycastTarget = false;
            HudLayout.Place(pointer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 2f), new Vector2(14f, 10f));
            pointer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);

            _panel.SetActive(false);
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += HandleSpawned;
            LocalPlayer.Despawned += HandleDespawned;
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= HandleSpawned;
            LocalPlayer.Despawned -= HandleDespawned;
        }

        private void HandleSpawned(LocalPlayer player)
        {
            _inGame = true;
        }

        private void HandleDespawned()
        {
            _inGame = false;
        }

        private Tick MakeTick(int degrees)
        {
            Tick tick = new Tick { Degrees = degrees };
            tick.Root = new GameObject("Tick " + degrees, typeof(RectTransform)).GetComponent<RectTransform>();
            tick.Root.SetParent(_strip, false);
            HudLayout.Place(tick.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, HudLayout.CompassSize.y));

            bool point = degrees % 45 == 0;
            bool cardinal = degrees % 90 == 0;
            tick.Line = HudLayout.Box(tick.Root, "Line", point ? HudLayout.Gold : HudLayout.Muted);
            HudLayout.Place(tick.Line.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f),
                new Vector2(2f, point ? 10f : 6f));

            tick.Label = HudLayout.Text(tick.Root, "Label", cardinal ? 22 : point ? 17 : 14,
                degrees == 0 ? new Color(1f, 0.45f, 0.35f) : point ? HudLayout.Parchment : HudLayout.Muted, TextAnchor.MiddleCenter,
                point ? FontStyle.Bold : FontStyle.Normal);
            HudLayout.Place(tick.Label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(48f, 26f));
            tick.Label.text = point ? Points[degrees / 45] : degrees.ToString();
            return tick;
        }

        private Pin MakePin(int index)
        {
            Pin pin = new Pin();
            pin.Root = new GameObject("Marker " + index, typeof(RectTransform)).GetComponent<RectTransform>();
            pin.Root.SetParent(_strip, false);
            HudLayout.Place(pin.Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, HudLayout.CompassSize.y));
            pin.Dot = new GameObject("Dot", typeof(RectTransform), typeof(RingGraphic)).GetComponent<RingGraphic>();
            pin.Dot.transform.SetParent(pin.Root, false);
            pin.Dot.raycastTarget = false;
            HudLayout.Place(pin.Dot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -9f), Vector2.zero);
            pin.Dot.SetShape(6f, 6f);
            Outline outline = pin.Dot.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            pin.Distance = HudLayout.Text(pin.Root, "Distance", 12, HudLayout.Parchment, TextAnchor.LowerCenter, FontStyle.Normal);
            HudLayout.Place(pin.Distance.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(60f, 16f));
            pin.Root.gameObject.SetActive(false);
            return pin;
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            bool menuOpen = MenuManager.Instance != null && MenuManager.Instance.IsOpen;
            bool show = _inGame && view != null && !menuOpen && MenuBackdrop.Instance == null;
            if (_panel.activeSelf != show)
            {
                _panel.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            float heading = Mathf.Repeat(view.transform.eulerAngles.y, 360f);
            float half = HudLayout.CompassSize.x * 0.5f;
            foreach (Tick tick in _ticks)
            {
                float delta = Mathf.DeltaAngle(heading, tick.Degrees);
                bool visible = Mathf.Abs(delta) <= VisibleDegrees + Step;
                if (tick.Root.gameObject.activeSelf != visible)
                {
                    tick.Root.gameObject.SetActive(visible);
                }

                if (visible)
                {
                    tick.Root.anchoredPosition = new Vector2(delta * PixelsPerDegree, 0f);
                }
            }

            IReadOnlyList<MapMarkers.Marker> markers = MapMarkers.All;
            Vector3 here = view.transform.position;
            _order.Clear();
            for (int i = 0; i < _pins.Count; i++)
            {
                Pin pin = _pins[i];
                bool used = i < markers.Count;
                if (pin.Root.gameObject.activeSelf != used)
                {
                    pin.Root.gameObject.SetActive(used);
                }

                if (used)
                {
                    _order.Add(i);
                }
            }

            // Nearest first: it keeps its distance label; a farther marker whose label would print over an earlier one
            // shows only its dot, and dots stacked at the same edge (behind you) step inward so each stays visible.
            _order.Sort((a, b) => Flat(markers[a].Position - here).CompareTo(Flat(markers[b].Position - here)));
            _placed.Clear();
            int leftEdge = 0;
            int rightEdge = 0;
            foreach (int i in _order)
            {
                Pin pin = _pins[i];
                MapMarkers.Marker marker = markers[i];
                Vector3 offset = marker.Position - here;
                offset.y = 0f;
                float bearing = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                float raw = Mathf.DeltaAngle(heading, bearing) * PixelsPerDegree;
                float x = Mathf.Clamp(raw, -half + 10f, half - 10f);
                if (raw <= -half + 10f)
                {
                    x += EdgeStep * leftEdge++;
                }
                else if (raw >= half - 10f)
                {
                    x -= EdgeStep * rightEdge++;
                }

                // The label slides inward near an edge so the whole distance stays on the strip.
                float labelX = Mathf.Clamp(x, -half + LabelWidth * 0.5f, half - LabelWidth * 0.5f);
                bool clear = true;
                foreach (float other in _placed)
                {
                    clear &= Mathf.Abs(other - labelX) >= LabelWidth;
                }

                if (clear)
                {
                    _placed.Add(labelX);
                }

                pin.Root.anchoredPosition = new Vector2(x, 0f);
                pin.Distance.rectTransform.anchoredPosition = new Vector2(labelX - x, 1f);
                pin.Dot.color = marker.Color;
                pin.Distance.enabled = clear;
                pin.Distance.text = Mathf.RoundToInt(offset.magnitude) + " m";
            }
        }

        private static float Flat(Vector3 offset)
        {
            offset.y = 0f;
            return offset.sqrMagnitude;
        }
    }
}
