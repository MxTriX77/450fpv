using System;
using System.IO;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.UI;
using static Fpv450.FlightBench.AeroValidation;

namespace Fpv450.FlightBench
{
    // w26-aero-validation 1.7 and 1.8 on the three-blade plant (D-174; docs/reviews/aero-validation/motor-prop.md):
    // - the motor's leg: at each T-Motor 3115 row the core's DC motor (Propulsion.TorqueConstant, Resistance, NoLoadTorque) with
    //   the row's own speed and shaft power as the load, the supply current asserted at 20-80 % within ±5 % (the hold-out), the
    //   10, 90 and 100 % rows reported with the resistance and the winding's rise that close them; one row proving the steady law
    //   is the core's (SubStep run to rest at a held duty); the known-wrong, the winding's own 0.046 ohm as the whole chain;
    //   Hobbywing's and Flash Hobby's rows reported: the resistance each implies and the model at the row's throttle;
    // - the system's leg: the core's motors and bus run to rest at a held duty on a full pack, the duty that hovers each take-off
    //   mass found by bisection, full throttle at duty 1; each asserted within 1 % of the hand's literals (prop_tables.py
    //   section 4: guards the arithmetic, validates nothing); the w27 spec's scenario (1.7 kg inside the three-blade band
    //   42.1-43.8 % of mixer, w27-propulsion.md 2.1) with model 119's plant its known-wrong; the hover's thrust against
    //   Hobbywing's rows at its rotor speed (the hold-out); the class's band reported.
    internal static class AeroMotorPropCase
    {
        const string TMotor = DataRoot + "/motor-prop/t-motor-3115-900kv.csv";
        const string FlashHobby = DataRoot + "/motor-prop/flash-hobby-a3115-900kv.csv";
        const string Hobbywing = DataRoot + "/prop/hobbywing-xrotor-3115-hq-10x5x3-static.csv";
        const double Motor = 0.05, Hand = 0.01, Law = 1e-6, HoldOut = 0.04, KnownWrongOhm = 0.046;
        static readonly double[] Cargo = { 0, 1, 1.7, 2, 3 };

        // The hand's literals (prop_tables.py section 4: the static plant on the built tables, 0.096 ohm, D-069's packs, the 23.3 g
        // props): mixer % and rpm at each cargo; full throttle's kgf and rpm.
        static readonly double[] HandMixer = { 32.97, 38.43, 42.11, 43.67, 48.85 };
        static readonly double[] HandRpm = { 6597, 7314, 7768, 7957, 8570 };
        const double HandFullKgf = 15.76, HandFullRpm = 12530;

        // w27-propulsion.md 2.1's three-blade band at 1.7 kg, mixer % ((a) T-MOTOR's 900 KV 50 % row flat; (b) Flash Hobby's HQ1050
        // with T-Motor's κ): the w27 spec's scenario. The class's band (heavy-quad-propulsion.md 4.1, P/D), reported: never asserted
        // on these tables (D-159), its 42.6 and 44.0 are these very V3115 rows.
        const double BandLow = 42.1, BandHigh = 43.8;
        static readonly double[,] ClassBand = { { 36.1, 34.2, 35.6 }, { 42.0, 39.3, 40.7 }, { 45.8, 42.6, 44.0 }, { 47.5, 44.0, 45.3 }, { 53.3, 48.7, 50.3 } };

        // w27-propulsion.md 2.1's three-blade (a) / (b) mixer at each cargo, the note's row each cargo's is printed beside.
        static readonly double[,] ThreeBlade = { { 32.5, 33.9 }, { 38.3, 39.8 }, { 42.1, 43.8 }, { 43.8, 45.5 }, { 49.2, 51.0 } };

