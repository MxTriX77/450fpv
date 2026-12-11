using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Fpv450.App.Session;
using Fpv450.Input.Radio;
using Fpv450.Sim;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Tether;
using Fpv450.UI;

namespace Fpv450.FlightBench
{
    // w27's side finding (docs/reviews/w27-liftoff-yaw.md §7; docs/reviews/w27-tether-abrasion.md): the line parted by abrasion on
    // the slow lift-off ramp at the hunter-09 spawn, the drone still standing.
    // `--abrasion [seeds]` stands the session's drone on its legs at a held throttle for up to 30 s on open floors (dry soil, sod,
    // asphalt, wet and saturated sod) and at the hunter-09 spawn (dry, wet, saturated; and dry with the line laid clear of the
    // concrete barrier beside it), seeds a cell (8 by default), the line laid by the session's launch with its cuts on, and judges
    // the standing case: no line standing up to 30 s is cut by abrasion (a real line under its own weight needs kilometres of slide
    // to wear through: derived in the review). It prints every cut by mechanism, what wore and how deep, the line's press and its
    // slip on the ground. Since p7d-tether design 27 the spawn as laid is flown also on model 120's line (FlightSetup.
    // TetherBeforeDesign27 and its coating, GoldenFlights.Model120Coating), the known-wrong, which must cut by abrasion; and each
    // cell prints the turn the launch gave the station's bearing and the deepest overlap a shape's slot kept after the launch
    // (design 21's let-out, design 27's re-reading of its 10 mm bound).
    // `--abrasion trace [csv]` flies §3b's ramp (seed 0, dry) with the cuts on and prints every contact of the line each 0.25 s
    // and the break; with csv, every pressing contact but the ground's at every step: its press, slip, overlap and wear.
    internal static class AbrasionCase
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        const double Coating = 6.25e-5; // tether.json's fiber.coating_thickness_m

        // FiberCuts.Wear's inputs at node i's contact c, as it reads them: the slip across the line and along it (m/s), and the
        // line's own press on the member, the pull of its two tensions and its weight along the member's normal (N).
        static void Rub(CableChain ch, int i, in CableContact c, out double across, out double glide, out double own)
        {
            ref CableNode a = ref ch[i];
            Double3 v = a.Velocity - c.Velocity;
            Double3 tangent = ch[i + 1].Position - ch[i - 1].Position;
            double tl = tangent.Length();
            tangent = tl > 0 ? tangent * (1 / tl) : default;
            glide = Double3.Dot(v, tangent);
            across = (v - c.Normal * Double3.Dot(c.Normal, v) - tangent * glide).Length();
            Double3 ua = ch[i - 1].Position - a.Position, ub = ch[i + 1].Position - a.Position;
            double la = ua.Length(), lb = ub.Length();
            Double3 pull = ch.Gravity * a.Mass;
            if (la > 0) pull = pull + ua * (ch.Tension(i - 1) / la);
            if (lb > 0) pull = pull + ub * (ch.Tension(i) / lb);
            own = -Double3.Dot(c.Normal, pull);
        }

        // ---- the trace: §3b's ramp at the spawn, the cuts on ----

