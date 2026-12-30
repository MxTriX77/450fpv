using System;
using System.Collections.Generic;
using System.IO;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w27-pilot-flight 1.14: a leg piece that breaks off leaves with the energy it has (ContactSpec.PieceRelease, LoosePieces,
    /// ContactModel.Pieces.cs). The hand's numbers are tools/flightbench/handcalc/w27_loose_pieces.py's, by its section; the known-wrong is the
    /// switch off, model 143's piece.
    /// </summary>
    public class LoosePieceTests
    {
        const double G = 9.80665;

        static readonly Double3 Up = new Double3(0, 1, 0);

        // ---- A piece alone -------------------------------------------------------------------------------------------------

        // A leg of the pilot's drone let go whole at a pose over a made world, with no air: its tube alone, or thrown by a hold.
        sealed class Bench
        {
            public readonly LoosePieces Pieces;
            public readonly ContactModel Drone;
            public readonly MassModel Mass;
            readonly StepEvents _events = new StepEvents();

            public Bench(FlightWorld world, bool law, DroneSpec spec = null)
            {
                spec = spec ?? DroneSpec.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, "assets-src/drone/drone.json")));
                MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong hash);
                ContactSpec contacts = spec.BuildContacts(spec.Nominal, m, hash);
                contacts.PieceRelease = law;
                contacts.Legs.AirDensity = 0;
                Mass = spec.BuildMass(spec.Nominal);
                Drone = new ContactModel(contacts, world, Mass.Properties.Mass, random: new FlightRandom(0x450F));
                Pieces = new LoosePieces(contacts, world, Mass);
            }

            public Double3 Clamp(int leg) => Drone.Spec.Legs.Clamp[leg];
            public ref readonly FlightState State => ref Pieces.State(0);
            public ref readonly MassProperties Body => ref Pieces.Body(0);
            public Double3 Centre => State.Position + State.Attitude.Rotate(Body.CenterOfMass);

            public void Drop(int leg, in FlightState s, LegHold? hold = null)
            {
                Drone.Legs.Remove(leg);
                LegChange change = Drone.Restructure(s, _events);
                if (hold != null) change.Holds[change.HoldCount++] = hold.Value;
                Pieces.Spawn(change, 0, s, Mass, Drone, _events);
            }

            public double Kinetic() => Energy(State, Body, out _, out _);
            public double Total() => Energy(State, Body, out _, out double height) + Body.Mass * G * height;
        }

        static double Energy(in FlightState s, in MassProperties b, out double speed, out double height)
        {
            Double3 v = s.Velocity + s.Attitude.Rotate(Double3.Cross(s.BodyRate, b.CenterOfMass));
            speed = v.Length();
            height = (s.Position + s.Attitude.Rotate(b.CenterOfMass)).Y;
            return 0.5 * b.Mass * speed * speed + 0.5 * Double3.Dot(s.BodyRate, b.Inertia * s.BodyRate);
        }

        static RuntimeObject Boxes(FlightWorld world, string material, params (Double3 Centre, Double3 Half)[] boxes)
        {
            var shapes = new ShapeGeometry[boxes.Length];
            for (int i = 0; i < boxes.Length; i++)
                shapes[i] = new ShapeGeometry
                {
                    Kind = ShapeKind.Box, Center = boxes[i].Centre, AxisX = new Double3(1, 0, 0), AxisY = Up, AxisZ = new Double3(0, 0, 1),
                    HalfExtents = boxes[i].Half, Material = world.Query.MaterialId(material),
                };
            return new RuntimeObject("made", shapes);
        }

        static FlightWorld World(string material, params (Double3 Centre, Double3 Half)[] boxes)
        {
            var world = new FlightWorld(new FloorWorld(0, "belt_bare", "steel", "timber", "straw"));
            if (boxes.Length > 0) world.Query.AddObject("made", Boxes(world, material, boxes).Shapes);
            return world;
        }

        static Quat Turn(Double3 axis, double angle) => new Quat(axis.X * Math.Sin(angle / 2), axis.Y * Math.Sin(angle / 2), axis.Z * Math.Sin(angle / 2), Math.Cos(angle / 2));

        // ---- What it leaves with (the hand's sections 3 and 4) ----------------------------------------------------------------

        // The impulse the law gives beside the hand's beam's (mN·s along the tube and across it), the pilot's leg let go of 33 N across its
        // foot and a push along it, on a face whose normal leans off the tube's axis. The beam is flown node by node; the law is closed.
        [TestCase(90, 0, 33, 0.6, 0.0, 0.0, 36.8)]
        [TestCase(70, 0, 33, 0.6, 0.0, 0.8, 36.8)]
        [TestCase(40, 80, 33, 0.6, 0.0, 15.0, 33.9)]
        [TestCase(25, 80, 33, 0.6, 0.0, 23.0, 30.4)]
        [TestCase(10, 80, 33, 0.6, 0.0, 24.1, 19.4)]
        [TestCase(5, 80, 33, 0.6, 0.0, 20.4, 13.8)]
        [TestCase(0, 80, 33, 0.6, 0.0, 3.5, 1.5)]
        [TestCase(0, 400, 33, 0.6, 0.0, 17.6, 1.5)]
        [TestCase(10, 300, -33, 0.6, 0.0, 13.2, -1.5)]
        [TestCase(90, 0, 33, 0.5, 49450.5, 0.0, 20.1)]
        [TestCase(0, 85, 33, 0.5, 49450.5, 38.0, 19.7)]
        public void ABrokenTubeLeavesByItsStraightening(double tilt, double along, double across, double friction, double soil, double beamAlong, double beamAcross)
        {
            var bench = new Bench(World("steel"), true);
            LegDamageSpec l = bench.Drone.Spec.Legs;
            double t = tilt * Math.PI / 180, line = 0.0098 / 0.231;
            var hold = new LegHold
            {
                On = true, Force = new Double3(across, along, 0), Normal = new Double3(Math.Sin(t), Math.Cos(t), 0), Axis = Up, Reach = l.FreeLength, Modulus = l.Modulus,
                Friction = friction, Soil = soil,
            };
            Double3 j = ContactModel.Snap(hold, l.SecondMoment, l.Area, line, 0.0098) * 1e3;
            TestContext.Out.WriteLine($"{j.Y:F1} along, {j.X:F1} across; the beam {beamAlong:F1}, {beamAcross:F1} mN·s");
            Assert.That(j.Z, Is.Zero);
            Assert.That(j.Y, Is.EqualTo(beamAlong).Within(0.08 * Math.Abs(beamAlong) + 1));
            Assert.That(j.X, Is.EqualTo(beamAcross).Within(0.08 * Math.Abs(beamAcross) + 1));
        }

        // A tip in dry crust (the hand's section 3-4): the soil's elastic return throws it, less its grip on the shaft; past 28 mm it stays.
        [TestCase(0.005, 1.70)]
        [TestCase(0.015, 2.51)]
        [TestCase(0.025, 1.68)]
        [TestCase(0.040, 0.0)]
        public void ATipLeavesASoilWithWhatItsGripLeaves(double depth, double speed)
        {
            LegDamageSpec l = new Bench(World("steel"), true).Drone.Spec.Legs;
            const double rate = 3e6 / 0.025, area = Math.PI * 0.003 * 0.003;
            double push = rate * area * depth, back = 0.91 * area / (2 * 0.003 * 2.5);
            var hold = new LegHold
            {
                On = true, Force = new Double3(5, push, 0), Normal = Up, Axis = Up, Reach = l.FreeLength, Modulus = l.Modulus, Friction = 0.5, Soil = push / back,
                Grip = 0.01 * rate * Math.PI * 0.006 * depth * depth * depth / 6,
            };
            Double3 j = ContactModel.Snap(hold, l.SecondMoment, l.Area, 0.0098 / 0.231, 0.0098);
            Assert.That(j.Y / 0.0098, Is.EqualTo(speed).Within(0.01));
            Assert.That(j.X > 0, Is.EqualTo(speed > 0), "one that stays in its hole gets nothing across it either");
        }

        [Test]
        public void APieceIsThrownByItsTubeAndNotByItsOverlap()
        {
            // The pilot's leg breaks at 7 N·m against a steel post, its foot drawn 31 mm into it by its own bend (33 N over 3EI/L³): it leaves
            // at the hand's 3.7 m/s and 97 rad/s, its foot on the face. The known-wrong hands it ½·k·d² on each of its shapes there. The post
            // ends 60 mm over the foot, so the tube's other end swings clear of it.
            const double foot = 1.2 - 0.234;
            var post = (new Double3(0.5 + 0.1422 + 0.003 - 0.031, foot + 0.06 - 0.5, 0.1422), new Double3(0.5, 0.5, 0.5));
            double[] left = new double[2];
            foreach (bool law in new[] { true, false })
            {
                var bench = new Bench(World("steel", post), law);
                LegDamageSpec l = bench.Drone.Spec.Legs;
                const int leg = 1; // leg_fr, at x 0.1422, z 0.1422
                var s = new FlightState { Position = new Double3(0, 1.2, 0), Attitude = Quat.Identity };
                var hold = new LegHold
                {
                    On = true, Corner = leg, Force = new Double3(-33, 0, 0), Normal = new Double3(-1, 0, 0), Axis = Up, Reach = l.FreeLength, Modulus = l.Modulus, Friction = 0.35,
                    Point = l.Clamp[leg] - Up * l.FreeLength,
                };
                bench.Drop(leg, s, hold);
                double born = Energy(bench.State, bench.Body, out double speed, out _), spin = bench.State.BodyRate.Length();
                for (int k = 0; k < 2; k++) bench.Pieces.Step(null);
                left[law ? 0 : 1] = bench.Kinetic();
                TestContext.Out.WriteLine($"{(law ? "the law" : "the known-wrong")}: {born * 1e3:F0} mJ at birth, {bench.Kinetic() * 1e3:F0} mJ 2 ms on, {speed:F2} m/s, {spin:F0} rad/s");
                if (!law) continue;
                Assert.That(born, Is.EqualTo(0.271).Within(0.03), "the hand's 271 mJ");
                Assert.That(speed, Is.EqualTo(3.72).Within(0.25), "the hand's speed");
                Assert.That(spin, Is.EqualTo(97).Within(8), "and its spin");
            }
            Assert.That(left[1], Is.GreaterThan(10 * left[0]), "the known-wrong is thrown by its overlap");
        }

        [Test]
        public void APieceIsBornOutOfWhatItsLegStoodIn()
        {
            // A leg let go unloaded, leaning, its foot 80 mm down through a brick into the one under it: it is set out of both, by the least turn
            // and move, at rest, and gets nothing for it; the same out of one slab it stands through, its foot under it (hit 37 of the survey, left
            // wedged between the slab's two faces); in a mat it stays where it lay.
            const int leg = 1;
            foreach ((string material, bool under) in new[] { ("steel", true), ("steel", false), ("straw", true) })
            {
                const double top = 1;
                var brick = (new Double3(0.1422, top - 0.0325, 0.1422), new Double3(0.3, 0.0325, 0.3));
                var bench = new Bench(under ? World(material, brick, (new Double3(0.1422, top - 0.065 - 0.0325, 0.1422), new Double3(0.3, 0.0325, 0.3))) : World(material, brick), true);
                var s = new FlightState { Attitude = Turn(new Double3(0, 0, 1), 0.3) };
                s.Position = new Double3(0.1422, top - 0.08 + 0.003, 0.1422) - s.Attitude.Rotate(new Double3(0.1422, -0.231, 0.1422));
                bench.Drop(leg, s);
                double low = double.PositiveInfinity;
                foreach (double y in new[] { -0.006, -0.231 })
                    low = Math.Min(low, (bench.State.Position + bench.State.Attitude.Rotate(new Double3(0.1422, y, 0.1422))).Y - 0.003);
                double before = bench.Total(), height = bench.Centre.Y;
                bench.Pieces.Step(null);
                TestContext.Out.WriteLine($"{material}, {(under ? 2 : 1)} deep: its foot {(top - low) * 1e3:F2} mm in, {bench.Kinetic() * 1e3:F4} mJ after 1 ms");
                if (material == "steel") Assert.That(top - low, Is.LessThan(5e-5), "out of the bricks");
                else Assert.That(top - low, Is.GreaterThan(0.02), "still in the mat");
                Assert.That(bench.Kinetic(), Is.LessThan(1e-5), "it only begins to fall");
            }
        }

        [Test]
        public void APieceDeepInAMatKeepsToItsEnergy()
        {
            // The tube let go 80 mm down in a mat, moving and turning: the mat holds it on its own side, 3 mm off its axis, and it only loses
            // energy. (Friction at the mat's top, 80 mm off it, spun a tube up.)
            var bench = new Bench(World("straw", (new Double3(0, 0.4, 0), new Double3(2, 0.1, 2))), true);
            Quat flat = Turn(new Double3(0, 0, 1), -Math.PI / 2); // the drone over the mat
            Double3 centre = new Double3(0.1422, -0.1185, 0.1422), turn = new Double3(3, 20, 2);
            bench.Drop(1, new FlightState
            {
                Position = new Double3(0, 0.5 - 0.08, 0) - flat.Rotate(centre), Attitude = flat, BodyRate = turn,
                Velocity = new Double3(1, -0.5, 0.2) - flat.Rotate(Double3.Cross(turn, centre)),
            });
            double top = bench.Total(), most = top, spin = 0;
            for (int k = 0; k < 2000; k++)
            {
                bench.Pieces.Step(null);
                most = Math.Max(most, bench.Total());
                spin = Math.Max(spin, bench.State.BodyRate.Length());
            }
            TestContext.Out.WriteLine($"{(most - top) * 1e3:G3} mJ over its start; {spin:F0} rad/s at most; {(0.5 - bench.Centre.Y) * 1e3:F1} mm deep at the end, at {bench.Centre.X:F2}, {bench.Centre.Z:F2} m");
            Assert.That(most - top, Is.LessThan(1e-5), "J");
            Assert.That(0.5 - bench.Centre.Y, Is.EqualTo(0.08).Within(0.02), "it lies where it lay, m deep");
        }

        // ---- One mat, one push -------------------------------------------------------------------------------------------------

        [Test]
        public void OverlappingTilesPressAPieceOnce()
        {
            // The leg's tube laid across a strip of straw 0.1 m wide, its ends clear of it: one tile, and five overlapping ones with one top. One
            // loose mass, the same sink; the known-wrong is pressed by each.
            double Sink(int tiles, bool law)
            {
                var boxes = new (Double3, Double3)[tiles];
                for (int i = 0; i < tiles; i++) boxes[i] = (new Double3(0, 0.5 - 0.0625, 0.01 * (i - (tiles - 1) / 2)), new Double3(0.05, 0.0625, 0.3));
                var bench = new Bench(World("straw", boxes), law);
                bench.Drop(1, new FlightState { Position = new Double3(-0.1185, 0.503 - 0.1422, 0), Attitude = Turn(new Double3(0, 0, 1), Math.PI / 2) });
                for (int k = 0; k < 3000; k++) bench.Pieces.Step(null);
                Assert.That(bench.Pieces.AtRest(0), $"{tiles} tiles: at rest");
                return 0.503 - bench.Centre.Y;
            }
            double one = Sink(1, true), five = Sink(5, true), wrong = Sink(5, false), wrongOne = Sink(1, false);
            TestContext.Out.WriteLine($"one tile {one * 1e6:F1} µm, five {five * 1e6:F1} µm; the known-wrong {wrongOne * 1e6:F1} and {wrong * 1e6:F1} µm");
            Assert.That(five, Is.EqualTo(one).Within(0.02 * one));
            Assert.That(wrong, Is.LessThan(0.6 * wrongOne), "the known-wrong is pressed by each");
        }

        // ---- Its fall and its rest (the hand's section 7) ------------------------------------------------------------------------

        [Test]
        public void ADroppedPieceFallsBouncesAndLies()
        {
            // From 1 m over a steel floor, 6° off level: it reaches the floor at 4.43 m/s, 96 mJ; bounces and tumbles, slides along itself, and
            // stops on its side, its centre its radius up. Not a byte a step.
            var bench = new Bench(World("steel", (new Double3(0, -0.05, 0), new Double3(5, 0.1, 5))), true);
            Quat flat = Turn(new Double3(0, 0, 1), Math.PI / 2 - 0.1);
            bench.Drop(1, new FlightState { Position = new Double3(0, 1.05 + 0.003, 0) - flat.Rotate(new Double3(0.1422, -0.1185, 0.1422)), Attitude = flat });
            double top = bench.Total(), fastest = 0, most = top, height = bench.Centre.Y;
            long bytes = 0;
            int rest = -1;
            for (int k = 0; k < 8000 && rest < 0; k++)
            {
                long before = AllocProbe.Before();
                bench.Pieces.Step(null);
                bytes += AllocProbe.After(before);
                Energy(bench.State, bench.Body, out double speed, out _);
                fastest = Math.Max(fastest, speed);
                most = Math.Max(most, bench.Total());
                if (bench.Pieces.AtRest(0)) rest = k + 1;
            }
            double lies = bench.Centre.Y - 0.05;
            TestContext.Out.WriteLine($"fell {height - 0.05:F3} m to {fastest:F2} m/s; at rest after {rest} ms, its centre {lies * 1e3:F2} mm up, its axis {bench.State.Attitude.Rotate(Up).Y:F4} off level; {bytes} B");
            Assert.That(fastest, Is.EqualTo(4.43).Within(0.08), "the fall's speed");
            Assert.That(most - top, Is.LessThan(1e-6), "it never has more than it fell with, J");
            Assert.That(rest, Is.InRange(300, 8000), "it comes to rest");
            Assert.That(lies, Is.EqualTo(0.003).Within(1e-4), "lying on its side");
            Assert.That(Math.Abs(bench.State.Attitude.Rotate(Up).Y), Is.LessThan(1e-3));
            Assert.That(bytes, Is.Zero);
        }

        // ---- The flights -------------------------------------------------------------------------------------------------------

        // Every piece of a flight: its energy with its height's, and what it gains that no spring of its last 50 ms gave back.
        sealed class Watch
        {
            public int Pieces, NotFinite, Stopped;
            public double Most, MostGain, Fastest;
            public ulong Drone = 14695981039346656037UL;
            readonly Queue<(long Step, double E)>[] _window = new Queue<(long, double)>[LoosePieces.Slots];
            readonly double[] _top = new double[LoosePieces.Slots], _gain = new double[LoosePieces.Slots];
            readonly byte[] _record = new byte[LogFormat.StepSize];

            public void Step(FlightCore core)
            {
                LogFormat.EncodeStep(_record, core.State, default, core.Trace);
                foreach (byte b in _record) Drone = (Drone ^ b) * 1099511628211UL;
                LoosePieces loose = core.Loose;
                Stopped = loose?.Stopped ?? 0;
                for (int i = 0; loose != null && i < LoosePieces.Slots; i++)
                {
                    if (!loose.Active(i)) continue;
                    double e = Energy(loose.State(i), loose.Body(i), out double speed, out double height), total = e + loose.Body(i).Mass * G * height;
                    if (!(total - total == 0))
                    {
                        NotFinite++;
                        continue;
                    }
                    if (_window[i] == null)
                    {
                        _window[i] = new Queue<(long, double)>();
                        _top[i] = total;
                        Pieces++;
                    }
                    Most = Math.Max(Most, e);
                    Fastest = Math.Max(Fastest, speed);
                    _window[i].Enqueue((core.State.Step, total));
                    while (_window[i].Peek().Step < core.State.Step - 50) _window[i].Dequeue();
                    double top = double.NegativeInfinity;
                    foreach ((long, double E) w in _window[i]) top = Math.Max(top, w.E);
                    if (top > _top[i]) _gain[i] += top - _top[i];
                    _top[i] = top;
                    MostGain = Math.Max(MostGain, _gain[i]);
                }
            }
        }

        // The most a piece may have, J: the hand's bar (section 2, the pilot's leg bent to its parting 0.548 J and pressed to its buckling
        // 0.236 J, the skids' 0.568 and 0.187) and the drone's own motion, which no flight here gives a piece more of than 0.25 J.
        const double Bar = 0.79 + 0.25;

        // What a piece may seem to gain over a flight, J (numerical: 2.4 µJ on range #61, 0.2 µJ at most over 100 hard hits' 260 pieces).
        const double Gain = 1e-4;

        // The named flights of the review of 1.13, each on the known-wrong's drone bit for bit: the skids' piece without bound in S04's straw
        // (4e48 J), the pilot's piece that took its face from the drone's side (23 J on model 142), and the worst of 100 hard hits on model 142 (1.4 kJ).
        [TestCase("skids", 61, 100.0)]
        [TestCase("drone", 413, 10.0)]
        [TestCase("hit", 95, 100.0)]
        public void APieceNeverGainsEnergy(string flight, int which, double wrongAtLeast)
        {
            DroneSpec drone = flight == "skids" ? SkidsDrone.Spec() : DroneSpec.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, "assets-src/drone/drone.json")));
            Watch on = flight == "hit" ? Hit(which, true) : Slide(drone, which, 1, true), off = flight == "hit" ? Hit(which, false) : Slide(drone, which, 1, false);
            foreach (Watch w in new[] { on, off })
                TestContext.Out.WriteLine($"{(w == on ? "the law" : "the known-wrong")}: {w.Pieces} pieces, the most {w.Most:G4} J, {w.Fastest:F1} m/s; gained {w.MostGain * 1e3:G4} mJ; {w.NotFinite} steps not finite, {w.Stopped} stopped");
            Assert.That(on.Pieces, Is.GreaterThan(0));
            Assert.That(on.Pieces, Is.EqualTo(off.Pieces), "the same pieces drop");
            Assert.That(on.Drone, Is.EqualTo(off.Drone), "the drone's own records are the known-wrong's bit for bit");
            Assert.That(on.Most, Is.LessThan(Bar), "J");
            Assert.That(on.MostGain, Is.LessThan(Gain), "J");
            Assert.That(on.NotFinite + on.Stopped, Is.Zero);
            Assert.That(off.NotFinite > 0 || off.Most > wrongAtLeast, "the known-wrong throws it");
        }

        [Test]
        public void TheHeaderKeepsTheSwitch()
        {
            FlightSetup setup = LegScenarios.Setup(SkidsDrone.Spec(), ContactScenarios.RepositoryMaterials(out ulong h), h, new LegScenarios.Touch { Seed = 1 });
            var core = new FlightCore(setup);
            foreach (bool law in new[] { true, false })
            {
                setup.Contacts.PieceRelease = law;
                Assert.That(LogHeader.Read(new MemoryStream(LogHeader.For(setup, core).Encode())).Contacts.PieceRelease, Is.EqualTo(law));
            }
        }

        // A log of model 143 read by this build: the same header with the number set back and the contacts entry's last byte cut. It is that model's
        // own to the byte (its pin, golden powered), and reads the switch off.
        [Test]
        public void AModel143HeaderReadsItOff()
        {
            LogHeader header = LogHeaderPinTests.Header("golden powered");
            header.ModelVersion = 143;
            byte[] now = header.Encode();
            var old = new List<byte>(now);
            int at = LogHeader.PrologueSize;
            while (BitConverter.ToUInt16(now, at) != 13) at += 6 + (int)BitConverter.ToUInt32(now, at + 2);
            int size = (int)BitConverter.ToUInt32(now, at + 2);
            old.RemoveAt(at + 6 + size - 1);
            byte[] bytes = old.ToArray();
            BitConverter.GetBytes((uint)(size - 1)).CopyTo(bytes, at + 2);
            BitConverter.GetBytes((uint)(bytes.Length - LogHeader.PrologueSize)).CopyTo(bytes, 12);
            Assert.That((bytes.Length, GoldenFlights.Fnv(0xCBF29CE484222325UL, bytes, 0, bytes.Length)), Is.EqualTo((99917, 0x85CAC25147DC7EC7UL)), "model 143's own header, by its pin");
            LogHeader read = LogHeader.Read(new MemoryStream(bytes));
            Assert.That((read.ModelVersion, read.Contacts.FaceLatch, read.Contacts.PieceRelease), Is.EqualTo((143, true, false)));
            Assert.That(read.Unknown, Is.Empty);
        }

        static Watch Slide(DroneSpec drone, int point, ulong seed, bool law)
        {
            var c = new SweepScenarios.Context(RangeScenarios.World, drone, Wind.WindLevel.Calm) { Edit = s => s.PieceRelease = law };
            var watch = new Watch();
            SweepScenarios.Point at = Array.Find(SweepScenarios.Draw(c.Map, 400, 1, out _), p => p.Index == point);
            SweepScenarios.Fly(c, at, SweepScenarios.Manoeuvre.Slide, seed, replay: false, observe: watch.Step);
            return watch;
        }

        static Watch Hit(int seed, bool law)
        {
            var watch = new Watch();
            StrikeScenarios.HardHit(DroneSpec.Parse(File.ReadAllText(Path.Combine(RangeScenarios.Root, "assets-src/drone/drone.json"))), 0x450F + (ulong)seed,
                s => s.Contacts.PieceRelease = law, null, (core, stick) => watch.Step(core));
            return watch;
        }
    }
}
