using System;
using Fpv450.Sim.Flight;
using NUnit.Framework;
using static Fpv450.Sim.Tests.GustScenario;

namespace Fpv450.Sim.Tests
{
    // The drone's response to gusts on the pilot's flight (w27, the pilot's P53 and P31; GustScenario, flightbench --gusts): the
    // computable expectations, each with a known-wrong model that must fail it. The loaded drone (1.7 kg of cargo, legs on) at a
    // hover at 10 m; numbers per metre a second of gust. Labels: derived (computed here), published (recalled, not re-read in this
    // task), assumed (a named constant).
    public sealed class GustTests
    {
        static readonly Lazy<DroneSpec> Spec = new Lazy<DroneSpec>(RepositoryDrone.Spec);
        static readonly Lazy<StepResult> Head = new Lazy<StepResult>(() => Step(Spec.Value, State.Hover, Gust.Head));
        static readonly Lazy<StepResult> Side = new Lazy<StepResult>(() => Step(Spec.Value, State.Hover, Gust.Side));
        static readonly Lazy<StepResult> HeadNoFlap = new Lazy<StepResult>(() => Step(Spec.Value, State.Hover, Gust.Head, Off.Flapping));
        static readonly Lazy<StepResult> SideNoFlap = new Lazy<StepResult>(() => Step(Spec.Value, State.Hover, Gust.Side, Off.Flapping));

        /// <summary>The flapping's lift slope, per rad (RotorFlappingSpec.LiftSlope: assumed, 0.9 × 2π).</summary>
        const double LiftSlope = 5.7;

        /// <summary>The bands: the flown against the code's own laws summed by hand (5 %: the trim's rotors are held), and against
        /// the textbook's forms (25 % for the hub moment: uniform-chord-free blade element on a rigid blade, Pitt–Peters' first
        /// harmonic; 20 % for the heave: uniform inflow).</summary>
        const double SumBand = 0.05, HubBand = 0.25, HeaveBand = 0.20;

        // A rigid rotor's chord integral ∫c(x)·xⁿ dx over the flapping's stations (x = r/R, c in m), trapezoids.
        static double ChordMoment(RotorFlappingSpec f, int power)
        {
            double sum = 0;
            for (int k = 1; k < f.Stations.Length; k++)
            {
                double x0 = f.Stations[k - 1], x1 = f.Stations[k];
                sum += 0.5 * (f.Chords[k - 1] * Math.Pow(x0, power) + f.Chords[k] * Math.Pow(x1, power)) * (x1 - x0);
            }
            return sum;
        }

        [Test]
        public void TheGustsMomentIsTheSumOfItsLaws()
        {
            // The air's moment over the first 5 ms after a 3 m/s gust's ramp, flown, against the hand's sum of the code's own laws
            // on the trimmed state: each isolated rotor's hub moment and H-force at its trimmed speed, the body's and the coil's
            // drag (GustScenario.Hand). Before the loop's thrust moves, nothing else turns the drone. Known-wrong: the drone
            // without its rotors' flapping, against the same sum.
            StepResult head = Head.Value, side = Side.Value, headWrong = HeadNoFlap.Value, sideWrong = SideNoFlap.Value;
            double headHand = head.HubPart.X + head.HPart.X + head.DragPart.X, sideHand = side.HubPart.Z + side.HPart.Z + side.DragPart.Z;
            TestContext.Out.WriteLine($"head gust: pitch moment flown {head.AirMoment.X:F4} N·m, hand {headHand:F4} (hubs {head.HubPart.X:F4}, H {head.HPart.X:F4}, "
                + $"drag {head.DragPart.X:F4}); without flapping {headWrong.AirMoment.X:F4}");
            TestContext.Out.WriteLine($"side gust: roll moment flown {side.AirMoment.Z:F4} N·m, hand {sideHand:F4} (hubs {side.HubPart.Z:F4}, H {side.HPart.Z:F4}, "
                + $"drag {side.DragPart.Z:F4}); without flapping {sideWrong.AirMoment.Z:F4}");
            Clauses.All(c =>
            {
                c.That(head.AirMoment.X, Is.EqualTo(headHand).Within(SumBand * Math.Abs(headHand)), "a head gust's pitching moment is its laws' sum");
                c.That(side.AirMoment.Z, Is.EqualTo(sideHand).Within(SumBand * Math.Abs(sideHand)), "a side gust's rolling moment is its laws' sum");
                c.That(headWrong.AirMoment.X, Is.Not.EqualTo(headHand).Within(SumBand * Math.Abs(headHand)), "known-wrong: no flapping, head");
                c.That(sideWrong.AirMoment.Z, Is.Not.EqualTo(sideHand).Within(SumBand * Math.Abs(sideHand)), "known-wrong: no flapping, side");
            });
        }

