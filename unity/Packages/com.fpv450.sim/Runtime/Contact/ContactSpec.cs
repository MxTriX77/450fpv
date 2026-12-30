using System;

namespace Fpv450.Sim.Contact
{
    /// <summary>What a drone contact shape does (drone.json's contacts.shapes[].role).</summary>
    public enum ContactRole : byte
    {
        /// <summary>A load-bearing sphere on a skid: the ground under it from SampleGround, objects through StaticContacts,
        /// carried by its corner's leg spring (PHB-05: load-bearing parts are spheres).</summary>
        Support = 0,

        /// <summary>A skid segment's capsule: objects only (crossings between the supports), carried by its corner's leg.</summary>
        Skid = 1,

        /// <summary>A frame part (an arm edge, a motor can, the stack, a pack, the payload, the spool, a leg tube): the ground
        /// and objects, with its own compliance in series with the material.</summary>
        Body = 2,

        /// <summary>A prop disc: strikes only (no force), its bounding sphere then a ring of capsules round its rim.</summary>
        Disc = 3,

        /// <summary>
        /// A prop blade's edge at rest (p7f-damage 1.3b, design 16, D-082): a capsule along one edge of one span segment of one
        /// blade, placed each Sense at the rotor's angle from the blade's state, carried like a body part while its rotor turns
        /// slower than ContactSpec.BladeRestSpeed (the strikes take a faster one). Its Stiffness and StiffnessUp are its mount's
        /// (the motor's), in series with the blade's own bending at the contact; DampingRatio is the blade's.
        /// </summary>
        Blade = 4,
    }

    /// <summary>
    /// One contact shape of the drone in body axes (DetMath.cs) at a loadout: a sphere (A = B) or a capsule A–B of
    /// Radius. Mass shapes are not contact shapes (review-physics P5): the arms are 25 × 6 mm plates, the skids carry
    /// spheres. A shape belongs to a mass part, whose name the log's events carry and whose legs-off fate it follows.
    /// </summary>
    public struct ContactShape
    {
        public string Name;

        /// <summary>The mass part it belongs to, an index into DroneSpec.Parts (and the mass model's parts).</summary>
        public int Part;

        public ContactRole Role;

        /// <summary>The leg's corner (Corners order) for supports, skids and discs; −1 otherwise.</summary>
        public int Corner;

        /// <summary>The drone side's contact material (DroneSpec.ContactMaterials), for the log and a later pairing table.</summary>
        public string Material;

        /// <summary>Body m: the core segment; a sphere and a disc's hub have A = B.</summary>
        public Double3 A, B;

        /// <summary>m: the sphere's or capsule's radius, or the disc's radius.</summary>
        public double Radius;

        /// <summary>A disc's half-thickness (the blade's), m; 0 otherwise.</summary>
        public double HalfThickness;

        /// <summary>A body shape's own series stiffness, N/m, and the damping ratio of that compliance; 0 for the others (the
        /// legs' spring carries supports and skids). Stiffness acts across body y (in the arm plane), StiffnessUp along it:
        /// a plate arm bends out of its plane far more easily (equal for a part without that difference). Along a contact
        /// normal n (body) the stiffness is 1/(n_y²/StiffnessUp + (1 − n_y²)/Stiffness).</summary>
        public double Stiffness, StiffnessUp, DampingRatio;
    }

    /// <summary>One row of assets-src/physics_materials.json: a world material as the drone's parts meet it.</summary>
    public struct MaterialRow
    {
        public string Name;
        public double StaticFriction, KineticFriction;

        /// <summary>N/m in series with the touching part's own; 0 for a rigid material (no stiffness_n_per_m in the file).</summary>
        public double Stiffness;

        /// <summary>The damping ratio of that compliance; 0 for a rigid material.</summary>
        public double DampingRatio;

        /// <summary>How a layer's Stiffness scales with a part's footprint (p7a-ground design 6); None for a row read per part as it stands.</summary>
        public AreaLaw AreaLaw;

        /// <summary>The layer's depth at which Stiffness was derived for the reference foot, m; 0 without an area law.</summary>
        public double AreaReferenceDepth;

        /// <summary>A slender member's Young's modulus for its cantilever bending (bark, deadwood), Pa; 0 for none.</summary>
        public double ElasticModulus;

        /// <summary>
        /// The row's wet block (Rain and Severe rain alike): the wet stiffness, its ratio to Stiffness, μs and μk, and the
        /// cohesive pull σ_a (Pa) with its release separation δ_a (m); every field 0 when HasWet is false.
        /// </summary>
        public bool HasWet;
        public double WetStiffnessRatio, WetStiffness, WetStaticFriction, WetKineticFriction, WetAdhesion, WetAdhesionRelease;
        /// <summary>What a blade meets (p7f-damage design 5): the face's indentation hardness, Pa, against the blade's (a harder
        /// face is a hard target and the blade yields, a softer one yields to it); the pressure it resists a blade carving it,
        /// Pa, 0 where the file's is null (a thin compliant row a blade passes without damage from it); and its density,
        /// kg/m³, the mass a carving blade flings.</summary>
        public double Hardness, CrushStrength, Density;

        /// <summary>The radius of the row's arrises a line bends over (its edge_radius_m), m; 0 where the file's is null (a
        /// row whose members are round, or homogenised: the fiber reads their own radius or skips them, p7d-tether 1.7).</summary>
        public double EdgeRadius;

        /// <summary>What a crown's twig shell of this row stands for (its crown block, w9-village-physics 2.3); null for none.</summary>
        public CrownRow Crown;

        public readonly bool Rigid => Stiffness == 0;
    }

    /// <summary>
    /// A crown row's twigs and leaves (physics_materials.json's twig.crown, each value labelled there; design.md 2.3). The twigs:
    /// their length per volume (m/m³), diameter, free length from their branch (m), green wood's rupture stress and modulus
    /// (Pa). The leaves: dry mass per area (kg/m²), dry matter content, work to shear (J/m), the edge's critical speed (m/s),
    /// the cleared cell (m), and each variant's leaf area density (m²/m³; a variant not listed, none).
    /// </summary>
    public sealed class CrownRow
    {
        public double TwigLength, TwigDiameter, TwigFreeLength, TwigRupture, TwigModulus;
        public double LeafMassPerArea, LeafDryMatter, LeafWork, LeafCriticalSpeed, LeafCell;
        public string[] Variants = new string[0];
        public double[] LeafAreaDensity = new double[0];

