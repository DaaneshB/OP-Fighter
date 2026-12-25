using OPFighter.Core.Data;
using OPFighter.Core.Flow;
using OPFighter.Core.Input;
using OPFighter.Core.Simulation;
using Xunit;

namespace OPFighter.Core.Tests
{
    /// <summary>Phase 6: rounds, training mode, control bindings and the menu flow.</summary>
    public class FlowTests
    {
        private const int Px = GameConstants.SubpixelsPerPixel;
        private static readonly CharacterData D = TestData.Placeholder();

        private static void Idle(Match m, int frames) { for (int i = 0; i < frames; i++) m.Step(0, 0); }

        private static void Run(Match m, string p1, string p2 = "5")
        {
            var a = new System.Collections.Generic.List<byte>(InputScript.Frames(p1, m.State.P1.FacingRight));
            var b = new System.Collections.Generic.List<byte>(InputScript.Frames(p2, m.State.P2.FacingRight));
            int n = a.Count > b.Count ? a.Count : b.Count;
            for (int i = 0; i < n; i++) m.Step(a[i < a.Count ? i : a.Count - 1], b[i < b.Count ? i : b.Count - 1]);
        }

        /// <summary>KOs P2 (or P1) by setting their health low and landing a light.</summary>
        private static void KO(Match m, bool p2Loses = true)
        {
            while (m.State.Phase != MatchPhase.Fight) m.Step(0, 0);
            m.State.P1.PosX = -25 * Px;
            m.State.P2.PosX = 25 * Px;
            if (p2Loses) { m.State.P2.Health = 1; Run(m, "5L 5*20"); }
            else { m.State.P1.Health = 1; Run(m, "5*1", "5L 5*20"); }
        }

        // ---------- Rounds ----------

        [Fact]
        public void Round_intro_holds_both_fighters_then_the_fight_starts()
        {
            var m = new Match(new MatchSettings { RoundIntroFrames = 60 }, D, D);
            Assert.Equal(MatchPhase.Intro, m.State.Phase);
            int x0 = m.State.P1.PosX, timer = m.State.RoundTimer;
            Run(m, "6*59");
            Assert.Equal(MatchPhase.Intro, m.State.Phase);
            Assert.Equal(x0, m.State.P1.PosX);
            Assert.Equal(timer, m.State.RoundTimer);
            Run(m, "6*2");
            Assert.Equal(MatchPhase.Fight, m.State.Phase);
        }

        [Fact]
        public void KO_wins_the_round_and_the_next_round_resets_positions_but_keeps_meter()
        {
            var m = new Match(new MatchSettings(), D, D);
            KO(m);
            Assert.Equal(MatchPhase.KO, m.State.Phase);
            Assert.Equal(1, m.State.WinsP1);
            int meter = m.State.P1.Meter;
            Assert.True(meter > 0);
            for (int i = 0; i < Match.RoundEndFrames && m.State.Round == 1; i++) m.Step(0, 0);
            Assert.Equal(2, m.State.Round);
            Assert.Equal(MatchPhase.Fight, m.State.Phase);
            Assert.Equal(D.Health, m.State.P2.Health);
            Assert.Equal(-GameConstants.PixelsToSubpixels(Match.StartDistancePx), m.State.P1.PosX);
            Assert.Equal(meter, m.State.P1.Meter);
            Assert.Equal(GameConstants.SecondsToFrames(GameConstants.RoundSeconds), m.State.RoundTimer);
        }

        [Fact]
        public void Two_round_wins_end_the_match()
        {
            var m = new Match(new MatchSettings(), D, D);
            KO(m);
            Idle(m, Match.RoundEndFrames);
            KO(m, p2Loses: false);
            Idle(m, Match.RoundEndFrames);
            Assert.Equal(3, m.State.Round);
            KO(m);
            Idle(m, Match.RoundEndFrames);
            Assert.Equal(MatchPhase.MatchOver, m.State.Phase);
            Assert.Equal(1, m.State.Winner);
            Assert.Equal(2, m.State.WinsP1);
            Assert.Equal(1, m.State.WinsP2);
        }

        [Fact]
        public void Time_out_goes_to_the_player_with_more_health()
        {
            var m = new Match(new MatchSettings(), D, D);
            m.State.P1.Health = 500;
            m.State.RoundTimer = 2;
            Idle(m, 2);
            Assert.Equal(MatchPhase.TimeOut, m.State.Phase);
            Assert.Equal(0, m.State.WinsP1);
            Assert.Equal(1, m.State.WinsP2);
        }

