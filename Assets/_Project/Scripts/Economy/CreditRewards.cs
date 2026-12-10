using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Economy
{
    /// <summary>
    /// What earns credits, and who hit whom last (so the host knows who gets the credit for a kill).
    /// All of this runs on the host; everyone else just sees the number change.
    /// </summary>
    public static class CreditRewards
    {
        /// <summary>Another player or bot, taken out.</summary>
        public const int PlayerKill = 100;

        /// <summary>A hostile mob, taken out.</summary>
        public const int MobKill = 15;

        /// <summary>The Minotaur, defeated (paid to everyone still alive).</summary>
        public const int BossKill = 300;

        /// <summary>Opening a chest.</summary>
        public const int Chest = 20;

        /// <summary>Still standing when a trial ends.</summary>
        public const int TrialSurvived = 40;

        /// <summary>A hit this long ago no longer counts toward a kill, in seconds.</summary>
        public const float CreditWindow = 20f;

        private struct LastHit
        {
            public PlayerIdentity Attacker;
            public HitTarget Victim;
            public float Time;
        }

        private static readonly Dictionary<HitTarget, LastHit> Hits = new Dictionary<HitTarget, LastHit>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Hits.Clear();
        }

        /// <summary>Host only: remembers that this attacker just hurt this target.</summary>
        public static void RecordHit(HitTarget victim, PlayerIdentity attacker)
        {
            if (victim == null || attacker == null || victim.Health == null || victim.gameObject == attacker.gameObject)
            {
                return;
            }

            Hits[victim] = new LastHit { Attacker = attacker, Victim = victim, Time = Time.time };
        }

        /// <summary>Host only: pays out for every victim that has died since the last call.</summary>
        public static void PayOutDeaths()
        {
            if (Hits.Count == 0)
            {
                return;
            }

            List<HitTarget> done = null;
            foreach (KeyValuePair<HitTarget, LastHit> pair in Hits)
            {
                HitTarget victim = pair.Key;
                LastHit hit = pair.Value;
                bool gone = victim == null;
                bool dead = !gone && victim.Health != null && victim.Health.IsDead;
                if (!gone && !dead && Time.time - hit.Time <= CreditWindow)
                {
                    continue;
                }

                if (done == null)
                {
                    done = new List<HitTarget>();
                }

                done.Add(victim);

                // A mob that vanished a moment after being hit counts as killed; one long forgotten does not.
                bool counts = dead || gone && Time.time - hit.Time < 3f;
                if (!counts || hit.Attacker == null)
                {
                    continue;
                }

                PlayerCredits credits = hit.Attacker.GetComponent<PlayerCredits>();
                if (credits == null)
                {
                    continue;
                }

                bool wasPlayer = !gone && victim is PlayerHitTarget;
                credits.ServerAdd(wasPlayer ? PlayerKill : MobKill, wasPlayer ? "Kill" : "Mob");
                if (!wasPlayer && SurvivalGame.Trials.TrialManager.Instance != null)
                {
                    SurvivalGame.Trials.TrialManager.Instance.ServerCountKill();
                }
            }

            if (done != null)
            {
                foreach (HitTarget victim in done)
                {
                    Hits.Remove(victim);
                }
            }
        }
    }
}
