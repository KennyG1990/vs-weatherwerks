using System; using System.Collections.Generic; using System.Linq; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Humidity over a year, held against what weather stations measure in such climates.</summary>
    static void Damp()
    {
        var globe = World(); var sky = new Sky(globe); bool never = true, day = true, over = true; double rainy = 0; int rains = 0;
        foreach (var (name, lat, w, from, to) in new[] { ("desert", 28.0, .08, .15, .45), ("steppe", 45.0, .3, .45, .68), ("temperate", 48.0, .55, .66, .85), ("rainy coast", 52.0, .8, .75, .93), ("rain forest", 2.0, .9, .76, .93) })
        {
            double z = 487000 + 50000 * (1 - lat / 90), sum = 0, dawn = 0, noon = 0, low = 0, least = 1e9; int n = 0, fogs = 0, nd = 0, nn = 0;
            for (int p = 0; p < 4; p++) for (double t = .02; t < 108; t += 1 / 12.0)
            {
                double x = Mid + p * 21000; var m = sky.At(x, z, t); var c = sky.Clouds(m, x, z, t, w, default); double gap = sky.Gap(m, t, w, c.Wet, c.Shade), hour = globe.Hour(t), celsius = globe.Usual(t, lat) + m.Warmth.V + (Globe.Warmth(hour) - .5) * Sky.Swing(w, c.Shade), rh = Sky.Humidity(celsius, gap);
                never &= gap >= 0 && rh <= 1.0000001 && rh > .02; sum += rh; n++; low += Sky.Ceiling(gap); least = Math.Min(least, Sky.Ceiling(gap)); if (gap < .6) fogs++; if (hour > 3 && hour < 5.5) { dawn += rh; nd++; } if (hour > 15 && hour < 17.5) { noon += rh; nn++; } if (c.Rain > .1) { rainy += rh; rains++; }
            }
            double mean = sum / n; day &= dawn / nd > noon / nn + .08; Check(mean > from && mean < to, $"{name}: {100 * mean:0} % humidity over a year (stations measure {100 * from:0} to {100 * to:0}), {100 * dawn / nd:0} at dawn, {100 * noon / nn:0} in the afternoon, full {100.0 * fogs / n:0.0} % of the time, clouds {low / n:0} blocks up"); over &= least >= 40;
        }
        Check(never, "the dew point is never above the temperature"); Check(over, "no cloud hangs lower than 40 blocks above the land"); Check(day, "drier in the afternoon than at dawn, everywhere"); Check(rainy / rains > .86, $"{100 * rainy / rains:0} % humidity in the rain");
        // The table that Environment Canada and the US weather service publish.
        double worst = 0; foreach (var (c, kmh, want) in new[] { (0.0, 20.0, -5.0), (0, 40, -7), (-10, 30, -20), (-20, 50, -35), (-30, 60, -50), (5, 30, 0), (-10, 10, -15) }) worst = Math.Max(worst, Math.Abs(Sky.Feels(c, kmh / 3.6) - want)); Check(worst < 1, $"wind chill as in the published table, off by at most {worst:0.0} degrees"); Check(Sky.Feels(28, 50) > 25 && Sky.Feels(34, 50) == 34 && Sky.Feels(-10, .5) == -10, $"a storm at 28 degrees feels like {Sky.Feels(28, 50):0}, not like frost, and still air takes nothing");
        // The same place in a high, in the warm air ahead of a cold front and in the air behind it.
        double At(Mass m) => sky.Spread(m, 60, .5, -.5); double plain = At(new Mass { Degrees = 45 }), warm = At(new Mass { Degrees = 45, Tropical = 1 }), cold = At(new Mass { Degrees = 45, Polar = 1 }), high = At(new Mass { Degrees = 45, Sinking = 1 });
        Check(warm < plain && plain < cold && plain < high, $"degrees between temperature and dew point: {warm:0.0} in warm sea air, {plain:0.0} as usual, {cold:0.0} behind a cold front, {high:0.0} in a high");
        Check(Math.Abs(Sky.Full(20) - 2339) < 15 && Math.Abs(Sky.Full(0) - 611) < 2, $"full air holds {Sky.Full(20):0} Pa of water at 20 degrees, tables say 2339"); Check(Math.Abs(Sky.Base(10) * 25 - 1250) < 1, "10 degrees between them put the cloud at 1250 m");
        // Further up: a balloon finds 63 % of the water at 1000 metres and a quarter at 3000. There is never more than the air holds, and what comes in as it is at the ground stays so.
        bool holds = true; for (double c = -30; c <= 40; c += 5) for (double up = 0; up <= 240; up += 3) { double v = Sky.Aloft(Sky.Full(c), c, up); holds &= v >= 0 && v <= Sky.Full(c - Sky.Cooler * up) + 1e-9; } Check(holds && Sky.Aloft(1200, 20, -5) == 1200 && Math.Abs(Sky.Aloft(1200, 20, 40) / 1200 - .631) < .001 && Math.Abs(Sky.Aloft(1200, 20, 120) / 1200 - .251) < .001, $"40 blocks up {100 * Sky.Aloft(1200, 20, 40) / 1200:0} % of the water is left, 120 up {100 * Sky.Aloft(1200, 20, 120) / 1200:0} %, and never more than the air there can hold");
        // What it is about: air in a strong high and in a deep low, by the formula for damp air.
        double Rho(double hpa, double c, double rh) => (100 * hpa - .378 * rh * Sky.Full(c)) / (287.05 * (c + 273.15)); Check(Math.Abs(Rho(1013.25, 15, 0) - 1.225) < .001 && Math.Abs(Rho(1035, 0, 0) - 1.320) < .001 && Math.Abs(Rho(985, 25, .947) - 1.138) < .001, "a cubic metre of air weighs 1.225 kg on a standard day, 1.320 in a cold high and 1.138 in a warm damp low");
        // How high the clouds are said to reach is how high the tallest tile is drawn. Single tiles are a little rough, so a third is allowed.
        string tall = ""; bool same = true; foreach (var (name, c, from, to) in new[] { ("no cloud", new Cover(), 0, 1), ("a fair day", new Cover { Heaps = .55 }, 35, 90), ("steady rain", new Cover { Deck = 1, Rain = .9 }, 95, 160), ("a thunderstorm", new Cover { Tower = 1, Deck = .4, Rain = .8 }, 290, 410) })
        {
            double drawn = 0; for (int i = 0; i < 60; i++) for (int j = 0; j < 60; j++) drawn = Math.Max(drawn, sky.Look(c, i, j).Tall); double said = Sky.Tall(c); same &= said >= from && said <= to && Math.Abs(said - drawn) < 1 + .35 * drawn; tall += $" {name} {said:0} and {drawn:0},";
        }
        Check(same, $"blocks from the lower edge of the clouds to the top, as said and as drawn:{tall.TrimEnd(',')}");
    }
}
