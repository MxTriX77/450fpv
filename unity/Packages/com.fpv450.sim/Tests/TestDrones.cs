using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // The repository's drone.json (assets-src/drone/drone.json): p5-drone's researched Svinoriz 10 Opto, letter T's frame,
    // arms, packs and legs (D-043) with the pilot's simpler loads (D-050): the coil beneath, a bottle strapped on top.
    public static class RepositoryDrone
    {
        public const string RelativePath = "assets-src/drone/drone.json";

        static DroneSpec _spec;

        public static string Text() => File.ReadAllText(TestFiles.Find(RelativePath));

        public static DroneSpec Spec() => _spec ?? (_spec = DroneSpec.Parse(Text()));
    }

    // p6-flight-core's bootstrap drone.json on K§5.2's assumed layout, kept as a fixture when p5-drone replaced the
    // repository's file, so the K§5.2 cross-check and the rigid-body tests that need its large product of inertia
    // still run on it.
    // It names no ESC firmware, so by EscFirmware.Of's rule it flies the unprotected ESC (PropulsionSpec.Esc null), not the pilot's.
    public static class BootstrapDrone
    {
        public const string RelativePath = "unity/Packages/com.fpv450.sim/Tests/Fixtures/drone-bootstrap.json";

        static DroneSpec _spec;

        public static string Text() => File.ReadAllText(TestFiles.Find(RelativePath));

        public static DroneSpec Spec() => _spec ?? (_spec = DroneSpec.Parse(Text()));
    }

    // Model 13's drone.json, D-043's layout (the spool on top, the payload slung below), kept as a fixture when D-050
    // replaced it, so the kept golden audits of models 7–13 still fly the file they were recorded on.
    // It names no ESC firmware either: the unprotected ESC, by EscFirmware.Of's rule.
    public static class Model13Drone
    {
        public const string RelativePath = GoldenFlights.Model13DronePath;

        public static string Text() => File.ReadAllText(TestFiles.Find(RelativePath));
    }

    // Model 63's drone.json, the old coil beneath the frame (Ø0.083 × 0.20 m at (0, −0.053, 0), level, its housing in its
    // part), kept as a fixture when model 64 slung D01's canister in its place, so every kept golden audit of models up to
    // 63 still flies the file it was recorded on (GoldenFlights.FlyContact gives a drone without coil.housing model 63's
    // exit: GoldenFlights.Model63Tether).
    public static class Model63Drone
    {
        public const string RelativePath = GoldenFlights.Model63DronePath;

        static DroneSpec _spec;

        public static string Text() => File.ReadAllText(TestFiles.Find(RelativePath));

        public static DroneSpec Spec() => _spec ?? (_spec = DroneSpec.Parse(Text()));
    }

    // Model 70's drone.json, D01's canister tilted 15° rear-down with its nozzle straight on its axis, kept as a fixture when model
    // 74 bent the nozzle to the pilot's 27.5° (D-086), so every kept golden audit of models 64–70 still flies the file it was
    // recorded on (GoldenFlights.FlyContact and TetherScenarios give it model 70's exit, lip and peel: GoldenFlights.Model70Tether).
    public static class Model70Drone
    {
        public const string RelativePath = GoldenFlights.Model70DronePath;

        static DroneSpec _spec;

        public static string Text() => File.ReadAllText(TestFiles.Find(RelativePath));

        public static DroneSpec Spec() => _spec ?? (_spec = DroneSpec.Parse(Text()));

    }

    // Model 105's drone.json, the four legs on two skids (letter T's), kept as a fixture when w17-four-legs 1.2 stood the drone on four
    // separate legs (assets-src/drone/drone_skids.json, byte for byte model 103's to 105's file), so every kept golden audit of models up
    // to 105 flies the file it was recorded on; its contacts fly the half-skids' law (ContactSpec.LegTips off, DroneSpec.BuildContacts).
    public static class SkidsDrone
    {
        public const string RelativePath = "assets-src/drone/drone_skids.json";

        static DroneSpec _spec;

        public static string Text() => File.ReadAllText(TestFiles.Find(RelativePath));

        public static DroneSpec Spec() => _spec ?? (_spec = DroneSpec.Parse(Text()));
    }

    // A repository file, found from this file's own path (the .NET tools compile it in place) or from Unity's project
    // folder (unity/, the editor's working directory).
    public static class TestFiles
    {
        public static string Find(string relativeToRepository, [CallerFilePath] string here = "")
        {
            var candidates = new List<string>();
            if (!string.IsNullOrEmpty(here))
                candidates.Add(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(here)) ?? "", "..", "..", "..", "..", relativeToRepository));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "..", relativeToRepository));
            candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), relativeToRepository));
            foreach (string c in candidates)
                if (File.Exists(c))
                    return Path.GetFullPath(c);
            Assert.Fail(relativeToRepository + " was not found from " + here);
            return null;
        }
    }
}
