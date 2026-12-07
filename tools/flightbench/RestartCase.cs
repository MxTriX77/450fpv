using System;
using System.Diagnostics;
using System.IO;
using Fpv450.Replay;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // What R does, N times (w24-flight-fixes 1.1, D-148): the pilot's restarts at hunter-09's legs-on start point, legs on, 1.7 kg,
    // the map's Severe wind, the Severe thunderstorm with its storm, the line on, the legs' stiffness drawn; each restart a new core
    // on its own seed (FlightSession.Restart), two unarmed seconds with the sticks at rest. Printed: how each was set down, the first
    // bad event (a leg's or a tip's, an impact, a crash, a tunnel) and when, a leg lost before 0.05 s, and how far each moved. PASS
    // needs no start to throw, none to lose a leg or make a bad event, and every start to move less than 0.5 mm and 0.1°. Each
    // start's wall time is the core's construction (the set-down and a refused start's settle), on the thread that builds it.
    // Each start's first wake grid and its flight (every step's state, StateDump.Hash) are hashed, so a run with the wake march
    // stepping every metre (`--no-leaps`, WakeGrid.Leaps off; w25-wind-cache) compares bit for bit with one that leaps.
    // `--restarts [N] [--no-leaps]`, 30 by default (the gate's 30 presses).
    internal static class RestartCase
    {
        const double Payload = 1.7, Seconds = 2, Early = 0.05, StillMove = 0.5e-3, StillTurn = 0.1, RadToDeg = 57.29577951308232;

        static bool Bad(EventKind k) =>
            k == EventKind.Crash || k == EventKind.Tunnel || k == EventKind.Impact || k >= EventKind.LegSet && k <= EventKind.PieceDropped
            || k == EventKind.TipFreed || k == EventKind.TipPloughed;

        internal static bool Run(int restarts, bool leaps)
        {
            WakeGrid.Leaps = leaps;
            MapWorld map = MapWorld.Load(RangeScenarios.Root, HeavyFlight.Map);
            DroneSpec spec = PoweredFlightCase.Drone();
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong materialsHash);
            SurfaceTable surfaces = SurfaceTable.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, SurfaceTable.RelativePath)));
            var load = new Loadout { Payload = Payload, Legs = true, CoilPaidOut = 0 };
            Console.WriteLine($"restarts: {restarts} at {HeavyFlight.Map}'s legs-on start point, {Payload:F1} kg, legs on, Severe wind, the Severe thunderstorm, "
                + $"the line on; {Seconds:F0} unarmed seconds each; the wake march {(leaps ? "leaping" : "stepping every metre (--no-leaps)")}");
            bool ok = true;
            var outcomes = new int[4];
            var move = new double[4];
            var turn = new double[4];
            var slowest = new double[4];
            for (int i = 1; i <= restarts; i++)
            {
                ulong seed = 0x450F0000UL + (ulong)i;
                FlightSetup setup = new HeavyFlight(spec, map).Setup;
                setup.Seed = seed;
                setup.RainWithoutStorm = false;
                setup.Mass = spec.BuildMass(load);
                ContactSpec contacts = spec.BuildContacts(load, materials, materialsHash, surfaces);
                contacts.Legs?.DrawStiffness();
                setup.Contacts = contacts;
                FlightCore core;
                long t0 = Stopwatch.GetTimestamp();
                try
                {
                    core = new FlightCore(setup);
                }
                catch (Exception e)
                {
                    Console.WriteLine($"  restart {i} (seed 0x{seed:X}): threw {e.GetType().Name}: {e.Message}: FAIL");
                    ok = false;
                    continue;
                }
                double startMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                using WindField air = core.Wind;
                ulong grid = air.Wakes.Active.Hash(), flight = 0xCBF29CE484222325UL;
                SetDownOutcome outcome = core.Contacts.StartOutcome;
                Double3 p0 = core.State.Position;
                Quat q0 = core.State.Attitude;
                double moved = 0, turned = 0;
                string bad = null;
                int steps = (int)(Seconds / FlightCore.Dt + 0.5);
                for (int k = 0; k < steps; k++)
                {
                    var stick = new StickSample { HostUs = core.State.Step * FlightCore.StepUs };
                    core.Advance(stick);
                    flight = (flight ^ StateDump.Hash(core.State, stick)) * 0x100000001B3UL;
                    for (int e = 0; e < core.Events.Count && bad == null; e++)
                        if (Bad(core.Events[e].Kind))
                            bad = core.Events[e].Kind + " at " + (core.State.Step * FlightCore.Dt).ToString("F3") + " s"
                                + (core.State.Step * FlightCore.Dt < Early && (core.Events[e].Kind == EventKind.LegDetached) ? " (a leg lost before 0.05 s)" : "");
                    moved = Math.Max(moved, (core.State.Position - p0).Length());
                    turned = Math.Max(turned, 2 * Math.Acos(Math.Min(1, Math.Abs(Quat.Dot(q0, core.State.Attitude)))) * RadToDeg);
                }
                outcomes[(int)outcome]++;
                move[(int)outcome] = Math.Max(move[(int)outcome], moved);
                turn[(int)outcome] = Math.Max(turn[(int)outcome], turned);
                slowest[(int)outcome] = Math.Max(slowest[(int)outcome], startMs);
                bool good = bad == null && outcome != SetDownOutcome.None && moved < StillMove && turned < StillTurn;
                ok &= good;
                Console.WriteLine($"  restart {i} (seed 0x{seed:X}): {outcome}, start {startMs:F1} ms, moved {moved * 1e3:F3} mm, turned {turned:F4} deg, {bad ?? "no bad event"}, "
                    + $"grid 0x{grid:X16}, flight 0x{flight:X16}" + (good ? "" : ": FAIL"));
            }
            Console.WriteLine($"  {outcomes[1]} on the four tips, {outcomes[2]} on the frame, {outcomes[3]} refused and settled, {outcomes[0]} not set down");
            for (int o = 1; o < 4; o++)
                if (outcomes[o] > 0)
                    Console.WriteLine($"  {(SetDownOutcome)o}: start up to {slowest[o]:F1} ms, moved up to {move[o] * 1e3:F3} mm, turned up to {turn[o]:F4} deg");
            Console.WriteLine(ok ? "restarts: PASS" : "restarts: FAIL");
            return ok;
        }
    }
}
