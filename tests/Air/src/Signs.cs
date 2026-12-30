using System; using System.Linq; using System.Threading.Tasks; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>What people read in the sky without an instrument, and how often it is right. A strong sign has to save more than a quarter of the mistakes of somebody who only knows the climate. The ring and the mist are weak ones, as outdoors, and the handbook says so.</summary>
    static void Signs()
    {
        const int worlds = 40; const double W = .5; var g = new Ground(); var names = new[] { "ring around the sun, rain within a day", "wind from the side of the equator and a falling glass, rain within a day", "glass over 1022 and steady, dry for a day", "wind has turned to the side of the pole, dry within half a day", "ring around the sun and a falling glass, rain within a day", "mist at dawn under a clear sky, dry until the evening" };
        var said = new int[names.Length]; var right = new int[names.Length]; var usual = new int[names.Length]; var asked = new int[names.Length]; object gate = new();
        Parallel.For(0, worlds, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k =>
        {
            var sky = new Sky(World(5000 + k)); double z = At(sky.Globe, 45); const int n = 108 * 24; var c = new Cover[n + 48]; var m = new Mass[n + 48]; var e = new double[n + 48]; var s = new double[n + 48]; for (int i = 0; i < c.Length; i++) { double t = 500 + i / 24.0; m[i] = sky.At(Mid, z, t); c[i] = sky.Clouds(m[i], Mid, z, t, W, g); sky.Wind(m[i], t, 1, 0, out e[i], out s[i]); }
            bool Rain(int i, int hours) { for (int j = i + 1; j <= i + hours; j++) if (c[j].Rain > .05) return true; return false; }
            var a = new int[4, names.Length]; void Note(int which, bool sign, bool came) { a[2, which] += came ? 1 : 0; a[3, which]++; if (sign) { a[0, which]++; if (came) a[1, which]++; } }
            for (int i = 6; i < n; i++)
            {
                double t = 500 + i / 24.0, hour = t % 1 * 24, fell = m[i].Pressure.V - m[i - 6].Pressure.V; if (c[i].Rain > .02) continue;
                if (hour is > 8 and < 17) Note(0, Sky.Ring(c[i]) > .35, Rain(i, 24));
                Note(1, s[i] < -4 && fell < -2.5, Rain(i, 24)); Note(2, m[i].Pressure.V > 1022 && Math.Abs(fell) < 1.5, !Rain(i, 24)); Note(3, s[i] > 4 && s[i - 6] < 0 && fell > .5, !Rain(i + 12, 12));
                if (hour is > 8 and < 17) Note(4, Sky.Ring(c[i]) > .35 && fell < -1, Rain(i, 24)); if (hour is > 5.5 and < 6.6) Note(5, sky.Gap(m[i], t, W, c[i].Wet, c[i].Shade, g) < 1.25 && c[i].Deck < .15 && m[i].Sinking > .15 && Math.Sqrt(e[i] * e[i] + s[i] * s[i]) < 5, !Rain(i, 13));
            }
            lock (gate) for (int w = 0; w < names.Length; w++) { said[w] += a[0, w]; right[w] += a[1, w]; usual[w] += a[2, w]; asked[w] += a[3, w]; }
        });
        for (int w = 0; w < names.Length; w++) { double p = right[w] / (double)Math.Max(1, said[w]), q = usual[w] / (double)asked[w]; Check(said[w] > 60 && (w is 1 or 2 or 3 ? 1 - p < .72 * (1 - q) : p > q + .04), $"{names[w]}: right in {p:P0}, without looking {q:P0}, seen {said[w] / (double)asked[w]:P0} of the time"); }
    }
}
