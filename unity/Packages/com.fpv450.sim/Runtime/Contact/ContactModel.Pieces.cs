using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.Sim.Contact
{
    /// <summary>
    /// What a leg held against one touch as it broke (ContactModel.TakeHold, w27-pilot-flight 1.14), body axes: the touch's force on it that its
    /// broken end still carried (N), the touch's normal, and the tube it bent: its axis from the touch to the break, how far the touch is from
    /// it (m), the point on the axis there (m) and its modulus (Pa).
    /// </summary>
    public struct LegHold
    {
        public bool On;
        public int Corner, Piece;     // the leg's, and the change's piece it throws
        public bool Skid;             // the tube it bent is the skid, let go at its T-joint; else the leg's
        public Double3 Force, Normal, Point, Axis;
        public double Reach, Modulus, Friction;
        public double Soil, Grip;     // the soil's elastic return under the tip, N/m, and its grip's work on the shaft out of its hole, J; 0 off soil
    }

    // A leg's piece at its birth and after it (w27-pilot-flight 1.14, ContactSpec.PieceRelease; the hand's numbers are
    // tools/flightbench/handcalc/w27_loose_pieces.py's): what the drone's contacts hand over, and what a piece's own contacts do that a
    // drone's never do.
    public sealed partial class ContactModel
    {
        /// <summary>This model is a loose piece's own (LoosePieces, with ContactSpec.PieceRelease). Never the drone's.</summary>
        public bool Loose;

        bool _born;                                   // Free is placing the piece
        readonly LegHold[] _holds = new LegHold[8];   // each corner's foot, then its tube

        // Corner c's leg, or its T-joint, broke in this pass: what its touches held it bent with. law and pair the foot's force (world, N)
        // and its strongest point; the tube's own touches as one, at their strongest.
        void TakeHold(int c, in FlightState s, Double3 up, Double3 law, int shape, int pair)
        {
            bool tube = (_legs.Flags(c) & (LegFlags.Broken | LegFlags.Detached)) != 0;
            if (shape >= 0)
            {
                ref SoilPoint sp = ref _soilPoint[c];
                bool soil = sp.On && shape == sp.Shape && pair == sp.Pair;
                ref Pair p = ref soil ? ref sp.Foot : ref (pair < 0 ? ref _ground[shape] : ref _pairs[shape * PairsPerShape + pair]);
                TakeHold(ref _holds[2 * c], c, s, up, tube, law, p, soil ? sp.Static : RowOf(p).StaticFriction);
                if (soil && _tips == null) _holds[2 * c].Soil = _skids[c].Last.Stiffness;
                else if (soil)
                {
                    ref Tip t = ref _tips[c];
                    double z = t.Embedded, hold = TipHold(_soil[t.Surface], z, out _, out double grip);
                    _holds[2 * c].Soil = t.Unload;
                    _holds[2 * c].Grip = grip * z / 3 + (hold - grip) * z / 2; // the grip grows as z², a wet shaft's adhesion as z
                }
            }
            if (tube && _tubeStrongest[c] > 0)
            {
                ref Pair p = ref _pairs[_tubeShape[c] * PairsPerShape + _tubePair[c]];
                TakeHold(ref _holds[2 * c + 1], c, s, up, true, _tubeForce[c], p, RowOf(p).StaticFriction);
            }
        }

        void TakeHold(ref LegHold h, int c, in FlightState s, Double3 up, bool tube, Double3 force, in Pair p, double friction)
        {
            LegDamageSpec l = _spec.Legs;
            Double3 axis = up, root = World(s, tube ? l.Clamp[c] : l.Bore[c]);
            if (!tube)
            {
                axis = s.Attitude.Rotate(new Double3(0, 0, 1));
                if (Double3.Dot(axis, root - p.Point) < 0) axis = -axis;
            }
            double along = Double3.Dot(axis, force), reach = Double3.Dot(axis, root - p.Point);
            Double3 across = (force - axis * along) * _legs.Carried(c);
            if (tube) along = DetMath.Min(along, l.BucklingLoad * _legs.Modulus(c));
            h = new LegHold
            {
                On = reach > 0, Corner = c, Skid = !tube, Force = s.Attitude.InverseRotate(axis * along + across), Normal = s.Attitude.InverseRotate(p.N),
                Point = s.Attitude.InverseRotate(root - axis * reach - s.Position), Axis = s.Attitude.InverseRotate(axis), Reach = reach,
                Modulus = l.Modulus * _legs.Modulus(c), Friction = friction,
            };
        }

        // The holds of this step's breaks go with the pieces that left: a leg's with its tube, a T-joint's with its skid.
        void HandOver(LegChange ch)
        {
            for (int k = 0; k < _holds.Length; k++)
            {
                ref LegHold h = ref _holds[k];
                int c = h.Corner, part = h.Skid ? 1 << (_spec.Legs.Bore[c].X >= 0 ? 12 : 13) : 1 << c | 1 << (4 + c);
                for (int p = 0; h.On && p < ch.Pieces; p++)
                {
                    if ((ch.Parts[p] & part) == 0) continue;
                    h.Piece = p;
                    ch.Holds[ch.HoldCount++] = h;
                    h.On = false;
                }
                h.On = false;
            }
        }

        /// <summary>The straightening's push across the tube, over the load it held, in a²·√(ρA/EI) (derived: the hand's beam, its clamp let go
        /// at once, its foot on a hard face until it lifts off), and on a soil, which gives no more than it was giving.</summary>
        public const double Straightens = 0.21, StraightensInSoil = 0.12;

        /// <summary>How much more easily the tube's foot moves across it than along it while it straightens (derived: the same beam's, over
        /// faces 5° to 40° off square).</summary>
        public const double FootAcross = 8;

        /// <summary>
        /// The impulse a broken tube leaves its touch with (the hand's sections 3 and 4), body axes, N·s: a free beam that was bent and pressed
        /// by h.Force. Along it, and for as long across it, the force acts until the wave has run down the reach it pressed (a/c). Then the tube
        /// straightens and drives its foot across into the face, F·Straightens·a²·√(ρA/EI): the face takes it whole where its friction cone holds
        /// that way, else along the cone's edge, as far as keeps the foot out of it, the foot moving FootAcross times as easily across the tube as
        /// along it. Off a soil it goes with what the soil's elastic return leaves of its grip on the shaft, or stays in its hole (past about
        /// 28 mm), and the soil gives way across it: StraightensInSoil. line the tube's mass a metre (kg/m), mass the piece's.
        /// </summary>
        public static Double3 Snap(in LegHold h, double secondMoment, double area, double line, double mass)
        {
            double along = Double3.Dot(h.Axis, h.Force), a = h.Reach;
            Double3 across = h.Force - h.Axis * along;
            double load = across.Length(), wave = a * a * line / (h.Modulus * area), time = a * a * DetMath.Sqrt(line / (h.Modulus * secondMoment));
            if (h.Soil > 0)
            {
                double left = (along > 0 ? along * along / (2 * h.Soil) : 0) - h.Grip;
                if (h.Grip > 0 && !(left > 0)) return default;
                return h.Axis * DetMath.Sqrt(2 * mass * left) + across * (StraightensInSoil * time);
            }
            Double3 j = h.Force * DetMath.Sqrt(wave);
            if (!(load > 0)) return j;
            Double3 e = across * (1 / load);
            double drive = load * Straightens * time, into = Double3.Dot(e, h.Normal);
            if (!(into > 0)) return j; // the face leans away from the way the foot goes: it comes off
            Double3 side = e - h.Normal * into;
            double slope = side.Length();
            if (slope <= h.Friction * into) return j + e * drive;
            Double3 d = (h.Normal + side * (h.Friction / slope)) * (1 / DetMath.Sqrt(1 + h.Friction * h.Friction));
            double n = Double3.Dot(h.Normal, h.Axis), dn = Double3.Dot(d, h.Axis);
            Double3 na = h.Normal - h.Axis * n, da = d - h.Axis * dn;
            return j + d * (drive * FootAcross * into / (n * dn + FootAcross * Double3.Dot(na, da)));
        }

        // The placement's rounds of the world and the moves in each, and the overlap it leaves, m (numerical: a hundredth of a tube's radius or less).
        const int FreeRounds = 8, FreeMoves = 64;
        const double FreeWithin = 1e-5;

        /// <summary>
        /// A piece's first contacts, at the drone's pose as it left (its velocity the drone's). On the drone its shapes stood in what it pressed
        /// by its leg's and its arm's give, which the leg's spring stands for; the tube itself lay on the face, bent. Off the drone it is moved out
        /// of every rigid shape by the least turn and move of its mass that does it (its deepest touch first, again until none is left), its
        /// speed and turn kept; the faces are those the drone's own side sees, for the last time. What it still lies in, a soil, a layer, is as it
        /// left it: pressed by no motion of the piece, so its springs hold nothing (Unpress). Allocates nothing.
        /// </summary>
        public void Free(ref FlightState s, in MassProperties body, StepEvents events)
        {
            _born = true;
            for (int round = 0; round < FreeRounds; round++)
            {
                for (int i = 0; i < _count.Length; i++) _count[i] = 0; // out of one brick it may be in the next: every face anew
                Sense(s, ref s, events);
                if (!MoveOut(ref s, body, events)) break;
            }
            _born = false;
            for (int i = 0; i < _shapes.Length; i++)
                for (int k = 0; k < _count[i]; k++)
                {
                    ref Pair p = ref _pairs[i * PairsPerShape + k];
                    p.Lay = double.PositiveInfinity;
                    Unpress(ref p);
                }
        }

        // Out of the rigid shapes the pairs know, one move at a time; false when it lay in none.
        bool MoveOut(ref FlightState s, in MassProperties body, StepEvents events)
        {
            for (int move = 0; move < FreeMoves; move++)
            {
                double deepest = FreeWithin;
                Double3 n = default, at = default;
                for (int i = 0; i < _shapes.Length; i++)
                    for (int k = 0; k < _count[i]; k++)
                    {
                        ref Pair p = ref _pairs[i * PairsPerShape + k];
                        if (p.Suppressed || p.Object == WorldIds.Ground || p.Surface != WorldIds.NoSurface || !RowOf(p).Rigid) continue;
                        // In a box, how far its lowest point there is under the face; the pair reads a steep tube where it passes the face.
                        double depth = p.Depth, r = _shapes[i].Radius;
                        Double3 point = p.Point;
                        if (_world.Geometry(p.Object, p.Shape, out ShapeGeometry g) && g.Kind == ShapeKind.Box
                            && Lowest(g, new Capsule(World(s, _shapes[i].A), World(s, _shapes[i].B), r), p.N, out Double3 low))
                        {
                            depth = r - Double3.Dot(p.N, low - p.P);
                            point = low;
                        }
                        if (!(depth > deepest)) continue;
                        deepest = depth;
                        n = p.N;
                        at = point;
                    }
                if (!(deepest > FreeWithin)) return move > 0;
                Double3 com = body.CenterOfMass, centre = World(s, com), v = s.Velocity + s.Attitude.Rotate(Double3.Cross(s.BodyRate, com));
                Double3 arm = Double3.Cross(s.Attitude.InverseRotate(at - centre), s.Attitude.InverseRotate(n)), turn = body.InverseInertia * arm;
                double x = deepest / (body.InverseMass + Double3.Dot(arm, turn));
                s.Attitude = Quat.Integrate(s.Attitude, turn, x);
                s.Position = centre + n * (x * body.InverseMass) - s.Attitude.Rotate(com);
                s.Velocity = v - s.Attitude.Rotate(Double3.Cross(s.BodyRate, com));
                Redepth(s, events);
            }
            return true;
        }

        // A piece at its birth in a rigid box: the face the drone's side sees (BodySide's), at the lowest point under it that the part has in the
        // box, before any rule reads the contact there.
        void BornFace(ref StaticContact c, in Capsule part, Double3 side)
        {
            if (!(c.Distance < -part.Radius) || !RigidBox(c, out ShapeGeometry g) || !Enters(g, side, Core(c, part.Radius), out Double3 n) || !Lowest(g, part, n, out Double3 x)) return;
            c.Point = OnFace(g, n, x);
            c.Normal = n;
            c.Distance = Double3.Dot(n, x - c.Point) - part.Radius;
        }

        // A piece's end sphere at its birth on a rigid box its own tube runs through: the tube's touch there speaks for it. By itself the sphere
        // may be out under the box, on the face the tube never came by.
        bool Through(int i, in StaticContact c, in FlightState now)
        {
            if (!RigidBox(c, out ShapeGeometry g)) return false;
            for (int s = 0; s < _shapes.Length; s++)
                if (!_off[s] && _shapes[s].Part == _shapes[i].Part && !Same(_shapes[s].A, _shapes[s].B)
                    && Lowest(g, new Capsule(World(now, _shapes[s].A), World(now, _shapes[s].B), 0), c.Normal, out _)) return true;
            return false;
        }

        // The lowest point along n of the part's core inside box g; false when none of it is.
        static bool Lowest(in ShapeGeometry g, in Capsule part, Double3 n, out Double3 x)
        {
            Double3 from = part.A - g.Center, d = part.B - part.A;
            double lo = 0, hi = 1;
            x = default;
            for (int k = 0; k < 3; k++)
            {
                Double3 axis = k == 0 ? g.AxisX : k == 1 ? g.AxisY : g.AxisZ;
                double h = k == 0 ? g.HalfExtents.X : k == 1 ? g.HalfExtents.Y : g.HalfExtents.Z, p = Double3.Dot(from, axis), v = Double3.Dot(d, axis);
                if (v == 0)
                {
                    if (p < -h || p > h) return false;
                    continue;
                }
                lo = DetMath.Max(lo, ((v > 0 ? -h : h) - p) / v);
                hi = DetMath.Min(hi, ((v > 0 ? h : -h) - p) / v);
                if (lo > hi) return false;
            }
            x = part.A + d * (Double3.Dot(n, d) < 0 ? hi : lo);
            return true;
        }

        // A rigid face under another rigid shape (two blocks laid one on the other, a joint in a wall) is no face a piece can touch: what lies
        // over it is what it meets. Contact j's point, a hair out of its face, inside another shape of this result.
        bool Overlaid(int j, int found)
        {
            StaticContact c = _buf[j];
            if (!RigidBox(c, out _)) return false;
            Double3 x = c.Point + c.Normal * (2 * SeamTolerance);
            for (int q = 0; q < found; q++)
                if (q != j && RigidBox(_buf[q], out ShapeGeometry g) && Within(g, x) > SeamTolerance / 2) return true;
            return false;
        }

        // A loose piece's pair found with the part already there (its first in the shape, or again after another pair carried its touch) holds
        // what the part pressed that way before, and no more: a spring handed the overlap it was found at threw a 9 g tube with it.
        void Found(int i, ref Pair p, in Capsule part)
        {
            Depth(ref p, part);
            p.Lay = DetMath.Max(p.Depth - Pressing(i, p.N), 0);
        }

        // A loose piece's pair at its new depth (past its Carry): the overlap no motion of it pressed only shrinks, as the part leaves, and its
        // spring reads what lies past it and past the sphere that carries it. What it lies in was pressed down to there, so it bears on the tube's
        // own side: friction at the old surface, 30 mm over the axis of a tube 3 mm thick, turned one by 80 mJ a millisecond.
        void Unpress(ref Pair p)
        {
            double carry = DetMath.Max(p.Carry, 0);
            p.Lay = DetMath.Min(p.Lay, DetMath.Max(p.Depth + carry, 0));
            p.Slack = _born ? 0 : DetMath.Max(p.Lay - carry, 0);
            if (!_born) p.Point = p.Point - p.N * p.Lay;
        }

        // How far shape i's part presses along n now, m: the most of its touching pairs' overlaps past their slack.
        double Pressing(int i, Double3 n)
        {
            double most = 0;
            for (int s = 0; s < _shapes.Length; s++)
            {
                if (_off[s] || _shapes[s].Part != _shapes[i].Part) continue;
                for (int k = 0; k < _count[s]; k++)
                {
                    ref Pair p = ref _pairs[s * PairsPerShape + k];
                    if (p.Touching && Double3.Dot(p.N, n) > 0.5) most = DetMath.Max(most, p.Depth - p.Slack);
                }
            }
            return most;
        }

        // A loose piece's part found inside a rigid box: the box's face nearest the one its part already presses that box on (a tube's end bore
        // it until now, SameSupport), else the query's own, the nearest to its deepest point. It has no body beside it to have come from: model
        // 140 took the drone's side of it, its frame's origin 0.2 m off and turning with it, and read a tube 182 mm in a brick it lay on.
        void OwnFace(int i, in StaticContact c, double radius, ref Double3 point, ref Double3 normal)
        {
            if (!RigidBox(c, out ShapeGeometry g) || !Pressed(i, c, out Double3 by, true)) return;
            normal = FaceToward(g, by);
            point = OnFace(g, normal, Core(c, radius));
        }
    }
}
