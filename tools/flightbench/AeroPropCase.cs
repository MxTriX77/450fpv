using System;
using System.Collections.Generic;
using System.IO;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using static Fpv450.FlightBench.AeroValidation;

namespace Fpv450.FlightBench
{
    // w26-aero-validation 1.2 on the three-blade prop (D-174; docs/reviews/aero-validation/prop3.md 5-9): the props' tables as the
    // core flies them (Propulsion.Aero on the spec DroneSpec builds from drone.json) against
    // - the rule's own steps (T-MOTOR's V3115 rows of the HQ1050-3, three motors averaged): identity, 0.5 %;
    // - Hobbywing's XRotor 3115 rows of the same prop, its air stated (25 °C, sea level): the hold-out, ±4 % of C_T at 6,000 rpm
    //   and up, ±6 % below; no torque is printed, so κ has no hold-out;
    // - Flash Hobby's HQ1050 and GF1050 rows (no pressure, no torque, no blade count) and the inflow ratios (no three-blade
    //   10-inch run exists): reported;
    // and the known-wrongs on the hold-out's rows: model 119's flown table (the APC 10x4.5MR computed, two blades;
    // drone_skids.json, whose props are models 105-119's) and the two-blade APC 10x5E's measured static line (D-158's prop).
    // Every row is read at the equal Reynolds number (D-161): a row at n rpm in its air is the model at n·(ρ/ρ₀)·(μ₀/μ).
    internal static class AeroPropCase
    {
        const string TMotor = DataRoot + "/prop/t-motor-hq-10x5x3-static.csv";
        const string Hobbywing = DataRoot + "/prop/hobbywing-xrotor-3115-hq-10x5x3-static.csv";
        const string FlashHobby = DataRoot + "/motor-prop/flash-hobby-a3115-900kv.csv";
        const string UiucStatic = DataRoot + "/prop/uiuc-apce-10x5-static.csv";
        const string UiucAdvance = DataRoot + "/prop/uiuc-apce-10x5-advance.csv";
        internal const string Model119Drone = "assets-src/drone/drone_skids.json";

        // A1 (assumed): T-MOTOR's bench at 25 °C and 101.325 kPa. Hobbywing's sheet states 25 °C at sea level. Flash Hobby's page
        // states 26 °C (the pressure assumed 101.325 kPa).
        internal const double BenchKelvin = 298.15, FlashKelvin = 299.15, SeaLevel = 101325;
        const double Identity = 0.005, HoldHigh = 0.04, HoldLow = 0.06, HoldSplitRpm = 6000;

        internal sealed class Step
        {
            public int Throttle;
            public double Rpm, Ct, Kappa = double.NaN;
        }

        /// <summary>Design 6.1's rule written for three blades (prop3.md 7.2): each throttle step's three motors averaged at the
        /// bench's assumed air, C_T from 20 %, κ from 40 %.</summary>
        internal static List<Step> Steps(DataFile f)
        {
            double rho = Density(SeaLevel, BenchKelvin);
            var steps = new List<Step>();
            for (int thr = 20; thr <= 100; thr += 10)
            {
                double rpm = 0, ct = 0, kappa = 0;
                int n = 0;
                for (int i = 0; i < f.Rows.Count; i++)
                {
                    if ((int)f.Number(i, "throttle_pct") != thr) continue;
                    double r = f.Number(i, "rpm"), grams = f.Number(i, "thrust_g");
                    rpm += r;
                    ct += RowCt(grams, r, rho);
                    kappa += f.Number(i, "torque_nm") / (grams / 1000 * G);
                    n++;
                }
                if (n != 3) throw new InvalidDataException(f.Path + ": three motors at " + thr + " %");
                steps.Add(new Step { Throttle = thr, Rpm = rpm / n, Ct = ct / n, Kappa = thr >= 40 ? kappa / n : double.NaN });
            }
            return steps;
        }

