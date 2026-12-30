using System; using System.Collections.Generic; using System.Linq; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Made-up land: a range from north to south, or a coast from north to south with the sea in the west.</summary>
    sealed class Ridge : ILand { public double X, Top = 90, Wide = 260; public void At(double x, double z, out double top, out double water) { double d = (x - X) / Wide; top = 8 + Top * Math.Exp(-d * d); water = 0; } }
    sealed class Shore : ILand { public double X; public void At(double x, double z, out double top, out double water) { water = 1 - Sums.Step(x - X, -64, 64); top = water > .5 ? -20 : 8; } }

    static void Land()
    {
        // ---- windward and lee over a year
        double Year(Sky sky, double x, double z, double w) { double sum = 0; int n = 0; for (double t = .02; t < 108; t += 1 / 16.0) { var m = sky.At(x, z, t); sum += sky.Clouds(m, x, z, t, w, sky.Under(m, x, z, t)).Rain; n++; } return sum / n; }
        double Z(double lat) => 487000 + 50000 * (1 - lat / 90); var globe = World(); double wettest = 0, evens = 0; int ok = 0;
        foreach (double x in new[] { Mid, Mid + 30000, Mid + 61000, Mid - 44000 })
        {
            var sky = new Sky(globe) { Land = new Ridge { X = x } }; var flat = new Sky(globe); double west = Year(sky, x - 220, Z(47), .5), east = Year(sky, x + 260, Z(47), .5), plain = (Year(flat, x - 220, Z(47), .5) + Year(flat, x + 260, Z(47), .5)) / 2;
            if (west > 1.35 * east) ok++; wettest += west / plain; evens += east / plain;
        }
        Check(ok == 4, $"in the westerlies the western side of a range is wetter, at {ok} of 4 ranges: {25 * wettest:0} % of the rain of flat land against {25 * evens:0} % on the eastern side"); Check(wettest / 4 is > 1.15 and < 1.9 && evens / 4 is > .35 and < .85, "neither side strays far from what the climate has");
        var trade = new Sky(globe) { Land = new Ridge { X = Mid } }; double tw = Year(trade, Mid - 260, Z(16), .6), te = Year(trade, Mid + 220, Z(16), .6); Check(te > 1.25 * tw, $"in the trade winds it is the eastern side: {te / tw:0.0} times as much as in the west");
        // ---- and at one moment, with the wind turned round
        double Side(double dir, double at) { var s = new Sky(globe) { NoBelts = true, Land = new Ridge { X = Mid } }; var m = new Mass { Pressure = new Slope(1008, 0, dir * .004), Degrees = globe.Degrees(Mid), Lift = .4 }; return s.Under(m, Mid + at, Mid, 40.5).Climb; }
        double a = Side(1, -220), b = Side(1, 260), c = Side(-1, -220), d = Side(-1, 260); Check(a > .3 && b < -.3 && c < -.3 && d > .3, $"the wind climbs on one side and sinks on the other ({a:0.0}, {b:0.0}), and the sides change with the wind ({c:0.0}, {d:0.0})");

        // ---- breezes on a coast
        var shore = new Sky(globe) { NoBelts = true, Land = new Shore { X = Mid } }; double Breeze(double hour, double at, double slope, double shade) { var m = new Mass { Pressure = new Slope(1024, 0, slope), Degrees = globe.Degrees(Mid) }; double t = 50 + hour / 24; var g = shore.Under(m, Mid + at, Mid, t); shore.Wind(m, g, shade, t, 2, out double e, out _); shore.Wind(m, t, 2, g.Water, out double e0, out _); return e - e0; }
        int turns = 0; double before = Breeze(0, 60, .0002, 0), strongest = 0, weakest = 0; for (double h = .25; h <= 24; h += .25) { double now = Breeze(h % 24, 60, .0002, 0); if (now * before < 0) turns++; if (now != 0) before = now; strongest = Math.Max(strongest, now); weakest = Math.Min(weakest, now); }
        Check(turns == 2 && strongest is > 3 and < 7 && weakest is < -1 and > -4, $"on a fair day with little wind the coast makes its own: {strongest:0.0} m/s from the sea in the afternoon, {-weakest:0.0} from the land before dawn, {turns} turns in 24 hours");
        Check(Breeze(15, 60, .006, .9) < .3 && Math.Abs(Breeze(15, 1200, .0002, 0)) < .05, $"no breeze in a storm ({Breeze(15, 60, .006, .9):0.0} m/s) and none far inland ({Breeze(15, 1200, .0002, 0):0.0})");

        // ---- up and down
        var fair = new Sky(globe) { NoBelts = true }; var air = new Mass { Pressure = new Slope(1022, 0, .0003), Degrees = globe.Degrees(Mid) }; double gap0 = 11;
        (double mean, double most, double least) Air(double hour, double above, Cover cover) { double sum = 0, hi = -9, lo = 9; int n = 0; for (double x = 0; x < 2700; x += 9) for (double z = 0; z < 2700; z += 9) { double v = fair.Up(air, cover, default, gap0, Mid + x, Mid + z, 50 + hour / 24, above); sum += v; hi = Math.Max(hi, v); lo = Math.Min(lo, v); n++; } return (sum / n, hi, lo); }
        var noon = Air(14, 22, default); var night = Air(2, 22, default); var over = Air(14, 80, default); Check(noon.most is > 1 and < 5 && noon.least is < -.1 and > -1.5 && Math.Abs(noon.mean) < .06, $"on a sunny afternoon the air rises at up to {noon.most:0.0} m/s and sinks at {-noon.least:0.0} between, together {noon.mean:0.00}");
        Check(night.most < .02 && over.most < .02, "nothing rises by night, nor above the clouds"); Check(Air(14, 0, default).most == 0, "nothing goes through the ground");
        double storm = fair.Up(air, new Cover { Tower = 1, Thunder = 1, Rain = 0 }, default, 6, Mid, Mid, 50.6, 90), rain = fair.Up(air, new Cover { Tower = 1, Thunder = 1, Rain = 1 }, default, 6, Mid, Mid, 50.6, 40); Check(storm is > 5 and < 9 && rain < -1, $"under a thundercloud it goes up at {storm:0.0} m/s and comes down with the rain at {-rain:0.0}");
        var hill = new Sky(globe) { NoBelts = true, Land = new Ridge { X = Mid, Wide = 160, Top = 80 } }; var wind = new Mass { Pressure = new Slope(1010, 0, .003), Degrees = globe.Degrees(Mid) }; double Hang(double at) => hill.Up(wind, new Cover { Deck = 1 }, hill.Under(wind, Mid + at, Mid, 50), 8, Mid + at, Mid, 50, 25); Check(Hang(-110) is > .8 and < 5 && Hang(110) < -.8, $"wind on a slope goes up it at {Hang(-110):0.0} m/s and down behind it at {-Hang(110):0.0}");
    }
}
