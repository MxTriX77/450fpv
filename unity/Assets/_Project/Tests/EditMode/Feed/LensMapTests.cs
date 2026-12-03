using System;
using NUnit.Framework;

namespace Fpv450.Feed.Tests
{
    /// <summary>
    /// The water on the lens as the feed's lens pass reads it (w21-rain-on-camera 1.2, FEED-13): a drop's cap on the map, its
    /// contact line and its slopes against the cap's geometry written again here; a trail's pearls holding the trail's water;
    /// the entrance pupil's depth putting the picture's corner bundle at the clear radius. Run by Unity's EditMode and by
    /// <c>dotnet test tools/feedtests</c>; the drawing itself is the rendered stills' (Fpv450.RainFields).
    /// A steep lens (w23-storm-and-rain 1.6, D-147's coated lens): which lens is one, and its map holding each cap as its
    /// sphere, past a hemisphere as well.
    /// </summary>
    public sealed class LensMapTests
    {
        // The physics' LensSpec: 4.5 mm clear, an 8 mm dome, water receding at 20°.
        const float Clear = 0.0045f, Dome = 0.008f, Receding = 20f * (float)Math.PI / 180f;

        static LensMap Map() => new LensMap(Clear, Dome, Receding);

        // The texel nearest lens (x, y), m.
        static int At(float x, float y)
        {
            float texel = 2f * Clear / LensMap.Size;
            int i = (int)Math.Floor((x + Clear) / texel), j = (int)Math.Floor((y + Clear) / texel);
            return (j * LensMap.Size + i) * 4;
        }

        static float TexelCentre(float x)
        {
            float texel = 2f * Clear / LensMap.Size;
            return -Clear + ((float)Math.Floor((x + Clear) / texel) + 0.5f) * texel;
        }

        [Test]
        public void ADryMapHoldsNoWater()
        {
            LensMap m = Map();
            Assert.That(m.Wet, Is.False);
            for (int i = 0; i < m.Texels.Length; i += 4)
                Assert.That(m.Texels[i] < -0.5f && m.Texels[i + 1] == 0f && m.Texels[i + 2] == 0f, "texel " + i / 4);
            m.Add(new LensBlob { X = 0f, Y = 0f, Radius = 0f, Height = 0f });
            Assert.That(m.Wet, Is.False, "a drop with no water draws nothing");
        }

        /// A round cap at rest: positive inside its contact line and negative past it, its surface level at the top and as
        /// steep as the receding angle at the line, its slope pointing down and away from its centre, its curvature 1/R.
        [Test]
        public void ARoundDropIsItsCap()
        {
            LensMap m = Map();
            float r = 1.5e-3f, h = r * (float)Math.Tan(Receding / 2), cx = 0.5e-3f, cy = -0.3e-3f;
            m.Add(new LensBlob { X = cx, Y = cy, Radius = r, Height = h, Elongation = 1f, AxisX = 1f, AxisY = 0f });
            Assert.That(m.Wet && m.Drops == 1, Is.True);

            int centre = At(cx, cy);
            Assert.That(m.Texels[centre], Is.GreaterThan(1.3f), "deep in the water at its centre (mm)");
            Assert.That(Math.Abs(m.Texels[centre + 1]) + Math.Abs(m.Texels[centre + 2]), Is.LessThan(0.01f), "level at the top");
            float R = (r * r + h * h) / (2 * h);
            Assert.That(m.Texels[centre + 3], Is.EqualTo(1e-3f / R).Within(1e-4f), "curvature 1/R, 1/mm");

            // Along +X from the centre: the signed distance falls through 0 at the line, the slope is the cap's.
            for (float x = 0.2e-3f; x < r + 0.15e-3f; x += 0.1e-3f)
            {
                float px = TexelCentre(cx + x), py = TexelCentre(cy), dx = px - cx, dy = py - cy, rho = (float)Math.Sqrt(dx * dx + dy * dy);
                int t = At(cx + x, cy);
                Assert.That(m.Texels[t], Is.EqualTo((r - rho) * 1e3f).Within(0.03f), $"the line's distance at {x * 1e3f:0.0} mm");
                float slope = (float)Math.Sqrt(m.Texels[t + 1] * m.Texels[t + 1] + m.Texels[t + 2] * m.Texels[t + 2]);
                float on = Math.Min(rho, r), expect = on / (float)Math.Sqrt(R * R - on * on); // |dz/dρ| of the sphere
                Assert.That(slope, Is.EqualTo(expect).Within(0.01f), $"the slope at {x * 1e3f:0.0} mm");
                Assert.That(m.Texels[t + 1] * dx + m.Texels[t + 2] * dy, Is.LessThan(0f), "down and away from the centre");
            }
            int rim = At(cx + r - 0.02e-3f, cy);
            float rimSlope = (float)Math.Sqrt(m.Texels[rim + 1] * m.Texels[rim + 1] + m.Texels[rim + 2] * m.Texels[rim + 2]);
            Assert.That(rimSlope, Is.EqualTo((float)Math.Tan(Receding)).Within(0.02f), "as steep as the receding angle at the line");
            Assert.That(m.Texels[At(cx + r + 0.6e-3f, cy)], Is.LessThan(-0.5f), "dry past the feather");
        }

