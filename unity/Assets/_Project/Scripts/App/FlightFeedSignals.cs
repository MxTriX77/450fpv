using Fpv450.Feed;
using Fpv450.Sim;
using Fpv450.Sim.Flight;
using Fpv450.UI;
using Num = System.Numerics;
using SimSignals = Fpv450.Sim.Flight.FeedSignals;

namespace Fpv450.App
{
    /// <summary>
    /// The feed's signals in a flight (FEED-03, D-008): every signal the physics publishes (PosePair.Signals, its Live
    /// bits) from the physics, labelled so, narrowed to float; every other one the feed's labelled stub; the props' cut stems,
    /// which carry no Live bit, as the physics gives them (StemCuts). The OSD is the
    /// content model (FlightOsd, p4-feed 1.5): the arm state, the altitude, the distance and the timer from the flight,
    /// the pack and the current from these signals; its source is the pack's.
    /// </summary>
    public sealed class FlightFeedSignals : IFeedSignals, IFieldOsd, IOsdSticks
    {
        public readonly StubFeedSignals Stub = new StubFeedSignals();
        public readonly FlightOsd Osd = new FlightOsd();
        SimSignals _s;

        /// <summary>
        /// Main thread, once a frame: the latest step's signals, and the OSD's flight values (the arm state; m, m, s), its
        /// ANGLE mode when its switch holds it (a failsafe's reads as acro) and the sticks the step flew. The OSD's battery samples
        /// the physics' field means from its first whole field (step FlightCore.FieldSteps: before it they are 0 V and 0 A), or
        /// the stub's steady pack.
        /// </summary>
        public void Update(in SimSignals signals, bool armed, double altitudeM, double distanceM, double flightSeconds)
        {
            _s = signals;
            Osd.Flight(armed, altitudeM, distanceM, flightSeconds);
            Osd.Angle(signals.Angle && !signals.AngleForced);
            Osd.Sticks(signals.Sticks);
            if (!Live(FeedSignal.PackVolts)) Osd.Sample(0, PackVolts, MotorCurrentTotalA);
            else if (signals.Step >= FlightCore.FieldSteps) Osd.Sample(signals.Step / FlightCore.FieldSteps, PackVolts, MotorCurrentTotalA);
        }

        bool Live(FeedSignal signal) => ((uint)_s.Live & (1u << (int)signal)) != 0;

        public SignalSource SourceOf(FeedSignal signal) =>
            Live(signal == FeedSignal.OsdState ? FeedSignal.PackVolts : signal) ? SignalSource.Physics : Stub.SourceOf(signal);