        /// <summary>A twig met by a part bearing at an arm spread evenly over its free length ℓ breaks at P = σZ/a after
        /// δ = 2σa²/(3Ed): the mean work to break it, W̄ = σ²Zℓ/(6Ed), J, and its mean deflection then, δ̄ = 2σℓ²/(9Ed), m
        /// (derived, Z = πd³/32).</summary>
        public double TwigWork => TwigRupture * TwigRupture * (3.141592653589793 * TwigDiameter * TwigDiameter * TwigDiameter / 32) * TwigFreeLength
            / (6 * TwigModulus * TwigDiameter);

        public double TwigReach => 2 * TwigRupture * TwigFreeLength * TwigFreeLength / (9 * TwigModulus * TwigDiameter);

        /// <summary>A leaf's fresh mass per area, kg/m² (dry over its dry matter content).</summary>
        public double LeafFreshMass => LeafMassPerArea / LeafDryMatter;

        /// <summary>A variant's leaf area density, m²/m³; 0 for one not listed.</summary>
        public double LeafAreaDensityOf(string variant)
        {
            int i = variant == null ? -1 : Array.IndexOf(Variants, variant);
            return i < 0 ? 0 : LeafAreaDensity[i];
        }
    }

    /// <summary>
    /// A compliant layer's area law (p7a-ground design 6): mat, a loose layer spreading the load 2:1 through its depth
    /// (k = E_m·A_s/D); punch, an elastic flat punch (k ∝ the footprint's equivalent diameter, Sneddon); winkler, a loose
    /// fill (k ∝ the footprint's area).
    /// </summary>
    public enum AreaLaw : byte { None = 0, Mat = 1, Punch = 2, Winkler = 3 }

    /// <summary>
    /// The flight's contact model inputs (p6-flight-core design 7): drone.json's contact shapes at the pilot's loadout,
    /// its thresholds, the legs' spring, and the physics materials table. Built by DroneSpec.BuildContacts; the flight
    /// keeps its own copy and the log header records every field, so a replay needs no file.
    /// </summary>
    public sealed class ContactSpec
    {
        /// <summary>StaticContacts' margin, m: at least the deepest stop less what a part needs to clear the shape
        /// (review-physics P2).</summary>
        public double Margin;

        /// <summary>A contact acceleration of the body over this ends the flight in a crash, m/s².</summary>
        public double CrashAccel;


        /// <summary>An impact's window from its first touch, s: its peak acceleration and impulse are taken over it.</summary>
        public double ImpactWindow;

        /// <summary>A touch closing faster than this starts an impact, m/s; a slower one is a resting or sliding touch.</summary>
        public double ImpactSpeed;

        /// <summary>The stick anchor's tangential stiffness over the normal stiffness (K§7.1 step 5).</summary>
        public double FrictionStiffnessRatio;

        /// <summary>The share of the drone's mass a damping ratio is taken on: c = 2ζ·√(k·m·share).</summary>
        public double DampingMassShare;

        /// <summary>μs and μk of the ground's surfaces (rigid at G7; 7a reads each surface's own).</summary>
        public double GroundStaticFriction, GroundKineticFriction;

        /// <summary>Each leg's spring k (N/m) and damper c (N·s/m), in series with the ground (drone.json's legs).</summary>
        public double LegStiffness, LegDamping;

        /// <summary>
        /// Each leg's give across its tube at the foot (N/m) and that give's damping ratio (p7g-legs 1.2, design 3; its damper
        /// c = 2ζ·√(k·m·share), as a body shape's): the legs stand along body +y, LegStiffness along them, this across, the
        /// stick anchor in series with it, so a gripping foot loads the leg through the tube's bending and a tilted leg pushes
        /// its foot along its tube (a strut). 0 for the law before it (model 37: one spring along the contact's normal, the
        /// stick anchor alone across it).
        /// </summary>
        public double LegSideStiffness, LegSideDampingRatio;

        /// <summary>
        /// The side give's parts and the leg's own along it (p7g-legs 1.3, design 3; derived from the section, 1.1): the tube
        /// bending from the clamp at the foot, 3EI/L³ (N/m); the clamp's jaws' bed turning, at the foot (N/m); the free length's
        /// sway-buckling load π²EI/(4L²), fixed at the clamp, the foot free to sway (N); and the tube's own EA/L along it (N/m).
        /// The axial load P takes the tube's give down by its geometric stiffness, 12P/(π²L) = LegTubeSideStiffness·P/LegSwayLoad,
        /// to 0 at LegSwayLoad and never below (the buckled branch). The jaws' bed turns only as their friction slips (LegDamage),
        /// so the side give with the jaws held is the tube's alone. A crack scales the tube's two stiffnesses by its factor. 0
        /// for 1.2's chain: LegSideStiffness alone, no axial softening, no crack flown.
        /// </summary>
        public double LegTubeSideStiffness, LegJawSideStiffness, LegSwayLoad, LegTubeAxialStiffness;

        /// <summary>
        /// The leg across its tube as a lever (p7g-legs 1.4, the geometric sway; m): the pseudo-rigid-body model's link from its
        /// characteristic pivot to the foot (Howell and Midha 1995: a cantilever with an end force is a rigid link of γL on a
        /// torsional spring, γ ≈ 0.85, K_Θ ≈ 2.65, published), here γL = LegSwayLoad / LegTubeSideStiffness = π²L/12 (γ 0.822,
        /// K_Θ = 3γ = 2.467, derived: the lever keeps 1.1's 3EI/L³ at the foot and the column's π²EI/(4L²) exactly). The foot
        /// swings on the link's circle, so a leaning leg rises off its rest (L − √(δ² + (L − a)²) of its push a), its axial
        /// force acts along the leaned link and its bending (K = k_t·(γL)², by the crack's factor) across it: the axial load's
        /// softening is the link's statics, past the sway load a negative give (the leg vaults the body over its held foot) and
        /// at large leans its stiffening, never clamped at 0. 0 for 1.3's linear softening (model 46, its audit).
        /// </summary>
        public double LegLeverLength;

        /// <summary>
        /// The skid's frame fore and aft (p7g-legs, model 54; derived, DroneLegs.Frame): the two legs on one skid are joined by
        /// its T-joints, so along the skid (body z) each leg sways with its foot held square by the T-joint's socket, the skid's
        /// bending between its bores and its pitch on the two legs' springs: its give at the foot (N/m, 784 against the
        /// cantilever's 268), its sway-buckling load (N, 146.6 against 47.1) and its own lever, the load over the give (m),
        /// which the lever flies in that plane as LegLeverLength in the other. Sideways (body x) the cantilever's values hold:
        /// nothing links the two skids. A leg whose sibling on its skid, or it, broke, came off or let its skid go is a
        /// cantilever both ways. 0 for none: one value both ways (model 51, the audit and the known-wrong).
        /// </summary>
        public double LegFrameSideStiffness, LegFrameSwayLoad, LegFrameLeverLength;

