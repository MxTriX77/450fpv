using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Fpv450.Sim;
using Fpv450.Sim.World;

namespace Fpv450.WorldBench
{
    // The track map's cases (r0-safety-net 2.4, its design decision 9): maps/hunter-09, the third play card's map (w20-hunter-track
    // 1.5), behind MapWorld, with the farmland file's kinds of case (Farmland.cs, FarmlandStems.cs).
    // - The terrain: its 1,000 height probes (height_probes.json) within validate.py's 1 mm of Unity's (PROBE_TOLERANCE_M; the
    //   hash holds the run's bits), its steps (none: one tile), then 10 000 each of ground samples, swept capsules and rays near
    //   the ground over its spots (the dip by the frames, the house's bank, the start, the grass, a far field, the map's east
    //   edge, its south-west corner; input i in spot i mod 7), batched against one by one where a call takes a batch.
    // - The objects: every placed shape and wind volume, and 10 000 each of swept capsules, rays and snag spheres among them (the
    //   houses, the stage, the slalom, the frames, the tyres, cones and tent, the ribbons, the blocks; input i at spot i mod 7,
    //   seven so that no spot takes only one of the inputs that alternate with i mod 2 or i mod 4).
    // - The stem field: three cells at five heights, 10 000 circles (half over the grass, which lies about the track) run again
    //   on four threads, and the whole field against the export's counts.
    internal static partial class Program
    {
        private const string HunterMap = "hunter-09";

        /// <summary>The placed objects whose variant starts with one of `prefixes`, in object order.</summary>
        private static int[] ObjectsNamed(MapWorld world, params string[] prefixes)
        {
            var list = new List<int>();
            for (int o = 0; o < world.PlacedObjects; o++)
                if (Array.Exists(prefixes, p => world.ObjectName(o).StartsWith(p, StringComparison.Ordinal)))
                    list.Add(o);
            if (list.Count == 0)
                throw new InvalidOperationException("no object named " + string.Join(" or ", prefixes));
            return list.ToArray();
        }

        private static Patch[] HunterPatches() => new[]
        {
            new Patch("the dip by the frames (its 36 deg facets)", 486, 480, 506, 500, -0.1, 1.0),
            new Patch("the house's bank (38 deg)", 500, 528, 516, 540, -0.1, 1.0),
            new Patch("the start", 395, 460, 406, 472, -0.1, 1.0),
            new Patch("the grass", 455, 583, 475, 603, -0.1, 1.0),
            new Patch("a far field", 800, 150, 860, 210, -0.1, 1.0),
            new Patch("the map's east edge", 997, 400, 1003, 420, -0.1, 1.0),
            new Patch("the map's south-west corner", -6, -6, 2, 2, -0.1, 1.0),
        };

        private static readonly (string Name, string[] Prefixes)[] HunterSpots =
        {
            ("the houses", new[] { "T02_" }),
            ("the stage", new[] { "T01_led", "T01_light_rig", "T01_light_curve", "T01_track_light", "T01_steel", "T01_board_large", "T01_arrow" }),
            ("the slalom", new[] { "T01_pylon", "T01_light_gate" }),
            ("the frames", new[] { "T01_frame" }),
            ("the tyres, cones and tent", new[] { "T01_tyre", "T01_cone", "T01_tent", "T01_notice", "T01_board_small" }),
            ("the ribbons", new[] { "T01_ribbon" }),
            ("the blocks", new[] { "T01_concrete" }),
        };

        private static readonly (string Name, double X, double Z, double Radius)[] HunterStemCells =
        {
            ("the densest cell", 465.33203125, 593.26171875, RotorRadius),
            ("a bare cell by the track", 458.49609375, 519.04296875, RotorRadius),
            ("a cell on the map's east edge, the circle half off the map", 999.9, 500.48828125, 0.6),
        };

        // ---- Golden --------------------------------------------------------------------------------------------------

