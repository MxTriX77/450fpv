using System;
using Fpv450.Sim.Flight;

namespace Fpv450.Sim.Contact
{
    /// <summary>What failed in a leg, an event's Index (p7g-legs design 3).</summary>
    public enum LegMode : byte
    {
        /// <summary>The leg bent at its clamp by a force across it (at the foot, or on its tube).</summary>
        Bending = 1,

        /// <summary>The leg bowed past its buckling load, and the bow's moment bent it at the clamp.</summary>
        Buckling = 2,

        /// <summary>The leg turned about its axis in the clamp's jaws.</summary>
        ClampTwist = 3,

        /// <summary>The leg slid out of the clamp's jaws under a pull.</summary>
        ClampSlip = 4,

        /// <summary>The skid slid in its T-joint's bore.</summary>
        TJointSlip = 5,

        /// <summary>The T-joint's socket broke across its print layers.</summary>
        TJointFracture = 6,

        /// <summary>A skid hanging from one T-joint folded at that T-joint's bore, past its first yield there (p7g-legs 1.3).</summary>
        SkidFold = 7,

        /// <summary>A leg's printed socket cracked across its layers under the leg's moment at its edge, and let the tube go (w17-four-legs:
        /// four separate legs in printed sockets).</summary>
        SocketFracture = 8,
    }

    /// <summary>A leg's state, bit by bit (the step record's leg_state).</summary>
    [Flags]
    public enum LegFlags : byte
    {
        None = 0,

        /// <summary>It keeps a set angle at its clamp (bent past its yield), or a twist in its clamp.</summary>
        Set = 1,

        /// <summary>Its clamp's edge cracked (at the edge's first yield).</summary>
        Cracked = 2,

        /// <summary>The tube parted at the clamp's edge: the strain there passed the material's elongation at break.</summary>
        Broken = 4,

        /// <summary>The tube slid out of its clamp: the leg left the drone.</summary>
        Detached = 8,

        /// <summary>It is bowed past its buckling load now (elastic: it straightens as the load falls).</summary>
        Bowed = 16,

        /// <summary>It turned in its clamp's jaws (its twist is in the set).</summary>
        Twisted = 32,

        /// <summary>Its T-joint let its skid slip or broke.</summary>
        SkidLoose = 64,
    }

    /// <summary>
    /// The legs' failure data (p7g-legs 1.2, design 3 and 6), from drone.json's legs block (DroneSpec.BuildContacts): each
    /// leg's parts and its clamp's edge and foot on its axis, the tube's section and modulus, the cracked factor, the clamp's
    /// and the T-joint's fasteners, and the strengths a flight draws within their published bounds. The log header records
    /// every field (LogHeader.LegFieldsLogged).
    /// </summary>
    public sealed class LegDamageSpec
    {
        /// <summary>Each leg's part and its T-joint's part (DroneSpec.Parts), in Corners order.</summary>
        public int[] Parts = new int[4], TJointParts = new int[4];

        /// <summary>Each leg's clamp's bottom edge and its foot (the skid's underside) on its axis, body m.</summary>
        public Double3[] Clamp = new Double3[4], Foot = new Double3[4];

        /// <summary>The tube's lower end in the T-joint's socket above the foot, m.</summary>
        public double SocketLever;

        /// <summary>The tube: its free length (the clamp's bottom to the T-joint's top), its section, its modulus (nominal; each
        /// leg's spread is its leg.stiffness draw, StiffnessSigma), m and Pa; a cracked tube's stiffness over an intact one's.</summary>
        public double FreeLength, OuterDiameter, InnerDiameter, Modulus, CrackedFactor;

        /// <summary>The clamp's bolt and the tube's length in its jaws; the T-joint's pinch screw and its socket's outer
        /// diameter, m.</summary>
        public double BoltDiameter, GripLength, ScrewDiameter, SocketDiameter;

        /// <summary>The strengths each leg draws (its stream leg.strength.&lt;leg&gt;): the tube's yield stress (Pa) and
        /// elongation at break, the clamp's edge factor, the wing nut's hand torque (N·m), the nut factor, the jaws' friction,
        /// the T-joint's screw torque (N·m) and the print's interlayer strength (Pa).</summary>
        public LegBound YieldStress, Elongation, EdgeFactor, ClampTorque, NutFactor, Friction, TJointTorque, Interlayer;

        /// <summary>
        /// The legs' stiffness spread (w9-village-physics 2.9, p7a-ground design 12, D-086: hand-made legs vary): each leg's tube
        /// modulus times 1 + δ, δ nearly normal with this σ, clamped to ±StiffnessBound, one stream "leg.stiffness" with four draws
        /// at the flight's start. 0 and 0 (the default) draw nothing: the nominal legs, as the goldens fly and a log before 2.9
        /// did; a flight that draws its build (the player's, SessionSetup, as it draws the placement and the motors) sets
        /// DrawnSigma and DrawnBound.
        /// </summary>
        public double StiffnessSigma, StiffnessBound;

        /// <summary>
        /// The play of a leg's tube in its printed socket (w17-four-legs, the pilot's "the clamps tend to play"): the angle the tube turns
        /// freely in the socket's clearance before it bears on the socket's walls (rad, the whole clearance: half each way), each leg's a
        /// draw within these bounds from the stream leg.play (hand-made sockets differ, PHY-24). Default (0) for none: a socket that holds
        /// the tube without play (the skids' T-joints and the wing-nut clamps, model 105).
        /// </summary>
        public LegBound Play;

        /// <summary>
        /// The tube's kinetic friction on its socket's seat (w26-contact-step 1.2, design §5.1–5.2): a leg whose clamp.friction draw is μ
        /// slides on its seat at μ·FrictionKinetic/Friction (LegDamage.KineticFriction), no draw of its own. Default (0) for none: the tube
        /// free in its play, as model 119 flew it (and the skids, which have no play).
        /// </summary>
        public LegBound FrictionKinetic;

        /// <summary>
        /// Four separate legs' printed sockets (w26-contact-step 1.16, D-164): each the drawn box, clamp_&lt;c&gt;'s size_m (x across
        /// its arm, y its height, z along its arm, m), and its arm's way in plan (body, unit), along which drone.py turns the box. Its
        /// section less the tube's bore and its root, the box's top, are what crack across the print's layers. Zero for none (the skids'
        /// T-joints, whose ring is SocketDiameter).
        /// </summary>
        public Double3[] SocketSize = new Double3[4], SocketAxis = new Double3[4];

        /// <summary>The spread a drawn build flies: σ 3 %, bound 10 % (assumed, design 12: the sockets' fit and the tube's stock;
        /// nothing is published for a hand-cut aluminium leg in a printed socket).</summary>
        public const double DrawnSigma = 0.03, DrawnBound = 0.10;

        /// <summary>Draws the legs' stiffness on this spec's flights (DrawnSigma, DrawnBound).</summary>
        public void DrawStiffness()
        {
            StiffnessSigma = DrawnSigma;
            StiffnessBound = DrawnBound;
        }

        /// <summary>p7g-legs 1.3: each leg's skid (DroneSpec.Parts, the one through its T-joint), the leg on the same skid, and
        /// the skid's axis under the leg (body m), where a skid hanging from that leg's T-joint turns.</summary>
        public int[] SkidParts = new int[4], Sibling = new int[4];
        public Double3[] Bore = new Double3[4];

        /// <summary>A loose piece's air (p7g-legs 1.3, design 4): the air's density (the aero block's, kg/m³) and a round tube's
        /// drag coefficient across its axis, 1.2 (published: a circular cylinder below the drag crisis, Hoerner 1965, 3-9), on
        /// the flow's component across each tube (the independence principle, published).</summary>
        public double AirDensity, LooseDrag = 1.2;

        /// <summary>A loose piece at rest stops stepping (assumed, named): its centre of mass under RestSpeed (m/s) and its turn
        /// under RestRate (rad/s), touching, for RestSteps steps on end; it then lies where it is, as nothing in the world moves
        /// it (the drone never touches its own dropped pieces).</summary>
        public double RestSpeed = 0.005, RestRate = 0.05;
        public int RestSteps = 200;

        /// <summary>A broken leg's stub in its clamp (p7g-legs, model 51): its contact spring across the legs' axis and along it,
        /// N/m, the clamp's mount (DroneLegs.StubStiffness: the plate arm under the clamp bending in its plane and out of it,
        /// derived), which the tube's shape takes at the step it parts; 0 keeps the free tube's (model 50's, the audit).</summary>
        public double StubStiffness, StubStiffnessUp;

        /// <summary>The skid's frame fore and aft in the law (p7g-legs, model 54; derived, DroneLegs.Frame): a frame leg's sway
        /// moment along the skid (body z) parts between its two ends, the clamp's share of it r_t (0.561) and the socket's 1 −
        /// r_t, the column's share of the T-joint's own moment (the foot's force on its height) 1/(1 + β), and the leg's
        /// stiffness to a uniform moment (N·m/rad), the self-stress one end's plastic turn leaves on the other. 0 for none: the
        /// cantilever's single end (model 51).</summary>
        public double FrameTopShare, FrameJointShare, FrameSelfStiffness;

        const double Pi = 3.141592653589793;

        /// <summary>The fixed–pinned column's first buckling load factor, β² (β the root of tan β = β; Timoshenko and Gere).</summary>
        public const double FixedPinned = 20.190728556426624;

        public double SecondMoment
        {
            get
            {
                double d2 = OuterDiameter * OuterDiameter, i2 = InnerDiameter * InnerDiameter;
                return Pi * (d2 * d2 - i2 * i2) / 64;
            }
        }