        /// A sliding drop is longer along its axis and narrower across it, over the same area, at the same height: steeper
        /// across than along.
        [Test]
        public void AnElongatedDropIsLongAlongItsAxis()
        {
            LensMap m = Map();
            float r = 1.2e-3f, h = r * (float)Math.Tan(Receding / 2), e = 2f;
            float ax = 0.6f, ay = 0.8f; // its axis, unit
            m.Add(new LensBlob { X = 0f, Y = 0f, Radius = r, Height = h, Elongation = e, AxisX = ax, AxisY = ay });
            float a = r * (float)Math.Sqrt(e), b = r / (float)Math.Sqrt(e);
            Assert.That(m.Texels[At(0.9f * a * ax, 0.9f * a * ay)], Is.GreaterThan(0f), "in the water near its long end");
            Assert.That(m.Texels[At(-1.15f * b * ay, 1.15f * b * ax)], Is.LessThan(0f), "dry past its short end");
            int along = At(0.7f * a * ax, 0.7f * a * ay), across = At(-0.7f * b * ay, 0.7f * b * ax);
            float sAlong = (float)Math.Sqrt(m.Texels[along + 1] * m.Texels[along + 1] + m.Texels[along + 2] * m.Texels[along + 2]);
            float sAcross = (float)Math.Sqrt(m.Texels[across + 1] * m.Texels[across + 1] + m.Texels[across + 2] * m.Texels[across + 2]);
            Assert.That(sAcross, Is.GreaterThan(1.5f * sAlong), "steeper across than along");
        }

        /// A trail's stretch is drawn as the pearls its film gathers into: each a cap at the receding angle, evenly along it,
        /// their water the stretch's, spaced at Plateau–Rayleigh's wavelength of the rivulet the water makes.
        [Test]
        public void ATrailsFilmGathersIntoPearlsHoldingItsWater()
        {
            LensMap m = Map();
            var f = new LensFilm { X0 = -2e-3f, Y0 = 1e-3f, X1 = 2e-3f, Y1 = 1e-3f, Width = 2e-3f, Film = 4e-6f };
            m.Add(f);
            Assert.That(m.Wet, Is.True);
            double t = Receding, s = Math.Sin(t), section = (t - s * Math.Cos(t)) / (4 * s * s);
            double water = f.Width * f.Film, width = Math.Sqrt(water / section), length = 4e-3;
            int n = Math.Max(1, (int)Math.Round(length / (LensMap.PearlWavelength * width)));
            Assert.That(m.Pearls, Is.EqualTo(n));
            double tanHalf = Math.Tan(t / 2), shape = Math.PI / 6 * tanHalf * (3 + tanHalf * tanHalf);
            double r = Math.Pow(water * length / n / shape, 1.0 / 3.0);
            TestContext.Progress.WriteLine($"a 4 µm film 2 mm wide over 4 mm: a {width * 1e3:0.000} mm rivulet, {n} pearls of {r * 1e3:0.000} mm radius, " +
                                           $"{length / n * 1e3:0.00} mm apart");
            Assert.That(n * shape * r * r * r, Is.EqualTo(water * length).Within(1e-6).Percent, "the pearls hold the film's water");
            for (int j = 0; j < n; j++)
            {
                float x = f.X0 + (j + 0.5f) / n * (f.X1 - f.X0);
                Assert.That(m.Texels[At(x, f.Y0)], Is.EqualTo((float)r * 1e3f).Within(0.04f), $"pearl {j} at its place");
            }
            Assert.That(m.Texels[At(0f, f.Y0 + 3f * (float)r + 0.3e-3f)], Is.LessThan(-0.5f), "dry beside the row");
        }

