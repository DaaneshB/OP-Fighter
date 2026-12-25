using System;
using OPFighter.Core.Input;

namespace OPFighter.Core.Tests
{
    /// <summary>
    /// Writes inputs in fighting-game notation, relative to facing. Each token is one frame:
    /// a numpad direction plus optional buttons, with an optional repeat count.
    /// Examples: "2", "3", "6L" (forward + light), "4*40" (back for 40 frames), "5LM" (light + medium).
    /// </summary>
    public static class InputScript
    {
        public static byte Raw(int numpad, string buttons, bool facingRight)
        {
            int col = (numpad - 1) % 3; // 0 back, 1 neutral, 2 forward
            int row = (numpad - 1) / 3; // 0 down, 1 middle, 2 up
            bool forward = col == 2, back = col == 0;
            bool right = facingRight ? forward : back;
            bool left = facingRight ? back : forward;
            return FrameInput.Make(
                up: row == 2, down: row == 0, left: left, right: right,
                l: buttons.Contains('L'), m: buttons.Contains('M'), h: buttons.Contains('H'), s: buttons.Contains('S'));
        }

        public static void Feed(InputBuffer buffer, bool facingRight, string script)
        {
            foreach (var raw in Frames(script, facingRight)) buffer.Push(raw);
        }

        public static System.Collections.Generic.IEnumerable<byte> Frames(string script, bool facingRight)
        {
            foreach (var token in script.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string t = token;
                int repeat = 1;
                int star = t.IndexOf('*');
                if (star >= 0)
                {
                    repeat = int.Parse(t.Substring(star + 1));
                    t = t.Substring(0, star);
                }
                int numpad = t[0] - '0';
                string buttons = t.Substring(1);
                byte raw = Raw(numpad, buttons, facingRight);
                for (int i = 0; i < repeat; i++) yield return raw;
            }
        }

        public static InputBuffer Buffer(string script, bool facingRight = true)
        {
            var b = new InputBuffer();
            Feed(b, facingRight, script);
            return b;
        }
    }
}
