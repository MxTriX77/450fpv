using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tests;

namespace Fpv450.FlightBench
{
    // w26-aero-validation 1.1 (design §3, §4): `--aero-validation <module> | --list | --data | all`. The module registry (each
    // module, its note and its state), the reader of tools/flightbench/data/aero-validation/ (the README's format: it refuses what
    // tests/test_aero_validation_data.py refuses, and reads numbers with DetJson.ParseNumber), the check row (source, locator,
    // condition, data, model, tolerance, role) and its known-wrong twin, the printer and the exit rule: 0 only when every asserted
    // row passes, every known-wrong fails the rows its note names and the data read; 1 otherwise; 2 for an unknown module.
    internal static class AeroValidation
    {
        internal const string DataRoot = "tools/flightbench/data/aero-validation";
        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        internal sealed class Module
        {
            public string Name, Note, State;
            public Func<Report, bool> Run;
        }

        // Design §5's map; a module without a case yet has Run null.
        internal static readonly Module[] Modules =
        {
            new Module { Name = "prop", Note = "docs/reviews/aero-validation/prop3.md", State = "built on the three-blade prop (D-174); its case runs", Run = AeroPropCase.Run },
            new Module { Name = "motor-prop", Note = "docs/reviews/aero-validation/motor-prop.md", State = "built (0.096 ohm, the three-blade tables); its case runs", Run = AeroMotorPropCase.Run },
            new Module { Name = "forward-flight", Note = "docs/reviews/aero-validation/forward-flight.md", State = "to research (task 2.1)" },
            new Module { Name = "flapping", Note = "docs/reviews/aero-validation/flapping.md", State = "to research (task 2.2)" },
            new Module { Name = "vortex-ring", Note = "docs/reviews/aero-validation/vortex-ring.md", State = "to research (task 2.3)" },
            new Module { Name = "ground-effect", Note = "docs/reviews/aero-validation/ground-effect.md", State = "to research (task 2.4)" },
            new Module { Name = "interference", Note = "docs/reviews/aero-validation/interference.md", State = "to research (task 2.5)" },
            new Module { Name = "wake-wander", Note = "docs/reviews/aero-validation/wake-wander.md", State = "to research (task 2.6)" },
            new Module { Name = "hull-moment", Note = "docs/reviews/aero-validation/hull-moment.md", State = "to decide (task 2.7)" },
            new Module { Name = "wind", Note = "docs/reviews/aero-validation/wind.md", State = "to research (task 2.8)" },
            new Module { Name = "shake-attribution", Note = "docs/reviews/aero-validation/shake-attribution.md", State = "a standing test (task 2.9)" },
        };

        public static int Run(string arg)
        {
            if (arg == "--list")
            {
                foreach (Module m in Modules) Console.WriteLine($"{m.Name,-18} {m.Note,-55} {m.State}");
                return 0;
            }
            if (arg == "--data")
            {
                int files = 0, rows = 0;
                try
                {
                    foreach (string rel in DataFiles())
                    {
                        DataFile f = DataFile.Read(rel);
                        Console.WriteLine($"{rel,-80} {f.Rows.Count,4} rows  0x{f.Hash:X16}");
                        files++;
                        rows += f.Rows.Count;
                    }
                }
                catch (InvalidDataException e)
                {
                    Console.WriteLine("REFUSED: " + e.Message);
                    return 1;
                }
                Console.WriteLine($"aero-validation data: {files} files, {rows} rows");
                return 0;
            }
            var run = new List<Module>();
            foreach (Module m in Modules)
                if ((arg == "all" && m.Run != null) || m.Name == arg) run.Add(m);
            if (run.Count == 0)
            {
                Console.Error.WriteLine($"flightbench --aero-validation: unknown module '{arg}'; the modules:");
                foreach (Module m in Modules) Console.Error.WriteLine("  " + m.Name);
                return 2;
            }
            bool ok = true;
            foreach (Module m in run)
            {
                if (m.Run == null)
                {
                    Console.WriteLine($"aero-validation {m.Name}: no case yet ({m.State})");
                    ok = false;
                    continue;
                }
                var report = new Report(m);
                bool read;
                try { read = m.Run(report); }
                catch (InvalidDataException e)
                {
                    Console.WriteLine("REFUSED: " + e.Message);
                    read = false;
                }
                ok &= report.Summary(read);
            }
            return ok ? 0 : 1;
        }

