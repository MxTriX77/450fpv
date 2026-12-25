using System;
using System.Collections.Generic;
using System.Numerics;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// The rate loop's map (w26-pid-wobble 1.1, design 2–7, spec rate-loop-margins): the loop gain L = C·P of roll, pitch
    /// and yaw at a named flight state, and its crossovers, margins and the peak of 1/(1 + L). Nothing here is added to the
    /// sim core: every piece is read from the flown code at the state.
    /// - The controller C: a FlightController run alone with the state's held inputs for two seconds (the throttle stick that
    ///   holds the state's mixer throttle, a still gyro, the trim's rotor speeds), so TPA, the dynamic LPFs' throttle quantum,
    ///   the RPM notches and their weights, D min at rest, anti-gravity and the dynamic notches come from the real code; then
    ///   its sections (FilterBank: GyroLpf2 on the two 8 kHz samples, RpmNotch with its weight, GyroNotch1/2, GyroLpf1At,
    ///   DynNotch at the state's centres, DtermNotch, DtermLpf1At, DtermLpf2) and gains (FlightController.Gains) evaluated at a
    ///   frequency in Betaflight's own order and formulas (FlightController.Loop): P on the error (× TPA in PD mode, × the
    ///   anti-gravity boost), I with anti-gravity's accelerator, D on the measurement through the D-term chain × D min × TPA,
    ///   yaw's P through its PT1; times the mixer's duty a PID unit (DutyOf's slope, airmode off's 0.5 + throttle below half,
    ///   the sag compensation's share). Not exposed by the controller, so mirrored from FcSettings: D min's share, the
    ///   anti-gravity gains, the yaw P low-pass's gain, the I-term windup's gate and the Quad X mix columns.
    /// - The plant P: the sim's own Propulsion stepped alone at the state (rotor speeds, bus, inflow held), two copies at
    ///   ± a duty differential along the axis's mix column; the step response of the body's angular acceleration (the mass
    ///   build's full inverse inertia times the rotors' moment about the CoM), differenced into the response at the 4 kHz
    ///   sub-step, its DFT over one second; times the flown loop's timing, derived from FlightCore.Propel's own equations:
    ///   the body takes the mean of the step's four sub-steps' moments (S = ¼Σ e^{jωjT₄}), steps by semi-implicit Euler
    ///   (Δ/(z − 1)), and each loop reads the gyro ramped from the last step's rate (R = ¼Σ c_j e^{−jωjT₄},
    ///   c_j = e^{−jωΔ}(1 − (j+1)/4) + (j+1)/4); degrees.
    /// - Margins: a search over FromHz–ToHz on a fine grid with the phase unwrapped from the start, each crossing bisected.
    /// The map's frame: the exact build (no per-flight draws), a rigid airframe, no ring, wake, ground or wind, the coil full;
    /// the hover's rig at no inflow. Left out (named): the roll damping of the body rate's inflow (about 0.6° at 10 Hz), the
    /// gyroscopic and cross-inertia coupling between axes, the loop's alias images (under 0.1 % below 15 Hz).
    /// Test-side code (System.Math, allocations): the sim core's rules do not apply here.
    /// </summary>
    public static class LoopScenario
    {
        public const double G = 9.80665;
        const double RadToDeg = 180 / Math.PI;
        const double T4 = FlightController.LoopDt, Dt = FlightCore.Dt;
        const int Loops = FlightController.LoopsPerStep;

        /// <summary>The plant's response length, sub-steps: one second, 23 motor time constants.</summary>
        public const int ResponseSubSteps = 4000;

        /// <summary>The identification's duty differential (± about the trim).</summary>
        const double Probe = 1e-4;

        /// <summary>The search band, Hz (tasks 1.1: 2–40 Hz; from 0.5 Hz so yaw's crossover near 1.5 Hz is found).</summary>
        public const double FromHz = 0.5, ToHz = 40, GridHz = 0.025;

        /// <summary>The builder's bus as a bench fixture (design 6): 8S packs, 800 KV motors (derived from the batch's idle test).</summary>
        public const int EightSeries = 8;
        public const double EightKv = 800;

        /// <summary>The cruise's airspeed, m/s (design 2).</summary>
        public const double CruiseSpeed = 20;

        public enum Regime { Descent, Hover, Cruise, Static75, Full }

        public static readonly string[] AxisNames = { "roll", "pitch", "yaw" };

        public static string Name(Regime f) =>
            f == Regime.Descent ? "descent 25 %" : f == Regime.Hover ? "hover" : f == Regime.Cruise ? "cruise 20 m/s"
            : f == Regime.Static75 ? "static 75 %" : "static full";

        /// <summary>Betaflight's Quad X column (mixer_init.c mixerQuadX as FlightController builds it), Corners' order.</summary>
        public static double Mix(int axis, int corner, bool clockwise)
        {
            switch (axis)
            {
                case 0: return corner < 2 ? -1 : 1;                     // roll: −1 on the right
                case 1: return corner == 0 || corner == 2 ? 1 : -1;     // pitch: +1 at the rear
                default: return clockwise ? -1 : 1;                     // yaw: +1 on the counter-clockwise props
            }
        }

        // ---------------------------------------------------------------- the drive (plant side)

        /// <summary>A propulsion: drone.json's, or a bench fixture of it (the 8S bus, a factor of design 5).</summary>
        public sealed class Drive
        {
            public readonly DroneSpec Spec;
            public readonly string Name;
            readonly Action<PropulsionSpec> _change;

            public Drive(DroneSpec spec, string name, Action<PropulsionSpec> change = null)
            {
                Spec = spec;
                Name = name;
                _change = change;
            }

            /// <summary>A fresh copy of the propulsion spec, with the fixture's change.</summary>
            public PropulsionSpec Build()
            {
                PropulsionSpec p = Spec.BuildPropulsion();
                _change?.Invoke(p);
                return p;
            }

            public bool[] Clockwise()
            {
                var cw = new bool[4];
                for (int i = 0; i < 4; i++) cw[i] = Spec.Motors[i].Clockwise;
                return cw;
            }

            /// <summary>The drive with a further change (a factor), named.</summary>
            public Drive With(string name, Action<PropulsionSpec> change) =>
                new Drive(Spec, name, p => { _change?.Invoke(p); change(p); });
        }

        public static Drive Drone(DroneSpec spec) => new Drive(spec, "6S 900 KV (drone.json)");

        /// <summary>The builder's bus (spec rate-loop-margins, design 6): the packs at 8 in series, the motors at 800 KV with
        /// the winding's share of the resistance scaled with K_e² (the ESC's and the leads' share kept), everything else
        /// drone.json's.</summary>
        public static Drive EightS(DroneSpec spec) => new Drive(spec, "8S 800 KV (fixture)", p =>
        {
            foreach (DronePack pack in p.Packs) pack.Series = EightSeries;
            for (int i = 0; i < p.Motors.Length; i++)
            {
                double rw = spec.Internals[i].WindingResistance, k = spec.Motors[i].Kv / EightKv;
                p.Motors[i].Resistance = p.Motors[i].Resistance - rw + rw * k * k;
                p.Motors[i].Kv = EightKv;
            }
        });

        // ---------------------------------------------------------------- tunes and settings

        /// <summary>The PIDs (P, I, D and D min of every axis) times k, unrounded (design 6: × 1.2, × 1.34).</summary>
        public static FcSettings Scaled(FcSettings s, double k)
        {
            s.p_roll *= k; s.i_roll *= k; s.d_roll *= k; s.d_min_roll *= k;
            s.p_pitch *= k; s.i_pitch *= k; s.d_pitch *= k; s.d_min_pitch *= k;
            s.p_yaw *= k; s.i_yaw *= k; s.d_yaw *= k; s.d_min_yaw *= k;
            return s;
        }

        /// <summary>The known-wrong: every gyro and D-term filter off (PropulsionTests' NoFilters): the PID reads the mean
        /// of the gyro's two 8 kHz samples.</summary>
        public static FcSettings NoFilters()
        {
            FcSettings s = FcSettings.Default;
            s.gyro_lpf1_dyn_min_hz = s.gyro_lpf1_static_hz = s.gyro_lpf2_static_hz = 0;
            s.gyro_notch1_hz = s.gyro_notch2_hz = 0;
            s.dyn_notch_count = 0;
            s.dshot_bidir = false;
            s.dterm_notch_hz = s.dterm_lpf1_dyn_min_hz = s.dterm_lpf1_static_hz = s.dterm_lpf2_static_hz = 0;
            return s;
        }

        /// <summary>The builder's two notches off (design 7, D-TBD-6): gyro notch 1 and the D term's.</summary>
        public static FcSettings WithoutTheNotches(FcSettings s)
        {
            s.gyro_notch1_hz = 0;
            s.dterm_notch_hz = 0;
            return s;
        }

        // ---------------------------------------------------------------- the trim

        /// <summary>A flight state held on the rig: the mass build, the rotors' speeds and ESC commands, the bus, the inflow.</summary>
        public sealed class Trim
        {
            public Drive Drive;
            public double Payload, Charge;
            public Regime Regime;
            public MassModel Mass;
            public FlightState State;
            public Corners Duty;
            public double MixerThrottle, Stick, BusVolts;
            public RotorFlappingSpec Flapping;

            public double MeanSpeed => (State.RotorSpeed[0] + State.RotorSpeed[1] + State.RotorSpeed[2] + State.RotorSpeed[3]) / 4;

            public string Describe() =>
                $"{Drive.Name}, {F(Payload, "0.0")} kg, {Name(Regime)}, pack {F(Charge * 100, "0")} %: mass {F(Mass.Properties.Mass, "0.000")} kg, "
                + $"mixer throttle {F(MixerThrottle * 100, "0.0")} %, duty {F((Duty[0] + Duty[1] + Duty[2] + Duty[3]) / 4, "0.0000")}, "
                + $"{F(MeanSpeed, "0")} rad/s, bus {F(BusVolts, "0.00")} V, I roll/pitch/yaw {F(Mass.Properties.Inertia.ZZ, "0.0000")}/"
                + $"{F(Mass.Properties.Inertia.XX, "0.0000")}/{F(Mass.Properties.Inertia.YY, "0.0000")} kg·m²"
                + (Regime != Regime.Cruise ? "" : $"; {F(Math.Sqrt(Double3.Dot(State.Velocity, State.Velocity)), "0.0")} m/s, tilted "
                    + $"{F(Math.Acos(Math.Min(1, State.Attitude.Rotate(new Double3(0, 1, 0)).Y)) * RadToDeg, "0.0")}°, "
                    + $"{F(State.Attitude.InverseRotate(State.Velocity).Y, "0.0")} m/s through the discs, rotors "
                    + $"{F(State.RotorSpeed[0], "0")}/{F(State.RotorSpeed[1], "0")}/{F(State.RotorSpeed[2], "0")}/{F(State.RotorSpeed[3], "0")} rad/s");
        }

        static readonly Dictionary<string, Trim> _trims = new Dictionary<string, Trim>();
        static readonly Dictionary<Trim, Plant> _plants = new Dictionary<Trim, Plant>();

        /// <summary>The state's trim, cached by drive, payload, state, charge and the mixer's endpoints (a cruise is flown on
        /// the first settings asked for: a physical operating point the other tunes share).</summary>
        public static Trim TrimAt(Drive drive, double payload, Regime flight, double charge, FcSettings settings)
        {
            string key = drive.Name + "|" + payload + "|" + flight + "|" + charge + "|" + settings.dshot_idle_value + "|" + settings.motor_output_limit;
            lock (_trims)
                if (_trims.TryGetValue(key, out Trim cached)) return cached;
            Trim t = MakeTrim(drive, payload, flight, charge, settings);
            lock (_trims) _trims[key] = t;
            return t;
        }

        /// <summary>The plant at a trim (cached with it).</summary>
        public static Plant PlantAt(Trim trim)
        {
            lock (_plants)
                if (_plants.TryGetValue(trim, out Plant cached)) return cached;
            Plant p = Identify(trim);
            lock (_plants) _plants[trim] = p;
            return p;
        }

        static Trim MakeTrim(Drive drive, double payload, Regime flight, double charge, FcSettings settings)
        {
            var fc = new FlightController(settings, drive.Clockwise());
            MassModel mass = drive.Spec.BuildMass(new Loadout { Payload = payload, Legs = true });
            var t = new Trim { Drive = drive, Payload = payload, Charge = charge, Regime = flight, Mass = mass };
            if (flight == Regime.Cruise)
            {
                CruiseTrim(t, fc, settings);
                return t;
            }
            var rig = new Rig(drive.Build(), null, Rest(), charge);
            double d0;
            if (flight == Regime.Hover)
            {
                // The collective duty whose thrust holds the weight at no inflow: bisection, each try run to its steady state.
                double weight = mass.Properties.Mass * G, lo = 0.05, hi = 1;
                for (int k = 0; k < 34; k++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (rig.Hold(Collective(mid), 600) < weight) lo = mid;
                    else hi = mid;
                }
                d0 = 0.5 * (lo + hi);
                t.MixerThrottle = Invert(fc.DutyOf, d0);
            }
            else
            {
                t.MixerThrottle = flight == Regime.Descent ? 0.25 : flight == Regime.Static75 ? 0.75 : 1.0;
                d0 = fc.DutyOf(t.MixerThrottle);
            }
            t.Duty = Collective(d0);
            rig.Hold(t.Duty, 2000);
            t.State = rig.S;
            t.BusVolts = rig.Prop.BusVolts;
            t.Stick = Invert(x => (fc.ThrottleCommandOf(x) - 1000) / 1000, t.MixerThrottle);
            return t;
        }

        // The cruise (design 2: 20 m/s, about 12 m/s through the discs): flown by the sim pilot holding the airspeed and the
        // height with the airframe's drag and the rotors' flapping, its last five seconds averaged (attitude, velocity, the
        // rotors' commands and speeds, the mixer throttle, the charge); the rig then holds that attitude, velocity and the
        // per-rotor duties at no body rate, with the flapping's edgewise ratios.
        static void CruiseTrim(Trim t, FlightController fc, FcSettings settings)
        {
            Drive drive = t.Drive;
            var setup = new FlightSetup
            {
                Seed = 1, World = FlightWorld.Floor(), Mass = drive.Spec.BuildMass(new Loadout { Payload = t.Payload, Legs = true }),
                Propulsion = drive.Build(), Aero = drive.Spec.BuildAero(), Flapping = drive.Spec.BuildFlapping(), Settings = settings,
                StartPosition = new Double3(0, 300, 0), StartPackCharge = t.Charge, StartFlying = true,
            };
            var core = new FlightCore(setup);
            Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition)
            {
                HoldVelocity = true, TargetVelocity = new Double3(0, 0, CruiseSpeed), MaxTiltSin = 0.8,
            };
            const int steps = 40000, window = 5000;
            Corners duty = default, speed = default, esc = default;
            double qx = 0, qy = 0, qz = 0, qw = 0, throttle = 0, charge = 0;
            Double3 velocity = default;
            for (int k = 0; k < steps; k++)
            {
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                pilot.Target = new Double3(core.State.Position.X, setup.StartPosition.Y, core.State.Position.Z);
                if (k < steps - window) continue;
                ref readonly FlightState s = ref core.State;
                for (int i = 0; i < 4; i++)
                {
                    duty[i] += core.Trace.RotorCommand[i] / window;
                    speed[i] += s.RotorSpeed[i] / window;
                    esc[i] += s.EscCommand[i] / window;
                }
                qx += s.Attitude.X; qy += s.Attitude.Y; qz += s.Attitude.Z; qw += s.Attitude.W;
                velocity = velocity + s.Velocity * (1.0 / window);
                throttle += (s.Fc.Throttle - 1000) / 1000 / window;
                charge += 0.5 * (s.PackCharge0 + s.PackCharge1) / window;
            }
            FlightState rest = Rest();
            rest.Attitude = new Quat(qx, qy, qz, qw).Normalized();
            rest.Velocity = velocity;
            rest.RotorSpeed = speed;
            rest.EscCommand = esc;
            t.Charge = charge;
            t.Flapping = drive.Spec.BuildFlapping();
            var rig = new Rig(drive.Build(), t.Flapping, rest, charge);
            t.Duty = duty;
            rig.Hold(duty, 2000);
            t.State = rig.S;
            t.BusVolts = rig.Prop.BusVolts;
            t.MixerThrottle = Math.Min(1, Math.Max(0, throttle));
            t.Stick = Invert(x => (fc.ThrottleCommandOf(x) - 1000) / 1000, t.MixerThrottle);
        }

        static FlightState Rest() => new FlightState { Attitude = Quat.Identity, Position = new Double3(0, 300, 0) };

        static Corners Collective(double d) => new Corners { RearRight = d, FrontRight = d, RearLeft = d, FrontLeft = d };

        // The x in 0–1 where a non-decreasing f reaches y (bisection).
        static double Invert(Func<double, double> f, double y)
        {
            double lo = 0, hi = 1;
            for (int k = 0; k < 60; k++)
            {
                double mid = 0.5 * (lo + hi);
                if (f(mid) < y) lo = mid;
                else hi = mid;
            }
            return 0.5 * (lo + hi);
        }

        /// <summary>Arms by Betaflight's rules (the switch off, then on with the throttle low), 16 steps.</summary>
        public static void Arm(FlightCore core)
        {
            for (int k = 0; k < 16; k++)
                core.Advance(CrosswindScenario.ArmStick(core, k));
            if (!core.State.Armed) throw new InvalidOperationException("the controller did not arm");
        }

        // The propulsion alone on a held body: the state's inflow each step, four sub-steps a step, the charge held.
        sealed class Rig
        {
            public readonly Propulsion Prop;
            public FlightState S;
            public readonly double Charge;

            public Rig(PropulsionSpec spec, RotorFlappingSpec flapping, in FlightState s, double charge)
            {
                // The rig linearises the plant about a held duty: on model 124's ESC (w27-pilot-flight 1.6a's known-wrong switch),
                // which drives any duty at any speed, a probe past full duty too, and spins a hold up from rest. The pilot's
                // ESC's limits are not in the linear loop; the scenario's flights (Hover, the cruise) fly it.
                CrosswindScenario.UnprotectedEsc(spec);
                Prop = new Propulsion(spec) { Flapping = flapping?.Clone() };
                S = s;
                Charge = charge;
                S.PackCharge0 = S.PackCharge1 = charge;
                Prop.StartPacks(ref S, Air.ReferenceTemperature);
            }

            /// <summary>The pack held at the trim's state: its charge, and since w26-air-and-battery 1.2 its cells' pairs at rest and
            /// their 15 °C (never stepped), so the trim does not hang on how long the rig has run.</summary>
            public void HoldPack()
            {
                S.PackCharge0 = S.PackCharge1 = Charge;
                S.PackPairFast0 = S.PackPairFast1 = S.PackPairSlow0 = S.PackPairSlow1 = 0;
            }

            /// <summary>Steps at a held duty; the total thrust of the last sub-step, N.</summary>
            public double Hold(in Corners duty, int steps)
            {
                double thrust = 0;
                for (int k = 0; k < steps; k++)
                {
                    Prop.BeginStep(S);
                    for (int j = 0; j < Loops; j++)
                    {
                        var loads = new RotorLoads();
                        Prop.SubStep(ref S, duty, true, T4, ref loads);
                        HoldPack();
                        thrust = loads.Thrust[0] + loads.Thrust[1] + loads.Thrust[2] + loads.Thrust[3];
                    }
                }
                return thrust;
            }
        }

        // ---------------------------------------------------------------- the plant

        /// <summary>
        /// The plant of each axis at a trim: h[n], the pilot axis's angular acceleration (rad/s²) at sub-step n's end per unit
        /// of duty differential along the axis's mix column, differenced from its step response (two rigs at ± Probe).
        /// </summary>
        public sealed class Plant
        {
            public readonly double[][] Response = new double[3][];

            /// <summary>The pilot axis's acceleration a newton of thrust differential along its column makes, rad/s² (the
            /// rigid moment through the inverse inertia): the thrust a duty makes is Response over it.</summary>
            public readonly double[] PerThrust = new double[3];

            /// <summary>The response's DFT at hz: the axis's acceleration per unit duty, rad/s².</summary>
            public Complex Acceleration(int axis, double hz) => Dft(Response[axis], hz, T4);

            /// <summary>P(jω): the gyro's reading, °/s, per unit duty differential.</summary>
            public Complex At(int axis, double hz) => Acceleration(axis, hz) * Timing(hz) * RadToDeg;
        }

        /// <summary>The flown loop's timing (FlightCore.Propel): the step's mean of its sub-steps' moments, the semi-implicit
        /// step and the gyro's ramp, per unit of acceleration at the 4 kHz sub-step: rad/s per rad/s².</summary>
        public static Complex Timing(double hz)
        {
            double w = 2 * Math.PI * hz;
            Complex s = 0, r = 0, back = Complex.FromPolarCoordinates(1, -w * Dt);
            for (int j = 0; j < Loops; j++)
            {
                double a = (j + 1) / (double)Loops;
                s += Complex.FromPolarCoordinates(1, w * j * T4);
                r += (back * (1 - a) + a) * Complex.FromPolarCoordinates(1, -w * j * T4);
            }
            Complex z1 = Complex.FromPolarCoordinates(1, w * Dt);
            return s / Loops * (Dt / (z1 - 1)) * (r / Loops);
        }

        // Σ x[n] e^{−jωnT}, the phasor stepped by multiplication.
        static Complex Dft(double[] x, double hz, double t)
        {
            Complex step = Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * t), p = 1, sum = 0;
            for (int n = 0; n < x.Length; n++)
            {
                sum += x[n] * p;
                p *= step;
            }
            return sum;
        }

        /// <summary>Identifies the plant at a trim (see Plant).</summary>
        public static Plant Identify(Trim trim)
        {
            PropulsionSpec spec = trim.Drive.Build();
            bool[] cw = trim.Drive.Clockwise();
            Double3 com = trim.Mass.Properties.CenterOfMass;
            Sym3 inv = trim.Mass.Properties.InverseInertia;
            var plant = new Plant();
            for (int axis = 0; axis < 3; axis++)
            {
                var plus = new Rig(spec, trim.Flapping, trim.State, trim.Charge);
                var minus = new Rig(spec, trim.Flapping, trim.State, trim.Charge);
                Corners up = trim.Duty, down = trim.Duty;
                Double3 m1 = default;
                for (int c = 0; c < 4; c++)
                {
                    double mix = Mix(axis, c, cw[c]);
                    up[c] += Probe * mix;
                    down[c] -= Probe * mix;
                    m1 = m1 + Double3.Cross(plus.Prop.Hub(c) - com, new Double3(0, mix, 0));
                }
                plant.PerThrust[axis] = PilotAxis(axis, inv * m1);
                var h = new double[ResponseSubSteps];
                double previous = 0;
                for (int n = 0; n < ResponseSubSteps;)
                {
                    plus.Prop.BeginStep(plus.S);
                    minus.Prop.BeginStep(minus.S);
                    for (int j = 0; j < Loops; j++, n++)
                    {
                        double a = SubStep(plus, up, com, inv, axis) - SubStep(minus, down, com, inv, axis);
                        double y = a / (2 * Probe);
                        h[n] = y - previous;
                        previous = y;
                    }
                }
                plant.Response[axis] = h;
            }
            return plant;
        }

        // One sub-step of a rig; the pilot axis's acceleration from its rotors' moment about the CoM, as FlightCore.Propel
        // sums it (thrust at the hubs, the in-plane drag's moment, the flapping's hub moment, the motors' reaction).
        static double SubStep(Rig rig, in Corners duty, Double3 com, Sym3 inv, int axis)
        {
            var loads = new RotorLoads();
            rig.Prop.SubStep(ref rig.S, duty, true, T4, ref loads);
            rig.HoldPack();
            Double3 m = default;
            for (int i = 0; i < 4; i++)
            {
                double thrust = loads.Thrust[i], speed = loads.Speed[i];
                Double3 r = rig.Prop.Hub(i) - com;
                m = m + Double3.Cross(r, new Double3(0, thrust, 0) + rig.Prop.HForce(i, speed)) + rig.Prop.HubMoment(i, speed, thrust);
            }
            m.Y += loads.YawMoment;
            return PilotAxis(axis, inv * m);
        }

        // The pilot's axis of a body vector (FlightCore.Gyro): roll −z, pitch +x, yaw +y.
        static double PilotAxis(int axis, Double3 v) => axis == 0 ? -v.Z : axis == 1 ? v.X : v.Y;

        // ---------------------------------------------------------------- the controller

        /// <summary>
        /// The controller at a frequency, from a FlightController settled at the trim's held inputs (see the summary).
        /// At(axis, hz) is the duty differential per °/s of gyro reading, the loop's sign taken out: duty = −At·gyro.
        /// </summary>
        public sealed class Controller
        {
            // Betaflight 4.5.0's anti-gravity constants (pid.h, as FlightController holds them).
            const double AntiGravityKi = 0.34, AntiGravityKp = 0.0034;

            public readonly FcSettings Settings;
            public readonly FlightController Fc;
            public FcState State;

            /// <summary>The dynamic notches' centres, Hz [axis, notch]: the state's, or set (their flown positions).</summary>
            public readonly double[,] DynHz;

            /// <summary>The settled controller's driver, to loop it on (Snapshot's).</summary>
            public ControllerDriver Driver;

            /// <summary>Anti-gravity's filtered throttle rate in place of the state's (NaN: the state's).</summary>
            public double AntiGravityOverride = double.NaN;

            /// <summary>D min's factor in place of the state's (NaN: the state's).</summary>
            public double DMinOverride = double.NaN;

            readonly double[] _dMinPercent = new double[3];
            readonly double _kYawP, _windupInv, _agGain, _agPGain, _slope;

            public Controller(FcSettings settings, FlightController fc, in FcState state)
            {
                Settings = settings;
                Fc = fc;
                State = state;
                double[] d = { settings.d_roll, settings.d_pitch, settings.d_yaw };
                double[] dMin = { settings.d_min_roll, settings.d_min_pitch, settings.d_min_yaw };
                for (int a = 0; a < 3; a++) _dMinPercent[a] = dMin[a] > 0 && dMin[a] < d[a] ? dMin[a] / d[a] : 0;
                _kYawP = settings.yaw_lowpass_hz > 0 ? Pt1Gain(settings.yaw_lowpass_hz) : 0;
                _windupInv = settings.iterm_windup < 100 ? 1 / (1 - settings.iterm_windup / 100) : 1;
                _agGain = settings.anti_gravity ? settings.anti_gravity_gain : 0;
                _agPGain = settings.anti_gravity_p_gain / 100 * AntiGravityKp;
                _slope = (fc.DutyOf(0.75) - fc.DutyOf(0.25)) / 0.5;
                DynHz = new double[3, FilterBank.DynNotchCountMax];
                for (int a = 0; a < 3; a++)
                    for (int p = 0; p < fc.Filters.NotchCount; p++)
                    {
                        FcState s = state;
                        DynHz[a, p] = FilterBank.NotchHz(ref s, p)[a];
                    }
            }

            /// <summary>The mixer's throttle (after the RC smoothing), 0–1.</summary>
            public double MixerThrottle => Math.Min(1, Math.Max(0, (State.Throttle - 1000) / 1000));

            /// <summary>airmode off's share of the mix below half throttle (mixer.c applyMixerAdjustment).</summary>
            public double Transition => !Settings.airmode && MixerThrottle < 0.5 ? 0.5 + MixerThrottle : 1;

            /// <summary>The duty differential a PID unit makes along a mix column.</summary>
            public double MixerGain => _slope * Transition * (1 - Fc.SagAttenuation(State)) / 1000;

            /// <summary>Anti-gravity's term (FcState.AntiGravity × the gain), PID units' scale.</summary>
            public double AntiGravity => (double.IsNaN(AntiGravityOverride) ? State.AntiGravity : AntiGravityOverride) * _agGain;

            public double PBoost => 1 + AntiGravity * _agPGain;

            public double IGain(int axis)
            {
                Fc.Gains(axis, out _, out double ki, out _, out _);
                return ki + (axis == 2 ? 0 : AntiGravity * AntiGravityKi);
            }

            public double DMin(int axis) =>
                _dMinPercent[axis] > 0 ? Math.Min(double.IsNaN(DMinOverride) ? State.DMinLpf[axis] : DMinOverride, 1) : 1;

            /// <summary>The duty differential per °/s of gyro reading (duty = −At·gyro).</summary>
            public Complex At(int axis, double hz) => Pid(axis, hz) * MixerGain;

            /// <summary>The PID sum per °/s of gyro reading (sum = −Pid·gyro), FlightController.Loop's terms.</summary>
            public Complex Pid(int axis, double hz)
            {
                Fc.Gains(axis, out double kp, out _, out double kd, out _);
                Complex back = Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * T4);
                double tpaKp = Settings.tpa_mode == TpaMode.PD ? State.TpaFactor : 1;
                Complex p = kp * tpaKp;
                if (axis == 2)
                {
                    if (_kYawP > 0) p *= _kYawP / (1 - (1 - _kYawP) * back);
                }
                else p *= PBoost; // the attenuator is 1 at a held stick (|setpoint| under 50 °/s)
                double dynCi = _windupInv > 1 ? Math.Min(1, Math.Max(0, (1 - State.MotorMixRange) * _windupInv)) : 1;
                Complex i = IGain(axis) * dynCi * T4 / (1 - back);
                Complex d = 0;
                if (kd > 0) d = kd * FlightController.LoopHz * (1 - back) * DMin(axis) * State.TpaFactor * DtermChain(hz);
                return (p + i + d) * GyroChain(axis, hz);
            }

            /// <summary>The gyro's chain at the loop (FilterBank.FilterGyro's order).</summary>
            public Complex GyroChain(int axis, double hz)
            {
                FilterBank bank = Fc.Filters;
                Complex h;
                if (bank.Lpf2On)
                {
                    double c = Math.Cos(Math.PI * hz * T4);
                    h = Response(bank.GyroLpf2, hz, 125) * ((1 + c) / 2) + Response(bank.GyroLpf2, hz + 4000, 125) * ((1 - c) / 2);
                }
                else h = 0.75 + 0.25 * Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * T4);
                if (bank.RpmOn)
                    for (int k = 0; k < (int)Settings.rpm_filter_harmonics; k++)
                        for (int m = 0; m < 4; m++)
                        {
                            Biquad b = bank.RpmNotch(axis, k, m);
                            h *= b.Weight * Response(b, hz, 250) + (1 - b.Weight);
                        }
                h *= Section(bank.GyroNotch1, hz) * Section(bank.GyroNotch2, hz) * Section(bank.GyroLpf1At(State.DynLpfThrottle), hz);
                for (int p = 0; p < bank.NotchCount; p++) h *= Response(Biquad.Notch(DynHz[axis, p], 250, bank.NotchQ), hz, 250);
                return h;
            }

            /// <summary>The D term's chain on the filtered gyro (FilterBank.FilterDterm's order).</summary>
            public Complex DtermChain(double hz)
            {
                FilterBank bank = Fc.Filters;
                return Section(bank.DtermNotch, hz) * Section(bank.DtermLpf1At(State.DynLpfThrottle), hz) * Section(bank.DtermLpf2, hz);
            }

            static Complex Section(in Biquad b, double hz) => b.B0 == 0 && b.B1 == 0 && b.B2 == 0 ? Complex.One : Response(b, hz, 250);

            static double Pt1Gain(double hz)
            {
                double omega = 2 * Math.PI * hz * T4;
                return omega / (omega + 1);
            }
        }

        /// <summary>A biquad's response at hz on a refreshUs µs clock.</summary>
        public static Complex Response(in Biquad b, double hz, double refreshUs)
        {
            Complex z1 = Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * refreshUs * 1e-6), z2 = z1 * z1;
            return (b.B0 + b.B1 * z1 + b.B2 * z2) / (1 + b.A1 * z1 + b.A2 * z2);
        }

        /// <summary>A controller settled two seconds at the trim's held inputs: armed by Betaflight's rules, the throttle stick
        /// that holds the trim's mixer throttle, sticks centred, a still gyro, the trim's rotor speeds and bus.</summary>
        public static Controller Snapshot(FcSettings settings, Trim trim, double seconds = 2)
        {
            var fc = new FlightController(settings, trim.Drive.Clockwise());
            var s = new FcState();
            fc.Reset(ref s, default);
            var driver = new ControllerDriver(fc, trim.State.RotorSpeed, trim.BusVolts);
            driver.Run(ref s, new StickSample { Arm = false }, 64, default);
            driver.Run(ref s, new StickSample { Arm = true }, 64, default);
            if (!driver.Armed) throw new InvalidOperationException("the controller did not arm");
            driver.Run(ref s, new StickSample { Arm = true, Throttle = trim.Stick }, (int)(seconds * FlightController.LoopHz), default);
            return new Controller(settings, fc, s) { Driver = driver };
        }

        /// <summary>Runs a FlightController alone loop by loop (frames, the battery task, the loop at given gyro readings).</summary>
        public sealed class ControllerDriver
        {
            readonly FlightController _fc;
            readonly Corners _speed;
            readonly double _volts;
            long _loop;
            bool _armed;
            public Corners Duty;
            MixerLoss _loss;

            public ControllerDriver(FlightController fc, in Corners speed, double volts)
            {
                _fc = fc;
                _speed = speed;
                _volts = volts;
            }

            public bool Armed => _armed;

            /// <summary>One loop at a gyro reading (°/s, pilot axes) with the stick in force at its frames.</summary>
            public void Loop(ref FcState s, in StickSample stick, in Axes3 gyro)
            {
                if (FlightController.IsBatteryLoop(_loop)) _fc.Battery(ref s, _volts);
                if (FlightController.IsFrameLoop(_loop)) _fc.Frame(ref s, ref _armed, stick);
                _fc.Loop(ref s, _armed, gyro, _speed, ref Duty, ref _loss);
                _loop++;
            }

            public void Run(ref FcState s, in StickSample stick, int loops, in Axes3 gyro)
            {
                for (int k = 0; k < loops; k++) Loop(ref s, stick, gyro);
            }
        }

        // ---------------------------------------------------------------- the margins

        public struct Margins
        {
            public double GainCrossoverHz, PhaseMarginDeg, PhaseCrossoverHz, GainMarginDb, Peak, PeakHz;

            public override string ToString() =>
                $"gain crossover {F(GainCrossoverHz, "0.00")} Hz, phase margin {F(PhaseMarginDeg, "0.0")}°, phase crossover "
                + $"{F(PhaseCrossoverHz, "0.00")} Hz, gain margin {F(GainMarginDb, "0.00")} dB, peak of 1/(1 + L) {F(Peak, "0.00")} at {F(PeakHz, "0.00")} Hz";
        }

        /// <summary>The loop gain of an axis: controller times plant.</summary>
        public static Func<double, Complex> Loop(Controller c, Plant p, int axis) => hz => c.At(axis, hz) * p.At(axis, hz);

        /// <summary>The crossovers, margins and the peak of |1/(1 + L)| over FromHz–ToHz: the first downward |L| = 1 and the
        /// first −180° crossing of the phase unwrapped from FromHz (taken in (−360°, 0°] there), each bisected; NaN where
        /// none is crossed.</summary>
        public static Margins Measure(Func<double, Complex> loop, double fromHz = FromHz, double toHz = ToHz)
        {
            var m = new Margins
            {
                GainCrossoverHz = double.NaN, PhaseMarginDeg = double.NaN, PhaseCrossoverHz = double.NaN, GainMarginDb = double.NaN,
            };
            int n = (int)Math.Round((toHz - fromHz) / GridHz);
            Complex l0 = loop(fromHz);
            double phase0 = l0.Phase * RadToDeg;
            if (phase0 > 0) phase0 -= 360;
            double fPrev = fromHz, magPrev = l0.Magnitude, phasePrev = phase0;
            double peak = Sensitivity(l0), peakHz = fromHz;
            for (int k = 1; k <= n; k++)
            {
                double f = fromHz + k * GridHz;
                Complex l = loop(f);
                double mag = l.Magnitude, phase = Unwrap(l, phasePrev);
                if (double.IsNaN(m.GainCrossoverHz) && magPrev >= 1 && mag < 1)
                {
                    double lo = fPrev, hi = f, plo = phasePrev;
                    for (int b = 0; b < 40; b++)
                    {
                        double mid = 0.5 * (lo + hi);
                        Complex lm = loop(mid);
                        if (lm.Magnitude >= 1) { lo = mid; plo = Unwrap(lm, plo); }
                        else hi = mid;
                    }
                    m.GainCrossoverHz = 0.5 * (lo + hi);
                    m.PhaseMarginDeg = 180 + Unwrap(loop(m.GainCrossoverHz), plo);
                }
                if (double.IsNaN(m.PhaseCrossoverHz) && phasePrev >= -180 && phase < -180)
                {
                    double lo = fPrev, hi = f, plo = phasePrev;
                    for (int b = 0; b < 40; b++)
                    {
                        double mid = 0.5 * (lo + hi);
                        double pm = Unwrap(loop(mid), plo);
                        if (pm >= -180) { lo = mid; plo = pm; }
                        else hi = mid;
                    }
                    m.PhaseCrossoverHz = 0.5 * (lo + hi);
                    m.GainMarginDb = -20 * Math.Log10(loop(m.PhaseCrossoverHz).Magnitude);
                }
                double sens = Sensitivity(l);
                if (sens > peak)
                {
                    peak = sens;
                    peakHz = f;
                }
                fPrev = f;
                magPrev = mag;
                phasePrev = phase;
            }
            // The peak refined between its grid neighbours (golden section).
            double a = Math.Max(fromHz, peakHz - GridHz), c = Math.Min(toHz, peakHz + GridHz);
            const double golden = 0.6180339887498949;
            for (int b = 0; b < 40; b++)
            {
                double x1 = c - golden * (c - a), x2 = a + golden * (c - a);
                if (Sensitivity(loop(x1)) > Sensitivity(loop(x2))) c = x2;
                else a = x1;
            }
            double best = 0.5 * (a + c), atBest = Sensitivity(loop(best));
            m.Peak = Math.Max(peak, atBest);
            m.PeakHz = atBest >= peak ? best : peakHz;
            return m;
        }

        /// <summary>
        /// The closed loop's pole nearest hz (s, 1/s; a negative real part is a decay): the root of 1 + L(s) with L, which is
        /// analytic, continued off the jω axis by its Taylor series to the given order (1–4) about j2π·hz (derivatives along the
        /// axis by central differences, d/ds = −j d/dω), Newton from the first-order root; then once more about the root's own
        /// frequency. The ring-down's frequency is Im/2π and its decay per cycle exp(2π·Re/Im).
        /// </summary>
        public static Complex Pole(Func<double, Complex> loop, double hz, int order = 4)
        {
            Complex s = new Complex(0, 2 * Math.PI * hz);
            for (int pass = 0; pass < 2; pass++)
            {
                double w = s.Imaginary, h = 2 * Math.PI * 0.25;
                Complex At(double dw) => loop((w + dw) / (2 * Math.PI));
                Complex l0 = At(0), lp = At(h), lm = At(-h), lp2 = At(2 * h), lm2 = At(-2 * h), j = Complex.ImaginaryOne;
                Complex f0 = 1 + l0, d1 = -j * (lp - lm) / (2 * h);
                Complex d2 = order >= 2 ? -(lp - 2 * l0 + lm) / (h * h) : 0;
                Complex d3 = order >= 3 ? j * (lp2 - 2 * lp + 2 * lm - lm2) / (2 * h * h * h) : 0;
                Complex d4 = order >= 4 ? (lp2 - 4 * lp + 6 * l0 - 4 * lm + lm2) / (h * h * h * h) : 0;
                Complex d = -f0 / d1;
                for (int k = 0; k < 50; k++)
                    d -= (f0 + d * (d1 + d * (d2 / 2 + d * (d3 / 6 + d * d4 / 24)))) / (d1 + d * (d2 + d * (d3 / 2 + d * d4 / 6)));
                s = new Complex(0, w) + d;
            }
            return s;
        }

        /// <summary>A pole's ring-down: its frequency, Hz, and each swing over the one a cycle before.</summary>
        public static (double Hz, double PerCycle) RingOf(Complex pole) =>
            (pole.Imaginary / (2 * Math.PI), Math.Exp(2 * Math.PI * pole.Real / pole.Imaginary));

        static double Sensitivity(Complex l) => 1 / (1 + l).Magnitude;

        // The phase, degrees, of l taken within 180° of a neighbour's.
        static double Unwrap(Complex l, double near)
        {
            double p = l.Phase * RadToDeg;
            p += 360 * Math.Round((near - p) / 360);
            return p;
        }

        /// <summary>One axis's map at a state: trim, plant, settled controller, margins.</summary>
        public static Margins Map(Drive drive, double payload, Regime flight, double charge, FcSettings settings, int axis)
        {
            Trim trim = TrimAt(drive, payload, flight, charge, settings);
            return Measure(Loop(Snapshot(settings, trim), PlantAt(trim), axis));
        }

        // ---------------------------------------------------------------- the flown checks

        public struct FlownPoint
        {
            public double Hz;
            public Complex Flown, Map;

            public double SizeRatio => Flown.Magnitude / Map.Magnitude;
            public double PhaseDeg => (Flown / Map).Phase * RadToDeg;
        }

        /// <summary>
        /// The plant as flown (spec: the plant from the propulsion agrees with the flown one): the exact build at the trim's
        /// loadout and charge, rigid, armed and held at the trim's throttle stick, then a roll setpoint sine of amplitude °/s at
        /// hz (the stick inverted through the rate curve at every step) for four seconds; over the last three (whole cycles at
        /// a whole hz), the ratio of the gyro's roll (the step's reading) to the roll mix of the motor commands (the step's
        /// last loop), against the map's plant there.
        /// </summary>
        public static FlownPoint FlyPlant(Trim trim, Plant plant, FcSettings settings, double hz, double amplitude = 5)
        {
            FlightCore core = Hover(trim, settings);
            FlightController fc = core.Controller;
            bool[] cw = trim.Drive.Clockwise();
            const int settle = 1000, measured = 3000;
            Complex g = 0, u = 0;
            for (int k = 0; k < settle + measured; k++)
            {
                double t = k * Dt, setpoint = amplitude * Math.Sin(2 * Math.PI * hz * t);
                double gyro = FlightCore.Gyro(core.State.BodyRate).Roll;
                core.Advance(Stick(core, trim.Stick, RollStick(fc, setpoint)));
                double mix = 0;
                for (int c = 0; c < 4; c++) mix += Mix(0, c, cw[c]) * core.Trace.RotorCommand[c] / 4;
                if (k < settle) continue;
                Complex e = Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * (k - settle) * Dt);
                g += gyro * e;
                u += mix * e;
            }
            return new FlownPoint { Hz = hz, Flown = g / u, Map = plant.At(0, hz) };
        }

        /// <summary>
        /// The controller as run (the self-check): the settled controller of the trim looped on with a roll gyro sine of
        /// amplitude °/s at hz for two seconds; over the last (whole cycles), the roll mix of its duty over the gyro, against
        /// −C at the dynamic notches' centres the run ends with.
        /// </summary>
        public static FlownPoint RunController(FcSettings settings, Trim trim, double hz, double amplitude = 0.5)
        {
            Controller c = Snapshot(settings, trim);
            bool[] cw = trim.Drive.Clockwise();
            var stick = new StickSample { Arm = true, Throttle = trim.Stick };
            int settle = FlightController.LoopHz, measured = FlightController.LoopHz;
            Complex g = 0, u = 0;
            FcState s = c.State;
            for (int k = 0; k < settle + measured; k++)
            {
                double gyro = amplitude * Math.Sin(2 * Math.PI * hz * k * T4);
                c.Driver.Loop(ref s, stick, new Axes3 { Roll = gyro });
                if (k < settle) continue;
                double mix = 0;
                for (int m = 0; m < 4; m++) mix += Mix(0, m, cw[m]) * c.Driver.Duty[m] / 4;
                Complex e = Complex.FromPolarCoordinates(1, -2 * Math.PI * hz * k * T4);
                g += gyro * e;
                u += mix * e;
            }
            var after = new Controller(settings, c.Fc, s);
            return new FlownPoint { Hz = hz, Flown = -u / g, Map = after.At(0, hz) };
        }

        public struct Ring
        {
            /// <summary>The ringing's frequency from the extrema's spacing, Hz.</summary>
            public double Hz;

            /// <summary>The roll rate's extrema after the doublet (°/s) and their times (s from the doublet's start).</summary>
            public double[] Peaks, Times;

            /// <summary>Each same-side peak over the one before on its side (Peaks[k + 2] / Peaks[k]).</summary>
            public double[] Ratios;

            /// <summary>Each peak-to-peak swing over the one a cycle before (|P[k+3] − P[k+2]| / |P[k+1] − P[k]|): the swing
            /// cancels the slow drift the I term leaves under the ringing, which a same-side ratio folds in.</summary>
            public double[] Swings;
        }

        /// <summary>
        /// The ring-down (spec): the exact build at the trim held at its throttle stick, feedforward off, a roll setpoint
        /// doublet of ± amplitude °/s, side s a side; the roll rate's extrema from the doublet's end while they exceed 2 % of
        /// the first, their spacing's frequency and each same-side ratio.
        /// </summary>
        public static Ring RingDown(Trim trim, FcSettings settings, double amplitude = 20, double side = 0.060)
        {
            settings.f_roll = settings.f_pitch = settings.f_yaw = 0;
            FlightCore core = Hover(trim, settings);
            FlightController fc = core.Controller;
            const int span = 1500;
            var rate = new double[span];
            for (int k = 0; k < span; k++)
            {
                double t = k * Dt, setpoint = t < side ? amplitude : t < 2 * side ? -amplitude : 0;
                core.Advance(Stick(core, trim.Stick, RollStick(fc, setpoint)));
                rate[k] = FlightCore.Gyro(core.State.BodyRate).Roll;
            }
            var peaks = new List<double>();
            var times = new List<double>();
            int from = (int)Math.Ceiling(2 * side / Dt);
            for (int k = from + 1; k < span - 1; k++)
            {
                bool max = rate[k] > rate[k - 1] && rate[k] >= rate[k + 1], min = rate[k] < rate[k - 1] && rate[k] <= rate[k + 1];
                if (!max && !min) continue;
                if (peaks.Count > 0 && Math.Abs(rate[k]) < 0.02 * Math.Abs(peaks[0])) break;
                // A parabola through the three samples for the extremum's time and value.
                double y0 = rate[k - 1], y1 = rate[k], y2 = rate[k + 1], den = y0 - 2 * y1 + y2;
                double dx = den != 0 ? 0.5 * (y0 - y2) / den : 0;
                peaks.Add(y1 - 0.25 * (y0 - y2) * dx);
                times.Add((k + dx) * Dt);
            }
            var ring = new Ring { Peaks = peaks.ToArray(), Times = times.ToArray(), Hz = double.NaN };
            if (times.Count >= 3) ring.Hz = (times.Count - 1) / (2 * (times[times.Count - 1] - times[0]));
            var ratios = new List<double>();
            for (int k = 0; k + 2 < peaks.Count; k++) ratios.Add(peaks[k + 2] / peaks[k]);
            ring.Ratios = ratios.ToArray();
            var swings = new List<double>();
            for (int k = 0; k + 3 < peaks.Count; k++) swings.Add(Math.Abs(peaks[k + 3] - peaks[k + 2]) / Math.Abs(peaks[k + 1] - peaks[k]));
            ring.Swings = swings.ToArray();
            return ring;
        }

        // The exact build at the trim's loadout and charge (rigid; no draws, ring, wake, ground or wind), armed at 500 m and
        // held at the trim's throttle stick for two seconds, sticks centred.
        static FlightCore Hover(Trim trim, FcSettings settings)
        {
            var core = new FlightCore(new FlightSetup
            {
                Seed = 1, World = FlightWorld.Floor(), Mass = trim.Drive.Spec.BuildMass(new Loadout { Payload = trim.Payload, Legs = true }),
                Propulsion = trim.Drive.Build(), Settings = settings, StartPosition = new Double3(0, 500, 0), StartPackCharge = trim.Charge,
                StartFlying = true, StartThrottle = trim.Stick,
            });
            Arm(core);
            for (int k = 0; k < 2000; k++) core.Advance(Stick(core, trim.Stick, 0));
            return core;
        }

        static StickSample Stick(FlightCore core, double throttle, double roll) =>
            new StickSample { HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = throttle, Roll = roll };

        // The roll stick whose settled setpoint is the given °/s (the rate curve inverted, its sign kept).
        static double RollStick(FlightController fc, double setpoint)
        {
            if (setpoint == 0) return 0;
            double s = Invert(x => fc.SetpointOf(0, x), Math.Abs(setpoint));
            return setpoint < 0 ? -s : s;
        }

        public struct Push
        {
            /// <summary>The roll P term's boost and the roll I gain over its rest, each at its peak and at most from 0.4 s on.</summary>
            public double PeakP, PeakI, LateP, LateI;

            /// <summary>The I gain at rest, measured, over the controller's own Ki.</summary>
            public double RestI;

            /// <summary>FcState.AntiGravity's peak: the filtered throttle rate (Controller.AntiGravityOverride takes it).</summary>
            public double PeakAntiGravity;
        }

        /// <summary>
        /// Anti-gravity's push (spec): the controller alone, armed and settled at the throttle command from, a still roll
        /// gyro of 1 °/s; the throttle command (rcCommand) ramped to `to` over seconds, then held. Per loop, the P boost
        /// FlightController.Loop applies (1 + AntiGravity × gain × p_gain from the state the loop starts with) and the I gain
        /// measured from the I term's growth over the error, both over their rest.
        /// </summary>
        public static Push AntiGravity(FcSettings settings, Trim trim, double from = 0.7, double to = 0.3, double seconds = 0.060)
        {
            var fc = new FlightController(settings, trim.Drive.Clockwise());
            var s = new FcState();
            fc.Reset(ref s, default);
            var driver = new ControllerDriver(fc, trim.State.RotorSpeed, trim.BusVolts);
            driver.Run(ref s, new StickSample { Arm = false }, 64, default);
            driver.Run(ref s, new StickSample { Arm = true }, 64, default);
            var gyro = new Axes3 { Roll = 1 };
            double StickAt(double command) => Invert(x => (fc.ThrottleCommandOf(x) - 1000) / 1000, command);
            driver.Run(ref s, new StickSample { Arm = true, Throttle = StickAt(from) }, 2 * FlightController.LoopHz, gyro);
            var c = new Controller(settings, fc, s);
            fc.Gains(0, out _, out double ki, out _, out _);
            var push = new Push();
            int ramp = (int)Math.Round(seconds * FlightController.LoopHz), late = (int)Math.Round(0.4 * FlightController.LoopHz);
            for (int k = -400; k < 4000; k++)
            {
                double command = k < 0 ? from : k < ramp ? from + (to - from) * k / ramp : to;
                c.State = s;
                double pBoost = c.PBoost, iterm = s.ITerm.Roll;
                driver.Loop(ref s, new StickSample { Arm = true, Throttle = StickAt(command) }, gyro);
                double error = -s.GyroFiltered.Roll, iGain = (s.ITerm.Roll - iterm) / (FlightController.LoopDt * error) / ki;
                if (k < 0)
                {
                    push.RestI = iGain;
                    continue;
                }
                push.PeakAntiGravity = Math.Max(push.PeakAntiGravity, c.State.AntiGravity);
                push.PeakP = Math.Max(push.PeakP, pBoost);
                push.PeakI = Math.Max(push.PeakI, iGain);
                if (k >= late)
                {
                    push.LateP = Math.Max(push.LateP, pBoost);
                    push.LateI = Math.Max(push.LateI, iGain);
                }
            }
            return push;
        }

        // ---------------------------------------------------------------- the arm modes (bench)

        /// <summary>The arms' band, Hz: design 7's 40–70 Hz, widened to 80 Hz where the sim's roll mode sits near 68 Hz.</summary>
        public const double ArmFromHz = 40, ArmToHz = 80;

        public struct ArmGain
        {
            /// <summary>The largest |L| over the band and where; the largest |L| of the frame's elastic turn alone (the modal
            /// part) and where, and |L| there.</summary>
            public double Zeta, PeakHz, Loop, Modal, ModalHz, LoopAtModal;

            /// <summary>The modes' frequencies inside the band, Hz.</summary>
            public double[] ModesHz;
        }

        /// <summary>Every airframe mode's frequency at a trim's build, Hz, lowest first; mountScale multiplies the strapped
        /// mounts' stiffness (1: as built; large: the cargo, the coil and the pack turning with the plates).</summary>
        public static double[] AirframeModesHz(Trim trim, double mountScale = 1)
        {
            AirframeModesSpec ms = trim.Drive.Spec.BuildModes();
            ms.MountStiffness *= mountScale;
            PropulsionSpec ps = trim.Drive.Build();
            var hubs = new Double3[4];
            for (int i = 0; i < 4; i++) hubs[i] = ps.Motors[i].Position;
            var modes = new AirframeModes(ms, trim.Mass, hubs);
            var hz = new double[modes.Count];
            for (int m = 0; m < modes.Count; m++) hz[m] = modes.Frequency(m);
            return hz;
        }

        /// <summary>
        /// The loop gain at the arms' modes (design 7, D-TBD-6): the trim's airframe modes (AirframeModesSpec at the arm
        /// damping zeta) driven at 1 kHz by a thrust differential along the axis's column and the props' own damping of the
        /// hubs' elastic velocity (∂T/∂v at the trim's speed), as FlightCore.Advance takes them; the body's acceleration and
        /// the frame's turn rate per newton, P = (thrust per duty)·S·[Δ·A(z)/(z − 1) + F(z)/z]·R; the largest |L| over
        /// ArmFromHz–ArmToHz and the largest of its modal part alone.
        /// </summary>
        public static ArmGain ArmModes(Trim trim, Plant plant, Controller c, int axis, double zeta)
        {
            DroneSpec spec = trim.Drive.Spec;
            AirframeModesSpec ms = spec.BuildModes();
            ms.ArmDamping = zeta;
            PropulsionSpec ps = trim.Drive.Build();
            var hubs = new Double3[4];
            for (int i = 0; i < 4; i++) hubs[i] = ps.Motors[i].Position;
            var modes = new AirframeModes(ms, trim.Mass, hubs);
            var prop = new Propulsion(ps);
            bool[] cw = trim.Drive.Clockwise();
            Double3 com = trim.Mass.Properties.CenterOfMass;
            Sym3 inv = trim.Mass.Properties.InverseInertia;
            var damping = new double[4];
            for (int i = 0; i < 4; i++)
            {
                const double dv = 0.05;
                prop.Aero(trim.State.RotorSpeed[i], dv, out double up, out _);
                prop.Aero(trim.State.RotorSpeed[i], -dv, out double down, out _);
                damping[i] = (up - down) / (2 * dv);
            }
            const int steps = 6000;
            var a = new double[steps];
            var f = new double[steps];
            ModeSet q = default, rate = default;
            for (int k = 0; k < steps; k++)
            {
                Corners thrust = default;
                double lift = 0;
                Double3 moment = default;
                for (int i = 0; i < 4; i++)
                {
                    thrust[i] = (k == 0 ? Mix(axis, i, cw[i]) : 0) + damping[i] * modes.HubVelocity(rate, i);
                    lift += thrust[i];
                    moment = moment + Double3.Cross(hubs[i] - com, new Double3(0, thrust[i], 0));
                }
                a[k] = PilotAxis(axis, inv * moment);
                modes.Advance(ref q, ref rate, out _, thrust, new Double3(0, lift, 0), moment, Dt);
                f[k] = PilotAxis(axis, modes.FrameRate(rate));
            }
            var result = new ArmGain { Zeta = zeta };
            var inBand = new List<double>();
            for (int m = 0; m < modes.Count; m++)
                if (modes.Frequency(m) >= ArmFromHz && modes.Frequency(m) <= ArmToHz) inBand.Add(modes.Frequency(m));
            result.ModesHz = inBand.ToArray();
            for (double hz = ArmFromHz; hz <= ArmToHz; hz += 0.02)
            {
                double w = 2 * Math.PI * hz;
                Complex z1 = Complex.FromPolarCoordinates(1, w * Dt);
                Complex perNewton = plant.Acceleration(axis, hz) / a[0];
                Complex timing = Timing(hz) / (Dt / (z1 - 1)); // S·R
                Complex body = Dt * Dft(a, hz, Dt) / (z1 - 1), frame = Dft(f, hz, Dt) / z1;
                Complex ctl = c.At(axis, hz) * perNewton * timing * RadToDeg;
                double whole = (ctl * (body + frame)).Magnitude, modal = (ctl * frame).Magnitude;
                if (whole > result.Loop)
                {
                    result.Loop = whole;
                    result.PeakHz = hz;
                }
                if (modal > result.Modal)
                {
                    result.Modal = modal;
                    result.ModalHz = hz;
                    result.LoopAtModal = whole;
                }
            }
            return result;
        }

        // ---------------------------------------------------------------- the flown dynamic notches (bench)

        /// <summary>The dynamic notches' centres [axis, notch], Hz, after a full build's hover (ShakeScenario.Setup: the
        /// draws, the ring, the own wake, the flapping and the modes) held by the sim pilot for the given seconds.</summary>
        public static double[,] FlownNotches(DroneSpec spec, double payload, ulong seed, double seconds = 8)
        {
            FlightSetup setup = ShakeScenario.Setup(spec, payload, seed);
            setup.StartPackCharge = 1;
            var core = new FlightCore(setup);
            Arm(core);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            for (int k = 0; k < seconds * 1000; k++) core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
            var hz = new double[3, FilterBank.DynNotchCountMax];
            FcState s = core.State.Fc;
            for (int a = 0; a < 3; a++)
                for (int p = 0; p < core.Controller.Filters.NotchCount; p++) hz[a, p] = FilterBank.NotchHz(ref s, p)[a];
            return hz;
        }

        public static string F(double x, string format) => x.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
    }
}
