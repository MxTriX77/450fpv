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
    // lens held and why: the air at the lens, the rain arriving, the drops by size, and each size's forces against its adhesion.
    // `--lens` flies the repository's drone over the floor with the simulated pilot (SimPilot), its nose into the wind: a hover,
    // four airspeeds, and 14 m/s with sharp yaws and with sharp rolls, in Rain with the Windy wind and in Severe rain with the
    // Severe wind (the storm's rate; its own wind is task 1.2's). Each flight has RainSeconds of rain; then the rain stops (the
    // same water set on a lens with no rain, the flight going on) for DrySeconds. A row is the lens over the rain's last
    // MeasuredSeconds, and what was left after the stop.
    internal static class LensCase
    {
        const double RainSeconds = 60, MeasuredSeconds = 45, DrySeconds = 60, Height = 30, LegSeconds = 1.5;

        // What the simulated pilot flies.
        enum Flown { Hover, Forward, Yaws, Rolls }

        public static bool Run()
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            Console.WriteLine($"  each flight: {RainSeconds:F0} s of rain, nose into the wind at {Height:F0} m, then {DrySeconds:F0} s with the rain stopped; the lens over the rain's last "
                + $"{MeasuredSeconds:F0} s: the air onto the glass and along it (mean, m/s), the tilt (mean, deg), the rain arriving by the law (drops/s), the drops on "
                + "the glass (mean, most), the share of the time wet, the water on it (mean, mm3); the whole rain's drops struck, shed and dried, and its water's "
                + "shares splashed, past the edge (a lamella or a drop), evaporated; after the stop: the drops and the water left at 10, 30 and 60 s, the time "
                + "to half the drops and to the last one (- : some still there)");
            Console.WriteLine("  rain mm/h | flight            | onto along tilt | arr/s | drops most  wet | water | struck shed dried | splash edge evap | "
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

        // One flight and its row.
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
            var lens = new LensWater(spec, setup.Mass, rate, setup.Seed);
            LensWater after = null;

            long rainSteps = (long)(RainSeconds * 1000), steps = rainSteps + (long)(DrySeconds * 1000), lastField = -1;
            long measuredFrom = (long)((RainSeconds - MeasuredSeconds) * 1000), legSteps = (long)(LegSeconds * 1000);
            int fields = 0, wet = 0, most = 0, stopped = 0, halfAt = -1, lastAt = -1;
            double onto = 0, along = 0, tilt = 0, arrival = 0, drops = 0, water = 0;
            var left = new int[3];
            var leftWater = new double[3];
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
                    lens.Advance(poses);
                    if (k < measuredFrom) continue;
                    Double3 a = pose.AirVelocityAtCamera, up = pose.Attitude.Rotate(new Double3(0, 1, 0));
                    int n = lens.Drops.Length;
                    fields++;
                    onto += -a.Z;
                    along += Math.Sqrt(a.X * a.X + a.Y * a.Y);
                    tilt += Math.Acos(Math.Max(-1, Math.Min(1, up.Y))) * 180 / Math.PI;
                    arrival += lens.ArrivalRate;
                    drops += n;
                    water += lens.Water;
                    most = Math.Max(most, n);
                    if (n > 0) wet++;
                    continue;
                }

                // The rain has stopped: the water as it lies, on a lens with no rain.
                if (after == null)
                {
                    after = new LensWater(spec, setup.Mass, 0, setup.Seed);
                    ReadOnlySpan<LensDrop> lying = lens.Drops;
                    double clear = lens.ClearRadius;
                    for (int i = 0; i < lying.Length; i++)
                        if (lying[i].X * lying[i].X + lying[i].Y * lying[i].Y < clear * clear) after.Place(lying[i].X, lying[i].Y, lying[i].Volume);
                    stopped = after.Drops.Length;
                }
                after.Advance(poses);
                int gone = (int)(k - rainSteps) / 1000;
                int count = after.Drops.Length;
                if (halfAt < 0 && 2 * count <= stopped) halfAt = gone;
                if (lastAt < 0 && count == 0) lastAt = gone;
                for (int m = 0; m < 3; m++)
                    if (k - rainSteps < Marks[m] * 1000)
                    {
                        left[m] = count;
                        leftWater[m] = after.Water;
                    }
            }

            double arrivedWater = Math.Max(lens.ArrivedWater, 1e-30);
            string name = flown == Flown.Hover ? "hover" : flown == Flown.Forward ? $"{airspeed:F0} m/s" : flown == Flown.Yaws ? $"{airspeed:F0} m/s, yaws" : $"{airspeed:F0} m/s, rolls";
            int f = Math.Max(fields, 1);
            Console.WriteLine($"  {rain,-10} {rate,4:F1} | {name,-17} | {onto / f,4:F1} {along / f,5:F1} {tilt / f,4:F0} | {arrival / f,5:F2} | {drops / f,5:F1} {most,4} {100.0 * wet / f,3:F0} % | "
                + $"{water / f * 1e9,5:F2} | {lens.Arrived,6} {lens.Shed,4} {lens.Dried,5} | {100 * lens.SplashedWater / arrivedWater,4:F0} % {100 * lens.ShedWater / arrivedWater,3:F0} % "
                + $"{100 * lens.EvaporatedWater / arrivedWater,3:F0} % | {left[0],3} ({leftWater[0] * 1e9,5:F2})  {left[1],3} ({leftWater[1] * 1e9,5:F2})  {left[2],3} ({leftWater[2] * 1e9,5:F2}) | "
                + $"{(halfAt < 0 ? "-" : halfAt.ToString()),4} {(lastAt < 0 ? "-" : lastAt.ToString()),6}");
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
            var lens = new LensWater(spec, setup.Mass, signals.RainRateMmPerHour, setup.Seed);
            Console.WriteLine($"  model {h.ModelVersion}, world '{h.WorldId}', {setup.Wind.Level} wind, {setup.Rain} at {signals.RainRateMmPerHour:F1} mm/h");
            Console.WriteLine("  rows of " + every.ToString("F0") + " s: the flight's speed (mean, max, m/s), tilt (mean, deg), the fastest yaw and roll (deg/s), the air onto the"
                + " glass (mean) and along it (max, m/s); the rain arriving by the law (drops/s); the drops arrived, merged and shed in the row;"
                + " on the glass at its end: drops, their median and largest patch radius (mm), the water (mm3); drop-fields sliding");
            Console.WriteLine("       t |  speed   max | tilt |  yaw  roll | onto along | arr/s | arrived merged shed | drops  r50  rmax  water | sliding");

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
                if (row.Fields < rowFields) continue;
                int n = drops.Length;
                for (int i = 0; i < n; i++) radii[i] = drops[i].Radius;
                Array.Sort(radii, 0, n);
                Console.WriteLine($"  {mid.TimeS,6:F1} | {row.Speed / row.Fields,6:F1} {row.SpeedMax,5:F1} | {row.Tilt / row.Fields,4:F0} | {row.YawMax,4:F0} {row.RollMax,5:F0} | "
                    + $"{row.Onto / row.Fields,4:F1} {row.AlongMax,5:F1} | {row.Arrival / row.Fields,5:F2} | {lens.Arrived - arrived,7} {lens.Merged - merged,6} {lens.Shed - shed,4} | "
                    + $"{n,5} {(n > 0 ? radii[n / 2] * 1e3 : 0),4:F2} {(n > 0 ? radii[n - 1] * 1e3 : 0),5:F2} {lens.Water * 1e9,6:F2} | {row.SlidingDropFields,7}");
                arrived = lens.Arrived;
                merged = lens.Merged;
                shed = lens.Shed;
                row = new Row();
            }
            Console.WriteLine($"  {records} step records equal the log's bit for bit; {fields:F0} fields, wet in {100 * wetFields / Math.Max(1, fields):F0} % of them; "
                + $"{lens.Arrived} drops arrived, {lens.Merged} merged, {lens.Shed} shed, {lens.Drops.Length} on the glass at the end (at most {most}), "
                + $"{lens.Water * 1e9:F2} mm3 on the glass of {lens.ArrivedWater * 1e9:F2} arrived");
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
