using System;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;

namespace Fpv450.FlightBench
{
    // w27-prop-damage (c), `--strike-rates [seeds]`: the strikes a pilot expects to break a blade (a masonry wall, an 80 mm steel
    // pole, a 30 mm timber branch, dry ground at a 20° descent) flown at 3, 6 and 10 m/s at the pilot's setup (BreakScenarios.Strike)
    // on seeds 1..N (5 by default); each flight's line and per target and speed how often a blade broke and how often it flew on.
    internal static class StrikeRateCase
    {
        // `--strike-one <wall|pole|branch|ground> <speed> <seed>`: one flight, its events from the touch and its state every 10 ms.
        public static bool One(string target, double speed, ulong seed)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            var t = (BreakScenarios.Target)Enum.Parse(typeof(BreakScenarios.Target), target, true);
            System.Collections.Generic.List<Fpv450.Sim.Contact.PropStrikes.PassRecord> passes = null;
            BreakScenarios.StrikeResult r = BreakScenarios.Strike(spec, t, speed, seed, 3, (core, since) =>
            {
                if (passes == null && core.Strikes != null) core.Strikes.Record = passes = new System.Collections.Generic.List<Fpv450.Sim.Contact.PropStrikes.PassRecord>();
                if (double.IsNaN(since) || since > 0.6) return;
                for (int i = 0; i < core.Events.Count; i++)
                {
                    FlightEvent e = core.Events[i];
                    if (e.Kind == EventKind.ContactBroken || e.Kind == EventKind.MixerSaturation) continue;
                    string part = e.Part != FlightEvent.NoPart && e.Part < spec.Parts.Length ? spec.Parts[e.Part].Name : "-";
                    Console.WriteLine($"      {since:F3} {e.Kind} idx {e.Index} {part} A {e.A:G4} B {e.B:G4} C {e.C:G4}");
                }
                int k = (int)Math.Round(since * 1000);
                if (k % 10 == 0)
                {
                    ref readonly FlightState s = ref core.State;
                    Console.WriteLine($"    {since:F2} s: z {s.Position.Z:F3} y {s.Position.Y:F3} v {s.Velocity.Z:F2}/{s.Velocity.Y:F2} rate {s.BodyRate.Length() * 57.3:F0}°/s, rpm "
                        + $"{s.RotorSpeed[0] * 9.549:F0} {s.RotorSpeed[1] * 9.549:F0} {s.RotorSpeed[2] * 9.549:F0} {s.RotorSpeed[3] * 9.549:F0}");
                }
            });
            Console.WriteLine("    " + r.Describe());
            if (passes != null)
                foreach (var p in passes.Take(16)) Console.WriteLine("      pass " + StrikeScenarios.Line(p));
            return true;
        }

        public static bool Run(int seeds)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var jobs = (from t in Enum.GetValues(typeof(BreakScenarios.Target)).Cast<BreakScenarios.Target>() from v in BreakScenarios.StrikeSpeeds
                        from n in Enumerable.Range(1, seeds) select (t, v, seed: (ulong)n)).ToArray();
            var results = new BreakScenarios.StrikeResult[jobs.Length];
            Parallel.For(0, jobs.Length, j => results[j] = BreakScenarios.Strike(spec, jobs[j].t, jobs[j].v, jobs[j].seed));
            foreach (BreakScenarios.StrikeResult r in results) Console.WriteLine("    " + r.Describe());
            Console.WriteLine();
            bool ok = true;
            foreach (var g in results.GroupBy(r => (r.Target, r.Speed)))
            {
                var set = g.ToArray();
                ok &= set.All(r => r.Tunnels == 0);
                Console.WriteLine($"  {BreakScenarios.TargetNames[(int)g.Key.Target]} at {g.Key.Speed:F0} m/s: a blade broke on {set.Count(r => r.Breaks > 0)} of {set.Length}, "
                    + $"shortened on {set.Count(r => r.Shortened > 0)}, a prop lost on {set.Count(r => r.PropsLost > 0)}; flew on after {set.Count(r => r.Flies)}; "
                    + $"{set.Average(r => r.Lost):F2} g lost on average, the shortest blade {set.Min(r => r.Shortest):F0} mm; tunnels {set.Sum(r => r.Tunnels)}");
            }
            Console.WriteLine($"  ({clock.Elapsed.TotalSeconds:F0} s)");
            return ok;
        }
    }
}
