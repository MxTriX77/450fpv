using System;
using System.IO;
using Fpv450.Input.Radio;
using Fpv450.Sim.Control;
using NUnit.Framework;

namespace Fpv450.Tests.Radio
{
    // Binding the ANGLE switch in Calibrate (D-196, angle-mode 2.1): the pilot flips the switch and leaves it, and the app
    // finds its channel or button and its on position; a stick, a slider in motion, noise, the arm and the restart
    // switches are never taken; the binding is kept with the calibration profile.
    public sealed class AngleSwitchTests
    {
        const int Low = 172, Mid = 992, High = 1811; // a switch's three places, as the spec has them
        const int Ch5 = 4, Ch6 = 5, Ch7 = 6, Ch8 = 7; // the report's axes

        // A TX12 profile: AETR on channels 1–4, the arm on channel 5, the restart on channel 8.
        static CalibrationProfile Profile()
        {
            var p = new CalibrationProfile { Name = "TX12", Device = "RadioMaster TX12 (test)" };
            foreach (var (c, axis) in new[] { (p.Roll, 0), (p.Pitch, 1), (p.Throttle, 2), (p.Yaw, 3) })
            {
                c.Axis = axis;
                c.Min = 0;
                c.Centre = 1024;
                c.Max = 2047;
            }
            p.Arm = new ArmCalibration { Control = ArmControl.Axis, Index = Ch5, Threshold = 1023, OnHigh = true };
            p.Restart = new ArmCalibration { Control = ArmControl.Axis, Index = Ch8, Threshold = 1023, OnHigh = true };
            return p;
        }

        // The Calibrate screen's path from the moment Bind is pressed: each report is recorded and played at its stamp
        // through the input thread's reader and its tap into the choice. A report every 2 ms.
        sealed class Bench
        {
            public readonly int[] Axes = { 1024, 1024, 0, 1024, Low, Low, Low, Low };
            public ulong Buttons;
            public long Now = 1000000;
            public readonly AngleChoice Choice;

            readonly VirtualClock _clock = new VirtualClock();
            readonly RecordedRadio _radio;
            readonly RadioReader _reader;
            readonly ReportTap _tap = new ReportTap(8);
            readonly RadioReport _report = new RadioReport(8);

            public Bench(CalibrationProfile profile = null)
            {
                _radio = new RecordedRadio("RadioMaster TX12 (test)", InputSource.Radio, Tx12Stream.Axes, 24) { Clock = _clock };
                _reader = new RadioReader(() => _radio) { Tap = _tap };
                Choice = new AngleChoice(profile ?? Profile(), Tx12Stream.Axes);
            }

            // The radio as it is now for ms, each report first through each (its time from the hold's start, µs); stops
            // once bound.
            public Bench Hold(int ms, Action<long> each = null)
            {
                long from = Now;
                for (; Now < from + ms * 1000L && Choice.Result == null; Now += 2000)
                {
                    each?.Invoke(Now - from);
                    _radio.Add(Now, Axes, Buttons);
                    _clock.Now = Now;
                    Assert.IsTrue(_reader.Pump(0));
                    while (_tap.TryRead(_report)) Choice.Feed(_report);
                }
                return this;
            }

            public Bench Set(int axis, int value, int ms)
            {
                Axes[axis] = value;
                return Hold(ms);
            }

            public Bench Press(ulong buttons, int ms)
            {
                Buttons = buttons;
                return Hold(ms);
            }
        }

        static bool On(SwitchWindow sw, int value)
        {
            var r = new RadioReport(8);
            if (sw.Control == ArmControl.Axis) r.Axes[sw.Index] = value;
            else r.Buttons = value == 0 ? 0 : 1UL << sw.Index;
            return sw.On(r);
        }

        static void AssertWindow(SwitchWindow sw, int[] on, int[] off)
        {
            foreach (int v in on) Assert.IsTrue(On(sw, v), v + " is on");
            foreach (int v in off) Assert.IsFalse(On(sw, v), v + " is off");
        }

        // ---- What binds ----