        public double Area => Pi * (OuterDiameter * OuterDiameter - InnerDiameter * InnerDiameter) / 4;

        /// <summary>The plastic modulus over the elastic one, Z_p·c/I: the section's shape factor.</summary>
        public double ShapeFactor => (OuterDiameter * OuterDiameter * OuterDiameter - InnerDiameter * InnerDiameter * InnerDiameter) / 6
            * (OuterDiameter / 2) / SecondMoment;

        /// <summary>The free length's buckling load, fixed at the clamp and pinned at the foot, N.</summary>
        public double BucklingLoad => FixedPinned * Modulus * SecondMoment / (FreeLength * FreeLength);

        public LegDamageSpec Clone()
        {
            var c = (LegDamageSpec)MemberwiseClone();
            c.Parts = (int[])Parts.Clone();
            c.TJointParts = (int[])TJointParts.Clone();
            c.Clamp = (Double3[])Clamp.Clone();
            c.Foot = (Double3[])Foot.Clone();
            c.SkidParts = (int[])SkidParts.Clone();
            c.Sibling = (int[])Sibling.Clone();
            c.Bore = (Double3[])Bore.Clone();
            c.SocketSize = (Double3[])SocketSize.Clone();
            c.SocketAxis = (Double3[])SocketAxis.Clone();
            return c;
        }
    }

    /// <summary>One leg's loads in a step, body axes (the leg along +y), from the contact model's forces.</summary>
    public struct LegLoads
    {
        /// <summary>The leg spring's force along the leg (compression +), N, and across it at the foot (x and z), N; whether
        /// any of its points touch, so its give can relieve them.</summary>
        public double LawAxial;
        public Double3 LawLateral;
        public bool LawTouching;

        /// <summary>The leg tube shapes' force along the leg (compression +), N, and their moment at the clamp's edge as the
        /// lateral vector it bends the foot toward (height × force across), N·m.</summary>
        public double ShapeAxial;
        public Double3 ShapeMoment;

        /// <summary>The moment about the leg's axis at the foot (+y), N·m, and the leg spring's stiffness to it, Σ w·k_l·r⊥²,
        /// N·m/rad.</summary>
        public double Twist, TwistStiffness;

        /// <summary>The leg spring's force along the skid (body z) through the T-joint, N.</summary>
        public double SkidAxial;

        /// <summary>The leg spring's stiffness along the leg and across it at the foot, N/m.</summary>
        public double AxialStiffness, LateralStiffness;

        /// <summary>The couple at the foot (body, N·m) from the other half of its skid hanging from this leg's T-joint (p7g-legs
        /// 1.3): its force is in the Law sums, its moment about the bore here. 0 with both legs on the skid.</summary>
        public Double3 FootCouple;

        /// <summary>The tube's own deflection across it at the foot (body, m; p7g-legs 1.3): its force across over its give,
        /// or with no give left (P past the sway load) the whole spring's. The axial load on it adds P·δ to the clamp's moment
        /// (M = F·L + P·δ, the deformed leg's statics): the side give's softening never takes the moment away. 0 on 1.2's chain.</summary>
        public Double3 Deflection;

        /// <summary>The skid's frame (p7g-legs, model 54): whether the leg sways as its skid's frame along the skid (body z) this
        /// step (the contact model's give, LegDamage.Frame at the step's start), and its spring's stiffness across that way at the
        /// foot, N/m (LateralStiffness the other way).</summary>
        public bool Frame;
        public double FrameLateralStiffness;
    }

    /// <summary>What a leg's give takes off its spring's force in the step (body axes): along the leg (compression +), across
    /// it at the foot, and the twist's turn (rad, about +y).</summary>
    public struct LegRelief
    {
        public double Axial, Twist;
        public Double3 Lateral;
        public bool Any;
    }

    /// <summary>
    /// The legs' failure law (p7g-legs 1.2, design 3), engine-free and allocation-free in a step. Each leg's strengths are
    /// drawn once per flight from its own stream, leg.strength.&lt;leg&gt;, within their published bounds (PHY-24), and logged.
    /// Each step the contact model hands each leg its loads (LegLoads); the law compares them with each capacity, keeps the
    /// leg's state, takes off what the leg's own give relieves (LegRelief, the leg spring's force this step; its offsets, the
    /// next steps'), and makes the events. A leg below every capacity changes nothing, not a bit.
    ///
    /// The modes, in order each step (closed forms in + − × ÷ √ only):
    /// - The clamp. The wing nut's preload P = T/(K·d); its jaws hold a pull of 2μP and a twist of μ·P·D, and the two share
    ///   the friction (the friction circle). Past it the tube slides out (the slip takes the leg spring's excess pull; past
    ///   the grip's length the leg is off, Detached) and turns (a twist kept in the set). A push never loads the grip: the
    ///   tube's top bears on the arm (p7g-legs 1.1).
    /// - Buckling. Past the fixed–pinned load (20.19·EI/L², 1.1) the tube bows; the bow takes the leg spring's excess
    ///   shortening Δ, its amplitude w = √(Δ·L/2.5816) and its moment at the clamp 0.7151·P·w (the first mode's shape,
    ///   derived); it straightens as the load falls. The bow lies across the skid (body x), whose roll leaves the foot pinned
    ///   there: the way the leg already leans, else outward.
    /// - The clamp's edge. Its moment M is the sum of the leg spring's force across the foot times the lever, the tube
    ///   shapes' and the bow's. The axial load s = |P|/(σ_y·A) lowers the yield moment to (1 − s) and raises the shape
    ///   factor to f(1 + s) (the plastic moment's (1 − s²), the rectangle's interaction). The edge first yields locally at
    ///   (1 − s)·σ_y·I/(c·K_t): there it cracks (the event; w9 2.6: a ductile tube's local yield at a blunt raiser whitens, it
    ///   does not cut the wall, so drone.json's cracked factor is 1). The raiser lowers no capacity of the section: a ductile
    ///   section's limit moment takes no K_t (w9 2.6).
    /// - The set. Past M_c = (1 − s)·σ_y·I/c the section yields, by the moment–curvature law κ/κ_c = ((f − 1)/(f − m))^p, m = M/M_c,
    ///   p = max(½, f − 1) (w26-contact-step 1.16): the rectangle's closed form (p = ½) up to its own shape factor 1.5, and past it
    ///   (an axial load's f(1 + s) from 33 N on the 6 × 1 mm tube) the power whose slope at first yield is the elastic one, where
    ///   the rectangle's is stiffer than elastic and turned the set against its load. Its curvature beyond the elastic
    ///   one spread over the cantilever's falling moment is kept as the set angle θ_p at the clamp's root (a closed form of
    ///   m). Since 1.3 the set turns the leg's shapes and its skid half rigidly about the clamp's edge (design 8), so the foot
    ///   moves θ_p·L, which is what holds the moment at the section's capacity while it yields (1.2 moved the spring's rest by
    ///   the curvature's own offset δ_p instead, the shapes left in place).
    /// - The axial load on the deflected tube (1.3): M = F·L + P·δ at the clamp, δ the tube's own deflection at the foot, so
    ///   the side give's geometric softening (ContactModel) never takes the clamp's moment away.
    /// - The jaws (1.3): their bed held by their friction, μ·P·D over the lever at the foot, until the force across less the
    ///   bed's own passes it; then the bed turns (the spring's rest moved) and the friction does the work.
    /// - Lost: at the first of its kink (KinkCoefficient, w9 2.6) and its edge's tearing, where the clamp's edge's strain
    ///   K_t·κ·c passes the elongation at break ε_b, m* = f − (f − 1)·(κ_c·K_t·c/ε_b)^(1/p), a hinge forms and folds holding
    ///   m*·M_c until its rotation reaches TearRotation; the tube is Broken there (1.16: a tear first folds as a kink does),
    ///   never at a stress ahead of its set.
    /// - A separate leg's printed socket (w17-four-legs; w26-contact-step 1.16, D-164): judged on the moment the tube carries after
    ///   its set, at the socket's root (the box's top, the lever L + h), by the drawn box's section less the bore in the moment's
    ///   way in the box's axes, σ_i/(|w_a|/S_a + |w_b|/S_b) (the print's layers across the bending stress, assumed). Past it the
    ///   socket cracks and the tube leaves the drone (Detached, SocketFracture) with the set it had. So a bow's moment reaches the
    ///   socket bounded by the section's capacity m*·M_c.
    /// - The T-joint. The M3 pinch screw's preload holds the skid in its bore to 2μP_t along it; the socket breaks across
    ///   its layers past σ_i·π(D_s⁴ − D⁴)/(32·D_s). Either lets the skid go (SkidLoose).
    /// - The skid's frame (p7g-legs, model 54). While both legs on a skid and both T-joints hold, each leg sways along the skid
    ///   (body z) as the frame's column, its foot held square: the sway's moment parts between the clamp's edge and the T-joint
    ///   socket's (FrameEdges), each edge cracks, yields and parts by the laws above over its own share, and the socket's parting
    ///   lets the skid half go (SkidLoose, Bending). Across the skid it is the cantilever above. A lost leg frees its sibling.
    /// A broken or detached leg's state is kept and its law stops; its set stays (the app draws it). Its piece leaves the
    /// contacts and the build (ContactModel.Restructure, FlightCore) and flies loose (LoosePieces).
    /// </summary>
    public sealed class LegDamage
    {
        public const int Legs = 4;

        /// <summary>The legs' names in their streams, in Corners order.</summary>
        public static readonly string[] Names = { "rr", "fr", "rl", "fl" };

