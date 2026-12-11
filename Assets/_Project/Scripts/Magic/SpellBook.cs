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
        // Okabe-Ito colors: orange, yellow, sky blue, bluish green, white-lavender stays far from the others.
        private static Color ColorblindColor(God god, Color fallback)
        {
            switch (god)
            {
                case God.Hephaestus: return new Color(0.84f, 0.37f, 0f);
                case God.Apollo: return new Color(0.94f, 0.89f, 0.26f);
                case God.Hermes: return new Color(0.34f, 0.71f, 0.91f);
                case God.Demeter: return new Color(0f, 0.62f, 0.45f);
                case God.Zeus: return new Color(0.8f, 0.47f, 0.65f);
                case God.Artemis: return new Color(0.9f, 0.9f, 0.9f);
                case God.Athena: return new Color(0.6f, 0.6f, 0.2f);
                case God.Ares: return new Color(0.55f, 0.1f, 0.1f);
                case God.Poseidon: return new Color(0f, 0.45f, 0.7f);
                case God.Hades: return new Color(0.35f, 0.2f, 0.5f);
                case God.Heracles: return new Color(0.7f, 0.5f, 0.2f);
                case God.Atalanta: return new Color(0.6f, 0.85f, 0.75f);
                case God.Asclepius: return new Color(0.95f, 0.6f, 0.75f);
                case God.Hecate: return new Color(0.5f, 0.5f, 0.95f);
                default: return fallback;
            }
        }

        public readonly struct Spell
        {
            public Spell(God god, string name, SpellKind kind, Color color, float cost, float cooldown, float damage,
                float range, string text)
            {
                God = god;
                Name = name;
                Kind = kind;
                _color = color;
                Cost = cost;
                Cooldown = cooldown;
                Damage = damage;
                Range = range;
                Text = text;
            }

            public God God { get; }
            public string Name { get; }
            public SpellKind Kind { get; }
            private readonly Color _color;

            /// <summary>The god's color. With the colorblind setting on, a palette that stays distinct for most color blindness.</summary>
            public Color Color => SurvivalGame.Menus.GameSettings.Colorblind ? ColorblindColor(God, _color) : _color;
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
                "Hold F: a short-range flamethrower cone. Damage builds while it stays on target. Sets Demeter's vines on fire."),
            new Spell(God.Apollo, "Sun Bolt", SpellKind.Bolt, new Color(1f, 0.9f, 0.3f), 16f, 0.7f, 24f, 70f,
                "Tap F: a fast bolt of sunlight."),
            new Spell(God.Hermes, "Swift Step", SpellKind.Tactical, new Color(0.4f, 0.9f, 1f), 22f, 2.5f, 0f, 9f,
                "Tap F: blink a short way in the direction you are moving."),
            new Spell(God.Demeter, "Grasping Vines", SpellKind.Tactical, new Color(0.4f, 0.85f, 0.3f), 30f, 6f, 20f, 28f,
                "Tap F: vines root an enemy where they stand. Fire burns them away and hurts whoever they held."),
            new Spell(God.Zeus, "Thunder", SpellKind.Beam, new Color(0.75f, 0.8f, 1f), 28f, 0.5f, 28f, 30f,
                "Hold F: a lightning beam that arcs to a second target nearby. At full charge it stuns."),
            new Spell(God.Artemis, "Silver Arrow", SpellKind.Bolt, new Color(0.82f, 0.88f, 1f), 18f, 1.2f, 18f, 75f,
                "Tap F: a silver arrow of moonlight. Whoever it hits shows through walls to you for 6 s."),
            new Spell(God.Athena, "Aegis", SpellKind.Tactical, new Color(0.9f, 0.8f, 0.45f), 26f, 9f, 0f, 3f,
                "Tap F: for 3 s a shield in front of you stops arrows and spells and halves melee blows."),
            new Spell(God.Ares, "War Cry", SpellKind.Tactical, new Color(0.95f, 0.2f, 0.12f), 30f, 18f, 0f, 6f,
                "Tap F: for 6 s your weapons hit 30% harder and nothing staggers you. Enemies close by flinch."),
            new Spell(God.Poseidon, "Tidal Wave", SpellKind.Tactical, new Color(0.15f, 0.5f, 1f), 34f, 8f, 16f, 12f,
                "Tap F: a wave crashes ahead, knocking everyone down and back, and leaves a puddle where it lands that slows mobs. Lightning on anything soaked or standing in the puddle shocks everyone in it; it puts out fire."),
            new Spell(God.Hades, "Soul Drain", SpellKind.Beam, new Color(0.6f, 0.3f, 0.85f), 22f, 0.6f, 16f, 14f,
                "Hold F: a beam that drains life from the target and heals you for half of it."),
            new Spell(God.Heracles, "Strength of Heracles", SpellKind.Passive, new Color(0.85f, 0.62f, 0.3f), 0f, 0f, 0f, 0f,
                "Passive, while equipped: your weapons and arrows deal 15% more damage."),
            new Spell(God.Atalanta, "Swiftness of Atalanta", SpellKind.Passive, new Color(0.55f, 1f, 0.7f), 0f, 0f, 0f, 0f,
                "Passive, while equipped: you move 12% faster."),
            new Spell(God.Asclepius, "Touch of Asclepius", SpellKind.Passive, new Color(1f, 0.45f, 0.6f), 0f, 0f, 0f, 0f,
                "Passive, while equipped: you heal 1.5 health a second."),
            new Spell(God.Hecate, "Crossroads of Hecate", SpellKind.Passive, new Color(0.65f, 0.5f, 1f), 0f, 0f, 0f, 0f,
                "Passive, while equipped: 40 more ichor and it refills 40% faster."),
        };

        // Passive numbers.
        public const float HeraclesDamage = 1.15f;
        public const float AtalantaSpeed = 1.12f;
        public const float AsclepiusHealPerSecond = 1.5f;
        public const float HecateIchor = 40f;
        public const float HecateRefill = 1.4f;

        // Spell effect numbers.
        public const float ArtemisMarkSeconds = 6f;
        public const float AegisSeconds = 3f;
        public const float AegisArc = 75f;
        public const float AegisMeleeShare = 0.5f;
        public const float WarCrySeconds = 6f;
        public const float WarCryDamage = 1.3f;
        public const float WaveArc = 35f;
        public const float WaveKnockback = 9f;
        public const float SoakSeconds = 8f;
        public const float SoakedLightning = 2f;
        /// <summary>The puddle the tidal wave leaves where it lands: size, life.</summary>
        public const float PuddleRadius = 4.5f;
        public const float PuddleSeconds = 12f;
        /// <summary>Lightning on anyone touching the puddle shocks everyone in it for this share of the beam's damage.</summary>
        public const float PuddleShock = 0.8f;
        public const float SoakedFire = 0.5f;
        public const float DrainHealShare = 0.5f;

        /// <summary>True for a passive blessing (never cast, works while equipped).</summary>
        public static bool IsPassive(God god)
        {
            return god != God.None && Get(god).Kind == SpellKind.Passive;
        }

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
