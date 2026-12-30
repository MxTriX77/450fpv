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
    // on Bluejay 0.19.2, which drone.json flies (1.10f, D-195: the start from before 0.21), on Bluejay 0.21, which it flew to model 139
    // (D-183; D-190's times are its), and on BLHeli_S 16.7, the other rule sets behind esc_disarm. The known-wrong is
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
        static EscFirmware Bluejay019 => EscFirmware.Of(EscDisarm.Bluejay019);

        static string F(double x, string format = "0.000") => x.ToString(format, CultureInfo.InvariantCulture);

        // Spec "The low-rpm limit by speed": a full command on a rotor held at each speed; the duty the ESC drives it at, in the initial
        // run (its last revolution: BLHeli_S's Pwm_Limit has climbed to 185 of 255, over every limit here) and in the run. The hand's
        // staircase, 9 x (255 div H) and 5 x (255 div H) of 255 with H = floor(44642.9 / rpm), each printed to 0.1 %. Bluejay 0.19.2's
        // initial run has Bluejay's own, 9 x (127 div H), which 0.21 never shows under its start's 2.0 %, and BLHeli_S's floor of 9.8 %.
        [Test]
        public void TheLowRpmLimitIsTheFirmwaresStaircase()
        {
            double[] rpm = { 200, 300, 500, 750, 1000, 1500, 2000, 2500, 3000, 3500, 4000, 4500, 4960, 5000, 6000 };
            double[] blheliRun = { 9.8, 9.8, 9.8, 14.1, 17.6, 28.2, 38.8, 52.9, 63.5, 74.1, 81.2, 98.8, 98.8, 100, 100 };
            double[] blheliInitial = { 9.8, 9.8, 9.8, 9.8, 9.8, 15.7, 21.6, 29.4, 35.3, 41.2, 45.1, 54.9, 54.9, 60.8, 70.6 };
            double[] bluejayRun = { 3.5, 3.5, 7.1, 14.1, 17.6, 28.2, 38.8, 52.9, 63.5, 74.1, 81.2, 98.8, 98.8, 100, 100 };
            double[] earlyInitial = { 9.8, 9.8, 9.8, 9.8, 9.8, 14.1, 17.6, 24.7, 31.8, 35.3, 38.8, 49.4, 49.4, 52.9, 63.5 };
            Clauses.All(c =>
            {
                foreach ((string name, EscFirmware firmware, double[] run) in new[] { ("BLHeli_S", BlheliS, blheliRun), ("Bluejay", Bluejay, bluejayRun), ("Bluejay 0.19", Bluejay019, blheliRun) })
                {
                    string line = name + ", initial run / run, %:";
                    for (int k = 0; k < rpm.Length; k++)
                    {
                        (double initial, double full) = Limits(firmware, rpm[k]);
                        line += $" {rpm[k]} rpm {F(initial, "0.0")} / {F(full, "0.0")};";
                        c.That(full, Is.EqualTo(run[k]).Within(0.051), $"{name}'s run at {rpm[k]} rpm");
                        c.That(initial, Is.EqualTo(firmware.StartLifted ? earlyInitial[k] : firmware.StartRamp > 0 ? blheliInitial[k] : 2.0).Within(0.051), $"{name}'s initial run at {rpm[k]} rpm");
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

        // Spec "A held rotor on the start from before 0.21" (w27-pilot-flight 1.10f, the hand's section 1): Bluejay 0.19.2 holds a held rotor to
        // 25.7 A through its startup's 24 blind commutations, lifts its limits there for the two to run 2, 26.6 ms at the command (read here
        // through the sub-steps and the command's lag, a millisecond more), and holds the initial run to its limit by speed's floor again. Each
        // failed start adds 40 of 2,047 to the next one's command, lifted or not: at 0.405 of duty the four are kicked at 103.9, 108.7, 113.4
        // and 118.1 A; 4 starts of 1.54 s, 0.101 s apart, stopped 6.55 s from the arm with 239.2 J in its winding. At the idle's command,
        // under the start's limit, the four are tried at 14.4, 19.5, 24.7 and 25.7 A. Bluejay 0.21 lifts nothing and adds nothing that shows.
        [Test]
        public void AHeldRotorOnTheEarlierStartIsKickedAndStopped()
        {
            (List<double> startup, List<double> kick, List<double> kicked, List<double> began, List<double> failed, double stop, double joules) Hold(EscFirmware firmware, double duty)
            {
                var b = new Bench(firmware);
                b.Prop.SetMotor(Loaded, 1, 10); // N·m: nothing turns it
                b.Duty[Loaded] = duty;
                var startup = new List<double>();
                var kick = new List<double>();
                var kicked = new List<double>();
                var began = new List<double>();
                var failed = new List<double>();
                double joules = 0, stop = double.NaN, most = 0, over = 0, last = 0;
                double winding = RepositoryDrone.Spec().Internals[Loaded].WindingResistance * (1 - 5 * 0.00393);
                EscMode was = EscMode.Off;
                while (b.Time < 12)
                {
                    b.Loop();
                    double amps = b.Prop.MotorAmps(Loaded);
                    joules += amps * amps * winding * H;
                    if (b.Mode == EscMode.Startup && was != EscMode.Startup) (most, over) = (0, 0);
                    if (b.Mode == EscMode.Startup && was != EscMode.Startup) began.Add(b.Time - H);
                    if (b.Mode == EscMode.InitialRun && was == EscMode.Startup) startup.Add(last); // the startup's current, as it ends
                    if (b.Mode == EscMode.InitialRun)
                    {
                        most = Math.Max(most, amps);
                        if (amps > 1.5 * startup[startup.Count - 1]) over += H;
                    }
                    if ((b.Prop.StartsFailed & 1 << Loaded) != 0)
                    {
                        failed.Add(b.Time);
                        kick.Add(most);
                        kicked.Add(over);
                    }
                    if ((b.Prop.EscsStopped & 1 << Loaded) != 0) stop = b.Time;
                    was = b.Mode;
                    last = amps;
                }
                return (startup, kick, kicked, began, failed, stop, joules);
            }
            var held = Hold(Bluejay019, 0.405);
            var idle = Hold(Bluejay019, 0.055);
            var newer = Hold(Bluejay, 0.405);
            string L(List<double> x, string format = "0.0") => string.Join(", ", x.ConvertAll(v => F(v, format)));
            TestContext.Out.WriteLine($"Bluejay 0.19 at 0.405: the startups' {L(held.startup)} A, then {L(held.kick)} A for {L(held.kicked.ConvertAll(t => t * 1e3))} ms; failed at {L(held.failed, "0.000")} s, "
                + $"stopped at {F(held.stop)} s, {F(held.joules, "0.0")} J in the winding. At the idle's command: the startups' {L(idle.startup)} A, stopped at {F(idle.stop)} s. "
                + $"Bluejay 0.21 at 0.405: the startups' {L(newer.startup)} A, the initial runs' most {L(newer.kick)} A");
            double[] tries = { 14.4, 19.5, 24.7, 25.7 }, kicks = { 103.9, 108.7, 113.4, 118.1 };
            Clauses.All(c =>
            {
                c.That(held.failed.Count, Is.EqualTo(4), "the failed starts");
                for (int k = 0; k < held.failed.Count; k++)
                {
                    c.That(held.startup[k], Is.EqualTo(25.7).Within(0.1), $"start {k + 1}'s startup current");
                    c.That(held.kick[k], Is.EqualTo(kicks[k]).Within(0.5).Percent, $"start {k + 1}'s current with the limit lifted");
                    c.That(held.kicked[k], Is.EqualTo(0.0266).Within(0.0015), $"start {k + 1}'s time lifted");
                    c.That(held.failed[k] - held.began[k], Is.EqualTo(1.54).Within(0.005), $"start {k + 1} lasts");
                }
                for (int k = 1; k < held.began.Count; k++) c.That(held.began[k] - held.failed[k - 1], Is.EqualTo(0.101).Within(0.001), $"the pause before start {k + 1}");
                c.That(held.stop, Is.EqualTo(6.55).Within(0.01), "stopped");
                c.That(held.joules, Is.EqualTo(239.2).Within(5).Percent, "the winding's heat");
                c.That(idle.failed.Count, Is.EqualTo(4), "the failed starts at the idle's command");
                for (int k = 0; k < Math.Min(4, idle.startup.Count); k++) c.That(idle.startup[k], Is.EqualTo(tries[k]).Within(0.15), $"start {k + 1}'s current at the idle's command");
                for (int k = 0; k < newer.failed.Count; k++) c.That(newer.kick[k], Is.EqualTo(newer.startup[k]).Within(0.01), "Bluejay 0.21 lifts nothing");
                c.That(newer.failed.Count, Is.EqualTo(3), "and stops after 3");
            });
        }

        // Spec "A given-up ESC comes back only by a disarm": past its failed starts the firmware beeps and goes back to its arming, which
        // waits for ten ticks of zero throttle (Bluejay 0.19.2's exit_run_mode_stall_done and arming_wait, 4625-4631 and 4212-4216; 0.21's
        // 1073-1107 and 647-651; BLHeli_S's 4576-4579). Only a command whose every bit is zero counts (t1_int, 0.19.2's 956-966), and armed,
        // Betaflight never sends one: its least is the idle, 113 of 2,047. So the stick at zero brings nothing back, for however long; a
        // disarm of 0.304 s does (0.300 s does not), and the rotor, let go, is then at its idle as long after the arm as from any arm:
        // 0.296 s on Bluejay 0.19.2, 0.763 s on 0.21, 0.300 s on BLHeli_S.
        [TestCase(EscDisarm.Bluejay019, 0.296)]
        [TestCase(EscDisarm.Bluejay, 0.763)]
        [TestCase(EscDisarm.BlheliS, 0.300)]
        public void AGivenUpEscComesBackOnlyByADisarm(EscDisarm family, double toIdle)
        {
            var b = new Bench(EscFirmware.Of(family), false);
            b.Prop.SetMotor(Loaded, 1, 10); // N·m: nothing turns it
            b.Duty[Loaded] = 0.405;
            while (b.Mode != EscMode.Stopped && b.Time < 10) b.Loop();
            double stopped = b.Time;
            b.Prop.SetMotor(Loaded, 1, 0); // let go: only its ESC holds it now
            b.Duty[Loaded] = 0.055; // the stick at zero, armed: the idle
            double most = 0;
            bool held = true;
            while (b.Time < stopped + 5)
            {
                b.Loop();
                most = Math.Max(most, Math.Abs(b.Prop.MotorAmps(Loaded)));
                held &= b.Mode == EscMode.Stopped && b.Speed == 0;
            }
            b.Armed = false;
            double from = b.Time;
            while (b.Time < from + 0.300) b.Loop();
            EscMode soon = b.Mode;
            while (b.Time < from + 0.306) b.Loop();
            EscMode cleared = b.Mode;
            b.Armed = true;
            double armed = b.Time, idling = double.NaN;
            while (b.Time < armed + 2 && double.IsNaN(idling))
            {
                b.Loop();
                if (b.Speed >= 0.95 * 1094) idling = b.Time - armed;
            }
            TestContext.Out.WriteLine($"{family}: stopped at {F(stopped)} s; 5 s at the idle's command, armed: {(held ? "stopped all of it" : "NOT held")}, {F(most, "0.00")} A at most; "
                + $"disarmed 0.300 s {soon}, 0.306 s {cleared}; armed again, at 95 % of the idle after {F(idling)} s");
            Clauses.All(c =>
            {
                c.That(stopped, Is.LessThan(10), "the premise: given up");
                c.That((held, most), Is.EqualTo((true, 0.0)), "the stick at zero, armed, brings nothing back");
                c.That(soon, Is.EqualTo(EscMode.Stopped), "a disarm of 0.300 s does not clear it");
                c.That(cleared, Is.EqualTo(EscMode.Off), "one of 0.304 s does");
                c.That(idling, Is.EqualTo(toIdle).Within(0.005), "armed again it starts as from any arm, s to the idle");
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
        // either way, and BLHeli_S's after 3 more or 4. Bluejay 0.19.2 counts as Bluejay and allows 4.
        [TestCase(EscDisarm.Bluejay, 0.0, 0, 3)]
        [TestCase(EscDisarm.Bluejay, 180.0, 0, 3)]
        [TestCase(EscDisarm.Bluejay019, 0.0, 0, 4)]
        [TestCase(EscDisarm.Bluejay019, 180.0, 0, 4)]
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

        // The start of a free rotor: from the arm to 95 % of the idle's 1,094 rpm in 0.763 s on Bluejay 0.21, 0.300 s on BLHeli_S, 0.296 s on
        // Bluejay 0.19.2 and 0.195 s on
        // the known-wrong, its start over at 0.568 s, 0.284 s and 0.280 s; and a full command from the idle at the hover's 7,768 rpm in
        // 55 ms (54.8 to 56.2 by where the command finds the revolution, whose limit is read once), 31 ms on the known-wrong, which the limit by speed does not hold back. The hand has no command lag, so neither has this
        // bench: the drone's 0.4 ms (esc_tau_s) makes the first 48 ms and the second 1 ms longer.
        [Test]
        public void AFreeRotorStartsInItsPhases()
        {
            (double running, double idling, double punch) bluejay = Start(Bluejay), blheli = Start(BlheliS), early = Start(Bluejay019), wrong = Start(null), flown = Start(Bluejay019, true);
            foreach ((string name, (double running, double idling, double punch) r) in new[] { ("Bluejay 0.21", bluejay), ("BLHeli_S", blheli), ("Bluejay 0.19", early), ("the known-wrong", wrong), ("Bluejay 0.19 with the command's lag, as flown", flown) })
                TestContext.Out.WriteLine($"{name}: its start over at {F(r.running)} s, 95 % of the idle at {F(r.idling)} s, idle to the hover's speed in {F(1000 * r.punch, "0.0")} ms");
            Clauses.All(c =>
            {
                c.That(bluejay.running, Is.EqualTo(0.568).Within(0.005), "Bluejay's start");
                c.That(bluejay.idling, Is.EqualTo(0.763).Within(0.005), "Bluejay to the idle");
                c.That(bluejay.punch, Is.EqualTo(0.0555).Within(0.0017), "Bluejay's punch");
                c.That(blheli.running, Is.EqualTo(0.284).Within(0.005), "BLHeli_S's start");
                c.That(blheli.idling, Is.EqualTo(0.300).Within(0.005), "BLHeli_S to the idle");
                c.That(blheli.punch, Is.EqualTo(0.0555).Within(0.0017), "BLHeli_S's punch");
                c.That(early.running, Is.EqualTo(0.280).Within(0.005), "Bluejay 0.19's start");
                c.That(early.idling, Is.EqualTo(0.296).Within(0.005), "Bluejay 0.19 to the idle");
                c.That(early.punch, Is.EqualTo(0.0555).Within(0.0017), "Bluejay 0.19's punch");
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
