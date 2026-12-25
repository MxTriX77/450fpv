"""Hand numbers for w27-pilot-flight 1.9g: a blade struck near its tip by a small hard body, and where it breaks
(docs/reviews/w27-root.md).

It prints every number the note states, from drone.json's blade sheet as it is and w27_strikes.py's laws (the reach, the
rate, the stone's contact):

  1. the blade as a load in the disc meets it: the sections' strengths about their own axes under a moment about the shaft
     (the twist), its modes and its spring at the rotor's speeds, the load the turning blade already carries;
  2. the limits the bounds rest on, flown on a uniform beam: a held jump of speed (Boussinesq), a struck end, a body of
     finite mass;
  3. the stones' builder's case by this beam (flat, the rest of the rotor rigid with the root), beside their numbers;
  4. the blade as built (pitched, on its hub, turning): each body, speed and hit, two contacts;
  5. the root in time after a tip strike;
  6. the law against the beam;
  7. the beam flown on after the hit breaks;
  8. where each body breaks a blade by the law, by speed; 9. the pilot's cases; 10. the literals of 1.9g's tests.

The beam is a finite-element one (two-node Timoshenko elements, a station each, bending about both section axes joined by
the pitch, the hub a turning inertia with the other two blades on it, Newmark's average acceleration): a second method on the
same sheet, not the lumped explicit beam of w27_strikes.py nor the stones' builder's. It flies nothing and is no part of
the sim. Labels: published (P), measured (M), derived (D), assumed (A).

    python tools/flightbench/handcalc/w27_root.py [--beam]     # --beam adds sections 3 to 7 (about a minute on six cores)
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import w27_strikes as S          # noqa: E402  the sheet's sections, the reach, the rate, the stone's contact

N, DX, R = S.N, S.DX, S.RADIUS
XS, CHORD, THICK = S.XS, S.CHORD, S.THICK
E, RHO, SIGMA_F, SIGMA_C = S.E, S.RHO, S.SIGMA_F, S.SIGMA_C
THETA = S.BL["section_angle_rad"]
RPM = S.RPM
G_SHEAR = E / (2 * (1 + S.POISSON))
KAPPA = 5.0 / 6.0                       # P: a solid section's shear coefficient (Timoshenko's rectangle; Cowper 1966 gives 0.85 at nu 0.3)
R0 = (XS[0] - S.SPAN / 2) * R           # the root, 0.1 R
NODE_R = [R0 + DX * j for j in range(N + 1)]
HUB = S.BL["hub_diameter_m"], S.BL["hub_thickness_m"], S.BL["hub_bore_m"]
HUB_MASS = next(p for p in S.SPEC["parts"] if p["name"] == "prop_rr")["mass_kg"]["value"] - S.BLADES * sum(S.MASS)
J_HUB = 0.5 * HUB_MASS * ((HUB[0] / 2) ** 2 + (HUB[2] / 2) ** 2)
J_BLADE = sum(S.MASS[k] * (XS[k] * R) ** 2 for k in range(N))
J_BELL = S.J_ROTOR - S.BLADES * J_BLADE - J_HUB          # what drone.json's rotor holds beyond the sheet's blades and hub
RHO_A = [RHO * S.AREA[k] for k in range(N)]
JUMP_E = [math.sqrt(S.EI_EDGE[k] * RHO_A[k]) for k in range(N)]   # a velocity jump's moment a m/s, N·m·s/m
SPEEDS = [(1094, "the idle"), (3070, "milling at 0.3 m/s"), (5315, "milling at 0.1 m/s"), (7768, "the hover"), (11912, "full throttle")]


def stone_mass(w):
    return S.PARTICLE * math.pi * w ** 3 / 6


# --- the beam -----------------------------------------------------------------------------------------------------------

class Beam:
    """The rotor in its own turning frame: the struck blade as N two-node Timoshenko elements (a station each, its section
    constant), each node v (in the disc, against the rotation), bz (its slope), w (along the shaft, to the thrust's side) and
    by; a section bends about its own two axes, turned by its pitch. hub None: clamped at 0.1 R. Else the root turns with the
    hub, an inertia hub (kg·m²) about the shaft; pair: the two other blades as one beam of twice the section on the same hub.
    omega: the tension's string stiffness and the in-plane softening. flat: every pitch 0 (the builder's beam).
    uniform: station k's section at every station (the limits' check). shear False: an Euler beam (no shear give, no rotary
    inertia). tip: the struck blade ends at that node (a blade cut there); the other two stay whole."""

    def __init__(self, omega=0.0, hub=None, pair=False, flat=False, uniform=None, shear=True, tip=N):
        self.n_el = tip
        self.hub = hub
        self.made = dict(omega=omega, hub=hub, pair=pair, flat=flat, uniform=uniform, shear=shear)
        self.pair = pair and hub is not None
        ks = [uniform if uniform is not None else k for k in range(N)]
        th = [0.0 if flat else THETA[k] for k in ks]
        self.cs = [(math.cos(t), math.sin(t)) for t in th]
        self.ei = [(S.EI_EDGE[k], S.EI_FLAT[k]) for k in ks]
        self.ka = [KAPPA * G_SHEAR * S.AREA[k] * (1.0 if shear else 1e4) for k in ks]
        self.ra = [RHO_A[k] for k in ks]
        self.ks = ks
        spans = (tip, N)                           # the struck blade's elements, the other blades'
        self.spans = spans
        self.hub_at = 4 * tip if hub is not None else -1
        self.n = 4 * tip + (0 if hub is None else 1 + (4 * N if self.pair else 0))
        n = self.n
        K = [[0.0] * n for _ in range(n)]
        M = [[0.0] * n for _ in range(n)]

        def dofs(blade, j):
            """Node j's four freedoms as (index, factor) or None."""
            if j == 0:
                if hub is None:
                    return [None, None, None, None]
                return [(self.hub_at, R0), (self.hub_at, 1.0), None, None]
            if blade == 0:
                base = (tip - j) * 4
            else:
                base = self.hub_at + 1 + (j - 1) * 4
            return [(base + d, 1.0) for d in range(4)]

        self.dofs = dofs
        L = DX
        for blade in range(2 if self.pair else 1):
            scale = 1.0 if blade == 0 else float(S.BLADES - 1)
            span = spans[blade]
            node_m = [0.0] * (span + 1)
            for k in range(span):
                node_m[k] += 0.5 * self.ra[k] * DX
                node_m[k + 1] += 0.5 * self.ra[k] * DX
            tension = [omega * omega * sum(node_m[j] * NODE_R[j] for j in range(k + 1, span + 1)) for k in range(span)]
            hub_tension = omega * omega * sum(node_m[j] * NODE_R[j] for j in range(span + 1))
            if blade == 0:
                self.node_m = node_m
            for k in range(span):
                c, s = self.cs[k]
                ee, ef = self.ei[k]
                dzz, dyy, dzy = ee * c * c + ef * s * s, ee * s * s + ef * c * c, (ef - ee) * s * c
                bz = [0, -1 / L, 0, 0, 0, 1 / L, 0, 0]           # the curvature about the shaft's axis, and across it
                by = [0, 0, 0, -1 / L, 0, 0, 0, 1 / L]
                ke = [[0.0] * 8 for _ in range(8)]
                for i in range(8):
                    for j in range(8):
                        ke[i][j] += L * (dzz * bz[i] * bz[j] + dzy * (bz[i] * by[j] + by[i] * bz[j]) + dyy * by[i] * by[j])
                gz = [-1 / L, -0.5, 0, 0, 1 / L, -0.5, 0, 0]
                gy = [0, 0, -1 / L, -0.5, 0, 0, 1 / L, -0.5]
                tz = [-1 / L, 0, 0, 0, 1 / L, 0, 0, 0]
                ty = [0, 0, -1 / L, 0, 0, 0, 1 / L, 0]
                for i in range(8):
                    for j in range(8):
                        ke[i][j] += self.ka[k] * L * (gz[i] * gz[j] + gy[i] * gy[j]) + tension[k] * L * (tz[i] * tz[j] + ty[i] * ty[j])
                # lumped mass: translation, and the section's rotary inertia about its own axes turned by the pitch
                me = [[0.0] * 8 for _ in range(8)]
                half = 0.5 * self.ra[k] * L
                ri = 0.5 * L * RHO / E * (1.0 if shear else 0.0)
                for a0 in (0, 4):
                    me[a0][a0] += half
                    me[a0 + 2][a0 + 2] += half
                    me[a0 + 1][a0 + 1] += ri * dzz
                    me[a0 + 3][a0 + 3] += ri * dyy
                    me[a0 + 1][a0 + 3] += ri * dzy
                    me[a0 + 3][a0 + 1] += ri * dzy
                    ke[a0][a0] -= omega * omega * half          # the in-plane softening: the centrifugal pull is radial, not parallel
                map8 = dofs(blade, k) + dofs(blade, k + 1)
                for i in range(8):
                    if map8[i] is None:
                        continue
                    gi, fi = map8[i]
                    for j in range(8):
                        if map8[j] is None:
                            continue
                        gj, fj = map8[j]
                        K[gi][gj] += scale * fi * fj * ke[i][j]
                        M[gi][gj] += scale * fi * fj * me[i][j]
            if hub is not None:
                K[self.hub_at][self.hub_at] += scale * hub_tension * R0   # the tension's string from the shaft to the root
        if hub is not None:
            M[self.hub_at][self.hub_at] += hub
        self.K, self.M = K, M
        self.hb = 8 if hub is None else 9
        self.mrows = [[(j, M[i][j]) for j in range(max(0, i - 3), min(n, i + 4)) if M[i][j] != 0.0] for i in range(n)]

    # banded Cholesky of a symmetric positive matrix (lower rows of at most hb + 1 entries)
    def factor(self, A):
        n, hb = self.n, self.hb
        Lr = []
        for i in range(n):
            lo = max(0, i - hb)
            row = [0.0] * (i - lo + 1)
            for j in range(lo, i + 1):
                s = A[i][j]
                rj = Lr[j] if j < i else row
                loj = max(0, j - hb)
                for p in range(max(lo, loj), j):
                    s -= row[p - lo] * rj[p - loj]
                if j < i:
                    row[j - lo] = s / rj[j - loj]
                else:
                    if not s > 0:
                        raise ArithmeticError("not positive")
                    row[j - lo] = math.sqrt(s)
            Lr.append(row)
        return Lr

    def solve(self, Lr, b):
        n, hb = self.n, self.hb
        y = [0.0] * n
        for i in range(n):
            lo = max(0, i - hb)
            row = Lr[i]
            s = b[i]
            for p in range(lo, i):
                s -= row[p - lo] * y[p]
            y[i] = s / row[i - lo]
        for i in range(n - 1, -1, -1):
            lo = max(0, i - hb)
            row = Lr[i]
            yi = y[i] / row[i - lo]
            y[i] = yi
            for p in range(lo, i):
                y[p] -= row[p - lo] * yi
        return y

    def mul_m(self, x):
        return [sum(v * x[j] for j, v in row) for row in self.mrows]

    def index(self, node, d=0):
        return self.dofs(0, node)[d][0]

    def moments(self, x):
        """Each element's bending moments about its section's own axes: (edgewise, flatwise), N·m."""
        out = []
        L = DX
        prev = self._node(x, 0)
        for k in range(self.n_el):
            nxt = self._node(x, k + 1)
            kz, ky = (nxt[1] - prev[1]) / L, (nxt[3] - prev[3]) / L
            c, s = self.cs[k]
            out.append((self.ei[k][0] * (kz * c - ky * s), self.ei[k][1] * (kz * s + ky * c)))
            prev = nxt
        return out

    def _node(self, x, j):
        return [0.0 if d is None else d[1] * x[d[0]] for d in self.dofs(0, j)]

    def static(self, node, d=0):
        """The displacement under a unit force on node's freedom d (clamped only)."""
        Lr = self.factor(self.K)
        b = [0.0] * self.n
        b[self.index(node, d)] = 1.0
        return self.solve(Lr, b)

    def modes(self, count=3, sweeps=60):
        """The first frequencies, Hz (inverse iteration with deflation; clamped only)."""
        Lr = self.factor(self.K)
        found, out = [], []
        for m in range(count):
            x = [math.sin(1.0 + 0.37 * i * (m + 1)) for i in range(self.n)]
            lam = 0.0
            for _ in range(sweeps):
                for v, mv in found:
                    dot = sum(a * b for a, b in zip(x, mv))
                    x = [a - dot * b for a, b in zip(x, v)]
                mx = self.mul_m(x)
                y = self.solve(Lr, mx)
                my = self.mul_m(y)
                norm = math.sqrt(sum(a * b for a, b in zip(y, my)))
                x = [a / norm for a in y]
                kx = [sum(self.K[i][j] * x[j] for j in range(max(0, i - self.hb), min(self.n, i + self.hb + 1))) for i in range(self.n)]
                lam = sum(a * b for a, b in zip(x, kx))
            found.append((x, self.mul_m(x)))
            out.append(math.sqrt(lam) / (2 * math.pi))
        return out, [f[0] for f in found]


