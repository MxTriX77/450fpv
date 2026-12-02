using System;
using System.Diagnostics;
using Fpv450.Sim;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;

namespace Fpv450.LagProbe
{
    // The world's calls by kind; Shape is one shape's contact (ShapeContact); SoilUnder's own rays count as Raycast.
    internal enum Query { Ground, Static, Raycast, Micro, Snags, Wires, Geometry, Shape, Stems, Count }

    // The world passed through with a clock round each of the step's calls (as flightbench's TimedQuery): their time and
    // count by kind, and by the phase of the step they fall in, read from the core's own phase timer (FlightCore.Phases,
    // r1-measurements 1.04). Counted only on the thread that built it and only once Phases is set, so the core's build and
    // the wind's worker pass through uncounted. The sim core's sources are compiled as they are; nothing is inserted.
    // A wrapped world answers FlightWorld.WirePoints with none (it reads the map itself), so a flight whose blades met a
    // wire diverges under it: `phases --no-queries` replays such a flight on the map itself, without the world's columns.
    internal sealed class TimedWorld : IWorldQuery
    {
        public static readonly double Us = 1e6 / Stopwatch.Frequency;

        public readonly long[] PhaseTicks = new long[PhaseTimes.Count], PhaseCalls = new long[PhaseTimes.Count];
        public readonly long[] KindTicks = new long[(int)Query.Count], KindCalls = new long[(int)Query.Count];

        /// <summary>The flight's phase timer; null until the core is built.</summary>
        public PhaseTimes Phases;

        readonly IWorldQuery _world;
        readonly int _owner = Environment.CurrentManagedThreadId;

        public TimedWorld(IWorldQuery world) => _world = world;

        long Q0() => Phases != null && Environment.CurrentManagedThreadId == _owner ? Stopwatch.GetTimestamp() : 0;

        void Q1(long start, Query kind)
        {
            if (start == 0) return;
            long t = Stopwatch.GetTimestamp() - start;
            int phase = (int)Phases.Current;
            PhaseTicks[phase] += t;
            PhaseCalls[phase]++;
            KindTicks[(int)kind] += t;
            KindCalls[(int)kind]++;
        }

        public ulong ContentHash => _world.ContentHash;
        public int QueryVersion => _world.QueryVersion;

        public void SampleGround(ReadOnlySpan<XZ> points, Span<GroundSample> results)
        {
            long t = Q0();
            _world.SampleGround(points, results);
            Q1(t, Query.Ground);
        }

        public int StaticContacts(in Capsule previous, in Capsule current, double margin, Span<StaticContact> results, QueryFilter filter = QueryFilter.None)
        {
            long t = Q0();
            int found = _world.StaticContacts(previous, current, margin, results, filter);
            Q1(t, Query.Static);
            return found;
        }

        public void Raycast(ReadOnlySpan<Ray> rays, double maxDistance, Span<RayHit> hits, QueryFilter filter = QueryFilter.None)
        {
            long t = Q0();
            _world.Raycast(rays, maxDistance, hits, filter);
            Q1(t, Query.Raycast);
        }

        public bool ShapeContact(int obj, int shape, in Capsule previous, in Capsule current, double margin, out StaticContact contact)
        {
            long t = Q0();
            bool found = _world.ShapeContact(obj, shape, previous, current, margin, out contact);
            Q1(t, Query.Shape);
            return found;
        }

        public bool Geometry(int obj, int shape, out ShapeGeometry geometry)
        {
            long t = Q0();
            bool found = _world.Geometry(obj, shape, out geometry);
            Q1(t, Query.Geometry);
            return found;
        }

        public int MicroDetailNear(Double3 centre, double radius, MicroKind kinds, Span<MicroElement> results)
        {
            long t = Q0();
            int found = _world.MicroDetailNear(centre, radius, kinds, results);
            Q1(t, Query.Micro);
            return found;
        }

        public int StemsNear(XZ centre, double radius, double height, Span<StemPatch> results)
        {
            long t = Q0();
            int found = _world.StemsNear(centre, radius, height, results);
            Q1(t, Query.Stems);
            return found;
        }

        public int WiresNear(Double3 centre, double radius, Span<Conductor> results)
        {
            long t = Q0();
            int found = _world.WiresNear(centre, radius, results);
            Q1(t, Query.Wires);
            return found;
        }

        public int SnagsNear(Double3 centre, double radius, Span<SnagSegment> results)
        {
            long t = Q0();
            int found = _world.SnagsNear(centre, radius, results);
            Q1(t, Query.Snags);
            return found;
        }

        public bool Feature(int obj, int shape, out GroundFeature feature) => _world.Feature(obj, shape, out feature);
        public int AddObject(string name, ReadOnlySpan<ShapeGeometry> shapes) => _world.AddObject(name, shapes);
        public void ResetRuntimeObjects() => _world.ResetRuntimeObjects();
        public string ObjectName(int obj) => _world.ObjectName(obj);
        public string MaterialName(ushort material) => _world.MaterialName(material);
        public ushort MaterialId(string name) => _world.MaterialId(name);
        public string SurfaceName(byte surface) => _world.SurfaceName(surface);
    }
}
