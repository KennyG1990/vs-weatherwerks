using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks; using WeatherWerks.Air;
static partial class Program
{
    static double At(Globe g, double deg) => 487000 + 50000 * (1 - deg / 90);
    static void LargePicture()
    {
        var globe = World(); var sky = new Sky(globe); var dice = new Random(5);
        foreach (double deg in new[] { 14.0, 48, -14, -48 })
        {
            double e = 0, s = 0, v = 0, z = At(globe, deg); var speeds = new List<double>(); double low = 2000, high = 0;
            for (int i = 0; i < 6000; i++) { double x = dice.NextDouble() * 1e6, t = 200 + dice.NextDouble() * 1080; var m = sky.At(x, z, t); sky.Wind(m, t, 1, 1, out double we, out double ws); e += we; s += ws; speeds.Add(Math.Sqrt(we * we + ws * ws)); low = Math.Min(low, m.Pressure.V); high = Math.Max(high, m.Pressure.V); }
            e /= 6000; s /= 6000; speeds.Sort(); v = speeds.Average(); bool trade = Math.Abs(deg) < 30; double toEquator = deg > 0 ? s : -s;
            Check(trade ? e < -1 && toEquator > .5 : e > 1 && toEquator < 0, $"{deg}: the wind is {(trade ? "a trade wind from the east, leaning to the equator" : "a westerly, leaning to the pole")}: {e:0.0} east, {toEquator:0.0} towards the equator, m/s");
            Check(v > 3 && v < 11 && speeds[(int)(6000 * .99)] < 32, $"{deg}: at sea it blows {v:0.0} m/s on average, {speeds[600]:0.0} in a calm hour, {speeds[5700]:0.0} in a windy one, {speeds[5940]:0.0} in a gale; pressure {low:0} to {high:0}");
        }
        // Warm air comes from the equator and cold air from the pole, on both halves and also in the lands beyond the poles, in the lows that the model makes by itself.
        foreach (double deg in new[] { 47.0, -47, 133, -133 })
        {
            double z = At(globe, deg), poleUp = globe.Degrees(z).V * globe.Degrees(z).Z < 0 ? 1 : -1, with = 0, w2 = 0, v2 = 0, west = 0, side = 0, e2 = 0; int n = 0; for (int i = 0; i < 12000; i++) { double x = dice.NextDouble() * 1e6, t = 200 + dice.NextDouble() * 1080; var m = sky.At(x, z, t); if (Math.Abs(m.Warmth.V) < 2) continue; sky.Wind(m, t, 40, 1, out double we, out double ws); double toPole = -ws * poleUp; with += toPole * m.Warmth.V; w2 += m.Warmth.V * m.Warmth.V; v2 += toPole * toPole; west += we; side += (we - 8) * m.Warmth.V; e2 += (we - 8) * (we - 8); n++; }
            double r = with / Math.Sqrt(w2 * v2), q = side / Math.Sqrt(w2 * e2); Check(r > .4 && q > .1 && west > 0, $"{deg}: warm air comes from the equator and cold air from the pole, match {r:0.00}, the warm air lies on the equator's side of a low, where the wind is westerly, match {q:0.00}, and the weather comes from the west, {west / n:0.0} m/s");
        }
        double inHigh = 0, inLow = 0; int nh = 0, nl = 0; double z48 = At(globe, 48);
        for (int i = 0; i < 20000; i++) { double x = dice.NextDouble() * 1e6, t = 200 + dice.NextDouble() * 1080; var m = sky.At(x, z48, t); sky.Wind(m, t, 1, 0, out double we, out double ws); double v = Math.Sqrt(we * we + ws * ws); if (m.Pressure.V > 1022) { inHigh += v; nh++; } if (m.Pressure.V < 995) { inLow += v; nl++; } }
            {
                // A mill stands fast and takes what comes along its axle. The game's own wind gives a mill 0.34 on average, counting no more than the 0.6 at which it runs full.
                double best = 0, worst = 9, sum = 0; int n = 0; string saw = ""; foreach (double lat in new[] { 5.0, 15, 30, 45, 60 }) { double z = 487000 + 50000 * (1 - lat / 90), e1 = 0, s1 = 0; int k = 0; for (int p = 0; p < 5; p++) for (double t = .03; t < 108; t += .21) { double x = Mid + p * 19000; var m = sky.At(x, z, t); sky.Wind(m, t, 20, 0, out double e, out double s); double g = sky.Gust(m, x, z, t, 20) / 15; e1 += Math.Min(.6, Math.Abs(e * g)); s1 += Math.Min(.6, Math.Abs(s * g)); k++; } e1 /= k; s1 /= k; best = Math.Max(best, Math.Max(e1, s1)); worst = Math.Min(worst, Math.Max(e1, s1)); sum += Math.Max(e1, s1); n++; saw += $" {lat:0} N: {e1:0.00} facing east, {s1:0.00} facing north;"; }
                Check(sum / n > .26 && sum / n < .42 && worst > .18, $"a mill set the better way round does {sum / n:0.00} of its work, the game's own wind gives .34;{saw}");
            }
        Check(inHigh / nh < .6 * inLow / nl, $"light wind in a high, {inHigh / nh:0.0} m/s over land, strong around a low, {inLow / nl:0.0}");
        double wd = 0, sd = 0; int nw = 0, ns = 0; for (int i = 0; i < 8000; i++) { double x = dice.NextDouble() * 1e6, t = 216 + 108 * dice.Next(6) + (dice.NextDouble() - .5) * 20, t2 = t + 54; wd += Math.Abs(sky.At(x, z48, t).Pressure.V - 1012.5) ; sd += Math.Abs(sky.At(x, z48, t2).Pressure.V - 1013.5); if (sky.At(x, z48, t).Pressure.V < 1000) nw++; if (sky.At(x, z48, t2).Pressure.V < 1000) ns++; }
        Check(nw > 1.5 * ns && ns > 40, $"under 1000 hPa in {nw / 80.0:0.0} % of winter and {ns / 80.0:0.0} % of summer");
        // Whoever asks first, and in whatever order, gets the same weather.
        var other = new Sky(World()); var asked = Enumerable.Range(0, 3000).Select(i => (x: dice.NextDouble() * 1e6, z: dice.NextDouble() * 1e6, t: dice.NextDouble() * 4000)).ToArray(); var one = asked.Select(q => sky.At(q.x, q.z, q.t).Pressure.V).ToArray(); var two = new double[asked.Length]; Parallel.For(0, asked.Length, i => { int j = asked.Length - 1 - i; two[j] = other.At(asked[j].x, asked[j].z, asked[j].t).Pressure.V; });
        Check(one.SequenceEqual(two), "the same weather in whatever order and on however many threads it is asked for");
        // No jumps: a minute later and a few steps on, the pressure and the rain are nearly the same.
        double jump = 0, jt = 0; string where = ""; foreach (var q in asked) { double p = sky.At(q.x, q.z, q.t).Pressure.V, a = Math.Abs(sky.At(q.x + 4, q.z + 4, q.t).Pressure.V - p), b = Math.Abs(sky.At(q.x, q.z, q.t + 1 / 1440.0).Pressure.V - p); if (Math.Max(a, b) > Math.Max(jump, jt)) where = $"{globe.Degrees(q.z).V:0} deg"; jump = Math.Max(jump, a); jt = Math.Max(jt, b); }
        for (int i = 0; i < 200000; i++) { double x = 5e5 + i * 3.1, z = z48 + 2000 * Math.Sin(i * .001), t = 300 + i * .0002; double p = sky.At(x, z, t).Pressure.V; double q = sky.At(x + 1, z, t).Pressure.V; if (Math.Abs(q - p) > jump) { jump = Math.Abs(q - p); where = $"along the way at {i}"; } }
        Check(jump < .25 && jt < .25, $"no jumps in the pressure: at most {jump:0.000} hPa in four blocks, {jt:0.000} in a minute ({where})");
        double slope = 0; foreach (var q in asked) { var m = sky.At(q.x, q.z, q.t); double num = (sky.At(q.x + 2, q.z, q.t).Pressure.V - sky.At(q.x - 2, q.z, q.t).Pressure.V) / 4, nus = (sky.At(q.x, q.z + 2, q.t).Pressure.V - sky.At(q.x, q.z - 2, q.t).Pressure.V) / 4; slope = Math.Max(slope, Math.Sqrt((num - m.Pressure.X) * (num - m.Pressure.X) + (nus - m.Pressure.Z) * (nus - m.Pressure.Z)) / Math.Max(2e-3, Math.Sqrt(num * num + nus * nus))); }
        Check(slope < .3, $"the slope that makes the wind is the slope of the pressure, off by at most {slope:P0}");
    }