class Strike:
    """A body met at node by the leading edge at u m/s in the disc, flown by Newmark's average acceleration at dt for seconds
    (dt0 until t0 first, for the wave).

    m: the body's mass, kg (None: it does not move). w: its diameter (the contact's spring E·w, the line's). cap: the edge's
    crush force, N (None: never crushed). mu: None, the line's contact, a force in the disc only, the edge free along the
    shaft; else Coulomb's friction between the edge and the body. ride: the body is a sphere, free to roll (its surface
    under a pull across it is 2m/7), and the edge rides off it once it has moved w/2 across its centre; False: a flat face.
    jump: the node's speed is held at u, bonded (the limits' check). cut: a station that passes its strength breaks, the
    blade ends there and the body is gone; the beam flies on (cuts: each break's station and time).

    Each element's shares of its static strength about its own two axes are read from the shear wave's crossing of its own
    chord on (before that it is not yet a beam's section, w27-strikes 1.2): the peaks, their times, the largest share of the
    rate's strength phi(t), and the first time it passes 1."""

    def __init__(self, beam, node, m, u, w, cap, dt, seconds, dt0=None, t0=0.0, mu=None, ride=False, jump=False, trace=None, cut=False):
        self.beam, self.node = beam, node
        n = beam.n
        x, v, a = [0.0] * n, [0.0] * n, [0.0] * n
        av, aw = beam.index(node, 0), beam.index(node, 2)
        kc = E * w
        inv_m = 1.0 / m if m else 0.0
        inv_t = (3.5 * inv_m if ride else 0.0)          # the body's surface under a pull across it: 1/m + r²/I, a sphere's
        xs, vs, as_ = 0.0, u, 0.0                      # the body along the blade's motion
        zc, vzc, azc = 0.0, 0.0, 0.0                   # its centre along the shaft
        zs, vzs, azs = 0.0, 0.0, 0.0                   # its surface at the contact, along the shaft
        dent, slip = 0.0, 0.0
        off = False
        ne = beam.n_el
        self.peak_e, self.peak_f = [0.0] * ne, [0.0] * ne
        self.t_e, self.t_f = [0.0] * ne, [0.0] * ne
        self.first = [None] * ne
        self.rated, self.rated_t = [0.0] * ne, [0.0] * ne
        self.rated_sum = [0.0] * ne                    # the two shares added (a corner), over the rate's strength
        self.force_peak, self.force_t, self.impulse, self.contact_end = 0.0, 0.0, 0.0, 0.0
        self.off_time, self.slid = None, False
        self.trace = []
        self.own = [CHORD[k] / S.C_SHEAR for k in beam.ks]
        t = 0.0
        phases = [(dt0, t0)] if dt0 else []
        phases.append((dt, seconds))
        ke_m = [S.M_EDGE[k] for k in beam.ks]
        kf_m = [S.M_FLAT[k] for k in beam.ks]
        next_trace = 0
        self.cuts = []                                 # with cut: (station, time) of each break, the blade cut there
        done = ne
        for h, until in phases:
            fresh = True
            while t < until - 0.5 * h:
                if fresh:
                    fresh = False
                    A = [[beam.K[i][j] + 4.0 / (h * h) * beam.M[i][j] for j in range(n)] for i in range(n)]
                    Lr = beam.factor(A)
                    q = 0.25 * h * h
                    if not off:
                        e = [0.0] * n
                        e[av] = 1.0
                        gv = beam.solve(Lr, e)
                        e[av], e[aw] = 0.0, 1.0
                        gw = beam.solve(Lr, e)
                        cnn, cnt, ctt = gv[av] + q * inv_m, gv[aw], gw[aw] + q * inv_t
                    else:
                        gv = gw = [0.0] * n
                rhs = beam.mul_m([4.0 / (h * h) * x[i] + 4.0 / h * v[i] + a[i] for i in range(n)])
                x0 = beam.solve(Lr, rhs)
                fn = ft = 0.0
                if jump:
                    fn = (u * (t + h) - x0[av]) / gv[av]
                elif not off:
                    xs0 = xs + h * vs + q * as_ if m else u * (t + h)
                    d0 = xs0 - x0[av] - dent
                    if mu is None:
                        fn = kc * d0 / (1 + kc * cnn)
                        if fn < 0:
                            fn = 0.0
                        elif cap is not None and fn > cap:
                            fn = cap
                            dent += d0 - cap * cnn - cap / kc
                    else:
                        zs0 = zs + h * vzs + q * azs
                        g0 = x0[aw] - zs0 - slip             # the edge past the body's surface, before this step's forces
                        a11, a12, a21, a22 = 1 + kc * cnn, kc * cnt, kc * cnt, 1 + kc * ctt
                        det = a11 * a22 - a12 * a21
                        fn = (kc * d0 * a22 + a12 * kc * g0) / det
                        ft = (-a11 * kc * g0 - a21 * kc * d0) / det
                        if fn <= 0:
                            fn = ft = 0.0
                            slip += g0
                        else:
                            if cap is not None and fn > cap:
                                fn = cap
                                ft = (-kc * g0 - a21 * fn) / a22
                            if abs(ft) > mu * fn:
                                sgn = 1.0 if ft > 0 else -1.0
                                fn = kc * d0 / (a11 + a12 * sgn * mu)
                                if cap is not None and fn > cap:
                                    fn = cap
                                if fn < 0:
                                    fn = 0.0
                                ft = sgn * mu * fn
                                self.slid = True
                                slip += g0 + cnt * fn + ctt * ft + ft / kc
                            if cap is not None and fn >= cap:
                                dent += d0 - cnn * fn - cnt * ft - fn / kc
                xn = [x0[i] + fn * gv[i] + ft * gw[i] for i in range(n)]
                an = [4.0 / (h * h) * (xn[i] - x[i]) - 4.0 / h * v[i] - a[i] for i in range(n)]
                v = [v[i] + 0.5 * h * (a[i] + an[i]) for i in range(n)]
                x, a = xn, an
                if not jump:
                    an_s = -fn * inv_m
                    xs += h * vs + q * (as_ + an_s)
                    vs += 0.5 * h * (as_ + an_s)
                    as_ = an_s
                    an_c, an_z = -ft * inv_m if ride else 0.0, -ft * inv_t
                    zc += h * vzc + q * (azc + an_c)
                    vzc += 0.5 * h * (azc + an_c)
                    azc = an_c
                    zs += h * vzs + q * (azs + an_z)
                    vzs += 0.5 * h * (azs + an_z)
                    azs = an_z
                    if ride and not off and abs(x[aw] - zc) >= 0.5 * w:
                        off, self.off_time = True, t + h
                t += h
                self.impulse += fn * h
                if fn > 0:
                    self.contact_end = t
                if fn > self.force_peak:
                    self.force_peak, self.force_t = fn, t
                phi = S.rate(t)
                mom = beam.moments(x)
                for k in range(ne):
                    if t < self.own[k]:
                        continue
                    se, sf = abs(mom[k][0]) / ke_m[k], abs(mom[k][1]) / kf_m[k]
                    if se > self.peak_e[k]:
                        self.peak_e[k], self.t_e[k] = se, t
                    if sf > self.peak_f[k]:
                        self.peak_f[k], self.t_f[k] = sf, t
                    big = max(se, sf) / phi
                    if big > self.rated[k]:
                        self.rated[k], self.rated_t[k] = big, t
                    if (se + sf) / phi > self.rated_sum[k]:
                        self.rated_sum[k] = (se + sf) / phi
                    if self.first[k] is None and big > 1:
                        self.first[k] = (t, big)
                if cut and done > 0:
                    nxt = None
                    for k in self.beam_stations():
                        if k < done and self.first[k] is not None and (nxt is None or self.first[k][0] < self.first[nxt][0]):
                            nxt = k
                    if nxt is not None:
                        # the blade breaks at station nxt: what is beyond it is gone, and the body with it
                        self.cuts.append((nxt, t))
                        done = nxt
                        if nxt > 0:
                            nb = Beam(tip=nxt, **beam.made)
                            xn2, vn2, an2 = [0.0] * nb.n, [0.0] * nb.n, [0.0] * nb.n
                            for blade in range(2 if beam.pair else 1):
                                for j in range(1, nb.spans[blade] + 1):
                                    for d_old, d_new in zip(beam.dofs(blade, j), nb.dofs(blade, j)):
                                        xn2[d_new[0]], vn2[d_new[0]], an2[d_new[0]] = x[d_old[0]], v[d_old[0]], a[d_old[0]]
                            if beam.hub_at >= 0:
                                xn2[nb.hub_at], vn2[nb.hub_at], an2[nb.hub_at] = x[beam.hub_at], v[beam.hub_at], a[beam.hub_at]
                            beam, x, v, a, n = nb, xn2, vn2, an2, nb.n
                            self.beam = nb
                            ne = nb.n_el
                        off, fresh = True, True
                        av = aw = None
                if trace is not None and next_trace < len(trace) and t >= trace[next_trace] - 0.5 * h:
                    hub = x[beam.hub_at] if beam.hub_at >= 0 else 0.0
                    self.trace.append((t, fn, ft, mom, hub, x[av] - hub * NODE_R[node] if av is not None else 0.0, x[aw] if av is not None else 0.0, vs, zc))
                    next_trace += 1
        self.dent = dent
        self.body_speed = vs
        self.x = x

    def beam_stations(self):
        """The stations a section's half chord or more inboard of the hit: a beam's sections."""
        r = NODE_R[self.node]
        return [k for k in range(self.node) if r - XS[k] * R >= 0.5 * CHORD[self.beam.ks[k]]]

    def near(self, within=0.030):
        """The most loaded station within `within` m inboard of the hit: (station, share of the rate's strength, time)."""
        r = NODE_R[self.node]
        ks = [k for k in self.beam_stations() if r - XS[k] * R <= within]
        k = max(ks, key=lambda j: self.rated[j])
        return k, self.rated[k], self.rated_t[k]

    def breaks(self):
        """The first station inboard of the hit to pass the rate's strength: (station, time) or None."""
        best = None
        for k in self.beam_stations():
            f = self.first[k]
            if f is not None and (best is None or f[0] < best[1]):
                best = (k, f[0])
        return best


