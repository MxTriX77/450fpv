using System;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// The flight's air as its setup fixes it (w26-air-and-battery 1.1, design 1.2, D-TBD-a; FlightSetup.Air): the air's temperature,
    /// the field's elevation and the relative humidity. The reference by default: the standard atmosphere's sea level, 15 °C, 0 m and
    /// dry, the air every spec's numbers were written at (drone.json's aero density 1.225, tether.json's air rows, the motors' 15 °C).
    /// The log header's air entry records it.
    /// </summary>
    public sealed class AirSpec
    {
        /// <summary>The air's temperature, °C.</summary>
        public double Temperature = Air.ReferenceTemperature;

        /// <summary>The field's elevation above sea level, m. The air is the field's at every height the drone flies (D-TBD-b:
        /// 1.1 % of the density at 120 m above it, written off).</summary>
        public double Elevation;

        /// <summary>The relative humidity, 0–1.</summary>
        public double Humidity;

        public AirSpec Clone() => (AirSpec)MemberwiseClone();
    }

    /// <summary>
    /// The air's state (design 1.2): each air-dependent number of the flight is its spec's reference value times a ratio here that
    /// is exactly 1.0 at the reference air, or plus a difference that is exactly 0.0 (design 1.3), so a flight at the reference air
    /// steps the same bits as one with no air at all. No consumer recomputes an absolute property from the gas law. Made once, at
    /// the flight's construction; IEEE basic operations and DetMath only.
    /// - The pressure at the field: π = p/p₀ = (1 − Γh/T₀)^n, the standard atmosphere's troposphere.
    /// - The vapour: e = φ·e_s(t), e_s = 611.2·exp(17.67·t/(t + 243.5)) Pa (Bolton 1980, the law LensWater flies).
    /// - The density ratio: σ = π·(T₀/T)·(1 − (1 − ε)·e/p), the ideal-gas law for dry air and vapour written about the reference
    ///   (derived; R_d = p₀/(ρ₀T₀) = 287.053 J/(kg·K) against the published 287.05287).
    /// - The viscosity ratio: m = (T/T₀)^(3/2)·(T₀ + S)/(T + S), Sutherland's law; the kinematic ratio m/σ; the conductivity's
    ///   ratio m (a constant Prandtl number: its own 0.72 to 0.707 over −15 to +30 °C, 0.6 % of a Nusselt law, written off in
    ///   D-TBD-b).
    /// </summary>
    public sealed class Air
    {
        /// <summary>0 °C in kelvin (published, exact by definition).</summary>
        public const double Kelvin = 273.15;

        /// <summary>The reference air (published: ISO 2533 / ICAO standard atmosphere at sea level): 15 °C, 101 325 Pa, dry,
        /// 1.225 kg/m³.</summary>
        public const double ReferenceTemperature = 15, ReferencePressure = 101325, ReferenceDensity = 1.225;

        /// <summary>The troposphere's lapse rate Γ, K/m, and the pressure's exponent n = g₀M/(R*Γ) (published: the standard
        /// atmosphere; 9.80665 × 0.0289644 / (8.31432 × 0.0065) = 5.25588).</summary>
        public const double LapseRate = 0.0065, PressureExponent = 5.25588;

        /// <summary>Bolton's (1980) saturation vapour pressure over water, e_s = A·exp(B·t/(t + C)): A Pa, B, C °C (published).</summary>
        public const double BoltonA = 611.2, BoltonB = 17.67, BoltonC = 243.5;

        /// <summary>ε, water's molar mass over dry air's (published: 18.01528 / 28.9644 = 0.62198).</summary>
        public const double MolarMassRatio = 0.62198;

        /// <summary>Sutherland's constant for air, K (published: the U.S. Standard Atmosphere 1976's, with β 1.458e-6 kg/(m·s·√K);
        /// read in two implementations of it, the report's own page not read).</summary>
        public const double Sutherland = 110.4;

        /// <summary>The spec this state was made from (its own copy).</summary>
        public AirSpec Spec { get; }

        /// <summary>The air's temperature, °C, and its difference from the reference's 15 °C (exactly 0 there).</summary>
        public double Temperature { get; }
        public double TemperatureDifference { get; }

        /// <summary>The pressure at the field, Pa, and its ratio π to the reference's.</summary>
        public double Pressure { get; }
        public double PressureRatio { get; }

        /// <summary>The water vapour's partial pressure, Pa.</summary>
        public double VapourPressure { get; }

        /// <summary>σ = ρ/ρ₀, the density's ratio to the reference's.</summary>
        public double DensityRatio { get; }

        /// <summary>m = μ/μ₀, the dynamic viscosity's ratio (Sutherland), and the conductivity's (the same: a constant Prandtl
        /// number).</summary>
        public double ViscosityRatio { get; }
        public double ConductivityRatio { get; }

        /// <summary>n_ν = ν/ν₀ = m/σ, the kinematic viscosity's ratio.</summary>
        public double KinematicRatio { get; }

        /// <summary>The density at ReferenceDensity's reference, kg/m³ (for a reader: every consumer multiplies its own reference
        /// value by DensityRatio).</summary>
        public double Density { get; }

        public Air(AirSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            double t = spec.Temperature, h = spec.Elevation, phi = spec.Humidity;
            if (!(t > -Kelvin && t < 100)) throw new ArgumentException("the air's temperature must be above absolute zero and below 100 °C: " + t, nameof(spec));
            if (!(phi >= 0 && phi <= 1)) throw new ArgumentException("the air's relative humidity must be in [0, 1]: " + phi, nameof(spec));
            // T₀ and T by the same expression, so T₀/T is exactly 1 at 15 °C.
            double t0 = ReferenceTemperature + Kelvin, tk = t + Kelvin;
            double lapse = 1 - LapseRate * h / t0;
            if (!(lapse > 0 && lapse <= 2)) throw new ArgumentException("the field's elevation is outside the troposphere's law: " + h + " m", nameof(spec));
            Spec = spec.Clone();
            Temperature = t;
            TemperatureDifference = t - ReferenceTemperature;
            PressureRatio = DetMath.Exp(PressureExponent * DetMath.Log(lapse));
            Pressure = ReferencePressure * PressureRatio;
            VapourPressure = phi * BoltonA * DetMath.Exp(BoltonB * t / (t + BoltonC));
            DensityRatio = PressureRatio * (t0 / tk) * (1 - (1 - MolarMassRatio) * VapourPressure / Pressure);
            double r = tk / t0;
            ViscosityRatio = r * DetMath.Sqrt(r) * ((t0 + Sutherland) / (tk + Sutherland));
            ConductivityRatio = ViscosityRatio;
            KinematicRatio = ViscosityRatio / DensityRatio;
            Density = ReferenceDensity * DensityRatio;
        }
    }
}