        [Fact]
        public void Time_out_with_equal_health_gives_both_the_round()
        {
            var m = new Match(new MatchSettings(), D, D);
            m.State.RoundTimer = 1;
            Idle(m, 1);
            Assert.Equal(1, m.State.WinsP1);
            Assert.Equal(1, m.State.WinsP2);
        }

        [Fact]
        public void Drawn_final_round_is_a_drawn_match()
        {
            var m = new Match(new MatchSettings(), D, D);
            m.State.WinsP1 = 1; m.State.WinsP2 = 1;
            m.State.RoundTimer = 1;
            Idle(m, 1 + Match.RoundEndFrames);
            Assert.Equal(MatchPhase.MatchOver, m.State.Phase);
            Assert.Equal(3, m.State.Winner);
        }

        [Fact]
        public void No_hits_land_after_a_KO()
        {
            var m = new Match(new MatchSettings(), D, D);
            KO(m);
            int p1 = m.State.P1.Health;
            Run(m, "5*5", "5L 5*20");
            Assert.Equal(p1, m.State.P1.Health);
        }

        // ---------- Training ----------

        private static Match TrainingMatch(DummyMode dummy = DummyMode.Stand, bool infiniteHealth = true)
        {
            var o = TrainingOptions.Default;
            o.Dummy = dummy;
            o.InfiniteHealth = infiniteHealth;
            var m = new Match(new MatchSettings { Training = o }, D, D);
            m.State.P1.PosX = -25 * Px;
            m.State.P2.PosX = 25 * Px;
            return m;
        }

        [Fact]
        public void Training_has_no_timer_and_refills_health_after_a_combo()
        {
            var m = TrainingMatch();
            int timer = m.State.RoundTimer;
            Run(m, "5L 5*5");
            Assert.True(m.State.P2.Health < D.Health);
            Run(m, "5*60");
            Assert.Equal(D.Health, m.State.P2.Health);
            Assert.Equal(timer, m.State.RoundTimer);
        }

        [Fact]
        public void Training_never_KOs()
        {
            var m = TrainingMatch(infiniteHealth: false);
            m.State.P2.Health = 1;
            Run(m, "5L 5*60");
            Assert.Equal(MatchPhase.Fight, m.State.Phase);
            Assert.Equal(D.Health, m.State.P2.Health);
        }

        [Fact]
        public void Infinite_meter_keeps_meter_full()
        {
            var m = TrainingMatch();
            var o = m.State.Training; o.InfiniteMeter = true; m.SetTraining(o);
            Run(m, "5");
            Assert.Equal(Meter.Max, m.State.P1.Meter);
            Run(m, "2 3 6 2 3 6S 5*5");
            Assert.Equal(Meter.Max, m.State.P1.Meter);
        }

        [Fact]
        public void Dummy_modes_crouch_jump_and_block()
        {
            var crouch = TrainingMatch(DummyMode.Crouch);
            Run(crouch, "5*3");
            Assert.Equal(StateIds.Crouch, crouch.State.P2.StateId);

            var jump = TrainingMatch(DummyMode.Jump);
            Run(jump, "5*10");
            Assert.True(jump.State.P2.Airborne);

            var block = TrainingMatch(DummyMode.Block);
            Run(block, "2L 2*6");
            Assert.Equal(StateIds.Blockstun, block.State.P2.StateId);
            Assert.Equal(D.Health, block.State.P2.Health);
        }

        [Fact]
        public void Block_dummy_stands_for_overheads()
        {
            var m = TrainingMatch(DummyMode.Block);
            m.State.P1.PosX = -110 * Px; m.State.P2.PosX = 30 * Px;
            Run(m, "9*28 9H");
            for (int i = 0; i < 30 && m.State.P2.StateId != StateIds.Blockstun && m.State.P2.Health == D.Health; i++) Run(m, "5");
            Assert.Equal(StateIds.Blockstun, m.State.P2.StateId);
        }