        public static bool Trace(string csvPath)
        {
            using StreamWriter csv = csvPath != null ? new StreamWriter(csvPath) : null;
            csv?.WriteLine("t,i,s,member,nf,own,across,glide,slid,sunk,nx,ny,nz,ta,tb,air,wear,x,y,z,fresh");
            LiftoffYawCase.Prepare();
            FcSettings file = FcSettingsStore.FromJson(LiftoffYawCase.PilotsFile);
            double hover = LiftoffYawCase.HoverMixer(file);
            Console.WriteLine($"The 1.7 kg hover's mixer throttle {hover:0.0000}; the ramp from {hover - 0.06:0.0000} after 3 s, the stick +0.5 % a second");
            FlightCore core = LiftoffYawCase.Armed(LiftoffYawCase.SpawnInputs(file, Rain.Sunny, cuts: true), LiftoffYawCase.SeedOf(0));
            double from = LiftoffYawCase.StickFor(core.Controller, hover - 0.06);
            const int Lead = 3000;
            FiberLine line = core.Tether;
            ContactModel parts = core.Contacts;
            for (int k = 0; k < 20000; k++)
            {
                double stick = k < Lead ? from * k / Lead : from + 0.005 * (k - Lead) * FlightCore.Dt;
                core.Advance(new StickSample { Throttle = stick, Arm = true });
                double t = core.State.Step * FlightCore.Dt;
                CableChain ch = line.Chain;
                if (csv != null)
                    for (int i = 1; i < ch.Count - 1; i++)
                        for (int sl = 0; sl < 2; sl++)
                        {
                            CableContact c = sl == 0 ? ch[i].Contact0 : ch[i].Contact1;
                            if (!c.Active || c.MemberKind == (byte)FiberMember.Ground || !(c.NormalForce > 0)) continue;
                            Rub(ch, i, c, out double across, out double glide, out double own);
                            Double3 x = ch[i].Position, air = i < line.LoadCount ? line.LoadAir(i) : default;
                            csv.WriteLine(string.Join(",", t.ToString("0.000", C), i.ToString(C), ch[i].Material.ToString("0.0000", C), c.Member.ToString(C),
                                c.NormalForce.ToString("0.00000", C), own.ToString("0.00000", C), across.ToString("0.000000", C), glide.ToString("0.000000", C),
                                c.Slid ? "1" : "0", c.Sunk.ToString("0.000000", C), c.Normal.X.ToString("0.000", C), c.Normal.Y.ToString("0.000", C),
                                c.Normal.Z.ToString("0.000", C), ch.Tension(i - 1).ToString("0.00000", C), ch.Tension(i).ToString("0.00000", C),
                                air.Length().ToString("0.000", C), (line.Cuts.WearAt(ch[i].Material + c.Rubbed) / Coating).ToString("0.00000", C),
                                x.X.ToString("0.0000000", C), x.Y.ToString("0.0000000", C), x.Z.ToString("0.0000000", C), c.Fresh ? "1" : "0"));
                        }
                if (k % 250 == 0 || line.BrokeThisStep)
                {
                    Double3 last = line.Trail[line.TrailCount - 1];
                    Console.WriteLine($"t {t:0.000} mixer {100 * (core.State.Fc.Throttle - 1000) / 1000:0.0} % touching {core.Trace.ContactsTouching} Fy {core.Trace.ContactForce.Y:0.0} N "
                        + $"nodes {ch.Count} exit T {line.ExitTension:0.000} N lip wear {line.LipWear:0.000} trail {line.TrailCount} (last {last.X:0.000}, {last.Y:0.000}, {last.Z:0.000}, "
                        + $"s {line.TrailMaterial(line.TrailCount - 1):0.000}) T0 {ch.Tension(0):0.000} N");
                    for (int i = 1; i < ch.Count - 1; i++)
                        for (int sl = 0; sl < 2; sl++)
                        {
                            CableContact c = sl == 0 ? ch[i].Contact0 : ch[i].Contact1;
                            if (!c.Active) continue;
                            Rub(ch, i, c, out double across, out double glide, out double own);
                            string member = ((FiberMember)c.MemberKind).ToString();
                            if (c.MemberKind == (byte)FiberMember.Part) member += ":" + parts.Shape((int)c.Member).Name;
                            else if (c.MemberKind == (byte)FiberMember.Shape) member += $" {c.Member >> 32}:{c.Member & 0xFFFFFFFF}";
                            Double3 x = ch[i].Position;
                            Console.WriteLine($"   n{i} s {ch[i].Material:0.000} {member} N {c.NormalForce:0.0000} own {own:0.0000} across {across:0.0000} glide {glide:0.0000} "
                                + $"sunk {1000 * c.Sunk:0.0} mm edge {c.Edge:0.0000} abrasive {c.Abrasive} wear {line.Cuts.WearAt(ch[i].Material + c.Rubbed) / Coating:0.0000} "
                                + $"T {ch.Tension(i - 1):0.000}/{ch.Tension(i):0.000} at {x.X:0.000}, {x.Y:0.000}, {x.Z:0.000}");
                        }
                }
                if (!line.BrokeThisStep) continue;
                FiberBreak b = line.LastBreak;
                Console.WriteLine($"BREAK {b.Mechanism} at {(FiberMember)b.Kind} {b.Member >> 32}:{b.Member & 0xFFFFFFFF} node {b.Node} s {b.Material:0.000} T {b.Tension:0.000} N "
                    + $"R {1000 * b.Radius:0.000} mm turn {b.Turn:0.000} rad stress {b.Stress / 1e9:0.000} GPa strength {b.Strength / 1e9:0.000} GPa ({b.Band}) section {b.Section}");
                return true;
            }
            return true;
        }

