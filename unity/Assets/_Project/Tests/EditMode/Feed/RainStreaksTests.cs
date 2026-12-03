using System;
using NUnit.Framework;

namespace Fpv450.Feed.Tests
{
    /// <summary>
    /// The rain in the air's numbers (w23-storm-and-rain design 3) against what Garg and Nayar 2007 print, the published
    /// light under a rain cloud, and the hand numbers of <c>tools/feedbench/handcalc/rain_air.py</c>; the spec's scenarios
    /// "Sunny draws no rain" and "Faster flight changes the streaks". Unity's EditMode runs these, and so does
    /// <c>dotnet test tools/feedtests</c>.
    /// </summary>
    public sealed class RainStreaksTests
    {
        // RainPreset's numbers (the sim's) and the feed's camera (FeedSettings' defaults: f, 16:9, k1 0.33, a 4° shutter margin).
        const double DropScale = 0.895, DropExponent = 0.21, FallA = 9.65, FallB = 10.3, FallC = 0.6;
        const double Focal = 1.005, Aspect = 16.0 / 9.0;
        static readonly double Coverage = 1.0 + 0.33 * (1.0 + 1.0 / (Aspect * Aspect)) + Focal * Math.Tan(4.0 * Math.PI / 180.0);
        static readonly double Sigma = RainStreaks.SigmaFeedRad(Focal, Aspect);
        static readonly double Corner = RainStreaks.CornerCos(Coverage, Focal, Aspect);

        static RainBin[] Bins(double rate) => RainStreaks.Bins(rate, DropScale, DropExponent, FallA, FallB, FallC, Sigma, Corner);

        [Test]
        public void ADropIsTheLensGargAndNayarDescribe()
        {
            // Their §4.2.2: a field of view of about 165°. The disc's mean of eq. 14 keeps a uniform sky's light whole.
            Assert.That(RainStreaks.FieldOfViewDeg, Is.EqualTo(165.6).Within(0.05));
            Assert.That(RainStreaks.Transfer0, Is.EqualTo(1.0).Within(1e-3), "refracted, reflected and reflected inside sum to the sky");
            Assert.That(RainStreaks.RefractedShare, Is.EqualTo(0.8813).Within(0.002));
            Assert.That(RainStreaks.ReflectedShare, Is.EqualTo(WetOptics.EntryReflectance).Within(1e-3));
            Assert.That(RainStreaks.Transfer1, Is.EqualTo(0.7643).Within(0.002));
            Assert.That(RainStreaks.Transfer2, Is.EqualTo(0.6252).Within(0.002));
            Assert.That(RainStreaks.ProbeGain(0), Is.EqualTo(1.0));
            Assert.That(RainStreaks.ProbeGain(1), Is.EqualTo(1.1464).Within(0.004));
            Assert.That(RainStreaks.ProbeGain(2), Is.EqualTo(2.5008).Within(0.01));
        }

