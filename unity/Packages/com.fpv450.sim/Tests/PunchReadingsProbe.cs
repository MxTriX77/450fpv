using System;
using System.Collections.Generic;
using System.Linq;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // Temporary probe (never committed): the punch over seeds on the three gyro readings, fountain against design 4's field.
    public sealed class PunchReadingsProbe
    {
        static void Print(string line) => TestContext.Progress.WriteLine(line);

        sealed class Row
        {
            public double Lift, Approach, Speed, Rim, LineRim, Low, Height, Tilt, Drift, Rate;
            public int Crossed;
        }

        static Row Fly(DroneSpec spec, bool full, bool design4, ulong seed, Action<FlightSetup> gyro)
        {
            double y0 = double.NaN, tilt = 0, rate = 0, x0 = 0, z0 = 0, h = 0, drift = 0;
            int k = 0;
            TetherScenarios.Punch p = TetherScenarios.Liftoff(spec, full, design4, seed, false, gyro, core =>
            {
                ref readonly FlightState s = ref core.State;
                if (double.IsNaN(y0)) { y0 = s.Position.Y; x0 = s.Position.X; z0 = s.Position.Z; }
                Double3 up = s.Attitude.Rotate(new Double3(0, 1, 0));
                if (k >= 100)
                {
                    tilt = Math.Max(tilt, Math.Acos(Math.Min(1, up.Y)) * 180 / Math.PI);
                    rate = Math.Max(rate, s.BodyRate.Length() * 180 / Math.PI);
                }
                h = s.Position.Y - y0;
                drift = Math.Sqrt((s.Position.X - x0) * (s.Position.X - x0) + (s.Position.Z - z0) * (s.Position.Z - z0));
                k++;
            });
            return new Row
            {
                Lift = p.Lift, Approach = p.PeakApproach, Speed = p.Speed, Rim = p.Rim, LineRim = p.LineRim, Low = p.LiftOverWeight, Crossed = p.Crossed,
                Height = h, Tilt = tilt, Drift = drift, Rate = rate,
            };
        }

        static string Stats(IEnumerable<double> xs)
        {
            double[] a = xs.ToArray();
            double m = a.Average(), sd = Math.Sqrt(a.Sum(x => (x - m) * (x - m)) / (a.Length - 1));
            return $"mean {m:F4} sd {sd:F4} min {a.Min():F4} max {a.Max():F4}";
        }

        [Test, Explicit]
        public void Probe()
        {
            DroneSpec spec = SkidsDrone.Spec();
            int n = int.TryParse(Environment.GetEnvironmentVariable("PUNCH_SEEDS"), out int ns) ? ns : 30;
            int first = int.TryParse(Environment.GetEnvironmentVariable("PUNCH_FIRST"), out int fs) ? fs : 1;
            string only = Environment.GetEnvironmentVariable("PUNCH_READING");
            bool hover = Environment.GetEnvironmentVariable("PUNCH_HOVER") == "1";
            var readings = new (string, Action<FlightSetup>)[] { ("board", s => { }), ("m112", s => s.Gyro = null), ("ideal", s => s.Gyro.Chain = false) };
            foreach ((string name, Action<FlightSetup> gyro) in readings)
            {
                if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(name)) continue;
                var ff = new List<Row>(); var wf = new List<Row>(); var fh = new List<Row>(); var wh = new List<Row>();
                var seeds = new List<ulong> { 0x7D16 };
                for (int i = 0; i < n; i++) seeds.Add((ulong)(first + i));
                foreach (ulong seed in seeds)
                {
                    Row a = Fly(spec, true, false, seed, gyro), b = Fly(spec, true, true, seed, gyro);
                    Row c = hover ? Fly(spec, false, false, seed, gyro) : null, d = hover ? Fly(spec, false, true, seed, gyro) : null;
                    foreach ((string f, Row r) in new[] { ("F full", a), ("W full", b), ("F hover", c), ("W hover", d) })
                        if (r != null)
                            Print($"ROW {name} 0x{seed:X} {f}: lift {r.Lift * 1000:F1} mm, approach {r.Approach:F3} m/s, speed {r.Speed:F3}, rim {r.Rim * 1000:F1}, line rim {r.LineRim * 1000:F1}, "
                                + $"lift/weight {r.Low:F2}, crossed {r.Crossed}; drone up {r.Height * 1000:F2} mm, tilt {r.Tilt:F3} deg, drift {r.Drift * 1000:F2} mm, rate {r.Rate:F2} deg/s");
                    if (seed == 0x7D16) continue;
                    ff.Add(a); wf.Add(b);
                    if (hover) { fh.Add(c); wh.Add(d); }
                }
                Print($"SUM {name} seeds {first}-{first + n - 1}");
                Print($"SUM {name} full lift F {Stats(ff.Select(r => r.Lift))}");
                Print($"SUM {name} full lift W {Stats(wf.Select(r => r.Lift))}");
                double[] dl = ff.Zip(wf, (x, y) => x.Lift - y.Lift).ToArray();
                Print($"SUM {name} full lift F-W {Stats(dl)}; F>W on {dl.Count(x => x > 0)}, by >50 mm on {dl.Count(x => x > 0.05)}");
                Print($"SUM {name} full approach F {Stats(ff.Select(r => r.Approach))}");
                Print($"SUM {name} full approach W {Stats(wf.Select(r => r.Approach))}");
                double[] da = ff.Zip(wf, (x, y) => x.Approach - y.Approach).ToArray();
                Print($"SUM {name} full approach F-W {Stats(da)}; F>W on {da.Count(x => x > 0)}");
                Print($"SUM {name} full line rim F {Stats(ff.Select(r => r.LineRim))}; W {Stats(wf.Select(r => r.LineRim))}");
                Print($"SUM {name} full rim F {Stats(ff.Select(r => r.Rim))}; W {Stats(wf.Select(r => r.Rim))}");
                Print($"SUM {name} full lift/weight F {Stats(ff.Select(r => r.Low))}; W {Stats(wf.Select(r => r.Low))}");
                Print($"SUM {name} full drone up F {Stats(ff.Select(r => r.Height))}; tilt {Stats(ff.Select(r => r.Tilt))}; rate {Stats(ff.Select(r => r.Rate))}");
                Print($"SUM {name} full drone up W {Stats(wf.Select(r => r.Height))}; tilt {Stats(wf.Select(r => r.Tilt))}; rate {Stats(wf.Select(r => r.Rate))}");
                if (hover)
                {
                    Print($"SUM {name} hover lift F {Stats(fh.Select(r => r.Lift))}; W {Stats(wh.Select(r => r.Lift))}");
                    Print($"SUM {name} hover approach F {Stats(fh.Select(r => r.Approach))}; W {Stats(wh.Select(r => r.Approach))}");
                    double[] fa = ff.Zip(fh, (x, y) => x.Approach - y.Approach).ToArray();
                    Print($"SUM {name} F full-hover approach {Stats(fa)}; full faster on {fa.Count(x => x > 0)}");
                    double[] wa = wf.Zip(wh, (x, y) => x.Approach - y.Approach).ToArray();
                    Print($"SUM {name} W full-hover approach {Stats(wa)}; full faster on {wa.Count(x => x > 0)}");
                    Print($"SUM {name} F full-hover lift: full higher on {ff.Zip(fh, (x, y) => x.Lift - y.Lift).Count(x => x > 0)}; speed faster on {ff.Zip(fh, (x, y) => x.Speed - y.Speed).Count(x => x > 0)}");
                }
            }
        }
    }
}
