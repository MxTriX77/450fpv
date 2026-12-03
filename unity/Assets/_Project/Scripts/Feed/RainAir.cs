using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Fpv450.Feed
{
    /// <summary>One drawn instant of the rain in the air, as <see cref="RainAir.Frame"/> takes it.</summary>
    public struct RainAirFrame
    {
        /// <summary>The scene camera the drops are drawn on (the flight's; never the feed's output camera).</summary>
        public Camera Camera;

        /// <summary>The flight's time at the drawn instant, s: the drops have fallen and drifted until then.</summary>
        public double TimeS;

        /// <summary>The camera's velocity, world m/s.</summary>
        public Vector3 CameraVelocity;

        /// <summary>The wind at the camera, world m/s: it carries the lattice.</summary>
        public Vector3 WindAtCamera;

        /// <summary>The box the wind's 8 corners are read on: its least corner from the camera and its size, world m.</summary>
        public Vector3 WindBoxMin, WindBoxSize;

        /// <summary>The camera's exposure, s.</summary>
        public double ExposureS;

        /// <summary>Each field row at its own read (the FPV view's field latch); false: every row at the drawn instant.</summary>
        public bool RowTimed;

        /// <summary>The feed that reads this camera's render and the render's coverage in half-widths
        /// (FpvCamera.RenderCoverage); null when none does.</summary>
        public FeedSettings Feed;
        public float RenderCoverage;
    }

    /// <summary>
    /// The rain in the air (w23-storm-and-rain design 3, D-145, VIS-03): the falling drops in front of the flight's camera,
    /// drawn by <c>Shaders/RainAir.shader</c> from the flight's rate and drop spectrum with <see cref="RainStreaks"/>'
    /// numbers, in the render the feed reads. <see cref="Begin"/> at a flight's start makes the size classes for its rate;
    /// <see cref="Frame"/> at each drawn instant hands over the camera, the wind and the exposure; <see cref="End"/> stops
    /// it. A Sunny flight never begins it: no pass is queued and nothing is drawn.
    /// </summary>
    public static class RainAir
    {
        public const string ShaderName = "Hidden/Fpv450/RainAir";

        /// <summary>The wind's samples a frame: the box's corners, index x + 2·y + 4·z.</summary>
        public const int WindCorners = 8;

        static readonly int CameraId = Shader.PropertyToID("_RainCamera"), ReadId = Shader.PropertyToID("_RainRead"),
            LensId = Shader.PropertyToID("_RainLens"), FeedId = Shader.PropertyToID("_RainFeed"),
            WindBoxId = Shader.PropertyToID("_RainWindBox"), WindSizeId = Shader.PropertyToID("_RainWindSize"),
            WindId = Shader.PropertyToID("_RainWind"), ProbeId = Shader.PropertyToID("_RainProbe"),
            SeedId = Shader.PropertyToID("_RainSeed"), BinId = Shader.PropertyToID("_RainBin"),
            BinDropId = Shader.PropertyToID("_RainBinDrop"), PhaseId = Shader.PropertyToID("_RainPhase"),
            ShiftId = Shader.PropertyToID("_RainShift");

        static RainBin[] bins = System.Array.Empty<RainBin>();
        static MaterialPropertyBlock[] blocks;
        static readonly Vector4[] wind = new Vector4[WindCorners];
        static readonly Vector4[] probe = new Vector4[7];
        static Material material;
        static DropsPass pass;
        static bool hooked, carried;
        static Camera camera;
        static double slope, cornerCos, driftX, driftY, driftZ, lastTimeS;
        static float seed;

        /// <summary>True between <see cref="Begin"/> at a rate over 0 and <see cref="End"/>.</summary>
        public static bool On => bins.Length > 0;

        /// <summary>The flight's size classes (empty when off) and the drops in all their windows.</summary>
        public static RainBin[] Bins => bins;
        public static int Drops { get; private set; }

        /// <summary>
        /// A flight's rain: its rate (mm/h; 0 or less ends it, as Sunny), RainPreset's drop scale and fall speed, the
        /// flight's seed and the feed's camera (FeedSettings.Load's when null). False when nothing will be drawn.
        /// </summary>
        public static bool Begin(double rateMmPerHour, double dropScale, double dropExponent, double fallA, double fallB, double fallC,
            ulong flightSeed, FeedSettings feed)
        {
            End();
            if (!(rateMmPerHour > 0.0))
                return false;
            if (feed == null)
                feed = FeedSettings.Load();
            if (feed == null || !Load())
                return false;

            double sigma = RainStreaks.SigmaFeedRad(feed.focalHalfWidths, FeedSettings.Aspect);
            cornerCos = RainStreaks.CornerCos(feed.ShutterCoverage, feed.focalHalfWidths, FeedSettings.Aspect);
            bins = RainStreaks.Bins(rateMmPerHour, dropScale, dropExponent, fallA, fallB, fallC, sigma, cornerCos);
            slope = RainStreaks.Slope(rateMmPerHour, dropScale, dropExponent);
            seed = (uint)((flightSeed ^ (flightSeed >> 32)) & 0xFFFFFF);
            blocks = new MaterialPropertyBlock[bins.Length];
            Drops = 0;
            for (int b = 0; b < bins.Length; b++)
            {
                blocks[b] = new MaterialPropertyBlock();
                Drops += bins[b].Count;
            }
            driftX = driftY = driftZ = 0.0;
            carried = false;
            RenderPipelineManager.beginCameraRendering += Enqueue;
            hooked = true;
            return true;
        }

        /// <summary>Stops the drawing: no hook, no classes. Calling it when off does nothing.</summary>
        public static void End()
        {
            if (hooked)
                RenderPipelineManager.beginCameraRendering -= Enqueue;
            hooked = false;
            bins = System.Array.Empty<RainBin>();
            blocks = null;
            camera = null;
            Drops = 0;
        }

        /// <summary>
        /// The drops at a drawn instant, for the camera's renders until the next: the lattice carried on by the wind at the
        /// camera since the last instant, each class's window about the frustum, the wind at the box's corners
        /// (<see cref="WindCorners"/> of them, world m/s), the exposure and the feed's read, and the scene's ambient probe
        /// as the drops' light.
        /// </summary>
        public static void Frame(in RainAirFrame frame, Vector3[] windCorners)
        {
            if (!On || material == null || frame.Camera == null || windCorners == null || windCorners.Length != WindCorners)
                return;
            camera = frame.Camera;

            // The wind carries the lattice; a step back in time or a jump (a new flight's clock, a long stall) carries nothing.
            double dt = frame.TimeS - lastTimeS;
            if (carried && dt > 0.0 && dt < 1.0)
            {
                driftX += frame.WindAtCamera.x * dt;
                driftY += frame.WindAtCamera.y * dt;
                driftZ += frame.WindAtCamera.z * dt;
            }
            lastTimeS = frame.TimeS;
            carried = true;

            Transform eye = camera.transform;
            Vector3 at = eye.position, forward = eye.forward;
            for (int b = 0; b < bins.Length; b++)
            {
                RainBin bin = bins[b];
                // The window's centre: the ball round the frustum inside the class's reach (design 3.4).
                float ahead = (float)(cornerCos * bin.Reach);
                Vector3 shift = forward * ahead;
                double cx = (double)at.x + shift.x, cy = (double)at.y + shift.y, cz = (double)at.z + shift.z;
                MaterialPropertyBlock block = blocks[b];
                block.SetVector(BinId, new Vector4((float)bin.Side, (float)bin.Reach, (float)bin.Fall, b));
                block.SetVector(BinDropId, new Vector4((float)System.Math.Exp(-slope * bin.D0), (float)System.Math.Exp(-slope * bin.D1), 0f, 0f));
                block.SetVector(PhaseId, new Vector4(
                    (float)RainStreaks.Phase(driftX, cx, bin.Side),
                    (float)RainStreaks.Phase(driftY - bin.Fall * frame.TimeS, cy, bin.Side),
                    (float)RainStreaks.Phase(driftZ, cz, bin.Side), 0f));
                block.SetVector(ShiftId, shift);
            }

            Vector3 v = frame.CameraVelocity;
            material.SetVector(CameraId, new Vector4(v.x, v.y, v.z, (float)frame.ExposureS));
            material.SetVector(ReadId, new Vector4(frame.RowTimed && frame.Feed != null ? 1f : 0f, (float)(RainStreaks.PupilDiameterM / 4.0),
                (float)RainStreaks.Grain, (float)slope));
            FeedSettings feed = frame.Feed;
            material.SetVector(LensId, feed != null
                ? new Vector4(feed.K1, feed.focalHalfWidths, FeedSettings.Aspect, FeedSettings.FieldRows)
                : new Vector4(0f, 1f, FeedSettings.Aspect, FeedSettings.FieldRows));
            material.SetVector(FeedId, feed != null
                ? new Vector4(feed.K1, frame.RenderCoverage, (float)RainStreaks.FeedTaps, (float)RainStreaks.FeedLines)
                : Vector4.zero);
            material.SetVector(WindBoxId, frame.WindBoxMin);
            material.SetVector(WindSizeId, frame.WindBoxSize);
            for (int i = 0; i < WindCorners; i++)
                wind[i] = windCorners[i];
            material.SetVectorArray(WindId, wind);
            Pack(DropLight(RenderSettings.ambientProbe), probe);
            material.SetVectorArray(ProbeId, probe);
            material.SetFloat(SeedId, seed);
        }

        /// <summary>
        /// The drops' light from the scene's ambient probe (design 3.6): each band scaled by
        /// <see cref="RainStreaks.ProbeGain"/>, the drop's kernel on the probe's irradiance over π.
        /// </summary>
        public static SphericalHarmonicsL2 DropLight(SphericalHarmonicsL2 ambient)
        {
            for (int c = 0; c < 3; c++)
                for (int i = 0; i < 9; i++)
                    ambient[c, i] *= (float)RainStreaks.ProbeGain(i == 0 ? 0 : i < 4 ? 1 : 2);
            return ambient;
        }

        /// <summary>A probe as the shader reads it, Unity's own packing of unity_SHAr … unity_SHC: 7 vectors.</summary>
        public static void Pack(SphericalHarmonicsL2 sh, Vector4[] into)
        {
            for (int c = 0; c < 3; c++)
            {
                into[c] = new Vector4(sh[c, 3], sh[c, 1], sh[c, 2], sh[c, 0] - sh[c, 6]);
                into[c + 3] = new Vector4(sh[c, 4], sh[c, 5], sh[c, 6] * 3f, sh[c, 7]);
            }
            into[6] = new Vector4(sh[0, 8], sh[1, 8], sh[2, 8], 1f);
        }

        /// <summary>The shader's DropLight on the CPU: a packed probe along a unit direction, never under 0 (the tests').</summary>
        public static Color Evaluate(Vector4[] packed, Vector3 n)
        {
            var n1 = new Vector4(n.x, n.y, n.z, 1f);
            var n2 = new Vector4(n.x * n.y, n.y * n.z, n.z * n.z, n.z * n.x);
            float c = n.x * n.x - n.y * n.y;
            return new Color(
                Mathf.Max(0f, Vector4.Dot(packed[0], n1) + Vector4.Dot(packed[3], n2) + packed[6].x * c),
                Mathf.Max(0f, Vector4.Dot(packed[1], n1) + Vector4.Dot(packed[4], n2) + packed[6].y * c),
                Mathf.Max(0f, Vector4.Dot(packed[2], n1) + Vector4.Dot(packed[5], n2) + packed[6].z * c), 1f);
        }

        // The shader from the player's WetShaders asset (the editor finds it by name without it).
        static bool Load()
        {
            if (material != null)
                return true;
            WetShaders assets = WetShaders.Load();
            Shader shader = assets != null && assets.rainAir != null ? assets.rainAir : Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[Look] rain: the shader {ShaderName} is missing; no drop is drawn in the air");
                return false;
            }
            material = new Material(shader) { name = "RainAir", hideFlags = HideFlags.HideAndDontSave };
            return true;
        }

        // On the flight's camera alone: its window, wind and exposure are that camera's.
        static void Enqueue(ScriptableRenderContext context, Camera rendering)
        {
            if (!On || material == null || camera == null || rendering != camera)
                return;
            ScriptableRenderer renderer = rendering.GetUniversalAdditionalCameraData()?.scriptableRenderer;
            if (renderer == null)
                return;
            pass ??= new DropsPass();
            pass.Material = material;
            pass.Blocks = blocks;
            pass.Classes = bins;
            renderer.EnqueuePass(pass);
        }

        sealed class DropsPass : ScriptableRenderPass
        {
            public Material Material;
            public MaterialPropertyBlock[] Blocks;
            public RainBin[] Classes;

            public DropsPass()
            {
                profilingSampler = new ProfilingSampler("RainAir");
                // After the sky and before the transparents: the props' blur and the fiber draw over the drops. In URP's
                // intermediate colour (linear light), as the rain's extinction, against the camera's own depth.
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                requiresIntermediateTexture = true;
            }

            sealed class Data
            {
                public Material Material;
                public MaterialPropertyBlock[] Blocks;
                public RainBin[] Classes;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.activeDepthTexture.IsValid() || resources.isActiveTargetBackBuffer || Blocks == null)
                    return;
                using (var builder = renderGraph.AddRasterRenderPass<Data>("Rain in the air", out var data, profilingSampler))
                {
                    data.Material = Material;
                    data.Blocks = Blocks;
                    data.Classes = Classes;
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite); // blended over the render
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                    {
                        // One quad of 6 vertices (two triangles) per drop, one draw per size class.
                        for (int b = 0; b < d.Classes.Length && b < d.Blocks.Length; b++)
                            if (d.Classes[b].Count > 0)
                                ctx.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 0, MeshTopology.Triangles, 6, d.Classes[b].Count, d.Blocks[b]);
                    });
                }
            }
        }
    }
}
