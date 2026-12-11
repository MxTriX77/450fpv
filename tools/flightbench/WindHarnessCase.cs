using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Tests;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;

namespace Fpv450.FlightBench
{
    // K§8.5's acceptance harness (p7c-wind 1.2), headless: the simulated pilot and its variants fly the test flight on
    // N seeds, in parallel, and each run's camera log is written in track_attitude.py's columns, the input wind_stats.py
    // reads, with a manifest of the runs and their belt segments; optionally the seeds' T0c wind histories. Its own
    // check: flown at the cruise clip P's pitch settles at (p7c-wind 1.6), the nominal pilot's lean per m/s of crosswind
    // reproduces p6-flight-core 1.5's scenario's there (within 15 %, 20 % with the belt) and its airspeed is the cruise's;
    // without drag (a known-wrong model) it must fail. T0, the lean that grades it, is wind_stats.py's. p7c-wind 1.5: the
    // belt is a wooded strip's canopy flow (CanopyFlow, belt-geometry-p.md), flown at 0.5–1.0 H, and `--wrong
    // steady|nodrag|noiseless|nowake` (D-060: the pilot without its stick noise; p7b-airframe 1.3d: the airframe without the
    // rotors' wakes) and `--belt off` fly the known-wrong families that tools/wind/grade_levels.py grades every target on.
    // `--map <id>` (p7c-wind, the map's wind) flies the course along the map's tree belt over its crowns in the map's own
    // wind (WindHarness.FlyMap), and `--wrong nomap` the same course without the map's obstacles (WindSetup.Of).
    // The human pilot and its variants (WindHarness.HumanPilots, p7c-wind design 13) are the harness's default (D-109);
    // `--pilot k85` flies K§8.5's pilot and its variants in their place, a variant. `--wrong noiseless` is the pilot without
    // its remnant, the human's the known-wrong. Each run prints its pilot's remnant share.
    internal static class WindHarnessCase
    {
        const string Usage = "usage: flightbench --wind-harness calm|windy|severe [--seeds N] [--first-seed S] [--out DIR] [--pilots nominal|all] [--belt on|off] [--wrong steady|nodrag|noiseless|nowake] [--hull off|on|potential] [--pilot human|k85] [--field height|one-scale|gaussian] [--history N] [--map <id> [--wrong nomap]]";

