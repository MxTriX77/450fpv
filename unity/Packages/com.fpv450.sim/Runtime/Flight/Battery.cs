using System;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// One cell's equivalent circuit and its pack's heat (w26-air-and-battery 1.2, design 2.3, 2.5 and 2.9; drone.json's packs[].cell,
    /// DronePack.Cell). Its tables are on Soc, linear between points: below the first the open-circuit voltage keeps falling at the
    /// first segment's slope to 0 V (DronePack's rule, Propulsion.OpenCircuitVolts) and every other table holds its end; above the
    /// last each holds. Its numbers are design 2.4's provisional set until task 1.3 identifies them.
    /// </summary>
    public sealed class CellSpec
    {
        /// <summary>T_r, °C: the temperature the resistances are given at, where the temperature law is 1 and the entropic term 0.</summary>
        public double ReferenceTemperature;

        /// <summary>The states of charge the tables are on, increasing.</summary>
        public double[] Soc;

        /// <summary>U0(s), the open-circuit voltage at T_r, V.</summary>
        public double[] Ocv;

        /// <summary>R0 (everything faster than a sub-step: the ohmic part and the charge transfer, the resistance at 0.2 s), R1 and R2
        /// (the two pairs' resistances: the seconds' and the minutes'), each R°·g(s) at T_r, Ω.</summary>
        public double[] R0, R1, R2;

        /// <summary>The two pairs' capacitances, F (held over temperature: each time constant grows with its resistance).</summary>
        public double C1, C2;

        /// <summary>a(T) = f_e + f_i·exp(B_i·(1/T − 1/T_r)) + f_c·exp(B_c·(1/T − 1/T_r)), T in K: f_e, f_i, B_i (K), f_c, B_c (K), the
        /// shares summing to 1.</summary>
        public double[] TemperatureLaw;

        /// <summary>D(s) = dU/dT, the entropic coefficient, V/K.</summary>
        public double[] Entropy;

        /// <summary>One cell's mass, kg, and its specific heat, J/(kg·K): the pack's heat capacity is n·m·c_p.</summary>
        public double CellMass, SpecificHeat;

        /// <summary>The pack's wetted surface, m², and its width across the flow, m (the correlations' length).</summary>
        public double Surface, Width;

        /// <summary>The share of the pack under the rotors' discs, and the wash's speed there over the rotors' v_h (the actuator
        /// disc's 1 + z/√(z² + R²)).</summary>
        public double WashShare, WashSpeedRatio;

        /// <summary>The wrap's emissivity, and its contact resistance between the cells and the air, m²·K/W.</summary>
        public double Emissivity, WrapResistance;

        public CellSpec Clone()
        {
            var c = (CellSpec)MemberwiseClone();
            c.Soc = (double[])Soc.Clone();
            c.Ocv = (double[])Ocv.Clone();
            c.R0 = (double[])R0.Clone();
            c.R1 = (double[])R1.Clone();
            c.R2 = (double[])R2.Clone();
            c.TemperatureLaw = (double[])TemperatureLaw.Clone();
            c.Entropy = (double[])Entropy.Clone();
            return c;
        }
    }

    /// <summary>
    /// A pack of n_s × n_p alike cells (design 2.3, 2.5, 2.6), with one temperature (its cells' mean). Per cell, i its current (the
    /// pack's over n_p, positive in discharge), s its charge, T its temperature:
    ///   V = U(s, T) − i·R0 − v1 − v2;   dv_j/dt = (i·R_j − v_j)/(R_j·C_j);   U = U0(s) + (T − T_r)·D(s);   R_j = R_j(s)·a(T).
    /// Once a step (Begin) the coefficients from the charge and the temperature. Each sub-step the source the bus sees (Source) and,
    /// with the bus's current, the pairs by backward Euler at the sub-step's end, v_j' = v_j + h/(τ_j + h)·(i·R_j − v_j) (Advance).
    /// The source is written with the pairs at the sub-step's end, E = n_s·(U − Σ(1 − d_j)·v_j) behind r = n_s·(R0 + Σd_j·R_j)/n_p,
    /// d_j = h/(τ_j + h): the bus, the pairs and the terminal voltage are then one implicit step, unconditionally stable, and its
    /// energy closes exactly, U·i·h = V·i·h + i²R0·h + Σ(v_j'²h/R_j + ½C_j(v_j' − v_j)²) + Δ(½C_j·v_j²), the second square
    /// backward Euler's own dissipation, counted as heat. Once a step at its end (Cool) the heat to the air and the temperature by
    /// backward Euler: C·dT/dt = n·q − G·(T − T_air), q = i²R0 + Σv_j²/R_j − i·T·D(s).
    /// IEEE basic operations and DetMath only; nothing drawn, nothing allocated after construction.
    /// </summary>
    public sealed class Battery
    {
        /// <summary>The Stefan–Boltzmann constant, W/(m²·K⁴) (published, CODATA 2018), and g, m/s².</summary>
        public const double StefanBoltzmann = 5.670374419e-8, Gravity = 9.80665;

        /// <summary>Air at the reference 15 °C (published, Incropera's table, ContactSpec's): its conductivity W/(m·K), its kinematic
        /// viscosity m²/s and its Prandtl number. The flight's air scales the first two (SetAir).</summary>
        public const double AirConductivity = 0.0253, AirViscosity = 1.48e-5, AirPrandtl = 0.71;

        readonly CellSpec _cell;
        readonly double _series, _parallel, _cells, _heatCapacity;
        readonly double _bernstein, _pr3, _chu, _tr; // Churchill and Bernstein's and Churchill and Chu's Prandtl factors; T_r in K

        double _airTemperature = Air.ReferenceTemperature, _conductivity = AirConductivity, _viscosity = AirViscosity;

        // The step's coefficients (Begin), a cell's.
        double _u, _r0, _r1, _r2, _tau1, _tau2, _entropy, _kelvin;
        // The sub-step's (Source), for Advance.
        double _h, _d1, _d2;

        public Battery(CellSpec cell, int series, int parallel)
        {
            _cell = cell ?? throw new ArgumentNullException(nameof(cell));
            if (series < 1 || parallel < 1) throw new ArgumentException("a pack has cells");
            _series = series;
            _parallel = parallel;
            _cells = (double)series * parallel;
            _heatCapacity = _cells * cell.CellMass * cell.SpecificHeat;
            _tr = cell.ReferenceTemperature + Air.Kelvin;
            double pr = AirPrandtl;
            _pr3 = DetMath.Cbrt(pr);
            double b = DetMath.Cbrt(0.4 / pr);
            _bernstein = DetMath.Sqrt(DetMath.Sqrt(1 + b * b));
            _chu = DetMath.Exp(8.0 / 27 * DetMath.Log(1 + DetMath.Exp(9.0 / 16 * DetMath.Log(0.559 / pr))));
        }

        public CellSpec Cell => _cell;

        /// <summary>The pack's heat capacity, J/K (n·m·c_p; +∞ for the isothermal known-wrong).</summary>
        public double HeatCapacity => _heatCapacity;

        /// <summary>The flight's air (FlightCore, from its Air): its temperature (°C) and its conductivity's and kinematic viscosity's
        /// ratios to the reference 15 °C's. By default the reference.</summary>
        public void SetAir(double temperature, double conductivityRatio, double kinematicRatio)
        {
            _airTemperature = temperature;
            _conductivity = AirConductivity * conductivityRatio;
            _viscosity = AirViscosity * kinematicRatio;
        }

        public double AirTemperature => _airTemperature;

        // ---- once a step ----

        /// <summary>The step's coefficients from the charge and the temperature (°C), a cell's: U, R0, R1, R2, τ1, τ2 and D. Held for
        /// the step: the charge moves under 3e-6 a step at 50 A a cell and the temperature under 1e-3 K (design 2.6).</summary>
        public void Begin(double charge, double temperature)
        {
            CellSpec c = _cell;
            double[] soc = c.Soc;
            int n = soc.Length;
            int k = 0;
            while (k < n - 2 && charge >= soc[k + 1]) k++;
            double f = (charge - soc[k]) / (soc[k + 1] - soc[k]);
            double held = f < 0 ? 0 : f > 1 ? 1 : f;
            double u0 = f > 1 ? c.Ocv[n - 1] : DetMath.Max(0, c.Ocv[k] + f * (c.Ocv[k + 1] - c.Ocv[k]));
            double rise = temperature - c.ReferenceTemperature;
            _entropy = c.Entropy[k] + held * (c.Entropy[k + 1] - c.Entropy[k]);
            _u = u0 + rise * _entropy;
            double a = Law(temperature);
            _r0 = (c.R0[k] + held * (c.R0[k + 1] - c.R0[k])) * a;
            _r1 = (c.R1[k] + held * (c.R1[k + 1] - c.R1[k])) * a;
            _r2 = (c.R2[k] + held * (c.R2[k + 1] - c.R2[k])) * a;
            _tau1 = _r1 * c.C1;
            _tau2 = _r2 * c.C2;
            _kelvin = temperature + Air.Kelvin;
            Losses = Reversible = 0;
        }

        /// <summary>The temperature law a(T) at a temperature, °C: 1 + f_i·(e_i − 1) + f_c·(e_c − 1), the shares' sum being 1, so
        /// exactly 1 at T_r.</summary>
        public double Law(double temperature)
        {
            double[] law = _cell.TemperatureLaw;
            double x = 1 / (temperature + Air.Kelvin) - 1 / _tr;
            return 1 + law[1] * (DetMath.Exp(law[2] * x) - 1) + law[3] * (DetMath.Exp(law[4] * x) - 1);
        }

        /// <summary>The step's coefficients (Begin): a cell's open-circuit voltage U (V), its resistances (Ω), its pairs' time
        /// constants (s) and its entropic coefficient (V/K).</summary>
        public double OpenCircuit => _u;
        public double SeriesResistance => _r0;
        public double FastResistance => _r1;
        public double SlowResistance => _r2;
        public double FastTime => _tau1;
        public double SlowTime => _tau2;
        public double EntropyCoefficient => _entropy;

        /// <summary>The step's heat so far, J, the pack's: the resistors' (Losses, with backward Euler's own share) and the
        /// reversible −i·T·D (Reversible).</summary>
        public double Losses { get; private set; }
        public double Reversible { get; private set; }

        /// <summary>The pack's conductance to the air at the last Cool, W/K.</summary>
        public double Conductance { get; private set; }

        // ---- each sub-step ----

        /// <summary>The source the bus sees over a sub-step h (s), from the pairs at its start (V a cell): the pack's voltage behind
        /// its conductance (S), with the pairs at the sub-step's end.</summary>
        public void Source(double h, double fast, double slow, out double volts, out double conductance)
        {
            _h = h;
            _d1 = h / (_tau1 + h);
            _d2 = h / (_tau2 + h);
            volts = _series * (_u - (1 - _d1) * fast - (1 - _d2) * slow);
            conductance = _parallel / (_series * (_r0 + _d1 * _r1 + _d2 * _r2));
        }

        /// <summary>The pairs (V a cell) at the sub-step's end with the pack's current (A, positive in discharge), and the sub-step's
        /// heat.</summary>
        public void Advance(double amps, ref double fast, ref double slow)
        {
            double i = amps / _parallel, h = _h;
            double v1 = fast + _d1 * (i * _r1 - fast), v2 = slow + _d2 * (i * _r2 - slow);
            double q = i * i * _r0 * h + Pair(v1, fast, _r1, _cell.C1, h) + Pair(v2, slow, _r2, _cell.C2, h);
            Losses += _cells * q;
            Reversible -= _cells * i * _kelvin * _entropy * h;
            fast = v1;
            slow = v2;
        }

        /// <summary>The source the bus sees once a current has flowed for seconds (a flight begun flying, Propulsion.Steady): the
        /// fast pair at its resistor's drop, v_1 = i·R_1, where Advance leaves it, so R_1 whole joins the series resistance; the slow
        /// pair as Source has it over a sub-step h, from its voltage slow (V a cell). The pack's voltage behind its conductance (S).
        /// After Begin.</summary>
        public void SteadySource(double h, double slow, out double volts, out double conductance)
        {
            double d2 = h / (_tau2 + h);
            volts = _series * (_u - (1 - d2) * slow);
            conductance = _parallel / (_series * (_r0 + _r1 + d2 * _r2));
        }

        /// <summary>The fast pair (V a cell) at the drop of the pack's current (A, positive in discharge), v_1 = i·R_1.</summary>
        public double SettledFast(double amps) => amps / _parallel * _r1;

        // A pair's heat over a sub-step, J: its resistor's v'²h/R and backward Euler's ½C(v' − v)² (a pair of no resistance holds
        // nothing: the pure resistor's).
        static double Pair(double next, double was, double r, double c, double h)
        {
            double dv = next - was;
            return (r > 0 ? next * next * h / r : 0) + 0.5 * c * dv * dv;
        }

        // ---- once a step, at its end ----

        /// <summary>The pack's temperature (°C) after a step dt (s) of the heat Begin and Advance summed, at the drone's airspeed over
        /// the pack (m/s) and the rotors' mean v_h (m/s): T' = (C·T + Q + dt·G·T_air)/(C + dt·G), G at the step's start. An
        /// infinite heat capacity (the isothermal known-wrong) holds it.</summary>
        public double Cool(double temperature, double airspeed, double induced, double dt)
        {
            double g = Conductance = Conduct(temperature, airspeed, induced);
            if (!(_heatCapacity < double.PositiveInfinity)) return temperature;
            return (_heatCapacity * temperature + (Losses + Reversible) + dt * g * _airTemperature) / (_heatCapacity + dt * g);
        }

        /// <summary>
        /// The pack's conductance to the air, W/K (design 2.5): G = 1/(R_w''/A + 1/(A·(h_c + h_r))), h_c = ((s_w·h(u_w) + (1 −
        /// s_w)·h(u))³ + h_n³)^⅓, u_w² = u² + (k·v_h)². The forced h by Churchill and Bernstein's cylinder in crossflow on the
        /// width, as MotorHealth has it; the natural h_n by Churchill and Chu's horizontal cylinder on the width, the pack lying
        /// with its length across the drone (MotorHealth's motor stands: its vertical form); radiation h_r = εσ(T² + T_a²)(T + T_a).
        /// </summary>
        public double Conduct(double temperature, double airspeed, double induced)
        {
            CellSpec c = _cell;
            double k = _conductivity, nu = _viscosity, d = c.Width;
            double ta = _airTemperature + Air.Kelvin, ts = temperature + Air.Kelvin, rise = DetMath.Abs(temperature - _airTemperature);
            double u = airspeed > 0 ? airspeed : 0, wash = c.WashSpeedRatio * (induced > 0 ? induced : 0);
            double uw = DetMath.Sqrt(u * u + wash * wash);
            double hu = u > 0 ? Bernstein(u * d / nu) * k / d : 0, hw = uw > 0 ? Bernstein(uw * d / nu) * k / d : 0;
            double hf = c.WashShare * hw + (1 - c.WashShare) * hu;
            double ra = rise > 0 ? Gravity / (0.5 * (ta + ts)) * rise * d * d * d * AirPrandtl / (nu * nu) : 0;
            double nn = 0.60 + 0.387 * DetMath.Sqrt(DetMath.Cbrt(ra)) / _chu, hn = nn * nn * k / d;
            double hc = DetMath.Cbrt(hf * hf * hf + hn * hn * hn);
            double hr = c.Emissivity * StefanBoltzmann * (ts * ts + ta * ta) * (ts + ta);
            double a = c.Surface;
            return 1 / (c.WrapResistance / a + 1 / (a * (hc + hr)));
        }

        // Churchill and Bernstein's cylinder in crossflow (Re·Pr > 0.2): Nu = 0.3 + 0.62·Re^½·Pr^⅓/[1 + (0.4/Pr)^⅔]^¼·[1 + (Re/282000)^⅝]^⅘.
        double Bernstein(double re)
        {
            if (!(re > 0)) return 0.3;
            double tail = DetMath.Exp(0.8 * DetMath.Log(1 + DetMath.Exp(0.625 * DetMath.Log(re / 282000))));
            return 0.3 + 0.62 * DetMath.Sqrt(re) * _pr3 / _bernstein * tail;
        }
    }
}
