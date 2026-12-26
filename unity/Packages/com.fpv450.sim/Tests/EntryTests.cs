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
            FlightSetup setup = StrikeScenarios.Setup(spec, StrikeScenarios.RimInto(spec, OnItsSide, fl, default, Up, depth, 0), OnItsSide, null, 1, true,
                SoilScenarios.Floor(surface), Stoneless());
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
            /// length's middle; the most its tip has been past the face, m.</summary>
            public double Uncut, UncutHeights, Past;

            /// <summary>The passes' soil and the grid's own, m³; the soil's law on it, what the rotor paid and what the body did, J.</summary>
            public double Volume, Reference, Law, Rotor, Body;

            /// <summary>The most a rotor paid for a step over the soil's push on its blade's own front, h·L, along the blade's way (1 on it).</summary>
            public double Front;

            /// <summary>The push on the blades in the last step the rotor turned, its speed after it, and the blades' load in the first at rest, and
            /// what of it is there with the drone still: a spring's.</summary>
            public double LastPush, LastSpeed, FirstRest = double.NaN, Stored, Turned;
            public int Wades, Passes;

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

            double Load() => Enumerable.Range(0, Blades).Sum(b => Rig.Core.Contacts.RestLoadOf(fl * Blades + b).Force.Length());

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
                    Passes++;
                    Volume += r.Volume;
                    Law += r.Work;
                    Rotor += r.Used;
                    Body -= Double3.Dot(r.Impulse, r.Body);
                    if (r.Wade)
                    {
                        Wades++;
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
                    probe = Rig.Now;
                    probe.Velocity = default;
                    Rig.Core.Contacts.Forces(ref probe, Rig.Core.Body, ref force, ref moment, ref trace, Rig.Events);
                    Stored = Load();
                    return;
                }
                LastPush = push;
                LastSpeed = Omega;
                for (int b = 0; b < Blades; b++)
                {
                    Double3 line = Line(Azimuth(b)), hub = Hub;
                    double uncut = 0, inner = _tip;
                    for (double r = _tip - Grid / 2; r > _root && (hub + line * r).Y < 0; r -= Grid)
                    {
                        Double3 p = hub + line * r;
                        inner = r;
                        int iy = (int)(-p.Y / Grid), iz = (int)Math.Floor((p.Z - _z) / Grid) + Wide / 2;
                        if (iy < Deep && iz >= 0 && iz < Wide && !(_cut[iy * Wide + iz] > 0)) uncut += Grid;
                    }
                    Uncut = Math.Max(Uncut, uncut);
                    UncutHeights = Math.Max(UncutHeights, uncut / _height[Math.Min(_height.Length - 1, (int)((0.5 * (inner + _tip) - _root) / _span))]);
                    Past = Math.Max(Past, -(hub + line * _tip).Y);
                }
            }
        }

        // The rotor at 50 rad/s as its rim meets the face at 2 m/s, braked evenly to rest in 40 ms or by what it meets first, from 16 phases of its
        // blades; each until its blades are at rest.
        static Lowered[] Braked(string surface, bool on) => Enumerable.Range(0, 16).Select(n =>
        {
            var low = new Lowered(surface, 2 * Math.PI / Blades * n / 16, 50, c => c.BladeEntry = on);
            for (int k = 1; k <= 40; k++)
            {
                low.Step(0.002 * k, 2, 50 * (1 - k / 40.0));
                if (low.Resting) break;
            }
            TestContext.Out.WriteLine($"{surface}, {(on ? "met" : "the known-wrong")}, phase {n}: {low.Uncut * 1e3:F1} mm of a blade in uncut soil ({low.UncutHeights:F2} of its height), its tip {low.Past * 1e3:F1} mm in; "
                + $"{low.Wades} of {low.Passes} passes waded, {low.Volume * 1e9:F0} mm³ (the grid's {low.Reference * 1e9:F0}), {low.Law * 1e3:F0} mJ by the law, the rotor's {low.Rotor * 1e3:F0} and the body's {low.Body * 1e3:F0}; "
                + $"at {low.LastSpeed:F1} rad/s {low.LastPush:F1} N, then at rest {low.FirstRest:F1} N, {low.Stored:F1} N of it with the drone still");
            return low;
        }).ToArray();

        // Into dry crust: at no step does a turning blade stand in soil nothing has carved further than its own frontal height, down through the
        // rest speed; what the passes cut is what the blades' outlines swept, by a grid that knows nothing of the memory; the rotor and the body
        // between them pay for it; and the blades back at rest find no force stored: with the drone still they carry nothing (what they carry
        // at 2 m/s is the soil's strength against it, 4-23 N). The known-wrong's blades stand 9-77 mm in uncut soil.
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
                c.That(wrong.Max(x => x.Uncut), Is.GreaterThan(0.070), "the known-wrong's deepest, m");
                c.That(wrong.Count(x => x.Uncut > 0.034), Is.GreaterThan(10), "and most of its phases past 34 mm");
            });
        }

        // Into asphalt: the tip is stopped before the face has come a station's span (2.86 mm) past it, and turned back to where it meets it:
        // back at rest all it carries is what the 2 mm of that step press, at most on its mount's own stiffness (the blade's is in series with it).
        // The known-wrong's blades are up to 64 mm in the asphalt, and at the rest speed that overlap was a pressed spring of up to 20 kN.
        [Test]
        public void ABrakingRotorIsStoppedByAHardFace()
        {
            double span = RepositoryDrone.Spec().Blade.Span * R;
            Lowered[] met = Braked("asphalt", true), wrong = Braked("asphalt", false);
            Clauses.All(c =>
            {
                c.That(met.Max(x => x.Past), Is.LessThan(span), "a tip past the asphalt, m, any step it turns");
                c.That(met.All(x => x.Resting), Is.True, "each comes to rest");
                double mount = Enumerable.Range(0, met[0].Rig.Core.Contacts.ShapeCount).Select(i => met[0].Rig.Core.Contacts.Shape(i)).Where(s => s.Role == ContactRole.Blade).Max(s => s.Stiffness);
                TestContext.Out.WriteLine($"stored at most {met.Max(x => x.Stored):F1} N; 2 mm on the mount's {mount / 1e3:F1} N/mm is {2e-3 * mount:F1}");
                c.That(met.Max(x => x.Stored), Is.LessThan(2e-3 * mount), "a spring they come to rest on, N: that step's 2 mm at the most");
                c.That(wrong.Max(x => x.Past), Is.GreaterThan(0.060), "the known-wrong's deepest, m");
                c.That(wrong.Max(x => x.Stored), Is.GreaterThan(10000), "the spring it then found pressed, N");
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

        // A wading blade meets the soil's stones and is worn by its sand as a pass's is. On the dirt track (3.5 % of 11 mm) over 40 seeds, 100 rad/s
        // sunk at 0.2 m/s from 10 to 30 mm: the stones met are the odds its steps give, within 4 σ, and each step's odds at least its soil's own
        // share of them. Without stones, its blades lose what Archard gives on the steps' work, once they have left the soil.
        [Test]
        public void AWadingBladeMeetsTheStonesAndTheSand()
        {
            SoilSet track = Array.Find(SoilScenarios.Table().Surfaces, x => x.Name == "dirt_track").Dry;
            double stone = Math.PI * Math.Pow(track.StoneDiameter, 3) / 6, expected = 0, variance = 0;
            int met = 0, steps = 0, short0 = 0;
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
                    if (r.Stone) met++;
                    else if (r.Stones < track.StoneFraction * r.Volume / stone) short0++;
                }
            }
            List<PropStrikes.PassRecord> dry = Moved("dry_crust", OnItsSide, 0.01, 100, Up * -0.2, 100, out StrikeScenarios.Rig rig);
            double Material() => Enumerable.Range(0, Blades).Sum(b => GrindScenarios.BladeMass(RepositoryDrone.Spec().Blade, rig.Core.Propulsion.Rotor(fl).Blade(b), R));
            for (int k = 0; k < 40; k++) rig.Step(rig.Now.Position + Up * 0.002, Up * 2); // out
            double whole = Blades * GrindScenarios.BladeMass(RepositoryDrone.Spec().Blade, new BladeState(RepositoryDrone.Spec().Blade.Stations.Length), R);
            double worn = (whole - Material()) / RepositoryDrone.Spec().Blade.Density, wear = dry.Sum(r => r.Wear), work = dry.Sum(r => r.Work);
            TestContext.Out.WriteLine($"{steps} steps, {met} stones met, {expected:F1} ± {Math.Sqrt(variance):F1} expected; {work:F2} J of crust wears {wear * 1e9:F4} mm³, {worn * 1e9:F4} off the blades");
            Clauses.All(c =>
            {
                c.That(met, Is.EqualTo(expected).Within(4 * Math.Sqrt(variance)), "stones met");
                c.That(met, Is.GreaterThan(20), "enough of them");
                c.That(short0, Is.Zero, "steps with less than their soil's share");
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
        // ∫h·r dr over the angle it turns, and not for its own dent, 2.3 cm³, let alone for a whole first pass (the known-wrong's at its next
        // crossing, 18.4 cm³).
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
            });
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
        // cell of 6 mm³ by its middle however shallow the blade, so a pass carved up to 4 mm³ over any arc: 2 kN a nanometre in, 67 kN a
        // picometre, a meganewton over a microradian. What such a pass is: its blade's own solid under the face, (2/3)·h·R²·α³ and so on up its stations (GrooveSoil.Solid),
        // whose push is under (p + ρ·u²)·h·d: millinewtons at a micrometre. No pass carves more. What it leaves it pays later: slid on, all it
        // carves is its first solid and the kerf it goes through, h·d·s, within 15 %. The hub takes a pass over its section's shear crossing at the least (1.9a, 2.6-17 µs):
        // that still stretches a touch under 0.07 µm, but no force that matters.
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

        // A carve the rotor cannot finish, on a blade it would break, stays a carve (GrooveEnds): fl 20 mm in dry crust at the hover's speed, a blade's
        // station 30 worn to a fifth of its chord. The pass asks more than the rotor holds, so by design 6 the section holds and the rotor stops
        // in the soil: the blade is held there and owes the rest of its crush, as it does on a sound blade. The known-wrong logged a crush: nothing
        // broke, nothing was owed, and the held blade was let go with the soil round it uncarved and unpaid.
        [Test]
        public void ACarveStoppedShortOfABreakStaysOwed()
        {
            (PropStrikes.PassRecord First, int Grinds, double Owed, bool Resting) Dig(bool ends, double left)
            {
                FlightSetup setup = OnTheRig("dry_crust", 0.02, c => c.GrooveEnds = ends);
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
