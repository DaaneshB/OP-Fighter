using System.Collections.Generic;
using OPFighter.Core.Presentation;
using OPFighter.Core.Simulation;
using UnityEngine;

namespace OPFighter.Game
{
    /// <summary>
    /// Hit sparks, block shards, the parry flash, throw dust, the super background and screen shake, all drawn as
    /// simple pixel shapes from <see cref="FrameEvents"/>. Sprite-based effects can replace the shapes later without
    /// touching the simulation. Ages count simulation steps, so effects keep playing through hitstop.
    /// </summary>
    public sealed class EffectsView
    {
        private struct Effect
        {
            public FrameEvent Event;
            public int Born;
        }

        private readonly List<Effect> _effects = new List<Effect>();
        private readonly List<FrameEvent> _frame = new List<FrameEvent>();
        private MatchState _before;
        private int _tick, _shakeUntil, _shakeAmp, _flashUntil;
        private Color _flashColor;

        public SoundHooks Sound;

        public void Clear()
        {
            _effects.Clear();
            _before = null;
            _shakeUntil = _flashUntil = 0;
        }

        /// <summary>Call just before Match.Step.</summary>
        public void BeforeStep(MatchState st)
        {
            if (_before == null) _before = st.Clone();
            else _before.CopyFrom(st);
        }

        /// <summary>Call just after Match.Step.</summary>
        public void AfterStep(MatchState st, OPFighter.Core.Data.CharacterData d1, OPFighter.Core.Data.CharacterData d2)
        {
            _tick++;
            if (_before == null) return;
            FrameEvents.Diff(_before, st, d1, d2, _frame);
            foreach (var e in _frame)
            {
                _effects.Add(new Effect { Event = e, Born = _tick });
                Sound?.Play(e.Cue);
                switch (e.Kind)
                {
                    case EventKind.Hit when e.Weight == Weight.Heavy: Shake(10, 3); break;
                    case EventKind.Hit when e.Weight == Weight.Medium: Shake(6, 1); break;
                    case EventKind.Parry: Flash(6, new Color(0.55f, 0.85f, 1f, 0.45f)); break;
                    case EventKind.KO: Flash(10, new Color(1f, 1f, 1f, 0.7f)); Shake(16, 4); break;
                }
            }
            _effects.RemoveAll(fx => _tick - fx.Born > Lifetime(fx.Event));
        }

        private void Shake(int frames, int amp)
        {
            if (_tick + frames > _shakeUntil) _shakeUntil = _tick + frames;
            if (amp > _shakeAmp || _tick >= _shakeUntil - frames) _shakeAmp = amp;
        }

        private void Flash(int frames, Color c) { _flashUntil = _tick + frames; _flashColor = c; }

        /// <summary>Camera offset for this frame, in native pixels: alternates sides and dies down.</summary>
        public void ShakeOffset(out int x, out int y)
        {
            int left = _shakeUntil - _tick;
            if (left <= 0) { x = y = 0; return; }
            int amp = Mathf.Max(1, _shakeAmp * left / 10);
            x = (_tick & 1) == 0 ? amp : -amp;
            y = (_tick & 2) == 0 ? amp / 2 : -(amp / 2);
        }

        private static int Lifetime(FrameEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.Hit: return e.Weight == Weight.Heavy ? 16 : e.Weight == Weight.Medium ? 12 : 9;
                case EventKind.Block: return 8;
                case EventKind.Parry: return 14;
                case EventKind.Throw: return 14;
                case EventKind.Super: return 40;
                default: return 0;
            }
        }

