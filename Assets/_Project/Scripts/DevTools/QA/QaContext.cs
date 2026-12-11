using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// What a QA stage works with: recording checks, waiting (always with a time limit, so a broken feature fails
    /// instead of hanging the suite), screenshots with a UI readability audit, and the game speed.
    /// </summary>
    public sealed class QaContext
    {
        private readonly List<QaResult> _results;
        private readonly float _startedAt;
        private int _shotNumber;

        public QaContext(List<QaResult> results, string folder, float startedAt)
        {
            _results = results;
            Folder = folder;
            _startedAt = startedAt;
        }

        /// <summary>The stage now running (each result is filed under it).</summary>
        public string Stage { get; set; } = string.Empty;

        /// <summary>Where the report and screenshots go.</summary>
        public string Folder { get; }

        /// <summary>Set by a stage when the match it leaves behind is not usable by the stages after it.</summary>
        public bool Blocked { get; set; }

        /// <summary>Why <see cref="Blocked"/> was set.</summary>
        public string BlockedReason { get; set; } = string.Empty;

        /// <summary>True when the last WaitUntil met its condition (false: it timed out).</summary>
        public bool LastWaitOk { get; private set; }

        /// <summary>The game speed the suite runs waits at (physics stays reliable up to about 4x).</summary>
        public float FastSpeed { get; set; } = 3f;

        public IReadOnlyList<QaResult> Results => _results;

        // ---------- Recording ----------

        /// <summary>Records a pass or a fail; returns the outcome so a stage can stop early.</summary>
        public bool Check(string name, bool pass, string detail = "")
        {
            Add(name, pass ? QaOutcome.Pass : QaOutcome.Fail, detail);
            return pass;
        }

        /// <summary>Checks a number lies in a range, with the number in the report either way.</summary>
        public bool CheckRange(string name, float value, float min, float max, string unit = "")
        {
            return Check(name, value >= min && value <= max, $"{value:0.##}{unit} (expected {min:0.##} to {max:0.##}{unit})");
        }

        public void Info(string name, string detail)
        {
            Add(name, QaOutcome.Info, detail);
        }

        public void Skip(string name, string why)
        {
            Add(name, QaOutcome.Skipped, why);
        }

        /// <summary>Something only a person can judge; collected for the hand-off list.</summary>
        public void Human(string name, string what)
        {
            Add(name, QaOutcome.Human, what);
        }

        private void Add(string name, QaOutcome outcome, string detail)
        {
            QaResult result = new QaResult(Stage, name, outcome, detail, Time.realtimeSinceStartup - _startedAt);
            _results.Add(result);
            if (outcome == QaOutcome.Fail)
            {
                Debug.LogWarning($"[QA] {Stage}: {result}");
            }
        }

        // ---------- Waiting ----------

        /// <summary>Waits game seconds (sped up by the game speed).</summary>
        public IEnumerator Wait(float gameSeconds)
        {
            yield return new WaitForSeconds(gameSeconds);
        }

        public IEnumerator WaitReal(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        public IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>Waits until the condition holds or the real-time limit runs out (see <see cref="LastWaitOk"/>).</summary>
        public IEnumerator WaitUntil(Func<bool> condition, float realTimeout)
        {
            float until = Time.realtimeSinceStartup + realTimeout;
            LastWaitOk = false;
            while (Time.realtimeSinceStartup < until)
            {
                bool met;
                try
                {
                    met = condition();
                }
                catch (Exception)
                {
                    met = false;
                }

                if (met)
                {
                    LastWaitOk = true;
                    yield break;
                }

                yield return null;
            }
        }

        /// <summary>Game speed for everyone (see <see cref="Dev.SetTimeScale"/>).</summary>
        public void Speed(float scale)
        {
            Dev.SetTimeScale(scale);
        }

        public void Fast()
        {
            Dev.SetTimeScale(FastSpeed);
        }

        public void Normal()
        {
            Dev.SetTimeScale(1f);
        }

        // ---------- Screenshots ----------

        /// <summary>
        /// Saves a screenshot (with every UI canvas) as NN_name.png, and checks the visible text on screen is whole,
        /// on screen, big enough and not on top of other text (<see cref="QaUiAudit"/>).
        /// </summary>
        public IEnumerator Shot(string name, bool audit = true)
        {
            // The loading screen first (it hides everything a shot is for), then a few frames so layouts, fades and the
            // camera settle.
            float until = Time.realtimeSinceStartup + 8f;
            while (SurvivalGame.Menus.LoadingOverlay.IsShowing && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            yield return Frames(4);
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            string file = Path.Combine(Folder, "shots", $"{++_shotNumber:00}_{Stage}_{name}.png".Replace(' ', '_'));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, picture.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.Destroy(picture);
            }

            Info("Screenshot " + name, Path.GetFileName(file));
            if (audit)
            {
                List<string> problems = QaUiAudit.Audit();
                Check($"UI text readable: {name}", problems.Count == 0,
                    problems.Count == 0 ? "no cut-off, off-screen, tiny or overlapping text" : string.Join("; ", problems));
            }
        }
    }
}
