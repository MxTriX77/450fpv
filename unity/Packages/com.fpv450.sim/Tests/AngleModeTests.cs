using System;
using System.Globalization;
using System.IO;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // ANGLE beside acro (angle-mode 1.2 to 1.4, D-196, D-197; spec angle-mode): Betaflight 4.5's level law on the estimate of
    // LevelEstimateTests, one or two tests a requirement (D-198), on the design's hand numbers (tools/flightbench/handcalc/angle_mode.py).
    public sealed class AngleModeTests
    {
        static string F(double x, string format = "0.0") => x.ToString(format, CultureInfo.InvariantCulture);

        static void Print(string s) => TestContext.Out.WriteLine(s);

        // "The stick's angle": the expo shapes the angle, 45° at full stick, level at none. The estimate stands under it by the rate the
        // accelerometer's creep asks of the level loop, imu_dcm_kp·sin(the true tilt) over its 3 a second.
        [Test]
        public void TheStickIsAnAngle()
        {
            Clauses.All(c =>
            {
                foreach (var (stick, angle) in new[] { (0.0, 0.0), (0.25, 3.4), (0.5, 9.6), (0.75, 20.6), (1.0, 45.0), (-1.0, -45.0) })
                {
                    var core = new FlightCore(AngleScenario.Setup());
                    for (int k = 0; k < 1500; k++) core.Advance(AngleScenario.Stick(core, core.StartThrottle, stick));
                    ref readonly FcState s = ref core.State.Fc;
                    AngleScenario.True(core, out double roll, out _);
                    double under = 0.25 * Math.Sin(roll * Math.PI / 180) * 180 / Math.PI / 3;
                    Print($"stick {F(100 * stick, "0")} %: asked {F(s.AngleTarget.Roll, "0.00")} deg, estimated roll {F(s.EstimateRoll)} (by hand {F(angle - under)}), pitch {F(s.EstimatePitch)}; truly {F(roll)}");
                    c.That(s.AngleTarget.Roll, Is.EqualTo(angle).Within(0.1), "the target at " + stick);
                    c.That(s.EstimateRoll, Is.EqualTo(angle - under).Within(1.0), "the estimate 1.5 s after the stick at " + stick);
                    c.That(s.EstimatePitch, Is.EqualTo(0).Within(1.5), "the other axis level at " + stick);
                }
            });
        }

        // "Yaw turns about the vertical", against angle_earth_ref 0. At the 22 m/s a 20° tilt settles at, the air on the turning airframe
        // makes the wobble that is left (levelled to the truth 4.2°; at 10 m/s with no air on the body and no flapping 1.3°).
        [Test]
        public void YawTurnsAboutTheVertical()
        {
            (double Pitch, double Roll, double Rate) Turn(double earth)
            {
                FlightSetup setup = AngleScenario.Setup();
                setup.Settings.angle_earth_ref = earth;
                var core = new FlightCore(setup);
                double pitch = AngleScenario.StickFor(core, 20), offPitch = 0, offRoll = 0, rate = 0;
                double yaw = 0;
                while (core.Controller.SetpointOf(2, yaw) < 100) yaw += 0.001;
                for (int k = 0; k < 33600; k++)
                {
                    core.Advance(AngleScenario.Stick(core, AngleScenario.Hold(core, setup.StartPosition.Y), 0, pitch, k < 30000 ? 0 : yaw));
                    if (k < 30000) continue;
                    offPitch = Math.Max(offPitch, Math.Abs(core.State.Fc.EstimatePitch - 20));
                    offRoll = Math.Max(offRoll, Math.Abs(core.State.Fc.EstimateRoll));
                    rate = core.State.Fc.AngleYaw * Math.Cos(core.State.Fc.AngleTarget.Pitch * Math.PI / 180);
                }
                Print($"earth reference {earth} %: pitch at most {F(offPitch)} deg off 20, roll {F(offRoll)} deg, the yaw setpoint {F(rate)} deg/s");
                return (offPitch, offRoll, rate);
            }
            var on = Turn(100);
            var off = Turn(0);
            Clauses.All(c =>
            {
                c.That(on.Rate, Is.EqualTo(94).Within(1), "the yaw about the body's own axis");
                c.That(Math.Max(on.Pitch, on.Roll), Is.LessThan(6), "the drone keeps its tilt through the turn");
                c.That(Math.Max(off.Pitch, off.Roll), Is.GreaterThan(9), "without the earth reference it wanders");
            });
        }

        // "A setting it does not model is refused", "No accelerometer, no mode".
        [Test]
        public void WhatItDoesNotModelIsRefused()
        {
            foreach (var (name, set) in new (string, Action<FlightSetup>)[]
                     {
                         ("thr_corr_value", s => s.Settings.thr_corr_value = 20), ("level_race_mode", s => s.Settings.level_race_mode = true),
                         ("imu_dcm_ki", s => s.Settings.imu_dcm_ki = 10),
                     })
            {
                FlightSetup setup = AngleScenario.Setup();
                set(setup);
                StringAssert.Contains(name, Assert.Throws<ArgumentException>(() => new FlightCore(setup)).Message);
            }
            ulong Fly(bool angle)
            {
                FlightSetup setup = AngleScenario.Setup();
                setup.Accel = null;
                return Hash(setup, 3000, core => AngleScenario.Stick(core, core.StartThrottle, 0.4, 0.2, 0.1, angle), out _, skipFlags: true);
            }
            Assert.That(Fly(true), Is.EqualTo(Fly(false)), "without an accelerometer the switch does nothing");
        }

        // The digest of a flight's records over the bytes before ANGLE's (LogFormat.Model131StepSize), and its events.
        static ulong Hash(FlightSetup setup, int steps, Func<FlightCore, StickSample> sticks, out FlightCore core, bool skipFlags = false, Action<FlightCore> after = null)
        {
            core = new FlightCore(setup);
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            int flags = Array.Find(LogFormat.StepFields, f => f.Name == "flags").Offset;
            ulong hash = 0xCBF29CE484222325UL;
            for (int k = 0; k < steps; k++)
            {
                StickSample stick = sticks(core);
                core.Advance(stick);
                after?.Invoke(core);
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                if (skipFlags) record[flags] = 0;
                hash = GoldenFlights.Fnv(hash, record, 0, LogFormat.Model131StepSize);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    hash = GoldenFlights.Fnv(hash, e, 0, e.Length);
                }
            }
            return hash;
        }

        // "Acro keeps its bits": a pilot's flight in Severe wind, its motors and its build as drawn, down onto the floor; with the
        // accelerometer, its level 2.5° off, and without, every earlier field and every event the same to the last step.
        [Test]
        public void AcroKeepsItsBits()
        {
            ulong Fly(bool board, out FlightCore core)
            {
                DroneSpec spec = RepositoryDrone.Spec();
                FlightSetup setup = GoldenFlights.PoweredSetup(spec);
                setup.Wind = WindSetup.Of(WindLevel.Severe);
                setup.Placement = spec.BuildPlacement();
                setup.StartPosition = new Double3(0, 60, 0);
                if (board) AngleScenario.Level(setup.Accel = spec.BuildAccel(), 2.5);
                return Hash(setup, 20000, c =>
                {
                    StickSample s = GoldenFlights.PoweredStick((int)c.State.Step);
                    if (c.State.Step > 7000) s.Throttle = 0.3; // down onto the floor
                    return s;
                }, out core);
            }
            ulong with = Fly(true, out FlightCore a), without = Fly(false, out FlightCore b);
            Print($"with the accelerometer 0x{with:X16}, without 0x{without:X16}; it ends {F(a.State.Position.Y, "0.00")} m up, touching {a.Trace.ContactsTouching}, estimated {F(a.State.Fc.EstimateRoll)} / {F(a.State.Fc.EstimatePitch)} deg");
            Assert.That(with, Is.EqualTo(without));
            Assert.That(b.State.Fc.Estimate.W, Is.EqualTo(0), "no estimate without it");
            Assert.That(a.State.Position.Y, Is.LessThan(2), "it came down");
        }

        // "The switch's own ramp" and "The known-wrong steps", at the 4 kHz loop: from 22.7° at the hover's throttle the demand rises
        // through the 50 Hz filter, no motor's command moves by more than 1 % of its range in a loop, and the I term is kept.
        [Test]
        public void TheSwitchIsSmooth()
        {
            (double Ms, double Step, double Demand, bool Kept) Switch(bool wrong)
            {
                var fc = new FlightController(AngleScenario.Player(), new[] { true, false, false, true }, true) { AngleUnfiltered = wrong };
                var s = new FcState();
                var iterm = new Axes3 { Roll = 3, Pitch = -7, Yaw = 2 };
                fc.Flying(ref s, default, 0.5, iterm);
                s.Accel = new Double3(0, 1, 0);
                double half = 22.7 * Math.PI / 360;
                fc.Estimate.Settle(ref s, Quat.Identity, 0);
                s.Estimate = new Quat(Math.Sin(half), 0, 0, Math.Cos(half));
                AttitudeEstimate.Angles(ref s);
                bool armed = true;
                Corners duty = default, last = default;
                MixerLoss loss = default;
                double most = 0, ms = double.NaN;
                bool kept = false;
                for (int loop = 0; loop < 320; loop++)
                {
                    var stick = new StickSample { Arm = true, Throttle = 0.5, Angle = loop >= 160 };
                    if (FlightController.IsFrameLoop(loop)) fc.Frame(ref s, ref armed, stick);
                    Axes3 before = s.ITerm;
                    fc.Loop(ref s, armed, default, default, ref duty, ref loss);
                    if (loop == 160) kept = Math.Abs(s.ITerm.Pitch - before.Pitch) < 0.01 && Math.Abs(before.Pitch - iterm.Pitch) < 0.5;
                    for (int i = 0; i < 4 && loop > 100; i++) most = Math.Max(most, Math.Abs(duty[i] - last[i]));
                    last = duty;
                    if (double.IsNaN(ms) && s.LevelRate.Pitch < 0.9 * -3 * 22.7) ms = (loop + 1 - 160) * 0.25;
                }
                return (ms, 100 * most, s.LevelRate.Pitch, kept);
            }
            var right = Switch(false);
            var wrong = Switch(true);
            Print($"from 22.7 deg: {F(right.Demand)} deg/s asked, 90 % of it after {F(right.Ms, "0.00")} ms; the motors' largest step in a loop {F(right.Step, "0.00")} %; unfiltered {F(wrong.Step, "0.0")} %");
            Clauses.All(c =>
            {
                c.That(right.Demand, Is.EqualTo(-68.1).Within(0.5), "3 deg/s a degree, nose up");
                c.That(right.Ms, Is.InRange(8, 11), "the filter's ramp");
                c.That(right.Step, Is.LessThan(1.0), "no step in the motors");
                c.That(right.Kept, Is.True, "the I term is kept");
                c.That(wrong.Step, Is.GreaterThan(5), "the known-wrong steps");
            });
        }

        // "From inverted".
        [Test]
        public void ItComesRoundFromInverted()
        {
            FlightSetup setup = AngleScenario.Setup();
            setup.StartAttitude = new Quat(0, 0, 1, 0.02);
            var core = new FlightCore(setup);
            double most = 0, level = double.NaN;
            bool saturated = false;
            for (int k = 1; k <= 2500; k++)
            {
                core.Advance(AngleScenario.Stick(core, 0.43));
                most = Math.Max(most, Math.Abs(core.State.Fc.LevelRate.Roll));
                for (int i = 0; i < core.Events.Count; i++) saturated |= core.Events[i].Kind == EventKind.MixerSaturation;
                AngleScenario.True(core, out double roll, out double pitch);
                bool near = Math.Abs(roll) < 10 && Math.Abs(pitch) < 10;
                level = !near ? double.NaN : double.IsNaN(level) ? k * 0.001 : level;
            }
            Print($"from inverted: {F(most, "0")} deg/s asked at most, within 10 deg of level from {F(level, "0.00")} s on, {F(300 - core.State.Position.Y)} m lower at 2.5 s");
            Clauses.All(c =>
            {
                c.That(most, Is.EqualTo(540).Within(5).Percent, "the rate asked");
                c.That(saturated, Is.True, "the mixer saturates");
                c.That(level, Is.LessThan(2.0), "level in under 2 s");
            });
        }

        // "The failsafe's landing levels" and "A DROP failsafe is untouched": the line's break 25 m up in a 20° bank, in acro.
        [Test]
        public void OnlyALandingFailsafeLevels()
        {
            (ulong Hash, double Bank, int Early, int On) Break(FailsafeProcedure procedure, bool board)
            {
                FlightSetup setup = TetherScenarios.Setup(RepositoryDrone.Spec(), WindLevel.Calm, cuts: true);
                setup.Settings.failsafe_procedure = procedure;
                if (board) setup.Accel = RepositoryDrone.Spec().BuildAccel();
                SimPilot pilot = null;
                long lost = -1;
                int early = 0, on = 0;
                double start = double.NaN, bank = double.NaN;
                Double3 foot = setup.StartPosition;
                ulong hash = Hash(setup, 15000, core =>
                {
                    pilot ??= new SimPilot(core.Controller, foot);
                    double t = core.State.Step * FlightCore.Dt;
                    pilot.Target = new Double3(foot.X, foot.Y + DetMath.Min(25, 3 * t), foot.Z);
                    StickSample s = core.State.Step < 20 ? new StickSample { Arm = core.State.Step >= 10 } : pilot.Sticks(core, core.State.Step * FlightCore.StepUs);
                    if (core.State.Step >= 11000) s.Roll = core.State.Step < 11200 ? 0.75 : 0;
                    return s;
                }, out FlightCore end, after: core =>
                {
                    if (core.State.Step == 11400)
                    {
                        lost = core.State.Step;
                        core.Failsafe.Lose(lost, new StickSample { Arm = true, Throttle = 0.45 });
                    }
                    if (lost < 0) return;
                    long since = core.State.Step - lost;
                    bool angle = (core.State.Fc.Flags & FcFlags.Angle) != 0;
                    if (since <= 1500 && angle) early++;
                    if (angle) on++;
                    if (since == 1500) start = core.State.Fc.EstimateRoll;
                    if (since == 2500) bank = core.State.Fc.EstimateRoll;
                });
                Print($"{procedure}, {(board ? "with" : "without")} the accelerometer: ANGLE on for {on} steps, {early} of them before stage 2; the estimated bank {F(start)} deg as it begins, {F(bank)} a second on; 0x{hash:X16}");
                return (hash, bank, early, on);
            }
            var land = Break(FailsafeProcedure.AUTO_LAND, true);
            var drop = Break(FailsafeProcedure.DROP, true);
            var bare = Break(FailsafeProcedure.DROP, false);
            Clauses.All(c =>
            {
                c.That(land.Early, Is.EqualTo(0), "not before stage 2");
                c.That(land.On, Is.EqualTo(1000).Within(8), "on through the landing");
                c.That(Math.Abs(land.Bank), Is.LessThan(2.5), "level as the landing ends");
                c.That(drop.On, Is.EqualTo(0), "DROP never flies ANGLE");
                c.That(drop.Hash, Is.EqualTo(bare.Hash), "and flies the same bits as without the accelerometer");
            });
        }

        // "It replays", "The crash report names the mode" and the step's 0 B: a pilot's flight in the wind, eleven switches at speed under
        // moving sticks, then ANGLE down onto the floor.
        [Test]
        public void AFlightWithSwitchesReplays()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            setup.StartPosition = new Double3(0, 60, 0);
            setup.Placement = spec.BuildPlacement();
            setup.Accel = spec.BuildAccel();
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            header.WorldId = "floor";
            header.SetDrone(spec, spec.Nominal);
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long allocated = 0;
            double off = 0;
            for (int k = 0; k < 24000 && !core.State.Crashed; k++)
            {
                double t = k * FlightCore.Dt;
                StickSample stick = AngleScenario.Stick(core, k < 12500 ? 0.45 : 0.1, 0.5 * Math.Sin(2 * t), 0.4 + 0.3 * Math.Sin(3 * t), 0.4 * Math.Sin(t), k / 1000 % 2 == 1 || k >= 12000);
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 1) allocated += AllocProbe.After(before);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    if (e.Kind == EventKind.AngleOn || e.Kind == EventKind.AngleOff) off = e.A - e.Point.X;
                }
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            ReplayResult r = FlightReplay.Run(new MemoryStream(log.ToArray()), id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash,
                materialsHash: setup.Contacts.MaterialsHash);
            FlightSummary s = FlightSummary.Read(new MemoryStream(log.ToArray()));
            var text = new StringWriter();
            s.Print(text);
            string mode = Array.Find(text.ToString().Split('\n'), l => l.StartsWith("mode at", StringComparison.Ordinal)) ?? "";
            Print(r.Message);
            Print(mode);
            Clauses.All(c =>
            {
                c.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
                c.That(allocated, Is.Zero, "0 B a step after the first" + AllocProbe.Report());
                c.That(s.Count(EventKind.AngleOn), Is.EqualTo(6), "the switches on");
                c.That(s.Count(EventKind.AngleOff), Is.EqualTo(5), "and off");
                c.That(s.Header.Unknown, Is.Empty, "the header is all known");
                c.That(Array.FindAll(s.Header.Draws, d => d.Stream == "imu.level").Length, Is.EqualTo(2), "with the level error's two draws");
                c.That(mode, Does.StartWith("mode at the crash: ANGLE; ANGLE on at 1.001 s, off at 2.001 s"), "the report's mode");
                c.That(mode, Does.Contain("stood " + F(off) + " deg of roll"), "and how far the estimate stood off");
            });
        }

        // "The climb's size" and "Nothing is added": out of a slow and a fast cruise with 2 kg.
        [Test]
        public void TheSwitchClimbsOutOfACruise()
        {
            Clauses.All(c =>
            {
                foreach (var (deg, speed, low, high, liftLow, liftHigh) in new[] { (10.0, 15.6, 0.9, 3.9, 1.02, 1.14), (22.7, 22.6, 5.3, 16.1, 1.15, 1.58) })
                {
                    double off = 0;
                    AngleScenario.Row r = AngleScenario.Climb(deg, speed, (core, _) =>
                    {
                        core.GetPose(out PoseFrame p);
                        double lift = p.RotorThrust.RearRight + p.RotorThrust.FrontRight + p.RotorThrust.RearLeft + p.RotorThrust.FrontLeft;
                        // The step's net force is the rotors' thrust along the body's up at its start, the air's and the weight.
                        Double3 rest = core.Trace.NetForce - core.Trace.AeroForce - FlightCore.Gravity * core.Body.Mass;
                        off = Math.Max(off, Math.Abs(rest.Length() - lift));
                    });
                    Print($"from {F(r.Tilt)} deg at {F(r.Speed)} m/s, throttle {F(r.Throttle, "0.000")}: thrust over weight {F(r.LiftAtHalf, "0.00")} at 0.5 s, "
                        + $"{F(r.Height[1])} / {F(r.Height[2])} / {F(r.Height[3])} m higher after 1 / 2 / 3 s; the net force off the rotors', the air's and the weight by {off:E1} N");
                    c.That(r.Tilt, Is.EqualTo(deg).Within(1.0), "the cruise");
                    c.That(r.Height[3], Is.InRange(low, high), "the height gained in 3 s from " + deg);
                    c.That(r.LiftAtHalf, Is.InRange(liftLow, liftHigh), "the thrust over the weight at 0.5 s from " + deg);
                    c.That(off, Is.LessThan(1e-9), "nothing else pushes");
                }
            });
        }

        // "Less thrust, more tilt": the hand's 5.9, 9.8 and 14.8° for 1 m/s².
        [Test]
        public void LessThrustNeedsMoreTilt()
        {
            Clauses.All(c =>
            {
                foreach (var (share, hand) in new[] { (1.0, 5.9), (0.6, 9.8), (0.4, 14.8) })
                {
                    double tilt = AngleScenario.TiltFor(1.0, share, 1.3 * hand);
                    Print($"thrust {F(share)} of the weight: 1 m/s2 sideways at {F(tilt)} deg (the hand {F(hand)})");
                    c.That(tilt, Is.EqualTo(hand).Within(10).Percent, "at " + share + " of the weight");
                }
            });
        }
    }
}
