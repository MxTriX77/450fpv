using System;

namespace Fpv450.Feed
{
    /// <summary>One size class of the rain in the air (<see cref="RainStreaks.Bins"/>).</summary>
    public struct RainBin
    {
        /// <summary>The class's diameters, mm.</summary>
        public double D0, D1;

        /// <summary>Its drops per m³ of air at the flight's rate.</summary>
        public double Density;

        /// <summary>Its geometric-mid diameter's fall speed, m/s.</summary>
        public double Fall;

        /// <summary>Its mean drop, m³.</summary>
        public double MeanVolume;

        /// <summary>How far its largest drop shows over the feed's grain, still against the camera, m.</summary>
        public double Reach;

        /// <summary>The side of its window (the lattice's period), m, and the drops in it.</summary>
        public double Side;
        public int Count;
    }

    /// <summary>
    /// The numbers of the rain in the air (w23-storm-and-rain design 3, D-145, VIS-03), each labelled there: what
    /// <c>Shaders/RainAir.shader</c> draws, computed here so the shader, the captures and the tests read the same values.
    /// <list type="bullet">
    /// <item><b>A drop's light</b>, Garg and Nayar 2007 (Int. J. Comput. Vis. 75, eq. 5-14, published): a sphere of water
    /// refracts 165° of what lies behind it toward the camera and reflects a little. Its disc's mean is a kernel round the
    /// line of sight, whose Legendre factors are <see cref="Transfer0"/> to <see cref="Transfer2"/>.</item>
    /// <item><b>The exposure</b> under a rain cloud by the sun's height (<see cref="ExposureS"/>): the clear sky's
    /// illuminance (Janiczek and DeYoung 1987), a nimbostratus's share of it (Kasten and Czeplak 1980), the meter's
    /// surface (ISO 2720), then <see cref="RollingShutter.ExposureS"/>.</item>
    /// <item><b>The drops</b> (<see cref="Bins"/>): the lens's 12 size classes carrying the flight's rate, each drawn as
    /// far as its largest drop can take the feed's grain of a sample.</item>
    /// <item><b>A drop's share of a pixel</b> (<see cref="Coverage"/>, their eq. 17 and 21-24 per pixel): its disc, the
    /// lens's blur and the feed's sample as one Gaussian, over the share of the exposure the drop spends on the ray.</item>
    /// </list>
    /// </summary>
    public static class RainStreaks
    {
        /// <summary>The feed's grain, σ in code values 0-1 (Shaders/Feed.shader's GRAIN, the Godot feed's gd:76): a drop
        /// whose greatest share of a feed sample is under it is inside the feed's own noise, and is not drawn (derived).</summary>
        public const double Grain = 0.011;

        /// <summary>The feed's scene taps across the picture and its field lines (Shaders/Feed.shader's SC_SAMPLES and LINES).</summary>
        public const double FeedTaps = 920, FeedLines = 286;

        /// <summary>The window's margin round the frustum, m (numerical: 40 m/s over the half field's 9.2 ms plus the longest
        /// daylight exposure): a drop outside the frustum at the reference instant is drawn where its row reads it.</summary>
        public const double WindowMarginM = 0.5;

        /// <summary>A nimbostratus overcast's global irradiance over the clear sky's (published: Kasten and Czeplak 1980);
        /// taken for the light and for both rain classes (assumed).</summary>
        public const double RainCloud = 0.16;

        /// <summary>The incident-light meter's constant C, lux·s (published, ISO 2720; recalled): with the reflected-light
        /// K the meter's surface has the luminance E·K/C.</summary>
        public const double MeterC = 250;

        /// <summary>The box the wind is read on about the camera, m across and tall, and its floor's least height over the
        /// ground (numerical).</summary>
        public const double WindBoxM = 12, WindFloorM = 0.5;

        /// <summary>The sun's height where the scene draws none, degrees (assumed).</summary>
        public const double AssumedSunDeg = 45;

        /// <summary>The entrance pupil's diameter, m: the lens's blur in a near drop's plane, focused far (assumed: at infinity).</summary>
        public const double PupilDiameterM = 2.0 * LensMap.PupilRadiusM;

