// MapWorld's loader (p6-world-query-gallery task 1.4): a placement file in the form of
// p6-test-range design 7 ("fpv450-placements" v1, frame "unity-lh-yup") and the
// .assetmeta.json of each variant it places (asset-pipeline, frame "unity-lh-yup",
// metres) become world-space shapes, the ground's gaps, the 2 m grid and the content
// hash. The data is already in Unity's frame, so nothing is flipped (IWorldQuery, Frame).
// - A row's pose: world = position + R(yaw) · local, R(yaw) Unity's Quaternion.Euler(0,
//   yaw, 0) = (0, sin(yaw/2), 0, cos(yaw/2)); a shape's axes are R(yaw)·rotation applied
//   to its local axes (the rotation normalised first). Sines by DetMath.SinCos.
// - box size → half extents; capsule height (Unity's, end to end) → HalfLength = height/2
//   − radius (0 at least); cylinder height → HalfLength = height/2.
// - A wire's points in order make its chain, which must advance along its chord (end to
//   end) at every point; Geometry gives the chord: Center its midpoint, AxisY along it,
//   SpanA and SpanB its ends, Sag the record's, Radius half the diameter.
// - The ground record: the plane, each patch footprint ([xmin, zmin, xmax, zmax]) and each
//   band (centre line, band width); their cells are listed like the objects'.
// - The broad phase: an object of more than TreeShapes shapes gets a tree over their bounds
//   (BuildTree) and is listed in the 2 m grid's cells by its bounds; every other object's
//   shapes are listed there each by its own.
// - Each variant's wind volumes placed at its rows' poses, and each row's group, for the wind (MapWorldWind.cs); and
//   each hole band's cut record, derived from its row's metadata (MapWorldWind.cs, the cut records).
// - Each variant's wire records' other fields and its ports, and each placed conductor's ends, neighbours and envelope
//   (MapWorldWires.cs, with WiresNear); a row's class names its ports' fitting.
// - Each variant's micro elements (its sidecar, checked against the metadata's SHA-256) and ground features, and each
//   row's pose for them (MapWorldMicro.cs). A hole band names its instance.
// - Each variant's snag records, which its wires' edge radii read too, and their placements (MapWorldSnags.cs, with
//   SnagsNear).
// - A map package (w3-farmland-ground 1.1): its map.json's tiles become the terrain (Terrain.cs), the ground in the plane's
//   place; the object grid lies on its map's rectangle (map_rect_m).
// - A map package's objects (w3-farmland-ground 1.2): its placements.json ("fpv450-map-placements" v1, checked against
//   map.json's SHA-256) names each row's kind and variant, its position, Unity's quaternion and its scale per axis. Its
//   metadata is ModelsRoot/<class>/<asset>/<variant>.assetmeta.json, the class and asset from the vendor lists (VendorPlants,
//   W4a's; VendorRuins, W4b's). A row's pose is Unity's TRS: world = position + R·(scale ⊙ local), R the
//   quaternion normalised, its every product + − × only (Quat.Rotate). A row mirrored in x (scale x < 0) takes its variant's
//   _mirrored twin, whose metadata carries the mirror (W4b design §2). A scaled row (the trees and bushes: (w, h, w)):
//   Scaled; its snag records' radii by w (MapWorldSnags.cs) and its wind volumes per axis (MapWorldWind.cs); it may have no
//   wires, ports, micro elements or features.
// - The files (r2-map-catalog 2.39): read through a host's reader (a file's text, its bytes, whether it exists, by path from
//   the data root); the path version is that reader over a folder, for the tools.
// Load time only: it allocates and throws FormatException naming the file and the field.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Fpv450.Sim.Flight;

namespace Fpv450.Sim.World
{
    public sealed partial class MapWorld
    {
        /// <summary>Where the variants' metadata live, from the repository root (a row's class/asset/variant below it).</summary>
        public const string ModelsRoot = "unity/Assets/_Project/Art/Models";

        /// <summary>The physics material table, from the repository root.</summary>
        public const string MaterialsFile = "assets-src/physics_materials.json";

        private const double HalfDegree = 3.141592653589793 / 360;

        /// <summary>A variant's shapes in its own frame, read once however often it is placed.</summary>
        private sealed class Meta
        {
            public string Text;
            public ShapeGeometry[] Shapes; // local: Center, Radius, HalfLength, HalfExtents, ids; AxisX holds nothing
            public Quat[] Rotations;
            public Double3[][] WirePoints;
            public double[] WireRadius, WireSag;
            public ushort[] WireMaterial;
            public WindRecord[] Wind;
            public Double3[] LevelGapCentre; // local: each level gap's vertices' mean (MapWorldWind.cs, the cut records)
            public double[] LevelGapNarrowest;
            public Micro Micro;
            public Lines Lines;
            public Snags Snags;
        }

        /// <summary>The vendor pieces' asset ids by variant (w3-farmland-ground 1.2): the plants' (W4a), the ruins' (W4b) and the
        /// track kit's and houses' (w20-hunter-track).</summary>
        public const string VendorPlants = "assets-src/vendor_plants.json", VendorRuins = "assets-src/vendor.json",
            VendorTrack = "assets-src/vendor_track.json";