        [Fact]
        public void Frame_data_reports_startup_and_advantage()
        {
            var m = TrainingMatch();
            Run(m, "5L 5*40");
            var fd = m.State.FrameData;
            Assert.Equal(D.FindMove("5L"), fd.MoveIndex);
            Assert.Equal(4, fd.Startup);
            Assert.True(fd.Connected);
            Assert.False(fd.Blocked);
            Assert.True(fd.HasAdvantage);
            Assert.Equal(4, fd.Advantage);   // matches CombatTests: 5L is +4 on hit
            Assert.Equal(30, fd.Damage);

            var b = TrainingMatch(DummyMode.Block);
            Run(b, "5L 5*40");
            Assert.True(b.State.FrameData.Blocked);
            Assert.Equal(1, b.State.FrameData.Advantage);
        }

        [Fact]
        public void Reset_positions_puts_fighters_in_the_middle_or_corner()
        {
            var m = TrainingMatch();
            m.State.P1.PosX = 200 * Px;
            m.ResetPositions(0);
            Assert.Equal(-m.State.P2.PosX, m.State.P1.PosX);
            m.ResetPositions(1);
            Assert.Equal(Pushing.WallLimit(D), m.State.P2.PosX);
            m.ResetPositions(-1);
            Assert.Equal(-Pushing.WallLimit(D), m.State.P1.PosX);
        }

        [Fact]
        public void Dummy_set_to_controlled_lets_P2_play()
        {
            var m = TrainingMatch(DummyMode.Controlled);
            int x = m.State.P2.PosX;
            Run(m, "5*10", "6*10");
            Assert.True(m.State.P2.PosX < x);
        }

        // ---------- Bindings ----------

        [Fact]
        public void Default_bindings_follow_the_input_plan()
        {
            var a = new ControlBindings(BindingLayout.KeyboardA);
            Assert.Equal("w", a[ControlAction.Up]);
            Assert.Equal("u", a[ControlAction.L]);
            Assert.Equal("j", a[ControlAction.S]);
            var pad = new ControlBindings(BindingLayout.Gamepad);
            Assert.Equal("buttonWest", pad[ControlAction.L]);
            Assert.Equal("buttonNorth", pad[ControlAction.M]);
            Assert.Equal("buttonEast", pad[ControlAction.H]);
            Assert.Equal("rightShoulder", pad[ControlAction.ThrowShortcut]);
            Assert.Equal("rightTrigger", pad[ControlAction.SuperShortcut]);
            Assert.Equal("buttonSouth", pad[ControlAction.S]);
            Assert.Equal("start", pad[ControlAction.Pause]);
        }

        [Fact]
        public void Bindings_save_load_and_rebind()
        {
            var a = new ControlBindings(BindingLayout.KeyboardA);
            a.Rebind(ControlAction.L, "f");
            a.Rebind(ControlAction.M, "f"); // taking "f" from L leaves L unbound
            var back = ControlBindings.FromJson(BindingLayout.KeyboardA, a.ToJson());
            Assert.Equal("f", back[ControlAction.M]);
            Assert.Equal("", back[ControlAction.L]);
            back.ResetToDefaults();
            Assert.Equal("u", back[ControlAction.L]);
            Assert.Equal("u", ControlBindings.FromJson(BindingLayout.KeyboardA, "not json")[ControlAction.L]);
        }

        [Fact]
        public void Shortcut_buttons_press_two_buttons()
        {
            var pressed = new bool[ControlBindings.ActionCount];
            pressed[(int)ControlAction.ThrowShortcut] = true;
            byte throwInput = ControlBindings.ToInput(pressed);
            Assert.True(FrameInput.Has(throwInput, FrameInput.L) && FrameInput.Has(throwInput, FrameInput.M));
            pressed[(int)ControlAction.ThrowShortcut] = false;
            pressed[(int)ControlAction.SuperShortcut] = true;
            byte super = ControlBindings.ToInput(pressed);
            Assert.True(FrameInput.Has(super, FrameInput.S) && FrameInput.Has(super, FrameInput.H));
        }

        // ---------- Menu flow ----------

        private const int Pad = Devices.GamepadBase + 7;

        private static FrontEnd ToCharacterSelect(GameMode mode, int gamepad = Pad)
        {
            var f = new FrontEnd();
            f.AssignDefaults(gamepad);
            if (mode == GameMode.Training) f.Press(Devices.KeyboardA, MenuButton.Down);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.Equal(MenuScreen.Devices, f.Screen);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.Equal(MenuScreen.CharacterSelect, f.Screen);
            return f;
        }

