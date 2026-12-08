using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // flight-dynamics: "Nothing outside the state enters a step" (PHB-01). The suite scans the step's code paths,
    // the sim package's runtime folders the flight thread runs, with comments and literals removed.
    public sealed class StepPurityTests
    {
        // The step's folders. World/ holds the queries a step asks (r0-safety-net 2.6).
        static readonly string[] StepFolders = { "Flight", "Control", "Contact", "Wind", "Tether", "Log", "Math", "Data", "World" };

        sealed class Rule
        {
            public readonly string Id;
            public readonly Regex Pattern;

            public Rule(string id, string pattern)
            {
                Id = id;
                Pattern = new Regex(pattern, RegexOptions.CultureInvariant);
            }
        }

        static readonly Rule[] Rules =
        {
            new Rule("wall-clock", @"\b(DateTime|DateTimeOffset|Stopwatch|TimeProvider|TickCount64|TickCount)\b|QueryPerformance"),
            new Rule("host-clock", @"\bIHostClock\b|\bNowUs\s*\("),
            new Rule("thread-id", @"\b(ManagedThreadId|CurrentManagedThreadId|CurrentThread|GetCurrentThreadId|ThreadStatic|ThreadLocal|AsyncLocal)\b"),
            new Rule("default-hash-code", @"\b(GetHashCode|HashCode)\b"),
            new Rule("unordered-collection", @"\b(Dictionary|HashSet|Hashtable|ConcurrentDictionary|ConcurrentBag|ConcurrentQueue|ConcurrentStack|ConditionalWeakTable|ToLookup|GroupBy|AsParallel)\b|\bParallel\."),
            // The determinism rules of DetMath.cs, which a step must keep as well.
            new Rule("system-math", @"\bMath\.|\bMathF\b|\bFusedMultiplyAdd\b|System\.Numerics|System\.Runtime\.Intrinsics"),
            // Unity's Mono evaluates float expressions in double precision and CoreCLR does not (p4-feed measured the
            // drift), so the step stays in double.
            new Rule("single-precision", @"\b(float|Single)\b"),
            new Rule("other-randomness", @"\bnew\s+(System\.)?Random\s*\(|\bSystem\.Random\b|\bGuid\.NewGuid\b"),
            new Rule("process-environment", @"\bEnvironment\."),
            new Rule("linq", @"\busing\s+System\.Linq\b"),
        };

        // The only files allowed a rule, and why.
        static readonly string[,] Allowed =
        {
            { "Flight/HostClock.cs", "wall-clock", "it is the host clock: Stopwatch as µs" },
            { "Flight/HostClock.cs", "host-clock", "it defines the clock" },
            { "Flight/FlightScheduler.cs", "host-clock", "only the scheduler reads the clock, never a step" },
            { "Flight/StepTimes.cs", "wall-clock", "the phase timer's marks: how long a phase took, never what it computed" },
            { "Math/DetMath.cs", "system-math", "System.Math is called only inside DetMath" },
            { "Log/LogStore.cs", "process-environment", "the logs' folder under the user's profile (LOG-05), found at a flight's start, never by a step" },
            { "Flight/HostState.cs", "process-environment", "the host block's LOG-05 guard (the machine's and user's names, never logged) and the logical processors, read when the header is made and the log closes, never by a step" },
            { "Wind/WindBatch.cs", "wall-clock", "the wind worker's 3 ms spin before it sleeps: when the worker sleeps, never what a point's wind is" },
            // The world's folder (r0-safety-net 2.6).
            { "World/FloorWorld.cs", "unordered-collection", "a HashSet refuses a material named twice as the floor is made; never walked, never read by a query" },
            { "World/MapWorld.cs", "thread-id", "the thread's id picks the region cache a query tries first (Take): any cache, or none, tests the same items and inserts them in canonical order, so the same bits" },
            { "World/MapWorld.cs", "process-environment", "the thread's id (Take) and the processor count that sizes the region caches (RegionCache.PerWorld): which cache and how many, never what a query returns; too few only walk the grid (RegionsShort)" },
            { "World/MapWorld.cs", "system-math", "an integer Math.Max: how many region caches the world makes, never what a query returns" },
            { "World/MapWorldLoad.cs", "unordered-collection", "the loader's lookups by name (vendor variants, material ids, metadata by path), done before any query; its one walk, the metadata's paths, is sorted ordinally before the world's hash" },
            { "World/MapWorldMicro.cs", "system-math", "at load only: Math.Floor checks a file's index is whole (exact: the file loads or is refused), and an integer Math.Max sizes the micro detail's scratch marks" },
            { "World/MapWorldSnags.cs", "unordered-collection", "the loader's material ids by name, looked up as a snag record is parsed at load" },
            { "World/MapWorldSnags.cs", "system-math", "an integer Math.Max at load: the snags' scratch marks' words, never what a query returns" },
            { "World/WakeGrid.cs", "unordered-collection", "Parallel.For spreads the first grid's rows over the cores before the flight: each cell from the obstacles and the direction alone, with its thread's own scratch, so the one-thread rebuild's bits" },
            { "World/WakeGridWorker.cs", "wall-clock", "the last rebuild's time (LastBuildSeconds) for the benches: how long it took, never what it built" },
            { "World/WakeGridWorker.cs", "process-environment", "the processor count sizes the rebuild's helpers (DefaultHelpers): rows on more threads, the same bits whatever the helpers; in the log only in the host block" },
            { "World/WakeGridWorker.cs", "system-math", "an integer Math.Min caps the helpers (DefaultHelpers): how many threads rebuild, never what" },
        };

        [Test]
        public void NothingOutsideTheStateEntersAStep()
        {
            string runtime = RuntimeDirectory();
            var violations = new List<string>();
            var used = new bool[Allowed.GetLength(0)];
            int files = 0;
            foreach (string folder in StepFolders)
            {
                string dir = Path.Combine(runtime, folder);
                if (!Directory.Exists(dir))
                {
                    // A folder renamed or gone would leave the step's code unscanned (r0-safety-net 2.6).
                    violations.Add(folder + "/ is a step folder that does not exist: fix or remove it in StepFolders");
                    continue;
                }
                string[] paths = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
                Array.Sort(paths, StringComparer.Ordinal);
                foreach (string path in paths)
                {
                    files++;
                    string relative = path.Substring(runtime.Length + 1).Replace('\\', '/');
                    foreach (string v in Scan(relative, File.ReadAllText(path), used))
                        violations.Add(v);
                }
            }
            // A row whose file no longer trips its rule is stale: it would let the rule back into that file unseen
            // (r0-safety-net 2.6).
            for (int i = 0; i < used.Length; i++)
                if (!used[i])
                    violations.Add(Allowed[i, 0] + " [" + Allowed[i, 1] + "] is allowed, but the file no longer trips the rule: remove the row");
            Assert.That(files, Is.GreaterThanOrEqualTo(10), "the scan must see the flight core's files");
            Assert.That(violations, Is.Empty, string.Join("\n", violations));
        }

        // The scan's own check: each rule catches a known-wrong line and ignores the same words in comments and strings.
        [TestCase("wall-clock", "var t = DateTime.UtcNow;")]
        [TestCase("wall-clock", "long t = Stopwatch.GetTimestamp();")]
        [TestCase("wall-clock", "int t = Environment.TickCount;")]
        [TestCase("host-clock", "long now = clock.NowUs();")]
        [TestCase("thread-id", "int id = Thread.CurrentThread.ManagedThreadId;")]
        [TestCase("thread-id", "[ThreadStatic] static double scratch;")]
        [TestCase("default-hash-code", "int h = part.GetHashCode();")]
        [TestCase("unordered-collection", "var hooks = new Dictionary<long, Hook>();")]
        [TestCase("unordered-collection", "foreach (var id in new HashSet<long>()) { }")]
        [TestCase("system-math", "double s = Math.Sin(a);")]
        [TestCase("system-math", "double capstan = Math.Exp(mu * theta);")]
        [TestCase("system-math", "double n = System.Math.Log(rate);")]
        [TestCase("system-math", "double wrap = Math.Atan2(cross, dot);")]
        [TestCase("system-math", "using System.Numerics;")]
        [TestCase("single-precision", "float k = 0.5f;")]
        [TestCase("other-randomness", "var r = new Random(1);")]
        [TestCase("process-environment", "int n = Environment.ProcessorCount;")]
        [TestCase("linq", "using System.Linq;")]
        public void TheScanCatchesAKnownWrongLine(string rule, string line)
        {
            string code = "namespace X {\n// " + line + "\n/* " + line + " */\nclass C { string s = \"" + line.Replace("\"", "") + "\"; }\n}\n";
            Assert.That(Scan("Flight/Clean.cs", code), Is.Empty, "comments and strings are not code");
            List<string> found = Scan("Flight/Wrong.cs", "class C {\n" + line + "\n}\n");
            Assert.That(found.Exists(v => v.Contains("[" + rule + "]")), Is.True, rule + " missed: " + string.Join("; ", found));
        }

        // DetMath is the one file allowed System.Math, and inside it only the members IEEE 754 rounds correctly, so they
        // give the same bits on every runtime: Sqrt, Abs, and Round, Floor and Ceiling to an integer (exact, so DetMath passes
        // them through: r0-safety-net 2.6; DetMathTests pins their edges). Its Cbrt, SinCos, Exp, Log and Atan2 are built from
        // them and + − × ÷ (p7c-wind 1.4, p7d-tether 1.1); a transcendental call slipped in here would pass the step scan.
        static readonly string[] ExactRuntimeMembers = { "Sqrt", "Abs", "Round", "Floor", "Ceiling" };

        [Test]
        public void DetMathCallsOnlyTheRuntimesCorrectlyRoundedMembers()
        {
            string path = Path.Combine(RuntimeDirectory(), "Math", "DetMath.cs");
            List<string> found = RuntimeMathCalls("Math/DetMath.cs", File.ReadAllText(path));
            Assert.That(found, Is.Empty, string.Join("\n", found));

            // The check's own check: both spellings caught, the exact members and comments let through.
            string wrong = "class C {\n// Math.Exp(x) in a comment\ndouble a = System.Math.Exp(x);\ndouble b = Math.Atan2(y, x);\ndouble c = Math.Sqrt(x);\n}\n";
            List<string> caught = RuntimeMathCalls("Math/DetMath.cs", wrong);
            Assert.That(caught.Count, Is.EqualTo(2), string.Join("\n", caught));
            Assert.That(caught[0], Does.Contain("System.Math.Exp"));
            Assert.That(caught[1], Does.Contain("System.Math.Atan2"));
        }

        static List<string> RuntimeMathCalls(string relative, string source)
        {
            var found = new List<string>();
            var call = new Regex(@"\bMath\.(\w+)", RegexOptions.CultureInvariant);
            string[] lines = StripCommentsAndLiterals(source).Split('\n');
            for (int i = 0; i < lines.Length; i++)
                foreach (Match m in call.Matches(lines[i]))
                    if (Array.IndexOf(ExactRuntimeMembers, m.Groups[1].Value) < 0)
                        found.Add(relative + ":" + (i + 1) + " System.Math." + m.Groups[1].Value
                            + " is not correctly rounded: build it in DetMath from + − × ÷ √");
            return found;
        }

        // The lines that trip a rule the file has no row for; each row the file does trip is marked in used.
        static List<string> Scan(string relative, string source, bool[] used = null)
        {
            var found = new List<string>();
            string[] lines = StripCommentsAndLiterals(source).Split('\n');
            foreach (Rule rule in Rules)
            {
                int row = AllowedRow(relative, rule.Id);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!rule.Pattern.IsMatch(lines[i])) continue;
                    if (row < 0) found.Add(relative + ":" + (i + 1) + " [" + rule.Id + "] " + lines[i].Trim());
                    else if (used != null) used[row] = true;
                }
            }
            return found;
        }

        // The row that allows the file the rule, or −1.
        static int AllowedRow(string relative, string rule)
        {
            for (int i = 0; i < Allowed.GetLength(0); i++)
                if (Allowed[i, 0] == relative && Allowed[i, 1] == rule)
                    return i;
            return -1;
        }

        // Comments become nothing and string or character literals become empty ones; line breaks stay, so line
        // numbers hold.
        internal static string StripCommentsAndLiterals(string s)
        {
            var b = new StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                char next = i + 1 < s.Length ? s[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                }
                else if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i < s.Length && !(s[i] == '*' && i + 1 < s.Length && s[i + 1] == '/'))
                    {
                        if (s[i] == '\n') b.Append('\n');
                        i++;
                    }
                    i += 2;
                }
                else if (c == '@' && next == '"')
                {
                    i += 2;
                    while (i < s.Length && !(s[i] == '"' && !(i + 1 < s.Length && s[i + 1] == '"')))
                    {
                        if (s[i] == '"') i++;
                        else if (s[i] == '\n') b.Append('\n');
                        i++;
                    }
                    i++;
                    b.Append("\"\"");
                }
                else if (c == '"' || c == '\'')
                {
                    i++;
                    while (i < s.Length && s[i] != c && s[i] != '\n')
                        i += s[i] == '\\' ? 2 : 1;
                    i++;
                    b.Append(c).Append(c);
                }
                else
                {
                    b.Append(c);
                    i++;
                }
            }
            return b.ToString();
        }

        // The package's Runtime folder, found from this file's own path (the .NET tools compile it in place, and
        // Unity's editor runs from the project folder).
        static string RuntimeDirectory([CallerFilePath] string here = "")
        {
            var candidates = new List<string>();
            if (!string.IsNullOrEmpty(here))
                candidates.Add(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(here)) ?? "", "..", "Runtime"));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "Packages", "com.fpv450.sim", "Runtime"));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "unity", "Packages", "com.fpv450.sim", "Runtime"));
            foreach (string c in candidates)
                if (Directory.Exists(c))
                    return Path.GetFullPath(c).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            Assert.Fail("the sim package's Runtime folder was not found from " + here);
            return null;
        }
    }
}
