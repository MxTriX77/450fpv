using System;
using System.Numerics;
using NUnit.Framework;

namespace Fpv450.Feed.Tests
{
    // fpv-camera (p7e-camera-feel 1.3): the rolling-shutter read and the exposure's blur, from the camera's rotations alone.
    public class RollingShutterTests
    {
        const double PixelsPerRad = 960 * 1.005; // the render at the centre: 960 px a half-width × f (design 5)
        const double DegToRad = Math.PI / 180;

        // The camera turning about y at rate rad/s, against the field's reference instant, at the history's samples.
        static Quaternion[] Turning(double rate)
        {
            var q = new Quaternion[RollingShutter.Samples];
            for (int i = 0; i < q.Length; i++)
            {
                double t = (i - RollingShutter.SampleLead) * RollingShutter.SampleUs - RollingShutter.ReferenceUs;
                q[i] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(rate * t * 1e-6));
            }
            return q;
        }

        // A swing of amplitudeDeg·sin(2π·hz·(t − zeroUs)) about axis (t µs of the field's time), against the camera at the
        // field's reference instant, at the history's samples.
        static Quaternion[] Swinging(Vector3 axis, double amplitudeDeg, double hz, double zeroUs)
        {
            var q = new Quaternion[RollingShutter.Samples];
            double reference = Swing(amplitudeDeg, hz, RollingShutter.ReferenceUs - zeroUs);
            for (int i = 0; i < q.Length; i++)
            {
                double t = (i - RollingShutter.SampleLead) * RollingShutter.SampleUs;
                q[i] = Quaternion.CreateFromAxisAngle(axis, (float)((Swing(amplitudeDeg, hz, t - zeroUs) - reference) * DegToRad));
            }
            return q;
        }

        static double Swing(double amplitudeDeg, double hz, double us) => amplitudeDeg * Math.Sin(2 * Math.PI * hz * us * 1e-6);

        // The most the history's 1 ms steps, blended linearly, miss a swing by: A·ω²·h²/8, degrees.
        static double BlendDeg(double amplitudeDeg, double hz) => amplitudeDeg * Math.Pow(2 * Math.PI * hz * 1e-3, 2) / 8;

        // A row's one tap is half the shortest exposure before its read.
        static double TapUs(int row) => RollingShutter.RowReadUs(row) - 0.5 * RollingShutter.MinExposureS * 1e6;

        // The turn about the optical axis (+z: the body's forward, the lens's at 0° uptilt), degrees: the twist of q's
        // swing-twist split about z.
        static double TwistDeg(Quaternion q) => 2 * Math.Atan2(q.Z, q.W) / DegToRad;

        // Where the picture's centre looks after q, against where it looked before: the angle off +z, and its signed turn
        // about x, degrees.
        static double CentreDeg(Quaternion q)
        {
            Vector3 c = Vector3.Transform(Vector3.UnitZ, q);
            return Math.Atan2(Math.Sqrt((double)c.X * c.X + (double)c.Y * c.Y), c.Z) / DegToRad;
        }

        static double CentreAboutXDeg(Quaternion q)
        {
            Vector3 c = Vector3.Transform(Vector3.UnitZ, q);
            return Math.Atan2(-c.Y, c.Z) / DegToRad;
        }

        [Test]
        public void TheRowsAreReadAtPalsLines()
        {
            Assert.That(RollingShutter.RowReadUs(0), Is.EqualTo(1632));
            Assert.That(RollingShutter.ReferenceUs, Is.EqualTo(10784));
            Assert.That(RollingShutter.RowReadUs(RollingShutter.Rows - 1), Is.EqualTo(19936));
        }

        // fpv-camera's "A turn skews the field": 300 °/s in yaw turns the first line's read against the last's by 5.49°.
        [Test]
        public void ATurnSkewsTheField()
        {
            var shutter = new RollingShutter();
            shutter.Build(Turning(300 * DegToRad), RollingShutter.MinExposureS, PixelsPerRad);
            double skew = RollingShutter.Angle(shutter.TapOf(0, 0), shutter.TapOf(RollingShutter.Rows - 1, 0)) / DegToRad;
            TestContext.WriteLine($"first to last line: {skew:F3}°");
            Assert.That(skew, Is.EqualTo(300 * 286 * 64e-6).Within(0.01 * 300 * 286 * 64e-6));
            double middle = RollingShutter.Angle(shutter.TapOf(RollingShutter.Rows / 2, 0), Quaternion.Identity);
            Assert.That(middle, Is.LessThan(300 * DegToRad * RollingShutter.MinExposureS), "the middle line is read at the reference, less half its exposure");
            Assert.That(shutter.Turning, Is.True);
        }

        // fpv-camera's "Daylight stays crisp": the unmeasured light and the daylight's are 1/8192 s, one tap at 300 °/s.
        [Test]
        public void DaylightStaysCrisp()
        {
            Assert.That(RollingShutter.ExposureS(0), Is.EqualTo(1.0 / 8192).Within(1e-12));
            Assert.That(RollingShutter.ExposureS(4096), Is.EqualTo(1.0 / 8192).Within(1e-12));
            var shutter = new RollingShutter();
            shutter.Build(Turning(300 * DegToRad), RollingShutter.ExposureS(0), PixelsPerRad);
            for (int r = 0; r < RollingShutter.Rows; r++) Assert.That(shutter.TapsOf(r), Is.EqualTo(1), "row " + r);
        }

