// Stand-in for the parts of com.unity.inputsystem that Game/Assets/Scripts uses, so the compile check
// can run without Unity. Signatures follow Input System 1.x. Add members here when the scripts use more.
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine.InputSystem.Controls
{
    public class ButtonControl
    {
        public bool isPressed => false;
        public bool wasPressedThisFrame => false;
        public bool wasReleasedThisFrame => false;
    }

    public class StickControl
    {
        public Vector2 ReadValue() => default;
    }

    public class DpadControl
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

    public class Keyboard
    {
        public static Keyboard current => null;
        private static readonly ButtonControl K = new ButtonControl();
        public ButtonControl wKey => K; public ButtonControl aKey => K; public ButtonControl sKey => K; public ButtonControl dKey => K;
        public ButtonControl uKey => K; public ButtonControl iKey => K; public ButtonControl oKey => K; public ButtonControl jKey => K;
        public ButtonControl upArrowKey => K; public ButtonControl downArrowKey => K;
        public ButtonControl leftArrowKey => K; public ButtonControl rightArrowKey => K;
        public ButtonControl numpad0Key => K; public ButtonControl numpad4Key => K; public ButtonControl numpad5Key => K; public ButtonControl numpad6Key => K;
        public ButtonControl f1Key => K; public ButtonControl f5Key => K;
    }

    public class Gamepad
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
