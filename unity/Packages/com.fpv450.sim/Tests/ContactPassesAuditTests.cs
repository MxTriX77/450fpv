using System;
using System.Collections.Generic;
using Fpv450.Sim.Flight;
using Fpv450.Sim.Log;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // w26-contact-step 1.15's audit (model 123, a touching step's contacts in passes, on the abrasion's 122), kept: with the
    // contacts in one pass (FlightSetup.ContactsInOnePass) each golden that touches is model 121's flight over the whole record,
    // every record and event, so the passes are the whole move. Model 121's are the plant's line's own flights (Model121...Hash,
    // flown on its build, 2a3cbea9), which the abrasion's 122 keeps (it moves no golden); on the cascade's 119 and on the
    // sockets' 120 this audit held the one pass to that line's flights the same way. The passes' own pins are the golden tests'
    // (GoldenFlightTests.The...GoldenFlightIsPinned), held red with 1.2's and the plant's until 1.12 re-records them. Printed:
    // where each flight parts from model 121's, how far apart they fly, and how each ends. The goldens that touch nothing
    // (powered, rain, storm, tumble) do not move. Since model 124 (w26-air-and-battery 1.2) each is flown over model 123's record
    // (GoldenFlights.Model123Layout, format 74's), its packs without their cell blocks (GoldenFlights.Model123Packs).
    public sealed class ContactPassesAuditTests
    {
        [TestCase("contact")]
        [TestCase("range")]
        [TestCase("tether")]
        public void InOnePassEachGoldenIsModel121s(string which)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            var hashes = new List<ulong>();
            var poses = new List<(Double3 at, Quat turn)>();
            ulong was = Fly(which, spec, true, r => { hashes.Add(Fnv(r)); Pose(r, poses); }, out FlightCore one);
            long first = -1, farAt = 0, turnAt = 0, k = 0;
            double far = 0, turn = 0;
            ulong now = Fly(which, spec, false, r =>
            {
                if (k < hashes.Count)
                {
                    if (first < 0 && Fnv(r) != hashes[(int)k]) first = k;
                    LogFormat.DecodeStep(r, out FlightState s, out _, out _);
                    (Double3 at, Quat q) = poses[(int)k];
                    double d = (s.Position - at).Length();
                    double dot = Math.Abs(s.Attitude.X * q.X + s.Attitude.Y * q.Y + s.Attitude.Z * q.Z + s.Attitude.W * q.W);
                    double deg = 2 * Math.Acos(Math.Min(1, dot)) * 180 / Math.PI;
                    if (d > far) { far = d; farAt = k; }
                    if (deg > turn) { turn = deg; turnAt = k; }
                }
                k++;
            }, out FlightCore passes);
            TestContext.Out.WriteLine($"{which}: model 121 (one pass) 0x{was:X16}, model 123 (the passes) 0x{now:X16}; the records part at step {first} of {k}; "
                + $"at most {far * 1e3:F2} mm (step {farAt}) and {turn:F3}° (step {turnAt}) apart; the ends {(passes.State.Position - one.State.Position).Length() * 1e3:F2} mm apart");
            foreach ((string name, FlightCore c) in new[] { ("model 121", one), ("model 123", passes) })
                TestContext.Out.WriteLine($"  {name}: {c.State.Step} steps, {c.State.Position.Y:F4} m up, {c.Contacts.ImpactCount} impacts, {c.Trace.ContactsTouching} pairs touching, "
                    + $"{Math.Sqrt(Double3.Dot(c.State.Velocity, c.State.Velocity)) * 1e3:F3} mm/s, crashed {c.State.Crashed}"
                    + (c.Tether != null ? $", the line {(c.Tether.Broken ? "cut" : "whole")}, {c.Tether.PaidOut:F3} m paid out, {c.Tether.Liftoff.Count} liftoff draws" : ""));
            Assert.That(was, Is.EqualTo(which == "contact" ? GoldenFlights.Model121ContactHash : which == "range" ? GoldenFlights.Model121RangeHash
                : GoldenFlights.Model121TetherHash), "in one pass: model 121's flight, every record and event");
            Assert.That(first, Is.GreaterThanOrEqualTo(0), "the passes move it");
        }

        static ulong Fly(string which, DroneSpec spec, bool onePass, Action<byte[]> onRecord, out FlightCore core) =>
            which == "contact" ? GoldenFlights.FlyContact(spec, out core, layout: GoldenFlights.Model123Layout, onRecord: onRecord, onePass: onePass)
            : which == "range" ? GoldenFlights.FlyRange(spec, out core, layout: GoldenFlights.Model123Layout, onRecord: onRecord, onePass: onePass)
            : GoldenFlights.FlyContact(spec, out core, tether: true, beforeDesign25: false, layout: GoldenFlights.Model123Layout, onRecord: onRecord, onePass: onePass);

        static void Pose(byte[] r, List<(Double3, Quat)> into)
        {
            LogFormat.DecodeStep(r, out FlightState s, out _, out _);
            into.Add((s.Position, s.Attitude));
        }

        static ulong Fnv(byte[] r)
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < GoldenFlights.Model123Layout; i++) h = (h ^ r[i]) * 1099511628211UL;
            return h;
        }
    }
}
