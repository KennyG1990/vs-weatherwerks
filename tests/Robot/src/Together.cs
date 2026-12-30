using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Reflection;
using HarmonyLib; using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    // Every way into the weather that the game and the other mods use, timed from outside on the game's own thread.
    static readonly (double sum, int goes, double most, int with, int broke)[] parts = new (double, int, double, int, int)[3]; static int over;
    static double clock, start; static long calls; static int deep, main;
    static void Before() { if (Environment.CurrentManagedThreadId != main) return; if (deep++ == 0) start = Cpu.Now; }
    static void After() { if (Environment.CurrentManagedThreadId != main) return; if (--deep == 0) { clock += Cpu.Now - start; calls++; } }

    /// <summary>All mods of the family in one server, twenty places far apart, each with a field and a mill. First the game's own weather, then this one, then this one with a typhoon and a tornado over a place full of players. What the game's thread spends on weather in a thirtieth of a second, which is a tick. A computer that is too busy makes fewer ticks, but a storm and a field go by the clock.</summary>
    void Together(string[] _)
    {
        Later("together"); main = Environment.CurrentManagedThreadId; var spots = new List<Vec3d>(); for (int i = 0; i < 20; i++) spots.Add(new Vec3d(Spawn.X + (i % 5 - 2) * 3000, 5, Spawn.Z + (i / 5 - 2) * 3000)); int left = spots.Count * 9; var h = new Harmony("robot-together");
        void Go()
        {
            foreach (var (t, m) in new[] { (typeof(WeatherSystemBase), "Event_OnGetWindSpeed"), (typeof(WeatherDataReader), "GetWindSpeed"), (typeof(WeatherSystemBase), "GetRainCloudness"), (typeof(ModTemperature), "Event_OnGetClimate"), (typeof(WeatherDataReader), "GetPrecType"), (typeof(WeatherSystemServer), "OnServerGameTick") })
                h.Patch(AccessTools.Method(t, m), new HarmonyMethod(typeof(Robot).GetMethod(nameof(Before), BindingFlags.NonPublic | BindingFlags.Static)) { priority = 10000 }, finalizer: new HarmonyMethod(typeof(Robot).GetMethod(nameof(After), BindingFlags.NonPublic | BindingFlags.Static)) { priority = -10000 });
            int earth = Block("game:soil-medium-none"), soil = Block("game:farmland-moist-medium"),          // new farmland asks for all the weather it has missed, so what is planted anew stands on plain soil
                 crop = Block("game:crop-rye-5"), rotor = sapi.World.Blocks.FirstOrDefault(b => b.Code?.Path.StartsWith("windmillrotor") == true)?.Id ?? 0; int fields = 0, mills = 0;
            foreach (var s in spots) { int x = (int)s.X, z = (int)s.Z, y = World.GetRainMapHeightAt(x, z) + 1; for (int i = 0; i < 8; i++) for (int j = 0; j < 8; j++) { World.SetBlock(soil, new BlockPos(x + i, y - 1, z + j, 0)); World.SetBlock(crop, new BlockPos(x + i, y, z + j, 0)); fields++; } if (rotor != 0) { World.SetBlock(rotor, new BlockPos(x - 6, y + 6, z, 0)); mills++; } }
            var keep = Weather.Server; int ticks = 0; long listener = sapi.Event.RegisterGameTickListener(_ => ticks++, 1); var said = new List<(double ms, double calls)>(); double forces = 0, most = 0; long blow = 0; var center = spots[7];
            void Phase(int k)
            {
                Weather.Server = k == 0 ? null : keep; keep.Forget(); if (k == 2) { Only(Array.Empty<Whirl>()); OnlyTyphoon(center.X, center.Z - 300, 65); OnlyTwist(center.X, center.Z, 88, 20); int beat = 0; blow = sapi.Event.RegisterGameTickListener(_ => { var w = keep.Sky.OnlyTwister; if (beat % 30 == 0) for (int i = -20; i < 20; i += 2) for (int j = -20; j < 20; j++) { int gx = (int)center.X + i, gz = (int)center.Z + j, gy = World.GetRainMapHeightAt(gx, gz); if (World.GetBlock(new BlockPos(gx, gy, gz, 0)).Id != crop) { World.SetBlock(earth, new BlockPos(gx, gy, gz, 0)); World.SetBlock(crop, new BlockPos(gx, gy + 1, gz, 0)); } } double ms = 0; void Part(int n, Action go) { int took = keep.Tornado.Took + keep.Force.Took; double t = Cpu.Now; go(); t = Cpu.Now - t; ms += t; parts[n].sum += t; parts[n].goes++; took = keep.Tornado.Took + keep.Force.Took - took; parts[n].broke += took; if (t > parts[n].most) { parts[n].most = t; parts[n].with = took; } } Part(0, () => keep.Tornado.Throw(w, .1f)); beat++; Part(1, () => keep.Tornado.Tear(w, Weather.Server.Now)); if (beat % 5 < 2) Part(2, () => keep.Force.Look(center.X, center.Z, 50, 16)); forces += ms; most = Math.Max(most, ms); if (ms > 1) over++; }, 100); }
                sapi.Event.RegisterCallback(_ => { clock = calls = 0; ticks = 0; forces = most = 0; over = 0; Array.Clear(parts); double beside = keep.Beside; long winds = keep.Winds; var took = Stopwatch.StartNew(); sapi.Event.RegisterCallback(_ =>
                {
                    double all = took.Elapsed.TotalSeconds * 30, ms = clock / all, side = (keep.Beside - beside) / all, storm = forces / all; Say($"phase {k}: {N(ms, "0.0000")} ms a tick in {calls} questions, beside the game {N(side, "0.0000")}, storm {N(storm, "0.0000")} (longest {N(most, "0.00")}), {N(ticks / took.Elapsed.TotalSeconds)} ticks a second, {N(clock * 1000 / Math.Max(1, calls), "0.0")} microseconds a question, the wind asked for {N((keep.Winds - winds) / all)} times a tick"); said.Add((ms + side + storm, calls));
                    if (k == 2) for (int i = 0; i < 3; i++) Say($"  {new[] { "throwing", "tearing", "storm" }[i]}: {parts[i].goes} goes of {N(parts[i].sum / Math.Max(1, parts[i].goes), "0.000")} ms, {parts[i].broke} blocks, the longest {N(parts[i].most, "0.00")} with {parts[i].with} blocks" + (i == 2 ? $"; {over} times more than 1 ms at once" : ""));
                    if (k < 2) { Phase(k + 1); return; } sapi.Event.UnregisterGameTickListener(listener); sapi.Event.UnregisterGameTickListener(blow); h.UnpatchAll("robot-together"); OnlyTyphoon(0, 0, 0); OnlyTwist(0, 0, 0, 0); Only(null); Weather.Server = keep;
                    Check(sapi.ModLoader.Mods.Count() >= 9, "mods: " + string.Join(", ", sapi.ModLoader.Mods.Select(m => m.Info.ModID))); string taken = string.Join(", ", sapi.World.Blocks.Where(b => b?.Code != null && b.Code.Domain is not ("game" or "survival" or "creative") && b is not BlockCrop && !b.Code.Path.StartsWith("sapling-") && b.BlockMaterial != EnumBlockMaterial.Leaves && (Force.Holds(b, 3) > 0 || Tornado.Loose(b, 3) > 0)).Select(b => b.Code.ToString()).Take(8)); Check(taken == "", "a storm takes nothing of the other mods but crops, saplings and leaves " + taken); Check(said[1].ms < .05, $"{fields} fields and {mills} mills at 20 places: {N(said[1].ms, "0.0000")} ms a tick, the limit is 0.05; the game's own weather {N(said[0].ms, "0.0000")}"); Check(said[2].ms < .05 && most < 3, $"with a typhoon and a tornado {N(said[2].ms, "0.0000")}, the longest single go {N(most, "0.00")} ms"); Finish();
                }, 20000); }, 4000);
            }
            // Fields that were just made catch up first. That is not what a server does all day.
            sapi.Event.RegisterCallback(_ => Phase(0), 25000);
        }
        foreach (var s in spots) for (int i = 0; i < 9; i++) sapi.WorldManager.LoadChunkColumnPriority((int)s.X / 32 + i % 3 - 1, (int)s.Z / 32 + i / 3 - 1, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => { if (--left == 0) sapi.Event.RegisterCallback(_ => Go(), 1000); } });
    }
}
