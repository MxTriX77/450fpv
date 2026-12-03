// The rain in the air (w23-storm-and-rain design 3, D-145, VIS-03): the falling drops in front of the camera, by Garg and
// Nayar's method ("Vision and Rain", Int. J. Comput. Vis. 75, 2007). RainAir.cs draws it on the flight's scene camera
// before the transparents, one instanced quad of 6 vertices per drop and one draw per size class, into the camera's
// linear colour against its depth; the feed then reads the render, so the drops take its lens, shutter track, sampling,
// noise and colour with the rest. Nothing here is drawn when it does not rain: the pass is never queued.
//
// A drop: its place from a hash of its index, its class and the flight's seed (pcg4d, Jarzynski and Olano 2020) in a
// world-fixed lattice carried by the wind and the class's fall (_RainPhase), seen in a window about the frustum
// (_RainShift, _RainBin); its diameter from the class's truncated exponential; its velocity the wind where it is (the 8
// corners of _RainWind) plus its fall, less the camera's. View space from here: c(t) = c0 + v t, t from the field's
// reference instant.
//
// The camera: every row exposed over _RainCamera.w seconds before its read; in the FPV view (_RainRead.x) each row at its
// own read, (row - 143) x 64 us, the row from the view ray through the feed's lens as the props' (PropDisc's ReadUs). The
// vertex stage finds the stretch of the drop's path some row can see: a row read at r sees the drop at t only when
// r - T <= t <= r, so from the whole field's read the stretch shrinks to the rows' reads along it, three rounds of five
// samples (design 3.8).
//
// A pixel: the drop's disc, the lens's blur (a disc of the entrance pupil's diameter in the drop's plane) and the feed's
// sample (a tent of the feed's widest sample spacing there, the thin-wire rule's FeedFilterPx) are one round Gaussian of
// their summed variance, sigma^2 = a^2/4 + (A/4)^2 + (sigma_s z)^2. With e(t) the squared distance of the drop from the
// pixel's ray, least (s^2) at t*, the pixel's share is
//   alpha = min(1, a^2/(2 sigma^2) exp(-s^2/(2 sigma^2)) (sqrt(pi)/2) (erf xb - erf xa)/(xb - xa)), x = w (t - t*)/(sigma sqrt 2)
// over the row's exposure: the drop's share of the sample times the share of the exposure it spends there (their eq. 17
// and 21-24 per pixel). Summed over the picture it is the drop's solid angle whatever the speed and the exposure.
// A drop whose peak is under the feed's grain (_RainRead.z) is not drawn.
//
// Its light: the disc's mean of their eq. 14 (refracted, reflected and reflected inside), a kernel round the line of sight
// on the scene's ambient probe (_RainProbe: the probe's bands scaled by RainStreaks.ProbeGain, Unity's packing), read
// along the line from the camera through the drop. The pixel becomes c (1 - alpha) + light alpha.
Shader "Hidden/Fpv450/RainAir"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Drops"
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex RainVertex
            #pragma fragment RainFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define RAIN_LINE_S 64e-6        // RollingShutter.LineUs
            #define RAIN_REFERENCE_ROW 143.0 // RollingShutter.Rows / 2: the row read at the field's reference instant
            #define RAIN_WIDE 3.0            // the quad's half width, sigmas
            #define RAIN_NEAREST_M 0.01      // RainStreaks.NearestM: nearer, a drop is the lens's own water
            #define RAIN_ROUNDS 3
            #define RAIN_SQRT_PI_2 0.88622693 // sqrt(pi) / 2
            #define RAIN_INV_SQRT_6 0.40824829

            float4 _RainCamera;   // xyz the camera's velocity, world m/s; w the exposure, s
            float4 _RainRead;     // x 1: each row at its own read; y the pupil's diameter over 4, m; z the cut (the feed's grain); w the spectrum's slope, 1/mm
            float4 _RainLens;     // the feed's lens: k1, f (half-widths), the picture's aspect, the field's rows
            float4 _RainFeed;     // the feed's read: k1, the render's coverage (half-widths), its taps, its lines (0: no feed reads the render)
            float4 _RainWindBox;  // xyz the wind box's least corner from the camera, world m
            float4 _RainWindSize; // xyz its size, m
            float4 _RainWind[8];  // the wind at its corners (x + 2 y + 4 z), world m/s
            float4 _RainProbe[7]; // the drop's light: the ambient probe, bands scaled, as unity_SHAr ... unity_SHC
            float _RainSeed;      // the flight's seed, 24 bits
            // per size class
            float4 _RainBin;      // x the window's side, m; y the reach, m; z the fall speed, m/s; w the class's index
            float4 _RainBinDrop;  // x exp(-slope D0), y exp(-slope D1)
            float4 _RainPhase;    // xyz the lattice's phase in the window, 0-1
            float4 _RainShift;    // xyz the window's centre from the camera, world m

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                noperspective float3 read : TEXCOORD0;       // xy the view ray's slopes (x / -z, y / -z); z the row's read, s
                nointerpolation float3 centre : TEXCOORD1;   // the drop at the reference instant, view space m
                nointerpolation float3 velocity : TEXCOORD2; // against the camera, view space m/s
                nointerpolation float2 size : TEXCOORD3;     // x the radius, m; y the feed's sample, rad per metre of depth
                nointerpolation float3 light : TEXCOORD4;
            };

            // pcg4d (Jarzynski and Olano, JCGT 9(3), 2020).
            uint4 Pcg4d(uint4 v)
            {
                v = v * 1664525u + 1013904223u;
                v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
                v ^= v >> 16u;
                v.x += v.y * v.w; v.y += v.z * v.x; v.z += v.x * v.y; v.w += v.y * v.z;
                return v;
            }

            // erf, Abramowitz and Stegun 7.1.26 (RainStreaks.Erf).
            float Erf(float x)
            {
                float ax = abs(x), t = 1.0 / (1.0 + 0.3275911 * ax);
                float y = 1.0 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * exp(-ax * ax);
                return x < 0.0 ? -y : y;
            }

            // The mean of exp(-x^2) over [xa, xb] (RainStreaks.TimeShare).
            float TimeShare(float xa, float xb)
            {
                float dx = xb - xa;
                if (dx < 0.05)
                {
                    float xm = 0.5 * (xa + xb);
                    return exp(-xm * xm);
                }
                return RAIN_SQRT_PI_2 * (Erf(xb) - Erf(xa)) / dx;
            }

            // The read of the field row a view ray is on, s from the field's reference instant, through the feed's lens
            // (PropDisc's ReadUs): slopes is (x, y) / -z in view space.
            float ReadOfRay(float2 slopes)
            {
                float k1 = _RainLens.x;
                float2 pu = _RainLens.y * slopes; // half-widths, y up
                float ru = length(pu), rd = ru;
                [unroll] for (int n = 0; n < 5; n++) // Newton on rd (1 + k1 rd^2) = ru
                    rd -= (rd + k1 * rd * rd * rd - ru) / (1.0 + 3.0 * k1 * rd * rd);
                float pdy = ru > 1e-6 ? pu.y * rd / ru : pu.y;
                float top = 0.5 - 0.5 * pdy * _RainLens.z; // the picture's height from its top, 0-1
                float row = clamp(top * _RainLens.w - 0.5, 0.0, _RainLens.w - 1.0);
                return (row - RAIN_REFERENCE_ROW) * RAIN_LINE_S;
            }

            float ReadOfPoint(float3 positionVS)
            {
                return ReadOfRay(positionVS.xy / max(-positionVS.z, 1e-5));
            }

            // The feed's widest sample spacing at a point of the render, render pixels, never under one (ThinWire's
            // FeedFilterPx with no line direction; FiberCoverage.FeedFilterPx): one pixel when no feed reads the render.
            float FeedSpacingPx(float2 ndc)
            {
                if (_RainFeed.w <= 0.0)
                    return 1.0;
                float2 screen = _ScaledScreenParams.xy;
                float aspect = screen.x / screen.y;
                float k1 = _RainFeed.x, coverage = _RainFeed.y;
                float2 pu = ndc * float2(coverage, coverage / aspect); // half-widths
                float ru = length(pu), rd = ru;
                [unroll] for (int i = 0; i < 4; i++)
                    rd -= (rd + k1 * rd * rd * rd - ru) / (1.0 + 3.0 * k1 * rd * rd);
                float2 pd = ru > 1e-6 ? pu * (rd / ru) : pu;
                float m = 1.0 + k1 * rd * rd;
                float perHalfWidth = screen.x / (2.0 * coverage); // render pixels
                float2 tap = float2(m + 2.0 * k1 * pd.x * pd.x, 2.0 * k1 * pd.x * pd.y) * (2.0 / _RainFeed.z * perHalfWidth);
                float2 fieldLine = float2(2.0 * k1 * pd.x * pd.y, m + 2.0 * k1 * pd.y * pd.y) * (2.0 / (aspect * _RainFeed.w) * perHalfWidth);
                return max(max(length(tap), length(fieldLine)), 1.0);
            }

            // The wind at a point from the camera, world m/s: trilinear in the box, held outside it.
            float3 WindAt(float3 fromCamera)
            {
                float3 t = saturate((fromCamera - _RainWindBox.xyz) / max(_RainWindSize.xyz, 1e-3));
                float3 low0 = lerp(_RainWind[0].xyz, _RainWind[1].xyz, t.x), high0 = lerp(_RainWind[2].xyz, _RainWind[3].xyz, t.x);
                float3 low1 = lerp(_RainWind[4].xyz, _RainWind[5].xyz, t.x), high1 = lerp(_RainWind[6].xyz, _RainWind[7].xyz, t.x);
                return lerp(lerp(low0, high0, t.y), lerp(low1, high1, t.y), t.z);
            }

            // The drop's light toward the camera along the unit world direction from the camera through it: the scaled
            // probe, evaluated as Unity evaluates unity_SHAr ... unity_SHC.
            float3 DropLight(float3 direction)
            {
                float4 n1 = float4(direction, 1.0);
                float3 l = float3(dot(_RainProbe[0], n1), dot(_RainProbe[1], n1), dot(_RainProbe[2], n1));
                float4 n2 = direction.xyzz * direction.yzzx;
                l += float3(dot(_RainProbe[3], n2), dot(_RainProbe[4], n2), dot(_RainProbe[5], n2));
                l += _RainProbe[6].rgb * (direction.x * direction.x - direction.y * direction.y);
                return max(l, 0.0);
            }

            // The footprint's standard deviation at a depth, m.
            float Footprint(float radius, float sampleRad, float depth)
            {
                return sqrt(radius * radius * 0.25 + _RainRead.y * _RainRead.y + sampleRad * sampleRad * depth * depth);
            }

            Varyings RainVertex(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
            {
                Varyings o = (Varyings)0;
                o.positionCS = float4(0.0, 0.0, -2.0, 1.0); // outside the clip volume: a drop not drawn

                // The drop's place in its window, and its size.
                uint4 h = Pcg4d(uint4(instanceID, (uint)_RainBin.w, (uint)_RainSeed, 0x9E3779B9u));
                float4 u = float4(h >> 8u) * (1.0 / 16777216.0);
                float3 fromCamera = (frac(u.xyz + _RainPhase.xyz) - 0.5) * _RainBin.x + _RainShift.xyz;
                if (length(fromCamera) > _RainBin.y)
                    return o;
                float diameterMm = -log(_RainBinDrop.x - u.w * (_RainBinDrop.x - _RainBinDrop.y)) / _RainRead.w;
                float radius = 0.0005 * diameterMm;

                // Against the camera, view space.
                float3 velocityWS = WindAt(fromCamera) + float3(0.0, -_RainBin.z, 0.0) - _RainCamera.xyz;
                float3 c0 = mul((float3x3)UNITY_MATRIX_V, fromCamera);
                float3 v = mul((float3x3)UNITY_MATRIX_V, velocityWS);
                float exposure = _RainCamera.w;
                bool rowTimed = _RainRead.x > 0.5;

                // The stretch of its path the exposure can hold: every row's, or the reference instant's.
                float t0 = -exposure, t1 = 0.0;
                if (rowTimed)
                {
                    t0 = -RAIN_REFERENCE_ROW * RAIN_LINE_S - exposure;
                    t1 = (_RainLens.w - 1.0 - RAIN_REFERENCE_ROW) * RAIN_LINE_S;
                }
                // In front of the lens: z(t) = c0.z + v.z t <= -nearest (design 3b.8: the render's near plane is not the lens).
                float nearest = RAIN_NEAREST_M;
                if (abs(v.z) > 1e-6)
                {
                    float crossing = (-nearest - c0.z) / v.z;
                    if (v.z > 0.0)
                        t1 = min(t1, crossing);
                    else
                        t0 = max(t0, crossing);
                }
                else if (-c0.z < nearest)
                    return o;
                if (t1 <= t0)
                    return o;

                float2 screen = _ScaledScreenParams.xy;
                float pixelRad = 2.0 / (abs(UNITY_MATRIX_P._m11) * screen.y); // the render's radians per pixel at its centre
                if (rowTimed)
                {
                    // The feed's field lines at the centre, render pixels apart (one when no feed reads the render).
                    float linePx = _RainFeed.w > 0.0 ? max(screen.y / (_RainFeed.y * _RainFeed.w), 1.0) : 1.0;
                    [unroll] for (int k = 0; k < RAIN_ROUNDS; k++)
                    {
                        float lo = 1e9, hi = -1e9;
                        [unroll] for (int j = 0; j < 5; j++)
                        {
                            float r = ReadOfPoint(c0 + v * lerp(t0, t1, j * 0.25));
                            lo = min(lo, r);
                            hi = max(hi, r);
                        }
                        // The drop's own rows where it is nearest, the feed's sample at its widest (twice the centre's), and two.
                        float depthNear = max(min(-(c0.z + v.z * t0), -(c0.z + v.z * t1)), nearest);
                        float sigmaPx = sqrt((radius * radius * 0.25 + _RainRead.y * _RainRead.y) / (depthNear * depthNear * pixelRad * pixelRad)
                            + linePx * linePx * 0.6666667);
                        float pad = 0.1 * (hi - lo) + (2.0 + RAIN_WIDE * sigmaPx / linePx) * RAIN_LINE_S;
                        t0 = max(t0, lo - exposure - pad);
                        t1 = min(t1, hi + pad);
                    }
                    if (t1 <= t0)
                        return o;
                }

                // The stretch's ends and middle in the render.
                float3 p0 = c0 + v * t0, p1 = c0 + v * t1, pm = c0 + v * (0.5 * (t0 + t1));
                float4 clip0 = mul(UNITY_MATRIX_P, float4(p0, 1.0)), clip1 = mul(UNITY_MATRIX_P, float4(p1, 1.0));
                float4 clipM = mul(UNITY_MATRIX_P, float4(pm, 1.0));
                float2 ndc0 = clip0.xy / clip0.w, ndc1 = clip1.xy / clip1.w;

                // The feed's sample at the middle, rad per metre of depth: the tent's deviation, round, of the sample's area.
                float depthM = -pm.z, distanceM = length(pm);
                float sampleRad = FeedSpacingPx(clipM.xy / clipM.w) * RAIN_INV_SQRT_6 * pixelRad * sqrt(depthM / distanceM);

                // The cut, where the stretch is nearest: the drop's greatest share of a sample against the feed's grain.
                float3 pn = clip0.w < clip1.w ? p0 : p1;
                float3 lineN = pn / length(pn);
                float3 vAcross = v - lineN * dot(v, lineN);
                float sigmaN = Footprint(radius, sampleRad, min(clip0.w, clip1.w));
                float halfWindow = length(vAcross) * exposure * 0.35355339 / sigmaN; // w T / (2 sqrt(2) sigma)
                float peak = radius * radius / (2.0 * sigmaN * sigmaN) * TimeShare(-halfWindow, halfWindow);
                if (peak < _RainRead.z)
                    return o;

                // A quad round the stretch, RAIN_WIDE sigmas and a pixel wide at each end.
                float2 halfScreen = 0.5 * screen;
                float wide0 = RAIN_WIDE * Footprint(radius, sampleRad, clip0.w) / (clip0.w * pixelRad) + 1.0;
                float wide1 = RAIN_WIDE * Footprint(radius, sampleRad, clip1.w) / (clip1.w * pixelRad) + 1.0;
                float2 pad0 = wide0 / halfScreen, pad1 = wide1 / halfScreen;
                float2 least = min(ndc0 - pad0, ndc1 - pad1), most = max(ndc0 + pad0, ndc1 + pad1);
                if (least.x > 1.0 || most.x < -1.0 || least.y > 1.0 || most.y < -1.0)
                    return o;

                float2 s0 = ndc0 * halfScreen, s1 = ndc1 * halfScreen;
                float2 way = s1 - s0;
                float stretch = length(way);
                way = stretch > 1e-3 ? way / stretch : float2(1.0, 0.0);
                float2 across = float2(-way.y, way.x);
                // Six vertices, two triangles: corners 0 1 2 and 3 2 1 (Unity's DrawProcedural has no strip topology).
                uint cornerID = vertexID < 3u ? vertexID : 6u - vertexID;
                bool farEnd = cornerID >= 2u;
                float turn = (cornerID & 1u) != 0u ? 1.0 : -1.0;
                float2 corner = farEnd ? s1 + (way + across * turn) * wide1 : s0 + (across * turn - way) * wide0;
                float4 clipEnd = farEnd ? clip1 : clip0;
                float2 ndc = corner / halfScreen;
                // At its own depth, or at the render's near plane when it is nearer (nothing of the scene is): the fragment's
                // ray is the pixel's whatever the depth it is drawn at.
                float4 clipDrawn = mul(UNITY_MATRIX_P, float4(0.0, 0.0, -max(clipEnd.w, _ProjectionParams.y * 1.02), 1.0));
                o.positionCS = float4(ndc * clipDrawn.w, clipDrawn.z, clipDrawn.w);

                float2 slopes = float2((ndc.x + UNITY_MATRIX_P._m02) / UNITY_MATRIX_P._m00, (ndc.y + UNITY_MATRIX_P._m12) / UNITY_MATRIX_P._m11);
                o.read = float3(slopes, rowTimed ? ReadOfRay(slopes) : 0.0);
                o.centre = c0;
                o.velocity = v;
                o.size = float2(radius, sampleRad);
                o.light = DropLight(normalize(fromCamera));
                return o;
            }

            float4 RainFragment(Varyings i) : SV_Target
            {
                float3 ray = normalize(float3(i.read.xy, -1.0));
                // The drop across the pixel's ray: e(t) = |cAcross + vAcross t|^2, least at t = -qb / qa.
                float alongC = dot(i.centre, ray), alongV = dot(i.velocity, ray);
                float3 cAcross = i.centre - ray * alongC, vAcross = i.velocity - ray * alongV;
                float qa = dot(vAcross, vAcross), qb = dot(cAcross, vAcross);
                float exposure = _RainCamera.w;
                float tb = i.read.z, ta = tb - exposure;
                bool moving = qa > 1e-8;
                float closest = moving ? -qb / qa : 0.5 * (ta + tb);
                // The miss as a vector, not qc - qb^2 / qa: the difference of two near-equal squares loses a far drop's millimetres.
                float3 miss = moving ? cAcross + vAcross * closest : cAcross;
                float miss2 = dot(miss, miss);

                // The footprint where the drop is nearest the ray inside the row's exposure.
                float depth = (alongC + alongV * clamp(closest, ta, tb)) * -ray.z;
                clip(depth - RAIN_NEAREST_M);
                float sigmaM = Footprint(i.size.x, i.size.y, depth);
                float twoSigma2 = 2.0 * sigmaM * sigmaM;
                float scale = sqrt(qa / twoSigma2);
                float alpha = saturate(i.size.x * i.size.x / twoSigma2 * exp(-miss2 / twoSigma2) * TimeShare(scale * (ta - closest), scale * (tb - closest)));
                clip(alpha - 0.0001); // the quad's own edge: 3 sigmas off the path a drop at the cut is at 1.2e-4
                return float4(i.light * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
