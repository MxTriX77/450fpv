using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fpv450.Feed
{
    /// <summary>
    /// The FPV camera rig (p4-feed design 3, FEED-02, D-017): this camera renders the scene into its own target at
    /// <see cref="FeedSettings.SceneSize"/> with the pinned intrinsics and the lens's extra field of view, and a child
    /// output camera draws the analog feed from it to the screen through <see cref="FeedFeature"/>. URP has no
    /// per-camera render scale, so the render's own size needs its own target, and the output camera carries the feed
    /// to the screen at the screen's size. The feed advances at 50 fields/s, as the Godot feed's
    /// <c>VideoFeed._Process</c> did.
    /// </summary>
    /// <remarks>
    /// The intrinsics: a pinhole of <see cref="FeedSettings.focalHalfWidths"/> half-widths (f ≈ 1.005) at 0° uptilt,
    /// the camera looking straight along this transform's forward, native 16:9 with square pixels. With the lens on,
    /// the render covers <see cref="FeedSettings.Coverage"/> half-widths so the barrel-distorted picture fills to its
    /// corners and spans about 106° across. The rig owns this camera's field of view and target while it runs, and
    /// gives them back when it stops.
    /// </remarks>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class FpvCamera : MonoBehaviour
    {
        /// The feed's field rate: PAL, 50 fields/s (FEED-02, VideoFeed.cs:125).
        public const double FieldsPerSecond = 50.0;

        public FeedSettings settings;
        [Tooltip("Pins the feed to this field for a reproducible still (the Godot feed's --video-field); -1 runs at 50 fields/s.")]
        public int pinnedField = -1;

        /// The feed's causes. Labelled stubs until the physics publishes them (FEED-03).
        public IFeedSignals Signals { get; set; } = new StubFeedSignals();
        /// The scheduler: the place a terminal loss is fired from (<see cref="FeedEvents.TriggerCut"/>).
        public FeedEvents Events { get; private set; }
        /// The receiver's reading of the fiber link (p7d-tether 1.16): its dips and break through <see cref="Events"/>' loss.
        public FeedLink Link { get; private set; }
        /// The camera that draws the feed to the screen; a capture points its target elsewhere.
        public Camera Output { get; private set; }
        public FeedOutput Feed { get; private set; }
        public bool Running => Output != null;

        /// The camera's read (p7e-camera-feel): set before the rig begins to render with the shutter's margin and read each
        /// field through this track (<see cref="UploadShutter"/> after each <see cref="RollingShutter.Build"/>); null, or
        /// the settings' shutter off, renders and reads as before.
        public RollingShutter Shutter { get; set; }

        /// The flight drives the feed's fields (p7e-camera-feel): while true, the rig leaves its field to <see cref="Drive"/>.
        public bool Driven { get; set; }

        /// The analog noise is on (D-078: the pilot's C turns it off for the session; the picture and the OSD stay). Off,
        /// each field's uniforms are <see cref="FeedUniforms.WithoutNoise"/>: no grain, impulses, rolling bars, diagonal
        /// interference, tear or degrade. On, the feed is exactly as before.
        public bool Noise { get; set; } = true;

        /// The render's coverage in half-widths while running: the lens's, plus the shutter's margin with a track.
        public float RenderCoverage { get; private set; }

        Texture2D shutterTrack;

        // The lens's water (w21-rain-on-camera 1.2): the map's texture, made at its first wet field, and the pupil's depth
        // for the glass it was derived for.
        Texture2D lensMap;
        Vector4 pupilFor;
        float pupilDepth;

        Camera fpv;
        RenderTexture scene;
        // The OSD (task 1.4): this field's codes, uploaded once per field as the Godot feed did, and the ROM's atlas.
        Texture2D osdCodes;
        readonly float[] codes = new float[FeedOsd.Cols * FeedOsd.TotalRows];
        int osdField;
        static Texture2D glyphs;
        float savedFov;
        RenderTexture savedTarget;
        double clock;

        // A rig added from code (NoclipFeed) gets its settings and signals after AddComponent, so it begins at Start.
        void OnEnable()
        {
            if (settings != null)
                Begin();
        }

        void Start() => Begin();

        void OnDisable() => End();

        void LateUpdate()
        {
            if (!Running || Driven)
                return;
            clock += Time.deltaTime;
            Step(pinnedField >= 0 ? pinnedField : (int)(clock * FieldsPerSecond));
        }

        /// Puts the feed at the flight's field (p7e-camera-feel), with the rig's own clock left in that field, so the feed
        /// runs on from it once the flight stops driving.
        public void Drive(int field)
        {
            if (!Running)
                return;
            Step(field);
            clock = (field + 0.5) / FieldsPerSecond;
        }

        /// Uploads <see cref="Shutter"/>'s track for the next field pass.
        public void UploadShutter()
        {
            if (shutterTrack == null || Shutter == null)
                return;
            shutterTrack.SetPixelData(Shutter.Track, 0);
            shutterTrack.Apply(false);
        }

        /// The water on the lens (w21-rain-on-camera 1.2, FEED-13) for the next frames: the map uploaded as it is, drawn by
        /// the feed's lens pass ahead of the analog stages. Null or a dry map draws nothing, and the feed is as before.
        public void ShowLens(LensMap map)
        {
            if (!Running)
                return;
            if (map == null || !map.Wet)
            {
                Feed.LensWet = false;
                return;
            }
            if (lensMap == null)
            {
                lensMap = new Texture2D(LensMap.Size, LensMap.Size, TextureFormat.RGBAFloat, false, true)
                {
                    name = "LensMap",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave,
                };
                Feed.LensMap = lensMap;
            }
            lensMap.SetPixelData(map.Texels, 0);
            lensMap.Apply(false);
            var glass = new Vector4(map.ClearRadius, map.CurvatureRadius, settings.K1, settings.focalHalfWidths);
            if (glass != pupilFor)
            {
                pupilFor = glass;
                pupilDepth = LensMap.PupilDepth(map.ClearRadius, map.CurvatureRadius, settings.K1, settings.focalHalfWidths);
                Debug.Log($"[Feed] lens drops: glass {map.ClearRadius * 1e3f:0.00} mm clear, dome {map.CurvatureRadius * 1e3f:0.0} mm, " +
                          $"entrance pupil {2e3f * LensMap.PupilRadiusM:0.00} mm across at {pupilDepth * 1e3f:0.00} mm behind the apex (the picture's corner at the clear radius)");
            }
            Feed.LensGlass = new Vector4(map.ClearRadius * 1e3f, map.CurvatureRadius * 1e3f, LensMap.PupilRadiusM * 1e3f, pupilDepth * 1e3f);
            Feed.LensSteep = map.Steep;
            Feed.LensWet = true;
        }

        /// Starts the rig: the camera's intrinsics and reduced target, the output camera, the scheduler. OnEnable
        /// calls it; an edit-mode capture calls it directly.
        public void Begin()
        {
            if (Running)
                return;
            if (settings == null)
            {
                Debug.LogError($"[Feed] {name}: FpvCamera has no FeedSettings; the feed is off.", this);
                return;
            }
            fpv = GetComponent<Camera>();
            savedFov = fpv.fieldOfView;
            savedTarget = fpv.targetTexture;

            bool shutterOn = Shutter != null && settings.shutter;
            RenderCoverage = shutterOn ? settings.ShutterCoverage : settings.Coverage;
            Vector2Int size = settings.SceneSizeFor(RenderCoverage);
            // With a depth buffer: URP's render graph wants one on a camera target, and warns every frame without it.
            // The feed reads the colour alone (FeedFeature imports it by its identifier).
            scene = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "FpvScene",
                antiAliasing = 1, // MSAA 1× (p1-g1-look-lock-gallery task 1.1)
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            scene.Create();
            fpv.targetTexture = scene;
            fpv.fieldOfView = settings.VerticalFovDeg(RenderCoverage);

            var go = new GameObject("FeedOutput") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            Output = go.AddComponent<Camera>();
            Output.cullingMask = 0;
            Output.clearFlags = CameraClearFlags.SolidColor;
            Output.backgroundColor = Color.black;
            Output.allowHDR = false; // an 8-bit sRGB colour keeps the feed's code values exact
            Output.allowMSAA = false;
            Output.depth = fpv.depth + 1f;
            UniversalAdditionalCameraData data = Output.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;
            // It draws nothing but the feed, so it takes the pipeline's renderer that holds the feed alone, where there is
            // one: the scene renderer's features (High's SSAO) would run on its empty frame (w6-farmland-look 1.2).
            int renderer = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline ? OutputRendererOf(pipeline) : -1;
            if (renderer >= 0)
                data.SetRenderer(renderer);
            Feed = go.AddComponent<FeedOutput>();
            Feed.Settings = settings;
            Feed.Scene = scene;
            Feed.SceneEncoded = false;

            // The OSD's two textures and its grid (VideoFeed.cs:155-159), neither flipped: row 0 at the top.
            osdCodes = new Texture2D(FeedOsd.Cols, FeedOsd.TotalRows, TextureFormat.RFloat, false, true)
            {
                name = "OsdCodes",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            osdField = int.MinValue;
            Feed.OsdCodes = osdCodes;
            Feed.OsdGlyphs = Glyphs();
            Feed.OsdCells = FeedFont.CellCount;
            Feed.OsdCell = new Vector2(FeedOsd.CellW, FeedOsd.CellH);
            Feed.OsdOrigin = new Vector2(FeedOsd.OriginX, FeedOsd.OriginY);

            // The camera's read (p7e-camera-feel): the track's texture, its rows top-down as RollingShutter writes them,
            // read by texel; it starts as the identity, the scene as rendered.
            if (shutterOn)
            {
                shutterTrack = new Texture2D(RollingShutter.RowTexels, RollingShutter.Rows, TextureFormat.RGBAFloat, false, true)
                {
                    name = "ShutterTrack",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave,
                };
                Shutter.Clear();
                UploadShutter();
                Feed.ShutterTrack = shutterTrack;
                Feed.Shutter = new Vector4(1f, settings.focalHalfWidths, RenderCoverage, 0f);
            }

            // The clock runs on from where the rig last stopped, so switching the feed off and on resumes the schedule.
            Events = NewEvents();
            Step(pinnedField >= 0 ? pinnedField : (int)(clock * FieldsPerSecond));
            Debug.Log($"[Feed] FPV camera: {size.x}x{size.y} render, {settings.VerticalFovDeg(RenderCoverage):0.00}° vertical, " +
                      (shutterOn ? $"rolling shutter on ({settings.shutterMarginDeg:0.#}° margin), " : "") +
                      $"picture {settings.PictureHorizontalFovDeg:0.0}° across, lens k1 {settings.K1:0.00}, " +
                      $"field {settings.fieldWidth}x{FeedSettings.FieldRows}, seed {settings.seed}, " +
                      (settings.dropoutTimer ? "Godot's dropout timer (D-085), " : "no dropout timer, ") +
                      (settings.tearWedge ? "Godot's tear wedge (the A/B, D-026), " : "no tear wedge (D-065), ") +
                      (settings.osdChannel ? "the OSD through the channel (p4-feed 1.12). " : "Godot's OSD (the A/B). ") +
                      FeedSignalLog.Describe(Signals));
            Debug.Log($"[Feed] OSD ({Signals.SourceOf(FeedSignal.OsdState).ToString().ToLowerInvariant()}), " +
                      $"{FeedOsd.Cols}x{FeedOsd.Rows} cells of {FeedOsd.CellW * 1920f:0.0}x{FeedOsd.CellH * 1080f:0.0} px at 1920x1080, " +
                      $"{FeedFont.CellCount}-cell ROM, field {Events.Field}: {FeedOsd.Describe(Signals)}");
        }

        /// Stops the rig and gives the camera back.
        public void End()
        {
            if (!Running)
                return;
            fpv.targetTexture = savedTarget;
            fpv.fieldOfView = savedFov;
            DestroyNow(Output.gameObject);
            Output = null;
            Feed = null;
            DestroyNow(osdCodes);
            osdCodes = null;
            if (shutterTrack != null)
                DestroyNow(shutterTrack);
            shutterTrack = null;
            if (lensMap != null)
                DestroyNow(lensMap);
            lensMap = null;
            scene.Release();
            DestroyNow(scene);
            scene = null;
        }

        /// Puts the feed at <paramref name="field"/>, replaying from the seed when it has to go back, and fills this
        /// field's uniforms.
        public void Step(int field)
        {
            if (field < Events.Field)
                Events = NewEvents();
            // The fiber's dips and break (p7d-tether 1.16), read before the next field is stepped.
            string link = Link.Apply(Signals, Events.Loss, Events.Field + 1);
            if (link != null)
                Debug.Log("[Feed] " + link);
            Events.AdvanceTo(field, FeedSignalScale.MotorCurrent(Signals.MotorCurrentTotalA));
            FeedUniforms uniforms = FeedUniforms.From(Events, settings.seed, settings.gain, Signals);
            Feed.Uniforms = Noise ? uniforms : uniforms.WithoutNoise();
            if (Events.Field != osdField)
            {
                osdField = Events.Field;
                (Signals as IFieldOsd)?.BuildOsd(osdField);
                FeedOsd.WriteCodes(Signals, codes);
                osdCodes.SetPixelData(codes, 0);
                osdCodes.Apply(false);
                // The stick overlay (D-084) from the source's latest sample, once a field: never the text's refresh.
                Feed.Sticks = Signals is IOsdSticks sticks ? sticks.OsdSticks : default;
            }
        }

        /// A fresh scheduler from the settings' seed, with Godot's dropout timer (D-085) and its tear wedge (D-065) as
        /// the settings ask.
        FeedEvents NewEvents()
        {
            Link = new FeedLink();
            return new FeedEvents(settings.seed) { DropoutTimer = settings.dropoutTimer, TearWedge = settings.tearWedge };
        }

        /// The index of the pipeline's renderer whose only feature is the feed, or -1 when it has none.
        public static int OutputRendererOf(UniversalRenderPipelineAsset pipeline)
        {
            System.ReadOnlySpan<ScriptableRendererData> list = pipeline.rendererDataList;
            for (int i = 0; i < list.Length; i++)
                if (list[i] != null && list[i].rendererFeatures.Count == 1 && list[i].rendererFeatures[0] is FeedFeature)
                    return i;
            return -1;
        }

        /// The ROM's atlas (FeedFont.BuildAtlas), baked once: R the glyph, G its outline, linear, point-sampled.
        static Texture2D Glyphs()
        {
            if (glyphs != null)
                return glyphs;
            glyphs = new Texture2D(FeedFont.AtlasWidth, FeedFont.CellH, TextureFormat.RG16, false, true)
            {
                name = "OsdGlyphs",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            glyphs.LoadRawTextureData(FeedFont.BuildAtlas());
            glyphs.Apply(false, true);
            return glyphs;
        }

        /// Feeds a fixed frame instead of the render (the still A/B's identical input frame, FEED-00): `encoded` when
        /// it holds sRGB code values, as a PNG read as linear data does.
        public void ShowStill(Texture still, bool encoded)
        {
            Feed.Scene = still;
            Feed.SceneEncoded = encoded;
        }

        static void DestroyNow(Object o)
        {
            if (Application.isPlaying)
                Object.Destroy(o);
            else
                Object.DestroyImmediate(o);
        }
    }
}