        /// The entrance pupil's depth: every ray of the picture's corner bundle, the pupil's width, meets the dome within the
        /// clear radius and the outermost just at it; the picture's centre bundle stays near the axis.
        [Test]
        public void ThePupilsDepthPutsTheCornerBundleAtTheClearRadius()
        {
            float k1 = 0.33f, f = 1.005f;
            float depth = LensMap.PupilDepth(Clear, Dome, k1, f);
            TestContext.Progress.WriteLine($"entrance pupil {LensMap.PupilRadiusM * 2e3f:0.00} mm across, {depth * 1e3f:0.000} mm behind the apex");
            Assert.That(depth, Is.EqualTo(3.81e-3f).Within(0.02e-3f), "the note's hand number");
            double py = 9.0 / 16.0, sc = 1 + k1 * (1 + py * py), dx = sc, dy = py * sc, dz = f, n = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double far = 0;
            for (int k = 0; k < 360; k++)
            {
                double a = 2 * Math.PI * k / 360;
                Assert.That(LensMap.Dome(LensMap.PupilRadiusM * Math.Cos(a), LensMap.PupilRadiusM * Math.Sin(a), -depth, dx / n, dy / n, dz / n, Dome,
                    out double qx, out double qy), Is.True);
                far = Math.Max(far, Math.Sqrt(qx * qx + qy * qy));
            }
            Assert.That(far, Is.EqualTo(Clear).Within(0.01e-3), "the corner bundle reaches the clear radius");
            Assert.That(LensMap.Dome(0, 0, -depth, 0, 0, 1, Dome, out double cx, out double cy) && cx == 0 && cy == 0, Is.True, "the axis at the apex");
        }

        // --- a steep lens (w23-storm-and-rain 1.6) ------------------------------------------------------------------------

        // 1.5's coating: fresh it recedes at 97° and advances at 109°; worn out, 29° and 79°.
        const float Deg = (float)Math.PI / 180f, Fresh = 97f * Deg, FreshAdvancing = 109f * Deg, Worn = 29f * Deg, WornAdvancing = 79f * Deg;
        const float Texel = 2f * Clear / LensMap.Size;

        // The cell lens (x, y) lies in on a steep map (two texels side by side): its first texel, and its centre, m.
        static int Cell(float x, float y, out float kx, out float ky)
        {
            int i = (int)Math.Floor((x + Clear) / Texel) & ~1, j = (int)Math.Floor((y + Clear) / Texel);
            kx = -Clear + (i + 1) * Texel;
            ky = -Clear + (j + 0.5f) * Texel;
            return (j * LensMap.Size + i) * 4;
        }

        static int Cell(float x, float y) => Cell(x, y, out _, out _);

        static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        // A round cap at angle theta over a patch of radius r, as the physics gives it: tan(theta/2) = Height/Radius.
        static LensBlob Blob(float x, float y, float r, float theta) =>
            new LensBlob { X = x, Y = y, Radius = r, Height = r * (float)Math.Tan(theta / 2), Elongation = 1f, AxisX = 1f, AxisY = 0f };

        // How far past its outline a steep map writes a cap of sphere radius R, its centre zc over the glass: where a ray
        // leaning 30° can still meet it, a ray's share of the pupil and half a cell's diagonal (LensMap.Sphere, written again).
        static float Margin(float R, float zc, float outline)
        {
            float lean = 0.5f * R + zc > 0 ? Math.Max(0f, (R + 0.5f * zc) / 0.8660254f - outline) : 0f;
            return lean + LensMap.SampleRadiusM + 1.12f * Texel;
        }

