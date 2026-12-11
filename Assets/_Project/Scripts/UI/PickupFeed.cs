using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A short list at the side of the screen of what you just gained. While the inventory is open it moves into the
    /// free space left of the window (or, on a narrow screen, inside the window's right edge), so it never covers or
    /// pokes out of the window.
    /// </summary>
    public class PickupFeed : MonoBehaviour
    {
        [SerializeField] private PickupFeedRow[] _rows;
        [SerializeField, Min(0.5f)] private float _visibleTime = 2.5f;
        [SerializeField, Min(0.1f)] private float _fadeTime = 0.5f;
        [Tooltip("Gap kept between the feed and the inventory window or the screen edge, in screen pixels at 1080p.")]
        [SerializeField, Min(0f)] private float _margin = 16f;

        private Vector2[] _homes;
        private float _shift;

        private PlayerInventory _inventory;
        private int[] _totals;
        private bool _isDirty;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            ClearRows();
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            Unsubscribe();
        }

        private void Attach(LocalPlayer player)
        {
            _inventory = player.Inventory;
            _totals = new int[_inventory.Database.Items.Count];
            for (int i = 0; i < _totals.Length; i++)
            {
                _totals[i] = _inventory.GetTotal(_inventory.Database.Items[i]);
            }

            _isDirty = false;
            _inventory.Changed += MarkDirty;
        }

        private void Detach()
        {
            Unsubscribe();
            ClearRows();
        }

        private void Unsubscribe()
        {
            if (_inventory != null)
            {
                _inventory.Changed -= MarkDirty;
                _inventory = null;
            }
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        // Counted once at the end of the frame: moving an item between slots arrives as two
        // changes, and halfway through it looks as if you have gained one.
        private void LateUpdate()
        {
            if (_inventory != null && _isDirty)
            {
                _isDirty = false;
                CountGains();
            }

            KeepClearOfInventory();

            foreach (PickupFeedRow row in _rows)
            {
                if (row.Item == null)
                {
                    continue;
                }

                float left = _visibleTime - (Time.time - row.ShownAt);
                if (left <= 0f)
                {
                    row.Clear();
                }
                else
                {
                    row.Fade(Mathf.Clamp01(left / _fadeTime));
                }
            }
        }

        // Slides every row sideways by the same amount: none while the inventory is closed.
        private void KeepClearOfInventory()
        {
            if (_rows == null || _rows.Length == 0)
            {
                return;
            }

            if (_homes == null)
            {
                _homes = new Vector2[_rows.Length];
                for (int i = 0; i < _rows.Length; i++)
                {
                    _homes[i] = ((RectTransform)_rows[i].transform).anchoredPosition;
                }
            }

            float shift = 0f;
            Rect window = InventoryPanel.WindowScreenRect;
            Canvas canvas = GetComponentInParent<Canvas>();
            if (window.width > 0f && canvas != null)
            {
                float scale = canvas.rootCanvas.scaleFactor;
                float margin = _margin * Screen.height / 1080f;

                // The rows' span on the screen where they normally sit.
                float left = float.MaxValue, right = float.MinValue;
                Vector3[] corners = new Vector3[4];
                for (int i = 0; i < _rows.Length; i++)
                {
                    RectTransform rect = (RectTransform)_rows[i].transform;
                    Vector2 now = rect.anchoredPosition;
                    rect.anchoredPosition = _homes[i];
                    rect.GetWorldCorners(corners);
                    rect.anchoredPosition = now;
                    left = Mathf.Min(left, corners[0].x);
                    right = Mathf.Max(right, corners[2].x);
                }

                float width = right - left;
                bool overlaps = right > window.xMin && left < window.xMax;
                if (overlaps)
                {
                    float pixels = window.xMin - 2f * margin >= width
                        ? window.xMin - margin - right       // to the left of the window
                        : window.xMax - margin - right;      // tucked inside its right edge
                    shift = pixels / Mathf.Max(0.01f, scale);
                }
            }

            if (Mathf.Approximately(shift, _shift))
            {
                return;
            }

            _shift = shift;
            for (int i = 0; i < _rows.Length; i++)
            {
                ((RectTransform)_rows[i].transform).anchoredPosition = _homes[i] + new Vector2(shift, 0f);
            }
        }

        private void CountGains()
        {
            for (int i = 0; i < _totals.Length; i++)
            {
                ItemDefinition item = _inventory.Database.Items[i];
                int total = _inventory.GetTotal(item);
                if (total > _totals[i])
                {
                    Announce(item, total - _totals[i]);
                }

                _totals[i] = total;
            }
        }

        // Adds to the line already showing this item, or takes a free or the oldest line.
        private void Announce(ItemDefinition item, int amount)
        {
            PickupFeedRow chosen = _rows[0];
            foreach (PickupFeedRow row in _rows)
            {
                if (row.Item == item)
                {
                    row.Show(item, row.Amount + amount);
                    return;
                }

                if (chosen.Item != null && (row.Item == null || row.ShownAt < chosen.ShownAt))
                {
                    chosen = row;
                }
            }

            chosen.Show(item, amount);
        }

        private void ClearRows()
        {
            foreach (PickupFeedRow row in _rows)
            {
                if (row != null)
                {
                    row.Clear();
                }
            }
        }
    }
}
