using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Player
{
    /// <summary>
    /// One button of a character's controls. For the person at this computer it reads the real
    /// key; for a bot, the bot's brain holds and taps it. Everything that reacts to the button
    /// can't tell the difference.
    /// </summary>
    public class ControlButton
    {
        private readonly bool _isToggle;
        private InputAction _action;
        private bool _isHeld;
        private bool _isToggledOn;
        private int _toggleCheckedFrame = -1;
        private int _pressedFrame = -1;

        /// <param name="isToggle">
        /// A person's key switches this on with one press and off with the next, instead of
        /// being held. Bots still hold and release it as before.
        /// </param>
        public ControlButton(bool isToggle = false)
        {
            _isToggle = isToggle;
        }

        public bool IsPressed
        {
            get
            {
                if (PlayerControls.Frozen)
                {
                    return false;
                }

                if (_action == null)
                {
                    return _isHeld;
                }

                if (!_isToggle)
                {
                    return _action.IsPressed();
                }

                // Flip once per frame, however many scripts ask.
                if (_toggleCheckedFrame != Time.frameCount)
                {
                    _toggleCheckedFrame = Time.frameCount;
                    if (_action.WasPressedThisFrame())
                    {
                        _isToggledOn = !_isToggledOn;
                    }
                }

                return _isToggledOn;
            }
        }

        /// <summary>Switches a toggle off, for example when the player starts sprinting.</summary>
        public void SwitchOff()
        {
            _isToggledOn = false;
        }

        public bool WasPressedThisFrame => !PlayerControls.Frozen &&
            (_action != null ? _action.WasPressedThisFrame() : _pressedFrame == Time.frameCount);

        /// <summary>Connects a real key.</summary>
        public void Bind(InputAction action)
        {
            _action = action;
            _action.Enable();
        }

        public void Unbind()
        {
            _action?.Disable();
            _action = null;
            _isHeld = false;
            _isToggledOn = false;
            _pressedFrame = -1;
        }

        /// <summary>Bots only: holds the button down or lets it go.</summary>
        public void Hold(bool isHeld)
        {
            if (isHeld && !_isHeld)
            {
                _pressedFrame = Time.frameCount;
            }

            _isHeld = isHeld;
        }

        /// <summary>Bots only: a quick press and release.</summary>
        public void Tap()
        {
            _isHeld = false;
            _pressedFrame = Time.frameCount;
        }

        /// <summary>
        /// Automated tests only: a press seen during the next frame. Test coroutines run after every Update, so a press made
        /// with <see cref="Tap"/> there would be gone before any script looked.
        /// </summary>
        public void TapNextFrame()
        {
            _isHeld = false;
            _pressedFrame = Time.frameCount + 1;
        }
    }
}
