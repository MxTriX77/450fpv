"""Hand numbers for w26-pid-wobble design.md section 8 (task 1.3): how the feed's line-by-line read turns a roll of the
camera into a twist of each field's rows about the picture's centre, and how a pitch moves the centre. The rows' read
times are PAL's (published, 625/50): field row r is read (25 + r + 1/2) x 64 us after its field starts, 287 rows
(RollingShutter). With the shortest exposure a row has one tap, half the exposure (5 us) before its read.
Independent arithmetic: nothing here is read from the C#; RollingShutterTests pins the same numbers.
Run: python tools/feedbench/handcalc/roll_twist.py

The sums, by hand (A the amplitude, f the frequency):
- First row against last: rows 0 and 286 are read at 1 632 and 19 936 us, 286 x 64 = 18 304 us apart, either side of the
  reference row's 10 784 us. A roll A sin(2 pi f (t - t_ref)) crossing zero at the reference gives them
  A sin(2 pi f (t - t_ref - 5 us)) each, so they differ by 2 A sin(pi f 18 304 us) cos(2 pi f 5 us), the cosine 1 - 5e-8.
- 10 Hz, A = 0.20 deg: pi x 10 x 0.018304 = 0.575037 rad; sin = 0.575037 - 0.031691 + 0.000524 - 0.000004 = 0.543866;
  2 x 0.543866 x 0.20 = 0.21755 deg.
- 5 Hz, A = 0.20 deg: pi x 5 x 0.018304 = 0.287519 rad; sin = 0.287519 - 0.003961 + 0.000016 = 0.283574;
  2 x 0.283574 x 0.20 = 0.11343 deg.
- 5 Hz pitch, A = 0.30 deg: a turn about x keeps the turn about the optical axis at 0. A row's centre looks along the
  pitch at its read; within the field crossing zero the first row against the last is 2 x 0.283574 x 0.30 = 0.17014 deg.
  Over the 200 ms cycle (10 fields) the peaks fall 50 ms from field 0's reference, at 60 784 us: field 3's blanking, the
  nearest tap field 3's row 0 at 61 627 us, 843 us on; 0.30 cos(2 pi x 5 x 843e-6) = 0.30 x 0.999649 = 0.29989 deg.
- The design's 0.218 and 0.113 agree at their third decimal. Its "18.4 ms" is the whole read, 287 lines (18 368 us); the
  first row against the last is 286 lines: 0.2186 and 0.1140 deg on 18.4 ms, 0.2182 and 0.1138 on 287 lines, 0.2175 and
  0.1134 on 286, at most 0.001 deg apart, inside the +/- 0.005 deg band.
- The feed's history is 1 ms steps blended linearly: a row misses the swing by at most A (2 pi f)^2 h^2 / 8, 9.9e-5 deg for
  the 10 Hz roll, 2.5e-5 deg for the 5 Hz roll, 3.7e-5 deg for the pitch (the tests' per-row tolerance).
"""
import math

LINE_US, BLANKING_LINES, ROWS = 64.0, 25, 287   # PAL's line and field blanking (published), the field's rows
FIELD_US = 20000.0                              # 50 fields a second
MIN_EXPOSURE_US = 10.0                          # the Ratel 2's shortest shutter, 1/100 000 s (published)
HISTORY_US = 1000.0                             # the camera's history steps


def read_us(row):
    """Row r's read, us after its field starts."""
    return (BLANKING_LINES + row + 0.5) * LINE_US


def tap_us(row):
    """A one-tap row's tap: half the exposure before its read."""
    return read_us(row) - 0.5 * MIN_EXPOSURE_US


