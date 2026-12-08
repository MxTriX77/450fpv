// DetMath: the one home of the sim core's deterministic math rules.
//
// Determinism (PLT-04, W-13, docs/knowledge.md section 6.10)
// - The sim core computes in double precision with the correctly rounded IEEE 754
//   basic operations only: + - * / and sqrt. They give the same bits on every x64
//   machine and runtime (CoreCLR in the .NET tools, Mono and IL2CPP in Unity).
// - System.Math is called only inside this class.
//   - Its transcendental functions (Sin, Cos, Tan, Asin, Acos, Atan, Atan2, Exp,
//     Log, Log10, Pow, Cbrt, the hyperbolics) are not correctly rounded and differ
//     between runtimes and C libraries. DetMath provides them as polynomial or
//     rational approximations built from the basic operations (ported from the
//     first attempt in phase 3).
//   - Min and Max have differed between .NET runtimes on signed zero, so they come
//     through DetMath too once needed.
//   - Floor, Ceiling and Round to an integer are exact IEEE 754 operations, so
//     DetMath passes them through; the sim core calls them here, never System.Math.
// - No MathF, no Math.FusedMultiplyAdd, no System.Numerics vectors and no hardware
//   intrinsics: they fuse a*b+c into one rounding, change the precision or depend
//   on the CPU. An FMA is never implied; if one is ever wanted it is explicit here.
// - The headless replay (phase 6) is the test that these rules hold.
//
// Frames and units (D-019)
// - SI units throughout: metres, kilograms, seconds, newtons, radians.
// - World frame = Unity's: +X east, +Y up, +Z north. It is left-handed.
// - Body frame = Unity's: +x right, +y up, +z forward; origin at the arm-plane centre.
// - Cross product: the usual component formula, the same as Unity's Vector3.Cross:
//       a x b = (ay*bz - az*by, az*bx - ax*bz, ax*by - ay*bx)
//   so X x Y = Z (east x up = north). In this left-handed frame its direction
//   follows the left-hand rule, and so do rotations: a positive angle about an axis
//   turns clockwise when seen from the axis tip looking back at the origin. Hence a
//   positive rotation about +Y turns north towards east (the compass heading grows),
//   about body +x it puts the nose down, and about body +z it lifts the right side.
//   omega x r, r x F and quaternion products all use this one convention; nothing in
//   the core is right-handed.
// - Attitude (Quat): the unit quaternion that takes body vectors to world vectors,
//   v_world = q v_body q*, with the Hamilton product. Its (X, Y, Z, W) are Unity's
//   Quaternion (x, y, z, w) one to one, so a pose crosses to Unity with no conversion.
// - Body rate (omega): body axes, rad/s, positive by the rule above; q' = q (0, omega) / 2.
// - Pilot axes, for the controller, the sticks and the logs (aerospace p, q, r):
//       p, roll right (right side down)  = -omega.z
//       q, pitch up (nose up)            = -omega.x
//       r, yaw right (heading grows)     = +omega.y
//   The sticks (StickSample) use the pilot's directions: roll +1 = stick right, pitch
//   +1 = stick forward (nose down, so -q), yaw +1 = stick right.
// - Euler angles exist only for logging and the simulated pilot: ZYX yaw-pitch-roll,
//   with the wind study's tracker definitions (reference-notes/wind.md section 6.2).

using System.Runtime.CompilerServices;

namespace Fpv450.Sim
{
    public static class DetMath
    {
        /// <summary>
        /// Square root. IEEE 754 requires sqrt to be correctly rounded, so this gives
        /// the same bits on every runtime.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Sqrt(double x) => System.Math.Sqrt(x);

        /// <summary>|x|: exact (the sign bit cleared) on every runtime.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Abs(double x) => System.Math.Abs(x);

        /// <summary>
        /// The smaller of a and b: a unless b &lt; a. Plain comparisons, so a NaN or a
        /// signed zero gives the same bits on every runtime (System.Math.Min has not).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Min(double a, double b) => b < a ? b : a;

        /// <summary>The larger of a and b: a unless b &gt; a (the rule of Min).</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Max(double a, double b) => b > a ? b : a;

        /// <summary>
        /// The largest integer not above x (−0 stays −0; NaN and ±∞ are themselves). IEEE 754's roundToIntegralTowardNegative
        /// is exact, so every runtime gives the same bits (DetMathTests pins the edges).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Floor(double x) => System.Math.Floor(x);

        /// <summary>The smallest integer not below x (−0.5 gives −0): roundToIntegralTowardPositive, exact as Floor is.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Ceiling(double x) => System.Math.Ceiling(x);

        /// <summary>
        /// The nearest integer to x, a half to the even one (2.5 gives 2, −0.5 gives −0), as System.Math.Round(double):
        /// roundToIntegralTiesToEven, exact as Floor is.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Round(double x) => System.Math.Round(x);

