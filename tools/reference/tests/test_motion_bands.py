"""motion_bands.py on synthetic track_motion logs: a planted turn lands in its band at its RMS, the checkerboard noise
and the field pick land where they belong, and glitches tied to the fit's changes read as the tracker's while a
fit-independent floor does not (floor_check.py's test); the PID wobble's band reads a planted wobble through the
recorder's field pick, a steady turn's field-step line is no twist once retimed, broadband motion passes the twist test
only by chance, and the bench's printed cells read in the same terms. No test opens the real reference/ folder."""
import csv
import math
import random
from itertools import accumulate

import motion_bands as mb
import track_motion as tm

FPS, N = 30.0, 900


def write(path, roll, noise=0.0, glitch=0.0, seed=1, pitch=lambda t: 0.0):
    """A log of N frames: the roll turn per frame from roll(t) (deg), the checkerboard halves carrying +-noise each,
    pitch's from pitch(t) (still by default), yaw still; with glitch > 0 every frame's roll also jumps by glitch x its
    inlier-share change."""
    rng = random.Random(seed)
    inl = [0.9 + rng.uniform(-0.03, 0.03) * (1 + 3 * (rng.random() < 0.2)) for _ in range(N)]
    with open(path, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(tm.COLUMNS)
        for k in range(1, N + 1):
            t = (k - 1) / FPS
            row = dict(frame=k, time_s=f"{t:.5f}", dup=0, flag="ok", conf_roll=1, conf_pitch=1, conf_yaw=1,
                       n_fields=200, inlier_frac=inl[k - 1], resid_px=1.0, row_wobble_px=0.3, zoom=0.0)
            if k > 1:
                d = roll(t) - roll(t - 1 / FPS)
                e = rng.gauss(0, noise)
                if glitch:
                    i = k - 1
                    ch = inl[i] - 0.5 * (inl[i - 1] + inl[min(i + 1, N - 1)])
                    d += glitch * ch * (1 if rng.random() < 0.5 else -1)
                row.update(d_roll_deg=d + e, d_roll_a=d + 2 * e, d_roll_b=d, d_roll_top=d + 2 * e, d_roll_bot=d)
                p = pitch(t) - pitch(t - 1 / FPS)
                row.update({f"d_pitch_{s}": p for s in ("deg", "a", "b", "top", "bot")})
                row.update({f"d_yaw_{s}": 0.0 for s in ("deg", "a", "b", "top", "bot")})
            w.writerow([row.get(c, "") for c in tm.COLUMNS])


def roll_of(o, seg="all"):
    return o["segments"][seg]["axes"]["roll"]


def test_a_planted_turn_lands_in_its_band(tmp_path):
    p = tmp_path / "m.csv"
    write(p, lambda t: 0.10 * math.sqrt(2) * math.sin(2 * math.pi * 2.5 * t) + 0.05 * math.sqrt(2) * math.sin(2 * math.pi * 7.0 * t))
    a = roll_of(mb.analyse(mb.load(p), [("all", 1, N)], timing=False))
    assert a["angle"][0] < 0.01
    assert abs(a["angle"][1] - 0.10) < 0.01                      # 2.5 Hz, RMS 0.10 deg
    assert abs(a["angle"][2] - 0.05) < 0.005                     # 7 Hz, RMS 0.05 deg
    assert abs(a["rate"][2] - 0.05 * 2 * math.pi * 7.0) < 0.2    # its rate, deg/s


def test_the_checkerboard_noise_is_the_planted_noise(tmp_path):
    p = tmp_path / "m.csv"
    write(p, lambda t: 0.0, noise=0.01)
    a = roll_of(mb.analyse(mb.load(p), [("all", 1, N)], timing=False))
    for got, noise in zip(a["angle"], a["noise_angle"]):
        assert abs(got - noise) < 0.25 * got                     # (a - b) / 2 carries the full estimate's noise


def test_the_field_pick_is_the_rate_times_its_lag():
    sigma = 0.02
    total = math.sqrt(sum(v * v for v in mb.white_angle_bands(sigma, 64, FPS)[0]))
    assert abs(total - sigma * math.sqrt(1 - 0.4 / 15)) < 0.002   # white over 0.4-15 Hz


def test_glitches_tied_to_the_fit_read_as_the_trackers(tmp_path):
    p = tmp_path / "g.csv"
    write(p, lambda t: 0.0, glitch=4.0)
    a = roll_of(mb.analyse(mb.load(p), [("all", 1, N)], timing=False))
    q = a["h_by"]["inlier_frac"]
    assert q[3] / q[0] > 2 and a["glitch_floor"] > 0.5


def test_a_fit_independent_floor_reads_flat(tmp_path):
    p = tmp_path / "n.csv"
    write(p, lambda t: 0.0, noise=0.03)
    a = roll_of(mb.analyse(mb.load(p), [("all", 1, N)], timing=False))
    q = a["h_by"]["inlier_frac"]
    assert 0.75 < q[3] / q[0] < 1.33 and a["h_kurtosis"] < 3.6


def test_segments_parse_and_bad_ones_are_refused():
    assert mb.parse_segment("hover=2-180") == ("hover", 2, 180)
    for bad in ("hover", "=2-3", "a=3-2", "a=x-3"):
        try:
            mb.parse_segment(bad)
        except Exception:
            continue
        raise AssertionError(bad)


def test_the_recorders_field_steps_are_found_and_undone(tmp_path):
    """A steady 10 deg/s roll seen by a 29.97 fps recorder of 50 fields a second: each frame shows the newest field, so
    the turns run 2, 2, 1 fields (0.4, 0.4, 0.2 deg); retiming makes them even again."""
    p = tmp_path / "m.csv"
    q = 50 / 29.97
    write(p, lambda t: 10.0 * math.floor(t * FPS * q + 0.3) / 50.0)
    c = mb.load(p)
    fits = mb.retime(c, FPS)
    assert all(used and gain < 0.1 for *_, gain, used in fits)
    d = [v for v in c["d_roll_deg"][1:] if v == v]
    assert max(d) - min(d) < 0.02 and abs(sum(d) / len(d) - 10.0 / FPS) < 0.01


Q = 50 / 29.97                                             # fields per frame of a 29.97 fps recorder


def field(t):
    """The instant of the field the recorder shows at frame time t: the newest whole one, so 2, 2, 1 fields a frame."""
    return math.floor(t * FPS * Q + 0.3) / 50.0


def walk(seed, sigma):
    """A random walk of the angle, sigma deg a frame: broadband motion with no line in it."""
    rng = random.Random(seed)
    x = list(accumulate(rng.gauss(0, sigma) for _ in range(N + 2)))
    return lambda t: x[int(math.floor(t * FPS + 1e-9)) + 1]


def test_a_wobble_through_the_recorder_reads_its_band_peak_and_axes(tmp_path):
    """A 9.5 Hz roll of 0.10 deg RMS with pitch at half of it, on a slow sway, shown at the recorder's field instants and
    retimed: the band within 15 % (its rate the angle times 2 pi f), the peak within half a bin and about a line's own
    width, nearly every scan window a twist and few pitch-led. The field pick reads roll over pitch low, never high
    (0.73-0.97 of it over random phases, measured), so a window here and there reads pitch-led: pid-wobble-clips.md
    section 1."""
    p = tmp_path / "w.csv"
    a = 0.10 * math.sqrt(2)
    sway = lambda t: 3.0 * math.sin(2 * math.pi * 0.4 * t)
    write(p, lambda t: sway(field(t)) + a * math.sin(2 * math.pi * 9.5 * field(t)),
          pitch=lambda t: 0.5 * sway(field(t) + 0.3) + 0.5 * a * math.sin(2 * math.pi * 9.5 * field(t) + 0.7))
    o = mb.analyse(mb.load(p), [("all", 1, N)])
    s, w = o["segments"]["all"], roll_of(o)["narrow"]
    assert all(used for *_, used in o["retimed"])
    assert 0.085 < w["angle"][0] < 0.105
    assert abs(w["rate"][0] / w["angle"][0] / (2 * math.pi * 9.5) - 1) < 0.03
    nb = s["narrow"]
    assert abs(nb["hz"] - 9.5) < 0.25 and nb["width_hz"] < 1.5 * nb["line_width_hz"] and nb["over_median"] > 20
    assert 1.4 < nb["roll_over_pitch"] < 2.1
    assert s["twist"]["twists"] > 0.8 * s["twist"]["windows"] and s["twist"]["controls"] < 0.2 * s["twist"]["twists"]


def test_broadband_motion_shows_no_line_and_few_twists(tmp_path):
    """A random walk on roll and pitch: no narrowband peak, and PeaksIn's test passes on a few windows by chance alone
    (3-4 % of them over three seeds, measured): the rate against which a clip's twists are read."""
    p = tmp_path / "b.csv"
    r, q = walk(1, 0.03), walk(101, 0.03)
    write(p, r, noise=0.003, pitch=q)
    s = mb.analyse(mb.load(p), [("all", 1, N)])["segments"]["all"]
    assert s["narrow"]["over_median"] < 3
    assert s["twist"]["twists"] <= 0.1 * s["twist"]["windows"]


def test_a_steady_turn_is_no_twist_once_retimed(tmp_path):
    """A steady 10 deg/s roll shown by the recorder turns 0.4, 0.4, 0.2 deg a frame: a line at a third of the frame rate,
    10 Hz, in the twist band. Retimed, no window is a twist. The known-wrong: on the frames' own clock every one is."""
    p = tmp_path / "s.csv"
    write(p, lambda t: 10.0 * field(t), noise=0.003)
    kept = mb.analyse(mb.load(p), [("all", 1, N)], timing=False)["segments"]["all"]["twist"]
    assert kept["twists"] == kept["windows"] and all(abs(e[4] - FPS / 3) < 0.5 for e in kept["events"])
    assert mb.analyse(mb.load(p), [("all", 1, N)])["segments"]["all"]["twist"]["twists"] == 0


def test_a_burst_is_an_event_where_it_is(tmp_path):
    """1.5 s of a 9.5 Hz roll at 0.15 deg RMS, at 12-13.5 s inside 30 s of a gentle random walk: the largest event
    covers it and peaks near 9.5 Hz; every other event is the walk's chance, far smaller."""
    p = tmp_path / "u.csv"
    r, q, a = walk(5, 0.01), walk(6, 0.01), 0.15 * math.sqrt(2)
    write(p, lambda t: r(t) + (a * math.sin(2 * math.pi * 9.5 * field(t)) if 12.0 <= field(t) < 13.5 else 0.0),
          noise=0.003, pitch=q)
    ev = mb.analyse(mb.load(p), [("all", 1, N)])["segments"]["all"]["twist"]["events"]
    big = max(ev, key=lambda e: e[3])
    assert big[0] <= 12.0 * FPS + 1 and big[1] >= 13.5 * FPS + 1 and big[3] > 0.1 and abs(big[4] - 9.5) < 0.6
    assert all(e[3] < 0.2 * big[3] for e in ev if e is not big)


WOBBLE = """\
== The punch: hover 3 s, then the throttle stick to full for 1.0 s, sticks centred; a full pack; measured over the hold ==
  0.8 kg, the builder's loop (× 1.34):
    roll 6–14 Hz, °: 0.0378 / 0.0600 / 0.1081 / 0.2142 / 0.2550; at 0.10° or more on 118 of 200, above 3.5° on 0, under 0.05° on 1
    pitch, °: 0.0410 / 0.0529 / 0.0847 / 0.1280 / 0.1520; roll over pitch, the median seed's ratio 1.32
    roll rate 6–14 Hz, °/s: 2.1597 / 3.5047 / 6.3336 / 12.5361 / 15.2586
    the seeds' mean spectrum peaks at 9.4 Hz (8.307 °/s; its 4–6 Hz level 0.797 °/s, 8.5–11 Hz peak 8.307 °/s): peaks at 8.5–11 Hz; each seed's own peak at 8.5–11 Hz on 195 of 200, the seeds' peaks 7.9 / 8.6 / 9.4 / 10.2 / 11.0 Hz
    D-108's fields: 108 of 200 flights show one (704 fields); the field peak, °: 0.1059 / 0.1356 / 0.2008 / 0.3198 / 0.3788; the threshold, °: 0.1505 / 0.1602 / 0.1928 / 0.2375 / 0.2945
== The heavy hover: 3 kg, 60 s in Calm, 20 m up, held by SimPilot; the builder's numbers ==
  3 kg:
    roll 6–14 Hz, °: 0.0256 / 0.0267 / 0.0288 / 0.0313 / 0.0319; at 0.10° or more on 0 of 40, above 3.5° on 0, under 0.05° on 40
    pitch, °: 0.0155 / 0.0160 / 0.0172 / 0.0182 / 0.0193; roll over pitch, the median seed's ratio 1.69
    roll rate 6–14 Hz, °/s: 1.1781 / 1.2252 / 1.3147 / 1.4055 / 1.4329
    the seeds' mean spectrum peaks at 5.1 Hz (0.192 °/s; its 4–6 Hz level 0.170 °/s, 8.5–11 Hz peak 0.089 °/s): no peak at 8.5–11 Hz above twice its 4–6 Hz level; each seed's own peak at 8.5–11 Hz on 0 of 40, the seeds' peaks 4.2 / 4.3 / 5.2 / 6.3 / 7.1 Hz
== The damaged prop: one blade of the rear-right prop 12.7 mm short; 1 kg, a full pack; hover 120 s (its second half measured), then 15 % mixer throttle ==
  seed 1: the gyro's 100–250 Hz, °/s: roll 0.1346 → 2.2403 (× 16.6), pitch 0.1149 → 1.6224 (× 14.1)
"""


def test_the_benchs_cells_read_in_the_same_terms():
    punch, hover = mb.read_wobble(WOBBLE)
    assert (punch["section"], punch["cell"]) == ("The punch", "0.8 kg, the builder's loop (× 1.34)")
    assert punch["roll"][2] == 0.1081 and punch["pitch"][2] == 0.0847 and punch["roll_over_pitch"] == 1.32
    assert punch["hz"] == 9.4 and punch["peaks"] and punch["band_peak"] / punch["level"] > 10 and punch["seed_hz"][1] == 8.6
    assert hover["section"] == "The heavy hover" and hover["roll"][2] == 0.0288 and not hover["peaks"] and hover["in_band"] == 0
