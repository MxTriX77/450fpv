using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// w27-pilot-flight 1.13, a latched pair holds a face, not a plane (ContactSpec.FaceLatch), on made states with their hand values:
    /// - a part pressed into a box's face deeper than its radius and carried past that face's edge is read on the edge (the box
    ///   grown by the part's radius, along the latched normal: RoundMember.Box) and is free once its core is its radius past it: an
    ///   ordinary break, never a Tunnel, never pressed with nothing under it. How thick the box is plays no part: a part through a
    ///   2 mm plate is held and let go as on a 0.2 m block;
    /// - a pair lost while its part still lies under the face it presses is a Tunnel as before; one lost beside the box is none;
    /// - a capsule's latched pair is read where the query finds the capsule deepest, as an unlatched one is.
    /// The known-wrong each time is model 138's latch (the switch off): the plane went on past the box's edge until the box left the
    /// margin, and a capsule was read over the place it had been latched at.
    /// </summary>
    public sealed class FaceLatchTests
    {
        static void Print(string s) => TestContext.Progress.WriteLine(s);

        static readonly Double3 X = new Double3(1, 0, 0), Y = new Double3(0, 1, 0), Z = new Double3(0, 0, 1);
        static readonly Double3 Origin = new Double3(0, 3, 0);

        // One shape of the pilot's drone over a floor's runtime boxes of steel (rigid: the part's own spring is the pair's), moved pose
        // by pose at no speed, so a step's force is its springs' alone.
        sealed class Bench
        {
            public readonly ContactModel Model;
            public readonly ContactShape Shape;
            public FlightState S;
            public int Tunnels, Breaks;
            public long Allocated;
            readonly StepEvents _events = new StepEvents();
            readonly MassProperties _body;

            public Bench(bool faceLatch, string shape, Quat attitude, params (Double3 Centre, Double3 Half)[] boxes)
            {
                DroneSpec spec = RepositoryDrone.Spec();
                MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong h);
                ContactSpec contacts = spec.BuildContacts(spec.Nominal, m, h);
                contacts.FaceLatch = faceLatch;
                FlightWorld world = FlightWorld.Floor();
                world.Query.ResetRuntimeObjects();
                var shapes = new ShapeGeometry[boxes.Length];
                for (int i = 0; i < boxes.Length; i++)
                    shapes[i] = new ShapeGeometry { Kind = ShapeKind.Box, Center = boxes[i].Centre, AxisX = X, AxisY = Y, AxisZ = Z, HalfExtents = boxes[i].Half,
                        Material = world.Query.MaterialId("steel") };
                world.Query.AddObject("block", shapes);
                double mass = spec.BuildMass(spec.Nominal).Properties.Mass;
                Model = new ContactModel(contacts, world, mass, random: new FlightRandom(0x450F));
                int index = Array.FindIndex(contacts.Shapes, x => x.Name == shape);
                Shape = contacts.Shapes[index];
                Model.Reuse(mass, new[] { index }, 1, new[] { Shape });
                _body.Mass = mass;
                S = new FlightState { Attitude = attitude, Position = Origin };
                Model.Sense(S, ref S, _events);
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

        static double[] OffTheEdge(bool faceLatch, double thick, out Bench bench, out double stiffness, out double radius)
        {
            bench = new Bench(faceLatch, "motor_fr", Quat.Identity, Box(thick, "motor_fr", out Double3 start));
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
        public void PastItsFacesEdgeAPartIsReadOnTheEdgeThenFree()
        {
            double[] right = OffTheEdge(true, 0.2, out Bench bench, out double k, out double r);
            double[] wrong = OffTheEdge(false, 0.2, out Bench old, out _, out _);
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

        // The same can on a 2 mm steel plate: pressed 23 mm its core is 2.4 mm past the plate's far face, out of the box, and the
        // latch holds it (through, under its face). The plate is rigid and the 23 mm are the arm's give, so the plate bears the can as
        // the 0.2 m block does, step for step: over the face, on its edge and beside it.
        [Test]
        public void HowThickTheBoxIsPlaysNoPart()
        {
            double[] block = OffTheEdge(true, 0.2, out _, out double k, out _);
            double[] plate = OffTheEdge(true, 0.002, out Bench bench, out _, out _);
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
        public void OnItsEdgeAPartThatRisesIsReadAlongTheNormalItWasPressedBy()
        {
            const double past = 0.010;
            (double[] Up, double[] Across) Rise(bool faceLatch, out double k, out double r)
            {
                var bench = new Bench(faceLatch, "motor_fr", Quat.Identity, Box(0.2, "motor_fr", out Double3 start));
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
            (double[] up, double[] across) = Rise(true, out double stiffness, out double radius);
            (double[] wrongUp, double[] wrongAcross) = Rise(false, out _, out _);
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

        // What a Tunnel still is: the can through the 2 mm plate, held under its face, taken away in one step. Straight on through,
        // 0.5 m past the plate, it was lost while under the face it pressed: a Tunnel, with the rule and without. Sideways, 0.5 m
        // along the plate's plane past its edge, it left the face by its edge: none with the rule, and model 138 logged one.
        [TestCase(true)]
        [TestCase(false)]
        public void APairLostUnderItsFaceIsATunnelAndBesideItNone(bool faceLatch)
        {
            int Lost(Double3 by)
            {
                var bench = new Bench(faceLatch, "motor_fr", Quat.Identity, Box(0.002, "motor_fr", out Double3 start));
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
        // k·7 mm along the top's normal with k = 1/(cos²30°/18,000 + sin²30°/310,000) = 23,544 N/m: 164.8 N at every step. The
        // known-wrong reads the capsule over the place it was latched at: 6 mm at once (the end's 4 mm of core by cos² 30°), then a
        // point the end leaves behind, 0.43 mm higher with each millimetre. It loses the block after 14 mm and carries nothing from
        // there, the end still 7 mm in.
        [Test]
        public void ACapsulesLatchedPairIsReadWhereItIsDeepest()
        {
            const double tilt = Math.PI / 6, depth = 0.007;
            double[] Slide(bool faceLatch, out double k)
            {
                Double3 u = new Double3(1, 0, 1) * (1 / Math.Sqrt(2)), axis = new Double3(-1, 0, 1) * (1 / Math.Sqrt(2));
                var q = new Quat(axis.X * Math.Sin(-tilt / 2), 0, axis.Z * Math.Sin(-tilt / 2), Math.Cos(tilt / 2));
                DroneSpec spec = RepositoryDrone.Spec();
                ContactShape arm = Array.Find(spec.BuildContacts(spec.Nominal, ContactScenarios.RepositoryMaterials(out ulong h), h).Shapes, x => x.Name == "arm_fr_a");
                Double3 end = Origin + q.Rotate(arm.B);
                Assert.That(q.Rotate(arm.B - arm.A).Y / (arm.B - arm.A).Length(), Is.EqualTo(-0.5).Within(1e-12), "the premise: the edge slopes 30° down to its outer end");
                double top = end.Y - arm.Radius - 0.010;
                var bench = new Bench(faceLatch, "arm_fr_a", q, (new Double3(end.X, top - 0.25, end.Z), new Double3(1, 0.25, 1)));
                Double3 n = q.InverseRotate(Y);
                k = 1 / (n.Y * n.Y / arm.StiffnessUp + (1 - n.Y * n.Y) / arm.Stiffness);
                int down = (int)Math.Round((0.010 + depth) * 1000);
                for (int j = 1; j <= down; j++) bench.Step(Origin - Y * (0.001 * j));
                var along = new double[41];
                for (int j = 0; j <= 40; j++) along[j] = Double3.Dot(bench.Step(Origin - Y * (0.010 + depth) + u * (0.001 * j)), Y);
                Assert.That(bench.Tunnels, Is.Zero);
                return along;
            }
            double[] right = Slide(true, out double stiffness), wrong = Slide(false, out _);
            double hand = stiffness * depth, most = 0;
            foreach (double f in right) most = Math.Max(most, Math.Abs(f - hand));
            Print($"an arm's edge 30° down, its end 7 mm in a block and carried 40 mm on: {right[0]:F1} N at the start, {right[40]:F1} N at the end "
                + $"(by hand {hand:F1} N on {stiffness:F0} N/m); read over its latch's place: {wrong[0]:F1} N, {wrong[6]:F1} N after 6 mm, {wrong[40]:F1} N at the end");
            Assert.That(stiffness, Is.EqualTo(23544).Within(1), "the premise: the edge's stiffness along the top's normal");
            Assert.That(most, Is.LessThan(1e-9 * hand), "the end's 7 mm at every step");
            Assert.That(wrong[0], Is.LessThan(0.9 * hand), "the known-wrong: read up the slope from the end it stands on");
            Assert.That(wrong[40], Is.Zero, "the known-wrong: nothing carries the end, 7 mm in the block");
        }

        // The header's contacts entry carries the switch, last.
        [Test]
        public void TheHeaderCarriesTheSwitch()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] m = ContactScenarios.RepositoryMaterials(out ulong h);
            foreach (bool on in new[] { true, false })
            {
                FlightSetup setup = ContactScenarios.Setup(spec, m, h, true, new Double3(0, 1, 0));
                setup.Contacts.FaceLatch = on;
                var core = new FlightCore(setup);
                Log.LogHeader back = Log.LogHeader.Read(new System.IO.MemoryStream(Log.LogHeader.For(setup, core).Encode()));
                Assert.That(back.Unknown, Is.Empty);
                Assert.That(back.Contacts.FaceLatch, Is.EqualTo(on));
            }
        }
    }
}
