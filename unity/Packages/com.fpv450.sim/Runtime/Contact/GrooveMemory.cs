using System;

namespace Fpv450.Sim.Contact
{
    /// <summary>
    /// What one rotor's blades have cut out of the soil (w27-pilot-flight 1.6d, docs/reviews/w27-grinding.md design G2, derived there).
    /// - The truth: a blade's pass sweeps the solid of revolution of its sections about the rotor's axis, the annulus from its root to
    ///   its tip, h(r) thick along the axis (a section's frontal height across its own motion). The soil cut is the union of those
    ///   solids over every pass, inside the soil; a pass pays for the part of its own solid that is in the soil and not yet in that union.
    /// - The memory: a frame fixed in the soil where the rotor first cut (the blade's motion at the face, the meeting direction, the
    ///   axis), a lattice of Cell in that frame's plane (twice that for a disc lying Flat), and in each cell the runs along the frame's axis that are cut there, two
    ///   at most. A cell is cut over its whole footprint or not at all. A pass reads its solid cell by cell, in the cells whose
    ///   middle the blade covers: the solid's run there is about the disc's plane through the cell's column, h/cos φ long (φ the
    ///   disc's tilt from the frame, h the height of the station the cell's middle lies in), and the soil's part of a run is the
    ///   face's plane's, spread over the cell's footprint. What is not yet in the cell's runs is the pass's soil there, ΔV, and
    ///   r²·ΔV its fling's moment, r the cell's own radius: the soil where it is cut.
    /// - Exact, to the lattice's quadrature, for every motion that leaves one or two runs in a column: any continuous sweep (a sink, a
    ///   slide, a tilt, a rock, a turn, and any of them together, in and out of the soil), and two cuts side by side. A third run in one
    ///   column joins its nearest neighbour: the soil between those two then reads as cut.
    /// - The lattice is a window of Side cells that follows the disc's cut by the least shift; what leaves it is forgotten, and so is
    ///   everything but the slot the disc stands in once it has turned past Lean from its frame's axis, where a new frame opens (a
    ///   column there would run along the disc's own plane).
    /// - One blade alone (Sweep.Half, w27-pilot-flight 1.9d): a slow blade's sweep in a step, or a resting blade's dent, is the part of the
    ///   same solid that blade covers, so what a blade presses in and what the passes carve are one hole.
    /// Only + − × ÷ √ and comparisons; no allocation after the constructor.
    /// </summary>
    public sealed class GrooveMemory
    {
        /// <summary>The lattice's pitch, m (numerical: a cell is cut whole or not, by its middle; the hand's section 4b gives its
        /// quadrature's error on a first cut and on what a move, a roll and a turn read).</summary>
        public const double Cell = 0.0025;

        /// <summary>A frame opened by a disc lying this near the face's own plane (|axis·normal| at least this: within 26° of flat)
        /// has cells of twice the pitch: its cut is the disc's whole face or a wide part of it, 8,000 cells of Cell, and its area's
        /// error by the rim's cells is under 0.2 % either way (numerical, the pass's cost).</summary>
        public const double Flat = 0.9;

        /// <summary>The window's side, cells (a power of two): 0.32 m, the 10-inch disc's own 0.254 m and 66 mm to keep behind it.</summary>
        public const int Side = 128;

        /// <summary>The least cosine of the disc's tilt from its frame's axis (60°): past it a column's run is over twice the blade's
        /// height and the lattice half as fine across the disc, so the frame is set again.</summary>
        public const double Lean = 0.5;

        const int Mask = Side - 1, Runs = 4; // a cell: two runs, each its lower and upper end along the frame's axis (none: upper ≤ lower)
        const double Level = 1e-9;           // below this slope a plane is level across a cell (numerical)
        const double Set = 0.875;            // the most a column's cells are set off along the meeting direction, cells (Offset)