        /// A lens is steep from the receding angle at which a resting cap's rim can reflect a ray of the picture: the critical
        /// angle less the steepest ray in the water, found again here over the picture's border and the pupil's rim. Bare glass
        /// is under it, every coating over it, and a cap past a hemisphere is taken.
        [Test]
        public void ALensIsSteepFromTheAngleItsRestingCapsReflect()
        {
            float k1 = 0.33f, f = 1.005f;
            double depth = LensMap.PupilDepth(Clear, Dome, k1, f), steepest = 0;
            for (int s = 0; s < 400; s++)
            {
                double t = s / 100.0, px, py; // the picture's border, half-widths, y down
                if (t < 1) { px = -1 + 2 * t; py = -9.0 / 16; }
                else if (t < 2) { px = 1; py = -9.0 / 16 + (t - 1) * 9 / 8; }
                else if (t < 3) { px = 1 - 2 * (t - 2); py = 9.0 / 16; }
                else { px = -1; py = 9.0 / 16 - (t - 3) * 9 / 8; }
                double sc = 1 + k1 * (px * px + py * py), dx = px * sc, dy = -py * sc, dz = f, n = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                for (int k = 0; k < 72; k++)
                {
                    double a = 2 * Math.PI * k / 72;
                    if (!LensMap.Dome(LensMap.PupilRadiusM * Math.Cos(a), LensMap.PupilRadiusM * Math.Sin(a), -depth, dx / n, dy / n, dz / n, Dome,
                        out double qx, out double qy)) Assert.Fail("a ray of the picture misses the dome");
                    // The glass's outward normal there is the point from the dome's centre over its radius.
                    double qz = Math.Sqrt((double)Dome * Dome - qx * qx - qy * qy);
                    steepest = Math.Max(steepest, Math.Acos((qx * dx + qy * dy + qz * dz) / (n * Dome)));
                }
            }
            double inWater = Math.Asin(Math.Sin(steepest) / LensMap.WaterIndex), critical = Math.Asin(1 / LensMap.WaterIndex);
            TestContext.Progress.WriteLine($"the steepest ray {steepest / Deg:0.00}° from the glass's normal, {inWater / Deg:0.00}° in the water; critical {critical / Deg:0.00}°; " +
                                           $"a resting cap's rim reflects from {(critical - inWater) / Deg:0.00}°");
            Assert.That(steepest / Deg, Is.EqualTo(28.74).Within(0.05), "the design's hand number");
            Assert.That(LensMap.SteepFrom / Deg, Is.EqualTo((critical - inWater) / Deg).Within(0.05), "steep from the angle a resting cap's rim reflects");

            Assert.That(Map().Steep, Is.False, "bare glass, receding at 20°");
            Assert.That(new LensMap(Clear, Dome, LensMap.SteepFrom - 1e-4f).Steep, Is.False);
            Assert.That(new LensMap(Clear, Dome, LensMap.SteepFrom).Steep, Is.True);
            foreach (float angle in new[] { Worn, WornAdvancing, Fresh, FreshAdvancing })
                Assert.That(new LensMap(Clear, Dome, angle).Steep, Is.True, $"a coating receding at {angle / Deg:0}°");
            Assert.Throws<ArgumentException>(() => new LensMap(Clear, Dome, 0f));
            Assert.Throws<ArgumentException>(() => new LensMap(Clear, Dome, (float)Math.PI), "no cap at 180°");
        }

        /// A dry steep map holds no cap in any cell, and a drop with no water draws nothing.
        [Test]
        public void ADrySteepMapHoldsNoCap()
        {
            var m = new LensMap(Clear, Dome, Fresh);
            int Held()
            {
                int held = 0;
                foreach (float t in m.Texels)
                    if (t != 0f) held++;
                return held;
            }
            Assert.That(m.Wet, Is.False);
            Assert.That(Held(), Is.Zero, "every cell dry");
            m.Add(new LensBlob { X = 0f, Y = 0f, Radius = 0f, Height = 0f });
            Assert.That(m.Wet || Held() > 0, Is.False, "a drop with no water draws nothing");
            m.Add(Blob(0f, 0f, 0.5e-3f, Fresh));
            Assert.That(m.Wet && Held() > 0, Is.True);
            m.Clear();
            Assert.That(m.Wet || m.Drops > 0 || Held() > 0, Is.False, "dried");
        }