        // ---- the sweep: the drone standing on its legs at a held throttle ----

        // The stick brought to the held throttle (mixer, after the curve) over SpoolUp s and held to Standing s; the flight ends at a
        // cut, or Airborne s after the legs leave (a lift-off: no longer the standing case).
        const double SpoolUp = 1, Standing = 30, Airborne = 0.1;

        // The holds: the stick at zero (armed idle: no wash, the control), 30–48 % at the pilot's 1.7 kg, which lifts off the floor at
        // 48.8 % (w27-liftoff-yaw §3a), and 50 and 55 % at 3 kg, which stands to 56.5 %.
        static readonly (double mixer, double payload)[] Holds = { (0, 1.7), (0.30, 1.7), (0.40, 1.7), (0.45, 1.7), (0.48, 1.7), (0.50, 3.0), (0.55, 3.0) };

        sealed class Ground
        {
            public string Name;
            public Func<FcSettings, double, SessionInputs> Inputs;
            /// <summary>Model 120's line (design 27's known-wrong): its target is the opposite, abrasion cuts.</summary>
            public bool KnownWrong;
        }

        sealed class Outcome
        {
            public bool Lifted;
            public double CutAt = double.NaN, WornAt = double.NaN;
            public string Cut = "", Mechanism = "";
            public bool CutOnLegs;
            /// <summary>The deepest wear any pressing contact's point reached, a share of the coating, by FiberMember.</summary>
            public readonly double[] Wear = new double[16];
            public double Lip, Press, LaunchDepth, GroundSlip, GroundAir;
            /// <summary>Design 27: the launch's turn of the station's bearing, rad; the deepest overlap a shape's slot kept after the
            /// launch's first 20 steps, m.</summary>
            public double Turn, Kept;
        }

        static Ground[] Grounds()
        {
            StartPoint spawn = Array.Find(LiftoffYawCase.HunterWorld.Value.StartPoints, p => p.Name == "spawn");
            Double3 clear = ClearAnchor(spawn);
            Ground Floor(string name, string surface, Rain rain) => new Ground
            {
                Name = name,
                Inputs = (f, payload) => LiftoffYawCase.WorldInputs(f, rain, true, payload, null, x => x.World = () => SoilScenarios.Floor(surface)),
            };
            Ground Hunter(string name, Rain rain, bool laidClear, bool modelBefore = false) => new Ground
            {
                Name = name,
                KnownWrong = modelBefore,
                Inputs = (f, payload) => LiftoffYawCase.SpawnInputs(f, rain, true, payload, laidClear ? x => x.TetherLayout = new[] { clear }
                    : modelBefore ? x =>
                    {
                        x.TetherBeforeDesign27 = true;
                        x.Tether = GoldenFlights.Model120Coating(x.Tether);
                    } : null),
            };
            return new[]
            {
                Floor("floor, dry_crust (dry soil)", "dry_crust", Rain.Sunny),
                Floor("floor, meadow_sod (sod)", "meadow_sod", Rain.Sunny),
                Floor("floor, asphalt", "asphalt", Rain.Sunny),
                Floor("floor, meadow_sod wet (Rain)", "meadow_sod", Rain.Rain),
                Floor("floor, meadow_sod saturated (Severe)", "meadow_sod", Rain.SevereThunderstorm),
                Hunter("hunter-09 spawn, dry, as laid", Rain.Sunny, false),
                Hunter("hunter-09 spawn, wet (Rain), as laid", Rain.Rain, false),
                Hunter("hunter-09 spawn, saturated (Severe), as laid", Rain.SevereThunderstorm, false),
                Hunter("hunter-09 spawn, dry, laid clear of the barrier", Rain.Sunny, true),
                Hunter("hunter-09 spawn, dry, as laid, model 120's line (known-wrong)", Rain.Sunny, false, true),
            };
        }

