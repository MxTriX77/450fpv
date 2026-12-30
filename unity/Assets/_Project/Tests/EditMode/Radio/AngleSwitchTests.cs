using System;
using System.IO;
using Fpv450.Input.Radio;
using Fpv450.Sim.Control;
using Fpv450.Sim.Tests;
using NUnit.Framework;

namespace Fpv450.Tests.Radio
{
    // Binding the ANGLE switch in Calibrate (D-196, angle-mode 2.1): the pilot flips the switch, the app finds its channel
    // or button and shows it with its state as it is flipped, and Reverse swaps on and off, so every habit of flipping it
    // ends the right way round; a stick, a slider in motion, noise, and the arm and restart switches with any channel that
    // moves with them are never taken; the binding is kept with the calibration profile.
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

            // The radio as it is now for ms, each report first through each (its time from the hold's start, µs).
            public Bench Hold(int ms, Action<long> each = null)
            {
                long from = Now;
                for (; Now < from + ms * 1000L; Now += 2000)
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
            Assert.IsNotNull(sw, "found");
            foreach (int v in on) Assert.IsTrue(On(sw, v), v + " is on");
            foreach (int v in off) Assert.IsFalse(On(sw, v), v + " is off");
        }

        static void AssertPage(Bench b, string where, bool on, string why = null) =>
            Assert.AreEqual(where + ". ANGLE is " + (on ? "ON" : "OFF") + " now.", b.Choice.Prompt, why);

        // ---- What is found ----

        [Test]
        public void ATwoPositionSwitchIsFoundByItsFlipAndItsStateFollows()
        {
            Bench b = new Bench().Hold(500);
            Assert.AreEqual("Flip the ANGLE switch on, or press its button.", b.Choice.Prompt);
            b.Set(Ch6, High, 200);
            AssertPage(b, "Channel 6", true, "0.2 s after the flip");
            AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { 0, Low, 1400 });
            for (int i = 0; i < 3; i++)
            {
                AssertPage(b.Set(Ch6, Low, 2), "Channel 6", false, "at its next report");
                AssertPage(b.Set(Ch6, High, 1500), "Channel 6", true);
            }