REFERENCE_US = read_us(ROWS // 2)               # the middle row's read: the scene is rendered with the camera there
SPAN_US = read_us(ROWS - 1) - read_us(0)        # the first row's read to the last's


def swing(amplitude, hz, us):
    return amplitude * math.sin(2.0 * math.pi * hz * us * 1e-6)


def first_to_last(amplitude, hz):
    """A swing crossing zero at the reference: the last row's tap against the first's, degrees."""
    return swing(amplitude, hz, tap_us(ROWS - 1) - REFERENCE_US) - swing(amplitude, hz, tap_us(0) - REFERENCE_US)


def closed_form(amplitude, hz, span_us):
    return 2.0 * amplitude * math.sin(math.pi * hz * span_us * 1e-6) * math.cos(math.pi * hz * MIN_EXPOSURE_US * 1e-6)


def blend(amplitude, hz):
    """The most a linear blend of the 1 ms history misses the swing by, degrees."""
    return amplitude * (2.0 * math.pi * hz * HISTORY_US * 1e-6) ** 2 / 8.0


def furthest_over_cycle(amplitude, hz, fields):
    """The largest |swing| any row's tap reads over the fields, the swing crossing zero at field 0's reference."""
    most, where = 0.0, None
    for field in range(fields):
        for row in range(ROWS):
            t = field * FIELD_US + tap_us(row) - REFERENCE_US
            s = abs(swing(amplitude, hz, t))
            if s > most:
                most, where = s, (field, row)
    return most, where


def main():
    print("The rows' reads (PAL, 287 rows)")
    print(f"  row 0 {read_us(0):.0f} us, reference row {ROWS // 2} {REFERENCE_US:.0f} us, row {ROWS - 1} {read_us(ROWS - 1):.0f} us")
    print(f"  first row to last: {SPAN_US:.0f} us ({(ROWS - 1)} lines); the field's whole read {ROWS * LINE_US:.0f} us (the design's 18.4 ms)")
    print(f"  a one-tap row's tap: {0.5 * MIN_EXPOSURE_US:.0f} us before its read")
    print()

    print("A roll of 0.20 deg crossing zero at the reference: the first row against the last, about the optical axis")
    for hz, spec in ((10.0, 0.218), (5.0, 0.113)):
        twist = first_to_last(0.20, hz)
        print(f"  {hz:4.0f} Hz: {twist:.5f} deg (closed form {closed_form(0.20, hz, SPAN_US):.5f}; on 287 lines "
              f"{closed_form(0.20, hz, ROWS * LINE_US):.5f}); the spec's {spec} +/- 0.005: "
              f"{'inside' if abs(twist - spec) <= 0.005 else 'OUTSIDE'}; the blend's bound {blend(0.20, hz):.1e} deg a row")
    print("  the centre: a turn about the optical axis leaves it where it is, 0 deg")
    print()

    print("A pitch of 0.30 deg at 5 Hz")
    print(f"  turn about the optical axis: 0 deg (a turn about x)")
    print(f"  the centre, first row against last in the field crossing zero: {first_to_last(0.30, 5.0):.5f} deg")
    most, (field, row) = furthest_over_cycle(0.30, 5.0, 10)
    peak = REFERENCE_US + 0.25 * 1e6 / 5.0
    nearest = 3 * FIELD_US + tap_us(0)
    print(f"  the centre's furthest over the cycle's 10 fields: {most:.5f} deg (field {field} row {row}); the peak at "
          f"{peak:.0f} us is in field 3's blanking, the nearest tap {nearest - peak:.0f} us on; the blend's bound "
          f"{blend(0.30, 5.0):.1e} deg")
    print()

    print("Design 8's table, in amplitudes A: within a field (286 lines; 287 in brackets), and one field to the next")
    for hz in (5.0, 10.0, 11.0):
        within = 2.0 * math.sin(math.pi * hz * SPAN_US * 1e-6)
        within287 = 2.0 * math.sin(math.pi * hz * ROWS * LINE_US * 1e-6)
        next_field = 2.0 * math.sin(math.pi * hz * FIELD_US * 1e-6)
        print(f"  {hz:4.0f} Hz: {within:.3f} A ({within287:.3f} A), {next_field:.3f} A")


if __name__ == "__main__":
    main()