# --- the law (what 1.9g builds: square roots and the four operations on the stations' constants) -----------------------------

COS = [math.cos(t) for t in THETA]      # the sheet's section angles (the sim reads them once, DetMath)
SIN = [math.sin(t) for t in THETA]
OWN = [CHORD[k] / S.C_SHEAR for k in range(N)]                    # 1.9a's shear time of a section, edgewise
NODE_M = [0.5 * (RHO_A[max(j - 1, 0)] * (j > 0) + RHO_A[min(j, N - 1)] * (j < N)) * DX for j in range(N + 1)]
ROOT_KT = S.A.PROPS["k_t_n_per_rad2_s2"]


def spring_constants(node):
    """The blade as a spring to a force in the disc at node (the root clamped, the edge free along the shaft): its give
    C (m/N) at rest, the tension's stiffening g (N/m per rad²/s²), the blade's own mass in that shape m* (kg, at the node),
    and how far the edge moves along the shaft for each metre in the disc. Two sums over the stations inboard (bending
    only: the shear's give is under 1 % of it)."""
    rs = NODE_R[node]
    v, w = [0.0] * (N + 1), [0.0] * (N + 1)
    sv = sw = 0.0
    for k in range(N):
        if k < node:
            arm = rs - XS[k] * R
            kz = arm * (COS[k] ** 2 / S.EI_EDGE[k] + SIN[k] ** 2 / S.EI_FLAT[k])
            ky = arm * SIN[k] * COS[k] * (1 / S.EI_FLAT[k] - 1 / S.EI_EDGE[k])
        else:
            kz = ky = 0.0
        v[k + 1] = v[k] + sv * DX + 0.5 * kz * DX * DX
        w[k + 1] = w[k] + sw * DX + 0.5 * ky * DX * DX
        sv += kz * DX
        sw += ky * DX
    c = v[node]
    own = sum(NODE_M[j] * (v[j] ** 2 + w[j] ** 2) for j in range(N + 1)) / (c * c)
    g = -sum(NODE_M[j] * v[j] ** 2 for j in range(N + 1))
    for k in range(N):
        g += sum(NODE_M[j] * NODE_R[j] for j in range(k + 1, N + 1)) * ((v[k + 1] - v[k]) ** 2 + (w[k + 1] - w[k]) ** 2) / DX
    return c, g / (c * c), own, w[node] / c