        public static int Run(string[] args)
        {
            if (args.Length < 2 || !Enum.TryParse(args[1], true, out WindLevel level) || level == WindLevel.Still || level == WindLevel.Steady)
                return Fail(Usage);
            int seeds = 5, history = 0, first = 1;
            string output = null, mapId = null;
            bool all = true, belt = true, steady = false, drag = true, remnant = true, interference = true, nomap = false;
            string hull = "off";
            bool human = true; // D-109: the human pilot is the harness's default
            bool oneScale = false; // p7c-wind design 16: the field's scales by height; one-scale flies model 98's field (its known-wrong)
            bool gaussian = false; // w27-gusts design 2: the intermittent field; gaussian flies model 117's turbulence (its known-wrong)
            for (int i = 2; i < args.Length; i++)
            {
                string value = i + 1 < args.Length ? args[i + 1] : null;
                switch (args[i])
                {
                    case "--seeds" when int.TryParse(value, out seeds) && seeds >= 1: i++; break;
                    case "--first-seed" when int.TryParse(value, out first) && first >= 1: i++; break; // another seed set (QA's S2)
                    case "--history" when int.TryParse(value, out history) && history >= 0: i++; break;
                    case "--out" when value != null: output = value; i++; break;
                    case "--pilots" when value == "nominal" || value == "all": all = value == "all"; i++; break;
                    case "--belt" when value == "on" || value == "off": belt = value == "on"; i++; break;
                    case "--wrong" when value == "steady" || value == "nodrag" || value == "noiseless" || value == "nowake":
                        steady = value == "steady"; drag = value != "nodrag"; remnant = value != "noiseless"; interference = value != "nowake"; i++; break;
                    case "--wrong" when value == "nomap": nomap = true; i++; break;
                    case "--map" when value != null: mapId = value; i++; break;
                    // p7c-wind design 12: the hull's measured moment, off in every flight (D-107); on, or its known-wrong potential couple.
                    case "--hull" when value == "off" || value == "on" || value == "potential": hull = value; i++; break;
                    // p7c-wind design 13, D-109: the human pilot (the default) or K§8.5's pilot, each with its variants.
                    case "--pilot" when value == "k85" || value == "human": human = value == "human"; i++; break;
                    case "--field" when value == "height" || value == "one-scale" || value == "gaussian":
                        oneScale = value == "one-scale"; gaussian = value == "gaussian"; i++; break;
                    default: return Fail(Usage);
                }
            }

            DroneSpec spec = PoweredFlightCase.Drone();
            spec.Aero.HullOn = hull != "off";
            spec.Aero.HullPotential = hull == "potential";
            WindHarness.Pilot[] family = human ? WindHarness.HumanPilots : WindHarness.Pilots;
            WindHarness.Pilot[] pilots = all ? family : new[] { family[0] };
            if (nomap && mapId == null) return Fail(Usage);
            if (mapId != null && (oneScale || gaussian)) return Fail(Usage);
            if (mapId != null) return RunMap(spec, level, seeds, first, pilots, mapId, nomap, drag, remnant, output, human);
            Console.WriteLine($"flightbench: the wind harness (p7c-wind 1.2, K§8.5): {level}, the {WindPreset.Model} wind"
                + (drag ? "" : ", the known-wrong airframe without drag") + (remnant ? "" : ", the known-wrong noiseless pilot") + (interference ? "" : ", the known-wrong airframe without the rotors in each other's wake") + (steady ? ", the known-wrong fixed vector (no turbulence, direction changes or wakes)" : belt ? $" with its wooded strip (H {WindHarness.StripHeight:F1} m, {WindHarness.StripWidthHeights:F1} H wide, λ {WindHarness.StripAreaIndex:F2}, the wind along it)" : " without the strip")
                + (hull == "on" ? ", the hull's measured moment on" : hull == "potential" ? ", the known-wrong hull's potential couple" : "")
                + (human ? ", the human pilot (design 13)" : ", K§8.5's pilot")
                + (oneScale ? ", the known-wrong one-scale field (model 98's, design 16)" : "")
                + (gaussian ? ", the known-wrong Gaussian field (model 117's, w27-gusts design 2)" : "")
                + $", {seeds} seeds × {pilots.Length} pilots, {WindHarness.Seconds:F0} s each and the climb between the stretches (unmeasured), the first {WindHarness.DiscardSeconds:F0} s discarded");

            var runs = new WindHarness.Run[pilots.Length * seeds];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0, runs.Length, j =>
                runs[j] = WindHarness.Fly(spec, level, (ulong)(j % seeds + first), j % seeds, seeds, pilots[j / seeds], belt, drag, steady, remnant, interference,
                    oneScale ? s => s.Wind.OneScale = true : gaussian ? s => s.Wind.Gaussian = true : (Action<FlightSetup>)null));
            Console.WriteLine($"  {runs.Length} flights in {clock.Elapsed.TotalSeconds:F1} s");

            foreach (WindHarness.Run r in runs)
            {
                double beltSeconds = r.BeltLast > 0 ? (r.BeltLast - r.BeltFirst + 1) / HarnessPilot.CameraHz : 0;
                Console.WriteLine($"  {r.Pilot,-7} seed {r.Seed}: belt {r.BeltHeightRef:F1} m, field {r.HeightRef:F0} m (climb {r.ClimbSeconds:F1} s), wind from {r.FromDeg:F1}° at {r.MeanSpeed:F2} m/s, course {r.CourseDeg:F1}°, "
                    + $"{r.Mass:F3} kg ({r.RollInertia:F4} / {r.PitchInertia:F4} / {r.YawInertia:F4} kg·m²); height off by {r.MeanHeightError:F2} m; airspeed {r.MeanAirspeed:F2} m/s, pitch {r.MeanPitchDeg:F2}°, roll {r.MeanRollDeg:F2}° against {r.MeanCrosswind:F2} m/s "
                    + $"from the left = {r.LeanPerMs:F3}° per m/s; {r.Samples.Length} frames, belt {r.Segment ?? "none"} ({beltSeconds:F2} s); "
                    + $"remnant share p / q / r {r.RemnantShare[0]:F3} / {r.RemnantShare[1]:F3} / {r.RemnantShare[2]:F3}");
            }

