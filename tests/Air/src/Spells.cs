using System; using System.Linq; using System.Threading.Tasks; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Drought, heat and cold: a high that stays. Measured against the same worlds without the long waves of the upper air.</summary>
    static void Spells()
    {
        const int worlds = 48; const double year = 108; var g = new Ground();
        // The longest time in a year without a day of rain worth the name, how long, how much higher than usual the glass stands meanwhile, and the rain of the whole year.
        (double days, double glass, double rain, double warm, double cold) Dry(double lat, double W, bool still)
        {
            var dry = new double[worlds]; var glass = new double[worlds]; var rain = new double[worlds]; var hot = new double[worlds]; var ice = new double[worlds];
            Parallel.For(0, worlds, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k =>
            {
                var sky = new Sky(World(3000 + k)) { NoWaves = still }; double z = At(sky.Globe, lat), run = 0, press = 0, all = 0, day = 0, warm = -99, cold = 99; int n = 0; for (int i = 0; i < (int)(year / .06); i++)
                {
                    double t = 500 + i * .06; var m = sky.At(Mid, z, t); double r = Sky.Falls(sky.Wet(m, Mid, z, t, W, g, out _)); rain[k] += r * .06 / year; day = day * Math.Exp(-.06) + r * .06; double shown = sky.Globe.Usual(t, m.Degrees.V) + m.Warmth.V; warm = Math.Max(warm, shown); cold = Math.Min(cold, shown); all += m.Pressure.V * .06 / year;
                    if (day > .03) { run = press = 0; n = 0; } else { run += .06; press += m.Pressure.V; n++; if (run > dry[k]) { dry[k] = run; glass[k] = press / n; } }
                }
                glass[k] -= all; hot[k] = warm; ice[k] = cold;
            });
            return (dry.Average(), glass.Average(), rain.Average(), hot.Average(), ice.Average());
        }
        foreach (var (lat, W) in new[] { (45.0, .5), (-45, .5), (55, .6) }) { var with = Dry(lat, W, false); var without = Dry(lat, W, true); Check(with.days > 1.3 * without.days && with.days < 30, $"{lat:0} degrees: the longest dry spell of a year has {with.days:0.0} days, {without.days:0.0} without the long waves"); Check(with.glass > 4, $"and the glass stands {with.glass:0.0} hPa higher than usual there meanwhile"); Check(Math.Abs(with.rain / Sky.YearlyRain(W) - 1) < .2, $"the year still has its rain, {with.rain:0.000} for {Sky.YearlyRain(W):0.000}"); }
        // A ridge holds on for a week and more, and the worst wind of a year does not come from the waves themselves.
        var one = new Sky(World()); double zz = At(one.Globe, 47), held = 0, best = 0, top = 0; for (double t = 0; t < 1080; t += .1) { var m = one.At(Mid, zz, t); held = m.Ridge > 4 ? held + .1 : 0; best = Math.Max(best, held); top = Math.Max(top, m.Ridge); } Check(best is > 5 and < 25 && top is > 7 and < 16, $"in ten years the longest ridge stays {best:0} days, the strongest adds {top:0} hPa");
        var none = one.At(Mid, At(one.Globe, 8), 300); Check(none.Ridge == 0, "none in the tropics");
    }
}
