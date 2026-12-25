using System;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// air-and-battery's flights of the pack (w26-air-and-battery 1.2, design 2.7 and 2.8): the exact drone (the file's, no per-flight
    /// draws) with Cargo kg, legs on, on full packs carrying drone.json's cells (design 2.4's provisional set until task 1.3).
    /// <list type="bullet">
    /// <item>The punch (Bench): the propulsion on a body held at rest in still air, its duty holding the thrust at the weight (the
    /// hover), PunchSeconds of full command PunchAt seconds in, then the hover's duty again, beside a twin that never punches (the
    /// hover's own level at each moment: the drain and the slow pair move it 0.3 V in 30 s). Held, the load is the hover's before and
    /// after and full command's in between, as the spec's flight has it; a free drone's climb out unloads its rotors (the inflow),
    /// which the bench (task 1.4) flies and prints.</item>
    /// <item>The cold hover (Fly): FlightCore under the closed-loop pilot HoverHeight above the floor in still air for
    /// ColdSeconds, the per-second means of the mixer, the bus and the packs' temperature.</item>
    /// <item>The flown punch (FlyPunch): the same hover, the throttle stick held full for PunchSeconds, then the pilot holds the
    /// height it reached; each step's bus and the controller's sag filter, each field's published voltage.</item>
    /// </list>
    /// The two known-wrong packs of design 2.8: the pure resistor (PureResistor) and the isothermal pack (Isothermal). The suite
    /// asserts them (BatteryTests); tools/flightbench/handcalc/cell_model.py's section 4 has the hand numbers.
    /// </summary>
    public static class BatteryScenario
    {
        public const double Cargo = 3, HoverHeight = 100, PunchAt = 60, PunchSeconds = 3, AfterSeconds = 30, ColdSeconds = 300;
        public const ulong Seed = 0x450F;

        /// <summary>The kept-warm packs' start, °C (assumed: design 2.4 and D-TBD-c, packs kept in a warm pocket until the flight).</summary>
        public const double KeptWarm = 20;

        /// <summary>The held hover's duty loop, per step and per share of the weight (assumed, for a hold well inside the motors'
        /// lag: about 140 ms).</summary>
        public const double HoldGain = 0.002;

        const double G = 9.80665, H = FlightController.LoopDt, Dt = FlightCore.Dt;

        // ---- the known-wrong packs (design 2.8) ----

        /// <summary>drone.json's packs as one resistor each: R0 each charge's own 10 s resistance at T_r, R0 + R1(1 − e^(−10/τ1)) +
        /// R2(1 − e^(−10/τ2)), and no pairs (R1 = R2 = 0, so each pair holds 0 V and no heat).</summary>
        public static DroneSpec PureResistor()
        {
            DroneSpec spec = DroneSpec.Parse(RepositoryDrone.Text());
            foreach (DronePack pack in spec.Packs)
            {
                CellSpec c = pack.Cell;
                for (int k = 0; k < c.Soc.Length; k++)
                {
                    double t1 = c.R1[k] * c.C1, t2 = c.R2[k] * c.C2;
                    c.R0[k] += c.R1[k] * (1 - DetMath.Exp(-10 / t1)) + c.R2[k] * (1 - DetMath.Exp(-10 / t2));
                    c.R1[k] = c.R2[k] = 0;
                }
            }
            return spec;
        }

        /// <summary>drone.json's packs with an infinite heat capacity: their temperature is held at the start's.</summary>
        public static DroneSpec Isothermal()
        {
            DroneSpec spec = DroneSpec.Parse(RepositoryDrone.Text());
            foreach (DronePack pack in spec.Packs) pack.Cell.SpecificHeat = double.PositiveInfinity;
            return spec;
        }

        // ---- the punch, held ----

        public struct Punch
        {
            /// <summary>The bus, V: just before the punch; 0.2 s and 3 s into it (its last step); 0.5 s, 5 s and 30 s after it, and
            /// the twin's then. Full command's thrust over the weight 0.2 s and 3 s in. The packs' temperature at the end, °C.</summary>
            public double Before, At02, At3, After05, After5, After30, Twin05, Twin5, Twin30, Tw02, Tw3, Temperature;

            /// <summary>The lag's drop through the punch, 0.2 s to 3 s, V.</summary>
            public double Drop => At02 - At3;

            /// <summary>Under the twin's hover 0.5 s, 5 s and 30 s after the punch, V.</summary>
            public double Under05 => Twin05 - After05;
            public double Under5 => Twin5 - After5;
            public double Under30 => Twin30 - After30;

            /// <summary>The spec's "The lag and the recovery": at least 0.3 V lower 3 s in than 0.2 s in, at least 0.3 V under the
            /// hover's own level 0.5 s after, within 0.1 V of it 30 s after.</summary>
            public bool Passes => Drop >= 0.3 && Under05 >= 0.3 && Math.Abs(Under30) <= 0.1;
        }

        // The propulsion held at rest, its duty holding the thrust at the weight unless it is at full command.
        sealed class Held
        {
            readonly Propulsion _prop;
            readonly double _weight;
            FlightState _s;
            double _duty = 0.5;

            public double Thrust;

            public Held(DroneSpec spec, double weight, double temperature)
            {
                _prop = new Propulsion(spec.BuildPropulsion());
                _weight = weight;
                _s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
                _prop.StartPacks(ref _s, temperature);
            }

            public double Temperature => (_s.PackTemperature0 + _s.PackTemperature1) / 2;

            /// <summary>One step; the bus at its end, V.</summary>
            public double Step(bool full)
            {
                double d = full ? 1 : _duty;
                var duty = new Corners { RearRight = d, FrontRight = d, RearLeft = d, FrontLeft = d };
                _prop.BeginStep(_s);
                var loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++) _prop.SubStep(ref _s, duty, true, H, ref loads);
                _prop.StepPacks(ref _s, Dt);
                Thrust = (loads.Thrust.RearRight + loads.Thrust.FrontRight + loads.Thrust.RearLeft + loads.Thrust.FrontLeft) / loads.SubSteps;
                if (!full) _duty += HoldGain * (_weight - Thrust) / _weight;
                return loads.Volts;
            }
        }

        /// <summary>The spec's punch (design 2.7's first column by default: Mild, the packs at 15 °C), held.</summary>
        public static Punch Bench(DroneSpec spec, double temperature = Air.ReferenceTemperature, double cargo = Cargo)
        {
            double weight = spec.BuildMass(new Loadout { Payload = cargo, Legs = true }).Properties.Mass * G;
            var held = new Held(spec, weight, temperature);
            var twin = new Held(spec, weight, temperature);
            int punch = (int)(PunchAt * 1000), release = punch + (int)(PunchSeconds * 1000), end = release + (int)(AfterSeconds * 1000);
            var r = new Punch();
            for (int k = 1; k <= end; k++)
            {
                double bus = held.Step(k > punch && k <= release), level = twin.Step(false);
                if (k == punch) r.Before = bus;
                if (k == punch + 200)
                {
                    r.At02 = bus;
                    r.Tw02 = held.Thrust / weight;
                }
                if (k == release)
                {
                    r.At3 = bus;
                    r.Tw3 = held.Thrust / weight;
                }
                if (k == release + 500) { r.After05 = bus; r.Twin05 = level; }
                if (k == release + 5000) { r.After5 = bus; r.Twin5 = level; }
                if (k == end) { r.After30 = bus; r.Twin30 = level; }
            }
            r.Temperature = held.Temperature;
            return r;
        }

        // ---- the flights ----

        public static FlightSetup Setup(DroneSpec spec, AirSpec air, double packTemperature = double.NaN, double charge = 1, FcSettings? settings = null)
        {
            return CrosswindScenario.PromptStartOnTheUnprotectedEsc(new FlightSetup // in the air
            {
                Seed = Seed, World = FlightWorld.Floor(), Mass = spec.BuildMass(new Loadout { Payload = Cargo, Legs = true }),
                Propulsion = spec.BuildPropulsion(), Aero = spec.BuildAero(), Wind = WindSetup.Of(WindLevel.Still),
                VortexRing = spec.BuildVortexRing(), GroundEffect = spec.BuildGroundEffect(), RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(), Interference = spec.BuildInterference(),
                StartPosition = new Double3(0, HoverHeight, 0), StartPackCharge = charge, Air = air, StartPackTemperature = packTemperature,
                Settings = settings ?? FcSettings.Default,
            });
        }

        public struct Hover
        {
            /// <summary>Each second's means, by second from the pilot's first: the mixer throttle (0–1), the bus (V) and the packs'
            /// temperature (°C, their mean); Start and End the packs' temperature at the start and after the last step.</summary>
            public double[] Mixer, Bus, Temperature;
            public double Start, End;

            /// <summary>The hover's mixer at liftoff: its 4th and 5th seconds, the pilot settled from the start's drop.</summary>
            public double Liftoff => (Mixer[3] + Mixer[4]) / 2;
        }

        const int Arm = 16;

        static StickSample Sticks(FlightCore core, SimPilot pilot, int k)
        {
            long us = core.State.Step * FlightCore.StepUs;
            return k < Arm ? new StickSample { HostUs = us, Arm = k >= 8 } : pilot.Sticks(core, us);
        }

        /// <summary>The setup's hover for seconds, armed in 16 steps and held by SimPilot at the start.</summary>
        public static Hover Fly(FlightSetup setup, int seconds)
        {
            var core = new FlightCore(setup);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            var h = new Hover { Mixer = new double[seconds], Bus = new double[seconds], Temperature = new double[seconds], Start = core.State.PackTemperature0 };
            int end = Arm + seconds * 1000;
            for (int k = 0; k < end; k++)
            {
                core.Advance(Sticks(core, pilot, k));
                if (k < Arm) continue;
                ref readonly FlightState s = ref core.State;
                int second = (k - Arm) / 1000;
                h.Mixer[second] += (s.Fc.Throttle - 1000) / 1000 / 1000;
                h.Bus[second] += core.Propulsion.BusVolts / 1000;
                h.Temperature[second] += (s.PackTemperature0 + s.PackTemperature1) / 2 / 1000;
            }
            h.End = (core.State.PackTemperature0 + core.State.PackTemperature1) / 2;
            return h;
        }

        /// <summary>A cold hover's comparison with a warm one (the spec's "A cold pack sags hard and warms in flight"): the cold's
        /// mixer over the warm's at liftoff (0–1); the cold packs' warming over the flight, K; the cold's excess over the warm's
        /// throttle at its largest (from the 4th second) less its excess over the last 10 s, the throttle's coming back.</summary>
        public struct Cold
        {
            public double Over, Warming, Largest, LargestAt, AtEnd;
            public double Back => Largest - AtEnd;

            /// <summary>At least 3 points over at liftoff, 15 K warmer, 2 points back.</summary>
            public bool Passes => Over >= 0.03 && Warming >= 15 && Back >= 0.02;
        }

        public static Cold Compare(in Hover cold, in Hover warm)
        {
            int n = cold.Mixer.Length;
            var c = new Cold { Over = cold.Liftoff - warm.Liftoff, Warming = cold.End - cold.Start, Largest = double.MinValue };
            for (int t = 3; t < n; t++)
            {
                double gap = cold.Mixer[t] - warm.Mixer[t];
                if (gap > c.Largest)
                {
                    c.Largest = gap;
                    c.LargestAt = t + 1;
                }
                if (t >= n - 10) c.AtEnd += gap / 10;
            }
            return c;
        }

        static Hover _warm, _cold, _isothermal;

        /// <summary>The Frost hovers of ColdSeconds, flown once for the suite: on kept-warm packs, cold-soaked packs and cold-soaked
        /// isothermal packs.</summary>
        public static Hover FrostKeptWarm => _warm.Mixer != null ? _warm : _warm = Fly(Setup(RepositoryDrone.Spec(), AirScenario.Frost, KeptWarm), (int)ColdSeconds);
        public static Hover FrostColdSoaked => _cold.Mixer != null ? _cold : _cold = Fly(Setup(RepositoryDrone.Spec(), AirScenario.Frost), (int)ColdSeconds);
        public static Hover FrostIsothermal => _isothermal.Mixer != null ? _isothermal : _isothermal = Fly(Setup(Isothermal(), AirScenario.Frost), (int)ColdSeconds);

        // ---- the punch, flown ----

        public struct Flown
        {
            /// <summary>Each step's bus (V), the controller's sag filter (V) and the share sag compensation took off the motors' top,
            /// from the punch's first step for PunchSeconds and after seconds.</summary>
            public double[] Bus, Sag, Share;

            /// <summary>Each field (FlightCore.FieldSteps) of the whole flight: its steps' mean bus (V), the published pack voltage
            /// (V) and its low-voltage flag.</summary>
            public double[] FieldMean, Published;
            public bool[] Low;

            /// <summary>The controller's cells.</summary>
            public int Cells;
        }

        /// <summary>The setup's hover for hoverSeconds, the throttle stick held full for PunchSeconds, then the pilot holding the
        /// height reached for after seconds.</summary>
        public static Flown FlyPunch(FlightSetup setup, int hoverSeconds, int after)
        {
            var core = new FlightCore(setup);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            int punch = Arm + hoverSeconds * 1000, release = punch + (int)(PunchSeconds * 1000), end = release + after * 1000;
            int fields = end / FlightCore.FieldSteps;
            var f = new Flown
            {
                Bus = new double[end - punch], Sag = new double[end - punch], Share = new double[end - punch],
                FieldMean = new double[fields], Published = new double[fields], Low = new bool[fields],
            };
            double sum = 0;
            for (int k = 0; k < end; k++)
            {
                if (k == punch) pilot.HeldThrottle = 1;
                if (k == release)
                {
                    pilot.HeldThrottle = double.NaN;
                    pilot.Target = core.State.Position;
                }
                core.Advance(Sticks(core, pilot, k));
                double bus = core.Propulsion.BusVolts;
                if (k >= punch)
                {
                    f.Bus[k - punch] = bus;
                    f.Sag[k - punch] = core.State.Fc.SagVolts;
                    f.Share[k - punch] = core.Controller.SagAttenuation(core.State.Fc);
                }
                sum += bus;
                if ((k + 1) % FlightCore.FieldSteps == 0)
                {
                    int field = (k + 1) / FlightCore.FieldSteps - 1;
                    core.GetSignals(out FeedSignals signals);
                    f.FieldMean[field] = sum / FlightCore.FieldSteps;
                    f.Published[field] = signals.PackVolts;
                    f.Low[field] = signals.PackLow;
                    sum = 0;
                }
            }
            f.Cells = core.State.Fc.Cells;
            return f;
        }
    }
}
