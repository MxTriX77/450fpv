using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using Fpv450.Sim;
using Fpv450.Sim.World;

namespace Fpv450.WorldBench
{
    // The fiber line's queries on each play map (r0-safety-net 2.4, its design decision 9): ShapeContact, Geometry, StemsNear,
    // MicroDetailNear, WiresNear and SnagsNear on the test range (with its fixed stand, as golden/test-range.txt has it), the
    // farmland and the track map, 10 000 cases a kind, at the line's own sizes (assets-src/tether.json, FiberContacts):
    // - ShapeContact: a still segment of the line (0.125 mm radius, 25 mm to 6 m long) near a shape, at the line's two margins
    //   (KeepGap 0.1 m, the clearance margin 0.5 m). Its near list is StaticContacts at the margin plus NearSkin (0.25 m), the
    //   ground and wires left out; each listed shape, the shape it was drawn near, the ground and a pair that does not exist
    //   are asked.
    // - Geometry: a pair drawn over every object (the ground's -1 and one past the last included) and its shapes (-1 and one
    //   past the last included).
    // - StemsNear: circles of 0.01-1.5 m at heights -0.1-2 m over the map (on the track map half over its grass).
    // - MicroDetailNear, WiresNear, SnagsNear: spheres near a shape at the caches' radii (2 m, 1 m) or 0.02-1.5 m, into the
    //   caches' buffers (8192 elements, 8 conductors, 4096 segments); MicroDetailNear's kinds cycle through the line's, the
    //   props', the legs', all and twigs and leaves.
    // Each case is asked three ways, and every case's answer must have the same bits each way:
    // - singly: each case on its own, last case first, so no answer can lean on the one asked before it in the batch. Its
    //   answers are the file's value (FNV-1a 64 over each case's hash, in case order).
    // - in a batch: the cases in order, in one pass. ShapeContact's batch is the query it stands for: StaticContacts at the
    //   same margin, each asked shape's contact looked up in it (the fiber's re-asks rely on it: the query's own contact, to
    //   the bit), and every contact it holds must be one the list asked for.
    // - from four threads at once, each from its own quarter of the cases and wrapping round, each with its own buffers.
    // Input i is drawn near spot i mod the map's spots (9, 3 and 7: none shares a factor with the inputs that go by i mod 2, 4 or
    // 5), from its kind's own stream (SplitMix64), so a kind added moves no other.
    internal static partial class Program
    {
        /// <summary>The line's radius, m: tether.json's fiber.coating_diameter_m 0.25 mm / 2 (FiberLine).</summary>
        private const double LineRadius = 0.000125;
        /// <summary>The line's margins, m: FiberContacts.KeepGap and tether.json's contact.clearance_margin_m.</summary>
        private const double LineKeepGap = 0.1, LineClearance = 0.5;
        /// <summary>The near list's skin, m (FiberContacts.NearSkin).</summary>
        private const double LineNearSkin = 0.25;
        /// <summary>The caches' radii, m (contact.drone_cache_radius_m, contact.line_cache_radius_m).</summary>
        private const double DroneCache = 2, LineCache = 1;
        /// <summary>The caches' buffers (contact.element_capacity, contact.snag_capacity, contact.wire_capacity); a near list's.</summary>
        private const int LineElements = 8192, LineSnags = 4096, LineWires = 8, LineNearList = 4096;

        private static readonly MicroKind[] LineKinds =
        {
            MicroKind.Straw | MicroKind.Stem | MicroKind.Twig, // the line's caches
            MicroKind.Straw | MicroKind.Stem,                  // the props (PropStems)
            MicroKind.Stem,                                    // the legs and parts (PartStems)
            MicroKind.All,
            MicroKind.Twig | MicroKind.Leaf,
        };

        /// <summary>One query set's buffers: each thread, and each of the singly and batch runs, has its own.</summary>
        private sealed class LineBuffers
        {
            public readonly StaticContact[] Near = new StaticContact[LineNearList], Batch = new StaticContact[LineNearList];
            public readonly StemPatch[] Stems = new StemPatch[256];
            public readonly MicroElement[] Elements = new MicroElement[LineElements];
            public readonly Conductor[] Wires = new Conductor[LineWires];
            public readonly SnagSegment[] Snags = new SnagSegment[LineSnags];
            /// <summary>The singly run's set: its answers feed the printed counts.</summary>
            public bool Tally;
        }

