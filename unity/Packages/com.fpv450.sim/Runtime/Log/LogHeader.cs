using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Log
{
    /// <summary>A log that cannot be read: not a flight log, a format this build does not know, or a broken header.</summary>
    public sealed class FlightLogException : Exception
    {
        public FlightLogException(string message) : base(message)
        {
        }
    }

    /// <summary>A world id and its name, as the header lists the world's surfaces and materials.</summary>
    public readonly struct NamedId
    {
        public readonly int Id;
        public readonly string Name;

        public NamedId(int id, string name)
        {
            Id = id;
            Name = name;
        }
    }

    /// <summary>One named number of the header (the wind preset's parameters).</summary>
    public readonly struct NamedValue
    {
        public readonly string Name;
        public readonly double Value;

        public NamedValue(string name, double value)
        {
            Name = name;
            Value = value;
        }
    }

    /// <summary>One flight-controller setting as logged: its CLI name, its type (1 double, 2 bool, 3 enum) and its bits.</summary>
    public readonly struct SettingValue
    {
        public const byte Double = 1, Bool = 2, Enum = 3;

        public readonly string Name;
        public readonly byte Type;
        public readonly long Bits;

        public SettingValue(string name, byte type, long bits)
        {
            Name = name;
            Type = type;
            Bits = bits;
        }

        public override string ToString() => Type == Double
            ? BitConverter.Int64BitsToDouble(Bits).ToString("R", CultureInfo.InvariantCulture)
            : Type == Bool ? (Bits != 0 ? "on" : "off") : Bits.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The log header (design 10, LOG-01): everything that fixes a flight before its first step, so a replay rebuilds
    /// the flight from it and the logged sticks alone. It holds:
    /// - the flight: the model version and the seed (with the streams opened and every per-flight draw)
    /// - the host: the build, the runtime and the ISA flags (for a cross-machine check, never a refusal: LOG-04)
    /// - the world: the id a replay opens it by, its content hash and QueryVersion, its surface and material names
    /// - the drone: drone.json's hash (0 for a body not read from it), its name and the pilot's loadout; and, entered with
    ///   the file's hash, its props' blade and its motors' internals (p7f-damage; none when the file has none)
    /// - the body the flight started with: the mass model's parts and the mass, CoM and inertia they built
    /// - the propulsion: the motors, the props with their curves, the packs (none for a bench's free body)
    /// - the airframe's drag (none for a bench's body), and the wind: its model ("field", p7c-wind 1.4), its level,
    ///   its start second and the level's preset by name (its per-flight draws are the randomness's), with the
    ///   wakes' obstacles, the gust front and the canopy strips when the flight has them
    /// - the rain (p7c-wind 1.7): its level and its preset by name (its per-flight draws, the rate and the film's
    ///   thickness, are the randomness's), and the camera's lens position the feed's air velocity is taken at
    /// - the lens's glass (w23-storm-and-rain 1.5): bare or coated, its wear, water's angles on it and its draws, from the
    ///   lens's own stream (render-side: the flight never reads it)
    /// - the flight controller's settings, every field by its CLI name, and the board's gyro (w26-pid-wobble 1.2, format 74): its
    ///   filters, noise density, codes per °/s and chain (its stream is the randomness's; none for model 112's ramp)
    /// - the contacts (1.6): drone.json's contact shapes at the loadout with their thresholds, the legs' spring, and the
    ///   physics materials' rows (with what a blade meets, p7f-damage 1.1a) with physics_materials.json's hash, and
    ///   surfaces.json's table with its hash when the flight has one (p7a-ground 1.1; none for a flight without contacts)
    ///   and the legs' side give, its parts and their lever (p7g-legs 1.2–1.4) and the failure law's data and bounds
    /// - the runtime objects the flight placed, in order, each shape in world space (the launch stand: K§6.10's asset,
    ///   pose and order; their material ids are the world's, named by the world entry)
    /// - the fiber's table (p7d-tether 1.1): tether.json's every row with its label, and the file's hash (none for a
    ///   flight without the line); and the line's launch (1.6): its coil part and the empty spool's mass, the laid layout
    ///   when one was given, the two-way switch and the design 4 air's (1.6b; the spool's draw and stream are the
    ///   randomness's)
    /// - the start state with the packs' charge, and the record layouts (so a reader needs no code of ours)
    /// - the input: where the sticks came from (a keyboard flight is for development, never for tuning), the device's
    ///   product name and its report intervals before the flight (p6-input-app 1.1); the host µs of step 0, so a step's
    ///   stick age is derived from the records, and the latency test's figures when the flight was one (1.5)
    /// - the host's state as the flight starts (r1-measurements 1.07, format 73, HostState): its power, CPU clock, share of the
    ///   machine, pacing and workers; machine state only, its texts cleaned (HostState.Clean); a replay ignores it
    /// Sim data only (LOG-05): no user, machine name, path, serial or clock time.
    ///
    /// On disk: Magic, the format version and the header's length (u32), then entries of a u16 tag, a u32 length and
    /// the payload. A reader skips an entry it does not know and lists it in Unknown. Text is a u16 byte count and UTF-8.
    /// </summary>
    public sealed class LogHeader
    {
        /// <summary>The FlightSetup fields the header records, checked against FlightSetup by the suite.</summary>
        public static readonly string[] SetupFieldsLogged =
        {
            "Seed", "Settings", "World", "Mass", "Propulsion", "StartPosition", "StartAttitude", "StartVelocity", "StartBodyRate",
            "StartPackCharge", "Aero", "Wind", "Rain", "CameraPosition", "Contacts", "RuntimeObjects", "Asymmetry", "VortexRing", "GroundEffect",
            "RotorWake", "Flapping", "Interference", "Modes", "Placement", "Tether", "TetherLayout", "TetherCoilPart", "TetherSpoolMass",
            "TetherTwoWay", "TetherDesign4Air", "TetherWithoutContacts", "TetherWithoutCuts", "TetherOneStrength",
            "TetherFountainThroughBody",
            "TetherZeroForceHold", "GyroRange",
            "TetherLinearStep",
            "TetherSlidingTrail",
            "TetherBeforeDesign18",
            "TetherWakeReach4R",
            "TetherAirlessTrail",
            "TetherBeforeDesign21",
            "TetherBeforeDesign23",
            "TetherFullChainRefuses",
            "TetherFreeAirOnFaces",
            "TetherHoldWithoutPress",
            "TetherEdgeIntact",
            "TetherLiftoffPhysical",
            "TetherBeforeDesign27",
            "StemAir", "StemWash",
            "RainWithoutStorm", // w23-storm-and-rain 1.2, in its own entry (TagStorm)
            "StormWithoutBurstStart", // w27-pilot-flight 1.1, as the storm preset's start_in_burst (TagStorm)
            "ContactsInOnePass", // w26-contact-step 1.15, in its own entry (TagPasses)
            "StartFlying", "StartThrottle", "StartTerms", // w27-pilot-flight 1.10, in their own entry (TagFlying)
            "Gyro", // w26-pid-wobble 1.2, in its own entry (TagGyro)
            "Accel", // angle-mode 1.1, in its own entry (TagAccel)
            "Air", // w26-air-and-battery 1.1, in its own entry (TagAir)
            "StartPackTemperature", // w26-air-and-battery 1.2, in the battery's entry (TagBattery)
        };

        /// <summary>The board's gyro's fields the header records (TagGyro), checked against GyroSpec by the suite.</summary>
        public static readonly string[] GyroFieldsLogged = { "AntiAliasHz", "OutputHz", "NoiseDensity", "CodesPerDps", "Chain" };

        /// <summary>The board's accelerometer's fields the header records (TagAccel), checked against AccelSpec by the suite.</summary>
        public static readonly string[] AccelFieldsLogged = { "Position", "CodesPerG", "Estimated", "LevelError", "LevelAzimuthLo", "LevelAzimuthHi" };

        /// <summary>The air's fields the header records (TagAir), checked against AirSpec by the suite.</summary>
        public static readonly string[] AirFieldsLogged = { "Temperature", "Elevation", "Humidity" };

        /// <summary>The tether table's fields the header records (its rows whole, and the file's hash), checked by the suite.</summary>
        public static readonly string[] TetherFieldsLogged = { "ContentHash", "Rows" };
        public static readonly string[] TetherRowFieldsLogged = { "Name", "Label", "Kind", "Values" };

        /// <summary>The modes' fields the header records, checked against AirframeModesSpec by the suite.</summary>
        public static readonly string[] ModesFieldsLogged =
        {
            "ArmModulus", "ArmWidth", "ArmThickness", "ArmLength", "ArmTipShare", "ArmDamping", "MountStiffness", "MountDamping",
            "Camera", "TipMass", "PayloadPart", "CoilPart", "CoilHousingPart", "ArmInPlane", "ArmShearModulus", "ArmFlexuralStrength",
            "ArmShearStrength", "HubHeight", "TwistMoment", "TwistInertia", "StrikeLoad",
        };

        /// <summary>The ground effect's fields the header records, checked against GroundEffectSpec by the suite.</summary>
        public static readonly string[] GroundEffectFieldsLogged =
        {
            "Reach", "LowestHeight", "CeilingAlpha", "RecirculationOnset", "RecirculationSigma", "RecirculationReference",
            "RecirculationBound", "RecirculationLoop", "AirDensity",
        };

        /// <summary>The rotor wake's fields the header records, checked against RotorWakeSpec by the suite.</summary>
        public static readonly string[] RotorWakeFieldsLogged =
            { "ThrustSigma", "CornerFrequency", "Bound", "AirDensity" };

        /// <summary>The flapping's fields the header records, checked against RotorFlappingSpec by the suite.</summary>
        public static readonly string[] FlappingFieldsLogged =
        {
            "LiftSlope", "ZeroLiftAngle", "BendingFrequency", "Southwell", "SkewGain", "Radius", "Blades", "BladeInertia",
            "Stations", "Chords", "Angles", "AirDensity", "EdgewiseThrust", "ProfileDrag", "SheetAngles",
        };

        /// <summary>The wake's fields the header records, checked against RotorInterferenceSpec by the suite.</summary>
        public static readonly string[] InterferenceFieldsLogged =
        {
            "Radius", "AirDensity", "Stations", "Chords", "SkewStep", "SkewNodes", "OffsetStep", "TransportOnset", "TransportWhole",
            "FluctuationSigma", "FluctuationBound", "FluctuationScale",
        };

        /// <summary>The contacts' fields the header records, checked against the types by the suite.</summary>
        public static readonly string[] ContactFieldsLogged =
        {
            "Margin", "CrashAccel", "ImpactWindow", "ImpactSpeed", "FrictionStiffnessRatio", "DampingMassShare",
            "GroundStaticFriction", "GroundKineticFriction", "LegStiffness", "LegDamping", "RingSegments", "Shapes", "Materials", "MaterialsHash",
            "Surfaces", "BladeStrikes", "TipSlide", "WearCoefficient", "StrengthSigma", "StrengthBound", "SectionForm", "PlasticShare", "SlapWidth",
            "FlapFrequency", "FlapSouthwell",
            "LegSideStiffness", "LegSideDampingRatio", "Legs",
            "LegTubeSideStiffness", "LegJawSideStiffness", "LegSwayLoad", "LegTubeAxialStiffness", "LegLeverLength", "HangingGive",
            "BladeRest", "BladeRestSpeed",
            "LegFrameSideStiffness", "LegFrameSwayLoad", "LegFrameLeverLength",
            "MotorBell", "Motors", "BellRubFriction", "BellWearCoefficient", "MagnetHardness", "StatorHardness", "BellDentArc",
            "BladeRoot", "Stems", "PartStems", "AnchorReach", "HangingDepth", "RollOff", "SupportByDepth", "ClampedTube",
            "MotorShaft", "ShaftHingeShare", "BearingFriction", "BearingDentDrag",
            "MotorHeat", "AirTemperature", "CopperSpecificHeat", "CopperTemperatureCoefficient", "IronSpecificHeat", "AirConductivity",
            "AirViscosity", "AirPrandtl", "ArmConductance", "WindingTimeConstant", "ScrapeWearCoefficient",
            // w17-four-legs, in their own entry (TagTips)
            "LegTips", "TipRadius", "ShaftDiameter", "TipReferenceDepth", "TipModulusRatio", "TipPoisson", "ShaftFriction", "ConeFactor",
            "LateralGrowth", "SetDownMin", "SetDownMax",
            // w20-hunter-track design 11's addendum, in its own entry (TagFlat)
            "FlatFaces",
            // w26-contact-step 1.17, in its own entry (TagLayerFace)
            "LayerFace",
            // r2-step-speed 2.56, in its own entry (TagStemsHeld)
            "StemsHeld",
            // w27-pilot-flight 1.7, in its own entry (TagBearingPull)
            "BearingPull", "BearingLifeSlope", "BearingLifeMinimum", "BearingLifeTail",
            // w27-pilot-flight 1.6b, in its own entry (TagHotSpot)
            "HotSpotShort", "WindingHotSpotMin", "WindingHotSpotMax",
            // w27-pilot-flight 1.6c, 1.9b, 1.9d, 1.13 and 1.14, last in the contacts entry, in this order
            "BladeRestSoil", "StoneLaw", "BladeEntry", "GrooveEnds", "FaceLatch", "ExitDepth", "PieceRelease",
            // w27-pilot-flight 1.6d, in its own entry (TagGroove)
            "Groove", "SoilCohesionSigma", "SoilCohesionBound",
            // w27-pilot-flight 1.11a, in its own entry (TagGapDust)
            "GapDust", "DustShare", "VentPassage", "MouthShare",
            // w27-pilot-flight 1.9a, in its own entry (TagStrikeReach)
            "StrikeReach", "BladePoisson", "RateSlope", "RateCap",
            // w27-pilot-flight 1.9c, in its own entry (TagWall)
            "StrikeLever", "WallFold", "FoldGrowth",
            // w27-pilot-flight 1.10c, in its own entry (TagShaftBlow)
            "ShaftBlow",
            // w27-pilot-flight 1.9i, in its own entry (TagFreeShaft)
            "FreeShaft",
        };

        /// <summary>The legs' failure data the header records (in the contacts entry), checked against LegDamageSpec by the suite.</summary>
        public static readonly string[] LegFieldsLogged =
        {
            "Parts", "TJointParts", "Clamp", "Foot", "SocketLever", "FreeLength", "OuterDiameter", "InnerDiameter", "Modulus", "CrackedFactor",
            "BoltDiameter", "GripLength", "ScrewDiameter", "SocketDiameter", "YieldStress", "Elongation", "EdgeFactor", "ClampTorque", "NutFactor",
            "Friction", "TJointTorque", "Interlayer",
            "SkidParts", "Sibling", "Bore", "AirDensity", "LooseDrag", "RestSpeed", "RestRate", "RestSteps", "StubStiffness", "StubStiffnessUp",
            "FrameTopShare", "FrameJointShare", "FrameSelfStiffness", "StiffnessSigma", "StiffnessBound",
            "Play", // w17-four-legs, in its own entry (TagTips)
            "SocketSize", "SocketAxis", // w26-contact-step 1.16, in their own entry (TagSockets)
            "FrictionKinetic", // w26-contact-step 1.2, in its own entry (TagSocketFriction)
        };
        public static readonly string[] ContactShapeFieldsLogged =
            { "Name", "Part", "Role", "Corner", "Material", "A", "B", "Radius", "HalfThickness", "Stiffness", "StiffnessUp", "DampingRatio" };
        public static readonly string[] MaterialRowFieldsLogged =
        {
            "Name", "StaticFriction", "KineticFriction", "Stiffness", "DampingRatio", "AreaLaw", "AreaReferenceDepth", "ElasticModulus", "HasWet",
            "WetStiffnessRatio", "WetStiffness", "WetStaticFriction", "WetKineticFriction", "WetAdhesion", "WetAdhesionRelease", "Hardness",
            "CrushStrength", "Density", "EdgeRadius", "Crown", // Crown in its own entry, TagCrown (w9-village-physics 2.3)
        };

        /// <summary>surfaces.json's table as the contacts entry records it (p7a-ground 1.1), checked against the types by the suite.</summary>
        public static readonly string[] SurfaceTableFieldsLogged =
            { "ReferenceWidth", "FirmLayer", "SandHardness", "ParticleDensity", "WaterDensity", "Wetting", "Surfaces", "Cover", "Hash" };
        public static readonly string[] SurfaceRowFieldsLogged = { "Name", "Dry", "Wet", "Saturated" };
        public static readonly string[] SoilSetFieldsLogged =
        {
            "Rigid", "Bearing", "CohesiveShare", "CohesiveModulus", "FrictionalModulus", "UnloadRatio", "MaxSink", "Damping", "StaticFriction",
            "KineticFriction", "Adhesion", "InterfaceAdhesion", "AdhesionRelease", "LipEdgeRadius", "Cohesion", "BulkDensity", "SandShare", "StoneFraction",
            "StoneDiameter", "Hardness", "CrushStrength", "Density",
            "TipResistance", // w17-four-legs, in its own entry (TagTips)
        };
        public static readonly string[] CoverRowFieldsLogged = { "Kind", "Dry", "Wet" };
        public static readonly string[] CoverSetFieldsLogged =
        {
            "ModulusMin", "ModulusMax", "WallShare", "Density", "DryMassPerArea", "DryMatterContent", "MassPerArea", "PetioleDiameter",
            "HookReleaseMin", "HookReleaseMax", "CutEnergy", "RollFriction", "DampingRatio", "Diameter",
        };
        public static readonly string[] WettingFieldsLogged =
        {
            "BearingWet", "BearingSaturated", "UnloadRatioWet", "UnloadRatioSaturated", "MaxSinkWet", "MaxSinkSaturated", "FrictionWet",
            "FrictionSaturated", "AdhesionWet", "AdhesionSaturated", "InterfaceAdhesionWet", "InterfaceAdhesionSaturated", "AdhesionReleaseWet",
            "AdhesionReleaseSaturated", "CoverHookReleaseWet", "StrawModulusWet", "StrawCutEnergyWet", "StrawDensityWet", "LeafWaterFilm", "CohesionWet",
            "CohesionSaturated", "WaterContentWet",
        };
        public static readonly string[] RuntimeObjectFieldsLogged = { "Name", "Shapes" };
        public static readonly string[] ShapeGeometryFieldsLogged =
            { "Kind", "Center", "AxisX", "AxisY", "AxisZ", "HalfExtents", "Radius", "HalfLength", "Material", "Surface", "SpanA", "SpanB", "Sag" };

        /// <summary>The DronePart fields the header records, checked against DronePart by the suite.</summary>
        public static readonly string[] PartFieldsLogged =
            { "Name", "Kind", "Material", "Mass", "Position", "Size", "Diameter", "Length", "Axis" };

        /// <summary>The propulsion's fields the header records, checked against the structs by the suite.</summary>
        public static readonly string[] PropulsionFieldsLogged = { "Motors", "Props", "Packs", "Rotor", "Esc" }; // Esc in its own entry (TagEsc)

        /// <summary>The ESCs' firmware's fields the header records (TagEsc, w27-pilot-flight 1.6a), checked against EscFirmware by the
        /// suite.</summary>
        public static readonly string[] EscFieldsLogged =
        {
            "StartLimit", "RunSlope", "InitialNumerator", "InitialSlope", "StartRamp", "StartupCommutations", "InitialCommutations",
            "StartupTimeout", "InitialTimeout", "RunTimeout", "MinimumErpm", "FailedStarts", "CountsLostRuns", "RestartPause", "ArmPause",
            "PeriodRegister", "ScanShare", "TimeoutStep", "TimeoutLongest", "StartupShift", "StopClear", // in TagEscTiming (1.9e)
            "StartLifted", "StallBoost", // in TagEscStart (1.10f)
        };

        /// <summary>The props' blades as elements' fields the header records (format 23, p7f-damage 1.2), checked against
        /// DamagedRotorSpec by the suite; its Blade with BladeFieldsLogged.</summary>
        public static readonly string[] RotorFieldsLogged = { "Blade", "LiftSlope", "ZeroLiftAngle", "ProfileDrag" };
        public static readonly string[] MotorFieldsLogged =
            { "Position", "Clockwise", "Kv", "Resistance", "NoLoadCurrent", "RotorInertia", "MagnetPoles", "EscTau", "EscCurrentLimit", "EscDisarm" };
        public static readonly string[] PropsFieldsLogged =
        {
            "Diameter", "Blades", "Pitch", "ThrustCoefficient", "TorqueRatio", "ReferenceRpm", "StaticRpm", "StaticThrustRatio",
            "StaticTorqueRatio", "InflowAdvanceRatio", "InflowThrustRatio", "InflowTorqueRatio", "HForce",
        };
        public static readonly string[] AeroFieldsLogged = { "AirDensity", "BodyArea", "BodyCenterOfPressure", "DragCoefficient", "CoilPart",
            "HullFrontalArea", "HullSize", "HullRatios", "HullAngles", "HullMoments", "HullAddedVolume", "HullPotential", "HullOn" }; // the hull's in its own entry, TagHull (p7c-wind design 12)
        public static readonly string[] WindFieldsLogged = { "Level", "SteadySpeed", "SteadyFromDeg", "SteadyOnsetSeconds", "StartSecond", "Wakes", "Front", "Canopies", "Cuts", "OneScale", "Gaussian" }; // OneScale as the preset's height_scaled, Gaussian as its intermittency_exponent
        public static readonly string[] WakeFieldsLogged = { "OriginX", "OriginZ", "NX", "NZ", "Volumes", "Version" };
        public static readonly string[] VolumeFieldsLogged = { "Kind", "X", "Z", "BaseM", "TopM", "HalfX", "HalfZ", "Radius", "Yaw", "Porosity" };
        public static readonly string[] FrontFieldsLogged = { "Start", "Normal", "Delta", "Speed", "Width", "Uniform" };
        public static readonly string[] CanopyFieldsLogged = { "CentreX", "CentreZ", "AxisDeg", "Length", "Width", "Height", "FrontalAreaIndex" };
        public static readonly string[] CutFieldsLogged = { "CentreLine", "Width", "Depth", "EndFirst", "EndLast", "Covered" };
        public static readonly string[] AsymmetryFieldsLogged =
        {
            "KvBound", "KvSigma", "EscLagBound", "BalanceGrade", "PropMass", "ServiceRpm", "ResistanceBound", "ResistanceSigma",
            "FrictionBound", "FrictionSigma", "InertiaBound", "InertiaSigma", "BladePitchBound", "Blades",
            "PoleClockingBound", // in TagEscTiming
        };
        public static readonly string[] PlacementFieldsLogged =
        {
            "BottleAcross", "BottleAlong", "PackAlong", "PackOut", "CoilAcross", "CoilAlong", "WiringMass", "WiringAcross",
            "BottlePart", "CoilPart", "WiringPart", "PackParts", "CoilHousingPart",
        };
        public static readonly string[] VortexRingFieldsLogged =
        {
            "EntryRate", "ExitRate", "PeakRate", "EndRate", "EntryInflow", "PeakInflow", "EscapeInPlane", "InflowLag", "FluctuationSigma",
            "FluctuationBound", "FluctuationFrequency", "AirDensity", "FixedInducedVelocity",
        };
        public static readonly string[] PackFieldsLogged = { "Part", "Series", "Parallel", "CellCapacity", "CellResistance", "Ocv", "Cell" };

        /// <summary>A pack's cell block's fields the header records (TagBattery, w26-air-and-battery 1.2), checked against CellSpec by the suite.</summary>
        public static readonly string[] CellFieldsLogged =
        {
            "ReferenceTemperature", "Soc", "Ocv", "R0", "R1", "R2", "C1", "C2", "TemperatureLaw", "Entropy", "CellMass", "SpecificHeat", "Surface",
            "Width", "WashShare", "WashSpeedRatio", "Emissivity", "WrapResistance",
        };

        /// <summary>The blade's and the motors' internals' fields the header records (p7f-damage), checked against the types
        /// by the suite.</summary>
        public static readonly string[] BladeFieldsLogged =
        {
            "Stations", "Chord", "Thickness", "SectionAngle", "Fill", "HubDiameter", "HubThickness", "HubBore", "Conditioned", "Density",
            "FlexuralModulus", "FlexuralStrength", "CrushStrength", "FractureEnergy", "ProportionalLimit", "Hardness", "RootMass",
        };
        public static readonly string[] InternalsFieldsLogged =
        {
            "BellFrom", "BellTo", "CanThickness", "CanYield", "BackIronThickness", "BackIronYield", "Gap", "MagnetThickness",
            "MagnetRemanence", "MagnetPermeability", "ShaftDiameter", "ShaftYield", "ShaftUltimate", "HubHeight", "LowerBearingHeight",
            "UpperBearingHeight", "BearingStaticRating", "BearingDynamicRating", "BearingBalls", "BallDiameter", "PitchDiameter",
            "StatorFrom", "StatorTo", "StatorDiameter", "CanModulus", "BackIronModulus", "ShaftModulus", "BellMass", "BellCentre",
            "WindingResistance", "CopperMass", "WindingConductance", "EndTurnArea", "EndTurnDiameter", "StatorSlots", "InsulationRating",
            "InsulationBreakdown", "MagnetMaxTemperature", "RemanenceCoefficient", "Emissivity", "OpenArea", "MotorMass",
        };

        const ushort TagFlight = 1, TagHost = 2, TagWorld = 3, TagDrone = 4, TagBody = 5, TagSettings = 6,
            TagRandomness = 7, TagStart = 8, TagLayouts = 9, TagPropulsion = 10, TagAero = 11, TagWind = 12, TagContacts = 13,
            TagRuntimeObjects = 14, TagInput = 15, TagAsymmetry = 16, TagVortexRing = 17, TagGroundEffect = 18, TagFlapping = 19,
            TagModes = 20, TagRain = 21, TagInterference = 22, TagRotorWake = 23, TagPlacement = 24, TagTether = 25, TagDroneInternals = 26,
            TagStems = 27, TagGround = 28, TagCrown = 29, TagHull = 30, TagStemAir = 31, TagHanging = 32, TagMembers = 33, TagPartStems = 34, TagTips = 35, TagFlat = 36,
            TagHostState = 37, TagStorm = 38;

        public int FormatVersion = LogFormat.Version;
        public int ModelVersion = LogFormat.ModelVersion;
        public ulong Seed;

        public string Build = "", Runtime = "", Isa = "";

        public string WorldId = "";
        public ulong WorldHash;
        public int QueryVersion;
        public NamedId[] Surfaces = new NamedId[0];
        public NamedId[] Materials = new NamedId[0];

        public ulong DroneHash;
        public string DroneName = "";
        public Loadout Loadout;

        /// <summary>drone.json's props.blade and motors[].internals (p7f-damage), entered with the file's hash; null for a body
        /// not read from a drone.json with them.</summary>
        public PropBlade Blade;
        public MotorInternals[] Internals;

        public DronePart[] Parts = new DronePart[0];
        public MassProperties Body;

        /// <summary>The motors, props and packs; null for a body without propulsion.</summary>
        public PropulsionSpec Propulsion;

        public SettingValue[] Settings = new SettingValue[0];

        /// <summary>The airframe's drag; null for none.</summary>
        public AeroSpec Aero;

        /// <summary>The wind: its model's name, its setup, and its level's preset by name (empty for still or steady air).</summary>
        public string WindModel = WindPreset.Model;
        public WindSetup Wind;
        public NamedValue[] WindParameters = new NamedValue[0];

        /// <summary>The rain: its level and its preset by name (empty when Sunny), and the camera's lens, body m. A log
        /// without the entry is Sunny with the camera at the body's origin.</summary>
        public RainLevel Rain;
        public NamedValue[] RainParameters = new NamedValue[0];
        public Double3 CameraPosition;

        /// <summary>The Severe thunderstorm's wind (w23-storm-and-rain 1.2, model 110; its own entry, TagStorm): the switch that
        /// flies its rain alone (FlightSetup.RainWithoutStorm; a log without the entry flew model 109's Severe rain, so it reads
        /// as set), and the storm's preset by name when the flight carried the storm (StormPreset.Named; empty otherwise).</summary>
        public bool RainWithoutStorm;
        public NamedValue[] StormParameters = new NamedValue[0];

        /// <summary>The storm's chain read from its own second 0 (FlightSetup.StormWithoutBurstStart, w27-pilot-flight 1.1), recorded
        /// as the storm preset's start_in_burst: a storm log without the name flew it (every model before 117).</summary>
        public bool StormWithoutBurstStart;

        /// <summary>Every step's contacts in one pass (FlightSetup.ContactsInOnePass, w26-contact-step 1.15; its own entry, TagPasses):
        /// a log without the entry flew it (every model before 123).</summary>
        public bool ContactsInOnePass;

        /// <summary>The contacts; null for none.</summary>
        public ContactSpec Contacts;

        /// <summary>The motors' asymmetry's tolerances; null for identical rotors (its draws are in Draws).</summary>
        public MotorAsymmetry Asymmetry;

        /// <summary>The build's placement tolerances; null for the exact build (its draws are in Draws).</summary>
        public BuildTolerance Placement;

        /// <summary>The rotors' vortex rings; null for none (their stream is in the randomness entry).</summary>
        public VortexRingSpec VortexRing;

        /// <summary>The rotors' ground and ceiling effect; null for none (the wash's stream is in the randomness entry).</summary>
        public GroundEffectSpec GroundEffect;

        /// <summary>The rotors' own wake unsteadiness; null for perfectly steady rotors (its stream is in the randomness entry).</summary>
        public RotorWakeSpec RotorWake;

        /// <summary>The rotors' flapping; null for none.</summary>
        public RotorFlappingSpec Flapping;

        /// <summary>The rotors in each other's wake; null for none (its fluctuation's stream is in the randomness entry).</summary>
        public RotorInterferenceSpec Interference;

        /// <summary>The airframe's modes; null for a rigid airframe.</summary>
        public AirframeModesSpec Modes;

        /// <summary>tether.json's rows and hash; null for a flight without the line. A replay builds its table from these
        /// rows once its own file's hash matches (FlightReplay).</summary>
        public TetherTable Tether;

        /// <summary>The line's launch with the table (FlightSetup's): the laid layout (null: the table's), the coil's part and
        /// its empty spool's mass, the known-wrong two-way spool and the known-wrong design 4 rotors' air (1.6b).</summary>
        public Double3[] TetherLayout;
        public int TetherCoilPart = -1;
        public double TetherSpoolMass;
        public bool TetherTwoWay;
        public bool TetherDesign4Air;
        public bool TetherWithoutContacts;
        public bool TetherWithoutCuts, TetherOneStrength;
        public bool TetherFountainThroughBody;
        public bool TetherZeroForceHold;
        public bool TetherLinearStep;
        public bool TetherSlidingTrail;
        public bool TetherBeforeDesign18;
        public bool TetherWakeReach4R;
        public bool TetherAirlessTrail;
        public bool TetherBeforeDesign21;
        public bool TetherBeforeDesign23;
        public bool TetherFullChainRefuses;
        public bool TetherFreeAirOnFaces;
        public bool TetherHoldWithoutPress;
        public bool TetherEdgeIntact;
        public bool TetherLiftoffPhysical;
        public bool TetherBeforeDesign27;

        /// <summary>The stems' air (w9-village-physics 2.13, its own entry, TagStemAir): whether the stems read the rotors' wash
        /// with distance (FlightSetup.StemWash with a table to read; no log without the entry did), and tether.json's rows and hash
        /// they read without the line (FlightSetup.StemAir; null with the line, or without the wash).</summary>
        public TetherTable StemAir;
        public bool StemWash;

        /// <summary>The runtime objects the flight placed, in order, and the world's object id each got.</summary>
        public RuntimeObject[] RuntimeObjects = new RuntimeObject[0];
        public int[] RuntimeIds = new int[0];

        public string[] Streams = new string[0];
        public ParameterDraw[] Draws = new ParameterDraw[0];

        /// <summary>The lens's glass as the flight drew it (w23-storm-and-rain 1.5, D-147; its own entry, TagLens): bare, or
        /// carrying a water repellent at a drawn wear, with water's angles on it and the draws that made it (LensSpec.Draw of
        /// the seed, in the lens's own stream; render-side: the flight never reads it, and its draws are not in Draws). Null
        /// for a log without the entry: it flew bare glass (`new LensSpec()`).</summary>
        public LensSpec Lens;
        const ushort TagLens = 39;
        // w26-contact-step 1.16: the separate legs' sockets as drawn (41: the gyro's line takes 40).
        const ushort TagSockets = 41;
        // w26-contact-step 1.17: a part inside a layer's piece presses the face it came in by.
        const ushort TagLayerFace = 42;
        // r2-step-speed 2.56: the parts' stems' cache holds every stem its parts can meet (57: 55 is the flying start's).
        const ushort TagStemsHeld = 57;
        // w27-pilot-flight 1.7: the rotor's own unbalance loads its bearings, and they fatigue (46: 43-45 are the line's other units').
        const ushort TagBearingPull = 46;
        // w27-pilot-flight 1.6b: a coil shorts at its hot spot's cut-through (50: 49 is 1.6a's).
        const ushort TagHotSpot = 50;
        // w27-pilot-flight 1.6d: a turning rotor keeps the groove it carves in soil.
        const ushort TagGroove = 51;

        const ushort TagStrikeReach = 52;
        // w27-pilot-flight 1.9c: what a wall gives and takes in a blade's pass.
        const ushort TagWall = 53;
        // w27-pilot-flight 1.10c: a blade's pass is a blow on the hub, not a load held on it.
        const ushort TagShaftBlow = 59;
        // w27-pilot-flight 1.9h-1: the blade sheet is the prop as measured: the flapping on its angles, the blades' roots in the prop's mass.
        const ushort TagBladeSheet = 60;
        // w27-pilot-flight 1.9i: a held blade pushes no harder than its free shaft can carry (58 and 61 are 1.9h-2's and 1.10f's).
        const ushort TagFreeShaft = 62;
        // w26-contact-step 1.2: the sockets' seats hold the tubes by friction, their kinetic value.
        const ushort TagSocketFriction = 43;
        // w26-contact-step 1.15: a step that touches in the contacts' passes (43: the sockets' friction, 1.2; 46: the bearings' pull).
        const ushort TagPasses = 44;

        /// <summary>The flight's air (FlightSetup.Air, w26-air-and-battery 1.1, its own entry, TagAir): its temperature, the field's
        /// elevation and the humidity. Null for a log without the entry, which flew its specs' own air (the reference's).</summary>
        public AirSpec Air;
        const ushort TagAir = 47;

        /// <summary>The packs' temperature at the start, °C (FlightSetup.StartPackTemperature; NaN: the air's), with their cell blocks
        /// (Propulsion.Packs[k].Cell) in the battery's entry (w26-air-and-battery 1.2, its own entry, TagBattery), written only for
        /// packs with the block. A log without it flew packs without cells.</summary>
        public double StartPackTemperature = double.NaN;
        const ushort TagBattery = 48;

        // w27-pilot-flight 1.6a: the ESCs' firmware while it drives (PropulsionSpec.Esc).
        const ushort TagEsc = 49;
        // w27-pilot-flight 1.11a: the dirt in a motor's gap is dry soil's dust (56: 51-55 are the line's other units').
        const ushort TagGapDust = 56;

        // w27-pilot-flight 1.9e: the ESCs' clock (EscFirmware's PeriodRegister and its values) and the magnets' clocking's bound.
        const ushort TagEscTiming = 54;
        // w27-pilot-flight 1.10f: what a firmware's start does past the two entries above (EscFirmware's StartLifted and StallBoost).
        const ushort TagEscStart = 61;

        public Double3 StartPosition, StartVelocity, StartBodyRate;
        public Quat StartAttitude = Quat.Identity;
        public double StartPackCharge = 1;

        /// <summary>The flight began flying (FlightSetup.StartFlying, w27-pilot-flight 1.10, model 130; its own entry, TagFlying, written only
        /// for such a flight), the throttle stick it had held and the I terms it began with, PID units: the setup's, or the hover's
        /// and the trim's as the core found them (FlightCore.StartThrottle, StartTerms), so a replay takes them and finds nothing. A
        /// log without the entry began at rest.</summary>
        public bool StartFlying;
        public double StartThrottle = double.NaN;
        public Axes3 StartTerms;
        const ushort TagFlying = 55;

        /// <summary>The gyro's full scale, °/s (FlightSetup.GyroRange; 0 none).</summary>
        public double GyroRange;

        /// <summary>The board's gyro (FlightSetup.Gyro, w26-pid-wobble 1.2, its own entry, TagGyro); null for a log without the entry,
        /// which read model 112's ramp.</summary>
        public GyroSpec Gyro;
        const ushort TagGyro = 40;

        /// <summary>The board's accelerometer (FlightSetup.Accel, angle-mode 1.1, its own entry, TagAccel); null for a log without the
        /// entry, which flew none: no attitude estimate, and acro whatever its ANGLE switch.</summary>
        public AccelSpec Accel;
        const ushort TagAccel = 63;

        /// <summary>
        /// Where the sticks came from, the device's product name, and the histogram of its report intervals over the
        /// window the input layer measured before the flight (null when none was measured: a keyboard or a bench).
        /// </summary>
        public InputSource Input;
        public string InputDevice = "";
        public ReportIntervals InputIntervals;

        /// <summary>
        /// HostClock µs of step 0 (FlightScheduler.StartUs), the clock the sticks' HostUs are in, so step k's stick age is
        /// StartHostUs + k·1000 + the B of every Pause and Drop hitch up to it − its HostUs; 0 when not recorded (a bench,
        /// a replay, a log before 1.5).
        /// </summary>
        public long StartHostUs;

        /// <summary>The latency test's figures when this flight was one (LatencyTest, p6-input-app 1.5), else null.</summary>
        public InputLatency InputLatency;

        /// <summary>The host's state as the flight starts (format 73's host state entry); null for a log without it (format 72
        /// and 69). Its texts are cleaned as they are written (HostState.Clean).</summary>
        public HostState Host = new HostState();

        public LogField[] StepFields = LogFormat.StepFields;
        public LogField[] EventFields = LogFormat.EventFields;
        public LogField[] EndFields = LogFormat.EndFields;

        /// <summary>Entries and settings this reader did not know.</summary>
        public readonly List<string> Unknown = new List<string>();

        /// <summary>The prologue and header's length on disk.</summary>
        public long Length { get; private set; }

        /// <summary>
        /// The header of a flight: its setup and the core made from it, read right after the core's construction (the
        /// per-flight draws are made by then). The host sets Build, Isa and WorldId, and SetDrone for a drone.json body. Its host
        /// state is the core's own values with the host's readings, which host fills (none: the defaults).
        /// </summary>
        public static LogHeader For(FlightSetup setup, FlightCore core, IHostState host)
        {
            LogHeader h = For(setup, core);
            host?.Read(h.Host);
            return h;
        }

        /// <summary>The same with no host readings: the host state's defaults beside the core's own values.</summary>
        public static LogHeader For(FlightSetup setup, FlightCore core)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (core == null) throw new ArgumentNullException(nameof(core));
            var h = new LogHeader
            {
                Seed = setup.Seed,
                Runtime = CurrentRuntime(),
                WorldHash = core.World.ContentHash,
                QueryVersion = core.World.QueryVersion,
                Body = core.Body,
                Propulsion = setup.Propulsion,
                Settings = SettingsOf(core.Settings),
                StartPosition = setup.StartPosition,
                StartAttitude = setup.StartAttitude,
                StartVelocity = setup.StartVelocity,
                StartBodyRate = setup.StartBodyRate,
                StartPackCharge = setup.StartPackCharge,
                StartFlying = setup.StartFlying,
                StartThrottle = core.StartThrottle,
                StartTerms = core.StartTerms,
                StartPackTemperature = setup.StartPackTemperature,
                GyroRange = setup.GyroRange,
                Gyro = setup.Gyro?.Clone(),
                Accel = setup.Accel?.Clone(),
                Air = setup.Air?.Clone(),
                Aero = setup.Aero?.Clone(),
                Wind = setup.Wind,
                WindParameters = PresetOf(setup.Wind.Level, setup.Wind.OneScale, setup.Wind.Gaussian),
                Rain = setup.Rain,
                RainParameters = RainPreset.Named(setup.Rain),
                RainWithoutStorm = setup.RainWithoutStorm,
                StormParameters = core.Wind.Storm != null ? core.Wind.Storm.Preset.Named() : new NamedValue[0],
                StormWithoutBurstStart = setup.StormWithoutBurstStart,
                ContactsInOnePass = setup.ContactsInOnePass,
                CameraPosition = setup.CameraPosition,
                Contacts = setup.Contacts?.Clone(),
                Asymmetry = setup.Asymmetry?.Clone(),
                Placement = setup.Placement?.Clone(),
                VortexRing = setup.VortexRing?.Clone(),
                GroundEffect = setup.GroundEffect?.Clone(),
                RotorWake = setup.RotorWake?.Clone(),
                Flapping = setup.Flapping?.Clone(),
                Interference = setup.Interference?.Clone(),
                Modes = setup.Modes?.Clone(),
                Tether = setup.Tether,
                TetherLayout = (Double3[])setup.TetherLayout?.Clone(),
                TetherCoilPart = setup.TetherCoilPart,
                TetherSpoolMass = setup.TetherSpoolMass,
                TetherTwoWay = setup.TetherTwoWay,
                TetherDesign4Air = setup.TetherDesign4Air,
                TetherWithoutContacts = setup.TetherWithoutContacts,
                TetherWithoutCuts = setup.TetherWithoutCuts,
                TetherOneStrength = setup.TetherOneStrength,
                TetherFountainThroughBody = setup.TetherFountainThroughBody,
                TetherZeroForceHold = setup.TetherZeroForceHold,
                TetherLinearStep = setup.TetherLinearStep,
                TetherSlidingTrail = setup.TetherSlidingTrail,
                TetherBeforeDesign18 = setup.TetherBeforeDesign18,
                TetherWakeReach4R = setup.TetherWakeReach4R,
                TetherAirlessTrail = setup.TetherAirlessTrail,
                TetherBeforeDesign21 = setup.TetherBeforeDesign21,
                TetherBeforeDesign23 = setup.TetherBeforeDesign23,
                TetherFullChainRefuses = setup.TetherFullChainRefuses,
                TetherFreeAirOnFaces = setup.TetherFreeAirOnFaces,
                TetherHoldWithoutPress = setup.TetherHoldWithoutPress,
                TetherEdgeIntact = setup.TetherEdgeIntact,
                TetherLiftoffPhysical = setup.TetherLiftoffPhysical,
                TetherBeforeDesign27 = setup.TetherBeforeDesign27,
                StemWash = setup.StemWash && (setup.Tether ?? setup.StemAir) != null,
                StemAir = setup.StemWash && setup.Tether == null ? setup.StemAir : null,
                RuntimeObjects = (RuntimeObject[])(setup.RuntimeObjects ?? new RuntimeObject[0]).Clone(),
                RuntimeIds = (int[])core.RuntimeIds.Clone(),
                Host = HostState.Of(core),
            };
            var surfaces = new List<NamedId>();
            for (int id = 1; id < 255; id++)
            {
                string name = core.World.Query.SurfaceName((byte)id);
                if (name != null) surfaces.Add(new NamedId(id, name));
            }
            var materials = new List<NamedId>();
            for (int id = 1; id < ushort.MaxValue; id++)
            {
                string name = core.World.Query.MaterialName((ushort)id);
                if (name != null) materials.Add(new NamedId(id, name));
            }
            h.Surfaces = surfaces.ToArray();
            h.Materials = materials.ToArray();
            h.Parts = new DronePart[setup.Mass.PartCount];
            for (int i = 0; i < h.Parts.Length; i++)
                h.Parts[i] = setup.Mass.Part(i);
            h.Streams = new string[core.Random.Opened.Count];
            for (int i = 0; i < h.Streams.Length; i++)
                h.Streams[i] = core.Random.Opened[i];
            h.Draws = new ParameterDraw[core.Random.Draws.Count];
            for (int i = 0; i < h.Draws.Length; i++)
                h.Draws[i] = core.Random.Draws[i];
            // The lens's glass: the seed's, by the function the drawn side's LensWater takes it from.
            h.Lens = LensSpec.Draw(setup.Seed);
            return h;
        }

        /// <summary>A pilot's level's preset by name, as the header records it; none for still or steady air.</summary>
        public static NamedValue[] PresetOf(WindLevel level) => PresetOf(level, false);

        /// <summary>The same for the field a flight flies: the level's, or its one-scale field (WindSetup.OneScale, p7c-wind
        /// design 16's known-wrong), named by height_scaled.</summary>
        public static NamedValue[] PresetOf(WindLevel level, bool oneScale) => PresetOf(level, oneScale, false);

        /// <summary>The same with the Gaussian field (WindSetup.Gaussian, w27-gusts design 2's known-wrong), named by
        /// intermittency_exponent 0.</summary>
        public static NamedValue[] PresetOf(WindLevel level, bool oneScale, bool gaussian)
        {
            if (level == WindLevel.Still || level == WindLevel.Steady) return new NamedValue[0];
            WindPreset p = oneScale ? WindPreset.Of(level).OneScale() : WindPreset.Of(level);
            if (gaussian) p = p.Gaussian();
            return new[]
            {
                new NamedValue("mean_lo_m_s", p.MeanLo), new NamedValue("mean_hi_m_s", p.MeanHi),
                new NamedValue("reference_height_m", p.ReferenceHeight), new NamedValue("cover_height_m", p.CoverHeight),
                new NamedValue("roughness_m", p.Roughness), new NamedValue("displacement_over_cover", p.DisplacementRatio),
                new NamedValue("profile_top_m", p.ProfileTop), new NamedValue("taper_height_m", p.TaperHeight),
                new NamedValue("intensity_sigma_over_u", p.Intensity), new NamedValue("vertical_over_horizontal_sigma", p.VerticalRatio),
                new NamedValue("horizontal_scale_m", p.HorizontalScale), new NamedValue("vertical_scale_m", p.VerticalScale),
                new NamedValue(HeightScaledName, p.HeightScaled ? 1 : 0), new NamedValue("horizontal_scale_over_height", p.HorizontalScaleOverHeight),
                new NamedValue("vertical_scale_over_height", p.VerticalScaleOverHeight),
                new NamedValue("modes", p.Modes), new NamedValue("shortest_wavelength_m", p.ShortestWavelength),
                new NamedValue("longest_over_knee", p.LongestFraction),
                new NamedValue(IntermittencyName, p.IntermittencyExponent), new NamedValue("cascade_waves", p.CascadeWaves),
                new NamedValue("cascade_root_over_scale", p.CascadeRootOverScale),
                new NamedValue("wake_eddy_min_over_h", p.WakeEddyMin), new NamedValue("wake_eddy_max_over_h", p.WakeEddyMax),
                new NamedValue("wake_modes", p.WakeModes),
                new NamedValue("canopy_sigma_u_over_ustar", p.CanopySigmaU), new NamedValue("canopy_sigma_v_over_ustar", p.CanopySigmaV),
                new NamedValue("canopy_sigma_w_over_ustar", p.CanopySigmaW), new NamedValue("canopy_scale_u_over_h", p.CanopyScaleU),
                new NamedValue("canopy_scale_w_over_h", p.CanopyScaleW), new NamedValue("canopy_modes", p.CanopyModes),
                new NamedValue("canopy_convection_over_uh", p.CanopyConvection), new NamedValue("canopy_decay_power", p.CanopyDecay),
                new NamedValue("blending_over_h", p.BlendingHeights), new NamedValue("canopy_edge_over_h", p.CanopyEdge),
                new NamedValue("meander_sigma_deg", p.MeanderSigmaDeg), new NamedValue("meander_tau_s", p.MeanderTau),
                new NamedValue("meander_lag_s", p.MeanderLag), new NamedValue("shift_rate_per_s", p.ShiftRate),
                new NamedValue("shift_lo_deg", p.ShiftLoDeg), new NamedValue("shift_hi_deg", p.ShiftHiDeg),
                new NamedValue("ramp_lo_s", p.RampLo), new NamedValue("ramp_hi_s", p.RampHi), new NamedValue("horizon_s", p.Horizon),
            };
        }

        /// <summary>The preset's name for its scales by height (p7c-wind design 16): 1 the level's field, 0 its one-scale field.</summary>
        public const string HeightScaledName = "height_scaled";

        /// <summary>The preset's name for the gusts' intermittency exponent (w27-gusts design 2): 0 the Gaussian field.</summary>
        public const string IntermittencyName = "intermittency_exponent";

        // Whether a log's preset flew the open modes' cascade: a log without the name flew the Gaussian field (every model
        // before 119).
        static bool IntermittentIn(NamedValue[] preset)
        {
            foreach (NamedValue v in preset)
                if (v.Name == IntermittencyName) return v.Value > 0;
            return false;
        }

        // Whether a log's preset flew the scales by height: a log without the name flew the one-scale field (every model
        // before design 16).
        static bool HeightScaledIn(NamedValue[] preset)
        {
            foreach (NamedValue v in preset)
                if (v.Name == HeightScaledName) return v.Value != 0;
            return false;
        }

        // Whether a log's storm started in a burst (D-172): a log without the name read the chain from its own second 0 (every
        // model before 117).
        static bool StartInBurstIn(NamedValue[] storm)
        {
            foreach (NamedValue v in storm)
                if (v.Name == StormPreset.StartInBurstName) return v.Value != 0;
            return false;
        }

        /// <summary>This process's runtime and architecture, as the header records them (".NET 10.0.x X64", "Mono …").</summary>
        public static string CurrentRuntime() => RuntimeInformation.FrameworkDescription + " " + RuntimeInformation.ProcessArchitecture;

        /// <summary>The body came from drone.json at this loadout; its blade and motors' internals with it.</summary>
        public void SetDrone(DroneSpec spec, in Loadout loadout)
        {
            DroneHash = spec.ContentHash;
            DroneName = spec.Name ?? "";
            Loadout = loadout;
            Blade = spec.Blade;
            Internals = (MotorInternals[])spec.Internals?.Clone();
        }

        /// <summary>
        /// The flight's setup again, on world (which a replay opened for WorldId and checked against WorldHash). The
        /// settings must match this build's FcSettings field for field; problems lists what does not.
        /// </summary>
        public FlightSetup ToSetup(FlightWorld world, List<string> problems)
        {
            ReadSettings(out FcSettings settings, problems);
            return new FlightSetup
            {
                Seed = Seed,
                Settings = settings,
                World = world,
                Mass = new MassModel(Parts),
                Propulsion = Propulsion,
                StartPosition = StartPosition,
                StartAttitude = StartAttitude,
                StartVelocity = StartVelocity,
                StartBodyRate = StartBodyRate,
                StartPackCharge = StartPackCharge,
                StartFlying = StartFlying,
                StartThrottle = StartThrottle,
                StartTerms = StartFlying ? StartTerms : (Axes3?)null,
                StartPackTemperature = StartPackTemperature,
                GyroRange = GyroRange,
                Gyro = Gyro?.Clone(),
                Accel = Accel?.Clone(),
                Air = Air?.Clone(),
                Aero = Aero?.Clone(),
                Wind = Wind,
                Rain = Rain,
                RainWithoutStorm = RainWithoutStorm,
                StormWithoutBurstStart = StormWithoutBurstStart,
                ContactsInOnePass = ContactsInOnePass,
                CameraPosition = CameraPosition,
                Contacts = Contacts?.Clone(),
                Asymmetry = Asymmetry?.Clone(),
                Placement = Placement?.Clone(),
                VortexRing = VortexRing?.Clone(),
                GroundEffect = GroundEffect?.Clone(),
                RotorWake = RotorWake?.Clone(),
                Flapping = Flapping?.Clone(),
                Interference = Interference?.Clone(),
                Modes = Modes?.Clone(),
                Tether = Tether,
                TetherLayout = (Double3[])TetherLayout?.Clone(),
                TetherCoilPart = TetherCoilPart,
                TetherSpoolMass = TetherSpoolMass,
                TetherTwoWay = TetherTwoWay,
                TetherDesign4Air = TetherDesign4Air,
                TetherWithoutContacts = TetherWithoutContacts,
                TetherWithoutCuts = TetherWithoutCuts,
                TetherOneStrength = TetherOneStrength,
                TetherFountainThroughBody = TetherFountainThroughBody,
                TetherZeroForceHold = TetherZeroForceHold,
                TetherLinearStep = TetherLinearStep,
                TetherSlidingTrail = TetherSlidingTrail,
                TetherBeforeDesign18 = TetherBeforeDesign18,
                TetherWakeReach4R = TetherWakeReach4R,
                TetherAirlessTrail = TetherAirlessTrail,
                TetherBeforeDesign21 = TetherBeforeDesign21,
                TetherBeforeDesign23 = TetherBeforeDesign23,
                TetherFullChainRefuses = TetherFullChainRefuses,
                TetherFreeAirOnFaces = TetherFreeAirOnFaces,
                TetherHoldWithoutPress = TetherHoldWithoutPress,
                TetherEdgeIntact = TetherEdgeIntact,
                TetherLiftoffPhysical = TetherLiftoffPhysical,
                TetherBeforeDesign27 = TetherBeforeDesign27,
                StemAir = StemAir,
                StemWash = StemWash,
                RuntimeObjects = (RuntimeObject[])RuntimeObjects.Clone(),
            };
        }

        /// <summary>The runtime object's name of a world object id, or null when the flight placed none by that id.</summary>
        public string RuntimeObjectName(int id)
        {
            for (int i = 0; i < RuntimeIds.Length && i < RuntimeObjects.Length; i++)
                if (RuntimeIds[i] == id) return RuntimeObjects[i].Name;
            return null;
        }

        /// <summary>The surface or material name of an id, or the id itself when the header has no name for it.</summary>
        public string SurfaceName(int id) => NameOf(Surfaces, id);

        public string MaterialName(int id) => NameOf(Materials, id);

        static string NameOf(NamedId[] names, int id)
        {
            foreach (NamedId n in names)
                if (n.Id == id)
                    return n.Name;
            return "#" + id.ToString(CultureInfo.InvariantCulture);
        }

        // ---- settings: every public field of FcSettings by name, in ordinal order ----

        static FieldInfo[] SettingsFields()
        {
            FieldInfo[] fields = typeof(FcSettings).GetFields(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(fields, new ByOrdinalName());
            return fields;
        }

        // The settings' order, by name, ordinal (r1-measurements 1.07, the architecture audit's T6): a comparer, not a lambda, so the
        // type holds no compiler-named delegate cache whose name moves with every header entry (StaticInitTests).
        sealed class ByOrdinalName : IComparer<FieldInfo>
        {
            public int Compare(FieldInfo a, FieldInfo b) => string.CompareOrdinal(a.Name, b.Name);
        }

        public static SettingValue[] SettingsOf(in FcSettings settings)
        {
            object boxed = settings;
            FieldInfo[] fields = SettingsFields();
            var values = new SettingValue[fields.Length];
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo f = fields[i];
                object v = f.GetValue(boxed);
                if (f.FieldType == typeof(double))
                    values[i] = new SettingValue(f.Name, SettingValue.Double, BitConverter.DoubleToInt64Bits((double)v));
                else if (f.FieldType == typeof(bool))
                    values[i] = new SettingValue(f.Name, SettingValue.Bool, (bool)v ? 1 : 0);
                else if (f.FieldType.IsEnum)
                    values[i] = new SettingValue(f.Name, SettingValue.Enum, Convert.ToInt64(v, CultureInfo.InvariantCulture));
                else
                    throw new InvalidOperationException("the log cannot record FcSettings." + f.Name + " of type " + f.FieldType.Name);
            }
            return values;
        }

        /// <summary>The logged settings as this build's FcSettings; a field either side lacks goes into problems.</summary>
        public void ReadSettings(out FcSettings settings, List<string> problems)
        {
            object boxed = default(FcSettings);
            FieldInfo[] fields = SettingsFields();
            var found = new bool[fields.Length];
            foreach (SettingValue v in Settings)
            {
                int i = Array.FindIndex(fields, f => f.Name == v.Name);
                if (i < 0)
                {
                    problems.Add("the log has the setting " + v.Name + ", which this build's FcSettings lacks");
                    continue;
                }
                FieldInfo f = fields[i];
                byte expected = f.FieldType == typeof(double) ? SettingValue.Double
                    : f.FieldType == typeof(bool) ? SettingValue.Bool : SettingValue.Enum;
                if (v.Type != expected)
                {
                    problems.Add("the setting " + v.Name + " has another type in the log");
                    continue;
                }
                found[i] = true;
                object value = v.Type == SettingValue.Double ? BitConverter.Int64BitsToDouble(v.Bits)
                    : v.Type == SettingValue.Bool ? (object)(v.Bits != 0) : System.Enum.ToObject(f.FieldType, v.Bits);
                f.SetValue(boxed, value);
            }
            for (int i = 0; i < fields.Length; i++)
                if (!found[i])
                    problems.Add("the log has no value for the setting " + fields[i].Name);
            settings = (FcSettings)boxed;
        }

        // ---- on disk ----

        /// <summary>The prologue and the header, as the recorder writes them before the first step.</summary>
        public byte[] Encode()
        {
            var body = new MemoryStream();
            var w = new BinaryWriter(body);
            Entry(w, TagFlight, e =>
            {
                e.Write(ModelVersion);
                e.Write(Seed);
            });
            Entry(w, TagHost, e =>
            {
                Text(e, Build);
                Text(e, Runtime);
                Text(e, Isa);
            });
            Entry(w, TagWorld, e =>
            {
                Text(e, WorldId);
                e.Write(WorldHash);
                e.Write(QueryVersion);
                e.Write((ushort)Surfaces.Length);
                foreach (NamedId n in Surfaces)
                {
                    e.Write((byte)n.Id);
                    Text(e, n.Name);
                }
                e.Write((ushort)Materials.Length);
                foreach (NamedId n in Materials)
                {
                    e.Write((ushort)n.Id);
                    Text(e, n.Name);
                }
            });
            Entry(w, TagDrone, e =>
            {
                e.Write(DroneHash);
                Text(e, DroneName);
                e.Write(Loadout.Payload);
                e.Write(Loadout.Legs);
                e.Write(Loadout.CoilPaidOut);
            });
            Entry(w, TagBody, e =>
            {
                e.Write((ushort)Parts.Length);
                foreach (DronePart p in Parts)
                {
                    Text(e, p.Name);
                    e.Write((byte)p.Kind);
                    Text(e, p.Material);
                    e.Write(p.Mass);
                    V3(e, p.Position);
                    V3(e, p.Size);
                    e.Write(p.Diameter);
                    e.Write(p.Length);
                    V3(e, p.Axis);
                }
                e.Write(Body.Mass);
                e.Write(Body.InverseMass);
                V3(e, Body.CenterOfMass);
                S3(e, Body.Inertia);
                S3(e, Body.InverseInertia);
            });
            Entry(w, TagPropulsion, e =>
            {
                e.Write(Propulsion != null);
                if (Propulsion == null) return;
                foreach (DroneMotor m in Propulsion.Motors)
                {
                    V3(e, m.Position);
                    e.Write(m.Clockwise);
                    e.Write(m.Kv);
                    e.Write(m.Resistance);
                    e.Write(m.NoLoadCurrent);
                    e.Write(m.RotorInertia);
                    e.Write(m.MagnetPoles);
                    e.Write(m.EscTau);
                    e.Write(m.EscCurrentLimit);
                    e.Write((int)m.EscDisarm);
                }
                DroneProps p = Propulsion.Props;
                e.Write(p.Diameter);
                e.Write(p.Blades);
                e.Write(p.Pitch);
                e.Write(p.ThrustCoefficient);
                e.Write(p.TorqueRatio);
                e.Write(p.ReferenceRpm);
                foreach (double[] curve in new[] { p.StaticRpm, p.StaticThrustRatio, p.StaticTorqueRatio, p.InflowAdvanceRatio, p.InflowThrustRatio, p.InflowTorqueRatio })
                    Numbers(e, curve);
                e.Write(p.HForce);
                foreach (DronePack k in Propulsion.Packs)
                {
                    e.Write(k.Part);
                    e.Write(k.Series);
                    e.Write(k.Parallel);
                    e.Write(k.CellCapacity);
                    e.Write(k.CellResistance);
                    Numbers(e, k.Ocv);
                }
                // The props' blades as elements (format 23, p7f-damage 1.2).
                DamagedRotorSpec rotor = Propulsion.Rotor;
                e.Write(rotor != null);
                if (rotor == null) return;
                WriteBlade(e, rotor.Blade);
                e.Write(rotor.LiftSlope);
                e.Write(rotor.ZeroLiftAngle);
                e.Write(rotor.ProfileDrag);
            });
            Entry(w, TagDroneInternals, e =>
            {
                // drone.json's hash, the file these tables are read from (format 19, p7f-damage 1.1b).
                e.Write(DroneHash);
                e.Write(Blade != null);
                if (Blade != null) WriteBlade(e, Blade);
                WriteInternals(e, Internals);
            });
            Entry(w, TagAero, e =>
            {
                e.Write(Aero != null);
                if (Aero == null) return;
                e.Write(Aero.AirDensity);
                V3(e, Aero.BodyArea);
                V3(e, Aero.BodyCenterOfPressure);
                e.Write(Aero.DragCoefficient);
                e.Write(Aero.CoilPart);
            });
            Entry(w, TagWind, e =>
            {
                Text(e, WindModel);
                e.Write((byte)Wind.Level);
                e.Write(Wind.SteadySpeed);
                e.Write(Wind.SteadyFromDeg);
                e.Write(Wind.SteadyOnsetSeconds);
                e.Write(Wind.StartSecond);
                e.Write((ushort)WindParameters.Length);
                foreach (NamedValue v in WindParameters)
                {
                    Text(e, v.Name);
                    e.Write(v.Value);
                }
                // The wakes' obstacles (p7c-wind 1.5) with the wake grid's version they fly (WakeLayout.Version), and the gust front
                // (1.4), each after a flag.
                WakeLayout b = Wind.Wakes;
                e.Write(b != null);
                if (b != null)
                {
                    e.Write(b.Version);
                    e.Write(b.OriginX);
                    e.Write(b.OriginZ);
                    e.Write(b.NX);
                    e.Write(b.NZ);
                    e.Write(b.Volumes.Length);
                    foreach (WindVolume v in b.Volumes)
                    {
                        e.Write((byte)v.Kind);
                        foreach (double x in new[] { v.X, v.Z, v.BaseM, v.TopM, v.HalfX, v.HalfZ, v.Radius, v.Yaw, v.Porosity })
                            e.Write(x);
                    }
                }
                GustFront g = Wind.Front;
                e.Write(g != null);
                if (g != null)
                {
                    V3(e, g.Start);
                    V3(e, g.Normal);
                    V3(e, g.Delta);
                    e.Write(g.Speed);
                    e.Write(g.Width);
                    e.Write(g.Uniform);
                }
                // The canopy strips (p7c-wind 1.5, format 9; format 14 a count, 0 for none: a map's belt has one a section).
                CanopyStrip[] strips = Wind.Canopies ?? new CanopyStrip[0];
                e.Write((ushort)strips.Length);
                foreach (CanopyStrip c in strips)
                    foreach (double x in new[] { c.CentreX, c.CentreZ, c.AxisDeg, c.Length, c.Width, c.Height, c.FrontalAreaIndex })
                        e.Write(x);
                // The cuts (p7c-wind 1.10, format 20): a count, 0 for none; each its roof flag, opening, depth and ends, then
                // its centre line.
                CutSpec[] cuts = Wind.Cuts ?? new CutSpec[0];
                e.Write((ushort)cuts.Length);
                foreach (CutSpec c in cuts)
                {
                    e.Write(c.Covered);
                    foreach (double x in new[] { c.Width, c.Depth, c.EndFirst, c.EndLast })
                        e.Write(x);
                    e.Write(c.CentreLine.Length);
                    foreach (Double3 p in c.CentreLine)
                        V3(e, p);
                }
            });
            Entry(w, TagContacts, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                ContactSpec c = Contacts;
                foreach (double v in new[] { c.Margin, c.CrashAccel, c.ImpactWindow, c.ImpactSpeed, c.FrictionStiffnessRatio,
                    c.DampingMassShare, c.GroundStaticFriction, c.GroundKineticFriction, c.LegStiffness, c.LegDamping })
                    e.Write(v);
                e.Write(c.RingSegments);
                e.Write(c.BladeStrikes);
                e.Write(c.TipSlide);
                foreach (double v in new[] { c.WearCoefficient, c.StrengthSigma, c.StrengthBound, c.SectionForm, c.PlasticShare, c.SlapWidth,
                    c.FlapFrequency, c.FlapSouthwell })
                    e.Write(v);
                e.Write((ushort)c.Shapes.Length);
                foreach (ContactShape s in c.Shapes)
                {
                    Text(e, s.Name);
                    e.Write(s.Part);
                    e.Write((byte)s.Role);
                    e.Write(s.Corner);
                    Text(e, s.Material);
                    V3(e, s.A);
                    V3(e, s.B);
                    e.Write(s.Radius);
                    e.Write(s.HalfThickness);
                    e.Write(s.Stiffness);
                    e.Write(s.StiffnessUp);
                    e.Write(s.DampingRatio);
                }
                e.Write((ushort)c.Materials.Length);
                foreach (MaterialRow m in c.Materials)
                {
                    Text(e, m.Name);
                    e.Write(m.StaticFriction);
                    e.Write(m.KineticFriction);
                    e.Write(m.Stiffness);
                    e.Write(m.DampingRatio);
                    // p7a-ground 1.1 (format 17; 14 on p7a-ground): the area law, the slender member's modulus and the wet block.
                    e.Write((byte)m.AreaLaw);
                    e.Write(m.AreaReferenceDepth);
                    e.Write(m.ElasticModulus);
                    e.Write(m.HasWet);
                    foreach (double v in new[] { m.WetStiffnessRatio, m.WetStiffness, m.WetStaticFriction, m.WetKineticFriction, m.WetAdhesion, m.WetAdhesionRelease })
                        e.Write(v);
                    // p7f-damage 1.1a (format 25 on p7f-damage): what a blade meets.
                    e.Write(m.Hardness);
                    e.Write(m.CrushStrength);
                    e.Write(m.Density);
                    // p7d-tether 1.7 (format 43): the arris the fiber bends over.
                    e.Write(m.EdgeRadius);
                }
                e.Write(c.MaterialsHash);
                // surfaces.json's table and hash after its flag (format 17; 14 on p7a-ground).
                e.Write(c.Surfaces != null);
                if (c.Surfaces != null) WriteSurfaces(e, c.Surfaces);
                // The legs' side give and their failure law (format 27 and 31 on p7g-legs), after surfaces.json's table.
                e.Write(c.LegSideStiffness);
                e.Write(c.LegSideDampingRatio);
                e.Write(c.LegTubeSideStiffness);
                e.Write(c.LegJawSideStiffness);
                e.Write(c.LegSwayLoad);
                e.Write(c.LegTubeAxialStiffness);
                e.Write(c.LegLeverLength); // p7g-legs 1.4 (format 39): the lever
                e.Write(c.HangingGive); // p7g-legs (format 41): a hanging half's whole give geometric
                e.Write(c.BladeRest); // p7f-damage 1.3b (format 42): props are parts at rest
                e.Write(c.BladeRestSpeed);
                e.Write(c.LegFrameSideStiffness); // p7g-legs (format 44): the skid's frame fore and aft
                e.Write(c.LegFrameSwayLoad);
                e.Write(c.LegFrameLeverLength);
                // p7f-damage 1.5 (format 48): the motors' bells, their laws' coefficients and the motors' internals.
                e.Write(c.MotorBell);
                foreach (double v in new[] { c.BellRubFriction, c.BellWearCoefficient, c.MagnetHardness, c.StatorHardness, c.BellDentArc })
                    e.Write(v);
                WriteInternals(e, c.Motors);
                e.Write(c.BladeRoot); // model 64 (format 54): no blade inside its root
                // p7f-damage 1.6 (format 56): the shafts and the bearings, their switch and their laws' coefficients.
                e.Write(c.MotorShaft);
                foreach (double v in new[] { c.ShaftHingeShare, c.BearingFriction, c.BearingDentDrag })
                    e.Write(v);
                // p7f-damage 1.6b (format 60): the motors' heat and dirt, their switch and their laws' numbers.
                e.Write(c.MotorHeat);
                foreach (double v in new[] { c.AirTemperature, c.CopperSpecificHeat, c.CopperTemperatureCoefficient, c.IronSpecificHeat, c.AirConductivity,
                    c.AirViscosity, c.AirPrandtl, c.ArmConductance, c.WindingTimeConstant, c.ScrapeWearCoefficient })
                    e.Write(v);
                e.Write(c.Legs != null);
                if (c.Legs == null)
                {
                    e.Write(c.BladeRestSoil); // the entry's last fields, below
                    e.Write(c.StoneLaw);
                    e.Write(c.BladeEntry);
                    e.Write(c.GrooveEnds);
                    e.Write(c.FaceLatch);
                    e.Write(c.ExitDepth);
                    e.Write(c.PieceRelease);
                    return;
                }
                LegDamageSpec l = c.Legs;
                for (int k = 0; k < 4; k++)
                {
                    e.Write(l.Parts[k]);
                    e.Write(l.TJointParts[k]);
                    V3(e, l.Clamp[k]);
                    V3(e, l.Foot[k]);
                }
                foreach (double v in new[] { l.SocketLever, l.FreeLength, l.OuterDiameter, l.InnerDiameter, l.Modulus, l.CrackedFactor, l.BoltDiameter,
                    l.GripLength, l.ScrewDiameter, l.SocketDiameter })
                    e.Write(v);
                foreach (LegBound b in new[] { l.YieldStress, l.Elongation, l.EdgeFactor, l.ClampTorque, l.NutFactor, l.Friction, l.TJointTorque, l.Interlayer })
                {
                    e.Write(b.Value);
                    e.Write(b.Min);
                    e.Write(b.Max);
                }
                for (int k = 0; k < 4; k++)
                {
                    e.Write(l.SkidParts[k]);
                    e.Write(l.Sibling[k]);
                    V3(e, l.Bore[k]);
                }
                e.Write(l.AirDensity);
                e.Write(l.LooseDrag);
                e.Write(l.RestSpeed);
                e.Write(l.RestRate);
                e.Write(l.RestSteps);
                e.Write(l.StubStiffness); // p7g-legs (format 41): a broken leg's stub's contact spring
                e.Write(l.StubStiffnessUp);
                e.Write(l.FrameTopShare); // p7g-legs (format 44): the skid's frame in the law
                e.Write(l.FrameJointShare);
                e.Write(l.FrameSelfStiffness);
                // w27-pilot-flight 1.6c (model 128): a blade at rest bears on soil. After the legs' block, and no format change: an entry
                // that ends before it is a log of a blade that bore nothing.
                e.Write(c.BladeRestSoil);
                // w27-pilot-flight 1.9b: a soil's stones' own law. No format change: an
                // entry that ends before it is a log whose stones sat at the carve's centroid.
                e.Write(c.StoneLaw);
                // w27-pilot-flight 1.9d (model 139): a blade meets a face that comes to it, and a groove's pass ends as it is. No
                // format change: an entry that ends before one is a log that flew without it.
                e.Write(c.BladeEntry);
                e.Write(c.GrooveEnds);
                // w27-pilot-flight 1.13: a latched pair holds a face, not a plane, and the switch of 1.13b, its depth its way out. No
                // format change: an entry that ends before them is a log whose latched planes went on past
                // their boxes' edges and whose capsules were read over the place their plane was taken at.
                e.Write(c.FaceLatch);
                e.Write(c.ExitDepth);
                // w27-pilot-flight 1.14: a leg piece leaves with the energy it has. As those: a log without it threw its pieces.
                e.Write(c.PieceRelease);
            });
            Entry(w, TagRain, e =>
            {
                e.Write((byte)Rain);
                e.Write((ushort)RainParameters.Length);
                foreach (NamedValue v in RainParameters)
                {
                    Text(e, v.Name);
                    e.Write(v.Value);
                }
                V3(e, CameraPosition);
            });
            Entry(w, TagAsymmetry, e =>
            {
                e.Write(Asymmetry != null);
                if (Asymmetry == null) return;
                e.Write(Asymmetry.KvBound);
                e.Write(Asymmetry.KvSigma);
                e.Write(Asymmetry.EscLagBound);
                e.Write(Asymmetry.BalanceGrade);
                e.Write(Asymmetry.PropMass);
                e.Write(Asymmetry.ServiceRpm);
                e.Write(Asymmetry.ResistanceBound);
                e.Write(Asymmetry.ResistanceSigma);
                e.Write(Asymmetry.FrictionBound);
                e.Write(Asymmetry.FrictionSigma);
                e.Write(Asymmetry.InertiaBound);
                e.Write(Asymmetry.InertiaSigma);
                e.Write(Asymmetry.BladePitchBound);
                e.Write(Asymmetry.Blades);
            });
            Entry(w, TagPlacement, e =>
            {
                e.Write(Placement != null);
                if (Placement == null) return;
                e.Write(Placement.BottleAcross);
                e.Write(Placement.BottleAlong);
                e.Write(Placement.PackAlong);
                e.Write(Placement.PackOut);
                e.Write(Placement.CoilAcross);
                e.Write(Placement.CoilAlong);
                e.Write(Placement.WiringMass);
                e.Write(Placement.WiringAcross);
                e.Write(Placement.BottlePart);
                e.Write(Placement.CoilPart);
                e.Write(Placement.WiringPart);
                e.Write((ushort)Placement.PackParts.Length);
                foreach (int p in Placement.PackParts) e.Write(p);
                e.Write(Placement.CoilHousingPart);
            });
            Entry(w, TagVortexRing, e =>
            {
                e.Write(VortexRing != null);
                if (VortexRing == null) return;
                VortexRingSpec v = VortexRing;
                foreach (double x in new[]
                         {
                             v.EntryRate, v.ExitRate, v.PeakRate, v.EndRate, v.EntryInflow, v.PeakInflow, v.EscapeInPlane, v.InflowLag,
                             v.FluctuationSigma, v.FluctuationBound, v.FluctuationFrequency, v.AirDensity, v.FixedInducedVelocity,
                         })
                    e.Write(x);
            });
            Entry(w, TagGroundEffect, e =>
            {
                e.Write(GroundEffect != null);
                if (GroundEffect == null) return;
                GroundEffectSpec g = GroundEffect;
                foreach (double x in new[]
                         {
                             g.Reach, g.LowestHeight, g.CeilingAlpha, g.RecirculationOnset, g.RecirculationSigma,
                             g.RecirculationReference, g.RecirculationBound, g.RecirculationLoop, g.AirDensity,
                         })
                    e.Write(x);
            });
            Entry(w, TagRotorWake, e =>
            {
                e.Write(RotorWake != null);
                if (RotorWake == null) return;
                RotorWakeSpec k = RotorWake;
                foreach (double x in new[] { k.ThrustSigma, k.CornerFrequency, k.Bound, k.AirDensity })
                    e.Write(x);
            });
            Entry(w, TagFlapping, e =>
            {
                e.Write(Flapping != null);
                if (Flapping == null) return;
                RotorFlappingSpec f = Flapping;
                foreach (double x in new[] { f.LiftSlope, f.ZeroLiftAngle, f.BendingFrequency, f.Southwell, f.SkewGain, f.Radius, f.BladeInertia, f.AirDensity })
                    e.Write(x);
                e.Write(f.Blades);
                e.Write((ushort)f.Stations.Length);
                for (int i = 0; i < f.Stations.Length; i++)
                {
                    e.Write(f.Stations[i]);
                    e.Write(f.Chords[i]);
                    e.Write(f.Angles[i]);
                }
                e.Write(f.EdgewiseThrust);
                e.Write(f.ProfileDrag);
            });
            Entry(w, TagModes, e =>
            {
                e.Write(Modes != null);
                if (Modes == null) return;
                AirframeModesSpec m = Modes;
                foreach (double x in new[]
                         {
                             m.ArmModulus, m.ArmWidth, m.ArmThickness, m.ArmLength, m.ArmTipShare, m.ArmDamping, m.MountStiffness,
                             m.MountDamping, m.Camera.X, m.Camera.Y, m.Camera.Z,
                             m.TipMass[0], m.TipMass[1], m.TipMass[2], m.TipMass[3],
                         })
                    e.Write(x);
                e.Write(m.PayloadPart);
                e.Write(m.CoilPart);
                e.Write(m.CoilHousingPart);
                e.Write(m.ArmInPlane);
                foreach (double x in new[] { m.ArmShearModulus, m.ArmFlexuralStrength, m.ArmShearStrength })
                    e.Write(x);
                for (int i = 0; i < 4; i++)
                {
                    e.Write(m.HubHeight[i]);
                    e.Write(m.TwistMoment[i]);
                    e.Write(m.TwistInertia[i]);
                }
            });
            Entry(w, TagInterference, e =>
            {
                e.Write(Interference != null);
                if (Interference == null) return;
                RotorInterferenceSpec k = Interference;
                foreach (double x in new[]
                         {
                             k.Radius, k.AirDensity, k.SkewStep, k.OffsetStep, k.TransportOnset, k.TransportWhole, k.FluctuationSigma,
                             k.FluctuationBound, k.FluctuationScale,
                         })
                    e.Write(x);
                e.Write(k.SkewNodes);
                e.Write((ushort)k.Stations.Length);
                for (int i = 0; i < k.Stations.Length; i++)
                {
                    e.Write(k.Stations[i]);
                    e.Write(k.Chords[i]);
                }
            });
            Entry(w, TagTether, e =>
            {
                e.Write(Tether != null);
                if (Tether == null) return;
                e.Write(Tether.ContentHash);
                e.Write((ushort)Tether.Rows.Length);
                foreach (TetherRow row in Tether.Rows)
                {
                    Text(e, row.Name);
                    e.Write(row.Label);
                    e.Write((byte)row.Kind);
                    e.Write((ushort)row.Values.Length);
                    foreach (double x in row.Values) e.Write(x);
                }
                e.Write(TetherCoilPart);
                e.Write(TetherSpoolMass);
                e.Write(TetherTwoWay);
                e.Write(TetherDesign4Air);
                e.Write(TetherWithoutContacts);
                e.Write(TetherWithoutCuts);
                e.Write(TetherOneStrength);
                e.Write(TetherFountainThroughBody);
                e.Write(TetherZeroForceHold);
                e.Write(TetherLinearStep);
                e.Write(TetherSlidingTrail);
                e.Write(TetherBeforeDesign18);
                e.Write(TetherWakeReach4R);
                e.Write(TetherAirlessTrail);
                e.Write(TetherLayout != null);
                if (TetherLayout != null)
                {
                    e.Write((ushort)TetherLayout.Length);
                    foreach (Double3 p in TetherLayout)
                    {
                        e.Write(p.X);
                        e.Write(p.Y);
                        e.Write(p.Z);
                    }
                }
                e.Write(TetherBeforeDesign21); // p7d-tether design 21: last, so a log without it reads as the slots before it
                e.Write(TetherBeforeDesign23); // p7d-tether design 23: after it, so a log without it reads as the step before it
                e.Write(TetherFullChainRefuses); // p7d-tether design 24's R2: after it, so a log without it reads as the chain before it
                e.Write(TetherFreeAirOnFaces); // design 24's R1: after it, so a log without it reads as the air before it
                e.Write(TetherHoldWithoutPress); // design 24's C1: after it, so a log without it reads as the slots before it
                e.Write(TetherEdgeIntact); // design 25: after it, so a log without it reads as the edge before it
                e.Write(TetherLiftoffPhysical); // design 26: after it, so a log without it reads as the liftoffs before it
                e.Write(TetherBeforeDesign27); // design 27: after it, so a log without it reads as the launch and the wear before it
            });
            Entry(w, TagRuntimeObjects, e =>
            {
                e.Write((ushort)RuntimeObjects.Length);
                for (int i = 0; i < RuntimeObjects.Length; i++)
                {
                    RuntimeObject o = RuntimeObjects[i];
                    e.Write(i < RuntimeIds.Length ? RuntimeIds[i] : -1);
                    Text(e, o.Name);
                    e.Write((ushort)o.Shapes.Length);
                    foreach (ShapeGeometry g in o.Shapes)
                    {
                        e.Write((byte)g.Kind);
                        V3(e, g.Center);
                        V3(e, g.AxisX);
                        V3(e, g.AxisY);
                        V3(e, g.AxisZ);
                        V3(e, g.HalfExtents);
                        e.Write(g.Radius);
                        e.Write(g.HalfLength);
                        e.Write(g.Material);
                        e.Write(g.Surface);
                        V3(e, g.SpanA);
                        V3(e, g.SpanB);
                        e.Write(g.Sag);
                    }
                }
            });
            Entry(w, TagSettings, e =>
            {
                e.Write((ushort)Settings.Length);
                foreach (SettingValue v in Settings)
                {
                    Text(e, v.Name);
                    e.Write(v.Type);
                    e.Write(v.Bits);
                }
            });
            Entry(w, TagRandomness, e =>
            {
                e.Write((ushort)Streams.Length);
                foreach (string s in Streams) Text(e, s);
                e.Write((ushort)Draws.Length);
                foreach (ParameterDraw d in Draws)
                {
                    Text(e, d.Stream);
                    Text(e, d.Parameter);
                    e.Write(d.Lo);
                    e.Write(d.Hi);
                    e.Write(d.Value);
                    e.Write(d.Index);
                }
            });
            // The lens's glass since w23-storm-and-rain 1.5 (D-147), an entry of its own (no format change): coated or bare, the
            // wear, water's advancing and receding angles on it (rad), and the draws that made it, each as the randomness
            // entry writes one. A log without it flew bare glass.
            if (Lens != null)
                Entry(w, TagLens, e =>
                {
                    e.Write(Lens.Coated);
                    e.Write(Lens.CoatingWear);
                    e.Write(Lens.AdvancingAngle);
                    e.Write(Lens.RecedingAngle);
                    e.Write((ushort)Lens.Draws.Length);
                    foreach (ParameterDraw d in Lens.Draws)
                    {
                        Text(e, d.Stream);
                        Text(e, d.Parameter);
                        e.Write(d.Lo);
                        e.Write(d.Hi);
                        e.Write(d.Value);
                        e.Write(d.Index);
                    }
                });
            Entry(w, TagStart, e =>
            {
                V3(e, StartPosition);
                e.Write(StartAttitude.X);
                e.Write(StartAttitude.Y);
                e.Write(StartAttitude.Z);
                e.Write(StartAttitude.W);
                V3(e, StartVelocity);
                V3(e, StartBodyRate);
                e.Write(StartPackCharge);
                e.Write(GyroRange);
            });
            Entry(w, TagLayouts, e =>
            {
                Layout(e, LogFormat.StepBlock, StepFields);
                Layout(e, LogFormat.EventBlock, EventFields);
                Layout(e, LogFormat.EndBlock, EndFields);
            });
            Entry(w, TagInput, e =>
            {
                e.Write((byte)Input);
                Text(e, InputDevice);
                ReportIntervals r = InputIntervals;
                e.Write(r == null ? 0 : r.BinUs);
                e.Write((ushort)(r == null ? 0 : r.Counts.Length));
                if (r != null)
                {
                    foreach (long n in r.Counts) e.Write(n);
                    e.Write(r.Count);
                    e.Write(r.SumUs);
                    e.Write(r.MinUs);
                    e.Write(r.MaxUs);
                }
                // 1.5, appended: a reader of 1.1's entry stops before it.
                e.Write(StartHostUs);
                InputLatency l = InputLatency;
                e.Write(l != null);
                if (l == null) return;
                e.Write(l.Steps);
                Spread(e, l.FirstStep);
                Spread(e, l.Motor);
            });
            // The stems on the props (w9-village-physics 2.2), an entry of its own so the earlier entries keep their layouts: the
            // contacts' switch and each cover row's stem diameter, dry and wet, then the modes' strike load (G8). A log without it
            // (format 72 and 69, and every earlier build's) flew neither.
            Entry(w, TagStems, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null)
                {
                    e.Write(Contacts.Stems);
                    CoverRow[] cover = Contacts.Surfaces?.Cover ?? new CoverRow[0];
                    e.Write((byte)cover.Length);
                    foreach (CoverRow k in cover)
                    {
                        e.Write(k.Dry.Diameter);
                        e.Write(k.Wet.Diameter);
                    }
                }
                e.Write(Modes != null);
                if (Modes != null) e.Write(Modes.StrikeLoad);
            });
            // The ground's and the legs' switches since w9-village-physics 2.9, an entry of its own as the stems' (no format
            // change): the anchors' reach (2.4) and the legs' stiffness spread (leg.stiffness). A log without it flew the reach
            // from model 86 and no spread.
            Entry(w, TagGround, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.AnchorReach);
                e.Write(Contacts.Legs != null);
                if (Contacts.Legs == null) return;
                e.Write(Contacts.Legs.StiffnessSigma);
                e.Write(Contacts.Legs.StiffnessBound);
            });
            // The crowns' twigs and leaves since w9-village-physics 2.3, an entry of its own as the stems' (no format change):
            // each material row's crown block, in the rows' order. A log without it flew model 89's twig shells.
            Entry(w, TagCrown, e =>
            {
                MaterialRow[] rows = Contacts?.Materials ?? new MaterialRow[0];
                e.Write((ushort)rows.Length);
                foreach (MaterialRow m in rows)
                {
                    CrownRow k = m.Crown;
                    e.Write(k != null);
                    if (k == null) continue;
                    foreach (double x in new[] { k.TwigLength, k.TwigDiameter, k.TwigFreeLength, k.TwigRupture, k.TwigModulus, k.LeafMassPerArea, k.LeafDryMatter,
                        k.LeafWork, k.LeafCriticalSpeed, k.LeafCell })
                        e.Write(x);
                    e.Write((ushort)k.Variants.Length);
                    for (int i = 0; i < k.Variants.Length; i++)
                    {
                        Text(e, k.Variants[i]);
                        e.Write(k.LeafAreaDensity[i]);
                    }
                }
            });
            // The hull's moment since p7c-wind design 12, an entry of its own as the crowns' (no format change). A log without it
            // flew no hull moment.
            Entry(w, TagHull, e =>
            {
                e.Write(Aero != null);
                if (Aero == null) return;
                e.Write(Aero.HullFrontalArea);
                V3(e, Aero.HullSize);
                S3(e, Aero.HullAddedVolume);
                e.Write(Aero.HullPotential);
                e.Write(Aero.HullOn);
                double[] ratios = Aero.HullRatios ?? new double[0];
                e.Write((ushort)ratios.Length);
                for (int i = 0; i < ratios.Length; i++)
                {
                    e.Write(ratios[i]);
                    e.Write((ushort)Aero.HullAngles[i].Length);
                    for (int k = 0; k < Aero.HullAngles[i].Length; k++)
                    {
                        e.Write(Aero.HullAngles[i][k]);
                        e.Write(Aero.HullMoments[i][k]);
                    }
                }
            });
            // The stems' air since w9-village-physics 2.13, an entry of its own as the stems' (no format change): the wash's
            // switch, then tether.json's rows and hash when the stems read them without the line. A log without it flew 2.12's
            // column.
            Entry(w, TagStemAir, e =>
            {
                e.Write(StemWash);
                e.Write(StemAir != null);
                if (StemAir == null) return;
                e.Write(StemAir.ContentHash);
                e.Write((ushort)StemAir.Rows.Length);
                foreach (TetherRow row in StemAir.Rows)
                {
                    Text(e, row.Name);
                    e.Write(row.Label);
                    e.Write((byte)row.Kind);
                    e.Write((ushort)row.Values.Length);
                    foreach (double x in row.Values) e.Write(x);
                }
            });
            // The hanging half's depth law since w9-village-physics 2.6b, an entry of its own as the ground's (no format change). A
            // log without it flew model 98's placement.
            Entry(w, TagHanging, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.HangingDepth);
            });
            // A latched pair on a round member, a support's touch by its own depth and a tube's touch in its clamp's jaws since
            // w9-village-physics 2.6d, an entry of their own (no format change). A log without it flew model 100's three laws.
            Entry(w, TagMembers, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.RollOff);
                e.Write(Contacts.SupportByDepth);
                e.Write(Contacts.ClampedTube);
            });
            // The parts' push by the stems and a crown's leaves since w16-plants-in-the-air 1.5, an entry of its own (no format
            // change). A log without it flew model 103's contacts, whose parts skimmed both with no force.
            Entry(w, TagPartStems, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.PartStems);
            });
            // A blade meets a face lying flat across its disc since w20-hunter-track design 11's addendum, an entry of its own (no
            // format change). A log without it flew model 108's root rule.
            Entry(w, TagFlat, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.FlatFaces);
            });
            // The legs' tips in the soil since w17-four-legs 1.3, an entry of its own (no format change): the switch, the tip and its
            // law's values, and surfaces.json's tip_resistance_pa rows (each surface's dry, wet and saturated sets, under the table's
            // hash in the contacts entry). A log without it flew the skids (model 105 and earlier).
            Entry(w, TagTips, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                ContactSpec c = Contacts;
                e.Write(c.LegTips);
                e.Write(c.TipRadius);
                e.Write(c.ShaftDiameter);
                e.Write(c.TipReferenceDepth);
                e.Write(c.TipModulusRatio);
                e.Write(c.TipPoisson);
                e.Write(c.ShaftFriction);
                e.Write(c.ConeFactor);
                e.Write(c.LateralGrowth);
                e.Write(c.SetDownMin);
                e.Write(c.SetDownMax);
                SurfaceRow[] rows = c.Surfaces != null ? c.Surfaces.Surfaces : new SurfaceRow[0];
                e.Write((ushort)rows.Length);
                foreach (SurfaceRow row in rows)
                {
                    e.Write(row.Dry.TipResistance);
                    e.Write(row.Wet.TipResistance);
                    e.Write(row.Saturated.TipResistance);
                }
                // The sockets' play's bounds (the legs' law's; its four draws are in the randomness entry).
                e.Write(c.Legs != null);
                if (c.Legs == null) return;
                e.Write(c.Legs.Play.Value);
                e.Write(c.Legs.Play.Min);
                e.Write(c.Legs.Play.Max);
            });
            // The Severe thunderstorm's wind since w23-storm-and-rain 1.2 (model 110), an entry of its own (no format change): the
            // switch that flies its rain alone, and the storm's preset by name when the flight carried the storm. A log without
            // it flew model 109's Severe rain, the rain alone.
            Entry(w, TagStorm, e =>
            {
                e.Write(RainWithoutStorm);
                e.Write((ushort)StormParameters.Length);
                foreach (NamedValue v in StormParameters)
                {
                    Text(e, v.Name);
                    e.Write(v.Value);
                }
            });
            // The board's gyro since w26-pid-wobble 1.2 (model 113, format 74), an entry of its own: the sensor's filters, its noise
            // density (its stream, imu.noise, is in the randomness entry), its codes per °/s and its chain. A log without it read
            // model 112's ramp (FlightSetup.Gyro null).
            if (Gyro != null)
                Entry(w, TagGyro, e =>
                {
                    e.Write(Gyro.AntiAliasHz);
                    e.Write(Gyro.OutputHz);
                    e.Write(Gyro.NoiseDensity);
                    e.Write(Gyro.CodesPerDps);
                    e.Write(Gyro.Chain);
                });
            // The separate legs' sockets as drawn since w26-contact-step 1.16 (model 115), an entry of its own (no format change): each
            // leg's box and its arm's way. A log without it flew model 114's ring, which this build's replay refuses by its model.
            Entry(w, TagSockets, e =>
            {
                LegDamageSpec l = Contacts?.Legs;
                e.Write(l != null);
                if (l == null) return;
                for (int k = 0; k < 4; k++)
                {
                    V3(e, l.SocketSize[k]);
                    V3(e, l.SocketAxis[k]);
                }
            });
            // A part inside a layer's piece presses the face it came into the layer by since w26-contact-step 1.17 (model 116), an entry of
            // its own (no format change). A log without it flew model 115's nearest face.
            Entry(w, TagLayerFace, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.LayerFace);
            });
            // The rotor's own unbalance on its bearings and their fatigue since w27-pilot-flight 1.7 (model 118), an entry of its own (no
            // format change): the switch and the lives' spread (its draws, motor.bearing_life, are in the randomness entry). A log
            // without it flew model 117's bearings, which read the strikes and the contacts alone and never tired.
            Entry(w, TagBearingPull, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.BearingPull);
                e.Write(Contacts.BearingLifeSlope);
                e.Write(Contacts.BearingLifeMinimum);
                e.Write(Contacts.BearingLifeTail);
            });
            // The flight's air since w26-air-and-battery 1.1, an entry of its own written only with it (no format change, so a golden's
            // header keeps its bytes): its temperature (°C), the field's elevation (m) and the humidity; then, for a reader without
            // this code, the state they make (Air): the pressure (Pa), σ, the viscosity's ratio and the density at the aero block's
            // reference (or the standard's 1.225), kg/m³. A replay derives the state again from the first three.
            if (Air != null)
                Entry(w, TagAir, e =>
                {
                    var state = new Fpv450.Sim.Flight.Air(Air);
                    e.Write(Air.Temperature);
                    e.Write(Air.Elevation);
                    e.Write(Air.Humidity);
                    e.Write(state.Pressure);
                    e.Write(state.DensityRatio);
                    e.Write(state.ViscosityRatio);
                    e.Write((Aero != null ? Aero.AirDensity : Fpv450.Sim.Flight.Air.ReferenceDensity) * state.DensityRatio);
                });
            // The packs' cells since w26-air-and-battery 1.2 (format 75), an entry of its own written only for packs with the block (so a
            // flight on packs without it keeps its header's bytes): the start temperature (°C, NaN for the air's), then each pack's cell
            // block whole, CellFieldsLogged's order.
            if (Propulsion != null && Propulsion.Packs[0].Cell != null)
                Entry(w, TagBattery, e =>
                {
                    e.Write(StartPackTemperature);
                    foreach (DronePack k in Propulsion.Packs)
                    {
                        CellSpec c = k.Cell;
                        e.Write(c.ReferenceTemperature);
                        foreach (double[] table in new[] { c.Soc, c.Ocv, c.R0, c.R1, c.R2 })
                            Numbers(e, table);
                        e.Write(c.C1);
                        e.Write(c.C2);
                        Numbers(e, c.TemperatureLaw);
                        Numbers(e, c.Entropy);
                        e.Write(c.CellMass);
                        e.Write(c.SpecificHeat);
                        e.Write(c.Surface);
                        e.Write(c.Width);
                        e.Write(c.WashShare);
                        e.Write(c.WashSpeedRatio);
                        e.Write(c.Emissivity);
                        e.Write(c.WrapResistance);
                    }
                });
            // The sockets' seats hold the tubes by friction since w26-contact-step 1.2 (model 120), an entry of its own (no format change):
            // the file's kinetic value and its bounds (each leg's static value is its clamp.friction draw, in the randomness entry). A log
            // without it flew no friction in the play.
            Entry(w, TagSocketFriction, e =>
            {
                LegDamageSpec l = Contacts?.Legs;
                e.Write(l != null);
                if (l == null) return;
                e.Write(l.FrictionKinetic.Value);
                e.Write(l.FrictionKinetic.Min);
                e.Write(l.FrictionKinetic.Max);
            });
            // A step that touches runs the contacts and the rigid body in passes since w26-contact-step 1.15 (model 123), an entry of
            // its own (no format change): the switch that flies one pass. A log without it flew one pass.
            Entry(w, TagPasses, e => e.Write(ContactsInOnePass));
            // A coil shorts where its hot spot passes the enamel's cut-through since w27-pilot-flight 1.6b (model 125), an entry of its own
            // (no format change): the switch and the margin's bounds (its draws, motor.winding_hot_spot, are in the randomness entry). A
            // log without it flew a coil that shorts at the wire's class rating.
            Entry(w, TagHotSpot, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.HotSpotShort);
                e.Write(Contacts.WindingHotSpotMin);
                e.Write(Contacts.WindingHotSpotMax);
            });
            // The ESCs' firmware since w27-pilot-flight 1.6a (model 127, format 77), an entry of its own written only for a propulsion
            // with one: its values in EscFieldsLogged's order. A log without it flew the unprotected ESC of models to 126 (PropulsionSpec.Esc null).
            if (Propulsion != null && Propulsion.Esc != null)
                Entry(w, TagEsc, e =>
                {
                    EscFirmware f = Propulsion.Esc;
                    e.Write(f.StartLimit);
                    e.Write(f.RunSlope);
                    e.Write(f.InitialNumerator);
                    e.Write(f.InitialSlope);
                    e.Write(f.StartRamp);
                    e.Write(f.StartupCommutations);
                    e.Write(f.InitialCommutations);
                    e.Write(f.StartupTimeout);
                    e.Write(f.InitialTimeout);
                    e.Write(f.RunTimeout);
                    e.Write(f.MinimumErpm);
                    e.Write(f.FailedStarts);
                    e.Write(f.CountsLostRuns);
                    e.Write(f.RestartPause);
                    e.Write(f.ArmPause);
                });
            // The ESCs' clock since w27-pilot-flight 1.9e (model 129, format 78), an entry of its own: the firmware's values for it, for a
            // propulsion with one, and the magnets' clocking's bound, for motors that draw it (their draws, motor.pole_clocking, are in the
            // randomness entry). A log without it flew model 127's ESC (EscFirmware.PeriodRegister off) and drew no clocking.
            if (Propulsion?.Esc != null || Asymmetry != null && Asymmetry.PoleClockingBound > 0)
                Entry(w, TagEscTiming, e =>
                {
                    EscFirmware f = Propulsion?.Esc;
                    e.Write(f != null);
                    if (f != null)
                    {
                        e.Write(f.PeriodRegister);
                        e.Write(f.ScanShare);
                        e.Write(f.TimeoutStep);
                        e.Write(f.TimeoutLongest);
                        e.Write(f.StartupShift);
                        e.Write(f.StopClear);
                    }
                    e.Write(Asymmetry == null ? 0 : Asymmetry.PoleClockingBound);
                });
            // A start that lifts its limit at the startup's end, or adds to the command after a failed one, since w27-pilot-flight 1.10f (no
            // format change), an entry of its own written only for a firmware that does either (Bluejay 0.19.2). A log without it flew a
            // firmware that does neither.
            if (Propulsion?.Esc != null && (Propulsion.Esc.StartLifted || Propulsion.Esc.StallBoost != 0))
                Entry(w, TagEscStart, e =>
                {
                    e.Write(Propulsion.Esc.StartLifted);
                    e.Write(Propulsion.Esc.StallBoost);
                });
            // The parts' stems' cache holds every stem its parts can meet since r2-step-speed 2.56 (model 134), an entry of its own (no
            // format change). A log without it flew model 133's cache.
            Entry(w, TagStemsHeld, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.StemsHeld);
            });
            // A flight begun flying since w27-pilot-flight 1.10 (model 130), an entry of its own written only for one (no format
            // change, and a flight begun at rest keeps its header's bytes but the model number): the throttle stick it had held,
            // then its I terms (roll, pitch, yaw; PID units). A log without it began at rest.
            if (StartFlying)
                Entry(w, TagFlying, e =>
                {
                    e.Write(StartThrottle);
                    e.Write(StartTerms.Roll);
                    e.Write(StartTerms.Pitch);
                    e.Write(StartTerms.Yaw);
                });
            // The groove a turning rotor carves in soil since w27-pilot-flight 1.6d (model 131, format 79), an entry of its own: the
            // switch and its strength's spread (soil.cohesion's draws are in the step records). A log without it flew the carve of the
            // whole segment every pass.
            Entry(w, TagGroove, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.Groove);
                e.Write(Contacts.SoilCohesionSigma);
                e.Write(Contacts.SoilCohesionBound);
            });
            // The dirt in a motor's gap is dry soil's dust and rubs by the spin since w27-pilot-flight 1.11a (model 132), an entry of its own
            // (no format change): the switch and the dust's shares. A log without it flew model 128's dirt.
            Entry(w, TagGapDust, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.GapDust);
                e.Write(Contacts.DustShare);
                e.Write(Contacts.VentPassage);
                e.Write(Contacts.MouthShare);
            });
            // A strike's load bends its blade only as far as its time allows, at that rate's strength, since w27-pilot-flight 1.9a (model
            // 133), an entry of its own (no format change): the switch, the blade's Poisson's ratio, the strengths' gain a decade of
            // strain rate and their cap. A log without it flew every load steady to the root.
            Entry(w, TagStrikeReach, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.StrikeReach);
                e.Write(Contacts.BladePoisson);
                e.Write(Contacts.RateSlope);
                e.Write(Contacts.RateCap);
            });
            // What a hard face past a blade's tip does to it and gives the drone since w27-pilot-flight 1.9c, an entry of its own (no format
            // change): the lever's switch, the wall's, and the growth that folds a blade. A log without it flew model 135's strikes.
            Entry(w, TagWall, e =>
            {
                e.Write(Contacts != null);
                if (Contacts == null) return;
                e.Write(Contacts.StrikeLever);
                e.Write(Contacts.WallFold);
                e.Write(Contacts.FoldGrowth);
            });
            // A blade's pass is a blow on the hub since w27-pilot-flight 1.10c, an entry of its own (no format change): the switch; the
            // law's numbers are the motors' internals and the blade's sheet, recorded above. A log without it flew model 136's loads.
            Entry(w, TagShaftBlow, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.ShaftBlow);
            });
            // The blade sheet is the prop as measured since w27-pilot-flight 1.9h-1 (model 138), an entry of its own (no format change): whether
            // the flapping's angles are the sheet's, and a blade's root mass on the rotors' sheet and on drone.json's. A log without it flew the
            // published pitch's helix, its roots in nobody's mass.
            Entry(w, TagBladeSheet, e =>
            {
                e.Write(Flapping != null && Flapping.SheetAngles);
                e.Write(Propulsion?.Rotor?.Blade.RootMass ?? 0);
                e.Write(Blade?.RootMass ?? 0);
            });
            // A held blade's rotor is free on its shaft since w27-pilot-flight 1.9i, an entry of its own (no format change): the switch. A log
            // without it flew a held blade as a part of the drone.
            Entry(w, TagFreeShaft, e =>
            {
                e.Write(Contacts != null);
                if (Contacts != null) e.Write(Contacts.FreeShaft);
            });
            // The board's accelerometer since angle-mode 1.1 (format 80), an entry of its own written only for a flight with one: its place,
            // its codes per g, whether ANGLE levels to the estimate, and the level error's table and azimuths (its draws, stream imu.level,
            // are in the randomness entry). A log without it flew none.
            if (Accel != null)
                Entry(w, TagAccel, e =>
                {
                    V3(e, Accel.Position);
                    e.Write(Accel.CodesPerG);
                    e.Write(Accel.Estimated);
                    Numbers(e, Accel.LevelError ?? new double[0]);
                    e.Write(Accel.LevelAzimuthLo);
                    e.Write(Accel.LevelAzimuthHi);
                });
            // The host's state as the flight starts (r1-measurements 1.07, format 73), the last entry: machine state only (WriteHost).
            // A header without it (Host null) is a format-72 one's.
            if (Host != null) Entry(w, TagHostState, e => WriteHost(e, Host));
            w.Flush();

            var file = new MemoryStream();
            var p0 = new BinaryWriter(file);
            p0.Write(LogFormat.Magic);
            p0.Write((uint)FormatVersion);
            p0.Write((uint)body.Length);
            p0.Write(body.GetBuffer(), 0, (int)body.Length);
            p0.Flush();
            Length = file.Length;
            return file.ToArray();
        }

        /// <summary>The prologue's length: Magic, the version and the header's length.</summary>
        public const int PrologueSize = 16;

        /// <summary>
        /// Reads the prologue and the header from stream. Throws FlightLogException naming the byte where a cut log
        /// ends, or what is wrong with it.
        /// </summary>
        public static LogHeader Read(Stream stream)
        {
            var prologue = new byte[PrologueSize];
            int got = ReadFully(stream, prologue, PrologueSize);
            if (got < PrologueSize)
                throw new FlightLogException("the log is cut inside its prologue, at byte " + got);
            for (int i = 0; i < LogFormat.Magic.Length; i++)
                if (prologue[i] != LogFormat.Magic[i])
                    throw new FlightLogException("not a flight log (no FPV450LG magic)");
            uint version = BinaryPrimitives.ReadUInt32LittleEndian(prologue.AsSpan(8));
            uint length = BinaryPrimitives.ReadUInt32LittleEndian(prologue.AsSpan(12));
            if (version != LogFormat.Version && version != LogFormat.Format79 && version != LogFormat.Format78 && version != LogFormat.Format77 && version != LogFormat.Format76 && version != LogFormat.Format75 && version != LogFormat.Format74 && version != LogFormat.Format73 && version != LogFormat.Format72
                && version != LogFormat.Format69)
                throw new FlightLogException("the log's format is version " + version + "; this build reads versions " + LogFormat.Format79 + ", " + LogFormat.Format78 + ", " + LogFormat.Format77 + ", " + LogFormat.Format76 + ", " + LogFormat.Format75 + ", " + LogFormat.Format74 + ", "
                    + LogFormat.Format73 + ", " + LogFormat.Format72 + " and " + LogFormat.Format69 + ", and its own " + LogFormat.Version);
            if (length > 64u << 20)
                throw new FlightLogException("the header's length (" + length + " bytes) is not plausible");
            var bytes = new byte[length];
            got = ReadFully(stream, bytes, (int)length);
            if (got < length)
                throw new FlightLogException("the log is cut inside its header, at byte " + (PrologueSize + got)
                    + " of " + (PrologueSize + length));
            var h = new LogHeader { FormatVersion = (int)version, Length = PrologueSize + length };
            try
            {
                h.Parse(new BinaryReader(new MemoryStream(bytes)), length);
            }
            catch (EndOfStreamException)
            {
                throw new FlightLogException("the header is malformed: an entry runs past its end");
            }
            return h;
        }

        void Parse(BinaryReader r, uint length)
        {
            bool sawLayouts = false, sawTables = false, sawStems = false, sawGround = false, sawStemAir = false, sawHanging = false, sawMembers = false, sawPartStems = false, sawFlat = false, sawStorm = false, sawLayerFace = false, sawBearingPull = false, sawPasses = false, sawHotSpot = false, sawGroove = false, sawGapDust = false, sawStrikeReach = false, sawWall = false;
            bool sawStemsHeld = false, sawShaftBlow = false, sawFreeShaft = false;
            Host = null; // a log without the host state entry (format 72 and 69)
            ulong tablesHash = 0;
            while (r.BaseStream.Position < length)
            {
                ushort tag = r.ReadUInt16();
                uint size = r.ReadUInt32();
                long end = r.BaseStream.Position + size;
                if (end > length) throw new FlightLogException("the header is malformed: entry " + tag + " runs past it");
                switch (tag)
                {
                    case TagFlight:
                        ModelVersion = r.ReadInt32();
                        Seed = r.ReadUInt64();
                        break;
                    case TagHost:
                        Build = Text(r);
                        Runtime = Text(r);
                        Isa = Text(r);
                        break;
                    case TagWorld:
                        WorldId = Text(r);
                        WorldHash = r.ReadUInt64();
                        QueryVersion = r.ReadInt32();
                        Surfaces = new NamedId[r.ReadUInt16()];
                        for (int i = 0; i < Surfaces.Length; i++) Surfaces[i] = new NamedId(r.ReadByte(), Text(r));
                        Materials = new NamedId[r.ReadUInt16()];
                        for (int i = 0; i < Materials.Length; i++) Materials[i] = new NamedId(r.ReadUInt16(), Text(r));
                        break;
                    case TagDrone:
                        DroneHash = r.ReadUInt64();
                        DroneName = Text(r);
                        Loadout = new Loadout { Payload = r.ReadDouble(), Legs = r.ReadBoolean(), CoilPaidOut = r.ReadDouble() };
                        break;
                    case TagBody:
                        Parts = new DronePart[r.ReadUInt16()];
                        for (int i = 0; i < Parts.Length; i++)
                        {
                            Parts[i] = new DronePart
                            {
                                Name = Text(r),
                                Kind = (PartKind)r.ReadByte(),
                                Material = Text(r),
                                Mass = r.ReadDouble(),
                                Position = V3(r),
                                Size = V3(r),
                                Diameter = r.ReadDouble(),
                                Length = r.ReadDouble(),
                                Axis = V3(r),
                            };
                        }
                        Body = new MassProperties
                        {
                            Mass = r.ReadDouble(),
                            InverseMass = r.ReadDouble(),
                            CenterOfMass = V3(r),
                            Inertia = S3(r),
                            InverseInertia = S3(r),
                        };
                        break;
                    case TagPropulsion:
                        Propulsion = r.ReadBoolean() ? ReadPropulsion(r) : null;
                        break;
                    case TagStems:
                        sawStems = true;
                        if (r.ReadBoolean())
                        {
                            bool stems = r.ReadBoolean();
                            if (Contacts != null) Contacts.Stems = stems;
                            int coverRows = r.ReadByte();
                            for (int i = 0; i < coverRows; i++)
                            {
                                double dry = r.ReadDouble(), wet = r.ReadDouble();
                                if (Contacts?.Surfaces == null || i >= Contacts.Surfaces.Cover.Length) continue;
                                CoverRow k = Contacts.Surfaces.Cover[i];
                                k.Dry.Diameter = dry;
                                k.Wet.Diameter = wet;
                                Contacts.Surfaces.Cover[i] = k;
                            }
                        }
                        if (r.ReadBoolean())
                        {
                            bool load = r.ReadBoolean();
                            if (Modes != null) Modes.StrikeLoad = load;
                        }
                        break;
                    case TagGround:
                        sawGround = true;
                        if (r.ReadBoolean())
                        {
                            bool reach = r.ReadBoolean();
                            if (Contacts != null) Contacts.AnchorReach = reach;
                            if (r.ReadBoolean())
                            {
                                double sigma = r.ReadDouble(), bound = r.ReadDouble();
                                if (Contacts?.Legs != null)
                                {
                                    Contacts.Legs.StiffnessSigma = sigma;
                                    Contacts.Legs.StiffnessBound = bound;
                                }
                            }
                        }
                        break;
                    case TagStemAir:
                        sawStemAir = true;
                        StemWash = r.ReadBoolean();
                        StemAir = null;
                        if (!r.ReadBoolean()) break;
                        ulong airHash = r.ReadUInt64();
                        var airRows = new TetherRow[r.ReadUInt16()];
                        for (int i = 0; i < airRows.Length; i++)
                        {
                            airRows[i] = new TetherRow { Name = Text(r), Label = r.ReadByte(), Kind = (TetherValueKind)r.ReadByte() };
                            airRows[i].Values = new double[r.ReadUInt16()];
                            for (int k = 0; k < airRows[i].Values.Length; k++) airRows[i].Values[k] = r.ReadDouble();
                        }
                        StemAir = new TetherTable(airRows, airHash);
                        break;
                    case TagHanging:
                        sawHanging = true;
                        if (r.ReadBoolean())
                        {
                            bool depth = r.ReadBoolean();
                            if (Contacts != null) Contacts.HangingDepth = depth;
                        }
                        break;
                    case TagPartStems:
                        sawPartStems = true;
                        if (r.ReadBoolean())
                        {
                            bool partStems = r.ReadBoolean();
                            if (Contacts != null) Contacts.PartStems = partStems;
                        }
                        break;
                    case TagFlat:
                        sawFlat = true;
                        if (r.ReadBoolean())
                        {
                            bool flat = r.ReadBoolean();
                            if (Contacts != null) Contacts.FlatFaces = flat;
                        }
                        break;
                    case TagHostState:
                        Host = ReadHost(r);
                        break;
                    case TagGyro:
                        Gyro = new GyroSpec
                        {
                            AntiAliasHz = r.ReadDouble(),
                            OutputHz = r.ReadDouble(),
                            NoiseDensity = r.ReadDouble(),
                            CodesPerDps = r.ReadDouble(),
                            Chain = r.ReadBoolean(),
                        };
                        break;
                    case TagAccel:
                        Accel = new AccelSpec { Position = V3(r), CodesPerG = r.ReadDouble(), Estimated = r.ReadBoolean(), LevelError = Numbers(r) };
                        if (Accel.LevelError.Length == 0) Accel.LevelError = null;
                        Accel.LevelAzimuthLo = r.ReadDouble();
                        Accel.LevelAzimuthHi = r.ReadDouble();
                        break;
                    case TagStorm:
                        sawStorm = true;
                        RainWithoutStorm = r.ReadBoolean();
                        StormParameters = new NamedValue[r.ReadUInt16()];
                        for (int i = 0; i < StormParameters.Length; i++) StormParameters[i] = new NamedValue(Text(r), r.ReadDouble());
                        StormWithoutBurstStart = StormParameters.Length > 0 && !StartInBurstIn(StormParameters);
                        break;
                    case TagTips:
                        if (r.ReadBoolean())
                        {
                            bool tips = r.ReadBoolean();
                            double tipRadius = r.ReadDouble(), shaft = r.ReadDouble(), zRef = r.ReadDouble(), alpha = r.ReadDouble(), nu = r.ReadDouble();
                            double rs = r.ReadDouble(), nkt = r.ReadDouble(), j = r.ReadDouble(), lo = r.ReadDouble(), hi = r.ReadDouble();
                            int tipRows = r.ReadUInt16();
                            if (Contacts != null)
                            {
                                Contacts.LegTips = tips;
                                Contacts.TipRadius = tipRadius;
                                Contacts.ShaftDiameter = shaft;
                                Contacts.TipReferenceDepth = zRef;
                                Contacts.TipModulusRatio = alpha;
                                Contacts.TipPoisson = nu;
                                Contacts.ShaftFriction = rs;
                                Contacts.ConeFactor = nkt;
                                Contacts.LateralGrowth = j;
                                Contacts.SetDownMin = lo;
                                Contacts.SetDownMax = hi;
                            }
                            for (int i = 0; i < tipRows; i++)
                            {
                                double dry = r.ReadDouble(), wet = r.ReadDouble(), saturated = r.ReadDouble();
                                if (Contacts?.Surfaces == null || i >= Contacts.Surfaces.Surfaces.Length) continue;
                                SurfaceRow row = Contacts.Surfaces.Surfaces[i];
                                row.Dry.TipResistance = dry;
                                row.Wet.TipResistance = wet;
                                row.Saturated.TipResistance = saturated;
                                Contacts.Surfaces.Surfaces[i] = row;
                            }
                            if (r.ReadBoolean())
                            {
                                var play = new LegBound { Value = r.ReadDouble(), Min = r.ReadDouble(), Max = r.ReadDouble() };
                                if (Contacts?.Legs != null) Contacts.Legs.Play = play;
                            }
                        }
                        break;
                    case TagPasses:
                        sawPasses = true;
                        ContactsInOnePass = r.ReadBoolean();
                        break;
                    case TagFlying:
                        StartFlying = true;
                        StartThrottle = r.ReadDouble();
                        StartTerms = new Axes3 { Roll = r.ReadDouble(), Pitch = r.ReadDouble(), Yaw = r.ReadDouble() };
                        break;
                    case TagEsc:
                        if (Propulsion == null) throw new FlightLogException("the header's ESC entry comes without its propulsion");
                        Propulsion.Esc = new EscFirmware
                        {
                            StartLimit = r.ReadInt32(), RunSlope = r.ReadInt32(), InitialNumerator = r.ReadInt32(), InitialSlope = r.ReadInt32(),
                            StartRamp = r.ReadInt32(), StartupCommutations = r.ReadInt32(), InitialCommutations = r.ReadInt32(),
                            StartupTimeout = r.ReadDouble(), InitialTimeout = r.ReadDouble(), RunTimeout = r.ReadDouble(),
                            MinimumErpm = r.ReadDouble(), FailedStarts = r.ReadInt32(), CountsLostRuns = r.ReadBoolean(), RestartPause = r.ReadDouble(), ArmPause = r.ReadDouble(),
                        };
                        break;
                    case TagEscTiming:
                        if (r.ReadBoolean())
                        {
                            EscFirmware f = Propulsion?.Esc ?? throw new FlightLogException("the header's ESC timing entry comes without its ESC entry");
                            f.PeriodRegister = r.ReadBoolean();
                            f.ScanShare = r.ReadDouble();
                            f.TimeoutStep = r.ReadDouble();
                            f.TimeoutLongest = r.ReadDouble();
                            f.StartupShift = r.ReadInt32();
                            f.StopClear = r.ReadDouble();
                        }
                        double clocking = r.ReadDouble();
                        if (Asymmetry != null) Asymmetry.PoleClockingBound = clocking;
                        break;
                    case TagEscStart:
                    {
                        EscFirmware f = Propulsion?.Esc ?? throw new FlightLogException("the header's ESC start entry comes without its ESC entry");
                        f.StartLifted = r.ReadBoolean();
                        f.StallBoost = r.ReadInt32();
                        break;
                    }
                    case TagLayerFace:
                        sawLayerFace = true;
                        if (r.ReadBoolean())
                        {
                            bool layerFace = r.ReadBoolean();
                            if (Contacts != null) Contacts.LayerFace = layerFace;
                        }
                        break;
                    case TagStemsHeld:
                        sawStemsHeld = true;
                        if (r.ReadBoolean())
                        {
                            bool stemsHeld = r.ReadBoolean();
                            if (Contacts != null) Contacts.StemsHeld = stemsHeld;
                        }
                        break;
                    case TagAir:
                        // The air's three settings; the state written after them (for a reader without this code) is derived again.
                        Air = new AirSpec { Temperature = r.ReadDouble(), Elevation = r.ReadDouble(), Humidity = r.ReadDouble() };
                        break;
                    case TagBattery:
                        StartPackTemperature = r.ReadDouble();
                        for (int k = 0; k < 2; k++)
                        {
                            var c = new CellSpec { ReferenceTemperature = r.ReadDouble(), Soc = Numbers(r), Ocv = Numbers(r), R0 = Numbers(r), R1 = Numbers(r),
                                R2 = Numbers(r), C1 = r.ReadDouble(), C2 = r.ReadDouble(), TemperatureLaw = Numbers(r), Entropy = Numbers(r) };
                            c.CellMass = r.ReadDouble();
                            c.SpecificHeat = r.ReadDouble();
                            c.Surface = r.ReadDouble();
                            c.Width = r.ReadDouble();
                            c.WashShare = r.ReadDouble();
                            c.WashSpeedRatio = r.ReadDouble();
                            c.Emissivity = r.ReadDouble();
                            c.WrapResistance = r.ReadDouble();
                            if (Propulsion == null) throw new FlightLogException("the header's battery entry comes without its propulsion");
                            Propulsion.Packs[k].Cell = c;
                        }
                        break;
                    case TagBearingPull:
                        sawBearingPull = true;
                        if (r.ReadBoolean())
                        {
                            bool pull = r.ReadBoolean();
                            double slope = r.ReadDouble(), minimum = r.ReadDouble(), tail = r.ReadDouble();
                            if (Contacts != null)
                            {
                                Contacts.BearingPull = pull;
                                Contacts.BearingLifeSlope = slope;
                                Contacts.BearingLifeMinimum = minimum;
                                Contacts.BearingLifeTail = tail;
                            }
                        }
                        break;
                    case TagGroove:
                        sawGroove = true;
                        if (r.ReadBoolean())
                        {
                            bool groove = r.ReadBoolean();
                            double sigma = r.ReadDouble(), bound = r.ReadDouble();
                            if (Contacts != null)
                            {
                                Contacts.Groove = groove;
                                Contacts.SoilCohesionSigma = sigma;
                                Contacts.SoilCohesionBound = bound;
                            }
                        }
                        break;
                    case TagBladeSheet:
                        bool sheetAngles = r.ReadBoolean();
                        double rotorRoot = r.ReadDouble(), root = r.ReadDouble();
                        if (Flapping != null) Flapping.SheetAngles = sheetAngles;
                        if (Propulsion?.Rotor != null) Propulsion.Rotor.Blade.RootMass = rotorRoot;
                        if (Blade != null) Blade.RootMass = root;
                        break;
                    case TagStrikeReach:
                        sawStrikeReach = true;
                        if (r.ReadBoolean())
                        {
                            bool strikeReach = r.ReadBoolean();
                            double poisson = r.ReadDouble(), slope = r.ReadDouble(), cap = r.ReadDouble();
                            if (Contacts != null)
                            {
                                Contacts.StrikeReach = strikeReach;
                                Contacts.BladePoisson = poisson;
                                Contacts.RateSlope = slope;
                                Contacts.RateCap = cap;
                            }
                        }
                        break;
                    case TagWall:
                        sawWall = true;
                        if (r.ReadBoolean())
                        {
                            bool strikeLever = r.ReadBoolean(), wallFold = r.ReadBoolean();
                            double foldGrowth = r.ReadDouble();
                            if (Contacts != null)
                            {
                                Contacts.StrikeLever = strikeLever;
                                Contacts.WallFold = wallFold;
                                Contacts.FoldGrowth = foldGrowth;
                            }
                        }
                        break;
                    case TagShaftBlow:
                        sawShaftBlow = true;
                        if (r.ReadBoolean())
                        {
                            bool blow = r.ReadBoolean();
                            if (Contacts != null) Contacts.ShaftBlow = blow;
                        }
                        break;
                    case TagFreeShaft:
                        sawFreeShaft = true;
                        if (r.ReadBoolean())
                        {
                            bool free = r.ReadBoolean();
                            if (Contacts != null) Contacts.FreeShaft = free;
                        }
                        break;
                    case TagHotSpot:
                        sawHotSpot = true;
                        if (r.ReadBoolean())
                        {
                            bool hotSpot = r.ReadBoolean();
                            double least = r.ReadDouble(), most = r.ReadDouble();
                            if (Contacts != null)
                            {
                                Contacts.HotSpotShort = hotSpot;
                                Contacts.WindingHotSpotMin = least;
                                Contacts.WindingHotSpotMax = most;
                            }
                        }
                        break;
                    case TagGapDust:
                        sawGapDust = true;
                        if (r.ReadBoolean())
                        {
                            bool dust = r.ReadBoolean();
                            double dustShare = r.ReadDouble(), vents = r.ReadDouble(), mouth = r.ReadDouble();
                            if (Contacts != null)
                            {
                                Contacts.GapDust = dust;
                                Contacts.DustShare = dustShare;
                                Contacts.VentPassage = vents;
                                Contacts.MouthShare = mouth;
                            }
                        }
                        break;
                    case TagSocketFriction:
                        if (r.ReadBoolean())
                        {
                            var kinetic = new LegBound { Value = r.ReadDouble(), Min = r.ReadDouble(), Max = r.ReadDouble() };
                            if (Contacts?.Legs != null) Contacts.Legs.FrictionKinetic = kinetic;
                        }
                        break;
                    case TagSockets:
                        if (r.ReadBoolean())
                            for (int k = 0; k < 4; k++)
                            {
                                Double3 box = V3(r), axis = V3(r);
                                if (Contacts?.Legs == null) continue;
                                Contacts.Legs.SocketSize[k] = box;
                                Contacts.Legs.SocketAxis[k] = axis;
                            }
                        break;
                    case TagMembers:
                        sawMembers = true;
                        if (r.ReadBoolean())
                        {
                            bool rollOff = r.ReadBoolean(), byDepth = r.ReadBoolean(), clamped = r.ReadBoolean();
                            if (Contacts != null)
                            {
                                Contacts.RollOff = rollOff;
                                Contacts.SupportByDepth = byDepth;
                                Contacts.ClampedTube = clamped;
                            }
                        }
                        break;
                    case TagHull:
                        if (r.ReadBoolean())
                        {
                            double area = r.ReadDouble();
                            Double3 hullSize = V3(r);
                            Sym3 added = S3(r);
                            bool potential = r.ReadBoolean(), on = r.ReadBoolean();
                            int curves = r.ReadUInt16();
                            double[] ratios = curves > 0 ? new double[curves] : null;
                            double[][] angles = curves > 0 ? new double[curves][] : null, moments = curves > 0 ? new double[curves][] : null;
                            for (int i = 0; i < curves; i++)
                            {
                                ratios[i] = r.ReadDouble();
                                int points = r.ReadUInt16();
                                angles[i] = new double[points];
                                moments[i] = new double[points];
                                for (int k = 0; k < points; k++)
                                {
                                    angles[i][k] = r.ReadDouble();
                                    moments[i][k] = r.ReadDouble();
                                }
                            }
                            if (Aero != null)
                            {
                                Aero.HullFrontalArea = area;
                                Aero.HullSize = hullSize;
                                Aero.HullAddedVolume = added;
                                Aero.HullPotential = potential;
                                Aero.HullOn = on;
                                Aero.HullRatios = ratios;
                                Aero.HullAngles = angles;
                                Aero.HullMoments = moments;
                            }
                        }
                        break;
                    case TagCrown:
                    {
                        int crownRows = r.ReadUInt16();
                        for (int i = 0; i < crownRows; i++)
                        {
                            if (!r.ReadBoolean()) continue;
                            var k = new CrownRow
                            {
                                TwigLength = r.ReadDouble(), TwigDiameter = r.ReadDouble(), TwigFreeLength = r.ReadDouble(), TwigRupture = r.ReadDouble(),
                                TwigModulus = r.ReadDouble(), LeafMassPerArea = r.ReadDouble(), LeafDryMatter = r.ReadDouble(), LeafWork = r.ReadDouble(),
                                LeafCriticalSpeed = r.ReadDouble(), LeafCell = r.ReadDouble(),
                            };
                            k.Variants = new string[r.ReadUInt16()];
                            k.LeafAreaDensity = new double[k.Variants.Length];
                            for (int j = 0; j < k.Variants.Length; j++)
                            {
                                k.Variants[j] = Text(r);
                                k.LeafAreaDensity[j] = r.ReadDouble();
                            }
                            if (Contacts?.Materials != null && i < Contacts.Materials.Length) Contacts.Materials[i].Crown = k;
                        }
                        break;
                    }
                    case TagDroneInternals:
                        tablesHash = r.ReadUInt64();
                        sawTables = true;
                        Blade = r.ReadBoolean() ? ReadBlade(r) : null;
                        Internals = ReadInternals(r);
                        break;
                    case TagAero:
                        Aero = r.ReadBoolean()
                            ? new AeroSpec
                            {
                                AirDensity = r.ReadDouble(), BodyArea = V3(r), BodyCenterOfPressure = V3(r), DragCoefficient = r.ReadDouble(),
                                CoilPart = r.ReadInt32(),
                            }
                            : null;
                        break;
                    case TagWind:
                        WindModel = Text(r);
                        Wind = new WindSetup
                        {
                            Level = (WindLevel)r.ReadByte(), SteadySpeed = r.ReadDouble(), SteadyFromDeg = r.ReadDouble(),
                            SteadyOnsetSeconds = r.ReadDouble(), StartSecond = r.ReadInt32(),
                        };
                        WindParameters = new NamedValue[r.ReadUInt16()];
                        for (int i = 0; i < WindParameters.Length; i++) WindParameters[i] = new NamedValue(Text(r), r.ReadDouble());
                        Wind.OneScale = Wind.Level != WindLevel.Still && Wind.Level != WindLevel.Steady && !HeightScaledIn(WindParameters);
                        Wind.Gaussian = Wind.Level != WindLevel.Still && Wind.Level != WindLevel.Steady && !Wind.OneScale && !IntermittentIn(WindParameters);
                        if (r.ReadBoolean())
                        {
                            int wakeVersion = r.ReadInt32();
                            if (wakeVersion < 1 || wakeVersion > WakeGrid.Version)
                                throw new FlightLogException("the log's wake grid is version " + wakeVersion + "; this build's are 1 to " + WakeGrid.Version);
                            Wind.Wakes = new WakeLayout { OriginX = r.ReadDouble(), OriginZ = r.ReadDouble(), NX = r.ReadInt32(), NZ = r.ReadInt32(), Version = wakeVersion };
                            Wind.Wakes.Volumes = new WindVolume[r.ReadInt32()];
                            for (int i = 0; i < Wind.Wakes.Volumes.Length; i++)
                                Wind.Wakes.Volumes[i] = new WindVolume
                                {
                                    Kind = (WindVolumeKind)r.ReadByte(), X = r.ReadDouble(), Z = r.ReadDouble(), BaseM = r.ReadDouble(),
                                    TopM = r.ReadDouble(), HalfX = r.ReadDouble(), HalfZ = r.ReadDouble(), Radius = r.ReadDouble(),
                                    Yaw = r.ReadDouble(), Porosity = r.ReadDouble(),
                                };
                        }
                        if (r.ReadBoolean())
                            Wind.Front = new GustFront
                            {
                                Start = V3(r), Normal = V3(r), Delta = V3(r), Speed = r.ReadDouble(), Width = r.ReadDouble(), Uniform = r.ReadBoolean(),
                            };
                        int strips = r.ReadUInt16();
                        if (strips > 0)
                        {
                            Wind.Canopies = new CanopyStrip[strips];
                            for (int i = 0; i < strips; i++)
                                Wind.Canopies[i] = new CanopyStrip
                                {
                                    CentreX = r.ReadDouble(), CentreZ = r.ReadDouble(), AxisDeg = r.ReadDouble(), Length = r.ReadDouble(),
                                    Width = r.ReadDouble(), Height = r.ReadDouble(), FrontalAreaIndex = r.ReadDouble(),
                                };
                        }
                        int cuts = r.ReadUInt16();
                        if (cuts > 0)
                        {
                            Wind.Cuts = new CutSpec[cuts];
                            for (int i = 0; i < cuts; i++)
                            {
                                var c = new CutSpec
                                {
                                    Covered = r.ReadBoolean(), Width = r.ReadDouble(), Depth = r.ReadDouble(), EndFirst = r.ReadDouble(),
                                    EndLast = r.ReadDouble(),
                                };
                                int points = r.ReadInt32();
                                if (points < 2 || points > 4096) throw new FlightLogException("the header's cut " + i + " has " + points + " centre-line points");
                                c.CentreLine = new Double3[points];
                                for (int k = 0; k < points; k++) c.CentreLine[k] = V3(r);
                                Wind.Cuts[i] = c;
                            }
                        }
                        break;
                    case TagContacts:
                        Contacts = r.ReadBoolean() ? ReadContacts(r) : null;
                        if (Contacts != null)
                        {
                            Contacts.BladeRestSoil = r.BaseStream.Position < end && r.ReadBoolean();
                            Contacts.StoneLaw = r.BaseStream.Position < end && r.ReadBoolean();
                            Contacts.BladeEntry = r.BaseStream.Position < end && r.ReadBoolean();
                            Contacts.GrooveEnds = r.BaseStream.Position < end && r.ReadBoolean();
                            Contacts.FaceLatch = r.BaseStream.Position < end && r.ReadBoolean();
                            Contacts.ExitDepth = r.BaseStream.Position < end && r.ReadBoolean();
                            Contacts.PieceRelease = r.BaseStream.Position < end && r.ReadBoolean();
                        }
                        break;
                    case TagRain:
                        Rain = (RainLevel)r.ReadByte();
                        RainParameters = new NamedValue[r.ReadUInt16()];
                        for (int i = 0; i < RainParameters.Length; i++) RainParameters[i] = new NamedValue(Text(r), r.ReadDouble());
                        CameraPosition = V3(r);
                        break;
                    case TagAsymmetry:
                        Asymmetry = r.ReadBoolean()
                            ? new MotorAsymmetry
                            {
                                KvBound = r.ReadDouble(), KvSigma = r.ReadDouble(), EscLagBound = r.ReadDouble(), BalanceGrade = r.ReadDouble(),
                                PropMass = r.ReadDouble(), ServiceRpm = r.ReadDouble(), ResistanceBound = r.ReadDouble(),
                                ResistanceSigma = r.ReadDouble(), FrictionBound = r.ReadDouble(), FrictionSigma = r.ReadDouble(),
                                InertiaBound = r.ReadDouble(), InertiaSigma = r.ReadDouble(), BladePitchBound = r.ReadDouble(),
                                Blades = r.ReadInt32(),
                            }
                            : null;
                        break;
                    case TagPlacement:
                        if (!r.ReadBoolean())
                        {
                            Placement = null;
                            break;
                        }
                        Placement = new BuildTolerance
                        {
                            BottleAcross = r.ReadDouble(), BottleAlong = r.ReadDouble(), PackAlong = r.ReadDouble(), PackOut = r.ReadDouble(),
                            CoilAcross = r.ReadDouble(), CoilAlong = r.ReadDouble(), WiringMass = r.ReadDouble(), WiringAcross = r.ReadDouble(),
                            BottlePart = r.ReadInt32(), CoilPart = r.ReadInt32(), WiringPart = r.ReadInt32(),
                        };
                        Placement.PackParts = new int[r.ReadUInt16()];
                        for (int k = 0; k < Placement.PackParts.Length; k++) Placement.PackParts[k] = r.ReadInt32();
                        Placement.CoilHousingPart = r.ReadInt32();
                        break;
                    case TagVortexRing:
                        VortexRing = r.ReadBoolean()
                            ? new VortexRingSpec
                            {
                                EntryRate = r.ReadDouble(), ExitRate = r.ReadDouble(), PeakRate = r.ReadDouble(), EndRate = r.ReadDouble(),
                                EntryInflow = r.ReadDouble(), PeakInflow = r.ReadDouble(), EscapeInPlane = r.ReadDouble(), InflowLag = r.ReadDouble(),
                                FluctuationSigma = r.ReadDouble(), FluctuationBound = r.ReadDouble(), FluctuationFrequency = r.ReadDouble(),
                                AirDensity = r.ReadDouble(), FixedInducedVelocity = r.ReadDouble(),
                            }
                            : null;
                        break;
                    case TagGroundEffect:
                        GroundEffect = r.ReadBoolean()
                            ? new GroundEffectSpec
                            {
                                Reach = r.ReadDouble(), LowestHeight = r.ReadDouble(), CeilingAlpha = r.ReadDouble(),
                                RecirculationOnset = r.ReadDouble(), RecirculationSigma = r.ReadDouble(),
                                RecirculationReference = r.ReadDouble(), RecirculationBound = r.ReadDouble(),
                                RecirculationLoop = r.ReadDouble(), AirDensity = r.ReadDouble(),
                            }
                            : null;
                        break;
                    case TagRotorWake:
                        RotorWake = r.ReadBoolean()
                            ? new RotorWakeSpec
                            {
                                ThrustSigma = r.ReadDouble(), CornerFrequency = r.ReadDouble(), Bound = r.ReadDouble(),
                                AirDensity = r.ReadDouble(),
                            }
                            : null;
                        break;
                    case TagFlapping:
                        if (!r.ReadBoolean())
                        {
                            Flapping = null;
                            break;
                        }
                        Flapping = new RotorFlappingSpec
                        {
                            LiftSlope = r.ReadDouble(), ZeroLiftAngle = r.ReadDouble(), BendingFrequency = r.ReadDouble(),
                            Southwell = r.ReadDouble(), SkewGain = r.ReadDouble(), Radius = r.ReadDouble(),
                            BladeInertia = r.ReadDouble(), AirDensity = r.ReadDouble(), Blades = r.ReadInt32(),
                        };
                        int stations = r.ReadUInt16();
                        Flapping.Stations = new double[stations];
                        Flapping.Chords = new double[stations];
                        Flapping.Angles = new double[stations];
                        for (int i = 0; i < stations; i++)
                        {
                            Flapping.Stations[i] = r.ReadDouble();
                            Flapping.Chords[i] = r.ReadDouble();
                            Flapping.Angles[i] = r.ReadDouble();
                        }
                        Flapping.EdgewiseThrust = r.ReadBoolean();
                        Flapping.ProfileDrag = r.ReadDouble();
                        break;
                    case TagInterference:
                        if (!r.ReadBoolean())
                        {
                            Interference = null;
                            break;
                        }
                        Interference = new RotorInterferenceSpec
                        {
                            Radius = r.ReadDouble(), AirDensity = r.ReadDouble(), SkewStep = r.ReadDouble(), OffsetStep = r.ReadDouble(),
                            TransportOnset = r.ReadDouble(), TransportWhole = r.ReadDouble(), FluctuationSigma = r.ReadDouble(), FluctuationBound = r.ReadDouble(), FluctuationScale = r.ReadDouble(),
                            SkewNodes = r.ReadInt32(),
                        };
                        int wakeStations = r.ReadUInt16();
                        Interference.Stations = new double[wakeStations];
                        Interference.Chords = new double[wakeStations];
                        for (int i = 0; i < wakeStations; i++)
                        {
                            Interference.Stations[i] = r.ReadDouble();
                            Interference.Chords[i] = r.ReadDouble();
                        }
                        break;
                    case TagModes:
                        if (!r.ReadBoolean())
                        {
                            Modes = null;
                            break;
                        }
                        Modes = new AirframeModesSpec
                        {
                            ArmModulus = r.ReadDouble(), ArmWidth = r.ReadDouble(), ArmThickness = r.ReadDouble(), ArmLength = r.ReadDouble(),
                            ArmTipShare = r.ReadDouble(), ArmDamping = r.ReadDouble(), MountStiffness = r.ReadDouble(),
                            MountDamping = r.ReadDouble(), Camera = new Double3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble()),
                            TipMass = new[] { r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble() },
                            PayloadPart = r.ReadInt32(), CoilPart = r.ReadInt32(), CoilHousingPart = r.ReadInt32(),
                            ArmInPlane = r.ReadBoolean(), ArmShearModulus = r.ReadDouble(), ArmFlexuralStrength = r.ReadDouble(),
                            ArmShearStrength = r.ReadDouble(),
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            Modes.HubHeight[i] = r.ReadDouble();
                            Modes.TwistMoment[i] = r.ReadDouble();
                            Modes.TwistInertia[i] = r.ReadDouble();
                        }
                        break;
                    case TagTether:
                        if (!r.ReadBoolean())
                        {
                            Tether = null;
                            break;
                        }
                        ulong tetherHash = r.ReadUInt64();
                        var rows = new TetherRow[r.ReadUInt16()];
                        for (int i = 0; i < rows.Length; i++)
                        {
                            rows[i] = new TetherRow { Name = Text(r), Label = r.ReadByte(), Kind = (TetherValueKind)r.ReadByte() };
                            rows[i].Values = new double[r.ReadUInt16()];
                            for (int k = 0; k < rows[i].Values.Length; k++) rows[i].Values[k] = r.ReadDouble();
                        }
                        Tether = new TetherTable(rows, tetherHash);
                        TetherCoilPart = r.ReadInt32();
                        TetherSpoolMass = r.ReadDouble();
                        TetherTwoWay = r.ReadBoolean();
                        TetherDesign4Air = r.ReadBoolean();
                        TetherWithoutContacts = r.ReadBoolean();
                        TetherWithoutCuts = r.ReadBoolean();
                        TetherOneStrength = r.ReadBoolean();
                        TetherFountainThroughBody = r.ReadBoolean();
                        TetherZeroForceHold = r.ReadBoolean();
                        TetherLinearStep = r.ReadBoolean();
                        TetherSlidingTrail = r.ReadBoolean();
                        TetherBeforeDesign18 = r.ReadBoolean();
                        TetherWakeReach4R = r.ReadBoolean();
                        TetherAirlessTrail = r.ReadBoolean();
                        TetherLayout = null;
                        if (r.ReadBoolean())
                        {
                            TetherLayout = new Double3[r.ReadUInt16()];
                            for (int i = 0; i < TetherLayout.Length; i++)
                                TetherLayout[i] = new Double3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
                        }
                        // Before p7d-tether design 21 (model 100 and older) a slot held its node alone.
                        TetherBeforeDesign21 = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before p7d-tether design 23 (model 103 and older) an unconverged step kept its last solve.
                        TetherBeforeDesign23 = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before p7d-tether design 24 (model 105 and older) a full chain refused a contact node and a lift.
                        TetherFullChainRefuses = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before design 24's R1 (model 105 and older) a node on a face read the free air over the terrain.
                        TetherFreeAirOnFaces = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before design 24's C1 (model 105 and older) a capstan slot held the line along it without a press.
                        TetherHoldWithoutPress = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before design 25 (model 107 and older) the hole's edge met the section's drawn strength alone.
                        TetherEdgeIntact = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before design 26 (model 107 and older) a liftoff cut the line by its own mechanics alone.
                        TetherLiftoffPhysical = r.BaseStream.Position >= end || r.ReadBoolean();
                        // Before design 27 (model 120 and older) the launch laid the line through world shapes and the wear in place
                        // read the unworn Hertz pressure.
                        TetherBeforeDesign27 = r.BaseStream.Position >= end || r.ReadBoolean();
                        break;
                    case TagRuntimeObjects:
                        RuntimeObjects = new RuntimeObject[r.ReadUInt16()];
                        RuntimeIds = new int[RuntimeObjects.Length];
                        for (int i = 0; i < RuntimeObjects.Length; i++)
                        {
                            RuntimeIds[i] = r.ReadInt32();
                            string name = Text(r);
                            var shapes = new ShapeGeometry[r.ReadUInt16()];
                            for (int k = 0; k < shapes.Length; k++)
                            {
                                shapes[k] = new ShapeGeometry
                                {
                                    Kind = (ShapeKind)r.ReadByte(), Center = V3(r), AxisX = V3(r), AxisY = V3(r), AxisZ = V3(r), HalfExtents = V3(r),
                                    Radius = r.ReadDouble(), HalfLength = r.ReadDouble(), Material = r.ReadUInt16(), Surface = r.ReadByte(),
                                    SpanA = V3(r), SpanB = V3(r), Sag = r.ReadDouble(),
                                };
                            }
                            RuntimeObjects[i] = new RuntimeObject(name, shapes);
                        }
                        break;
                    case TagSettings:
                        Settings = new SettingValue[r.ReadUInt16()];
                        for (int i = 0; i < Settings.Length; i++) Settings[i] = new SettingValue(Text(r), r.ReadByte(), r.ReadInt64());
                        break;
                    case TagRandomness:
                        Streams = new string[r.ReadUInt16()];
                        for (int i = 0; i < Streams.Length; i++) Streams[i] = Text(r);
                        Draws = new ParameterDraw[r.ReadUInt16()];
                        for (int i = 0; i < Draws.Length; i++)
                            Draws[i] = new ParameterDraw(Text(r), Text(r), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadUInt64());
                        break;
                    case TagLens:
                        Lens = ReadLens(r);
                        break;
                    case TagStart:
                        StartPosition = V3(r);
                        StartAttitude = new Quat(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
                        StartVelocity = V3(r);
                        StartBodyRate = V3(r);
                        StartPackCharge = r.ReadDouble();
                        GyroRange = r.ReadDouble();
                        break;
                    case TagLayouts:
                        sawLayouts = true;
                        for (int k = 0; k < 3; k++)
                        {
                            ushort kind = r.ReadUInt16();
                            LogField[] fields = Layout(r);
                            if (kind == LogFormat.StepBlock) StepFields = fields;
                            else if (kind == LogFormat.EventBlock) EventFields = fields;
                            else if (kind == LogFormat.EndBlock) EndFields = fields;
                        }
                        break;
                    case TagInput:
                        Input = (InputSource)r.ReadByte();
                        InputDevice = Text(r);
                        int binUs = r.ReadInt32();
                        int bins = r.ReadUInt16();
                        if (binUs != 0)
                        {
                            var intervals = new ReportIntervals(binUs, bins);
                            for (int i = 0; i < bins; i++) intervals.Counts[i] = r.ReadInt64();
                            intervals.Count = r.ReadInt64();
                            intervals.SumUs = r.ReadInt64();
                            intervals.MinUs = r.ReadInt64();
                            intervals.MaxUs = r.ReadInt64();
                            InputIntervals = intervals;
                        }
                        if (r.BaseStream.Position >= end) break; // 1.1's entry
                        StartHostUs = r.ReadInt64();
                        if (!r.ReadBoolean()) break;
                        InputLatency = new InputLatency { Steps = r.ReadInt64(), FirstStep = Spread(r), Motor = Spread(r) };
                        break;
                    default:
                        Unknown.Add("header entry " + tag + " (" + size + " bytes)");
                        break;
                }
                if (r.BaseStream.Position > end) throw new FlightLogException("the header is malformed: entry " + tag + " overran");
                r.BaseStream.Position = end;
            }
            if (!sawLayouts) throw new FlightLogException("the header has no record layouts");
            if (!sawStems)
            {
                // Before w9-village-physics 2.2 no flight met stems or loaded an arm at its tip from a strike.
                if (Contacts != null) Contacts.Stems = false;
                if (Modes != null) Modes.StrikeLoad = false;
            }
            if (!sawStemAir)
            {
                // Before w9-village-physics 2.13 the stems flew 2.12's column.
                StemWash = false;
                StemAir = null;
            }
            if (!sawGround && Contacts != null)
            {
                // Before w9-village-physics 2.9: the reach flew from model 86 (unlogged), and no leg drew its stiffness.
                Contacts.AnchorReach = ModelVersion >= 86;
                if (Contacts.Legs != null) Contacts.Legs.StiffnessSigma = Contacts.Legs.StiffnessBound = 0;
            }
            // Before w9-village-physics 2.6b a hanging half lay where model 98's give put it.
            if (!sawHanging && Contacts != null) Contacts.HangingDepth = false;
            // Before w9-village-physics 2.6d a latched pair kept its tangent plane on a round member, a support touching through a
            // hanging half's give carried a skid's touch, and a tube met a touch in its clamp's jaws on its own spring.
            if (!sawMembers && Contacts != null)
            {
                Contacts.RollOff = false;
                Contacts.SupportByDepth = false;
                Contacts.ClampedTube = false;
            }
            // Before w16-plants-in-the-air 1.5 the parts skimmed the stems and a crown's leaves with no force.
            if (!sawPartStems && Contacts != null) Contacts.PartStems = false;
            // Before w20-hunter-track design 11's addendum no blade met a face inside its root (model 108).
            if (!sawFlat && Contacts != null) Contacts.FlatFaces = false;
            // Before w26-contact-step 1.17 (model 116) a part found inside a layer's piece took the query's nearest face.
            if (!sawLayerFace && Contacts != null) Contacts.LayerFace = false;
            // Before r2-step-speed 2.56 (model 134) the parts' stems' cache could miss a stem its parts met.
            if (!sawStemsHeld && Contacts != null) Contacts.StemsHeld = false;
            // Before w27-pilot-flight 1.7 (model 118) the bearings read the strikes and the contacts alone and never tired.
            if (!sawBearingPull && Contacts != null) Contacts.BearingPull = false;
            // Before w26-contact-step 1.15 (model 123) a step that touched ran the contacts and the rigid body once.
            if (!sawPasses) ContactsInOnePass = true;
            // Before w27-pilot-flight 1.6b (model 125) a coil shorted where the windings' mean passed the wire's class rating.
            if (!sawHotSpot && Contacts != null) Contacts.HotSpotShort = false;
            // Before w27-pilot-flight 1.6d (model 131) a groove was not stored: every pass in soil carved its whole segment.
            if (!sawGroove && Contacts != null) Contacts.Groove = false;
            // Before w27-pilot-flight 1.11a (model 132) every fling's soil packed the motors' gaps and bound them.
            if (!sawGapDust && Contacts != null) Contacts.GapDust = false;
            // Before w27-pilot-flight 1.9a (model 133) a strike's load bent its blade steadily to the root, at the static strength.
            if (!sawStrikeReach && Contacts != null) Contacts.StrikeReach = false;
            // Before w27-pilot-flight 1.9c a hard face's impulse was taken over the meeting's own radius, wherever that lay, and a blade
            // flapped over a face however far that swung it.
            if (!sawWall && Contacts != null) Contacts.StrikeLever = Contacts.WallFold = false;
            // Before w27-pilot-flight 1.10c the shafts and the bearings read a pass's force as if it were held.
            if (!sawShaftBlow && Contacts != null) Contacts.ShaftBlow = false;
            if (!sawFreeShaft && Contacts != null) Contacts.FreeShaft = false;
            // Before w23-storm-and-rain 1.2 (model 110) Severe rain was the rain alone: no storm's wind on the chosen wind.
            if (!sawStorm) RainWithoutStorm = true;
            if (sawTables && tablesHash != DroneHash)
                throw new FlightLogException("the header is malformed: its blade and motor tables are of drone.json 0x"
                    + tablesHash.ToString("X16", CultureInfo.InvariantCulture) + ", its drone of 0x" + DroneHash.ToString("X16", CultureInfo.InvariantCulture));
        }

        // The lens's glass (TagLens), in the order Encode writes it.
        static LensSpec ReadLens(BinaryReader r)
        {
            const double Pi = 3.141592653589793;
            bool coated = r.ReadBoolean();
            double wear = r.ReadDouble(), advancing = r.ReadDouble(), receding = r.ReadDouble();
            var draws = new ParameterDraw[r.ReadUInt16()];
            for (int i = 0; i < draws.Length; i++)
                draws[i] = new ParameterDraw(Text(r), Text(r), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadUInt64());
            if (!(receding > 0 && advancing >= receding && advancing < Pi))
                throw new FlightLogException("the header is malformed: its lens's angles are not water's on a glass");
            return LensSpec.Recorded(coated, wear, advancing, receding, draws);
        }

        static ContactSpec ReadContacts(BinaryReader r)
        {
            var c = new ContactSpec
            {
                Margin = r.ReadDouble(), CrashAccel = r.ReadDouble(), ImpactWindow = r.ReadDouble(),
                ImpactSpeed = r.ReadDouble(), FrictionStiffnessRatio = r.ReadDouble(), DampingMassShare = r.ReadDouble(),
                GroundStaticFriction = r.ReadDouble(), GroundKineticFriction = r.ReadDouble(), LegStiffness = r.ReadDouble(), LegDamping = r.ReadDouble(),
                RingSegments = r.ReadInt32(), BladeStrikes = r.ReadBoolean(), TipSlide = r.ReadBoolean(), WearCoefficient = r.ReadDouble(), StrengthSigma = r.ReadDouble(),
                StrengthBound = r.ReadDouble(), SectionForm = r.ReadDouble(), PlasticShare = r.ReadDouble(), SlapWidth = r.ReadDouble(),
                FlapFrequency = r.ReadDouble(), FlapSouthwell = r.ReadDouble(),
            };
            c.Shapes = new ContactShape[r.ReadUInt16()];
            for (int i = 0; i < c.Shapes.Length; i++)
            {
                c.Shapes[i] = new ContactShape
                {
                    Name = Text(r), Part = r.ReadInt32(), Role = (ContactRole)r.ReadByte(), Corner = r.ReadInt32(), Material = Text(r), A = V3(r), B = V3(r),
                    Radius = r.ReadDouble(), HalfThickness = r.ReadDouble(), Stiffness = r.ReadDouble(), StiffnessUp = r.ReadDouble(), DampingRatio = r.ReadDouble(),
                };
            }
            c.Materials = new MaterialRow[r.ReadUInt16()];
            for (int i = 0; i < c.Materials.Length; i++)
                c.Materials[i] = new MaterialRow
                {
                    Name = Text(r), StaticFriction = r.ReadDouble(), KineticFriction = r.ReadDouble(), Stiffness = r.ReadDouble(), DampingRatio = r.ReadDouble(),
                    AreaLaw = (AreaLaw)r.ReadByte(), AreaReferenceDepth = r.ReadDouble(), ElasticModulus = r.ReadDouble(), HasWet = r.ReadBoolean(),
                    WetStiffnessRatio = r.ReadDouble(), WetStiffness = r.ReadDouble(), WetStaticFriction = r.ReadDouble(), WetKineticFriction = r.ReadDouble(),
                    WetAdhesion = r.ReadDouble(), WetAdhesionRelease = r.ReadDouble(),
                    Hardness = r.ReadDouble(), CrushStrength = r.ReadDouble(), Density = r.ReadDouble(), EdgeRadius = r.ReadDouble(),
                };
            c.MaterialsHash = r.ReadUInt64();
            if (r.ReadBoolean()) c.Surfaces = ReadSurfaces(r);
            c.LegSideStiffness = r.ReadDouble();
            c.LegSideDampingRatio = r.ReadDouble();
            c.LegTubeSideStiffness = r.ReadDouble();
            c.LegJawSideStiffness = r.ReadDouble();
            c.LegSwayLoad = r.ReadDouble();
            c.LegTubeAxialStiffness = r.ReadDouble();
            c.LegLeverLength = r.ReadDouble();
            c.HangingGive = r.ReadBoolean();
            c.BladeRest = r.ReadBoolean();
            c.BladeRestSpeed = r.ReadDouble();
            c.LegFrameSideStiffness = r.ReadDouble();
            c.LegFrameSwayLoad = r.ReadDouble();
            c.LegFrameLeverLength = r.ReadDouble();
            c.MotorBell = r.ReadBoolean();
            c.BellRubFriction = r.ReadDouble();
            c.BellWearCoefficient = r.ReadDouble();
            c.MagnetHardness = r.ReadDouble();
            c.StatorHardness = r.ReadDouble();
            c.BellDentArc = r.ReadDouble();
            c.Motors = ReadInternals(r);
            c.BladeRoot = r.ReadBoolean();
            c.MotorShaft = r.ReadBoolean();
            c.ShaftHingeShare = r.ReadDouble();
            c.BearingFriction = r.ReadDouble();
            c.BearingDentDrag = r.ReadDouble();
            c.MotorHeat = r.ReadBoolean();
            c.AirTemperature = r.ReadDouble();
            c.CopperSpecificHeat = r.ReadDouble();
            c.CopperTemperatureCoefficient = r.ReadDouble();
            c.IronSpecificHeat = r.ReadDouble();
            c.AirConductivity = r.ReadDouble();
            c.AirViscosity = r.ReadDouble();
            c.AirPrandtl = r.ReadDouble();
            c.ArmConductance = r.ReadDouble();
            c.WindingTimeConstant = r.ReadDouble();
            c.ScrapeWearCoefficient = r.ReadDouble();
            if (!r.ReadBoolean()) return c;
            var l = new LegDamageSpec();
            for (int k = 0; k < 4; k++)
            {
                l.Parts[k] = r.ReadInt32();
                l.TJointParts[k] = r.ReadInt32();
                l.Clamp[k] = V3(r);
                l.Foot[k] = V3(r);
            }
            l.SocketLever = r.ReadDouble();
            l.FreeLength = r.ReadDouble();
            l.OuterDiameter = r.ReadDouble();
            l.InnerDiameter = r.ReadDouble();
            l.Modulus = r.ReadDouble();
            l.CrackedFactor = r.ReadDouble();
            l.BoltDiameter = r.ReadDouble();
            l.GripLength = r.ReadDouble();
            l.ScrewDiameter = r.ReadDouble();
            l.SocketDiameter = r.ReadDouble();
            l.YieldStress = Bound(r);
            l.Elongation = Bound(r);
            l.EdgeFactor = Bound(r);
            l.ClampTorque = Bound(r);
            l.NutFactor = Bound(r);
            l.Friction = Bound(r);
            l.TJointTorque = Bound(r);
            l.Interlayer = Bound(r);
            for (int k = 0; k < 4; k++)
            {
                l.SkidParts[k] = r.ReadInt32();
                l.Sibling[k] = r.ReadInt32();
                l.Bore[k] = V3(r);
            }
            l.AirDensity = r.ReadDouble();
            l.LooseDrag = r.ReadDouble();
            l.RestSpeed = r.ReadDouble();
            l.RestRate = r.ReadDouble();
            l.RestSteps = r.ReadInt32();
            l.StubStiffness = r.ReadDouble();
            l.StubStiffnessUp = r.ReadDouble();
            l.FrameTopShare = r.ReadDouble();
            l.FrameJointShare = r.ReadDouble();
            l.FrameSelfStiffness = r.ReadDouble();
            c.Legs = l;
            return c;
        }

        static LegBound Bound(BinaryReader r) => new LegBound { Value = r.ReadDouble(), Min = r.ReadDouble(), Max = r.ReadDouble() };

        // ---- surfaces.json's table (p7a-ground 1.1, format 17; 14 on p7a-ground) ----

        static void WriteSurfaces(BinaryWriter e, SurfaceTable t)
        {
            e.Write(t.ReferenceWidth);
            e.Write(t.FirmLayer);
            e.Write(t.SandHardness);
            e.Write(t.ParticleDensity);
            e.Write(t.WaterDensity);
            Wetting w = t.Wetting;
            foreach (double v in new[]
                     {
                         w.BearingWet, w.BearingSaturated, w.UnloadRatioWet, w.UnloadRatioSaturated, w.MaxSinkWet, w.MaxSinkSaturated, w.FrictionWet,
                         w.FrictionSaturated, w.AdhesionWet, w.AdhesionSaturated, w.InterfaceAdhesionWet, w.InterfaceAdhesionSaturated, w.AdhesionReleaseWet,
                         w.AdhesionReleaseSaturated, w.CoverHookReleaseWet, w.StrawModulusWet, w.StrawCutEnergyWet, w.StrawDensityWet, w.LeafWaterFilm,
                         w.CohesionWet, w.CohesionSaturated, w.WaterContentWet,
                     })
                e.Write(v);
            e.Write((byte)t.Surfaces.Length);
            foreach (SurfaceRow s in t.Surfaces)
            {
                Text(e, s.Name);
                WriteSoil(e, s.Dry);
                WriteSoil(e, s.Wet);
                WriteSoil(e, s.Saturated);
            }
            e.Write((byte)t.Cover.Length);
            foreach (CoverRow k in t.Cover)
            {
                e.Write((byte)k.Kind);
                WriteCover(e, k.Dry);
                WriteCover(e, k.Wet);
            }
            e.Write(t.Hash);
        }

        static void WriteSoil(BinaryWriter e, in SoilSet s)
        {
            e.Write(s.Rigid);
            foreach (double v in new[]
                     {
                         s.Bearing, s.CohesiveShare, s.CohesiveModulus, s.FrictionalModulus, s.UnloadRatio, s.MaxSink, s.Damping, s.StaticFriction,
                         s.KineticFriction, s.Adhesion, s.InterfaceAdhesion, s.AdhesionRelease, s.LipEdgeRadius, s.Cohesion, s.BulkDensity, s.SandShare,
                         s.StoneFraction, s.StoneDiameter, s.Hardness, s.CrushStrength, s.Density,
                     })
                e.Write(v);
        }

        static void WriteCover(BinaryWriter e, in CoverSet c)
        {
            foreach (double v in new[]
                     {
                         c.ModulusMin, c.ModulusMax, c.WallShare, c.Density, c.DryMassPerArea, c.DryMatterContent, c.MassPerArea, c.PetioleDiameter,
                         c.HookReleaseMin, c.HookReleaseMax, c.CutEnergy, c.RollFriction, c.DampingRatio,
                     })
                e.Write(v);
        }

        static SurfaceTable ReadSurfaces(BinaryReader r)
        {
            var t = new SurfaceTable
            {
                ReferenceWidth = r.ReadDouble(), FirmLayer = r.ReadDouble(), SandHardness = r.ReadDouble(), ParticleDensity = r.ReadDouble(),
                WaterDensity = r.ReadDouble(),
                Wetting = new Wetting
                {
                    BearingWet = r.ReadDouble(), BearingSaturated = r.ReadDouble(), UnloadRatioWet = r.ReadDouble(), UnloadRatioSaturated = r.ReadDouble(),
                    MaxSinkWet = r.ReadDouble(), MaxSinkSaturated = r.ReadDouble(), FrictionWet = r.ReadDouble(), FrictionSaturated = r.ReadDouble(),
                    AdhesionWet = r.ReadDouble(), AdhesionSaturated = r.ReadDouble(), InterfaceAdhesionWet = r.ReadDouble(),
                    InterfaceAdhesionSaturated = r.ReadDouble(), AdhesionReleaseWet = r.ReadDouble(), AdhesionReleaseSaturated = r.ReadDouble(),
                    CoverHookReleaseWet = r.ReadDouble(), StrawModulusWet = r.ReadDouble(), StrawCutEnergyWet = r.ReadDouble(),
                    StrawDensityWet = r.ReadDouble(), LeafWaterFilm = r.ReadDouble(), CohesionWet = r.ReadDouble(), CohesionSaturated = r.ReadDouble(),
                    WaterContentWet = r.ReadDouble(),
                },
            };
            t.Surfaces = new SurfaceRow[r.ReadByte()];
            for (int i = 0; i < t.Surfaces.Length; i++)
                t.Surfaces[i] = new SurfaceRow { Name = Text(r), Dry = ReadSoil(r), Wet = ReadSoil(r), Saturated = ReadSoil(r) };
            t.Cover = new CoverRow[r.ReadByte()];
            for (int i = 0; i < t.Cover.Length; i++)
                t.Cover[i] = new CoverRow { Kind = (CoverKind)r.ReadByte(), Dry = ReadCover(r), Wet = ReadCover(r) };
            t.Hash = r.ReadUInt64();
            return t;
        }

        static SoilSet ReadSoil(BinaryReader r) => new SoilSet
        {
            Rigid = r.ReadBoolean(), Bearing = r.ReadDouble(), CohesiveShare = r.ReadDouble(), CohesiveModulus = r.ReadDouble(),
            FrictionalModulus = r.ReadDouble(), UnloadRatio = r.ReadDouble(), MaxSink = r.ReadDouble(), Damping = r.ReadDouble(),
            StaticFriction = r.ReadDouble(), KineticFriction = r.ReadDouble(), Adhesion = r.ReadDouble(), InterfaceAdhesion = r.ReadDouble(),
            AdhesionRelease = r.ReadDouble(), LipEdgeRadius = r.ReadDouble(), Cohesion = r.ReadDouble(), BulkDensity = r.ReadDouble(),
            SandShare = r.ReadDouble(), StoneFraction = r.ReadDouble(), StoneDiameter = r.ReadDouble(), Hardness = r.ReadDouble(),
            CrushStrength = r.ReadDouble(), Density = r.ReadDouble(),
        };

        static CoverSet ReadCover(BinaryReader r) => new CoverSet
        {
            ModulusMin = r.ReadDouble(), ModulusMax = r.ReadDouble(), WallShare = r.ReadDouble(), Density = r.ReadDouble(),
            DryMassPerArea = r.ReadDouble(), DryMatterContent = r.ReadDouble(), MassPerArea = r.ReadDouble(), PetioleDiameter = r.ReadDouble(),
            HookReleaseMin = r.ReadDouble(), HookReleaseMax = r.ReadDouble(), CutEnergy = r.ReadDouble(), RollFriction = r.ReadDouble(),
            DampingRatio = r.ReadDouble(),
        };

        static PropulsionSpec ReadPropulsion(BinaryReader r)
        {
            var spec = new PropulsionSpec { Motors = new DroneMotor[4], Packs = new DronePack[2] };
            for (int i = 0; i < 4; i++)
            {
                spec.Motors[i] = new DroneMotor
                {
                    Position = V3(r), Clockwise = r.ReadBoolean(), Kv = r.ReadDouble(), Resistance = r.ReadDouble(),
                    NoLoadCurrent = r.ReadDouble(), RotorInertia = r.ReadDouble(), MagnetPoles = r.ReadInt32(), EscTau = r.ReadDouble(),
                    EscCurrentLimit = r.ReadDouble(), EscDisarm = (EscDisarm)r.ReadInt32(),
                };
            }
            spec.Props = new DroneProps
            {
                Diameter = r.ReadDouble(), Blades = r.ReadInt32(), Pitch = r.ReadDouble(), ThrustCoefficient = r.ReadDouble(),
                TorqueRatio = r.ReadDouble(), ReferenceRpm = r.ReadDouble(),
                StaticRpm = Numbers(r), StaticThrustRatio = Numbers(r), StaticTorqueRatio = Numbers(r),
                InflowAdvanceRatio = Numbers(r), InflowThrustRatio = Numbers(r), InflowTorqueRatio = Numbers(r),
                HForce = r.ReadDouble(),
            };
            for (int k = 0; k < 2; k++)
            {
                spec.Packs[k] = new DronePack
                {
                    Part = r.ReadInt32(), Series = r.ReadInt32(), Parallel = r.ReadInt32(), CellCapacity = r.ReadDouble(),
                    CellResistance = r.ReadDouble(), Ocv = Numbers(r),
                };
            }
            if (r.ReadBoolean())
                spec.Rotor = new DamagedRotorSpec
                {
                    Blade = ReadBlade(r), LiftSlope = r.ReadDouble(), ZeroLiftAngle = r.ReadDouble(), ProfileDrag = r.ReadDouble(),
                };
            return spec;
        }

        // The motors' internals (motors[].internals, format 19; the stator and the moduli, format 48; the shaft's modulus and the
        // bell's mass and centre, format 56): a count, then each motor's.
        static void WriteInternals(BinaryWriter e, MotorInternals[] motors)
        {
            motors = motors ?? new MotorInternals[0];
            e.Write((ushort)motors.Length);
            foreach (MotorInternals m in motors)
            {
                foreach (double x in new[]
                         {
                             m.BellFrom, m.BellTo, m.CanThickness, m.CanYield, m.BackIronThickness, m.BackIronYield, m.Gap, m.MagnetThickness,
                             m.MagnetRemanence, m.MagnetPermeability, m.ShaftDiameter, m.ShaftYield, m.ShaftUltimate, m.HubHeight,
                             m.LowerBearingHeight, m.UpperBearingHeight, m.BearingStaticRating, m.BearingDynamicRating,
                         })
                    e.Write(x);
                e.Write(m.BearingBalls);
                e.Write(m.BallDiameter);
                e.Write(m.PitchDiameter);
                foreach (double x in new[] { m.StatorFrom, m.StatorTo, m.StatorDiameter, m.CanModulus, m.BackIronModulus })
                    e.Write(x);
                foreach (double x in new[] { m.ShaftModulus, m.BellMass, m.BellCentre }) // format 56
                    e.Write(x);
                foreach (double x in new[] { m.WindingResistance, m.CopperMass, m.WindingConductance, m.EndTurnArea, m.EndTurnDiameter }) // format 60
                    e.Write(x);
                e.Write(m.StatorSlots);
                foreach (double x in new[] { m.InsulationRating, m.InsulationBreakdown, m.MagnetMaxTemperature, m.RemanenceCoefficient, m.Emissivity,
                    m.OpenArea, m.MotorMass })
                    e.Write(x);
            }
        }

        static MotorInternals[] ReadInternals(BinaryReader r)
        {
            int motors = r.ReadUInt16();
            MotorInternals[] list = motors > 0 ? new MotorInternals[motors] : null;
            for (int i = 0; i < motors; i++)
                list[i] = new MotorInternals
                {
                    BellFrom = r.ReadDouble(), BellTo = r.ReadDouble(), CanThickness = r.ReadDouble(), CanYield = r.ReadDouble(),
                    BackIronThickness = r.ReadDouble(), BackIronYield = r.ReadDouble(), Gap = r.ReadDouble(),
                    MagnetThickness = r.ReadDouble(), MagnetRemanence = r.ReadDouble(), MagnetPermeability = r.ReadDouble(),
                    ShaftDiameter = r.ReadDouble(), ShaftYield = r.ReadDouble(), ShaftUltimate = r.ReadDouble(),
                    HubHeight = r.ReadDouble(), LowerBearingHeight = r.ReadDouble(), UpperBearingHeight = r.ReadDouble(),
                    BearingStaticRating = r.ReadDouble(), BearingDynamicRating = r.ReadDouble(), BearingBalls = r.ReadInt32(),
                    BallDiameter = r.ReadDouble(), PitchDiameter = r.ReadDouble(),
                    StatorFrom = r.ReadDouble(), StatorTo = r.ReadDouble(), StatorDiameter = r.ReadDouble(), CanModulus = r.ReadDouble(),
                    BackIronModulus = r.ReadDouble(), ShaftModulus = r.ReadDouble(), BellMass = r.ReadDouble(), BellCentre = r.ReadDouble(),
                    WindingResistance = r.ReadDouble(), CopperMass = r.ReadDouble(), WindingConductance = r.ReadDouble(), EndTurnArea = r.ReadDouble(),
                    EndTurnDiameter = r.ReadDouble(), StatorSlots = r.ReadInt32(), InsulationRating = r.ReadDouble(), InsulationBreakdown = r.ReadDouble(),
                    MagnetMaxTemperature = r.ReadDouble(), RemanenceCoefficient = r.ReadDouble(), Emissivity = r.ReadDouble(), OpenArea = r.ReadDouble(),
                    MotorMass = r.ReadDouble(),
                };
            return list;
        }

        // A blade's table (props.blade): its stations' columns, the hub and the material.
        static void WriteBlade(BinaryWriter e, PropBlade b)
        {
            foreach (double[] column in new[] { b.Stations, b.Chord, b.Thickness, b.SectionAngle, b.Fill })
                Numbers(e, column);
            foreach (double x in new[] { b.HubDiameter, b.HubThickness, b.HubBore })
                e.Write(x);
            e.Write(b.Conditioned);
            foreach (double x in new[] { b.Density, b.FlexuralModulus, b.FlexuralStrength, b.CrushStrength, b.FractureEnergy, b.ProportionalLimit, b.Hardness })
                e.Write(x);
        }

        static PropBlade ReadBlade(BinaryReader r) => new PropBlade
        {
            Stations = Numbers(r), Chord = Numbers(r), Thickness = Numbers(r), SectionAngle = Numbers(r), Fill = Numbers(r),
            HubDiameter = r.ReadDouble(), HubThickness = r.ReadDouble(), HubBore = r.ReadDouble(), Conditioned = r.ReadBoolean(),
            Density = r.ReadDouble(), FlexuralModulus = r.ReadDouble(), FlexuralStrength = r.ReadDouble(),
            CrushStrength = r.ReadDouble(), FractureEnergy = r.ReadDouble(), ProportionalLimit = r.ReadDouble(),
            Hardness = r.ReadDouble(),
        };

        static void Numbers(BinaryWriter w, double[] xs)
        {
            w.Write((ushort)xs.Length);
            foreach (double x in xs) w.Write(x);
        }

        static double[] Numbers(BinaryReader r)
        {
            var xs = new double[r.ReadUInt16()];
            for (int i = 0; i < xs.Length; i++) xs[i] = r.ReadDouble();
            return xs;
        }

        /// <summary>True when a layout the log declares is not the one this build writes (field for field), or for a format-79, 78, 77, 76, 75 or 74 log not
        /// its step record (Format79StepFields, Format78StepFields, Format77StepFields, Format76StepFields, Format75StepFields, Format74StepFields), for a format-73, 72 or 69 log not theirs (Format73StepFields), and for a format-69 log
        /// not its end block.</summary>
        public bool LayoutsDiffer(out string which)
        {
            LogField[] end = FormatVersion == LogFormat.Format69 ? LogFormat.Format69EndFields : LogFormat.EndFields;
            LogField[] step = FormatVersion == LogFormat.Version ? LogFormat.StepFields
                : FormatVersion == LogFormat.Format79 ? LogFormat.Format79StepFields
                : FormatVersion == LogFormat.Format78 ? LogFormat.Format78StepFields
                : FormatVersion == LogFormat.Format77 ? LogFormat.Format77StepFields
                : FormatVersion == LogFormat.Format76 ? LogFormat.Format76StepFields
                : FormatVersion == LogFormat.Format75 ? LogFormat.Format75StepFields
                : FormatVersion == LogFormat.Format74 ? LogFormat.Format74StepFields : LogFormat.Format73StepFields;
            which = Differs(StepFields, step) ? "step" : Differs(EventFields, LogFormat.EventFields) ? "event"
                : Differs(EndFields, end) ? "end" : null;
            return which != null;
        }

        static bool Differs(LogField[] a, LogField[] b)
        {
            if (a.Length != b.Length) return true;
            for (int i = 0; i < a.Length; i++)
                if (!a[i].SameAs(b[i]))
                    return true;
            return false;
        }

        static void Entry(BinaryWriter w, ushort tag, Action<BinaryWriter> write)
        {
            var payload = new MemoryStream();
            var e = new BinaryWriter(payload, new UTF8Encoding(false));
            write(e);
            e.Flush();
            w.Write(tag);
            w.Write((uint)payload.Length);
            w.Write(payload.GetBuffer(), 0, (int)payload.Length);
        }

        static void Layout(BinaryWriter w, ushort kind, LogField[] fields)
        {
            w.Write(kind);
            w.Write((ushort)fields.Length);
            foreach (LogField f in fields)
            {
                Text(w, f.Name);
                Text(w, f.Unit);
                w.Write((byte)f.Type);
                w.Write((ushort)f.Offset);
                w.Write((ushort)f.Size);
            }
        }

        static LogField[] Layout(BinaryReader r)
        {
            var fields = new LogField[r.ReadUInt16()];
            for (int i = 0; i < fields.Length; i++)
                fields[i] = new LogField(Text(r), Text(r), (LogFieldType)r.ReadByte(), r.ReadUInt16(), r.ReadUInt16());
            return fields;
        }

        static void Text(BinaryWriter w, string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s ?? "");
            if (b.Length > ushort.MaxValue) throw new ArgumentException("a logged text is too long");
            w.Write((ushort)b.Length);
            w.Write(b);
        }

        static string Text(BinaryReader r)
        {
            int n = r.ReadUInt16();
            byte[] b = r.ReadBytes(n);
            if (b.Length < n) throw new EndOfStreamException();
            return Encoding.UTF8.GetString(b);
        }

        /// <summary>A text as the header writes it (a u16 byte count, then UTF-8), for the close block.</summary>
        internal static void WriteText(BinaryWriter w, string s) => Text(w, s);

        internal static string ReadText(BinaryReader r) => Text(r);

        /// <summary>
        /// A host state as the host state entry and the close block hold it (format 73): the power source (u8), plan and mode
        /// (texts), the CPU's clock and its maximum (MHz, i32), the process's priority (text), the machine's logical processors (the
        /// host's) and those the runtime gives the process (the core's; i32), the flight thread's CPU time and time alive (µs, i64),
        /// the pacing (text), and the wind's workers, the wake grid's threads and the plants' threads (i32); −1 unknown. Every text
        /// through HostState.Clean (LOG-05).
        /// </summary>
        internal static void WriteHost(BinaryWriter w, HostState s)
        {
            w.Write((byte)s.Power);
            Text(w, HostState.Clean(s.PowerPlan));
            Text(w, HostState.Clean(s.PowerMode));
            w.Write(s.CpuMhz);
            w.Write(s.CpuMaxMhz);
            Text(w, HostState.Clean(s.Priority));
            w.Write(s.MachineProcessors);
            w.Write(s.UsableProcessors);
            w.Write(s.FlightThreadCpuUs);
            w.Write(s.FlightThreadWallUs);
            Text(w, HostState.Clean(s.Pacing));
            w.Write(s.WindWorkers);
            w.Write(s.WakeThreads);
            w.Write(s.PlantThreads);
        }

        internal static HostState ReadHost(BinaryReader r) => new HostState
        {
            Power = (PowerSource)r.ReadByte(),
            PowerPlan = Text(r),
            PowerMode = Text(r),
            CpuMhz = r.ReadInt32(),
            CpuMaxMhz = r.ReadInt32(),
            Priority = Text(r),
            MachineProcessors = r.ReadInt32(),
            UsableProcessors = r.ReadInt32(),
            FlightThreadCpuUs = r.ReadInt64(),
            FlightThreadWallUs = r.ReadInt64(),
            Pacing = Text(r),
            WindWorkers = r.ReadInt32(),
            WakeThreads = r.ReadInt32(),
            PlantThreads = r.ReadInt32(),
        };

        static void V3(BinaryWriter w, Double3 v)
        {
            w.Write(v.X);
            w.Write(v.Y);
            w.Write(v.Z);
        }

        static Double3 V3(BinaryReader r) => new Double3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());

        static void Spread(BinaryWriter w, in LatencySpread s)
        {
            w.Write(s.MinUs);
            w.Write(s.P50Us);
            w.Write(s.P99Us);
            w.Write(s.MaxUs);
            w.Write(s.MeanUs);
        }

        static LatencySpread Spread(BinaryReader r) => new LatencySpread
        {
            MinUs = r.ReadInt64(), P50Us = r.ReadInt64(), P99Us = r.ReadInt64(), MaxUs = r.ReadInt64(), MeanUs = r.ReadDouble(),
        };

        static void S3(BinaryWriter w, Sym3 s)
        {
            w.Write(s.XX);
            w.Write(s.YY);
            w.Write(s.ZZ);
            w.Write(s.XY);
            w.Write(s.XZ);
            w.Write(s.YZ);
        }

        static Sym3 S3(BinaryReader r) =>
            new Sym3(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble());

        /// <summary>Reads up to count bytes; fewer only at the stream's end.</summary>
        internal static int ReadFully(Stream s, byte[] buffer, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = s.Read(buffer, got, count - got);
                if (n <= 0) break;
                got += n;
            }
            return got;
        }
    }
}