        public static bool Run(Report r)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            PropulsionSpec plant = spec.BuildPropulsion();
            var model = new Propulsion(plant);
            DataFile tm = DataFile.Read(TMotor), fh = DataFile.Read(FlashHobby), hw = DataFile.Read(Hobbywing);
            double ke = model.TorqueConstant(0), ohm = model.Resistance(0), q0 = model.NoLoadTorque(0);
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong mh);
            ContactSpec contacts = spec.BuildContacts(spec.Nominal, materials, mh);
            double rw20 = spec.Internals[0].WindingResistance, alpha = contacts.CopperTemperatureCoefficient;
            r.Header(spec, $"the core's motor: Ke = Kt {F(ke, "0.0000000")} V·s/rad, R {F(ohm, "0.000")} ohm (the winding's {F(rw20, "0.000")} at 20 °C, "
                + $"copper {F(alpha, "0.00000")}/K), I0 {F(q0 / ke, "0.00")} A; the hover in {ReferenceDensity} kg/m³", tm, fh, hw);

            // 1. The motor against T-Motor's 3115 rows.
            r.Section("1. The DC motor at T-Motor's 3115 900 KV rows (C10.5x5x3), the row's speed and shaft power as the load: supply current");
            PropulsionSpec wrongPlant = spec.BuildPropulsion();
            for (int i = 0; i < 4; i++) wrongPlant.Motors[i].Resistance = KnownWrongOhm;
            var wrong = new Propulsion(wrongPlant);
            for (int i = 0; i < tm.Rows.Count; i++)
            {
                int thr = (int)tm.Number(i, "throttle_pct");
                double w = tm.Number(i, "rpm") * (2 * Math.PI / 60), volts = tm.Number(i, "supply_v"), load = tm.Number(i, "power_shaft_w") / w;
                double bench = tm.Number(i, "supply_current_a");
                bool asserted = thr >= 20 && thr <= 80;
                string at = $"{thr} %, {F(volts, "0.00")} V, {tm.Cell(i, "rpm")} rpm, {tm.Cell(i, "power_shaft_w")} W";
                double supply = Supply(model, w, volts, load);
                r.Check("t-motor-3115", tm.Cell(i, "locator"), at, bench, supply, "A", asserted ? Motor : double.NaN, asserted ? Role.HoldOut : Role.Reported);
                if (asserted)
                    r.Check("t-motor-3115", tm.Cell(i, "locator"), at, bench, Supply(wrong, w, volts, load), "A", Motor, Role.HoldOut,
                        knownWrong: $"the winding's own {KnownWrongOhm} ohm as the whole chain");
                else
                {
                    double motorAmps = (load + q0) / ke, close = (bench * volts / motorAmps - ke * w) / motorAmps;
                    Report.Line($"|  |  | {thr} %: closed by R {F(close, "0.0000")} ohm, the winding {F((close - ohm) / (rw20 * alpha), "+0;-0")} K over the flown chain's "
                        + "(the magnets' share not split out) |  |  |  |  |  |  |  |");
                }
            }

            // 2. The steady law is the core's.
            r.Section("2. The steady law is the core's: SubStep run to rest at a held duty of 0.5 on a full pack (1e-6)");
            Rest rest = RunToRest(plant, 0.5);
            double amps = (rest.Torque + q0) / ke, duty = (ke * rest.Omega + ohm * amps) / rest.Volts;
            r.Check("core", "Propulsion.SubStep", "duty 0.5: the law's duty at the core's speed and volts", 0.5, duty, "", Law, Role.Consistency);
            r.Check("core", "Propulsion.SubStep", "duty 0.5: the law's supply current against the core's", rest.Supply / 4, duty * amps, "A", Law, Role.Consistency);

            // 3. Reported: Hobbywing's and Flash Hobby's rows (another motor and ESC; the throttle taken as the duty).
            r.Section("3. Hobbywing's XRotor 3115 rows (HQ10x5x3, 24 V, 25 °C) and Flash Hobby's A3115 rows: the model at the row's throttle and volts, reported");
            double rhoHw = Density(AeroPropCase.SeaLevel, AeroPropCase.BenchKelvin), rhoFh = Density(AeroPropCase.SeaLevel, AeroPropCase.FlashKelvin);
            for (int i = 0; i < hw.Rows.Count; i++)
                AtThrottle(r, model, hw, i, rhoHw, AeroPropCase.BenchKelvin, ke, rw20);
            for (int i = 0; i < fh.Rows.Count; i++)
                if (fh.Cell(i, "prop") != "FH1050") AtThrottle(r, model, fh, i, rhoFh, AeroPropCase.FlashKelvin, ke, rw20);
            Report.Line($"Hobbywing prints the winding's 41 mohm; the rows' resistance less it is the ESC, the leads and the warm copper. The model flies {F(ohm, "0.000")} ohm.");