        /// <summary>The fixed–pinned column's first mode (derived; β the root of tan β = β, its shape
        /// w = C[sin kx − β cos kx − kx + β]): the clamp's moment over P·w_max, β/2π, and the shortening Δ over w_max²/L,
        /// β·∫₀^β(cos θ + β sin θ − 1)²dθ/(8π²).</summary>
        public const double BowMoment = 0.7151483265621014, BowShortening = 2.58157206125142;

        /// <summary>
        /// The tube's kink (w9-village-physics 2.6): a non-compact round tube buckles locally on its compression side between
        /// its first yield and its plastic moment, at M_n = (C·E/(D/t) + σ_y)·S (AISC 360-16, F8-2; published for round HSS,
        /// applied to the leg's tube by analogy: assumed). The 6 × 1 mm 6061-T6 tube's (D/t)·σ_y/E is 0.024, under AISC's compact
        /// 0.07, so its kink (M_n/M_y 1.87) lies past its plastic moment (shape factor 1.49) and its edge's tearing governs; the 10/8 mm
        /// PVC-U tube this was written for was 0.183, between compact and slender 0.31. Past it the leg folds and holds nothing, so
        /// the law ends it there (Broken), as at its edge's tearing strain.
        /// </summary>
        public const double KinkCoefficient = 0.021;

        // Bisections of the set's return mapping: 60 halve its interval to 1e-18 of the shape factor's span.
        const int Bisections = 60;

        readonly LegDamageSpec _spec;
        readonly double _c, _shape;
        readonly double[] _yieldMoment = new double[Legs], _squash = new double[Legs], _edge = new double[Legs], _partCurvature = new double[Legs],
            _slipForce = new double[Legs], _twistMoment = new double[Legs], _skidSlip = new double[Legs], _socketMoment = new double[Legs],
            _modulus = { 1, 1, 1, 1 }, _ei = new double[Legs], _buckling = new double[Legs], _kink = new double[Legs];

        // A separate leg's printed socket (1.16, D-164): the print's drawn strength across its layers (Pa; ∞ for none), the box's
        // axis along its arm in plan, its section moduli less the bore bending along that axis and across it (m³), and its root's
        // lever over the clamp's edge's, (L + h)/L.
        readonly double[] _socketStrength = new double[Legs], _socketAlongModulus = new double[Legs], _socketAcrossModulus = new double[Legs],
            _rootFactor = new double[Legs];
        readonly Double3[] _socketAxis = new Double3[Legs];

        readonly LegFlags[] _flags = new LegFlags[Legs];
        readonly double[] _play = new double[Legs];
        readonly double[] _envelope = { 1, 1, 1, 1 }, _twist = new double[Legs], _bow = new double[Legs], _slip = new double[Legs], _moment = new double[Legs];
        readonly Double3[] _bend = new Double3[Legs], _jaw = new Double3[Legs], _bowDir = new Double3[Legs];
        readonly bool[] _flowing = new bool[Legs], _turning = new bool[Legs];
        readonly LegMode[] _skidMode = new LegMode[Legs];

        // The skid's frame (p7g-legs, model 54): each frame leg's plastic turns along the skid at its clamp's edge and at its
        // socket's (rad, signed by the foot's way along body z), the sway they leave (the part of the bend's z that turns the
        // tube about the clamp and carries its T-joint square), the socket edge's envelope and its moment the law judged.
        readonly double[] _topTurn = new double[Legs], _footTurn = new double[Legs], _sway = new double[Legs], _footMoment = new double[Legs];
        readonly double[] _footEnvelope = { 1, 1, 1, 1 };

        // Each edge's hinge rotation past its kink (rad; w9 2.6): the clamp's edge and a frame leg's socket edge.
        readonly double[] _hinge = new double[Legs], _footHinge = new double[Legs];
        readonly bool[] _footFlowing = new bool[Legs];

        // The jaws' bed at the foot (N/m; 0 holds them rigid, 1.2's chain) and each leg's friction couple there, μ·P·D over
        // the lever (N).
        readonly double _jawStiffness;
        readonly double[] _jawFriction = new double[Legs];

        // Each leg's drawn friction (clamp.friction) and, beside it, the kinetic value its socket's seat slides at (w26-contact-step 1.2):
        // the draw times the file's kinetic over its static value, 0 without a kinetic value.
        readonly double[] _friction = new double[Legs], _kinetic = new double[Legs];

        readonly double[] _carried = new double[Legs]; // Carried

        /// <summary>Each leg's strengths drawn from its stream, recorded with their bounds in random's draws. jawStiffness is
        /// the clamp's jaws' bed at the foot (ContactSpec.LegJawSideStiffness): with it the jaws turn by their friction (1.3).</summary>
        public LegDamage(LegDamageSpec spec, FlightRandom random, double jawStiffness = 0)
        {
            _spec = (spec ?? throw new ArgumentNullException(nameof(spec))).Clone();
            if (random == null) throw new ArgumentNullException(nameof(random));
            _jawStiffness = jawStiffness;
            double i = _spec.SecondMoment, area = _spec.Area;
            _c = _spec.OuterDiameter / 2;
            _shape = _spec.ShapeFactor;
            double socket = Pi * (Pow4(_spec.SocketDiameter) - Pow4(_spec.OuterDiameter)) / (32 * _spec.SocketDiameter);
            for (int k = 0; k < Legs; k++)
            {
                SeedStream s = random.Open("leg.strength." + Names[k]);
                double yieldStress = Draw(random, ref s, "tube.yield_stress_pa", _spec.YieldStress);
                double elongation = Draw(random, ref s, "tube.elongation_at_break", _spec.Elongation);
                double edge = Draw(random, ref s, "clamp.edge_stress_factor", _spec.EdgeFactor);
                double torque = Draw(random, ref s, "clamp.torque_n_m", _spec.ClampTorque);
                double nut = Draw(random, ref s, "clamp.nut_factor", _spec.NutFactor);
                double mu = Draw(random, ref s, "clamp.friction", _spec.Friction);
                _friction[k] = mu;
                _kinetic[k] = _spec.FrictionKinetic.Value > 0 && _spec.Friction.Value > 0 ? mu * (_spec.FrictionKinetic.Value / _spec.Friction.Value) : 0;
                _yieldMoment[k] = yieldStress * i / _c;
                _squash[k] = yieldStress * area;
                _edge[k] = edge;
                _partCurvature[k] = elongation / (edge * _c);
                double preload = torque / (nut * _spec.BoltDiameter);
                _slipForce[k] = 2 * mu * preload;
                _twistMoment[k] = mu * preload * _spec.OuterDiameter;
                if (_spec.TJointParts[k] < 0)
                {
                    // Four separate legs (w17-four-legs): no T-joint to let go. The printed socket that holds the tube cracks across its
                    // layers at its root (1.16, D-164): the drawn box's section less the bore, judged in the moment's way (SocketMoment),
                    // its strength drawn in the leg's stream where the ring's was.
                    Double3 box = _spec.SocketSize[k];
                    _skidSlip[k] = double.PositiveInfinity;
                    _socketMoment[k] = double.PositiveInfinity;
                    _socketStrength[k] = _spec.Interlayer.Value > 0 && box.X > _spec.OuterDiameter && box.Z > _spec.OuterDiameter
                        ? Draw(random, ref s, "clamp.interlayer_strength_pa", _spec.Interlayer) : double.PositiveInfinity;
                    double bore = Pi * Pow4(_spec.OuterDiameter) / 64, along = box.Z, across = box.X;
                    _socketAlongModulus[k] = (across * along * along * along / 12 - bore) / (along / 2);
                    _socketAcrossModulus[k] = (along * across * across * across / 12 - bore) / (across / 2);
                    _socketAxis[k] = _spec.SocketAxis[k];
                    _rootFactor[k] = (Lever(k) + box.Y) / Lever(k);
                }
                else
                {
                    double screw = Draw(random, ref s, "tjoint.torque_n_m", _spec.TJointTorque);
                    double layers = Draw(random, ref s, "tjoint.interlayer_strength_pa", _spec.Interlayer);
                    _skidSlip[k] = 2 * mu * (screw / (nut * _spec.ScrewDiameter));
                    _socketMoment[k] = layers * socket;
                    _socketStrength[k] = double.PositiveInfinity;
                    _rootFactor[k] = 1;
                }
                _jawFriction[k] = _twistMoment[k] / Lever(k);
            }
            // The legs' stiffness spread (2.9, design 12): a stream of its own after the strengths, so no other draw moves.
            if (_spec.StiffnessSigma > 0 || _spec.StiffnessBound > 0)
            {
                SeedStream st = random.Open("leg.stiffness");
                for (int k = 0; k < Legs; k++)
                    _modulus[k] = 1 + random.DrawNormal(ref st, "leg.stiffness." + Names[k], _spec.StiffnessSigma, _spec.StiffnessBound);
            }
            // The sockets' play (w17-four-legs), a stream of its own after the stiffness, so no other draw moves.
            if (_spec.Play.Max > 0)
            {
                SeedStream sp = random.Open("leg.play");
                for (int k = 0; k < Legs; k++) _play[k] = random.Draw(ref sp, "leg.play." + Names[k], _spec.Play.Min, _spec.Play.Max);
            }
            double wall = (_spec.OuterDiameter - _spec.InnerDiameter) / 2;
            for (int k = 0; k < Legs; k++)
            {
                _ei[k] = _modulus[k] * _spec.Modulus * i;
                _buckling[k] = _modulus[k] * _spec.BucklingLoad;
                // The kink over the section's yield (w9 2.6): M_n/M_y = 1 + C·E·t/(D·σ_y), the leg's drawn E and σ_y.
                _kink[k] = 1 + KinkCoefficient * _modulus[k] * _spec.Modulus * wall / (_spec.OuterDiameter * (_yieldMoment[k] * _c / i));
            }
        }