        /// <summary>
        /// The cube root, by Newton's iteration on the basic operations, so every runtime gives the same bits
        /// (System.Math.Cbrt is not). x = m·8^k with m in [1, 8) by exact steps of 8; eight Newton steps from 1.5
        /// take m's root to within an ulp, and the root's 2^k goes back on exactly. 0, NaN and ±∞ are their own roots.
        /// </summary>
        public static double Cbrt(double x)
        {
            if (x < 0) return -Cbrt(-x);
            if (!(x > 0) || x > double.MaxValue) return x;
            double m = x, scale = 1;
            while (m >= 8) { m *= 0.125; scale *= 2; }
            while (m < 1) { m *= 8; scale *= 0.5; }
            double y = 1.5;
            for (int i = 0; i < 8; i++)
            {
                // A step that leaves y as it is reached a fixed point: every later step gives y again, so stopping there is
                // the same bits (w9 step budget, second pass: about 6 steps instead of 8).
                double next = y + (m / (y * y) - y) / 3;
                if (next == y) break;
                y = next;
            }
            return y * scale;
        }

        // π/2 in two parts (fdlibm's pio2_1 and pio2_1t, published): the first has 33 bits, so k·PiOver2Hi is exact
        // for |k| < 2^20 and the reduction loses nothing there.
        const double PiOver2Hi = 1.57079632673412561417e+00, PiOver2Lo = 6.07710050650619224932e-11;
        const double TwoOverPi = 6.36619772367581382433e-01;

        /// <summary>
        /// sin x and cos x, x in radians, |x| below about 1.6e6, by the basic operations only, so every runtime gives
        /// the same bits (System.Math's are not correctly rounded). x = k·π/2 + r with |r| ≤ π/4 (Cody–Waite, exact
        /// for that range), then the Taylor series of both to r^17 and r^16, whose next terms are below 1e-19, and
        /// the quadrant k picks and signs them.
        /// </summary>
        public static void SinCos(double x, out double sin, out double cos)
        {
            double k = System.Math.Round(x * TwoOverPi); // exact: rounding to an integer is one correctly rounded op
            double r = x - k * PiOver2Hi - k * PiOver2Lo, r2 = r * r;
            double s = r * (1 + r2 * (-1.0 / 6 + r2 * (1.0 / 120 + r2 * (-1.0 / 5040 + r2 * (1.0 / 362880
                + r2 * (-1.0 / 39916800 + r2 * (1.0 / 6227020800 + r2 * (-1.0 / 1307674368000 + r2 * (1.0 / 355687428096000)))))))));
            double c = 1 + r2 * (-0.5 + r2 * (1.0 / 24 + r2 * (-1.0 / 720 + r2 * (1.0 / 40320 + r2 * (-1.0 / 3628800
                + r2 * (1.0 / 479001600 + r2 * (-1.0 / 87178291200 + r2 * (1.0 / 20922789888000))))))));
            long q = (long)k & 3;
            sin = q == 0 ? s : q == 1 ? c : q == 2 ? -s : -c;
            cos = q == 0 ? c : q == 1 ? -s : q == 2 ? -c : s;
        }

        /// <summary>
        /// cos x, SinCos's bit for bit (the same reduction and series), evaluating only the series its quadrant reads: the
        /// wind's plane waves need the cosine alone, and half the work is the step's largest saving there (p7d-tether 1.13).
        /// </summary>
        public static double Cos(double x)
        {
            double k = System.Math.Round(x * TwoOverPi);
            double r = x - k * PiOver2Hi - k * PiOver2Lo, r2 = r * r;
            long q = (long)k & 3;
            double v = (q & 1) == 0
                ? 1 + r2 * (-0.5 + r2 * (1.0 / 24 + r2 * (-1.0 / 720 + r2 * (1.0 / 40320 + r2 * (-1.0 / 3628800
                    + r2 * (1.0 / 479001600 + r2 * (-1.0 / 87178291200 + r2 * (1.0 / 20922789888000))))))))
                : r * (1 + r2 * (-1.0 / 6 + r2 * (1.0 / 120 + r2 * (-1.0 / 5040 + r2 * (1.0 / 362880
                    + r2 * (-1.0 / 39916800 + r2 * (1.0 / 6227020800 + r2 * (-1.0 / 1307674368000 + r2 * (1.0 / 355687428096000)))))))));
            return q == 1 || q == 2 ? -v : v;
        }

        // ln 2 in two parts (fdlibm's ln2_hi and ln2_lo, published): the first has 32 bits, so k·Ln2Hi is exact for
        // |k| < 2^21.
        const double Ln2Hi = 6.93147180369123816490e-01, Ln2Lo = 1.90821492927058770002e-10;
        const double Sqrt2 = 1.4142135623730951;

