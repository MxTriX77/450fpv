using System;
using System.Diagnostics;
using System.IO;
using Fpv450.Sim.Tether;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // fiber-tether (p7d-tether 1.5): the cable chain against published cable statics and dynamics. "A hanging span is a
    // catenary" (the elastic catenary, Irvine 1981 §2), Irvine's λ² and a taut span's first in-plane and out-of-plane
    // modes (Irvine and Caughey 1974; Irvine 1981 §3), "The capstan holds and slips" (Euler–Eytelwein), "Energy is never
    // gained" over 10 000 random chains, stability at the design's ω·dt (36 for a 0.1 m fiber segment, 9.6 for a 0.5 m
    // A-50 one), and the known-wrong models that must fail: an explicit step blows up, a rigid rod has no sag, a taut
    // string and an inextensible cable miss the in-plane mode. Then insertion and merging, 0 B and the pinned bits.
    public sealed class CableChainTests
    {
        const double Dt = 1e-3, G = 9.80665;
        static readonly Double3 Down = new Double3(0, -G, 0);

        // A-50 (L03_medium's wire record, unity/Assets/_Project/Art/Models/lines/L03/L03_medium.assetmeta.json): 0.135 kg/m,
        // EA 3 118 500 N; its span 40 m with 0.8 m of sag.
        const double A50Mass = 0.135, A50Stiffness = 3118500;

        static TetherTable _table;
        static TetherTable Table() => _table ??= TetherTable.Parse(File.ReadAllText(TestFiles.Find(TetherTable.RelativePath)));
        static double FiberMass => Table().Number("fiber.mass_per_m_kg");
        static double FiberStiffness => Table().Number("fiber.axial_stiffness_n");

        static Sym3 Iso(double s) => new Sym3(s, s, s, 0, 0, 0);

        static void Anchor(CableChain c, int i, double stiffness)
        {
            c[i].AnchorStiffness = stiffness;
            c[i].AnchorTarget = c[i].Position;
        }

        static double Asinh(double z) => z < 0 ? -Math.Log(-z + Math.Sqrt(z * z + 1)) : Math.Log(z + Math.Sqrt(z * z + 1));

        // ---- the elastic catenary (Irvine 1981, eq. 2.1–2.6): supports level, span l apart, unstretched length L,
        // weight w per unstretched metre. With V(p) = w·(p − L/2) the tension's vertical part along p,
        // x(p) = H·p/EA + (H/w)·[asinh(V(p)/H) − asinh(V(0)/H)],
        // y(p) = (V(0)·p + w·p²/2)/EA + (H/w)·[√(1 + (V(p)/H)²) − √(1 + (V(0)/H)²)],
        // and H from x(L) = l. ----

        static double CatenaryH(double w, double ea, double length, double span)
        {
            double lo = 1e-9, hi = 1e9;
            for (int i = 0; i < 300; i++)
            {
                double h = Math.Sqrt(lo * hi);
                double x = h * length / ea + 2 * h / w * Asinh(w * length / (2 * h));
                if (x > span) hi = h;
                else lo = h;
            }
            return Math.Sqrt(lo * hi);
        }

        static Double3 CatenaryAt(double p, double h, double w, double ea, double length)
        {
            double v0 = -w * length / 2, v = v0 + w * p;
            double x = h * p / ea + h / w * (Asinh(v / h) - Asinh(v0 / h));
            double y = (v0 * p + w * p * p / 2) / ea + h / w * (Math.Sqrt(1 + v * v / (h * h)) - Math.Sqrt(1 + v0 * v0 / (h * h)));
            return new Double3(x, y, 0);
        }

        // Nodes at arc lengths i·h along the parabola y = −depth·(1 − (2x/span − 1)²) whose length is `length`.
        static Double3[] OnParabola(double span, double length, double h, int n)
        {
            const int fine = 200000;
            double depth = 0, lo = 0, hi = length;
            double[] arc = new double[fine + 1];
            for (int it = 0; it < 80; it++)
            {
                depth = 0.5 * (lo + hi);
                if (ParabolaArc(span, depth, fine, arc) > length) hi = depth;
                else lo = depth;
            }
            ParabolaArc(span, depth, fine, arc);
            var x = new Double3[n];
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                double s = Math.Min(i * h, arc[fine]);
                while (k < fine - 1 && arc[k + 1] < s) k++;
                double f = (s - arc[k]) / (arc[k + 1] - arc[k]);
                double u = (k + f) / fine * span;
                x[i] = new Double3(u, -depth * (1 - Math.Pow(2 * u / span - 1, 2)), 0);
            }
            return x;
        }

        static double ParabolaArc(double span, double depth, int fine, double[] arc)
        {
            arc[0] = 0;
            double px = 0, py = 0;
            for (int k = 1; k <= fine; k++)
            {
                double u = span * k / fine, y = -depth * (1 - Math.Pow(2 * u / span - 1, 2));
                arc[k] = arc[k - 1] + Math.Sqrt((u - px) * (u - px) + (y - py) * (y - py));
                px = u;
                py = y;
            }
            return arc[fine];
        }

        // fiber-tether: "A hanging span is a catenary". 40 m of the fiber (its mass and EA from tether.json) between two
        // fixed points 30 m apart, released from rest on a parabola of the same length, settles (a test-only viscous
        // drag of 2 s⁻¹ per kilogram speeds the settling and leaves the statics alone) onto the elastic catenary.
        [Test]
        public void AHangingSpanIsACatenary()
        {
            double mu = FiberMass, ea = FiberStiffness, w = mu * G;
            const double length = 40, span = 30, h = 0.1;
            const int n = 401;
            var s = new double[n];
            for (int i = 0; i < n; i++) s[i] = i * h;
            var chain = new CableChain(n, mu, ea) { Gravity = Down };
            chain.Reset(OnParabola(span, length, h, n), s, n);
            Anchor(chain, 0, 1e6);
            Anchor(chain, n - 1, 1e6);
            for (int i = 0; i < n; i++) chain[i].Drag = Iso(2 * chain[i].Mass);
            double before = chain.Energy(out _);
            for (int step = 0; step < 15000; step++) chain.Step(Dt);
            double after = chain.Energy(out _);

            double hc = CatenaryH(w, ea, length, span), worst = 0, fastest = 0;
            for (int i = 0; i < n; i++)
            {
                Double3 d = chain[i].Position - CatenaryAt(s[i], hc, w, ea, length);
                worst = Math.Max(worst, d.Length());
                fastest = Math.Max(fastest, chain[i].Velocity.Length());
            }
            int mid = n / 2;
            Double3 seg = chain[mid].Position - chain[mid - 1].Position;
            double hChain = chain.Tension(mid - 1) * seg.X / seg.Length();
            double sag = -CatenaryAt(length / 2, hc, w, ea, length).Y;
            TestContext.WriteLine($"elastic catenary: H {hc:E6} N, sag {sag:F6} m; the chain: H {hChain:E6} N " +
                $"({(hChain / hc - 1) * 100:F4} %), worst node {worst * 1000:F4} mm from it at its own material point, " +
                $"fastest node {fastest:E2} m/s after 15 s; energy {before:E4} → {after:E4} J, clips {chain.Clips}, corrections {chain.Corrections}, safe steps {chain.SafeSteps}, wedges {chain.Wedges}");
            Assert.That(worst, Is.LessThanOrEqualTo(1e-3), "every node within 1 mm of the elastic catenary");
            Assert.That(Math.Abs(hChain / hc - 1), Is.LessThanOrEqualTo(0.01), "the horizontal tension within 1 %");
            Assert.That(chain.Wedges, Is.EqualTo(0));

            // The known-wrong rigid rod: straight between the supports, it has no sag, so its middle lies the sag from
            // the catenary's and it fails the scenario.
            Assert.That(sag, Is.GreaterThan(1000 * 1e-3), "a rigid rod is the sag off at mid-span");
        }

        // ---- a taut span (Irvine 1981 §3.3): λ² = (wL/H)²·L/(H·L_e/EA), L_e = ∫(ds/dx)³dx; the out-of-plane modes
        // ω̄ = nπ, the in-plane antisymmetric ω̄ = 2nπ, the first in-plane symmetric from tan(ω̄/2) = ω̄/2 − (4/λ²)(ω̄/2)³,
        // with ω̄ = ωL/√(H/m). ----

        sealed class Span
        {
            public CableChain Chain;
            public Double3[] Rest;
            public double H, LambdaSquared, Wave, Length;
        }

        // A span of `length` between level anchors, segments of `segment`, built on the parabola of `sag` with its rest
        // lengths shortened by the stretch H/EA it will carry, settled under a test drag and then left without it.
        static Span TautSpan(double mu, double ea, double length, double sag, double segment)
        {
            int n = (int)Math.Round(length / segment) + 1;
            double w = mu * G, hTarget = w * length * length / (8 * sag);
            var x = new Double3[n];
            var s = new double[n];
            for (int i = 0; i < n; i++)
            {
                double u = (double)i / (n - 1);
                x[i] = new Double3(u * length, -4 * sag * u * (1 - u), 0);
                if (i > 0) s[i] = s[i - 1] + (x[i] - x[i - 1]).Length() / (1 + hTarget / ea);
            }
            var chain = new CableChain(n, mu, ea) { Gravity = Down };
            chain.Reset(x, s, n);
            Anchor(chain, 0, 100 * ea / segment);
            Anchor(chain, n - 1, 100 * ea / segment);
            double omega = Math.PI / length * Math.Sqrt(hTarget / mu);
            for (int i = 0; i < n; i++) chain[i].Drag = Iso(2 * omega * chain[i].Mass);
            for (int step = 0; step < 8000; step++) chain.Step(Dt);
            for (int i = 0; i < n; i++)
            {
                chain[i].Drag = default;
                chain[i].Velocity = default;
            }
            for (int step = 0; step < 2000; step++) chain.Step(Dt);

            var span = new Span { Chain = chain, Rest = new Double3[n], Length = length };
            for (int i = 0; i < n; i++) span.Rest[i] = chain[i].Position;
            int mid = n / 2;
            Double3 seg = chain[mid].Position - chain[mid - 1].Position;
            span.H = chain.Tension(mid - 1) * seg.X / seg.Length();
            double le = 0;
            for (int j = 0; j + 1 < n; j++)
            {
                Double3 d = chain[j + 1].Position - chain[j].Position;
                double l = d.Length();
                le += l * l * l / (d.X * d.X);
            }
            span.LambdaSquared = Math.Pow(w * length / span.H, 2) * length / (span.H * le / ea);
            span.Wave = Math.Sqrt(span.H / mu);
            return span;
        }

        // The first root of tan x = x − (4/λ²)·x³ on (π/2, 3π/2): half the first symmetric in-plane ω̄.
        static double SymmetricHalf(double lambda2)
        {
            double lo = Math.PI / 2 + 1e-12, hi = 1.5 * Math.PI - 1e-12;
            for (int i = 0; i < 200; i++)
            {
                double m = 0.5 * (lo + hi);
                if (Math.Tan(m) - m + 4 / lambda2 * m * m * m < 0) lo = m;
                else hi = m;
            }
            return 0.5 * (lo + hi);
        }

        // The span set off in shape(u) along `along` (amplitude a), then its modal coordinate's rate measured from the
        // upward zero crossings over `seconds`, rad/s.
        static double Ring(Span span, Func<double, double> shape, Double3 along, double a, double seconds)
        {
            CableChain c = span.Chain;
            int n = c.Count;
            for (int i = 0; i < n; i++)
            {
                double u = (c[i].Position.X - span.Rest[0].X) / span.Length;
                c[i].Position = span.Rest[i] + along * (a * shape(u));
                c[i].Velocity = default;
            }
            double first = -1, last = -1, previous = 0;
            int crossings = 0, steps = (int)(seconds / Dt);
            for (int step = 0; step <= steps; step++)
            {
                double q = 0;
                for (int i = 0; i < n; i++)
                {
                    double u = (span.Rest[i].X - span.Rest[0].X) / span.Length;
                    q += c[i].Mass * Double3.Dot(c[i].Position - span.Rest[i], along) * shape(u);
                }
                if (step > 0 && previous < 0 && q >= 0)
                {
                    double t = (step - 1 + previous / (previous - q)) * Dt;
                    if (first < 0) first = t;
                    last = t;
                    crossings++;
                }
                previous = q;
                c.Step(Dt);
            }
            for (int i = 0; i < n; i++)
            {
                c[i].Position = span.Rest[i];
                c[i].Velocity = default;
            }
            return 2 * Math.PI * (crossings - 1) / (last - first);
        }

        [TestCase("fiber", 0.42, 0.5, TestName = "ATautSpanHasIrvinesModes(fiber, 1 % sag, λ² below 4π²)")]
        [TestCase("A-50", 0.8, 0.5, TestName = "ATautSpanHasIrvinesModes(A-50, L03_medium's 2 % sag, λ² above 4π²)")]
        public void ATautSpanHasIrvinesModes(string line, double sag, double segment)
        {
            bool fiber = line == "fiber";
            double mu = fiber ? FiberMass : A50Mass, ea = fiber ? FiberStiffness : A50Stiffness;
            const double length = 40;
            Span span = TautSpan(mu, ea, length, sag, segment);
            double l2 = span.LambdaSquared, scale = span.Wave / length;
            double half = SymmetricHalf(l2);
            double outTheory = Math.PI * scale, antiTheory = 2 * Math.PI * scale, symTheory = 2 * half * scale;
            double periods = 12;
            double outMeasured = Ring(span, u => Math.Sin(Math.PI * u), new Double3(0, 0, 1), 0.005 * sag, periods * 2 * Math.PI / outTheory);
            double antiMeasured = Ring(span, u => Math.Sin(2 * Math.PI * u), new Double3(0, 1, 0), 0.005 * sag, periods * 2 * Math.PI / antiTheory);
            double symMeasured = Ring(span, u => 1 - Math.Tan(half) * Math.Sin(2 * half * u) - Math.Cos(2 * half * u),
                new Double3(0, 1, 0), 0.005 * sag, periods * 2 * Math.PI / symTheory);
            double stringWrong = Math.PI * scale, inextensibleWrong = 2 * SymmetricHalf(1e12) * scale;
            TestContext.WriteLine($"{line}: H {span.H:E5} N, λ² {l2:F3} (4π² = {4 * Math.PI * Math.PI:F3}), √(H/m) {span.Wave:F3} m/s");
            TestContext.WriteLine($"  out of plane: theory {outTheory:F5} rad/s (ω̄ = π), chain {outMeasured:F5} ({(outMeasured / outTheory - 1) * 100:F4} %)");
            TestContext.WriteLine($"  in-plane antisymmetric: theory {antiTheory:F5} (2π), chain {antiMeasured:F5} ({(antiMeasured / antiTheory - 1) * 100:F4} %)");
            TestContext.WriteLine($"  in-plane symmetric: theory {symTheory:F5} (ω̄ = {2 * half / Math.PI:F4}π), chain {symMeasured:F5} " +
                $"({(symMeasured / symTheory - 1) * 100:F4} %); known-wrong taut string {stringWrong:F5} ({(symMeasured / stringWrong - 1) * 100:F2} %), " +
                $"inextensible {inextensibleWrong:F5} ({(symMeasured / inextensibleWrong - 1) * 100:F2} %)");
            TestContext.WriteLine($"  clips {span.Chain.Clips}, corrections {span.Chain.Corrections}, safe steps {span.Chain.SafeSteps}, wedges {span.Chain.Wedges}");
            Assert.That(Math.Abs(outMeasured / outTheory - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(Math.Abs(antiMeasured / antiTheory - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(Math.Abs(symMeasured / symTheory - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(Math.Abs(symMeasured / stringWrong - 1), Is.GreaterThan(0.01), "a taut string (no sag) fails");
            Assert.That(Math.Abs(symMeasured / inextensibleWrong - 1), Is.GreaterThan(0.01), "an inextensible cable fails");
            Assert.That(fiber ? l2 < 4 * Math.PI * Math.PI : l2 > 4 * Math.PI * Math.PI, Is.True, "the span's side of the crossover");
            Assert.That(span.Chain.Wedges, Is.EqualTo(0));
        }

        // ---- the capstan (Euler–Eytelwein): T_hi/T_lo ≤ e^(μs·θ) holds, sliding at e^(μk·θ) ----

        // fiber-tether: "The capstan holds and slips". The fiber over one capstan node on a fixed rod with μ 0.30/0.25:
        // the held end pulled by a dead 0.1 N, the loaded end by a soft spring (10 N/m) whose end walks away at 2 cm/s,
        // so the load rises 0.2 N/s: it holds until the load passes 0.1·e^(0.30·θ) N, then slides at e^(0.25·θ).
        [TestCase(90.0)]
        [TestCase(180.0)]
        public void TheCapstanHoldsAndSlips(double degrees)
        {
            double theta = degrees * Math.PI / 180;
            Double3 dIn = new Double3(1, 0, 0), dOut = new Double3(Math.Cos(theta), -Math.Sin(theta), 0);
            Double3 normal = dIn - dOut;
            normal = normal * (1 / normal.Length());
            var chain = new CableChain(3, FiberMass, FiberStiffness);
            chain.Reset(new[] { dIn * -1, default, dOut }, new[] { 0.0, 1.0, 2.0 }, 3);
            chain[0].Force = dIn * -0.1;
            chain[1].Contact0 = CableContact.On(default, normal, default, 1e3, 0, 1e3, 0.30, 0.25, true);
            chain[2].AnchorStiffness = 10;
            Double3 load0 = dOut * 1.01;
            chain[2].AnchorTarget = load0;

            double rs = Math.Exp(0.30 * theta), rk = Math.Exp(0.25 * theta);
            double heldMax = 0, onsetLoad = -1, slipWorst = 0;
            int slipSteps = 0;
            long slides = 0;
            for (int step = 1; step <= 1500; step++)
            {
                chain[2].AnchorTarget = load0 + dOut * (0.02 * step * Dt);
                chain[2].AnchorVelocity = dOut * 0.02;
                chain.Step(Dt);
                double ta = chain.Tension(0), tb = chain.Tension(1), ratio = tb / ta;
                if (chain.Slides == slides)
                {
                    if (onsetLoad < 0) heldMax = Math.Max(heldMax, ratio);
                }
                else
                {
                    if (onsetLoad < 0) onsetLoad = chain.AnchorForce(2).Length();
                    slipWorst = Math.Max(slipWorst, Math.Abs(ratio / rk - 1));
                    slipSteps++;
                    slides = chain.Slides;
                }
            }
            TestContext.WriteLine($"{degrees}°: e^(μs·θ) {rs:F5}, held up to a ratio {heldMax:F5} ({(heldMax / rs - 1) * 100:F3} %); " +
                $"slip at a load {onsetLoad:F5} N against {0.1 * rs:F5} ({(onsetLoad / (0.1 * rs) - 1) * 100:F3} %); " +
                $"{slipSteps} sliding steps at e^(μk·θ) {rk:F5} within {slipWorst * 100:F4} %; clips {chain.Clips}, corrections {chain.Corrections}, safe steps {chain.SafeSteps}, wedges {chain.Wedges}");
            Assert.That(onsetLoad, Is.GreaterThan(0), "it slips");
            Assert.That(Math.Abs(onsetLoad / (0.1 * rs) - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(Math.Abs(heldMax / rs - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(slipSteps, Is.GreaterThan(100));
            Assert.That(slipWorst, Is.LessThanOrEqualTo(0.01));
            Assert.That(chain.Wedges, Is.EqualTo(0));
        }

        // A wrap of 180° over seven capstan nodes on a rod of 2 cm radius (15°, 5 × 30°, 15°), loaded as above: the run
        // of nodes is one wrap, so it holds until the load passes 0.1·e^(0.30·π) and slides at e^(0.25·π), as one node does.
        [Test]
        public void TheCapstanComposesOverAWrap()
        {
            const double radius = 0.02;
            var x = new Double3[9];
            var s = new double[9];
            x[0] = new Double3(-1, radius, 0);
            for (int k = 0; k < 7; k++)
            {
                double phi = Math.PI / 2 - k * Math.PI / 6;
                x[k + 1] = new Double3(radius * Math.Cos(phi), radius * Math.Sin(phi), 0);
            }
            x[8] = new Double3(-1, -radius, 0);
            for (int i = 1; i < 9; i++) s[i] = s[i - 1] + (x[i] - x[i - 1]).Length();
            var chain = new CableChain(9, FiberMass, FiberStiffness);
            chain.Reset(x, s, 9);
            chain[0].Force = new Double3(-0.1, 0, 0);
            for (int k = 1; k <= 7; k++)
                chain[k].Contact0 = CableContact.On(x[k], x[k] * (1 / radius), default, 1e4, 0, 1e4, 0.30, 0.25, true);
            chain[8].AnchorStiffness = 10;
            Double3 away = new Double3(-1, 0, 0), load0 = x[8] + away * 0.01;
            double rs = Math.Exp(0.30 * Math.PI), rk = Math.Exp(0.25 * Math.PI);
            double heldMax = 0, onsetLoad = -1, slipWorst = 0;
            int slipSteps = 0;
            long slides = 0;
            for (int step = 1; step <= 2000; step++)
            {
                chain[8].AnchorTarget = load0 + away * (0.02 * step * Dt);
                chain[8].AnchorVelocity = away * 0.02;
                chain.Step(Dt);
                double ratio = chain.Tension(7) / chain.Tension(0);
                if (chain.Slides == slides)
                {
                    if (onsetLoad < 0) heldMax = Math.Max(heldMax, ratio);
                }
                else
                {
                    if (onsetLoad < 0) onsetLoad = chain.AnchorForce(8).Length();
                    slipWorst = Math.Max(slipWorst, Math.Abs(ratio / rk - 1));
                    slipSteps++;
                    slides = chain.Slides;
                }
            }
            TestContext.WriteLine($"seven nodes, 180°: held up to {heldMax:F5} against e^(μs·π) {rs:F5} ({(heldMax / rs - 1) * 100:F3} %); " +
                $"slip at a load {onsetLoad:F5} N against {0.1 * rs:F5} ({(onsetLoad / (0.1 * rs) - 1) * 100:F3} %); {slipSteps} sliding steps " +
                $"at e^(μk·π) {rk:F5} within {slipWorst * 100:F4} %; clips {chain.Clips}, corrections {chain.Corrections}, safe steps {chain.SafeSteps}, wedges {chain.Wedges}");
            Assert.That(Math.Abs(onsetLoad / (0.1 * rs) - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(Math.Abs(heldMax / rs - 1), Is.LessThanOrEqualTo(0.01));
            Assert.That(slipSteps, Is.GreaterThan(100));
            Assert.That(slipWorst, Is.LessThanOrEqualTo(0.01));
            Assert.That(chain.Wedges, Is.EqualTo(0));
        }

        // p7d-tether design 21 (finding 3): the line over two rods 2 m apart, the piece between them stretched to 2 N while the line
        // beyond both is slack (as a node put on a chord and thrown out left a piece on a ruin and a pine). No wrap holds a pull
        // with nothing beyond it, so the run of the two capstan nodes slides it slack; the known-wrong (RunEndsOnly, model 100's
        // run, judged on its two outer tensions) keeps it, the nodes' holds along the line carrying it and pressing them on the rods.
        [Test]
        public void APieceStretchedBetweenSlackEndsSlidesSlack()
        {
            const double radius = 0.02, half = 0.15;
            Double3 left = new Double3(-1, 0, 0), right = new Double3(1, 0, 0);
            Double3 na = new Double3(-Math.Sin(half), Math.Cos(half), 0), nb = new Double3(Math.Sin(half), Math.Cos(half), 0);
            Double3 a = left + na * radius, b = right + nb * radius;
            foreach (bool endsOnly in new[] { false, true })
            {
                var x = new[] { new Double3(-1.5, -0.3, 0), a, b, new Double3(1.5, -0.3, 0) };
                var s = new double[4];
                s[1] = (x[1] - x[0]).Length() + 0.05;
                s[2] = s[1] + (b - a).Length() / (1 + 2.0 / FiberStiffness);
                s[3] = s[2] + (x[3] - x[2]).Length() + 0.05;
                var chain = new CableChain(4, FiberMass, FiberStiffness) { RunEndsOnly = endsOnly };
                chain.Reset(x, s, 4);
                chain[1].Contact0 = CableContact.On(a, na, default, 1e4, 0, 1e4, 0.30, 0.25, true);
                chain[2].Contact0 = CableContact.On(b, nb, default, 1e4, 0, 1e4, 0.30, 0.25, true);
                double before = chain.Tension(1), most = 0;
                for (int step = 1; step <= 20; step++)
                {
                    chain.Step(Dt);
                    if (step > 1) most = Math.Max(most, chain.Tension(1));
                }
                TestContext.WriteLine($"{(endsOnly ? "model 100's run" : "design 21")}: the piece {before:F3} N, after the first step at most {most:F4} N; "
                    + $"the ends {chain.Tension(0):F4} and {chain.Tension(2):F4} N; slides {chain.Slides}, wedges {chain.Wedges}");
                Assert.That(before, Is.EqualTo(2.0).Within(0.01));
                Assert.That(chain.Wedges, Is.EqualTo(0));
                if (endsOnly) Assert.That(most, Is.GreaterThan(1.5), "the known-wrong keeps the pull its ends cannot hold");
                else Assert.That(most, Is.LessThan(0.01), "the piece slides slack");
            }
        }

        // p7d-tether design 24 (C1; QA's 1.11h finding, traced on the pilot's flight 2 at 29.2 s): a node lying 1 mm off a member
        // (within KinematicBand, so its slot is taken speculative) does not press it, and without a press neither Coulomb nor the
        // capstan holds anything. Ten such nodes over a plank, the line's far end anchored (the trail's end), its near end drawn
        // along it at 2 mm/s: with HoldNeedsPress the pull passes them to the far end, the tension along the line the same to the
        // solve's; model 105's slots (off) hold it along the line, so the far end carries less of it, step after step.
        [Test]
        public void ANodeThatDoesNotPressHoldsNothingAlongTheLine()
        {
            foreach (bool needsPress in new[] { false, true })
            {
                const int n = 12;
                var x = new Double3[n];
                var s = new double[n];
                for (int i = 0; i < n; i++)
                {
                    x[i] = new Double3(0.01 * i, 0.001, 0);
                    s[i] = 0.01 * i;
                }
                var chain = new CableChain(n, FiberMass, FiberStiffness) { HoldNeedsPress = needsPress };
                chain.Reset(x, s, n);
                Anchor(chain, 0, 1e4);
                Anchor(chain, n - 1, 1e4);
                for (int i = 1; i < n - 1; i++)
                {
                    chain[i].Contact0 = CableContact.On(new Double3(x[i].X, 0, 0), new Double3(0, 1, 0), default, 1e4, 0, 1e4, 0.45, 0.35, true);
                    chain[i].Contact0.Kinematic = true;
                }
                for (int step = 1; step <= 200; step++)
                {
                    chain[n - 1].AnchorTarget = x[n - 1] + new Double3(2e-6 * step, 0, 0);
                    chain[n - 1].AnchorVelocity = new Double3(0.002, 0, 0);
                    chain.Step(Dt);
                }
                double far = chain.Tension(0), near = chain.Tension(n - 2), press = 0;
                for (int i = 1; i < n - 1; i++) press = Math.Max(press, chain[i].Contact0.NormalForce);
                TestContext.WriteLine($"{(needsPress ? "design 24" : "model 105's slots")}: near {near:F4} N, far {far:F4} N, most press {press:E2} N; wedges {chain.Wedges}");
                Assert.That(near, Is.GreaterThan(0.1), "the drawn end is pulled");
                Assert.That(press, Is.EqualTo(0), "nothing presses the plank");
                if (needsPress) Assert.That(near - far, Is.LessThanOrEqualTo(CableChain.NewtonTolerance), "the pull passes: no press, no hold");
                else Assert.That(near - far, Is.GreaterThan(0.1 * near), "model 105's slots hold the pull along the line");
            }
        }

        // ---- the drone's parts (p7d-tether 1.7's gliding slots) ----

        /// <summary>What "A line in a crotch of the drone's parts" measured.</summary>
        public struct Crotch
        {
            /// <summary>The span's tension (the anchor's side of the crotch node), N: the most, and its mean over the last 0.5 s; the
            /// exit segment's mean there (the spool's payout tension); the mean of T_span / (T_exit·e^(μk·θ)) there, θ the line's
            /// turn at the crotch node (the capstan's sliding law); the line paid out, m; the crotch node's mean normal force (both
            /// faces) over the last 0.5 s, N; the extra solves; the energy check's wedges.</summary>
            public double MostSpan, Plateau, Exit, Capstan, PaidOut, Press;
            public long Corrections, Wedges;
        }

        /// <summary>
        /// The drone at 3 m/s (+x) away from a fixed end 5 m behind and drop m below, the line paying out of the spool at its exit
        /// (the peel's static 0.05 N, the rate law, the flux and the balloon, a straight lip), one node 0.2 m short of the exit lying
        /// in a crotch of two parts of the drone: two faces at ±45° about the vertical (μ 0.35/0.28, the polymer pair's), their common
        /// edge along the line, 1 mm under the node, moving with the drone. With drop 0 the line lies straight through the crotch;
        /// with drop &gt; 0 it rises to it from below and turns there, so its own tension presses it into the crotch. No gravity.
        /// </summary>
        public static Crotch InACrotch(double drop, bool zeroForceHold, double seconds = 1)
        {
            const double v = 3, span = 5, h = 0.2, gap = 0.001, c45 = 0.7071067811865476, muK = 0.28;
            double mu = FiberMass, ea = FiberStiffness;
            int n = 12;
            var x = new Double3[n];
            var s = new double[n];
            for (int i = 0; i < n - 1; i++) x[i] = new Double3(span * i / (n - 2), -drop * (n - 2 - i) / (n - 2), 0);
            x[n - 1] = new Double3(span + h, 0, 0);
            for (int i = 1; i < n; i++) s[i] = s[i - 1] + (x[i] - x[i - 1]).Length();
            var chain = new CableChain(n, mu, ea) { ZeroForceHold = zeroForceHold };
            chain.Reset(x, s, n);
            Anchor(chain, 0, 1e4);
            int k = n - 2;
            Double3 velocity = new Double3(v, 0, 0);
            Double3 n0 = new Double3(0, c45, c45), n1 = new Double3(0, c45, -c45);
            Double3 edge = x[k] - new Double3(0, gap / c45, 0); // each face 1 mm under the node
            chain[n - 1].AnchorStiffness = 1e4;
            chain[n - 1].AnchorFollows = true;
            var res = new Crotch();
            int steps = (int)(seconds / Dt), late = steps / 2;
            double exit0 = chain[n - 1].Material;
            for (int step = 1; step <= steps; step++)
            {
                Double3 moved = velocity * (step * Dt);
                ref CableNode e = ref chain[n - 1];
                e.AnchorTarget = x[n - 1] + moved;
                e.AnchorVelocity = velocity;
                e.AnchorDamping = 2 * Math.Sqrt(e.AnchorStiffness * e.Mass);
                chain.Spool = new CableSpool
                {
                    Active = true, Lip = 1, Peel = 0.05, RateExponent = 0.2, ReferenceRate = 1, FluxMass = mu, BalloonMass = mu * 0.25,
                };
                ref CableNode a = ref chain[k];
                for (int f = 0; f < 2; f++)
                {
                    ref CableContact c = ref f == 0 ? ref a.Contact0 : ref a.Contact1;
                    if (!c.Active)
                    {
                        c = CableContact.On(edge + moved, f == 0 ? n0 : n1, velocity, 1e4, 2 * Math.Sqrt(1e4 * a.Mass), 1e4, 0.35, muK, true);
                        c.MemberKind = 9;
                        c.Member = (ulong)f;
                    }
                    c.Point = edge + moved;
                    c.Velocity = velocity;
                    c.Glide = true;
                    c.Kinematic = true;
                }
                chain.Step(Dt);
                double spanT = 0;
                for (int j = 0; j < k; j++) spanT = Math.Max(spanT, chain.Tension(j));
                res.MostSpan = Math.Max(res.MostSpan, spanT);
                if (step > late)
                {
                    Double3 da = chain[k].Position - chain[k - 1].Position, db = chain[k + 1].Position - chain[k].Position;
                    double turn = Math.Atan2(Double3.Cross(da, db).Length(), Double3.Dot(da, db)), tIn = chain.Tension(k - 1), tOut = chain.Tension(k);
                    res.Plateau += tIn / (steps - late);
                    res.Exit += tOut / (steps - late);
                    res.Capstan += tIn / (tOut * Math.Exp(muK * turn)) / (steps - late);
                    res.Press += (chain[k].Contact0.NormalForce + chain[k].Contact1.NormalForce) / (steps - late);
                }
            }
            res.PaidOut = chain[n - 1].Material - exit0;
            res.Corrections = chain.Corrections;
            res.Wedges = chain.Wedges;
            return res;
        }

        // fiber-tether: "A line in a crotch of the drone's parts". Lying straight in the crotch, 1 mm off both faces, nothing presses
        // the line: the parts slide past it and the spool pays the drone's 3 m/s, the span at the payout tension; the known-wrong
        // 0-force hold (model 59's) carries the line at the parts' speed with nothing pressing it, and the span's tension climbs
        // past any strength. Rising to the crotch from 3 m below and turning there, its own tension presses it in: the faces carry
        // that press and hold the line by friction on it, the capstan's T_span = T_exit·e^(μk·θ) as the line slides through, and
        // the spool pays out what the span's new geometry takes (along the line a pressed part keeps 1.7's rules; printed, not
        // compared with the known-wrong).
        [TestCase(0.0)]
        [TestCase(3.0)]
        public void ALineInACrotchHoldsOnlyByItsPress(double drop)
        {
            Crotch r = InACrotch(drop, false), wrong = InACrotch(drop, true);
            TestContext.WriteLine($"drop {drop} m: the span up to {r.MostSpan:F4} N, settled at {r.Plateau:F4} N against the exit's {r.Exit:F4}, "
                + $"T_span/(T_exit·e^(μk·θ)) {r.Capstan:F4}; the faces' press {r.Press:F4} N; paid out {r.PaidOut:F4} m of 3; extra solves {r.Corrections}, "
                + $"wedges {r.Wedges}. The 0-force hold: the span up to {wrong.MostSpan:F3} N, paid out {wrong.PaidOut:F4} m, wedges {wrong.Wedges}");
            Assert.That(r.Wedges, Is.EqualTo(0));
            double span = 5, need = Math.Sqrt((span + 3) * (span + 3) + drop * drop) - Math.Sqrt(span * span + drop * drop);
            Assert.That(r.PaidOut, Is.EqualTo(need).Within(0.1), "the spool pays what the drone's 3 m of travel takes");
            Assert.That(r.Capstan, Is.EqualTo(1).Within(0.02), "held by friction on its press, the capstan's law");
            if (drop == 0)
            {
                Assert.That(r.Press, Is.LessThan(1e-3), "nothing presses the line");
                Assert.That(wrong.MostSpan, Is.GreaterThan(10 * Math.Max(r.MostSpan, 1)), "the known-wrong carries the line without a press");
            }
            else
            {
                Assert.That(r.Press, Is.GreaterThan(0.01), "its turn presses it into the crotch");
                Assert.That(r.Plateau, Is.GreaterThan(r.Exit), "held by friction on the press");
            }
        }

        // ---- energy ----

        sealed class Xorshift
        {
            ulong _s;
            public Xorshift(ulong seed) { _s = seed; }
            public double Next()
            {
                _s ^= _s << 13;
                _s ^= _s >> 7;
                _s ^= _s << 17;
                return (_s >> 11) * (1.0 / 9007199254740992.0);
            }
            public double In(double a, double b) => a + (b - a) * Next();
            public Double3 Unit()
            {
                double z = In(-1, 1), r = Math.Sqrt(1 - z * z);
                DetMath.SinCos(In(0, 2 * Math.PI), out double sin, out double cos);
                return new Double3(r * cos, r * sin, z);
            }
            /// <summary>10^x, x drawn between a and b.</summary>
            public double Power(double a, double b) => DetMath.Exp(In(a, b) * 2.302585092994046);
        }

        static CableContact RandomContact(Xorshift r, Double3 at, double mass)
        {
            Double3 normal = r.Unit();
            double k = r.Power(1, 5), mu = r.In(0, 0.6);
            return CableContact.On(at - normal * r.In(-0.003, 0.003), normal, default, k,
                r.Next() < 0.5 ? 0 : r.In(0, 2) * Math.Sqrt(k * mass), r.Next() < 0.3 ? 0 : r.Power(1, 4),
                mu, mu * r.In(0.5, 1), r.Next() < 0.5);
        }

        // fiber-tether: "Energy is never gained". 10 000 random chains (2 to 13 nodes, the fiber's or A-50's line with its
        // EA scaled 0.1–10×, segments stretched or slack, random velocities, fixed anchors, members on and off, two on one
        // node, capstan or not, insertion and merging on some), each stepped 40 times with nothing doing work on it: no
        // step's energy rises more than 1e-12 of its magnitude, no value is non-finite, no wedge.
        // p7d-tether 1.8's finding 2 (model 77): a taut 10 mm fiber segment swung about its anchored end at 1 m/s, as a drone's
        // part swings the line's last centimetres in a turn. Its true pull is the node's centripetal m·v²/ℓ (0.03 mN) and the
        // swing keeps its speed but for backward Euler's labelled damping (ω·dt = 0.1 a step: 16 % over the quarter turn). A step
        // that takes the segment's tangent at its start only (the known-wrong CableChain.LinearStep, model 74's) ends the
        // segment stretched by the turn it never saw, δ²/(2ℓ) with δ = v·dt: EA·δ²/(2ℓ²), 4.5 N on the table's EA. Here that
        // stretch is 650 times the swing's kinetic energy, so the check solves the step again on its majorizers, which stop the
        // swing dead (in a flight the drone's work on the line pays for it, and the cuts read it as tension). With the
        // segments' Newton solves each step's end tension is within NewtonTolerance of its model's: the swing reads its pull.
        [TestCase(false)]
        [TestCase(true)]
        public void ASwungSegmentReadsItsPullNotItsTurn(bool linearStep)
        {
            const double length = 0.01, speed = 1;
            var chain = new CableChain(4, FiberMass, FiberStiffness) { Gravity = default, LinearStep = linearStep };
            chain.Reset(new[] { new Double3(0, 0, 0), new Double3(length, 0, 0) }, new[] { 0.0, length }, 2);
            Anchor(chain, 0, 1e6);
            chain[1].Velocity = new Double3(0, 0, speed);
            double most = 0;
            int steps = (int)(0.5 * Math.PI * length / speed / Dt);
            for (int k = 0; k < steps; k++)
            {
                chain.Step(Dt);
                double t = chain.Tension(0);
                if (t > most) most = t;
            }
            double turn = FiberStiffness * (speed * Dt) * (speed * Dt) / (2 * length * length);
            double pull = chain[1].Mass * speed * speed / length, kept = chain[1].Velocity.Length();
            TestContext.WriteLine($"{(linearStep ? "the linear step (model 74)" : "Newton on the segments")}: the most end tension over {steps} steps "
                + $"{most:0.0000000} N against the centripetal pull {pull:0.0000000} N and the turn's stretch EA·δ²/(2ℓ²) {turn:0.000} N; the swing's speed "
                + $"{kept:0.000} m/s of {speed}; {chain.SafeSteps} safe steps, {chain.NewtonSolves} Newton solves, {chain.NewtonUnconverged} unconverged");
            if (linearStep)
            {
                Assert.That(chain.SafeSteps, Is.GreaterThan(0), "the turn's stretch is a breach the motion cannot pay");
                Assert.That(kept, Is.LessThan(0.1 * speed), "the safe solve stops the swing");
                Assert.That(chain.NewtonSolves, Is.Zero);
            }
            else
            {
                Assert.That(most, Is.LessThan(pull + CableChain.NewtonTolerance), "the swing reads its pull");
                Assert.That(kept, Is.GreaterThan(0.8 * speed), "the swing keeps its speed but for backward Euler's damping");
                Assert.That(chain.SafeSteps, Is.Zero);
                Assert.That(chain.NewtonUnconverged, Is.Zero);
            }
        }

        [Test]
        public void EnergyIsNeverGained()
        {
            var r = new Xorshift(0x9E3779B97F4A7C15UL);
            const int chains = 10000, steps = 40;
            double worst = double.NegativeInfinity, clipped = 0;
            long clips = 0, wedges = 0, slides = 0, splits = 0, merges = 0, wedge2 = 0, contactSteps = 0, corrections = 0, safe = 0;
            for (int c = 0; c < chains; c++)
            {
                bool fiber = r.Next() < 0.5;
                double mu = fiber ? FiberMass : A50Mass, ea = (fiber ? FiberStiffness : A50Stiffness) * r.Power(-1, 1);
                int n = 2 + (int)(r.Next() * 12);
                var x = new Double3[n];
                var s = new double[n];
                double h = r.In(0.05, 1);
                x[0] = new Double3(r.In(-5, 5), r.In(0, 10), r.In(-5, 5));
                for (int i = 1; i < n; i++)
                {
                    s[i] = s[i - 1] + h * r.In(0.5, 1.5);
                    double rest = s[i] - s[i - 1];
                    x[i] = x[i - 1] + r.Unit() * (rest * (r.Next() < 0.5 ? r.In(1, 1 + 2e-3) : r.In(0.6, 1)));
                }
                var chain = new CableChain(32, mu, ea) { Gravity = Down };
                chain.Reset(x, s, n);
                double speed = fiber ? 3 : 1;
                for (int i = 0; i < n; i++)
                {
                    chain[i].Velocity = r.Unit() * r.In(0, speed);
                    if (r.Next() < 0.2)
                    {
                        chain[i].AnchorStiffness = r.Power(1, 6);
                        chain[i].AnchorDamping = r.Next() < 0.5 ? 0 : r.In(0, 1) * Math.Sqrt(chain[i].AnchorStiffness * chain[i].Mass);
                        chain[i].AnchorTarget = chain[i].Position + r.Unit() * r.In(0, 0.01);
                    }
                    double roll = r.Next();
                    if (roll < 0.4) chain[i].Contact0 = RandomContact(r, chain[i].Position, chain[i].Mass);
                    if (roll < 0.1)
                    {
                        chain[i].Contact1 = RandomContact(r, chain[i].Position, chain[i].Mass);
                        wedge2++;
                    }
                }
                if (r.Next() < 0.3) chain.SetSpacing(h * r.In(0.5, 1.5), r.In(0, 2), r.In(1, 2), s[n - 1]);

                double e = chain.Energy(out double mag);
                for (int step = 0; step < steps; step++)
                {
                    chain.Step(Dt);
                    double next = chain.Energy(out double nextMag);
                    double rise = (next - e) / Math.Max(mag, nextMag);
                    worst = Math.Max(worst, rise);
                    Assert.That(double.IsNaN(next) || double.IsInfinity(next), Is.False, $"chain {c} step {step}: a non-finite energy");
                    Assert.That(rise, Is.LessThanOrEqualTo(CableChain.EnergyTolerance), $"chain {c} step {step}: the energy rose {rise:E3} of its magnitude " +
                        $"({e:E9} → {next:E9} J; the step's start {chain.EnergyAtStart:E9}, budget {chain.Budget:E9}, end {chain.EnergyAtEnd:E9}, " +
                        $"deficit {chain.Deficit:E3}, {chain.LastGuard}; slides {chain.Slides}, splits {chain.Splits}, merges {chain.Merges}, corrections {chain.Corrections})");
                    e = next;
                    mag = nextMag;
                    for (int i = 0; i < chain.Count; i++)
                        if (chain[i].Contact0.Engaged || chain[i].Contact1.Engaged) contactSteps++;
                }
                clips += chain.Clips;
                clipped += chain.ClippedEnergy;
                wedges += chain.Wedges;
                corrections += chain.Corrections;
                safe += chain.SafeSteps;
                slides += chain.Slides;
                splits += chain.Splits;
                merges += chain.Merges;
            }
            TestContext.WriteLine($"{chains} chains × {steps} steps: the worst rise {worst:E3} of the magnitude; {clips} clipped steps " +
                $"({100.0 * clips / (chains * steps):F3} %) taking back {clipped:E3} J in all; {corrections} corrections, {safe} safe steps " +
                $"({100.0 * safe / (chains * steps):F3} %); {wedges} wedges; {wedge2} nodes on two members, " +
                $"{contactSteps} node-steps on a member, {slides} slides, {splits} splits, {merges} merges");
            Assert.That(wedges, Is.EqualTo(0));
            Assert.That(slides, Is.GreaterThan(0));
            Assert.That(splits + merges, Is.GreaterThan(0));
            // The chains are drawn by DetMath alone, so Unity's Mono and .NET step the same ones: one count on both. (Drawn by
            // Math.Pow, Sin and Cos they differed in their last bits: 19,311 on Mono, 19,308 on .NET.)
            Assert.That(corrections, Is.EqualTo(19352), "the same corrections on every runtime");
        }

        // fiber-tether: "... and a forced breach is logged as TetherWedge". The check's verdicts on forced rises, and a
        // non-finite value in a chain: the step is undone, the line stopped, the wedge recorded with its node.
        [Test]
        public void AForcedBreachIsAWedge()
        {
            Assert.That(CableChain.Judge(1e-13, 0, 1, 1e-12), Is.EqualTo(CableGuard.Kept));
            Assert.That(CableChain.Judge(1e-6, 2e-6, 1, 1e-12), Is.EqualTo(CableGuard.Clipped));
            Assert.That(CableChain.Judge(1e-6, 0, 1, 1e-12), Is.EqualTo(CableGuard.Wedge), "a rise the linearisation cannot make");
            Assert.That(CableChain.Judge(1e-6, 2e-6, 1e-7, 1e-12), Is.EqualTo(CableGuard.Wedge), "more than the motion holds");
            Assert.That(CableChain.Judge(double.NaN, 1, 1, 1e-12), Is.EqualTo(CableGuard.Wedge));

            var chain = new CableChain(4, FiberMass, FiberStiffness) { Gravity = Down };
            chain.Reset(new[] { new Double3(0, 1, 0), new Double3(0.1, 1, 0), new Double3(0.2, 1, 0) }, new[] { 0.0, 0.1, 0.2 }, 3);
            Anchor(chain, 0, 1e4);
            for (int step = 0; step < 10; step++) chain.Step(Dt);
            Double3 at = chain[1].Position;
            chain[1].Force = new Double3(double.NaN, 0, 0);
            chain.Step(Dt);
            Assert.That(chain.Wedges, Is.EqualTo(1));
            Assert.That(chain.LastGuard, Is.EqualTo(CableGuard.Wedge));
            Assert.That(chain.LastWedge.NonFinite, Is.True);
            Assert.That(chain.LastWedge.Node, Is.GreaterThanOrEqualTo(0));
            Assert.That(chain.LastWedge.Step, Is.EqualTo(11));
            Assert.That(chain[1].Position.X, Is.EqualTo(at.X), "the step is undone");
            Assert.That(chain[1].Velocity.Length(), Is.EqualTo(0.0), "the line is stopped");
            chain[1].Force = default;
            chain.Step(Dt);
            Assert.That(chain.LastGuard, Is.Not.EqualTo(CableGuard.Wedge), "the line goes on");
        }

        // ---- stability at the design's ω·dt, and the known-wrong explicit step ----

        // A taut line: the fiber at half its proof tension in 0.1 m segments (ω·dt ≈ 36 axially), or A-50's span in
        // 0.5 m ones (≈ 9.6). Every node kicked at random: 5000 steps never gain energy and stay finite; the same chain
        // stepped explicitly (semi-implicit Euler, the drone's integrator) blows up.
        [TestCase("fiber")]
        [TestCase("A-50")]
        public void StableAtTheDesignsOmegaDt(string line)
        {
            bool fiber = line == "fiber";
            CableChain chain;
            double segment;
            if (fiber)
            {
                segment = 0.1;
                const int n = 101;
                double ea = FiberStiffness, tension = 0.5 * Table().Number("fiber.proof_force_n");
                var x = new Double3[n];
                var s = new double[n];
                for (int i = 0; i < n; i++)
                {
                    x[i] = new Double3(i * segment, 5, 0);
                    s[i] = i * segment / (1 + tension / ea);
                }
                chain = new CableChain(n, FiberMass, ea) { Gravity = Down };
                chain.Reset(x, s, n);
                Anchor(chain, 0, 100 * ea / segment);
                Anchor(chain, n - 1, 100 * ea / segment);
            }
            else
            {
                segment = 0.5;
                chain = TautSpan(A50Mass, A50Stiffness, 40, 0.8, segment).Chain;
            }
            double nodeMass = chain[1].Mass, k = chain.AxialStiffness / (chain[2].Material - chain[1].Material);
            double omegaDt = Math.Sqrt(k / nodeMass) * Dt;

            var r = new Xorshift(42);
            int count = chain.Count;
            var x0 = new Double3[count];
            var v0 = new Double3[count];
            var rest = new double[count];
            var mass = new double[count];
            for (int i = 1; i + 1 < count; i++) chain[i].Velocity = r.Unit() * (fiber ? 1 : 0.5);
            for (int i = 0; i < count; i++)
            {
                x0[i] = chain[i].Position;
                v0[i] = chain[i].Velocity;
                rest[i] = chain[i].Material;
                mass[i] = chain[i].Mass;
            }
            double e = chain.Energy(out double mag), first = e, worst = double.NegativeInfinity;
            for (int step = 0; step < 5000; step++)
            {
                chain.Step(Dt);
                double next = chain.Energy(out double nextMag);
                worst = Math.Max(worst, (next - e) / Math.Max(mag, nextMag));
                e = next;
                mag = nextMag;
            }

            // The known-wrong explicit step: v += dt·f/m, x += dt·v, the same springs, anchors and gravity.
            var xe = (Double3[])x0.Clone();
            var ve = (Double3[])v0.Clone();
            double kAnchor = chain[0].AnchorStiffness, eExplicit0 = ExplicitEnergy(xe, ve, rest, mass, chain.AxialStiffness, kAnchor, x0), eExplicit = eExplicit0;
            int blew = -1;
            for (int step = 0; step < 1000 && blew < 0; step++)
            {
                ExplicitStep(xe, ve, rest, mass, chain.AxialStiffness, kAnchor, x0);
                eExplicit = ExplicitEnergy(xe, ve, rest, mass, chain.AxialStiffness, kAnchor, x0);
                if (double.IsNaN(eExplicit) || double.IsInfinity(eExplicit) || eExplicit > 1e6 * Math.Abs(eExplicit0)) blew = step + 1;
            }
            TestContext.WriteLine($"{line}: {segment} m segments, ω·dt {omegaDt:F2} axially; implicit: energy {first:E4} → {e:E4} J over 5 s, " +
                $"worst rise {worst:E3} of the magnitude, clips {chain.Clips}, corrections {chain.Corrections}, safe steps {chain.SafeSteps}, wedges {chain.Wedges}; explicit: past 1e6× its energy " +
                $"or non-finite at step {blew}");
            Assert.That(omegaDt, Is.EqualTo(fiber ? 36 : 9.6).Within(fiber ? 1.0 : 0.3));
            Assert.That(worst, Is.LessThanOrEqualTo(CableChain.EnergyTolerance));
            Assert.That(double.IsNaN(e) || double.IsInfinity(e), Is.False);
            Assert.That(e, Is.LessThan(first));
            Assert.That(chain.Wedges, Is.EqualTo(0));
            Assert.That(blew, Is.GreaterThan(0).And.LessThanOrEqualTo(100), "the explicit step blows up");
        }

        static void ExplicitStep(Double3[] x, Double3[] v, double[] s, double[] m, double ea, double kAnchor, Double3[] anchors)
        {
            int n = x.Length;
            var f = new Double3[n];
            for (int i = 0; i < n; i++) f[i] = Down * m[i];
            f[0] = f[0] - (x[0] - anchors[0]) * kAnchor;
            f[n - 1] = f[n - 1] - (x[n - 1] - anchors[n - 1]) * kAnchor;
            for (int j = 0; j + 1 < n; j++)
            {
                Double3 d = x[j + 1] - x[j];
                double l = d.Length(), rest = s[j + 1] - s[j];
                if (l > rest)
                {
                    Double3 pull = d * (ea / rest * (l - rest) / l);
                    f[j] = f[j] + pull;
                    f[j + 1] = f[j + 1] - pull;
                }
            }
            for (int i = 0; i < n; i++)
            {
                v[i] = v[i] + f[i] * (Dt / m[i]);
                x[i] = x[i] + v[i] * Dt;
            }
        }

        static double ExplicitEnergy(Double3[] x, Double3[] v, double[] s, double[] m, double ea, double kAnchor, Double3[] anchors)
        {
            int n = x.Length;
            double e = 0;
            for (int i = 0; i < n; i++) e += 0.5 * m[i] * Double3.Dot(v[i], v[i]) - m[i] * Double3.Dot(Down, x[i]);
            Double3 a = x[0] - anchors[0], b = x[n - 1] - anchors[n - 1];
            e += 0.5 * kAnchor * (Double3.Dot(a, a) + Double3.Dot(b, b));
            for (int j = 0; j + 1 < n; j++)
            {
                double l = (x[j + 1] - x[j]).Length(), rest = s[j + 1] - s[j];
                if (l > rest) e += 0.5 * ea / rest * (l - rest) * (l - rest);
            }
            return e;
        }

        // ---- insertion and merging ----

        // A free fiber line of 20 nodes 0.5 m apart (a gentle zigzag at its rest lengths), drifting and turning with no
        // gravity, its spacing set to 0.1 m within 1 m of its last node growing by 1.5× a node beyond: it splits near that
        // end and merges far from it; its mass stays μ·L, its momentum stays put (no external force), its energy never
        // rises, and every segment ends within its target.
        [Test]
        public void InsertionAndMergingKeepMassAndMomentum()
        {
            double mu = FiberMass;
            const int n = 20;
            var x = new Double3[n];
            var s = new double[n];
            var r = new Xorshift(7);
            for (int i = 0; i < n; i++)
            {
                x[i] = new Double3(0.5 * i, i % 2 == 0 ? 0 : 0.01, 0);
                if (i > 0) s[i] = s[i - 1] + (x[i] - x[i - 1]).Length();
            }
            var chain = new CableChain(64, mu, FiberStiffness);
            chain.Reset(x, s, n);
            for (int i = 0; i < n; i++) chain[i].Velocity = new Double3(1, 2, 0) + new Double3(0, 0, 0.2 * (i - 9.5) / 9.5) + r.Unit() * 0.01;
            Double3 p0 = Momentum(chain), previous = p0;
            double length = s[n - 1], e = chain.Energy(out double mag), worst = double.NegativeInfinity, drift = 0;
            chain.SetSpacing(0.1, 1, 1.5, length);
            for (int step = 0; step < 500; step++)
            {
                chain.Step(Dt);
                double next = chain.Energy(out double nextMag);
                worst = Math.Max(worst, (next - e) / Math.Max(mag, nextMag));
                e = next;
                mag = nextMag;
                Double3 p = Momentum(chain);
                drift = Math.Max(drift, (p - previous).Length() / p0.Length());
                previous = p;
            }
            double total = 0, worstFit = 0;
            for (int i = 0; i < chain.Count; i++) total += chain[i].Mass;
            for (int j = 0; j + 1 < chain.Count; j++)
            {
                double a = chain[j].Material, b = chain[j + 1].Material, away = length - 0.5 * (a + b);
                double target = away <= 1 ? 0.1 : 0.1 + 0.5 * (away - 1);
                worstFit = Math.Max(worstFit, (b - a) / target);
            }
            TestContext.WriteLine($"{chain.Splits} splits, {chain.Merges} merges: {n} → {chain.Count} nodes; mass {total:E9} of μ·L {mu * length:E9}; " +
                $"momentum's worst change in a step {drift:E2} of it, {(Momentum(chain) - p0).Length() / p0.Length():E2} over 500; worst energy rise {worst:E3}; longest segment {worstFit:F3} of its target; clips {chain.Clips}");
            Assert.That(chain.Splits, Is.GreaterThan(0));
            Assert.That(chain.Merges, Is.GreaterThan(0));
            Assert.That(total, Is.EqualTo(mu * length).Within(1e-12).Percent);
            Assert.That(drift, Is.LessThanOrEqualTo(1e-13), "momentum kept to rounding each step");
            Assert.That((Momentum(chain) - p0).Length() / p0.Length(), Is.LessThanOrEqualTo(1e-10));
            Assert.That(worst, Is.LessThanOrEqualTo(CableChain.EnergyTolerance));
            Assert.That(worstFit, Is.LessThanOrEqualTo(1.0));
            Assert.That(chain[0].Material, Is.EqualTo(0.0));
            Assert.That(chain[chain.Count - 1].Material, Is.EqualTo(length));
        }

        // p7d-tether design 24 (R2): a contact node outranks a free one. A chain at the spacing law's room (8 nodes): GiveWay merges the
        // free node nearest its neighbours' chord, never a kept one (an end of a segment a member meets), one on a member, an anchored
        // one or one within the near spacing of the exit, mass and momentum kept; with no free node left the contact node takes the
        // contacts' own room (SplitContact), and past it is refused; SplitAt (model 105's) refuses once the law's room is spent.
        [Test]
        public void AFreeNodeGivesWayToAContactNode()
        {
            double mu = FiberMass;
            const int n = 8;
            var x = new Double3[n];
            var s = new double[n];
            for (int i = 0; i < n; i++) x[i] = new Double3(i, i == 2 ? 0.30 : i == 4 ? 0.05 : i == 5 ? 0.001 : 0, 0);
            for (int i = 1; i < n; i++) s[i] = s[i - 1] + (x[i] - x[i - 1]).Length();
            var chain = new CableChain(n, mu, FiberStiffness, 0, 2);
            chain.Reset(x, s, n);
            for (int i = 0; i < n; i++) chain[i].Velocity = new Double3(0.1 * i, 0.05, -0.02 * i);
            Anchor(chain, 0, 1e4);
            chain.SetSpacing(0.1, 1.5, 1.5, s[n - 1]); // nodes 6 and 7 within 1.5 m of line of the exit: near
            chain[3].Contact0 = CableContact.On(x[3], new Double3(0, 1, 0), default, 1e4, 0, 1e4, 0.5, 0.4, true); // on a member
            Double3 p0 = Momentum(chain);
            double m0 = 0;
            for (int i = 0; i < n; i++) m0 += chain[i].Mass;
            Assert.That(chain.SplitAt(1, 0.5), Is.False, "model 105's chain: the law's room spent, a contact node refused");
            var keep = new bool[n];
            keep[5] = true; // an end of a segment a member meets this step
            int first = chain.GiveWay(keep);
            int second = chain.GiveWay(keep);
            int third = chain.GiveWay(keep);
            double m1 = 0;
            for (int i = 0; i < chain.Count; i++) m1 += chain[i].Mass;
            TestContext.WriteLine($"gave way: node {first}, then {second}, then {third}; {chain.Count} nodes; mass {m1:E9} of {m0:E9}; momentum change {(Momentum(chain) - p0).Length():E2}");
            Assert.That(first, Is.EqualTo(4), "node 4, 5 cm off its chord: node 5 (1 mm) is kept, node 1 is 15 cm off, 2 30 cm, 3 on a member, 6 near");
            Assert.That(second, Is.EqualTo(1), "then node 1, not node 2");
            Assert.That(third, Is.EqualTo(1), "then node 2, now at index 1");
            Assert.That(chain.GiveWay(keep), Is.EqualTo(-1), "no free node left outside the near metre");
            Assert.That(m1, Is.EqualTo(m0).Within(1e-12).Percent);
            Assert.That((Momentum(chain) - p0).Length(), Is.LessThanOrEqualTo(1e-15));
            int splits = 0;
            while (chain.SplitContact(0, 0.5)) splits++;
            Assert.That(splits, Is.EqualTo(5), "5 nodes to the law's 8 and the contacts' own 2");
            Assert.That(chain.SplitAt(0, 0.5), Is.False, "model 105's split refuses past the law's room");
        }

        static Double3 Momentum(CableChain c)
        {
            Double3 p = default;
            for (int i = 0; i < c.Count; i++) p = p + c[i].Velocity * c[i].Mass;
            return p;
        }

        // ---- 0 B, the bits, the cost ----

        // A busy line: anchored at one end, swung by the other, over a capstan rod and a floor, splitting and merging.
        static CableChain Busy(bool linearStep = false)
        {
            const int n = 24;
            var x = new Double3[n];
            var s = new double[n];
            for (int i = 0; i < n; i++)
            {
                s[i] = 0.25 * i;
                x[i] = new Double3(0.25 * i, 1 + 0.05 * Math.Sin(i), 0.01 * i);
            }
            var chain = new CableChain(64, FiberMass, FiberStiffness) { Gravity = Down, LinearStep = linearStep };
            chain.Reset(x, s, n);
            Anchor(chain, 0, 1e4);
            chain[n - 1].AnchorStiffness = 1e3;
            chain[n - 1].AnchorDamping = 0.01;
            chain[8].Contact0 = CableContact.On(chain[8].Position + new Double3(0, -0.001, 0), new Double3(0, 1, 0), default, 1e3, 0.01, 1e3, 0.3, 0.25, true);
            chain[16].Contact0 = CableContact.On(new Double3(0, 0.8, 0), new Double3(0, 1, 0), default, 1e3, 0.01, 1e2, 0.5, 0.4, false);
            chain[16].Contact1 = CableContact.On(chain[16].Position + new Double3(0.02, 0, 0), new Double3(-1, 0, 0), default, 1e3, 0.01, 1e2, 0.5, 0.4, true);
            chain.SetSpacing(0.1, 0.5, 1.5, s[n - 1]);
            return chain;
        }

        static void Swing(CableChain chain, int step)
        {
            DetMath.SinCos(step * 0.004, out double sin, out double cos);
            int last = chain.Count - 1;
            chain[last].AnchorTarget = new Double3(5.75 + 0.5 * cos, 1.5 + 0.5 * sin, 0.3);
            chain[last].AnchorVelocity = new Double3(-0.002 * sin / Dt, 0.002 * cos / Dt, 0);
            for (int i = 0; i < chain.Count; i++) chain[i].Drag = Iso(0.001 * (1 + 0.1 * cos));
        }

        [Test]
        public void AStepAllocatesNothing()
        {
            CableChain chain = Busy();
            for (int step = 0; step < 500; step++)
            {
                Swing(chain, step);
                chain.Step(Dt);
            }
            long before = AllocProbe.Before();
            for (int step = 500; step < 3000; step++)
            {
                Swing(chain, step);
                chain.Step(Dt);
            }
            long bytes = AllocProbe.After(before);
            TestContext.WriteLine($"2500 steps of {chain.Count} nodes: {bytes} B; slides {chain.Slides}, splits {chain.Splits}, merges {chain.Merges}");
            Assert.That(bytes, Is.Zero, AllocProbe.Report());
            Assert.That(chain.Splits + chain.Merges, Is.GreaterThan(0));
        }

        // Determinism: the busy line's bits after 3000 steps, twice, and pinned (recorded on .NET 10; Unity's Mono must
        // give the same: a difference there is a determinism bug, never a reason to re-pin).
        [Test]
        public void TheSameStepsGiveTheSameBits()
        {
            ulong a = BusyHash(), b = BusyHash();
            TestContext.WriteLine($"the busy line after 3000 steps: 0x{a:X16}");
            Assert.That(b, Is.EqualTo(a));
            Assert.That(a, Is.EqualTo(PinnedBusy), "recorded on .NET 10");
            Assert.That(BusyHash(true), Is.EqualTo(Model74Busy), "the linear step: model 74's pin");
        }

        // 1.5's pin 0x5BCF01C10EFF9831; p7d-tether 1.7 re-recorded it: the busy line carries two capstan contacts, whose hold
        // now slips across the line by Coulomb (SettleContact; across the line's direction in the contact's tangent plane).
        // Audited: with that one rule reverted (a temporary edit: a capstan's hold never slips) the line is 1.5's pin bit for
        // bit and every chain test passes, so the members' new caller fields (Glide, Free, Kinematic off here), the split's
        // copied certificate and the line's tangent change no bit.
        // Model 77 re-recorded it (1.8's finding 2, the segments' Newton solves): audited, with the known-wrong linear step
        // (CableChain.LinearStep) the line is 1.7's pin bit for bit (Model74Busy, kept in the test), so the Newton solves are
        // the whole move.
        const ulong PinnedBusy = 0xBB18CFFF675734B9UL, Model74Busy = 0x112D5EE7424B4F52UL;

        static ulong BusyHash(bool linearStep = false)
        {
            CableChain chain = Busy(linearStep);
            for (int step = 0; step < 3000; step++)
            {
                Swing(chain, step);
                chain.Step(Dt);
            }
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < chain.Count; i++)
            {
                h = Fold(h, chain[i].Position.X);
                h = Fold(h, chain[i].Position.Y);
                h = Fold(h, chain[i].Position.Z);
                h = Fold(h, chain[i].Velocity.X);
                h = Fold(h, chain[i].Velocity.Y);
                h = Fold(h, chain[i].Velocity.Z);
                h = Fold(h, chain[i].Material);
            }
            h = Fold(h, chain.Count);
            h = Fold(h, chain.Slides);
            return h;
        }

        static ulong Fold(ulong h, double v)
        {
            long bits = BitConverter.DoubleToInt64Bits(v);
            for (int k = 0; k < 8; k++)
            {
                h ^= (byte)(bits >> (8 * k));
                h *= 1099511628211UL;
            }
            return h;
        }

        // The solve's cost a node (design 13: about 200 flops a node): a 32-node fiber span and a 120-node conductor,
        // printed for the as-built note; a figure counts only on AC (the laptop's iGPU fallback on battery).
        [Test]
        public void TheCostOfANode()
        {
            // Each size twice: the first runs while the JIT still compiles its tiers, the second is the figure.
            for (int run = 0; run < 4; run++)
            {
                int n = run % 2 == 0 ? 32 : 120;
                var x = new Double3[n];
                var s = new double[n];
                for (int i = 0; i < n; i++)
                {
                    s[i] = 0.5 * i;
                    x[i] = new Double3(0.5 * i, 10 - 0.001 * i * (n - 1 - i), 0);
                }
                var chain = new CableChain(n, n == 32 ? FiberMass : A50Mass, n == 32 ? FiberStiffness : A50Stiffness) { Gravity = Down };
                chain.Reset(x, s, n);
                Anchor(chain, 0, 1e6);
                Anchor(chain, n - 1, 1e6);
                for (int step = 0; step < 5000; step++) chain.Step(Dt);
                long corrections = chain.Corrections, safe = chain.SafeSteps, clips = chain.Clips;
                var watch = Stopwatch.StartNew();
                const int steps = 10000;
                for (int step = 0; step < steps; step++) chain.Step(Dt);
                watch.Stop();
                double perStep = watch.Elapsed.TotalMilliseconds * 1000 / steps;
#if DEBUG
                const string build = "Debug";
#else
                const string build = "Release";
#endif
                TestContext.WriteLine($"{n} nodes: {perStep:F2} µs a step, {perStep / n * 1000:F0} ns a node ({build}{(run < 2 ? ", the JIT still compiling" : "")}); over the timed steps " +
                    $"{chain.Corrections - corrections} corrections, {chain.SafeSteps - safe} safe steps, {chain.Clips - clips} clips");
            }
        }
    }
}