        /// <summary>
        /// A hanging skid half's whole give is geometry (p7g-legs, model 51): the massless half stands out of what it touches by
        /// its contact spring's share of the force alone, its cantilever's give by its turn about the holding leg's bore and the
        /// rest of its chain (the holding leg's give across its tube and the stick anchor in series, and the cantilever's share
        /// that no turn about the bore gives) by its move along the deepest point's normal; unloaded as its skid leaves. On for
        /// every flight; off only for the audit and the known-wrong against model 50, whose half turned by its cantilever's
        /// share alone, so the holding leg's give was a penetration (a rigid limb passed under a few newtons, a Tunnel).
        /// </summary>
        public bool HangingGive = true;

        /// <summary>
        /// A hanging skid half lies in what it touches by its contact's own compression (w9-village-physics 2.6b): with
        /// HangingGive, the massless half's deepest point stands in by its carried force over its tube stock's contact spring
        /// (and a layer's own share of the overlap), the rest of its overlap is its chain's give, split between the cantilever's
        /// turn and the bore's move by their compliances; its cantilever is 3EI/r³ at its points' own levers from the bore, and
        /// the bore gives as its holding leg's tube. On for every flight; off only for the known-wrong and the kept audits
        /// against model 98, whose give was its springs' push without the anchor's stretch and whose bore gave by the holding
        /// leg's foot chain, so a half lay 20–100 mm in the ground at 1–7 N. The header records it in its own entry.
        /// </summary>
        public bool HangingDepth = true;

        /// <summary>
        /// A latched pair on a round member reads the member's own surface along its latched normal (w9-village-physics 2.6d,
        /// RoundMember): on a sphere, a capsule, a wire or a cylinder's side, its depth is how far its core must go along that normal
        /// to leave the member grown by its radius, and where that line misses the member the part has rolled off its side, an
        /// ordinary break, its latch let go. A box's face and a cylinder's cap keep the plane. On for every flight; off only for the
        /// known-wrong and the kept audits against model 100, whose latch kept the tangent plane, infinite, after the part's core had
        /// passed a thin member's axis and left its side: it pressed an arm with 390 N while the conductor was 34–98 mm clear, carried
        /// a hanging half's shapes 0.39 m with the drone's travel, and logged a Tunnel when the member left the margin. The header
        /// records it in its own entry with SupportByDepth.
        /// </summary>
        public bool RollOff = true;

        /// <summary>
        /// A latched pair holds a face, not a plane (w27-pilot-flight 1.13, docs/reviews/w27-contacts.md section 1, derived;
        /// ContactModel.Member and PastItsEdge, RoundMember.Box). With RollOff, on a rigid box: a part none of whose core lies under
        /// the box along the latched normal is read on the box's edges and corners, round members of no radius (its depth what its
        /// core must go along that normal to leave the box grown by its radius), and where that line misses the grown box the part
        /// has slid off the face's edge, an ordinary break, its latch let go. On for every flight; off for a loose piece (LoosePieces),
        /// the known-wrong and the kept audits, whose plane went on past the box's edge (a skid pressed with 877 N beside a 32 mm block it had left,
        /// logged as a Tunnel when the block left the margin). A cylinder's cap and rim, and a box that carries a soil surface, keep
        /// the plane. The header records it in its contacts entry, before ExitDepth; a log without it flew without it.
        /// </summary>
        public bool FaceLatch = true;

        /// <summary>
        /// A latched depth is the part's way out along its normal (w27-pilot-flight 1.13, docs/reviews/w27-contacts.md section 2,
        /// derived; ContactModel.Hold and WayOut, RoundMember.Exit). With FaceLatch: a capsule's latched pair, or a new one found with
        /// its core in the shape, is read at the core point that leaves the shape last along the pair's normal, its plane kept; a
        /// pair latched on a box's edge is read by that way out under the box too; and a capsule found inside a box with no first
        /// touch takes the face it leaves soonest, of those the body's side sees. Built and off: no flight reads it. On the pilot's
        /// drone it reads a resting blade at its deep end, and 100 hard hits lose 45 props with their shafts for 18 (task 1.13b has what
        /// it waits for). Off, a capsule is read over the place its plane was taken at: an upright tube its radius for ever; an arm's end
        /// 21.5 mm in a straw tile 8 mm clear of it, and 30.9 kN from the next tile. The header records it in its contacts entry, after FaceLatch; a
        /// log without it flew without it.
        /// </summary>
        public bool ExitDepth;

        /// <summary>
        /// A support sphere carries a skid capsule's touch (SameSupport, P3) only while it touches by its own depth (w9-village-physics
        /// 2.6d): one a hanging half's give holds touching (Hung) is pressed through the half's chain, not on that face. On for every
        /// flight; off only for the known-wrong and the kept audits against model 100, whose rule handed a hanging skid's pressed
        /// contact on a limb to its end sphere 11 mm clear of it; the chain then read the sphere's normal, 88° off, and the half's
        /// give jumped and put the skid 110 mm through the limb in a step. Only hanging halves change. The header records it in its
        /// own entry with RollOff. On, the sphere carries the touch up to its own depth and the capsule bears its overlap past it
        /// (w25; ContactModel.SameSupport), so its force runs on continuously as the sphere starts to bear; off, model 100's whole
        /// carry by any touching sphere.
        /// </summary>
        public bool SupportByDepth = true;

        /// <summary>
        /// A touch on an intact leg's tube in its clamp's jaws (above the clamp's bottom edge along the legs' axis) meets the clamp's
        /// mount, as the broken leg's stub there does (LegDamageSpec.StubStiffness, the plate arm under the clamp in its plane and out
        /// of it), and bends no free tube at the edge (w9-village-physics 2.6d). On for every flight; off only for the known-wrong and
        /// the kept audits against model 100, whose tube met it on its own penetration spring (6.6 kN/m, assumed) the whole length:
        /// L03's conductor, met in leg_fl's jaws at 10.3 m/s, went 123 mm through it, a Tunnel. The header records it in its own entry
        /// with RollOff.
        /// </summary>
        public bool ClampedTube = true;

