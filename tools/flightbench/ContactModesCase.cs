using System;
using System.Collections.Generic;
using System.Globalization;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using static Fpv450.Sim.Tests.ContactStepScenarios;

namespace Fpv450.FlightBench
{
    // The contact's modes against the 1 ms step (w26-contact-step 1.1, design §2, D-153): `--contact-modes` prints, from the files and
    // the mass build (ContactStepScenarios.Table), every pair's k, m_eff, c, ω·dt, steps in half a cycle, S and ¼(ω·dt)² at 0, 1, 2 and
    // 3 kg of cargo, legs on and off, with design §2's ω·dt (as 1.1 corrected it) beside each row it has, the soils' table and each build's worst pairs against
    // D-153's bounds; then the legs 64 times stiffer (the known-wrong), and the step's proof (ContactStepScenarios.Fly): the spec's
    // eleven drops at 1 ms against 1/16 ms. It fails when a pair is past its bound or a drop misses its tolerance; the assertions are
    // ContactModesTests' and ContactStepTests'.
    internal static class ContactModesCase
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        static string F(double v, string f) => double.IsNaN(v) ? "-" : v.ToString(f, C);

        static string DesignText(string row, double cargo)
        {
            var (lo, hi) = DesignOmegaDt(row, cargo);
            if (double.IsNaN(hi)) return "";
            if (double.IsNaN(lo)) return "<= " + F(hi, "0.00");
            return lo == hi ? F(lo, "0.000") : F(lo, "0.00") + "-" + F(hi, "0.00");
        }

        public static bool Run()
        {
            DroneSpec spec = PoweredFlightCase.Drone();
            Console.WriteLine("bounds (assumed, D-153): the ground chain w*dt <= " + F(GroundBound, "0.000") + ", every pair w*dt <= "
                + F(PairBound, "0.000") + " and S <= " + F(TestValueBound, "0") + " (the step's limit S < 4, derived); dt " + F(Dt * 1e3, "0") + " ms");
            bool ok = true;
            foreach (bool legs in new[] { true, false })
                foreach (double cargo in Cargo)
                    ok &= Print(spec, cargo, legs, 1, true);

            Console.WriteLine();
            Console.WriteLine("== the known-wrong: the legs' spring 64 times stiffer ==");
            bool wrongFails = false;
            foreach (double cargo in Cargo)
            {
                ModeRow[] rows = Table(spec, cargo, true, 64);
                double legs = 0;
                foreach (ModeRow r in rows)
                    if (r.Legs && r.Ref != "") legs = Math.Max(legs, r.OmegaDt);
                int bad = Failures(rows).Count;
                wrongFails |= bad > 0;
                Console.WriteLine("  " + F(cargo, "0") + " kg: the legs' rows reach w*dt " + F(legs, "0.000") + "; " + bad + " pairs past their bound");
            }
            Console.WriteLine("  the rule " + (wrongFails ? "fails it (as it must)" : "PASSES it: the rule cannot tell"));
            ok &= wrongFails;

            Console.WriteLine();
            ok &= Proof(spec);
            return ok;
        }