    static void Year()
    {
        var globe = World(); double worst = 0; var g = new Ground();
        // Ten places, five years each at one look an hour: rain, days with rain, and how much warmer or colder than usual.
        var places = new[] { (4.0, .9), (12, .6), (25, .1), (30, .3), (38, .5), (45, .5), (50, .7), (57, .4), (66, .6), (-45, .5) };
        var rows = new string[places.Length]; var off = new double[places.Length]; var hot = new double[places.Length]; var wets = new double[places.Length];
        Parallel.For(0, places.Length, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k =>
        {
            var (deg, W) = places[k]; double z = At(globe, deg), rain = 0, wet = 0, warm = 0, spells = 0; int n = 0; bool was = false;
            for (int s = 0; s < 8; s++) { var sky = new Sky(World(100 + s)); for (double t = 500; t < 500 + 108; t += 1 / 24.0) { double x = Mid + s * 5000; var m = sky.At(x, z, t); double r = Sky.Falls(sky.Wet(m, x, z, t, W, g, out _)); rain += r; warm += m.Warmth.V; if (r > .02) { wet++; if (!was) spells++; } was = r > .02; n++; } }
            // Eight years at one place are too few to know the average: some years are dry. A hundred and twenty years at as many places are enough.
            var dice = new Random(k); rain = 0; int many = 0; for (int y = 0; y < 120; y++) { var sky = new Sky(World(2000 + y)); double x = dice.NextDouble() * 1e6; for (double t = 500 + dice.NextDouble(); t < 608; t += .77) { var m = sky.At(x, z, t); rain += Sky.Falls(sky.Wet(m, x, z, t, W, g, out _)); many++; } }
            rain /= many; off[k] = rain / Sky.YearlyRain(W); hot[k] = warm / n; wets[k] = wet / n; rows[k] = $"{deg,4:0} degrees, climate {W:0.0}: rain {rain:0.000} (game {Sky.YearlyRain(W):0.000}), wet {wet / n:P0} of the time, {spells / 8:0} spells a year of {wet / Math.Max(1, spells):0.0} h, {warm / n:+0.0;-0.0} degrees";
        });
        for (int k = 0; k < places.Length; k++) { Check(Math.Abs(off[k] - 1) * Sky.YearlyRain(places[k].Item2) < Math.Max(.006, .3 * Sky.YearlyRain(places[k].Item2)) && Math.Abs(hot[k]) < 1, rows[k]); worst = Math.Max(worst, Math.Abs(off[k] - 1)); }
        // The glass before a front. Every time a cold or warm front brings rain to a place in the middle latitudes, look back over the hours before.
        int good = 0, all = 0; double hours = 0;
        for (int s = 0; s < 40; s++) { var sky = new Sky(World(300 + s)); double z = At(globe, 46), x = Mid; var p = new List<double>(); var r = new List<double>(); var lift = new List<double>(); for (double t = 500; t < 608; t += 1 / 24.0) { var m = sky.At(x, z, t); p.Add(m.Pressure.V); lift.Add(m.Lift); r.Add(Sky.Falls(sky.Wet(m, x, z, t, .6, g, out _))); }
            for (int i = 12; i < r.Count; i++) if (r[i] > .05 && lift[i] > .3 && Enumerable.Range(1, 10).All(b => r[i - b] <= .02)) { all++; double now = Math.Min(p[i], Math.Min(p[i - 1], p[i - 2])); int f = Enumerable.Range(2, 11).MaxBy(b => p[i - b]); if (f >= 2 && p[i - f] - now > .8) good++; else if (Environment.GetEnvironmentVariable("SHOW") != null) Console.WriteLine($"  world {s} day {500 + i / 24.0:0.0}: rain {r[i]:0.00} lift {lift[i]:0.00} " + string.Join(" ", Enumerable.Range(0, 13).Select(b => p[i - 12 + b].ToString("0.0")))); hours += f; } }
        Check(all > 20 && good >= .9 * all, $"the glass falls before the rain of a front in {good} of {all} passages, for {hours / Math.Max(1, all):0.0} hours on average");
    }