        /// <summary>
        /// A leg's held foot within its reach (w9-village-physics 2.4, model 86; ContactModel.Reached): a soil foot's or a leg
        /// point's stretch on the ground past what the leg's lever reaches turned square (γL across its tube, the frame's lever
        /// along the skid) is let go, and the hold starts again at the foot. On for every flight; off only for the known-wrong and
        /// the kept audits against model 85, whose slide ran the stretch to tens of metres and the moment's lever with it. The
        /// header records it in its own entry (2.9), so a flight flown with it off replays.
        /// </summary>
        public bool AnchorReach = true;

        /// <summary>
        /// The legs stand on their tips in the soil (w17-four-legs, design decisions 1–4 and 6): each corner's one support is its
        /// leg's tip, a small penetrometer that digs in by the soil's own resistance, holds on the way out by the shaft's friction
        /// and adhesion alone, resists sliding by the soil in front of its shaft, and starts each flight set down to its own drawn
        /// depth. True for a drone on four separate legs (DroneSpec.BuildContacts: the legs' build without T-joints, no skid shape);
        /// false for a drone on skids, which flies model 105's ground law: the half-skids in soil, the skids' frame, the hanging half
        /// (the kept audits fly drone_skids.json with it; a hand-built spec keeps it false). A log without its header entry (tag 35)
        /// flew the skids. The header records it with the tip law's values in its own entry.
        /// </summary>
        public bool LegTips;

        /// <summary>The tip (design 1): its radius, a disc the soil plugs (legs.foot_radius_m, the support's), and the shaft's
        /// outer diameter above it (legs.tube's), m; from drone.json at BuildContacts.</summary>
        public double TipRadius, ShaftDiameter;

        /// <summary>The depth at which a tip meets surfaces.json's tip_resistance_pa, z_ref (m): 0.025, derived (the middle of the
        /// 0–5 cm layer field penetrometer readings of a topsoil average over); the resistance grows from nothing at the loose surface,
        /// q(z) = q_t·z/z_ref (assumed form, Bekker's n = 1 line).</summary>
        public double TipReferenceDepth = 0.025;

        /// <summary>The soil's modulus over its penetration resistance for an axisymmetric load, α_E: 2.5 (published, Schmertmann,
        /// Hartman and Brown 1978), and its Poisson's ratio ν: 0.3 (assumed, a loam's drained 0.25–0.35): the tip's elastic return
        /// on unloading, Sneddon's rigid punch k_e = 2aE/(1 − ν²) on E = α_E·q(z_m).</summary>
        public double TipModulusRatio = 2.5, TipPoisson = 0.3;

        /// <summary>The shaft's friction over the tip resistance at its depth, r_s: 0.01 (assumed, design 2: CPT friction ratios of
        /// silt mixtures 2–5 %, Robertson 1990, halved for a shaft pulled near the free surface; its band 0–0.04 is printed beside
        /// PHY-03's rates). The grip on the embedded shaft is r_s·q(z) over πD·dz, both ways.</summary>
        public double ShaftFriction = 0.01;

        /// <summary>The penetration resistance over the soil's undrained shear strength, N_kt: 15 (published, 10–20, Lunne, Robertson
        /// and Powell 1997), and Matlock 1970's growth of the lateral resistance with depth, J: 0.5 (published), for the soil in front
        /// of a dug-in shaft, p_u = (3 + J·z/D)·c_u·D up to 9·c_u·D (design 3).</summary>
        public double ConeFactor = 15, LateralGrowth = 0.5;

        /// <summary>Each tip's set-down load over its static share at the start, leg.setdown: uniform in [1, 1.5] (assumed, design 4:
        /// a careful hand lets go as the tips touch, pressing a leg at most half its share again).</summary>
        public double SetDownMin = 1, SetDownMax = 1.5;


        /// <summary>The legs' failure law's data (LegDamage, p7g-legs 1.2); null for none, the elastic legs. Needs the side
        /// give.</summary>
        public LegDamageSpec Legs;

        /// <summary>The capsules round a prop disc's rim (review-physics P4).</summary>
        public int RingSegments;

        /// <summary>
        /// The blades meet what their discs strike (p7f-damage 1.3, PropStrikes): each pass takes its work from the rotor, gives
        /// the body its impulses and leaves its damage. On for every flight; off only for an audit against model 29, whose
        /// strikes did nothing (a strike is then logged and does nothing, and, since model 35, never ends the flight).
        /// </summary>
        public bool BladeStrikes = true;

        /// <summary>
        /// The tip slide's physics (p7f-damage 1.3, model 45, PropStrikes): a carve at the blade's speed through the face (its own
        /// and the body's), its axial push the leading face's, a slow pass held to the step, a jammed carve's rest its crush only,
        /// the held blade's plough, the disc's part in a carved face making no thrust, the soil's stones; a grind logged only on a
        /// step that pays the rotor's work. On for every flight; off only for an audit and the known-wrong against model 43's carve
        /// (the blade's own speed, cot θ of the whole impulse, no stones), which a flight with it off steps as.
        /// </summary>
        public bool TipSlide = true;

        /// <summary>
        /// A turning rotor keeps the groove it carves in soil (w27-pilot-flight 1.6d, w27-grinding design G2, PropStrikes.Carves): a pass
        /// carves only what the disc's motion brought in since the rotor last cut there, the part of its blade's swept solid in the
        /// soil that no pass of that rotor has cut (GrooveMemory), at the groove's own drawn strength. With TipSlide. On for every flight; off only for
        /// the known-wrong and the kept audits against model 130, where the groove was not stored and every pass carved the whole
        /// segment: a rotor at the hover's speed stopped in its first pass. The header records it with the strength's spread in its own
        /// entry (tag 51); a log without it flew model 130's.
        /// </summary>
        public bool Groove = true;

        /// <summary>A groove's soil's cohesion over the table's (soil.cohesion), × (1 + δ), δ drawn once a groove as it opens, nearly normal: σ 15 %,
        /// clamped ±30 % (assumed: a field soil's strength from place to place).</summary>
        public double SoilCohesionSigma = 0.15, SoilCohesionBound = 0.30;

        /// <summary>
        /// A strike's load bends its blade only as far as its time allows, against the plastic's strength at that rate (w27-pilot-flight 1.9a,
        /// docs/reviews/w27-strikes.md sections 1.2 and 1.3, D-185, PropStrikes.Breaks). On for every flight; off only for the known-wrong
        /// and the kept audits against model 132, where every load was steady to the root at the static strength: a 3.5 mm stone's few
        /// microseconds broke a blade 17-40 mm from its hub. The header records it with the three values below in its own entry (tag 52);
        /// a log without it flew the steady law.
        /// </summary>
        public bool StrikeReach = true;

