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
        private InputAction _action;
        private bool _isHeld;
        private int _pressedFrame = -1;

        public bool IsPressed => !PlayerControls.Frozen && (_action != null ? _action.IsPressed() : _isHeld);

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
    }
}
