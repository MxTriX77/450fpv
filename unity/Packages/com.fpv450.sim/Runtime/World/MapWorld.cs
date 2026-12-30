// MapWorld: the world of a map's placement file (p6-world-query-gallery task 1.4, design
// 4 and 5; p6-test-range design 7, D-044, D-047), behind IWorldQuery. It is the test
// range's world, the release's one map: maps/test-range/placements.json and the
// .assetmeta.json of every variant it places (MapWorldLoad.cs reads them).
// - Objects: placed object i is the file's instance row i, named by its variant (such as
//   "L01_straight"). Its shapes are its metadata's collision shapes in order, then its
//   wires in order, each in world space at the row's position and yaw. Runtime objects
//   (the launch stand) follow the placed ones.
// - Shapes: boxes, spheres, capsules and cylinders exactly as the metadata gives them; a
//   wire is a capsule chain along its point list at half its diameter (design 4).
// - The ground (design 5, review-physics W3, W4 option a): the plane of the file's
//   ground record, absent over each ground patch's footprint (S04, E01) and inside each
//   hole band (Z04's shaft, E01's run and niches), where the shapes there are the only
//   ground. SampleGround reports Hole at such a point; StaticContacts and Raycast keep
//   the plane's contact or hit only where its point lies outside them.
// - The terrain (w3-farmland-ground 1.1): a map package's heightfield (Terrain.cs) is the ground in the plane's place; the
//   grid lies on its map's rectangle (map_rect_m). Patches and hole bands would still cut it. Its objects (1.2) are its
//   placements.json's trees, bushes, ruins and debris, each at its row's full rotation and scale (MapWorldLoad.cs).
// - The index: a uniform 2 m grid over the file's extent (design 4), and a tree inside each
//   object of more than TreeShapes shapes (D-054's broad phase inside each object: H01's
//   houses, E01, V01's crowns). The grid lists, in canonical order, each such object by its
//   bounds and every other shape by its own, in every cell they meet (clamped to the edge
//   cells); a query visits each once, in the first cell it shares with the query's bounds,
//   and an object's tree leads it through the nodes whose bounds meet its own to its
//   shapes. Every shape is tested after a bounds check (the AABB early reject that
//   p6-flight-core 1.7 asked for), so a query tests exactly the shapes whose bounds meet
//   its own, however it finds them, and results are in canonical order. A sparse object
//   (S04's patch of long, crossing strips) stays in the grid, where its tree would visit
//   more nodes than the grid walks shapes. Runtime objects are checked by their bounds
//   first.
// - The house's queries (p6-world-query, D-087: the step inside Z01's room): a cell's list holds each
//   item's bounds beside it; a small query (each side of its bounds at most 1 m: a drone's part, a fiber
//   node, a rotor's ray) tests the items of a region that holds it (RegionCache, one of the world's, held by the query
//   alone while it runs), not the cells; the ground is skipped where every core end is above it by more than the margin (AboveGround);
//   and a still capsule's box clearance is taken once (ShapeMath.Sweep). Each tests exactly the shapes
//   the grid walk tests, or proves the skipped one gives none, so every result keeps its bits.
// - Wires for physics (p7d-tether 1.2): StaticContacts and Raycast skip every wire under QueryFilter.NoWires;
//   WiresNear, the conductors' envelope index, their ports and ends are MapWorldWires.cs.
// - Snag records for the fiber (p7d-tether 1.3): SnagsNear and its index are MapWorldSnags.cs.
// - The fiber's query cost (w3-farmland-ground 2.1): StaticContacts leaves the ground out under QueryFilter.NoGround, and
//   ShapeContact gives its contact for one shape alone.
// - The fiber over the ground (w3-farmland-ground 2.5): StaticContacts and Raycast answer the ground alone under
//   QueryFilter.GroundOnly (its plane or terrain, a step's faces included): the unfiltered query's ground contact, and
//   a ray's own entry into the ground.
// - A long reach's corridor (w3-farmland-ground 2.1): a reach of more than Corridor cells walks only the cells its sweep's hull
//   reaches within the pad, row by row, as the terrain's does; the same contacts.
// - A still core's clip (w9 step budget): for a capsule that does not move (the fiber's segments) an item, a tree node or a
//   shape is tested only where its bounds also come within the pad of the core's segment (Meets), not merely meet the
//   reach's box, which a long diagonal segment fills with shapes far from it; the same contacts (the pilot's line laid over
//   the farmland ruin's 7,016 boxes: its queries 31 % faster).
// - Ids: materials are the names given at load (physics_materials.json's rows in file
//   order, 1 … n); surfaces are S01–S13 (SurfaceIds, 1 … 13).
// - Identity (design 6): FNV-1a over the placement file, every referenced .assetmeta.json
//   (by path, ordinal order) and the material names, CRLF read as LF; QueryVersion
//   beside it. Runtime objects are outside it (the log records them). A variant's micro
//   elements sidecar is covered through the SHA-256 its metadata names, which the loader
//   checks (MapWorldMicro.cs, with MicroDetailNear and Feature).
// Engine-free, allocation-free after loading, reentrant: queries change nothing.
// New in this change; its sweep, grid walk and wire chain follow refs/godot/main's
// Contacts.cs and WorldObjects.cs (8 m broadphase cells there, 2 m here; see ShapeMath).

using System;
using System.Threading;

namespace Fpv450.Sim.World
{
    public sealed partial class MapWorld : IWorldQuery
    {
        /// <summary>The index's cell side, m (design 4).</summary>
        public const double CellSize = 2.0;