        /// <summary>The blade's Poisson's ratio, in its shear wave's speed √(E/2(1+ν)ρ) (the shortest time a load bends a section in): 0.35
        /// (assumed, inside the makers' 0.35-0.40 for glass-filled PA66).</summary>
        public double BladePoisson = 0.35;

        /// <summary>The blade's strengths' gain a decade of strain rate over ISO 178's (PropStrikes.RateReference), and the most they gain: 0.11
        /// (published for conditioned PA6-GF30, Pascu and Stefanoaea 2025; assumed for this blade's nylon), held to 2 (the fastest read:
        /// +97 % at 150 /s, long-glass PA6-GF30, Khapra et al. 2024).</summary>
        public double RateSlope = 0.11, RateCap = 2;

        /// <summary>
        /// A soil's stones' own law (w27-pilot-flight 1.9b, docs/reviews/w27-strikes.md section 2, PropStrikes.Meet, Place, Sever): a stone sits
        /// where it is drawn along the blade by the area the blade sweeps in the soil; it bends the blade no harder than its speed imposes,
        /// and nicks it only until the edge gives way; one that bounces takes twice its momentum; and a station nicked
        /// or worn through severs the blade. With StrikeReach. On for every flight; off only for the known-wrong and the kept audits against
        /// model 134, where every stone sat at the carve's centroid and struck a blade that did not give. The header records it last in its
        /// contacts entry; a log without it flew model 134's.
        /// </summary>
        public bool StoneLaw = true;

        /// <summary>
        /// A hard face past a blade's tip pushes the drone by what the pass takes from the rotor (w27-pilot-flight 1.9c, PropStrikes.Pass):
        /// the rotor's lost momentum over the radius the face's force acts at (where it meets a blade it stops, never inside the blade's
        /// root; the tip of one that slides over it), a push along the face's normal whose friction there is at most that momentum, and
        /// nothing about the rotor's axis, which its bearing cannot pass. On for every flight; off only for the known-wrong and the kept
        /// audits against model 135, where a meeting 0.09 mm from the axis took 0.67 J's momentum over that lever: 101.87 N·s into the
        /// drone. The header records it in the wall's entry (tag 53); a log without it flew model 135's.
        /// </summary>
        public bool StrikeLever = true;

        /// <summary>
        /// A wall stops a blade that cannot flap over it, and folds, breaks or crushes it back, or lets a shallow bite slide by (w27-pilot-flight
        /// 1.9c, docs/reviews/w27-strikes.md sections 3.2 and 3.3, PropStrikes.Pass). On for every flight; off only for the known-wrong and the kept audits
        /// against model 135, where a blade flapped over a face however far that swung it, so a wall met edge-on chipped a station off
        /// its tip a pass, and a blade crushed back paid the face's whole friction over the tip's whole arc. In the header's wall entry.
        /// </summary>
        public bool WallFold = true;

        /// <summary>The growth G past which a blade pushed end-on folds, its first bow e^G times larger (pulse buckling: Lindberg and Florence
        /// 1987): 4, 55 times (assumed; a blade flown by hand into the wall loses as much momentum as this gives, w27-strikes 3.3).</summary>
        public double FoldGrowth = 4;

        /// <summary>A blade meets nothing inside its root, its first section's inner edge (model 64, PropStrikes.Pass): the disc
        /// there is the hub's and the motor bell's. false: a pass at any radius, model 63's (the kept audits; at the axis it took
        /// the rotor's lost momentum over a vanishing lever).</summary>
        public bool BladeRoot = true;

        /// <summary>A blade meets a face lying flat across its disc (w20-hunter-track design 11's addendum, PropStrikes.Pass): a face
        /// whose slab reaches inside the blade's root is met from the root out over its whole arc, the carve holds the depth the
        /// slab is past the face, the bend's flatwise force is k_f·p/sin β and the face's drag is the body's by its mean over the
        /// arc. false: model 108's law (no pass inside the root, k_f·p·cot β, the full frontal height), the kept known-wrong.</summary>
        public bool FlatFaces = true;

        /// <summary>A part inside a layer's piece presses the face it came into the layer by (w26-contact-step 1.17,
        /// ContactModel.LayerFace): a contact on a layer's box (a row with an area law: S04's straw tiles) found with the part's core
        /// inside and no first touch in the step takes the box's face nearest the plane the part already presses that layer on (its
        /// own or its part's deepest pair on the layer's pieces), else the face the line from the body's side enters by (the rigid
        /// boxes' rule). false: model 115's, the query's nearest face, the known-wrong: past a tile's middle that is its bottom face,
        /// which pressed a leg's tube down 26 N on average in the range golden's landing. The header records it in its own entry
        /// (tag 42); a log without it flew model 115's.</summary>
        public bool LayerFace = true;

        /// <summary>The props meet the stems (w9-village-physics 2.2, PropStems): a map's stem field and its drawn straws and stems,
        /// laid over by the slipstream, pushed aside by a leaning or slow blade, the rest cut and paid for. On for every flight; off
        /// only for the kept audits of earlier models and a known-wrong's comparison.</summary>
        public bool Stems = true;

        /// <summary>
        /// The drone's parts feel what they fly through (w16-plants-in-the-air 1.5, PropStrikes' PartStems): the stem field's stems
        /// on every part but a turning disc (the legs, the skids, the body; with Stems), each 1.2's link pushed as a cantilever at its
        /// contact, and a crown's leaves on the same parts by Newton's impact law. On for every flight; off only for the known-wrong
        /// and the kept audits against model 103, whose parts skimmed the stems and the leaves with no force. The header records it
        /// in its own entry.
        /// </summary>
        public bool PartStems = true;

        /// <summary>
        /// The parts' stems' cache holds every stem its parts can meet before its next rebuild (r2-step-speed 2.56, model 134,
        /// PropStrikes' PartStems.PartCache): its reach is the scan's own at the step (a part's farthest corner, a disc's rim) and
        /// it is rebuilt when that grows as when the drone travels, its depth takes a stem's half thickness, and its slots hold the
        /// maps' densest cells. false: model 133's (every model's before it), the known-wrong: a stem whose top came within its half thickness of the lowest
        /// part, a lodged one leaning toward a far corner of the parts, or one past its 4,096th was met late or not at all. The
        /// header records it in its own entry (tag 57); a log without it flew that one.
        /// </summary>
        public bool StemsHeld = true;

