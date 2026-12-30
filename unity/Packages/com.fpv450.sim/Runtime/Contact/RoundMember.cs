using System;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Contact
{
    /// <summary>What a latched pair reads on its member (RoundMember.Read).</summary>
    public enum MemberReading : byte
    {
        /// <summary>No round member there (a plane, a cylinder's cap or rim, a box under its face): the latched plane is its face.</summary>
        Face,

        /// <summary>The line along the latched normal meets the member: the depth is its exit.</summary>
        Along,

        /// <summary>The line misses the member: the part's core is beside it, off its side.</summary>
        Beside,
    }

    /// <summary>
    /// A latched pair on a round member (w9-village-physics 2.6d, ContactSpec.RollOff). A sphere, a capsule, a wire (a chain of
    /// capsules) and a cylinder's side have no face: their surface leaves the tangent plane at once, and a part whose give is more
    /// than the member is thick passes its axis while it presses (P1 keeps the side it came in by). Its depth is then the member's
    /// own along the latched normal n: the line c + s·n from the part's core point c nearest the member's core (the sphere's centre,
    /// the capsule's or cylinder's axis segment, the wire's nearest chain segment) meets the member grown by the part's radius r,
    /// the set within ρ = R + r of its core, over [s_in, s_out]; the depth is s_out (the part's give along n) and the contact point
    /// c + n·(s_out − r). Pressed straight in it is the plane's, ρ − h, through the axis and past it; with the core w across n,
    /// √(ρ² − w²) − h. A line that misses the set leaves the part beside the member: it rolled off its side.
    /// A cylinder's side pair has n square to the axis (beyond 1e-6 it is a cap's or rim's, a face), so the line keeps its axial
    /// place y: ρ is R + r for |y| ≤ H and R + √(r² − (|y| − H)²) over the rim's quarter circle to H + r (exact for that line).
    /// Only + − × ÷ √; no allocation.
    /// </summary>
    public static class RoundMember
    {
        /// <summary>A latched normal this far from square to a cylinder's axis is a cap's or a rim's (n·axis; rounding of a side's
        /// radial normal through the shape's frame is about 1e-16).</summary>
        public const double SideTolerance = 1e-6;

        /// <summary>
        /// The part with core a–b and radius r, latched with unit normal n on member g (chain: a wire's points, else empty): Along
        /// with its depth along n and the contact point, Beside with its clearance as a negative depth and the member's surface point
        /// nearest it, or Face (depth and point untouched) where the member has a face there.
        /// </summary>
        public static MemberReading Read(in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 a, Double3 b, double r, Double3 n,
            ref double depth, ref Double3 point)
        {
            switch (g.Kind)
            {
                case ShapeKind.Sphere:
                {
                    Double3 c = OnSegment(a, b, g.Center);
                    double rho = g.Radius + r, lo = double.PositiveInfinity, hi = double.NegativeInfinity;
                    Ball(c, n, g.Center, rho, ref lo, ref hi);
                    return Result(c, n, r, lo, hi, g.Center, g.Radius, ref depth, ref point);
                }
                case ShapeKind.Capsule:
                {
                    Double3 p0 = g.Center - g.AxisY * g.HalfLength, p1 = g.Center + g.AxisY * g.HalfLength;
                    Closest(a, b, p0, p1, out Double3 c, out Double3 m);
                    double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
                    Rod(c, n, p0, p1, g.Radius + r, ref lo, ref hi);
                    return Result(c, n, r, lo, hi, m, g.Radius, ref depth, ref point);
                }
                case ShapeKind.Wire:
                {
                    if (chain.Length < 2) return MemberReading.Face;
                    // The chain segment nearest the part's core, and its neighbours (a segment is far longer than ρ, so the line's
                    // exit lies on these three).
                    int near = 0;
                    double best = double.PositiveInfinity;
                    Double3 c = a, m = chain[0];
                    for (int i = 0; i + 1 < chain.Length; i++)
                    {
                        Closest(a, b, chain[i], chain[i + 1], out Double3 ci, out Double3 mi);
                        Double3 d = ci - mi;
                        double dd = Double3.Dot(d, d);
                        if (!(dd < best)) continue;
                        best = dd;
                        near = i;
                        c = ci;
                        m = mi;
                    }
                    double lo = double.PositiveInfinity, hi = double.NegativeInfinity, rho = g.Radius + r;
                    int from = near > 0 ? near - 1 : 0, to = near + 2 < chain.Length - 1 ? near + 2 : chain.Length - 1;
                    for (int i = from; i < to; i++) Rod(c, n, chain[i], chain[i + 1], rho, ref lo, ref hi);
                    return Result(c, n, r, lo, hi, m, g.Radius, ref depth, ref point);
                }
                case ShapeKind.Cylinder:
                {
                    Double3 u = g.AxisY;
                    double nu = Double3.Dot(n, u);
                    if (nu > SideTolerance || nu < -SideTolerance) return MemberReading.Face;
                    Double3 p0 = g.Center - u * g.HalfLength, p1 = g.Center + u * g.HalfLength;
                    Closest(a, b, p0, p1, out Double3 c, out Double3 m);
                    double y = Double3.Dot(c - g.Center, u), over = (y < 0 ? -y : y) - g.HalfLength;
                    double rim = over > 0 ? r * r - over * over : r * r;
                    Double3 off = c - g.Center - u * y;
                    if (rim >= 0)
                    {
                        // The cross-section at y: a disc about the axis, n in its plane.
                        double rho = g.Radius + DetMath.Sqrt(rim);
                        double hb = Double3.Dot(n, off), disc = hb * hb - (Double3.Dot(off, off) - rho * rho);
                        if (disc >= 0)
                        {
                            double root = DetMath.Sqrt(disc);
                            return Result(c, n, r, -hb - root, -hb + root, m, g.Radius, ref depth, ref point);
                        }
                    }
                    // Beside: c's clearance from the cylinder itself (its radial and axial excess), less r.
                    double radial = off.Length(), across = radial - g.Radius, outR = across > 0 ? across : 0, outY = over > 0 ? over : 0;
                    depth = r - DetMath.Sqrt(outR * outR + outY * outY);
                    Double3 side = radial > 0 ? off * (1 / radial) : default;
                    double yOn = y > g.HalfLength ? g.HalfLength : y < -g.HalfLength ? -g.HalfLength : y;
                    point = g.Center + u * yOn + side * (radial < g.Radius ? radial : g.Radius);
                    return MemberReading.Beside;
                }
                default:
                    return MemberReading.Face;
            }
        }

        /// <summary>
        /// A part's core point c (radius r), latched with unit normal n on box g (w27-pilot-flight 1.13, ContactSpec.FaceLatch). While
        /// the line c + s·n meets the box and n is a face's, the part lies under that face: Face, the latched plane's reading
        /// untouched. Past the face's edge the box meets the part by its edges and corners, round members of radius 0: the box
        /// grown by r is its three slabs, each r thicker along one axis, its twelve edges' capsules of radius r and their end
        /// balls, and the line's exit from their union is the depth (Along: √(r² − e²) − h for a core e past an edge and h over the
        /// face's plane, the plane's r − h at the edge, and what is left under the plane, −h, where the part drops off it at e = r).
        /// With exit (ContactSpec.ExitDepth) the same exit is the depth under the box on an edge's normal too: its plane touches
        /// the box at that edge alone and runs on over the faces beside it. A line that misses the grown box leaves the part
        /// beside it (Beside), clear of it by its distance to the box less r. Only + − × ÷ √; no allocation.
        /// </summary>
        public static MemberReading Box(in ShapeGeometry g, Double3 c, double r, Double3 n, bool exit, ref double depth, ref Double3 point)
        {
            Double3 d = c - g.Center, h = g.HalfExtents;
            var x = new Double3(Double3.Dot(d, g.AxisX), Double3.Dot(d, g.AxisY), Double3.Dot(d, g.AxisZ));
            Double3 m = InBox(g, n);
            double lo = double.PositiveInfinity, hi = double.NegativeInfinity;
            Block(x, m, h.X, h.Y, h.Z, ref lo, ref hi);
            if (hi >= lo && !(exit && OnEdge(m))) return MemberReading.Face;
            Block(x, m, h.X + r, h.Y, h.Z, ref lo, ref hi);
            Block(x, m, h.X, h.Y + r, h.Z, ref lo, ref hi);
            Block(x, m, h.X, h.Y, h.Z + r, ref lo, ref hi);
            for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                {
                    Rod(x, m, new Double3(-h.X, a * h.Y, b * h.Z), new Double3(h.X, a * h.Y, b * h.Z), r, ref lo, ref hi);
                    Rod(x, m, new Double3(a * h.X, -h.Y, b * h.Z), new Double3(a * h.X, h.Y, b * h.Z), r, ref lo, ref hi);
                    Rod(x, m, new Double3(a * h.X, b * h.Y, -h.Z), new Double3(a * h.X, b * h.Y, h.Z), r, ref lo, ref hi);
                }
            // The box's point nearest c: the member's core point, of radius 0.
            double qx = x.X < -h.X ? -h.X : x.X > h.X ? h.X : x.X, qy = x.Y < -h.Y ? -h.Y : x.Y > h.Y ? h.Y : x.Y, qz = x.Z < -h.Z ? -h.Z : x.Z > h.Z ? h.Z : x.Z;
            return Result(c, n, r, lo, hi, g.Center + g.AxisX * qx + g.AxisY * qy + g.AxisZ * qz, 0, ref depth, ref point);
        }

        /// <summary>
        /// The point of core a–b that leaves box g last along unit normal n (w27-pilot-flight 1.13, docs/reviews/w27-contacts.md
        /// section 2.3): t in [0, 1] from a, among the core points x(t) whose line along n meets the box, the one of the greatest
        /// s with x(t) + s·n in it; the first of two within tie (m) of each other. On a face's normal that is the core's lowest
        /// point under the face, on an edge's the point over the edge. False when no core point's line meets the box: the part has
        /// left the face it was latched on. In the box's frame |x_k + t·d_k + s·m_k| ≤ h_k on each axis: an axis n is square to
        /// bounds t alone, each two others bound it by their spans of s meeting, and the exit, the least of the axes' far ends,
        /// is concave in t: greatest at an end of t's span or where two axes' far ends meet. Only + − × ÷; no allocation.
        /// </summary>
        public static bool Exit(in ShapeGeometry g, Double3 a, Double3 b, Double3 n, double tie, out double t)
        {
            Double3 from = a - g.Center, along = b - a, h = g.HalfExtents, m = InBox(g, n);
            var x = new Double3(Double3.Dot(from, g.AxisX), Double3.Dot(from, g.AxisY), Double3.Dot(from, g.AxisZ));
            var d = new Double3(Double3.Dot(along, g.AxisX), Double3.Dot(along, g.AxisY), Double3.Dot(along, g.AxisZ));
            double t0 = 0, t1 = 1;
            t = 0;
            Span(x.X, d.X, m.X, h.X, out Axis ax);
            Span(x.Y, d.Y, m.Y, h.Y, out Axis ay);
            Span(x.Z, d.Z, m.Z, h.Z, out Axis az);
            bool fits = (m.X != 0 || Cut(d.X, h.X - x.X, ref t0, ref t1) && Cut(-d.X, h.X + x.X, ref t0, ref t1))
                && (m.Y != 0 || Cut(d.Y, h.Y - x.Y, ref t0, ref t1) && Cut(-d.Y, h.Y + x.Y, ref t0, ref t1))
                && (m.Z != 0 || Cut(d.Z, h.Z - x.Z, ref t0, ref t1) && Cut(-d.Z, h.Z + x.Z, ref t0, ref t1))
                && Meet(ax, ay, ref t0, ref t1) && Meet(ax, az, ref t0, ref t1) && Meet(ay, az, ref t0, ref t1);
            if (!fits) return false;
            t = t0;
            double best = Least(ax, ay, az, t0) + tie;
            Later(ax, ay, az, t1, t0, t1, tie, ref t, ref best);
            Later(ax, ay, az, (ay.Hi - ax.Hi) / (ax.Rate - ay.Rate), t0, t1, tie, ref t, ref best);
            Later(ax, ay, az, (az.Hi - ax.Hi) / (ax.Rate - az.Rate), t0, t1, tie, ref t, ref best);
            Later(ax, ay, az, (az.Hi - ay.Hi) / (ay.Rate - az.Rate), t0, t1, tie, ref t, ref best);
            return true;
        }

        // An axis's span of s at t, [Lo + t·Rate, Hi + t·Rate]; all s where n is square to it.
        struct Axis
        {
            public double Lo, Hi, Rate;
        }

        // n in box g's frame, a component within SideTolerance of 0 taken as 0: the rounding of a face's normal through the box's
        // axes (about 1e-16) is no slope.
        static Double3 InBox(in ShapeGeometry g, Double3 n) => new Double3(Flat(Double3.Dot(n, g.AxisX)), Flat(Double3.Dot(n, g.AxisY)), Flat(Double3.Dot(n, g.AxisZ)));

        static double Flat(double v) => v <= SideTolerance && v >= -SideTolerance ? 0 : v;

        // An edge's or a corner's normal, not a face's.
        static bool OnEdge(Double3 m) => (m.X != 0 ? 1 : 0) + (m.Y != 0 ? 1 : 0) + (m.Z != 0 ? 1 : 0) > 1;

        // For |q + t·v + s·w| ≤ h.
        static void Span(double q, double v, double w, double h, out Axis a)
        {
            if (w == 0)
            {
                a.Lo = double.NegativeInfinity;
                a.Hi = double.PositiveInfinity;
                a.Rate = 0;
                return;
            }
            a.Rate = -v / w;
            a.Lo = (-(w > 0 ? h : -h) - q) / w;
            a.Hi = ((w > 0 ? h : -h) - q) / w;
        }

        // Two axes' spans of s meet: each begins before the other ends.
        static bool Meet(in Axis a, in Axis b, ref double t0, ref double t1) =>
            Cut(a.Rate - b.Rate, b.Hi - a.Lo, ref t0, ref t1) && Cut(b.Rate - a.Rate, a.Hi - b.Lo, ref t0, ref t1);

        // The line's exit at t: the least of the axes' far ends.
        static double Least(in Axis a, in Axis b, in Axis c, double t) =>
            DetMath.Min(a.Hi + t * a.Rate, DetMath.Min(b.Hi + t * b.Rate, c.Hi + t * c.Rate));

        // The core point at, within the span, taken when it leaves later than the best so far (by more than tie).
        static void Later(in Axis a, in Axis b, in Axis c, double at, double t0, double t1, double tie, ref double t, ref double best)
        {
            if (!(at >= t0 && at <= t1)) return; // NaN and ∞ too: no such meeting
            double s = Least(a, b, c, at);
            if (!(s > best)) return;
            t = at;
            best = s + tie;
        }

        // t·c ≤ r cut into [t0, t1]; false when nothing is left.
        static bool Cut(double c, double r, ref double t0, ref double t1)
        {
            if (c == 0) return r >= 0;
            double at = r / c;
            if (c > 0)
            {
                if (at < t1) t1 = at;
            }
            else if (at > t0) t0 = at;
            return t1 >= t0;
        }

        // The line x + s·m against the block of half extents hx, hy, hz about the origin (the slabs' method): its span joined to [lo, hi].
        static void Block(Double3 x, Double3 m, double hx, double hy, double hz, ref double lo, ref double hi)
        {
            double s0 = double.NegativeInfinity, s1 = double.PositiveInfinity;
            if (Slab(x.X, m.X, hx, ref s0, ref s1) && Slab(x.Y, m.Y, hy, ref s0, ref s1) && Slab(x.Z, m.Z, hz, ref s0, ref s1)) Join(s0, s1, ref lo, ref hi);
        }

        // The line's span within |q + s·v| ≤ h, cut into [s0, s1]; false when nothing is left.
        static bool Slab(double q, double v, double h, ref double s0, ref double s1)
        {
            if (v == 0) return q >= -h && q <= h;
            double a = (-h - q) / v, b = (h - q) / v;
            if (a > b)
            {
                double t = a;
                a = b;
                b = t;
            }
            if (a > s0) s0 = a;
            if (b < s1) s1 = b;
            return s1 >= s0;
        }

        // The line's exit, or beside the member: its clearance from the core point m (radius R) as a negative depth.
        static MemberReading Result(Double3 c, Double3 n, double r, double lo, double hi, Double3 m, double radius, ref double depth, ref Double3 point)
        {
            if (hi >= lo)
            {
                depth = hi;
                point = c + n * (hi - r);
                return MemberReading.Along;
            }
            Double3 d = c - m;
            double length = d.Length();
            depth = radius + r - length;
            point = length > 0 ? m + d * (radius / length) : m;
            return MemberReading.Beside;
        }

        // The line c + s·n against the ball of radius rho about o: its span joined to [lo, hi].
        static void Ball(Double3 c, Double3 n, Double3 o, double rho, ref double lo, ref double hi)
        {
            Double3 m = c - o;
            double hb = Double3.Dot(n, m), disc = hb * hb - (Double3.Dot(m, m) - rho * rho);
            if (!(disc >= 0)) return;
            double root = DetMath.Sqrt(disc);
            Join(-hb - root, -hb + root, ref lo, ref hi);
        }

        // The line c + s·n against the capsule of radius rho about p0–p1 (convex: its span is the join of the round body's and
        // the end balls').
        static void Rod(Double3 c, Double3 n, Double3 p0, Double3 p1, double rho, ref double lo, ref double hi)
        {
            Ball(c, n, p0, rho, ref lo, ref hi);
            Ball(c, n, p1, rho, ref lo, ref hi);
            Double3 d = p1 - p0;
            double dd = Double3.Dot(d, d);
            if (!(dd > 0)) return;
            Double3 m = c - p0;
            double nd = Double3.Dot(n, d), md = Double3.Dot(m, d);
            Double3 nPerp = n - d * (nd / dd), mPerp = m - d * (md / dd);
            double qa = Double3.Dot(nPerp, nPerp), hb = Double3.Dot(nPerp, mPerp), qc = Double3.Dot(mPerp, mPerp) - rho * rho;
            double s0, s1;
            if (qa > 0)
            {
                double disc = hb * hb - qa * qc;
                if (!(disc >= 0)) return;
                double root = DetMath.Sqrt(disc);
                s0 = (-hb - root) / qa;
                s1 = (-hb + root) / qa;
            }
            else
            {
                if (!(qc <= 0)) return; // along the axis, outside the round body
                s0 = double.NegativeInfinity;
                s1 = double.PositiveInfinity;
            }
            // Within the segment's span along its axis: 0 ≤ (m + s·n)·d ≤ |d|².
            if (nd != 0)
            {
                double t0 = -md / nd, t1 = (dd - md) / nd;
                if (t0 > t1)
                {
                    double t = t0;
                    t0 = t1;
                    t1 = t;
                }
                if (t0 > s0) s0 = t0;
                if (t1 < s1) s1 = t1;
            }
            else if (md < 0 || md > dd) return;
            if (s1 >= s0) Join(s0, s1, ref lo, ref hi);
        }

        static void Join(double s0, double s1, ref double lo, ref double hi)
        {
            if (s0 < lo) lo = s0;
            if (s1 > hi) hi = s1;
        }

        static Double3 OnSegment(Double3 a, Double3 b, Double3 x)
        {
            Double3 d = b - a;
            double dd = Double3.Dot(d, d);
            if (!(dd > 0)) return a;
            double t = Double3.Dot(x - a, d) / dd;
            return a + d * (t < 0 ? 0 : t > 1 ? 1 : t);
        }

        // The closest points of segments a–b (the part's core: c) and p–q (the member's: m) (Ericson, Real-Time Collision
        // Detection, 5.1.9; a parallel pair takes a's end).
        static void Closest(Double3 a, Double3 b, Double3 p, Double3 q, out Double3 c, out Double3 m)
        {
            Double3 d1 = b - a, d2 = q - p, w = a - p;
            double e1 = Double3.Dot(d1, d1), e2 = Double3.Dot(d2, d2), f = Double3.Dot(d2, w);
            double s, t;
            if (!(e1 > 0) && !(e2 > 0))
            {
                s = t = 0;
            }
            else if (!(e1 > 0))
            {
                s = 0;
                t = Clamp(f / e2);
            }
            else
            {
                double k = Double3.Dot(d1, w);
                if (!(e2 > 0))
                {
                    t = 0;
                    s = Clamp(-k / e1);
                }
                else
                {
                    double bb = Double3.Dot(d1, d2), den = e1 * e2 - bb * bb;
                    s = den > 0 ? Clamp((bb * f - k * e2) / den) : 0;
                    t = (bb * s + f) / e2;
                    if (t < 0)
                    {
                        t = 0;
                        s = Clamp(-k / e1);
                    }
                    else if (t > 1)
                    {
                        t = 1;
                        s = Clamp((bb - k) / e1);
                    }
                }
            }
            c = a + d1 * s;
            m = p + d2 * t;
        }

        static double Clamp(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }
}