        /// A bead past a hemisphere is held as its sphere: taller than its patch is wide, its centre over the glass, its
        /// outline the equator. Cells over the dry glass under its overhang hold it, cells out to its reach hold it from
        /// outside, and past that the glass is dry.
        [Test]
        public void ABeadIsItsSphere()
        {
            var m = new LensMap(Clear, Dome, Fresh);
            float r = 1.2e-3f, cx = 0.6e-3f, cy = -0.4e-3f;
            LensBlob bead = Blob(cx, cy, r, FreshAdvancing); // a drop set down gently rests at the advancing angle
            m.Add(bead);
            Assert.That(m.Wet && m.Drops == 1, Is.True);
            float h = bead.Height, R = (r * r + h * h) / (2 * h), zc = h - R;
            Assert.That(h, Is.GreaterThan(r), "past a hemisphere the cap is taller than its patch is wide");
            Assert.That(R, Is.EqualTo(r / (float)Math.Sin(FreshAdvancing)).Within(1e-8f), "the sphere's radius, r/sin θ");
            Assert.That(zc, Is.EqualTo(-R * (float)Math.Cos(FreshAdvancing)).Within(1e-8f).And.GreaterThan(0f), "its centre over the glass, −R·cos θ");

            // Under its centre: the sphere, in mm, and the cell's place inside the equator.
            int c = Cell(cx, cy, out float kx, out float ky);
            Assert.That(m.Texels[c], Is.EqualTo((cx - kx) * 1e3f).Within(1e-4f), "the cap's centre from the cell's, X");
            Assert.That(m.Texels[c + 1], Is.EqualTo((cy - ky) * 1e3f).Within(1e-4f), "and Y");
            Assert.That(m.Texels[c + 2], Is.EqualTo(zc * 1e3f).Within(1e-4f), "the sphere's centre over the glass");
            Assert.That(m.Texels[c + 3], Is.EqualTo(r * 1e3f).Within(1e-4f), "the patch's radius");
            Assert.That(new[] { m.Texels[c + 4], m.Texels[c + 5], m.Texels[c + 6] }, Is.EqualTo(new[] { 1f, 0f, 1f }), "a round cap is not stretched");
            Assert.That(m.Texels[c + 7], Is.EqualTo((R - Hypot(cx - kx, cy - ky)) * 1e3f).Within(1e-3f), "inside the equator by R less its distance");

            // Between the contact line and the equator: dry glass under the overhang, inside the outline.
            float under = 0.5f * (r + R);
            c = Cell(cx, cy + under, out kx, out ky);
            float away = Hypot(cx - kx, cy - ky);
            Assert.That(away, Is.GreaterThan(r).And.LessThan(R), "the cell's centre lies under the overhang");
            Assert.That(m.Texels[c + 3], Is.EqualTo(r * 1e3f).Within(1e-4f), "it holds the bead");
            Assert.That(m.Texels[c + 7], Is.EqualTo((R - away) * 1e3f).Within(1e-3f).And.GreaterThan(0f), "inside its outline");

            // Past the equator, within the reach of a leaning ray: held, from outside. Past the reach: dry.
            float margin = Margin(R, zc, R);
            Assert.That(margin, Is.GreaterThan(0.3f * R), "a ray leaning 30° meets a 109° bead from a third of its radius out");
            c = Cell(cx + R + 0.5f * margin, cy);
            Assert.That(m.Texels[c + 3], Is.EqualTo(r * 1e3f).Within(1e-4f), "held within its reach");
            Assert.That(m.Texels[c + 7], Is.LessThan(0f), "from outside its outline");
            c = Cell(cx + R + margin + 2.5f * Texel, cy);
            for (int k = 0; k < 8; k++) Assert.That(m.Texels[c + k], Is.Zero, "dry past its reach");
        }

