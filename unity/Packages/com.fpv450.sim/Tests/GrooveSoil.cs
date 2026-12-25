using System;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The reference the groove's memory is held to (w27-pilot-flight 1.6d; tests only, never the sim's): the soil under the plane
    /// y = 0 as voxels of G, cut pose by pose by a blade's swept solid, the annulus from its root to its tip about the rotor's axis,
    /// |axial| &lt; h_k/2 at station k. A voxel is cut when its sample point is in the solid; the point is jittered in its voxel by a hash
    /// of its index, so a slab thinner than a few voxels (the tip's section is 1 mm) is not read by whole layers (its volume is
    /// unbiased, lying along the grid or across it). Each new voxel adds G³ and its r²·G³ about the axis.
    /// </summary>
    public sealed class GrooveSoil
    {
        public const double G = 4e-4;

        readonly int[] _n = new int[3];
        readonly double[] _o = new double[3];
        readonly byte[] _cut;

        /// <summary>True once a pose's solid reached past the box: the reference is then short of soil.</summary>
        public bool Clipped;

        /// <summary>The soil of the box from min to max (world, m), under y = 0.</summary>
        public GrooveSoil(Double3 min, Double3 max)
        {
            double[] lo = { min.X, min.Y, min.Z }, hi = { max.X, DetMath.Min(max.Y, 0), max.Z };
            long cells = 1;
            for (int i = 0; i < 3; i++)
            {
                _o[i] = lo[i];
                _n[i] = (int)Math.Ceiling((hi[i] - lo[i]) / G);
                cells *= _n[i];
            }
            _cut = new byte[cells];
        }

        /// <summary>Cuts the solid at this pose out of the soil: the fresh volume, m³, and its ∫r²dV about the axis, m⁵.</summary>
        public (double Volume, double Moment) Cut(Double3 hub, Double3 axis, double[] height, double root, double span, double tip)
        {
            double[] h = { hub.X, hub.Y, hub.Z }, a = { axis.X, axis.Y, axis.Z };
            int c = Math.Abs(a[0]) >= Math.Abs(a[1]) && Math.Abs(a[0]) >= Math.Abs(a[2]) ? 0 : Math.Abs(a[1]) >= Math.Abs(a[2]) ? 1 : 2;
            int p = (c + 1) % 3, q = (c + 2) % 3;
            double most = 0;
            foreach (double x in height) most = Math.Max(most, x);
            double reach = tip + G, lim = reach * reach + most * most / 4;
            int p1 = (int)Math.Floor((h[p] - reach - _o[p]) / G), p2 = (int)Math.Ceiling((h[p] + reach - _o[p]) / G);
            int q1 = (int)Math.Floor((h[q] - reach - _o[q]) / G), q2 = (int)Math.Ceiling((h[q] + reach - _o[q]) / G);
            long count = 0;
            double moment = 0;
            var at = new int[3];
            for (int ip = p1; ip <= p2; ip++)
            {
                double dp = _o[p] + (ip + 0.5) * G - h[p];
                if (p == 1 && _o[1] + ip * G >= 0) continue; // air
                if (dp * dp > lim) continue;
                double chord = Math.Sqrt(lim - dp * dp);
                int qa = Math.Max(q1, (int)Math.Floor((h[q] - chord - _o[q]) / G)), qb = Math.Min(q2, (int)Math.Ceiling((h[q] + chord - _o[q]) / G));
                for (int iq = qa; iq <= qb; iq++)
                {
                    double dq = _o[q] + (iq + 0.5) * G - h[q];
                    double xc = h[c] - (dp * a[p] + dq * a[q]) / a[c];
                    // The solid's thickness along the column where its middle plane crosses it, with a station more either side.
                    double rc = Math.Sqrt(dp * dp + dq * dq + (xc - h[c]) * (xc - h[c]));
                    if (rc > reach + most) continue;
                    int kc = Math.Max(0, Math.Min(height.Length - 1, (int)((rc - root) / span)));
                    double band = Math.Max(height[Math.Max(0, kc - 1)], Math.Max(height[kc], height[Math.Min(height.Length - 1, kc + 1)])) / 2 / Math.Abs(a[c]) + 2 * G;
                    // The column's part that can be soil: under y = 0.
                    double top = c == 1 ? xc - band : _o[1] + (p == 1 ? ip : iq) * G;
                    if (top >= 0) continue;
                    int c1 = (int)Math.Floor((xc - band - _o[c]) / G), c2 = (int)Math.Ceiling((xc + band - _o[c]) / G);
                    if (ip < 0 || ip >= _n[p] || iq < 0 || iq >= _n[q])
                    {
                        // Out of the box: clipped if the solid's middle plane is there within the tip.
                        if (dp * dp + dq * dq + (xc - h[c]) * (xc - h[c]) < tip * tip && (c != 1 || xc < 0)) Clipped = true;
                        continue;
                    }
                    if (c1 < 0 || c2 >= _n[c])
                    {
                        if (c != 1 || c1 < 0) Clipped = true;
                        c1 = Math.Max(c1, 0);
                        c2 = Math.Min(c2, _n[c] - 1);
                    }
                    at[p] = ip;
                    at[q] = iq;
                    for (int ic = c1; ic <= c2; ic++)
                    {
                        at[c] = ic;
                        long index = ((long)at[0] * _n[1] + at[1]) * _n[2] + at[2];
                        if (_cut[index] != 0) continue;
                        uint x = (uint)index * 2654435761u;
                        x ^= x >> 15;
                        x *= 2246822519u;
                        x ^= x >> 13;
                        x *= 3266489917u;
                        x ^= x >> 16;
                        double dx = _o[0] + (at[0] + (x & 1023) / 1024.0) * G - h[0], y = _o[1] + (at[1] + ((x >> 10) & 1023) / 1024.0) * G,
                            dz = _o[2] + (at[2] + ((x >> 20) & 1023) / 1024.0) * G - h[2];
                        if (y >= 0) continue;
                        double dy = y - h[1], s = dx * a[0] + dy * a[1] + dz * a[2], r2 = dx * dx + dy * dy + dz * dz - s * s;
                        if (r2 >= tip * tip) continue;
                        double r = Math.Sqrt(Math.Max(0, r2));
                        if (r < root) continue;
                        int k = Math.Min(height.Length - 1, (int)((r - root) / span));
                        if (Math.Abs(s) >= height[k] / 2) continue;
                        _cut[index] = 1;
                        count++;
                        moment += r2;
                    }
                }
            }
            double v = G * G * G;
            return (count * v, moment * v);
        }

        /// <summary>A whole blade's stations of the sheet: their frontal heights (m), its root, its stations' span and its tip (m).</summary>
        public static (double[] Height, double Root, double Span, double Tip) Blade(DroneSpec spec)
        {
            PropBlade b = spec.Blade;
            double radius = spec.Props.Diameter / 2;
            var h = new double[b.Stations.Length];
            for (int k = 0; k < h.Length; k++) h[k] = b.Chord[k] * Math.Sin(b.SectionAngle[k]) + b.Thickness[k] * Math.Cos(b.SectionAngle[k]);
            return (h, (b.Stations[0] - 0.5 * b.Span) * radius, b.Span * radius, radius);
        }

        /// <summary>The blade's whole solid past the chord of a disc on edge depth (m) into a face, by its stations: its volume Σ h_k·A_k
        /// (m³), and about the hub its first moment along the way in (m⁴) and its ∫r²dV (m⁵). The hand's cut (w27_grinding.py).</summary>
        public static (double Volume, double First, double Moment) Solid(DroneSpec spec, double depth)
        {
            (double[] h, double root, double span, double tip) = Blade(spec);
            double x = tip - depth, volume = 0, first = 0, moment = 0;
            for (int k = 0; k < h.Length; k++)
                for (int end = 0; end < 2; end++)
                {
                    double r = Math.Min(root + (k + end) * span, tip), sign = end == 0 ? -h[k] : h[k];
                    if (!(r > x)) continue;
                    double w = Math.Sqrt((r - x) * (r + x)), a = Math.Acos(Math.Max(-1, x / r));
                    volume += sign * (r * r * a - x * w);
                    first += sign * 2 * w * w * w / 3;
                    moment += sign * (0.5 * r * r * r * r * a - 0.5 * x * x * x * w - x * w * w * w / 6);
                }
            return (volume, first, moment);
        }

        /// <summary>A pass that finds a disc on edge sunk from one depth to another (m) since the last: the soil it cuts (m³) and that
        /// soil's ∫r²dV about the hub where it now is (m⁵): the new solid's less the old one's read from the new hub, a point at r now
        /// having been at r', r² = r'² − 2·ξ'·Δ + Δ². The hand's bite.</summary>
        public static (double Volume, double Moment) Bite(DroneSpec spec, double from, double to)
        {
            (double v0, double x0, double m0) = Solid(spec, from);
            (double v1, _, double m1) = Solid(spec, to);
            double d = to - from;
            return (v1 - v0, m1 - (m0 - 2 * d * x0 + d * d * v0));
        }

        /// <summary>A pass's sweep over the ground y = 0 for the memory: the meeting direction is the disc's own way down.</summary>
        public static GrooveMemory.Sweep Sweep(Double3 hub, Double3 axis, double root, double span, double tip)
        {
            var up = new Double3(0, 1, 0);
            Double3 down = axis * Double3.Dot(up, axis) - up;
            double length = down.Length();
            Double3 dir = length > 1e-9 ? down * (1 / length) : Double3.Cross(axis, new Double3(0, 0, 1));
            return new GrooveMemory.Sweep
            {
                Hub = hub, Axis = axis, Dir = dir, Along = Double3.Cross(axis, dir), Point = default, Normal = up, Root = root, Span = span, Tip = tip,
                Far = double.PositiveInfinity,
            };
        }
    }
}
