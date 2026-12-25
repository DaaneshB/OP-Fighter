using System.Runtime.InteropServices;
using System.Text;
using OPFighter.Core.Simulation;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>
    /// Lets the browser test drive and read the game. Each simulated frame the state is published to
    /// <c>window.opfState</c> as JSON. JavaScript can override a player's input with
    /// <c>unityInstance.SendMessage("MatchRunner", "DebugInput", "1 6L")</c> (player, numpad + buttons, relative to that
    /// player's facing), clear it with <c>"1 off"</c>, and reset with <c>SendMessage("MatchRunner", "DebugReset")</c>.
    /// A comma list plays one token per frame and then holds the last one: <c>"2 5*2,6,5"</c> waits 2 frames, taps
    /// forward for one frame, then stands. Messages sent in the same JavaScript call start on the same frame.
    /// </summary>
    public sealed class DebugBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void OPF_PublishState(string json);
#else
        private static void OPF_PublishState(string json) { }
#endif

        private readonly System.Collections.Generic.List<string>[] _queue =
            { new System.Collections.Generic.List<string>(), new System.Collections.Generic.List<string>() };
        private readonly StringBuilder _sb = new StringBuilder(512);

        /// <summary>Parses "&lt;player 1|2&gt; &lt;token|off&gt;".</summary>
        public void SetOverride(string command)
        {
            if (string.IsNullOrEmpty(command)) return;
            var parts = command.Trim().Split(' ');
            if (parts.Length != 2) return;
            int p = parts[0] == "2" ? 1 : 0;
            var q = _queue[p];
            q.Clear();
            if (parts[1] == "off") return;
            foreach (var raw in parts[1].Split(','))
            {
                string token = raw;
                int repeat = 1, star = raw.IndexOf('*');
                if (star > 0 && int.TryParse(raw.Substring(star + 1), out int r) && r > 0) { token = raw.Substring(0, star); repeat = r; }
                for (int i = 0; i < repeat && q.Count < 600; i++) q.Add(token);
            }
        }

        public void ClearOverrides() { _queue[0].Clear(); _queue[1].Clear(); }

        /// <summary>The override for a player this frame as raw input, or -1 when the real controls should be used.
        /// Call once per simulated frame: it advances the player's token list.</summary>
        public int Override(int player, bool facingRight)
        {
            var q = _queue[player];
            if (q.Count == 0) return -1;
            string token = q[0];
            if (q.Count > 1) q.RemoveAt(0);
            if (token.Length == 0) return -1;
            int numpad = token[0] - '0';
            if (numpad < 1 || numpad > 9) return -1;
            string b = token.Substring(1);
            int col = (numpad - 1) % 3, row = (numpad - 1) / 3;
            bool forward = col == 2, back = col == 0;
            return OPFighter.Core.Input.FrameInput.Make(
                row == 2, row == 0, facingRight ? back : forward, facingRight ? forward : back,
                b.IndexOf('L') >= 0, b.IndexOf('M') >= 0, b.IndexOf('H') >= 0, b.IndexOf('S') >= 0);
        }

        public void Publish(MatchState st, string screen)
        {
            _sb.Clear();
            _sb.Append("{\"frame\":").Append(st.Frame)
               .Append(",\"screen\":\"").Append(screen).Append('"')
               .Append(",\"round\":").Append(st.Round)
               .Append(",\"winsP1\":").Append(st.WinsP1)
               .Append(",\"winsP2\":").Append(st.WinsP2)
               .Append(",\"phase\":\"").Append(st.Phase.ToString()).Append('"')
               .Append(",\"timer\":").Append(st.RoundTimer)
               .Append(",\"hash\":").Append(st.ComputeHash())
               .Append(",\"freeze\":").Append(st.FreezeFrames)
               .Append(",\"p1\":"); Fighter(st.P1);
            _sb.Append(",\"p2\":"); Fighter(st.P2);
            _sb.Append('}');
            OPF_PublishState(_sb.ToString());
        }

        private void Fighter(in FighterState f)
        {
            _sb.Append("{\"x\":").Append(f.PosX)
               .Append(",\"y\":").Append(f.PosY)
               .Append(",\"health\":").Append(f.Health)
               .Append(",\"state\":").Append(f.StateId)
               .Append(",\"stateName\":\"").Append(StateIds.Name(f.StateId)).Append('"')
               .Append(",\"facingRight\":").Append(f.FacingRight ? "true" : "false")
               .Append(",\"combo\":").Append(f.ComboHits)
               .Append(",\"meter\":").Append(f.Meter)
               .Append(",\"parries\":").Append(f.Parries)
               .Append('}');
        }
    }
}