            // 4. The hover and full throttle on the core.
            FcSettings defaults = FcSettingsStore.PlayerDefault, pilots = FcSettingsStore.FromJson(LiftoffYawCase.PilotsFile);
            var fcDefault = new FlightController(defaults, Spins);
            var fcPilot = new FlightController(pilots, Spins);
            r.Section("4. The hover on the core (static, out of ground effect, a full pack, 1.225 kg/m³): mixer % against the hand's literals");
            var full = RunToRest(plant, 1);
            PropulsionSpec old = Model119Plant();
            double mixer17 = 0, rpmB = ReferenceRpm(1, rhoHw, AeroPropCase.BenchKelvin);
            double[] hwRpm = AeroPropCase.Column(hw, "rpm"), hwCt = new double[hw.Rows.Count];
            for (int i = 0; i < hwCt.Length; i++) hwCt[i] = RowCt(hw.Number(i, "thrust_g"), hwRpm[i], rhoHw);
            var lines = new System.Collections.Generic.List<string>();
            for (int c = 0; c < Cargo.Length; c++)
            {
                double mass = spec.BuildMass(new Loadout { Payload = Cargo[c], Legs = true }).Properties.Mass;
                Rest h = Hover(plant, mass);
                double mixer = 100 * MixerOf(fcDefault, h.Duty), rpm = h.Omega * 60 / (2 * Math.PI);
                if (Cargo[c] == 1.7) mixer17 = mixer;
                string at = $"{F(Cargo[c], "0.0")} kg ({F(mass, "0.000")} kg)";
                r.Check("hand", "prop_tables.py section 4", at + ": mixer %", HandMixer[c], mixer, "%", Hand, Role.Identity);
                r.Check("hand", "prop_tables.py section 4", at + ": rpm", HandRpm[c], rpm, "rpm", Hand, Role.Identity);
                double bench = rpm / rpmB, ct = h.Thrust / 4 / (ReferenceDensity * (rpm / 60) * (rpm / 60) * Diameter4);
                bool inside = bench >= hwRpm[0] && bench <= hwRpm[hwRpm.Length - 1];
                r.Check("hobbywing-xrotor-3115", "its rows' C_T, linear in rpm", $"{at}: the hover's C_T at {F(rpm, "0")} rpm (the bench's {F(bench, "0")})",
                    AeroPropCase.Interp(hwRpm, hwCt, bench), ct, "", inside ? HoldOut : double.NaN, inside ? Role.HoldOut : Role.Reported);
                double sd = LiftoffYawCase.StickFor(fcDefault, mixer / 100), sp = LiftoffYawCase.StickFor(fcPilot, mixer / 100);
                lines.Add($"| {at} | {F(mixer, "0.00")} | {F(100 * h.Duty, "0.00")} | {F(rpm, "0")} | {F(100 * sd, "0.0")} / {Osd(sd, defaults)} | "
                    + $"{F(100 * sp, "0.0")} / {Osd(sp, pilots)} | {F(h.Volts, "0.00")} | {F(h.Supply, "0.0")} | {F(h.Volts * h.Supply, "0")} | "
                    + $"{F(full.Thrust / (mass * G), "0.00")} | {F(ThreeBlade[c, 0], "0.0")} / {F(ThreeBlade[c, 1], "0.0")} | "
                    + $"{F(ClassBand[c, 0], "0.0")} / {F(ClassBand[c, 1], "0.0")} / {F(ClassBand[c, 2], "0.0")} |");
                if (Cargo[c] == 1.7)
                {
                    r.Check("w27-propulsion.md 2.1", "the three-blade band (a)-(b)", $"{at}: mixer % inside {F(BandLow, "0.0")}-{F(BandHigh, "0.0")}",
                        (BandLow + BandHigh) / 2, mixer, "%", (BandHigh - BandLow) / 2, Role.Scenario, relative: false);
                    r.Check("w27-propulsion.md 2.1", "the three-blade band (a)-(b)", $"{at}: mixer % inside {F(BandLow, "0.0")}-{F(BandHigh, "0.0")}",
                        (BandLow + BandHigh) / 2, 100 * MixerOf(fcDefault, Hover(old, mass).Duty), "%", (BandHigh - BandLow) / 2, Role.Scenario, relative: false,
                        knownWrong: "models 105-119's two-blade plant (APC 10x4.5MR, 0.11 ohm; the spec's model 117 at 49.6 %)");
                }
            }
            double kgf = full.Thrust / G, fullRpm = full.Omega * 60 / (2 * Math.PI);
            r.Check("hand", "prop_tables.py section 4", "full throttle: kgf", HandFullKgf, kgf, "kgf", Hand, Role.Identity);
            r.Check("hand", "prop_tables.py section 4", "full throttle: rpm", HandFullRpm, fullRpm, "rpm", Hand, Role.Identity);