        /// On a steep lens a cap under 90° is the same sphere with its centre under the glass, its outline the contact line,
        /// and no reach for a leaning ray under 60°: a worn coating's resting cap, and its steeper one at the advancing angle.
        [Test]
        public void ACapUnderAHemisphereKeepsItsContactLine()
        {
            foreach (float theta in new[] { Worn, WornAdvancing })
            {
                var m = new LensMap(Clear, Dome, Worn);
                float r = 1.0e-3f, cx = -0.3e-3f, cy = 0.2e-3f;
                LensBlob cap = Blob(cx, cy, r, theta);
                m.Add(cap);
                float h = cap.Height, R = (r * r + h * h) / (2 * h), zc = h - R;
                int c = Cell(cx, cy, out float kx, out float ky);
                Assert.That(m.Texels[c + 2], Is.EqualTo(zc * 1e3f).Within(2e-4f).And.LessThan(0f), "the sphere's centre under the glass");
                Assert.That(m.Texels[c + 3], Is.EqualTo(r * 1e3f).Within(1e-4f));
                Assert.That(m.Texels[c + 7], Is.EqualTo((r - Hypot(cx - kx, cy - ky)) * 1e3f).Within(1e-3f), "inside the contact line by r less its distance");
                // The sphere the pass takes from the cell, √(patch² + centre²), is the cap's.
                Assert.That(Hypot(m.Texels[c + 3], m.Texels[c + 2]), Is.EqualTo(R * 1e3f).Within(1e-3f * R * 1e3f));
                float margin = Margin(R, zc, r);
                if (theta == Worn) Assert.That(margin, Is.EqualTo(LensMap.SampleRadiusM + 1.12f * Texel).Within(1e-9f), "no ray from dry glass meets a 29° cap");
                c = Cell(cx, cy - r - 0.4f * margin);
                Assert.That(m.Texels[c + 3] > 0 && m.Texels[c + 7] < 0, Is.True, "held just past its line, from outside");
                c = Cell(cx, cy - r - margin - 1.5f * Texel);
                Assert.That(m.Texels[c + 3], Is.Zero, "dry past its reach");
            }
        }

        /// A sliding drop's cap, the round cap over an elliptical patch, is the round cap's sphere in its own stretched frame:
        /// the stretch shortens along the axis and widens across it by √e, keeps areas, and puts the patch's ends at the
        /// patch's radius.
        [Test]
        public void AStretchedCapIsItsSphereInItsOwnFrame()
        {
            var m = new LensMap(Clear, Dome, Worn);
            float r = 0.9e-3f, e = 2f, ax = 0.6f, ay = 0.8f, theta = 40f * Deg;
            m.Add(new LensBlob { X = 0f, Y = 0f, Radius = r, Height = r * (float)Math.Tan(theta / 2), Elongation = e, AxisX = ax, AxisY = ay });
            float se = (float)Math.Sqrt(e), a = r * se, b = r / se;
            int c = Cell(0f, 0f);
            float m11 = m.Texels[c + 4], m12 = m.Texels[c + 5], m22 = m.Texels[c + 6];
            Assert.That(m11 * m22 - m12 * m12, Is.EqualTo(1f).Within(1e-5f), "it keeps areas");
            Assert.That(new[] { m11 * ax + m12 * ay, m12 * ax + m22 * ay }, Is.EqualTo(new[] { ax / se, ay / se }).Within(1e-5f), "shorter along the axis by √e");
            Assert.That(new[] { -m11 * ay + m12 * ax, -m12 * ay + m22 * ax }, Is.EqualTo(new[] { -ay * se, ax * se }).Within(1e-5f), "wider across it by √e");

            // Its long end and its short end, each 5 % inside the patch: both in the water, at 0.95 r in the cap's frame.
            foreach ((float x, float y) in new[] { (0.95f * a * ax, 0.95f * a * ay), (-0.95f * b * ay, 0.95f * b * ax) })
            {
                c = Cell(x, y, out float kx, out float ky);
                Assert.That(m.Texels[c + 3], Is.EqualTo(r * 1e3f).Within(1e-4f), "the patch's radius in its frame is the equal-area one");
                float ox = m.Texels[c], oy = m.Texels[c + 1]; // the cap's centre from the cell's, mm
                Assert.That(new[] { ox, oy }, Is.EqualTo(new[] { -kx * 1e3f, -ky * 1e3f }).Within(1e-4f));
                float rho = Hypot(m.Texels[c + 4] * ox + m.Texels[c + 5] * oy, m.Texels[c + 5] * ox + m.Texels[c + 6] * oy);
                Assert.That(rho, Is.EqualTo(0.95f * r * 1e3f).Within(2f * Texel * 1e3f), "at 0.95 r in the cap's frame, within a cell");
                Assert.That(m.Texels[c + 7], Is.GreaterThan(-0.08f).And.LessThan(0.2f), "near the outline, within a cell");
            }
            Assert.That(m.Water(LensMap.Size / 2 + (int)(0.8f * a * ax / Texel), LensMap.Size / 2 + (int)(0.8f * a * ay / Texel), out _), Is.True, "in the water toward its long end");
            Assert.That(m.Water(LensMap.Size / 2 - (int)(1.3f * b * ay / Texel), LensMap.Size / 2 + (int)(1.3f * b * ax / Texel), out _), Is.False, "dry past its short end");
        }