SPRING = [None] + [spring_constants(j) for j in range(1, N + 1)]


def already(k, omega):
    """The share of station k's strength the turning blade already uses: the tension over its section, and the thrust's
    flatwise bending (the static thrust k_T·omega², a third a blade, at the blade elements' centre of lift, unrelieved)."""
    pull = omega * omega * sum(S.MASS[j] * XS[j] * R for j in range(k, N))
    lift_r = sum(CHORD[j] * (XS[j] * R) ** 3 for j in range(N)) / sum(CHORD[j] * (XS[j] * R) ** 2 for j in range(N))
    lift = ROOT_KT * omega * omega / S.BLADES
    bend = lift * max(lift_r - XS[k] * R, 0.0) * COS[k] / S.M_FLAT[k]
    return pull / (S.AREA[k] * SIGMA_F), bend


def left(z):
    """What a jump's moment keeps when the wave has taken up the body's own mass by the section's own time:
    e^x·erfc(√x) at x = z², by its published upper bound 2 / (√π·(z + √(z² + 4/π))) (within 6 % of it, a square root)."""
    return 2 / (math.sqrt(math.pi) * (z + math.sqrt(z * z + 4 / math.pi)))


def stone_time(k, u, m, w):
    """w27-strikes 2.1's stone on station k at u m/s (stone_at with the edge's own speed): the time of its push (not under
    the section's own time) and its force, the edge's crush or, slower, the bounce on the edge's stiffness."""
    crush0 = SIGMA_C * THICK[k] * w
    crush = crush0 * S.rate(max(m * u / crush0, OWN[k]))
    elastic = u * math.sqrt(E * w * m)
    if elastic < crush:
        return max(math.pi * math.sqrt(m / (E * w)), OWN[k]), elastic
    return max(m * u / crush, OWN[k]), crush


def hit(node, u, m, w, form="left", tau=None):
    """The hit: the largest share of the rate's strength at the stations inboard of the hit, and its station (the first
    over 1, as PropStrikes.Breaks scans).
    form "note": w27-strikes 2.1, the stone's force over 1.9a's reach. "A": that, not above the jump's moment u·√(EI·ρA) of
    the struck section carried inboard by the taper (the ruling's bound A). "AB": and nothing inboard of where the reach
    law's bending has used the stone's ½·m·u² (the ruling's bound B, as the stones' builder has it). "left": A at the speed
    the body has left. m None: a body that does not move (tau: the pass's time)."""
    k = node - 1
    if m is None:
        tau = 4 * OWN[k] if tau is None else tau     # the beam has 0.86 of a held jump's moment by four own times (section 2)
        force = float("inf")
        z = 0.0
    else:
        tau, force = stone_time(k, u, m, w)
        z = math.sqrt(8 * OWN[k] * S.DIFF_EDGE[k]) * RHO_A[k] / m
    phi = S.rate(tau)
    cap = float("inf") if form == "note" else u * JUMP_E[k] * (left(z) if form == "left" else 1.0)
    best, at = 0.0, k
    rs = NODE_R[node]
    spent = 0.0
    for j in range(k, -1, -1):
        arm = rs - XS[j] * R
        law = force * min(arm, S.reach(j, tau, True, k))
        share = min(law, cap * S.WAVE_EDGE[j] / S.WAVE_EDGE[k]) / (S.M_EDGE[j] * phi)
        if form == "AB":
            spent += 0.5 * law * law / S.EI_EDGE[j] * DX
            if not spent < 0.5 * m * u * u:
                break
        if share > 1:
            return share, j
        if share > best:
            best, at = share, j
    return best, at


def spring(node, u, m, omega, load=True, cap=None, held=None):
    """The blade's spring: the force a body met at node raises once the whole blade bends, F = u·√(k·m_r)·η; the time it
    takes; the station it loads most and that station's share of its strength at that rate, about its own axes (the twist),
    less what the turning blade already uses. m None: a body that does not move. cap: the contact's crush force.
    held: the time the body stays in the blade's way (a face's pass), s."""
    c, g, own, _ = SPRING[node]
    k = 1 / c + g * omega * omega
    rs = NODE_R[node]
    rotor = S.J_ROTOR / (rs * rs)
    if m is None:
        mr, eta = rotor, 1.0
    else:
        mr = m * rotor / (m + rotor)
        eta = 1.0 if m >= own else 2 * math.sqrt(m * own) / (m + own)
    force = u * math.sqrt(k * mr) * eta
    tq = 0.5 * math.pi * math.sqrt(max(mr, own) / k)
    if held is not None and held < tq:
        z = 0.5 * math.pi * held / tq
        force *= z * (1 - z * z / 6 * (1 - z * z / 20))          # sin, to its fifth power: a pass shorter than the swing
        tq = held
    if cap is not None and force > cap:
        force = cap
    phi = S.rate(tq)
    best, at = 0.0, 0
    for j in range(node):
        share = force * (rs - XS[j] * R) * max(COS[j] / S.M_EDGE[j], SIN[j] / S.M_FLAT[j]) / phi
        if load:
            share /= 1 - sum(already(j, omega))
        if share > best:
            best, at = share, j
    return best, at, force, tq, k, mr, eta


def outcome(node, u, m, w, omega, form="left"):
    """What a body met at node breaks: ("root" | "hit" | "none", the station, the hit's share, the spring's). The spring's
    station is the root when the hit is inboard of the apex; a hit on the last station loads only the apex (a chip)."""
    h, hk = hit(node, u, m, w, form)
    q, qk, force, tq, _, _, _ = spring(node, u, m, omega)
    if q > 1:
        return ("root" if qk <= 5 else "hit"), qk, h, q
    if h > 1:
        return "hit", hk, h, q
    return "none", -1, h, q


# --- the report ---------------------------------------------------------------------------------------------------------

BODIES = [("3.5 mm", 0.0035, stone_mass(0.0035)), ("11 mm", 0.011, stone_mass(0.011)), ("35 mm", 0.035, stone_mass(0.035)),
          ("a face", 0.035, None)]
J_REST = S.J_ROTOR - J_BLADE            # the builder's hub: the rest of the rotor rigid with the root
J_HOLD = J_BELL + J_HUB                 # the bell and the hub: what turns with the root when the other blades are beams


