using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Player
{
    /// <summary>
    /// What a character is being told to do. Movement, combat, bow, items and interaction all
    /// read from here, so a bot uses exactly the same abilities as a person.
    /// </summary>
    [RequireComponent(typeof(PlayerIdentity))]
    public class PlayerControls : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset _inputActions;

        private PlayerIdentity _identity;
        private InputAction _moveAction;
        private Vector2 _botMove;

        /// <summary>
        /// While true nobody on this computer can walk or fight, for the countdown before a round.
        /// Looking around still works.
        /// </summary>
        public static bool Frozen { get; set; }

        public ControlButton Sprint { get; } = new ControlButton();
        public ControlButton AutoSprint { get; } = new ControlButton();
        /// <summary>C. A toggle: press once to crouch, again to stand.</summary>
        public ControlButton Crouch { get; } = new ControlButton(true);
        public ControlButton Jump { get; } = new ControlButton();

        /// <summary>Swing, draw the bow, or use the item in hand.</summary>
        public ControlButton Attack { get; } = new ControlButton();

        /// <summary>Block with the sword, or aim with the bow.</summary>
        public ControlButton Block { get; } = new ControlButton();

        public ControlButton Dodge { get; } = new ControlButton();

        /// <summary>X: kick. Breaks blocks and staggers, whatever is in hand.</summary>
        public ControlButton Kick { get; } = new ControlButton();

        /// <summary>V: cancels a swing or charge that has not landed yet.</summary>
        public ControlButton Feint { get; } = new ControlButton();

        /// <summary>Middle mouse: throws a dagger.</summary>
        public ControlButton Throw { get; } = new ControlButton();
        public ControlButton Interact { get; } = new ControlButton();

        /// <summary>G: drops the item in hand.</summary>
        public ControlButton DropItem { get; } = new ControlButton();

        /// <summary>F: casts the selected spell (hold for a beam).</summary>
        public ControlButton CastSpell { get; } = new ControlButton();

        /// <summary>R: selects the next spell.</summary>
        public ControlButton CycleSpell { get; } = new ControlButton();

        /// <summary>
        /// Automated tests and developer tools only: while set, replaces the movement keys (or a bot's walking), so a
        /// test can walk the person's own character. Null hands control back.
        /// </summary>
        public Vector2? TestMove { get; set; }

        /// <summary>The movement keys: x is left/right, y is back/forward.</summary>
        public Vector2 Move
        {
            get
            {
                if (TestMove.HasValue)
                {
                    return TestMove.Value;
                }

                if (Frozen)
                {
                    return Vector2.zero;
                }

                return _moveAction != null ? _moveAction.ReadValue<Vector2>() : _botMove;
            }
        }

        // The project keeps statics between presses of Play, so clear this one by hand.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Frozen = false;
        }

        private void Awake()
        {
            _identity = GetComponent<PlayerIdentity>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner || _identity.IsBot)
            {
                return;
            }

            BindKeys();
        }

        /// <summary>
        /// Automated tests only: true lets go of the person's keys so a test can press this character's buttons the way
        /// a bot does (<see cref="ControlButton.Tap"/>, <see cref="ControlButton.Hold"/>, <see cref="TestMove"/>); false
        /// gives the keys back.
        /// </summary>
        public bool TestDriven
        {
            get => _testDriven;
            set
            {
                if (value == _testDriven || !IsSpawned || !IsOwner || _identity.IsBot)
                {
                    return;
                }

                _testDriven = value;
                if (value)
                {
                    UnbindKeys();
                }
                else
                {
                    ReleaseAll();
                    TestMove = null;
                    BindKeys();
                }
            }
        }

        private bool _testDriven;

        private void BindKeys()
        {
            _moveAction = _inputActions.FindAction("Player/Move", true);
            _moveAction.Enable();
            Sprint.Bind(_inputActions.FindAction("Player/Sprint", true));
            AutoSprint.Bind(_inputActions.FindAction("Player/AutoSprint", true));
            Crouch.Bind(_inputActions.FindAction("Player/Crouch", true));
            Jump.Bind(_inputActions.FindAction("Player/Jump", true));
            Attack.Bind(_inputActions.FindAction("Player/Attack", true));
            Block.Bind(_inputActions.FindAction("Player/Block", true));
            Dodge.Bind(_inputActions.FindAction("Player/Dodge", true));
            Kick.Bind(_inputActions.FindAction("Player/Kick", true));
            Feint.Bind(_inputActions.FindAction("Player/Feint", true));
            Throw.Bind(_inputActions.FindAction("Player/Throw", true));
            Interact.Bind(_inputActions.FindAction("Player/Interact", true));
            DropItem.Bind(_inputActions.FindAction("Player/DropItem", true));
            CastSpell.Bind(_inputActions.FindAction("Player/CastSpell", true));
            CycleSpell.Bind(_inputActions.FindAction("Player/CycleSpell", true));
        }

        public override void OnNetworkDespawn()
        {
            _testDriven = false;
            TestMove = null;
            UnbindKeys();
        }

        private void UnbindKeys()
        {
            // Bots never bound any keys, so removing one leaves the person's keys alone.
            if (_moveAction == null)
            {
                return;
            }

            _moveAction.Disable();
            _moveAction = null;
            Sprint.Unbind();
            AutoSprint.Unbind();
            Crouch.Unbind();
            Jump.Unbind();
            Attack.Unbind();
            Block.Unbind();
            Dodge.Unbind();
            Kick.Unbind();
            Feint.Unbind();
            Throw.Unbind();
            Interact.Unbind();
            DropItem.Unbind();
            CastSpell.Unbind();
            CycleSpell.Unbind();
        }

        /// <summary>Bots only: which way to walk, relative to the way the body faces.</summary>
        public void SetBotMove(Vector2 move)
        {
            _botMove = move;
        }

        /// <summary>Bots only: lets go of everything.</summary>
        public void ReleaseAll()
        {
            _botMove = Vector2.zero;
            Sprint.Hold(false);
            Crouch.Hold(false);
            Jump.Hold(false);
            Attack.Hold(false);
            Block.Hold(false);
            CastSpell.Hold(false);
        }
    }
}
