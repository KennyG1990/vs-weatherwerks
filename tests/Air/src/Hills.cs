using System; using System.Diagnostics; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Made-up land, looked at in squares of 32 as the game's own height map is.</summary>
    sealed class Relief : IHeights
    {
        public Func<double, double, double> High; public Func<int, int, bool> Known = (_, _) => true; public bool Guess = true; public int Asked;
        public double Top(int x, int z, out bool sure) { Asked++; sure = Known(x, z); if (!sure) return Guess ? 0 : double.NaN; double sum = 0; for (int i = 4; i < 32; i += 8) for (int j = 4; j < 32; j += 8) sum += High(x * 32 + i, z * 32 + j); return Math.Max(0, sum / 16); }
    }

    /// <summary>What hills do to the wind. All places are compared with a plain in the same weather, one block above the ground.</summary>
    static void HillsAndValleys()
    {
        var globe = World(); double z48 = At(globe, 48), plain = 0; var sky = new Sky(globe) { NoBelts = true }; var m = new Mass { Pressure = new Slope(1013, .0024, 0), Degrees = globe.Degrees(z48) };
        double Speed(double above) { sky.Wind(m, 300, above, 0, out double e, out double s); return Math.Sqrt(e * e + s * s); } plain = Speed(1);
        double Hidden(Hills h, double x, double z, double y, double turn = 0) => h.At(x, z).Hidden(y, Math.Cos(turn), Math.Sin(turn));
        double Of(Hills h, Relief r, double x, double up, double z = 0, double turn = 0) { double y = Math.Max(0, r.High(x, z)) + up; return Speed(h.At(x, z).Above(y)) * (1 - Hills.Takes * Hidden(h, x, z, y, turn)) / plain; }
        (Relief, Hills) Of2(Func<double, double, double> high) { var r = new Relief { High = high }; return (r, new Hills(r)); } string P(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); bool In(double v, double a, double b) => v >= a && v <= b;

        // ---- the ground holds the wind back wherever the ground is, not only at the coast
        string said = ""; bool all = true; foreach (double high in new[] { 0.0, 25, 60 }) { var (r, h) = Of2((_, _) => high); double low = Of(h, r, 7, 1), up = Of(h, r, 7, 21); all &= In(low / up, .4, .8) && Math.Abs(low - 1) < .01; said += $" {P(low / up)} at {high}"; } Check(all, "at the ground there is this much of the wind of 20 blocks higher, on plains so many blocks above the sea:" + said);

        // ---- a ridge across the wind, 40 high
        var (ridge, a) = Of2((x, _) => 40 * Math.Exp(-x * x / 6400)); double top = Of(a, ridge, 0, 1), foot = Of(a, ridge, 130, 1), far2 = Of(a, ridge, 200, 1), far3 = Of(a, ridge, 300, 1), far4 = Of(a, ridge, 450, 1);
        Check(In(top, 1.5, 2) && In(foot, .4, .55), $"a hill 40 high has {P(top)} times the wind of the plain on its top and {P(foot)} at the foot behind it"); Check(foot < far2 && far2 < far3 && far3 < far4 && far4 > .97, $"and 200, 300 and 450 blocks behind the top it is {P(far2)}, {P(far3)} and {P(far4)}, back to all of it");
        Check(Of(a, ridge, -300, 1) > .97 && Of(a, ridge, -130, 1) > .85, $"on the side of the wind nothing is taken away: {P(Of(a, ridge, -300, 1))} and {P(Of(a, ridge, -130, 1))}"); Check(Hidden(a, 130, 0, ridge.High(130, 0) + 45) == 0 && Hidden(a, 130, 0, ridge.High(130, 0) + 20) < .4, "whoever stands or flies higher than the shadow has all of the wind");
        var (low12, b) = Of2((x, z) => 12 * Math.Exp(-(x * x + z * z) / 3600)); Check(In(Of(b, low12, 0, 1), 1.3, 1.8) && Of(b, low12, 80, 1) > .85, $"a low hill, 12 high, has {P(Of(b, low12, 0, 1))} on its top and hardly any calm behind it, {P(Of(b, low12, 80, 1))}");

        // ---- a valley across the wind, and a ship under a coast
        var (valley, c) = Of2((x, _) => 40 - 30 / (1 + Math.Pow(x / 90, 6))); double near = Of(c, valley, -50, 1), middle = Of(c, valley, 0, 1), other = Of(c, valley, 50, 1); Check(near < middle && middle < other && other < .9, $"in a valley 30 deep it is calmest under the slope that the wind comes over: {P(near)}, {P(middle)}, {P(other)}");
        // A gorge 50 deep. The higher the tower, the more wind it has, down on the floor as well. From above the land around alone it would be the same up to 27 blocks.
        var (gorge, deepest) = Of2((x, _) => 60 - 50 / (1 + Math.Pow(x / 48, 6))); double Tower(double up) => Speed(deepest.At(0, 0).Above(10 + up)) / plain; Check(In(Tower(2), .85, 1.05) && Tower(10) > 1.1 * Tower(2) && Tower(20) > 1.1 * Tower(10) && Tower(30) > 1.05 * Tower(20) && Tower(30) < Speed(30) / plain, $"on the floor of a gorge 50 deep a tower has {P(Tower(2))} of the wind at 2 blocks, {P(Tower(10))} at 10, {P(Tower(20))} at 20 and {P(Tower(30))} at 30, on a plain {P(Speed(30) / plain)}");
        bool back = true; foreach (var h in new[] { a, deepest }) for (int x = -300; x <= 300; x += 25) { var at = h.At(x, 0); back &= Math.Abs(at.Above(at.Level(2)) - 2) < 1e-9; } Check(back, "two blocks above the ground are two blocks, on the hill, beside it and in the gorge");
        var (coast, d) = Of2((x, _) => 20 / (1 + Math.Exp(Math.Clamp(x / 6, -50, 50)))); double sea = Speed(3) / plain, close = Of(d, coast, 40, 3) / sea, off = Of(d, coast, 200, 3) / sea, mast = Of(d, coast, 40, 15); Check(close < .6 && off > .97 && mast > sea, $"a ship 40 blocks off a coast 20 high has {P(close)} of the wind of the open sea, at 200 blocks {P(off)}, and its masthead {P(mast / sea)}");

        // ---- the same from every side, and no jolts
        var (round, e) = Of2((x, z) => 40 * Math.Exp(-(x * x + z * z) / 6400)); double least = 9, most = 0; for (int i = 0; i < 72; i++) { double turn = i * Math.PI / 36, v = Of(e, round, 130 * Math.Cos(turn), 1, 130 * Math.Sin(turn), turn); least = Math.Min(least, v); most = Math.Max(most, v); } Check(most - least < .08, $"behind a round hill it is as calm from every side: {P(least)} to {P(most)}");
        double Walk(Relief r, Hills h) { double worst = 0, last = double.NaN; for (int x = -500; x < 700; x++) { double v = Of(h, r, x + .5, 1, 3.5); if (!double.IsNaN(last)) worst = Math.Max(worst, Math.Abs(v - last)); last = v; } return worst; }
        double step = Math.Max(Walk(ridge, a), Walk(round, e)), veer = 0, was = double.NaN; for (int i = 0; i <= 360; i++) { double v = Of(e, round, 90.5, 1, 40.5, i * Math.PI / 180); if (!double.IsNaN(was)) veer = Math.Max(veer, Math.Abs(v - was)); was = v; } Check(step < .05 && veer < .05, $"nobody feels a jolt: at most {P(step)} from one block to the next, {P(veer)} when the wind turns by a degree");

        // ---- where the land is not known, and when it gets known
        var none = new Hills(new Relief { Known = (_, _) => false, Guess = false }); Check(none.At(5, 5).Land == 0 && Hidden(none, 5, 5, 1) == 0, "where nobody knows the land it is open and level");
        long clock = 1; bool there = false; var late = new Relief { High = (x, _) => 40 * Math.Exp(-x * x / 6400), Known = (x, _) => there || x > 2 }; var g = new Hills(late, () => clock); double before = Hidden(g, 250, 0, 1); there = true; clock += 30000; double soon = Hidden(g, 250, 0, 1); clock += 60000; double after = Hidden(g, 250, 0, 1);
        Check(before == 0 && soon == 0 && Math.Abs(after - Hidden(a, 250, 0, 1)) < 1e-6 && after > .3, $"a guess about land upwind is looked up again after a minute: {P(before)}, then {P(after)}");
        // ---- the tables: twenty players far apart, asked in turn
        var (flat, f) = Of2((x, z) => 10 + 10 * Math.Sin(x / 90) * Math.Cos(z / 70)); double sum = 0; void Round() { for (int i = 0; i < 20; i++) sum += Hidden(f, i * 7919 * 131 % 1000000, i * 104729 * 17 % 1000000, 5, i); } Round(); int once = f.Made, looks = flat.Asked; for (int i = 0; i < 100; i++) Round(); Check(once == 80 && f.Made == 80 && flat.Asked == looks, $"twenty places far apart keep what was worked out for them: {once} points at first, {f.Made} after a hundred rounds");
        double Best(int n, Action<int> what) { for (int i = 0; i < 5000; i++) what(i); double ns = 1e9; for (int k = 0; k < 6; k++) { var w = Stopwatch.StartNew(); for (int i = 0; i < n; i++) what(i + k * n); ns = Math.Min(ns, w.Elapsed.TotalMilliseconds * 1e6 / n); } return ns; }
        double known = Best(200000, i => { var at = f.At(i % 300, i % 170); sum += at.Land + at.Hidden(5, 1, .3); }), fresh = Best(2000, i => { var at = f.At(50000 + i * 64L % 400000, 3000 + i / 6000 * 64); sum += at.Land + at.Hidden(5, 1, .3); }); if (sum == 42) Console.WriteLine();
        Check(known < 200 && fresh < 20000, $"a question more costs {known:0} ns, one in land that nobody asked about before {fresh / 1000:0.0} microseconds for its four points");
    }
}
