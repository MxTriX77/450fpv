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
    // w27-pilot-flight 1.10: a flight may begin flying (FlightSetup.StartFlying), the state of a drone that has held a throttle stick for
    // long: the controller armed with its throttle's path settled, each ESC in its run at the mixer's duty, each rotor at the speed
    // that duty holds, the packs' pairs at their current's drop, the frame's modes at rest under the thrust. The known-wrong is the
    // start every scenario in the air had before it: the rotors at rest, armed at once, on the pilot's ESC (0.75 s from the arm to
    // the idle, EscProtectionTests), which falls first.
    public sealed class FlyingStartTests
    {
        const double G = 9.80665, Rpm = 60 / (2 * Math.PI), RadToDeg = 180 / Math.PI;

        static string F(double x, string format = "0.000") => x.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>The repository's drone at its nominal loadout, 300 m up in still air, begun at its hover (or at rest), with every
        /// law the powered golden flies, each rotor as drawn. quiet: without what a hover itself moves by, each rotor's own wake and
        /// the gyro's noise (model 112's reading), so that what is left is the start's.</summary>
        static FlightSetup Setup(bool quiet, bool flying = true)
        {
            FlightSetup setup = GoldenFlights.PoweredSetup(RepositoryDrone.Spec());
            setup.Wind = default;
            setup.Contacts = null;
            setup.StartFlying = flying;
            setup.StartThrottle = double.NaN;
            if (!quiet) return setup;
            setup.RotorWake = null;
            setup.Gyro = null;
            return setup;
        }

        static StickSample Held(FlightCore core, double throttle) =>
            new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = throttle };

        static double Tilt(in FlightState s) => Math.Acos(Math.Min(1, s.Attitude.Rotate(new Double3(0, 1, 0)).Y)) * RadToDeg;

        /// <summary>A second of a held stick: how far the drone sank and rose from where the second began, its largest tilt from there and body
        /// rate, how far any rotor's speed left the start's, and whether every ESC ran, none lost its rotor and the controller
        /// stayed armed.</summary>
        struct Second
        {
            public double FirstAccel, Sink, Rise, Tilt, Rate, SpeedOff, Volts, LowVolts;
            public bool Ran, Lost, Armed;
        }

        static Second Fly(FlightCore core, double stick, in Corners speed0)
        {
            double y0 = core.State.Position.Y, vy0 = core.State.Velocity.Y;
            Double3 up0 = core.State.Attitude.Rotate(new Double3(0, 1, 0));
            var r = new Second { Ran = true, Armed = core.State.Armed, LowVolts = double.PositiveInfinity };
            for (int k = 0; k < 1000; k++)
            {
                core.Advance(Held(core, stick));
                ref readonly FlightState s = ref core.State;
                if (k == 0)
                {
                    r.FirstAccel = (s.Velocity.Y - vy0) / FlightCore.Dt;
                    r.Volts = core.Trace.PackVolts0;
                }
                r.Sink = Math.Max(r.Sink, y0 - s.Position.Y);
                r.Rise = Math.Max(r.Rise, s.Position.Y - y0);
                r.Tilt = Math.Max(r.Tilt, Math.Acos(Math.Min(1, Double3.Dot(up0, s.Attitude.Rotate(new Double3(0, 1, 0))))) * RadToDeg);
                r.Rate = Math.Max(r.Rate, Math.Sqrt(Double3.Dot(s.BodyRate, s.BodyRate)) * RadToDeg);
                r.LowVolts = Math.Min(r.LowVolts, core.Trace.PackVolts0);
                r.Armed &= s.Armed;
                for (int i = 0; i < 4; i++)
                {
                    r.SpeedOff = Math.Max(r.SpeedOff, Math.Abs(s.RotorSpeed[i] / speed0[i] - 1));
                    r.Ran &= (EscMode)(core.Trace.EscMode >> 8 * i & 0xF) == EscMode.Run;
                }
                for (int e = 0; e < core.Events.Count; e++) r.Lost |= core.Events[e].Kind == EventKind.EscLost;
            }
            return r;
        }

        static string Line(in Second r) => $"first step {F(r.FirstAccel / G, "0.000000")} g, sink {F(r.Sink * 1000, "0.00")} mm, rise {F(r.Rise * 1000, "0.00")} mm, "
            + $"tilt {F(r.Tilt, "0.000")} deg, rate {F(r.Rate, "0.00")} deg/s, rotors within {F(r.SpeedOff * 100, "0.000")} %, bus {F(r.Volts, "0.00")} V (lowest {F(r.LowVolts, "0.00")})";

        // Spec "A flight begun at its hover holds", the stick held as the core found it, on the rotors as drawn (their speeds a
        // percent apart).
        // Quiet, by hand: the trim leaves under 1e-6 N of the 45.5 N weight and 1e-6 N·m, so the first step moves the drone by
        // under a millionth of g. After it an open-loop stick sinks only as the packs sag, as at any take-off: they are taken to
        // their flight at rest, and their fast pairs fill at i/C₁ = 8.45 A / 727 F = 11.6 mV a cell a second, the slow ones at
        // i/C₂ = 0.5 mV, and 34 A from their 20 Ah takes 0.47 mV off the open-circuit curve: 12.6 mV of a cell's 3.99 V, 3.2e-3 of
        // the voltage a second, and the thrust goes with the voltage squared: 6.3e-3 g a second, g·6.3e-3·t³/6 = 10 mm lower after
        // one (less by the rotors' lag), and never higher. Nothing turns it: under 0.01 degrees and, with the props' factory unbalance shaking it once a revolution, under
        // half a degree a second; each rotor stays within 0.5 % of its speed (0.32 % by that sag), every ESC in its run and none
        // lost.
        // As flown, with each rotor's own wake and the gyro's noise, a hover moves by itself: the first second is no rougher
        // (tilt, body rate, the rotors' speeds) than 1.5 times the roughest of the next four.
        // Two known-wrong starts: at rest and armed at once, the pilot's ESC is 0.75 s from its idle and the drone 2.7 m lower
        // (g·t²/2 = 2.76 m); and the same flying start with its I terms empty, as at an arm, tilts half a degree in its first
        // second while the controller finds what the drawn rotors ask.
        [Test]
        public void ADroneBegunAtItsHoverHoldsItsHeightAndAttitude()
        {
            var quiet = new FlightCore(Setup(quiet: true));
            double stick = quiet.StartThrottle;
            Corners speed0 = quiet.State.RotorSpeed;
            Axes3 terms = quiet.StartTerms;
            TestContext.Out.WriteLine($"quiet: hover stick {F(stick, "0.0000")}, I terms {F(terms.Roll, "0.00")} / {F(terms.Pitch, "0.00")} / {F(terms.Yaw, "0.00")}, "
                + $"duties {F(quiet.State.EscCommand.RearRight, "0.0000")} / {F(quiet.State.EscCommand.FrontRight, "0.0000")} / {F(quiet.State.EscCommand.RearLeft, "0.0000")} / "
                + $"{F(quiet.State.EscCommand.FrontLeft, "0.0000")}, {F(speed0.RearRight * Rpm, "0")} / {F(speed0.FrontRight * Rpm, "0")} / {F(speed0.RearLeft * Rpm, "0")} / "
                + $"{F(speed0.FrontLeft * Rpm, "0")} rpm");
            Second q = Fly(quiet, stick, speed0);
            TestContext.Out.WriteLine("quiet, first second: " + Line(q) + $", {F(quiet.Trace.PackAmps0 + quiet.Trace.PackAmps1, "0.0")} A");

            var flown = new FlightCore(Setup(quiet: false));
            Corners flownSpeed0 = flown.State.RotorSpeed;
            Second first = Fly(flown, flown.StartThrottle, flownSpeed0);
            TestContext.Out.WriteLine("as flown, first second: " + Line(first));
            var later = new Second();
            for (int n = 1; n <= 4; n++)
            {
                Second r = Fly(flown, flown.StartThrottle, flownSpeed0);
                later.Tilt = Math.Max(later.Tilt, r.Tilt);
                later.Rate = Math.Max(later.Rate, r.Rate);
                later.SpeedOff = Math.Max(later.SpeedOff, r.SpeedOff);
            }
            TestContext.Out.WriteLine($"as flown, the roughest of the next four: tilt {F(later.Tilt)} deg, rate {F(later.Rate, "0.00")} deg/s, rotors within {F(later.SpeedOff * 100)} %");

            FlightSetup atRest = Setup(quiet: true, flying: false);
            var rest = new FlightCore(atRest);
            for (int k = 0; k < 750; k++) rest.Advance(new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8, Throttle = k >= 16 ? stick : 0 });
            double fell = atRest.StartPosition.Y - rest.State.Position.Y;
            FlightSetup emptyTerms = Setup(quiet: true);
            emptyTerms.StartThrottle = stick;
            emptyTerms.StartTerms = default(Axes3);
            var empty = new FlightCore(emptyTerms);
            Corners emptySpeed0 = empty.State.RotorSpeed;
            Second e = Fly(empty, stick, emptySpeed0);
            TestContext.Out.WriteLine($"known-wrong: at rest, armed at once, {F(fell, "0.00")} m lower at 0.75 s; the I terms empty, first second: " + Line(e));

            Clauses.All(c =>
            {
                c.That(stick, Is.InRange(0.3, 0.5), "the hover's stick (the pilot's 4UMA lifts off at 0.42)");
                c.That(Math.Abs(q.FirstAccel), Is.LessThan(1e-6 * G), "quiet: no fall and no kick in the first step, m/s²");
                c.That(q.Sink, Is.LessThan(0.015), "quiet: the height holds but for the packs' sag, m");
                c.That(q.Rise, Is.LessThan(0.0001), "quiet: and never climbs, m");
                c.That(q.Tilt, Is.LessThan(0.01), "quiet: the attitude holds, degrees");
                c.That(q.Rate, Is.LessThan(0.5), "quiet: nothing turns it but the props' unbalance, deg/s");
                c.That(q.SpeedOff, Is.LessThan(0.005), "quiet: each rotor keeps its speed but for that sag");
                c.That(q.Ran && !q.Lost && q.Armed, Is.True, "quiet: every ESC in its run from the first step, none lost, the controller armed");
                c.That(Math.Abs(first.FirstAccel), Is.LessThan(1e-6 * G), "as flown: the first step, m/s²");
                c.That(first.Tilt, Is.LessThan(1.5 * later.Tilt), "as flown: the first second's tilt against the next four's");
                c.That(first.Rate, Is.LessThan(1.5 * later.Rate), "as flown: its body rate");
                c.That(first.SpeedOff, Is.LessThan(1.5 * later.SpeedOff), "as flown: its rotors' speeds");
                c.That(first.Ran && !first.Lost && first.Armed, Is.True, "as flown: every ESC in its run, none lost, armed");
                c.That(fell, Is.EqualTo(2.76).Within(0.1), "known-wrong: at rest and armed at once it falls until its rotors idle, m");
                c.That(e.Tilt, Is.GreaterThan(0.3), "known-wrong: with the I terms empty the drawn rotors tilt it, degrees");
            });
        }

        // Spec "The trim is found, not typed": at the stick and the I terms the core found, the rotors as drawn (a bench's, the
        // same draws) lift the weight and make no moment about the centre of mass, to the solve's 1e-6 (N, N·m); the controller's
        // own first loops then command the duties the start holds (Mix against HeldDuty, to 1e-6 of the range in the quiet
        // flight). The found stick and terms given back build the same start bit for bit, which is how a replay starts; a typed
        // stick is taken as it is, its terms found for it; given terms are kept, the hover's stick found with them; a start at rest
        // has none.
        [Test]
        public void TheTrimIsFoundAndAGivenOneIsTaken()
        {
            FlightSetup setup = Setup(quiet: true);
            var core = new FlightCore(setup);
            var bench = new Propulsion(setup.Propulsion, core.Draws);
            FlightState s = core.State;
            bench.BeginStep(s);
            double weight = core.Body.Mass * G, lift = 0, roll = 0, pitch = 0;
            for (int i = 0; i < 4; i++)
            {
                Double3 arm = bench.Hub(i) - core.Body.CenterOfMass;
                lift += bench.Thrust(i);
                pitch -= arm.Z * bench.Thrust(i);
                roll += arm.X * bench.Thrust(i);
            }
            Corners held = core.State.EscCommand;
            core.Advance(Held(core, core.StartThrottle));
            double commandOff = 0;
            for (int i = 0; i < 4; i++) commandOff = Math.Max(commandOff, Math.Abs(core.Trace.RotorCommand[i] - held[i]));

            setup.StartThrottle = core.StartThrottle;
            setup.StartTerms = core.StartTerms;
            var again = new FlightCore(setup);
            setup.StartThrottle = 0.6;
            setup.StartTerms = null;
            var more = new FlightCore(setup);
            setup.StartThrottle = double.NaN;
            setup.StartTerms = default(Axes3);
            var empty = new FlightCore(setup);
            TestContext.Out.WriteLine($"hover stick {F(core.StartThrottle, "0.000000")}: lift {F(lift, "0.0000000")} N of {F(weight, "0.0000000")} N, moments {roll:E2} and {pitch:E2} N·m; "
                + $"the first step's commands within {commandOff:E2} of the start's; at stick 0.6: {F(more.State.RotorSpeed.RearRight * Rpm, "0")} rpm against {F(s.RotorSpeed.RearRight * Rpm, "0")}");
            Clauses.All(c =>
            {
                c.That(lift, Is.EqualTo(weight).Within(1e-6), "the thrust at the found stick is the weight, N");
                c.That(Math.Abs(roll), Is.LessThan(1e-6), "no moment about the body's z, N·m");
                c.That(Math.Abs(pitch), Is.LessThan(1e-6), "nor about its x, N·m");
                c.That(commandOff, Is.LessThan(1e-6), "the controller's first loops command what the start holds");
                c.That(again.State.RotorSpeed, Is.EqualTo(s.RotorSpeed), "the found trim, given, is the same start");
                c.That(again.State.EscCommand, Is.EqualTo(s.EscCommand), "and the same commands");
                c.That(again.State.Fc.ITerm, Is.EqualTo(s.Fc.ITerm), "and the same I terms");
                c.That(more.StartThrottle, Is.EqualTo(0.6), "a typed stick is taken");
                c.That(more.State.RotorSpeed.RearRight, Is.GreaterThan(1.1 * s.RotorSpeed.RearRight), "and turns the rotors faster");
                c.That(empty.State.Fc.ITerm, Is.EqualTo(default(Axes3)), "given empty terms are kept");
                c.That(empty.StartThrottle, Is.EqualTo(core.StartThrottle).Within(1e-3), "and the hover's stick is found with them");
                c.That(new FlightCore(Setup(quiet: false, flying: false)).StartThrottle, Is.NaN, "a start at rest has none");
            });
        }

        // Spec "A flight begun flying replays": the powered golden's sticks from a flying start, logged and replayed without Unity,
        // every record bit for bit, the step 0 B after the first; the header carries the entry with the stick the core found, and a
        // start at rest writes none (its header's bytes are as before, which the header pins hold).
        [Test]
        public void AFlightBegunFlyingReplaysBitForBitAndAllocatesNothing()
        {
            const int steps = 8000;
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = Setup(quiet: false);
            setup.Wind = WindSetup.Of(WindLevel.Windy);
            var core = new FlightCore(setup);
            LogHeader header = Header(setup, core, spec);
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            long allocated = 0;
            for (int k = 0; k < steps; k++)
            {
                StickSample stick = GoldenFlights.PoweredStick(k + 2000);
                stick.HostUs = k * FlightCore.StepUs;
                long before = AllocProbe.Before();
                core.Advance(stick);
                if (k >= 1) allocated += AllocProbe.After(before);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
            }
            recorder.Close();
            byte[] bytes = log.ToArray();
            ReplayResult r = FlightReplay.Run(new MemoryStream(bytes), id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash);
            LogHeader read = LogHeader.Read(new MemoryStream(bytes));
            LogHeader rest = LogHeader.Read(new MemoryStream(Header(Setup(false, flying: false), new FlightCore(Setup(false, flying: false)), spec).Encode()));
            Clauses.All(c =>
            {
                c.That(recorder.Fault, Is.Null, "the recorder");
                c.That(allocated, Is.Zero, "0 B a step after the first" + AllocProbe.Report());
                c.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
                c.That(r.Steps, Is.EqualTo(steps), "every step replayed");
                c.That(read.StartFlying, Is.True, "the header's entry");
                c.That(read.StartThrottle, Is.EqualTo(core.StartThrottle), "with the stick the core found, bit for bit");
                c.That(read.Unknown, Is.Empty, "nothing the reader does not know");
                c.That(rest.StartFlying, Is.False, "a start at rest writes no entry");
            });
        }

        // Spec "An ESC armed on a turning rotor": the rotors at the stationary speed of a duty (Propulsion.Steady) under that
        // duty. With the start's word (Propulsion.StartRunning) each ESC is in its run at the first sub-step and its rotor stays
        // where it is: stationary means a sub-step does not move the speed, to 1e-9 of it, and 50 ms move it only as the packs
        // sag (3.2e-3 of the voltage a second by the hover test's hand, 1.6e-4 in 50 ms). Without the word an ESC armed on a
        // turning rotor does its whole start, as the firmwares do (BLHeli_S 16.7 and Bluejay 0.21 enter the start from the arm
        // whatever the rotor does): every FET off for 0.1 s, so the rotor coasts down. A rotor under the run's minimum speed is left
        // to its start either way, and named.
        [Test]
        public void AnEscArmedOnATurningRotorDoesItsWholeStartUnlessTheStartSaysItRuns()
        {
            PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
            const double duty = 0.43;
            (EscMode mode, double from, double first, double to, int unheld) Fly(bool said, double crawl = 0)
            {
                var prop = new Propulsion(spec);
                var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 0.9, PackCharge1 = 0.9 };
                prop.StartPacks(ref s, 15);
                var held = new Corners { RearRight = duty, FrontRight = duty, RearLeft = duty, FrontLeft = duty };
                prop.Steady(ref s, held, FlightController.LoopDt, out _, out _);
                s.EscCommand = held;
                for (int i = 0; crawl > 0 && i < 4; i++) s.RotorSpeed[i] = crawl;
                double from = s.RotorSpeed.RearRight;
                int unheld = said ? prop.StartRunning(s) : -1;
                double first = 0;
                for (int k = 0; k < 200; k++)
                {
                    prop.BeginStep(s);
                    var loads = new RotorLoads();
                    prop.SubStep(ref s, held, true, FlightController.LoopDt, ref loads);
                    if (k == 0) first = s.RotorSpeed.RearRight;
                }
                return ((EscMode)(prop.EscModes & 0xF), from, first, s.RotorSpeed.RearRight, unheld);
            }
            var said = Fly(true);
            var unsaid = Fly(false);
            var slow = Fly(true, 100 / Rpm);
            TestContext.Out.WriteLine($"duty {F(duty, "0.00")} holds {F(said.from * Rpm, "0.000")} rpm; 50 ms on: said to run, {said.mode}, moved by {said.first / said.from - 1:E2} in a sub-step and {said.to / said.from - 1:E2} in all; "
                + $"armed with no word, {unsaid.mode} at {F(unsaid.to * Rpm, "0")} rpm; from 100 rpm, {slow.mode}, unheld bits {slow.unheld}");
            Clauses.All(c =>
            {
                c.That(said.mode, Is.EqualTo(EscMode.Run), "said to run, it runs");
                c.That(said.unheld, Is.Zero, "and every rotor is held");
                c.That(said.first / said.from, Is.EqualTo(1).Within(1e-9), "at the speed its duty holds: a sub-step does not move it");
                c.That(said.to / said.from, Is.EqualTo(1).Within(2e-4), "nor 50 ms, but for the packs' sag");
                c.That(unsaid.mode, Is.EqualTo(EscMode.Pause), "armed on a turning rotor, the ESC begins its start: every FET off for 0.1 s");
                c.That(unsaid.to, Is.LessThan(0.9 * unsaid.from), "and the rotor coasts down");
                c.That(slow.mode, Is.EqualTo(EscMode.Pause), "a rotor under the run's minimum is left to its start");
                c.That(slow.unheld, Is.EqualTo(0xF), "and named");
            });
        }

        // Spec "A start that cannot be is refused": no propulsion; a load the rotors cannot carry at full throttle; a stick outside 0–1.
        [Test]
        public void AFlyingStartThatCannotBeIsRefused()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup free = Setup(quiet: true);
            free.Propulsion = null;
            free.Asymmetry = null;
            FlightSetup heavy = Setup(quiet: true);
            heavy.Mass.SetPartMass(0, 40);
            FlightSetup typed = Setup(quiet: true);
            typed.StartThrottle = 1.2;
            Clauses.All(c =>
            {
                c.That((TestDelegate)(() => new FlightCore(free)), Throws.ArgumentException.With.Message.Contains("needs the propulsion"), "no propulsion");
                c.That((TestDelegate)(() => new FlightCore(heavy)), Throws.ArgumentException.With.Message.Contains("no hover"), "a part of 40 kg");
                c.That((TestDelegate)(() => new FlightCore(typed)), Throws.ArgumentException.With.Message.Contains("0 to 1"), "a stick of 1.2");
            });
        }

        static LogHeader Header(FlightSetup setup, FlightCore core, DroneSpec spec)
        {
            LogHeader h = LogHeader.For(setup, core);
            h.Build = "simtests";
            h.Isa = "test";
            h.WorldId = "floor";
            h.SetDrone(spec, spec.Nominal);
            return h;
        }
    }
}
