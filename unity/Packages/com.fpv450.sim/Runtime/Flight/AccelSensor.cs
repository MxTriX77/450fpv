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
    /// - LevelError: the flight's level error, ° (angle-mode 1.4, design 6, D-197): the angle between the level the board was calibrated
    ///   to and the rotors' axis, a quantile table [p₀, v₀, p₁, v₁, …] read at one draw a flight (DrawLevelError); null for none. Its
    ///   direction is uniform between the two azimuths, ° from the nose to the right. In ANGLE the drone holds that angle to the true
    ///   level and drifts that way until the pilot holds it with the right stick; acro never reads it.
    /// Estimated off is a known-wrong: ANGLE levels to the true attitude, which no board knows.
    /// </summary>
    public sealed class AccelSpec
    {
        public Double3 Position;
        public double CodesPerG = 2048;
        public bool Estimated = true;
        public double[] LevelError;
        public double LevelAzimuthLo = 0, LevelAzimuthHi = 360;

        /// <summary>The pilot's flights' level errors (design 6): 70 % within 0.4°, balanced (pilot: the share; derived: a pull a 2 m/s
        /// breeze gives); 25 % to 1.2°, light, and 5 % to 2.5°, more tangible (assumed: the shares' split; the sizes the sources'
        /// root-sum-square and plain sum: the calibration's surface, the gyro's drift, the grommets, the arms' twist).</summary>
        public static double[] PilotLevelError() => new[] { 0, 0, 0.70, 0.4, 0.95, 1.2, 1, 2.5 };

        public AccelSpec Clone()
        {
            var c = (AccelSpec)MemberwiseClone();
            c.LevelError = (double[])LevelError?.Clone();
            return c;
        }

        /// <summary>One flight's level error from random's stream imu.level, both draws recorded for the header, as the accelerometer's
        /// zero offset, g in body axes: tan ε along its direction in the board's plane. The estimate then calls the attitude leaning
        /// that way level. None, and no stream, without a table.</summary>
        public Double3 DrawLevelError(FlightRandom random)
        {
            if (LevelError == null) return default;
            SeedStream s = random.Open("imu.level");
            double error = random.DrawQuantile(ref s, "imu.level_error_deg", LevelError);
            double azimuth = random.Draw(ref s, "imu.level_error_azimuth_deg", LevelAzimuthLo, LevelAzimuthHi);
            const double degToRad = 0.017453292519943295;
            DetMath.SinCos(error * degToRad, out double sin, out double cos);
            DetMath.SinCos(azimuth * degToRad, out double right, out double forward);
            return new Double3(right, 0, forward) * (sin / cos);
        }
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
