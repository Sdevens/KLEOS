using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// On the Player prefab: while the character's hands are busy with a god challenge (turning a puzzle mirror),
    /// combat treats them like crafting: no attacking, blocking, dodging or bow, and no walking.
    /// Read on every computer from the shared challenge state, so the host enforces it too.
    /// </summary>
    public class ChallengeHands : MonoBehaviour, IActionLock
    {
        private PlayerIdentity _identity;

        public bool LocksActions
        {
            get
            {
                ChallengeManager manager = ChallengeManager.Instance;
                return manager != null && _identity != null && manager.HandsBusy(_identity.NetworkObjectId);
            }
        }

        public float MoveMultiplier => 0f;

        private void Awake()
        {
            _identity = GetComponent<PlayerIdentity>();
        }
    }
}