        /// <summary>Every data file, relative to the repository, in ordinal order.</summary>
        internal static List<string> DataFiles()
        {
            string root = Path.GetDirectoryName(ContactScenarios.RepositoryFile(Path.Combine(DataRoot, "README.md")));
            var list = new List<string>();
            foreach (string f in Directory.GetFiles(root, "*.csv", SearchOption.AllDirectories))
                list.Add(DataRoot + "/" + Path.GetRelativePath(root, f).Replace('\\', '/'));
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        // ---- the data ----

        internal sealed class DataFile
        {
            static readonly string[] Keys = { "source", "url", "what", "conditions", "label", "read" };
            static readonly HashSet<string> Text = new HashSet<string> { "prop", "motor", "operation", "source", "locator" };

            public string Path, Source;
            public Dictionary<string, string> Comments = new Dictionary<string, string>();
            public string[] Header;
            public List<string[]> Rows = new List<string[]>();
            public ulong Hash;

            public string Cell(int row, string column) => Rows[row][Column(column)];
            public double Number(int row, string column) => DetJson.ParseNumber(Cell(row, column));

            public int Column(string column)
            {
                int k = Array.IndexOf(Header, column);
                if (k < 0) throw new InvalidDataException(Path + ": no column '" + column + "'");
                return k;
            }

            /// <summary>A data file by its path from the repository's root, held to the README's format.</summary>
            public static DataFile Read(string relative)
            {
                byte[] raw = File.ReadAllBytes(ContactScenarios.RepositoryFile(relative));
                var f = new DataFile { Path = relative, Hash = GoldenFlights.Fnv(0xCBF29CE484222325UL, raw, 0, raw.Length) };
                void Refuse(string why) => throw new InvalidDataException(relative + ": " + why);
                if (Array.IndexOf(raw, (byte)'\r') >= 0 || raw.Length == 0 || raw[raw.Length - 1] != (byte)'\n') Refuse("LF line ends and a final newline");
                string[] lines = Encoding.UTF8.GetString(raw).TrimEnd('\n').Split('\n');
                int k = 0;
                for (; k < lines.Length && lines[k].StartsWith("#", StringComparison.Ordinal); k++)
                {
                    Match m = Regex.Match(lines[k], "^# ([a-z]+): (.+)$");
                    if (!m.Success) Refuse("a comment line is '# key: text': " + lines[k]);
                    f.Comments[m.Groups[1].Value] = m.Groups[2].Value;
                }
                foreach (string key in Keys)
                    if (!f.Comments.ContainsKey(key)) Refuse($"the '{key}' line");
                string label = f.Comments["label"].Split(' ')[0].TrimEnd(',');
                if (label != "measured" && label != "published" && label != "derived") Refuse("the label is measured, published or derived");
                f.Source = f.Comments["source"].Split(',')[0];
                if (!Regex.IsMatch(f.Source, "^[a-z0-9-]+$")) Refuse("the source line starts with the rows' short id");
                if (k >= lines.Length) Refuse("a header row");
                for (int i = k; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith("#", StringComparison.Ordinal)) Refuse("the comment lines come first");
                    if (lines[i].IndexOf('"') >= 0) Refuse("no quotes");
                }
                f.Header = lines[k].Split(',');
                int n = f.Header.Length;
                if (n < 2 || f.Header[n - 2] != "source" || f.Header[n - 1] != "locator") Refuse("the header ends in source, locator");
                if (new HashSet<string>(f.Header).Count != n) Refuse("a column twice");
                foreach (string h in f.Header)
                    if (!Regex.IsMatch(h, "^[a-z][a-z0-9_]*$")) Refuse("snake case: " + h);
                for (int i = k + 1; i < lines.Length; i++)
                {
                    string[] cells = lines[i].Split(',');
                    if (cells.Length != n) Refuse("a field for every column: " + lines[i]);
                    if (cells[n - 2] != f.Source || cells[n - 1].Trim().Length == 0) Refuse("the row's source and locator: " + lines[i]);
                    for (int c = 0; c < n; c++)
                    {
                        if (Text.Contains(f.Header[c]) || cells[c].Length == 0) continue;
                        double v;
                        try { v = DetJson.ParseNumber(cells[c]); }
                        catch (FormatException) { v = double.NaN; }
                        if (double.IsNaN(v) || double.IsInfinity(v)) Refuse($"{f.Header[c]} is a number: {cells[c]}");
                    }
                    f.Rows.Add(cells);
                }
                if (f.Rows.Count == 0) Refuse("rows");
                return f;
            }
        }

