using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // What the groove remembers (w27-pilot-flight 1.6d, docs/reviews/w27-grinding.md design G2), against the voxel soil (GrooveSoil): a
    // whole blade's solid moved by a script over the ground y = 0, a pass every millisecond, each pose cut out of both.
    public sealed class GrooveMemoryTests
    {
        const double R = 0.127;
        static readonly Double3 Up = new Double3(0, 1, 0), Down = new Double3(0, -1, 0), Face = new Double3(0, 0, 1), Axis = new Double3(1, 0, 0);

        sealed class Mill
        {
            public readonly GrooveMemory Memory;
            public readonly GrooveSoil Soil;
            public readonly double[] Height;
            public readonly double Root, Span;
            public double Tip;
            public Double3 Hub, Spin;
            public double V, M, RefV, RefM; // since the last Read: the memory's soil and moment, the voxels'

            /// <summary>The disc on edge, its axis along x, its rim depth (m) under the ground; the voxels' box about it.</summary>
            public Mill(double depth, double xHalf = 0.03, double yDepth = 0.05, double zHalf = 0.2)
            {
                (Height, Root, Span, Tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
                Memory = new GrooveMemory(Height.Length, Tip);
                Hub = new Double3(0, R - depth, 0);
                Spin = Axis;
                Soil = new GrooveSoil(new Double3(-xHalf, -yDepth, -zHalf), new Double3(xHalf, 0, zHalf));
            }

            public void Cut()
            {
                Memory.Cut(GrooveSoil.Sweep(Hub, Spin, Root, Span, Tip), Height, 1, false, out double v, out double m);
                V += v;
                M += m;
                (double rv, double rm) = Soil.Cut(Hub, Spin, Height, Root, Span, Tip);
                RefV += rv;
                RefM += rm;
            }

            /// <summary>The hub moved by d (m) in steps of 0.1 mm at most.</summary>
            public Mill Move(Double3 d)
            {
                int steps = Math.Max(1, (int)Math.Ceiling(d.Length() / 1e-4));
                for (int k = 0; k < steps; k++)
                {
                    Hub = Hub + d * (1.0 / steps);
                    Cut();
                }
                return this;
            }

            /// <summary>The disc turned about a world axis through its hub by angle (rad) in steps of 1 mrad, the hub moved by slip (m) over it.</summary>
            public Mill Turn(Double3 about, double angle, Double3 slip = default)
            {
                int steps = Math.Max(1, (int)Math.Round(Math.Abs(angle) * 1000));
                double s = Math.Sin(angle / steps / 2), c = Math.Cos(angle / steps / 2);
                var q = new Quat(about.X * s, about.Y * s, about.Z * s, c);
                for (int k = 0; k < steps; k++)
                {
                    Spin = q.Rotate(Spin);
                    Spin = Spin * (1 / Spin.Length());
                    Hub = Hub + slip * (1.0 / steps);
                    Cut();
                }
                return this;
            }

            /// <summary>What was cut since the last Read, cm³ and cm⁵ (×1e6, ×1e10), the memory's then the voxels'.</summary>
            public (double V, double M, double RefV, double RefM) Read(string what)
            {
                var r = (V * 1e6, M * 1e10, RefV * 1e6, RefM * 1e10);
                TestContext.Out.WriteLine($"{what,-34} memory {r.Item1,8:F3} cm³ {r.Item2,9:F3} cm⁵ | voxels {r.Item3,8:F3} cm³ {r.Item4,9:F3} cm⁵ | "
                    + $"{(r.Item3 > 1e-3 ? r.Item1 / r.Item3 : double.NaN),6:F3} {(r.Item4 > 1e-3 ? r.Item2 / r.Item4 : double.NaN),6:F3}{(Soil.Clipped ? " CLIPPED" : "")}");
                V = M = RefV = RefM = 0;
                return r;
            }
        }

        // What a phase's soil can be off by for the cells that come in whole at the rim, cm³ (w27_grinding.py's lump, derived there): each
        // cell the rim crosses puts the cut's edge within half a cell, Δ²/√12 of area (rms); three times that for the √(arc/Δ) of them
        // along the rim's arc in the soil, 2·R·acos(1 − depth/R), times the run (m) the phase cuts there.
        public static double Lump(double depth, double run) =>
            3 * Math.Sqrt(2 * R * Math.Acos(Math.Max(-1, 1 - depth / R)) / GrooveMemory.Cell) * GrooveMemory.Cell * GrooveMemory.Cell / Math.Sqrt(12) * run * 1e6;

        // The run a phase cuts at the rim, m: a sink's or a slide's is the rim cells' own height, a turn's its arm times the angle.
        const double Rim = 0.002;
        static double Rolled(double angle) => R * Math.Tan(Math.Abs(angle));
        static double Turned(double angle, double depth) => Math.Sqrt(R * R - (R - depth) * (R - depth)) * Math.Tan(Math.Abs(angle));

        // A phase's soil and moment against the voxels': within 2 % (the lattice's quadrature of a cut 20 mm deep, the hand's table, and
        // the voxels' own half a percent) and the rim's lump over the run cut there.
        static void Held(Clauses c, (double V, double M, double RefV, double RefM) x, double depth, double run, string what, double share = 0.02)
        {
            double lump = Lump(depth, run);
            c.That(x.V, Is.EqualTo(x.RefV).Within(share * x.RefV + lump), what + ", cm³");
            c.That(x.M, Is.EqualTo(x.RefM).Within(share * x.RefM + lump * R * R * 1e4), what + ", its moment, cm⁵");
        }

        // What a roll cuts past the rim in a frame the disc leans lean from, m³ a radian (derived): the memory reads a column's run by the
        // station at its middle, so at the rim a run's end stands h/2·tan(lean) outside the disc, h the tip's height across it; over the rim's
        // arc in the soil that skin is h/2·tan(lean)·R²·(α + sin α·cos α), α = acos((R − depth)/(R·cos tilt)), tilt the disc's from upright.
        // Model 126's pointed tip was 1.1 mm tall there, the measured one is 2.5.
        static double Skin(double tall, double depth, double lean, double tilt)
        {
            double a = Math.Acos(Math.Min(1, (R - depth) / (R * Math.Cos(tilt))));
            return 0.5 * tall * Math.Tan(lean) * R * R * (a + Math.Sin(a) * Math.Cos(a));
        }

        // A phase that cuts nothing: none in the voxels (a few of them at most), none in the memory.
        static void Free(Clauses c, (double V, double M, double RefV, double RefM) x, string what)
        {
            c.That(x.RefV, Is.LessThan(0.01), what + ": the voxels, cm³");
            c.That(x.V, Is.LessThan(0.01), what + ": the memory, cm³");
        }

        static Mill Sunk(double mm, double xHalf = 0.03, double yDepth = 0.05, double zHalf = 0.2)
        {
            var m = new Mill(-0.001, xHalf, yDepth, zHalf);
            m.Move(Down * (mm / 1e3 + 0.001)).Read($"sunk to {mm} mm");
            return m;
        }

        // The lattice's own error. The hand's section 4b emulates the same rule against the solid's integrals over 200 placements: 20 mm
        // deep a first cut is off by 0.45 % rms, the cut's area by 0.69 %, its ∫y dA by 0.71 % and its ∫|x| dA by 1.23 %; 5 mm deep, two
        // rows of cells, by 3.54, 3.38, 3.38 and 5.73 %. Here a disc is set into the ground at 60 placements on the lattice, the frame
        // opened by a graze 0.15 m off, then moved a little along its axis, rolled over the face and turned about the meeting direction,
        // each from the same cut: each rms within the hand's and half as much again (60 placements against 200). Cells in plain rows
        // and not laid like bricks read a 5 mm cut's area 10 % off, a row at a time.
        [Test]
        public void TheLatticeReadsTheSolidWithinItsQuadrature()
        {
            (double[] height, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            double Past(double r, double x) => r <= x ? 0 : r * r * Math.Acos(x / r) - x * Math.Sqrt(r * r - x * x);
            string[] names = { "a first cut", "the cut's area (a move along the axis)", "its ∫y dA (a roll over the face)", "its ∫|x| dA (a turn about the meeting direction)" };
            Clauses.All(c =>
            {
                foreach ((double depth, double[] hand) in new[] { (0.02, new[] { 0.45, 0.69, 0.71, 1.23 }), (0.005, new[] { 3.54, 3.38, 3.38, 5.73 }) })
                {
                    var rng = new Random(7);
                    double[] rms = new double[4];
                    const int n = 60;
                    for (int k = 0; k < n; k++)
                    {
                        double z = depth + (rng.NextDouble() - 0.5) * 0.005, rm = R - z, graze = rng.NextDouble() * 0.0025, off = rng.NextDouble() * 0.02;
                        double[] got = new double[4];
                        for (int j = 1; j < 4; j++)
                        {
                            var memory = new GrooveMemory(height.Length, tip);
                            double Cut(Double3 hub, Double3 axis)
                            {
                                memory.Cut(GrooveSoil.Sweep(hub, axis, root, span, tip), height, 1, false, out double v, out _);
                                return v;
                            }
                            Cut(new Double3(0, R - 0.0003 - graze, -0.15 - off), Axis);
                            var at = new Double3(0, R - z, 0);
                            got[0] = Cut(at, Axis) / GrooveSoil.Solid(RepositoryDrone.Spec(), z).Volume;
                            if (j == 1) got[1] = Cut(at + Axis * 0.0005, Axis) / (0.0005 * Past(R, rm));
                            if (j == 2) got[2] = Cut(at, new Double3(Math.Cos(0.002), -Math.Sin(0.002), 0)) / (Math.Tan(0.002) * 2 / 3 * Math.Pow(R * R - rm * rm, 1.5));
                            if (j == 3) got[3] = Cut(at, new Double3(Math.Cos(0.002), 0, Math.Sin(0.002))) / (Math.Tan(0.002) * (R * R * z - (R * R * R - rm * rm * rm) / 3));
                        }
                        for (int j = 0; j < 4; j++) rms[j] += (got[j] - 1) * (got[j] - 1) / n;
                    }
                    for (int j = 0; j < 4; j++)
                    {
                        TestContext.Out.WriteLine($"{depth * 1e3} mm deep, {names[j]}: rms {Math.Sqrt(rms[j]) * 100:F2} % (the hand {hand[j]:F2} %)");
                        c.That(Math.Sqrt(rms[j]) * 100, Is.LessThan(1.5 * hand[j]), $"{depth * 1e3} mm deep, {names[j]}: rms, %");
                    }
                }
            });
        }

        // In the disc's own plane: a sink and a slide pay the solid's soil, the way back none, past the start again; and a slot cut
        // shallow along a slide, then deepened, pays its deeper part along the same slide (the floor is the depth cut at each place).
        [Test]
        public void ASinkAndASlideCutWhatTheSolidDoes()
        {
            Clauses.All(c =>
            {
                Mill m = Sunk(20, 0.02, 0.03);
                Held(c, m.Move(Down * 0.005).Read("sink 5 mm"), 0.025, Rim, "a sink of 5 mm");
                Held(c, m.Move(Face * 0.05).Read("slide 50 mm"), 0.025, Rim, "a slide of 50 mm");
                Free(c, m.Move(Face * -0.05).Read("back"), "the way back");
                Held(c, m.Move(Face * -0.03).Read("30 mm past the start"), 0.025, Rim, "past the start");
                m.Hub = m.Hub + Up * 0.03;
                m.Cut();
                m.Hub = m.Hub + Down * 0.03;
                m.Cut();
                Free(c, m.Read("out of the soil and back"), "out and back in its slot");
                m = Sunk(10, 0.02, 0.03);
                Held(c, m.Move(Face * 0.05).Read("slide 50 mm at 10 mm"), 0.01, Rim, "a slide at 10 mm");
                Free(c, m.Move(Face * -0.05).Read("back"), "the way back");
                Held(c, m.Move(Down * 0.01).Read("sink to 20 mm"), 0.02, Rim, "the sink to 20 mm");
                Held(c, m.Move(Face * 0.05).Read("slide 50 mm at 20 mm"), 0.02, Rim, "the slide again, 10 mm deeper");
                Free(c, m.Move(Face * -0.05).Read("back"), "the way back");
            });
        }

        // Rocked in its slot (±0.05 rad about its hub, rolled over the face or turned about the meeting direction) it cuts its two wedges
        // and then nothing; sunk 10 mm more it pays the sink (the wedges have cut its flanks already, so less than a plain sink's
        // 5.5 cm³), and rocked again the deeper part of the wedges alone.
        [Test]
        public void ARockedDiscPaysItsWedgesOnceAndTheDeeperPartWhenItSinks()
        {
            Clauses.All(c =>
            {
                foreach ((string name, Double3 about) in new[] { ("rolled", Face), ("turned", Up) })
                {
                    Func<double, double, double> run = (angle, depth) => about.Z != 0 ? Rolled(angle) : Turned(angle, depth);
                    Mill m = Sunk(20);
                    Held(c, m.Turn(about, 0.05).Read(name + " +0.05"), 0.02, run(0.05, 0.02), name + ": the first wedge");
                    Held(c, m.Turn(about, -0.1).Read(name + " -0.10"), 0.02, run(0.05, 0.02), name + ": the second wedge");
                    Free(c, m.Turn(about, 0.1).Turn(about, -0.1).Turn(about, 0.05).Read(name + " again, to 0"), name + ": rocked again");
                    Held(c, m.Move(Down * 0.01).Read("sink 10 mm"), 0.03, Rim, name + ": the sink after the rock");
                    Held(c, m.Turn(about, 0.05).Read(name + " +0.05"), 0.03, run(0.05, 0.03), name + ": the first wedge's deeper part");
                    Held(c, m.Turn(about, -0.1).Read(name + " -0.10"), 0.03, run(0.05, 0.03), name + ": the second wedge's deeper part");
                    Free(c, m.Turn(about, 0.1).Read(name + " +0.10"), name + ": rocked again, deeper");
                }
            });
        }

        // Rocking ±0.05 rad while it sinks from 5 to 25 mm at 2 mm a swing (a rotor milling under a shaking drone): every swing pays the
        // soil the sink brought into the wedge, and the whole is the voxels' within 2 %.
        [Test]
        public void RockingWhileItSinksItPaysEverySwing()
        {
            Clauses.All(c =>
            {
                foreach ((string name, Double3 about) in new[] { ("rolled", Face), ("turned", Up) })
                {
                    Mill m = Sunk(5);
                    m.Turn(about, 0.05, Down * 0.001).Read(name + " 0 to +0.05");
                    double sum = 0, reference = 0;
                    for (int k = 1; k <= 10; k++)
                    {
                        double depth = 0.006 + 0.002 * k;
                        var x = m.Turn(about, k % 2 == 1 ? -0.1 : 0.1, Down * 0.002).Read($"{name} swing {k}");
                        Held(c, x, depth, about.Z != 0 ? Rolled(0.1) : Turned(0.1, depth), $"{name}: swing {k}");
                        sum += x.V;
                        reference += x.RefV;
                    }
                    c.That(sum, Is.EqualTo(reference).Within(2).Percent, name + ": the ten swings' soil, cm³");
                    Held(c, m.Turn(about, -0.1).Read(name + " then in place"), 0.026, about.Z != 0 ? Rolled(0.1) : Turned(0.1, 0.026), name + ": then rocked in place");
                    Free(c, m.Turn(about, 0.1).Read(name + " and back"), name + ": and back");
                }
            });
        }

        // Slid 50 mm, stepped along its axis and slid back beside its slot: it pays the soil between, a part of its kerf for a step under
        // the blade's height there, the whole kerf beyond; and the step itself, its flat's area times it.
        [Test]
        public void BackBesideItsSlotItPaysTheSoilBetween()
        {
            Clauses.All(c =>
            {
                foreach (double side in new[] { 0.001, 0.004, 0.02 })
                {
                    Mill m = Sunk(20, 0.03, 0.03);
                    Held(c, m.Move(Face * 0.05).Read("out 50 mm"), 0.02, Rim, "the slide out");
                    Held(c, m.Move(Axis * side).Read($"{side * 1e3} mm along the axis"), 0.02, side, $"the step of {side * 1e3} mm");
                    Held(c, m.Move(Face * -0.05).Read("back 50 mm"), 0.02, DetMath.Min(side, 0.004), $"back beside the slot, {side * 1e3} mm off");
                    Held(c, m.Move(Face * -0.03).Read("30 mm past the start"), 0.02, Rim, "past the start");
                    Held(c, m.Move(Axis * -side).Read("the step back"), 0.02, side, $"the step back of {side * 1e3} mm");
                }
            });
        }

        // Rolled about its hub until its rim leaves the soil (at 0.28 rad from 5 mm deep, 0.57 from 20 mm) and back the same way: the way
        // out pays the wedge (and the skin a leaned frame reads past the rim, 0.3 and 2.4 cm³), the way back and every later cycle nothing.
        [Test]
        public void RolledOutOfTheSoilAndBackItPaysOnce()
        {
            Clauses.All(c =>
            {
                foreach ((double mm, double angle) in new[] { (5.0, 0.35), (20.0, 0.65) })
                {
                    Mill m = Sunk(mm, 0.11, 0.04);
                    var rolled = m.Turn(Face, angle).Read($"{mm} mm deep, rolled {angle} rad");
                    double skin = 0;
                    for (double lean = 0.0005; lean < angle; lean += 0.001) skin += Skin(m.Height[m.Height.Length - 1], mm / 1e3, lean, lean) * 0.001 * 1e6;
                    TestContext.Out.WriteLine($"  the skin past the rim, by hand {skin:F2} cm³");
                    rolled.RefV += skin;
                    rolled.RefM += skin * R * R * 1e4;
                    Held(c, rolled, mm / 1e3, Rolled(0.1), $"{mm} mm deep: the way out");
                    Free(c, m.Turn(Face, -angle).Read("back"), $"{mm} mm deep: the way back");
                    Free(c, m.Turn(Face, angle).Turn(Face, -angle).Read("out and back again"), $"{mm} mm deep: the second cycle");
                }
            });
        }

        // A roll over the face and a turn about the meeting direction, in place to half a radian in tenths: each tenth the voxels' (the
        // rim rises out of the soil as the disc rolls, so a roll's tenths fall from 21 to 5.5 cm³; a turn's stay 4.8), and back for nothing.
        [Test]
        public void ARollAndATurnInPlaceToHalfARadian()
        {
            Clauses.All(c =>
            {
                foreach ((string name, Double3 about) in new[] { ("rolled", Face), ("turned", Up) })
                {
                    Mill m = Sunk(20, 0.11, 0.05);
                    for (int k = 0; k < 5; k++)
                        Held(c, m.Turn(about, 0.1).Read($"{name} {k * 0.1:F1} to {(k + 1) * 0.1:F1} rad"), 0.02, about.Z != 0 ? Rolled(0.1) : Turned(0.1, 0.02), $"{name}: tenth {k + 1}");
                    Free(c, m.Turn(about, -0.5).Read("back to 0"), name + ": the way back");
                }
            });
        }

        // Circles of the hub, 5 mm in radius, in the plane of its axis and the face's direction, in the disc's own plane and in the
        // plane of its axis and the way down: the first lap pays the voxels' soil, the second and third nothing.
        [Test]
        public void CirclesOfTheHubAreCutOnce()
        {
            Clauses.All(c =>
            {
                foreach ((string name, Double3 u, Double3 w, double run) in new[] { ("axis and face", Axis, Face, 0.01), ("the disc's plane", Down, Face, Rim), ("axis and down", Axis, Down, 0.01) })
                {
                    Mill m = Sunk(20);
                    const double r = 0.005;
                    const int n = 400;
                    for (int lap = 0; lap < 3; lap++)
                    {
                        for (int k = 0; k < n; k++)
                        {
                            double a0 = 2 * Math.PI * k / n, a1 = 2 * Math.PI * (k + 1) / n;
                            m.Hub = m.Hub + u * (r * (Math.Cos(a1) - Math.Cos(a0))) + w * (r * (Math.Sin(a1) - Math.Sin(a0)));
                            m.Cut();
                        }
                        var x = m.Read($"{name}: lap {lap + 1}");
                        if (lap == 0) Held(c, x, 0.025, run, name + ": the first lap");
                        else Free(c, x, $"{name}: lap {lap + 1}");
                    }
                }
            });
        }

        // A creep adds up: the same 2 mm of sink, 5 mm of slide, 1 mm along the axis and 0.02 rad of roll in steps of 1 µm and 10 µrad
        // cut the soil the 0.1 mm and 1 mrad steps do (a move below the numerical touch, 1e-12 m, is left for the next pass, never dropped).
        [Test]
        public void ACreepAddsUp()
        {
            double[] Run(int fine)
            {
                (double[] height, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
                var memory = new GrooveMemory(height.Length, tip);
                var hub = new Double3(0, R - 0.02, 0);
                Double3 axis = Axis;
                var got = new double[4];
                double Cut()
                {
                    memory.Cut(GrooveSoil.Sweep(hub, axis, root, span, tip), height, 1, false, out double v, out _);
                    return v * 1e6;
                }
                Cut();
                for (int k = 0; k < 20 * fine; k++) { hub = hub + Down * (1e-4 / fine); got[0] += Cut(); }
                for (int k = 0; k < 50 * fine; k++) { hub = hub + Face * (1e-4 / fine); got[1] += Cut(); }
                for (int k = 0; k < 10 * fine; k++) { hub = hub + Axis * (1e-4 / fine); got[2] += Cut(); }
                for (int k = 1; k <= 20 * fine; k++) { double a = 1e-3 * k / fine; axis = new Double3(Math.Cos(a), -Math.Sin(a), 0); got[3] += Cut(); }
                return got;
            }
            double[] coarse = Run(1), creep = Run(100);
            string[] names = { "2 mm of sink", "5 mm of slide", "1 mm along the axis", "0.02 rad of roll" };
            Clauses.All(c =>
            {
                for (int j = 0; j < 4; j++)
                {
                    TestContext.Out.WriteLine($"{names[j]}: {coarse[j]:F4} cm³ in steps of 0.1 mm or 1 mrad, {creep[j]:F4} a hundredth of that a step");
                    c.That(creep[j], Is.EqualTo(coarse[j]).Within(0.5).Percent, names[j] + " at a creep, cm³");
                }
            });
        }

        // Seeded sequences of mixed motions from 10 mm deep: twelve moves each, drawn among a sink or a rise, a slide, a move along the
        // axis, a roll and a turn (kept within 2 to 30 mm of depth, ±60 mm of slide, ±8 mm along the axis and ±0.15 rad), one of them a
        // lift out of the soil and back. The running sums stay with the voxels' within 2 % and the widest move's lump.
        [Test]
        public void SeededMixedMotionsCutTheVoxelsSoil([Values(1, 2, 3, 4)] int seed)
        {
            var rng = new Random(seed);
            var m = new Mill(-0.001, 0.035, 0.045, 0.22);
            double depth = 0.01, slide = 0, side = 0, roll = 0, turn = 0, sum, reference, sumM, referenceM;
            (sum, sumM, reference, referenceM) = m.Move(Down * 0.011).Read("sink to 10 mm");
            int lift = rng.Next(3, 12);
            Clauses.All(c =>
            {
                for (int k = 0; k < 12; k++)
                {
                    double x = rng.NextDouble() * 2 - 1, to;
                    string what;
                    if (k == lift)
                    {
                        m.Move(Up * (depth + 0.002)).Move(Down * (depth + 0.002));
                        what = "out of the soil and back";
                    }
                    else switch (rng.Next(5))
                    {
                        case 0:
                            to = Math.Min(0.03, Math.Max(0.002, depth + x * 0.006));
                            m.Move(Down * (to - depth));
                            what = $"sink {(to - depth) * 1e3:F1} mm";
                            depth = to;
                            break;
                        case 1:
                            to = Math.Min(0.06, Math.Max(-0.06, slide + x * 0.03));
                            m.Move(Face * (to - slide));
                            what = $"slide {(to - slide) * 1e3:F1} mm";
                            slide = to;
                            break;
                        case 2:
                            to = Math.Min(0.008, Math.Max(-0.008, side + x * 0.004));
                            m.Move(Axis * (to - side));
                            what = $"{(to - side) * 1e3:F1} mm along the axis";
                            side = to;
                            break;
                        case 3:
                            to = Math.Min(0.15, Math.Max(-0.15, roll + x * 0.08));
                            m.Turn(Face, to - roll);
                            what = $"roll {to - roll:F3} rad";
                            roll = to;
                            break;
                        default:
                            to = Math.Min(0.15, Math.Max(-0.15, turn + x * 0.08));
                            m.Turn(Up, to - turn);
                            what = $"turn {to - turn:F3} rad";
                            turn = to;
                            break;
                    }
                    var got = m.Read(what);
                    sum += got.V;
                    sumM += got.M;
                    reference += got.RefV;
                    referenceM += got.RefM;
                    c.That(sum, Is.EqualTo(reference).Within(0.02 * reference + Lump(0.03, Rolled(0.08))), $"move {k + 1}, {what}: the soil so far, cm³");
                    c.That(sumM, Is.EqualTo(referenceM).Within(0.02 * referenceM + Lump(0.03, Rolled(0.08)) * R * R * 1e4), $"move {k + 1}, {what}: its moment so far, cm⁵");
                }
                c.That(m.Soil.Clipped, Is.False, "the voxels' box held every pose");
                TestContext.Out.WriteLine($"seed {seed}: {sum:F2} cm³ against the voxels' {reference:F2}; moment {sumM:F1} against {referenceM:F1} cm⁵");
            });
        }

        // A disc lying flat, its plane 2 mm under the ground: sunk there, slid 10 mm and tilted 0.03 rad about the slide, it cuts the
        // voxels' soil (the frame's columns then stand upright, and the face clips every run). Its frame's cells are twice the pitch
        // (GrooveMemory.Flat), so the rim's lump is 2·√2 times a fine cell's over its whole rim.
        [Test]
        public void ADiscLyingFlatCutsWhatTheSolidDoes()
        {
            var m = new Mill(0, 0.14, 0.02, 0.16) { Hub = new Double3(0, 0.012, 0), Spin = Up };
            Clauses.All(c =>
            {
                Held(c, m.Move(Down * 0.014).Read("sunk flat, its plane 2 mm under"), 2 * R, 2 * Math.Sqrt(2) * 0.002, "sunk flat");
                Held(c, m.Move(Face * 0.01).Read("slid 10 mm"), 2 * R, 2 * Math.Sqrt(2) * 0.004, "slid flat");
                Free(c, m.Move(Face * -0.01).Read("back"), "the way back");
                Held(c, m.Turn(Face, 0.03).Read("tilted 0.03 rad"), 2 * R, 2 * Math.Sqrt(2) * 0.004, "tilted");
                c.That(m.Soil.Clipped, Is.False, "the voxels' box held every pose");
            });
        }

        // Rolled 0.8 rad over the face from 60 mm deep (its rim then 21 mm under the ground), the disc moves 3 mm along the frame's
        // axis into uncut soil, back through its own cut and the roll's wedge for nothing, and slides 20 mm and back. In a frame the
        // disc leans φ from, a column crosses the blade's slab askew, over h·tan φ of radius, and its run is read by the station at its
        // middle: each end is off by the stations' change over half of that, up to 0.33 mm a millimetre of taper × 1 mm × tan 0.8 /
        // (2·cos 0.8) = 0.24 mm at the tip, 8 % of a 3 mm move (derived). So these phases are held to 10 % and the lump.
        [Test]
        public void RolledOverItCutsWhatTheSolidDoes()
        {
            Clauses.All(c =>
            {
                Mill m = Sunk(60, 0.13, 0.07);
                Held(c, m.Turn(Face, 0.8).Read("rolled 0.8 rad"), 0.06, Rolled(0.1), "rolled 0.8 rad");
                var along = m.Move(Axis * 0.003).Read("3 mm along the frame's axis");
                c.That(along.RefV, Is.GreaterThan(5), "3 mm along the frame's axis: the voxels cut, cm³");
                Held(c, along, 0.031, 0.003, "3 mm along the frame's axis, rolled", 0.10);
                Free(c, m.Move(Axis * -0.006).Read("6 mm back along it"), "back through its cut and the roll's wedge");
                var slid = m.Move(Face * 0.02).Read("slid 20 mm");
                c.That(slid.RefV, Is.GreaterThan(0.5), "slid 20 mm, rolled: the voxels cut, cm³");
                Held(c, slid, 0.031, 0.003, "slid 20 mm, rolled", 0.10);
                Free(c, m.Move(Face * -0.02).Read("back"), "the way back, rolled");
            });
        }

        // A blade taller than the one that cut cuts its own at the same pose (the passes of one step share a pose); a face's far side
        // ends the soil (a thin skin: the blade's solid between the two chords), and a shape inside the rim is the circle between its
        // two sides (by hand its area times the blade's height there, 5.16 mm at 0.1 m).
        [Test]
        public void TheBladeAndTheFaceSetWhatAPassCuts()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            (double[] height, double root, double span, double tip) = GrooveSoil.Blade(spec);
            var thin = new double[height.Length];
            for (int k = 0; k < thin.Length; k++) thin[k] = 0.5 * height[k];
            var memory = new GrooveMemory(height.Length, tip);
            GrooveMemory.Sweep at = GrooveSoil.Sweep(new Double3(0, R - 0.02, 0), Axis, root, span, tip);
            memory.Cut(at, thin, 1, false, out double half, out _);
            memory.Cut(at, height, 1, false, out double rest, out _);
            memory.Cut(at, thin, 1, false, out double none, out _);
            double whole = GrooveSoil.Solid(spec, 0.02).Volume;

            memory = new GrooveMemory(height.Length, tip);
            at.Far = R - 0.02 + 0.01;
            memory.Cut(at, height, 1, false, out double skin, out _);
            double between = whole - GrooveSoil.Solid(spec, 0.01).Volume;

            memory = new GrooveMemory(height.Length, tip);
            at.Near = 0.09;
            at.Far = 0.11;
            at.Inside = true;
            memory.Cut(at, height, 1, false, out double inside, out double moment);
            double circle = Math.PI * 0.01 * 0.01 * height[(int)((0.1 - root) / span)];
            TestContext.Out.WriteLine($"half the height {half * 1e6:F3} cm³, then the whole blade {rest * 1e6:F3} more of {whole * 1e6:F3}, then {none * 1e6:F3}; a skin 10 mm thick {skin * 1e6:F3} "
                + $"(by hand {between * 1e6:F3}); a shape inside the rim {inside * 1e6:F3} (by hand {circle * 1e6:F3}), its moment {moment * 1e10:F2} cm⁵");
            Clauses.All(c =>
            {
                c.That(half, Is.EqualTo(0.5 * whole).Within(2).Percent, "half the height, m³");
                c.That(rest, Is.EqualTo(half).Within(1e-6).Percent, "the whole blade's other half at the same pose, m³");
                c.That(none, Is.Zero, "the thinner blade again: nothing");
                c.That(skin, Is.EqualTo(between).Within(4).Percent, "a skin's soil ends at its far side, m³");
                c.That(inside, Is.EqualTo(circle).Within(8).Percent, "a shape inside the rim, m³");
                c.That(moment, Is.EqualTo(circle * 0.01).Within(10).Percent, "its moment, at 0.1 m, m⁵");
            });
        }

        // Two slots side by side are two runs in a column; cut through the soil between them they are one, 5 mm past the first is paid
        // in full, and a slot set down past them is a second run again, the soil between still to pay (two runs left overlapping would
        // make it a third, joined to them with that soil read as cut).
        [Test]
        public void TwoSlotsJoinWhenTheSoilBetweenIsCut()
        {
            Clauses.All(c =>
            {
                Mill m = Sunk(20, 0.03, 0.03);
                Double3 lift = Up * 0.03;
                Held(c, m.Move(lift).Move(Axis * 0.01).Move(lift * -1).Read("set down 10 mm along the axis"), 0.02, 0.01, "the second slot");
                Held(c, m.Move(Axis * -0.01).Read("through the soil to the first"), 0.02, 0.01, "the soil between the two");
                Held(c, m.Move(Axis * -0.005).Read("5 mm past the first"), 0.02, 0.005, "past the first slot");
                Free(c, m.Move(Axis * 0.015).Read("back to the second"), "the way back through both");
                // One run now, so a slot set down 12 mm past it is a second, and the soil between them is still there to pay.
                Held(c, m.Move(lift).Move(Axis * -0.027).Move(lift * -1).Read("set down 12 mm past the joined slots"), 0.02, 0.012, "a slot past the joined two");
                var between = m.Move(Axis * 0.012).Read("through the soil back to them");
                c.That(between.RefV, Is.GreaterThan(5), "the soil between, the voxels, cm³");
                Held(c, between, 0.02, 0.012, "the soil between the joined slots and the new one");
            });
        }

        // Two runs that come to meet inside a pass's reach are one: two slots 3 mm apart, 20 mm deep; the disc in the second sinks on to
        // 60 mm, where its thicker stations reach the first slot's, and moves 8 mm back along its axis through both. Every phase is the
        // voxels'. Left as two overlapping runs, their overlap is taken off a pass's soil twice: 94 cm³ of the 105 in all.
        [Test]
        public void ASlotThatWidensIntoItsNeighbourIsOneWithIt()
        {
            Clauses.All(c =>
            {
                var m = new Mill(-0.001, 0.03, 0.07, 0.14);
                Double3 lift = Up * 0.03;
                m.Move(Down * 0.021).Move(lift).Move(Axis * 0.003).Move(lift * -1).Read("two slots 3 mm apart");
                var sink = m.Move(Down * 0.04).Read("the second on to 60 mm");
                Held(c, sink, 0.06, Rim, "the sink to 60 mm");
                var along = m.Move(Axis * -0.008).Read("8 mm along the axis, through the first");
                Held(c, along, 0.06, 0.008, "the way through the first");
                c.That(sink.V + along.V, Is.EqualTo(sink.RefV + along.RefV).Within(2).Percent, "in all, cm³");
                c.That(m.Soil.Clipped, Is.False, "the voxels' box held every pose");
            });
        }

        // A disc read in a frame it leans from: set 30 mm into uncut soil rolled 0.8 rad, in a frame its own and in one opened upright
        // by a graze 0.15 m off, it is the same solid, so the same soil within the lattice's 3 % (a column's run is h/cos 0.8 long in the
        // upright frame, and its cells 1/cos 0.8 as far apart across the disc).
        [Test]
        public void ALeaningDiscIsTheSameSolidInAnUprightFrame()
        {
            (double[] height, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            var leaning = new Double3(Math.Cos(0.8), -Math.Sin(0.8), 0);
            var hub = new Double3(0, (R - 0.03) * Math.Cos(0.8), 0);
            var own = new GrooveMemory(height.Length, tip);
            own.Cut(GrooveSoil.Sweep(hub, leaning, root, span, tip), height, 1, false, out double direct, out double directMoment);
            var upright = new GrooveMemory(height.Length, tip);
            upright.Cut(GrooveSoil.Sweep(new Double3(0, R - 0.0005, -0.15), Axis, root, span, tip), height, 1, false, out _, out _);
            upright.Cut(GrooveSoil.Sweep(hub, leaning, root, span, tip), height, 1, false, out double leant, out double leantMoment);
            TestContext.Out.WriteLine($"in its own frame {direct * 1e6:F3} cm³ and {directMoment * 1e10:F1} cm⁵, in the upright one {leant * 1e6:F3} and {leantMoment * 1e10:F1}");
            Clauses.All(c =>
            {
                c.That(direct, Is.GreaterThan(5e-6), "it cuts, m³");
                c.That(leant, Is.EqualTo(direct).Within(3).Percent, "the same soil, m³");
                c.That(leantMoment, Is.EqualTo(directMoment).Within(3).Percent, "and moment, m⁵");
            });
        }

        // What the memory does not keep, each with its number.
        // - The window: 0.32 m about the disc's cut. Slid 0.25 m and back, the first 50 mm of the way back are still held; the rest of
        //   its first slot has left the window and is paid again, the slide's own kerf over those millimetres.
        // - The frame: past 60° from its axis a new one holds only the slot the disc stands in. Rolled 1.15 rad from 80 mm deep (its
        //   rim still in the soil) and back, the way back pays again what the roll cut before the new frame opened (the voxels' say nothing),
        //   and so does every later swing as wide.
        // - Two runs a column: set down again 10 mm along its axis and back in its first slot, both are held; a third slot between them
        //   joins the nearer as its first cells are cut, and the soil between those two then reads as cut: the third slot's own
        //   widening on that side as it sinks in (it pays 5.6 of its 6.7 cm³ here), and the 2.6 cm³ between it and that run (by hand 5 mm
        //   of the segment's 1.855 cm³ a millimetre less the blade's own 6.70); the
        //   soil toward the other run is still paid.
        [Test, Timeout(600000)] // 181 s in Unity on a loaded machine
        public void WhatTheMemoryForgetsIsNamed()
        {
            Clauses.All(c =>
            {
                Mill m = Sunk(20, 0.02, 0.03, 0.35);
                var slid = m.Move(Face * 0.25).Read("slid 0.25 m");
                Free(c, m.Move(Face * -0.05).Read("50 mm back"), "the window holds the last 50 mm");
                var back = m.Move(Face * -0.2).Read("the rest of the way back");
                c.That(back.RefV, Is.LessThan(0.01), "the voxels: the way back is cut");
                c.That(back.V, Is.GreaterThan(0.05).And.LessThan(slid.V + 0.1), "the memory pays what left its window again, at most the slide's kerf, cm³");

                m = new Mill(-0.001, 0.14, 0.09, 0.14);
                var sunk = m.Move(Down * 0.081).Read("sunk to 80 mm");
                var rolled = m.Turn(Face, 1.15).Read("rolled 1.15 rad");
                Held(c, rolled, 0.02, Rolled(0.1), "the roll past the frame's lean");
                var home = m.Turn(Face, -1.15).Read("and back");
                c.That(home.RefV, Is.LessThan(0.01), "the voxels: the way back is cut");
                c.That(home.V, Is.GreaterThan(0.5 * rolled.V).And.LessThan(1.02 * (rolled.V + sunk.V)), "the memory pays what it cut before its new frame again, the wedge and the first slot at most, cm³");
                var again = m.Turn(Face, 1.15).Read("rolled 1.15 rad again");
                c.That(again.RefV, Is.LessThan(0.01), "the voxels: the second roll is cut");
                c.That(again.V, Is.EqualTo(rolled.V).Within(2).Percent, "and the memory pays the whole wedge again, every swing past 60°, cm³");

                m = Sunk(20, 0.03, 0.03);
                Double3 lift = Up * 0.03;
                var second = m.Move(lift).Move(Axis * 0.01).Move(lift * -1).Read("set down 10 mm along the axis");
                Held(c, second, 0.02, 0.01, "a second slot");
                Free(c, m.Move(lift).Move(Axis * -0.01).Move(lift * -1).Read("back in the first"), "the first slot is held beside the second");
                Free(c, m.Move(lift).Move(Axis * 0.01).Move(lift * -1).Read("back in the second"), "and the second");
                var third = m.Move(lift).Move(Axis * -0.005).Move(lift * -1).Read("a third between them");
                c.That(third.V, Is.GreaterThan(0.5 * third.RefV).And.LessThan(third.RefV), "a third slot pays its soil less its widening toward the run it joins, cm³");
                var toSecond = m.Move(Axis * 0.005).Read("through the soil to the second");
                Free(c, m.Move(Axis * -0.005).Read("back to the third"), "back in the third");
                var toFirst = m.Move(Axis * -0.005).Read("through the soil to the first");
                foreach (double between in new[] { toFirst.RefV, toSecond.RefV })
                    c.That(between, Is.EqualTo(5 * 1.855 - 6.70).Within(2).Percent, "the voxels: the soil between the third and each neighbour, by hand, cm³");
                c.That(Math.Min(toFirst.V / toFirst.RefV, toSecond.V / toSecond.RefV), Is.LessThan(0.1), "the soil toward the run it joined reads as cut");
                c.That(Math.Max(toFirst.V / toFirst.RefV, toSecond.V / toSecond.RefV), Is.EqualTo(1).Within(0.1), "the soil toward the other is paid");
            });
        }

        // The nearer of its two runs is the one a third joins: slots at 0 and 12 mm along the axis, and a third set down at 3 mm. It joins
        // the first, so only what is left between those two reads as cut: the blade is 4 mm tall there, so the slots overlap and that is
        // 0.22 of the voxels' 15.56 cm³ over the third slot and the ways through to both neighbours. Joined to the farther, the 9 mm toward
        // the second would be free too, and 5.3 paid.
        [Test]
        public void AThirdRunJoinsTheNearer()
        {
            Clauses.All(c =>
            {
                Mill m = Sunk(20, 0.03, 0.03);
                Double3 lift = Up * 0.03;
                m.Move(lift).Move(Axis * 0.012).Move(lift * -1).Read("a second slot 12 mm along the axis");
                var third = m.Move(lift).Move(Axis * -0.009).Move(lift * -1).Read("a third 3 mm from the first");
                var near = m.Move(Axis * -0.003).Read("3 mm through to the first");
                Free(c, m.Move(Axis * 0.003).Read("back to the third"), "back in the third");
                var far = m.Move(Axis * 0.009).Read("9 mm through to the second");
                c.That(far.RefV, Is.GreaterThan(10), "the soil toward the farther slot, the voxels, cm³");
                Held(c, far, 0.02, 0.009, "the soil toward the farther slot is paid");
                c.That((third.V + near.V + far.V) / (third.RefV + near.RefV + far.RefV), Is.EqualTo(1 - 0.22 / 15.56).Within(0.03), "the share paid in all");
            });
        }

        // A frame keeps the cells it was opened with: a disc 20° from flat opens one of 5 mm cells, and stood up by 55° about its lowest rim
        // point (75° from flat, inside the frame's 60°) it is still read on them, its cut a row or two of cells deep. Where the disc falls
        // on the lattice then moves a small phase either way: over 40 placements a 3 mm sink (0.84 cm³) reads 0.50 to 1.21 of the voxels',
        // 26 % rms; from 27°, on 2.5 mm cells, 0.81 to 1.05, 10 %. The lump does not add up: the five phases after the disc stands sum to
        // 1.12-1.14 of the voxels' at every placement, on either cells, over by the skin the rolls cut past the rim in a leaned frame (Skin:
        // 55° from its axis, over the 0.1 rad they sweep, 2.5 cm³ of the 17.4).
        [Test]
        public void AFrameKeepsTheCellsItWasOpenedWith()
        {
            (double[] height, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            // The soil of the 3 mm sink and of the five phases, m³, each pose cut by cut.
            (double Sink, double Sum) Fly(double f, Func<Double3, Double3, double> cut)
            {
                Double3 hub = new Double3(0, R * Math.Sin(f) + 0.001, 0), spin = new Double3(Math.Sin(f), Math.Cos(f), 0);
                double Move(Double3 d)
                {
                    int steps = (int)Math.Ceiling(d.Length() / 1e-4);
                    double soil = 0;
                    for (int k = 0; k < steps; k++)
                    {
                        hub = hub + d * (1.0 / steps);
                        soil += cut(hub, spin);
                    }
                    return soil;
                }
                double Turn(double angle, Double3 pivot)
                {
                    int steps = (int)Math.Round(Math.Abs(angle) * 1000);
                    var q = new Quat(0, 0, Math.Sin(angle / steps / 2), Math.Cos(angle / steps / 2));
                    double soil = 0;
                    for (int k = 0; k < steps; k++)
                    {
                        spin = q.Rotate(spin);
                        spin = spin * (1 / spin.Length());
                        hub = pivot + q.Rotate(hub - pivot);
                        soil += cut(hub, spin);
                    }
                    return soil;
                }
                Move(Down * 0.011);
                Turn(-55 * Math.PI / 180, hub + new Double3(Math.Cos(f), -Math.Sin(f), 0) * R);
                double sink = Move(Down * 0.003);
                return (sink, sink + Move(Down * 0.005) + Move(Face * 0.02) + Turn(0.05, hub) + Turn(-0.1, hub));
            }
            Clauses.All(c =>
            {
                foreach ((double fromFlat, double least, double most) in new[] { (20.0, 0.21, 0.27), (27.0, 0.10, 0.16) })
                {
                    double f = fromFlat * Math.PI / 180, square = 0, low = double.MaxValue, high = 0, lowSum = double.MaxValue, highSum = 0;
                    var soil = new GrooveSoil(new Double3(-0.15, -0.03, -0.16), new Double3(0.15, 0, 0.16));
                    (double sink, double sum) = Fly(f, (hub, spin) => soil.Cut(hub, spin, height, root, span, tip).Volume);
                    var rng = new Random(11);
                    const int n = 40;
                    for (int k = 0; k < n; k++)
                    {
                        // The frame opened by a graze 0.27 m along the face, so the disc falls anywhere on its cells.
                        var memory = new GrooveMemory(height.Length, tip);
                        var graze = new Double3(rng.NextDouble() * 0.01, R * Math.Sin(f) - 0.0005 - rng.NextDouble() * 0.0025, -0.27 - rng.NextDouble() * 0.01);
                        memory.Cut(GrooveSoil.Sweep(graze, new Double3(Math.Sin(f), Math.Cos(f), 0), root, span, tip), height, 1, false, out _, out _);
                        (double own, double all) = Fly(f, (hub, spin) =>
                        {
                            memory.Cut(GrooveSoil.Sweep(hub, spin, root, span, tip), height, 1, false, out double v, out _);
                            return v;
                        });
                        square += (own / sink - 1) * (own / sink - 1) / n;
                        low = Math.Min(low, own / sink);
                        high = Math.Max(high, own / sink);
                        lowSum = Math.Min(lowSum, all / sum);
                        highSum = Math.Max(highSum, all / sum);
                    }
                    TestContext.Out.WriteLine($"opened {fromFlat}° from flat and stood up 55°: a 3 mm sink ({sink * 1e6:F3} cm³) {low:F3} to {high:F3} of the voxels', {Math.Sqrt(square) * 100:F1} % rms; the five phases ({sum * 1e6:F2} cm³) {lowSum:F3} to {highSum:F3}");
                    c.That(soil.Clipped, Is.False, "the voxels' box held every pose");
                    c.That(Math.Sqrt(square), Is.InRange(least, most), $"opened {fromFlat}° from flat: a 3 mm sink's rms off the voxels'");
                    c.That(lowSum, Is.GreaterThan(0.92), $"opened {fromFlat}° from flat: the five phases, the least placement");
                    double skin = Skin(height[height.Length - 1], 0.018, 55 * Math.PI / 180, 35 * Math.PI / 180 - f) * 0.1;
                    c.That(highSum, Is.LessThan(1.02 + skin / sum), $"opened {fromFlat}° from flat: the five phases, the most: the rolls' skin past the rim over the voxels', and the lattice's 2 %");
                }
            });
        }

        // A pass that stops short cuts its share: undone, cut to 0.4 of what the solid adds and then in full, the second cut meets the
        // 0.6 left and a third nothing; and an undone pass leaves the soil as it was.
        [Test]
        public void AStoppedPassCutsItsShare()
        {
            (double[] height, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            var memory = new GrooveMemory(height.Length, tip);
            GrooveMemory.Sweep at(double depth, double side) => GrooveSoil.Sweep(new Double3(side, R - depth, 0), Axis, root, span, tip);
            memory.Cut(at(0.02, 0), height, 1, false, out double first, out _);
            memory.Cut(at(0.025, 0.001), height, 1, true, out double whole, out double moment);
            memory.Undo();
            memory.Cut(at(0.025, 0.001), height, 1, true, out double again, out _);
            memory.Undo();
            memory.Cut(at(0.025, 0.001), height, 0.4, false, out _, out _);
            memory.Cut(at(0.025, 0.001), height, 1, false, out double rest, out double restMoment);
            memory.Cut(at(0.025, 0.001), height, 1, false, out double none, out _);
            TestContext.Out.WriteLine($"the first cut {first * 1e6:F3} cm³; the next {whole * 1e6:F4}, undone and cut again {again * 1e6:F4}; cut to 0.4, the rest {rest * 1e6:F4}, then {none * 1e6:F4}");
            Clauses.All(c =>
            {
                c.That(whole, Is.GreaterThan(1e-6), "the pass has soil, m³");
                c.That(again, Is.EqualTo(whole), "an undone pass's soil is uncut, bit for bit");
                c.That(rest, Is.EqualTo(0.6 * whole).Within(1e-9).Percent, "a share cut leaves the rest, m³");
                c.That(restMoment, Is.EqualTo(0.6 * moment).Within(1e-9).Percent, "and its moment, m⁵");
                c.That(none, Is.Zero, "then nothing");
            });
        }

        // The memory allocates nothing once built, over sinks, slides, tilts, a new frame, a window that moves and undone passes.
        [Test]
        public void CuttingAllocatesNothing()
        {
            (double[] height, double root, double span, double tip) = GrooveSoil.Blade(RepositoryDrone.Spec());
            var memory = new GrooveMemory(height.Length, tip);
            long bytes = 0;
            double soil = 0;
            for (int k = 0; k < 6000; k++)
            {
                double t = k % 3000 / 1000.0, roll = 1.2 * Math.Sin(2 * t);
                var hub = new Double3(0.002 * Math.Sin(7 * t), R - 0.02 * Math.Min(1, 5 * t), 0.2 * t);
                GrooveMemory.Sweep s = GrooveSoil.Sweep(hub, new Double3(Math.Cos(roll), -Math.Sin(roll), 0), root, span, tip);
                long before = AllocProbe.Before();
                memory.Cut(s, height, 1, true, out double v, out _);
                if (k % 7 == 0) memory.Undo();
                long grew = AllocProbe.After(before);
                if (k >= 3000) bytes += grew;
                soil += v;
            }
            Assert.That(soil, Is.GreaterThan(1e-4), "it cuts, m³");
            Assert.That(bytes, Is.Zero, "0 B a pass" + AllocProbe.Report());
        }
    }
}
