// Stand-in for the parts of com.unity.inputsystem that Game/Assets/Scripts uses, so the compile check
// can run without Unity. Signatures follow Input System 1.x. Add members here when the scripts use more.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.InputSystem
{
    public class InputControl
    {
        public string name => "";
        public string path => "";
        public bool synthetic => false;
    }

    public enum InputDeviceChange { Added, Removed, Disconnected, Reconnected, Enabled, Disabled, UsageChanged, ConfigurationChanged, SoftReset, HardReset }

    public class InputDevice : InputControl
    {
        public int deviceId => 0;
        public IReadOnlyList<InputControl> allControls => new InputControl[0];
        public InputControl TryGetChildControl(string path) => null;
    }

    public static class InputSystem
    {
        public static event Action<InputDevice, InputDeviceChange> onDeviceChange { add { } remove { } }
    }
}

namespace UnityEngine.InputSystem.Controls
{
    public class ButtonControl : InputControl
    {
        public bool isPressed => false;
        public bool wasPressedThisFrame => false;
        public bool wasReleasedThisFrame => false;
    }

    public class StickControl : InputControl
    {
        public Vector2 ReadValue() => default;
    }

    public class DpadControl : InputControl
    {
        public ButtonControl up { get; } = new ButtonControl();
        public ButtonControl down { get; } = new ButtonControl();
        public ButtonControl left { get; } = new ButtonControl();
        public ButtonControl right { get; } = new ButtonControl();
    }
}

namespace UnityEngine.InputSystem
{
    using UnityEngine.InputSystem.Controls;

    public class Keyboard : InputDevice
    {
        public static Keyboard current => null;
        private static readonly ButtonControl K = new ButtonControl();
        public ButtonControl wKey => K; public ButtonControl aKey => K; public ButtonControl sKey => K; public ButtonControl dKey => K;
        public ButtonControl enterKey => K; public ButtonControl backspaceKey => K; public ButtonControl escapeKey => K;
        public ButtonControl f1Key => K; public ButtonControl f5Key => K;
    }

    public class Gamepad : InputDevice
    {
        public static IReadOnlyList<Gamepad> all => new Gamepad[0];
        public StickControl leftStick { get; } = new StickControl();
        public DpadControl dpad { get; } = new DpadControl();
        public ButtonControl buttonWest { get; } = new ButtonControl();
        public ButtonControl buttonNorth { get; } = new ButtonControl();
        public ButtonControl buttonSouth { get; } = new ButtonControl();
        public ButtonControl buttonEast { get; } = new ButtonControl();
        public ButtonControl rightShoulder { get; } = new ButtonControl();
        public ButtonControl leftShoulder { get; } = new ButtonControl();
    }
}