        /// <summary>
        /// The natural logarithm, by the basic operations only (System.Math.Log is not correctly rounded). x = m·2^e
        /// with m in [√½, √2), e read from the bits exactly (a subnormal is first scaled by 2^54, exactly); then
        /// ln m = 2·atanh(s), s = (m − 1)/(m + 1), |s| ≤ 0.172, by its series to s^25 (the next term below 2e-21), and
        /// e·ln 2 in two parts. 0 gives −∞, a negative or NaN gives NaN, +∞ itself.
        /// </summary>
        public static double Log(double x)
        {
            if (!(x > 0)) return x == 0 ? double.NegativeInfinity : double.NaN;
            if (x > double.MaxValue) return x;
            long e = 0;
            if (x < 2.2250738585072014e-308) { x *= 18014398509481984.0; e = -54; } // 2^54
            long bits = System.BitConverter.DoubleToInt64Bits(x);
            e += ((bits >> 52) & 0x7FF) - 1023;
            double m = System.BitConverter.Int64BitsToDouble((bits & 0x000FFFFFFFFFFFFFL) | 0x3FF0000000000000L);
            if (m >= Sqrt2) { m *= 0.5; e++; }
            double s = (m - 1) / (m + 1), s2 = s * s;
            double series = s2 * (1.0 / 3 + s2 * (1.0 / 5 + s2 * (1.0 / 7 + s2 * (1.0 / 9 + s2 * (1.0 / 11 + s2 * (1.0 / 13
                + s2 * (1.0 / 15 + s2 * (1.0 / 17 + s2 * (1.0 / 19 + s2 * (1.0 / 21 + s2 * (1.0 / 23 + s2 * (1.0 / 25))))))))))));
            return e * Ln2Hi + (2 * s + (2 * s * series + e * Ln2Lo));
        }

        /// <summary>
        /// e^x, by the basic operations only (System.Math.Exp is not correctly rounded). x = k·ln 2 + r with |r| ≤ ln 2 / 2
        /// (ln 2 in two parts), e^r by its Taylor series to r^17 (the next term below 1e-23), then 2^k exactly, in two
        /// steps where k leaves the normal range. Overflow gives +∞, underflow 0, NaN itself.
        /// </summary>
        public static double Exp(double x)
        {
            if (double.IsNaN(x)) return x;
            if (x > 709.8) return double.PositiveInfinity;
            if (x < -745.2) return 0;
            double k = System.Math.Round(x * 1.4426950408889634); // 1/ln 2; rounding to an integer is exact
            double r = x - k * Ln2Hi - k * Ln2Lo;
            double p = 1 + r * (1 + r * (1.0 / 2 + r * (1.0 / 6 + r * (1.0 / 24 + r * (1.0 / 120 + r * (1.0 / 720 + r * (1.0 / 5040
                + r * (1.0 / 40320 + r * (1.0 / 362880 + r * (1.0 / 3628800 + r * (1.0 / 39916800 + r * (1.0 / 479001600
                + r * (1.0 / 6227020800 + r * (1.0 / 87178291200 + r * (1.0 / 1307674368000 + r * (1.0 / 20922789888000
                + r * (1.0 / 355687428096000)))))))))))))))));
            long n = (long)k;
            if (n > 1023) { p *= 8.98846567431158e307; n -= 1023; } // 2^1023
            if (n < -1022) { p *= 2.2250738585072014e-308; n += 1022; } // 2^-1022
            return p * System.BitConverter.Int64BitsToDouble((n + 1023) << 52);
        }

        // ---- Atan2 (p7d-tether 1.1): fdlibm 5.3's algorithm and constants (Sun Microsystems, 1993, published), on the
        // basic operations only. Each constant's bits match fdlibm's hex comment; the splits of π/2, π and atan(½, 1, 3/2)
        // into a head and a tail are re-derived exactly (the 1.1 as-built note). Exp and Log are p7c-wind's, above. The
        // physics line's series Atan2 (the map's wind: a belt's bearing, a wind volume's yaw) gave way to this one at the
        // merge, model 28: it was 4 ulp off on the circle sweep and lost the signs of zero and the infinities (p7d-tether
        // 1.1's note on the merge onto the physics line). ----

