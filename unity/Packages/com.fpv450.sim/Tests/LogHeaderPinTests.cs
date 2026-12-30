using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // r1-measurements 1.02 (the architecture audit's A0.2): the flight log header's bytes, pinned. Each case is one setup's
    // LogHeader.Encode(), pinned as its length and FNV-1a digest, and each entry's tag, length and digest in the order
    // written: the six golden setups as their builders hand them to FlightCore (caught at their edit hook, before a step
    // is flown), and one full pilot setup per play map built as the app's SessionSetup.Build builds it, mirrored here since
    // the suite cannot reach the app (the pilot's 2 kg, legs on, the line, Severe wind, Severe rain), its header filled as
    // FlightSession fills it from a radio. So a refactor of the log or of the setup that moves one byte fails here, naming
    // the case and the entry. The host's strings are fixed: the runtime's name differs between .NET and Unity's Mono, which
    // both run this suite.
    // A deliberate move (a model or format bump, a hashed data file, a new entry) is re-recorded case by case by pasting the
    // block the failure prints over the case's pin; the pin's diff is then the move, entry by entry.
    public sealed class LogHeaderPinTests
    {
        public static readonly string[] Cases =
        {
            "golden powered", "golden rain", "golden contact", "golden tether", "golden range", "golden tumble",
            "pilot test-range", "pilot farmland", "pilot hunter-09",
        };

        [TestCaseSource(nameof(Cases))]
        public void TheHeaderIsPinned(string name)
        {
            LogHeader h = Header(name);
            byte[] file = h.Encode();
            Entry[] now = EntriesOf(file);
            Pin pin = Array.Find(Pins, p => p.Name == name);
            string moved = pin == null ? "the header of '" + name + "' has no pin yet" : Moved(pin, h, file, now);
            if (moved != null)
                Assert.Fail(moved + "\nA deliberate move is re-recorded case by case: paste this block over the case's pin "
                    + "(LogHeaderPinTests.Pins), and its diff names what moved.\n" + Block(name, h, file, now));
        }

        // ---- the setups ----

        /// <summary>Makes a header the one a build before ANGLE wrote (format 79, models 131 to 142), its model number the caller's: that
        /// format's step layout, and the settings without the fourteen angle-mode added.</summary>
        internal static void BeforeAngle(LogHeader h)
        {
            h.FormatVersion = LogFormat.Format79;
            h.StepFields = LogFormat.Format79StepFields;
            string[] added =
            {
                "angle_limit", "angle_p_gain", "angle_feedforward", "angle_feedforward_smoothing_ms", "angle_earth_ref", "level_race_mode",
                "thr_corr_value", "thr_corr_angle", "acc_trim_roll", "acc_trim_pitch", "acc_lpf_hz", "imu_dcm_kp", "imu_dcm_ki", "imu_process_denom",
            };
            h.Settings = Array.FindAll(h.Settings, s => Array.IndexOf(added, s.Name) < 0);
        }

        internal static LogHeader Header(string name)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            switch (name)
            {
                // Each golden over the whole record (LogFormat.StepSize): the pinned goldens' setups, the board's gyro on (since model 113;
                // a golden's default layout is model 112's record and gyro, its kept audits').
                case "golden powered": return Golden(spec, edit => GoldenFlights.FlyPowered(spec, out _, edit: edit, layout: LogFormat.StepSize), "floor");
                case "golden rain":
                    return Golden(spec, edit => GoldenFlights.FlyPowered(spec, out _, wind: WindSetup.Of(WindLevel.Calm), rain: RainLevel.SevereThunderstorm,
                        edit: edit, layout: LogFormat.StepSize), "floor");
                case "golden contact": return Golden(spec, edit => GoldenFlights.FlyContact(spec, out _, edit: edit, layout: LogFormat.StepSize), "floor");
                case "golden tether":
                    return Golden(spec, edit => GoldenFlights.FlyContact(spec, out _, tether: true, beforeDesign25: false, edit: edit, layout: LogFormat.StepSize), "floor");
                case "golden range": return Golden(spec, edit => GoldenFlights.FlyRange(spec, out _, edit: edit, layout: LogFormat.StepSize), "test-range");
                // FlyTumble has no hook, and at its full record flies TumbleSetup as it is.
                case "golden tumble": return Logged(GoldenFlights.TumbleSetup(spec), spec, spec.Nominal, "floor", null);
                case "pilot test-range":
                {
                    MapWorld map = RangeScenarios.World;
                    StartPoint track = Array.Find(map.StartPoints, p => p.Id == "track"); // the app's one start here (FlightWorlds.HousesStart)
                    return Pilot(spec, map, track.Position.X, track.Position.Z, track.HeadingDeg);
                }
                case "pilot farmland":
                    return Pilot(spec, SlopeScenarios.Farmland(), 566.5, 569.0, 300); // the app's one start here (FlightWorlds.FarmlandStart)
                case "pilot hunter-09":
                {
                    MapWorld map = MapWorld.Load(RangeScenarios.Root, "hunter-09");
                    StartPoint first = map.StartPoints[0]; // the app's default start (SessionSetup.Find with none chosen)
                    return Pilot(spec, map, first.Position.X, first.Position.Z, first.HeadingDeg);
                }
                default: throw new ArgumentException("no setup named " + name, nameof(name));
            }
        }

        // A golden's setup as its builder hands it to FlightCore: what the builders do after their edit hook (GoldenFlights.Hull,
        // OwnWake, DescentBranch) is nothing at the goldens' defaults, and none of it is in the header.
        static LogHeader Golden(DroneSpec spec, Func<Action<FlightSetup>, ulong> fly, string worldId)
        {
            FlightSetup setup = null;
            try
            {
                fly(s => throw new SetupCaught(s));
            }
            catch (SetupCaught c)
            {
                setup = c.Setup;
            }
            if (setup == null) throw new InvalidOperationException("the golden never reached its edit hook");
            return Logged(setup, spec, spec.Nominal, worldId, null);
        }

        sealed class SetupCaught : Exception
        {
            public readonly FlightSetup Setup;

            public SetupCaught(FlightSetup setup) => Setup = setup;
        }

        // The pilot's flight from a start (its foot's x and z, its heading), as SessionSetup.Build makes it: the pilot's payload
        // (their hunter-09 logs' headers, FloorScenarios.PilotPayload), legs on and the hand-made legs drawn, standing on the
        // ground there, the map's Severe wind, Severe rain, the airframe's effects, and the line with drone.json's coil.
        static LogHeader Pilot(DroneSpec spec, MapWorld map, double x, double z, double headingDeg)
        {
            var loadout = new Loadout { Payload = 2.0, Legs = true, CoilPaidOut = 0 };
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong materialsHash);
            var world = new FlightWorld(map);
            ContactSpec contacts = spec.BuildContacts(loadout, materials, materialsHash, SoilScenarios.Table());
            contacts.Legs.DrawStiffness();
            var ground = new GroundSample[1];
            world.SampleGround(new[] { new XZ(x, z) }, ground);
            DetMath.SinCos(headingDeg * Math.PI / 180 / 2, out double sin, out double cos);
            var setup = new FlightSetup
            {
                Seed = 0x450F,
                World = world,
                Mass = spec.BuildMass(loadout),
                Propulsion = spec.BuildPropulsion(),
                Aero = spec.BuildAero(),
                Wind = WindSetup.ForMap(map, WindLevel.Severe),
                Rain = RainLevel.SevereThunderstorm,
                CameraPosition = spec.CameraPosition,
                Contacts = contacts,
                Accel = spec.BuildAccel(),
                Asymmetry = spec.BuildAsymmetry(),
                Placement = spec.BuildPlacement(),
                VortexRing = spec.BuildVortexRing(),
                GroundEffect = spec.BuildGroundEffect(),
                RotorWake = spec.BuildRotorWake(),
                Flapping = spec.BuildFlapping(),
                Interference = spec.BuildInterference(),
                Modes = spec.BuildModes(),
                StartAttitude = new Quat(0, sin, 0, cos),
                StartPosition = new Double3(x, ground[0].Height + Standing(contacts), z),
                Tether = TetherTable.Parse(File.ReadAllText(ContactScenarios.RepositoryFile(TetherTable.RelativePath))),
                TetherCoilPart = spec.Coil.Part,
                TetherSpoolMass = spec.Coil.SpoolMass,
            };
            return Logged(setup, spec, loadout, map.MapId, h =>
            {
                var intervals = new ReportIntervals();
                foreach (long us in new long[] { 2000, 2000, 1000, 3000, 2000 }) intervals.Add(us);
                h.Input = InputSource.Radio;
                h.InputDevice = "pinned radio";
                h.InputIntervals = intervals;
                h.StartHostUs = 1000000;
            });
        }

        // SessionSetup.Standing: the body origin's height over the ground of the legs-on drone on its unloaded supports.
        static double Standing(ContactSpec contacts)
        {
            double low = 0;
            foreach (ContactShape s in contacts.Shapes)
                if (s.Role == ContactRole.Support)
                    low = Math.Min(low, Math.Min(s.A.Y, s.B.Y) - s.Radius);
            return -low;
        }

        // The header of a flight of the setup, right after its core's construction, with the host's strings fixed.
        static LogHeader Logged(FlightSetup setup, DroneSpec spec, Loadout loadout, string worldId, Action<LogHeader> input)
        {
            var core = new FlightCore(setup);
            try
            {
                LogHeader h = LogHeader.For(setup, core);
                h.SetDrone(spec, loadout);
                h.WorldId = worldId;
                h.Build = "pinned build";
                h.Runtime = "pinned runtime";
                h.Isa = "pinned isa";
                // The host state's counts that follow the logical processors the runtime gives the process are fixed as the strings
                // are; whether the flight has the wind's worker and the wake grid stays the core's.
                h.Host.UsableProcessors = 16;
                if (h.Host.WakeThreads > 0) h.Host.WakeThreads = 1 + 3;
                input?.Invoke(h);
                return h;
            }
            finally
            {
                core.Wind.Dispose(); // a map's wake grid's worker
            }
        }

        // ---- the bytes ----

        const ulong FnvBasis = 0xCBF29CE484222325UL;

        readonly struct Entry
        {
            public readonly int Tag;
            public readonly long Length;
            public readonly ulong Digest;

            public Entry(int tag, long length, ulong digest)
            {
                Tag = tag;
                Length = length;
                Digest = digest;
            }
        }

        static Entry E(int tag, long length, ulong digest) => new Entry(tag, length, digest);

        sealed class Pin
        {
            public readonly string Name;
            public readonly int Format, Model;
            public readonly long Bytes;
            public readonly ulong Digest;
            public readonly Entry[] Entries;

            public Pin(string name, int format, int model, long bytes, ulong digest, params Entry[] entries)
            {
                Name = name;
                Format = format;
                Model = model;
                Bytes = bytes;
                Digest = digest;
                Entries = entries;
            }
        }

        // The entries after the prologue (LogHeader.PrologueSize): a u16 tag, a u32 length and the payload, each digested.
        static Entry[] EntriesOf(byte[] file)
        {
            var entries = new List<Entry>();
            int at = LogHeader.PrologueSize;
            while (at < file.Length)
            {
                int tag = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(at));
                int length = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 2));
                entries.Add(new Entry(tag, length, GoldenFlights.Fnv(FnvBasis, file, at + 6, at + 6 + length)));
                at += 6 + length;
            }
            return entries.ToArray();
        }

        // What moved against the pin, entry by entry; null when not a byte did.
        static string Moved(Pin pin, LogHeader h, byte[] file, Entry[] now)
        {
            ulong digest = GoldenFlights.Fnv(FnvBasis, file, 0, file.Length);
            if (file.Length == pin.Bytes && digest == pin.Digest) return null;
            var b = new StringBuilder();
            b.Append("the header of '").Append(pin.Name).Append("' moved: pinned at format ").Append(pin.Format).Append(", model ").Append(pin.Model)
                .Append(", ").Append(pin.Bytes).Append(" bytes, FNV 0x").Append(pin.Digest.ToString("X16"))
                .Append("; now format ").Append(h.FormatVersion).Append(", model ").Append(h.ModelVersion).Append(", ").Append(file.Length)
                .Append(" bytes, FNV 0x").Append(digest.ToString("X16"));
            bool entryMoved = false;
            foreach (Entry was in pin.Entries)
            {
                int i = Array.FindIndex(now, e => e.Tag == was.Tag);
                if (i < 0)
                {
                    b.Append("\n  entry ").Append(Label(was.Tag)).Append(": gone (").Append(was.Length).Append(" bytes)");
                    entryMoved = true;
                }
                else if (now[i].Length != was.Length || now[i].Digest != was.Digest)
                {
                    b.Append("\n  entry ").Append(Label(was.Tag)).Append(": ").Append(was.Length).Append(" → ").Append(now[i].Length)
                        .Append(" bytes, FNV 0x").Append(was.Digest.ToString("X16")).Append(" → 0x").Append(now[i].Digest.ToString("X16"));
                    entryMoved = true;
                }
            }
            foreach (Entry e in now)
                if (Array.FindIndex(pin.Entries, was => was.Tag == e.Tag) < 0)
                {
                    b.Append("\n  entry ").Append(Label(e.Tag)).Append(": new, ").Append(e.Length).Append(" bytes");
                    entryMoved = true;
                }
            string pinned = Order(pin.Entries), order = Order(now);
            if (pinned != order)
            {
                b.Append("\n  the entries' order: ").Append(pinned).Append(" → ").Append(order);
                entryMoved = true;
            }
            if (!entryMoved) b.Append("\n  no entry moved: the prologue did (its magic, version or length)");
            return b.ToString();
        }

        static string Order(Entry[] entries)
        {
            var b = new StringBuilder();
            foreach (Entry e in entries) b.Append(b.Length == 0 ? "" : " ").Append(e.Tag);
            return b.ToString();
        }

        // The case's pin as this build encodes it, in the source's layout.
        static string Block(string name, LogHeader h, byte[] file, Entry[] entries)
        {
            var b = new StringBuilder();
            b.Append("            new Pin(\"").Append(name).Append("\", ").Append(h.FormatVersion).Append(", ").Append(h.ModelVersion).Append(", ")
                .Append(file.Length).Append(", 0x").Append(GoldenFlights.Fnv(FnvBasis, file, 0, file.Length).ToString("X16")).Append("UL,\n");
            for (int i = 0; i < entries.Length; i++)
                b.Append(string.Format(CultureInfo.InvariantCulture, "                E({0,2}, {1,6}, 0x{2:X16}UL){3} // {4}\n", entries[i].Tag,
                    entries[i].Length, entries[i].Digest, i < entries.Length - 1 ? "," : "),", NameOf(entries[i].Tag)));
            return b.ToString();
        }

        static string Label(int tag) => tag + " (" + NameOf(tag) + ")";

        // LogHeader's entry tags (its Tag constants), by number, for the messages.
        static readonly string[] TagNames =
        {
            "", "flight", "host", "world", "drone", "body", "settings", "randomness", "start", "layouts", "propulsion", "aero", "wind",
            "contacts", "runtime objects", "input", "asymmetry", "vortex ring", "ground effect", "flapping", "modes", "rain",
            "interference", "rotor wake", "placement", "tether", "drone internals", "stems", "ground", "crown", "hull", "stem air",
            "hanging", "members", "part stems", "tips", "flat", "host state", "storm", "lens", "gyro", "sockets", "layer face",
            "socket friction", "passes", null, "bearing pull", // 45: the line's other units' (none of them on this branch)
            "air", "battery", "esc", "hot spot", "groove", "strike reach", "wall", "esc timing", "flying start", "gap dust", "stems held", null, "shaft blow", "blade sheet", "esc start", "free shaft", "accelerometer", // 58: the line's other unit's
        };

        static string NameOf(int tag) => tag > 0 && tag < TagNames.Length && TagNames[tag] != null ? TagNames[tag] : "a tag this pin does not name";

        // ---- the pins: LogFormat.Version 79, ModelVersion 132 ----
        // Model 112, audited case by case: the flight entry (the model number) and w24-flight-fixes 1.2's canister data (drone, body, drone
        // internals, aero, contacts, hull, and the line's exit in tether where a line flies); with #339's contact code reverted every header
        // is these bytes, so the contact fixes move none.
        // Model 113 (w26-pid-wobble 1.2, the board's gyro, format 74), audited case by case: in all nine the flight entry (format and model
        // numbers), the layouts (the record's fc.pterm, fc.dterm and fc.fterm per axis, 3608 bytes) and the new gyro entry (tag 40, 33
        // bytes: GyroSpec's two corners, noise density, codes per °/s and chain, the same in all nine); in every case but the tumble the
        // randomness entry, 11 bytes longer by the stream imu.noise opened (the tumble flies no rotor, so no sensor and no stream). No other
        // entry moved.
        // Model 116 (w26-contact-step 1.14, 1.16 and 1.17 on the gyro's 113, no format change), audited case by case: in all nine the flight
        // entry (the model number), drone (4) and drone internals (26) by drone.json's bytes (1.16: the clamp's socket_outer_diameter_m gone),
        // and two new entries: sockets (41, 1.16: each leg's drawn box and its arm's way, 193 bytes, the same in the eight legs-on cases; 1
        // byte for the tumble, which flies no contacts) and layer face (42, 1.17: ContactSpec.LayerFace, on in the eight; 1 byte for the
        // tumble); in the eight with contacts the contacts entry (13) by the four legs' logged socket diameter, now 0 (1.16). 1.14 (the
        // pair table) writes nothing in the header. No other entry moved.
        // Model 117 (w27-pilot-flight 1.1, the storm starts in a burst, no format change), audited case by case: in all nine the flight
        // entry (the model number); in the three pilot setups, which fly the storm, the storm entry (38) gains the preset's named value
        // start_in_burst (346 to 370 bytes). No other entry moved.
        // Model 118 (w27-pilot-flight 1.7, the rotor's own unbalance loads its bearings; no format change), audited case by
        // case: in all nine the flight entry (the model number) and the new bearing pull entry (46: ContactSpec.BearingPull, on, and the
        // lives' slope, minimum and tail, 26 bytes, the same in the eight with contacts; 1 byte for the tumble, which flies none); in the
        // eight with contacts the randomness entry, 668 bytes longer by the stream motor.bearing_life (20 bytes) and its eight draws, a
        // life a bearing (81 bytes each). No other entry moved.
        // Model 119 (w27-pilot-flight 1.5, the gusts' lognormal cascade, on 118; no format change), audited case by case: in all nine
        // the flight entry (the model number); in the eight that fly a pilot's level (every case but the tumble, which flies no air)
        // the wind entry (12) gains the preset's named values intermittency_exponent, cascade_waves and cascade_root_over_scale (88
        // bytes: 1120 to 1208 in the four plain goldens, 15677 to 15765 on the range and test-range, 190076 to 190164 on the farmland,
        // 37652 to 37740 on hunter-09) and the randomness entry (7) the stream wind.cascade opened (14 bytes). The tumble's other
        // entries keep their bytes. No other entry moved; tag 45 stays unused (the values ride the wind preset, as model 117's
        // start_in_burst rides the storm's).
        // Model 120 (w26-contact-step 1.2, the sockets hold by friction, on 119; no format change), audited case by case: in all nine
        // the flight entry (the model number), drone (4) and drone internals (26) by drone.json's bytes (clamp.friction 0.27 in 0.22-0.30,
        // was 0.30 in 0.20-0.40; the new friction_kinetic 0.20 in 0.18-0.26; friction_stiffness_ratio 0.8235, was 0.5; their notes), and
        // the new socket friction entry (43: the kinetic value and its bounds, 25 bytes, the same in the eight with contacts; 1 byte for
        // the tumble, which flies none); in the eight with contacts the contacts entry (13, the same length: the tangential ratio and
        // the jaws' bounds) and the randomness entry (7, the same length: each leg's clamp.friction draw in its new bounds). No other
        // entry moved. Flown with drone.json at the line's values each golden is its model-119 pin bit for bit (GoldenFlightTests).
        // Model 121 (w27-pilot-flight 1.3d part 1, D-174: the class's plant on three blades, on 120; no format change), audited case
        // by case: in all nine the flight entry (the model number), drone (4) and drone internals (26) by drone.json's bytes (the
        // tables, the motors' resistance and rotor inertia, the prop parts' mass and the blade sheet's new prop_mass_kg), and body (5)
        // by the mass build (the four prop parts 16 to 23.3 g); in the eight that fly propulsion (every case but the tumble) the
        // propulsion entry (10) by the HQ MacroQuad 10x5x3's tables (3365 to 3437 bytes: the static tables 20 to 10 points and the
        // inflow tables 16 to 29, nine doubles more), k_T, κ, 0.096 ohm and 8.0e-5 kg·m², asymmetry (16) by its prop's 23.3 g, modes
        // (20) by the arms' tip masses and twist on those props, and randomness (7) by the four prop.unbalance draws, each drawn
        // under the permissible unbalance, which scales with the prop's mass (the same streams and lengths). No other entry moved.
        // Model 122 (w27-pilot-flight 1.8, p7d-tether design 27, on 121; no format change), audited case by case: in all nine the flight
        // entry (the model number); in the four with a line (golden tether and the three pilot setups) the tether entry (25), one byte
        // longer by FlightSetup.TetherBeforeDesign27 written last (off), and by tether.json's bytes (fiber.coating_hardness_pa 123 MPa,
        // coating_modulus_pa 2079 MPa, coating_poisson_ratio 0.44, all published, were 70.7 MPa, 1 GPa and 0.4 assumed, and their notes):
        // with the switch set and the old coating the same four entries are 5661 bytes too, 0x14357F3A7382A056 for the golden and
        // 0x5B66E017B6A6F296 for the pilots', against these. No other entry moved.
        // Model 123 (w26-contact-step 1.15, a step that touches takes its contacts in four passes, on the abrasion's 122; no format
        // change), audited case by case against the line's own pins (eba26f8e): in all nine the flight entry (the model number) and
        // the new passes entry (44: FlightSetup.ContactsInOnePass, 1 byte, off in all nine), written after the bearing pull's (46),
        // the air's (47) and the socket friction's (43), before the host state; each header 7 bytes longer. No other entry moved.

        // Model 124 (w26-air-and-battery 1.2, on 123: the packs' cells and temperature, format 75), audited case by case against
        // the line's model-123 pins (1d85fded): in all nine the flight entry (the format and model numbers), the layouts (9: the
        // record's pack_pair_fast, pack_pair_slow and pack_temperature for each pack, 3608 to 3656 bytes; 39247 to 39521) and
        // drone (4) and drone internals (26) by drone.json's bytes (each pack's cell block); in the eight that fly the packs
        // (every case but the tumble, which flies no rotor) the new battery entry (48: the setup's start temperature, NaN for the
        // air's, and each pack's cell block, every field and table point, 2308 bytes, the same in the eight). The propulsion entry
        // (10) keeps its bytes: the pack's own fields are unchanged. No other entry moved.
        // Model 125 (w27-pilot-flight 1.6b, a coil shorts at its hot spot's cut-through, on 124; no format change), audited case by
        // case: in all nine the flight entry (the model number), drone (4) and drone internals (26, the same length) by drone.json's
        // bytes (the two insulation notes alone; its hash), and the new hot spot entry (50: ContactSpec.HotSpotShort, on, and the
        // margin's 5 and 25 K, 18 bytes, the same in the eight with contacts; 1 byte for the tumble, which flies none); in the eight
        // with contacts the randomness entry, 356 bytes longer by the stream motor.winding_hot_spot (24 bytes) and its four draws, a
        // margin a motor (83 bytes each). No other entry moved.
        // Model 126 (w27-pilot-flight 1.3d's second part, on 125: the blade sheet on three blades, format 76), audited case by case
        // against model 125's pins: in all nine the flight entry (the format and model numbers), the layouts (9: each rotor's third
        // blade's strike slot, rest load and deflection, 3656 to 3912 bytes; 39521 to 43201), drone (4) by drone.json's bytes and drone
        // internals (26) by the blade sheet it carries; in the eight that fly propulsion (every case but the tumble) the propulsion entry
        // (10, the same length: the blade count 3, the 5-inch pitch, the sheet's chords, thicknesses, angles and hub, α_L0 −0.1286 rad
        // and c_d0 0.066), contacts (13, 4112 bytes longer: the third blades' 32 resting edges, each segment at the sheet's thickness),
        // asymmetry (16: its blade count), flapping (19) and interference (22) by the sheet's chord, the helix and the count, and
        // randomness (7, 656 bytes longer: four prop.blade_pitch and four prop.blade_strength draws, 82 bytes each; the other streams'
        // draws keep theirs). No new entry and no new tag; no other entry moved.
        // Model 127 (w27-pilot-flight 1.6a, on 126: the ESCs' firmware, format 77), audited case by case against the three-blade
        // sheet's model-126 pins (457cab5f): in all nine the flight entry (the format and model numbers), the layouts (9: the record's
        // esc_mode a corner and its pad, 3912 to 3920 bytes) and drone (4) and drone internals (26) by drone.json's bytes (esc_disarm
        // bluejay, was blheli_s, and its notes); in the eight that fly propulsion (every case but the tumble) the propulsion entry
        // (10, the same length) by the four motors' esc_disarm (3, was 1), and the new esc entry (49: EscFirmware's values, Bluejay
        // 0.21's, 81 bytes, the same in the eight), written after the hot spot's (50), before the host state. No other entry moved.
        // Model 128 (w27-pilot-flight 1.6c, a blade at rest bears on soil, on 127; no format change), audited case by case: in all nine the
        // flight entry (the model number); in the eight with contacts the contacts entry (13), one byte longer by ContactSpec.BladeRestSoil
        // written last (on). No new entry and no new tag; no other entry moved.
        // Model 129 (w27-pilot-flight 1.9e, on 128: the ESCs' clocks, format 78; both numbers provisional until it lands), audited case by
        // case: in all nine the flight entry (the format and model numbers) and the layouts (9: the record's esc_period and esc_wait a corner,
        // 3920 to 3936 bytes); in the eight that fly propulsion (every case but the tumble) the new esc timing entry (54: EscFirmware's clock,
        // Bluejay's, and the magnets' clocking's bound, 46 bytes, the same in the eight), written after the esc's (49), and randomness (7, 377
        // bytes longer: the stream motor.pole_clocking and its four draws; the other streams' draws keep theirs). No other entry moved.
        // Model 130 (w27-pilot-flight 1.10, a flight may begin flying, on 129; no format change), audited case by case: in all nine the
        // flight entry (the model number); in the two that begin flying, golden powered and golden rain, the new flying start entry (55:
        // the throttle stick held and the three I terms, 32 bytes, the same in the two), written after the esc timing's (54), before the
        // host state. The seven that begin at rest gain no entry; no other entry moved. Re-pinned once before 130 landed, when the
        // rotors' stationary solve was made to return its root: in those two the flying start entry alone (the last bits of the
        // stick and the I terms; it was 0x09DDDDE602A61EFC).
        // Model 131 (w27-pilot-flight 1.6d, on 130: a turning rotor keeps the groove it carves in soil, format 79), audited case by case against
        // model 130's pins: in all nine the flight entry (the format and model numbers), the layouts (9: each rotor's groove_depth and
        // groove_strength, 3936 to 4000 bytes; 44742 to 45702) and the new groove entry (51: ContactSpec.Groove, on, and the soil's
        // strength's σ 0.15 and bound 0.30, 18 bytes, the same in the eight with contacts; 1 byte for the tumble, which flies none), after
        // the ESC timing's and the flying start's; in the five that read surfaces.json (golden contact and tether, the three pilot setups)
        // the randomness entry (7), 15 bytes longer by the stream soil.cohesion opened. No other entry moved.
        // Model 132 (w27-pilot-flight 1.11a, the dirt in a motor's gap is dust, on 131; no format change), audited case by case against
        // model 131's pins: in all nine the flight entry (the model number) and the new gap dust entry (56: ContactSpec.GapDust, on, and the
        // dust's three shares, 26 bytes, the same in the eight with contacts; 1 byte for the tumble, which flies none), written after the
        // groove's (51), before the host state. No other entry moved.
        // Model 133 (w27-pilot-flight 1.9a: a strike's load bends its blade only as far as its time allows, on 132; no format change), audited
        // case by case against model 132's pins: in all nine the flight entry (the model number) and the new strike reach entry (52:
        // ContactSpec.StrikeReach, on, the blade's Poisson's ratio 0.35, the strengths' gain a decade 0.11 and their cap 2, 26 bytes, the same
        // in the eight with contacts; 1 byte for the tumble, which flies none), after the gap dust's. No other entry moved.
        // Model 134 (r2-step-speed 2.56, on 133: the parts' stems' cache holds every stem its parts can meet; no format change), audited case
        // by case against model 133's pins: in all nine the flight entry (the model number) and the new stems held entry (57:
        // ContactSpec.StemsHeld, on; 2 bytes, 1 for the tumble, which flies no contacts), and no other entry.
        // Model 135 (w27-pilot-flight 1.9b, on 134: a soil's stones' own law; no format change), audited case by case against model 134's pins: in all
        // nine the flight entry (the model number); in the eight with contacts the contacts entry (13), one byte longer by ContactSpec.StoneLaw
        // written last (on). No new entry and no new tag; no other entry moved.
        // Model 136 (w27-pilot-flight 1.9c: a wall folds, breaks or crushes back a blade it stops, and pushes by the rotor's own momentum, on 135;
        // no format change), audited case by case against model 135's pins: in all nine the flight entry (the model number) and the new wall entry (53:
        // ContactSpec.StrikeLever and WallFold, on, and FoldGrowth, 4, 11 bytes, the same in the eight with contacts; 1 byte for the tumble,
        // which flies none), after the strike reach's. No other entry moved.
        // Model 137 (w27-pilot-flight 1.10c: a blade's pass is a blow on the hub, not a load held on it, on 136; no format change), audited case by
        // case against model 136's pins: in all nine the flight entry (the model number) and the new shaft blow entry (59: ContactSpec.ShaftBlow,
        // on, 2 bytes, 1 for the tumble, which flies no contacts), after the wall's. No other entry moved.
        // Model 138 (w27-pilot-flight 1.9h-1: the blade sheet is the prop as measured, on 137; no format change), audited case by case against
        // model 137's pins. In all nine: the flight entry (the model number); drone.json's hash (4) and its blade sheet (26, the internals); and the
        // new blade sheet entry (60, 17 bytes: the flapping's switch, on, and the roots' mass on both sheets; the tumble, with no rotor, off and one sheet), after the shaft blow's. In the eight with
        // rotors, every entry that carries the sheet, each of its old length: the propulsion's damaged rotor (10), the contacts' blade (13), the
        // flapping's stations (19), the interference's (22), and in the powered and the rain golden the trim they begin flying at (55).
        // The mass (5), the tables and every other entry kept their bytes.
        // Model 139 (w27-pilot-flight 1.9d: a blade meets a face that comes to it, on 138; no format change), audited case by case against model
        // 138's pins: in all nine the flight entry (the model number), and in the eight with contacts the contacts entry, two bytes longer by
        // ContactSpec.BladeEntry and GrooveEnds, on, after StoneLaw. No other entry moved.
        // Model 140 (w27-pilot-flight 1.10f: drone.json's ESCs fly Bluejay's start from before 0.21, D-195, on 139; no format change), audited
        // case by case against model 139's pins. In all nine: the flight entry (the model number) and drone.json's hash, in the
        // drone's entry (4) and the internals' (26). In the eight with rotors: the propulsion's motors (10, each one's rule, the same length), the firmware's values
        // (49, the same length: the start's limit, its failed starts and its two pauses), and the new start entry (61, 5 bytes: the lift, on,
        // and the boost, 40), after the ESCs' timing, whose bytes are 0.21's. No other entry moved.
        // Model 141 (w27-pilot-flight 1.9i: a held blade pushes no harder than its free shaft can carry, no format change), audited case by case against
        // the pins before it: in all nine the flight entry (the model number) and the new free shaft entry (62: ContactSpec.FreeShaft, on, 2
        // bytes, 1 for the tumble, which flies no contacts), after the blade sheet's. No other entry moved.
        // Model 142 (w27-pilot-flight 1.13: a latched pair holds a face, not a plane, no format change), audited case by case against the pins before
        // it: the flight entry (the model number) in all nine, and in the eight with contacts the contacts entry, 2 bytes longer at its end
        // (ContactSpec.FaceLatch, on, and ExitDepth, off). No other entry moved.
        // Model 143 (angle-mode: ANGLE beside acro, D-196, format 80, on 142), audited case by case against model 142's pins: in all nine the
        // flight entry (the model number), the settings (6: ANGLE's, the accelerometer's and the estimate's fourteen, 356 bytes) and the
        // layouts (9: the step record's fields after the grooves and the flags' bit 4, 2932 bytes). The goldens fly no accelerometer. The three
        // pilot flights carry the app's: the new accelerometer entry (63, 115 bytes: its place, its codes, the estimate on, the level
        // error's table and azimuths), after the free shaft's, and in the randomness entry (7) the stream imu.level and its two draws, 147
        // bytes. No other entry moved.
        // Model 144 (w27-pilot-flight 1.14: a leg piece leaves with the energy its leg held, no format change, on 143), audited case by case
        // against model 143's pins: the flight entry (the model number) in all nine, and in the eight with contacts the contacts entry, 1 byte
        // longer at its end (ContactSpec.PieceRelease, on). No other entry moved.

        static readonly Pin[] Pins =
        {
            new Pin("golden powered", 80, 144, 99918, 0x112BE280C8772617UL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,     54, 0x47AACC743C86FA8CUL), // world
                E( 4,     43, 0x0E182AD681719088UL), // drone
                E( 5,   3262, 0x2D9A46C7E5604A75UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,   1208, 0xB8EB66434F6356DCUL), // wind
                E(13,  21966, 0xC2FD934628FE7385UL), // contacts
                E(21,     27, 0x076BF8AF486FE739UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,      1, 0xAF63BD4C8601B7DFUL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,      1, 0xAF63BD4C8601B7DFUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,   8151, 0x69355D38BDC98781UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0xB1353722509B025DUL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,     18, 0x77E875B1C7B6A32DUL), // input
                E(27,      5, 0x7804B3B6FE0F5A07UL), // stems
                E(28,     19, 0x251001414E14E302UL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    109, 0x17116E7C5D1ABF50UL), // tips
                E(38,      3, 0xD0A397186727310CUL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(55,     32, 0xDFAC5FFB234E307BUL), // flying start
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(37,     78, 0xA039EAFB16F42120UL)), // host state
            new Pin("golden rain", 80, 144, 100335, 0xE7AF30BFD70A6D9EUL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,     54, 0x47AACC743C86FA8CUL), // world
                E( 4,     43, 0x0E182AD681719088UL), // drone
                E( 5,   3262, 0x2D9A46C7E5604A75UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,   1208, 0x983F080482E76298UL), // wind
                E(13,  21966, 0xC2FD934628FE7385UL), // contacts
                E(21,    297, 0xF05BD0F98D84C6C8UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,      1, 0xAF63BD4C8601B7DFUL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,      1, 0xAF63BD4C8601B7DFUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,   8298, 0x6220ACCB83E9DF82UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0xB1353722509B025DUL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,     18, 0x77E875B1C7B6A32DUL), // input
                E(27,      5, 0x7804B3B6FE0F5A07UL), // stems
                E(28,     19, 0x251001414E14E302UL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    109, 0x17116E7C5D1ABF50UL), // tips
                E(38,      3, 0xD0A397186727310CUL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(55,     32, 0xDFAC5FFB234E307BUL), // flying start
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(37,     78, 0xA039EAFB16F42120UL)), // host state
            new Pin("golden contact", 80, 144, 109014, 0xF7EA148D2C54BFBEUL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,     54, 0x47AACC743C86FA8CUL), // world
                E( 4,     43, 0x0E182AD681719088UL), // drone
                E( 5,   3262, 0x2D9A46C7E5604A75UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,   1208, 0x983F080482E76298UL), // wind
                E(13,  30391, 0xBD377F773FEC0D91UL), // contacts
                E(21,     27, 0x076BF8AF486FE739UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,      1, 0xAF63BD4C8601B7DFUL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,      1, 0xAF63BD4C8601B7DFUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,   8436, 0x1599C81490DD1BE7UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0x3D25BBFC6D8F84A1UL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,     18, 0x77E875B1C7B6A32DUL), // input
                E(27,    117, 0xEFA5EC0B0F7F7316UL), // stems
                E(28,     19, 0x251001414E14E302UL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    421, 0x71272CAC83975DB5UL), // tips
                E(38,      3, 0xD0A397186727310CUL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(37,     78, 0xA039EAFB16F42120UL)), // host state
            new Pin("golden tether", 80, 144, 114883, 0xF5925925BD81830BUL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,     54, 0x47AACC743C86FA8CUL), // world
                E( 4,     43, 0x0E182AD681719088UL), // drone
                E( 5,   3262, 0x2D9A46C7E5604A75UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,   1208, 0x983F080482E76298UL), // wind
                E(13,  30391, 0xBD377F773FEC0D91UL), // contacts
                E(21,     27, 0x076BF8AF486FE739UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,      1, 0xAF63BD4C8601B7DFUL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,   5661, 0x11FA899FE2568909UL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,   8645, 0x544C813C82BF5261UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0x3D25BBFC6D8F84A1UL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,     18, 0x77E875B1C7B6A32DUL), // input
                E(27,    117, 0xEFA5EC0B0F7F7316UL), // stems
                E(28,     19, 0x251001414E14E302UL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    421, 0x71272CAC83975DB5UL), // tips
                E(38,      3, 0xD0A397186727310CUL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(37,     78, 0x4B1F406C20B4CBD1UL)), // host state
            new Pin("golden range", 80, 144, 114819, 0xAE0A4C9333B51CDAUL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,    412, 0xBB51C7541FA3FF88UL), // world
                E( 4,     43, 0x0E182AD681719088UL), // drone
                E( 5,   3262, 0x2D9A46C7E5604A75UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,  15765, 0x8EBEC84AEAA40060UL), // wind
                E(13,  21966, 0xC2FD934628FE7385UL), // contacts
                E(21,     27, 0x076BF8AF486FE739UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,      1, 0xAF63BD4C8601B7DFUL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,      1, 0xAF63BD4C8601B7DFUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,   8175, 0x6909F8A29B071CC5UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0xC88E543F54D72485UL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,     18, 0x77E875B1C7B6A32DUL), // input
                E(27,      5, 0x7804B3B6FE0F5A07UL), // stems
                E(28,     19, 0x251001414E14E302UL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    109, 0x17116E7C5D1ABF50UL), // tips
                E(38,      3, 0xD0A397186727310CUL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(37,     78, 0xA75E833F5964E09CUL)), // host state
            new Pin("golden tumble", 80, 144, 58995, 0x3A183ACEA2E13D93UL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,     54, 0x47AACC743C86FA8CUL), // world
                E( 4,     43, 0x0E182AD681719088UL), // drone
                E( 5,   3262, 0x2D9A46C7E5604A75UL), // body
                E(10,      1, 0xAF63BD4C8601B7DFUL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,      1, 0xAF63BD4C8601B7DFUL), // aero
                E(12,     44, 0xEDCFE605E5A80964UL), // wind
                E(13,      1, 0xAF63BD4C8601B7DFUL), // contacts
                E(21,     27, 0x74EA84A8806D5A57UL), // rain
                E(16,      1, 0xAF63BD4C8601B7DFUL), // asymmetry
                E(24,      1, 0xAF63BD4C8601B7DFUL), // placement
                E(17,      1, 0xAF63BD4C8601B7DFUL), // vortex ring
                E(18,      1, 0xAF63BD4C8601B7DFUL), // ground effect
                E(23,      1, 0xAF63BD4C8601B7DFUL), // rotor wake
                E(19,      1, 0xAF63BD4C8601B7DFUL), // flapping
                E(20,      1, 0xAF63BD4C8601B7DFUL), // modes
                E(22,      1, 0xAF63BD4C8601B7DFUL), // interference
                E(25,      1, 0xAF63BD4C8601B7DFUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,      4, 0x4D25767F9DCE13F5UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0x23AB72D37DFC2500UL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,     18, 0x77E875B1C7B6A32DUL), // input
                E(27,      2, 0x08328807B4EB6FEDUL), // stems
                E(28,      1, 0xAF63BD4C8601B7DFUL), // ground
                E(29,      2, 0x08328807B4EB6FEDUL), // crown
                E(30,      1, 0xAF63BD4C8601B7DFUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      1, 0xAF63BD4C8601B7DFUL), // hanging
                E(33,      1, 0xAF63BD4C8601B7DFUL), // members
                E(34,      1, 0xAF63BD4C8601B7DFUL), // part stems
                E(36,      1, 0xAF63BD4C8601B7DFUL), // flat
                E(35,      1, 0xAF63BD4C8601B7DFUL), // tips
                E(38,      3, 0xD94D12186C0F2FB7UL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,      1, 0xAF63BD4C8601B7DFUL), // sockets
                E(42,      1, 0xAF63BD4C8601B7DFUL), // layer face
                E(46,      1, 0xAF63BD4C8601B7DFUL), // bearing pull
                E(43,      1, 0xAF63BD4C8601B7DFUL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,      1, 0xAF63BD4C8601B7DFUL), // hot spot
                E(57,      1, 0xAF63BD4C8601B7DFUL), // stems held
                E(51,      1, 0xAF63BD4C8601B7DFUL), // groove
                E(56,      1, 0xAF63BD4C8601B7DFUL), // gap dust
                E(52,      1, 0xAF63BD4C8601B7DFUL), // strike reach
                E(53,      1, 0xAF63BD4C8601B7DFUL), // wall
                E(59,      1, 0xAF63BD4C8601B7DFUL), // shaft blow
                E(60,     17, 0x286996A0D32CF94DUL), // blade sheet
                E(62,      1, 0xAF63BD4C8601B7DFUL), // free shaft
                E(37,     78, 0xA039EAFB16F42120UL)), // host state
            new Pin("pilot test-range", 80, 144, 133671, 0x5011B3BEE8F60C99UL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,    412, 0xBB51C7541FA3FF88UL), // world
                E( 4,     43, 0x74D4CB7E7645E63EUL), // drone
                E( 5,   3262, 0x182EE606DD7D4607UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,  15765, 0xDEB7744D7BE13281UL), // wind
                E(13,  30391, 0xD66E735D5BEF125FUL), // contacts
                E(21,    297, 0xF05BD0F98D84C6C8UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,     91, 0xFD87CCECACD9C5B9UL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,   5661, 0xB0D498850196ECBDUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,  10026, 0xF3996DFD49B0304DUL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0xA7F3BC96E7C516EEUL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,   1662, 0x55302F1AB44F95B5UL), // input
                E(27,    117, 0xEFA5EC0B0F7F7316UL), // stems
                E(28,     19, 0xDE488B7C6C62D8DFUL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    421, 0x71272CAC83975DB5UL), // tips
                E(38,    370, 0x339B046075DA71A9UL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(63,    115, 0x2801572BFC250E08UL), // accelerometer
                E(37,     78, 0xA539D8BA3322E14DUL)), // host state
            new Pin("pilot farmland", 80, 144, 308055, 0x1245AF5060BEB3FAUL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,    410, 0xD15822067EA3280BUL), // world
                E( 4,     43, 0x74D4CB7E7645E63EUL), // drone
                E( 5,   3262, 0x182EE606DD7D4607UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12, 190164, 0xE9B7584F03842D8DUL), // wind
                E(13,  30391, 0xD66E735D5BEF125FUL), // contacts
                E(21,    297, 0xF05BD0F98D84C6C8UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,     91, 0xFD87CCECACD9C5B9UL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,   5661, 0xB0D498850196ECBDUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,  10013, 0x1A0648F9187C2C27UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0xD7B12848EBBD7766UL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,   1662, 0x55302F1AB44F95B5UL), // input
                E(27,    117, 0xEFA5EC0B0F7F7316UL), // stems
                E(28,     19, 0xDE488B7C6C62D8DFUL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    421, 0x71272CAC83975DB5UL), // tips
                E(38,    370, 0x339B046075DA71A9UL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(63,    115, 0x2801572BFC250E08UL), // accelerometer
                E(37,     78, 0xA539D8BA3322E14DUL)), // host state
            new Pin("pilot hunter-09", 80, 144, 155632, 0xF6A45D63352395C0UL,
                E( 1,     12, 0x40B14906FD4C8B79UL), // flight
                E( 2,     42, 0x698EC969FE919DFCUL), // host
                E( 3,    411, 0xD515D88B60D8CA00UL), // world
                E( 4,     43, 0x74D4CB7E7645E63EUL), // drone
                E( 5,   3262, 0x182EE606DD7D4607UL), // body
                E(10,   3437, 0x4E70D54EE5EFB8C2UL), // propulsion
                E(26,   3014, 0x8EB7157412BB864AUL), // drone internals
                E(11,     69, 0x436994193EE84388UL), // aero
                E(12,  37740, 0xD680EA073128553CUL), // wind
                E(13,  30391, 0xD66E735D5BEF125FUL), // contacts
                E(21,    297, 0xF05BD0F98D84C6C8UL), // rain
                E(16,    109, 0x45705767539BB368UL), // asymmetry
                E(24,     91, 0xFD87CCECACD9C5B9UL), // placement
                E(17,    105, 0xC885D30BDFEE9F22UL), // vortex ring
                E(18,     73, 0xEE252AB6BE500D8FUL), // ground effect
                E(23,     33, 0x0447405B0E6DE5BBUL), // rotor wake
                E(19,    536, 0xB712042E6EEF2E74UL), // flapping
                E(20,    254, 0xE7A6F1E9433B8A7BUL), // modes
                E(22,    383, 0x007673F410FF4397UL), // interference
                E(25,   5661, 0xB0D498850196ECBDUL), // tether
                E(14,      2, 0x08328807B4EB6FEDUL), // runtime objects
                E( 6,   3125, 0x4E69FE611483C267UL), // settings
                E( 7,  10013, 0x1A0648F9187C2C27UL), // randomness
                E(39,     85, 0x93DCF02239D0F939UL), // lens
                E( 8,    120, 0xC914FC0A8A097469UL), // start
                E( 9,  48634, 0xD3B9FC9C513F9104UL), // layouts
                E(15,   1662, 0x55302F1AB44F95B5UL), // input
                E(27,    117, 0xEFA5EC0B0F7F7316UL), // stems
                E(28,     19, 0xDE488B7C6C62D8DFUL), // ground
                E(29,    465, 0xAE7BB796C11C99A7UL), // crown
                E(30,   1219, 0x2C40150355670ABEUL), // hull
                E(31,      2, 0x08328807B4EB6FEDUL), // stem air
                E(32,      2, 0x082F2307B4E88E77UL), // hanging
                E(33,      4, 0xB5D0E0774C7D7499UL), // members
                E(34,      2, 0x082F2307B4E88E77UL), // part stems
                E(36,      2, 0x082F2307B4E88E77UL), // flat
                E(35,    421, 0x71272CAC83975DB5UL), // tips
                E(38,    370, 0x339B046075DA71A9UL), // storm
                E(40,     33, 0xE655D10FA81879E5UL), // gyro
                E(41,    193, 0x3932ED72AE60C82CUL), // sockets
                E(42,      2, 0x082F2307B4E88E77UL), // layer face
                E(46,     26, 0x9DC555261A9BCC5DUL), // bearing pull
                E(48,   2308, 0x1C81E4293DC61FB0UL), // battery
                E(43,     25, 0x59C1D595DD2BF388UL), // socket friction
                E(44,      1, 0xAF63BD4C8601B7DFUL), // passes
                E(50,     18, 0x2FC925DDD89A5042UL), // hot spot
                E(49,     81, 0x9A98CA21B43EB02EUL), // esc
                E(54,     46, 0x1E03FB6E579134C8UL), // esc timing
                E(61,      5, 0xD8E28B612F770844UL), // esc start
                E(57,      2, 0x082F2307B4E88E77UL), // stems held
                E(51,     18, 0x04B8C86891B70067UL), // groove
                E(56,     26, 0x1D0740A78BCFE9F5UL), // gap dust
                E(52,     26, 0xC773F538B3A9C18CUL), // strike reach
                E(53,     11, 0x1CD11689D0F630F2UL), // wall
                E(59,      2, 0x082F2307B4E88E77UL), // shaft blow
                E(60,     17, 0x44A3158A41588B50UL), // blade sheet
                E(62,      2, 0x082F2307B4E88E77UL), // free shaft
                E(63,    115, 0x2801572BFC250E08UL), // accelerometer
                E(37,     78, 0xA539D8BA3322E14DUL)), // host state
        };
    }
}