    /// <summary>How often the wind over open land is strong enough to take something. A storm has to be an event, not every week's weather.</summary>
    static void Gales()
    {
        foreach (double deg in new[] { 12.0, 30, 45, 57, 66 })
        {
            const int worlds = 40; var n = new int[3]; var most = 0.0; object gate = new(); double[] from = { 24, 34, 48 };
            Parallel.For(0, worlds, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k =>
            {
                var sky = new Sky(World(900 + k)); double z = At(sky.Globe, deg), top = 0; var mine = new int[3]; var last = new[] { -9.0, -9, -9 };
                for (double t = 500; t < 608; t += 1 / 24.0) { var m = sky.At(Mid, z, t); sky.Wind(m, t, 2, 0, out double e, out double s); double v = Math.Sqrt(e * e + s * s) * 1.4 * sky.Gust(m, Mid, z, t, 2); top = Math.Max(top, v); for (int i = 0; i < 3; i++) if (v > from[i]) { if (t - last[i] > .5) mine[i]++; last[i] = t; } }
                lock (gate) { for (int i = 0; i < 3; i++) n[i] += mine[i]; most = Math.Max(most, top); }
            });
            Check(n[0] <= 14 * worlds && n[1] <= 2 * worlds && n[2] <= .15 * worlds && most < 60, $"{deg:0} degrees, open land, a year: {n[0] / (double)worlds:0.0} storms with gusts over 24 m/s (crops), {n[1] / (double)worlds:0.0} over 34 (hay, sails), {n[2] / (double)worlds:0.00} over 48 (glass), strongest {most:0}");
        }
    }