def sheet():
    print("1. The blade as a load in the disc meets it (drone.json's sheet; D unless marked)")
    print(f"  one blade {sum(S.MASS) * 1e3:.2f} g, {J_BLADE:.3e} kg·m² about the shaft; the hub {HUB_MASS * 1e3:.2f} g, {J_HUB:.2e}; the rotor {S.J_ROTOR:.1e} (drone.json, ±30 %), "
          f"so the bell {J_BELL:.2e}; the rest of the rotor beside one blade {J_REST:.2e}")
    shaft = 3 * 200e9 * math.pi * HUB[2] ** 4 / 64 / 0.010 ** 3
    print(f"  the shaft, {HUB[2] * 1e3:.0f} mm of steel (P: 200 GPa) bent over 10 mm (A): {shaft:.2e} N/m at the hub, taken as rigid")
    print("  a force in the disc bends a pitched section about both its axes: the moment F·arm is about the shaft, cos θ of it edgewise, sin θ flatwise")
    print(f"  {'r/R':>6} {'r mm':>6} {'θ°':>5} {'c/t':>5} {'M_e N·m':>8} {'M_f N·m':>8} {'flat over edge share':>21} {'√(EIρA)_e':>10} {'jump m/s':>9} {'tension':>8} {'thrust':>7}")
    om = 11912 / RPM
    for k in (0, 5, 9, 17, 25, 30, 33, 36, 38, 39):
        ratio = SIN[k] * S.M_EDGE[k] / (COS[k] * S.M_FLAT[k])
        pull, bend = already(k, om)
        print(f"  {XS[k]:6.3f} {XS[k] * R * 1e3:6.1f} {math.degrees(THETA[k]):5.1f} {CHORD[k] / THICK[k]:5.2f} {S.M_EDGE[k]:8.2f} {S.M_FLAT[k]:8.3f} {ratio:21.2f} "
              f"{JUMP_E[k]:10.4f} {S.M_EDGE[k] / JUMP_E[k]:9.1f} {pull * 100:7.1f}% {bend * 100:6.1f}%")
    print(f"  the jump's speed: a section meets its static strength when its speed jumps by M_e/√(EI·ρA) = σ_f·√(FORM/(3·FILL))/√(E·ρ) = "
          f"{SIGMA_F * math.sqrt(S.FORM / (3 * S.FILL[0])) / math.sqrt(E * RHO):.1f} m/s, the same at every station (the last two columns: what the turning blade already uses at 11,912 rpm)")
    print("  the load already there at the root, tension + thrust: " + ", ".join(f"{rpm} rpm {sum(already(0, rpm / RPM)) * 100:.1f} %" for rpm, _ in SPEEDS))
    b = Beam(flat=True)
    fe, _ = S.first_mode(S.EI_EDGE)
    ff, _ = S.first_mode(S.EI_FLAT)
    flat_modes, _ = b.modes(3)
    eul, _ = Beam(flat=True, shear=False).modes(3)
    print(f"  the flat blade's first modes at rest: flatwise {flat_modes[0]:.0f} Hz, edgewise {flat_modes[2]:.0f} Hz (no shear give: {eul[2]:.0f}); "
          f"w27-strikes' Rayleigh quotient on the tip-load shape, an upper bound: {ff:.0f} and {fe:.0f}")
    xe, xf = b.static(N, 0), b.static(N, 2)
    print(f"  its tip's static stiffness: edgewise {1 / xe[b.index(N, 0)]:.0f} N/m, flatwise {1 / xf[b.index(N, 2)]:.0f} N/m")
    print("  the blade as built (pitched), clamped: its first three modes, and the tip's stiffness to a force in the disc")
    for rpm in (0, 1094, 5315, 7768, 11912):
        bb = Beam(omega=rpm / RPM)
        f3, _ = bb.modes(3)
        x = bb.static(N, 0)
        print(f"    {rpm:5d} rpm: {f3[0]:4.0f}, {f3[1]:4.0f}, {f3[2]:5.0f} Hz; {1 / x[bb.index(N, 0)]:5.0f} N/m, the tip {x[bb.index(N, 2)] / x[bb.index(N, 0)]:.2f} m along the shaft a metre in the disc")
    print("  the spring's constants (the law's: sums over the stations) beside the beam's static solve, and the force in the disc that breaks a station:")
    print(f"    {'hit at':>9} {'k rest N/m':>11} {'beam':>7} {'g N/m/(rad/s)²':>15} {'k at 11,912':>12} {'beam':>7} {'m* g':>6} {'J/r² g':>7} {'along/in':>9} {'breaks: st':>11} {'F N':>5} {'edge only':>10} {'hold':>6}")
    rest, fast = Beam(), Beam(omega=om)
    lr, lf = rest.factor(rest.K), fast.factor(fast.K)
    for node in (40, 39, 37, 34, 31, 26, 18):
        c, g, own, along = SPRING[node]
        e = [0.0] * rest.n
        e[rest.index(node, 0)] = 1.0
        x0, x1 = rest.solve(lr, e), fast.solve(lf, e)
        e[rest.index(node, 0)], e[rest.index(node, 2)] = 0.0, 1.0
        xw = rest.solve(lr, e)
        rs = NODE_R[node]
        worst = max(range(node), key=lambda j: (rs - XS[j] * R) * max(COS[j] / S.M_EDGE[j], SIN[j] / S.M_FLAT[j]))
        force = 1 / ((rs - XS[worst] * R) * max(COS[worst] / S.M_EDGE[worst], SIN[worst] / S.M_FLAT[worst]))
        edge = min(S.M_EDGE[j] / (rs - XS[j] * R) for j in range(node))
        print(f"    {rs * 1e3:6.1f} mm {1 / c:11.0f} {1 / x0[rest.index(node, 0)]:7.0f} {g:15.3e} {1 / c + g * om * om:12.0f} {1 / x1[fast.index(node, 0)]:7.0f} "
              f"{own * 1e3:6.2f} {S.J_ROTOR / rs ** 2 * 1e3:7.2f} {along:9.2f} {worst:11d} {force:5.0f} {edge:10.0f} {x0[rest.index(node, 2)] / xw[rest.index(node, 2)]:6.2f}")
    print("    (edge only: the same judged as PropStrikes.Breaks judges it, the whole moment against M_e; hold: the force along the shaft, a share of the force in")
    print("     the disc, that keeps the edge from sliding off along the shaft: friction's part)")


def limits():
    print("\n2. The limits the bounds rest on, flown on a uniform beam (station 38's section at every station, 114 mm, 0.05 µs steps)")
    k = 38
    span = N * DX
    modes, _ = Beam(flat=True, uniform=k, shear=False).modes(3)
    exact = sorted(lam * lam * math.sqrt(ei / RHO_A[k]) / (span * span * 2 * math.pi)
                   for lam, ei in ((1.8751, S.EI_FLAT[k]), (1.8751, S.EI_EDGE[k]), (4.6941, S.EI_FLAT[k])))
    print("  the beam's own check, a uniform Euler cantilever's first modes (P: 1.8751² and 4.6941² times √(EI/ρA)/L²): "
          + ", ".join(f"{m:.1f} Hz for {x:.1f}" for m, x in zip(modes, exact)))
    u = 10.0
    a = S.DIFF_EDGE[k]
    times = [5e-6, 10e-6, 20e-6, 40e-6, 60e-6]
    print(f"  a point's speed jumps by u and is held: the moment over u·√(EI·ρA), the largest anywhere (and where, from the hit); the section's own time {OWN[k] * 1e6:.1f} µs")
    for shear in (False, True):
        b = Beam(flat=True, uniform=k, shear=shear)
        for node, name in ((20, "mid-span"), (36, "11 mm from the end"), (40, "the free end")):
            st = Strike(b, node, None, u, 0.011, None, 0.05e-6, 60e-6, jump=True, trace=times)
            cells = []
            for tr in st.trace:
                me = [abs(mm[0]) / (u * JUMP_E[k]) for mm in tr[3]]
                j = max(range(N), key=lambda i: me[i])
                cells.append(f"{tr[0] * 1e6:.0f} µs {me[j]:.2f} ({(NODE_R[node] - XS[j] * R) * 1e3:.0f} mm)")
            print(f"    {'Timoshenko' if shear else 'Euler':<10} {name:<18}: " + ", ".join(cells))
    print("    (Boussinesq's Euler beam: 1 at an interior point, constant in time; at a free end 0.49 at √(π·a·t) inboard: C(z) − S(z) at z = 1/√2, Fresnel's integrals)")
    print(f"    √(π·a·t) on this section: " + ", ".join(f"{t * 1e6:.0f} µs {math.sqrt(math.pi * a * t) * 1e3:.0f} mm" for t in times))
    print("  a body of mass m bonded to an interior point: the moment there is u·√(EI·ρA)·e^x·erfc(√x), x = t/T, T = m²/(8·a·(ρA)²); the law's form beside it:")
    print("    " + ", ".join(f"x {x:g}: {math.exp(x) * math.erfc(math.sqrt(x)):.3f} / {left(math.sqrt(x)):.3f}" for x in (0.0, 0.01, 0.1, 0.5, 1.0, 4.0, 16.0, 100.0)))
    k26 = 25
    push = stone_mass(0.011) * 5315 / RPM * NODE_R[26]
    print(f"  (x large: m·u·√(a/(8π·t)), a push at an interior point; 1.9a's reach is the free end's, m·u·√(2a/(π·t)), four times it. An 11 mm stone's m·u at 87.0 mm at 5,315 rpm,")
    print(f"   {push:.4f} N·s over the section's {OWN[k26] * 1e6:.1f} µs: {push * math.sqrt(S.DIFF_EDGE[k26] / (8 * math.pi * OWN[k26])):.1f} N·m at an interior point, {push * math.sqrt(2 * S.DIFF_EDGE[k26] / (math.pi * OWN[k26])):.1f} at a free end, of the section's {S.M_EDGE[k26] * S.rate(OWN[k26]):.1f} at that rate)")
    print(f"  {'the body':<8} {'hit at':>9} {'T µs':>9} {'own µs':>7} {'left':>5}")
    for name, w, m in BODIES[:3]:
        for node in (39, 37, 34, 31, 26, 18):
            kk = node - 1
            T = m * m / (8 * S.DIFF_EDGE[kk] * RHO_A[kk] ** 2)
            print(f"  {name:<8} {NODE_R[node] * 1e3:6.1f} mm {T * 1e6:9.1f} {OWN[kk] * 1e6:7.1f} {left(math.sqrt(OWN[kk] / T)):5.2f}")


