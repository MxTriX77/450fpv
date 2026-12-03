using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Fpv450.App;
using Fpv450.Feed;
using Fpv450.Sim.Wind;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Fpv450
{
    /// <summary>
    /// The rain in the air through the feed (w23-storm-and-rain 1.3, design 3.9): the test range's still view (MapStills.json's
    /// pose) under the range's overcast look with the sun 45° up and at dusk, drawn by the FPV rig through the feed as a flight's
    /// field is (each row at its own read, the camera not turning). For each light: the Sunny view; then Rain and Severe rain at
    /// their classes' middle rates, each wet without the drops and with them in a hover and at 10 and 20 m/s along the nose, in
    /// still air. A line per still in stills.txt: the exposure, the drops in the windows, and what the drops changed against the
    /// same field without them. Then the frame cost: the scene camera's render with and without the drops, interleaved.
    /// Needs graphics (never <c>-nographics</c>); exit code 1 on any error.
    /// <c>-batchmode -quit -executeMethod Fpv450.RainAirStills.Run -out &lt;folder&gt;</c>
    /// </summary>
    public static class RainAirStills
    {
        const string Tag = "[RainAir]";
        const int Width = 1920, Height = 1080, Field = 100;
        const ulong Seed = 1;
        const float YawDeg = 145f, PitchDeg = 9f;
        static readonly Vector3 Position = new Vector3(-178f, 3f, -34f);
        static readonly float[] Speeds = { 0f, 10f, 20f };

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool async = ShaderUtil.allowAsyncCompilation;
            try
            {
                int at = Array.IndexOf(args, "-out");
                if (at < 0 || at + 1 >= args.Length) throw new ArgumentException("usage: -executeMethod Fpv450.RainAirStills.Run -out <folder>");
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("no graphics device: run Unity without -nographics");
                ShaderUtil.allowAsyncCompilation = false;
                string folder = Path.GetFullPath(args[at + 1]);
                Directory.CreateDirectory(folder);
                Capture(folder);
            }
            catch (Exception e)
            {
                Debug.LogError($"{Tag} FAILED: {e.Message}\n{e}");
                EditorApplication.Exit(1);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                RainAir.End();
                WetLook.Restore();
            }
        }

        static void Capture(string folder)
        {
            EditorSceneManager.OpenScene(TestRangeScene.ScenePath, OpenSceneMode.Single);
            foreach (MapGround ground in Object.FindObjectsByType<MapGround>(FindObjectsSortMode.None))
                ground.Draw();
            Camera own = Camera.main;
            if (own != null) own.gameObject.SetActive(false);
            var eye = new GameObject("FpvCamera");
            eye.transform.SetPositionAndRotation(Position, Quaternion.Euler(PitchDeg, YawDeg, 0f));
            Camera camera = eye.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 3000f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;
            camera.enabled = false;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            LookSetup look = Object.FindFirstObjectByType<LookSetup>() ?? throw new InvalidOperationException("the test range has no LookSetup");
            int preset = Array.FindIndex(look.presets, p => p != null && p.name == "overcast");
            if (preset < 0) throw new InvalidOperationException("the range's look has no overcast preset");
            look.Select(preset);
            look.viewCamera = camera;

            FeedSettings settings = Object.Instantiate(FeedSettings.Load());
            settings.hideFlags = HideFlags.DontSave;
            FpvCamera rig = eye.AddComponent<FpvCamera>();
            rig.settings = settings;
            rig.Signals = new StubFeedSignals();
            rig.Shutter = new Feed.RollingShutter(); // the camera not turning: every row read as rendered
            var target = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var drawn = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var bare = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            var calm = new Vector3[RainAir.WindCorners];
            var lines = new List<string>();
            try
            {
                rig.Driven = true;
                rig.Begin();
                if (!rig.Running) throw new InvalidOperationException("the feed's rig did not begin");
                rig.Output.targetTexture = target;
                rig.Step(Field);
                float half = (float)(RainStreaks.WindBoxM / 2);
                var frame = new RainAirFrame
                {
                    Camera = camera,
                    TimeS = Field / FpvCamera.FieldsPerSecond,
                    WindBoxMin = new Vector3(-half, -half, -half),
                    WindBoxSize = new Vector3(2f * half, 2f * half, 2f * half),
                    RowTimed = true,
                    Feed = settings,
                    RenderCoverage = rig.RenderCoverage,
                };
                Vector3 nose = Vector3.ProjectOnPlane(eye.transform.forward, Vector3.up).normalized;
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0}, {1}; battery {2}; quality {3}; the test range from {4} looking {5}° round and {6}° down; field {7}, seed {8}, {9}x{10} through the feed",
                    SystemInfo.graphicsDeviceName, SystemInfo.graphicsDeviceType, SystemInfo.batteryStatus, QualitySettings.names[QualitySettings.GetQualityLevel()],
                    Position, YawDeg, PitchDeg, Field, Seed, Width, Height));

                int stills = 0;
                foreach ((string light, float hour) in new[] { ("day", 12f), ("dusk", 18f) })
                {
                    WetLook.Restore();
                    RainAir.End();
                    look.hour = hour;
                    look.Apply();
                    look.UpdateFog(camera);
                    camera.Render();
                    Shoot(rig, target, bare, Path.Combine(folder, light + "_sunny.png"));
                    foreach ((string name, RainLevel level) in new[] { ("rain", RainLevel.Rain), ("severe", RainLevel.SevereThunderstorm) })
                    {
                        double rate = WetSurfaces.ClassMiddle(level);
                        RainPreset p = RainPreset.Of(level);
                        float sun = look.State.SunElevationDeg;
                        double metered = RainStreaks.SceneLuminance(rate, sun) * RollingShutter.OvercastFrame(-PitchDeg); // as FlightScene.Meter
                        frame.ExposureS = RollingShutter.ExposureS((float)metered);
                        lines.Add(string.Format(CultureInfo.InvariantCulture,
                            "{0}, {1}: the sun {2:0.0}° up, the cloud of {3:0.00} mm/h passes {4:0.000} of the clear sky's light, {5:0.0} cd/m² in the frame, exposure {6:0.000} ms",
                            light, name, sun, rate, RainStreaks.CloudShare(rate, sun), metered, frame.ExposureS * 1e3));
                        WetLook.Apply(WetSurfaces.StateOf(level), WetSurfaces.ExtinctionPerM(level, rate), null); // after the light: the fog's colour
                        RainAir.End();
                        camera.Render();
                        Shoot(rig, target, bare, Path.Combine(folder, $"{light}_{name}_nodrops.png"));
                        foreach (float speed in Speeds)
                        {
                            if (!RainAir.Begin(rate, p.DropScale, p.DropExponent, p.FallA, p.FallB, p.FallC, Seed, settings))
                                throw new InvalidOperationException("the rain in the air did not begin");
                            frame.CameraVelocity = nose * speed;
                            RainAir.Frame(frame, calm);
                            camera.Render();
                            string file = string.Format(CultureInfo.InvariantCulture, "{0}_{1}_{2:00}ms.png", light, name, speed);
                            Shoot(rig, target, drawn, Path.Combine(folder, file));
                            Diff(drawn, bare, out double changed, out double mean, out int most);
                            lines.Add(string.Format(CultureInfo.InvariantCulture,
                                "{0}: {1:0.00} mm/h, {2:0} m/s along the nose, exposure {3:0.000} ms, {4} drops in {5} windows; against the same field without the drops " +
                                "{6:0.00} % of the pixels differ, by {7:0.0} levels on average and {8} at most",
                                file, rate, speed, frame.ExposureS * 1e3, RainAir.Drops, RainAir.Bins.Length, changed * 100, mean, most));
                            Debug.Log($"{Tag} {lines[lines.Count - 1]}");
                            stills++;
                        }
                    }
                }

                // The frame cost by day, the wet look on in both: the drops alone.
                WetLook.Restore();
                RainAir.End();
                look.hour = 12f;
                look.Apply();
                look.UpdateFog(camera);
                foreach ((string name, RainLevel level, double rate) in new[]
                         { ("rain", RainLevel.Rain, WetSurfaces.ClassMiddle(RainLevel.Rain)), ("severe", RainLevel.SevereThunderstorm, WetSurfaces.ClassMiddle(RainLevel.SevereThunderstorm)),
                           ("severe's most", RainLevel.SevereThunderstorm, RainPreset.Of(RainLevel.SevereThunderstorm).RateHi) })
                    foreach (float speed in new[] { 0f, 20f })
                    {
                        frame.ExposureS = RollingShutter.ExposureS(
                            (float)(RainStreaks.SceneLuminance(rate, look.State.SunElevationDeg) * RollingShutter.OvercastFrame(-PitchDeg)));
                        frame.CameraVelocity = nose * speed;
                        lines.Add(Cost(rig, camera, target, frame, calm, settings, name, level, rate, speed));
                        Debug.Log($"{Tag} {lines[lines.Count - 1]}");
                    }

                File.WriteAllLines(Path.Combine(folder, "stills.txt"), lines);
                Debug.Log($"{Tag} {stills} stills with the drops, their dry and wet references and the cost in {folder}");
                if (stills == 0) throw new InvalidOperationException("no still was drawn");
            }
            finally
            {
                RainAir.End();
                WetLook.Restore();
                rig.End();
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(drawn);
                Object.DestroyImmediate(bare);
                Object.DestroyImmediate(settings);
            }
            EditorApplication.Exit(0);
        }

        /// <summary>
        /// The drops' frame cost: the scene camera's render (the FPV render the feed reads), eight per GPU sync so the GPU's work
        /// dominates, without and with the drops interleaved over 15 rounds, each the median; the cost is the difference. Batchmode
        /// wall clock, the editor's; the player's PLT-07 run is <c>-plantbench</c> with and without <c>-rainair 0</c>.
        /// </summary>
        static string Cost(FpvCamera rig, Camera camera, RenderTexture target, RainAirFrame frame, Vector3[] wind, FeedSettings settings,
            string name, RainLevel level, double rate, float speed)
        {
            const int Batch = 8, Rounds = 15;
            RainPreset p = RainPreset.Of(level);
            WetLook.Apply(WetSurfaces.StateOf(level), WetSurfaces.ExtinctionPerM(level, rate), null);
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false, false);
            var samples = new[] { new List<double>(), new List<double>() };
            int drops = 0;
            try
            {
                for (int round = -1; round < Rounds; round++)
                    for (int c = 0; c < 2; c++)
                    {
                        RainAir.End();
                        if (c == 1)
                        {
                            if (!RainAir.Begin(rate, p.DropScale, p.DropExponent, p.FallA, p.FallB, p.FallC, Seed, settings))
                                throw new InvalidOperationException("the rain in the air did not begin");
                            RainAir.Frame(frame, wind);
                            drops = RainAir.Drops;
                        }
                        var watch = Stopwatch.StartNew();
                        for (int i = 0; i < Batch; i++)
                            camera.Render();
                        rig.Output.Render(); // the feed reads the last render: its read-back waits for them all
                        RenderTexture.active = target;
                        one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                        RenderTexture.active = null;
                        if (round >= 0)
                            samples[c].Add(watch.Elapsed.TotalMilliseconds / Batch);
                    }
            }
            finally
            {
                RainAir.End();
                WetLook.Restore();
                Object.DestroyImmediate(one);
            }
            double Median(int c) => samples[c].OrderBy(t => t).ElementAt(Rounds / 2);
            double Spread(int c) => samples[c].OrderBy(t => t).ElementAt(Rounds * 9 / 10) - samples[c].OrderBy(t => t).ElementAt(Rounds / 10);
            return string.Format(CultureInfo.InvariantCulture,
                "cost, {0} at {1:0.00} mm/h, {2:0} m/s, exposure {3:0.000} ms, {4} drops in the windows: the FPV render {5:0.000} ms without the drops " +
                "(p10-p90 {6:0.000}), {7:+0.000;-0.000} ms with them (p10-p90 {8:0.000}); {9} renders a sync, median of {10} interleaved rounds, batchmode wall clock, " +
                "battery {11}",
                name, rate, speed, frame.ExposureS * 1e3, drops, Median(0), Spread(0), Median(1) - Median(0), Spread(1), Batch, Rounds, SystemInfo.batteryStatus);
        }

        static void Shoot(FpvCamera rig, RenderTexture target, Texture2D image, string file)
        {
            rig.Output.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
            image.Apply(false);
            RenderTexture.active = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
        }

        // The share of the picture's pixels the drops changed against the same field without them, their mean change in code
        // levels, and the greatest change of any channel.
        static void Diff(Texture2D drawn, Texture2D bare, out double changed, out double mean, out int most)
        {
            Color32[] a = drawn.GetPixels32(), b = bare.GetPixels32();
            long n = 0, sum = 0;
            most = 0;
            for (int i = 0; i < a.Length; i++)
            {
                int dr = Math.Abs(a[i].r - b[i].r), dg = Math.Abs(a[i].g - b[i].g), db = Math.Abs(a[i].b - b[i].b);
                int d = dr + dg + db;
                if (d == 0) continue;
                n++;
                sum += d;
                most = Math.Max(most, Math.Max(dr, Math.Max(dg, db)));
            }
            changed = (double)n / a.Length;
            mean = n > 0 ? sum / (3.0 * n) : 0;
        }
    }
}