        static bool Print(DroneSpec spec, double cargo, bool legs, double scale, bool soils)
        {
            MassProperties body = Body(spec, cargo, legs);
            ModeRow[] rows = Table(spec, cargo, legs, scale);
            Console.WriteLine();
            Console.WriteLine("== " + F(cargo, "0") + " kg of cargo, legs " + (legs ? "on" : "off") + ": m " + F(body.Mass, "0.000") + " kg, I pitch / yaw / roll "
                + F(body.Inertia.XX, "0.0000") + " / " + F(body.Inertia.YY, "0.0000") + " / " + F(body.Inertia.ZZ, "0.0000") + " kg m^2, CoM ("
                + F(body.CenterOfMass.X * 1e3, "0.0") + ", " + F(body.CenterOfMass.Y * 1e3, "0.0") + ", " + F(body.CenterOfMass.Z * 1e3, "0.0") + ") mm ==");
            Console.WriteLine(string.Format(C, "  {0,-4} {1,-72} {2,10} {3,8} {4,8} {5,6} {6,6} {7,6} {8,5} {9,5} {10,6} {11,11}",
                "row", "pair", "k", "m_eff", "c", "w", "w*dt", "steps", "S", "S/4", "E", "design w*dt"));
            ModeRow worstGround = default, worstPair = default, worstS = default;
            foreach (ModeRow r in rows)
            {
                if (r.Ground && r.OmegaDt > worstGround.OmegaDt) worstGround = r;
                if (r.OmegaDt > worstPair.OmegaDt) worstPair = r;
                if (r.TestValue > worstS.TestValue) worstS = r;
                bool soil = r.Name.Contains(" in ") && (r.Name.StartsWith("one tip", StringComparison.Ordinal) || r.Name.StartsWith("four tips", StringComparison.Ordinal));
                if (soil && r.Ref == "") continue; // the soils' table below
                Console.WriteLine(Line(r, cargo));
            }
            if (legs && soils) Soils(rows);
            List<ModeRow> bad = Failures(rows);
            Console.WriteLine("  worst ground pair: " + worstGround.Name + ", w*dt " + F(worstGround.OmegaDt, "0.000") + " (bound " + F(GroundBound, "0.000") + ")");
            Console.WriteLine("  worst pair:        " + worstPair.Name + ", w*dt " + F(worstPair.OmegaDt, "0.000") + " (bound " + F(PairBound, "0.000") + ")");
            Console.WriteLine("  worst S:           " + worstS.Name + ", S " + F(worstS.TestValue, "0.000") + " (bound " + F(TestValueBound, "0") + ")");
            foreach (ModeRow r in bad) Console.WriteLine("  PAST ITS BOUND: " + Line(r, cargo));
            Console.WriteLine("  " + rows.Length + " pairs and modes; " + (bad.Count == 0 ? "every one inside its bound" : bad.Count + " past their bound"));
            return bad.Count == 0;
        }

        static string Line(in ModeRow r, double cargo) =>
            string.Format(C, "  {0,-4} {1,-72} {2,10} {3,8} {4,8} {5,6} {6,6} {7,6} {8,5} {9,5} {10,6} {11,11}",
                r.Ref, r.Name.Length > 72 ? r.Name.Substring(0, 72) : r.Name, F(r.Stiffness, "0"), F(r.Mass, "0.0000"), F(r.Damping, "0.00"),
                F(r.Omega, "0"), F(r.OmegaDt, "0.000"), F(r.Steps, "0.0"), F(r.TestValue, "0.00"), F(r.TestValue / 4 * 100, "0") + "%",
                F(r.Energy * 100, "0.0") + "%", DesignText(r.Ref, cargo));

        // The soils' rows: each set's tip and worst mode (their w*dt, and the mode's name) by state.
        static readonly string[] States =
            { "loading", "at rest after the lightest set-down", "at rest after the heaviest set-down", "after a hard landing (z_m 15 mm)", "at max_sink_m" };

        static void Soils(ModeRow[] rows)
        {
            Console.WriteLine("  the soils, w*dt of one tip / of the worst mode on four tips: loading | at rest after a set-down of 1 | of 1.5 | after z_m 15 mm | at max_sink_m");
            var sets = new List<string>();
            foreach (ModeRow r in rows)
            {
                if (!r.Name.StartsWith("one tip in ", StringComparison.Ordinal)) continue;
                string set = r.Name.Substring(11, r.Name.IndexOf(',') - 11);
                if (!sets.Contains(set)) sets.Add(set);
            }
            foreach (string set in sets)
            {
                var cells = new List<string>();
                foreach (string st in States)
                {
                    double tip = double.NaN, mode = double.NaN;
                    string label = "";
                    foreach (ModeRow r in rows)
                    {
                        if (r.Name == "one tip in " + set + ", " + st) tip = r.OmegaDt;
                        else if (r.Name.StartsWith("four tips in " + set + ", " + st + ": ", StringComparison.Ordinal))
                        {
                            mode = r.OmegaDt;
                            label = r.Name.Substring(r.Name.LastIndexOf(':') + 2);
                        }
                    }
                    cells.Add(F(tip, "0.000") + "/" + F(mode, "0.000") + " " + label);
                }
                Console.WriteLine(string.Format(C, "    {0,-24} {1}", set, string.Join(" | ", cells)));
            }
        }