        [Test]
        public void TheBlowbackIsPittPetersOnAStiffBlade()
        {
            // The hub moment that tips the hovering drone away from a head gust (blowback), flown: the air's pitching moment with
            // the flapping less without it. The textbook's: a stiff blade (the prop's flap mode near 150 Hz, ν 1.86, against
            // Lock's γ/8 of 0.1, so the blade does not flap away from its load) in the skewed wake's first-harmonic inflow,
            // λ₁c = κ·λᵢ, κ = (15π/32)·tan(χ/2), tan χ = μ/λ (Pitt and Peters 1981, published); the cosine's lift change on each
            // blade's moment arm, (N_b/2)·½ρ·a·Ω²R⁴·λ₁c·∫c·x³dx a rotor, the four adding in pitch (derived). The advancing blade's
            // dissymmetry turns each rotor about the flow's axis and cancels between the spins. Known-wrong: the same drone with
            // a uniform inflow over each disc (the skew's gain 0), whose blowback is the dissymmetry's leak alone.
            StepResult head = Head.Value, wrong = Step(Spec.Value, State.Hover, Gust.Head, skewGain: 0), none = HeadNoFlap.Value;
            DroneSpec spec = Spec.Value;
            RotorFlappingSpec f = spec.BuildFlapping();
            double omega = head.Rpm * 2 * Math.PI / 60, radius = f.Radius, tip = omega * radius, rho = f.AirDensity;
            double vh = Math.Sqrt(head.Thrust / (2 * rho * Math.PI * radius * radius)), li = vh / tip, mu = Amplitude / tip;
            double halfSkew = mu / (Math.Sqrt(mu * mu + li * li) + li);
            double perRotor = f.Blades / 2.0 * 0.5 * rho * LiftSlope * omega * omega * Math.Pow(radius, 4) * (15 * Math.PI / 32) * halfSkew * li * ChordMoment(f, 3);
            double hand = 4 * perRotor / Amplitude;
            double flown = -(head.AirMoment.X - none.AirMoment.X) / Amplitude, knownWrong = -(wrong.AirMoment.X - none.AirMoment.X) / Amplitude;
            TestContext.Out.WriteLine($"blowback at the hover ({head.Rpm:F0} rpm, μ {mu:F4} at {Amplitude} m/s, λi {li:F4}, tan χ/2 {halfSkew:F3}): flown {flown:F4} N·m per m/s, "
                + $"Pitt–Peters on a stiff blade {hand:F4} ({flown / hand:F3}×); known-wrong uniform inflow {knownWrong:F4}");
            Clauses.All(c =>
            {
                c.That(flown, Is.EqualTo(hand).Within(HubBand * hand), "the blowback is Pitt–Peters' on a stiff blade");
                c.That(knownWrong, Is.Not.EqualTo(hand).Within(HubBand * hand), "known-wrong: a uniform inflow over the disc");
            });
        }

        [Test]
        public void AnUpdraftLiftsAsBladeElementMomentumSays()
        {
            // A 1 m/s updraft at the hover (inside the props' table, J −0.025 against its −0.05 descent limit): the rotors' added
            // thrust over the first 5 ms, flown (the net force less the air's drag), a rotor. The textbook's: Padfield's
            // quasi-steady fixed-pitch rotor at constant Ω, dT/dw = ρA·ΩR·2σa·λᵢ/(16λᵢ + σa), σ the thrust-weighted
            // solidity 3∫σ(x)x²dx (published form, derived here). Known-wrongs: a rotor blind to the axial air (0), and the
            // blade element without the inflow's momentum relief (ρA·ΩR·σa/4).
            StepResult up = Step(Spec.Value, State.Hover, Gust.Up, amplitude: 1);
            RotorFlappingSpec f = Spec.Value.BuildFlapping();
            double omega = up.Rpm * 2 * Math.PI / 60, radius = f.Radius, tip = omega * radius, rho = f.AirDensity, area = Math.PI * radius * radius;
            double li = Math.Sqrt(up.Thrust / (2 * rho * area)) / tip;
            double sigma = 3 * f.Blades / (Math.PI * radius) * ChordMoment(f, 2), sa = sigma * LiftSlope;
            double hand = rho * area * tip * 2 * sa * li / (16 * li + sa), frozen = rho * area * tip * sa / 4;
            double flown = (up.Force.Y - up.AirForce.Y) / 4;
            TestContext.Out.WriteLine($"1 m/s updraft at the hover ({up.Rpm:F0} rpm, λi {li:F4}, σ {sigma:F4}): flown {flown:F3} N a rotor per m/s, "
                + $"blade element and momentum {hand:F3} ({flown / hand:F3}×); known-wrongs blind 0, no inflow relief {frozen:F3}");
            Clauses.All(c =>
            {
                c.That(flown, Is.EqualTo(hand).Within(HeaveBand * hand), "an updraft's lift is blade element and momentum's");
                c.That(0.0, Is.Not.EqualTo(hand).Within(HeaveBand * hand), "known-wrong: a rotor blind to the axial air");
                c.That(frozen, Is.Not.EqualTo(hand).Within(HeaveBand * hand), "known-wrong: no inflow relief");
            });
        }

