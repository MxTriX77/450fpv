using System.Collections.Generic;
using System.IO;
using Fpv450.App.Session;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Tether;
using UnityEngine;

namespace Fpv450.App
{
    /// <summary>
    /// Where the app's data files are, and what kind of build this is. The flight reads drone.json, the physics materials,
    /// surfaces.json, tether.json and its map's files (MapWorld's: the farmland's or the test range's) by their repository paths, under a root: the
    /// repository in the editor, and in a player its StreamingAssets folder, which <c>Fpv450.Build</c> fills with copies at
    /// the same paths (1.4a's note).
    /// </summary>
    public static class AppData
    {
        public const string DroneFile = "assets-src/drone/drone.json";

        /// <summary>The files a player carries, by their paths under the root: drone.json, the physics materials, surfaces.json
        /// and tether.json (byte for byte the repository's, so tools/replay replays a pilot's flight with its own files), and
        /// every file MapWorld reads for Play's maps (D-100): the farmland's, recorded as it loads
        /// (FlightWorlds.FarmlandFiles), the test range's, back in the player for House (FlightWorlds.TestRangeFiles), and
        /// hunter-09's (FlightWorlds.HunterFiles), whose height file MapGround draws too.</summary>
        public static List<string> PlayerFiles(string root)
        {
            var files = new List<string> { DroneFile, PhysicsMaterials.RelativePath, SurfaceTable.RelativePath, TetherTable.RelativePath };
            foreach (string file in FlightWorlds.FarmlandFiles(root))
                if (!files.Contains(file)) files.Add(file);
            foreach (string file in FlightWorlds.TestRangeFiles(root))
                if (!files.Contains(file)) files.Add(file);
            foreach (string file in FlightWorlds.HunterFiles(root))
                if (!files.Contains(file)) files.Add(file);
            return files;
        }

        public static string Root => Application.isEditor
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."))
            : Application.streamingAssetsPath;

        public static string File(string relative) => Path.Combine(Root, relative);

        /// <summary>
        /// The packaged data's one reader (r2-map-catalog 2.39): a file's text, by its path under the root (PlayerFiles' paths).
        /// With ReadBytes and Exists it is what the sim's map loader takes (MapWorld.Load's reader overload). Today it reads the
        /// root's files, byte for byte as the tools do; a player whose data is not files (an Android package's StreamingAssets,
        /// inside its archive) gets its own reader here, and nothing else changes.
        /// </summary>
        public static string ReadText(string relative) => System.IO.File.ReadAllText(File(relative));

        /// <summary>A packaged file's bytes, by its path under the root (ReadText's reader).</summary>
        public static byte[] ReadBytes(string relative) => System.IO.File.ReadAllBytes(File(relative));

        /// <summary>Whether a packaged file is there, by its path under the root (ReadText's reader).</summary>
        public static bool Exists(string relative) => System.IO.File.Exists(File(relative));

        /// <summary>
        /// A review build (PRD-05): the flight has its review key (F the feed off and on; V's view is every build's, D-055),
        /// and tooling may open the farmland in noclip (<c>-farmbench</c>, the smoke test's world checks); its menu is the
        /// pilot's build's (w18-menu-cleanup). <c>Fpv450.Build</c> makes one with <c>-review</c>; every development build and
        /// the editor are one too.
        /// </summary>
        public static bool Review =>
#if FPV450_REVIEW
            true;
#else
            Debug.isDebugBuild;
#endif
    }
}
