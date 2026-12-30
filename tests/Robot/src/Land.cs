using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Threading.Tasks;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    string busy;
    /// <summary>For parts that wait for something. They say themselves when they are done.</summary>
    void Later(string part) => busy = part;
    void Finish() { string p = busy; busy = null; Say($"DONE {p} {(bad == 0 ? "ALL PASS" : bad + " FAILED")}"); }

    /// <summary>The coarse map against the land itself: columns that the game makes for this one look, 60 km across, while the map is being asked for other places from another thread.</summary>
    void LandTrue(string[] a)
    {
        if (Weather.Server.Sky.Land is not LandMap.Server map) { Check(false, "there is a map of the land"); return; }
        int want = a.Length > 0 ? int.Parse(a[0]) : 100, got = 0, formRight = 0, forms = 0, seaRight = 0; var r = new Random(5); var tops = new List<(double said, double real)>(); Later("land"); bool on = true; long pieces = 0; double ms = 0;
        Task.Run(() => { var q = new Random(6); var w = Stopwatch.StartNew(); while (on) { map.At(Spawn.X + (q.NextDouble() - .5) * 4e5, Spawn.Z + (q.NextDouble() - .5) * 4e5, out _, out _); pieces++; ms = w.Elapsed.TotalMilliseconds; } });
        void Next()
        {
            if (got == want)
            {
                on = false; double ms1 = tops.Average(t => t.said), mr = tops.Average(t => t.real), cov = tops.Sum(t => (t.said - ms1) * (t.real - mr)), vs = tops.Sum(t => (t.said - ms1) * (t.said - ms1)), vr = tops.Sum(t => (t.real - mr) * (t.real - mr)), corr = cov / Math.Sqrt(vs * vr), off = tops.Average(t => Math.Abs(t.said - t.real));
                Check(formRight == forms, $"the landform is the one that the game chose at {formRight} of {forms} points, while the map was asked for {pieces} other places"); Check(corr > .75, $"altitude agrees with the land at {want} places from {N(tops.Min(t => t.real), "0")} to {N(tops.Max(t => t.real), "0")} blocks above the sea: match {N(corr, "0.00")}, off by {N(off)} blocks on average, {N(ms1 - mr)} in sum");
                Check(seaRight >= want * .9, $"sea and land are told apart at {seaRight} of {want} places"); Say($"a piece of 4096 blocks takes {N(ms / Math.Max(1, pieces))} ms to work out"); Finish(); return;
            }
            // The middle of a square of the map: four chunks around it make the average.
            int cx = (int)((Spawn.X + (r.NextDouble() - .5) * 60000) / 128) * 4, cz = (int)((Spawn.Z + (r.NextDouble() - .5) * 60000) / 128) * 4; double sum = 0; int n = 0, left = 4;
            for (int i = 0; i < 4; i++)
            {
                int x = cx + 1 + (i & 1) * 2, z = cz + 1 + (i >> 1) * 2;
                sapi.WorldManager.PeekChunkColumn(x, z, new ChunkPeekOptions { UntilPass = EnumWorldGenPass.Terrain, OnGenerated = cols =>
                {
                    var c = cols[new Vec2i(x, z)]; var mc = c[0].MapChunk; foreach (ushort y in mc.WorldGenTerrainHeightMap) { sum += y - sapi.World.SeaLevel; n++; }
                    var lf = mc.MapRegion.LandformMap; int px = 512 / lf.InnerSize; for (int k = 0; k < 4; k++) { int bx = x * 32 + (k & 1) * 16, bz = z * 32 + (k >> 1) * 16; forms++; if (lf.GetUnpaddedInt(bx % 512 / px, bz % 512 / px) == map.Landform(bx, bz)) formRight++; }
                    if (--left > 0) return; map.At(cx * 32 + 64, cz * 32 + 64, out double top, out double water); double real = sum / n; tops.Add((top, real)); if (real < -1 == top < 0 || Math.Abs(real) < 6) seaRight++; got++; sapi.Event.EnqueueMainThreadTask(Next, "wt");
                } });
            }
        }
        Next();
    }
}
