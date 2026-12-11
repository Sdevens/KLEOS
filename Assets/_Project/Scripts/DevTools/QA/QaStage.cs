using System;
using System.Collections;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>One part of the QA suite: a name, the coroutine that runs it, and a real-time limit.</summary>
    public sealed class QaStage
    {
        public QaStage(string name, Func<QaContext, IEnumerator> run, float realTimeout, bool needsEarlierStages,
            bool onlyWhenAsked = false)
        {
            OnlyWhenAsked = onlyWhenAsked;
            Name = name;
            Run = run;
            RealTimeout = realTimeout;
            NeedsEarlierStages = needsEarlierStages;
        }

        public string Name { get; }
        public Func<QaContext, IEnumerator> Run { get; }

        /// <summary>The stage fails (and stops) if it takes longer than this many real seconds.</summary>
        public float RealTimeout { get; }

        /// <summary>True when it continues the match an earlier stage left (skipped if that stage was blocked).</summary>
        public bool NeedsEarlierStages { get; }

        /// <summary>True for stages left out of the full suite and run only when named (the look book).</summary>
        public bool OnlyWhenAsked { get; }
    }
}
