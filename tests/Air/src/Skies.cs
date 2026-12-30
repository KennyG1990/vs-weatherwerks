using System; using System.IO; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>The clouds over one low from above, tile by tile, to look at: thickness, brightness, flat or heaped, density, rain.</summary>
    static int Skies(string to)
    {
        var globe = World(); CoverYear(); double t = 60 + 11 / 24.0; void Draw(string name, Sky sky, double x0, double z0, int n)
        {
            using var f = new BinaryWriter(File.Create(Path.Combine(to, name + ".sky"))); f.Write(n);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { double x = x0 + i * 50, z = z0 + j * 50; var m = sky.At(x, z, t); var c = sky.Clouds(m, x, z, t, .5, default); var l = sky.Look(c, i, j); foreach (var v in new[] { l.Thick, l.Bright, l.Flat, l.Dense, c.Rain, m.Pressure.V }) f.Write((float)v); }
        }
        var low = new Whirl { X = Mid, Z = Mid, Born = t - 42, Life = 100, Depth = -22, Size = 420, Contrast = 14, Pole = -1 }; Draw("low", new Sky(globe) { Only = new[] { low }, NoBelts = true }, Mid - 6000, Mid - 6000, 240);
        Draw("real", new Sky(globe), Mid - 12000, Mid - 6000, 240); return 0;
    }

    /// <summary>How often the sky is overcast, broken, scattered and clear over a year, counted in eighths as weather stations do.</summary>
    static void CoverYear()
    {
        var sky = new Sky(World()); foreach (var (name, z, w) in new[] { ("equator, wet", 487000 + 50000.0, .85), ("30 N, dry", 487000 + 50000 * 2 / 3.0, .15), ("45 N, middling", Mid, .5), ("45 N, wet", Mid, .75), ("60 N, middling", 487000 + 50000 / 3.0, .45) })
        {
            int[] eighths = new int[9]; double rain = 0, sun = 0; int all = 0; for (int p = 0; p < 6; p++) for (double t = 0; t < 108; t += .125) { double x = Mid + p * 17000; var m = sky.At(x, z, t); var c = sky.Clouds(m, x, z, t, w, default); int on = 0; for (int i = 0; i < 64; i++) { var l = sky.Look(c, i % 8 * 3 + p * 99 + all, i / 8 * 3); if (l.Dense > .3) on++; } eighths[on / 8]++; all++; rain += c.Rain; sun += 1 - c.Shade; }
            double P(int a, int b) { double n = 0; for (int i = a; i <= b; i++) n += eighths[i]; return 100 * n / all; } double mean = 0; for (int i = 0; i <= 8; i++) mean += i * eighths[i] / 8.0 / all;
            Console.WriteLine($"{name}: overcast {P(7, 8):0} %, broken {P(5, 6):0}, scattered {P(1, 4):0}, clear {P(0, 0):0}; mean cover {100 * mean:0} %, sun left {100 * sun / all:0} %");
        }
    }
}