    static void Cost()
    {
        var sky = new Sky(World()); var g = new Ground(); double sum = 0; void Time(string what, int n, double most, Action<int> f) { for (int i = 0; i < 20000; i++) f(i); double ns = 1e9; for (int k = 0; k < 6; k++) { var w = Stopwatch.StartNew(); for (int i = k * n / 6; i < (k + 1) * n / 6; i++) f(i); ns = Math.Min(ns, w.Elapsed.TotalMilliseconds * 1e6 / (n / 6)); }          // the best of six, because other programs run as well
            Check(ns < most, $"{what}: {ns:0} ns"); }
        double z = At(sky.Globe, 47);
        Time("air at a place", 300000, 1500, i => sum += sky.At(Mid + i % 3000, z + i % 1777, 300 + i * 1e-6).Pressure.V);
        Time("wind at a place, with gusts", 300000, 1700, i => { var m = sky.At(Mid + i % 3000, z + i % 1777, 300 + i * 1e-6); sky.Wind(m, 300, 20, 0, out double e, out double s); sum += (e + s) * sky.Gust(m, Mid + i % 3000, z, 300, 20); });
        Time("rain at a place", 300000, 1900, i => sum += sky.Rain(Mid + i % 3000, z + i % 1777, 300 + i * 1e-6, .5, g));
        Time("rain at a place, hour after hour", 100000, 5000, i => sum += sky.Rain(Mid, z, 300 + i / 24.0, .5, g));
        if (sum == 42) Console.WriteLine();
    }