        [Fact]
        public void Default_seats_are_keyboard_P1_and_controller_P2()
        {
            var f = new FrontEnd();
            f.AssignDefaults(Pad);
            Assert.Equal(Devices.KeyboardA, f.Slot[0]);
            Assert.Equal(Pad, f.Slot[1]);
            f.AssignDefaults(Devices.None);
            Assert.Equal(Devices.KeyboardB, f.Slot[1]);
        }

        [Fact]
        public void A_controller_pressing_confirm_takes_P2_from_keyboard_B()
        {
            var f = new FrontEnd();
            f.AssignDefaults(Devices.None);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.Press(Pad, MenuButton.Confirm);
            Assert.Equal(Pad, f.Slot[1]);
            f.Press(Pad, MenuButton.Left); // swap sides
            Assert.Equal(Pad, f.Slot[0]);
            Assert.Equal(Devices.KeyboardA, f.Slot[1]);
        }

        [Fact]
        public void Versus_starts_when_both_players_are_ready()
        {
            var f = ToCharacterSelect(GameMode.Versus);
            f.Press(Devices.KeyboardA, MenuButton.Right);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.Equal(MenuScreen.CharacterSelect, f.Screen);
            f.Press(Pad, MenuButton.Down);       // P2 picks simplified controls
            f.Press(Pad, MenuButton.Confirm);
            Assert.Equal(MenuScreen.Match, f.Screen);
            Assert.Equal("start", f.TakeRequest());
            var s = f.Settings(90);
            Assert.Equal(1, s.CharacterP1);
            Assert.Equal(ControlScheme.Simplified, s.SchemeP2);
            Assert.Equal(90, s.RoundIntroFrames);
            Assert.False(s.Training.Enabled);
        }

        [Fact]
        public void Training_P1_picks_both_fighters_and_gets_training_settings()
        {
            var f = ToCharacterSelect(GameMode.Training);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.Press(Pad, MenuButton.Right);              // P2's device can't pick in training
            f.Press(Devices.KeyboardA, MenuButton.Right);
            f.Press(Devices.KeyboardA, MenuButton.Right);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.Equal(MenuScreen.Match, f.Screen);
            var s = f.Settings(90);
            Assert.Equal(2, s.CharacterP2);
            Assert.True(s.Training.Enabled);
            Assert.Equal(0, s.RoundIntroFrames);
        }

        [Fact]
        public void Pause_menu_changes_training_options()
        {
            var f = ToCharacterSelect(GameMode.Training);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.TakeRequest();
            f.Press(Devices.KeyboardA, MenuButton.Pause);
            Assert.Equal(MenuScreen.Pause, f.Screen);
            f.Press(Devices.KeyboardA, MenuButton.Down);     // Dummy
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.Equal(DummyMode.Crouch, f.Training.Dummy);
            Assert.Equal("training", f.TakeRequest());
            f.Press(Devices.KeyboardA, MenuButton.Down);     // Infinite health
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.False(f.Training.InfiniteHealth);
            f.Press(Devices.KeyboardA, MenuButton.Pause);
            Assert.Equal(MenuScreen.Match, f.Screen);
        }

        [Fact]
        public void Unplugging_P2s_controller_pauses_until_it_returns()
        {
            var f = ToCharacterSelect(GameMode.Versus);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.Press(Pad, MenuButton.Confirm);
            f.DeviceRemoved(Pad);
            Assert.Equal(MenuScreen.Pause, f.Screen);
            Assert.Equal(1, f.Disconnected);
            f.DeviceAdded(Pad);
            Assert.Equal(-1, f.Disconnected);
        }

        [Fact]
        public void A_keyboard_can_take_over_a_disconnected_seat()
        {
            var f = ToCharacterSelect(GameMode.Versus);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.Press(Pad, MenuButton.Confirm);
            f.DeviceRemoved(Pad);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            Assert.Equal(-1, f.Disconnected);
            Assert.Equal(Devices.KeyboardB, f.Slot[1]);
        }

        [Fact]
        public void Results_offer_rematch_character_select_and_title()
        {
            var f = ToCharacterSelect(GameMode.Versus);
            f.Press(Devices.KeyboardA, MenuButton.Confirm);
            f.Press(Pad, MenuButton.Confirm);
            f.TakeRequest();
            f.MatchOver();
            Assert.Equal(MenuScreen.Results, f.Screen);
            f.Press(Pad, MenuButton.Confirm);   // Rematch
            Assert.Equal(MenuScreen.Match, f.Screen);
            Assert.Equal("start", f.TakeRequest());
        }
    }
}