            bool ok = true;
            if (level != WindLevel.Calm && !steady && drag && remnant && interference)
            {
                // 1.5's scenario's own lean at the cruise (CrosswindScenario), in the Severe centre's crosswind.
                double c = WindPreset.SevereCentre;
                double reference = WindHarness.CruiseRollPerMs(spec, c);
                Console.WriteLine($"  1.5's cruise lean at {WindHarness.ReleaseSpeed:F1} m/s in a steady {c:F1} m/s crosswind, as the tracker's roll: {reference:F3}° per m/s, "
                    + $"{reference * c:F1}° at {c:F1} m/s abeam (T0: 9 ± 3)");
                foreach (WindHarness.Run r in runs)
                {
                    if (r.Pilot != "nominal") continue;
                    double own = WindHarness.CruiseRollPerMs(spec, r.MeanCrosswind); // 1.5's at the run's own crosswind
                    bool lean = Reproduces(r.LeanPerMs, own, belt);
                    bool speed = r.MeanAirspeed / WindHarness.ReleaseSpeed >= 0.95 && r.MeanAirspeed / WindHarness.ReleaseSpeed <= 1.08;
                    ok &= lean && speed;
                    Console.WriteLine($"  nominal seed {r.Seed}: {r.LeanPerMs:F3}° per m/s in {r.MeanCrosswind:F2} m/s, {100 * (r.LeanPerMs / own - 1):+0.0;-0.0} % off 1.5's there ({own:F3}): {(lean ? "PASS" : "FAIL")}; "
                        + $"airspeed {r.MeanAirspeed:F2} m/s, {100 * (r.MeanAirspeed / WindHarness.ReleaseSpeed - 1):+0.0;-0.0} % off the cruise (−5 to +8 %): {(speed ? "PASS" : "FAIL")}");
                }
                WindHarness.Run wrong = WindHarness.Fly(spec, level, (ulong)first, 0, seeds, family[0], belt, drag: false);
                // It must fail the nominal runs' checks: the lean, or the airspeed, which nothing holds without drag (its lean
                // per m/s is a ratio of near-zero means when its course drifts out of the wind).
                double ratio = wrong.MeanAirspeed / WindHarness.ReleaseSpeed;
                bool caught = !Reproduces(wrong.LeanPerMs, reference, belt) || ratio < 0.95 || ratio > 1.08;
                ok &= caught;
                Console.WriteLine($"  known-wrong: no drag, seed {first}: {wrong.LeanPerMs:F3}° per m/s, airspeed {wrong.MeanAirspeed:F2} m/s: "
                    + $"{(caught ? "fails, as it must" : "PASSES: the check cannot tell it (FAIL)")}");
            }