        // The lattice is laid like bricks: column iu's cells are set off along the meeting direction by ((5·iu) mod 8) eighths of a cell,
        // in the order 0, 5, 2, 7, 4, 1, 6, 3 (Scan). An edge that lies along the face, as the rim's lowest arc does, then comes into
        // the cells by eighths of a row and not a whole row at once (numerical: the cells still tile the plane).

        /// <summary>A blade's swept solid at a pass, and the soil it meets: the hub, the rotor's axis, the blade's motion at the meeting
        /// and the meeting direction (unit, world); a point of the face and its normal out of the soil; the blade's root, its stations'
        /// span and its tip, m; the face's far side along the meeting direction from the hub (m; +∞ for none), and for a shape inside
        /// the rim its near side too.</summary>
        public struct Sweep
        {
            public Double3 Hub, Axis, Along, Dir, Point, Normal;
            public double Root, Span, Tip, Near, Far;
            public bool Inside;

            /// <summary>One blade alone when Half is set: of the solid, what it covers going from Was to Blade (its unit directions in the disc's
            /// plane, less than a quarter turn apart along Along's sense; the same for one that stands), each station Half its width across
            /// the blade, in that plane, either side of its line (m).</summary>
            public Double3 Blade, Was;
            public double[] Half;
        }

        readonly double[] _cells = new double[Side * Side * Runs];
        readonly double[] _undo = new double[Side * Side * Runs];
        readonly int[] _undoAt = new int[Side * Side];
        readonly int[] _from = new int[Side], _to = new int[Side]; // a scan's rows: each one's first and last cell
        readonly double[] _h, _seen; // the scanned blade's stations' heights (none past its tip); the tallest cut at _last
        int _undone;
        bool _dirty, _any, _kept;
        Double3 _origin, _along, _dir, _axis; // the frame
        int _u0, _v0;                         // the window's first cell
        int _ulo, _uhi, _vlo, _vhi;           // the cells written (within the window), when _any
        Sweep _last;                          // the last pass cut in full, when _kept
        // The scanned solid in the frame (Profile, Place).
        double _cell = Cell, _root, _span, _tip, _most;
        double _hu, _hv, _ha, _gu, _gv, _inv, _g, _w, _cu, _cv, _c0, _edge, _eu, _ev, _ea, _mid, _half, _far;
        bool _inside, _bounded;
        int _va, _vb, _ua, _ub;
        double _boxU0, _boxU1, _boxV0, _boxV1; // one blade's reach in the frame (Box)

        /// <summary>True when the last Cut's soil lies apart from all that was cut before it: a new groove.</summary>
        public bool Apart { get; private set; }

        /// <summary>Where the last Cut of one blade alone (Sweep.Half) found its soil: its centroid from the hub, m (world).</summary>
        public Double3 Centre { get; private set; }

        /// <param name="stations">the blade sheet's stations</param>
        /// <param name="radius">the prop's radius, m: the window must hold its disc</param>
        public GrooveMemory(int stations, double radius)
        {
            if (2 * radius > (Side - 2) * Cell) throw new ArgumentException("the groove's window is smaller than the disc", nameof(radius));
            _h = new double[stations];
            _seen = new double[stations];
        }

