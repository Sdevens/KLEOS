using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// A thing used with E in a god challenge (ore, the well, a mirror, a valve...). Built the same way on every
    /// computer by its challenge; the host does what it does (<see cref="GodChallenge.ServerUse"/>).
    /// </summary>
    public class ChallengeProp : MonoBehaviour, ISceneInteractable
    {
        private GodChallenge _challenge;
        private int _index;
        private bool _highlighted;

        public int Index => _index;

        public int InteractId => 100000 + _challenge.Index * 64 + _index;

        public NetworkObject NetworkObject => null;

        public Transform Transform => transform;

        public bool CanInteract => _challenge != null && _challenge.CanUse(_index);

        public void Setup(GodChallenge challenge, int index)
        {
            _challenge = challenge;
            _index = index;
            Beacon = gameObject.AddComponent<ChallengeBeacon>();
            Beacon.Init(this, SpellBook.Get(challenge.God).Color, 14f);
        }

        /// <summary>The soft quest column over this prop (see <see cref="ChallengeBeacon"/>).</summary>
        public ChallengeBeacon Beacon { get; private set; }

        public bool IsAvailableTo(PlayerInventory player)
        {
            return _challenge != null && _challenge.IsAvailableTo(_index, player.GetComponent<PlayerIdentity>());
        }

        public string GetPrompt(PlayerInventory player)
        {
            return _challenge != null ? _challenge.Prompt(_index, player.GetComponent<PlayerIdentity>()) : string.Empty;
        }

        public string GetDetails(PlayerInventory player)
        {
            return _challenge != null ? _challenge.Details(_index, player.GetComponent<PlayerIdentity>()) : string.Empty;
        }

        public void SetHighlighted(bool isHighlighted)
        {
            _highlighted = isHighlighted;
        }

        public void Interact(PlayerInventory player)
        {
            if (_challenge != null)
            {
                _challenge.ServerUse(_index, player.GetComponent<PlayerIdentity>());
            }
        }

        private void OnEnable()
        {
            PlayerInteractor.Register(this);
        }

        private void OnDisable()
        {
            PlayerInteractor.Unregister(this);
        }

        private void Update()
        {
            // A gentle bob while highlighted, so you can see what E will use.
            if (_highlighted)
            {
                float s = 1f + 0.04f * Mathf.Sin(Time.time * 8f);
                transform.localScale = Vector3.one * s;
            }
            else if (transform.localScale != Vector3.one)
            {
                transform.localScale = Vector3.one;
            }
        }
    }
}