HANDED = {  # the stones' builder's beam (flat, the rest of the rotor rigid, 1.4 mm, 1 ms), as handed: (near, at the root)
    (5315, 39): (0.76, 1.06), (5315, 37): (0.62, 1.00), (5315, 35): (0.60, 0.92), (5315, 31): (0.73, 0.79),
    (7768, 39): (1.09, 1.56), (7768, 37): (0.91, 1.46), (7768, 35): (0.98, 1.34), (7768, 31): (0.91, 1.08)}


def fly(case):
    """One strike of the beam, for the pool: (kind, rpm, body index, node, contact) -> the numbers the tables print."""
    kind, rpm, body, node, contact = case
    name, w, m = BODIES[body]
    omega = rpm / RPM
    u = omega * NODE_R[node]
    k = node - 1
    cap = SIGMA_C * THICK[k] * w * S.rate(50e-6)
    if kind == "builder":
        beam = Beam(flat=True, hub=J_REST)
        seconds = 1e-3
    elif kind == "clamped":
        beam = Beam(flat=True)
        seconds = 1e-3
    elif kind == "rigid":
        beam = Beam(omega=omega, hub=J_REST)
        seconds = 3e-3
    else:
        beam = Beam(omega=omega, hub=J_HOLD, pair=True)
        seconds = 3e-3
    kw = dict(mu=0.55, ride=m is not None) if contact == "rough" else {}
    st = Strike(beam, node, m, u, w, cap, 2e-6, seconds, dt0=0.25e-6, t0=60e-6, cut=kind == "cut", **kw)
    nk, ns, nt = st.near() if kind != "cut" else (0, 0.0, 0.0)
    rk = max(range(min(6, len(st.rated))), key=lambda j: st.rated[j])
    br = st.breaks()
    phi_c = S.rate(stone_time(k, u, m, w)[0]) if m else S.rate(OWN[k])
    theirs_root = max(st.peak_e[j] for j in range(min(6, len(st.peak_e)))) / phi_c
    r = NODE_R[node]
    theirs_near = max([st.peak_e[j] for j in st.beam_stations() if r - XS[j] * R <= 0.035 and j < len(st.peak_e)] or [0.0]) / phi_c
    return dict(case=case, u=u, near=(nk, ns, nt), root=(rk, st.rated[rk], st.rated_t[rk]), e=(st.peak_e[0], st.t_e[0]), f=(st.peak_f[0], st.t_f[0]),
                first=br, cuts=st.cuts, impulse=st.impulse / (m * u) if m else 0.0, on=st.contact_end, off=st.off_time, dent=st.dent,
                theirs=(theirs_near, theirs_root), corner=st.rated_sum[0])


def run(cases):
    import multiprocessing
    workers = max(1, min(6, (multiprocessing.cpu_count() or 2) - 2))
    if workers == 1 or len(cases) < 4:
        return [fly(c) for c in cases]
    with multiprocessing.Pool(workers) as pool:
        return pool.map(fly, cases, 1)


def where(first, node):
    if first is None:
        return "holds"
    k, t = first
    place = "the root" if k <= 5 else "the hit" if NODE_R[node] - XS[k] * R <= 0.030 else "mid-span"
    return f"{place}, {XS[k] * R * 1e3:.0f} mm at {t * 1e6:.0f} µs"


def builder():
    print("\n3. The builder's case by this beam: the flat blade, the rest of the rotor rigid with its root, an 11 mm stone (1.85 g), 1 ms")
    print("   (each place's largest edgewise moment over its strength at the contact's rate, their measure; near: a half chord to 35 mm inboard of the hit)")
    cases = [(kind, rpm, 1, node, "line") for rpm in (5315, 7768) for node in (39, 37, 35, 31) for kind in ("builder", "clamped")]
    out = run(cases)
    print(f"  {'rpm':>5} {'hit at':>9} {'u m/s':>6} | {'near: handed':>12} {'this beam':>10} {'clamped':>8} | {'the root: handed':>16} {'this beam':>10} {'clamped':>8} | {'impulse/(m·u)':>13}")
    ratios = []
    for i in range(0, len(out), 2):
        mine, clamp = out[i], out[i + 1]
        _, rpm, _, node, _ = mine["case"]
        hn, hr = HANDED[(rpm, node)]
        ratios.append(mine["theirs"][1] / hr)
        print(f"  {rpm:5d} {NODE_R[node] * 1e3:6.1f} mm {mine['u']:6.1f} | {hn:12.2f} {mine['theirs'][0]:10.2f} {clamp['theirs'][0]:8.2f} | {hr:16.2f} {mine['theirs'][1]:10.2f} "
              f"{clamp['theirs'][1]:8.2f} | {mine['impulse']:13.2f}")
    print(f"  this beam's root over the builder's: ×{min(ratios):.2f} to ×{max(ratios):.2f}")
    return out


def built(long_runs):
    print("\n4. The blade as built: pitched, on its hub (the bell and hub, the two other blades as beams), turning; 3 ms, no damping")
    print("   (a station's share: the larger of its edgewise and flatwise moments over its strength at the rate φ(t) of the time since the touch;")
    print("    near: the most loaded station a half chord to 30 mm inboard of the hit; the root: stations 0-5; first: the first station to pass 1)")
    speeds = [r for r, _ in SPEEDS] if long_runs else [5315, 7768, 11912]
    bodies = range(4) if long_runs else [1]
    contacts = ("line", "rough") if long_runs else ("line",)
    cases = [("built", rpm, b, node, c) for rpm in speeds for b in bodies for node in (39, 34, 26) for c in contacts]
    out = run(cases)
    print(f"  {'rpm':>5} {'body':<7} {'hit at':>9} {'u m/s':>6} {'contact':<7} | {'P/(m·u)':>7} {'off µs':>6} {'dent mm':>7} | {'near':>5} {'at µs':>6} | {'root':>5} {'at µs':>6} "
          f"{'edge':>5} {'at µs':>6} {'flat':>5} {'at µs':>6} | first")
    for o in out:
        _, rpm, b, node, c = o["case"]
        print(f"  {rpm:5d} {BODIES[b][0]:<7} {NODE_R[node] * 1e3:6.1f} mm {o['u']:6.1f} {c:<7} | {o['impulse']:7.2f} {(o['off'] or 0) * 1e6:6.0f} {o['dent'] * 1e3:7.2f} | "
              f"{o['near'][1]:5.2f} {o['near'][2] * 1e6:6.0f} | {o['root'][1]:5.2f} {o['root'][2] * 1e6:6.0f} {o['e'][0]:5.2f} {o['e'][1] * 1e6:6.0f} {o['f'][0]:5.2f} {o['f'][1] * 1e6:6.0f} | {where(o['first'], node)}")
    return out


