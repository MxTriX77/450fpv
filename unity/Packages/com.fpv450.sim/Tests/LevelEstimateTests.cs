using System;
using System.Globalization;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The attitude ANGLE levels to (angle-mode 1.1, spec level-estimate): the board's accelerometer and Betaflight's estimate on it
    // and on the gyro. The numbers are the design's, by hand (tools/flightbench/handcalc/angle_mode.py).
    public sealed class LevelEstimateTests
    {
        const double G = AccelSensor.G;

        static string F(double x, string format = "0.00") => x.ToString(format, CultureInfo.InvariantCulture);

        // Requirement "The board reads an accelerometer": gravity at rest, nothing in free fall, a clip in a crash.
        [Test]
        public void TheAccelerometerReadsTheSpecificForce()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup rest = GoldenFlights.PoweredSetup(spec);
            rest.Accel = spec.BuildAccel();
            AngleScenario.Level(rest.Accel, 0);
            rest.Wind = default;
            rest.StartFlying = false;
            rest.StartPosition = new Double3(0, ContactScenarios.Standing(rest.Contacts), 0);
            var core = new FlightCore(rest);
            for (int k = 0; k < 2000; k++) core.Advance(new StickSample());
            Double3 a = core.State.Fc.Accel;
            FlightSetup high = AngleScenario.Setup();
            high.StartFlying = false;
            var falling = new FlightCore(high);
            double most = 0;
            for (int k = 0; k < 500; k++)
            {
                falling.Advance(new StickSample());
                if (k >= 100) most = Math.Max(most, falling.State.Fc.Accel.Length());
            }
            // At 30 G across its axes the 16-bit code clips.
            var s = new FcState();
            var sensor = new AccelSensor(spec.BuildAccel(), 25, default);
            sensor.Sample(ref s, new Double3(30 * G, -30 * G, 0.5 * G));
            TestContext.Out.WriteLine($"at rest {F(a.X, "0.0000")}, {F(a.Y, "0.0000")}, {F(a.Z, "0.0000")} g; falling, from 0.1 s on at most {F(most, "0.000")} g");
            Clauses.All(c =>
            {
                Double3 up = core.State.Attitude.InverseRotate(new Double3(0, 1, 0));
                c.That((a - up).Length(), Is.LessThan(0.001), "at rest it reads 1 g along the true up");
                c.That(most, Is.LessThan(0.05), "in free fall it reads nothing");
                c.That((s.AccelRaw.X, s.AccelRaw.Y, s.AccelRaw.Z), Is.EqualTo((32767 / 2048.0, -16.0, 0.5)), "clipped at its 16 bits");
            });
        }

        // Requirement "The estimate is Betaflight's": the gyro through the 200 Hz PT1; settled at the start; tracking 20 s of rolls,
        // flips and yaws; the fast gain after a disarm.
        [Test]
        public void TheEstimateFollowsTheDrone()
        {
            var estimate = new AttitudeEstimate(FcSettings.Default);
            var s = new FcState { GyroImu = new Axes3 { Roll = 100 } };
            int loops = 0;
            for (; s.GyroImu.Roll > 100 * Math.Exp(-1); loops++) estimate.Filter(ref s);
            double ms = loops * 1000.0 / FlightController.LoopHz;

            FlightSetup setup = AngleScenario.Setup();
            setup.StartAttitude = new Quat(0.05, 0.3, -0.08, 0.9);
            var core = new FlightCore(setup);
            AngleScenario.True(core, out double roll, out double pitch);
            double start = Math.Max(Math.Abs(core.State.Fc.EstimateRoll - roll), Math.Abs(core.State.Fc.EstimatePitch - pitch));
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            for (int k = 0; k < 35000; k++)
            {
                StickSample stick = AngleScenario.Stick(core, 0.45, Math.Sign(Math.Sin(k * 0.0011)), Math.Sign(Math.Sin(k * 0.0017)), Math.Sin(k * 0.0007));
                if (k >= 20000)
                {
                    if (k == 20000) pilot.Target = core.State.Position + core.State.Velocity;
                    stick = pilot.Sticks(core, core.State.Step * FlightCore.StepUs);
                }
                core.Advance(stick);
            }
            AngleScenario.True(core, out roll, out pitch);
            double hover = Math.Max(Math.Abs(core.State.Fc.EstimateRoll - roll), Math.Abs(core.State.Fc.EstimatePitch - pitch));

            // Disarmed at rest, 5° off: 0.25 s at the armed gain, then 0.5 s a hundred times faster.
            s = new FcState { Accel = new Double3(0, 1, 0) };
            estimate.Settle(ref s, Quat.Identity, 0);
            s.Estimate = new Quat(0, 0, Math.Sin(2.5 * Math.PI / 180), Math.Cos(2.5 * Math.PI / 180));
            estimate.Run(ref s, true, 0);
            double off = s.EstimateRoll, quiet = 0;
            for (int k = 10; k <= 1250; k += 10)
            {
                estimate.Run(ref s, false, k);
                if (k == 250) quiet = s.EstimateRoll;
            }
            TestContext.Out.WriteLine($"the 200 Hz low-pass falls to 1/e in {F(ms)} ms; at the start {F(start)} deg off, after 20 s of acro and 15 s of hover "
                + $"{F(hover)} deg; disarmed {F(off, "0.0")} deg off, {F(quiet, "0.0")} after the quiet time, {F(s.EstimateRoll, "0.0")} a second on");
            Clauses.All(c =>
            {
                c.That(ms, Is.EqualTo(0.80).Within(0.25), "a 200 Hz first-order low-pass");
                c.That(start, Is.LessThan(0.11), "settled at the start");
                c.That(hover, Is.LessThan(1.0), "15 s into the hover");
                c.That(Math.Abs(off), Is.EqualTo(5).Within(0.11), "the estimate's start");
                c.That(Math.Abs(quiet), Is.GreaterThan(4), "the quiet time's gain is the armed one");
                c.That(Math.Abs(s.EstimateRoll), Is.LessThan(0.3), "a second after the quiet time");
            });
        }

        // The same requirement with the mode, "It creeps under a held tilt" and "The known-wrong has no creep": the accelerometer lies
        // along the thrust, so the estimate creeps toward level and the true tilt runs past the stick's.
        [Test]
        public void AHeldTiltCreeps()
        {
            (double Early, double Tilt, double Estimate) Hold(bool estimated)
            {
                FlightSetup setup = AngleScenario.Setup();
                setup.Accel.Estimated = estimated;
                var core = new FlightCore(setup);
                double stick = AngleScenario.StickFor(core, 20.6), early = 0, roll = 0;
                for (int k = 1; k <= 3000; k++)
                {
                    core.Advance(AngleScenario.Stick(core, core.StartThrottle, stick));
                    AngleScenario.True(core, out roll, out _);
                    if (k == 1000) early = roll - core.State.Fc.EstimateRoll;
                    if (k == 2000) early = roll - core.State.Fc.EstimateRoll - early;
                }
                return (early, roll, core.State.Fc.EstimateRoll);
            }
            var right = Hold(true);
            var wrong = Hold(false);
            TestContext.Out.WriteLine($"a 20.6 deg stick held 3 s: the true roll {F(right.Tilt, "0.0")} deg, estimated {F(right.Estimate, "0.0")}, running ahead at {F(right.Early, "0.0")} deg/s; "
                + $"levelled to the truth {F(wrong.Tilt, "0.0")} deg");
            Clauses.All(c =>
            {
                c.That(right.Early, Is.EqualTo(4.9).Within(20).Percent, "the creep from 1 s to 2 s");
                c.That(right.Tilt, Is.InRange(27, 35), "the true tilt at 3 s");
                c.That(right.Estimate, Is.EqualTo(20.6).Within(2), "the estimate holds the stick's");
                c.That(wrong.Tilt, Is.EqualTo(20.6).Within(1), "the known-wrong does not creep");
            });
        }

        // Requirement "A level error is drawn for each flight": the pilot's shares over 10 000 seeds, a direction that knows neither the
        // nose nor the load, and the load's own draws as they were.
        [Test]
        public void SevenFlightsInTenAreBalanced()
        {
            AccelSpec accel = RepositoryDrone.Spec().BuildAccel();
            BuildTolerance placement = RepositoryDrone.Spec().BuildPlacement();
            const int seeds = 10000;
            int balanced = 0, light = 0, tangible = 0;
            var sectors = new int[8];
            var apart = new int[4];
            double most = 0;
            bool untouched = true;
            for (ulong seed = 1; seed <= seeds; seed++)
            {
                var random = new FlightRandom(seed);
                Double3 load = placement.DrawFor(random).Bottle, offset = accel.DrawLevelError(random);
                double error = Math.Atan(offset.Length()) * 180 / Math.PI, azimuth = (Math.Atan2(offset.X, offset.Z) * 180 / Math.PI + 360) % 360;
                if (error <= 0.4) balanced++;
                else if (error <= 1.2) light++;
                else tangible++;
                most = Math.Max(most, error);
                sectors[(int)(azimuth / 45) % 8]++;
                apart[Math.Min(3, (int)(Math.Acos((load.X * offset.X + load.Z * offset.Z) / (load.Length() * offset.Length())) * 4 / Math.PI))]++;
                if (seed <= 100) untouched &= load.X == placement.DrawFor(new FlightRandom(seed)).Bottle.X;
            }
            TestContext.Out.WriteLine($"over {seeds} seeds {F(100.0 * balanced / seeds)} % within 0.4 deg, {F(100.0 * light / seeds)} % to 1.2, {F(100.0 * tangible / seeds)} % more, at most {F(most)}; "
                + $"by 45 deg of direction {string.Join(" ", sectors)}; from the load's {string.Join(" ", apart)}");
            Clauses.All(c =>
            {
                c.That(100.0 * balanced / seeds, Is.EqualTo(70).Within(1.5), "balanced");
                c.That(100.0 * light / seeds, Is.EqualTo(25).Within(1.5), "light");
                c.That(100.0 * tangible / seeds, Is.EqualTo(5).Within(0.7), "tangible");
                c.That(most, Is.LessThanOrEqualTo(2.5 + 1e-9), "the bound");
                foreach (int n in sectors) c.That(100.0 * n / seeds, Is.EqualTo(12.5).Within(1.5), "each eighth of the directions");
                foreach (int n in apart) c.That(100.0 * n / seeds, Is.EqualTo(25).Within(2), "each quarter of the angle to the load");
                c.That(untouched, Is.True, "the load's draws are their own");
            });
        }

        // The same requirement, "The pull is the thrust's" and "The right stick holds it".
        [Test]
        public void ALevelErrorPullsUntilTheStickHoldsIt()
        {
            Clauses.All(c =>
            {
                foreach (var (error, mean, at3, at5, at10, stick) in new[] { (0.4, 0.072, 0.4, 1.1, 5.2, 0.048), (1.2, 0.215, 1.1, 3.2, 15.2, 0.115), (2.5, 0.448, 2.2, 6.6, 30.7, 0.201) })
                {
                    var r = AngleScenario.Pull(error, 10);
                    var held = AngleScenario.Pull(error, 5, -stick);
                    TestContext.Out.WriteLine($"a level error of {F(error, "0.0")} deg: {F(r[1].V, "0.000")} m/s2 over the first second (the hand {F(mean, "0.000")}); "
                        + $"{F(r[3].X)} / {F(r[5].X)} / {F(r[10].X)} m to the right after 3 / 5 / 10 s ({F(at3, "0.0")} / {F(at5, "0.0")} / {F(at10, "0.0")}); its roll x{F(r[1].Roll / error)} and x{F(r[3].Roll / error)} at 1 and 3 s; "
                        + $"held by {F(100 * stick, "0.0")} % of right stick it gains {F((held[5].V - held[1].V) / 4, "0.000")} m/s2");
                    c.That(r[1].V, Is.EqualTo(mean).Within(15).Percent, "the first second at " + error);
                    c.That(r[1].Roll / error, Is.EqualTo(1.16).Within(15).Percent, "the lean after 1 s at " + error);
                    c.That(r[3].Roll / error, Is.EqualTo(1.6).Within(15).Percent, "the lean after 3 s at " + error);
                    c.That(r[10].X, Is.EqualTo(at10).Within(20).Percent, "the drift in 10 s at " + error);
                    c.That(Math.Abs(held[5].V - held[1].V) / 4, Is.LessThan(0.02), "held by the stick at " + error);
                }
            });
        }

        // Requirement "An off-centre load leans and kicks the drone, and does not pull it": 5 mm to the right, off the ground.
        [Test]
        public void AnOffCentreLoadLeansAtLiftoffAndLetsGo()
        {
            var angle = AngleScenario.Liftoff(0.005, true, 4000);
            var acro = AngleScenario.Liftoff(0.005, false, 4000);
            double peak = 0, late = 0;
            for (int k = 0; k < angle.Length; k++)
            {
                if (k < 1000) peak = Math.Max(peak, angle[k].Roll);
                else if (k >= 3000) late = Math.Max(late, Math.Abs(angle[k].Roll));
            }
            double drift = angle[3999].V - angle[3000].V;
            TestContext.Out.WriteLine($"5 mm to the right in ANGLE: {F(peak)} deg at most in the first second (the hand 0.71), {F(late)} from 3 s on, {F(angle[3000].V)} m/s left (0.12), "
                + $"gaining {F(drift, "0.000")} m/s2; in acro {F(acro[3000].Roll)} deg at 3 s (2.13), gaining {F(acro[3999].V - acro[3000].V)} m/s2");
            Clauses.All(c =>
            {
                c.That(peak, Is.InRange(0.4, 1.1), "the lean at liftoff");
                c.That(late, Is.LessThan(0.15), "is gone by 3 s");
                c.That(Math.Abs(drift), Is.LessThan(0.03), "and leaves no pull");
                c.That(angle[3000].V, Is.InRange(0.06, 0.20), "but a kick");
                c.That(acro[3000].Roll, Is.InRange(1.0, 3.2), "in acro it stays");
            });
        }
    }
}