        /// <summary>
        /// The map maps/&lt;mapId&gt;/ of the repository at `root`: the reader's Load below over the files under the root.
        /// `reads`, when given, is told each file the load reads, by its path from the root, before it reads it: what a player
        /// must carry (FlightWorlds.FarmlandFiles).
        /// </summary>
        public static MapWorld Load(string root, string mapId, Action<string> reads = null)
        {
            string At(string relative)
            {
                reads?.Invoke(relative);
                return Path.Combine(root, relative);
            }
            return Load(mapId, relative => File.ReadAllText(At(relative)), relative => File.ReadAllBytes(At(relative)),
                relative => File.Exists(Path.Combine(root, relative)));
        }

        /// <summary>
        /// The map maps/&lt;mapId&gt;/ through a host's reader (r2-map-catalog 2.39), with the material table: a map package (its
        /// map.json, the terrain, and its placements.json when map.json lists one, the vendor pieces' rows) or a placement
        /// file (placements.json) with its metadata. `readText` gives a file's text, `readBytes` its bytes and `exists`
        /// whether it is there, each by its path from the data root; nothing else is read, so a host can serve the files from
        /// a folder, an archive or a phone's package. The same bytes make the same world and content hash.
        /// </summary>
        public static MapWorld Load(string mapId, Func<string, string> readText, Func<string, byte[]> readBytes, Func<string, bool> exists)
        {
            string folder = "maps/" + mapId + "/";
            if (exists(folder + "map.json"))
            {
                string manifest = readText(folder + "map.json"); // Terrain.Load's reads
                var terrain = new Terrain(manifest, relative => readBytes(folder + relative));
                JsonNode files = DetJson.Parse(manifest).Member("files");
                if (files.Member("placements.json") == null) // a package of tiles alone (the tests' synthetic ones): no objects
                    return new MapWorld("{\"format\":\"fpv450-map-placements\",\"format_version\":1,\"map\":\"" + terrain.MapId
                        + "\",\"frame\":\"unity-lh-yup\",\"placements\":[]}", null, MaterialNames(readText(MaterialsFile)), terrain, manifest, null, null);
                byte[] placements = Terrain.Checked("placements.json", files, relative => readBytes(folder + relative), "map.json");
                StemField stems = ReadStems(manifest, relative => readBytes(folder + relative), () => readText(PlantNumbers));
                return new MapWorld(Encoding.UTF8.GetString(placements), model => readText(ModelsRoot + "/" + model), MaterialNames(readText(MaterialsFile)),
                    terrain, manifest, VendorAssets(readText(VendorPlants), readText(VendorRuins), readText(VendorTrack)), stems);
            }
            return new MapWorld(readText("maps/" + mapId + "/placements.json"), model => readText(ModelsRoot + "/" + model),
                MaterialNames(readText(MaterialsFile)));
        }

        /// <summary>
        /// Each vendor variant's "&lt;class&gt;/&lt;asset&gt;" from the vendor lists' "assets" (each {"class", "variants"}): a map
        /// package's rows name a variant only (W2's export). A variant listed twice is refused.
        /// </summary>
        public static Dictionary<string, string> VendorAssets(params string[] vendorJson)
        {
            var assets = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int f = 0; f < vendorJson.Length; f++)
            {
                string file = f == 0 ? VendorPlants : f == 1 ? VendorRuins : f == 2 ? VendorTrack : "vendor list " + f;
                JsonNode list = Need(DetJson.Parse(vendorJson[f]), "assets", JsonKind.Object, file);
                foreach (string asset in list.Keys)
                {
                    JsonNode a = list.Member(asset);
                    string klass = Text(a, "class", file + " " + asset);
                    foreach (JsonNode v in Need(a, "variants", JsonKind.Array, file + " " + asset).Items)
                    {
                        if (v.Kind != JsonKind.String)
                            throw new FormatException(file + " " + asset + ": a variant is a string");
                        if (assets.ContainsKey(v.Text))
                            throw new FormatException(file + " " + asset + ": variant " + v.Text + " is listed twice");
                        assets.Add(v.Text, klass + "/" + asset);
                    }
                }
            }
            return assets;
        }

        /// <summary>The names of physics_materials.json's rows in file order: material id i + 1 is name i.</summary>
        public static string[] MaterialNames(string physicsMaterialsJson)
        {
            JsonNode materials = DetJson.Parse(physicsMaterialsJson).Member("materials");
            if (materials == null || materials.Kind != JsonKind.Object)
                throw new FormatException(MaterialsFile + ": materials is missing or not an object");
            return materials.Keys.ToArray();
        }

        /// <summary>
        /// The world of a placement file. readModel returns the text of a variant's metadata by its path below
        /// ModelsRoot ("&lt;class&gt;/&lt;asset&gt;/&lt;variant&gt;.assetmeta.json"); materials are the material names, id i + 1 for
        /// name i (MaterialNames). Every material a shape or wire names must be among them.
        /// </summary>
        public MapWorld(string placementsJson, Func<string, string> readModel, string[] materials)
            : this(placementsJson, readModel, materials, null, null, null, null)
        {
        }

