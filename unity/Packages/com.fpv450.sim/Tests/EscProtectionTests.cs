using System;
using System.Collections.Generic;
using System.Globalization;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.6a (design E, docs/reviews/w27-grinding.md section 3): the ESC's start, its duty limit by speed and its stall
    // restarts and stop, as its firmware's source sets them (EscFirmware). Every literal is the hand's (`python
    // tools/flightbench/handcalc/w27_grinding.py`, its sections 1 and 2: the firmwares' registers on this motor, on the cells' bus),
    // on Bluejay 0.21, which drone.json flies (D-183), and on BLHeli_S 16.7, the other family behind esc_disarm. The known-wrong is
    // model 124's ESC (PropulsionSpec.Esc null): the controller's duty at any speed, a stalled motor driven for good. Since 1.9e the
    // limit and the loss are read from the ESC's own clock (EscCatchTests); a free rotor's times are that hand's (w27_strikes.py, its section 7).
    public sealed class EscProtectionTests
    {
        const double Rpm = 60 / (2 * Math.PI), H = FlightController.LoopDt;
        const int Loaded = 0; // the rotor the bench loads, rear right

        /// <summary>drone.json's propulsion on a firmware (null: model 124's), at rest on a full pack at 15 °C.</summary>
        sealed class Bench
        {
            public readonly Propulsion Prop;
            public FlightState State = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
            public Corners Duty;
            public bool Armed = true;
            public double Time;

            /// <summary>heavy: a loaded rotor no torque speeds up, so Loop's rpm holds through its sub-step.</summary>
            public Bench(EscFirmware firmware, bool lag = true, bool heavy = false)
            {
                PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
                spec.Esc = firmware;
                if (!lag)
                    for (int i = 0; i < 4; i++) spec.Motors[i].EscTau = 1e-9;
                if (heavy) spec.Motors[Loaded].RotorInertia = 1e6;
                Prop = new Propulsion(spec);
                Prop.StartPacks(ref State, 15);
            }

            public double Speed => State.RotorSpeed[Loaded] * Rpm;
            public EscMode Mode => (EscMode)(Prop.EscModes & 0xF);
            public int Failed => (int)(Prop.EscModes >> 4 & 0xF);

            /// <summary>One sub-step, the loaded rotor held at rpm when given.</summary>
            public void Loop(double? rpm = null)
            {
                if (rpm != null) State.RotorSpeed[Loaded] = rpm.Value / Rpm;
                Prop.BeginStep(State);
                var loads = new RotorLoads();
                Prop.SubStep(ref State, Duty, Armed, H, ref loads);
                Time += H;
            }
        }

        static EscFirmware Bluejay => EscFirmware.Of(EscDisarm.Bluejay);
        static EscFirmware BlheliS => EscFirmware.Of(EscDisarm.BlheliS);

        static string F(double x, string format = "0.000") => x.ToString(format, CultureInfo.InvariantCulture);

        // Spec "The low-rpm limit by speed": a full command on a rotor held at each speed; the duty the ESC drives it at, in the initial
        // run (its last revolution: BLHeli_S's Pwm_Limit has climbed to 185 of 255, over every limit here) and in the run. The hand's
        // staircase, 9 x (255 div H) and 5 x (255 div H) of 255 with H = floor(44642.9 / rpm), each printed to 0.1 %.
        [Test]
        public void TheLowRpmLimitIsTheFirmwaresStaircase()
        {
            double[] rpm = { 200, 300, 500, 750, 1000, 1500, 2000, 2500, 3000, 3500, 4000, 4500, 4960, 5000, 6000 };
            double[] blheliRun = { 9.8, 9.8, 9.8, 14.1, 17.6, 28.2, 38.8, 52.9, 63.5, 74.1, 81.2, 98.8, 98.8, 100, 100 };
            double[] blheliInitial = { 9.8, 9.8, 9.8, 9.8, 9.8, 15.7, 21.6, 29.4, 35.3, 41.2, 45.1, 54.9, 54.9, 60.8, 70.6 };
            double[] bluejayRun = { 3.5, 3.5, 7.1, 14.1, 17.6, 28.2, 38.8, 52.9, 63.5, 74.1, 81.2, 98.8, 98.8, 100, 100 };
            Clauses.All(c =>
            {
                foreach ((string name, EscFirmware firmware, double[] run) in new[] { ("BLHeli_S", BlheliS, blheliRun), ("Bluejay", Bluejay, bluejayRun) })
                {
                    string line = name + ", initial run / run, %:";
                    for (int k = 0; k < rpm.Length; k++)
                    {
                        (double initial, double full) = Limits(firmware, rpm[k]);
                        line += $" {rpm[k]} rpm {F(initial, "0.0")} / {F(full, "0.0")};";
                        c.That(full, Is.EqualTo(run[k]).Within(0.051), $"{name}'s run at {rpm[k]} rpm");
                        c.That(initial, Is.EqualTo(firmware.StartRamp > 0 ? blheliInitial[k] : 2.0).Within(0.051), $"{name}'s initial run at {rpm[k]} rpm");
                    }
                    TestContext.Out.WriteLine(line);
                }
                c.That(Limits(Bluejay, 4961).run, Is.EqualTo(100).Within(1e-9), "full duty from 4961 rpm");
                c.That(Limits(null, 1000).run, Is.EqualTo(100).Within(0.01), "the known-wrong limits nothing");
            });
        }

        // The duty of a full command on a rotor held at rpm, %: at the initial run's end and in the run.
        static (double initial, double run) Limits(EscFirmware firmware, double rpm)
        {
            var b = new Bench(firmware, false, true);
            b.Duty[Loaded] = 1;
            for (int k = 0; k < 4; k++) b.Loop(0); // from rest: a start
            double initial = 0;
            for (int k = 0; k < 8000 && b.Mode != EscMode.Run; k++)
            {
                if (b.Mode == EscMode.InitialRun) initial = b.State.EscCommand[Loaded] * 100;
                b.Loop(rpm);
            }
            for (int k = 0; k < 100; k++) b.Loop(rpm);
            return (initial, b.State.EscCommand[Loaded] * 100);
        }

        // Spec "A held rotor draws the start's limit and is stopped": a rotor no drive turns, armed at the command of 0.4 of stick. The
        // hand: 5.1 A on Bluejay (25.7 A on BLHeli_S) through 3 (4) starts of 1.54 s, 0.10 s (0.21 s) apart, stopped 4.91 s (6.88 s) from
        // the arm with 5.5 J (183.0 J) in its winding, for good until a disarm of 0.304 s. The known-wrong drives it at 0.405 of duty for good, about 100 A.
        [TestCase(EscDisarm.Bluejay, 3, 5.1, 0.10, 4.91, 5.5)]
        [TestCase(EscDisarm.BlheliS, 4, 25.7, 0.21, 6.88, 183.0)]
        public void AHeldRotorDrawsItsStartAndIsStopped(EscDisarm family, int starts, double amps, double pause, double stoppedAt, double heat)
        {
            var b = new Bench(EscFirmware.Of(family));
            b.Prop.SetMotor(Loaded, 1, 10); // N·m: nothing turns it
            b.Duty[Loaded] = 0.405;
            var began = new List<double>();
            var failed = new List<double>();
            double most = 0, joules = 0, stop = double.NaN;
            EscMode was = EscMode.Off;
            // The winding's 0.046 ohm at 20 °C, at the air's 15 °C (0.393 %/K).
            double winding = RepositoryDrone.Spec().Internals[Loaded].WindingResistance * (1 - 5 * 0.00393);
            while (b.Time < 30)
            {
                b.Loop();
                most = Math.Max(most, b.Prop.MotorAmps(Loaded));
                joules += b.Prop.MotorAmps(Loaded) * b.Prop.MotorAmps(Loaded) * winding * H;
                if (b.Mode == EscMode.Startup && was != EscMode.Startup) began.Add(b.Time - H);
                if ((b.Prop.StartsFailed & 1 << Loaded) != 0) failed.Add(b.Time);
                if ((b.Prop.EscsStopped & 1 << Loaded) != 0) stop = b.Time;
                was = b.Mode;
            }
            EscMode atEnd = b.Mode;
            double idle = b.Prop.MotorAmps(Loaded);
            b.Armed = false;
            while (b.Time < 30.3) b.Loop();
            EscMode soon = b.Mode; // 0.3 s of zero throttle: under Bluejay's ten ticks of 32 ms less the half, 0.304 s
            while (b.Time < 30.306) b.Loop();
            EscMode disarmed = b.Mode;
            b.Armed = true;
            b.Prop.SetMotor(Loaded, 1, 0); // let go
            for (int k = 0; k < 8000; k++) b.Loop();

            var wrong = new Bench(null);
            wrong.Prop.SetMotor(Loaded, 1, 10);
            wrong.Duty[Loaded] = 0.405;
            while (wrong.Time < 8) wrong.Loop();
            TestContext.Out.WriteLine($"{family}: {F(most, "0.00")} A at most, {failed.Count} failed starts at {string.Join(", ", failed.ConvertAll(t => F(t)))} s, stopped at {F(stop)} s, "
                + $"{F(joules, "0.0")} J in the winding; at 30 s {atEnd}, {F(idle)} A; disarmed 0.300 s {soon}, 0.306 s {disarmed}; armed again and let go {b.Mode} at {F(b.Speed, "0")} rpm. "
                + $"The known-wrong at 8 s: {F(wrong.Prop.MotorAmps(Loaded), "0.0")} A");
            Clauses.All(c =>
            {
                c.That(most, Is.EqualTo(amps).Within(0.05), "the start's current");
                c.That(failed.Count, Is.EqualTo(starts), "the failed starts");
                for (int k = 0; k < failed.Count; k++) c.That(failed[k] - began[k], Is.EqualTo(1.54).Within(0.005), $"start {k + 1} lasts");
                for (int k = 1; k < began.Count; k++) c.That(began[k] - failed[k - 1], Is.EqualTo(pause).Within(0.001), $"the pause before start {k + 1}");
                c.That(stop, Is.EqualTo(stoppedAt).Within(0.01), "stopped");
                c.That(joules, Is.EqualTo(heat).Within(5).Percent, "the winding's heat");
                c.That((atEnd, idle), Is.EqualTo((EscMode.Stopped, 0.0)), "still stopped at 30 s, no current");
                c.That(soon, Is.EqualTo(EscMode.Stopped), "a disarm of 0.300 s does not clear it");
                c.That(disarmed, Is.EqualTo(EscMode.Off), "one of 0.304 s does");
                c.That((b.Mode, b.Speed > 4000), Is.EqualTo((EscMode.Run, true)), "armed again, it runs");
                c.That(wrong.Prop.MotorAmps(Loaded), Is.GreaterThan(80), "the known-wrong's stall current, for good");
            });
        }

        // Spec "A feed past the hump stops the rotor": the motor's torque under the limit peaks at 0.810 N·m, 2,030 rpm and 79.0 A at a
        // command of 0.405, so a held load of 0.70 N·m on the turning rotor leaves it above that speed and under that current, and one
        // of 0.90 N·m stops it, and its ESC after its failed starts. The known-wrong holds 0.90 N·m turning.
        [Test]
        public void ALoadPastTheHumpStopsTheRotor()
        {
            Bench under = Load(Bluejay, 0.70, 4), over = Load(Bluejay, 0.90, 8), wrong = Load(null, 0.90, 4);
            TestContext.Out.WriteLine($"0.70 N·m: {F(under.Speed, "0")} rpm, {F(under.Prop.MotorAmps(Loaded), "0.0")} A, {under.Mode}; 0.90 N·m: {F(over.Speed, "0")} rpm, {over.Mode} after "
                + $"{over.Failed} failed starts; the known-wrong at 0.90 N·m: {F(wrong.Speed, "0")} rpm, {F(wrong.Prop.MotorAmps(Loaded), "0.0")} A");
            Clauses.All(c =>
            {
                c.That(under.Mode, Is.EqualTo(EscMode.Run), "under the peak it runs");
                c.That(under.Speed, Is.GreaterThan(2030), "above the peak's speed");
                c.That(under.Prop.MotorAmps(Loaded), Is.LessThan(79.0), "under the peak's current");
                c.That((over.Mode, over.Speed), Is.EqualTo((EscMode.Stopped, 0.0)), "past it the rotor stops, and its ESC");
                c.That(wrong.Speed, Is.GreaterThan(500), "the known-wrong's rotor turns on");
            });
        }

        // The other three at the hover's 0.449 of duty, the loaded one at 0.405 for 2 s, then loaded for seconds (its bells' drag).
        static Bench Load(EscFirmware firmware, double torque, double seconds)
        {
            var b = new Bench(firmware) { Duty = new Corners { RearRight = 0.405, FrontRight = 0.449, RearLeft = 0.449, FrontLeft = 0.449 } };
            while (b.Time < 2) b.Loop();
            b.Prop.SetMotor(Loaded, 1, torque);
            while (b.Time < 2 + seconds) b.Loop();
            return b;
        }

        // A running rotor is lost two ways, each by its ESC's clock, and each family counts them as its source does. Stopped dead, its zero cross never comes:
        // BLHeli_S counts a failed start (run_to_wait_for_power_on_fail), Bluejay none, since the motor ran (exit_run_mode_on_timeout).
        // Slowed under the register's 0xF0, 1,302 eRPM or 186 rpm, but still turning, it leaves by run6_check_speed at a revolution's end: Bluejay counts
        // none, and BLHeli_S clears its count (run_to_wait_for_power_on). So, held from there, Bluejay's ESC stops after 3 failed starts
        // either way, and BLHeli_S's after 3 more or 4.
        [TestCase(EscDisarm.Bluejay, 0.0, 0, 3)]
        [TestCase(EscDisarm.Bluejay, 180.0, 0, 3)]
        [TestCase(EscDisarm.BlheliS, 0.0, 1, 3)]
        [TestCase(EscDisarm.BlheliS, 180.0, 0, 4)]
        public void ALostRunCountsAsItsFirmwareCountsIt(EscDisarm family, double rpm, int counted, int starts)
        {
            var b = new Bench(EscFirmware.Of(family));
            b.Duty[Loaded] = 0.405;
            while (b.Time < 2) b.Loop();
            EscMode running = b.Mode;
            for (int k = 0; k < 8000; k++) b.Loop(187); // over the minimum speed it runs on
            EscMode slow = b.Mode;
            bool lost = false;
            double slowed = b.Time;
            while (!lost && b.Time < slowed + 0.1) // the wait at 187 rpm, 21 ms, or a revolution's end, 46 ms
            {
                b.Loop(rpm);
                lost = (b.Prop.RunsLost & 1 << Loaded) != 0;
            }
            int after = b.Failed, failed = 0;
            double from = b.Time;
            while (b.Mode != EscMode.Stopped && b.Time < from + 20)
            {
                b.Loop(0);
                if ((b.Prop.StartsFailed & 1 << Loaded) != 0) failed++;
            }
            TestContext.Out.WriteLine($"{family}, a run lost at {rpm} rpm: {after} failed starts counted, stopped after {failed} more in {F(b.Time - from, "0.00")} s");
            Clauses.All(c =>
            {
                c.That((running, slow), Is.EqualTo((EscMode.Run, EscMode.Run)), "it runs, at 187 rpm too");
                c.That(lost, Is.True, "lost");
                c.That(after, Is.EqualTo(counted), "the lost run's count");
                c.That((b.Mode, failed), Is.EqualTo((EscMode.Stopped, starts)), "held, its ESC stops after its failed starts");
            });
        }

        // The start of a free rotor: from the arm to 95 % of the idle's 1,094 rpm in 0.763 s on Bluejay, 0.300 s on BLHeli_S and 0.195 s on
        // the known-wrong, its start over at 0.568 s and 0.284 s; and a full command from the idle at the hover's 7,768 rpm in
        // 55 ms (54.8 to 56.2 by where the command finds the revolution, whose limit is read once), 31 ms on the known-wrong, which the limit by speed does not hold back. The hand has no command lag, so neither has this
        // bench: the drone's 0.4 ms (esc_tau_s) makes the first 48 ms and the second 1 ms longer.
        [Test]
        public void AFreeRotorStartsInItsPhases()
        {
            (double running, double idling, double punch) bluejay = Start(Bluejay), blheli = Start(BlheliS), wrong = Start(null), flown = Start(Bluejay, true);
            foreach ((string name, (double running, double idling, double punch) r) in new[] { ("Bluejay", bluejay), ("BLHeli_S", blheli), ("the known-wrong", wrong), ("Bluejay with the command's lag, as flown", flown) })
                TestContext.Out.WriteLine($"{name}: its start over at {F(r.running)} s, 95 % of the idle at {F(r.idling)} s, idle to the hover's speed in {F(1000 * r.punch, "0.0")} ms");
            Clauses.All(c =>
            {
                c.That(bluejay.running, Is.EqualTo(0.568).Within(0.005), "Bluejay's start");
                c.That(bluejay.idling, Is.EqualTo(0.763).Within(0.005), "Bluejay to the idle");
                c.That(bluejay.punch, Is.EqualTo(0.0555).Within(0.0017), "Bluejay's punch");
                c.That(blheli.running, Is.EqualTo(0.284).Within(0.005), "BLHeli_S's start");
                c.That(blheli.idling, Is.EqualTo(0.300).Within(0.005), "BLHeli_S to the idle");
                c.That(blheli.punch, Is.EqualTo(0.0555).Within(0.0017), "BLHeli_S's punch");
                c.That(wrong.idling, Is.EqualTo(0.195).Within(0.005), "the known-wrong to the idle");
                c.That(wrong.punch, Is.EqualTo(0.031).Within(0.001), "the known-wrong's punch");
            });
        }

        /// <summary>The time from the arm to 95 % of the idle's speed on drone.json's motors and firmware as flown, s (this bench's): how long
        /// a scripted flight on the pilot's ESC leaves its motors before its first throttle (the session's tests).</summary>
        public static double ArmToIdle() => Start(EscFirmware.Of(RepositoryDrone.Spec().Motors[Loaded].EscDisarm), true).idling;

        static (double running, double idling, double punch) Start(EscFirmware firmware, bool lag = false)
        {
            var b = new Bench(firmware, lag);
            b.Duty[Loaded] = 0.055;
            double running = double.NaN, idling = double.NaN;
            while (b.Time < 2)
            {
                b.Loop();
                if (double.IsNaN(running) && b.Mode == EscMode.Run) running = b.Time;
                if (double.IsNaN(idling) && b.Speed >= 0.95 * 1094) idling = b.Time;
            }
            b.Duty[Loaded] = 1;
            double from = b.Time;
            while (b.Speed < 7768 && b.Time < from + 1) b.Loop();
            return (running, idling, b.Time - from);
        }

        // In flight: a rotor held from the arm logs its ESC's modes each step and an EscLost event for each failed start and for the stop
        // (Index the corner and EscLoss, A the failed starts, B the start's current, C the duty asked for). The known-wrong logs neither.
        [Test]
        public void AHeldRotorsStartsAreLogged()
        {
            (List<FlightEvent> lost, uint modes) = Held(Bluejay);
            (List<FlightEvent> wrongLost, uint wrongModes) = Held(null);
            foreach (FlightEvent e in lost) TestContext.Out.WriteLine($"{(EscLoss)(e.Index >> 4)} of {e.Index & 0xF}: {e.A} failed starts, {F(e.B, "0.00")} A, duty asked {F(e.C)}");
            TestContext.Out.WriteLine($"modes 0x{modes:X8}");
            Clauses.All(c =>
            {
                c.That(lost.Count, Is.EqualTo(4), "three failed starts and the stop");
                for (int k = 0; k < lost.Count; k++)
                {
                    c.That(lost[k].Index, Is.EqualTo((byte)(Loaded | (int)(k < 3 ? EscLoss.Start : EscLoss.Stopped) << 4)), $"event {k + 1}");
                    c.That(lost[k].A, Is.EqualTo(Math.Min(k + 1, 3)), $"event {k + 1}'s failed starts");
                    c.That(lost[k].B, Is.EqualTo(5.1).Within(0.1), $"event {k + 1}'s current");
                    c.That(lost[k].C, Is.GreaterThan(0.05), $"event {k + 1}'s duty asked for");
                }
                c.That(modes, Is.EqualTo(0x03030300u | 3u << 4 | (uint)EscMode.Stopped), "rear right stopped after 3, the others running");
                c.That((wrongLost.Count, wrongModes), Is.EqualTo((0, 0u)), "the known-wrong logs none");
            });
        }

        static (List<FlightEvent> lost, uint modes) Held(EscFirmware firmware)
        {
            PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
            spec.Esc = firmware;
            FlightCore core = PropulsionTests.Core(PropulsionTests.Heavy, 1, propulsion: spec, flownEsc: true);
            core.Propulsion.SetMotor(Loaded, 1, 10);
            PropulsionTests.Arm(core);
            var lost = new List<FlightEvent>();
            for (int k = 0; k < 6000; k++)
            {
                core.Advance(new StickSample { Arm = true });
                for (int n = 0; n < core.Events.Count; n++)
                    if (core.Events[n].Kind == EventKind.EscLost) lost.Add(core.Events[n]);
            }
            return (lost, core.Trace.EscMode);
        }
    }
}