        // The field alone at 3 m over flat ground in Severe, 4 seeds × 600 s.
        const double FieldHeight = 3, FieldSeconds = 600;
        const int FieldSeeds = 4;

        /// <summary>The arms' spacing: the hubs' fore-and-aft distance, m (drone.json's motors at ±0.1598 m).</summary>
        const double ArmSpacing = 0.3196;

        [Test]
        public void TheGustsNearTheGroundPassAtTheHeightsOwnMean()
        {
            // KNOWN RED (w27-gusts; tools/simtests/known-red.txt): the along-wind turbulence's integral time at a fixed point 3 m
            // up, against L(z)/U(z): the field's own scale at the height (L = 3.132·(z − d), derived from Kaimal's inertial range)
            // passed at the height's own mean speed. Kaimal et al. (1972)'s spectra, from which that scale comes, are a fixed
            // mast's at f = n·z/U(z), the local mean (published); Taylor's frozen field carries an eddy at the speed of the air
            // it sits in. The field as built carries every height's eddies at the 35 m reference mean (p7c-wind's frozen drift),
            // 1.76× the local mean at 3 m, so it reads near L/U_ref. Known-wrong: the one-scale field (the 35 m scales at every
            // height), far slower.
            double sum = 0, wrongSum = 0, refSum = 0;
            for (int s = 1; s <= FieldSeeds; s++)
            {
                FieldReading r = Field((ulong)s, FieldHeight, ArmSpacing, FieldSeconds);
                FieldReading w = Field((ulong)s, FieldHeight, ArmSpacing, FieldSeconds, oneScale: true);
                double local = r.Scale / LocalMean(r.Strength, FieldHeight);
                sum += r.IntegralTime / local;
                refSum += (r.Scale / r.Strength) / local;
                wrongSum += w.IntegralTime / local;
                TestContext.Out.WriteLine($"seed {s}: strength {r.Strength:F2} m/s, L {r.Scale:F2} m; integral time {r.IntegralTime:F3} s against L/U(z) {local:F3} s "
                    + $"and L/U_ref {r.Scale / r.Strength:F3} s; one-scale {w.IntegralTime:F3} s");
            }
            double ratio = sum / FieldSeeds, atReference = refSum / FieldSeeds, wrong = wrongSum / FieldSeeds;
            TestContext.Out.WriteLine($"the integral time over L/U(z): {ratio:F3} (the reference's mean would read {atReference:F3}); one-scale {wrong:F3}");
            Clauses.All(c =>
            {
                c.That(ratio, Is.InRange(0.75, 1.25), "the eddies pass at the height's own mean");
                c.That(wrong, Is.Not.InRange(0.75, 1.25), "known-wrong: the one-scale field");
            });
        }

        /// <summary>The variance's band against the Gaussian field's (the spec's 5 %: the cascade keeps it, ⟨M²⟩ = 1).</summary>
        const double VarianceBand = 0.05;

