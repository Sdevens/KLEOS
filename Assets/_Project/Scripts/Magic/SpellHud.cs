using SurvivalGame.Inventory;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// The spell bar, to the right of the item hotbar (<see cref="HudLayout"/>): three slots (the chosen one outlined
    /// in gold with the cast key on it), a key hint for picking the next spell, the ichor bar under the slots and
    /// Favor beside them. Spells are picked with the cycle key, never with number keys, so the slots carry no numbers.
    /// Built in code. While the inventory is open, clicking a slot puts its sigil back in the pouch.
    /// </summary>
    public class SpellHud : MonoBehaviour
    {
        private const float Slot = HudLayout.SpellSlot;
        private const float Gap = HudLayout.SpellGap;
        private static readonly Color EmptyFrame = new Color(0.9f, 0.85f, 0.7f, 0.25f);

        private sealed class SlotView
        {
            public Image Frame;
            public Image Rune;
            public Image Cooldown;
            public Text Name;
            public Text CastKey;
        }

        private readonly SlotView[] _slots = new SlotView[PlayerMagic.SlotCount];
        private RectTransform _root;
        private Image _ichorFill;
        private Text _ichorText;
        private Text _favor;
        private Text _cycleKey;
        private Text _cycleHint;
        private Text _castHint;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Spell HUD", transform, 36, true);

            float width = PlayerMagic.SlotCount * Slot + (PlayerMagic.SlotCount - 1) * Gap;
            _root = new GameObject("Spell Bar", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvas.transform, false);
            HudLayout.Place(_root, new Vector2(0.5f, 0f), new Vector2(0f, 0.5f),
                new Vector2(HudLayout.SpellLeft, HudLayout.HotbarY), new Vector2(width, Slot));

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = BuildSlot(i);
            }

            // Ichor: a thin gold bar under the slots, with its number on it.
            Image barBack = HudLayout.Box(_root, "Ichor Back", new Color(0f, 0f, 0f, 0.6f));
            HudLayout.Place(barBack.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, -8f),
                new Vector2(width, 14f));
            _ichorFill = HudLayout.Box(barBack.transform, "Ichor Fill", new Color(0.95f, 0.78f, 0.3f));
            HudLayout.Fill(_ichorFill.rectTransform, 2f);
            _ichorFill.type = Image.Type.Filled;
            _ichorFill.fillMethod = Image.FillMethod.Horizontal;
            _ichorText = HudLayout.Text(barBack.transform, "Ichor Text", 12, new Color(0.15f, 0.1f, 0.03f),
                TextAnchor.MiddleCenter);
            HudLayout.Fill(_ichorText.rectTransform);
            Destroy(_ichorText.GetComponent<Shadow>());

            // Above the slots: how to pick the next spell, and how to cast the chosen one.
            _cycleKey = HudLayout.KeyCap(_root, "R", 22f);
            RectTransform cycleCap = (RectTransform)_cycleKey.transform.parent;
            HudLayout.Place(cycleCap, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 8f), cycleCap.sizeDelta);
            _cycleHint = HudLayout.Text(_root, "Cycle Hint", 15, HudLayout.Parchment, TextAnchor.MiddleLeft, FontStyle.Normal);
            HudLayout.Place(_cycleHint.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(30f, 8f),
                new Vector2(90f, 22f));
            _cycleHint.text = "next spell";
            _castHint = HudLayout.Text(_root, "Cast Hint", 15, HudLayout.Parchment, TextAnchor.MiddleRight, FontStyle.Normal);
            HudLayout.Place(_castHint.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 8f),
                new Vector2(150f, 22f));

            // Favor sits to the right of the slots, as a Roman numeral.
            _favor = HudLayout.Text(_root, "Favor", 20, HudLayout.Gold, TextAnchor.MiddleLeft);
            HudLayout.Place(_favor.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f),
                new Vector2(110f, Slot));

            _root.gameObject.SetActive(false);
        }

        private SlotView BuildSlot(int index)
        {
            SlotView view = new SlotView();
            view.Frame = HudLayout.Box(_root, "Spell Slot " + (index + 1), EmptyFrame);
            view.Frame.raycastTarget = true;
            HudLayout.Place(view.Frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(index * (Slot + Gap), 0f), new Vector2(Slot, Slot));

            Image inner = HudLayout.Box(view.Frame.transform, "Inner", new Color(0.07f, 0.06f, 0.06f, 0.85f));
            HudLayout.Fill(inner.rectTransform, 3f);

            view.Rune = HudLayout.Box(view.Frame.transform, "Rune", Color.clear);
            HudLayout.Place(view.Rune.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f),
                new Vector2(Slot * 0.42f, Slot * 0.42f));
            view.Rune.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            view.Cooldown = HudLayout.Box(view.Frame.transform, "Cooldown", new Color(0f, 0f, 0f, 0.65f));
            HudLayout.Fill(view.Cooldown.rectTransform, 3f);
            view.Cooldown.type = Image.Type.Filled;
            view.Cooldown.fillMethod = Image.FillMethod.Vertical;
            view.Cooldown.fillOrigin = 0;

            view.Name = HudLayout.Text(view.Frame.transform, "Name", 12, HudLayout.Parchment, TextAnchor.LowerCenter);
            HudLayout.Place(view.Name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f),
                new Vector2(Slot - 4f, 18f));
            view.Name.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The cast key, shown only on the chosen slot.
            view.CastKey = HudLayout.KeyCap(view.Frame.transform, "F", 20f);
            RectTransform cap = (RectTransform)view.CastKey.transform.parent;
            HudLayout.Place(cap, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -4f), cap.sizeDelta);

            Button button = view.Frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int slot = index;
            button.onClick.AddListener(() => ClickSlot(slot));
            return view;
        }

        private static void ClickSlot(int slot)
        {
            PlayerMagic magic = PlayerMagic.Local;
            if (magic == null)
            {
                return;
            }

            if (InventoryPanel.IsShown)
            {
                magic.RequestUnequip(slot);
            }
            else if (magic.GetSigil(slot) != null)
            {
                magic.Select(slot);
            }
        }

        /// <summary>A short notice (Favor changes and the like). Goes to the shared toast list.</summary>
        public static void Notice(string text)
        {
            HudMessages.Notify(text, HudTone.Gold);
        }

        private void Update()
        {
            PlayerMagic magic = PlayerMagic.Local;
            bool any = false;
            int equipped = 0;
            if (magic != null)
            {
                for (int i = 0; i < PlayerMagic.SlotCount; i++)
                {
                    if (magic.GetSigil(i) != null)
                    {
                        any = true;
                        equipped++;
                    }
                }
            }

            // Hidden until the first sigil is equipped, so players without magic see nothing new.
            bool menuOpen = SurvivalGame.Menus.MenuManager.Instance != null && SurvivalGame.Menus.MenuManager.Instance.IsOpen;
            bool isShown = magic != null && (any || magic.Favor > 1) && !menuOpen;
            if (_root.gameObject.activeSelf != isShown)
            {
                _root.gameObject.SetActive(isShown);
            }

            if (!isShown)
            {
                return;
            }

            string castKey = KeyNames.Of("CastSpell", "F");
            string cycleKey = KeyNames.Of("CycleSpell", "R");
            for (int i = 0; i < _slots.Length; i++)
            {
                SlotView view = _slots[i];
                ItemDefinition sigil = magic.GetSigil(i);
                bool selected = i == magic.SelectedSlot && sigil != null;
                view.Frame.color = selected ? HudLayout.Gold : EmptyFrame;
                view.CastKey.transform.parent.gameObject.SetActive(selected);
                if (view.CastKey.text != castKey)
                {
                    view.CastKey.text = castKey;
                }

                if (sigil == null)
                {
                    view.Rune.color = Color.clear;
                    view.Name.text = string.Empty;
                    view.Cooldown.fillAmount = 0f;
                    continue;
                }

                SpellBook.Spell spell = SpellBook.Get(sigil.God);
                view.Rune.color = spell.Color;
                view.Name.text = spell.Name;
                view.Name.color = selected ? HudLayout.Parchment : HudLayout.Muted;
                float left = magic.GetCooldownLeft(i);
                view.Cooldown.fillAmount = spell.Cooldown > 0f ? Mathf.Clamp01(left / spell.Cooldown) : 0f;
            }

            float max = magic.IchorMax;
            _ichorFill.fillAmount = max > 0f ? Mathf.Clamp01(magic.Ichor / max) : 0f;
            _ichorText.text = $"ICHOR {magic.Ichor:0}/{max:0}";
            _favor.text = $"<size=13><color=#B8AE98>FAVOR</color></size>\n{HudLayout.Roman(magic.Favor)}";

            // The cycle hint only matters with two or more spells to choose from.
            bool canCycle = equipped > 1;
            _cycleKey.transform.parent.gameObject.SetActive(canCycle);
            _cycleHint.gameObject.SetActive(canCycle);
            if (_cycleKey.text != cycleKey)
            {
                _cycleKey.text = cycleKey;
            }

            ItemDefinition current = magic.GetSigil(magic.SelectedSlot);
            _castHint.text = current == null ? string.Empty
                : SpellBook.Get(current.God).Kind == SpellKind.Beam ? $"hold {castKey} to channel" : $"tap {castKey} to cast";
        }
    }
}
