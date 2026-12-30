using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.Datastructures; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.API.Config; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    static double Wet(IntDataMap2D m, int i, int j) => (m.GetUnpaddedInt(i, j) >> 8 & 255) / 255.0;
    /// <summary>The climate of land that nobody has seen, at latitudes from the equator to the far north. climate on|off</summary>
    void NewClimate(string[] a)
    {
        bool on = a[0] == "on"; var g = Weather.Server.Sky.Globe; var r = new Random(8); var lats = new[] { 3.0, 27, 47 }; var sums = new double[3]; int each = 24, todo = each * 3, dry = 0; double step = g.Degrees(Spawn.Z).Z; Later("climate");
        for (int k = 0; k < 3; k++) for (int n = 0; n < each; n++)
        {
            int at = k, x = (int)(Spawn.X + (r.NextDouble() - .5) * 90000) / 32, z = (int)(Spawn.Z + (lats[k] - g.Degrees(Spawn.Z).V) / step) / 32;
            sapi.WorldManager.PeekChunkColumn(x, z, new ChunkPeekOptions { UntilPass = EnumWorldGenPass.Terrain, OnGenerated = cols =>
            {
                double v = 0; var m = cols[new Vec2i(x, z)][0].MapChunk.MapRegion.ClimateMap; for (int i = 0; i < m.InnerSize; i++) for (int j = 0; j < m.InnerSize; j++) v += Wet(m, i, j); v /= m.InnerSize * m.InnerSize; sums[at] += v / each; if (at == 1 && v < .3) dry++; if (--todo > 0) return;
                string saw = $"rain in the climate is {N(sums[0], "0.00")} at 3 degrees, {N(sums[1], "0.00")} at 27 and {N(sums[2], "0.00")} at 47, {dry} of {each} regions at 27 degrees are dry";
                if (on) Check(sums[0] > .6 && sums[1] < .3 && sums[2] is > .35 and < .65 && dry > each * .7, "new land has its deserts under the highs: " + saw); else Check(Math.Abs(sums[0] - sums[1]) < .15 && dry < each * .5, "with the setting off the game's own dice are back: " + saw); Finish();
            } });
        }
    }

    /// <summary>First run: a world without the new climate, made to look like one from an older game. Second run: the same world with it. What was there must not change, and next to it the climate must not jump.</summary>
    void OldLand(string[] a)
    {
        string file = Path.Combine(GamePaths.DataPath, "oldland.txt"); var save = sapi.WorldManager.SaveGame; int region = sapi.WorldManager.RegionSize; int cx = (int)Spawn.X / 32, cz = (int)Spawn.Z / 32;
        if (a[0] == "1")
        {
            // Only what lies more than two chunks inside is certain to be there, so the regions are written down as they are.
            var lines = sapi.WorldManager.AllLoadedMapRegions.Select(p => { var pos = sapi.WorldManager.MapRegionPosFromIndex2D(p.Key); p.Value.GetType().GetField("worldgenVersion").SetValue(p.Value, 1); p.Value.DirtyForSaving = true; return $"{pos.X} {pos.Z} {string.Join(",", p.Value.ClimateMap.Data)}"; }).ToArray();
            File.WriteAllLines(file, lines); save.WorldConfiguration.SetBool(NewLand.Setting, true); save.GetType().GetField("CreatedGameVersion").SetValue(save, "1.21.0"); Check(lines.Length > 0, $"wrote down {lines.Length} regions"); return;
        }
        var were = File.ReadAllLines(file).Select(l => l.Split(' ')).ToDictionary(p => (int.Parse(p[0]), int.Parse(p[1])), p => p[2].Split(',').Select(int.Parse).ToArray()); Later("oldland"); var seen = new List<(int, int)>(were.Keys); int x0 = seen.Min(k => k.Item1), x1 = seen.Max(k => k.Item1), z0 = seen.Min(k => k.Item2), z1 = seen.Max(k => k.Item2);
        // New chunks in the corners of the old regions and in the land around them.
        int ax = (x0 - 1) * region / 32, bx = (x1 + 2) * region / 32 - 1, az = (z0 - 1) * region / 32, bz = (z1 + 2) * region / 32 - 1; var spots = new List<Vec2i>(); for (int rx = x0 - 1; rx <= x1 + 1; rx++) for (int rz = z0 - 1; rz <= z1 + 1; rz++) spots.Add(new Vec2i(rx * region / 32 + 3, rz * region / 32 + 12)); int left = spots.Count;
        void Loaded()
        {
            int same = 0, fresh = 0, changed = 0; double jump = 0, own = 0; foreach (var (k, was) in were) { var m = sapi.WorldManager.GetMapRegion(k.Item1, k.Item2); if (m != null && m.ClimateMap.Data.SequenceEqual(was) && m.GetModdata(NewLand.Mark) == null) same++; }
            for (int rx = x0 - 1; rx <= x1 + 1; rx++) for (int rz = z0 - 1; rz <= z1 + 1; rz++)
            {
                var m = sapi.WorldManager.GetMapRegion(rx, rz); if (m == null) continue; if (!were.ContainsKey((rx, rz))) { fresh++; if (m.GetModdata(NewLand.Mark) != null) changed++; }
                foreach (var (dx, dz) in new[] { (1, 0), (0, 1) }) { var n = sapi.WorldManager.GetMapRegion(rx + dx, rz + dz); if (n == null) continue; int e = m.ClimateMap.InnerSize - 1; for (int i = 0; i <= e; i++) { double d = dx == 1 ? Math.Abs(Wet(m.ClimateMap, e, i) - Wet(n.ClimateMap, 0, i)) : Math.Abs(Wet(m.ClimateMap, i, e) - Wet(n.ClimateMap, i, 0)); if (were.ContainsKey((rx, rz)) && were.ContainsKey((rx + dx, rz + dz))) own = Math.Max(own, d); else jump = Math.Max(jump, d); } }
            }
            Check(same == were.Count, $"the climate of land that was there is the same in {same} of {were.Count} regions, also where the game makes them again"); Check(fresh > 0 && changed == fresh, $"the new climate is in {changed} of {fresh} new regions around it"); Check(jump < Math.Max(.09, own * 1.6), $"no jump at the border: at most {N(jump, "0.000")} from one square to the next, {N(own, "0.000")} within the old land"); Finish();
        }
        foreach (var s in spots) sapi.WorldManager.LoadChunkColumnPriority(s.X, s.Y, new ChunkLoadOptions { OnLoaded = () => { if (--left == 0) Loaded(); } });
    }
}