        [Test]
        public void TheGustsAreIntermittentAtTheArmsSpacing()
        {
            // The kurtosis (flatness) of the vertical air's difference over the arms' spacing along the wind, 3 m up: the front
            // rotors' air less the rear's, which pitches the drone. Real surface-layer turbulence is intermittent at scales below
            // its integral scale: the flatness of a velocity increment grows as the separation shrinks, F(r) ≈ 3·(L/r)^0.12
            // (Anselmet et al. 1984's ζ₄ − 2ζ₂, published; Katul et al. 1994 in the surface layer), 3.5 at the spacing's
            // r ≈ L_w/4 here; the footage's open-field pitch comes in isolated jolts (K§8.2: kurtosis 3.85, T9b). The open modes'
            // lognormal cascade (WindCascade, μ 0.25) carries it, the variance kept (within 5 % of the Gaussian field's, pooled).
            // Known-wrong: the Gaussian field (WindSetup.Gaussian, model 117's random-phase modes: 2.819, sub-Gaussian at this
            // spacing from its few modes there).
            double sum = 0, wrongSum = 0, variance = 0, wrongVariance = 0;
            for (int s = 1; s <= FieldSeeds; s++)
            {
                FieldReading r = Field((ulong)s, FieldHeight, ArmSpacing, FieldSeconds);
                FieldReading w = Field((ulong)s, FieldHeight, ArmSpacing, FieldSeconds, gaussian: true);
                sum += r.IncrementKurtosis;
                wrongSum += w.IncrementKurtosis;
                variance += r.IncrementSigma * r.IncrementSigma;
                wrongVariance += w.IncrementSigma * w.IncrementSigma;
                TestContext.Out.WriteLine($"seed {s}: the increment over {ArmSpacing} m, σ {r.IncrementSigma:F3} m/s, kurtosis {r.IncrementKurtosis:F3}; "
                    + $"the Gaussian field's σ {w.IncrementSigma:F3} m/s, kurtosis {w.IncrementKurtosis:F3}");
            }
            double kurtosis = sum / FieldSeeds, wrong = wrongSum / FieldSeeds, ratio = variance / wrongVariance;
            TestContext.Out.WriteLine($"the increment's kurtosis {kurtosis:F3}, the Gaussian field's {wrong:F3}; published at least 3.3 (3.5 by Anselmet's "
                + $"exponents); its variance {ratio:F4} of the Gaussian field's");
            Clauses.All(c =>
            {
                c.That(kurtosis, Is.AtLeast(3.3), "the gusts are intermittent at the arms' spacing");
                c.That(ratio, Is.EqualTo(1).Within(VarianceBand), "the variance is kept");
                c.That(wrong, Is.LessThan(3.3), "known-wrong: the Gaussian field");
            });
        }

        /// <summary>The heights of a drone's hubs tilted 10° at 3 m (w27-gusts §5's measurement), m.</summary>
        const double ShearLow = 3.000, ShearHigh = 3.055;

        /// <summary>The band between the first minute's σ and the last's (the brief's 10 %).</summary>
        const double StationaryBand = 0.10;

        [Test]
        public void TheIntermittentGustsStayStationary()
        {
            // The cascade's multipliers drift with the field's own modes, at the same advection (WindCascade), so the field near
            // the ground keeps its character through a flight: the σ of the along-wind air's difference between 3.000 m and
            // 3.055 m over one point (the hubs of a drone tilted 10°), the first minute against minutes 9–10, within 10 % of each
            // other. Known-wrong: design 1 as written (w27-gusts §5), each height read at its own drift r(z)·X(t), which shears
            // the field apart within a minute (model 116's: 0.50 against 1.59 m/s on seed 1).
            const int seeds = 2;
            var ratio = new double[seeds];
            var wrong = new double[seeds];
            for (int s = 1; s <= seeds; s++)
            {
                Shear((ulong)s, ShearLow, ShearHigh, FieldSeconds, 100, false, out double first, out double last);
                Shear((ulong)s, ShearLow, ShearHigh, FieldSeconds, 100, true, out double wrongFirst, out double wrongLast);
                ratio[s - 1] = last / first;
                wrong[s - 1] = wrongLast / wrongFirst;
                TestContext.Out.WriteLine($"seed {s}: σ of the along-wind difference, first minute {first:F4} m/s, 540–600 s {last:F4} m/s ({ratio[s - 1]:F3}); "
                    + $"sheared {wrongFirst:F3} / {wrongLast:F3} m/s ({wrong[s - 1]:F2})");
            }
            Clauses.All(c =>
            {
                for (int s = 0; s < seeds; s++)
                {
                    c.That(ratio[s], Is.EqualTo(1).Within(StationaryBand), $"seed {s + 1}: the field stays stationary near the ground");
                    c.That(DetMath.Abs(wrong[s] - 1), Is.GreaterThan(StationaryBand), $"seed {s + 1}, known-wrong: each height at its own drift");
                }
            });
        }
    }
}