        /// <summary>Archard's wear coefficient k of the blade sliding on a harder face, V = k·F_n·s/H_b: 3e-3 (assumed, p7f-damage
        /// design 5: inside Lancaster 1969's published 1e-3–1e-2 for polymers abraded by harder asperities, its middle on a log
        /// scale; set by 1.3, which 1.1a left unset).</summary>
        public double WearCoefficient = 3e-3;

        /// <summary>Each blade's strength factor's spread (prop.blade_strength, design 12): σ 5 %, clamped ±12 % (assumed: moulded
        /// glass-filled nylon varies with its fibre orientation and weld lines; no spread is published for props).</summary>
        public double StrengthSigma = 0.05, StrengthBound = 0.12;

        /// <summary>The section's bending form factor on c·t²/6 and t·c²/6: 0.7 (assumed, design 1: an airfoil's against its
        /// bounding rectangle).</summary>
        public double SectionForm = 0.7;

        /// <summary>A section's plastic hinge stiffness over its elastic one, k_p = share × EI/span: 0.1 (assumed, design 5).</summary>
        public double PlasticShare = 0.1;

        /// <summary>The width of a slap's contact along the span, m: 1 mm (assumed, design 5), which caps its peak force at the
        /// tip's local crush, σ_c·chord·width.</summary>
        public double SlapWidth = 0.001;

        /// <summary>The blade's non-rotating first flap mode, Hz, and its Southwell coefficient (RotorFlappingSpec's: 150 Hz
        /// assumed, 1.193 published), for its rotating flap stiffness K_β = I_b·(ω₀² + (K_s − 1)·Ω²) (DroneSpec.BuildContacts).</summary>
        public double FlapFrequency = 150, FlapSouthwell = 1.193;

        /// <summary>
        /// Props are parts at rest (p7f-damage 1.3b, design 16, D-082): a rotor turning slower than BladeRestSpeed carries its
        /// blades as contact shapes (ContactRole.Blade) at their angle, bearing load through the contact model, the load's
        /// moment about the shaft acting on the rotor and its sections bending or breaking by the blade laws (PropStrikes);
        /// faster, its strikes meet what its disc cuts. On for every flight; off only for an audit and the known-wrong (the
        /// prop passed through at rest: model 50's), which a flight with it off steps as.
        /// </summary>
        public bool BladeRest = true;

        /// <summary>The rotor speed under which its blades are contact shapes, rad/s (DroneSpec.BuildContacts, derived: the
        /// speed at which the tip moves its own capsule's radius in a step, so the penalty contact resolves a resting blade's
        /// motion; above it a blade's pass is a strike).</summary>
        public double BladeRestSpeed;

        /// <summary>
        /// A blade at rest bears on soil (w27-pilot-flight 1.6c, design G1, ContactModel.Soiled): its pairs on a soil carry at most the
        /// table's tip law, q(z) = q_t·z/z_ref (the legs' tips' own), over the blade's plan in the soil, what passes it sinking the
        /// blade (the pair's slack, the dent), and across the blade's motion the soil's cut c·N_c on its frontal height beside the
        /// friction. On for every flight with surfaces.json; off only for the known-wrong and the kept audits against model 127, whose
        /// resting blade bore nothing on soil, so a prop's disc lay 106 mm in the ground. The header records it last in its contacts
        /// entry; a log without it flew model 127's.
        /// </summary>
        public bool BladeRestSoil = true;

        /// <summary>
        /// A blade meets a face that comes to it (w27-pilot-flight 1.9d, docs/reviews/w27-strikes.md section 7, PropStrikes.Wade and Stands): on a
        /// rotor too slow for its passes to be counted where its blades cross the face's azimuth (PropStrikes.StandTime), a blade in soil pays
        /// its pass step by step, for the soil it moves into, and one a hard or a non-soil face has come past by a station's span takes its
        /// pass there; a rotor stopped on a hard face stands on it, turned out until its deepest blade is clear (PropStrikes.Aside); a rotor a soil
        /// holds is logged jammed once a stay (Jams); what a blade at rest presses in is cut out of the rotor's groove, and a blade back at rest inside a rigid face it did not
        /// last rest on lies unloaded (ContactModel.Returned). It acts with all it builds on (Enters). On for every flight; off only for the
        /// known-wrong and the kept audits, where a braking rotor's blades went tens of millimetres into uncarved soil between two passes.
        /// The header records it in its contacts entry, after BladeRestSoil; a log without it flew without it.
        /// </summary>
        public bool BladeEntry = true;

        /// <summary>
        /// The two ends of a carving pass (w27-pilot-flight 1.9d, PropStrikes.Carves and Pass), with Groove: a pass whose blade reaches less than a
        /// lattice's cell past a soil's face carves no more soil than the blade's own solid holds there, and a carve in any softer face, soil
        /// or timber, that stops the rotor short of breaking its blade stays a carve, the rest of its work owed: the blade stands in what it
        /// carved, whatever that is. On for every flight; off only for the known-wrong and the
        /// kept audits, where a touch of a micrometre carved a whole cell of soil at meganewtons and a held break left its groove
        /// neither carved nor owed. The header records it last in its contacts entry; a log without it flew without it.
        /// </summary>
        public bool GrooveEnds = true;

        /// <summary>
        /// A held blade pushes the drone no harder than its free shaft can carry (w27-pilot-flight 1.9i, docs/reviews/w27-held-blade.md,
        /// PropStrikes.Gripped), with TipSlide: what holds a stopped rotor's blade turns the rotor as the drone goes by, so along the blade's motion the
        /// drone gets the motor's push and what turned the rotor; along the shaft the blade's own spring, up to its strength; along the span
        /// their friction. A rotor any face stops is logged jammed once a stay (Jams, with the entry rule). On for every flight; off only for the known-wrong and
        /// the kept audits, where the blade stood still on the drone and stopped the drone's own mass, up to 1,000 N through a rotor free to
        /// turn. The header records it in its own entry (tag 62); a log without it flew that.
        /// </summary>
        public bool FreeShaft = true;

        /// <summary>
        /// A leg piece that breaks off leaves with the energy it has (w27-pilot-flight 1.14, tools/flightbench/handcalc/w27_loose_pieces.py,
        /// LoosePieces and ContactModel.Pieces.cs): it is placed out of the rigid shapes its leg's give had it drawn into, its springs start
        /// unpressed, and it is thrown by what its leg held, the impulse of its bent tube straightening against what it touched; a pair it is
        /// found in again takes its own part's face there and presses no more than the part did; a layer presses it once; and a folded skid's
        /// mass lies where its shapes do. The drone never reads any of it. On for every flight; off only for the known-wrong and the kept
        /// audits against model 143, whose piece was handed ½·k·d² of the overlap it was born with (up to 187 J of a 9 g tube in 100 hard hits). The header records
        /// it last in its contacts entry; a log without it flew without it.
        /// </summary>
        public bool PieceRelease = true;

