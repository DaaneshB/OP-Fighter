using OPFighter.Core.Input;
using UnityEngine.InputSystem;

namespace OPFighter.Game
{
    /// <summary>
    /// Reads one player's keyboard keys and gamepad into the core's 8-bit input.
    /// P1: WASD + U I O (L M H) and J (S). P2: arrows + numpad 4 5 6 (L M H) and numpad 0 (S).
    /// Gamepad: stick or d-pad, X Y RB = L M H, A = S. The first pad is P1, the second P2.
    /// </summary>
    public sealed class PlayerInput
    {
        private readonly int _player;

        public PlayerInput(int player) { _player = player; }

        public byte Read()
        {
            bool up = false, down = false, left = false, right = false, l = false, m = false, h = false, s = false;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (_player == 0)
                {
                    up = kb.wKey.isPressed; down = kb.sKey.isPressed; left = kb.aKey.isPressed; right = kb.dKey.isPressed;
                    l = kb.uKey.isPressed; m = kb.iKey.isPressed; h = kb.oKey.isPressed; s = kb.jKey.isPressed;
                }
                else
                {
                    up = kb.upArrowKey.isPressed; down = kb.downArrowKey.isPressed;
                    left = kb.leftArrowKey.isPressed; right = kb.rightArrowKey.isPressed;
                    l = kb.numpad4Key.isPressed; m = kb.numpad5Key.isPressed; h = kb.numpad6Key.isPressed; s = kb.numpad0Key.isPressed;
                }
            }

            var pads = Gamepad.all;
            if (_player < pads.Count)
            {
                var pad = pads[_player];
                var stick = pad.leftStick.ReadValue();
                const float dead = 0.5f;
                up |= pad.dpad.up.isPressed || stick.y > dead;
                down |= pad.dpad.down.isPressed || stick.y < -dead;
                left |= pad.dpad.left.isPressed || stick.x < -dead;
                right |= pad.dpad.right.isPressed || stick.x > dead;
                l |= pad.buttonWest.isPressed;
                m |= pad.buttonNorth.isPressed;
                h |= pad.rightShoulder.isPressed;
                s |= pad.buttonSouth.isPressed;
            }

            return FrameInput.Make(up, down, left, right, l, m, h, s);
        }
    }
}
