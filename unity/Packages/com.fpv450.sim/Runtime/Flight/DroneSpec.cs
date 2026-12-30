using System;
using System.Collections.Generic;
using System.Text;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// What the ESC does with a spinning motor when the flight controller disarms (Betaflight sends DShot 0, its
    /// DSHOT_CMD_MOTOR_STOP: dshot.c's dshotInitEndpoints, mixer.c's motor_disarmed): its firmware's rule at zero throttle
    /// (Propulsion, p6-flight-core 1.6c). drone.json's esc_disarm.
    /// </summary>
    public enum EscDisarm
    {
        /// <summary>Every FET off at once: the motor coasts (the model before 42; the known-wrong for the class's ESC, and a
        /// spec that names none).</summary>
        Freewheel = 0,

        /// <summary>BLHeli_S 16.7 at its defaults: the run loop goes on at zero power with damped light's complementary PWM,
        /// shorting the active phases (regenerative braking), until the rotor is under EscFirmware.RunMinimumErpm
        /// or 250 ticks of its 32 ms stop counter (8 s); then every FET off.</summary>
        BlheliS = 1,

        /// <summary>BLHeli_S with brake on stop: as BlheliS, but it leaves the run loop after 3 ticks of the stop counter
        /// (64–96 ms), waits 100 ms with every FET off, then turns on the three low-side FETs (a three-phase short).</summary>
        BlheliSBrakeOnStop = 2,

        /// <summary>Bluejay 0.21 at its defaults (braking strength 255, brake on stop off): the run loop goes on at zero power
        /// with full damping until EscFirmware.RunMinimumErpm; then every FET off.</summary>
        Bluejay = 3,

        /// <summary>Bluejay with brake on stop: it leaves the run loop after 3 ticks of its 16 ms stop counter (32–48 ms on
        /// the 48 MHz MCU) and turns on the three low-side FETs at once.</summary>
        BluejayBrakeOnStop = 4,

        /// <summary>Bluejay 0.19.2 at its defaults, the last release before 0.20 (0.17.0 to 0.19.2 are alike in all the sim flies;
        /// w27-pilot-flight 1.10f): on a disarm as Bluejay. Its start differs (EscFirmware.Of). drone.json's since model 140 (D-195).</summary>
        Bluejay019 = 5,
    }

    /// <summary>
    /// An ESC firmware's power rules for the motor it drives (w27-pilot-flight 1.6a, design E of docs/reviews/w27-grinding.md
    /// section 3.2; Propulsion flies them): its start, its duty limit by speed, and its stall restarts and stop. Published, read
    /// from each source: BLHeli_S 16.7 (bitdump/BLHeli, BLHeli_S SiLabs/BLHeli_S.asm) and Bluejay 0.21.0 (bird-sanctuary/bluejay at
    /// v0.21.0, src/Bluejay.asm and src/Modules/), with that file's line numbers; Bluejay 0.19.2 (the same repository at v0.19.2, its one
    /// Bluejay.asm, cited as "0.19.2, line": w27-pilot-flight 1.10f), where it differs from 0.21. The limits are the firmware's own
    /// registers, of 255. drone.json's esc_disarm names the family (Of), and the header's tags 49, 54 and 61 record every value.
    /// </summary>
    public sealed class EscFirmware
    {
        /// <summary>Pwm_Limit_Beg, of 255: the most duty in a start, and the floor of the limit by speed. BLHeli_S 25
        /// (set_startup_pwm, 1889, at its startup power 9); Bluejay 5 (Pgm_Startup_Power_Max, 173); Bluejay 0.19.2 25 (0.19.2, 163).</summary>
        public int StartLimit;

        /// <summary>The run's limit by speed, of 255: RunSlope × (255 div H), H the high byte of Comm_Period4x
        /// (set_pwm_limit_low_rpm, BLHeli_S 1681-1714; Power.asm). Both 9 by default.</summary>
        public int RunSlope;

        /// <summary>The initial run's limit by speed: InitialSlope × (InitialNumerator div H). BLHeli_S 5 and 255 (1697-1698);
        /// Bluejay 9 and 127 (Power.asm).</summary>
        public int InitialNumerator, InitialSlope;

        /// <summary>What Pwm_Limit climbs by an electrical revolution of the initial run, of 255: BLHeli_S 16
        /// (check_voltage_start, 1858-1867); Bluejay 0, held at StartLimit until the start is over (942-954).</summary>
        public int StartRamp;

        /// <summary>The start's commutations: the startup's 24 ("subb A, #24"), then the initial run's 11 electrical revolutions of 6:
        /// Initial_Run_Rot_Cntd is set to 12 and the pass of run 6 that ends the startup already counts it down to 11 (Bluejay's
        /// startup_phase_done falls into initial_run_phase, 921-935; BLHeli_S's jumps to normal_run_checks, 4433-4467).</summary>
        public int StartupCommutations, InitialCommutations;

        /// <summary>The longest a commutation waits for its zero cross, s (derived from the timers, Timing.asm 540-557 and 693-734,
        /// the same waits in BLHeli_S's wait_before_zc_scan and comp_check_timeout; the startup's is the mean of its 24, the first two 25.5 ms
        /// and the rest 26.6): in the startup and the initial run it then commutates blind; in the run it is a timeout.</summary>
        public double StartupTimeout, InitialTimeout, RunTimeout;

        /// <summary>The run loop's minimum speed, eRPM: a running rotor under it is lost. Both compare the high byte of Comm_Period4x with
        /// 0xF0 (BLHeli_S's run6_check_speed, Bluejay's of the same name): 0xF000 ticks of 0.5 µs for 4 of an electrical revolution's 6
        /// commutations, 1,302 eRPM. Their comments round it to 1,220 and 1,330, which the sim flew to model 126. It ends the disarm's
        /// run loop too (Propulsion.EscRules).</summary>
        public double MinimumErpm;
        public const int SlowestHigh = 0xF0;
        public const double RunMinimumErpm = 60 / ((SlowestHigh << 8) * 0.5e-6 * 6 / 4);

        /// <summary>The failed starts in a row that stop the ESC until a disarm: BLHeli_S 4 (4576-4579), Bluejay 3 (1073-1107),
        /// Bluejay 0.19.2 4 ("Maximum consecutive stalls", 0.19.2, 4617-4620).</summary>
        public int FailedStarts;

        /// <summary>Whether a running rotor lost because its zero cross never came counts as one: BLHeli_S's
        /// run_to_wait_for_power_on_fail (4546-4547) does, Bluejay's exit_run_mode_on_timeout (1033-1035) only a motor that never ran.
        /// One that still turned, under the minimum speed, counts on neither: BLHeli_S leaves by run_to_wait_for_power_on, which
        /// clears its count (4552-4553).</summary>
        public bool CountsLostRuns;

        /// <summary>The power off between a stall and the next start, s: BLHeli_S 0.21 (100 ms, then wait_for_power_on's 10 and
        /// 100 ms, 4555-4564), Bluejay 0.1 (wait100ms, 1084); Bluejay 0.19.2 0.101 (wait100ms, 0.19.2, 4622, and motor_start's own
        /// wait1ms, 4312, which 0.21 has not).</summary>
        public double RestartPause;

        /// <summary>The power off between the arm and the first start, s ("Wait to see if start pulse was glitch"): Bluejay 0.1
        /// (wait_for_start_nonzero, 726-727); BLHeli_S 0.105, the same 100 ms (wait_for_power_on_nonzero, 4000-4001) after its poll of
        /// the throttle every 10 ms (3980-3981), met in its middle (assumed). A stall's restart passes it on BLHeli_S alone, and
        /// RestartPause has it. Bluejay 0.19.2 0.101: its 100 ms (0.19.2, 4290) and motor_start's 1 ms (4312).</summary>
        public double ArmPause;

        /// <summary>
        /// Whether the ESC flies by its own clock (w27-pilot-flight 1.9e, docs/reviews/w27-strikes.md section 5.2; Propulsion's EscTiming):
        /// Comm_Period4x as the firmware averages it from each zero cross to the next, its run lost when a zero cross comes later than
        /// its own wait or the register passes the minimum speed at a revolution's end, and its limit by speed read from the register once a
        /// revolution. Off, 1.6a's ESC (the known-wrong, and a log without the header's tag 54): a run is lost the instant its rotor
        /// is under the minimum speed, and the limit follows the speed itself.
        /// </summary>
        public bool PeriodRegister;

        /// <summary>From a zero cross to the scan for the next, a share of the register's time (four commutations, 240 electrical degrees):
        /// 37.5 degrees at either family's default timing (Bluejay 7.5 to the commutation, 22.5 and 7.5 after it, Timing.asm 389-461;
        /// BLHeli_S 15, 15 and 7.5).</summary>
        public double ScanShare;

        /// <summary>The scan's timeout, s: TimeoutStep times the register's high byte, at most TimeoutLongest (timer 3's high byte, eight
        /// times it and held to 0xFF, of 64 µs on the 48 MHz MCU: comp_read_wrong_low_rpm, Timing.asm 708-734, BLHeli_S 2621-2646).
        /// Past it a running rotor is lost.</summary>
        public double TimeoutStep, TimeoutLongest;

        /// <summary>The startup's averaging: the register less its 1/2^StartupShift, plus its last two commutations (Bluejay 2, by
        /// calc_next_comm_startup's jump to calc_next_comm_div_4_1, Timing.asm 120-139; BLHeli_S 1, 1995-2012).</summary>
        public int StartupShift;

        /// <summary>The zero throttle an ESC that has given up needs before it starts again, s (a disarm shorter than it leaves it
        /// stopped): Bluejay's arming_wait, ten ticks of 32 ms (Rcp_Stop_Cnt, Bluejay.asm 647-651; the ticks of an ESC not armed, Isrs.asm)
        /// less the half tick the throttle falls in (assumed). BLHeli_S goes back to its signal's detection (4579) and its arming
        /// (3905-3924), a poll every 100 ms and 200 ms more, about as long (assumed the same).</summary>
        public double StopClear;

        /// <summary>
        /// Whether the startup's end lifts the start's limits (w27-pilot-flight 1.10f, the header's tag 61): Bluejay 0.17.0 to 0.19.2 set
        /// Pwm_Limit and Pwm_Limit_By_Rpm to 255 there ("remove pwm limits", startup_phase_done, 0.19.2, 4471-4476), so the two commutations
        /// to the initial run's first run 2 (set_pwm_limit, 4396) are driven at the command, and the initial run after them is held by its
        /// limit by speed alone, never under the start's. Off: BLHeli_S sets both to the start's there (4436-4437) and climbs from it
        /// (StartRamp), and Bluejay 0.21 leaves both until the start is over (942-954).
        /// </summary>
        public bool StartLifted;

        /// <summary>
        /// What each failed start in a row adds to the command through the next start, of DShot's 2,047 (the same entry): Bluejay 40
        /// (t1_int_stall_boost, 0.19.2, 932-945, before the limit; Isrs.asm 306 in 0.21). Flown on Bluejay 0.19.2 alone, whose start's limit
        /// (25 of 255, 201 of 2,047) is over the command Betaflight sends armed at its idle (5.5 %, 113), so a held rotor's four starts are
        /// tried at 113, 153, 193 and 201. 0 where it is not flown: Bluejay 0.21's limit (5 of 255, 40 of 2,047) is under any armed
        /// command, so its boost never shows; BLHeli_S's own (863-892) is named and not built. The start's minimum command (51 of 2,047,
        /// Pgm_Startup_Power_Min, 0.19.2, 159 and 917-930) is under the idle too and is not flown.
        /// </summary>
        public int StallBoost;

        /// <summary>The firmware behind a disarm rule (one value, drone.json's esc_disarm, names both), or null for Freewheel, which
        /// names none: a motor without it is driven at the controller's duty whatever its speed, model 124's.</summary>
        public static EscFirmware Of(EscDisarm rule)
        {
            if (rule == EscDisarm.Freewheel) return null;
            bool blheli = rule == EscDisarm.BlheliS || rule == EscDisarm.BlheliSBrakeOnStop;
            // Bluejay 0.19.2: Bluejay's clock, counts and limit by speed (its timing, its interrupts and its run loop are 0.21's line for line
            // but for what is named here), with the start's limit of BLHeli_S, lifted at the startup's end, four failed starts and their boost.
            bool early = rule == EscDisarm.Bluejay019;
            return new EscFirmware
            {
                StartLimit = blheli || early ? 25 : 5, RunSlope = 9, InitialNumerator = blheli ? 255 : 127, InitialSlope = blheli ? 5 : 9,
                StartRamp = blheli ? 16 : 0, StartupCommutations = 24, InitialCommutations = 66,
                StartupTimeout = 0.02653, InitialTimeout = 0.01331, RunTimeout = 0.02144,
                MinimumErpm = RunMinimumErpm, FailedStarts = blheli || early ? 4 : 3, CountsLostRuns = blheli,
                RestartPause = blheli ? 0.21 : early ? 0.101 : 0.1, ArmPause = blheli ? 0.105 : early ? 0.101 : 0.1,
                PeriodRegister = true, ScanShare = 37.5 / 240, TimeoutStep = 0.512e-3, TimeoutLongest = 0xFF * 64e-6,
                StartupShift = blheli ? 1 : 2, StopClear = (10 - 0.5) * 0.032, StartLifted = early, StallBoost = early ? 40 : 0,
            };
        }
    }

    /// <summary>
    /// One motor and its rotor, at a corner in Betaflight's Quad X order (Corners): a DC motor seen through its ESC
    /// (Propulsion), whose first-order lag τ_m = J / (Kt·Ke/R + ∂Q/∂ω) follows from these constants and the load.
    /// </summary>
    public struct DroneMotor
    {
        /// <summary>The prop's hub, where its thrust acts, body m.</summary>
        public Double3 Position;

        /// <summary>Clockwise seen from above: a positive rotation about body +y by DetMath's rule.</summary>
        public bool Clockwise;

        /// <summary>rpm per volt, unloaded.</summary>
        public double Kv;

        /// <summary>The winding's, the ESC's and the leads' resistance in the motor's DC model, Ω.</summary>
        public double Resistance;

        /// <summary>The no-load current, A: the bearings' and the iron's losses as a torque Kt·I0.</summary>
        public double NoLoadCurrent;

        /// <summary>The bell, shaft and prop's moment of inertia about the shaft, kg·m².</summary>
        public double RotorInertia;

        /// <summary>The rotor's magnet poles (electrical frequency = rpm / 60 × poles / 2).</summary>
        public int MagnetPoles;

        /// <summary>The ESC's command filter τ_esc, s.</summary>
        public double EscTau;

        /// <summary>The ESC's current limit, A: the motor's current never exceeds it while it drives (Propulsion);
        /// +∞ for an ESC that senses no current (drone.json's "none").</summary>
        public double EscCurrentLimit;

        /// <summary>What the ESC does with its spinning motor on a disarm (Propulsion); Freewheel when drone.json names none.</summary>
        public EscDisarm EscDisarm;
    }

    /// <summary>
    /// The four props, alike: k_T and κ static at ReferenceRpm, the static coefficients' change with rpm, and the
    /// coefficients' fall with the advance ratio J = V_a / (n·D) of the axial inflow, as ratio tables.
    /// </summary>
    public struct DroneProps
    {
        public double Diameter;
        public int Blades;

        /// <summary>The geometric pitch, m per revolution.</summary>
        public double Pitch;

        /// <summary>k_T in T = k_T·n², N per (rad/s)², static at ReferenceRpm.</summary>
        public double ThrustCoefficient;

        /// <summary>κ in Q = κ·T, N·m per N, static at ReferenceRpm.</summary>
        public double TorqueRatio;

        /// <summary>The rpm k_T and κ hold at.</summary>
        public double ReferenceRpm;

        /// <summary>Static rpm points, and C_T and C_P there over their values at ReferenceRpm.</summary>
        public double[] StaticRpm, StaticThrustRatio, StaticTorqueRatio;

        /// <summary>Advance-ratio points from 0, and C_T and C_P there over their static values.</summary>
        public double[] InflowAdvanceRatio, InflowThrustRatio, InflowTorqueRatio;

        /// <summary>The rotor's in-plane drag (the H-force), N per m/s of the hub's in-plane airspeed at ReferenceRpm;
        /// it grows in proportion to the rotor's speed (Propulsion.HForce).</summary>
        public double HForce;
    }

    /// <summary>
    /// One prop blade as a structure (drone.json's props.blade, p7f-damage design 1): its stations, the middles of equal
    /// spans from its root to the tip (x = r/R), with the chord, the greatest thickness, the chord line's angle to the
    /// disc plane and the section's fill (its area over chord × thickness) at each; the hub, a cylinder less its bore; and
    /// the blade's material. Read-only by convention.
    /// </summary>
    public sealed class PropBlade
    {
        const double Pi = 3.141592653589793;

        /// <summary>Per station: x = r/R, the chord (m), the thickness (m), the section angle (rad) and the fill.</summary>
        public double[] Stations, Chord, Thickness, SectionAngle, Fill;

        /// <summary>One blade between the hub's rim and the first span, kg, in no station's span and not in the hub (root_mass_kg,
        /// w27-pilot-flight 1.9h-1); 0 for a file without the line.</summary>
        public double RootMass;

        /// <summary>The hub's diameter, its thickness along the shaft and its bore, m.</summary>
        public double HubDiameter, HubThickness, HubBore;

        /// <summary>The material's values are conditioned (moisture at its 23 °C, 50 % RH equilibrium); false for dry.</summary>
        public bool Conditioned;

        /// <summary>The material: density (kg/m³), flexural modulus and strength, crush strength (Pa), fracture energy (J/m²),
        /// the proportional limit (a share of the flexural strength) and the ball-indentation hardness (Pa).</summary>
        public double Density, FlexuralModulus, FlexuralStrength, CrushStrength, FractureEnergy, ProportionalLimit, Hardness;

        /// <summary>A span's width, r/R.</summary>
        public double Span => Stations[1] - Stations[0];

        /// <summary>The chord at x = r/R, m: linear between the stations, and along the first and the last segment past them.</summary>
        public double ChordAt(double x) => At(Chord, x);

        /// <summary>The section angle at x = r/R, rad, read as the chord is.</summary>
        public double AngleAt(double x) => At(SectionAngle, x);

        double At(double[] column, double x)
        {
            int k = 0;
            while (k < Stations.Length - 2 && x >= Stations[k + 1]) k++;
            return column[k] + (x - Stations[k]) * (column[k + 1] - column[k]) / (Stations[k + 1] - Stations[k]);
        }

        /// <summary>One blade's mass, kg, on a prop of this radius: density × fill × chord × thickness over the spans, and its
        /// root's inside them.</summary>
        public double BladeMass(double radius)
        {
            double sum = 0;
            for (int k = 0; k < Stations.Length; k++) sum += Fill[k] * Chord[k] * Thickness[k];
            return Density * radius * Span * sum + RootMass;
        }

        /// <summary>The hub's mass, kg.</summary>
        public double HubMass => Density * Pi / 4 * (HubDiameter * HubDiameter - HubBore * HubBore) * HubThickness;

        /// <summary>The blades' and the hub's moment of inertia about the shaft, kg·m², on a prop of this radius.</summary>
        public double Inertia(double radius, int blades)
        {
            double ro = HubDiameter / 2, ri = HubBore / 2;
            return blades * BladeInertia(radius) + HubMass / 2 * (ro * ro + ri * ri);
        }

        /// <summary>One blade's moment of inertia about the shaft, kg·m², on a prop of this radius: its flap inertia about
        /// the hub's centre too (RotorFlappingSpec.BladeInertia), Σ ρ·fill·c·t·r²·dr over the spans (RootMass's 0.2 % left out).</summary>
        public double BladeInertia(double radius)
        {
            double sum = 0;
            for (int k = 0; k < Stations.Length; k++) sum += Fill[k] * Chord[k] * Thickness[k] * Stations[k] * Stations[k];
            return Density * radius * radius * radius * Span * sum;
        }
    }

    /// <summary>
    /// A motor's internals (drone.json's motors[].internals, p7f-damage design 8 and 9): the turning bell's band, its can
    /// and back iron, the magnetic gap and the magnets, the shaft, and the two bearings. Heights are above the motor's base
    /// (the arm top), m.
    /// </summary>
    public struct MotorInternals
    {
        /// <summary>The bell's band, from and to, m above the base.</summary>
        public double BellFrom, BellTo;

        /// <summary>The aluminium can's and the steel back iron's thicknesses (m) and yield stresses (Pa).</summary>
        public double CanThickness, CanYield, BackIronThickness, BackIronYield;

        /// <summary>The air gap and the magnets' radial thickness (m), their remanence B_r (T) and recoil permeability μ_r.</summary>
        public double Gap, MagnetThickness, MagnetRemanence, MagnetPermeability;

        /// <summary>The shaft's diameter (m), its yield and its tensile strength (Pa).</summary>
        public double ShaftDiameter, ShaftYield, ShaftUltimate;

        /// <summary>The prop's hub and the lower and upper bearings, m above the base.</summary>
        public double HubHeight, LowerBearingHeight, UpperBearingHeight;

        /// <summary>A bearing's basic static and dynamic load ratings C0r and Cr (N), its balls, their diameter D_w and the
        /// ball set's pitch diameter (m).</summary>
        public double BearingStaticRating, BearingDynamicRating;
        public int BearingBalls;
        public double BallDiameter, PitchDiameter;

        /// <summary>The stator's laminations, from and to, m above the base (where the magnets face it across the gap), and its
        /// diameter (m); the can's and the back iron's Young's moduli (Pa), for the ring's stiffness (p7f-damage 1.5).</summary>
        public double StatorFrom, StatorTo, StatorDiameter, CanModulus, BackIronModulus;

        /// <summary>The shaft's Young's modulus (Pa), the turning bell's mass (kg) and its centre of mass, m above the base (p7f-damage
        /// 1.6: a bent shaft's stiffness and unbalance).</summary>
        public double ShaftModulus, BellMass, BellCentre;

        /// <summary>The motor's heat (p7f-damage 1.6b, design 17): the winding's own line-to-line resistance at 20 °C (Ω), its copper's
        /// mass (kg), its conductance to the stator (W/K), its end turns' area (m²) and their bundle's diameter (m) in the bell's
        /// air, the stator's slots, the insulation's class rating and its breakdown (°C), the magnets' maximum working temperature
        /// (°C) and their remanence's reversible coefficient (1/K), the bell's emissivity, the motor's openings dirt enters by (m²),
        /// and the whole motor's mass (kg, its motor part's).</summary>
        public double WindingResistance, CopperMass, WindingConductance, EndTurnArea, EndTurnDiameter;
        public int StatorSlots;
        public double InsulationRating, InsulationBreakdown, MagnetMaxTemperature, RemanenceCoefficient, Emissivity, OpenArea, MotorMass;
    }

    /// <summary>One battery pack: its mass part and its cells.</summary>
    public sealed class DronePack
    {
        /// <summary>The pack's part, an index into DroneSpec.Parts.</summary>
        public int Part;

        public int Series, Parallel;

        /// <summary>One cell's capacity, A·h.</summary>
        public double CellCapacity;

        /// <summary>One cell's internal resistance, Ω.</summary>
        public double CellResistance;

        /// <summary>One cell's open-circuit voltage, V, at states of charge 0, 1/(n−1), …, 1.</summary>
        public double[] Ocv;

        /// <summary>The cell's equivalent circuit and the pack's heat (w26-air-and-battery 1.2, drone.json's cell block), or null: a pack
        /// without the block is Ocv behind CellResistance, model 121's, bit for bit (a bench's, drone_skids.json, the kept audits).
        /// With it, CellResistance and Ocv are unused; CellCapacity is the cell's Q either way.</summary>
        public CellSpec Cell;
    }

    /// <summary>The legs: their parts, one per corner in Betaflight's order, and each foot's spring and damper.</summary>
    public sealed class DroneLegs
    {
        /// <summary>The legs' parts, indices into DroneSpec.Parts, in Corners order. A leg's length is its part's.</summary>
        public int[] Parts;

        /// <summary>Each leg's own spring k, N/m, in series with the ground.</summary>
        public double Stiffness;

        /// <summary>Each leg's damper c, N·s/m.</summary>
        public double Damping;

        public double FootRadius;

        /// <summary>What the legs are built of (p7g-legs 1.1): the tube, the clamp under each arm and the T-joint on each skid;
        /// null for a file without them (the fixtures). Four separate legs (w17-four-legs) have no T-joint: TJoint null.</summary>
        public LegTube Tube;
        public LegClamp Clamp;
        public LegTJoint TJoint;

        /// <summary>A leg's give along its tube, N/m, in series: the tube's own EA/L, the arm bending under the clamp (the tube's top
        /// bears on the arm's underside, so a push never loads the clamp's grip) and, on skids, the skid's ring squeezed in the
        /// T-joint.</summary>
        public double VerticalStiffness => TJoint == null
            ? 1 / (1 / Tube.AxialStiffness + 1 / Clamp.MountStiffness)
            : 1 / (1 / Tube.AxialStiffness + 1 / Clamp.MountStiffness + 1 / Tube.RingStiffness(TJoint.SkidGrip));

        /// <summary>A leg's give across its tube at the foot, N/m, in series: the tube bending from the clamp, 3EI/L³, and the
        /// clamp's jaws letting the tube turn, its foot moving L² over their rotational stiffness.</summary>
        public double SideStiffness => 1 / (1 / Tube.BendingStiffness + Tube.FreeLength * Tube.FreeLength / Clamp.JawStiffness);

        /// <summary>
        /// The skid's frame fore and aft (p7g-legs, model 54; all derived, the closed forms and one root): the two legs on a skid
        /// are joined by its T-joints, so fore-aft the skid cannot pitch (the legs' axial springs hold it) and each leg sways
        /// with its foot held square by a rotational restraint, in series: the T-joint's socket bed on the tube (the jaws' bed
        /// law, E·s³/12, the printed PETG over the socket's depth s above the bore), the skid between the two bores in double
        /// curvature (6EI·b²/(b − g)³, b the legs' spacing, g the bores' grip, held rigid in the T-joints) and the skid's rigid
        /// pitch on the two legs' springs (k·b²/4 a joint). The clamp is the law's (the jaws held until their friction turns
        /// them, LegDamage; the arm rigid), as the cantilever's. Sideways nothing links the two skids: the cantilever's
        /// 3EI/L³ and π²EI/(4L²) hold there. spacing and socketDepth from the parts (DroneSpec.BuildLegFrame), m.
        /// </summary>
        public LegFrame Frame(double spacing, double socketDepth)
        {
            double ei = Tube.Modulus.Value * Tube.SecondMoment, l = Tube.FreeLength, span = spacing - TJoint.SkidGrip;
            var f = new LegFrame
            {
                Bed = Clamp.Modulus * socketDepth * socketDepth * socketDepth / 12, // the T-joint is the clamp's printed PETG
                Skid = 6 * ei * spacing * spacing / (span * span * span),
                Pitch = Stiffness * spacing * spacing / 4,
            };
            LegFrame g = LegFrame.Of(ei, l, 1 / (1 / f.Bed + 1 / f.Skid + 1 / f.Pitch));
            g.Bed = f.Bed;
            g.Skid = f.Skid;
            g.Pitch = f.Pitch;
            return g;
        }
    }

    /// <summary>The skid's frame fore and aft (DroneLegs.Frame, p7g-legs model 54): the foot's restraint's parts and their series
    /// (N·m/rad), β = R·L/EI, the frame leg's give at its foot (N/m) and sway-buckling load (N), the clamp's share of the sway
    /// moment, the column's share of a moment on the foot's joint, and the leg's stiffness to a uniform moment (N·m/rad).</summary>
    public struct LegFrame
    {
        public double Bed, Skid, Pitch, Restraint, Beta, SideStiffness, SwayLoad, TopShare, JointShare, SelfStiffness;

        const double Pi = 3.141592653589793;

        /// <summary>The frame leg of bending stiffness ei (N·m²) and free length l (m), fixed at the clamp, its foot free to sway on
        /// a rotational restraint (N·m/rad).</summary>
        public static LegFrame Of(double ei, double l, double restraint)
        {
            var f = new LegFrame { Restraint = restraint };
            double b = restraint * l / ei;
            f.Beta = b;
            // A column fixed at the clamp, its foot free to sway on a rotational spring R = β·EI/L (slope-deflection): the force
            // at the foot per unit sway 12(1 + β)/(4 + β)·EI/L³, the clamp's share of the sway moment (β + 2)/(2(1 + β)), the
            // column's share of a moment on the foot's joint 1/(1 + β), its stiffness to a uniform moment (EI/L)·β/(1 + β).
            f.SideStiffness = 12 * (1 + b) / (4 + b) * ei / (l * l * l);
            f.TopShare = (b + 2) / (2 * (1 + b));
            f.JointShare = 1 / (1 + b);
            f.SelfStiffness = ei / l * b / (1 + b);
            // Its sway buckling: w = C(cos kx − 1) meets R at the foot where u·cos u + β·sin u = 0, u = kL in (π/2, π) (π/2 at
            // β = 0, the cantilever; π as β grows, the guided column), by bisection.
            double lo = Pi / 2, hi = Pi;
            for (int n = 0; n < 80; n++)
            {
                double mid = lo + (hi - lo) / 2;
                DetMath.SinCos(mid, out double sin, out double cos);
                if (mid * cos + b * sin > 0) lo = mid;
                else hi = mid;
            }
            double u = lo + (hi - lo) / 2;
            f.SwayLoad = ei * u * u / (l * l);
            return f;
        }
    }

    /// <summary>A leg value and its bounds: the published spread a flight's draw stays within (p7g-legs design 6).</summary>
    public struct LegBound
    {
        public double Value, Min, Max;
    }

    /// <summary>
    /// The legs' and skids' tube, one stock for both (p7g-legs 1.1): its section and its material's published values, and
    /// the closed forms (+ − × ÷ only) of a thin-walled round tube that the stiffness and the failure laws read.
    /// </summary>
    public sealed class LegTube
    {
        const double Pi = 3.141592653589793;

        /// <summary>The thin ring's diametral give under two opposite loads, δ = (π/4 − 2/π)·P·R³/(EI) (Roark, published).</summary>
        const double RingFactor = Pi / 4 - 2 / Pi;

        /// <summary>The first buckling load of a column fixed at one end and pinned at the other, 20.19·EI/L² (published:
        /// Timoshenko and Gere, the root of tan x = x squared).</summary>
        const double FixedPinned = 20.19;

        public string Material;

        /// <summary>The section, m; the free length between the clamp's bottom and the T-joint's top, m.</summary>
        public double OuterDiameter, InnerDiameter, FreeLength;

        /// <summary>A cracked tube's stiffness over an intact one's.</summary>
        public double CrackedStiffness;

        /// <summary>The material's mechanical loss factor η (p7g-legs 1.2): the leg's bending across damps at ζ = η/2.</summary>
        public double LossFactor;

        /// <summary>Young's modulus, Pa; the yield stress, Pa; the ultimate (bending) stress, Pa; the elongation at break; the
        /// density, kg/m³.</summary>
        public LegBound Modulus, YieldStress, UltimateStress, Elongation, Density;

        public double Area => Pi * (OuterDiameter * OuterDiameter - InnerDiameter * InnerDiameter) / 4;

        public double SecondMoment
        {
            get
            {
                double d2 = OuterDiameter * OuterDiameter, i2 = InnerDiameter * InnerDiameter;
                return Pi * (d2 * d2 - i2 * i2) / 64;
            }
        }

        /// <summary>The plastic section modulus, (D³ − d³)/6, m³.</summary>
        public double PlasticModulus => (OuterDiameter * OuterDiameter * OuterDiameter - InnerDiameter * InnerDiameter * InnerDiameter) / 6;

        /// <summary>EA/L over the free length, N/m.</summary>
        public double AxialStiffness => Modulus.Value * Area / FreeLength;

        /// <summary>3EI/L³ at the foot, the tube fixed at the clamp, N/m.</summary>
        public double BendingStiffness => 3 * Modulus.Value * SecondMoment / (FreeLength * FreeLength * FreeLength);

        /// <summary>The moment that first yields the outer fibre, σ_y·I/c, N·m.</summary>
        public double YieldMoment => YieldStress.Value * SecondMoment / (OuterDiameter / 2);

        /// <summary>The fully plastic moment, σ_y·Z_p, N·m.</summary>
        public double PlasticMoment => YieldStress.Value * PlasticModulus;

        /// <summary>The axial load that buckles the free length, fixed at the clamp and pinned at the foot, N.</summary>
        public double BucklingLoad => FixedPinned * Modulus.Value * SecondMoment / (FreeLength * FreeLength);

        /// <summary>The tube's ring squeezed across its diameter over a length, N/m: the wall's E·t³/12 per metre over the ring
        /// factor and the mean radius cubed.</summary>
        public double RingStiffness(double length)
        {
            double t = (OuterDiameter - InnerDiameter) / 2, r = (OuterDiameter + InnerDiameter) / 4;
            return Modulus.Value * t * t * t / 12 * length / (RingFactor * r * r * r);
        }

        /// <summary>The mass of a length of the tube, kg.</summary>
        public double Mass(double length) => Density.Value * Area * length;
    }

    /// <summary>
    /// A leg's clamp under its arm (p7g-legs 1.1): a printed split block whose wing-nut bolt squeezes two jaws on the tube.
    /// The bolt's preload is the hand's torque over the nut factor and the bolt's diameter, P = T/(K·d).
    /// </summary>
    public sealed class LegClamp
    {
        public string Material;

        /// <summary>The jaws' modulus, Pa; the tube's length in the jaws, m; the bolt's diameter, m.</summary>
        public double Modulus, GripLength, BoltDiameter;

        /// <summary>The arm under the clamp bending out of its plane, N/m: the give the clamp's mount adds to a leg.</summary>
        public double MountStiffness;

        /// <summary>The arm under the clamp bending in its plane, N/m (p7g-legs, model 51): with MountStiffness, the contact spring of
        /// a broken leg's stub held in the clamp.</summary>
        public double MountSideStiffness;

        /// <summary>The hand's torque on the wing nut, N·m; the nut factor K; the jaws' friction on the tube; the stress
        /// concentration factor at the clamp's edge.</summary>
        public LegBound Torque, NutFactor, Friction, EdgeFactor;

        /// <summary>The bolt's preload, N.</summary>
        public double Preload => Torque.Value / (NutFactor.Value * BoltDiameter);

        /// <summary>The printed socket (w17-four-legs, photo W's): the tube's free play in it (rad, the whole clearance) and its print's
        /// strength across its layers (Pa); default for a clamp without them (model 105's wing-nut clamps). Its section is the clamp
        /// part's drawn box (w26-contact-step 1.16).</summary>
        public LegBound Play, Interlayer;

        /// <summary>The tube's kinetic friction on its printed seat (w26-contact-step 1.2, design §5.1): what a socket's seat holds a
        /// sliding tube at, its share of Friction the share each leg's own draw slides at (LegDamage.KineticFriction); default for none,
        /// the tube free in its play (model 119).</summary>
        public LegBound FrictionKinetic;

        /// <summary>The pull the two jaws hold before the tube slides, 2μP, N.</summary>
        public double SlipForce => 2 * Friction.Value * Preload;

        /// <summary>The twist about the tube's axis the jaws hold before it turns, μ·P·D (two jaws at D/2), N·m.</summary>
        public double TwistMoment(double tubeDiameter) => Friction.Value * Preload * tubeDiameter;

        /// <summary>The jaws' rotational stiffness to the tube turning in them, N·m/rad: the grip as an elastic bed of the jaws'
        /// modulus, E·g³/12.</summary>
        public double JawStiffness => Modulus * GripLength * GripLength * GripLength / 12;
    }

    /// <summary>A leg's T-joint on its skid (p7g-legs 1.1): a printed block, the leg in its socket, the skid through its bore
    /// held by a pinch screw.</summary>
    public sealed class LegTJoint
    {
        public string Material;

        /// <summary>The socket's outer diameter, m; the skid's length in the bore, m; the pinch screw's diameter, m.</summary>
        public double SocketDiameter, SkidGrip, ScrewDiameter;

        /// <summary>The pinch screw's torque, N·m; the print's strength across its layers, Pa.</summary>
        public LegBound Torque, InterlayerStrength;
    }

    /// <summary>The legs-off build (D-043): the parts that come off with the legs, and the parts that move.</summary>
    public sealed class DroneLegsOff
    {
        /// <summary>Indices into DroneSpec.Parts: every leg part, and whatever comes off with them (feet, skids).</summary>
        public int[] Removed;

        /// <summary>Indices into DroneSpec.Parts of the parts that move, and each one's centre there, body m.</summary>
        public int[] Moved;
        public Double3[] MovedTo;
    }

    /// <summary>The fiber spool: its part, whose mass falls as the line pays out, and the housing it rides in.</summary>
    public struct DroneCoil
    {
        public int Part;

        /// <summary>The canister round the pack (model 64), −1 for a spool without one: its cylinder carries the coil's drag
        /// (the pack inside is hidden), and it rides with the pack on one mount (the modes) with the same play (the build's
        /// tolerances).</summary>
        public int Housing;

        /// <summary>The empty spool and housing, kg.</summary>
        public double SpoolMass;

        /// <summary>The line on a full spool, kg.</summary>
        public double FiberMass;

        /// <summary>The line's length on a full spool, m.</summary>
        public double FiberLength;
    }

    /// <summary>The payload: its part, whose mass is the pilot's payload setting.</summary>
    public struct DronePayload
    {
        public int Part;
        public double MinMass, MaxMass;
    }

    /// <summary>The legs-off launch stand (D-022, D-043): four posts on the motor diagonals.</summary>
    public struct DroneStand
    {
        public string Material;

        /// <summary>Each post's axis from the stand's centre, m.</summary>
        public double PostRadius;

        /// <summary>The post tops above the ground, m.</summary>
        public double PostHeight;

        public double PostDiameter;
        public double Mass;
    }

    /// <summary>The pilot's settings that touch the mass build (K§6.3), and the coil's payout.</summary>
    public struct Loadout
    {
        /// <summary>The payload, kg: drone.json's range, 0–3.0 (the setup's 0.8–3.0, D-149).</summary>
        public double Payload;

        /// <summary>Legs on; off is drone.json's legs-off build (the legs' parts off, the spool moved), started on the stand.</summary>
        public bool Legs;

        /// <summary>Line paid out, m: 0 at take-off.</summary>
        public double CoilPaidOut;
    }

    /// <summary>drone.json refused: every problem the validator found, each with its place in the file.</summary>
    public sealed class DroneSpecException : Exception
    {
        public readonly IReadOnlyList<string> Problems;

        public DroneSpecException(List<string> problems)
            : base("drone.json is not valid:\n  " + string.Join("\n  ", problems)) => Problems = problems;
    }

    /// <summary>
    /// drone.json (DRN-03, p6-flight-core design 3): the drone's one component spec, which the physics' mass build
    /// and the visual model's generator both read. Parse validates the whole file and refuses it with every problem
    /// listed; a parsed spec is read-only by convention. The format, field by field, is the file's own "fields" block.
    ///
    /// Every number is labelled: {"value": …, "label": "pilot" | "measured" | "published" | "derived" | "assumed",
    /// "note": "…"}, the note optional. Unknown members are refused, so a misspelt field never passes as absent.
    /// </summary>
    public sealed class DroneSpec
    {
        public const int Schema = 1;

        public static readonly string[] Labels = { "pilot", "measured", "published", "derived", "assumed" };

        /// <summary>drone.json's esc_disarm words, in EscDisarm's order.</summary>
        public static readonly string[] DisarmWords = { "freewheel", "blheli_s", "blheli_s_brake_on_stop", "bluejay", "bluejay_brake_on_stop", "bluejay_0_19" };

        /// <summary>The drone part materials (a closed list; physics signs off additions).</summary>
        public static readonly string[] Materials = { "carbon", "aluminium", "steel", "polymer", "li_ion", "electronics" };

        public string Name;

        /// <summary>The file's identity, which the flight log records and a replay checks (HashText).</summary>
        public ulong ContentHash;

        /// <summary>True for p6-flight-core's bootstrap file, which p5-drone replaces.</summary>
        public bool Bootstrap;

        public DronePart[] Parts;

        /// <summary>The four motors, in Betaflight's Quad X order: rear right, front right, rear left, front left.</summary>
        public DroneMotor[] Motors;

        public DroneProps Props;

        /// <summary>One blade of the props as a structure (props.blade, p7f-damage design 1); null for a file without one.</summary>
        public PropBlade Blade;

        /// <summary>The sections' zero-lift angle, rad, and profile drag c_d0, fitted so the flapping's elements make this file's static
        /// thrust and torque at the reference rpm (props.blade's zero_lift_angle_rad and profile_drag, w27-pilot-flight 1.3d); null for a
        /// file without them: RotorFlappingSpec's, p7c-wind 1.6's fit to APC's two-blade 10x4.5MR.</summary>
        public double? ZeroLiftAngle, ProfileDrag;

        /// <summary>Where the blade's leading and trailing edges run at Blade's stations, m ahead of its radial line towards its motion, seen from above
        /// (props.blade's leading_edge_m and trailing_edge_m, w27-pilot-flight 1.9h-2): for the drawn blade. No law reads them, so no log carries
        /// them; null for a file without.</summary>
        public double[] BladeLeadingEdge, BladeTrailingEdge;

        /// <summary>The motors' internals (motors[].internals, p7f-damage design 8 and 9), in Motors' order; null for a file
        /// without them.</summary>
        public MotorInternals[] Internals;

        /// <summary>The two packs (PHB-03).</summary>
        public DronePack[] Packs;

        public DroneLegs Legs;
        public DroneLegsOff LegsOff;
        public DroneCoil Coil;
        public DronePayload Payload;
        public DroneStand Stand;

        /// <summary>The FPV camera's lens, body m (camera.lens_m): the camera mount's point for the modes (BuildModes); null
        /// for a file without a camera block (the bootstrap fixture), whose modes keep AirframeModesSpec's.</summary>
        public Double3? CameraLens;

        /// <summary>The airframe's drag; its coil part is the coil's.</summary>
        public AeroSpec Aero;

        /// <summary>The FPV camera's lens, body m (camera.lens_m, as CameraLens; p7c-wind 1.7: FlightSetup.CameraPosition,
        /// where the feed's air at the camera is taken); the body's origin when the file has no camera block.</summary>
        public Double3 CameraPosition;

        /// <summary>The contact shapes and thresholds (p6-flight-core 1.6), the shapes at the file's positions; null when the
        /// file has no contacts block (the bootstrap fixture). BuildContacts places them at a loadout.</summary>
        public Contact.ContactSpec Contacts;

        /// <summary>The drone side's contact materials (a closed list; physics signs off additions): the sheet's
        /// carbon_composite for the arms and plates (p5-drone 1.2), polymer (the plastic legs and skids, p7g-legs 1.1), aluminium.</summary>
        public static readonly string[] ContactMaterials = { "carbon_composite", "polymer", "aluminium" };

        /// <summary>The file's own loadout: its payload and coil masses, legs on.</summary>
        public Loadout Nominal => new Loadout
        {
            Payload = Parts[Payload.Part].Mass,
            Legs = true,
            CoilPaidOut = (Coil.SpoolMass + Coil.FiberMass - Parts[Coil.Part].Mass) / Coil.FiberMass * Coil.FiberLength,
        };

        /// <summary>The coil's mass with paidOut metres of line gone.</summary>
        public double CoilMass(double paidOut) => Coil.SpoolMass + Coil.FiberMass * (1 - paidOut / Coil.FiberLength);

        /// <summary>
        /// The mass model at a loadout: the payload, the legs and the coil set on the file's parts. Legs off is the
        /// file's legs_off build: its removed parts weigh nothing and its moved parts move. The payload part is the
        /// file's body at the file's payload mass; another mass scales it uniformly by the cube root of the ratio,
        /// growing away from the arm plane (DRN-03: the face toward the frame stays where the file puts it).
        /// </summary>
        public MassModel BuildMass(in Loadout loadout)
        {
            if (!(loadout.Payload >= Payload.MinMass && loadout.Payload <= Payload.MaxMass))
                throw new ArgumentOutOfRangeException(nameof(loadout), "the payload is outside " + Payload.MinMass + "–" + Payload.MaxMass + " kg");
            if (!(loadout.CoilPaidOut >= 0 && loadout.CoilPaidOut <= Coil.FiberLength))
                throw new ArgumentOutOfRangeException(nameof(loadout), "the paid-out line is outside 0–" + Coil.FiberLength + " m");
            var parts = (DronePart[])Parts.Clone();
            if (!loadout.Legs)
            {
                foreach (int part in LegsOff.Removed)
                    parts[part].Mass = 0;
                for (int i = 0; i < LegsOff.Moved.Length; i++)
                    parts[LegsOff.Moved[i]].Position = LegsOff.MovedTo[i];
            }
            parts[Coil.Part].Mass = CoilMass(loadout.CoilPaidOut);
            ref DronePart payload = ref parts[Payload.Part];
            ScaleAwayFromArmPlane(ref payload, DetMath.Cbrt(loadout.Payload / payload.Mass));
            payload.Mass = loadout.Payload;
            return new MassModel(parts);
        }

        /// <summary>The flight's propulsion: copies of the motors, the props and the packs.</summary>
        public PropulsionSpec BuildPropulsion()
        {
            var packs = new DronePack[Packs.Length];
            for (int i = 0; i < packs.Length; i++)
            {
                DronePack p = Packs[i];
                packs[i] = new DronePack
                {
                    Part = p.Part, Series = p.Series, Parallel = p.Parallel, CellCapacity = p.CellCapacity,
                    CellResistance = p.CellResistance, Ocv = (double[])p.Ocv.Clone(), Cell = p.Cell?.Clone(),
                };
            }
            DroneProps props = Props;
            props.StaticRpm = (double[])Props.StaticRpm.Clone();
            props.StaticThrustRatio = (double[])Props.StaticThrustRatio.Clone();
            props.StaticTorqueRatio = (double[])Props.StaticTorqueRatio.Clone();
            props.InflowAdvanceRatio = (double[])Props.InflowAdvanceRatio.Clone();
            props.InflowThrustRatio = (double[])Props.InflowThrustRatio.Clone();
            props.InflowTorqueRatio = (double[])Props.InflowTorqueRatio.Clone();
            return new PropulsionSpec
            {
                Motors = (DroneMotor[])Motors.Clone(), Props = props, Packs = packs, Rotor = BuildRotor(), Esc = EscFirmware.Of(Motors[0].EscDisarm),
            };
        }

        /// <summary>The props' blades as elements (DamagedRotorSpec, p7f-damage 1.2): props.blade with the flapping's sections
        /// (RotorFlappingSpec's lift slope, the file's zero-lift angle and profile drag), so the drone has one blade; null for a file without
        /// props.blade.</summary>
        public DamagedRotorSpec BuildRotor()
        {
            if (Blade == null) return null;
            var sections = new RotorFlappingSpec();
            return new DamagedRotorSpec
            {
                Blade = Blade, LiftSlope = sections.LiftSlope, ZeroLiftAngle = ZeroLiftAngle ?? sections.ZeroLiftAngle, ProfileDrag = ProfileDrag ?? sections.ProfileDrag,
            };
        }

        /// <summary>The flight's airframe drag: a copy of the aero block.</summary>
        public AeroSpec BuildAero() => Aero.Clone();

        /// <summary>The motors' asymmetry at its researched tolerances (MotorAsymmetry), the props' mass from the parts
        /// (the rear right prop's, "prop_rr"; the four are alike), the service speed at the props' reference rpm, and the
        /// blades' pitch offsets for the props' blades, none for a file without props.blade (no elements to fly them); and the
        /// magnets' clocking within one sector, 60 electrical degrees, none for motors that name no firmware (nothing times them).</summary>
        public MotorAsymmetry BuildAsymmetry()
        {
            var a = new MotorAsymmetry { ServiceRpm = Props.ReferenceRpm, Blades = Props.Blades };
            if (Blade == null) a.BladePitchBound = 0;
            if (EscFirmware.Of(Motors[0].EscDisarm) != null) a.PoleClockingBound = MotorAsymmetry.Sector(Motors[0].MagnetPoles);
            foreach (DronePart p in Parts)
                if (p.Name == "prop_rr") a.PropMass = p.Mass;
            return a;
        }

        /// <summary>The build's placement tolerances (BuildTolerance, D-066) on this file's bottle, coil (with its housing),
        /// electronics (the leads' carrier) and packs.</summary>
        public BuildTolerance BuildPlacement()
        {
            var packs = new int[Packs.Length];
            for (int k = 0; k < packs.Length; k++) packs[k] = Packs[k].Part;
            return new BuildTolerance { BottlePart = Payload.Part, CoilPart = Coil.Part, CoilHousingPart = Coil.Housing, WiringPart = PartIndex("electronics"), PackParts = packs };
        }

        /// <summary>The rotors' vortex rings at the published boundaries (VortexRingSpec), in the aero block's air.</summary>
        public VortexRingSpec BuildVortexRing() => new VortexRingSpec { AirDensity = Aero.AirDensity };

        /// <summary>The rotors' ground and ceiling effect and recirculation (GroundEffectSpec), in the aero block's air.</summary>
        public GroundEffectSpec BuildGroundEffect() => new GroundEffectSpec { AirDensity = Aero.AirDensity };

        /// <summary>Each rotor's own wake unsteadiness at the published levels (RotorWakeSpec, D-064), in the aero block's air.</summary>
        public RotorWakeSpec BuildRotorWake() => new RotorWakeSpec { AirDensity = Aero.AirDensity };

        /// <summary>The airframe's modes (AirframeModesSpec, p7b-airframe 1.4): each arm's tip mass from its corner's motor,
        /// prop and arm parts ("motor_rr", "prop_rr", "arm_rr", …), the payload's and the coil's parts (with its housing), and
        /// the camera at the file's lens.</summary>
        public AirframeModesSpec BuildModes()
        {
            var m = new AirframeModesSpec { PayloadPart = Payload.Part, CoilPart = Coil.Part, CoilHousingPart = Coil.Housing };
            if (CameraLens.HasValue) m.Camera = CameraLens.Value;
            string[] corners = { "rr", "fr", "rl", "fl" };
            for (int i = 0; i < 4; i++)
            {
                DronePart motor = Parts[PartIndex("motor_" + corners[i])], prop = Parts[PartIndex("prop_" + corners[i])];
                m.TipMass[i] = motor.Mass + prop.Mass + m.ArmTipShare * Parts[PartIndex("arm_" + corners[i])].Mass;
                // The arm's twist (ArmFlex, model 72): heights over the arm's mid-plane, its part's centre.
                double plane = Parts[PartIndex("arm_" + corners[i])].Position.Y;
                m.HubHeight[i] = Motors[i].Position.Y - plane;
                foreach (DronePart p in new[] { motor, prop })
                {
                    double h = p.Position.Y - plane;
                    m.TwistMoment[i] += p.Mass * h;
                    m.TwistInertia[i] += p.Mass * h * h + AcrossInertia(p);
                }
            }
            return m;
        }

        // A part's own inertia about a horizontal axis through its centre, kg·m²: an upright solid cylinder's m(3r² + l²)/12 (the
        // motors and the props, a prop the thin disc of its mean inertia), a box's about its x axis.
        static double AcrossInertia(in DronePart p) => p.Kind == PartKind.Cylinder
            ? p.Mass * (3 * p.Diameter * p.Diameter / 4 + p.Length * p.Length) / 12
            : p.Mass * (p.Size.Y * p.Size.Y + p.Size.Z * p.Size.Z) / 12;

        /// <summary>
        /// The rotors' flapping (RotorFlappingSpec) on the props' sheet, in the aero block's air: the radius and blades from
        /// the props; a blade's flap inertia from props.blade's table (PropBlade.BladeInertia, p7f-damage 1.2: the drone has
        /// one blade), or, for a file without the table, from the prop's part ("prop_rr") as a uniform rod, m/N_b·R²/3
        /// (derived, as the mass build's rod); the chord at 19 stations from 0.1 R to the tip, props.blade's (linear between its
        /// stations and past its last ones, w27-pilot-flight 1.3d), or, for a file without the table, linear through 18 mm at
        /// 0.1 R, 26 mm at 0.3 R and 8 mm at the tip (model 124's two-blade law); the angle there the props' helix less the
        /// zero-lift angle, the file's fit where it has one (ZeroLiftAngle, with ProfileDrag).
        /// </summary>
        public RotorFlappingSpec BuildFlapping()
        {
            double radius = Props.Diameter / 2, mass = 0;
            foreach (DronePart p in Parts)
                if (p.Name == "prop_rr") mass = p.Mass;
            var f = new RotorFlappingSpec
            {
                AirDensity = Aero.AirDensity, Radius = radius, Blades = Props.Blades,
                BladeInertia = Blade != null ? Blade.BladeInertia(radius) : mass / Props.Blades * radius * radius / 3,
                Stations = new double[19], Chords = new double[19], Angles = new double[19],
            };
            f.ZeroLiftAngle = ZeroLiftAngle ?? f.ZeroLiftAngle;
            f.ProfileDrag = ProfileDrag ?? f.ProfileDrag;
            for (int k = 0; k < 19; k++)
            {
                double x = 0.1 + 0.05 * k;
                f.Stations[k] = x;
                f.Chords[k] = Blade != null ? Blade.ChordAt(x) : x < 0.3 ? 0.018 + (x - 0.1) / 0.2 * 0.008 : 0.026 - (x - 0.3) / 0.7 * 0.018;
                if (Blade != null) f.Angles[k] = Blade.AngleAt(x) - f.ZeroLiftAngle;
            }
            f.SheetAngles = Blade != null;
            if (Blade == null) f.OnTheHelix(Props.Pitch);
            return f;
        }

        /// <summary>The rotors in each other's wake (RotorInterferenceSpec, p7b-airframe 1.3d) in the aero block's air: the radius from the
        /// props, the target disc weighted along the blade by the flapping's chord (the sheet's).</summary>
        public RotorInterferenceSpec BuildInterference()
        {
            RotorFlappingSpec f = BuildFlapping();
            return new RotorInterferenceSpec { AirDensity = Aero.AirDensity, Radius = f.Radius, Stations = f.Stations, Chords = f.Chords };
        }

        /// <summary>
        /// The flight's contact model at a loadout, with physics_materials.json's rows and hash (PhysicsMaterials.Parse)
        /// and surfaces.json's table (SurfaceTable.Parse; null for none, p7a-ground 1.1): each shape follows its part
        /// through BuildMass, so a part at 0 kg (legs off, no payload) has no shapes, a moved part's shapes move with it,
        /// and the payload's scale with it. Null when the file has no contacts block.
        /// </summary>
        public Contact.ContactSpec BuildContacts(in Loadout loadout, Contact.MaterialRow[] materials, ulong materialsHash, Contact.SurfaceTable surfaces = null)
        {
            if (Contacts == null) return null;
            if (materials == null) throw new ArgumentNullException(nameof(materials));
            MassModel model = BuildMass(loadout);
            Contact.ContactSpec c = Contacts.Clone();
            var shapes = new System.Collections.Generic.List<Contact.ContactShape>();
            foreach (Contact.ContactShape s in Contacts.Shapes)
            {
                DronePart file = Parts[s.Part], now = model.Part(s.Part);
                if (!(now.Mass > 0)) continue;
                double scale = file.Kind == PartKind.Box ? now.Size.X / file.Size.X : now.Length / file.Length;
                Contact.ContactShape placed = s;
                if (scale != 1 || now.Position.X != file.Position.X || now.Position.Y != file.Position.Y || now.Position.Z != file.Position.Z)
                {
                    placed.A = now.Position + (s.A - file.Position) * scale;
                    placed.B = now.Position + (s.B - file.Position) * scale;
                    placed.Radius = s.Radius * scale;
                    placed.HalfThickness = s.HalfThickness * scale;
                }
                shapes.Add(placed);
            }
            if (Blade != null) AddBlades(shapes, c);
            c.Shapes = shapes.ToArray();
            c.Motors = (MotorInternals[])Internals?.Clone(); // the bells (p7f-damage 1.5)
            c.LegStiffness = Legs.Stiffness;
            c.LegDamping = Legs.Damping;
            if (Legs.Tube != null)
            {
                // p7g-legs 1.2: the side give from the section (1.1's 262 N/m, derived), damped at the tube's own ζ = η/2 (its
                // published loss factor); the failure law with the legs on.
                c.LegSideStiffness = Legs.SideStiffness;
                c.LegSideDampingRatio = Legs.Tube.LossFactor / 2;
                // p7g-legs 1.3: the side give's parts, the axial load's softening and the crack flown (design 3).
                c.LegTubeSideStiffness = Legs.Tube.BendingStiffness;
                c.LegJawSideStiffness = Legs.Clamp.JawStiffness / (Legs.Tube.FreeLength * Legs.Tube.FreeLength);
                c.LegSwayLoad = SwayFactor * Legs.Tube.Modulus.Value * Legs.Tube.SecondMoment / (Legs.Tube.FreeLength * Legs.Tube.FreeLength);
                c.LegTubeAxialStiffness = Legs.Tube.AxialStiffness;
                // p7g-legs 1.4: the leg across its tube as a lever, γL = π²L/12 (derived from the two above).
                c.LegLeverLength = c.LegSwayLoad / c.LegTubeSideStiffness;
                // p7g-legs (model 54): the skid's frame fore and aft, its own lever the frame's sway load over its give. Four
                // separate legs have no frame (w17-four-legs design 5): each a cantilever both ways, 0 (one value both ways).
                if (Legs.TJoint != null)
                {
                    LegFrame frame = BuildLegFrame();
                    c.LegFrameSideStiffness = frame.SideStiffness;
                    c.LegFrameSwayLoad = frame.SwayLoad;
                    c.LegFrameLeverLength = frame.SwayLoad / frame.SideStiffness;
                }
                if (loadout.Legs) c.Legs = BuildLegDamage();
            }
            // w17-four-legs: a drone on four separate legs (the legs' build without T-joints) stands on their tips in the soil; a
            // drone on skids (drone_skids.json, model 105's, the kept audits' fixture) flies the half-skids' law (ContactSpec.LegTips).
            c.LegTips = Legs.Tube != null && Legs.TJoint == null;
            foreach (Contact.ContactShape s in c.Shapes)
                if (s.Role == Contact.ContactRole.Skid) c.LegTips = false;
            if (c.LegTips)
            {
                // The tip (design 1): each support is its leg's tip, a disc of the support's radius (legs.foot_radius_m) plugged by
                // the soil (assumed); the shaft above it the tube's outer diameter.
                c.TipRadius = Legs.FootRadius;
                c.ShaftDiameter = Legs.Tube.OuterDiameter;
            }
            c.Materials = (Contact.MaterialRow[])materials.Clone();
            c.MaterialsHash = materialsHash;
            c.Surfaces = surfaces?.Clone();
            // The blades' flap stiffness in a strike is the flapping's (p7f-damage design 5): one source for both.
            RotorFlappingSpec f = new RotorFlappingSpec();
            c.FlapFrequency = f.BendingFrequency;
            c.FlapSouthwell = f.Southwell;
            return c;
        }

        /// <summary>A resting blade's damping ratio, η/2 of glass-filled nylon's loss factor η ≈ 0.02 (assumed, inside the published
        /// 0.01–0.03 of PA66-GF30's tan δ at 23 °C; p7f-damage 1.3b).</summary>
        public const double BladeDampingRatio = 0.01;

        /// <summary>
        /// Each prop's blades as resting parts (p7f-damage 1.3b, design 16, D-082), after every other shape so the build's
        /// indices hold: per disc (in the shapes' order), per blade, per span segment (ContactSpec's BladeSegmentEnds, from the
        /// blade's root), its trailing and leading edge as a capsule of the segment's greatest half-thickness, so the pair spans
        /// the chord at its pitch (the planform's chord and twist, D-028). Placed at angle 0 here; ContactModel places them at
        /// the rotor's angle from the blade's state each Sense. Their mount is the disc's motor (its can's stiffness, in series
        /// with the blade's bending, ContactModel); the rest speed is the outer segment's radius over R·Dt (derived).
        /// </summary>
        void AddBlades(System.Collections.Generic.List<Contact.ContactShape> shapes, Contact.ContactSpec c)
        {
            double R = Props.Diameter / 2, root = Blade.Stations[0] - Blade.Span / 2;
            double[] ends = Contact.ContactSpec.BladeSegmentEnds;
            int discs = shapes.Count;
            string[] ids = { "rr", "fr", "rl", "fl" };
            double outer = 0;
            for (int i = 0; i < discs; i++)
            {
                Contact.ContactShape d = shapes[i];
                if (d.Role != Contact.ContactRole.Disc) continue;
                Contact.ContactShape mount = default;
                for (int j = 0; j < discs; j++)
                    if (shapes[j].Role == Contact.ContactRole.Body && Parts[shapes[j].Part].Name == "motor_" + ids[d.Corner]) mount = shapes[j];
                for (int b = 0; b < Props.Blades; b++)
                    for (int g = 0; g < ends.Length; g++)
                    {
                        double from = g == 0 ? root : ends[g - 1], to = ends[g], half = 0;
                        for (int k = 0; k < Blade.Stations.Length; k++)
                            if (Blade.Stations[k] + Blade.Span / 2 > from && Blade.Stations[k] - Blade.Span / 2 < to) half = DetMath.Max(half, Blade.Thickness[k] / 2);
                        if (g == ends.Length - 1) outer = half;
                        for (int e = 0; e < 2; e++)
                            shapes.Add(new Contact.ContactShape
                            {
                                Name = "blade_" + ids[d.Corner] + "_" + b + "_" + g + (e == 0 ? "_trailing" : "_leading"), Part = d.Part,
                                Role = Contact.ContactRole.Blade, Corner = d.Corner, Material = d.Material,
                                A = d.A + new Double3(from * R, 0, 0), B = d.A + new Double3(to * R, 0, 0), Radius = half,
                                Stiffness = mount.Stiffness, StiffnessUp = mount.StiffnessUp, DampingRatio = BladeDampingRatio,
                            });
                    }
            }
            c.BladeRestSpeed = outer / (R * FlightCore.Dt);
        }

        /// <summary>
        /// The legs' failure data (p7g-legs 1.2) from the legs block: each leg's part and T-joint ("tjoint_rr", …), its clamp's
        /// bottom edge ("clamp_rr"'s underside) and its foot (its T-joint's underside, the skid's) on the leg's axis, the tube,
        /// the clamp and the T-joint with their labelled strengths and bounds (1.1). Null for a file without the build. Four
        /// separate legs (w17-four-legs, no legs.tjoint): no T-joint, skid or sibling (−1), each foot its leg's tip.
        /// </summary>
        public Contact.LegDamageSpec BuildLegDamage()
        {
            if (Legs.Tube == null) return null;
            if (Legs.TJoint == null) return BuildTipLegDamage();
            string[] corners = { "rr", "fr", "rl", "fl" };
            var d = new Contact.LegDamageSpec
            {
                FreeLength = Legs.Tube.FreeLength, OuterDiameter = Legs.Tube.OuterDiameter, InnerDiameter = Legs.Tube.InnerDiameter,
                Modulus = Legs.Tube.Modulus.Value, CrackedFactor = Legs.Tube.CrackedStiffness,
                BoltDiameter = Legs.Clamp.BoltDiameter, GripLength = Legs.Clamp.GripLength,
                ScrewDiameter = Legs.TJoint.ScrewDiameter, SocketDiameter = Legs.TJoint.SocketDiameter,
                YieldStress = Legs.Tube.YieldStress, Elongation = Legs.Tube.Elongation, EdgeFactor = Legs.Clamp.EdgeFactor,
                ClampTorque = Legs.Clamp.Torque, NutFactor = Legs.Clamp.NutFactor, Friction = Legs.Clamp.Friction,
                TJointTorque = Legs.TJoint.Torque, Interlayer = Legs.TJoint.InterlayerStrength,
                StubStiffness = Legs.Clamp.MountSideStiffness, StubStiffnessUp = Legs.Clamp.MountStiffness,
            };
            for (int c = 0; c < 4; c++)
            {
                DronePart leg = Parts[Legs.Parts[c]], clamp = Parts[PartIndex("clamp_" + corners[c])];
                int tjoint = PartIndex("tjoint_" + corners[c]);
                DronePart joint = Parts[tjoint];
                d.Parts[c] = Legs.Parts[c];
                d.TJointParts[c] = tjoint;
                d.Clamp[c] = new Double3(leg.Position.X, clamp.Position.Y - clamp.Size.Y / 2, leg.Position.Z);
                d.Foot[c] = new Double3(leg.Position.X, joint.Position.Y - joint.Size.Y / 2, leg.Position.Z);
                d.SocketLever = joint.Size.Y;
                // p7g-legs 1.3: the skid through this leg's T-joint (the one on its side), its axis under the leg, and the leg
                // on the same skid.
                int skid = PartIndex(leg.Position.X >= 0 ? "skid_right" : "skid_left");
                d.SkidParts[c] = skid;
                d.Bore[c] = new Double3(leg.Position.X, Parts[skid].Position.Y, leg.Position.Z);
            }
            for (int c = 0; c < 4; c++)
                for (int k = 0; k < 4; k++)
                    if (k != c && d.SkidParts[k] == d.SkidParts[c]) d.Sibling[c] = k;
            d.AirDensity = Aero != null ? Aero.AirDensity : 0;
            // p7g-legs (model 54): the skid's frame fore and aft in the law (each frame leg yields at its clamp and its socket).
            LegFrame frame = BuildLegFrame();
            d.FrameTopShare = frame.TopShare;
            d.FrameJointShare = frame.JointShare;
            d.FrameSelfStiffness = frame.SelfStiffness;
            return d;
        }

        // Four separate legs (w17-four-legs design 5): each leg's part, its clamp's bottom edge and its foot, the tube's lower end (its
        // tip), on its axis; no T-joint, skid or sibling (−1), so nothing hangs and no frame; the T-joint's strengths unread.
        Contact.LegDamageSpec BuildTipLegDamage()
        {
            string[] corners = { "rr", "fr", "rl", "fl" };
            var d = new Contact.LegDamageSpec
            {
                FreeLength = Legs.Tube.FreeLength, OuterDiameter = Legs.Tube.OuterDiameter, InnerDiameter = Legs.Tube.InnerDiameter,
                Modulus = Legs.Tube.Modulus.Value, CrackedFactor = Legs.Tube.CrackedStiffness,
                BoltDiameter = Legs.Clamp.BoltDiameter, GripLength = Legs.Clamp.GripLength,
                YieldStress = Legs.Tube.YieldStress, Elongation = Legs.Tube.Elongation, EdgeFactor = Legs.Clamp.EdgeFactor,
                ClampTorque = Legs.Clamp.Torque, NutFactor = Legs.Clamp.NutFactor, Friction = Legs.Clamp.Friction,
                StubStiffness = Legs.Clamp.MountSideStiffness, StubStiffnessUp = Legs.Clamp.MountStiffness,
                Interlayer = Legs.Clamp.Interlayer, Play = Legs.Clamp.Play, FrictionKinetic = Legs.Clamp.FrictionKinetic,
            };
            for (int c = 0; c < 4; c++)
            {
                DronePart leg = Parts[Legs.Parts[c]], clamp = Parts[PartIndex("clamp_" + corners[c])], arm = Parts[PartIndex("arm_" + corners[c])];
                Double3 half = leg.Axis * (leg.Length / 2), tip = half.Y > 0 ? leg.Position - half : leg.Position + half;
                d.Parts[c] = Legs.Parts[c];
                d.TJointParts[c] = d.SkidParts[c] = d.Sibling[c] = -1;
                d.Clamp[c] = new Double3(leg.Position.X, clamp.Position.Y - clamp.Size.Y / 2, leg.Position.Z);
                d.Foot[c] = d.Bore[c] = new Double3(leg.Position.X, tip.Y, leg.Position.Z);
                // The printed socket as drawn (w26-contact-step 1.16, D-164): the clamp part's box, turned along its arm in plan as
                // drone.py's _clamp draws it (size_m's z along the arm, x across), so its section reads the drawing's own source.
                double ax = arm.Axis.X, az = arm.Axis.Z, plan = DetMath.Sqrt(ax * ax + az * az);
                d.SocketSize[c] = clamp.Size;
                d.SocketAxis[c] = new Double3(ax / plan, 0, az / plan);
            }
            d.AirDensity = Aero != null ? Aero.AirDensity : 0;
            return d;
        }

        /// <summary>The skid's frame fore and aft (DroneLegs.Frame, p7g-legs model 54) from the starboard skid's parts (the two skids
        /// are the sheet's mirror): the legs' spacing along it (leg_rr's and leg_fr's z) and the socket's depth, the T-joint's
        /// top to the skid's top in its bore.</summary>
        public LegFrame BuildLegFrame()
        {
            DronePart rear = Parts[PartIndex("leg_rr")], front = Parts[PartIndex("leg_fr")], joint = Parts[PartIndex("tjoint_rr")],
                skid = Parts[PartIndex("skid_right")];
            double spacing = DetMath.Abs(front.Position.Z - rear.Position.Z);
            double depth = joint.Position.Y + joint.Size.Y / 2 - (skid.Position.Y + skid.Diameter / 2);
            return Legs.Frame(spacing, depth);
        }

        /// <summary>The sway-buckling factor of a column fixed at one end and free to sway at the other, π²/4 (published: Euler's
        /// cantilever; Timoshenko and Gere): the free length's side give vanishes at π²EI/(4L²) (p7g-legs 1.3).</summary>
        public const double SwayFactor = 2.4674011002723395;

        // A part scaled uniformly by s about the middle of its face toward the arm plane: its sizes times s, and its
        // centre moved away from the plane by its half-extent along y times (s − 1). s = 1 leaves every bit as it was.
        static void ScaleAwayFromArmPlane(ref DronePart p, double s)
        {
            double half;
            if (p.Kind == PartKind.Box)
            {
                half = p.Size.Y / 2;
                p.Size = p.Size * s;
            }
            else
            {
                double ay = DetMath.Abs(p.Axis.Y);
                half = p.Length / 2 * ay + p.Diameter / 2 * DetMath.Sqrt(1 - ay * ay);
                p.Diameter *= s;
                p.Length *= s;
            }
            double away = half * (s - 1);
            if (p.Position.Y < 0) p.Position.Y -= away;
            else if (p.Position.Y > 0) p.Position.Y += away;
        }

        /// <summary>The index of the part named name, or −1.</summary>
        public int PartIndex(string name)
        {
            for (int i = 0; i < Parts.Length; i++)
                if (string.Equals(Parts[i].Name, name, StringComparison.Ordinal))
                    return i;
            return -1;
        }

        /// <summary>Reads and validates drone.json's text. Throws DroneSpecException listing every problem.</summary>
        public static DroneSpec Parse(string json)
        {
            JsonNode root;
            try
            {
                root = DetJson.Parse(json);
            }
            catch (FormatException e)
            {
                throw new DroneSpecException(new List<string> { e.Message });
            }
            var reader = new Reader();
            DroneSpec spec = reader.Read(root);
            if (reader.Problems.Count > 0) throw new DroneSpecException(reader.Problems);
            spec.ContentHash = HashText(json);
            return spec;
        }

        /// <summary>
        /// drone.json's identity: WorldHash's rule over the text's UTF-8 bytes, CR LF read as LF, so a CRLF and an LF
        /// checkout of one file hash alike and any other edit changes it.
        /// </summary>
        public static ulong HashText(string json) => WorldHash.HashFile(WorldHash.Offset, Encoding.UTF8.GetBytes(json), true);

        // The validator: it reads everything it can and records a problem for anything missing, misspelt, unlabelled or
        // out of range, so one run lists them all. A value that could not be read is NaN (or −1 for a part reference),
        // and the checks that depend on it stay quiet, so each fault is reported once.
        sealed class Reader
        {
            public readonly List<string> Problems = new List<string>();

            // True while reading the legs' block of a file that says what they are built of: every value needs its note.
            bool _notes;

            // Betaflight's Quad X corners and their sides (+x right, +z forward).
            static readonly string[] Corner = { "rear right", "front right", "rear left", "front left" };
            static readonly int[] Side = { +1, +1, -1, -1 }, End = { -1, +1, -1, +1 };

            void Fail(string path, string what) => Problems.Add(path + ": " + what);

            // While true (props.blade, motors[].internals: p7f-damage), a labelled value needs its note too.
            bool _noted;

            public DroneSpec Read(JsonNode root)
            {
                var spec = new DroneSpec
                {
                    Parts = new DronePart[0],
                    Motors = new DroneMotor[4],
                    Packs = new DronePack[2],
                    Legs = new DroneLegs { Parts = new int[0] },
                    LegsOff = new DroneLegsOff { Removed = new int[0], Moved = new int[0], MovedTo = new Double3[0] },
                    Coil = new DroneCoil { Part = -1 },
                    Payload = new DronePayload { Part = -1 },
                    Aero = new AeroSpec(),
                };
                const string top = "drone.json";
                if (!IsObject(root, top)) return spec;
                Members(root, top, "schema", "owner", "name", "bootstrap", "about", "fields",
                    "parts", "motors", "props", "packs", "legs", "legs_off", "coil", "payload", "camera", "stand", "aero", "contacts");

                JsonNode schema = Required(root, "schema", top);
                if (schema != null && !(schema.Kind == JsonKind.Number && schema.Number == Schema))
                    Fail(top + ".schema", "must be " + Schema);
                Text(root, "owner", top, null, true);
                Text(root, "about", top, null, true);
                JsonNode fields = root.Member("fields");
                if (fields != null && IsObject(fields, top + ".fields"))
                    for (int i = 0; i < fields.Items.Count; i++)
                        if (fields.Items[i].Kind != JsonKind.String && fields.Items[i].Kind != JsonKind.Object)
                            Fail(top + ".fields." + fields.Keys[i], "must describe the field in words");
                spec.Name = Text(root, "name", top, null);
                JsonNode bootstrap = Required(root, "bootstrap", top);
                if (bootstrap != null)
                {
                    if (bootstrap.Kind == JsonKind.Bool) spec.Bootstrap = bootstrap.Bool;
                    else Fail(top + ".bootstrap", "must be true or false");
                }

                JsonNode n;
                if ((n = Required(root, "parts", top)) != null) spec.Parts = ReadParts(n);
                if ((n = Required(root, "motors", top)) != null) ReadMotors(n, spec);
                if ((n = Required(root, "props", top)) != null) spec.Props = ReadProps(n, spec);
                if ((n = Required(root, "packs", top)) != null) ReadPacks(n, spec);
                if ((n = Required(root, "legs", top)) != null) ReadLegs(n, spec);
                if ((n = Required(root, "coil", top)) != null) spec.Coil = ReadCoil(n, spec);
                if ((n = Required(root, "payload", top)) != null) spec.Payload = ReadPayload(n, spec);
                if ((n = Required(root, "legs_off", top)) != null) ReadLegsOff(n, spec);
                if ((n = root.Member("camera")) != null && IsObject(n, "camera"))
                {
                    Members(n, "camera", "lens_m");
                    if (Vector(n, "lens_m", "camera", out Double3 lens))
                    {
                        spec.CameraLens = lens;
                        spec.CameraPosition = lens;
                    }
                }
                if ((n = Required(root, "stand", top)) != null) spec.Stand = ReadStand(n);
                if ((n = Required(root, "aero", top)) != null) ReadAero(n, spec);
                if ((n = root.Member("contacts")) != null) spec.Contacts = ReadContacts(n, spec);
                // A built drone on skids holds them in its T-joints (p7g-legs 1.1); four separate legs have none (w17-four-legs).
                if (spec.Legs.Tube != null && spec.Legs.TJoint == null && spec.Contacts != null)
                    foreach (Contact.ContactShape s in spec.Contacts.Shapes)
                        if (s.Role == Contact.ContactRole.Skid)
                        {
                            Fail("legs.tjoint", "missing (a drone on skids holds them in its T-joints)");
                            break;
                        }
                return spec;
            }

            static readonly string[] CornerIds = { "rr", "fr", "rl", "fl" };

            // After the parts, the motors, the props and the legs, which it checks against.
            Contact.ContactSpec ReadContacts(JsonNode p, DroneSpec spec)
            {
                var c = new Contact.ContactSpec();
                const string at = "contacts";
                if (!IsObject(p, at)) return c;
                Members(p, at, "margin_m", "crash_accel_m_s2", "impact_window_s", "impact_speed_m_s",
                    "friction_stiffness_ratio", "damping_mass_share", "ground_friction_static", "ground_friction_kinetic", "ring_segments", "shapes");
                c.Margin = Positive(p, "margin_m", at);
                c.CrashAccel = Positive(p, "crash_accel_m_s2", at);
                c.ImpactWindow = Positive(p, "impact_window_s", at);
                c.ImpactSpeed = Positive(p, "impact_speed_m_s", at);
                c.FrictionStiffnessRatio = Positive(p, "friction_stiffness_ratio", at);
                c.DampingMassShare = Positive(p, "damping_mass_share", at);
                c.GroundStaticFriction = NonNegative(p, "ground_friction_static", at);
                c.GroundKineticFriction = NonNegative(p, "ground_friction_kinetic", at);
                if (c.GroundKineticFriction > c.GroundStaticFriction) Fail(at + ".ground_friction_kinetic", "is above ground_friction_static");
                c.RingSegments = Count(p, "ring_segments", at, 6);
                JsonNode list = Required(p, "shapes", at);
                if (list == null || !IsArray(list, at + ".shapes", 1)) return c;
                c.Shapes = new Contact.ContactShape[list.Items.Count];
                for (int i = 0; i < c.Shapes.Length; i++)
                {
                    JsonNode s = list.Items[i];
                    string path = at + ".shapes[" + i + "]";
                    ref Contact.ContactShape shape = ref c.Shapes[i];
                    shape.Part = -1;
                    shape.Corner = -1;
                    if (!IsObject(s, path)) continue;
                    JsonNode nameNode = s.Member("name");
                    if (nameNode != null && nameNode.Kind == JsonKind.String) path += " (" + nameNode.Text + ")";
                    Members(s, path, "name", "part", "role", "corner", "material", "a_m", "b_m", "radius_m", "half_thickness_m",
                        "stiffness_n_per_m", "stiffness_up_n_per_m", "damping_ratio");
                    shape.Name = Text(s, "name", path, null);
                    for (int j = 0; j < i; j++)
                        if (shape.Name != null && string.Equals(c.Shapes[j].Name, shape.Name, StringComparison.Ordinal))
                            Fail(path + ".name", "is used twice");
                    shape.Part = PartRef(s, "part", path, spec);
                    string role = Text(s, "role", path, new[] { "support", "skid", "body", "disc" });
                    shape.Role = role == "support" ? Contact.ContactRole.Support : role == "skid" ? Contact.ContactRole.Skid
                        : role == "disc" ? Contact.ContactRole.Disc : Contact.ContactRole.Body;
                    shape.Material = Text(s, "material", path, ContactMaterials);
                    bool cornered = role == "support" || role == "skid" || role == "disc";
                    string corner = Text(s, "corner", path, CornerIds, !cornered);
                    if (corner != null && !cornered) Fail(path + ".corner", "only a support, a skid or a disc has a corner");
                    shape.Corner = corner == null ? -1 : System.Array.IndexOf(CornerIds, corner);
                    Vector(s, "a_m", path, out shape.A);
                    bool capsule = s.Member("b_m") != null;
                    if (capsule) Vector(s, "b_m", path, out shape.B);
                    else shape.B = shape.A;
                    if (capsule && role != "skid" && role != "body") Fail(path + ".b_m", "a support and a disc are points: a_m only");
                    if (!capsule && role == "skid") Fail(path + ".b_m", "a skid is a capsule: it needs b_m");
                    shape.Radius = Positive(s, "radius_m", path);
                    bool disc = role == "disc", body = role == "body";
                    if (disc) shape.HalfThickness = Positive(s, "half_thickness_m", path);
                    else if (s.Member("half_thickness_m") != null) Fail(path + ".half_thickness_m", "only a disc has a thickness");
                    if (body)
                    {
                        shape.Stiffness = Positive(s, "stiffness_n_per_m", path);
                        shape.StiffnessUp = s.Member("stiffness_up_n_per_m") != null ? Positive(s, "stiffness_up_n_per_m", path) : shape.Stiffness;
                        shape.DampingRatio = NonNegative(s, "damping_ratio", path);
                    }
                    else if (s.Member("stiffness_n_per_m") != null || s.Member("stiffness_up_n_per_m") != null || s.Member("damping_ratio") != null)
                        Fail(path + ".stiffness_n_per_m", "only a body shape has its own compliance: the legs carry supports and skids");
                    // The consistency drone.json's other blocks fix.
                    if (role == "support" && !double.IsNaN(shape.Radius) && shape.Radius != spec.Legs.FootRadius)
                        Fail(path + ".radius_m", "a support is the foot: legs.foot_radius_m");
                    if (disc && shape.Corner >= 0)
                    {
                        Double3 hub = spec.Motors[shape.Corner].Position;
                        if (!(shape.A.X == hub.X && shape.A.Y == hub.Y && shape.A.Z == hub.Z)) Fail(path + ".a_m", "a disc sits at its motor's position_m");
                        if (!double.IsNaN(shape.Radius) && shape.Radius != spec.Props.Diameter / 2) Fail(path + ".radius_m", "a disc is the flown prop: props.diameter_m / 2");
                    }
                }
                return c;
            }

            DronePart[] ReadParts(JsonNode list)
            {
                if (!IsArray(list, "parts", 1)) return new DronePart[0];
                var parts = new DronePart[list.Items.Count];
                for (int i = 0; i < parts.Length; i++)
                {
                    JsonNode p = list.Items[i];
                    string path = "parts[" + i + "]";
                    ref DronePart part = ref parts[i];
                    part.Mass = double.NaN;
                    if (!IsObject(p, path)) continue;
                    JsonNode nameNode = p.Member("name");
                    if (nameNode != null && nameNode.Kind == JsonKind.String) path += " (" + nameNode.Text + ")";
                    Members(p, path, "name", "kind", "material", "mass_kg", "position_m", "size_m", "diameter_m", "length_m", "axis");

                    part.Name = Text(p, "name", path, null);
                    for (int j = 0; j < i; j++)
                        if (part.Name != null && string.Equals(parts[j].Name, part.Name, StringComparison.Ordinal))
                            Fail(path + ".name", "is used twice");
                    string kind = Text(p, "kind", path, new[] { "box", "cylinder" });
                    part.Material = Text(p, "material", path, Materials);
                    part.Mass = Positive(p, "mass_kg", path);
                    Vector(p, "position_m", path, out part.Position);
                    if (kind == "box")
                    {
                        part.Kind = PartKind.Box;
                        if (Vector(p, "size_m", path, out part.Size) && !(part.Size.X > 0 && part.Size.Y > 0 && part.Size.Z > 0))
                            Fail(path + ".size_m", "every extent must be above 0");
                        foreach (string other in new[] { "diameter_m", "length_m", "axis" })
                            if (p.Member(other) != null) Fail(path + "." + other, "a box has size_m only");
                    }
                    else if (kind == "cylinder")
                    {
                        part.Kind = PartKind.Cylinder;
                        part.Diameter = Positive(p, "diameter_m", path);
                        part.Length = Positive(p, "length_m", path);
                        if (Vector(p, "axis", path, out Double3 axis))
                        {
                            double norm = axis.Length();
                            if (norm > 0) part.Axis = axis * (1 / norm);
                            else Fail(path + ".axis", "must not be zero");
                        }
                        if (p.Member("size_m") != null) Fail(path + ".size_m", "a cylinder has diameter_m, length_m and axis");
                    }
                }
                return parts;
            }

            // After the parts, which the internals check against.
            void ReadMotors(JsonNode list, DroneSpec spec)
            {
                DroneMotor[] motors = spec.Motors;
                if (!IsArray(list, "motors", 4)) return;
                if (list.Items.Count != 4) Fail("motors", "a quad has 4 motors, in Betaflight's Quad X order");
                var spins = new string[4];
                int withInternals = 0;
                for (int i = 0; i < 4 && i < list.Items.Count; i++)
                {
                    JsonNode m = list.Items[i];
                    string path = "motors[" + i + "] (" + Corner[i] + ")";
                    if (!IsObject(m, path)) continue;
                    Members(m, path, "position_m", "spin", "kv_rpm_per_v", "resistance_ohm", "no_load_current_a",
                        "rotor_inertia_kg_m2", "magnet_poles", "esc_tau_s", "esc_current_limit_a", "esc_disarm", "internals");
                    ref DroneMotor motor = ref motors[i];
                    if (Vector(m, "position_m", path, out motor.Position)) AtCorner(motor.Position, i, path + ".position_m");
                    spins[i] = Text(m, "spin", path, new[] { "cw", "ccw" });
                    motor.Clockwise = spins[i] == "cw";
                    motor.Kv = Positive(m, "kv_rpm_per_v", path);
                    motor.Resistance = Positive(m, "resistance_ohm", path);
                    motor.NoLoadCurrent = NonNegative(m, "no_load_current_a", path);
                    motor.RotorInertia = Positive(m, "rotor_inertia_kg_m2", path);
                    motor.MagnetPoles = Count(m, "magnet_poles", path, 2);
                    if (motor.MagnetPoles % 2 != 0) Fail(path + ".magnet_poles", "poles come in pairs");
                    motor.EscTau = Positive(m, "esc_tau_s", path);
                    motor.EscCurrentLimit = LimitOrNone(m, "esc_current_limit_a", path);
                    motor.EscDisarm = DisarmOf(m, path);
                    JsonNode internals = m.Member("internals");
                    if (internals == null) continue;
                    if (spec.Internals == null) spec.Internals = new MotorInternals[4];
                    spec.Internals[i] = ReadInternals(internals, path + ".internals", motor, spec, i);
                    withInternals++;
                }
                if (withInternals != 0 && withInternals != list.Items.Count) Fail("motors", "internals go on all four motors or on none");
                for (int i = 1; i < 4; i++)
                    if (motors[i].EscDisarm != motors[0].EscDisarm) { Fail("motors", "esc_disarm is the same on all four motors: the 4-in-1 runs one firmware"); break; }
                // The diagonal pairs spin alike and the two pairs oppositely, so the rotor torques cancel at hover.
                if (System.Array.IndexOf(spins, null) < 0
                    && !(spins[0] == spins[3] && spins[1] == spins[2] && spins[0] != spins[1]))
                    Fail("motors", "the diagonal pairs must spin alike and the two pairs oppositely");
            }

            // A motor's internals (p7f-damage design 8, 9), every value with its note, checked against its corner's motor part
            // ("motor_rr", …) where the file has one: the bell inside the motor's height, the hub at position_m over its base.
            MotorInternals ReadInternals(JsonNode n, string path, in DroneMotor motor, DroneSpec spec, int corner)
            {
                var x = new MotorInternals();
                if (!IsObject(n, path)) return x;
                _noted = true;
                Members(n, path, "bell_band_m", "can_thickness_m", "can_yield_pa", "back_iron_thickness_m", "back_iron_yield_pa", "gap_m",
                    "magnet_thickness_m", "magnet_remanence_t", "magnet_relative_permeability", "shaft_diameter_m", "shaft_yield_pa",
                    "shaft_ultimate_pa", "hub_height_m", "bearing_heights_m", "bearing_static_rating_n", "bearing_dynamic_rating_n",
                    "bearing_balls", "bearing_ball_diameter_m", "bearing_pitch_diameter_m", "stator_band_m", "stator_diameter_m", "can_modulus_pa",
                    "back_iron_modulus_pa", "shaft_modulus_pa", "bell_mass_kg", "bell_centre_height_m",
                    "winding_resistance_ohm", "winding_copper_mass_kg", "winding_to_stator_w_per_k", "end_turn_area_m2", "end_turn_diameter_m",
                    "stator_slots", "insulation_rating_c", "insulation_breakdown_c", "magnet_max_temperature_c",
                    "magnet_remanence_coefficient_per_k", "bell_emissivity", "open_area_m2");
                Pair(n, "bell_band_m", path, out x.BellFrom, out x.BellTo);
                Pair(n, "stator_band_m", path, out x.StatorFrom, out x.StatorTo);
                if (x.StatorFrom < x.BellFrom || x.StatorTo > x.BellTo) Fail(path + ".stator_band_m", "lies inside the bell's band");
                x.StatorDiameter = Positive(n, "stator_diameter_m", path);
                x.CanModulus = Positive(n, "can_modulus_pa", path);
                x.BackIronModulus = Positive(n, "back_iron_modulus_pa", path);
                x.CanThickness = Positive(n, "can_thickness_m", path);
                x.CanYield = Positive(n, "can_yield_pa", path);
                x.BackIronThickness = Positive(n, "back_iron_thickness_m", path);
                x.BackIronYield = Positive(n, "back_iron_yield_pa", path);
                x.Gap = Positive(n, "gap_m", path);
                x.MagnetThickness = Positive(n, "magnet_thickness_m", path);
                x.MagnetRemanence = Positive(n, "magnet_remanence_t", path);
                x.MagnetPermeability = Positive(n, "magnet_relative_permeability", path);
                if (x.MagnetPermeability < 1) Fail(path + ".magnet_relative_permeability", "a magnet's recoil permeability is at least 1");
                x.ShaftDiameter = Positive(n, "shaft_diameter_m", path);
                x.ShaftYield = Positive(n, "shaft_yield_pa", path);
                x.ShaftUltimate = Positive(n, "shaft_ultimate_pa", path);
                if (x.ShaftUltimate < x.ShaftYield) Fail(path + ".shaft_ultimate_pa", "is below shaft_yield_pa");
                x.ShaftModulus = Positive(n, "shaft_modulus_pa", path);
                x.BellMass = Positive(n, "bell_mass_kg", path);
                x.BellCentre = Positive(n, "bell_centre_height_m", path);
                x.HubHeight = Positive(n, "hub_height_m", path);
                Pair(n, "bearing_heights_m", path, out x.LowerBearingHeight, out x.UpperBearingHeight);
                if (x.UpperBearingHeight >= x.HubHeight) Fail(path + ".bearing_heights_m", "the bearings sit below the prop's hub");
                x.BearingStaticRating = Positive(n, "bearing_static_rating_n", path);
                x.BearingDynamicRating = Positive(n, "bearing_dynamic_rating_n", path);
                x.BearingBalls = Count(n, "bearing_balls", path, 3);
                x.BallDiameter = Positive(n, "bearing_ball_diameter_m", path);
                x.PitchDiameter = Positive(n, "bearing_pitch_diameter_m", path);
                if (x.BallDiameter >= x.PitchDiameter) Fail(path + ".bearing_ball_diameter_m", "a ball is smaller than its set's pitch diameter");
                if (x.BellCentre < x.BellFrom || x.BellCentre > x.BellTo) Fail(path + ".bell_centre_height_m", "lies inside the bell's band");
                // p7f-damage 1.6b: the motor's heat.
                x.WindingResistance = Positive(n, "winding_resistance_ohm", path);
                if (x.WindingResistance >= motor.Resistance) Fail(path + ".winding_resistance_ohm", "is below the chain's resistance_ohm");
                x.CopperMass = Positive(n, "winding_copper_mass_kg", path);
                x.WindingConductance = Positive(n, "winding_to_stator_w_per_k", path);
                x.EndTurnArea = Positive(n, "end_turn_area_m2", path);
                x.EndTurnDiameter = Positive(n, "end_turn_diameter_m", path);
                x.StatorSlots = Count(n, "stator_slots", path, 3);
                if (x.StatorSlots % 3 != 0) Fail(path + ".stator_slots", "three phases share the slots");
                x.InsulationRating = Positive(n, "insulation_rating_c", path);
                x.InsulationBreakdown = Positive(n, "insulation_breakdown_c", path);
                if (x.InsulationBreakdown <= x.InsulationRating) Fail(path + ".insulation_breakdown_c", "is above insulation_rating_c");
                x.MagnetMaxTemperature = Positive(n, "magnet_max_temperature_c", path);
                x.RemanenceCoefficient = Number(n, "magnet_remanence_coefficient_per_k", path);
                if (!(x.RemanenceCoefficient < 0)) Fail(path + ".magnet_remanence_coefficient_per_k", "a magnet's remanence falls with heat");
                x.Emissivity = Positive(n, "bell_emissivity", path);
                if (x.Emissivity > 1) Fail(path + ".bell_emissivity", "is at most 1");
                x.OpenArea = Positive(n, "open_area_m2", path);
                _noted = false;
                int part = spec.PartIndex("motor_" + CornerIds[corner]);
                if (part < 0) return x;
                DronePart p = spec.Parts[part];
                x.MotorMass = p.Mass;
                if (!(x.MotorMass > x.CopperMass + x.BellMass)) Fail(path + ".winding_copper_mass_kg", "the copper and the bell weigh less than the motor part");
                double baseY = p.Position.Y - p.Length / 2;
                if (x.BellTo > p.Length) Fail(path + ".bell_band_m", "runs past the motor part's " + p.Length + " m");
                if (DetMath.Abs(motor.Position.Y - baseY - x.HubHeight) > 1e-9)
                    Fail(path + ".hub_height_m", "must be position_m over the motor part's base, " + (motor.Position.Y - baseY) + " m");
                // The radial room (p7f-damage 1.5): the can, the back iron, the magnet and the gap fill the part's radius to the stator.
                double room = p.Diameter / 2 - x.CanThickness - x.BackIronThickness - x.MagnetThickness - x.Gap;
                if (DetMath.Abs(room - x.StatorDiameter / 2) > 1e-9)
                    Fail(path + ".stator_diameter_m", "the can, back iron, magnet and gap leave a stator of " + 2 * room + " m in the motor part");
                return x;
            }

            DroneProps ReadProps(JsonNode p, DroneSpec spec)
            {
                var props = new DroneProps();
                if (!IsObject(p, "props")) return props;
                Members(p, "props", "diameter_m", "blades", "pitch_m", "k_t_n_per_rad2_s2", "kappa_m", "reference_rpm",
                    "static_rpm", "static_thrust_ratio", "static_torque_ratio",
                    "inflow_advance_ratio", "inflow_thrust_ratio", "inflow_torque_ratio", "h_force_n_per_m_s", "blade");
                props.Diameter = Positive(p, "diameter_m", "props");
                props.Blades = Count(p, "blades", "props", 2);
                if (props.Blades > BladeStrikes.PerRotor) Fail("props.blades", "the step's record has slots for " + BladeStrikes.PerRotor + " blades a prop (BladeStrikes)");
                props.Pitch = Positive(p, "pitch_m", "props");
                props.ThrustCoefficient = Positive(p, "k_t_n_per_rad2_s2", "props");
                props.TorqueRatio = Positive(p, "kappa_m", "props");
                props.ReferenceRpm = Positive(p, "reference_rpm", "props");
                props.StaticRpm = Numbers(p, "static_rpm", "props", 2);
                props.StaticThrustRatio = Numbers(p, "static_thrust_ratio", "props", 2);
                props.StaticTorqueRatio = Numbers(p, "static_torque_ratio", "props", 2);
                props.InflowAdvanceRatio = Numbers(p, "inflow_advance_ratio", "props", 2);
                props.InflowThrustRatio = Numbers(p, "inflow_thrust_ratio", "props", 2);
                props.InflowTorqueRatio = Numbers(p, "inflow_torque_ratio", "props", 2);
                props.HForce = NonNegative(p, "h_force_n_per_m_s", "props");
                Curve("props.static", props.StaticRpm, props.StaticThrustRatio, props.StaticTorqueRatio, false);
                Curve("props.inflow", props.InflowAdvanceRatio, props.InflowThrustRatio, props.InflowTorqueRatio, true);
                // The ratios are 1 where k_T and κ hold: at the reference rpm, and static (J = 0).
                if (props.StaticRpm.Length > 1 && props.StaticRpm.Length == props.StaticThrustRatio.Length
                    && props.StaticRpm.Length == props.StaticTorqueRatio.Length && !double.IsNaN(props.ReferenceRpm))
                {
                    int at = System.Array.IndexOf(props.StaticRpm, props.ReferenceRpm);
                    if (at < 0) Fail("props.reference_rpm", "must be one of static_rpm's points");
                    else if (props.StaticThrustRatio[at] != 1 || props.StaticTorqueRatio[at] != 1)
                        Fail("props.static_thrust_ratio", "both ratios must be 1 at the reference rpm");
                }
                if (props.InflowThrustRatio.Length > 0 && props.InflowTorqueRatio.Length > 0
                    && (props.InflowThrustRatio[0] != 1 || props.InflowTorqueRatio[0] != 1))
                    Fail("props.inflow_thrust_ratio", "both ratios must be 1 at J = 0, the static point");
                JsonNode blade = p.Member("blade");
                if (blade != null) spec.Blade = ReadBlade(blade, props, spec);
                return props;
            }

            // One blade as a structure (p7f-damage design 1), every value with its note: equal spans whose last ends at the
            // tip, sections thinner than their chords, and the blades and the hub weighing the prop part ("prop_rr") within 0.1 g.
            PropBlade ReadBlade(JsonNode n, in DroneProps props, DroneSpec spec)
            {
                const string at = "props.blade";
                var b = new PropBlade { Stations = new double[0], Chord = new double[0], Thickness = new double[0], SectionAngle = new double[0], Fill = new double[0] };
                if (!IsObject(n, at)) return b;
                _noted = true;
                int before = Problems.Count;
                Members(n, at, "stations_r_over_r", "chord_m", "thickness_m", "section_angle_rad", "fill", "root_mass_kg", "hub_diameter_m",
                    "hub_thickness_m", "hub_bore_m", "moisture", "density_kg_m3", "flexural_modulus_pa", "flexural_strength_pa", "crush_strength_pa",
                    "fracture_energy_j_per_m2", "proportional_limit", "hardness_pa", "zero_lift_angle_rad", "profile_drag", "leading_edge_m", "trailing_edge_m");
                b.Stations = Numbers(n, "stations_r_over_r", at, 2);
                b.Chord = Numbers(n, "chord_m", at, 2);
                b.Thickness = Numbers(n, "thickness_m", at, 2);
                b.SectionAngle = Numbers(n, "section_angle_rad", at, 2);
                b.Fill = Numbers(n, "fill", at, 2);
                int count = b.Stations.Length;
                if (b.Chord.Length != count || b.Thickness.Length != count || b.SectionAngle.Length != count || b.Fill.Length != count)
                    Fail(at, "chord_m, thickness_m, section_angle_rad and fill need one value per station");
                else
                    for (int k = 0; k < count; k++)
                    {
                        if (!(b.Thickness[k] > 0 && b.Thickness[k] < b.Chord[k])) Fail(at + ".thickness_m", "station " + k + " is not thinner than its chord, above 0");
                        if (!(b.Fill[k] > 0 && b.Fill[k] <= 1)) Fail(at + ".fill", "station " + k + " fills 0–1 of its chord × thickness");
                    }
                if (count >= 2)
                {
                    double span = b.Span;
                    for (int k = 1; k < count; k++)
                        if (!(DetMath.Abs(b.Stations[k] - b.Stations[k - 1] - span) <= 1e-9)) Fail(at + ".stations_r_over_r", "the spans must be equal and increase");
                    if (!(b.Stations[0] - span / 2 > 0)) Fail(at + ".stations_r_over_r", "the root is outside the shaft, above 0");
                    if (!(DetMath.Abs(b.Stations[count - 1] + span / 2 - 1) <= 1e-9)) Fail(at + ".stations_r_over_r", "the last span ends at the tip, 1");
                }
                if (n.Member("leading_edge_m") != null || n.Member("trailing_edge_m") != null)
                {
                    spec.BladeLeadingEdge = Numbers(n, "leading_edge_m", at, 2);
                    spec.BladeTrailingEdge = Numbers(n, "trailing_edge_m", at, 2);
                    if (spec.BladeLeadingEdge.Length != count || spec.BladeTrailingEdge.Length != count) Fail(at + ".leading_edge_m", "the edges need one value per station");
                    else
                        for (int k = 0; k < count; k++)
                            if (!(spec.BladeLeadingEdge[k] > spec.BladeTrailingEdge[k])) Fail(at + ".leading_edge_m", "station " + k + "'s leading edge is not ahead of its trailing edge");
                }
                if (n.Member("root_mass_kg") != null) b.RootMass = Positive(n, "root_mass_kg", at);
                b.HubDiameter = Positive(n, "hub_diameter_m", at);
                b.HubThickness = Positive(n, "hub_thickness_m", at);
                b.HubBore = Positive(n, "hub_bore_m", at);
                if (b.HubBore >= b.HubDiameter) Fail(at + ".hub_bore_m", "is not inside the hub");
                JsonNode moisture = Labelled(n, "moisture", at);
                if (moisture != null)
                {
                    if (moisture.Kind == JsonKind.String && (moisture.Text == "dry" || moisture.Text == "conditioned")) b.Conditioned = moisture.Text == "conditioned";
                    else Fail(at + ".moisture.value", "must be \"dry\" or \"conditioned\"");
                }
                b.Density = Positive(n, "density_kg_m3", at);
                b.FlexuralModulus = Positive(n, "flexural_modulus_pa", at);
                b.FlexuralStrength = Positive(n, "flexural_strength_pa", at);
                b.CrushStrength = Positive(n, "crush_strength_pa", at);
                b.FractureEnergy = Positive(n, "fracture_energy_j_per_m2", at);
                b.ProportionalLimit = Positive(n, "proportional_limit", at);
                if (b.ProportionalLimit > 1) Fail(at + ".proportional_limit", "is a share of the flexural strength, at most 1");
                b.Hardness = Positive(n, "hardness_pa", at);
                if (n.Member("zero_lift_angle_rad") != null) spec.ZeroLiftAngle = Number(n, "zero_lift_angle_rad", at);
                if (n.Member("profile_drag") != null) spec.ProfileDrag = Positive(n, "profile_drag", at);
                _noted = false;
                int prop = spec.PartIndex("prop_rr");
                if (Problems.Count > before || prop < 0 || double.IsNaN(props.Diameter) || props.Blades < 1) return b;
                double mass = props.Blades * b.BladeMass(props.Diameter / 2) + b.HubMass, part = spec.Parts[prop].Mass;
                if (!(DetMath.Abs(mass - part) <= 1e-4))
                    Fail(at + ".thickness_m", "the blades and the hub weigh " + mass * 1000 + " g, not the prop part's " + part * 1000 + " g (within 0.1 g)");
                return b;
            }

            // A curve's points: increasing x (from 0 for the advance ratio) and non-negative ratios, one per point.
            void Curve(string path, double[] x, double[] thrust, double[] torque, bool fromZero)
            {
                if (thrust.Length != x.Length || torque.Length != x.Length)
                {
                    Fail(path, "the ratios need one value per point");
                    return;
                }
                for (int k = 0; k < x.Length; k++)
                {
                    if (k > 0 && !(x[k] > x[k - 1])) Fail(path, "the points must increase");
                    if (!(thrust[k] >= 0 && torque[k] >= 0)) Fail(path, "a ratio is not negative");
                }
                if (x.Length > 0 && (fromZero ? x[0] != 0 : !(x[0] > 0))) Fail(path, fromZero ? "the advance ratio starts at 0" : "rpm is above 0");
            }

            void ReadPacks(JsonNode list, DroneSpec spec)
            {
                if (!IsArray(list, "packs", 2)) return;
                if (list.Items.Count != 2) Fail("packs", "the drone carries two packs (PHB-03)");
                for (int i = 0; i < 2 && i < list.Items.Count; i++)
                {
                    JsonNode p = list.Items[i];
                    string path = "packs[" + i + "]";
                    var pack = spec.Packs[i] = new DronePack { Part = -1, Ocv = new double[0] };
                    if (!IsObject(p, path)) continue;
                    Members(p, path, "part", "series", "parallel", "cell_capacity_ah", "r_cell_ohm", "ocv_v", "cell");
                    pack.Part = PartRef(p, "part", path, spec);
                    if (i == 1 && pack.Part >= 0 && pack.Part == spec.Packs[0].Part) Fail(path + ".part", "both packs name one part");
                    pack.Series = Count(p, "series", path, 1);
                    pack.Parallel = Count(p, "parallel", path, 1);
                    pack.CellCapacity = Positive(p, "cell_capacity_ah", path);
                    pack.CellResistance = Positive(p, "r_cell_ohm", path);
                    pack.Ocv = Numbers(p, "ocv_v", path, 2);
                    for (int k = 0; k < pack.Ocv.Length; k++)
                    {
                        if (!(pack.Ocv[k] >= 2.5 && pack.Ocv[k] <= 4.4))
                            Fail(path + ".ocv_v", "a Li-ion cell's voltage is 2.5–4.4 V, not " + pack.Ocv[k]);
                        if (k > 0 && pack.Ocv[k] < pack.Ocv[k - 1])
                            Fail(path + ".ocv_v", "the voltage must not fall as the charge rises");
                    }
                    JsonNode cell = p.Member("cell");
                    if (cell != null) pack.Cell = ReadCell(cell, path + ".cell");
                }
                if (list.Items.Count == 2 && (spec.Packs[0].Cell == null) != (spec.Packs[1].Cell == null))
                    Fail("packs", "both packs carry a cell block, or neither");
            }

            // A pack's cell block (w26-air-and-battery 1.2, design 2.9), every value with its note: the tables on one grid of states of
            // charge from 0 to 1, the temperature law's shares summing to 1, the pack's surface and its share under the discs.
            CellSpec ReadCell(JsonNode n, string path)
            {
                var c = new CellSpec { Soc = new double[0], Ocv = new double[0], R0 = new double[0], R1 = new double[0], R2 = new double[0],
                    TemperatureLaw = new double[0], Entropy = new double[0] };
                if (!IsObject(n, path)) return c;
                _noted = true;
                Members(n, path, "reference_temperature_c", "soc", "ocv_v", "r0_ohm", "r1_ohm", "r2_ohm", "c1_f", "c2_f", "temperature_law",
                    "entropy_v_per_k", "cell_mass_kg", "specific_heat_j_per_kg_k", "surface_m2", "width_m", "wash_share", "wash_speed_ratio",
                    "emissivity", "wrap_resistance_m2_k_per_w");
                c.ReferenceTemperature = Number(n, "reference_temperature_c", path);
                if (!double.IsNaN(c.ReferenceTemperature) && !(c.ReferenceTemperature > -50 && c.ReferenceTemperature < 80))
                    Fail(path + ".reference_temperature_c", "a cell's data is taken between −50 and 80 °C");
                c.Soc = Numbers(n, "soc", path, 2);
                for (int k = 0; k < c.Soc.Length; k++)
                    if (!(c.Soc[k] >= 0 && c.Soc[k] <= 1) || (k > 0 && !(c.Soc[k] > c.Soc[k - 1])))
                        Fail(path + ".soc", "states of charge from 0 to 1, increasing");
                if (c.Soc.Length >= 2 && !(c.Soc[0] == 0 && c.Soc[c.Soc.Length - 1] == 1)) Fail(path + ".soc", "the grid runs from 0 to 1");
                c.Ocv = OnGrid(n, "ocv_v", path, c.Soc);
                for (int k = 0; k < c.Ocv.Length; k++)
                {
                    if (!(c.Ocv[k] >= 2.5 && c.Ocv[k] <= 4.4)) Fail(path + ".ocv_v", "a Li-ion cell's voltage is 2.5–4.4 V, not " + c.Ocv[k]);
                    if (k > 0 && c.Ocv[k] < c.Ocv[k - 1]) Fail(path + ".ocv_v", "the voltage must not fall as the charge rises");
                }
                c.R0 = Resistances(n, "r0_ohm", path, c.Soc);
                c.R1 = Resistances(n, "r1_ohm", path, c.Soc);
                c.R2 = Resistances(n, "r2_ohm", path, c.Soc);
                c.C1 = Positive(n, "c1_f", path);
                c.C2 = Positive(n, "c2_f", path);
                c.TemperatureLaw = Numbers(n, "temperature_law", path, 5);
                double[] law = c.TemperatureLaw;
                if (law.Length != 5) Fail(path + ".temperature_law", "five numbers: f_e, f_i, B_i (K), f_c, B_c (K)");
                else if (!(law[0] >= 0 && law[1] >= 0 && law[3] >= 0 && law[2] >= 0 && law[4] >= 0 && DetMath.Abs(law[0] + law[1] + law[3] - 1) <= 1e-9))
                    Fail(path + ".temperature_law", "the three shares are from 0 and sum to 1, the activation temperatures from 0");
                c.Entropy = OnGrid(n, "entropy_v_per_k", path, c.Soc);
                for (int k = 0; k < c.Entropy.Length; k++)
                    if (!(DetMath.Abs(c.Entropy[k]) <= 1e-3)) Fail(path + ".entropy_v_per_k", "a cell's dU/dT is within ±1 mV/K, not " + c.Entropy[k]);
                c.CellMass = Positive(n, "cell_mass_kg", path);
                c.SpecificHeat = Positive(n, "specific_heat_j_per_kg_k", path);
                c.Surface = Positive(n, "surface_m2", path);
                c.Width = Positive(n, "width_m", path);
                c.WashShare = NonNegative(n, "wash_share", path);
                if (!(c.WashShare <= 1)) Fail(path + ".wash_share", "a share is 0–1");
                c.WashSpeedRatio = NonNegative(n, "wash_speed_ratio", path);
                if (!(c.WashSpeedRatio <= 2)) Fail(path + ".wash_speed_ratio", "the actuator disc's wash is at most 2 v_h");
                c.Emissivity = Positive(n, "emissivity", path);
                if (!(c.Emissivity <= 1)) Fail(path + ".emissivity", "an emissivity is at most 1");
                c.WrapResistance = NonNegative(n, "wrap_resistance_m2_k_per_w", path);
                _noted = false;
                return c;
            }

            // A table on the cell's grid of states of charge: one number at each.
            double[] OnGrid(JsonNode n, string key, string path, double[] soc)
            {
                double[] xs = Numbers(n, key, path, 2);
                if (xs.Length != soc.Length) Fail(path + "." + key, "one value at each of soc's " + soc.Length + " points");
                return xs.Length == soc.Length ? xs : new double[soc.Length];
            }

            double[] Resistances(JsonNode n, string key, string path, double[] soc)
            {
                double[] xs = OnGrid(n, key, path, soc);
                for (int k = 0; k < xs.Length; k++)
                    if (!(xs[k] > 0 && xs[k] < 1)) Fail(path + "." + key, "a cell's resistance is above 0 and under 1 Ω, not " + xs[k]);
                return xs;
            }

            void ReadLegs(JsonNode p, DroneSpec spec)
            {
                DroneLegs legs = spec.Legs;
                if (!IsObject(p, "legs")) return;
                Members(p, "legs", "parts", "stiffness_n_per_m", "damping_n_s_per_m", "foot_radius_m", "tube", "clamp", "tjoint");
                // A block that says what the legs are built of carries a note on every value, its source (p7g-legs 1.1).
                bool built = p.Member("tube") != null || p.Member("clamp") != null || p.Member("tjoint") != null;
                _notes = built;
                JsonNode names = Required(p, "parts", "legs");
                if (names != null && IsArray(names, "legs.parts", 4))
                {
                    if (names.Items.Count != 4) Fail("legs.parts", "one leg per corner, 4, in Betaflight's Quad X order");
                    legs.Parts = new int[names.Items.Count];
                    for (int i = 0; i < legs.Parts.Length; i++)
                    {
                        string path = "legs.parts[" + i + "]";
                        legs.Parts[i] = -1;
                        JsonNode n = names.Items[i];
                        if (n.Kind != JsonKind.String) { Fail(path, "must name a part"); continue; }
                        int index = spec.PartIndex(n.Text);
                        if (index < 0) { Fail(path, "no part is named '" + n.Text + "'"); continue; }
                        if (System.Array.IndexOf(legs.Parts, index) >= 0) Fail(path, "names a leg twice");
                        legs.Parts[i] = index;
                        if (i < 4) AtCorner(spec.Parts[index].Position, i, path + " (" + n.Text + ")");
                    }
                }
                legs.Stiffness = Positive(p, "stiffness_n_per_m", "legs");
                legs.Damping = NonNegative(p, "damping_n_s_per_m", "legs");
                legs.FootRadius = Positive(p, "foot_radius_m", "legs");
                if (built)
                {
                    JsonNode n;
                    if ((n = Required(p, "tube", "legs")) != null) legs.Tube = ReadLegTube(n, "legs.tube");
                    if ((n = Required(p, "clamp", "legs")) != null) legs.Clamp = ReadLegClamp(n, "legs.clamp");
                    // The T-joints hold the skids (model 103's drone, drone_skids.json); four separate legs have none (w17-four-legs).
                    if ((n = p.Member("tjoint")) != null) legs.TJoint = ReadLegTJoint(n, "legs.tjoint");
                }
                _notes = false;
            }

            // The legs' build (p7g-legs 1.1): the materials a closed list, physics signing off additions.
            static readonly string[] TubeMaterials = { "pvc_u", "aluminium_6061_t6" }, PrintMaterials = { "petg_printed" };

            LegTube ReadLegTube(JsonNode p, string at)
            {
                var t = new LegTube();
                if (!IsObject(p, at)) return t;
                Members(p, at, "material", "outer_diameter_m", "inner_diameter_m", "free_length_m", "cracked_stiffness_factor", "loss_factor",
                    "modulus_pa", "modulus_bounds_pa", "yield_stress_pa", "yield_stress_bounds_pa", "ultimate_stress_pa", "ultimate_stress_bounds_pa",
                    "elongation_at_break", "elongation_at_break_bounds", "density_kg_m3", "density_bounds_kg_m3");
                t.Material = Text(p, "material", at, TubeMaterials);
                t.OuterDiameter = Positive(p, "outer_diameter_m", at);
                t.InnerDiameter = NonNegative(p, "inner_diameter_m", at);
                if (!double.IsNaN(t.InnerDiameter + t.OuterDiameter) && !(t.InnerDiameter < t.OuterDiameter))
                    Fail(at + ".inner_diameter_m", "must be below outer_diameter_m");
                t.FreeLength = Positive(p, "free_length_m", at);
                t.CrackedStiffness = Positive(p, "cracked_stiffness_factor", at);
                if (t.CrackedStiffness > 1) Fail(at + ".cracked_stiffness_factor", "a crack never stiffens the tube: at most 1");
                t.LossFactor = Positive(p, "loss_factor", at);
                t.Modulus = Bounded(p, "modulus_pa", "modulus_bounds_pa", at);
                t.YieldStress = Bounded(p, "yield_stress_pa", "yield_stress_bounds_pa", at);
                t.UltimateStress = Bounded(p, "ultimate_stress_pa", "ultimate_stress_bounds_pa", at);
                t.Elongation = Bounded(p, "elongation_at_break", "elongation_at_break_bounds", at);
                t.Density = Bounded(p, "density_kg_m3", "density_bounds_kg_m3", at);
                return t;
            }

            LegClamp ReadLegClamp(JsonNode p, string at)
            {
                var c = new LegClamp();
                if (!IsObject(p, at)) return c;
                Members(p, at, "material", "modulus_pa", "grip_length_m", "bolt_diameter_m", "mount_stiffness_n_per_m", "mount_side_stiffness_n_per_m",
                    "torque_n_m", "torque_bounds_n_m", "nut_factor", "nut_factor_bounds", "friction", "friction_bounds", "edge_stress_factor", "edge_stress_factor_bounds",
                    "play_rad", "play_bounds_rad", "interlayer_strength_pa", "interlayer_strength_bounds_pa", "friction_kinetic", "friction_kinetic_bounds");
                c.Material = Text(p, "material", at, PrintMaterials);
                c.Modulus = Positive(p, "modulus_pa", at);
                c.GripLength = Positive(p, "grip_length_m", at);
                c.BoltDiameter = Positive(p, "bolt_diameter_m", at);
                c.MountStiffness = Positive(p, "mount_stiffness_n_per_m", at);
                c.MountSideStiffness = Positive(p, "mount_side_stiffness_n_per_m", at);
                c.Torque = Bounded(p, "torque_n_m", "torque_bounds_n_m", at);
                c.NutFactor = Bounded(p, "nut_factor", "nut_factor_bounds", at);
                c.Friction = Bounded(p, "friction", "friction_bounds", at);
                c.EdgeFactor = Bounded(p, "edge_stress_factor", "edge_stress_factor_bounds", at);
                if (c.EdgeFactor.Min < 1) Fail(at + ".edge_stress_factor_bounds", "a stress raiser never lowers the stress: at least 1");
                // A printed socket (w17-four-legs): its play and its print's strength, each with its bounds.
                if (p.Member("play_rad") != null) c.Play = Bounded(p, "play_rad", "play_bounds_rad", at);
                if (p.Member("interlayer_strength_pa") != null) c.Interlayer = Bounded(p, "interlayer_strength_pa", "interlayer_strength_bounds_pa", at);
                // The socket's seat (w26-contact-step 1.2): its kinetic friction, never above the static.
                if (p.Member("friction_kinetic") != null)
                {
                    c.FrictionKinetic = Bounded(p, "friction_kinetic", "friction_kinetic_bounds", at);
                    if (c.FrictionKinetic.Value > c.Friction.Value) Fail(at + ".friction_kinetic", "is above friction");
                }
                return c;
            }

            LegTJoint ReadLegTJoint(JsonNode p, string at)
            {
                var j = new LegTJoint();
                if (!IsObject(p, at)) return j;
                Members(p, at, "material", "socket_outer_diameter_m", "skid_grip_length_m", "screw_diameter_m", "torque_n_m", "torque_bounds_n_m",
                    "interlayer_strength_pa", "interlayer_strength_bounds_pa");
                j.Material = Text(p, "material", at, PrintMaterials);
                j.SocketDiameter = Positive(p, "socket_outer_diameter_m", at);
                j.SkidGrip = Positive(p, "skid_grip_length_m", at);
                j.ScrewDiameter = Positive(p, "screw_diameter_m", at);
                j.Torque = Bounded(p, "torque_n_m", "torque_bounds_n_m", at);
                j.InterlayerStrength = Bounded(p, "interlayer_strength_pa", "interlayer_strength_bounds_pa", at);
                return j;
            }

            // A value above 0 and its bounds, [min, max] around it, both above 0.
            LegBound Bounded(JsonNode o, string key, string boundsKey, string path)
            {
                var b = new LegBound { Value = Positive(o, key, path), Min = double.NaN, Max = double.NaN };
                double[] mm = Numbers(o, boundsKey, path, 2);
                if (mm.Length == 0) return b;
                if (mm.Length != 2) { Fail(path + "." + boundsKey + ".value", "must be [min, max]"); return b; }
                b.Min = mm[0];
                b.Max = mm[1];
                if (!(b.Min > 0 && b.Min <= b.Max)) Fail(path + "." + boundsKey, "must be [min, max] with 0 < min ≤ max");
                else if (!double.IsNaN(b.Value) && !(b.Value >= b.Min && b.Value <= b.Max)) Fail(path + "." + boundsKey, "must hold " + key);
                return b;
            }

            DroneCoil ReadCoil(JsonNode p, DroneSpec spec)
            {
                var coil = new DroneCoil { Part = -1, Housing = -1 };
                if (!IsObject(p, "coil")) return coil;
                Members(p, "coil", "part", "housing", "spool_mass_kg", "fiber_mass_kg", "fiber_length_m");
                coil.Part = PartRef(p, "part", "coil", spec);
                if (p.Member("housing") != null)
                {
                    coil.Housing = PartRef(p, "housing", "coil", spec);
                    if (coil.Housing >= 0 && coil.Housing == coil.Part) Fail("coil.housing", "must be another part than the pack");
                }
                coil.SpoolMass = Positive(p, "spool_mass_kg", "coil");
                coil.FiberMass = Positive(p, "fiber_mass_kg", "coil");
                coil.FiberLength = Positive(p, "fiber_length_m", "coil");
                double m = coil.Part >= 0 ? spec.Parts[coil.Part].Mass : double.NaN;
                if (!double.IsNaN(m + coil.SpoolMass + coil.FiberMass) && !(m >= coil.SpoolMass && m <= coil.SpoolMass + coil.FiberMass))
                    Fail("coil", "the coil part's mass, " + m + " kg, is outside the empty spool and the full one");
                return coil;
            }

            DronePayload ReadPayload(JsonNode p, DroneSpec spec)
            {
                var payload = new DronePayload { Part = -1 };
                if (!IsObject(p, "payload")) return payload;
                Members(p, "payload", "part", "mass_min_kg", "mass_max_kg");
                payload.Part = PartRef(p, "part", "payload", spec);
                payload.MinMass = NonNegative(p, "mass_min_kg", "payload");
                payload.MaxMass = Positive(p, "mass_max_kg", "payload");
                if (payload.MaxMass < payload.MinMass) Fail("payload", "mass_max_kg is below mass_min_kg");
                double m = payload.Part >= 0 ? spec.Parts[payload.Part].Mass : double.NaN;
                if (!double.IsNaN(m + payload.MinMass + payload.MaxMass) && !(m >= payload.MinMass && m <= payload.MaxMass))
                    Fail("payload", "the payload part's mass, " + m + " kg, is outside the setting's range");
                return payload;
            }

            // After the legs, the coil and the payload, which it checks against.
            void ReadLegsOff(JsonNode p, DroneSpec spec)
            {
                DroneLegsOff off = spec.LegsOff;
                if (!IsObject(p, "legs_off")) return;
                Members(p, "legs_off", "removed", "moved");
                JsonNode removed = Required(p, "removed", "legs_off");
                if (removed != null && IsArray(removed, "legs_off.removed", 1))
                {
                    off.Removed = new int[removed.Items.Count];
                    for (int i = 0; i < off.Removed.Length; i++) off.Removed[i] = -1;
                    for (int i = 0; i < off.Removed.Length; i++)
                    {
                        string path = "legs_off.removed[" + i + "]";
                        JsonNode n = removed.Items[i];
                        if (n.Kind != JsonKind.String) { Fail(path, "must name a part"); continue; }
                        int index = spec.PartIndex(n.Text);
                        if (index < 0) { Fail(path, "no part is named '" + n.Text + "'"); continue; }
                        if (System.Array.IndexOf(off.Removed, index) >= 0) { Fail(path, "names a part twice"); continue; }
                        if (index == spec.Coil.Part || index == spec.Payload.Part)
                            Fail(path, "the coil and the payload are the loadout's to set, not the legs'");
                        off.Removed[i] = index;
                    }
                    foreach (int leg in spec.Legs.Parts)
                        if (leg >= 0 && System.Array.IndexOf(off.Removed, leg) < 0)
                            Fail("legs_off.removed", "must take off the leg '" + spec.Parts[leg].Name + "'");
                }
                JsonNode moved = Required(p, "moved", "legs_off");
                if (moved != null && IsObject(moved, "legs_off.moved"))
                {
                    int count = moved.Keys.Count;
                    off.Moved = new int[count];
                    off.MovedTo = new Double3[count];
                    for (int i = 0; i < count; i++)
                    {
                        string name = moved.Keys[i], path = "legs_off.moved." + name;
                        int index = off.Moved[i] = spec.PartIndex(name);
                        if (index < 0) Fail(path, "no part is named '" + name + "'");
                        else if (System.Array.IndexOf(off.Removed, index) >= 0) Fail(path, "is removed as well");
                        Vector(moved, name, "legs_off.moved", out off.MovedTo[i]);
                    }
                }
            }

            DroneStand ReadStand(JsonNode p)
            {
                var stand = new DroneStand();
                if (!IsObject(p, "stand")) return stand;
                Members(p, "stand", "material", "post_radius_m", "post_height_m", "post_diameter_m", "mass_kg");
                stand.Material = Text(p, "material", "stand", Materials);
                stand.PostRadius = Positive(p, "post_radius_m", "stand");
                stand.PostHeight = Positive(p, "post_height_m", "stand");
                stand.PostDiameter = Positive(p, "post_diameter_m", "stand");
                stand.Mass = Positive(p, "mass_kg", "stand");
                return stand;
            }

            // After the coil, whose part carries the coil's own drag.
            void ReadAero(JsonNode p, DroneSpec spec)
            {
                AeroSpec aero = spec.Aero;
                aero.CoilPart = spec.Coil.Housing >= 0 ? spec.Coil.Housing : spec.Coil.Part;
                if (!IsObject(p, "aero")) return;
                Members(p, "aero", "air_density_kg_m3", "body_area_m2", "body_center_of_pressure_m", "drag_coefficient", "hull");
                aero.AirDensity = Positive(p, "air_density_kg_m3", "aero");
                if (Vector(p, "body_area_m2", "aero", out aero.BodyArea)
                    && !(aero.BodyArea.X > 0 && aero.BodyArea.Y > 0 && aero.BodyArea.Z > 0))
                    Fail("aero.body_area_m2", "every silhouette must be above 0");
                Vector(p, "body_center_of_pressure_m", "aero", out aero.BodyCenterOfPressure);
                aero.DragCoefficient = Positive(p, "drag_coefficient", "aero");
                if (p.Member("hull") != null) ReadHull(p.Member("hull"), aero);
                if (aero.CoilPart >= 0 && spec.Parts[aero.CoilPart].Kind != PartKind.Cylinder)
                    Fail(spec.Coil.Housing >= 0 ? "coil.housing" : "coil.part", "the coil's drag needs its part to be a cylinder");
            }

            // The hull's moment (p7c-wind design 12), optional: none, no moment.
            void ReadHull(JsonNode h, AeroSpec aero)
            {
                const string path = "aero.hull";
                if (!IsObject(h, path)) return;
                Members(h, path, "frontal_area_m2", "size_m", "added_volume_m3", "moment_curves");
                aero.HullFrontalArea = Positive(h, "frontal_area_m2", path);
                if (Vector(h, "size_m", path, out aero.HullSize) && !(aero.HullSize.X > 0 && aero.HullSize.Y > 0 && aero.HullSize.Z > 0))
                    Fail(path + ".size_m", "every size must be above 0");
                double[] a = Numbers(h, "added_volume_m3", path, 6);
                if (a.Length == 6) aero.HullAddedVolume = new Sym3(a[0], a[1], a[2], a[3], a[4], a[5]);
                else if (a.Length != 0) Fail(path + ".added_volume_m3", "must be [xx, yy, zz, xy, xz, yz]");
                JsonNode curves = Labelled(h, "moment_curves", path);
                if (curves == null || !IsArray(curves, path + ".moment_curves.value", 1)) return;
                int n = curves.Items.Count;
                aero.HullRatios = new double[n];
                aero.HullAngles = new double[n][];
                aero.HullMoments = new double[n][];
                for (int i = 0; i < n; i++)
                {
                    string at = path + ".moment_curves.value[" + i + "]";
                    JsonNode c = curves.Items[i];
                    if (!IsObject(c, at)) return;
                    Members(c, at, "length_over_diameter", "alpha_deg", "cm");
                    JsonNode r = Required(c, "length_over_diameter", at), xs = Required(c, "alpha_deg", at), ys = Required(c, "cm", at);
                    if (r == null || xs == null || ys == null) return;
                    aero.HullRatios[i] = r.Kind == JsonKind.Number ? r.Number : double.NaN;
                    if (!(aero.HullRatios[i] > (i > 0 ? aero.HullRatios[i - 1] : 0))) Fail(at + ".length_over_diameter", "must be above 0 and rise from curve to curve");
                    if (!IsArray(xs, at + ".alpha_deg", 2) || !IsArray(ys, at + ".cm", 2)) return;
                    if (xs.Items.Count != ys.Items.Count) { Fail(at, "alpha_deg and cm must be as long"); return; }
                    var x = new double[xs.Items.Count];
                    var y = new double[x.Length];
                    for (int k = 0; k < x.Length; k++)
                    {
                        x[k] = xs.Items[k].Kind == JsonKind.Number ? xs.Items[k].Number : double.NaN;
                        y[k] = ys.Items[k].Kind == JsonKind.Number ? ys.Items[k].Number : double.NaN;
                        if (!(x[k] > (k > 0 ? x[k - 1] : -1)) || double.IsNaN(y[k])) Fail(at + "[" + k + "]", "the angles must rise and every value be a number");
                    }
                    if (x[0] != 0 || x[x.Length - 1] != 90 || y[0] != 0 || y[y.Length - 1] != 0)
                        Fail(at, "must run from 0° to 90°, with no moment at either");
                    aero.HullAngles[i] = x;
                    aero.HullMoments[i] = y;
                }
            }

            // ---- the building blocks ----

            void AtCorner(Double3 position, int corner, string path)
            {
                if (!(position.X * Side[corner] > 0 && position.Z * End[corner] > 0))
                    Fail(path, "is not at the " + Corner[corner] + " corner (Betaflight's Quad X order)");
            }

            bool IsObject(JsonNode n, string path)
            {
                if (n.Kind == JsonKind.Object) return true;
                Fail(path, "must be an object");
                return false;
            }

            bool IsArray(JsonNode n, string path, int min)
            {
                if (n.Kind != JsonKind.Array) { Fail(path, "must be a list"); return false; }
                if (n.Items.Count < min) { Fail(path, "must hold at least " + min); return false; }
                return true;
            }

            void Members(JsonNode o, string path, params string[] allowed)
            {
                foreach (string key in o.Keys)
                    if (System.Array.IndexOf(allowed, key) < 0)
                        Fail(path + "." + key, "is not a field of the schema");
            }

            JsonNode Required(JsonNode o, string key, string path)
            {
                JsonNode n = o.Member(key);
                if (n == null) Fail(path + "." + key, "missing");
                return n;
            }

            string Text(JsonNode o, string key, string path, string[] oneOf, bool optional = false)
            {
                JsonNode n = optional ? o.Member(key) : Required(o, key, path);
                if (n == null) return null;
                if (n.Kind != JsonKind.String || n.Text.Length == 0) { Fail(path + "." + key, "must be a word"); return null; }
                if (oneOf != null && System.Array.IndexOf(oneOf, n.Text) < 0)
                {
                    Fail(path + "." + key, "'" + n.Text + "' is not one of " + string.Join(", ", oneOf));
                    return null;
                }
                return n.Text;
            }

            int PartRef(JsonNode o, string key, string path, DroneSpec spec)
            {
                string name = Text(o, key, path, null);
                if (name == null) return -1;
                int index = spec.PartIndex(name);
                if (index < 0) Fail(path + "." + key, "no part is named '" + name + "'");
                return index;
            }

            // A labelled value, {"value": …, "label": one of Labels, "note": "…"}: the value node, or null after a problem.
            JsonNode Labelled(JsonNode o, string key, string path)
            {
                JsonNode n = Required(o, key, path);
                if (n == null) return null;
                path += "." + key;
                if (n.Kind != JsonKind.Object)
                {
                    Fail(path, "a number carries its label: {\"value\": …, \"label\": …}");
                    return null;
                }
                Members(n, path, "value", "label", "note");
                bool ok = true;
                JsonNode label = n.Member("label");
                if (label == null) { Fail(path + ".label", "missing: every number is labelled " + string.Join(", ", Labels)); ok = false; }
                else if (label.Kind != JsonKind.String || System.Array.IndexOf(Labels, label.Text) < 0)
                {
                    Fail(path + ".label", "must be one of " + string.Join(", ", Labels));
                    ok = false;
                }
                JsonNode note = n.Member("note");
                if (note != null && note.Kind != JsonKind.String) Fail(path + ".note", "must be words");
                else if (_noted && (note == null || note.Text.Length == 0)) Fail(path + ".note", "missing: a value here carries its source or its reason");
                if (note == null && _notes) { Fail(path + ".note", "missing: every value of the legs' build carries its source"); ok = false; }
                JsonNode value = n.Member("value");
                if (value == null) { Fail(path + ".value", "missing"); ok = false; }
                return ok ? value : null;
            }

            double Number(JsonNode o, string key, string path)
            {
                JsonNode v = Labelled(o, key, path);
                if (v == null) return double.NaN;
                if (v.Kind != JsonKind.Number) { Fail(path + "." + key + ".value", "must be a number"); return double.NaN; }
                return v.Number;
            }

            double Positive(JsonNode o, string key, string path)
            {
                double x = Number(o, key, path);
                if (!double.IsNaN(x) && !(x > 0)) { Fail(path + "." + key, "must be above 0"); return double.NaN; }
                return x;
            }

            // A limit above 0, or "none" for no limit at all (+∞).
            // drone.json's esc_disarm, a labelled word; Freewheel when the motor names none (the specs before model 42).
            EscDisarm DisarmOf(JsonNode o, string path)
            {
                if (o.Member("esc_disarm") == null) return EscDisarm.Freewheel;
                JsonNode v = Labelled(o, "esc_disarm", path);
                if (v == null) return EscDisarm.Freewheel;
                int i = v.Kind == JsonKind.String ? System.Array.IndexOf(DisarmWords, v.Text) : -1;
                if (i < 0) Fail(path + ".esc_disarm.value", "must be one of " + string.Join(", ", DisarmWords));
                return i < 0 ? EscDisarm.Freewheel : (EscDisarm)i;
            }

            double LimitOrNone(JsonNode o, string key, string path)
            {
                JsonNode v = Labelled(o, key, path);
                if (v == null) return double.NaN;
                if (v.Kind == JsonKind.String && v.Text == "none") return double.PositiveInfinity;
                if (v.Kind != JsonKind.Number || !(v.Number > 0))
                {
                    Fail(path + "." + key + ".value", "must be above 0, or \"none\"");
                    return double.NaN;
                }
                return v.Number;
            }

            double NonNegative(JsonNode o, string key, string path)
            {
                double x = Number(o, key, path);
                if (!double.IsNaN(x) && !(x >= 0)) { Fail(path + "." + key, "must not be negative"); return double.NaN; }
                return x;
            }

            int Count(JsonNode o, string key, string path, int min)
            {
                double x = Number(o, key, path);
                if (double.IsNaN(x)) return 0;
                if (!(x >= min && x <= 1000 && x == (int)x)) { Fail(path + "." + key, "must be a whole number from " + min); return 0; }
                return (int)x;
            }

            double[] Numbers(JsonNode o, string key, string path, int min)
            {
                JsonNode v = Labelled(o, key, path);
                if (v == null || !IsArray(v, path + "." + key + ".value", min)) return new double[0];
                var xs = new double[v.Items.Count];
                for (int i = 0; i < xs.Length; i++)
                {
                    if (v.Items[i].Kind == JsonKind.Number) xs[i] = v.Items[i].Number;
                    else Fail(path + "." + key + ".value[" + i + "]", "must be a number");
                }
                return xs;
            }

            // Two values from 0, the first below the second, [from, to].
            void Pair(JsonNode o, string key, string path, out double from, out double to)
            {
                from = to = double.NaN;
                double[] xs = Numbers(o, key, path, 2);
                if (xs.Length == 0) return;
                if (xs.Length != 2 || !(xs[0] >= 0 && xs[1] > xs[0])) Fail(path + "." + key, "must be [from, to], from 0 and increasing");
                else
                {
                    from = xs[0];
                    to = xs[1];
                }
            }

            bool Vector(JsonNode o, string key, string path, out Double3 v)
            {
                v = new Double3(double.NaN, double.NaN, double.NaN);
                JsonNode n = Labelled(o, key, path);
                if (n == null) return false;
                if (!(n.Kind == JsonKind.Array && n.Items.Count == 3
                      && n.Items[0].Kind == JsonKind.Number && n.Items[1].Kind == JsonKind.Number && n.Items[2].Kind == JsonKind.Number))
                {
                    Fail(path + "." + key + ".value", "must be [x, y, z]");
                    return false;
                }
                v = new Double3(n.Items[0].Number, n.Items[1].Number, n.Items[2].Number);
                return true;
            }
        }
    }
}
