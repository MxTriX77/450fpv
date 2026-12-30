using Fpv450.Sim.Control;

namespace Fpv450.Sim.Flight
{
    /// <summary>
    /// The board's accelerometer (angle-mode 1.1, design 2; FlightSetup.Accel), the ICM-42688-P's as Betaflight 4.5 sets it. Its
    /// numbers, each labelled:
    /// - Position: the board's place, body m (drone.json's electronics part: DroneSpec.BuildAccel)
    /// - CodesPerG: 2048 codes per g at ±16 g in 16 bits (published: Betaflight's ICM-426xx driver), so a code is 0.49 mg and the
    ///   reading clips at 32767/2048 = 15.9995 g and −16 g (derived), rounded half away from zero (assumed, as the gyro's)
    /// Written off by numbers (design 2): its noise (0.001° through the estimate's gain), vibration (0.002°, no bias), the chip's own
    /// filter ahead of Betaflight's 25 Hz one (under 1° of phase at 2.5 Hz).
    /// Estimated off is a known-wrong: ANGLE levels to the true attitude, which no board knows.
    /// </summary>
    public sealed class AccelSpec
    {
        public Double3 Position;
        public double CodesPerG = 2048;
        public bool Estimated = true;

        public AccelSpec Clone() => (AccelSpec)MemberwiseClone();
    }

    /// <summary>
    /// The board's accelerometer on its samples, one a 1 ms step (published: gyro_sync.c, 1000 Hz beside an 8 kHz gyro): the board's
    /// specific force over the step just ended (FlightCore.BoardForce) in g, plus the flight's zero offset, rounded to a code within the
    /// 16 bits, then Betaflight's PT2 at acc_lpf_hz (acceleration.c accUpdate). Its state is FcState's (AccelRaw, Accel1, Accel), so
    /// the log holds it whole. Allocates nothing after construction; IEEE basic operations only.
    /// </summary>
    public sealed class AccelSensor
    {
        /// <summary>Standard gravity, m/s²: one g of the reading (published, CGPM 1901).</summary>
        public const double G = 9.80665;

        /// <summary>The sample's rate, Hz: one a step (FlightCore.Dt).</summary>
        public const double SampleHz = 1000;

        const double TwoPi = 6.283185307179586, CutoffCorrectionPt2 = 1.553773974; // common/filter.c

        readonly AccelSpec _spec;
        readonly double _k;

        /// <param name="lpfHz">acc_lpf_hz; 0 for none.</param>
        /// <param name="offset">The sensor's zero offset this flight, g, body axes.</param>
        public AccelSensor(AccelSpec spec, double lpfHz, Double3 offset)
        {
            _spec = spec.Clone();
            Offset = offset;
            double omega = TwoPi * lpfHz * CutoffCorrectionPt2 / SampleHz;
            _k = lpfHz > 0 ? omega / (omega + 1) : 1;
        }

        public AccelSpec Spec => _spec;

        /// <summary>The sensor's zero offset this flight, g, body axes.</summary>
        public Double3 Offset { get; }

        /// <summary>One sample of the board's specific force, m/s² in body axes, into the state.</summary>
        public void Sample(ref FcState s, Double3 force)
        {
            Double3 x = Read(force);
            s.AccelRaw = x;
            s.Accel1 = s.Accel1 + (x - s.Accel1) * _k;
            s.Accel = s.Accel + (s.Accel1 - s.Accel) * _k;
        }

        /// <summary>The state of a sensor that has long read force: its filter settled on the code.</summary>
        public void Settle(ref FcState s, Double3 force) => s.AccelRaw = s.Accel1 = s.Accel = Read(force);

        Double3 Read(Double3 force)
        {
            Double3 g = force * (1 / G) + Offset;
            return new Double3(Code(g.X), Code(g.Y), Code(g.Z));
        }

        double Code(double g)
        {
            double c = g * _spec.CodesPerG;
            if (!(c < GyroSensor.CodeMax)) c = GyroSensor.CodeMax; // NaN too, so the cast below is defined
            else if (c < GyroSensor.CodeMin) c = GyroSensor.CodeMin;
            return (long)(c >= 0 ? c + 0.5 : c - 0.5) / _spec.CodesPerG;
        }
    }
}
