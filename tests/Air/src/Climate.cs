using System; using System.Collections.Generic; using System.Linq; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Made-up continents: seas of a few thousand blocks and ranges across them.</summary>
    sealed class Lands : ILand { public void At(double x, double z, out double top, out double water) { double h = Sums.Noise(3, x / 5200, z / 5200) * 60 + 14; double r = Sums.Noise(4, x / 2600, z / 2600); if (h > 0 && r > .25) h += (r - .25) * 130; top = h; water = 1 - Sums.Step(h, -6, 2); } }
    static void Climate()
    {
        var globe = World(); var sky = new Sky(globe) { Land = new Lands() }; double Z(double lat) => 487000 + 50000 * (1 - lat / 90); var r = new Random(4);
        (double mean, double dry, double wet, double like) Belt(double lat) { double sum = 0, dry = 0, wet = 0; int n = 0; var a = new List<(double, double)>(); for (int i = 0; i < 4000; i++) { double x = Mid + (r.NextDouble() - .5) * 200000, was = r.NextDouble(); sky.Land.At(x, Z(lat), out _, out double water); if (water > .5) continue; double c = sky.Climate(x, Z(lat), was, true); sum += c; if (c < .22) dry++; if (c > .6) wet++; n++; } return (sum / n, dry / n, wet / n, 0); }
        var b = new[] { 3.0, 15, 27, 45, 55, 75 }.ToDictionary(l => l, Belt); foreach (var (lat, v) in b) Console.WriteLine($"  {lat} degrees: {v.mean:0.00} on average, {100 * v.dry:0} % desert or steppe, {100 * v.wet:0} % wet");
        double Coast(double lat, int side) { double sum = 0; int n = 0; for (int i = 0; i < 40000 && n < 300; i++) { double x = Mid + (r.NextDouble() - .5) * 300000, z = Z(lat) + (r.NextDouble() - .5) * 1500; sky.Land.At(x, z, out double top, out double w0); if (w0 > .1 || top > 25) continue; sky.Land.At(x - side * 700, z, out _, out double w1); sky.Land.At(x + side * 1800, z, out _, out double w2); if (w1 < .9 || w2 > .1) continue; sum += sky.Climate(x, z, .45, true); n++; } return sum / n; }
        Check(b[27].dry > .6 && b[3].dry < .05 && b[45].dry < .3 && b[27].mean < .5 * b[45].mean, $"deserts lie under the highs at 27 degrees ({100 * b[27].dry:0} % of the land), hardly any at the equator or at 45"); Check(b[3].wet > .7 && Coast(55, 1) > .6, $"rain forests at the equator, and wet western coasts at 55 degrees ({Coast(55, 1):0.00})");
        // West coasts are wet in the westerlies, east coasts in the trade winds.
        double ww = Coast(48, 1), we = Coast(48, -1), tw = Coast(15, 1), te = Coast(15, -1); Check(ww > we + .08, $"at 48 degrees the coast that faces west is wetter: {ww:0.00} against {we:0.00}"); Check(te > tw + .08, $"at 15 degrees the one that faces east: {te:0.00} against {tw:0.00}");
        var ridge = new Sky(globe) { Land = new Ridge { X = Mid } }; double up = ridge.Climate(Mid - 230, Z(47), .45, false), lee = ridge.Climate(Mid + 300, Z(47), .45, false), off = ridge.Climate(Mid - 9000, Z(47), .45, false); Check(up > off + .1 && lee < off - .1, $"windward side {up:0.00}, open land {off:0.00}, lee {lee:0.00}");
        double jump = 0; for (double x = 0; x < 60000; x += 32) jump = Math.Max(jump, Math.Abs(sky.Climate(Mid + x, Mid, .45, true) - sky.Climate(Mid + x + 32, Mid, .45, true))); Check(jump < .09, $"no borders in the climate: at most {jump:0.000} from one square of 32 blocks to the next");
        double start = 0; int fit = 0; for (int i = 0; i < 1000; i++) { double c = ridge.Climate(Mid - 20000 + i * 9, Z(44 + 5 * r.NextDouble()), r.NextDouble(), false); start += c / 1000; if (c is > .25 and < .8) fit++; } Check(fit > 880, $"where players start it is fit for farming at {fit / 10} % of places, {start:0.00} on average");
    }
}
