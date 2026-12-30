using System; using System.Diagnostics; using System.Linq; using HarmonyLib;
using Vintagestory.API.Common; using Vintagestory.API.Datastructures; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent; using WeatherWerks;

public sealed partial class Robot
{
    /// <summary>
    /// Forty hours of snowfall and the thaw after it on a field of 32 by 32 blocks. They are written into the record of the region as if the weather had done it, and the game's own round lays the snow.
    /// Once hour by hour, once all at a time as on land that was not loaded, and once with the three heights the game has by itself.
    /// </summary>
    void Deep(string[] a)
    {
        Later("deep"); var ws = sapi.ModLoader.GetModSystem<WeatherSystemServer>(); var sim = (WeatherSimulationSnowAccum)AccessTools.Field(typeof(WeatherSystemServer), "snowSimSnowAccu").GetValue(ws); sim.ProcessChunks = false; int cx = (int)Spawn.X / 32 + 40, cz = (int)Spawn.Z / 32;
        void Go()
        {
            int size = sapi.WorldManager.RegionSize; var region = ws.getOrCreateWeatherSimForRegion(cx * 32 / size, cz * 32 / size); var mc = (IServerMapChunk)sapi.WorldManager.GetMapChunk(cx, cz); var at = new Vec2i(cx, cz); var ba = (IBulkBlockAccessor)AccessTools.Field(typeof(WeatherSimulationSnowAccum), "ba").GetValue(sim);
            var look = AccessTools.Method(typeof(WeatherSimulationSnowAccum), "GetSnowUpdate"); var lay = AccessTools.Method(typeof(WeatherSimulationSnowAccum), "processBlockUpdates"); double hour = Math.Max(region.LastUpdateTotalHours, sapi.World.Calendar.TotalHours) + 1; long looked = 0, laid = 0; int looks = 0, changes = 0;
            void Hours(int n, float each) { for (int i = 0; i < n; i++) { var map = new FloatDataMap3D(2, 2, 2); Array.Fill(map.Data, each); lock (WeatherSimulationRegion.snowAccumSnapshotLock) region.SnowAccumSnapshots.Add(new SnowAccumSnapshot { TotalHours = ++hour, SnowAccumulationByRegionCorner = map, Checks = 1 }); } }
            void Round() { long t = Stopwatch.GetTimestamp(); var u = (UpdateSnowLayerChunk)look.Invoke(sim, new object[] { region, mc, at, null }); long half = Stopwatch.GetTimestamp(); looked += half - t; looks++; if (u == null) return; lay.Invoke(sim, new object[] { mc, u, ba }); ba.Commit(); laid += Stopwatch.GetTimestamp() - half; changes += u.SetBlocks.Count; }
            void Fall(int n, float each) { for (int i = 0; i < n; i++) { Hours(1, each); Round(); } } void Fresh() { looked = laid = 0; looks = changes = 0; } double Ms(long t) => t * 1000.0 / Stopwatch.Frequency;
            int[] Lies() { var h = new int[9]; for (int i = 0; i < 1024; i++) { int x = cx * 32 + i % 32, z = cz * 32 + i / 32, y = World.GetRainMapHeightAt(x, z); h[Math.Max(Of(x, y, z), Of(x, y + 1, z))]++; } return h; }
            int Of(int x, int y, int z) { var b = World.GetBlock(new BlockPos(x, y, z, 0)); return b.BlockMaterial == EnumBlockMaterial.Snow ? (int)b.GetSnowLevel(null) : 0; } string All(int[] h) => string.Join(" ", h);
            BlockPos On(int dx, int dz) { int x = cx * 32 + dx, z = cz * 32 + dz; return new BlockPos(x, World.GetRainMapHeightAt(x, z) + 1, z, 0); }

            Hours(60, -1); Round(); int[] bare = Lies(); Check(bare[0] == 1024, $"the field is bare before it begins, columns with 0 to 8 layers: {All(bare)}");
            var tuft = On(5, 5); World.SetBlock(sapi.World.GetBlock(new AssetLocation("tallgrass-medium-free")).Id, tuft); string Tuft() => World.GetBlock(tuft).Code.Path; var built = On(9, 9); World.SetBlock(sapi.World.GetBlock(new AssetLocation("snowblock")).Id, built); int Built() => Of(built.X, built.Y, built.Z);
            // The first hours are for the compiler.
            Fall(5, .3f); Fresh(); Fall(35, .3f); int[] deep = Lies(); double one = Ms(laid) / Math.Max(1, changes), glance = Ms(looked) / looks; Check(deep[7] >= 1000 && deep[8] == 0, $"after forty hours of heavy snowfall seven layers lie on {deep[7]} of 1024 columns: {All(deep)}"); Check(Tuft() == "tallgrass-medium-snow3", $"tall grass wears its three layers: {Tuft()}"); Check(Built() == 7, $"a full block of snow that somebody built has {Built()} eighths left");
            // Twenty players far apart, all in snow, with 256 blocks of view: eight more changes for each column in a year of 108 days.
            double tick = 20 * 17 * 17 * 1024 * 8 / (108.0 * 48 * 60 * 30) * one; Check(changes > 3000 && tick < .005, $"{changes} changed blocks at {N(one * 1000, "0.00")} thousandths of a millisecond each, {N(tick, "0.0000")} ms a tick over a year with twenty places in snow, limit 0.005");
            Fall(30, -.34f); int[] gone = Lies(); Check(gone[0] == 1024 && Tuft() == "tallgrass-medium-free", $"after the thaw nothing lies: {All(gone)}, and the grass is there: {Tuft()}");
            // Land that was bare owes a layer first, so it can come back with six and gets the seventh with the next snow.
            Hours(40, .3f); Round(); int[] late = Lies(); Hours(40, -.34f); Round(); int[] lateGone = Lies(); Check(late[6] + late[7] >= 1000 && lateGone[0] == 1024, $"the same on land that was not loaded meanwhile: {All(late)}, after the thaw {All(lateGone)}");
            // The setting, and with it what the game does by itself.
            var full = ws.GeneralConfig; var config = sapi.World.Config; string was = config.GetString("weatherwerksSnow"); config.SetString("weatherwerksSnow", "thin"); var three = new WeatherSystemConfig { SnowLayerBlockCodes = Enumerable.Range(1, 3).Select(i => new AssetLocation("snowlayer-" + i)).ToArray() }; AccessTools.Method(typeof(WeatherSystemConfig), "Init").Invoke(three, new object[] { sapi.World }); 
            // A world that says nothing about it has the snow of the game.
            config.RemoveAttribute("weatherwerksSnow"); var plain = new WeatherSystemConfig { SnowLayerBlockCodes = three.SnowLayerBlockCodes.Take(3).ToArray() }; AccessTools.Method(typeof(WeatherSystemConfig), "Init").Invoke(plain, new object[] { sapi.World }); if (was != null) config.SetString("weatherwerksSnow", was); Check(was == "deep" && plain.SnowLayerBlocks.Count == 3, $"deep snow has to be chosen: a world that says nothing has {plain.SnowLayerBlocks.Count} heights");
            ws.GeneralConfig = three; World.SetBlock(sapi.World.GetBlock(new AssetLocation("snowblock")).Id, built); Fresh(); Fall(40, .3f); int[] thin = Lies(); double other = Ms(looked) / looks; Check(full.SnowLayerBlocks.Count == 7 && thin[3] >= 1000 && thin.Skip(4).Sum() == 0, $"with the setting thin three layers lie: {All(thin)}, a built block has {Built()} eighths left"); Say($"one look at the columns of a chunk, beside the game's thread: {N(glance, "0.000")} ms with seven heights, {N(other, "0.000")} ms with three");
            Fall(30, -.34f); ws.GeneralConfig = full; sim.ProcessChunks = true; Finish();
        }
        // What the game has begun for this field is through by then.
        sapi.WorldManager.LoadChunkColumnPriority(cx, cz, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => sapi.Event.RegisterCallback(_ => { try { Go(); } catch (Exception e) { Say("FAIL deep broke off: " + e); bad++; Finish(); } }, 3000) });
    }
}