        /// <summary>Case i's answer as a hash; `batch` asks ShapeContact's batch form (the other kinds have none).</summary>
        private delegate ulong LineAsk(int i, LineBuffers b, bool batch);

        /// <summary>A play map for the line's queries: its world, its spots' objects and its stem circles' boxes (x0, z0, x1, z1).</summary>
        private readonly struct LineMap
        {
            public readonly string Id;
            public readonly MapWorld World;
            public readonly int[][] Spots;
            public readonly (double X0, double Z0, double X1, double Z1)[] StemBoxes;

            public LineMap(string id, MapWorld world, int[][] spots, params (double, double, double, double)[] stemBoxes)
            {
                Id = id;
                World = world;
                Spots = spots;
                StemBoxes = stemBoxes;
            }
        }

        private static LineMap[] LineMaps()
        {
            MapWorld range = TestRange(), farmland = Farmland(), hunter = MapWorld.Load(RepositoryRoot(), HunterMap);
            int stand = range.PlacedObjects; // its one runtime object
            return new[]
            {
                new LineMap("test-range", range, new[]
                {
                    ObjectsNamed(range, "V01_"), ObjectsNamed(range, "H01_"), ObjectsNamed(range, "E01_"), ObjectsNamed(range, "L01_", "L03_"),
                    ObjectsNamed(range, "S04_"), ObjectsNamed(range, "R01_"), ObjectsNamed(range, "Z01_", "Z02_", "Z03_", "Z04_", "Z05_", "Z06_", "Z07_"),
                    ObjectsNamed(range, "V13_", "Z08_", "Z09_", "Z10_", "Z11_", "Z12_", "Z13_"), new[] { stand },
                }, (-230, -70, 165, 20)),
                new LineMap("farmland", farmland, new[]
                {
                    ObjectsNamed(farmland, "Ruin", "Debris", "Door"), ObjectsNamed(farmland, "IslandTree", "Pine"),
                    ObjectsNamed(farmland, "LeafyBush", "GreenBush", "DeadBush", "RedBush", "SmallBushDry"),
                }, (-5, -5, 1005, 1005)),
                new LineMap(HunterMap, hunter, Array.ConvertAll(HunterSpots, spot => ObjectsNamed(hunter, spot.Prefixes)),
                    (-5, -5, 1005, 1005), (275, 270, 690, 670)),
            };
        }

        // ---- Golden --------------------------------------------------------------------------------------------------

        private static List<(string Name, string Value, bool Agree)> LineQueryCases()
        {
            var clock = Stopwatch.StartNew();
            LineMap[] maps = LineMaps();
            var cases = new List<(string, string, bool)>
            {
                ("query_version", maps[0].World.QueryVersion.ToString(CultureInfo.InvariantCulture), true),
            };
            var sets = new LineBuffers[6];
            for (int k = 0; k < sets.Length; k++)
                sets[k] = new LineBuffers { Tally = k == 0 };
            for (int m = 0; m < maps.Length; m++)
            {
                LineMap map = maps[m];
                cases.Add(($"{map.Id}.content_hash", Hex(map.World.ContentHash), true));
                ulong seed = 2400 + 10 * (ulong)m;
                cases.Add(LineRun(map.Id + ".shape_contact", ShapeContactAsk(map, seed), sets));
                cases.Add(LineRun(map.Id + ".geometry", GeometryAsk(map, seed + 1), sets));
                cases.Add(LineRun(map.Id + ".stems", StemsAsk(map, seed + 2), sets));
                cases.Add(LineRun(map.Id + ".micro", MicroAsk(map, seed + 3), sets));
                cases.Add(LineRun(map.Id + ".wires", WiresAsk(map, seed + 4), sets));
                cases.Add(LineRun(map.Id + ".snags", SnagsAsk(map, seed + 5), sets));
            }
            Console.WriteLine($"  line-queries: {GoldenCount} cases a kind on {maps.Length} maps, each asked singly, in a batch and from four threads, "
                + $"in {clock.Elapsed.TotalSeconds:F1} s (the maps' loads included)");
            return cases;
        }

