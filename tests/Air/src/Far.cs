using System; using System.Diagnostics; using System.Linq; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>The list of storms at sea that other mods ask for, for the swell that runs ahead of a storm.</summary>
    static void Far()
    {
        var globe = World(); double z0 = At(globe, 20), day = 300; var list = new FarStorm[8];
        Sky One(double strongest, ILand land) => new(globe) { NoBelts = true, Land = land, Only = Array.Empty<Whirl>(), OnlyStorm = strongest <= 0 ? null : new Typhoon { X = Mid, Z = z0, Born = day - 500, Life = 1000, Pole = -Globe.Half(globe.Degrees(z0)) }.Hold(strongest) };
        var one = One(60, new Ocean()); int n = one.Storms(Mid + 5000, z0, day, 8000, list); Check(n == 1 && Math.Abs(list[0].X - Mid) < 1 && Math.Abs(list[0].Z - z0) < 1, $"a typhoon 1000 km away is in the list, {n} in it, and in the right place");
        Check(list[0].Wind is > 50 and < 66, $"its wind is {list[0].Wind:0} m/s, given were 60"); Check(list[0].Wide * globe.KmPerBlock is > 200 and < 600, $"it blows a gale up to {list[0].Wide * globe.KmPerBlock:0} km from the middle");
        Check(one.Storms(Mid + 9000, z0, day, 8000, list) == 0, "one that is further away than asked for is not"); Check(One(60, new Ocean { Coast = Mid + 5000 }).Storms(Mid + 7000, z0, day, 8000, list) == 0, "nor one over land"); Check(One(0, new Ocean()).Storms(Mid, z0, day, 8000, list) == 0 && One(12, new Ocean()).Storms(Mid, z0, day, 8000, list) == 0, "none without a storm, and none in a breeze");

        // The world as it is: wherever a typhoon is found by its pressure, somebody 2000 km to the side finds it in the list, and it goes where the list says.
        var sea = new Sky(globe) { Land = new Ocean() }; int seen = 0, listed = 0, goes = 0; double off = 0; var later = new FarStorm[8];
        for (double t = 200; t < 200 + 108 && seen < 30; t += 1.5) for (double x = 0; x < 1e6; x += 900)
        {
            double z = At(globe, 21), p = sea.At(x, z, t).Pressure.V; if (p > 965) continue; seen++; n = sea.Storms(x, z - 10000, t, 14000, list); var near = list.Take(n).OrderBy(s => Math.Abs(s.X - x) + Math.Abs(s.Z - z)).FirstOrDefault(); if (n == 0 || Math.Abs(near.X - x) + Math.Abs(near.Z - z) > 900) continue; listed++;
            n = sea.Storms(x, z - 10000, t + .1, 14000, later); var then = later.Take(n).OrderBy(s => Math.Abs(s.X - near.X) + Math.Abs(s.Z - near.Z)).FirstOrDefault(); double d = Math.Abs(near.X + .1 * near.East - then.X) + Math.Abs(near.Z + .1 * near.South - then.Z); off = Math.Max(off, d); if (d < 40) goes++; break;
        }
        Check(seen > 5 && listed == seen, $"of {seen} typhoons found by their pressure {listed} are in the list from 2000 km away"); Check(goes == listed, $"after a tenth of a day they are where the list said, {off:0} blocks off at most");

        // Lows of the winter count as well, and what the list says of their wind is what blows there.
        int hours = 0, any = 0; double worst = 0; for (double t = 200; t < 308; t += .5) { double z = At(globe, 48); n = sea.Storms(Mid, z, t, 8000, list); if (globe.Summer(t, 48) > -.3) continue; hours++; if (n > 0) any++; for (int i = 0; i < n; i++) { double v = 0; for (double r = 500; r < 4000; r += 250) for (int a = 0; a < 16; a++) { double px = list[i].X + r * Math.Cos(a * Math.PI / 8), pz = list[i].Z + r * Math.Sin(a * Math.PI / 8); sea.Wind(sea.At(px, pz, t), t, 0, 1, out double e, out double s); v = Math.Max(v, Math.Sqrt(e * e + s * s)); } worst = Math.Max(worst, v / list[i].Wind); } }
        Check((double)any / hours is > .1 and < .95, $"in winter somebody at 48 degrees has a storm within 1600 km {100.0 * any / hours:0} % of the time"); Check(worst < 1.6, $"nowhere around one it blows more than {worst:0.0} times what the list says");
        var clock = Stopwatch.StartNew(); const int asks = 2000; for (int i = 0; i < asks; i++) sea.Storms(Mid + i * 37 % 9000, At(globe, 15 + i % 40), 250 + i * .0005, 15000, list); double each = clock.Elapsed.TotalMilliseconds * 1000 / asks; Check(each < 300, $"a question 3000 km around costs {each:0} millionths of a second");
    }
}
