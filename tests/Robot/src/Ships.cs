using System; using System.Collections.Generic; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>With Atlas Core beside it: the sea takes its waves from this wind, wherever it comes from.</summary>
    void Ships(string[] a)
    {
        var atlas = sapi.ModLoader.Systems.FirstOrDefault(s => s.GetType().Name == "AtlasPhysicsModSystem" && s.GetType().GetField("seaWindX", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) != null); if (atlas == null) { Check(false, "Atlas Core is there"); return; }
        Later("ships"); double Sea(string f) => Convert.ToDouble(atlas.GetType().GetField(f, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(atlas)); var turns = new Queue<(double, double, string)>(new[] { (2100.0, 0.0, "east of the low"), (0.0, -2100.0, "north of it"), (-2100.0, 0.0, "west of it"), (0.0, 2100.0, "south of it") }); int right = 0, carried = 0; string saw = "", how = "";
        void Next()
        {
            if (turns.Count == 0) { Check(right == 4, "the waves run with the wind on all four sides of a low:" + saw); Check(carried == 4, "a crate let go high up is carried off by the wind on all four sides:" + how); Only(null); Finish(); return; }
            var (dx, dz, name) = turns.Dequeue(); Only(new[] { new Whirl { X = Spawn.X - dx, Z = Spawn.Z - dz, Born = Now - 45, Life = 100, Depth = -25, Size = 420, Pole = -1 } });
            sapi.Event.RegisterCallback(_ => { var w = World.GetWindSpeedAt(new Vec3d(Spawn.X, World.GetRainMapHeightAt((int)Spawn.X, (int)Spawn.Z) + 2, Spawn.Z)); double x = Sea("seaWindX"), z = Sea("seaWindZ"), s = Math.Sqrt(x * x + z * z), cos = s < .01 ? 0 : (x * w.X + z * w.Z) / s / Math.Sqrt(w.X * w.X + w.Z * w.Z); if (cos > .97) right++; saw += $" {name} {N(s)} m/s, {N(Math.Acos(Math.Min(1, cos)) * 180 / Math.PI, "0")} degrees apart;";
                // And a crate let go high up is carried off by the wind.
                var from = new BlockPos((int)Spawn.X, World.GetRainMapHeightAt((int)Spawn.X, (int)Spawn.Z) + 100, (int)Spawn.Z, 0); World.SetBlock(Block("game:planks-oak-ud"), from); dynamic api = ((dynamic)atlas).Api; dynamic crate = api.Assemble("weather crate", new[] { from.Copy() });
                sapi.Event.RegisterCallback(_ => { Vec3d v = crate.LinearVelocity, at = crate.Position; var u = World.GetWindSpeedAt(at); double go = Math.Sqrt(v.X * v.X + v.Z * v.Z), same = go < .05 ? 0 : (v.X * u.X + v.Z * u.Z) / go / Math.Sqrt(u.X * u.X + u.Z * u.Z); if (same > .9) carried++; how += $" {name} {N(go)} m/s sideways after three seconds, {N(Math.Acos(Math.Min(1, same)) * 180 / Math.PI, "0")} degrees from the wind;"; api.RemoveBody((Guid)crate.Id); Next(); }, 3000); }, 6000);
        }
        Next();
    }

    /// <summary>Put up the way a player does it: on a wall with nothing below, and on a post.</summary>
    void Hang(string[] a)
    {
        int x = (int)Spawn.X + 20, z = (int)Spawn.Z, y = World.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)) + 4; int wall = Block("game:planks-oak-ud"); IPlayer who = null;
        foreach (string s in new[] { "barometer", "barograph", "thermometer", "hygrometer" }) foreach (var face in BlockFacing.HORIZONTALS)
        {
            var on = new BlockPos(x, y, z, 0); World.SetBlock(wall, on); var at = on.AddCopy(face); var b = sapi.World.GetBlock(new AssetLocation("weatherwerks", s + "-north")); string why = ""; bool put = b.TryPlaceBlock(sapi.World, who, new ItemStack(b), new BlockSelection { Position = at.Copy(), Face = face, HitPosition = new Vec3d(.5, .5, .5) }, ref why);
            var there = World.GetBlock(at); bool hangs = put && there.FirstCodePart() == s && there.LastCodePart() == face.Opposite.Code; World.SetBlock(wall, at.DownCopy()); World.SetBlock(0, at.DownCopy()); World.GetBlock(at).OnNeighbourBlockChange(sapi.World, at, at.DownCopy()); bool stays = World.GetBlock(at).Id == there.Id; World.SetBlock(0, on); World.GetBlock(at).OnNeighbourBlockChange(sapi.World, at, on); bool falls = World.GetBlock(at).Id == 0;
            Check(hangs && stays && falls, $"{s} on the {face.Code} side of a wall: put up {put} {why} as {there.Code.Path}, stays when what is below goes {stays}, comes down with the wall {falls}"); World.SetBlock(0, at);
        }
        foreach (string s in new[] { "windvane", "windsock", "raingauge" })
        {
            var at = new BlockPos(x, y, z, 0); World.SetBlock(0, at); World.SetBlock(0, at.DownCopy()); var b = sapi.World.GetBlock(new AssetLocation("weatherwerks", s)); string why = ""; bool inAir = b.TryPlaceBlock(sapi.World, who, new ItemStack(b), new BlockSelection { Position = at.Copy(), Face = BlockFacing.UP, HitPosition = new Vec3d() }, ref why);
            World.SetBlock(wall, at.DownCopy()); bool put = b.TryPlaceBlock(sapi.World, who, new ItemStack(b), new BlockSelection { Position = at.Copy(), Face = BlockFacing.UP, HitPosition = new Vec3d() }, ref why); World.SetBlock(0, at.DownCopy()); World.GetBlock(at).OnNeighbourBlockChange(sapi.World, at, at.DownCopy()); Check(!inAir && put && World.GetBlock(at).Id == 0, $"{s} stands on a post {put} {why} and not in the air {!inAir}, and comes down with the post {World.GetBlock(at).Id == 0}");
        }
    }

    /// <summary>One of each instrument, a night of play, and the world is saved with them.</summary>
    void Leave(string[] a)
    {
        int x = (int)Spawn.X, z = (int)Spawn.Z, y = World.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)) + 1, i = 0; foreach (string code in new[] { "barometer-north", "thermometer-north", "hygrometer-north", "windvane", "windsock", "barograph-north", "raingauge" }) { var b = sapi.World.GetBlock(new AssetLocation("weatherwerks", code)); Check(b != null, code + " is there"); if (b != null) World.SetBlock(b.Id, new BlockPos(x + i++, y, z, 0)); }
        sapi.World.Calendar.Add(14); Check(sapi.World.GridRecipes.Count(r => r.Output?.ResolvedItemStack?.Collectible?.Code.Domain == "weatherwerks") >= 7, "each has its recipe");
    }
}
