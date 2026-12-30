using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w27-pilot-flight 1.9e (docs/reviews/w27-strikes.md section 5, D-186): the ESC catches or loses a rotor by its own clock, the firmware's
    // period register (EscFirmware.PeriodRegister, Propulsion's EscTiming). Every literal is the hand's (`python
    // tools/flightbench/handcalc/w27_strikes.py`, its section 7: Bluejay 0.21's integers on this motor, a stopped rotor's turn from rest on a
    // 23 V bus). The known-wrong is 1.6a's ESC, the register off: a running rotor lost the instant it stops. The bench flies the firmware
    // drone.json names. Bluejay 0.19.2's timing, register and run (EscDisarm.Bluejay019, w27-pilot-flight 1.10f) are 0.21's line for line, the
    // two sources compared routine by routine, so every literal of the run holds on either, and a test of the start names its family.
    public sealed class EscCatchTests
    {
        const double Rpm = 60 / (2 * Math.PI), H = FlightController.LoopDt, Tick = 0.5e-6, Bus = 23, Ohms = 0.096;
        const int Loaded = 0; // the rotor the bench loads, rear right

        static readonly double Sector = MotorAsymmetry.Sector(14);

        /// <summary>drone.json's propulsion, its ESCs on family's clock (null: the file's own; register false: 1.6a's), its loaded rotor's magnets clocked at clocking; on
        /// the cells' full pack at 15 °C, or on the hand's 23 V (volts) behind nothing (stiff); no lag on the command, as the hand has none; heavy, a
        /// rotor no torque speeds up, so a held speed is held through each sub-step; inertia, kg·m², another rotor's.</summary>
        sealed class Bench
        {
            public readonly Propulsion Prop;
            public FlightState State = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
            public Corners Duty;
            public bool Armed = true;
            public bool Lost;
            public double Time;
            bool _begun;

            public Bench(bool register = true, double clocking = 0, bool stiff = true, bool heavy = false, EscDisarm? family = null,
                double volts = Bus, double inertia = double.NaN)
            {
                PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
                spec.Esc = EscFirmware.Of(family ?? spec.Motors[Loaded].EscDisarm);
                spec.Esc.PeriodRegister = register;
                for (int i = 0; i < 4; i++)
                {
                    spec.Motors[i].EscTau = 1e-9;
                    if (heavy) spec.Motors[i].RotorInertia = 1e6;
                    else if (!double.IsNaN(inertia)) spec.Motors[i].RotorInertia = inertia;
                }
                foreach (DronePack p in spec.Packs)
                {
                    if (!stiff) continue;
                    p.Cell = null;
                    p.CellResistance = 1e-9;
                    p.Ocv = new[] { volts / p.Series, volts / p.Series };
                }
                Prop = new Propulsion(spec, new MotorAsymmetry.Draws
                {
                    KvScale = new[] { 1.0, 1, 1, 1 }, EscLag = new double[4], Unbalance = new double[4], UnbalanceAngle = new double[4],
                    PoleClocking = new[] { clocking, 0, 0, 0 },
                });
                Prop.StartPacks(ref State, 15);
            }

            public double Speed => State.RotorSpeed[Loaded] * Rpm;
            public EscMode Mode => (EscMode)(Prop.EscModes & 0xF);
            public int Register => (int)(Prop.EscPeriods & 0xFFFF);
            public double Waited => (Prop.EscWaits & 0xFFFF) * Tick;

            /// <summary>A step of sub-steps of h seconds, the loaded rotor held at rpm through each when given. A rotor that turns at the
            /// armed bench's first sub-step is said to run (Propulsion.StartRunning): without the word its ESC would do its whole start.</summary>
            public void Step(double? rpm = null, int subSteps = 1, double h = H)
            {
                Prop.BeginStep(State);
                var loads = new RotorLoads();
                for (int k = 0; k < subSteps; k++)
                {
                    if (rpm != null) State.RotorSpeed[Loaded] = rpm.Value / Rpm;
                    if (!_begun)
                    {
                        _begun = true;
                        if (Armed) Prop.StartRunning(State);
                    }
                    Prop.SubStep(ref State, Duty, Armed, h, ref loads);
                }
                Lost |= (Prop.RunsLost & 1 << Loaded) != 0;
                Time += subSteps * h;
            }

            /// <summary>Turned at rpm until its register has long settled there (the bench says it runs at its first sub-step).</summary>
            public Bench Steady(double rpm, int subSteps = 1)
            {
                for (int k = 0; k < 400; k++) Step(rpm, subSteps);
                Assert.That(Mode, Is.EqualTo(EscMode.Run), "in its run");
                return this;
            }
        }

        static string F(double x, string format = "0.0") => x.ToString(format, CultureInfo.InvariantCulture);

        // The hand's table: at a steady speed the register's high byte, the time from a zero cross the run waits for the next (37.5 degrees and
        // the timeout), and the limit by speed; then one late sector at a speed in each of the three averaging bands, and one of 16.8 ms, which the
        // 15 bits of the MCU's timestamps read as 0.4 ms: the register and the limit after it, and how long the rotor, stopped there, is waited for:
        // 37.5 degrees of the register before that sector (4,516 rpm: 16.52 ms; of the one after it, 17.09) and the timeout of the one after.
        [Test]
        public void TheRegisterIsTheFirmwares()
        {
            (double rpm, int high, double waitMs, double limit)[] steady =
            {
                (2000, 22, 0.446 + 11.26, 39), (3000, 14, 0.298 + 7.17, 64), (4516, 9, 0.198 + 4.61, 99), (5000, 8, 0.179 + 4.10, 100), (5580, 8, 0.160 + 4.10, 100),
                (7768, 5, 0.115 + 2.56, 100), (11912, 3, 0.075 + 1.54, 100),
            };
            (double rpm, double lateMs, int register, double limit, double waitMs)[] late = // the register from its fixed point, up to 4 ticks wide
            {
                (4516, 4.0, 9899, 21.2, 16.52), (7768, 2.0, 3288, 74.1, 6.26), (11912, 1.0, 1400, 100, 2.63), (1000, 16.8, 9406, 24.7, 17.21),
            };
            Clauses.All(c =>
            {
                foreach ((double rpm, int high, double waitMs, double limit) in steady)
                {
                    var b = new Bench(heavy: true) { Duty = new Corners { RearRight = 1 } };
                    b.Steady(rpm);
                    int register = b.Register;
                    double duty = b.State.EscCommand[Loaded] * 100, last = 0;
                    while (!b.Lost && b.Time < 1)
                    {
                        last = b.Waited * 1e3;
                        b.Step(0);
                    }
                    TestContext.Out.WriteLine($"{rpm} rpm: register {register}, H {register >> 8}, limit {F(duty)} %; stopped, lost between {F(last, "0.000")} and {F(last + H * 1e3, "0.000")} ms after its last zero cross");
                    c.That(register >> 8, Is.EqualTo(high), $"H at {rpm} rpm");
                    c.That(duty, Is.EqualTo(limit).Within(0.5), $"the limit at {rpm} rpm, %");
                    c.That(waitMs, Is.InRange(last - 0.006, last + H * 1e3 + 0.006), $"the wait at {rpm} rpm, ms");
                }
                foreach ((double rpm, double lateMs, int register, double limit, double waitMs) in late)
                {
                    var b = new Bench(heavy: true) { Duty = new Corners { RearRight = 1 } };
                    b.Steady(rpm);
                    Slow(b, rpm, lateMs * 1e-3);
                    int after = b.Register;
                    TestContext.Out.WriteLine($"{rpm} rpm, then a sector in {lateMs} ms: register {after}, H {after >> 8}, limit {F(100 * Math.Min(255, 9 * (255 / (after >> 8))) / 255.0)} %");
                    c.That(after, Is.EqualTo(register).Within(4), $"the register after a sector of {lateMs} ms from {rpm} rpm");
                    c.That(100 * Math.Min(255, 9 * (255 / (after >> 8))) / 255.0, Is.EqualTo(limit).Within(0.06), "its limit");
                    double last = 0;
                    while (!b.Lost && b.Time < 1)
                    {
                        last = b.Waited * 1e3;
                        b.Step(0);
                    }
                    TestContext.Out.WriteLine($"  then stopped: lost between {F(last, "0.000")} and {F(last + H * 1e3, "0.000")} ms after that zero cross");
                    c.That(waitMs, Is.InRange(last - 0.006, last + H * 1e3 + 0.006), $"the wait after a sector of {lateMs} ms from {rpm} rpm, ms");
                }
            });
        }

        // The register through a start, by each family's rule: a rotor held at 1,500 rpm (four sectors are 7,619 ticks) reads 15,277 after
        // Bluejay's startup (its last two commutations over 3/4 of the register: twice the time of four), then falls to it through the initial run's
        // 7/8 and a half (11,056, 7,930 and 7,623 after 30, 48 and 90 commutations); BLHeli_S's (over a half) reads 7,617 from its startup on. And a
        // free rotor's first commutations, 26.10 and 11.81 ms: the second's register is 59,454, the two together in 16 bits (twice the last would
        // have read 65,535).
        [TestCase(EscDisarm.Bluejay, 15277, 11056, 7930, 7623)]
        [TestCase(EscDisarm.Bluejay019, 15277, 11056, 7930, 7623)]
        [TestCase(EscDisarm.BlheliS, 7617, 7617, 7617, 7617)]
        public void TheRegisterThroughAStart(EscDisarm family, int startup, int after30, int after48, int run)
        {
            var b = new Bench(heavy: true, family: family) { Duty = new Corners { RearRight = 0.055 } };
            var read = new Dictionary<int, int>();
            for (int k = 0; k < 4; k++) b.Step(0); // from rest: a start
            for (int n = 0; b.Mode != EscMode.Run && b.Time < 1;)
            {
                // The start's first sub-step can meet a zero cross too: less than the sub-step waited, or, met within the sub-step's first
                // tick (Bluejay 0.19.2's pause of 0.101 s ends so), the register moved off the start's own.
                double before = b.Mode == EscMode.Pause ? H - Tick : b.Waited;
                bool paused = b.Mode == EscMode.Pause;
                b.Step(1500);
                if (b.Mode != EscMode.Pause && (b.Waited < before || paused && b.Register != EscFirmware.SlowestHigh << 8)) read[++n] = b.Register;
            }
            var free = new Bench(stiff: false, family: EscDisarm.Bluejay) { Duty = new Corners { RearRight = 0.055 } };
            var first = new List<int>();
            while (first.Count < 3)
            {
                double before = free.Waited;
                free.Step();
                if (free.Waited < before) first.Add(free.Register);
            }
            TestContext.Out.WriteLine($"{family}, held at 1,500 rpm: {read[24]}, {read[30]}, {read[48]}, {read[90]} after 24, 30, 48 and 90 of {read.Count} commutations; free on Bluejay: {string.Join(", ", first)}");
            Clauses.All(c =>
            {
                c.That(read.Count, Is.EqualTo(90), "the start's commutations");
                c.That(read[24], Is.EqualTo(startup).Within(12), "after the startup");
                c.That(read[30], Is.EqualTo(after30).Within(12), "after the initial run's first revolution");
                c.That(read[48], Is.EqualTo(after48).Within(12), "after 48");
                c.That(read[90], Is.EqualTo(run).Within(12), "as the run begins");
                c.That(first[0], Is.EqualTo(65535), "a free rotor's first");
                c.That(first[1], Is.EqualTo(59454).Within(150), "its second");
            });
        }

        // An ESC whose rotor turns before its first sub-step and is said to run (Propulsion.StartRunning, a flight begun flying) is in its run as if the rotor had turned for long:
        // wherever its angle stands in its sector, the first zero cross already reads four sectors. At or under the run's minimum, 186 rpm, no run
        // holds it: its ESC pauses and does its start.
        [Test]
        public void ARotorThatBeginsTurningIsInItsRun()
        {
            Clauses.All(c =>
            {
                foreach (double rpm in new[] { 1000.0, 4516 })
                    foreach (double past in new[] { 0.1, 0.5, 0.9 })
                    {
                        var b = new Bench(clocking: past * Sector, heavy: true) { Duty = new Corners { RearRight = 0.4 } };
                        double before;
                        do
                        {
                            before = b.Waited;
                            b.Step(rpm);
                        }
                        while (b.Waited >= before && b.Time < 0.1);
                        int four = (int)(4 * 60 / (42 * rpm) / Tick);
                        TestContext.Out.WriteLine($"{rpm} rpm, {past} into its sector: {b.Mode}, register {b.Register} after its first zero cross, four sectors {four}");
                        c.That(b.Mode, Is.EqualTo(EscMode.Run), $"in its run at {rpm} rpm");
                        c.That(b.Register, Is.EqualTo(four).Within(4), $"its register at {rpm} rpm, {past} into its sector");
                    }
                foreach (double rpm in new[] { 0.0, 100, 186 })
                {
                    var b = new Bench(heavy: true) { Duty = new Corners { RearRight = 0.4 } };
                    b.Step(rpm);
                    c.That((b.Mode, b.Register, b.Waited), Is.EqualTo((EscMode.Pause, 0, 0.0)), $"{rpm} rpm: left to its start");
                }
            });
        }

        // The scan for a zero cross opens at 37.5 of the register's 60 degrees, 0.625 of its sector. One that comes before it the firmware's run takes for
        // a demagnetisation, which this model does not have: here it is taken as it comes. So the two part only where a rotor outruns its
        // register that far. A sound rotor from the idle up never does: caught from a dead stop at 25.2 V and full command its least sector is 0.632 of the
        // register's (the hand's; from the hover 0.712). One that has lost most of its prop does: at 2e-5 kg·m², 0.557 from the idle.
        [TestCase(8.0e-5, 1094, 0.632, false)]
        [TestCase(8.0e-5, 7768, 0.712, false)]
        [TestCase(2.0e-5, 1094, 0.557, true)]
        public void OnlyALightRotorOutrunsTheScan(double inertia, double rpm, double least, bool outruns)
        {
            const double h = 1e-5;
            int early = 0, crosses = 0, kept = 0;
            double low = double.PositiveInfinity;
            for (int place = 0; place < 6; place++)
                for (int k = 0; k < 8; k++)
                {
                    var b = new Bench(volts: 25.2, inertia: inertia) { Duty = new Corners { RearRight = 1 } };
                    b.Steady(rpm);
                    // Over the sector's places and the revolution's: the limit is next read some zero crosses on.
                    double before, into = (k + 0.5) / 8 * Sector / (rpm / Rpm);
                    for (int met = 0; met <= place || b.Waited < into;)
                    {
                        before = b.Waited;
                        b.Step(rpm, 1, h);
                        if (b.Waited < before) met++;
                    }
                    int scan = b.Register, register = scan;
                    double last = b.Time - b.Waited, from = b.Time, lowest = double.PositiveInfinity;
                    int soon = 0, seen = 0;
                    b.State.RotorSpeed[Loaded] = 0;
                    while (!b.Lost && b.Time < from + 0.03)
                    {
                        before = b.Waited;
                        b.Step(null, 1, h);
                        if (b.Lost || b.Waited >= before) continue;
                        double at = b.Time - b.Waited, share = (at - last) / (scan * Tick / 4);
                        lowest = Math.Min(lowest, share);
                        if (share < 0.625) soon++;
                        seen++;
                        last = at;
                        scan = register;
                        register = b.Register;
                    }
                    if (b.Lost) continue;
                    kept++;
                    crosses += seen;
                    early += soon;
                    low = Math.Min(low, lowest);
                }
            TestContext.Out.WriteLine($"{inertia} kg·m² from {rpm} rpm: {early} of {crosses} zero crosses before the scan, the least {F(low, "0.000")} of the register's sector, on {kept} of 48 caught");
            Clauses.All(c =>
            {
                c.That(kept, Is.GreaterThan(0), "caught");
                c.That(low, Is.EqualTo(least).Within(0.01), "the least");
                c.That(early > 0, Is.EqualTo(outruns), "before the scan");
            });
        }

        // From a steady rpm the rotor slows so that the sector it stands in takes seconds in all, or its run is lost.
        static void Slow(Bench b, double rpm, double seconds)
        {
            // Where it stands in its sector, no clocking on it, and how long it has: at the steady speed.
            double at = b.State.RotorAngle[Loaded] / Sector;
            at -= Math.Floor(at);
            double slow = (1 - at) * Sector / (seconds - at * Sector / (rpm / Rpm)) * Rpm, before;
            do
            {
                before = b.Waited;
                b.Step(slow);
            }
            while (b.Waited >= before && !b.Lost);
        }

        // "A rotor only slowed keeps its run": one sector may take 15.19, 16.62, 14.55 and 13.43 times its last at 4,516, 5,580, 7,768 and
        // 11,912 rpm (the hand's last column; the note's 16.6 where H is whole), so the whole number under keeps the run and the one over loses it.
        // The known-wrong, by the speed itself, keeps every one of them that still turns over 186 rpm.
        [TestCase(4516, 15, 16)]
        [TestCase(5580, 16, 17)]
        [TestCase(7768, 14, 15)]
        [TestCase(11912, 13, 14)]
        public void ARotorOnlySlowedKeepsItsRun(double rpm, int keeps, int loses)
        {
            (bool lost, int register) Turn(int times, bool register)
            {
                var b = new Bench(register: register, heavy: true) { Duty = new Corners { RearRight = 0.4 } };
                b.Steady(rpm);
                if (register) Slow(b, rpm, times * Sector / (rpm / Rpm));
                for (int k = 0; k < 400 && !b.Lost; k++) b.Step(rpm / times);
                return (b.Lost, b.Register);
            }
            (bool lost, int register) kept = Turn(keeps, true), lost = Turn(loses, true), wrong = Turn(loses, false);
            TestContext.Out.WriteLine($"{rpm} rpm: {keeps} times as slow {(kept.lost ? "lost" : "kept")} (register {kept.register} 0.1 s on), {loses} times {(lost.lost ? "lost" : "kept")}; by the speed itself {(wrong.lost ? "lost" : "kept")}");
            Clauses.All(c =>
            {
                c.That(kept.lost, Is.False, $"{keeps} times its last sector");
                c.That(lost.lost, Is.True, $"{loses} times");
                c.That(wrong.lost, Is.False, "the known-wrong reads only the speed");
            });
        }

        // "A stopped rotor is caught by where it stopped": over the magnets' clocking (40 places across its sector), a rotor stopped dead and
        // free at once keeps its run from the hand's share of them ("and runs on": its next zero cross in time, and each after it). A flight's
        // strikes stop a rotor within a 1 ms step and hold it back at the angle where its blade met what stopped it (PropStrikes), 20 or 70 % of
        // the step's way back here: stepped so, the shares are the same (Propulsion.Retime). The known-wrong loses every one.
        [TestCase(4516, 0.25, 55)]
        [TestCase(4516, 0.45, 100)]
        [TestCase(7768, 0.449, 28.5)]
        [TestCase(7768, 0.80, 55.5)]
        [TestCase(11912, 1.00, 20)]
        [TestCase(3000, 0.20, 100)]
        public void AStoppedRotorIsCaughtByWhereItStopped(double rpm, double duty, double caught)
        {
            double loops = Share(rpm, duty, 0, Stopped), early = Share(rpm, duty, 0, b => HeldBack(b, 0.7), 4), late = Share(rpm, duty, 0, b => HeldBack(b, 0.2), 4),
                wrong = Share(rpm, duty, 0, Stopped, register: false);
            TestContext.Out.WriteLine($"{rpm} rpm at duty {duty}: caught from {F(loops)} % of positions, {F(early)} and {F(late)} % held back within a step; 1.6a's {F(wrong)} %");
            Clauses.All(c =>
            {
                c.That(loops, Is.EqualTo(caught).Within(2.6), "caught, % (one place in 40 is 2.5)");
                c.That(early, Is.EqualTo(caught).Within(2.6), "caught, stopped early in a step, %");
                c.That(late, Is.EqualTo(caught).Within(2.6), "caught, stopped late in it, %");
                c.That(wrong, Is.Zero, "the known-wrong loses it at once");
            });
        }

        static void Stopped(Bench b) => b.State.RotorSpeed[Loaded] = 0;

        // A strike in the step just flown: the rotor stopped, held share of the step's way back.
        static void HeldBack(Bench b, double share)
        {
            double back = share * b.State.RotorSpeed[Loaded] * 4 * H;
            double angle = b.State.RotorAngle[Loaded] - back;
            b.State.RotorAngle[Loaded] = angle < 0 ? angle + 2 * Math.PI : angle;
            b.State.RotorSpeed[Loaded] = 0;
        }

        const int Cases = 40;

        // The share of the clocking's range, %, from which a rotor turning steadily at rpm, then stopped by stop, held for hold seconds and let go
        // at duty of 23 V, is not lost within 60 ms.
        static double Share(double rpm, double duty, double hold, Action<Bench> stop, int subSteps = 1, bool register = true)
        {
            int kept = 0;
            for (int k = 0; k < Cases; k++)
            {
                var b = new Bench(register: register, clocking: (k + 0.5) / Cases * Sector) { Duty = new Corners { RearRight = duty } };
                b.Steady(rpm, subSteps);
                stop(b);
                b.Prop.SetMotor(Loaded, 1, hold > 0 ? 10 : 0); // N·m: nothing turns it
                double from = b.Time;
                while (b.Time < from + 0.06 && !b.Lost)
                {
                    if (b.Time >= from + hold - 1e-9) b.Prop.SetMotor(Loaded, 1, 0);
                    b.Step(null, subSteps);
                }
                if (!b.Lost) kept++;
            }
            return 100.0 * kept / Cases;
        }

        // "A held rotor is lost": stopped at 4,516 rpm at duty 0.45 and held first, it keeps its run from 100, 63, 31, 11, 1 and 0 % of positions
        // after 0 to 5 ms. The motor draws its commanded stall current, 108 A, until the ESC gives it up, and nothing after.
        [Test]
        public void AHeldRotorIsLost()
        {
            double[] caught = { 100, 63, 31, 11, 1, 0 };
            var b = new Bench { Duty = new Corners { RearRight = 0.45 } };
            b.Steady(4516);
            b.State.RotorSpeed[Loaded] = 0;
            b.Prop.SetMotor(Loaded, 1, 10);
            double least = double.PositiveInfinity, most = 0, held = b.Time;
            while (!b.Lost && b.Time < held + 1)
            {
                b.Step();
                least = Math.Min(least, b.Prop.MotorAmps(Loaded));
                most = Math.Max(most, b.Prop.MotorAmps(Loaded));
            }
            double lost = (b.Time - held) * 1e3, amps = b.Prop.LostAmps(Loaded);
            b.Step();
            Clauses.All(c =>
            {
                for (int ms = 0; ms < caught.Length; ms++)
                {
                    double share = Share(4516, 0.45, ms * 1e-3, Stopped);
                    TestContext.Out.WriteLine($"held {ms} ms: caught from {F(share)} % of positions");
                    c.That(share, Is.EqualTo(caught[ms]).Within(2.6), $"held {ms} ms, %");
                }
                TestContext.Out.WriteLine($"held for good: {F(least)} to {F(most)} A, lost after {F(lost, "0.00")} ms at {F(amps)} A, then {F(b.Prop.MotorAmps(Loaded))} A");
                c.That(least, Is.EqualTo(108).Within(0.5), "the stalled current from the first sub-step, A");
                c.That((most, amps), Is.EqualTo((least, least)), "to the last");
                c.That(lost, Is.LessThan(5), "lost, ms");
                c.That((b.Mode, b.Prop.MotorAmps(Loaded)), Is.EqualTo((EscMode.Pause, 0.0)), "then off");
            });
        }

        // A rotor a strike has stopped and holds back again each step, as a grind does (PropStrikes.Grind: the angle where the soil holds the
        // blade, however the motor turned it in the step), gains no time by it: at 4,516 rpm and duty 0.45 it is lost from every position
        // within the wait and a step, and its register never moves.
        [Test]
        public void ARotorHeldBackEachStepIsLost()
        {
            double latest = 0;
            int lost = 0, moved = 0;
            for (int k = 0; k < Cases; k++)
            {
                var b = new Bench(clocking: (k + 0.5) / Cases * Sector) { Duty = new Corners { RearRight = 0.45 } };
                b.Steady(4516, 4);
                HeldBack(b, (k + 0.5) / Cases);
                double at = b.State.RotorAngle[Loaded], from = b.Time;
                int register = 0;
                while (!b.Lost && b.Time < from + 0.05)
                {
                    b.Step(null, 4);
                    if (b.Lost) break;
                    b.State.RotorSpeed[Loaded] = 0;
                    b.State.RotorAngle[Loaded] = at;
                    b.Prop.BeginStep(b.State); // timed again along the way it went
                    if (register == 0) register = b.Register;
                    if (b.Register != register) moved++;
                }
                if (b.Lost) lost++;
                latest = Math.Max(latest, (b.Time - from) * 1e3);
            }
            TestContext.Out.WriteLine($"held back each step: {lost} of {Cases} positions lost, the last after {F(latest)} ms; the register moved on {moved}");
            Clauses.All(c =>
            {
                c.That(lost, Is.EqualTo(Cases), "lost");
                c.That(latest, Is.LessThan(6.5), "within the wait (4.8 ms), read in steps, ms");
                c.That(moved, Is.Zero, "no zero cross where the rotor never went");
            });
        }

        // "The punch lags by the register": a full command from the idle at the hover's speed takes 54.8 to 56.2 ms by where it finds the
        // revolution, 55.4 on average; 47.3 on the known-wrong, whose limit follows the speed itself. The run's first limit is the initial run's
        // own until its second zero cross, and from it the run's, here at a full command from rest: on Bluejay 0.19.2, which the drone flies,
        // 54 of 255 and then 126 (25 and 45 at the idle's command; its start over at 0.280 s, at the idle at 0.296 s: EscProtectionTests); on
        // Bluejay 0.21 5 and then 9 (0.568 s and 0.763 s).
        [TestCase(EscDisarm.Bluejay019, 54.0, 126.0)]
        [TestCase(EscDisarm.Bluejay, 5.0, 9.0)]
        public void APunchFromTheIdleLagsByTheRegister(EscDisarm family, double first, double second)
        {
            double Punch(bool register, int wait)
            {
                var b = new Bench(register: register, stiff: false, family: family) { Duty = new Corners { RearRight = 0.055 } };
                while (b.Time < 2 + wait * 0.0017) b.Step();
                b.Duty[Loaded] = 1;
                double from = b.Time;
                while (b.Speed < 7768 && b.Time < from + 1) b.Step();
                return (b.Time - from) * 1e3;
            }
            double[] punches = Enumerable.Range(0, 12).Select(k => Punch(true, k)).ToArray();
            double wrong = Punch(false, 0);
            (double least, double most, double then) = FirstLimits(family);
            TestContext.Out.WriteLine($"idle to the hover's speed in {F(punches.Average())} ms ({F(punches.Min())} to {F(punches.Max())}), {F(wrong)} by the speed itself; "
                + $"the run's limit before its second zero cross {F(least)} to {F(most)} of 255, then {F(then)}");
            Clauses.All(c =>
            {
                c.That(punches.Average(), Is.EqualTo(55.4).Within(1), "the punch, ms");
                c.That(punches.Min(), Is.GreaterThan(53.8), "the quickest");
                c.That(punches.Max(), Is.LessThan(57.2), "the slowest");
                c.That(wrong, Is.EqualTo(47.3).Within(1), "the known-wrong's");
                c.That((least, most), Is.EqualTo((first, first)), "the run's first limit");
                c.That(then, Is.EqualTo(second).Within(1e-3), "from its second zero cross");
            });
        }

        // The duty of a full command, of 255, over a start's run before its second zero cross, and in the sub-step after it.
        static (double least, double most, double then) FirstLimits(EscDisarm family)
        {
            var b = new Bench(stiff: false, family: family) { Duty = new Corners { RearRight = 1 } };
            while (b.Mode != EscMode.Run && b.Time < 2) b.Step();
            double least = double.PositiveInfinity, most = 0;
            for (int met = 0; met < 2;)
            {
                double before = b.Waited;
                b.Step();
                if (b.Waited < before) met++;
                least = Math.Min(least, Math.Round(b.State.EscCommand[Loaded] * 255, 6));
                most = Math.Max(most, Math.Round(b.State.EscCommand[Loaded] * 255, 6));
            }
            b.Step();
            return (least, most, Math.Round(b.State.EscCommand[Loaded] * 255, 6));
        }

        // The magnets' clocking (w27-strikes 9): one draw a motor at the start from its own stream, motor.pole_clocking, uniform over one sector
        // (8.57 degrees), in the header with the clock's values, which a decoded header gives back; other seeds draw others, and every other draw
        // of the flight is the same without it.
        [Test]
        public void TheMagnetsClockingIsDrawnOnceAMotor()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightCore Core(ulong seed, bool on, out FlightSetup setup)
            {
                setup = StrikeScenarios.Setup(spec, StrikeScenarios.Sky, Quat.Identity, null, seed);
                setup.Asymmetry = spec.BuildAsymmetry();
                if (!on) setup.Asymmetry.PoleClockingBound = 0;
                return new FlightCore(setup);
            }
            ParameterDraw[] Clocks(FlightCore core) => core.Random.Draws.Where(d => d.Stream == "motor.pole_clocking").ToArray();
            FlightCore flight = Core(1, true, out FlightSetup flown);
            ParameterDraw[] drawn = Clocks(flight), others = flight.Random.Draws.Where(d => d.Stream != "motor.pole_clocking").ToArray();
            double[] all = Enumerable.Range(1, 200).SelectMany(s => Clocks(Core((ulong)s, true, out _))).Select(d => d.Value * 180 / Math.PI).ToArray();
            foreach (ParameterDraw d in drawn) TestContext.Out.WriteLine($"{d.Parameter} = {d.Value * 180 / Math.PI:F3} degrees in [{d.Lo}, {d.Hi * 180 / Math.PI:F3}], draw {d.Index}");
            TestContext.Out.WriteLine($"200 seeds: {all.Min():F2} to {all.Max():F2} degrees, mean {all.Average():F2}");
            LogHeader read = LogHeader.Read(new MemoryStream(LogHeader.For(flown, flight).Encode()));
            string[] corners = { "rear_right", "front_right", "rear_left", "front_left" };
            Clauses.All(c =>
            {
                c.That(drawn.Length, Is.EqualTo(4), "one a motor");
                for (int k = 0; k < drawn.Length; k++)
                {
                    c.That(drawn[k].Parameter, Is.EqualTo("motor.pole_clocking_rad." + corners[k]), "its name");
                    c.That((drawn[k].Lo, drawn[k].Hi, drawn[k].Index), Is.EqualTo((0.0, Sector, (ulong)k)), drawn[k].Parameter + "'s bounds and index");
                    c.That(flight.Draws.PoleClocking[k], Is.EqualTo(drawn[k].Value), "the propulsion's");
                }
                c.That(Sector * 180 / Math.PI, Is.EqualTo(8.57).Within(0.005), "one sector, degrees");
                c.That(all.Min(), Is.InRange(0, 0.2), "200 seeds reach the least");
                c.That(all.Max(), Is.InRange(8.37, 8.5715), "and the greatest");
                c.That(all.Average(), Is.EqualTo(8.57 / 2).Within(0.3), "evenly");
                c.That(others.Select(d => (d.Parameter, d.Value)), Is.EqualTo(Core(1, false, out _).Random.Draws.Select(d => (d.Parameter, d.Value))), "the flight's other draws");
                c.That(read.Asymmetry.PoleClockingBound, Is.EqualTo(Sector), "the header's bound");
                c.That((read.Propulsion.Esc.PeriodRegister, read.Propulsion.Esc.ScanShare, read.Propulsion.Esc.StopClear), Is.EqualTo((true, 37.5 / 240, 9.5 * 0.032)), "and its clock's values");
            });
        }

        // "The clock catches what the speed loses": H01_D's wall hit hard (StrikeScenarios.HardHit) on 100 seeds, its motors drawn. The wall cuts the
        // leading rotor's blades back until the drone falls (w27-pilot-flight 1.9c, StrikeTests.AHardHitCutsTheLeadingRotorBackToTheWall), and its
        // rotors jam on their stubs and on what they fall on, mostly held there: a held rotor is lost by any rule, and what the ESC
        // decides is the jam that lets go. On its clock about one jam of a running motor in eight keeps its run 20 ms on. On 1.6a's rules,
        // the known-wrong, a stop is a lost run, every one. A motor runs once its run has turned an electrical revolution, a seventh of a turn: 1.6a's
        // rules time that first one by its waits, not by its speed, so a rotor the wall stops there may keep its run on either. On the sections' axes
        // (1.9h-2) the wall leaves more stubs that start again beside it and are stopped so, 26 of 287 jams for 9 of 316. (To model 135 the wall
        // stopped whole blades again and again, and this counted the crashes.)
        [Test]
        public void TheClockCatchesWhatTheSpeedLosesOnAHardHit()
        {
            (int jams, int kept) Fly(bool clock)
            {
                int jams = 0, kept = 0;
                System.Threading.Tasks.Parallel.For(0, 100, k =>
                {
                    DroneSpec spec = SkidsDrone.Spec();
                    var watch = new JamWatch();
                    StrikeScenarios.HardHit(spec, 0x450F + (ulong)k, s => (s.Propulsion.Esc.PeriodRegister, s.Asymmetry) = (clock, spec.BuildAsymmetry()), stepped: (core, stick) => watch.Step(core));
                    System.Threading.Interlocked.Add(ref jams, watch.Jams);
                    System.Threading.Interlocked.Add(ref kept, watch.Kept);
                });
                return (jams, kept);
            }
            (int jams, int kept) on = Fly(true), off = Fly(false);
            double share = on.kept / (double)on.jams, wrong = off.kept / (double)off.jams;
            TestContext.Out.WriteLine($"100 hard hits: {on.kept} of {on.jams} jams keep their run on the clock ({share:P1}), {off.kept} of {off.jams} on 1.6a's rules ({wrong:P1})");
            Clauses.All(c =>
            {
                c.That(Math.Min(on.jams, off.jams), Is.GreaterThan(100), "running motors jam");
                c.That(share, Is.GreaterThan(0.05), "the clock's share"); // measured, 37 of 268 (0.14) on model 136: no hand gives how long a wall holds a rotor
                c.That(wrong, Is.Zero, "the known-wrong's");
            });
        }

        // The jams of a flight's running motors (Jams), past their run's first electrical revolution, and those whose run is still on 20 steps later (Kept).
        sealed class JamWatch
        {
            public int Jams, Kept;
            readonly int[] _due = new int[4];
            readonly double[] _turned = new double[4]; // since its run began, rad
            uint _modes;

            public void Step(FlightCore core)
            {
                for (int i = 0; i < core.Events.Count; i++)
                    if (core.Events[i].Kind == EventKind.EscLost) _due[core.Events[i].Index & 3] = 0;
                for (int c = 0; c < 4; c++)
                    if (_due[c] > 0 && --_due[c] == 0) Kept++;
                for (int i = 0; i < core.Events.Count; i++)
                {
                    if (core.Events[i].Kind != EventKind.RotorJammed) continue;
                    int c = core.Events[i].Index & 3;
                    if (Mode(_modes, c) != EscMode.Run || _turned[c] < 2 * Math.PI / 7 || _due[c] > 0) continue; // out of its run or not yet in it, or the same jam's
                    Jams++;
                    if (Mode(core.Trace.EscMode, c) == EscMode.Run) _due[c] = 20;
                }
                _modes = core.Trace.EscMode;
                for (int c = 0; c < 4; c++) _turned[c] = Mode(_modes, c) == EscMode.Run ? _turned[c] + core.State.RotorSpeed[c] * FlightCore.Dt : 0;
            }

            static EscMode Mode(uint modes, int c) => (EscMode)(modes >> (8 * c) & 15);
        }

        // A jam caught on the clock replays bit for bit: the hard hit on a flight with its motors drawn (their magnets' clocking among them), logged step
        // by step and flown again from its header and its sticks, every record and event. It is the first seed on which a jammed rotor keeps its
        // run (JamWatch). Every step's record, the jam's too, holds the clocks as the step's strikes left them (Propulsion.Retime), not as the sub-steps
        // before them did.
        [Test]
        public void AJamCaughtOnTheClockReplays()
        {
            DroneSpec spec = SkidsDrone.Spec();
            (byte[] log, int jams, int kept, int stale, string flown) Fly(ulong seed)
            {
                var log = new MemoryStream();
                FlightRecorder recorder = null;
                int stale = 0;
                var watch = new JamWatch();
                StrikeScenarios.GrazeResult g = StrikeScenarios.HardHit(spec, seed, s => s.Asymmetry = spec.BuildAsymmetry(), (setup, core) =>
                {
                    LogHeader header = LogHeader.For(setup, core);
                    header.WorldId = "test-range";
                    header.SetDrone(spec, spec.Nominal);
                    recorder = new FlightRecorder(log, header, FlightRecorder.DefaultCapacity, ownsStream: false);
                }, (core, stick) =>
                {
                    recorder.RecordStep(core.State, stick, core.Trace, core.Events);
                    core.Propulsion.Retime(core.State); // changes nothing where the step has done it
                    if (core.Trace.EscPeriod != core.Propulsion.EscPeriods || core.Trace.EscWait != core.Propulsion.EscWaits) stale++;
                    watch.Step(core);
                });
                recorder.Close();
                Assert.That(recorder.Fault, Is.Null);
                return (log.ToArray(), watch.Jams, watch.Kept, stale, g.Describe());
            }
            (byte[] log, int jams, int kept, int stale, string flown) f = default;
            for (ulong seed = 0x450F; seed < 0x450F + 24 && !(f.kept > 0); seed++) f = Fly(seed);
            ContactScenarios.RepositoryMaterials(out ulong materials);
            ReplayResult r = FlightReplay.Run(new MemoryStream(f.log), id => id == "test-range" ? new FlightWorld(RangeScenarios.World) : null, spec.ContentHash,
                surfacesHash: SoilScenarios.Table().Hash, materialsHash: materials);
            TestContext.Out.WriteLine($"{f.flown}; {f.jams} jams of a running motor, {f.kept} kept its run; replay: {r.Message}");
            Clauses.All(c =>
            {
                c.That(f.kept, Is.GreaterThan(0), "the premise: jammed and caught");
                c.That(f.stale, Is.Zero, "the record's clocks are the step's end's");
                c.That(r.Outcome, Is.EqualTo(ReplayOutcome.Match), r.Message);
            });
        }

        // The clock allocates nothing: a start, a run, a strike held back in a step, a loss, the pause and a new start, in one window.
        [Test]
        public void TheClockAllocatesNothing()
        {
            var b = new Bench { Duty = new Corners { RearRight = 0.45, FrontRight = 0.45, RearLeft = 0.45, FrontLeft = 0.45 } };
            void Fly()
            {
                for (int k = 0; k < 1500; k++) b.Step(null, 4);
                HeldBack(b, 0.5);
                b.Prop.SetMotor(Loaded, 1, 10);
                for (int k = 0; k < 10; k++) b.Step(null, 4);
                b.Prop.SetMotor(Loaded, 1, 0);
                for (int k = 0; k < 1500; k++) b.Step(null, 4);
            }
            Fly();
            bool lost = b.Lost;
            b.Lost = false;
            long before = AllocProbe.Before();
            Fly();
            long bytes = AllocProbe.After(before);
            Assert.That(bytes, Is.Zero, AllocProbe.Report());
            Assert.That((lost, b.Lost, b.Mode), Is.EqualTo((true, true, EscMode.Run)), "each time lost and started again");
        }
    }
}