        // fpv-camera's "Night smears": 8 cd/m² or less is 1/50 s, and 100 °/s spreads 8 taps over each row's 20 ms.
        [Test]
        public void NightSmears()
        {
            Assert.That(RollingShutter.ExposureS(8), Is.EqualTo(RollingShutter.MaxExposureS));
            Assert.That(RollingShutter.ExposureS(1), Is.EqualTo(RollingShutter.MaxExposureS));
            Assert.That(RollingShutter.ExposureS(1e9f), Is.EqualTo(RollingShutter.MinExposureS));
            double rate = 100 * DegToRad;
            var shutter = new RollingShutter();
            shutter.Build(Turning(rate), RollingShutter.ExposureS(8), PixelsPerRad);
            for (int r = 0; r < RollingShutter.Rows; r += 13)
            {
                Assert.That(shutter.TapsOf(r), Is.EqualTo(RollingShutter.Taps), "row " + r);
                double spread = RollingShutter.Angle(shutter.TapOf(r, 0), shutter.TapOf(r, RollingShutter.Taps - 1));
                Assert.That(spread, Is.EqualTo(rate * 0.02 * 7 / 8).Within(1e-4), "the first and last taps 17.5 ms apart");
            }
        }

        // w23-storm-and-rain design 3b.5: the light as drawn sets the exposure. Sunlight with the sun 45° up is the stand-in's
        // to 2.4 %; under a rain cloud the same sun is 0.78 ms, and a 300 °/s turn sweeps 4 taps a row.
        [Test]
        public void TheDrawnLightSetsTheExposure()
        {
            Assert.That(RollingShutter.SceneLuminance(45, 1), Is.EqualTo(4000.8).Within(0.5));
            Assert.That(RollingShutter.ExposureS((float)RollingShutter.SceneLuminance(45, 1)), Is.EqualTo(125.0e-6).Within(0.1e-6));
            Assert.That(RollingShutter.ExposureS((float)RollingShutter.SceneLuminance(20, 1)), Is.EqualTo(327.8e-6).Within(0.2e-6));
            double rain = RollingShutter.ExposureS((float)RollingShutter.SceneLuminance(45, 0.16));
            Assert.That(rain, Is.EqualTo(781.1e-6).Within(0.2e-6));
            var shutter = new RollingShutter();
            shutter.Build(Turning(300 * DegToRad), rain, PixelsPerRad);
            for (int r = 0; r < RollingShutter.Rows; r += 13) Assert.That(shutter.TapsOf(r), Is.EqualTo(4), "row " + r);

            // The shutter's end, 1/50 s under 25 cd/m²: the clear sky's with the sun 0.65° under the horizon.
            Assert.That(RollingShutter.ExposureS(25.1f), Is.LessThan(RollingShutter.MaxExposureS));
            Assert.That(RollingShutter.ExposureS(24.9f), Is.EqualTo(RollingShutter.MaxExposureS));
            Assert.That(RollingShutter.ExposureS((float)RollingShutter.SceneLuminance(-0.6, 1)), Is.LessThan(RollingShutter.MaxExposureS));
            Assert.That(RollingShutter.ExposureS((float)RollingShutter.SceneLuminance(-0.7, 1)), Is.EqualTo(RollingShutter.MaxExposureS));

            // A night is never 0, which would read as unmeasured and take the daylight's exposure.
            Assert.That((float)RollingShutter.SceneLuminance(-40, 1), Is.GreaterThan(0f));
            Assert.That(RollingShutter.ExposureS((float)RollingShutter.SceneLuminance(-40, 0.16)), Is.EqualTo(RollingShutter.MaxExposureS));
        }

        // w23-storm-and-rain design 3b.9: the AE meters its frame, and an overcast's sky is 4.2 times the meter's surface.
        [Test]
        public void AnOvercastSkyInTheFrameShortensTheExposure()
        {
            Assert.That(RollingShutter.OvercastFrame(0), Is.EqualTo(2.600).Within(0.001), "level: half the picture is sky");
            Assert.That(RollingShutter.OvercastFrame(-17), Is.EqualTo(1.562).Within(0.001));
            Assert.That(RollingShutter.OvercastFrame(-RollingShutter.PictureHalfHeightDeg), Is.EqualTo(1.0), "the horizon at the picture's top");
            Assert.That(RollingShutter.OvercastFrame(-90), Is.EqualTo(1.0));
            Assert.That(RollingShutter.OvercastFrame(90), Is.EqualTo(7.911).Within(0.002), "the zenith's band");
            double last = 1.0;
            for (int pitch = -40; pitch <= 90; pitch++)
            {
                double frame = RollingShutter.OvercastFrame(pitch);
                Assert.That(frame, Is.GreaterThanOrEqualTo(last), $"pitch {pitch}°: more sky never darkens the frame");
                last = frame;
            }
            // A 30 mm/h rain's cloud with the sun 45° up, 268.6 cd/m² on the meter's surface: 1.86 ms looking at the ground,
            // 0.72 ms level.
            Assert.That(RollingShutter.ExposureS((float)(268.6 * RollingShutter.OvercastFrame(0))), Is.EqualTo(0.716e-3).Within(2e-6));
        }