        // ---- the checks ----

        internal enum Role { HoldOut, Consistency, Identity, Scenario, Reported }

        /// <summary>A case's output: its header, its rows a check (and each known-wrong's), the summary and the exit.</summary>
        internal sealed class Report
        {
            readonly Module _module;
            int _asserted, _pass, _reported, _wrongs, _wrongsFail, _wrongRows;
            double _worst = double.PositiveInfinity;
            string _worstAt = "-", _worstText = "-";
            readonly Dictionary<string, (int rows, int failed)> _wrong = new Dictionary<string, (int, int)>();

            public Report(Module m) => _module = m;

            public void Header(DroneSpec spec, string air, params DataFile[] files)
            {
                Console.WriteLine($"# aero-validation {_module.Name}: {_module.Note}");
                Console.WriteLine($"drone.json 0x{spec.ContentHash:X16}, physics model {LogFormat.ModelVersion}; {air}");
                foreach (DataFile f in files) Console.WriteLine($"  {f.Path}: {f.Rows.Count} rows, 0x{f.Hash:X16}");
            }

            public void Section(string title)
            {
                Console.WriteLine();
                Console.WriteLine("## " + title);
                Console.WriteLine("| Source | Locator | Condition | Data | Model | Difference | Tolerance | Margin | Role | |");
                Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
            }

            public static void Line(string text) => Console.WriteLine(text);

            /// <summary>A check: data and model in unit; the difference relative (model / data − 1) when relative, else model − data;
            /// tol the tolerance on the difference's size in the same terms (a relative one as a share). A reported row has tol NaN
            /// or role Reported. Returns whether it is inside.</summary>
            public bool Check(string source, string locator, string condition, double data, double model, string unit, double tol, Role role,
                bool relative = true, string knownWrong = null)
            {
                double diff = relative ? model / data - 1 : model - data;
                bool inside = !double.IsNaN(diff) && (double.IsNaN(tol) || Math.Abs(diff) <= tol);
                double margin = double.IsNaN(tol) ? double.NaN : tol - Math.Abs(diff);
                string verdict;
                if (knownWrong != null)
                {
                    verdict = inside ? "PASSES (bad)" : "FAILS (as it must)";
                    _wrong.TryGetValue(knownWrong, out var w);
                    _wrong[knownWrong] = (w.rows + 1, w.failed + (inside ? 0 : 1));
                }
                else if (role == Role.Reported || double.IsNaN(tol))
                {
                    verdict = "REPORT";
                    _reported++;
                }
                else
                {
                    verdict = inside ? "PASS" : "FAIL";
                    _asserted++;
                    if (inside) _pass++;
                }
                string D(double d) => relative ? (Math.Round(100 * d, 2) + 0.0).ToString("+0.00;-0.00;0.00", C) + " %"
                    : (Math.Round(d, 4) + 0.0).ToString("+0.0000;-0.0000;0.0000", C) + " " + unit;
                string T(double t) => double.IsNaN(t) ? "-" : relative ? "±" + (100 * t).ToString("0.0###", C) + " %" : "±" + t.ToString("0.0###", C) + " " + unit;
                string M(double m) => double.IsNaN(m) ? "-" : relative ? (100 * m).ToString("0.00", C) + " %" : m.ToString("0.0000", C) + " " + unit;
                if (knownWrong == null && verdict != "REPORT" && (relative ? margin : margin / Math.Abs(data)) < _worst)
                {
                    _worst = relative ? margin : margin / Math.Abs(data);
                    _worstAt = $"{source} {condition}";
                    _worstText = M(margin);
                }
                Console.WriteLine($"| {source} | {locator} | {condition} | {Num(data)} {unit} | {Num(model)} {unit} | {D(diff)} | {T(tol)} | {M(margin)} | "
                    + $"{(knownWrong != null ? "known-wrong: " + knownWrong : RoleName(role))} | {verdict} |");
                return inside;
            }

