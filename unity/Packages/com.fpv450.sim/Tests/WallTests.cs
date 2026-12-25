using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.9c: a hard face past a blade's tip (docs/reviews/w27-strikes.md section 3), on drone.json's three blades. fl's disc is put
    // level at a masonry face in one step, its rotor at a set speed, and its first pass read.
    public sealed class WallTests
    {
        const double R = 0.127;
        const int fl = 3;
        static readonly Double3 Out = new Double3(-Math.Sqrt(0.5), 0, Math.Sqrt(0.5)), Up = new Double3(0, 1, 0);

        static readonly DroneSpec Spec = RepositoryDrone.Spec();
        static readonly ContactShape Disc = Array.Find(Spec.BuildContacts(Spec.Nominal, new MaterialRow[0], 0).Shapes, s => s.Role == ContactRole.Disc && s.Corner == fl);
        static readonly double Root = (Spec.Blade.Stations[0] - 0.5 * Spec.Blade.Span) * R;
        static readonly double Friction = Array.Find(ContactScenarios.RepositoryMaterials(out _), m => m.Name == "masonry").KineticFriction;

        // "A face inside the blade's root pushes by the root's lever": the face stands at the hub's height 4 mm behind its axis to 100 mm
        // outside it, upright and tilted, met at the hover's speed and a crawl. What the pass gives the drone is what it took from the rotor:
        // its drag is at most the rotor's lost momentum over the radius the face's force acts at, never under the root's 12.7 mm (the tip's
        // for a blade that slides over the face), its push along the face's normal at most the one whose friction there is that momentum,
        // and it turns the drone about the rotor's axis by nothing. The known-wrong, model 133's (ContactSpec.StrikeLever off), takes the
        // meeting's own radius: 0.09 mm from the axis one pass pushes the drone over 50 N·s.
        [Test]
        public void AFacesPushIsTheRotorsMomentumOverItsOwnLever()
        {
            double worst = 0;
            int inside = 0, slid = 0;
            foreach (bool lever in new[] { true, false })
                foreach (double tilt in new[] { 0, 0.5, 0.9 })
                    foreach (double off in new[] { -0.004, 0.00009, 0.006, 0.02, 0.05 })
                        foreach (double rpm in new[] { 7768.0, 1000 })
                        {
                            (PropStrikes.PassRecord p, StrikeScenarios.Rig rig) = First(tilt, off + Disc.HalfThickness * tilt, rpm, c => c.StrikeLever = lever);
                            double lost = p.Inertia * (p.SpeedBefore - p.SpeedAfter), at = Slid(p) ? p.TipBefore * R : p.Radius;
                            double push = Double3.Dot(p.Impulse, p.Normal), drag = (p.Impulse - p.Normal * push).Length();
                            Double3 hub = Disc.A - rig.Core.Body.CenterOfMass, turned = rig.Core.Body.Inertia * rig.DeltaRate;
                            double spun = turned.Y - Double3.Cross(hub, p.Impulse).Y;
                            TestContext.Out.WriteLine($"{(lever ? "" : "known-wrong ")}sin β {tilt:F1}, {off * 1e3:F2} mm off the axis, {rpm:F0} rpm: {StrikeScenarios.Line(p)}; lost {lost * 1e3:F3} mN·m·s, drag {drag:F4}, push {push:F4} N·s, about the axis {spun * 1e3:F4} mN·m·s");
                            if (!lever)
                            {
                                worst = Math.Max(worst, p.Impulse.Length());
                                continue;
                            }
                            if (p.Radius == Root) inside++;
                            if (Slid(p)) slid++;
                            Clauses.All(c =>
                            {
                                c.That(lost, Is.GreaterThan(0), "the pass takes from the rotor");
                                c.That(p.Radius, Is.GreaterThanOrEqualTo(Root), "the blade is met no nearer than its root");
                                c.That(drag * at, Is.LessThanOrEqualTo(lost * (1 + 1e-9)), "the drag's moment, N·m·s");
                                c.That(Friction * push * at, Is.LessThanOrEqualTo(lost * (1 + 1e-9)), "the push's friction's moment, N·m·s");
                                c.That(spun, Is.EqualTo(0).Within(1e-12), "nothing about the rotor's axis, N·m·s");
                            });
                        }
            TestContext.Out.WriteLine($"{inside} passes met at the root, {slid} slid over the face; the known-wrong's largest impulse {worst:F2} N·s");
            Assert.That(inside, Is.GreaterThan(0));
            Assert.That(slid, Is.GreaterThan(0));
            Assert.That(worst, Is.GreaterThan(50), "the known-wrong takes the meeting's own lever");
        }

        // The header's entry 53 carries the wall's switches and value.
        [Test]
        public void TheHeaderCarriesTheWall()
        {
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, null);
            var core = new FlightCore(setup);
            foreach (bool on in new[] { true, false })
            {
                setup.Contacts.StrikeLever = on;
                ContactSpec read = LogHeader.Read(new System.IO.MemoryStream(LogHeader.For(setup, core).Encode())).Contacts;
                Assert.That(read.StrikeLever, Is.EqualTo(on));
            }
        }

        // Whether a pass slid over its face: its load is then a slap's, a quarter of the tip's flap period long.
        static bool Slid(in PropStrikes.PassRecord p) =>
            Math.Abs(p.LoadTime - Math.PI / (2 * Math.Sqrt(4 * Math.PI * Math.PI * 150 * 150 + 0.193 * p.SpeedBefore * p.SpeedBefore))) < 1e-12;

        // The first pass of fl's blades at a masonry face tilted sin β to its disc whose plane lies off m from the hub along its
        // own normal, the blades cut to tip (r/R) first and every blade at the table's strength; and the rig.
        static (PropStrikes.PassRecord, StrikeScenarios.Rig) First(double tilt, double off, double rpm, Action<ContactSpec> edit, double tip = 1)
        {
            Double3 n = Up * tilt - Out * Math.Sqrt(1 - tilt * tilt), along = Double3.Cross(n, Double3.Cross(Up, Out)), hub = StrikeScenarios.Sky + Disc.A;
            var face = new ShapeGeometry
            {
                Kind = ShapeKind.Box, Center = hub - n * (off + 0.1), AxisX = Double3.Cross(Up, Out), AxisY = along, AxisZ = n, HalfExtents = new Double3(0.15, 0.15, 0.1),
                Material = RangeScenarios.World.MaterialId("masonry"),
            };
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky + Up, Quat.Identity, StrikeScenarios.One(face));
            setup.Contacts.StrengthSigma = 0;
            edit(setup.Contacts);
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(Spec));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            for (int b = 0; b < 3; b++)
                if (tip < 1) rig.Core.Propulsion.Rotor(fl).Blade(b).Trim(tip);
            for (int k = 0; k < 200; k++)
            {
                rig.Now.RotorSpeed[fl] = rpm * 2 * Math.PI / 60;
                rig.Step(StrikeScenarios.Sky, default);
                if (rig.Core.Strikes.Record.Count > 0) break;
            }
            return (rig.Core.Strikes.Record.First(), rig);
        }
    }
}
