using System.Linq;
using Fpv450.Feed;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fpv450.Tests.EditMode
{
    /// <summary>
    /// The rain in the air's switch and light (w23-storm-and-rain 1.3, design 3): Sunny begins nothing, a rain begins its
    /// size classes and End leaves none; the ambient probe packed for the shader reads as Unity evaluates it, and the drop's
    /// kernel keeps a uniform sky's light; the shader compiles and the player's asset carries it.
    /// </summary>
    public sealed class RainAirTests
    {
        // RainPreset's numbers (the sim's).
        const double DropScale = 0.895, DropExponent = 0.21, FallA = 9.65, FallB = 10.3, FallC = 0.6;

        static readonly Vector3[] Directions =
        {
            Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.right, Vector3.left,
            new Vector3(0.5f, 0.5f, 0.7071f).normalized, new Vector3(-0.3f, 0.2f, -0.9f).normalized, new Vector3(0.8f, -0.55f, 0.2f).normalized,
        };

        [TearDown]
        public void Clean() => RainAir.End();

        [Test]
        public void SunnyBeginsNothing()
        {
            Assert.That(RainAir.Begin(0.0, DropScale, DropExponent, FallA, FallB, FallC, 1UL, null), Is.False);
            Assert.That(RainAir.On, Is.False);
            Assert.That(RainAir.Bins, Is.Empty);
            Assert.That(RainAir.Drops, Is.EqualTo(0));
        }

        [Test]
        public void ARainBeginsItsClassesAndEndLeavesNone()
        {
            Assert.That(RainAir.Begin(30.0, DropScale, DropExponent, FallA, FallB, FallC, 0x123456789ABCDEF0UL, null), Is.True);
            Assert.That(RainAir.On, Is.True);
            Assert.That(RainAir.Bins.Length, Is.EqualTo(12));
            // The design's table (3.4): 313 900 drops in the windows at 30 mm/h.
            Assert.That((double)RainAir.Drops, Is.EqualTo(313877.0).Within(1.0).Percent);
            RainAir.End();
            Assert.That(RainAir.On, Is.False);
            Assert.That(RainAir.Bins, Is.Empty);
            Assert.That(RainAir.Drops, Is.EqualTo(0));
        }

        [Test]
        public void ThePackedProbeReadsAsUnityEvaluatesIt()
        {
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.2f, 0.3f, 0.4f));
            sh.AddDirectionalLight(new Vector3(0.3f, 0.9f, -0.2f).normalized, new Color(1f, 0.9f, 0.7f), 1.3f);
            sh.AddDirectionalLight(new Vector3(-0.6f, -0.5f, 0.6f).normalized, new Color(0.1f, 0.2f, 0.05f), 0.8f);
            var packed = new Vector4[7];
            RainAir.Pack(sh, packed);
            var expected = new Color[Directions.Length];
            sh.Evaluate(Directions, expected);
            for (int i = 0; i < Directions.Length; i++)
            {
                Color c = RainAir.Evaluate(packed, Directions[i]);
                Assert.That(c.r, Is.EqualTo(Mathf.Max(0f, expected[i].r)).Within(1e-4f), $"red toward {Directions[i]}");
                Assert.That(c.g, Is.EqualTo(Mathf.Max(0f, expected[i].g)).Within(1e-4f), $"green toward {Directions[i]}");
                Assert.That(c.b, Is.EqualTo(Mathf.Max(0f, expected[i].b)).Within(1e-4f), $"blue toward {Directions[i]}");
            }
        }

        [Test]
        public void ADropInAUniformSkyIsAsBrightAsTheSky()
        {
            var sky = new SphericalHarmonicsL2();
            sky.AddAmbientLight(new Color(0.5f, 0.6f, 0.7f));
            var packed = new Vector4[7];
            RainAir.Pack(RainAir.DropLight(sky), packed);
            foreach (Vector3 d in Directions)
            {
                Color c = RainAir.Evaluate(packed, d);
                Assert.That(c.r, Is.EqualTo(0.5f).Within(1e-4f));
                Assert.That(c.g, Is.EqualTo(0.6f).Within(1e-4f));
                Assert.That(c.b, Is.EqualTo(0.7f).Within(1e-4f));
            }
        }

        [Test]
        public void ADropLookingLevelIsHalfSkyAndHalfGround()
        {
            // A sky of 1 over a ground of 0.1, as the look projects its sky on the probe: the drop shows what lies behind it.
            // Level it is their mean, 0.55; up and down the mean plus and less k1·(3/4)·0.9 = 0.516 (the probe's band 1 is the
            // radiance's times 2/3; the step has no band 2).
            SphericalHarmonicsL2 scene = LookModel.Project(e => e >= 0f ? Color.white : new Color(0.1f, 0.1f, 0.1f));
            var packed = new Vector4[7];
            RainAir.Pack(RainAir.DropLight(scene), packed);
            float step = (float)(RainStreaks.Transfer1 / RainStreaks.Transfer0 * 0.75 * 0.9);
            Assert.That(RainAir.Evaluate(packed, Vector3.forward).g, Is.EqualTo(0.55f).Within(0.02f));
            Assert.That(RainAir.Evaluate(packed, Vector3.right).g, Is.EqualTo(0.55f).Within(0.02f));
            Assert.That(RainAir.Evaluate(packed, Vector3.up).g, Is.EqualTo(0.55f + step).Within(0.04f));
            Assert.That(RainAir.Evaluate(packed, Vector3.down).g, Is.EqualTo(0.55f - step).Within(0.04f));
        }

        [Test]
        public void TheShaderCompilesAndThePlayerCarriesIt()
        {
            Shader s = Shader.Find(RainAir.ShaderName);
            Assert.That(s, Is.Not.Null, RainAir.ShaderName);
            ShaderMessage[] errors = ShaderUtil.GetShaderMessages(s).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            Assert.That(ShaderUtil.ShaderHasError(s), Is.False, $"{RainAir.ShaderName}: {string.Join("; ", errors.Select(m => m.message))}");
            WetShaders carried = WetShaders.Load();
            Assert.That(carried, Is.Not.Null);
            Assert.That(carried.rainAir, Is.EqualTo(s), "Settings/Wet/Resources/WetShaders.asset holds the shader for the player");
        }
    }
}