        // atan x ≈ x − x·(aT0·x² + … + aT10·x^22) on |x| ≤ 7/16 (Remez), and atan of the reduction points ½, 1, 3/2 and ∞
        // as a head and a tail: constants, not tables, so DetMath has no static state whose first use (a mid-flight Atan2)
        // would allocate on the flight thread.
        const double AtanHi0 = 4.63647609000806093515e-01, AtanHi1 = 7.85398163397448278999e-01, AtanHi2 = 9.82793723247329054082e-01, AtanHi3 = 1.57079632679489655800e+00;
        const double AtanLo0 = 2.26987774529616870924e-17, AtanLo1 = 3.06161699786838301793e-17, AtanLo2 = 1.39033110312309984516e-17, AtanLo3 = 6.12323399573676603587e-17;
        const double AT0 = 3.33333333333329318027e-01, AT1 = -1.99999999998764832476e-01, AT2 = 1.42857142725034663711e-01,
            AT3 = -1.11111104054623557880e-01, AT4 = 9.09088713343650656196e-02, AT5 = -7.69187620504482999495e-02,
            AT6 = 6.66107313738753120669e-02, AT7 = -5.83357013379057348645e-02, AT8 = 4.97687799461593236017e-02,
            AT9 = -3.65315727442169155270e-02, AT10 = 1.62858201153657823623e-02;

        // π in two parts and π/2.
        const double Pi = 3.1415926535897931160e+00, PiLo = 1.2246467991473531772e-16, HalfPi = 1.57079632679489655800e+00;

        /// <summary>
        /// The angle of the point (x, y) from the +x axis, in (−π, π], as System.Math.Atan2(y, x) defines it (the signs of
        /// zero and the infinities included), by the basic operations only so every runtime gives the same bits. fdlibm's
        /// method: atan |y/x| with |y/x| reduced about ½, 1, 3/2 or ∞ to |t| ≤ 7/16 and a degree-11 Remez form in t², then
        /// placed in its quadrant with π's tail. NaN in either gives NaN.
        /// </summary>
        public static double Atan2(double y, double x)
        {
            if (double.IsNaN(x) || double.IsNaN(y)) return x + y;
            bool yNegative = y < 0 || (y == 0 && 1 / y < 0), xNegative = x < 0 || (x == 0 && 1 / x < 0);
            double ay = yNegative ? -y : y, ax = xNegative ? -x : x, angle; // angle: the turn from +x, before y's sign
            if (ay == 0) angle = xNegative ? Pi : 0;
            else if (ax == 0) angle = HalfPi;
            else if (ax > double.MaxValue) angle = ay > double.MaxValue ? (xNegative ? 3 * AtanHi1 : AtanHi1) : (xNegative ? Pi : 0);
            else if (ay > double.MaxValue) angle = HalfPi;
            else
            {
                double z = AtanNonNegative(ay / ax); // |y/x| may overflow to ∞ (π/2) or underflow to 0: both still right
                angle = xNegative ? Pi - (z - PiLo) : z;
            }
            return yNegative ? -angle : angle;
        }

        // atan t for t ≥ 0 (fdlibm's atan): t ≥ 2^66 is π/2; else t is reduced about 0, ½, 1, 3/2 or ∞ to |u| ≤ 7/16.
        static double AtanNonNegative(double t)
        {
            if (t >= 7.378697629483820646e+19) return AtanHi3 + AtanLo3;
            bool reduced = true;
            double hi = 0, lo = 0;
            if (t < 0.4375) reduced = false;
            else if (t < 0.6875) { hi = AtanHi0; lo = AtanLo0; t = (2 * t - 1) / (2 + t); }
            else if (t < 1.1875) { hi = AtanHi1; lo = AtanLo1; t = (t - 1) / (t + 1); }
            else if (t < 2.4375) { hi = AtanHi2; lo = AtanLo2; t = (t - 1.5) / (1 + 1.5 * t); }
            else { hi = AtanHi3; lo = AtanLo3; t = -1 / t; }
            double z = t * t, w = z * z;
            double s1 = z * (AT0 + w * (AT2 + w * (AT4 + w * (AT6 + w * (AT8 + w * AT10)))));
            double s2 = w * (AT1 + w * (AT3 + w * (AT5 + w * (AT7 + w * AT9))));
            if (!reduced) return t - t * (s1 + s2);
            return hi - ((t * (s1 + s2) - lo) - t);
        }

        /// <summary>
        /// The angle whose cosine is x, radians in [0, π], by the basic operations only (System.Math.Acos is not correctly
        /// rounded): Atan2(√((1 − x)(1 + x)), x), the factored form keeping the sine's bits near ±1. x is clamped to [−1, 1]
        /// (a cosine rounded past them); NaN gives NaN. Its error is Atan2's and one √'s: within 1.5e-15 rad of System.Math.Acos over
        /// [−1, 1], and its cosine within 2 ulp of 1 near 1 (DetMathTests).
        /// </summary>
        public static double Acos(double x)
        {
            if (double.IsNaN(x)) return x;
            x = x > 1 ? 1 : x < -1 ? -1 : x;
            return Atan2(Sqrt((1 - x) * (1 + x)), x);
        }
    }
}