        private static List<(string Name, string Value, bool Agree)> HunterCases()
        {
            MapWorld world = MapWorld.Load(RepositoryRoot(), HunterMap);
            var cases = new List<(string, string, bool)>
            {
                ("query_version", world.QueryVersion.ToString(CultureInfo.InvariantCulture), true),
                ("content_hash", Hex(world.ContentHash), true),
            };

            // Unity's heights at the package's probes, within validate.py's 1 mm (the hash records the run's bits).
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "maps", HunterMap, "height_probes.json"))))
            {
                var probes = new List<XZ>();
                var unity = new List<double>();
                foreach (JsonElement p in doc.RootElement.GetProperty("probes").EnumerateArray())
                {
                    probes.Add(new XZ(p.GetProperty("x").GetDouble(), p.GetProperty("z").GetDouble()));
                    unity.Add(p.GetProperty("y").GetDouble());
                }
                var at = new GroundSample[probes.Count];
                world.SampleGround(probes.ToArray(), at);
                var probeHash = new Hasher();
                double worst = 0;
                for (int i = 0; i < at.Length; i++)
                {
                    probeHash.Add(at[i]);
                    double miss = Math.Abs(at[i].Height - unity[i]);
                    worst = miss > worst || double.IsNaN(miss) ? miss : worst;
                }
                cases.Add(("hunter-09.probes", Hex(probeHash.Value), at.Length == 1000 && worst <= 0.001));
                Console.WriteLine($"  hunter-09.probes: {at.Length} heights, the worst {worst * 1000:F4} mm from Unity's (validate.py's 1 mm)");
            }

            var stepHash = new Hasher();
            foreach (TerrainStep s in world.TerrainSteps)
            {
                stepHash.Add(s.AlongZ ? 1L : 0L);
                stepHash.Add(s.C); stepHash.Add(s.From); stepHash.Add(s.To); stepHash.Add(s.Least); stepHash.Add(s.Most);
                foreach (char c in s.Rings)
                    stepHash.Add((long)c);
            }
            cases.Add(("hunter-09.steps", Hex(stepHash.Value), world.TerrainSteps.Length == 0));
            Console.WriteLine($"  hunter-09.steps: {world.TerrainSteps.Length} (one tile, no seam)");

            cases.AddRange(MapGroundCases("hunter-09", world, HunterPatches()));
            var spots = new int[HunterSpots.Length][];
            for (int k = 0; k < spots.Length; k++)
                spots[k] = ObjectsNamed(world, HunterSpots[k].Prefixes);
            cases.AddRange(MapObjectCases("hunter-09", world, spots));
            cases.AddRange(MapStemCases("hunter-09", world, HunterStemCells, (275, 270, 690, 670), cells => cells[0] == 6 && cells[1] == 0));
            return cases;
        }

        /// <summary>The ground's cases: 10 000 each of samples, swept capsules and rays near the ground, input i in patch i mod n.</summary>
        private static List<(string Name, string Value, bool Agree)> MapGroundCases(string map, MapWorld world, Patch[] patches)
        {
            var cases = new List<(string, string, bool)>();
            var s = new Stream(450);
            var points = new XZ[GoldenCount];
            var previous = new Capsule[GoldenCount];
            var current = new Capsule[GoldenCount];
            var rays = new Ray[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                Patch patch = patches[i % patches.Length];
                Double3 p = patch.Draw(world, ref s);
                points[i] = new XZ(p.X, p.Z);
                double r = s.In(0.003, 0.06);
                Double3 a = patch.Draw(world, ref s), b = i % 4 == 0 ? a : a + s.Move(0.15), move = s.Move(0.3);
                previous[i] = new Capsule(a, b, r);
                current[i] = new Capsule(a + move, b + move + s.Move(0.02), r);
                Double3 d = s.Move(1);
                rays[i] = new Ray(patch.Draw(world, ref s), d.Length() < 1e-3 ? new Double3(0, -1, 0) : d);
            }

            var batch = new GroundSample[points.Length];
            var one = new GroundSample[1];
            world.SampleGround(points, batch);
            Hasher batched = new Hasher(), oneByOne = new Hasher();
            int holes = 0;
            for (int i = 0; i < points.Length; i++)
            {
                batched.Add(batch[i]);
                world.SampleGround(points.AsSpan(i, 1), one);
                oneByOne.Add(one[0]);
                holes += batch[i].Flags == GroundFlags.Hole ? 1 : 0;
            }
            cases.Add(($"{map}.ground", Hex(batched.Value), batched.Value == oneByOne.Value));
            Console.WriteLine($"  {map}.ground: {points.Length} samples over {patches.Length} spots, {holes} off the world");

            var contacts = new StaticContact[8];
            var contactHash = new Hasher();
            int touched = 0, early = 0, objects = 0;
            for (int i = 0; i < previous.Length; i++)
            {
                int n = world.StaticContacts(previous[i], current[i], PhysicsMargin, contacts);
                contactHash.Add(n);
                for (int k = 0; k < Math.Min(n, contacts.Length); k++)
                {
                    contactHash.Add(contacts[k]);
                    early += contacts[k].Time < 1 ? 1 : 0;
                    objects += contacts[k].Object >= 0 ? 1 : 0;
                }
                touched += n > 0 ? 1 : 0;
            }
            cases.Add(($"{map}.contacts", Hex(contactHash.Value), true));
            Console.WriteLine($"  {map}.contacts: {touched} of {previous.Length} capsules touch the ground or an object ({objects} object contacts), {early} with Time < 1");

            var hits = new RayHit[rays.Length];
            var hit = new RayHit[1];
            world.Raycast(rays, 5, hits);
            Hasher rayBatched = new Hasher(), rayOne = new Hasher();
            int ground = 0;
            for (int i = 0; i < rays.Length; i++)
            {
                rayBatched.Add(hits[i]);
                world.Raycast(rays.AsSpan(i, 1), 5, hit);
                rayOne.Add(hit[0]);
                ground += hits[i].Distance < double.PositiveInfinity && hits[i].Object == WorldIds.Ground ? 1 : 0;
            }
            cases.Add(($"{map}.rays", Hex(rayBatched.Value), rayBatched.Value == rayOne.Value));
            Console.WriteLine($"  {map}.rays: {ground} of {rays.Length} rays hit the ground, {rays.Length - ground - Miss(hits)} an object first");
            return cases;
        }

        /// <summary>The objects' cases: every placed shape and wind volume; capsules, rays and snag spheres at spot i mod n.</summary>
        private static List<(string Name, string Value, bool Agree)> MapObjectCases(string map, MapWorld world, int[][] spots)
        {
            var cases = new List<(string, string, bool)>();
            var shapeHash = new Hasher();
            int shapes = 0;
            for (int o = 0; o < world.PlacedObjects; o++)
            {
                foreach (char c in world.ObjectName(o))
                    shapeHash.Add((long)c);
                for (int k = 0; world.Geometry(o, k, out ShapeGeometry g); k++, shapes++)
                {
                    shapeHash.Add((long)g.Kind); shapeHash.Add(g.Center); shapeHash.Add(g.AxisX); shapeHash.Add(g.AxisY); shapeHash.Add(g.AxisZ);
                    shapeHash.Add(g.HalfExtents); shapeHash.Add(g.Radius); shapeHash.Add(g.HalfLength); shapeHash.Add(g.Material); shapeHash.Add(g.Surface);
                }
            }
            cases.Add(($"{map}.objects", Hex(shapeHash.Value), true));
            Console.WriteLine($"  {map}.objects: {world.PlacedObjects} placed, {shapes} shapes");

            var windHash = new Hasher();
            ReadOnlySpan<WindVolume> volumes = world.WindVolumes;
            for (int k = 0; k < volumes.Length; k++)
            {
                WindVolume w = volumes[k];
                windHash.Add(world.WindVolumeObject(k)); windHash.Add((long)w.Kind); windHash.Add(w.X); windHash.Add(w.Z); windHash.Add(w.BaseM);
                windHash.Add(w.TopM); windHash.Add(w.HalfX); windHash.Add(w.HalfZ); windHash.Add(w.Radius); windHash.Add(w.Yaw); windHash.Add(w.Porosity);
            }
            cases.Add(($"{map}.wind", Hex(windHash.Value), true));
            Console.WriteLine($"  {map}.wind: {volumes.Length} wind volumes");

            var s = new Stream(1200);
            var previous = new Capsule[GoldenCount];
            var current = new Capsule[GoldenCount];
            var rays = new Ray[GoldenCount];
            var centres = new Double3[GoldenCount];
            var radii = new double[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                int[] objects = spots[i % spots.Length];
                double r = s.In(0.003, 0.06);
                Double3 a = NearShape(world, objects, ref s, 0.6), b = i % 4 == 0 ? a : a + s.Move(0.15), move = s.Move(0.3);
                previous[i] = new Capsule(a, b, r);
                current[i] = new Capsule(a + move, b + move + s.Move(0.02), r);
                Double3 d = s.Move(1);
                rays[i] = new Ray(NearShape(world, objects, ref s, 1.5), d.Length() < 1e-3 ? new Double3(0, -1, 0) : d);
                centres[i] = NearShape(world, objects, ref s, 1.0);
                radii[i] = s.In(0.05, 2);
            }

            var contacts = new StaticContact[64];
            var contactHash = new Hasher();
            int touched = 0, early = 0, objectContacts = 0, overflow = 0;
            for (int i = 0; i < previous.Length; i++)
            {
                int n = world.StaticContacts(previous[i], current[i], PhysicsMargin, contacts);
                contactHash.Add(n);
                bool any = false;
                for (int k = 0; k < Math.Min(n, contacts.Length); k++)
                {
                    contactHash.Add(contacts[k]);
                    early += contacts[k].Time < 1 ? 1 : 0;
                    objectContacts += contacts[k].Object >= 0 ? 1 : 0;
                    any |= contacts[k].Object >= 0;
                }
                touched += any ? 1 : 0;
                overflow += n > contacts.Length ? 1 : 0;
            }
            cases.Add(($"{map}.object_contacts", Hex(contactHash.Value), true));
            Console.WriteLine($"  {map}.object_contacts: {touched} of {previous.Length} capsules meet an object, {objectContacts} object contacts, {early} contacts with Time < 1, {overflow} over 64");

            var hits = new RayHit[rays.Length];
            var hit = new RayHit[1];
            world.Raycast(rays, 5, hits);
            Hasher rayBatched = new Hasher(), rayOne = new Hasher();
            int objectHits = 0, groundHits = 0;
            for (int i = 0; i < rays.Length; i++)
            {
                rayBatched.Add(hits[i]);
                world.Raycast(rays.AsSpan(i, 1), 5, hit);
                rayOne.Add(hit[0]);
                objectHits += hits[i].Distance < double.PositiveInfinity && hits[i].Object >= 0 ? 1 : 0;
                groundHits += hits[i].Distance < double.PositiveInfinity && hits[i].Object == WorldIds.Ground ? 1 : 0;
            }
            cases.Add(($"{map}.object_rays", Hex(rayBatched.Value), rayBatched.Value == rayOne.Value));
            Console.WriteLine($"  {map}.object_rays: {objectHits} of {rays.Length} rays hit an object, {groundHits} the ground");

            var snags = new SnagSegment[256];
            var snagHash = new Hasher();
            long segments = 0;
            int most = 0, full = 0;
            for (int i = 0; i < centres.Length; i++)
            {
                int n = world.SnagsNear(centres[i], radii[i], snags);
                snagHash.Add(n);
                for (int k = 0; k < Math.Min(n, snags.Length); k++)
                    snagHash.Add(snags[k]);
                segments += n;
                most = Math.Max(most, n);
                full += n > snags.Length ? 1 : 0;
            }
            cases.Add(($"{map}.snags", Hex(snagHash.Value), true));
            Console.WriteLine($"  {map}.snags: {centres.Length} spheres of 0.05-2 m, {segments} segments, at most {most} in one, {full} over 256");
            return cases;
        }

        /// <summary>
        /// The stem field's cases: the cells at five heights (`cellsOk` judges each cell's layer count at height 0); 10 000
        /// circles, even ones over the map and 5 m past its edges, odd ones over `grass` (x0, z0, x1, z1), run again on four
        /// threads; and every grass cell asked at its centre, each layer summed against map.json's instances × the plants' stems.
        /// </summary>
        private static List<(string Name, string Value, bool Agree)> MapStemCases(string map, MapWorld world,
            (string Name, double X, double Z, double Radius)[] cells, (double X0, double Z0, double X1, double Z1) grass, Func<int[], bool> cellsOk)
        {
            var cases = new List<(string, string, bool)>();
            var found = new StemPatch[64];
            var cellHash = new Hasher();
            var atZero = new int[cells.Length];
            for (int c = 0; c < cells.Length; c++)
            {
                foreach (double h in StemHeights)
                {
                    int n = world.StemsNear(new XZ(cells[c].X, cells[c].Z), cells[c].Radius, h, found);
                    cellHash.Add(n);
                    double stems = 0;
                    var parts = new List<string>();
                    for (int k = 0; k < Math.Min(n, found.Length); k++)
                    {
                        cellHash.Add(found[k]);
                        stems += found[k].Density * found[k].Area;
                        parts.Add(string.Format(CultureInfo.InvariantCulture, "L{0} {1} {2:F0}/m2 x {3:F5} m2 (tops {4:F2}-{5:F2} m)",
                            found[k].Layer, found[k].Kind, found[k].Density, found[k].Area, found[k].HeightMin, found[k].HeightMax));
                    }
                    atZero[c] = h == 0 ? n : atZero[c];
                    Console.WriteLine($"  {map}.stems.cells: {cells[c].Name} ({cells[c].X}, {cells[c].Z}), r {cells[c].Radius} m, h {h} m: {n} layers, {stems:F1} stems in the circle"
                        + (parts.Count > 0 ? "; " + string.Join("; ", parts) : ""));
                }
            }
            cases.Add(($"{map}.stems.cells", Hex(cellHash.Value), cellsOk(atZero)));

            const int asked = GoldenCount;
            var centres = new XZ[asked];
            var radii = new double[asked];
            var heights = new double[asked];
            var s = new Stream(2100);
            for (int i = 0; i < asked; i++)
            {
                centres[i] = i % 2 == 0 ? new XZ(s.In(-5, 1005), s.In(-5, 1005)) : new XZ(s.In(grass.X0, grass.X1), s.In(grass.Z0, grass.Z1));
                radii[i] = s.In(0.01, 1.5);
                heights[i] = s.In(-0.1, 2);
            }
            ulong Run()
            {
                var buffer = new StemPatch[64];
                var hash = new Hasher();
                for (int i = 0; i < asked; i++)
                {
                    int n = world.StemsNear(centres[i], radii[i], heights[i], buffer);
                    hash.Add(n);
                    for (int k = 0; k < Math.Min(n, buffer.Length); k++)
                        hash.Add(buffer[k]);
                }
                return hash.Value;
            }
            ulong first = Run();
            var threads = new ulong[4];
            Parallel.For(0, 4, t => threads[t] = Run());
            bool same = Array.TrueForAll(threads, v => v == first);
            int some = 0, most = 0;
            for (int i = 0; i < asked; i++)
            {
                int n = world.StemsNear(centres[i], radii[i], heights[i], found);
                some += n > 0 ? 1 : 0;
                most = Math.Max(most, n);
            }
            cases.Add(($"{map}.stems.random", Hex(first), same));
            Console.WriteLine($"  {map}.stems.random: {asked} circles, {some} meet stems, at most {most} (cell, layer) pairs; four threads {(same ? "agree" : "DIFFER")}");

            string root = RepositoryRoot();
            using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "maps", map, "map.json")));
            using JsonDocument numbers = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, MapWorld.PlantNumbers)));
            JsonElement field = manifest.RootElement.GetProperty("grass");
            int res = field.GetProperty("resolution").GetInt32();
            byte[] counts = File.ReadAllBytes(Path.Combine(root, "maps", map, field.GetProperty("file").GetString()));
            int layers = field.GetProperty("layers").GetArrayLength(), plane = res * res;
            double side = 1000.0 / res;
            var sums = new double[layers];
            for (int cell = 0; cell < plane; cell++)
            {
                bool any = false;
                for (int l = 0; l < layers && !any; l++)
                    any = counts[l * plane + cell] != 0;
                if (!any)
                    continue;
                int row = cell / res, col = cell % res;
                int n = world.StemsNear(new XZ((col + 0.5) * side, 1000 - (row + 0.5) * side), 0.1, 0, found);
                for (int k = 0; k < n; k++)
                    sums[found[k].Layer] += found[k].Density * side * side;
            }
            var fieldHash = new Hasher();
            int off = 0;
            for (int l = 0; l < layers; l++)
            {
                JsonElement layer = field.GetProperty("layers")[l];
                double want = layer.GetProperty("instances").GetInt64()
                    * numbers.RootElement.GetProperty("grass").GetProperty("prefabs").GetProperty(layer.GetProperty("prefab").GetString()).GetProperty("stems").GetInt64();
                fieldHash.Add(sums[l]);
                bool ok = Math.Abs(sums[l] - want) <= 1e-9 * want;
                off += ok ? 0 : 1;
                Console.WriteLine($"  {map}.stems.field: layer {l} ({layer.GetProperty("prefab").GetString()}, {layer.GetProperty("group").GetString()}): "
                    + $"{sums[l]:F1} stems over the map, the export's {want:F0} ({(ok ? "agree" : "DIFFER")})");
            }
            cases.Add(($"{map}.stems.field", Hex(fieldHash.Value), off == 0));
            return cases;
        }
    }
}
