using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// The spell wheel, to the right of the item hotbar (<see cref="HudLayout"/>): a vertical carousel of the castable
    /// spells. The chosen one sits large and solid in the middle with the cast key on it; the others are smaller and
    /// see-through above (previous) and below (next). Pressing the cycle key (R) rolls the wheel up with a short
    /// animation. Beside it: how to cast and cycle, Favor, the ichor bar, and the blessings (passive sigils, always
    /// on, not on the wheel). Built in code. While the inventory is open, clicking a spell puts its sigil back.
    /// </summary>
    public class SpellHud : MonoBehaviour
    {
        private const float Big = HudLayout.SpellSlot;
        private const float Step = 66f;
        private const float SmallScale = 0.62f;
        private const float SideAlpha = 0.42f;
        private const float Roll = 12f;
        private const float BlessingSize = 30f;
        private static readonly Color EmptyFrame = new Color(0.9f, 0.85f, 0.7f, 0.25f);

        private sealed class SlotView
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Frame;
            public Image Rune;
            public Image Cooldown;
            public Text Name;
            public Text CastKey;
            public float Position;
            public bool Placed;
        }

        private readonly SlotView[] _slots = new SlotView[PlayerMagic.SlotCount];
        private readonly Image[] _blessings = new Image[PlayerMagic.SlotCount];
        private readonly Image[] _blessingOrbs = new Image[PlayerMagic.SlotCount];
        private readonly int[] _blessingSlot = new int[PlayerMagic.SlotCount];
        private readonly List<int> _wheel = new List<int>();
        private RectTransform _root;
        private Image _ichorFill;
        private Text _ichorText;
        private Text _favor;
        private Text _cycleKey;
        private Text _cycleHint;
        private Text _castHint;
        private Text _blessingLabel;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Spell HUD", transform, 36, true);

            // The wheel's middle lines up with the hotbar; it reaches one step above and below.
            _root = new GameObject("Spell Wheel", typeof(RectTransform)).GetComponent<RectTransform>();
            _root.SetParent(canvas.transform, false);
            HudLayout.Place(_root, new Vector2(0.5f, 0f), new Vector2(0f, 0.5f),
                new Vector2(HudLayout.SpellLeft, HudLayout.HotbarY + 20f), new Vector2(Big, Big + Step * 2f));

            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = BuildSlot(i);
            }

            // To the right of the wheel, top to bottom: cycle, cast, Favor, ichor, blessings.
            const float side = Big + 14f;
            _cycleKey = HudLayout.KeyCap(_root, "R", 22f);
            RectTransform cycleCap = (RectTransform)_cycleKey.transform.parent;
            HudLayout.Place(cycleCap, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(side, 62f), cycleCap.sizeDelta);
            _cycleHint = HudLayout.Text(_root, "Cycle Hint", 15, HudLayout.Parchment, TextAnchor.MiddleLeft, FontStyle.Normal);
            HudLayout.Place(_cycleHint.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(side + 30f, 62f),
                new Vector2(130f, 22f));
            _cycleHint.text = "next spell";

            _castHint = HudLayout.Text(_root, "Cast Hint", 15, HudLayout.Parchment, TextAnchor.MiddleLeft, FontStyle.Normal);
            HudLayout.Place(_castHint.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(side, 34f),
                new Vector2(180f, 22f));

            _favor = HudLayout.Text(_root, "Favor", 18, HudLayout.Gold, TextAnchor.MiddleLeft);
            HudLayout.Place(_favor.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(side, 4f),
                new Vector2(180f, 26f));

            Image barBack = HudLayout.Box(_root, "Ichor Back", new Color(0f, 0f, 0f, 0.6f));
            HudLayout.Place(barBack.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(side, -22f),
                new Vector2(160f, 14f));
            _ichorFill = HudLayout.Box(barBack.transform, "Ichor Fill", new Color(0.95f, 0.78f, 0.3f));
            HudLayout.Fill(_ichorFill.rectTransform, 2f);
            _ichorFill.type = Image.Type.Filled;
            _ichorFill.fillMethod = Image.FillMethod.Horizontal;
            _ichorText = HudLayout.Text(barBack.transform, "Ichor Text", 12, new Color(0.15f, 0.1f, 0.03f), TextAnchor.MiddleCenter);
            HudLayout.Fill(_ichorText.rectTransform);
            Destroy(_ichorText.GetComponent<Shadow>());

            _blessingLabel = HudLayout.Text(_root, "Blessings", 12, HudLayout.Muted, TextAnchor.MiddleLeft, FontStyle.Normal);
            HudLayout.Place(_blessingLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(side, -44f),
                new Vector2(160f, 16f));
            _blessingLabel.text = "BLESSINGS (always on)";
            for (int i = 0; i < _blessings.Length; i++)
            {
                _blessings[i] = BuildBlessing(i, side);
            }

            _root.gameObject.SetActive(false);
        }

        private SlotView BuildSlot(int index)
        {
            SlotView view = new SlotView();
            view.Frame = HudLayout.Box(_root, "Spell " + (index + 1), EmptyFrame);
            view.Frame.raycastTarget = true;
            view.Rect = view.Frame.rectTransform;
            HudLayout.Place(view.Rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Big, Big));
            view.Group = view.Frame.gameObject.AddComponent<CanvasGroup>();

            Image inner = HudLayout.Box(view.Frame.transform, "Inner", new Color(0.07f, 0.06f, 0.06f, 0.85f));
            HudLayout.Fill(inner.rectTransform, 3f);

            view.Rune = HudLayout.Box(view.Frame.transform, "Rune", Color.clear);
            HudLayout.Place(view.Rune.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f),
                new Vector2(Big * 0.42f, Big * 0.42f));
            view.Rune.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            view.Cooldown = HudLayout.Box(view.Frame.transform, "Cooldown", new Color(0f, 0f, 0f, 0.65f));
            HudLayout.Fill(view.Cooldown.rectTransform, 3f);
            view.Cooldown.type = Image.Type.Filled;
            view.Cooldown.fillMethod = Image.FillMethod.Vertical;
            view.Cooldown.fillOrigin = 0;

            view.Name = HudLayout.Text(view.Frame.transform, "Name", 14, HudLayout.Parchment, TextAnchor.LowerCenter);
            HudLayout.Place(view.Name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f),
                new Vector2(Big - 4f, 18f));
            view.Name.horizontalOverflow = HorizontalWrapMode.Overflow;

            // The cast key, shown only on the chosen spell.
            view.CastKey = HudLayout.KeyCap(view.Frame.transform, "F", 22f);
            RectTransform cap = (RectTransform)view.CastKey.transform.parent;
            HudLayout.Place(cap, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -4f), cap.sizeDelta);

            Button button = view.Frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int slot = index;
            button.onClick.AddListener(() => ClickSlot(slot));
            return view;
        }

        private Image BuildBlessing(int index, float side)
        {
            Image frame = HudLayout.Box(_root, "Blessing " + (index + 1), HudLayout.Gold);
            frame.raycastTarget = true;
            HudLayout.Place(frame.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(side + index * (BlessingSize + 6f), -70f), new Vector2(BlessingSize, BlessingSize));
            Image inner = HudLayout.Box(frame.transform, "Inner", new Color(0.07f, 0.06f, 0.06f, 0.85f));
            HudLayout.Fill(inner.rectTransform, 2f);
            Image orb = HudLayout.Box(frame.transform, "Orb", Color.white);
            HudLayout.Fill(orb.rectTransform, 8f);
            _blessingOrbs[index] = orb;
            Button button = frame.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => ClickSlot(_blessingSlot[index]));
            frame.gameObject.SetActive(false);
            return frame;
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
            else if (magic.IsCastable(slot))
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
            _wheel.Clear();
            if (magic != null)
            {
                for (int i = 0; i < PlayerMagic.SlotCount; i++)
                {
                    if (magic.GetSigil(i) != null)
                    {
                        any = true;
                        if (magic.IsCastable(i))
                        {
                            _wheel.Add(i);
                        }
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
            int chosenAt = _wheel.IndexOf(magic.SelectedSlot);
            float blend = 1f - Mathf.Exp(-Roll * Time.unscaledDeltaTime);
            for (int i = 0; i < _slots.Length; i++)
            {
                DrawSlot(magic, i, chosenAt, blend, castKey);
            }

            DrawBlessings(magic);

            float max = magic.IchorMax;
            _ichorFill.fillAmount = max > 0f ? Mathf.Clamp01(magic.Ichor / max) : 0f;
            _ichorText.text = $"ICHOR {magic.Ichor:0}/{max:0}";
            _favor.text = $"<size=12><color=#B8AE98>FAVOR</color></size> {HudLayout.Roman(magic.Favor)}";

            // The cycle hint only matters with two or more spells on the wheel.
            bool canCycle = _wheel.Count > 1;
            _cycleKey.transform.parent.gameObject.SetActive(canCycle);
            _cycleHint.gameObject.SetActive(canCycle);
            if (_cycleKey.text != cycleKey)
            {
                _cycleKey.text = cycleKey;
            }

            ItemDefinition current = chosenAt >= 0 ? magic.GetSigil(magic.SelectedSlot) : null;
            _castHint.text = current == null ? string.Empty
                : SpellBook.Get(current.God).Kind == SpellKind.Beam ? $"hold {castKey} to channel" : $"tap {castKey} to cast";
        }

        // One spell on the wheel: its place (0 the middle, -1 above, +1 below) glides, so R rolls the wheel.
        private void DrawSlot(PlayerMagic magic, int slot, int chosenAt, float blend, string castKey)
        {
            SlotView view = _slots[slot];
            int at = _wheel.IndexOf(slot);
            if (at < 0 || chosenAt < 0)
            {
                view.Frame.gameObject.SetActive(false);
                view.Placed = false;
                return;
            }

            // Place on the wheel relative to the chosen one: the next is below, the one before is above.
            int count = _wheel.Count;
            int offset = (at - chosenAt + count) % count;
            float target = offset == 0 ? 0f : offset == count - 1 && count > 2 ? -1f : offset;
            if (!view.Placed)
            {
                view.Position = target;
                view.Placed = true;
            }
            else if (Mathf.Abs(target - view.Position) > 1.5f)
            {
                // Rolling past the end: it comes round from the far side instead of sliding across the middle.
                view.Position = target + Mathf.Sign(target - view.Position);
            }

            view.Position = Mathf.Lerp(view.Position, target, blend);
            float distance = Mathf.Abs(view.Position);
            view.Frame.gameObject.SetActive(true);
            view.Rect.anchoredPosition = new Vector2(0f, -view.Position * Step);
            view.Rect.localScale = Vector3.one * Mathf.Lerp(1f, SmallScale, Mathf.Clamp01(distance));
            view.Group.alpha = Mathf.Lerp(1f, SideAlpha, Mathf.Clamp01(distance)) * Mathf.Clamp01(2f - distance);
            if (offset == 0)
            {
                view.Rect.SetAsLastSibling();
            }

            bool selected = offset == 0;
            ItemDefinition sigil = magic.GetSigil(slot);
            SpellBook.Spell spell = SpellBook.Get(sigil.God);
            view.Frame.color = selected ? HudLayout.Gold : EmptyFrame;
            view.CastKey.transform.parent.gameObject.SetActive(selected);
            if (view.CastKey.text != castKey)
            {
                view.CastKey.text = castKey;
            }

            view.Rune.color = spell.Color;
            // Only the chosen spell is named: the shrunken previews would be unreadable.
            view.Name.gameObject.SetActive(selected);
            view.Name.text = spell.Name;
            view.Name.color = selected ? HudLayout.Parchment : HudLayout.Muted;
            float left = magic.GetCooldownLeft(slot);
            view.Cooldown.fillAmount = spell.Cooldown > 0f ? Mathf.Clamp01(left / spell.Cooldown) : 0f;
        }

        private void DrawBlessings(PlayerMagic magic)
        {
            int shown = 0;
            for (int i = 0; i < PlayerMagic.SlotCount; i++)
            {
                ItemDefinition sigil = magic.GetSigil(i);
                bool passive = sigil != null && !magic.IsCastable(i);
                Image frame = _blessings[shown];
                if (!passive)
                {
                    continue;
                }

                frame.gameObject.SetActive(true);
                _blessingOrbs[shown].color = SpellBook.Get(sigil.God).Color;
                _blessingSlot[shown] = i;
                shown++;
            }

            for (int i = shown; i < _blessings.Length; i++)
            {
                _blessings[i].gameObject.SetActive(false);
            }

            _blessingLabel.gameObject.SetActive(shown > 0);
        }
    }
}
