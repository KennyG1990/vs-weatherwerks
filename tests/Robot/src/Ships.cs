using System; using System.Collections.Generic; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>With Atlas Core beside it: the sea takes its waves from this wind, wherever it comes from.</summary>
    void Ships(string[] a)
    {
        var atlas = sapi.ModLoader.Systems.FirstOrDefault(s => s.GetType().Name == "AtlasPhysicsModSystem" && s.GetType().GetField("seaWindX", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null); if (atlas == null) { Check(false, "Atlas Core is there"); return; }
        Later("ships"); double Sea(string f) => Convert.ToDouble(atlas.GetType().GetField(f, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(atlas)); var turns = new Queue<(double, double, string)>(new[] { (2100.0, 0.0, "east of the low"), (0.0, -2100.0, "north of it"), (-2100.0, 0.0, "west of it"), (0.0, 2100.0, "south of it") }); int right = 0; string saw = "";
        void Next()
        {
            if (turns.Count == 0) { Check(right == 4, "the waves run with the wind on all four sides of a low:" + saw); Only(null); Finish(); return; }
            var (dx, dz, name) = turns.Dequeue(); Only(new[] { new Whirl { X = Spawn.X - dx, Z = Spawn.Z - dz, Born = Now - 45, Life = 100, Depth = -25, Size = 420, Pole = -1 } });
            sapi.Event.RegisterCallback(_ => { var w = World.GetWindSpeedAt(new Vec3d(Spawn.X, World.GetRainMapHeightAt((int)Spawn.X, (int)Spawn.Z) + 2, Spawn.Z)); double x = Sea("seaWindX"), z = Sea("seaWindZ"), s = Math.Sqrt(x * x + z * z), cos = s < .01 ? 0 : (x * w.X + z * w.Z) / s / Math.Sqrt(w.X * w.X + w.Z * w.Z); if (cos > .97) right++; saw += $" {name} {N(s)} m/s, {N(Math.Acos(Math.Min(1, cos)) * 180 / Math.PI, "0")} degrees apart;"; Next(); }, 6000);
        }
        Next();
    }

    /// <summary>One of each instrument, a night of play, and the world is saved with them.</summary>
    void Leave(string[] a)
    {
        int x = (int)Spawn.X, z = (int)Spawn.Z, y = World.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)) + 1, i = 0; foreach (string code in new[] { "barometer-north", "thermometer-north", "hygrometer-north", "windvane", "windsock" }) { var b = sapi.World.GetBlock(new AssetLocation("weatherwerks", code)); Check(b != null, code + " is there"); if (b != null) World.SetBlock(b.Id, new BlockPos(x + i++, y, z, 0)); }
        sapi.World.Calendar.Add(14); Check(sapi.World.GridRecipes.Count(r => r.Output?.ResolvedItemStack?.Collectible?.Code.Domain == "weatherwerks") >= 5, "each has its recipe");
    }
}
