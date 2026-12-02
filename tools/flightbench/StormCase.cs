using System;
using System.Collections.Generic;
using Fpv450.Sim;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;

namespace Fpv450.FlightBench
{
    // The Severe thunderstorm's wind against the pilot's bounds and the published records (w23-storm-and-rain 1.2, design 2,
    // D-146). `--storm [seeds]` prints, for Calm, Windy and Severe:
    // - the storm's history over `seeds` flights' horizons (200 by default), each with its own drawn strength and bearing:
    //   the mean and the largest rise over the chosen wind (the pilot's 3 and 7 m/s), the lulls, the spells an hour and
    //   their holds, the turn from burst to burst, and each 10 min window's largest slow speed over its mean (the records'
    //   1.575); the level's own wind without the storm is the known-wrong and must fail the mean;
    // - a 10 min hover at the 35 m reference height in the storm, held by the closed-loop pilot (SimPilot), the wind at the
    //   body sampled every step: its mean against the history's, its largest 1 s, 3 s and 30 s means, the gust factors G
    //   (1 s over the largest 30 s mean) and G10 (1 s over the 10 min mean) against the records' 1.20 and 1.89, its least
    //   30 s mean, and how far the 30 s mean bearing swings;
    // - a 60 s forward pass at 10 m/s over the ground in the storm.
    // PASS needs the bounds met, the known-wrong failed and every flight held.
    internal static class StormCase
    {
        const ulong Seed = 0x450F;
        const double Height = 35, HoverSeconds = 600, PassSeconds = 60, PassSpeed = 10;
        const double RecordG = 1.20, RecordG10 = 1.89, RecordSlow = 1.575; // published: Solari et al. 2015 (design 2.1)
        static readonly WindLevel[] Levels = { WindLevel.Calm, WindLevel.Windy, WindLevel.Severe };
        static bool _ok;

        static void Row(string name, bool pass, string detail, bool knownWrong = false)
        {
            bool good = knownWrong ? !pass : pass;
            _ok &= good;
            string verdict = knownWrong ? (pass ? "PASSES: the bound cannot tell it from the storm (FAIL)" : "fails, as it must") : pass ? "PASS" : "FAIL";
            Console.WriteLine($"  {name}: {detail}: {verdict}");
        }

        internal static bool Run(int seeds)
        {
            _ok = true;
            DroneSpec spec = PoweredFlightCase.Drone();
            Console.WriteLine($"the storm's history, {seeds} flights a level over the field's horizon (design 2.3):");
            foreach (WindLevel level in Levels) History(level, seeds);
            Console.WriteLine($"a hover at {Height:F0} m in the Severe thunderstorm, {HoverSeconds:F0} s, the wind at the body every step (design 2.1 and 2.2):");
            foreach (WindLevel level in Levels) Fly(spec, level, HoverSeconds, 0);
            Console.WriteLine($"a forward pass at {PassSpeed:F0} m/s over the ground at {Height:F0} m in the Severe thunderstorm, {PassSeconds:F0} s:");
            foreach (WindLevel level in Levels) Fly(spec, level, PassSeconds, PassSpeed);
            Console.WriteLine(_ok ? "storm: PASS" : "storm: FAIL");
            return _ok;
        }