        /// <summary>
        /// The world of a placement file on its ground plane (`terrain` null), or of a map package's placements.json on its
        /// terrain (Terrain, from the package's manifest; `vendor` each row's variant's "&lt;class&gt;/&lt;asset&gt;", VendorAssets).
        /// On a terrain the file has no ground record, and the content hash continues over the manifest; with a stem field
        /// (ReadStems), over the plants' numbers last.
        /// </summary>
        private MapWorld(string placementsJson, Func<string, string> readModel, string[] materials, Terrain terrain, string manifest,
            Dictionary<string, string> vendor, StemField stems)
        {
            _terrain = terrain;
            _stems = stems;
            if (materials == null || materials.Length >= ushort.MaxValue)
                throw new ArgumentException("one to 65534 material names", nameof(materials));
            _materials = (string[])materials.Clone();
            var materialIds = new Dictionary<string, ushort>(StringComparer.Ordinal);
            for (int i = 0; i < _materials.Length; i++)
            {
                if (string.IsNullOrEmpty(_materials[i]) || materialIds.ContainsKey(_materials[i]))
                    throw new ArgumentException($"material names must be non-empty and unique: '{_materials[i]}'", nameof(materials));
                materialIds.Add(_materials[i], (ushort)(i + 1));
            }

            const string file = "placements.json";
            JsonNode root = DetJson.Parse(placementsJson);
            bool package = terrain != null; // a map package's rows (its README, Placements), else the test range's file
            string format = package ? "fpv450-map-placements" : "fpv450-placements";
            if (Text(root, "format", file) != format || Number(root, "format_version", file) != 1)
                throw new FormatException(file + ": not an " + format + " file of format_version 1");
            if (Text(root, "frame", file) != "unity-lh-yup")
                throw new FormatException(file + ": frame must be unity-lh-yup");
            MapId = Text(root, "map", file);
            if (package && MapId != terrain.MapId)
                throw new FormatException(file + ": map is not map.json's " + terrain.MapId);

            // The grid over the extent [xmin, zmin, xmax, zmax]: a package's map_rect_m (the objects' ground, D-091).
            double sizeX, sizeZ;
            if (package)
            {
                _gridX = terrain.MapX0;
                _gridZ = terrain.MapZ0;
                sizeX = terrain.MapX1 - _gridX;
                sizeZ = terrain.MapZ1 - _gridZ;
            }
            else
            {
                JsonNode extent = Need(root, "extent_m", JsonKind.Array, file);
                if (extent.Items.Count != 4)
                    throw new FormatException(file + ": extent_m is [xmin, zmin, xmax, zmax]");
                _gridX = Number(extent.Items[0], file + " extent_m");
                _gridZ = Number(extent.Items[1], file + " extent_m");
                sizeX = Number(extent.Items[2], file + " extent_m") - _gridX;
                sizeZ = Number(extent.Items[3], file + " extent_m") - _gridZ;
            }
            if (!(sizeX > 0 && sizeZ > 0 && sizeX <= 16384 && sizeZ <= 16384))
                throw new FormatException(file + ": extent_m must span 0 to 16 384 m each way");
            _nx = (int)(sizeX / CellSize) + (sizeX / CellSize > (int)(sizeX / CellSize) ? 1 : 0);
            _nz = (int)(sizeZ / CellSize) + (sizeZ / CellSize > (int)(sizeZ / CellSize) ? 1 : 0);

            // The instances, each variant's metadata read once.
            JsonNode instances = Need(root, package ? "placements" : "instances", JsonKind.Array, file);
            var metas = new Dictionary<string, Meta>(StringComparer.Ordinal);
            var rowMeta = new Meta[instances.Items.Count];
            var rowPosition = new Double3[rowMeta.Length];
            var rowRotation = new Quat[rowMeta.Length];
            var rowScale = new Double3[rowMeta.Length];
            var rowYawRad = new double[rowMeta.Length];
            var rowGroup = new string[rowMeta.Length];
            var rowClass = new string[rowMeta.Length];
            _names = new string[rowMeta.Length];
            int shapeCount = 0, wirePointCount = 0;
            for (int i = 0; i < rowMeta.Length; i++)
            {
                JsonNode row = instances.Items[i];
                string where = file + (package ? " placement " : " instance ") + i;
                if (Number(row, "id", where) != i)
                    throw new FormatException(where + ": id must be its index");
                string variant = Text(row, "variant", where), path;
                rowPosition[i] = Vector(row, "position_m", where);
                if (package)
                {
                    // Unity's TRS: world = position + R·(scale ⊙ local). A row mirrored in x (scale x < 0) is its variant's
                    // _mirrored twin, the mirror built into its metadata (W4b design §2), so it takes the scale's size only.
                    Double3 scale = Vector(row, "scale", where);
                    if (scale.X < 0)
                    {
                        variant += "_mirrored";
                        scale = new Double3(-scale.X, scale.Y, scale.Z);
                    }
                    if (!(scale.X > 0 && scale.Y > 0 && scale.Z > 0))
                        throw new FormatException(where + ": scale must be above 0 on each axis, but for x on a variant with a _mirrored twin");
                    if (!vendor.TryGetValue(variant, out string asset))
                        throw new FormatException(where + ": variant " + variant + " is in no vendor list (" + VendorPlants + ", " + VendorRuins + ", " + VendorTrack + ")");
                    rowClass[i] = asset.Substring(0, asset.IndexOf('/'));
                    path = asset + "/" + variant + ".assetmeta.json";
                    rowScale[i] = scale;
                    Quat q = rowRotation[i] = Rotation(Need(row, "rotation_xyzw", JsonKind.Array, where), where + " rotation_xyzw");
                    // A turn about the vertical only has its yaw (the wind's, D-019's sense); a tilted row has none.
                    rowYawRad[i] = q.X == 0 && q.Z == 0 ? 2 * DetMath.Atan2(q.Y, q.W) : double.NaN;
                }
                else
                {
                    rowClass[i] = Text(row, "class", where);
                    path = rowClass[i] + "/" + Text(row, "asset", where) + "/" + variant + ".assetmeta.json";
                    rowYawRad[i] = Number(row, "yaw_deg", where) * (2 * HalfDegree);
                    DetMath.SinCos(Number(row, "yaw_deg", where) * HalfDegree, out double sin, out double cos);
                    rowRotation[i] = new Quat(0, sin, 0, cos);
                    rowScale[i] = new Double3(1, 1, 1);
                    JsonNode group = row.Member("group");
                    rowGroup[i] = group != null && group.Kind == JsonKind.String ? group.Text : null;
                }
                if (!metas.TryGetValue(path, out Meta meta))
                {
                    meta = ParseMeta(path, readModel(path), materialIds, readModel);
                    metas.Add(path, meta);
                }
                rowMeta[i] = meta;
                if (!Unit(rowScale[i]) && (meta.WirePoints.Length > 0 || meta.Lines.PortPosition.Length > 0))
                    throw new FormatException(where + ": a scaled row's variant has no wires or ports");
                _names[i] = variant;
                shapeCount += meta.Shapes.Length + meta.WirePoints.Length;
                foreach (Double3[] points in meta.WirePoints)
                    wirePointCount += points.Length;
            }

            // Every shape and wire in world space, object by object.
            _prims = new Prim[shapeCount];
            _first = new int[rowMeta.Length + 1];
            _wirePoints = new Double3[wirePointCount];
            _wireAlong = new double[wirePointCount];
            _wireProj = new double[wirePointCount];
            int at = 0, wireAt = 0;
            for (int i = 0; i < rowMeta.Length; i++)
            {
                _first[i] = at;
                Meta meta = rowMeta[i];
                Double3 position = rowPosition[i];
                Quat rotation = rowRotation[i];
                for (int s = 0; s < meta.Shapes.Length; s++, at++)
                {
                    ShapeGeometry g = Unit(rowScale[i]) ? Turned(meta.Shapes[s], meta.Rotations[s], position, rotation)
                        : Scaled(meta.Shapes[s], meta.Rotations[s], position, rotation, rowScale[i], file + " placement " + i + " shape " + s);
                    _prims[at] = new Prim { Geometry = g, Box = Bounds.OfShape(g), Object = i, Shape = s };
                }
                for (int w = 0; w < meta.WirePoints.Length; w++, at++)
                {
                    _prims[at] = PlaceWire(meta, w, position, rotation, wireAt, i, meta.Shapes.Length + w, file + " instance " + i);
                    wireAt += meta.WirePoints[w].Length;
                }
            }
            _first[rowMeta.Length] = at;
            PlaceWind(rowMeta, rowPosition, rowRotation, rowYawRad, rowScale, rowGroup, file);

            // The ground: the plane (none on a terrain), the patches' footprints and the hole bands (a package has no record).
            JsonNode ground = package ? null : Need(root, "ground", JsonKind.Object, file);
            if (terrain == null)
            {
                JsonNode plane = Need(ground, "plane", JsonKind.Object, file + " ground");
                byte surface = SurfaceId(Text(plane, "surface", file + " ground.plane"));
                if (surface == WorldIds.NoSurface)
                    throw new FormatException(file + ": ground.plane.surface is not one of the thirteen surface ids");
                _ground = new ShapeGeometry
                {
                    Kind = ShapeKind.Plane,
                    Center = new Double3(0, Number(plane, "y_m", file + " ground.plane"), 0),
                    AxisX = new Double3(1, 0, 0),
                    AxisY = new Double3(0, 1, 0),
                    AxisZ = new Double3(0, 0, 1),
                    Material = WorldIds.NoMaterial,
                    Surface = surface,
                };
            }
            var gaps = new List<Gap>();
            var band = new List<XZ>();
            var cuts = new List<CutRecord>();
            foreach (JsonNode patch in package ? new List<JsonNode>() : Need(ground, "patches", JsonKind.Array, file + " ground").Items)
            {
                JsonNode r = Need(patch, "footprint_m", JsonKind.Array, file + " ground.patches");
                if (r.Items.Count != 4)
                    throw new FormatException(file + ": a patch's footprint_m is [xmin, zmin, xmax, zmax]");
                gaps.Add(new Gap
                {
                    X0 = Number(r.Items[0], file + " footprint_m"), Z0 = Number(r.Items[1], file + " footprint_m"),
                    X1 = Number(r.Items[2], file + " footprint_m"), Z1 = Number(r.Items[3], file + " footprint_m"),
                });
            }
            foreach (JsonNode hole in package ? new List<JsonNode>() : Need(ground, "holes", JsonKind.Array, file + " ground").Items)
            {
                string where = file + " ground.holes";
                double radius = 0.5 * Number(hole, "band_width_m", where);
                JsonNode line = Need(hole, "centre_line_m", JsonKind.Array, where);
                if (line.Items.Count < 2 || !(radius > 0))
                    throw new FormatException(where + ": a band needs two centre-line points and a width");
                var g = new Gap { BandFirst = band.Count, BandCount = line.Items.Count, Radius = radius, Instance = (int)Number(hole, "instance", where),
                    X0 = double.PositiveInfinity, Z0 = double.PositiveInfinity, X1 = double.NegativeInfinity, Z1 = double.NegativeInfinity };
                var centre = new Double3[line.Items.Count];
                for (int k = 0; k < centre.Length; k++)
                {
                    Double3 v = centre[k] = Vector(line.Items[k], where);
                    band.Add(new XZ(v.X, v.Z));
                    g.X0 = DetMath.Min(g.X0, v.X - radius);
                    g.Z0 = DetMath.Min(g.Z0, v.Z - radius);
                    g.X1 = DetMath.Max(g.X1, v.X + radius);
                    g.Z1 = DetMath.Max(g.Z1, v.Z + radius);
                }
                gaps.Add(g);
                cuts.Add(PlaceCut(hole, centre, radius, rowMeta, rowPosition, rowRotation, rowScale, where));
            }
            _gaps = gaps.ToArray();
            _band = band.ToArray();
            _cuts = cuts.ToArray();

            // The broad phase inside each dense object: its tree. Then the cells: the dense objects by their bounds (item ~o),
            // every other shape by its own (item i), gaps by their rectangles.
            var nodes = new List<Node>();
            var items = new List<int>();
            _leafPrims = new int[_prims.Length];
            _objRoot = new int[rowMeta.Length];
            _objBox = new Bounds[rowMeta.Length];
            _objCellX = new int[rowMeta.Length];
            _objCellZ = new int[rowMeta.Length];
            for (int i = 0; i < rowMeta.Length; i++)
            {
                _objRoot[i] = -1;
                if (_first[i + 1] - _first[i] > TreeShapes)
                {
                    for (int k = _first[i]; k < _first[i + 1]; k++)
                        _leafPrims[k] = k;
                    _objRoot[i] = BuildTree(nodes, _first[i], _first[i + 1] - _first[i], 0);
                    _objBox[i] = nodes[_objRoot[i]].Box;
                    _objCellX[i] = CellX(_objBox[i].Min.X);
                    _objCellZ[i] = CellZ(_objBox[i].Min.Z);
                    items.Add(~i);
                }
                else
                {
                    for (int k = _first[i]; k < _first[i + 1]; k++)
                        items.Add(k);
                }
            }
            _nodes = nodes.ToArray();
            int[] listed = items.ToArray();
            ListCells(listed.Length, k =>
            {
                int item = listed[k];
                if (item < 0)
                    return (_objCellX[~item], CellX(_objBox[~item].Max.X), _objCellZ[~item], CellZ(_objBox[~item].Max.Z));
                ref Prim p = ref _prims[item];
                p.CellX = CellX(p.Box.Min.X);
                p.CellZ = CellZ(p.Box.Min.Z);
                return (p.CellX, CellX(p.Box.Max.X), p.CellZ, CellZ(p.Box.Max.Z));
            }, out _cellStart, out int[] cellListed);
            _cellItems = new CellItem[cellListed.Length];
            for (int k = 0; k < cellListed.Length; k++)
            {
                int item = listed[cellListed[k]];
                _cellItems[k] = item < 0
                    ? new CellItem { Box = _objBox[~item], Item = item, CellX = _objCellX[~item], CellZ = _objCellZ[~item] }
                    : new CellItem { Box = _prims[item].Box, Item = item, CellX = _prims[item].CellX, CellZ = _prims[item].CellZ };
            }
            _leafBox = new Bounds[_leafPrims.Length];
            for (int k = 0; k < _leafPrims.Length; k++)
                _leafBox[k] = _prims[_leafPrims[k]].Box;
            _regions = new RegionCache[RegionCache.PerWorld]; // made now, so no query ever allocates one
            for (int k = 0; k < _regions.Length; k++)
                _regions[k] = new RegionCache(k);
            ListCells(_gaps.Length, k => (CellX(_gaps[k].X0), CellX(_gaps[k].X1), CellZ(_gaps[k].Z0), CellZ(_gaps[k].Z1)), out _gapStart, out _gapItems);
            PlaceMicro(rowMeta, rowPosition, rowRotation, rowScale);
            WorldBugs = PlaceWires(rowMeta, rowPosition, rowRotation, rowClass, file);
            PlaceSnags(rowMeta, file);

            // The start points.
            var starts = new List<StartPoint>();
            JsonNode startPoints = root.Member("start_points");
            if (startPoints != null)
            {
                foreach (JsonNode s in startPoints.Items)
                {
                    string where = file + " start_points";
                    string legs = Text(s, "legs", where);
                    if (legs != "on" && legs != "off")
                        throw new FormatException(where + ": legs is on or off");
                    JsonNode stand = Need(s, "stand", JsonKind.Bool, where);
                    starts.Add(new StartPoint(Text(s, "id", where), Vector(s, "position_m", where), Number(s, "heading_deg", where), legs == "on", stand.Bool));
                }
            }
            StartPoints = starts.ToArray();

            // The identity: the placement file, the terrain's manifest (its files' SHA-256 checked at load), each metadata file
            // by path, the material names.
            ulong hash = WorldHash.HashFile(WorldHash.Offset, Encoding.UTF8.GetBytes(placementsJson), true);
            if (terrain != null)
                hash = WorldHash.HashFile(hash, Encoding.UTF8.GetBytes(manifest), true);
            var paths = new List<string>(metas.Keys);
            paths.Sort(StringComparer.Ordinal);
            foreach (string path in paths)
                hash = WorldHash.HashFile(hash, Encoding.UTF8.GetBytes(metas[path].Text), true);
            hash = WorldHash.HashFile(hash, Encoding.UTF8.GetBytes("materials\n" + string.Join("\n", _materials)), true);
            if (stems != null) // the stem field's counts are under the manifest's SHA-256; its stems per instance are the plants' numbers
                hash = WorldHash.HashFile(hash, Encoding.UTF8.GetBytes(stems.NumbersText), true);
            ContentHash = hash;
        }

