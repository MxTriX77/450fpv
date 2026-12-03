// The analog feed (p4-feed task 1.2): the Godot feed the pilot chose, `video_feed.gdshader`, ported to one URP pass.
//
// Ported, never merged (D-026, D-027), from the verbatim copy in docs/legacy/video-feed-godot/shaders/video_feed.gdshader.
// `gd:N` after a constant or a block names its line there. The algorithm, constants, hash, draw order and structure are
// Godot's; retuning them is the pilot's call, never the port's. Godot's plumbing becomes three blits (FeedFeature.cs):
//
//   0 Encode  the FPV camera's linear render to sRGB code values. Godot's shader read the screen texture, an 8-bit
//             sRGB-encoded buffer filtered as it is stored, so every constant here (OSD_WHITE, the no-signal blue,
//             the snow levels) is a code value. A frame that is already code values (a PNG) skips this.
//   1 Field   the whole of Godot's fragment() for one PAL field: one row per field line, one column per output
//             column (gd:165-412). Godot ran it per screen pixel, but every term except the vignette and the border
//             is constant along a field line (each reads `line` or `sy`), so this is the same picture at 287 rows.
//   2 Output  the bob deinterlace and the upscale: each screen row shows its field line (gd:169) with the P8 border
//             (gd:415), back to linear for URP.
//
// Two departures, both measured in the still A/B:
//   - the vignette (gd:374) is read at the line's centre `sy` rather than the screen row: within a line it moves by
//     at most 0.03 % (0.07 of a code level), and it has to sit before the P7 clip.
//   - Godot's top-down SCREEN_UV is 1 - Unity's texcoord.y, and GLSL's mod and smoothstep are written out (glsl_mod,
//     glsl_smoothstep) because HLSL's fmod truncates and the shader runs smoothstep with its edges reversed.
//
// One addition, off by default in the A/B: O1, the lens (K§11.4, FEED-02), on the sensor_read coordinate only, so the
// OSD keeps its straight horizon while the real one bends (gd:28-30). With k1 = 0 and coverage 1 it is Godot's read.
// A second, off in the A/B (p7e-camera-feel): the camera's read, each field row turned by the camera's rotation at its
// read and averaged over its exposure (shutter_tex), on the scene only; with _Shutter.x = 0 the read is the one above.
// One removal (D-065, which D-085 keeps for the wedge alone): the tear's black wedge is drawn only with _TearWedge = 1,
// Godot's feed in the A/B; the feed draws its tear as a shear alone.
// One switch (D-078, the pilot's C): the Field pass's FEED_NOISE_OFF variant compiles N1's grain and N2's impulses out,
// and FeedUniforms.WithoutNoise zeroes N3, N4, the tear and the degrade. Without the keyword the pass is the one above,
// token for token.
// One addition, off by default (D-084, the pilot's X): the stick overlay (FeedSticks.cs), two small boxes and their
// cursors in the OSD's ink and outline, inserted with the characters. With _StickBox.w = 0 the pass draws as before.
// One departure, on by default (p4-feed 1.12, the pilot 2026-11-17: the OSD goes through the analog channel with the
// picture): the luma path's OSD takes the channel's response after the insertion (OSD_KERNEL), and its levels are the
// chip's as the receiver shows them, after the camera: white on the receiver's clip, Godot's black, neither vignetted
// nor tinted by P7's highlight cast. Only the OSD's own insertion changes, so away from the glyphs the pass is the one
// above, bit for bit.
// _OsdChannel = 0 is Godot's OSD (the FEED-00 A/B).
// One addition, only with water on the lens (w21-rain-on-camera 1.2, FEED-13, LensMap.cs): two passes before the field pass
// (3 LensScene, the render in linear light at half size, its mips made by FeedFeature; 4 Lens, the picture's light through
// the water into a small layer), and the field pass's FEED_LENS variant mixes that layer into each sensor read, so the drops
// take the channel's softness, noise and colour with the picture. Without the keyword the pass is the one above, token for
// token: a dry lens, Sunny, draws as before.
Shader "Hidden/Fpv450/Feed"
{
    Properties
    {
        _OsdCodes ("OSD codes (FeedOsd, task 1.4)", 2D) = "black" {}
        _OsdGlyphs ("OSD glyph atlas (FeedFont, task 1.4)", 2D) = "black" {}
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    // --- the uniforms, set per field by FeedFeature from FeedUniforms (gd:32-68) -----------------------------------
    TEXTURE2D(_OsdCodes);   // gd:36
    TEXTURE2D(_OsdGlyphs);  // gd:37
    float _OsdCells;        // gd:38
    float2 _OsdCell;        // gd:42
    float2 _OsdOrigin;      // gd:43

    float _Gain;            // gd:45
    float _LinkMargin;      // gd:46
    float _MotorCurrent;    // gd:47
    float _Seed;            // gd:48
    float _Field;           // gd:49
    float _N3Amp;           // gd:50
    float _N3Roll;          // gd:51
    float _N3Spacing;       // gd:52
    float _N4Amp;           // gd:53
    float _N4Span;          // gd:54
    float _Degrade;         // gd:55

    float _LossState;       // gd:58
    float _LossSplit;       // gd:59
    float _LossTopStrip;    // gd:60
    float _BlackA;          // gd:61
    float _BlackB;          // gd:62
    float _SnowLevel;       // gd:63
    float _SnowChroma;      // gd:64
    float _Tell;            // gd:65
    float _TearAmp;         // gd:66
    float _TearTop;         // gd:67
    float _GrainBoost;      // gd:68
    // D-065: 1 draws the tear's black wedge (gd:382-385, the pilot's "black sticks"), Godot's link artefact, only in
    // the FEED-00 A/B (FeedEvents.TearWedge); 0 leaves the tear its shear alone.
    float _TearWedge;

    // O1 (the port's addition): x = k1, y = the render's coverage in half-widths at the corner (1 + k1 r²), z = the
    // picture's aspect. (0, 1, any) reads the scene exactly as Godot did.
    float4 _Lens;
    // The field texture: x = columns, y = rows (FieldRows = LINES + 1, so an odd field's half line at the top fits).
    float4 _FieldSize;

    // The camera's read (p7e-camera-feel, RollingShutter.cs): per field row, 8 tap rotations of the camera against the
    // field's reference instant (x, y, z, w) then (tap count, 0, 0, 0), 9 x 287 texels, row 0 the top. _Shutter: x = 1 to
    // read through it, y = the pinhole's f in half-widths, z = the render's coverage (the lens's and the margin's). x = 0
    // is the old read, exactly.
    TEXTURE2D(_ShutterTrack);
    float4 _Shutter;

    // The stick overlay (D-084, FeedSticks.cs), picture fractions, top-down, set per field: _StickBox = the left box's
    // and the right box's left edges, their top, and w = 1 to draw; _StickSize = a box's size, then the cursor's;
    // _StickCursor = the left cursor's centre, then the right's.
    float4 _StickBox;
    float4 _StickSize;
    float4 _StickCursor;
    // p4-feed 1.12: 1 puts the OSD through the channel after its insertion (FeedSettings.osdChannel), 0 is Godot's OSD.
    float _OsdChannel;
    static float4 g_tap[8];
    static int g_taps;

    // The water on the lens (w21-rain-on-camera 1.2, LensMap.cs). _LensMap: LensMap.Size texels a side over the front glass's
    // clear square, row 0 at -Y: x the signed distance to the nearest contact line (mm, + in the water), y and z the water
    // surface's slope over the glass, w its curvature (1/mm). _LensLayer: the lens pass's picture, premultiplied linear light
    // through the water in rgb and the pupil's wetted share in a. _LensGlass (mm): x the clear radius, y the dome's radius of
    // curvature, z the entrance pupil's radius, w its depth behind the dome's apex. _LensDraw: x water's index, y the lens
    // scene's pixels per radian at its centre, z a pupil sample's radius (mm), w the pinhole's f in half-widths.
    // _LensSceneEncoded: 1 when the scene is code values already (a still).
    TEXTURE2D(_LensMap);
    TEXTURE2D(_LensLayer);
    float4 _LensGlass;
    float4 _LensDraw;
    float _LensSceneEncoded;
    SAMPLER(sampler_lens_trilinear_clamp); // the lens scene's mips, blended between levels
    #define LENS_SAMPLES 16             // LensMap.PupilSamples
    #define GOLDEN_ANGLE 2.39996323     // the Vogel spiral's turn, rad

    // --- the constants, literal (gd:70-101) ---------------------------------------------------------------------
    #define GD_TWO_PI 6.2831853         // gd:70 (core RP defines its own TWO_PI)
    #define LINES 286.0                 // gd:71
    #define SC_SAMPLES 920.0            // gd:72
    #define SC_CYCLES 230.0             // gd:73
    #define LUMA 450.0                  // gd:74
    #define SHARPEN 0.30                // gd:75
    #define GRAIN 0.011                 // gd:76
    #define APERTURE_V 0.15             // gd:77
    #define CROSS 2.6                   // gd:78
    #define CROSS_V 0.35                // gd:80
    #define SATURATION 0.78             // gd:81
    #define LIFT 0.05                   // gd:82
    #define CONTRAST 0.90               // gd:82
    #define BANDING 0.006               // gd:83
    #define OSD_COLS 30.0               // gd:85
    #define OSD_ROWS 16.0               // gd:86
    #define CODE_ROWS 18.0              // gd:87
    #define OSD_WHITE 0.96              // gd:88
    #define OSD_COMB 0.10               // gd:92
    #define OSD_BLACK 0.02              // gd:93
    static const float3 NO_SIGNAL_BLUE = float3(0.0, 0.039, 0.784);   // gd:99
    static const float3 RX_TEXT_GREEN = float3(0.16, 0.85, 0.28);     // gd:100
    #define TEAR_PX 60.0                // gd:101
    #define ROM_CELL float2(14.0, 18.0) // FeedFont.CellW, CellH: the ROM's texels to a cell (D-084's stroke)

    // p4-feed 1.12, the channel after the OSD's insertion (fiber, the receiver's decoder and scaler). Fitted to the
    // footage's glyph edges through the frame-metrics measure (A-H, L, P: 10-90 % over 3.3-3.9 px on one-texel strokes
    // and 3.2-5.3 on wide ones, thin strokes peaking at 0.75-0.87 of the flat ink, no overshoot): a Gaussian of
    // sigma 2.0 px at 1920 columns, sampled every px over +-6 px, normalised. The recorder's codec leaves the edges
    // alone (still and moving stretches within 0.07 px), so all of it is the analog chain's.
    #define OSD_TAPS 13
    #define OSD_TAP (1.0 / 1920.0)
    static const float OSD_KERNEL[OSD_TAPS] = {
        0.002218, 0.008773, 0.027023, 0.064825, 0.121109, 0.176213, 0.199676,
        0.176213, 0.121109, 0.064825, 0.027023, 0.008773, 0.002218 };
    // The OSD's white as the receiver shows it: the chip's white lands on the receiver's clip, so the clip takes the
    // grain's upper half and leaves its lower. The footage's flat ink sits at 252-255 (B, C, D, F, G by day, L at
    // night) and moves 0.39-0.63 of a level frame to frame; one level over the clip left the sim's 0.12, five none.
    #define OSD_WHITE_OUT 1.0

    // GLSL's mod: x - y * floor(x / y). HLSL's fmod truncates, which differs for the -1 line of an odd field.
    float glsl_mod(float x, float y) { return x - y * floor(x / y); }
    // GLSL's smoothstep as its spec writes it; the tear band (gd:179) calls it with the edges reversed.
    float glsl_smoothstep(float e0, float e1, float x)
    {
        float t = clamp((x - e0) / (e1 - e0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    // gd:105-109, the precision-safe hash: ported exactly (README §1).
    float hash(float3 p)
    {
        float3 q = frac(p * float3(0.1031, 0.1030, 0.0973) + _Seed * 0.017);
        q += dot(q, q.yzx + 33.33);
        return frac((q.x + q.y) * q.z);
    }

    // O1: the picture coordinate (top-down, 0-1) to where the pinhole render saw it, p_u = p_d (1 + k1 r_d²) with r
    // normalised to the half-width (K§11.4). The render covers `coverage` half-widths, so its corners are the
    // picture's corners.
    float2 lens_read(float2 uv)
    {
        float2 halfSize = float2(1.0, 1.0 / _Lens.z);
        float2 pd = (uv - 0.5) * 2.0 * halfSize;
        float2 pu = pd * (1.0 + _Lens.x * dot(pd, pd));
        return 0.5 + 0.5 * pu / (_Lens.y * halfSize);
    }

    // v rotated by the unit quaternion q: v + 2w(u x v) + 2u x (u x v), the sim's Quat.Rotate.
    float3 rotate_q(float4 q, float3 v)
    {
        float3 t = 2.0 * cross(q.xyz, v);
        return v + q.w * t + cross(q.xyz, t);
    }

    // The camera's read (p7e-camera-feel): the picture point's pinhole ray (x right, y up, z forward, in half-widths) as
    // the camera saw it at each of this row's taps, turned into the reference camera's axes and projected into the
    // render, the taps averaged: the rolling shutter's skew and the exposure's blur.
    float3 shutter_tex(float2 uv)
    {
        float2 halfSize = float2(1.0, 1.0 / _Lens.z);
        float2 pd = (uv - 0.5) * 2.0 * halfSize;
        float2 pu = pd * (1.0 + _Lens.x * dot(pd, pd));
        float f = _Shutter.y;
        float3 ray = float3(pu.x, -pu.y, f);
        float3 sum = float3(0.0, 0.0, 0.0);
        [loop] for (int i = 0; i < g_taps; i++)
        {
            float3 r = rotate_q(g_tap[i], ray);
            float2 pr = f * float2(r.x, -r.y) / max(r.z, 1e-4);
            float2 s = 0.5 + 0.5 * pr / (_Shutter.z * halfSize);
            sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, float2(s.x, 1.0 - s.y), 0).rgb;
        }
        return sum / float(g_taps);
    }

    float3 screen_tex(float2 uv)
    {
        if (_Shutter.x > 0.5)
        {
            return shutter_tex(uv);
        }
        float2 s = lens_read(uv);
        return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, float2(s.x, 1.0 - s.y), 0).rgb;
    }

    // This field row's taps into g_tap and g_taps (one identity tap with the shutter off).
    void shutter_row(float row)
    {
        g_taps = 1;
        g_tap[0] = float4(0.0, 0.0, 0.0, 1.0);
        if (_Shutter.x < 0.5)
        {
            return;
        }
        int r = clamp(int(row), 0, 286);
        g_taps = clamp(int(LOAD_TEXTURE2D(_ShutterTrack, int2(8, r)).x + 0.5), 1, 8);
        [loop] for (int j = 0; j < g_taps; j++)
        {
            g_tap[j] = LOAD_TEXTURE2D(_ShutterTrack, int2(j, r));
        }
    }

    // gd:114-117. The sensor's vertical aperture lives on the sensor, so the lens maps each of its two reads.
    // w21-rain-on-camera 1.2: with water on the lens, the sensor's read is the dry share of the pupil's light plus the light
    // through the water (the layer, premultiplied), summed in linear light; where no water reaches, the read as above.
    float3 sensor_read(float2 uv)
    {
        #if defined(FEED_LENS)
        float3 dry = 0.5 * (screen_tex(uv - float2(0.0, APERTURE_V / LINES))
            + screen_tex(uv + float2(0.0, APERTURE_V / LINES)));
        float4 wet = SAMPLE_TEXTURE2D_LOD(_LensLayer, sampler_LinearClamp, float2(uv.x, 1.0 - uv.y), 0);
        if (wet.a <= 0.0)
        {
            return dry;
        }
        return LinearToSRGB(SRGBToLinear(dry) * (1.0 - wet.a) + wet.rgb);
        #else
        return 0.5 * (screen_tex(uv - float2(0.0, APERTURE_V / LINES))
            + screen_tex(uv + float2(0.0, APERTURE_V / LINES)));
        #endif
    }

    // --- the water on the lens (w21-rain-on-camera 1.2, FEED-13; docs/reference-notes/lens-drops.md §8) ------------------
    // The lens is focused far away, so its front glass is deep out of focus: a picture point is the bundle of parallel rays
    // that fills the entrance pupil, and the bundle crosses the glass over a footprint the pupil's size. Each of the pupil's
    // LENS_SAMPLES rays (a Vogel spiral) is traced out of the pupil along the point's direction to the dome; where water covers
    // it, it leaves the glass into the water and the water's surface into the air by Snell's law (the glass keeps the dry
    // ray's tangential part, so its own index drops out), and takes that direction's scene at the mip of the spread its share
    // of the pupil stands for, times the water surface's Fresnel transmission; a ray past the critical angle is reflected
    // back into the lens and brings no scene. The dry rays are the field pass's own read.

    // The ray's scene at mip lod, linear, through the camera's read at this row (its middle tap: the drops ride the camera,
    // the scene they show turns with the read; the exposure's blur inside a drop is far under its defocus).
    float3 lens_scene(float3 ray, float lod)
    {
        float2 halfSize = float2(1.0, 1.0 / _Lens.z);
        float cover = _Lens.y;
        if (_Shutter.x > 0.5)
        {
            ray = rotate_q(g_tap[g_taps / 2], ray);
            cover = _Shutter.z;
        }
        float2 pr = _LensDraw.w * float2(ray.x, -ray.y) / max(ray.z, 1e-4);
        float2 s = 0.5 + 0.5 * pr / (cover * halfSize);
        return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_lens_trilinear_clamp, float2(s.x, 1.0 - s.y), lod).rgb;
    }

    // The picture point uv (top-down): its light through the water (premultiplied, linear) and the pupil's wetted share.
    float4 lens_layer(float2 uv)
    {
        shutter_row(floor(uv.y * _FieldSize.y));
        float2 halfSize = float2(1.0, 1.0 / _Lens.z);
        float2 pd = (uv - 0.5) * 2.0 * halfSize;
        float2 pu = pd * (1.0 + _Lens.x * dot(pd, pd));
        float3 d = normalize(float3(pu.x, -pu.y, _LensDraw.w));   // the point's ray, camera axes: x right, y up, z out
        float ac = _LensGlass.x, rc = _LensGlass.y, nw = _LensDraw.x, feather = _LensDraw.z;
        float3 light = float3(0.0, 0.0, 0.0);
        float wetted = 0.0;
        [loop] for (int k = 0; k < LENS_SAMPLES; k++)
        {
            float rr = _LensGlass.z * sqrt((float(k) + 0.5) / LENS_SAMPLES);
            float a = float(k) * GOLDEN_ANGLE;
            float3 e = float3(rr * cos(a), rr * sin(a), -_LensGlass.w);
            // Out along d to the dome (apex at the origin, centre at (0, 0, -rc)): LensMap.Dome.
            float3 o = e + float3(0.0, 0.0, rc);
            float b = dot(o, d), c = dot(o, o) - rc * rc;
            float3 q = e + (-b + sqrt(max(b * b - c, 0.0))) * d;
            float4 m = SAMPLE_TEXTURE2D_LOD(_LensMap, sampler_LinearClamp, q.xy / (2.0 * ac) + 0.5, 0);
            float w = saturate(0.5 + m.x / (2.0 * feather));
            if (w <= 0.0)
            {
                continue;
            }
            wetted += w;
            // The glass's outward normal and its tangents along X and Y; the water's surface tilted from it by its slope.
            float3 ng = float3(q.xy, q.z + rc) / rc;
            float3 tx = normalize(float3(ng.z, 0.0, -ng.x));
            float3 ty = cross(ng, tx);
            float3 nc = normalize(ng - m.y * tx - m.z * ty);
            // Into the water through the glass, then out of its surface into the air.
            float3 tw = (d - dot(d, ng) * ng) / nw;
            float3 dw = tw + sqrt(max(1.0 - dot(tw, tw), 0.0)) * ng;
            float ci = dot(dw, nc);
            float3 ta = (dw - ci * nc) * nw;
            float s2 = dot(ta, ta);
            if (s2 >= 1.0)
            {
                continue;   // total internal reflection at the water's surface: no scene on this ray
            }
            float ct = sqrt(1.0 - s2);
            float3 da = ta + ct * nc;
            float rs = (nw * ci - ct) / (nw * ci + ct), rp = (ci - nw * ct) / (ci + nw * ct);
            float t = 1.0 - 0.5 * (rs * rs + rp * rp);
            // The sample's share of the pupil spans 2 feather on the glass, over which the surface turns the ray by
            // (n - 1) times its curvature: that spread, in the lens scene's pixels there (the pinhole's 1/cos² off axis).
            float spread = 2.0 * feather * (nw - 1.0) * m.w * _LensDraw.y / max(da.z * da.z, 1e-3);
            light += w * t * lens_scene(da, log2(max(spread, 1.0)));
        }
        return float4(light, wetted) / LENS_SAMPLES;
    }

    // gd:119-121
    float luma_of(float3 c)
    {
        return dot(c, float3(0.299, 0.587, 0.114));
    }

    // gd:124-129. The 30 x 18 codes texture holds grid row r in its pixel row r (Texture2D.SetPixel(col, row), as
    // Godot's Image.SetPixel), so it is read without a flip.
    float cell_code(float col, float row)
    {
        if (col < 0.0 || col >= OSD_COLS || row < 0.0 || row >= CODE_ROWS)
        {
            return 0.0;
        }
        return SAMPLE_TEXTURE2D_LOD(_OsdCodes, sampler_PointClamp,
            float2((col + 0.5) / OSD_COLS, (row + 0.5) / CODE_ROWS), 0).r;
    }

    // gd:132-134. The atlas is one row of cells, its pixel rows top-down as FeedFont writes them, read without a flip.
    float2 glyph_ink(float code, float cx, float v)
    {
        return SAMPLE_TEXTURE2D_LOD(_OsdGlyphs, sampler_PointClamp,
            float2((code + frac(cx)) / _OsdCells, v), 0).rg;
    }

    // gd:138-143
    float2 grid_ink(float x, float y, float row0)
    {
        float cx = (x - _OsdOrigin.x) / _OsdCell.x;
        float cy = (y - _OsdOrigin.y) / _OsdCell.y;
        float code = cell_code(floor(cx), floor(cy) + row0);
        return code < 0.5 ? float2(0.0, 0.0) : glyph_ink(code, cx, frac(cy));
    }

    // D-084: p in [lo, hi).
    bool in_rect(float2 p, float2 lo, float2 hi)
    {
        return p.x >= lo.x && p.x < hi.x && p.y >= lo.y && p.y < hi.y;
    }

    // D-084: the stick overlay's ink and outline at p (picture, top-down), as the ROM draws a glyph (FeedFont): each box
    // a frame one ROM texel thick and its cursor a dot, in ink, and one texel round that ink in outline (the atlas's
    // dilation), never both.
    float2 stick_ink(float2 p)
    {
        float2 t = _OsdCell / ROM_CELL;
        float2 half_dot = 0.5 * _StickSize.zw;
        bool ink = false, near = false;
        [unroll] for (int b = 0; b < 2; b++)
        {
            float2 lo = float2(b == 0 ? _StickBox.x : _StickBox.y, _StickBox.z);
            float2 hi = lo + _StickSize.xy;
            float2 c = b == 0 ? _StickCursor.xy : _StickCursor.zw;
            ink = ink || (in_rect(p, lo, hi) && !in_rect(p, lo + t, hi - t)) || in_rect(p, c - half_dot, c + half_dot);
            near = near || (in_rect(p, lo - t, hi + t) && !in_rect(p, lo + 2.0 * t, hi - 2.0 * t))
                || in_rect(p, c - half_dot - t, c + half_dot + t);
        }
        return float2(ink ? 1.0 : 0.0, near && !ink ? 1.0 : 0.0);
    }

    // gd:148-163, the receiver's snow.
    float3 snow_of(float x, float line_, float fw)
    {
        float s = hash(float3(floor(x * LUMA * 0.55), line_, fw + 511.0));
        float white = step(0.80, s);
        float lvl = white * (0.55 + 0.40 * frac(s * 37.0)) + step(0.62, s) * 0.10;
        lvl += 0.04 * sin(GD_TWO_PI * (x * 57.0 + line_ * 0.5));  // the herringbone
        float3 c = (lvl + _SnowLevel - 0.188).xxx;
        if (_SnowChroma > 0.0)
        {
            float h = hash(float3(floor(x * LUMA * 0.55), line_, fw + 733.0));
            c += _SnowChroma * 0.20 * white * (float3(frac(h * 5.0), frac(h * 11.0), frac(h * 17.0)) - 0.5);
        }
        return clamp(c, 0.0, 1.0);
    }

    // gd:165-412: one field line's picture at column `x`. `row` counts the field texture's rows from the top.
    float3 feed_field(float x, float row)
    {
        shutter_row(row);

        // --- field sampling (P1), gd:166-174
        float fw = glsl_mod(_Field, 1024.0);
        float parity = glsl_mod(_Field, 2.0);
        float line_ = row - parity;                               // gd:169 floor(SCREEN_UV.y * LINES - 0.5 * parity)
        float sy = (line_ + 0.5 + 0.5 * parity) / LINES;
        float abs_line = line_ + glsl_mod(_Field, 8.0) * 312.5;
        float vsw = glsl_mod(abs_line, 2.0) < 1.0 ? 1.0 : -1.0;
        float ph_line = 0.75 * abs_line;

        // --- N8 tearing, gd:179-184
        float tear_band = _TearTop > 0.5 ? glsl_smoothstep(0.18, 0.0, sy) : glsl_smoothstep(0.82, 1.0, sy);
        float px = x;
        if (_TearAmp > 0.0)
        {
            px += (hash(float3(floor(line_ / 3.0), 77.0, fw)) - 0.5) * 2.0
                * _TearAmp * tear_band * TEAR_PX / 1920.0;
        }

        // --- 17 scene taps along the line, gd:188-195
        float3 mid[18];
        [unroll] for (int ia = 0; ia < 18; ia++)
        {
            mid[ia] = sensor_read(float2(px + (float(ia) - 8.5) / SC_SAMPLES, sy));
        }
        float3 tap[17];
        [unroll] for (int ib = 0; ib < 17; ib++)
        {
            tap[ib] = 0.5 * (mid[ib] + mid[ib + 1]);
        }

        // --- P3 sharpening, gd:199-204. At the window's two ends Godot reads tap[-1] and tap[17], past its 17
        // taps; those two samples carry zero weight in both chroma windows (wl and ws are 0 at 0 and 12, gd:310-311)
        // and the luma path reads only the centre (gd:334), so any finite value leaves the picture as it is. HLSL
        // refuses the out-of-range index, so the port clamps it.
        float sharpen = SHARPEN * (1.0 + 1.6 * _Degrade);
        float3 sharp[13];
        [unroll] for (int ic = 0; ic < 13; ic++)
        {
            int c = ic + 2;
            sharp[ic] = tap[c] * (1.0 + 2.0 * sharpen) - sharpen * (tap[max(c - 3, 0)] + tap[min(c + 3, 16)]);
        }

        // --- N2, gd:209-215
        float texture_gate = clamp(0.15 + 12.0 * abs(luma_of(tap[8]) - 0.5 * (luma_of(tap[5]) + luma_of(tap[11]))), 0.0, 2.0);
        float imp_rate = (0.0002 + 0.010 * (1.0 - _LinkMargin) * (1.0 - _LinkMargin) + 0.001 * _MotorCurrent
            + 0.004 * _Degrade) * texture_gate;
        if (_Tell > 0.0)
        {
            imp_rate += step(0.62, hash(float3(floor(line_ / 24.0), 131.0, fw))) * (0.05 + 0.10 * _Tell);
        }

        // --- N3, gd:219
        float n3 = _N3Amp * step(frac(line_ / _N3Spacing + _N3Roll), 1.0 / _N3Spacing);

        // --- the OSD cells this pixel needs, gd:224-229
        float cy_osd = (sy - _OsdOrigin.y) / _OsdCell.y;
        float cx_px = (px - _OsdOrigin.x) / _OsdCell.x;
        float cx_lo = floor(cx_px - 0.2), cx_hi = floor(cx_px + 0.2);
        float code_lo = cell_code(cx_lo, floor(cy_osd));
        float code_hi = cx_hi == cx_lo ? code_lo : cell_code(cx_hi, floor(cy_osd));
        bool has_osd = code_lo > 0.5 || code_hi > 0.5;

        // --- encode, disturb, decode, gd:232-250
        float grain_sigma = GRAIN * _Gain * (1.0 + 2.2 * _Degrade) * (1.0 + _GrainBoost);
        float osd_ink[13], osd_out[13];
        [unroll] for (int id = 0; id < 13; id++)
        {
            osd_ink[id] = 0.0;
            osd_out[id] = 0.0;
            if (has_osd)
            {
                float xo = px + float(id - 6) / SC_SAMPLES;
                float cx = (xo - _OsdOrigin.x) / _OsdCell.x;
                float code = floor(cx) <= cx_lo ? code_lo : code_hi;
                if (code > 0.5)
                {
                    float2 osd = glyph_ink(code, cx, frac(cy_osd));
                    osd_ink[id] = osd.x;
                    osd_out[id] = osd.y;
                }
            }
        }

        // D-084, the stick overlay, with the characters: the same taps at the torn read `px`, before the encode. Only the
        // lines and columns its outline reaches; off (_StickBox.w = 0), none.
        float2 st = _OsdCell / ROM_CELL;
        bool sticks_here = _StickBox.w > 0.5 && sy >= _StickBox.z - st.y && sy < _StickBox.z + _StickSize.y + st.y
            && px + 6.0 / SC_SAMPLES >= _StickBox.x - st.x && px - 6.0 / SC_SAMPLES < _StickBox.y + _StickSize.x + st.x;
        if (sticks_here)
        {
            [unroll] for (int ik = 0; ik < 13; ik++)
            {
                float2 s = stick_ink(float2(px + float(ik - 6) / SC_SAMPLES, sy));
                osd_ink[ik] = max(osd_ink[ik], s.x);
                osd_out[ik] = max(osd_out[ik], s.y);
            }
        }

        // p4-feed 1.12, the OSD through the channel after its insertion: ink_y and out_y are the ink and the outline the
        // channel leaves at this column (OSD_KERNEL over the ROM and the stick overlay at 1 px, at the torn read), and
        // osd_w and osd_b the levels to insert so that, after the composite look and O2 below, the ink comes out at
        // OSD_WHITE_OUT and the outline at Godot's black at the picture's centre, wherever the glyph sits: the chip
        // inserts its characters after the lens, so the vignette never reaches them. With _OsdChannel = 0, Godot's.
        float ink_y = osd_ink[6], out_y = osd_out[6];
        float osd_w = OSD_WHITE, osd_b = OSD_BLACK;
        if (_OsdChannel > 0.5)
        {
            float2 dv = (float2(x, sy) - 0.5) * float2(2.0, 1.125);
            float vig = 1.0 - 0.12 * dot(dv, dv);
            osd_w = (OSD_WHITE_OUT / vig - LIFT) / CONTRAST;
            osd_b = ((LIFT + CONTRAST * OSD_BLACK) / vig - LIFT) / CONTRAST;
            if (has_osd || sticks_here)
            {
                ink_y = 0.0;
                out_y = 0.0;
                [unroll] for (int ij = 0; ij < OSD_TAPS; ij++)
                {
                    float xo = px + float(ij - OSD_TAPS / 2) * OSD_TAP;
                    float cx = (xo - _OsdOrigin.x) / _OsdCell.x;
                    float code = floor(cx) <= cx_lo ? code_lo : code_hi;
                    float2 o = float2(0.0, 0.0);
                    if (code > 0.5)
                    {
                        o = glyph_ink(code, cx, frac(cy_osd));
                    }
                    if (sticks_here)
                    {
                        o = max(o, stick_ink(float2(xo, sy)));
                    }
                    ink_y += OSD_KERNEL[ij] * o.x;
                    out_y += OSD_KERNEL[ij] * o.y;
                }
            }
        }

        // gd:259-265, the OSD as the PAL delay line leaves it in the chroma path
        float ink_soft = 0.0, out_soft = 0.0;
        [unroll] for (int ie = 0; ie < 13; ie++)
        {
            ink_soft += osd_ink[ie];
            out_soft += osd_out[ie];
        }
        ink_soft /= 13.0;
        out_soft /= 13.0;

        // gd:267-299
        float comp[13];
        float comp_c[13];
        [unroll] for (int ig = 0; ig < 13; ig++)
        {
            float xs = px + float(ig - 6) / SC_SAMPLES;
            float3 scene = clamp(sharp[ig], 0.0, 1.0);

            float3 c = lerp(scene, (OSD_BLACK).xxx, osd_out[ig]);
            c = lerp(c, (OSD_WHITE).xxx, osd_ink[ig]);
            float3 cc = lerp(scene, (OSD_BLACK).xxx, lerp(out_soft, osd_out[ig], OSD_COMB));
            cc = lerp(cc, (OSD_WHITE).xxx, lerp(ink_soft, osd_ink[ig], OSD_COMB));
            if (_OsdChannel > 0.5)
            {
                // p4-feed 1.12: the luma path (only the centre tap's is read, gd:334) inserts the channel's ink and
                // outline as one linear signal; the chroma path keeps Godot's delay-line masks, at the same levels.
                // Where no glyph reaches, both masks are 0 and each is the scene as before, bit for bit.
                if (ig == 6)
                {
                    c = scene + out_y * (osd_b - scene) + ink_y * (osd_w - scene);
                }
                cc = lerp(scene, osd_b.xxx, lerp(out_soft, osd_out[ig], OSD_COMB));
                cc = lerp(cc, osd_w.xxx, lerp(ink_soft, osd_ink[ig], OSD_COMB));
            }

            float yc = luma_of(cc);
            float u = 0.493 * (cc.b - yc);
            float v = 0.877 * (cc.r - yc);
            float ph = GD_TWO_PI * (SC_CYCLES * xs + ph_line);
            float sub = u * sin(ph) + v * vsw * cos(ph) - n3;

            #if !defined(FEED_NOISE_OFF)
            // N1, gd:285
            sub += (hash(float3(floor(xs * SC_SAMPLES * 0.5), line_, fw)) - 0.5) * 2.0 * grain_sigma;

            // N2's impulses, gd:290-295
            float cell = floor(xs * SC_SAMPLES * 0.25);
            float imp = hash(float3(cell, line_, fw + 17.0));
            if (imp < imp_rate)
            {
                sub += 0.30 * sin(ph + GD_TWO_PI * hash(float3(cell, line_, fw + 29.0)))
                    + (imp < imp_rate * 0.4 ? 0.10 : -0.10);
            }
            #endif

            comp[ig] = luma_of(c) + sub;
            comp_c[ig] = yc + sub;
        }

        // U/V synchronous detection, gd:307-325
        float u_wide = 0.0, v_wide = 0.0, w_wide = 0.0;
        float u_fine = 0.0, v_fine = 0.0, w_fine = 0.0;
        [unroll] for (int ih = 0; ih < 13; ih++)
        {
            float wl = 0.5 - 0.5 * cos(GD_TWO_PI * float(ih) / 12.0);
            float ws = ih < 2 || ih > 10 ? 0.0 : (ih == 2 || ih == 10 ? 0.5 : 1.0);
            float xs = px + float(ih - 6) / SC_SAMPLES;
            float ph = GD_TWO_PI * (SC_CYCLES * xs + ph_line);
            float sp = sin(ph), cp = vsw * cos(ph);
            u_wide += comp_c[ih] * sp * wl;
            v_wide += comp_c[ih] * cp * wl;
            w_wide += wl;
            u_fine += comp_c[ih] * sp * ws;
            v_fine += comp_c[ih] * cp * ws;
            w_fine += ws;
        }
        u_wide = 2.0 * u_wide / w_wide;
        v_wide = 2.0 * v_wide / w_wide;
        u_fine = 2.0 * u_fine / w_fine;
        v_fine = 2.0 * v_fine / w_fine;

        // Y: the chroma trap, gd:333-334
        float ph_mid = GD_TWO_PI * (SC_CYCLES * px + ph_line);
        float y_dec = comp[6] - (u_wide * sin(ph_mid) + v_wide * vsw * cos(ph_mid));
        // gd:339-340
        float u_dec = u_wide + CROSS * (u_fine - u_wide);
        float v_dec = v_wide + CROSS * CROSS_V * (v_fine - v_wide);

        // C3, gd:344-346
        float sat = clamp(SATURATION - 0.32 * (_Gain - 1.0) - 0.35 * _Degrade, 0.0, 1.0);
        u_dec *= sat;
        v_dec *= sat;

        // N4, gd:350-356
        if (_N4Amp > 0.0 && sy < _N4Span)
        {
            float diag = frac(px * 10.0 - line_ * (8.0 / 1920.0) * 10.0);
            float amp = step(frac(px * LUMA * 0.5), 0.5) * step(diag, 0.06) * _N4Amp * 2.0;
            y_dec += amp * 0.5;
            u_dec += amp * (glsl_mod(line_, 2.0) < 1.0 ? 1.1 : -0.6);
            v_dec += amp * (glsl_mod(line_, 2.0) < 1.0 ? -0.7 : 0.9);
        }

        // gd:360-361
        y_dec = y_dec * (1.0 - 0.10 * _Degrade) - 0.03 * _Degrade;
        y_dec *= 1.0 + _Tell;

        // gd:365-366
        y_dec = LIFT + CONTRAST * y_dec
            + BANDING * (sin(GD_TWO_PI * px * 3.7) + 0.7 * sin(GD_TWO_PI * px * 9.3 + 2.1));

        // gd:368-371
        float3 rgb = float3(
            y_dec + 1.140 * v_dec,
            y_dec - 0.394 * u_dec - 0.581 * v_dec,
            y_dec + 2.028 * u_dec);

        // O2 vignette, gd:374-375, at the line's centre (see the header)
        float2 d = (float2(x, sy) - 0.5) * float2(2.0, 1.125);
        rgb *= 1.0 - 0.12 * dot(d, d);

        // P7, gd:378-379. p4-feed 1.12: the cast is the camera's highlight clip, so it takes the scene's share of the
        // pixel only, never the characters' (1 where no glyph reaches, so the picture keeps its bits).
        float cast = smoothstep(0.86, 1.0, y_dec);
        if (_OsdChannel > 0.5)
        {
            cast *= 1.0 - saturate(ink_y + out_y);
        }
        rgb += float3(0.05, 0.0, 0.07) * cast;
        rgb = clamp(rgb, 0.0, 1.0);

        // the tear's wedge, gd:382-385, Godot's only (D-065)
        if (_TearAmp > 0.0)
        {
            float wedge = _TearWedge * _TearAmp * tear_band * 0.10 * hash(float3(floor(line_ / 3.0), 211.0, fw));
            rgb *= step(x, 1.0 - wedge);
        }

        // --- the receiver's loss of picture, gd:388-403
        bool snowy = false;
        if (_LossState > 0.5 && _LossState < 1.5)
        {
            snowy = sy < _LossSplit && sy > _LossTopStrip;
        }
        else if (_LossState > 1.5 && _LossState < 2.5)
        {
            rgb = NO_SIGNAL_BLUE;
        }
        else if (_LossState > 2.5 && _LossState < 3.5)
        {
            snowy = true;
        }
        else if (_LossState > 3.5)
        {
            rgb *= 1.0 - step(_BlackA, sy) * step(sy, _BlackB);
        }
        if (snowy)
        {
            rgb = snow_of(px, line_, fw);
        }

        // the receiver's text on blue and snow only, gd:408-412
        if (_LossState > 1.5 && _LossState < 3.5)
        {
            float2 t = grid_ink(x, sy, OSD_ROWS);
            rgb = lerp(rgb, float3(0.0, 0.0, 0.0), t.y);
            rgb = lerp(rgb, RX_TEXT_GREEN, t.x);
        }
        return rgb;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Encode"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragEncode
            float4 FragEncode(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, i.texcoord, 0).rgb;
                return float4(LinearToSRGB(saturate(c)), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Field"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragField
            #pragma target 4.5
            #pragma multi_compile_local _ FEED_NOISE_OFF
            #pragma multi_compile_local _ FEED_LENS
            float4 FragField(Varyings i) : SV_Target
            {
                float row = floor((1.0 - i.texcoord.y) * _FieldSize.y);
                return float4(feed_field(i.texcoord.x, row), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Output"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOutput
            float4 FragOutput(Varyings i) : SV_Target
            {
                // gd:166-169: the screen row's field line, then the line's row in the field texture.
                float gy = 1.0 - i.texcoord.y;
                float parity = glsl_mod(_Field, 2.0);
                float line_ = floor(gy * LINES - 0.5 * parity);
                float v = 1.0 - (line_ + parity + 0.5) / _FieldSize.y;
                float3 rgb = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, float2(i.texcoord.x, v), 0).rgb;
                // P8 receiver border, gd:415
                rgb *= step(0.0037, gy) * step(gy, 0.9981);
                return float4(SRGBToLinear(rgb), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "LensScene"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragLensScene
            // w21-rain-on-camera 1.2: the render in linear light at half size (one bilinear tap at a half-size texel's
            // centre is its four texels' mean), into sRGB storage so its mips average light.
            float4 FragLensScene(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0).rgb;
                if (_LensSceneEncoded > 0.5)
                {
                    c = SRGBToLinear(c);
                }
                return float4(saturate(c), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Lens"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragLens
            #pragma target 4.5
            // w23-storm-and-rain 1.6 (FEED-13, D-147; the change's design.md §1.6): a steep lens (LensMap.Steep: a coated
            // lens, its drops standing as beads) holds each cap as a segment of its sphere, and this variant meets that
            // sphere with every ray. All of its code is inside this pass: without the keyword the pass is the one before,
            // token for token (a bare lens draws as it did), and no other pass holds a line of it. The keyword is the
            // fragment stage's alone: one more fragment program in the shader, 9 for 8, and no more vertex programs.
            #pragma multi_compile_local_fragment _ FEED_LENS_STEEP

            #if defined(FEED_LENS_STEEP)
            // _LensMap on a steep lens: a cell is two texels side by side. The first: x, y the cap's centre from the cell's
            // (mm), z its sphere's centre over the glass (mm; under it for a cap under 90 degrees), w its patch's radius (mm;
            // 0 for dry glass). The second: x, y, z the cap's stretch S = (m11, m12, m22) of the glass's two directions, under
            // which a sliding drop's cap (an ellipsoid) is the round cap's sphere.
            #define LENS_MAP 192.0              // LensMap.Size

            // v over its length; nothing for no length.
            float3 lens_unit(float3 v)
            {
                return v / max(length(v), 1e-6);
            }

            // v in the cap's stretched frame (and a point's place from the sphere's centre there to the true surface's
            // normal: S is symmetric).
            float3 lens_stretch(float3 s, float3 v)
            {
                return float3(s.x * v.x + s.y * v.y, s.y * v.x + s.z * v.y, v.z);
            }

            // A ray's share of the pupil inside a circle of radius a whose edge lies s inside the ray (mm): the feather's
            // ramp, and no more than the circle's own area over the share's (a bead smaller than a share).
            float lens_share(float s, float a)
            {
                float feather = _LensDraw.z;
                return min(saturate(0.5 + s / (2.0 * feather)), a * a / (feather * feather));
            }

            // Out of the water at the surface point p (from the sphere's centre, the cap's frame), the ray dw in the water:
            // the ray in the air by Snell's law, the surface's Fresnel transmission, and the rate the surface turns the ray
            // across itself (rad/mm; (n - 1) / radius at the axis). False past the critical angle: the ray is reflected and
            // brings no scene (a chord meets its sphere at one angle, so it is reflected at every meeting after, until it
            // goes back into the lens through the glass).
            bool lens_leave(float3 dw, float3 p, float3 s, float radius, out float3 da, out float t, out float turn)
            {
                float nw = _LensDraw.x;
                da = float3(0.0, 0.0, 1.0);
                t = 0.0;
                turn = 0.0;
                float3 n = normalize(lens_stretch(s, p));
                float ci = dot(dw, n);
                float3 ta = (dw - ci * n) * nw;
                float s2 = dot(ta, ta);
                if (ci <= 0.0 || s2 >= 1.0)
                {
                    return false;
                }
                float ct = sqrt(1.0 - s2);
                da = ta + ct * n;
                float rs = (nw * ci - ct) / (nw * ci + ct), rp = (ci - nw * ct) / (ci + nw * ct);
                t = 1.0 - 0.5 * (rs * rs + rp * rp);
                turn = (nw / ct - 1.0 / ci) / radius;
                return true;
            }

            // From wet glass: the dry ray dl (the glass's own axes: x, y along it, z out) goes into the water through the
            // glass, which keeps the ray's part along itself, and out of the cap. cs: the sphere's centre from the ray's
            // point on the glass, in the cap's frame; contact: its patch's radius. The quadratic's last term is the contact
            // line's and its root is taken in the form that loses nothing on a flat sheet, whose sphere is metres across.
            bool lens_through(float3 dl, float3 cs, float3 s, float contact, float radius, out float3 da, out float t, out float turn)
            {
                da = float3(0.0, 0.0, 1.0);
                t = 0.0;
                turn = 0.0;
                float c = dot(cs.xy, cs.xy) - contact * contact;
                if (c >= 0.0)
                {
                    return false;
                }
                float2 tw = dl.xy / _LensDraw.x;
                float3 dw = float3(tw, sqrt(max(1.0 - dot(tw, tw), 0.0)));
                float3 u = lens_stretch(s, dw);
                float a = dot(u, u), b = dot(u, cs);
                float root = sqrt(b * b - a * c);
                float along = -c / (root - b);
                if (b > 0.0)
                {
                    along = (b + root) / a;
                }
                return lens_leave(dw, along * u - cs, s, radius, da, t, turn);
            }

            // From dry glass, under a bead's overhang or beside a steep flank: the ray meets the cap's surface from the air
            // (Fresnel, air to water), crosses the water along a chord and leaves through the far surface. A chord that ends
            // on the glass has gone back into the lens: no scene.
            bool lens_across(float3 dl, float3 cs, float3 s, float contact, float radius, out float3 da, out float t, out float turn)
            {
                float nw = _LensDraw.x;
                da = float3(0.0, 0.0, 1.0);
                t = 0.0;
                turn = 0.0;
                float3 u = lens_stretch(s, dl);
                float a = dot(u, u), b = dot(u, cs), c = dot(cs.xy, cs.xy) - contact * contact;
                float disc = b * b - a * c;
                if (c < 0.0 || b <= 0.0 || disc <= 0.0)
                {
                    return false;
                }
                float3 p1 = (c / (b + sqrt(disc))) * u - cs;
                float3 n1 = normalize(lens_stretch(s, p1));
                float ci = -dot(dl, n1);
                if (ci <= 0.0)
                {
                    return false;
                }
                float3 tin = (dl + ci * n1) / nw;
                float cw = sqrt(max(1.0 - dot(tin, tin), 0.0));
                float3 dw = tin - cw * n1;
                float rs = (ci - nw * cw) / (ci + nw * cw), rp = (nw * ci - cw) / (nw * ci + cw);
                float3 u2 = lens_stretch(s, dw);
                float chord = -2.0 * dot(u2, p1) / dot(u2, u2);
                float3 p2 = p1 + chord * u2;
                if (chord <= 0.0 || p2.z + cs.z <= 0.0)
                {
                    return false;
                }
                float t2 = 0.0, turn2 = 0.0;
                if (!lens_leave(dw, p2, s, radius, da, t2, turn2))
                {
                    return false;
                }
                t = (1.0 - 0.5 * (rs * rs + rp * rp)) * t2;
                turn = 2.0 * (1.0 / ci - 1.0 / (nw * cw)) / radius;
                return true;
            }

            // The picture point uv (top-down) on a steep lens, as lens_layer: its light through the water (premultiplied,
            // linear) and the pupil's wetted share. Each of the pupil's rays is traced to the dome as there, and meets the
            // cap its cell holds. A bead has three edges within one ray's share of the pupil, so the ray takes its share of
            // three circles about the cap, each exact for a sphere and each feathered as lens_layer feathers a contact line:
            // the contact line on the glass, the limb the dry ray sees of a cap ahead of it, and the reflection's edge, where
            // the ray in the water passes the centre at radius / n. Wet is the share inside the cap; lit through its middle,
            // the share inside the reflection's edge and the contact line; lit over dry glass, the limb's share less the
            // contact line's; the rest of the wet share is the dark ring. Each lit part is traced once, at its middle.
            float4 lens_layer_steep(float2 uv)
            {
                shutter_row(floor(uv.y * _FieldSize.y));
                float2 halfSize = float2(1.0, 1.0 / _Lens.z);
                float2 pd = (uv - 0.5) * 2.0 * halfSize;
                float2 pu = pd * (1.0 + _Lens.x * dot(pd, pd));
                float3 d = normalize(float3(pu.x, -pu.y, _LensDraw.w));   // the point's ray, camera axes: x right, y up, z out
                float ac = _LensGlass.x, rc = _LensGlass.y, nw = _LensDraw.x, feather = _LensDraw.z;
                float3 light = float3(0.0, 0.0, 0.0);
                float wetted = 0.0;
                [loop] for (int k = 0; k < LENS_SAMPLES; k++)
                {
                    float rr = _LensGlass.z * sqrt((float(k) + 0.5) / LENS_SAMPLES);
                    float a = float(k) * GOLDEN_ANGLE;
                    float3 e = float3(rr * cos(a), rr * sin(a), -_LensGlass.w);
                    // Out along d to the dome (apex at the origin, centre at (0, 0, -rc)): LensMap.Dome.
                    float3 o = e + float3(0.0, 0.0, rc);
                    float b = dot(o, d), c = dot(o, o) - rc * rc;
                    float3 q = e + (-b + sqrt(max(b * b - c, 0.0))) * d;
                    // The cell the ray leaves the glass in, and the cap it holds.
                    int2 cell = int2(clamp(floor((q.xy / (2.0 * ac) + 0.5) * LENS_MAP), 0.0, LENS_MAP - 1.0));
                    cell.x -= cell.x & 1;
                    float4 cap = LOAD_TEXTURE2D(_LensMap, cell);
                    if (cap.w <= 0.0)
                    {
                        continue;   // dry glass
                    }
                    float3 s = LOAD_TEXTURE2D(_LensMap, cell + int2(1, 0)).xyz;
                    float contact = cap.w, radius = sqrt(cap.w * cap.w + cap.z * cap.z);
                    // The glass's own axes at the ray's point (its normal, its directions along X and Y), the dry ray in them
                    // and the cap's centre from the point: the cap is laid over the dome, as lens_layer lays its slope.
                    float3 ng = float3(q.xy, q.z + rc) / rc;
                    float3 tx = normalize(float3(ng.z, 0.0, -ng.x));
                    float3 ty = cross(ng, tx);
                    float3 dl = float3(dot(d, tx), dot(d, ty), dot(d, ng));
                    float2 centre = (float2(cell) + float2(1.0, 0.5)) * (2.0 * ac / LENS_MAP) - ac + cap.xy;
                    float3 cs = lens_stretch(s, float3(centre - q.xy, cap.z));
                    // The contact line, and the limb for a cap ahead of the ray.
                    float sCon = contact - length(cs.xy);
                    float pCon = lens_share(sCon, contact);
                    float3 u = lens_stretch(s, dl);
                    float ahead = dot(u, cs) / dot(u, u);
                    float3 pa = cs - ahead * u;
                    float sCap = sCon, pCap = pCon;
                    if (ahead > 0.0)
                    {
                        sCap = max(radius - length(pa), sCon);
                        pCap = lens_share(sCap, radius);
                    }
                    if (pCap <= 0.0)
                    {
                        continue;
                    }
                    wetted += pCap;
                    // The reflection's edge, by the ray in the water.
                    float2 tw = dl.xy / nw;
                    float3 uw = lens_stretch(s, float3(tw, sqrt(max(1.0 - dot(tw, tw), 0.0))));
                    float3 pw = cs - (dot(uw, cs) / dot(uw, uw)) * uw;
                    float sCore = radius / nw - length(pw);
                    float pCore = min(lens_share(sCore, radius / nw), pCon);
                    float3 da = float3(0.0, 0.0, 1.0);
                    float t = 0.0, turn = 0.0;
                    if (pCore > 0.0)
                    {
                        // The middle of the lit part: the cap slid along the glass toward the ray by half of what lies
                        // outside, across whichever edge is the nearer.
                        float3 node = cs - lens_unit(float3(cs.xy, 0.0)) * max(0.5 * (feather - sCon), 0.0);
                        if (sCore < sCon)
                        {
                            node = cs - lens_unit(float3(pw.xy, 0.0)) * max(0.5 * (feather - sCore), 0.0);
                        }
                        if (lens_through(dl, node, s, contact, radius, da, t, turn))
                        {
                            // The ray's share spans 2 feather on the glass, over which the surface turns the ray at that
                            // rate: the spread, in the lens scene's pixels there (the pinhole's 1/cos² off axis).
                            float3 w = da.x * tx + da.y * ty + da.z * ng;
                            float spread = 2.0 * feather * turn * _LensDraw.y / max(w.z * w.z, 1e-3);
                            light += pCore * t * lens_scene(w, log2(max(spread, 1.0)));
                        }
                    }
                    float pRing = pCap - pCon;
                    if (pRing > 1e-4)
                    {
                        // The part between the contact line and the limb, over dry glass, at its middle.
                        float mid = 0.5 * (max(-sCap, -feather) + min(-sCon, feather));
                        if (lens_across(dl, cs - lens_unit(float3(pa.xy, 0.0)) * mid, s, contact, radius, da, t, turn))
                        {
                            float3 w = da.x * tx + da.y * ty + da.z * ng;
                            float spread = 2.0 * feather * turn * _LensDraw.y / max(w.z * w.z, 1e-3);
                            light += pRing * t * lens_scene(w, log2(max(spread, 1.0)));
                        }
                    }
                }
                return float4(light, wetted) / LENS_SAMPLES;
            }
            #endif

            float4 FragLens(Varyings i) : SV_Target
            {
                #if defined(FEED_LENS_STEEP)
                return lens_layer_steep(float2(i.texcoord.x, 1.0 - i.texcoord.y));
                #else
                return lens_layer(float2(i.texcoord.x, 1.0 - i.texcoord.y));
                #endif
            }
            ENDHLSL
        }
    }
}
