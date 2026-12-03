using System;
using System.Collections.Generic;
using Fpv450.Sim;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // The lens's water, headless (w23-storm-and-rain 1.1, D-144, FEED-13). `--lens-log <log> [seconds a row]` replays a recorded
    // flight bit for bit and steps its lens on the published poses as the app does (LensView on PoseBuffer), printing what the
    // lens held and why: the air at the lens, the rain arriving, the drops by size, and each size's forces against its adhesion;
    // and the largest drop's place and the share of the picture it covers, with the time a drop covered 30 % and 50 % of it
    // (w24-flight-fixes 1.4).
    // `--lens` flies the repository's drone over the floor with the simulated pilot (SimPilot), its nose into the wind: a hover,
    // four airspeeds, and 14 m/s with sharp yaws and with sharp rolls, in Rain with the Windy wind and in Severe rain with the
    // Severe wind (the storm's rate; its own wind is task 1.2's). Each flight has RainSeconds of rain; then the rain stops (the
    // same water set on a lens with no rain, the flight going on) for DrySeconds. A row is the lens over the rain's last
    // MeasuredSeconds, and what was left after the stop.
    // The glass (w23-storm-and-rain 1.5, D-147): `--lens` first prints the airspeed that sheds a drop of each size from bare
    // glass and from a coated one by its wear, found on the lens itself; then each flight is flown once and its poses step a
    // lens on each of RowWear's glasses (the lens never feeds back, and every glass meets the same raindrops), a row each.
    // `--lens-log` makes the lens from the glass the log's header recorded (bare glass for a log without the entry).
    internal static class LensCase
    {
        const double RainSeconds = 60, MeasuredSeconds = 45, DrySeconds = 60, Height = 30, LegSeconds = 1.5;

        // The coated glasses a flight's rows are flown on, by wear (after bare glass): fresh, a third worn, worn.
        static readonly double[] RowWear = { 0, 1.0 / 3, 1 };

        // The shedding table's coated glasses by wear, its drops (m³), its flight's pitch (deg), how long a drop has to leave
        // (s) and the fastest flight tried (m/s).
        static readonly double[] TableWear = { 0, 0.1, 0.2, 1.0 / 3, 2.0 / 3, 1 };
        static readonly double[] TableVolume = { 0.01e-9, 0.1e-9, 1e-9, 5e-9 };
        const double TablePitch = 20, TableSeconds = 1, TableMost = 60;

        // What the simulated pilot flies.
        enum Flown { Hover, Forward, Yaws, Rolls }

        // One glass's lens on a flight's poses, and its row's sums.
        sealed class GlassRow
        {
            public string Name;
            public LensSpec Glass;
            public LensWater Lens, After;
            public int Wet, Most, Stopped, HalfAt = -1, LastAt = -1;
            public double Drops, Water;
            public readonly int[] Left = new int[3];
            public readonly double[] LeftWater = new double[3];
        }

        static string GlassName(LensSpec glass) => glass.Coated ? $"coat {glass.CoatingWear:F2}" : "bare";

        public static bool Run()
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            Shedding(spec);
            Console.WriteLine("  each flight is flown once; its poses step a lens on each glass (bare, and coated at wear "
                + string.Join(", ", Array.ConvertAll(RowWear, w => w.ToString("F2"))) + "), every glass meeting the same raindrops");
            Console.WriteLine($"  each flight: {RainSeconds:F0} s of rain, nose into the wind at {Height:F0} m, then {DrySeconds:F0} s with the rain stopped; the lens over the rain's last "
                + $"{MeasuredSeconds:F0} s: the air onto the glass and along it (mean, m/s), the tilt (mean, deg), the rain arriving by the law (drops/s), the drops on "
                + "the glass (mean, most), the share of the time wet, the water on it (mean, mm3); the whole rain's drops struck, shed and dried, and its water's "
                + "shares splashed, past the edge (a lamella or a drop), evaporated; after the stop: the drops and the water left at 10, 30 and 60 s, the time "
                + "to half the drops and to the last one (- : some still there)");
            Console.WriteLine("  rain mm/h | flight            | glass     | onto along tilt | arr/s | drops most  wet | water | struck shed dried | splash edge evap | "
                + "+10 s        +30 s        +60 s        | half   last");
            foreach ((RainLevel rain, WindLevel wind) in new[] { (RainLevel.Rain, WindLevel.Windy), (RainLevel.SevereThunderstorm, WindLevel.Severe) })
            {
                Fly(spec, rain, wind, Flown.Hover, 0);
                foreach (double airspeed in new[] { 8.0, 14, 20, 26 }) Fly(spec, rain, wind, Flown.Forward, airspeed);
                Fly(spec, rain, wind, Flown.Yaws, 14);
                Fly(spec, rain, wind, Flown.Rolls, 14);
            }
            return true;
        }

        // The airspeed from which a drop leaves the glass, by its size and the glass (design 1.5 §3): forward flight pitched
        // TablePitch nose-down through still air at 100 % (the forces alone), the drop set at rest on the axis; the lowest
        // speed, by bisection on the lens itself, at which it is gone within TableSeconds.
        static void Shedding(DroneSpec spec)
        {
            Console.WriteLine($"  the airspeed that drives a drop set on the axis off the glass within {TableSeconds:F0} s, m/s (and its part along the glass), in forward "
                + $"flight pitched {TablePitch:F0} deg through still air at 100 %; by the glass (water advancing and receding on it, deg) and the drop's "
                + $"size; 0: gravity alone; - : it stays to {TableMost:F0} m/s");
            Console.WriteLine("  glass     |   adv   rec | " + string.Join(" | ", Array.ConvertAll(TableVolume, v => $"{v * 1e9,5:F2} mm3  ")));
            var glasses = new List<LensSpec> { new LensSpec() };
            foreach (double wear in TableWear) glasses.Add(LensSpec.Coating(wear));
            double along = Math.Sin(TablePitch * Math.PI / 180);
            foreach (LensSpec glass in glasses)
            {
                glass.Humidity = 1;
                string row = $"  {GlassName(glass),-9} | {glass.AdvancingAngle * 180 / Math.PI,5:F1} {glass.RecedingAngle * 180 / Math.PI,5:F1}";
                foreach (double volume in TableVolume)
                {
                    double speed = SheddingSpeed(spec, glass, volume);
                    row += double.IsNaN(speed) ? " |     -      " : $" | {speed,4:F1} ({speed * along,4:F1})";
                }
                Console.WriteLine(row);
            }
        }

        // The lowest airspeed at which the glass sheds the drop (NaN: it stays to TableMost), to 0.02 m/s.
        static double SheddingSpeed(DroneSpec spec, LensSpec glass, double volume)
        {
            if (!Sheds(spec, glass, volume, TableMost)) return double.NaN;
            double lo = 0, hi = TableMost;
            for (int i = 0; i < 12; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Sheds(spec, glass, volume, mid)) hi = mid;
                else lo = mid;
            }
            return hi < 0.02 ? 0 : hi;
        }

        // Whether a drop set at rest on the axis has left the glass after TableSeconds of the table's flight at speed.
        static bool Sheds(DroneSpec spec, LensSpec glass, double volume, double speed)
        {
            var lens = new LensWater(spec, null, 0, 0, glass);
            lens.Place(0, 0, volume);
            double half = 0.5 * TablePitch * Math.PI / 180;
            var attitude = new Quat(Math.Sin(half), 0, 0, Math.Cos(half)); // nose down about the body's x
            Double3 velocity = new Double3(0, 0, speed), air = attitude.InverseRotate(new Double3(0, 0, -speed));
            long fields = (long)(TableSeconds * 1000) / FlightCore.FieldSteps;
            for (long k = 0; k < fields && lens.Drops.Length > 0; k++)
            {
                long s = k * FlightCore.FieldSteps;
                lens.Advance(Steady(s, attitude, velocity, air), Steady(s + FlightCore.FieldSteps / 2, attitude, velocity, air),
                    Steady(s + FlightCore.FieldSteps, attitude, velocity, air));
            }
            return lens.Drops.Length == 0;
        }

        // A steady flight's pose at a step: the attitude, the velocity and the air relative to the lens in the camera's axes.
        static PoseFrame Steady(long step, Quat attitude, Double3 velocity, Double3 air) =>
            new PoseFrame { Step = step, Attitude = attitude, Velocity = velocity, AirVelocityAtCamera = air, Armed = true };

        // One flight and its rows, one a glass.
        static void Fly(DroneSpec spec, RainLevel rain, WindLevel wind, Flown flown, double airspeed)
        {
            FlightSetup setup = CrosswindScenario.Setup(spec, WindSetup.Of(wind));
            setup.Rain = rain;
            setup.CameraPosition = spec.CameraPosition;
            setup.StartPosition = new Double3(0, Height, 0);
            var core = new FlightCore(setup);
            using WindField field = core.Wind;
            CrosswindScenario.Arm(core);

            // The nose into the wind at the start, and the wind's speed there: the pilot holds a ground velocity of the airspeed
            // less it.
            Double3 blow = core.Wind.At(setup.StartPosition);
            double windSpeed = Math.Sqrt(blow.X * blow.X + blow.Z * blow.Z);
            Double3 nose = windSpeed > 0.1 ? new Double3(-blow.X / windSpeed, 0, -blow.Z / windSpeed) : new Double3(0, 0, 1);
            Double3 right = new Double3(nose.Z, 0, -nose.X);
            var pilot = new SimPilot(core.Controller, setup.StartPosition) { Heading = nose, MaxTiltSin = 0.8, PositionIntegral = 0.1 };
            if (flown != Flown.Hover)
            {
                pilot.HoldVelocity = true;
                pilot.TargetVelocity = nose * (airspeed - windSpeed);
            }
            if (flown == Flown.Yaws) pilot.YawGain = 6;

            var poses = new PoseBuffer();
            core.GetPose(out PoseFrame pose);
            core.GetSignals(out FeedSignals signals);
            poses.Begin(0, pose, signals);
            double rate = signals.RainRateMmPerHour;
            var rows = new List<GlassRow> { new GlassRow { Glass = new LensSpec() } };
            foreach (double wear in RowWear) rows.Add(new GlassRow { Glass = LensSpec.Coating(wear) });
            foreach (GlassRow row in rows)
            {
                row.Name = GlassName(row.Glass);
                row.Lens = new LensWater(spec, setup.Mass, rate, setup.Seed, row.Glass);
            }

            long rainSteps = (long)(RainSeconds * 1000), steps = rainSteps + (long)(DrySeconds * 1000), lastField = -1;
            long measuredFrom = (long)((RainSeconds - MeasuredSeconds) * 1000), legSteps = (long)(LegSeconds * 1000);
            int fields = 0;
            double onto = 0, along = 0, tilt = 0, arrival = 0;
            for (long k = 0; k < steps; k++)
            {
                // The sharp yaws and rolls: every leg the nose swings 60 degrees to the other side of the wind, or the pilot
                // takes 6 m/s across to the other side.
                double side = k / legSteps % 2 == 0 ? 1 : -1;
                if (flown == Flown.Yaws) pilot.Heading = nose * 0.5 + right * (0.8660254037844386 * side);
                if (flown == Flown.Rolls) pilot.TargetVelocity = nose * (airspeed - windSpeed) + right * (6 * side);
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                if (pilot.HoldVelocity) pilot.Target = new Double3(core.State.Position.X, Height, core.State.Position.Z);
                core.GetPose(out pose);
                core.GetSignals(out signals);
                poses.Publish(pose, signals);
                long now = FieldCamera.LatestField(pose.Step);
                if (now < 0 || now == lastField) continue;
                lastField = now;

                if (k < rainSteps)
                {
                    foreach (GlassRow row in rows) row.Lens.Advance(poses);
                    if (k < measuredFrom) continue;
                    Double3 a = pose.AirVelocityAtCamera, up = pose.Attitude.Rotate(new Double3(0, 1, 0));
                    fields++;
                    onto += -a.Z;
                    along += Math.Sqrt(a.X * a.X + a.Y * a.Y);
                    tilt += Math.Acos(Math.Max(-1, Math.Min(1, up.Y))) * 180 / Math.PI;
                    arrival += rows[0].Lens.ArrivalRate; // the rain arriving is the same on every glass
                    foreach (GlassRow row in rows)
                    {
                        int n = row.Lens.Drops.Length;
                        row.Drops += n;
                        row.Water += row.Lens.Water;
                        row.Most = Math.Max(row.Most, n);
                        if (n > 0) row.Wet++;
                    }
                    continue;
                }

                // The rain has stopped: the water as it lies, on a lens of the same glass with no rain.
                int gone = (int)(k - rainSteps) / 1000;
                foreach (GlassRow row in rows)
                {
                    if (row.After == null)
                    {
                        row.After = new LensWater(spec, setup.Mass, 0, setup.Seed, row.Glass);
                        ReadOnlySpan<LensDrop> lying = row.Lens.Drops;
                        double clear = row.Lens.ClearRadius;
                        for (int i = 0; i < lying.Length; i++)
                            if (lying[i].X * lying[i].X + lying[i].Y * lying[i].Y < clear * clear) row.After.Place(lying[i].X, lying[i].Y, lying[i].Volume);
                        row.Stopped = row.After.Drops.Length;
                    }
                    row.After.Advance(poses);
                    int count = row.After.Drops.Length;
                    if (row.HalfAt < 0 && 2 * count <= row.Stopped) row.HalfAt = gone;
                    if (row.LastAt < 0 && count == 0) row.LastAt = gone;
                    for (int m = 0; m < 3; m++)
                        if (k - rainSteps < Marks[m] * 1000)
                        {
                            row.Left[m] = count;
                            row.LeftWater[m] = row.After.Water;
                        }
                }
            }

            string name = flown == Flown.Hover ? "hover" : flown == Flown.Forward ? $"{airspeed:F0} m/s" : flown == Flown.Yaws ? $"{airspeed:F0} m/s, yaws" : $"{airspeed:F0} m/s, rolls";
            int f = Math.Max(fields, 1);
            foreach (GlassRow row in rows)
            {
                LensWater lens = row.Lens;
                double arrivedWater = Math.Max(lens.ArrivedWater, 1e-30);
                Console.WriteLine($"  {rain,-10} {rate,4:F1} | {name,-17} | {row.Name,-9} | {onto / f,4:F1} {along / f,5:F1} {tilt / f,4:F0} | {arrival / f,5:F2} | {row.Drops / f,5:F1} {row.Most,4} {100.0 * row.Wet / f,3:F0} % | "
                    + $"{row.Water / f * 1e9,5:F2} | {lens.Arrived,6} {lens.Shed,4} {lens.Dried,5} | {100 * lens.SplashedWater / arrivedWater,4:F0} % {100 * lens.ShedWater / arrivedWater,3:F0} % "
                    + $"{100 * lens.EvaporatedWater / arrivedWater,3:F0} % | {row.Left[0],3} ({row.LeftWater[0] * 1e9,5:F2})  {row.Left[1],3} ({row.LeftWater[1] * 1e9,5:F2})  {row.Left[2],3} ({row.LeftWater[2] * 1e9,5:F2}) | "
                    + $"{(row.HalfAt < 0 ? "-" : row.HalfAt.ToString()),4} {(row.LastAt < 0 ? "-" : row.LastAt.ToString()),6}");
            }
        }

        // The seconds after the stop at which a row reads what is left.
        static readonly int[] Marks = { 10, 30, 60 };

        // The drops' size classes by patch radius, mm.
        static readonly double[] Classes = { 0.25, 0.5, 1.0, 1.5 };

        static int ClassOf(double radius)
        {
            double mm = radius * 1e3;
            int c = 0;
            while (c < Classes.Length && mm >= Classes[c]) c++;
            return c;
        }

        static string ClassName(int c) =>
            c == 0 ? $"under {Classes[0]} mm" : c == Classes.Length ? $"over {Classes[c - 1]} mm" : $"{Classes[c - 1]}-{Classes[c]} mm";

        // The feed's picture on the glass (w24-flight-fixes 1.4), for the share a drop covers: 16:9 through FeedSettings'
        // defaults, k1 0.33 and a pinhole of 1.005 half-widths, the chief rays from the entrance pupil's centre 3.81 mm behind
        // the glass's apex (LensMap.PupilDepth at those and the lens's 4.5 mm glass under its 8 mm dome; lens-drops.md §8),
        // on a grid of CoverColumns × CoverRows. Drops under CoverFrom's patch radius cover under a tenth of it and are not
        // counted.
        const double PictureK1 = 0.33, PictureFocal = 1.005, PupilDepth = 3.81e-3, CoverFrom = 1e-3;
        const int CoverColumns = 160, CoverRows = 90;

        // Where the picture's chief rays leave the glass, lens m: the dome's (LensMap.Dome's intersection), or a flat glass's.
        static void Grid(double curvature, out double[] x, out double[] y)
        {
            x = new double[CoverColumns * CoverRows];
            y = new double[CoverColumns * CoverRows];
            for (int j = 0, k = 0; j < CoverRows; j++)
                for (int i = 0; i < CoverColumns; i++, k++)
                {
                    double px = ((i + 0.5) / CoverColumns - 0.5) * 2, py = ((j + 0.5) / CoverRows - 0.5) * 2 * 9 / 16;
                    double s = 1 + PictureK1 * (px * px + py * py), dx = px * s, dy = -py * s, dz = PictureFocal;
                    double n = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    dx /= n;
                    dy /= n;
                    dz /= n;
                    double t = PupilDepth / dz;
                    if (!double.IsPositiveInfinity(curvature))
                    {
                        double oz = curvature - PupilDepth, b = oz * dz, c = oz * oz - curvature * curvature;
                        t = -b + Math.Sqrt(b * b - c);
                    }
                    x[k] = t * dx;
                    y[k] = t * dy;
                }
        }

        // The share of the picture whose chief ray meets a drop's patch: the ellipse of its Radius, Elongation and Axis.
        static double Cover(in LensDrop d, double[] gridX, double[] gridY)
        {
            double stretch = Math.Sqrt(d.Elongation), a = d.Radius * stretch, b = d.Radius / stretch;
            int hit = 0;
            for (int k = 0; k < gridX.Length; k++)
            {
                double px = gridX[k] - d.X, py = gridY[k] - d.Y;
                double u = px * d.AxisX + py * d.AxisY, v = py * d.AxisX - px * d.AxisY;
                if (u * u / (a * a) + v * v / (b * b) < 1) hit++;
            }
            return (double)hit / gridX.Length;
        }

        // One row's sums over its fields.
        sealed class Row
        {
            public int Fields, SlidingDropFields;
            public double Speed, SpeedMax, Tilt, YawMax, RollMax, Onto, AlongMax, Arrival;
        }

        public static bool RunLog(string path, double every)
        {
            using FlightLogReader log = FlightLogReader.Open(path);
            LogHeader h = log.Header;
            if (h.ModelVersion != LogFormat.ModelVersion)
            {
                Console.WriteLine($"  refused: the log is of model {h.ModelVersion}, this core is model {LogFormat.ModelVersion}");
                return false;
            }
            IWorldQuery map = h.WorldId == "floor" ? FlightWorld.Floor().Query : MapWorld.Load(RangeScenarios.Root, h.WorldId);
            var world = new FlightWorld(map, map as MapWorld);
            if (world.ContentHash != h.WorldHash)
            {
                Console.WriteLine($"  refused: the world '{h.WorldId}' differs from the log's");
                return false;
            }
            var problems = new List<string>();
            FlightSetup setup = h.ToSetup(world, problems);
            if (problems.Count > 0)
            {
                Console.WriteLine("  refused: " + problems[0]);
                return false;
            }
            DroneSpec spec = PoweredFlightCase.Drone();
            var core = new FlightCore(setup);
            using WindField air = core.Wind;
            var poses = new PoseBuffer();
            core.GetPose(out PoseFrame pose);
            core.GetSignals(out FeedSignals signals);
            poses.Begin(0, pose, signals);
            // The glass the flight drew, as its header recorded it; a log without the entry flew bare glass.
            LensSpec glass = h.Lens ?? new LensSpec();
            var lens = new LensWater(spec, setup.Mass, signals.RainRateMmPerHour, setup.Seed, glass);
            Console.WriteLine($"  model {h.ModelVersion}, world '{h.WorldId}', {setup.Wind.Level} wind, {setup.Rain} at {signals.RainRateMmPerHour:F1} mm/h");
            Console.WriteLine($"  the lens: {(h.Lens == null ? "bare glass (no entry in the log)" : glass.Coated ? $"coated, wear {glass.CoatingWear:F2}" : "bare glass")}, "
                + $"water advancing at {glass.AdvancingAngle * 180 / Math.PI:F1} deg and receding at {glass.RecedingAngle * 180 / Math.PI:F1} deg");
            Console.WriteLine("  rows of " + every.ToString("F0") + " s: the flight's speed (mean, max, m/s), tilt (mean, deg), the fastest yaw and roll (deg/s), the air onto the"
                + " glass (mean) and along it (max, m/s); the rain arriving by the law (drops/s); the drops arrived, merged and shed in the row;"
                + " on the glass at its end: drops, their median and largest patch radius (mm), the water (mm3); drop-fields sliding;"
                + " the largest drop's place (x right, y up, mm) and the share of the picture its patch covers (%)");
            Console.WriteLine("       t |  speed   max | tilt |  yaw  roll | onto along | arr/s | arrived merged shed | drops  r50  rmax  water | sliding | "
                + "     x      y cover");

            int classes = Classes.Length + 1;
            var dropFields = new long[classes];
            var slid = new long[classes];
            var airShare = new double[classes];
            var bodyShare = new double[classes];
            var airMost = new double[classes];
            var bodyMost = new double[classes];
            var driveMost = new double[classes];
            var radii = new double[LensWater.Capacity];
            var replayed = new byte[LogFormat.StepSize];
            var row = new Row();
            long records = 0, lastField = -1, rowFields = (long)Math.Round(every * 1000 / FlightCore.FieldSteps);
            int arrived = 0, merged = 0, shed = 0, most = 0;
            double wetFields = 0, fields = 0;
            // The time a drop covered 30 % and 50 % of the picture, and the most it covered (w24-flight-fixes 1.4).
            Grid(glass.CurvatureRadius, out double[] gridX, out double[] gridY);
            double fieldSeconds = FlightCore.FieldSteps * FlightCore.Dt, over30 = 0, over50 = 0, coverMost = 0, coverMostAt = 0;
            while (log.Next())
            {
                if (log.Kind != LogFormat.StepBlock) continue;
                LogFormat.DecodeStick(log.Payload, out StickSample stick);
                core.Advance(stick);
                LogFormat.EncodeStep(replayed, core.State, stick, core.Trace);
                if (LogFormat.StepOf(log.Payload) != core.State.Step || !log.Payload.SequenceEqual(replayed))
                {
                    Console.WriteLine($"  DIVERGED at step {core.State.Step}: the replayed record differs from the log's");
                    return false;
                }
                records++;
                core.GetPose(out pose);
                core.GetSignals(out signals);
                poses.Publish(pose, signals);
                long field = FieldCamera.LatestField(pose.Step);
                if (field < 0 || field == lastField) continue;
                lastField = field;
                lens.Advance(poses);
                if (!poses.TryRead(field * FlightCore.FieldSteps + FlightCore.FieldSteps / 2, out PoseFrame mid)) continue;

                Double3 a = mid.AirVelocityAtCamera;
                Double3 up = mid.Attitude.Rotate(new Double3(0, 1, 0));
                double speed = mid.Velocity.Length(), along = Math.Sqrt(a.X * a.X + a.Y * a.Y);
                row.Fields++;
                row.Speed += speed;
                row.SpeedMax = Math.Max(row.SpeedMax, speed);
                row.Tilt += Math.Acos(Math.Max(-1, Math.Min(1, up.Y))) * 180 / Math.PI;
                row.YawMax = Math.Max(row.YawMax, Math.Abs(mid.BodyRate.Y) * 180 / Math.PI);
                row.RollMax = Math.Max(row.RollMax, Math.Abs(mid.BodyRate.Z) * 180 / Math.PI);
                row.Onto += -a.Z;
                row.AlongMax = Math.Max(row.AlongMax, along);
                row.Arrival += lens.ArrivalRate;
                ReadOnlySpan<LensDrop> drops = lens.Drops;
                fields++;
                if (drops.Length > 0) wetFields++;
                most = Math.Max(most, drops.Length);
                for (int i = 0; i < drops.Length; i++)
                {
                    LensDrop d = drops[i];
                    int c = ClassOf(d.Radius);
                    dropFields[c]++;
                    if (d.Sliding)
                    {
                        slid[c]++;
                        row.SlidingDropFields++;
                    }
                    if (!(d.Hold > 0)) continue;
                    airShare[c] += d.AirForce / d.Hold;
                    bodyShare[c] += d.BodyForce / d.Hold;
                    airMost[c] = Math.Max(airMost[c], d.AirForce / d.Hold);
                    bodyMost[c] = Math.Max(bodyMost[c], d.BodyForce / d.Hold);
                    driveMost[c] = Math.Max(driveMost[c], (d.AirForce + d.BodyForce) / d.Hold);
                }
                double covered = 0;
                for (int i = 0; i < drops.Length; i++)
                    if (drops[i].Radius >= CoverFrom) covered = Math.Max(covered, Cover(drops[i], gridX, gridY));
                if (covered >= 0.3) over30 += fieldSeconds;
                if (covered >= 0.5) over50 += fieldSeconds;
                if (covered > coverMost)
                {
                    coverMost = covered;
                    coverMostAt = mid.TimeS;
                }
                if (row.Fields < rowFields) continue;
                int n = drops.Length, big = -1;
                for (int i = 0; i < n; i++)
                {
                    radii[i] = drops[i].Radius;
                    if (big < 0 || drops[i].Volume > drops[big].Volume) big = i;
                }
                Array.Sort(radii, 0, n);
                string largest = big < 0 ? "     -      -     -"
                    : $"{drops[big].X * 1e3,6:F2} {drops[big].Y * 1e3,6:F2} {100 * Cover(drops[big], gridX, gridY),3:F0} %";
                Console.WriteLine($"  {mid.TimeS,6:F1} | {row.Speed / row.Fields,6:F1} {row.SpeedMax,5:F1} | {row.Tilt / row.Fields,4:F0} | {row.YawMax,4:F0} {row.RollMax,5:F0} | "
                    + $"{row.Onto / row.Fields,4:F1} {row.AlongMax,5:F1} | {row.Arrival / row.Fields,5:F2} | {lens.Arrived - arrived,7} {lens.Merged - merged,6} {lens.Shed - shed,4} | "
                    + $"{n,5} {(n > 0 ? radii[n / 2] * 1e3 : 0),4:F2} {(n > 0 ? radii[n - 1] * 1e3 : 0),5:F2} {lens.Water * 1e9,6:F2} | {row.SlidingDropFields,7} | {largest}");
                arrived = lens.Arrived;
                merged = lens.Merged;
                shed = lens.Shed;
                row = new Row();
            }
            Console.WriteLine($"  {records} step records equal the log's bit for bit; {fields:F0} fields, wet in {100 * wetFields / Math.Max(1, fields):F0} % of them; "
                + $"{lens.Arrived} drops arrived, {lens.Merged} merged, {lens.Shed} shed, {lens.Drops.Length} on the glass at the end (at most {most}), "
                + $"{lens.Water * 1e9:F2} mm3 on the glass of {lens.ArrivedWater * 1e9:F2} arrived");
            Console.WriteLine($"  a drop covered 30 % of the picture or more for {over30:F2} s, 50 % or more for {over50:F2} s (the share of the picture whose "
                + $"chief rays meet its patch, drops of {CoverFrom * 1e3:F0} mm and more); the most {100 * coverMost:F0} % at {coverMostAt:F2} s");
            Console.WriteLine("  the drops' forces against their adhesion, by patch radius (each drop each field; the share of the adhesion the air's drag and the"
                + " weight-and-frame force reached, mean and most; the most they reached together, taken as aligned):");
            Console.WriteLine("    patch radius    | drop-fields | sliding | air/hold mean  most | body/hold mean  most | both most");
            for (int c = 0; c < classes; c++)
            {
                if (dropFields[c] == 0) continue;
                Console.WriteLine($"    {ClassName(c),-15} | {dropFields[c],11} | {100.0 * slid[c] / dropFields[c],5:F1} % | {airShare[c] / dropFields[c],13:F3} {airMost[c],5:F2} | "
                    + $"{bodyShare[c] / dropFields[c],14:F3} {bodyMost[c],5:F2} | {driveMost[c],9:F2}");
            }
            return true;
        }
    }
}