        /// <summary>A wire of `meta` placed at the row's pose (its scale 1): its points into the wire arrays from `wireAt`, and its shape.</summary>
        private Prim PlaceWire(Meta meta, int w, Double3 position, Quat rotation, int wireAt, int obj, int shape, string where)
        {
            Double3[] local = meta.WirePoints[w];
            double radius = meta.WireRadius[w];
            Double3 first = position + rotation.Rotate(local[0]), last = position + rotation.Rotate(local[local.Length - 1]);
            Double3 chord = last - first;
            double span = chord.Length();
            if (!(span > 0))
                throw new FormatException(where + $": wire {w} has no span");
            chord = chord * (1 / span);
            var box = Bounds.Of(first, first, radius);
            double along = 0;
            for (int k = 0; k < local.Length; k++)
            {
                Double3 p = position + rotation.Rotate(local[k]);
                if (k > 0)
                    along += (p - _wirePoints[wireAt + k - 1]).Length();
                _wirePoints[wireAt + k] = p;
                _wireAlong[wireAt + k] = along;
                _wireProj[wireAt + k] = Double3.Dot(p - first, chord);
                if (k > 0 && !(_wireProj[wireAt + k] > _wireProj[wireAt + k - 1]))
                    throw new FormatException(where + $": wire {w} turns back along its chord at point {k}");
                box = box.Union(Bounds.Of(p, p, radius));
            }
            Double3 side = Double3.Cross(chord, new Double3(0, 1, 0));
            side = side.Length() > 1e-6 ? side * (1 / side.Length()) : new Double3(1, 0, 0);
            var g = new ShapeGeometry
            {
                Kind = ShapeKind.Wire,
                Center = (first + last) * 0.5,
                AxisX = side,
                AxisY = chord,
                AxisZ = Double3.Cross(side, chord),
                Radius = radius,
                Material = meta.WireMaterial[w],
                SpanA = first,
                SpanB = last,
                Sag = meta.WireSag[w],
            };
            return new Prim { Geometry = g, Box = box, Object = obj, Shape = shape, WireFirst = wireAt, WireCount = local.Length };
        }

