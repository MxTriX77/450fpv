"""Hand numbers for w26-pid-wobble design.md 10 (task 1.2): the board's gyro, what the sim's sensor (GyroSensor) leaves out and why
each is written off by numbers (D-TBD-3, D-TBD-4): the zero-rate drift, scale and cross-axis, the grommets' mount, the blade passing
over the arm, the 2-blade rotor's 2/rev hub moment, the motors' commutation and the props' balance grade. Each line is set against
the sensor's own floor (0.050 deg/s RMS, a code of 0.061 deg/s) or the loop's. Run: python tools/flightbench/handcalc/imu_budget.py.
Labels: pilot, published, derived, assumed."""
import math

G = 9.80665
# The sensor (published: TDK DS-000347 §3.1; Betaflight 4.5's settings for the ICM-42688-P).
CODE = 1 / 16.4                 # deg/s a code
FLOOR = 0.050                   # deg/s RMS, the reading's floor (derived: GyroSensorTests.TheNoiseFloor reads 0.0503-0.0508)
AAF_HZ = 258.0                  # the anti-alias section, second order (published; Butterworth assumed)
ZRO_TC = 0.005                  # deg/s per deg C, zero-rate output against temperature (published)
SCALE, CROSS, NONLIN = 0.005, 0.0125, 0.001   # published bounds
# The drone with 1 kg (derived: design 2's table from drone.json).
MASS, I_ROLL, I_YAW = 4.958, 0.0464, 0.0590   # kg, kg m2
HOVER_W = 932.0                 # rad/s, the rotors at the hover
LEVER = 0.1598                  # m, the hub's lever (drone.json)
KAPPA = 0.0144                  # m, the props' torque over thrust (drone.json)


def aaf(hz):
    """The anti-alias section's gain at hz (an analogue Butterworth; the 8 kHz section differs by under 1 % to 300 Hz)."""
    return 1 / math.sqrt(1 + (hz / AAF_HZ) ** 4)


def rate_line(moment, inertia, hz):
    """The body's rate amplitude, deg/s, under a moment amplitude (N m) at hz, the body rigid: M / (I w)."""
    return math.degrees(moment / (inertia * 2 * math.pi * hz))


