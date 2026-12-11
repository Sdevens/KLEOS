using SurvivalGame.AI;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Whether a living enemy (a player or bot this character may fight, or a mob) is within a distance. Used for the
    /// fighting stance and for telling travel from combat (cheaper sprinting while travelling).
    /// </summary>
    public static class EnemyProximity
    {
        public static bool IsEnemyWithin(PlayerIdentity self, Vector3 here, float range)
        {
            float limit = range * range;
            foreach (PlayerIdentity other in PlayerIdentity.All)
            {
                if (other == self || !self.IsEnemyOf(other) || other.Parts.Health.IsDead)
                {
                    continue;
                }

                if ((other.Parts.HitTarget.LatestPosition - here).sqrMagnitude <= limit)
                {
                    return true;
                }
            }

            foreach (HitTarget target in HitTarget.All)
            {
                if (target is MobHitTarget && !target.Health.IsDead && (target.LatestPosition - here).sqrMagnitude <= limit)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