        /// <summary>
        /// The ground surfaces S01–S13 (knowledge §7.2; tools/blender/lib/meta.py SURFACE_IDS): surface id i + 1 is
        /// SurfaceIds[i], so S04 belt_straw is 4. A metadata shape names one as "surface:&lt;id&gt;".
        /// </summary>
        public static readonly string[] SurfaceIds =
        {
            "meadow_sod", "dry_crust", "crater_spoil", "belt_straw", "belt_bare", "tilled", "burnt_field",
            "weeds", "yard_litter", "rubble", "asphalt", "concrete_slab", "dirt_track",
        };

        /// <summary>An object gets a tree above this many shapes; its leaves hold LeafSize; the queries' stack holds MaxDepth.</summary>
        private const int TreeShapes = 256, LeafSize = 4, MaxDepth = 48;

        /// <summary>
        /// A node of an object's tree: its prims' bounds; an inner node's first child is the next node and its second is
        /// Right; a leaf's prims are _leafPrims[First .. First + Count).
        /// </summary>
        private struct Node
        {
            public Bounds Box;
            public int Right, First, Count;
        }

        /// <summary>
        /// A cell's listed item with what the walk reads before it: shape i, or ~o for object o's tree, its bounds and the cell
        /// of their minimum corner. Contiguous per cell, so a walk past a building's boxes reads a cell's list and not each
        /// shape's whole record (the house's queries: the same tests in the same order).
        /// </summary>
        private struct CellItem
        {
            public Bounds Box;
            public int Item, CellX, CellZ;
        }

        /// <summary>A ground patch's footprint (BandCount 0) or a hole band (its centre line in _band, half its width, its instance).</summary>
        private struct Gap
        {
            public double X0, Z0, X1, Z1;
            public int BandFirst, BandCount;
            public double Radius;
            public int Instance;
        }

        private readonly string[] _materials; // id − 1
        private readonly ShapeGeometry _ground; // the plane; unused on a terrain
        private readonly Terrain _terrain;      // a map package's heightfield, the ground in the plane's place; null for the plane
        private readonly Prim[] _prims;        // the placed objects' shapes, object by object
        private readonly int[] _first;         // each placed object's first shape in _prims; one more entry, the end
        private readonly string[] _names;      // each placed object's variant
        private readonly Double3[] _wirePoints;
        private readonly double[] _wireAlong;  // length along its wire from the wire's first point, m
        private readonly double[] _wireProj;   // distance along its wire's chord (AxisY) from the first point, m, rising
        private readonly double _gridX, _gridZ;
        private readonly int _nx, _nz;
        private readonly int[] _cellStart;             // per cell, row-major from (_gridX, _gridZ), its first item in _cellItems
        private readonly CellItem[] _cellItems;
        private readonly Bounds[] _objBox;             // a tree object's bounds (its root's)
        private readonly int[] _objCellX, _objCellZ;   // the cell of a tree object's bounds' minimum corner
        private readonly int[] _objRoot;               // each object's root node; -1 for none (its shapes are in the grid)
        private readonly Node[] _nodes;
        private readonly int[] _leafPrims;             // the trees' prims, leaf by leaf
        private readonly Bounds[] _leafBox;            // their bounds, beside them
        private readonly Gap[] _gaps;
        private readonly XZ[] _band;
        private readonly int[] _gapStart, _gapItems;

        private Prim[] _runtime = new Prim[8];
        private int _runtimeCount;
        private int[] _runtimeFirst = new int[4];
        private Bounds[] _runtimeBox = new Bounds[4];
        private string[] _runtimeNames = new string[4];
        private int _runtimeObjects;

        public ulong ContentHash { get; }

        public int QueryVersion => WorldHash.QueryVersion;

        /// <summary>The map's id (the file's "map").</summary>
        public string MapId { get; }

        /// <summary>The placed objects' count: runtime objects get the ids from here on.</summary>
        public int PlacedObjects => _names.Length;

        /// <summary>The map's start points (WLD-08, D-022), in the file's order.</summary>
        public StartPoint[] StartPoints { get; }

        /// <summary>A terrain's steps (its step lines' walls, by run; Terrain), empty on a plane.</summary>
        public TerrainStep[] TerrainSteps => _terrain == null ? Array.Empty<TerrainStep>() : (TerrainStep[])_terrain.Steps.Clone();

        // ---- SampleGround ------------------------------------------------------------------------------------------

