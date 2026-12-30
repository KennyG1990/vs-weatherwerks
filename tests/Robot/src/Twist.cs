using System; using System.Diagnostics; using System.Linq;
using Vintagestory.API.Common; using Vintagestory.API.Common.Entities; using Vintagestory.API.MathTools; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>A tornado and no other, at a place, that goes so many blocks a second to the east. It stands for a day of the game. Nothing takes it away.</summary>
    static void OnlyTwist(double x, double z, double top, double core, double speed = 0, bool spout = false)
    { foreach (var s in new[] { Weather.Server, Weather.Client }) if (s != null) { s.Sky.OnlyTwister = top <= 0 ? null : new Twister { X = x, Z = z, Mid = s.Now, Half = 1, Drift = speed * 2880, Top = top, Core = core, Side = Globe.Half(s.Sky.Globe.Degrees(z)), Spout = spout, Key = 1 }; s.Forget(); } }

    /// <summary>What a tornado tears and what it leaves, how it moves a body, and what that costs. Without a player.</summary>
    void Twist(string[] _)
    {
        var w = Weather.Server; int x = (int)Spawn.X, z = (int)Spawn.Z + 60, y = World.GetRainMapHeightAt(x, z) + 1; Later("twist");
        sapi.WorldManager.LoadChunkColumnPriority((x - 80) / 32, (z - 80) / 32, (x + 80) / 32, (z + 80) / 32, new Vintagestory.API.Server.ChunkLoadOptions { OnLoaded = () =>
        {
            int leaf = sapi.World.Blocks.First(b => b.Code?.Path.StartsWith("leaves-placed-oak") == true || b.Code?.Path.StartsWith("leaves-grown-oak") == true).Id, planks = Block("game:planks-oak-ud"), stone = Block("game:cobblestone-granite"); var kinds = new[] { leaf, planks, stone };
            for (int i = -24; i <= 24; i++) for (int j = -24; j <= 24; j++) World.SetBlock(kinds[((i + 60) / 2 + (j + 60) / 2) % 3], new BlockPos(x + i, y, z + j, 0)); double[] Left(int id, double from, double to) { int all = 0, there = 0; for (int i = -24; i <= 24; i++) for (int j = -24; j <= 24; j++) { double r = Math.Sqrt(i * i + j * j); if (r < from || r >= to || kinds[((i + 60) / 2 + (j + 60) / 2) % 3] != id) continue; all++; if (World.GetBlock(new BlockPos(x + i, y, z + j, 0)).Id == id) there++; } return new[] { (double)there / all, all }; }
            Only(Array.Empty<Whirl>()); OnlyTwist(x, z, 75, 8); var t = w.Sky.OnlyTwister; t.Where(w.Now, out double cx, out double cz); t.X -= cx - x; t.Z -= cz - z; w.Forget();
            double v = w.Strength(x + 8, y + 1, z) * 15, far = w.Strength(x + 130, y + 1, z) * 15; Check(v > 55 && far < 12, $"the world has {N(v)} m/s at its core and {N(far)} at 130 blocks"); Check(w.Up(x, y + 8, z) * 15 > 15, $"and {N(w.Up(x, y + 8, z) * 15)} m/s upwards in the middle"); Check(w.Force.Blows(x + 8, z) < 40, "the storm that covers the land does not count it");
            // Half a minute over one place is what a slow one gives.
            w.Tornado.Tear(t); int before = w.Tornado.Took; long c = Stopwatch.GetTimestamp(); for (int i = 0; i < 100; i++) w.Tornado.Tear(t); double ms = Stopwatch.GetElapsedTime(c).TotalMilliseconds; int took = w.Tornado.Took - before; double near = Left(leaf, 0, 12)[0], away = Left(leaf, 22, 34)[0], wood = Left(planks, 0, 34)[0], rock = Left(stone, 0, 34)[0];
            Check(near < .45 && away == 1 && wood == 1 && rock == 1, $"half a minute leaves {near:P0} of the leaves within 12 blocks, {away:P0} beyond 22, {wood:P0} of the planks, {rock:P0} of the stone"); Check(took <= 400 && ms / 100 < 1, $"{took} blocks in 100 goes, {N(ms / 100, "0.000")} ms each, so {N(ms / 100 / 9, "0.0000")} ms a tick while one is near");
            // A body: carried round and up, one under a roof is left alone.
            var e = sapi.World.ClassRegistry.CreateEntity(sapi.World.GetEntityType(new AssetLocation("game:hare-european-adult-male")) ?? sapi.World.EntityTypes.First(q => q.Code.Path.StartsWith("hare") || q.Code.Path.StartsWith("sheep") || q.Code.Path.StartsWith("chicken")));
            double Moved(double dx, double up) { e.Pos.SetPos(x + dx + .5, y + 1 + up, z + .5); e.Pos.Motion.Set(0, 0, 0); for (int i = 0; i < 10; i++) Tornado.Pull(sapi, w, t, e, w.Now, .05f); return e.Pos.Motion.Length() * 60; } double inside = Moved(8, .1), outside = Moved(100, .1); double lift = e.Pos.Motion.Y; Moved(2, .1); lift = e.Pos.Motion.Y * 60;
            for (int i = 6; i <= 10; i++) for (int j = -2; j <= 2; j++) World.SetBlock(stone, new BlockPos(x + i, y + 4, z + j, 0)); double roofed = Moved(8, .1); Check(inside > 5 && lift > 2 && outside == 0 && roofed == 0, $"in half a second a body at the core has {N(inside)} blocks a second, in the middle {N(lift)} upwards, 100 blocks off {N(outside)}, under a roof {N(roofed)}");
            OnlyTwist(0, 0, 0, 0); Only(null); Finish();
        } });
    }

    /// <summary>Where the player is and how it goes with them.</summary>
    void Body(string[] _) { var e = sapi.World.AllOnlinePlayers[0].Entity; int ground = World.GetTerrainMapheightAt(e.Pos.AsBlockPos); var near = sapi.World.GetEntitiesAround(e.Pos.XYZ, 60, 80, q => q is EntityItem || q is EntityAgent && q is not EntityPlayer); Say($"BODY at {N(e.Pos.X - Spawn.X)} {N(e.Pos.Y - ground)} {N(e.Pos.Z - Spawn.Z)}, health {N(e.WatchedAttributes.GetTreeAttribute("health")?.GetFloat("currenthealth") ?? -1)}, warmth {N(e.WatchedAttributes.GetTreeAttribute("bodyTemp")?.GetFloat("bodytemp") ?? -1)}, {near.Length} others, highest {N(near.Length == 0 ? 0 : near.Max(q => q.Pos.Y - ground))}"); }
    /// <summary>A hole four deep with a lid, and the player in it.</summary>
    void Cellar(string[] _) { var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)e.Pos.X, z = (int)e.Pos.Z, g = World.GetTerrainMapheightAt(e.Pos.AsBlockPos), lid = Block("game:cobblestone-granite"); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { for (int k = 0; k < 4; k++) World.SetBlock(0, new BlockPos(x + i, g - k, z + j, 0)); World.SetBlock(lid, new BlockPos(x + i, g, z + j, 0)); } e.TeleportToDouble(x + .5, g - 3, z + .5); Say("in the cellar"); }
}
