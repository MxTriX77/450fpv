"""Hand numbers for w23-storm-and-rain design.md 2 (task 1.2): the Severe thunderstorm's wind. The storm's spells
(bursts, half-strength spells, lulls) from the pilot's bounds and the published records, each level's derived holds, and
a small Monte Carlo of the spell chain (StormWind.History's law, Python's own random numbers: the statistics, not the
flight's bits). Run: python tools/flightbench/handcalc/storm_wind.py (prints every number design 2 quotes).
Labels: pilot, published, derived, assumed."""
import math
import random

# The pilot's bounds (D-146): the mean 3 m/s over the chosen wind's, the gusts up to 7 m/s over it.
MEAN_RISE, GUST_RISE = 3.0, 7.0
# A burst's strength over the chosen wind's, uniform in BURST_RISE_LEAST..GUST_RISE (assumed: a storm's surges differ).
BURST_RISE_LEAST = 5.0
# The pilot's "N/2" and "no wind", as shares of the top (the chosen strength + GUST_RISE): the spreads assumed.
HALF_LO, HALF_HI, LULL_MOST = 0.4, 0.6, 0.15
# After a rest (a lull or a half-strength spell) a burst follows with this chance, else the other rest (assumed).
BURST_AFTER_REST = 2.0 / 3.0
# A burst and the rests after it, ramps in, s (assumed: between four surges in 15 min, Skinner et al. 2014, 225 s,
# and a gust front's two convergence maxima 11 min apart, Karan and Knupp, 660 s).
CYCLE = 480.0
# A ramp between two spells, s, log-uniform (published range: Lombardo et al. 2014, ramp-ups of 10-200 s).
RAMP_LO, RAMP_HI = 10.0, 200.0
# A hold is its mean times HOLD_LEAST + (1 - HOLD_LEAST) e, e exponential of mean 1, at most HOLD_MOST (assumed: cov 0.6).
HOLD_LEAST, HOLD_MOST = 0.4, 4.0
# A burst's bearing off the flight's direction history, degrees, uniform either way (assumed, see the turns below).
TURN_MOST = 45.0

# The levels' strengths at the reference height, m/s (WindPreset: centres and the band's ends).
LEVELS = (("Calm", 1.425), ("Windy", 4.75), ("Severe", 9.5), ("Calm, least", 1.06875), ("Severe, most", 11.875))
# Solari et al. 2015 (published, read): thunderstorm records' ratios, means (cov).
G_PEAK, G10, G60 = 1.20, 1.89, 2.58


def derived(u):
    """A flight's storm from its chosen strength u: the top, the mean, the bursts' share and the mean holds."""
    top, mean = u + GUST_RISE, u + MEAN_RISE
    burst = u + 0.5 * (BURST_RISE_LEAST + GUST_RISE)
    rest = top * 0.5 * (0.5 * (HALF_LO + HALF_HI) + 0.5 * LULL_MOST)
    k = (mean - rest) / (burst - mean)          # a burst's effective time over its rests'
    share = k / (1 + k)
    ramp = (RAMP_HI - RAMP_LO) / math.log(RAMP_HI / RAMP_LO)
    rests = 1 / BURST_AFTER_REST                 # rests a burst
    burst_hold = share * CYCLE - ramp
    rest_hold = (1 - share) * CYCLE / rests - ramp
    return top, mean, burst, rest, share, ramp, burst_hold, rest_hold


def hold(mean, rng):
    e = min(-math.log(1 - rng.random()), (HOLD_MOST - HOLD_LEAST) / (1 - HOLD_LEAST))
    return mean * (HOLD_LEAST + (1 - HOLD_LEAST) * e)


def history(u, seconds, rng):
    """The storm's speed and turn at each second (StormWind.History's law)."""
    top, _, _, _, _, _, burst_hold, rest_hold = derived(u)
    t = -10 * CYCLE
    kind = "burst"
    level = u + BURST_RISE_LEAST + (GUST_RISE - BURST_RISE_LEAST) * rng.random()
    turn = TURN_MOST * (2 * rng.random() - 1)
    hold_end = t + hold(burst_hold, rng)
    from_level, from_turn, ramp_start, ramp = level, turn, t, 0.0
    spells = []                                  # (kind, ramp start, ramp, hold end, level, turn)
    speed, turns = [], []
    for now in range(seconds + 1):
        while now >= hold_end:
            x = rng.random()
            if kind == "burst":
                kind = "lull" if x < 0.5 else "half"
            else:
                kind = "burst" if x < BURST_AFTER_REST else ("half" if kind == "lull" else "lull")
            from_level, from_turn, ramp_start = level, turn, hold_end
            ramp = RAMP_LO * math.exp(rng.random() * math.log(RAMP_HI / RAMP_LO))
            if kind == "burst":
                level = u + BURST_RISE_LEAST + (GUST_RISE - BURST_RISE_LEAST) * rng.random()
                turn = TURN_MOST * (2 * rng.random() - 1)
            elif kind == "half":
                level = top * (HALF_LO + (HALF_HI - HALF_LO) * rng.random())
            else:
                level = top * LULL_MOST * rng.random()
            hold_end = ramp_start + ramp + hold(burst_hold if kind == "burst" else rest_hold, rng)
            spells.append((kind, ramp_start, ramp, hold_end, level, turn))
        x = (now - ramp_start) / ramp if ramp > 0 else 1.0
        if x >= 1:
            speed.append(level)
            turns.append(turn)
        else:
            s = 0.5 * (1 - math.cos(math.pi * x))
            speed.append(from_level + (level - from_level) * s)
            turns.append(from_turn + (turn - from_turn) * s)
    return speed, turns, [s for s in spells if s[3] > 0]