        private static bool Unit(Double3 scale) => scale.X == 1 && scale.Y == 1 && scale.Z == 1;

        private static Double3 Mul(Double3 v, Double3 s) => new Double3(v.X * s.X, v.Y * s.Y, v.Z * s.Z);

        /// <summary>A local shape (its rotation `local`) placed at a row's position and rotation, its scale 1.</summary>
        private static ShapeGeometry Turned(ShapeGeometry g, Quat local, Double3 position, Quat rotation)
        {
            Quat q = rotation * local;
            g.Center = position + rotation.Rotate(g.Center);
            g.AxisX = q.Rotate(new Double3(1, 0, 0));
            g.AxisY = q.Rotate(new Double3(0, 1, 0));
            g.AxisZ = q.Rotate(new Double3(0, 0, 1));
            return g;
        }

        /// <summary>
        /// A local shape placed at a row's position, rotation and scale (w3-farmland-ground 1.2: the trees and bushes, scale
        /// (w, h, w)). Its centre and a capsule's or a cylinder's core ends are scaled per axis, so its axis is the scaled one
        /// and its X axis the scaled local X made square to it; a round shape's radius is scaled by w (its scale's x, which
        /// must be its z), so it lies within radius · |h − w| of the scaled shape; a box takes a uniform scale only.
        /// </summary>
        private static ShapeGeometry Scaled(ShapeGeometry g, Quat local, Double3 position, Quat rotation, Double3 scale, string where)
        {
            if (g.Kind == ShapeKind.Box ? !(scale.X == scale.Y && scale.Y == scale.Z) : scale.X != scale.Z)
                throw new FormatException(where + (g.Kind == ShapeKind.Box ? ": a box takes a uniform scale only" : ": a round shape takes a scale whose x is its z"));
            Quat q = rotation * local;
            g.Center = position + rotation.Rotate(Mul(g.Center, scale));
            g.AxisX = q.Rotate(new Double3(1, 0, 0));
            g.AxisY = q.Rotate(new Double3(0, 1, 0));
            g.AxisZ = q.Rotate(new Double3(0, 0, 1));
            g.HalfExtents = g.HalfExtents * scale.X;
            g.Radius = g.Radius * scale.X;
            if ((g.Kind == ShapeKind.Capsule || g.Kind == ShapeKind.Cylinder) && g.HalfLength > 0)
            {
                Double3 half = Mul(local.Rotate(new Double3(0, g.HalfLength, 0)), scale), x = Mul(local.Rotate(new Double3(1, 0, 0)), scale);
                g.HalfLength = half.Length();
                Double3 y = half * (1 / g.HalfLength);
                x = x - y * Double3.Dot(x, y);
                x = x * (1 / x.Length());
                g.AxisY = rotation.Rotate(y);
                g.AxisX = rotation.Rotate(x);
                g.AxisZ = Double3.Cross(g.AxisX, g.AxisY);
            }
            return g;
        }