        /// <summary>Whether the entry rule acts: the switches' order. BladeEntry is read last, and only with the turning blade's laws it pays by
        /// (BladeStrikes, surfaces.json, TipSlide, Groove) and the resting blade's it hands over to (BladeRest, BladeRestSoil) on, so each older
        /// known-wrong flies as it did before the rule.</summary>
        public bool Enters => BladeEntry && BladeStrikes && Surfaces != null && TipSlide && Groove && BladeRest && BladeRestSoil;

        /// <summary>
        /// The motors' bells (p7f-damage 1.5, design 8, MotorBell): a contact on a motor's turning band slides on the bell's moving
        /// surface (its kinetic friction slows the rotor and pushes the drone), presses the magnets onto the stator past the gap,
        /// and dents the band's ring past its collapse load; a dent narrows the gap (Kt) and past it rubs and wears in. On for
        /// every flight with Motors; off only for an audit and the known-wrong (the can a rigid part, model 57's), which a flight
        /// with it off steps as.
        /// </summary>
        public bool MotorBell = true;

        /// <summary>drone.json's motors[].internals in the motors' order (DroneSpec.BuildContacts), or null: no bells.</summary>
        public Flight.MotorInternals[] Motors;

        /// <summary>The magnets' rub on the stator's teeth, μ_s 0.3 (assumed, design 8: a nickel coating on lacquered laminations,
        /// dry).</summary>
        public double BellRubFriction = 0.3;

        /// <summary>Archard's coefficient of that rub, 1e-4 (assumed: the middle of Rabinowicz 1995's 1e-5–1e-3 for unlubricated
        /// metals in mild wear), and the hardnesses it wears: the magnet's 5.5 GPa (published: sintered NdFeB, 560–600 HV) and the
        /// laminations' 1.7 GPa (published: non-oriented electrical steel, 150–190 HV).</summary>
        public double BellWearCoefficient = 1e-4, MagnetHardness = 5.5e9, StatorHardness = 1.7e9;

        /// <summary>A dent's arc, the share of the bell's circumference it narrows the gap over, 0.25 (assumed, design 8).</summary>
        public double BellDentArc = 0.25;

        /// <summary>
        /// The motors' shafts and bearings (p7f-damage 1.6, design 9, MotorShaft): the hub's strike loads, a resting prop's and the bell's
        /// ring's load bend the shaft past its yield moment at the upper bearing (a plastic hinge fixed in the rotating frame: a
        /// mass and couple unbalance, a tilted thrust, the bell's run-out into the gap), break it past its ultimate (PropLost), and
        /// brinell a bearing past its static rating (a drag, and a ball-pass vibration published to CameraVibration). On for every
        /// flight with Motors and props.blade; off only for an audit and the known-wrong (a rigid shaft on rigid bearings, model 63's),
        /// which a flight with it off steps as.
        /// </summary>
        public bool MotorShaft = true;

        /// <summary>The plastic hinge's stiffness over the shaft's elastic 3EI/l (l the hub's lever over the upper bearing), 0.05
        /// (assumed, design 9: a hardening steel's bilinear tangent share).</summary>
        public double ShaftHingeShare = 0.05;

        /// <summary>
        /// A blade's pass is a blow on the hub, not a load held on it (w27-pilot-flight 1.10c, docs/reviews/w27-shaft.md, MotorShaft): the hub
        /// rocks on its shaft in 0.70 ms and a pass lasts 5–500 µs, so the shaft's peak moment and the bearings' loads are the hub's
        /// response to the pass's impulse, and past the yield the hinge takes its work. On for every flight; off only for the
        /// known-wrong and the kept audits against model 136, whose shaft and bearings read a pass's mean force as if it were held:
        /// 0.06 N·s in 10 µs broke the shaft. The header records it in its own entry (tag 59); a log without it flew model 136's.
        /// </summary>
        public bool ShaftBlow = true;

        /// <summary>A deep-groove ball bearing's friction coefficient in SKF's constant-coefficient model, M = ½·μ·P·d, 0.0015
        /// (published, SKF's rolling bearings catalogue), and a brinelled bearing's added share of it at ISO 76's dent, 1e-4·D_w,
        /// growing with the dent's depth (assumed, design 9: a dent of that depth doubles it).</summary>
        public double BearingFriction = 0.0015, BearingDentDrag = 1;

        /// <summary>
        /// The rotor's own unbalance loads its bearings, and they fatigue (w27-pilot-flight 1.7, design B, MotorShaft): each step its
        /// lost material's pull ω²·U (DamagedRotor) and its bent shaft's (the prop's at the hub, the bell's at its centre) join the
        /// contacts' loads on the shaft and its two bearings (the brinell law, the bend, the break), and each bearing's radial load
        /// spends its drawn fatigue life (Lundberg–Palmgren, ISO 281). false: model 117's, the known-wrong: the bearings read the
        /// strikes and the contacts only and never tire, so a root break's 300 N pull at the hub left them sound. The header records
        /// it with the life's spread in its own entry (tag 46); a log without it flew model 117's.
        /// </summary>
        public bool BearingPull = true;

        /// <summary>
        /// The bearings' fatigue life's scatter about its rated life L10 (motor.bearing_life, ISO 281:2007's a1): a three-parameter
        /// Weibull of slope 1.5 for ball bearings (published) with a minimum life of 0.05·L10 (published), drawn per bearing as
        /// a1 = 0.05 + 0.95·(ln(1/(1 − F))/ln(1/0.9))^(1/1.5), F uniform below BearingLifeTail: 0.999 (assumed, the bound: the
        /// longest-lived bearing in a thousand, 15.5·L10).
        /// </summary>
        public double BearingLifeSlope = 1.5, BearingLifeMinimum = 0.05, BearingLifeTail = 0.999;

        /// <summary>
        /// The motors' heat and dirt (p7f-damage 1.6b, design 17, D-083, MotorHealth): each motor's windings and its stator and bell
        /// as two thermal nodes, I²R from its real current, cooled by its own spin's air and by conduction; Kt falls with the
        /// magnets' heat, the insulation is cut through at its hot spot (a coil shorts) and throughout (the motor fails); the dust of the dry
        /// soil the bell scrapes or the prop carves enters the gap and, full, rubs (GapDust). On for every flight with Motors and the bells;
        /// off only for an audit and the known-wrong (a motor that never heats nor fouls, model 68's), which a flight with it off
        /// steps as.
        /// </summary>
        public bool MotorHeat = true;

