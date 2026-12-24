using System;
using System.Text;
using OPFighter.Core.Data;

namespace OPFighter.Core.Input
{
    /// <summary>Everything a player can bind to a key or button.</summary>
    public enum ControlAction : byte
    {
        Up, Down, Left, Right, L, M, H, S,
        /// <summary>Presses L and M together (throw).</summary>
        ThrowShortcut,
        /// <summary>Presses S and H together (simplified super).</summary>
        SuperShortcut,
        Pause,
    }

    /// <summary>Which kind of device a set of bindings is for.</summary>
    public enum BindingLayout : byte { KeyboardA, KeyboardB, Gamepad }

    /// <summary>
    /// Maps each action to an Input System control name (keyboard: "w", "upArrow", "numpad4"; gamepad: "buttonWest",
    /// "rightShoulder", "dpad/up"). Plain C# so defaults and saving are tested without Unity; the Unity side looks
    /// the names up on the device. Gamepads also always move with the left stick.
    /// </summary>
    public sealed class ControlBindings
    {
        public static readonly int ActionCount = Enum.GetValues(typeof(ControlAction)).Length;

        public BindingLayout Layout { get; }
        private readonly string[] _controls;

        public ControlBindings(BindingLayout layout)
        {
            Layout = layout;
            _controls = (string[])Defaults(layout).Clone();
        }

        public string this[ControlAction a]
        {
            get => _controls[(int)a];
            set => _controls[(int)a] = value ?? "";
        }

        public void ResetToDefaults() => Array.Copy(Defaults(Layout), _controls, ActionCount);

        /// <summary>Binds an action to a control; any other action that used the same control is left unbound.</summary>
        public void Rebind(ControlAction action, string control)
        {
            for (int i = 0; i < ActionCount; i++)
                if (_controls[i] == control) _controls[i] = "";
            _controls[(int)action] = control;
        }

        /// <summary>
        /// Turns the set of pressed actions into the core's 8-bit input, adding the shortcut buttons.
        /// pressed is indexed by <see cref="ControlAction"/>.
        /// </summary>
        public static byte ToInput(bool[] pressed)
        {
            bool l = pressed[(int)ControlAction.L] || pressed[(int)ControlAction.ThrowShortcut];
            bool m = pressed[(int)ControlAction.M] || pressed[(int)ControlAction.ThrowShortcut];
            bool h = pressed[(int)ControlAction.H] || pressed[(int)ControlAction.SuperShortcut];
            bool s = pressed[(int)ControlAction.S] || pressed[(int)ControlAction.SuperShortcut];
            return FrameInput.Make(pressed[(int)ControlAction.Up], pressed[(int)ControlAction.Down],
                                   pressed[(int)ControlAction.Left], pressed[(int)ControlAction.Right], l, m, h, s);
        }

        public string ToJson()
        {
            var sb = new StringBuilder("{");
            for (int i = 0; i < ActionCount; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(((ControlAction)i).ToString()).Append("\":\"").Append(_controls[i].Replace("\"", "")).Append('"');
            }
            return sb.Append('}').ToString();
        }

        /// <summary>Loads saved bindings; missing or unreadable entries keep their defaults.</summary>
        public static ControlBindings FromJson(BindingLayout layout, string json)
        {
            var b = new ControlBindings(layout);
            if (string.IsNullOrEmpty(json)) return b;
            JsonValue j;
            try { j = Json.Parse(json); }
            catch (FormatException) { return b; }
            if (j.Kind != JsonKind.Object) return b;
            for (int i = 0; i < ActionCount; i++)
            {
                var v = j.Get(((ControlAction)i).ToString());
                if (v != null && v.Kind == JsonKind.String) b._controls[i] = v.AsString();
            }
            return b;
        }

        private static readonly string[] KeyboardADefaults =
            { "w", "s", "a", "d", "u", "i", "o", "j", "k", "l", "escape" };
        private static readonly string[] KeyboardBDefaults =
            { "upArrow", "downArrow", "leftArrow", "rightArrow", "numpad4", "numpad5", "numpad6", "numpad0", "numpad1", "numpad2", "numpadEnter" };
        private static readonly string[] GamepadDefaults =
            // DB's DualSense layout: Square, Triangle, Circle = L, M, H; Cross = S; R1 = throw; R2 = super; Options = pause.
            { "dpad/up", "dpad/down", "dpad/left", "dpad/right", "buttonWest", "buttonNorth", "buttonEast", "buttonSouth",
              "rightShoulder", "rightTrigger", "start" };

        public static string[] Defaults(BindingLayout layout)
        {
            switch (layout)
            {
                case BindingLayout.KeyboardA: return KeyboardADefaults;
                case BindingLayout.KeyboardB: return KeyboardBDefaults;
                default: return GamepadDefaults;
            }
        }
    }
}
