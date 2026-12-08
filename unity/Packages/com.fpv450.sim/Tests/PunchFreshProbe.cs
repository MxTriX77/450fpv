using System;
using System.Linq;
using System.Threading.Tasks;
using Fpv450.Sim.Flight;
using NUnit.Framework;

namespace Fpv450.Sim.Tests
{
    // Temporary probe (never committed): fresh seeds for the restated clause's false-failure rate, and the rear pair's split.
    public sealed class PunchFreshProbe
    {
        static void Print(string line) => TestContext.Progress.WriteLine(line);

        static readonly (string, Action<FlightSetup>)[] Readings =
            { ("board", s => { }), ("m112", s => s.Gyro = null), ("ideal", s => s.Gyro.Chain = false) };

        [Test, Explicit]
        public void Fresh()
        {
            DroneSpec spec = SkidsDrone.Spec();
            foreach ((string name, Action<FlightSetup> gyro) in Readings)
            {
                int n = name == "board" ? 1000 : 300;
                var fl = new double[n]; var wl = new double[n]; var fa = new double[n]; var wa = new double[n]; var ha = new double[n];
                Parallel.For(0, n, i =>
                {
                    ulong seed = (ulong)(31 + i);
                    TetherScenarios.Punch f = TetherScenarios.Liftoff(spec, true, false, seed, false, gyro);
                    TetherScenarios.Punch w = TetherScenarios.Liftoff(spec, true, true, seed, false, gyro);
                    TetherScenarios.Punch h = TetherScenarios.Liftoff(spec, false, false, seed, false, gyro);
                    fl[i] = f.Lift; wl[i] = w.Lift; fa[i] = f.PeakApproach; wa[i] = w.PeakApproach; ha[i] = h.PeakApproach;
                });
                double[] d = fl.Zip(wl, (a, b) => a - b).ToArray();
                double m = d.Average(), sd = Math.Sqrt(d.Sum(x => (x - m) * (x - m)) / (n - 1));
                double[] sorted = d.OrderBy(x => x).ToArray();
                Print($"FRESH {name} seeds 31-{30 + n}: lift F-W mean {m:F4} sd {sd:F4} min {sorted[0]:F4} p0.5 {sorted[n / 200]:F4} p1 {sorted[n / 100]:F4} max {sorted[n - 1]:F4}; "
                    + $"<=50 mm on {d.Count(x => x <= 0.05)}, <=0 on {d.Count(x => x <= 0)}; F lift mean {fl.Average():F4} min {fl.Min():F4}; W lift mean {wl.Average():F4} max {wl.Max():F4}");
                Print($"FRESH {name}: approach F full {fa.Average():F4}, W full {wa.Average():F4}, F full>W full on {fa.Zip(wa, (a, b) => a > b).Count(x => x)} of {n}; "
                    + $"F hover {ha.Average():F4}, F full>hover on {fa.Zip(ha, (a, b) => a > b).Count(x => x)} of {n}");
                // Fresh 30s drawn from the pool: how often each clause fails.
                var rng = new Random(12345);
                int draws = 200000, liftFail = 0, liftMeanFail = 0, liftMostFail = 0, oldFail = 0, appFail = 0, appMeanFail = 0, appMostFail = 0;
                var idx = new int[30];
                for (int t = 0; t < draws; t++)
                {
                    double dm = 0, fm = 0, hm = 0; int most = 0, faster = 0;
                    for (int j = 0; j < 30; j++)
                    {
                        int k = rng.Next(n);
                        dm += d[k] / 30; if (d[k] > 0.05) most++;
                        fm += fa[k] / 30; hm += ha[k] / 30; if (fa[k] > ha[k]) faster++;
                    }
                    bool a1 = !(dm > 0.05), a2 = !(most > 15);
                    if (a1) liftMeanFail++;
                    if (a2) liftMostFail++;
                    if (a1 || a2) liftFail++;
                    bool b1 = !(fm > hm), b2 = !(faster > 15);
                    if (b1) appMeanFail++;
                    if (b2) appMostFail++;
                    if (b1 || b2) appFail++;
                }
                for (int i = 0; i < n; i++) if (!(fa[i] > wa[i])) oldFail++;
                Print($"FRESH {name}: fresh 30s ({draws}): lift clause fails {100.0 * liftFail / draws:F4} % (mean {100.0 * liftMeanFail / draws:F4}, most {100.0 * liftMostFail / draws:F4}); "
                    + $"full-vs-hover approach clauses fail {100.0 * appFail / draws:F4} % (mean {100.0 * appMeanFail / draws:F4}, most {100.0 * appMostFail / draws:F4}); "
                    + $"the old single-seed clause (F full approach > W full) fails on {oldFail} of {n} seeds ({100.0 * oldFail / n:F1} %)");
            }
        }

        [Test, Explicit]
        public void Split()
        {
            DroneSpec spec = SkidsDrone.Spec();
            foreach ((string name, Action<FlightSetup> gyro) in Readings)
            {
                double sumApp = 0, sumSplit = 0, sumAbs = 0;
                var app = new double[30]; var split = new double[30]; var peak = new double[30];
                for (int i = 0; i < 30; i++)
                {
                    ulong seed = (ulong)(1 + i);
                    int k = 0; double s = 0, most = 0; int cnt = 0;
                    TetherScenarios.Punch f = TetherScenarios.Liftoff(spec, true, false, seed, false, gyro, core =>
                    {
                        if (k++ < 100) return;
                        Corners w = core.State.RotorSpeed;
                        double x = (w.RearRight - w.RearLeft) / (0.5 * (w.RearRight + w.RearLeft));
                        s += x; cnt++;
                        if (Math.Abs(x) > Math.Abs(most)) most = x;
                    });
                    app[i] = f.PeakApproach; split[i] = s / cnt; peak[i] = most;
                    sumApp += app[i] / 30; sumSplit += split[i] / 30; sumAbs += Math.Abs(peak[i]) / 30;
                }
                double ma = app.Average(), mp = peak.Select(Math.Abs).Average();
                double cov = app.Zip(peak, (a, p) => (a - ma) * (Math.Abs(p) - mp)).Sum();
                double corr = cov / Math.Sqrt(app.Sum(a => (a - ma) * (a - ma)) * peak.Sum(p => (Math.Abs(p) - mp) * (Math.Abs(p) - mp)));
                Print($"SPLIT {name}: approach mean {sumApp:F4}; rear split (RR-RL)/mean over the 0.3 s: mean signed {sumSplit * 100:F4} %, peak |.| mean {sumAbs * 100:F4} % "
                    + $"(min {peak.Select(Math.Abs).Min() * 100:F4}, max {peak.Select(Math.Abs).Max() * 100:F4}); corr(approach, |peak split|) {corr:F3}");
                for (int i = 0; i < 5; i++) Print($"SPLIT {name} seed {i + 1}: approach {app[i]:F3}, mean split {split[i] * 100:F4} %, peak {peak[i] * 100:F4} %");
            }
        }
    }
}