        const double Pi = 3.141592653589793;

        static double Pow4(double x) => x * x * x * x;

        static double Draw(FlightRandom random, ref SeedStream s, string parameter, in LegBound b) => random.Draw(ref s, parameter, b.Min, b.Max);

        public LegDamageSpec Spec => _spec;

        /// <summary>A leg's state now.</summary>
        public LegFlags Flags(int leg) => _flags[leg];

        /// <summary>A leg's set (body, rad): x and z its bend, the foot's way times the set angle at the clamp; y its twist in
        /// the clamp.</summary>
        public Double3 Set(int leg) => new Double3(_bend[leg].X, _twist[leg], _bend[leg].Z);

        /// <summary>The leg's stiffness over an intact one's by its state: the cracked factor once cracked, 0 broken or off. The
        /// contact law flies it on the tube's own stiffnesses (p7g-legs 1.3).</summary>
        public double StiffnessFactor(int leg) =>
            (_flags[leg] & (LegFlags.Broken | LegFlags.Detached)) != 0 ? 0 : (_flags[leg] & LegFlags.Cracked) != 0 ? _modulus[leg] * _spec.CrackedFactor : _modulus[leg];

        /// <summary>The leg's drawn modulus over the nominal tube's (its leg.stiffness draw, 2.9; 1 without a spread): what its
        /// buckling and sway loads scale by.</summary>
        public double Modulus(int leg) => _modulus[leg];

        /// <summary>The leg's drawn play in its socket, rad (the whole clearance; 0 without the sockets' play).</summary>
        public double Play(int leg) => _play[leg];

        /// <summary>The leg's drawn friction (its clamp.friction draw), and the kinetic value its socket's seat slides at beside it, the
        /// draw times FrictionKinetic over Friction (w26-contact-step 1.2; 0 without a kinetic value).</summary>
        public double Friction(int leg) => _friction[leg];
        public double KineticFriction(int leg) => _kinetic[leg];

        /// <summary>The leg spring's rest moved by the leg's give: along the leg (the bow's shortening less the clamp's slip,
        /// m) and across it at the foot by the jaws' turn (body, m). The set and the twist move the leg's shapes instead
        /// (p7g-legs 1.3, design 8).</summary>
        public double AxialOffset(int leg) => _bow[leg] - _slip[leg];
        public Double3 LateralOffset(int leg) => _jaw[leg];

        /// <summary>Whether the leg's give has moved its spring's rest at all (an intact leg's spring flies as without the law,
        /// bit for bit).</summary>
        public bool Moved(int leg) => _bow[leg] != 0 || _slip[leg] != 0 || _jaw[leg].X != 0 || _jaw[leg].Z != 0;

        /// <summary>The leg's set as the rotation of its shapes about its clamp's edge (body rotation vector, rad): the bend
        /// turns the foot along it, the twist about the leg (design 8).</summary>
        public Double3 SetRotation(int leg) => new Double3(-_bend[leg].Z, _twist[leg], _bend[leg].X);

        /// <summary>How the leg's T-joint let its skid go (TJointSlip or TJointFracture; Bending for a frame leg's tube parted at
        /// its socket's edge, p7g-legs model 54), or 0 while it holds.</summary>
        public LegMode SkidMode(int leg) => _skidMode[leg];

        /// <summary>Whether the leg's T-joint is off its tube and stays on the skid: its socket broke, or the tube parted at the
        /// socket's edge (a frame leg, model 54).</summary>
        public bool TJointOffTube(int leg) => _skidMode[leg] == LegMode.TJointFracture || _skidMode[leg] == LegMode.Bending;

        /// <summary>
        /// Whether the leg sways as its skid's frame along the skid (p7g-legs, model 54): with the frame in the law's data, it and
        /// the other leg on its skid both on and both T-joints holding the skid. A broken or detached leg, or a T-joint that let
        /// its skid go, breaks the frame: its sibling is a cantilever both ways again.
        /// </summary>
        public bool Frame(int leg) => _spec.FrameTopShare > 0 && Holds(leg) && Holds(_spec.Sibling[leg]);

        bool Holds(int leg) => (_flags[leg] & (LegFlags.Broken | LegFlags.Detached | LegFlags.SkidLoose)) == 0;

        /// <summary>The frame's sway in the leg's set (rad, about body x as the bend's z): the part of its tube's turn about the
        /// clamp that carries its T-joint square, so its skid half moves without pitching (p7g-legs, model 54); 0 for a
        /// cantilever's set.</summary>
        public double Sway(int leg) => _sway[leg];

        /// <summary>The rotation its skid half turns by (body rotation vector, rad): the set's without the frame's sway, about the
        /// leg's bore where the tube's turn carries it (ContactModel).</summary>
        public Double3 HalfRotation(int leg) => new Double3(-(_bend[leg].Z - _sway[leg]), _twist[leg], _bend[leg].X);

        /// <summary>A frame leg's moment at its socket's edge in the last step, N·m (0 for a cantilever).</summary>
        public double FootMoment(int leg) => _footMoment[leg];

        /// <summary>The share of the step's load that a leg carried as it broke: what its edge, its printed socket or its T-joint held over the
        /// moment that broke it (w27-pilot-flight 1.14: what its piece leaves with). 0 while it holds, and where it slid out of its clamp or its
        /// skid out of its bore: a slip lets the load down over its grip, a break lets go of it at once.</summary>
        public double Carried(int leg) => _carried[leg];

        /// <summary>The jaws' friction at the foot, μ·P·D over the lever (N), and their bed (N/m; 0 rigid).</summary>
        public double JawFriction(int leg) => _jawFriction[leg];
        public double JawStiffness => _jawStiffness;

        /// <summary>
        /// A leg bent before the flight's first step (the scenarios' damaged builds; a flight never calls it): its set, the
        /// bend (x, z) and the twist (y) as Set returns them, and Set in its state. The contact model then moves its shapes.
        /// </summary>
        public void Preset(int leg, Double3 set)
        {
            _bend[leg] = new Double3(set.X, 0, set.Z);
            _twist[leg] = set.Y;
            if (set.X != 0 || set.Y != 0 || set.Z != 0) _flags[leg] |= LegFlags.Set;
        }

        /// <summary>A leg off before the flight's first step (the scenarios' builds missing a leg; a flight never calls it).</summary>
        public void Remove(int leg) => _flags[leg] |= LegFlags.Detached;

        /// <summary>The bow's moment at the leg's clamp now, as the lateral vector it bends the foot toward (body), N·m.</summary>
        public Double3 BowMomentVector(int leg, double axial)
        {
            if (!(_bow[leg] > 0)) return default;
            double p = axial < _buckling[leg] ? axial : _buckling[leg];
            if (!(p > 0)) return default;
            return _bowDir[leg] * (BowMoment * p * DetMath.Sqrt(_bow[leg] * _spec.FreeLength / BowShortening));
        }

        /// <summary>The leg's drawn capacities (for the harness and the tests): the clamp's edge's first yield unloaded,
        /// σ_y·I/(c·K_t), N·m; the moment the tube parts at unloaded, N·m; the buckling load, N; the clamp's pull and twist,
        /// N and N·m; the T-joint's skid slip, N, and socket, N·m.</summary>
        public double CrackMoment(int leg) => _yieldMoment[leg] / _edge[leg];

        /// <summary>The clamp's edge's first yield under an axial load, (1 − |P|/(σ_y·A))·σ_y·I/(c·K_t), N·m.</summary>
        public double CrackMoment(int leg, double axial) => _yieldMoment[leg] * (1 - DetMath.Abs(axial) / _squash[leg]) / _edge[leg];
        public double PartingMoment(int leg) => PartingRatio(leg, 0) * YieldMoment(leg);

        /// <summary>The section's first yield, σ_y·I/c, unloaded and under an axial load, N·m (w9 2.6: the set starts there; the
        /// clamp edge's K_t lowers only the edge's own local yield, the crack).</summary>
        public double YieldMoment(int leg) => _yieldMoment[leg];
        public double YieldMoment(int leg, double axial) => _yieldMoment[leg] * (1 - DetMath.Abs(axial) / _squash[leg]);
        /// <summary>The nominal tube's buckling load, N (each leg's is it times Modulus(leg)).</summary>
        public double BucklingLoad => _spec.BucklingLoad;
        public double ClampSlip(int leg) => _slipForce[leg];
        public double ClampTwist(int leg) => _twistMoment[leg];
        public double SkidSlip(int leg) => _skidSlip[leg];
        public double SocketMoment(int leg) => _socketMoment[leg];

        /// <summary>
        /// A separate leg's printed socket's strength at its root, bending the foot toward way (body, across the leg, any length), N·m
        /// (w26-contact-step 1.16, D-164): the drawn strength across the print's layers over the box's corner's stress per unit
        /// moment, |w_a|/S_a + |w_b|/S_b, w_a along its arm and w_b across it, each S the box's section modulus less the tube's bore
        /// that way. +∞ for none (a T-joint's leg, or a socket without the print's strength).
        /// </summary>
        public double SocketMoment(int leg, Double3 way)
        {
            if (!(_socketStrength[leg] < double.PositiveInfinity)) return double.PositiveInfinity;
            Double3 axis = _socketAxis[leg];
            double a = DetMath.Abs(way.X * axis.X + way.Z * axis.Z), b = DetMath.Abs(way.Z * axis.X - way.X * axis.Z);
            return _socketStrength[leg] * DetMath.Sqrt(a * a + b * b) / (a / _socketAlongModulus[leg] + b / _socketAcrossModulus[leg]);
        }

