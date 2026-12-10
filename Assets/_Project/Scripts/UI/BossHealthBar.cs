using SurvivalGame.AI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The boss bar at the top of the screen while the Minotaur is alive: its name and phase, a wide health bar
    /// with a notch where each phase begins, and a short status line (it is open to attack, or it can't be hurt).
    /// Builds its own canvas; lives on the Match object.
    /// </summary>
    public class BossHealthBar : MonoBehaviour
    {
        private const float Width = 760f;

        private static readonly Color Gold = new Color(0.9f, 0.7f, 0.2f);

        private GameObject _root;
        private RectTransform _fill;
        private RectTransform _ghost;
        private Image _fillImage;
        private Text _name;
        private Text _status;
        private float _shown = 1f;
        private float _ghostValue = 1f;
        private Font _font;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            _root.SetActive(false);
        }

        private void Update()
        {
            MinotaurBoss boss = MinotaurBoss.Active;
            bool visible = boss != null && boss.IsSpawned && !boss.IsDead && boss.Action != BossAction.Awaken;
            if (boss != null && boss.IsSpawned && boss.Action == BossAction.Awaken)
            {
                visible = true;
            }

            if (_root.activeSelf != visible)
            {
                _root.SetActive(visible);
                if (visible)
                {
                    _shown = 1f;
                    _ghostValue = 1f;
                }
            }

            if (!visible)
            {
                return;
            }

            float value = Mathf.Clamp01(boss.HealthNormalized);
            _shown = Mathf.MoveTowards(_shown, value, Time.deltaTime * 1.5f);
            _ghostValue = Mathf.MoveTowards(_ghostValue, value, Time.deltaTime * 0.25f);
            _fill.anchorMax = new Vector2(_shown, 1f);
            _ghost.anchorMax = new Vector2(Mathf.Max(_ghostValue, _shown), 1f);

            string[] phases = { string.Empty, "I", "II", "III" };
            _name.text = $"THE MINOTAUR   -   Phase {phases[Mathf.Clamp(boss.Phase, 1, 3)]}";

            string status = string.Empty;
            Color statusColor = Color.white;
            Color bar = new Color(0.78f, 0.12f, 0.1f);
            switch (boss.Action)
            {
                case BossAction.Awaken:
                case BossAction.Roar:
                    status = "It cannot be hurt now";
                    statusColor = new Color(0.8f, 0.8f, 0.9f);
                    bar = new Color(0.55f, 0.55f, 0.65f);
                    break;
                case BossAction.Stunned:
                    status = "STUNNED - strike now! (+50% damage)";
                    statusColor = new Color(1f, 0.9f, 0.3f);
                    bar = new Color(1f, 0.75f, 0.15f);
                    break;
                default:
                    if (boss.IsOpening)
                    {
                        status = "OPENING - strike now! (+50% damage)";
                        statusColor = new Color(1f, 0.9f, 0.3f);
                        bar = new Color(1f, 0.6f, 0.15f);
                    }
                    else if (boss.Action == BossAction.Slam)
                    {
                        status = "Slam: leave the red circle (it cannot be blocked)";
                        statusColor = new Color(1f, 0.55f, 0.45f);
                    }
                    else if (boss.Action == BossAction.Charge)
                    {
                        status = "Charge: step out of the red line";
                        statusColor = new Color(1f, 0.55f, 0.45f);
                    }
                    else if (boss.Action == BossAction.Cleave)
                    {
                        status = "Cleave: block, parry (it stuns it) or back away";
                        statusColor = new Color(1f, 0.75f, 0.45f);
                    }

                    break;
            }

            _fillImage.color = bar;
            _status.text = status;
            _status.color = statusColor;
        }

        private void Build()
        {
            GameObject canvasObject = new GameObject("Boss Bar", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _root = canvasObject;

            RectTransform frame = Image(canvasObject.transform, "Frame", new Color(0f, 0f, 0f, 0.7f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(Width + 8f, 30f));
            Outline outline = frame.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.7f);
            outline.effectDistance = new Vector2(2f, -2f);

            _ghost = Image(frame, "Ghost", new Color(1f, 1f, 1f, 0.45f)).rectTransform;
            Fill(_ghost);
            Image fill = Image(frame, "Fill", new Color(0.78f, 0.12f, 0.1f));
            _fillImage = fill;
            _fill = fill.rectTransform;
            Fill(_fill);

            // A notch where phase 2 and phase 3 begin.
            foreach (float at in new[] { 0.66f, 0.33f })
            {
                RectTransform notch = Image(frame, "Notch", new Color(1f, 1f, 1f, 0.9f)).rectTransform;
                notch.anchorMin = new Vector2(at, 0f);
                notch.anchorMax = new Vector2(at, 1f);
                notch.sizeDelta = new Vector2(3f, 0f);
            }

            _name = Label(canvasObject.transform, "Name", 26, FontStyle.Bold, Gold);
            Anchor(_name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(Width, 36f));
            _status = Label(canvasObject.transform, "Status", 20, FontStyle.Bold, Color.white);
            Anchor(_status.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -232f), new Vector2(Width + 200f, 30f));
        }

        private static Image Image(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(Transform parent, string name, int size, FontStyle style, Color color)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(3f, 3f);
            rect.offsetMax = new Vector2(-3f, -3f);
        }
    }
}
