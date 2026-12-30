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
    // that duty holds, the packs as taken to their flight (their pairs at rest), the frame's modes at rest under the thrust. The known-wrong is the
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
        // Two known-wrong starts: at rest and armed at once, the pilot's ESC is 0.3 s from its idle (Bluejay 0.19.2's start, w27-pilot-flight
        // 1.10f: 0.296 s from the arm by `w27_grinding.py`; 0.75 s and 2.76 m on Bluejay 0.21) and the drone 0.44 m lower
        // (g·t²/2 over the 0.3 s); and the same flying start with its I terms empty, as at an arm, tilts half a degree in its first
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
            for (int k = 0; k < 300; k++) rest.Advance(new StickSample { HostUs = k * FlightCore.StepUs, Arm = k >= 8, Throttle = k >= 16 ? stick : 0 });
            double fell = atRest.StartPosition.Y - rest.State.Position.Y;
            FlightSetup emptyTerms = Setup(quiet: true);
            emptyTerms.StartThrottle = stick;
            emptyTerms.StartTerms = default(Axes3);
            var empty = new FlightCore(emptyTerms);
            Corners emptySpeed0 = empty.State.RotorSpeed;
            Second e = Fly(empty, stick, emptySpeed0);
            TestContext.Out.WriteLine($"known-wrong: at rest, armed at once, {F(fell, "0.00")} m lower at 0.3 s; the I terms empty, first second: " + Line(e));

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
                c.That(fell, Is.EqualTo(0.44).Within(0.03), "known-wrong: at rest and armed at once it falls until its rotors idle, m");
                c.That(e.Tilt, Is.GreaterThan(0.3), "known-wrong: with the I terms empty the drawn rotors tilt it, degrees");
            });
        }

        /// <summary>The rotors' lift, N, and their moments about the centre of mass, N·m (about the body's z, x and y: roll, pitch and
        /// the reactions' yaw), at a core's start, on a bench's rotors of the same draws.</summary>
        static void Loads(FlightSetup setup, FlightCore core, out Corners thrust, out double lift, out double roll, out double pitch, out double yaw)
        {
            var bench = new Propulsion(setup.Propulsion, core.Draws);
            bench.BeginStep(core.State);
            thrust = default;
            lift = roll = pitch = yaw = 0;
            for (int i = 0; i < 4; i++)
            {
                Double3 arm = bench.Hub(i) - core.Body.CenterOfMass;
                thrust[i] = bench.Thrust(i);
                lift += bench.Thrust(i);
                pitch -= arm.Z * bench.Thrust(i);
                roll += arm.X * bench.Thrust(i);
                yaw += (setup.Propulsion.Motors[i].Clockwise ? -1 : 1) * bench.Torque(i);
            }
        }

        // Spec "The trim is found, not typed": at the stick and the I terms the core found, the rotors as drawn (a bench's, the
        // same draws) lift the weight and make no moment about the centre of mass, the reactions' about the body's y with the
        // thrusts' two, to the solve's 1e-6 (N, N·m); with the I terms empty they leave moments a hundred times that and more, which is
        // what the terms are found for. The controller's first loop zeroes I terms it does not integrate, so none is found for it:
        // under min_check with airmode on and not yet past its start throttle, the terms stay empty and the first loop commands
        // the start's idle. A start moving through still air is stationary too: at 5 and 20 m/s forward each rotor has its share
        // of the others' air from the thrusts they hold, so the first step moves no rotor's speed by more than the hover's own
        // does, the packs' first millisecond of sag (3.2e-6 of the voltage through the rotors' 50 ms: 6e-8; under 1e-7 here).
        // Found without the others' air the rotors move 2e-5 of their speed in that step at 5 m/s and 3.5e-4 at 20, which is
        // the known-wrong. The controller's
        // own first loops then command the duties the start holds (Mix against HeldDuty, to 1e-6 of the range in the quiet
        // flight). The found stick and terms given back build the same start bit for bit, which is how a replay starts; a typed
        // stick is taken as it is, its terms found for it; given terms are kept, the hover's stick found with them; a start at rest
        // has none.
        [Test]
        public void TheTrimIsFoundAndAGivenOneIsTaken()
        {
            FlightSetup setup = Setup(quiet: true);
            var core = new FlightCore(setup);
            FlightState s = core.State;
            double weight = core.Body.Mass * G;
            Loads(setup, core, out _, out double lift, out double roll, out double pitch, out double yaw);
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
            Loads(setup, empty, out _, out _, out double emptyRoll, out double emptyPitch, out double emptyYaw);
            FlightSetup low = Setup(quiet: true);
            low.Settings.airmode = true;
            low.StartThrottle = 0.02;
            var idle = new FlightCore(low);
            Corners idleHeld = idle.State.EscCommand;
            idle.Advance(Held(idle, 0.02));
            double idleOff = 0;
            for (int i = 0; i < 4; i++) idleOff = Math.Max(idleOff, Math.Abs(idle.Trace.RotorCommand[i] - idleHeld[i]));
            double[] forward = { 0, 5, 20 }, stepMoves = new double[3];
            for (int k = 0; k < forward.Length; k++)
            {
                FlightSetup moving = Setup(quiet: true);
                moving.StartVelocity = new Double3(0, 0, forward[k]);
                var flown = new FlightCore(moving);
                Corners speed0 = flown.State.RotorSpeed;
                flown.Advance(Held(flown, flown.StartThrottle));
                for (int i = 0; i < 4; i++) stepMoves[k] = Math.Max(stepMoves[k], Math.Abs(flown.State.RotorSpeed[i] / speed0[i] - 1));
            }
            TestContext.Out.WriteLine($"hover stick {F(core.StartThrottle, "0.000000")}: lift {F(lift, "0.0000000")} N of {F(weight, "0.0000000")} N, moments {roll:E2}, {pitch:E2} and {yaw:E2} N·m "
                + $"(the I terms empty: {emptyRoll:E2}, {emptyPitch:E2} and {emptyYaw:E2}); "
                + $"the first step's commands within {commandOff:E2} of the start's; at stick 0.6: {F(more.State.RotorSpeed.RearRight * Rpm, "0")} rpm against {F(s.RotorSpeed.RearRight * Rpm, "0")}; "
                + $"airmode on, stick 0.02: I terms {idle.StartTerms.Roll:E1} / {idle.StartTerms.Pitch:E1} / {idle.StartTerms.Yaw:E1}, commands within {idleOff:E2}; "
                + $"the first step moves the rotors by {stepMoves[0]:E2} of their speed at the hover, {stepMoves[1]:E2} at 5 m/s forward, {stepMoves[2]:E2} at 20");
            Clauses.All(c =>
            {
                c.That(lift, Is.EqualTo(weight).Within(1e-6), "the thrust at the found stick is the weight, N");
                c.That(Math.Abs(roll), Is.LessThan(1e-6), "no moment about the body's z, N·m");
                c.That(Math.Abs(pitch), Is.LessThan(1e-6), "nor about its x, N·m");
                c.That(Math.Abs(yaw), Is.LessThan(1e-6), "nor about its y: the rotors' reactions cancel, N·m");
                c.That(Math.Min(Math.Abs(emptyRoll), Math.Min(Math.Abs(emptyPitch), Math.Abs(emptyYaw))), Is.GreaterThan(1e-4), "known-wrong: with the I terms empty the drawn rotors leave each moment, N·m");
                c.That(idle.StartTerms, Is.EqualTo(default(Axes3)), "under min_check, airmode not past its start: no I term is found");
                c.That(idleOff, Is.LessThan(1e-6), "and the first loop commands the start's idle");
                for (int k = 0; k < forward.Length; k++)
                    c.That(stepMoves[k], Is.LessThan(1e-7), $"at {forward[k]} m/s forward the first step leaves each rotor at its speed, of it");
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

        // Spec "A flight begun at its hover holds", "the frame's modes SHALL rest under the thrust". By hand each hub is up its arm
        // by its thrust over the arm's stiffness, 11.4 N / 12.7 N/mm = 0.89 mm for an arm clamped at its root (the frame's ten
        // modes give 0.78: within 20 %). At the start's shapes one step
        // under the start's own loads (each rotor's thrust at its hub, their lift on the body) leaves the modes' rates where they
        // were, to 1e-6 of what the same step gives modes begun at no deflection. Flown (quiet, the stick held, 0.2 s) the hubs
        // then move on their arms only as the hover moves them, the props' unbalance once a revolution and the packs' sag (the
        // thrust falls 0.46 % a second and the shapes follow it, 2e-5 of the ring): under a twentieth of the ring the same modes
        // make from no deflection under those loads, which is the known-wrong (modes left empty, 1; settled under half the load,
        // a half).
        [Test]
        public void TheFramesModesBeginAtRestUnderTheThrust()
        {
            FlightSetup setup = Setup(quiet: true);
            var core = new FlightCore(setup);
            AirframeModes modes = core.Modes;
            FlightState s0 = core.State;
            Loads(setup, core, out Corners thrust, out double lift, out _, out _, out _);
            var load = new Double3(0, lift, 0);
            ModeSet q = s0.ModeShape, rate = s0.ModeRate, q0 = default, rate0 = default;
            modes.Advance(ref q, ref rate, out _, thrust, load, default, FlightCore.Dt);
            modes.Advance(ref q0, ref rate0, out _, thrust, load, default, FlightCore.Dt);
            double held = 0, kicked = 0, ring = 0, flown = 0, bent = 0;
            for (int m = 0; m < modes.Count; m++)
            {
                held = Math.Max(held, Math.Abs(rate[m]));
                kicked = Math.Max(kicked, Math.Abs(rate0[m]));
            }
            for (int i = 0; i < 4; i++) bent = Math.Max(bent, Math.Abs(modes.HubDeflection(s0.ModeShape, i)));
            for (int k = 0; k < 200; k++)
            {
                modes.Advance(ref q0, ref rate0, out _, thrust, load, default, FlightCore.Dt);
                core.Advance(Held(core, core.StartThrottle));
                for (int i = 0; i < 4; i++)
                {
                    ring = Math.Max(ring, Math.Abs(modes.HubVelocity(rate0, i)));
                    flown = Math.Max(flown, Math.Abs(modes.HubVelocity(core.State.ModeRate, i)));
                }
            }
            TestContext.Out.WriteLine($"{modes.Count} modes, the hubs {F(bent * 1000, "0.000")} mm up their arms under {F(lift / 4, "0.00")} N each (an arm alone, clamped: {F(lift / 4 / setup.Modes.ArmStiffness * 1000, "0.000")} mm); "
                + $"a step from the start moves the modes' rates by {held:E2}, from no deflection by {kicked:E2}; "
                + $"0.2 s: the hubs at {flown * 1000:E2} mm/s flown, {F(ring * 1000, "0.00")} mm/s ringing from no deflection");
            Clauses.All(c =>
            {
                c.That(modes.Count, Is.GreaterThan(0), "the frame has modes");
                c.That(bent, Is.EqualTo(lift / 4 / setup.Modes.ArmStiffness).Within(20).Percent, "and each hub is up its arm by the thrust over the arm's stiffness, m");
                c.That(held, Is.LessThan(1e-6 * kicked), "the start's shapes are where a step under the start's loads leaves them");
                c.That(flown, Is.LessThan(0.05 * ring), "flown, the hubs do not ring on their arms");
            });
        }

        // Spec "A flight begun at its hover holds", with sag compensation on (vbat_sag_compensation 100, the cells forced to the
        // pack's 6): the controller has found the pack at rest, as at power-up, and its sag filter is settled at the bus under the
        // hover, whose share of the motors' range the duties are found with. So the first loop commands what the start holds and
        // the first step moves nothing. By hand, after it: Betaflight reads the cell in whole cV, so compensation is a staircase.
        // It scales the motors' range by (F + W - v)/F at a cell's v (F 4.20 V full, W 3.00 V the warning): a cV down, 0.25 % of
        // the hover's 3.99 V, raises it by 1/(720 - 399) = 0.31 %, on the 0.36 of the duty's 0.415 over the idle: 0.27 % of
        // duty, 0.43 % of thrust (the 1.6th power, as the hover test's sink reads). Between steps the stick is open loop and
        // sinks as the hover test's does, 0.46 % of thrust a second. So the thrust stays within one step of the weight while the
        // second's 68 mV of sag (1.1 cV a cell) crosses one: the height within g·0.0043·t²/2 = 21 mm either way, where no
        // compensation sinks 7.4 mm and never rises. Here the start is 0.29 cV over its step: 0.27 s of sinking (0.15 mm), then
        // 0.31 % over the weight falling to none, 3.9 mm up at the second's end; each rotor within 0.5 % of its speed.
        [Test]
        public void ADroneBegunAtItsHoverWithSagCompensationHolds()
        {
            FlightSetup setup = Setup(quiet: true);
            setup.Settings.vbat_sag_compensation = 100;
            setup.Settings.force_battery_cell_count = 6;
            var core = new FlightCore(setup);
            double stick = core.StartThrottle, sagVolts = core.State.Fc.SagVolts;
            int cells = core.State.Fc.Cells;
            Corners held = core.State.EscCommand, speed0 = core.State.RotorSpeed;
            Loads(setup, core, out _, out double lift, out _, out _, out _);
            var probe = new FlightCore(setup);
            probe.Advance(Held(probe, stick));
            double commandOff = 0;
            for (int i = 0; i < 4; i++) commandOff = Math.Max(commandOff, Math.Abs(probe.Trace.RotorCommand[i] - held[i]));
            Second r = Fly(core, stick, speed0);
            TestContext.Out.WriteLine($"sag compensation 100: hover stick {F(stick, "0.0000")}, {cells} cells, the sag filter at {F(sagVolts, "0.0000")} V (the bus {F(r.Volts, "0.0000")} V), "
                + $"lift {F(lift, "0.0000000")} N of {F(core.Body.Mass * G, "0.0000000")} N, the first step's commands within {commandOff:E2}; first second: " + Line(r));
            Clauses.All(c =>
            {
                c.That(cells, Is.EqualTo(6), "the pack found");
                c.That(sagVolts, Is.EqualTo(r.Volts).Within(0.005), "the sag filter settled at the bus under the hover, V");
                c.That(lift, Is.EqualTo(core.Body.Mass * G).Within(1e-6), "the thrust at the found stick is the weight, N");
                c.That(commandOff, Is.LessThan(1e-6), "the controller's first loops command what the start holds");
                c.That(Math.Abs(r.FirstAccel), Is.LessThan(1e-6 * G), "no fall and no kick in the first step, m/s²");
                c.That(Math.Max(r.Sink, r.Rise), Is.LessThan(0.021), "the height within one step of the compensation's staircase, m");
                c.That(r.SpeedOff, Is.LessThan(0.005), "each rotor keeps its speed within that step");
                c.That(r.Tilt, Is.LessThan(0.01), "the attitude holds, degrees");
                c.That(r.Ran && !r.Lost && r.Armed, Is.True, "every ESC in its run, none lost, armed");
            });
        }

        // Spec "A loaded hover finds its trim": 80 hovers with 2.3 to 2.9 kg added to the frame's first part, off the centre, at
        // charges from 0.1 to 1 and -10 to 35 degrees C (a fixed sequence, no draw), each finds its stick and its I terms, and
        // the rotors as drawn lift the weight to the solves' own noise: within 1e-7 N, a tenth of the trim's tolerance (5e-9
        // flown). The rotors' solve returns the root when its bracket lands on it; returning the bracket's older lower end
        // instead left up to 4e-8 of a thrust of noise, which under these loads is the trim's tolerance itself (9.9e-7 N left
        // here, and loaded hovers refused with "finds no trim" while the trim had six rounds and no more), the known-wrong.
        // And one start the trim closes on slowly: 2.43 kg added, descending 5.5 m/s and moving across, its I terms -123, 130
        // and 17, where each round takes a twentieth off what is left and the sixth leaves 1.2e-6 N; it finds its trim in a
        // seventh.
        [Test]
        public void ALoadedHoverFindsItsTrim()
        {
            static double Frac(double x) => x - Math.Floor(x);
            FlightSetup Loaded(double extra, double charge, double temp, Double3 velocity)
            {
                FlightSetup s = Setup(quiet: false);
                s.StartVelocity = velocity;
                s.StartPackCharge = charge;
                s.StartPackTemperature = temp;
                s.Mass.SetPartMass(0, s.Mass.Part(0).Mass + extra);
                return s;
            }
            int built = 0;
            double lowest = 1, highest = 0, worst = 0;
            var refused = new System.Collections.Generic.List<string>();
            const int hovers = 80;
            for (int k = 0; k < hovers; k++)
            {
                double extra = 2.3 + 0.6 * Frac(k * 0.6180339887498949), charge = 0.1 + 0.9 * Frac(k * 0.7548776662466927), temp = -10 + 45 * Frac(k * 0.5698402909980532);
                FlightSetup s = Loaded(extra, charge, temp, default);
                try
                {
                    var core = new FlightCore(s);
                    Loads(s, core, out _, out double lift, out _, out _, out _);
                    built++;
                    lowest = Math.Min(lowest, core.StartThrottle);
                    highest = Math.Max(highest, core.StartThrottle);
                    worst = Math.Max(worst, Math.Abs(lift - core.Body.Mass * G));
                }
                catch (ArgumentException x)
                {
                    refused.Add($"+{F(extra, "0.00")} kg, charge {F(charge, "0.00")}, {F(temp, "0")} C: {x.Message}");
                }
            }
            FlightSetup slow = Loaded(2.428126640258416, 0.5236421019414637, 5.726859462785935, new Double3(-1.459048719359119, -5.504669721938981, 6.897858447347705));
            string slowBuilt;
            Axes3 slowTerms = default;
            try
            {
                var core = new FlightCore(slow);
                slowTerms = core.StartTerms;
                Loads(slow, core, out _, out double lift, out double roll, out double pitch, out double yaw);
                slowBuilt = $"stick {F(core.StartThrottle, "0.000000")}, I terms {F(slowTerms.Roll, "0.0")} / {F(slowTerms.Pitch, "0.0")} / {F(slowTerms.Yaw, "0.0")}";
            }
            catch (ArgumentException x)
            {
                slowBuilt = null;
                refused.Add("the slow one: " + x.Message);
            }
            TestContext.Out.WriteLine($"{built} of {hovers} loaded hovers built, sticks {F(lowest, "0.0000")} to {F(highest, "0.0000")}, the lift within {worst:E2} N of the weight; the slow one: {slowBuilt}");
            foreach (string line in refused) TestContext.Out.WriteLine("refused: " + line);
            Clauses.All(c =>
            {
                c.That(refused, Is.Empty, "every loaded hover finds its trim");
                c.That(worst, Is.LessThan(1e-7), "and its rotors lift the weight to the solves' noise, N");
                c.That(highest, Is.LessThan(0.75), "under the stick where the mixer runs out of range");
                c.That(Math.Abs(slowTerms.Roll), Is.GreaterThan(100), "the slow one is far from linear: its roll I term, PID units");
            });
        }

        // Spec "A flight begun flying replays": a flight from a flying start, logged and replayed without Unity, every record bit
        // for bit, the step 0 B after the first; the header carries the entry with the stick and the I terms the core found, and
        // the found trim given back builds the same start bit for bit, which is how the replay starts. The core finds the trim
        // over many evaluations of the rotors' stationary state and the replay builds it in one, so the state must not depend on
        // the evaluations before it: a start with its own motion is where it would (the rotors' share of each other's air and the
        // ground's fade read the thrust each rotor made last, and only a rotor moving through the air has either). The known-wrong
        // keeps the last evaluation's thrusts: the two starts then part by 1e-13 to 1e-5 rad/s and the replay at its first
        // step, on every start here but the hover. The starts: the hover in a Windy field under the powered golden's
        // sticks; then, the found stick held, 5 m/s forward in still air; 8 m/s across and 2 m/s down in the Windy field; turning
        // at 60 degrees a second about all three axes; and 3 m/s forward with the hubs half a metre over the floor. A start at
        // rest writes no entry (its header's bytes are as before, which the header pins hold).
        [Test]
        public void AFlightBegunFlyingReplaysBitForBitAndAllocatesNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            const double turn = 60 / RadToDeg;
            var starts = new (string name, int steps, bool golden, Action<FlightSetup> edit)[]
            {
                ("the hover, Windy, the golden's sticks", 8000, true, s => s.Wind = WindSetup.Of(WindLevel.Windy)),
                ("5 m/s forward, still air", 2000, false, s => s.StartVelocity = new Double3(0, 0, 5)),
                ("8 m/s across and 2 m/s down, Windy", 2000, false, s =>
                {
                    s.Wind = WindSetup.Of(WindLevel.Windy);
                    s.StartVelocity = new Double3(8, -2, 0);
                }),
                ("turning 60 deg/s about each axis", 2000, false, s => s.StartBodyRate = new Double3(turn, turn, turn)),
                ("3 m/s forward, the hubs half a metre over the floor", 2000, false, s =>
                {
                    s.StartPosition = new Double3(0, 0.5, 0);
                    s.StartVelocity = new Double3(0, 0, 3);
                }),
            };
            LogHeader rest = LogHeader.Read(new MemoryStream(Header(Setup(false, flying: false), new FlightCore(Setup(false, flying: false)), spec).Encode()));
            Clauses.All(c =>
            {
                c.That(rest.StartFlying, Is.False, "a start at rest writes no entry");
                foreach (var start in starts)
                {
                    FlightSetup setup = Setup(quiet: false);
                    start.edit(setup);
                    var core = new FlightCore(setup);
                    FlightState s0 = core.State;
                    LogHeader header = Header(setup, core, spec);
                    var log = new MemoryStream();
                    var recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
                    long allocated = 0;
                    for (int k = 0; k < start.steps; k++)
                    {
                        StickSample stick = start.golden ? GoldenFlights.PoweredStick(k + 2000) : Held(core, core.StartThrottle);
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
                    setup.StartThrottle = core.StartThrottle;
                    setup.StartTerms = core.StartTerms;
                    FlightState again = new FlightCore(setup).State;
                    double off = 0;
                    for (int i = 0; i < 4; i++) off = Math.Max(off, Math.Abs(again.RotorSpeed[i] - s0.RotorSpeed[i]));
                    TestContext.Out.WriteLine($"{start.name}: stick {F(core.StartThrottle, "0.000000")}, the found trim given back builds the rotors within {off:E2} rad/s; "
                        + $"replay {r.Outcome}, {r.Steps} steps; {allocated} B");
                    c.That(recorder.Fault, Is.Null, start.name + ": the recorder");
                    c.That(allocated, Is.Zero, start.name + ": 0 B a step after the first" + AllocProbe.Report());
                    c.That(again.RotorSpeed, Is.EqualTo(s0.RotorSpeed), start.name + ": the found trim, given back, builds the same rotors bit for bit");
                    c.That(again.EscCommand, Is.EqualTo(s0.EscCommand), start.name + ": and the same commands");
                    c.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), start.name + ": " + r.Message);
                    c.That(r.Steps, Is.EqualTo(start.steps), start.name + ": every step replayed");
                    c.That(read.StartFlying, Is.True, start.name + ": the header's entry");
                    c.That(read.StartThrottle, Is.EqualTo(core.StartThrottle), start.name + ": with the stick the core found, bit for bit");
                    c.That(read.Unknown, Is.Empty, start.name + ": nothing the reader does not know");
                }
            });
        }

        // Spec "An ESC armed on a turning rotor": the rotors at the stationary speed of a duty (Propulsion.Steady) under that
        // duty. With the start's word (Propulsion.StartRunning) each ESC is in its run at the first sub-step and its rotor stays
        // where it is: stationary means a sub-step does not move the speed, to 1e-9 of it, and 50 ms move it only as the packs
        // sag (3.2e-3 of the voltage a second by the hover test's hand, 1.6e-4 in 50 ms). Without the word an ESC armed on a
        // turning rotor does its whole start, as the firmwares do (BLHeli_S 16.7 and Bluejay 0.21 enter the start from the arm
        // whatever the rotor does): every FET off for 0.1 s, so the rotor coasts down. A rotor under the run's minimum speed is left
        // to its start either way, and named.
        // On the ESC's clock (w27-pilot-flight 1.9e) the start gives each ESC its register at the rotor's speed and the limit read
        // from it, wherever the rotor stands in its sector (Propulsion.RunFrom): a clock begun mid-revolution must neither lose the
        // run nor cut the duty. So the same holds from any angle, at the hover's duty and near the idle, where the limit by speed
        // is under full (0.08 of duty holds 1,570 rpm; the limit there is 0.32 of full, 1,570/4,961).
        [Test]
        public void AnEscArmedOnATurningRotorDoesItsWholeStartUnlessTheStartSaysItRuns()
        {
            PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
            const double hover = 0.43;
            (EscMode mode, double from, double first, double to, int unheld) Fly(bool said, double crawl = 0, double duty = hover, double angle = 0)
            {
                var prop = new Propulsion(spec);
                var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 0.9, PackCharge1 = 0.9 };
                prop.StartPacks(ref s, 15);
                var held = new Corners { RearRight = duty, FrontRight = duty, RearLeft = duty, FrontLeft = duty };
                prop.Steady(ref s, held, FlightController.LoopDt, out _, out _);
                s.EscCommand = held;
                for (int i = 0; crawl > 0 && i < 4; i++) s.RotorSpeed[i] = crawl;
                for (int i = 0; i < 4; i++) s.RotorAngle[i] = angle;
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
            double[] duties = { hover, 0.08 }, angles = { 0, 0.05, 1.0, 2.5 }; // a sector is 0.1496 rad of the rotor
            var anywhere = new (EscMode mode, double from, double first, double to, int unheld)[duties.Length, angles.Length];
            for (int d = 0; d < duties.Length; d++)
                for (int a = 0; a < angles.Length; a++)
                {
                    anywhere[d, a] = Fly(true, duty: duties[d], angle: angles[a]);
                    var r = anywhere[d, a];
                    TestContext.Out.WriteLine($"duty {F(duties[d], "0.00")} at {F(angles[a], "0.00")} rad: {F(r.from * Rpm, "0.0")} rpm, {r.mode}, moved by {r.first / r.from - 1:E2} in a sub-step and "
                        + $"{r.to / r.from - 1:E2} in 50 ms, unheld bits {r.unheld}");
                }
            const double duty = hover;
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
                for (int d = 0; d < duties.Length; d++)
                    for (int a = 0; a < angles.Length; a++)
                    {
                        var r = anywhere[d, a];
                        string at = $"duty {duties[d]} from {angles[a]} rad: ";
                        c.That(r.mode, Is.EqualTo(EscMode.Run), at + "in its run 50 ms on");
                        c.That(r.unheld, Is.Zero, at + "every rotor held");
                        c.That(r.first / r.from, Is.EqualTo(1).Within(1e-9), at + "a sub-step does not move the rotor");
                        c.That(r.to / r.from, Is.EqualTo(1).Within(2e-4), at + "nor 50 ms, but for the packs' sag");
                    }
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