        /// <summary>The socket's root's lever over the clamp's edge's, (L + h)/L, h the drawn box's height (1 for a T-joint's leg): the
        /// moment there over the edge's for a force across the foot.</summary>
        public double RootFactor(int leg) => _rootFactor[leg];
        public double Lever(int leg) => _spec.Clamp[leg].Y - _spec.Foot[leg].Y;

        // m* at axial share s, over the section's yield: the first of the kink and the ratio where the section's curvature
        // κ_y·g(m) reaches the edge's tearing curvature ε_b/(K_t·c) (w9 2.6: the section's own moment–curvature law; K_t only on
        // the edge's local strain).
        double PartingRatio(int leg, double s)
        {
            double f = _shape * (1 + s), ky = _yieldMoment[leg] * (1 - s) / _ei[leg], g = _partCurvature[leg] / ky;
            double tear = CurvatureMoment(f, g);
            return tear < _kink[leg] ? tear : _kink[leg];
        }

        // The moment ratio at which the set's law reaches the curvature ratio g, m = f − (f − 1)·g^(−1/p), p = max(½, f − 1): the
        // rectangle's f − (f − 1)/g² up to its shape factor 1.5 (1.16).
        static double CurvatureMoment(double f, double g)
        {
            double a = f - 1;
            if (!(a > 0.5)) return f - a / (g * g);
            return f - a * DetMath.Exp(-DetMath.Log(g) / a);
        }

        /// <summary>
        /// The hinge's rotation to its tear, rad (w9 2.6): past the kink or the edge's tearing curvature (1.16) the fold is a plastic
        /// hinge about one diameter long (assumed: a tube's local buckle spans about its diameter), so the edge's strain K_t·(θ/D)·c
        /// reaches ε_b at θ = ε_b·D/(K_t·c), 0.16 rad nominal on the 6 × 1 mm 6061 tube (0.08–0.28 over the bounds). Until then the
        /// folded leg stays on, bent.
        /// </summary>
        public double TearRotation(int leg) => _partCurvature[leg] * _spec.OuterDiameter;

        /// <summary>A skid hanging from this leg's T-joint folded past its hinge's tear (TearRotation) at the bore (w9 2.6): the skid
        /// tears there and the T-joint lets it go (SkidLoose, SkidFold), so the skid leaves (ContactModel.Restructure). The skid is
        /// one piece in the build, so the holder's own half leaves with it (left out: a tear that keeps the holder's half).</summary>
        public void TearSkid(int leg, StepEvents events, in FlightEvent cause, double load, double capacity, double speed)
        {
            if ((_flags[leg] & LegFlags.SkidLoose) != 0) return;
            _flags[leg] |= LegFlags.SkidLoose;
            _skidMode[leg] = LegMode.SkidFold;
            Emit(events, EventKind.SkidLoose, leg, LegMode.SkidFold, cause, load, capacity, speed);
        }

        // The fold past the kink (w9 2.6): the hinge holds the kink's moment (an upper bound: a real kink's moment falls as it
        // folds), and the foot's move Δ past `done` that brings the edge's demand to it, h(Δ) = held + min(λ·k·(done + Δ),
        // λ·relievable) + selfMove·(done + Δ) + P·min(done + Δ, δ) − M, increasing in Δ; NaN when even the move left to the
        // tear, `left`, cannot (the edge tears).
        static double FoldMove(double held, double moment, double kg, double lever, double relievable, double pd, double dway, double selfMove,
            double done, double left)
        {
            if (!(left > 0) || !(FoldExcess(left, held, moment, kg, lever, relievable, pd, dway, selfMove, done) >= 0)) return double.NaN;
            if (!(FoldExcess(0, held, moment, kg, lever, relievable, pd, dway, selfMove, done) < 0)) return 0;
            double lo = 0, hi = left;
            for (int n = 0; n < Bisections; n++)
            {
                double mid = lo + (hi - lo) / 2;
                if (FoldExcess(mid, held, moment, kg, lever, relievable, pd, dway, selfMove, done) < 0) lo = mid;
                else hi = mid;
            }
            return hi;
        }

        static double FoldExcess(double d, double held, double moment, double kg, double lever, double relievable, double pd, double dway,
            double selfMove, double done)
        {
            double move = done + d, give = lever * kg * move, cap = lever * relievable, straight = move < dway ? move : dway;
            return held + (give < cap ? give : cap) + selfMove * move + pd * straight - moment;
        }