        [Test]
        public void ATwoPositionSwitchBindsWhereItRests()
        {
            Bench b = new Bench().Hold(500);
            StringAssert.Contains("Flip the ANGLE switch on and leave it", b.Choice.Prompt);
            long flipped = b.Now;
            b.Set(Ch6, High, 3000);
            Assert.AreEqual((ArmControl.Axis, Ch6), (b.Choice.Result.Control, b.Choice.Result.Index));
            Assert.That(b.Now - flipped, Is.InRange(1000000, 1300000), "at rest for 1.0 s");
            Assert.AreEqual("ANGLE on channel 6.", b.Choice.Prompt);
            AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { 0, Low, 1400 });

            // A switch whose on is the low end: the window runs to that end.
            b = new Bench { Axes = { [Ch6] = High } }.Hold(500).Set(Ch6, Low, 3000);
            AssertWindow(b.Choice.Result, new[] { 0, Low, 582 }, new[] { 583, Mid, High, 2047 });
        }

        [Test]
        public void AThreePositionSwitchBindsItsMiddle()
        {
            foreach (int end in new[] { Low, High })
            {
                Bench b = new Bench { Axes = { [Ch7] = end } }.Hold(500).Set(Ch7, Mid, 3000);
                Assert.AreEqual("channel 7", b.Choice.Result.Where);
                AssertWindow(b.Choice.Result, new[] { 787, Mid, 1197 }, new[] { 0, Low, 786, 1198, High, 2047 });
            }
        }

        [Test]
        public void AThreePositionSwitchBindsItsEndThroughOrPastItsMiddle()
        {
            Bench b = new Bench().Hold(500).Set(Ch7, Mid, 100).Set(Ch7, High, 3000); // through it
            AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { Low, Mid, 1400 });

