using System;
using System.IO;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The lens's water (w21-rain-on-camera 1.1, FEED-13, D-126): the spec's scenarios. The arrivals against the law written again
    /// here with System.Math; the drops held, slid and shed by the forces in the lens's frame; the flight unchanged with the lens
    /// stepping beside it; determinism, bounds, the water's books and 0 B. And w23-storm-and-rain 1.1's (D-144): speed driving
    /// the large drops off while the small ones stay, the storm's arrivals, a sharp yaw, an impact's splash, its lamella past
    /// the glass's edge and the water it carries off, the sheet gathering, and the drops drying, each against its published law
    /// written again here. And 1.5's (D-147): the glass each flight draws, bare or coated at a wear, its angles from the
    /// published series, a fresh coat shedding at speed what bare glass keeps, the laws at the drawn angles, and the draw in
    /// the log's header. And w24-flight-fixes 1.4's (D-148): a gathering sheet runs as a film, a flood down a vertical lens to
    /// the low line it holds, on a lens facing up at its centroid, a 1 mm raindrop's sheet near where it landed, and a patch
    /// past the glass's edge giving its share to the barrel, each against the law written again here. And 1.6's: a coat's
    /// drops going at its tilt tests' sliding angles.
    /// </summary>
    public class LensWaterTests
    {
        const double Deg = Math.PI / 180;
        const int Field = FlightCore.FieldSteps;

        static DroneSpec Drone => RepositoryDrone.Spec();
        static MassModel Airframe => Drone.BuildMass(Drone.Nominal);

        // A lens on the glass a test names, bare glass (w21's) when it names none: only a lens made with no glass draws its own.
        static LensWater Lens(double rate, LensSpec spec = null, ulong seed = 0x450F) =>
            new LensWater(Drone, Airframe, rate, seed, spec ?? new LensSpec());

        // The air at 100 %: nothing evaporates, so a test of the forces or of an impact keeps every drop's water.
        static LensSpec Saturated() => new LensSpec { Humidity = 1 };

        // Water at 15 °C, LensSpec's and RainPreset's: density, viscosity, surface tension.
        const double Rho = 1000, Mu = 1.138e-3, Gamma = 0.0735, Clear = 0.0045;

        // A body turned by angle about one of its axes (0 x, 1 y, 2 z): R·(0, 0, 1) = (0, −sin a, cos a) about x, nose down.
        static Quat Turn(int axis, double angle)
        {
            double s = Math.Sin(angle / 2), c = Math.Cos(angle / 2);
            return axis == 0 ? new Quat(s, 0, 0, c) : axis == 1 ? new Quat(0, s, 0, c) : new Quat(0, 0, s, c);
        }

        static PoseFrame Pose(long step, Quat attitude, Double3 velocity, Double3 airAtCamera)
        {
            var p = new PoseFrame
            {
                Step = step,
                Position = new Double3(0, 10, velocity.Z * step * FlightCore.Dt),
                Attitude = attitude,
                Velocity = velocity,
                AirVelocityAtCamera = airAtCamera,
                Armed = true,
            };
            double hover = Math.Sqrt(4.8 * 9.80665 / 4 / Drone.Props.ThrustCoefficient);
            p.RotorSpeed = new Corners { RearRight = hover, FrontRight = hover, RearLeft = hover, FrontLeft = hover };
            return p;
        }

        // A steady flight's field k: the same attitude and velocity, the air relative to the lens in the camera's axes.
        static void Steady(LensWater lens, long k, Quat attitude, Double3 velocity, Double3 air)
        {
            long s = k * Field;
            lens.Advance(Pose(s, attitude, velocity, air), Pose(s + Field / 2, attitude, velocity, air), Pose(s + Field, attitude, velocity, air));
        }

        // The arrivals by the law (design §3.1), written again: Marshall–Palmer's slope, the intercept carrying the rate, 12 bins at
        // their geometric mids' Atlas fall, onto the dome's 19 facets; no shelter.
        static double Expected(double rate, double curvature, Quat attitude, Double3 air, out double water)
        {
            double[] edges = { 0.1, 0.2, 0.3, 0.5, 0.7, 1.0, 1.3, 1.7, 2.2, 2.8, 3.5, 4.5, 6.0 };
            double l = 4.1 * Math.Pow(rate, -0.21), carried = 0;
            var n = new double[12];
            var v = new double[12];
            var vol = new double[12];
            Func<double, double> cube = d => -Math.Exp(-l * d) * (d * d * d / l + 3 * d * d / (l * l) + 6 * d / (l * l * l) + 6 / (l * l * l * l));
            for (int b = 0; b < 12; b++)
            {
                double d0 = edges[b], d1 = edges[b + 1];
                n[b] = (Math.Exp(-l * d0) - Math.Exp(-l * d1)) / l;
                vol[b] = Math.PI / 6 * (cube(d1) - cube(d0)) / n[b] * 1e-9;
                v[b] = 9.65 - 10.3 * Math.Exp(-0.6 * Math.Sqrt(d0 * d1));
                carried += n[b] * v[b] * vol[b];
            }
            double n0 = rate / 3.6e6 / carried;
            Double3 down = attitude.InverseRotate(new Double3(0, -1, 0));
            double count = 0, clear = 0.0045;
            water = 0;
            int[] rings = { 1, 6, 12 };
            for (int ring = 0; ring < 3; ring++)
                for (int s = 0; s < rings[ring]; s++)
                {
                    double r0 = clear * ring / 3, r1 = clear * (ring + 1) / 3, p0 = 2 * Math.PI * s / rings[ring], p1 = 2 * Math.PI * (s + 1) / rings[ring];
                    double rc = ring > 0 ? Math.Sqrt(0.5 * (r0 * r0 + r1 * r1)) : 0, pc = 0.5 * (p0 + p1);
                    double x = rc * Math.Cos(pc), y = rc * Math.Sin(pc);
                    double nz = double.IsPositiveInfinity(curvature) ? 1 : Math.Sqrt(curvature * curvature - rc * rc) / curvature;
                    double nx = double.IsPositiveInfinity(curvature) ? 0 : x / curvature, ny = double.IsPositiveInfinity(curvature) ? 0 : y / curvature;
                    double area = 0.5 * (r1 * r1 - r0 * r0) * (p1 - p0) / nz;
                    for (int b = 0; b < 12; b++)
                    {
                        double ux = air.X + down.X * v[b], uy = air.Y + down.Y * v[b], uz = air.Z + down.Z * v[b];
                        double onto = -(ux * nx + uy * ny + uz * nz);
                        if (onto <= 0) continue;
                        count += n0 * n[b] * onto * area;
                        water += n0 * n[b] * onto * area * vol[b];
                    }
                }
            return count;
        }

        static void Print(string line) => TestContext.Progress.WriteLine(line);

        [Test]
        public void ForwardFlightWetsTheLensMoreThanAHoverByTheComputedRatio()
        {
            // A flat lens, level: a hover in a 5 m/s headwind against 20 m/s of forward flight. The fall runs along the glass, so
            // the ratio is the normal components' exactly.
            var flat = new LensSpec { CurvatureRadius = double.PositiveInfinity };
            LensWater hover = Lens(5, flat), forward = Lens(5, flat);
            Steady(hover, 0, Quat.Identity, default, new Double3(0, 0, -5));
            Steady(forward, 0, Quat.Identity, new Double3(0, 0, 20), new Double3(0, 0, -20));
            Print($"flat, level: hover {hover.ArrivalRate:F4} /s, forward {forward.ArrivalRate:F4} /s, ratio {forward.ArrivalRate / hover.ArrivalRate:F6}");
            Assert.That(forward.ArrivalRate / hover.ArrivalRate, Is.EqualTo(4).Within(1e-12));
            Assert.That(forward.WaterRate / hover.WaterRate, Is.EqualTo(4).Within(1e-12));
            Assert.That(hover.ArrivalRate, Is.EqualTo(Expected(5, double.PositiveInfinity, Quat.Identity, new Double3(0, 0, -5), out _)).Within(1e-9).Percent);

            // The dome at a cruise's 25° nose-down: the same lens in a 5 m/s headwind hover and at 20 m/s, against the law.
            Quat pitched = Turn(0, 25 * Deg);
            Double3 slow = pitched.InverseRotate(new Double3(0, 0, -5)), fast = pitched.InverseRotate(new Double3(0, 0, -20));
            LensWater h = Lens(5), f = Lens(5);
            Steady(h, 0, pitched, default, slow);
            Steady(f, 0, pitched, new Double3(0, 0, 20), fast);
            double eh = Expected(5, 0.008, pitched, slow, out double wh), ef = Expected(5, 0.008, pitched, fast, out double wf);
            Print($"dome, 25° down: hover {h.ArrivalRate:F4} /s ({h.WaterRate * 1e9:F4} mm³/s), forward {f.ArrivalRate:F4} /s "
                + $"({f.WaterRate * 1e9:F4} mm³/s); the law {eh:F4} and {ef:F4}; sheltered {h.Sheltered:F3}, {f.Sheltered:F3}");
            Assert.That(h.Sheltered, Is.Zero, "nothing shades drops arriving from ahead");
            Assert.That(f.Sheltered, Is.Zero);
            Assert.That(h.ArrivalRate, Is.EqualTo(eh).Within(1e-9).Percent);
            Assert.That(f.ArrivalRate, Is.EqualTo(ef).Within(1e-9).Percent);
            Assert.That(f.WaterRate, Is.EqualTo(wf).Within(1e-9).Percent);
            Assert.That(f.ArrivalRate, Is.GreaterThan(3 * h.ArrivalRate));
        }

        [Test]
        public void FacingIntoTheWindWetsTheLensMoreThanFacingAway()
        {
            LensWater into = Lens(5), away = Lens(5), calm = Lens(5);
            Steady(into, 0, Quat.Identity, default, new Double3(0, 0, -2));
            Steady(away, 0, Quat.Identity, default, new Double3(0, 0, 2));
            Steady(calm, 0, Quat.Identity, default, default);
            double open = Expected(5, 0.008, Quat.Identity, new Double3(0, 0, 2), out _);
            Print($"level hover, 2 m/s: into {into.ArrivalRate:F4} /s, away {away.ArrivalRate:F4} /s (open {open:F4}, sheltered "
                + $"{away.Sheltered:F3}), calm {calm.ArrivalRate:F4} /s");
            Assert.That(into.ArrivalRate, Is.GreaterThan(10 * away.ArrivalRate));
            // From behind, only the dome's upper rim faces the steep large drops, and the payload's front end shades much of it.
            Assert.That(away.ArrivalRate, Is.LessThan(calm.ArrivalRate));
            Assert.That(away.Sheltered, Is.GreaterThan(0.2));
            Assert.That(away.ArrivalRate, Is.EqualTo(open * (1 - away.Sheltered)).Within(1e-9).Percent);
            Assert.That(calm.Sheltered, Is.Zero, "straight up from the lens is open sky");
        }

        [Test]
        public void SunnyKeepsTheLensDry()
        {
            LensWater lens = Lens(0);
            Quat pitched = Turn(0, 25 * Deg);
            for (int k = 0; k < 500; k++) Steady(lens, k, pitched, new Double3(0, 0, 20), pitched.InverseRotate(new Double3(0, 0, -20)));
            Assert.That(lens.ArrivalRate, Is.Zero);
            Assert.That(lens.Arrived, Is.Zero);
            Assert.That(lens.Drops.Length, Is.Zero);
        }

        [Test]
        public void AHeldBankSlidesLargeDropsTowardTheLowSideAndSmallOnesStay()
        {
            // A 30° bank held at a steady drift with the air, so the lens feels gravity at the tilt and no air.
            Quat bank = Turn(2, 30 * Deg);
            Double3 g = bank.InverseRotate(FlightCore.Gravity), drift = bank.Rotate(new Double3(3, 0, 0));
            LensWater large = Lens(0, Saturated()), small = Lens(0, Saturated()), level = Lens(0, Saturated());
            large.Place(0, 0, 20e-9);
            small.Place(0, 0, 1e-9);
            level.Place(0, 0, 20e-9);
            for (int k = 0; k < 2; k++) // 40 ms: the large drop is under way, not yet at the glass's edge
            {
                Steady(large, k, bank, drift, default);
                Steady(small, k, bank, drift, default);
                Steady(level, k, Quat.Identity, default, default);
            }
            LensDrop a = large.Drops[0], b = small.Drops[0], c = level.Drops[0];
            Print($"gravity on the glass ({g.X:F2}, {g.Y:F2}); 20 mm³: ({a.X * 1e3:F2}, {a.Y * 1e3:F2}) mm at ({a.VelocityX * 100:F1}, "
                + $"{a.VelocityY * 100:F1}) cm/s, elongation {a.Elongation:F2}, {large.TrailOf(0).Length} trail points; level ({c.X * 1e3:F2}, "
                + $"{c.Y * 1e3:F2}) mm; 1 mm³ at ({b.X * 1e3:F2}, {b.Y * 1e3:F2})");
            Assert.That(a.Sliding, Is.True);
            Assert.That(Math.Sign(a.X), Is.EqualTo(Math.Sign(g.X)), "toward the low side");
            Assert.That(a.VelocityX / a.VelocityY, Is.EqualTo(g.X / g.Y).Within(1e-6), "along gravity at the tilt");
            Assert.That(c.X, Is.Zero, "level, straight down");
            Assert.That(b.Sliding, Is.False);
            Assert.That(b.X, Is.Zero);
            Assert.That(b.Y, Is.Zero);
        }

        [Test]
        public void FastFlightKeepsSmallDropsAndTheAirDrivesLargeOnesAcross()
        {
            Quat pitched = Turn(0, 25 * Deg);
            Double3 v = new Double3(0, 0, 20), air = pitched.InverseRotate(new Double3(0, 0, -20));
            LensWater small = Lens(0, Saturated()), large = Lens(0, Saturated()), still = Lens(0, Saturated());
            small.Place(0, 0, 0.1e-9);
            large.Place(0, 0, 10e-9);
            still.Place(0, 0, 10e-9);
            Steady(small, 0, pitched, v, air);
            Steady(large, 0, pitched, v, air);
            Steady(still, 0, pitched, v, default);
            LensDrop s = small.Drops[0], l = large.Drops[0], t = still.Drops[0];
            Print($"20 m/s, 25° down (air {air.X:F1}, {air.Y:F2}, {air.Z:F2}): 0.1 mm³ sliding {s.Sliding}; 10 mm³ at "
                + $"({l.VelocityX * 100:F1}, {l.VelocityY * 100:F1}) cm/s; 10 mm³ with no air sliding {t.Sliding}");
            Assert.That(s.Sliding, Is.False);
            Assert.That(l.Sliding, Is.True);
            Assert.That(l.VelocityY, Is.LessThan(0), "down the glass, with the edge-on air and gravity");
            Assert.That(t.Sliding, Is.False, "gravity alone holds it: the air drives it");

            // Flown on, the large drop crosses the glass and is shed; the small one stays.
            LensWater both = Lens(0, Saturated());
            both.Place(0.003, 0.0025, 0.1e-9);
            both.Place(0, -0.0005, 10e-9);
            for (int k = 0; k < 50; k++) Steady(both, k, pitched, v, air);
            Print($"after 1 s: {both.Drops.Length} drop, shed {both.Shed}, trail water {both.TrailWater * 1e9:F3} mm³");
            Assert.That(both.Shed, Is.EqualTo(1));
            Assert.That(both.Drops.Length, Is.EqualTo(1));
            Assert.That(both.Drops[0].Volume, Is.EqualTo(0.1e-9));
        }

        [Test]
        public void TheFlightIsTheSameWithTheLensOnAndTheLensIsDeterministic()
        {
            FlightSetup setup = GoldenFlights.PoweredSetup(Drone);
            setup.Seed = 0x450F;
            setup.Wind = WindSetup.Of(WindLevel.Windy);
            setup.Rain = RainLevel.SevereThunderstorm;
            setup.CameraPosition = Drone.CameraPosition;
            FlightSetup bare = GoldenFlights.PoweredSetup(Drone);
            bare.Seed = 0x450F;
            bare.Wind = WindSetup.Of(WindLevel.Windy);
            bare.Rain = RainLevel.SevereThunderstorm;
            bare.CameraPosition = Drone.CameraPosition;
            var withLens = new FlightCore(setup);
            var without = new FlightCore(bare);
            var poses = new PoseBuffer();
            withLens.GetPose(out PoseFrame first);
            withLens.GetSignals(out FeedSignals signals);
            poses.Begin(0, first, signals);
            double rate = signals.RainRateMmPerHour;
            LensWater a = new LensWater(Drone, Airframe, rate, setup.Seed), b = new LensWater(Drone, Airframe, rate, setup.Seed);
            var history = new PoseFrame[1001]; // every half field's pose
            history[0] = first;
            for (int k = 0; k < 10000; k++)
            {
                StickSample stick = GoldenFlights.PoweredStick(k);
                withLens.Advance(stick);
                without.Advance(stick);
                withLens.GetPose(out PoseFrame pose);
                withLens.GetSignals(out signals);
                poses.Publish(pose, signals);
                if ((k + 1) % (Field / 2) == 0) history[(k + 1) / (Field / 2)] = pose;
                Assert.That(pose.AirVelocityAtCamera.X == signals.AirVelocityAtCamera.X && pose.AirVelocityAtCamera.Z == signals.AirVelocityAtCamera.Z);
                if (k % 17 == 0) a.Advance(poses); // a render's frames, out of step with the fields
            }
            a.Advance(poses);
            // The same fields from the whole history, field by field.
            for (long f = 0; f + 1 <= 10000 / Field; f++)
                b.Advance(history[2 * f], history[2 * f + 1], history[2 * f + 2]);
            FlightState s = withLens.State, t = without.State;
            Assert.That(s.Position.X == t.Position.X && s.Position.Y == t.Position.Y && s.Position.Z == t.Position.Z
                && s.Velocity.X == t.Velocity.X && s.Attitude.W == t.Attitude.W, "the flight never reads the lens");
            Print($"Severe rain {rate:F1} mm/h, Windy, the powered golden's 10 s: {a.Arrived} arrived, {a.Merged} merged, {a.Shed} shed, "
                + $"{a.Drops.Length} on the glass ({a.Water * 1e9:F3} mm³); field {a.Field}");
            Assert.That(a.Field, Is.EqualTo(b.Field));
            Assert.That(a.Arrived, Is.GreaterThan(0));
            Assert.That(a.Drops.Length, Is.EqualTo(b.Drops.Length));
            for (int i = 0; i < a.Drops.Length; i++)
            {
                LensDrop p = a.Drops[i], q = b.Drops[i];
                Assert.That(p.Id == q.Id && p.X == q.X && p.Y == q.Y && p.Volume == q.Volume && p.Elongation == q.Elongation
                    && p.TrailCount == q.TrailCount, $"drop {i}");
            }
        }

        [Test]
        public void TheCountStaysBoundedTheWaterBalancesAndAFieldAllocatesNothing()
        {
            // Severe rain's top, 50 mm/h, in a headwind hover (no air sweeps the glass) and then a fast cruise in it.
            LensWater lens = Lens(50);
            Quat pitched = Turn(0, 25 * Deg);
            int most = 0, longest = 0;
            for (int k = 0; k < 6000; k++)
            {
                if (k < 3000) Steady(lens, k, Quat.Identity, default, new Double3(0, 0, -6));
                else Steady(lens, k, pitched, new Double3(0, 0, 20), pitched.InverseRotate(new Double3(0, 0, -26)));
                most = Math.Max(most, lens.Drops.Length);
                for (int i = 0; i < lens.Drops.Length; i++) longest = Math.Max(longest, lens.Drops[i].TrailCount);
                if (k == 2999) Print($"after 60 s of hover: {lens.Drops.Length} drops, {lens.Water * 1e9:F2} mm³ on the glass");
            }
            double books = lens.Water + lens.SplashedWater + lens.ShedWater + lens.TrailWater + lens.EvaporatedWater;
            Print($"then 60 s of cruise: {lens.Arrived} arrived, {lens.Merged} merged, {lens.Shed} shed, {lens.Dried} dried; most drops {most}, "
                + $"longest trail {longest}; water {lens.ArrivedWater * 1e9:F2} mm³ = {lens.Water * 1e9:F2} on + {lens.SplashedWater * 1e9:F2} splashed + "
                + $"{lens.ShedWater * 1e9:F2} past the edge + {lens.TrailWater * 1e9:F2} trails + {lens.EvaporatedWater * 1e9:F2} evaporated");
            Assert.That(most, Is.LessThanOrEqualTo(LensWater.Capacity));
            Assert.That(longest, Is.LessThanOrEqualTo(LensWater.TrailPoints));
            Assert.That(books, Is.EqualTo(lens.ArrivedWater).Within(1e-9).Percent);
            Assert.That(lens.Shed, Is.GreaterThan(0));

            Fields(lens, 6000, 10, pitched);
            long before = AllocProbe.Before();
            Fields(lens, 6010, 100, pitched);
            long bytes = AllocProbe.After(before);
            Print($"{bytes} B over 100 fields");
            Assert.That(bytes, Is.Zero, AllocProbe.Report());

            // A worn coat (w24 1.6: its body forces against the share's hold) after 20 s of the same hover: 0 B too.
            LensWater coat = Lens(50, LensSpec.Coating(0.61));
            for (int k = 0; k < 1000; k++) Steady(coat, k, Quat.Identity, default, new Double3(0, 0, -6));
            Fields(coat, 1000, 10, pitched);
            Assert.That(coat.Spec.BodyHoldShare, Is.EqualTo(0.21));
            Assert.That(coat.Drops.Length, Is.GreaterThan(0), "drops for the coat's hold to weigh");
            before = AllocProbe.Before();
            Fields(coat, 1010, 100, pitched);
            bytes = AllocProbe.After(before);
            Print($"a worn coat: {bytes} B over 100 fields with {coat.Drops.Length} drops");
            Assert.That(bytes, Is.Zero, AllocProbe.Report());
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Fields(lens, 6110, 500, pitched);
            Print($"{clock.Elapsed.TotalMilliseconds / 500:F3} ms a field with {lens.Drops.Length} drops");
        }

        // Riboux and Gordillo's splash parameter (w23 design 1.1 §3.2), written again with System.Math.
        static double Beta(double diameter, double speed)
        {
            double air = Drone.Aero != null ? Drone.Aero.AirDensity : 1.225, r = diameter / 2;
            double re = Rho * speed * r / Mu, we = Rho * speed * speed * r / Gamma, lo = 1e-12, hi = 1e3, t = 1;
            for (int k = 0; k < 200; k++)
            {
                t = Math.Sqrt(lo * hi);
                if (1.21 * Math.Pow(t, 1.5) - Math.Sqrt(3) / 2 / (re * Math.Sqrt(t)) - 1 / we > 0) hi = t;
                else lo = t;
            }
            double vt = Math.Sqrt(3) / 2 * speed / Math.Sqrt(t), ht = Math.Sqrt(12) / Math.PI * r * Math.Pow(t, 1.5);
            double lift = 6 / Math.Pow(Math.Tan(60 * Deg), 2) * Math.Log(1 + ht / (19.2 * 68e-9));
            return Math.Sqrt((lift * 1.5e-5 * air * vt + 0.3 * air * vt * vt * ht) / (2 * Gamma));
        }

        // Burzynski et al.'s ejected share of the drop's volume.
        static double Ejected(double beta) => beta > 0.19 ? Math.Min(1, 3.5 * beta * beta - 0.7 * beta + 0.02) : 0;

        // Laan et al.'s spread radius on the normal speed.
        static double Spread(double diameter, double speed)
        {
            double we = Rho * diameter * speed * speed / Gamma, re = Rho * speed * diameter / Mu, root = Math.Sqrt(we * Math.Pow(re, -0.4));
            return 0.5 * diameter * Math.Pow(re, 0.2) * root / (1.24 + root);
        }

        // The share of a disc of radius reach, its centre off the glass's axis, that lies over the clear glass (two circles), and
        // how far along the way from the axis to its centre the shared part's centroid lies.
        static double Shared(double off, double reach, out double along)
        {
            along = 1;
            if (reach <= Clear - off) return 1;
            along = 0;
            if (reach >= Clear + off) return Clear * Clear / (reach * reach);
            double chord = (off * off + Clear * Clear - reach * reach) / (2 * off);
            double ag = Math.Acos(chord / Clear), al = Math.Acos((off - chord) / reach);
            double glass = Clear * Clear * (ag - Math.Sin(ag) * Math.Cos(ag)), lamella = reach * reach * (al - Math.Sin(al) * Math.Cos(al));
            along = lamella / (glass + lamella);
            return (glass + lamella) / (Math.PI * reach * reach);
        }

        // A cap's volume over its patch radius cubed, at a contact angle.
        static double Cap(double angle)
        {
            double t = Math.Tan(angle / 2);
            return Math.PI / 6 * t * (3 + t * t);
        }

        [Test]
        public void SpeedDrivesTheLargeDropOffAndTheSmallOnesStay()
        {
            // A hover's standing water, with no rain and the air at 100 % (the forces alone): 5 mm³ low on the glass, 0.3 and
            // 0.05 mm³ apart from it. One lens stays in a level hover in a 3 m/s headwind, the other flies at 25 m/s pitched 30°.
            LensWater hover = Lens(0, Saturated()), fast = Lens(0, Saturated());
            foreach (LensWater lens in new[] { hover, fast })
            {
                lens.Place(0, -0.0015, 5e-9);
                lens.Place(-0.0022, 0.0022, 0.3e-9);
                lens.Place(0.0030, 0.0020, 0.05e-9);
            }
            Quat pitched = Turn(0, 30 * Deg);
            Double3 v = new Double3(0, 0, 25), air = pitched.InverseRotate(new Double3(0, 0, -25));
            for (int k = 0; k < 25; k++)
            {
                Steady(hover, k, Quat.Identity, default, new Double3(0, 0, -3));
                Steady(fast, k, pitched, v, air);
            }
            Print($"after 0.5 s: the hover holds {hover.Drops.Length} drops, {hover.Water * 1e9:F3} mm³; at 25 m/s pitched 30° (air {air.Y:F1} along, "
                + $"{-air.Z:F1} onto) {fast.Drops.Length} drops, {fast.Water * 1e9:F3} mm³, {fast.Shed} shed, {fast.TrailWater * 1e9:F3} mm³ in its trail");
            Assert.That(hover.Drops.Length, Is.EqualTo(3), "a hover moves none of them");
            Assert.That(hover.Shed, Is.Zero);
            Assert.That(hover.Water, Is.EqualTo(5.35e-9).Within(1e-9).Percent);
            Assert.That(fast.Shed, Is.EqualTo(1), "the 5 mm³ drop is driven down and off");
            Assert.That(fast.Drops.Length, Is.EqualTo(2));
            Assert.That(fast.Water, Is.EqualTo(0.35e-9).Within(1e-9).Percent, "the small drops keep their water");
            for (int i = 0; i < fast.Drops.Length; i++) Assert.That(fast.Drops[i].Sliding, Is.False);
            Assert.That(fast.Water, Is.LessThan(0.1 * hover.Water));
        }

        [Test]
        public void TheStormWetsTheLensMoreOftenByItsRateAndItsWind()
        {
            // The same cruise, 14 m/s pitched 20°, in Rain's middle rate, in the Severe class's, and with 3 m/s more wind onto the nose.
            Quat pitched = Turn(0, 20 * Deg);
            Double3 v = new Double3(0, 0, 14), air = pitched.InverseRotate(new Double3(0, 0, -14)), stronger = pitched.InverseRotate(new Double3(0, 0, -17));
            LensWater rain = Lens(6.25), severe = Lens(30), storm = Lens(30);
            Steady(rain, 0, pitched, v, air);
            Steady(severe, 0, pitched, v, air);
            Steady(storm, 0, pitched, v, stronger);
            Print($"14 m/s pitched 20°: Rain 6.25 mm/h {rain.ArrivalRate:F3} drops/s ({rain.WaterRate * 1e9:F3} mm³/s); 30 mm/h {severe.ArrivalRate:F3} "
                + $"({severe.WaterRate * 1e9:F3}); 30 mm/h with 3 m/s more onto the nose {storm.ArrivalRate:F3} ({storm.WaterRate * 1e9:F3})");
            Assert.That(severe.ArrivalRate, Is.GreaterThan(1.3 * rain.ArrivalRate));
            Assert.That(severe.WaterRate, Is.GreaterThan(3 * rain.WaterRate));
            Assert.That(storm.ArrivalRate, Is.GreaterThan(1.15 * severe.ArrivalRate));
            Assert.That(storm.WaterRate, Is.GreaterThan(1.15 * severe.WaterRate));
        }

        // One field of a yaw gaining `gained` rad/s about the body's up, level and at rest in still air.
        static void Yaw(LensWater lens, long k, double gained)
        {
            long s = k * Field;
            PoseFrame a = Pose(s, Quat.Identity, default, default), m = Pose(s + Field / 2, Quat.Identity, default, default);
            PoseFrame b = Pose(s + Field, Quat.Identity, default, default);
            m.BodyRate = new Double3(0, 0.5 * gained, 0);
            b.BodyRate = new Double3(0, gained, 0);
            lens.Advance(a, m, b);
        }

        [Test]
        public void ASharpYawSlidesALargeDropAcrossAndASmallOneStays()
        {
            // A yaw gaining 3 rad/s in a field: 150 rad/s², so the lens, 0.115 m ahead, accelerates at 17 m/s² to its +x.
            LensWater large = Lens(0, Saturated()), small = Lens(0, Saturated());
            large.Place(0, 0, 10e-9);
            small.Place(0, 0, 1e-9);
            Yaw(large, 0, 3);
            Yaw(small, 0, 3);
            double accel = 3 * Drone.CameraPosition.Z / (Field * FlightCore.Dt);
            LensDrop l = large.Drops[0], s = small.Drops[0];
            Print($"the lens accelerates at {accel:F1} m/s²; 10 mm³: {l.BodyForce * 1e6:F1} µN against {l.Hold * 1e6:F1}, at ({l.VelocityX * 100:F1}, "
                + $"{l.VelocityY * 100:F1}) cm/s; 1 mm³: {s.BodyForce * 1e6:F1} µN against {s.Hold * 1e6:F1}");
            Assert.That(accel, Is.GreaterThan(15));
            Assert.That(l.Sliding, Is.True);
            Assert.That(l.VelocityX, Is.LessThan(0), "away from the lens's acceleration");
            Assert.That(Math.Abs(l.VelocityX), Is.GreaterThan(Math.Abs(l.VelocityY)), "more across than down");
            Assert.That(l.BodyForce, Is.EqualTo(10e-9 * Rho * Math.Sqrt(accel * accel + 9.80665 * 9.80665)).Within(1e-6).Percent);
            Assert.That(s.Sliding, Is.False);
            Assert.That(s.BodyForce, Is.LessThan(0.5 * s.Hold));
        }

        [Test]
        public void ASlowImpactStaysWholeAndAFastOneSplashesAndPassesTheEdge()
        {
            // 1 mm at 3 m/s on the axis: under the splash's threshold, its lamella inside the glass.
            double small = Math.PI / 6 * 1e-9;
            LensWater slow = Lens(0, Saturated());
            slow.Strike(0, 0, 1e-3, 3);
            Print($"1 mm at 3 m/s: β {Beta(1e-3, 3):F3}, spread {Spread(1e-3, 3) * 1e3:F2} mm, {slow.Water * 1e9:F4} of {small * 1e9:F4} mm³ kept");
            Assert.That(Beta(1e-3, 3), Is.LessThan(0.14));
            Assert.That(slow.SplashedWater, Is.Zero);
            Assert.That(slow.ShedWater, Is.Zero);
            Assert.That(slow.Water, Is.EqualTo(small).Within(1e-9).Percent);
            Assert.That(slow.Drops.Length, Is.EqualTo(1));
            Assert.That(slow.Drops[0].Radius, Is.EqualTo(Spread(1e-3, 3)).Within(1e-4).Percent);

            // 2.5 mm at 20 m/s on the axis: it splashes, and its lamella is over twice the glass's radius.
            double large = Math.PI / 6 * Math.Pow(2.5e-3, 3), beta = Beta(2.5e-3, 20), reach = Spread(2.5e-3, 20);
            double deposit = large * (1 - Ejected(beta)), kept = deposit * Shared(0, reach, out _);
            LensWater fast = Lens(0, Saturated());
            fast.Strike(0, 0, 2.5e-3, 20);
            Print($"2.5 mm at 20 m/s: β {beta:F3}, {Ejected(beta) * 100:F1} % ejected, spread {reach * 1e3:F2} mm, {fast.Water * 1e9:F3} of "
                + $"{large * 1e9:F3} mm³ kept, {fast.ShedWater * 1e9:F3} past the edge");
            Assert.That(beta, Is.GreaterThan(0.19));
            Assert.That(reach, Is.GreaterThan(2 * Clear));
            Assert.That(fast.SplashedWater, Is.EqualTo(large - deposit).Within(1e-4).Percent);
            Assert.That(fast.Water, Is.EqualTo(kept).Within(1e-4).Percent);
            Assert.That(fast.ShedWater, Is.EqualTo(deposit - kept).Within(1e-4).Percent);
            Assert.That(fast.Drops[0].Radius, Is.EqualTo(Clear).Within(1e-9).Percent, "a sheet over the whole glass");
            Assert.That(fast.Water + fast.SplashedWater + fast.ShedWater, Is.EqualTo(fast.ArrivedWater).Within(1e-9).Percent);

            // 1 mm at 15 m/s, 3 mm off the axis: part of its lamella lies past the edge, and what stays sits nearer the axis.
            double share = Shared(0.003, Spread(1e-3, 15), out double along), offAxis = small * (1 - Ejected(Beta(1e-3, 15))) * share;
            LensWater edge = Lens(0, Saturated());
            edge.Strike(0.003, 0, 1e-3, 15);
            Print($"1 mm at 15 m/s, 3 mm off the axis: the glass's share {share:F3}, {edge.Water * 1e9:F4} mm³ kept at {edge.Drops[0].X * 1e3:F2} mm");
            Assert.That(share, Is.InRange(0.5, 0.95));
            Assert.That(edge.Water, Is.EqualTo(offAxis).Within(1e-4).Percent);
            Assert.That(edge.Drops[0].X, Is.EqualTo(0.003 * along).Within(1e-9));
            Assert.That(edge.Drops[0].Y, Is.Zero);

            // A glass that water recedes from at 110° (a repellent's): the drop rebounds whole.
            LensWater repellent = Lens(0, new LensSpec { AdvancingAngle = 120 * Deg, RecedingAngle = 110 * Deg, Humidity = 1 });
            repellent.Strike(0, 0, 1e-3, 5);
            Assert.That(repellent.Drops.Length, Is.Zero);
            Assert.That(repellent.Arrived, Is.EqualTo(1));
            Assert.That(repellent.SplashedWater, Is.EqualTo(repellent.ArrivedWater));
        }

        [Test]
        public void ALaterImpactCarriesTheStandingWaterOverTheEdge()
        {
            // 1 mm³ at rest on the axis, then 2.5 mm at 15 m/s onto it: the lamella takes the momentum's share of the standing
            // water, and the glass keeps only its share of what the lamella carries.
            const double standing = 1e-9;
            LensWater lens = Lens(0, Saturated());
            lens.Place(0, 0, standing);
            lens.Strike(0, 0, 2.5e-3, 15);
            double deposit = Math.PI / 6 * Math.Pow(2.5e-3, 3) * (1 - Ejected(Beta(2.5e-3, 15)));
            double carried = deposit / (deposit + standing), glass = Shared(0, Spread(2.5e-3, 15), out _);
            double expected = (deposit + carried * standing) * glass + (1 - carried) * standing;
            Print($"2.5 mm at 15 m/s onto 1 mm³: the lamella carries {carried * 100:F1} % of it, the glass keeps {glass * 100:F1} % of the lamella; "
                + $"{lens.Water * 1e9:F3} mm³ left (the law {expected * 1e9:F3}), of {(deposit + standing) * 1e9:F3}");
            Assert.That(lens.Drops.Length, Is.EqualTo(2));
            Assert.That(lens.Water, Is.EqualTo(expected).Within(1e-4).Percent);
            Assert.That(lens.Water, Is.LessThan(standing + deposit * glass), "the standing water went with the lamella");
            Steady(lens, 0, Quat.Identity, default, default);
            Assert.That(lens.Drops.Length, Is.EqualTo(1), "the sheet takes what was left");
            Assert.That(lens.Water, Is.EqualTo(expected).Within(1e-4).Percent);
            Assert.That(lens.Water + lens.SplashedWater + lens.ShedWater, Is.EqualTo(lens.ArrivedWater).Within(1e-9).Percent);
        }

        [Test]
        public void ASheetGathersIntoItsDropAtTheRecedingLinesSpeed()
        {
            LensWater lens = Lens(0, Saturated());
            lens.Strike(0, 0, 2.5e-3, 15);
            LensDrop sheet = lens.Drops[0];
            double water = sheet.Volume, rest = Math.Pow(water / Cap(20 * Deg), 1.0 / 3);
            // Cox–Voinov's receding speed at most, θ_R³/(9·ln(b/a))·γ/μ, over a field.
            double most = Math.Pow(20 * Deg, 3) / (9 * 15) * Gamma / Mu * Field * FlightCore.Dt;
            Assert.That(sheet.Radius, Is.EqualTo(Clear).Within(1e-9).Percent);
            Assert.That(sheet.Height, Is.LessThan(0.2 * Clear * Math.Tan(10 * Deg)), "far flatter than its cap");
            double radius = sheet.Radius;
            int fields = 0;
            for (int k = 0; k < 30; k++)
            {
                Steady(lens, k, Quat.Identity, default, default);
                double now = lens.Drops[0].Radius;
                Assert.That(radius - now, Is.InRange(0.0, most * (1 + 1e-9)), $"field {k}");
                if (now < radius) fields++;
                radius = now;
            }
            LensDrop drop = lens.Drops[0];
            Print($"a sheet of {water * 1e9:F3} mm³ over the whole glass ({sheet.Height * 1e6:F1} µm at its apex) gathers at up to {most * 1e3:F3} mm a "
                + $"field into a drop of {drop.Radius * 1e3:F3} mm in {fields} fields");
            Assert.That(fields, Is.InRange(5, 12));
            Assert.That(drop.Radius, Is.EqualTo(rest).Within(1e-6).Percent);
            Assert.That(drop.Height, Is.EqualTo(rest * Math.Tan(10 * Deg)).Within(1e-6).Percent);
            Assert.That(drop.Volume, Is.EqualTo(water));
        }

        // ---- w24-flight-fixes 1.4 (D-148): a gathering sheet runs as a film ----

        // One field of a held sheet on the vertical line through the axis of a vertical bare lens, in air at 100 %, by the law
        // written again with System.Math (lens-drops.md §10): the line recedes at Cox–Voinov's speed, never past the cap at the
        // receding angle; the water runs down as a film of the sheet's mean thickness at the field's start (assumed: the slow
        // end; a paraboloid's water runs twice as fast), ρ·f·h²/(3μ) + τ·h/(2μ) with f gravity and τ the shear of a stream
        // edge-on down the glass (Pa; none by default), both along the dome there, no further than the radius fell; what then
        // lies past the glass's edge goes to the barrel (two circles), the drop the part over the glass. y, radius in m, water
        // in m³; returns the water given to the barrel.
        static double SheetField(ref double y, ref double radius, ref double water, double tau = 0)
        {
            double before = radius, rest = Math.Pow(water / Cap(20 * Deg), 1.0 / 3);
            if (!(before > rest)) return 0;
            double q = 3 * water / (Math.PI * before * before * before), s = Math.Sqrt(q * q + 1);
            double x = (Math.Pow(s + q, 1.0 / 3) - Math.Pow(s - q, 1.0 / 3)) / Math.Tan(10 * Deg);
            double recede = Math.Pow(20 * Deg, 3) / (9 * 15) * Gamma / Mu, dt = Field * FlightCore.Dt;
            radius = Math.Max(rest, before - recede * (1 - x * x * x) * dt);
            double h = water / (Math.PI * before * before), along = 1 - y * y / (0.008 * 0.008);
            y -= Math.Min((Rho * 9.80665 * h * h / (3 * Mu) + tau * h / (2 * Mu)) * along * dt, before - radius);
            double off = Math.Abs(y);
            if (off + radius <= Clear + 1e-9) return 0;
            double share = Shared(off, radius, out double toward), shed = water * (1 - share);
            water -= shed;
            y *= toward;
            radius *= Math.Sqrt(share);
            return shed;
        }

        [Test]
        public void AFloodingSheetRunsDownAVerticalLensAndRestsOnItsLowLine()
        {
            // 2.5 mm at 15 m/s on the axis of a vertical lens (a level camera), still air at 100 %: the lamella floods the glass
            // and leaves 1.88 mm³ over all of it, 30 µm thick. Hand (lens_water.py, film()): the line recedes at 20 mm/s while
            // the film runs at 2.5 mm/s, so the sheet dewets from below too, until the gathering water runs faster than the
            // line (from the sixth field); its low line then holds 1.3 mm over the rim, and the drop rests 1.3 mm under the
            // axis. w23's law gathered it on the axis.
            LensWater lens = Lens(0, Saturated());
            lens.Strike(0, 0, 2.5e-3, 15);
            LensDrop sheet = lens.Drops[0];
            double y = sheet.Y, radius = sheet.Radius, water = sheet.Volume, rest = Math.Pow(water / Cap(20 * Deg), 1.0 / 3);
            double low = sheet.Y - sheet.Radius;
            int holding = 0;
            for (int k = 0; k < 30; k++)
            {
                double was = lens.Drops[0].Radius;
                Steady(lens, k, Quat.Identity, default, default);
                SheetField(ref y, ref radius, ref water);
                LensDrop d = lens.Drops[0];
                double now = d.Y - d.Radius;
                Assert.That(d.X, Is.Zero, $"field {k}: straight down");
                Assert.That(d.Sliding, Is.False, $"field {k}: held");
                Assert.That(now, Is.GreaterThanOrEqualTo(low - 1e-12), $"field {k}: the low line never runs down");
                if (d.Radius < was && Math.Abs(now - low) < 1e-12) holding++;
                low = now;
            }
            LensDrop drop = lens.Drops[0];
            Print($"a flooding sheet of {sheet.Volume * 1e9:F3} mm³ down a vertical lens: it rests at {drop.Y * 1e3:F3} mm (the law {y * 1e3:F3}), its low "
                + $"line at {(drop.Y - drop.Radius) * 1e3:F3} mm, held for {holding} fields as it gathered; its patch {drop.Radius * 1e3:F3} mm");
            Assert.That(holding, Is.GreaterThanOrEqualTo(2), "the low line holds once the film outruns it (hand: the last 2 fields)");
            Assert.That(drop.Radius, Is.EqualTo(rest).Within(1e-6).Percent, "at its cap");
            Assert.That(drop.Volume, Is.EqualTo(sheet.Volume), "nothing passed the edge");
            Assert.That(drop.Y, Is.EqualTo(y).Within(1e-6).Percent, "the law, written again");
            Assert.That(drop.Y, Is.InRange(-1.6e-3, -1.0e-3), "low on the glass, not on the axis (hand -1.30 mm)");
            Assert.That(drop.Y - drop.Radius, Is.InRange(-3.5e-3, -2.9e-3), "its low line (hand -3.19 mm)");
            Assert.That(lens.Water + lens.SplashedWater + lens.ShedWater, Is.EqualTo(lens.ArrivedWater).Within(1e-9).Percent);
        }

        [Test]
        public void AFloodingSheetOnALensFacingUpGathersAtItsCentroid()
        {
            // The same flood on a lens facing straight up: at the sheet's centroid gravity is across the glass, so nothing runs.
            Quat up = Turn(0, -90 * Deg);
            LensWater lens = Lens(0, Saturated());
            lens.Strike(0, 0, 2.5e-3, 15);
            double water = lens.Drops[0].Volume;
            for (int k = 0; k < 30; k++) Steady(lens, k, up, default, default);
            LensDrop drop = lens.Drops[0];
            Print($"facing up: the flood's drop rests at ({drop.X * 1e9:F3}, {drop.Y * 1e9:F3}) nm, its patch {drop.Radius * 1e3:F3} mm");
            Assert.That(Math.Abs(drop.X) + Math.Abs(drop.Y), Is.LessThan(1e-9), "at the centroid");
            Assert.That(drop.Radius, Is.EqualTo(Math.Pow(water / Cap(20 * Deg), 1.0 / 3)).Within(1e-6).Percent);
            Assert.That(drop.Volume, Is.EqualTo(water));
        }

        [Test]
        public void AStreamDownTheGlassRunsAFloodingSheetFurther()
        {
            // 2.5 mm at 8 m/s onto the axis of a vertical lens leaves 3.00 mm³ over the whole glass; in still air its drop rests
            // 1.68 mm under the axis. A stream edge-on down the glass adds the film's Couette run τ·h/(2μ), τ = μ_air·u/δ over
            // Blasius's sublayer δ = √(ν·R_barrel/u)/0.332: at 0.25 Pa (5.6 m/s along the glass) and 0.5 Pa (8.9 m/s). Hand
            // (lens_water.py, film()): the drop rests 2.03 and 2.22 mm under the axis, its low line 4.23 and 4.43 mm down. (At
            // 1 Pa, 14.1 m/s, the law would rest it on the rim, 2.30 mm down, but the forming drop's drag and weight pass its
            // hold in the fifth field and it slides.) Written again field by field; the same law with half the shear or none
            // leaves it elsewhere, so the shear's term is what the drop's place checks.
            LensSpec spec = Saturated();
            double muAir = spec.AirViscosity * Drone.Aero.AirDensity;
            foreach ((double pascals, double hand) in new[] { (0.25, -2.026e-3), (0.5, -2.224e-3) })
            {
                double u = Math.Pow(pascals * Math.Sqrt(spec.AirViscosity * spec.BarrelRadius) / (0.332 * muAir), 2.0 / 3);
                double tau = muAir * u / (Math.Sqrt(spec.AirViscosity * spec.BarrelRadius / u) / 0.332);
                LensWater lens = Lens(0, Saturated());
                lens.Strike(0, 0, 2.5e-3, 8);
                LensDrop sheet = lens.Drops[0];
                double y = sheet.Y, radius = sheet.Radius, water = sheet.Volume;
                double yHalf = y, radiusHalf = radius, waterHalf = water, yStill = y, radiusStill = radius, waterStill = water;
                for (int k = 0; k < 30; k++)
                {
                    Steady(lens, k, Quat.Identity, default, new Double3(0, -u, 0));
                    Assert.That(lens.Drops.Length, Is.EqualTo(1));
                    Assert.That(lens.Drops[0].Sliding, Is.False, $"{pascals} Pa, field {k}: held");
                    SheetField(ref y, ref radius, ref water, tau);
                    SheetField(ref yHalf, ref radiusHalf, ref waterHalf, tau / 2);
                    SheetField(ref yStill, ref radiusStill, ref waterStill);
                }
                LensDrop drop = lens.Drops[0];
                Print($"{sheet.Volume * 1e9:F3} mm³ flooding a vertical lens under {tau:F3} Pa ({u:F2} m/s down the glass): it rests at {drop.Y * 1e3:F4} mm "
                    + $"(the law {y * 1e3:F4}; half the shear {yHalf * 1e3:F4}, none {yStill * 1e3:F4}), its low line at {(drop.Y - drop.Radius) * 1e3:F4} mm");
                Assert.That(tau, Is.EqualTo(pascals).Within(1e-9).Percent, "the stream's shear");
                Assert.That(drop.X, Is.Zero);
                Assert.That(drop.Y, Is.EqualTo(y).Within(1e-6).Percent, "the law with the stream's shear, written again");
                Assert.That(drop.Y, Is.EqualTo(hand).Within(0.01e-3), $"{pascals} Pa (hand {hand * 1e3:F3} mm)");
                Assert.That(yHalf - drop.Y, Is.GreaterThan(0.05e-3), "half the shear runs it less far");
                Assert.That(yStill - drop.Y, Is.GreaterThan(0.3e-3), "still air runs it less far");
                Assert.That(drop.Y - drop.Radius, Is.GreaterThanOrEqualTo(-Clear - 1e-9), "its low line on the glass");
                Assert.That(drop.Volume, Is.EqualTo(water).Within(1e-6).Percent);
                Assert.That(drop.Radius, Is.EqualTo(radius).Within(1e-6).Percent);
                Assert.That(lens.Water + lens.SplashedWater + lens.ShedWater, Is.EqualTo(lens.ArrivedWater).Within(1e-9).Percent, "the books balance");
            }
        }

        [Test]
        public void AOneMillimetreRaindropsSheetGathersNearWhereItLanded()
        {
            // 1 mm onto the axis of a vertical lens at a hover's 3 m/s and a cruise's 10 m/s: under the splash's threshold at 3
            // and under Burzynski et al.'s fit at 10, so the whole drop stays, as a sheet of 1.57 and 2.55 mm. Its film runs at
            // 13 and 1.9 mm/s at first against the line's 20 mm/s. Hand (lens_water.py, film()): the drop rests 0.26 and 0.41 mm
            // under where it landed, at its cap of 1.23 mm.
            foreach ((double speed, double most) in new[] { (3.0, 0.3e-3), (10.0, 0.5e-3) })
            {
                LensWater lens = Lens(0, Saturated());
                lens.Strike(0, 0, 1e-3, speed);
                LensDrop sheet = lens.Drops[0];
                double y = sheet.Y, radius = sheet.Radius, water = sheet.Volume;
                for (int k = 0; k < 20; k++)
                {
                    Steady(lens, k, Quat.Identity, default, default);
                    SheetField(ref y, ref radius, ref water);
                }
                LensDrop drop = lens.Drops[0];
                double rest = Math.Pow(drop.Volume / Cap(20 * Deg), 1.0 / 3);
                Print($"1 mm at {speed:F0} m/s: a sheet of {sheet.Radius * 1e3:F3} mm gathers to {drop.Radius * 1e3:F3} mm, {-drop.Y * 1e3:F3} mm under "
                    + $"where it landed (the law {-y * 1e3:F3})");
                Assert.That(drop.Volume, Is.EqualTo(Math.PI / 6 * 1e-9).Within(1e-9).Percent, "the whole drop stays");
                Assert.That(drop.X, Is.Zero);
                Assert.That(drop.Y, Is.EqualTo(y).Within(1e-6).Percent, "the law, written again");
                Assert.That(drop.Y, Is.InRange(-most, -0.1e-3), $"{speed} m/s: it ran down, no further than this");
                Assert.That(-drop.Y, Is.LessThan(sheet.Radius - rest), "no further than its line fell");
                Assert.That(drop.Radius, Is.EqualTo(rest).Within(1e-6).Percent);
            }
        }

        [Test]
        public void AGatheringSheetPastTheGlasssEdgeGivesItsShareToTheBarrel()
        {
            // 1 mm at 15 m/s, 3.5 mm under the axis of a vertical lens: the lamella's share over the glass stays as a sheet at its
            // centroid, 2.64 mm down, and the round patch of its area reaches 0.47 mm past the glass's edge. Gathering, it still
            // reaches 0.08 mm past after the first field: that part goes to the barrel, as an impact's lamella's does (hand:
            // 0.7 % of the water), and the drop is the part over the glass. Written again field by field; the books balance; a
            // field allocates nothing.
            LensWater warm = Lens(0, Saturated()), lens = Lens(0, Saturated());
            warm.Strike(0, -0.0035, 1e-3, 15);
            for (int k = 0; k < 10; k++) Steady(warm, k, Quat.Identity, default, default);
            lens.Strike(0, -0.0035, 1e-3, 15);
            LensDrop sheet = lens.Drops[0];
            double y = sheet.Y, radius = sheet.Radius, water = sheet.Volume, struck = lens.ShedWater, shed = 0;
            Assert.That(sheet.X, Is.Zero);
            Assert.That(radius - y, Is.GreaterThan(Clear + 0.3e-3), "the patch reaches past the edge");
            long before = AllocProbe.Before();
            for (int k = 0; k < 10; k++) Steady(lens, k, Quat.Identity, default, default);
            long bytes = AllocProbe.After(before);
            for (int k = 0; k < 10; k++) shed += SheetField(ref y, ref radius, ref water);
            LensDrop drop = lens.Drops[0];
            Print($"a sheet past the edge: {(lens.ShedWater - struck) * 1e9:F5} mm³ to the barrel as it gathered (the law {shed * 1e9:F5}) of "
                + $"{sheet.Volume * 1e9:F4}; it rests at {drop.Y * 1e3:F3} mm (the law {y * 1e3:F3}), its low line at {(drop.Y - drop.Radius) * 1e3:F3} mm; "
                + $"{bytes} B over 10 fields");
            Assert.That(bytes, Is.Zero, AllocProbe.Report());
            Assert.That(shed, Is.GreaterThan(0));
            Assert.That(lens.ShedWater - struck, Is.EqualTo(shed).Within(1e-6).Percent, "the barrel's share, as the law gives it");
            Assert.That(drop.Volume, Is.EqualTo(water).Within(1e-6).Percent);
            Assert.That(drop.Radius, Is.EqualTo(radius).Within(1e-6).Percent);
            Assert.That(drop.Y, Is.EqualTo(y).Within(1e-6).Percent);
            Assert.That(drop.Y, Is.LessThan(sheet.Y), "it ran down");
            Assert.That(lens.Water + lens.SplashedWater + lens.ShedWater, Is.EqualTo(lens.ArrivedWater).Within(1e-9).Percent, "the books balance");
        }

        // A drop of patch radius `radius` set at (x, y) at the receding angle (bare glass's 20° unless given), flown steadily
        // until it has dried: the fields.
        static int FieldsToDry(LensWater lens, double x, double y, double radius, Quat attitude, Double3 velocity, Double3 air,
            double receding = 20 * Deg)
        {
            lens.Place(x, y, Cap(receding) * radius * radius * radius);
            int k = 0;
            while (lens.Drops.Length > 0 && k < 20000) Steady(lens, k++, attitude, velocity, air);
            return k;
        }

        // A drop's life in still air at 90 % and 15 °C, s, from its patch radius down to the smallest kept (25 µm): at the
        // receding angle (bare glass's 20° unless given) r² falls at 2·Nu·D_v·Δc/(3·c·ρ) (Hu and Larson's Nu; Bolton's vapour).
        static double StillLife(double radius, double receding = 20 * Deg)
        {
            double drive = 0.10 * 611.2 * Math.Exp(17.67 * 15 / (15 + 243.5)) / (461.5 * 288.15);
            double nu = Math.PI * (1.30 + 0.27 * receding * receding);
            return 3 * Cap(receding) * Rho * (radius * radius - 25e-6 * 25e-6) / (2 * nu * 2.34e-5 * drive);
        }

        [Test]
        public void TheStubbornDropsFadeByTheStillAirLawAndFasterInFlight()
        {
            LensWater small = Lens(0), large = Lens(0), flown = Lens(0), wet = Lens(0, Saturated());
            int smallFields = FieldsToDry(small, 0, 0, 1e-4, Quat.Identity, default, default);
            int largeFields = FieldsToDry(large, 0, 0, 2e-4, Quat.Identity, default, default);
            Quat pitched = Turn(0, 20 * Deg);
            int flownFields = FieldsToDry(flown, 0.002, 0, 1e-4, pitched, new Double3(0, 0, 15), pitched.InverseRotate(new Double3(0, 0, -15)));
            double dt = Field * FlightCore.Dt;
            Print($"at 90 %: a 0.1 mm drop dries in {smallFields * dt:F1} s of still air (the law {StillLife(1e-4):F1}), a 0.2 mm drop in "
                + $"{largeFields * dt:F1} s ({StillLife(2e-4):F1}); the 0.1 mm drop at 15 m/s pitched 20°, 2 mm off the axis, in {flownFields * dt:F1} s");
            Assert.That(smallFields * dt, Is.EqualTo(StillLife(1e-4)).Within(3).Percent);
            Assert.That(largeFields * dt, Is.EqualTo(StillLife(2e-4)).Within(3).Percent);
            Assert.That(largeFields, Is.GreaterThan(3 * smallFields), "the larger drop holds on longer");
            Assert.That((double)flownFields, Is.InRange(0.3 * smallFields, 0.85 * smallFields), "the air's shear dries it faster");
            Assert.That(small.Dried, Is.EqualTo(1));
            Assert.That(small.EvaporatedWater, Is.EqualTo(small.ArrivedWater).Within(1e-9).Percent);

            // At 100 % nothing is lost.
            double water = Cap(20 * Deg) * 1e-12;
            wet.Place(0, 0, water);
            for (int k = 0; k < 500; k++) Steady(wet, k, Quat.Identity, default, default);
            Assert.That(wet.Drops[0].Volume, Is.EqualTo(water));
            Assert.That(wet.EvaporatedWater, Is.Zero);
        }

        // ---- w23-storm-and-rain 1.5 (D-147): the glass each flight draws ----

        // A coated glass at a wear, in air at 100 % (the forces alone).
        static LensSpec Coated(double wear)
        {
            LensSpec glass = LensSpec.Coating(wear);
            glass.Humidity = 1;
            return glass;
        }

        [Test]
        public void EachFlightDrawsItsGlassFromItsSeed()
        {
            LensSpec bare = new LensSpec();
            int coated = 0;
            double wear = 0;
            for (ulong seed = 1; seed <= 4000; seed++)
            {
                // The same seed, the same glass, and its draws as the header records them.
                LensSpec a = LensSpec.Draw(seed), b = LensSpec.Draw(seed);
                Assert.That(a.Coated == b.Coated && a.CoatingWear == b.CoatingWear && a.AdvancingAngle == b.AdvancingAngle
                    && a.RecedingAngle == b.RecedingAngle && a.SlideSlope == b.SlideSlope, $"seed {seed}");
                Assert.That(a.Draws.Length, Is.EqualTo(a.Coated ? 2 : 1), $"seed {seed}");
                ParameterDraw first = a.Draws[0];
                Assert.That(first.Stream == LensSpec.GlassStream && first.Parameter == "lens.coating" && first.Index == 0 && first.Lo == 0
                    && first.Hi == 1, $"seed {seed}");
                Assert.That(first.Value < LensSpec.CoatedShare, Is.EqualTo(a.Coated), $"seed {seed}");
                if (!a.Coated)
                {
                    Assert.That(a.CoatingWear == 0 && a.AdvancingAngle == bare.AdvancingAngle && a.RecedingAngle == bare.RecedingAngle
                        && a.SlideSlope == bare.SlideSlope, $"seed {seed}: bare glass is w21's");
                    continue;
                }
                coated++;
                wear += a.CoatingWear;
                ParameterDraw second = a.Draws[1];
                Assert.That(second.Stream == LensSpec.GlassStream && second.Parameter == "lens.coating_wear" && second.Index == 1
                    && second.Value == a.CoatingWear, $"seed {seed}");
                Assert.That(a.CoatingWear, Is.InRange(0.0, 1.0));
                Assert.That(a.AdvancingAngle, Is.InRange(79 * Deg, 109 * Deg), "inside the published series");
                Assert.That(a.RecedingAngle, Is.InRange(29 * Deg, 97 * Deg));
                Assert.That(a.AdvancingAngle, Is.GreaterThan(a.RecedingAngle));
            }
            Print($"seeds 1-4000: {coated / 4000.0:F4} coated (the share {LensSpec.CoatedShare}), their mean wear {wear / coated:F4}");
            // Hand (lens_water.py, the stream written again): 0.2535 and 0.5035. A draw that never coats, always coats, or
            // always draws a fresh coat fails here.
            Assert.That(coated / 4000.0, Is.EqualTo(LensSpec.CoatedShare).Within(0.03));
            Assert.That(wear / coated, Is.EqualTo(0.5).Within(0.04));

            // Three seeds pinned (hand): this suite's own seed draws bare glass; 3 a nearly fresh coat; 5 a worn one.
            LensSpec own = LensSpec.Draw(0x450F), third = LensSpec.Draw(3), fifth = LensSpec.Draw(5);
            Assert.That(own.Coated, Is.False);
            Assert.That(own.Draws[0].Value, Is.EqualTo(0.3529057197308533).Within(1e-15));
            Assert.That(third.Coated, Is.True);
            Assert.That(third.Draws[0].Value, Is.EqualTo(0.1536354729661843).Within(1e-15));
            Assert.That(third.CoatingWear, Is.EqualTo(0.0306928837277326).Within(1e-15));
            Assert.That(fifth.Coated, Is.True);
            Assert.That(fifth.CoatingWear, Is.EqualTo(0.6320721313431485).Within(1e-15));

            // A lens made with no glass has its seed's; a glass passed in is used as it is.
            LensWater flown = new LensWater(Drone, Airframe, 0, 3), given = Lens(0, seed: 3);
            Assert.That(flown.Spec.Coated && flown.Spec.CoatingWear == third.CoatingWear && flown.Spec.AdvancingAngle == third.AdvancingAngle
                && flown.Spec.RecedingAngle == third.RecedingAngle);
            Assert.That(given.Spec.Coated, Is.False);
            Assert.That(new LensWater(Drone, Airframe, 0, 0x450F).Spec.Coated, Is.False);
        }

        [Test]
        public void TheCoatingsAnglesAreThePublishedSeriesByItsWear()
        {
            // Teisala et al. 2020: a silicone repellent on glass after 0, 1, 2 and 3 months under water, at wear 0, 1/3, 2/3, 1.
            double[] advancing = { 109, 98, 86, 79 }, receding = { 97, 59, 31, 29 };
            for (int i = 0; i < 4; i++)
            {
                LensSpec at = LensSpec.Coating(i / 3.0);
                Assert.That(at.Coated, Is.True);
                Assert.That(at.CoatingWear, Is.EqualTo(i / 3.0));
                Assert.That(at.AdvancingAngle / Deg, Is.EqualTo(advancing[i]).Within(1e-9), $"wear {i}/3");
                Assert.That(at.RecedingAngle / Deg, Is.EqualTo(receding[i]).Within(1e-9), $"wear {i}/3");
                // The sliding slope follows the angles by its own derivation's scaling.
                Assert.That(at.SlideSlope, Is.EqualTo(0.006 * (advancing[i] + receding[i]) / 70).Within(1e-12));
                if (i == 3) continue;
                LensSpec half = LensSpec.Coating((i + 0.5) / 3);
                Assert.That(half.AdvancingAngle / Deg, Is.EqualTo(0.5 * (advancing[i] + advancing[i + 1])).Within(1e-9), "linear between");
                Assert.That(half.RecedingAngle / Deg, Is.EqualTo(0.5 * (receding[i] + receding[i + 1])).Within(1e-9));
            }

            // Bare glass is w21's, untouched; a coat moves nothing but the angles, the sliding slope and the body's hold (1.6).
            LensSpec bare = new LensSpec(), fresh = LensSpec.Coating(0);
            Assert.That(bare.Coated, Is.False);
            Assert.That(bare.AdvancingAngle == 50 * Deg && bare.RecedingAngle == 20 * Deg && bare.SlideSlope == 0.006 && bare.Draws.Length == 0);
            Assert.That(fresh.RetentionFactor == bare.RetentionFactor && fresh.DragCoefficient == bare.DragCoefficient
                && fresh.Humidity == bare.Humidity && fresh.ClearRadius == bare.ClearRadius && fresh.ContactLineLog == bare.ContactLineLog);
            Assert.Throws<ArgumentOutOfRangeException>(() => LensSpec.Coating(1.01));
            Assert.Throws<ArgumentOutOfRangeException>(() => LensSpec.Coating(double.NaN));
        }

        [Test]
        public void AFreshCoatShedsItsBeadsAtSpeedAndBareGlassKeepsItsDrops()
        {
            // The spec's scenario, with no rain and the air at 100 % (the forces alone): 1 mm³ and 0.3 mm³ apart on the glass's
            // upper half, on bare glass and on a fresh coat, each in a level hover in a 3 m/s headwind and at 25 m/s pitched 30°.
            // Hand (lens_water.py, coating()): at speed the 1 mm³ drop feels 70 µN against the coat's 22 and 39 against bare
            // glass's 67; the 0.3 mm³ drop 23 against 15 and 12 against 45; in the hover 10 against 22 at most.
            LensWater bareHover = Lens(0, Saturated()), coatHover = Lens(0, Coated(0)), bareFast = Lens(0, Saturated()), coatFast = Lens(0, Coated(0));
            foreach (LensWater lens in new[] { bareHover, coatHover, bareFast, coatFast })
            {
                lens.Place(0.0012, 0.0012, 1e-9);
                lens.Place(-0.0022, 0.0022, 0.3e-9);
            }
            Quat pitched = Turn(0, 30 * Deg);
            Double3 v = new Double3(0, 0, 25), air = pitched.InverseRotate(new Double3(0, 0, -25));
            Steady(bareFast, 0, pitched, v, air);
            LensDrop held = bareFast.Drops[0];
            for (int k = 0; k < 25; k++)
            {
                Steady(bareHover, k, Quat.Identity, default, new Double3(0, 0, -3));
                Steady(coatHover, k, Quat.Identity, default, new Double3(0, 0, -3));
                if (k > 0) Steady(bareFast, k, pitched, v, air);
                Steady(coatFast, k, pitched, v, air);
            }
            Print($"after 0.5 s at 25 m/s pitched 30°: bare glass holds {bareFast.Drops.Length} drops ({bareFast.Water * 1e9:F3} mm³; its 1 mm³ drop "
                + $"felt {(held.AirForce + held.BodyForce) * 1e6:F1} µN at most against {held.Hold * 1e6:F1}); the fresh coat {coatFast.Drops.Length} "
                + $"({coatFast.Shed} shed, {coatFast.TrailWater * 1e9:F3} mm³ in trails); in the hover {bareHover.Drops.Length} and {coatHover.Drops.Length}");
            Assert.That(bareHover.Drops.Length, Is.EqualTo(2), "a hover moves none of them");
            Assert.That(coatHover.Drops.Length, Is.EqualTo(2));
            Assert.That(coatHover.Shed, Is.Zero);
            Assert.That(bareFast.Drops.Length, Is.EqualTo(2), "bare glass keeps both at speed");
            Assert.That(bareFast.Shed, Is.Zero);
            for (int i = 0; i < bareFast.Drops.Length; i++) Assert.That(bareFast.Drops[i].Sliding, Is.False);
            Assert.That(bareFast.Water, Is.EqualTo(1.3e-9).Within(1e-9).Percent);
            Assert.That(coatFast.Drops.Length, Is.Zero, "the fresh coat's beads run off");
            Assert.That(coatFast.Shed, Is.EqualTo(2));
            Assert.That(coatFast.ShedWater, Is.EqualTo(1.3e-9).Within(1e-9).Percent);
            Assert.That(coatFast.TrailWater, Is.Zero, "a bead lays no film: its line recedes faster than it slides");

            // Gravity alone, level in still air: a 5 mm³ bead runs down and off the fresh coat within a field (hand: 49 µN
            // against the coat's 0.47 of 38, w24 1.6: Le Grand's 0.28 m/s, 5.7 mm in the field); bare glass holds it (against 114).
            LensWater coat = Lens(0, Coated(0)), glass = Lens(0, Saturated());
            coat.Place(0, 0, 5e-9);
            glass.Place(0, 0, 5e-9);
            Steady(coat, 0, Quat.Identity, default, default);
            Assert.That(coat.Shed, Is.EqualTo(1), "off within the field");
            for (int k = 0; k < 25; k++)
            {
                if (k > 0) Steady(coat, k, Quat.Identity, default, default);
                Steady(glass, k, Quat.Identity, default, default);
            }
            Assert.That(coat.Shed, Is.EqualTo(1));
            Assert.That(coat.Drops.Length, Is.Zero);
            Assert.That(glass.Drops.Length, Is.EqualTo(1));
            Assert.That(glass.Drops[0].Sliding, Is.False);
        }

        [Test]
        public void ADropsCapItsAdhesionItsGatheringAndItsDryingFollowTheDrawnAngles()
        {
            // 1 mm³ at rest on a fresh coat (109° and 97°), level in still air: its cap is the one at the receding angle, its
            // adhesion Furmidge's at both angles, written again, of which its weight meets the coat's tilt-test share (w24 1.6).
            // Hand: a 0.73 mm patch standing 0.83 mm, Furmidge's 22 µN, 10.3 against its weight's 9.8.
            LensWater lens = Lens(0, Coated(0));
            lens.Place(0, 0, 1e-9);
            Steady(lens, 0, Quat.Identity, default, default);
            LensDrop d = lens.Drops[0];
            double radius = Math.Pow(1e-9 / Cap(97 * Deg), 1.0 / 3), hold = Gamma * 2 * radius * (Math.Cos(97 * Deg) - Math.Cos(109 * Deg));
            Print($"1 mm³ on a fresh coat: a {d.Radius * 1e3:F3} mm patch standing {d.Height * 1e3:F3} mm, held by {d.Hold * 1e6:F2} µN "
                + $"(the law {hold * 1e6:F2}) against its {d.BodyForce * 1e6:F2}");
            Assert.That(radius * 1e3, Is.EqualTo(0.73).Within(0.01));
            Assert.That(hold * 1e6, Is.EqualTo(22.0).Within(0.1));
            Assert.That(d.Radius, Is.EqualTo(radius).Within(1e-6).Percent);
            Assert.That(d.Height, Is.EqualTo(radius * Math.Tan(48.5 * Deg)).Within(1e-6).Percent);
            Assert.That(d.Height, Is.GreaterThan(d.Radius), "past 90° a drop stands higher than its patch's radius");
            Assert.That(d.Hold, Is.EqualTo(0.47 * hold).Within(1e-6).Percent);
            Assert.That(d.BodyForce, Is.EqualTo(1e-9 * Rho * 9.80665).Within(1e-6).Percent);
            Assert.That(d.Sliding, Is.False);

            // A flooding impact's sheet: the line recedes at Cox–Voinov's θ_R³/(9·ln(b/a))·γ/μ, 2.3 m/s at 97°, so the sheet is
            // at its cap after one field (bare glass's takes 5 to 12: ASheetGathersIntoItsDropAtTheRecedingLinesSpeed).
            LensWater flooded = Lens(0, Coated(0));
            flooded.Strike(0, 0, 2.5e-3, 15);
            double water = flooded.Drops[0].Volume, recedes = Math.Pow(97 * Deg, 3) / (9 * 15) * Gamma / Mu;
            Assert.That(flooded.Drops[0].Radius, Is.EqualTo(Clear).Within(1e-9).Percent, "a sheet over the whole glass");
            Assert.That(recedes, Is.EqualTo(2.32).Within(0.01));
            Steady(flooded, 0, Quat.Identity, default, default);
            LensDrop bead = flooded.Drops[0];
            Assert.That(bead.Radius, Is.EqualTo(Math.Pow(water / Cap(97 * Deg), 1.0 / 3)).Within(1e-6).Percent);
            Assert.That(bead.Volume, Is.EqualTo(water));

            // A 0.1 mm bead in still air at 90 %: the still-air law at its own angle (hand: 182 s; a flat cap of that patch on
            // bare glass, 31 s).
            LensWater drying = Lens(0, LensSpec.Coating(0));
            int fields = FieldsToDry(drying, 0, 0, 1e-4, Quat.Identity, default, default, 97 * Deg);
            double life = fields * Field * FlightCore.Dt;
            Print($"a 0.1 mm bead on a fresh coat dries in {life:F1} s of still air at 90 % (the law {StillLife(1e-4, 97 * Deg):F1}; bare glass's "
                + $"cap {StillLife(1e-4):F1})");
            Assert.That(StillLife(1e-4, 97 * Deg), Is.EqualTo(182.2).Within(0.5));
            Assert.That(life, Is.EqualTo(StillLife(1e-4, 97 * Deg)).Within(3).Percent);
            Assert.That(drying.Dried, Is.EqualTo(1));
        }

        [Test]
        public void ACoatLetsItsDropsGoAtItsTiltTestsSlidingAngles()
        {
            // Teisala et al. 2020's tilt tests (w24-flight-fixes 1.6, D-148; lens-drops.md §13): 10 µL drops set down at their
            // static angle, 106° on the fresh coat and 96° after a month under water, slid at 12 ± 2° and 19 ± 8°. On a flat
            // glass tilted from level in still air at 100 %, the model's drop goes where its weight along the glass passes the
            // coat's share of Furmidge's retention, written again: hand (lens_water.py, coating()) 12.0° and 19.2°. The whole
            // retention (w23's law, the known-wrong) held the fresh coat's to 26.2° and the month's at any tilt.
            double[] wear = { 0, 1.0 / 3 }, statics = { 106, 96 }, measured = { 12, 19 }, spread = { 2, 8 }, share = { 0.47, 0.21 };
            for (int c = 0; c < 2; c++)
            {
                LensSpec coat = Coated(wear[c]);
                Assert.That(coat.BodyHoldShare, Is.EqualTo(share[c]).Within(1e-12));
                double radius = Math.Pow(10e-9 / Cap(statics[c] * Deg), 1.0 / 3);
                double law = Gamma * 2 * radius * (Math.Cos(coat.RecedingAngle) - Math.Cos(coat.AdvancingAngle));
                double weight = 10e-9 * Rho * 9.80665, expected = Math.Asin(share[c] * law / weight) / Deg;
                double tilt = SlidingTilt(coat, statics[c] * Deg, out LensDrop held);
                coat.BodyHoldShare = 1;
                double whole = SlidingTilt(coat, statics[c] * Deg, out _);
                Print($"{(c == 0 ? "fresh" : "a month")}: a 10 µL drop at {statics[c]}° goes at {tilt:F2}° (the law {expected:F2}°, measured "
                    + $"{measured[c]} ± {spread[c]}°; held by {held.Hold * 1e6:F1} µN, Furmidge's {law * 1e6:F1}); on the whole retention at "
                    + $"{(double.IsNaN(whole) ? "no tilt" : whole.ToString("F2") + "°")}");
                Assert.That(held.Radius, Is.EqualTo(radius).Within(1e-6).Percent, "set down at its static angle");
                Assert.That(tilt, Is.EqualTo(expected).Within(0.02), "the law, written again");
                Assert.That(tilt, Is.EqualTo(measured[c]).Within(0.5), "the source's sliding angle");
                Assert.That(double.IsNaN(whole) || Math.Abs(whole - measured[c]) > spread[c], "the whole retention misses the measured");
            }

            // Between the fresh coat and a month read linearly; past a month the month's (assumed); bare glass all of it.
            Assert.That(LensSpec.Coating(1.0 / 6).BodyHoldShare, Is.EqualTo(0.34).Within(1e-12));
            Assert.That(LensSpec.Coating(2.0 / 3).BodyHoldShare, Is.EqualTo(0.21));
            Assert.That(LensSpec.Coating(1).BodyHoldShare, Is.EqualTo(0.21));
            Assert.That(new LensSpec().BodyHoldShare, Is.EqualTo(1));
            Assert.That(LensSpec.Recorded(false, 0, 50 * Deg, 20 * Deg, null).BodyHoldShare, Is.EqualTo(1));

            // The air meets the whole retention: 1 mm³ on the fresh coat facing up, an edge-on 3 m/s stream along the glass.
            LensWater blown = Lens(0, Coated(0));
            blown.Place(0, 0, 1e-9);
            Steady(blown, 0, Turn(0, -90 * Deg), default, new Double3(3, 0, 0));
            LensDrop b = blown.Drops[0];
            double r = Math.Pow(1e-9 / Cap(97 * Deg), 1.0 / 3);
            Assert.That(b.AirForce, Is.GreaterThan(1e3 * b.BodyForce), "the air alone pushes it");
            Assert.That(b.Hold, Is.EqualTo(Gamma * 2 * r * (Math.Cos(97 * Deg) - Math.Cos(109 * Deg))).Within(1e-6).Percent);
        }

        // The tilt from level, deg, at which a 10 µL drop set on a flat glass's centre at its cap's angle slides within a field
        // (NaN: it holds at 90°), to 0.005°; and the drop as it was held under it.
        static double SlidingTilt(LensSpec glass, double angle, out LensDrop held)
        {
            glass.CurvatureRadius = double.PositiveInfinity;
            glass.Humidity = 1;
            held = default;
            bool Slides(double tilt, out LensDrop drop)
            {
                var lens = new LensWater(Drone, Airframe, 0, 0x450F, glass);
                lens.Place(0, 0, 10e-9, angle);
                Steady(lens, 0, Turn(0, -(90 - tilt) * Deg), default, default);
                drop = lens.Drops.Length > 0 ? lens.Drops[0] : default;
                return lens.Drops.Length == 0 || drop.Sliding; // gone: it slid off the glass within the field
            }
            if (!Slides(90, out _)) return double.NaN;
            double lo = 0, hi = 90;
            while (hi - lo > 0.005)
            {
                double mid = 0.5 * (lo + hi);
                if (Slides(mid, out LensDrop d)) hi = mid;
                else
                {
                    lo = mid;
                    held = d;
                }
            }
            return 0.5 * (lo + hi);
        }

        [Test]
        public void TheHeaderRecordsTheGlassAndALogWithoutItFlewBareGlass()
        {
            // Seed 3 draws a coated lens, the suite's own seed bare glass (EachFlightDrawsItsGlassFromItsSeed).
            foreach (ulong seed in new ulong[] { 3, 0x450F })
            {
                FlightSetup setup = GoldenFlights.PoweredSetup(Drone);
                setup.Seed = seed;
                var core = new FlightCore(setup);
                LogHeader written = LogHeader.For(setup, core);
                LensSpec drawn = LensSpec.Draw(seed);
                LogHeader read = LogHeader.Read(new MemoryStream(written.Encode()));
                foreach (LensSpec lens in new[] { written.Lens, read.Lens })
                {
                    Assert.That(lens, Is.Not.Null);
                    Assert.That(lens.Coated == drawn.Coated && lens.CoatingWear == drawn.CoatingWear && lens.AdvancingAngle == drawn.AdvancingAngle
                        && lens.RecedingAngle == drawn.RecedingAngle && lens.SlideSlope == drawn.SlideSlope, $"seed {seed}");
                    Assert.That(lens.Draws.Length, Is.EqualTo(drawn.Draws.Length));
                    for (int i = 0; i < lens.Draws.Length; i++)
                    {
                        ParameterDraw a = lens.Draws[i], b = drawn.Draws[i];
                        Assert.That(a.Stream == b.Stream && a.Parameter == b.Parameter && a.Lo == b.Lo && a.Hi == b.Hi && a.Value == b.Value
                            && a.Index == b.Index, $"seed {seed}, draw {i}");
                    }
                }
                Assert.That(read.Unknown, Is.Empty);
                // The lens's stream is its own: the flight's randomness neither opens it nor holds its draws.
                Assert.That(written.Streams, Has.No.Member(LensSpec.GlassStream));
                foreach (ParameterDraw d in written.Draws) Assert.That(d.Stream, Is.Not.EqualTo(LensSpec.GlassStream));

                // A log without the entry (one flown before the glass was drawn) reads as bare glass.
                written.Lens = null;
                Assert.That(LogHeader.Read(new MemoryStream(written.Encode())).Lens, Is.Null);
            }
        }

        static void Fields(LensWater lens, long from, int count, Quat attitude)
        {
            Double3 v = new Double3(0, 0, 20), air = attitude.InverseRotate(new Double3(0, 0, -26));
            for (long k = from; k < from + count; k++) Steady(lens, k, attitude, v, air);
        }
    }
}
