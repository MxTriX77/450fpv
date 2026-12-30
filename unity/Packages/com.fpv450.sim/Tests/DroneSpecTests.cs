using System;
using System.Globalization;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // drone.json's schema and validator (DRN-03, design 3): the bootstrap file passes, and a small valid drone of the
    // test's own, mutated one fault at a time, is refused with the fault named.
    public sealed class DroneSpecTests
    {
        // A minimal valid drone, written with ' for " so it reads as JSON. Every number is labelled.
        static string L(string value) => "{'value': " + value + ", 'label': 'assumed'}";

        static string Box(string name, string material, string mass, string position, string size) =>
            "{'name': '" + name + "', 'kind': 'box', 'material': '" + material + "', 'mass_kg': " + L(mass)
            + ", 'position_m': " + L(position) + ", 'size_m': " + L(size) + "}";

        static string Cylinder(string name, string mass, string position, string diameter, string length) =>
            "{'name': '" + name + "', 'kind': 'cylinder', 'material': 'polymer', 'mass_kg': " + L(mass)
            + ", 'position_m': " + L(position) + ", 'diameter_m': " + L(diameter) + ", 'length_m': " + L(length)
            + ", 'axis': " + L("[0, 1, 0]") + "}";

        static string Motor(string position, string spin) =>
            "{'position_m': " + L(position) + ", 'spin': '" + spin + "', 'kv_rpm_per_v': " + L("900")
            + ", 'resistance_ohm': " + L("0.1") + ", 'no_load_current_a': " + L("1") + ", 'rotor_inertia_kg_m2': " + L("6e-5")
            + ", 'magnet_poles': " + L("14") + ", 'esc_tau_s': " + L("0.005") + ", 'esc_current_limit_a': " + L("40") + "}";

        static string Pack(string part) =>
            "{'part': '" + part + "', 'series': " + L("6") + ", 'parallel': " + L("2") + ", 'cell_capacity_ah': " + L("5")
            + ", 'r_cell_ohm': " + L("0.015") + ", 'ocv_v': " + L("[3.0, 3.7, 4.2]") + "}";

        static readonly string Valid = (
            "{'schema': 1, 'name': 'test drone', 'bootstrap': false, 'about': 'a test', 'fields': {'parts': 'words'},"
            + " 'parts': ["
            + Box("body", "carbon", "1.0", "[0, 0, 0]", "[0.1, 0.05, 0.2]") + ", "
            + Box("pack_a", "li_ion", "0.5", "[-0.03, 0.05, 0]", "[0.05, 0.05, 0.1]") + ", "
            + Box("pack_b", "li_ion", "0.5", "[0.03, 0.05, 0]", "[0.05, 0.05, 0.1]") + ", "
            + Cylinder("spool", "0.6", "[0, -0.1, 0]", "0.14", "0.08") + ", "
            + Box("cargo", "polymer", "1.0", "[0, -0.08, 0.1]", "[0.1, 0.12, 0.1]") + ", "
            + Cylinder("leg_rr", "0.03", "[0.08, -0.15, -0.08]", "0.012", "0.3") + ", "
            + Cylinder("leg_fr", "0.03", "[0.08, -0.15, 0.08]", "0.012", "0.3") + ", "
            + Cylinder("leg_rl", "0.03", "[-0.08, -0.15, -0.08]", "0.012", "0.3") + ", "
            + Cylinder("leg_fl", "0.03", "[-0.08, -0.15, 0.08]", "0.012", "0.3")
            + "], 'motors': ["
            + Motor("[0.16, 0.04, -0.16]", "cw") + ", " + Motor("[0.16, 0.04, 0.16]", "ccw") + ", "
            + Motor("[-0.16, 0.04, -0.16]", "ccw") + ", " + Motor("[-0.16, 0.04, 0.16]", "cw")
            + "], 'props': {'diameter_m': " + L("0.254") + ", 'blades': " + L("3") + ", 'pitch_m': " + L("0.127")
            + ", 'k_t_n_per_rad2_s2': " + L("1.5e-5") + ", 'kappa_m': " + L("0.0175") + ", 'reference_rpm': " + L("9000")
            + ", 'static_rpm': " + L("[3000, 9000, 15000]") + ", 'static_thrust_ratio': " + L("[0.98, 1, 1.03]")
            + ", 'static_torque_ratio': " + L("[1.05, 1, 1.01]") + ", 'inflow_advance_ratio': " + L("[0, 0.3, 0.6]")
            + ", 'inflow_thrust_ratio': " + L("[1, 0.55, 0]") + ", 'inflow_torque_ratio': " + L("[1, 0.84, 0.28]")
            + ", 'h_force_n_per_m_s': " + L("0.3") + "},"
            + " 'packs': [" + Pack("pack_a") + ", " + Pack("pack_b") + "],"
            + " 'legs': {'parts': ['leg_rr', 'leg_fr', 'leg_rl', 'leg_fl'], 'stiffness_n_per_m': " + L("20000")
            + ", 'damping_n_s_per_m': " + L("40") + ", 'foot_radius_m': " + L("0.0075") + "},"
            + " 'legs_off': {'removed': ['leg_rr', 'leg_fr', 'leg_rl', 'leg_fl'], 'moved': {'spool': " + L("[0, 0.1, 0]") + "}},"
            + " 'coil': {'part': 'spool', 'spool_mass_kg': " + L("0.2") + ", 'fiber_mass_kg': " + L("0.8")
            + ", 'fiber_length_m': " + L("10000") + "},"
            + " 'payload': {'part': 'cargo', 'mass_min_kg': " + L("0") + ", 'mass_max_kg': " + L("2") + "},"
            + " 'stand': {'material': 'steel', 'post_radius_m': " + L("0.226") + ", 'post_height_m': " + L("0.25")
            + ", 'post_diameter_m': " + L("0.025") + ", 'mass_kg': " + L("2.9") + "},"
            + " 'aero': {'air_density_kg_m3': " + L("1.225") + ", 'body_area_m2': " + L("[0.04, 0.05, 0.05]")
            + ", 'body_center_of_pressure_m': " + L("[0, -0.05, 0]") + ", 'drag_coefficient': " + L("0.9") + "}}"
        ).Replace('\'', '"');

        // The repository's file is p5-drone's researched drone (task 1.2): letter T's three-blade props, the 3115 900 KV
        // motors, two 6S2P packs of 5 Ah cells in parallel (the pilot's 6S4P, 20 Ah), the legs-off build.
        [Test]
        public void TheRepositoryFileIsTheResearchedDrone()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            Assert.That(spec.Bootstrap, Is.False, "p5-drone's file replaces the bootstrap");
            Assert.That(spec.Name, Is.EqualTo("Svinoriz 10 Opto"));
            Assert.That(spec.Props.Blades, Is.EqualTo(3), "letter T's props (D-174)");
            Assert.That(spec.Props.Diameter, Is.EqualTo(0.254));
            double ah = 0;
            foreach (DronePack pack in spec.Packs)
            {
                Assert.That(pack.Series, Is.EqualTo(6), "6S: the motors are rated 3–6S");
                Assert.That(spec.Parts[pack.Part].Material, Is.EqualTo("li_ion"));
                ah += pack.Parallel * pack.CellCapacity;
            }
            Assert.That(ah, Is.InRange(20.0, 35.0), "inside the pilot's 20–35 Ah");
            foreach (DroneMotor motor in spec.Motors) Assert.That(motor.Kv, Is.EqualTo(900));
            Assert.That(spec.LegsOff.Removed.Length, Is.EqualTo(8), "the four legs and their sockets (w17-four-legs 1.2, 1.5: no T-joints, no skids; model 105's took 10, TipTests)");
            Assert.That(spec.LegsOff.Moved.Length, Is.EqualTo(0), "nothing moves (D-050): the coil stays beneath, the bottle on top");
            Assert.That(spec.CameraLens, Is.EqualTo(new Double3(0, 0.015, 0.115)), "the lens where the drone model puts it");

            // DRN-02: prop tip to tip 0.574 m nose-first and 0.706 m on the diagonal, ±5 mm.
            Double3 fr = spec.Motors[1].Position, fl = spec.Motors[3].Position, rl = spec.Motors[2].Position;
            Assert.That(fr.X - fl.X + spec.Props.Diameter, Is.EqualTo(0.574).Within(0.005), "nose-first");
            Assert.That((fr - rl).Length() + spec.Props.Diameter, Is.EqualTo(0.706).Within(0.005), "on the diagonal");
        }

        [Test]
        public void TheBootstrapFixtureIsValidAndMarked()
        {
            DroneSpec spec = BootstrapDrone.Spec();
            Assert.That(spec.Bootstrap, Is.True, "the fixture is p6-flight-core's bootstrap");
            Assert.That(spec.Name, Is.EqualTo("Svinoriz 10 Opto"));
            Assert.That(spec.Motors.Length, Is.EqualTo(4));
            Assert.That(spec.Packs.Length, Is.EqualTo(2));
            Assert.That(spec.Legs.Parts.Length, Is.EqualTo(4));
            Assert.That(spec.LegsOff.Removed, Is.EquivalentTo(spec.Legs.Parts), "the bootstrap's legs-off: the legs alone");
        }

        [Test]
        public void TheTestDroneIsValid()
        {
            DroneSpec spec = DroneSpec.Parse(Valid);
            Assert.That(spec.Parts.Length, Is.EqualTo(9));
            Assert.That(spec.Parts[spec.Coil.Part].Name, Is.EqualTo("spool"));
            Assert.That(spec.Parts[spec.Payload.Part].Name, Is.EqualTo("cargo"));
            Assert.That(spec.Motors[0].Clockwise, Is.True);
            Assert.That(spec.Motors[1].Clockwise, Is.False);
            Assert.That(spec.Props.Blades, Is.EqualTo(3));
            Assert.That(spec.Packs[1].Ocv, Is.EqualTo(new[] { 3.0, 3.7, 4.2 }));
        }

        // Each case: a fault put into the valid drone (find → replace, both with ' for "), and what the refusal says.
        [TestCase("'mass_kg': {'value': 1.0, 'label': 'assumed'}, ", "", "parts[0] (body).mass_kg: missing", TestName = "A part with no mass is refused")]
        [TestCase("'mass_kg': {'value': 1.0, 'label': 'assumed'}", "'mass_kg': {'value': 1.0}", "parts[0] (body).mass_kg.label: missing", TestName = "A number with no label is refused")]
        [TestCase("'mass_kg': {'value': 1.0, 'label': 'assumed'}", "'mass_kg': {'value': 1.0, 'label': 'guessed'}", "parts[0] (body).mass_kg.label: must be one of", TestName = "An unknown label is refused")]
        [TestCase("'mass_kg': {'value': 1.0, 'label': 'assumed'}", "'mass_kg': 1.0", "parts[0] (body).mass_kg: a number carries its label", TestName = "A bare number is refused")]
        [TestCase("'mass_kg': {'value': 1.0, 'label': 'assumed'}", "'mass_kg': {'value': 0, 'label': 'assumed'}", "parts[0] (body).mass_kg: must be above 0", TestName = "A massless part is refused")]
        [TestCase("'name': 'body', ", "'name': 'body', 'colour': 'red', ", "parts[0] (body).colour: is not a field of the schema", TestName = "An unknown field is refused")]
        [TestCase("'material': 'carbon'", "'material': 'unobtainium'", "parts[0] (body).material: 'unobtainium' is not one of", TestName = "An unknown material is refused")]
        [TestCase("'name': 'pack_b'", "'name': 'pack_a'", "parts[2] (pack_a).name: is used twice", TestName = "A part name used twice is refused")]
        [TestCase("[0.16, 0.04, -0.16]", "[0.16, 0.04, 0.17]", "motors[0] (rear right).position_m: is not at the rear right corner", TestName = "A motor out of Betaflight's order is refused")]
        [TestCase("'spin': 'ccw'", "'spin': 'cw'", "motors: the diagonal pairs must spin alike", TestName = "Unbalanced rotor torques are refused")]
        [TestCase("'part': 'spool'", "'part': 'reel'", "coil.part: no part is named 'reel'", TestName = "A reference to no part is refused")]
        [TestCase("'mass_max_kg': {'value': 2, 'label': 'assumed'}", "'mass_max_kg': {'value': 0.5, 'label': 'assumed'}", "payload: the payload part's mass, 1 kg, is outside", TestName = "A payload outside its range is refused")]
        [TestCase("'ocv_v': {'value': [3.0, 3.7, 4.2]", "'ocv_v': {'value': [3.0, 4.2, 3.7]", "packs[0].ocv_v: the voltage must not fall", TestName = "A falling OCV curve is refused")]
        [TestCase("'pitch_m': {'value': 0.127", "'pitch_m': {'value': 0.12345678901234567", "a number with more significant digits than an exact read allows", TestName = "A number past an exact read is refused")]
        [TestCase("'magnet_poles': {'value': 14", "'magnet_poles': {'value': 13", "motors[0] (rear right).magnet_poles: poles come in pairs", TestName = "An odd pole count is refused")]
        [TestCase("'reference_rpm': {'value': 9000", "'reference_rpm': {'value': 9500", "props.reference_rpm: must be one of static_rpm's points", TestName = "A reference rpm off the table is refused")]
        [TestCase("'static_thrust_ratio': {'value': [0.98, 1, 1.03]", "'static_thrust_ratio': {'value': [0.98, 1.01, 1.03]", "props.static_thrust_ratio: both ratios must be 1 at the reference rpm", TestName = "A static curve not 1 at the reference is refused")]
        [TestCase("'inflow_advance_ratio': {'value': [0, 0.3, 0.6]", "'inflow_advance_ratio': {'value': [0, 0.6, 0.3]", "props.inflow: the points must increase", TestName = "A falling advance ratio is refused")]
        [TestCase("'inflow_thrust_ratio': {'value': [1, 0.55, 0]", "'inflow_thrust_ratio': {'value': [1, 0.55]", "props.inflow: the ratios need one value per point", TestName = "A curve short of a point is refused")]
        [TestCase("'schema': 1,", "'schema': 1", "line 1: ", TestName = "Broken JSON is refused with its line")]
        [TestCase(" 'legs_off': {'removed': ['leg_rr', 'leg_fr', 'leg_rl', 'leg_fl'], 'moved': {'spool': {'value': [0, 0.1, 0], 'label': 'assumed'}}},", "", "drone.json.legs_off: missing", TestName = "A drone with no legs-off build is refused")]
        [TestCase("'removed': ['leg_rr', 'leg_fr', 'leg_rl', 'leg_fl']", "'removed': ['leg_rr', 'leg_fr', 'leg_rl']", "legs_off.removed: must take off the leg 'leg_fl'", TestName = "A legs-off build that keeps a leg is refused")]
        [TestCase("'removed': ['leg_rr', 'leg_fr', 'leg_rl', 'leg_fl']", "'removed': ['leg_rr', 'leg_fr', 'leg_rl', 'leg_fl', 'cargo']", "legs_off.removed[4]: the coil and the payload are the loadout's", TestName = "A legs-off build that removes the payload is refused")]
        [TestCase("'moved': {'spool'", "'moved': {'leg_rr'", "legs_off.moved.leg_rr: is removed as well", TestName = "A legs-off build that moves a removed part is refused")]
        [TestCase("'moved': {'spool'", "'moved': {'reel'", "legs_off.moved.reel: no part is named 'reel'", TestName = "A legs-off move of no part is refused")]
        [TestCase("'esc_current_limit_a': {'value': 40", "'esc_current_limit_a': {'value': 'off'", "esc_current_limit_a.value: must be above 0, or \"none\"", TestName = "A current limit of words other than none is refused")]
        public void TheValidatorRefuses(string find, string replace, string expected)
        {
            find = find.Replace('\'', '"');
            Assert.That(Valid.Contains(find), Is.True, "the test's fault must apply: " + find);
            string json = ReplaceFirst(Valid, find, replace.Replace('\'', '"'));
            var e = Assert.Throws<DroneSpecException>(() => DroneSpec.Parse(json));
            Assert.That(string.Join("\n", e.Problems), Does.Contain(expected));
        }

        // D-066: an ESC that senses no current has no limit, "none", which reads as +∞ (Propulsion never limits it).
        [Test]
        public void AnEscWithNoCurrentLimitReadsAsNone()
        {
            string find = "\"esc_current_limit_a\": {\"value\": 40";
            Assert.That(Valid.Contains(find), Is.True);
            DroneSpec spec = DroneSpec.Parse(Valid.Replace(find, "\"esc_current_limit_a\": {\"value\": \"none\""));
            foreach (DroneMotor m in spec.Motors) Assert.That(double.IsPositiveInfinity(m.EscCurrentLimit), Is.True);
            Assert.That(DroneSpec.Parse(Valid).Motors[0].EscCurrentLimit, Is.EqualTo(40));
        }

        // p6-flight-core 1.6c: what the ESC does with its spinning motor on a disarm, a labelled word; a motor that names
        // none freewheels (the specs before model 42), and the repository's is Bluejay 0.19.2 (D-195; Bluejay 0.21 to model 139, D-183; BLHeli_S
        // to model 124).
        [Test]
        public void TheEscsDisarmRuleIsReadFromItsWord()
        {
            string find = "'esc_current_limit_a': {'value': 40".Replace('\'', '"');
            Assert.That(Valid.Contains(find), Is.True);
            foreach (DroneMotor m in DroneSpec.Parse(Valid).Motors) Assert.That(m.EscDisarm, Is.EqualTo(EscDisarm.Freewheel), "none named");
            for (int i = 0; i < DroneSpec.DisarmWords.Length; i++)
            {
                string named = Valid.Replace(find, "\"esc_disarm\": {\"value\": \"" + DroneSpec.DisarmWords[i] + "\", \"label\": \"published\"}, " + find);
                foreach (DroneMotor m in DroneSpec.Parse(named).Motors) Assert.That(m.EscDisarm, Is.EqualTo((EscDisarm)i), DroneSpec.DisarmWords[i]);
            }
            string wrong = Valid.Replace(find, "\"esc_disarm\": {\"value\": \"blheli_32\", \"label\": \"published\"}, " + find);
            var e = Assert.Throws<DroneSpecException>(() => DroneSpec.Parse(wrong));
            Assert.That(e.Message, Does.Contain("esc_disarm.value: must be one of freewheel, blheli_s"));
            foreach (DroneMotor m in RepositoryDrone.Spec().Motors) Assert.That(m.EscDisarm, Is.EqualTo(EscDisarm.Bluejay019), "the repository's");
        }

        [Test]
        public void EveryProblemIsListedInOneRun()
        {
            string json = Valid
                .Replace("\"label\": \"assumed\"}, \"position_m\"", "\"label\": \"guessed\"}, \"position_m\"")
                .Replace("\"spin\": \"cw\"", "\"spin\": \"up\"");
            var e = Assert.Throws<DroneSpecException>(() => DroneSpec.Parse(json));
            Assert.That(e.Problems.Count, Is.GreaterThanOrEqualTo(2 + 9), string.Join("\n", e.Problems));
        }

        // The deterministic number read gives the correctly rounded value, which is what CoreCLR's double.Parse gives.
        [TestCase("0.1")]
        [TestCase("0.143")]
        [TestCase("-0.15981")]
        [TestCase("0.08485")]
        [TestCase("1.5499e-5")]
        [TestCase("1.5499E-05")]
        [TestCase("4.2")]
        [TestCase("25.497")]
        [TestCase("10000")]
        [TestCase("2.5e3")]
        [TestCase("123456789012345")]
        [TestCase("0.000123456789012345")]
        [TestCase("9007199254740992")]
        [TestCase("1e22")]
        [TestCase("3.0000000000000000000000")]
        public void ANumberIsReadExactly(string text)
        {
            double expected = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
            Assert.That(BitConverter.DoubleToInt64Bits(DetJson.ParseNumber(text)), Is.EqualTo(BitConverter.DoubleToInt64Bits(expected)), text);
        }

        // Where the runtimes part: Unity's Mono parses "-0" as +0 and CoreCLR as −0 (the EditMode run showed it). The
        // core never calls double.Parse, and DetJson reads IEEE's −0 on both.
        [Test]
        public void MinusZeroIsMinusZeroOnEveryRuntime()
        {
            Assert.That(BitConverter.DoubleToInt64Bits(DetJson.ParseNumber("-0")), Is.EqualTo(BitConverter.DoubleToInt64Bits(-0.0)));
            Assert.That(BitConverter.DoubleToInt64Bits(DetJson.ParseNumber("-0.0e5")), Is.EqualTo(long.MinValue));
        }

        [TestCase("0.12345678901234567")]
        [TestCase("1e23")]
        [TestCase("1e-30")]
        [TestCase("01")]
        [TestCase(".5")]
        [TestCase("1.")]
        [TestCase("+1")]
        public void ANumberPastAnExactReadOrOutsideJsonIsRefused(string text)
        {
            Assert.Throws<FormatException>(() => DetJson.ParseNumber(text));
        }

        // p7f-damage 1.1b, "The blade's tables are labelled and add up": drone.json's props.blade and motors[].internals
        // read, every value with its label and its note (the loader refuses one without); the blades and the hub weigh the
        // flown prop's 23.3 g within 0.1 g (w27-pilot-flight 1.9h-1; the hand's 23.30 g, blade_sheet3.py section 4, the blades' roots inside the first span counted), and with the bell
        // they turn inside the rotor inertia's ±30 % band; its sections carry the fit to the props' static thrust and torque; and a
        // copy without one material value, without a note, with a blade of the wrong mass, with the two-blade sheet's own mass or
        // with a fourth blade is refused, naming the field.
        [Test]
        public void TheBladesTablesAreLabelledAndAddUp()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            PropBlade b = spec.Blade;
            Assert.That(b, Is.Not.Null, "props.blade");
            Assert.That(spec.Internals, Has.Length.EqualTo(4), "motors[].internals");
            Assert.That(b.Stations.Length, Is.EqualTo(40));
            Assert.That(b.Conditioned, Is.True, "the in-service blade's material");

            double radius = spec.Props.Diameter / 2, prop = spec.Parts[spec.PartIndex("prop_rr")].Mass;
            Assert.That(prop, Is.EqualTo(0.0233), "the three-blade prop (D-174)");
            Assert.That(spec.Props.Blades * b.BladeMass(radius) + b.HubMass, Is.EqualTo(0.0233).Within(1e-4), "the blades and the hub");
            Assert.That((spec.ZeroLiftAngle, spec.ProfileDrag), Is.EqualTo(((double?)-0.0552, (double?)0.052)), "the sections' fit (blade_sheet3.py section 1)");
            // The rotor's inertia (8.0e-5 kg·m², ±30 %) is the prop's and the bell's, about 35 g of magnets and can at 17 mm
            // (rotor_inertia_kg_m2's note): the sheet's blades and hub (the hand's 7.13e-5) with that bell are inside its band.
            double rotor = spec.Motors[0].RotorInertia, bell = 0.035 * 0.017 * 0.017;
            Assert.That(b.Inertia(radius, spec.Props.Blades) + bell, Is.InRange(0.7 * rotor, 1.3 * rotor));
            foreach (MotorInternals m in spec.Internals) Assert.That(m, Is.EqualTo(spec.Internals[0]), "the four motors alike");
            Assert.That(spec.Internals[0].BearingStaticRating, Is.EqualTo(276), "the 685ZZ's C0r");

            // Each case edits the first line that starts with its key: drops it, drops its note, thickens the root station by
            // 4 mm (0.5 g on the three blades), gives the sheet a mass of its own (model 124's field), or a prop a fourth blade.
            string text = RepositoryDrone.Text().Replace("\r\n", "\n");
            foreach ((string key, Func<string, string> edit, string expected) in new (string, Func<string, string>, string)[]
                     {
                         ("      \"fracture_energy_j_per_m2\": ", line => "", "props.blade.fracture_energy_j_per_m2: missing"),
                         ("        \"gap_m\": ", line => "", "motors[0] (rear right).internals.gap_m: missing"),
                         ("      \"hardness_pa\": ", line => line.Substring(0, line.IndexOf(", \"note\"", StringComparison.Ordinal)) + "},\n",
                             "props.blade.hardness_pa.note: missing"),
                         ("      \"thickness_m\": ", line => line.Replace("0.0044581", "0.0084581"), "props.blade.thickness_m: the blades and the hub weigh"),
                         ("      \"profile_drag\": ", line => line.Replace("profile_drag", "prop_mass_kg"), "props.blade.prop_mass_kg"),
                         ("    \"blades\": ", line => line.Replace("\"value\": 3,", "\"value\": 4,"), "props.blades: the step's record has slots for 3 blades a prop"),
                     })
            {
                int at = text.IndexOf("\n" + key, StringComparison.Ordinal) + 1, end = text.IndexOf('\n', at) + 1;
                Assert.That(at, Is.GreaterThan(0), key);
                string copy = text.Substring(0, at) + edit(text.Substring(at, end - at)) + text.Substring(end);
                var e = Assert.Throws<DroneSpecException>(() => DroneSpec.Parse(copy), key);
                Assert.That(string.Join("\n", e.Problems), Does.Contain(expected));
            }
        }

        // p7f-damage 1.1b, "A new blade is whole", the tables' half (the blade's state, each tip at 1 and every chord share at
        // 1, comes with 1.2's BladeState): the file's blade runs from 0.1 R to the tip, with the measured prop's chord and pitch at every
        // station (docs/reviews/prop-root-sheet.md) and no set; the flapping's 19 stations read that chord and those angles less the
        // zero-lift line (w27-pilot-flight 1.9h-1). The known-wrong, the published 5 inches' helix, stands 34° over the root station's angle
        // and 3° under it at 75 mm.
        [Test]
        public void ANewBladeIsWhole()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            PropBlade b = spec.Blade;
            int last = b.Stations.Length - 1;
            Assert.That(b.Stations[0] - b.Span / 2, Is.EqualTo(0.1).Within(1e-12), "from 0.1 R");
            Assert.That(b.Stations[last] + b.Span / 2, Is.EqualTo(1).Within(1e-12), "to the tip");
            RotorFlappingSpec f = spec.BuildFlapping();
            for (int k = 0; k <= last; k++)
            {
                double x = b.Stations[k];
                Assert.That(b.Chord[k], Is.EqualTo(DamageTests.Reference("chord_mm", x) * 1e-3).Within(1e-7), "the measured chord at station " + k);
                Assert.That(b.SectionAngle[k], Is.EqualTo(DamageTests.Reference("pitch_deg", x) * Math.PI / 180).Within(1e-6), "the measured pitch, no set, at station " + k);
                Assert.That(spec.BladeLeadingEdge[k], Is.EqualTo(DamageTests.Reference("le_mm", x) * 1e-3).Within(1e-7), "the measured leading edge at station " + k);
                Assert.That(spec.BladeTrailingEdge[k], Is.EqualTo(DamageTests.Reference("te_mm", x) * 1e-3).Within(1e-7), "the measured trailing edge at station " + k);
            }
            // By hand (blade_sheet3.py, its section 4), the roots at 11 mm left out: with them it would be 2.3745e-5.
            Assert.That(b.BladeInertia(0.127), Is.EqualTo(2.37061e-5).Within(0.02).Percent, "a blade's moment of inertia about the shaft, kg·m²");
            Assert.That(spec.Props.Pitch, Is.EqualTo(0.127), "the flown prop's 5 inches");
            Assert.That(f.SheetAngles, Is.True);
            for (int k = 0; k < f.Stations.Length - 1; k++)
            {
                double x = f.Stations[k];
                Assert.That(f.Chords[k], Is.EqualTo(DamageTests.Reference("chord_mm", x) * 1e-3).Within(1.5e-4), "the flapping's chord at " + x);
                Assert.That(f.Angles[k], Is.EqualTo(DamageTests.Reference("pitch_deg", x) * Math.PI / 180 - f.ZeroLiftAngle).Within(3e-3), "its angle at " + x); // 0.17° at 0.1 R, under the first station's middle
            }
            double root = f.HelixAngle(spec.Props.Pitch, b.Stations[0]) + f.ZeroLiftAngle - b.SectionAngle[0], at75 = f.HelixAngle(spec.Props.Pitch, 75.0 / 127) + f.ZeroLiftAngle - b.AngleAt(75.0 / 127);
            Assert.That(root * 180 / Math.PI, Is.EqualTo(34.2).Within(0.1), "the known-wrong at the root station");
            Assert.That(at75 * 180 / Math.PI, Is.EqualTo(-2.9).Within(0.1), "the known-wrong at 75 mm");
            f.OnTheHelix(spec.Props.Pitch);
            Assert.That((f.SheetAngles, f.Angles[0]), Is.EqualTo((false, f.HelixAngle(spec.Props.Pitch, 0.1))), "the switch");
        }

        // ---- w24-flight-fixes 1.2 (D-148, D-086): the canister as photo W hangs it, the balance on the rotors' centre ----

        static void Print(string s) => TestContext.Progress.WriteLine(s);

        // The rotors' centre: the four hubs' mean, body m.
        static Double3 RotorsCentre(DroneSpec spec)
        {
            Double3 c = default;
            foreach (DroneMotor m in spec.Motors) c += m.Position * 0.25;
            return c;
        }

        // The nominal centre of mass's plan offset from the rotors' centre (x across, z along), m, at a payload and the line left
        // on the spool (1 full, 0 empty), legs on or off.
        static Double3 Offset(DroneSpec spec, double payload, double left, bool legs) =>
            spec.BuildMass(new Loadout { Payload = payload, Legs = legs, CoilPaidOut = (1 - left) * spec.Coil.FiberLength }).Properties.CenterOfMass
            - RotorsCentre(spec);

        // "The nominal centre of mass sits on the rotors' centre at every payload and spool fill" (D-086, D-148): drone.json's exact
        // build, both builds, every payload of the sim core's range in 0.1 kg steps (drone.json's payload.mass_min_kg to mass_max_kg)
        // and the spool from full to empty in tenths, within 1 mm of the hubs' mean in plan. The coil, the one mass that changes in
        // flight, lies on it, and the canister balances the stack (fore-aft-balance.md §5), so no fill or payload moves it; model
        // 110's hang (the coil 38.5 mm and the canister 23 mm ahead) is the known-wrong, 2–9 mm ahead.
        [Test]
        public void TheNominalCentreOfMassIsOnTheRotorsCentre()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            Double3 centre = RotorsCentre(spec);
            Assert.That(spec.Parts[spec.Coil.Part].Position.Z, Is.EqualTo(centre.Z).Within(1e-12), "the coil on the rotors' centre fore and aft");
            Assert.That(spec.Parts[spec.Coil.Part].Position.X, Is.EqualTo(centre.X).Within(1e-12), "and across");
            int tenths = (int)Math.Round(spec.Payload.MaxMass * 10);
            double most = 0;
            foreach (bool legs in new[] { true, false })
            for (int p = (int)Math.Round(spec.Payload.MinMass * 10); p <= tenths; p++)
            for (int fill = 0; fill <= 10; fill++)
            {
                Double3 o = Offset(spec, p / 10.0, fill / 10.0, legs);
                most = Math.Max(most, Math.Max(Math.Abs(o.X), Math.Abs(o.Z)));
                Assert.That(Math.Abs(o.Z), Is.LessThanOrEqualTo(0.001), $"fore-aft at {p / 10.0} kg, the spool {fill * 10} % full, legs {(legs ? "on" : "off")}");
                Assert.That(Math.Abs(o.X), Is.LessThanOrEqualTo(0.001), "across");
            }
            Print($"payload {spec.Payload.MinMass}–{spec.Payload.MaxMass} kg, full to empty, legs on and off: the centre of mass at most {most * 1e3:F6} mm "
                + "off the rotors' centre in plan (derived)");
            foreach (double payload in new[] { 0.0, 1.0, spec.Payload.MaxMass })
                Print($"  {payload:F1} kg: CoM z {Offset(spec, payload, 1, true).Z * 1e3:F4} / {Offset(spec, payload, 0.5, true).Z * 1e3:F4} / "
                    + $"{Offset(spec, payload, 0, true).Z * 1e3:F4} mm full / half / empty, legs on");

            // The known-wrong: model 110's hang, the coil and its canister ahead of the stack.
            string text = RepositoryDrone.Text();
            foreach ((string now, string then) in new[]
                     {
                         ("\"position_m\": {\"value\": [0, -0.103119, 0]", "\"position_m\": {\"value\": [0, -0.104859, 0.038455]"),
                         ("\"position_m\": {\"value\": [0, -0.1044, -0.0104348]", "\"position_m\": {\"value\": [0, -0.109, 0.023]"),
                     })
            {
                Assert.That(text.Contains(now), Is.True, now);
                text = ReplaceFirst(text, now, then);
            }
            DroneSpec old = DroneSpec.Parse(text.Replace("[0, 0.1218693434, 0.9925461516]", "[0, 0.2588190451, 0.9659258263]"));
            Print($"model 110's hang: {Offset(old, 0, 1, true).Z * 1e3:F1} mm ahead at 0 kg on a full spool, {Offset(old, 1.0, 0.5, true).Z * 1e3:F1} mm at the "
                + $"nominal 1 kg half paid out, {Offset(old, spec.Payload.MaxMass, 0, true).Z * 1e3:F1} mm at {spec.Payload.MaxMass:F1} kg empty (derived)");
            Assert.That(Offset(old, 0, 1, true).Z, Is.EqualTo(0.0094).Within(0.0001), "the known-wrong: 9.4 mm ahead (fore-aft-balance.md §5's +9.1 on model 64's legs)");
            Assert.That(Offset(old, 1.0, 0.5, true).Z, Is.EqualTo(0.0052).Within(0.0001), "and 5.2 mm at the nominal (§5's +5.1)");
        }

        // A shape's lowest point, body m: a sphere's or a capsule's lower core end less its radius.
        static double Lowest(in Contact.ContactShape s) => Math.Min(s.A.Y, s.B.Y) - s.Radius;

        // "The canister as photo W shows it" (D-148; docs/object-sheets/drone.md, Letter W): its axis about 7° rear-down, and its
        // lowest point 65 ± 14 mm over the legs' tips (51–79 mm), both as drawn (the body's rear rim from its part, the nozzle's
        // mouth from its capsule: drone.py draws the mouth's face at the capsule's end, its radius the mouth's) and as the flight
        // feels it (every canister contact shape); the line's exit (tether.json) at the nozzle capsule's end, down its axis.
        [Test]
        public void TheCanisterHangsAsPhotoWShowsIt()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            Contact.MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            Contact.ContactSpec contacts = spec.BuildContacts(spec.Nominal, materials, hash);
            double tips = double.PositiveInfinity, felt = double.PositiveInfinity;
            Contact.ContactShape nozzle = default;
            foreach (Contact.ContactShape s in contacts.Shapes)
            {
                if (s.Role == Contact.ContactRole.Support) tips = Math.Min(tips, Lowest(s));
                if (s.Part != spec.Coil.Housing) continue;
                felt = Math.Min(felt, Lowest(s));
                if (s.Name == "coil_nozzle") nozzle = s;
            }
            DronePart can = spec.Parts[spec.Coil.Housing];
            Double3 w = can.Axis * (1 / can.Axis.Length());
            double lie = Math.Asin(w.Y) * 180 / Math.PI;
            double rim = can.Position.Y - can.Length / 2 * Math.Abs(w.Y) - can.Diameter / 2 * Math.Sqrt(1 - w.Y * w.Y);
            Double3 along = (nozzle.A - nozzle.B) * (1 / (nozzle.A - nozzle.B).Length());
            Double3 tip = nozzle.A + along * nozzle.Radius;
            double mouth = tip.Y - nozzle.Radius * Math.Sqrt(1 - along.Y * along.Y), drawn = Math.Min(rim, mouth);
            Print($"the canister's axis {lie:F2}° rear-down (W: about 7°); over the tips (y {tips:F4} m): its rear rim {(rim - tips) * 1e3:F1} mm, "
                + $"the nozzle's mouth {(mouth - tips) * 1e3:F1} mm, its contact shapes {(felt - tips) * 1e3:F1} mm (W: 65 ± 14 mm); the nozzle's tip "
                + $"({tip.X:F6}, {tip.Y:F6}, {tip.Z:F6}) m, {(Math.Min(spec.Motors[0].Position.Z, spec.Motors[2].Position.Z) - tip.Z) * 1e3:F1} mm aft of the "
                + $"rear motors' axis, the line leaving {Math.Asin(-along.Y) * 180 / Math.PI:F2}° down (derived)");
            Assert.That(lie, Is.EqualTo(7.0).Within(0.5), "W's lie, rear-down");
            Assert.That(drawn - tips, Is.InRange(0.051, 0.079), "the drawn canister's lowest point over the tips");
            Assert.That(felt - tips, Is.InRange(0.051, 0.079), "the flight's canister shapes' lowest point over the tips");
            Assert.That(Math.Asin(-along.Y) * 180 / Math.PI, Is.EqualTo(27.5).Within(0.01), "D-086: the line leaves its hole 27.5° down");

            double[] exit = TetherScenarios.Table().Row("spool.exit_position_m").Values, toward = TetherScenarios.Table().Row("spool.exit_direction").Values;
            Assert.That((new Double3(exit[0], exit[1], exit[2]) - tip).Length(), Is.LessThan(2e-6), "the line's exit is the nozzle's tip");
            Assert.That((new Double3(toward[0], toward[1], toward[2]) - along).Length(), Is.LessThan(3e-6), "and leaves down its axis");
        }

        // "A table of each surface's deepest set-down against the clearance" (w24's analysis, item 2): the legs-on drone at its
        // heaviest (the top payload, a full spool) set down by the start (ContactModel.SetDown) on each surface's stub floor in each
        // weather's moisture (Sunny dry, Rain wet, the Severe thunderstorm saturated), over 16 seeds of the start's draws
        // (leg.setdown, 1–1.5 times each tip's share): the tips' deepest set-down and rest sink, and the canister's contact shapes'
        // lowest point over the floor where the start leaves the body, against their clearance over the tips (photo W's 65 mm drawn,
        // its shapes' 70 mm), and how each start came to rest (model 111, w24-flight-fixes 1.1: on its four tips, as a rigid frame
        // with every shape that reaches the ground bearing, or refused and settled by its own physics). A set-down past the
        // clearance starts the canister on the ground, which the frame's rest bears; the table is printed for the physics
        // engineer's sign-off.
        [Test]
        public void EachSurfacesDeepestSetDownAgainstTheCanistersClearance()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var heaviest = new Loadout { Payload = spec.Payload.MaxMass, Legs = true, CoilPaidOut = 0 };
            Contact.MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            Contact.SurfaceTable table = SoilScenarios.Table();
            double tips = double.PositiveInfinity, canister = double.PositiveInfinity;
            foreach (Contact.ContactShape s in spec.BuildContacts(heaviest, materials, hash, table).Shapes)
            {
                if (s.Role == Contact.ContactRole.Support) tips = Math.Min(tips, Lowest(s));
                if (s.Part == spec.Coil.Housing) canister = Math.Min(canister, Lowest(s));
            }
            double clearance = canister - tips, standing = SoilScenarios.Standing(spec);
            const int seeds = 16;
            Print($"{spec.Payload.MaxMass:F1} kg on a full spool, {seeds} seeds a row; the canister's shapes {clearance * 1e3:F1} mm over the tips "
                + "(drawn 65 mm, photo W's), all derived:");
            Print("surface        moisture   deepest  rest sink  canister over the floor  margin  tips/frame/refused");
            int reached = 0, onFrame = 0, refused = 0;
            foreach (Contact.SurfaceRow row in table.Surfaces)
            foreach (Wind.RainLevel rain in new[] { Wind.RainLevel.Sunny, Wind.RainLevel.Rain, Wind.RainLevel.SevereThunderstorm })
            {
                double deepest = 0, rest = 0, lowest = double.PositiveInfinity;
                var outcomes = new int[4];
                for (ulong seed = 1; seed <= seeds; seed++)
                {
                    FlightSetup setup = SoilScenarios.Setup(spec, SoilScenarios.Floor(row.Name), new Double3(0, standing, 0), rain, seed);
                    setup.Mass = spec.BuildMass(heaviest);
                    setup.Contacts = spec.BuildContacts(heaviest, materials, hash, table);
                    var core = new FlightCore(setup);
                    outcomes[(int)core.Contacts.StartOutcome]++;
                    double up = core.State.Attitude.Rotate(new Double3(0, 1, 0)).Y, height = core.State.Position.Y;
                    Assert.That(Math.Abs(height - standing) < 0.3 && up > Math.Cos(30 * Math.PI / 180), Is.True, "the start stays near its placed pose");
                    for (int c = 0; c < 4; c++)
                    {
                        Assert.That(core.Contacts.StartDeepest(c), Is.GreaterThanOrEqualTo(core.Contacts.StartSink(c)), "a tip rests at or above its deepest");
                        Assert.That(core.Contacts.StartSink(c), Is.GreaterThanOrEqualTo(0), "and in the ground");
                        deepest = Math.Max(deepest, core.Contacts.StartDeepest(c));
                        rest = Math.Max(rest, core.Contacts.StartSink(c));
                    }
                    foreach (Contact.ContactShape s in core.Contacts.Spec.Shapes)
                    {
                        if (s.Part != spec.Coil.Housing) continue;
                        double a = (core.State.Position + core.State.Attitude.Rotate(s.A)).Y, b = (core.State.Position + core.State.Attitude.Rotate(s.B)).Y;
                        lowest = Math.Min(lowest, Math.Min(a, b) - s.Radius);
                    }
                }
                onFrame += outcomes[(int)Contact.SetDownOutcome.Frame];
                refused += outcomes[(int)Contact.SetDownOutcome.Refused];
                if (lowest <= 0) reached++;
                Print($"{row.Name,-14} {Contact.SurfaceTable.MoistureOf(rain),-9} {deepest * 1e3,5:F1} mm {rest * 1e3,7:F1} mm {lowest * 1e3,21:F1} mm "
                    + $"{(clearance - deepest) * 1e3,7:F1} {outcomes[(int)Contact.SetDownOutcome.Tips],6}/{outcomes[(int)Contact.SetDownOutcome.Frame]}/{outcomes[(int)Contact.SetDownOutcome.Refused]}");
            }
            Print($"the canister's shapes start on the floor in {reached} of {table.Surfaces.Length * 3} rows; of {table.Surfaces.Length * 3 * seeds} starts "
                + $"{onFrame} rest as a frame, {refused} refused");
            Assert.That(clearance, Is.InRange(0.051, 0.079), "W's clearance, as the flight feels it");
        }

        static string ReplaceFirst(string s, string find, string replace)
        {
            int i = s.IndexOf(find, StringComparison.Ordinal);
            return s.Substring(0, i) + replace + s.Substring(i + find.Length);
        }
    }
}
