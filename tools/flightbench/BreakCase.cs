using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;

namespace Fpv450.FlightBench
{
    // w27-prop-damage (b), `--blade-break [seeds] [--seconds s]`: a blade of each rotor cut at the root, at half span and to a tip
    // chip, in the hover and in a 15 m/s cruise, at the pilot's setup in still air (BreakScenarios), on seeds 1..N (2 by default),
    // flown on for 5 s by SimPilot; each flight's line, then per cut and flight the flights that held, and rr's root break in the
    // hover as a table every 50 ms.
    internal static class BreakCase
    {
        public static bool Run(int seeds, double seconds)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Console.WriteLine($"  the pilot's setup ({GrindScenarios.Payload} kg, legs on, their rates), still air; blade 0 cut after a {BreakScenarios.HoverBefore} s hover "
                + $"or a {BreakScenarios.CruiseBefore} s run-up to {BreakScenarios.Cruise} m/s, flown on {seconds} s by SimPilot");
            var jobs = (from cruising in new[] { false, true } from cut in new[] { 0, 1, 2 } from corner in new[] { 0, 1, 2, 3 } from seed in Enumerable.Range(1, seeds)
                        select (cruising, cut, corner, seed: (ulong)seed)).ToArray();
            var results = new BreakScenarios.Result[jobs.Length];
            Parallel.For(0, jobs.Length, j => results[j] = BreakScenarios.Fly(spec, jobs[j].corner, jobs[j].cut, jobs[j].cruising, jobs[j].seed, seconds));
            foreach (BreakScenarios.Result r in results) Console.WriteLine("    " + r.Describe());
            Console.WriteLine();
            foreach (bool cruising in new[] { false, true })
                for (int cut = 0; cut < 3; cut++)
                {
                    var set = results.Where(r => r.Cruising == cruising && r.Cut == cut).ToArray();
                    Console.WriteLine((
                        $"  {BreakScenarios.CutNames[cut]}, {(cruising ? "cruise" : "hover")}: held {set.Count(r => r.Holds)} of {set.Length}; thrust {set.Average(r => r.ThrustShare):F3}, "
                        + $"pull {set.Min(r => r.Pull):F0}-{set.Max(r => r.PullPeak):F0} N; upset {set.Min(r => r.Upset):F1}-{set.Max(r => r.Upset):F1}°, drop {set.Max(r => r.Drop):F2} m max, "
                        + $"yaw {set.Max(r => r.YawPeak):F0}°/s max; gyro peak {set.Max(r => r.GyroPeak):F0}°/s; camera {set.Average(r => r.BandBefore):F2} -> {set.Average(r => r.Band):F2} m/s²; "
                        + $"arm load {set.Max(r => r.ArmLoad):F3} max, {set.Count(r => !double.IsNaN(r.BrokeAt))} arms broke; cmd {set.Average(r => r.Command):F2}, {set.Average(r => r.Saturated) * 100:F0} % full; "
                        + $"motor events {set.Min(r => r.MotorEvents)}-{set.Max(r => r.MotorEvents)}, dents upper {set.Min(r => r.DentUpper) * 1e6:F2}-{set.Max(r => r.DentUpper) * 1e6:F2} µm "
                        + $"(at {set.Min(r => r.PeakUpper):F0}-{set.Max(r => r.PeakUpper):F0} N), lower {set.Min(r => r.DentLower) * 1e6:F2}-{set.Max(r => r.DentLower) * 1e6:F2} µm "
                        + $"(at {set.Min(r => r.PeakLower):F0}-{set.Max(r => r.PeakLower):F0} N), drag {set.Min(r => r.BearingDrag):E1}-{set.Max(r => r.BearingDrag):E1} N·m, "
                        + $"fatigue spent {set.Max(r => Math.Max(r.SpentUpper, r.SpentLower)):E1} max"));
                }
            // The bearings' rated life (ISO 281, L10 = (C_r/P)³·10⁶ revolutions) at the design's loads, at the root break's rpm after the cut.
            double cr = spec.Internals[0].BearingDynamicRating, rpm = results.Where(r => r.Cut == 0 && !r.Cruising).Average(r => r.RpmAfter);
            foreach (double load in new[] { 700.0, 1600.0 })
            {
                double l10 = Math.Pow(cr / load, 3) * 1e6;
                Console.WriteLine($"  L10 at {load:F0} N (C_r {cr:F0} N): {l10:E3} revolutions, {l10 / rpm:F1} min at the root break's {rpm:F0} rpm");
            }
            Console.WriteLine("\n  rr's root break in the hover, seed 1, every 50 ms:");
            Console.WriteLine("        t    rpm   cmd   tilt°  height m  yaw°/s  rate°/s  gyro°/s  pull N  arm load  twist°   P roll  D roll  I roll");
            BreakScenarios.Fly(spec, 0, 0, false, 1, 2, (core, t) =>
            {
                int k = (int)Math.Round(t * 1000);
                if (k % 50 != 0) return;
                ref readonly FlightState s = ref core.State;
                DamagedRotor rotor = core.Propulsion.Rotor(0);
                double w = s.RotorSpeed[0], u = Math.Sqrt(rotor.UnbalanceP * rotor.UnbalanceP + rotor.UnbalanceQ * rotor.UnbalanceQ);
                double tilt = Math.Acos(Math.Max(-1, Math.Min(1, s.Attitude.Rotate(new Fpv450.Sim.Double3(0, 1, 0)).Y))) * 57.29577951308232;
                Console.WriteLine((
                    $"    {t,5:F2}  {w * 60 / (2 * Math.PI),5:F0}  {s.EscCommand[0],4:F2}  {tilt,5:F1}  {s.Position.Y,8:F2}  {s.BodyRate.Y * 57.29577951308232,6:F0}  {Math.Sqrt(s.BodyRate.X * s.BodyRate.X + s.BodyRate.Z * s.BodyRate.Z) * 57.29577951308232,7:F0}  "
                    + $"{core.Trace.GyroPeak,7:F0}  {u * w * w,6:F0}  {core.Trace.ArmLoad[0],8:F3}  {s.ArmTwist[0] * 57.29577951308232,6:F2}  {core.Controller.PTerm.Roll,7:F0}  {core.Controller.DTerm.Roll,6:F0}  {s.Fc.ITerm.Roll,6:F0}"));
            });
            Console.WriteLine($"  ({clock.Elapsed.TotalSeconds:F0} s)");
            return true;
        }

        public static bool Parse(string[] args, out int seeds, out double seconds)
        {
            seeds = 2;
            seconds = BreakScenarios.After;
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--seconds" && i + 1 < args.Length && double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) continue;
                if (int.TryParse(args[i], out seeds) && seeds > 0) continue;
                return false;
            }
            return true;
        }
    }
}