        /// <summary>The line's anchor 3 m (launch.anchor_behind_start_m) from the spawn on the side away from the concrete barrier
        /// beside it (layout.json's nearest concrete_block): the launch's straight lay then crosses no shape.</summary>
        static Double3 ClearAnchor(StartPoint spawn)
        {
            string layout = ContactScenarios.RepositoryFile(Path.Combine("maps", FlightWorlds.HunterMap, "layout.json"));
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(layout));
            double best = double.MaxValue, bx = 0, bz = 0;
            foreach (var o in doc.RootElement.GetProperty("objects").EnumerateArray())
            {
                if (o.GetProperty("kind").GetString() != "concrete_block") continue;
                var p = o.GetProperty("position_m");
                double x = p[0].GetDouble(), z = p[2].GetDouble(), d = (x - spawn.X) * (x - spawn.X) + (z - spawn.Z) * (z - spawn.Z);
                if (d < best) { best = d; bx = x; bz = z; }
            }
            double dx = spawn.X - bx, dz = spawn.Z - bz, l = Math.Sqrt(dx * dx + dz * dz);
            return new Double3(spawn.X + 3 * dx / l, 0, spawn.Z + 3 * dz / l);
        }

        static Outcome Stand(SessionInputs inputs, ulong seed, double mixer)
        {
            var r = new Outcome();
            FlightCore core = LiftoffYawCase.Armed(inputs, seed);
            double stick = LiftoffYawCase.StickFor(core.Controller, mixer);
            FiberLine line = core.Tether;
            r.Turn = line.LaunchTurn;
            int spool = (int)(SpoolUp / FlightCore.Dt), steps = (int)(Standing / FlightCore.Dt), free = 0, airborne = (int)(Airborne / FlightCore.Dt);
            double slip = 0;
            long onGround = 0;
            for (int k = 0; k < steps; k++)
            {
                core.Advance(new StickSample { Throttle = stick * Math.Min(1.0, (double)k / spool), Arm = true });
                double t = (k + 1) * FlightCore.Dt;
                CableChain ch = line.Chain;
                for (int i = 1; i < ch.Count - 1; i++)
                    for (int sl = 0; sl < 2; sl++)
                    {
                        CableContact c = sl == 0 ? ch[i].Contact0 : ch[i].Contact1;
                        if (!c.Active) continue;
                        // The launch's overlap: how deep a shape's slot found its node in the first steps.
                        if (k < 20 && c.MemberKind == (byte)FiberMember.Shape && -c.Sunk > r.LaunchDepth) r.LaunchDepth = -c.Sunk;
                        if (k >= 20 && c.MemberKind == (byte)FiberMember.Shape && -c.Sunk > r.Kept) r.Kept = -c.Sunk;
                        if (c.MemberKind == (byte)FiberMember.Ground)
                        {
                            Double3 v = ch[i].Velocity - c.Velocity;
                            slip += (v - c.Normal * Double3.Dot(c.Normal, v)).Length();
                            onGround++;
                            if (i < line.LoadCount) r.GroundAir = Math.Max(r.GroundAir, line.LoadAir(i).Length());
                            continue;
                        }
                        if (!(c.NormalForce > 0)) continue;
                        double w = line.Cuts.WearAt(ch[i].Material + c.Rubbed) / Coating;
                        if (w > r.Wear[c.MemberKind]) r.Wear[c.MemberKind] = w;
                        if (w >= 1 && double.IsNaN(r.WornAt)) r.WornAt = t;
                        Rub(ch, i, c, out _, out _, out double own);
                        r.Press = Math.Max(r.Press, Math.Min(c.NormalForce, own));
                    }
                r.Lip = Math.Max(r.Lip, line.LipWear);
                if (line.BrokeThisStep)
                {
                    FiberBreak b = line.LastBreak;
                    r.CutAt = t;
                    r.Cut = $"{b.Mechanism} at {(FiberMember)b.Kind}";
                    r.Mechanism = b.Mechanism.ToString();
                    r.CutOnLegs = core.Trace.ContactsTouching > 0;
                    break;
                }
                if (core.Trace.ContactsTouching > 0) { free = 0; continue; }
                if (++free < airborne) continue;
                r.Lifted = true;
                break;
            }
            // The flight's wake grid worker and its helpers hold their grids until stopped: a sweep that left them running died
            // in the runtime (0x80131506) after about 700 s.
            core.Wind.Dispose();
            r.GroundSlip = onGround > 0 ? slip / onGround : 0;
            return r;
        }

        static string Pct(double x) => (100 * x).ToString("0", C);

        static double Median(List<double> xs)
        {
            if (xs.Count == 0) return double.NaN;
            xs.Sort();
            return xs[xs.Count / 2];
        }

        // The median and the most over a cell, % of the coating.
        static string Spread(Outcome[] cell, Func<Outcome, double> of)
        {
            var xs = new List<double>();
            foreach (Outcome o in cell) xs.Add(of(o));
            double med = Median(xs);
            return $"{Pct(med)} / {Pct(xs[xs.Count - 1])}";
        }

        static double Most(Outcome[] cell, Func<Outcome, double> of)
        {
            double m = 0;
            foreach (Outcome o in cell) m = Math.Max(m, of(o));
            return m;
        }

        /// <summary>`--abrasion [seeds]`: the standing case on each ground and hold, seeds a cell; false if abrasion cut a line.</summary>
        public static bool Run(int seeds)
        {
            LiftoffYawCase.Prepare();
            FcSettings file = FcSettingsStore.FromJson(LiftoffYawCase.PilotsFile);
            Ground[] grounds = Grounds();
            var runs = new Outcome[grounds.Length, Holds.Length, seeds];
            // Four threads left to the machine (other jobs).
            var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 4) };
            Parallel.For(0, runs.Length, options, i =>
            {
                int g = i / (Holds.Length * seeds), h = i / seeds % Holds.Length, n = i % seeds;
                runs[g, h, n] = Stand(grounds[g].Inputs(file, Holds[h].payload), 0x450FUL + (ulong)n, Holds[h].mixer);
            });

            Console.WriteLine($"## The drone standing on its legs, the throttle held (mixer, after the curve; reached in {SpoolUp:0} s), up to {Standing:0} s; "
                + $"Calm, the rain's soil without its wind; seeds 0x450F + 0..{seeds - 1}");
            Console.WriteLine("Cuts: by 10 / 20 / 30 s, of the seeds that stood (a lift-off ends the flight), and by mechanism (off the legs: none touching at the cut, a hop "
                + "before the lift-off's 0.1 s). Worn through: the median time a pressing point wore through its coating. "
                + "Wear: the deepest point's wear, % of the coating, median / most, on a world shape (Shape), a drone part (Part), a drawn element (twig, stem, straw) and the hole's "
                + "edge (Lip); the ground and a layer never wear the line (FiberCuts.Wear). Press: the most own press of the line on a wearing member, N. Launch: how deep the "
                + "launch laid the line inside a shape, mm, and the turn it gave the station's bearing from behind the start, ° (design 27). Kept: the deepest overlap a shape's slot "
                + "kept after the launch's first 20 steps, mm (design 21's let-out). Ground: the mean slip of the line's nodes on the ground, mm/s, and the most air at them, m/s.");
            Console.WriteLine("| Ground | Mixer % / cargo kg | Lifted off | Cuts by 10 / 20 / 30 s | Cuts by mechanism | First cut, s | Worn through, s | Wear: Shape | Part | element | Lip | Press, N | Launch, mm; ° | Kept, mm | Ground: slip, mm/s; air, m/s |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var verdicts = new List<string>();
            bool ok = true;
            for (int g = 0; g < grounds.Length; g++)
            {
                int abrasion = 0, stood = 0;
                var others = new SortedDictionary<string, int>();
                for (int h = 0; h < Holds.Length; h++)
                {
                    var cell = new Outcome[seeds];
                    for (int n = 0; n < seeds; n++) cell[n] = runs[g, h, n];
                    int lifted = 0, c10 = 0, c20 = 0, c30 = 0;
                    var worn = new List<double>();
                    var by = new SortedDictionary<string, (int all, int off)>();
                    double first = double.NaN, slip = 0;
                    foreach (Outcome o in cell)
                    {
                        if (o.Lifted) lifted++;
                        if (!double.IsNaN(o.WornAt)) worn.Add(o.WornAt);
                        slip += o.GroundSlip / seeds;
                        if (double.IsNaN(o.CutAt)) continue;
                        if (o.CutAt <= 10) c10++;
                        if (o.CutAt <= 20) c20++;
                        c30++;
                        if (!(o.CutAt >= first)) first = o.CutAt;
                        by.TryGetValue(o.Cut, out var n);
                        by[o.Cut] = (n.all + 1, n.off + (o.CutOnLegs ? 0 : 1));
                        if (o.Mechanism == "Abrasion") abrasion++;
                        else
                        {
                            others.TryGetValue(o.Cut, out int m);
                            others[o.Cut] = m + 1;
                        }
                    }
                    stood += seeds - lifted;
                    var mechanisms = new List<string>();
                    foreach (var kv in by) mechanisms.Add($"{kv.Key} {kv.Value.all}" + (kv.Value.off > 0 ? $" ({kv.Value.off} off the legs)" : ""));
                    Console.WriteLine($"| {grounds[g].Name} | {Pct(Holds[h].mixer)} / {Holds[h].payload:0.0} | {lifted}/{seeds} | {c10} / {c20} / {c30} of {seeds - lifted} | "
                        + $"{(mechanisms.Count == 0 ? "-" : string.Join("; ", mechanisms))} | {(double.IsNaN(first) ? "-" : first.ToString("0.0", C))} | "
                        + $"{(worn.Count == 0 ? "-" : $"{Median(worn):0.0} ({worn.Count}/{seeds})")} | {Spread(cell, o => o.Wear[(int)FiberMember.Shape])} | "
                        + $"{Spread(cell, o => o.Wear[(int)FiberMember.Part])} | "
                        + $"{Spread(cell, o => Math.Max(o.Wear[(int)FiberMember.Twig], Math.Max(o.Wear[(int)FiberMember.Stem], o.Wear[(int)FiberMember.Straw])))} | "
                        + $"{Spread(cell, o => o.Lip)} | {Most(cell, o => o.Press):0.000} | {1000 * Most(cell, o => o.LaunchDepth):0.0}; {cell[0].Turn * 180 / Math.PI:0} | "
                        + $"{1000 * Most(cell, o => o.Kept):0.0} | {1000 * slip:0.0}; {Most(cell, o => o.GroundAir):0.0} |");
                }
                // The standing case's target is abrasion's: a line under its own weight on the ground, or resting on a shape at its
                // own press, keeps its coating for hours (the review's §3.4). Other cuts are printed, not judged here.
                // The known-wrong (model 120's line at the spawn as laid) must fail that target: it cuts by abrasion.
                bool pass = grounds[g].KnownWrong ? abrasion > 0 : abrasion == 0;
                ok &= pass;
                var rest = new List<string>();
                foreach (var kv in others) rest.Add($"{kv.Key} {kv.Value}");
                verdicts.Add($"{(pass ? "PASS" : "FAIL")} [{(grounds[g].KnownWrong ? "known-wrong" : "standing")}] {grounds[g].Name}: {abrasion} of {stood} standing flights "
                    + $"cut by abrasion within {Standing:0} s (target: {(grounds[g].KnownWrong ? "some" : "none")}); other cuts: {(rest.Count == 0 ? "none" : string.Join(", ", rest))}");
            }
            Console.WriteLine();
            foreach (string v in verdicts) Console.WriteLine(v);
            return ok;
        }
    }
}
