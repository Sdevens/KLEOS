using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// The numbers of every spell. A new god needs a line here, a case in <see cref="PlayerMagic"/> for what it does
    /// and a sigil item (made by MagicBuilder); the HUD, shops, bots and glow follow from this table.
    /// Beam costs are per second held; bolts and tacticals cost once per cast.
    /// </summary>
    public static class SpellBook
    {
        public readonly struct Spell
        {
            public Spell(God god, string name, SpellKind kind, Color color, float cost, float cooldown, float damage,
                float range, string text)
            {
                God = god;
                Name = name;
                Kind = kind;
                Color = color;
                Cost = cost;
                Cooldown = cooldown;
                Damage = damage;
                Range = range;
                Text = text;
            }

            public God God { get; }
            public string Name { get; }
            public SpellKind Kind { get; }
            public Color Color { get; }
            /// <summary>Ichor per second (beams) or per cast.</summary>
            public float Cost { get; }
            public float Cooldown { get; }
            /// <summary>Damage per second (beams) or per hit.</summary>
            public float Damage { get; }
            public float Range { get; }
            public string Text { get; }
        }

        private static readonly Spell None = new Spell(God.None, "Empty", SpellKind.Tactical, Color.gray, 0f, 0f, 0f, 0f, string.Empty);

        private static readonly Spell[] Spells =
        {
            None,
            new Spell(God.Hephaestus, "Forge Fire", SpellKind.Beam, new Color(1f, 0.45f, 0.1f), 20f, 0.4f, 24f, 9f,
                "Hold R: a short-range flamethrower cone. Damage builds while it stays on target. Sets Demeter's vines on fire."),
            new Spell(God.Apollo, "Sun Bolt", SpellKind.Bolt, new Color(1f, 0.9f, 0.3f), 16f, 0.7f, 24f, 70f,
                "Tap R: a fast bolt of sunlight."),
            new Spell(God.Hermes, "Swift Step", SpellKind.Tactical, new Color(0.4f, 0.9f, 1f), 22f, 2.5f, 0f, 9f,
                "Tap R: blink a short way in the direction you are moving."),
            new Spell(God.Demeter, "Grasping Vines", SpellKind.Tactical, new Color(0.4f, 0.85f, 0.3f), 30f, 6f, 20f, 28f,
                "Tap R: vines root an enemy where they stand. Fire burns them away and hurts whoever they held."),
            new Spell(God.Zeus, "Thunder", SpellKind.Beam, new Color(0.75f, 0.8f, 1f), 28f, 0.5f, 28f, 30f,
                "Hold R: a lightning beam that arcs to a second target nearby. At full charge it stuns."),
        };

        public static Spell Get(God god)
        {
            int index = (int)god;
            return index > 0 && index < Spells.Length ? Spells[index] : None;
        }

        /// <summary>Favor (1 to 5) scales damage, ichor pool and refill.</summary>
        public static float DamageMultiplier(int favor)
        {
            return 1f + 0.15f * (Mathf.Clamp(favor, 1, 5) - 1);
        }

        public static float IchorPool(int favor)
        {
            return 100f + 20f * (Mathf.Clamp(favor, 1, 5) - 1);
        }

        public static float IchorRefill(int favor)
        {
            return 5f + 1.5f * (Mathf.Clamp(favor, 1, 5) - 1);
        }
    }
}