            Console.WriteLine();
            Console.WriteLine("## 5. The hover and the punch (the core; the stick and the OSD on the player's default 100 / 48 and the pilot's saved 12 / 12)");
            Console.WriteLine("| Cargo (take-off mass) | Mixer % | Duty % | rpm | Stick % / OSD, 100 / 48 | Stick % / OSD, 12 / 12 | Bus V | Bus A | W | T/W "
                + "| w27-propulsion.md 2.1, three-blade (a) / (b) | The class's band (heavy-quad-propulsion.md 4.1, P/D: reported) |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string l in lines) Console.WriteLine(l);
            double heavy = spec.BuildMass(new Loadout { Payload = 3, Legs = true }).Properties.Mass;
            Console.WriteLine($"Full throttle (duty 1, a full pack): {F(kgf, "0.00")} kgf at {F(fullRpm, "0")} rpm, {F(full.Supply / 4, "0.0")} A a motor from the bus at "
                + $"{F(full.Volts, "0.00")} V; the punch margin at 3 kg {F(full.Thrust / (heavy * G) - 1, "0.00")} g. The 1.7 kg hover: mixer {F(mixer17, "0.00")} %.");
            return true;
        }

        static readonly bool[] Spins = { true, false, false, true };

        static int Osd(double stick, in FcSettings s) => FlightOsd.ThrottlePercent(1000 + 1000 * stick, s.min_check);