        public void SampleGround(ReadOnlySpan<XZ> points, Span<GroundSample> results)
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (InGap(points[i].X, points[i].Z))
                    results[i] = new GroundSample { Height = double.NegativeInfinity, Normal = new Double3(0, 1, 0), Surface = WorldIds.NoSurface, Flags = GroundFlags.Hole };
                else if (_terrain != null)
                    _terrain.Sample(points[i].X, points[i].Z, out results[i]);
                else
                    results[i] = new GroundSample { Height = _ground.Center.Y, Normal = _ground.AxisY, Surface = _ground.Surface, Flags = GroundFlags.None };
            }
        }

        /// <summary>Whether (x, z) lies over a ground patch or inside a hole band (closed: an edge belongs to it).</summary>
        private bool InGap(double x, double z)
        {
            int cell = CellZ(z) * _nx + CellX(x);
            for (int k = _gapStart[cell]; k < _gapStart[cell + 1]; k++)
            {
                ref readonly Gap g = ref _gaps[_gapItems[k]];
                if (!InGapBox(g, x, z))
                    continue;
                if (g.BandCount == 0 || InBand(g, x, z))
                    return true;
            }
            return false;
        }

        private static bool InGapBox(in Gap g, double x, double z) => x >= g.X0 && x <= g.X1 && z >= g.Z0 && z <= g.Z1;

        /// <summary>Whether (x, z) lies within a band's half width of its centre line (closed).</summary>
        private bool InBand(in Gap g, double x, double z)
        {
            double rr = g.Radius * g.Radius;
            for (int i = g.BandFirst; i < g.BandFirst + g.BandCount - 1; i++)
            {
                XZ a = _band[i], b = _band[i + 1];
                double dx = b.X - a.X, dz = b.Z - a.Z, px = x - a.X, pz = z - a.Z, dd = dx * dx + dz * dz;
                double t = dd > 0 ? (px * dx + pz * dz) / dd : 0;
                t = t > 0 ? t < 1 ? t : 1 : 0;
                double ex = px - dx * t, ez = pz - dz * t;
                if (ex * ex + ez * ez <= rr)
                    return true;
            }
            return false;
        }

        // ---- StaticContacts ----------------------------------------------------------------------------------------

        public int StaticContacts(in Capsule previous, in Capsule current, double margin, Span<StaticContact> results,
            QueryFilter filter = QueryFilter.None)
        {
            bool noWires = (filter & QueryFilter.NoWires) != 0;
            double pad = current.Radius + margin;
            Bounds reach = Bounds.Of(previous.A, previous.B, pad).Union(Bounds.Of(current.A, current.B, pad));
            double speed = DetMath.Max((current.A - previous.A).Length(), (current.B - previous.B).Length());
            int count = 0;
            // The ground answers only where its contact point lies outside every patch and band (W3: per contact point).
            Near near;
            double time;
            bool ground = (filter & QueryFilter.NoGround) == 0; // NoGround: the fiber's queries (w3-farmland-ground 2.1)
            if (ground && _terrain != null)
            {
                if (_terrain.Sweep(previous, current, margin, speed, reach, out near, out time, out byte soil) && !InGap(near.Point.X, near.Point.Z))
                    ShapeMath.Insert(results, ref count, ContactOf(near, time, WorldIds.Ground, 0, new ShapeGeometry { Surface = soil }));
            }
            else if (ground && _terrain == null && !AboveGround(previous, current, margin) && ShapeMath.Sweep(_ground, previous, current, margin, speed, out near, out time)
                && !InGap(near.Point.X, near.Point.Z))
                ShapeMath.Insert(results, ref count, ContactOf(near, time, WorldIds.Ground, 0, _ground));
            if ((filter & QueryFilter.GroundOnly) != 0)
                return count; // the ground alone (w3-farmland-ground 2.5)

            Span<int> stack = stackalloc int[MaxDepth + 2];
            // A still core (the fiber's queries): bounds its segment cannot come within the pad of hold no contact, so an item
            // whose bounds meet the reach is also clipped against the segment (Meets; a long segment's reach holds many far shapes).
            // A core no longer than the pad gains nothing over the reach's box, and skips the clip.
            double grow = (pad > 0 ? pad : 0) + CullSlack;
            Double3 core = current.B - current.A;
            bool still = ShapeMath.Still(previous, current) && Double3.Dot(core, core) > grow * grow;
            RegionCache cached = Region(reach, out int entry);
            if (cached != null)
            {
                // The region's items: every item whose bounds meet the reach is among them (the region holds the reach).
                for (int k = entry * RegionCache.Capacity, end = k + cached.Count[entry]; k < end; k++)
                    if (Meets(cached.Items[k].Box, reach, still, current, grow))
                        SweepItem(cached.Items[k].Item, stack, previous, current, margin, speed, reach, still, grow, noWires, results, ref count);
                Give(cached);
            }
            else
            {
                CellRange(reach, out int x0, out int x1, out int z0, out int z1);
                // A long reach walks only its corridor (w3-farmland-ground 2.1): row by row, the cells the sweep's four core
                // ends' hull in x–z reaches within the pad (and CorridorSlack). Every core pose of the sweep lies in that hull,
                // so a shape that can be within the margin meets the corridor; one only in the bounds' corners never could, and
                // the contacts go in in canonical order whatever visits them. An item is visited once, in the first corridor
                // cell (row by row) its own cells share, as the plain walk visits it in the first cell its cells share with the
                // bounds.
                bool corridor = (x1 - x0 + 1) * (z1 - z0 + 1) > Corridor;
                Span<int> rows = corridor ? stackalloc int[2 * (z1 - z0 + 1)] : Span<int>.Empty;
                if (corridor)
                    CorridorRows(previous, current, pad, reach, x0, x1, z0, z1, rows);
                for (int cz = z0; cz <= z1; cz++)
                {
                    int a = corridor ? rows[2 * (cz - z0)] : x0, b = corridor ? rows[2 * (cz - z0) + 1] : x1;
                    for (int cx = a; cx <= b; cx++)
                    {
                        int cell = cz * _nx + cx;
                        for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                        {
                            ref readonly CellItem e = ref _cellItems[k];
                            bool first = corridor ? FirstInCorridor(e, rows, z0, z1, cx, cz)
                                : (e.CellX > x0 ? e.CellX : x0) == cx && (e.CellZ > z0 ? e.CellZ : z0) == cz;
                            if (first && Meets(e.Box, reach, still, current, grow))
                                SweepItem(e.Item, stack, previous, current, margin, speed, reach, still, grow, noWires, results, ref count);
                        }
                    }
                }
            }
            for (int r = 0; r < _runtimeObjects; r++)
            {
                if (!_runtimeBox[r].Overlaps(reach))
                    continue;
                for (int k = _runtimeFirst[r], end = RuntimeEnd(r); k < end; k++)
                {
                    ref readonly Prim p = ref _runtime[k];
                    if (p.Box.Overlaps(reach) && ShapeMath.Sweep(new PrimClosest(_runtime, k), previous, current, margin, speed, out near, out time))
                        ShapeMath.Insert(results, ref count, ContactOf(near, time, p.Object, p.Shape, p.Geometry));
                }
            }
            return count;
        }

        /// <summary>
        /// StaticContacts' contact for one placed or runtime shape: the same bounds check against the query's reach and the
        /// same sweep (SweepPrim; a runtime prim's two lines), so the same bits. False for the ground, a wire and a pair that
        /// does not exist (w3-farmland-ground 2.1).
        /// </summary>
        public bool ShapeContact(int obj, int shape, in Capsule previous, in Capsule current, double margin, out StaticContact contact)
        {
            contact = default;
            Prim[] prims;
            int k, placed = _names.Length, r = obj - placed;
            if (obj >= 0 && obj < placed && shape >= 0 && _first[obj] + shape < _first[obj + 1])
            {
                prims = _prims;
                k = _first[obj] + shape;
            }
            else if (r >= 0 && r < _runtimeObjects && shape >= 0 && _runtimeFirst[r] + shape < RuntimeEnd(r))
            {
                prims = _runtime;
                k = _runtimeFirst[r] + shape;
            }
            else
                return false;
            ref readonly Prim p = ref prims[k];
            if (p.Geometry.Kind == ShapeKind.Wire)
                return false;
            double pad = current.Radius + margin;
            Bounds reach = Bounds.Of(previous.A, previous.B, pad).Union(Bounds.Of(current.A, current.B, pad));
            if (!p.Box.Overlaps(reach))
                return false;
            double speed = DetMath.Max((current.A - previous.A).Length(), (current.B - previous.B).Length());
            if (!ShapeMath.Sweep(new PrimClosest(prims, k), previous, current, margin, speed, out Near near, out double time))
                return false;
            contact = ContactOf(near, time, p.Object, p.Shape, p.Geometry);
            return true;
        }

        /// <summary>
        /// Whether every core end of both poses lies higher above the ground's plane than its radius, the margin and 2 µm,
        /// so its sweep finds no contact: the ground is level (its AxisY (0, 1, 0), the loader's), so the sweep's every
        /// distance to it, at its current pose and in its separating-plane bound, is an end's y less the plane's less the
        /// radius, these same differences (a dot with (0, 1, 0) adds only zeros), and over TouchDistance + ClearSlack and
        /// the margin they prove the plane apart and the current pose beyond the margin (ShapeMath.Sweep). The same answer
        /// without the sweep (finite coordinates): a drone or a line in a room is far above the plane.
        /// </summary>
        private bool AboveGround(in Capsule previous, in Capsule current, double margin)
        {
            double y = _ground.Center.Y, r = current.Radius, above = (margin > 0 ? margin : 0) + 2e-6;
            return previous.A.Y - y - r > above && previous.B.Y - y - r > above && current.A.Y - y - r > above && current.B.Y - y - r > above;
        }

        /// <summary>A cell item's sweeps whose bounds meet the reach (Meets): shape i's, or those of object ~i's tree (SweepPrim).</summary>
        private void SweepItem(int item, Span<int> stack, in Capsule previous, in Capsule current, double margin, double speed, in Bounds reach,
            bool still, double grow, bool noWires, Span<StaticContact> results, ref int count)
        {
            if (item >= 0)
            {
                SweepPrim(item, previous, current, margin, speed, reach, noWires, results, ref count);
                return;
            }
            int top = 0;
            stack[top++] = _objRoot[~item];
            while (top > 0)
            {
                int at = stack[--top];
                ref readonly Node node = ref _nodes[at];
                if (!Meets(node.Box, reach, still, current, grow))
                    continue;
                if (node.Count == 0)
                {
                    stack[top++] = node.Right;
                    stack[top++] = at + 1;
                    continue;
                }
                for (int m = node.First; m < node.First + node.Count; m++)
                    if (Meets(_leafBox[m], reach, still, current, grow))
                        SweepPrim(_leafPrims[m], previous, current, margin, speed, reach, noWires, results, ref count);
            }
        }

        /// <summary>
        /// The slack of a still core's clip (Meets), m (numerical: far above the rounding of the clip and of a shape's bounds a
        /// kilometre out, 1e-13 m, and of a closest approach, which a search only reads long).
        /// </summary>
        private const double CullSlack = 1e-6;

        /// <summary>
        /// Whether a query tests bounds `box`: they meet its reach and, for a still core (the fiber's segments), the core's
        /// segment comes within `grow` (the pad and CullSlack) of them (ShapeMath.SegmentMeets). Bounds the segment cannot come
        /// within the pad of hold no shape within the margin of the capsule (a shape lies within its bounds), and a still core
        /// has no first touch, so its sweep finds no contact there: every query gives the same contacts, in the same order, with
        /// the same bits, testing fewer shapes (w9 step budget).
        /// </summary>
        private static bool Meets(in Bounds box, in Bounds reach, bool still, in Capsule current, double grow) =>
            box.Overlaps(reach) && (!still || ShapeMath.SegmentMeets(current.A, current.B, box, grow));

        /// <summary>Placed shape i's sweep, its contact inserted in canonical order; none for a wire when noWires.</summary>
        private void SweepPrim(int i, in Capsule previous, in Capsule current, double margin, double speed, in Bounds reach, bool noWires,
            Span<StaticContact> results, ref int count)
        {
            ref readonly Prim p = ref _prims[i];
            bool hit;
            Near near = default;
            double time = 1;
            if (p.Geometry.Kind == ShapeKind.Wire)
            {
                if (noWires)
                    return;
                ShapeMath.WireRange(_wireProj, p.WireFirst, p.WireCount, _wirePoints[p.WireFirst], p.Geometry.AxisY, p.Geometry.Radius, reach,
                    out int lo, out int hi);
                hit = lo <= hi && ShapeMath.Sweep(new WireChain(_wirePoints, _wireAlong, p.WireFirst, p.WireCount, p.Geometry.Radius, lo, hi, reach),
                    previous, current, margin, speed, out near, out time);
            }
            else
                hit = ShapeMath.Sweep(new PrimClosest(_prims, i), previous, current, margin, speed, out near, out time);
            if (hit)
                ShapeMath.Insert(results, ref count, ContactOf(near, time, p.Object, p.Shape, p.Geometry));
        }

        private static StaticContact ContactOf(in Near near, double time, int obj, int shape, in ShapeGeometry s) => new StaticContact
        {
            Point = near.Point,
            Normal = near.Normal,
            Distance = near.Distance,
            Object = obj,
            Shape = shape,
            Material = s.Material,
            Surface = s.Surface,
            WireParam = near.WireParam,
            Time = time,
        };

        // ---- Raycast -----------------------------------------------------------------------------------------------

        public void Raycast(ReadOnlySpan<Ray> rays, double maxDistance, Span<RayHit> hits, QueryFilter filter = QueryFilter.None)
        {
            bool noWires = (filter & QueryFilter.NoWires) != 0, groundOnly = (filter & QueryFilter.GroundOnly) != 0;
            for (int i = 0; i < rays.Length; i++)
                hits[i] = Cast(rays[i], maxDistance, noWires, groundOnly);
        }

        private RayHit Cast(in Ray ray, double maxDistance, bool noWires, bool groundOnly)
        {
            var hit = new RayHit { Distance = double.PositiveInfinity, Object = WorldIds.Ground };
            Double3 o = ray.Origin, d = ShapeMath.Unit(ray.Direction);
            Bounds reach = Bounds.Of(o, o + d * maxDistance, 0);
            double best = maxDistance;
            Double3 normal = default;
            bool found = false;
            double t = double.PositiveInfinity;
            Double3 n = default;
            // The ground from above only, and never over a patch or a band: the ray goes on to the shapes there.
            byte soil = _ground.Surface;
            if (_terrain == null)
                ShapeMath.RayPrim(_ground, o, d, ref t, ref n);
            else if (!_terrain.Ray(o, d, best, out t, out n, out soil))
                t = double.PositiveInfinity;
            if (t <= best)
            {
                Double3 at = o + d * t;
                if (!InGap(at.X, at.Z))
                {
                    found = true;
                    best = t;
                    normal = n;
                    hit.Surface = soil;
                }
            }
            if (groundOnly)
                return Hit(hit, found, o, d, best, normal);

            Span<int> stack = stackalloc int[MaxDepth + 2];
            RegionCache cached = Region(reach, out int entry);
            if (cached != null)
            {
                // The region's items (StaticContacts); Take keeps the first in canonical order on a tie, whatever the order.
                for (int k = entry * RegionCache.Capacity, end = k + cached.Count[entry]; k < end; k++)
                    if (cached.Items[k].Box.Overlaps(reach))
                        RayItem(cached.Items[k].Item, stack, o, d, reach, noWires, ref found, ref best, ref normal, ref hit);
                Give(cached);
            }
            else
            {
                CellRange(reach, out int x0, out int x1, out int z0, out int z1);
                for (int cz = z0; cz <= z1; cz++)
                {
                    for (int cx = x0; cx <= x1; cx++)
                    {
                        int cell = cz * _nx + cx;
                        for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                        {
                            ref readonly CellItem e = ref _cellItems[k];
                            if ((e.CellX > x0 ? e.CellX : x0) == cx && (e.CellZ > z0 ? e.CellZ : z0) == cz && e.Box.Overlaps(reach))
                                RayItem(e.Item, stack, o, d, reach, noWires, ref found, ref best, ref normal, ref hit);
                        }
                    }
                }
            }
            for (int r = 0; r < _runtimeObjects; r++)
            {
                if (!_runtimeBox[r].Overlaps(reach))
                    continue;
                for (int k = _runtimeFirst[r], end = RuntimeEnd(r); k < end; k++)
                {
                    ref readonly Prim p = ref _runtime[k];
                    if (!p.Box.Overlaps(reach))
                        continue;
                    t = double.PositiveInfinity;
                    ShapeMath.RayPrim(p.Geometry, o, d, ref t, ref n);
                    Take(p, t, n, ref found, ref best, ref normal, ref hit);
                }
            }
            return Hit(hit, found, o, d, best, normal);
        }

        private static RayHit Hit(RayHit hit, bool found, Double3 o, Double3 d, double best, Double3 normal)
        {
            if (found)
            {
                hit.Distance = best;
                hit.Point = o + d * best;
                hit.Normal = normal;
            }
            return hit;
        }

        /// <summary>A cell item's entries whose bounds meet the reach: shape i's, or those of object ~i's tree (RayPrim).</summary>
        private void RayItem(int item, Span<int> stack, Double3 o, Double3 d, in Bounds reach, bool noWires, ref bool found, ref double best,
            ref Double3 normal, ref RayHit hit)
        {
            if (item >= 0)
            {
                RayPrim(item, o, d, reach, noWires, ref found, ref best, ref normal, ref hit);
                return;
            }
            int top = 0;
            stack[top++] = _objRoot[~item];
            while (top > 0)
            {
                int at = stack[--top];
                ref readonly Node node = ref _nodes[at];
                if (!node.Box.Overlaps(reach))
                    continue;
                if (node.Count == 0)
                {
                    stack[top++] = node.Right;
                    stack[top++] = at + 1;
                    continue;
                }
                for (int m = node.First; m < node.First + node.Count; m++)
                    if (_leafBox[m].Overlaps(reach))
                        RayPrim(_leafPrims[m], o, d, reach, noWires, ref found, ref best, ref normal, ref hit);
            }
        }

        /// <summary>Placed shape i's entry by the ray o + t·d, kept by Take; none for a wire when noWires.</summary>
        private void RayPrim(int i, Double3 o, Double3 d, in Bounds reach, bool noWires, ref bool found, ref double best, ref Double3 normal,
            ref RayHit hit)
        {
            ref readonly Prim p = ref _prims[i];
            double t = double.PositiveInfinity;
            Double3 n = default;
            if (p.Geometry.Kind == ShapeKind.Wire)
            {
                if (noWires)
                    return;
                ShapeMath.WireRange(_wireProj, p.WireFirst, p.WireCount, _wirePoints[p.WireFirst], p.Geometry.AxisY, p.Geometry.Radius, reach,
                    out int lo, out int hi);
                if (lo <= hi)
                    ShapeMath.WireRay(new WireChain(_wirePoints, _wireAlong, p.WireFirst, p.WireCount, p.Geometry.Radius, lo, hi, reach), o, d, ref t, ref n);
            }
            else
                ShapeMath.RayPrim(p.Geometry, o, d, ref t, ref n);
            Take(p, t, n, ref found, ref best, ref normal, ref hit);
        }

        /// <summary>Keeps a nearer entry; a tie keeps the first in canonical order (the ground, then object, then shape).</summary>
        private static void Take(in Prim p, double t, Double3 n, ref bool found, ref double best, ref Double3 normal, ref RayHit hit)
        {
            if (!(t <= best))
                return;
            // t == best with a hit already found is a tie: the ground (object −1) or the earlier (object, shape) stays.
            if (found && !(t < best) && (hit.Object == WorldIds.Ground || p.Object > hit.Object || p.Object == hit.Object && p.Shape >= hit.Shape))
                return;
            found = true;
            best = t;
            normal = n;
            hit.Object = p.Object;
            hit.Shape = p.Shape;
            hit.Material = p.Geometry.Material;
            hit.Surface = p.Geometry.Surface;
        }

        // ---- Geometry, runtime objects and names -------------------------------------------------------------------

        public bool Geometry(int obj, int shape, out ShapeGeometry geometry)
        {
            if (obj == WorldIds.Ground && shape == 0 && _terrain == null)
            {
                geometry = _ground;
                return true;
            }
            int placed = _names.Length;
            if (obj >= 0 && obj < placed && shape >= 0 && _first[obj] + shape < _first[obj + 1])
            {
                geometry = _prims[_first[obj] + shape].Geometry;
                return true;
            }
            int r = obj - placed;
            if (r >= 0 && r < _runtimeObjects && shape >= 0 && _runtimeFirst[r] + shape < RuntimeEnd(r))
            {
                geometry = _runtime[_runtimeFirst[r] + shape].Geometry;
                return true;
            }
            geometry = default;
            return false;
        }

        /// <summary>
        /// A placed wire's chain in world space (its 0.5 m point list, review-physics W2), or an empty span for any other
        /// (object, shape). WireParam p lies at length p × (the chain's length) along it.
        /// </summary>
        public ReadOnlySpan<Double3> WirePoints(int obj, int shape)
        {
            if (obj < 0 || obj >= _names.Length || shape < 0 || _first[obj] + shape >= _first[obj + 1])
                return ReadOnlySpan<Double3>.Empty;
            ref readonly Prim p = ref _prims[_first[obj] + shape];
            return p.Geometry.Kind == ShapeKind.Wire ? new ReadOnlySpan<Double3>(_wirePoints, p.WireFirst, p.WireCount) : ReadOnlySpan<Double3>.Empty;
        }

        public int AddObject(string name, ReadOnlySpan<ShapeGeometry> shapes)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("a runtime object needs a name", nameof(name));
            for (int i = 0; i < shapes.Length; i++)
            {
                string problem = ShapeMath.RuntimeShapeProblem(shapes[i], _materials.Length, SurfaceIds.Length);
                if (problem != null)
                    throw new ArgumentException($"shape {i} {problem}", nameof(shapes));
            }
            int r = _runtimeObjects;
            if (r == _runtimeFirst.Length)
            {
                Array.Resize(ref _runtimeFirst, 2 * r);
                Array.Resize(ref _runtimeNames, 2 * r);
                Array.Resize(ref _runtimeBox, 2 * r);
            }
            _runtimeFirst[r] = _runtimeCount;
            _runtimeNames[r] = name;
            _runtimeBox[r] = Bounds.Empty;
            _runtimeObjects++;
            int obj = _names.Length + r;
            for (int i = 0; i < shapes.Length; i++)
            {
                if (_runtimeCount == _runtime.Length)
                    Array.Resize(ref _runtime, 2 * _runtimeCount);
                _runtime[_runtimeCount++] = new Prim { Geometry = shapes[i], Box = Bounds.OfShape(shapes[i]), Object = obj, Shape = i };
                _runtimeBox[r] = _runtimeBox[r].Union(_runtime[_runtimeCount - 1].Box);
            }
            return obj;
        }

        /// <summary>One past runtime object r's last prim.</summary>
        private int RuntimeEnd(int r) => r + 1 < _runtimeObjects ? _runtimeFirst[r + 1] : _runtimeCount;

        public void ResetRuntimeObjects()
        {
            _runtimeObjects = 0;
            _runtimeCount = 0;
        }

        /// <summary>
        /// This map for another flight flown at the same time: the same placed world (its arrays shared, never written after the
        /// load) with runtime objects and region caches of its own, none placed yet. A world's runtime objects serve one flight at
        /// a time (every FlightCore resets them and adds its own as it is built), so flights flown at once over one loaded map
        /// each take a view; its queries' answers are the map's, bit for bit. Load time: allocates.
        /// </summary>
        public MapWorld View()
        {
            var view = (MapWorld)MemberwiseClone();
            view._runtime = new Prim[8];
            view._runtimeCount = 0;
            view._runtimeFirst = new int[4];
            view._runtimeBox = new Bounds[4];
            view._runtimeNames = new string[4];
            view._runtimeObjects = 0;
            view._regions = new RegionCache[RegionCache.PerWorld];
            for (int k = 0; k < view._regions.Length; k++)
                view._regions[k] = new RegionCache(k);
            view._regionsShort = 0;
            return view;
        }

        public string ObjectName(int obj)
        {
            if (obj >= 0 && obj < _names.Length)
                return _names[obj];
            int r = obj - _names.Length;
            return r >= 0 && r < _runtimeObjects ? _runtimeNames[r] : null;
        }

        public string MaterialName(ushort material) =>
            material != WorldIds.NoMaterial && material <= _materials.Length ? _materials[material - 1] : null;

        public ushort MaterialId(string name)
        {
            for (int i = 0; i < _materials.Length; i++)
            {
                if (string.Equals(_materials[i], name, StringComparison.Ordinal))
                    return (ushort)(i + 1);
            }
            return WorldIds.NoMaterial;
        }

        public string SurfaceName(byte surface) =>
            surface != WorldIds.NoSurface && surface <= SurfaceIds.Length ? SurfaceIds[surface - 1] : null;

        /// <summary>The surface id of a name of SurfaceIds; NoSurface for any other.</summary>
        public static byte SurfaceId(string name)
        {
            for (int i = 0; i < SurfaceIds.Length; i++)
            {
                if (string.Equals(SurfaceIds[i], name, StringComparison.Ordinal))
                    return (byte)(i + 1);
            }
            return WorldIds.NoSurface;
        }

        // ---- The grid ----------------------------------------------------------------------------------------------

        /// <summary>
        /// A region (RegionCache) that holds a small reach (each side at most RegionCache.Reach), gathered from the grid on a
        /// miss over the reach grown by RegionCache.Grow on every side, in a cache this query holds alone until it gives it back
        /// (Give); null for a larger reach, for a region of more than RegionCache.Capacity items, or when every cache is in use
        /// (RegionsShort counts those): those walk the grid.
        /// </summary>
        private RegionCache Region(in Bounds reach, out int entry)
        {
            entry = -1;
            if (!(reach.Max.X - reach.Min.X <= RegionCache.Reach && reach.Max.Y - reach.Min.Y <= RegionCache.Reach
                && reach.Max.Z - reach.Min.Z <= RegionCache.Reach))
                return null;
            RegionCache c = Take();
            if (c == null)
                return null;
            for (int e = 0; e < RegionCache.Entries; e++)
            {
                if (c.World[e] == this && c.Region[e].Holds(reach))
                {
                    entry = e;
                    return c;
                }
            }
            int slot = c.Next, first = slot * RegionCache.Capacity, n = 0;
            var grow = new Double3(RegionCache.Grow, RegionCache.Grow, RegionCache.Grow);
            var region = new Bounds(reach.Min - grow, reach.Max + grow);
            c.World[slot] = null; // until it is whole
            CellRange(region, out int x0, out int x1, out int z0, out int z1);
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    int cell = cz * _nx + cx;
                    for (int k = _cellStart[cell]; k < _cellStart[cell + 1]; k++)
                    {
                        ref readonly CellItem e = ref _cellItems[k];
                        if ((e.CellX > x0 ? e.CellX : x0) != cx || (e.CellZ > z0 ? e.CellZ : z0) != cz || !e.Box.Overlaps(region))
                            continue;
                        if (n == RegionCache.Capacity)
                        {
                            Give(c);
                            return null;
                        }
                        c.Items[first + n++] = e;
                    }
                }
            }
            c.World[slot] = this;
            c.Region[slot] = region;
            c.Count[slot] = n;
            c.Next = slot + 1 < RegionCache.Entries ? slot + 1 : 0;
            entry = slot;
            return c;
        }

        // Monotone in x, so a box's cells and its points' cells agree; outside the extent the edge cell; NaN cell 0.
        private int CellX(double x)
        {
            double f = (x - _gridX) * (1 / CellSize);
            return f >= _nx - 1 ? _nx - 1 : f >= 0 ? (int)f : 0;
        }

        private int CellZ(double z)
        {
            double f = (z - _gridZ) * (1 / CellSize);
            return f >= _nz - 1 ? _nz - 1 : f >= 0 ? (int)f : 0;
        }

        private void CellRange(in Bounds b, out int x0, out int x1, out int z0, out int z1)
        {
            x0 = CellX(b.Min.X);
            x1 = CellX(b.Max.X);
            z0 = CellZ(b.Min.Z);
            z1 = CellZ(b.Max.Z);
        }

        /// <summary>A reach of more cells than this walks only its corridor (StaticContacts), as the terrain's does.</summary>
        private const int Corridor = 16;

        /// <summary>The corridor's slack beyond the pad, m (numerical: far above a cell edge's rounding a kilometre out).</summary>
        private const double CorridorSlack = 1e-6;

        /// <summary>
        /// Row cz's corridor cells [rows[2(cz − z0)], rows[2(cz − z0) + 1]] within [x0, x1] (none where the first is the
        /// greater): those the hull of the sweep's four core ends in x–z reaches within the pad, its row's z band grown by the
        /// pad too. An edge row holds everything beyond the grid on its side as well, so its band reaches to the bounds' side.
        /// </summary>
        private void CorridorRows(in Capsule previous, in Capsule current, double pad, in Bounds reach, int x0, int x1, int z0, int z1, Span<int> rows)
        {
            double grow = pad + CorridorSlack;
            for (int cz = z0; cz <= z1; cz++)
            {
                double za = (cz == 0 ? reach.Min.Z : _gridZ + cz * CellSize) - grow;
                double zb = (cz == _nz - 1 ? reach.Max.Z : _gridZ + (cz + 1) * CellSize) + grow;
                double xa = double.PositiveInfinity, xb = double.NegativeInfinity;
                TerrainSweep.Clip(previous.A, previous.B, za, zb, ref xa, ref xb);
                TerrainSweep.Clip(previous.A, current.A, za, zb, ref xa, ref xb);
                TerrainSweep.Clip(previous.A, current.B, za, zb, ref xa, ref xb);
                TerrainSweep.Clip(previous.B, current.A, za, zb, ref xa, ref xb);
                TerrainSweep.Clip(previous.B, current.B, za, zb, ref xa, ref xb);
                TerrainSweep.Clip(current.A, current.B, za, zb, ref xa, ref xb);
                int r = 2 * (cz - z0);
                if (!(xa <= xb))
                {
                    rows[r] = x1 + 1;
                    rows[r + 1] = x0;
                    continue;
                }
                int a = CellX(xa - grow), b = CellX(xb + grow);
                rows[r] = a > x0 ? a : x0;
                rows[r + 1] = b < x1 ? b : x1;
            }
        }

        /// <summary>Whether (cx, cz) is the first corridor cell, row by row, that item e's own cells share.</summary>
        private bool FirstInCorridor(in CellItem e, Span<int> rows, int z0, int z1, int cx, int cz)
        {
            int ex1 = CellX(e.Box.Max.X), ez1 = CellZ(e.Box.Max.Z);
            for (int r = e.CellZ > z0 ? e.CellZ : z0, end = ez1 < z1 ? ez1 : z1; r <= end; r++)
            {
                int a = rows[2 * (r - z0)], b = rows[2 * (r - z0) + 1];
                if (e.CellX > a) a = e.CellX;
                if (ex1 < b) b = ex1;
                if (a <= b) return a == cx && r == cz;
            }
            return false;
        }
    }

    public sealed partial class MapWorld
    {
        /// <summary>The world's region caches, made with it (MapWorldLoad.cs; a view's with the view); a slot is null while a query holds its cache.</summary>
        private RegionCache[] _regions;
        private long _regionsShort;

        /// <summary>
        /// The region caches a world loaded from now makes, enough for every thread to query at once: the host's thread policy
        /// sets it with itself (HostThreads.Current), 32 until then (the dev laptop's: twice its 16 logical processors).
        /// </summary>
        public static int RegionCaches = 32;

        /// <summary>
        /// Small queries that found every region cache in use and walked the grid instead: the same results, slower. Nonzero
        /// means more queries ran at once than the world has caches (RegionCache.PerWorld): a step's budget is at risk, so a test
        /// or a bench that sees it fails.
        /// </summary>
        public long RegionsShort => Interlocked.Read(ref _regionsShort);

        /// <summary>
        /// A free cache, taken out of its slot so no other query can use it; first from the calling thread's own slot, so a
        /// thread finds its last regions again. Null when every cache is in use. Allocates nothing.
        /// </summary>
        private RegionCache Take()
        {
            int n = _regions.Length, s = Environment.CurrentManagedThreadId % n;
            for (int i = 0; i < n; i++, s = s + 1 < n ? s + 1 : 0)
            {
                RegionCache c = Interlocked.Exchange(ref _regions[s], null);
                if (c != null)
                    return c;
            }
            Interlocked.Increment(ref _regionsShort);
            return null;
        }

        /// <summary>Puts back a cache Take gave, its writes visible to whichever query takes it next.</summary>
        private void Give(RegionCache c) => Volatile.Write(ref _regions[c.Slot], c);

        /// <summary>
        /// A query's last few regions of the grid, each with the cell items whose bounds meet it (the house's queries). A
        /// drone's parts and the fiber's nodes ask many small queries a step in one region, beside a building whose cells list
        /// a score of boxes each: a query whose reach a region holds tests the region's few items instead of walking the cells.
        /// Every item whose bounds meet the reach meets the region, so a query tests exactly the shapes it tests walking the
        /// grid, and its results are the same bits (StaticContacts inserts in canonical order whatever the order of its
        /// tests), whichever cache serves it. The world makes PerWorld of them as it loads; a query holds one alone while it runs
        /// (Take, Give), so queries stay reentrant and callable from any thread, and no query ever allocates one (a thread's
        /// first small query made a [ThreadStatic] one, 17 KB, mid-flight on the flight thread: night-region-cache). It holds
        /// no runtime objects, which are checked apart.
        /// </summary>
        private sealed class RegionCache
        {
            /// <summary>Caches a world makes as it loads (RegionCaches).</summary>
            public static int PerWorld => RegionCaches;
            /// <summary>Its slot in the world's _regions.</summary>
            public readonly int Slot;
            public RegionCache(int slot) => Slot = slot;

            /// <summary>Regions kept; items a region holds at most; a reach's largest side to use one, and a region's growth on every side, m.</summary>
            public const int Entries = 8, Capacity = 32;
            public const double Reach = 1.0, Grow = 0.5;
            public readonly MapWorld[] World = new MapWorld[Entries];
            public readonly Bounds[] Region = new Bounds[Entries];
            public readonly int[] Count = new int[Entries];
            public readonly CellItem[] Items = new CellItem[Entries * Capacity];
            public int Next;
        }
    }

    /// <summary>A start point of the map (its placement file's start_points): where a flight begins.</summary>
    public readonly struct StartPoint
    {
        public readonly string Id;
        /// <summary>On the ground, m.</summary>
        public readonly Double3 Position;
        /// <summary>D-019's yaw: positive turns north towards east, degrees.</summary>
        public readonly double HeadingDeg;
        /// <summary>Take-off with the legs on (from the ground) or off (from the launch stand, D-022).</summary>
        public readonly bool LegsOn;
        /// <summary>The launch stand stands here.</summary>
        public readonly bool Stand;

        public StartPoint(string id, Double3 position, double headingDeg, bool legsOn, bool stand)
        {
            Id = id;
            Position = position;
            HeadingDeg = headingDeg;
            LegsOn = legsOn;
            Stand = stand;
        }
    }
}
