using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>One line of the narrator script (<see cref="FatesScript"/>): a row of Resources/Narration/FatesScript.txt.</summary>
    public class FateLine
    {
        public int Index;
        public string Id;
        public string Event;
        public FateSpeaker Speaker;
        public FateAudience Audience;
        public FatePriority Priority;
        public string Text;
        public string Delivery;

        /// <summary>Goals-panel title for a line that tells players what to do (empty for none).</summary>
        public string GoalTitle;

        /// <summary>Goals-panel detail for the same line.</summary>
        public string GoalDetail;

        public bool HasGoal => !string.IsNullOrEmpty(GoalTitle);

        public string SpeakerName => Speaker == FateSpeaker.All ? "The Fates" : Speaker.ToString();

        /// <summary>The subtitle colour of the speaker: Clotho silver, Lachesis gold, Atropos crimson, all three pale gold.</summary>
        public Color Color => ColorOf(Speaker);

        public static Color ColorOf(FateSpeaker speaker)
        {
            switch (speaker)
            {
                case FateSpeaker.Clotho:
                    return new Color(0.82f, 0.86f, 0.92f);
                case FateSpeaker.Lachesis:
                    return new Color(0.98f, 0.8f, 0.3f);
                case FateSpeaker.Atropos:
                    return new Color(0.92f, 0.3f, 0.3f);
                default:
                    return new Color(0.98f, 0.92f, 0.74f);
            }
        }
    }
}
