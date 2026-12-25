using Fpv450.Sim.Control;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// The integrated state of one flight (K§6.2), in the frames of DetMath.cs. A step is a function of this state,
    /// the stick sample in force, the flight's fixed setup and the world queries, and of nothing else. A value type:
    /// copying it is a snapshot.
    ///
    /// Slots the later tasks fill, so the log layout and the pose have one home:
    /// - this change: the swept-contact latches and the friction anchors (1.6) live in ContactModel's fixed tables, a
    ///   function of the flight so far like the rest of this state; the crash is here
    /// - phase 7: per-leg plastic sink and stick anchors (7a), hooks by element Id (7a), the spool's paid-out length
    ///   and the tether's node positions and velocities (7d)
    /// </summary>
    public struct FlightState
    {
        /// <summary>Steps since the flight started; the state's sim time is Step × FlightCore.Dt.</summary>
        public long Step;

        /// <summary>World, m: the body origin, the arm-plane centre (D-019), not the centre of mass.</summary>
        public Double3 Position;

        /// <summary>World, m/s, of the body origin.</summary>
        public Double3 Velocity;

        /// <summary>Body to world, unit, renormalised every step.</summary>
        public Quat Attitude;

        /// <summary>ω in body axes, rad/s.</summary>
        public Double3 BodyRate;

        /// <summary>The flight controller's armed state, by Betaflight's arming rules (FlightController.Frame); a body
        /// without propulsion follows the stick's arm switch.</summary>
        public bool Armed;

        /// <summary>Rotor speed per corner, rad/s.</summary>
        public Corners RotorSpeed;

        /// <summary>The ESC's command filter state per corner: the duty it drives its motor at, 0–1.</summary>
        public Corners EscCommand;

        /// <summary>State of charge of the two packs, 0–1 (0 is the cells' 3.0 V warning, below which they still run).</summary>
        public double PackCharge0, PackCharge1;

        /// <summary>The flight controller's filters, integrators and latches (FlightController).</summary>
        public FcState Fc;

        /// <summary>The ESCs whose current limit held their motor during the last step, bit 1 &lt;&lt; corner (Propulsion).</summary>
        public byte EscLimited;

        /// <summary>The flight has ended in a crash (ContactModel, 1.6): latched; the body still moves, the app ends the flight.</summary>
        public bool Crashed;

        /// <summary>Each rotor's angle turned since the start, rad, kept in [0, 2π) (Propulsion): the prop's unbalance turns
        /// with it.</summary>
        public Corners RotorAngle;

        /// <summary>Each rotor's vortex ring (VortexRingSpec, p7b-airframe 1.2): what its recirculation adds to the inflow
        /// through the disc, m/s, lagged; its thrust's fluctuation, a share of the thrust; and the rotors in the ring, bit
        /// 1 &lt;&lt; corner. All 0 without the ring.</summary>
        public Corners RingInflow, RingThrust;
        public byte RingLatched;

        /// <summary>Each rotor's re-ingested wash in a close hover (GroundEffectSpec, p7b-airframe 1.3): its inflow through the
        /// disc over v_h, the recirculation's process. 0 without the ground effect and away from the ground.</summary>
        public Corners WashInflow;

        /// <summary>Each rotor's own wake inflow through its disc over v_h, the wake's wandering (RotorWakeSpec, D-064). 0 without
        /// it.</summary>
        public Corners WakeInflow;

        /// <summary>Each rotor's share of the wake interference it takes that the other rotors' wakes' own unsteadiness adds
        /// (RotorInterferenceSpec, p7b-airframe 1.3d): the fluctuation's process. 0 without the wake.</summary>
        public Corners InterferenceShare;

        /// <summary>The airframe's elastic modes (AirframeModes, p7b-airframe 1.4): each mode's coordinate (mass-normalised,
        /// m·√kg) and its rate, lowest first. 0 without the modes.</summary>
        public ModeSet ModeShape, ModeRate;

        /// <summary>The step's blade strikes per rotor and blade (p7a-ground design 9, p7f-damage design 4): what struck each
        /// blade this step, written by the strikes and read by the damage in the same step; cleared at the step's start.</summary>
        public BladeStrikes BladeStrikes;

        /// <summary>Each arm in its plane (ArmFlex, p7f-damage 1.6, the losses, model 72): its tip's bend across the arm, m, and the arm's
        /// twist about its axis, rad, with their rates; the arms broken at their clamp, bit 1 &lt;&lt; corner. 0 without it.</summary>
        public Corners ArmBend, ArmBendRate, ArmTwist, ArmTwistRate;
        public byte ArmBroken;

        /// <summary>Each pack's cells (w26-air-and-battery 1.2, Battery; 0 without the cell block): the fast and the slow pair's
        /// voltage, V a cell (the sag that lags the current: seconds and minutes), and the pack's temperature, °C.</summary>
        public double PackPairFast0, PackPairFast1, PackPairSlow0, PackPairSlow1, PackTemperature0, PackTemperature1;
    }
}
