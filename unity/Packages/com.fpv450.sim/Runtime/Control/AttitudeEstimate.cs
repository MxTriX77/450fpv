using Fpv450.Sim.Flight;

namespace Fpv450.Sim.Control
{
    /// <summary>
    /// Betaflight 4.5.0's attitude estimate (angle-mode 1.1, design 2; flight/imu.c imuMahonyAHRSupdate, imuCalcKpGain,
    /// imuIsAccelerometerHealthy, imuUpdateEulerAngles; published, read and never copied): what ANGLE levels to, for the board does not
    /// know its attitude. A quaternion turned by the filtered gyro (its latest value through a 200 Hz PT1 run every loop, gyro.c
    /// imuGyroFilter) and pulled toward the accelerometer's direction at imu_dcm_kp / 10000 a second, while that reads between 0.9 and
    /// 1.1 g. On a multirotor the accelerometer reads the thrust and the drag over the mass, not gravity, so the estimate creeps
    /// toward "level" while a tilt is held, as the source's arithmetic has it.
    ///
    /// It runs every AcroSteps steps, or every imu_process_denom while ANGLE is on (fc/core.c processRxModes), at a step's first loop
    /// (assumed phase), its dt the time since it last ran. Its state is FcState's. Allocates nothing; IEEE basic operations only
    /// (DetMath in place of Betaflight's own approximations: under 0.005° apart, a twentieth of the estimate's step).
    /// </summary>
    public sealed class AttitudeEstimate
    {
        /// <summary>Steps between two estimates in acro: 100 Hz (published, fc/tasks.c).</summary>
        public const int AcroSteps = 10;

        /// <summary>The low-pass on the filtered gyro the estimate reads, Hz (published, gyro.h GYRO_IMU_DOWNSAMPLE_CUTOFF_HZ; its gain at the
        /// PID loop's time step, gyro_init.c).</summary>
        public const double GyroCutoffHz = 200;

        /// <summary>After a disarm or a turn of the disarmed drone: the quiet time, every axis under QuietRate (°/s) and the accelerometer
        /// healthy, before the fast gain, and that gain's time, in steps (published: 250 ms, 500 ms, 15 °/s).</summary>
        public const double QuietSteps = 250, ResetSteps = 500, QuietRate = 15;

        /// <summary>The accelerometer is read while its square lies between these, g² (published: 0.9 to 1.1 g).</summary>
        public const double LeastSquare = 0.81, MostSquare = 1.21;

        const double RadToDeg = 57.29577951308232, DegToRad = 0.017453292519943295, TwoPi = 6.283185307179586;

        /// <summary>The gain's state (FcState.EstimatePhase): disarmed (× 10), armed (× 1), the quiet time after a disarm (× 1), the fast
        /// time after it (× 100).</summary>
        public enum Phase : byte { Disarmed = 0, Armed = 1, Quiet = 2, Reset = 3 }

        readonly double _kp, _kGyro;
        readonly int _angleSteps;

        public AttitudeEstimate(in FcSettings settings)
        {
            _kp = settings.imu_dcm_kp / 10000;
            _angleSteps = (int)settings.imu_process_denom;
            double omega = TwoPi * GyroCutoffHz * FlightController.LoopDt;
            _kGyro = omega / (omega + 1);
        }

        /// <summary>One loop of the 200 Hz low-pass on the filtered gyro.</summary>
        public void Filter(ref FcState s)
        {
            s.GyroImu.Roll += _kGyro * (s.GyroFiltered.Roll - s.GyroImu.Roll);
            s.GyroImu.Pitch += _kGyro * (s.GyroFiltered.Pitch - s.GyroImu.Pitch);
            s.GyroImu.Yaw += _kGyro * (s.GyroFiltered.Yaw - s.GyroImu.Yaw);
        }

        /// <summary>Whether the estimate runs at step, in ANGLE or in acro.</summary>
        public bool Due(long step, bool angle) => step % (angle ? _angleSteps : AcroSteps) == 0;