        /// <summary>
        /// One leg's step: its loads in, what its give relieves out, and its events (Part the leg's, or its T-joint's, Index
        /// the LegMode; A the load, B the capacity it passed, C the touch's closing speed). cause carries the contact that
        /// loads it most (its object, shape, material, surface and point).
        /// </summary>
        public void Step(int leg, in LegLoads loads, out LegRelief relief, StepEvents events, in FlightEvent cause, double speed)
        {
            relief = default;
            ref LegFlags flags = ref _flags[leg];
            _moment[leg] = 0;
            if ((flags & (LegFlags.Broken | LegFlags.Detached)) != 0) return;
            double p = loads.LawAxial + loads.ShapeAxial;

            // The clamp: the pull and the twist on the jaws' friction circle (a skid hanging from this T-joint twists it too).
            double pull = p < 0 ? -p : 0, twist = loads.Twist + loads.FootCouple.Y, slipCap = _slipForce[leg], twistCap = _twistMoment[leg];
            double q = pull / slipCap * (pull / slipCap) + twist / twistCap * (twist / twistCap);
            if (q > 1)
            {
                double keep = 1 / DetMath.Sqrt(q);
                double over = DetMath.Abs(twist) * (1 - keep);
                if (over > 0 && loads.TwistStiffness > 0)
                {
                    double turn = (twist > 0 ? over : -over) / loads.TwistStiffness;
                    _twist[leg] += turn;
                    relief.Twist = turn;
                    relief.Any = true;
                    // A twist set when the twist is the jaws' larger share; a pull's slip turns them by its own small share.
                    if (DetMath.Abs(twist) / twistCap >= pull / slipCap)
                    {
                        flags |= LegFlags.Twisted | LegFlags.Set;
                        if (!_turning[leg]) Emit(events, EventKind.LegSet, leg, LegMode.ClampTwist, cause, DetMath.Abs(twist), keep * DetMath.Abs(twist), speed);
                        _turning[leg] = true;
                    }
                }
                double excess = pull * (1 - keep);
                if (excess > 0)
                {
                    _slip[leg] += excess / loads.AxialStiffness;
                    double law = loads.LawAxial < 0 ? -loads.LawAxial : 0;
                    relief.Axial -= excess < law ? excess : law;
                    relief.Any = true;
                    if (_slip[leg] > _spec.GripLength)
                    {
                        flags |= LegFlags.Detached;
                        Emit(events, EventKind.LegDetached, leg, LegMode.ClampSlip, cause, pull, keep * pull, speed);
                        return;
                    }
                }
            }
            else _turning[leg] = false;

            // Buckling: the bow takes the excess shortening past the buckling load, and gives it back as the load falls.
            if (p > _buckling[leg] || _bow[leg] > 0)
            {
                double was = _bow[leg], now = was + (p - _buckling[leg]) / loads.AxialStiffness;
                if (!(now > 0)) now = 0;
                if (now != was)
                {
                    if (!(was > 0))
                    {
                        // The bow's way: across the skid (body x), the way the leg already leans, else outward.
                        double lean = loads.LawLateral.X * Lever(leg) + loads.ShapeMoment.X;
                        double side = lean > 0 ? 1 : lean < 0 ? -1 : _spec.Foot[leg].X >= 0 ? 1 : -1;
                        _bowDir[leg] = new Double3(side, 0, 0);
                    }
                    double take = (now - was) * loads.AxialStiffness;
                    double law = loads.LawAxial > 0 ? loads.LawAxial : 0;
                    relief.Axial += take < law ? take : law;
                    relief.Any = true;
                    _bow[leg] = now;
                }
                if (now > 0) flags |= LegFlags.Bowed;
                else flags &= ~LegFlags.Bowed;
            }

            // The jaws (p7g-legs 1.3, design 3): their bed in parallel with their friction, held until the force across the
            // foot less the bed's own passes the friction couple over the lever (μ·P·D/L), then turning so that it is that
            // couple: Δ = (|r| − F_f)/(k + k_j) along r = F − k_j·u_j, k the side give's chain with the jaws held. The turn
            // moves the side spring's rest (LateralOffset); the friction's work is the joint's damping, never a tuned ζ.
            // The axial load on the deflected tube (P·δ, 1.3) loads the jaws and the edge with the force across.
            double carried = p < _buckling[leg] ? p : _buckling[leg];
            Double3 pDelta = loads.Deflection * carried;
            Double3 lateral = loads.LawLateral;
            _footMoment[leg] = 0;
            if (_jawStiffness > 0 && loads.Frame) FrameJaws(leg, loads, pDelta, ref lateral, ref relief);
            else if (_jawStiffness > 0)
            {
                double kc = loads.LawTouching ? Restoring(loads.LateralStiffness) : 0;
                Double3 r = lateral + pDelta * (1 / Lever(leg)) - _jaw[leg] * _jawStiffness;
                double size = r.Length();
                if (size > _jawFriction[leg])
                {
                    double delta = (size - _jawFriction[leg]) / (kc + _jawStiffness);
                    Double3 e = r * (1 / size);
                    _jaw[leg] = _jaw[leg] + e * delta;
                    if (kc > 0)
                    {
                        relief.Lateral = relief.Lateral + e * (kc * delta);
                        relief.Any = true;
                        lateral = lateral - e * (kc * delta);
                    }
                }
            }

            // The clamp's edge: the moment's lateral vector (the force across, the axial load on the deflection, the tube shapes',
            // the bow's and a hanging skid's couple), the section under its axial load.
            Double3 bow = BowMomentVector(leg, p);
            Double3 couple = new Double3(loads.FootCouple.Z, 0, -loads.FootCouple.X);
            if (loads.Frame)
            {
                // A frame leg (p7g-legs, model 54): its clamp's edge and its socket's, then the T-joint with the socket's moment.
                if (FrameEdges(leg, ref flags, loads, ref relief, lateral, pDelta, carried, bow, loads.ShapeMoment + couple, events, cause, speed,
                    out double footZ))
                    return;
                if ((flags & LegFlags.SkidLoose) != 0) return;
                TJoint(leg, ref flags, DetMath.Abs(loads.SkidAxial), (new Double3(lateral.X * _spec.SocketLever, 0, footZ) + couple).Length(), events, cause, speed);
                return;
            }
            Double3 mu = lateral * Lever(leg) + pDelta + loads.ShapeMoment + bow + couple;
            double m = mu.Length();
            _moment[leg] = m;
            double s = DetMath.Abs(carried) / _squash[leg];
            if (s > 0.999) s = 0.999;
            // The edge's first local yield (its K_t) cracks it; the section yields, sets and is lost by its own law (w9 2.6).
            double mc = _yieldMoment[leg] * (1 - s), f = _shape * (1 + s), edge = mc / _edge[leg];
            LegMode mode = bow.Length() * 2 >= m ? LegMode.Buckling : LegMode.Bending;
            if (m >= edge && (flags & LegFlags.Cracked) == 0)
            {
                flags |= LegFlags.Cracked;
                Emit(events, EventKind.LegCracked, leg, mode, cause, m, edge, speed);
            }
            // A separate leg's printed socket (1.16, D-164): the clamp edge's moment at which its root cracks in this moment's way. It
            // is judged on the moment the tube carries: the step's own while the tube is elastic, else the section's after its set
            // has relieved it, which also bounds a bow's moment by the section's capacity (∞ for none).
            double hold = m > 0 ? SocketMoment(leg, mu) / _rootFactor[leg] : double.PositiveInfinity;
            if (m > _envelope[leg] * mc)
            {
                double env = _envelope[leg], top = PartingRatio(leg, s), lim = hold / mc;
                // The section carries at most its parting or the socket's hold, whichever is less.
                bool socket = lim < top;
                double cap = socket ? lim : top;
                Double3 way = mu * (1 / m);
                double relievable = 0;
                double kl = Restoring(loads.LateralStiffness), lever = Lever(leg);
                if (loads.LawTouching && kl > 0)
                {
                    relievable = Double3.Dot(lateral, way);
                    if (!(relievable > 0)) relievable = 0;
                }
                // θ_p per unit of κ_c·L, and the foot's move θ_p·L per κ_c·L²: the set turns the leg's shapes rigidly about the
                // clamp's edge (design 8), so its foot moves θ_p·L (1.2's spring rest moved δ_p, the curvature's own offset).
                double kc = mc / _ei[leg], r0 = RotationRatio(env, f), d0 = r0, scale = kc * lever * lever;
                // The set straightens the tube's deflection by the foot's move too, which takes P·δ off (at most δ that way).
                double pd = carried > 0 ? carried : 0, dway = Double3.Dot(loads.Deflection, way);
                if (!(dway > 0)) dway = 0;
                if (!(cap > env) || Excess(cap, mc, m, kl, lever, relievable, scale, d0, f, pd, dway) < 0)
                {
                    double last = RotationRatio(cap, f) - r0;
                    if (last > 0) _bend[leg] = _bend[leg] + way * (last * kc * lever);
                    if (cap > env) _envelope[leg] = cap;
                    if (socket)
                    {
                        // The tube carries the socket's hold: the socket cracks at its root and the tube leaves with its set.
                        if (last > 0)
                        {
                            flags |= LegFlags.Set;
                            if (!_flowing[leg]) Emit(events, EventKind.LegSet, leg, mode, cause, m, env * mc, speed);
                        }
                        flags |= LegFlags.Detached;
                        _carried[leg] = DetMath.Min(hold / m, 1);
                        Emit(events, EventKind.LegDetached, leg, LegMode.SocketFracture, cause, m * _rootFactor[leg], hold * _rootFactor[leg], speed);
                        return;
                    }
                    // Past the kink or the edge's tearing curvature the leg folds at a hinge and stays on, bent, until the hinge
                    // tears (w9 2.6; 1.16: a tear first folds too).
                    double done = last > 0 ? last * scale : 0;
                    double fold = FoldMove(top * mc, m, kl, lever, relievable, pd, dway, 0, done, (TearRotation(leg) - _hinge[leg]) * lever);
                    if (double.IsNaN(fold))
                    {
                        flags |= LegFlags.Broken;
                        _carried[leg] = DetMath.Min(top * mc / m, 1);
                        Emit(events, EventKind.LegBroken, leg, mode, cause, m, top * mc, speed);
                        return;
                    }
                    _hinge[leg] += fold / lever;
                    _bend[leg] = _bend[leg] + way * (fold / lever);
                    double total = done + fold;
                    if (relievable > 0 && total > 0)
                    {
                        double give = relievable / kl, move = total < give ? total : give;
                        relief.Lateral = relief.Lateral + way * (kl * move);
                        relief.Any = true;
                    }
                    flags |= LegFlags.Set;
                    if (!_flowing[leg]) Emit(events, EventKind.LegSet, leg, mode, cause, m, env * mc, speed);
                    _flowing[leg] = true;
                    goto Joint;
                }
                double lo = env, hi = cap;
                for (int n = 0; n < Bisections; n++)
                {
                    double mid = lo + (hi - lo) / 2;
                    if (Excess(mid, mc, m, kl, lever, relievable, scale, d0, f, pd, dway) < 0) lo = mid;
                    else hi = mid;
                }
                double grown = (RotationRatio(hi, f) - d0) * scale;
                if (relievable > 0)
                {
                    // This step's force relieved by the foot's move, at most what the spring carries that way; from the next
                    // step the shapes have moved and the held foot's anchor with them (ContactModel).
                    double give = relievable / kl;
                    double move = grown < give ? grown : give;
                    if (move > 0)
                    {
                        relief.Lateral = relief.Lateral + way * (kl * move);
                        relief.Any = true;
                    }
                }
                _bend[leg] = _bend[leg] + way * ((RotationRatio(hi, f) - r0) * kc * lever);
                _envelope[leg] = hi;
                flags |= LegFlags.Set;
                if (!_flowing[leg]) Emit(events, EventKind.LegSet, leg, mode, cause, m, env * mc, speed);
                _flowing[leg] = true;
            }
            else
            {
                _flowing[leg] = false;
                if (m > hold)
                {
                    // The tube elastic, its whole moment on the socket.
                    flags |= LegFlags.Detached;
                    _carried[leg] = DetMath.Min(hold / m, 1);
                    Emit(events, EventKind.LegDetached, leg, LegMode.SocketFracture, cause, m * _rootFactor[leg], hold * _rootFactor[leg], speed);
                    return;
                }
            }

            // The T-joint: the skid's slip in its bore, the socket's break.
            Joint:
            if ((flags & LegFlags.SkidLoose) != 0) return;
            TJoint(leg, ref flags, DetMath.Abs(loads.SkidAxial), (lateral * _spec.SocketLever + couple).Length(), events, cause, speed);
        }

        // The T-joint: the skid's slip in its bore along it, the socket's break across its layers under its moment.
        void TJoint(int leg, ref LegFlags flags, double along, double socket, StepEvents events, in FlightEvent cause, double speed)
        {
            if (along > _skidSlip[leg])
            {
                flags |= LegFlags.SkidLoose;
                _skidMode[leg] = LegMode.TJointSlip;
                Emit(events, EventKind.SkidLoose, leg, LegMode.TJointSlip, cause, along, _skidSlip[leg], speed);
            }
            else if (socket > _socketMoment[leg])
            {
                flags |= LegFlags.SkidLoose;
                _carried[leg] = DetMath.Min(_socketMoment[leg] / socket, 1);
                _skidMode[leg] = LegMode.TJointFracture;
                Emit(events, EventKind.SkidLoose, leg, LegMode.TJointFracture, cause, socket, _socketMoment[leg], speed);
            }
        }

        // The give across a turn or a set relieves (p7g-legs 1.4): a restoring one's; on its lever past the sway load a leg's give
        // is negative, a vault that a move of the foot's rest does not relieve (the bow takes the load past it), so none, as 1.3's
        // give clamped at 0 had it.
        static double Restoring(double k) => k > 0 ? k : 0;

        // The clamp's share of a frame leg's foot force along the skid, as a lever over the foot's (p7g-legs, model 54):
        // (r_t·L + e·j)/λ, λ the foot's lever (the clamp's edge to the ground), L the free length, e = λ − L the T-joint's height
        // and j the column's share of the T-joint's own moment; the socket's (r_b·L − e·j)/λ. They keep the cantilever's
        // λ·F at j = 1, r_t = 1 (β = 0) and part L·F evenly as the joint grows rigid.
        double TopLever(int leg) => (_spec.FrameTopShare * _spec.FreeLength + (Lever(leg) - _spec.FreeLength) * _spec.FrameJointShare) / Lever(leg);
        double FootLever(int leg) => ((1 - _spec.FrameTopShare) * _spec.FreeLength - (Lever(leg) - _spec.FreeLength) * _spec.FrameJointShare) / Lever(leg);

