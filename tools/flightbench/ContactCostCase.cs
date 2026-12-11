using System;
using System.Diagnostics;
using Fpv450.Replay;
using Fpv450.Sim;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // The contact step's remedy's cost (w26-contact-step 1.15, D-163): steps that touch, timed as shipped (the phase timer on), in
    // two scenes, armed at ArmAt with the sticks at rest for the whole flight, so every step touches:
    // - the floor: drone.json's nominal drone (1 kg) on its four tips in dry meadow sod (the tips in the soil, the series solve),
    //   still air, no line, nothing else near: the contact's own share of a step;
    // - the heavy case's start (HeavyFlight: hunter-09's legs-on start point, 1.5 kg, the legs on, Severe wind, Severe rain, the line
    //   on): standing in the spawn's grass, the stems on the legs, the idling props, the line laid behind.
    // Each candidate on a fresh core of the same seed: model 118's one pass (the baseline), four passes (candidate a) and one pass
    // with the half-step damper (candidate b), flown in turn, `rounds` times, each after a second untimed. Printed for each: the
    // contact phase (StepPhase.Forces: ContactModel.Forces, and with the passes the rigid body's passes and the depths between
    // them) and the whole step, mean and p99, their ratios to the baseline on the same run, and both p99s on the floor phone against
    // PLT-04's 300 µs for the whole step (D-130: Geekbench 6 single-core, the iPhone 11's about 1,750 against this laptop's
    // 2,100–2,150, published; ×1.200–1.229, derived).
    internal static class ContactCostCase
    {
        const double ArmAt = 0.2, Warm = 1, ToolsP99 = 300, PhoneScore = 1750, LaptopLo = 2100, LaptopHi = 2150;

        static readonly string[] Names = { "model 118, one pass (baseline)", "candidate (a), four passes", "candidate (b), half-step damper" };

        sealed class Timed
        {
            public readonly PhaseTimes Phases = new PhaseTimes();
            public long[] Ticks;
            public int Count, Touching;
            public long Allocated;
            public ulong Hash;
            public bool Same = true;
        }

        public static bool Run(double seconds, int rounds)
        {
            Console.WriteLine($"contact-cost: each candidate {seconds:F0} s timed after {Warm:F0} s, armed at {ArmAt:F1} s with the sticks at rest, {rounds} rounds in turn; "
                + Power.Describe());
            DroneSpec spec = PoweredFlightCase.Drone();
            FlightWorld floor = SoilScenarios.Floor("meadow_sod");
            bool ok = Scene("the floor: the nominal drone (1 kg) on its four tips in dry meadow sod, still air, no line", seconds, rounds,
                () => new FlightCore(SoilScenarios.Setup(spec, floor, new Double3(0, SoilScenarios.Standing(spec), 0))));
            MapWorld map = MapWorld.Load(RangeScenarios.Root, HeavyFlight.Map);
            ok &= Scene($"the heavy case's start: {HeavyFlight.Map}'s legs-on start point, {HeavyFlight.Payload:F1} kg, legs on, Severe wind, Severe rain, the line on, "
                + "standing in the spawn's grass", seconds, rounds, () => new FlightCore(new HeavyFlight(spec, map).Setup));
            Console.WriteLine(ok ? "contact-cost: PASS (every timed step touched, nothing allocated, each candidate's rounds the same bits)"
                : "contact-cost: FAIL (a timed step did not touch, a step allocated, or a candidate's rounds differ)");
            return ok;
        }

        static bool Scene(string name, double seconds, int rounds, Func<FlightCore> build)
        {
            Console.WriteLine($"## {name}");
            int steps = (int)(seconds / FlightCore.Dt + 0.5);
            var runs = new Timed[3];
            for (int c = 0; c < 3; c++) runs[c] = new Timed { Ticks = new long[steps * rounds] };
            for (int r = 0; r < rounds; r++)
                for (int k = 0; k < 3; k++)
                {
                    int c = (k + r) % 3;
                    Fly(build(), c, steps, runs[c]);
                }
            bool ok = true;
            double us = 1e6 / Stopwatch.Frequency;
            double[] stepMean = new double[3], stepP99 = new double[3], forceMean = new double[3], forceP99 = new double[3];
            for (int c = 0; c < 3; c++)
            {
                Timed t = runs[c];
                var times = new double[t.Count];
                double sum = 0;
                for (int k = 0; k < t.Count; k++)
                {
                    times[k] = t.Ticks[k] * us;
                    sum += times[k];
                }
                Array.Sort(times);
                stepMean[c] = sum / t.Count;
                stepP99[c] = times[(t.Count * 99 + 99) / 100 - 1];
                PhaseTime f = t.Phases.Summary(StepPhase.Forces);
                forceMean[c] = f.MeanUs;
                forceP99[c] = f.P99Us;
                ok &= t.Touching == t.Count && t.Allocated == 0 && t.Same;
            }
            Console.WriteLine("  | Candidate | steps (touching) | contact phase mean / p99, µs | × baseline | whole step mean / p99, µs | × baseline | allocated after the first step |");
            Console.WriteLine("  |---|---|---|---|---|---|---|");
            for (int c = 0; c < 3; c++)
                Console.WriteLine($"  | {Names[c]} | {runs[c].Count} ({runs[c].Touching}) | {forceMean[c]:F1} / {forceP99[c]:F1} | {forceMean[c] / forceMean[0]:F2} / {forceP99[c] / forceP99[0]:F2} "
                    + $"| {stepMean[c]:F1} / {stepP99[c]:F1} | {stepMean[c] / stepMean[0]:F2} / {stepP99[c] / stepP99[0]:F2} | {runs[c].Allocated} B |");
            double lo = LaptopLo / PhoneScore, hi = LaptopHi / PhoneScore;
            for (int c = 0; c < 3; c++)
                Console.WriteLine($"  the floor phone (D-130, derived: the laptop's time ×{lo:F3}–{hi:F3}), {Names[c]}: the contact phase's p99 {forceP99[c] * lo:F0}–{forceP99[c] * hi:F0} µs, "
                    + $"the whole step's p99 {stepP99[c] * lo:F0}–{stepP99[c] * hi:F0} µs against PLT-04's {ToolsP99:F0}: "
                    + (stepP99[c] * hi <= ToolsP99 ? "under" : stepP99[c] * lo > ToolsP99 ? "OVER" : "ON THE LINE"));
            for (int c = 0; c < 3; c++)
                Console.WriteLine($"  {Names[c]}: the step records' hash 0x{runs[c].Hash:X16} in round 1, {(runs[c].Same ? "the same in every round" : "DIFFERENT in a later round")}");
            Console.WriteLine($"  the phases of each candidate's steps (the core's own timer, {rounds} rounds pooled):");
            for (int c = 0; c < 3; c++)
            {
                Console.WriteLine($"  {Names[c]}:");
                ReplayStepCase.PhaseTable(runs[c].Phases);
            }
            return ok;
        }

        // One candidate's flight on a fresh core: Warm s untimed, then `steps` timed into run (its phases, its steps' times, the
        // touching count, the allocations after the first timed step, and its step records' hash against the first round's).
        static void Fly(FlightCore core, int candidate, int steps, Timed run)
        {
            core.Contacts.OnePass = candidate != 1;
            core.Contacts.HalfStepDamper = candidate == 2;
            core.Phases = null;
            int warm = (int)(Warm / FlightCore.Dt + 0.5);
            for (int k = 0; k < warm; k++) core.Advance(Stick(core));
            core.Phases = run.Phases;
            bool first = run.Count == 0;
            ulong hash = 0xCBF29CE484222325UL;
            var record = new byte[LogFormat.StepSize];
            for (int k = 0; k < steps; k++)
            {
                StickSample stick = Stick(core);
                long a = AllocProbe.Before(), t0 = Stopwatch.GetTimestamp();
                core.Advance(stick);
                long dt = Stopwatch.GetTimestamp() - t0;
                if (k >= 1) run.Allocated += AllocProbe.After(a);
                run.Ticks[run.Count++] = dt;
                if (core.Trace.ContactsTouching > 0) run.Touching++;
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                hash = GoldenFlights.Fnv(hash, record, 0, record.Length);
            }
            if (first) run.Hash = hash;
            else run.Same &= hash == run.Hash;
            core.Wind?.Dispose();
        }

        static StickSample Stick(FlightCore core) =>
            new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = core.State.Step * FlightCore.Dt >= ArmAt };
    }
}
