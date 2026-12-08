using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Fpv450.Feed.Tests
{
    /// <summary>
    /// The FPV camera rig and the feed pass's wiring (p4-feed task 1.2, FEED-02). The rendered checks, the still A/B
    /// and the lens scenario, are batch captures (<c>Fpv450.Feed.FeedCapture</c>); these hold what needs no GPU.
    /// </summary>
    public sealed class FpvCameraTests
    {
        static FeedSettings Asset => AssetDatabase.LoadAssetAtPath<FeedSettings>(FeedSetup.SettingsPath);

        internal static object sink; // the recorder's known-wrong's one object

        /// FEED-02's pinned intrinsics: f ≈ 1.005 half-widths before k1 ≈ 0.33, about 106° across, 16:9.
        [Test]
        public void TheSettingsAreThePinnedIntrinsics()
        {
            FeedSettings s = Asset;
            Assert.That(s, Is.Not.Null, FeedSetup.SettingsPath);
            Assert.That(s.lens, Is.True);
            Assert.That(s.k1, Is.EqualTo(0.33f));
            Assert.That(s.focalHalfWidths, Is.EqualTo(1.005f));
            Assert.That(s.PictureHorizontalFovDeg, Is.EqualTo(106f).Within(0.5f));
            Assert.That(s.seed, Is.EqualTo(1));
        }

        /// The render covers the barrel-distorted picture's corners: 1 + k1 (1 + (9/16)²) half-widths, so its
        /// vertical field of view is 2 atan(coverage · 9/16 / f), and it is 16:9.
        [Test]
        public void TheRenderCoversTheLensCorners()
        {
            FeedSettings s = ScriptableObject.CreateInstance<FeedSettings>();
            try
            {
                Assert.That(s.Coverage, Is.EqualTo(1.4344f).Within(0.0001f));
                Assert.That(s.RenderVerticalFovDeg, Is.EqualTo(77.52f).Within(0.01f));
                Vector2Int size = s.SceneSize;
                Assert.That(size.x / (float)size.y, Is.EqualTo(16f / 9f).Within(0.002f));
                Assert.That(size.x, Is.EqualTo(Mathf.RoundToInt(s.sceneWidth * s.Coverage)));

                // The lens off is the Godot feed's read: no coverage and no distortion in the pass.
                s.lens = false;
                Assert.That(s.Coverage, Is.EqualTo(1f));
                Assert.That(s.LensVector, Is.EqualTo(new Vector4(0f, 1f, 16f / 9f, 0f)));
                Assert.That(s.SceneSize.x, Is.EqualTo(s.sceneWidth));
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        /// p4-feed 1.12: the OSD goes through the analog channel with the picture by default; off is Godot's OSD, which
        /// only the FEED-00 A/B takes (FeedCapture -feedGodot).
        [Test]
        public void TheOsdGoesThroughTheChannelByDefault()
        {
            Assert.That(Asset.osdChannel, Is.True, "the project's settings");
            FeedSettings s = ScriptableObject.CreateInstance<FeedSettings>();
            try
            {
                Assert.That(s.osdChannel, Is.True, "a new settings asset");
            }
            finally
            {
                Object.DestroyImmediate(s);
            }
        }

        /// The rig runs the scheduler at the settings' seed, takes the camera's field of view and target while it
        /// runs, puts the feed on its own output camera, and gives the camera back.
        [Test]
        public void TheRigTakesTheCameraAndGivesItBack()
        {
            var go = new GameObject("FpvCameraTest");
            FeedSettings s = ScriptableObject.CreateInstance<FeedSettings>();
            try
            {
                var camera = go.AddComponent<Camera>();
                camera.fieldOfView = 60f;
                var rig = go.AddComponent<FpvCamera>();
                rig.settings = s;
                rig.Begin();
                Assert.That(rig.Running, Is.True);
                Assert.That(camera.fieldOfView, Is.EqualTo(s.RenderVerticalFovDeg).Within(1e-4f));
                Assert.That(camera.targetTexture, Is.Not.Null);
                Assert.That(new Vector2Int(camera.targetTexture.width, camera.targetTexture.height), Is.EqualTo(s.SceneSize));
                Assert.That(rig.Feed.Scene, Is.SameAs(camera.targetTexture));
                Assert.That(rig.Output.GetComponent<FeedOutput>(), Is.SameAs(rig.Feed));
                Assert.That(rig.Output.cullingMask, Is.EqualTo(0));
                Assert.That(rig.Output.depth, Is.GreaterThan(camera.depth));

                rig.Step(1365);
                Assert.That(rig.Feed.Uniforms.Field, Is.EqualTo(1365f));
                // Godot's timer puts seed 1's first tearing dropout tell here (D-085): the shear, without the wedge.
                Assert.That(new[] { rig.Feed.Uniforms.TearAmp, rig.Feed.Uniforms.LossState, rig.Feed.Uniforms.TearWedge },
                    Is.EqualTo(new[] { 0.6356117f, 0f, 0f }));
                rig.Step(600); // back: replayed from the seed
                Assert.That(rig.Events.Field, Is.EqualTo(600));

                rig.End();
                Assert.That(rig.Running, Is.False);
                Assert.That(camera.fieldOfView, Is.EqualTo(60f));
                Assert.That(camera.targetTexture, Is.Null);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(s);
            }
        }

        /// fpv-camera (p7e-camera-feel 1.5): a rig handed a rolling-shutter track renders with the shutter's margin, reads
        /// each field through the track (the identity until the flight builds one) and steps only where the flight drives
        /// it; with the settings' shutter off it renders and reads as before ("Off reads the scene as before").
        [Test]
        public void ARigWithATrackReadsThroughIt()
        {
            var go = new GameObject("FpvCameraShutterTest");
            FeedSettings s = ScriptableObject.CreateInstance<FeedSettings>();
            try
            {
                var camera = go.AddComponent<Camera>();
                var rig = go.AddComponent<FpvCamera>();
                rig.settings = s;
                rig.Shutter = new RollingShutter();
                rig.Begin();
                Assert.That(s.ShutterCoverage, Is.EqualTo(1.5047f).Within(0.0002f), "1.434 and 4° at f 1.005");
                Assert.That(rig.RenderCoverage, Is.EqualTo(s.ShutterCoverage));
                Assert.That(camera.fieldOfView, Is.EqualTo(s.VerticalFovDeg(s.ShutterCoverage)).Within(1e-4f));
                Assert.That(new Vector2Int(camera.targetTexture.width, camera.targetTexture.height), Is.EqualTo(s.SceneSizeFor(s.ShutterCoverage)));
                Assert.That(rig.Feed.ShutterTrack, Is.Not.Null);
                Assert.That(new Vector2Int(rig.Feed.ShutterTrack.width, rig.Feed.ShutterTrack.height), Is.EqualTo(new Vector2Int(RollingShutter.RowTexels, RollingShutter.Rows)));
                Assert.That(rig.Feed.Shutter, Is.EqualTo(new Vector4(1f, s.focalHalfWidths, s.ShutterCoverage, 0f)));
                Assert.That(rig.Shutter.TapsOf(0), Is.EqualTo(1), "the identity until a track is built");

                rig.Driven = true;
                rig.Drive(700);
                Assert.That(rig.Events.Field, Is.EqualTo(700), "the flight's field");
                rig.End();

                s.shutter = false;
                rig.Begin();
                Assert.That(rig.RenderCoverage, Is.EqualTo(s.Coverage));
                Assert.That(new Vector2Int(camera.targetTexture.width, camera.targetTexture.height), Is.EqualTo(s.SceneSize));
                Assert.That(rig.Feed.ShutterTrack, Is.Null, "the old read");
                rig.End();
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(s);
            }
        }

        /// The noclip camera feeds its angular rate in its own axes (design 4), measured off its pose per frame, even
        /// for a frame's turn far below a degree; every other signal stays its labelled stub, and the log says so.
        [Test]
        public void TheNoclipCameraFeedsItsAngularRate()
        {
            var go = new GameObject("NoclipFeedSignalsTest");
            try
            {
                go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var signals = new NoclipFeedSignals(go.transform);
                signals.Sample(0.004f);
                Assert.That(signals.CameraAngularVelocity, Is.EqualTo(System.Numerics.Vector3.Zero));

                // 0.04° down in a 4 ms frame (10°/s, 250 fps), facing east: a pitch about the camera's own x.
                go.transform.rotation = Quaternion.Euler(0.04f, 90f, 0f);
                signals.Sample(0.004f);
                float rate = 10f * Mathf.Deg2Rad;
                Assert.That(signals.CameraAngularVelocity.X, Is.EqualTo(rate).Within(0.01f * rate));
                Assert.That(signals.CameraAngularVelocity.Y, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(signals.CameraAngularVelocity.Z, Is.EqualTo(0f).Within(1e-3f));

                // 3° right (yaw) in 20 ms: 150°/s about the camera's up.
                go.transform.rotation = Quaternion.Euler(0.04f, 93f, 0f);
                signals.Sample(0.02f);
                Assert.That(signals.CameraAngularVelocity.Length(), Is.EqualTo(150f * Mathf.Deg2Rad).Within(0.01f));
                Assert.That(signals.CameraAngularVelocity.Y, Is.GreaterThan(2.6f));

                foreach (FeedSignal s in (FeedSignal[])System.Enum.GetValues(typeof(FeedSignal)))
                    Assert.That(signals.SourceOf(s), Is.EqualTo(s == FeedSignal.CameraAngularVelocity ? SignalSource.Noclip : SignalSource.Stub), s.ToString());
                StringAssert.Contains("; noclip [CameraAngularVelocity]; physics []", FeedSignalLog.Describe(signals));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// D-078, the pilot's C: with the noise off the rig hands the pass <see cref="FeedUniforms.WithoutNoise"/>, and the
        /// shader has the variant the feature switches to; on, the uniforms are a fresh scheduler's, bit for bit. Turned
        /// off and on every 5 s over a minute, the schedule runs on as if the noise had never been off.
        [Test]
        public void CTakesTheNoiseOutAndPutsItBackUnchanged()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(FeedSetup.ShaderPath);
            Assert.That(shader.keywordSpace.FindKeyword(FeedFeature.NoiseOffKeyword).isValid, Is.True, "the pass's variant");

            var go = new GameObject("FpvCameraNoiseTest");
            FeedSettings s = ScriptableObject.CreateInstance<FeedSettings>();
            try
            {
                go.AddComponent<Camera>();
                var rig = go.AddComponent<FpvCamera>();
                rig.settings = s;
                rig.Begin();
                Assert.That(rig.Noise, Is.True, "on by default");
                var reference = new FeedEvents(s.seed) { DropoutTimer = s.dropoutTimer, TearWedge = s.tearWedge };
                int off = 0;
                for (int field = 1; field <= 3000; field++)
                {
                    rig.Noise = field % 500 >= 250;
                    rig.Step(field);
                    reference.AdvanceTo(field, FeedSignalScale.MotorCurrent(rig.Signals.MotorCurrentTotalA));
                    FeedUniforms expected = FeedUniforms.From(reference, s.seed, s.gain, rig.Signals);
                    Assert.That(rig.Feed.Uniforms, Is.EqualTo(rig.Noise ? expected : expected.WithoutNoise()), "field " + field);
                    off += rig.Noise ? 0 : 1;
                }
                Assert.That(off, Is.EqualTo(1500));
                rig.End();
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(s);
            }
        }

        /// D-084: the rig hands the pass the stick overlay its signals hold, taken once a field with the OSD: each new field
        /// takes the newest, another frame in the same field keeps that field's, and a frame allocates nothing.
        [Test]
        public void TheRigTakesTheSticksAtEveryField()
        {
            var go = new GameObject("FpvCameraSticksTest");
            FeedSettings s = ScriptableObject.CreateInstance<FeedSettings>();
            try
            {
                go.AddComponent<Camera>();
                var rig = go.AddComponent<FpvCamera>();
                rig.settings = s;
                var signals = new StubFeedSignals();
                rig.Signals = signals;
                rig.Begin();
                Assert.That(rig.Feed.Sticks.On, Is.False, "the stub's: off");
                for (int field = 1; field <= 50; field++)
                {
                    float v = field / 50f;
                    FeedSticks sample = FeedSticks.Under(12, 7, 16, v, -v, 1f - v, 0.5f);
                    signals.OsdSticks = sample;
                    rig.Step(field);
                    Assert.That(rig.Feed.Sticks, Is.EqualTo(sample), "field " + field + " takes the newest");
                    signals.OsdSticks = FeedSticks.Under(12, 7, 16, -1f, -1f, -1f, -1f);
                    rig.Step(field);
                    Assert.That(rig.Feed.Sticks, Is.EqualTo(sample), "another frame in field " + field + " keeps its field's");
                }
                // 0 B a frame, read by the test framework's GC.Alloc recorder: on Unity's Mono the per-thread counter misses small
                // allocations (the sim's probe reads 0 B for a 24 B object there, AllocProbeTests' known-wrong), so neither it nor
                // the probe can show 0 B here. The recorder itself is seen to see one object first.
                Assert.That(() => { sink = new object(); }, new UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint(), "the recorder sees one object");
                Assert.That(() => { for (int frame = 0; frame < 1000; frame++) rig.Step(50); },
                    new NUnit.Framework.Constraints.NotConstraint(new UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint()), "0 B over 1000 frames in one field");
                rig.End();
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(s);
            }
        }

        /// Every quality level's URP renderer carries the feed feature with the feed shader, and the shader has its
        /// five blits (the analog chain's three, then the lens's two, w21-rain-on-camera 1.2) at FeedFeature's indices. The
        /// shader is compared as a Unity object (its instance id), not by C# reference: on a first import the active
        /// pipeline's renderer (High) is loaded before Feed.shader is imported, and its feature then holds another C#
        /// wrapper of the same shader (same instance id, GUID and file id).
        [Test]
        public void EveryRendererCarriesTheFeed()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(FeedSetup.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(shader.passCount, Is.EqualTo(5));
            var passes = new Material(shader);
            try
            {
                Assert.That(new[] { FeedFeature.EncodePass, FeedFeature.FieldPass, FeedFeature.OutputPass, FeedFeature.LensScenePass, FeedFeature.LensPass },
                    Is.EqualTo(new[] { passes.FindPass("Encode"), passes.FindPass("Field"), passes.FindPass("Output"), passes.FindPass("LensScene"), passes.FindPass("Lens") }),
                    "each blit at its index");
            }
            finally
            {
                Object.DestroyImmediate(passes);
            }
            foreach (string level in new[] { "Low", "Medium", "High" })
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>($"Assets/_Project/Settings/URP-{level}-Renderer.asset");
                FeedFeature feature = renderer.rendererFeatures.Find(f => f is FeedFeature) as FeedFeature;
                Assert.That(feature, Is.Not.Null, level);
                Assert.That(feature.Shader, Is.EqualTo(shader), level);
                Assert.That(feature.isActive, Is.True, level);
            }
        }

        /// The output camera draws nothing but the feed (w6-farmland-look 1.2): every pipeline has a renderer whose only
        /// feature is the feed, which the rig gives its output camera, and on High it is not the scene's renderer, so
        /// High's SSAO runs on the scene camera alone.
        [Test]
        public void TheOutputCameraHasARendererForTheFeedAlone()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(FeedSetup.ShaderPath);
            foreach (string level in new[] { "Low", "Medium", "High" })
            {
                var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"Assets/_Project/Settings/URP-{level}.asset");
                int output = FpvCamera.OutputRendererOf(pipeline);
                Assert.That(output, Is.GreaterThanOrEqualTo(0), level);
                var feature = (FeedFeature)pipeline.rendererDataList[output].rendererFeatures[0];
                Assert.That(feature.Shader, Is.EqualTo(shader), level); // as a Unity object, not a C# reference: a first import's wrapper differs
                Assert.That(feature.isActive, Is.True, level);
                bool sceneSsao = pipeline.rendererDataList[0].rendererFeatures.Exists(f => f is ScreenSpaceAmbientOcclusion);
                Assert.That(output, sceneSsao ? Is.Not.EqualTo(0) : Is.EqualTo(0), level);
                if (level == "High")
                    Assert.That(sceneSsao, Is.True, "High's scene renderer keeps the friend's SSAO (w6-farmland-look 1.1)");
            }
        }
    }
}