    /// <summary>Finds from which wetness on it has to rain, for each latitude and climate, so that a year brings what the game's own weather brings.</summary>
    static int Calibrate(string to)
    {
        const int N = 40000; var text = new StringBuilder("namespace WeatherWerks.Air\n{\n    /// <summary>Written by <c>tests/Air/run.py calibrate</c>, not by hand. Each row is five degrees further from the equator, each number a tenth wetter climate.</summary>\n    public static class RainTable\n    {\n        public const int Bands = 19;\n        public static readonly double[,] Bar =\n        {\n");
        var rows = new string[19]; var g = new Ground();
        Parallel.For(0, 19, new ParallelOptions { MaxDegreeOfParallelism = Threads }, b =>
        {
            var line = new List<string>(); for (int c = 0; c < 11; c++)
            {
                var dice = new Random(b * 10 + c); double W = c / 10.0; var s = new double[N]; var sky = new Sky(World(900 + b));
                for (int i = 0; i < N; i++) { double deg = Math.Clamp(b * 5 + (dice.NextDouble() - .5) * 2, .2, 89.8) * (i % 2 == 0 ? 1 : -1), x = dice.NextDouble() * 1e6, t = 100 + dice.NextDouble() * 1080, z = At(sky.Globe, deg); var m = sky.At(x, z, t); s[i] = sky.Wet(m, x, z, t, W, g, out _) + Sky.Bar(m.Degrees.V, W); }
                double lo = -3, hi = 4, want = Sky.YearlyRain(W); for (int k = 0; k < 40; k++) { double q = (lo + hi) / 2, r = 0; foreach (double v in s) r += Sky.Falls(v - q); if (r / N > want) lo = q; else hi = q; }
                line.Add(((lo + hi) / 2).ToString("0.000"));
            }
            rows[b] = "            { " + string.Join(", ", line) + " },";
        });
        foreach (var r in rows) { text.Append(r + "\n"); Console.WriteLine(r.Trim()); } text.Append("        };\n    }\n}\n"); File.WriteAllText(Path.Combine(to, "RainTable.cs"), text.ToString()); return 0;
    }

    /// <summary>Weather maps for looking at: raw numbers, drawn by draw.py.</summary>
    static int Maps(string to)
    {
        var globe = World(); var sky = new Sky(globe); var g = new Ground();
        void Map(string name, double x0, double z0, double w, double h, int nx, int nz, double t)
        {
            using var f = new BinaryWriter(File.Create(Path.Combine(to, name + ".map"))); f.Write(nx); f.Write(nz); f.Write(x0); f.Write(z0); f.Write(w); f.Write(h); f.Write(t);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { double x = x0 + (i + .5) * w / nx, z = z0 + (j + .5) * h / nz; var m = sky.At(x, z, t); sky.Wind(m, t, 2, 0, out double e, out double s); double wet = sky.Wet(m, x, z, t, .5, g, out double th); foreach (double v in new[] { m.Pressure.V, m.Warmth.V, Sky.Falls(wet), th, m.Veil, m.Sheet, e, s, Sums.Step(wet, -.5, 0), m.Degrees.V }) f.Write((float)v); }
        }
        for (int k = 0; k < 6; k++) Map("mid" + k, Mid - 15000, At(globe, 72), 30000, 50000 / 90.0 * 48, 300, 266, 324 + k * .4 + .6);
        Map("world", Mid - 60000, At(globe, 89), 120000, 50000 / 90.0 * 178, 600, 495, 330.65); return 0;
    }
}
