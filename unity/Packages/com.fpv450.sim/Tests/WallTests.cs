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
        static readonly ContactSpec Contacts = Spec.BuildContacts(Spec.Nominal, new MaterialRow[0], 0);
        static readonly ContactShape Disc = Array.Find(Contacts.Shapes, s => s.Role == ContactRole.Disc && s.Corner == fl);
        static readonly double Root = (Spec.Blade.Stations[0] - 0.5 * Spec.Blade.Span) * R;
        static readonly double Friction = Array.Find(ContactScenarios.RepositoryMaterials(out _), m => m.Name == "masonry").KineticFriction;

        // "A face inside the blade's root pushes by the root's lever": the face stands at the hub's height 4 mm behind its axis to 100 mm
        // outside it, upright and tilted, met at the hover's speed and a crawl. What the pass gives the drone is what it took from the rotor:
        // its drag is at most the rotor's lost momentum over the radius the face's force acts at, never under the root's 12.7 mm (the tip's
        // for a blade that slides over the face), its push along the face's normal at most the one whose friction there is that momentum,
        // and it turns the drone about the rotor's axis by nothing. The known-wrong, model 135's (ContactSpec.StrikeLever off), takes the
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
                                if (!Slid(p) || !(p.Radius > Root)) return;
                                // A blade that slides over the face tilts the drone from where its tip is on the arc's mean, sin α/α of r_tip out.
                                double half = Math.Acos(p.Radius / at);
                                Double3 point = p.Point - rig.Now.Position + Out * (at * Math.Sin(half) / half - p.Radius);
                                c.That((turned - Double3.Cross(point - rig.Core.Body.CenterOfMass, p.Impulse) - Up * p.Reaction.Y).Length(), Is.EqualTo(0).Within(1e-12), "the moment of a push at its tip, N·m·s");
                            });
                        }
            TestContext.Out.WriteLine($"{inside} passes met at the root, {slid} slid over the face; the known-wrong's largest impulse {worst:F2} N·s");
            Assert.That(inside, Is.GreaterThan(0));
            Assert.That(slid, Is.GreaterThan(0));
            Assert.That(worst, Is.GreaterThan(50), "the known-wrong takes the meeting's own lever");
        }

        // The shaft takes a slide's load where the tip is, as the drone does: a blade that slides over a face 14 mm from the axis at sin β 0.995 has
        // it 86 mm out on the arc's mean, sin α/α of r_tip. By hand the moment at the upper bearing is the lever's and that arm's, M = (l·ŷ + r) ×
        // F, and the bearings share it over their spacing s, M/s below and −F − M/s above; their ratio is the point's alone. (With a
        // bearing's rating of a micronewton every load leaves its peak.) The known-wrong puts the load at the meeting point.
        [Test]
        public void TheShaftTakesASlidesLoadAtItsTip()
        {
            (PropStrikes.PassRecord p, StrikeScenarios.Rig rig) = First(0.995, 0.014 * Math.Sqrt(1 - 0.995 * 0.995) + Disc.HalfThickness * 0.995, 7768, c =>
            {
                c.Motors = Array.ConvertAll(c.Motors, m => m); // the test's own
                MotorInternals m = c.Motors[fl];
                m.BearingStaticRating = 1e-6;
                c.Motors[fl] = m;
            });
            MotorShaft shaft = rig.Core.Contacts.Shafts;
            double tip = p.TipBefore * R, half = Math.Acos(p.Radius / tip);
            Double3 meeting = p.Point - rig.Now.Position - Disc.A, mean = meeting + Out * (tip * Math.Sin(half) / half - p.Radius);
            double Ratio(Double3 at)
            {
                Double3 m = Double3.Cross(Up * shaft.Lever(fl) + at, p.Impulse), f = p.Impulse;
                Double3 below = Double3.Cross(new Double3(m.X, 0, m.Z), Up) * (1 / shaft.Spacing(fl));
                return below.Length() / (new Double3(-f.X, 0, -f.Z) - below).Length();
            }
            double flown = shaft.PeakLower(fl) / shaft.PeakUpper(fl);
            TestContext.Out.WriteLine($"{StrikeScenarios.Line(p)}: below over above {flown:F6}, by hand {Ratio(mean):F6} at {(Double3.Dot(mean, Out)) * 1e3:F1} mm, {Ratio(meeting):F6} at the meeting's {Double3.Dot(meeting, Out) * 1e3:F1} mm; the lower bearing {shaft.PeakLower(fl):F3} N");
            Clauses.All(c =>
            {
                c.That(Slid(p), Is.True, "it slides over the face");
                c.That(shaft.PeakLower(fl), Is.GreaterThan(0), "the shaft is loaded");
                c.That(flown, Is.EqualTo(Ratio(mean)).Within(1e-6).Percent, "the bearings' shares, by the tip's place");
                c.That(Math.Abs(Ratio(meeting) / Ratio(mean) - 1), Is.GreaterThan(0.05), "the meeting point's are others");
            });
        }

        // "A blade bends over a face only within its flap": at 7,768 rpm it flaps over a face of sin β 0.05, 0.07, 0.20, 0.50 and 1 with its tip up to
        // 1.7, 2.4, 6.8, 17.1 and 34.2 mm past it, where the flap's force is the one that breaks a station (51.1 N); 7 % past each the
        // face stops it. The known-wrong, model 135's (ContactSpec.WallFold off), bends over three times the bite.
        [TestCase(0.05, 1.7)]
        [TestCase(0.07, 2.4)]
        [TestCase(0.20, 6.8)]
        [TestCase(0.50, 17.1)]
        [TestCase(1.00, 34.2)]
        public void ABladeBendsOverAFaceOnlyWithinItsFlap(double tilt, double bite)
        {
            PropStrikes.PassRecord Pass(double p, bool wall) =>
                First(tilt, R * Math.Sqrt(1 - tilt * tilt) + Disc.HalfThickness * tilt - p * 1e-3, 7768, c => c.WallFold = wall).Item1;
            PropStrikes.PassRecord under = Pass(0.93 * bite, true), over = Pass(1.07 * bite, true), wrong = Pass(3 * bite, false);
            TestContext.Out.WriteLine($"{0.93 * bite:F2} mm: {StrikeScenarios.Line(under)}");
            TestContext.Out.WriteLine($"{1.07 * bite:F2} mm: {StrikeScenarios.Line(over)}");
            TestContext.Out.WriteLine($"the known-wrong, {3 * bite:F2} mm: {StrikeScenarios.Line(wrong)}");
            Clauses.All(c =>
            {
                c.That(Slid(under), Is.True, "it bends over the face inside its flap");
                c.That(Slid(over), Is.False, "the face stops it past that");
                c.That(over.BendForce / under.BendForce, Is.EqualTo(1.07 / 0.93).Within(0.5).Percent, "the flap's force is as the bite, N");
                c.That(Slid(wrong), Is.True, "the known-wrong bends over any bite");
            });
        }

        // A blade swings no farther than it is long: a stub cut at 22.7 mm, 10 mm of blade, met 20 mm from the hub at sin β 0.07 would have to swing
        // 38 mm to clear the face. Its short arm would hold the 60 N that asks; the face stops it.
        [Test]
        public void AStubDoesNotFlapPastItsLength()
        {
            PropStrikes.PassRecord p = Meet(0.020, 0.07, 7768, Spec.Blade.Stations[3]);
            Assert.That(p.TipBefore * R * 1e3, Is.EqualTo(22.7).Within(0.06), "the stub, mm");
            Assert.That(p.BendForce, Is.EqualTo(60).Within(3), "its flap's force, N");
            Assert.That(Slid(p), Is.False, "the face stops it");
        }

        // A shallow bite is ridden over: at sin β 0.01, past the flap's 0.36 mm (0.002 for the cut blade), a blade 0.4 to 0.6 mm into the face bows under a push too short to
        // snap it, and one cut at 115.6 mm, too thick to bow, gives 0.3 mm by its own length under 677 N. It slides by whole; the rotor pays its
        // friction and the drone is pushed off. The known-wrong chips each. (Model 126's pointed tip gave more by its own length: it rode 2 mm.)
        [TestCase(4516, 0.4, 1.0, 5.63, 3.38, 0.1026, 79)]
        [TestCase(4516, 0.5, 1.0, 7.91, 4.45, 0.1353, 71)]
        [TestCase(4516, 0.6, 1.0, 10.44, 5.48, 0.1666, 62)]
        [TestCase(4516, 0.3, 0.91, 1.38, 3.09, 0.1031, 81)]
        [TestCase(7768, 0.3, 0.91, 0.80, 3.09, 0.0600, 94)]
        [TestCase(7768, 0.5, 0.91, 1.73, 6.68, 0.1297, 86)]
        public void AShallowBiteIsRiddenOver(double rpm, double bite, double cut, double growth, double work, double push, double speed)
        {
            double tip = cut < 1 ? Spec.Blade.Stations[35] + 0.5 * Spec.Blade.Span : 1, tilt = cut < 1 ? 0.002 : 0.01;
            PropStrikes.PassRecord p = Meet(tip * R - bite * 1e-3, tilt, rpm, tip), wrong = Meet(tip * R - bite * 1e-3, tilt, rpm, tip, c => c.WallFold = false);
            Clauses.All(c =>
            {
                c.That(Slid(p), Is.False, "past its flap");
                c.That(p.Mode, Is.EqualTo(StrikeMode.Wear), "it slides by on its end");
                Hand(c, p, growth, tip * R * 1e3, work, push);
                c.That(p.SpeedAfter / p.SpeedBefore * 100, Is.EqualTo(speed).Within(1), "the speed left, %");
                c.That(wrong.TipAfter, Is.LessThan(tip), "the known-wrong chips it");
            });
        }

        // The deepest bite a blade rides over whole, mm, and what the next one leaves: the same faces leaning to the thrust's side, whose push adds
        // to the drag across the chord, and to the other (sin β under 0). At 4,516 rpm the push past a whole blade's ride snaps the tip its bow folds; faster the fold
        // comes too late, and a blade pushed to the thrust's side breaks first, from a shallower bite.
        [TestCase(4516, 1.0, 0.01, 0.60, 114.1, false)]
        [TestCase(4516, 1.0, -0.01, 0.60, 114.1, false)]
        [TestCase(7768, 1.0, 0.01, 0.43, 111.3, true)]
        [TestCase(7768, 1.0, -0.01, 0.56, 117.0, false)]
        [TestCase(4516, 0.91, 0.002, 0.45, 99.9, true)]
        [TestCase(4516, 0.91, -0.002, 0.46, 99.9, true)]
        [TestCase(7768, 0.91, 0.002, 0.55, 102.7, true)]
        public void AShallowBitePastItsRideCutsTheTip(double rpm, double cut, double tilt, double ridden, double left, bool breaks)
        {
            double tip = cut < 1 ? Spec.Blade.Stations[35] + 0.5 * Spec.Blade.Span : 1;
            PropStrikes.PassRecord p = Meet(tip * R - (ridden - 0.005) * 1e-3, tilt, rpm, tip), past = Meet(tip * R - (ridden + 0.015) * 1e-3, tilt, rpm, tip);
            Clauses.All(c =>
            {
                c.That(p.Mode, Is.EqualTo(StrikeMode.Wear), "it slides by on its end");
                c.That(p.Margin, Is.LessThan(1), "no section fails");
                c.That(past.Mode, Is.EqualTo(StrikeMode.Break), "a hundredth of a millimetre deeper it does not");
                c.That(past.Margin, breaks ? Is.GreaterThan(1) : Is.LessThan(1), "a section fails first, or the fold does it");
                c.That(past.TipAfter * R * 1e3, Is.EqualTo(left).Within(0.06), "the tip left, mm");
            });
        }

        // A steeper face past the flap bends the blade flatwise too, and breaks it sooner: at 7,768 rpm 115 mm from the hub at sin β 0.3, and
        // 100 mm at 0.6, leaning to the thrust's side; leaning the other way (under 0) its push takes from the drag's bending edgewise and adds to it
        // less across the chord, and the blade breaks farther in.
        [TestCase(115, 0.3, 17.47, 111.3, 4.63, 0.0862)]
        [TestCase(115, -0.3, 17.47, 105.6, 6.09, 0.1137)]
        [TestCase(100, 0.6, 18.35, 97.0, 6.40, 0.1363)]
        [TestCase(100, -0.6, 18.35, 94.1, 5.42, 0.1140)]
        public void ASteeperFaceBreaksTheBladeFlatwiseToo(double face, double tilt, double growth, double tip, double work, double push)
        {
            PropStrikes.PassRecord p = Meet(face * 1e-3, tilt, 7768);
            Clauses.All(c =>
            {
                c.That(p.Margin, Is.GreaterThan(1), "a section fails");
                Hand(c, p, growth, tip, work, push);
            });
        }

        // "A graze cuts the tips and the rotor turns on": the rim 3, 5, 8 and 13 mm into masonry at 4,516 rpm. The face's push along the blade
        // folds it, and it snaps half a wave inside the face; where the face leans to the thrust's side (sin β 0.05) its push adds to the drag across the chord and a
        // section breaks before that, nearer the tip. The rotor pays the fracture and the rub until then and keeps 68 % of its speed
        // at least. The known-wrong chips one station off, wherever the face is.
        [TestCase(3, 0.05, 19.39, 114.1, 2.60, 0.075, 84)]
        [TestCase(5, 0.05, 24.87, 108.4, 2.70, 0.078, 84)]
        [TestCase(8, 0.05, 28.41, 105.6, 3.32, 0.100, 79)]
        [TestCase(13, 0.05, 32.34, 99.9, 4.18, 0.132, 73)]
        [TestCase(3, -0.05, 19.39, 108.4, 2.75, 0.079, 83)]
        [TestCase(5, -0.05, 24.87, 105.6, 2.73, 0.079, 83)]
        [TestCase(8, -0.05, 28.41, 99.9, 3.60, 0.107, 77)]
        [TestCase(13, -0.05, 32.34, 91.3, 4.79, 0.150, 68)]
        public void AGrazeCutsTheTipsAndTheRotorTurnsOn(double bite, double tilt, double growth, double tip, double work, double push, double speed)
        {
            PropStrikes.PassRecord p = Meet(R - bite * 1e-3, tilt, 4516), wrong = Meet(R - bite * 1e-3, tilt, 4516, edit: c => c.WallFold = false);
            Clauses.All(c =>
            {
                c.That(p.Mode, Is.EqualTo(StrikeMode.Break), "logged as a break");
                c.That(p.Margin, tilt > 0 ? Is.GreaterThan(1) : Is.LessThan(1), "a section fails, or none does before the fold");
                Hand(c, p, growth, tip, work, push);
                c.That(p.SpeedAfter / p.SpeedBefore * 100, Is.EqualTo(speed).Within(1), "the speed left, %");
                c.That(wrong.TipAfter * R * 1e3, Is.GreaterThan(125), "the known-wrong's tip, mm");
            });
        }

        // "A wall at speed leaves stubs": at 7,300 rpm the faces of a drone driven into masonry at 10 m/s, 119.9, 91.7, 64.3 and 38.6 mm from the
        // hub, meet a whole blade, two more and the first again: each breaks a blade 9 to 12 mm inside the face, for 3.0 to 9.4 J. The rotor
        // keeps its blades' inner halves, where edgewise strength alone broke them at their roots. Leaning the other way (sin β under 0) the first face folds the blade
        // and the next two break it farther in.
        [TestCase(119.9, 0.07, 127.0, 16.76, 111.3, 4.00, 0.0753)]
        [TestCase(91.7, 0.07, 127.0, 25.42, 79.9, 9.36, 0.2312)]
        [TestCase(64.3, 0.07, 127.0, 26.49, 54.1, 5.83, 0.1892)]
        [TestCase(38.6, 0.07, 111.3, 24.51, 28.4, 3.03, 0.1311)]
        [TestCase(119.9, -0.07, 127.0, 16.76, 102.7, 5.68, 0.1076)]
        [TestCase(91.7, -0.07, 127.0, 25.42, 62.7, 9.53, 0.2312)]
        [TestCase(64.3, -0.07, 127.0, 26.49, 42.7, 5.92, 0.1892)]
        public void AWallAtSpeedLeavesStubs(double face, double tilt, double from, double growth, double tip, double work, double push)
        {
            // A blade cut at a station holds half that station: the hand's 111.3 mm.
            double cut = from < 127 ? Spec.Blade.Stations.OrderBy(x => Math.Abs(x * 127 - from)).First() : 1;
            PropStrikes.PassRecord p = Meet(face * 1e-3, tilt, 7300, cut), wrong = Meet(face * 1e-3, tilt, 7300, cut, c => c.WallFold = false);
            Clauses.All(c =>
            {
                c.That(p.Mode, Is.EqualTo(StrikeMode.Break), "it breaks");
                c.That(p.Margin, tilt < 0 && face > 100 ? Is.LessThan(1) : Is.GreaterThan(1), "by the fold, or by the face's force");
                Hand(c, p, growth, tip, work, push);
                c.That(wrong.TipAfter, Is.GreaterThan(cut - 1.5 * Spec.Blade.Span), "the known-wrong takes a station off");
            });
        }

        // "The crush pays its friction on the section under it": with no fold a 3 mm bite into steel at 7,768 rpm, the face leaning away from the thrust's side, is
        // crushed back to the face for 3.04 J of crush and 8.65 J of friction, at 0.79 of the blade's strength. (Leaning to the thrust's side steel breaks it, 1.19,
        // and masonry's drag, twice steel's, breaks it on both, 1.32 and 1.18.) The
        // known-wrong pays the face's whole force over the tip's whole arc, 13.0 J; it is met by the same crush, its blade too stiff to flap
        // over the face (150 Hz to 15 kHz).
        [Test]
        public void TheCrushPaysItsFrictionOnTheSectionUnderIt()
        {
            PropStrikes.PassRecord p = Meet(R - 0.003, -0.05, 7768, edit: c => c.FoldGrowth = 1e9, face: "steel");
            PropStrikes.PassRecord wrong = Meet(R - 0.003, -0.05, 7768, edit: c => (c.WallFold, c.FlapFrequency) = (false, 15000), face: "steel");
            Clauses.All(c =>
            {
                c.That(p.Mode, Is.EqualTo(StrikeMode.Crush), "crushed back");
                c.That(p.Margin, Is.EqualTo(0.790).Within(0.5).Percent, "of its strength");
                foreach ((double tilt, string face, double share) in new[] { (0.05, "steel", 1.193), (0.05, "masonry", 1.319), (-0.05, "masonry", 1.181) })
                    c.That(Meet(R - 0.003, tilt, 7768, edit: s => s.FoldGrowth = 1e9, face: face).Margin, Is.EqualTo(share).Within(0.5).Percent, face + " breaks it");
                c.That(p.TipAfter * R * 1e3, Is.EqualTo(124.0).Within(0.06), "to the face, mm");
                c.That(p.Friction, Is.EqualTo(8.65).Within(1).Percent, "its friction, J");
                c.That(p.Work - p.Friction, Is.EqualTo(3.04).Within(1).Percent, "its crush, J");
                c.That(wrong.Friction, Is.EqualTo(13.0).Within(1).Percent, "the known-wrong's friction, J");
            });
        }

        // A rotor too slow to pay for the fold stops on the wall with its blade whole but for what its energy crushes: at 600 rpm it holds 0.17 J of
        // the 0.31 J a 3 mm bite asks, 3 % of the 5.4 J that would crush it back.
        [Test]
        public void ASlowRotorStopsOnTheWallWithItsBladeWhole()
        {
            PropStrikes.PassRecord p = Meet(R - 0.003, 0.05, 600);
            Clauses.All(c =>
            {
                c.That(p.Jammed, Is.True, "it stops");
                c.That(p.SpeedAfter, Is.Zero, "dead");
                c.That(p.Growth, Is.GreaterThan(4), "short of its fold");
                c.That(p.TipAfter * R * 1e3, Is.InRange(126.8, 126.999), "crushed back by its energy alone, mm");
            });
        }

        // A blade broken at its root is lost: what is left of it is the hub's, and meets no face the hub is in. No pass, no strike logged.
        [Test]
        public void ABladeBrokenAtItsRootMeetsNothing()
        {
            StrikeScenarios.Rig rig = Against(0, 0.002, c => { });
            for (int b = 0; b < 3; b++) rig.Core.Propulsion.Rotor(fl).Blade(b).Trim(Spec.Blade.Stations[0]);
            rig.Hold(StrikeScenarios.Sky, 60);
            Assert.That(rig.Core.Strikes.Record.Count(r => r.Corner == fl), Is.Zero);
        }

        // The drone into the wall at 10 m/s: no pass at a hard face past a blade's tip gives it more than the rotor lost: by the drag's
        // moment and the push's friction's, at the radius the face's force acts at. On model 135 the first passes push it over 10 times that.
        [Test]
        public void AFlownWallGivesNoMoreThanItsRotorsHad()
        {
            foreach (bool on in new[] { true, false })
            {
                List<PropStrikes.PassRecord> passes = null;
                BreakScenarios.Strike(Spec, BreakScenarios.Target.Wall, 10, 1, 0.5, (core, since) =>
                {
                    if (passes != null) return;
                    core.Strikes.Record = passes = new List<PropStrikes.PassRecord>();
                    core.Contacts.Spec.StrikeLever = core.Contacts.Spec.WallFold = on;
                });
                double drag = 0, push = 0;
                int met = 0;
                foreach (PropStrikes.PassRecord p in passes)
                {
                    if (p.Mode == StrikeMode.Glance || !(p.BendForce > 0) || !(p.SpeedBefore > p.SpeedAfter)) continue;
                    met++;
                    double lost = p.Inertia * (p.SpeedBefore - p.SpeedAfter), at = Slid(p) ? p.TipBefore * R : p.Radius, along = Double3.Dot(p.Impulse, p.Normal);
                    drag = Math.Max(drag, (p.Impulse - p.Normal * along).Length() * at / lost);
                    push = Math.Max(push, Friction * along * at / lost);
                }
                TestContext.Out.WriteLine($"{(on ? "" : "the known-wrong: ")}{met} passes; over the rotor's lost momentum, the drag's moment at most {drag:F3}, the push's friction's {push:F3}");
                Assert.That(met, Is.GreaterThan(5));
                if (on) Assert.That(Math.Max(drag, push), Is.LessThanOrEqualTo(1 + 1e-9));
                else Assert.That(push, Is.GreaterThan(10), "the known-wrong's push");
            }
        }

        // A pass against the hand's: the growth of the blade's bow, the tip left (mm), the work (J) and the push along the face's normal (N·s).
        static void Hand(Clauses c, in PropStrikes.PassRecord p, double growth, double tip, double work, double push)
        {
            c.That(p.Growth, Is.EqualTo(growth).Within(0.5).Percent, "its bow's growth over the pass");
            c.That(p.TipAfter * R * 1e3, Is.EqualTo(tip).Within(0.06), "the tip left, mm");
            c.That(p.Work, Is.EqualTo(work).Within(3).Percent, "the work, J");
            c.That(Double3.Dot(p.Impulse, p.Normal), Is.EqualTo(push).Within(3).Percent, "the push along the face's normal, N·s");
        }

        // The header's entry 53 carries the wall's switches and value.
        [Test]
        public void TheHeaderCarriesTheWall()
        {
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky, Quat.Identity, null);
            var core = new FlightCore(setup);
            setup.Contacts.FoldGrowth = 6;
            foreach ((bool lever, bool wall) in new[] { (true, true), (true, false), (false, true) })
            {
                (setup.Contacts.StrikeLever, setup.Contacts.WallFold) = (lever, wall);
                ContactSpec read = LogHeader.Read(new System.IO.MemoryStream(LogHeader.For(setup, core).Encode())).Contacts;
                Assert.That((read.StrikeLever, read.WallFold, read.FoldGrowth), Is.EqualTo((lever, wall, 6.0)));
            }
        }

        // The first pass at a face that meets the blade at rm (m) from the hub, the blade cut to tip (r/R).
        // Its normal leans to the thrust's side, or to the other for a tilt under 0.
        internal static PropStrikes.PassRecord Meet(double rm, double tilt, double rpm, double tip = 1, Action<ContactSpec> edit = null, string face = "masonry")
        {
            PropStrikes.PassRecord p = First(tilt, rm * Math.Sqrt(1 - tilt * tilt) + Disc.HalfThickness * Math.Abs(tilt), rpm, edit ?? (c => { }), tip, face).Item1;
            TestContext.Out.WriteLine($"{StrikeScenarios.Line(p)}, growth {p.Growth:F1}, push {Double3.Dot(p.Impulse, p.Normal):F4} N·s, {p.SpeedAfter / p.SpeedBefore * 100:F1} % of the speed left");
            return p;
        }

        // Whether a pass slid over its face: its load is then a slap's, a quarter of the tip's flap period long at its speed, √(ω₀² + (K_s − 1)·Ω²)
        // (the flap's frequency and Southwell's factor the contacts', as the hand's FLAP_HZ and SOUTHWELL).
        internal static bool Slid(in PropStrikes.PassRecord p)
        {
            double w0 = 2 * Math.PI * Contacts.FlapFrequency;
            return Math.Abs(p.LoadTime - Math.PI / (2 * Math.Sqrt(w0 * w0 + (Contacts.FlapSouthwell - 1) * p.SpeedBefore * p.SpeedBefore))) < 1e-12;
        }

        // The first pass of fl's blades at a face (masonry unless named) tilted sin β to its disc whose plane lies off m from the hub along its
        // own normal, the blades cut to tip (r/R) first and every blade at the table's strength; and the rig.
        static (PropStrikes.PassRecord, StrikeScenarios.Rig) First(double tilt, double off, double rpm, Action<ContactSpec> edit, double tip = 1, string material = "masonry")
        {
            double speed = rpm * 2 * Math.PI / 60, set = speed;
            StrikeScenarios.Rig rig = null;
            for (int round = 0; round < 3; round++) // the step's drive turns the rotor on before the pass: set so that it meets the face at rpm
            {
                rig = Against(tilt, off, edit, material);
                for (int b = 0; b < 3; b++)
                    if (tip < 1) rig.Core.Propulsion.Rotor(fl).Blade(b).Trim(tip);
                for (int k = 0; k < 200 && !rig.Core.Strikes.Record.Exists(r => r.Corner == fl); k++)
                {
                    rig.Now.RotorSpeed[fl] = set;
                    rig.Step(StrikeScenarios.Sky, default);
                }
                set += speed - rig.Core.Strikes.Record.First(r => r.Corner == fl).SpeedBefore;
            }
            return (rig.Core.Strikes.Record.First(r => r.Corner == fl), rig);
        }

        // The rig 1 m over that face.
        static StrikeScenarios.Rig Against(double tilt, double off, Action<ContactSpec> edit, string material = "masonry")
        {
            Double3 n = Up * tilt - Out * Math.Sqrt(1 - tilt * tilt), along = Double3.Cross(n, Double3.Cross(Up, Out)), hub = StrikeScenarios.Sky + Disc.A;
            var face = new ShapeGeometry
            {
                Kind = ShapeKind.Box, Center = hub - n * (off + 0.1), AxisX = Double3.Cross(Up, Out), AxisY = along, AxisZ = n, HalfExtents = new Double3(0.128, 0.128, 0.1), // clear of the other discs
                Material = RangeScenarios.World.MaterialId(material),
            };
            FlightSetup setup = StrikeScenarios.Setup(Spec, StrikeScenarios.Sky + Up, Quat.Identity, StrikeScenarios.One(face));
            setup.Contacts.StrengthSigma = 0;
            edit(setup.Contacts);
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(Spec));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            return rig;
        }
    }
}
