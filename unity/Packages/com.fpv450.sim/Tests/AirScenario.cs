using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// air-and-battery's flights of design 1.7 (w26-air-and-battery 1.1): the full command (FullCommand), the ring's entry
    /// (RingEntry) and the hover of "The hover follows the density" and "The hover command moves by the computed amount": the
    /// exact drone (the file's, no per-flight draws) at take-off with a full spool and 1 kg or 3 kg of cargo, legs on, with its
    /// rotors' whole air (the ring, the ground's reach, the own wake, the flapping, the interference) and its drag, hovers in still
    /// air HoverHeight above the floor on a full pack under the closed-loop pilot for HoverSeconds; the last MeanSeconds are
    /// averaged. No contacts: the motors stay at the reference's 15 °C, so the moves are the density's alone, as the
    /// hand calculation's (tools/flightbench/handcalc/air.py) are. The suite asserts it (AirTests). Since w26-air-and-battery 1.2 the
    /// packs fly without their cell blocks (model 123's n_s·OCV behind n_s·R/n_p, air.py's bus), so a cold air's cold pack (1.2's own
    /// scenario, BatteryScenario) does not move the density's numbers.
    /// </summary>
    public static class AirScenario
    {
        public const double HoverSeconds = 8, MeanSeconds = 2, HoverHeight = 100;
        public const ulong Seed = 0x450F;

        /// <summary>The setup's presets (design 1.6: φ 0.8, 0.8, 0 and 0.5) and the elevations the spec names.</summary>
        public static AirSpec Frost => new AirSpec { Temperature = -15, Humidity = 0.8 };
        public static AirSpec Cold => new AirSpec { Temperature = 0, Humidity = 0.8 };
        public static AirSpec Hot => new AirSpec { Temperature = 30, Humidity = 0.5 };
        public static AirSpec Mild(double elevation) => new AirSpec { Elevation = elevation };

        public struct Hover
        {
            /// <summary>Over the last MeanSeconds: the rotors' mean speed (rpm), the motors' mean current (A, each step's RMS), the
            /// mixer throttle (0–1, the controller's (throttle − 1000)/1000) and the height's drift (m).</summary>
            public double Rpm, Amps, Mixer, Drift;
        }

        public static FlightSetup Setup(DroneSpec spec, double cargo, AirSpec air)
        {
            var setup = new FlightSetup
            {
                Seed = Seed, World = FlightWorld.Floor(), Mass = spec.BuildMass(new Loadout { Payload = cargo, Legs = true }),
                Propulsion = spec.BuildPropulsion(), Aero = spec.BuildAero(), Wind = WindSetup.Of(WindLevel.Still),
                VortexRing = spec.BuildVortexRing(), GroundEffect = spec.BuildGroundEffect(), RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(), Interference = spec.BuildInterference(),
                StartPosition = new Double3(0, HoverHeight, 0), StartPackCharge = 1, Air = air,
            };
            GoldenFlights.WithoutTheCells(setup);
            return CrosswindScenario.PromptStartOnTheUnprotectedEsc(setup); // in the air
        }

        /// <summary>The setup's hover, armed in 16 steps and held by SimPilot at the start.</summary>
        public static Hover Fly(FlightSetup setup) => Fly(new FlightCore(setup), setup);

        public static Hover Fly(FlightCore core, FlightSetup setup)
        {
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            const int arm = 16;
            int end = arm + (int)(HoverSeconds * 1000), from = end - (int)(MeanSeconds * 1000);
            double rpm = 0, amps = 0, mixer = 0, start = 0;
            int n = 0;
            for (int k = 0; k < end; k++)
            {
                long us = core.State.Step * FlightCore.StepUs;
                core.Advance(k < arm ? new StickSample { HostUs = us, Arm = k >= 8 } : pilot.Sticks(core, us));
                if (k < from) continue;
                ref readonly FlightState s = ref core.State;
                if (k == from) start = s.Position.Y;
                for (int i = 0; i < 4; i++)
                {
                    rpm += s.RotorSpeed[i] * (60 / (2 * 3.141592653589793));
                    amps += DetMath.Sqrt(core.Propulsion.CurrentSquared(i) / FlightCore.Dt);
                }
                mixer += (s.Fc.Throttle - 1000) / 1000;
                n++;
            }
            return new Hover { Rpm = rpm / (4 * n), Amps = amps / (4 * n), Mixer = mixer / n, Drift = core.State.Position.Y - start };
        }

        /// <summary>air-and-battery's "Full command gains less than the density" (design 1.7): a rotor's thrust (N) at full command on a
        /// stiff bench supply (no resistance, a capacity that does not drain), the propulsion alone in still air, over its last step
        /// after 2 s, in air of densityRatio σ: the root of the motor's law alone, the pack's own change (task 1.2) apart.</summary>
        public static double FullCommand(double densityRatio)
        {
            PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
            foreach (DronePack pack in spec.Packs)
            {
                pack.Cell = null; // model 123's pack (w26-air-and-battery 1.2), made stiff
                pack.CellResistance = 1e-9;
                pack.CellCapacity = 1e9;
            }
            var prop = new Propulsion(spec, null, null, default, null, default, null, default, null, default, densityRatio);
            PropulsionTests.FullDuty(prop, 1, 2, out RotorLoads loads);
            return (loads.Thrust.RearRight + loads.Thrust.FrontRight + loads.Thrust.RearLeft + loads.Thrust.FrontLeft) / (4 * loads.SubSteps);
        }

        /// <summary>The descent's slow push, m/s²: the pilot's target sinks from rest at it, so the descent grows by 1 m/s in 4 s and
        /// the thrust at the ring's entry is the weight less this share and the drag (the drag at the entry's descent is the same in
        /// every air: ρV² with V ∝ ρ^(−½)).</summary>
        public const double DescentPush = 0.25;

        public struct Entry
        {
            /// <summary>The first VortexRingEntered event: its v_h (m/s), its η, the descent then (m/s) and when (s after the push
            /// began); NaN when no rotor entered.</summary>
            public double Induced, Rate, Descent, After;
        }

        /// <summary>
        /// air-and-battery's "The ring forms at the thin air's rate" (design 1.7): VortexRingScenario's loaded drone (its setup, the
        /// asymmetry's spreads off) hovers for VortexRingScenario.HoverSeconds, then the pilot's target sinks at DescentPush until a
        /// rotor enters its ring (η 0.45) or 40 s pass. The thrust then is the weight's in every air, so the entry's v_h is
        /// √(T/(2ρA)) at that weight.
        /// </summary>
        public static Entry RingEntry(FlightSetup setup)
        {
            var core = new FlightCore(setup);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            const int arm = 16;
            int push = arm + (int)(VortexRingScenario.HoverSeconds * 1000), end = push + 40000;
            var r = new Entry { Induced = double.NaN, Rate = double.NaN, Descent = double.NaN, After = double.NaN };
            for (int k = 0; k < end; k++)
            {
                long us = core.State.Step * FlightCore.StepUs;
                if (k >= push)
                {
                    double t = (k - push) * FlightCore.Dt;
                    pilot.Target = new Double3(0, setup.StartPosition.Y - 0.5 * DescentPush * t * t, 0);
                }
                core.Advance(k < arm ? new StickSample { HostUs = us, Arm = k >= 8 } : pilot.Sticks(core, us));
                for (int i = 0; i < core.Events.Count; i++)
                {
                    ref readonly FlightEvent e = ref core.Events[i];
                    if (e.Kind != EventKind.VortexRingEntered || k < push) continue;
                    r.Induced = e.C;
                    r.Rate = e.A;
                    r.Descent = -core.State.Velocity.Y;
                    r.After = (k - push + 1) * FlightCore.Dt;
                    return r;
                }
            }
            return r;
        }
    }
}
