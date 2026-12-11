using SurvivalGame.Magic;

namespace SurvivalGame.Fates
{
    /// <summary>The event names of the narrator script (its "event" column). Lines sharing one are variants.</summary>
    public static class FateEvents
    {
        public const string MatchStart = "match_start";
        public const string Trial1Begin = "trial1_begin";
        public const string DeathFirst = "death_first";
        public const string DeathAny = "death_any";
        public const string DeathYou = "death_you";
        public const string LowHealth = "low_health";
        public const string Streak = "streak3";
        public const string SigilClaimed = "sigil_claimed";
        public const string SigilYours = "sigil_yours";
        public const string LabyrinthOpen = "labyrinth_open";
        public const string Outside10 = "outside_10s";
        public const string DivineFire = "divine_fire";
        public const string TunnelRest = "tunnel_rest";
        public const string CountdownLoom = "countdown_loom";
        public const string Trial2Begin = "trial2_begin";
        public const string Storm = "storm";
        public const string LightTurns = "light_turns";
        public const string ColosseumOpen = "colosseum_open";
        public const string Trial3Begin = "trial3_begin";
        public const string ArenaClosing = "arena_closing";
        public const string LastTwo = "last_two";
        public const string Winner = "winner";
        public const string MinotaurWake = "solo_minotaur_wake";
        public const string MinotaurRage = "solo_minotaur_rage";
        public const string SoloVictory = "solo_victory";
        public const string SoloDefeat = "solo_defeat";

        /// <summary>The hint event of a god's challenge ("hint_apollo"); it may have no lines.</summary>
        public static string Hint(God god)
        {
            return "hint_" + god.ToString().ToLowerInvariant();
        }

        /// <summary>The special claim line of a Unique god (Zeus, Poseidon, Hades), or null.</summary>
        public static string UniqueClaim(God god)
        {
            switch (god)
            {
                case God.Zeus:
                    return "sigil_zeus";
                case God.Poseidon:
                    return "sigil_poseidon";
                case God.Hades:
                    return "sigil_hades";
                default:
                    return null;
            }
        }
    }
}