        // The lens's size classes, mm (LensWater's edges, w21-rain-on-camera design 3.1).
        static readonly double[] Edges = { 0.1, 0.2, 0.3, 0.5, 0.7, 1.0, 1.3, 1.7, 2.2, 2.8, 3.5, 4.5, 6.0 };

        /// <summary>The field of view of a drop's refracted light, degrees: 4·(90° − asin(1/n)), 165.6 (derived; Garg and
        /// Nayar print 165).</summary>
        public static readonly double FieldOfViewDeg = 4.0 * (90.0 - Math.Asin(1.0 / WetOptics.WaterIndex) * 180.0 / Math.PI);

        /// <summary>The disc's mean of what passes by refraction, (1 − k)², and of what the surface reflects, k (derived:
        /// 0.881 and 0.0665).</summary>
        public static readonly double RefractedShare, ReflectedShare;

        /// <summary>The drop's kernel round the line of sight as Legendre factors (numerical: 4 096 rings of the disc, 24
        /// reflections inside): 1 (a drop in a uniform sky is as bright as the sky), 0.764 and 0.625.</summary>
        public static readonly double Transfer0, Transfer1, Transfer2;

        static RainStreaks()
        {
            const int steps = 4096, orders = 24;
            double n = WetOptics.WaterIndex, k0 = 0, k1 = 0, k2 = 0, refracted = 0, reflected = 0;
            for (int i = 0; i < steps; i++)
            {
                double x = (i + 0.5) / steps; // sin² of the incidence, uniform over the disc's area
                double ti = Math.Asin(Math.Sqrt(x)), tt = Math.Asin(Math.Sqrt(x) / n);
                double k = WetOptics.Reflectance(x, n), through = (1.0 - k) * (1.0 - k);
                Add(through, 2.0 * (ti - tt), ref k0, ref k1, ref k2);          // refracted (eq. 7-9)
                Add(k, Math.PI - 2.0 * ti, ref k0, ref k1, ref k2);             // reflected (eq. 10-11)
                double weight = through;
                for (int order = 1; order <= orders; order++)                   // reflected inside (eq. 12-13)
                {
                    weight *= k;
                    Add(weight, 2.0 * (ti - tt) + order * (Math.PI - 2.0 * tt), ref k0, ref k1, ref k2);
                }
                refracted += through;
                reflected += k;
            }
            Transfer0 = k0 / steps;
            Transfer1 = k1 / steps;
            Transfer2 = k2 / steps;
            RefractedShare = refracted / steps;
            ReflectedShare = reflected / steps;
        }

        static void Add(double weight, double turn, ref double k0, ref double k1, ref double k2)
        {
            double c = Math.Cos(turn);
            k0 += weight;
            k1 += weight * c;
            k2 += weight * (1.5 * c * c - 0.5);
        }

        /// <summary>
        /// The drop's light from Unity's ambient probe: the probe holds irradiance over π (the radiance's bands times 1,
        /// 2/3 and 1/4), so band 0, 1 and 2 are scaled by k0, 1.5·k1 and 4·k2 over k0: 1, 1.146 and 2.501 (derived).
        /// </summary>
        public static double ProbeGain(int band) =>
            band == 0 ? 1.0 : band == 1 ? 1.5 * Transfer1 / Transfer0 : 4.0 * Transfer2 / Transfer0;

        /// <summary>The sun's and the clear sky's illuminance on the ground with the sun this high, lux (published:
        /// Janiczek and DeYoung 1987, US Naval Observatory Circular 171; day to twilight). 80 015 at 45°, 757 at 0°.</summary>
        public static double ClearSkyLux(double sunElevationDeg)
        {
            const double x = 753.66156;
            double h = sunElevationDeg * Math.PI / 180.0, u = Math.Sin(h);
            double s = Math.Asin(x * Math.Cos(h) / (x + 1.0));
            double m = x * (Math.Cos(s) - u) + Math.Cos(s);
            return 133775.0 * (Math.Exp(-0.21 * m) * u + 0.0289 * Math.Exp(-0.042 * m) * (1.0 + (sunElevationDeg + 90.0) * u / 57.29577951));
        }

