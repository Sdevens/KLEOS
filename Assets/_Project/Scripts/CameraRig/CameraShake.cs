using SurvivalGame.Combat;
using SurvivalGame.Player;
using Unity.Cinemachine;
using UnityEngine;

namespace SurvivalGame.CameraRig
{
    /// <summary>
    /// Shakes the camera when the local player lands a hit or gets hit.
    /// </summary>
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class CameraShake : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _attackerStrength = 0.08f;
        [SerializeField, Min(0f)] private float _victimStrength = 0.16f;

        private CinemachineImpulseSource _impulse;
        private LocalPlayer _player;

        private void Awake()
        {
            _impulse = GetComponent<CinemachineImpulseSource>();
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            Detach();
        }

        private void Attach(LocalPlayer player)
        {
            _player = player;
            _player.Combat.BladeConnected += ShakeAttacker;
            _player.HitTarget.WasHit += ShakeVictim;
        }

        private void Detach()
        {
            if (_player != null)
            {
                _player.Combat.BladeConnected -= ShakeAttacker;
                _player.HitTarget.WasHit -= ShakeVictim;
                _player = null;
            }
        }

        private void ShakeAttacker(HitOutcome outcome, Vector3 position)
        {
            Shake(_attackerStrength);
        }

        private void ShakeVictim(HitOutcome outcome)
        {
            Shake(_victimStrength);
        }

        private void Shake(float strength)
        {
            _impulse.GenerateImpulse(Random.onUnitSphere * strength);
        }
    }
}
