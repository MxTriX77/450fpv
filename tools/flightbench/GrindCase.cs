using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;

namespace Fpv450.FlightBench
{
    // w27-prop-damage (a), `--grind [seeds] [--seconds s] [--csv dir]`: the drone at the pilot's setup rolled onto its left side on
    // asphalt, dry soil, sod and grass, the throttle stick held at 0.2, 0.4 and 0.6 (GrindScenarios), on seeds 1..N (3 by default) for
    // 30 s; each run's summary and events, seed 1's grinding corner as a table every 0.5 s, and the rates over the seeds (how many
    // runs a motor failed in, a blade broke in, a blade wore in). --csv writes every run's 10 ms rows, every corner, to dir.
    // `--grind-one <surface> <stick> <seed> [seconds]` flies one run and prints its 10 ms rows for every corner that ground.
    internal static class GrindCase
    {
        public static bool Run(int seeds, double seconds, string csv)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool ok = true;
            Console.WriteLine($"  the pilot's setup ({GrindScenarios.Payload} kg, legs on, their rates and curve), rolled {GrindScenarios.Roll}° onto its left side, "
                + $"settled {GrindScenarios.SettleSeconds} s disarmed, armed {GrindScenarios.ArmSeconds} s at zero throttle, then the stick held {seconds} s");
            if (csv != null) Directory.CreateDirectory(csv);
            foreach (string ground in GrindScenarios.Grounds)
                foreach (double stick in GrindScenarios.Sticks)
                {
                    var runs = new GrindScenarios.Run[seeds];
                    Parallel.For(0, seeds, n => runs[n] = GrindScenarios.Grind(spec, ground, stick, (ulong)(n + 1), seconds));
                    Console.WriteLine($"\n  {ground}, stick {stick:F1} ({GrindScenarios.CurvePower(stick) * 100:F0} % of the range):");
                    foreach (GrindScenarios.Run r in runs)
                    {
                        Console.WriteLine("    " + r.Summary());
                        foreach ((double t, string what) in r.Events.Take(40)) Console.WriteLine($"      {t,7:F3} s  {what}");
                        if (r.Events.Count > 40) Console.WriteLine($"      ... {r.Events.Count - 40} more events");
                        ok &= r.Tunnels == 0;
                        if (csv != null)
                            File.WriteAllText(Path.Combine(csv, FormattableString.Invariant($"grind-{ground}-{stick:F1}-seed{r.Seed}.csv")), r.Csv());
                    }
                    GrindScenarios.Run first = runs[0];
                    for (int c = 0; c < 4; c++)
                        if ((first.Grinding & (1 << c)) != 0) Console.Write(first.Table(c, 0.5));
                    int failed = runs.Count(r => r.Failed > 0), broke = runs.Count(r => r.Breaks.Sum() > 0), worn = runs.Count(r => r.Worn.Sum() > 0);
                    int ground1 = runs.Count(r => r.Grinding != 0);
                    Console.WriteLine($"    over {seeds} seeds: a prop in the ground on {ground1}, a blade worn on {worn}, broken on {broke}, a motor failed on {failed} "
                        + $"(motors failed {string.Join(" / ", runs.Select(r => r.Failed))})");
                }
            Console.WriteLine($"\n  {GrindScenarios.Grounds.Length * GrindScenarios.Sticks.Length * seeds} runs in {clock.Elapsed.TotalSeconds:F0} s: {(ok ? "PASS" : "FAIL")} (no tunnel; GrindTests asserts the physics)");
            return ok;
        }

        public static bool One(string ground, double stick, ulong seed, double seconds, Fpv450.Sim.Wind.RainLevel rain = Fpv450.Sim.Wind.RainLevel.Sunny)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            GrindScenarios.Run r = GrindScenarios.Grind(spec, ground, stick, seed, seconds, rain);
            Console.WriteLine("  " + r.Summary());
            foreach ((double t, string what) in r.Events) Console.WriteLine($"    {t,7:F3} s  {what}");
            for (int c = 0; c < 4; c++)
                if ((r.Grinding & (1 << c)) != 0) Console.Write(r.Table(c, 0.01));
            return r.Tunnels == 0;
        }

        public static bool Parse(string[] args, out int seeds, out double seconds, out string csv)
        {
            seeds = 3;
            seconds = 30;
            csv = null;
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--seconds" && i + 1 < args.Length && double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) continue;
                if (args[i] == "--csv" && i + 1 < args.Length)
                {
                    csv = args[++i];
                    continue;
                }
                if (int.TryParse(args[i], out seeds) && seeds >= 1) continue;
                return false;
            }
            return true;
        }
    }
}
