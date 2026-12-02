using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // Architecture audit S6: the sim stays one assembly, and its runtime folders are layers this test fixes. A folder may
    // name a type of another folder only where the tables below allow it. The scan reads the sources with comments and
    // literals removed (StepPurityTests' stripper). A top-level type belongs to the folder its file sits in, whatever its
    // namespace, so a file moved with its namespace kept (Data/DetJson.cs, still Fpv450.Sim.Flight) counts where it lives.
    public sealed class LayeringTests
    {
        // The base: every other folder may use it, and it uses no other folder.
        static readonly string[] Base = { "Math", "Data" };

        // Which folder may use which, besides the base. World answers the queries and knows no flight. Wind, Contact,
        // Tether and Flight are one layer and use each other. The flight controller sees only what Flight hands it (the
        // motors' corners, the events), never the world, the air, the contacts or the fiber. Log composes them all.
        // A new edge is a design change: add it here, reviewed by the physics engineer.
        static readonly Dictionary<string, string[]> MayUse = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["World"] = new string[0],
            ["Control"] = new[] { "Flight" },
            ["Wind"] = new[] { "World", "Flight", "Contact", "Tether" },
            ["Contact"] = new[] { "World", "Flight", "Tether", "Wind" },
            ["Tether"] = new[] { "World", "Flight", "Contact", "Wind" },
            ["Flight"] = new[] { "World", "Contact", "Tether", "Wind", "Control" },
            ["Log"] = new[] { "World", "Flight", "Contact", "Tether", "Wind", "Control" },
        };

        // Folder, type of a folder it may not use, and why it still does. An entry the scan no longer meets fails the
        // test, so the list only shrinks.
        static readonly string[,] Exceptions =
        {
            { "Wind", "NamedValue", "Rain.Named lists the rain preset for the log header as Log's NamedValue, until NamedValue leaves Log/ (audit S6)" },
        };

        [Test]
        public void EachFolderUsesOnlyWhatItsLayerAllows()
        {
            string runtime = RuntimeDirectory();
            var unplaced = new List<string>();
            foreach (string dir in Directory.GetDirectories(runtime))
            {
                string folder = Path.GetFileName(dir);
                if (Array.IndexOf(Base, folder) < 0 && !MayUse.ContainsKey(folder)) unplaced.Add(folder);
            }
            unplaced.Sort(StringComparer.Ordinal);
            Assert.That(unplaced, Is.Empty, "runtime folders the layering does not place (add them to Base or MayUse)");
            var gone = new List<string>(Base);
            gone.AddRange(MayUse.Keys);
            gone.RemoveAll(folder => Directory.Exists(Path.Combine(runtime, folder)));
            Assert.That(gone, Is.Empty, "folders the layering places that no longer exist (remove them)");

            var files = new List<KeyValuePair<string, string>>();
            foreach (string path in Directory.GetFiles(runtime, "*.cs", SearchOption.AllDirectories))
                files.Add(new KeyValuePair<string, string>(path.Substring(runtime.Length + 1).Replace('\\', '/'), File.ReadAllText(path)));
            files.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

            var problems = new List<string>();
            List<Use> uses = Uses(files, problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            Assert.That(uses.Count, Is.GreaterThanOrEqualTo(100), "the scan must see the folders' uses of each other");

            var met = new bool[Exceptions.GetLength(0)];
            List<string> violations = Violations(uses, met);
            Assert.That(violations, Is.Empty, "uses the layering does not allow (see MayUse):\n  " + string.Join("\n  ", violations));

            var stale = new List<string>();
            for (int i = 0; i < met.Length; i++)
                if (!met[i]) stale.Add(Exceptions[i, 0] + " → " + Exceptions[i, 1]);
            Assert.That(stale, Is.Empty, "exceptions the scan no longer meets (remove them):\n  " + string.Join("\n  ", stale));
        }

        // The scan's own check: a known-wrong use is caught however it is spelled; the same name in a comment, a string,
        // a member access or a file that cannot see the type is no use; a file moved with its namespace kept counts by
        // its folder.
        [Test]
        public void TheScanCatchesAKnownWrongUse()
        {
            var files = new List<KeyValuePair<string, string>>
            {
                Source("Flight/Spec.cs", "namespace Fpv450.Sim.Flight { public sealed class Spec { public sealed class Row { } } }"),
                Source("Data/Reader.cs", "namespace Fpv450.Sim.Flight { public sealed class Reader { } }"),
                Source("World/Clean.cs", "namespace Fpv450.Sim.World {\n// a Spec in a comment\nclass Clean { string s = \"Spec\"; double Spec; }\n}"),
                Source("World/Moved.cs", "using Fpv450.Sim.Flight;\nnamespace Fpv450.Sim.World {\nclass Moved { Reader r; double M(Moved a) => a.Spec; }\n}"),
                Source("World/Wrong.cs", "using Fpv450.Sim.Flight;\nnamespace Fpv450.Sim.World {\nclass Wrong { Spec s; }\n}"),
                Source("World/Full.cs", "namespace Fpv450.Sim.World {\nclass Full { Fpv450.Sim.Flight.Spec s; }\n}"),
                Source("World/Short.cs", "namespace Fpv450.Sim.World {\nclass Short { Flight.Spec.Row r; }\n}"),
            };
            var problems = new List<string>();
            List<Use> uses = Uses(files, problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            Assert.That(uses.Exists(u => u.Path == "World/Moved.cs" && u.To == "Data" && u.Type == "Reader"), Is.True,
                "a moved file's type belongs to its folder");

            List<string> violations = Violations(uses, new bool[Exceptions.GetLength(0)]);
            Assert.That(violations.Count, Is.EqualTo(3), string.Join("\n", violations));
            Assert.That(violations[0], Does.StartWith("World/Wrong.cs:3 World uses Flight's Spec"));
            Assert.That(violations[1], Does.StartWith("World/Full.cs:2 World uses Flight's Spec"));
            Assert.That(violations[2], Does.StartWith("World/Short.cs:2 World uses Flight's Spec"));
        }

        sealed class Use
        {
            public string Path, From, To, Type;
            public int Line;
        }

        sealed class Declaration
        {
            public string Folder, Namespace;
        }

        // A file's namespace and imports, its top-level type declarations (with brace depth 1: inside the namespace,
        // outside any type) and identifiers.
        static readonly Regex NamespaceLine = new Regex(@"\bnamespace\s+([\w.]+)", RegexOptions.CultureInvariant);
        static readonly Regex UsingLine = new Regex(@"\busing\s+([\w.]+)\s*;", RegexOptions.CultureInvariant);
        static readonly Regex BraceOrDeclaration = new Regex(
            @"[{}]|\b(?:class|struct|interface|enum|record)\s+([A-Za-z_]\w*)|\bdelegate\s+[\w.<>\[\],?\s]+?\s([A-Za-z_]\w*)\s*[<(]",
            RegexOptions.CultureInvariant);
        static readonly Regex Identifier = new Regex(@"\b[A-Za-z_]\w*", RegexOptions.CultureInvariant);

        // Every use of a top-level type of another folder that the file can see, once per file, type and folder. A
        // nested type needs its outer type's name outside its folder, so the outer type stands for it.
        static List<Use> Uses(List<KeyValuePair<string, string>> files, List<string> problems)
        {
            var folders = new string[files.Count];
            var namespaces = new string[files.Count];
            var codes = new string[files.Count];
            var imports = new List<string>[files.Count];
            var declared = new Dictionary<string, List<Declaration>>(StringComparer.Ordinal);
            for (int f = 0; f < files.Count; f++)
            {
                string path = files[f].Key;
                int slash = path.IndexOf('/');
                if (slash < 0) problems.Add(path + " sits outside the runtime folders");
                folders[f] = slash < 0 ? "" : path.Substring(0, slash);
                codes[f] = StepPurityTests.StripCommentsAndLiterals(files[f].Value);
                Match ns = NamespaceLine.Match(codes[f]);
                namespaces[f] = ns.Success ? ns.Groups[1].Value : "";
                imports[f] = new List<string>();
                foreach (Match u in UsingLine.Matches(codes[f])) imports[f].Add(u.Groups[1].Value);

                int depth = 0;
                foreach (Match m in BraceOrDeclaration.Matches(codes[f]))
                {
                    if (m.Value == "{") { depth++; continue; }
                    if (m.Value == "}") { depth--; continue; }
                    if (depth != 1) continue;
                    string name = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    if (!declared.TryGetValue(name, out List<Declaration> list)) declared[name] = list = new List<Declaration>();
                    Declaration same = list.Find(d => d.Namespace == namespaces[f]);
                    if (same == null) list.Add(new Declaration { Folder = folders[f], Namespace = namespaces[f] });
                    else if (same.Folder != folders[f])
                        problems.Add(namespaces[f] + "." + name + " is declared in " + same.Folder + "/ and " + folders[f] + "/ (a partial type spans folders)");
                }
            }

            var uses = new List<Use>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int f = 0; f < files.Count; f++)
            {
                string[] lines = codes[f].Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in Identifier.Matches(lines[i]))
                    {
                        if (!declared.TryGetValue(m.Value, out List<Declaration> list)) continue;
                        if (list.Exists(d => d.Folder == folders[f])) continue; // the folder's own type
                        string before = lines[i].Substring(0, m.Index).TrimEnd();
                        foreach (Declaration d in list)
                        {
                            bool sees = before.EndsWith(".", StringComparison.Ordinal)
                                ? Qualified(before, d.Namespace) // a member access unless the namespace names the type
                                : namespaces[f] == d.Namespace || namespaces[f].StartsWith(d.Namespace + ".", StringComparison.Ordinal)
                                  || imports[f].Contains(d.Namespace);
                            if (!sees || !seen.Add(files[f].Key + "|" + m.Value + "|" + d.Folder)) continue;
                            uses.Add(new Use { Path = files[f].Key, Line = i + 1, From = folders[f], To = d.Folder, Type = m.Value });
                        }
                    }
                }
            }
            return uses;
        }

        // "Fpv450.Sim.Flight.Spec", or "Flight.Spec" from inside Fpv450.Sim.
        static bool Qualified(string before, string ns)
        {
            if (ns.Length == 0) return false;
            if (before.EndsWith(ns + ".", StringComparison.Ordinal)) return true;
            string last = ns.Substring(ns.LastIndexOf('.') + 1) + ".";
            if (!before.EndsWith(last, StringComparison.Ordinal)) return false;
            int at = before.Length - last.Length - 1;
            return at < 0 || !(char.IsLetterOrDigit(before[at]) || before[at] == '_' || before[at] == '.');
        }

        static List<string> Violations(List<Use> uses, bool[] met)
        {
            var violations = new List<string>();
            foreach (Use u in uses)
            {
                bool fromBase = Array.IndexOf(Base, u.From) >= 0;
                if (!fromBase && (Array.IndexOf(Base, u.To) >= 0 || Array.IndexOf(MayUse[u.From], u.To) >= 0)) continue;
                int e = 0;
                while (e < met.Length && !(Exceptions[e, 0] == u.From && Exceptions[e, 1] == u.Type)) e++;
                if (e < met.Length) { met[e] = true; continue; }
                string allowed = fromBase ? "nothing" : string.Join(", ", Base) + (MayUse[u.From].Length > 0 ? ", " + string.Join(", ", MayUse[u.From]) : "");
                violations.Add(u.Path + ":" + u.Line + " " + u.From + " uses " + u.To + "'s " + u.Type + "; " + u.From + " may use " + allowed);
            }
            return violations;
        }

        static KeyValuePair<string, string> Source(string path, string code) => new KeyValuePair<string, string>(path, code);

        // The package's Runtime folder, as StepPurityTests finds it.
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