        [Test]
        public void TheRainCloudsLightSetsTheExposure()
        {
            // Janiczek and DeYoung's clear sky; the rain's own cloud (design 3b.6); the meter's surface; the shutter's range.
            Assert.That(RollingShutter.ClearSkyLux(45.0), Is.EqualTo(80015.0).Within(0.1).Percent);
            Assert.That(RollingShutter.ClearSkyLux(0.0), Is.EqualTo(757.0).Within(1.0));
            // A heavier rain's cloud is darker, and a lower sun passes it less (tools/feedbench/handcalc/camera_exposure.py).
            Assert.That(RainStreaks.CloudShare(2.5, 45.0), Is.EqualTo(0.1652).Within(0.0005));
            Assert.That(RainStreaks.CloudShare(6.25, 45.0), Is.EqualTo(0.1229).Within(0.0005));
            Assert.That(RainStreaks.CloudShare(30.0, 45.0), Is.EqualTo(0.0671).Within(0.0005));
            Assert.That(RainStreaks.CloudShare(50.0, 45.0), Is.EqualTo(0.0540).Within(0.0005));
            Assert.That(RainStreaks.CloudShare(6.25, 20.0), Is.EqualTo(0.0902).Within(0.0005));
            Assert.That(RainStreaks.CloudShare(6.25, -10.0), Is.EqualTo(RainStreaks.CloudShare(6.25, 0.0)), "under the horizon the sun adds nothing");
            // The published overcasts lie on it: a nimbostratus's 0.16 at 2.8 mm/h, dark stratus's 0.10 at 11.
            Assert.That(RainStreaks.CloudShare(2.8, 45.0), Is.EqualTo(0.16).Within(0.002));
            Assert.That(RainStreaks.CloudShare(11.0, 45.0), Is.EqualTo(0.10).Within(0.002));
            Assert.That(RainStreaks.SceneLuminance(6.25, 45.0), Is.EqualTo(491.5).Within(0.5));
            Assert.That(RainStreaks.SceneLuminance(30.0, 45.0), Is.EqualTo(268.6).Within(0.5));
            Assert.That(RainStreaks.ExposureS(6.25, 45.0), Is.EqualTo(1.017e-3).Within(2e-6));
            Assert.That(RainStreaks.ExposureS(30.0, 45.0), Is.EqualTo(1.861e-3).Within(3e-6));
            Assert.That(RainStreaks.ExposureS(30.0, 20.0), Is.EqualTo(6.650e-3).Within(2e-5));
            Assert.That(RainStreaks.ExposureS(6.25, 0.0), Is.EqualTo(RollingShutter.MaxExposureS));
            Assert.That(RainStreaks.ExposureS(6.25, -30.0), Is.EqualTo(RollingShutter.MaxExposureS));
            Assert.That(RainStreaks.ExposureS(6.25, 7.3), Is.EqualTo(RollingShutter.MaxExposureS), "the shutter's end from 7.40° down");
            Assert.That(RainStreaks.ExposureS(6.25, 7.5), Is.LessThan(RollingShutter.MaxExposureS));
            foreach (double rate in new[] { 2.5, 6.25, 30.0, 50.0 })
            {
                double last = RollingShutter.MaxExposureS;
                for (int sun = -10; sun <= 90; sun++)
                {
                    double t = RainStreaks.ExposureS(rate, sun);
                    Assert.That(t, Is.LessThanOrEqualTo(last), $"{rate} mm/h, sun {sun}°: a higher sun never lengthens the exposure");
                    last = t;
                }
            }
            for (double rate = 3.0; rate <= 50.0; rate += 1.0)
                Assert.That(RainStreaks.ExposureS(rate, 45.0), Is.GreaterThan(RainStreaks.ExposureS(rate - 0.5, 45.0)), $"{rate} mm/h: a heavier rain's cloud is darker");
        }

        [Test]
        public void SunnyHasNoDrops()
        {
            Assert.That(Bins(0.0), Is.Empty);
        }

        [Test]
        public void TheBinsCarryTheFlightsRate()
        {
            foreach (double rate in new[] { 2.5, 6.25, 10.0, 30.0, 50.0 })
            {
                RainBin[] bins = Bins(rate);
                Assert.That(bins.Length, Is.EqualTo(12));
                double carried = 0.0;
                for (int b = 0; b < bins.Length; b++)
                {
                    carried += bins[b].Density * bins[b].Fall * bins[b].MeanVolume;
                    Assert.That(bins[b].Count, Is.EqualTo(bins[b].Density * Math.Pow(bins[b].Side, 3)).Within(0.5), $"{rate} mm/h, bin {b}");
                    if (b > 0)
                        Assert.That(bins[b].Reach, Is.GreaterThan(bins[b - 1].Reach), "a larger drop shows further");
                }
                Assert.That(carried * 3.6e6, Is.EqualTo(rate).Within(1e-9 * rate), $"{rate} mm/h");
            }
            // The design's table (3.4): the drops in the windows, and a 1 mm drop's reach, 2.1 m per mm.
            Assert.That(Total(Bins(6.25)), Is.EqualTo(98425.0).Within(1.0).Percent);
            Assert.That(Total(Bins(30.0)), Is.EqualTo(313877.0).Within(1.0).Percent);
            Assert.That(Total(Bins(50.0)), Is.EqualTo(468977.0).Within(1.0).Percent);
            Assert.That(Bins(30.0)[4].D1, Is.EqualTo(1.0));
            Assert.That(Bins(30.0)[4].Reach, Is.EqualTo(2.10).Within(0.01));
            Assert.That(Bins(30.0)[4].Density, Is.EqualTo(396.92).Within(0.5));
            Assert.That(Bins(30.0)[7].Fall, Is.EqualTo(6.42).Within(0.01));
        }