        // fpv-camera's "A still drone shows a still picture".
        [Test]
        public void AStillCameraReadsTheReference()
        {
            var shutter = new RollingShutter();
            shutter.Build(Turning(0), RollingShutter.MaxExposureS, PixelsPerRad);
            Assert.That(shutter.Turning, Is.False);
            for (int r = 0; r < RollingShutter.Rows; r++)
            {
                Assert.That(shutter.TapsOf(r), Is.EqualTo(1));
                Assert.That(RollingShutter.Angle(shutter.TapOf(r, 0), Quaternion.Identity), Is.LessThan(1e-9));
            }
            shutter.Clear();
            Assert.That(shutter.TapsOf(0), Is.EqualTo(1));
            Assert.That(shutter.TapOf(0, 0), Is.EqualTo(Quaternion.Identity));
        }

        // rate-loop-margins' "A 10 Hz roll twists a field" and "A 5 Hz roll twists half as much" (w26-pid-wobble design 8): a
        // roll of 0.20° crossing zero at the field's reference instant turns each row about the optical axis by the roll at
        // its read, unsmoothed, so the first row against the last by 2·A·sin(π·f·286·64 µs): 0.2175° at 10 Hz, 0.1134° at
        // 5 Hz (tools/feedbench/handcalc/roll_twist.py). The picture's centre stays where it is.
        [TestCase(10.0, 0.218)]
        [TestCase(5.0, 0.113)]
        public void ARollTwistsTheFieldAboutItsCentre(double hz, double twistDeg)
        {
            const double amplitude = 0.20;
            var shutter = new RollingShutter();
            shutter.Build(Swinging(Vector3.UnitZ, amplitude, hz, RollingShutter.ReferenceUs), RollingShutter.MinExposureS, PixelsPerRad);
            double twist = TwistDeg(shutter.TapOf(RollingShutter.Rows - 1, 0)) - TwistDeg(shutter.TapOf(0, 0));
            TestContext.WriteLine($"{hz} Hz: the first row against the last {twist:F5}°");
            Assert.That(twist, Is.EqualTo(twistDeg).Within(0.005));
            for (int r = 0; r < RollingShutter.Rows; r++)
            {
                Assert.That(shutter.TapsOf(r), Is.EqualTo(1), "row " + r);
                Assert.That(TwistDeg(shutter.TapOf(r, 0)), Is.EqualTo(Swing(amplitude, hz, TapUs(r) - RollingShutter.ReferenceUs)).Within(BlendDeg(amplitude, hz)), "row " + r + ": the roll at its read");
                Assert.That(CentreDeg(shutter.TapOf(r, 0)), Is.LessThan(0.001), "row " + r + ": the centre still");
            }
        }

        // rate-loop-margins' "A pitch bob moves the centre": a 0.30° pitch at 5 Hz over the ten fields of its cycle. The scene
        // is rendered with the camera at each field's reference instant and each row turned from it, so a row's centre looks
        // along the pitch at its read: it moves by the pitch itself, up to 0.2999° (the bob's peaks fall in the field
        // blanking, 0.84 ms from a read; roll_twist.py), and nothing turns about the optical axis.
        [Test]
        public void APitchBobMovesTheCentre()
        {
            const double amplitude = 0.30, hz = 5, fieldUs = 20000;
            var shutter = new RollingShutter();
            double most = 0;
            for (int field = 0; field < 10; field++)
            {
                double zero = RollingShutter.ReferenceUs - field * fieldUs; // the bob crosses zero at field 0's reference
                shutter.Build(Swinging(Vector3.UnitX, amplitude, hz, zero), RollingShutter.MinExposureS, PixelsPerRad);
                var reference = Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(Swing(amplitude, hz, RollingShutter.ReferenceUs - zero) * DegToRad));
                for (int r = 0; r < RollingShutter.Rows; r++)
                {
                    Quaternion tap = shutter.TapOf(r, 0);
                    double centre = CentreAboutXDeg(reference * tap);
                    Assert.That(centre, Is.EqualTo(Swing(amplitude, hz, TapUs(r) - zero)).Within(BlendDeg(amplitude, hz) + 1e-6), $"field {field} row {r}: the pitch at its read");
                    Assert.That(TwistDeg(tap), Is.EqualTo(0).Within(1e-6), $"field {field} row {r}: no turn about the axis");
                    most = Math.Max(most, Math.Abs(centre));
                }
            }
            TestContext.WriteLine($"the centre's furthest over the cycle: {most:F5}°");
            Assert.That(most, Is.EqualTo(0.30).Within(0.001));
        }
    }
}