        /// <summary>The super background: dark screen with speed lines in the owner's colour. Draw behind the fighters.</summary>
        public void DrawSuperBackground(Stage stage, MatchState st)
        {
            if (st.FlashOwner == 0) return;
            stage.ScreenFill(0, 0, Stage.W, Stage.H, new Color(0f, 0f, 0.05f, 0.7f));
            var c = st.FlashOwner == 1 ? new Color(1f, 0.55f, 0.2f, 0.5f) : new Color(0.35f, 0.65f, 1f, 0.5f);
            for (int i = 0; i < 14; i++)
            {
                int y = (i * 37 + _tick * 3) % Stage.H;
                int x = (i * 71 + _tick * 11) % (Stage.W + 120) - 120;
                stage.ScreenFill(x, y, 60 + (i % 3) * 30, 1, c);
            }
        }

        /// <summary>Sparks and the screen flash. Draw after the fighters.</summary>
        public void Draw(Stage stage)
        {
            foreach (var fx in _effects) DrawOne(stage, fx.Event, _tick - fx.Born);
            if (_tick < _flashUntil) stage.ScreenFill(0, 0, Stage.W, Stage.H, _flashColor);
        }

        private static readonly Color Core = Color.white;
        private static readonly Color Hot = new Color(1f, 0.85f, 0.3f);
        private static readonly Color Ember = new Color(1f, 0.45f, 0.15f);
        private static readonly Color Shard = new Color(0.7f, 0.85f, 1f);
        private static readonly Color ParryBlue = new Color(0.45f, 0.85f, 1f);
        private static readonly Color Dust = new Color(0.85f, 0.8f, 0.7f, 0.8f);

        private static void DrawOne(Stage s, FrameEvent e, int age)
        {
            int dir = e.FacingRight ? 1 : -1;
            switch (e.Kind)
            {
                case EventKind.Hit:
                {
                    int size = e.Weight == Weight.Heavy ? 14 : e.Weight == Weight.Medium ? 10 : 7;
                    if (age < 3) { int c = size / 2 + 2 - age; s.Fill(e.X - c, e.Y - c, c * 2, c * 2, Core); }
                    // Rays fly out mostly away from the attacker and shorten as they age.
                    for (int i = 0; i < 6; i++)
                    {
                        int dx = dir * (2 + (i * 5) % 7), dy = (i - 2) * 2;
                        int dist = age * 2 + 3, len = Mathf.Max(1, size - age);
                        Color col = age < size / 3 ? Hot : Ember;
                        s.Fill(e.X + dx * dist / 4, e.Y + dy * dist / 4, dir > 0 ? len : 2, dir > 0 ? 2 : len, col);
                    }
                    break;
                }
                case EventKind.Block:
                    for (int i = 0; i < 4; i++)
                        s.Fill(e.X + dir * (age * (1 + i % 2)), e.Y + (i - 2) * (2 + age), 3, 3, Shard);
                    if (age < 2) s.Outline(e.X - 6, e.Y - 8, 12, 16, Shard);
                    break;
                case EventKind.Parry:
                {
                    int r = 4 + age * 2;
                    s.Outline(e.X - r, e.Y - r, r * 2, r * 2, ParryBlue);
                    if (age < 4) s.Fill(e.X - 3, e.Y - 3, 6, 6, Core);
                    break;
                }
                case EventKind.Throw:
                    for (int i = -2; i <= 2; i++) s.Fill(e.X + i * (4 + age), 0, 3, Mathf.Max(1, 5 - age / 3), Dust);
                    break;
            }
        }
    }

    /// <summary>
    /// Plays Resources/Audio/&lt;cue&gt; for each event (hit_light, hit_medium, hit_heavy, block, parry, throw, super,
    /// ko, fight). Missing clips are skipped, so sounds can be added one file at a time.
    /// </summary>
    public sealed class SoundHooks
    {
        private readonly AudioSource _source;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        public SoundHooks(AudioSource source) { _source = source; }

        public void Play(string cue)
        {
            if (!_clips.TryGetValue(cue, out var clip)) _clips[cue] = clip = Resources.Load<AudioClip>("Audio/" + cue);
            if (clip != null && _source != null) _source.PlayOneShot(clip);
        }
    }
}
