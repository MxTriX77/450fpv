using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The window between a rotor's last pass and a blade at rest (w27-pilot-flight 1.9d, docs/reviews/w27-strikes.md section 7). A pass was
    // counted where a blade crosses the azimuth of the face's nearest point, so a slowing rotor's blades stood in a ground nothing had
    // carved: up to 0.25 s from blade to blade at the rest speed, half a metre of fall at 2 m/s. The rig is the groove's
    // (StrikeScenarios.Rig, the drone tipped 90° onto its left side, fl's disc upright), its rotor braked by a script and by what it meets.
    // The known-wrong (ContactSpec.BladeEntry off) is model 133's; GrooveEnds' is its own tests', below.
    public sealed class EntryTests
    {
        const int fl = 3, Blades = 3;
        const double Hover = 7768 * 2 * Math.PI / 60, R = 0.127;
        static readonly Double3 Up = new Double3(0, 1, 0), AlongTheFace = new Double3(0, 0, 1);
        static readonly Quat OnItsSide = new Quat(0, 0, Math.Sqrt(0.5), Math.Sqrt(0.5)); // body up along world −x: the disc upright

        static SurfaceTable Stoneless()
        {
            SurfaceTable table = SoilScenarios.Table().Clone();
            for (int i = 0; i < table.Surfaces.Length; i++) table.Surfaces[i].Dry.StoneFraction = 0;
            return table;
        }

        static FlightSetup OnTheRig(string surface, double depth, Action<ContactSpec> edit = null)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            bool timber = surface == "timber"; // a block of it, its top at 0
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.RimInto(spec, OnItsSide, fl, default, Up, depth, 0), OnItsSide, null, 1, true,
                timber ? new FlightWorld(new FloorWorld(-1, "dry_crust", "timber")) : SoilScenarios.Floor(surface), Stoneless());
            if (timber)
                setup.RuntimeObjects = new[]
                {
                    new RuntimeObject("block", new[]
                    {
                        new ShapeGeometry
                        {
                            Kind = ShapeKind.Box, Center = new Double3(0, -0.5, 0), AxisX = new Double3(1, 0, 0), AxisY = new Double3(0, 1, 0), AxisZ = new Double3(0, 0, 1),
                            HalfExtents = new Double3(2, 0.5, 2), Material = 1,
                        },
                    }),
                };
            setup.Contacts.SoilCohesionSigma = 0; // the table's own strength
            setup.Asymmetry = null;               // the sheet's own blades
            edit?.Invoke(setup.Contacts);
            return setup;
        }

        // fl's disc let down edge-on from 1 mm over a floor, and the test's own soil beside the sim's: the disc's plane as a grid of half
        // millimetres that holds how thick the blades have cut it there, each pass' and each wading step's blade put into it by its own outline.
        sealed class Lowered
        {
            const double Grid = 5e-4;
            const int Wide = 600, Deep = 260;
            readonly DroneSpec _spec = RepositoryDrone.Spec();
            readonly double[] _cut = new double[Wide * Deep], _height, _half;
            readonly double _root, _span, _tip;
            readonly Double3 _at;
            readonly double _z;
            public readonly StrikeScenarios.Rig Rig;

            /// <summary>The most any turning blade has stood in soil no blade cut there: its length, m, and over its frontal height at that
            /// length's middle; the most its own tip, as the passes have left it, has been past the face, m.</summary>
            public double Uncut, UncutHeights, Past;

            /// <summary>The passes' soil and the grid's own, m³; the soil's law on it, what the rotor paid and what the body did, J.</summary>
            public double Volume, Reference, Law, Rotor, Body;

            /// <summary>The most a rotor paid for a step over the soil's push on its blade's own front, h·L, along the blade's way (1 on it).</summary>
            public double Front;

            /// <summary>The push on the blades in the last step the rotor turned, its speed after it, and the blades' load in the first at rest, and
            /// what of it is there with the drone still: a spring's.</summary>
            public double LastPush, LastSpeed, FirstRest = double.NaN, Stored, Turned;
            public int Wades, Passes;

            /// <summary>In the first step at rest: how deep the deepest blade's own tip lies, m, and what its blades' springs carry there by hand, N (Spring).</summary>
            public double RestTip = double.NegativeInfinity, RestHand;

            /// <summary>The most a blade's tip has been past what its passes had met it at, m: read from their records (Meet), by the deepest pass of any
            /// blade in the step that stops the rotor, which may wedge a second one as deep.</summary>
            public double Unmet;
            readonly double[] _met = new double[Blades];

            /// <summary>The deepest tip after the last step the rotor turned or was stopped in, m.</summary>
            public double LastTip = double.NegativeInfinity;

            /// <summary>After each step that stopped the rotor: the deepest tip and corner past the face, and the next deepest corner, m (In).</summary>
            public readonly List<(double Tip, double Corner, double Next)> Stops = new List<(double, double, double)>();

            /// <summary>The wading steps that stopped the rotor, and the rotor's energy before the last of them, J.</summary>
            public int SoilStops;
            public double StopEnergy;

            public Lowered(string surface, double phase, double omega, Action<ContactSpec> edit = null)
            {
                (_height, _root, _span, _tip) = GrooveSoil.Blade(_spec);
                PropBlade b = _spec.Blade;
                _half = _height.Select((h, k) => 0.5 * (b.Chord[k] * Math.Cos(b.SectionAngle[k]) + b.Thickness[k] * Math.Sin(b.SectionAngle[k]))).ToArray();
                FlightSetup setup = OnTheRig(surface, -0.001, edit);
                _at = setup.StartPosition;
                Rig = new StrikeScenarios.Rig(setup, 0);
                Rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                for (int c = 0; c < 4; c++)
                {
                    Rig.Now.RotorSpeed[c] = omega;
                    Rig.Now.RotorAngle[c] = phase;
                }
                _z = Hub.Z;
            }

            public double Omega => Rig.Now.RotorSpeed[fl];
            public bool Resting => Rig.Core.Contacts.Resting(fl);
            public double HubHeight => Hub.Y;
            Double3 Hub => Rig.Now.Position + Rig.Attitude.Rotate(_spec.Motors[fl].Position);
            Double3 Line(double azimuth) => Rig.Attitude.Rotate(new Double3(Math.Cos(azimuth), 0, (_spec.Motors[fl].Clockwise ? -1 : 1) * Math.Sin(azimuth)));
            double Azimuth(int blade) => Rig.Now.RotorAngle[fl] + 2 * Math.PI * blade / Blades;

            // A blade's outline from was to now, its stations' widths either side, into the grid; the soil it cut there first, m³.
            double Cut(Double3 was, Double3 now)
            {
                double sum = 0, sense = was.Y * now.Z - was.Z * now.Y < 0 ? -1 : 1;
                Double3 hub = Hub;
                for (int iy = 0; iy < Deep; iy++)
                    for (int iz = 0; iz < Wide; iz++)
                    {
                        double y = -(iy + 0.5) * Grid - hub.Y, z = (iz + 0.5 - Wide / 2) * Grid + _z - hub.Z, r = Math.Sqrt(y * y + z * z);
                        if (!(r < _tip) || r < _root) continue;
                        int k = Math.Min(_height.Length - 1, (int)((r - _root) / _span));
                        if (!((now.Y * z - now.Z * y) * sense < _half[k]) || !((was.Y * z - was.Z * y) * sense > -_half[k]) || !(y * (was.Y + now.Y) + z * (was.Z + now.Z) > 0)
                            || !(_height[k] > _cut[iy * Wide + iz])) continue;
                        sum += (_height[k] - _cut[iy * Wide + iz]) * Grid * Grid;
                        _cut[iy * Wide + iz] = _height[k];
                    }
                return sum;
            }

            /// <summary>Blade b's own tip and its deeper corner, half a width off its line, past the face, m, and its angle from straight down, rad.</summary>
            public (double Tip, double Corner, double Angle) In(int b, double turned = 0)
            {
                Double3 line = Line(Azimuth(b) + turned), hub = Hub;
                double own = Own(b), half = _half[Station(own)];
                return (-(hub + line * own).Y, -(hub + line * own).Y + half * Math.Abs(Line(Azimuth(b) + turned + Math.PI / 2).Y), Math.Acos(Math.Max(-1, Math.Min(1, -line.Y))));
            }

            int Station(double r) => Math.Max(0, Math.Min(_height.Length - 1, (int)((r - _root) / _span)));

            double Own(int b) => Rig.Core.Propulsion.Rotor(fl).Blade(b).TipRadius * R;

            // A blade own long (m) at rest pressed on its tip at an angle a from the face's normal, by hand: a cantilever from the hub, bent across its
            // section by sin a and pressed along its span by cos a, in series with its motor's mount, N/m.
            double Spring(double a, double own)
            {
                PropBlade b = _spec.Blade;
                ContactSpec c = OnTheRig("asphalt", 0).Contacts;
                double flat = 0, edge = 0, axial = 0, theta = b.SectionAngle[Station(own)];
                for (int k = 0; k < Station(own); k++)
                {
                    double arm = own - b.Stations[k] * R, dx = b.Span * R, ch = b.Chord[k], th = b.Thickness[k], e = b.FlexuralModulus;
                    flat += arm * arm * dx / (c.SectionForm * e * ch * th * th * th / 12);
                    edge += arm * arm * dx / (c.SectionForm * e * th * ch * ch * ch / 12);
                    axial += dx / (e * b.Fill[k] * ch * th);
                }
                double mount = Enumerable.Range(0, Rig.Core.Contacts.ShapeCount).Select(i => Rig.Core.Contacts.Shape(i)).First(s => s.Role == ContactRole.Blade).Stiffness;
                double bent = Math.Pow(Math.Sin(theta), 2) * flat + Math.Pow(Math.Cos(theta), 2) * edge;
                return 1 / (Math.Pow(Math.Sin(a), 2) * bent + Math.Pow(Math.Cos(a), 2) * axial + 1 / mount);
            }

            double Load() => Enumerable.Range(0, Blades).Sum(b => Rig.Core.Contacts.RestLoadOf(fl * Blades + b).Force.Length());

            // How deep under the face a pass left the tip of its blade, m: where it met the face, r_m out from the hub along its line, says how far that line leans.
            void Meet(in PropStrikes.PassRecord r) => _met[r.Blade] = r.TipAfter > 0 ? Math.Max(0, (r.TipAfter * R - r.Radius) * Hub.Y / r.Radius) : 0;

            /// <summary>One step: the rim down (m) past the 1 mm it began over the face, falling at speed, the rotor held to at most the speed most.</summary>
            public void Step(double down, double speed, double most)
            {
                Rig.Now.RotorSpeed[fl] = Math.Min(Rig.Now.RotorSpeed[fl], most);
                double from = Rig.Now.RotorAngle[fl], push = 0;
                Rig.Core.Strikes.Record.Clear();
                Rig.Step(_at + Up * -down, Up * -speed);
                double turned = Math.IEEERemainder(Rig.Now.RotorAngle[fl] - from, 2 * Math.PI);
                Turned += turned;
                foreach (PropStrikes.PassRecord r in Rig.Core.Strikes.Record.Where(r => r.Corner == fl))
                {
                    push = Math.Max(push, r.Impulse.Length() / FlightCore.Dt);
                    if (r.Grind) continue;
                    Meet(r);
                    Passes++;
                    Volume += r.Volume;
                    Law += r.Work;
                    Rotor += r.Used;
                    Body -= Double3.Dot(r.Impulse, r.Body);
                    if (r.Wade)
                    {
                        Wades++;
                        if (r.Jammed)
                        {
                            SoilStops++;
                            StopEnergy = 0.5 * r.Inertia * r.SpeedBefore * r.SpeedBefore;
                        }
                        double rc = (r.Point - Hub).Length(), mean = 0.5 * (r.SpeedBefore + r.SpeedAfter) * rc, u = mean + Double3.Dot(r.Body, r.Motion);
                        double own = (20000 * PropStrikes.BearingFactor + 1450 * u * u) * _height[(int)((rc - _root) / _span)] * (_tip - r.Radius);
                        if (r.Used > 0) Front = Math.Max(Front, r.Used / (own * mean * FlightCore.Dt));
                        Reference += Cut(Line(Azimuth(r.Blade) - turned), Line(Azimuth(r.Blade)));
                    }
                    else if (!r.Jammed)
                        for (int j = 0; j < 12; j++) Reference += Cut(Line(j * Math.PI / 6), Line((j + 1) * Math.PI / 6));
                }
                var probe = Rig.Now;
                Double3 force = default, moment = default;
                StepTrace trace = default;
                Rig.Core.Contacts.Forces(ref probe, Rig.Core.Body, ref force, ref moment, ref trace, Rig.Events);
                if (Resting)
                {
                    if (!double.IsNaN(FirstRest)) return;
                    FirstRest = Load();
                    for (int b = 0; b < Blades; b++)
                    {
                        (double tip, double corner, double angle) = In(b);
                        RestTip = Math.Max(RestTip, tip);
                        RestHand += (Math.Max(0, corner) + Math.Max(0, 2 * tip - corner)) * Spring(angle, Own(b)); // both edges of its square end bear
                    }
                    probe = Rig.Now;
                    probe.Velocity = default;
                    Rig.Core.Contacts.Forces(ref probe, Rig.Core.Body, ref force, ref moment, ref trace, Rig.Events);
                    Stored = Load();
                    return;
                }
                LastPush = push;
                LastSpeed = Omega;
                double deepest = _met.Max();
                LastTip = double.NegativeInfinity;
                if (!(Omega > 0))
                {
                    double[] corners = Enumerable.Range(0, Blades).Select(b => In(b).Corner).OrderByDescending(x => x).ToArray();
                    Stops.Add((Enumerable.Range(0, Blades).Max(b => In(b).Tip), corners[0], corners[1]));
                }
                for (int b = 0; b < Blades; b++)
                {
                    Double3 line = Line(Azimuth(b)), hub = Hub;
                    double own = Own(b), uncut = 0, inner = own;
                    for (double r = own - Grid / 2; r > _root && (hub + line * r).Y < 0; r -= Grid)
                    {
                        Double3 p = hub + line * r;
                        inner = r;
                        int iy = (int)(-p.Y / Grid), iz = (int)Math.Floor((p.Z - _z) / Grid) + Wide / 2;
                        if (iy < Deep && iz >= 0 && iz < Wide && !(_cut[iy * Wide + iz] > 0)) uncut += Grid;
                    }
                    Uncut = Math.Max(Uncut, uncut);
                    UncutHeights = Math.Max(UncutHeights, uncut / _height[Station(0.5 * (inner + own))]);
                    Past = Math.Max(Past, -(hub + line * own).Y);
                    double tip = -(hub + line * own).Y;
                    Unmet = Math.Max(Unmet, tip - (Omega > 0 ? _met[b] : deepest));
                    _met[b] = Math.Max(0, Math.Min(_met[b], tip)); // it falls as the tip comes out
                    LastTip = Math.Max(LastTip, tip);
                }
            }
        }

        // The rotor at a speed (rad/s) as its rim meets the face at sink (m/s), braked evenly to rest in ms or by what it meets first, from 16 phases of
        // its blades; each until its blades are at rest.
        static Lowered[] Braked(string surface, bool on, double from = 50, double sink = 2, int ms = 40) => Enumerable.Range(0, 16).Select(n =>
        {
            var low = new Lowered(surface, 2 * Math.PI / Blades * n / 16, from, c => c.BladeEntry = on);
            for (int k = 1; k <= ms; k++)
            {
                low.Step(sink * FlightCore.Dt * k, sink, from * (1 - (double)k / ms));
                if (low.Resting) break;
            }
            TestContext.Out.WriteLine($"{surface}, {(on ? "met" : "the known-wrong")}, phase {n}: {low.Uncut * 1e3:F1} mm of a blade in uncut soil ({low.UncutHeights:F2} of its height), its tip {low.Past * 1e3:F1} mm in; "
                + $"{low.Wades} of {low.Passes} passes waded, {low.Volume * 1e9:F0} mm³ (the grid's {low.Reference * 1e9:F0}), {low.Law * 1e3:F0} mJ by the law, the rotor's {low.Rotor * 1e3:F0} and the body's {low.Body * 1e3:F0}; "
                + $"at {low.LastSpeed:F1} rad/s {low.LastPush:F1} N, then at rest {low.FirstRest:F1} N, {low.Stored:F1} N of it with the drone still ({low.RestHand:F1} by hand), its tip {low.RestTip * 1e3:F2} mm in");
            return low;
        }).ToArray();

        // Into dry crust: at no step does a turning blade stand in soil nothing has carved further than its own frontal height, down through the
        // rest speed; what the passes cut is what the blades' outlines swept, by a grid that knows nothing of the memory; the rotor and the body
        // between them pay for it; and the blades back at rest find no force stored: with the drone still they carry nothing (what they carry
        // at 2 m/s is the soil's strength against it, 8-25 N). The known-wrong's blades stand 14-79 mm in uncut soil.
        [Test]
        public void ABrakingRotorCarvesWhatItsBladesStandIn()
        {
            Lowered[] met = Braked("dry_crust", true), wrong = Braked("dry_crust", false);
            Clauses.All(c =>
            {
                c.That(met.Max(x => x.UncutHeights), Is.LessThan(1), "of a blade's frontal height in uncut soil, at most, any step");
                c.That(met.All(x => x.Resting && x.LastSpeed > 0 | x.Wades > 0), Is.True, "each went through the rest speed, its blades in the soil");
                c.That(met.Sum(x => x.Volume), Is.EqualTo(met.Sum(x => x.Reference)).Within(5).Percent, "the soil they cut, m³");
                c.That(met.Sum(x => x.Rotor + x.Body), Is.InRange(0.8 * met.Sum(x => x.Law), 1.02 * met.Sum(x => x.Law)), "who pays for it, J (what is short is the last step's, cut whole as the rotor stops in it)");
                c.That(met.Min(x => x.Rotor), Is.GreaterThan(0), "the rotor pays in each");
                c.That(met.Max(x => x.Front), Is.InRange(0.9, 1.01), "and for its blade's own front at the most, not for what the fall brings in end-on");
                c.That(met.Max(x => x.Stored), Is.LessThan(0.01), "a force the blades come to rest with, N");
                c.That(met.Sum(x => x.SoilStops), Is.GreaterThan(8), "the soil stops most of them");
                foreach (Lowered x in met)
                {
                    List<FlightEvent> jams = x.Rig.Log.FindAll(e => e.Kind == EventKind.RotorJammed && e.Index == fl);
                    c.That(jams.Count, Is.EqualTo(x.SoilStops), "each logged as a jam, once");
                    if (jams.Count > 0) c.That(jams.Last().B, Is.EqualTo(x.StopEnergy).Within(1).Percent, "with the energy the rotor had, J");
                }
                c.That(wrong.Max(x => x.Uncut), Is.GreaterThan(0.070), "the known-wrong's deepest, m");
                c.That(wrong.Count(x => x.Uncut > 0.034), Is.GreaterThan(10), "and most of its phases past 34 mm");
            });
        }

        // Into asphalt: the tip is stopped before the face has come a station's span (2.86 mm) past it, and turned out of it to where it meets it: back at
        // rest all it carries is what that step's 2 mm press, the blade's own spring in series with its mount's by hand (Spring). The
        // known-wrong's blades are up to 66 mm in the asphalt, and at the rest speed that overlap was a pressed spring of up to 20 kN.
        [Test]
        public void ABrakingRotorIsStoppedByAHardFace()
        {
            double span = RepositoryDrone.Spec().Blade.Span * R;
            Lowered[] met = Braked("asphalt", true), wrong = Braked("asphalt", false);
            Clauses.All(c =>
            {
                c.That(met.Max(x => x.Past), Is.LessThan(span), "a tip past the asphalt, m, any step it turns");
                c.That(met.All(x => x.Resting), Is.True, "each comes to rest");
                foreach (Lowered x in met) c.That(x.Stored, Is.LessThan(x.RestHand + 0.01), "the spring they come to rest on, N: no more than their corners' way in on the blades' own");
                c.That(wrong.Max(x => x.Past), Is.GreaterThan(0.060), "the known-wrong's deepest, m");
                c.That(wrong.Max(x => x.Stored), Is.GreaterThan(10000), "the spring it then found pressed, N");
            });
        }

        // A rotor its ESC brakes under the rest speed with a blade already inside a face that is no soil, not yet a span past its tip, so no pass has met
        // it: the blade rests there unloaded, but for that step's own way (ContactModel.Returned). Read as pressed by the turn, as the line reads
        // it, the whole overlap was a spring: 34 kN in one step of the range's #86 Slide (SweepTests), whose rl went from 369 to 27 rpm so.
        [Test]
        public void ABladeBrakedInsideAHardFaceRestsUnloaded()
        {
            int inside = 0;
            Clauses.All(c =>
            {
                foreach (double sink in new[] { 0.3, 0.5, 0.8, 1 })
                {
                    Lowered[] met = Braked("asphalt", true, 50, sink, 10), wrong = Braked("asphalt", false, 50, sink, 10);
                    for (int n = 0; n < met.Length; n++)
                    {
                        if (met[n].Passes + wrong[n].Passes > 0 || !(met[n].Past > 0)) continue; // in it while it still turned
                        inside++;
                        c.That(met[n].Stored, Is.LessThan(0.01), $"phase {n} at {sink} m/s: its tip {met[n].RestTip * 1e3:F2} mm in, the drone still, N");
                        c.That(wrong[n].Stored, Is.GreaterThan(wrong[n].Rig.Core.Body.Mass * 9.81), $"phase {n} at {sink} m/s: the known-wrong's spring there, more than the drone weighs, N");
                    }
                }
                c.That(inside, Is.GreaterThanOrEqualTo(3), "the premise: blades that rest inside, met by no pass");
            });
        }

        // A blade broken to a stub and stopped as it stands straight down has its tip in the face and both its corners out, by the angle they stand off its
        // line: it is turned out by its line's depth. By its corners', no depth and no normal, the rotor's angle was no number. Lowered at 3 and 4 m/s
        // from 64 phases, its blades 28 and 51 mm long.
        [Test]
        public void ARotorWithAStubIsTurnedToAnAngle()
        {
            int stops = 0;
            double deepest = 0;
            var bad = new List<string>();
            foreach (double left in new[] { 0.22, 0.4 })
                foreach (double sink in new[] { 3.0, 4 })
                    for (int n = 0; n < 64; n++)
                    {
                        var low = new Lowered("asphalt", 2 * Math.PI * n / 64, 60);
                        low.Rig.Core.Propulsion.Rotor(fl).Blade(0).Trim(left);
                        low.Rig.Core.Propulsion.Rotor(fl).Blade(1).Trim(left);
                        low.Rig.Core.Propulsion.Rotor(fl).Blade(2).Trim(left);
                        double reach = R - left * R - 0.004; // from where the stubs' tips are 4 mm over the face
                        for (int k = 1; k <= 60; k++)
                        {
                            low.Step(reach + sink * FlightCore.Dt * k, sink, 60);
                            if (double.IsNaN(low.Rig.Now.RotorAngle[fl])) bad.Add($"{left} R at {sink} m/s, phase {n}, step {k}");
                            if (low.Resting || double.IsNaN(low.Rig.Now.RotorAngle[fl])) break;
                        }
                        if (low.Resting) stops++;
                        deepest = Math.Max(deepest, low.Stops.Where(x => x.Next < -0.001).Select(x => x.Corner).DefaultIfEmpty(0).Max()); // one that can turn
                    }
            TestContext.Out.WriteLine($"{stops} rotors came to rest; stopped, a stub's corner stood {deepest * 1e3:F2} mm in at the most");
            Assert.That(deepest, Is.LessThan(1e-4), "a stopped stub past the face, m");
            Assert.That(bad, Is.Empty, string.Join("\n", bad.Take(5)));
            Assert.That(stops, Is.GreaterThan(200));
        }

        // A rotor faster than the rule's 4,000 rpm that one pass stops stands on the face too, its corner at it: the pass is the line's, which sets the
        // blade back by its line and leaves that corner in. It takes blades broken short, light and stiff enough to be crushed and not to break: 35 of
        // 995 stops in 60 hard hits and 120 grazes, from 4,000 to 17,600 rpm.
        [Test]
        public void AFastRotorAHardFaceStopsStandsOnIt()
        {
            int stops = 0;
            double deepest = 0;
            foreach (double left in new[] { 0.34, 0.5, 0.65, 0.85 })
                foreach (double omega in new[] { 430.0, 500, 600 })
                    foreach (double bite in new[] { 0.002, 0.004, 0.008 })
                        for (int n = 0; n < 16; n++)
                        {
                            var low = new Lowered("asphalt", 2 * Math.PI / Blades * n / 16, omega);
                            for (int b = 0; b < Blades; b++) low.Rig.Core.Propulsion.Rotor(fl).Blade(b).Trim(left);
                            low.Rig.Core.Propulsion.Rebuild(fl);
                            low.Step(R - left * R + 0.001 + bite, 2, omega);
                            if (low.Stops.Count == 0 || low.Stops[0].Next > -0.001) continue;
                            stops++;
                            deepest = Math.Max(deepest, low.Stops[0].Corner);
                        }
            TestContext.Out.WriteLine($"{stops} stopped by one pass, the corner at most {deepest * 1e3:F2} mm in");
            Assert.That(stops, Is.GreaterThan(5), "the premise: fast rotors one pass stops");
            Assert.That(deepest, Is.LessThan(1e-4));
        }

        // What holds at every sink is what the passes have met: a turning tip is never a station's span further in than that. The tip itself may be, by the
        // bite the wall let it ride over whole (under 0.6 mm of asphalt), or by what a second blade is wedged in as the first is stopped. One flight of these 720
        // was, 3.45 mm at 2 m/s, until its blades broke on their sections' own axes (w27-pilot-flight 1.9h-2). The known-wrong's tips go in unmet.
        [Test]
        public void ATurningTipIsNeverASpanPastWhatItsPassesMet()
        {
            double span = RepositoryDrone.Spec().Blade.Span * R, tip = 0;
            Clauses.All(c =>
            {
                foreach (double sink in new[] { 0.05, 0.2, 0.5, 1, 2 })
                {
                    double most = 0, unmet = 0;
                    foreach (double from in new[] { 100.0, 200, 400 })
                        foreach (int ms in new[] { 10, 40, 60 })
                            foreach (Lowered x in Braked("asphalt", true, from, sink, ms))
                            {
                                most = Math.Max(most, x.Past);
                                unmet = Math.Max(unmet, x.Unmet);
                            }
                    TestContext.Out.WriteLine($"MET {sink} m/s: a turning tip {most * 1e3:F2} mm in at the most, {unmet * 1e3:F2} past what its passes met");
                    c.That(unmet, Is.LessThan(span), $"{sink} m/s: past what its passes met, m");
                    tip = Math.Max(tip, most);
                }
                c.That(tip, Is.GreaterThan(0.9 * span), "the premise: tips that come as deep as the rule lets them, m");
                c.That(Braked("asphalt", false, 100, 2, 40).Max(x => x.Unmet), Is.GreaterThan(10 * span), "the known-wrong's, m");
            });
        }

        // A lost blade holds nothing out of a face: with its hub 1 mm off asphalt (nothing yet holds a hub off a wall), one blade gone and another just
        // turning in, the rotor is turned out by the blade that is there. The width the lost one had at its root would be the deepest corner,
        // a quarter turn off its line, and turn it by an angle of its own.
        [Test]
        public void ALostBladeTurnsNoRotor()
        {
            int stops = 0;
            double deepest = 0;
            for (int side = -1; side <= 1; side += 2)
                for (int n = 0; n <= 40; n++)
                {
                    var low = new Lowered("asphalt", Math.PI / 3 + side * (1.50 + 0.002 * n), 15); // blade 1 from 86 to 91 degrees off straight down
                    low.Rig.Core.Propulsion.Rotor(fl).Blade(side > 0 ? 0 : 2).Trim(0); // the one that would point into the face
                    low.Rig.Core.Propulsion.Rebuild(fl);
                    low.Step(R + 0.001 - 0.001, 1, 15);
                    if (low.Stops.Count == 0) continue;
                    stops++;
                    deepest = Math.Max(deepest, Enumerable.Range(0, Blades).Where(b => b != (side > 0 ? 0 : 2)).Max(b => low.In(b).Corner));
                }
            TestContext.Out.WriteLine($"{stops} stops, a blade's corner {deepest * 1e3:F2} mm in at the most");
            Assert.That(stops, Is.GreaterThan(5), "the premise");
            Assert.That(deepest, Is.LessThan(1e-4), "m");
        }

        // Too low for one blade to come out without another going in, a stopped rotor is wedged and shares the face between two tips: three blades of
        // 51 mm with the hub h over the face stand no better than L·cos 60° − h deep, both at 60°, and so no deeper. Turned out by its
        // deepest blade alone, the other is swung in.
        [Test]
        public void AWedgedRotorSharesTheFaceBetweenTwoTips()
        {
            const double left = 0.4;
            int wedged = 0;
            Clauses.All(c =>
            {
                for (int n = 0; n < 48; n++)
                {
                    var low = new Lowered("asphalt", 2 * Math.PI / Blades * n / 48, 15);
                    for (int b = 0; b < Blades; b++) low.Rig.Core.Propulsion.Rotor(fl).Blade(b).Trim(left);
                    double lowered = R + 0.001 - left * R / 2 + 0.002; // the hub 2 mm under where two of them can stand clear
                    low.Step(lowered, 1, 15);
                    if (low.Stops.Count == 0) continue;
                    if (Enumerable.Range(0, Blades).Any(b => low.Rig.Core.Propulsion.Rotor(fl).Blade(b).TipRadius * R < left * R - 1e-4)) continue; // cut: no longer three alike
                    wedged++;
                    double best = left * R * 0.5 - low.HubHeight;
                    TestContext.Out.WriteLine($"phase {n}: the deepest tip {low.Stops[0].Tip * 1e3:F2} mm in; two at 60° {best * 1e3:F2}");
                    c.That(low.Stops[0].Tip, Is.EqualTo(best).Within(2e-4), $"phase {n}: the deepest tip, m");
                }
                c.That(wedged, Is.GreaterThan(5), "the premise: wedged rotors");
            });
        }

        // Wherever a hard face stops a rotor, whatever is left of its blades, it stands where no small turn would take its deepest tip further out: a stub,
        // broad for its length, may have the deepest corner while a whole blade beside it has the deepest tip.
        [Test]
        public void AStoppedRotorStandsWhereNoTurnWouldFreeIt()
        {
            int stops = 0, wedged = 0;
            double worst = 0;
            foreach (double[] left in new[] { new[] { 0.22, 1, 1 }, new[] { 0.22, 0.6, 1 }, new[] { 0.4, 0.8, 0.5 }, new[] { 1.0, 1, 1 } })
                foreach (double hub in new[] { 0.012, 0.018, 0.024, 0.040, 0.060 })
                    for (int n = 0; n < 20; n++)
                    {
                        var low = new Lowered("asphalt", 2 * Math.PI * n / 20, 15);
                        for (int b = 0; b < Blades; b++) low.Rig.Core.Propulsion.Rotor(fl).Blade(b).Trim(left[b]);
                        low.Rig.Core.Propulsion.Rebuild(fl);
                        low.Step(R + 0.001 - hub, 1, 15);
                        if (low.Stops.Count == 0) continue;
                        stops++;
                        double Deepest(double turned) => Enumerable.Range(0, Blades).Max(b => low.In(b, turned).Tip);
                        double tip = Deepest(0);
                        if (!(tip > 1e-5)) continue;
                        wedged++;
                        worst = Math.Max(worst, tip - Math.Min(Deepest(0.002), Deepest(-0.002)));
                    }
            TestContext.Out.WriteLine($"{stops} stops, {wedged} of them wedged with a tip in; a turn of 2 mrad would free {worst * 1e3:F3} mm more at the most");
            Assert.That(wedged, Is.GreaterThan(20), "the premise");
            Assert.That(worst, Is.LessThan(1e-5), "m");
        }

        // Over the whole slow range (400 rad/s is 3,820 rpm, under StandTime's 4,000), and at 4 m/s: the two bounds at every step, down to rest. Three faults of the first build, all on asphalt (QA's
        // review and this one): a blade a pass had broken back to 99.9 mm went on 6.8 mm in unmet, since the face was still counted from the
        // pass before the break; a blade stopped as its turn took it out stayed 3.0 mm in; and turning one blade out swung another in, 26 mm
        // beside a blade broken to a stub (from 200 rad/s at 4 m/s, the first phase).
        [TestCase("dry_crust", 400, 2, 60)]
        [TestCase("dry_crust", 200, 2, 60)]
        [TestCase("dry_crust", 100, 2, 60)]
        [TestCase("asphalt", 400, 2, 60)]
        [TestCase("asphalt", 200, 2, 60)]
        [TestCase("asphalt", 100, 2, 60)]
        [TestCase("asphalt", 50, 2, 40)]
        [TestCase("asphalt", 400, 4, 40)]
        [TestCase("asphalt", 200, 4, 40)]
        [TestCase("asphalt", 50, 4, 40)]
        public void OverTheSlowRangeNoBladeStandsUnmet(string surface, double from, double sink, int ms)
        {
            double span = RepositoryDrone.Spec().Blade.Span * R;
            Lowered[] met = Braked(surface, true, from, sink, ms);
            Clauses.All(c =>
            {
                c.That(met.All(x => x.Resting), Is.True, "each comes to rest");
                if (surface != "asphalt")
                {
                    c.That(met.Max(x => x.UncutHeights), Is.LessThan(1), "of a blade's frontal height in uncut soil, at most, any step");
                    return;
                }
                // Stopped, the rotor stands on the face, its deeper corner at it, unless another blade wedges it there.
                (double Tip, double Corner, double Next)[] stops = met.SelectMany(x => x.Stops).ToArray(), free = stops.Where(x => x.Next < -0.001).ToArray();
                TestContext.Out.WriteLine($"{stops.Length} stops, {free.Length} on one blade: the corner at most {free.Select(x => x.Corner).DefaultIfEmpty(0).Max() * 1e3:F2} mm in; the tip at most {stops.Select(x => x.Tip).DefaultIfEmpty(0).Max() * 1e3:F2}");
                c.That(free.Length, Is.GreaterThan(0), "the premise: stops on one blade");
                c.That(free.Max(x => x.Corner), Is.LessThan(1e-4), "a stopped blade's corner past the face, m");
                TestContext.Out.WriteLine($"its tip at most {met.Max(x => x.Unmet) * 1e3:F2} mm past what its passes met, {met.Max(x => x.Past) * 1e3:F2} past the face");
                c.That(met.Max(x => x.Unmet), Is.LessThan(span), "a blade's own tip past what its passes met, m, any step");
                c.That(met.Max(x => x.RestTip - x.LastTip), Is.LessThan(sink * FlightCore.Dt + 1e-4), "and in the first step at rest, that step's way further, m");
            });
        }

        // And a stopped blade stands outside the masonry it was stopped on, its leading corner too: the graze on H01_D's wall at 2 m/s, the rim 1 mm in,
        // meets the wall's next block with its leading edge. Left where it stopped, by its line a fraction of a millimetre in, that corner lay
        // 3.4 mm inside the block, half a chord ahead, and the drone dragged it 0.3 m through it: a tunnel (seed 1 of `fb --damage`).
        [Test]
        public void AStoppedBladeIsNotDraggedThroughTheWall()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            StrikeScenarios.GrazeResult r = StrikeScenarios.Graze(spec, 2, 0.001, 0.3, 1, 1, true, StrikeScenarios.Airframe(spec));
            TestContext.Out.WriteLine(r.Describe());
            Assert.That(r.Jams, Is.GreaterThan(1), "the premise: the wall stops its rotor");
            Assert.That(r.Tunnels, Is.Zero);
        }

        // A rotor at the hover's speed never meets the rule: its blades come every 2.6 steps, and a pass counted there leaves no window. Held at that
        // speed and let 40 mm into dry crust at 2 m/s, or fed at 0.1 m/s on its own motor down to 5,100 rpm, each step is the line's bit for bit;
        // so is its strike on a wall. A rotor of 3,900 rpm in the same soil is not, and one of 4,100 is.
        [Test]
        public void AFastRotorsPassesAreTheLines()
        {
            List<ulong> Sunk(double omega, bool on)
            {
                var low = new Lowered("dry_crust", 0, omega, c => c.BladeEntry = on);
                var steps = new List<ulong>();
                for (int k = 1; k <= 20; k++)
                {
                    low.Rig.Now.RotorSpeed[fl] = omega;
                    low.Step(0.002 * k, 2, omega);
                    // fl alone: rl's disc, as low beside it, brakes on its own.
                    foreach (double x in new[] { low.Rig.Now.RotorSpeed[fl], low.Rig.Now.RotorAngle[fl] }) steps.Add((ulong)BitConverter.DoubleToInt64Bits(x));
                    foreach (PropStrikes.PassRecord r in low.Rig.Core.Strikes.Record.Where(r => r.Corner == fl))
                        foreach (double x in new[] { r.Impulse.X, r.Impulse.Y, r.Work, r.Volume }) steps.Add((ulong)BitConverter.DoubleToInt64Bits(x));
                }
                return steps;
            }
            List<ulong> Fed(bool on)
            {
                var steps = new List<ulong>();
                GrindScenarios.TipIn(RepositoryDrone.Spec(), "dry_crust", GrindScenarios.HoverDuty, 0.1, 1, 0.2, edit: x => x.Contacts.BladeEntry = on,
                    stepped: (core, s, t) => steps.Add(StateDump.Hash(s, default)));
                return steps;
            }
            List<ulong> Wall(bool on)
            {
                var steps = new List<ulong>();
                StrikeScenarios.Graze(RepositoryDrone.Spec(), 2, 0.003, 0.3, 1, 0x450F, edit: x => x.Contacts.BladeEntry = on, stepped: (core, stick) => steps.Add(StateDump.Hash(core.State, stick)));
                return steps;
            }
            double rpm = Math.PI / 30;
            Clauses.All(c =>
            {
                c.That(Sunk(Hover, true), Is.EqualTo(Sunk(Hover, false)), "held at the hover's speed");
                c.That(Sunk(4100 * rpm, true), Is.EqualTo(Sunk(4100 * rpm, false)), "held at 4,100 rpm");
                c.That(Sunk(3900 * rpm, true), Is.Not.EqualTo(Sunk(3900 * rpm, false)), "held at 3,900 rpm");
                c.That(Fed(true), Is.EqualTo(Fed(false)), "fed on its own motor, the stones in");
                c.That(Wall(true), Is.EqualTo(Wall(false)), "a wall's touch");
            });
        }

        // The hand-over at 4,000 rpm (QA's). Held at 3,950 rpm over 8 phases and let 30 mm into dry crust, with the rule (its blades wade, step by step)
        // and without it (a pass a crossing, the line's): one law taken two ways, so the soil, the work and what the rotor pays agree. At 0.2 m/s the
        // hub sinks 1 mm between two blades and neither side jams: 0.7 % on the soil, 4.6 % on the work (a wading step asks its fling at the
        // mean of the speeds it enters and leaves with, a pass at the one it enters with). The drone's push along the face is each side's own
        // by hand (w27_grinding.py section 4b), for a unit of the momentum the rotor loses: a pass takes its lever at the middle of the blade in
        // the soil, a wading step at its soil's centroid, each where the blade then stands. At 1 and 2 m/s a pass's lump stops the held
        // rotor and a wading step never does.
        [TestCase(0.2)]
        [TestCase(1.0)]
        [TestCase(2.0)]
        public void TheHandOverAt4000RpmIsContinuous(double sink)
        {
            const double depth = 0.030;
            (double Volume, double Work, double Rotor, double Lost, double Along, double Axial, int Passes, int Wades, int Jams) Held(double rpm, bool entry)
            {
                (double Volume, double Work, double Rotor, double Lost, double Along, double Axial, int Passes, int Wades, int Jams) sum = default;
                Double3 axis = OnItsSide.Rotate(Up);
                for (int n = 0; n < 8; n++)
                {
                    FlightSetup setup = OnTheRig("dry_crust", -0.001, c => c.BladeEntry = entry);
                    var rig = new StrikeScenarios.Rig(setup, 0);
                    rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                    double omega = rpm * Math.PI / 30;
                    for (int c = 0; c < 4; c++) (rig.Now.RotorSpeed[c], rig.Now.RotorAngle[c]) = (omega, 2 * Math.PI / Blades * n / 8);
                    for (int k = 1, steps = (int)Math.Round((depth + 0.001) / (sink * FlightCore.Dt)); k <= steps; k++)
                    {
                        rig.Now.RotorSpeed[fl] = omega;
                        rig.Core.Strikes.Record.Clear();
                        rig.Step(setup.StartPosition + Up * -(sink * FlightCore.Dt * k), Up * -sink);
                        foreach (PropStrikes.PassRecord r in rig.Core.Strikes.Record.Where(r => r.Corner == fl))
                        {
                            if (r.Jammed) sum.Jams++;
                            if (r.Grind) continue;
                            sum.Passes++;
                            if (r.Wade) sum.Wades++;
                            sum.Volume += r.Volume / 8;
                            sum.Work += r.Work / 8;
                            sum.Rotor += r.Used / 8;
                            sum.Lost += r.Inertia * (r.SpeedBefore - r.SpeedAfter) / 8;
                            sum.Along += Double3.Dot(r.Impulse, AlongTheFace) / 8;
                            sum.Axial += Double3.Dot(r.Impulse, axis) / 8;
                        }
                    }
                }
                TestContext.Out.WriteLine($"{sink} m/s, {rpm} rpm, the rule {(entry ? "on" : "off")}: {sum.Passes} passes ({sum.Wades} waded, {sum.Jams} jams), {sum.Volume * 1e6:F3} cm³, law {sum.Work:F2} J, "
                    + $"rotor {sum.Rotor:F2} J, along the face {sum.Along * 1e3:F0} mN·s, {-sum.Along / sum.Lost:F2} a N·m·s, along the axis {sum.Axial * 1e3:F1}");
                return sum;
            }
            var under = Held(3950, true);
            var over = Held(4050, true);
            var line = Held(3950, false);
            Clauses.All(c =>
            {
                c.That(under.Wades, Is.EqualTo(under.Passes), "premise: under it every step wades");
                c.That(over.Wades + line.Wades, Is.Zero, "premise: over it, or without the rule, none does");
                c.That(under.Jams, Is.Zero, "a wading rotor held at its speed is never stopped by a step's soil");
                if (sink > 0.2) return;
                c.That(line.Jams + over.Jams, Is.Zero, "premise: no pass's lump stops it at 1 mm a blade");
                c.That(under.Volume, Is.EqualTo(line.Volume).Within(2).Percent, "the soil carved, m³");
                c.That(under.Work, Is.EqualTo(line.Work).Within(6).Percent, "the law's work, J");
                c.That(under.Rotor, Is.EqualTo(line.Rotor).Within(6).Percent, "what the rotor pays, J");
                c.That(-under.Along / under.Lost, Is.EqualTo(7.72).Within(2).Percent, "wading, the drone's push along the face for the rotor's lost momentum, N·s a N·m·s");
                c.That(-line.Along / line.Lost, Is.EqualTo(8.08).Within(2).Percent, "and by pass");
                c.That(Math.Abs(under.Axial), Is.LessThan(0.15 * Math.Abs(under.Along)), "its push along the axis, of the one along the face");
            });
        }

        // What a pass has paid for ends with what it cuts off. A blade 12 mm into asphalt is broken back by the pass that meets it there; the shorter
        // blade, its rotor held turning as the drone falls on at 3 m/s, faster than its turn takes the tip out, meets the face again within a span. Counted on from the first pass's 12 mm
        // it went 6.8 mm in unmet (QA's review, a brake from 400 rad/s on model 134's strikes).
        [Test]
        public void ABladeAPassCutBackMeetsTheFaceAnew()
        {
            double span = RepositoryDrone.Spec().Blade.Span * R;
            int cuts = 0;
            Clauses.All(c =>
            {
                foreach (double omega in new[] { 40.0, 66, 120, 250 })
                    for (int n = 0; n < 16; n++)
                    {
                        var low = new Lowered("asphalt", 2 * Math.PI / Blades * n / 16, omega);
                        low.Step(0.012, 12, omega);
                        double down = 0.012, past = 0;
                        bool cut = low.Rig.Core.Strikes.Record.Any(r => r.Corner == fl && r.TipAfter * R < r.TipBefore * R - 0.004);
                        if (!cut) continue;
                        cuts++;
                        int before = low.Passes;
                        for (int k = 0; k < 8; k++)
                        {
                            low.Rig.Now.RotorSpeed[fl] = omega;
                            low.Step(down += 0.003, 3, omega);
                            past = Math.Max(past, Enumerable.Range(0, Blades).Max(b => low.In(b).Tip));
                        }
                        TestContext.Out.WriteLine($"{omega} rad/s, phase {n}: then {low.Passes - before} passes, a tip {past * 1e3:F2} mm in at the most, {low.Unmet * 1e3:F2} past what its passes met");
                        c.That(low.Unmet, Is.LessThan(span), $"{omega} rad/s, phase {n}: a tip past what its passes met, m");
                    }
                c.That(cuts, Is.GreaterThan(3), "the premise: blades cut back");
            });
        }

        // And it falls as the tip comes out. A blade that has carved a bite of some 2 mm of timber (asphalt cuts back any it can ride by at this speed)
        // is lifted nearly clear with its drone, not quite out, and let down again 3.2 mm at 0.8 m/s: it meets the face again within a span
        // of where it had come out to, not of the bite it had paid for.
        [Test]
        public void ABladeLiftedInAFaceMeetsItAnewOnItsWayBack()
        {
            double span = RepositoryDrone.Spec().Blade.Span * R, most = 0;
            int ridden = 0, met = 0;
            for (int n = 0; n < 200; n++)
            {
                var low = new Lowered("timber", Math.PI / 3 - 0.4 + 0.002 * n, 250); // blade 1 about straight down once it has turned in
                double down = 0.0035;
                low.Step(down, 2, 250);
                (double bite, _, _) = low.In(1);
                if (low.Passes != 1 || !(low.Omega > 0) || !(low.In(1).Tip > 0.0015) || low.Rig.Core.Propulsion.Rotor(fl).Blade(1).TipRadius < 1) continue;
                void Hold()
                {
                    low.Rig.Now.RotorSpeed[fl] = 12;
                    low.Rig.Core.Propulsion.SetShaftLoad(fl, 0, 0, 0, 0);
                }
                Hold();
                low.Step(down -= bite - 0.0004, 0, 12);
                if (!(low.In(1).Tip > 0) || low.Passes != 1) continue;
                double clear = low.In(1).Tip;
                ridden++;
                for (int k = 0; k < 4 && low.Passes == 1; k++)
                {
                    Hold();
                    low.Step(down += 0.0008, 0.8, 12);
                }
                if (low.Passes > 1) met++;
                else most = Math.Max(most, low.In(1).Tip - clear);
            }
            TestContext.Out.WriteLine($"{ridden} blades carved, were lifted and let down; {met} met on the way, the others {most * 1e3:F2} mm further in at the most");
            Assert.That(met, Is.GreaterThan(50), "met on the way back");
            Assert.That(most, Is.LessThan(span), "and none a span further in unmet, m");
        }

        // A blade's passage over a face is paid once (QA's second review). fl's rotor held at its speed, its rim a fixed bite past asphalt or timber, two
        // turns from 8 phases, with the rule and without. Under a station's span of bite each passage takes the one pass the line takes, for the
        // same work. Read along a straight line the tip's way in called for a standing pass a step before the crossing, and since the wall lets a
        // small bite ride by whole both were paid: 87 passes for 48 passages at 150 rad/s and 2 mm, and 66 % more work. A deeper bite is met
        // on the way in and again at the bottom, as deep as it is there: on timber the two pay the one carve, and on asphalt the bottom's
        // depth cuts every blade back that it cuts on the line, which a pass spared would have let ride by. A bite whose pass stops the rotor is no
        // passage and is not compared: on asphalt 0.5 mm at 150 and 250 rad/s, a rub of 2.1 and 2.6 J of the rotor's 0.9 and 2.5.
        [TestCase("asphalt")]
        [TestCase("timber")]
        public void APassageOverAFaceIsPaidOnce(string surface)
        {
            (int Passes, double Work, int Cut, int Stops) Held(double omega, double bite, bool on)
            {
                (int Passes, double Work, int Cut, int Stops) sum = default;
                for (int n = 0; n < 8; n++)
                {
                    var low = new Lowered(surface, 2 * Math.PI / Blades * n / 8, omega, c => c.BladeEntry = on);
                    for (int k = 1; k <= (int)(4 * Math.PI / omega / FlightCore.Dt); k++)
                    {
                        low.Rig.Now.RotorSpeed[fl] = omega;
                        low.Step(0.001 + bite, 0, omega);
                        foreach (PropStrikes.PassRecord r in low.Rig.Core.Strikes.Record.Where(r => r.Corner == fl && !r.Grind))
                        {
                            sum.Passes++;
                            sum.Work += r.Work;
                            if (r.Jammed) sum.Stops++;
                        }
                    }
                    sum.Cut += Enumerable.Range(0, Blades).Count(b => low.Rig.Core.Propulsion.Rotor(fl).Blade(b).TipRadius < 0.98);
                }
                return sum;
            }
            Clauses.All(c =>
            {
                int compared = 0;
                foreach (double omega in new[] { 150.0, 250, 380 })
                    foreach (double bite in new[] { 0.0002, 0.0005, 0.002, 0.0025, 0.004 })
                    {
                        (int Passes, double Work, int Cut, int Stops) on = Held(omega, bite, true), line = Held(omega, bite, false);
                        string at = $"{surface}, {omega} rad/s, {bite * 1e3} mm in";
                        TestContext.Out.WriteLine($"{at}: {on.Passes} passes, {on.Work:F2} J, {on.Cut} blades cut back, {on.Stops} stops; the line {line.Passes}, {line.Work:F2} J, {line.Cut}, {line.Stops}");
                        if (line.Stops > 0) continue;
                        compared++;
                        c.That(on.Stops, Is.Zero, $"{at}: a stop");
                        c.That(on.Cut, Is.EqualTo(line.Cut), $"{at}: blades cut back");
                        if (bite < 0.0028) c.That(on.Passes, Is.EqualTo(line.Passes), $"{at}: a pass a passage");
                        if (bite < 0.0028 || surface == "timber") c.That(on.Work, Is.EqualTo(line.Work).Within(bite < 0.0028 ? 0.1 : 2).Percent, $"{at}: its work, J");
                    }
                c.That(compared, Is.GreaterThan(10), "the premise: rotors that turn on");
            });
        }

        // A blade its load has pressed 4 mm on its spring into asphalt, its rotor then turned loose at 12 rad/s, has met the face already: no pass is
        // counted for those 4 mm (PropStrikes.Stands: the rotor at rest a step ago). One the drone brings that far in while it turns has not.
        [Test]
        public void ABladeTurnedLooseFromItsLoadHasMetTheFace()
        {
            var low = new Lowered("asphalt", Math.PI / 3, 0); // blade 1 straight down, at rest
            for (int k = 1; k <= 50; k++) low.Step(0.0001 * k, 0.1, 0);
            Assert.That((low.Resting, low.In(1).Tip), Is.EqualTo((true, 0.004)).Using<(bool, double)>((a, b) => a.Item1 == b.Item1 && Math.Abs(a.Item2 - b.Item2) < 1e-4 ? 0 : 1), "the premise: 4 mm pressed in, at rest");
            int before = low.Passes;
            for (int k = 0; k < 3; k++)
            {
                low.Rig.Now.RotorSpeed[fl] = 12;
                low.Rig.Core.Propulsion.SetShaftLoad(fl, 0, 0, 0, 0);
                low.Step(0.005, 0, 12);
                TestContext.Out.WriteLine($"loose, step {k + 1}: {low.Omega:F1} rad/s, its tip {low.In(1).Tip * 1e3:F2} mm in, {low.Passes - before} passes");
            }
            Assert.That(low.Resting, Is.False, "the premise: it turns");
            Assert.That(low.Passes, Is.EqualTo(before));
        }

        // On timber, a softer face that keeps no groove, a slow blade is stopped where it stands: its carve begins there (Pending.Entry), and what the
        // rotor has paid of it takes it on from there. Owed from the arc's start instead, the rotor jumped back in the next step. (A blade
        // stopped as it crosses the bottom is set back to its arc's start, as the line's.)
        [Test]
        public void ASlowBladeStoppedInTimberGoesOnFromWhereItStands()
        {
            int stood = 0;
            Clauses.All(c =>
            {
                for (int n = 0; n < 16; n++)
                {
                    var low = new Lowered("timber", 2 * Math.PI / Blades * n / 16, 60);
                    low.Rig.Duty = StrikeScenarios.HoverDuty(RepositoryDrone.Spec());
                    double was = low.Rig.Now.RotorAngle[fl], least = double.PositiveInfinity, most = 0;
                    bool stopped = false, standing = false;
                    for (int k = 1; k <= 30; k++)
                    {
                        low.Step(Math.Min(0.008, 0.0005 * k), k <= 16 ? 0.5 : 0, 60);
                        double turned = Math.IEEERemainder(low.Rig.Now.RotorAngle[fl] - was, 2 * Math.PI);
                        was = low.Rig.Now.RotorAngle[fl];
                        if (stopped)
                        {
                            least = Math.Min(least, turned);
                            most = Math.Max(most, turned);
                        }
                        else if (low.Rig.Core.Strikes.Record.Any(r => r.Corner == fl && r.Jammed && !r.Grind)) (stopped, standing) = (true, turned > 0);
                    }
                    if (!standing) continue;
                    stood++;
                    TestContext.Out.WriteLine($"phase {n}: stopped where it stood; then a step turns it {least:F4} to {most:F4} rad");
                    c.That(least, Is.GreaterThan(-1e-9), $"phase {n}: and it never goes back, rad");
                    c.That(most, Is.GreaterThan(0.005), $"phase {n}: but on, by what it has paid, rad");
                }
                c.That(stood, Is.GreaterThan(3), "blades stopped where they stood");
            });
        }

        // fl's rotor held at omega (rad/s) and its drone moved by v (m/s) from depth past a floor, for steps: its passes, and the rig after them.
        static List<PropStrikes.PassRecord> Moved(string surface, Quat attitude, double depth, double omega, Double3 v, int steps, out StrikeScenarios.Rig rig, SurfaceTable table = null, ulong seed = 1)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.RimInto(spec, attitude, fl, default, Up, depth, 0), attitude, null, seed, true, SoilScenarios.Floor(surface),
                table ?? Stoneless());
            setup.Contacts.SoilCohesionSigma = 0;
            setup.Asymmetry = null;
            rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            for (int k = 1; k <= steps; k++)
            {
                rig.Now.RotorSpeed[fl] = omega;
                rig.Step(setup.StartPosition + v * (k * FlightCore.Dt), v);
            }
            return rig.Core.Strikes.Record.FindAll(r => r.Corner == fl);
        }

        // Flatwise a blade is its flap's spring, and soil under its face is hard to it: the upturned drone's flat disc comes down on dry crust at
        // 2 m/s, its rotor turning at 12 rad/s. The blade that touches bends by the hub's way down since, so its push on the hub grows by k·v·Dt a
        // step, k = I_b·(ω₀² + (K_s − 1)·ω²)/r_c², 9.1 N by hand, and the soil is not cut flatwise till that is p·c·L, 205 N. Taken rigid it met
        // those 205 N in the step it touched.
        [Test]
        public void ASlowBladeLaidFlatOnSoilBendsOnIt()
        {
            const double fall = 2, turn = 12;
            PropBlade b = RepositoryDrone.Spec().Blade;
            List<PropStrikes.PassRecord> passes = Moved("dry_crust", new Quat(1, 0, 0, 0), -0.008, turn, Up * -fall, 12, out _);
            double inertia = 0, face = 0;
            for (int k = 0; k < b.Stations.Length; k++)
            {
                double r = b.Stations[k] * R, dr = b.Span * R;
                inertia += b.Density * b.Fill[k] * b.Chord[k] * b.Thickness[k] * dr * r * r;
                face += b.Chord[k] * dr;
            }
            face *= 20000 * PropStrikes.BearingFactor;
            int seen = 0;
            Clauses.All(c =>
            {
                foreach (IGrouping<int, PropStrikes.PassRecord> blade in passes.Where(r => r.Wade).GroupBy(r => r.Blade))
                {
                    int n = 0;
                    foreach (PropStrikes.PassRecord r in blade)
                    {
                        double mid = 0.5 * (r.Radius + R), spring = inertia * (Math.Pow(2 * Math.PI * 150, 2) + 0.193 * r.SpeedBefore * r.SpeedBefore) / (mid * mid);
                        double hand = ++n * spring * fall * FlightCore.Dt;
                        TestContext.Out.WriteLine($"blade {r.Blade}, step {n}: {r.BendForce:F2} N flatwise, by hand {hand:F2}; its face bears {face:F0}; {r.Volume * 1e9:F0} mm³");
                        if (n > 6) continue;
                        seen++;
                        c.That(r.BendForce, Is.EqualTo(hand).Within(3).Percent, "N flatwise");
                        c.That(r.BendForce, Is.LessThan(0.3 * face), "under what its face bears");
                    }
                }
                c.That(seen, Is.GreaterThan(5), "steps read");
            });
        }

        // What bends a wading blade (w27-pilot-flight 1.9h-2): the soil's drag against its motion and the push of its own spring along its shaft, each with
        // its sign, on the sections' axes. The drone falls on dry crust at 2 m/s leaned 60 degrees and 120, so the soil pushes the blade to the thrust's
        // side and to the other: with the same drag the push adds to what the drag bends flatwise in one and takes from it in the other. The law is
        // written again here (w27-pitch 4.2): a stay at 12 rad/s loads the blade for tens of milliseconds, by the whole arm, and too long for it to ride its
        // pitch. The known-wrong is the push the other way, which a load given by its size cannot tell.
        [TestCase(60)]
        [TestCase(120)]
        public void AWadingBladesLoadKeepsItsSigns(double lean)
        {
            const double fall = 2, turn = 12;
            DroneSpec spec = RepositoryDrone.Spec();
            PropBlade b = spec.Blade;
            var attitude = new Quat(0, 0, Math.Sin(lean * Math.PI / 360), Math.Cos(lean * Math.PI / 360));
            double Share(in PropStrikes.PassRecord r, double along, double shaft, double at, double strength)
            {
                double worst = 0, rate = 1 + 0.11 * Math.Log10(b.FlexuralStrength / b.FlexuralModulus / r.LoadTime / (0.01 / 60));
                for (int k = 0; k < b.Stations.Length && b.Stations[k] * R < r.Radius; k++)
                {
                    double arm = at - b.Stations[k] * R, sin = Math.Sin(b.SectionAngle[k]), cos = Math.Cos(b.SectionAngle[k]);
                    double flat = 0.7 * b.FlexuralStrength * b.Chord[k] * b.Thickness[k] * b.Thickness[k] / 6, edge = flat * b.Chord[k] / b.Thickness[k];
                    double x = (along * cos + shaft * sin) * arm / edge, y = (shaft * cos - along * sin) * arm / flat;
                    worst = Math.Max(worst, Math.Sqrt(x * x + y * y) / rate / strength);
                }
                return worst;
            }
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.RimInto(spec, attitude, fl, default, Up, 0, 0), attitude, null, 1, true, SoilScenarios.Floor("dry_crust"), Stoneless());
            setup.Asymmetry = null;
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(spec));
            var passes = rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            rig.Now.RotorAngle[fl] = Math.PI; // blade 0 along the disc's low side, the body's left
            int seen = 0, parted = 0;
            Clauses.All(c =>
            {
                for (int k = 1; k <= 12; k++)
                {
                    passes.Clear();
                    rig.Now.RotorSpeed[fl] = turn;
                    rig.Step(setup.StartPosition - Up * (fall * k * FlightCore.Dt), Up * -fall);
                    Double3 hub = rig.Now.Position + attitude.Rotate(spec.Motors[fl].Position);
                    foreach (PropStrikes.PassRecord r in passes.Where(r => r.Wade && r.Corner == fl))
                    {
                        double at = (r.Point - hub).Length(), along = r.SpeedAfter < r.SpeedBefore ? -r.PeakForce : r.PeakForce, strength = rig.Core.Strikes.Strength(fl, r.Blade);
                        double share = Share(r, along, r.Push, at, strength), wrong = Share(r, along, -r.Push, at, strength);
                        TestContext.Out.WriteLine($"{lean} degrees, step {k}: {along:F2} N along its motion, {r.Push:F2} N along its shaft at {at * 1e3:F1} mm: {r.Margin:F4} of its strength, by hand {share:F4}; the other way {wrong:F4}");
                        seen++;
                        c.That(Math.Sign(r.Push), Is.EqualTo(lean < 90 ? 1 : -1), $"step {k}: the side the soil pushes it to");
                        c.That(r.Margin, Is.EqualTo(share).Within(1e-6).Percent, $"step {k}: its share of the strength");
                        if (Math.Abs(wrong / share - 1) > 0.05) parted++;
                    }
                }
                c.That(seen, Is.GreaterThan(5), "the premise: steps read");
                c.That(parted, Is.GreaterThan(seen / 2), "steps the known-wrong gets wrong");
            });
        }

        // One jam a stay (QA's second review). The soil stops a driven rotor's blade in it every millisecond, and its motor lifts it back over the rest speed
        // in the next: it creeps on through the soil at some 10 to 20 rad/s, stopped time and again, and it is one jam until it has run, a
        // blade's interval turned without falling under the rest speed. Sixteen grazes along the wall at 4 m/s, some of whose drones end on the
        // dry ground with the throttle on; read from each flight's own states and its log, each rotor by itself. One that has run since the soil held
        // it is free again, whatever stops it next: on Bluejay 0.19.2's start (1.10f) seed 45's rl runs, is stopped blow by blow on a hard face,
        // each blow its own jam, and then by the soil less than an interval on, which is a new stay. Its turn is read from its angle: the soil slows a wading
        // rotor inside the step, after it has turned, so the speed a step ends with counts it short.
        [Test]
        public void ADrivenRotorTheSoilHoldsIsJammedOnce()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            int stops = 0, jams = 0, early = 0, again = 0;
            for (ulong seed = 33; seed <= 48; seed++)
            {
                var passes = new List<PropStrikes.PassRecord>();
                double[] turned = new double[4], angle = new double[4];
                var held = new bool[4];
                StrikeScenarios.Graze(spec, 4, 0.003, 0.3, 6, seed, true, StrikeScenarios.Airframe(spec), (_, core) => core.Strikes.Record = passes, (core, _) =>
                {
                    for (int c = 0; c < 4; c++)
                    {
                        turned[c] += Math.IEEERemainder(core.State.RotorAngle[c] - angle[c], 2 * Math.PI);
                        angle[c] = core.State.RotorAngle[c];
                        if (turned[c] >= 2 * Math.PI / Blades * 0.98) held[c] = false;
                    }
                    var was = (bool[])held.Clone();
                    for (int i = 0; i < core.Events.Count; i++)
                    {
                        FlightEvent e = core.Events[i];
                        if (e.Kind != EventKind.RotorJammed || e.Surface == WorldIds.NoSurface) continue;
                        jams++;
                        if (held[e.Index]) early++;
                        held[e.Index] = true;
                    }
                    foreach (PropStrikes.PassRecord r in passes.Where(r => r.Wade && r.Jammed))
                    {
                        stops++;
                        if (was[r.Corner]) again++;
                        held[r.Corner] = true;
                    }
                    passes.Clear();
                    for (int c = 0; c < 4; c++)
                        if (!(core.State.RotorSpeed[c] > core.Contacts.Spec.BladeRestSpeed)) turned[c] = 0;
                });
            }
            TestContext.Out.WriteLine($"the soil stopped a wading rotor in {stops} steps, {again} of them one that had not run since it was stopped; {jams} jams logged in soil, {early} of such a rotor");
            Assert.That(again, Is.GreaterThan(10), "the premise: rotors that creep on, each step a jam to a rule that logs every stop");
            Assert.That(jams, Is.GreaterThan(0));
            Assert.That(early, Is.Zero);
        }

        // And jammed anew once it has run: fl's rotor is stopped in dry crust, lifted out, turned a third of a turn and more, and let down again: two
        // jams. Turned less than its blades' interval before it is back, it has not run, and it is the first jam still.
        [TestCase(40, 2)]
        [TestCase(15, 1)]
        public void ARotorThatHasRunIsJammedAnew(int steps, int jams)
        {
            var low = new Lowered("dry_crust", 0.4, 60);
            void Down()
            {
                for (int k = 1; k <= 60 && low.Omega > low.Rig.Core.Contacts.Spec.BladeRestSpeed; k++) low.Step(0.001 * k, 1, 60);
                Assert.That(low.Omega, Is.LessThanOrEqualTo(low.Rig.Core.Contacts.Spec.BladeRestSpeed), "the premise: the soil stops it");
            }
            Down();
            for (int k = 0; k < steps; k++)
            {
                low.Rig.Now.RotorSpeed[fl] = 60;
                low.Rig.Core.Propulsion.SetShaftLoad(fl, 0, 0, 0, 0);
                low.Step(-0.020, 0, 60);
            }
            low.Rig.Now.RotorSpeed[fl] = 60;
            Down();
            int logged = low.Rig.Log.Count(e => e.Kind == EventKind.RotorJammed && e.Index == fl);
            TestContext.Out.WriteLine($"turned {60 * steps * FlightCore.Dt:F1} rad of its blades' {2 * Math.PI / Blades:F1} between: {logged} jams");
            Assert.That(logged, Is.EqualTo(jams));
        }

        // A fast rotor a carve stopped is held by one blade while its motor pays the rest; in the step that has paid it turns on, slow, and its blades
        // wade. The blade that was held does not: the grind has just paid for what it lies in. fl's disc let into sod at 2 m/s from the hover's speed.
        [Test]
        public void ABladeLetGoByItsGrindDoesNotPayAgain()
        {
            int released = 0;
            double again = 0;
            for (int n = 0; n < 24; n++)
            {
                FlightSetup setup = OnTheRig("meadow_sod", -0.001);
                var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(RepositoryDrone.Spec()));
                rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                rig.Now.RotorSpeed[fl] = Hover;
                rig.Now.RotorAngle[fl] = 2 * Math.PI / Blades * n / 24;
                for (int k = 1; k <= 60; k++)
                {
                    rig.Core.Strikes.Record.Clear();
                    rig.Step(setup.StartPosition + Up * (-0.002 * k), Up * -2);
                    List<PropStrikes.PassRecord> now = rig.Core.Strikes.Record.FindAll(r => r.Corner == fl);
                    foreach (PropStrikes.PassRecord g in now.Where(r => r.Grind && r.SpeedAfter > 0))
                    {
                        released++;
                        again += now.Where(r => r.Wade && r.Blade == g.Blade).Sum(r => r.Volume);
                    }
                }
            }
            TestContext.Out.WriteLine($"{released} rotors let go; the soil their held blades paid for again in that step {again * 1e9:F1} mm³");
            Assert.That(released, Is.GreaterThan(3), "the premise");
            Assert.That(again, Is.Zero);
        }

        // In soil a blade's pitch winds it ahead along its axis, on its flap's spring, as it slices (PropStrikes.Wade), until its face carries what the
        // soil that met it can bear: so a wading rotor pulls its drone the way it thrusts. fl's disc held at 100 rad/s and sunk at 0.2 m/s in
        // dry crust, each blade's stay by hand: ahead by u·tan θ·Dt a step, at most p·2w·L/k of the share of its front that met soil, V/(u·Dt·h·L).
        [Test]
        public void AWadingBladeIsWoundAheadByItsPitch()
        {
            PropBlade b = RepositoryDrone.Spec().Blade;
            (double[] h, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            double inertia = Enumerable.Range(0, h.Length).Sum(k => b.Density * b.Fill[k] * b.Chord[k] * b.Thickness[k] * span * Math.Pow(b.Stations[k] * R, 2)), hand = 0, flown = 0;
            Double3 axis = OnItsSide.Rotate(Up);
            var lift = new double[Blades];
            int last = -1, steps = 0;
            foreach (PropStrikes.PassRecord r in Moved("dry_crust", OnItsSide, 0.01, 100, Up * -0.2, 100, out _).Where(r => r.Wade))
            {
                if (r.Blade != last) lift[r.Blade] = 0; // another blade's stay
                last = r.Blade;
                double rc = 0.5 * (r.Radius + tip), length = tip - r.Radius, u = 0.5 * (r.SpeedBefore + r.SpeedAfter) * rc;
                int k = Math.Min(h.Length - 1, (int)((rc - root) / span));
                double spring = inertia * (Math.Pow(2 * Math.PI * 150, 2) + 0.193 * r.SpeedBefore * r.SpeedBefore) / (rc * rc);
                double wide = b.Chord[k] * Math.Cos(b.SectionAngle[k]) + b.Thickness[k] * Math.Sin(b.SectionAngle[k]), met = Math.Min(1, r.Volume / (u * FlightCore.Dt * h[k] * length));
                double most = 20000 * PropStrikes.BearingFactor * wide * length / spring * met;
                lift[r.Blade] = Math.Min(most, lift[r.Blade] + r.SpeedAfter * rc * FlightCore.Dt * Math.Tan(b.SectionAngle[k]));
                hand += spring * lift[r.Blade];
                flown += Double3.Dot(r.Impulse, axis) / FlightCore.Dt;
                steps++;
            }
            TestContext.Out.WriteLine($"{steps} wading steps, along the axis {flown / steps:F2} N a step, by hand {hand / steps:F2}");
            Assert.That(steps, Is.GreaterThan(40));
            Assert.That(flown, Is.EqualTo(hand).Within(15).Percent, "N, summed");
        }

        // A wading blade meets the soil's stones and is worn by its sand as a pass's is. On the dirt track (3.5 % of 11 mm) over 40 seeds, 100 rad/s
        // sunk at 0.2 m/s from 10 to 30 mm: the stones met are the odds its steps give, within 4 σ, and each step's odds at least its soil's own
        // share of them. Without stones, its blades lose what Archard gives on the steps' work, once they have left the soil.
        [Test]
        public void AWadingBladeMeetsTheStonesAndTheSand()
        {
            SoilSet track = Array.Find(SoilScenarios.Table().Surfaces, x => x.Name == "dirt_track").Dry;
            double stone = Math.PI * Math.Pow(track.StoneDiameter, 3) / 6, expected = 0, variance = 0;
            int met = 0, steps = 0, short0 = 0;
            var places = new List<double>();
            for (ulong seed = 1; seed <= 40; seed++)
            {
                PropStrikes.PassRecord last = default;
                foreach (PropStrikes.PassRecord r in Moved("dirt_track", OnItsSide, 0.01, 100, Up * -0.2, 100, out _, SoilScenarios.Table(), seed))
                {
                    bool after = last.Stone && last.Blade == r.Blade && last.Stones == r.Stones; // the step that carves on after its stone
                    last = r;
                    if (!(r.Stones > 0) || after) continue;
                    double odds = 1 - Math.Exp(-r.Stones);
                    expected += odds;
                    variance += odds * (1 - odds);
                    steps++;
                    if (r.Stone)
                    {
                        met++;
                        // Where it sat along its blade, as the share of the area the blade's line sweeps in the soil inside it: from the face, the
                        // blade's slope down that of its motion along the face, to its tip.
                        double rin = r.Radius + r.Point.Y / Math.Abs(Double3.Dot(r.Motion, AlongTheFace));
                        places.Add((r.Radius * r.Radius - rin * rin) / (r.TipBefore * r.TipBefore * R * R - rin * rin));
                    }
                    else if (r.Stones < track.StoneFraction * r.Volume / stone) short0++;
                }
            }
            List<PropStrikes.PassRecord> dry = Moved("dry_crust", OnItsSide, 0.01, 100, Up * -0.2, 100, out StrikeScenarios.Rig rig);
            double Material() => Enumerable.Range(0, Blades).Sum(b => GrindScenarios.BladeMass(RepositoryDrone.Spec().Blade, rig.Core.Propulsion.Rotor(fl).Blade(b), R));
            for (int k = 0; k < 40; k++) rig.Step(rig.Now.Position + Up * 0.002, Up * 2); // out
            double whole = Blades * GrindScenarios.BladeMass(RepositoryDrone.Spec().Blade, new BladeState(RepositoryDrone.Spec().Blade.Stations.Length), R);
            double worn = (whole - Material()) / RepositoryDrone.Spec().Blade.Density, wear = dry.Sum(r => r.Wear), work = dry.Sum(r => r.Work);
            TestContext.Out.WriteLine($"{steps} steps, {met} stones met, {expected:F1} ± {Math.Sqrt(variance):F1} expected; {work:F2} J of crust wears {wear * 1e9:F4} mm³, {worn * 1e9:F4} off the blades");
            double mean = places.Average(), spread = Math.Sqrt(places.Average(x => (x - mean) * (x - mean)));
            TestContext.Out.WriteLine($"the stones sat at {mean:F2} of the area swept inside them on average, spread {spread:F2} (even: 0.50, 0.29)");
            Clauses.All(c =>
            {
                c.That(met, Is.EqualTo(expected).Within(4 * Math.Sqrt(variance)), "stones met");
                c.That(met, Is.GreaterThan(20), "enough of them");
                c.That(short0, Is.Zero, "steps with less than their soil's share");
                c.That(mean, Is.EqualTo(0.5).Within(4 * 0.2887 / Math.Sqrt(places.Count)), "where they sat: evenly over the area swept (PropStrikes.Place)");
                c.That(spread, Is.EqualTo(0.2887).Within(0.06), "and spread so, not at its middle");
                c.That(dry.All(r => r.Wade), Is.True, "the premise: it wades");
                c.That(worn, Is.EqualTo(wear).Within(1).Percent, "m³ off the blades");
                c.That(wear, Is.EqualTo(3e-3 * 0.20 / 165e6 * work).Within(3).Percent, "Archard's on the work, m³");
            });
        }

        // Soil stops a blade in it and never throws it back: fl's disc 30 mm in dry crust, slid along the face at 1.5 m/s either way, its rotor let turn
        // from 12 rad/s. However the soil's push, 18 rad/s a step on so light a rotor, comes out, a step leaves the blade going through the soil
        // the way it went, or still; and the slide that drags it back turns the rotor with it, the blade standing in the soil at ω·r_c = 1.5 m/s.
        [Test]
        public void TheSoilNeverThrowsABladeBack()
        {
            Clauses.All(c =>
            {
                foreach (double way in new[] { 1.5, -1.5 })
                {
                    FlightSetup setup = OnTheRig("dry_crust", 0.03);
                    var rig = new StrikeScenarios.Rig(setup, 0);
                    rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                    rig.Now.RotorSpeed[fl] = 12;
                    rig.Now.RotorAngle[fl] = Math.PI / 3; // blade 1 straight down
                    double through = double.NaN;
                    int steps = 0;
                    for (int k = 1; k <= 25; k++)
                    {
                        rig.Step(setup.StartPosition + AlongTheFace * (0.001 * way * k), AlongTheFace * way);
                        foreach (PropStrikes.PassRecord r in rig.Core.Strikes.Record.Where(r => r.Corner == fl && r.Wade))
                        {
                            double rc = (r.Point - rig.Now.Position - rig.Attitude.Rotate(RepositoryDrone.Spec().Motors[fl].Position)).Length();
                            double drift = Double3.Dot(r.Body, r.Motion), before = r.SpeedBefore * rc + drift;
                            through = r.SpeedAfter * rc + drift;
                            steps++;
                            c.That(through * Math.Sign(before), Is.GreaterThan(-1e-3), $"step {k} at {way} m/s: through the soil at {before:F3} m/s, then, m/s");
                        }
                        rig.Core.Strikes.Record.Clear();
                    }
                    TestContext.Out.WriteLine($"slid at {way} m/s: {steps} steps in the soil, {rig.Now.RotorSpeed[fl]:F1} rad/s, its blade at {through:F3} m/s through it");
                    c.That(steps, Is.GreaterThan(0), "it waded");
                    if (way < 0) c.That(Math.Abs(through), Is.LessThan(0.05), "dragged back, it stands in the soil, m/s");
                }
            });
        }

        // One hole: what a resting blade presses in and what the passes carve. A stopped rotor's blade is let 40 mm into dry crust, then the rotor is
        // held turning at 40 rad/s there (the review's rotor thrown loose by its load): each step pays for the soil its blade turns into, by hand
        // ∫h·r dr over the angle it turns, and not for its own dent, 3.3 cm³, let alone for a whole first pass (the known-wrong's at its next
        // crossing, 23.2 cm³).
        [Test]
        public void ADentIsPartOfTheGroove()
        {
            const double omega = 40, depth = 0.040; // so fast that a step of soil does not stop it before it is held at that again
            const int steps = 5;
            var low = new Lowered("dry_crust", Math.PI / 3, 0); // blade 1 straight down
            for (int k = 1; k <= 410; k++) low.Step(0.0001 * k, 0.1, 0);
            Assert.That(low.Resting, Is.True, "a blade at rest pressed it in");
            double before = low.Volume, from = low.Turned;
            for (int k = 0; k < steps; k++)
            {
                low.Rig.Now.RotorSpeed[fl] = omega;
                low.Rig.Core.Propulsion.SetShaftLoad(fl, 0, 0, 0, 0); // loose
                low.Step(depth + 0.001, 0, omega);
            }
            (double[] h, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            PropBlade b = RepositoryDrone.Spec().Blade;
            double turned = 0, dent = 0, whole = GrooveSoil.Solid(RepositoryDrone.Spec(), depth).Volume;
            for (int k = 0; k < h.Length; k++)
            {
                double lo = Math.Max(root + k * span, tip - depth), hi = root + (k + 1) * span;
                if (!(hi > lo)) continue;
                turned += h[k] * (hi * hi - lo * lo) / 2 * (low.Turned - from);
                dent += h[k] * (hi - lo) * (b.Chord[k] * Math.Cos(b.SectionAngle[k]) + b.Thickness[k] * Math.Sin(b.SectionAngle[k]));
            }
            double paid = low.Volume - before;
            TestContext.Out.WriteLine($"{low.Wades} steps turned into {paid * 1e6:F2} cm³; by hand {turned * 1e6:F2}, the dent {dent * 1e6:F2}, a whole first pass {whole * 1e6:F1}");
            Assert.That(paid, Is.EqualTo(turned).Within(0.1 * turned), "the soil it turns into, m³");
            Assert.That(dent, Is.GreaterThan(0.4 * turned), "the premise: its dent would show");
        }

        // The switches' order (ContactSpec.Enters, the header's contacts entry): the groove (Groove) is read first, then the blade at rest on soil
        // (BladeRestSoil), then the entry rule, which needs both, and GrooveEnds, which needs the groove. Every combination a flight can fly
        // goes through the header as it was; the rotor's way through the window differs by the entry rule only with both on, so an older
        // known-wrong flies as it did before the rule, whatever the newer switches say.
        [Test]
        public void TheSwitchesAreReadInOrder()
        {
            ulong Fly(bool groove, bool rest, bool entry, bool ends)
            {
                var low = new Lowered("dry_crust", 0.4, 50, c =>
                {
                    c.Groove = groove;
                    c.BladeRestSoil = rest;
                    c.BladeEntry = entry;
                    c.GrooveEnds = ends;
                });
                ulong all = 0;
                for (int k = 1; k <= 30; k++)
                {
                    low.Step(0.002 * k, 2, 50 * (1 - k / 25.0));
                    all = all * 1099511628211UL ^ StateDump.Hash(low.Rig.Now, default) ^ (ulong)BitConverter.DoubleToInt64Bits(low.LastPush + 3 * low.FirstRest);
                }
                return all;
            }
            FlightSetup setup = OnTheRig("dry_crust", -0.001);
            var core = new FlightCore(setup);
            Clauses.All(c =>
            {
                for (int n = 0; n < 16; n++)
                {
                    bool groove = (n & 1) != 0, rest = (n & 2) != 0, entry = (n & 4) != 0, ends = (n & 8) != 0;
                    setup.Contacts.Groove = groove;
                    setup.Contacts.BladeRestSoil = rest;
                    setup.Contacts.BladeEntry = entry;
                    setup.Contacts.GrooveEnds = ends;
                    ContactSpec read = LogHeader.Read(new MemoryStream(LogHeader.For(setup, core).Encode())).Contacts;
                    c.That((read.Groove, read.BladeRestSoil, read.BladeEntry, read.GrooveEnds), Is.EqualTo((groove, rest, entry, ends)), "the header keeps them");
                    c.That(read.Enters, Is.EqualTo(groove && rest && entry), "the rule acts with all it builds on");
                    if (entry || ends) continue;
                    ulong plain = Fly(groove, rest, false, false);
                    string with = $"groove {groove}, rest {rest}: ";
                    if (groove && rest) c.That(Fly(groove, rest, true, false), Is.Not.EqualTo(plain), with + "the entry rule acts");
                    else c.That(Fly(groove, rest, true, false), Is.EqualTo(plain), with + "without one of them the entry rule changes nothing");
                    if (!groove) c.That(Fly(groove, rest, true, true), Is.EqualTo(plain), with + "nor do both");
                }
                // GrooveEnds acts wherever there is a groove, whatever the others say, and nowhere else: a hover-speed rotor's touch, a micrometre deep.
                for (int n = 0; n < 8; n++)
                {
                    bool groove = (n & 1) != 0, rest = (n & 2) != 0, entry = (n & 4) != 0;
                    ulong off = Touch(groove, rest, entry, false), on = Touch(groove, rest, entry, true);
                    c.That(on == off, Is.EqualTo(!groove), $"groove {groove}, rest {rest}, entry {entry}: a touch, with GrooveEnds and without");
                }
            });
        }

        // The bits of a hover-speed rotor's touch of dry crust, slid 1 µm deep for 40 ms, under the switches.
        static ulong Touch(bool groove, bool rest, bool entry, bool ends)
        {
            FlightSetup setup = OnTheRig("dry_crust", 1e-6, c =>
            {
                c.Groove = groove;
                c.BladeRestSoil = rest;
                c.BladeEntry = entry;
                c.GrooveEnds = ends;
            });
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(RepositoryDrone.Spec()));
            ulong all = 0;
            for (int k = 1; k <= 40; k++)
            {
                rig.Now.RotorSpeed[fl] = Hover;
                rig.Step(setup.StartPosition + AlongTheFace * (0.0003 * k), AlongTheFace * 0.3);
                all = all * 1099511628211UL ^ StateDump.Hash(rig.Now, default) ^ (ulong)BitConverter.DoubleToInt64Bits(rig.Core.Strikes.Last.Work);
            }
            return all;
        }

        // Logs of models 138 to 135 read by this build: headers whose contacts entry ends with StoneLaw read both of this rule's switches off, 137's,
        // without the blade sheet's entry (60), its angles off, 136's, without the shaft's (59), the shaft's too, and 135's, without the wall's (53),
        // the wall's two as well. They are this build's own, the number set back and those bytes, the ESC's start entry (61, model 140's) and the
        // sections' axes' (58, 1.9h-2's) cut:
        // each has its model's own length, and 138's is that model's own to the byte but for the four entries the ESC's start rewrote since (the
        // drone's hash, the propulsion, the internals and the firmware: 4, 10, 26 and 49), by the digest model 139's build reads of the rest. The
        // older three have the measured blade's numbers where theirs had model 126's.
        [TestCase(138, 96606)]
        [TestCase(137, 96583)]
        [TestCase(136, 96575)]
        [TestCase(135, 96558)]
        public void AnOlderHeaderReadsBothOff(int model, int length)
        {
            LogHeader header = LogHeaderPinTests.Header("golden powered");
            header.ModelVersion = model;
            byte[] now = header.Encode();
            var old = new List<byte>(now.Take(LogHeader.PrologueSize));
            ulong rest = 0xCBF29CE484222325UL;
            for (int at = LogHeader.PrologueSize; at < now.Length;)
            {
                int tag = BitConverter.ToUInt16(now, at), size = (int)BitConverter.ToUInt32(now, at + 2), kept = tag == 13 ? size - 2 : size;
                if ((tag != 53 || model > 135) && (tag != 59 || model > 136) && (tag != 60 || model > 137) && tag != 61 && tag != 58)
                {
                    if (tag != 4 && tag != 10 && tag != 26 && tag != 49) rest = GoldenFlights.Fnv(rest, now, at + 6, at + 6 + kept);
                    old.AddRange(BitConverter.GetBytes((ushort)tag));
                    old.AddRange(BitConverter.GetBytes((uint)kept));
                    old.AddRange(now.Skip(at + 6).Take(kept));
                }
                at += 6 + size;
            }
            byte[] bytes = old.ToArray();
            BitConverter.GetBytes((uint)(bytes.Length - LogHeader.PrologueSize)).CopyTo(bytes, 12);
            Assert.That(bytes.Length, Is.EqualTo(length), "the model's own length");
            if (model == 138) Assert.That(rest, Is.EqualTo(0x314B304C93713F87UL), "model 138's own header, but for the ESC's four entries");
            LogHeader read = LogHeader.Read(new MemoryStream(bytes));
            Assert.That((read.ModelVersion, read.Contacts.StoneLaw, read.Contacts.BladeEntry, read.Contacts.GrooveEnds, read.Contacts.Enters), Is.EqualTo((model, true, false, false, false)));
            Assert.That((read.Contacts.StrikeLever, read.Contacts.WallFold, read.Contacts.ShaftBlow, read.Flapping.SheetAngles, read.Contacts.SectionAxes),
                Is.EqualTo((model > 135, model > 135, model > 136, model > 137, false)));
            Assert.That(read.Unknown, Is.Empty);
        }

        // fl's rim held depth (m) in dry crust at the hover's speed and slid along it at 0.3 m/s for 0.3 s: its passes; or, then set, let down to that
        // depth where it slid: the passes of that.
        static List<PropStrikes.PassRecord> Slid(double depth, bool ends, double then = double.NaN)
        {
            FlightSetup setup = OnTheRig("dry_crust", depth, c => c.GrooveEnds = ends);
            var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(RepositoryDrone.Spec()));
            rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
            for (int k = 1; k <= 300; k++)
            {
                rig.Now.RotorSpeed[fl] = Hover;
                rig.Step(setup.StartPosition + AlongTheFace * (0.0003 * k), AlongTheFace * 0.3);
            }
            if (then > 0) rig.Core.Strikes.Record.Clear();
            for (int k = 0; k < 20 && then > 0; k++)
            {
                rig.Now.RotorSpeed[fl] = Hover;
                rig.Step(setup.StartPosition + AlongTheFace * 0.05 + Up * (depth - then), default);
            }
            return rig.Core.Strikes.Record.FindAll(r => r.Corner == fl);
        }

        // The groove's sliver (1.9a's review): a tip a nanometre to a millimetre in the soil is a touch, over an arc 2·√(2d/R). The memory counts a
        // cell of 6 mm³ by its middle however shallow the blade, so a pass carved up to 10 mm³ over any arc: 5 kN a nanometre in, 160 kN a
        // picometre, a meganewton over a microradian. What such a pass is: its blade's own solid under the face, (2/3)·h·R²·α³ and so on up its stations (GrooveSoil.Solid),
        // whose push is under (p + ρ·u²)·h·d: millinewtons at a micrometre. No pass carves more. What it leaves it pays later: slid on, all it
        // carves is its first solid and the kerf it goes through, h·d·s, within 15 %. The hub takes a pass over its section's shear crossing at the least (1.9a, 5.8 µs at the tip):
        // that still stretches a touch under 0.4 µm, but no force that matters.
        [Test]
        public void ATouchCarvesNoMoreThanItsBladeHolds()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double height = GrooveSoil.Blade(spec).Height.Last(), asks = 20000 * PropStrikes.BearingFactor + 1450 * Hover * Hover * R * R;
            double crossing = spec.Blade.Chord.Last() / Math.Sqrt(spec.Blade.FlexuralModulus / 2.7 / spec.Blade.Density), under = 0, worst = 0;
            Clauses.All(c =>
            {
                foreach (double depth in new[] { 1e-12, 1e-9, 1e-7, 1e-6, 1e-5, 1e-4, 1e-3, 2e-3 })
                {
                    List<PropStrikes.PassRecord> passes = Slid(depth, true), wrong = Slid(depth, false);
                    double holds = GrooveSoil.Solid(spec, depth).Volume, push = asks * height * depth;
                    double most = passes.Count > 0 ? passes.Max(r => r.PeakForce) : 0, soil = passes.Sum(r => r.Volume), kerf = holds + height * depth * 0.09;
                    TestContext.Out.WriteLine($"{depth * 1e6:G3} µm: {passes.Count} passes, at most {(passes.Count > 0 ? passes.Max(r => r.Volume) : 0) * 1e9:G3} mm³ (its solid {holds * 1e9:G3}) and {most:G3} N ({push:G3} by hand), "
                        + $"{soil * 1e9:G3} mm³ in all (the kerf {kerf * 1e9:G3}); the known-wrong at most {wrong.Max(r => r.Volume) * 1e9:G3} mm³ and {wrong.Max(r => r.PeakForce):G3} N");
                    c.That(passes.All(r => r.Volume <= holds * 1.05), Is.True, $"{depth} m in: no more than the solid");
                    c.That(most, Is.LessThan(push), $"{depth} m in: its push, N");
                    if (depth <= 1e-9) c.That(wrong.Max(r => r.PeakForce), Is.GreaterThan(1e3), $"{depth} m in: the known-wrong's, N");
                    if (depth >= 1e-3) c.That(soil, Is.EqualTo(kerf).Within(15).Percent, $"{depth} m in: slid 90 mm it carves its kerf");
                    foreach (PropStrikes.PassRecord r in passes.Where(r => r.LoadTime < crossing))
                    {
                        under++;
                        worst = Math.Max(worst, r.PeakForce);
                    }
                }
                double after = Slid(1e-5, true, 0.002).Sum(r => r.Volume), first = GrooveSoil.Solid(spec, 0.002).Volume;
                TestContext.Out.WriteLine($"let down to 2 mm where it slid 10 µm deep it carves {after * 1e9:F1} mm³ of a first pass's {first * 1e9:F1}");
                c.That(after, Is.EqualTo(first).Within(15).Percent, "what the touches left uncut is paid by the pass that reaches it, m³");
                TestContext.Out.WriteLine($"{under} passes shorter than the section's crossing, {crossing * 1e6:F1} µs; the most of their pushes {worst:G2} N");
                c.That(under, Is.GreaterThan(0), "passes the hub's floor still stretches");
                c.That(worst, Is.LessThan(0.01), "over their own time, N: nothing there to bound");
            });
        }

        // A carve the rotor cannot finish, on a blade it would break, stays a carve (GrooveEnds): fl 15 mm in dry crust at the hover's speed, a blade's
        // station 30 worn to a fifth of its chord. (On its sections' axes a sound blade holds there at 0.83 of its strength and breaks 20 mm deep, at 1.04;
        // w27_pitch.py section 5.4, w27-pilot-flight 1.9h-2.) The pass asks more than the rotor holds, so by design 6 the section holds and the rotor stops
        // in the soil: the blade is held there and owes the rest of its crush, as it does on a sound blade. The known-wrong logged a crush: nothing
        // broke, nothing was owed, and the held blade was let go with the soil round it uncarved and unpaid.
        [Test]
        public void ACarveStoppedShortOfABreakStaysOwed()
        {
            (PropStrikes.PassRecord First, int Grinds, double Owed, bool Resting) Dig(bool ends, double left)
            {
                FlightSetup setup = OnTheRig("dry_crust", 0.015, c => c.GrooveEnds = ends);
                var rig = new StrikeScenarios.Rig(setup, StrikeScenarios.HoverDuty(RepositoryDrone.Spec()));
                rig.Core.Strikes.Record = new List<PropStrikes.PassRecord>();
                for (int b = 0; b < Blades; b++) rig.Core.Propulsion.Rotor(fl).Blade(b).ChordShare[30] = left;
                for (int c = 0; c < 4; c++) rig.Now.RotorSpeed[c] = Hover;
                for (int k = 0; k < 30; k++) rig.Step(setup.StartPosition, default);
                List<PropStrikes.PassRecord> all = rig.Core.Strikes.Record.FindAll(r => r.Corner == fl);
                List<PropStrikes.PassRecord> grinds = all.FindAll(r => r.Grind);
                PropStrikes.PassRecord first = all[0];
                TestContext.Out.WriteLine($"{(ends ? "" : "the known-wrong, ")}{left:P0} of the chord: {StrikeScenarios.Line(first)}; then {grinds.Count} steps of its grind, resting {rig.Core.Contacts.Resting(fl)}");
                return (first, grinds.Count, grinds.Count > 0 ? grinds[0].Work : 0, rig.Core.Contacts.Resting(fl));
            }
            var (thin, grinds, owed, resting) = Dig(true, 0.2);
            var (sound, _, soundOwed, _) = Dig(true, 1);
            var (wrong, wrongGrinds, _, wrongResting) = Dig(false, 0.2);
            Clauses.All(c =>
            {
                foreach (PropStrikes.PassRecord r in new[] { thin, sound, wrong })
                {
                    c.That(r.Jammed, Is.True, "the pass stops the rotor");
                    c.That(r.TipAfter, Is.EqualTo(r.TipBefore), "and breaks nothing");
                }
                c.That(thin.Margin, Is.GreaterThan(1), "the premise: past the thin station's strength");
                c.That(sound.Margin, Is.LessThan(1), "and under a sound one's");
                c.That(thin.Mode, Is.EqualTo(StrikeMode.Carve), "it stays a carve");
                c.That(grinds, Is.GreaterThan(20), "held in the soil, its grind going on");
                c.That(resting, Is.False, "so no part at rest");
                c.That(owed, Is.EqualTo(soundOwed).Within(0.1).Percent, "the crush of the whole pass, J, a sound blade's");
                c.That(wrong.Mode, Is.EqualTo(StrikeMode.Crush), "the known-wrong's crush");
                c.That(wrongGrinds, Is.Zero, "owes nothing");
                c.That(wrongResting, Is.True, "and is let go");
            });
        }

        // The pilot's drone tipped over on landing, the throttle cut at the touch (StrikeScenarios.TippedLanding on drone.json's drone): its slowed props
        // wade in the soil on the way down to rest. The flight replays headless bit for bit and its steps allocate nothing.
        [Test]
        public void AWadingFlightReplaysBitForBitAndAllocatesNothing()
        {
            DroneSpec spec = SkidsDrone.Spec();
            var passes = new List<PropStrikes.PassRecord>();
            FlightWorld world = StrikeScenarios.TrackWorld(out Double3 at);
            StrikeScenarios.TippedLanding(spec, world, at, RainLevel.Sunny, SoilScenarios.Table(), false, started: (setup, core) => core.Strikes.Record = passes);
            int waded = passes.Count(r => r.Wade), stones = passes.Count(r => r.Stone);

            var stream = new MemoryStream();
            FlightRecorder recorder = null;
            long steps = 0, bytes = 0, before = 0;
            StrikeScenarios.TippedLanding(spec, world, at, RainLevel.Sunny, SoilScenarios.Table(), false, started: (setup, core) =>
            {
                LogHeader header = LogHeader.For(setup, core);
                header.WorldId = "track";
                header.SetDrone(spec, spec.Nominal);
                recorder = new FlightRecorder(stream, header, FlightRecorder.DefaultCapacity, ownsStream: false);
            }, stepped: (core, stick) =>
            {
                if (steps > 1000) bytes += AllocProbe.After(before);
                recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                steps++;
                before = AllocProbe.Before();
            });
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult replay = FlightReplay.Run(new MemoryStream(stream.ToArray()), id => world, spec.ContentHash, null, SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"{waded} wading steps, {stones} stones met; {steps} steps, {bytes} B; replay: {replay.Outcome}, {replay.Steps} steps; {replay.Message}");
            Assert.That(waded, Is.GreaterThan(20), "the premise: it wades");
            Assert.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
            Assert.That(replay.Steps, Is.EqualTo(steps));
            Assert.That(bytes, Is.Zero, "0 B a step" + AllocProbe.Report());
        }
    }
}