        /// <summary>The scene's luminance for the camera's meter under a rain cloud, cd/m²: the cloud's share of the clear
        /// sky's light on the meter's surface, E·K/C (derived). 640 at 45°.</summary>
        public static double SceneLuminance(double sunElevationDeg) =>
            RainCloud * ClearSkyLux(sunElevationDeg) * RollingShutter.MeterK / MeterC;

        /// <summary>The camera's exposure under a rain cloud, s: 0.78 ms with the sun 45° up, 1/50 s from 3.97° down.</summary>
        public static double ExposureS(double sunElevationDeg)
        {
            double luminance = SceneLuminance(sunElevationDeg);
            return luminance > 1e-6 ? RollingShutter.ExposureS((float)luminance) : RollingShutter.MaxExposureS;
        }

        /// <summary>A field line's angle at the picture's centre, rad, and the feed's sample there as a Gaussian: a tent of
        /// that radius has the variance R²/6 (the thin-wire rule's filter, p7d-tether 1.14). 3.914 and 1.598 mrad.</summary>
        public static double LineRad(double focalHalfWidths, double aspect) => 2.0 / (aspect * FeedLines) / focalHalfWidths;

        public static double SigmaFeedRad(double focalHalfWidths, double aspect) => LineRad(focalHalfWidths, aspect) / Math.Sqrt(6.0);

        /// <summary>The cosine of the frustum's corner angle for a render covering <paramref name="coverage"/> half-widths.</summary>
        public static double CornerCos(double coverage, double focalHalfWidths, double aspect)
        {
            double tx = coverage / focalHalfWidths, ty = tx / aspect;
            return 1.0 / Math.Sqrt(1.0 + tx * tx + ty * ty);
        }

        /// <summary>Marshall and Palmer's slope at a rate, 1/mm: 3.67 / D0 with RainPreset's D0 = scale·R^exponent.</summary>
        public static double Slope(double rateMmPerHour, double dropScale, double dropExponent) =>
            3.67 / (dropScale * Math.Pow(rateMmPerHour, dropExponent));

        /// <summary>
        /// The rain's size classes at the flight's rate (none at 0): Marshall and Palmer's exponential over the lens's 12
        /// classes, the intercept set so they carry the rate at each class's fall speed (RainPreset's Atlas et al.), as
        /// LensWater's; each class's reach, the still reach of its largest drop at the picture's centre, and its window, the
        /// cube round the frustum inside that reach (half side reach·sin θ_c + <see cref="WindowMarginM"/>, θ_c the
        /// frustum's corner angle) with its drops.
        /// </summary>
        public static RainBin[] Bins(double rateMmPerHour, double dropScale, double dropExponent, double fallA, double fallB, double fallC,
            double sigmaFeedRad, double cornerCos)
        {
            if (!(rateMmPerHour > 0.0))
                return Array.Empty<RainBin>();
            double slope = Slope(rateMmPerHour, dropScale, dropExponent), carried = 0.0;
            var bins = new RainBin[Edges.Length - 1];
            for (int b = 0; b < bins.Length; b++)
            {
                double d0 = Edges[b], d1 = Edges[b + 1];
                double n = (Math.Exp(-slope * d0) - Math.Exp(-slope * d1)) / slope;       // per unit of the intercept
                double cube = (CubeIntegral(d1, slope) - CubeIntegral(d0, slope)) / n;    // the mean D³, mm³
                double fall = fallA - fallB * Math.Exp(-fallC * Math.Sqrt(d0 * d1));
                double volume = Math.PI / 6.0 * cube * 1e-9;
                carried += n * fall * volume;
                bins[b] = new RainBin { D0 = d0, D1 = d1, Density = n, Fall = fall, MeanVolume = volume };
            }
            double intercept = rateMmPerHour / 3.6e6 / carried;
            double cornerSin = Math.Sqrt(Math.Max(0.0, 1.0 - cornerCos * cornerCos));
            for (int b = 0; b < bins.Length; b++)
            {
                bins[b].Density *= intercept;
                bins[b].Reach = Reach(bins[b].D1 * 1e-3, 0.0, 0.0, sigmaFeedRad);
                bins[b].Side = 2.0 * (cornerSin * bins[b].Reach + WindowMarginM);
                bins[b].Count = (int)Math.Round(bins[b].Density * bins[b].Side * bins[b].Side * bins[b].Side);
            }
            return bins;
        }

