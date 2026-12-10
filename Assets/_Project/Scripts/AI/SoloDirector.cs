using SurvivalGame.Match;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// The difficulty curve of a solo run (one human, no bots). Every trial is harder than the last: more mobs,
    /// tougher mobs, and from Trial 2 two new kinds (Hoplite and Harpy). Trial 3 has no ordinary mobs: it is the
    /// Minotaur. Multiplayer is untouched: every number here is 1 (or "no change") when the match is not solo.
    /// The numbers are plain constants so they are easy to find and tune.
    /// </summary>
    public static class SoloDirector
    {
        // Index 0 = Trial 1, 1 = Trial 2, 2 = Trial 3.
        private static readonly float[] CountScale = { 2f, 3.2f, 0f };
        private static readonly float[] ToughnessScale = { 1.25f, 1.6f, 2f };

        // Share of the mobs in Trial 2 that are the new kinds (the rest are Spartoi).
        private const float HopliteShare = 0.22f;
        private const float HarpyShare = 0.28f;

        private static MobBrain _hoplite;
        private static MobBrain _harpy;

        /// <summary>Host only: a round with exactly one person and no bots, in progress.</summary>
        public static bool IsSolo
        {
            get
            {
                MatchManager match = MatchManager.Instance;
                return match != null && match.IsSpawned && match.IsServer && match.State == MatchState.Playing && match.IsSolo;
            }
        }

        /// <summary>1, 2 or 3: the trial the match is in (the tunnels between count as the trial before).</summary>
        public static int TrialNumber
        {
            get
            {
                TrialManager trials = TrialManager.Instance;
                if (trials == null)
                {
                    return 1;
                }

                switch (trials.Phase)
                {
                    case TrialPhase.Trial2:
                    case TrialPhase.Window2:
                    case TrialPhase.Transit2:
                    case TrialPhase.Countdown2:
                        return 2;
                    case TrialPhase.Trial3:
                    case TrialPhase.Countdown3:
                        return 3;
                    default:
                        return 1;
                }
            }
        }

        /// <summary>Solo Trial 3 is the boss alone: no ordinary mobs are kept in the colosseum.</summary>
        public static bool BossFightOnly => IsSolo && TrialNumber == 3 && BossFight.Available;

        /// <summary>Multiplies the number of hostile mobs (1 when not solo).</summary>
        public static float MobCountScale => IsSolo ? CountScale[TrialNumber - 1] : 1f;

        /// <summary>Multiplies mob health and damage (1 when not solo).</summary>
        public static float MobToughnessScale => IsSolo ? ToughnessScale[TrialNumber - 1] : 1f;

        /// <summary>Host only: swaps an ordinary pick for one of the new kinds, in solo Trial 2.</summary>
        public static MobBrain PickMob(MobBrain ordinary)
        {
            if (!IsSolo || TrialNumber != 2)
            {
                return ordinary;
            }

            if (_hoplite == null)
            {
                _hoplite = Resources.Load<MobBrain>("Mobs/Hoplite");
                _harpy = Resources.Load<MobBrain>("Mobs/Harpy");
            }

            float roll = Random.value;
            if (roll < HopliteShare && _hoplite != null)
            {
                return _hoplite;
            }

            if (roll < HopliteShare + HarpyShare && _harpy != null)
            {
                return _harpy;
            }

            return ordinary;
        }
    }
}