        // The step's proof: each drop at 1 ms and at 1/16 ms, then the legs 64 times stiffer.
        static bool Proof(DroneSpec spec)
        {
            Console.WriteLine("== the step's proof: the contact chain alone, legs alike, 1 ms against 1/16 ms (tolerances: load and rebound 3 %, sinks 3 % or 0.1 mm, slide 10 % or 1 mm, rest 10 % or 20 ms) ==");
            Console.WriteLine(string.Format(C, "  {0,-40} {1,4} {2,7} {3,9} {4,10} {5,9} {6,9} {7,8} {8,7} {9,4}", "drop", "dt", "touch", "peak N", "rebound", "deepest", "rest sink",
                "slide", "rest s", "c/t"));
            bool ok = true;
            foreach (DropCase d in Drops)
            {
                Landing a = Fly(spec, d, 1), b = Fly(spec, d, 16);
                Console.WriteLine(Row(d.ToString(), "1", a));
                Console.WriteLine(Row("", "1/16", b));
                List<string> misses = Misses(a, b);
                bool clean = a.Crashes + a.Tunnels + b.Crashes + b.Tunnels == 0;
                foreach (string m in misses) Console.WriteLine("    MISSES: " + m);
                if (!clean) Console.WriteLine("    a crash or a tunnel");
                ok &= misses.Count == 0 && clean;
            }
            Console.WriteLine("  the drops " + (ok ? "agree within the tolerances" : "DO NOT agree"));

            // The reference's convergence: a drop at 1, 1/2, ... 1/32 ms, so the 1/16 ms run's own error and the 1 ms error's order show.
            Console.WriteLine("== the reference's convergence: five drops at dt / n ==");
            foreach (int i in new[] { 0, 2, 7, 8, 10 })
            {
                DropCase d = Drops[i];
                for (int n = 1; n <= 32; n *= 2)
                    Console.WriteLine(Row(n == 1 ? d.ToString() : "", n == 1 ? "1" : "1/" + n, Fly(spec, d, n)));
            }

            Console.WriteLine("== the known-wrong: the legs 64 times stiffer (the level drops' rebound must differ by more than 10 % once) ==");
            bool differs = false;
            foreach (DropCase d in Drops)
            {
                if (!d.Level) continue;
                Landing a = Fly(spec, d, 1, 64), b = Fly(spec, d, 16, 64);
                double share = b.Rebound != 0 ? Math.Abs(a.Rebound - b.Rebound) / Math.Abs(b.Rebound) : double.NaN;
                differs |= share > 0.10;
                Console.WriteLine(string.Format(C, "  {0,-40} rebound {1} against {2} m/s ({3} %); peak {4} against {5} N", d.ToString(), F(a.Rebound, "0.0000"),
                    F(b.Rebound, "0.0000"), F(share * 100, "0.0"), F(a.PeakLoad, "0.0"), F(b.PeakLoad, "0.0")));
            }
            Console.WriteLine("  the proof " + (differs ? "fails it (as it must)" : "PASSES it: the proof cannot tell"));
            return ok && differs;
        }

        static string Row(string name, string dt, in Landing r) =>
            string.Format(C, "  {0,-40} {1,4} {2,7} {3,9} {4,10} {5,9} {6,9} {7,8} {8,7} {9,4}", name, dt, F(r.TouchSpeed, "0.000"), F(r.PeakLoad, "0.00"),
                F(r.Rebound, "0.00000"), F(r.Deepest * 1e3, "0.000") + "mm", F(r.RestSink * 1e3, "0.000") + "mm", F(r.Slide * 1e3, "0.00") + "mm",
                F(r.Rest, "0.000"), (r.Crashes + r.Tunnels).ToString(C));
    }
}
