using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A short list at the side of the screen of what you just gained.
    /// </summary>
    public class PickupFeed : MonoBehaviour
    {
        [SerializeField] private PickupFeedRow[] _rows;
        [SerializeField, Min(0.5f)] private float _visibleTime = 2.5f;
        [SerializeField, Min(0.1f)] private float _fadeTime = 0.5f;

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
