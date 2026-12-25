using System;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Contact
{
    /// <summary>A corner's leg tip in soil as the last Forces left it (w17-four-legs, ContactModel.TipOf): the leg's deflection
    /// along the soil's normal (m, below 0 stretched by a hold), the tip's sink below the soil's surface and its deepest (m), the
    /// soil's push on its face, the shaft's grip along it (+ against its going in) and the wet face's suction (N), the net force
    /// along the normal with the soil's damping (N, below 0 a hold), the soil's resistance before the shaft across (N), the anchor's
    /// friction this step (world N) and the series solve's residual (N).</summary>
    public struct TipSoil
    {
        public bool Engaged, Sliding;
        public byte Surface;
        public int Object, Shape;
        public double Deflection, Sink, Max, Bearing, Grip, Pull, Force, Lateral, Residual;
        public Double3 Friction;
    }

    /// <summary>A leg's tube in its socket's play as the last Forces left it (w26-contact-step 1.2, design §5.2, ContactModel.SocketOf):
    /// its offset at the tip (body, m, within the play's radius), the seat's static and kinetic holds there in that step (N, μ·|P|·g/L;
    /// 0 when nothing held it: the tube free in its play, Played's), the push across past it that the tube's give and the anchor carried
    /// (m; 0 when free), whether the seat slid, and whether the tube stood at its stop (the socket's wall bearing).</summary>
    public struct TubeSocket
    {
        public Double3 Offset;
        public double Hold, Slip, Push;
        public bool Sliding, AtStop;
    }

    /// <summary>How the start's set-down left the drone (ContactModel.SetDown, w24-flight-fixes 1.1; EventKind.SetDown's Index, low
    /// 4 bits).</summary>
    public enum SetDownOutcome : byte
    {
        /// <summary>Not set down: no tips, a tip off or over a hole, a start off the ground or on a slope past SetDownReach.</summary>
        None = 0,

        /// <summary>On its four tips alone, model 106's way and bits: balanced, and nothing else of the drone on the ground.</summary>
        Tips = 1,

        /// <summary>As a rigid frame on everything that reaches the ground (model 111).</summary>
        Frame = 2,

        /// <summary>No pose balanced: the drone as placed, its tips out of the soil, settled by its own physics before t = 0.</summary>
        Refused = 3,
    }

    /// <summary>Why a set-down's pose was not used (EventKind.SetDown's Index, high 4 bits): for Frame the four tips' own pose, for
    /// Refused the frame's.</summary>
    public enum SetDownWhy : byte
    {
        None = 0,

        /// <summary>The step's law left more than SetDownForce along the legs or SetDownMoment across them on the drone there.</summary>
        Unbalanced = 1,

        /// <summary>The solve left a pose or a force that is not finite.</summary>
        NotFinite = 2,

        /// <summary>A tip moved past SetDownFar from its placed point, or the body turned past SetDownTilt.</summary>
        Far = 3,

        /// <summary>Another shape of the drone (the canister's nozzle, its cone or body) reached the ground there, or under the press.</summary>
        OtherShape = 4,
    }

    /// <summary>
    /// The legs' tips in the soil (w17-four-legs design decisions 1–4 and 6, ContactSpec.LegTips): each corner's one support is its
    /// leg's tip, a small penetrometer, met by the soil it stands in (the ground's surface where SampleGround has it, else the deepest
    /// soil shape the support touches). Every law is closed form (+ − × ÷ √), one node a corner, in series with the leg's springs by
    /// the series solve's safeguarded Newton steps, allocation-free.
    /// - The face (design 1): a disc of the support's radius plugged by the soil (A_t = πr²), met by a resistance growing from nothing
    ///   at the loose surface, q(z) = q_t·z/z_ref (surfaces.json's tip_resistance_pa), so its loading line is K·z, K = k_t·A_t,
    ///   k_t = q_t/z_ref; on the way out it unloads on Wong's line from its deepest sink z_m at the slope max(K, k_e), k_e Sneddon's
    ///   rigid punch 2aE/(1 − ν²) on E = α_E·q(z_m): an elastic return δ_e = (1 − ν²)·A_t/(2a·α_E) whatever the depth. The firm layer
    ///   past max_sink and the soil's damping c_s·A_t are the table's.
    /// - The shaft (design 2): the soil grips the embedded shaft, r_s·q(z) over πD·dz and, wet, the interface's adhesion c_a·πD·z_e,
    ///   both ways: a stick element along the leg, its spring FrictionStiffnessRatio times the face's unloading stiffness, held to
    ///   H(z_e) = r_s·k_t·πD·z_e²/2 + c_a·πD·z_e, so it adds to the face's resistance on the way in and holds on the way out, falling
    ///   to nothing as the tip comes out. While it holds, the soil's damping c_s over the wall πD·z_e joins the face's, in series with
    ///   the leg's (w25). Wet, the face's suction by the table's cohesive law over A_t (Soil.Cohesion). Nothing is stored but the
    ///   leg's and the stick's few microjoules: a held leg lets go over its depth, never by a snap.
    /// - Across (design 3): the anchor holds while the tip is in the soil (z_e &gt; 0) or presses, to μ·Fn + c_a·A_t + P(z_e), P the
    ///   soil before the shaft, Matlock 1970's p_u = (3 + J·z/D)·c_u·D up to 9·c_u·D on c_u = q(z)/N_kt, integrated over the shaft;
    ///   its spring FrictionStiffnessRatio times the face's unloading stiffness in series with the leg's side give.
    /// - Prints (design 6): a tip that leaves keeps its hole's deepest sink in a ring, so one landing in the same hole (within the
    ///   tip's radius) starts from it.
    /// - The start (design 4): each tip's set-down load over its static share, leg.setdown, drawn at the flight's start (SetDown).
    /// A rigid surface, or any object (Surface 0) under the tip, leaves the corner to the leg alone on its points, as the skids'.
    /// </summary>
    public sealed partial class ContactModel
    {
        const double TipPi = 3.141592653589793;

        /// <summary>The tips' ring of holes (design 6, assumed: two a corner).</summary>
        public const int TipPrintRing = 8;

        /// <summary>A start's tips stand on the ground when each one's sink at the start pose is within this, m (assumed: a placement
        /// on the surface to a millimetre; a start farther off is in the air or on something else, and is not set down).</summary>
        public const double SetDownReach = 0.001;

        // A corner's leg tip in soil.
        struct Tip
        {
            public bool Known, Engaged;
            public int Support;                  // the corner's tip support shape
            public int Object, Shape;            // the soil's identity: the ground (its surface) or a soil shape
            public byte Surface;
            public double X;                     // the leg's deflection along the soil's normal, m (below 0 stretched by a hold)
            public double Max;                   // the deepest sink, m
            public double Sink, Grip;            // the last step's sink (m) and the shaft's grip there (N): the stick's state
            public double Wet;                   // the face's wetted area since it last let go, m² (0 dry)
            public Double3 Anchor, AnchorBody;   // the stick anchor across (world) and the material point stuck there (body)
            public bool Anchored, Sliding;
            public double SetDown;               // leg.setdown, the start's draw
            public double StartSink, StartMax;   // the start's set: its rest sink and its deepest, m (0 when not set down)
            public double Peak, PeakDepth;       // the hold's peak since it last pressed (N) and the embedment there (m)
            public byte PeakCause;               // the hold's main part at its peak: 1 the grip, 2 the suction, 3 the adhesion
            public bool Freed;                   // a TipFreed to log in this step's LegSums
            public double FreedSpeed;
            public Double3 FreedPoint;
            public double Embedded, Lateral;     // this step's embedment (m) and the soil's resistance before the shaft (N)
            public double Unload;                // this step's unloading stiffness of the face, N/m
            public TipSoil Last;
        }

        struct TipPrint
        {
            public bool Used;
            public int Object, Shape;
            public byte Surface;
            public Double3 Point, N;             // the tip's centre as it left (world) and the soil's normal there
            public double Max;
        }

        TipPrint[] _tipPrints;
        int _tipPrintNext;
        double _tipArea, _tipReturn;             // A_t (m²) and the face's elastic return δ_e (m)
        bool _tipsStarted;
        SetDownOutcome _startOutcome;            // how the set-down left the drone, and its event (Frame, Refused)
        FlightEvent _startEvent;
        double _tipsAloneForce = double.NaN, _tipsAloneMoment = double.NaN, _tipsAloneOther = double.NaN;
        // A tip at rest on a rigid surface (its leg on the ground's law, not the soil's): its ground anchor's stretch at the rest,
        // which the flight's first step takes for its fresh anchor (LegTrials); held until then. Allocated at the start.
        bool[] _restHeld;
        Double3[] _restStretch;

        // Each leg's tube in its socket's play (w26-contact-step 1.2, design §5.2): its offset (body) and its seat's state, moved once
        // a step (Socket).
        readonly TubeSocket[] _sockets = new TubeSocket[4];

        // The tips (design 1–4) from the spec: each corner's one support, its draw, the face's constants, and the wet sets' checks.
        Tip[] Tips(FlightRandom random)
        {
            double a = _spec.TipRadius, d = _spec.ShaftDiameter;
            if (!(a > 0) || !(d > 0)) throw new ArgumentException("the legs' tips need their radius and their shaft's diameter (ContactSpec.TipRadius, ShaftDiameter)");
            _tipArea = TipPi * a * a;
            _tipReturn = (1 - _spec.TipPoisson * _spec.TipPoisson) * _tipArea / (2 * a * _spec.TipModulusRatio);
            _tipPrints = new TipPrint[TipPrintRing];
            var tips = new Tip[4];
            for (int i = 0; i < _shapes.Length; i++)
            {
                ContactShape s = _shapes[i];
                if (s.Role != ContactRole.Support || s.Corner < 0 || s.Corner >= 4) continue;
                if (tips[s.Corner].Known) throw new ArgumentException("a leg's tip is its corner's one support: corner " + s.Corner + " has two");
                tips[s.Corner] = new Tip { Known = true, Support = i, SetDown = _spec.SetDownMin };
            }
            // The start's set-down, a stream of its own so no other draw moves (PHY-24): four draws, logged with their bounds.
            if (random != null)
            {
                SeedStream st = random.Open("leg.setdown");
                for (int c = 0; c < 4; c++)
                    tips[c].SetDown = random.Draw(ref st, "leg.setdown." + LegDamage.Names[c], _spec.SetDownMin, _spec.SetDownMax);
            }
            return tips;
        }

        // ---- The tip's laws (closed forms) -----------------------------------------------------------------------------------

        // The face's loading stiffness K = k_t·A_t (N/m) in a set, k_t = q_t/z_ref.
        double TipStiffness(in SoilSet set) => set.TipResistance / _spec.TipReferenceDepth * _tipArea;

        // The face's unloading stiffness from a deepest sink zMax: max(K, k_e), k_e = K·z_m/δ_e (Sneddon's punch on α_E·q(z_m)).
        double TipUnload(double k, double zMax) => zMax > _tipReturn ? k * (zMax / _tipReturn) : k;

        // The soil's push on the face at sink z (N) and its rate (N/m): the loading line past the deepest, else Wong's unloading line
        // (never below 0), and the firm layer past max_sink.
        double TipBearing(in SoilSet set, double k, double ku, double zMax, double z, out double rate)
        {
            double f;
            rate = 0;
            if (!(z > 0)) return 0;
            if (z >= zMax)
            {
                f = k * z;
                rate = k;
            }
            else
            {
                f = k * zMax - ku * (zMax - z);
                if (f > 0) rate = ku;
                else f = 0;
            }
            if (z > set.MaxSink)
            {
                double firm = _spec.Surfaces.FirmLayer * _tipArea;
                f += firm * (z - set.MaxSink);
                rate += firm;
            }
            return f;
        }

        // The shaft's hold along it at embedment z (N): its grip r_s·k_t·πD·z²/2 and, wet, the interface's adhesion c_a·πD·z; and the
        // rate d/dz (N/m).
        double TipHold(in SoilSet set, double z, out double rate, out double grip)
        {
            rate = 0;
            grip = 0;
            if (!(z > 0)) return 0;
            double g = _spec.ShaftFriction * (set.TipResistance / _spec.TipReferenceDepth) * TipPi * _spec.ShaftDiameter / 2;
            double w = set.InterfaceAdhesion * TipPi * _spec.ShaftDiameter;
            grip = g * z * z;
            rate = 2 * g * z + w;
            return grip + w * z;
        }

        // The soil before the embedded shaft across it (N, design 3): Matlock 1970's p_u = (3 + J·z/D)·c_u·D up to 9·c_u·D, c_u =
        // q(z)/N_kt, over the shaft: (k_t·D/N_kt)(1.5·z² + J·z³/(3D)) to z_c = 6D/J, then 9·k_t·D·(z² − z_c²)/(2·N_kt) more.
        double TipLateral(in SoilSet set, double z)
        {
            if (!(z > 0)) return 0;
            double d = _spec.ShaftDiameter, j = _spec.LateralGrowth, kt = set.TipResistance / _spec.TipReferenceDepth;
            double c = kt * d / _spec.ConeFactor, zc = j > 0 ? 6 * d / j : double.PositiveInfinity;
            if (z <= zc) return c * (1.5 * z * z + j * z * z * z / (3 * d));
            return c * (1.5 * zc * zc + j * zc * zc * zc / (3 * d)) + 4.5 * c * (z * z - zc * zc);
        }

        // The wet face's suction at sink z (N, toward the soil) and its rate d/dz (N/m): the table's cohesive law (Soil.Cohesion) over
        // the wetted area at the face's separation above its hole's set (where the unloading line falls to 0), on the face's unloading
        // modulus per area.
        double TipSuction(in SoilSet set, in Tip t, double k, double ku, double z, out double rate)
        {
            rate = 0;
            if (!(t.Wet > 0) || !(set.Adhesion > 0)) return 0;
            double set0 = t.Max - k * t.Max / ku;
            double pull = Soil.Cohesion(set, ku / _tipArea, t.Wet, set0 - z, out double slope);
            rate = slope; // d(pull)/ds, s = set − z: the suction falls as z rises in its rise, and back
            return pull;
        }

        // The soil's whole force on the tip along the normal at sink z (N, + pushing it out): the face, the shaft's stick element from
        // its last state (held to ±H), less the suction; and its rate d/dz.
        double TipForce(in SoilSet set, in Tip t, double k, double ku, double kg, double z, out double rate, out double bearing, out double grip,
            out double pull)
        {
            bearing = TipBearing(set, k, ku, t.Max, z, out double rb);
            double h = TipHold(set, z > 0 ? z : 0, out double rh, out _);
            double g = t.Grip + kg * (z - t.Sink), rg = kg;
            if (g > h)
            {
                g = h;
                rg = rh;
            }
            else if (g < -h)
            {
                g = -h;
                rg = -rh;
            }
            grip = g;
            pull = TipSuction(set, t, k, ku, z, out double rp);
            rate = rb + rg + rp;
            return bearing + g - pull;
        }

        // ---- The corner -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Corner c's tip in soil (design 1–3): the series solve with the leg along the soil's normal (its springs this step, as the
        /// half-skid's: LegGive, the side give by the tilt, the lever's rise, the anchor's stretch), the face's force, the shaft's grip,
        /// their damping and the suction, and the corner's one point for the legs' law (TipTrial). False leaves the corner to the
        /// leg alone on its points (no soil under the tip, a rigid surface, or an object under it).
        /// </summary>
        bool TipCorner(int c, in FlightState s, ref Corners compression)
        {
            ref Tip t = ref _tips[c];
            int i = t.Support;
            Double3 centre = World(s, _shapes[i].A);
            if (_off[i])
            {
                if (t.Engaged) LeaveTip(c, centre, false);
                return false;
            }
            // The soil under it: the ground where its sample has a surface, else the deepest soil shape it touches; any object
            // (Surface 0) it presses leaves it to the leg's points.
            bool other = false;
            int soilPair = -1;
            double soilDepth = double.NegativeInfinity;
            for (int j = 0; j < _count[i]; j++)
            {
                ref Pair p = ref _pairs[i * PairsPerShape + j];
                if (!p.Touching || p.Suppressed) continue;
                if (p.Surface == WorldIds.NoSurface)
                {
                    if (p.Depth > 0) other = true;
                    continue;
                }
                if (p.Depth > soilDepth)
                {
                    soilDepth = p.Depth;
                    soilPair = j;
                }
            }
            ref Pair g = ref _ground[i];
            bool shape = soilPair >= 0 && (g.Surface == WorldIds.NoSurface || soilDepth > g.Depth);
            ref Pair soil = ref shape ? ref _pairs[i * PairsPerShape + soilPair] : ref g;
            double delta = soil.Depth;
            Double3 n = soil.N;
            byte surface = soil.Surface;
            int obj = shape ? soil.Object : WorldIds.Ground, shp = shape ? soil.Shape : 0;
            bool soft = surface != WorldIds.NoSurface && _surfaceRow[surface].Known && !_soil[surface].Rigid && _soil[surface].TipResistance > 0;
            if (t.Engaged && (other || !soft || t.Object != obj || t.Shape != shp || t.Surface != surface))
            {
                t.FreedSpeed = Double3.Dot(PointVelocity(s, centre), n);
                LeaveTip(c, centre, true, n);
            }
            if (other || !soft) return false;
            if (!t.Engaged && !(delta > 0)) return false;
            if (!t.Engaged) LandTip(c, obj, shp, surface, centre, n);

            // The leg's springs along the soil's normal (the half-skid's series block, SoilCorner; no frame on four legs).
            SoilSet set = _soil[surface];
            LegGive(c, out double k0, out double c0leg, out double legSide, out double legSideDamp);
            Double3 legUp = s.Attitude.Rotate(new Double3(0, 1, 0));
            bool lever = _spec.LegLeverLength > 0 && legSide > 0;
            if (lever) legUp = LeverAxis(c, s, legUp);
            double along = 0;
            Double3 across = default, dt = default;
            if (_legs != null && _legs.Moved(c))
            {
                along = _legs.AxialOffset(c);
                across = s.Attitude.Rotate(_legs.LateralOffset(c));
            }
            if (t.Anchored)
            {
                dt = World(s, t.AnchorBody) - t.Anchor;
                dt = dt - n * Double3.Dot(n, dt);
            }
            double ratio = _spec.FrictionStiffnessRatio;
            double cu = Double3.Dot(legUp, n), ud = Double3.Dot(legUp, dt);
            double kq0 = legSide > 0 ? Series(legSide, ratio * k0) : 0, rise = 0;
            if (lever)
            {
                Double3 d0 = n * t.X - dt;
                double a0 = Double3.Dot(legUp, d0) - along;
                Socket(c, d0 - legUp * Double3.Dot(legUp, d0) - across, s, _side[c], false, out Double3 lat0, out _);
                Lever(a0, lat0.Length(), k0, 0, legSide, _spec.LegLeverLength, SwayCap(c), out double secant0, out rise);
                kq0 = OnAnchor(secant0, ratio * k0);
            }
            double kN = k0 * cu * cu + kq0 * (1 - cu * cu);
            double b = k0 * cu * (ud + along + rise) - kq0 * cu * ud + kq0 * Double3.Dot(n, across);

            // The series solve: kN·x − b = F(δ − x), F the soil's whole force (rising in z: the leg is far stiffer than the hold's
            // fall), safeguarded Newton from the last step's x. The bracket: no further than the leg reaches a tip lifted out (z ≤ 0,
            // where only the suction holds), no more stretched than the whole hold a millimetre deeper and the suction's peak pull.
            double k = TipStiffness(set), ku = TipUnload(k, t.Max), kg = ratio * ku;
            double holdCap = TipHold(set, (delta > 0 ? delta : 0) + 0.001, out _, out _) + set.Adhesion * t.Wet;
            double hi = DetMath.Max(delta, b / kN), lo = DetMath.Min(0, b / kN) - holdCap / kN;
            double x = DetMath.Min(hi, DetMath.Max(lo, t.X));
            for (int it = 0; it < NewtonSteps; it++)
            {
                double fs = TipForce(set, t, k, ku, kg, delta - x, out double rs, out _, out _, out _);
                double residual = kN * x - b - fs, slope = kN + rs;
                if (residual == 0) break;
                if (residual > 0) hi = x;
                else lo = x;
                double next = slope > 0 ? x - residual / slope : 0.5 * (lo + hi);
                x = next >= lo && next <= hi ? next : 0.5 * (lo + hi);
            }
            double z = delta - x;
            double force = TipForce(set, t, k, ku, kg, z, out double stiffness, out double bearing, out double grip, out double pull);

            // The soil's damping c_s over what of the tip moves it, in series with the leg's, at its closing speed: the face's A_t while
            // it presses, and the shaft's wall πD·z_e while its grip holds (w25: the grip's stick is the soil around the shaft, and its
            // spring alone left a tip held by it undamped, a drone at rest on such tips rocking for good); each part's share by its
            // area, the face's never pulling, the grip's within its hold.
            Double3 point = centre - n * _shapes[i].Radius;
            double vn = Double3.Dot(PointVelocity(s, point), n);
            double embedded = z > 0 ? z : 0, lateral = TipLateral(set, embedded), hold = TipHold(set, embedded, out _, out _);
            double faceArea = bearing > 0 ? _tipArea : 0, wall = embedded > 0 && grip < hold && grip > -hold ? TipPi * _spec.ShaftDiameter * embedded : 0;
            double area = faceArea + wall, cs = area > 0 && set.Damping > 0 ? Series(c0leg, set.Damping * area) : 0, face = bearing, held = grip;
            if (cs > 0)
            {
                face -= cs * vn * (faceArea / area);
                held -= cs * vn * (wall / area);
            }
            if (face < 0) face = 0;
            if (held > hold) held = hold;
            else if (held < -hold) held = -hold;
            double fn = face + held - pull;

            // The hold's peak and its main part since the face last pressed; a tip out of the soil with nothing holding it lets go.
            if (bearing > 0 && fn > 0) t.Peak = t.PeakDepth = 0;
            else if (-fn > t.Peak)
            {
                double adhesion = set.InterfaceAdhesion * TipPi * _spec.ShaftDiameter * embedded, shaft = -grip;
                t.Peak = -fn;
                t.PeakDepth = embedded;
                t.PeakCause = pull >= shaft ? (byte)2 : shaft > 0 && adhesion > shaft - adhesion ? (byte)3 : (byte)1;
            }
            t.Grip = grip;
            t.Sink = z;
            t.X = x;
            t.Embedded = embedded;
            t.Lateral = lateral;
            t.Unload = ku;
            if (set.Adhesion > 0)
            {
                if (bearing > 0) t.Wet = _tipArea;
                else if (t.Max - k * t.Max / ku - z >= set.AdhesionRelease) t.Wet = 0;
            }
            t.Last = new TipSoil
            {
                Engaged = true, Surface = surface, Object = obj, Shape = shp, Deflection = x, Sink = z, Max = DetMath.Max(t.Max, z), Bearing = bearing,
                Grip = grip, Pull = pull, Force = fn, Lateral = lateral, Residual = kN * x - b - force, Sliding = t.Sliding,
            };
            if (z > t.Max) t.Max = z;
            if (!(z > 0) && !(pull > 0))
            {
                // Out of the soil: nothing holds it any more (the grip and the face are nothing at z ≤ 0).
                t.FreedSpeed = vn;
                LeaveTip(c, centre, true, n);
                return false;
            }
            compression[c] = z;
            TipTrial(c, ref t, s, legUp, n, point, x, fn, stiffness, cs, k0, legSide, legSideDamp, along, across, set, lateral, embedded,
                shape ? soilPair : -1, i);
            // The support's own ground anchor stands aside while the soil carries the corner.
            g.Anchored = false;
            return true;
        }

        // The tip's point for the legs' law (SoilTrial's on four legs): the leg's push along the soil's normal its solve's, across it
        // the side give in series with the anchor (FrictionStiffnessRatio × the face's unloading stiffness), damped as p7g's points;
        // the anchor held while the tip presses or is in the soil.
        void TipTrial(int c, ref Tip t, in FlightState s, Double3 up, Double3 n, Double3 point, double x, double fn, double soilStiffness, double cn,
            double k0, double legSide, double legSideDamp, double along, Double3 across, in SoilSet set, double lateral, double embedded,
            int creditPair, int creditShape)
        {
            double give = _side[c]; // the last step's, which the socket's law reads (w26-contact-step 1.2)
            ref SoilPoint sp = ref _soilPoint[c];
            double ratio = _spec.FrictionStiffnessRatio, anchor = ratio * t.Unload;
            double kq = legSide > 0 ? Series(legSide, anchor) : 0;
            bool lever = _spec.LegLeverLength > 0 && legSide > 0;
            double cq = legSideDamp > 0 && cn > 0 ? Series(legSideDamp, DetMath.Sqrt(ratio) * cn) : 0;
            _axial[c] = soilStiffness > 0 ? Series(k0, soilStiffness) : 0;
            _side[c] = kq;
            _tubeSide[c] = legSide;
            _legTouching[c] = true;
            sp.On = true;
            sp.Static = set.StaticFriction;
            sp.Kinetic = set.KineticFriction;
            sp.Adhesion = set.InterfaceAdhesion * _tipArea;
            sp.Side = sp.End = lateral;
            sp.Axis = default;
            sp.Along = k0;
            sp.Across = kq;
            sp.AcrossF = 0;
            sp.Pull = default;
            sp.Shape = creditShape;
            sp.Pair = creditPair;
            ref Pair q = ref sp.Foot;
            q.N = n;
            q.Point = point;
            q.Share = 1;
            q.Overlap = 1;
            if (!(fn > 0) && !(embedded > 0))
            {
                t.Anchored = false;
                q.Force = n * fn;
                q.Stretch = default;
                q.Drift = default;
                return;
            }
            if (!t.Anchored)
            {
                t.Anchor = point;
                t.AnchorBody = s.Attitude.InverseRotate(point - s.Position);
                t.Anchored = true;
                t.Sliding = false;
            }
            Double3 held = World(s, t.AnchorBody), dt = held - t.Anchor;
            dt = dt - n * Double3.Dot(n, dt);
            if (Reached(c, ref dt)) t.Anchor = held - dt;
            Double3 v = PointVelocity(s, held);
            Double3 d = n * x - dt;
            double a = Double3.Dot(up, d) - along, va = Double3.Dot(up, v);
            Socket(c, d - up * Double3.Dot(up, d) - across, s, give, true, out Double3 lat, out _);
            Double3 trial;
            if (lever)
            {
                double delta = lat.Length(), force = Lever(a, delta, k0, -cn * va, legSide, _spec.LegLeverLength, SwayCap(c), out double secant, out _);
                kq = OnAnchor(secant, anchor);
                _side[c] = kq;
                _tubeSide[c] = secant;
                sp.Across = kq;
                _lean[c] = delta;
                trial = up * force + lat * kq - (v - up * va) * cq;
            }
            else trial = up * (k0 * a - cn * va) + lat * kq - (v - up * va) * cq;
            q.Force = n * fn + (trial - n * Double3.Dot(n, trial));
            q.Stretch = dt;
            q.Drift = lat;
        }

        // The tip's point within its anchor's hold (TipFinal's limit), the anchor left as it is: the load the legs' law judges, a hold's
        // pull along the normal included.
        Double3 TipConed(int c)
        {
            ref SoilPoint sp = ref _soilPoint[c];
            Double3 f = sp.Foot.Force, n = sp.Foot.N;
            double fn = Double3.Dot(n, f), press = fn > 0 ? fn : 0;
            Double3 ft = f - n * fn;
            double size = ft.Length();
            if (!(size > 0)) return f;
            double limit = (_tips[c].Sliding ? sp.Kinetic : sp.Static) * press + sp.Adhesion + sp.Side;
            return size > limit ? n * fn + ft * ((sp.Kinetic * press + sp.Adhesion + sp.Side) / size) : f;
        }

        // The tip's point through its anchor's hold at the foot, μ·Fn + c_a·A_t + P(z_e) (design 3), into the step's force and moment:
        // past it the anchor slides along the force's way by the excess over the leg's stiffness that way (SoilFinal's rule), and an
        // embedded tip's first slide is a TipPloughed. A hold's pull acts along the normal. Its force along the leg.
        double TipFinal(int c, Double3 up, in FlightState s, Double3 com, ref Double3 f, ref Double3 m, ref int touching, ref int strongest,
            ref int strongestPair, ref double strongestForce, StepEvents events)
        {
            ref SoilPoint sp = ref _soilPoint[c];
            ref Tip t = ref _tips[c];
            ref Pair q = ref sp.Foot;
            Double3 n = q.N, force = q.Force;
            double fn = Double3.Dot(n, force), press = fn > 0 ? fn : 0;
            Double3 ft = force - n * fn;
            double size = ft.Length();
            if (t.Anchored && size > 0)
            {
                double limit = (t.Sliding ? sp.Kinetic : sp.Static) * press + sp.Adhesion + sp.Side;
                if (size > limit)
                {
                    double kinetic = sp.Kinetic * press + sp.Adhesion + sp.Side;
                    Double3 dir = ft * (1 / size);
                    double ut = Double3.Dot(up, dir), ktt = (sp.Along * ut * ut + sp.Across * (1 - ut * ut)) * q.Share;
                    if (!t.Sliding && t.Embedded > 0 && sp.Side > 0)
                    {
                        FlightEvent e = FlightEvent.Of(EventKind.TipPloughed);
                        e.Part = (ushort)_shapes[t.Support].Part;
                        e.Index = (byte)c;
                        e.Object = t.Object;
                        e.Shape = t.Shape;
                        e.Surface = t.Surface;
                        e.Point = q.Point;
                        e.A = size;
                        e.B = t.Embedded;
                        e.C = sp.Side;
                        events.Add(e);
                    }
                    ft = dir * kinetic;
                    force = n * fn + ft;
                    if (Holds(ktt, sp.Along * q.Share))
                    {
                        Double3 st = q.Stretch + dir * ((size - kinetic) / ktt);
                        q.Stretch = st - n * Double3.Dot(n, st);
                        Reached(c, ref q.Stretch);
                        t.Anchor = World(s, t.AnchorBody) - q.Stretch;
                    }
                    t.Sliding = true;
                }
                else t.Sliding = false;
            }
            else
            {
                t.Sliding = false;
                if (!t.Anchored)
                {
                    ft = default;
                    force = n * fn;
                }
            }
            // At the foot, where the soil holds it: the tip less the anchor's stretch (Final's rule).
            f = f + force;
            m = m + Double3.Cross(s.Attitude.InverseRotate(q.Point - q.Stretch - s.Position) - com, s.Attitude.InverseRotate(force));
            touching++;
            ref Pair credit = ref sp.Pair < 0 ? ref _ground[sp.Shape] : ref _pairs[sp.Shape * PairsPerShape + sp.Pair];
            credit.Impulse += press * _pass;
            if (press > credit.PeakForce) credit.PeakForce = press;
            if (press > strongestForce)
            {
                strongestForce = press;
                strongest = sp.Shape;
                strongestPair = sp.Pair;
            }
            t.Last.Friction = ft;
            t.Last.Sliding = t.Sliding;
            return Double3.Dot(up, force);
        }

        // This step's TipFreed events (LegSums): a tip that the soil held on its way out let go.
        void TipEvents(StepEvents events)
        {
            for (int c = 0; c < 4; c++)
            {
                ref Tip t = ref _tips[c];
                if (!t.Freed) continue;
                t.Freed = false;
                FlightEvent e = FlightEvent.Of(EventKind.TipFreed);
                e.Part = (ushort)_shapes[t.Support].Part;
                e.Index = (byte)(c | t.PeakCause << 4);
                e.Object = t.Object;
                e.Shape = t.Shape;
                e.Surface = t.Surface;
                e.Point = t.FreedPoint;
                e.A = t.Peak;
                e.B = t.PeakDepth;
                e.C = t.FreedSpeed;
                events.Add(e);
                t.Peak = t.PeakDepth = 0;
            }
        }

        // A tip enters a soil: its hole starts from the newest print on that soil within the tip's radius of it, else virgin.
        void LandTip(int c, int obj, int shp, byte surface, Double3 centre, Double3 n)
        {
            ref Tip t = ref _tips[c];
            t.Engaged = true;
            t.Object = obj;
            t.Shape = shp;
            t.Surface = surface;
            t.X = t.Max = t.Sink = t.Grip = t.Wet = 0;
            t.Anchored = t.Sliding = false;
            t.Peak = t.PeakDepth = 0;
            double r = _shapes[t.Support].Radius;
            for (int back = 1; back <= TipPrintRing; back++)
            {
                ref TipPrint p = ref _tipPrints[(_tipPrintNext - back + TipPrintRing) % TipPrintRing];
                if (!p.Used || p.Object != obj || p.Shape != shp || p.Surface != surface) continue;
                Double3 d = centre - p.Point;
                d = d - p.N * Double3.Dot(p.N, d);
                if (!(Double3.Dot(d, d) <= r * r)) continue;
                t.Max = p.Max;
                break;
            }
        }

        // A tip leaves its soil: its hole into the ring (the oldest out); held (freed), a TipFreed for this step's LegSums.
        void LeaveTip(int c, Double3 centre, bool freed, Double3 n = default)
        {
            ref Tip t = ref _tips[c];
            if (t.Max > 0)
            {
                _tipPrints[_tipPrintNext] = new TipPrint
                {
                    Used = true, Object = t.Object, Shape = t.Shape, Surface = t.Surface, Point = centre, N = n.Y != 0 || n.X != 0 || n.Z != 0 ? n : new Double3(0, 1, 0),
                    Max = t.Max,
                };
                _tipPrintNext = (_tipPrintNext + 1) % TipPrintRing;
            }
            if (freed && t.Peak > 0)
            {
                t.Freed = true;
                t.FreedPoint = centre - (n.Y != 0 || n.X != 0 || n.Z != 0 ? n : new Double3(0, 1, 0)) * _shapes[t.Support].Radius;
            }
            t.Engaged = false;
            t.X = t.Max = t.Sink = t.Grip = t.Wet = 0;
            t.Anchored = t.Sliding = false;
            t.Embedded = t.Lateral = 0;
            t.Last = default;
        }

        // The tube's play in its socket at the tip (w17-four-legs, the pilot's "the clamps tend to play"), m: half the drawn clearance's
        // angle over the free length; 0 without it.
        double PlayRadius(int c) => _legs != null ? 0.5 * _legs.Play(c) * _spec.Legs.FreeLength : 0;

        // A push across the tube less the play it takes up freely (a frictionless clearance, quasi-static: the massless tube lies where the
        // push puts it until it bears on the socket's wall); the push itself without play.
        static Double3 Played(Double3 lat, double play)
        {
            if (!(play > 0)) return lat;
            double l = lat.Length();
            return l > play ? lat * ((l - play) / l) : default;
        }

        // Leg c's push across its tube past its socket (w26-contact-step 1.2, design §5.2, LB-001): lat the foot's push across the tube
        // before the play (world), give the leg's give across with its anchor in series as the last step left it. The tube's offset u in
        // its play is a state held by Coulomb friction at its seat, μ·|P|·g/L at the tip (μ the leg's drawn friction, its kinetic value
        // while it slides; P the leg's axial load of the last step; g the socket's depth, L the free length): stuck while the chain's push
        // on it, |k|·|lat − u|, is within the hold; else slid to where the chain carries the kinetic hold, then kept within the play's
        // radius (the wall bears, the rest of the push bends the tube). With no hold (no load, no kinetic value or no play) the tube lies
        // where the push puts it: Played's operations and bits. keep moves the state, the step's one pass; without it the law is read at
        // lat and nothing moves. True when the seat held the tube; push the push past the socket, offset the tube's (world).
        bool Socket(int c, Double3 lat, in FlightState s, double give, bool keep, out Double3 push, out Double3 offset)
        {
            double play = PlayRadius(c);
            double hold = _legs != null && play > 0 ? DetMath.Abs(_lastAxial[c]) * (_spec.Legs.GripLength / _spec.Legs.FreeLength) : 0;
            double slip = hold > 0 ? hold * _legs.KineticFriction(c) : 0;
            ref TubeSocket t = ref _sockets[c];
            if (!(slip > 0))
            {
                push = Played(lat, play);
                offset = lat - push;
                if (keep)
                {
                    t.Offset = s.Attitude.InverseRotate(offset);
                    t.Hold = t.Slip = t.Push = 0;
                    t.Sliding = false;
                    t.AtStop = push.X != 0 || push.Y != 0 || push.Z != 0;
                }
                return false;
            }
            hold *= _legs.Friction(c);
            offset = s.Attitude.Rotate(t.Offset);
            Double3 e = lat - offset;
            double f = DetMath.Abs(give) * e.Length();
            bool sliding = f > (t.Sliding ? slip : hold), stop = t.AtStop;
            if (sliding)
            {
                offset = lat - e * (slip / f);
                double size = offset.Length();
                stop = size > play;
                if (stop) offset = offset * (play / size);
            }
            push = lat - offset;
            if (keep)
            {
                if (sliding) t.Offset = s.Attitude.InverseRotate(offset);
                t.Hold = hold;
                t.Slip = slip;
                t.Push = push.Length();
                t.Sliding = sliding;
                t.AtStop = stop;
            }
            return true;
        }

        /// <summary>Corner c's tip in soil as the last Forces left it (default when it is not in soil, on skids, or without
        /// surfaces.json).</summary>
        public TipSoil TipOf(int corner) => _tips != null && _tips[corner].Engaged ? _tips[corner].Last : default;

        /// <summary>Leg c's tube in its socket's play as the last Forces that moved it left it (w26-contact-step 1.2; default before
        /// that, or without the sockets' play).</summary>
        public TubeSocket SocketOf(int corner) => _sockets[corner];

        /// <summary>Whether the legs stand on their tips in this flight (ContactSpec.LegTips with surfaces.json).</summary>
        public bool OnTips => _tips != null;

        /// <summary>Corner c's start draw, leg.setdown (its set-down load over its static share), and the start's set: its rest sink
        /// and its deepest, m (0 for a tip that was not set down: a start off the ground, or on a rigid surface).</summary>
        public double SetDownOf(int corner) => _tips != null ? _tips[corner].SetDown : 0;
        public double StartSink(int corner) => _tips != null ? _tips[corner].StartSink : 0;
        public double StartDeepest(int corner) => _tips != null ? _tips[corner].StartMax : 0;

        /// <summary>The tips' face: its area (m²) and its elastic return on unloading, δ_e (m).</summary>
        public double TipArea => _tipArea;
        public double TipReturn => _tipReturn;

        /// <summary>How the start's set-down left the drone (SetDown), and its EventKind.SetDown for the flight's first step (Frame and
        /// Refused; FlightCore adds a refused start's settle).</summary>
        public SetDownOutcome StartOutcome => _startOutcome;
        public FlightEvent SetDownEvent => _startEvent;

        /// <summary>The four tips' own pose (model 106–110's set-down) by the frame's law: the net force along the legs (N) and the
        /// moment about the centre of mass across them (pitch and roll, N·m) left on the drone there, and the deepest of the drone's
        /// other shapes (m, below 0 its clearance); NaN when the tips were not set down.</summary>
        public double TipsAloneForce => _tipsAloneForce;
        public double TipsAloneMoment => _tipsAloneMoment;
        public double TipsAloneOther => _tipsAloneOther;

        /// <summary>
        /// The start's set-down (design 4; w24-flight-fixes 1.1, D-148), once, before the flight's first Sense (FlightCore): when every
        /// tip stands on the ground at the start pose (its sink within SetDownReach), the drone comes to rest on what it stands on.
        /// - On its four tips (model 106's way, then at rest): each tip on soil is pushed to its drawn set-down load λ·F on its
        ///   loading line (the face and the shaft's grip against it) to its deepest z_m, and comes back to its static share F on the
        ///   way out (the face's unloading line, the grip reversing by its stick and held at −H): its rest sink. F is the weight's share
        ///   on four equal springs under the body's centre of mass (derived); a tip on a rigid surface rests at 0. The body is lowered
        ///   and tilted by Newton on (dy, α, β) until the four tips' forces carry the weight and its moments about their centroid.
        ///   When the frame's law (Judge) finds it balanced, finite and near the placed pose, and no other shape of the drone reaches
        ///   the ground there or would have under the press, the drone comes to rest from there by the frame's law, each tip from its
        ///   own set, its foot holding no friction (RestFrame, as the frame's rest below): used (Tips) when the law passes that rest
        ///   and no other shape reaches the ground there.
        /// - Else as a rigid frame (Frame): the four λ·F press together, the body going down as a plane, against each tip's virgin
        ///   loading line in series with its leg (PushForce) and every other shape that reaches the ground by the step's own law (its
        ///   spring on its overlap; the canister's nozzle, cone and body in the storm's soft sod); each tip's hole is as deep as the
        ///   press took it; then the weight alone at the centre of mass, each tip from its hole by its own laws (StartForce), its
        ///   anchor stretched where its leg's push across the soil's normal is taken up, so its foot holds no friction (TipAtRest;
        ///   assumed: of the rests the stick allows, the one farthest from every foot's slip; a tip on a firm surface the same on
        ///   the ground's law, its ground anchor so stretched for the first step, _restHeld). Each balance by SolveFrame, which
        ///   cannot run away; the pose used when the frame's law finds it balanced, finite and near.
        /// - Else refused (Refused): the drone stays as placed, its tips not in the soil, and settles by its own physics before t = 0
        ///   (FlightCore).
        /// Frame and Refused log EventKind.SetDown in the flight's first step (SetDownEvent); None and Tips log nothing.
        /// </summary>
        public SetDownOutcome SetDown(ref FlightState s, in MassProperties body)
        {
            if (_tips == null || _tipsStarted) return SetDownOutcome.None;
            _tipsStarted = true;
            var at = new XZ[4];
            var ground = new GroundSample[4];
            var centre = new Double3[4];
            for (int c = 0; c < 4; c++)
            {
                if (!_tips[c].Known || _off[_tips[c].Support]) return SetDownOutcome.None;
                centre[c] = World(s, _shapes[_tips[c].Support].A);
                at[c] = new XZ(centre[c].X, centre[c].Z);
            }
            _world.SampleGround(at, ground);
            var sink = new double[4];
            for (int c = 0; c < 4; c++)
            {
                if ((ground[c].Flags & GroundFlags.Hole) != 0) return SetDownOutcome.None;
                sink[c] = Sunk(ground[c], centre[c].Y, _shapes[_tips[c].Support].Radius);
                if (!(DetMath.Abs(sink[c]) <= SetDownReach)) return SetDownOutcome.None;
            }
            // The static shares: a rigid body on four equal springs, the weight's moments about the tips' centroid in plan (body).
            double mx = 0, mz = 0;
            for (int c = 0; c < 4; c++)
            {
                mx += _shapes[_tips[c].Support].A.X / 4;
                mz += _shapes[_tips[c].Support].A.Z / 4;
            }
            double sxx = 0, szz = 0;
            for (int c = 0; c < 4; c++)
            {
                double dx = _shapes[_tips[c].Support].A.X - mx, dz = _shapes[_tips[c].Support].A.Z - mz;
                sxx += dx * dx;
                szz += dz * dz;
            }
            double weight = body.Mass * -FlightCore.Gravity.Y, ex = body.CenterOfMass.X - mx, ez = body.CenterOfMass.Z - mz;
            var rest = new double[4];
            var shares = new double[4];
            for (int c = 0; c < 4; c++)
            {
                double dx = _shapes[_tips[c].Support].A.X - mx, dz = _shapes[_tips[c].Support].A.Z - mz;
                shares[c] = weight * (0.25 + (sxx > 0 ? ex * dx / sxx : 0) + (szz > 0 ? ez * dz / szz : 0));
                if (!(shares[c] > 0)) return SetDownOutcome.None;
            }
            for (int c = 0; c < 4; c++)
            {
                double share = shares[c];
                rest[c] = share / _spec.LegStiffness; // the leg's own compression under its share, as on a rigid surface
                byte surface = ground[c].Surface;
                ref Tip t = ref _tips[c];
                if (surface == WorldIds.NoSurface || !_surfaceRow[surface].Known || _soil[surface].Rigid || !(_soil[surface].TipResistance > 0)) continue;
                SoilSet set = _soil[surface];
                SetDownTip(set, t.SetDown * share, share, out double zMax, out double zRest, out double grip);
                rest[c] += zRest;
                t.Engaged = true;
                t.Object = WorldIds.Ground;
                t.Shape = 0;
                t.Surface = surface;
                t.Max = t.StartMax = zMax;
                t.Sink = t.StartSink = zRest;
                t.Grip = grip;
                t.X = share / _spec.LegStiffness;
                t.Wet = set.Adhesion > 0 ? _tipArea : 0;
                t.Anchored = t.Sliding = false;
            }
            // The body comes to rest on the four: the move of each tip down m_i = dy + α·X_i + β·Z_i (X, Z its world plan offset from the
            // tips' centroid) such that the four tips' forces carry the weight and its moments about the centroid (the centre of mass's
            // plan offset), each tip's force by its soil from its set (TipForce, the leg in series): Newton on (dy, α, β) from the rest
            // sinks' plane. The draws' four depths fit no plane: the body settles where the soil's lines balance it, so the flight
            // starts at rest. A tip pushed past its set's deepest by it deepens its hole.
            double cx = 0, cz = 0, cy = 0;
            for (int c = 0; c < 4; c++)
            {
                cx += centre[c].X / 4;
                cy += centre[c].Y / 4;
                cz += centre[c].Z / 4;
            }
            Double3 com = World(s, body.CenterOfMass);
            double gx = com.X - cx, gz = com.Z - cz;
            var px = new double[4];
            var pz = new double[4];
            double wxx = 0, wzz = 0, mean = 0;
            for (int c = 0; c < 4; c++)
            {
                px[c] = centre[c].X - cx;
                pz[c] = centre[c].Z - cz;
                wxx += px[c] * px[c];
                wzz += pz[c] * pz[c];
                mean += (rest[c] - sink[c]) / 4;
            }
            double dy = mean, alpha = 0, beta = 0;
            for (int c = 0; c < 4; c++)
            {
                alpha += wxx > 0 ? px[c] * (rest[c] - sink[c] - mean) / wxx : 0;
                beta += wzz > 0 ? pz[c] * (rest[c] - sink[c] - mean) / wzz : 0;
            }
            for (int it = 0; it < 8; it++)
            {
                // The residual Σ f_i·(1, X_i, Z_i) − W·(1, gx, gz) and its Jacobian Σ f_i'·(1, X, Z)ᵀ(1, X, Z).
                double r0 = -weight, r1 = -weight * gx, r2 = -weight * gz;
                double j00 = 0, j01 = 0, j02 = 0, j11 = 0, j12 = 0, j22 = 0;
                for (int c = 0; c < 4; c++)
                {
                    double f = StartForce(c, ground[c].Surface, sink[c] + dy + alpha * px[c] + beta * pz[c], out double rate);
                    r0 += f;
                    r1 += f * px[c];
                    r2 += f * pz[c];
                    j00 += rate;
                    j01 += rate * px[c];
                    j02 += rate * pz[c];
                    j11 += rate * px[c] * px[c];
                    j12 += rate * px[c] * pz[c];
                    j22 += rate * pz[c] * pz[c];
                }
                // Cramer's rule on the symmetric 3×3.
                double det = j00 * (j11 * j22 - j12 * j12) - j01 * (j01 * j22 - j12 * j02) + j02 * (j01 * j12 - j11 * j02);
                if (!(DetMath.Abs(det) > 0)) break;
                double a0 = (r0 * (j11 * j22 - j12 * j12) - j01 * (r1 * j22 - j12 * r2) + j02 * (r1 * j12 - j11 * r2)) / det;
                double a1 = (j00 * (r1 * j22 - j12 * r2) - r0 * (j01 * j22 - j12 * j02) + j02 * (j01 * r2 - r1 * j02)) / det;
                double a2 = (j00 * (j11 * r2 - r1 * j12) - j01 * (j01 * r2 - r1 * j02) + r0 * (j01 * j12 - j11 * j02)) / det;
                dy -= a0;
                alpha -= a1;
                beta -= a2;
            }
            // Each tip's state where the body rests: its sink in the soil, its hole's deepest, its grip by its stick from the set.
            for (int c = 0; c < 4; c++)
            {
                ref Tip t = ref _tips[c];
                if (!t.Engaged) continue;
                StartForce(c, ground[c].Surface, sink[c] + dy + alpha * px[c] + beta * pz[c], out _, out double z, out double grip);
                t.Grip = grip;
                if (z > t.Max) t.Max = t.StartMax = z;
                t.Sink = t.StartSink = z;
                t.X = sink[c] + dy + alpha * px[c] + beta * pz[c] - z;
            }

            // The frame's law judges the four tips' pose (w24-flight-fixes 1.1): balanced, finite and near, and no other shape on the
            // ground there, nor under the press, which held the body lower than its rest by up to `back` (each tip's soil and leg
            // gave back from its λ·F to its rest).
            StartFrame frame = Frame(s, new Double3(cx, cy, cz), weight, body.CenterOfMass, centre, ground, shares);
            SetDownWhy why = Judge(frame, dy, alpha, beta);
            double back = 0;
            for (int c = 0; c < 4; c++)
            {
                ref Tip t = ref _tips[c];
                double give = (frame.Push[c] - frame.TipF[c]) / _spec.LegStiffness + (t.Engaged ? t.StartMax - t.StartSink : 0);
                if (give > back) back = give;
            }
            bool judged = why != SetDownWhy.NotFinite;
            _tipsAloneForce = judged ? DetMath.Abs(frame.Along) : double.NaN;
            _tipsAloneMoment = judged ? frame.Tipping : double.NaN;
            _tipsAloneOther = judged ? frame.Deepest : double.NaN;
            if (why == SetDownWhy.None && (frame.Deepest > 0 || frame.Deepest + back > 0)) why = SetDownWhy.OtherShape;
            if (why == SetDownWhy.None)
            {
                // At rest from there by the frame's law, each tip from its own set (the legs' play and the anchors taken up, D-148's
                // start at rest): used when the frame's law passes it and no other shape reaches the ground there; else the frame's
                // own set-down from the tips as they were.
                var sets = (Tip[])_tips.Clone();
                if (RestFrame(frame, ref dy, ref alpha, ref beta, out FlightState atRest))
                {
                    why = Judge(frame, dy, alpha, beta);
                    if (why == SetDownWhy.None && frame.Deepest > 0) why = SetDownWhy.OtherShape;
                }
                else why = SetDownWhy.NotFinite;
                if (why == SetDownWhy.None)
                {
                    s.Position = atRest.Position;
                    s.Attitude = atRest.Attitude;
                    return _startOutcome = SetDownOutcome.Tips;
                }
                Array.Copy(sets, _tips, _tips.Length);
                if (_restHeld != null) Array.Clear(_restHeld, 0, _restHeld.Length);
                frame.Anchored = false;
            }
            return SetDownFrame(ref s, frame, why);
        }

        // ---- The frame (w24-flight-fixes 1.1) --------------------------------------------------------------------------------

        /// <summary>The set-down's bounds (w24-flight-fixes 1.1, D-148: the task's): a pose is used only when the frame's law leaves
        /// less than SetDownForce net force along the legs (N) and SetDownMoment moment about the centre of mass across them (pitch
        /// and roll, N·m) on the drone at rest. What the step leaves across the legs, a force and a yaw, the legs' own law takes (their
        /// sockets' play, the tubes' give and the anchors): no pose of the legs' axial pushes can balance it on a tilt.</summary>
        public const double SetDownForce = 0.5, SetDownMoment = 0.02;

        /// <summary>The most a set-down may turn the body from its placed attitude, rad (assumed: 20°; the steepest rest on the legs
        /// and the canister, saturated spoil under 2 kg, is 18°), and move any tip from its placed point, m (assumed: 0.2, about a
        /// leg's 0.2145 m free length).</summary>
        public const double SetDownTilt = 0.35, SetDownFar = 0.2;

        // The frame's solve (numerical): its tolerance on the balance as a share of the weight (the task's 10⁻⁹), the most a step
        // moves any tip (m: 5 mm, a few of the soil's steps), the Jacobian's difference step (m; its turns over the tips' radius), a
        // tip's push across n left at rest (N), its Newton steps (and a tip's rest's), each step's halvings, its rounds of the law's
        // switches (SolveFrame; and a tip's series' fixed point) and the press's load steps.
        const double SetDownTolerance = 1e-9, SetDownStep = 0.005, SetDownProbe = 1e-7, SetDownAcross = 1e-9;
        const int SetDownIterations = 100, SetDownHalvings = 30, SetDownRounds = 6, SetDownLoads = 8;

        // The frame as placed: the tips' planes and loads, the other shapes that may reach the ground and their ends' planes (the
        // ground sampled once under the placed pose), and the last evaluation's numbers. Allocated once, at the start.
        sealed class StartFrame
        {
            public FlightState Placed;
            public Double3 Pivot, Com;           // the tips' centroid as placed (world); the centre of mass (body)
            public double Weight, Radius;        // N; the tips' rms plan radius about the pivot (m), the merit's moment scale
            public double Load;                  // the share of the press's λ·F loads on (0–1)
            public byte Surface;                 // the tips' soil, for the event
            public readonly Double3[] TipPoint = new Double3[4], TipNormal = new Double3[4];
            public readonly byte[] TipSurface = new byte[4];
            public readonly double[] Push = new double[4];                        // each tip's λ·F, N
            public readonly double[] TipF = new double[4], TipZ = new double[4]; // each tip's soil force (N) and sink (m)
            public readonly double[] TipX = new double[4], TipGrip = new double[4]; // each tip's leg deflection along n (m) and its grip (N)
            public readonly Double3[] TipSlip = new Double3[4];                    // its anchor's stretch across n at rest (m; 0 fresh)
            public bool Anchored;                // at rest each tip's anchor takes its leg's push across n up (the frame's rest)
            public readonly double[] TipA0 = new double[4], TipA1 = new double[4], TipA2 = new double[4];
            public int[] Other;                  // the shapes FrameShape takes
            public Double3[] EndPoint, EndNormal; // their ends' ground planes, A then B
            public bool[] EndGround;             // false over a hole
            public double[] OtherD, OtherF;      // each one's overlap (m, below 0 its clearance) and force (N)
            public Double3[] OtherX, OtherN, OtherAt; // its deeper end (world), the ground's normal there, its touch on the ground
            public bool[] LiveB, OnB;            // a capsule's deeper end B (the law's, then the round's)
            public int[] Carry;                  // the sphere that carries its touch (SameSupport, the round's; −1 none)
            public bool Frozen;                  // the round's switches hold (SolveFrame)
            public readonly double[] R = new double[3], Floor = new double[9], Jacobian = new double[9], Floored = new double[9]; // row-major: ∂r/∂q
            // (the last evaluation's floor; the solve's difference Jacobian and its copy of the floor at q)
            public int OtherCount, Most;         // the other shapes bearing, and the one bearing most (in Other, −1 none)
            public double OtherLoad, Deepest;    // their load (N); the deepest other shape's overlap (m)
            public double Along;                 // the net force along the legs (the body's up), N
            public double Tipping;               // the moment about the centre of mass across the legs (pitch and roll), N·m
            public double Tilt, Move;            // the turn from the placed attitude (rad) and the farthest a tip moved (m)
        }

        // A shape the frame sets on the ground besides the tips: a body's, on, not a leg's tube (its tip carries its touch,
        // SameSupport); blades and discs have laws of their own and stand far above the ground at a start.
        bool FrameShape(int i) => _shapes[i].Role == ContactRole.Body && !_off[i] && _legOf[i] < 0;

        StartFrame Frame(in FlightState s, Double3 pivot, double weight, Double3 com, Double3[] centre, GroundSample[] ground, double[] shares)
        {
            var f = new StartFrame { Placed = s, Pivot = pivot, Weight = weight, Com = com, Surface = ground[0].Surface };
            double rr = 0;
            for (int c = 3; c >= 0; c--)
            {
                f.TipPoint[c] = new Double3(centre[c].X, ground[c].Height, centre[c].Z);
                f.TipNormal[c] = ground[c].Normal;
                f.TipSurface[c] = ground[c].Surface;
                f.Push[c] = _tips[c].SetDown * shares[c];
                double dx = centre[c].X - pivot.X, dz = centre[c].Z - pivot.Z;
                rr += (dx * dx + dz * dz) / 4;
                if (_tips[c].Engaged) f.Surface = ground[c].Surface;
            }
            f.Radius = DetMath.Sqrt(rr);
            int n = 0;
            for (int i = 0; i < _shapes.Length; i++)
                if (FrameShape(i)) n++;
            f.Other = new int[n];
            f.EndPoint = new Double3[2 * n];
            f.EndNormal = new Double3[2 * n];
            f.EndGround = new bool[2 * n];
            f.OtherD = new double[n];
            f.OtherF = new double[n];
            f.OtherX = new Double3[n];
            f.OtherN = new Double3[n];
            f.OtherAt = new Double3[n];
            f.LiveB = new bool[n];
            f.OnB = new bool[n];
            f.Carry = new int[n];
            var ends = new XZ[2 * n];
            var samples = new GroundSample[2 * n];
            n = 0;
            for (int i = 0; i < _shapes.Length; i++)
            {
                if (!FrameShape(i)) continue;
                Double3 a = World(s, _shapes[i].A), b = World(s, _shapes[i].B);
                ends[2 * n] = new XZ(a.X, a.Z);
                ends[2 * n + 1] = new XZ(b.X, b.Z);
                f.Other[n++] = i;
            }
            if (n > 0) _world.SampleGround(ends, samples);
            for (int e = 0; e < 2 * n; e++)
            {
                f.EndGround[e] = (samples[e].Flags & GroundFlags.Hole) == 0;
                f.EndPoint[e] = new Double3(ends[e].X, f.EndGround[e] ? samples[e].Height : 0, ends[e].Z);
                f.EndNormal[e] = f.EndGround[e] ? samples[e].Normal : new Double3(0, 1, 0);
            }
            return f;
        }

        // The pose at q = (dy, α, β): turned by the rotation vector (β, 0, −α) about the tips' centroid as placed and lowered by dy;
        // a body point at plan offset (X, Z) from the centroid goes down by dy + α·X + β·Z to first order.
        static FlightState Posed(in FlightState placed, Double3 pivot, double dy, double alpha, double beta)
        {
            FlightState s = placed;
            Quat turn = Turn(new Double3(beta, 0, -alpha));
            s.Position = pivot + turn.Rotate(placed.Position - pivot) - new Double3(0, dy, 0);
            s.Attitude = (turn * placed.Attitude).Normalized();
            return s;
        }

        // The frame at q as the step's law meets the drone at rest: each tip's overlap of its plane and the soil's normal force on it
        // (pressed: its virgin line, PushForce; at rest: from its set, StartForce) through its leg in series (TipSpring), and on the
        // body at its foot the soil's normal force with the leg's push across the normal (TipPush: along its axis, across it past its
        // socket's play); its anchor fresh (the four tips' pose and the press), or at the frame's rest stretched so its foot holds
        // no friction (Anchored, TipAtRest); each other shape's by its spring on its deeper end's overlap of the rigid ground, along
        // the ground's normal (its stiffness by the normal's lie in the body, as Forces; a capsule's touch carried by a bearing sphere
        // of its part beside it up to that sphere's depth, SameSupport). The residual is the body's balance along its legs and about its centre of mass, in
        // body axes, r = (F_y, M_z, −M_x), with the press's λ·F along the legs at the tips or the weight at the centre of mass;
        // across its legs and about them the legs' own law has the rest (nil at the frame's rest on level ground).
        // Floor: the Jacobian's floor, Σ (floor − F')·b·aᵀ over the soil's tips whose law is flatter than their virgin line in
        // series with the leg (a tip pulled past its grip), b = (1, x, z)/(up·n) its leg's lever about the centre of mass (body),
        // a = ∂overlap/∂q. True when every number is finite.
        bool Evaluate(StartFrame f, double dy, double alpha, double beta, bool push)
        {
            FlightState at = Posed(f.Placed, f.Pivot, dy, alpha, beta);
            Quat turn = at.Attitude;
            Double3 pivot = f.Pivot - new Double3(0, dy, 0), com = World(at, f.Com), up = turn.Rotate(new Double3(0, 1, 0));
            Double3 force = default, moment = default; // world; the moment about the centre of mass
            for (int e = 0; e < 9; e++) f.Floor[e] = 0;
            f.Move = 0;
            for (int c = 0; c < 4; c++)
            {
                ref Tip t = ref _tips[c];
                ContactShape tip = _shapes[t.Support];
                Double3 x = World(at, tip.A), n = f.TipNormal[c], p = x - pivot;
                double d = tip.Radius - Double3.Dot(n, x - f.TipPoint[c]), rate, z;
                double kn, lean, fc, grip = 0, x0, k0, side, cu;
                Double3 axis, slip = default;
                // A tip on a firm surface (not set into soil) rests on the ground's law, its anchor stretched as a soil tip's.
                bool firm = f.Anchored && !push && !t.Engaged && d > 0 && !Soft(f.TipSurface[c]);
                if (f.Anchored && !push && t.Engaged || firm)
                    fc = TipAtRest(c, at, up, n, f.TipSurface[c], d, out axis, out k0, out side, out cu, out kn, out lean, out rate, out z, out grip, out x0, out slip);
                else
                {
                    kn = TipSpring(c, at, up, n, t.X, default, out axis, out k0, out side, out cu, out double rest);
                    lean = rest / kn;
                    fc = push ? PushForce(c, f.TipSurface[c], d - lean, kn, out rate, out z) : StartForce(c, f.TipSurface[c], d - lean, kn, out rate, out z, out grip);
                    x0 = d - z;
                }
                double a0 = n.Y, a1 = n.Y * p.X - n.X * p.Y, a2 = n.Y * p.Z - n.Z * p.Y;
                f.TipF[c] = fc;
                f.TipZ[c] = z;
                f.TipX[c] = x0;
                f.TipGrip[c] = grip;
                f.TipSlip[c] = slip;
                f.TipA0[c] = a0;
                f.TipA1[c] = a1;
                f.TipA2[c] = a2;
                // On the body at its foot (TipTrial's, at rest); pressed, less the press's λ·F along the leg.
                Double3 leg = t.Engaged || firm ? TipPush(c, n, axis, k0, side, x0, slip, fc) : axis * (fc / cu);
                if (push) leg = leg - axis * (f.Push[c] * f.Load);
                force = force + leg;
                moment = moment + Double3.Cross(x - n * tip.Radius - slip - com, leg); // at the foot, where the soil holds it
                double ex = t.Engaged ? (Series(kn, TipStiffness(_soil[f.TipSurface[c]])) - rate) / cu : 0;
                if (ex > 0)
                {
                    Double3 lever = turn.InverseRotate(x - com);
                    double b1 = ex * lever.X, b2 = ex * lever.Z;
                    f.Floor[0] += ex * a0;
                    f.Floor[1] += ex * a1;
                    f.Floor[2] += ex * a2;
                    f.Floor[3] += b1 * a0;
                    f.Floor[4] += b1 * a1;
                    f.Floor[5] += b1 * a2;
                    f.Floor[6] += b2 * a0;
                    f.Floor[7] += b2 * a1;
                    f.Floor[8] += b2 * a2;
                }
                double move = (x - World(f.Placed, tip.A)).Length();
                if (!(move <= f.Move)) f.Move = move;
            }
            // The other shapes' overlaps first (a capsule's touch may be its part's sphere's), then their forces.
            f.Deepest = double.NegativeInfinity;
            for (int o = 0; o < f.Other.Length; o++)
            {
                ContactShape sh = _shapes[f.Other[o]];
                Double3 xa = World(at, sh.A), xb = World(at, sh.B);
                double da = f.EndGround[2 * o] ? sh.Radius - Double3.Dot(f.EndNormal[2 * o], xa - f.EndPoint[2 * o]) : double.NegativeInfinity;
                double db = f.EndGround[2 * o + 1] ? sh.Radius - Double3.Dot(f.EndNormal[2 * o + 1], xb - f.EndPoint[2 * o + 1]) : double.NegativeInfinity;
                f.LiveB[o] = db > da;
                bool onB = f.Frozen ? f.OnB[o] : f.LiveB[o];
                double d = onB ? db : da;
                Double3 x = onB ? xb : xa, n = onB ? f.EndNormal[2 * o + 1] : f.EndNormal[2 * o];
                f.OtherD[o] = d;
                f.OtherX[o] = x;
                f.OtherN[o] = n;
                f.OtherAt[o] = x - n * (sh.Radius - d);
                if (!(d <= f.Deepest)) f.Deepest = d;
            }
            f.OtherCount = 0;
            f.Most = -1;
            f.OtherLoad = 0;
            for (int o = 0; o < f.Other.Length; o++)
            {
                f.OtherF[o] = 0;
                // A capsule's touch a sphere of its part bears beside it: whole while no deeper than the sphere, else its overlap
                // past the sphere's (SameSupport's rule by depth).
                int q = f.Frozen ? f.Carry[o] : Carrier(f, o);
                double d = f.OtherD[o], carry = q >= 0 && f.OtherD[q] > 0 ? f.OtherD[q] : 0;
                if (!(d > 0) || carry > 0 && !(d - carry > SeamTie)) continue;
                if (carry > 0) d -= carry;
                ContactShape sh = _shapes[f.Other[o]];
                Double3 n = f.OtherN[o], nb = turn.InverseRotate(n);
                double lie = nb.Y * nb.Y, fo = d / (lie / sh.StiffnessUp + (1 - lie) / sh.Stiffness);
                force = force + n * fo;
                moment = moment + Double3.Cross(f.OtherAt[o] - com, n * fo);
                f.OtherF[o] = fo;
                f.OtherCount++;
                f.OtherLoad += fo;
                if (f.Most < 0 || fo > f.OtherF[f.Most]) f.Most = o;
            }
            if (!push) force = force + new Double3(0, -f.Weight, 0);
            Double3 fb = turn.InverseRotate(force), mb = turn.InverseRotate(moment);
            f.R[0] = fb.Y;
            f.R[1] = mb.Z;
            f.R[2] = -mb.X;
            f.Along = fb.Y;
            f.Tipping = DetMath.Sqrt(mb.X * mb.X + mb.Z * mb.Z);
            f.Tilt = DetMath.Sqrt(alpha * alpha + beta * beta);
            return Finite(fb.X + fb.Y + fb.Z) && Finite(mb.X + mb.Y + mb.Z) && Finite(f.Floor[0] + f.Floor[4] + f.Floor[8]);
        }

        // The sphere of its part that carries a capsule's touch: the deepest one bearing beside it, within their two radii (SameSupport's
        // rule by depth); −1 none.
        int Carrier(StartFrame f, int o)
        {
            ContactShape c = _shapes[f.Other[o]];
            if (Same(c.A, c.B)) return -1;
            int carrier = -1;
            for (int q = 0; q < f.Other.Length; q++)
            {
                ContactShape s = _shapes[f.Other[q]];
                if (q == o || s.Part != c.Part || !Same(s.A, s.B) || !(f.OtherD[q] > 0)) continue;
                if (Near(f.OtherAt[q], f.OtherAt[o], c.Radius + s.Radius) && (carrier < 0 || f.OtherD[q] > f.OtherD[carrier])) carrier = q;
            }
            return carrier;
        }

        static bool Finite(double x) => x - x == 0; // false for NaN and ±∞ (basic operations only)

        // The balance's merit: the force left squared and the moments' over the tips' radius, N².
        static double Merit(StartFrame f) => f.R[0] * f.R[0] + (f.R[1] * f.R[1] + f.R[2] * f.R[2]) / (f.Radius * f.Radius);

        static bool Balanced(StartFrame f) =>
            DetMath.Abs(f.R[0]) <= SetDownTolerance * f.Weight && Merit(f) - f.R[0] * f.R[0] <= SetDownTolerance * f.Weight * SetDownTolerance * f.Weight;

        // The frame's balance from q, pressed or at rest, in rounds: each holds the law's switches as the step's own law has them at
        // the round's start (each capsule's deeper end, across which the law jumps, and the sphere that carries its touch, by its
        // depth: w25's carry runs on continuously as that sphere starts to bear) and solves (Newton); the balance stands when the
        // step's own law there has the same switches, else the next round starts from it. It cannot run away: within a round q moves only where the merit
        // falls. f holds the step's own law at the q it leaves.
        void SolveFrame(StartFrame f, bool push, ref double dy, ref double alpha, ref double beta)
        {
            for (int round = 0; round < SetDownRounds; round++)
            {
                // The law's switches as the step's own law has them at q, held through the round.
                f.Frozen = false;
                if (!Evaluate(f, dy, alpha, beta, push)) return;
                if (Balanced(f)) return;
                for (int o = 0; o < f.Other.Length; o++)
                {
                    f.OnB[o] = f.LiveB[o];
                    f.Carry[o] = Carrier(f, o);
                }
                f.Frozen = true;
                Newton(f, push, ref dy, ref alpha, ref beta);
                // The step's own law at the balance: the same switches, or another round from there.
                f.Frozen = false;
                if (!Evaluate(f, dy, alpha, beta, push)) return;
                bool same = true;
                for (int o = 0; o < f.Other.Length; o++)
                    if (f.OtherD[o] > 0 && (f.LiveB[o] != f.OnB[o] || Carrier(f, o) != f.Carry[o])) same = false;
                if (same) return;
            }
        }

        // Newton within one round of SolveFrame (the switches held): on the floored Jacobian, each step capped so no tip moves more
        // than SetDownStep and halved until the merit falls; where it finds no fall, the merit's steepest descent the same way; to
        // the tolerance or SetDownIterations, or where neither falls. f holds the evaluation at the q it leaves.
        void Newton(StartFrame f, bool push, ref double dy, ref double alpha, ref double beta)
        {
            if (!Evaluate(f, dy, alpha, beta, push)) return;
            double merit = Merit(f), w = 1 / (f.Radius * f.Radius), ha = SetDownProbe / f.Radius;
            for (int it = 0; it < SetDownIterations && !Balanced(f); it++)
            {
                double r0 = f.R[0], r1 = f.R[1], r2 = f.R[2];
                double[] m = f.Jacobian, fl = f.Floored; // the floor at q, kept from the probes
                for (int e = 0; e < 9; e++) fl[e] = f.Floor[e];
                for (int e = 0; e < 3; e++)
                {
                    // Central: a tip at the bottom of its hole (the rest's start) has its unloading line one way, its virgin line the other.
                    double h = e == 0 ? SetDownProbe : ha;
                    bool probed = Evaluate(f, e == 0 ? dy + h : dy, e == 1 ? alpha + h : alpha, e == 2 ? beta + h : beta, push);
                    double p0 = f.R[0], p1 = f.R[1], p2 = f.R[2];
                    probed = probed && Evaluate(f, e == 0 ? dy - h : dy, e == 1 ? alpha - h : alpha, e == 2 ? beta - h : beta, push);
                    m[e] = probed ? (p0 - f.R[0]) / (2 * h) : 0;
                    m[3 + e] = probed ? (p1 - f.R[1]) / (2 * h) : 0;
                    m[6 + e] = probed ? (p2 - f.R[2]) / (2 * h) : 0;
                }
                Evaluate(f, dy, alpha, beta, push);
                // s = (J + floor)⁻¹ r by Cramer.
                double j0 = m[0] + fl[0], j1 = m[1] + fl[1], j2 = m[2] + fl[2], j3 = m[3] + fl[3], j4 = m[4] + fl[4];
                double j5 = m[5] + fl[5], j6 = m[6] + fl[6], j7 = m[7] + fl[7], j8 = m[8] + fl[8];
                double c00 = j4 * j8 - j5 * j7, c01 = j5 * j6 - j3 * j8, c02 = j3 * j7 - j4 * j6;
                double det = j0 * c00 + j1 * c01 + j2 * c02;
                if (Finite(det) && det != 0)
                {
                    double s0 = (r0 * c00 + j1 * (r2 * j5 - r1 * j8) + j2 * (r1 * j7 - r2 * j4)) / det;
                    double s1 = (j0 * (r1 * j8 - r2 * j5) + r0 * c01 + j2 * (r2 * j3 - r1 * j6)) / det;
                    double s2 = (j0 * (r2 * j4 - r1 * j7) + j1 * (r1 * j6 - r2 * j3) + r0 * c02) / det;
                    double reach = Reach(f, s0, s1, s2);
                    if (Descend(f, push, ref dy, ref alpha, ref beta, ref merit, s0, s1, s2, reach > SetDownStep ? SetDownStep / reach : 1)) continue;
                }
                // The merit's steepest descent on the Jacobian itself: s = Jᵀ·W·r, W = diag(1, 1/ρ², 1/ρ²), its first try moving the
                // farthest tip SetDownStep.
                double g0 = m[0] * r0 + (m[3] * r1 + m[6] * r2) * w, g1 = m[1] * r0 + (m[4] * r1 + m[7] * r2) * w, g2 = m[2] * r0 + (m[5] * r1 + m[8] * r2) * w;
                double far = Reach(f, g0, g1, g2);
                if (far > 0 && Descend(f, push, ref dy, ref alpha, ref beta, ref merit, g0, g1, g2, SetDownStep / far)) continue;
                Evaluate(f, dy, alpha, beta, push);
                return;
            }
        }

        // The farthest a tip moves along s (from f's evaluation): max |a·s|, m.
        static double Reach(StartFrame f, double s0, double s1, double s2)
        {
            double most = 0;
            for (int c = 0; c < 4; c++)
            {
                double m = DetMath.Abs(f.TipA0[c] * s0 + f.TipA1[c] * s1 + f.TipA2[c] * s2);
                if (m > most) most = m;
            }
            return Finite(most) ? most : 0;
        }

        // A step to q − scale·s, halved until the merit falls (at most SetDownHalvings times): true with q, the merit and f there.
        bool Descend(StartFrame f, bool push, ref double dy, ref double alpha, ref double beta, ref double merit, double s0, double s1, double s2, double scale)
        {
            for (int h = 0; h <= SetDownHalvings; h++, scale *= 0.5)
            {
                double ndy = dy - scale * s0, nalpha = alpha - scale * s1, nbeta = beta - scale * s2;
                if (!Evaluate(f, ndy, nalpha, nbeta, push)) continue;
                double m = Merit(f);
                if (!(m < merit)) continue;
                dy = ndy;
                alpha = nalpha;
                beta = nbeta;
                merit = m;
                return true;
            }
            return false;
        }

        // The frame's law on the drone at rest at q (its tips from their sets): None when the pose is finite, near the placed one, and
        // balanced within SetDownForce and SetDownMoment; else why not.
        SetDownWhy Judge(StartFrame f, double dy, double alpha, double beta)
        {
            if (!Finite(dy) || !Finite(alpha) || !Finite(beta) || !Evaluate(f, dy, alpha, beta, false)) return SetDownWhy.NotFinite;
            if (!(f.Tilt <= SetDownTilt) || !(f.Move <= SetDownFar)) return SetDownWhy.Far;
            if (!(DetMath.Abs(f.Along) < SetDownForce) || !(f.Tipping < SetDownMoment)) return SetDownWhy.Unbalanced;
            return SetDownWhy.None;
        }

        // The frame's set-down (SetDown's second way), from the four tips' first guess q: the press, each tip's hole, the rest, the
        // judgement; refused, the drone as placed with its tips out of the soil. tipsWhy: why the four tips' own pose was not used.
        SetDownOutcome SetDownFrame(ref FlightState s, StartFrame f, SetDownWhy tipsWhy)
        {
            // The press: each tip virgin, its hole the press's; the four λ·F loads raised together in SetDownLoads steps from the drone
            // as placed, each step's balance from the last (the body pressed down as a plane, each other shape meeting the ground as
            // it comes to it).
            for (int c = 0; c < 4; c++)
            {
                ref Tip t = ref _tips[c];
                t.X = t.Max = t.StartMax = t.Sink = t.StartSink = t.Grip = 0;
            }
            double dy = 0, alpha = 0, beta = 0;
            for (int k = 1; k <= SetDownLoads && Finite(dy) && Finite(alpha) && Finite(beta); k++)
            {
                f.Load = (double)k / SetDownLoads;
                SolveFrame(f, true, ref dy, ref alpha, ref beta);
            }
            bool finite = Finite(dy) && Finite(alpha) && Finite(beta) && Evaluate(f, dy, alpha, beta, true);
            for (int c = 0; c < 4 && finite; c++)
            {
                ref Tip t = ref _tips[c];
                if (!t.Engaged) continue;
                double z = f.TipZ[c] > 0 ? f.TipZ[c] : 0;
                t.Max = t.StartMax = t.Sink = t.StartSink = z;
                t.Grip = TipHold(_soil[t.Surface], z, out _, out _); // the grip against the press, all of it
            }
            FlightState rest = f.Placed;
            if (finite) finite = RestFrame(f, ref dy, ref alpha, ref beta, out rest);
            SetDownWhy why = finite ? Judge(f, dy, alpha, beta) : SetDownWhy.NotFinite;
            if (why == SetDownWhy.None)
            {
                s.Position = rest.Position;
                s.Attitude = rest.Attitude;
                _startEvent = StartEvent(SetDownOutcome.Frame, tipsWhy, f, s.Position);
                return _startOutcome = SetDownOutcome.Frame;
            }
            for (int c = 0; c < 4; c++)
            {
                ref Tip t = ref _tips[c];
                t.Engaged = t.Anchored = t.Sliding = false;
                t.X = t.Max = t.StartMax = t.Sink = t.StartSink = t.Grip = t.Wet = 0;
            }
            if (_restHeld != null) Array.Clear(_restHeld, 0, _restHeld.Length);
            _startEvent = StartEvent(SetDownOutcome.Refused, why, f, s.Position);
            return _startOutcome = SetDownOutcome.Refused;
        }

        // The rest from q, each tip from its hole: the weight alone, each foot holding no friction (its anchor stretched where its
        // leg's sideways push is taken up, TipAtRest); then each tip's state there, its anchor so stretched. A tip the rest pressed
        // past its hole (or a tip that never went in and lets go) changes its own law there: the rest again from its new state, until
        // none does (at most SetDownRounds passes). False when the rest is not finite; rest the pose, q left at it.
        bool RestFrame(StartFrame f, ref double dy, ref double alpha, ref double beta, out FlightState rest)
        {
            f.Anchored = true;
            rest = f.Placed;
            for (int pass = 0; pass < SetDownRounds; pass++)
            {
                SolveFrame(f, false, ref dy, ref alpha, ref beta);
                if (!(Finite(dy) && Finite(alpha) && Finite(beta) && Evaluate(f, dy, alpha, beta, false))) return false;
                rest = Posed(f.Placed, f.Pivot, dy, alpha, beta);
                bool changed = false;
                for (int c = 0; c < 4; c++)
                {
                    ref Tip t = ref _tips[c];
                    if (!t.Engaged)
                    {
                        // On a firm surface: its ground anchor so stretched, for the first step (LegTrials).
                        bool held = f.TipF[c] > 0 && !Soft(f.TipSurface[c]);
                        if (held && _restHeld == null)
                        {
                            _restHeld = new bool[4];
                            _restStretch = new Double3[4];
                        }
                        if (_restHeld != null)
                        {
                            _restHeld[c] = held;
                            _restStretch[c] = held ? f.TipSlip[c] : default;
                        }
                        continue;
                    }
                    double z = f.TipZ[c];
                    if (!(z > 0) && !(t.Max > 0))
                    {
                        // Never pressed in and not in the soil at rest: on its surface, as a tip that has not landed.
                        t.Engaged = false;
                        t.X = t.Max = t.StartMax = t.Sink = t.StartSink = t.Grip = t.Wet = 0;
                        changed = true;
                        continue;
                    }
                    t.Grip = f.TipGrip[c];
                    if (z > t.Max)
                    {
                        t.Max = t.StartMax = z;
                        changed = true;
                    }
                    t.Sink = t.StartSink = z;
                    t.X = f.TipX[c];
                    Double3 foot = World(rest, _shapes[t.Support].A) - f.TipNormal[c] * _shapes[t.Support].Radius;
                    t.AnchorBody = rest.Attitude.InverseRotate(foot - rest.Position);
                    t.Anchor = foot - f.TipSlip[c];
                    t.Anchored = true;
                    t.Sliding = false;
                }
                if (!changed) break;
            }
            return true;
        }

        // The set-down's event (EventKind.SetDown) from the frame's last evaluation.
        FlightEvent StartEvent(SetDownOutcome outcome, SetDownWhy why, StartFrame f, Double3 at)
        {
            FlightEvent e = FlightEvent.Of(EventKind.SetDown);
            e.Index = (byte)((int)outcome | (int)why << 4);
            e.Part = f.Most >= 0 ? (ushort)_shapes[f.Other[f.Most]].Part : FlightEvent.NoPart;
            e.Object = WorldIds.Ground;
            e.Shape = f.OtherCount;
            e.Surface = f.Surface;
            e.Point = at;
            e.A = DetMath.Abs(f.Along);
            e.B = f.Tipping;
            e.C = f.OtherLoad;
            return e;
        }

        // A tip's leg at a start as TipCorner's series meets it (the leg unmoved, its last deflection x0 along n and its anchor's
        // stretch dt across n: 0 fresh): its axis (the lever's), its own stiffness k0 and side give (LegGive's, without its frame's
        // side effects), and the series' stiffness along the soil's normal n, k0·cu² + kq0·(1 − cu²), cu = axis·n, kq0 its lever's
        // secant at x0 in series with the stick anchor, and its rest's offset b = k0·cu·(ud + rise) − kq0·cu·ud (ud = axis·dt, rise
        // the foot's rise on the lever past the socket's play).
        double TipSpring(int c, in FlightState s, Double3 up, Double3 n, double x0, Double3 dt, out Double3 axis, out double k0, out double side, out double cu, out double b)
        {
            k0 = _spec.LegStiffness;
            side = _spec.LegSideStiffness;
            if (_spec.LegTubeSideStiffness > 0)
            {
                double fm = _legs != null ? _legs.StiffnessFactor(c) : 1;
                if (fm != 1 && _spec.LegTubeAxialStiffness > 0) k0 = 1 / (1 / k0 - 1 / _spec.LegTubeAxialStiffness + 1 / (fm * _spec.LegTubeAxialStiffness));
                side = fm * _spec.LegTubeSideStiffness;
                if (!(_spec.LegLeverLength > 0)) side -= _spec.LegTubeSideStiffness * _lastAxial[c] / _spec.LegSwayLoad;
                if (!(side > 0)) side = 0;
            }
            bool lever = _spec.LegLeverLength > 0 && side > 0;
            axis = lever ? LeverAxis(c, s, up) : up;
            cu = Double3.Dot(axis, n);
            double ratio = _spec.FrictionStiffnessRatio, kq0 = side > 0 ? Series(side, ratio * k0) : 0, rise = 0, ud = Double3.Dot(axis, dt);
            if (lever)
            {
                Double3 d0 = n * x0 - dt;
                double a0 = Double3.Dot(axis, d0);
                Double3 lat0 = Played(d0 - axis * a0, PlayRadius(c));
                Lever(a0, lat0.Length(), k0, 0, side, _spec.LegLeverLength, SwayCap(c), out double secant0, out rise);
                kq0 = OnAnchor(secant0, ratio * k0);
            }
            b = k0 * cu * (ud + rise) - kq0 * cu * ud;
            return k0 * cu * cu + kq0 * (1 - cu * cu);
        }

        // The leg's force on the body at its foot (TipTrial's at rest): the soil's normal force fn along n, and off the normal the
        // leg's own push at deflection x along n less its anchor's stretch dt, along its axis (the lever's) and across it past the
        // socket's play. Its anchor the soil face's (TipTrial's); a tip not in soil the ground's on the leg itself (LegTrials').
        Double3 TipPush(int c, Double3 n, Double3 axis, double k0, double side, double x, Double3 dt, double fn)
        {
            ref Tip t = ref _tips[c];
            double anchor = _spec.FrictionStiffnessRatio * (t.Engaged ? TipUnload(TipStiffness(_soil[t.Surface]), t.Max) : k0);
            Double3 d = n * x - dt;
            double a = Double3.Dot(axis, d);
            Double3 lat = Played(d - axis * a, PlayRadius(c)), trial;
            if (_spec.LegLeverLength > 0 && side > 0)
            {
                double force = Lever(a, lat.Length(), k0, 0, side, _spec.LegLeverLength, SwayCap(c), out double secant, out _);
                trial = axis * force + lat * OnAnchor(secant, anchor);
            }
            else trial = axis * (k0 * a) + lat * (side > 0 ? Series(side, anchor) : 0);
            return n * fn + (trial - n * Double3.Dot(n, trial));
        }

        // A surface a tip is set into (TipCorner's soft, the set-down's): known, not rigid, with a tip resistance.
        bool Soft(byte surface) => surface != WorldIds.NoSurface && _surfaceRow[surface].Known && !_soil[surface].Rigid && _soil[surface].TipResistance > 0;

        // A tip at rest with no friction at its foot (the frame's rest, StartFrame.Anchored): its anchor's stretch dt = s·e across n,
        // e the leg's axis off n, where the leg's push on the foot has no part across n, the tube's give and its socket's play taking
        // its sideways push up (on the plane of the axis and n the push along e falls as s grows, flat within the play: bracketed
        // from the play's middle, closed by Illinois' false position); the series there as TipAtStretch's. dt 0 for a leg along n,
        // or where no stretch within SetDownFar takes the push up (the judge then has it).
        double TipAtRest(int c, in FlightState at, Double3 up, Double3 n, byte surface, double d, out Double3 axis, out double k0, out double side,
            out double cu, out double kn, out double lean, out double rate, out double z, out double grip, out double x, out Double3 dt)
        {
            dt = default;
            double fc = TipAtStretch(c, at, up, n, surface, d, dt, _tips[c].X, out axis, out k0, out side, out cu, out kn, out lean, out rate, out z,
                out grip, out x, out Double3 across);
            Double3 e = axis - n * cu;
            double se = e.Length();
            if (!(se > 1e-9) || !(cu > 0) || !(Double3.Dot(across, across) > 0)) return fc;
            e = e * (1 / se);
            // g(s) = e·(the push across n): from the play's middle, where the leg's deflection across its axis is nil, outwards.
            double xs = x, lo = -x * se / cu, glo = TipAcross(c, at, up, n, surface, d, e, lo, ref xs), hi = lo, ghi = glo;
            double width = PlayRadius(c) / cu + SetDownProbe * 1000;
            for (int k = 0; k < 40 && !(glo >= 0 && ghi < 0); k++, width *= 2)
            {
                if (glo >= 0)
                {
                    lo = hi;
                    glo = ghi;
                    hi = lo + width;
                    ghi = TipAcross(c, at, up, n, surface, d, e, hi, ref xs);
                }
                else
                {
                    hi = lo;
                    ghi = glo;
                    lo = hi - width;
                    glo = TipAcross(c, at, up, n, surface, d, e, lo, ref xs);
                }
                if (!(DetMath.Abs(hi) <= SetDownFar) || !(DetMath.Abs(lo) <= SetDownFar)) break;
            }
            if (!(glo >= 0 && ghi < 0)) return fc;
            double root = lo;
            int kept = 0; // Illinois: the end kept twice running has its value halved
            for (int it = 0; it < SetDownIterations; it++)
            {
                double sx = (lo * ghi - hi * glo) / (ghi - glo);
                if (!(sx > lo && sx < hi)) sx = 0.5 * (lo + hi);
                double gx = TipAcross(c, at, up, n, surface, d, e, sx, ref xs);
                root = sx;
                if (DetMath.Abs(gx) <= SetDownAcross || hi - lo <= SetDownProbe * 1e-5) break;
                if (gx >= 0)
                {
                    lo = sx;
                    glo = gx;
                    if (kept < 0) ghi *= 0.5;
                    kept = kept < 0 ? kept - 1 : -1;
                }
                else
                {
                    hi = sx;
                    ghi = gx;
                    if (kept > 0) glo *= 0.5;
                    kept = kept > 0 ? kept + 1 : 1;
                }
            }
            dt = e * root;
            return TipAtStretch(c, at, up, n, surface, d, dt, xs, out axis, out k0, out side, out cu, out kn, out lean, out rate, out z, out grip,
                out x, out _);
        }

        // TipAtRest's g(s), the push along e across n at stretch s·e; x the series' deflection, carried from the last.
        double TipAcross(int c, in FlightState at, Double3 up, Double3 n, byte surface, double d, Double3 e, double s, ref double x)
        {
            TipAtStretch(c, at, up, n, surface, d, e * s, x, out _, out _, out _, out _, out _, out _, out _, out _, out _, out x, out Double3 across);
            return Double3.Dot(e, across);
        }

        // A tip at overlap d with its anchor stretched dt across n, as TipCorner's series meets it: its last deflection its own (a
        // fixed point from x0, to 10⁻¹⁵ m or SetDownIterations rounds), the soil's force from its set (StartForce) and its rate, sink and grip,
        // the leg's deflection x, and the push across n it leaves on the foot (N).
        double TipAtStretch(int c, in FlightState at, Double3 up, Double3 n, byte surface, double d, Double3 dt, double x0, out Double3 axis,
            out double k0, out double side, out double cu, out double kn, out double lean, out double rate, out double z, out double grip,
            out double x, out Double3 across)
        {
            double fc = 0;
            axis = default;
            k0 = side = cu = kn = lean = rate = z = grip = 0;
            x = x0;
            for (int k = 0; k < SetDownIterations; k++)
            {
                double last = x;
                kn = TipSpring(c, at, up, n, last, dt, out axis, out k0, out side, out cu, out double b);
                lean = b / kn;
                fc = StartForce(c, surface, d - lean, kn, out rate, out z, out grip);
                x = d - z;
                if (DetMath.Abs(x - last) <= SetDownProbe * 1e-8) break;
            }
            Double3 push = TipPush(c, n, axis, k0, side, x, dt, fc);
            across = push - n * Double3.Dot(n, push);
            return fc;
        }

        // A tip pressed by the set-down at overlap d (its support's below its plane, m): its virgin loading line in series with its leg
        // (k0: its normal stiffness, TipSpring), k0·(d − z) = K·z + H(z) (the face and the shaft's grip against the press, the firm
        // layer past max_sink), closed form as SetDownTip's; the force (N), its rate dF/dd and the sink z. A tip on a rigid surface or
        // off the soil: the leg alone.
        double PushForce(int c, byte surface, double d, double k0, out double rate, out double z)
        {
            z = 0;
            rate = 0;
            if (!(d > 0)) return 0;
            if (!_tips[c].Engaged)
            {
                rate = k0;
                return k0 * d;
            }
            SoilSet set = _soil[surface];
            double k = TipStiffness(set), firm = _spec.Surfaces.FirmLayer * _tipArea;
            double g = _spec.ShaftFriction * (set.TipResistance / _spec.TipReferenceDepth) * TipPi * _spec.ShaftDiameter / 2;
            double w = set.InterfaceAdhesion * TipPi * _spec.ShaftDiameter;
            // (g/k0) z² + (1 + (K + w)/k0) z − d = 0; past max_sink (g/k0) z² + (1 + (K + firm + w)/k0) z − (d + firm·max_sink/k0) = 0.
            z = Root(g / k0, 1 + (k + w) / k0, -d);
            double slope = k + 2 * g * z + w;
            if (z > set.MaxSink)
            {
                z = Root(g / k0, 1 + (k + firm + w) / k0, -(d + firm * set.MaxSink / k0));
                slope = k + firm + 2 * g * z + w;
            }
            rate = Series(k0, slope);
            return k0 * (d - z);
        }

        // A tip's force at the start's overlap d (its support's sink below the ground, m), the leg in series with its soil from its set
        // state (SetDownTip's), by Newton on z + F(z)/k0 = d; its rate dF/dd. A tip on a rigid surface or off the soil: the leg alone.
        double StartForce(int c, byte surface, double d, out double rate) => StartForce(c, surface, d, out rate, out _, out _);

        double StartForce(int c, byte surface, double d, out double rate, out double z, out double grip) =>
            StartForce(c, surface, d, _spec.LegStiffness, out rate, out z, out grip);

        // The same with the leg's normal stiffness k0 (TipSpring's, the frame's; the four tips' way the leg's own).
        double StartForce(int c, byte surface, double d, double k0, out double rate, out double z, out double grip)
        {
            ref Tip t = ref _tips[c];
            z = 0;
            grip = 0;
            if (!t.Engaged)
            {
                rate = d > 0 ? k0 : 0;
                return d > 0 ? k0 * d : 0;
            }
            SoilSet set = _soil[surface];
            double k = TipStiffness(set), ku = TipUnload(k, t.StartMax), kg = _spec.FrictionStiffnessRatio * ku;
            Tip probe = t;
            probe.Max = t.StartMax;
            probe.Sink = t.StartSink;
            probe.Grip = t.Grip;
            z = DetMath.Min(d, t.StartSink);
            double f = 0, rs = 0;
            for (int it = 0; it < 12; it++)
            {
                f = TipForce(set, probe, k, ku, kg, z, out rs, out _, out grip, out _);
                double g = z + f / k0 - d, slope = 1 + rs / k0;
                if (g == 0 || !(slope > 0)) break;
                z -= g / slope;
            }
            f = TipForce(set, probe, k, ku, kg, z, out rs, out _, out grip, out _);
            rate = rs > 0 ? Series(k0, rs) : 0;
            return f;
        }

        // A tip set down by a load `push` and left at its share (design 4): its deepest sink on the loading line, K·z + H(z) = push (the
        // grip against the push; the firm layer past max_sink), then its way back out to its share: the face on its unloading line and
        // the grip from +H by its stick (FrictionStiffnessRatio × the unloading stiffness) to at most −H. Closed forms; the grip's H
        // changes little over the way back (a fraction of a millimetre) and is held at its value at z_m there.
        void SetDownTip(in SoilSet set, double push, double share, out double zMax, out double zRest, out double grip)
        {
            double k = TipStiffness(set), firm = _spec.Surfaces.FirmLayer * _tipArea;
            double g = _spec.ShaftFriction * (set.TipResistance / _spec.TipReferenceDepth) * TipPi * _spec.ShaftDiameter / 2;
            double w = set.InterfaceAdhesion * TipPi * _spec.ShaftDiameter;
            // g z² + (k + w) z − push = 0 (past max_sink: (k + firm + w) z − firm·max_sink).
            zMax = Root(g, k + w, -push);
            if (zMax > set.MaxSink) zMax = Root(g, k + firm + w, -(push + firm * set.MaxSink));
            double ku = TipUnload(k, zMax), kg = _spec.FrictionStiffnessRatio * ku;
            double h = TipHold(set, zMax, out _, out _), back = push - share;
            double free = (ku + kg) * (2 * h / kg); // the unload the stick takes before the grip reverses fully
            if (back <= free)
            {
                zRest = zMax - back / (ku + kg);
                grip = h - kg * (zMax - zRest);
                return;
            }
            // Past it: the face alone unloads, the grip held at −H(z): ku(z − z_p) − g z² − w z = share, z_p = z_m − K z_m/ku.
            double zp = zMax - k * zMax / ku;
            zRest = Root(g, w - ku, share + ku * zp);
            grip = -TipHold(set, zRest, out _, out _);
        }

        // The positive root of a z² + b z + c = 0 nearest 0 for a ≥ 0 (a vanishing a its linear root), stably: 2c / (−b ∓ √(b² − 4ac)).
        static double Root(double a, double b, double c)
        {
            if (!(a > 0)) return -c / b;
            double disc = b * b - 4 * a * c;
            if (disc < 0) disc = 0;
            double sq = DetMath.Sqrt(disc);
            return b > 0 ? -2 * c / (b + sq) : 2 * c / (-b + sq);
        }
    }
}
