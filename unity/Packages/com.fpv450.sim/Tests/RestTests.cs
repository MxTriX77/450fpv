using System;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // p7f-damage 1.3b (design 16, D-082): props are parts at rest; an armed idle prop strikes what it touches. The scenarios are
    // RestScenarios'; tools/flightbench --damage prints them.
    public sealed class RestTests
    {
        // w17-four-legs 1.3: model 105's drone on its skids (the fixture), the file this was written on, until the four legs' tubes are refined (photo W).
        static DroneSpec Spec => SkidsDrone.Spec();

        // prop-motor-damage's "A resting prop bears load": set down on one prop's blade (a steel block under it), the drone
        // rests on that blade and three legs, the blade's load and deflection logged; the known-wrong (the prop passed through
        // at rest, model 50's) settles on its front-left skid, that corner lower. Since model 60 over the set-downs
        // (RestScenarios.BlockDrops, the start's lift 0–5 mm): where the drone comes to rest turns on how it lands and slides,
        // the blade near its root holding the corner off the floor or the block far out on the blade, which bends and lets the
        // skid's corner down beside it (model 59's one set-down held the corner 4.8 mm up, the frame's 0.3 mm with the skid
        // down; on 59 two of the six held it over 3 mm, on 60 one, and on 59 one slid off the block altogether).
        // w27-prop-damage: flightbench --damage sets drone.json's four-legs drone down on the rack, which has no left skid; its pose
        // is found on the left legs' tips, at a finite height over the roof. The known-wrong, the skid looked up by name alone,
        // found no support and set the drone at an infinite height (the bench's crash at 7918a16e).
        [Test]
        public void TheRackPoseFindsTheFourLegsDronesLeftSupports()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            RestScenarios.RackPose(spec, out Double3 p, out _, out double roll);
            TestContext.Out.WriteLine($"four legs: at ({p.X:F3}, {p.Y:F3}, {p.Z:F3}), rolled {roll * 57.29577951308232:F1}°");
            Clauses.All(c =>
            {
                c.That(double.IsInfinity(p.Y) || double.IsNaN(p.Y), Is.False, "the set-down's height is finite");
                c.That(roll * 57.29577951308232, Is.InRange(5.0, 80.0), "the roll lies in the bisection's range");
            });
        }

        [Test]
        public void ARestingPropBearsLoad()
        {
            RestScenarios.Result r = RestScenarios.Block(Spec), wrong = RestScenarios.Block(Spec, rest: false);
            TestContext.Out.WriteLine("at rest:          " + r.Describe());
            TestContext.Out.WriteLine("passing through:  " + wrong.Describe());
            RestScenarios.BlockSweep w = RestScenarios.Blocks(Spec, each: (drop, at, through) => TestContext.Out.WriteLine(
                $"  set down {drop * 1e3:F1} mm higher: {at.Load:F2} N, {at.Bend * 1e3:F2} mm, {(at.Bend > 0 ? at.Load / at.Bend : 0):F0} N/m, the corner "
                + $"{(at.SupportTouches ? "down" : "held")}, {(at.HubHeight - through.HubHeight) * 1e3:F2} mm over the known-wrong"));
            TestContext.Out.WriteLine($"over {w.N} set-downs: bears {w.Bears}, holds the corner off the floor {w.Holds}, over the known-wrong {w.Over} "
                + $"({w.LeastOver * 1e3:F2}–{w.MostOver * 1e3:F2} mm), the known-wrong on its skid {w.WrongOnItsSkid}");
            // The blade's stiffness at its contact is a cantilever's from the hub (the sections', derived) in series with the
            // motor's mount: under the mount's 12 kN/m along the shaft, over a few hundred N/m at the very tip.
            Assert.That(w.Bears, Is.EqualTo(w.N), "on every set-down the drone rests on the blade: over 2 N, bent at its own stiffness, undamaged");
            Assert.That(w.WrongOnItsSkid, Is.EqualTo(w.N), "the known-wrong's blade bears nothing and it rests on the front-left skid");
            // Since model 64 one set-down of six (0.5 mm higher) slides the corner down beside the bent blade, where the known-wrong
            // rests too (0.03 mm apart): wherever the blade holds the corner, the drone rests over the known-wrong.
            Assert.That(w.Over, Is.GreaterThanOrEqualTo(w.Holds), "and lower at that corner wherever the blade holds it");
            Assert.That(w.Holds, Is.GreaterThan(0), "on some the blade alone holds the corner off the floor");
        }

        // The resting blades' block of the record is the trace's: the load and deflection a log carries.
        [Test]
        public void TheRecordCarriesTheRestingBladesLoad()
        {
            double load = 0, bend = 0, logged = 0, loggedBend = 0;
            var record = new byte[LogFormat.StepSize];
            RestScenarios.Block(Spec, seconds: 1, stepped: core =>
            {
                LogFormat.EncodeStep(record, core.State, default, core.Trace);
                LogFormat.DecodeStep(record, out _, out _, out StepTrace t);
                load = core.Trace.BladeLoad1[RestScenarios.FrontLeft];
                bend = core.Trace.BladeBend1[RestScenarios.FrontLeft];
                logged = t.BladeLoad1[RestScenarios.FrontLeft];
                loggedBend = t.BladeBend1[RestScenarios.FrontLeft];
            });
            Assert.That(load, Is.GreaterThan(0));
            Assert.That(logged, Is.EqualTo(load), "blade_load_1.front_left");
            Assert.That(loggedBend, Is.EqualTo(bend), "blade_bend_1.front_left");
        }

        // w27-pilot-flight 1.3d: the third blade is a part at rest too. drone.json's drone (this class flies the skids drone's two blades
        // otherwise) is set down 5 mm onto a steel block under the front-left prop's blade 2, 240° round its turn, so out to the front
        // left: that blade alone bears, its load and deflection are logged in their own fields of the record, and nothing breaks. The
        // known-wrong (ContactSpec.BladeRest off, the prop passing through at rest) logs none.
        [Test]
        public void TheThirdBladeBearsLoadAndIsLogged()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            const int fl = RestScenarios.FrontLeft;
            Double3 hub = spec.Motors[fl].Position;
            double stand = SoilScenarios.Standing(spec), spin = spec.Motors[fl].Clockwise ? -1 : 1, angle = 4 * Math.PI / 3;
            Double3 under = hub + new Double3(Math.Cos(angle), 0, spin * Math.Sin(angle)) * 0.09;
            foreach (bool rest in new[] { true, false })
            {
                Contact.MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong h);
                FlightSetup setup = ContactScenarios.Setup(spec, m, h, true, new Double3(0, stand + 0.005, 0));
                setup.World = SoilScenarios.Floor("dirt_track");
                setup.RuntimeObjects = new[]
                {
                    new RuntimeObject("block", new[]
                    {
                        new ShapeGeometry
                        {
                            Kind = ShapeKind.Box, Center = new Double3(under.X, stand + under.Y - 0.05, under.Z), AxisX = new Double3(1, 0, 0),
                            AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1), HalfExtents = new Double3(0.015, 0.05, 0.015),
                            Material = setup.World.Query.MaterialId("steel"),
                        },
                    }),
                };
                setup.Contacts.BladeRest = rest;
                var core = new FlightCore(setup);
                var record = new byte[LogFormat.StepSize];
                int damaged = 0;
                for (int k = 0; k < 1500; k++)
                {
                    core.Advance(new Control.StickSample { HostUs = core.State.Step * FlightCore.StepUs });
                    for (int i = 0; i < core.Events.Count; i++)
                        if (core.Events[i].Kind == EventKind.BladeDamaged) damaged++;
                }
                LogFormat.EncodeStep(record, core.State, default, core.Trace);
                LogFormat.DecodeStep(record, out _, out _, out StepTrace t);
                TestContext.Out.WriteLine($"{(rest ? "at rest" : "passing through")}: blades {t.BladeLoad0[fl]:F2} / {t.BladeLoad1[fl]:F2} / {t.BladeLoad2[fl]:F2} N, blade 2 bent {t.BladeBend2[fl] * 1e3:F2} mm");
                Assert.That((t.BladeLoad0[fl], t.BladeLoad1[fl]), Is.EqualTo((0.0, 0.0)), "the other two blades touch nothing");
                if (!rest)
                {
                    Assert.That((t.BladeLoad2[fl], t.BladeBend2[fl]), Is.EqualTo((0.0, 0.0)), "the known-wrong's blade bears nothing");
                    continue;
                }
                Assert.That(t.BladeLoad2[fl], Is.GreaterThan(RestScenarios.BladeWeight(spec)), "it bears more than its own weight");
                Assert.That(t.BladeBend2[fl], Is.GreaterThan(0), "and bends");
                Assert.That((t.BladeLoad2[fl], t.BladeBend2[fl]), Is.EqualTo((core.Trace.BladeLoad2[fl], core.Trace.BladeBend2[fl])), "through the record");
                Assert.That(damaged, Is.Zero, "undamaged");
            }
        }

        // A resting blade's sections take its load by design 5's laws: dropped onto the block, the corner's share on the blade's
        // span passes a section's proportional limit or its strength and the blade sets or breaks there; passing through (the
        // known-wrong), nothing happens to it. (From 0.3 m since w27-pilot-flight 1.9h-2, 0.1 before: this fixture's blade stands at 55 degrees at its
        // root, and a push along the shaft bends it there across its chord by the cosine alone.)
        [Test]
        public void ADroppedDroneBendsOrBreaksTheBladeItLandsOn()
        {
            RestScenarios.Result r = RestScenarios.Block(Spec, seconds: 1, drop: 0.3), wrong = RestScenarios.Block(Spec, rest: false, seconds: 1, drop: 0.3);
            TestContext.Out.WriteLine("dropped 0.3 m onto the blade: " + r.Describe());
            TestContext.Out.WriteLine("passing through:              " + wrong.Describe());
            Assert.That(r.Broken + r.Bent, Is.GreaterThan(0), "the landing's load bends or breaks the blade");
            Assert.That(r.Tunnels, Is.EqualTo(0));
            Assert.That(wrong.Damaged, Is.EqualTo(0), "passing through, the blade takes nothing");
        }

        // prop-motor-damage's "Arming with a prop on something moves the drone" (D-082, the pilot's case): set down disarmed on
        // R01_A's roof, rolled onto its left skid with the rear-left prop's blade on the rack's side rail (RestScenarios.RackPose),
        // the drone rests on its skid, legs and pack and on the blade; armed with the sticks centred (Betaflight's motor idle), the idle rotor strikes the car, the strikes'
        // impulses move the drone, and the blade chips by the hardness rule (steel is harder than the blade: the blade yields),
        // each strike logged. The known-wrong (the prop passed through at rest) settles with the prop in the rail. Since model 60
        // over the flights' seeds (RestScenarios.RackSeeds): which surface an idle blade meets first, the rail or the roof's sheet
        // beside it, and whether its first blows crush its edge, turn on the pose within a millimetre (model 59's seed 0x450F
        // struck the rail first and crushed 11 notches, the frame's strikes the roof first and breaks the blade; over seeds 1–20
        // the rail first on 7 on both models, a crushed edge on 9 and 13).
        [Test]
        public void ArmingWithAPropOnTheRackMovesTheDrone()
        {
            RestScenarios.Result r = RestScenarios.Rack(Spec), wrong = RestScenarios.Rack(Spec, rest: false, arm: false);
            TestContext.Out.WriteLine("on the rack:      " + r.Describe());
            TestContext.Out.WriteLine("passing through:  " + wrong.Describe());
            RestScenarios.RackSweep w = RestScenarios.Racks(Spec, each: (seed, at, through) => TestContext.Out.WriteLine(
                $"  seed {seed}: {at.Load:F2} N, {at.Strikes} strikes (first on {at.FirstStrikeOn}), {at.Damaged} damage events ({at.Notches} notches, "
                + $"{at.Broken} breaks), {at.Lost * 1e6:F1} mg lost, moved {at.Travel * 1e3:F1} mm, {(at.HubAtArming - through.HubHeight) * 1e3:F2} mm over the known-wrong; {at.Crashes} crashes, {at.Tunnels} tunnels, the known-wrong {through.Crashes}, {through.Tunnels}"));
            TestContext.Out.WriteLine($"over {w.N} seeds: rests on the blade {w.Rests}, strikes {w.Strikes}, chips {w.Chips}, notches {w.Notches}, first on the rail "
                + $"{w.OnTheRail}, moves {w.Moves}, over the known-wrong {w.Over}, the known-wrong bears nothing {w.WrongBearsNothing}, {w.Crashes} crashes (driven off the roof), {w.Tunnels} tunnels");
            // Since model 64 the canister hangs 0.06 m lower than the old coil, and rolled onto its left skid the drone rests on it
            // as well on most seeds (the canister, leg_fl, pack_left and the payload at 0x450F): the blade bears over 1 N on 8 of 20
            // (most on the old coil). Armed, the idle blade still strikes, chips and moves the drone on most. Since model 74 (the
            // nozzle bent 12.5° lower, D-086) the nozzle props the rolled drone too: the blade bears on 6 of 20 and strikes on 9 (11 of
            // 20 at 70), so the pilot's case, a blade resting on the rail, is judged where it is the case: on every seed whose blade
            // bears, armed, it strikes, chips, moves the drone and rests over the known-wrong. Since w9-village-physics 2.6's addendum
            // a blade bears when it carries more than its own weight and the drone rests over the known-wrong by more than the blade's
            // own deflection (RestScenarios.Racks): the 1 N and 3 mm before were assumed, and on the corrected legs the blade bears
            // 0.8–0.9 N on every seed, the rear-left leg (no longer softened by a crack) carrying the rest of that corner.
            Assert.That(w.Rests, Is.GreaterThan(0), "disarmed, the drone rests on the blade (more than its own weight) on some seeds");
            Assert.That(w.BearingStrikes, Is.EqualTo(w.Rests), "armed at idle, a bearing blade strikes");
            Assert.That(w.BearingChips, Is.EqualTo(w.Rests), "and chips: damaged, its material lost");
            Assert.That(w.BearingMoves, Is.EqualTo(w.Rests), "the drone moves (over 1 mm)");
            Assert.That(w.BearingOver, Is.EqualTo(w.Rests), "it rests over the known-wrong, the prop in the rail (by more than the blade's deflection)");
            // (Before 2.6's addendum: more seeds strike than bear. Every seed's blade now bears, so none is left to strike unloaded.)
            Assert.That(w.Strikes, Is.GreaterThanOrEqualTo(w.Rests), "and an idle blade near the roof strikes on at least the seeds that bear on it");
            Assert.That(w.Notches, Is.GreaterThan(0), "on some its leading edge is crushed on the steel, a share of its chord");
            Assert.That(w.OnTheRail, Is.GreaterThan(0), "on some the rail is struck first");
            Assert.That(w.WrongBearsNothing, Is.EqualTo(w.N), "the known-wrong's blade bears nothing");
            Assert.That(w.Tunnels, Is.EqualTo(0));
        }

        // The pilot's case recorded with its header and replayed headless on the test range: every step bit for bit.
        [Test]
        public void ArmingOnTheRackReplaysBitForBit()
        {
            DroneSpec spec = Spec;
            var stream = new System.IO.MemoryStream();
            FlightRecorder recorder = null;
            long steps = 0;
            RestScenarios.Result r = RestScenarios.Rack(spec, settle: 1, armed: 1, started: (setup, core) =>
            {
                LogHeader header = LogHeader.For(setup, core);
                header.WorldId = "test-range";
                header.SetDrone(spec, spec.Nominal);
                recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            }, stepped: (core, stick) =>
            {
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                steps++;
            });
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            Assert.That(r.Strikes, Is.GreaterThan(0), "the replay covers the strikes");
            ContactScenarios.RepositoryMaterials(out ulong materials);
            var world = new FlightWorld(RangeScenarios.World);
            ReplayResult replay = FlightReplay.Run(new System.IO.MemoryStream(stream.ToArray()), id => id == "test-range" ? world : null, spec.ContentHash, null,
                materialsHash: materials);
            TestContext.Out.WriteLine($"  replay: {replay.Outcome}, {replay.Steps} steps; {replay.Message}");
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            Assert.That(replay.Steps, Is.EqualTo(steps));
        }

        // A resting prop's step allocates nothing: the blades placed, loaded and checked, 0 B a step.
        [Test]
        public void ARestingPropAllocatesNothing()
        {
            long start = 0, allocated = 0;
            int k = 0;
            double load = 0;
            RestScenarios.Block(Spec, seconds: 1, stepped: core =>
            {
                k++;
                if (k == 200) start = AllocProbe.Before();
                if (k == 1000) allocated = AllocProbe.After(start);
                load = core.Trace.BladeLoad1[RestScenarios.FrontLeft];
            });
            TestContext.Out.WriteLine($"  {allocated} B over 800 steps resting on the blade ({load:F2} N on it at the end)");
            Assert.That(load, Is.GreaterThan(0), "resting on it");
            Assert.That(allocated, Is.Zero, AllocProbe.Report());
        }
    }
}