            if (output != null)
            {
                string dir = Path.Combine(output, level.ToString().ToLowerInvariant() + (steady ? "-steady" : !drag ? "-nodrag" : !remnant ? "-noiseless" : !interference ? "-nowake" : belt ? "" : "-nobelt"));
                var manifest = new List<object>();
                foreach (WindHarness.Run r in runs)
                {
                    string csv = Path.Combine(r.Pilot, $"seed-{r.Seed}.csv");
                    Directory.CreateDirectory(Path.Combine(dir, r.Pilot));
                    File.WriteAllText(Path.Combine(dir, csv), WindHarness.Csv(r));
                    manifest.Add(new
                    {
                        csv = csv.Replace('\\', '/'), segment = r.Segment, pilot = r.Pilot, seed = r.Seed, height_m = r.HeightRef,
                        belt_height_m = r.BeltHeightRef, climb_s = r.ClimbSeconds,
                        wind_from_deg = r.FromDeg, wind_mean_m_s = r.MeanSpeed, course_deg = r.CourseDeg, start_s = r.StartSecond, mass_kg = r.Mass,
                        inertia_roll_pitch_yaw_kg_m2 = new[] { r.RollInertia, r.PitchInertia, r.YawInertia }, mean_height_error_m = r.MeanHeightError,
                        frames = r.Samples.Length, fps = HarnessPilot.CameraHz, mean_airspeed_m_s = r.MeanAirspeed, mean_roll_deg = r.MeanRollDeg,
                        mean_pitch_deg = r.MeanPitchDeg, mean_crosswind_m_s = r.MeanCrosswind, lean_deg_per_m_s = r.LeanPerMs,
                        remnant_share_pqr = r.RemnantShare,
                    });
                }
                var doc = new
                {
                    harness = "p7c-wind 1.5 (K§8.5)", level = level.ToString(), wind = steady ? "steady (known-wrong)" : WindPreset.Model, belt = belt && !steady, remnant, interference,
                    pilot_model = human ? "human (design 13)" : "K§8.5", hull,
                    strip_height_m = belt ? WindHarness.StripHeight : 0, strip_width_m = belt ? WindHarness.StripWidthHeights * WindHarness.StripHeight : 0,
                    strip_area_index = belt ? WindHarness.StripAreaIndex : 0, seconds = WindHarness.Seconds, discarded_s = WindHarness.DiscardSeconds,
                    how = "per run: wind_stats.py --csv <dir>/<csv> --segment <segment> --json <out>; T0c: --wind-log <dir>/history/*.csv",
                    runs = manifest,
                };
                File.WriteAllText(Path.Combine(dir, "harness.json"), JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                if (history > 0)
                {
                    Directory.CreateDirectory(Path.Combine(dir, "history"));
                    Parallel.For(first, first + history, s =>
                    {
                        double[] h = WindHarness.History(level, (ulong)s, 120, out double drawn);
                        File.WriteAllText(Path.Combine(dir, "history", $"seed-{s}.csv"), WindHarness.HistoryCsv(h, drawn));
                    });
                }
                Console.WriteLine($"  wrote {runs.Length} runs{(history > 0 ? $" and {history} wind histories of 120 min" : "")} to {dir}");
            }
            Console.WriteLine($"wind harness: {(ok ? "PASS" : "FAIL")}");
            return ok ? 0 : 1;
        }

