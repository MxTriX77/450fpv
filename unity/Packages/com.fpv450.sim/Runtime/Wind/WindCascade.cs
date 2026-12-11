using System;
using Fpv450.Sim.Flight;

namespace Fpv450.Sim.Wind
{
    /// <summary>
    /// The gusts' intermittency (w27-gusts design 2, w27-pilot-flight 1.5; the pilot's P53 and P31): a lognormal multiplicative
    /// cascade on WindField's open modes (Kolmogorov 1962's refined similarity), their variance kept.
    /// - **The octaves.** Nodes k_i = k_0·2^i, i = 0 to Steps, from k_0 = c/L_top: the root of the field's largest scale (the
    ///   horizontal one at the profile's top), c = WindPreset.CascadeRootOverScale (von Kármán's energy peak, derived). Each open
    ///   mode belongs to its nearest node, n = round(log2(|κ|/k_0)): a discrete cascade, an octave's modes sharing their
    ///   multiplier.
    /// - **The steps.** Step i (node i to i + 1) carries a positive multiplier field m_i(x) = exp(s·g_i(x) − S(1)). g_i is a
    ///   unit-variance sum of N = CascadeWaves plane waves at its parent octave's scale: |q| log-uniform in [k_0·2^(i−1), k_0·2^i),
    ///   the direction uniform on the sphere, the phase uniform (wind.cascade's draws 4·(i·N + n) to + 3, counter-based), frozen
    ///   and drifting with the field's own modes: the same drift X(t) for every point, never a height's own (design 1's
    ///   measurement: a per-point drift shears the field apart within a minute). s² = (μ/9)·ln 2: K62's lognormal dissipation
    ///   (ln ε_r of variance μ·ln(L/r)) on the velocity's ε^(1/3), a step an octave. S(c) = (N/2)·ln I₀(2·s·a·√c), a = √(2/N),
    ///   is the exact normalisation for N plane waves, so ⟨m²⟩ = 1.
    /// - **The root is the point's own.** Each component starts its cascade at its own scale at the point (WindField's table
    ///   row: HorizontalScaleAt or VerticalScaleAt), k_r = c/L, at o_r = log2(L_top/L) = j + f on the octaves. The step the
    ///   root lies in counts its part beyond the root, R = exp(s·√(1 − f)·g_j − S(1 − f)), each whole step after it its m_i: a
    ///   mode at node n > j takes R·Π_{j&lt;i&lt;n} m_i, a mode at or above the root 1 (the energy-containing eddies stay
    ///   Gaussian). So ⟨M²⟩ = 1 for every mode at every height, and M is continuous in the height (f → 1 takes R to 1).
    /// - **What it gives.** ln M at D octaves below the root has the variance s²·D, so an increment over r takes the flatness
    ///   3·(L/r)^(4μ/9) (Kolmogorov 1962; Anselmet et al. 1984). Bounded: |g_i| ≤ a·N, so M ≤ e^(s·a·N·D).
    /// A pure function of the point and the drift, as the field: the nodes go on the caller's stack, zero allocations after
    /// the constructor, DetMath only.
    /// </summary>
    public sealed class WindCascade
    {
        const double Ln2 = 0.6931471805599453;
        const double TwoPi = 6.283185307179586;

        /// <summary>The steps (nodes 0 to Steps) and each step's plane waves.</summary>
        public readonly int Steps, Waves;

        /// <summary>s, a step's σ of ln m (√(μ·ln 2/9)); a, a plane wave's amplitude in g (√(2/N)).</summary>
        public readonly double Sigma, Amplitude;

        // The steps' plane waves (step i's at i·N to i·N + N − 1): wave vectors (rad/m), phases, each step's phase offset
        // ψ − q·X(t) (Begin's).
        readonly Double3[] _q;
        readonly double[] _psi, _offset;

        // Each open mode's node; the whole step's normalisation S(1); octaves a table row; the row at k_0's scale.
        readonly int[] _node;
        readonly double _shift, _rowOctaves, _topRow;

        /// <summary>The cascade over the open modes' wave vectors (rad/m) for μ = exponent, N = waves and the root c = rootOverScale;
        /// L_top (m) is the scale at table row topRow, and a row is rowOctaves octaves of scale (WindField's bands' log step over
        /// ln 2).</summary>
        internal WindCascade(in SeedStream stream, Double3[] modes, double exponent, int waves, double rootOverScale, double topScale,
            double topRow, double rowOctaves)
        {
            Waves = waves;
            Sigma = DetMath.Sqrt(exponent * Ln2 / 9);
            Amplitude = DetMath.Sqrt(2.0 / waves);
            _rowOctaves = rowOctaves;
            _topRow = topRow;
            double k0 = rootOverScale / topScale;
            _node = new int[modes.Length];
            int last = 1;
            for (int m = 0; m < modes.Length; m++)
            {
                double octaves = DetMath.Log(modes[m].Length() / k0) / Ln2;
                int n = octaves > 0 ? (int)DetMath.Round(octaves) : 0;
                _node[m] = n;
                if (n > last) last = n;
            }
            Steps = last;
            _q = new Double3[Steps * waves];
            _psi = new double[_q.Length];
            _offset = new double[_q.Length];
            for (int i = 0; i < Steps; i++)
                for (int w = 0; w < waves; w++)
                {
                    int at = i * waves + w;
                    ulong d = (ulong)at * 4;
                    double k = k0 * DetMath.Exp(Ln2 * (i - 1 + WindField.Unit(stream, d)));
                    double z = 2 * WindField.Unit(stream, d + 1) - 1, r = DetMath.Sqrt(1 - z * z);
                    DetMath.SinCos(TwoPi * WindField.Unit(stream, d + 2), out double sin, out double cos);
                    _q[at] = new Double3(r * cos, z, r * sin) * k;
                    _psi[at] = TwoPi * WindField.Unit(stream, d + 3);
                }
            _shift = Shift(1);
        }