        /// <summary>
        /// One object's tree over _leafPrims[from .. from + count) (its prims): a leaf of at most LeafSize prims, or the
        /// prims sorted by their bounds' centre along one axis (ties by index, so every runtime builds the same tree) and
        /// halved, the first half the next node. Returns the node's index.
        /// </summary>
        private int BuildTree(List<Node> nodes, int from, int count, int depth)
        {
            if (depth > MaxDepth)
                throw new InvalidOperationException("an object's tree is deeper than the query's stack");
            Bounds box = _prims[_leafPrims[from]].Box;
            for (int k = from + 1; k < from + count; k++)
                box = box.Union(_prims[_leafPrims[k]].Box);
            int at = nodes.Count;
            nodes.Add(new Node { Box = box, First = from, Count = count });
            if (count <= LeafSize)
                return at;
            // Halved by their centres along the axis whose halves' bounds have the least surface, so that long shapes lying
            // side by side (S04's straw strips) part across their length.
            int half = count / 2, axis = 0;
            double least = double.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                SortAlong(from, count, i);
                double area = Area(from, half) + Area(from + half, count - half);
                if (area < least)
                {
                    least = area;
                    axis = i;
                }
            }
            SortAlong(from, count, axis);
            BuildTree(nodes, from, half, depth + 1);
            int right = BuildTree(nodes, from + half, count - half, depth + 1);
            nodes[at] = new Node { Box = box, Right = right };
            return at;
        }

        private void SortAlong(int from, int count, int axis) => Array.Sort(_leafPrims, from, count, Comparer<int>.Create((a, b) =>
        {
            double ca = Axis(Centre(_prims[a].Box), axis), cb = Axis(Centre(_prims[b].Box), axis);
            return ca < cb ? -1 : ca > cb ? 1 : a.CompareTo(b);
        }));

        /// <summary>The surface of the bounds of _leafPrims[from .. from + count).</summary>
        private double Area(int from, int count)
        {
            Bounds box = _prims[_leafPrims[from]].Box;
            for (int k = from + 1; k < from + count; k++)
                box = box.Union(_prims[_leafPrims[k]].Box);
            Double3 e = box.Max - box.Min;
            return e.X * e.Y + e.Y * e.Z + e.Z * e.X;
        }

        private static Double3 Centre(in Bounds b) => (b.Min + b.Max) * 0.5;

        private static double Axis(Double3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;

        /// <summary>Each item k's cell range (x0, x1, z0, z1) listed in compressed rows: start[cell] … start[cell + 1] in item order.</summary>
        private void ListCells(int items, Func<int, (int x0, int x1, int z0, int z1)> range, out int[] start, out int[] list)
        {
            int cells = _nx * _nz;
            start = new int[cells + 1];
            var ranges = new (int x0, int x1, int z0, int z1)[items];
            for (int k = 0; k < items; k++)
            {
                ranges[k] = range(k);
                for (int cz = ranges[k].z0; cz <= ranges[k].z1; cz++)
                    for (int cx = ranges[k].x0; cx <= ranges[k].x1; cx++)
                        start[cz * _nx + cx + 1]++;
            }
            for (int c = 0; c < cells; c++)
                start[c + 1] += start[c];
            list = new int[start[cells]];
            var fill = new int[cells];
            for (int k = 0; k < items; k++)
                for (int cz = ranges[k].z0; cz <= ranges[k].z1; cz++)
                    for (int cx = ranges[k].x0; cx <= ranges[k].x1; cx++)
                    {
                        int c = cz * _nx + cx;
                        list[start[c] + fill[c]++] = k;
                    }
        }

        // ---- The metadata ------------------------------------------------------------------------------------------

        private static Meta ParseMeta(string path, string text, Dictionary<string, ushort> materialIds, Func<string, string> readModel)
        {
            if (text == null)
                throw new FormatException(path + ": not found");
            JsonNode root = DetJson.Parse(text);
            if (Text(root, "frame", path) != "unity-lh-yup" || Text(root, "units", path) != "m")
                throw new FormatException(path + ": frame must be unity-lh-yup and units m");
            JsonNode collision = Need(root, "collision", JsonKind.Array, path);
            JsonNode wires = Need(root, "wires", JsonKind.Array, path);
            var meta = new Meta
            {
                Text = text,
                Shapes = new ShapeGeometry[collision.Items.Count],
                Rotations = new Quat[collision.Items.Count],
                WirePoints = new Double3[wires.Items.Count][],
                WireRadius = new double[wires.Items.Count],
                WireSag = new double[wires.Items.Count],
                WireMaterial = new ushort[wires.Items.Count],
                Wind = ParseWind(root, path),
                Micro = ParseMicro(path, root, collision.Items.Count, readModel),
            };
            ParseLevelGaps(root, path, out meta.LevelGapCentre, out meta.LevelGapNarrowest);
            for (int s = 0; s < collision.Items.Count; s++)
            {
                JsonNode c = collision.Items[s];
                string where = path + " collision " + s;
                var g = new ShapeGeometry { Center = Vector(c, "center", where) };
                switch (Text(c, "shape", where))
                {
                    case "box":
                        g.Kind = ShapeKind.Box;
                        g.HalfExtents = Vector(c, "size", where) * 0.5;
                        break;
                    case "sphere":
                        g.Kind = ShapeKind.Sphere;
                        g.Radius = Number(c, "radius", where);
                        break;
                    case "capsule":
                        g.Kind = ShapeKind.Capsule;
                        g.Radius = Number(c, "radius", where);
                        g.HalfLength = DetMath.Max(0, Number(c, "height", where) * 0.5 - g.Radius);
                        break;
                    case "cylinder":
                        g.Kind = ShapeKind.Cylinder;
                        g.Radius = Number(c, "radius", where);
                        g.HalfLength = Number(c, "height", where) * 0.5;
                        break;
                    default:
                        throw new FormatException(where + ": shape is box, sphere, capsule or cylinder");
                }
                if (!(g.Radius >= 0 && g.HalfLength >= 0 && g.HalfExtents.X >= 0 && g.HalfExtents.Y >= 0 && g.HalfExtents.Z >= 0))
                    throw new FormatException(where + ": a negative size");
                Ids(Text(c, "material", where), materialIds, where, out g.Material, out g.Surface);
                meta.Shapes[s] = g;
                JsonNode rotation = c.Member("rotation");
                meta.Rotations[s] = rotation == null ? Quat.Identity : Rotation(rotation, where);
            }
            for (int w = 0; w < wires.Items.Count; w++)
            {
                JsonNode wire = wires.Items[w];
                string where = path + " wire " + w;
                JsonNode points = Need(wire, "points", JsonKind.Array, where);
                if (points.Items.Count < 2)
                    throw new FormatException(where + ": a wire needs two points");
                meta.WirePoints[w] = new Double3[points.Items.Count];
                for (int k = 0; k < points.Items.Count; k++)
                    meta.WirePoints[w][k] = Vector(points.Items[k], where + " points");
                meta.WireRadius[w] = 0.5 * Number(wire, "diameter_m", where);
                meta.WireSag[w] = Number(wire, "sag_m", where);
                if (!(meta.WireRadius[w] > 0))
                    throw new FormatException(where + ": diameter_m must be above 0");
                Ids(Text(wire, "material", where), materialIds, where, out meta.WireMaterial[w], out byte soil);
                if (soil != WorldIds.NoSurface)
                    throw new FormatException(where + ": a wire's material is a material, not a surface");
            }
            meta.Snags = ParseSnags(path, root, materialIds);
            meta.Lines = ParseLines(path, root, wires, meta);
            return meta;
        }

        private static void Ids(string name, Dictionary<string, ushort> materialIds, string where, out ushort material, out byte surface)
        {
            material = WorldIds.NoMaterial;
            surface = WorldIds.NoSurface;
            const string prefix = "surface:";
            if (name.StartsWith(prefix, StringComparison.Ordinal))
            {
                surface = SurfaceId(name.Substring(prefix.Length));
                if (surface == WorldIds.NoSurface)
                    throw new FormatException(where + $": '{name}' is not one of the thirteen surface ids");
            }
            else if (!materialIds.TryGetValue(name, out material))
                throw new FormatException(where + $": '{name}' is not a material of the table");
        }

        private static Quat Rotation(JsonNode node, string where)
        {
            if (node.Kind != JsonKind.Array || node.Items.Count != 4)
                throw new FormatException(where + ": rotation is [x, y, z, w]");
            var q = new Quat(Number(node.Items[0], where), Number(node.Items[1], where), Number(node.Items[2], where), Number(node.Items[3], where));
            if (!(q.Norm() > 0.5))
                throw new FormatException(where + ": rotation is not a unit quaternion");
            return q.Normalized();
        }

        // ---- JSON fields -------------------------------------------------------------------------------------------

        private static JsonNode Need(JsonNode o, string key, JsonKind kind, string where)
        {
            JsonNode n = o.Member(key);
            if (n == null || n.Kind != kind)
                throw new FormatException(where + ": " + key + " is missing or not a" + (kind == JsonKind.Array ? "n array" : " " + kind.ToString().ToLowerInvariant()));
            return n;
        }

        private static string Text(JsonNode o, string key, string where) => Need(o, key, JsonKind.String, where).Text;

        private static double Number(JsonNode o, string key, string where) => Number(Need(o, key, JsonKind.Number, where), where + " " + key);

        private static double Number(JsonNode n, string where)
        {
            if (n.Kind != JsonKind.Number)
                throw new FormatException(where + ": not a number");
            return n.Number;
        }

        private static Double3 Vector(JsonNode o, string key, string where) => Vector(Need(o, key, JsonKind.Array, where), where + " " + key);

        private static Double3 Vector(JsonNode n, string where)
        {
            if (n.Kind != JsonKind.Array || n.Items.Count != 3)
                throw new FormatException(where + ": not [x, y, z]");
            return new Double3(Number(n.Items[0], where), Number(n.Items[1], where), Number(n.Items[2], where));
        }
    }
}