        // The course along a map's belt (WindHarness.FlyMap): the runs, their CSVs and manifest under <out>/<level>-map
        // (-map-nomap for the known-wrong), for wind_stats.py's belt and field segments.
        static int RunMap(DroneSpec spec, WindLevel level, int seeds, int first, WindHarness.Pilot[] pilots, string mapId, bool nomap, bool drag,
            bool remnant, string output, bool human)
        {
            MapWorld map = MapWorld.Load(RangeScenarios.Root, mapId);
            MapWind m = MapWind.Of(map);
            Console.WriteLine($"flightbench: the wind harness along {mapId}'s belt ({m.Belts.Length} sections, h {m.Belts[0].Strip.Height:F2} m), {level}, "
                + (nomap ? "the known-wrong field without the map's obstacles" : "the map's own wind (WindSetup.ForMap)")
                + (drag ? "" : ", the known-wrong airframe without drag") + (remnant ? "" : ", the known-wrong noiseless pilot")
                + $", at {WindHarness.MapLow:F2}–{WindHarness.MapHigh:F2} h, {seeds} seeds × {pilots.Length} pilots");
            var runs = new WindHarness.Run[pilots.Length * seeds];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0, runs.Length, j =>
                runs[j] = WindHarness.FlyMap(spec, level, (ulong)(j % seeds + first), j % seeds, seeds, pilots[j / seeds], map, !nomap, drag, remnant));
            Console.WriteLine($"  {runs.Length} flights in {clock.Elapsed.TotalSeconds:F1} s");
            foreach (WindHarness.Run r in runs)
            {
                double beltSeconds = r.BeltLast > 0 ? (r.BeltLast - r.BeltFirst + 1) / HarnessPilot.CameraHz : 0;
                Console.WriteLine($"  {r.Pilot,-7} seed {r.Seed}: {r.HeightRef:F1} m, wind from {r.FromDeg:F1}° at {r.MeanSpeed:F2} m/s, course {r.CourseDeg:F0}°; height off by {r.MeanHeightError:F2} m; "
                    + $"airspeed {r.MeanAirspeed:F2} m/s, roll {r.MeanRollDeg:F2}° against {r.MeanCrosswind:F2} m/s from the left; {r.Samples.Length} frames, belt {r.Segment ?? "none"} ({beltSeconds:F2} s)");
            }
            if (output != null)
            {
                string dir = Path.Combine(output, level.ToString().ToLowerInvariant() + "-map" + (nomap ? "-nomap" : !drag ? "-nodrag" : !remnant ? "-noiseless" : ""));
                var manifest = new List<object>();
                foreach (WindHarness.Run r in runs)
                {
                    string csv = Path.Combine(r.Pilot, $"seed-{r.Seed}.csv");
                    Directory.CreateDirectory(Path.Combine(dir, r.Pilot));
                    File.WriteAllText(Path.Combine(dir, csv), WindHarness.Csv(r));
                    manifest.Add(new
                    {
                        csv = csv.Replace('\\', '/'), segment = r.Segment, pilot = r.Pilot, seed = r.Seed, height_m = r.HeightRef, belt_height_m = r.BeltHeightRef,
                        climb_s = 0.0, wind_from_deg = r.FromDeg, wind_mean_m_s = r.MeanSpeed, course_deg = r.CourseDeg, start_s = r.StartSecond, mass_kg = r.Mass,
                        inertia_roll_pitch_yaw_kg_m2 = new[] { r.RollInertia, r.PitchInertia, r.YawInertia }, mean_height_error_m = r.MeanHeightError,
                        frames = r.Samples.Length, fps = HarnessPilot.CameraHz, mean_airspeed_m_s = r.MeanAirspeed, mean_roll_deg = r.MeanRollDeg,
                        mean_pitch_deg = r.MeanPitchDeg, mean_crosswind_m_s = r.MeanCrosswind, lean_deg_per_m_s = r.LeanPerMs,
                    });
                }
                var doc = new
                {
                    harness = "p7c-wind, the map's wind (" + (human ? "the human pilot" : "K§8.5's pilot") + " along " + mapId + "'s belt)", level = level.ToString(),
                    wind = nomap ? "field without the map's obstacles (known-wrong)" : "field with the map's obstacles", belt = !nomap, map = mapId, remnant,
                    belt_height_m = m.Belts[0].Strip.Height, discarded_s = WindHarness.DiscardSeconds,
                    how = "per run: wind_stats.py --csv <dir>/<csv> --segment <segment> --json <out>", runs = manifest,
                };
                File.WriteAllText(Path.Combine(dir, "harness.json"), JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                Console.WriteLine($"  wrote {runs.Length} runs to {dir}");
            }
            Console.WriteLine("wind harness: PASS (the map's runs are graded by wind_stats.py)");
            return 0;
        }

        // Within 15 % of 1.5's scenario's cruise lean (20 % with the belt, whose canopy 1.5 never flew). p7c-wind 1.5: 10 %
        // until Severe's centre moved to 7.2 m/s; a run's 34 s then hold about 1.5 integral times of the field's longest
        // eddies (L_u/U ≈ 23 s), whose own mean crosswind and its lag through the pilot move the lean by up to 11 %.
        static bool Reproduces(double perMs, double reference, bool belt) => WindHarness.Reproduces(perMs, reference, belt ? 0.2 : 0.15);

        static int Fail(string message)
        {
            Console.Error.WriteLine(message);
            return 2;
        }
    }
}