        /// <summary>Each open mode's node, 0 to Steps.</summary>
        internal int[] Node => _node;

        /// <summary>The step's phase offsets for the field's drift (world m), as WindField.Begin's for its modes.</summary>
        internal void Begin(in Double3 drift)
        {
            for (int n = 0; n < _q.Length; n++)
                _offset[n] = _psi[n] - (_q[n].X * drift.X + _q[n].Z * drift.Z);
        }

        /// <summary>
        /// Each node's multiplier at a point (world m) for the horizontal amplitudes, whose scale sits at table row rowH, into h,
        /// and for the vertical ones at rowV, into v (Steps + 1 each): 1 at and above the root's node. The steps' phases are the
        /// step's offsets (framed: WindField's step frame) or the given drift's (the plants').
        /// </summary>
        internal void Nodes(in Double3 p, double rowH, double rowV, bool framed, in Double3 drift, Span<double> h, Span<double> v)
        {
            double oh = Place(rowH), ov = Place(rowV);
            int jh = Below(oh), jv = Below(ov), lo = jh < jv ? jh : jv;
            Span<double> g = stackalloc double[Steps];
            Span<double> m = stackalloc double[Steps];
            for (int i = lo; i < Steps; i++) g[i] = Field(i, p, framed, drift);
            for (int i = lo + 1; i < Steps; i++) m[i] = DetMath.Exp(Sigma * g[i] - _shift);
            Fill(h, jh, oh - jh, g, m);
            Fill(v, jv, ov - jv, g, m);
        }

        /// <summary>A table row's root on the octaves, log2(L_top/L): 0 at the top's scale, more for a smaller scale.</summary>
        internal double Place(double row) => DetMath.Max(0, (_topRow - row) * _rowOctaves);

        int Below(double place) => place < Steps ? (int)place : Steps;

        // The nodes from a root at j + f: 1 to j, then R and each whole step's m after it.
        void Fill(Span<double> e, int j, double f, Span<double> g, Span<double> m)
        {
            for (int n = 0; n <= j; n++) e[n] = 1;
            if (j >= Steps) return;
            double c = 1 - f, value = DetMath.Exp(Sigma * DetMath.Sqrt(c) * g[j] - Shift(c));
            e[j + 1] = value;
            for (int i = j + 1; i < Steps; i++)
            {
                value *= m[i];
                e[i + 1] = value;
            }
        }

        // g_i at a point: a·Σ cos(q·p + ψ − q·X).
        double Field(int i, in Double3 p, bool framed, in Double3 drift)
        {
            double sum = 0;
            for (int n = i * Waves, end = n + Waves; n < end; n++)
            {
                Double3 q = _q[n];
                double phase = framed ? _offset[n] : _psi[n] - (q.X * drift.X + q.Z * drift.Z);
                sum += DetMath.Cos(q.X * p.X + q.Y * p.Y + q.Z * p.Z + phase);
            }
            return Amplitude * sum;
        }

        /// <summary>S(c) = (N/2)·ln I₀(2·s·a·√c): ln⟨e^(2·s·√c·g)⟩ over 2, so exp(s·√c·g − S(c)) has a unit mean square. I₀ by its
        /// series in y = (s·a)²·c to y⁵ (y ≤ 0.02 for μ ≤ 0.5 and N ≥ 4, the next term below 1e-16).</summary>
        public double Shift(double c)
        {
            double y = Sigma * Sigma * Amplitude * Amplitude * c;
            double i0 = 1 + y * (1 + y * (0.25 + y * (1.0 / 36 + y * (1.0 / 576 + y * (1.0 / 14400)))));
            return 0.5 * Waves * DetMath.Log(i0);
        }

        /// <summary>The largest multiplier of mode m's amplitude for a root at `place` or deeper (|g| ≤ a·N): e^(s·a·N·D), D its
        /// node's octaves past the root's floor.</summary>
        internal double Most(int m, double place)
        {
            int depth = _node[m] - Below(place);
            return depth > 0 ? DetMath.Exp(Sigma * Amplitude * Waves * depth) : 1;
        }

        // ---- the drawn side's port (PlantAir.CascadeWaves) ----

        /// <summary>The steps' plane waves (Steps·Waves, step-major): wave vector (rad/m) and phase (rad).</summary>
        internal void Table(PlantMode[] into)
        {
            for (int n = 0; n < _q.Length; n++) into[n] = new PlantMode { Wave = _q[n], Phase = _psi[n], Scale = 1 };
        }
    }
}
