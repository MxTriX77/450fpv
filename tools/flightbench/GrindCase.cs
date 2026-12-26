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

        // `--grind tip-in [seeds] [--seconds s] [--csv dir] [--no-groove]` (w27-pilot-flight 1.6d): fl's disc fed into dry soil and sod on a
        // stand with its rotor turning (GrindScenarios.TipIn), at the duties of sticks 0.2 and 0.4 and the hover's and at four feeds, on
        // the soil without its stones and, on seeds 1..N (3 by default), with them, for 3 s by default: its speed and current 10, 20 and
        // 40 mm deep, against w27_grinding.py's section 4, when it stops, and what the motor and the blades come to. The dirt track is
        // flown beside them (w27-pilot-flight 1.9b), and the stones fl met are counted by what they did: nicked its blades, broke the apex off
        // (the last station), broke a blade inboard of it, or were pushed aside. --no-groove flies model 130's carve, the known-wrong.
        public static bool TipIn(int seeds, double seconds, string csv, bool groove)
        {
            const int fl = GrindScenarios.TipCorner;
            DroneSpec spec = PoweredFlightCase.Drone();
            bool ok = true;
            if (csv != null) Directory.CreateDirectory(csv);
            Console.WriteLine($"  the pilot's drone tipped over its front left arm on a stand, fl's disc upright and fed {GrindScenarios.TipDepth * 1e3:F0} mm into the ground"
                + (groove ? "" : ", its groove not kept (model 130)"));
            foreach (string ground in new[] { "dry_crust", "meadow_sod", "dirt_track" })
                foreach (double command in new[] { GrindScenarios.Command(0.2), GrindScenarios.Command(0.4), GrindScenarios.HoverDuty })
                    foreach (double feed in new[] { 0.025, 0.1, 0.3, 1.0 })
                    {
                        var runs = new GrindScenarios.Run[seeds + 1];
                        var met = new (int Nicked, int Apex, int Inboard, int Aside)[seeds + 1];
                        Parallel.For(0, seeds + 1, n => runs[n] = GrindScenarios.TipIn(spec, ground, command, feed, (ulong)Math.Max(n, 1), seconds, n > 0,
                            s => s.Contacts.Groove = groove, (core, s, t) =>
                            {
                                core.Strikes.Record ??= new System.Collections.Generic.List<Fpv450.Sim.Contact.PropStrikes.PassRecord>();
                                foreach (Fpv450.Sim.Contact.PropStrikes.PassRecord p in core.Strikes.Record)
                                {
                                    if (!p.Stone || p.Corner != fl) continue;
                                    if (p.Mode == StrikeMode.Crush) met[n].Nicked++;
                                    else if (p.Mode != StrikeMode.Break) met[n].Aside++;
                                    else if (p.Station == spec.Blade.Stations.Length - 1) met[n].Apex++;
                                    else met[n].Inboard++;
                                }
                                core.Strikes.Record.Clear();
                            }));
                        Console.WriteLine($"\n  {ground}, a duty of {command:F3}, fed at {feed:F3} m/s:");
                        for (int n = 0; n <= seeds; n++)
                        {
                            GrindScenarios.Run r = runs[n];
                            string At(double mm)
                            {
                                GrindScenarios.Sample x = r.Samples.Find(q => q.Time * feed * 1000 >= mm);
                                return x.Corners == null ? "-" : $"{x.Corners[fl].Rpm:F0} rpm {x.Corners[fl].Amps:F1} A";
                            }
                            GrindScenarios.Sample still = r.Samples.Find(q => q.Corners[fl].Rpm < 100);
                            GrindScenarios.Corner end = r.Samples[r.Samples.Count - 1].Corners[fl];
                            string When(double t) => double.IsNaN(t) ? "never" : $"{t:F2} s";
                            Console.WriteLine($"    {(n == 0 ? "no stones" : "seed " + n)}: at 10 / 20 / 40 mm {At(10)} / {At(20)} / {At(40)}; {(still.Corners == null ? "turns on" : $"stops at {still.Time:F2} s")}, "
                                + $"{end.Rpm:F0} rpm {end.Amps:F1} A at the end; {r.Strikes[fl]} strikes ({r.Work[fl]:F0} J), {r.Jams[fl]} jams; first break {When(r.FirstBreak[fl])}, blades {end.Tip0:F0} / {end.Tip1:F0} / {end.Tip2:F0} mm, "
                                + $"{end.Mass0 + end.Mass1 + end.Mass2:F3} g; stones {met[n].Nicked} nicked, {met[n].Apex} apex, {met[n].Inboard} broke, {met[n].Aside} aside; windings {r.PeakWinding[fl]:F0} °C, packed {When(r.PackedAt[fl])}, short {When(r.ShortAt[fl])}, failed {When(r.FailAt[fl])}");
                            ok &= r.Tunnels == 0;
                            if (csv != null)
                                File.WriteAllText(Path.Combine(csv, FormattableString.Invariant($"tip-in-{ground}-{command:F3}-{feed:F3}-{(n == 0 ? "no-stones" : "seed" + n)}.csv")), r.Csv());
                        }
                    }
            return ok;
        }

        public static bool Parse(string[] args, out int seeds, out double seconds, out string csv, double defaultSeconds = 30)
        {
            seeds = 3;
            seconds = defaultSeconds;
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