def main():
    thrust = MASS * G / 4
    rotor_hz = HOVER_W / (2 * math.pi)
    print(f"the drone with 1 kg: {MASS} kg, {thrust:.2f} N a rotor at the hover, the rotors at {rotor_hz:.1f} Hz (derived)")
    print(f"the sensor's floor {FLOOR:.3f} deg/s RMS, a code {CODE:.4f} deg/s (published, derived)")

    # Zero-rate drift: Betaflight's calibration at arming takes the first offset; the board warms after it (assumed 20 C).
    warm = 20.0
    drift = ZRO_TC * warm
    print(f"\nzero-rate drift: {ZRO_TC} deg/s/C over {warm:.0f} C (assumed) = {drift:.2f} deg/s, {drift / CODE:.2f} codes; "
          f"the class's bias instability 3-10 deg/h = {3 / 3600:.4f}-{10 / 3600:.4f} deg/s (published class)")
    assert drift / CODE < 2, "under two codes"

    # Scale, cross-axis, nonlinearity.
    roll = 250.0
    print(f"scale {SCALE * 100:.1f} % of loop gain = {20 * math.log10(1 + SCALE):.3f} dB; cross-axis {CROSS * 100:.2f} % of a {roll:.0f} deg/s "
          f"roll = {CROSS * roll:.2f} deg/s on another axis; nonlinearity {NONLIN * 100:.1f} % = {NONLIN * roll:.2f} deg/s")

    # The mount: four silicone grommets, each a 7 mm flange on the board's 4 mm hole, 1.8 mm of rubber a side (geometry assumed),
    # the board 10.5 g (published listing). Gent's relation from Shore A to Young's modulus (published). Snug, each grommet's
    # two flanges carry the board in parallel in compression, bonded: E (1 + 2 S^2), S the loaded over the free area (derived).
    board, flange, hole, side = 0.0105, 7e-3, 4e-3, 1.8e-3
    area = math.pi / 4 * (flange ** 2 - hole ** 2)
    shape = area / (math.pi * (flange + hole) * side)
    print(f"\nthe mount: {board * 1e3:.1f} g on four grommets, {area * 1e6:.1f} mm2 a flange, {side * 1e3:.1f} mm thick, shape factor {shape:.3f}")
    snug = []
    for shore in (40, 60):
        e = 0.0981 * (56 + 7.62336 * shore) / (0.137505 * (254 - 2.54 * shore)) * 1e6
        k = 4 * 2 * e * (1 + 2 * shape ** 2) * area / side
        f = math.sqrt(k / board) / (2 * math.pi)
        snug.append(f)
        print(f"  Shore A {shore}: E {e / 1e6:.2f} MPa, {k / 1e3:.0f} kN/m, {f:.0f} Hz snug; a fifth of it (loose nuts, assumed) "
              f"{f / math.sqrt(5):.0f} Hz")

    def passes(hz, fn, zeta=0.07):
        r = hz / fn
        return math.sqrt((1 + (2 * zeta * r) ** 2) / ((1 - r * r) ** 2 + (2 * zeta * r) ** 2))
    worst = max(passes(250, f) for f in snug)
    loose = max(passes(250, f / math.sqrt(5)) for f in snug)
    print(f"  at 250 Hz (every rotor's 1/rev under it) the board moves with the frame within {100 * (worst - 1):.0f} % snug and "
          f"{100 * (loose - 1):.0f} % loose (silicone's damping ratio 0.07 assumed); design 10 quotes 1.0-1.2 kHz, 5 % and 45 %")

    # The blade passing over the arm (LA-044's third part): the arm 33 mm under the blade slows the inflow about 14 %, a lift pulse
    # of 9 % of a blade's lift over 40 deg of turn (derived in design 10), two blades so a 2/rev train.
    pulse, width = 0.09, 40.0
    two_rev = 2 * (pulse * thrust / 2) / math.pi * math.sin(math.pi * width / 180)
    hz = 2 * rotor_hz
    one = rate_line(two_rev * LEVER, I_ROLL, hz)
    print(f"\nthe blade over the arm: {two_rev:.3f} N a rotor at 2/rev ({hz:.0f} Hz); on roll {one:.4f} deg/s a rotor, "
          f"{2 * one:.4f} with a side's two in phase (assumed worst), {2 * one * aaf(hz):.4f} past the anti-alias section")
    assert 2 * one < FLOOR, "under the floor"

    # The 2-blade rotor's 2/rev hub moment in forward flight (LA-044's first part): about 0.2 N m a rotor at the cruise (derived).
    hub = 0.2
    for hz in (330.0, 400.0):
        line = 2 * rate_line(hub, I_ROLL, hz)
        print(f"the hub moment at {hz:.0f} Hz: {line:.3f} deg/s with a side's two in phase, {line * aaf(hz):.3f} past the anti-alias "
              f"section; the RPM filter's second harmonic takes it")
    camera = 0.12   # m, the camera's mount from the centre of mass (assumed)
    print(f"  at the camera's mount {2 * hub / I_ROLL * camera:.2f} m/s2: the flapping unit's (A4), for the feed")

    # The commutation: 7 pole pairs, 6 steps an electrical turn, 42 a rev; its torque ripple about 5 % of the motor's (assumed).
    for w in (HOVER_W, 1.8 * HOVER_W):
        hz = 42 * w / (2 * math.pi)
        ripple = 0.05 * KAPPA * thrust * (w / HOVER_W) ** 2
        line = rate_line(ripple, I_YAW, hz)
        print(f"the commutation at {hz / 1e3:.1f} kHz: {ripple * 1e3:.1f} mN m, {line:.1e} deg/s on yaw, {line * aaf(hz):.1e} past the "
              f"anti-alias section")

    # The props' balance (LA-042): ISO 21940-11's G 6.3 (published) on a 10-inch prop of 15.3 g (assumed), and a blade 1 % heavier
    # than its twin at 0.05 m (assumed).
    prop = 0.0153
    e = 6.3e-3 / HOVER_W
    pull = prop * e * HOVER_W ** 2
    line = rate_line(pull * LEVER, I_ROLL, rotor_hz)
    print(f"\nthe balance grade G 6.3: {e * 1e6:.2f} um, {pull:.3f} N at 1/rev ({rotor_hz:.0f} Hz), {line:.4f} deg/s on roll")
    heavy = 0.01 * 0.0077 * 0.05
    grade = heavy / prop * HOVER_W * 1e3
    pull = heavy * HOVER_W ** 2
    print(f"a blade 1 % heavier: G {grade:.0f}, {pull:.2f} N, {rate_line(pull * LEVER, I_ROLL, rotor_hz):.2f} deg/s on roll; "
          f"the RPM notches take the 1/rev line before the PID sum")


if __name__ == "__main__":
    main()
