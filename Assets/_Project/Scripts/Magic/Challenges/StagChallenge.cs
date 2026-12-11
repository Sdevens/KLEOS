using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Artemis, the mountain of Phoibeion (Trial 1, night only): a translucent, glowing silver stag appears on the
    /// mountain and flees from anyone who comes near. One hit (sword, arrow, spell) and it vanishes, leaving the
    /// sigil where it stood. Signal: a moonbeam. The stag is a network mob body (the Harpy prefab, driven by this
    /// challenge, never attacking); every computer hides its mob look and draws a stag instead.
    /// State: Flags the stag's network object id (0: none), A/B/C where it vanished.
    /// </summary>
    public class StagChallenge : GodChallenge
    {
        private const float HomeRadius = 60f;
        // The stag lives on the mountain's slopes, well away from Apollo's Sun Court on the summit.
        private const float SlopeOffset = 75f;
        private const float FleeFrom = 26f;
        private const float FleeSpeed = 9.5f;
        private const float WalkSpeed = 2.2f;
        private static readonly Color Silver = new Color(0.82f, 0.88f, 1f);

        private Transform _home;
        private MobBrain _stag;
        private float _nextMove;
        private ulong _dressed;
        private Vector3 _vanished;

        public override God God => God.Artemis;
        public override int Trial => 1;
        public override string Title => "The Silver Stag";
        public override string Hint => "at night a silver stag of Artemis roams this mountain. Strike it once.";
        public override string SignalText => "A moonbeam falls on the mountain of Phoibeion: someone has won Artemis's sigil";
        public override Vector3 RewardPoint => _vanished;
        public override bool AvailableNow => SkyClock.IsNight;
        public override string WaitText => "only at night";

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Phoibeion", "Phoibeion (Landmark)");
        }

        // Down the slope, sideways round the mountain (same distance from the island middle, so it stays clear of the
        // city wall and in the mountain's own map section), so it never shares a place with the mirrors on the summit.
        protected override Vector3 AnchorPoint(Transform anchor)
        {
            Vector3 outward = anchor.position;
            outward.y = 0f;
            Vector3 along = Vector3.Cross(Vector3.up, outward.normalized);
            Vector3 point = anchor.position + along * SlopeOffset;
            return ChallengeKit.Walkable(ChallengeKit.Ground(point, 80f), 25f);
        }

        protected override void Build(Transform holder, Transform anchor)
        {
            _home = new GameObject("Stag Home").transform;
            _home.SetParent(holder, false);
            _home.position = AnchorPoint(anchor);
        }

        protected override void Draw(ChallengeSync s)
        {
            ulong id = (ulong)(uint)s.Flags;
            if (id == 0 || id == _dressed)
            {
                return;
            }

            NetworkManager network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null || !network.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject body))
            {
                return;
            }

            _dressed = id;
            Dress(body.transform);
        }

        // Hides the mob's own look and gives it a ghostly stag body.
        private static void Dress(Transform body)
        {
            // The borrowed Harpy's creature body goes too (whether or not it was built yet).
            SurvivalGame.AI.MobLook look = body.GetComponent<SurvivalGame.AI.MobLook>();
            if (look != null)
            {
                look.Remove();
            }

            foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                renderer.enabled = false;
            }

            Transform stag = new GameObject("Silver Stag").transform;
            stag.SetParent(body, false);
            Color glass = new Color(Silver.r, Silver.g, Silver.b, 0.55f);
            Vector3 o = body.position;
            ChallengeKit.Shape(stag, PrimitiveType.Capsule, glass, o + new Vector3(0f, 1.25f, 0f), new Vector3(0.6f, 0.75f, 0.6f), 0f, false, true)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ChallengeKit.Shape(stag, PrimitiveType.Capsule, glass, o + new Vector3(0f, 1.75f, 0.65f), new Vector3(0.28f, 0.4f, 0.28f), 0f, false, true)
                .transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            ChallengeKit.Shape(stag, PrimitiveType.Sphere, glass, o + new Vector3(0f, 2.1f, 0.9f), new Vector3(0.3f, 0.3f, 0.45f), 0f, false, true);
            for (int side = -1; side <= 1; side += 2)
            {
                ChallengeKit.Shape(stag, PrimitiveType.Cube, Silver, o + new Vector3(0.18f * side, 2.55f, 0.85f), new Vector3(0.05f, 0.7f, 0.05f), 2f)
                    .transform.localRotation = Quaternion.Euler(-15f, 0f, 25f * side);
                ChallengeKit.Shape(stag, PrimitiveType.Cube, Silver, o + new Vector3(0.38f * side, 2.75f, 0.85f), new Vector3(0.05f, 0.4f, 0.05f), 2f)
                    .transform.localRotation = Quaternion.Euler(-15f, 0f, 55f * side);
                for (int end = -1; end <= 1; end += 2)
                {
                    ChallengeKit.Shape(stag, PrimitiveType.Cylinder, glass, o + new Vector3(0.2f * side, 0.45f, 0.4f * end), new Vector3(0.12f, 0.45f, 0.12f), 0f, false, true);
                }
            }

            ChallengeKit.Glow(stag, o + Vector3.up * 1.6f, Silver, 9f, 2.2f);
        }

        public override bool CanUse(int prop)
        {
            return false;
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            return string.Empty;
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            return false;
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (!IsBuilt)
            {
                return false;
            }

            bool night = SkyClock.IsNight;
            if (_stag == null || !_stag.IsSpawned)
            {
                _stag = null;
                if (s.Flags != 0)
                {
                    s.Flags = 0;
                    return true;
                }

                if (!night)
                {
                    return false;
                }

                _stag = Spawn();
                if (_stag == null)
                {
                    return false;
                }

                s.Flags = (int)_stag.NetworkObjectId;
                return true;
            }

            // Struck: it vanishes and leaves the sigil.
            Health health = _stag.GetComponent<Health>();
            if (health.Current < health.Max - 0.01f)
            {
                _vanished = _stag.transform.position + Vector3.up * 0.3f;
                Remove();
                Manager.ServerWin(Index);
                return false;
            }

            // Dawn: it fades away until the next night.
            if (!night)
            {
                Remove();
                s.Flags = 0;
                return true;
            }

            Steer();
            return false;
        }

        private MobBrain Spawn()
        {
            MobBrain prefab = Resources.Load<MobBrain>("Mobs/Harpy");
            if (prefab == null || MobSpawnManager.Instance == null)
            {
                return null;
            }

            Vector3 point = ChallengeKit.Walkable(_home.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(20f, 50f), 20f);
            MobBrain stag = MobSpawnManager.Instance.SpawnMob(prefab, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), 20f);
            stag.ExternalControl = true;
            stag.name = "Silver Stag";
            return stag;
        }

        // Flees whoever is near; otherwise wanders slowly about the mountain top.
        private void Steer()
        {
            if (Time.time < _nextMove)
            {
                return;
            }

            _nextMove = Time.time + 0.4f;
            NavMeshAgent agent = _stag.GetComponent<NavMeshAgent>();
            if (agent == null || !agent.isOnNavMesh)
            {
                return;
            }

            Vector3 here = _stag.transform.position;
            Vector3 away = Vector3.zero;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                Health health = player.GetComponent<Health>();
                Vector3 offset = here - player.transform.position;
                offset.y = 0f;
                if (health != null && !health.IsDead && offset.magnitude < FleeFrom)
                {
                    away += offset.normalized * (FleeFrom - offset.magnitude);
                }
            }

            Vector3 home = _home.position - here;
            home.y = 0f;
            agent.isStopped = false;
            if (away.sqrMagnitude > 0.01f)
            {
                Vector3 direction = away.normalized;
                if (home.magnitude > HomeRadius)
                {
                    direction = (direction + home.normalized * 1.2f).normalized;
                }

                agent.speed = FleeSpeed;
                agent.SetDestination(ChallengeKit.Walkable(here + direction * 14f, 10f));
            }
            else if (!agent.hasPath || agent.remainingDistance < 1f)
            {
                agent.speed = WalkSpeed;
                Vector3 wander = here + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 10f;
                if (home.magnitude > HomeRadius * 0.6f)
                {
                    wander = here + home.normalized * 12f;
                }

                agent.SetDestination(ChallengeKit.Walkable(wander, 8f));
                _nextMove = Time.time + Random.Range(2f, 5f);
            }
        }

        private void Remove()
        {
            if (_stag != null && _stag.IsSpawned)
            {
                Manager.ServerEffect(Index, 0, _stag.transform.position + Vector3.up);
                _stag.NetworkObject.Despawn();
            }

            _stag = null;
        }

        public override void OnClose()
        {
            Remove();
        }

        public override void DevComplete()
        {
            _vanished = _stag != null ? _stag.transform.position : IsBuilt ? ChallengeKit.Walkable(_home.position, 20f) : Vector3.up;
            Remove();
            Manager.ServerWin(Index);
        }

        public override void PlayEffect(int kind, Vector3 point)
        {
            MagicVisuals.Burst(point, Silver, 2.5f);
        }

        public override void PlaySignal(Vector3 reward)
        {
            Vector3 point = reward;
            MagicVisuals.Pillar(point, Silver, 160f, 4f, 60f);
            MagicVisuals.Burst(point + Vector3.up, Silver, 3f);
            SynthSounds.PlayAt(SynthSounds.Chime, point, 1f, true);
        }
    }
}
