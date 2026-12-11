using System.Collections.Generic;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The alive counter as a row of golden threads hanging from a rod, one per contestant. When someone dies a thread
    /// snaps: its lower part falls away and fades, and the short end left on the rod turns crimson and dangles,
    /// swaying. Threads snap from the right. Used by the status panel; call <see cref="Set"/> every frame.
    /// </summary>
    public class ThreadRow : MonoBehaviour
    {
        private const float StubShare = 0.34f;
        private const float FallSeconds = 0.8f;

        private class Thread
        {
            public RectTransform Pivot;
            public Image Line;
            public Image Fallen;
            public float SnappedAt = -1f;
        }

        private readonly List<Thread> _threads = new List<Thread>();
        private RectTransform _rect;
        private Image _rod;
        private int _total = -1;
        private int _alive = -1;

        private static readonly Color Gold = new Color(1f, 0.82f, 0.36f);
        private static readonly Color Cut = new Color(0.72f, 0.2f, 0.18f);

        /// <summary>Makes a thread row inside a parent, filling the given rectangle.</summary>
        public static ThreadRow Create(Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            RectTransform rect = new GameObject("Threads", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            HudLayout.Place(rect, anchor, pivot, position, size);
            ThreadRow row = rect.gameObject.AddComponent<ThreadRow>();
            row._rect = rect;
            row._rod = HudLayout.Box(rect, "Rod", HudLayout.GoldLine);
            RectTransform rod = row._rod.rectTransform;
            rod.anchorMin = new Vector2(0f, 1f);
            rod.anchorMax = new Vector2(1f, 1f);
            rod.pivot = new Vector2(0.5f, 1f);
            rod.anchoredPosition = Vector2.zero;
            rod.sizeDelta = new Vector2(0f, 2f);
            return row;
        }

        /// <summary>How many threads in all, and how many are still whole.</summary>
        public void Set(int alive, int total)
        {
            total = Mathf.Clamp(total, 0, 32);
            alive = Mathf.Clamp(alive, 0, total);
            if (total != _total || alive > _alive)
            {
                Build(total);
                _alive = total;
            }

            // Snap from the right, one per death.
            for (int i = alive; i < _alive; i++)
            {
                Snap(_threads[i]);
            }

            _alive = alive;
        }

        private void Build(int total)
        {
            foreach (Thread thread in _threads)
            {
                Destroy(thread.Pivot.gameObject);
            }

            _threads.Clear();
            _total = total;
            float width = _rect.rect.width;
            float spacing = total > 0 ? Mathf.Min(14f, width / total) : 0f;
            float start = width - spacing * total + spacing * 0.5f;
            for (int i = 0; i < total; i++)
            {
                RectTransform pivot = new GameObject("Thread " + i, typeof(RectTransform)).GetComponent<RectTransform>();
                pivot.SetParent(_rect, false);
                pivot.anchorMin = pivot.anchorMax = new Vector2(0f, 1f);
                pivot.pivot = new Vector2(0.5f, 1f);
                pivot.anchoredPosition = new Vector2(start + i * spacing, -1f);
                pivot.sizeDelta = new Vector2(2f, Length);

                Image line = HudLayout.Box(pivot, "Line", Gold);
                RectTransform l = line.rectTransform;
                l.anchorMin = l.anchorMax = new Vector2(0.5f, 1f);
                l.pivot = new Vector2(0.5f, 1f);
                l.anchoredPosition = Vector2.zero;
                l.sizeDelta = new Vector2(2f, Length);

                // A small weight at the end, like a spindle.
                Image knot = HudLayout.Box(line.transform, "Knot", Gold);
                RectTransform k = knot.rectTransform;
                k.anchorMin = k.anchorMax = new Vector2(0.5f, 0f);
                k.pivot = new Vector2(0.5f, 0.5f);
                k.anchoredPosition = Vector2.zero;
                k.sizeDelta = new Vector2(4f, 4f);

                _threads.Add(new Thread { Pivot = pivot, Line = line });
            }
        }

        private float Length => Mathf.Max(8f, _rect.rect.height - 2f);

        private void Snap(Thread thread)
        {
            if (thread.SnappedAt >= 0f)
            {
                return;
            }

            thread.SnappedAt = Time.unscaledTime;
            float stub = Length * StubShare;

            // The piece that falls away, from the cut down.
            Image fallen = HudLayout.Box(thread.Pivot, "Fallen", Gold);
            RectTransform f = fallen.rectTransform;
            f.anchorMin = f.anchorMax = new Vector2(0.5f, 1f);
            f.pivot = new Vector2(0.5f, 1f);
            f.anchoredPosition = new Vector2(0f, -stub);
            f.sizeDelta = new Vector2(2f, Length - stub);
            thread.Fallen = fallen;

            thread.Line.rectTransform.sizeDelta = new Vector2(2f, stub);
            thread.Line.color = Cut;
            Transform knot = thread.Line.transform.Find("Knot");
            if (knot != null)
            {
                knot.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < _threads.Count; i++)
            {
                Thread thread = _threads[i];
                if (thread.SnappedAt < 0f)
                {
                    // Whole threads stir a little, each in its own time.
                    thread.Pivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 1.3f + i * 1.7f) * 1.2f);
                    continue;
                }

                float age = now - thread.SnappedAt;

                // The cut end swings hard, then keeps dangling gently.
                float swing = Mathf.Sin(age * 7f + i) * 22f * Mathf.Exp(-age * 2.2f) + Mathf.Sin(now * 1.6f + i * 1.3f) * 5f;
                thread.Pivot.localRotation = Quaternion.Euler(0f, 0f, swing);

                if (thread.Fallen != null)
                {
                    float t = age / FallSeconds;
                    if (t >= 1f)
                    {
                        Destroy(thread.Fallen.gameObject);
                        thread.Fallen = null;
                        continue;
                    }

                    float stub = Length * StubShare;
                    thread.Fallen.rectTransform.anchoredPosition = new Vector2(t * 3f, -stub - 4f - t * t * 26f);
                    thread.Fallen.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -swing - t * 25f);
                    thread.Fallen.color = new Color(Gold.r, Gold.g, Gold.b, 1f - t);
                }
            }
        }
    }
}