        // The storm's history over the seeds' horizons at a level, against the pilot's bounds.
        static void History(WindLevel level, int seeds)
        {
            double rise = 0, plainRise = 0, top = 0, leastShare = double.PositiveInfinity, count = 0;
            double burstHold = 0, restHold = 0, hours = 0;
            int bursts = 0, halves = 0, lulls = 0;
            var turns = new List<double>();
            var windows = new List<double>();
            for (ulong seed = 1; seed <= (ulong)seeds; seed++)
            {
                var field = new WindField(WindSetup.Of(level), new FlightRandom(seed), null, new StormPreset());
                var plain = new WindField(WindSetup.Of(level), new FlightRandom(seed));
                StormWind storm = field.Storm;
                int n = storm.Seconds;
                double u = field.MeanSpeed;
                for (int i = 0; i < n; i++)
                {
                    double s = field.StrengthAt(i);
                    rise += s - u;
                    plainRise += plain.StrengthAt(i) - plain.MeanSpeed;
                    top = Math.Max(top, s - u);
                    leastShare = Math.Min(leastShare, s / storm.Top);
                    count++;
                }
                for (int a = 0; a + 600 <= n; a += 600)
                {
                    double sum = 0, most = 0;
                    for (int i = a; i < a + 600; i++)
                    {
                        double s = field.StrengthAt(i);
                        sum += s;
                        most = Math.Max(most, s);
                    }
                    windows.Add(most / (sum / 600));
                }
                double last = double.NaN;
                foreach (StormSpell spell in storm.Spells)
                {
                    if (spell.Kind == StormKind.Burst)
                    {
                        bursts++;
                        burstHold += spell.Hold;
                        if (!double.IsNaN(last)) turns.Add(Math.Abs(spell.TurnDeg - last));
                        last = spell.TurnDeg;
                        continue;
                    }
                    if (spell.Kind == StormKind.Half) halves++;
                    else lulls++;
                    restHold += spell.Hold;
                }
                hours += (n - 1) / 3600.0;
            }
            rise /= count;
            plainRise /= count;
            turns.Sort();
            windows.Sort();
            double tolerance = Math.Max(0.15, 2 / Math.Sqrt(seeds)), median = turns[turns.Count / 2];
            Console.WriteLine($" {level}: {bursts / hours:F1} bursts an hour held {burstHold / bursts:F0} s, {halves / hours:F1} half-strength spells and {lulls / hours:F1} lulls "
                + $"held {restHold / (halves + lulls):F0} s; each 10 min window's largest slow speed over its mean: median {windows[windows.Count / 2]:F2}, "
                + $"p10 {windows[windows.Count / 10]:F2}, p90 {windows[windows.Count * 9 / 10]:F2} (the records' {RecordSlow})");
            Row("the mean over the chosen wind", Math.Abs(rise - 3) <= tolerance, $"{rise:F3} m/s (the pilot's 3, within {tolerance:F2})");
            Row("the strongest burst over the chosen wind", top <= 7 + 1e-9 && top > 6.5, $"{top:F3} m/s (the pilot's 7)");
            Row("the lulls", leastShare < 0.05, $"down to {leastShare:F3} of the top");
            Row("the turn from burst to burst", median >= 15 && median <= 40 && turns[turns.Count - 1] <= 90,
                $"median {median:F0} deg, p90 {turns[turns.Count * 9 / 10]:F0}, most {turns[turns.Count - 1]:F0} (the records' 10-60, 0-90 for 90 %)");
            Row("known-wrong, the level's own wind", Math.Abs(plainRise - 3) <= tolerance, $"{plainRise:F3} m/s over itself", true);
        }