        // ∫ D³ e^(−λD) dD.
        static double CubeIntegral(double d, double slope) =>
            -Math.Exp(-slope * d) * (d * d * d / slope + 3.0 * d * d / (slope * slope) + 6.0 * d / (slope * slope * slope)
                + 6.0 / (slope * slope * slope * slope));

        /// <summary>
        /// The variance per axis of a drop's footprint at a depth, m²: its own disc (D²/16), the lens's blur (a disc of the
        /// pupil's diameter in the drop's plane) and the feed's sample (<paramref name="sigmaFeedRad"/> per metre of depth).
        /// </summary>
        public static double Sigma2(double diameterM, double depthM, double sigmaFeedRad)
        {
            double pupil = PupilDiameterM / 4.0, feed = sigmaFeedRad * depthM;
            return diameterM * diameterM / 16.0 + pupil * pupil + feed * feed;
        }

        /// <summary>erf by Abramowitz and Stegun's 7.1.26 (published; error under 1.5e-7), as the shader's.</summary>
        public static double Erf(double x)
        {
            double ax = Math.Abs(x), t = 1.0 / (1.0 + 0.3275911 * ax);
            double y = 1.0 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-ax * ax);
            return x < 0.0 ? -y : y;
        }

        /// <summary>The mean of e^(−x²) over [xa, xb]: the share of its exposure a pixel spends under the drop's Gaussian
        /// as it passes (xa = xb: the drop still against the ray).</summary>
        public static double TimeShare(double xa, double xb)
        {
            double dx = xb - xa;
            if (dx < 0.05)
            {
                double xm = 0.5 * (xa + xb);
                return Math.Exp(-xm * xm);
            }
            return 0.5 * Math.Sqrt(Math.PI) * (Erf(xb) - Erf(xa)) / dx;
        }

        /// <summary>
        /// The share of a pixel a drop takes (the shader's fragment): radius a, footprint variance σ², passing the pixel's
        /// ray at <paramref name="miss2"/> m² at the closest, at <paramref name="acrossSpeed"/> m/s across it, the row's
        /// exposure running from <paramref name="fromS"/> to <paramref name="toS"/> seconds about the closest approach.
        /// (a²/2σ²)·e^(−s²/2σ²) is its share of the sample, <see cref="TimeShare"/> its share of the exposure; at most 1.
        /// </summary>
        public static double Coverage(double radiusM, double sigma2, double miss2, double acrossSpeed, double fromS, double toS)
        {
            double scale = acrossSpeed / Math.Sqrt(2.0 * sigma2);
            double share = radiusM * radiusM / (2.0 * sigma2) * Math.Exp(-miss2 / (2.0 * sigma2)) * TimeShare(scale * fromS, scale * toS);
            return share > 1.0 ? 1.0 : share;
        }

        /// <summary>The greatest share of a feed sample a drop takes at a depth: on its path, at the exposure's middle.</summary>
        public static double Peak(double diameterM, double depthM, double acrossSpeed, double exposureS, double sigmaFeedRad) =>
            Coverage(0.5 * diameterM, Sigma2(diameterM, depthM, sigmaFeedRad), 0.0, acrossSpeed, -0.5 * exposureS, 0.5 * exposureS);

        /// <summary>The depth to which a drop's peak stays at or over <see cref="Grain"/>, m; 0 when it never is.</summary>
        public static double Reach(double diameterM, double acrossSpeed, double exposureS, double sigmaFeedRad)
        {
            if (Peak(diameterM, 1e-3, acrossSpeed, exposureS, sigmaFeedRad) < Grain)
                return 0.0;
            double lo = 0.0, hi = 200.0;
            for (int i = 0; i < 80; i++)
            {
                double mid = 0.5 * (lo + hi);
                if (Peak(diameterM, mid, acrossSpeed, exposureS, sigmaFeedRad) >= Grain)
                    lo = mid;
                else
                    hi = mid;
            }
            return lo;
        }

        /// <summary>The lattice's phase in a window along one axis, 0-1: where the point carried by the wind and the fall
        /// lies in the window of this side about this centre.</summary>
        public static double Phase(double carried, double centre, double side)
        {
            double p = (carried - centre) / side + 0.5;
            return p - Math.Floor(p);
        }
    }
}