def main():
    ramp = (RAMP_HI - RAMP_LO) / math.log(RAMP_HI / RAMP_LO)
    print(f"a ramp's mean {ramp:.2f} s, median {math.sqrt(RAMP_LO * RAMP_HI):.1f} s (log-uniform {RAMP_LO:.0f}-{RAMP_HI:.0f} s)")
    cap = (HOLD_MOST - HOLD_LEAST) / (1 - HOLD_LEAST)
    print(f"a hold's mean over its nominal {HOLD_LEAST + (1 - HOLD_LEAST) * (1 - math.exp(-cap)):.4f}, cov {1 - HOLD_LEAST:.2f}")
    print("the turn between two bursts (the difference of two uniform +-45): median "
          f"{90 * (1 - math.sqrt(0.5)):.1f} deg, within 10-60 deg {(80 / 90) ** 2 - (30 / 90) ** 2:.3f}, under 10 deg "
          f"{1 - (80 / 90) ** 2:.3f}, over 60 deg {(30 / 90) ** 2:.3f}, all within 90 deg")
    print()
    print("the records against the bounds (Solari et al. 2015: the largest 30 s mean over the 10 min mean "
          f"G10/G = {G10 / G_PEAK:.3f}, over the hour's G60/G = {G60 / G_PEAK:.3f}; G10 {G10} cov 0.21):")
    for name, u in LEVELS:
        top, mean, burst, rest, share, _, burst_hold, rest_hold = derived(u)
        print(f"  {name:13s} U {u:6.3f}: mean {mean:6.3f}, top {top:6.3f} (top/mean {top / mean:.3f}; the records' "
              f"{G10 / G_PEAK * mean:6.2f} = U + {G10 / G_PEAK * mean - u:5.2f}); mean burst {burst:6.3f}, mean rest {rest:5.3f}; "
              f"bursts' share {share:.3f}; holds: burst {burst_hold:6.1f} s, rest {rest_hold:6.1f} s; "
              f"G10 by the field's G {G_PEAK}: {G_PEAK * top / mean:.2f}")
    print()
    print("Monte Carlo, 200 flights x 7200 s a level (the statistics of StormWind.History's law):")
    for name, u in LEVELS[:3]:
        top, mean, *_ = derived(u)
        rng = random.Random(450)
        total = n = over = 0.0
        ten = []
        kinds = {"burst": [], "half": [], "lull": []}
        changes = []
        time_in = {"burst": 0.0, "half": 0.0, "lull": 0.0}
        for _ in range(200):
            speed, turns, spells = history(u, 7200, rng)
            total += sum(speed)
            n += len(speed)
            over = max(over, max(speed))
            for a in range(0, 7200, 600):
                window = speed[a:a + 600]
                ten.append(max(window) / (sum(window) / len(window)))
            last_turn = None
            for kind, ramp_start, ramp_s, hold_end, _, turn in spells:
                h = hold_end - ramp_start - ramp_s
                kinds[kind].append(h)
                time_in[kind] += h
                if kind == "burst":
                    if last_turn is not None:
                        changes.append(abs(turn - last_turn))
                    last_turn = turn
        ten.sort()
        changes.sort()
        held = sum(time_in.values())
        line = ", ".join(f"{k} {len(v) / 200 / 2:.1f}/h of {sum(v) / len(v):.0f} s (least {min(v):.0f})" for k, v in kinds.items())
        print(f"  {name:6s} U {u:5.3f}: mean {total / n:6.3f} (the bound {mean:6.3f}), largest {over:6.3f} (the bound {top:6.3f}); "
              f"the 10 min windows' largest over their mean: median {ten[len(ten) // 2]:.2f}, p10 {ten[len(ten) // 10]:.2f}, "
              f"p90 {ten[9 * len(ten) // 10]:.2f}")
        print(f"         spells: {line}; held time burst {time_in['burst'] / held:.2f}, half {time_in['half'] / held:.2f}, "
              f"lull {time_in['lull'] / held:.2f}; burst-to-burst turn median {changes[len(changes) // 2]:.0f} deg, "
              f"p90 {changes[9 * len(changes) // 10]:.0f} deg")


if __name__ == "__main__":
    main()