        public static bool Run(Report r)
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            var model = new Propulsion(spec.BuildPropulsion());
            var m119 = new Propulsion(DroneSpec.Parse(File.ReadAllText(ContactScenarios.RepositoryFile(Model119Drone))).BuildPropulsion());
            DataFile tm = DataFile.Read(TMotor), hw = DataFile.Read(Hobbywing), fh = DataFile.Read(FlashHobby),
                us = DataFile.Read(UiucStatic), ua = DataFile.Read(UiucAdvance);
            double rhoBench = Density(SeaLevel, BenchKelvin), rhoFh = Density(SeaLevel, FlashKelvin);
            r.Header(spec, $"the model's air {ReferenceDensity} kg/m³ at {ReferenceKelvin - 273.15:0} °C; T-MOTOR's bench assumed and Hobbywing's stated "
                + $"{F(rhoBench, "0.0000")} kg/m³ ({BenchKelvin - 273.15:0} °C, 101.325 kPa); Flash Hobby's {F(rhoFh, "0.0000")} (26 °C stated); "
                + $"D-161: a bench rpm in 25 °C air is the reference air's x {F(ReferenceRpm(1, rhoBench, BenchKelvin), "0.0000")}", tm, hw, fh, us, ua);

            // 1. Identity: the table at the rule's own steps.
            r.Section("1. The tables at the rule's steps (T-MOTOR's V3115 rows of the HQ1050-3, three motors averaged): identity, validates nothing");
            foreach (Step s in Steps(tm))
            {
                double n = ReferenceRpm(s.Rpm, rhoBench, BenchKelvin);
                string at = $"{s.Throttle} %, {F(s.Rpm, "0")} rpm (reference air {F(n, "0")})";
                r.Check("t-motor-v3115", "mean of the three motors' rows", at + ": C_T", s.Ct, ModelCt(model, n), "", Identity, Role.Identity);
                if (!double.IsNaN(s.Kappa))
                    r.Check("t-motor-v3115", "mean of the three motors' rows", at + ": κ", s.Kappa, ModelKappa(model, n), "m", Identity, Role.Identity);
            }

            // 2. The hold-out: Hobbywing's rows, and the known-wrongs on them.
            double[] e = Column(us, "rpm"), ec = Column(us, "ct");
            r.Section("2. Static thrust against Hobbywing's XRotor 3115 rows of the HQ10x5x3 (25 °C, sea level stated): the hold-out; κ: no torque printed, no hold-out");
            for (int i = 0; i < hw.Rows.Count; i++)
            {
                double rpm = hw.Number(i, "rpm"), ct = RowCt(hw.Number(i, "thrust_g"), rpm, rhoBench), n = ReferenceRpm(rpm, rhoBench, BenchKelvin);
                string at = $"{hw.Cell(i, "throttle_pct")} %, {F(rpm, "0")} rpm (reference air {F(n, "0")})" + (rpm > Steps(tm)[8].Rpm ? ", past the table's last step" : "");
                double tol = rpm >= HoldSplitRpm ? HoldHigh : HoldLow;
                r.Check("hobbywing-xrotor-3115", hw.Cell(i, "locator"), at + ": C_T", ct, ModelCt(model, n), "", tol, Role.HoldOut);
                r.Check("hobbywing-xrotor-3115", hw.Cell(i, "locator"), at + ": C_T", ct, ModelCt(m119, n), "", tol, Role.HoldOut,
                    knownWrong: "model 119's flown table (APC 10x4.5MR, computed, two blades)");
                r.Check("hobbywing-xrotor-3115", hw.Cell(i, "locator"), at + ": C_T", ct, Interp(e, ec, rpm), "", tol, Role.HoldOut,
                    knownWrong: "the two-blade APC 10x5E's measured static line (UIUC, held past 6,708 rpm)");
            }

            // 3. Reported: Flash Hobby's three-blade rows (no pressure, no torque, no blade count printed).
            r.Section("3. Flash Hobby's HQ1050 and GF1050 rows (26 °C stated; no pressure, torque or blade count): reported");
            for (int i = 0; i < fh.Rows.Count; i++)
            {
                string prop = fh.Cell(i, "prop");
                if (prop != "HQ1050" && prop != "GF1050") continue;
                double rpm = fh.Number(i, "rpm"), n = ReferenceRpm(rpm, rhoFh, FlashKelvin);
                r.Check("flash-hobby-a3115", fh.Cell(i, "locator"), $"{prop} {fh.Cell(i, "throttle_pct")} %, {F(rpm, "0")} rpm: C_T",
                    RowCt(fh.Number(i, "thrust_g"), rpm, rhoFh), ModelCt(model, n), "", double.NaN, Role.Reported);
            }