def in_time():
    print("\n5. The root in time: an 11 mm stone met at 124.1 mm at the hover's 7,768 rpm (101 m/s), the blade as built, the line's contact")
    times = [20e-6, 40e-6, 60e-6, 80e-6, 100e-6, 150e-6, 200e-6, 250e-6, 300e-6, 350e-6, 400e-6, 500e-6, 600e-6, 700e-6, 800e-6, 1000e-6, 1500e-6, 2000e-6, 2500e-6]
    omega = 7768 / RPM
    node, w = 39, 0.011
    m = stone_mass(w)
    u = omega * NODE_R[node]
    beam = Beam(omega=omega, hub=J_HOLD, pair=True)
    st = Strike(beam, node, m, u, w, SIGMA_C * THICK[node - 1] * w * S.rate(50e-6), 2e-6, 2.6e-3, dt0=0.25e-6, t0=60e-6, trace=times)
    print(f"  {'t µs':>6} {'the stone m/s':>13} {'root edge':>10} {'root flat':>10} {'φ':>5} {'the hub mrad':>12} {'the edge in the disc mm':>24} {'along the shaft mm':>19}")
    for t, fn, ft, mom, hub, dv, dw, vs, zc in st.trace:
        print(f"  {t * 1e6:6.0f} {u - vs:13.1f} {abs(mom[0][0]) / S.M_EDGE[0]:10.2f} {abs(mom[0][1]) / S.M_FLAT[0]:10.2f} {S.rate(t):5.2f} {hub * 1e3:12.1f} {dv * 1e3:24.1f} {dw * 1e3:19.1f}")
    print(f"  the root's peaks: edgewise {st.peak_e[0]:.2f} of the static strength at {st.t_e[0] * 1e6:.0f} µs, flatwise {st.peak_f[0]:.2f} at {st.t_f[0] * 1e6:.0f} µs; "
          f"the stone took {st.impulse / (m * u):.2f} m·u and left the edge at {st.contact_end * 1e6:.0f} µs")
    a_tip, a_root = S.DIFF_EDGE[node - 1], S.DIFF_EDGE[0]
    arm = NODE_R[node] - R0
    print(f"  a bending wave's reach √(2aτ/π) spans the {arm * 1e3:.0f} mm to the root in τ = π·L²/2a: {math.pi * arm * arm / (2 * a_root) * 1e6:.0f} µs on the root's section, "
          f"{math.pi * arm * arm / (2 * a_tip) * 1e6:.0f} µs on the tip's; the shear wave in {arm / S.C_SHEAR * 1e6:.0f} µs")


def against(out):
    print("\n6. The law against the beam (the blade as built, both contacts): each judgement beside the beam's, shares of the rate's strength")
    print("   (a stone: the hit is the jump at the speed it has left, the root the blade's spring; a body that holds: the root's spring, and the beam's near")
    print("    share over the plain jump's u·√(EI·ρA), which a body that holds passes once the wave is back from the root)")
    print(f"  {'rpm':>5} {'body':<7} {'hit at':>9} {'u m/s':>6} {'contact':<7} | {'near: beam':>10} {'the law':>8} {'left':>5} {'beam/jump':>9} | {'root: beam':>10} {'the law':>8} {'F N':>5} {'ms':>5} {'η':>5} | the beam's first break")
    tally = {}
    for o in out:
        _, rpm, b, node, c = o["case"]
        name, w, m = BODIES[b]
        kk = node - 1
        q, qk, force, tq, _, _, eta = spring(node, o["u"], m, rpm / RPM, load=False)
        jump = o["u"] * JUMP_E[kk] / (S.M_EDGE[kk] * S.rate(max(o["near"][2], OWN[kk])))
        t = tally.setdefault(name, dict(n=0, hit=0, root=0, hits=[], roots=[], jumps=[]))
        t["n"] += 1
        t["root"] += (q > 1) == (o["root"][1] > 1)
        if o["root"][1] > 0.3:
            t["roots"].append(q / o["root"][1])
        t["jumps"].append(o["near"][1] / jump)
        if m is None or b == 2:
            cell = f"{'':>8} {'':>5}"
        else:
            h, hk = hit(node, o["u"], m, w)
            t["hit"] += (h > 1) == (o["near"][1] > 1)
            if o["near"][1] > 0.25:
                t["hits"].append(h / o["near"][1])
            cell = f"{h:8.2f} {left(math.sqrt(8 * OWN[kk] * S.DIFF_EDGE[kk]) * RHO_A[kk] / m):5.2f}"
        print(f"  {rpm:5d} {name:<7} {NODE_R[node] * 1e3:6.1f} mm {o['u']:6.1f} {c:<7} | {o['near'][1]:10.2f} {cell} {o['near'][1] / jump:9.2f} | {o['root'][1]:10.2f} {q:8.2f} {force:5.0f} "
              f"{tq * 1e3:5.2f} {eta:5.2f} | {where(o['first'], node)}")
    for name, t in tally.items():
        rs = f"×{min(t['roots']):.2f} to ×{max(t['roots']):.2f}" if t["roots"] else "(no share over 0.3)"
        line = f"  {name:<7}: the root's spring over the beam's root {rs}, over or under 1 alike in {t['root']} of {t['n']}"
        if t["hits"]:
            line += f"; the hit over the beam's near ×{min(t['hits']):.2f} to ×{max(t['hits']):.2f}, alike in {t['hit']} of {t['n']}"
        line += f"; the beam's near over the plain jump ×{min(t['jumps']):.2f} to ×{max(t['jumps']):.2f}"
        print(line)


def after(long_runs):
    print("\n7. When the hit breaks: the beam flown on with the blade cut there and the stone gone (an 11 mm stone, both contacts)")
    cases = [("cut", rpm, 1, node, c) for rpm, node in ((7768, 39), (11912, 39), (11912, 34), (11912, 26)) for c in ("line", "rough")]
    if not long_runs:
        cases = cases[:2]
    for o in run(cases):
        _, rpm, b, node, c = o["case"]
        cuts = ", then ".join(f"{XS[k] * R * 1e3:.0f} mm at {t * 1e6:.0f} µs" for k, t in o["cuts"]) or "holds"
        print(f"  {rpm:5d} rpm, hit at {NODE_R[node] * 1e3:.1f} mm, {c:<5}: {cuts}")


def by_speed():
    print("\n8. Where each body breaks a blade, by the law (the load already there counted)")
    print("  the speed of the edge at which each goes, m/s (and the rotor's speed there, rpm)")
    print(f"  {'hit at':>9} | {'3.5 mm: the hit':>16} {'the root':>15} | {'11 mm: the hit':>16} {'the root':>15} | {'35 mm: the root':>15} | {'a face: the root':>16}")

    def crit(fn):
        lo, hi = 1.0, 400.0
        if fn(hi) < 1:
            return f"{'never':>15}"
        for _ in range(40):
            mid = 0.5 * (lo + hi)
            if fn(mid) > 1:
                hi = mid
            else:
                lo = mid
        return f"{hi:6.0f} ({hi / rs * RPM:6.0f})"

    for node in (40, 39, 37, 34, 31, 26, 22, 18):
        rs = NODE_R[node]
        cells = []
        for name, w, m in BODIES:
            if m is not None and w < 0.02:
                cells.append(f"{crit(lambda u: hit(node, u, m, w)[0]):>16} {crit(lambda u: spring(node, u, m, u / rs)[0])}")
            else:
                cells.append(f"{crit(lambda u: spring(node, u, m, u / rs)[0]):>16}")
        print(f"  {rs * 1e3:6.1f} mm | " + " | ".join(cells))
    print("  (a face: a body that does not move and stays in the blade's way for the swing's time; a rotor under a face's speed is stopped by its own blade.")
    print("   A hit on the last station loads only the apex: the 127.0 mm row's spring is the apex's chip, not the root)")
    print("  each body at each speed, hit at 124.1 / 109.9 / 87.0 mm: a stone's hit and root shares and what breaks, with w27-strikes 2.1's law and the ruling's A beside")
    print("  them; a body that holds: the root's share")
    for rpm, label in SPEEDS:
        omega = rpm / RPM
        for name, w, m in BODIES:
            cells = []
            for node in (39, 34, 26):
                u = omega * NODE_R[node]
                what, k, h, q = outcome(node, u, m, w, omega)
                if m is None or w > 0.02:
                    cells.append(f"{q:4.2f} {'root' if q > 1 else 'holds'}")
                else:
                    cells.append(f"{h:4.2f} {q:4.2f} {what:<4} (note {hit(node, u, m, w, 'note')[0]:4.2f}, A {hit(node, u, m, w, 'A')[0]:4.2f})")
            print(f"    {rpm:5d} rpm {name:<7}: " + " | ".join(cells))
    n, differ = 0, []
    for name, w, m in BODIES[:2]:
        for rpm in range(1000, 12001, 250):
            for node in range(6, N + 1):
                a, ak = hit(node, rpm / RPM * NODE_R[node], m, w, "A")
                ab, abk = hit(node, rpm / RPM * NODE_R[node], m, w, "AB")
                n += 1
                if (a > 1) != (ab > 1) or (a > 1 and ak != abk):
                    differ.append((name, rpm, NODE_R[node], a, ak, ab))
    print(f"  the ruling's two bounds: over {n} hits (3.5 and 11 mm, 1,000 to 12,000 rpm, every station from 28 mm out) B changes what A alone breaks in {len(differ)}:")
    print(f"    all {differ[0][0]} stones met at {min(d[2] for d in differ) * 1e3:.0f} to {max(d[2] for d in differ) * 1e3:.0f} mm at {min(d[1] for d in differ)} rpm and over, where A carried inboard by the taper "
          f"reaches {min(d[3] for d in differ):.2f} to {max(d[3] for d in differ):.2f} at stations {min(d[4] for d in differ)} to {max(d[4] for d in differ)} (the root's, narrower than the stations outboard of it) and B stops it")
    print("  an 11 mm stone's ½·m·u² met at 124.1 mm: " + ", ".join(f"{0.5 * BODIES[1][2] * (rpm / RPM * NODE_R[39]) ** 2:.2f} J at {rpm} rpm" for rpm, _ in SPEEDS))
    print("  a rotor whose blade a face stops at 124.1 mm (the rotor's energy against the spring's work, U = F²/2k):")
    for rpm, label in SPEEDS:
        omega = rpm / RPM
        q, qk, force, tq, k, mr, eta = spring(39, omega * NODE_R[39], None, omega)
        energy = 0.5 * S.J_ROTOR * omega * omega
        if q > 1:
            f1 = force / q
            print(f"    {rpm:5d} rpm ({label}): the rotor holds {energy:5.2f} J; the root passes its strength at {f1:3.0f} N, the edge {f1 / k * 1e3:4.1f} mm back, "
                  f"for {0.5 * f1 * f1 / k:4.2f} J of it (the spring's share {q:.2f}): the blade is lost at its root")
        else:
            print(f"    {rpm:5d} rpm ({label}): the rotor holds {energy:5.2f} J; the spring takes it all at {force:3.0f} N, the edge {force / k * 1e3:4.1f} mm back in {tq * 1e3:.2f} ms, "
                  f"the root at {q:.2f}: the blade holds and stops its rotor")