        /// Where two caps reach one cell, the cell keeps the one whose outline is the nearer.
        [Test]
        public void TheNearerCapKeepsACell()
        {
            var m = new LensMap(Clear, Dome, Fresh);
            float r1 = 0.4e-3f, r2 = 0.3e-3f, x1 = -0.5e-3f, x2 = 0.5e-3f;
            m.Add(Blob(x1, 0f, r1, Fresh));
            m.Add(Blob(x2, 0f, r2, Fresh));
            Assert.That(m.Drops, Is.EqualTo(2));
            // The dry glass between them, 0.29 mm wide: its left belongs to the first bead, its right to the second.
            int c = Cell(-0.02e-3f, 0f, out float kx, out _);
            Assert.That(m.Texels[c], Is.EqualTo((x1 - kx) * 1e3f).Within(1e-4f), "the first bead's centre");
            Assert.That(m.Texels[c + 3], Is.EqualTo(r1 * 1e3f).Within(1e-4f));
            c = Cell(0.12e-3f, 0f, out kx, out _);
            Assert.That(m.Texels[c], Is.EqualTo((x2 - kx) * 1e3f).Within(1e-4f), "the second bead's centre");
            Assert.That(m.Texels[c + 3], Is.EqualTo(r2 * 1e3f).Within(1e-4f));
        }

        /// A trail on a coating gathers into pearls by the same laws at any angle: caps at the receding angle, here past a
        /// hemisphere, holding the stretch's water, each held as its sphere.
        [Test]
        public void ASteepTrailsPearlsHoldItsWater()
        {
            var m = new LensMap(Clear, Dome, Fresh);
            var f = new LensFilm { X0 = -2e-3f, Y0 = 1e-3f, X1 = 2e-3f, Y1 = 1e-3f, Width = 2e-3f, Film = 4e-6f };
            m.Add(f);
            Assert.That(m.Wet, Is.True);
            double t = Fresh, s = Math.Sin(t), section = (t - s * Math.Cos(t)) / (4 * s * s);
            double water = f.Width * f.Film, width = Math.Sqrt(water / section), length = 4e-3;
            int n = Math.Max(1, (int)Math.Round(length / (LensMap.PearlWavelength * width)));
            Assert.That(m.Pearls, Is.EqualTo(n));
            double tanHalf = Math.Tan(t / 2), shape = Math.PI / 6 * tanHalf * (3 + tanHalf * tanHalf);
            double r = Math.Pow(water * length / n / shape, 1.0 / 3.0), R = r / s;
            TestContext.Progress.WriteLine($"a 4 µm film 2 mm wide over 4 mm at 97°: a {width * 1e3:0.000} mm rivulet (section {section:0.0000} w²), {n} pearls of " +
                                           $"{r * 1e3:0.000} mm patch radius, {R * 1e3:0.000} mm spheres, {length / n * 1e3:0.00} mm apart");
            Assert.That(section, Is.EqualTo(0.4603).Within(0.0005), "the design's hand number");
            Assert.That(n * shape * r * r * r, Is.EqualTo(water * length).Within(1e-6).Percent, "the pearls hold the film's water");
            for (int j = 0; j < n; j++)
            {
                float x = f.X0 + (j + 0.5f) / n * (f.X1 - f.X0);
                int c = Cell(x, f.Y0);
                Assert.That(m.Texels[c + 3], Is.EqualTo((float)r * 1e3f).Within(1e-3f), $"pearl {j}'s patch");
                Assert.That(m.Texels[c + 2], Is.EqualTo((float)(r * tanHalf - R) * 1e3f).Within(1e-3f).And.GreaterThan(0f), $"pearl {j}'s sphere, its centre over the glass");
            }
            Assert.That(m.Texels[Cell(0f, f.Y0 + 1e-3f) + 3], Is.Zero, "dry beside the row");
        }

