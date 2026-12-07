using System;
using System.Globalization;
using Fpv450.App.Session;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Tests.Session
{
    // w25-pilot-asks 1.2 (D-149): the setup's cargo, 0.8–3.0 kg, with the drone's own weight beside it. The label tells the
    // truth: drone.json's mass build without cargo, legs on, lies within 0.2 kg of the label with half the line paid out
    // and with a full spool. And 3 kg flies: at 0.8, 1, 2 and 3 kg on a full pack in calm air, through the session's own
    // setup (SessionSetup.Build: the coil full, legs on, the player's default settings), the closed-loop pilot (SimPilot)
    // holds a hover 100 m up. Printed for each: the take-off mass, the thrust-to-weight (the four rotors' thrust at full
    // duty on a full pack, a body held at rest, as BatteryTests has it, over the take-off weight) and the hover command
    // (the mixer throttle and the stick on the default curve, the mean of the last two seconds of eight).
    public sealed class CargoTests
    {
        const double G = 9.80665;
        const ulong Seed = 0x450F;

        static string F(double x, string format = "0.000") => x.ToString(format, CultureInfo.InvariantCulture);

        [Test]
        public void TheLabelTellsTheTruth()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double half = spec.BuildMass(new Loadout { Payload = 0, Legs = true, CoilPaidOut = spec.Coil.FiberLength / 2 }).Properties.Mass;
            double full = spec.BuildMass(new Loadout { Payload = 0, Legs = true, CoilPaidOut = 0 }).Properties.Mass;
            TestContext.WriteLine($"the drone without cargo, legs on: {F(half)} kg with half the line paid out, {F(full)} kg on a full spool; "
                + $"the label: about {F(FlightChoices.DroneWithoutCargo, "0.0")} kg");
            Assert.That(half, Is.EqualTo(FlightChoices.DroneWithoutCargo).Within(0.2), "half the line paid out");
            Assert.That(full, Is.EqualTo(FlightChoices.DroneWithoutCargo).Within(0.2), "a full spool");
        }

        [Test]
        public void EachCargoHovers()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double thrust = FullThrust(spec);
            TestContext.WriteLine($"full duty on a full pack, at rest: {F(thrust, "0.0")} N from the four rotors");
            TestContext.WriteLine("| cargo | take-off mass | thrust-to-weight | hover: mixer throttle | hover: stick, default curve | vertical speed |");
            TestContext.WriteLine("|---|---|---|---|---|---|");
            foreach (double payload in new[] { FlightChoices.PayloadMin, 1, 2, FlightChoices.PayloadMax })
            {
                Hover(spec, payload, out double mass, out double mixer, out double stick, out double vy);
                double tw = thrust / (mass * G);
                TestContext.WriteLine($"| {F(payload, "0.0")} kg | {F(mass)} kg | {F(tw, "0.00")} | {F(100 * mixer, "0.0")} % | {F(100 * stick, "0.0")} % | {F(vy)} m/s |");
                Assert.That(tw, Is.GreaterThan(1), payload + " kg: the rotors lift more than the weight");
                Assert.That(mixer, Is.LessThan(0.9), payload + " kg: the hover leaves the throttle headroom");
                Assert.That(Math.Abs(vy), Is.LessThan(0.02), payload + " kg: it holds its height");
            }
        }

        // The four rotors' thrust after 2 s at full duty on a full pack, the body held at rest (BatteryTests' FullThrottle).
        static double FullThrust(DroneSpec spec)
        {
            var prop = new Propulsion(spec.BuildPropulsion());
            var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
            var full = new Corners { RearRight = 1, FrontRight = 1, RearLeft = 1, FrontLeft = 1 };
            var loads = new RotorLoads();
            for (int k = 0; k < 2000; k++)
            {
                prop.BeginStep(s);
                loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++) prop.SubStep(ref s, full, true, FlightController.LoopDt, ref loads);
            }
            return (loads.Thrust.RearRight + loads.Thrust.FrontRight + loads.Thrust.RearLeft + loads.Thrust.FrontLeft) / loads.SubSteps;
        }

        // The session's flight 100 m up with this cargo, the closed-loop pilot holding its place for 8 s: the take-off mass,
        // and the means of the last 2 s of the mixer throttle, the throttle stick and the vertical speed.
        static void Hover(DroneSpec spec, double payload, out double mass, out double mixer, out double stick, out double vy)
        {
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            var inputs = new SessionInputs
            {
                Drone = spec, Materials = materials, MaterialsHash = hash, Settings = FcSettingsStore.PlayerDefault,
                Choices = new FlightChoices { Payload = payload, Legs = true, Wind = WindLevel.Calm },
                Adjust = s => s.StartPosition += new Double3(0, 100, 0),
            };
            var core = new FlightCore(SessionSetup.Build(inputs, Seed, out Loadout loadout, out _));
            mass = spec.BuildMass(loadout).Properties.Mass;
            for (int k = 0; k < 8; k++) core.Advance(new StickSample { Arm = false });
            for (int k = 0; k < 8; k++) core.Advance(new StickSample { Arm = true });
            Assert.That(core.State.Armed, Is.True, "armed");
            var pilot = new SimPilot(core.Controller, core.State.Position);
            mixer = stick = vy = 0;
            int n = 0;
            for (int k = 0; k < 8000; k++)
            {
                core.Advance(pilot.Sticks(core, core.State.Step * FlightCore.StepUs));
                if (k < 6000) continue;
                mixer += (core.State.Fc.Throttle - 1000) / 1000;
                stick += pilot.Throttle;
                vy += core.State.Velocity.Y;
                n++;
            }
            mixer /= n;
            stick /= n;
            vy /= n;
        }
    }
}