        /// <summary>Asks every case singly, in a batch and from four threads; the value is the singly run's, the agreement all four's.</summary>
        private static (string Name, string Value, bool Agree) LineRun(string name, (LineAsk Ask, Func<string> Summary) kind, LineBuffers[] sets)
        {
            var clock = Stopwatch.StartNew();
            const int n = GoldenCount;
            var singly = new ulong[n];
            for (int i = n - 1; i >= 0; i--)
                singly[i] = kind.Ask(i, sets[0], false);
            var batch = new ulong[n];
            for (int i = 0; i < n; i++)
                batch[i] = kind.Ask(i, sets[1], true);
            var threads = new ulong[4][];
            var workers = new Thread[4];
            using (var start = new Barrier(workers.Length))
            {
                for (int t = 0; t < workers.Length; t++)
                {
                    int own = t;
                    threads[own] = new ulong[n];
                    workers[own] = new Thread(() =>
                    {
                        start.SignalAndWait();
                        for (int j = 0, i = own * n / 4; j < n; j++, i = i + 1 < n ? i + 1 : 0)
                            threads[own][i] = kind.Ask(i, sets[2 + own], false);
                    });
                    workers[own].Start();
                }
                foreach (Thread w in workers)
                    w.Join();
            }
            string differ = Differ("batch", singly, batch);
            for (int t = 0; t < threads.Length && differ == null; t++)
                differ = Differ($"thread {t}", singly, threads[t]);
            var hash = new Hasher();
            foreach (ulong v in singly)
                hash.Add(v);
            Console.WriteLine($"  {name}: {kind.Summary()}; {(differ == null ? "singly, the batch and four threads agree" : "DIFFER: " + differ)} "
                + $"({clock.Elapsed.TotalSeconds:F1} s)");
            return (name, Hex(hash.Value), differ == null);
        }

        /// <summary>Null when the runs agree, else the first case that differs and how many do.</summary>
        private static string Differ(string run, ulong[] singly, ulong[] other)
        {
            int first = -1, count = 0;
            for (int i = 0; i < singly.Length; i++)
            {
                if (singly[i] == other[i])
                    continue;
                first = first < 0 ? i : first;
                count++;
            }
            return count == 0 ? null : $"the {run} differs from singly in {count} cases, the first case {first}";
        }

        /// <summary>A point near a random shape of a random object of spot i mod the map's spots.</summary>
        private static Double3 LineNear(in LineMap map, int i, ref Stream s, double reach) =>
            NearShape(map.World, map.Spots[i % map.Spots.Length], ref s, reach);

        /// <summary>The cache's radius of case i: the drone's, a line node's, or 0.02-1.5 m.</summary>
        private static double LineReach(int i, ref Stream s) => (i % 4) switch { 0 => DroneCache, 1 => LineCache, _ => s.In(0.02, 1.5) };

        // ---- The kinds -----------------------------------------------------------------------------------------------