        /// <summary>The mixer output whose duty is duty (FlightController.DutyOf inverted by bisection).</summary>
        static double MixerOf(FlightController fc, double duty)
        {
            double lo = 0, hi = 1;
            for (int k = 0; k < 60; k++)
            {
                double mid = (lo + hi) / 2;
                if (fc.DutyOf(mid) < duty) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }

        /// <summary>The steady DC motor (the law section 2 proves the core's): the supply current at speed w, bus volts and a
        /// load torque, with the core's constants.</summary>
        static double Supply(Propulsion p, double w, double volts, double load)
        {
            double ke = p.TorqueConstant(0), amps = (load + p.NoLoadTorque(0)) / ke;
            return (ke * w + p.Resistance(0) * amps) / volts * amps;
        }

        /// <summary>A row of another bench at its throttle (taken as the duty) and volts: the resistance it implies with the
        /// core's Ke and I0, and the model's speed, thrust and supply current there (the core's motor and prop, the prop read at
        /// the equal Reynolds number and scaled to the row's air).</summary>
        static void AtThrottle(Report r, Propulsion p, DataFile f, int i, double rho, double kelvin, double ke, double rw20)
        {
            double d = f.Number(i, "throttle_pct") / 100, volts = f.Number(i, "supply_v"), amps = f.Number(i, "supply_current_a");
            double w = f.Number(i, "rpm") * (2 * Math.PI / 60), q0 = p.NoLoadTorque(0), ohm = p.Resistance(0);
            double implied = (d * volts - ke * w) / (amps / d);
            // The model at the row's throttle: the speed where the motor's torque meets the prop's.
            double lo = 10, hi = 3000;
            double thrust = 0;
            for (int k = 0; k < 80; k++)
            {
                double mid = (lo + hi) / 2;
                Load(p, mid, rho, kelvin, out double t, out double q);
                thrust = t;
                if (d * volts - ke * mid - ohm * (q + q0) / ke > 0) lo = mid; else hi = mid;
            }
            Load(p, lo, rho, kelvin, out thrust, out double torque);
            string at = $"{f.Cell(i, "prop")} {f.Cell(i, "throttle_pct")} %, {F(volts, "0.0")} V";
            r.Check(f.Source, f.Cell(i, "locator"), at + ": supply current", amps, d * (torque + q0) / ke, "A", double.NaN, Role.Reported);
            r.Check(f.Source, f.Cell(i, "locator"), at + ": rpm", f.Number(i, "rpm"), lo * 60 / (2 * Math.PI), "rpm", double.NaN, Role.Reported);
            r.Check(f.Source, f.Cell(i, "locator"), at + ": the resistance it implies (the throttle as the duty)", implied, ohm, "ohm", double.NaN, Role.Reported,
                relative: false);
        }

        /// <summary>The core's static prop at speed w (rad/s) in air of density rho at kelvin: read at the equal Reynolds number
        /// (D-161) and scaled to that air.</summary>
        static void Load(Propulsion p, double w, double rho, double kelvin, out double thrust, out double torque)
        {
            double rpm = w * 60 / (2 * Math.PI), at = ReferenceRpm(rpm, rho, kelvin), wr = at * (2 * Math.PI / 60);
            p.Aero(wr, 0, out double t, out double q);
            double scale = rho * w * w / (ReferenceDensity * wr * wr);
            thrust = t * scale;
            torque = q * scale;
        }

        internal struct Rest
        {
            public double Duty, Omega, Thrust, Torque, Volts, Supply;
        }

        /// <summary>The core's motors, props and bus (Propulsion.BeginStep and SubStep, as FlightCore drives them) at a held duty
        /// on a full pack, still air, run to rest: three seconds of 1 ms steps, the packs held full.</summary>
        internal static Rest RunToRest(PropulsionSpec plant, double duty)
        {
            var p = new Propulsion(plant);
            var s = new FlightState { Attitude = Quat.Identity, PackCharge0 = 1, PackCharge1 = 1 };
            Corners d = default;
            for (int i = 0; i < 4; i++)
            {
                d[i] = duty;
                s.EscCommand[i] = duty;
                s.RotorSpeed[i] = 1000 * duty;
            }
            p.StartRunning(s); // a bench's rotors set turning: in their ESCs' run
            var loads = new RotorLoads();
            for (int k = 0; k < 3000; k++)
            {
                p.BeginStep(s);
                loads = new RotorLoads();
                for (int j = 0; j < FlightController.LoopsPerStep; j++) p.SubStep(ref s, d, true, FlightController.LoopDt, ref loads);
                s.PackCharge0 = s.PackCharge1 = 1;
            }
            p.BeginStep(s);
            var rest = new Rest { Duty = duty, Volts = loads.Volts, Omega = s.RotorSpeed[0], Torque = p.Torque(0) };
            for (int i = 0; i < 4; i++)
            {
                rest.Thrust += p.Thrust(i);
                rest.Supply += loads.SupplyAmps[i] / loads.SubSteps;
            }
            return rest;
        }

        /// <summary>The duty whose rest lifts mass (bisection on RunToRest's thrust).</summary>
        internal static Rest Hover(PropulsionSpec plant, double mass)
        {
            double lo = 0.06, hi = 1;
            for (int k = 0; k < 40; k++)
            {
                double mid = (lo + hi) / 2;
                if (RunToRest(plant, mid).Thrust < mass * G) lo = mid; else hi = mid;
            }
            return RunToRest(plant, (lo + hi) / 2);
        }

        /// <summary>Model 119's plant (models 105-119's props and 0.11 ohm, drone_skids.json's): the known-wrong.</summary>
        static PropulsionSpec Model119Plant() =>
            DroneSpec.Parse(File.ReadAllText(ContactScenarios.RepositoryFile(AeroPropCase.Model119Drone))).BuildPropulsion();
    }
}
