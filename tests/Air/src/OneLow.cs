using System; using System.Linq; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>One low by itself crosses the world: the first step of the epic.</summary>
    static void OneLow()
    {
        foreach (bool north in new[] { true, false })
        {
            var globe = World(); double z = north ? Mid : 487000 + 75000; string half = north ? "north" : "south"; double lat = globe.Degrees(z).V; Check(north ? lat > 40 && lat < 50 : lat < -40 && lat > -50, $"{half}: latitude is {lat:0}");
            var low = new Whirl { X = Mid, Z = z, Speed = 5000, Born = 9, Life = 2, Depth = -25, Size = 420, Contrast = 0, Pole = north ? -1 : 1 }; var sky = new Sky(globe) { Only = new[] { low }, NoBelts = true };
            double t = 9.9, mx = low.Middle(t), far = 420 / globe.KmPerBlock;
            // Four vanes around it, near the ground and high up. Against the clock in the north, with it in the south, and near the ground leaning in.
            foreach (var (name, above, inFrom, inTo) in new[] { ("near the ground", 0.0, 15.0, 50.0), ("20 blocks up", 20.0, 5.0, 35.0), ("100 blocks up", 100.0, -3.0, 6.0) })
            {
                bool ok = true; string saw = "";
                foreach (var (dx, dz, dir) in new[] { (far, 0.0, 0.0), (0.0, -far, 270.0), (-far, 0.0, 180.0), (0.0, far, 90.0) })
                {
                    var m = sky.At(mx + dx, z + dz, t); sky.Wind(m, t, above, 0, out double e, out double s); double round = north ? dir : (dir + 180) % 360, b = Bearing(e, s), lean = (b - round + 540) % 360 - 180, inwards = north ? -lean : lean;
                    ok &= inwards > inFrom && inwards < inTo; saw += $" {b:0}({inwards:0})";
                }
                Check(ok, $"{half}: wind goes round the low {name}, leaning in {inFrom} to {inTo} degrees:{saw}");
            }
            // Back to the wind, the low is on the left in the north.
            bool left = true; for (int i = 0; i < 12; i++) { double an = i * Math.PI / 6, dx = far * Math.Cos(an), dz = far * Math.Sin(an); var m = sky.At(mx + dx, z + dz, t); sky.Wind(m, t, 10, 0, out double e, out double s); double side = e * -dz - s * -dx; left &= north ? side < 0 : side > 0; }
            Check(left, $"{half}: back to the wind, the low is on the {(north ? "left" : "right")}, at twelve places");
            // The glass falls as it comes and rises as it goes.
            var glass = Enumerable.Range(0, 41).Select(i => 9.05 + i * .045).Select(q => (q, p: sky.At(low.X + 5000, z, q).Pressure.V)).ToArray(); var least = glass.MinBy(g => g.p); int k = Array.IndexOf(glass, least);
            Check(k > 5 && k < 35 && glass.Take(k).Zip(glass.Skip(1), (p, n) => n.p <= p.p + 1e-9).All(o => o) && glass.Skip(k).Zip(glass.Skip(k + 1), (p, n) => n.p >= p.p - 1e-9).All(o => o), $"{half}: the glass falls to {least.p:0} and rises again");
            var deep = sky.At(mx, z - far, t); sky.Wind(deep, t, 100, 0, out double we, out double ws); double g = (sky.At(mx, z - far - 5, t).Pressure.V - sky.At(mx, z - far + 5, t).Pressure.V) / 10 * 100 / (globe.KmPerBlock * 1000), by = Math.Abs(g / 1.22 / (1.4584e-4 * Math.Sin(globe.Degrees(z - far).V * Math.PI / 180))), v = Math.Sqrt(we * we + ws * ws);
            Check(Math.Abs(v / by - 1) < .12, $"{half}: high up the wind is what the slope of the pressure gives by the book: {v:0.0} m/s, book {by:0.0}");
        }
    }
}
