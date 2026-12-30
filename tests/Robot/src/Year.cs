using System; using System.Collections.Generic; using System.Linq;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>What crops live on: the temperature and rain of a year, asked from the game with the mod and without, at the same places.</summary>
    void YearHere(string[] a)
    {
        Later("year"); int places = 24, left = places; var r = new Random(12); var spots = new List<BlockPos>(); var g = Weather.Server.Sky.Globe; double step = g.Degrees(Spawn.Z).Z;
        void Go()
        {
            var keep = Weather.Server; double len = sapi.World.Calendar.DaysPerYear; double should = 0, offT = 0, mostT = 0, sumR = 0, ownR = 0; var saw = "";
            foreach (var p in spots)
            {
                double[] t = new double[2], w = new double[2]; int[] frost = new int[2]; int n = 0; for (double d = 1.05; d < 1 + 4 * len; d += .43) { n++; for (int k = 0; k < 2; k++) { Weather.Server = k == 0 ? keep : null; var c = World.GetClimateAt(p, EnumGetClimateMode.ForSuppliedDateValues, d); t[k] += c.Temperature; w[k] += c.Rainfall; if (c.Temperature < 0) frost[k]++; } } Weather.Server = keep;
                double dt = (t[0] - t[1]) / n; offT += Math.Abs(dt) / places; mostT = Math.Max(mostT, Math.Abs(dt)); sumR += w[0] / n; ownR += w[1] / n; double wet = World.GetClimateAt(p, EnumGetClimateMode.WorldGenValues).Rainfall; should += Sky.YearlyRain(wet); saw += $" {N(g.Degrees(p.Z).V, "0")} N {N(t[0] / n)}/{N(t[1] / n)} C, rain {N(w[0] / n, "0.000")}/{N(w[1] / n, "0.000")} for {N(wet, "0.00")} ({N(Sky.YearlyRain(wet), "0.000")}), frost {100 * frost[0] / n}/{100 * frost[1] / n} %;";
            }
            Check(offT < .8 && mostT < 1.6, $"the temperature of a year is within {N(offT)} degrees of the game's own, {N(mostT)} at most"); Check(sumR > .75 * ownR && sumR < 1.3 * ownR, $"together it rains {N(100 * sumR / ownR, "0")} % of what it does without the mod, and {N(100 * sumR / should, "0")} % of what such climates have on average (without the mod {N(100 * ownR / should, "0")})"); Say("with / without:" + saw); Finish();
        }
        // Far from the coast effects of one single place: eight places from the tropics to the north, in land made without the new climate.
        for (int i = 0; i < places; i++) { double lat = 6 + i * 2.4; int x = (int)(Spawn.X + (r.NextDouble() - .5) * 60000), z = (int)(Spawn.Z + (lat - g.Degrees(Spawn.Z).V) / step); spots.Add(new BlockPos(x, sapi.World.SeaLevel, z, 0)); sapi.WorldManager.LoadChunkColumnPriority(x / 32, z / 32, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => { if (--left == 0) Go(); } }); }
    }

    /// <summary>Snow in the record that the game lays its snow from: in the winter of the cold land, not in the tropics, and gone by summer.</summary>
    void SnowHere(string[] a)
    {
        Later("snow"); var g = Weather.Server.Sky.Globe; double step = g.Degrees(Spawn.Z).Z; int left = 2; var at = new[] { 58.0, 8.0 }.Select(lat => new BlockPos((int)Spawn.X + 3000, sapi.World.SeaLevel, (int)(Spawn.Z + (lat - g.Degrees(Spawn.Z).V) / step), 0)).ToArray();
        void Go()
        {
            var ws = sapi.ModLoader.GetModSystem<WeatherSystemServer>(); var cal = sapi.World.Calendar; int size = sapi.WorldManager.RegionSize; double year = cal.DaysPerYear;
            // Snow lies as long as more has come down than has thawed since.
            double Lies(BlockPos p, double from, double days) { double sum = 0; for (double h = from * 24; h < (from + days) * 24; h++) { var c = World.GetClimateAt(p, EnumGetClimateMode.ForSuppliedDate_TemperatureRainfallOnly, h / 24); sum += c.Temperature > 1.5 || c.Rainfall < .05 && c.Temperature > 0 ? -c.Temperature / 15 : c.Rainfall / 3; sum = Math.Clamp(sum, 0, 3.6); } return sum; }
            double cold = Lies(at[0], year, .16 * year), warm = Lies(at[1], year, .16 * year), summer = Lies(at[0], year, .55 * year); Check(cold > .3 && warm == 0 && summer == 0, $"at 58 degrees {N(cold)} layers lie at the end of February and {N(summer)} in July, {N(warm)} at 8 degrees");
            var region = ws.getOrCreateWeatherSimForRegion(at[0].X / size, at[0].Z / size); int before = region.SnowAccumSnapshots.Count(s => s != null); double was = region.LastUpdateTotalHours; cal.Add(30); var turn = TurnOf(ws); for (int i = 0; i < 80; i++) turn(.2f); Weather.Server.Settle(); Check(region.LastUpdateTotalHours > was + 28 && region.LastUpdateTotalHours <= cal.TotalHours, $"the record of every region is kept up: {N(region.LastUpdateTotalHours - was)} of 30 hours after eighty turns"); Finish();
        }
        foreach (var p in at) sapi.WorldManager.LoadChunkColumnPriority(p.X / 32, p.Z / 32, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => { if (--left == 0) Go(); } });
    }
}