        // A frame leg's jaws (p7g-legs, model 54): as the cantilever's, but along the skid they hold the clamp's share of the
        // sway (its moment over the lever, scaled by the top's lever share ρ_t), and a turn of the jaws there moves the foot by
        // ρ_t of the cantilever's (reciprocity), so their bed's force at the foot that way is k_j/ρ_t in the scaled units.
        void FrameJaws(int leg, in LegLoads loads, Double3 pDelta, ref Double3 lateral, ref LegRelief relief)
        {
            double top = TopLever(leg);
            double kx = loads.LawTouching ? Restoring(loads.LateralStiffness) : 0, kz = loads.LawTouching ? Restoring(loads.FrameLateralStiffness) : 0;
            Double3 demand = lateral + pDelta * (1 / Lever(leg));
            Double3 r = new Double3(demand.X - _jaw[leg].X * _jawStiffness, 0, top * demand.Z - _jaw[leg].Z * _jawStiffness / top);
            double size = r.Length();
            if (!(size > _jawFriction[leg])) return;
            Double3 e = r * (1 / size);
            double along = (kx + _jawStiffness) * e.X * e.X + (top * kz + _jawStiffness / top) * e.Z * e.Z;
            double delta = (size - _jawFriction[leg]) / along;
            _jaw[leg] = _jaw[leg] + e * delta;
            if (!(kx > 0 || kz > 0)) return;
            Double3 off = new Double3(kx * e.X * delta, 0, kz * e.Z * delta);
            relief.Lateral = relief.Lateral + off;
            relief.Any = true;
            lateral = lateral - off;
        }

        // A frame leg's two edges (p7g-legs, model 54): the clamp's and its T-joint socket's. Along the skid (body z) the sway's
        // moment parts between them by the frame's statics: the clamp's ρ_t·λ·F_z + r_t·P·δ_z less the self-stress k_r·(θ_t −
        // θ_b) their plastic turns leave, the socket's ρ_b·λ·F_z + r_b·P·δ_z plus it; across the skid the clamp carries it all,
        // as a cantilever's (with the tube's shapes, the bow and a hanging half's couple). Each edge cracks at its first yield
        // and yields by the tube's moment–curvature law spread over its own share of the lever (ρλ, its falling moment's length;
        // along a way between the planes, the lever's share Λ = w_x² + ρ_t·w_z²), its plastic turn θ moving the foot by ρλ·θ
        // (reciprocity) and turning the tube about the clamp by ρ·θ, which carries the skid half square (the sway). The tube
        // parts at either edge by the strain law; at the socket it lets its skid half go (SkidLoose, Bending: the T-joint stays
        // on the skid). Its events name the leg for the clamp's edge, the T-joint for the socket's. True when the tube parted at
        // the clamp (the leg's law stops).
        bool FrameEdges(int leg, ref LegFlags flags, in LegLoads loads, ref LegRelief relief, Double3 lateral, Double3 pDelta, double carried,
            Double3 bow, Double3 others, StepEvents events, in FlightEvent cause, double speed, out double footZ)
        {
            double lever = Lever(leg), top = TopLever(leg), foot = FootLever(leg), rt = _spec.FrameTopShare, kr = _spec.FrameSelfStiffness;
            double kx = Restoring(loads.LateralStiffness), kz = Restoring(loads.FrameLateralStiffness);
            double self = kr * (_topTurn[leg] - _footTurn[leg]);
            Double3 mu = new Double3(lateral.X * lever + pDelta.X, 0, top * lever * lateral.Z + rt * pDelta.Z - self) + bow + others;
            double m = mu.Length();
            _moment[leg] = m;
            double s = DetMath.Abs(carried) / _squash[leg];
            if (s > 0.999) s = 0.999;
            double mc = _yieldMoment[leg] * (1 - s), f = _shape * (1 + s), kc = mc / _ei[leg], pd = carried > 0 ? carried : 0, edge = mc / _edge[leg];
            LegMode mode = bow.Length() * 2 >= m ? LegMode.Buckling : LegMode.Bending;
            if (m >= edge && (flags & LegFlags.Cracked) == 0)
            {
                flags |= LegFlags.Cracked;
                Emit(events, EventKind.LegCracked, leg, mode, cause, m, edge, speed);
            }
            if (m > _envelope[leg] * mc)
            {
                double env = _envelope[leg], partAt = PartingRatio(leg, s);
                Double3 way = mu * (1 / m);
                double wz2 = way.Z * way.Z, wx2 = 1 - wz2, share = wx2 + top * wz2;
                double kg = (kx * wx2 + kz * top * top * wz2) / share, relievable = 0;
                if (loads.LawTouching && kg > 0)
                {
                    relievable = lateral.X * way.X + top * lateral.Z * way.Z;
                    if (!(relievable > 0)) relievable = 0;
                }
                double r0 = RotationRatio(env, f), scale = kc * lever * lever * share * share, selfMove = kr * wz2 / (lever * share);
                double dway = Double3.Dot(loads.Deflection, way), pshare = pd * (wx2 + rt * wz2);
                if (!(dway > 0)) dway = 0;
                if (!(partAt > env) || FrameExcess(partAt, mc, m, kg, lever, relievable, scale, r0, f, pshare, dway, selfMove) < 0)
                {
                    double last = RotationRatio(partAt, f) - r0;
                    if (last > 0) TopTurn(leg, way, last * kc * lever * share, top);
                    if (partAt > env) _envelope[leg] = partAt;
                    // Past the kink or the tearing curvature it folds (w9 2.6, 1.16, as the cantilever's): the foot's move per hinge
                    // turn is λ·Λ.
                    double done = last > 0 ? last * scale : 0, unit = lever * share;
                    double fold = FoldMove(partAt * mc, m, kg, lever, relievable, pshare, dway, selfMove, done, (TearRotation(leg) - _hinge[leg]) * unit);
                    if (double.IsNaN(fold))
                    {
                        flags |= LegFlags.Broken;
                        _carried[leg] = DetMath.Min(partAt * mc / m, 1);
                        Emit(events, EventKind.LegBroken, leg, mode, cause, m, partAt * mc, speed);
                        footZ = 0;
                        return true;
                    }
                    _hinge[leg] += fold / unit;
                    TopTurn(leg, way, fold / unit, top);
                    double total = done + fold;
                    if (relievable > 0 && total > 0)
                    {
                        double give = relievable / kg, move = total < give ? total : give, t = move / share;
                        Double3 off = new Double3(kx * way.X * t, 0, kz * top * way.Z * t);
                        relief.Lateral = relief.Lateral + off;
                        relief.Any = true;
                        lateral = lateral - off;
                    }
                    flags |= LegFlags.Set;
                    if (!_flowing[leg]) Emit(events, EventKind.LegSet, leg, mode, cause, m, env * mc, speed);
                    _flowing[leg] = true;
                    goto Socket;
                }
                double lo = env, hi = partAt;
                for (int n = 0; n < Bisections; n++)
                {
                    double mid = lo + (hi - lo) / 2;
                    if (FrameExcess(mid, mc, m, kg, lever, relievable, scale, r0, f, pshare, dway, selfMove) < 0) lo = mid;
                    else hi = mid;
                }
                double grown = (RotationRatio(hi, f) - r0) * scale;
                if (relievable > 0)
                {
                    // The force the foot's move relieves: the spring's across each way on the move's (λ·w_x, ρ_t·λ·w_z)·θ, at
                    // most what it carries that way (the cantilever's rule).
                    double give = relievable / kg, move = grown < give ? grown : give;
                    if (move > 0)
                    {
                        double t = move / share;
                        Double3 off = new Double3(kx * way.X * t, 0, kz * top * way.Z * t);
                        relief.Lateral = relief.Lateral + off;
                        relief.Any = true;
                        lateral = lateral - off;
                    }
                }
                TopTurn(leg, way, (RotationRatio(hi, f) - r0) * kc * lever * share, top);
                _envelope[leg] = hi;
                flags |= LegFlags.Set;
                if (!_flowing[leg]) Emit(events, EventKind.LegSet, leg, mode, cause, m, env * mc, speed);
                _flowing[leg] = true;
            }
            else _flowing[leg] = false;

            // The socket's edge: along the skid only (across it the foot is free), its share and the self-stress now.
            Socket:
            footZ = foot * lever * lateral.Z + (1 - rt) * pDelta.Z + kr * (_topTurn[leg] - _footTurn[leg]);
            double mb = DetMath.Abs(footZ);
            _footMoment[leg] = mb;
            if (mb >= edge && (flags & LegFlags.Cracked) == 0)
            {
                flags |= LegFlags.Cracked;
                Emit(events, EventKind.LegCracked, leg, LegMode.Bending, cause, mb, edge, speed, true);
            }
            if (!(mb > _footEnvelope[leg] * mc))
            {
                _footFlowing[leg] = false;
                return false;
            }
            {
                double env = _footEnvelope[leg], partAt = PartingRatio(leg, s), sign = footZ > 0 ? 1 : -1, arm = foot * lever;
                double relievable = 0;
                if (loads.LawTouching && kz > 0)
                {
                    relievable = lateral.Z * sign;
                    if (!(relievable > 0)) relievable = 0;
                }
                double r0 = RotationRatio(env, f), scale = kc * arm * arm, selfMove = kr / arm, dz = loads.Deflection.Z * sign;
                if (!(dz > 0)) dz = 0;
                double pb = pd * (1 - rt);
                if (!(partAt > env) || FrameExcess(partAt, mc, mb, kz, arm, relievable, scale, r0, f, pb, dz, selfMove) < 0)
                {
                    double last = RotationRatio(partAt, f) - r0;
                    if (last > 0) FootTurn(leg, sign * last * kc * arm, foot);
                    if (partAt > env) _footEnvelope[leg] = partAt;
                    // Past the kink or the tearing curvature the socket's edge folds too (w9 2.6, 1.16); its foot's move per hinge
                    // turn is its own lever.
                    double done = last > 0 ? last * scale : 0;
                    double fold = FoldMove(partAt * mc, mb, kz, arm, relievable, pb, dz, selfMove, done, (TearRotation(leg) - _footHinge[leg]) * arm);
                    if (double.IsNaN(fold))
                    {
                        flags |= LegFlags.SkidLoose;
                        _carried[leg] = DetMath.Min(partAt * mc / mb, 1);
                        _skidMode[leg] = LegMode.Bending;
                        Emit(events, EventKind.SkidLoose, leg, LegMode.Bending, cause, mb, partAt * mc, speed);
                        return false;
                    }
                    _footHinge[leg] += fold / arm;
                    FootTurn(leg, sign * fold / arm, foot);
                    double total = done + fold;
                    if (relievable > 0 && total > 0)
                    {
                        double give = relievable / kz, move = total < give ? total : give;
                        relief.Lateral = relief.Lateral + new Double3(0, 0, sign * kz * move);
                        relief.Any = true;
                    }
                    flags |= LegFlags.Set;
                    if (!_footFlowing[leg]) Emit(events, EventKind.LegSet, leg, LegMode.Bending, cause, mb, env * mc, speed, true);
                    _footFlowing[leg] = true;
                    return false;
                }
                double lo = env, hi = partAt;
                for (int n = 0; n < Bisections; n++)
                {
                    double mid = lo + (hi - lo) / 2;
                    if (FrameExcess(mid, mc, mb, kz, arm, relievable, scale, r0, f, pb, dz, selfMove) < 0) lo = mid;
                    else hi = mid;
                }
                double grown = (RotationRatio(hi, f) - r0) * scale;
                if (relievable > 0)
                {
                    double give = relievable / kz, move = grown < give ? grown : give;
                    if (move > 0)
                    {
                        relief.Lateral = relief.Lateral + new Double3(0, 0, sign * kz * move);
                        relief.Any = true;
                    }
                }
                FootTurn(leg, sign * (RotationRatio(hi, f) - r0) * kc * arm, foot);
                _footEnvelope[leg] = hi;
                flags |= LegFlags.Set;
                if (!_footFlowing[leg]) Emit(events, EventKind.LegSet, leg, LegMode.Bending, cause, mb, env * mc, speed, true);
                _footFlowing[leg] = true;
            }
            return false;
        }

