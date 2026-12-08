using SurvivalGame.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// One line of the pickup feed: an icon and "+3 Wood".
    /// </summary>
    public class PickupFeedRow : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _icon;
        [SerializeField] private Text _text;

        /// <summary>The item on this line, or null while the line is unused.</summary>
        public ItemDefinition Item { get; private set; }

        public int Amount { get; private set; }

        public float ShownAt { get; private set; }

        public void Show(ItemDefinition item, int amount)
        {
            Item = item;
            Amount = amount;
            ShownAt = Time.time;
            _icon.sprite = item.Icon;
            _text.text = $"+{amount}  {item.DisplayName}";
            _group.alpha = 1f;
        }

        public void Clear()
        {
            Item = null;
            _group.alpha = 0f;
        }

        public void Fade(float alpha)
        {
            _group.alpha = alpha;
        }
    }
}
