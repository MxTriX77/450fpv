using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.9h-2 (D-193): a load bends a blade's sections on their own axes, and a carving blade rides its own pitch
    // (docs/reviews/w27-pitch.md sections 4 and 5). Every literal is printed by tools/flightbench/handcalc/w27_pitch.py, its section 7. The known-wrong,
    // model 140's (ContactSpec.SectionAxes off), sets a force in the disc against a section's edgewise strength alone and one along the
    // shaft against its flatwise strength alone, breaks by the larger share, and gives the blade nothing of the push its face makes.
    public sealed class PitchTests
    {
        const double R = 0.127;
        const int fl = 3;
        static readonly DroneSpec Spec = RepositoryDrone.Spec();
        static readonly PropBlade Blade = Spec.Blade;

        static PropStrikes Strikes(bool axes, Action<FlightSetup> edit = null)
        {
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, null, world: SoilScenarios.Floor("dirt_track"), table: SoilScenarios.Table());
            setup.Contacts.SectionAxes = axes;
            edit?.Invoke(setup);
            return new FlightCore(setup).Strikes;
        }

        static BladeState Whole() => new BladeState(Blade.Stations.Length);

        // "A force in the disc bends a pitched section both ways": the least held force that breaks a blade, N, and the station it breaks,
        // mm from the hub.
        [TestCase(0.1241, -1, 0, 189.4, 71.3, 432.6, 14.1)]
        [TestCase(0.1241, 0, 1, 57.0, 97.0, 55.3, 97.0)]
        [TestCase(0.0870, -1, 0, 333.6, 28.4, 652.8, 14.1)]
        public void AForceIsJudgedOnTheSectionsAxes(double r, double along, double shaft, double least, double station, double wrongLeast, double wrongStation)
        {
            foreach ((bool axes, double force, double at) in new[] { (true, least, station), (false, wrongLeast, wrongStation) })
            {
                PropStrikes strikes = Strikes(axes);
                Assert.That(strikes.Bends(Whole(), 1, r, r, 0.5 * force * along, 0.5 * force * shaft, double.PositiveInfinity, out double half), Is.EqualTo(-1), "half of it holds");
                int broke = strikes.Bends(Whole(), 1, r, r, 1.001 * force * along, 1.001 * force * shaft, double.PositiveInfinity, out _);
                TestContext.Out.WriteLine($"{(axes ? "" : "the known-wrong: ")}at {r * 1e3} mm the blade breaks from {force * 0.5 / half:F2} N");
                Assert.That(0.5 * force / half, Is.EqualTo(force).Within(0.0501), "the least force that breaks it, N");
                Assert.That(broke, Is.GreaterThanOrEqualTo(0), "a thousandth more breaks it");
                Assert.That(Blade.Stations[broke] * R * 1e3, Is.EqualTo(at).Within(0.0501), "where, mm");
            }
        }

        // 100 N in the disc at 124.1 mm loads the root station 0.2160 of its strength along the chord and 0.3899 across it, 0.4458 in all.
        // "The signs of a force's two parts count": with 50 N along the shaft beside it, to the thrust's side 0.9185, to the other 0.2846. The known-wrong
        // reads 0.2312, and with the shaft's part the same for either side.
        [TestCase(0, 0.4458)]
        [TestCase(50, 0.9185)]
        [TestCase(-50, 0.2846)]
        public void TwoMomentsJoinAsTheRootOfTheirSquares(double shaft, double share)
        {
            double root = Blade.Stations[0] * R + 0.001; // the root station alone lies inward of it
            Strikes(true).Bends(Whole(), 1, root, 0.1241, -100, shaft, double.PositiveInfinity, out double met);
            Strikes(false).Bends(Whole(), 1, root, 0.1241, -100, shaft, double.PositiveInfinity, out double wrong);
            Strikes(false).Bends(Whole(), 1, root, 0.1241, -100, -shaft, double.PositiveInfinity, out double other);
            TestContext.Out.WriteLine($"{shaft} N along the shaft: {met:F5}; the known-wrong {wrong:F5}");
            Assert.That(met, Is.EqualTo(share).Within(0.0000501), "of the root's strength");
            Assert.That(wrong, Is.EqualTo(other), "the known-wrong reads no sign");
            Assert.That(Math.Abs(wrong - share), Is.GreaterThan(0.1), "and another share");
        }

        // "A carving blade rides its own pitch": a whole blade's pass bite mm into a face at its rim, the drone held still. Its drag (N, at the carve's centroid), the
        // face's push along the shaft beside it, and the push at the tip that makes it ride; then its share of the strength. Wood pushes a blade 60 to 580 N, and it
        // rides on 11 to 20; soil at speed presses it by what it throws, and it rides there too. The design's rule, by which the push alone
        // decides, reads 0.9346, 1.0233 and 1.0180 (a break at 102.7 and at 94.1 mm) on the three fast soils where a blade flown by hand carries 0.17, 0.18 and
        // 0.16 flatwise; the bare push breaks the blade in 10 mm of timber (1.6035). The known-wrong feels the drag alone, edgewise.
        [TestCase("timber", 3, 7768, 46.81, 62.63, 10.946, 0.2180, 0.0681)]
        [TestCase("timber", 10, 7768, 207.18, 296.03, 20.078, 0.3448, 0.2971)]
        [TestCase("bark", 10, 7768, 393.52, 577.62, 20.078, 0.6184, 0.5643)]
        [TestCase("dirt_track", 40, 1094, 59.72, 67.06, 21.542, 0.2710, 0.0802)]
        [TestCase("dirt_track", 20, 4516, 292.19, 27.17, 19.421, 0.4591, 0.4107)]
        [TestCase("dirt_track", 10, 7768, 362.15, 11.14, 20.078, 0.5715, 0.5193)]
        [TestCase("dry_crust", 10, 7768, 327.37, 7.42, 20.078, 0.5198, 0.4694)]
        [TestCase("meadow_sod", 20, 1094, 14.20, 5.43, 15.015, 0.0911, 0.0209)] // here the soil is softer than the ride: the push it bears
        public void ACarvesPushIsHeldByTheBladesFlap(string face, double bite, double rpm, double drag, double push, double held, double share, double wrongShare)
        {
            PropStrikes.PassRecord p = Carve(face, R - bite * 1e-3, rpm, true), wrong = Carve(face, R - bite * 1e-3, rpm, false);
            TestContext.Out.WriteLine($"{face} {bite} mm at {p.SpeedBefore * 30 / Math.PI:F1} rpm: {p.PeakForce:F3} N, pushed {p.Push:F3}, held {p.Held:F4}: {p.Margin:F5}; the known-wrong {wrong.Margin:F5}");
            Clauses.All(c =>
            {
                c.That(p.PeakForce, Is.EqualTo(drag).Within(0.1).Percent, "its drag, N");
                c.That(p.Push, Is.EqualTo(push).Within(0.1).Percent, "the push along the shaft beside it, N");
                c.That(p.Held, Is.EqualTo(held).Within(0.1).Percent, "the push at its tip that makes it ride, N");
                c.That(p.Margin, Is.EqualTo(share).Within(0.1).Percent, "its share of the strength");
                c.That(p.Station, Is.EqualTo(-1), "the blade holds");
                c.That(wrong.Margin, Is.EqualTo(wrongShare).Within(0.15).Percent, "the known-wrong's");
            });
        }

        // "A stone's speed is its whole jump on any pitch": along the chord and across it a section is bent to its strength at one speed, so an 11 mm stone's share is the
        // known-wrong's in the third decimal.
        [TestCase(36, 5315, 0.8855, -1, 0.8854)]
        [TestCase(36, 7768, 1.0226, 114.1, 1.0080)]
        [TestCase(22, 7768, 0.7816, -1, 0.7818)]
        public void AStonesSpeedIsItsWholeJump(int station, double rpm, double share, double tip, double wrongShare)
        {
            double r = Blade.Stations[station] * R + 0.001;
            PropStrikes.StoneHit On(bool axes) => Strikes(axes).Meet(Whole(), 1, r, rpm * Math.PI / 30 * r, 0.011);
            PropStrikes.StoneHit hit = On(true), wrong = On(false);
            TestContext.Out.WriteLine($"{r * 1e3:F1} mm, {rpm} rpm: {hit.Margin:F5}; the known-wrong {wrong.Margin:F5}");
            Assert.That(hit.Margin, Is.EqualTo(share).Within(0.0000501), "its share of the strength");
            Assert.That(hit.Broke < 0 ? -1 : Blade.Stations[hit.Broke] * R * 1e3, Is.EqualTo(tip).Within(0.0501), "the station it breaks, mm");
            Assert.That(wrong.Margin, Is.EqualTo(wrongShare).Within(0.0000501), "the known-wrong's");
        }

        // "A graze on the sections' axes": a whole blade's rim bite mm into masonry at 4,516 rpm, the face leaning (sin β 0.05) to the thrust's side, whose push adds to the drag
        // across the chord: a section breaks before the blade folds. Leaning the other way it folds where the known-wrong does.
        [TestCase(3, 114.1, 2.603, 1.0238, 108.4, 2.755)]
        [TestCase(8, 105.6, 3.320, 1.0377, 99.9, 3.597)]
        [TestCase(13, 99.9, 4.183, 1.0674, 91.3, 4.793)]
        public void AGrazeOnTheSectionsAxes(double bite, double tip, double work, double share, double folded, double foldedWork)
        {
            PropStrikes.PassRecord Pass(double tilt, bool axes) => WallTests.Meet(R - bite * 1e-3, tilt, 4516, edit: c => c.SectionAxes = axes);
            PropStrikes.PassRecord p = Pass(0.05, true);
            Clauses.All(c =>
            {
                c.That(p.Margin, Is.EqualTo(share).Within(0.2).Percent, "the break step's share");
                c.That(p.TipAfter * R * 1e3, Is.EqualTo(tip).Within(0.0501), "a section breaks at, mm");
                c.That(p.Work, Is.EqualTo(work).Within(0.5).Percent, "the work, J");
                foreach ((double tilt, bool axes) in new[] { (-0.05, true), (0.05, false), (-0.05, false) })
                {
                    PropStrikes.PassRecord o = Pass(tilt, axes);
                    c.That(o.Margin, Is.LessThan(1), "no section fails first");
                    c.That(o.TipAfter * R * 1e3, Is.EqualTo(folded).Within(0.0501), "it folds at, mm");
                    c.That(o.Work, Is.EqualTo(foldedWork).Within(0.5).Percent, "the fold's work, J");
                }
            });
        }

        // A resting blade's load is the ground's whole force, its parts along the blade's motion and along the shaft with their signs, on each section's
        // axes: a drone dropped on one blade sets or breaks it by the share written here again from the contact's own force. At the loaded
        // station those axes are the contact model's (its Flat and Edge).
        [Test]
        public void ARestingBladesLoadIsTheWholeForceOnIt()
        {
            DroneSpec skids = SkidsDrone.Spec();
            PropBlade b = skids.Blade;
            int judged = 0;
            var angle = new Corners();
            PropStrikes.RestRecord last = default;
            Clauses.All(c => RestScenarios.Block(skids, seconds: 1, drop: 0.3, edit: s => s.Contacts.StrengthSigma = 0, stepped: core =>
            {
                PropStrikes.RestRecord now = core.Strikes.LastRest;
                Corners before = angle;
                angle = core.State.RotorAngle;
                if (now.Equals(last)) return;
                last = now;
                ContactModel.RestLoad l = core.Contacts.RestLoadOf(now.Corner * skids.Props.Blades + now.Blade);
                double s = skids.Motors[now.Corner].Clockwise ? -1 : 1, psi = before[now.Corner] + 2 * Math.PI * now.Blade / skids.Props.Blades;
                Double3 f = core.State.Attitude.InverseRotate(l.Force), motion = new Double3(-Math.Sin(psi), 0, s * Math.Cos(psi));
                double along = Double3.Dot(f, motion), worst = 0;
                foreach (int k in Enumerable.Range(0, b.Stations.Length).Where(k => b.Stations[k] * R < now.Radius))
                {
                    double t = b.SectionAngle[k], arm = now.Radius - b.Stations[k] * R, form = 0.7 * b.FlexuralStrength * b.Chord[k] * b.Thickness[k] / 6;
                    double e = (along * Math.Cos(t) + f.Y * Math.Sin(t)) * arm / (form * b.Chord[k]), n = (f.Y * Math.Cos(t) - along * Math.Sin(t)) * arm / (form * b.Thickness[k]);
                    worst = Math.Max(worst, Math.Sqrt(e * e + n * n));
                }
                judged++;
                TestContext.Out.WriteLine($"blade {now.Blade} at {now.Radius * 1e3:F1} mm: {along:F2} N along its motion, {f.Y:F2} N along the shaft ({now.Edge:F2} and {now.Flat:F2} N on the loaded station): {now.Margin:F5}, by hand {worst:F5}");
                if (!now.Broke) c.That(now.Margin, Is.EqualTo(worst).Within(0.5).Percent, "its share of the strength");
            }));
            Assert.That(judged, Is.GreaterThan(0), "the drop sets or breaks the blade");
        }

        // "A gentle touch is flown on": the pilot's drone along H01_D's wall at 1 and 2 m/s, its rim let onto the face at 0.08 m/s (StrikeScenarios.Graze).
        // By hand (w27_pitch.py section 6.2b) the touch takes 4 to 5 passes in 0.2 s, under half of what the rotor holds, and its push slows the drone's way in: so its
        // blades are cut and it flies on, on every seed. It flies who hovers at the end, upright with nothing pressing on it for a second. A flight that
        // met an edge across its way (a jamb, square on at its own speed: the same hand has the rotor stopped in 5 passes, 19 ms) is no touch
        // and is left out. The known-wrong breaks touched blades at their roots and loses some of the flights.
        [Test]
        public void AGentleTouchIsFlownOn()
        {
            StrikeScenarios.SouthWall(out _, out Double3 n, out _, out _);
            var flights = (from axes in new[] { true, false } from v in axes ? new[] { 1.0, 2 } : new[] { 1.0 } from bite in new[] { 0.001, 0.003, 0.005 } from seed in Enumerable.Range(1, 8)
                           select (axes, v, bite, seed: (ulong)seed)).ToArray();
            var ends = new (bool Touch, bool Flies, double Shortest)[flights.Length];
            System.Threading.Tasks.Parallel.For(0, flights.Length, i =>
            {
                var f = flights[i];
                var passes = new List<PropStrikes.PassRecord>();
                int step = 0, pressed = 0, faces = 0, edges = 0;
                FlightCore core = null;
                StrikeScenarios.GrazeResult r = StrikeScenarios.Graze(Spec, f.v, f.bite, 0.3, 4, f.seed, true, s =>
                {
                    StrikeScenarios.Airframe(Spec)(s);
                    s.Contacts.SectionAxes = f.axes;
                }, (_, c) => (core = c).Strikes.Record = passes, (c, _) =>
                {
                    step++;
                    if (c.Trace.ContactForce.Length() > 0) pressed = step;
                    faces += passes.Count(p => Double3.Dot(p.Normal, n) > 0.9);
                    edges += passes.Count(p => !(Double3.Dot(p.Normal, n) > 0.9));
                    passes.Clear();
                });
                ends[i] = (faces > 0 && edges == 0, step - pressed > 1000 && r.EndSpeed < 0.5 && core.State.Attitude.Rotate(new Double3(0, 1, 0)).Y > 0.9,
                    127 * Math.Min(r.TipA, Math.Min(r.TipB, r.TipC)));
            });
            Clauses.All(c =>
            {
                foreach (var g in Enumerable.Range(0, flights.Length).GroupBy(i => (flights[i].axes, flights[i].v)))
                {
                    int[] touches = g.Where(i => ends[i].Touch).ToArray();
                    int flies = touches.Count(i => ends[i].Flies);
                    TestContext.Out.WriteLine($"{(g.Key.axes ? "" : "the known-wrong, ")}{g.Key.v} m/s: {touches.Length} of {g.Count()} touch the face alone, {flies} of them fly on; the shortest blade {touches.Min(i => ends[i].Shortest):F0} mm");
                    c.That(touches.Length, Is.GreaterThan(g.Count() / 2), $"the premise: touches at {g.Key.v} m/s");
                    if (g.Key.axes) c.That(flies, Is.EqualTo(touches.Length), $"flown on after a touch at {g.Key.v} m/s");
                    else c.That(touches.Min(i => ends[i].Shortest), Is.LessThan(20), "the known-wrong's shortest blade, broken at its root, mm");
                }
                c.That(Enumerable.Range(0, flights.Length).Where(i => flights[i].axes && ends[i].Touch).Min(i => ends[i].Shortest), Is.GreaterThan(50), "the shortest blade a touch leaves, mm");
            });
        }

        // The header's entry 58 carries the switch; a log without the entry flew model 140's law or older.
        [Test]
        public void TheHeaderCarriesTheSectionsAxes()
        {
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, null);
            var core = new FlightCore(setup);
            foreach (bool on in new[] { true, false })
            {
                setup.Contacts.SectionAxes = on;
                byte[] log = LogHeader.For(setup, core).Encode(), older = ShaftTests.Without(log, 58);
                Assert.That(older.Length, Is.EqualTo(log.Length - 8), "the entry's tag, its length and two bytes");
                Assert.That(LogHeader.Read(new MemoryStream(log)).Contacts.SectionAxes, Is.EqualTo(on));
                Assert.That(LogHeader.Read(new MemoryStream(older)).Contacts.SectionAxes, Is.False, "a log without the entry");
            }
        }

        // A log without the measured blade's entry 60 (model 137's or older) flew the published pitch's helix, and its blades' roots were in
        // nobody's mass.
        [Test]
        public void AHeaderWithoutTheBladeSheetsEntryFlewTheHelix()
        {
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, null);
            setup.Flapping = Spec.BuildFlapping();
            var core = new FlightCore(setup);
            LogHeader header = LogHeader.For(setup, core);
            header.SetDrone(Spec, Spec.Nominal);
            byte[] log = header.Encode();
            LogHeader now = LogHeader.Read(new MemoryStream(log)), older = LogHeader.Read(new MemoryStream(ShaftTests.Without(log, 60)));
            Assert.That((now.Flapping.SheetAngles, now.Propulsion.Rotor.Blade.RootMass, now.Blade.RootMass), Is.EqualTo((true, Blade.RootMass, Blade.RootMass)));
            Assert.That((older.Flapping.SheetAngles, older.Propulsion.Rotor.Blade.RootMass, older.Blade.RootMass), Is.EqualTo((false, 0.0, 0.0)));
        }

        // fl's level disc rm from its hub in a face that reaches past its rim, its rotor at rpm and the drone held: its first pass, every blade at the
        // table's strength; in soil without its stones or its groove, the whole frontal band a first pass takes.
        static PropStrikes.PassRecord Carve(string face, double rm, double rpm, bool axes)
        {
            bool soil = face != "timber" && face != "bark";
            var world = new FlightWorld(new FloorWorld(-100, soil ? face : "dirt_track", "timber", "bark"));
            var outward = new Double3(-Math.Sqrt(0.5), 0, Math.Sqrt(0.5));
            ContactShape disc = Array.Find(Spec.BuildContacts(Spec.Nominal, new MaterialRow[0], 0).Shapes, s => s.Role == ContactRole.Disc && s.Corner == fl);
            var box = new ShapeGeometry
            {
                Kind = ShapeKind.Box, Center = StrikeScenarios.Sky + disc.A + outward * (rm + 0.1), AxisX = Double3.Cross(new Double3(0, 1, 0), outward), AxisY = new Double3(0, 1, 0),
                AxisZ = outward, HalfExtents = new Double3(0.128, 0.128, 0.1),
            };
            if (soil) box.Surface = Enumerable.Range(1, 255).Select(i => (byte)i).First(i => world.Query.SurfaceName(i) == face);
            else box.Material = world.Query.MaterialId(face);
            SurfaceTable table = SoilScenarios.Table().Clone();
            for (int i = 0; i < table.Surfaces.Length; i++) table.Surfaces[i].Dry.StoneFraction = 0;
            double speed = rpm * Math.PI / 30, set = speed;
            PropStrikes.PassRecord p = default;
            for (int round = 0; round < 3; round++) // the step's drive turns the rotor on before the pass
            {
                FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky + new Double3(0, 1, 0), Quat.Identity, StrikeScenarios.One(box), world: world, table: table);
                (setup.Contacts.StrengthSigma, setup.Contacts.Groove, setup.Contacts.SectionAxes) = (0, false, axes);
                var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(Spec));
                rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                for (int k = 0; k < 400 && !rig.Core.Strikes.Record.Exists(r => r.Corner == fl); k++)
                {
                    rig.Now.RotorSpeed[fl] = set;
                    rig.Step(StrikeScenarios.Sky, default);
                }
                p = rig.Core.Strikes.Record.First(r => r.Corner == fl);
                set += speed - p.SpeedBefore;
            }
            return p;
        }
    }
}
