using System; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent.Mechanics; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>Two windmills under the open sky, one with its axle along the wind and one across it. The low is moved so that the wind blows from the west and then from the south.</summary>
    void Mills(string[] a)
    {
        int x = (int)Spawn.X, z = (int)Spawn.Z, y = World.GetRainMapHeightAt(x, z) + 8; var got = new double[2, 2]; var kinds = new[] { "east", "north" }; var spots = new[] { new BlockPos(x, y, z, 0), new BlockPos(x + 12, y, z, 0) };
        for (int i = 0; i < 2; i++) { var b = sapi.World.SearchBlocks(new AssetLocation("game:windmillrotor-*-" + kinds[i])).FirstOrDefault() ?? sapi.World.SearchBlocks(new AssetLocation("game:windmillrotor-" + kinds[i])).FirstOrDefault(); if (b == null) { Check(false, "there is a windmill facing " + kinds[i]); return; } World.SetBlock(b.Id, spots[i]); }
        for (int k = 0; k < 2; k++)
        {
            // South of the low the wind is westerly, east of it southerly.
            double far = 2100; Only(new[] { new Whirl { X = Spawn.X - (k == 1 ? far : 0), Z = Spawn.Z - (k == 0 ? far : 0), Born = Now - 45, Life = 100, Depth = -25, Size = 420, Pole = -1 } });
            for (int i = 0; i < 2; i++) { var m = World.GetBlockEntity(spots[i]).GetBehavior<BEBehaviorWindmillRotor>(); typeof(BEBehaviorWindmillRotor).GetMethod("CheckWindSpeed", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, new object[] { 1f }); got[k, i] = (double)typeof(BEBehaviorWindmillRotor).GetField("windSpeed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(m); }
        }
        Check(got[0, 0] > 2 * got[0, 1] && got[1, 1] > 2 * got[1, 0], $"in a west wind the mill facing east works with {N(got[0, 0], "0.00")} and the one facing north with {N(got[0, 1], "0.00")}, in a south wind {N(got[1, 0], "0.00")} and {N(got[1, 1], "0.00")}"); foreach (var s in spots) World.SetBlock(0, s); Only(null);
    }
}