            // A switch whose on is the low end: the window runs to that end, of a short travel too.
            b = new Bench { Axes = { [Ch6] = High } }.Hold(500).Set(Ch6, Low, 500);
            AssertWindow(b.Choice.Result, new[] { 0, Low, 582 }, new[] { 583, Mid, High, 2047 });
            b = new Bench { Axes = { [Ch6] = 1400 } }.Hold(500).Set(Ch6, 400, 500);
            AssertWindow(b.Choice.Result, new[] { 0, 400, 650 }, new[] { 651, 1400, 2047 });
        }

        [Test]
        public void AThreePositionSwitchBindsItsMiddleOrItsEnd()
        {
            foreach (int end in new[] { Low, High })
            {
                Bench middle = new Bench { Axes = { [Ch7] = end } }.Hold(500).Set(Ch7, Mid, 500);
                AssertPage(middle, "Channel 7", true);
                AssertWindow(middle.Choice.Result, new[] { 787, Mid, 1197 }, new[] { 0, Low, 786, 1198, High, 2047 });
            }
            Bench b = new Bench().Hold(500).Set(Ch7, Mid, 60).Set(Ch7, High, 500); // through its middle
            AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { Low, Mid, 1400 });
        }

        [Test]
        public void AButtonIsOnWhileItIsPressed()
        {
            Bench b = new Bench().Hold(500).Press(1UL << 2, 500);
            AssertPage(b, "Button 3", true);
            Assert.AreEqual((ArmControl.Button, 2), (b.Choice.Result.Control, b.Choice.Result.Index));
            AssertWindow(b.Choice.Result, new[] { 1 }, new[] { 0 });
        }

        // One switch mixed onto two channels and a button: one is taken, the axis that moved most.
        [Test]
        public void OneSwitchOnSeveralChannelsBindsOne()
        {
            Bench b = new Bench().Hold(500);
            b.Axes[Ch6] = Mid;
            b.Axes[Ch7] = High;
            b.Press(1, 500);
            AssertPage(b, "Channel 7", true);
        }

        // ---- Each habit of flipping it ends the right way round ----

        // Already on when Bind is pressed: nothing moves, the help says to flip it off and back on before it speaks of the
        // mixer; the page then reads OFF with the switch on, however long it was off, and Reverse puts it right.
        [Test]
        public void ASwitchAlreadyOnFlippedOffAndOnAgainIsPutRightByReverse()
        {
            foreach (int offMs in new[] { 200, 500, 900, 1100, 2000 })
            {
                Bench b = new Bench { Axes = { [Ch6] = High } }.Hold(4900);
                Assert.IsNull(b.Choice.Help, "under 5 s");
                string help = b.Hold(200).Choice.Help;
                Assert.That(help.IndexOf("flip it off and back on", StringComparison.Ordinal), Is.InRange(0, help.IndexOf("MIXES", StringComparison.Ordinal)));
                b.Set(Ch6, Low, offMs).Set(Ch6, High, 500);
                Assert.IsNull(b.Choice.Help, "found");
                AssertPage(b, "Channel 6", false, "on again after " + offMs + " ms");
                b.Choice.Reverse();
                AssertPage(b, "Channel 6", true, "at once, before another report");
                AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { Low, 1400 });
                AssertPage(b.Set(Ch6, Low, 500), "Channel 6", false);
            }
        }

        // The restart switch's gesture, on and back off; and a button tapped, not held, on a button's channel or on
        // channel 6: the first flip was on.
        [Test]
        public void OnAndStraightBackOffIsTheRightWayRound()
        {
            foreach (int onMs in new[] { 110, 300, 900, 1100 })
            {
                Bench b = new Bench().Hold(500).Set(Ch6, High, onMs).Set(Ch6, Low, 2000);
                AssertPage(b, "Channel 6", false, "off again after " + onMs + " ms");
                AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { Low, Mid, 1400 });
                AssertPage(b.Set(Ch6, High, 500), "Channel 6", true);

                b = new Bench().Hold(500).Press(1UL << 2, onMs).Press(0, 2000);
                AssertPage(b, "Button 3", false, "tapped for " + onMs + " ms");
                AssertWindow(b.Choice.Result, new[] { 1 }, new[] { 0 });
            }
        }

        [Test]
        public void AThreePositionSwitchPausedInItsMiddleIsPutRightByReverseAtItsEnd()
        {
            foreach (int pauseMs in new[] { 110, 500, 1100 })
            {
                Bench b = new Bench().Hold(500).Set(Ch7, Mid, pauseMs).Set(Ch7, High, 500);
                AssertPage(b, "Channel 7", false, "the middle is on after " + pauseMs + " ms in it");
                b.Choice.Reverse();
                AssertPage(b, "Channel 7", true);
                AssertWindow(b.Choice.Result, new[] { 1606, High, 2047 }, new[] { Low, Mid, 1605 });
            }
        }

        // Reverse where the page reads OFF makes that place on; where it reads ON, the other place. Twice is back.
        [Test]
        public void ReverseSwapsOnAndOffWhereverTheSwitchIs()
        {
            foreach (bool atOn in new[] { true, false })
            {
                Bench b = new Bench().Hold(500).Set(Ch6, High, 500).Set(Ch6, atOn ? High : Low, 500);
                b.Choice.Reverse();
                AssertPage(b, "Channel 6", !atOn);
                AssertWindow(b.Choice.Result, new[] { 0, Low, 582 }, new[] { 583, High, 2047 });
                b.Choice.Reverse();
                AssertPage(b, "Channel 6", atOn);
                AssertWindow(b.Choice.Result, new[] { 1401, High, 2047 }, new[] { 0, Low, 1400 });
            }

            Bench middle = new Bench().Hold(500).Set(Ch7, High, 500).Set(Ch7, Mid, 500);
            AssertPage(middle, "Channel 7", false, "the end is on");
            middle.Choice.Reverse();
            AssertWindow(middle.Choice.Result, new[] { 787, Mid, 1197 }, new[] { Low, High });

            Bench button = new Bench().Hold(500).Press(1, 500);
            button.Choice.Reverse();
            AssertPage(button, "Button 1", false);
            AssertWindow(button.Choice.Result, new[] { 0 }, new[] { 1 });
        }

        // A TX12's channels 9–32 are one bit each, pressed above the centre: the middle of a three-position switch there
        // reads as its low end.
        [Test]
        public void AThreePositionSwitchOnAButtonChannelHasNoMiddle()
        {
            const string limit = "middle position needs one of channels 5 to 8";
            Bench b = new Bench().Hold(5100); // flipped to its middle: the radio sends no change
            StringAssert.Contains(limit, b.Choice.Help);
            b.Press(1, 500); // then to its high end
            AssertWindow(b.Choice.Result, new[] { 1 }, new[] { 0 });
            Assert.IsNull(AngleChoice.Warning(b.Choice.Result));

            b = new Bench { Buttons = 1 }.Hold(500).Press(0, 500); // from its high end to its middle
            AssertPage(b, "Button 1", true);
            AssertPage(b.Hold(500), "Button 1", true, "on to its low end: on there too");
            StringAssert.Contains(limit, AngleChoice.Warning(b.Choice.Result));
        }

        // ---- What is not ----

        [Test]
        public void AStickIsNeverTaken()
        {
            for (int stick = 0; stick < 4; stick++)
            {
                Bench b = new Bench().Hold(500).Set(stick, 2047, 2000).Set(stick, 0, 2000);
                Assert.IsNull(b.Choice.Result, "channel " + (stick + 1));
                Assert.IsNotNull(b.Hold(700).Choice.Help, "a stick is no switch: 5 s from Bind");
            }
        }

        // Half its range without stopping: nothing. A quick turn left there is shown as a switch is, for the pilot to cancel.
        [Test]
        public void ASliderInMotionIsNotTaken()
        {
            foreach (int seconds in new[] { 1, 4, 20 })
            {
                Bench b = new Bench().Hold(500);
                b.Hold(seconds * 1000, t => b.Axes[Ch6] = Low + (int)(1024 * t / (seconds * 1000000L)));
                Assert.IsNull(b.Choice.Result, "in " + seconds + " s");
                if (seconds == 1) AssertPage(b.Hold(500), "Channel 6", true, "left half-way");
            }
        }

        [Test]
        public void AMoveUnderAQuarterOfTheRangeIsNotTaken()
        {
            Assert.IsNull(new Bench().Hold(500).Set(Ch6, Low + 511, 3000).Choice.Result, "511 of 2047");
            AssertPage(new Bench().Hold(500).Set(Ch6, Low + 512, 500), "Channel 6", true);
        }

        // 1 % of the range either way on every free channel (and the sticks), 10 s: nothing, and the help after 5 s. The
        // same noise on a switch neither hides it nor reaches its window's edge.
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
            flipped.Hold(500, _ => Jitter(flipped));
            for (int i = 0; i < 500; i++) AssertPage(flipped.Hold(2, _ => Jitter(flipped)), "Channel 6", true);
            AssertWindow(flipped.Choice.Result, new[] { High - 20, High + 20 }, new[] { Low - 20, Low + 20, Mid });
        }

        [Test]
        public void AFlickShorterThanTheSettleIsNotTaken()
        {
            Bench b = new Bench().Hold(500).Set(Ch6, High, 90).Set(Ch6, Low, 3000);
            Assert.IsNull(b.Choice.Result);
            Assert.IsNull(b.Choice.Help);
            Assert.IsNull(b.Hold(1900).Choice.Help, "under 5 s from the flick");
            Assert.IsNotNull(b.Hold(200).Choice.Help);
        }

        [Test]
        public void TheArmAndTheRestartSwitchesAreRefusedByName()
        {
            foreach (int to in new[] { High, Mid }) // the arm's threshold is 1023: a third position that is still disarmed
            {
                Bench b = new Bench().Hold(4000).Set(Ch5, to, 3000);
                Assert.IsNull(b.Choice.Result);
                Assert.AreEqual("That is the arm switch (channel 5). Flip it back, and use a switch on another channel for ANGLE.", b.Choice.Prompt);
                Assert.IsNull(b.Choice.Help, "5 s from the arm switch's flip, not from Bind");
                b.Set(Ch5, Low, 4900);
                StringAssert.Contains("the arm switch (channel 5)", b.Choice.Prompt, "flipped back");
                Assert.IsNull(b.Choice.Help);
                Assert.IsNotNull(b.Hold(300).Choice.Help);
                b.Set(Ch8, High, 2000);
                Assert.IsNull(b.Choice.Result);
                StringAssert.Contains("the restart switch (channel 8)", b.Choice.Prompt);
                AssertPage(b.Set(Ch8, Low, 500).Set(Ch6, High, 500), "Channel 6", true);
            }

            CalibrationProfile p = Profile();
            p.Arm = new ArmCalibration { Control = ArmControl.Button, Index = 3, OnHigh = true };
            Bench button = new Bench(p).Hold(500).Press(1UL << 3, 3000);
            Assert.IsNull(button.Choice.Result);
            StringAssert.Contains("the arm switch (button 4)", button.Choice.Prompt);
        }

        // The arm or the restart switch mixed onto a second channel or a button too, in the same report or one radio update
        // either side (20 ms at 50 Hz): arming must never switch ANGLE on, so both channels are refused by that switch's name.
        [Test]
        public void AChannelThatMovesWithTheArmOrTheRestartSwitchIsRefusedByName()
        {
            foreach ((int taken, string name) in new[] { (Ch5, "the arm switch (channel 5)"), (Ch8, "the restart switch (channel 8)") })
                foreach (int second in new[] { Ch6, 8 }) // channel 6, or button 1
                    foreach (int lagMs in new[] { 0, 20, -20 })
                    {
                        string what = name + " with " + (second == 8 ? "button 1" : "channel 6") + ", " + lagMs + " ms";
                        Bench b = new Bench().Hold(500);
                        void Flip(bool first, bool on)
                        {
                            if (first == lagMs >= 0) b.Axes[taken] = on ? High : Low;
                            else if (second == 8) b.Buttons = on ? 1UL : 0;
                            else b.Axes[second] = on ? High : Low;
                        }

                        foreach (bool on in new[] { true, false, true, false })
                        {
                            Flip(true, on);
                            b.Hold(Math.Abs(lagMs));
                            Flip(false, on);
                            b.Hold(1500);
                            Assert.IsNull(b.Choice.Result, what);
                            StringAssert.Contains(name, b.Choice.Prompt, what);
                        }
                        AssertPage(b.Set(Ch7, High, 500), "Channel 7", true, "another switch, after " + what);
                    }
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
                    store.ActiveProfile.Angle = new Bench(store.ActiveProfile).Hold(500).Set(channel, High, 500).Choice.Result;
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

        // Until the pilot's OK the choice has changed nothing: Cancel keeps the binding there was.
        [Test]
        public void NothingIsKeptBeforeOk()
        {
            CalibrationProfile p = Profile();
            SwitchWindow before = p.Angle = Channel6();
            Bench b = new Bench(p).Hold(500).Set(Ch7, High, 500);
            b.Choice.Reverse();
            Assert.AreSame(before, p.Angle);
            Assert.AreEqual((ArmControl.Axis, Ch6, 1401, 2047), (before.Control, before.Index, before.Low, before.High));
        }

        // A damaged entry is no ANGLE switch, and costs the pilot nothing else; the older callers' load does not throw.
        [Test]
        public void ADamagedEntryReadsAsUnbound()
        {
            string dir = Path.Combine(Path.GetTempPath(), "fpv450-angle-" + Guid.NewGuid().ToString("N"));
            try
            {
                CalibrationProfile p = Profile();
                p.Angle = Channel6();
                var store = new CalibrationStore(dir);
                store.Put(p);
                store.Save();
                string good = File.ReadAllText(store.FilePath);
                const string entry = "\"angle\": { \"control\": \"axis\", \"index\": 5, \"low\": 1401, \"high\": 2047 }";
                StringAssert.Contains(entry, good);
                foreach (string damaged in new[]
                {
                    "\"angle\": null", "\"angle\": 5", "\"angle\": { }",
                    entry.Replace("\"low\": 1401, ", ""), entry.Replace("1401", "\"x\""), entry.Replace("1401", "1401.5"),
                    entry.Replace("axis", "slider"), entry.Replace("axis", "7"), entry.Replace("5", "99"), entry.Replace("5", "-1"),
                    entry.Replace("1401", "9999"), // no value is in the window
                    entry.Replace("5", "0"), entry.Replace("5", "4"), entry.Replace("5", "7"), // a stick's, the arm's, the restart's channel
                })
                {
                    File.WriteAllText(store.FilePath, good.Replace(entry, damaged));
                    CalibrationProfile back = CalibrationStore.Load(dir).ActiveProfile;
                    Assert.AreEqual(ArmControl.None, back.Angle.Control, damaged);
                    Assert.AreEqual((0, 1, 2, 3, Ch5, Ch8), (back.Roll.Axis, back.Pitch.Axis, back.Throttle.Axis, back.Yaw.Axis, back.Arm.Index, back.Restart.Index), damaged);
                    CalibrationStore.Load(dir, out string error);
                    Assert.IsNull(error, damaged);
                }
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        // One flip never does both: Restart bound onto ANGLE's channel takes it, and onto another leaves ANGLE as it was.
        [Test]
        public void TheRestartSwitchBoundOntoAnglesChannelUnbindsAngle()
        {
            CalibrationProfile p = Profile();
            p.Angle = Channel6();
            AngleChoice.Release(p);
            Assert.AreEqual("channel 6", p.Angle.Where, "the restart on channel 8");
            p.Restart.Index = Ch6;
            AngleChoice.Release(p);
            Assert.AreEqual(ArmControl.None, p.Angle.Control);
            Assert.AreEqual("channel 6", p.Restart.Where);
        }

        static SwitchWindow Channel6() => new SwitchWindow { Control = ArmControl.Axis, Index = Ch6, Low = 1401, High = 2047 };

        [Test]
        public void ANewCalibrationKeepsTheBindingWhenItsChannelIsFree()
        {
            CalibrationProfile last = Profile();
            last.Angle = Channel6();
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

        // ---- In flight (angle-mode 2.2) ----

        // The samples the flight takes, a report every 2 ms: on from the first when the switch is already on, each flip at its
        // own report, off with the radio lost, and the switch's place again from the first report after it is back.
        [Test]
        public void EverySampleCarriesTheSwitch()
        {
            CalibrationProfile p = Profile();
            p.Angle = Channel6();
            var first = new RecordedRadio("RadioMaster TX12 (test)", InputSource.Radio, Tx12Stream.Axes, 24) { LostAtUs = 1200000 };
            var back = new RecordedRadio("RadioMaster TX12 (test)", InputSource.Radio, Tx12Stream.Axes, 24);
            bool On(long us) => us < 1050000 || us >= 1100000; // on at launch, off at 1.05 s, on again at 1.1 s
            for (long us = 1000000; us <= 1400000; us += 2000)
                (us <= 1200000 ? first : back).Add(us, new[] { 1024, 1024, 0, 1024, Low, On(us) ? High : Low, Low, Low }, 0);
            var clock = new VirtualClock();
            first.Clock = back.Clock = clock;
            RecordedRadio plugged = first;
            var inbox = new StickInbox();
            var reader = new RadioReader(() => plugged) { Inbox = inbox, Map = new CalibratedStickMap(p) };
            p.Angle.Low = 3000; // the map keeps its own copy: a new binding needs a new map
            for (long us = 1000000; us <= 1400000; us += 2000)
            {
                clock.Now = us;
                Assert.IsTrue(reader.Pump(0));
                inbox.Consume(us, out StickSample s);
                bool lost = us == 1200000;
                Assert.AreEqual((us, lost, !lost && On(us)), (s.HostUs, s.Failsafe, s.Angle));
                if (lost) plugged = back;
            }
            Assert.AreEqual(1, reader.Losses);
        }

        // A button is on while it is held; with no binding, and with no calibration, there is no ANGLE.
        [Test]
        public void AButtonIsAngleWhileItIsHeldAndNoBindingIsNever()
        {
            CalibrationProfile p = Profile(), none = Profile();
            p.Angle = new SwitchWindow { Control = ArmControl.Button, Index = 2, Low = 1, High = 1 };
            var r = new RadioReport(8);
            bool Mapped(IStickMap map, ulong buttons)
            {
                for (int i = 0; i < 8; i++) r.Axes[i] = High;
                r.Buttons = buttons;
                map.Map(r, Tx12Stream.Axes, out StickSample s);
                return s.Angle;
            }

            var button = new CalibratedStickMap(p);
            Assert.AreEqual((false, true, true, false), (Mapped(button, 0), Mapped(button, 1UL << 2), Mapped(button, ~0UL), Mapped(button, 1UL << 3)));
            Assert.IsFalse(Mapped(new CalibratedStickMap(none), ~0UL));
            Assert.IsFalse(Mapped(new RawStickMap(), ~0UL));
        }

        [Test]
        public void MappingTheSwitchAllocatesNothing()
        {
            CalibrationProfile p = Profile();
            p.Angle = Channel6();
            var map = new CalibratedStickMap(p);
            var r = new RadioReport(8);
            int on = 0;
            void Reports(int n)
            {
                for (int i = 0; i < n; i++)
                {
                    r.Axes[Ch6] = (i & 1) == 0 ? High : Low;
                    map.Map(r, Tx12Stream.Axes, out StickSample s);
                    if (s.Angle) on++;
                }
            }

            Reports(100); // compiled before the window
            on = 0;
            long before = AllocProbe.Before();
            Reports(10000);
            long bytes = AllocProbe.After(before);
            Assert.AreEqual((0L, 5000), (bytes, on));
        }

        // A settings file saved before the mode names none of its settings, whichever format it is: each is its default, never 0.
        [Test]
        public void AnOldSettingsFileFliesTheModesDefaults()
        {
            for (int format = 1; format <= 4; format++)
            {
                FcSettings s = FcSettingsStore.FromJson("{ \"format\": \"fpv450 fc settings " + format + "\", \"settings\": { \"roll_srate\": 31, \"thr_mid\": 12 } }");
                Assert.AreEqual((31.0, 12.0), (s.roll_srate, s.thr_mid), "the file's own");
                Assert.AreEqual((45.0, 30.0, 50.0, 80.0, 100.0), (s.angle_limit, s.angle_p_gain, s.angle_feedforward, s.angle_feedforward_smoothing_ms, s.angle_earth_ref), "format " + format);
                Assert.AreEqual((0.0, 0.0, 25.0), (s.acc_trim_roll, s.acc_trim_pitch, s.acc_lpf_hz), "format " + format);
                Assert.AreEqual((2500.0, 0.0, 2.0), (s.imu_dcm_kp, s.imu_dcm_ki, s.imu_process_denom), "format " + format);
                Assert.AreEqual((false, 0.0, 800.0), (s.level_race_mode, s.thr_corr_value, s.thr_corr_angle), "format " + format);
            }
        }
    }
}