        // A flight at the reference height in the storm, held by the closed-loop pilot: a hover (speed 0) or a pass north at a
        // ground speed; the wind at the body from each step's record.
        static void Fly(DroneSpec spec, WindLevel level, double seconds, double speed)
        {
            FlightSetup setup = CrosswindScenario.Setup(spec, WindSetup.Of(level), Seed);
            setup.StartPosition = new Double3(0, Height, 0);
            setup.Rain = RainLevel.SevereThunderstorm;
            setup.CameraPosition = spec.CameraPosition;
            var core = new FlightCore(setup);
            CrosswindScenario.Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition) { PositionIntegral = 0.1 };
            if (speed > 0)
            {
                pilot.HoldVelocity = true;
                pilot.TargetVelocity = new Double3(0, 0, speed);
            }
            int steps = (int)(seconds * 1000);
            var wx = new double[steps + 1];
            var wz = new double[steps + 1];
            var ws = new double[steps + 1];
            double farthest = 0, heightError = 0, airspeed = 0, tilt = 0;
            for (int k = 0; k < steps; k++)
            {
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                Double3 w = core.Trace.Wind;
                // Prefix sums of the wind's horizontal components and of its speed.
                wx[k + 1] = wx[k] + w.X;
                wz[k + 1] = wz[k] + w.Z;
                ws[k + 1] = ws[k] + Math.Sqrt(w.X * w.X + w.Z * w.Z);
                ref readonly FlightState s = ref core.State;
                double ex = s.Position.X - setup.StartPosition.X, ez = s.Position.Z - setup.StartPosition.Z;
                farthest = Math.Max(farthest, Math.Sqrt(ex * ex + ez * ez));
                heightError = Math.Max(heightError, Math.Abs(s.Position.Y - Height));
                airspeed += (s.Velocity - w).Length();
                Double3 up = s.Attitude.Rotate(new Double3(0, 1, 0));
                tilt = Math.Max(tilt, Math.Atan2(Math.Sqrt(up.X * up.X + up.Z * up.Z), up.Y) * 180 / Math.PI);
            }
            WindField field = core.Wind;
            StormWind storm = field.Storm;
            int whole = (int)seconds;
            double slowMean = 0, slowMost = 0, slowLeast = double.PositiveInfinity;
            for (int i = 0; i <= whole; i++)
            {
                double s = field.StrengthAt(i);
                slowMean += s;
                slowMost = Math.Max(slowMost, s);
                slowLeast = Math.Min(slowLeast, s);
            }
            slowMean /= whole + 1;
            double mean = ws[steps] / steps;
            string name = $" {level}, chosen {field.MeanSpeed:F2} m/s from {field.FromDeg:F0} deg (the storm's top {storm.Top:F2}, mean {storm.Mean:F2})";
            if (speed > 0)
            {
                Row(name, !core.State.Crashed && heightError < 10,
                    $"the wind at the body {mean:F2} m/s on average, the airspeed {airspeed / steps:F1} m/s, the tilt up to {tilt:F0} deg, the height within {heightError:F1} m");
                return;
            }
            double most1 = Most(ws, 1000, out _), most3 = Most(ws, 3000, out _), most30 = Most(ws, 30000, out double least30);
            // The 30 s mean wind's bearing (the compass bearing it blows from), its swing over the flight.
            double fromLo = double.PositiveInfinity, fromHi = double.NegativeInfinity, lastFrom = double.NaN, turned = 0;
            for (int a = 0; a + 30000 <= steps; a += 30000)
            {
                double from = Math.Atan2(-(wx[a + 30000] - wx[a]), -(wz[a + 30000] - wz[a])) * 180 / Math.PI;
                if (!double.IsNaN(lastFrom))
                {
                    double d = from - lastFrom;
                    while (d > 180) d -= 360;
                    while (d < -180) d += 360;
                    turned += d;
                }
                lastFrom = from;
                fromLo = Math.Min(fromLo, turned);
                fromHi = Math.Max(fromHi, turned);
            }
            double g = most1 / most30, g10 = most1 / mean;
            Console.WriteLine($"{name}: the storm's slow speed over these {whole} s: mean {slowMean:F2}, {slowLeast:F2} to {slowMost:F2} m/s; at the body: mean {mean:F2}, "
                + $"largest 1 s {most1:F2}, 3 s {most3:F2}, 30 s {most30:F2}, least 30 s {least30:F2} m/s; G10 {g10:F2} (the records' {RecordG10}, cov 0.21); "
                + $"the 30 s mean bearing swings {fromHi - fromLo:F0} deg; the hover within {farthest:F1} m and {heightError:F1} m of height, tilt up to {tilt:F0} deg");
            Row("  the mean at the body is the storm's slow mean", Math.Abs(mean - slowMean) <= 0.15 * slowMean, $"{mean:F2} against {slowMean:F2} m/s");
            Row("  the largest 30 s mean follows the storm's burst", most30 <= 1.5 * slowMost && most30 >= 0.75 * slowMost,
                $"{most30:F2} against {slowMost:F2} m/s (the bound is on the storm's slow speed, {storm.Top:F2}; the field's turbulence rides on it)");
            Row("  G, the largest 1 s over the largest 30 s mean", g >= 1.0 && g <= 1.6, $"{g:F2} (the records' {RecordG}, cov 0.08)");
            Row("  the hover holds", !core.State.Crashed && heightError < 10, $"crashed {core.State.Crashed}");
        }

        // The largest and the least running mean over `window` steps of a prefix sum.
        static double Most(double[] prefix, int window, out double least)
        {
            double most = 0;
            least = double.PositiveInfinity;
            for (int a = 0; a + window < prefix.Length; a++)
            {
                double m = (prefix[a + window] - prefix[a]) / window;
                if (m > most) most = m;
                if (m < least) least = m;
            }
            return most;
        }
    }
}
