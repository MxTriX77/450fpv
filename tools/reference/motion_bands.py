"""The camera's turn by band and by flight phase, from a track_motion.py log, with the measurement's own share split off
(D-064; docs/reference-notes/ground-micro-motion.md).

    python tools/reference/motion_bands.py --letter S --segment cruise=40-280 --segment turn=281-370 [--json out.json]
    python tools/reference/motion_bands.py --csv <motion.csv> --segment hover=2-180

A segment is NAME=FIRST-LAST, in the log's 1-based frames, both included. Per segment and axis (roll, pitch, yaw), over
its usable frames (conf >= 0.5, not within 2 frames of a picture loss, wind_stats' rules):
- the rate's mean and spread (deg/s), and its 95th percentile of |rate|
- the turn's power by band, from a Welch spectrum of the frame-to-frame turn (Hann, 64 frames, half overlap; 32 frames
  when no run holds 64; none when no run holds 32): RMS of the angle (deg) and of the rate (deg/s) in BANDS. The angle's
  PSD is the turn's over 4 sin^2(pi f / fps), the rate's is the turn's times fps^2.
- the measurement's parts, in the same bands:
  - noise: half the difference of the turn fitted on the two checkerboard halves of the grid (the fit's own
    random error, which a rigid turn shares and noise does not)
  - parallax: half the top-minus-bottom difference (near scenery below, far above: the drone's own motion), which
    holds the noise too
  - the recorder's field pick (hover-micro-motion.md section 2.3): each frame shows the newest whole field, so its
    instant lags the frame clock by 0-20 ms, sigma 5.8 ms; times the rate's spread it is a white error on the angle
- floor_check.py's test of the high-frequency floor (hover-micro-motion.md section 2): h = x[i] - (x[i-1] + x[i+1]) / 2
  on the summed angle, its kurtosis and the share of its power in the top 5 % of frames, and its RMS by quartile of the
  fit's own frame-to-frame change (inlier share, residual, field count). About 1 from the bottom quartile to the top
  means the floor does not know what the fit did; a rise means glitches, and 1 - (bottom / all)^2 bounds their share.
- the wobble (wind.md section 1.4): the summed angle less its 0.6 s trend; its spread, kurtosis and 1/e correlation
  time, and its events beyond 2 sigma (per minute, median duration and decay from the peak to 1/e)
- the rolling-shutter check: the fit's per-row sideways residual (row_wobble_px), against the fit's residual
- the forward-motion term (zoom: forward speed over depth, per frame)
- the PID wobble's band (w26-pid-wobble design 8; docs/reference-notes/pid-wobble-clips.md), WobbleScenario's measures
  on the frames:
  - per axis, 6-14 Hz RMS of the angle (deg) and of its rate (deg/s, each bin's angle times 2 pi f, as
    WobbleScenario.BandRms), with the noise, parallax and field pick in the same band and the real bounds as above
  - the roll rate's narrowband peak over 6-14 Hz: its frequency, its full width at half power (a pure line reads the
    window's own width), its power over the band's median, and roll against pitch (the band's RMS, and at the peak)
  - the twist scan: 32-frame windows every 8 frames, each put to WobbleScenario.PeaksIn's test (the roll rate's
    largest over 2 Hz to the frames' Nyquist lies at 9-11 Hz and stands above twice its 4-6 Hz level), a twist when it
    also has roll at least pitch and at least twice the window's own noise over 6-14 Hz; runs of such windows are events
  - with --sim, flightbench --wobble's printed cells read in the same terms (read_wobble)
"""
import argparse
import csv
import json
import math
import re
import sys
from itertools import accumulate
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "wind"))
import wind_stats as ws  # noqa: E402

from ref_paths import REPO_ROOT, RefError, frames_dir, frames_path, letter  # noqa: E402

AXES = ("roll", "pitch", "yaw")
BANDS = ((0.4, 1.0), (1.0, 4.0), (4.0, 15.5))     # "below 1 Hz", "1-4 Hz", "4-15 Hz" (the frames' Nyquist)
PICK_S = 0.020 / math.sqrt(12)                    # the field pick's lag spread, s (uniform over a 20 ms field)
FIELD_HZ = 50.0                                   # PAL fields a second
CONF = ws.CONF
NAN = math.nan
NARROW = (6.0, 14.0)      # the wobble's band, Hz, both ends in (WobbleScenario.FromHz, ToHz)
TWIST = (9.0, 11.0)       # a regular roll twist: the sim's punch peaks at 9.4 Hz (loop-margins.md section 5)
LEVEL = (4.0, 6.0)        # PeaksIn's reference level
REACH = 2.0               # PeaksIn searches from here (to 40 Hz in the sim; to the frames' Nyquist here)
SCAN, HOP = 32, 8         # the twist scan's window and step, frames (32 at 30 fps: 1.07 s, the sim's punch holds 1.0 s)
HANN_FWHM = 1.44          # a Hann window's half-power width, bins: a pure line's own width