        /// <summary>
        /// A pass: the soil in the blade's solid that no pass has cut (volume, m³) and its ∫r²dV about the axis (moment, m⁵), and that
        /// soil is cut: its share of it (1: all; under 1 each cell's runs grow by that share of what the solid adds, a jammed pass's).
        /// height is each station's frontal height, m. undoable keeps what the pass changed for Undo, until the next Cut.
        /// </summary>
        public void Cut(in Sweep s, ReadOnlySpan<double> height, double share, bool undoable, out double volume, out double moment)
        {
            volume = moment = 0;
            Apart = false;
            _undone = 0;
            bool whole = !(share < 1), same = _kept && Same(s, _last);
            if (whole && same && Within(s, height)) return; // where it stood: every blade's solid there is cut
            if (!_any) Open(s);
            else if (DetMath.Abs(Double3.Dot(s.Axis, _axis)) < Lean)
            {
                // Turned past the frame's reach: a new frame, holding the slot the disc stood in at its last pass.
                Sweep was = _last;
                bool kept = _kept;
                Open(s);
                if (kept)
                {
                    Profile(was, _seen);
                    Scan(was, 1, false, out _, out _);
                    _kept = true;
                }
            }
            Profile(s, height);
            Scan(s, whole ? 1 : share, undoable, out volume, out moment);
            if (s.Half != null) return; // one blade: the last whole solid is still cut where it was
            _kept = whole;
            if (!whole) return;
            for (int k = 0; k < _seen.Length; k++) _seen[k] = same ? DetMath.Max(_seen[k], height[k]) : height[k];
            double root = same ? DetMath.Min(_last.Root, s.Root) : s.Root, tip = same ? DetMath.Max(_last.Tip, s.Tip) : s.Tip;
            _last = s;
            _last.Root = root;
            _last.Tip = tip;
        }

        /// <summary>The last Cut's soil is uncut again (a pass that met a stone first, or stopped short of its soil).</summary>
        public void Undo()
        {
            for (int n = _undone - 1; n >= 0; n--)
                for (int j = 0; j < Runs; j++) _cells[_undoAt[n] + j] = _undo[n * Runs + j];
            _undone = 0;
            _kept = false;
        }

        static bool Same(in Sweep a, in Sweep b) =>
            Same(a.Hub, b.Hub) && Same(a.Axis, b.Axis) && Same(a.Point, b.Point) && Same(a.Normal, b.Normal) && a.Far == b.Far && a.Near == b.Near
            && a.Inside == b.Inside && a.Span == b.Span;

