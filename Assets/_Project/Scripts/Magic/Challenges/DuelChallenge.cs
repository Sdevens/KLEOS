using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Ares (Rare), the city's theater (Trial 2): call out the god at the altar in the orchestra and a bronze-armored
    /// guardian (a tougher Hoplite with a red crest) steps onto the stage to duel you. Kill it to win; die or leave
    /// the theater and it is gone. Signal: a war horn heard across the city. State: Holder the challenger, Flags the
    /// guardian's network object id.
    /// </summary>
    public class DuelChallenge : GodChallenge
    {
        private const int Altar = 0;
        private const float Toughness = 1.8f;
        private const float LeaveDistance = 32f;
        private static readonly Color Crest = new Color(0.85f, 0.1f, 0.08f);

        private ChallengeProp _altar;
        private Vector3 _stage;
        private MobBrain _guardian;
        private ulong _dressed;

        public override God God => God.Ares;
        public override int Trial => 2;
        public override string Title => "The Duel of Ares";
        public override string Hint => "call out Ares at the theater's altar and defeat his guardian in single combat.";
        public override string SignalText => "A war horn sounds from the theater: someone has won Ares's sigil";
        public override Vector3 RewardPoint => _altar != null ? _altar.transform.position + Vector3.up * 0.8f : Center;

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("City", "Theater", "Thymele Altar");
        }

        protected override void Build(Transform holder, Transform altar)
        {
            Transform orchestra = ChallengeKit.Find("City", "Theater", "Orchestra");
            _stage = orchestra != null ? orchestra.position : altar.position;
            Vector3 front = ChallengeKit.Walkable(altar.position + (Vector3.zero - altar.position).normalized * 1.6f, 4f);
            _altar = ChallengeKit.Prop(holder, this, Altar, front + Vector3.up * 0.8f, "Ares's Challenge");
            ChallengeKit.Shape(_altar.transform, PrimitiveType.Cube, new Color(0.5f, 0.12f, 0.1f), front + Vector3.up * 0.5f, new Vector3(0.7f, 1f, 0.7f));
            ChallengeKit.Shape(_altar.transform, PrimitiveType.Sphere, Crest, front + Vector3.up * 1.15f, Vector3.one * 0.3f, 2f);
        }

        protected override void Draw(ChallengeSync s)
        {
            ulong id = (ulong)(uint)s.Flags;
            if (id == 0 || id == _dressed)
            {
                return;
            }

            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.SpawnManager != null && network.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject body))
            {
                _dressed = id;
                // A tall red crest so everyone can tell the god's champion from an ordinary hoplite.
                Transform crest = new GameObject("Crest").transform;
                crest.SetParent(body.transform, false);
                ChallengeKit.Shape(crest, PrimitiveType.Cube, Crest, body.transform.position + Vector3.up * 2.45f, new Vector3(0.12f, 0.5f, 0.9f), 1.2f);
                ChallengeKit.Glow(crest, body.transform.position + Vector3.up * 2f, Crest, 6f, 1.5f);
            }
        }

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            return State.Holder == 0;
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            return State.Holder == 0 ? "Challenge Ares's guardian to a duel" : "A duel is under way";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (s.Holder != 0)
            {
                return false;
            }

            MobBrain prefab = Resources.Load<MobBrain>("Mobs/Hoplite");
            if (prefab == null || MobSpawnManager.Instance == null)
            {
                return false;
            }

            // It steps out on the far side of the orchestra from the challenger.
            Vector3 away = _stage - player.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1f)
            {
                away = new Vector3(_stage.x, 0f, _stage.z);
            }

            Vector3 spot = ChallengeKit.Walkable(_stage + away.normalized * 6f, 6f);
            _guardian = MobSpawnManager.Instance.SpawnMob(prefab, spot, Quaternion.LookRotation(player.transform.position - spot), Toughness);
            _guardian.name = "Guardian of Ares";
            s.Holder = player.NetworkObjectId;
            s.Flags = (int)_guardian.NetworkObjectId;
            s.State = ChallengeStatus.Active;
            Manager.ServerEffect(Index, 0, spot);
            Tell(player, "Ares's guardian steps forward. Defeat it, and do not leave the theater.");
            return true;
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (s.State != ChallengeStatus.Active)
            {
                return false;
            }

            if (_guardian == null || !_guardian.IsSpawned || _guardian.GetComponent<Health>().IsDead)
            {
                Manager.ServerWin(Index);
                return false;
            }

            PlayerIdentity challenger = Find(s.Holder);
            if (!Near(challenger, _stage, LeaveDistance))
            {
                Tell(challenger, "You fled the duel. The guardian returns to the god.");
                OnHolderLost(ref s);
                return true;
            }

            return false;
        }

        public override void OnHolderLost(ref ChallengeSync s)
        {
            if (_guardian != null && _guardian.IsSpawned && !_guardian.GetComponent<Health>().IsDead)
            {
                _guardian.NetworkObject.Despawn();
            }

            _guardian = null;
            s.Flags = 0;
            base.OnHolderLost(ref s);
        }

        public override void OnClose()
        {
            if (_guardian != null && _guardian.IsSpawned)
            {
                _guardian.NetworkObject.Despawn();
            }

            _guardian = null;
        }

        public override void PlayEffect(int kind, Vector3 point)
        {
            MagicVisuals.Burst(point + Vector3.up, Crest, 3f);
            SynthSounds.PlayAt(SynthSounds.Horn, point, 0.8f);
        }

        public override void PlaySignal(Vector3 reward)
        {
            MagicVisuals.Pillar(_stage, Crest, 50f, 2.5f, 40f);
            SynthSounds.PlayAt(SynthSounds.Horn, _stage, 1f, true);
        }
    }
}