        static double Total(RainBin[] bins)
        {
            double sum = 0.0;
            foreach (RainBin b in bins)
                sum += b.Count;
            return sum;
        }

        [Test]
        public void ADropShowsToWhereItsPeakMeetsTheGrain()
        {
            double reach = RainStreaks.Reach(1e-3, 0.0, 0.0, Sigma);
            Assert.That(reach, Is.EqualTo(2.10).Within(0.01));
            Assert.That(RainStreaks.Peak(1e-3, reach, 0.0, 0.0, Sigma), Is.EqualTo(RainStreaks.Grain).Within(1e-6));
            // Far off it is the feed's sample alone: D / (2 σ_s √(2 ε)).
            Assert.That(RainStreaks.Reach(6e-3, 0.0, 0.0, Sigma), Is.EqualTo(6e-3 / (2.0 * Sigma * Math.Sqrt(2.0 * RainStreaks.Grain))).Within(0.1));
            Assert.That(RainStreaks.LineRad(Focal, Aspect), Is.EqualTo(3.914e-3).Within(1e-6));
            Assert.That(Sigma, Is.EqualTo(1.598e-3).Within(1e-6));
        }

        [Test]
        public void FasterFlightAndALongerExposureThinTheStreak()
        {
            // A 2 mm drop 45° off the nose: its fall across the line of sight, plus the flight's speed times sin 45°.
            double fall = FallA - FallB * Math.Exp(-FallC * 2.0);
            double hover = fall, fast = Math.Sqrt(fall * fall + 200.0);
            // 0.781 ms: a 2.8 mm/h rain's cloud with the sun 45° up, on the meter's surface (the hand numbers' day); 1/50 s: dusk.
            const double day = 0.781e-3;
            double dusk = RainStreaks.ExposureS(6.25, 0.0);
            Assert.That(RainStreaks.ExposureS(2.8, 45.0), Is.EqualTo(day).Within(3e-6));

            Assert.That(RainStreaks.Peak(2e-3, 1.0, hover, day, Sigma), Is.EqualTo(0.1256).Within(0.002));
            Assert.That(RainStreaks.Peak(2e-3, 1.0, fast, day, Sigma), Is.EqualTo(0.0607).Within(0.002));
            Assert.That(RainStreaks.Reach(2e-3, hover, day, Sigma), Is.EqualTo(4.15).Within(0.03));
            Assert.That(RainStreaks.Reach(2e-3, fast, day, Sigma), Is.EqualTo(3.90).Within(0.03));

            // At 1/50 s the same drop is a 13 cm streak under the grain past 0.41 m (the visibility falls with the exposure).
            Assert.That(RainStreaks.Peak(2e-3, 1.0, hover, dusk, Sigma), Is.LessThan(RainStreaks.Grain));
            Assert.That(RainStreaks.Reach(2e-3, hover, dusk, Sigma), Is.EqualTo(0.41).Within(0.03));
            Assert.That(RainStreaks.Reach(2e-3, fast, dusk, Sigma), Is.LessThan(0.1));
        }