        private static (LineAsk, Func<string>) ShapeContactAsk(LineMap map, ulong seed)
        {
            MapWorld world = map.World;
            int objects = world.PlacedObjects;
            while (world.ObjectName(objects) != null)
                objects++; // and the runtime objects
            var s = new Stream(seed);
            var segments = new Capsule[GoldenCount];
            var margins = new double[GoldenCount];
            var drawn = new (int Obj, int Shape)[GoldenCount];
            double[] lengths = { 0.05, 0.1, 0.3, 1, 4 };
            for (int i = 0; i < GoldenCount; i++)
            {
                int[] spot = map.Spots[i % map.Spots.Length];
                int o = spot[(int)(s.Next() * spot.Length)], shapes = 0;
                while (world.Geometry(o, shapes, out _))
                    shapes++;
                int k = (int)(s.Next() * shapes);
                world.Geometry(o, k, out ShapeGeometry g);
                Double3 centre = g.Center + s.Move(0.6), d = s.Move(1);
                double length = d.Length();
                d = length < 1e-3 ? new Double3(1, 0, 0) : d * (1 / length);
                Double3 half = d * (lengths[i % lengths.Length] * s.In(0.5, 1.5) / 2);
                segments[i] = new Capsule(centre - half, centre + half, LineRadius);
                margins[i] = i % 2 == 0 ? LineKeepGap : LineClearance;
                drawn[i] = (o, k);
            }
            const QueryFilter line = QueryFilter.NoWires | QueryFilter.NoGround;
            long listed = 0, found = 0, overflow = 0;
            int most = 0;
            ulong Ask(int i, LineBuffers b, bool batch)
            {
                Capsule cap = segments[i];
                double margin = margins[i];
                int n = world.StaticContacts(cap, cap, margin + LineNearSkin, b.Near, line);
                int got = batch ? world.StaticContacts(cap, cap, margin, b.Batch, line) : 0, next = 0, matched = 0;
                var h = new Hasher();
                h.Add(n);
                void Answer(int obj, int shape, bool fromList)
                {
                    bool hit;
                    StaticContact c = default;
                    if (!batch)
                        hit = world.ShapeContact(obj, shape, cap, cap, margin, out c);
                    else
                    {
                        // The batch's contacts are in canonical order, a subset of the list's: walk them along it.
                        int at = -1;
                        if (fromList)
                        {
                            while (next < got && next < b.Batch.Length && (b.Batch[next].Object < obj || b.Batch[next].Object == obj && b.Batch[next].Shape < shape))
                                next++;
                            at = next < got && next < b.Batch.Length && b.Batch[next].Object == obj && b.Batch[next].Shape == shape ? next : -1;
                            matched += at >= 0 ? 1 : 0;
                        }
                        else
                            for (int k = 0; k < got && k < b.Batch.Length && at < 0; k++)
                                at = b.Batch[k].Object == obj && b.Batch[k].Shape == shape ? k : -1;
                        hit = at >= 0;
                        c = hit ? b.Batch[at] : default;
                    }
                    h.Add(obj);
                    h.Add(shape);
                    h.Add(hit ? 1L : 0L);
                    if (hit)
                        h.Add(c);
                    found += b.Tally && fromList && hit ? 1 : 0;
                }
                for (int k = 0; k < Math.Min(n, b.Near.Length); k++)
                    Answer(b.Near[k].Object, b.Near[k].Shape, true);
                Answer(drawn[i].Obj, drawn[i].Shape, false);
                Answer(WorldIds.Ground, 0, false);
                Answer(objects, 0, false);
                // Every contact of the batch must be one the list asked for (the list cannot miss one while it holds them all).
                if (batch && n <= b.Near.Length && matched != got)
                    h.Add(ulong.MaxValue);
                if (b.Tally)
                {
                    listed += n;
                    overflow += n > b.Near.Length ? 1 : 0;
                    most = Math.Max(most, n);
                }
                return h.Value;
            }
            return (Ask, () => $"{GoldenCount} still segments of the line, {listed} shapes listed, {found} contacts at the margin, "
                + $"at most {most} listed, {overflow} over {LineNearList}");
        }

        private static (LineAsk, Func<string>) GeometryAsk(LineMap map, ulong seed)
        {
            MapWorld world = map.World;
            int objects = world.PlacedObjects;
            while (world.ObjectName(objects) != null)
                objects++;
            var s = new Stream(seed);
            var pairs = new (int Obj, int Shape)[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                int o = (int)(s.Next() * (objects + 2)) - 1, shapes = 0; // -1 (the ground) to objects (none)
                while (world.Geometry(o, shapes, out _))
                    shapes++;
                pairs[i] = (o, (int)(s.Next() * (shapes + 2)) - 1);     // -1 to shapes (none)
            }
            long valid = 0;
            ulong Ask(int i, LineBuffers b, bool batch)
            {
                bool hit = world.Geometry(pairs[i].Obj, pairs[i].Shape, out ShapeGeometry g);
                var h = new Hasher();
                h.Add(pairs[i].Obj);
                h.Add(pairs[i].Shape);
                h.Add(hit ? 1L : 0L);
                if (hit)
                {
                    h.Add((long)g.Kind); h.Add(g.Center); h.Add(g.AxisX); h.Add(g.AxisY); h.Add(g.AxisZ); h.Add(g.HalfExtents); h.Add(g.Radius);
                    h.Add(g.HalfLength); h.Add(g.Material); h.Add(g.Surface); h.Add(g.SpanA); h.Add(g.SpanB); h.Add(g.Sag);
                }
                valid += b.Tally && hit ? 1 : 0;
                return h.Value;
            }
            return (Ask, () => $"{GoldenCount} pairs over {objects} objects, {valid} of them shapes");
        }

