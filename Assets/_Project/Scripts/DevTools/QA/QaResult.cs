namespace SurvivalGame.DevTools.QA
{
    /// <summary>What one check found.</summary>
    public enum QaOutcome
    {
        Pass,
        Fail,
        Skipped,
        /// <summary>Not a check: something a person must judge (feel, look, sound), recorded for the hand-off list.</summary>
        Human,
        /// <summary>Not a check: a measurement or fact worth reading in the report.</summary>
        Info,
    }

    /// <summary>One line of the QA report.</summary>
    public sealed class QaResult
    {
        public QaResult(string stage, string name, QaOutcome outcome, string detail, float realTime)
        {
            Stage = stage;
            Name = name;
            Outcome = outcome;
            Detail = detail ?? string.Empty;
            RealTime = realTime;
        }

        public string Stage { get; }
        public string Name { get; }
        public QaOutcome Outcome { get; }
        public string Detail { get; }

        /// <summary>Real seconds since the suite began.</summary>
        public float RealTime { get; }

        public override string ToString()
        {
            string mark = Outcome switch
            {
                QaOutcome.Pass => "PASS",
                QaOutcome.Fail => "FAIL",
                QaOutcome.Skipped => "SKIP",
                QaOutcome.Human => "HUMAN",
                _ => "INFO",
            };
            return $"[{mark}] {RealTime,5:0.0}s {Name}" + (Detail.Length > 0 ? $"  -  {Detail}" : string.Empty);
        }
    }
}