            b = new Bench().Hold(500).Set(Ch7, Mid, 500); // resting in it
            Assert.IsNull(b.Choice.Result, "half a second in the middle is no choice");
            b.Set(Ch7, High, 3000);
            AssertWindow(b.Choice.Result, new[] { 1606, High, 2047 }, new[] { Low, Mid, 1605 });
        }

        [Test]
        public void AButtonIsOnWhileItIsPressed()
        {
            Bench b = new Bench().Hold(500).Press(1UL << 2, 1002);
            Assert.AreEqual((ArmControl.Button, 2), (b.Choice.Result?.Control, b.Choice.Result?.Index), "held for 1.0 s");
            Assert.AreEqual("ANGLE on button 3.", b.Choice.Prompt);
            AssertWindow(b.Choice.Result, new[] { 1 }, new[] { 0 });
            Assert.IsNull(AngleChoice.Warning(b.Choice.Result));

            // Tapped and let go, it rests released: bound the other way round, and the row says so.
            b = new Bench().Hold(500).Press(1UL << 2, 400).Press(0, 3000);
            AssertWindow(b.Choice.Result, new[] { 0 }, new[] { 1 });
            StringAssert.Contains("hold the button down", AngleChoice.Warning(b.Choice.Result));
        }

        // The switch already on when Bind is pressed: nothing moves, the help says to flip it off and back on before it
        // speaks of the mixer, and that flip binds it the right way round.
        [Test]
        public void ASwitchAlreadyOnBindsOnceFlippedOffAndBackOn()
        {
            Bench b = new Bench { Axes = { [Ch6] = High } }.Hold(4900);
            Assert.IsNull(b.Choice.Help, "under 5 s");
            b.Hold(200);
            string help = b.Choice.Help;
            Assert.That(help.IndexOf("flip it off and back on", StringComparison.Ordinal), Is.InRange(0, help.IndexOf("MIXES", StringComparison.Ordinal)));
            b.Set(Ch6, Low, 500);
            Assert.IsNull(b.Choice.Help, "it moved");
            b.Set(Ch6, High, 3000);
            AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { Low, 1400 });

            b = new Bench { Buttons = 1UL << 9 }.Hold(5100).Press(0, 500).Press(1UL << 9, 3000);
            AssertWindow(b.Choice.Result, new[] { 1 }, new[] { 0 });
        }

        // A TX12's channels 9–32 are one bit each, pressed above the centre: the middle of a three-position switch there
        // reads as its low end.
        [Test]
        public void AThreePositionSwitchOnAButtonChannelHasNoMiddle()
        {
            Bench b = new Bench().Hold(5100); // flipped to its middle: the radio sends no change
            StringAssert.Contains("middle position needs one of channels 5 to 8", b.Choice.Help);
            b.Press(1, 3000); // then to its high end
            Assert.AreEqual("button 1", b.Choice.Result.Where);
            AssertWindow(b.Choice.Result, new[] { 1 }, new[] { 0 });

            b = new Bench { Buttons = 1 }.Hold(500).Press(0, 3000); // from its high end to its middle: its low end is on too
            StringAssert.Contains("middle position needs one of channels 5 to 8", AngleChoice.Warning(b.Choice.Result));
        }

        // One switch mixed onto two channels and a button: one is taken, the axis that moved most.
        [Test]
        public void OneSwitchOnSeveralChannelsBindsOne()
        {
            Bench b = new Bench().Hold(500);
            b.Axes[Ch6] = Mid;
            b.Axes[Ch7] = High;
            b.Press(1, 3000);
            Assert.AreEqual("channel 7", b.Choice.Result.Where);
        }

        // ---- What does not ----

        [Test]
        public void AStickIsNeverTaken()
        {
            for (int stick = 0; stick < 4; stick++)
            {
                Bench b = new Bench().Hold(500).Set(stick, 2047, 2000).Set(stick, 0, 2000);
                Assert.IsNull(b.Choice.Result, "channel " + (stick + 1));
            }
        }

        [Test]
        public void ASliderInMotionIsNotTaken()
        {
            foreach (int seconds in new[] { 1, 4, 20 }) // half its range
            {
                Bench b = new Bench().Hold(500);
                b.Hold(seconds * 1000, t => b.Axes[Ch6] = Low + (int)(1024 * t / (seconds * 1000000L)));
                Assert.IsNull(b.Choice.Result, "in " + seconds + " s");
            }
        }

        // 1 % of the range either way on every free channel (and the sticks), 10 s: nothing, and the help after 5 s. The
        // same noise on a switch neither stops its bind nor reaches its window's edge.
        [Test]
        public void NoiseIsNotASwitch()
        {
            var random = new Random(196);
            int[] still = new Bench().Axes;
            void Jitter(Bench b)
            {
                for (int i = 0; i < 8; i++) b.Axes[i] = Math.Max(0, still[i] + random.Next(-20, 21));
            }

            Bench quiet = new Bench();
            quiet.Hold(4900, _ => Jitter(quiet));
            Assert.IsNull(quiet.Choice.Help);
            quiet.Hold(5100, _ => Jitter(quiet));
            Assert.IsNull(quiet.Choice.Result);
            StringAssert.Contains("the radio sends it on no channel", quiet.Choice.Help);

            Bench flipped = new Bench();
            flipped.Hold(500, _ => Jitter(flipped));
            still[Ch6] = High;
            flipped.Hold(3000, _ => Jitter(flipped));
            Assert.AreEqual("channel 6", flipped.Choice.Result.Where);
            AssertWindow(flipped.Choice.Result, new[] { High - 20, High + 20 }, new[] { Low - 20, Low + 20, Mid });
        }

        [Test]
        public void AFlickShorterThanTheSettleIsNotTaken()
        {
            Bench b = new Bench().Hold(500).Set(Ch6, High, 150).Set(Ch6, Low, 3000);
            Assert.IsNull(b.Choice.Result);
            Assert.IsNull(b.Choice.Help, "5 s from the flick");
            b.Hold(2100);
            Assert.IsNotNull(b.Choice.Help);
        }

        [Test]
        public void TheArmAndTheRestartSwitchesAreRefusedByName()
        {
            foreach (int to in new[] { High, Mid }) // the arm's threshold is 1023: a third position that is still disarmed
            {
                Bench b = new Bench().Hold(500).Set(Ch5, to, 3000);
                Assert.IsNull(b.Choice.Result);
                StringAssert.Contains("the arm switch (channel 5)", b.Choice.Prompt);
                StringAssert.Contains("another channel", b.Choice.Prompt);
                b.Set(Ch5, Low, 500);
                StringAssert.Contains("the arm switch (channel 5)", b.Choice.Prompt, "flipped back");
                b.Set(Ch8, High, 2000);
                Assert.IsNull(b.Choice.Result);
                StringAssert.Contains("the restart switch (channel 8)", b.Choice.Prompt);
                b.Set(Ch8, Low, 500).Set(Ch6, High, 3000);
                Assert.AreEqual("ANGLE on channel 6.", b.Choice.Prompt);
            }

            CalibrationProfile p = Profile();
            p.Arm = new ArmCalibration { Control = ArmControl.Button, Index = 3, OnHigh = true };
            Bench button = new Bench(p).Hold(500).Press(1UL << 3, 3000);
            Assert.IsNull(button.Choice.Result);
            StringAssert.Contains("the arm switch (button 4)", button.Choice.Prompt);
        }

        [Test]
        public void WithoutARadioOrACalibrationTheRowSaysWhatComesFirst()
        {
            Assert.AreEqual("connect the radio", AngleChoice.Blocked(false, Profile()));
            Assert.AreEqual("connect the radio", AngleChoice.Blocked(false, null));
            Assert.AreEqual("calibrate the radio first", AngleChoice.Blocked(true, null));
            Assert.IsNull(AngleChoice.Blocked(true, Profile()), "Bind can be pressed");
        }

        // ---- Kept with the profile ----

        // Bound to channel 6, bound again to channel 7, then unbound, each saved and read back as after an app restart; a
        // profile without a switch writes the file that was written before ANGLE, and reads it.
        [Test]
        public void TheBindingIsKeptWithTheProfile()
        {
            string dir = Path.Combine(Path.GetTempPath(), "fpv450-angle-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new CalibrationStore(dir);
                store.Put(Profile());
                store.Save();
                string before = File.ReadAllText(store.FilePath);
                StringAssert.DoesNotContain("angle", before);
                CalibrationProfile p = CalibrationStore.Load(dir).ActiveProfile;
                Assert.AreEqual((ArmControl.None, "no switch"), (p.Angle.Control, p.Angle.Where));
                Assert.IsFalse(p.Angle.On(new RadioReport(8)), "none bound: off");
                Assert.AreEqual((0, Ch5, Ch8), (p.Roll.Axis, p.Arm.Index, p.Restart.Index), "the rest of the old profile");

                foreach (int channel in new[] { Ch6, Ch7 })
                {
                    store = CalibrationStore.Load(dir);
                    store.ActiveProfile.Angle = new Bench(store.ActiveProfile).Hold(500).Set(channel, High, 3000).Choice.Result;
                    store.Save();
                    TestContext.WriteLine(File.ReadAllText(store.FilePath));
                    CalibrationStore back = CalibrationStore.Load(dir);
                    SwitchWindow sw = back.ActiveProfile.Clone().Angle;
                    Assert.AreEqual((ArmControl.Axis, channel, 1401, 2047), (sw.Control, sw.Index, sw.Low, sw.High));
                    Assert.AreEqual(store.ToJson(), back.ToJson());
                    AssertWindow(sw, new[] { High }, new[] { Low });
                }

                store = CalibrationStore.Load(dir);
                store.ActiveProfile.Angle = new SwitchWindow();
                store.Save();
                Assert.AreEqual(before, File.ReadAllText(store.FilePath), "unbound");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ANewCalibrationKeepsTheBindingWhenItsChannelIsFree()
        {
            CalibrationProfile last = Profile();
            last.Angle = new SwitchWindow { Control = ArmControl.Axis, Index = Ch6, Low = 1401, High = 2047 };
            SwitchWindow After(Action<CalibrationProfile> change)
            {
                CalibrationProfile next = Profile();
                change(next);
                AngleChoice.Keep(last, next);
                return next.Angle;
            }

            SwitchWindow kept = After(_ => { });
            Assert.AreEqual((ArmControl.Axis, Ch6, 1401, 2047), (kept.Control, kept.Index, kept.Low, kept.High));
            Assert.AreNotSame(last.Angle, kept);
            Assert.AreEqual(ArmControl.None, After(p => p.Device = "Another radio").Control);
            Assert.AreEqual(ArmControl.None, After(p => p.Arm.Index = Ch6).Control, "now the arm switch");
            Assert.AreEqual(ArmControl.None, After(p => p.Restart.Index = Ch6).Control, "now the restart switch");
            Assert.AreEqual(ArmControl.None, After(p => p.Yaw.Axis = Ch6).Control, "now a stick");
            var first = Profile();
            AngleChoice.Keep(null, first);
            Assert.AreEqual(ArmControl.None, first.Angle.Control, "the first calibration");
        }
    }
}