        public float MotorElectricalHz(int motor) => Live(FeedSignal.MotorElectricalHz) ? (float)_s.MotorElectricalHz[motor] : Stub.MotorElectricalHz(motor);
        public float MotorCurrentA(int motor) => Live(FeedSignal.MotorCurrent) ? (float)_s.MotorCurrentA[motor] : Stub.MotorCurrentA(motor);
        public float MotorCurrentTotalA => Live(FeedSignal.MotorCurrent) ? (float)_s.MotorCurrentTotalA : Stub.MotorCurrentTotalA;
        public float MotorCurrentTotalMaxA => Live(FeedSignal.MotorCurrent) ? (float)_s.MotorCurrentTotalMaxA : Stub.MotorCurrentTotalMaxA;
        public float MotorCurrentStepAPerS => Live(FeedSignal.MotorCurrentStep) ? (float)_s.MotorCurrentStepAPerS : Stub.MotorCurrentStepAPerS;
        public float PackVolts => Live(FeedSignal.PackVolts) ? (float)_s.PackVolts : Stub.PackVolts;
        public Num.Vector3 CameraAngularVelocity => Live(FeedSignal.CameraAngularVelocity) ? V(_s.CameraAngularVelocity) : Stub.CameraAngularVelocity;
        public Num.Vector3 CameraVibration => Live(FeedSignal.CameraVibration) ? V(_s.CameraVibration) : Stub.CameraVibration;
        public int ImpactCount => Live(FeedSignal.Impact) ? _s.ImpactCount : Stub.ImpactCount;
        public float ImpactPeakAccel => Live(FeedSignal.Impact) ? (float)_s.ImpactPeakAccel : Stub.ImpactPeakAccel;
        public float ImpactImpulse => Live(FeedSignal.Impact) ? (float)_s.ImpactImpulse : Stub.ImpactImpulse;
        public float FiberTensionN => Live(FeedSignal.FiberTension) ? (float)_s.FiberTensionN : Stub.FiberTensionN;
        public float FiberMinBendRadiusM => Live(FeedSignal.FiberMinBendRadius) ? (float)_s.FiberMinBendRadiusM : Stub.FiberMinBendRadiusM;
        public Feed.LinkState LinkState => Live(FeedSignal.LinkState) ? (Feed.LinkState)(byte)_s.LinkState : Stub.LinkState;
        public float LinkMarginDb => Live(FeedSignal.LinkMargin) ? (float)_s.LinkMarginDb : Stub.LinkMarginDb;
        public int LinkDips => Live(FeedSignal.LinkState) ? _s.LinkDips : Stub.LinkDips;
        public bool LinkInDip => Live(FeedSignal.LinkState) ? _s.LinkInDip : Stub.LinkInDip;
        public string LinkLossCause => Live(FeedSignal.LinkState) ? Name(Members, _s.LinkLossCause) : Stub.LinkLossCause;
        public string TetherBreakMechanism => Live(FeedSignal.LinkState) ? Name(Mechanisms, _s.TetherBreakMechanism) : Stub.TetherBreakMechanism;
        public float SceneLuminance => Stub.SceneLuminance;
        public Num.Vector3 SunDirection => Stub.SunDirection;
        public float SunVisibility => Stub.SunVisibility;
        public float TimeOfDayHours => Stub.TimeOfDayHours;
        public float RainRateMmPerHour => Live(FeedSignal.RainRate) ? (float)_s.RainRateMmPerHour : Stub.RainRateMmPerHour;
        public Num.Vector3 AirVelocityAtCamera => Live(FeedSignal.AirVelocityAtCamera) ? V(_s.AirVelocityAtCamera) : Stub.AirVelocityAtCamera;
        public char OsdCell(int row, int col) => Osd.Grid[row, col];
        public void BuildOsd(int field) => Osd.Build(field, LinkMarginDb);
        /// <summary>X's stick overlay (D-084) at the latest step's sticks, which the rig takes once a field.</summary>
        public FeedSticks OsdSticks => Osd.Overlay;

        /// <summary>
        /// The props' cut stems per rotor (0–3, Corners order) over the latest whole field (w9-village-physics 2.2): the stems
        /// cut (the mean count), their pieces' mean length (m), the cuts' mean radius on the blade (m) and the rotor's angle at
        /// its last cut (rad). The physics publishes them with no Live bit (FeedSignals.StemCuts…, outputs the feed reads as it
        /// chooses, as the sticks), so they pass on as they are, 0 for a rotor that cut none and before a flight; no stub has
        /// them, and nothing draws them yet (the cut bits on camera, w9-village-physics 2.5).
        /// </summary>
        public float StemCuts(int rotor) => (float)_s.StemCuts[rotor];
        public float StemPieceLengthM(int rotor) => (float)_s.StemPieceLength[rotor];
        public float StemCutRadiusM(int rotor) => (float)_s.StemCutRadius[rotor];
        public float StemBladeAngle(int rotor) => (float)_s.StemBladeAngle[rotor];

        static Num.Vector3 V(in Double3 v) => new Num.Vector3((float)v.X, (float)v.Y, (float)v.Z);

        // The physics' cause bytes as their names, read once a field: FiberMember's (0 None: "") and TetherMechanism's.
        static readonly string[] Members = Names<Sim.Tether.FiberMember>(), Mechanisms = Names<Sim.Tether.TetherMechanism>();

        static string[] Names<T>() where T : System.Enum
        {
            var names = new string[256];
            foreach (T v in (T[])System.Enum.GetValues(typeof(T))) names[System.Convert.ToByte(v)] = v.ToString();
            names[0] = "";
            return names;
        }

        static string Name(string[] names, byte b) => names[b] ?? b.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
