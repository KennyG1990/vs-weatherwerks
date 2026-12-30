using System; using System.Collections.Generic; using System.Linq; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Open sea everywhere, or a sea that ends at a straight coast with land to the west of it.</summary>
    sealed class Ocean : ILand { public double Coast = double.NegativeInfinity; public void At(double x, double z, out double top, out double water) { water = double.IsInfinity(Coast) ? 1 : Sums.Step(x - Coast, -64, 64); top = water > .5 ? -20 : 8; } }

    /// <summary>Storms over warm seas: where and when they come, how strong they are, and what is inside.</summary>
    static void Typhoon()
    {
        var globe = World(); var sea = new Sky(globe) { Land = new Ocean() }; double year = 108;
        (double v, double p, double rain, double e, double s) Here(Sky sky, double x, double z, double t) { var m = sky.At(x, z, t); sky.Wind(m, t, 1, 1, out double e, out double s); return (Math.Sqrt(e * e + s * s), m.Pressure.V, sky.Clouds(m, x, z, t, .6, default).Rain, e, s); }
        // How often a place gets 25 m/s and more under less than 998 hPa, which no other weather does so near the equator, and in which part of the year. Passages, not hours.
        (double each, double winter, double most) Often(Sky sky, double lat, double x0 = 0, double wide = 1e6)
        {
            double z = At(globe, lat), most = 0; int n = 0, cold = 0, places = 60; for (int i = 0; i < places; i++) { double x = x0 + (i + .5) * wide / places, last = -9; for (double t = 200; t < 200 + 3 * year; t += .05) { var h = Here(sky, x, z, t); if (h.v < 25 || h.p > 998) continue; most = Math.Max(most, h.v); if (t - last > 1) { n++; if (globe.Summer(t, lat) < -.3) cold++; } last = t; } }
            return (n / (3.0 * places), n == 0 ? 0 : (double)cold / n, most);
        }
        var five = new (double each, double winter, double most)[5]; System.Threading.Tasks.Parallel.For(0, 5, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Threads }, i => five[i] = i switch { 0 => Often(sea, 20), 1 => Often(sea, -20), 2 => Often(sea, 3), 3 => Often(new Sky(globe), 20), _ => Often(new Sky(globe) { Land = new Ocean { Coast = 2e6 } }, 20) }); var (warm, south, middle, none, inland) = (five[0], five[1], five[2], five[3], five[4]);
        Check(warm.each is > .5 and < 3 && south.each is > .5 and < 3, $"a place in a warm sea has {warm.each:0.0} typhoons a year at 20 degrees north and {south.each:0.0} at 20 south, up to {warm.most:0} m/s"); Check(warm.winter < .1, $"{100 * warm.winter:0} % of them in winter");
        Check(middle.each == 0 && none.each == 0 && inland.each == 0, $"none at the equator ({middle.each:0.0}), none without a sea ({none.each:0.0}) and none over land ({inland.each:0.0})");
        double Tropic(double lat) { double z = At(globe, lat), dead = 0; for (int i = 0; i < 40000; i++) { double x = i * 25.0, t = 200 + i * .0081; var m = sea.At(x, z, t); if (m.Pressure.V < 960) dead++; } return dead; } Check(Tropic(52) < 40, "and none of them reaches 52 degrees");

        // The strongest moment of three years: what is inside.
        double bx = 0, bz = 0, bt = 0, low = 2000; for (double t = 200; t < 200 + 2 * year; t += .5) for (double lat = 14; lat < 27; lat += 2.5) for (double x = 0; x < 1e6; x += 900) { double p = sea.At(x, At(globe, lat), t).Pressure.V; if (p < low) { low = p; bx = x; bz = At(globe, lat); bt = t; } }
        for (double step = 400; step > 1; step *= .6) for (int k = 0; k < 6; k++) { foreach (var (dx, dz) in new[] { (step, 0.0), (-step, 0), (0, step), (0, -step) }) { double p = sea.At(bx + dx, bz + dz, bt).Pressure.V; if (p < low) { low = p; bx += dx; bz += dz; break; } } }
        double km = globe.KmPerBlock, around = 0, top = 0, at = 0, wall = 0, spin = 0; for (int a = 0; a < 16; a++) around += Here(sea, bx + 5500 * Math.Cos(a * Math.PI / 8), bz + 5500 * Math.Sin(a * Math.PI / 8), bt).p / 16; Check(low is > 880 and < 965, $"the deepest of two years has {low:0} hPa in the middle, {around:0} far around");
        for (double r = 2; r < 200; r += 2) { double v = 0, w = 0; for (int a = 0; a < 16; a++) { double c = Math.Cos(a * Math.PI / 8), d = Math.Sin(a * Math.PI / 8); var h = Here(sea, bx + r / km * c, bz + r / km * d, bt); v += h.v / 16; w += h.rain / 16; if (r == 60) spin += (c * h.s - d * h.e) / 16; } if (v > top) { top = v; at = r; } wall = Math.Max(wall, w); }
        var eye = Here(sea, bx, bz, bt); double rule = 6.3 * Math.Sqrt(around - low); Check(Math.Abs(top / rule - 1) < .2, $"the wind around it is {top:0} m/s, the rule from the pressure says {rule:0}"); Check(at is > 30 and < 65, $"strongest {at:0} km from the middle"); Check(eye.v < 10 && eye.rain < .05 && wall > .8, $"the eye is calm ({eye.v:0} m/s) and dry, around it pours");
        // Also over a wet land, at every hour. And who asks where it is gets the same middle, and which way it turns.
        double cloudy = 0, wetEye = 0; var mid = sea.At(bx, bz, bt); var under = sea.Under(mid, bx, bz, bt); for (double climate = 0; climate <= 1; climate += .1) for (int hour = -2; hour <= 2; hour++) { var c = sea.Clouds(mid, bx, bz, bt + hour / 240.0, climate, under); cloudy = Math.Max(cloudy, Math.Max(c.Deck, c.Tower)); wetEye = Math.Max(wetEye, Math.Max(c.Rain, c.Thunder)); } Check(cloudy < .05 && wetEye == 0, $"over dry and over wet land the eye stays open, {100 * cloudy:0} % cloud at most");
        double said = sea.Nearest(bx + 900, bz - 400, bt, out double te, out double ts); Check(Math.Abs(te + 900) < 60 && Math.Abs(ts - 400) < 60 && Math.Abs(said / top - 1) < .1, $"asked from elsewhere its middle is {Math.Sqrt((te + 900) * (te + 900) + (ts - 400) * (ts - 400)):0} blocks from there, with {said:0} m/s"); Check(sea.Nearest(bx, At(globe, 60), bt, out _, out _) == 0, "far from any there is none to tell");
        double turn = globe.Degrees(bz).V > 0 ? -1 : 1; Check(spin * turn > 25, $"it turns {(turn < 0 ? "against" : "with")} the clock on this half");
        // A ship in its way: the glass falls ahead of the wind, and after the eye the wind comes from the other side.
        double early = 0; for (double t = bt - 1; t < bt; t += .01) { var h = Here(sea, bx, bz, t); if (h.p < around - 4) { early = bt - t; break; } } var before = Here(sea, bx, bz, bt - .025); var after = Here(sea, bx, bz, bt + .025); double cos = (before.e * after.e + before.s * after.s) / before.v / after.v; Check(early > .1, $"the pressure begins to fall {early * 24:0} hours before the eye comes"); Check(cos < -.5, "after the eye the wind blows from the other side");

        // Over land it starves. The same storms, with land from where each is at that moment on to the west.
        double keeps = 0; int seen = 0; for (double t = 200; t < 200 + 3 * year && seen < 8; t += 1.5) for (double x = 0; x < 1e6; x += 2500)
        {
            double z = At(globe, 17), p = sea.At(x, z, t).Pressure.V; if (p > 975) continue; var cut = new Sky(globe) { Land = new Ocean { Coast = x + 100 } }; double where = 0; double Deep(Sky s, double when) { double d = 2000; for (double lat = 10; lat < 36; lat += .8) for (double q = x - 9000; q < x + 3000; q += 300) { double p1 = s.At(q, At(globe, lat), when).Pressure.V; if (p1 < d) { d = p1; where = q; } } return 1010 - d; }
            if (Deep(cut, t) < .75 * Deep(sea, t)) continue;          // one that came from the land side was never born there
            double open = Deep(sea, t + .55); if (where > x - 600) continue;          // and one that turned back to the sea does not count
            keeps += Deep(cut, t + .55) / open; seen++; t += 6; break;
        }
        Check(seen > 4 && keeps / seen is > .02 and < .3, $"a day over land takes {100 - 100 * keeps / Math.Max(1, seen):0} % of its depth, seen in {seen}");

        // No jumps in it, and the rain of the year at a warm coast stays close to its climate.
        double jump = 0; for (int i = 0; i < 100000; i++) { double x = bx + 6000 * Math.Sin(i * .0137), z = bz + 6000 * Math.Cos(i * .0071), t = bt + .8 * Math.Sin(i * .00053); double p = sea.At(x, z, t).Pressure.V; jump = Math.Max(jump, Math.Max(Math.Abs(sea.At(x + 1, z, t).Pressure.V - p), Math.Abs(sea.At(x, z, t + .0001).Pressure.V - p))); } Check(jump < 1.2, $"no jumps in the pressure, at most {jump:0.00} hPa in a block or nine seconds");
        double Rain(Sky sky) { double sum = 0; int n = 0; for (int i = 0; i < 40; i++) for (double t = 200; t < 200 + 2 * year; t += .11) { sum += Here(sky, i * 25000, At(globe, 20), t).rain; n++; } return sum / n; } double wet = Rain(sea), dry = Rain(new Sky(globe)); Check(wet / dry is > 1 and < 1.25, $"typhoons bring {100 * (wet / dry - 1):0} % more rain in a year at 20 degrees");
    }
}