        private static (LineAsk, Func<string>) StemsAsk(LineMap map, ulong seed)
        {
            MapWorld world = map.World;
            var s = new Stream(seed);
            var centres = new XZ[GoldenCount];
            var radii = new double[GoldenCount];
            var heights = new double[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                var box = map.StemBoxes[i % map.StemBoxes.Length];
                centres[i] = new XZ(s.In(box.X0, box.X1), s.In(box.Z0, box.Z1));
                radii[i] = s.In(0.01, 1.5);
                heights[i] = s.In(-0.1, 2);
            }
            long some = 0;
            int most = 0;
            ulong Ask(int i, LineBuffers b, bool batch)
            {
                int n = world.StemsNear(centres[i], radii[i], heights[i], b.Stems);
                var h = new Hasher();
                h.Add(n);
                for (int k = 0; k < Math.Min(n, b.Stems.Length); k++)
                    h.Add(b.Stems[k]);
                if (b.Tally)
                {
                    some += n > 0 ? 1 : 0;
                    most = Math.Max(most, n);
                }
                return h.Value;
            }
            return (Ask, () => $"{GoldenCount} circles, {some} meet stems, at most {most} (cell, layer) pairs");
        }

        private static (LineAsk, Func<string>) MicroAsk(LineMap map, ulong seed)
        {
            MapWorld world = map.World;
            var s = new Stream(seed);
            var centres = new Double3[GoldenCount];
            var radii = new double[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                centres[i] = LineNear(map, i, ref s, 1.0);
                radii[i] = LineReach(i, ref s);
            }
            long elements = 0, full = 0;
            int most = 0;
            ulong Ask(int i, LineBuffers b, bool batch)
            {
                int n = world.MicroDetailNear(centres[i], radii[i], LineKinds[i % LineKinds.Length], b.Elements);
                var h = new Hasher();
                h.Add(n);
                for (int k = 0; k < Math.Min(n, b.Elements.Length); k++)
                    h.Add(b.Elements[k]);
                if (b.Tally)
                {
                    elements += n;
                    full += n > b.Elements.Length ? 1 : 0;
                    most = Math.Max(most, n);
                }
                return h.Value;
            }
            return (Ask, () => $"{GoldenCount} spheres, {elements} elements, at most {most} in one, {full} over {LineElements}");
        }

        private static (LineAsk, Func<string>) WiresAsk(LineMap map, ulong seed)
        {
            MapWorld world = map.World;
            var s = new Stream(seed);
            var centres = new Double3[GoldenCount];
            var radii = new double[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                centres[i] = LineNear(map, i, ref s, 1.0);
                radii[i] = LineReach(i, ref s);
            }
            long conductors = 0, full = 0;
            int most = 0;
            ulong Ask(int i, LineBuffers b, bool batch)
            {
                int n = world.WiresNear(centres[i], radii[i], b.Wires);
                var h = new Hasher();
                h.Add(n);
                for (int k = 0; k < Math.Min(n, b.Wires.Length); k++)
                    h.Add(b.Wires[k]);
                if (b.Tally)
                {
                    conductors += n;
                    full += n > b.Wires.Length ? 1 : 0;
                    most = Math.Max(most, n);
                }
                return h.Value;
            }
            return (Ask, () => $"{GoldenCount} spheres, {conductors} conductors, at most {most} in one, {full} over {LineWires}");
        }

        private static (LineAsk, Func<string>) SnagsAsk(LineMap map, ulong seed)
        {
            MapWorld world = map.World;
            var s = new Stream(seed);
            var centres = new Double3[GoldenCount];
            var radii = new double[GoldenCount];
            for (int i = 0; i < GoldenCount; i++)
            {
                centres[i] = LineNear(map, i, ref s, 1.0);
                radii[i] = LineReach(i, ref s);
            }
            long segments = 0, full = 0;
            int most = 0;
            ulong Ask(int i, LineBuffers b, bool batch)
            {
                int n = world.SnagsNear(centres[i], radii[i], b.Snags);
                var h = new Hasher();
                h.Add(n);
                for (int k = 0; k < Math.Min(n, b.Snags.Length); k++)
                    h.Add(b.Snags[k]);
                if (b.Tally)
                {
                    segments += n;
                    full += n > b.Snags.Length ? 1 : 0;
                    most = Math.Max(most, n);
                }
                return h.Value;
            }
            return (Ask, () => $"{GoldenCount} spheres, {segments} segments, at most {most} in one, {full} over {LineSnags}");
        }
    }
}