def cases():
    print("\n9. The pilot's cases by hand: an 11 mm stone met in a 20 mm groove (hits by the segment's area, as w27-strikes 5), each speed")
    rm = R - 0.020
    w = 0.011
    m = stone_mass(w)
    print(f"  {'rpm':>5} {'':<19} | " + " ".join(f"{NODE_R[j] * 1e3:6.1f}" for j in range(34, N + 1)) + " mm | the note: cut at the hit | the ruling (A): cut | this law: cut at the hit, lost at the root, whole")
    for rpm, label in SPEEDS:
        omega = rpm / RPM
        marks, tally, total = [], dict(hit=0.0, root=0.0, none=0.0), 0.0
        note = ruled = 0.0
        for node in range(34, N + 1):
            k = node - 1
            r = NODE_R[node]
            weight = XS[k] * math.acos(min(1.0, rm / (XS[k] * R))) if XS[k] * R > rm else 0.0
            u = omega * r
            what, _, h, q = outcome(node, u, m, w, omega)
            marks.append({"hit": "cut" if _ < N - 1 else "apex", "root": "ROOT", "none": "-"}[what])
            tally[what] += weight
            total += weight
            note += weight * (hit(node, u, m, w, "note")[0] > 1)
            ruled += weight * (hit(node, u, m, w, "A")[0] > 1)
        print(f"  {rpm:5d} {label:<19} | " + " ".join(f"{x:>6}" for x in marks) + f"    | {note / total * 100:21.0f} % | {ruled / total * 100:17.0f} % | "
              f"{tally['hit'] / total * 100:3.0f} %, {tally['root'] / total * 100:3.0f} %, {tally['none'] / total * 100:3.0f} %")
    print("  a 3.5 mm stone, the same hits: " + "; ".join(
        f"{rpm} rpm hit {max(hit(j, rpm / RPM * NODE_R[j], stone_mass(0.0035), 0.0035)[0] for j in range(35, N)):.2f}, root "
        f"{max(spring(j, rpm / RPM * NODE_R[j], stone_mass(0.0035), rpm / RPM)[0] for j in range(35, N + 1)):.2f}" for rpm, _ in SPEEDS))
    print("  a blade lost at its root: 6.79 g at 54 mm, a pull of " + ", ".join(f"{sum(S.MASS[k] * XS[k] * R for k in range(N)) * (rpm / RPM) ** 2:.0f} N at {rpm} rpm" for rpm in (5315, 7768, 11912))
          + " (w27-strikes 3.5: thrust 0.75, the bearing 2.33 times the pull)")


def literals():
    print("\n10. The literals of 1.9g's tests (RootTests)")
    print("  TheSpringIsTheSheets: hit at 124.1, 109.9, 87.0 mm, the spring at rest, its stiffening, the blade's own mass, the rotor's:")
    for node in (39, 34, 26):
        c, g, own, along = SPRING[node]
        print(f"    {NODE_R[node] * 1e3:.1f} mm: {1 / c:.0f} N/m, {g:.4e} N/m per rad²/s², {own * 1e3:.3f} g, {S.J_ROTOR / NODE_R[node] ** 2 * 1e3:.3f} g")
    print("  APitchedSectionMeetsAMomentAboutTheShaftOnBothItsAxes: the force in the disc at 124.1 mm that breaks the root, static: "
          + f"{1 / ((NODE_R[39] - XS[0] * R) * SIN[0] / S.M_FLAT[0]):.1f} N flatwise (the known-wrong, edgewise only: {S.M_EDGE[0] / (NODE_R[39] - XS[0] * R):.1f} N)")
    print("  WhatTheJumpKeeps: " + ", ".join(f"z {z:g}: {left(z):.4f}" for z in (0.0, 0.1, 0.5, 1.0, 3.0, 10.0)))
    m11, m3 = stone_mass(0.011), stone_mass(0.0035)
    for rpm, name in ((5315, "ATrackStoneLeavesAMillingBladeWhole"), (7768, "ATrackStoneTakesAHoveringBladeAtItsRoot"), (11912, "ATrackStoneTakesAHoveringBladeAtItsRoot")):
        omega = rpm / RPM
        cells = []
        for node in (39, 34, 26):
            what, k, h, q = outcome(node, omega * NODE_R[node], m11, 0.011, omega)
            cells.append(f"{NODE_R[node] * 1e3:.1f} mm hit {h:.3f} root {q:.3f} {what}{'' if k < 0 else f' at {XS[k] * R * 1e3:.1f} mm'}")
        print(f"  {name}, {rpm} rpm: " + "; ".join(cells))
    print("  AFieldStoneNeverReachesTheRoot: 3.5 mm at 11,912 rpm, the root's share at 124.1, 109.9, 87.0 mm: "
          + ", ".join(f"{spring(node, 11912 / RPM * NODE_R[node], m3, 11912 / RPM)[0]:.3f}" for node in (39, 34, 26)))
    for rpm in (1094, 2500, 4516):
        omega = rpm / RPM
        q, qk, force, tq, k, mr, eta = spring(39, omega * NODE_R[39], None, omega)
        print(f"  ABodyThatHoldsStopsASlowRotorAndTakesAFastOnesBlade, {rpm} rpm: at 124.1 mm the spring raises {force:.1f} N in {tq * 1e3:.3f} ms, the root at {q:.3f}")
    omega = 5315 / RPM
    q, _, force, tq, _, _, _ = spring(39, omega * NODE_R[39], None, omega, held=0.3e-3)
    print(f"  AShortPassRaisesLess: the same at 5,315 rpm held 0.3 ms: {force:.1f} N, the root at {q:.3f}")
    print("  the known-wrong (the switch off): 1.9b's hit alone, the ruling's A: " + "; ".join(
        f"{rpm} rpm " + ", ".join(f"{hit(node, rpm / RPM * NODE_R[node], m11, 0.011, 'A')[0]:.3f}" for node in (39, 34, 26)) for rpm in (5315, 7768, 11912)))


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    long_runs = "--beam" in sys.argv
    sheet()
    limits()
    if long_runs:
        builder()
        out = built(True)
        in_time()
        against(out)
        after(True)
    else:
        print("\n3-7. The beam's tables: python tools/flightbench/handcalc/w27_root.py --beam")
    by_speed()
    cases()
    literals()


if __name__ == "__main__":
    main()
