using System;
using System.IO;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Control;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using Fpv450.Sim.Tether;
using Fpv450.Sim.Wind;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    /// <summary>
    /// air-and-battery's air (w26-air-and-battery 1.1, design 1): the air's state, the reference flight's bits, its reach into every
    /// force it makes, and its log. The hover's and the full command's literals are tools/flightbench/handcalc/air.py's, printed from
    /// drone.json as it is (TST-06); a change to the props' tables or the motors moves them, and the script is run again.
    /// </summary>
    public sealed class AirTests
    {
        static long Bits(double x) => BitConverter.DoubleToInt64Bits(x);

        static string F(double x, string format) => x.ToString(format, System.Globalization.CultureInfo.InvariantCulture);

        // The spec's airs, by name, as the setup's presets make them (design 1.6) and the spec names the heights.
        static readonly string[] Names = { "Frost", "Cold", "Hot", "Mild at 1000 m", "Mild at 1500 m" };

        static AirSpec Named(int k) => k switch
        {
            0 => AirScenario.Frost,
            1 => AirScenario.Cold,
            2 => AirScenario.Hot,
            3 => AirScenario.Mild(1000),
            _ => AirScenario.Mild(1500),
        };

        // spec "Exact ones": at the reference every ratio has the bits of 1.0 and the difference those of +0.0.
        [Test]
        public void TheReferenceAirIsExactlyOne()
        {
            var a = new Air(new AirSpec());
            Clauses.All(c =>
            {
                c.That(Bits(a.DensityRatio), Is.EqualTo(Bits(1.0)), "the density's ratio");
                c.That(Bits(a.ViscosityRatio), Is.EqualTo(Bits(1.0)), "the viscosity's ratio");
                c.That(Bits(a.KinematicRatio), Is.EqualTo(Bits(1.0)), "the kinematic viscosity's ratio");
                c.That(Bits(a.ConductivityRatio), Is.EqualTo(Bits(1.0)), "the conductivity's ratio");
                c.That(Bits(a.PressureRatio), Is.EqualTo(Bits(1.0)), "the pressure's ratio");
                c.That(Bits(RainField.FallSpeedRatio(a.DensityRatio)), Is.EqualTo(Bits(1.0)), "the drops' fall speed's ratio");
                c.That(Bits(a.TemperatureDifference), Is.EqualTo(Bits(0.0)), "the temperature's difference from 15 °C");
                c.That(Bits(a.VapourPressure), Is.EqualTo(Bits(0.0)), "dry");
                c.That(Bits(a.Density), Is.EqualTo(Bits(1.225)), "the standard's density");
            });
        }

        // spec "The seasons' and the heights' density": design 1.2's hand values, and the ideal-gas law for dry air and vapour with
        // the published gas constants written out here (R_d 287.05287, R_v = R*/M_w), independent of the code's ratio form.
        [Test]
        public void DensityFollowsTheGasLaw()
        {
            double[] hand = { 1.1156, 1.0530, 0.9430, 0.8870, 0.8345 };
            const double Rd = 287.05287, Rv = 8.314462618 / 0.01801528;
            Clauses.All(c =>
            {
                for (int k = 0; k < Names.Length; k++)
                {
                    AirSpec s = Named(k);
                    var a = new Air(s);
                    double tk = s.Temperature + 273.15, p = 101325 * Math.Pow(1 - 0.0065 * s.Elevation / 288.15, 5.25588);
                    double e = s.Humidity * 611.2 * Math.Exp(17.67 * s.Temperature / (s.Temperature + 243.5));
                    double rho = (p - e) / (Rd * tk) + e / (Rv * tk);
                    TestContext.Out.WriteLine($"{Names[k]}: σ {F(a.DensityRatio, "0.00000")} (hand {F(hand[k], "0.0000")}), the gas law's "
                        + $"{F(rho, "0.00000")} kg/m³ against {F(a.Density, "0.00000")}, p {F(a.Pressure, "0")} Pa, e {F(a.VapourPressure, "0.0")} Pa");
                    c.That(a.DensityRatio, Is.EqualTo(hand[k]).Within(0.0005), Names[k] + ": the hand's σ");
                    c.That(a.Density, Is.EqualTo(rho).Within(0.0005 * rho), Names[k] + ": the gas law's density");
                }
            });
        }

        // spec "The seasons' and the heights' density": Sutherland's law, μ = β·T^1.5/(T + S) (β 1.458e-6, S 110.4 K), at the
        // standard's sea level 1.7894e-5 Pa·s, and the hand's ratios.
        [Test]
        public void ViscosityFollowsSutherland()
        {
            double Mu(double t) => 1.458e-6 * Math.Pow(t + 273.15, 1.5) / (t + 273.15 + 110.4);
            double[] hand = { 0.9170, 0.9590, 1.0399 };
            Clauses.All(c =>
            {
                c.That(Mu(15), Is.EqualTo(1.7894e-5).Within(0.00005e-5), "the standard atmosphere's sea-level viscosity");
                for (int k = 0; k < 3; k++)
                {
                    var a = new Air(Named(k));
                    TestContext.Out.WriteLine($"{Names[k]}: m {F(a.ViscosityRatio, "0.00000")} (hand {F(hand[k], "0.0000")}), n_ν {F(a.KinematicRatio, "0.0000")}");
                    c.That(a.ViscosityRatio, Is.EqualTo(hand[k]).Within(0.0005), Names[k] + ": the hand's ratio");
                    c.That(a.ViscosityRatio, Is.EqualTo(Mu(Named(k).Temperature) / Mu(15)).Within(1e-12), Names[k] + ": Sutherland's law");
                    c.That(a.KinematicRatio, Is.EqualTo(a.ViscosityRatio / a.DensityRatio).Within(1e-15), Names[k] + ": ν/ν₀ = m/σ");
                }
                c.That(new Air(AirScenario.Mild(1500)).ViscosityRatio, Is.EqualTo(1.0), "the height alone leaves the viscosity");
            });
        }

        // spec "No golden moves": each golden with the reference air is its pin, every record and event (the powered flight's states over
        // its 10 s), and a golden's header, which has no air, keeps its bytes: the air's entry is written only with an air.
        [Test]
        public void AFlightAtTheReferenceAirKeepsItsBits()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            const int at = LogFormat.StepSize;
            Action<FlightSetup> reference = s => s.Air = new AirSpec();
            WindSetup calm = WindSetup.Of(WindLevel.Calm);
            ulong powered = GoldenFlights.FlyPowered(spec, out FlightCore core, layout: at, edit: reference);
            Assert.That(core.Air, Is.Not.Null, "the flight has its air");
            ulong rain = GoldenFlights.FlyPowered(spec, out _, wind: calm, rain: RainLevel.SevereThunderstorm, layout: at, edit: reference);
            ulong storm = GoldenFlights.FlyPowered(spec, out _, wind: calm, rain: RainLevel.SevereThunderstorm, storm: true, layout: at, edit: reference);
            ulong contact = GoldenFlights.FlyContact(spec, out _, layout: at, edit: reference);
            ulong range = GoldenFlights.FlyRange(spec, out _, layout: at, edit: reference);
            // The tether golden's own line named outright: an edit alone makes FlyContact fly the kept audits' older line.
            ulong tether = GoldenFlights.FlyContact(spec, out _, tether: true, beforeDesign25: false, slidingTrail: false, beforeDesign18: false,
                wakeReach4R: false, airlessTrail: false, beforeDesign21: false, layout: at, edit: reference);

            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            byte[] without = LogHeader.For(setup, new FlightCore(setup)).Encode();
            setup.Air = new AirSpec();
            byte[] with = LogHeader.For(setup, new FlightCore(setup)).Encode();
            LogHeader back = LogHeader.Read(new MemoryStream(without));
            Clauses.All(c =>
            {
                c.That(powered, Is.EqualTo(GoldenFlights.PoweredHash), "powered");
                c.That(rain, Is.EqualTo(GoldenFlights.RainPoweredHash), "rain");
                c.That(storm, Is.EqualTo(GoldenFlights.StormPoweredHash), "storm");
                c.That(contact, Is.EqualTo(GoldenFlights.ContactHash), "contact");
                c.That(range, Is.EqualTo(GoldenFlights.RangeHash), "range");
                c.That(tether, Is.EqualTo(GoldenFlights.TetherHash), "tether");
                c.That(back.Air, Is.Null, "a flight without an air writes no air entry");
                c.That(with.Length - without.Length, Is.EqualTo(2 + 4 + 7 * 8), "the air's entry is the only difference: its tag, its length and seven numbers");
            });
        }

        // The hand calculation's hover (air.py, drone.json as it is; the spec's 0.948, 0.975, 1.029, 1.061, 1.093): rotor speed ×, then the
        // mixer's move in points, Frost, Cold, Hot, 1000 m, 1500 m, with 1 kg and with 3 kg of cargo.
        static readonly double[][] HandRpm = { new[] { 0.9476, 0.9749, 1.0293, 1.0607, 1.0930 }, new[] { 0.9480, 0.9751, 1.0291, 1.0603, 1.0923 } };
        static readonly double[][] HandPoints = { new[] { -2.26, -1.08, +1.26, +2.62, +4.02 }, new[] { -2.74, -1.31, +1.54, +3.19, +4.90 } };
        static readonly double[] Cargo = { 1, 3 };

        // The hovers of the spec's airs, [cargo][air], and the reference's [cargo].
        static AirScenario.Hover[][] Hovers(out AirScenario.Hover[] reference)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            reference = new AirScenario.Hover[2];
            var hovers = new AirScenario.Hover[2][];
            for (int m = 0; m < 2; m++)
            {
                reference[m] = AirScenario.Fly(AirScenario.Setup(spec, Cargo[m], new AirSpec()));
                hovers[m] = new AirScenario.Hover[Names.Length];
                for (int k = 0; k < Names.Length; k++) hovers[m][k] = AirScenario.Fly(AirScenario.Setup(spec, Cargo[m], Named(k)));
            }
            return hovers;
        }

        // spec "The hover follows the density": the mean rotor speed is the hand's within 0.3 %, and the motor current the reference
        // hover's within 1 % (the torque at the weight's thrust is the same in every air: Q = κ·T·f_Q/f_T).
        [Test]
        public void TheHoverFollowsTheDensity()
        {
            AirScenario.Hover[][] hovers = Hovers(out AirScenario.Hover[] reference);
            Clauses.All(c =>
            {
                for (int m = 0; m < 2; m++)
                {
                    TestContext.Out.WriteLine($"{Cargo[m]} kg, the reference: {F(reference[m].Rpm, "0")} rpm, {F(reference[m].Amps, "0.00")} A a motor, "
                        + $"mixer {F(100 * reference[m].Mixer, "0.00")} %");
                    for (int k = 0; k < Names.Length; k++)
                    {
                        AirScenario.Hover h = hovers[m][k];
                        double rpm = h.Rpm / reference[m].Rpm, amps = h.Amps / reference[m].Amps;
                        TestContext.Out.WriteLine($"  {Names[k]}: rpm × {F(rpm, "0.0000")} (hand {F(HandRpm[m][k], "0.0000")}), amps × {F(amps, "0.0000")}");
                        c.That(rpm, Is.EqualTo(HandRpm[m][k]).Within(0.003 * HandRpm[m][k]), $"{Cargo[m]} kg, {Names[k]}: the rotor speed");
                        c.That(amps, Is.EqualTo(1).Within(0.01), $"{Cargo[m]} kg, {Names[k]}: the motor current");
                    }
                }
            });
        }

        // spec "The hover command moves by the computed amount": the mixer throttle's move from the reference hover's is the hand's within
        // 0.3 point, on the pack as it is, full.
        [Test]
        public void TheHoverCommandMovesByTheComputedAmount()
        {
            AirScenario.Hover[][] hovers = Hovers(out AirScenario.Hover[] reference);
            Clauses.All(c =>
            {
                for (int m = 0; m < 2; m++)
                    for (int k = 0; k < Names.Length; k++)
                    {
                        double points = 100 * (hovers[m][k].Mixer - reference[m].Mixer);
                        TestContext.Out.WriteLine($"{Cargo[m]} kg, {Names[k]}: {F(points, "+0.00;-0.00")} points (hand {F(HandPoints[m][k], "+0.00;-0.00")}), "
                            + $"mixer {F(100 * hovers[m][k].Mixer, "0.00")} %");
                        c.That(points, Is.EqualTo(HandPoints[m][k]).Within(0.3), $"{Cargo[m]} kg, {Names[k]}: the mixer's move");
                    }
            });
        }

        // A rotor's thrust at full command on a stiff bench supply (no resistance, a capacity that does not drain), the propulsion
        // alone in still air, over its last step after 2 s, in air of σ.
        static double FullCommandThrust(double sigma)
        {
            PropulsionSpec spec = RepositoryDrone.Spec().BuildPropulsion();
            foreach (DronePack pack in spec.Packs)
            {
                pack.CellResistance = 1e-9;
                pack.CellCapacity = 1e9;
            }
            var prop = new Propulsion(spec, null, null, default, null, default, null, default, null, default, sigma);
            PropulsionTests.FullDuty(prop, 1, 2, out RotorLoads loads);
            return (loads.Thrust.RearRight + loads.Thrust.FrontRight + loads.Thrust.RearLeft + loads.Thrust.FrontLeft) / (4 * loads.SubSteps);
        }

        // spec "Full command gains less than the density": the thrust is the motor law's root air.py prints for a stiff supply within
        // 0.5 % (44.517 N at the reference, 47.364 in Frost, 40.003 at 1500 m), and it moves less than the density: the denser air
        // loads the motor and its speed falls. A model that scaled full thrust by σ fails it.
        [Test]
        public void FullCommandGainsLessThanTheDensity()
        {
            double frost = new Air(AirScenario.Frost).DensityRatio, thin = new Air(AirScenario.Mild(1500)).DensityRatio;
            double t0 = FullCommandThrust(1), tf = FullCommandThrust(frost), tt = FullCommandThrust(thin);
            TestContext.Out.WriteLine($"full command, stiff supply: {F(t0, "0.000")} N a rotor; Frost {F(tf, "0.000")} N (× {F(tf / t0, "0.0000")} for σ {F(frost, "0.0000")}); "
                + $"1500 m {F(tt, "0.000")} N (× {F(tt / t0, "0.0000")} for σ {F(thin, "0.0000")})");
            Clauses.All(c =>
            {
                c.That(t0, Is.EqualTo(44.517).Within(0.005 * 44.517), "the reference's root");
                c.That(tf, Is.EqualTo(47.364).Within(0.005 * 47.364), "Frost's root");
                c.That(tt, Is.EqualTo(40.003).Within(0.005 * 40.003), "1500 m's root");
                c.That(tf / t0, Is.InRange(1.0, frost), "Frost gains, less than its density");
                c.That(tt / t0, Is.InRange(thin, 1.0), "1500 m loses, less than its density");
            });
        }

        // spec "The unscaled tables fail": today's model with the six densities changed (the body's, the ring's, the ground's, the own
        // wake's, the flapping's and the interference's) and the rotors' tables untouched, Frost's σ by hand on a flight with no air:
        // the hover's speed does not move, so "The hover follows the density" fails.
        [Test]
        public void TheUnscaledTablesFail()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            double sigma = new Air(AirScenario.Frost).DensityRatio;
            FlightSetup wrong = AirScenario.Setup(spec, 1, null);
            wrong.Aero.AirDensity *= sigma;
            wrong.VortexRing.AirDensity *= sigma;
            wrong.GroundEffect.AirDensity *= sigma;
            wrong.RotorWake.AirDensity *= sigma;
            wrong.Flapping.AirDensity *= sigma;
            wrong.Interference.AirDensity *= sigma;
            double rpm = AirScenario.Fly(wrong).Rpm / AirScenario.Fly(AirScenario.Setup(spec, 1, null)).Rpm;
            TestContext.Out.WriteLine($"the known-wrong in Frost's density: rpm × {F(rpm, "0.0000")} (the hand's {F(HandRpm[0][0], "0.0000")})");
            Clauses.All(c =>
            {
                c.That(rpm, Is.EqualTo(1).Within(0.002), "its hover's speed does not move");
                c.That(Math.Abs(rpm - HandRpm[0][0]), Is.GreaterThan(0.003 * HandRpm[0][0]), "it fails the hover's scenario");
            });
        }

        // spec "The ring forms at the thin air's rate": the same pushed descent (AirScenario.RingEntry) enters the ring at the weight's
        // thrust, so the entry's v_h at 1500 m is σ^(−½) = 1.0947 (air.py) times the reference's, and Frost's 0.9468.
        [Test]
        public void TheRingFormsAtTheThinAirsRate()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            AirScenario.Entry Enter(AirSpec air)
            {
                FlightSetup setup = VortexRingScenario.Setup(spec);
                setup.Air = air;
                return AirScenario.RingEntry(setup);
            }
            AirScenario.Entry reference = Enter(new AirSpec()), thin = Enter(AirScenario.Mild(1500)), frost = Enter(AirScenario.Frost);
            foreach ((string name, AirScenario.Entry e) in new[] { ("reference", reference), ("1500 m", thin), ("Frost", frost) })
                TestContext.Out.WriteLine($"{name}: entered at η {F(e.Rate, "0.000")}, v_h {F(e.Induced, "0.0000")} m/s, descending {F(e.Descent, "0.000")} m/s, "
                    + $"{F(e.After, "0.000")} s into the push");
            Clauses.All(c =>
            {
                c.That(reference.Induced, Is.GreaterThan(0), "the reference entered");
                c.That(thin.Induced / reference.Induced, Is.EqualTo(1.0947).Within(0.01 * 1.0947), "1500 m: v_h × σ^(−½)");
                c.That(frost.Induced / reference.Induced, Is.EqualTo(0.9468).Within(0.01 * 0.9468), "Frost: v_h × σ^(−½)");
                c.That(thin.Descent, Is.GreaterThan(reference.Descent), "the thin air's ring forms at a faster descent");
            });
        }

        // design 1.4: the body's and the coil's drag (Aero; the hull's moment reads the same density, off on this drone) and a dropped leg's (LoosePieces) take σ on the core's own copies;
        // the setup's specs, which the header records, keep the file's density.
        [Test]
        public void TheBodysDragFollowsTheDensity()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            setup.Air = AirScenario.Mild(1500);
            var core = new FlightCore(setup);
            FlightSetup plain = GoldenFlights.PoweredSetup(spec);
            var reference = new FlightCore(plain);
            double sigma = core.Air.DensityRatio;
            var v = new Double3(3, -2, 12);
            Clauses.All(c =>
            {
                c.That(Bits(core.Aero.Spec.AirDensity), Is.EqualTo(Bits(setup.Aero.AirDensity * sigma)), "the body's density");
                c.That(setup.Aero.AirDensity, Is.EqualTo(1.225), "the setup's spec keeps the file's");
                c.That(core.Aero.Body(v).Z / reference.Aero.Body(v).Z, Is.EqualTo(sigma).Within(1e-12), "the body's drag × σ");
                DronePart coil = setup.Mass.Part(setup.Aero.CoilPart);
                c.That(core.Aero.Coil(v, coil).Z / reference.Aero.Coil(v, coil).Z, Is.EqualTo(sigma).Within(1e-12), "the coil's drag × σ");
                c.That(Bits(core.Contacts.Spec.Legs.AirDensity), Is.EqualTo(Bits(setup.Contacts.Legs.AirDensity * sigma)), "a loose piece's density");
                c.That(setup.Contacts.Legs.AirDensity, Is.EqualTo(plain.Contacts.Legs.AirDensity), "the setup's contacts keep theirs");
                c.That(Bits(core.VortexRing.AirDensity), Is.EqualTo(Bits(setup.VortexRing.AirDensity * sigma)), "the ring's v_h");
                c.That(Bits(core.Interference.AirDensity), Is.EqualTo(Bits(setup.Interference.AirDensity * sigma)), "the interference's v_h");
            });
        }

        // design 1.4: the line's drag, the wash at it and at the stems read a table whose two air rows are the file's × σ and × n_ν
        // (TetherTable.WithAir), with the file's hash; the setup's table is the file's.
        [Test]
        public void TheLineReadsTheFlightsAir()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong mh);
            double stand = ContactScenarios.Standing(spec.BuildContacts(spec.Nominal, materials, mh));
            FlightSetup setup = ContactScenarios.Setup(spec, materials, mh, true, new Double3(0, stand, 0));
            TetherTable file = TetherScenarios.Table();
            setup.Tether = file;
            setup.TetherCoilPart = spec.Coil.Part;
            setup.TetherSpoolMass = spec.Coil.SpoolMass;
            setup.Air = AirScenario.Mild(1500);
            var core = new FlightCore(setup);
            Air a = core.Air;
            TetherTable thin = file.WithAir(a.DensityRatio, a.KinematicRatio);
            Clauses.All(c =>
            {
                c.That(Bits(core.Tether.Drag.Density), Is.EqualTo(Bits(file.Number("fiber.air_density_kg_m3") * a.DensityRatio)), "the line's density");
                c.That(Bits(core.Tether.Drag.Viscosity), Is.EqualTo(Bits(file.Number("fiber.air_kinematic_viscosity_m2_s") * a.KinematicRatio)), "its viscosity");
                c.That(thin.ContentHash, Is.EqualTo(file.ContentHash), "the derived table keeps the file's hash");
                c.That(thin.Rows.Length, Is.EqualTo(file.Rows.Length), "and its rows");
                for (int i = 0; i < file.Rows.Length; i++)
                    if (file.Rows[i].Name != "fiber.air_density_kg_m3" && file.Rows[i].Name != "fiber.air_kinematic_viscosity_m2_s")
                        c.That(thin.Rows[i].Values, Is.EqualTo(file.Rows[i].Values), file.Rows[i].Name + " is the file's");
                c.That(file.Number("fiber.air_density_kg_m3"), Is.EqualTo(TetherScenarios.Table().Number("fiber.air_density_kg_m3")), "the file's table is untouched");
                c.That(Bits(file.WithAir(1, 1).Number("fiber.air_kinematic_viscosity_m2_s")), Is.EqualTo(Bits(file.Number("fiber.air_kinematic_viscosity_m2_s"))),
                    "at the reference the same bits");
            });
        }

        // design 1.4: the drops fall at Atlas et al.'s sea-level speed × σ^(−0.4) (1.0751 at 1500 m, air.py), so the water content, the
        // rate over the fall speed, falls by as much.
        [Test]
        public void TheDropsFallFasterInThinAir()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightCore Rained(AirSpec air)
            {
                FlightSetup setup = GoldenFlights.PoweredSetup(spec);
                setup.Rain = RainLevel.SevereThunderstorm;
                setup.Air = air;
                return new FlightCore(setup);
            }
            RainField reference = Rained(null).Rain, thin = Rained(AirScenario.Mild(1500)).Rain;
            TestContext.Out.WriteLine($"the drops: {F(reference.FallSpeed, "0.000")} m/s at sea level, {F(thin.FallSpeed, "0.000")} at 1500 m");
            Clauses.All(c =>
            {
                c.That(thin.FallSpeed / reference.FallSpeed, Is.EqualTo(1.0751).Within(0.0001), "the fall speed × σ^(−0.4)");
                c.That(thin.WaterContent / reference.WaterContent, Is.EqualTo(reference.FallSpeed / thin.FallSpeed).Within(1e-12), "the water content follows");
                c.That(Bits(Rained(new AirSpec()).Rain.FallSpeed), Is.EqualTo(Bits(reference.FallSpeed)), "the reference air's drops are the same bits");
            });
        }

        // spec "Rain needs liquid water": rain below 0 °C is refused with a message; at 0 °C and in a dry frost it flies.
        [Test]
        public void RainNeedsLiquidWater()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup Setup(AirSpec air, RainLevel rain)
            {
                FlightSetup s = AirScenario.Setup(spec, 1, air);
                s.Rain = rain;
                return s;
            }
            var refused = Assert.Throws<ArgumentException>(() => new FlightCore(Setup(AirScenario.Frost, RainLevel.Rain)));
            TestContext.Out.WriteLine(refused.Message);
            Clauses.All(c =>
            {
                c.That(refused.Message, Does.Contain("rain needs liquid water"), "the message says why");
                c.That(refused.Message, Does.Contain("-15 °C"), "and at what temperature");
                c.That(new FlightCore(Setup(AirScenario.Cold, RainLevel.Rain)).Rain, Is.Not.Null, "0 °C rains");
                c.That(new FlightCore(Setup(AirScenario.Frost, RainLevel.Sunny)).Rain, Is.Null, "a dry frost flies");
            });
        }

        // spec "A cold motor is a cold motor": at step 0 in Frost each motor's winding is 5.42 mΩ under its drawn value (air.py: 0.046 Ω
        // × 0.00393 /K × −30 K) and its Kt 3.60 % over (−0.0012 /K × −30 K); in the reference air both differences are exactly 0.
        [Test]
        public void AColdMotorIsAColdMotor()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightCore Built(AirSpec air)
            {
                FlightSetup setup = GoldenFlights.PoweredSetup(spec);
                setup.Air = air;
                return new FlightCore(setup);
            }
            FlightCore none = Built(null), frost = Built(AirScenario.Frost), reference = Built(new AirSpec());
            Assert.That(frost.Contacts.Health, Is.Not.Null, "the motors' heat is on");
            Clauses.All(c =>
            {
                for (int i = 0; i < 4; i++)
                {
                    Propulsion p = frost.Propulsion, q = reference.Propulsion;
                    double dr = p.Resistance(i) - p.DrawnResistance(i), kt = p.TorqueConstant(i) / none.Propulsion.TorqueConstant(i) - 1;
                    TestContext.Out.WriteLine($"motor {i}: winding {F(1000 * dr, "+0.000;-0.000")} mΩ, Kt {F(100 * kt, "+0.000;-0.000")} %");
                    c.That(1000 * dr, Is.EqualTo(-5.42).Within(0.1), $"motor {i}: Frost's winding");
                    c.That(100 * kt, Is.EqualTo(3.60).Within(0.1), $"motor {i}: Frost's Kt");
                    c.That(Bits(q.Resistance(i)), Is.EqualTo(Bits(none.Propulsion.Resistance(i))), $"motor {i}: the reference's winding, exactly");
                    c.That(Bits(q.TorqueConstant(i)), Is.EqualTo(Bits(none.Propulsion.TorqueConstant(i))), $"motor {i}: the reference's Kt, exactly");
                    c.That(Bits(q.MotorDrag(i)), Is.EqualTo(Bits(none.Propulsion.MotorDrag(i))), $"motor {i}: the reference's drag, exactly");
                }
            });
        }

        // spec "The header carries the air": a Frost hover's log prints the air's line, reads back its air, and replays bit for bit
        // without Unity; a log without an air says it flew the specs' own.
        [Test]
        public void TheHeaderCarriesTheAir()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = AirScenario.Setup(spec, 1, AirScenario.Frost);
            var core = new FlightCore(setup);
            LogHeader h = LogHeader.For(setup, core);
            h.Build = "simtests";
            h.Isa = "test";
            h.WorldId = "floor";
            h.SetDrone(spec, new Loadout { Payload = 1, Legs = true });
            var log = new MemoryStream();
            var recorder = new FlightRecorder(log, h, FlightRecorder.DefaultCapacity, ownsStream: false);
            var pilot = new SimPilot(core.Controller, setup.StartPosition);
            for (int k = 0; k < 3000; k++)
            {
                long us = core.State.Step * FlightCore.StepUs;
                StickSample sticks = k < 16 ? new StickSample { HostUs = us, Arm = k >= 8 } : pilot.Sticks(core, us);
                core.Advance(sticks);
                recorder.RecordStep(core.State, sticks, core.Trace, core.Events);
            }
            recorder.Close();
            Assert.That(recorder.Fault, Is.Null);
            byte[] bytes = log.ToArray();
            var text = new StringWriter();
            FlightSummary.Read(new MemoryStream(bytes)).Print(text);
            string air = Array.Find(text.ToString().Split('\n'), l => l.TrimStart().StartsWith("air:", StringComparison.Ordinal))?.Trim();
            TestContext.Out.WriteLine(air);
            ReplayResult replay = FlightReplay.Run(new MemoryStream(bytes), id => id == "floor" ? FlightWorld.Floor() : null, spec.ContentHash);
            LogHeader back = LogHeader.Read(new MemoryStream(bytes));
            var bare = new StringWriter();
            FlightSetup plain = AirScenario.Setup(spec, 1, null);
            LogHeader none = LogHeader.For(plain, new FlightCore(plain));
            none.Build = "simtests";
            none.Isa = "test";
            none.WorldId = "floor";
            none.SetDrone(spec, new Loadout { Payload = 1, Legs = true });
            var plainLog = new MemoryStream();
            new FlightRecorder(plainLog, none, FlightRecorder.DefaultCapacity, ownsStream: false).Close();
            FlightSummary.Read(new MemoryStream(plainLog.ToArray())).Print(bare);
            Clauses.All(c =>
            {
                c.That(air, Is.EqualTo("air: -15 °C, 0 m, humidity 0.80: 101325 Pa, 1.367 kg/m³ (× 1.1156), viscosity × 0.917"), "the dump's line");
                c.That((back.Air.Temperature, back.Air.Elevation, back.Air.Humidity), Is.EqualTo((-15.0, 0.0, 0.8)), "the header's air");
                c.That(back.Unknown, Is.Empty, "every entry read");
                c.That(replay.Outcome, Is.EqualTo(ReplayOutcome.Match), replay.Message);
                c.That(replay.Steps, Is.EqualTo(3000), "every step replayed");
                c.That(bare.ToString(), Does.Contain("air: the specs' own"), "a log without the entry");
            });
        }

        // The air allocates nothing in steady state: a Hot, rained flight at 1500 m with the motors' heat, 0 B a step after the first.
        [Test]
        public void AnAirAllocatesNothing()
        {
            DroneSpec spec = RepositoryDrone.Spec();
            FlightSetup setup = GoldenFlights.PoweredSetup(spec);
            setup.Rain = RainLevel.Rain;
            setup.Air = new AirSpec { Temperature = 30, Elevation = 1500, Humidity = 0.5 };
            var core = new FlightCore(setup);
            long allocated = 0;
            for (int k = 0; k < 3000; k++)
            {
                long before = AllocProbe.Before();
                Step(core, k);
                if (k >= 1) allocated += AllocProbe.After(before);
            }
            Assert.That(allocated, Is.Zero, "0 B a step after the first" + AllocProbe.Report());
        }

        static void Step(FlightCore core, int k) => core.Advance(GoldenFlights.PoweredStick(k));
    }
}
