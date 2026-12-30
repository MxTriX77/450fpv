using System;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Wind;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// ANGLE's flights (angle-mode): the repository's drone with its accelerometer on the player's rates, 300 m up in still air and begun
    /// flying at its hover, with every law of a pilot's flight but the drawn ones (the motors' tolerances, the placement, each rotor's own
    /// wake), so that a flight stands beside the hand's (tools/flightbench/handcalc/angle_mode.py).
    /// </summary>
    public static class AngleScenario
    {
        /// <summary>The player's rates, deadband and smoothing (fc-profiles §2d; FcSettingsStore.PlayerDefault's) on the core's settings.</summary>
        public static FcSettings Player()
        {
            FcSettings s = FcSettings.Default;
            s.roll_rc_rate = s.pitch_rc_rate = 5;
            s.roll_srate = s.pitch_srate = 25;
            s.roll_expo = s.pitch_expo = 45;
            s.yaw_rc_rate = 9;
            s.yaw_srate = 30;
            s.yaw_expo = 20;
            s.deadband = 4;
            s.yaw_deadband = 5;
            s.rc_smoothing_auto_factor = 80;
            s.f_roll = s.f_pitch = 80;
            s.feedforward_transition = 40;
            s.feedforward_jitter_factor = 12;
            s.feedforward_boost = 0;
            return s;
        }

        public static FlightSetup Setup(double payload = 2)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            setup.Mass = spec.BuildMass(new Loadout { Payload = payload, Legs = true });
            setup.Settings = Player();
            setup.Accel = spec.BuildAccel();
            setup.Wind = default;
            setup.Contacts = null;
            setup.Asymmetry = null;
            setup.RotorWake = null;
            setup.StartThrottle = double.NaN;
            return setup;
        }

        /// <summary>An armed sample at the core's step.</summary>
        public static StickSample Stick(FlightCore core, double throttle, double roll = 0, double pitch = 0, double yaw = 0, bool angle = true) => new StickSample
        {
            HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = throttle, Roll = roll, Pitch = pitch, Yaw = yaw,
        };

        /// <summary>The drone's true roll (right) and pitch (nose down), °.</summary>
        public static void True(FlightCore core, out double roll, out double pitch) => AttitudeEstimate.Of(core.State.Attitude, out roll, out pitch);
    }
}
