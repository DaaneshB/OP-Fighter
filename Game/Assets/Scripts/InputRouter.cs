using System.Collections.Generic;
using OPFighter.Core.Flow;
using OPFighter.Core.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace OPFighter.Game
{
    /// <summary>
    /// Reads devices for the menus and the match, following the keyboard P1 / controller P2 plan. Devices are named
    /// with <see cref="Devices"/> tokens: keyboard layout A, keyboard layout B, or GamepadBase + Input System device id.
    /// Bindings are saved per layout in PlayerPrefs.
    /// </summary>
    public sealed class InputRouter
    {
        private const float StickDeadZone = 0.5f;
        private readonly ControlBindings[] _bindings = new ControlBindings[3];
        private readonly bool[] _pressed = new bool[ControlBindings.ActionCount];
        private readonly Dictionary<int, int> _lastMenuBits = new Dictionary<int, int>();

        public InputRouter()
        {
            for (int i = 0; i < 3; i++)
            {
                var layout = (BindingLayout)i;
                _bindings[i] = ControlBindings.FromJson(layout, PlayerPrefs.GetString(PrefsKey(layout), ""));
            }
        }

        public ControlBindings Bindings(BindingLayout layout) => _bindings[(int)layout];

        public void Save(BindingLayout layout)
        {
            PlayerPrefs.SetString(PrefsKey(layout), _bindings[(int)layout].ToJson());
            PlayerPrefs.Save();
        }

        private static string PrefsKey(BindingLayout layout) => "opf.bindings." + layout;

        public static BindingLayout LayoutOf(int device)
            => device == Devices.KeyboardA ? BindingLayout.KeyboardA : device == Devices.KeyboardB ? BindingLayout.KeyboardB : BindingLayout.Gamepad;

        public static int TokenOf(Gamepad pad) => Devices.GamepadBase + pad.deviceId;

        /// <summary>The first connected controller's token, or Devices.None.</summary>
        public static int FirstGamepad()
        {
            var pads = Gamepad.all;
            return pads.Count > 0 ? TokenOf(pads[0]) : Devices.None;
        }

        /// <summary>Every device that can drive the menus right now.</summary>
        public static List<int> ConnectedDevices()
        {
            var list = new List<int> { Devices.KeyboardA, Devices.KeyboardB };
            foreach (var pad in Gamepad.all) list.Add(TokenOf(pad));
            return list;
        }

        private static Gamepad FindPad(int device)
        {
            foreach (var pad in Gamepad.all) if (TokenOf(pad) == device) return pad;
            return null;
        }

        private static InputDevice DeviceFor(int device)
            => Devices.IsKeyboard(device) ? (InputDevice)Keyboard.current : FindPad(device);

        /// <summary>One player's 8-bit input this frame from their device (0 if it's missing).</summary>
        public byte Read(int device)
        {
            var dev = DeviceFor(device);
            if (dev == null) return 0;
            var b = _bindings[(int)LayoutOf(device)];
            for (int i = 0; i < _pressed.Length; i++) _pressed[i] = IsPressed(dev, b[(ControlAction)i]);
            if (dev is Gamepad pad)
            {
                var stick = pad.leftStick.ReadValue();
                _pressed[(int)ControlAction.Up] |= stick.y > StickDeadZone;
                _pressed[(int)ControlAction.Down] |= stick.y < -StickDeadZone;
                _pressed[(int)ControlAction.Left] |= stick.x < -StickDeadZone;
                _pressed[(int)ControlAction.Right] |= stick.x > StickDeadZone;
            }
            return ControlBindings.ToInput(_pressed);
        }

        private static bool IsPressed(InputDevice dev, string control)
        {
            if (string.IsNullOrEmpty(control)) return false;
            return dev.TryGetChildControl(control) is ButtonControl button && button.isPressed;
        }

        // ---------- Menus ----------

        private const int BitUp = 1, BitDown = 2, BitLeft = 4, BitRight = 8, BitConfirm = 16, BitBack = 32, BitPause = 64;

        /// <summary>Menu buttons newly pressed on a device since the last call for it.</summary>
        public List<MenuButton> MenuPresses(int device)
        {
            var result = new List<MenuButton>();
            var dev = DeviceFor(device);
            int bits = 0;
            if (dev != null)
            {
                byte input = Read(device);
                var b = _bindings[(int)LayoutOf(device)];
                if (FrameInput.Has(input, FrameInput.Up)) bits |= BitUp;
                if (FrameInput.Has(input, FrameInput.Down)) bits |= BitDown;
                if (FrameInput.Has(input, FrameInput.Left)) bits |= BitLeft;
                if (FrameInput.Has(input, FrameInput.Right)) bits |= BitRight;
                bool confirm, back;
                if (dev is Gamepad pad)
                {
                    confirm = pad.buttonSouth.isPressed;
                    back = pad.buttonEast.isPressed;
                }
                else
                {
                    var kb = (Keyboard)dev;
                    confirm = FrameInput.Has(input, FrameInput.L) || (device == Devices.KeyboardA && kb.enterKey.isPressed);
                    back = FrameInput.Has(input, FrameInput.M) || (device == Devices.KeyboardA && kb.backspaceKey.isPressed);
                }
                if (confirm) bits |= BitConfirm;
                if (back) bits |= BitBack;
                if (IsPressed(dev, b[ControlAction.Pause])) bits |= BitPause;
            }
            _lastMenuBits.TryGetValue(device, out int last);
            int fresh = bits & ~last;
            _lastMenuBits[device] = bits;
            if ((fresh & BitUp) != 0) result.Add(MenuButton.Up);
            if ((fresh & BitDown) != 0) result.Add(MenuButton.Down);
            if ((fresh & BitLeft) != 0) result.Add(MenuButton.Left);
            if ((fresh & BitRight) != 0) result.Add(MenuButton.Right);
            if ((fresh & BitConfirm) != 0) result.Add(MenuButton.Confirm);
            if ((fresh & BitBack) != 0) result.Add(MenuButton.Back);
            if ((fresh & BitPause) != 0) result.Add(MenuButton.Pause);
            return result;
        }

        /// <summary>
        /// For remapping: the name of a key or button pressed this frame on the device (relative to the device,
        /// for example "f" or "dpad/up"), or null.
        /// </summary>
        public static string AnyPressedControl(int device)
        {
            var dev = DeviceFor(device);
            if (dev == null) return null;
            foreach (var c in dev.allControls)
            {
                if (!(c is ButtonControl b) || !b.wasPressedThisFrame || c.synthetic) continue;
                string path = c.path;
                string prefix = dev.path + "/";
                return path.StartsWith(prefix) ? path.Substring(prefix.Length) : c.name;
            }
            return null;
        }
    }
}