            // 4. Reported: the inflow ratios against the two-blade 10x5E's measured runs (A6 adds the blade count's difference).
            r.Section("4. The inflow ratios (C_T(J) over static) against the two-blade 10x5E's runs near 6,710 rpm: reported, no hold-out "
                + "(no three-blade 10-inch run exists; A6 adds UIUC volume 2's mean 3 - 2 blade difference, whose range over its three props is "
                + "-0.018 to -0.006 at J 0.2, -0.045 to -0.017 at 0.4, -0.105 to -0.028 at 0.6: prop3.md 7.5)");
            var (js, cts) = Runs(ua);
            double ct0 = Interp(e, ec, 6708), w9 = 9000 * (2 * Math.PI / 60);
            model.Aero(w9, 0, out double t0, out _);
            foreach (double j in new[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 })
            {
                model.Aero(w9, j * 150 * 0.254, out double t, out _);
                r.Check("uiuc-v1", "apce_10x5_kt0825_6707, kt0826_6710", $"J {F(j, "0.0")}: thrust over static", Interp(js, cts, j) / ct0, t / t0, "",
                    double.NaN, Role.Reported, relative: false);
            }
            double lo = 0.3, hi = 1.0;
            for (int k = 0; k < 60; k++)
            {
                double mid = (lo + hi) / 2;
                model.Aero(w9, mid * 150 * 0.254, out double t, out _);
                if (t > 0) lo = mid; else hi = mid;
            }
            double zero2 = 0;
            for (int k = 0; k + 1 < js.Length; k++)
                if (cts[k] > 0 && cts[k + 1] <= 0) zero2 = js[k] + (js[k + 1] - js[k]) * cts[k] / (cts[k] - cts[k + 1]);
            r.Check("uiuc-v1", "apce_10x5_kt0826_6710", "the zero-thrust J", zero2, lo, "", double.NaN, Role.Reported, relative: false);
            Report.Line("κ: Hobbywing prints no torque, so κ has no hold-out and is not called validated (prop3.md 9).");
            return true;
        }

        /// <summary>The 10x5E's two runs near 6,710 rpm merged as prop_tables.py merges them: the lower run's rows below the upper
        /// run's first J, then the upper run.</summary>
        static (double[] j, double[] ct) Runs(DataFile f)
        {
            var lower = new List<(double, double)>();
            var upper = new List<(double, double)>();
            for (int i = 0; i < f.Rows.Count; i++)
            {
                if (f.Cell(i, "prop") != "apc-10x5e") continue;
                int rpm = (int)f.Number(i, "rpm");
                if (rpm == 6707) lower.Add((f.Number(i, "j"), f.Number(i, "ct")));
                else if (rpm == 6710) upper.Add((f.Number(i, "j"), f.Number(i, "ct")));
            }
            lower.Sort();
            upper.Sort();
            var all = new List<(double j, double ct)>();
            foreach (var x in lower) if (x.Item1 < upper[0].Item1) all.Add(x);
            all.AddRange(upper);
            var js = new double[all.Count];
            var cts = new double[all.Count];
            for (int k = 0; k < all.Count; k++) (js[k], cts[k]) = all[k];
            return (js, cts);
        }

        internal static double[] Column(DataFile f, string column)
        {
            var x = new double[f.Rows.Count];
            for (int i = 0; i < x.Length; i++) x[i] = f.Number(i, column);
            return x;
        }

        /// <summary>Linear between the points, held past the ends.</summary>
        internal static double Interp(double[] xs, double[] ys, double x)
        {
            if (x <= xs[0]) return ys[0];
            for (int k = 0; k + 1 < xs.Length; k++)
                if (x <= xs[k + 1]) return ys[k] + (ys[k + 1] - ys[k]) * (x - xs[k]) / (xs[k + 1] - xs[k]);
            return ys[ys.Length - 1];
        }
    }
}
