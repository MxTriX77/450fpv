using System;
using System.Collections.Generic;
using System.Globalization;
using Fpv450.Sim.Contact;
using Fpv450.Sim.Flight;
using Fpv450.Sim.World;
using NUnit.Framework;
using static Fpv450.Sim.Tests.ContactStepScenarios;

namespace Fpv450.Sim.Tests
{
    public sealed class ZzRemedyTrace
    {
        static List<string> Run(int n, int sub, int drop)
        {
            DroneSpec spec = RepositoryDrone.Spec();
            DropCase d = Drops[drop];
            MaterialRow[] materials = ContactScenarios.RepositoryMaterials(out ulong hash);
            ContactSpec contacts = LegsAlike(spec.BuildContacts(spec.Nominal, materials, hash, SoilScenarios.Table()));
            contacts.SubSteps = sub;
            MassProperties body = spec.BuildMass(spec.Nominal).Properties;
            FlightWorld world = SoilScenarios.Floor(d.Surface);
            var model = new ContactModel(contacts, world, body.Mass, d.Moisture, random: new FlightRandom(0x450F), dt: Dt / n);
            var events = new StepEvents(StepEvents.ForContacts(contacts.Shapes.Length));
            var trace = new StepTrace();
            double gap = 0.002;
            var s = new FlightState { Attitude = Quat.Identity };
            double low = double.PositiveInfinity;
            foreach (ContactShape sh in contacts.Shapes)
                if (sh.Role == ContactRole.Support) low = Math.Min(low, s.Attitude.Rotate(sh.A).Y - sh.Radius);
            s.Position = new Double3(0, gap - low, 0);
            s.Velocity = new Double3(0, -Math.Sqrt(d.Down * d.Down - 2 * 9.80665 * gap), 0);
            model.Sense(s, ref s, events);
            events.Clear();
            var lines = new List<string>();
            double t = 0;
            int ps = 0;
            Action<int> pass = j => { t += Dt / n / Math.Max(1, ps); lines.Add(string.Format(CultureInfo.InvariantCulture, "{0,8:0.0000} ms y {1,12:0.000000} mm vy {2,10:0.000000} load {3,10:0.0000} comp {4,9:0.000000} mm touching {5} ev {6}",
                t * 1e3, (s.Position.Y - (gap - low)) * 1e3, s.Velocity.Y, trace.LegLoad[0], trace.LegCompression[0] * 1e3, trace.ContactsTouching, events.Count)); };
            for (int k = 0; k < 40 * n; k++)
            {
                Double3 force = default, moment = default;
                FlightState was = s;
                ps = model.Passes(s);
                model.Step(ref s, body, ps, ref force, ref moment, ref trace, events, pass);
                if (k % n == n - 1) s.Step++;
                model.Sense(was, ref s, events);
                events.Clear();
            }
            return lines;
        }

        [Test]
        public void SideBySide()
        {
            List<string> a = Run(1, 4, 4), b = Run(4, 1, 4);
            for (int i = 0; i < Math.Min(a.Count, b.Count) && i < 80; i++)
            {
                TestContext.Progress.WriteLine("A " + a[i]);
                TestContext.Progress.WriteLine("B " + b[i]);
            }
        }
    }
}
