using SurvivalGame.Economy;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Host-side helper for the Minotaur fight: loads the prefab, places the boss in the middle of the colosseum
    /// when a solo run's Trial 3 starts, and remembers whether it has been beaten (that is the solo win).
    /// </summary>
    public static class BossFight
    {
        private static MinotaurBoss _prefab;

        /// <summary>Host only: the Minotaur of the current run has died.</summary>
        public static bool IsDefeated { get; private set; }

        /// <summary>The Minotaur prefab exists (it is made by KLEOS > Build Solo Mobs).</summary>
        public static bool Available => Prefab != null;

        private static MinotaurBoss Prefab
        {
            get
            {
                if (_prefab == null)
                {
                    _prefab = Resources.Load<MinotaurBoss>("Mobs/Minotaur");
                }

                return _prefab;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _prefab = null;
            IsDefeated = false;
        }

        /// <summary>Host only: forgets the last fight (a new run starts).</summary>
        public static void Reset()
        {
            IsDefeated = false;
        }

        /// <summary>Host only: puts the boss in the middle of the colosseum arena.</summary>
        public static MinotaurBoss Begin()
        {
            IsDefeated = false;
            Vector3 center = new Vector3(0f, 0f, 0f);
            if (Physics.Raycast(new Vector3(0f, 300f, 0f), Vector3.down, out RaycastHit hit, 700f, 1, QueryTriggerInteraction.Ignore))
            {
                center = hit.point;
            }

            return SpawnAt(center, Quaternion.identity, false);
        }

        /// <summary>Host only: spawns the Minotaur at a spot (snapped to the NavMesh).</summary>
        public static MinotaurBoss SpawnAt(Vector3 position, Quaternion rotation, bool fightAnywhere)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (Prefab == null || network == null || !network.IsServer)
            {
                return null;
            }

            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 30f, NavMesh.AllAreas))
            {
                position = hit.position;
            }

            MinotaurBoss boss = Object.Instantiate(Prefab, position, rotation);
            boss.GetComponent<NetworkObject>().Spawn(true);
            if (fightAnywhere)
            {
                boss.DevEngage();
            }

            return boss;
        }

        /// <summary>Host only: the boss died. Everyone still alive is paid.</summary>
        public static void NotifyDefeated(MinotaurBoss boss)
        {
            IsDefeated = true;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                PlayerCredits credits = player.GetComponent<PlayerCredits>();
                if (credits != null && !player.Parts.Health.IsDead)
                {
                    credits.ServerAdd(CreditRewards.BossKill, "Minotaur");
                }
            }
        }
    }
}
