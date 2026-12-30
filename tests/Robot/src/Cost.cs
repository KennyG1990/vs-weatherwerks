using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent; using WeatherWerks;

public sealed partial class Robot
{
    /// <summary>The game's own turn of the weather on the server, which the mod takes over.</summary>
    static Action<float> TurnOf(WeatherSystemServer ws) => (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), ws, typeof(WeatherSystemServer).GetMethod("OnServerGameTick", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));

    /// <summary>Twenty players far apart: twenty places with the land around them loaded. The game's own work on the weather against ours, five hours of play, and what one question costs.</summary>
    void CostOf(string[] a)
    {
        Later("cost"); var spots = new List<Vec3d>(); for (int i = 0; i < 20; i++) spots.Add(new Vec3d(Spawn.X + (i % 5 - 2) * 9000, 5, Spawn.Z + (i / 5 - 2) * 9000)); int left = spots.Count * 9;
        void Go()
        {
            var ws = sapi.ModLoader.GetModSystem<WeatherSystemServer>(); var tick = TurnOf(ws); int regions = sapi.WorldManager.AllLoadedMapRegions.Count; var keep = Weather.Server;
            // The game calls five times a second. A day lasts 48 minutes.
            (double mean, double most) Work(int calls) { double sum = 0, most = 0; var w = new Stopwatch(); for (int i = 0; i < calls; i++) { sapi.World.Calendar.Add(.2f / 120); w.Restart(); tick(.2f); double ms = w.Elapsed.TotalMilliseconds; sum += ms; most = Math.Max(most, ms); } return (sum / calls / 6, most); }
            double Ask(Action<Vec3d> what) { var r = new Random(2); var w = Stopwatch.StartNew(); int n = 0; while (w.ElapsedMilliseconds < 700) { var s = spots[n / 200 % 20]; what(new Vec3d(s.X + r.Next(60), 6 + r.Next(3), s.Z + r.Next(60))); n++; if (n % 200 == 0) sapi.World.Calendar.Add(.001f); } return w.Elapsed.TotalMilliseconds * 1000 / n; }
            Work(300); keep.Settle(); double beside = keep.Beside; var mine = Work(3000); keep.Settle(); beside = (keep.Beside - beside) / 3000 / 6; Weather.Server = null; Work(100); var own = Work(1000); double windOwn = Ask(p => World.GetWindSpeedAt(p)), airOwn = Ask(p => World.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.NowValues)); Weather.Server = keep; double wind = Ask(p => World.GetWindSpeedAt(p)), air = Ask(p => World.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.NowValues));
            Check(regions >= 60, $"{regions} regions are loaded around 20 places"); Check(mine.mean + beside < .05, $"the weather costs {N(mine.mean, "0.0000")} ms a tick and {N(beside, "0.0000")} on a thread beside the game, the limit is 0.05; the game's own takes {N(own.mean, "0.0000")}. The longest single one took {N(mine.most, "0.00")} ms, the game's own {N(own.most, "0.00")}"); Check(mine.mean + beside < own.mean, "that is less than without the mod");
            Check(wind < 12 && air < 12, $"one question for the wind takes {N(wind, "0.00")} microseconds (own {N(windOwn, "0.00")}), one for temperature and rain {N(air, "0.00")} (own {N(airOwn, "0.00")})"); Finish();
        }
        foreach (var s in spots) for (int i = 0; i < 9; i++) sapi.WorldManager.LoadChunkColumnPriority((int)s.X / 32 + (i % 3 - 1) * 16, (int)s.Z / 32 + (i / 3 - 1) * 16, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => { if (--left == 0) Go(); } });
    }
}
