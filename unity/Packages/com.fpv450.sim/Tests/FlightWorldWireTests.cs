using System;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // r2-step-speed 2.48: a world wrapped for timing (flightbench's query pass, lagprobe's TimedWorld) answers its wires. The
    // blade strikes and the contacts read a conductor's chain through FlightWorld.WirePoints, so a wrapped world must answer the
    // bare map's chain to the bit, or a flight whose blade met a wire diverges under the tool. The known-wrong, reading the
    // query's type, answers none under the wrapper.
    public sealed class FlightWorldWireTests
    {
        [Test]
        public void AWrappedWorld_AnswersTheBareMapsWirePoints()
        {
            MapWorld map = RangeScenarios.World;
            var bare = new FlightWorld(map);
            var wrapped = new FlightWorld(new Wrapper(map), map);
            int wires = 0, others = 0;
            for (int obj = 0; obj < map.PlacedObjects; obj++)
                for (int shape = 0; map.Geometry(obj, shape, out ShapeGeometry g); shape++)
                {
                    ReadOnlySpan<Double3> a = bare.WirePoints(obj, shape), b = wrapped.WirePoints(obj, shape);
                    Assert.That(b.Length, Is.EqualTo(a.Length), $"{map.ObjectName(obj)} shape {shape}: the chain's points");
                    for (int k = 0; k < a.Length; k++)
                        Assert.That(b[k].X == a[k].X && b[k].Y == a[k].Y && b[k].Z == a[k].Z, Is.True, $"{map.ObjectName(obj)} shape {shape} point {k}");
                    if (g.Kind == ShapeKind.Wire)
                    {
                        Assert.That(a.Length, Is.GreaterThan(1), $"{map.ObjectName(obj)} shape {shape}: a wire's chain");
                        wires++;
                    }
                    else
                    {
                        Assert.That(a.Length, Is.EqualTo(0), $"{map.ObjectName(obj)} shape {shape}: no chain for a {g.Kind}");
                        others++;
                    }
                }
            TestContext.Out.WriteLine($"the test range: {wires} wires and {others} other shapes answer the same through the wrapper");
            Assert.That(wires, Is.GreaterThan(0), "the range has wires");
            Assert.That(FlightWorld.Floor().WirePoints(0, 0).Length, Is.EqualTo(0), "the stub has none");
        }

        // A world passed through untouched, as the tools' timers wrap it.
        sealed class Wrapper : IWorldQuery
        {
            readonly IWorldQuery _w;
            public Wrapper(IWorldQuery w) => _w = w;
            public ulong ContentHash => _w.ContentHash;
            public int QueryVersion => _w.QueryVersion;
            public void SampleGround(ReadOnlySpan<XZ> points, Span<GroundSample> results) => _w.SampleGround(points, results);
            public int StaticContacts(in Capsule previous, in Capsule current, double margin, Span<StaticContact> results, QueryFilter filter = QueryFilter.None) =>
                _w.StaticContacts(previous, current, margin, results, filter);
            public bool ShapeContact(int obj, int shape, in Capsule previous, in Capsule current, double margin, out StaticContact contact) =>
                _w.ShapeContact(obj, shape, previous, current, margin, out contact);
            public void Raycast(ReadOnlySpan<Ray> rays, double maxDistance, Span<RayHit> hits, QueryFilter filter = QueryFilter.None) =>
                _w.Raycast(rays, maxDistance, hits, filter);
            public int WiresNear(Double3 centre, double radius, Span<Conductor> results) => _w.WiresNear(centre, radius, results);
            public int SnagsNear(Double3 centre, double radius, Span<SnagSegment> results) => _w.SnagsNear(centre, radius, results);
            public bool Geometry(int obj, int shape, out ShapeGeometry geometry) => _w.Geometry(obj, shape, out geometry);
            public int MicroDetailNear(Double3 centre, double radius, MicroKind kinds, Span<MicroElement> results) =>
                _w.MicroDetailNear(centre, radius, kinds, results);
            public int StemsNear(XZ centre, double radius, double height, Span<StemPatch> results) => _w.StemsNear(centre, radius, height, results);
            public bool Feature(int obj, int shape, out GroundFeature feature) => _w.Feature(obj, shape, out feature);
            public int AddObject(string name, ReadOnlySpan<ShapeGeometry> shapes) => _w.AddObject(name, shapes);
            public void ResetRuntimeObjects() => _w.ResetRuntimeObjects();
            public string ObjectName(int obj) => _w.ObjectName(obj);
            public string MaterialName(ushort material) => _w.MaterialName(material);
            public ushort MaterialId(string name) => _w.MaterialId(name);
            public string SurfaceName(byte surface) => _w.SurfaceName(surface);
        }
    }
}
