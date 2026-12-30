using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w27-pilot-flight 1.13, a latched pair holds a face, not a plane (ContactSpec.FaceLatch: every flight's), and 1.13b's reading of its
    /// depth, its way out along its normal (ContactSpec.ExitDepth: built, off, no flight's), on made states with their hand values
    /// (docs/reviews/w27-contacts.md sections 1.3 and 2.3):
    /// - a part pressed into a box's face deeper than its radius and carried past that face's edge is read on the edge (the box
    ///   grown by the part's radius, along the latched normal: RoundMember.Box) and is free once its core is its radius past it: an
    ///   ordinary break, never a Tunnel, never pressed with nothing under it. How thick the box is plays no part: a part through a
    ///   2 mm plate is held and let go as on a 0.2 m block;
    /// - a pair lost while its part still lies under the face it presses is a Tunnel as before; one lost beside the box is none;
    /// - with the second switch a capsule's latched pair is read at the core point that leaves the box last: its end under a face, its
    ///   crossing on an edge.
    /// The known-wrong each time is model 138's latch (both switches off): the plane went on past the box's edge until the box left the
    /// margin, and a capsule was read over the place it had been latched at. What the first switch does it does alone.
    /// </summary>
    public sealed class FaceLatchTests
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static readonly Double3 X = new Double3(1, 0, 0), Y = new Double3(0, 1, 0), Z = new Double3(0, 0, 1);
        static readonly Double3 Origin = new Double3(0, 3, 0);

        // Model 138's latch; the faces' edges alone (FaceLatch), which the flights have; and the way out with them (ExitDepth), which they don't.
        public enum Latch { Plane, Face, WayOut }

        static void Set(ContactSpec contacts, Latch latch)
        {
            contacts.FaceLatch = latch != Latch.Plane;
            contacts.ExitDepth = latch == Latch.WayOut;
        }

        static ShapeGeometry[] Level((Double3 Centre, Double3 Half)[] boxes) => Array.ConvertAll(boxes,
            b => new ShapeGeometry { Kind = ShapeKind.Box, Center = b.Centre, AxisX = X, AxisY = Y, AxisZ = Z, HalfExtents = b.Half });

        // One shape of the pilot's drone over a floor's runtime boxes of steel (rigid: the part's own spring is the pair's; or of
        // another material), moved pose by pose at no speed, so a step's force is its springs' alone.
        sealed class Bench
        {
            public readonly ContactModel Model;
            public readonly ContactShape Shape;
            public FlightState S;
            public int Tunnels, Breaks;
            public long Allocated;
            public Double3 Moment; // the last force's about the body's origin (its centre of mass here), world, N·m
            readonly StepEvents _events = new StepEvents();
            readonly MassProperties _body, _whole;

            public Bench(Latch latch, string shape, Quat attitude, params (Double3 Centre, Double3 Half)[] boxes) : this(latch, shape, attitude, Origin, "steel", Level(boxes))
            {
            }

            public Bench(Latch latch, string shape, Quat attitude, Double3 start, string material, ShapeGeometry[] shapes, MaterialRow[] rows = null, DroneSpec drone = null,
                (Double3 A, Double3 B)? core = null)
            {
                DroneSpec spec = drone ?? RepositoryDrone.Spec();
                MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong h);
                ContactSpec contacts = spec.BuildContacts(spec.Nominal, rows ?? m, h);
                Set(contacts, latch);
                var world = new FlightWorld(new FloorWorld(0, "belt_bare", "steel", "straw"));
                for (int i = 0; i < shapes.Length; i++) shapes[i].Material = world.Query.MaterialId(material);
                world.Query.AddObject("block", shapes);
                _whole = spec.BuildMass(spec.Nominal).Properties;
                double mass = _whole.Mass;
                Model = new ContactModel(contacts, world, mass, random: new FlightRandom(0x450F));
                int index = Array.FindIndex(contacts.Shapes, x => x.Name == shape);
                Shape = contacts.Shapes[index];
                if (core != null) (Shape.A, Shape.B) = core.Value;
                Model.Reuse(mass, new[] { index }, 1, new[] { Shape });
                _body.Mass = mass;
                S = new FlightState { Attitude = attitude, Position = start };
                Model.Sense(S, ref S, _events);
            }

            /// <summary>The contacts' force on the body where it stands, with no new Sense (world, N): a made pair's first step.</summary>
            public Double3 Force()
            {
                Double3 f = default, moment = default;
                var trace = new StepTrace();
                _events.Clear();
                Model.Forces(ref S, _body, ref f, ref moment, ref trace, _events);
                return f;
            }

            /// <summary>The step a flight takes from here in its passes, no other force on the body, and no new Sense: the contacts' mean force (world, N).</summary>
            public Double3 Passes()
            {
                Double3 force = default, moment = default;
                var trace = new StepTrace();
                FlightState s = S;
                _events.Clear();
                Model.Step(ref s, _whole, ContactModel.SubSteps, ref force, ref moment, ref trace, _events);
                return trace.ContactForce;
            }

            /// <summary>The body put at position: the contacts' force on it there (world, N).</summary>
            public Double3 Step(Double3 position)
            {
                FlightState was = S;
                S.Step++;
                S.Position = position;
                _events.Clear();
                long before = AllocProbe.Before();
                Model.Sense(was, ref S, _events);
                Double3 f = default, moment = default;
                var trace = new StepTrace();
                Model.Forces(ref S, _body, ref f, ref moment, ref trace, _events);
                Moment = S.Attitude.Rotate(moment);
                Allocated += AllocProbe.After(before);
                for (int e = 0; e < _events.Count; e++)
                {
                    if (_events[e].Kind == EventKind.Tunnel) Tunnels++;
                    if (_events[e].Kind == EventKind.ContactBroken) Breaks++;
                }
                return f;
            }
        }

        // motor_fr's can, a sphere of 18.6 mm on its arm's 12 kN/m out of the arm's plane (drone.json), set 20 mm in from the +x edge
        // of a steel box's top, lowered 1 mm a step until it is pressed 23 mm (its core 4.4 mm under the top), then carried 150 mm
        // along +x in steps of 1 mm, thick metres of box or a plate of `thick` under it. Each step's force along y by e, how far the
        // core is past the edge (mm, whole), from 20 mm before it.
        const double Press = 0.023, In = 0.020;
        const int Slid = 150;

        static double[] OffTheEdge(Latch latch, double thick, out Bench bench, out double stiffness, out double radius)
        {
            bench = new Bench(latch, "motor_fr", Quat.Identity, Box(thick, "motor_fr", out Double3 start));
            stiffness = bench.Shape.StiffnessUp;
            radius = bench.Shape.Radius;
            int down = (int)Math.Round((0.010 + Press) * 1000);
            for (int k = 1; k <= down; k++) bench.Step(start - Y * (0.001 * k));
            var along = new double[Slid + 1];
            for (int k = 0; k <= Slid; k++) along[k] = Double3.Dot(bench.Step(start - Y * (0.010 + Press) + X * (0.001 * k)), Y);
            return along;
        }

        // The box under a shape's lower end at the identity attitude, its top 10 mm under the shape and its +x edge In past the
        // shape's core; and where the body starts.
        static (Double3, Double3) Box(double thick, string shape, out Double3 start)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            ContactShape s = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == shape);
            start = Origin;
            Double3 core = Origin + s.A;
            double top = core.Y - s.Radius - 0.010;
            return (new Double3(core.X + In - 0.1, top - thick / 2, core.Z), new Double3(0.1, thick / 2, 0.1));
        }

        // By hand: over the face the plane's depth, 23 mm on 12 kN/m: 276 N. Past the edge by e the can's core lies h = r − 23 mm =
        // −4.4 mm over the top's plane, and its depth along the latched normal is what it must rise to clear the edge, √(r² − e²) − h:
        // 275.7 N at 1 mm, 166.6 N at 16 mm and 109.0 N at 18 mm, the last whole millimetre under r = 18.6 mm. From 19 mm on the can
        // is beside the box and free: one break, no Tunnel. The known-wrong (model 138) keeps the plane's 276 N beside the box until
        // the box leaves the 0.1 m margin, 119 mm past the edge, and logs that as a Tunnel.
        [Test]
        public void PastItsFacesEdgeAPartIsReadOnTheEdgeThenFree([Values(Latch.Face, Latch.WayOut)] Latch latch)
        {
            double[] right = OffTheEdge(latch, 0.2, out Bench bench, out double k, out double r);
            double[] wrong = OffTheEdge(Latch.Plane, 0.2, out Bench old, out _, out _);
            Assert.That((k, r), Is.EqualTo((12000.0, 0.0186)), "the premise: motor_fr's can on its arm (drone.json)");
            double h = r - Press, most = 0, besideRight = 0, besideWrong = 0;
            for (int j = 0; j <= Slid; j++)
            {
                double e = 0.001 * j - In;
                double hand = e <= 0 ? k * Press : e < r ? k * (Math.Sqrt(r * r - e * e) - h) : 0;
                most = Math.Max(most, Math.Abs(right[j] - hand));
                if (e > r)
                {
                    besideRight = Math.Max(besideRight, Math.Abs(right[j]));
                    besideWrong = Math.Max(besideWrong, wrong[j]);
                }
            }
            Print($"a can pressed 23 mm, carried off its box's edge: {right[0]:F1} N over the face, {right[21]:F1} N 1 mm past the edge, {right[36]:F1} N at 16 mm, "
                + $"{right[38]:F1} N at 18 mm, {besideRight:F1} N at most from 19 mm on; {bench.Breaks} break, {bench.Tunnels} tunnels, {bench.Allocated} B. "
                + $"Model 138's plane: {besideWrong:F1} N beside the box, {old.Tunnels} tunnel");
            Assert.That(most, Is.LessThan(1e-9 * k * Press), "over the face the plane's depth, on its edge √(r² − e²) − h, past it nothing");
            Assert.That(besideRight, Is.Zero, "beside the box nothing presses the can");
            Assert.That((bench.Breaks, bench.Tunnels), Is.EqualTo((1, 0)), "slid off the face's edge: a break, no Tunnel");
            Assert.That(bench.Allocated, Is.Zero, "the steps allocate nothing");
            Assert.That(besideWrong, Is.EqualTo(k * Press).Within(1e-9 * k * Press), "the known-wrong: the plane presses on beside the box");
            Assert.That(old.Tunnels, Is.EqualTo(1), "the known-wrong: the box's leaving the margin is logged as a Tunnel");
        }

        // The can pressed 23 mm and carried 18 mm past the edge in the same way, still on it (109.0 N by hand), and 19 mm, let go: the step a
        // flight takes from there, in its four passes, with no other force on the drone. On the edge the first pass finds the 109 N; let go, none does.
        // The known-wrong read the plane it had been let go of in every pass after the first (in 6 of 8 hard hits looked at, a slack
        // blade 7 mm under its old plane: 1.3 kN for that one step).
        [Test]
        public void LetGoBesideTheBoxNoPassReadsItsPlaneAgain([Values(Latch.Face, Latch.WayOut)] Latch latch)
        {
            Double3 At(int past)
            {
                var bench = new Bench(latch, "motor_fr", Quat.Identity, Box(0.2, "motor_fr", out Double3 start));
                int down = (int)Math.Round((0.010 + Press) * 1000), along = (int)Math.Round(In * 1000) + past;
                for (int k = 1; k <= down; k++) bench.Step(start - Y * (0.001 * k));
                for (int k = 1; k <= along; k++) bench.Step(start - Y * (0.010 + Press) + X * (0.001 * k));
                return bench.Passes();
            }
            Double3 on = At(18), off = At(19);
            Print($"a can 18 mm past its box's edge: {on.Y:F1} N over the step's passes; 19 mm, let go: {off.Length():F1} N");
            Assert.That(on.Y, Is.GreaterThan(50), "the premise: on the edge the passes bear it");
            Assert.That(off.Length(), Is.Zero, "beside the box no pass presses it");
        }

        // The can pressed 23 mm, carried 25 mm past the edge (beside the box and clear of it: its latch let go), then brought back
        // at that height until it is 3 mm into the box's side. It meets the side as any part outside the box does: by hand 3 mm on the
        // arm's 200 kN/m in its plane, 600 N out of the side, and nothing along the top's normal. The known-wrong presses it up with
        // the plane's 276 N all the way, and has no touch of the side.
        [Test]
        public void BesideTheBoxAPartMeetsItsSideAfresh([Values(Latch.Face, Latch.WayOut)] Latch latch)
        {
            Double3 Back(Latch mode, out double across)
            {
                var bench = new Bench(mode, "motor_fr", Quat.Identity, Box(0.2, "motor_fr", out Double3 start));
                across = bench.Shape.Stiffness;
                int down = (int)Math.Round((0.010 + Press) * 1000);
                for (int k = 1; k <= down; k++) bench.Step(start - Y * (0.001 * k));
                Double3 pressed = start - Y * (0.010 + Press);
                for (int k = 1; k <= 45; k++) bench.Step(pressed + X * (0.001 * k));
                Double3 f = default;
                for (int k = 1; k <= 10; k++) f = bench.Step(pressed + X * (0.045 - 0.001 * k + (k == 10 ? 0.0006 : 0)));
                Assert.That(bench.Tunnels, Is.Zero);
                return f;
            }
            Double3 right = Back(latch, out double stiffness), wrong = Back(Latch.Plane, out _);
            Print($"a can slid off its box and brought back 3 mm into its side: {right.X:F1} N out of the side, {right.Y:F1} N along the top's normal; "
                + $"model 138's plane: {wrong.X:F1} N and {wrong.Y:F1} N");
            Assert.That(stiffness, Is.EqualTo(200000.0), "the premise: the arm's stiffness in its plane (drone.json)");
            Assert.That(right.X, Is.EqualTo(stiffness * 0.003).Within(1e-9 * stiffness * 0.003), "the side bears it by its own overlap");
            Assert.That(right.Y, Is.EqualTo(0).Within(1e-6), "nothing along the top's normal");
            Assert.That(wrong.Y, Is.GreaterThan(200), "the known-wrong: the plane presses it still");
        }

        // The same can on a 2 mm steel plate: pressed 23 mm its core is 2.4 mm past the plate's far face, out of the box, and the
        // latch holds it (through, under its face). The plate is rigid and the 23 mm are the arm's give, so the plate bears the can as
        // the 0.2 m block does, step for step: over the face, on its edge and beside it.
        [Test]
        public void HowThickTheBoxIsPlaysNoPart([Values(Latch.Face, Latch.WayOut)] Latch latch)
        {
            double[] block = OffTheEdge(latch, 0.2, out _, out double k, out _);
            double[] plate = OffTheEdge(latch, 0.002, out Bench bench, out _, out _);
            double most = 0;
            for (int j = 0; j <= Slid; j++) most = Math.Max(most, Math.Abs(plate[j] - block[j]));
            Print($"on a 2 mm plate: {plate[0]:F1} N over the face, {plate[36]:F1} N 16 mm past its edge, at most {most:E1} N off the 0.2 m block's; "
                + $"{bench.Breaks} break, {bench.Tunnels} tunnels");
            Assert.That(plate[0], Is.EqualTo(k * Press).Within(1e-9 * k * Press), "the premise: through the plate, held by its face");
            Assert.That(most, Is.LessThan(1e-9 * k * Press), "the plate's force is the block's at every step");
            Assert.That((bench.Breaks, bench.Tunnels), Is.EqualTo((1, 0)));
        }

        // The can pressed 23 mm and carried 10 mm past the edge, then raised 25 mm in steps of 1 mm: its core crosses the top's plane
        // on the way. By hand it stays on the edge, read along the normal it was pressed by: k·(√(r² − e²) − h) with e = 10 mm and h
        // from −4.4 mm up, 241.0 N at the start and nothing from h = 15.7 mm, where it clears the edge; across the normal only what
        // friction can hold. The known-wrong keeps the plane to h = 0 and then hands the can to the query's nearest point, the edge:
        // 8.6 mm of overlap its give had made, read on the arm's 200 kN/m in its plane, 1.6 kN sideways in one step.
        [Test]
        public void OnItsEdgeAPartThatRisesIsReadAlongTheNormalItWasPressedBy([Values(Latch.Face, Latch.WayOut)] Latch latch)
        {
            const double past = 0.010;
            (double[] Up, double[] Across) Rise(Latch mode, out double k, out double r)
            {
                var bench = new Bench(mode, "motor_fr", Quat.Identity, Box(0.2, "motor_fr", out Double3 start));
                k = bench.Shape.StiffnessUp;
                r = bench.Shape.Radius;
                int down = (int)Math.Round((0.010 + Press) * 1000), along = (int)Math.Round((In + past) * 1000);
                for (int j = 1; j <= down; j++) bench.Step(start - Y * (0.001 * j));
                Double3 pressed = start - Y * (0.010 + Press);
                for (int j = 1; j <= along; j++) bench.Step(pressed + X * (0.001 * j));
                var up = new double[26];
                var across = new double[26];
                for (int j = 0; j <= 25; j++)
                {
                    Double3 f = bench.Step(pressed + X * (In + past) + Y * (0.001 * j));
                    up[j] = Double3.Dot(f, Y);
                    across[j] = Double3.Dot(f, X);
                }
                Assert.That(bench.Tunnels, Is.Zero);
                return (up, across);
            }
            (double[] up, double[] across) = Rise(latch, out double stiffness, out double radius);
            (double[] wrongUp, double[] wrongAcross) = Rise(Latch.Plane, out _, out _);
            double friction = Array.Find(ContactScenarios.RepositoryMaterials(out _), x => x.Name == "steel").StaticFriction, most = 0, kick = 0;
            for (int j = 0; j <= 25; j++)
            {
                double h = radius - Press + 0.001 * j, hand = stiffness * Math.Max(Math.Sqrt(radius * radius - past * past) - h, 0);
                most = Math.Max(most, Math.Abs(up[j] - hand));
                Assert.That(Math.Abs(across[j]), Is.LessThanOrEqualTo(friction * up[j] + 1e-9), $"raised {j} mm: across the normal only what friction holds");
                kick = Math.Max(kick, Math.Abs(wrongAcross[j]));
            }
            Print($"a can 10 mm past the edge, raised: {up[0]:F1} N at the start, {up[5]:F1} N 5 mm up, {up[15]:F1} N at 15 mm, {up[16]:F1} N at 16 mm; "
                + $"model 138 hands it to the corner: {kick:F0} N sideways at most ({wrongUp[5]:F1} N up and {wrongAcross[5]:F0} N across 5 mm up)");
            Assert.That(most, Is.LessThan(1e-9 * stiffness * Press), "on the edge, along the latched normal, until it is clear of it");
            Assert.That(kick, Is.GreaterThan(1000), "the known-wrong: the corner takes it on the arm's stiffness in its plane");
        }

        // arm_fr_a's edge (3 mm, level) pressed 4.97 mm into a steel box's top across its corner, 45° to both edges, 85 mm of it over the box,
        // then carried out over the corner, square to itself, in steps of 1 mm. By hand it bears k·4.97 mm = 89.5 N while any of it lies over
        // the box, to 42.4 mm (60 mm/√2): a pair ends with its face, not with the place it was latched at. That place's nearest core point is
        // past an edge from the first step on, and by more than the radius from the fifth.
        [Test]
        public void WhileAnyOfItsCoreLiesUnderTheFaceAPartIsBorne([Values(Latch.Face, Latch.WayOut)] Latch latch)
        {
            const double press = 0.00497, over = 0.002, side = 0.2, chord = 0.060;
            DroneSpec spec = RepositoryDrone.Spec();
            ContactShape arm = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == "arm_fr_a");
            Double3 mid = (arm.A + arm.B) * 0.5, u = arm.B - arm.A;
            u = u * (1 / u.Length());
            Double3 w = Double3.Cross(u, Y), x1 = (w + u) * Math.Sqrt(0.5), z1 = (w - u) * Math.Sqrt(0.5);
            Double3 corner = Origin + mid - Y * (arm.Radius + over) + (x1 + z1) * (chord / 2);
            var box = new ShapeGeometry { Kind = ShapeKind.Box, AxisX = x1, AxisY = Double3.Cross(z1, x1), AxisZ = z1, HalfExtents = new Double3(side, side, side) };
            box.Center = corner - (x1 + z1 + Y) * side;
            Assert.That((box.AxisY - Y).Length() * (box.AxisY + Y).Length(), Is.LessThan(1e-12), "the premise: the box stands level");
            var bench = new Bench(latch, "arm_fr_a", Quat.Identity, Origin, "steel", new[] { box });
            for (int j = 1; j <= 17; j++) bench.Step(Origin - Y * ((over + press) * j / 17));
            double hand = arm.StiffnessUp * press, most = 0;
            Double3 f = default;
            for (int j = 0; j <= 42; j++)
            {
                f = bench.Step(Origin - Y * (over + press) + w * (0.001 * j));
                most = Math.Max(most, (f - Y * hand).Length());
            }
            Print($"an arm pressed 4.97 mm across a box's corner and carried out over it: {f.Y:F1} N with 0.8 mm of it left over the box (by hand {hand:F1}), at most {most:E1} N off");
            Assert.That(most, Is.LessThan(1e-9 * hand), "borne by the face while any of it lies over it");
            Assert.That(bench.Tunnels + bench.Breaks, Is.Zero);
        }

        // What a Tunnel still is: the can through the 2 mm plate, held under its face, taken away in one step. Straight on through,
        // 0.5 m past the plate, it was lost while under the face it pressed: a Tunnel, with the rule and without. Sideways, 0.5 m
        // along the plate's plane past its edge, it left the face by its edge: none with the rule, and model 138 logged one.
        [Test]
        public void APairLostUnderItsFaceIsATunnelAndBesideItNone([Values] Latch latch)
        {
            bool faceLatch = latch != Latch.Plane;
            int Lost(Double3 by)
            {
                var bench = new Bench(latch, "motor_fr", Quat.Identity, Box(0.002, "motor_fr", out Double3 start));
                int down = (int)Math.Round((0.010 + Press) * 1000);
                for (int k = 1; k <= down; k++) bench.Step(start - Y * (0.001 * k));
                Assert.That(bench.Tunnels, Is.Zero);
                bench.Step(start - Y * (0.010 + Press) + by);
                return bench.Tunnels;
            }
            int through = Lost(-Y * 0.5), beside = Lost(X * 0.5);
            Print($"{(faceLatch ? "a face" : "model 138's plane")}: lost under the face {through} tunnel, lost beside the box {beside}");
            Assert.That(through, Is.EqualTo(1), "lost under the face it pressed: a Tunnel");
            Assert.That(beside, Is.EqualTo(faceLatch ? 0 : 1), faceLatch ? "lost beside the box: it left by the face's edge" : "the known-wrong: a Tunnel beside the box");
        }

        // arm_fr_a's edge (a capsule of 3 mm, 18 kN/m out of the arm's plane and 310 kN/m in it), the drone tilted so that it slopes
        // 30° down to its outer end, over a steel block 2 m across: lowered until that end is 7 mm in the top (its core 4 mm in),
        // then carried 40 mm level, the way the end points, in steps of 1 mm. The end stays 7 mm in, so by hand the pair carries
        // k·7 mm along the top's normal with k = 1/(cos²30°/18,000 + sin²30°/310,000) = 23,544 N/m: 164.8 N at every step. The same
        // through a 2 mm plate, which the edge crosses (the end's core 2 mm past its far face), and the same set down there with no
        // first touch, from its first step. The known-wrong reads the capsule over the place the plane was taken at: 6 mm at once
        // (the end's 4 mm of core by cos² 30°), then a point the end leaves behind, 0.43 mm higher with each millimetre. It loses
        // the block after 14 mm and carries nothing from there, the end still 7 mm in.
        [Test]
        public void ACapsulesLatchedPairIsReadAtItsEndUnderAFace()
        {
            const double tilt = Math.PI / 6, depth = 0.007;
            double[] Slide(Latch latch, double thick, bool setDown, out double k, string material = "steel", Action<Bench> made = null)
            {
                Double3 u = new Double3(1, 0, 1) * (1 / Math.Sqrt(2)), axis = new Double3(-1, 0, 1) * (1 / Math.Sqrt(2));
                var q = new Quat(axis.X * Math.Sin(-tilt / 2), 0, axis.Z * Math.Sin(-tilt / 2), Math.Cos(tilt / 2));
                DroneSpec spec = RepositoryDrone.Spec();
                ContactShape arm = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == "arm_fr_a");
                Double3 end = Origin + q.Rotate(arm.B), pressed = Origin - Y * (0.010 + depth);
                Assert.That(q.Rotate(arm.B - arm.A).Y / (arm.B - arm.A).Length(), Is.EqualTo(-0.5).Within(1e-12), "the premise: the edge slopes 30° down to its outer end");
                double top = end.Y - arm.Radius - 0.010;
                var bench = new Bench(latch, "arm_fr_a", q, setDown ? pressed : Origin, material, Level(new[] { (new Double3(end.X, top - thick / 2, end.Z), new Double3(1, thick / 2, 1)) }));
                made?.Invoke(bench);
                Double3 n = q.InverseRotate(Y);
                k = 1 / (n.Y * n.Y / arm.StiffnessUp + (1 - n.Y * n.Y) / arm.Stiffness);
                int down = (int)Math.Round((0.010 + depth) * 1000);
                for (int j = 1; !setDown && j <= down; j++) bench.Step(Origin - Y * (0.001 * j));
                var along = new double[41];
                for (int j = 0; j <= 40; j++) along[j] = Double3.Dot(bench.Step(pressed + u * (0.001 * j)), Y);
                Assert.That(bench.Tunnels, Is.Zero);
                return along;
            }
            double[] right = Slide(Latch.WayOut, 0.5, false, out double stiffness), wrong = Slide(Latch.Plane, 0.5, false, out _);
            double hand = stiffness * depth, most = 0;
            foreach (double[] run in new[] { right, Slide(Latch.WayOut, 0.002, false, out _), Slide(Latch.WayOut, 0.5, true, out _), Slide(Latch.WayOut, 0.002, true, out _) })
                foreach (double f in run) most = Math.Max(most, Math.Abs(f - hand));
            double down = Slide(Latch.Plane, 0.5, true, out _)[0];
            Print($"an arm's edge 30° down, its end 7 mm in a block and carried 40 mm on: {right[0]:F1} N at the start, {right[40]:F1} N at the end "
                + $"(by hand {hand:F1} N on {stiffness:F0} N/m); read over its plane's place: {wrong[0]:F1} N, {wrong[6]:F1} N after 6 mm, {wrong[40]:F1} N at the end, "
                + $"{down:F1} N set down there");
            Assert.That(stiffness, Is.EqualTo(23544).Within(1), "the premise: the edge's stiffness along the top's normal");
            Assert.That(most, Is.LessThan(1e-9 * hand), "the end's 7 mm at every step: on the block, through the plate, lowered or set down");
            Assert.That(Slide(Latch.Face, 0.5, false, out _), Is.EqualTo(wrong), "the faces' edges alone leave the reading under a face as it was, to the bit");
            Assert.That(wrong[0], Is.LessThan(0.9 * hand), "the known-wrong: read up the slope from the end it stands on");
            Assert.That(wrong[40], Is.Zero, "the known-wrong: nothing carries the end, 7 mm in the block");
            Assert.That(down, Is.LessThan(0.9 * hand), "the known-wrong: set down there, read up the slope too");

            // The same end in a block of straw (a layer: no face is taken from the body's side, so a pair found with its core in the
            // straw starts unlatched): set down there it carries what it carries lowered there, from the step the pair is made in.
            double first = 0, lowered = Slide(Latch.WayOut, 0.5, false, out _, "straw")[0];
            double set = Slide(Latch.WayOut, 0.5, true, out _, "straw", b => first = Double3.Dot(b.Force(), Y))[0];
            Print($"in straw: {lowered:F3} N lowered, {set:F3} N set down, {first:F3} N in the step its pair is made");
            Assert.That(lowered, Is.GreaterThan(0), "the premise: the straw bears the end");
            Assert.That(set, Is.EqualTo(lowered).Within(1e-9 * lowered), "set down in the straw it is read at the end too");
            Assert.That(first, Is.EqualTo(lowered).Within(1e-9 * lowered), "a new pair found with its core in the straw is read at the end at once");
        }

        // arm_fr_a's edge (3 mm, 174 mm long), level across the edge of a steel box that points straight up, 45° to each face beside it, the
        // box's edge under the arm's middle: pressed 4.97 mm down on it, then rocked about its point there, a degree a step to 10°. By hand
        // the overlap at the edge stays 4.97 mm and only the arm's stiffness along the normal turns with it, k(θ) = 1/(cos²θ/18,000 +
        // sin²θ/310,000): 89.5 N level, 92.1 N at 10°, borne at the edge, so with no moment about it. Two known-wrongs: model 138 reads
        // 3 + 1.97·cos²θ, 4.91 mm and 91.0 N; and this unit's first reading, the core point lowest along the normal, took the arm's low
        // end, 87 mm off the edge and over the face beside it where nothing touches: 4.97 + 87·sin θ, 20.1 mm and 372 N at 10°, and level a
        // moment of 7.8 N·m that is not there.
        [Test]
        public void AnArmRockedOverABoxesEdgeKeepsItsOverlapThere()
        {
            const double press = 0.00497, over = 0.002, side = 0.2;
            DroneSpec spec = RepositoryDrone.Spec();
            ContactShape arm = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == "arm_fr_a");
            Double3 mid = (arm.A + arm.B) * 0.5, u = arm.B - arm.A;
            double length = u.Length();
            u = u * (1 / length);
            Assert.That((arm.Radius, arm.StiffnessUp, arm.Stiffness), Is.EqualTo((0.003, 18000.0, 310000.0)), "the premise: the arm's edge (drone.json)");
            Assert.That(u.Y, Is.EqualTo(0).Within(1e-12), "the premise: level");
            Double3 ridge = new Double3(u.Z, 0, -u.X), edge = Origin + mid - Y * (arm.Radius + over);
            double c45 = Math.Sqrt(0.5);
            (Double3[] Force, Double3[] Moment, Double3[] At) Rock(Latch latch)
            {
                Double3 ax = (u + Y) * c45, ay = (Y - u) * c45;
                var box = new ShapeGeometry { Kind = ShapeKind.Box, AxisX = ax, AxisY = ay, AxisZ = Double3.Cross(ax, ay), HalfExtents = new Double3(side, side, side),
                    Center = edge - (ax + ay) * side };
                var bench = new Bench(latch, "arm_fr_a", Quat.Identity, Origin, "steel", new[] { box });
                Double3[] f = new Double3[11], m = new Double3[11], at = new Double3[11];
                for (int j = 1; j <= 17; j++) f[0] = bench.Step(Origin - Y * ((over + press) * j / 17));
                m[0] = bench.Moment;
                at[0] = bench.S.Position;
                for (int d = 1; d <= 10; d++)
                {
                    double half = d * Math.PI / 360;
                    bench.S.Attitude = new Quat(ridge.X * Math.Sin(half), ridge.Y * Math.Sin(half), ridge.Z * Math.Sin(half), Math.Cos(half));
                    f[d] = bench.Step(Origin - Y * (over + press) + mid - bench.S.Attitude.Rotate(mid));
                    m[d] = bench.Moment;
                    at[d] = bench.S.Position;
                }
                Assert.That(bench.Tunnels + bench.Breaks, Is.Zero);
                return (f, m, at);
            }
            (Double3[] right, Double3[] moment, Double3[] where) = Rock(Latch.WayOut);
            (Double3[] wrong, _, _) = Rock(Latch.Plane);
            double K(int d) => 1 / (Math.Pow(Math.Cos(d * Math.PI / 180), 2) / arm.StiffnessUp + Math.Pow(Math.Sin(d * Math.PI / 180), 2) / arm.Stiffness);
            double low = press + length / 2 * Math.Sin(Math.PI / 18), most = 0, turn = 0, old = 0;
            for (int d = 0; d <= 10; d++)
            {
                most = Math.Max(most, (right[d] - Y * (K(d) * press)).Length());
                turn = Math.Max(turn, (moment[d] - Double3.Cross(edge - where[d], right[d])).Length());
                old = Math.Max(old, Math.Abs(wrong[d].Y - K(d) * (arm.Radius + (press - arm.Radius) * Math.Pow(Math.Cos(d * Math.PI / 180), 2))));
            }
            Print($"an arm pressed 4.97 mm across a box's edge: {right[0].Y:F1} N level, {right[10].Y:F1} N rocked 10° (by hand {K(10) * press:F1}), {turn:E1} N·m off the edge; "
                + $"model 138 {wrong[10].Y:F1} N; at its lowest point it would read {low * 1e3:F1} mm, {K(10) * low:F0} N, and level a moment of {K(0) * press * length / 2:F1} N·m");
            Assert.That(most, Is.LessThan(1e-9 * K(10) * press), "4.97 mm at the edge at every angle, straight up");
            Assert.That(turn, Is.LessThan(1e-9), "borne at the edge: no moment about it");
            Assert.That(old, Is.LessThan(1e-6), "the known-wrong: model 138's 3 + 1.97·cos²θ");
            Assert.That(K(10) * low, Is.EqualTo(372).Within(1), "the known-wrong: the lowest point's, by hand");
        }

        // A part lying across the seam of two tiles 125 mm thick, found in them with no first touch: 12.6 mm under their tops at its outer end
        // and deeper by a dip d of 2 to 40 mm at its inner, 181.2 mm of it in the outer tile and 38.8 in the next. It lies where the skids' drone's half-skid lies
        // (skid_fl, 220 mm, its inner end under the body's middle), on an arm's edge's spring (3 mm, 18 kN/m up and 310 along), so each tile's
        // force is its own; on S04's straw as a bare spring (no layer's law, so LayerFace gives it no face), and 0.2 m nearer the body on steel,
        // where the line from the body's middle comes to it through the tile's end (BodySide's rule for a rigid box). By hand each tile
        // bears it up by its top, the way it leaves that tile soonest: the outer 3 + 12.6 + d·181.2/220, the next 3 + 12.6 + d, and nothing
        // presses it along itself. In the straw the query names the face nearest the core's deepest place in the tile, and in the outer tile that is where
        // its end is as near as its top: which of the two it names turns on the search's last step, so 20 dips are laid, each turned 0.1 rad on. Known-wrongs: where it names the
        // end, square to the part, and always on steel, model 138 presses the part along itself by its radius and more; and this unit's first reading took that end too, and its way out by it, 181.2 + 3 = 184.2 mm (169 mm in a
        // step of RangeContactTests.OnS04sStrawItSinksIntoTheMat's flight on lawless straw: the leg broke and the drone tipped).
        // With only 1.3 mm of the part in the outer tile the tile's end is its soonest way out by far, and it leads into the next tile: still up.
        [TestCase("straw", 0, 0.1812)]
        [TestCase("steel", 0.2, 0.1812)]
        [TestCase("straw", 0, 0.0013)]
        [TestCase("steel", 0.2, 0.0013)]
        public void APartAcrossTwoTilesSeamIsBorneByTheirTops(string material, double raised, double first)
        {
            const double under = 0.0126, thick = 0.125;
            DroneSpec spec = SkidsDrone.Spec();
            MaterialRow[] rows = GoldenFlights.WithoutTheAreaLaws();
            ContactShape[] shapes = spec.BuildContacts(spec.Nominal, rows, 0).Shapes;
            ContactShape skid = Array.Find(shapes, x => x.Name == "skid_fl"), arm = Array.Find(shapes, x => x.Name == "arm_fl_a");
            double length = (skid.B - skid.A).Length();
            Assert.That((length, skid.B.Y - skid.A.Y), Is.EqualTo((0.22, 0.0)), "the premise: a level half-skid of 220 mm (drone_skids.json)");
            // The body turned by yaw, the tiles square to the part; the force up and along the part.
            (double Up, double Along, double Off) Lie(Latch latch, string shape, double dip, double yaw)
            {
                var q = new Quat(0, Math.Sin(yaw / 2), 0, Math.Cos(yaw / 2));
                Double3 u = q.Rotate((skid.B - skid.A) * (1 / length)), across = Double3.Cross(Y, u), at = skid.A + Y * raised, a = Origin + q.Rotate(at);
                ShapeGeometry Tile(double from, double to) => new ShapeGeometry { Kind = ShapeKind.Box, AxisX = across, AxisY = Y, AxisZ = u,
                    HalfExtents = new Double3(0.2, thick / 2, (to - from) / 2), Center = a + u * ((from + to) / 2) + Y * (under - thick / 2) };
                Double3 f = new Bench(latch, shape, q, Origin, material, new[] { Tile(first - 1, first), Tile(first, first + 1) }, rows, spec, (at, skid.B + Y * (raised - dip))).Force();
                return (f.Y, Double3.Dot(f, u), (f - Y * f.Y).Length());
            }
            MaterialRow row = Array.Find(rows, x => x.Name == material);
            double k = row.Rigid ? arm.StiffnessUp : 1 / (1 / arm.StiffnessUp + 1 / row.Stiffness), r = arm.Radius, along = row.Rigid ? arm.Stiffness : 1 / (1 / arm.Stiffness + 1 / row.Stiffness);
            double off = 0, pressed = 0, itself = 0;
            int ends = 0;
            for (int j = 1; j <= 20; j++)
            {
                double dip = 0.002 * j, hand = k * (r + under + dip * first / length + r + under + dip);
                var right = Lie(Latch.WayOut, "arm_fl_a", dip, 0.1 * j);
                var wrong = Lie(Latch.Plane, "arm_fl_a", dip, 0.1 * j);
                var half = Lie(Latch.WayOut, "skid_fl", dip, 0.1 * j);
                off = Math.Max(off, Math.Max(Math.Abs(right.Up - hand), right.Off) / hand);
                itself = Math.Max(itself, half.Off / half.Up);
                Assert.That(half.Up, Is.GreaterThan(0), "the half-skid on its leg is borne up");
                if (!(Math.Abs(wrong.Along) > 1e-3 * hand)) continue;
                ends++;
                pressed = Math.Max(pressed, Math.Abs(wrong.Along));
            }
            Print($"a part across the seam of two {material} tiles, 20 dips: up by both tops within {off:E1} of the hand's, the half-skid itself with {itself:E1} of its load along it; "
                + $"model 138 presses it along itself at {ends} dips, by {pressed:F2} N; the way out by the tile's end would press it by {along * (first + r):F1} N");
            Assert.That(off, Is.LessThan(1e-9), "each tile bears it up by its top");
            Assert.That(itself, Is.LessThan(1e-9), "the half-skid too, and not along itself");
            Assert.That(ends, Is.GreaterThan(0), "the premise: the tile's end is named at some dip");
            Assert.That(pressed, Is.GreaterThan(along * r), "the known-wrong: pressed along itself by more than its radius");
        }

        // The same part level at the end of one steel tile with nothing beside it, 1.3 mm of its outer end in the tile and 12.6 mm under the top:
        // by hand it leaves by the tile's end, 3 + 1.3 = 4.3 mm along itself on 310 kN/m, 1,333 N, not by the top, 15.6 mm.
        [Test]
        public void APartAtALoneTilesEndLeavesByTheEnd()
        {
            const double under = 0.0126, first = 0.0013, thick = 0.125;
            DroneSpec spec = RepositoryDrone.Spec();
            ContactShape arm = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == "arm_fl_a");
            Double3 outer = new Double3(-0.1, -0.05, -0.22), inner = new Double3(-0.1, -0.05, 0), a = Origin + outer; // the part points along +z, in to the body
            var tile = (new Double3(a.X, a.Y + under - thick / 2, a.Z + first - 0.5), new Double3(0.2, thick / 2, 0.5));
            Double3 f = new Bench(Latch.WayOut, "arm_fl_a", Quat.Identity, Origin, "steel", Level(new[] { tile }), core: (outer, inner)).Force();
            double hand = arm.Stiffness * (arm.Radius + first);
            Print($"a part 1.3 mm in a lone tile's end: {f.Z:F1} N out by the end (by hand {hand:F1}), {f.Y:F1} N up");
            Assert.That((f - Z * hand).Length(), Is.LessThan(1e-9 * hand), "out by the end, the way it leaves the tile soonest");
        }

        // arm_fr_a's edge (3 mm, level) set down in a 2 mm steel plate under the body, its core 1.6 mm under the top, past the plate's middle:
        // the query's nearest face is the far one, 0.4 mm on. The drone is never inside a rigid shape, so its way out is the body's side's: by
        // hand up, 3 + 1.6 = 4.6 mm on 18 kN/m, 82.8 N, not 61.2 N down.
        [Test]
        public void APartFoundPastAThinPlatesMiddleLeavesToTheBodysSide()
        {
            const double thick = 0.002, under = 0.0016;
            DroneSpec spec = RepositoryDrone.Spec();
            ContactShape arm = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == "arm_fr_a");
            Double3 low = new Double3(0, -0.1, 0), mid = Origin + low + (arm.A + arm.B) * 0.5;
            Double3 Found(Latch latch) => new Bench(latch, "arm_fr_a", Quat.Identity, Origin, "steel", Level(new[] { (mid + Y * (under - thick / 2), new Double3(0.5, thick / 2, 0.5)) }),
                core: (arm.A + low, arm.B + low)).Force();
            Double3 f = Found(Latch.WayOut), line = Found(Latch.Plane);
            double hand = arm.StiffnessUp * (arm.Radius + under);
            Print($"an arm found 1.6 mm under the top of a 2 mm plate: {f.Y:F1} N (by hand {hand:F1} up); model 138 {line.Y:F1} N");
            Assert.That((f - Y * hand).Length(), Is.LessThan(1e-9 * hand), "out by the face the body's side sees");
        }

        // The skids' drone's leg tube (5 mm), upright, lowered into 125 mm of S04's straw until its end is 95 mm in. By hand the straw under
        // an end cap by the mat's law is 570.9 N/m, in series with the tube's own 6,600 N/m along it 525.4 N/m, on the end's whole depth:
        // 10.5 N at 20 mm, 23.6 N at 45 mm, 49.9 N at 95 mm. The known-wrong (model 138, an older fault of the latch's reading, P1's): the
        // plane's point is where the core went in, the core point nearest it rises up the tube as the tube goes down, and the pair reads the
        // tube's radius, 5.00 mm and 2.63 N, however deep the tube is pushed.
        [Test]
        public void AnUprightTubeIsReadAtItsEndHoweverDeep()
        {
            DroneSpec spec = SkidsDrone.Spec();
            MaterialRow straw = Array.Find(ContactScenarios.RepositoryMaterials(out ulong h), x => x.Name == "straw");
            ContactShape tube = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out h), h).Shapes, x => x.Name == "leg_fl");
            Double3 axis = tube.B - tube.A, end = axis.Y < 0 ? tube.B : tube.A;
            Assert.That(Math.Abs(axis.Y) / axis.Length(), Is.EqualTo(1).Within(1e-12), "the premise: the tube stands upright");
            double[] Lower(Latch latch)
            {
                const double thick = 0.125;
                Double3 foot = Origin + end - Y * (tube.Radius + 0.001);
                var bench = new Bench(latch, "leg_fl", Quat.Identity, Origin, "straw", Level(new[] { (foot - Y * (thick / 2), new Double3(0.5, thick / 2, 0.5)) }), null, spec);
                var up = new double[96];
                for (int j = 0; j <= 95; j++) up[j] = bench.Step(Origin - Y * (0.001 * (j + 1))).Y;
                return up;
            }
            double[] right = Lower(Latch.WayOut), wrong = Lower(Latch.Plane);
            // The mat's law on the cap: 490 N/m of the reference foot by the ratio of the areas half way down, (π·r/2 + D)(2r + D) to π/4·(0.015 + D)².
            double d = SoilScenarios.MatDepth, r = tube.Radius;
            double cap = straw.Stiffness * (Math.PI * r / 2 + d) * (2 * r + d) / (Math.PI / 4 * (0.015 + d) * (0.015 + d)), k = 1 / (1 / cap + 1 / tube.StiffnessUp), most = 0;
            for (int j = 0; j <= 95; j++) most = Math.Max(most, Math.Abs(right[j] - k * 0.001 * j));
            Print($"a tube upright in straw ({cap:F1} N/m under its end, {k:F1} with its own): {right[20]:F2} N at 20 mm, {right[45]:F2} N at 45 mm, {right[95]:F2} N at 95 mm (by hand "
                + $"{k * 0.095:F2}); model 138 {wrong[20]:F2}, {wrong[45]:F2} and {wrong[95]:F2} N");
            Assert.That(most, Is.LessThan(1e-9 * k), "the end's whole depth at every step");
            Assert.That(wrong[95], Is.EqualTo(k * r).Within(1e-9 * k), "the known-wrong: its radius, for ever");
        }

        // What the rule leaves alone: the can brought down slantwise onto the top's face, 1 mm down and 1.95 mm out a step, so that it
        // first touches the face half a millimetre short of the edge (latched on the face for that step, as every first touch is)
        // and is past the edge in the next, its core over the face's plane, and on until it is clear. Its core never was in the
        // box, so from that step it is the query's ordinary contact on the edge: the forces with the rule and without are the same,
        // to the bit.
        [Test]
        public void AFirstTouchCarriedPastTheEdgeIsAnOrdinaryContactStill([Values(Latch.Face, Latch.WayOut)] Latch mode)
        {
            Double3[] Touch(Latch latch)
            {
                var bench = new Bench(latch, "motor_fr", Quat.Identity, Box(0.2, "motor_fr", out Double3 start));
                var forces = new Double3[30];
                for (int j = 1; j <= 30; j++) forces[j - 1] = bench.Step(start - Y * (0.0005 + 0.001 * j) + X * (0.00195 * j));
                Assert.That((bench.Tunnels, bench.Breaks), Is.EqualTo((0, 1)));
                return forces;
            }
            Double3[] right = Touch(mode), wrong = Touch(Latch.Plane);
            double most = 0;
            int touched = 0;
            for (int j = 0; j < right.Length; j++)
            {
                most = Math.Max(most, right[j].Length());
                if (right[j].Length() > 0) touched++;
                Assert.That((right[j].X, right[j].Y, right[j].Z), Is.EqualTo((wrong[j].X, wrong[j].Y, wrong[j].Z)), $"step {j + 1}");
            }
            Print($"a can brought down by an edge and carried past it: borne in {touched} steps, {most:F1} N at most, the same with the rule and without");
            Assert.That(touched, Is.GreaterThan(3), "the premise: the face and then the edge bear the can");
        }

        // The flights that found it: H01_D's wall met side-on (StrikeScenarios.HardHit), 100 hits on the skids' drone and 100 on the
        // pilot's. No flight logs a Tunnel. On model 138 4 and 6 of them did, each a part or a resting blade pressed beside a box it
        // had slid off, until the box left the margin; which flights, and how many, turned on their paths, so the known-wrong is
        // held on the made states above.
        [Test]
        public void OnAHardWallHitNoPartTunnels()
        {
            foreach ((string name, DroneSpec spec) in new[] { ("the skids' drone", SkidsDrone.Spec()), ("drone.json", RepositoryDrone.Spec()) })
            {
                StrikeScenarios.GrazeResult[] hits = StrikeScenarios.HardHits(spec, 100, true);
                int tunnelled = 0;
                string first = null;
                for (int k = 0; k < hits.Length; k++)
                {
                    if (hits[k].Tunnels == 0) continue;
                    tunnelled++;
                    first ??= $"hit {k}: {hits[k].TunnelBy}";
                }
                Print($"100 hard hits, {name}: {tunnelled} flights log a tunnel{(first != null ? " (" + first + ")" : "")}");
                Assert.That(tunnelled, Is.Zero, name + ": " + first);
            }
        }

        // ---- The law on made states, by hand ------------------------------------------------------------------------------

        // A box 200 × 100 × 400 mm about the origin (its frame turned for the second run: the box's own x along the world's y), a
        // part of 5 mm latched on its top (n = +y). Under the face the plane is left as it is (Face). Past the +x edge by e and h
        // over the top's plane the depth along n is √(r² − e²) − h: 8.0 mm at e 3 mm and h −4 mm. Past the corner by 3 mm both ways,
        // √(25 − 18) − h = 6.6458 mm. Past the edge by 6 mm, more than r, the part is beside the box, 1 mm clear of it. A plate 2 mm
        // thick with the part's core 2.4 mm past its far face reads as the box does: 8.4 mm at e 3 mm. With n along the top's +x edge
        // normal, (1, 1, 0)/√2, and the core 3 mm past the box's +z end and 1.4142 mm out along n from its corner, the corner's ball
        // gives √(25 − 9) − 1.4142 = 2.5858 mm.
        [TestCase(false)]
        [TestCase(true)]
        public void ABoxsEdgesAndCornersAreRoundMembersOfNoRadius(bool turned)
        {
            const double r = 0.005;
            // The box's frame: its half extents along the world's x, y, z are 0.1, 0.05, 0.2 either way.
            ShapeGeometry Made(double halfY) => turned
                ? new ShapeGeometry { Kind = ShapeKind.Box, AxisX = Y, AxisY = X, AxisZ = -Z, HalfExtents = new Double3(halfY, 0.1, 0.2) }
                : new ShapeGeometry { Kind = ShapeKind.Box, AxisX = X, AxisY = Y, AxisZ = Z, HalfExtents = new Double3(0.1, halfY, 0.2) };
            ShapeGeometry box = Made(0.05), plate = Made(0.001);
            MemberReading Read(in ShapeGeometry g, Double3 c, Double3 n, out double depth, out Double3 point)
            {
                depth = double.NaN;
                point = default;
                MemberReading alone = RoundMember.Box(g, c, r, n, false, ref depth, ref point);
                double by = depth;
                Double3 at1 = point;
                depth = double.NaN;
                point = default;
                MemberReading way = RoundMember.Box(g, c, r, n, true, ref depth, ref point);
                Assert.That((way, depth, point.X, point.Y, point.Z), Is.EqualTo((alone, by, at1.X, at1.Y, at1.Z)), "off a face, and past its edges, the way out is the edge's own reading");
                return way;
            }
            Assert.That(Read(box, new Double3(0.05, 0.02, 0), Y, out double d, out Double3 at), Is.EqualTo(MemberReading.Face), "under the face: the plane's");
            Assert.That(d, Is.NaN, "the plane's reading untouched");

            Assert.That(Read(box, new Double3(0.103, 0.046, 0), Y, out d, out at), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.008).Within(1e-15), "on the edge: √(r² − e²) − h");
            Assert.That((at - new Double3(0.103, 0.049, 0)).Length(), Is.LessThan(1e-15), "its point under the core, r short of the exit");

            Assert.That(Read(box, new Double3(0, 0.046, 0.203), Y, out d, out _), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.008).Within(1e-15), "on the top's edge along x");
            Assert.That(Read(box, new Double3(0.096, 0, 0.203), X, out d, out _), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.008).Within(1e-15), "latched on the side: its edge along y");
            Assert.That(Read(box, new Double3(0.096, 0.053, 0), X, out d, out _), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.008).Within(1e-15), "latched on the side: its edge along z");

            Assert.That(Read(box, new Double3(0.103, 0.046, 0.203), Y, out d, out _), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(Math.Sqrt(7e-6) + 0.004).Within(1e-15), "on the corner: √(r² − e_x² − e_z²) − h");

            Assert.That(Read(box, new Double3(0.106, 0.046, 0), Y, out d, out at), Is.EqualTo(MemberReading.Beside));
            Assert.That(d, Is.EqualTo(-0.001).Within(1e-15), "beside the box: its clearance");
            Assert.That((at - new Double3(0.1, 0.046, 0)).Length(), Is.LessThan(1e-15), "the box's point nearest it");

            Assert.That(Read(plate, new Double3(0.103, -0.0034, 0), Y, out d, out _), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.0084).Within(1e-15), "through a plate: the same edge, whatever lies behind the face");

            Double3 n = (X + Y) * (1 / Math.Sqrt(2));
            Assert.That(Read(box, new Double3(0.101, 0.051, 0.203), n, out d, out _), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.004 - 0.001 * Math.Sqrt(2)).Within(1e-15), "an edge's normal past the box's end: the corner's ball");

            // Under the box along the edge's normal, 20 mm in from the side and 10 mm under the top, a part leaves by the top: it rises
            // 1/√2 for each metre along n, so (10 + 5)·√2 = 21.2132 mm. The plane through the edge (the first switch alone leaves it
            // there) reads 5 mm + (20 + 10)/√2 = 26.2132.
            d = double.NaN;
            Assert.That(RoundMember.Box(box, new Double3(0.08, 0.04, 0), r, n, false, ref d, ref at), Is.EqualTo(MemberReading.Face), "the first switch alone: the plane's");
            Assert.That(RoundMember.Box(box, new Double3(0.08, 0.04, 0), r, n, true, ref d, ref at), Is.EqualTo(MemberReading.Along));
            Assert.That(d, Is.EqualTo(0.015 * Math.Sqrt(2)).Within(1e-15), "an edge's normal under the box: out by the nearer face");
        }

        // The same box, a core latched on its top (n = +y) from (−0.3, 0.02, 0) to (0.3, −0.01, 0): under the face over its middle
        // third, where it sinks toward its far end, so it leaves last at t = 2/3; turned end for end, at t = 1/3; level, a tie, the
        // end of the stretch nearer its first point, t = 1/3. A core all past the edge has no point under the face. With
        // n = (1, 1, 0)/√2, the top's +x edge's, a core point leaves by the top or by the side, whichever is sooner: after
        // √2·min(0.1 − x, 0.05 − y). It lies under the box where −0.15 ≤ x − y ≤ 0.15, and within the box's length, t from 0.3 to 0.7.
        // - Across the edge, from (0.02, 0.07, −0.5) to (0.12, −0.03, 0.5): 0.1 − x = 0.08 − 0.1·t and 0.05 − y = −0.02 + 0.1·t are
        //   equal at t = 0.5, over the edge, though the core is level along n and its lowest point a tie of its whole length.
        // - The same rocked about that point, its far end lower along n, (0.11, −0.04, 0.5) and (0.03, 0.08, −0.5): still
        //   t = 0.5. Its lowest point is the far end, 0.7, which a plane through the edge would read.
        // - From (0.185, −0.03, −0.5) to (0.12, 0.05, 0.5), x − y = 0.215 − 0.145·t: under the box from t = 13/29 on, out by the side,
        //   0.1 − x = −0.085 + 0.065·t, later toward its far end: the box's end, t = 0.7. Turned end for end, t = 0.3.
        // - From (0.12, 0.05, −0.5) to (0.185, −0.07, 0.5), x − y = 0.07 + 0.185·t, out by the side, 0.1 − x = −0.02 − 0.065·t, sooner
        //   on its way: t = 0.3, where it comes under the box.
        // - Along the edge, (0.09, 0.04) from z −0.3 to 0.3: a tie from t = 1/6 to 5/6, t = 1/6.
        // - From (0.32, −0.03, −0.5) to (0.12, 0.05, 0.5) the spans meet only from t = 0.714, past the box's end: none.
        [TestCase(false)]
        [TestCase(true)]
        public void TheCorePointThatLeavesLastByHand(bool turned)
        {
            ShapeGeometry box = turned
                ? new ShapeGeometry { Kind = ShapeKind.Box, AxisX = Y, AxisY = X, AxisZ = -Z, HalfExtents = new Double3(0.05, 0.1, 0.2) }
                : new ShapeGeometry { Kind = ShapeKind.Box, AxisX = X, AxisY = Y, AxisZ = Z, HalfExtents = new Double3(0.1, 0.05, 0.2) };
            double Last(Double3 from, Double3 to, Double3 along) => RoundMember.Exit(box, from, to, along, 1e-9, out double t) ? t : double.NaN;
            Double3 a = new Double3(-0.3, 0.02, 0), b = new Double3(0.3, -0.01, 0);
            Assert.That(Last(a, b, Y), Is.EqualTo(2.0 / 3).Within(1e-15), "sinking toward b");
            Assert.That(Last(b, a, Y), Is.EqualTo(1.0 / 3).Within(1e-15), "sinking toward a");
            Assert.That(Last(a, new Double3(0.3, 0.02, 0), Y), Is.EqualTo(1.0 / 3).Within(1e-15), "level: a tie");
            Assert.That(Last(a, new Double3(0.3, 0.02 - 6e-9, 0), Y), Is.EqualTo(2.0 / 3).Within(1e-15), "2 nm lower at the stretch's far end: no tie");
            Assert.That(Last(new Double3(0.11, 0, 0), new Double3(0.3, 0, 0), Y), Is.NaN, "all past the edge");

            Double3 n = (X + Y) * (1 / Math.Sqrt(2)), near = new Double3(0.185, -0.03, -0.5), far = new Double3(0.12, 0.05, 0.5);
            Assert.That(Last(new Double3(0.02, 0.07, -0.5), new Double3(0.12, -0.03, 0.5), n), Is.EqualTo(0.5).Within(1e-14), "across the edge: over it");
            Assert.That(Last(new Double3(0.03, 0.08, -0.5), new Double3(0.11, -0.04, 0.5), n), Is.EqualTo(0.5).Within(1e-14), "rocked about it: over it still");
            Assert.That(Last(near, far, n), Is.EqualTo(0.7).Within(1e-14), "out by the side, later toward b: where the box ends");
            Assert.That(Last(far + Z * -1, near + Z, n), Is.EqualTo(0.3).Within(1e-14), "the same end for end");
            Assert.That(Last(new Double3(0.12, 0.05, -0.5), new Double3(0.185, -0.07, 0.5), n), Is.EqualTo(0.3).Within(1e-14), "sooner on its way: where it comes under the box");
            Assert.That(Last(new Double3(0.09, 0.04, -0.3), new Double3(0.09, 0.04, 0.3), n), Is.EqualTo(1.0 / 6).Within(1e-14), "along the edge: a tie");
            Assert.That(Last(new Double3(0.32, -0.03, -0.5), far, n), Is.NaN, "under the box only past its end");
        }

        // The reading against brute force, on 500 made pairs that share nothing with the law's code: a box of 1 to 200 mm a half side, turned
        // any way; a face's, an edge's or a corner's outward normal n and a point of that feature; a core of 5 to 220 mm through a point up to
        // 30 mm behind the feature's plane, a quarter of them up to 0.1 m off to any side of it, any way it lies; a radius of 1 to 20 mm. By a search over the core and the way along n, on the
        // distance to the box alone: how far its core must go to leave the box (some core point on the box still), and how far the part must
        // (some core point within r of it). The reading lies between the first and r, which any part needs at least, and the second, which is
        // the most it may read; and it reads the box at all exactly when some core point's line meets it.
        [Test]
        public void TheWayOutAgainstBruteForce()
        {
            var draw = new Random(0x450F);
            double U(double lo, double hi) => lo + (hi - lo) * draw.NextDouble();
            Double3 Way()
            {
                while (true)
                {
                    var v = new Double3(U(-1, 1), U(-1, 1), U(-1, 1));
                    double l = v.Length();
                    if (l > 0.1 && l < 1) return v * (1 / l);
                }
            }
            // The least of a convex f on [lo, hi], and where a convex f crosses level v between an inside and an outside place.
            double Least(Func<double, double> f, double lo, double hi)
            {
                for (int i = 0; i < 90; i++)
                {
                    double a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3;
                    if (f(a) <= f(b)) hi = b;
                    else lo = a;
                }
                return 0.5 * (lo + hi);
            }
            double Cross(Func<double, double> f, double v, double inside, double outside)
            {
                for (int i = 0; i < 60; i++)
                {
                    double m = 0.5 * (inside + outside);
                    if (f(m) <= v) inside = m;
                    else outside = m;
                }
                return inside;
            }
            int met = 0, missed = 0, edges = 0;
            double under = 0, over = 0, shortest = 0;
            for (int q = 0; q < 500; q++)
            {
                Double3 ax = Way(), t0 = Way(), az = Double3.Cross(ax, t0);
                az = az * (1 / az.Length());
                Double3 ay = Double3.Cross(az, ax), half = new Double3(0.001 * Math.Pow(200, U(0, 1)), 0.001 * Math.Pow(200, U(0, 1)), 0.001 * Math.Pow(200, U(0, 1)));
                var g = new ShapeGeometry { Kind = ShapeKind.Box, AxisX = ax, AxisY = ay, AxisZ = az, HalfExtents = half, Center = new Double3(U(-1, 1), U(-1, 1), U(-1, 1)) };
                int feature = q % 3; // a face's normal, an edge's, a corner's
                var m = new Double3(U(0.05, 1), feature > 0 ? U(0.05, 1) : 0, feature > 1 ? U(0.05, 1) : 0);
                m = m * (1 / m.Length());
                Double3 n = ax * m.X + ay * m.Y + az * m.Z;
                Double3 on = g.Center + ax * half.X + ay * (feature > 0 ? half.Y : U(-half.Y, half.Y)) + az * (feature > 1 ? half.Z : U(-half.Z, half.Z));
                double r = U(0.001, 0.02), length = U(0.005, 0.22), place = U(0, 1);
                Double3 way = Way(), through = on + n * U(-0.03, r) + (q % 4 == 0 ? Way() * U(0, 0.1) : default), a = through - way * (length * place), b = a + way * length;
                // Signed distance to the box: below 0 inside, convex along any line.
                double Far(Double3 x)
                {
                    Double3 d = x - g.Center;
                    double X1 = Math.Abs(Double3.Dot(d, ax)) - half.X, Y1 = Math.Abs(Double3.Dot(d, ay)) - half.Y, Z1 = Math.Abs(Double3.Dot(d, az)) - half.Z;
                    double inside = Math.Max(X1, Math.Max(Y1, Z1));
                    if (inside <= 0) return inside;
                    X1 = Math.Max(X1, 0);
                    Y1 = Math.Max(Y1, 0);
                    Z1 = Math.Max(Z1, 0);
                    return Math.Sqrt(X1 * X1 + Y1 * Y1 + Z1 * Z1);
                }
                Double3 At(double t) => a + (b - a) * t;
                double Nearest(double t) => Least(s => Far(At(t) + n * s), -1, 1);
                double Gap(double t) => Far(At(t) + n * Nearest(t));
                // The farthest the core's points go before the last of them is `off` from the box; NaN when none comes that near.
                double Leaves(double off)
                {
                    double best = Least(Gap, 0, 1);
                    if (!(Gap(best) <= off)) return double.NaN;
                    double lo = Gap(0) <= off ? 0 : Cross(Gap, off, best, 0), hi = Gap(1) <= off ? 1 : Cross(Gap, off, best, 1);
                    double Exit(double t) => Cross(s => Far(At(t) + n * s), off, Nearest(t), 2);
                    return Exit(Least(t => -Exit(t), lo, hi));
                }
                double core = Leaves(0), part = Leaves(r), least = Gap(Least(Gap, 0, 1));
                bool reads = RoundMember.Exit(g, a, b, n, 1e-9, out double held);
                if (Math.Abs(least) < 1e-7) continue; // the core's line grazes the box: neither
                Assert.That(reads, Is.EqualTo(least < 0), $"pair {q}: a core point's line meets the box");
                if (!reads)
                {
                    missed++;
                    continue;
                }
                Double3 at = At(held), point = default;
                double depth = r - Double3.Dot(n, at - on); // the plane's, as a latched pair comes to Box
                RoundMember.Box(g, at, r, n, true, ref depth, ref point);
                met++;
                if (feature > 0) edges++;
                under = Math.Max(under, core + r - depth);
                over = Math.Max(over, depth - part);
                shortest = Math.Max(shortest, part - depth);
            }
            Print($"{met} pairs read, {edges} of them on an edge's or a corner's normal, {missed} off the box: at most {over:E1} m over the part's way out by brute force, "
                + $"{under:E1} m under its core's and r; {shortest * 1e3:F2} mm short of the part's at most");
            Assert.That(met, Is.GreaterThan(300), "the premise: pairs to judge");
            Assert.That(edges, Is.GreaterThan(150), "the premise: edges' and corners' normals among them");
            Assert.That(missed, Is.GreaterThan(5), "the premise: and some off the box");
            Assert.That(over, Is.LessThan(1e-8), "never more than the part must go");
            Assert.That(under, Is.LessThan(1e-8), "never less than its core must, and r");
        }

        // With the way out, a blade back at rest near where it last rested (ContactModel.Returned). The drone on its side, fl's rotor stopped with a blade 38° from
        // straight down over the edge of a steel block that ends 65 mm to the side of the hub, the body let down until the blade is 2 mm past its
        // first touch; then the rotor turns for one step, the body comes 1 mm further down with no blade there, and the rotor stops up to 3° lower.
        // What the body brought in meanwhile is no spring's. By hand: how far the blade's last rest lies under the face with the body where it is
        // now, over the block's edge (on a floor at its lower end), less what it had pressed there: 1 mm on a floor, and on the block 1.26, for
        // the first touch pressed it square to itself. That edge is 105.6 mm out on the blade at 38° and 113.3 at 35°: read at the second place on
        // the first line, the last rest is up to 6 mm deeper than it was, all of it slack. (Where the query names the block's end and not its top the
        // blade is taken for one in a slot it cut, all slack: Slot's, note 4.1; those are counted.)
        [TestCase(true)]
        [TestCase(false)]
        public void AReturnedBladesLastRestIsReadAtItsOwnWayOut(bool block)
        {
            const int fl = 3;
            const double rad = Math.PI / 180;
            DroneSpec spec = RepositoryDrone.Spec();
            var side = new Quat(0, 0, Math.Sqrt(0.5), Math.Sqrt(0.5));
            Double3 Line(double angle) => side.Rotate(new Double3(Math.Cos(angle), 0, (spec.Motors[fl].Clockwise ? -1 : 1) * Math.Sin(angle)));
            double down = Math.Atan2(-Line(Math.PI / 2).Y, -Line(0).Y), first = down + 38 * rad;
            Double3 across = Line(down + Math.PI / 2), hub = side.Rotate(spec.Motors[fl].Position), start = new Double3(0, 1, 0) - Y * hub.Y;
            Assert.That(Math.Abs(Line(down).Y + 1) + Math.Abs(across.Y), Is.LessThan(1e-9), "the premise: the blade's plane stands upright");
            int judged = 0, slots = 0;
            double most = 0, deepest = 0, slack = 0;
            for (int turn = 1; turn <= 24; turn++)
            {
                FlightSetup setup = StrikeScenarios.Setup(spec, start, side, null, world: SoilScenarios.Floor("asphalt"), table: SoilScenarios.Table());
                Set(setup.Contacts, Latch.WayOut);
                // The block's top 1 m under the hub's start, as the floor's face is.
                setup.World = block ? new FlightWorld(new FloorWorld(-1, "belt_bare", "steel")) : setup.World;
                if (block)
                    setup.RuntimeObjects = new[] { new RuntimeObject("block", new[] { new ShapeGeometry { Kind = ShapeKind.Box, AxisX = across, AxisY = Y, AxisZ = Double3.Cross(across, Y),
                        HalfExtents = new Double3(0.2, 0.05, 0.3), Center = new Double3(start.X + hub.X, -0.05, start.Z + hub.Z) - across * 0.135, Material = setup.World.Query.MaterialId("steel") } }) };
                var core = new FlightCore(setup);
                var events = new StepEvents(256);
                FlightState s = core.State;
                s.Attitude = side;
                Dictionary<string, (double Depth, double Slack)> To(double lower, double speed, double angle)
                {
                    FlightState was = s;
                    s.Step++;
                    s.Position = start - Y * lower;
                    for (int c = 0; c < 4; c++)
                    {
                        s.RotorSpeed[c] = c == fl ? speed : 0;
                        s.RotorAngle[c] = c == fl ? angle : s.RotorAngle[c];
                    }
                    events.Clear();
                    core.Contacts.Sense(was, ref s, events);
                    var pressed = new Dictionary<string, (double, double)>();
                    const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    var pairs = (Array)typeof(ContactModel).GetField("_pairs", all).GetValue(core.Contacts);
                    var count = (int[])typeof(ContactModel).GetField("_count", all).GetValue(core.Contacts);
                    for (int i = 0; i < count.Length; i++)
                        for (int k = 0; k < count[i]; k++)
                        {
                            object p = pairs.GetValue(i * ContactModel.PairsPerShape + k);
                            double Of(string field) => (double)p.GetType().GetField(field, all).GetValue(p);
                            if (core.Contacts.Shape(i).Role == ContactRole.Blade && Of("Depth") > 0) pressed.Add(core.Contacts.Shape(i).Name, (Of("Depth"), Of("Slack")));
                        }
                    return pressed;
                }
                double low = 0.85;
                Dictionary<string, (double Depth, double Slack)> before;
                while ((before = To(low, 0, first)).Count == 0) low += 0.0005;
                for (int k = 0; k < 4; k++) before = To(low += 0.0005, 0, first);
                foreach (var pair in before.Values) Assert.That(pair.Slack, Is.Zero, "the premise: let down on the face, pressed whole");
                var rested = new Dictionary<string, ContactShape>();
                for (int i = 0; i < core.Contacts.ShapeCount; i++)
                    if (before.ContainsKey(core.Contacts.Shape(i).Name)) rested[core.Contacts.Shape(i).Name] = core.Contacts.Shape(i);
                Assert.That(To(low, 50, first), Is.Empty, "the premise: a turning rotor's blades are off");
                Dictionary<string, (double Depth, double Slack)> after = To(low + 0.001, 0, first - 0.125 * turn * rad);
                foreach (string edge in before.Keys)
                {
                    if (block && after[edge].Slack == after[edge].Depth)
                    {
                        slots++;
                        continue;
                    }
                    Double3 a = s.Position + side.Rotate(rested[edge].A), b = s.Position + side.Rotate(rested[edge].B);
                    double za = Double3.Dot(a - start - hub, across), zb = Double3.Dot(b - start - hub, across);
                    double under = block ? a.Y + (b.Y - a.Y) * (0.065 - za) / (zb - za) : Math.Min(a.Y, b.Y), hand = rested[edge].Radius - under - before[edge].Depth;
                    judged++;
                    most = Math.Max(most, Math.Abs(after[edge].Slack - hand));
                    slack = Math.Max(slack, hand);
                    deepest = Math.Max(deepest, after[edge].Depth);
                }
            }
            Print($"a blade back within 3° of its last rest on {(block ? "a block's edge" : "a floor")}: {judged} edges, up to {deepest * 1e3:F1} mm in, up to {slack * 1e3:F2} mm of it slack by hand, within {most:E1} m; {slots} taken for a slot");
            Assert.That(judged, Is.GreaterThan(3), "the premise: edges to judge");
            Assert.That(most, Is.LessThan(1e-9), "what the body brought in, and no more");
        }

        // The switches as they fly: the drone's faces end at their edges, and its capsules keep model 138's reading (1.13b). A broken leg's piece
        // keeps model 138's latch whole: its "body's side" is the drone's origin at the break, whirled round with it, and a pair let go and met
        // afresh takes a face by it (182 mm read, and 7.6 kJ the next step, on one of 100 hard hits).
        [Test]
        public void TheFacesEdgesFlyAndALoosePieceKeepsModel138sLatch()
        {
            foreach (bool way in new[] { false, true })
            {
                FlightSetup setup = ContactScenarios.Setup(RepositoryDrone.Spec(), ContactScenarios.RepositoryMaterials(out ulong h), h, true, new Double3(0, 1, 0));
                if (way) Set(setup.Contacts, Latch.WayOut);
                var core = new FlightCore(setup);
                var pieces = (ContactModel[])typeof(LoosePieces).GetField("_contacts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(core.Loose);
                Assert.That((core.Contacts.Spec.FaceLatch, core.Contacts.Spec.ExitDepth), Is.EqualTo((true, way)), way ? "the drone's, the second switch set" : "the drone's, as it flies");
                foreach (ContactModel piece in pieces) Assert.That((piece.Spec.FaceLatch, piece.Spec.ExitDepth), Is.EqualTo((false, false)), "a piece's");
            }
        }

        // A log of model 141 read by this build: the same header before ANGLE, with the number set back and the contacts entry's last three bytes cut (1.14's after its two). It is that
        // model's own to the byte (its pin, golden powered), and reads both switches off.
        [Test]
        public void AModel141HeaderReadsBothOff()
        {
            Log.LogHeader header = LogHeaderPinTests.Header("golden powered");
            header.ModelVersion = 141;
            LogHeaderPinTests.BeforeAngle(header);
            byte[] now = header.Encode();
            var old = new List<byte>(now.Take(Log.LogHeader.PrologueSize));
            for (int at = Log.LogHeader.PrologueSize; at < now.Length;)
            {
                int tag = BitConverter.ToUInt16(now, at), size = (int)BitConverter.ToUInt32(now, at + 2), kept = tag == 13 ? size - 3 : size;
                old.AddRange(BitConverter.GetBytes((ushort)tag));
                old.AddRange(BitConverter.GetBytes((uint)kept));
                old.AddRange(now.Skip(at + 6).Take(kept));
                at += 6 + size;
            }
            byte[] bytes = old.ToArray();
            BitConverter.GetBytes((uint)(bytes.Length - Log.LogHeader.PrologueSize)).CopyTo(bytes, 12);
            Assert.That((bytes.Length, GoldenFlights.Fnv(0xCBF29CE484222325UL, bytes, 0, bytes.Length)), Is.EqualTo((96627, 0x6EF5ADFE30AD897CUL)), "model 141's own header, by its pin");
            Log.LogHeader read = Log.LogHeader.Read(new System.IO.MemoryStream(bytes));
            Assert.That((read.ModelVersion, read.Contacts.GrooveEnds, read.Contacts.FaceLatch, read.Contacts.ExitDepth), Is.EqualTo((141, true, false, false)));
            Assert.That(read.Unknown, Is.Empty);
        }

        // The header's contacts entry carries the two switches, last.
        [Test]
        public void TheHeaderCarriesTheSwitches()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong h);
            foreach (Latch latch in new[] { Latch.Plane, Latch.Face, Latch.WayOut })
            {
                FlightSetup setup = ContactScenarios.Setup(spec, m, h, true, new Double3(0, 1, 0));
                Set(setup.Contacts, latch);
                var core = new FlightCore(setup);
                Log.LogHeader back = Log.LogHeader.Read(new System.IO.MemoryStream(Log.LogHeader.For(setup, core).Encode()));
                Assert.That(back.Unknown, Is.Empty);
                Assert.That((back.Contacts.FaceLatch, back.Contacts.ExitDepth), Is.EqualTo((latch != Latch.Plane, latch == Latch.WayOut)));
            }
        }
    }
}