def load(path):
    rows = list(csv.DictReader(Path(path).open(encoding="utf-8")))
    num = lambda r, k: float(r[k]) if r.get(k, "") not in ("", None) else NAN
    keys = [k for k in rows[0].keys() if k not in ("dup", "flag")] if rows else []
    cols = {k: [num(r, k) for r in rows] for k in keys}
    lost = [r.get("flag", "ok") == "no_picture" for r in rows]
    n = len(rows)
    cols["near_loss"] = [any(lost[max(0, i - ws.LOSS_GUARD):i + ws.LOSS_GUARD + 1]) for i in range(n)]
    cols["dup"] = [r.get("dup", "0") == "1" for r in rows]
    return cols


def parse_segment(text):
    name, _, rng = text.partition("=")
    a, _, b = rng.partition("-")
    if not name or not a.isdigit() or not b.isdigit() or int(b) < int(a):
        raise argparse.ArgumentTypeError(f"segment {text!r}: want NAME=FIRST-LAST")
    return name, int(a), int(b)


def welch(x, spans, n, linear):
    """Mean one-sided PSD per frame-frequency (unit^2 per cycle/frame) of x over Hann windows of n inside spans,
    each window less its linear trend (linear) or its mean."""
    win = ws.hanning(n)
    norm = math.fsum(a * a for a in win)
    specs = []
    for a, b in spans:
        for s in range(a, b - n + 1, n // 2):
            seg = ws.detrend_linear(x[s:s + n]) if linear else [u - math.fsum(x[s:s + n]) / n for u in x[s:s + n]]
            p = [abs(c) ** 2 / norm for c in ws.rfft([u * v for u, v in zip(seg, win)])]
            for i in range(1, len(p) - 1):
                p[i] *= 2
            specs.append(p)
    return [math.fsum(col) / len(specs) for col in zip(*specs)], len(specs)


def summed(d, spans):
    """The angle: the turns summed inside each run, from 0."""
    x = [NAN] * len(d)
    for a, b in spans:
        acc = 0.0
        for i in range(a, b):
            acc += d[i]
            x[i] = acc
    return x


def band_rms(psd, n, fps, gain=lambda f: 1.0):
    df = fps / n
    return [math.sqrt(math.fsum(p * gain(i * df) for i, p in enumerate(psd) if i and lo <= i * df < hi) * df / fps)
            for lo, hi in BANDS]


def spectra(d, spans, n, fps):
    """(angle band RMS, rate band RMS, the angle's PSD): the angle's from the summed turn less each window's trend
    (wind_stats' way, so a low band does not take a high band's leakage), the rate's from the turn itself."""
    pa, nw = welch(summed(d, spans), spans, n, True)
    pr, _ = welch(d, spans, n, False)
    return band_rms(pa, n, fps), band_rms(pr, n, fps, lambda f: fps * fps), pa, nw


def white_angle_bands(sigma, n, fps):
    """(angle, rate) band RMS that a white error of sigma per frame on the angle adds (the field pick)."""
    flat = [2 * sigma * sigma] * (n // 2 + 1)
    turn = [2 * sigma * sigma * 4 * math.sin(math.pi * i / n) ** 2 for i in range(n // 2 + 1)]
    return band_rms(flat, n, fps), band_rms(turn, n, fps, lambda f: fps * fps)


def narrow_rms(psd, n, fps, band=NARROW):
    """(angle deg, rate deg/s) RMS over band, both ends in, from an angle PSD (welch's): the rate as each bin's angle
    times 2 pi f, as WobbleScenario.BandRms (the frame-to-frame turn would under-read a 10 Hz rate by
    sin(pi f / fps) / (pi f / fps), 0.83 at 30 frames a second)."""
    df = fps / n
    sel = [(i * df, p) for i, p in enumerate(psd) if i and band[0] <= i * df <= band[1]]
    return (math.sqrt(math.fsum(p for _, p in sel) / n),
            math.sqrt(math.fsum(p * (2 * math.pi * f) ** 2 for f, p in sel) / n))


def narrow_peak(roll, pitch, n, fps, band=NARROW):
    """The roll rate's narrowband peak over band, from the roll and pitch angle PSDs (welch's): its frequency (a
    parabola through the log power at the top bin and its neighbours, when the top bin lies inside the band; at the
    band's edge it is that bin's, and inside is False: the spectrum only falls or rises across the band), its full
    width at half power (linear between bins; NaN when it never falls to half on a side), its power over the band's
    median, roll over pitch at the peak (amplitude), and a pure line's own width here (HANN_FWHM bins)."""
    df = fps / n
    rate = [p * (2 * math.pi * i * df) ** 2 for i, p in enumerate(roll)]
    bins = [i for i in range(1, len(rate)) if band[0] <= i * df <= band[1]]
    top = max(bins, key=lambda i: rate[i])
    peak, hz, inside = rate[top], top * df, bins[0] < top < bins[-1]
    if inside and min(rate[top - 1], rate[top + 1]) > 0:
        a, b, c = (math.log(rate[i]) for i in (top - 1, top, top + 1))
        if a - 2 * b + c < 0:
            hz += 0.5 * (a - c) / (a - 2 * b + c) * df

    def edge(step):
        i = top
        while 0 < i + step < len(rate):
            j = i + step
            if rate[j] <= peak / 2:
                return (i + (rate[i] - peak / 2) / (rate[i] - rate[j]) * step) * df
            i = j
        return NAN
    med = sorted(rate[i] for i in bins)[len(bins) // 2]
    return dict(hz=hz, inside=inside, width_hz=edge(1) - edge(-1), line_width_hz=HANN_FWHM * df,
                over_median=peak / med if med else NAN,
                roll_over_pitch_at_peak=math.sqrt(roll[top] / pitch[top]) if pitch[top] else NAN)


def twist_scan(turns, noise, spans, fps, n=SCAN, hop=HOP):
    """WobbleScenario.PeaksIn window by window: n frames every hop inside each usable run. turns: per axis the
    frame-to-frame turns (NaN where unusable); noise: per axis the checkerboard half-difference. Each window's angle, its
    line removed and Hann-tapered (welch's), gives each axis's rate amplitude spectrum (each bin's angle times 2 pi f).
    An axis peaks when that spectrum's largest from REACH to below the frames' Nyquist lies in TWIST and stands above
    twice its RMS level over LEVEL. The window is a twist when roll peaks and its roll over NARROW is at least its
    pitch's and at least twice its noise's; the same with roll and pitch swapped is the control (a pitch-led line, which
    the PID wobble is not, and which broadband motion makes as often). Returns each window: its start (index into
    turns), the roll's peak Hz (a parabola through the log amplitudes), the NARROW RMS of roll, pitch and roll's noise
    (deg), peaks, twist, control."""
    ang = {ax: summed(d, spans) for ax, d in turns.items()}
    nz = {ax: summed(d, spans) for ax, d in noise.items()}
    df = fps / n
    reach = [i for i in range(1, n // 2) if i * df >= REACH]
    level = [i for i in reach if LEVEL[0] <= i * df <= LEVEL[1]]

    def read(p):
        amp = [math.sqrt(v) * 2 * math.pi * i * df for i, v in enumerate(p)]
        top = max(reach, key=lambda i: amp[i])
        lvl = math.sqrt(math.fsum(amp[i] ** 2 for i in level) / len(level))
        hz = top * df
        if min(amp[top - 1], amp[top + 1]) > 0:
            a, b, c = (math.log(amp[i]) for i in (top - 1, top, top + 1))
            hz += 0.5 * (a - c) / (a - 2 * b + c) * df if a - 2 * b + c < 0 else 0.0
        return hz, TWIST[0] <= top * df <= TWIST[1] and amp[top] > 2 * lvl, narrow_rms(p, n, fps)[0]
    out = []
    for a, b in spans:
        for s in range(a, b - n + 1, hop):
            (hz, peaks, roll), (_, pp, pitch) = (read(welch(ang[ax], [(s, s + n)], n, True)[0]) for ax in ("roll", "pitch"))
            nr, npi = (narrow_rms(welch(nz[ax], [(s, s + n)], n, True)[0], n, fps)[0] for ax in ("roll", "pitch"))
            out.append(dict(start=s, hz=hz, roll=roll, pitch=pitch, noise=nr, peaks=peaks,
                            twist=peaks and roll >= pitch and roll >= 2 * nr,
                            control=pp and pitch >= roll and pitch >= 2 * npi))
    return out


def twist_events(windows, hop=HOP):
    """Runs of twist windows, each the last one's start plus hop: [first start, last start, windows, the largest roll
    over NARROW (deg), the median peak Hz]."""
    ev = []
    for w in windows:
        if not w["twist"]:
            continue
        if ev and w["start"] - ev[-1][1] == hop:
            e = ev[-1]
            e[1], e[2], e[3] = w["start"], e[2] + 1, max(e[3], w["roll"])
            e[4].append(w["hz"])
        else:
            ev.append([w["start"], w["start"], 1, w["roll"], [w["hz"]]])
    return [e[:4] + [sorted(e[4])[len(e[4]) // 2]] for e in ev]


def spread(text):
    return [float(v) for v in text.split("(")[0].split(" / ")]


def read_wobble(text):
    """flightbench --wobble's printed cells in this tool's terms. Per cell (its section and name): the roll's and the
    pitch's 6-14 Hz angle RMS over the seeds (min / 5 % / median / 95 % / max, deg), the median seed's roll over pitch,
    the roll rate's 6-14 Hz RMS (deg/s), the seeds' mean roll rate spectrum's peak (Hz, deg/s), its 4-6 Hz level and
    its 8.5-11 Hz peak (deg/s), whether it peaks there (PeaksIn), and the seeds' own peaks (Hz; their spread is the
    nearest the bench prints to a width: the peak's scatter, not one line's own width)."""
    cells, section, cur = [], None, None
    for line in text.splitlines():
        m = re.match(r"== (.+?)(?::| ==)", line)
        if m:
            section, cur = m.group(1), None
            continue
        m = re.match(r"  (\S.*):$", line)
        if m and section:
            cur = dict(section=section, cell=m.group(1))
            cells.append(cur)
            continue
        if cur is None:
            continue
        if m := re.match(r"    roll 6\S14 Hz, \S+: ([^;]+);", line):
            cur["roll"] = spread(m.group(1))
        elif m := re.match(r"    pitch, \S+: ([^;]+); roll over pitch, the median seed's ratio ([\d.]+)", line):
            cur["pitch"], cur["roll_over_pitch"] = spread(m.group(1)), float(m.group(2))
        elif m := re.match(r"    roll rate 6\S14 Hz, \S+: (.+)$", line):
            cur["roll_rate"] = spread(m.group(1))
        elif m := re.search(r"mean spectrum peaks at ([\d.]+) Hz \(([\d.]+) \S+; its 4\S6 Hz level ([\d.]+) \S+, "
                            r"8\.5\S11 Hz peak ([\d.]+) \S+\): (no peak|peaks)[^;]*; each seed's own peak at 8\.5\S11 Hz "
                            r"on (\d+) of (\d+), the seeds' peaks (.+) Hz", line):
            g = m.groups()
            cur.update(hz=float(g[0]), peak=float(g[1]), level=float(g[2]), band_peak=float(g[3]),
                       peaks=g[4] == "peaks", in_band=int(g[5]), seeds=int(g[6]), seed_hz=spread(g[7]))
    return [c for c in cells if "roll" in c and "hz" in c]


def quartiles(pairs):
    pairs = sorted(pairs)
    k = len(pairs) // 4
    if k < 3:
        return [NAN] * 4
    return [math.sqrt(math.fsum(h * h for _, h in pairs[j * k:(j + 1) * k]) / k) for j in range(4)]


def second_diff(v, i):
    return abs(v[i] - 0.5 * (v[i - 1] + v[i + 1]))


def field_steps(c, lo, hi, fps, field_hz=FIELD_HZ):
    """The fields each frame advanced in frames [lo, hi): the recorder shows the newest whole field at each of its
    ticks, so frame k shows field floor(k q + phi), q = field_hz / the frame rate, and the steps run 2, 2, 1 at about
    30 frames a second (40, 40 and 20 ms, not 33). (q, phi) is the pair that best explains the turns: each turn is the
    local rate times its step. Returns (steps, q, phi, gain): gain is the residual's power with the steps over the
    one with uniform frames (below 1 when the pattern is there)."""
    axes = [c[f"d_{ax}_deg"] for ax in AXES]
    usable = [i for i in range(lo + 3, hi - 3) if all(x[j] == x[j] for x in axes for j in range(i - 3, i + 4))]
    if len(usable) < 30:
        return None
    q0 = field_hz / fps

    pre = [[0.0] + list(accumulate(v if v == v else 0.0 for v in x[lo:hi])) for x in axes]

    def sse(steps):
        ps = [0] + list(accumulate(steps))
        e = 0.0
        for x, px in zip(axes, pre):
            for i in usable:
                j = i - lo
                r = (px[j + 4] - px[j - 3]) / (ps[j + 4] - ps[j - 3])
                e += (x[i] - r * steps[j]) ** 2
        return e
    best = None
    for qi in range(-60, 61):
        q = q0 * (1 + qi * 5e-5)
        for pi in range(20):
            phi = pi / 20
            st = [math.floor(k * q + phi) - math.floor((k - 1) * q + phi) for k in range(lo, hi)]
            if min(st) < 1:
                continue
            e = sse(st)
            if best is None or e < best[0]:
                best = (e, st, q, phi)
    flat = sse([1] * (hi - lo))
    e, st, q, phi = best
    return st, q, phi, e / flat if flat else NAN


def retime(c, fps, block=150):
    """Each frame's turn rescaled to a uniform frame clock: d * (fields per frame on average / its own step).
    Fitted in blocks (the recorder's clock may slip between them). Returns the per-block fits."""
    n = len(c["frame"])
    fits = []
    for lo in range(1, n, block):
        hi = min(n, lo + block)
        r = field_steps(c, lo, hi, fps)
        if r is None:
            continue
        st, q, phi, gain = r
        if not gain < 0.95:                                   # no pattern to correct here (a still camera, say)
            fits.append((lo + 1, hi, q, phi, gain, False))
            continue
        for i in range(lo, hi):
            scale = q / st[i - lo]
            for ax in AXES:
                for tag in ("deg", "a", "b", "top", "bot"):
                    k = f"d_{ax}_{tag}"
                    if k in c and c[k][i] == c[k][i]:
                        c[k][i] *= scale
        fits.append((lo + 1, hi, q, phi, gain, True))
    return fits


def real_bounds(a, retimed, bands=BANDS):
    """The camera's own motion per band (BANDS, or the bands given), as [low, high] for the angle (deg) and the rate
    (deg/s), the way hover-micro-motion.md section 2.4 bounds P's: the measured band less, in quadrature,
    - the fit's random noise (the checkerboard halves), both bounds
    - the parallax beyond that noise (top against bottom), the low bound only
    - the field pick, the low bound only, and only when the frames were not retimed
    - in a band from 4 Hz up (4-15 Hz, 6-14 Hz), the glitches: scaled by the steadiest quartile's h over all h (the
      low bound by the smallest such ratio over the fit's diagnostics, the high bound by the largest)."""
    q = [v[0] / a["h_rms"] for v in a.get("h_by", {}).values() if v[0] == v[0]] if a.get("h_rms") else []
    out = {}
    for kind in ("angle", "rate"):
        lo, hi = [], []
        for j, m in enumerate(a[kind]):
            n = a[f"noise_{kind}"][j]
            px = max(0.0, a[f"parallax_{kind}"][j] ** 2 - n * n)
            pk = 0.0 if retimed else a[f"pick_{kind}"][j] ** 2
            g_lo, g_hi = (min(min(q), 1.0), min(max(q), 1.0)) if (q and bands[j][0] >= 4) else (1.0, 1.0)
            hi.append(math.sqrt(max(0.0, (m * g_hi) ** 2 - n * n)))
            lo.append(math.sqrt(max(0.0, (m * g_lo) ** 2 - n * n - px - pk)))
        out[f"real_{kind}"] = list(zip(lo, hi))
    return out


def analyse(c, segments, timing=True):
    n_all = len(c["frame"])
    t = c["time_s"]
    fps = (n_all - 1) / (t[-1] - t[0])
    out = dict(fps=fps, segments={}, retimed=retime(c, fps) if timing else [])
    retimed = bool(out["retimed"]) and all(f[5] for f in out["retimed"])
    for name, first, last in segments:
        lo, hi = max(first - 1, 1), min(last, n_all)            # 0-based, [lo, hi); frame 1 has no turn
        ok = [c["conf_roll"][i] >= CONF and not c["near_loss"][i] and c["d_roll_deg"][i] == c["d_roll_deg"][i]
              for i in range(lo, hi)]
        spans = ws.runs(ok)
        longest = max((b - a for a, b in spans), default=0)
        nwin = 64 if longest >= 64 else 32 if longest >= 32 else 0
        idx = [lo + i for i, v in enumerate(ok) if v]
        seg = dict(frames=(first, last), seconds=(hi - lo) / fps, usable=len(idx), window=nwin, axes={})
        if not idx:
            out["segments"][name] = seg
            continue
        fit_rows = [i for i in idx if not c["dup"][i]]
        def med(k):
            v = sorted(c[k][i] for i in fit_rows if c[k][i] == c[k][i])
            return v[len(v) // 2] if v else NAN
        seg.update(inlier_frac=med("inlier_frac"), resid_px=med("resid_px"), row_wobble_px=med("row_wobble_px"),
                   zoom_per_s=med("zoom") * fps, n_fields=med("n_fields"))
        trip = [lo + i for i in range(1, hi - lo - 1) if ok[i - 1] and ok[i] and ok[i + 1]
                and not any(c["dup"][lo + j] for j in (i - 1, i, i + 1))]
        psd, turns, checker = {}, {}, {}
        for axis in AXES:
            d = [c[f"d_{axis}_deg"][lo + i] if v else NAN for i, v in enumerate(ok)]
            rates = [v * fps for v in d if v == v]
            mean = math.fsum(rates) / len(rates)
            sd = math.sqrt(math.fsum((r - mean) ** 2 for r in rates) / len(rates))
            a = dict(rate_mean=mean, rate_sd=sd, rate_p95=ws.percentile([abs(r - mean) for r in rates], 95))
            if nwin:
                def series(k, sign=1):
                    out_ = []
                    for i, v in enumerate(ok):
                        if not v:
                            out_.append(NAN)
                            continue
                        x1, x2 = c[f"d_{axis}_{k[0]}"][lo + i], c[f"d_{axis}_{k[1]}"][lo + i]
                        out_.append(0.5 * (x1 + sign * x2) if x1 == x1 and x2 == x2 else 0.0)
                    return out_
                ang, rate, pa, nw = spectra(d, spans, nwin, fps)
                checker[axis], turns[axis] = series(("a", "b"), -1), d
                na, nr, pn, _ = spectra(checker[axis], spans, nwin, fps)
                xa, xr, px, _ = spectra(series(("top", "bot"), -1), spans, nwin, fps)
                ka, kr = white_angle_bands(sd * PICK_S, nwin, fps)
                a.update(windows=nw, angle=ang, rate=rate, noise_angle=na, noise_rate=nr, parallax_angle=xa,
                         parallax_rate=xr, pick_angle=ka, pick_rate=kr,
                         angle_peak_hz=max(range(1, len(pa)), key=lambda i: pa[i]) * fps / nwin)
                psd[axis] = pa
                flat = [2 * (sd * PICK_S) ** 2] * (nwin // 2 + 1)
                nb = {k: narrow_rms(q, nwin, fps) for k, q in (("", pa), ("noise_", pn), ("parallax_", px), ("pick_", flat))}
                a["narrow"] = {f"{k}{kind}": [nb[k][j]] for k in nb for j, kind in enumerate(("angle", "rate"))}
            res = ws.residual(summed(d, spans), spans, fps)
            if sum(1 for v in res if v == v) >= 60:
                ev = ws.summarize_events(ws.events(res, fps))
                a["wobble"] = dict(std=ws.nanstd(res), kurtosis=ws.kurtosis([v for v in res if v == v]),
                                   acf_s=ws.acf_time(res, fps), events_per_min=ev["per_min"], events=ev["count"],
                                   dur_s=ev["dur_q"][1] if ev["dur_q"] else NAN,
                                   decay_s=ev["decay_q"][1] if ev["decay_q"] else NAN)
            dd = c[f"d_{axis}_deg"]
            h = [(dd[i] - dd[i + 1]) / 2 for i in trip]              # x[i] - (x[i-1] + x[i+1]) / 2 on the summed angle
            if len(h) >= 12 and any(h):
                hs = sorted(h, key=abs)
                top = hs[int(0.95 * len(hs)):]
                hrms = math.sqrt(math.fsum(v * v for v in h) / len(h))
                q = {k: quartiles([(second_diff(c[k], i), (dd[i] - dd[i + 1]) / 2) for i in trip])
                     for k in ("inlier_frac", "resid_px", "n_fields")}
                a.update(h_rms=hrms, h_kurtosis=ws.kurtosis(h), h_top5_share=math.fsum(v * v for v in top) / math.fsum(v * v for v in h),
                         h_by=q, glitch_floor=max(0.0, max(1 - (v[0] / hrms) ** 2 for v in q.values() if v[0] == v[0])) if hrms else NAN)
            if "angle" in a:
                a.update(real_bounds(a, retimed=retimed))
                a["narrow"].update(real_bounds({**a, **a["narrow"]}, retimed=retimed, bands=(NARROW,)))
            seg["axes"][axis] = a
        if "roll" in psd and "pitch" in psd:
            r, p = seg["axes"]["roll"]["narrow"]["angle"][0], seg["axes"]["pitch"]["narrow"]["angle"][0]
            seg["narrow"] = dict(narrow_peak(psd["roll"], psd["pitch"], nwin, fps), roll_over_pitch=r / p if p else NAN)
        if longest >= SCAN:
            win = twist_scan(turns, checker, spans, fps)
            ev = [[lo + e[0] + 1, lo + e[1] + SCAN] + e[2:] for e in twist_events(win)]
            seg["twist"] = dict(windows=len(win), peaks=sum(w["peaks"] for w in win), twists=sum(w["twist"] for w in win),
                                controls=sum(w["control"] for w in win), events=ev, per_min=60 * len(ev) / seg["seconds"],
                                roll_median=sorted(w["roll"] for w in win)[len(win) // 2],
                                noise_median=sorted(w["noise"] for w in win)[len(win) // 2])
        out["segments"][name] = seg
    return out


def report(o):
    print(f"fps {o['fps']:.3f}; bands {', '.join(f'{lo:g}-{hi:g}' for lo, hi in BANDS)} Hz")
    for a, b, q, phi, gain, used in o["retimed"]:
        print(f"  field steps f{a}-{b}: {q:.5f} fields/frame, phase {phi:.2f}, residual power x{gain:.2f}"
              f"{' (retimed)' if used else ' (kept)'}")
    for name, s in o["segments"].items():
        print(f"\n{name}: f{s['frames'][0]}-{s['frames'][1]}, {s['seconds']:.2f} s, {s['usable']} usable, window {s['window']}")
        if "inlier_frac" in s:
            print(f"  fit: inliers {s['inlier_frac']:.2f}, residual {s['resid_px']:.2f} px, row wobble {s['row_wobble_px']:.2f} px, "
                  f"fields {s['n_fields']:.0f}, forward/depth {s['zoom_per_s']:.3f} /s")
        for axis, a in s["axes"].items():
            print(f"  {axis}: rate mean {a['rate_mean']:+.2f}, sd {a['rate_sd']:.2f}, p95 {a['rate_p95']:.2f} deg/s")
            if "angle" in a:
                f3 = lambda v: " / ".join(f"{x:.4f}" for x in v)
                f2 = lambda v: " / ".join(f"{x:.2f}" for x in v)
                print(f"    angle RMS {f3(a['angle'])} deg; noise {f3(a['noise_angle'])}; parallax {f3(a['parallax_angle'])}; "
                      f"pick {f3(a['pick_angle'])}; peak {a['angle_peak_hz']:.2f} Hz")
                print(f"    rate RMS  {f2(a['rate'])} deg/s; noise {f2(a['noise_rate'])}; parallax {f2(a['parallax_rate'])}; "
                      f"pick {f2(a['pick_rate'])}")
            if "real_angle" in a:
                print("    real: angle " + " / ".join(f"{l:.4f}-{h:.4f}" for l, h in a["real_angle"]) + " deg; rate "
                      + " / ".join(f"{l:.2f}-{h:.2f}" for l, h in a["real_rate"]) + " deg/s")
            if "wobble" in a:
                w = a["wobble"]
                print(f"    wobble {w['std']:.3f} deg, kurtosis {w['kurtosis']:.2f}, 1/e {w['acf_s']:.2f} s; events {w['events']} "
                      f"({w['events_per_min']:.1f}/min), median {w['dur_s']:.2f} s long, decay {w['decay_s']:.2f} s")
            if "h_rms" in a:
                q = " ".join(f"{k} {v[3] / v[0]:.2f}" for k, v in a["h_by"].items() if v[0] == v[0] and v[0] > 0)
                print(f"    h {a['h_rms']:.4f} deg, kurtosis {a['h_kurtosis']:.2f}, top 5 % {a['h_top5_share']:.0%}; "
                      f"top/bottom quartile by fit change: {q}; glitch share >= {a['glitch_floor']:.0%}")
            if "narrow" in a:
                w = a["narrow"]
                (lo_, hi_), (rl, rh) = w["real_angle"][0], w["real_rate"][0]
                print(f"    {NARROW[0]:g}-{NARROW[1]:g} Hz: angle {w['angle'][0]:.4f} deg (noise {w['noise_angle'][0]:.4f}, "
                      f"parallax {w['parallax_angle'][0]:.4f}, pick {w['pick_angle'][0]:.4f}; real {lo_:.4f}-{hi_:.4f}); "
                      f"rate {w['rate'][0]:.2f} deg/s (real {rl:.2f}-{rh:.2f})")
        if "narrow" in s:
            w = s["narrow"]
            print(f"  {NARROW[0]:g}-{NARROW[1]:g} Hz roll peak {w['hz']:.2f} Hz{'' if w['inside'] else ' (at the band edge)'}, "
                  f"width {w['width_hz']:.2f} Hz (a line reads "
                  f"{w['line_width_hz']:.2f}), x{w['over_median']:.1f} the band's median; roll/pitch {w['roll_over_pitch']:.2f} "
                  f"(at the peak {w['roll_over_pitch_at_peak']:.2f}); the recorder's field-step line sits at {o['fps'] / 3:.2f} Hz")
        if "twist" in s:
            t = s["twist"]
            print(f"  twist scan ({SCAN} frames every {HOP}): {t['peaks']} of {t['windows']} windows peak at "
                  f"{TWIST[0]:g}-{TWIST[1]:g} Hz above twice their {LEVEL[0]:g}-{LEVEL[1]:g} Hz level, {t['twists']} twists "
                  f"(pitch-led, the control: {t['controls']}); "
                  f"roll {NARROW[0]:g}-{NARROW[1]:g} Hz median {t['roll_median']:.4f} deg, noise {t['noise_median']:.4f}; "
                  f"{len(t['events'])} events ({t['per_min']:.1f}/min)")
            for a_, b_, n_, r_, hz_ in t["events"]:
                print(f"    f{a_}-{b_}: {n_} windows, roll up to {r_:.4f} deg, peak {hz_:.2f} Hz")


def report_sim(cells):
    print(f"flightbench --wobble, in the same terms ({NARROW[0]:g}-{NARROW[1]:g} Hz; the seeds' median, 5-95 %):")
    for c in cells:
        r, p, rr, sh = c["roll"], c["pitch"], c["roll_rate"], c["seed_hz"]
        print(f"  {c['section']}, {c['cell']}: roll {r[2]:.4f} deg ({r[1]:.4f}-{r[3]:.4f}), pitch {p[2]:.4f}, "
              f"roll/pitch {c['roll_over_pitch']:.2f}; roll rate {rr[2]:.2f} deg/s; the mean spectrum's peak {c['hz']:.1f} Hz, "
              f"its 8.5-11 Hz peak x{c['band_peak'] / c['level']:.1f} its 4-6 Hz level ({'peaks' if c['peaks'] else 'no peak'}); "
              f"the seeds' peaks {sh[1]:.1f}-{sh[3]:.1f} Hz, at 8.5-11 Hz on {c['in_band']} of {c['seeds']}")


def main(argv=None):
    p = argparse.ArgumentParser(prog="motion_bands.py", description=__doc__.split("\n")[0])
    src = p.add_mutually_exclusive_group()
    src.add_argument("--letter", type=letter, help="read reference/_frames/<letter>/motion.csv")
    src.add_argument("--csv", help="a track_motion.py log")
    p.add_argument("--segment", type=parse_segment, action="append", help="NAME=FIRST-LAST (frames)")
    p.add_argument("--no-retime", action="store_true", help="keep the frames' uniform clock (no field-step fit)")
    p.add_argument("--json", help="also write the numbers here (inside reference/_frames/ when --letter is used)")
    p.add_argument("--sim", help="flightbench --wobble's printed output, read in the same terms (alone or with a clip)")
    p.add_argument("--root", default=str(REPO_ROOT), help="repo root holding reference/ (default: this checkout)")
    args = p.parse_args(argv)
    if not (args.letter or args.csv or args.sim):
        p.error("one of --letter, --csv or --sim is required")
    if (args.letter or args.csv) and not args.segment:
        p.error("--segment is required with --letter or --csv")
    if args.sim:
        report_sim(read_wobble(Path(args.sim).read_text(encoding="utf-8", errors="replace")))
        if not (args.letter or args.csv):
            return 0
    try:
        path = Path(args.csv) if args.csv else frames_dir(args.root) / args.letter / "motion.csv"
        if not path.is_file():
            raise RefError("no motion log: run track_motion.py first")
        o = analyse(load(path), args.segment, timing=not args.no_retime)
        if args.json:
            js = frames_path(args.root, args.json, "--json") if args.letter else Path(args.json)
            js.write_text(json.dumps(o, indent=1) + "\n", encoding="utf-8")
    except RefError as e:
        print(f"motion_bands: error: {e}", file=sys.stderr)
        return 2
    report(o)
    return 0


if __name__ == "__main__":
    sys.exit(main())
