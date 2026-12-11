using System;
using System.Diagnostics;
using Fpv450.Replay;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // The contact step's cost (w26-contact-step 1.15, D-163): steps that touch, timed as shipped (the phase timer on), in two scenes,
    // armed at ArmAt with the sticks at rest for the whole flight, so every step touches and takes ContactModel's passes:
    // - the floor: drone.json's nominal drone (1 kg) on its four tips in dry meadow sod (the tips in the soil, the series solve),
    //   still air, no line, nothing else near: the contact's own share of a step;
    // - the heavy case's start (HeavyFlight: hunter-09's legs-on start point, 1.5 kg, the legs on, Severe wind, Severe rain, the line
    //   on): standing in the spawn's grass, the stems on the legs, the idling props, the line laid behind.
    // Each scene on a fresh core of the same seed `rounds` times, each after a second untimed. Printed: the contact phase
    // (StepPhase.Forces: the passes of ContactModel.Forces and the rigid body, and the depths between them) and the whole step, mean
    // and p99, and both p99s on the floor phone against PLT-04's 300 µs for the whole step (D-130: Geekbench 6 single-core, the
    // iPhone 11's about 1,750 against this laptop's 2,100–2,150, published; ×1.200–1.229, derived). The candidates' comparison on
    // one run (the one pass, the passes, the half-step damper) is 1.15's commit before the remedy's.
    internal static class ContactCostCase
    {
        const double ArmAt = 0.2, Warm = 1, ToolsP99 = 300, PhoneScore = 1750, LaptopLo = 2100, LaptopHi = 2150;

        sealed class Timed
        {
            public readonly PhaseTimes Phases = new PhaseTimes();
            public long[] Ticks;
            public int Count, Touching, InPasses;
            public long Allocated;
            public ulong Hash;
            public bool Same = true;
        }

        public static bool Run(double seconds, int rounds)
        {
            Console.WriteLine($"contact-cost: model {LogFormat.ModelVersion}, {ContactModel.SubSteps} passes a step that touches; each scene {seconds:F0} s timed after {Warm:F0} s, "
                + $"armed at {ArmAt:F1} s with the sticks at rest, {rounds} rounds; {Power.Describe()}");
            DroneSpec spec = PoweredFlightCase.Drone();
            FlightWorld floor = SoilScenarios.Floor("meadow_sod");
            bool ok = Scene("the floor: the nominal drone (1 kg) on its four tips in dry meadow sod, still air, no line", seconds, rounds,
                () => new FlightCore(SoilScenarios.Setup(spec, floor, new Double3(0, SoilScenarios.Standing(spec), 0))));
            MapWorld map = MapWorld.Load(RangeScenarios.Root, HeavyFlight.Map);
            ok &= Scene($"the heavy case's start: {HeavyFlight.Map}'s legs-on start point, {HeavyFlight.Payload:F1} kg, legs on, Severe wind, Severe rain, the line on, "
                + "standing in the spawn's grass", seconds, rounds, () => new FlightCore(new HeavyFlight(spec, map).Setup));
            Console.WriteLine(ok ? "contact-cost: PASS (every timed step touched and took the passes, nothing allocated, every round the same bits)"
                : "contact-cost: FAIL (a timed step did not touch or took one pass, a step allocated, or the rounds differ)");
            return ok;
        }

        static bool Scene(string name, double seconds, int rounds, Func<FlightCore> build)
        {
            Console.WriteLine($"## {name}");
            int steps = (int)(seconds / FlightCore.Dt + 0.5);
            var t = new Timed { Ticks = new long[steps * rounds] };
            for (int r = 0; r < rounds; r++) Fly(build(), steps, t);
            double us = 1e6 / Stopwatch.Frequency;
            var times = new double[t.Count];
            double sum = 0;
            for (int k = 0; k < t.Count; k++)
            {
                times[k] = t.Ticks[k] * us;
                sum += times[k];
            }
            Array.Sort(times);
            double stepMean = sum / t.Count, stepP99 = times[(t.Count * 99 + 99) / 100 - 1];
            PhaseTime f = t.Phases.Summary(StepPhase.Forces);
            Console.WriteLine("  | steps (touching, in passes) | contact phase mean / p99, µs | whole step mean / p99, µs | allocated after the first step |");
            Console.WriteLine("  |---|---|---|---|");
            Console.WriteLine($"  | {t.Count} ({t.Touching}, {t.InPasses}) | {f.MeanUs:F1} / {f.P99Us:F1} | {stepMean:F1} / {stepP99:F1} | {t.Allocated} B |");
            double lo = LaptopLo / PhoneScore, hi = LaptopHi / PhoneScore;
            Console.WriteLine($"  the floor phone (D-130, derived: the laptop's time ×{lo:F3}–{hi:F3}): the contact phase's p99 {f.P99Us * lo:F0}–{f.P99Us * hi:F0} µs, "
                + $"the whole step's p99 {stepP99 * lo:F0}–{stepP99 * hi:F0} µs against PLT-04's {ToolsP99:F0}: "
                + (stepP99 * hi <= ToolsP99 ? "under" : stepP99 * lo > ToolsP99 ? "OVER" : "ON THE LINE"));
            Console.WriteLine($"  the step records' hash 0x{t.Hash:X16} in round 1, {(t.Same ? "the same in every round" : "DIFFERENT in a later round")}");
            Console.WriteLine($"  the phases (the core's own timer, {rounds} rounds pooled):");
            ReplayStepCase.PhaseTable(t.Phases);
            return t.Touching == t.Count && t.InPasses == t.Count && t.Allocated == 0 && t.Same;
        }

        // One flight on a fresh core: Warm s untimed, then `steps` timed into run (its phases, its steps' times, the touching and
        // the passes' counts, the allocations after the first timed step, and its step records' hash against the first round's).
        static void Fly(FlightCore core, int steps, Timed run)
        {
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
                if (core.Contacts.Passes(core.State) == ContactModel.SubSteps) run.InPasses++;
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