        [Test]
        public void ADropNearTheLensIsAsWideAsThePupilsBlur()
        {
            // Design 3b.8: focused far, the lens blurs a drop over the pupil's width in the drop's own plane, at any distance.
            // A 0.5 mm drop 3 cm off: a footprint of 0.295 mm, 5.9 field lines wide at half its height, and still 0.36 of a
            // sample. The drops are drawn from RainStreaks.NearestM, inside the render's near plane (FlightScene's 5 cm).
            double sigma = Math.Sqrt(RainStreaks.Sigma2(0.5e-3, 0.03, Sigma));
            Assert.That(sigma, Is.EqualTo(0.2947e-3).Within(1e-7));
            Assert.That(sigma, Is.GreaterThan(RainStreaks.PupilDiameterM / 4.0), "never under the pupil's own blur");
            Assert.That(2.355 * sigma / 0.03 / RainStreaks.LineRad(Focal, Aspect), Is.EqualTo(5.9).Within(0.05));
            Assert.That(RainStreaks.Peak(0.5e-3, 0.03, 0.0, 0.0, Sigma), Is.EqualTo(0.360).Within(0.001));
            Assert.That(RainStreaks.NearestM, Is.EqualTo(0.01));
            Assert.That(RainStreaks.Reach(0.5e-3, 0.0, 0.0, Sigma), Is.GreaterThan(RainStreaks.NearestM), "the nearest drops are over the cut");
        }

        [Test]
        public void ADropsShareOfThePictureIsItsSolidAngle()
        {
            // Summed over a grid of pixels across the ray, the drop's coverage is its disc, πa², still or moving: the
            // exposure and the speed only spread it along the streak (Garg and Nayar's eq. 17 over the whole streak).
            const double a = 1e-3, sigma = 3e-3, step = sigma / 4.0;
            foreach ((double speed, double exposure) in new[] { (0.0, 1e-3), (10.0, 2e-3), (20.0, 20e-3) })
            {
                double path = speed * exposure, sum = 0.0;
                int nx = (int)Math.Ceiling((0.5 * path + 6.0 * sigma) / step), ny = (int)Math.Ceiling(6.0 * sigma / step);
                for (int i = -nx; i <= nx; i++)
                    for (int j = -ny; j <= ny; j++)
                    {
                        // The pixel at (x, y) across the ray; the drop passes y from it, abreast of it at x / speed.
                        double x = i * step, y = j * step;
                        double miss2 = speed > 0.0 ? y * y : x * x + y * y, abreast = speed > 0.0 ? x / speed : 0.0;
                        sum += RainStreaks.Coverage(a, sigma * sigma, miss2, speed, -0.5 * exposure - abreast, 0.5 * exposure - abreast) * step * step;
                    }
                Assert.That(sum, Is.EqualTo(Math.PI * a * a).Within(0.5).Percent, $"{speed} m/s over {exposure * 1e3} ms");
            }
        }

        [Test]
        public void ErfIsAbramowitzAndSteguns()
        {
            Assert.That(RainStreaks.Erf(0.0), Is.EqualTo(0.0).Within(3e-7));
            Assert.That(RainStreaks.Erf(0.5), Is.EqualTo(0.5204998778).Within(3e-7));
            Assert.That(RainStreaks.Erf(1.0), Is.EqualTo(0.8427007929).Within(3e-7));
            Assert.That(RainStreaks.Erf(2.0), Is.EqualTo(0.9953222650).Within(3e-7));
            Assert.That(RainStreaks.Erf(-1.0), Is.EqualTo(-RainStreaks.Erf(1.0)));
            // The share of the exposure: the same through the short-window form and the erf form.
            Assert.That(RainStreaks.TimeShare(0.3, 0.3 + 0.0499), Is.EqualTo(RainStreaks.TimeShare(0.3, 0.3 + 0.0501)).Within(4e-4));
        }

        [Test]
        public void TheLatticeMovesWithWhatCarriesIt()
        {
            // A window 4 m wide about 100 m: a point carried 1 m on moves a quarter of the window, and wraps.
            Assert.That(RainStreaks.Phase(100.0, 100.0, 4.0), Is.EqualTo(0.5));
            Assert.That(RainStreaks.Phase(101.0, 100.0, 4.0), Is.EqualTo(0.75));
            Assert.That(RainStreaks.Phase(102.5, 100.0, 4.0), Is.EqualTo(0.125));
            Assert.That(RainStreaks.Phase(-1e4, 3e3, 4.0), Is.InRange(0.0, 1.0));
        }
    }
}
