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
            HostUs = core.State.Step * FlightCore.StepUs, Arm = true, Throttle = throttle, Roll = roll, Pitch = pitch, Yaw = yaw, Angle = angle,
        };

        /// <summary>The roll or pitch stick whose ANGLE angle is deg, on the core's rates (the controller's own curve, by bisection).</summary>
        public static double StickFor(FlightCore core, double deg)
        {
            double lo = 0, hi = 1, want = Math.Abs(deg) / core.Settings.angle_limit * core.Controller.SetpointOf(0, 1);
            for (int k = 0; k < 50; k++)
            {
                double mid = 0.5 * (lo + hi);
                if (core.Controller.SetpointOf(0, mid) < want) lo = mid;
                else hi = mid;
            }
            return deg < 0 ? -hi : hi;
        }

        /// <summary>The throttle stick that holds a height, on the hover's stick (SimPilot's law).</summary>
        public static double Hold(FlightCore core, double height) =>
            Math.Max(0, Math.Min(1, core.StartThrottle + 0.1 * (height - core.State.Position.Y) - 0.1 * core.State.Velocity.Y));

        /// <summary>The rotors' thrust over the weight.</summary>
        public static double Lift(FlightCore core)
        {
            core.GetPose(out PoseFrame p);
            return (p.RotorThrust.RearRight + p.RotorThrust.FrontRight + p.RotorThrust.RearLeft + p.RotorThrust.FrontLeft) / (core.Body.Mass * -FlightCore.Gravity.Y);
        }

        /// <summary>What a flight in ANGLE did over its seconds: per whole second its height, its horizontal way and speed from the switch.</summary>
        public sealed class Row
        {
            public double Speed, Tilt, Throttle, LiftAtHalf;
            public readonly double[] Height = new double[4];
        }

        /// <summary>A cruise in acro trimmed at deg of nose down with the height held (HarnessPilot), then ANGLE on with the stick centred
        /// and the throttle held: the climb's rows (design 3).</summary>
        public static Row Climb(double deg, double speed, Action<FlightCore, StickSample> watch = null)
        {
            FlightSetup setup = Setup();
            double half = deg * Math.PI / 360;
            setup.StartAttitude = new Quat(Math.Sin(half), 0, 0, Math.Cos(half));
            setup.StartVelocity = new Double3(0, 0, speed);
            var core = new FlightCore(setup);
            var pilot = new HarnessPilot(core.Controller) { PitchDeg = -deg, Height = setup.StartPosition.Y, ThrottleStart = core.StartThrottle };
            StickSample stick = default;
            for (int k = 0; k < 30000; k++)
            {
                if (k % 33 == 0) pilot.See(HarnessPilot.Take(core.State, k, 0));
                stick = pilot.Sticks(k, k * FlightCore.StepUs);
                core.Advance(stick);
            }
            True(core, out _, out double pitch);
            var r = new Row { Speed = core.State.Velocity.Z, Tilt = pitch, Throttle = stick.Throttle };
            double y = core.State.Position.Y;
            for (int k = 1; k <= 3000; k++)
            {
                StickSample level = Stick(core, r.Throttle);
                core.Advance(level);
                watch?.Invoke(core, level);
                if (k == 500) r.LiftAtHalf = Lift(core);
                if (k % 1000 == 0) r.Height[k / 1000] = core.State.Position.Y - y;
            }
            return r;
        }

        /// <summary>The true tilt at which the drone first pushes sideways at accel (m/s²) with its thrust held at share of its weight by the
        /// throttle, the stick asking ask degrees after a second at it (design 4a).</summary>
        public static double TiltFor(double accel, double share, double ask)
        {
            var core = new FlightCore(Setup());
            double throttle = core.StartThrottle, roll = StickFor(core, ask);
            for (int k = 0; k < 4000; k++)
            {
                throttle = Math.Max(0, Math.Min(1, throttle + 0.0015 * (share - Lift(core))));
                core.Advance(Stick(core, throttle, k < 1000 ? 0 : roll));
                if (core.Trace.NetForce.X / core.Body.Mass < accel) continue;
                True(core, out double tilt, out _);
                return tilt;
            }
            return double.NaN;
        }

        /// <summary>The drone's true roll (right) and pitch (nose down), °.</summary>
        public static void True(FlightCore core, out double roll, out double pitch) => AttitudeEstimate.Of(core.State.Attitude, out roll, out pitch);
    }
}
