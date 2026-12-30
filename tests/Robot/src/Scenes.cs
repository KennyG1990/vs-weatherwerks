using System; using System.Linq;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using WeatherWerks; using WeatherWerks.Air;

/// <summary>Sets for pictures.</summary>
public sealed partial class Robot
{
    int Block(string code) => sapi.World.GetBlock(new AssetLocation(code))?.Id ?? 0;
    /// <summary>A wall with the three that hang, on the look-out, and the two that stand on poles beside it.</summary>
    void Show(string[] _)
    {
        var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; int x = (int)p.X, y = (int)p.Y, z = (int)p.Z, w = Block("game:planks-oak-ud"); for (int i = -3; i <= 3; i++) { World.SetBlock(w, new BlockPos(x + i, y - 1, z - 3, 0)); if (Math.Abs(i) < 2) for (int j = 0; j < 3; j++) World.SetBlock(w, new BlockPos(x + i, y + j, z - 3, 0)); }
        int k = -1; foreach (string s in new[] { "barometer", "thermometer", "hygrometer" }) { World.SetBlock(Block($"weatherwerks:{s}-north"), new BlockPos(x + k, y + 1, z - 2, 0)); k++; }
        World.SetBlock(Block("weatherwerks:windvane"), new BlockPos(x - 3, y, z - 3, 0)); World.SetBlock(Block("weatherwerks:windsock"), new BlockPos(x + 3, y, z - 3, 0)); Say("on show");
    }
    /// <summary>To a latitude, so many blocks east: goto lat east. Waits for the land there.</summary>
    void Goto(string[] a)
    {
        var v = D(a); var g = Weather.Server.Sky.Globe; var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)(Spawn.X + v[1]), z = (int)(Spawn.Z + (v[0] - g.Degrees(Spawn.Z).V) / g.Degrees(Spawn.Z).Z); Later("goto");
        sapi.WorldManager.LoadChunkColumnPriority((x - 48) / 32, (z - 48) / 32, (x + 48) / 32, (z + 48) / 32, new ChunkLoadOptions { OnLoaded = () => { int top = 0; for (int i = -20; i <= 20; i++) for (int j = -20; j <= 20; j++) top = Math.Max(top, World.GetRainMapHeightAt(x + i, z + j)); int planks = Block("game:planks-oak-ud"); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) World.SetBlock(planks, new BlockPos(x + i, top + 3, z + j, 0)); e.TeleportToDouble(x + .5, top + 4, z + .5); var c = World.GetClimateAt(new BlockPos(x, sapi.World.SeaLevel, z, 0), EnumGetClimateMode.WorldGenValues); Say($"at {N(v[0])} degrees, climate {N(c.Rainfall, "0.00")}, {N(c.Temperature)} C, standing at {top + 4}"); Finish(); } });
    }
}