        static bool Same(Double3 a, Double3 b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z;

        bool Within(in Sweep s, ReadOnlySpan<double> height)
        {
            if (s.Tip > _last.Tip || s.Root < _last.Root) return false;
            for (int k = 0; k < _seen.Length; k++)
                if (height[k] > _seen[k]) return false;
            return true;
        }

        // A new frame at this pass, and nothing cut in it.
        void Open(in Sweep s)
        {
            if (_dirty) Array.Clear(_cells, 0, _cells.Length);
            _dirty = _any = _kept = false;
            _cell = DetMath.Abs(Double3.Dot(s.Normal, s.Axis)) < Flat ? Cell : 2 * Cell;
            _origin = s.Hub;
            _along = s.Along;
            _dir = s.Dir;
            _axis = s.Axis;
        }

        // The blade's stations: each one's height, none past the tip.
        void Profile(in Sweep s, ReadOnlySpan<double> height)
        {
            _root = s.Root;
            _span = s.Span;
            _tip = s.Tip;
            _most = 0;
            for (int k = 0; k < _h.Length; k++)
            {
                _h[k] = _root + k * _span < _tip ? height[k] : 0;
                _most = DetMath.Max(_most, _h[k]);
            }
        }

        // The solid in the frame: the hub at (hu, hv, ha) along the frame's three directions; the disc's plane through a column at
        // (u, v) at a = ha + gu·(u − hu) + gv·(v − hv); a point's depth under the face t0 + ku·u + kv·v + g·a, so the plane's own
        // c0 + cu·u + cv·v. False when no cell of it can hold soil. The rows it reaches and each one's cells are left in _va.._vb,
        // _from and _to, their span along u in _ua.._ub.
        bool Place(in Sweep s)
        {
            Double3 d = s.Hub - _origin;
            _hu = Double3.Dot(d, _along);
            _hv = Double3.Dot(d, _dir);
            _ha = Double3.Dot(d, _axis);
            double xa = Double3.Dot(s.Axis, _axis);
            _gu = -Double3.Dot(s.Axis, _along) / xa;
            _gv = -Double3.Dot(s.Axis, _dir) / xa;
            _inv = 0.5 / DetMath.Abs(xa);
            double ku = -Double3.Dot(s.Normal, _along), kv = -Double3.Dot(s.Normal, _dir);
            _g = -Double3.Dot(s.Normal, _axis);
            _w = 0.5 * _cell * (DetMath.Abs(ku) + DetMath.Abs(kv));
            _cu = ku + _g * _gu;
            _cv = kv + _g * _gv;
            _c0 = -Double3.Dot(s.Normal, _origin - s.Point) + _g * (_ha - _gu * _hu - _gv * _hv);
            _edge = _w + DetMath.Abs(_g) * _most * _inv;
            _inside = s.Inside;
            _bounded = s.Inside || s.Far < s.Tip;
            _far = s.Far;
            _mid = 0.5 * (s.Near + s.Far);
            _half = 0.5 * (s.Far - s.Near);
            _eu = Double3.Dot(s.Dir, _along);
            _ev = Double3.Dot(s.Dir, _dir);
            _ea = Double3.Dot(s.Dir, _axis);
            double v0 = _hv - _tip, v1 = _hv + _tip;
            if (s.Half != null)
            {
                Box(s);
                v0 = DetMath.Max(v0, _boxV0);
                v1 = DetMath.Min(v1, _boxV1);
            }
            int first = (int)DetMath.Ceiling(v0 / _cell - 0.5 - Set), last = (int)DetMath.Floor(v1 / _cell - 0.5);
            _va = _ua = int.MaxValue;
            _vb = _ub = int.MinValue;
            for (int iv = first; iv <= last; iv++)
            {
                bool some = Row(iv, s.Half != null, out int ia, out int ib);
                if (_va == int.MaxValue)
                {
                    if (!some) continue;
                    _va = iv;
                }
                _from[iv - _va] = ia; // none: 0 to −1
                _to[iv - _va] = ib;
                if (!some) continue;
                _vb = iv;
                if (ia < _ua) _ua = ia;
                if (ib > _ub) _ub = ib;
            }
            return _va != int.MaxValue;
        }

        // The rectangle in the frame about one blade's sweep: its line's two ends before and now, its widest station either side and the
        // arc's bulge past the chord between them.
        void Box(in Sweep s)
        {
            double wide = 0;
            foreach (double x in s.Half) wide = DetMath.Max(wide, x);
            double margin = wide + s.Tip * (1 - 0.5 * (s.Blade + s.Was).Length());
            _boxU0 = _boxV0 = double.PositiveInfinity;
            _boxU1 = _boxV1 = double.NegativeInfinity;
            for (int k = 0; k < 4; k++)
            {
                Double3 e = (k < 2 ? s.Blade : s.Was) * ((k & 1) == 0 ? s.Root : s.Tip);
                double u = _hu + Double3.Dot(e, _along), v = _hv + Double3.Dot(e, _dir);
                _boxU0 = DetMath.Min(_boxU0, u - margin);
                _boxU1 = DetMath.Max(_boxU1, u + margin);
                _boxV0 = DetMath.Min(_boxV0, v - margin);
                _boxV1 = DetMath.Max(_boxV1, v + margin);
            }
        }

        // A row's cells that can hold soil: inside the disc's reach, on the soil's side of where the disc's plane leaves the face. The
        // row's cells lie between v and v + Set·Cell along the meeting direction (Offset).
        bool Row(int iv, bool alone, out int ia, out int ib)
        {
            ia = 0;
            ib = -1;
            double v = (iv + 0.5) * _cell, top = v + Set * _cell, dv = v > _hv ? v - _hv : top < _hv ? _hv - top : 0, q = _tip * _tip - dv * dv;
            if (!(q > 0)) return false;
            double half = DetMath.Sqrt(q), ua = _hu - half, ub = _hu + half;
            if (!_inside)
            {
                double soil = _c0 + _cv * (_cv > 0 ? top : v) + _edge;
                if (_cu > Level) ua = DetMath.Max(ua, -soil / _cu);
                else if (_cu < -Level) ub = DetMath.Min(ub, -soil / _cu);
                else if (!(soil > 0)) return false;
            }
            if (alone)
            {
                ua = DetMath.Max(ua, _boxU0);
                ub = DetMath.Min(ub, _boxU1);
            }
            if (!(ua <= ub)) return false;
            ia = (int)DetMath.Ceiling(ua / _cell - 0.5);
            ib = (int)DetMath.Floor(ub / _cell - 0.5);
            return ia <= ib;
        }

        // The window over the scan's cells: set about them when nothing is cut, else moved by the least shift, the cells it leaves
        // forgotten.
        void Fit()
        {
            if (!_any)
            {
                _u0 = _ua - (Side - (_ub - _ua + 1)) / 2;
                _v0 = _va - (Side - (_vb - _va + 1)) / 2;
                return;
            }
            int su = _ua < _u0 ? _ua - _u0 : _ub >= _u0 + Side ? _ub - (_u0 + Side - 1) : 0;
            int sv = _va < _v0 ? _va - _v0 : _vb >= _v0 + Side ? _vb - (_v0 + Side - 1) : 0;
            if (su == 0 && sv == 0) return;
            if (su >= Side || su <= -Side || sv >= Side || sv <= -Side)
            {
                Array.Clear(_cells, 0, _cells.Length);
                _dirty = _any = false;
                return;
            }
            // The columns and rows that leave hold the ones that come in: emptied.
            for (int j = 0; j < (su < 0 ? -su : su); j++)
            {
                int iu = ((su > 0 ? _u0 + j : _u0 + Side - 1 - j) & Mask) * Runs;
                for (int row = 0; row < Side; row++) Array.Clear(_cells, row * Side * Runs + iu, Runs);
            }
            for (int j = 0; j < (sv < 0 ? -sv : sv); j++)
                Array.Clear(_cells, ((sv > 0 ? _v0 + j : _v0 + Side - 1 - j) & Mask) * Side * Runs, Side * Runs);
            _u0 += su;
            _v0 += sv;
            if (_ulo < _u0) _ulo = _u0;
            if (_uhi > _u0 + Side - 1) _uhi = _u0 + Side - 1;
            if (_vlo < _v0) _vlo = _v0;
            if (_vhi > _v0 + Side - 1) _vhi = _v0 + Side - 1;
            _any = _ulo <= _uhi && _vlo <= _vhi;
        }

        // The solid against the cells (the class's summary): each cell's run, its soil not yet cut, and the cell's runs grown by rel of it.
        void Scan(in Sweep s, double rel, bool undoable, out double volume, out double moment)
        {
            volume = moment = 0;
            for (bool fresh = !_any; ; fresh = true)
            {
                if (!Place(s)) return;
                Fit();
                if (_any || fresh) break;
                Open(s); // all it had cut is out of the window: the frame is this pass's own
            }
            Apart = !_any || _ub < _ulo || _ua > _uhi || _vb < _vlo || _va > _vhi;
            double hu = _hu, hv = _hv, ha = _ha, gu = _gu, gv = _gv, inv = _inv, g = _g, w = _w, cu = _cu, cv = _cv, c0 = _c0, tip2 = _tip * _tip, root2 = _root * _root;
            double steep = DetMath.Abs(g), touch = BladeCut.Touch, cell = _cell, root = _root, perSpan = 1 / _span;
            double eu = _eu, ev = _ev, ea = _ea, mid = _mid, half2 = _half * _half, far = _far;
            double[] cells = _cells, h = _h;
            int last = h.Length - 1;
            bool bounded = _bounded, inside = _inside;
            bool wrote = false;
            // One blade: across it (its motion's way) now and before, and the way it points between the two, in the frame.
            bool alone = s.Half != null;
            double nu = 0, nv = 0, na = 0, wu = 0, wv = 0, wa = 0, pu = 0, pv = 0, pa = 0, sumU = 0, sumV = 0, sumA = 0;
            if (alone)
            {
                double sense = Double3.Dot(Double3.Cross(s.Axis, s.Dir), s.Along) < 0 ? -1 : 1;
                InFrame(Double3.Cross(s.Axis, s.Blade) * sense, out nu, out nv, out na);
                InFrame(Double3.Cross(s.Axis, s.Was) * sense, out wu, out wv, out wa);
                InFrame(s.Blade + s.Was, out pu, out pv, out pa);
            }
            for (int iv = _va; iv <= _vb; iv++)
            {
                int ia = _from[iv - _va], ib = _to[iv - _va];
                if (ia > ib) continue;
                double v0 = (iv + 0.5) * cell;
                int row = (iv & Mask) * Side * Runs;
                for (int iu = ia; iu <= ib; iu++)
                {
                    double u = (iu + 0.5) * cell, v = v0 + ((iu * 5) & 7) * 0.125 * cell, du = u - hu, dv = v - hv, da = gu * du + gv * dv, r2 = du * du + dv * dv + da * da;
                    if (!(r2 < tip2) || !(r2 > root2)) continue; // a cell is the blade's when its middle is: all of it or none
                    int k = (int)((DetMath.Sqrt(r2) - root) * perSpan);
                    double hh = h[k < last ? k : last] * inv;
                    if (!(hh > 0)) continue;
                    if (alone)
                    {
                        double half = s.Half[k < last ? k : last];
                        if (!(du * nu + dv * nv + da * na < half) || !(du * wu + dv * wv + da * wa > -half) || !(du * pu + dv * pv + da * pa > 0)) continue;
                    }
                    if (bounded)
                    {
                        // A face's far side, or a shape inside the rim: the circle between its two sides.
                        double along = du * eu + dv * ev + da * ea;
                        if (inside ? (along - mid) * (along - mid) + r2 - along * along > half2 : along > far) continue;
                    }
                    double ac = ha + da, lo = ac - hh, hi = ac + hh, depth = c0 + cv * v + cu * u;
                    bool deep = inside || !(depth - steep * hh < w);
                    if (!deep && !(depth + steep * hh > -w)) continue;
                    int at = row + (iu & Mask) * Runs;
                    double lo1 = cells[at], hi1 = cells[at + 1], lo2 = cells[at + 2], hi2 = cells[at + 3];
                    bool one = hi1 > lo1, two = hi2 > lo2;
                    double a1 = DetMath.Max(lo, lo1), b1 = DetMath.Min(hi, hi1), a2 = DetMath.Max(lo, lo2), b2 = DetMath.Min(hi, hi2);
                    bool in1 = one && b1 > a1, in2 = two && b2 > a2;
                    double fresh = hi - lo - (in1 ? b1 - a1 : 0) - (in2 ? b2 - a2 : 0);
                    if (!(fresh > touch)) continue; // within the numerical touch: not cut, and not moved either, so a creep adds up
                    double soil = fresh;
                    if (!deep)
                    {
                        soil = Soil(depth, g, w, -hh, hh);
                        if (in1) soil -= Soil(depth, g, w, a1 - ac, b1 - ac);
                        if (in2) soil -= Soil(depth, g, w, a2 - ac, b2 - ac);
                        if (!(soil > 0)) continue;
                    }
                    volume += soil;
                    moment += soil * r2;
                    if (alone)
                    {
                        sumU += soil * du;
                        sumV += soil * dv;
                        sumA += soil * da;
                    }
                    if (undoable)
                    {
                        _undoAt[_undone] = at;
                        int n = _undone++ * Runs;
                        _undo[n] = lo1;
                        _undo[n + 1] = hi1;
                        _undo[n + 2] = lo2;
                        _undo[n + 3] = hi2;
                    }
                    // The cell's runs grow toward the solid's: the run it meets, or a new one about the disc's plane.
                    if (one && lo <= hi1 && lo1 <= hi)
                    {
                        lo1 -= rel * DetMath.Max(0, lo1 - lo);
                        hi1 += rel * DetMath.Max(0, hi - hi1);
                    }
                    else if (two && lo <= hi2 && lo2 <= hi)
                    {
                        lo2 -= rel * DetMath.Max(0, lo2 - lo);
                        hi2 += rel * DetMath.Max(0, hi - hi2);
                    }
                    else
                    {
                        double nl = ac - rel * hh, nh = ac + rel * hh;
                        if (!one)
                        {
                            lo1 = nl;
                            hi1 = nh;
                        }
                        else if (!two)
                        {
                            lo2 = nl;
                            hi2 = nh;
                        }
                        else
                        {
                            // A third run: the two nearest are one from here on, the soil between them read as cut.
                            double g1 = DetMath.Max(lo1 - nh, nl - hi1), g2 = DetMath.Max(lo2 - nh, nl - hi2), g12 = DetMath.Max(lo2 - hi1, lo1 - hi2);
                            if (g12 <= g1 && g12 <= g2)
                            {
                                lo1 = DetMath.Min(lo1, lo2);
                                hi1 = DetMath.Max(hi1, hi2);
                                lo2 = nl;
                                hi2 = nh;
                            }
                            else if (g1 <= g2)
                            {
                                lo1 = DetMath.Min(lo1, nl);
                                hi1 = DetMath.Max(hi1, nh);
                            }
                            else
                            {
                                lo2 = DetMath.Min(lo2, nl);
                                hi2 = DetMath.Max(hi2, nh);
                            }
                        }
                    }
                    if (hi1 > lo1 && hi2 > lo2 && lo1 <= hi2 && lo2 <= hi1)
                    {
                        // Two runs that meet are one.
                        lo1 = DetMath.Min(lo1, lo2);
                        hi1 = DetMath.Max(hi1, hi2);
                        lo2 = hi2 = 0;
                    }
                    cells[at] = lo1;
                    cells[at + 1] = hi1;
                    cells[at + 2] = lo2;
                    cells[at + 3] = hi2;
                    wrote = true;
                }
            }
            if (alone && volume > 0) Centre = (_along * sumU + _dir * sumV + _axis * sumA) * (1 / volume);
            volume *= cell * cell;
            moment *= cell * cell;
            if (!wrote) return;
            _dirty = true;
            if (!_any)
            {
                _ulo = _ua;
                _uhi = _ub;
                _vlo = _va;
                _vhi = _vb;
                _any = true;
                return;
            }
            if (_ua < _ulo) _ulo = _ua;
            if (_ub > _uhi) _uhi = _ub;
            if (_va < _vlo) _vlo = _va;
            if (_vb > _vhi) _vhi = _vb;
        }

        void InFrame(Double3 x, out double u, out double v, out double a)
        {
            u = Double3.Dot(x, _along);
            v = Double3.Dot(x, _dir);
            a = Double3.Dot(x, _axis);
        }

        // The soil along a column from a to b (from the disc's plane, m), whose depth under the face is t + g·x at x, the face spread
        // over ±w of depth across the cell's footprint: ∫ of the soil's share of the footprint, 0 above −w, 1 below w.
        static double Soil(double t, double g, double w, double a, double b)
        {
            if (DetMath.Abs(g) < Level) return (!(t > -w) ? 0 : !(t < w) ? 1 : (t + w) / (2 * w)) * (b - a);
            return (Sunk(t + g * b, w) - Sunk(t + g * a, w)) / g;
        }

        static double Sunk(double t, double w) => !(t > -w) ? 0 : !(t < w) ? t : (t + w) * (t + w) / (4 * w);
    }
}
