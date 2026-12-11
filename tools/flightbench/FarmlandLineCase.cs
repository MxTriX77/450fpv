using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Fpv450.Replay;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // The fiber over the farmland (w3-farmland-ground 2.1, PLT-04): a seeded flight lays its line along 1.6 km of route over
    // the farmland's hills (about 2 km paid out with the hanging span and the Severe wind's drift), then hovers 60 s, and the
    // step is timed against PLT-04's 300 µs at p99 with 0 B after its first step; a second flight of the same seed gives the
    // world queries' time in each step (TimedQuery) against the 60 µs line.
    // - The start: the village's track 60 m south-east of its centre, (552, 556), on dirt_track 23 m from any placement
    //   (assumed: the package holds no start point yet, D-092 only puts it at the village).
    // - The route, at 30 m over the ground (assumed: over the tallest crowns, so the drone itself never meets a tree): through
    //   the village's centre and west edge, north across the F6|F7 tree belt and west along it, south past F6 and over the
    //   F3|F5 and F4|F10 belts, then south-east into F11: 1.6 km at 12 m/s, the line laid behind the drone, slowing over its
    //   last Brake metres to the hover at 2.4 m/s² (w3-farmland-ground 2.5: a stop from 12 m/s in one step, the hold switched
    //   from the speed to the point, wrapped the line's lead 165–172° over the exit's lip on every core, a near-cut whose
    //   outcome a blip of the exit's tension decided).
    // - The pilot's sessions' loadout (L1: 2 kg, legs on, Severe wind, Sunny) in the field's own Severe wind (the farmland has
    //   no wind obstacles until W7), the coil full, the scripted pilot (SimPilot) holding the route's speed and its height.
    //   `--bench farmland-line-step calm` (or windy) flies it in that wind instead (w3-farmland-ground 2.4).
    // Its world is MapWorld.Load(root, "farmland"): once 1.2 loads the farmland's trees, bushes and ruins, the same flight's
    // line lies through them and this case times that (task 2.1's re-run after 1.2). Unpaced: the wind has no worker here.
    // This file also holds HeavyStepCase (r1-measurements 1.09), this case's heavier sibling, which flies hunter-09, not the farmland.
    internal static class FarmlandLineCase
    {
        public const string Name = "farmland-line-step";

        const ulong Seed = 1;
        const double Height = 30, Speed = 12, Climb = 12, Hover = 60, Brake = 30;

        static readonly XZ[] Route =
        {
            new XZ(552, 556), new XZ(512, 600), new XZ(450, 640), new XZ(430, 770), new XZ(250, 770), new XZ(130, 640),
            new XZ(130, 400), new XZ(300, 300), new XZ(600, 300), new XZ(700, 250), new XZ(720, 120),
        };

        public static bool Bench(WindLevel wind)
        {
            MapWorld map = MapWorld.Load(RangeScenarios.Root, "farmland");
            double length = 0;
            for (int i = 1; i < Route.Length; i++) length += Distance(Route[i - 1], Route[i]);
            double seconds = Climb + (length + Brake) / Speed + Hover; // the brake's 2·Brake at half the speed
            int steps = (int)(seconds * 1000);

            // The warm-up: the flight's first 10 s, so the timed flights' first steps run compiled code (the tiered JIT).
            Fly(map, wind, 10000, false, out _, out _, out _, out _, out _);

            long[] times = Fly(map, wind, steps, false, out long allocated, out string flown, out bool whole, out _, out int buried);
            long[] queries = Fly(map, wind, steps, true, out _, out _, out _, out double calls, out _);
            double us = 1e6 / Stopwatch.Frequency;
            int first = (int)(Climb * 1000), routeEnd = (int)((Climb + (length + Brake) / Speed) * 1000);
            string P(long[] x, int from, int to)
            {
                var part = new long[to - from];
                Array.Copy(x, from, part, 0, part.Length);
                Array.Sort(part);
                int n = part.Length;
                return $"p50 {part[n / 2] * us:F1} µs, p99 {part[n * 99 / 100] * us:F1} µs, max {part[n - 1] * us:F1} µs";
            }
            var all = new long[steps - 1];
            Array.Copy(times, 1, all, 0, all.Length);
            Array.Sort(all);
            double p99 = all[all.Length * 99 / 100] * us;
            var q = new long[steps - 1];
            Array.Copy(queries, 1, q, 0, q.Length);
            Array.Sort(q);
            double q99 = q[q.Length * 99 / 100] * us;
            bool ok = p99 <= 300 && allocated == 0 && whole && buried == 0;
            Console.WriteLine($"{Name}: the farmland ({map.PlacedObjects} placed objects), from the village's track along {length:F0} m of route at {Height:F0} m over "
                + $"the ground and {Speed:F0} m/s, then a {Hover:F0} s hover; 2.0 kg, legs on, {wind} wind; {flown}. "
                + $"{steps} steps unpaced: all after the first p99 {p99:F1} µs; the climb {P(times, 1, first)}; the route {P(times, first, routeEnd)}; "
                + $"the hover {P(times, routeEnd, steps)}; world queries a step (the second flight) on the ground and in the climb {P(queries, 1, first)}, "
                + $"in all p50 {q[q.Length / 2] * us:F1} µs, p99 {q99:F1} µs, "
                + $"max {q[q.Length - 1] * us:F1} µs, {calls:F1} calls a step ({(q99 < 60 ? "under" : "over")} the 60 µs line); "
                + $"allocation after the first step {allocated} B: {(ok ? "PASS" : "FAIL")} (p99 ≤ 300 µs, 0 B, the line whole and 1.5 km out, the drone up, "
                + $"no segment more than {FiberLine.CrestDepth:F2} m in the ground)");
            return ok;
        }

        // One flight of `steps`: each step's time (or, timed, its world queries' time), what the steps after the first
        // allocated, what the line and the drone did, whether the line is whole and 1.5 km out with the drone up, the world
        // calls a step, and the segments lying deeper than FiberLine.CrestDepth in the ground at the end.
        static long[] Fly(MapWorld map, WindLevel wind, int steps, bool timed, out long allocated, out string flown, out bool whole, out double calls, out int buried)
        {
            FlightSetup setup = Setup(map, wind, out Double3 foot, out double stand, out Double3 nose);
            TimedQuery clock = timed ? new TimedQuery(map) : null;
            if (timed) setup.World = new FlightWorld(clock, map); // the map's hills for the wind, as the untimed flight's (w7-farmland-wind 1.1)
            var core = new FlightCore(setup);
            long crashed = -1;
            var pilot = new SimPilot(core.Controller, foot + new Double3(0, stand, 0)) { Period = 1, Heading = nose };
            var times = new long[steps];
            var ground = new GroundSample[1];
            allocated = 0;
            double worst = 0;
            var bugs = new int[16];
            for (int k = 0; k < steps; k++)
            {
                StickSample stick = Sticks(pilot, core, map, ground, foot, stand, k * 0.001, core.State.Step * FlightCore.StepUs);
                long a = AllocProbe.Before(), q = timed ? clock.Ticks : 0, t0 = Stopwatch.GetTimestamp();
                core.Advance(stick);
                long dt = Stopwatch.GetTimestamp() - t0;
                if (k >= 1) allocated += AllocProbe.After(a);
                times[k] = timed ? clock.Ticks - q : dt;
                if (crashed < 0 && core.State.Crashed) crashed = core.State.Step;
                for (int e = 0; e < core.Events.Count; e++)
                    if (core.Events[e].Kind == EventKind.WorldBug && core.Events[e].Index < bugs.Length) bugs[core.Events[e].Index]++;
                if (k % 1000 == 999 && !core.Tether.Broken) worst = Math.Max(worst, Deepest(map, core.Tether.Chain, out _)); // outside the step's time
            }
            calls = timed ? (double)clock.Calls / steps : 0;
            FiberLine line = core.Tether;
            whole = !line.Broken && crashed < 0 && line.PaidOut >= 1500;
            flown = $"the line {line.PaidOut:F1} m paid out, {line.Chain.Count} nodes, {line.TrailCount} trail points"
                + (line.Broken ? $", broken at step {line.BrokenAt} ({line.LastBreak.Mechanism})" : "")
                + (crashed >= 0 ? $", the drone crashed at step {crashed}" : "")
                + $"; its whole shape queries {line.Contacts.QueriesTotal}, its one-shape checks {line.Contacts.ChecksTotal}"
                + $"; its crests' nodes {line.Chain.Crests} at the end, {line.CrestsInserted} put in, {line.CrestsRefused} refused, {line.GroundTests} ground tests"
                + $"; {line.Cuts.Sections} sections in the table; world bugs: {Bugs(bugs)}"
                + Buried(map, line.Chain, worst, out buried);
            core.Wind.Dispose();
            return times;
        }

        // The chain's segments over the terrain (w3-farmland-ground 2.2, 2.5): a node takes the ground from SampleGround and a
        // segment's query leaves it out (2.1), so a straight segment between two laid nodes would cut through a rise between them;
        // since 2.5 a node goes onto each crest a test finds the chord passing more than KeepGap under, and no chord lies deeper
        // than CrestDepth in the ground between tests while the crests' room lasts (FiberLine.Crests). At the end: how deep each
        // segment lies in the ground (its distance from the surface, the world's own: StaticContacts of the ground alone), the
        // segments deeper than CrestDepth (`buried`), and the deepest any point of a segment (every 0.5 m) lies under the ground
        // vertically, with the segments more than 1 cm under it so (2.2's measure); `worst` the deepest at the flight's whole
        // seconds.
        static string Buried(MapWorld map, CableChain chain, double worst, out int buried)
        {
            var at = new XZ[1];
            var g = new GroundSample[1];
            double vertical = 0, longest = 0;
            int under = 0;
            double deepest = Deepest(map, chain, out buried);
            for (int j = 0; j + 1 < chain.Count; j++)
            {
                Double3 a = chain[j].Position, b = chain[j + 1].Position;
                double length = (b - a).Length(), deep = 0;
                longest = Math.Max(longest, length);
                int n = Math.Max(2, (int)(length / 0.5));
                for (int i = 1; i < n; i++)
                {
                    Double3 x = a + (b - a) * ((double)i / n);
                    at[0] = new XZ(x.X, x.Z);
                    map.SampleGround(at, g);
                    deep = Math.Max(deep, g[0].Height - x.Y);
                }
                if (deep > 0.01) under++;
                vertical = Math.Max(vertical, deep);
            }
            return $"; at the end {buried} of its {chain.Count - 1} segments (the longest {longest:F0} m) lie more than {FiberLine.CrestDepth:F2} m in the ground, "
                + $"the deepest {deepest:F3} m ({worst:F3} m at the flight's whole seconds); {under} lie more than 1 cm under it vertically, the deepest {vertical:F3} m";
        }

        // How deep the chain's deepest segment lies in the ground, m (its core's distance inside the surface; below 0 for one
        // clear of it), and the segments deeper than CrestDepth.
        static double Deepest(MapWorld map, CableChain chain, out int buried)
        {
            var found = new StaticContact[2];
            double deepest = double.NegativeInfinity;
            buried = 0;
            for (int j = 0; j + 1 < chain.Count; j++)
            {
                var core = new Capsule(chain[j].Position, chain[j + 1].Position, 0);
                if (map.StaticContacts(core, core, 0, found, QueryFilter.GroundOnly) == 0) continue;
                double depth = -found[0].Distance;
                if (depth > FiberLine.CrestDepth) buried++;
                deepest = Math.Max(deepest, depth);
            }
            return deepest;
        }

        static FlightSetup Setup(MapWorld map, WindLevel wind, out Double3 foot, out double stand, out Double3 nose)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            SurfaceTable surfaces = SurfaceTable.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, SurfaceTable.RelativePath)));
            var loadout = new Loadout { Payload = 2.0, Legs = true, CoilPaidOut = 0 };
            ContactSpec contacts = spec.BuildContacts(loadout, materials, hash, surfaces);
            stand = 0;
            foreach (ContactShape s in contacts.Shapes)
                if (s.Role == ContactRole.Support) stand = Math.Max(stand, s.Radius - Math.Min(s.A.Y, s.B.Y));
            var ground = new GroundSample[1];
            map.SampleGround(new[] { Route[0] }, ground);
            foot = new Double3(Route[0].X, ground[0].Height, Route[0].Z);
            double dx = Route[1].X - Route[0].X, dz = Route[1].Z - Route[0].Z, d = Math.Sqrt(dx * dx + dz * dz);
            nose = new Double3(dx / d, 0, dz / d);
            double heading = Math.Atan2(dx, dz); // D-019: positive yaw turns north towards east
            // Set down on the track's facet (5.4° there), its skids on it and 10 µm in (w3-farmland-ground 2.2): set level, its
            // supports stood up to 23 mm in the ground, two legs broke at the first step and two by 0.45 s, and the line flew
            // without legs while their four pieces rolled on the terrain, the climb's world-query cost.
            Double3 up = ground[0].Normal;
            return new FlightSetup
            {
                Seed = Seed,
                World = new FlightWorld(map),
                Mass = spec.BuildMass(loadout),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Wind = WindSetup.Of(wind),
                Rain = RainLevel.Sunny,
                CameraPosition = spec.CameraPosition,
                Contacts = contacts,
                Asymmetry = spec.BuildAsymmetry(),
                Placement = spec.BuildPlacement(),
                VortexRing = spec.BuildVortexRing(),
                GroundEffect = spec.BuildGroundEffect(),
                RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(),
                Interference = spec.BuildInterference(),
                Modes = spec.BuildModes(),
                StartPosition = foot + up * (stand - 1e-5),
                StartAttitude = SlopeScenarios.Aligned(up, heading * 180 / Math.PI),
                Tether = TetherTable.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, TetherTable.RelativePath))),
                TetherCoilPart = spec.Coil.Part,
                TetherSpoolMass = spec.Coil.SpoolMass,
            };
        }

        // The sticks at t s: armed on the ground, the climb over the start, the route at its speed (the route's point at
        // that time pulled back onto, its height over the ground there), then the hover over the route's end.
        static StickSample Sticks(SimPilot p, FlightCore core, MapWorld map, GroundSample[] ground, Double3 foot, double stand, double t, long hostUs)
        {
            if (t < 0.5) return new StickSample { HostUs = hostUs, Arm = t >= 0.2 };
            if (t < Climb)
            {
                p.HoldVelocity = false;
                p.Target = foot + new Double3(0, stand + Math.Min(Height, 3 * (t - 0.5)), 0);
            }
            else
            {
                // Along the route at its speed, then over its last Brake metres at a steady deceleration to rest at its end.
            double length = 0;
            for (int i = 1; i < Route.Length; i++) length += Distance(Route[i - 1], Route[i]);
            double cruise = (length - Brake) / Speed, tau = t - Climb - cruise, s, speed = Speed;
            if (tau <= 0) s = (t - Climb) * Speed;
            else if (tau < 2 * Brake / Speed)
            {
                speed = Speed - Speed * Speed / (2 * Brake) * tau;
                s = length - Brake + Speed * tau - Speed * Speed / (4 * Brake) * tau * tau;
            }
            else
            {
                s = length;
                speed = 0;
            }
                int leg = 1;
                while (leg < Route.Length - 1 && s > Distance(Route[leg - 1], Route[leg]))
                {
                    s -= Distance(Route[leg - 1], Route[leg]);
                    leg++;
                }
                XZ a = Route[leg - 1], b = Route[leg];
                double l = Distance(a, b), f = Math.Min(1, s / l);
                var at = new XZ(a.X + (b.X - a.X) * f, a.Z + (b.Z - a.Z) * f);
                Here[0] = at;
                map.SampleGround(Here, ground);
                p.Target = new Double3(at.X, ground[0].Height + Height, at.Z);
                ref readonly FlightState state = ref core.State;
                if (f < 1 && speed > 0)
                {
                    // The route's speed along the leg, with a pull back onto it (0.5 /s).
                    p.HoldVelocity = true;
                    p.TargetVelocity = new Double3((b.X - a.X) / l * speed + 0.5 * (at.X - state.Position.X), 0,
                        (b.Z - a.Z) / l * speed + 0.5 * (at.Z - state.Position.Z));
                }
                else p.HoldVelocity = false;
            }
            StickSample k = p.Sticks(core, hostUs);
            k.Roll = Axis(k.Roll);
            k.Pitch = Axis(k.Pitch);
            k.Yaw = Axis(k.Yaw);
            k.Throttle = Math.Round(Math.Clamp(k.Throttle, 0, 1) * 1000) / 1000;
            return k;
        }

        static readonly XZ[] Here = new XZ[1];

        // The world bugs of a flight by cause (w3-farmland-ground 2.4: the fiber's buffers).
        internal static string Bugs(int[] bugs)
        {
            string text = "";
            for (int i = 0; i < bugs.Length; i++)
                if (bugs[i] > 0) text += $"{(text.Length > 0 ? ", " : "")}{bugs[i]} {(WorldBugCause)i}";
            return text.Length > 0 ? text : "none";
        }

        static double Axis(double v) => Math.Round(Math.Clamp(v, -1, 1) * 500) / 500;

        static double Distance(XZ a, XZ b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
    }

    // The heavy case as a bench (r1-measurements 1.09, design decision 8; the physics audit's P9 and §1.2). Not the farmland: it
    // flies hunter-09, the world of every slow flight the pilot flew, from the script tools/replay/HeavyFlight.cs, which
    // `replay --record <log> --heavy` logs too; it sits in this file as the farmland line case's heavier sibling (the fence of
    // 1.09). A warm-up (the flight's first 10 s, so the timed flights run compiled code and the map's wake grid is built and
    // cached), then the whole flight twice, unpaced, as shipped (the core's phase timer on, the wind's batch worker on):
    // - the first flight under the core's own timer: the phase table over the flight (ReplayStepCase.PhaseTable), the line's
    //   and the strikes' shares against §1.2's as shipped (flight A headless: 60 % and 17 %, measured; within 5 points,
    //   assumed, design 8), the step's times and the three budget lines;
    // - the second with one timer a stretch (HeavyFlight.Stretch), switched between steps: each stretch's step p50 and p99,
    //   its mean, its main shares and the chain's nodes;
    // - both: every step record and event hashed as GoldenFlights hashes them (the same hash twice), 0 B after the first step,
    //   the line whole and the drone up, and the machine's load over the flight (qa-1.04: the line's share falls as the machine
    //   fills, 60 → 54 %), with Power's state printed before (PLT-07).
    // It fails unless both hashes match, nothing allocates, the line stays whole and the drone up, the chain holds 50–60 nodes on
    // the mean along the buildings (flight A's low stretches: 57–61, measured) and both shares are within their 5 points. The
    // budget lines are printed, not judged: which share of the heavy steps must fit is QA's to set (D-136).
    internal static class HeavyStepCase
    {
        public const string Name = "heavy-step";

        // §1.2's shares as shipped (measured; 1.04's quiet-machine replay of flight A: 59 and 17) and design 8's tolerance (assumed).
        const double LineShare = 60, StrikesShare = 17, Tolerance = 5;

        // The chain along the buildings, nodes (the spec's 50 to 60; flight A's low stretches held 57–61, measured).
        const double NodesLo = 50, NodesHi = 60;

        // The budget lines, µs. The tools': PLT-04's p99 (the requirement). The player's: the 1 ms step, and R2's bar for the heavy
        // case in the player's compiler (assumed, the plan's §2, until simbench's first run sets it, D-136). The floor phone's
        // (D-130, the design's table): Geekbench 6 single-core of the dev laptop, 2,100–2,150 (published; its middle), and of the
        // iPhone 11's chip, about 1,750 (published), and a warm phone at 68–83 % of its own peak (published).
        const double ToolsP99 = 300, PlayerP50 = 300, PlayerP99 = 800;
        const double LaptopScore = 2125, PhoneScore = 1750, WarmLo = 0.68, WarmHi = 0.83;

        const int Warmup = 10000;

        // One flight's numbers.
        sealed class Flown
        {
            public long[] Ticks;              // each step's time around Advance
            public byte[] Stretch;            // each step's stretch
            public PhaseTimes Whole;          // the core's own timer over the flight, or null
            public PhaseTimes[] Stretches;    // one a stretch, or null
            public ulong Hash = 0xCBF29CE484222325UL;
            public long Allocated;
            public readonly int[] NodesMin = { int.MaxValue, int.MaxValue, int.MaxValue, int.MaxValue }, NodesMax = new int[4];
            public readonly long[] NodesSum = new long[4], NodesSteps = new long[4];
            public bool Intact;               // the line whole and the drone up at the end
            public string Outcome, Load;
        }

        // cells false: the packs without their cell blocks (model 120's packs; w26-air-and-battery 1.2's "The step's cost": the
        // propulsion phase's p50 with and without them).
        public static bool Run(bool cells = true)
        {
            MapWorld map = MapWorld.Load(RangeScenarios.Root, HeavyFlight.Map);
            DroneSpec spec = PoweredFlightCase.Drone();
            if (!cells)
                foreach (DronePack pack in spec.Packs) pack.Cell = null;
            Console.WriteLine($"{Name}: the packs {(spec.Packs[0].Cell != null ? "with their cells (circuit and temperature)" : "without their cell blocks (--no-cell)")}");
            var plan = new HeavyFlight(spec, map);
            int steps = plan.Steps;
            Console.WriteLine($"{Name}: {HeavyFlight.Map} ({map.PlacedObjects} placed objects), {HeavyFlight.Stand:F0} s standing armed in the spawn's grass, "
                + $"a climb to {HeavyFlight.Height:F1} m, then {plan.Length:F0} m of route at {HeavyFlight.Height:F1} m over the ground and {HeavyFlight.Speed:F0} m/s, "
                + $"its last part along the three houses; {HeavyFlight.Payload:F1} kg, legs on, Severe wind (the map's own), "
                + $"Severe rain, the line on, seed {HeavyFlight.Seed}; {steps} steps unpaced, as shipped (the phase timer and the wind's worker on), "
                + $"flown twice after a {Warmup / 1000} s warm-up");
            Fly(map, spec, Warmup, false);
            Flown first = Fly(map, spec, steps, false), second = Fly(map, spec, steps, true);
            double us = 1e6 / Stopwatch.Frequency;

            Console.WriteLine($"  flight 1: {first.Outcome}; {first.Load}");
            Console.WriteLine($"  flight 2: {second.Outcome}; {second.Load}");
            double sum = ReplayStepCase.PhaseTable(first.Whole);
            double line = 100 * first.Whole.Summary(StepPhase.Line).MeanUs / sum, strikes = 100 * first.Whole.Summary(StepPhase.Strikes).MeanUs / sum;

            Console.WriteLine("  by stretch (flight 2, a timer each; the shares are of the stretch's mean step):");
            for (int s = 0; s < 4; s++)
            {
                PhaseTimes t = second.Stretches[s];
                double total = 0;
                for (int p = 0; p < PhaseTimes.Rows; p++) total += t.TotalUs((StepPhase)p);
                double[] times = Sorted(second.Ticks, second.Stretch, s, us);
                Console.WriteLine($"    {HeavyFlight.StretchNames[s]}: {t.Steps} steps, the step p50 {times[times.Length / 2]:F1} µs, p99 {times[times.Length * 99 / 100]:F1} µs, "
                    + $"mean {total / t.Steps:F1} µs; the line {Share(t, StepPhase.Line, total):F1} %, strikes {Share(t, StepPhase.Strikes, total):F1} %, "
                    + $"propulsion {Share(t, StepPhase.Propulsion, total):F1} %, sweeps {Share(t, StepPhase.Sweeps, total):F1} %; "
                    + $"the chain {second.NodesMin[s]}–{second.NodesMax[s]} nodes, {(double)second.NodesSum[s] / second.NodesSteps[s]:F1} on the mean");
            }

            // The budget lines, on the first flight's steps after its first.
            double[] all = Sorted(first.Ticks, null, -1, us);
            double[] along = Sorted(first.Ticks, first.Stretch, (int)HeavyFlight.Stretch.Buildings, us);
            double p50 = all[all.Length / 2], p99 = all[all.Length * 99 / 100], ratio = PhoneScore / LaptopScore;
            double peak = 1000 * ratio, warmLo = peak * WarmLo, warmHi = peak * WarmHi;
            Console.WriteLine($"  the tools' line (PLT-04, the requirement: the step's p99 ≤ {ToolsP99:F0} µs, here on .NET): p99 {p99:F1} µs over the flight, "
                + $"{along[along.Length * 99 / 100]:F1} µs along the buildings: {(p99 <= ToolsP99 ? "under" : "over")}");
            Console.WriteLine($"  the player's line (the 1 ms step; R2's bar p50 ≤ {PlayerP50:F0} µs and p99 ≤ {PlayerP99:F0} µs in the player's compiler, assumed until "
                + $"simbench's first run sets it, D-136): here on .NET p50 {p50:F1} µs, p99 {p99:F1} µs, {Over(all, 1000)} over 1 ms; the player's own compiler is simbench's to time (1.11)");
            Console.WriteLine($"  the floor phone's line (D-130: the iPhone 11 class; derived, an estimate until a device runs simbench): a 1 ms step there is "
                + $"{peak:F0} µs on the dev laptop at the phone's peak (Geekbench 6 single-core {PhoneScore:F0} against the laptop's {LaptopScore:F0}, published: ×{ratio:F3}) "
                + $"and {warmLo:F0}–{warmHi:F0} µs once it is warm ({WarmLo * 100:F0}–{WarmHi * 100:F0} % of its peak, published); here {Over(all, peak)} over {peak:F0} µs "
                + $"and {Over(all, warmLo)} over {warmLo:F0} µs");

            int b = (int)HeavyFlight.Stretch.Buildings;
            double nodes = (double)first.NodesSum[b] / first.NodesSteps[b];
            bool same = first.Hash == second.Hash, whole = first.Intact && second.Intact, zero = first.Allocated == 0 && second.Allocated == 0;
            bool heavy = nodes >= NodesLo && nodes <= NodesHi;
            bool shares = Math.Abs(line - LineShare) <= Tolerance && Math.Abs(strikes - StrikesShare) <= Tolerance;
            bool ok = same && whole && zero && heavy && shares;
            Console.WriteLine($"{Name}: {(ok ? "PASS" : "FAIL")} (the step records' hash 0x{first.Hash:X16} and 0x{second.Hash:X16}: {(same ? "the same" : "DIFFERENT")}; "
                + $"the line whole and the drone up in both: {(whole ? "yes" : "NO")}; after the first step {first.Allocated} and {second.Allocated} B; "
                + $"the chain along the buildings {nodes:F1} nodes on the mean ({NodesLo:F0}–{NodesHi:F0} asked); the line {line:F1} % of the step and the strikes "
                + $"{strikes:F1} % against §1.2's {LineShare:F0} and {StrikesShare:F0} within {Tolerance:F0} points, assumed; a loaded machine moves them)");
            return ok;
        }

        // One flight of `steps` (HeavyFlight's script): with byStretch the core's timer is the step's stretch's own, switched
        // between steps; else the core's own over the flight. Nothing is timed but Advance; the hash, the nodes and the probe
        // are outside it.
        static Flown Fly(MapWorld map, DroneSpec spec, int steps, bool byStretch)
        {
            var flight = new HeavyFlight(spec, map);
            var core = new FlightCore(flight.Setup);
            flight.Begin(core);
            var run = new Flown { Ticks = new long[steps], Stretch = new byte[steps], Whole = byStretch ? null : core.Phases };
            if (byStretch) run.Stretches = new[] { new PhaseTimes(), new PhaseTimes(), new PhaseTimes(), new PhaseTimes() };
            var record = new byte[LogFormat.StepSize];
            var e = new byte[LogFormat.EventSize];
            var bugs = new int[16];
            MachineLoad load = MachineLoad.Start();
            for (int k = 0; k < steps; k++)
            {
                int s = (int)flight.StretchOf(core.State.Step);
                if (byStretch && core.Phases != run.Stretches[s]) core.Phases = run.Stretches[s];
                StickSample stick = flight.Sticks(core);
                long a = AllocProbe.Before(), t0 = Stopwatch.GetTimestamp();
                core.Advance(stick);
                long dt = Stopwatch.GetTimestamp() - t0;
                if (k >= 1) run.Allocated += AllocProbe.After(a);
                run.Ticks[k] = dt;
                run.Stretch[k] = (byte)s;
                LogFormat.EncodeStep(record, core.State, stick, core.Trace);
                run.Hash = GoldenFlights.Fnv(run.Hash, record, 0, record.Length);
                for (int i = 0; i < core.Events.Count; i++)
                {
                    LogFormat.EncodeEvent(e, core.State.Step, core.Events[i]);
                    run.Hash = GoldenFlights.Fnv(run.Hash, e, 0, e.Length);
                    if (core.Events[i].Kind == EventKind.WorldBug && core.Events[i].Index < bugs.Length) bugs[core.Events[i].Index]++;
                }
                int n = core.Tether.Chain.Count;
                if (n < run.NodesMin[s]) run.NodesMin[s] = n;
                if (n > run.NodesMax[s]) run.NodesMax[s] = n;
                run.NodesSum[s] += n;
                run.NodesSteps[s]++;
            }
            run.Load = load.Stop();
            run.Intact = HeavyFlight.Whole(core);
            run.Outcome = HeavyFlight.Outcome(core) + "; world bugs: " + FarmlandLineCase.Bugs(bugs);
            core.Wind.Dispose();
            return run;
        }

        // The steps' times in µs, sorted: those of the stretch (or every one after the first, for -1).
        static double[] Sorted(long[] ticks, byte[] stretch, int s, double us)
        {
            int n = 0;
            for (int k = 1; k < ticks.Length; k++) n += s < 0 || stretch[k] == s ? 1 : 0;
            var times = new double[n];
            n = 0;
            for (int k = 1; k < ticks.Length; k++)
                if (s < 0 || stretch[k] == s) times[n++] = ticks[k] * us;
            Array.Sort(times);
            return times;
        }

        static double Share(PhaseTimes t, StepPhase phase, double total) => 100 * t.TotalUs(phase) / total;

        static string Over(double[] sorted, double line)
        {
            int n = 0;
            foreach (double t in sorted) n += t > line ? 1 : 0;
            return $"{n} steps ({100.0 * n / sorted.Length:F2} %)";
        }

        // The machine's load over a flight: the busy share of all its logical processors (GetSystemTimes, Windows) and this
        // process's own share of the processors it may use, in the same time.
        sealed class MachineLoad
        {
            [DllImport("kernel32.dll")]
            static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

            long _idle, _kernel, _user, _wall;
            TimeSpan _cpu;
            bool _known;

            public static MachineLoad Start()
            {
                var l = new MachineLoad();
                l._known = OperatingSystem.IsWindows() && GetSystemTimes(out l._idle, out l._kernel, out l._user);
                using (Process p = Process.GetCurrentProcess()) l._cpu = p.TotalProcessorTime;
                l._wall = Stopwatch.GetTimestamp();
                return l;
            }

            public string Stop()
            {
                double wall = (double)(Stopwatch.GetTimestamp() - _wall) / Stopwatch.Frequency;
                TimeSpan cpu;
                using (Process p = Process.GetCurrentProcess()) cpu = p.TotalProcessorTime;
                string own = $"this process {100 * (cpu - _cpu).TotalSeconds / (wall * Environment.ProcessorCount):F0} % of its {Environment.ProcessorCount} logical processors";
                if (!_known || !GetSystemTimes(out long idle, out long kernel, out long user)) return "the machine's load unknown, " + own;
                long total = kernel - _kernel + user - _user; // the kernel's time holds the idle time
                return $"the machine {(total > 0 ? 100.0 * (total - (idle - _idle)) / total : 0):F0} % busy over the flight's {wall:F1} s, " + own;
            }
        }
    }
}
