using System; using System.Collections.Generic; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>The air that something flies in: pressure as on the barometer, water as on the hygrometer, both thinner further up. With "with" Atlas Core is there and asks for it, and a crate on the ground has the density that comes out by hand.</summary>
    void Airs(string[] a)
    {
        Later("airs"); bool with = a.Length > 0 && a[0] == "with"; var w = Weather.Server; int x = (int)Spawn.X / 64 * 64 + 32, z = (int)Spawn.Z / 64 * 64 + 32, sea = sapi.World.SeaLevel; var turns = new Queue<(string Name, double Depth)>(new[] { ("low", -25.0), ("high", 20) }); var dense = new List<double>();
        void Set(double depth) => Only(new[] { new Whirl { X = x, Z = z, Born = Now - 45, Life = 100, Depth = depth, Size = 420, Pole = -1 } });
        double Celsius(double y) => World.GetClimateAt(new BlockPos(x, (int)y, z, 0), EnumGetClimateMode.NowValues).Temperature;
        void Alone()
        {
            Set(-25); int floor = Math.Max(sea, World.GetRainMapHeightAt(x, z)); double t = Celsius(floor); w.Air(x, floor, z, out double p, out double e); double shown = w.Mass(x, z, Now).Pressure.V, humid = w.Humidity(x, z, Now, t); Check(Math.Abs(p - 100 * shown) < 1e-6 && p < 99500, $"a ship in a low is told {N(p / 100)} hPa, the barometer shows {N(shown)}"); Check(Math.Abs(e / Sky.Full(t) - humid) < .002, $"and {N(e, "0")} Pa of water, {N(100 * e / Sky.Full(t))} % of what air of {N(t)} degrees holds, the hygrometer shows {N(100 * humid)}");
            // A hot creature in the middle of the square warms who stands beside it, and not the air of every ship around.
            Breathes(x + .5, floor + .5, z + .5, 40, 30, 0, 0, 0, 4, 5); w.Forget(); double hot = Celsius(floor); w.Air(x + 25, floor, z, out _, out double beside); Breathes(); w.Forget(); Check(hot > t + 20 && Math.Abs(beside - e) < .01 * e, $"beside a hot creature it is {N(hot)} degrees and not {N(t)}, and a ship 25 blocks away is told {N(beside, "0")} Pa of water, {N(e, "0")} without it");
            double last = e, up40 = 0; bool falls = true, fits = true; for (int up = 1; up <= 120; up++) { w.Air(x, floor + up, z, out double q, out double v); falls &= v < last && q == p; fits &= v <= Sky.Full(Celsius(floor + up)) * 1.01; if (up == 40) up40 = v / e; last = v; } double cools = Celsius(floor) - Celsius(floor + 40); Check(falls && fits && up40 is > .55 and < .7 && cools is > 5.5 and < 7.2, $"40 blocks up {N(up40, "0.00")} of the water is left and it is {N(cools)} degrees colder, and nowhere is there more water than the air can hold");
            Set(20); w.Air(x, floor, z, out double high, out _); Check(high - p > 3500, $"in a high it is {N(high / 100)} hPa");
            // A hundred ships and balloons, each in a square of its own for the wind and for the water, asked once a second for a minute of play.
            var r = new Random(4); var at = Enumerable.Range(0, 100).Select(i => (x + (i % 10 - 5) * 64 + r.Next(-24, 24), z + (i / 10 - 5) * 64 + r.Next(-24, 24))).ToArray(); double sum = 0, best = 1e9; for (int k = 0; k < 4; k++) { double c = Cpu.Now; for (int s = 0; s < 60; s++) { sapi.World.Calendar.Add(1 / 120f); foreach (var (ax, az) in at) { w.Air(ax, floor + 60, az, out double q, out double v); sum += q + v; } } best = Math.Min(best, (Cpu.Now - c) / 60 / 30); } Check(best < .01 && sum > 0, $"a hundred things in the air at a hundred places cost {N(best, "0.0000")} ms a tick, 0.01 allowed, and most of that is the weather there, which the wind needs as well");
            if (with) { Check(Flying.Asked, "Atlas Core asks for the air"); Next(); } else { Check(!Flying.Asked, "without Atlas Core nobody asks, and nothing happens"); Only(null); Finish(); }
        }
        void Next()
        {
            var atlas = sapi.ModLoader.Systems.First(s => s.GetType().Name == "AtlasPhysicsModSystem"); if (turns.Count == 0) { Check(dense[1] / dense[0] > 1.02, $"air in the high is {N(100 * (dense[1] / dense[0] - 1))} % denser than in the low, so at the same heat a balloon lifts more"); Only(null); Finish(); return; }
            var (name, depth) = turns.Dequeue(); Set(depth); int gy = World.GetRainMapHeightAt(x, z) + 1; var from = new BlockPos(x, gy, z, 0); World.SetBlock(Block("game:planks-oak-ud"), from); dynamic api = ((dynamic)atlas).Api; dynamic crate = api.Assemble("crate in the weather", new[] { from.Copy() });
            sapi.Event.RegisterCallback(_ =>
            {
                try
                {
                    Vec3d at = crate.Position; double rho = crate.AirDensity, t = World.GetClimateAt(new BlockPos((int)at.X, (int)Math.Max(1, at.Y), (int)at.Z, 0), EnumGetClimateMode.NowValues).Temperature; w.Air(at.X, at.Y, at.Z, out double p, out double e); double hand = (p * Math.Exp(-(at.Y - sea) * 25 / 8400) - .378 * e) / (287.05 * (t + 273.15)), dry = 101325 * Math.Exp(-(at.Y - sea) * 25 / 8400) / (287.05 * (t + 273.15));
                    Check(Math.Abs(rho / hand - 1) < .003 && Math.Abs(rho / dry - 1) > .005, $"a crate in a {name} has air of {N(rho, "0.0000")} kg a cubic metre around it, by hand {N(hand, "0.0000")}, on a standard dry day {N(dry, "0.0000")}"); dense.Add(p / (287.05 * 288.15)); api.RemoveBody((Guid)crate.Id); Next();
                }
                catch (Exception ex) { Say("FAIL airs broke off: " + ex); bad++; Only(null); Finish(); }
            }, 2500);
        }
        sapi.WorldManager.LoadChunkColumnPriority(x / 32 - 7, z / 32 - 7, x / 32 + 7, z / 32 + 7, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => { try { Alone(); } catch (Exception ex) { Say("FAIL airs broke off: " + ex); bad++; Finish(); } } });
    }
}