            static string RoleName(Role r) => r == Role.HoldOut ? "hold-out" : r == Role.Identity ? "identity" : r == Role.Consistency ? "consistency"
                : r == Role.Scenario ? "the spec's scenario" : "reported";

            static string Num(double x) => double.IsNaN(x) ? "-" : Math.Abs(x) >= 100 ? x.ToString("0.0", C) : Math.Abs(x) >= 1 ? x.ToString("0.000", C) : x.ToString("0.00000", C);

            /// <summary>The summary line; true when the case passes (decision 6).</summary>
            public bool Summary(bool read)
            {
                foreach (var w in _wrong.Values)
                {
                    _wrongs++;
                    _wrongRows += w.rows;
                    if (w.failed == w.rows) _wrongsFail++;
                }
                Console.WriteLine();
                Console.WriteLine($"aero-validation {_module.Name}: {_asserted} asserted, {_pass} pass, {_asserted - _pass} fail; {_wrongs} known-wrong, "
                    + $"{_wrongsFail} fail as they must (on every row of theirs, {_wrongRows} in all); {_reported} reported; worst margin "
                    + $"{_worstText} at {_worstAt}");
                return read && _pass == _asserted && _wrongsFail == _wrongs;
            }
        }

        // ---- the air ----

        /// <summary>Sutherland's viscosity of air, Pa·s, at a temperature in kelvin (μ₀ 1.458e-6, S 110.4 K: published).</summary>
        internal static double Viscosity(double kelvin) => 1.458e-6 * kelvin * Math.Sqrt(kelvin) / (kelvin + 110.4);

        /// <summary>Dry air's density at a pressure (Pa) and a temperature (K), R 287.053 J/(kg·K).</summary>
        internal static double Density(double pascal, double kelvin) => pascal / (287.053 * kelvin);

        /// <summary>D-161: the rpm in the tables' reference air (1.225 kg/m³, 15 °C) with the Reynolds number of rpm in air of
        /// density rho at kelvin: rpm·(ρ/ρ₀)·(μ₀/μ).</summary>
        internal static double ReferenceRpm(double rpm, double rho, double kelvin) => rpm * (rho / ReferenceDensity) * (Viscosity(ReferenceKelvin) / Viscosity(kelvin));

        internal const double ReferenceDensity = 1.225, ReferenceKelvin = 288.15, Diameter4 = 0.254 * 0.254 * 0.254 * 0.254, G = 9.80665;

        /// <summary>The model's static C_T in the reference air at rpm (Propulsion.Aero at no inflow).</summary>
        internal static double ModelCt(Propulsion p, double rpm)
        {
            double w = rpm * (2 * Math.PI / 60);
            p.Aero(w, 0, out double thrust, out _);
            double n = rpm / 60;
            return thrust / (ReferenceDensity * n * n * Diameter4);
        }

        /// <summary>The model's static torque over thrust at rpm, m.</summary>
        internal static double ModelKappa(Propulsion p, double rpm)
        {
            p.Aero(rpm * (2 * Math.PI / 60), 0, out double thrust, out double torque);
            return torque / thrust;
        }

        /// <summary>A row's C_T: its thrust (g) at its rpm in air of density rho.</summary>
        internal static double RowCt(double grams, double rpm, double rho)
        {
            double n = rpm / 60;
            return grams / 1000 * G / (rho * n * n * Diameter4);
        }

        internal static string F(double x, string f) => x.ToString(f, C);
    }
}
