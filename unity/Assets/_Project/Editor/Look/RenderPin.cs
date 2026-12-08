using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Fpv450.App;
using Fpv450.Feed;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Fpv450
{
    /// <summary>
    /// The render pin (r0-safety-net 3.2, design 13; look-baselines "The render settings are pinned line by line"): the
    /// render settings as <c>key = value</c> lines in one committed file, so a diff of it says which setting moved. It
    /// covers every quality level; the pipeline assets the levels and the graphics settings name, and their renderers with
    /// each renderer feature in its order; the graphics settings and the pipeline's global settings; the volume profile;
    /// the feed's settings; the sky model and the light presets; the levers kept as constants in code; and for each play
    /// map's scene its counts, LOD distances, terrain and detail settings, the components that light it or draw its ground,
    /// and its fog and environment. Assets are read through their serialized properties, every one of them; floats are
    /// written in the shortest form that reads back to the same bits.
    /// <c>-batchmode -nographics -quit -executeMethod Fpv450.RenderPin.Record</c> writes <see cref="FilePath"/> (exit code 1
    /// on any error); <c>RenderPinTests</c> compares it with <see cref="Lines"/> and needs no GPU. The farmland's lines read
    /// "not checked" when its local content (the vendor store, D-089) is not linked into the checkout.
    /// </summary>
    public static class RenderPin
    {
        public const string FilePath = "Assets/_Project/Tests/EditMode/Fixtures/render-pin.txt";
        public const string NotChecked = "not checked";
        const string VolumeProfilePath = "Assets/_Project/Settings/DefaultVolumeProfile.asset";

        /// <summary>The scene components pinned whole: what lights a scene or draws its ground and grass, the volumes, and
        /// the cameras whose post-processing and far plane the flight's camera takes (FlightScene). The farmland's
        /// SurroundGrassCulling is the friend's (Assembly-CSharp), hence names.</summary>
        static readonly HashSet<string> SceneComponents = new HashSet<string>(StringComparer.Ordinal)
        {
            "Light", "UniversalAdditionalLightData", "LookSetup", "LightPresets", "Volume", "Camera",
            "UniversalAdditionalCameraData", "MapGround", "SurroundGrassCulling",
        };

        /// <summary>An object's bookkeeping, not its settings; and the scene environment's indirect specular colour, which
        /// the editor derives from the sky when it can render it (not with -nographics).</summary>
        static readonly HashSet<string> Unpinned = new HashSet<string>(StringComparer.Ordinal)
        {
            "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject",
            "m_Script", "m_EditorHideFlags", "m_EditorClassIdentifier", "m_IndirectSpecularColor",
        };

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly Regex GuidPattern = new Regex("guid: ([0-9a-f]{32})", RegexOptions.Compiled);

        public static void Record()
        {
            try
            {
                List<string> lines = Lines();
                Guard(lines);
                var text = new StringBuilder();
                text.Append("# The render pin (r0-safety-net 3.2): written by -executeMethod Fpv450.RenderPin.Record and compared\n");
                text.Append("# line by line by RenderPinTests. Never edited by hand: a meant change is recorded again, with its\n");
                text.Append("# line in the refactor baseline's ledger.\n");
                foreach (string line in lines) text.Append(line).Append('\n');
                File.WriteAllText(FilePath, text.ToString(), new UTF8Encoding(false));
                AssetDatabase.ImportAsset(FilePath);
                Debug.Log($"[RenderPin] {lines.Count} lines to {FilePath}:\n" + string.Join("\n",
                    lines.GroupBy(Section).Select(g => $"  {g.Key}: {g.Count()}")));
                foreach (string scene in NotCheckedScenes(lines))
                    Debug.LogWarning($"[RenderPin] {scene} {NotChecked}: link the vendor store (pwsh tools/vendor/link.ps1) and record again");
            }
            catch (Exception e)
            {
                Debug.LogError($"[RenderPin] FAILED: {e.Message}\n{e}");
                EditorApplication.Exit(1);
            }
        }

        /// <summary>The pin's lines, in a fixed order. Opens each play scene beside the open ones and closes it again.</summary>
        public static List<string> Lines()
        {
            var pin = new Pin();
            pin.Add("unity", Application.unityVersion);
            Quality(pin);
            Pipelines(pin);
            Serialized(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0], "graphics", pin);
            Serialized(GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>(), "global", pin);
            Profile(AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath), "volume", pin);
            Serialized(FeedSettings.Load(), "feed", pin);
            Look(pin);
            Levers(pin);
            foreach (PlayMap map in PlayMaps.All)
                PlayScene(map, pin);
            return pin.Lines;
        }

        /// <summary>
        /// The committed lines against the generated ones, one line per difference: a changed key with both values, a key
        /// gone, a key added. A scene the generated lines mark "not checked" is left out on both sides.
        /// </summary>
        public static List<string> Differences(IEnumerable<string> committed, IEnumerable<string> now)
        {
            List<KeyValuePair<string, string>> was = Parse(committed), @is = Parse(now);
            var wasMap = was.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            var isMap = @is.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            List<string> skipped = NotCheckedScenes(now);
            bool Skip(string key) => skipped.Any(s => key == s || key.StartsWith(s + ".", StringComparison.Ordinal));
            var differences = new List<string>();
            foreach (KeyValuePair<string, string> kv in was)
            {
                if (Skip(kv.Key)) continue;
                if (!isMap.TryGetValue(kv.Key, out string value)) differences.Add($"{kv.Key}: committed {kv.Value}, now absent");
                else if (value != kv.Value) differences.Add($"{kv.Key}: committed {kv.Value}, now {value}");
            }
            foreach (KeyValuePair<string, string> kv in @is)
                if (!Skip(kv.Key) && !wasMap.ContainsKey(kv.Key))
                    differences.Add($"{kv.Key}: not in the pin, now {kv.Value}");
            return differences;
        }

        /// <summary>The scene keys (<c>scene.&lt;name&gt;</c>) whose lines read "not checked".</summary>
        public static List<string> NotCheckedScenes(IEnumerable<string> lines) =>
            Parse(lines).Where(kv => kv.Key.StartsWith("scene.", StringComparison.Ordinal) && kv.Key.IndexOf('.', 6) < 0 &&
                                     kv.Value.StartsWith(NotChecked, StringComparison.Ordinal))
                        .Select(kv => kv.Key).ToList();

        static List<KeyValuePair<string, string>> Parse(IEnumerable<string> lines)
        {
            var parsed = new List<KeyValuePair<string, string>>();
            foreach (string line in lines)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                int at = line.IndexOf(" = ", StringComparison.Ordinal);
                parsed.Add(at < 0 ? new KeyValuePair<string, string>(line, "")
                                  : new KeyValuePair<string, string>(line.Substring(0, at), line.Substring(at + 3)));
            }
            return parsed;
        }

        static string Section(string line)
        {
            int at = line.IndexOf('.');
            int end = line.IndexOf(" = ", StringComparison.Ordinal);
            if (at < 0 || at > end) return line.Substring(0, end);
            string head = line.Substring(0, at);
            if (head != "scene") return head;
            int next = line.IndexOf('.', at + 1);
            return line.Substring(0, next < 0 || next > end ? end : next);
        }

        /// <summary>The file is committed (OPSEC): no absolute path and no user name in it.</summary>
        static void Guard(List<string> lines)
        {
            var drive = new Regex(@"\b[A-Za-z]:[\\/]");
            string user = Environment.UserName;
            foreach (string line in lines)
                if (drive.IsMatch(line) || (user.Length >= 3 && line.IndexOf(user, StringComparison.OrdinalIgnoreCase) >= 0))
                    throw new InvalidOperationException("a line holds an absolute path or the user's name: " + line.Substring(0, line.IndexOf(" = ", StringComparison.Ordinal)));
        }

        // ---- The project's settings

        static void Quality(Pin pin)
        {
            var levels = new Pin();
            Serialized(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0], "quality", levels);
            string[] names = QualitySettings.names;
            foreach (string line in levels.Lines)
            {
                string renamed = line;
                for (int i = 0; i < names.Length; i++)
                    renamed = renamed.StartsWith($"quality.m_QualitySettings[{i}].", StringComparison.Ordinal)
                        ? $"quality.{names[i]}." + renamed.Substring($"quality.m_QualitySettings[{i}].".Length)
                        : renamed;
                pin.AddLine(renamed);
            }
        }

        /// <summary>The pipeline assets in the levels' order, then the graphics settings' own; each renderer once, in the
        /// order the assets list them, with its features in their order.</summary>
        static void Pipelines(Pin pin)
        {
            var assets = new List<RenderPipelineAsset>();
            for (int i = 0; i < QualitySettings.names.Length; i++)
                assets.Add(QualitySettings.GetRenderPipelineAssetAt(i));
            assets.Add(GraphicsSettings.defaultRenderPipeline);
            var renderers = new List<Object>();
            foreach (RenderPipelineAsset asset in assets.Where(a => a != null).Distinct())
            {
                Serialized(asset, "urp." + asset.name, pin);
                using var so = new SerializedObject(asset);
                SerializedProperty list = so.FindProperty("m_RendererDataList");
                for (int i = 0; i < list.arraySize; i++)
                {
                    Object renderer = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (renderer != null && !renderers.Contains(renderer)) renderers.Add(renderer);
                }
            }
            foreach (Object renderer in renderers)
            {
                string prefix = "renderer." + renderer.name;
                Serialized(renderer, prefix, pin);
                if (renderer is ScriptableRendererData data)
                    for (int i = 0; i < data.rendererFeatures.Count; i++)
                        if (data.rendererFeatures[i] != null)
                            Serialized(data.rendererFeatures[i], $"{prefix}.feature[{i}]", pin);
            }
        }

        static void Profile(VolumeProfile profile, string prefix, Pin pin)
        {
            prefix += "." + profile.name;
            Serialized(profile, prefix, pin);
            foreach (VolumeComponent component in profile.components)
                if (component != null)
                    Serialized(component, prefix + "." + component.GetType().Name, pin);
        }

        static void Look(Pin pin)
        {
            Fields(SkyModel.FromJson(File.ReadAllText(LookSetup.SkyModelPath), LookSetup.SkyModelPath), "sky", pin);
            foreach (string path in LookSetup.PresetPaths)
                Fields(LookPreset.FromJson(File.ReadAllText(path), path), "light." + Path.GetFileNameWithoutExtension(path), pin);
        }

        /// <summary>The levers kept as constants in code (the graphics audit's tier levers), and the scene render's size in
        /// samples as the FPV camera computes it from the feed's settings.</summary>
        static void Levers(Pin pin)
        {
            FeedSettings feed = FeedSettings.Load();
            pin.Add("lever.FarmlandFeedDetail.FeedGrassDistance", F(FarmlandFeedDetail.FeedGrassDistance));
            pin.Add("lever.FlightScene.NearPixelError", F(FlightScene.NearPixelError));
            pin.Add("lever.FlightScene.NearM", F(FlightScene.NearM));
            pin.Add("lever.PlantPiecesView.DustDivisor", PlantPiecesView.DustDivisor.ToString(Inv));
            pin.Add("lever.FeedFeature.LensLayer", $"{FeedFeature.LensLayerWidth} x {FeedFeature.LensLayerHeight}");
            pin.Add("lever.FeedSettings.FieldRows", FeedSettings.FieldRows.ToString(Inv));
            Vector2Int scene = feed.SceneSize, shutter = feed.SceneSizeFor(feed.ShutterCoverage);
            pin.Add("lever.FpvCamera.SceneSize", $"{scene.x} x {scene.y}");
            pin.Add("lever.FpvCamera.ShutterSceneSize", $"{shutter.x} x {shutter.y}");
        }

        // ---- A play map's scene

        static void PlayScene(PlayMap map, Pin pin)
        {
            string path = EditorBuildSettings.scenes.Select(s => s.path)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == map.Scene)
                ?? throw new InvalidOperationException($"the play scene {map.Scene} is not in the build's scenes");
            string prefix = "scene." + map.Scene;
            if (map == PlayMaps.Village)
            {
                int unlinked = Unresolved(path);
                if (unlinked > 0)
                {
                    pin.Add(prefix, $"{NotChecked}: {unlinked} of its references are not in the project (its local content is not linked)");
                    return;
                }
            }
            pin.Add(prefix, path);

            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                GameObject[] roots = scene.GetRootGameObjects();
                Counts(roots, prefix, pin);
                Lods(roots, prefix, pin);
                Terrains(roots, prefix, pin);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (GameObject root in roots)
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                        foreach (Component c in t.GetComponents<Component>())
                            if (c != null && SceneComponents.Contains(c.GetType().Name))
                            {
                                string key = Unique(seen, $"{prefix}.{Hierarchy(t)}:{c.GetType().Name}");
                                Serialized(c, key, pin);
                                if (c is Volume volume && volume.sharedProfile != null)
                                    Profile(volume.sharedProfile, key + ".profile", pin);
                            }
                RenderEnvironment(prefix + ".render", pin);
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>How many of the scene file's references name no asset of the project (the built-in ones aside).</summary>
        static int Unresolved(string scenePath) =>
            GuidPattern.Matches(File.ReadAllText(scenePath)).Cast<Match>().Select(m => m.Groups[1].Value).Distinct()
                .Count(g => !g.StartsWith("0000000000000000", StringComparison.Ordinal) &&
                            string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(g)));

        static void Counts(GameObject[] roots, string prefix, Pin pin)
        {
            var types = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var prefabs = new SortedDictionary<string, int>(StringComparer.Ordinal);
            int objects = 0, missing = 0;
            long triangles = 0, vertices = 0;
            foreach (GameObject root in roots)
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = t.gameObject;
                    objects++;
                    if (PrefabUtility.IsOutermostPrefabInstanceRoot(go))
                        Increment(prefabs, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go));
                    foreach (Component c in go.GetComponents<Component>())
                        if (c == null) missing++;
                        else Increment(types, c.GetType().Name);
                    if (go.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                    {
                        Mesh mesh = filter.sharedMesh;
                        vertices += mesh.vertexCount;
                        for (int i = 0; i < mesh.subMeshCount; i++)
                            if (mesh.GetTopology(i) == MeshTopology.Triangles)
                                triangles += mesh.GetIndexCount(i) / 3;
                    }
                }
            pin.Add(prefix + ".count.objects", objects.ToString(Inv));
            pin.Add(prefix + ".count.missingScripts", missing.ToString(Inv));
            pin.Add(prefix + ".count.meshVertices", vertices.ToString(Inv));
            pin.Add(prefix + ".count.meshTriangles", triangles.ToString(Inv));
            foreach (KeyValuePair<string, int> kv in types) pin.Add($"{prefix}.count.{kv.Key}", kv.Value.ToString(Inv));
            foreach (KeyValuePair<string, int> kv in prefabs) pin.Add($"{prefix}.prefab.{kv.Key}", kv.Value.ToString(Inv));
        }

        /// <summary>Each LOD group by its prefab and its place in it (or its place in the scene), with how many instances
        /// have each set of distances.</summary>
        static void Lods(GameObject[] roots, string prefix, Pin pin)
        {
            var groups = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
            foreach (GameObject root in roots)
                foreach (LODGroup g in root.GetComponentsInChildren<LODGroup>(true))
                {
                    string key = Source(g.gameObject);
                    if (!groups.TryGetValue(key, out SortedDictionary<string, int> signatures))
                        groups[key] = signatures = new SortedDictionary<string, int>(StringComparer.Ordinal);
                    Increment(signatures, Lod(g));
                }
            foreach (KeyValuePair<string, SortedDictionary<string, int>> kv in groups)
            {
                int k = 0;
                foreach (KeyValuePair<string, int> signature in kv.Value)
                    pin.Add($"{prefix}.lod.{kv.Key}" + (kv.Value.Count > 1 ? $"#{++k}" : ""), $"{signature.Value} x ({signature.Key})");
            }
        }

        static string Lod(LODGroup g)
        {
            var s = new StringBuilder();
            Vector3 r = g.localReferencePoint;
            s.Append("size ").Append(F(g.size)).Append(", reference ").Append(V(r.x, r.y, r.z)).Append(", ").Append(g.fadeMode);
            if (g.animateCrossFading) s.Append(" animated");
            foreach (LOD lod in g.GetLODs())
                s.Append(" | ").Append(F(lod.screenRelativeTransitionHeight)).Append(' ').Append(F(lod.fadeTransitionWidth))
                 .Append(' ').Append(lod.renderers.Length.ToString(Inv));
            return s.ToString();
        }

        /// <summary>Each terrain and its data; each terrain layer once; and each tree prototype's LOD distances once.</summary>
        static void Terrains(GameObject[] roots, string prefix, Pin pin)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var layers = new List<TerrainLayer>();
            var trees = new List<GameObject>();
            foreach (GameObject root in roots)
                foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(true))
                {
                    string key = Unique(seen, $"{prefix}.terrain.{terrain.name}");
                    Serialized(terrain, key, pin);
                    TerrainData data = terrain.terrainData;
                    if (data == null) continue;
                    TerrainSettings(data, key + ".data", pin);
                    foreach (TerrainLayer layer in data.terrainLayers)
                        if (layer != null && !layers.Contains(layer)) layers.Add(layer);
                    foreach (TreePrototype tree in data.treePrototypes)
                        if (tree.prefab != null && !trees.Contains(tree.prefab)) trees.Add(tree.prefab);
                }
            foreach (TerrainLayer layer in layers)
                Serialized(layer, $"{prefix}.terrainLayer.{AssetDatabase.GetAssetPath(layer)}", pin);
            foreach (GameObject tree in trees)
                pin.Add($"{prefix}.treeLod.{AssetDatabase.GetAssetPath(tree)}",
                        tree.TryGetComponent(out LODGroup g) ? Lod(g) : "no LOD group");
        }

        /// <summary>A terrain data's settings, through its API (its serialized properties are not exposed): its size and
        /// resolutions, the waving grass, its layers, each detail prototype, each tree prototype, the trees' count and each
        /// detail layer's total.</summary>
        static void TerrainSettings(TerrainData data, string prefix, Pin pin)
        {
            pin.Add(prefix + ".size", V(data.size.x, data.size.y, data.size.z));
            pin.Add(prefix + ".heightmapResolution", data.heightmapResolution.ToString(Inv));
            pin.Add(prefix + ".holesResolution", data.holesResolution.ToString(Inv));
            pin.Add(prefix + ".enableHolesTextureCompression", data.enableHolesTextureCompression ? "true" : "false");
            pin.Add(prefix + ".alphamapResolution", data.alphamapResolution.ToString(Inv));
            pin.Add(prefix + ".baseMapResolution", data.baseMapResolution.ToString(Inv));
            pin.Add(prefix + ".detailResolution", $"{data.detailWidth} x {data.detailHeight}");
            pin.Add(prefix + ".detailResolutionPerPatch", data.detailResolutionPerPatch.ToString(Inv));
            pin.Add(prefix + ".detailScatterMode", data.detailScatterMode.ToString());
            pin.Add(prefix + ".wavingGrass", $"strength {F(data.wavingGrassStrength)}, amount {F(data.wavingGrassAmount)}, " +
                                             $"speed {F(data.wavingGrassSpeed)}, tint {C(data.wavingGrassTint)}");
            pin.Add(prefix + ".treeInstanceCount", data.treeInstanceCount.ToString(Inv));
            for (int i = 0; i < data.terrainLayers.Length; i++)
                pin.Add($"{prefix}.layer[{i}]", Ref(data.terrainLayers[i], 0));
            DetailPrototype[] details = data.detailPrototypes;
            for (int i = 0; i < details.Length; i++)
            {
                DetailPrototype d = details[i];
                string key = $"{prefix}.detail[{i}]";
                pin.Add(key, d.usePrototypeMesh ? Ref(d.prototype, 0) : Ref(d.prototypeTexture, 0));
                pin.Add(key + ".mode", $"{d.renderMode}, mesh {d.usePrototypeMesh}, instancing {d.useInstancing}, density scaling {d.useDensityScaling}");
                pin.Add(key + ".size", $"width {F(d.minWidth)}-{F(d.maxWidth)}, height {F(d.minHeight)}-{F(d.maxHeight)}");
                pin.Add(key + ".noise", $"seed {d.noiseSeed}, spread {F(d.noiseSpread)}, hole padding {F(d.holeEdgePadding)}");
                pin.Add(key + ".colors", $"healthy {C(d.healthyColor)}, dry {C(d.dryColor)}");
                pin.Add(key + ".scatter", $"density {F(d.density)}, coverage {F(d.targetCoverage)}, align {F(d.alignToGround)}, jitter {F(d.positionJitter)}");
                int[,] cells = data.GetDetailLayer(0, 0, data.detailWidth, data.detailHeight, i);
                long total = 0;
                foreach (int n in cells) total += n;
                pin.Add(key + ".total", total.ToString(Inv));
            }
            TreePrototype[] trees = data.treePrototypes;
            for (int i = 0; i < trees.Length; i++)
                pin.Add($"{prefix}.tree[{i}]", $"{Ref(trees[i].prefab, 0)}, bend {F(trees[i].bendFactor)}, nav LOD {trees[i].navMeshLod}");
        }

        /// <summary>
        /// The active scene's environment as it is saved (its fog, ambient light, sky, sun and reflection), and its lighting
        /// settings. Read from the scene's own settings object, as the Lighting window does: <c>RenderSettings.sun</c> falls
        /// back to the brightest directional light of any open scene when the scene names none, and the test runner's scene
        /// has one.
        /// </summary>
        static void RenderEnvironment(string prefix, Pin pin)
        {
            var settings = typeof(RenderSettings).GetMethod("GetRenderSettings", BindingFlags.NonPublic | BindingFlags.Static)
                ?.Invoke(null, null) as Object;
            if (settings == null)
                throw new InvalidOperationException("RenderSettings.GetRenderSettings is gone in this editor: read the scene's environment another way");
            Serialized(settings, prefix, pin);
            if (Lightmapping.TryGetLightingSettings(out LightingSettings lighting))
                Serialized(lighting, prefix + ".lighting", pin);
            else
                pin.Add(prefix + ".lighting", "none");
        }

        // ---- Serialized properties, fields and values

        /// <summary>Every serialized property of the object, one line each by its path; an array by its size, then its
        /// elements.</summary>
        static void Serialized(Object target, string prefix, Pin pin)
        {
            using var so = new SerializedObject(target);
            SerializedProperty p = so.GetIterator();
            bool enter = true;
            while (p.Next(enter))
            {
                enter = false;
                if (p.depth == 0 && Unpinned.Contains(p.name)) continue;
                if (p.name == "Array" && p.propertyType == SerializedPropertyType.Generic)
                {
                    enter = true; // an array's own node: its size and elements follow
                    continue;
                }
                string key = prefix + "." + Key(p.propertyPath);
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Generic:
                        if (p.isArray) pin.Add(key + ".size", p.arraySize.ToString(Inv));
                        enter = true;
                        break;
                    case SerializedPropertyType.ArraySize:
                        break; // written at its array
                    case SerializedPropertyType.ManagedReference:
                        pin.Add(key, string.IsNullOrEmpty(p.managedReferenceFullTypename) ? "none" : p.managedReferenceFullTypename);
                        enter = true;
                        break;
                    default:
                        string value = Value(p);
                        if (value != null) pin.Add(key, value);
                        else enter = true; // a compound the pin does not format: its parts
                        break;
                }
            }
        }

        /// <summary>A property path with Unity's array steps folded: <c>a.Array.data[2].b</c> is <c>a[2].b</c>.</summary>
        static string Key(string propertyPath) => propertyPath.Replace(".Array.data[", "[");

        static string Value(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return p.numericType == SerializedPropertyNumericType.UInt64 ? p.ulongValue.ToString(Inv) : p.longValue.ToString(Inv);
                case SerializedPropertyType.Boolean: return p.boolValue ? "true" : "false";
                case SerializedPropertyType.Float:
                    return p.numericType == SerializedPropertyNumericType.Double ? D(p.doubleValue) : F(p.floatValue);
                case SerializedPropertyType.String: return p.stringValue;
                case SerializedPropertyType.Color: return C(p.colorValue);
                case SerializedPropertyType.ObjectReference: return Ref(p.objectReferenceValue, p.objectReferenceInstanceIDValue);
                case SerializedPropertyType.LayerMask: return p.intValue.ToString(Inv);
                case SerializedPropertyType.Character: return p.intValue.ToString(Inv);
                case SerializedPropertyType.Enum:
                    int index = p.enumValueIndex;
                    return index >= 0 && index < p.enumNames.Length ? p.enumNames[index] : p.intValue.ToString(Inv);
                case SerializedPropertyType.Vector2: { Vector2 v = p.vector2Value; return V(v.x, v.y); }
                case SerializedPropertyType.Vector3: { Vector3 v = p.vector3Value; return V(v.x, v.y, v.z); }
                case SerializedPropertyType.Vector4: { Vector4 v = p.vector4Value; return V(v.x, v.y, v.z, v.w); }
                case SerializedPropertyType.Quaternion: { Quaternion q = p.quaternionValue; return V(q.x, q.y, q.z, q.w); }
                case SerializedPropertyType.Rect: { Rect r = p.rectValue; return V(r.x, r.y, r.width, r.height); }
                case SerializedPropertyType.Bounds: { Bounds b = p.boundsValue; return V(b.center.x, b.center.y, b.center.z) + " " + V(b.extents.x, b.extents.y, b.extents.z); }
                case SerializedPropertyType.Vector2Int: return p.vector2IntValue.ToString();
                case SerializedPropertyType.Vector3Int: return p.vector3IntValue.ToString();
                case SerializedPropertyType.RectInt: { RectInt r = p.rectIntValue; return $"({r.x}, {r.y}, {r.width}, {r.height})"; }
                case SerializedPropertyType.BoundsInt: { BoundsInt b = p.boundsIntValue; return b.position + " " + b.size; }
                case SerializedPropertyType.AnimationCurve: return Curve(p.animationCurveValue);
                case SerializedPropertyType.Gradient: return Gradient(p.gradientValue);
                case SerializedPropertyType.Hash128: return p.hash128Value.ToString();
                case SerializedPropertyType.FixedBufferSize: return p.fixedBufferSize.ToString(Inv);
                default: return null;
            }
        }

        /// <summary>A file read into one of the project's [Serializable] classes (the sky model, a light preset): its public
        /// fields in their order, an array of rows row by row.</summary>
        static void Fields(object o, string prefix, Pin pin)
        {
            foreach (FieldInfo f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = f.GetValue(o);
                string key = prefix + "." + f.Name;
                switch (v)
                {
                    case float x: pin.Add(key, F(x)); break;
                    case float[] xs: pin.Add(key, V(xs)); break;
                    case Array rows:
                        for (int i = 0; i < rows.Length; i++) Fields(rows.GetValue(i), $"{key}[{i}]", pin);
                        break;
                    default: pin.Add(key, Convert.ToString(v, Inv)); break;
                }
            }
        }

        static string Ref(Object o, int instanceId)
        {
            if (o == null) return instanceId != 0 ? "missing" : "none";
            string path = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(path))
                return o is Component c ? $"scene:{Hierarchy(c.transform)}:{o.GetType().Name}"
                     : o is GameObject g ? $"scene:{Hierarchy(g.transform)}"
                     : $"unsaved {o.GetType().Name} {o.name}";
            return AssetDatabase.IsMainAsset(o) ? path : $"{path}#{o.name}:{o.GetType().Name}";
        }

        /// <summary>A float in the shortest form that reads back to the same bits; nine digits where that form does not.</summary>
        static string F(float v)
        {
            string s = v.ToString("R", Inv);
            return float.IsNaN(v) || float.Parse(s, Inv).Equals(v) ? s : v.ToString("G9", Inv);
        }

        static string D(double v)
        {
            string s = v.ToString("R", Inv);
            return double.IsNaN(v) || double.Parse(s, Inv).Equals(v) ? s : v.ToString("G17", Inv);
        }

        static string V(params float[] v) => "(" + string.Join(", ", v.Select(F)) + ")";

        static string C(Color c) => V(c.r, c.g, c.b, c.a);

        static string Curve(AnimationCurve curve)
        {
            if (curve == null) return "none";
            var s = new StringBuilder($"{curve.preWrapMode}/{curve.postWrapMode}");
            foreach (Keyframe k in curve.keys)
                s.Append(' ').Append(V(k.time, k.value, k.inTangent, k.outTangent, k.inWeight, k.outWeight)).Append(k.weightedMode);
            return s.ToString();
        }

        static string Gradient(Gradient gradient)
        {
            if (gradient == null) return "none";
            var s = new StringBuilder($"{gradient.mode} {gradient.colorSpace}");
            foreach (GradientColorKey k in gradient.colorKeys) s.Append(" c").Append(F(k.time)).Append(C(k.color));
            foreach (GradientAlphaKey k in gradient.alphaKeys) s.Append(" a").Append(F(k.time)).Append(' ').Append(F(k.alpha));
            return s.ToString();
        }

        // ---- Scene paths

        static string Hierarchy(Transform t) => t.parent == null ? t.name : Hierarchy(t.parent) + "/" + t.name;

        /// <summary>A scene object by its prefab asset and its place in that prefab, or by its place in the scene.</summary>
        static string Source(GameObject go)
        {
            string asset = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (string.IsNullOrEmpty(asset)) return "scene:" + Hierarchy(go.transform);
            Transform root = PrefabUtility.GetNearestPrefabInstanceRoot(go).transform;
            string place = "";
            for (Transform t = go.transform; t != root; t = t.parent) place = "/" + t.name + place;
            return asset + place;
        }

        static string Unique(HashSet<string> seen, string key)
        {
            if (seen.Add(key)) return key;
            for (int k = 2; ; k++)
                if (seen.Add($"{key}#{k}")) return $"{key}#{k}";
        }

        static void Increment(IDictionary<string, int> counts, string key) =>
            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;

        /// <summary>The lines, each key once.</summary>
        sealed class Pin
        {
            public readonly List<string> Lines = new List<string>();
            readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);

            public void Add(string key, string value) => AddLine(Escape(key) + " = " + Escape(value));

            public void AddLine(string line)
            {
                string key = line.Substring(0, line.IndexOf(" = ", StringComparison.Ordinal));
                if (!keys.Add(key)) throw new InvalidOperationException("the render pin has a key twice: " + key);
                Lines.Add(line);
            }

            static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r");
        }
    }
}