        /// <summary>
        /// A coil shorts where its hot spot passes the enamel's cut-through (w27-pilot-flight 1.6b, D-184, MotorHealth): the windings'
        /// mean plus the motor's hot-spot margin at the internals' InsulationBreakdown; the wire's class rating is logged once as
        /// ageing and changes nothing. The shorted coil's loop is driven by its own whole flux. false: model 124's, the known-wrong: a
        /// coil shorts where the mean passes the class rating, the temperature of a 20,000-hour life, and its loop's EMF is taken
        /// from the Ke less its own share, its heat and drag 16 % low. The header records it with the margin's bounds in its own entry (tag 50); a log without
        /// it flew model 124's.
        /// </summary>
        public bool HotSpotShort = true;

        /// <summary>The hottest coil over the windings' mean, K (motor.winding_hot_spot): uniform in [5, 25], once a motor at the start
        /// (assumed: 15 K, the hot-spot allowance recalled of IEC 60034-1's class H, ± 10 K).</summary>
        public double WindingHotSpotMin = 5, WindingHotSpotMax = 25;

        /// <summary>
        /// The dirt in a motor's gap is dry soil's dust, brought by the air, and rubs by the bell's own spin (w27-pilot-flight 1.11a, D-189,
        /// docs/reviews/w27-dirt.md, MotorHealth): DustShare × VentPassage × MouthShare × A_open/A_disc of what the prop carves or the
        /// bell scrapes, nothing of a wet or saturated soil; at most the gap's loose fill; a full gap drags μ·m·ω²·r̄·r_s, nothing at
        /// rest. false: model 128's, the known-wrong: a half-space share of every fling, wet or dry, shearing at the undisturbed soil's
        /// cohesion at any speed and packing to its solids, which bind the motor. The header records it with the shares in its own entry
        /// (tag 56); a log without it flew model 128's.
        /// </summary>
        public bool GapDust = true;

        /// <summary>The dust's way into the gap, each a share. DustShare: of dry soil broken off, what is under 0.1 mm, 0.20 (published
        /// 0.14–0.27, Mirzamostafa et al. 1998, for clods abraded by sand). VentPassage: of the dust over the bell's vents, what passes
        /// them, 0.12512 (0.4, the hub wake's air over the disc's mean, assumed in 0.2–1.0, × 0.3128, what crosses the turning roof
        /// between its spokes, derived). MouthShare: of what lands on the stack's top, what lands in the gap's mouth, 0.22425 (derived:
        /// 29.5 mm² beside the slots' 102 mm² of voids).</summary>
        public double DustShare = 0.20, VentPassage = 0.12512, MouthShare = 0.22425;

        /// <summary>The air's temperature, °C: 15 (published: ISA sea level, as drone.json's air density); the motors start at it.</summary>
        public double AirTemperature = 15;

        /// <summary>Copper's specific heat, 385 J/(kg·K), and its resistance's temperature coefficient, 0.00393 /K at 20 °C (both
        /// published); the rest of the motor's specific heat, 450 J/(kg·K) (published for iron and steel, 440–490, the laminations,
        /// the back iron and NdFeB's 440–460; assumed for the whole rest: its aluminium can and base would raise it about a tenth).</summary>
        public double CopperSpecificHeat = 385, CopperTemperatureCoefficient = 0.00393, IronSpecificHeat = 450;

        /// <summary>Air at 15 °C: its conductivity 0.0253 W/(m·K), kinematic viscosity 1.48e-5 m²/s and Prandtl number 0.71
        /// (published, Incropera's tables), for the motor's convection.</summary>
        public double AirConductivity = 0.0253, AirViscosity = 1.48e-5, AirPrandtl = 0.71;

        /// <summary>The motor's conduction into its arm, W/K: 0.022 (derived: the 25 × 6 mm carbon plate arm as a long fin, √(h·P·k·A),
        /// k 5 W/(m·K) in plane (published range for woven CFRP, 3–10), h 10 W/(m²·K) of still air (assumed: the wash over the
        /// arm would raise it); the mount's contact resistance left out).</summary>
        public double ArmConductance = 0.022;

        /// <summary>The winding's L/R, s: 3e-4 (assumed, drone.json's esc_tau_s note: the current's rise), for a shorted coil's
        /// reactance at the electrical frequency.</summary>
        public double WindingTimeConstant = 3e-4;

        /// <summary>Archard's coefficient of the soil a turning bell scrapes off, V = k·F_n·s/H_soil: 3e-3 (assumed: the severe
        /// abrasive class, Lancaster 1969's 1e-3–1e-2, as WearCoefficient's), H_soil its bearing pressure c·N_c (the carve's).</summary>
        public double ScrapeWearCoefficient = 3e-3;

        /// <summary>A resting blade's span segments' outer ends, r/R, from its root (ContactRole.Blade; assumed: the planform's
        /// chord kink at 0.3 R, then three spans; each segment's greatest half-thickness is within 0.7 mm of its least).</summary>
        public static readonly double[] BladeSegmentEnds = { 0.3, 0.55, 0.8, 1.0 };

        /// <summary>The shapes present at the loadout (a part at 0 kg has none).</summary>
        public ContactShape[] Shapes = new ContactShape[0];

        /// <summary>physics_materials.json's rows, and the file's hash (WorldHash's rule, as drone.json's).</summary>
        public MaterialRow[] Materials = new MaterialRow[0];
        public ulong MaterialsHash;

        /// <summary>surfaces.json's table with its hash (p7a-ground 1.1); null for a flight without it.</summary>
        public SurfaceTable Surfaces;

        public ContactSpec Clone()
        {
            var c = (ContactSpec)MemberwiseClone();
            c.Shapes = (ContactShape[])Shapes.Clone();
            c.Materials = (MaterialRow[])Materials.Clone();
            c.Surfaces = Surfaces?.Clone();
            c.Legs = Legs?.Clone();
            c.Motors = (Flight.MotorInternals[])Motors?.Clone();
            return c;
        }

        /// <summary>The row of a world material name, or false.</summary>
        public bool Row(string name, out MaterialRow row)
        {
            foreach (MaterialRow r in Materials)
            {
                if (string.Equals(r.Name, name, StringComparison.Ordinal))
                {
                    row = r;
                    return true;
                }
            }
            row = default;
            return false;
        }
    }
}