        /// A bench's picture of the glass reads either kind of map through Water: in the water or not, and how steep the
        /// surface is there, from level at a cap's top to 1 at a bare lens's rim or a bead's equator.
        [Test]
        public void WaterReadsEitherMap()
        {
            LensMap bare = Map(), steep = new LensMap(Clear, Dome, Fresh);
            float r = 1.5e-3f, cx = 0.5e-3f, cy = -0.3e-3f;
            bare.Add(Blob(cx, cy, r, Receding));
            steep.Add(Blob(cx, cy, r, Fresh));
            float R = r / (float)Math.Sin(Fresh);
            int Column(float x) => (int)Math.Floor((x + Clear) / Texel);
            foreach ((LensMap m, float edge, string name) in new[] { (bare, r, "a bare lens"), (steep, R, "a steep lens") })
            {
                Assert.That(m.Water(Column(cx), Column(cy), out float top), Is.True, name);
                Assert.That(top, Is.LessThan(0.1f), name + ": level at the top");
                Assert.That(m.Water(Column(cx + 0.93f * edge), Column(cy), out float rim), Is.True, name);
                Assert.That(rim, Is.GreaterThan(0.85f).And.AtMost(1f), name + ": steepest at its edge");
                Assert.That(m.Water(Column(cx + edge + 3f * Texel), Column(cy), out float past), Is.False, name + ": dry past its edge");
                Assert.That(past, Is.Zero);
            }
            // A bare lens's steepness is its slope over the receding angle's, as the bench drew it before.
            int at = (Column(cy) * LensMap.Size + Column(cx + 0.5f * r)) * 4;
            Assert.That(bare.Water(Column(cx + 0.5f * r), Column(cy), out float half), Is.True);
            Assert.That(half, Is.EqualTo(Hypot(bare.Texels[at + 1], bare.Texels[at + 2]) / (float)Math.Tan(Receding)).Within(1e-6f));
        }

        /// A steep map saved (a bench's lens) loads as it was: steep, with its caps.
        [Test]
        public void ASteepMapSavedLoadsAsItWas()
        {
            var m = new LensMap(Clear, Dome, Fresh);
            m.Add(Blob(0.4e-3f, 0.2e-3f, 0.5e-3f, FreshAdvancing));
            m.Add(new LensFilm { X0 = -2e-3f, Y0 = -1e-3f, X1 = 1e-3f, Y1 = -1e-3f, Width = 2e-3f, Film = 4e-6f });
            string path = System.IO.Path.GetTempFileName();
            try
            {
                m.Save(path);
                LensMap back = LensMap.Load(path);
                Assert.That(back.Steep, Is.True);
                Assert.That(back.RecedingAngle, Is.EqualTo(m.RecedingAngle));
                Assert.That(back.Wet && back.Drops == m.Drops && back.Pearls == m.Pearls, Is.True);
                Assert.That(back.Texels, Is.EqualTo(m.Texels));
            }
            finally
            {
                System.IO.File.Delete(path);
            }
        }
    }
}