        // The clamp's plastic turn θ along way on a frame leg: the tube turns about the clamp by θ across the skid and by ρ_t·θ
        // along it (the foot's move over the lever), the latter the frame's sway; the hinge's own turn along it is θ·w_z.
        void TopTurn(int leg, Double3 way, double theta, double top)
        {
            double along = way.Z * theta * top;
            _bend[leg] = _bend[leg] + new Double3(way.X * theta, 0, along);
            _sway[leg] += along;
            _topTurn[leg] += way.Z * theta;
        }

        // The socket's plastic turn θ (signed along body z): the tube turns about the clamp by ρ_b·θ, all of it the sway.
        void FootTurn(int leg, double theta, double foot)
        {
            double along = theta * foot;
            _bend[leg] = _bend[leg] + new Double3(0, 0, along);
            _sway[leg] += along;
            _footTurn[leg] += theta;
        }

        // A frame edge's return mapping (p7g-legs, model 54): h(m) = m·M_c + min(λ·k·Δ, λ·relievable) + k_r·w²·Δ/(λΛ) + P·min(Δ, δ)
        // − M, Δ = (θ_p(m) − θ_p(m_env))·scale the foot's move along the way (the edge's lever λ, k the spring's give per move,
        // the self-stress per move), increasing in m. At w_z = 0 the cantilever's Excess, term for term.
        static double FrameExcess(double m, double mc, double moment, double kg, double lever, double relievable, double scale, double r0, double f,
            double pd, double dway, double selfMove)
        {
            double move = (RotationRatio(m, f) - r0) * scale, give = lever * kg * move, cap = lever * relievable;
            double straight = move < dway ? move : dway;
            return m * mc + (give < cap ? give : cap) + selfMove * move + pd * straight - moment;
        }

        /// <summary>The leg's moment at the clamp's edge in the last step, N·m (the record's leg_moment).</summary>
        public double Moment(int leg) => _moment[leg];

        /// <summary>A step in which the leg carries nothing (its tube a stub or gone, p7g-legs 1.3).</summary>
        public void Idle(int leg) => _moment[leg] = 0;

        // The set's return mapping: h(m) = m·M_c + min(L·k_l·Δ, L·relievable) + P·min(Δ, δ) − M, Δ = (θ_p(m) − θ_p(m_env))·L the
        // foot's move, increasing in m.
        static double Excess(double m, double mc, double moment, double kl, double lever, double relievable, double scale, double d0, double f,
            double pd, double dway)
        {
            double move = (RotationRatio(m, f) - d0) * scale, give = lever * kl * move, cap = lever * relievable;
            double straight = move < dway ? move : dway;
            return m * mc + (give < cap ? give : cap) + pd * straight - moment;
        }

        /// <summary>The set angle at the clamp per κ_c·L of a cantilever whose clamp carries m·M_c, its moment falling to 0 at
        /// the foot, κ/κ_c = (a/(f − m))^p, a = f − 1, p = max(½, a) (1.16): ∫ κ_p dx = (1/m)·[∫₁^m (a/(f − μ))^p dμ − (m² − 1)/2],
        /// the rectangle's 2(f − 1) − 2√((f − 1)(f − m)) at p = ½.</summary>
        public static double RotationRatio(double m, double f)
        {
            if (!(m > 1)) return 0;
            if (m > f) m = f;
            if (!(f - 1 > 0.5)) return (2 * (f - 1) - 2 * DetMath.Sqrt((f - 1) * (f - m)) - (m * m - 1) / 2) / m;
            return (PowerIntegral(f - 1, f - m) - (m * m - 1) / 2) / m;
        }

        /// <summary>The foot's offset per κ_c·L² from the same plastic curvature: ∫ κ_p·(L − x) dx = (1/m²)·[∫₁^m μ·(a/(f − μ))^p dμ −
        /// (m³ − 1)/3]; at p = ½ the rectangle's √(f − 1)·(2f(√(f − 1) − √(f − m)) − (2/3)((f − 1)^1.5 − (f − m)^1.5)).</summary>
        public static double OffsetRatio(double m, double f)
        {
            if (!(m > 1)) return 0;
            if (m > f) m = f;
            double a = f - 1, b = f - m;
            if (!(a > 0.5))
            {
                double ra = DetMath.Sqrt(a), rb = DetMath.Sqrt(b);
                return (ra * (2 * f * (ra - rb) - 2.0 / 3 * (a * ra - b * rb)) - (m * m * m - 1) / 3) / (m * m);
            }
            // μ = f − (f − μ): f·∫(a/(f − μ))^a dμ − a^a·∫(f − μ)^(1−a) dμ, the latter a²·(1 − (b/a)^(2−a))/(2 − a).
            double r = 2 - a, rest = b > 0 ? DetMath.Exp(r * DetMath.Log(b / a)) : 0;
            return (f * PowerIntegral(a, b) - a * a * (1 - rest) / r - (m * m * m - 1) / 3) / (m * m);
        }

        // ∫₁^m (a/(f − μ))^a dμ with b = f − m: a·(1 − (b/a)^q)/q, q = 1 − a, written −a·ℓ·(e^(qℓ) − 1)/(qℓ), ℓ = ln(b/a), so that it
        // runs through q = 0 (f = 2, where it is a·ln(a/b)); at b = 0 (m = f) a/q, unbounded from f = 2 on.
        static double PowerIntegral(double a, double b)
        {
            double q = 1 - a;
            if (!(b > 0)) return q > 0 ? a / q : double.PositiveInfinity;
            double l = DetMath.Log(b / a), x = q * l;
            double ratio = DetMath.Abs(x) < 0.01
                ? 1 + x * (1.0 / 2 + x * (1.0 / 6 + x * (1.0 / 24 + x * (1.0 / 120 + x * (1.0 / 720 + x / 5040)))))
                : (DetMath.Exp(x) - 1) / x;
            return -a * l * ratio;
        }

        // atSocket: a frame leg's socket edge (p7g-legs, model 54), named by the T-joint's part as the T-joint's own events are.
        void Emit(StepEvents events, EventKind kind, int leg, LegMode mode, in FlightEvent cause, double load, double capacity, double speed,
            bool atSocket = false)
        {
            FlightEvent e = cause;
            e.Kind = kind;
            e.Part = (ushort)(kind == EventKind.SkidLoose || atSocket ? _spec.TJointParts[leg] : _spec.Parts[leg]);
            e.Index = (byte)mode;
            e.A = load;
            e.B = capacity;
            e.C = speed;
            events.Add(e);
        }
    }
}