        /// <summary>One estimate at step: the gyro's turn since the last one, corrected toward the accelerometer.</summary>
        public void Run(ref FcState s, bool armed, long step)
        {
            double dt = (step - s.EstimateAt) * FlightCore.Dt;
            s.EstimateAt = step;
            Double3 a = s.Accel;
            double square = Double3.Dot(a, a);
            bool healthy = square > LeastSquare && square < MostSquare;
            double kp = Gain(ref s, armed, healthy, step);

            // The gyro's rate in body axes (FlightCore.Gyro's inverse), and the correction: the reading's direction across the estimate's up.
            Double3 w = new Double3(s.GyroImu.Pitch, s.GyroImu.Yaw, -s.GyroImu.Roll) * DegToRad;
            if (healthy) w = w + Double3.Cross(a, Up(s.Estimate)) * (kp / DetMath.Sqrt(square));
            s.Estimate = Quat.Integrate(s.Estimate, w, dt);
            Angles(ref s);
        }

        /// <summary>The estimate settled on a board that has long stood at attitude, reading s.Accel: its up along that reading, its heading
        /// the attitude's; and the gyro's low-pass on the filtered gyro.</summary>
        public void Settle(ref FcState s, in Quat attitude, long step)
        {
            s.EstimateAt = step;
            s.GyroImu = s.GyroFiltered;
            Double3 a = s.Accel * (1 / s.Accel.Length()), up = Up(attitude), axis = Double3.Cross(a, up);
            s.Estimate = (attitude * new Quat(axis.X, axis.Y, axis.Z, 1 + Double3.Dot(a, up)).Normalized()).Normalized();
            Angles(ref s);
        }

        /// <summary>The roll and pitch of the state's estimate, in steps of 0.1° (attitude.raw).</summary>
        public static void Angles(ref FcState s) => Of(s.Estimate, out s.EstimateRoll, out s.EstimatePitch, true);

        /// <summary>An attitude's roll and pitch as imuUpdateEulerAngles takes them, ° (roll right in −180…180, nose down in −90…90),
        /// rounded to its 0.1° or not.</summary>
        public static void Of(in Quat attitude, out double roll, out double pitch, bool rounded = false)
        {
            Double3 up = Up(attitude);
            roll = DetMath.Atan2(-up.X, up.Y) * RadToDeg;
            pitch = 90 - DetMath.Acos(-up.Z) * RadToDeg;
            if (!rounded) return;
            roll = DetMath.Round(roll * 10) / 10;
            pitch = DetMath.Round(pitch * 10) / 10;
        }

        static Double3 Up(in Quat attitude) => attitude.InverseRotate(new Double3(0, 1, 0));

        // imuCalcKpGain: the gain by the arm state. A disarm, a turn past QuietRate or an unhealthy accelerometer while disarmed
        // starts the quiet time again; at its end the gain is a hundred times as large for ResetSteps, then ten times.
        double Gain(ref FcState s, bool armed, bool healthy, long step)
        {
            if (armed)
            {
                s.EstimatePhase = (byte)Phase.Armed;
                return _kp;
            }
            bool turning = DetMath.Abs(s.GyroImu.Roll) > QuietRate || DetMath.Abs(s.GyroImu.Pitch) > QuietRate || DetMath.Abs(s.GyroImu.Yaw) > QuietRate;
            if (turning || !healthy || s.EstimatePhase == (byte)Phase.Armed)
            {
                s.EstimatePhase = (byte)Phase.Quiet;
                s.EstimateUntil = step + QuietSteps;
            }
            switch ((Phase)s.EstimatePhase)
            {
                case Phase.Quiet:
                    if (step >= s.EstimateUntil)
                    {
                        s.EstimatePhase = (byte)Phase.Reset;
                        s.EstimateUntil = step + ResetSteps;
                    }
                    return _kp;
                case Phase.Reset:
                    if (step >= s.EstimateUntil) s.EstimatePhase = (byte)Phase.Disarmed;
                    return _kp * 100;
                default:
                    return _kp * 10;
            }
        }
    }
}
