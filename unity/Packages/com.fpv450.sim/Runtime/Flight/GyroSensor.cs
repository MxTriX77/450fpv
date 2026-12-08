using Fpv450.Sim.Control;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// The board's gyro as Betaflight 4.5 sets the chip (w26-pid-wobble 1.2, design 10, model 113; FlightSetup.Gyro). The class's
    /// SpeedyBee F405 V4 carries an ICM-42688-P on silicone grommets, read at 8 kHz under the 4 kHz loop (published: the build's
    /// stack, D-066; pilot, fc-profiles §1). Its numbers, each labelled:
    /// - AntiAliasHz: the chip's anti-alias filter, second order at 258 Hz (published: Betaflight's aafLUT42688, delt 6, deltSqr 36,
    ///   bitshift 10, the gyro_hardware_lpf default; TDK DS-000347 gives its order and its −3 dB point), flown as a Butterworth
    ///   section (assumed: the data sheet gives no Q)
    /// - OutputHz: the output filter, second order, −3 dB at 2096 Hz (published: DS-000347 §5.5's table at the register's reset
    ///   value 0x16, "low latency"), flown as the same section; the decimation's 0.09 ms is left out (0.3° at 10 Hz)
    /// - NoiseDensity: the rate noise, 0.0028 °/s/√Hz (published: DS-000347 §3.1), white to the sample rate's half: σ =
    ///   density·√4000 = 0.177 °/s a sample (derived)
    /// - CodesPerDps: 16.4 codes per °/s at ±2000 °/s in 16 bits (published: DS-000347 §3.1; Betaflight's INV_FSR_2000DPS), so a
    ///   code is 0.061 °/s and the reading clips at 32767/16.4 = 1998.0 °/s and −32768/16.4 (derived), each sample rounded half
    ///   away from zero (assumed)
    /// Written off by numbers (design 10, D-TBD-3; tools/flightbench/handcalc/imu_budget.py): the zero-rate drift after Betaflight's
    /// calibration, scale, cross-axis and nonlinearity, the grommets' mount, the sense element's resonance and its own notch.
    /// Chain off is the ideal gyro, a known-wrong: the board's rate at the sample's instant, with no noise, filter or code.
    /// </summary>
    public sealed class GyroSpec
    {
        public double AntiAliasHz = 258;
        public double OutputHz = 2096;
        public double NoiseDensity = 0.0028;
        public double CodesPerDps = 16.4;
        public bool Chain = true;

        public GyroSpec Clone() => (GyroSpec)MemberwiseClone();
    }

    /// <summary>
    /// The board's gyro on its samples (GyroSpec), per axis in the pilot's axes, °/s: the board's rate plus the rate noise, the
    /// anti-alias section, the output section, rounding to a code and the code's range. The sections are Biquad lowpasses at the
    /// sample's 125 µs, their coefficients from DetMath at construction, applied in direct form 1, as the chip's are in its order.
    ///
    /// The noise is one draw a sample and axis from the stream imu.noise at a counter of the sample and the axis (SeedStream.BitsAt:
    /// no state, so a replay from the flight's start draws the same bits): the four 16-bit fields of the 64-bit draw summed
    /// (Irwin–Hall), centred and scaled to unit variance, so a draw is bounded at ±131070·√3/65536 = ±3.464σ. It perturbs one
    /// named physical quantity, the sensor's rate noise; never the pose.
    ///
    /// State: the six sections' delay lines, outside FlightState as the filter bank's are (D-045); a replay rebuilds them from the
    /// start, and the reading they make is the record's fc.gyro_prev. Allocates nothing after construction; IEEE basic
    /// operations only.
    /// </summary>
    public sealed class GyroSensor
    {
        /// <summary>The sample's period, µs: two samples a 4 kHz loop (FlightController.LoopDt), the chip's 8 kHz.</summary>
        public const double SampleUs = 125;

        /// <summary>The 16-bit code's range.</summary>
        public const int CodeMax = 32767, CodeMin = -32768;

        // The Irwin–Hall sum of four 16-bit fields: its mean, and the scale to unit variance (each field's variance about 65536²/12).
        const double FieldsMean = 131070, Unit = 1.7320508075688772 / 65536;

        readonly GyroSpec _spec;
        readonly Biquad[] _antiAlias = new Biquad[3], _output = new Biquad[3];
        readonly double _sigma;
        readonly SeedStream _noise;

        public GyroSensor(GyroSpec spec, SeedStream noise)
        {
            _spec = spec.Clone();
            _noise = noise;
            for (int a = 0; a < 3; a++)
            {
                _antiAlias[a] = Biquad.Lowpass(_spec.AntiAliasHz, SampleUs);
                _output[a] = Biquad.Lowpass(_spec.OutputHz, SampleUs);
            }
            _sigma = _spec.NoiseDensity * DetMath.Sqrt(0.5 * 1e6 / SampleUs);
        }

        public GyroSpec Spec => _spec;

        /// <summary>The rate noise's σ a sample before the filters, °/s.</summary>
        public double Sigma => _sigma;

        /// <summary>The sections settled on the board at rate (°/s, pilot axes): a board that has been still at it.</summary>
        public void Prime(in Axes3 rate)
        {
            for (int a = 0; a < 3; a++)
            {
                double x = rate[a];
                _antiAlias[a].X1 = _antiAlias[a].X2 = _antiAlias[a].Y1 = _antiAlias[a].Y2 = x;
                _output[a].X1 = _output[a].X2 = _output[a].Y1 = _output[a].Y2 = x;
            }
        }

        /// <summary>
        /// One axis's reading, °/s, of the board's rate (°/s) at sample n (counted from the flight's start, two a loop: the
        /// noise's counter is n·3 + axis). Each axis's samples come in their order.
        /// </summary>
        public double Sample(int axis, double rate, long n)
        {
            if (!_spec.Chain) return rate;
            double x = rate;
            if (_sigma > 0) x += _sigma * Draw(_noise.BitsAt(unchecked((ulong)n * 3 + (ulong)axis)));
            x = _antiAlias[axis].ApplyDF1(x);
            x = _output[axis].ApplyDF1(x);
            double c = x * _spec.CodesPerDps;
            if (!(c < CodeMax)) c = CodeMax; // NaN too, so the cast below is defined
            else if (c < CodeMin) c = CodeMin;
            long code = (long)(c >= 0 ? c + 0.5 : c - 0.5);
            return code / _spec.CodesPerDps;
        }

        /// <summary>The noise's draw in σ from a 64-bit word: its four 16-bit fields summed, centred, at unit variance.</summary>
        public static double Draw(ulong bits)
        {
            long sum = (long)(bits & 0xFFFF) + (long)((bits >> 16) & 0xFFFF) + (long)((bits >> 32) & 0xFFFF) + (long)(bits >> 48);
            return (sum - FieldsMean) * Unit;
        }
    }
}
