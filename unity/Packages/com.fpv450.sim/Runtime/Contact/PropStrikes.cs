using System;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Contact
{
    /// <summary>
    /// The blades against the shapes their discs cut (p7f-damage design 4–6, PHY-26): after each Sense, every blade's pass across
    /// a disc's pair takes its work from the rotor, gives the body its impulses and leaves its damage on the blade's state
    /// (DamagedRotor), which the rotor flies from the next step. Engine-free, allocation-free in a step.
    /// - The pass: a blade sweeps from the last step's RotorAngle to this one's; it passes a shape when it crosses the azimuth of
    ///   the shape's nearest point in the disc's slab (BladeCut), once per turn. It meets it there at r_m, with the face's normal
    ///   n and its tilt to the disc, sin β = |n·axis|; only blade beyond r_m and inside its tip meets the face. A shape whose
    ///   radial line leaves it again inside the tip (a rod, a pole, a conductor inside the rim) is met by the blade's leading
    ///   edge; one that holds the line past the tip (a wall, a slab, a trunk's face) by its tip.
    /// - Who yields (Rabinowicz's rule, published): a row harder than the blade (physics_materials.json's hardness_pa against
    ///   props.blade's) is a hard target and the blade yields; a softer one is carved. The ground and the soil shapes are their
    ///   surface's set in surfaces.json at the flight's moisture (p7f-damage 1.1a): a soil is carved at its bearing pressure
    ///   p = c·N_c (N_c = 2 + π, Prandtl's) and flings its bulk density, its sand wearing the leading edge (below); a rigid
    ///   surface (asphalt, a concrete slab) is a face by its own hardness. Without surfaces.json the ground and the soil, a thin
    ///   compliant row (no crush strength: p7a's elements and p7d's fabric and mesh), and a material the table lacks take no
    ///   blade damage here: the pass is logged (Glance) and does no work.
    /// - A hard face past the tip: the blade bends flatwise over it, by k_f·p/sin β at its tip (p its tip's depth past the face along
    ///   n, k_f = K_β/R² the rotating flap stiffness, K_β = I_b·(ω₀² + (K_s − 1)·Ω²) as the flapping's), while that is under both the
    ///   force that breaks a station flatwise (Flaps) and the face's crush of its section there, σ_c·A(r_m); else the face stops it
    ///   (ContactSpec.WallFold, w27-pilot-flight 1.9c; without it the smaller of the two wins, whatever the swing).
    ///   - Stopped: the face pushes it along n with up to F = σ_c·A(r_m), rising from nothing over the pass's half-arc α (cos α =
    ///     r_m/r_tip, DetMath.Acos), τ = α/ω, and drags it with μ·F.
    ///     - The fold: that push along the span, less the blade's own pull past the face, grows the blade's bow by e^G over the pass, G =
    ///       P·τ/(4·√(EI·ρA)) (pulse buckling); past ContactSpec.FoldGrowth it folds at the share √(FoldGrowth/G) of the pass, under the
    ///       force it had reached then.
    ///     - The break: that force (F_n along n and μ·F_n against its slide) bends every inner station, M = F·(r_m − x·R): the first station
    ///       inward whose moment passes its edgewise or flatwise strength breaks there. A blade that folds and holds everywhere snaps
    ///       half a wave inside the face, π·√(2EI/P). Either way the work is the fracture G_c·A(x) and the friction of the push until
    ///       then, at most what winds the blade up to its strength (Wound); that push is the drone's along n.
    ///     - The ride: a shallow bite the blade takes in its own length, shortening by it under less than its crush (Shortening), or bowing
    ///       under a push too short to do the fracture's work, slides by whole: the push's friction over the whole arc, at most Wound's.
    ///     - The crush: a blade that neither folds nor breaks nor rides is crushed back to the face, work σ_c·V plus the friction paid on the
    ///       section under crush as it runs from the tip to r_m (Rubbed).
    ///   - Bend: an elastic slap at the blade's flatwise speed u_n/sin β against the tip's flap stiffness and modal mass, F =
    ///     u·√(k_f·m_tip) (m_tip = I_b/R²), capped by the tip's local crush σ_c·c·w (w SlapWidth); its moment from the tip breaks a
    ///     section past M_f, or past the proportional limit leaves a flap set (M − M_p)/k_p there; then the blade slides over the
    ///     face pressed by k_f·p·cot β, its friction's work over the tip's arc 2·r_tip·α, and wears its leading edge by Archard,
    ///     V = k·F·s/H_b, off the stations in contact.
    /// - A hard shape inside the rim: the leading edge strikes it head on, crushed across the shape's width w at its thickness,
    ///   F = σ_c·t·w; F bends the inner stations edgewise and breaks the first that fails, else the shape severs the blade at r_m
    ///   (its work σ_c·t·w·c, the slot crushed through the chord).
    /// - A soft face: the blade carves it at its crush pressure p over the volume it sweeps, its frontal height (c·|sin α| +
    ///   t·|cos α|) times the area it sweeps inside (the circular segment past r_m for a face past the tip, the disc across its
    ///   radial chord for a shape inside the rim), and flings the mass it meets, Σ ρ·dV·(ω·r)² (closed form over the area):
    ///   E = p·V + m_f·v², at the blade's speed through the face (the tip slide, model 45): its own and the body's at the
    ///   carve's centroid, u = (ω·r_c + v·ê_t, v·axis), α = θ − atan2(u_a, u_t), V and the fling × |u|/(ω·r_c) and its cube.
    ///   The crush presses the leading face along its normal (c/h of its drag) and the edge along −u; the fling leaves along
    ///   u. The rotor pays the face's impulse along its motion, −I_t·ω·r_c, the body the rest (a body running through the soil
    ///   faster than the blades screw can drive the rotor); the axial push is the face's (1.3's cot θ of the whole impulse is
    ///   model 43's); a pass slower than the step gives the body, and a drive the rotor, the step's share of its arc. The
    ///   cutting force along the motion bends the inner stations edgewise; the blade is whole unless
    ///   one breaks. In soil a rotor keeps its groove (w27-pilot-flight 1.6d, Carves): a pass carves only what the disc's motion
    ///   brought in since the last, so V and the fling's moment are that soil's, the speed's share then only the fling's u² and the
    ///   attack; in any other soft face the world is not changed (assumed). In soil, its sand bears its share s of
    ///   that force on the leading edge along the path, and wears it by Archard, V = k·(s·E/path)·path/H_b (k the severe class's,
    ///   ContactSpec.WearCoefficient, while the sand's quartz is harder than the blade), off the stations in the soil; a jammed
    ///   carve's grind wears by the work it pays, put on the blade when the grind ends. A soil pass first meets a stone with
    ///   the probability its swept volume and the soil's stone fraction give (Stone, "soil.stones"), at a radius drawn by the area it
    ///   sweeps (Place); a station nicked or worn through severs the blade (Sever); the disc's part past a
    ///   carved face's chord makes no thrust or air torque from the next step (Immerse, DamagedRotor.Immersed).
    /// - Every load bends the blade only as far as it has time to (ContactSpec.StrikeReach, w27-pilot-flight 1.9a, Breaks): one of τ
    ///   seconds reaches ℓ(τ) along the blade, and meets the plastic at its strength at that rate, φ(τ) times the flexural and the
    ///   crush strength above. τ is a carve's whole arc over ω, however many steps it lasts, a slap's quarter of the tip's flap period, a crush's α/ω,
    ///   the chord's crossing of a shape inside the rim, a stone's own push, a twig's or a stem's diameter over the blade's speed; a
    ///   resting blade's load and a held blade's plough are held (the whole arm, φ 1).
    /// - Each pass's work E leaves the rotor in the step, ω' = √(ω² − 2E/J); with E ≥ ½Jω² the rotor stops on the face
    ///   (RotorJammed), held at the face's entry, its damage cut short by the energy it had: a crush reaches that share of its
    ///   depth, a break does not happen, a carve keeps the rest of its crush (a stopped blade flings nothing), which the
    ///   motor's spin-up pays step by step until the blade is through (the blade held where the work has carried it). The rotor is free
    ///   on its shaft (ContactSpec.FreeShaft, w27-pilot-flight 1.9i, Gripped): the blade keeps its place in the face, the rotor turning
    ///   as the body moves by, and pushes the body with its motor, its flap's spring and its slide along the span, which may break it.
    ///   Without it the body's motion drags the held blade through the soil (Grind's plough).
    /// - The body takes the rotor's lost angular momentum ΔL = J·(ω − ω') as the reaction −s·ΔL about its axis (s Propulsion's
    ///   reaction sign), the face's tangential impulse ΔL/r_c at the meeting point against the blade's motion, and the face's
    ///   push: along n for a hard face (F_n·t_c), along the axis for a carve (the tangential impulse × cot θ: the pitched face's
    ///   pressure). At a hard face past the tip (ContactSpec.StrikeLever, w27-pilot-flight 1.9c) r_c is where the face's force is: r_m for a
    ///   blade it stops, never inside the root, and r_tip for one that slides over it; its push is held to the one whose friction at r_c
    ///   is ΔL, and the reaction is what leaves the body no moment about the rotor's axis. A broken piece leaves with its own
    ///   momentum: the rotor's J falls by its share at the next step
    ///   (Propulsion.Rebuild) and its speed does not, so its kinetic energy is not taken twice.
    /// - The step's strikes go to FlightState.BladeStrikes (kind Shape) and the log (BladeStrike, BladeDamaged, RotorJammed);
    ///   the damaged rotors are rebuilt, so their coefficients change from the next step.
    /// - Randomness: each blade's flexural, crush and fracture strengths × (1 + δ), δ from "prop.blade_strength" (nearly normal,
    ///   ContactSpec.StrengthSigma, clamped ±StrengthBound), drawn at the flight's start and logged; a groove's soil's cohesion ×
    ///   (1 + δ) from "soil.cohesion" as it opens (SoilCohesionSigma, ±SoilCohesionBound), in the step's record. Nothing about a
    ///   strike is drawn.
    /// - Standing stems (w9-village-physics 2.2): PropStems.cs, each turning disc's before its pairs; every corner's strikes'
    ///   impulse along its rotor's axis is TipImpulse, which loads its arm (AirframeModes.Strike, G8).
    /// </summary>
    public sealed partial class PropStrikes
    {
        const double Pi = 3.141592653589793, TwoPi = 6.283185307179586;

        /// <summary>Prandtl's bearing capacity factor N_c = 2 + π (published): a soil's bearing pressure is c·N_c, as
        /// physics_materials.json's sandbag row derives its crush.</summary>
        public const double BearingFactor = 2 + Pi;

        /// <summary>The strain rate the blade's flexural strength was measured at, 1/s: 1 % a minute (ISO 178, published), where the
        /// rate's factor φ is 1 (Rate).</summary>
        public const double RateReference = 0.01 / 60;

        /// <summary>A held load's time (s): the whole arm at the static strength (Breaks).</summary>
        const double Steady = double.PositiveInfinity;

        static readonly string[] CornerIds = { "rr", "fr", "rl", "fl" };
        static readonly Double3 Up = new Double3(0, 1, 0);

        readonly ContactSpec _spec;
        readonly FlightWorld _world;
        readonly ContactModel _contacts;
        readonly Propulsion _propulsion;
        readonly PropBlade _b;
        readonly double _radius, _span, _bladeInertia, _flapFrequency;
        readonly int _blades, _stations;
        readonly double[] _spin = new double[4];
        readonly int[] _discs;
        readonly MaterialRow[] _rows;
        readonly bool[] _known;
        readonly CrownRow[] _crown; // world material id → a crown's twig shell's twigs and leaves (CrownRows with a crown block), or null
        readonly MaterialRow[] _surfaces; // world surface id → what a blade meets there (Name null: none, a Glance)
        readonly CoverSet _twig;            // surfaces.json's twig at the flight's moisture: a crown's twigs' tissue (CutEnergy 0 without it)
        readonly double[] _twigDue = new double[4]; // each rotor's crown twigs swept and not yet met (Twigs): below 1
        readonly int[] _twigBlade = new int[4];     // the blade each rotor meets its next twig with
        readonly double[] _sand;          // world surface id → its sand's wear per joule of a carve's work, m³/J
        readonly double[] _stones, _stoneSize; // world surface id → its stones' volume fraction (0: none, or none harder than the blade) and diameter, m
        readonly double _stoneDensity;
        readonly SeedStream _stoneStream;  // "soil.stones": one draw a soil carve's pass, keyed by the draws so far
        ulong _stoneDraws;
        readonly bool _grooves; // a soil keeps its groove (ContactSpec.Groove, with the tip slide)
        readonly double[] _strength;
        readonly double[] _area, _flat, _edge, _stiff, _mass; // per station, the whole chord: A, M_f, M_e, EI_f/span, mass
        readonly double[] _waveEdge, _waveFlat;     // per station: a bending wave's moment there, Z = EI^⅜·(ρA)^⅛ (Reach)
        readonly double[] _spreadEdge, _spreadFlat; // per struck station: √(2a/π)/Z, a = √(EI/ρA)
        readonly double[] _shearEdge, _shearFlat;   // per struck station: a shear wave's crossing of the section, chord or thickness, s
        readonly double[] _give, _recoil;           // per station edgewise, the whole chord: √(EI·ρA); ρA·√(2πa) (Meet)
        readonly bool _stoneLaw;                    // the stones' own law (ContactSpec.StoneLaw, with the reach)
        readonly Pending[] _pending = new Pending[4];
        readonly Groove[] _groove = new Groove[4]; // each rotor's groove in soil (w27-pilot-flight 1.6d)
        readonly GrooveMemory[] _cuts = new GrooveMemory[4]; // what each rotor has cut out of the soil (with _grooves)
        readonly double[] _heights;                // a pass's blade's stations' frontal heights, m (Heights)
        readonly double[][] _owed = new double[4][]; // each rotor's stopped pass's blade's heights, for the soil its work still pays for
        readonly bool _enters, _ends;              // ContactSpec.Enters and GrooveEnds (w27-pilot-flight 1.9d)
        readonly bool _free;                       // a held blade's rotor is free on its shaft (ContactSpec.FreeShaft, with the tip slide)
        readonly double[] _halves;                 // a blade's stations' half widths in the disc's plane, m (Heights)
        readonly double _widest;                   // the widest of a new blade's, m
        readonly Double3[] _dents;                 // per blade: its tip where its dent was last cut out of the groove, m
        readonly Stay[] _stays;                    // per blade: its stay in a face, on a slow rotor
        int _rested;                               // the rotors that were at rest at the last Apply (bit 1 << corner)
        int _jammed;                               // the rotors a soil has stopped that have not run since (bit 1 << corner; Jams)
        readonly double[] _running = new double[4]; // each rotor's turn since it was last under the rest speed, rad
        SeedStream _cohesionStream;                // "soil.cohesion": one draw a groove (12 uniforms, DrawNormal's sum), in the order they open
        readonly int[] _discOf = { -1, -1, -1, -1 }; // each corner's disc shape
        readonly double[] _restPeak;
        readonly bool[] _bladeLost; // per blade: lost at its root (BladeLost logged once)

        /// <summary>A rotor stopped in a carve: the work still to do and where it is (design 6); in soil, the sand's wear per joule
        /// of it (m³/J), what the grind has worn so far (m³), from where (r/R), and what it carves; Groove when its work widens the
        /// rotor's groove. Turn is how fast what holds the blade turns the rotor (rad/s, along the blade's motion; RotorSpeed, which is never negative, stays
        /// the motor's own), Bend how far it turns the blade on its flap's spring (rad, to the thrust's side), Stuck the point of it on the blade's line (world): Gripped.</summary>
        struct Pending
        {
            public bool Active, Groove;
            public int Object, Shape, Blade;
            public double Left, Work, Entry, Psi;
            public double WearRate, Worn, From, Turn, Bend;
            public ushort Material;
            public byte Surface;
            public Double3 Point, Stuck;
        }

        /// <summary>The last pass, for a test: its rotor, blade and mode, the meeting radius, the work and the rotor's speeds
        /// around it, the rotor's J, the face's impulse on the drone (world N·s) at its point and the reaction about the axis
        /// (body N·m·s), the blade's tip before and after (r/R), the speed into the face and the forces the mode decided on; Grind
        /// for a stopped carve's step (its Work the pass's whole work, Used this step's share, Plough the body's work on the held
        /// blade); for a carve, the body's velocity at its centroid and the blade's direction of motion (world), its speed
        /// through the face over its own (Ratio) and its attack there (rad), and in soil the stones it was expected to meet, λ;
        /// Stone for a stone the pass met (Radius where, Exit its diameter); in a groove, the soil carved (Volume, m³) and its strength
        /// over the table's (Strength); LoadTime the seconds its load on the blade acts for (Breaks; +∞ held); Growth G where a wall
        /// stopped the blade: its push along the span grows the blade's bow e^G times (past ContactSpec.FoldGrowth it folds; 0 elsewhere);
        /// Wade for a slow blade's step in soil (its Work the soil's, Used what the rotor paid). Of a held blade on its free shaft (FreeShaft), Turn
        /// the rotor's turn with what holds it after the step (rad/s), BendForce its spring's push along the shaft (N, signed) and Friction its slide's
        /// along the span (J).</summary>
        public struct PassRecord
        {
            public int Corner, Blade;
            public StrikeMode Mode;
            public double Radius, Exit, Work, Used, SpeedBefore, SpeedAfter, Inertia, TipBefore, TipAfter, SpeedIn, Tilt;
            public double CrushForce, BendForce, PeakForce, PeakMoment, Margin, Wear, Friction, Fling, Ratio, Attack, Plough, Stones, Volume, Strength, LoadTime, Growth, Turn;
            public int Station;
            public bool Jammed, Grind, Stone, Wade;
            public Double3 Impulse, Point, Normal, Reaction, Body, Motion;
        }

        public PassRecord Last;

        /// <summary>Every pass's record when set (a test's or a bench's; null in a flight, which then allocates nothing).</summary>
        public System.Collections.Generic.List<PassRecord> Record;

        /// <summary>The passes so far and the work they took, J.</summary>
        public long Passes { get; private set; }

        /// <summary>The soil passes that drew for a stone so far ("soil.stones": the next draw's index).</summary>
        public ulong StoneDraws => _stoneDraws;

        /// <summary>The step's phase timer, whose strikes' parts Apply marks (FlightCore.Phases sets it), or null for none.</summary>
        public PhaseTimes Phases;

        public PropStrikes(ContactModel contacts, FlightWorld world, Propulsion propulsion, PropulsionSpec propulsionSpec, FlightRandom random)
        {
            _contacts = contacts ?? throw new ArgumentNullException(nameof(contacts));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _propulsion = propulsion ?? throw new ArgumentNullException(nameof(propulsion));
            _spec = contacts.Spec;
            _b = propulsionSpec?.Rotor?.Blade ?? throw new ArgumentException("the strikes need the props' blade (PropulsionSpec.Rotor)", nameof(propulsionSpec));
            _radius = propulsionSpec.Props.Diameter / 2;
            _blades = propulsionSpec.Props.Blades;
            _stations = _b.Stations.Length;
            _span = _b.Span;
            _bladeInertia = _b.BladeInertia(_radius);
            _flapFrequency = TwoPi * _spec.FlapFrequency;
            for (int i = 0; i < 4; i++) _spin[i] = propulsionSpec.Motors[i].Clockwise ? -1 : 1;

            int discs = 0;
            foreach (ContactShape s in _spec.Shapes)
                if (s.Role == ContactRole.Disc) discs++;
            _discs = new int[discs];
            for (int i = 0, k = 0; i < _spec.Shapes.Length; i++)
                if (_spec.Shapes[i].Role == ContactRole.Disc)
                {
                    _discs[k++] = i;
                    _discOf[_spec.Shapes[i].Corner] = i;
                }
            _restPeak = new double[4 * _blades];
            _bladeLost = new bool[4 * _blades];

            // The world's materials by id, as the contacts read them.
            IWorldQuery q = world.Query;
            int top = 0;
            for (int id = 1; id < ushort.MaxValue; id++)
                if (q.MaterialName((ushort)id) != null) top = id;
            _rows = new MaterialRow[top + 1];
            _known = new bool[top + 1];
            _crown = new CrownRow[top + 1];
            for (int id = 1; id <= top; id++)
            {
                string name = q.MaterialName((ushort)id);
                if (name != null && _spec.Row(name, out MaterialRow r))
                {
                    _rows[id] = r;
                    _known[id] = true;
                    _crown[id] = Array.IndexOf(CrownRows, name) >= 0 ? r.Crown : null;
                }
            }

            // The world's surfaces by id at the flight's moisture, as the contacts read them (p7f-damage 1.1a): a soil is a soft
            // face at its bearing pressure c·N_c with its bulk density, its sand's wear per joule of a carve k·s/H_b (severe while
            // quartz is harder than the blade); a rigid surface is a face by its own hardness, crush strength and density. None
            // without surfaces.json: then the ground and the soil glance.
            _surfaces = new MaterialRow[256];
            _sand = new double[256];
            _stones = new double[256];
            _stoneSize = new double[256];
            SurfaceTable table = _spec.Surfaces;
            double severe = table != null && table.SandHardness > _b.Hardness ? _spec.WearCoefficient : 0;
            for (int id = 1; id < 256; id++)
            {
                if (!contacts.SurfaceSet((byte)id, out SoilSet set)) continue;
                double p = set.Cohesion * BearingFactor;
                _surfaces[id] = set.Rigid
                    ? new MaterialRow
                    {
                        Name = q.SurfaceName((byte)id), StaticFriction = set.StaticFriction, KineticFriction = set.KineticFriction, Hardness = set.Hardness,
                        CrushStrength = set.CrushStrength, Density = set.Density,
                    }
                    : new MaterialRow
                    {
                        Name = q.SurfaceName((byte)id), StaticFriction = set.StaticFriction, KineticFriction = set.KineticFriction, Hardness = p, CrushStrength = p,
                        Density = set.BulkDensity,
                    };
                _sand[id] = set.Rigid ? 0 : severe * set.SandShare / _b.Hardness;
                // Its stones (p7f-damage 1.3's tip slide): hard targets by the sand's quartz when that is harder than the blade.
                if (set.Rigid || table == null || !(table.SandHardness > _b.Hardness)) continue;
                _stones[id] = set.StoneFraction;
                _stoneSize[id] = set.StoneDiameter;
            }
            _twig = contacts.Cover(CoverKind.Twig); // a crown's twigs' tissue (Twigs)
            bool stony = false;
            for (int id = 1; id < 256; id++) stony |= _spec.TipSlide && _stones[id] > 0;
            if (stony)
            {
                _stoneDensity = table.ParticleDensity;
                _stoneStream = random.Open("soil.stones");
            }
            _stoneLaw = _spec.StoneLaw && _spec.StrikeReach;
            _grooves = table != null && _spec.Groove && _spec.TipSlide;
            _enters = _spec.Enters;
            _ends = _grooves && _spec.GrooveEnds;
            _free = _spec.FreeShaft && _spec.TipSlide;
            _heights = new double[_stations];
            _halves = new double[_stations];
            foreach (double c in _b.Chord) _widest = DetMath.Max(_widest, 0.5 * c);
            _dents = new Double3[4 * _blades];
            _stays = new Stay[4 * _blades];
            if (_grooves)
            {
                _cohesionStream = random.Open("soil.cohesion");
                for (int i = 0; i < 4; i++)
                {
                    _cuts[i] = new GrooveMemory(_stations, _radius);
                    _owed[i] = new double[_stations];
                }
            }

            // The stations' sections, the whole chord: area, flatwise and edgewise strength, the flatwise stiffness over a span.
            _area = new double[_stations];
            _flat = new double[_stations];
            _edge = new double[_stations];
            _stiff = new double[_stations];
            _mass = new double[_stations];
            _waveEdge = new double[_stations];
            _waveFlat = new double[_stations];
            _spreadEdge = new double[_stations];
            _spreadFlat = new double[_stations];
            _shearEdge = new double[_stations];
            _shearFlat = new double[_stations];
            _give = new double[_stations];
            _recoil = new double[_stations];
            double form = _spec.SectionForm, shear = DetMath.Sqrt(_b.FlexuralModulus / (2 * (1 + _spec.BladePoisson)) / _b.Density);
            for (int k = 0; k < _stations; k++)
            {
                double c = _b.Chord[k], t = _b.Thickness[k];
                _area[k] = _b.Fill[k] * c * t;
                _flat[k] = form * _b.FlexuralStrength * c * t * t / 6;
                _edge[k] = form * _b.FlexuralStrength * t * c * c / 6;
                _stiff[k] = form * _b.FlexuralModulus * c * t * t * t / 12 / (_span * _radius);
                _mass[k] = _b.Density * _area[k] * _radius * _span;
                // The reach's (w27-pilot-flight 1.9a): a = √(EI/ρA) and Z = (EI³·ρA)^⅛ each way.
                double line = _b.Density * _area[k], ee = form * _b.FlexuralModulus * t * c * c * c / 12, ef = form * _b.FlexuralModulus * c * t * t * t / 12;
                _waveEdge[k] = DetMath.Sqrt(DetMath.Sqrt(DetMath.Sqrt(ee * ee * ee * line)));
                _waveFlat[k] = DetMath.Sqrt(DetMath.Sqrt(DetMath.Sqrt(ef * ef * ef * line)));
                _spreadEdge[k] = DetMath.Sqrt(2 * DetMath.Sqrt(ee / line) / Pi) / _waveEdge[k];
                _spreadFlat[k] = DetMath.Sqrt(2 * DetMath.Sqrt(ef / line) / Pi) / _waveFlat[k];
                _shearEdge[k] = c / shear;
                _shearFlat[k] = t / shear;
                _give[k] = DetMath.Sqrt(ee * line);
                _recoil[k] = DetMath.Sqrt(TwoPi * line * _give[k]);
            }

            // Each blade's strength factor (design 12).
            _strength = new double[4 * _blades];
            SeedStream stream = random.Open("prop.blade_strength");
            for (int i = 0; i < 4; i++)
                for (int b = 0; b < _blades; b++)
                    _strength[i * _blades + b] = 1 + random.DrawNormal(ref stream, "prop.blade_strength." + CornerIds[i] + "." + b, _spec.StrengthSigma, _spec.StrengthBound);
            InitStems();
            InitLeaves(q);
        }

        /// <summary>A blade's strength factor, 1 + δ.</summary>
        public double Strength(int corner, int blade) => _strength[corner * _blades + blade];

        /// <summary>
        /// The step's passes, after Sense: each disc's pairs at the pose now, the rotors' sweep over the step from their angles
        /// at its start (from, before the propulsion's sub-steps turned them) to now's; the rotors' speeds and angles, the body's
        /// velocity and rate, BladeStrikes and the blades change; the damaged rotors are rebuilt. thrust is each rotor's mean
        /// thrust over the step (FlightCore's), which the stems' air reads (UseWash, w9-village-physics 2.13).
        /// </summary>
        public void Apply(in Corners from, ref FlightState now, in MassProperties body, StepEvents events, in Corners thrust = default)
        {
            Double3 axis = now.Attitude.Rotate(Up), impulse = default, angular = default;
            int changed = 0, passed = 0;
            Phases?.Mark(StepPhase.StemsBegin);
            StemsBegin(now, thrust);
            // What the parts fly through (w16 1.5): the stems they push, before the discs meet them, and a crown's leaves.
            Phases?.Mark(StepPhase.PartStems);
            PartStems(now, body, ref impulse, ref angular);
            Phases?.Mark(StepPhase.Passes);
            PartLeaves(now, body, ref impulse, ref angular);
            for (int n = 0; n < _discs.Length; n++)
            {
                int i = _discs[n];
                ContactShape d = _spec.Shapes[i];
                int c = d.Corner, pairs = _contacts.DiscPairs(i);
                if (_contacts.Resting(c))
                {
                    // A resting rotor's blades are the contact model's parts (1.3b): no pass, no carve; what they press into a soil is cut
                    // out of the rotor's groove (1.9d).
                    if (_enters)
                    {
                        if (Leave(i, d, c, 0, events)) changed |= 1 << c;
                        if (pairs > 0) Dents(i, d, c, pairs, now, axis);
                    }
                    _rested |= 1 << c;
                    if (_free) _running[c] = 0; // at rest it has not run (Jams)
                    Immerse(c, double.PositiveInfinity);
                    continue;
                }
                Double3 before = impulse;
                double start = from[c], sweep = now.RotorAngle[c] - start;
                if (sweep < 0) sweep += TwoPi;
                // Jammed no more once it has turned a blade's interval without falling under the rest speed: every blade has been past the place where
                // one was held.
                _running[c] = now.RotorSpeed[c] > _spec.BladeRestSpeed ? _running[c] + sweep : 0;
                if (_running[c] * _blades >= TwoPi) _jammed &= ~(1 << c);
                // The stems the disc turns in (PropStems), before its pairs.
                if (Stems(i, d, c, ref now, body, axis, start, sweep, events, ref impulse, ref angular)) changed |= 1 << c;
                if (pairs == 0)
                {
                    if (_pending[c].Active && Finish(i, d, ref now, ref _pending[c], events)) changed |= 1 << c;
                    if (_enters && Leave(i, d, c, 0, events)) changed |= 1 << c;
                    Immerse(c, double.PositiveInfinity);
                    _tip[c] = Double3.Dot(impulse - before, axis);
                    continue;
                }
                Double3 hub = now.Position + now.Attitude.Rotate(d.A);
                int skipObject = int.MinValue, skipShape = 0, skipBlade = -1;
                if (_pending[c].Active)
                {
                    skipObject = _pending[c].Object;
                    skipShape = _pending[c].Shape;
                    skipBlade = _pending[c].Blade;
                    if (Grind(i, d, c, ref now, body, hub, axis, events, ref impulse, ref angular)) changed |= 1 << c;
                }
                double chord = double.PositiveInfinity; // the nearest carved face across the disc: its part past the chord is in it
                var crown = new BladeCut.Meeting { Radius = double.PositiveInfinity }; // the crown's twigs: the deepest shell's meeting
                int crownObj = 0, crownShape = 0;
                ushort crownMaterial = 0;
                bool slow = _enters && sweep * (StandTime / FlightCore.Dt * _blades) < TwoPi; // its blades' passes last (1.9d)
                int stood = 0; // the blades a face lies past
                for (int k = 0; k < pairs; k++)
                {
                    _contacts.DiscPair(i, k, out int obj, out int shape, out ushort material, out byte surface);
                    if (!Geometry(i, k, obj, shape, surface, hub, d, out ShapeGeometry g, out ReadOnlySpan<Double3> chain)) continue;
                    // The slab now, or the slab's own sweep over the step for a shape it passed through between (BladeCut.Crossing:
                    // a thin branch or wire met along the axis): the blades meet it at the hub where the slab held it, while it did.
                    Double3 at = hub;
                    double lo = 0, hi = 1;
                    bool crossed = false;
                    if (!BladeCut.Nearest(g, chain, hub, axis, d.HalfThickness, d.Radius, out BladeCut.Meeting m))
                    {
                        if (!BladeCut.Crossing(g, chain, _contacts.DiscFrom(i), hub, axis, d.HalfThickness, d.Radius, out m, out at, out lo, out hi)) continue;
                        crossed = true;
                    }
                    if (Crown(surface, material))
                    {
                        // A crown's twig shell: its twigs (Twigs, below), once for the shells' union, never a glance per shell.
                        if (m.Radius < crown.Radius)
                        {
                            crown = m;
                            crownObj = obj;
                            crownShape = shape;
                            crownMaterial = material;
                        }
                        continue;
                    }
                    if (!crossed && _spec.TipSlide && m.Radius < chord && Face(obj, material, surface, out MaterialRow row) && !(row.Hardness > _b.Hardness))
                    {
                        // A softer face that holds the radial line past the rim (the soil, a trunk's face): a segment of the disc.
                        BladeCut.Along(g, chain, hub, axis, m.Direction, d.HalfThickness, _radius, out _, out double rout, out _, out _);
                        if (!(rout < _radius) || BladeCut.Wide(g, chain, hub, axis, m.Direction, d.HalfThickness, m.Radius, rout, _radius)) chord = m.Radius;
                    }
                    if (!(now.RotorSpeed[c] > 0)) continue;
                    double psi = Azimuth(now.Attitude, m.Direction, c);
                    if (slow && !crossed && surface != WorldIds.NoSurface && Face(obj, material, surface, out MaterialRow soil) && !(soil.Hardness > _b.Hardness))
                    {
                        if (Wade(i, d, c, ref now, body, obj, shape, material, surface, soil, g, chain, hub, axis, m, psi, sweep,
                            obj == skipObject && shape == skipShape ? skipBlade : -1, events, ref impulse, ref angular, ref stood)) changed |= 1 << c;
                        continue;
                    }
                    for (int b = 0; b < _blades && now.RotorSpeed[c] > 0; b++)
                    {
                        if (obj == skipObject && shape == skipShape && b == skipBlade) continue;
                        double ahead = Wrap(psi - (start + TwoPi * b / _blades));
                        bool crosses = ahead > sweep * lo && ahead <= sweep * hi;
                        if (slow && !crossed && Stands(i, d, c, b, ref now, body, obj, shape, material, surface, g, chain, hub, axis, m, psi, crosses, events,
                            ref impulse, ref angular, ref stood, ref changed)) continue;
                        if (!crosses) continue;
                        passed |= 1 << c;
                        long passes = Passes;
                        if (Pass(i, d, c, b, ref now, body, obj, shape, material, surface, g, chain, at, axis, m, psi, events, ref impulse, ref angular,
                            paid: slow ? _stays[c * _blades + b].Paid : 0)) changed |= 1 << c;
                        if (slow && Passes > passes) _stays[c * _blades + b].Paid += Owed(Last);
                        if (_enters && !crossed) Aside(d, c, ref now, obj, material, surface, g, chain, hub, axis);
                    }
                }
                if (crown.Radius < double.PositiveInfinity && now.RotorSpeed[c] > 0)
                {
                    passed |= 1 << c;
                    if (Twigs(i, d, c, ref now, body, hub, axis, crown, crownObj, crownShape, crownMaterial, events, ref impulse, ref angular))
                        changed |= 1 << c;
                    if (now.RotorSpeed[c] > 0) Leaves(i, d, c, ref now, body, hub, axis, crown, crownObj, crownShape, crownMaterial, events, ref impulse, ref angular);
                }
                if (_enters && Leave(i, d, c, stood, events)) changed |= 1 << c;
                Immerse(c, chord);
                _tip[c] = Double3.Dot(impulse - before, axis); // every strike's push along the rotor's axis on its arm (G8)
            }
            StemsEnd(now, events);
            PartsEnd(now, events);
            if (impulse.X != 0 || impulse.Y != 0 || impulse.Z != 0 || angular.X != 0 || angular.Y != 0 || angular.Z != 0)
            {
                now.Velocity = now.Velocity + impulse * body.InverseMass;
                now.BodyRate = now.BodyRate + body.InverseInertia * angular;
            }
            changed |= RestDamage(events);
            int held = 0;
            for (int c = 0; c < 4; c++)
                if (_pending[c].Active) held |= 1 << c;
            _contacts.HoldBlades(held);
            _contacts.Passes(passed); // what their blades come back to rest inside is these passes' (ContactModel.PlaceBlades)
            for (int c = 0; c < 4; c++)
                if ((changed & (1 << c)) != 0) _propulsion.Rebuild(c);
        }

        /// <summary>A resting blade's largest flatwise moment so far at its most loaded station, N·m (its plastic set's memory: a
        /// set grows only past it; 1.3b), per slot.</summary>
        public double RestPeak(int corner, int blade) => _restPeak[corner * _blades + blade];

        /// <summary>The last resting load that bent or broke a blade (1.3b), for a test: its rotor and blade, the section's
        /// forces (N), radius (m), the station, the moment and its share of the strength, the set (rad) and whether it broke.</summary>
        public struct RestRecord
        {
            public int Corner, Blade, Station;
            public double Flat, Edge, Radius, Moment, Margin, Set;
            public bool Broke;
        }

        public RestRecord LastRest;

        // The step's resting blades (p7f-damage 1.3b, design 16): each one's load from the contact model's Forces, its section
        // forces at their force-weighted radius, against its sections by design 5's laws as a strike's: the first station inward
        // whose moment passes its edgewise or flatwise strength (the blade's drawn factor, its chord share) breaks there, the
        // blade beyond it lost; else a flatwise moment past the proportional limit and past the blade's largest so far leaves a
        // flap set, (M − max(M_p, M_peak))/k_p at the worst station (a static load held step after step sets once: the
        // plastic hinge's memory, assumed without hardening). The bits of the rotors it changed.
        int RestDamage(StepEvents events)
        {
            int changed = 0;
            for (int c = 0; c < 4; c++)
            {
                if (!_contacts.Resting(c)) continue;
                int i = _discOf[c];
                if (i < 0) continue;
                ContactShape d = _spec.Shapes[i];
                for (int b = 0; b < _blades; b++)
                {
                    ContactModel.RestLoad l = _contacts.RestLoadOf(c * _blades + b);
                    if (!l.Loaded) continue;
                    BladeState blade = _propulsion.Rotor(c).Blade(b);
                    // The load acts on the blade's material, so at its tip at most: a pair deep in a face (a blade inside a crown's
                    // twig shell) has its point on the face's plane, up to the shell's depth past the tip (w9-village-physics 2.7).
                    double f = _strength[c * _blades + b], rc = DetMath.Min(l.Radius, blade.TipRadius * _radius), ff = DetMath.Abs(l.Flat),
                        fe = DetMath.Abs(l.Edge);
                    int broke = Breaks(blade, f, rc, rc, fe, ff, Steady, out double moment, out double margin);
                    var rec = new RestRecord { Corner = c, Blade = b, Flat = l.Flat, Edge = l.Edge, Radius = rc, Moment = moment, Margin = margin, Station = broke };
                    double before = Mass(blade);
                    if (broke >= 0)
                    {
                        blade.Trim(_b.Stations[broke]);
                        rec.Broke = true;
                        LastRest = rec;
                        Damaged(i, d, b, StrikeMode.Break, l.Object, l.Shape, l.Material, l.Surface, l.Point, blade.TipRadius, before - Mass(blade),
                            _b.Stations[broke], events);
                        changed |= 1 << c;
                        continue;
                    }
                    int set = Worst(blade, f, rc, ff, out double mf, out double limit);
                    ref double peak = ref _restPeak[c * _blades + b];
                    double from = DetMath.Max(limit, peak);
                    if (set < 0 || !(mf > from)) continue;
                    double phi = (mf - from) / (_spec.PlasticShare * _stiff[set] * blade.ChordShare[set]);
                    peak = mf;
                    double sign = l.Flat < 0 ? -1 : 1;
                    for (int j = set + 1; j < _stations; j++)
                        blade.FlapSet[j] += sign * phi * (_b.Stations[j] - _b.Stations[set]) * _radius;
                    rec.Station = set;
                    rec.Moment = mf;
                    rec.Set = phi;
                    LastRest = rec;
                    Damaged(i, d, b, StrikeMode.Bend, l.Object, l.Shape, l.Material, l.Surface, l.Point, blade.TipRadius, 0, _b.Stations[set], events);
                    changed |= 1 << c;
                }
            }
            return changed;
        }

        // One blade's pass across a pair; true when it changed the blade.
        bool Pass(int i, in ContactShape d, int c, int b, ref FlightState now, in MassProperties body, int obj, int shape, ushort material, byte surface,
            in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 hub, Double3 axis, in BladeCut.Meeting m, double psi, StepEvents events,
            ref Double3 impulse, ref Double3 angular, bool drawn = false, double stones = 0, bool standing = false, double paid = 0)
        {
            // standing: the face came to the blade where it is, at azimuth psi, m its own meeting (Stands); a stop then holds it there. paid: what the
            // blade's earlier passes in the same passage over the face have paid for, J (Stay.Paid).
            BladeState blade = _propulsion.Rotor(c).Blade(b);
            double R = _radius, tip = blade.TipRadius, rtip = tip * R, rm = m.Radius;
            if (!(rm < rtip)) return false; // the blade, cut back, no longer reaches it
            // Inside the blade's root (its first section's inner edge) the disc is the hub's and the motor's bell's (MotorBell): no
            // blade meets a shape there (model 64: a meeting at the axis took the rotor's lost momentum over a vanishing lever,
            // lost/r_c, a 107 N·s impulse in a graze, and threw the drone through the wall). A face that holds the blade's line past
            // its tip lies across the whole blade (a face flat on the disc, the disc deep in a wall): it meets the blade from its root
            // out (FlatFaces, design 11's addendum, below); only a shape inside the rim is the hub's alone.
            double root = (_b.Stations[0] - 0.5 * _span) * R;
            bool faces = _spec.FlatFaces, atRoot = false;
            if (_spec.BladeRoot && rm < root)
            {
                if (!faces) return false;
                BladeCut.Along(g, chain, hub, axis, m.Direction, d.HalfThickness, R, out _, out double rx, out _, out _);
                if (rx < rtip && !BladeCut.Wide(g, chain, hub, axis, m.Direction, d.HalfThickness, rm, rx, rtip)) return false;
                atRoot = true;
            }
            // Where the blade meets it: at r_m, or at its root for a face across it.
            double rin = atRoot ? root : rm;
            double omega = now.RotorSpeed[c], J = _propulsion.Inertia(c), s = _spin[c], f = _strength[c * _blades + b];
            Double3 dir = m.Direction, nrm = m.Normal, motion = Double3.Cross(axis, dir) * -s;
            Double3 at = PointVelocity(now, m.Point);
            var rec = new PassRecord
            {
                Corner = c, Blade = b, Radius = rin, Exit = double.PositiveInfinity, SpeedBefore = omega, Inertia = J, TipBefore = tip, TipAfter = tip,
                Point = m.Point, Normal = nrm, Station = -1, Tilt = DetMath.Abs(Double3.Dot(nrm, axis)),
            };
            // The face: a surface's set (the ground, a soil shape) or a material's row.
            bool soil = surface != WorldIds.NoSurface;
            if (!Face(obj, material, surface, out MaterialRow row))
            {
                rec.Mode = StrikeMode.Glance;
                rec.SpeedAfter = omega;
                Strike(i, d, b, obj, shape, material, surface, rec, events);
                Slot(ref now, c, b, material, 0, 0, rin);
                Last = rec;
                Record?.Add(rec);
                Passes++;
                return false;
            }

            BladeCut.Along(g, chain, hub, axis, dir, d.HalfThickness, R, out _, out double rout, out _, out _);
            // A box's thin skin across the disc (a wall's, a board's) is a face the tip meets as a slab's, though the line leaves it
            // inside the tip (BladeCut.Wide, w3-farmland-ground 2.7); a carve sweeps its strip between rm and rout.
            bool inside = rout < rtip && !BladeCut.Wide(g, chain, hub, axis, dir, d.HalfThickness, rm, rout, rtip), hard = row.Hardness > _b.Hardness;
            rec.Exit = rout;
            double mu = row.KineticFriction, crush = _b.CrushStrength * f;
            double work, rotorWork = double.NaN, pushN = 0, axial = 0, cot = double.NaN, rc = rm, alpha, newTip = tip, rotorShare = 1;
            double carveCrush = 0, notch = 0;
            int broke = -1, set = -1;
            double phi = 0, wear = 0;
            bool crushPast = false; // a crush back to a face past the tip: its push acts over α, every other pass's over 2α
            bool lever = _spec.StrikeLever && hard && !inside; // the face pushes by what the pass takes from the rotor (the impulses, below)
            double crushed = double.NaN, risen = 0; // a blade a wall stops: the work to crush it back to the face, J; the force its push rose to, N
            // A face past the tip (design 11's addendum): the slab's depth past it at the hub along n, d0 (−r_m·sin γ while the hub's
            // slab is clear of it, BladeCut's depth once it is in), and its in-plane slope sin γ along the meeting's direction: the
            // slab is past the face beyond the chord x_m = −d0/sin γ (r_m; −∞ for a face parallel to the disc, clamped at the far rim).
            double slope = DetMath.Max(0, -Double3.Dot(nrm, dir)), d0 = rm > 0 ? -rm * slope : m.Depth;
            double xm = rm > 0 ? rm : d0 >= slope * rtip ? -rtip : -d0 / slope;
            StrikeMode mode;
            if (!hard)
            {
                // A soft face: the carve (design 5).
                mode = StrikeMode.Carve;
                double area, second, path;
                if (!inside)
                {
                    alpha = faces ? Half(rm, d0, slope, rtip) : DetMath.Acos(rm / rtip);
                    DetMath.SinCos(alpha, out double sa, out double ca);
                    double ta = sa / ca, r2 = rtip * rtip, m2 = rm * rm;
                    if (faces && !(rm > 0))
                    {
                        // The hub's slab in the face: the chord on the hub's far side or past the far rim (x_m ≤ 0).
                        area = Segment(rtip, xm);
                        second = Polar(rtip, xm);
                    }
                    else
                    {
                        area = r2 * (alpha - sa * ca);
                        second = r2 * r2 * alpha / 2 - m2 * m2 * (ta + ta * ta * ta / 3) / 2;
                    }
                    if (atRoot)
                    {
                        // No blade inside its root: the annulus past the chord.
                        area -= Segment(root, xm);
                        second -= Polar(root, xm);
                    }
                    if (rout < rtip)
                    {
                        // A thin skin: less the segment past its far face, which the blade reaches only through it (air there).
                        double beta = DetMath.Acos(rout / rtip);
                        DetMath.SinCos(beta, out double sb0, out double cb0);
                        double tb = sb0 / cb0, o2 = rout * rout;
                        area -= r2 * (beta - sb0 * cb0);
                        second -= r2 * r2 * beta / 2 - o2 * o2 * (tb + tb * tb * tb / 3) / 2;
                    }
                    rc = 0.5 * (rin + rtip);
                    path = rc * 2 * alpha;
                }
                else
                {
                    double q = 0.5 * (rout - rm), dd = 0.5 * (rm + rout);
                    area = Pi * q * q;
                    second = area * (dd * dd + q * q / 2);
                    rc = dd;
                    path = 2 * q;
                    alpha = q / dd;
                }
                int k = Station(rc / R);
                double chord = _b.Chord[k] * blade.ChordShare[k], theta = _b.SectionAngle[k] + blade.FactoryPitch + blade.PitchSet[k];
                // The blade's motion through the face at the carve's centroid: its own, ω·r_c along its motion, and the body's
                // there (the tip slide: a drone moving along its rotor's axis advances its blades into the soil or out of it); the
                // body's share along the blade's span slides it along itself and sweeps nothing (assumed). Its speed over its own
                // scales the volume swept (by it) and the fling (by its cube); its attack sets the frontal height and splits the
                // crush's force between the leading face and edge (Section). The flung mass leaves at the blade's velocity through the
                // soil (design 5's m_f·v², the swept soil brought to it), so its reaction is along that motion only. A body at rest
                // leaves the carve's work as design 5 has it, bit for bit.
                Double3 moving = _spec.TipSlide ? PointVelocity(now, hub + dir * rc) : default;
                double ut = omega * rc + Double3.Dot(moving, motion), ua = Double3.Dot(moving, axis), speed = DetMath.Sqrt(ut * ut + ua * ua);
                double ratio = speed / (omega * rc), cb = ut / speed, sb = ua / speed;
                Section(chord, _b.Thickness[k], theta, ut, ua, speed, out double height, out double gt, out double ga, out double attack);
                // The share of that frontal height the face holds over the region (Depth): 1 for a face across the disc's plane.
                double fill = 1, fillS = 1;
                if (faces && !inside) Depth(rtip, root, d0, slope, rec.Tilt, height, xm, out fill, out fillS);
                // The soil the pass carves: the whole region at the blade's speed over its own, or in its groove only what the disc's
                // motion brought in since the rotor last cut there (Carves), its strength the groove's own.
                double part = ratio, volume = 0, moment = 0, strength = 1;
                if (soil && _grooves)
                {
                    double whole = height * area * fill;
                    if (whole > 0) Carves(c, obj, shape, surface, hub, axis, m, motion, blade, rm, rout < rtip ? rout : double.PositiveInfinity, inside, out volume, out moment);
                    if (!(volume > 0)) return false; // back in its own slot: the blade meets no soil
                    part = volume / whole;
                    strength = _groove[c].Strength;
                    rec.Volume = volume;
                    rec.Strength = strength;
                }
                if (soil && !drawn && _spec.TipSlide && _stones[surface] > 0)
                {
                    // The soil's stones (the tip slide): the pass meets one with the probability 1 − e^(−λ) of what it sweeps (Stone),
                    // drawn once a pass; met, the stone takes its energy and its damage first, then the pass carves on with what is
                    // left of the rotor and the blade.
                    double w = _stoneSize[surface];
                    stones = _stones[surface] * (height * fill + w) * (area + 0.5 * w * path) * part / (Pi * w * w * w / 6);
                    double draw = (_stoneStream.BitsAt(_stoneDraws++) >> 11) * (1.0 / 9007199254740992.0);
                    if (draw < 1 - DetMath.Exp(-stones))
                    {
                        if (_grooves) _cuts[c].Undo(); // the stone first: the soil is the pass's that follows it, if the rotor still turns
                        // Where it sits along the blade: a second draw, by the area the blade sweeps in the soil inside each radius (Place).
                        double sits = rc;
                        if (_stoneLaw)
                            sits = Place((_stoneStream.BitsAt(_stoneDraws++) >> 11) * (1.0 / 9007199254740992.0), rin, inside ? rout : rtip, xm, rout, inside);
                        bool struck = Stone(i, d, c, b, ref now, body, obj, shape, material, surface, hub, dir, motion, sits, stones, events, ref impulse, ref angular);
                        if (now.RotorSpeed[c] > 0)
                            struck |= Pass(i, d, c, b, ref now, body, obj, shape, material, surface, g, chain, hub, axis, m, psi, events, ref impulse, ref angular, true, stones);
                        return struck;
                    }
                }
                rec.Stones = stones;
                double fling = row.Density * height * omega * omega * second * ratio * ratio * ratio * fillS;
                double crushing = row.CrushStrength * area * height * ratio * fill;
                if (soil && _grooves)
                {
                    fling = row.Density * moment * omega * omega * ratio * ratio;
                    crushing = row.CrushStrength * strength * volume;
                }
                carveCrush = crushing;
                work = crushing + fling;
                rec.Fling = fling;
                // The soil the pass sweeps, flung from its centroid: its share reaches the motor's gap (p7f-damage 1.6b, MotorHealth).
                if (soil)
                    _contacts.Health?.Carve(c, _grooves ? row.Density * volume : row.Density * area * height * ratio * fill, rc, row.CrushStrength / BearingFactor,
                        row.KineticFriction, row.Density);
                rec.Ratio = ratio;
                rec.Attack = attack;
                rec.Body = moving;
                rec.Motion = motion;
                // The soil's sand: its share of the cutting force on the leading edge along the path, by Archard (k·s/H_b per joule).
                wear = soil ? _sand[surface] * work : 0;
                rec.Wear = wear;
                // The face's impulse on the blade over the pass, (E_crush·g + E_fling·(−û))/|u|: the rotor pays its share along the
                // blade's own motion, −I_t·ω·r_c; the body the rest (the impulse on it, below), which a body moving through the soil
                // faster than the blades screw can even turn into the rotor's (the soil on the trailing face). The axial impulse is
                // the leading face's: 1.3's cot θ of the whole impulse gave the edge's and the fling's shares a face's push.
                // Both act over the pass's arc, t = 2α/ω; a pass slower than the step delivers only the step's share of the face's
                // push on the body and of a drive into the rotor (held to the step, as 1.3's hard push: a crawling blade's arc past
                // the step is the next steps'), so a slow blade in soil the body runs through is not one kick.
                double along = crushing * gt - fling * cb, hold = 2 * alpha > omega * FlightCore.Dt ? omega * FlightCore.Dt / (2 * alpha) : 1;
                rotorShare = -along / work * (omega * rc / speed);
                axial = (crushing * ga - fling * sb) / speed * hold;
                if (!_spec.TipSlide)
                {
                    // Model 43's carve (the known-wrong): the tangential impulse × cot θ of the whole drag (below).
                    DetMath.SinCos(theta, out double st0, out double ct0);
                    cot = ct0 / (st0 > 1e-12 ? st0 : 1e-12);
                }
                double cut = path > 0 ? DetMath.Abs(along) / (path * ratio) : 0;
                rec.PeakForce = cut;
                rec.LoadTime = 2 * alpha / omega; // the whole arc: how long it bends the blade is not the step's to say
                broke = Breaks(blade, f, rin, rc, cut, 0, rec.LoadTime, out rec.PeakMoment, out rec.Margin);
                rotorWork = _spec.TipSlide ? work * rotorShare : work;
                if (rotorWork < 0) rotorWork *= hold;
                if (broke >= 0)
                {
                    mode = StrikeMode.Break;
                    newTip = _b.Stations[broke];
                    double fracture = _b.FractureEnergy * f * _area[broke] * blade.ChordShare[broke];
                    work += fracture;
                    rotorWork += fracture;
                }
                rec.SpeedIn = DetMath.Max(0, -Double3.Dot(nrm, motion * (omega * rtip) + at));
            }
            else if (!inside)
            {
                // A hard face past the tip: bend over it or crush back to it.
                if (lever && !(_b.Stations[0] < tip)) return false; // broken at its root the blade is lost (BladeLost): the hub meets it, not a blade
                alpha = faces ? Half(rm, d0, slope, rtip) : DetMath.Acos(rm / rtip);
                DetMath.SinCos(alpha, out double sa, out double ca);
                double along = slope, tilt = rec.Tilt, depth = faces && !(rm > 0) ? d0 + rtip * along : (rtip - rm) * along;
                double kb = _bladeInertia * (_flapFrequency * _flapFrequency + (_spec.FlapSouthwell - 1) * omega * omega);
                double kf = kb / (R * R), mtip = _bladeInertia / (R * R);
                int km = Station(rin / R);
                // The crush lasts the pass's half-arc, and the tip's crush strength is that time's.
                rec.LoadTime = alpha / omega;
                double pressed = crush * Rate(rec.LoadTime), fcrush = pressed * _area[km] * blade.ChordShare[km];
                // The tip clears the face by an axial deflection p/sin β (p its depth along n; model 108's p·cot β is the in-plane
                // overshoot's, p/cos β, with the depth put for it: 0 for a face parallel to the disc).
                double fbend = !(tilt > 1e-12) ? double.PositiveInfinity : faces ? kf * depth / tilt : kf * depth * DetMath.Sqrt(1 - tilt * tilt) / tilt;
                rec.CrushForce = fcrush;
                rec.BendForce = fbend;
                Double3 entry = motion * ca + dir * sa;
                rec.SpeedIn = DetMath.Max(0, -Double3.Dot(nrm, entry * (omega * rtip) + at));
                bool wall = _spec.WallFold;
                if (fbend < fcrush && (!wall || Flaps(blade, f, rtip, fbend, fbend / kf)))
                {
                    // Bend: the slap, then the slide and its wear.
                    mode = StrikeMode.Wear;
                    if (lever) rc = rtip;
                    int kt = Station(DetMath.Max(rin, rtip - 1e-9) / R);
                    // The slap rises over a quarter of the tip's flap period, π/(2·√(k_f/m_tip)).
                    rec.LoadTime = Pi / (2 * DetMath.Sqrt(kf / mtip));
                    double flat = rec.SpeedIn / tilt;
                    double peak = DetMath.Min(flat * DetMath.Sqrt(kf * mtip), crush * Rate(rec.LoadTime) * _b.Chord[kt] * blade.ChordShare[kt] * _spec.SlapWidth);
                    rec.PeakForce = peak;
                    broke = Breaks(blade, f, rtip, rtip, 0, peak, rec.LoadTime, out rec.PeakMoment, out rec.Margin);
                    if (broke >= 0)
                    {
                        mode = StrikeMode.Break;
                        newTip = _b.Stations[broke];
                        work = _b.FractureEnergy * f * _area[broke] * blade.ChordShare[broke];
                    }
                    else
                    {
                        // By the whole arm, as Breaks has it: a quarter of the flap's period reaches the root from any tip (the taper).
                        set = Worst(blade, f * Rate(rec.LoadTime), rtip, peak, out double moment, out double limit);
                        if (set >= 0 && moment > limit)
                        {
                            phi = (moment - limit) / (_spec.PlasticShare * _stiff[set] * blade.ChordShare[set]);
                            mode = StrikeMode.Bend;
                        }
                        else set = -1;
                        double slide = rtip * 2 * alpha;
                        work = mu * fbend * slide;
                        rec.Friction = work;
                        wear = _spec.WearCoefficient * fbend * slide / _b.Hardness;
                        rec.Wear = wear;
                        if (phi > 0) work += 0.5 * (rec.PeakMoment + limit) * phi;
                    }
                    pushN = fbend * Contact(2 * alpha, omega);
                }
                else
                {
                    // Crush back to the face; the face's force on the blade breaks a section first where it can.
                    mode = StrikeMode.Crush;
                    crushPast = true;
                    if (lever) rc = rin;
                    double slide = rtip * alpha, acts = 1; // the share of the pass the face's push acts for
                    int fold = -1;
                    bool rides = false; // it gives way along its span and slides by whole
                    if (!wall)
                    {
                        rec.Friction = mu * fcrush * slide;
                        pushN = fcrush * Contact(alpha, omega);
                    }
                    else
                    {
                        // The section under crush runs back from the tip to the face as the blade turns in, and its friction is paid on it.
                        rec.Friction = mu * Rubbed(blade, pressed, rin, rtip, rm, d0, slope, out double turned);
                        pushN = turned / omega;
                        // A shallow bite the blade takes in its own length: it shortens by it under less than its section's crush.
                        double bite = rtip - rin, give = bite / (Shortening(blade, rin) * slope);
                        rides = give < fcrush;
                        if (rides) fcrush = give;
                        // The fold: the push along the span rises from nothing as the tip enters, less the pull of the blade past the face,
                        // and grows the blade's bow e^G times over the pass, G = P·τ/(4·√(EI·ρA)).
                        double chi = blade.ChordShare[km], stiff = _stiff[km] * chi * _span * R, span = fcrush * slope - omega * omega * Pull(blade, km);
                        rec.Growth = span > 0 ? span * rec.LoadTime / (4 * DetMath.Sqrt(stiff * _b.Density * _area[km] * chi)) : 0;
                        if (rec.Growth > _spec.FoldGrowth)
                        {
                            // It folds at that share e of the pass, under the force it had reached, and snaps half a wave inside the face. It
                            // holds no more than that force over the rest of the bite p: a push whose whole work, F·p·(1 − (1 − e)³)/3, falls
                            // short of the fracture's only bows it.
                            acts = DetMath.Sqrt(_spec.FoldGrowth / rec.Growth);
                            double half = Pi * DetMath.Sqrt(2 * stiff / (span * acts)), left = 1 - acts;
                            fold = km;
                            while (fold > 0 && !(_b.Stations[fold] * R < rin - half)) fold--;
                            rides = fcrush * slope * bite * (1 - left * left * left) / 3 < _b.FractureEnergy * f * _area[fold] * blade.ChordShare[fold];
                            if (rides) fold = -1;
                            rec.LoadTime *= acts;
                        }
                    }
                    crushed = work = pressed * Volume(blade, rin, rtip) + rec.Friction;
                    double reached = fcrush * acts;
                    Double3 across = motion - nrm * Double3.Dot(nrm, motion);
                    double al = across.Length();
                    Double3 force = nrm * reached - (al > 0 ? across * (mu * reached / al) : default);
                    rec.PeakForce = reached;
                    broke = Breaks(blade, f, rin, rin, DetMath.Abs(Double3.Dot(force, motion)), DetMath.Abs(Double3.Dot(force, axis)), rec.LoadTime,
                        out rec.PeakMoment, out rec.Margin);
                    if (broke >= 0 && wall) acts /= rec.Margin; // the force its section failed at came sooner
                    if (broke < 0) broke = fold;
                    if (broke >= 0)
                    {
                        mode = StrikeMode.Break;
                        newTip = _b.Stations[broke];
                        work = _b.FractureEnergy * f * _area[broke] * blade.ChordShare[broke];
                        if (wall)
                        {
                            // Until then its end rubs along the face: the push of a force rising in time, its friction at r_in paid by the rotor
                            // up to what winds the blade up to its strength (Wound), where it lets go.
                            double rub = 0.5 * mu * fcrush * rin * alpha, most = Wound(blade, f * Rate(rec.LoadTime), rin);
                            if (rub * acts * acts > most) acts = DetMath.Sqrt(most / rub);
                            pushN = 0.5 * fcrush * acts * acts * alpha / omega;
                            rec.Friction = rub * acts * acts;
                            work += rec.Friction;
                        }
                    }
                    else if (rides)
                    {
                        // It slides by on its end, pushed in and let out again over the whole arc 2α, at the force it had reached: its friction, up
                        // to what winds it up, and its wear.
                        mode = StrikeMode.Wear;
                        double turn = fcrush * acts * (2 - acts) * alpha, most = Wound(blade, f * Rate(rec.LoadTime), rin);
                        if (mu * rin * turn > most) turn = most / (mu * rin);
                        pushN = turn / omega;
                        rec.Friction = work = mu * rin * turn;
                        rec.Wear = wear = _spec.WearCoefficient * rin * turn / _b.Hardness;
                    }
                    else newTip = rin / R;
                    if (wall) risen = fcrush * acts;
                }
            }
            else
            {
                // A hard shape inside the rim: the leading edge into it, across its width.
                double w = rout - rm;
                rc = 0.5 * (rm + rout);
                alpha = 0.5 * w / rc;
                int k = Station(rc / R);
                // The shape crosses the chord at the blade's speed into it: that is the crush's time.
                rec.SpeedIn = DetMath.Max(0, omega * rc + Double3.Dot(at, motion));
                rec.LoadTime = _b.Chord[k] * blade.ChordShare[k] / rec.SpeedIn;
                double force = crush * Rate(rec.LoadTime) * _b.Thickness[k] * w;
                rec.CrushForce = rec.PeakForce = force;
                broke = Breaks(blade, f, rm, rc, force, 0, rec.LoadTime, out rec.PeakMoment, out rec.Margin);
                if (broke >= 0)
                {
                    mode = StrikeMode.Break;
                    newTip = _b.Stations[broke];
                    work = _b.FractureEnergy * f * _area[broke] * blade.ChordShare[broke];
                }
                else
                {
                    mode = StrikeMode.Crush;
                    newTip = rm / R;
                    work = force * _b.Chord[k] * blade.ChordShare[k];
                }
            }
            rec.Station = broke >= 0 ? broke : set;
            if (double.IsNaN(rotorWork)) rotorWork = work;
            if (paid > 0 && rotorWork > 0)
            {
                // A pass is the whole arc's at its depth, so one that meets the same passage deeper owes only the rest: of a hard face's rub, of a
                // softer one's carve. What the depth does to the blade is its own.
                double whole = hard ? rec.Friction : rotorWork, due = DetMath.Min(paid, whole), keep = whole > 0 ? 1 - due / whole : 1;
                work -= due;
                rotorWork -= due;
                rec.Friction *= keep;
                rec.Wear *= keep;
                wear *= keep;
                pushN *= keep;
                axial *= keep;
                carveCrush *= keep;
            }

            // The rotor's energy: a dip, or a stop on the face with the damage cut short (design 6). A carve's body share is the
            // body's (its impulse, below); a body moving through the soil faster than its blades screw can even drive the rotor.
            double energy = 0.5 * J * omega * omega, share = 1, after, arc = alpha;
            bool jam = !(rotorWork < energy);
            if (jam)
            {
                share = rotorWork > 0 ? energy / rotorWork : 1;
                after = 0;
                if (mode == StrikeMode.Crush && !(hard && inside)) newTip = tip - share * (tip - newTip);
                if (mode == StrikeMode.Break)
                {
                    // Short of the fracture's work the section holds: the blade presses the face, crushing that share of its depth (of a wall's
                    // that stopped it, the share of the work to crush it back); in a carve it stands in what it carved, the rest of it owed as
                    // any stopped carve's (GrooveEnds).
                    mode = _ends && !hard ? StrikeMode.Carve : StrikeMode.Crush;
                    newTip = hard && !inside ? tip - (crushPast && _spec.WallFold ? DetMath.Min(1, energy / crushed) : share) * (tip - rin / R) : tip;
                    broke = -1;
                }
                if (hard && inside)
                {
                    // A hard shape inside the rim crushes the leading edge back through the chord against its force σ_c·t·w (1.3b):
                    // the rotor's energy reaches E/F of the chord left, a notch across the shape's width (design 6: the chip's size
                    // given the energy; 1.3 trimmed the tip by the crush's share and left a held break's section whole).
                    int kn = Station(rc / R);
                    notch = DetMath.Min(energy / rec.CrushForce, _b.Chord[kn] * blade.ChordShare[kn]);
                    newTip = tip;
                }
                phi *= share;
                wear *= share;
                // The rest of a jammed carve is carved at the motor's crawl, not at the jam's speed: only its crush is left (a
                // stopped blade flings nothing; the tip slide), the rotor's share of it.
                double rest = _spec.TipSlide ? carveCrush * rotorShare : rotorWork;
                if (_free && mode == StrikeMode.Carve) arc = Arc(g, chain, d, hub, axis, now.Attitude, psi, standing ? -alpha : alpha, rtip);
                if (mode == StrikeMode.Carve && rest > 0)
                {
                    _pending[c] = new Pending
                    {
                        Active = true, Groove = soil && _grooves, Object = obj, Shape = shape, Blade = b, Left = _spec.TipSlide ? rest * (1 - share) : rotorWork - energy, Work = rest,
                        Entry = standing ? psi : psi - arc, Psi = standing ? psi + arc : psi,
                        WearRate = soil ? _sand[surface] : 0, From = rin / R, Material = material, Surface = surface, Point = m.Point,
                        Stuck = hub + Radial(now.Attitude, (standing ? psi : psi - arc) + arc * share, c) * rc,
                    };
                }
            }
            else after = DetMath.Sqrt(omega * omega - 2 * rotorWork / J);
            double used = jam ? energy : rotorWork;
            if (rec.Volume > 0) Widen(c, share, rtip - rm);

            // The impulses: the reaction about the axis, the tangential one at the meeting point, the face's push (a hard face's
            // along n, a carve's along the axis: its face's share, Section).
            // A face past the tip drags the blade along its motion all round its arc 2α: the body takes the mean of that direction,
            // sin α/α of the drag (design 11's addendum: 0 for a face parallel to the disc, whose drag turns with the blades; 1 − α²/6
            // for a graze).
            double kappa = 1;
            if (faces && !inside && alpha > 0)
            {
                DetMath.SinCos(alpha, out double sk, out _);
                kappa = sk / alpha;
            }
            double lost = J * (omega - after), tangential = rc > 0 ? lost * kappa / rc : 0, push = pushN * share;
            Double3 where = m.Point;
            if (lever)
            {
                // The rotor drives its blade into a hard face: the push along n is one whose friction, μ·push at r_c, the rotor's lost momentum
                // pays for. A blade sliding over the face has it at its tip, sin α/α of r_tip out along the meeting on the arc's mean.
                if (mu * push * rc > lost) push = lost / (mu * rc);
                if (!crushPast) where = where + dir * (rtip * kappa - rm);
            }
            Double3 external = motion * -tangential + nrm * push
                + axis * (double.IsNaN(cot) ? axial * share : tangential * cot);
            Double3 reaction = new Double3(0, -s * lost, 0);
            // The shaft's bearing passes the body no moment about its axis: whatever the impulse has there turned the rotor.
            if (lever) reaction = new Double3(0, -Double3.Cross(now.Attitude.InverseRotate(where - hub), now.Attitude.InverseRotate(external)).Y, 0);
            impulse = impulse + external;
            angular = angular + reaction + Double3.Cross(now.Attitude.InverseRotate(where - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(external));
            now.RotorSpeed[c] = after;
            if (jam && !standing)
                Hold(ref now, c, b, mode == StrikeMode.Carve ? psi - arc + arc * share
                    : psi - (faces && !inside ? Half(rm, d0, slope, newTip * R) : Entry(rm, newTip * R, alpha, inside)));

            // The damage.
            double before = Mass(blade);
            bool damaged = false;
            if (notch > 0 && Notch(blade, rc, rec.Exit - rm, notch, out double lo))
            {
                damaged = true;
                Damaged(i, d, b, StrikeMode.Crush, obj, shape, material, surface, m.Point, blade.TipRadius, before - Mass(blade), lo, events);
                before = Mass(blade);
            }
            if (newTip < tip)
            {
                blade.Trim(newTip);
                damaged = true;
                Damaged(i, d, b, mode == StrikeMode.Break ? StrikeMode.Break : StrikeMode.Crush, obj, shape, material, surface, m.Point, blade.TipRadius,
                    before - Mass(blade), newTip, events);
                before = Mass(blade);
            }
            if (phi > 0 && set >= 0)
            {
                double sign = Double3.Dot(nrm, axis) < 0 ? -1 : 1;
                for (int j = set + 1; j < _stations; j++)
                    blade.FlapSet[j] += sign * phi * (_b.Stations[j] - _b.Stations[set]) * R;
                damaged = true;
                Damaged(i, d, b, StrikeMode.Bend, obj, shape, material, surface, m.Point, blade.TipRadius, 0, _b.Stations[set], events);
            }
            if (wear > 0 && Wear(blade, rin / R, wear))
            {
                damaged = true;
                Damaged(i, d, b, StrikeMode.Wear, obj, shape, material, surface, m.Point, blade.TipRadius, before - Mass(blade), rin / R, events);
            }
            if (damaged) Sever(i, d, b, blade, obj, shape, material, surface, m.Point, events);

            rec.Mode = mode;
            rec.Work = work;
            rec.Used = used;
            rec.SpeedAfter = after;
            rec.TipAfter = blade.TipRadius;
            rec.Jammed = jam;
            rec.Impulse = external;
            rec.Reaction = reaction;
            Strike(i, d, b, obj, shape, material, surface, rec, events);
            if (jam && Jams(c, soil && !hard || _free))
            {
                FlightEvent e = Of(EventKind.RotorJammed, d, obj, shape, material, surface, m.Point);
                e.Index = (byte)c;
                e.A = rotorWork;
                e.B = energy;
                e.C = share;
                events.Add(e);
            }
            // The hub's load (p7f-damage 1.6, design 9): the face's impulse over the pass's contact time, its arc over ω held to the
            // step as its push is and, with the reach, at least the struck section's shear crossing (a shorter push is no beam's load yet:
            // its impulse counts over that time, as Breaks has it), at the meeting point, into the shaft and its bearings; at most the
            // pass's peak force (a break's at the force its section failed at, the peak over its margin), along the span at most the blade's column
            // (MotorShaft.ColumnLoad) and across it at most what turns the rotor, its lost angular momentum over the contact time
            // and its motor's stalled drive, over the radius.
            // A wall that stops a blade (ContactSpec.WallFold) loads the hub with the force its push rose to, for the time that gives the push.
            MotorShaft shafts = _contacts.Shafts;
            if (shafts != null && omega > 0)
            {
                FlightEvent cause = new FlightEvent { Object = obj, Shape = shape, Material = material, Surface = surface, Point = m.Point };
                double peak = risen > 0 ? risen : broke >= 0 && rec.Margin > 1 ? rec.PeakForce / rec.Margin : rec.PeakForce, crossing = _spec.StrikeReach ? _shearEdge[Station(rc / R)] : 0;
                shafts.Strike(c, now.Attitude.InverseRotate(where - now.Position), now.Attitude.InverseRotate(external),
                    DetMath.Max(risen > 0 ? push / risen : Contact(crushPast ? alpha : 2 * alpha, omega), crossing), peak, DetMath.Abs(lost), Wrap(psi - TwoPi * b / _blades), omega, events, cause);
            }
            Slot(ref now, c, b, material, used, external.Length(), rin);
            Last = rec;
            Record?.Add(rec);
            Passes++;
            return damaged;
        }

        // ---- The groove a turning rotor carves in soil (w27-pilot-flight 1.6d, docs/reviews/w27-grinding.md design G2) ----------------

        /// <summary>A rotor's groove: the face it is in; its soil's strength over the table's; its floor's depth past the face along the
        /// disc, m. Of a pass that stopped short (a jam): what it reached for (Wanted; its blade's heights in _owed), the share of it
        /// cut in the memory (Cut) and the share its work has paid for so far (Paid), and the floor's depth before it and with it whole.
        /// Held is the share of what the memory read that the blade's solid holds (Carves; 1 but for a touch).</summary>
        struct Groove
        {
            public bool Open;
            public int Object, Shape;
            public byte Surface;
            public double Strength, Depth, Cut, Paid, From, To, Held;
            public GrooveMemory.Sweep Wanted;
        }

        /// <summary>Each rotor's groove after the step: its floor's depth past the face along the disc, m, and its soil's strength over
        /// the table's; 0 before its first.</summary>
        public void Trace(ref StepTrace trace)
        {
            for (int c = 0; c < 4; c++)
            {
                trace.GrooveDepth[c] = _groove[c].Depth;
                trace.GrooveStrength[c] = _groove[c].Strength;
            }
        }

        /// <summary>
        /// The soil a pass carves (design G2): the part of the blade's swept solid, its sections' frontal heights h_k = c·|sin θ| +
        /// t·|cos θ| about the disc's plane from its root to its tip, that lies in the soil and that no pass of this rotor has cut
        /// (GrooveMemory, which holds what is cut and is exact for what it names), and moment its ∫r²dV, the fling's, each bit of soil
        /// at the radius it is cut at. The soil is the face's side of its plane; a thin skin's ends at its far side (far), a shape
        /// inside the rim is the circle between near and far. A groove is new, its strength drawn ("soil.cohesion"), on another face
        /// (a disc's contact keeps the surface it was made on, so not at a border between two soils) and where the pass's soil lies
        /// apart from all the rotor has cut.
        /// A pass that only touches the soil (its tip under a cell past the face) carves what the solid holds there and no more (GrooveEnds,
        /// Holds): the memory counts a cell of 6 mm³ by its middle, whatever is left of the blade's depth, and over the microradian of arc of a tip
        /// a nanometre in, that cell's work was meganewtons. What the pass does not pay stays uncut.
        /// </summary>
        void Carves(int c, int obj, int shape, byte surface, Double3 hub, Double3 axis, in BladeCut.Meeting m, Double3 motion, BladeState blade,
            double near, double far, bool inside, out double volume, out double moment)
        {
            GrooveMemory.Sweep sweep = Solid(hub, axis, m, motion, blade, near, far, inside);
            Carves(c, obj, shape, surface, sweep, out volume, out moment);
            if (!(volume > 0) || !_ends || inside || !(near > 0 && sweep.Tip - near < GrooveMemory.Cell)) return;
            Holds(sweep, out double most, out double polar);
            if (!(most < volume)) return;
            _groove[c].Held = most / volume;
            volume = most;
            moment = polar;
            if (!(most > 0)) _cuts[c].Undo();
        }

        void Carves(int c, int obj, int shape, byte surface, in GrooveMemory.Sweep sweep, out double volume, out double moment)
        {
            ref Groove g = ref _groove[c];
            Settle(c);
            _cuts[c].Cut(sweep, _heights, 1, true, out volume, out moment);
            if (!(volume > 0)) return;
            if (!(g.Open && g.Object == obj && g.Shape == shape && g.Surface == surface) || _cuts[c].Apart)
                g = new Groove { Open = true, Object = obj, Shape = shape, Surface = surface, Strength = 1 + Cohesion() };
            g.Wanted = sweep;
            g.Held = 1;
        }

        // A blade's solid at a pass (GrooveMemory.Sweep), its stations' heights and half widths into _heights and _halves.
        GrooveMemory.Sweep Solid(Double3 hub, Double3 axis, in BladeCut.Meeting m, Double3 motion, BladeState blade, double near, double far, bool inside)
        {
            Heights(blade);
            return new GrooveMemory.Sweep
            {
                Hub = hub, Axis = axis, Along = motion, Dir = m.Direction, Point = m.Point, Normal = m.Normal, Root = (_b.Stations[0] - 0.5 * _span) * _radius,
                Span = _span * _radius, Tip = blade.TipRadius * _radius, Near = near, Far = far, Inside = inside,
            };
        }

        // A blade's stations' frontal heights across their own motion, m (design 5's h at no body speed), into _heights, and half their widths
        // along it into _halves.
        void Heights(BladeState blade)
        {
            for (int k = 0; k < _stations; k++)
            {
                DetMath.SinCos(_b.SectionAngle[k] + blade.FactoryPitch + blade.PitchSet[k], out double st, out double ct);
                double chord = _b.Chord[k] * blade.ChordShare[k], thick = _b.Thickness[k];
                _heights[k] = chord * DetMath.Abs(st) + thick * DetMath.Abs(ct);
                _halves[k] = 0.5 * (chord * DetMath.Abs(ct) + thick * DetMath.Abs(st));
            }
        }

        // The soil a blade's solid holds past a face's plane, m³, and its ∫r²dV, m⁵: station by station, its height about the disc's plane past
        // the face (Depth), in closed form.
        void Holds(in GrooveMemory.Sweep s, out double volume, out double moment)
        {
            volume = moment = 0;
            double slope = DetMath.Max(0, -Double3.Dot(s.Normal, s.Dir)), tilt = DetMath.Abs(Double3.Dot(s.Normal, s.Axis)), hub = -Double3.Dot(s.Normal, s.Hub - s.Point);
            for (int k = 0; k < _stations; k++)
            {
                double lo = s.Root + k * s.Span, hi = DetMath.Min(lo + s.Span, s.Tip), h = _heights[k], d0 = hub + 0.5 * h * tilt;
                if (!(hi > lo) || !(d0 + hi * slope > 0)) continue;
                double xm = d0 >= slope * hi ? -hi : -d0 / slope;
                Depth(hi, lo, d0, slope, tilt, h, xm, out double fill, out double fillS);
                volume += fill * h * (Segment(hi, xm) - Segment(lo, xm));
                moment += fillS * h * (Polar(hi, xm) - Polar(lo, xm));
            }
        }

        // The next groove's strength over the table's less 1 (DrawNormal's sum of 12 uniforms, in a step, so without its record).
        double Cohesion()
        {
            double sum = -6;
            for (int i = 0; i < 12; i++) sum += _cohesionStream.NextUnit();
            double bound = _spec.SoilCohesionBound;
            return DetMath.Max(-bound, DetMath.Min(bound, sum * _spec.SoilCohesionSigma));
        }

        // A pass's soil is cut: all of it when the pass is through, else the share the rotor's energy paid for, the rest as its
        // work is paid (Grind, Settle). reach is the blade's tip past the face's chord, m.
        void Widen(int c, double share, double reach)
        {
            ref Groove g = ref _groove[c];
            g.From = g.Depth;
            g.To = DetMath.Max(g.Depth, reach);
            g.Paid = share < 1 ? share : 1;
            g.Depth = g.From + g.Paid * (g.To - g.From);
            g.Cut = g.Paid *= g.Held; // of a touch, the share its solid held
            if (!(g.Cut < 1)) return;
            Array.Copy(_heights, _owed[c], _stations); // still the pass's blade's, as it met the soil
            _cuts[c].Undo();
            _cuts[c].Cut(g.Wanted, _owed[c], g.Cut, false, out _, out _);
        }

        // A stopped pass's work, paid since it was last cut into the memory, is cut before the soil is read again.
        void Settle(int c)
        {
            ref Groove g = ref _groove[c];
            if (!(g.Paid > g.Cut)) return;
            _cuts[c].Cut(g.Wanted, _owed[c], (g.Paid - g.Cut) / (1 - g.Cut), false, out _, out _);
            g.Cut = g.Paid;
        }

        /// <summary>
        /// The radius (m) a pass's stone sits at (w27-pilot-flight 1.9b, w27-strikes 2.2): stones lie anywhere in the soil, so it is met inside r
        /// with the share of the pass's area that lies inside r, Segment(r, x_m) less a thin skin's far side; draw (0-1) picks the share, and 24
        /// halvings between lo and hi (the blade's span in the soil) solve it to 1e-8 of the span. A soil shape inside the rim is the circle
        /// between lo and hi, cut by the blade's arc taken straight.
        /// </summary>
        public static double Place(double draw, double lo, double hi, double xm, double far, bool inside)
        {
            double q = 0.5 * (hi - lo), mid = 0.5 * (lo + hi);
            double Within(double r) => inside ? Pi * q * q - Segment(q, r - mid) : Segment(r, xm) - Segment(r, far);
            double from = Within(lo), aim = from + draw * (Within(hi) - from);
            for (int k = 0; k < 24; k++)
            {
                double r = 0.5 * (lo + hi);
                if (Within(r) < aim) lo = r;
                else hi = r;
            }
            return 0.5 * (lo + hi);
        }

        // A station nicked or worn through holds nothing: the blade ends at its inner edge (w27-strikes 2.3), logged as a crush.
        void Sever(int i, in ContactShape d, int b, BladeState blade, int obj, int shape, ushort material, byte surface, Double3 point, StepEvents events)
        {
            if (!_stoneLaw) return;
            for (int k = 0; k < _stations; k++)
            {
                if (blade.ChordShare[k] > 0 || !(blade.Inside(_b.Stations[k], _span) > 0)) continue;
                double before = Mass(blade), cut = _b.Stations[k] - 0.5 * _span;
                blade.Trim(cut);
                Damaged(i, d, b, StrikeMode.Crush, obj, shape, material, surface, point, blade.TipRadius, before - Mass(blade), cut, events);
                return;
            }
        }

        /// <summary>A stone against the leading edge (Meet): its mass (kg), the edge's crush force and the push it makes (N) and the time that acts (s),
        /// the station it breaks (-1 none) with its moment (N·m) and share of the strength (Breaks), the nick it leaves if none breaks (m), and
        /// whether it bounces off the edge's stiffness instead of crushing it.</summary>
        public struct StoneHit
        {
            public double Mass, Crush, Force, Time, Moment, Margin, Nick;
            public int Broke;
            public bool Bounce;
        }

        /// <summary>
        /// What a free stone of diameter w does to a blade that meets it at radius rc and speed u (w27-pilot-flight 1.9a and 1.9b, w27-strikes 2.1).
        /// The edge crushes across it at F = σ_c·φ·t·w until the stone has the blade's speed, m_s·u/F (φ the rate's at that time, the
        /// section's own crossing at least), or, slow, it bounces on the edge's stiffness, F = u·√(k·m_s) for half the contact's period. That
        /// takes the blade as rigid, so its bending (F over the reach) is held to what the stone's speed imposes (derived): the section gives
        /// way, and a point of a long beam struck at u is bent by u·√(EI·ρA) at the most, however heavy the striker (at a hit, exactly that
        /// for one that does not slow); inboard it grows by the taper's Z, as the reach does.
        /// The nick ends sooner too: the edge gives at v = F·√t/(ρA·√(2πa)) (a point load on a long beam), so the crush lasts until
        /// F·(t/m_s + √t/(ρA·√(2πa))) = u, and is F·t·(t/(2·m_s) + √t/(3·ρA·√(2πa))) deep; a blade that did not give, ½·m_s·u²/F.
        /// Without ContactSpec.StoneLaw the speed holds nothing and the nick is the rigid blade's (model 133).
        /// </summary>
        public StoneHit Meet(BladeState blade, double f, double rc, double u, double w)
        {
            int k = Station(rc / _radius);
            double ms = _stoneDensity * Pi * w * w * w / 6;
            double crush = _b.CrushStrength * f * _b.Thickness[k] * w, elastic = u * DetMath.Sqrt(_b.FlexuralModulus * w * ms);
            crush *= Rate(DetMath.Max(ms * u / crush, _shearEdge[k]));
            var hit = new StoneHit { Mass = ms, Crush = crush, Force = DetMath.Min(crush, elastic), Bounce = elastic < crush };
            hit.Time = hit.Bounce ? Pi * DetMath.Sqrt(ms / (_b.FlexuralModulus * w)) : ms * u / crush;
            if (!_stoneLaw)
            {
                hit.Broke = Breaks(blade, f, rc, rc, hit.Force, 0, hit.Time, out hit.Moment, out hit.Margin);
                hit.Nick = 0.5 * ms * u * u / crush; // model 133's: a bounce leaves it too where its break stops the rotor (Stone)
                return hit;
            }
            double chi = blade.ChordShare[k];
            hit.Broke = Breaks(blade, f, rc, rc, hit.Force, 0, hit.Time, out hit.Moment, out hit.Margin, u * _give[k] * chi * chi / _waveEdge[k]);
            if (hit.Bounce) return hit;
            double recoil = _recoil[k] * chi * DetMath.Sqrt(chi), half = 0.5 * ms / recoil, root = DetMath.Sqrt(half * half + ms * u / crush) - half, t = root * root;
            hit.Nick = crush * t * (0.5 * t / ms + root / (3 * recoil));
            return hit;
        }

        // ---- A slow rotor's blades, and a resting one's (w27-pilot-flight 1.9d, docs/reviews/w27-strikes.md section 7) --------------------------

        /// <summary>
        /// A rotor whose blades come at least this long apart (s) is slow: under 4,000 rpm on three blades. A pass is counted where a blade crosses the
        /// azimuth of the face's nearest point, and takes the whole arc's soil there at once: right while the hub goes under a frontal
        /// height between two blades. Numerical: h/v at one height and one speed, 10 mm (the blade at mid-span) at 2 m/s; at 3 mm, the outer third's,
        /// it would be 13,000 rpm. It switches between two ways of taking one law and is no property of the blade. A slower blade is in the
        /// face for many steps, or the face comes past it before it crosses at all, up to 0.25 s and half a metre of fall at the rest speed.
        /// </summary>
        public const double StandTime = 0.005;

        /// <summary>A slow rotor's blade's stay in a face: how far past its tip its passes have met a face that is no soil, less what the tip has come out by since
        /// (Past, m), and what they have paid for there (Paid, J: Owed); in soil, how far it bends flatwise behind its hub's way along the axis and by its own
        /// pitch (m), and what the sand has worn off it so far (m³) and from where (r/R), put on the blade as it leaves, with where that was, as
        /// a grind's is at its end.</summary>
        struct Stay
        {
            public double Past, Paid, Lag, Lift, Worn, From;
            public int Object, Shape;
            public ushort Material;
            public byte Surface;
            public Double3 Point;
        }

        /// <summary>
        /// A slow rotor's blades in soil (w27-strikes 7): each pays its pass step by step, for what it moved into. In a step a blade covers the
        /// solid between where it stood and where it stands, its width across it (GrooveMemory.Sweep.Half), and the part of that no pass, no
        /// blade and no dent has cut is its soil, V, about its centroid, r_c from the axis. It is the carve's law over the step (derived):
        /// - Edgewise the soil's crush at the groove's strength and its fling, p + ρ·u², on the frontal area that met it, V over the way u·Dt
        ///   and at most the blade's own in the soil, h·L. The rotor's speed after it is the one at which the push is taken, so it stops a
        ///   blade in the soil and never throws it back (implicit: J·Δω = I_t·r_c).
        /// - End-on, what else of V the hub's motion brought in along the blade, p over the end that met it.
        /// - Flatwise the blade is its flap's spring, k = K_β/r², far softer than soil under its face (1.7 N/mm at 0.9 R against 100 N and more): it bends
        ///   behind its hub's way along the axis, and ahead by its own pitch as it slices, until that carries p on its face c·L; only
        ///   then does it cut flatwise. What it is bent by is its push on the hub, and what its hub bends it by rubs the soil (μ_k).
        /// Rotor and body pay for V by what each moved. Nothing is owed: a rotor that stops here comes to rest in the next step, its blades
        /// in their own holes. True when it changed a blade. held is the blade a stopped carve holds in this face (Grind's), −1 for none.
        /// </summary>
        bool Wade(int i, in ContactShape d, int c, ref FlightState now, in MassProperties body, int obj, int shape, ushort material, byte surface,
            in MaterialRow row, in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 hub, Double3 axis, in BladeCut.Meeting m, double psi, double sweep,
            int held, StepEvents events, ref Double3 impulse, ref Double3 angular, ref int stood)
        {
            double slope = DetMath.Max(0, -Double3.Dot(m.Normal, m.Direction)), d0 = m.Radius > 0 ? -m.Radius * slope : m.Depth;
            BladeCut.Along(g, chain, hub, axis, m.Direction, d.HalfThickness, _radius, out _, out double rout, out _, out _);
            bool changed = false;
            for (int b = 0; b < _blades && now.RotorSpeed[c] > 0; b++)
            {
                double rtip = _propulsion.Rotor(c).Blade(b).TipRadius * _radius, to = now.RotorAngle[c] + TwoPi * b / _blades, past = Wrap(to - psi), near = 1;
                if (b == held || !(m.Radius < rtip)) continue;
                if (past > sweep)
                {
                    // It crossed no azimuth of the nearest point: the nearer end of its way is the deepest it came.
                    DetMath.SinCos(past, out _, out double end);
                    DetMath.SinCos(past - sweep, out _, out double start);
                    near = DetMath.Max(end, start);
                }
                if (!(d0 + (rtip * near + _widest) * slope > 0)) continue;
                bool inside = rout < rtip && !BladeCut.Wide(g, chain, hub, axis, m.Direction, d.HalfThickness, m.Radius, rout, rtip);
                if (Wade(i, d, c, b, ref now, body, obj, shape, material, surface, row, hub, axis, m, rout < rtip ? rout : double.PositiveInfinity, inside, to, sweep,
                    events, ref impulse, ref angular, ref stood)) changed = true;
            }
            return changed;
        }

        // One slow blade's step in soil (Wade), from azimuth to − sweep to to.
        bool Wade(int i, in ContactShape d, int c, int b, ref FlightState now, in MassProperties body, int obj, int shape, ushort material, byte surface,
            in MaterialRow row, Double3 hub, Double3 axis, in BladeCut.Meeting m, double far, bool inside, double to, double sweep, StepEvents events,
            ref Double3 impulse, ref Double3 angular, ref int stood)
        {
            BladeState blade = _propulsion.Rotor(c).Blade(b);
            double R = _radius, s = _spin[c], tip = blade.TipRadius, rtip = tip * R, root = (_b.Stations[0] - 0.5 * _span) * R;
            Double3 dir = Radial(now.Attitude, to, c), motion = Double3.Cross(axis, m.Direction) * -s;
            GrooveMemory.Sweep swath = Solid(hub, axis, m, motion, blade, m.Radius, far, inside);
            swath.Blade = dir;
            swath.Was = Radial(now.Attitude, to - sweep, c);
            swath.Half = _halves;
            Carves(c, obj, shape, surface, swath, out double volume, out double moment);
            if (!(volume > 0)) return false; // in its own hole
            stood |= 1 << b;

            // Flatwise: the blade's spring at its middle in the soil, and how far it winds before the soil yields under its face.
            double toward = Double3.Dot(dir, m.Direction), rin = DetMath.Min(rtip, m.Radius > 0 ? toward > 0 ? DetMath.Max(root, m.Radius / toward) : rtip : root);
            double rc = 0.5 * (rin + rtip), omega = now.RotorSpeed[c], pressure = row.CrushStrength * _groove[c].Strength;
            double spring = _bladeInertia * (_flapFrequency * _flapFrequency + (_spec.FlapSouthwell - 1) * omega * omega) / (rc * rc);
            double most = pressure * 2 * _halves[Station(rc / R)] * (rtip - rin) / spring;
            ref Stay stay = ref _stays[c * _blades + b];
            double along = Double3.Dot(PointVelocity(now, hub + dir * rc), axis) * FlightCore.Dt, was = stay.Lag, stones = 0;
            stay.Lag = DetMath.Max(-most, DetMath.Min(most, stay.Lag + along));
            double yielded = DetMath.Abs(along - (stay.Lag - was));
            swath.Hub = hub - axis * stay.Lag;
            bool changed = false, cuts;
            for (bool drawn = false; ; drawn = true)
            {
                _cuts[c].Undo();
                Heights(blade);
                Carves(c, obj, shape, surface, swath, out volume, out moment);
                cuts = volume > 0;
                if (!cuts) break; // it lies on the soil, bent
                dir = _cuts[c].Centre;
                dir = dir * (1 / dir.Length());
                rc = DetMath.Sqrt(moment / volume);
                toward = Double3.Dot(dir, m.Direction);
                rin = DetMath.Min(rc, m.Radius > 0 && toward > 0 ? DetMath.Max(root, m.Radius / toward) : root);
                if (drawn || !(_stones[surface] > 0)) break;
                // The soil's stones, as a pass meets them (Stone): the volume's own share of them, grown by a stone's radius about it.
                double w = _stoneSize[surface];
                stones = _stones[surface] * volume * (1 + w / _heights[Station(rc / R)]) * (1 + 0.5 * w / DetMath.Max(rtip - rin, 0.5 * w)) / (Pi * w * w * w / 6);
                double draw = (_stoneStream.BitsAt(_stoneDraws++) >> 11) * (1.0 / 9007199254740992.0);
                if (!(draw < 1 - DetMath.Exp(-stones))) break;
                _cuts[c].Undo();
                // Where along the blade, by the area its line sweeps in the soil inside each radius (Place): a sector, the hub's own way across it,
                // which would spread them evenly, left out.
                double sits = rc;
                if (_stoneLaw) sits = Place((_stoneStream.BitsAt(_stoneDraws++) >> 11) * (1.0 / 9007199254740992.0), rin, DetMath.Min(rtip, far), -rtip, rtip, false);
                changed |= Stone(i, d, c, b, ref now, body, obj, shape, material, surface, hub, dir, Double3.Cross(axis, dir) * -s, sits, stones, events, ref impulse, ref angular);
                tip = blade.TipRadius;
                rtip = tip * R;
                swath.Tip = rtip;
                if (!(now.RotorSpeed[c] > 0) || !(m.Radius < rtip)) return changed;
            }
            if (cuts) Widen(c, 1, DetMath.Max(0, rtip * toward - m.Radius));

            motion = Double3.Cross(axis, dir) * -s;
            omega = now.RotorSpeed[c];
            int k = Station(rc / R);
            double J = _propulsion.Inertia(c), f = _strength[c * _blades + b], length = rtip - rin, front = _heights[k] * length * FlightCore.Dt;
            double rub = row.KineticFriction * spring * DetMath.Abs(stay.Lag) * FlightCore.Dt;
            Double3 point = hub + dir * rc, moving = PointVelocity(now, point);
            double drift = Double3.Dot(moving, motion);
            // The speed it leaves the rotor with: J·(ω' − ω) = I_t(ω')·r_c, whose two sides cross once.
            double top = omega * rc + DetMath.Abs(drift), lo = 0, hi = omega + ((pressure + row.Density * top * top) * front + rub) * rc / J, u, met;
            for (int n = 0; n < SpeedSteps; n++)
            {
                double w = 0.5 * (lo + hi);
                if (J * (w - omega) > Drag(w, omega, rc, drift, volume, front, pressure, row.Density, rub, out _, out _) * rc) hi = w;
                else lo = w;
            }
            double after = lo > 0 ? 0.5 * (lo + hi) : 0;
            Drag(after, omega, rc, drift, volume, front, pressure, row.Density, rub, out u, out met);
            DetMath.SinCos(_b.SectionAngle[k] + blade.FactoryPitch + blade.PitchSet[k], out double st, out double ct);
            double wound = most * met / front;
            stay.Lift = DetMath.Max(-wound, DetMath.Min(wound, stay.Lift + (after * rc + drift) * FlightCore.Dt * st / ct));
            // What else came in: flatwise where the soil yielded, which the blade's push pays, and the rest along the blade, at most over its end.
            double inward = Double3.Dot(moving, dir), end = 2 * _halves[k] * _heights[k] * FlightCore.Dt;
            double rest = DetMath.Max(0, volume - met * u - 2 * _halves[k] * length * yielded);
            end = pressure * (rest < end * DetMath.Abs(inward) ? rest / DetMath.Abs(inward) : inward != 0 ? end : 0) * (inward < 0 ? 1 : -1);
            double lost = J * (omega - after), used = 0.5 * J * (omega * omega - after * after), press = spring * (stay.Lift - stay.Lag), carve = (pressure + row.Density * u * u) * volume;
            var rec = new PassRecord
            {
                Corner = c, Blade = b, Mode = StrikeMode.Carve, Radius = rin, Exit = far, Work = carve + rub * u, Friction = rub * u, Used = used, SpeedBefore = omega, SpeedAfter = after, Inertia = J,
                TipBefore = tip, TipAfter = tip, SpeedIn = DetMath.Max(0, -Double3.Dot(m.Normal, moving + motion * (omega * rc))), Tilt = DetMath.Abs(Double3.Dot(m.Normal, axis)),
                PeakForce = DetMath.Abs(lost) / rc / FlightCore.Dt, BendForce = DetMath.Abs(press), Fling = row.Density * u * u * volume, Stones = stones, Volume = volume,
                Strength = _groove[c].Strength, LoadTime = 2 * (m.Radius > 0 ? DetMath.Acos(m.Radius / rtip) : Pi) / omega, Jammed = omega > _spec.BladeRestSpeed && !(after > _spec.BladeRestSpeed),
                Point = point, Normal = m.Normal, Motion = motion, Body = moving, Wade = true,
            };
            // The blade bends under both for its whole way through, as a pass's does.
            rec.Station = Breaks(blade, f, rin, rc, rec.PeakForce, rec.BendForce, rec.LoadTime, out rec.PeakMoment, out rec.Margin);
            Double3 external = motion * (-lost / rc) + axis * (press * FlightCore.Dt) + dir * end, reaction = new Double3(0, -s * lost, 0);
            impulse = impulse + external;
            angular = angular + reaction + Double3.Cross(now.Attitude.InverseRotate(point - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(external));
            now.RotorSpeed[c] = after;
            rec.Impulse = external;
            rec.Reaction = reaction;

            rec.Wear = _sand[surface] * carve;
            stay = new Stay
            {
                Past = stay.Past, Paid = stay.Paid, Lag = stay.Lag, Lift = stay.Lift, Worn = stay.Worn + rec.Wear, From = stay.Worn > 0 ? DetMath.Min(stay.From, rin / R) : rin / R,
                Object = obj, Shape = shape, Material = material, Surface = surface, Point = point,
            };
            if (rec.Station >= 0)
            {
                // Snapped where its section fails, as a held blade's plough snaps it (Grind).
                double before = Mass(blade);
                rec.Mode = StrikeMode.Break;
                blade.Trim(_b.Stations[rec.Station]);
                rec.TipAfter = blade.TipRadius;
                changed = true;
                Damaged(i, d, b, StrikeMode.Break, obj, shape, material, surface, point, blade.TipRadius, before - Mass(blade), blade.TipRadius, events);
            }
            _contacts.Health?.Carve(c, row.Density * volume, rc, row.CrushStrength / BearingFactor, row.KineticFriction, row.Density);
            Strike(i, d, b, obj, shape, material, surface, rec, events);
            if (rec.Jammed && Jams(c, true))
            {
                // The soil has stopped it: its blades are parts at rest from the next step.
                FlightEvent e = Of(EventKind.RotorJammed, d, obj, shape, material, surface, point);
                e.Index = (byte)c;
                e.A = rec.Work;
                e.B = 0.5 * J * omega * omega;
                e.C = rec.Work > used ? used / rec.Work : 1;
                events.Add(e);
            }
            _contacts.Shafts?.Strike(c, now.Attitude.InverseRotate(point - now.Position), now.Attitude.InverseRotate(external), FlightCore.Dt,
                external.Length() / FlightCore.Dt, DetMath.Abs(lost), Wrap(to - TwoPi * b / _blades), omega, events,
                new FlightEvent { Object = obj, Shape = shape, Material = material, Surface = surface, Point = point });
            Slot(ref now, c, b, material, DetMath.Max(0, used), external.Length(), rin);
            Last = rec;
            Record?.Add(rec);
            Passes++;
            return changed;
        }

        // Whether a stop of rotor c is a jam to log. In soil one a stay (1.9d): a motor that drives on lifts a stopped rotor back over the rest speed
        // within a step, and it creeps on through the soil, stopped again every millisecond; it is one jam until the rotor has run (Apply:
        // a blade's interval turned without falling under the rest speed). A face stops it blow by blow, and that is one jam too with
        // ContactSpec.FreeShaft (1.9i; each its own without it).
        bool Jams(int c, bool soil)
        {
            if (!_enters || !soil) return true;
            bool first = (_jammed & (1 << c)) == 0;
            _jammed |= 1 << c;
            _running[c] = 0;
            return first;
        }

        /// <summary>The halvings that find a wading rotor's speed after a step's soil (numerical: 1e-7 of the most it could change by), and a wedged one's
        /// angle (Aside).</summary>
        const int SpeedSteps = 24;

        // The soil's push over a step along the motion of a blade that went into volume of it (Wade), its rotor gone from omega to w, N·s: the crush
        // and the fling on the area that met it (met, m²·s, at most the blade's own, front) and the rub of its face, against its way through
        // the soil when it leaves the step. drift is the hub's motion along the blade's at r_c; u its mean speed through the soil, m/s.
        static double Drag(double w, double omega, double rc, double drift, double volume, double front, double pressure, double density, double rub,
            out double u, out double met)
        {
            double way = w * rc + drift;
            u = DetMath.Abs(0.5 * (w + omega) * rc + drift);
            met = volume < u * front ? volume / u : front;
            if (!(volume > 0)) met = 0;
            double push = (pressure + density * u * u) * met + rub;
            return way > 0 ? -push : way < 0 ? push : 0;
        }

        // A slow blade and a face that is not a groove's soil (a hard one, or a softer one that is no soil, which keeps no groove), section 7: the
        // blade that stands past it, with the face now or by the next step a station's span further past it than its passes there have met,
        // takes its pass now, where it is; true then. One that crosses the azimuth takes the line's (crosses), as deep as it is there: its
        // depth says what becomes of the blade, and of the rub or the carve it owes what its standing passes have not paid for (Stay.Paid). One they
        // have met as deep as that has paid (true, no pass). So a passage over the face is paid once.
        bool Stands(int i, in ContactShape d, int c, int b, ref FlightState now, in MassProperties body, int obj, int shape, ushort material, byte surface,
            in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 hub, Double3 axis, in BladeCut.Meeting m, double azimuth, bool crosses, StepEvents events,
            ref Double3 impulse, ref Double3 angular, ref int stood, ref int changed)
        {
            double rtip = _propulsion.Rotor(c).Blade(b).TipRadius * _radius, psi = now.RotorAngle[c] + TwoPi * b / _blades;
            var own = new BladeCut.Meeting { Direction = Radial(now.Attitude, psi, c), Depth = m.Depth };
            if (!(m.Radius < rtip) || !Face(obj, material, surface, out MaterialRow row)) return false;
            ref Stay stay = ref _stays[c * _blades + b];
            double at = -Double3.Dot(m.Normal, m.Direction), bottom = m.Radius > 0 ? (rtip - m.Radius) * at : m.Depth + rtip * at;
            bool met = crosses && stay.Paid > 0 && bottom <= stay.Past;
            if (!BladeCut.Along(g, chain, hub, axis, own.Direction, d.HalfThickness, _radius, out own.Radius, out double rout, out own.Point, out own.Normal)
                || !(own.Radius < rtip) || rout < rtip && !BladeCut.Wide(g, chain, hub, axis, own.Direction, d.HalfThickness, own.Radius, rout, rtip)) return met;
            double slope = -Double3.Dot(own.Normal, own.Direction), past = own.Radius > 0 ? (rtip - own.Radius) * slope : m.Depth + rtip * slope;
            if (!(past > 0)) return met;
            stood |= 1 << b;
            // How deep its passes have met it falls as its tip comes out, by its turn or by what a pass cut off it: kept at the depth of a pass that
            // broke 26 mm off, the shorter blade went 6.8 mm into asphalt unmet. One that crosses the azimuth now is met as deep as it
            // is; one at rest a step ago lay on it, pressed that deep by its load.
            stay.Past = crosses && !met || (_rested & (1 << c)) != 0 ? past : DetMath.Min(stay.Past, past);
            if (crosses) return met;
            // How deep it is, or by the next step will be, along its tip's own arc and by the hub's way; one that crosses the azimuth by then is met there.
            double deep = past, by = now.RotorSpeed[c] * FlightCore.Dt;
            if (Wrap(azimuth - psi) > by)
            {
                DetMath.SinCos(by, out double sin, out double cos);
                deep += DetMath.Max(0, rtip * (Double3.Dot(own.Normal, Double3.Cross(axis, own.Direction)) * _spin[c] * sin - slope * (1 - cos))
                    - Double3.Dot(own.Normal, PointVelocity(now, hub + own.Direction * rtip)) * FlightCore.Dt);
            }
            if (!(deep > stay.Past + _span * _radius)) return false;
            stay.Past = past;
            long before = Passes;
            if (Pass(i, d, c, b, ref now, body, obj, shape, material, surface, g, chain, hub, axis, own, psi, events, ref impulse, ref angular, standing: true, paid: stay.Paid))
                changed |= 1 << c;
            if (Passes > before) stay.Paid += Owed(Last);
            Aside(d, c, ref now, obj, material, surface, g, chain, hub, axis);
            return true;
        }

        // What a pass over a face that is no soil has paid for its passage, J: the rub on a hard one, as far as the rotor had it; a softer one's carve,
        // whose rest a stop owes (Pending).
        static double Owed(in PassRecord r) => r.Mode == StrikeMode.Carve ? r.Work : DetMath.Min(r.Friction, r.Used);

        // A rotor a pass has stopped on a hard face, whatever speed it came with, stands on it and not in it: the face's push turns its deepest blade out on the side of the bottom that blade
        // stands on, back the way it came where its turn went in, on where its turn had begun to take it out, until its corner on the
        // bottom's side, half a width off its line, is at the face; or until another blade's tip would lie as deep as its own, the rotor
        // wedged between the two. So no tip ends deeper than the deepest was. Left where it stopped, that corner lay up to a span
        // and half a chord inside the masonry, unloaded, and slid along in it: a tunnel.
        void Aside(in ContactShape d, int c, ref FlightState now, int obj, ushort material, byte surface, in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 hub,
            Double3 axis)
        {
            if (now.RotorSpeed[c] > 0 || !Face(obj, material, surface, out MaterialRow row) || !(row.Hardness > _b.Hardness)) return; // a softer one holds what it stops (Pending)
            double at = now.RotorAngle[c], most = 0;
            int b = -1;
            Double3 n = default;
            for (int j = 0; j < _blades; j++)
            {
                _stays[c * _blades + j].Past = 0; // set down anew: at rest it lies on the face (Stands), driven on at once it meets it as deep as it then is
                double p = Into(d, c, j, 1, now.Attitude, at, g, chain, hub, axis, out Double3 face);
                if (!(p > most)) continue;
                most = p;
                b = j;
                n = face;
            }
            if (b < 0) return;
            // Its line stands a from the bottom and its deeper corner, reach from the axis and off its line by the angle half, |a − half|, most past the
            // face's plane: that gives the plane's height from the hub, and the corner is level with it at acos(height/reach) from the
            // bottom, its line half further.
            Double3 dir = Radial(now.Attitude, at + TwoPi * b / _blades, c);
            BladeState blade = _propulsion.Rotor(c).Blade(b);
            Heights(blade);
            double left = blade.TipRadius * _radius, wide = _halves[Station(blade.TipRadius)], reach = DetMath.Sqrt(left * left + wide * wide), half = DetMath.Atan2(wide, left);
            double slope = -Double3.Dot(n, dir), across = Double3.Dot(n, Double3.Cross(axis, dir)) * _spin[c], whole = DetMath.Sqrt(slope * slope + across * across);
            double a = DetMath.Acos(slope / whole), side = across < 0 ? 1 : -1;
            double height = reach * DetMath.Cos(DetMath.Abs(a - half)) - most / whole, turn = DetMath.Acos(height / reach) + half - a;
            if (Wedged(d, c, b, now.Attitude, at + side * turn, g, chain, hub, axis))
            {
                double lo = 0, hi = turn;
                for (int k = 0; k < SpeedSteps; k++)
                {
                    turn = 0.5 * (lo + hi);
                    if (Wedged(d, c, b, now.Attitude, at + side * turn, g, chain, hub, axis)) hi = turn;
                    else lo = turn;
                }
                turn = lo;
            }
            now.RotorAngle[c] = Wrap(at + side * turn);
        }

        // Whether, with rotor c at an angle, another blade's tip lies in a shape, and deeper than b's.
        bool Wedged(in ContactShape d, int c, int b, in Quat attitude, double angle, in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 hub, Double3 axis)
        {
            double own = Into(d, c, b, 0, attitude, angle, g, chain, hub, axis, out _);
            for (int j = 0; j < _blades; j++)
                if (j != b && Into(d, c, j, 0, attitude, angle, g, chain, hub, axis, out _) > own) return true;
            return false;
        }

        // How deep blade b's tip lies in a shape with its rotor at an angle, m, and the face's normal there; 0 clear of it, or where the shape ends
        // inside the tip. width 0 on its line, 1 at its deeper corner, half a width either side of it (its end cut square).
        double Into(in ContactShape d, int c, int b, int width, in Quat attitude, double angle, in ShapeGeometry g, ReadOnlySpan<Double3> chain, Double3 hub, Double3 axis,
            out Double3 normal)
        {
            BladeState blade = _propulsion.Rotor(c).Blade(b);
            normal = default;
            if (!(blade.TipRadius > _b.Stations[0])) return 0; // lost
            Heights(blade);
            double left = blade.TipRadius * _radius, wide = width * _halves[Station(blade.TipRadius)], reach = DetMath.Sqrt(left * left + wide * wide), half = DetMath.Atan2(wide, left), deep = 0;
            for (int s = -width; s <= width; s += 2)
            {
                Double3 dir = Radial(attitude, angle + TwoPi * b / _blades + s * half, c);
                if (!BladeCut.Along(g, chain, hub, axis, dir, d.HalfThickness, _radius, out double rin, out double rout, out _, out Double3 n) || !(rin < reach)
                    || rout < reach && !BladeCut.Wide(g, chain, hub, axis, dir, d.HalfThickness, rin, rout, reach)) continue;
                double p = (reach - rin) * -Double3.Dot(n, dir);
                if (!(p > deep)) continue;
                deep = p;
                normal = n;
            }
            return deep;
        }

        // Rotor c's blades that no face lies past (all but stood's bits) have left it: the wear of their stay in a soil goes on them, one BladeDamaged
        // each. True when that changed one.
        bool Leave(int i, in ContactShape d, int c, int stood, StepEvents events)
        {
            bool changed = false;
            _rested &= ~(1 << c);
            for (int b = 0; b < _blades; b++)
            {
                if ((stood & (1 << b)) != 0) continue;
                Stay s = _stays[c * _blades + b];
                _stays[c * _blades + b] = default;
                if (!(s.Worn > 0)) continue;
                BladeState blade = _propulsion.Rotor(c).Blade(b);
                double before = Mass(blade);
                if (!Wear(blade, s.From, s.Worn)) continue;
                changed = true;
                Damaged(i, d, b, StrikeMode.Wear, s.Object, s.Shape, s.Material, s.Surface, s.Point, blade.TipRadius, before - Mass(blade), s.From, events);
                Sever(i, d, b, blade, s.Object, s.Shape, s.Material, s.Surface, s.Point, events);
            }
            return changed;
        }

        // What a resting rotor's blades lie in is cut out of its groove (one hole: the dent a load pressed and what the passes carved), once each has
        // moved half a cell from where it was last cut: a rotor turned loose from there pays for the soil round its blades, not in them.
        // Unpaid here: the contact model's pair paid for it (ContactModel.Soiled). A blade's bend under its load is left out (under 1.5 mm).
        void Dents(int i, in ContactShape d, int c, int pairs, in FlightState now, Double3 axis)
        {
            Double3 hub = now.Position + now.Attitude.Rotate(d.A);
            for (int b = 0; b < _blades; b++)
            {
                BladeState blade = _propulsion.Rotor(c).Blade(b);
                Double3 dir = Radial(now.Attitude, now.RotorAngle[c] + TwoPi * b / _blades, c), tip = hub + dir * (blade.TipRadius * _radius), moved = tip - _dents[c * _blades + b];
                if (!(Double3.Dot(moved, moved) > 0.25 * GrooveMemory.Cell * GrooveMemory.Cell)) continue;
                _dents[c * _blades + b] = tip;
                for (int k = 0; k < pairs; k++)
                {
                    _contacts.DiscPair(i, k, out int obj, out int shape, out ushort material, out byte surface);
                    if (surface == WorldIds.NoSurface || !Face(obj, material, surface, out MaterialRow row) || row.Hardness > _b.Hardness) continue;
                    if (!Geometry(i, k, obj, shape, surface, hub, d, out ShapeGeometry g, out ReadOnlySpan<Double3> chain)
                        || !BladeCut.Nearest(g, chain, hub, axis, d.HalfThickness, d.Radius, out BladeCut.Meeting m)
                        || !BladeCut.Along(g, chain, hub, axis, dir, d.HalfThickness, _radius, out double rin, out _, out _, out _) || !(rin < blade.TipRadius * _radius)) continue;
                    GrooveMemory.Sweep dent = Solid(hub, axis, m, Double3.Cross(axis, m.Direction) * -_spin[c], blade, m.Radius, double.PositiveInfinity, false);
                    dent.Blade = dent.Was = dir;
                    dent.Half = _halves;
                    Settle(c);
                    _cuts[c].Cut(dent, _heights, 1, false, out _, out _);
                }
            }
        }

        // The blade line at an azimuth of rotor c (Azimuth's inverse), unit, world.
        Double3 Radial(in Quat attitude, double azimuth, int c)
        {
            DetMath.SinCos(azimuth, out double sn, out double cs);
            return attitude.Rotate(new Double3(cs, 0, _spin[c] * sn));
        }

        // A soil carve's pass meets a stone (the tip slide, p7f-damage 1.3): the soil's rock fragments (surfaces.json's stone
        // fraction f_s and diameter w) sit in it at random, so the pass meets one with the probability 1 − e^(−λ), λ = f_s·V/(πw³/6),
        // V the volume within a stone's radius of what it sweeps: (h + w)·(A + w·path/2)·(its speed over its own; in a groove, the
        // share of the segment it carves), the carve's
        // frontal height and area grown by a stone (its centre in the soil, so past the tip and not over the chord), drawn from
        // "soil.stones" in Pass, before the carve (PHY-24: the stones' number in a pass is the soil's fraction, a physical
        // parameter; where and what the ground is stays the world's). The first stone only (assumed: a later one meets an edge
        // the first has struck). It sits on the leading edge at the radius drawn for it (Place; at the carve's centroid without
        // ContactSpec.StoneLaw), r_c, a hard target by quartz's hardness, met at the blade's speed through the soil there, u: 1.3's
        // head-on rule, F = σ_c·t·w (the leading edge crushed across it), held to what the stone's mass can react, u·√(k·m_s) (an
        // elastic impact on the edge's contact stiffness k = E_b·w, Boussinesq's rigid punch's order with ν² left out: assumed; a slow
        // blade only pushes a stone aside). It breaks the first inner station that fails, or, at the crush, leaves a nick across w
        // (Meet; through the chord: the blade severed at r_c); the stone is flung at the blade's speed, m_s·u² (half its energy, half
        // the crush's), or bounces off at twice it, 2·m_s·u², with a break's fracture G_c·A. The rotor pays it (a stop on the stone
        // without the break, as 1.3's), the body takes its tangential impulse. True when it changed the blade.
        bool Stone(int i, in ContactShape d, int c, int b, ref FlightState now, in MassProperties body, int obj, int shape, ushort material, byte surface,
            Double3 hub, Double3 dir, Double3 motion, double rc, double stones, StepEvents events, ref Double3 impulse, ref Double3 angular)
        {
            double w = _stoneSize[surface], R = _radius;
            BladeState blade = _propulsion.Rotor(c).Blade(b);
            double tip = blade.TipRadius, omega = now.RotorSpeed[c];
            if (!(rc < tip * R) || !(omega > 0)) return false;
            Double3 point = hub + dir * rc;
            double u = omega * rc + Double3.Dot(PointVelocity(now, point), motion);
            if (!(u > 0)) return false;
            double J = _propulsion.Inertia(c), s = _spin[c], f = _strength[c * _blades + b];
            int k = Station(rc / R);
            StoneHit hit = Meet(blade, f, rc, u, w);
            double ms = hit.Mass;
            var rec = new PassRecord
            {
                Corner = c, Blade = b, Mode = StrikeMode.Glance, Radius = rc, Exit = w, SpeedBefore = omega, Inertia = J, TipBefore = tip, TipAfter = tip,
                Point = point, Station = -1, Stone = true, SpeedIn = u, CrushForce = hit.Crush, PeakForce = hit.Force, Motion = motion, Stones = stones,
                LoadTime = hit.Time, PeakMoment = hit.Moment, Margin = hit.Margin,
            };
            int broke = hit.Broke;
            // The stone leaves at the blade's speed from a crush and at twice it from a bounce, so the blade gives it m_s·u or 2·m_s·u, and
            // that impulse's work at the blade's speed.
            double work = (_stoneLaw && hit.Bounce ? 2 : 1) * ms * u * u, notch = 0, newTip = tip;
            if (broke >= 0)
            {
                rec.Mode = StrikeMode.Break;
                newTip = _b.Stations[broke];
                work += _b.FractureEnergy * f * _area[broke] * blade.ChordShare[broke];
            }
            else if (!hit.Bounce)
            {
                rec.Mode = StrikeMode.Crush;
                notch = hit.Nick;
            }
            double energy = 0.5 * J * omega * omega, share = 1, after;
            bool jam = !(work < energy);
            if (jam)
            {
                share = energy / work;
                after = 0;
                if (rec.Mode == StrikeMode.Break)
                {
                    // Short of the fracture's work the section holds: the edge is crushed as far as the energy took the stone.
                    rec.Mode = StrikeMode.Crush;
                    broke = -1;
                    newTip = tip;
                    notch = hit.Nick;
                }
                notch *= share;
            }
            else after = DetMath.Sqrt(omega * omega - 2 * work / J);
            rec.Station = broke;

            // The impulses: the rotor's lost angular momentum, the stone's push against the blade's motion at r_c.
            double lost = J * (omega - after), tangential = lost / rc;
            Double3 external = motion * -tangential;
            Double3 reaction = new Double3(0, -s * lost, 0);
            impulse = impulse + external;
            angular = angular + reaction + Double3.Cross(now.Attitude.InverseRotate(point - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(external));
            now.RotorSpeed[c] = after;

            // The damage: a break, or the notch (or the blade severed where the notch passes its chord).
            double before = Mass(blade);
            bool damaged = false;
            if (notch > 0)
            {
                double left = _b.Chord[k] * blade.ChordShare[k];
                if (!(notch < left)) newTip = rc / R;
                else if (Notch(blade, rc, w, notch, out double lo))
                {
                    damaged = true;
                    Damaged(i, d, b, StrikeMode.Crush, obj, shape, material, surface, point, blade.TipRadius, before - Mass(blade), lo, events);
                }
            }
            if (newTip < tip)
            {
                blade.Trim(newTip);
                damaged = true;
                Damaged(i, d, b, rec.Mode == StrikeMode.Break ? StrikeMode.Break : StrikeMode.Crush, obj, shape, material, surface, point, blade.TipRadius,
                    before - Mass(blade), newTip, events);
            }
            if (damaged) Sever(i, d, b, blade, obj, shape, material, surface, point, events);
            double used = jam ? energy : work;
            rec.Work = work;
            rec.Used = used;
            rec.SpeedAfter = after;
            rec.TipAfter = blade.TipRadius;
            rec.Jammed = jam;
            rec.Impulse = external;
            rec.Reaction = reaction;
            FlightEvent e = Of(EventKind.StoneStrike, d, obj, shape, material, surface, point);
            e.Index = (byte)(b | ((int)rec.Mode << 4));
            e.A = used;
            e.B = w;
            e.C = u;
            events.Add(e);
            if (jam && Jams(c, true))
            {
                FlightEvent j = Of(EventKind.RotorJammed, d, obj, shape, material, surface, point);
                j.Index = (byte)c;
                j.A = work;
                j.B = energy;
                j.C = share;
                events.Add(j);
            }
            Slot(ref now, c, b, material, used, external.Length(), rc);
            Last = rec;
            Record?.Add(rec);
            return damaged;
        }

        // A rotor stopped in a carve: the motor's spin-up pays the work still to do (design 6), and in soil its sand wears the
        // blade by that work; true when the grind's end changed the blade.
        bool Grind(int i, in ContactShape d, int c, ref FlightState now, in MassProperties body, Double3 hub, Double3 axis, StepEvents events,
            ref Double3 impulse, ref Double3 angular)
        {
            ref Pending p = ref _pending[c];
            int pairs = _contacts.DiscPairs(i), at = -1;
            ushort material = 0;
            byte surface = 0;
            for (int k = 0; k < pairs && at < 0; k++)
            {
                _contacts.DiscPair(i, k, out int obj, out int shape, out material, out surface);
                if (obj == p.Object && shape == p.Shape) at = k;
            }
            BladeState blade = _propulsion.Rotor(c).Blade(p.Blade);
            BladeCut.Meeting m = default;
            Grip grip = default;
            bool still = at >= 0 && Geometry(i, at, p.Object, p.Shape, surface, hub, d, out ShapeGeometry g, out ReadOnlySpan<Double3> chain)
                && BladeCut.Nearest(g, chain, hub, axis, d.HalfThickness, d.Radius, out m) && m.Radius < blade.TipRadius * _radius
                && (!_free || Grips(g, chain, d, blade, hub, axis, now, p, out grip));
            if (!still) return Finish(i, d, ref now, ref p, events);
            double omega = now.RotorSpeed[c], J = _propulsion.Inertia(c), s = _spin[c], energy = 0.5 * J * omega * omega, meets = omega, rest = 0;
            if (_free)
            {
                // Free on its shaft, the rotor goes with the face as the drone goes by (grip.Turn), and the blade meets it at what is left (rad/s): the
                // motor's spin-up and what the rotor lacks of that turn. The face stops it in the step, by its crush on the blade's front, p·h·L, or by
                // as much as the motor gave; pulled along by the face, it is held by no more than that crush.
                meets = omega + p.Turn - grip.Turn;
                double most = grip.Pressure * _heights[Station(grip.At / _radius)] * grip.Span * FlightCore.Dt * grip.At / J;
                rest = meets > 0 ? DetMath.Max(0, meets - DetMath.Max(omega, most)) : DetMath.Min(0, meets + most);
                energy = meets > 0 ? 0.5 * J * (meets * meets - rest * rest) : 0;
            }
            double used = DetMath.Min(energy, p.Left), after = energy > p.Left ? DetMath.Sqrt(meets * meets - 2 * p.Left / J) : rest;
            if (p.Groove)
            {
                // The work paid cuts that share of what the stopped pass still reached for (Settle puts it in the memory).
                ref Groove gr = ref _groove[c];
                gr.Paid = energy >= p.Left ? 1 : gr.Paid + used / p.Left * (1 - gr.Paid);
                gr.Depth = gr.From + gr.Paid * (gr.To - gr.From);
            }
            p.Left -= used;
            p.Worn += p.WearRate * used;
            double rtip = blade.TipRadius * _radius, rc = 0.5 * (m.Radius + rtip);
            int ks = Station(rc / _radius);
            double chord = _b.Chord[ks] * blade.ChordShare[ks], thick = _b.Thickness[ks];
            double theta = _b.SectionAngle[ks] + blade.FactoryPitch + blade.PitchSet[ks];
            DetMath.SinCos(theta, out double st, out double ct);
            Double3 motion = Double3.Cross(axis, m.Direction) * -s;
            double lost = J * (meets - after), tangential = lost / rc;
            // The spin-up's push on the pitched face: its face's share along the axis, c·cos θ/h of the tangential (Section's).
            Double3 external = motion * -tangential + axis * (_spec.TipSlide ? tangential * chord * ct / (chord * st + thick * ct) : tangential * ct / (st > 1e-12 ? st : 1e-12));
            Double3 reaction = new Double3(0, -s * lost, 0);

            // The plough (the tip slide): the held blade, stopped in the soil, meets it at the body's speed there as the body moves
            // (the carve's relative speed with the blade's own 0): (p + ρ·u²) over its frontal area across that motion, h·L, L its
            // span in the soil, from the face's chord along the held blade to its tip, at its span's middle; the crush on the leading
            // face and edge, the fling along the motion, as a pass's. The impulse over the step is held to what stops the blade's
            // point along its motion (Coulomb's clamp: the soil's crush resists a slide, it never drives one back). The load is
            // held, not a pass's 0.3–0.7 ms against the blade's 6 ms flap mode, so its edgewise and flatwise bending are checked
            // as they stand (1.3's sections): a station past its strength breaks.
            DetMath.SinCos(now.RotorAngle[c] + TwoPi * p.Blade / _blades, out double sp, out double cp);
            Double3 bladeDir = now.Attitude.Rotate(new Double3(cp, 0, s * sp));
            double reach = Double3.Dot(bladeDir, m.Direction), ploughed = 0;
            Double3 plough = default, pushed = default, where = m.Point;
            int broke = -1;
            double moment = 0, margin = 0, friction = 0;
            if (_free)
            {
                external = Gripped(c, ref p, blade, grip, m, now, body, axis, lost, used / p.Work, out friction, out broke, out moment, out margin);
                where = grip.Point;
                motion = grip.Motion;
                reaction = new Double3(0, -Double3.Cross(now.Attitude.InverseRotate(where - hub), now.Attitude.InverseRotate(external)).Y, 0);
                ploughed = DetMath.Max(0, -Double3.Dot(external, grip.Moving));
            }
            else if (_spec.TipSlide && reach * rtip > m.Radius && Face(p.Object, p.Material, p.Surface, out MaterialRow row))
            {
                double rin = m.Radius / reach, rp = 0.5 * (rin + rtip);
                int kp = Station(rp / _radius);
                double cpl = _b.Chord[kp] * blade.ChordShare[kp], tp = _b.Thickness[kp];
                double thp = _b.SectionAngle[kp] + blade.FactoryPitch + blade.PitchSet[kp];
                Double3 motionP = Double3.Cross(axis, bladeDir) * -s;
                pushed = hub + bladeDir * rp;
                Double3 moving = PointVelocity(now, pushed);
                double ut = Double3.Dot(moving, motionP), ua = Double3.Dot(moving, axis), speed = DetMath.Sqrt(ut * ut + ua * ua);
                if (speed > 0)
                {
                    // The leading face's normal pressure, p·c·L along its inward normal, and the edge's crush and the fling along −û,
                    // each held to what stops the blade's point along its own direction (the face's normal approach u·|sin α|, the
                    // motion's u): a plastic pressure never pushes the blade back out.
                    Section(cpl, tp, thp, ut, ua, speed, out double height, out _, out _, out double attack);
                    DetMath.SinCos(attack, out double sa, out double ca);
                    DetMath.SinCos(thp, out double st2, out double ct2);
                    double side = sa < 0 ? -1 : 1, span = rtip - rin;
                    double normal = row.CrushStrength * cpl * span, drag = (row.CrushStrength * tp * DetMath.Abs(ca) + row.Density * speed * speed * height) * span;
                    Double3 lead = motionP * (side * st2) - axis * (side * ct2), along = motionP * (ut / speed) + axis * (ua / speed);
                    double jn = Held(normal * FlightCore.Dt, speed * DetMath.Abs(sa), lead, pushed, now, body);
                    double jd = Held(drag * FlightCore.Dt, speed, along, pushed, now, body);
                    plough = lead * -jn + along * -jd;
                    ploughed = jn * speed * DetMath.Abs(sa) + jd * speed;
                    double ft = Double3.Dot(plough, motionP) / FlightCore.Dt, fa = Double3.Dot(plough, axis) / FlightCore.Dt; // the soil's force on the blade, N
                    broke = Breaks(blade, _strength[c * _blades + p.Blade], rin, rp, DetMath.Abs(ft), DetMath.Abs(fa), Steady, out moment, out margin);
                }
            }
            impulse = impulse + external;
            angular = angular + reaction + Double3.Cross(now.Attitude.InverseRotate(where - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(external));
            if (ploughed > 0 && !_free)
            {
                impulse = impulse + plough;
                angular = angular + Double3.Cross(now.Attitude.InverseRotate(pushed - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(plough));
                external = external + plough;
            }
            bool through = !(p.Left > 0);
            if (_free) p.Turn = through ? grip.Turn : grip.Turn + after;
            if (_free && !through) _running[c] = 0; // spun up and stopped again in the step, it has not run (Jams)
            now.RotorSpeed[c] = _free && !through ? 0 : after;
            if (_free)
            {
                // It keeps its place in the face, but for what it has paid to go on.
                double held = grip.Angle + used / p.Work * (p.Psi - p.Entry);
                p.Stuck = hub + Radial(now.Attitude, held, c) * grip.At;
                Hold(ref now, c, p.Blade, held);
            }
            else Hold(ref now, c, p.Blade, through ? p.Psi : p.Entry + (p.Psi - p.Entry) * (1 - p.Left / p.Work));
            var rec = new PassRecord
            {
                Corner = c, Blade = p.Blade, Mode = broke >= 0 ? StrikeMode.Break : StrikeMode.Carve, Radius = m.Radius, Exit = double.PositiveInfinity,
                Work = p.Work, Used = used, SpeedBefore = omega, SpeedAfter = now.RotorSpeed[c], Inertia = J, TipBefore = blade.TipRadius, TipAfter = blade.TipRadius,
                Point = where, Normal = m.Normal, Impulse = external, Reaction = reaction, Jammed = !through && broke < 0, Station = broke, Grind = true,
                Plough = ploughed, PeakMoment = moment, Margin = margin, Motion = motion, LoadTime = Steady, Turn = p.Turn, Friction = friction,
                BendForce = _free ? Double3.Dot(external, axis) / FlightCore.Dt : 0,
            };
            bool changed = false;
            if (broke >= 0)
            {
                // The held blade snaps where its section fails: the rotor is free of the face.
                double before = Mass(blade);
                blade.Trim(_b.Stations[broke]);
                rec.TipAfter = blade.TipRadius;
                Damaged(i, d, p.Blade, StrikeMode.Break, p.Object, p.Shape, material, surface, m.Point, blade.TipRadius, before - Mass(blade),
                    blade.TipRadius, events);
                changed = true;
                through = true;
            }
            // The step is logged when it pays work from the rotor or breaks the blade; the plough's work is in the step's slot.
            if (used > 0 || broke >= 0 || !_spec.TipSlide) Strike(i, d, p.Blade, p.Object, p.Shape, material, surface, rec, events);
            Slot(ref now, c, p.Blade, material, used + ploughed, external.Length(), m.Radius);
            Last = rec;
            Record?.Add(rec);
            Passes++;
            return (through && Finish(i, d, ref now, ref p, events)) || changed;
        }

        // Where a held blade stands in its face: its middle there, At from the axis (m), and the span it has in it; its angle and line, its own
        // motion and the drone's velocity there; the turn that keeps the blade still in the face as the drone moves, rad/s; the face's crush, Pa, its friction and
        // the shear a slide over it can reach, Pa: a soil's own strength c (its crush is c·N_c), +∞ over wood.
        struct Grip
        {
            public double At, Span, Angle, Turn, Pressure, Rub, Shear;
            public Double3 Dir, Motion, Point, Moving;
        }

        // Where the held blade stands in its face now (Grip): its line through the point it is stuck at, or an edge of it, half a width off at its tip, that
        // the face still touches; false when the drone's motion has carried it out, and nothing holds the rotor.
        bool Grips(in ShapeGeometry g, ReadOnlySpan<Double3> chain, in ContactShape d, BladeState blade, Double3 hub, Double3 axis, in FlightState now, in Pending p,
            out Grip grip)
        {
            double rtip = blade.TipRadius * _radius, root = (_b.Stations[0] - 0.5 * _span) * _radius, psi = Azimuth(now.Attitude, p.Stuck - hub, d.Corner);
            Heights(blade);
            double edge = _halves[Station(blade.TipRadius)] / rtip, lo, hi;
            grip = default;
            if (!Meets(g, chain, d, hub, axis, Radial(now.Attitude, psi, d.Corner), rtip, out lo, out hi)
                && !Meets(g, chain, d, hub, axis, Radial(now.Attitude, psi + edge, d.Corner), rtip, out lo, out hi)
                && !Meets(g, chain, d, hub, axis, Radial(now.Attitude, psi - edge, d.Corner), rtip, out lo, out hi) || !(hi > root)) return false;
            lo = DetMath.Max(root, lo);
            grip.At = 0.5 * (lo + hi);
            grip.Span = hi - lo;
            grip.Angle = psi;
            grip.Dir = Radial(now.Attitude, psi, d.Corner);
            grip.Motion = Double3.Cross(axis, grip.Dir) * -_spin[d.Corner];
            grip.Point = hub + grip.Dir * grip.At;
            grip.Moving = PointVelocity(now, grip.Point);
            grip.Turn = -Double3.Dot(grip.Moving, grip.Motion) / grip.At;
            Face(p.Object, p.Material, p.Surface, out MaterialRow row);
            grip.Pressure = row.CrushStrength * (p.Groove ? _groove[d.Corner].Strength : 1);
            grip.Rub = row.KineticFriction;
            grip.Shear = p.Surface != WorldIds.NoSurface ? grip.Pressure / BearingFactor : double.PositiveInfinity;
            return true;
        }

        // Whether a blade's line meets a shape inside its tip, and where on it, from lo to hi (m).
        bool Meets(in ShapeGeometry g, ReadOnlySpan<Double3> chain, in ContactShape d, Double3 hub, Double3 axis, Double3 dir, double rtip, out double lo, out double hi)
        {
            bool met = BladeCut.Along(g, chain, hub, axis, dir, d.HalfThickness, _radius, out lo, out double rout, out _, out _) && lo < rtip;
            hi = DetMath.Min(rtip, rout);
            return met;
        }

        // How far a face reaches from an azimuth psi a blade meets it at, rad, back against its motion, or on along it for a negative alpha: a flat face's half-arc
        // alpha, and of a shape that ends beside its nearest point (a branch across the rim) only as far as the shape goes.
        double Arc(in ShapeGeometry g, ReadOnlySpan<Double3> chain, in ContactShape d, Double3 hub, Double3 axis, in Quat attitude, double psi, double alpha,
            double rtip)
        {
            if (Meets(g, chain, d, hub, axis, Radial(attitude, psi - (1 - 1e-9) * alpha, d.Corner), rtip, out _, out _)) return DetMath.Abs(alpha);
            double lo = 0, hi = alpha;
            for (int k = 0; k < SpeedSteps; k++)
            {
                double mid = 0.5 * (lo + hi);
                if (Meets(g, chain, d, hub, axis, Radial(attitude, psi - mid, d.Corner), rtip, out _, out _)) lo = mid;
                else hi = mid;
            }
            return DetMath.Abs(lo);
        }

        /// <summary>
        /// What a face that holds a stopped rotor's blade pushes the drone with in a step (w27-pilot-flight 1.9i, docs/reviews/w27-held-blade.md), N·s, the
        /// blade standing still in it while the drone moves on:
        /// - Along the blade's motion the rotor is free on its shaft, so the face turns it as the drone goes by and stops nothing. The drone gets what the
        ///   rotor's momentum took: lost (Grind), the motor's spin-up since the last step and what turned the rotor to the drone's speed there.
        /// - Along the shaft nothing gives way but the blade: turned by β on its flap's spring K_β (Wade's) it pushes K_β·β/r. β winds by the hub's way along the shaft,
        ///   by what the blade's pitch climbs as it is ground on (paid, the pass's share), and as the blade slides, the face nearer or farther
        ///   on it standing as high, until the face yields under the blade's plan, p·b·L; from a groove open to the face's side it only pushes out.
        /// - Along the span it slides, against the friction of both, in soil at most its shear strength over what presses. The face's push stands square to the turned blade, so β of it is along the span,
        ///   out of the face: with it the spring gives back what the drone wound into it, and no more (derived).
        /// The shaft passes the drone no moment about its axis. The load is held, so it bends the whole arm at the static strength (Breaks), from its middle in
        /// the face to the root: a blade that lies in soil from its root out breaks there. The blade's end
        /// pressed into the face is left out (a column: 1.9f), and so is the turn a rotor has when it is let go if it is backward (Finish).
        /// </summary>
        Double3 Gripped(int c, ref Pending p, BladeState blade, in Grip grip, in BladeCut.Meeting m, in FlightState now, in MassProperties body, Double3 axis,
            double lost, double paid, out double friction, out int broke, out double moment, out double margin)
        {
            int k = Station(grip.At / _radius);
            double along = -lost / grip.At;
            DetMath.SinCos(_b.SectionAngle[k] + blade.FactoryPitch + blade.PitchSet[k], out double st, out double ct);
            double spring = _bladeInertia * _flapFrequency * _flapFrequency, yields = grip.Pressure * 2 * _halves[k] * grip.Span * grip.At / spring;
            double slid = Double3.Dot(grip.Moving, grip.Dir), climbed = paid * (p.Psi - p.Entry) * grip.At * st / ct;
            double bend = p.Bend + (climbed + (p.Bend * slid - Double3.Dot(grip.Moving, axis)) * FlightCore.Dt) / grip.At;
            // Not under the face by half its height, it lies in an open groove, which pushes it out and never pulls it in.
            double open = Double3.Dot(m.Normal, axis);
            bool under = Double3.Dot(m.Normal, m.Point - grip.Point) > 0.5 * _heights[k] * DetMath.Abs(open);
            p.Bend = DetMath.Max(under || open < 0 ? -yields : 0, DetMath.Min(under || open > 0 ? yields : 0, bend));
            double press = spring * p.Bend / grip.At * FlightCore.Dt;
            Double3 slide = grip.Dir * (slid < 0 ? -1 : 1);
            double shear = grip.Shear * (2 * _halves[k] + _heights[k]) * grip.Span * FlightCore.Dt; // over its plan and its front, the two sides pressed
            double rub = Held(DetMath.Min(shear, grip.Rub * (DetMath.Abs(along) + DetMath.Abs(press))), DetMath.Abs(slid), slide, grip.Point, now, body);
            friction = rub * DetMath.Abs(slid);
            broke = Breaks(blade, _strength[c * _blades + p.Blade], grip.At, grip.At, DetMath.Abs(along) / FlightCore.Dt, DetMath.Abs(press) / FlightCore.Dt, Steady,
                out moment, out margin);
            return grip.Motion * along + axis * press - slide * rub - grip.Dir * (press * p.Bend);
        }

        // A carve's grind ends, through or its shape gone: the rotor goes on at what it turned at with the face (Gripped; one turned backward starts from
        // rest), and the sand's wear over the work it paid goes on the blade, from where the
        // carve met it, with one BladeDamaged; true when that changed the blade.
        bool Finish(int i, in ContactShape d, ref FlightState now, ref Pending p, StepEvents events)
        {
            p.Active = false;
            now.RotorSpeed[d.Corner] = DetMath.Max(0, now.RotorSpeed[d.Corner] + p.Turn);
            if (!(p.Worn > 0)) return false;
            BladeState blade = _propulsion.Rotor(d.Corner).Blade(p.Blade);
            double before = Mass(blade);
            if (!Wear(blade, p.From, p.Worn)) return false;
            Damaged(i, d, p.Blade, StrikeMode.Wear, p.Object, p.Shape, p.Material, p.Surface, p.Point, blade.TipRadius, before - Mass(blade), p.From, events);
            Sever(i, d, p.Blade, blade, p.Object, p.Shape, p.Material, p.Surface, p.Point, events);
            return true;
        }

        // What a blade meets on a pair: a surface's set (the ground, a soil shape) or a material's row; false for none, a Glance
        // (the ground and the soil without surfaces.json, a thin compliant row without crush strength, a material the table lacks).
        // ---- A crown's twigs (w3-farmland-ground 2.7) --------------------------------------------------------------------

        /// <summary>The rows whose shells stand for a crown's twigs (PhysicsMaterials' name lists' way): their twigs' length per
        /// volume and diameter, and their leaves, are the row's crown block (physics_materials.json's twig.crown, each value labelled
        /// there; w9-village-physics 2.3, which moved 2.7's CrownTwigLength 2.0 m/m³ and CrownTwigDiameter 7.5 mm there).</summary>
        public static readonly string[] CrownRows = { "twig" };

        // A crown's twig shell, with the twigs' tissue to cut (surfaces.json): its twigs are met (Twigs); without the table a glance.
        bool Crown(byte surface, ushort material) => surface == WorldIds.NoSurface && material < _crown.Length && _crown[material] != null && _twig.CutEnergy > 0;

        /// <summary>
        /// A rotor turning in a crown's twigs (w3-farmland-ground 2.7): the shells stand for twigs of the crown block's diameter at
        /// its length per m³, crossing the disc's plane at n_A = L_V/2 a square metre (isotropic lines: stereology's
        /// P_A = L_V/2). A blade cuts each crossing it meets, and the cut twig no longer crosses there, so a pass meets only what
        /// the disc's motion through the crown brought in since the last: across the plane, the immersed region's width times
        /// its move (the chord's into the shell, the segment's height along it; the disc's diameter with the hub inside), and
        /// along the axis, half the crossings (those rooted ahead) sliced again, a slice thinner than the twig costing its share
        /// (a twig's end crushed rather than cut, e_s/d of the order of green wood's crush, derived), at most every crossing
        /// each pass. A disc held still in a crown cuts its way clear and then meets nothing; one driven through it meets twig
        /// after twig. The count is the mean's, with no draw: the rotor meets its next twig when the crown it has swept holds one
        /// more (_twigDue), the blades in turn. The deepest shell's meeting stands for their union (they overlap, 7–10 at a point).
        /// Each twig, at the blade's speed u = ω·r_c at the immersed region's mean radius: its cut, E_cut = e_s·πd²/4, and its
        /// mass within one chord brought to the blade's speed, m_f·u² (p7a-ground design 9); the cutting force E_cut/d along the
        /// blade's motion bends its inner stations edgewise and breaks the first that fails (p7f-damage design 7), else the
        /// twig is cut and the blade is whole. The rotor pays the work (a stop when it has less, the twig then cut by the
        /// motor's next turns), the body the twig's impulse and the reaction, as a pass's. True when it changed a blade.
        /// </summary>
        bool Twigs(int i, in ContactShape d, int c, ref FlightState now, in MassProperties body, Double3 hub, Double3 axis, in BladeCut.Meeting m,
            int obj, int shape, ushort material, StepEvents events, ref Double3 impulse, ref Double3 angular)
        {
            double R = _radius, rtip = 0, rm = m.Radius;
            for (int b = 0; b < _blades; b++) rtip = DetMath.Max(rtip, _propulsion.Rotor(c).Blade(b).TipRadius * R);
            if (!(rm < rtip)) return false;
            double area, width, rc, along;
            Double3 v = PointVelocity(now, hub), dir = m.Direction;
            double va = Double3.Dot(v, axis);
            Double3 across = v - axis * va;
            if (rm > 0)
            {
                double alpha = DetMath.Acos(rm / rtip);
                DetMath.SinCos(alpha, out double sa, out double ca);
                area = rtip * rtip * (alpha - sa * ca);
                width = 2 * rtip * sa;
                rc = 0.5 * (rm + rtip);
                along = width * DetMath.Max(0, Double3.Dot(across, dir)) + (rtip - rm) * DetMath.Abs(Double3.Dot(across, Double3.Cross(axis, dir)));
            }
            else
            {
                area = Pi * rtip * rtip;
                width = 2 * rtip;
                rc = 2 * rtip / 3;
                along = width * across.Length();
            }
            CrownRow k = _crown[material];
            double omega = now.RotorSpeed[c], passes = omega * _blades * FlightCore.Dt / TwoPi, nA = 0.5 * k.TwigLength;
            double swept = nA * (along * FlightCore.Dt + 0.5 * area * DetMath.Min(passes, DetMath.Abs(va) * FlightCore.Dt / k.TwigDiameter));
            _twigDue[c] += DetMath.Min(swept, nA * area * passes);
            bool changed = false;
            while (_twigDue[c] >= 1 && now.RotorSpeed[c] > 0)
            {
                _twigDue[c] -= 1;
                int b = _twigBlade[c];
                _twigBlade[c] = (b + 1) % _blades;
                if (Twig(i, d, c, b, ref now, body, hub, axis, dir, rm, rc, obj, shape, material, events, ref impulse, ref angular)) changed = true;
            }
            return changed;
        }

        // One twig met by blade b at r_c (Twigs).
        bool Twig(int i, in ContactShape d, int c, int b, ref FlightState now, in MassProperties body, Double3 hub, Double3 axis, Double3 dir, double rm,
            double rc, int obj, int shape, ushort material, StepEvents events, ref Double3 impulse, ref Double3 angular)
        {
            BladeState blade = _propulsion.Rotor(c).Blade(b);
            double R = _radius, tip = blade.TipRadius, rtip = tip * R;
            if (!(rm < rtip)) return false; // this blade, cut back, no longer reaches the twigs
            if (!(rc < rtip)) rc = 0.5 * (rm + rtip);
            double omega = now.RotorSpeed[c], J = _propulsion.Inertia(c), s = _spin[c], f = _strength[c * _blades + b];
            int k = Station(rc / R);
            double twig = _crown[material].TwigDiameter, section = Pi * twig * twig / 4, chord = _b.Chord[k] * blade.ChordShare[k];
            double cut = _twig.CutEnergy * section, speed = omega * rc, fling = _twig.Density * section * chord * speed * speed;
            double force = cut / twig, work = cut + fling, time = twig / speed; // the edge's way through the twig
            int broke = Breaks(blade, f, rc, rc, force, 0, time, out double moment, out double margin);
            double newTip = tip;
            if (broke >= 0)
            {
                newTip = _b.Stations[broke];
                work += _b.FractureEnergy * f * _area[broke] * blade.ChordShare[broke];
            }
            double energy = 0.5 * J * omega * omega;
            bool jam = !(work < energy);
            if (jam && broke >= 0)
            {
                broke = -1; // short of the fracture's work the section holds: the twig stops the rotor first
                newTip = tip;
            }
            double after = jam ? 0 : DetMath.Sqrt(omega * omega - 2 * work / J), used = jam ? energy : work;
            Double3 point = hub + dir * rc, motion = Double3.Cross(axis, dir) * -s;
            double lost = J * (omega - after);
            Double3 external = motion * -(lost / rc), reaction = new Double3(0, -s * lost, 0);
            impulse = impulse + external;
            angular = angular + reaction + Double3.Cross(now.Attitude.InverseRotate(point - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(external));
            now.RotorSpeed[c] = after;
            bool damaged = false;
            if (broke >= 0)
            {
                double before = Mass(blade);
                blade.Trim(newTip);
                damaged = true;
                Damaged(i, d, b, StrikeMode.Break, obj, shape, material, WorldIds.NoSurface, point, blade.TipRadius, before - Mass(blade), newTip, events);
            }
            var rec = new PassRecord
            {
                Corner = c, Blade = b, Mode = broke >= 0 ? StrikeMode.Break : StrikeMode.Carve, Radius = rc, Exit = twig, Work = work, Used = used,
                SpeedBefore = omega, SpeedAfter = after, Inertia = J, TipBefore = tip, TipAfter = blade.TipRadius, SpeedIn = speed, Fling = fling,
                PeakForce = force, PeakMoment = moment, Margin = margin, Station = broke, Jammed = jam, Impulse = external, Reaction = reaction, Point = point,
                Normal = -dir, Motion = motion, LoadTime = time,
            };
            Strike(i, d, b, obj, shape, material, WorldIds.NoSurface, rec, events);
            if (jam)
            {
                FlightEvent e = Of(EventKind.RotorJammed, d, obj, shape, material, WorldIds.NoSurface, point);
                e.Index = (byte)c;
                e.A = work;
                e.B = energy;
                e.C = energy / work;
                events.Add(e);
            }
            int slot = BladeStrikes.Slot(c, b);
            if (slot < BladeStrikes.Slots)
            {
                BladeStrike strike = now.BladeStrikes[slot];
                strike.Add(StrikeKind.Element, material, used, external.Length(), twig, cut, rc);
                now.BladeStrikes[slot] = strike;
            }
            Last = rec;
            Record?.Add(rec);
            Passes++;
            return damaged;
        }

        // ---- A crown's leaves (w9-village-physics 2.3, design.md 2.3 §4) --------------------------------------------------------

        /// <summary>The cleared cells' store: a crown's cubes (the crown block's leaf_cell_m) a disc's plane has passed, keyed by
        /// (crown, cube) (numerical: 16,384 slots, probed 8 deep, the home slot overwritten when full, as 2.12's stems' store).</summary>
        public const int LeafSlots = 16384, LeafProbe = 8;

        ulong[] _leafCells;            // the cleared cubes' keys (0: empty)
        double[] _leafX, _leafZ;       // the disc's samples, body x and z about the hub: a grid at the cell's spacing within R, then its rim
        double _leafArea;              // the disc's area each sample stands for: the cell's square, m²
        double[] _lad;                 // each placed object's leaf area density (its variant's), m²/m³; 0 past the placed ones
        readonly int[] _leafBlade = new int[4]; // the blade each rotor meets its next leaf cell with
        ushort _foliage;               // the world's foliage material (the leaves' strikes are logged on it), or the twig's

        /// <summary>The leaves met so far: the fresh cells, their work (J), and the work's cut share (J).</summary>
        public long LeafCells { get; private set; }

        public double LeafWork { get; private set; }

        public double LeafCutWork { get; private set; }

        readonly double[] _leafWork = new double[4];

        /// <summary>The leaves' work so far on rotor c, J.</summary>
        public double LeafWorkOn(int corner) => _leafWork[corner];

        void InitLeaves(IWorldQuery q)
        {
            CrownRow any = null;
            foreach (CrownRow k in _crown)
                if (k != null) any = k;
            if (any == null) return;
            _leafCells = new ulong[LeafSlots];
            // The samples: the plane every cell within R (what a disc moving along its axis meets), and its rim every cell of arc
            // (where a disc moving in its plane meets its fresh leaves: they enter it there and the tips take them), so the grid's
            // own points trail in cubes the rim has cleared.
            double h = any.LeafCell;
            _leafArea = h * h;
            int n = 0, side = (int)(_radius / h), rim = (int)(2 * Pi * _radius / h) + 1;
            for (int a = -side; a <= side; a++)
                for (int b = -side; b <= side; b++)
                    if ((a * a + b * b) * h * h < _radius * _radius) n++;
            _leafX = new double[n + rim];
            _leafZ = new double[n + rim];
            n = 0;
            for (int a = -side; a <= side; a++)
                for (int b = -side; b <= side; b++)
                    if ((a * a + b * b) * h * h < _radius * _radius)
                    {
                        _leafX[n] = a * h;
                        _leafZ[n++] = b * h;
                    }
            for (int j = 0; j < rim; j++)
            {
                DetMath.SinCos(2 * Pi * j / rim, out double sj, out double cj);
                _leafX[n] = _radius * cj;
                _leafZ[n++] = _radius * sj;
            }
            int objects = 0;
            while (q.ObjectName(objects) != null) objects++;
            _lad = new double[objects];
            for (int o = 0; o < objects; o++) _lad[o] = any.LeafAreaDensityOf(q.ObjectName(o));
            _foliage = q.MaterialId("foliage");
        }

        // A cube of the crown, cleared now: true when no disc had passed it (it is then kept).
        bool Fresh(int obj, long x, long y, long z)
        {
            ulong key = (ulong)FlightRandom.Mix64((ulong)(uint)obj ^ ((ulong)x * 0x9E3779B97F4A7C15UL) ^ ((ulong)y * 0xC2B2AE3D27D4EB4FUL)
                ^ ((ulong)z * 0x165667B19E3779F9UL)) | 1;
            int home = (int)(key % LeafSlots);
            for (int j = 0; j < LeafProbe; j++)
            {
                int at = (home + j) % LeafSlots;
                if (_leafCells[at] == key) return false;
                if (_leafCells[at] == 0)
                {
                    _leafCells[at] = key;
                    return true;
                }
            }
            _leafCells[home] = key;
            return true;
        }

        /// <summary>
        /// A rotor turning in a crown's leaves (design.md 2.3 §4): each disc sample in the immersed region (past the deepest shell's
        /// chord, Twigs') lies in a world cube of the crown block's cell; a cube no disc had passed is fresh, met now and kept
        /// cleared. Its leaves at the sample's radius r, the blade's speed u = ω·r: the blade's section strikes the leaf area
        /// LAD·A_c·t (A_c the sample's share of the disc, t its swept slab: the frontal height h_f moving in the plane, the cube
        /// moving along the axis, t = h_f + (s − h_f)·|v̂·â|), flinging its fresh mass to u (m_A·LAD·A_c·t·u²) and, where u reaches
        /// the leaves' critical speed, cutting it at the work to shear over its trace, (π/4)·LAD·A_c a slab, t/h_f slabs
        /// (stereology). The rotor pays it, the body takes the in-plane impulse and the reaction at the sample (Twig's accounting),
        /// each cube by the next blade in turn; one BladeStrike a step for the rotor's leaves, on the shell with the world's foliage.
        /// </summary>
        void Leaves(int i, in ContactShape d, int c, ref FlightState now, in MassProperties body, Double3 hub, Double3 axis, in BladeCut.Meeting m,
            int obj, int shape, ushort material, StepEvents events, ref Double3 impulse, ref Double3 angular)
        {
            if (_leafCells == null || obj < 0 || obj >= _lad.Length || !(_lad[obj] > 0)) return;
            CrownRow k = _crown[material];
            if (k == null) return;
            double lad = _lad[obj], cell = k.LeafCell, area = _leafArea, mass = k.LeafFreshMass, rm = m.Radius;
            Double3 v = PointVelocity(now, hub);
            double speed = v.Length(), along = speed > 0 ? DetMath.Abs(Double3.Dot(v, axis)) / speed : 0;
            double J = _propulsion.Inertia(c), s = _spin[c], used = 0, cutWork = 0, weighted = 0;
            Double3 sumImpulse = default;
            int met = 0, last = -1;
            for (int j = 0; j < _leafX.Length && now.RotorSpeed[c] > 0; j++)
            {
                Double3 offset = now.Attitude.Rotate(new Double3(_leafX[j], 0, _leafZ[j]));
                double r = DetMath.Sqrt(_leafX[j] * _leafX[j] + _leafZ[j] * _leafZ[j]);
                if (Double3.Dot(offset, m.Direction) < rm) continue; // short of the crown's chord
                Double3 at = hub + offset;
                if (!Fresh(obj, Floor(at.X / cell), Floor(at.Y / cell), Floor(at.Z / cell))) continue;
                int b = _leafBlade[c];
                _leafBlade[c] = (b + 1) % _blades;
                BladeState blade = _propulsion.Rotor(c).Blade(b);
                double rr = DetMath.Max(r, (_b.Stations[0] - 0.5 * _span) * _radius); // the hub's centre sample: at the blade's root
                if (rr > blade.TipRadius * _radius) continue; // this blade, cut back, no longer reaches it
                int st = Station(rr / _radius);
                DetMath.SinCos(_b.SectionAngle[st] + blade.FactoryPitch + blade.PitchSet[st], out double sa, out double ca);
                double hf = _b.Chord[st] * blade.ChordShare[st] * sa + _b.Thickness[st] * ca, t = hf + (cell - hf) * along;
                double omega = now.RotorSpeed[c], u = omega * rr, leaf = lad * area * t;
                double cut = u >= k.LeafCriticalSpeed ? k.LeafWork * 0.7853981633974483 * lad * area * (t / hf) : 0;
                double work = mass * leaf * u * u + cut, energy = 0.5 * J * omega * omega;
                double after = work < energy ? DetMath.Sqrt(omega * omega - 2 * work / J) : 0, lost = J * (omega - after);
                now.RotorSpeed[c] = after;
                Double3 dir = offset * (1 / DetMath.Max(r, 1e-9)), motion = Double3.Cross(axis, dir) * -s, point = hub + offset;
                Double3 external = motion * -(lost / rr), reaction = new Double3(0, -s * lost, 0);
                impulse = impulse + external;
                angular = angular + reaction + Double3.Cross(now.Attitude.InverseRotate(point - now.Position) - body.CenterOfMass, now.Attitude.InverseRotate(external));
                double paid = work < energy ? work : energy;
                used += paid;
                cutWork += work < energy ? cut : cut * energy / work;
                weighted += paid * rr;
                sumImpulse = sumImpulse + external;
                met++;
                last = b;
                int slot = BladeStrikes.Slot(c, b);
                if (slot < BladeStrikes.Slots)
                {
                    BladeStrike strike = now.BladeStrikes[slot];
                    strike.Add(StrikeKind.Element, _foliage != WorldIds.NoMaterial ? _foliage : material, paid, external.Length(), 0, cut, rr);
                    now.BladeStrikes[slot] = strike;
                }
            }
            if (met == 0) return;
            LeafCells += met;
            LeafWork += used;
            _leafWork[c] += used;
            LeafCutWork += cutWork;
            double rc = used > 0 ? weighted / used : 0;
            var rec = new PassRecord
            {
                Corner = c, Blade = last, Mode = StrikeMode.Carve, Radius = rc, Exit = 0, Work = used, Used = used, SpeedAfter = now.RotorSpeed[c],
                Inertia = J, SpeedIn = now.RotorSpeed[c] * rc, Impulse = sumImpulse, Point = hub + m.Direction * rc, Normal = -m.Direction, Fling = used - cutWork,
                Station = -1,
            };
            Strike(i, d, last, obj, shape, _foliage != WorldIds.NoMaterial ? _foliage : material, WorldIds.NoSurface, rec, events);
            Last = rec;
            Record?.Add(rec);
            Passes++;
        }

        bool Face(int obj, ushort material, byte surface, out MaterialRow row)
        {
            bool soil = surface != WorldIds.NoSurface;
            bool known = soil ? _surfaces[surface].Name != null : obj != WorldIds.Ground && material < _known.Length && _known[material];
            row = !known ? default : soil ? _surfaces[surface] : _rows[material];
            return known && row.CrushStrength > 0;
        }

        // A blade section of chord c, thickness t and pitch θ (its chord line's, the leading edge toward +axis) moving through a
        // softer face at (u_t, u_a) relative to it, along the blade's motion and the rotor's axis (|u| its speed): its attack α = θ
        // − atan2(u_a, u_t), its frontal height across that motion h = c·|sin α| + t·|cos α| (design 5's, at the relative
        // speed), and the face's crushing force on it per newton of that crush's drag along −u, (g_t, g_a): the leading face (the
        // lower one at a positive attack) pressed along its normal at the face's bearing pressure, c/h of the drag (its share
        // c·|sin α|/h along −u), and the leading edge pushed along −u, t·|cos α|/h (the edge pushes only along the motion: 1.3's
        // cot θ of the whole drag gave the edge's share a face's push). A blade turning in soil at rest: g_t −1, g_a c·cos θ/h.
        static void Section(double chord, double thick, double theta, double ut, double ua, double speed, out double height, out double gt,
            out double ga, out double attack)
        {
            attack = theta - DetMath.Atan2(ua, ut);
            DetMath.SinCos(attack, out double sa, out double ca);
            DetMath.SinCos(theta, out double st, out double ct);
            double edge = thick * DetMath.Abs(ca), side = sa < 0 ? -1 : 1;
            height = chord * DetMath.Abs(sa) + edge;
            gt = -(side * chord * st + edge * (ut / speed)) / height;
            ga = (side * chord * ct - edge * (ua / speed)) / height;
        }

        // An impulse (N·s) along −direction at a point of the body, held to what stops the point's approach speed along it (the
        // point's effective mass along it, 1/m + (r × d)·I⁻¹·(r × d)).
        static double Held(double impulse, double approach, Double3 direction, Double3 point, in FlightState now, in MassProperties body)
        {
            Double3 arm = now.Attitude.InverseRotate(point - now.Position) - body.CenterOfMass;
            Double3 lever = Double3.Cross(arm, now.Attitude.InverseRotate(direction));
            double give = body.InverseMass + Double3.Dot(lever, body.InverseInertia * lever);
            return DetMath.Min(impulse, approach / give);
        }

        // The disc's part past the nearest carved face's chord (m; +∞ for none) makes no thrust: its shares go to the rotor for
        // the next step (DamagedRotor.Immersed).
        void Immerse(int c, double chord)
        {
            double thrust = 0, torque = 0;
            if (chord < _radius) _propulsion.Rotor(c).Immersed(chord, out thrust, out torque);
            if (thrust != _propulsion.ImmersedThrust(c) || torque != _propulsion.ImmersedTorque(c)) _propulsion.SetImmersed(c, thrust, torque);
        }

        // A pass's contact time over an arc (rad) at the rotor's speed, held to the step: a slowly turning blade presses the face
        // for the step it is in (the rest of its pass is the next step's), so its push is the face's force over the step at most.
        static double Contact(double arc, double omega) => arc < omega * FlightCore.Dt ? arc / omega : FlightCore.Dt;

        // The entry's half-angle of a jammed blade's remaining tip at a face past it, or the leading edge's for a shape inside.
        static double Entry(double rm, double rtip, double alpha, bool inside) =>
            inside ? alpha : rtip > rm ? DetMath.Acos(rm / rtip) : 0;

        // A tip at radius r's half-arc in a face past it (design 11's addendum): cos α = x_m/r, the chord at r_m, or at −d0/sin γ
        // when the hub's own slab is in the face (π, the whole turn, once that chord is past the far rim).
        static double Half(double rm, double d0, double slope, double r) =>
            rm > 0 ? DetMath.Acos(rm / r) : d0 >= slope * r ? Pi : DetMath.Acos(-d0 / (slope * r));

        /// <summary>Below this wedge (m) the carve's depth share is its midpoint's (numerical: the closed form's difference cancels
        /// there; both agree within 1e-8 at it).</summary>
        const double Sliver = 1e-7;

        // The share of a full-height carve a face past the tip holds (design 11's addendum, derived): the blade's slab is past the
        // face by d(x) = d0 + x·sin γ along n at x along the meeting's direction, so its frontal height H is in the face for
        // clamp(d/sin β, 0, H) of it (the blade taken to its slab's face, as BladeCut meets it). Over the annulus from the root to the
        // tip past the chord x_m, its volume is ∫₀^H A(x_m + t·sin β/sin γ) dt = [Φ(H·sin β − d0) − Φ(−d0)]/sin β (Swept) and its
        // polar moment likewise (Turned), the shares fill and fillS of H·A and H·I (A, I the region's area and polar moment,
        // Segment and Polar). The depth reaches H over a wedge H·sin β/sin γ wide: a face across the disc's plane (sin β 0) holds the
        // whole height (1, 1: model 108's carve, bit for bit), a face parallel to it (sin γ 0) the slab's depth, d0/sin β, everywhere.
        static void Depth(double rtip, double root, double d0, double slope, double tilt, double height, double xm, out double fill, out double fillS)
        {
            double a = Segment(rtip, xm) - Segment(root, xm), i = Polar(rtip, xm) - Polar(root, xm), v, s;
            double wedge = height * tilt / slope;
            if (!(wedge >= Sliver))
            {
                double x = xm + 0.5 * wedge;
                v = height * (Segment(rtip, x) - Segment(root, x));
                s = height * (Polar(rtip, x) - Polar(root, x));
            }
            else
            {
                double hi = height * tilt - d0, lo = -d0;
                v = (Swept(rtip, slope, hi) - Swept(rtip, slope, lo) - Swept(root, slope, hi) + Swept(root, slope, lo)) / tilt;
                s = (Turned(rtip, slope, hi) - Turned(rtip, slope, lo) - Turned(root, slope, hi) + Turned(root, slope, lo)) / tilt;
            }
            fill = a > 0 ? v / (height * a) : 1;
            fillS = i > 0 ? s / (height * i) : 1;
        }

        // A circle r's part past a chord at x (signed, from its centre): its area r²·acos(x/r) − x·√(r² − x²) and its polar moment about
        // the centre r⁴·acos(x/r)/2 − x³·√(r² − x²)/2 − x·(r² − x²)^1.5/6; the whole circle's before −r, none past r.
        static double Segment(double r, double x)
        {
            if (!(x > -r)) return Pi * r * r;
            if (!(x < r)) return 0;
            double w = DetMath.Sqrt((r - x) * (r + x));
            return r * r * DetMath.Acos(x / r) - x * w;
        }

        static double Polar(double r, double x)
        {
            if (!(x > -r)) return 0.5 * Pi * r * r * r * r;
            if (!(x < r)) return 0;
            double w = DetMath.Sqrt((r - x) * (r + x));
            return 0.5 * r * r * r * r * DetMath.Acos(x / r) - 0.5 * x * x * x * w - x * w * w * w / 6;
        }

        // Φ(u) = sin γ·∫Segment dx up to x = u/sin γ (u the depth offset along n): sin γ·[r²·x·acos(x/r) − r²·w + w³/3], w = √(r² − x²);
        // πr²·u with the chord past the far rim, 0 past the near one (so a face parallel to the disc, sin γ 0, is no special case).
        static double Swept(double r, double slope, double u)
        {
            if (!(u > -slope * r)) return Pi * r * r * u;
            if (!(u < slope * r)) return 0;
            double x = u / slope, w = DetMath.Sqrt((r - x) * (r + x));
            return r * r * u * DetMath.Acos(x / r) - slope * w * (r * r - w * w / 3);
        }

        // Ψ(u) = sin γ·∫Polar dx: sin γ·[r⁴·(x·acos(x/r) − w)/2 + r²·w³/6 − w⁵/15]; πr⁴·u/2 past the far rim, 0 past the near one.
        static double Turned(double r, double slope, double u)
        {
            if (!(u > -slope * r)) return 0.5 * Pi * r * r * r * r * u;
            if (!(u < slope * r)) return 0;
            double x = u / slope, w = DetMath.Sqrt((r - x) * (r + x)), w3 = w * w * w;
            return 0.5 * r * r * r * r * (u * DetMath.Acos(x / r) - slope * w) + slope * (r * r * w3 / 6 - w3 * w * w / 15);
        }

        // The rotor's angle held so blade b sits at azimuth psi.
        void Hold(ref FlightState now, int c, int b, double psi) => now.RotorAngle[c] = Wrap(psi - TwoPi * b / _blades);

        // ---- the blade's sections ------------------------------------------------------------------------------------------

        // The station holding x (r/R).
        int Station(double x)
        {
            double k = (x - (_b.Stations[0] - 0.5 * _span)) / _span;
            int i = (int)k;
            return i < 0 ? 0 : i >= _stations ? _stations - 1 : i;
        }

        /// <summary>
        /// How far a load of time s at station struck bends the blade, edgewise or flatwise, over that station's Z (w27-pilot-flight 1.9a,
        /// w27-strikes 1.2, derived): station k is bent over the arm ℓ_k = Reach·Z_k at most, ℓ = √(2aτ/π) at the struck section, the
        /// reach of the bending an impulse sends along a free end (M = P·√(2a/πt)·sin(x²/4at), a = √(EI/ρA)), and Z_k/Z_s the taper's (a
        /// bending wave running into a stiffer section carries a larger moment). A load shorter than the shear wave's crossing of the
        /// section is not yet a beam's: its impulse counts over that time. +∞ (the whole arm) for a held load, and for every load
        /// without ContactSpec.StrikeReach.
        /// </summary>
        double Reach(int struck, double time, double[] spread, double[] shear) =>
            _spec.StrikeReach && time < Steady ? spread[struck] * time / DetMath.Sqrt(DetMath.Max(time, shear[struck])) : double.PositiveInfinity;

        /// <summary>The arm (m) over which a load at radius rc for time s bends station k, edgewise or flatwise: Breaks's, for a test.</summary>
        public double Arm(double rc, int k, double time, bool edgewise)
        {
            int s = Station(rc / _radius);
            double reach = edgewise ? Reach(s, time, _spreadEdge, _shearEdge) * _waveEdge[k] : Reach(s, time, _spreadFlat, _shearFlat) * _waveFlat[k];
            return DetMath.Min(rc - _b.Stations[k] * _radius, reach);
        }

        /// <summary>
        /// The blade's flexural and crush strengths under a load of time s over the sheet's, φ (w27-pilot-flight 1.9a, w27-strikes 1.3):
        /// 1 + RateSlope a decade of strain rate over ISO 178's (RateReference), the rate the strain at the break σ_f/E over the time, held
        /// to 1–RateCap; 1 for a held load, and for every load without ContactSpec.StrikeReach. A break's fracture energy keeps the
        /// sheet's value (no rate was read for it).
        /// </summary>
        public double Rate(double time)
        {
            if (!_spec.StrikeReach || !(time < Steady)) return 1;
            double decades = DetMath.Log(_b.FlexuralStrength / _b.FlexuralModulus / time / RateReference) / 2.302585092994046; // ln 10
            return DetMath.Max(1, DetMath.Min(_spec.RateCap, 1 + _spec.RateSlope * decades));
        }

        // The first station inward from rm (m, the meeting radius) whose bending by an edgewise force fe and a flatwise force ff
        // at the arm rc − x·R (rc the struck span's radius), at most their reach in the time s they act (Reach), passes its strength
        // at that time's rate (Rate; the blade's drawn factor f, the chord share left): design 5's "first passes", searched from the
        // struck span inward, as the load's bending reaches the sections from the contact inward. −1 for none. moment and ratio: the
        // breaking station's moment and its share of its strength, or the most loaded station's when none breaks (the margin printed).
        // most holds a stone's edgewise moment to what its speed imposes, over the struck station's Z (Meet).
        int Breaks(BladeState blade, double f, double rm, double rc, double fe, double ff, double time, out double moment, out double ratio,
            double most = double.PositiveInfinity)
        {
            moment = ratio = 0;
            int s = Station(rc / _radius);
            double edge = Reach(s, time, _spreadEdge, _shearEdge), flat = Reach(s, time, _spreadFlat, _shearFlat);
            f *= Rate(time);
            for (int k = _stations - 1; k >= 0; k--)
            {
                double x = _b.Stations[k] * _radius;
                // A station at the blade's tip (a break leaves the tip at its station) holds nothing beyond it: no break there.
                if (!(x < rm) || !(_b.Stations[k] < blade.TipRadius)) continue;
                double chi = blade.ChordShare[k], arm = rc - x;
                double be = fe * DetMath.Min(arm, edge * _waveEdge[k]), bf = ff * DetMath.Min(arm, flat * _waveFlat[k]);
                be = DetMath.Min(be, most * _waveEdge[k]);
                double me = _edge[k] * f * chi * chi, mf = _flat[k] * f * chi;
                double share = DetMath.Max(me > 0 ? be / me : 0, mf > 0 ? bf / mf : 0);
                if (share > 1)
                {
                    ratio = share;
                    moment = DetMath.Max(be, bf);
                    return k;
                }
                if (!(share > ratio)) continue;
                ratio = share;
                moment = DetMath.Max(be, bf);
            }
            return -1;
        }

        // Whether a blade can flap over a face: the force at its tip that swings it clear is under the one that breaks a station flatwise
        // (at the sheet's strength), and it swings no farther than the blade is long past its root.
        bool Flaps(BladeState blade, double f, double rtip, double force, double swing) =>
            swing < rtip - (_b.Stations[0] - 0.5 * _span) * _radius
            && Breaks(blade, f, _b.Stations[Station(rtip / _radius)] * _radius, rtip, 0, force, Steady, out _, out _) < 0;

        // The blade's first moment of mass from station from out to its tip, kg·m: its pull there at 1 rad/s.
        double Pull(BladeState blade, int from)
        {
            double sum = 0;
            for (int k = from; k < _stations; k++) sum += _mass[k] * blade.ChordShare[k] * blade.Inside(_b.Stations[k], _span) * _b.Stations[k] * _radius;
            return sum;
        }

        // A blade crushed back from r2 to r1 (m) under the pressure p as it turns into a face past its tip: the friction's work over μ,
        // Σ p·A·r·Δφ over its stations, Δφ the turn in which the face runs across each (Half), and turned Σ p·A·Δφ, the push's impulse at 1 rad/s.
        double Rubbed(BladeState blade, double p, double r1, double r2, double rm, double d0, double slope, out double turned)
        {
            double sum = turned = 0;
            for (int k = 0; k < _stations; k++)
            {
                double a = (_b.Stations[k] - 0.5 * _span) * _radius, lo = DetMath.Max(a, r1), hi = DetMath.Min(a + _span * _radius, r2);
                if (!(hi > lo)) continue;
                double push = p * _area[k] * blade.ChordShare[k] * DetMath.Abs(Half(rm, d0, slope, hi) - Half(rm, d0, slope, lo));
                turned += push;
                sum += push * 0.5 * (lo + hi);
            }
            return sum;
        }

        // A blade's shortening under a push of 1 N along its span at rc (m/N): Σ dx/EA from its root out.
        double Shortening(BladeState blade, double rc)
        {
            double sum = 0;
            for (int k = 0; k < _stations; k++)
            {
                double a = (_b.Stations[k] - 0.5 * _span) * _radius, dx = DetMath.Min(a + _span * _radius, rc) - a;
                if (dx > 0) sum += dx / (_b.FlexuralModulus * _area[k] * blade.ChordShare[k]);
            }
            return sum;
        }

        // The most bending energy a blade of strength f holds under a drag at rc (J): ½·F²·Σ x²·dx/EI edgewise, F the drag that breaks its
        // first station and x each station's arm.
        double Wound(BladeState blade, double f, double rc)
        {
            double most = double.PositiveInfinity, give = 0;
            for (int k = 0; k < _stations; k++)
            {
                double arm = rc - _b.Stations[k] * _radius, chi = blade.ChordShare[k];
                if (!(arm > 0)) break;
                if (!(chi > 0)) return 0;
                most = DetMath.Min(most, _edge[k] * f * chi * chi / arm);
                // EI = M_e·E·c/(2·σ_f), the edgewise section's by its strength's moment.
                give += arm * arm * 2 * _b.FlexuralStrength * _span * _radius / (_edge[k] * _b.FlexuralModulus * _b.Chord[k] * chi * chi * chi);
            }
            return give > 0 ? 0.5 * most * most * give : 0;
        }

        // The station whose flatwise moment under a force at rtip is the largest share of its strength; its moment and its
        // proportional limit's moment.
        int Worst(BladeState blade, double f, double rtip, double force, out double moment, out double limit)
        {
            int at = -1;
            double worst = 0;
            moment = limit = 0;
            for (int k = 0; k < _stations; k++)
            {
                double x = _b.Stations[k] * _radius;
                if (!(x < rtip) || !(blade.Inside(_b.Stations[k], _span) > 0)) continue;
                double mf = _flat[k] * f * blade.ChordShare[k], mk = force * (rtip - x);
                if (!(mf > 0) || !(mk / mf > worst)) continue;
                worst = mk / mf;
                at = k;
                moment = mk;
                limit = _b.ProportionalLimit * mf;
            }
            return at;
        }

        // A notch notch deep (m) into the leading edge across w (m) centred at rc (m): each station's chord share there falls by
        // notch over its chord, in proportion to its span inside the width; lo the notch's inner end (r/R). True as a stone's
        // since 1.3 (always, given a width).
        bool Notch(BladeState blade, double rc, double w, double notch, out double lo)
        {
            double R = _radius, hi = (rc + 0.5 * w) / R;
            lo = (rc - 0.5 * w) / R;
            for (int j = 0; j < _stations; j++)
            {
                double a = _b.Stations[j] - 0.5 * _span, z = DetMath.Min(a + _span, DetMath.Min(hi, blade.TipRadius));
                double o = z - DetMath.Max(a, lo);
                if (!(o > 0)) continue;
                double share2 = blade.ChordShare[j] - notch / _b.Chord[j] * (o / _span);
                blade.ChordShare[j] = share2 > 0 ? share2 : 0;
            }
            return true;
        }

        // The blade's volume between r1 and r2 (m), inside its tip, on its chord shares.
        double Volume(BladeState blade, double r1, double r2)
        {
            double lo = r1 / _radius, hi = DetMath.Min(r2 / _radius, blade.TipRadius), sum = 0;
            for (int k = 0; k < _stations; k++)
            {
                double a = _b.Stations[k] - 0.5 * _span, z = a + _span;
                double o = DetMath.Min(z, hi) - DetMath.Max(a, lo);
                if (o > 0) sum += _area[k] * blade.ChordShare[k] * o;
            }
            return sum * _radius;
        }

        // The blade's mass now (its stations inside the tip, on their chord shares), kg.
        double Mass(BladeState blade)
        {
            double sum = 0;
            for (int k = 0; k < _stations; k++) sum += _mass[k] * blade.ChordShare[k] * blade.Inside(_b.Stations[k], _span);
            return sum;
        }

        // Archard's worn volume off the leading edge of the stations from x (r/R) to the tip, in proportion to each one's span in
        // contact: its chord share falls by its volume over the station's whole section. False when nothing was there to wear.
        bool Wear(BladeState blade, double x, double volume)
        {
            double total = 0;
            for (int k = 0; k < _stations; k++) total += Overlap(blade, k, x);
            if (!(total > 0)) return false;
            for (int k = 0; k < _stations; k++)
            {
                double o = Overlap(blade, k, x);
                if (!(o > 0)) continue;
                double left = blade.ChordShare[k] - volume * o / total / (_mass[k] / _b.Density);
                blade.ChordShare[k] = left > 0 ? left : 0;
            }
            return true;
        }

        double Overlap(BladeState blade, int k, double x)
        {
            double a = _b.Stations[k] - 0.5 * _span, z = DetMath.Min(a + _span, blade.TipRadius);
            double o = z - DetMath.Max(a, x);
            return o > 0 ? o : 0;
        }

        // ---- the world, the frames, the log ------------------------------------------------------------------------------------

        // Disc i's pair k (obj, shape): the world's geometry, a terrain's ground the plane its contact touched (w3-farmland-ground
        // 2.2: ContactModel.GroundPlane), a wire its chain's window at the disc.
        bool Geometry(int i, int k, int obj, int shape, byte surface, Double3 hub, in ContactShape d, out ShapeGeometry g, out ReadOnlySpan<Double3> chain)
        {
            chain = default;
            if (obj == WorldIds.Ground && _contacts.Terrain)
            {
                _contacts.DiscPairPlane(i, k, out Double3 point, out Double3 normal);
                g = ContactModel.GroundPlane(point, normal, surface);
                return true;
            }
            if (!_world.Geometry(obj, shape, out g)) return false;
            if (g.Kind != ShapeKind.Wire) return true;
            chain = _world.WirePoints(obj, shape);
            BladeCut.WireWindow(chain, g.Radius, hub, d.Radius + d.HalfThickness, out int lo, out int hi);
            if (hi < lo) return false;
            chain = chain.Slice(lo, hi - lo + 2);
            return true;
        }

        // A world direction in the disc's plane as the rotor's azimuth: blade 0 at ψ lies along body (cos ψ, 0, s·sin ψ).
        double Azimuth(in Quat attitude, Double3 dir, int c)
        {
            Double3 v = attitude.InverseRotate(dir);
            return Wrap(DetMath.Atan2(_spin[c] * v.Z, v.X));
        }

        static double Wrap(double a)
        {
            while (a >= TwoPi) a -= TwoPi;
            while (a < 0) a += TwoPi;
            return a;
        }

        static Double3 PointVelocity(in FlightState s, Double3 point) =>
            s.Velocity + s.Attitude.Rotate(Double3.Cross(s.BodyRate, s.Attitude.InverseRotate(point - s.Position)));

        static void Slot(ref FlightState now, int c, int b, ushort material, double energy, double impulse, double radius)
        {
            int slot = BladeStrikes.Slot(c, b);
            if (slot >= BladeStrikes.Slots) return;
            BladeStrike e = now.BladeStrikes[slot];
            e.Add(StrikeKind.Shape, material, energy, impulse, 0, 0, radius);
            now.BladeStrikes[slot] = e;
        }

        void Strike(int i, in ContactShape d, int b, int obj, int shape, ushort material, byte surface, in PassRecord rec, StepEvents events)
        {
            FlightEvent e = Of(EventKind.BladeStrike, d, obj, shape, material, surface, rec.Point);
            e.Index = (byte)(b | ((int)rec.Mode << 4));
            e.A = rec.Used;
            e.B = rec.Radius;
            e.C = rec.SpeedIn;
            events.Add(e);
        }

        void Damaged(int i, in ContactShape d, int b, StrikeMode mode, int obj, int shape, ushort material, byte surface, Double3 point, double tip,
            double lost, double from, StepEvents events)
        {
            FlightEvent e = Of(EventKind.BladeDamaged, d, obj, shape, material, surface, point);
            e.Index = (byte)(b | ((int)mode << 4));
            e.A = tip;
            e.B = lost;
            e.C = from;
            events.Add(e);
            // A break that leaves the blade at its root's station (p7f-damage 1.6, design 11): the blade is lost, once.
            int slot = d.Corner * _blades + b;
            if (mode != StrikeMode.Break || !(tip <= _b.Stations[0]) || _bladeLost[slot]) return;
            _bladeLost[slot] = true;
            FlightEvent l = Of(EventKind.BladeLost, d, obj, shape, material, surface, point);
            l.Index = (byte)b;
            l.A = tip;
            l.B = lost;
            l.C = from;
            events.Add(l);
        }

        static FlightEvent Of(EventKind kind, in ContactShape d, int obj, int shape, ushort material, byte surface, Double3 point)
        {
            FlightEvent e = FlightEvent.Of(kind);
            e.Part = (ushort)d.Part;
            e.Object = obj;
            e.Shape = shape;
            e.Material = material;
            e.Surface = surface;
            e.Point = point;
            return e;
        }
    }
}
