using System; using System.Diagnostics; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.Common.Entities; using Vintagestory.API.MathTools; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>A tornado and no other, at a place, that goes so many blocks a second to the east. It stands for a day of the game. Nothing takes it away.</summary>
    static long tries;
    static void OnlyTwist(double x, double z, double top, double core, double speed = 0, bool spout = false)
    { foreach (var s in new[] { Weather.Server, Weather.Client }) if (s != null) { s.Sky.OnlyTwister = top <= 0 ? null : new Twister { X = x, Z = z, Mid = s.Now, Half = 1, Drift = speed * 2880, Top = top, Core = core, Side = Globe.Half(s.Sky.Globe.Degrees(z)), Spout = spout, Key = 1, Id = s == Weather.Server ? ++tries : tries, Cone = spout ? .2 : Math.Clamp((core - 3) / 6, 0, 2) }; s.Forget(); } }

    /// <summary>A house with a door hole to the west around the player, who stands in its middle. Of stone, or of lying planks: house 1.</summary>
    void House(string[] a)
    {
        var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)e.Pos.X, z = (int)e.Pos.Z, g = World.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)), stone = Block(a.Length > 0 ? "game:planks-oak-ns" : "game:cobblestone-granite"), planks = Block(a.Length > 0 ? "game:planks-oak-we" : "game:planks-oak-ud");
        for (int i = -4; i <= 4; i++) for (int j = -4; j <= 4; j++) { bool edge = Math.Abs(i) == 4 || Math.Abs(j) == 4; World.SetBlock(planks, new BlockPos(x + i, g, z + j, 0)); for (int k = 1; k <= 4; k++) World.SetBlock(edge && !(i == -4 && Math.Abs(j) < 2 && k is 1 or 2 or 3 && i == -4 && Math.Abs(j) < 2) ? stone : 0, new BlockPos(x + i, g + k, z + j, 0)); World.SetBlock(planks, new BlockPos(x + i, g + 5, z + j, 0)); for (int k = 6; k < 26; k++) World.SetBlock(0, new BlockPos(x + i, g + k, z + j, 0)); }
        World.SetBlock(Block("game:torch-basic-lit-up"), new BlockPos(x + 3, g + 1, z + 3, 0)); e.TeleportToDouble(x + .5, g + 1, z + .5); Say("in the house");
    }
    /// <summary>What the tornado has torn so far, where it is, what it works on and what stands there.</summary>
    void Tore(string[] _)
    {
        var w = Weather.Server; var one = w.Sky.OnlyTwister; double x = 0, z = 0; one?.Where(w.Now, out x, out z); const BindingFlags own = BindingFlags.Instance | BindingFlags.NonPublic; var near = (System.Collections.ICollection)typeof(Tornado).GetField("near", own).GetValue(w.Tornado); var sites = (System.Collections.IDictionary)typeof(Tornado).GetField("sites", own).GetValue(w.Tornado); string said = "";
        foreach (var s in sites.Values) { double F(string f) => Convert.ToDouble(s.GetType().GetField(f).GetValue(s)); int sx = (int)F("X"), sz = (int)F("Z"), y = World.GetRainMapHeightAt(sx, sz); said += $"; at {sx} {sz} found {N(F("Found"), "0.00")} held {N(F("Held") * 2880)} s, on top {World.GetBlock(new BlockPos(sx, y, sz, 0)).Code}"; }
        Say($"TORE {w.Tornado.Took}, {near.Count} near, middle {N(x)} {N(z)}, held {N((one?.Held ?? 0) * 2880)} s{said}");
    }
    /// <summary>So many blocks to the east, above what stands there.</summary>
    void Away(string[] a) { var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)(e.Pos.X + D(a)[0]), z = (int)e.Pos.Z, y = World.GetRainMapHeightAt(x, z) + 3; World.SetBlock(Block("game:planks-oak-ud"), new BlockPos(x, y, z, 0)); e.TeleportToDouble(x + .5, y + 1, z + .5); Say("away"); }

    /// <summary>One through its whole life beside the player: born west south core seconds, then a number for its shape. With "up" the dust climbs first.</summary>
    void Born(string[] a)
    {
        var v = D(a.Where(s => s != "up").ToArray()); var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; var dice = new Random(v.Length > 4 ? (int)v[4] : 1); double half = v[3] / 2 / 2880, cone = Math.Clamp((v[2] - 3) / 6, 0, 2), l1 = dice.NextDouble(), l2 = dice.NextDouble(), b = dice.NextDouble(), n = dice.NextDouble();
        foreach (var s in new[] { Weather.Server, Weather.Client }) if (s != null) { double now = Weather.Server.Now; s.Sky.OnlyTwister = new Twister { X = p.X - v[0], Z = p.Z - v[1], Mid = now + half, Half = half, Drift = 0, Top = 45 + 2.2 * v[2], Core = v[2], Side = 1, Key = 1 + dice.Next(7), Cone = cone, LeanX = .04 + .3 * l1, LeanZ = .3 * (l2 - .5), Bend = (.35 + 1.1 * b) * (1.3 - .5 * cone), Waves = .5 + .9 * n, Comes = .5, Goes = .5, Rises = a.Contains("up") }; s.Forget(); } Say($"BORN {N(v[2])} wide, {N(v[3])} seconds");
    }

    sealed class HighLand : ILand { public void At(double x, double z, out double top, out double water) { top = 60; water = 0; } }
    /// <summary>What a tornado tears and what it leaves, how it moves a body, and what that costs. Without a player.</summary>
    void Twist(string[] _)
    {
        var w = Weather.Server; int x = (int)Spawn.X, z = (int)Spawn.Z + 60, y = World.GetRainMapHeightAt(x, z) + 1; Later("twist");
        // In the running game nobody is there, so the land comes first and its height after that.
        sapi.WorldManager.LoadChunkColumnPriority((x - 80) / 32, (z - 80) / 32, (x + 80) / 32, (z + 80) / 32, new Vintagestory.API.Server.ChunkLoadOptions { OnLoaded = () =>
        {
            y = World.GetRainMapHeightAt(x, z) + 1; int leaf = sapi.World.Blocks.First(b => b.Code?.Path.StartsWith("leaves-placed-oak") == true || b.Code?.Path.StartsWith("leaves-grown-oak") == true).Id, planks = Block("game:planks-oak-ud"), stone = Block("game:cobblestone-granite"); var kinds = new[] { leaf, planks, stone };
            void Lay() { for (int i = -24; i <= 24; i++) for (int j = -24; j <= 24; j++) World.SetBlock(kinds[((i + 60) / 2 + (j + 60) / 2) % 3], new BlockPos(x + i, y, z + j, 0)); } Lay(); double[] Left(int id, double from, double to) { int all = 0, there = 0; for (int i = -24; i <= 24; i++) for (int j = -24; j <= 24; j++) { double r = Math.Sqrt(i * i + j * j); if (r < from || r >= to || kinds[((i + 60) / 2 + (j + 60) / 2) % 3] != id) continue; all++; if (World.GetBlock(new BlockPos(x + i, y, z + j, 0)).Id == id) there++; } return new[] { (double)there / all, all }; }
            Only(Array.Empty<Whirl>()); OnlyTwist(x, z, 75, 8); var t = w.Sky.OnlyTwister; t.Where(w.Now, out double cx, out double cz); t.X -= cx - x; t.Z -= cz - z; w.Forget();
            double v = w.Strength(x + 8, y + 1, z) * 15, far = w.Strength(x + 130, y + 1, z) * 15; Check(v > 55 && far < 12, $"the world has {N(v)} m/s at its core and {N(far)} at 130 blocks"); Check(w.Up(x, y + 8, z) * 15 > 15, $"and {N(w.Up(x, y + 8, z) * 15)} m/s upwards in the middle"); Check(w.Force.Blows(x + 8, z) < 40, "the storm that covers the land does not count it");
            void Setting(string s) { sapi.World.Config.SetString(Force.Setting, s); w.Tornado.Anew(); } Setting("light");
            // Half a minute over one place is what a slow one gives. Five times over, because one field of leaves swings by four parts in a hundred.
            w.Tornado.Tear(t, w.Now); int before = w.Tornado.Took; double ms = 0, near = 0, away = 0, wood = 0, rock = 0; for (int k = 0; k < 5; k++) { Lay(); double c = Cpu.Now; for (int i = 0; i < 300; i++) w.Tornado.Tear(t, w.Now); ms += (Cpu.Now - c) / 5; near += Left(leaf, 0, 12)[0] / 5; away += Left(leaf, 22, 34)[0]; wood += Left(planks, 0, 34)[0]; rock += Left(stone, 0, 34)[0]; } away /= 5; wood /= 5; rock /= 5; int took = (w.Tornado.Took - before) / 5;
            Check(near < .45 && away == 1 && wood == 1 && rock == 1, $"half a minute leaves {near:P0} of the leaves within 12 blocks, {away:P0} beyond 22, {wood:P0} of the planks, {rock:P0} of the stone"); Check(took is > 100 and <= 300 && ms / 300 < 1, $"{took} blocks in 300 goes, {N(ms / 300, "0.000")} ms each, so {N(ms / 300 / 3, "0.0000")} ms a tick while one is near");
            Setting("everything"); for (int i = -24; i <= 24; i++) for (int j = -24; j <= 24; j++) World.SetBlock(0, new BlockPos(x + i, y, z + j, 0));
            // One goes over a house at two blocks a second. Ten steps a second, as in the game, on a clock of their own.
            // Each house gets a tornado of its own: one stands still for 80 seconds in all, whatever it meets.
            double dear = 0; int nth = 0; (double gone, double left, double held, double end) Over(int id, double top, double core, int half, Action between = null)
            {
                var all = new System.Collections.Generic.List<BlockPos>(); for (int i = -half; i <= half; i++) for (int j = -half; j <= half; j++) for (int k = 0; k <= 4; k++) { bool wall = Math.Max(Math.Abs(i), Math.Abs(j)) == half; var p = new BlockPos(x + i, y + k, z + j, 0); World.SetBlock(k == 4 || k == 0 || wall ? id : 0, p); if (k == 4 || k == 0 || wall) all.Add(p); }
                between?.Invoke(); double t0 = w.Now, gone = -1; var one = new Twister { X = x - 40, Z = z, Mid = t0, Half = 1, Drift = 2 * 2880, Top = top, Core = core, Side = 1, Key = 35, Id = 900 + ++nth }; double c = Cpu.Now; int steps = 0;
                for (int i = 0; i < 1600; i++) { double now = t0 + i * .1 / 2880; one.Where(now, out double wx, out double wz); if (wx > x + 45) break; w.Tornado.Tear(one, now); w.Tornado.Stand(one, now); steps++; if (gone < 0 && i % 10 == 0 && all.Count(p => World.GetBlock(p).Id == id) < .03 * all.Count) gone = i / 10.0; }
                double tick = (Cpu.Now - c) / steps / 3; dear = Math.Max(dear, tick); Say($"{all.Count} pieces, {steps / 10} seconds, {N(tick, "0.0000")} ms a tick"); double left = all.Count(p => World.GetBlock(p).Id == id) / (double)all.Count; one.Where(t0 + steps * .1 / 2880, out double ex, out double ez); foreach (var p in all) World.SetBlock(0, p); return (gone, left, one.Held * 2880, ex - x);
            }
            var wood1 = Over(planks, 72, 8, 4); Check(wood1.left < .03 && wood1.held > 8 && wood1.end > 40, $"a house of planks holds a strong one for {N(wood1.held)} seconds, {wood1.left:P0} of it stand afterwards, gone after {N(wood1.gone)} seconds, then the tornado goes on");
            // A house with a two-block wooden door (control block + upper BlockMultiblock): both halves go with the house.
            {
                var doorPos = new BlockPos(x - 4, y + 1, z, 0); var doorTop = doorPos.UpCopy();
                int doorId = Block("game:door-solid-oak"), topId = Block("game:multiblock-monolithic-0-p1-0");
                var withDoor = Over(planks, 72, 8, 4, () => { World.SetBlock(doorId, doorPos); World.SetBlock(topId, doorTop); });
                bool doorGone = World.GetBlock(doorPos).Id == 0 && World.GetBlock(doorTop).Id == 0;
                World.SetBlock(0, doorTop); World.SetBlock(0, doorPos);
                Check(withDoor.left < .03 && doorGone, $"a house with a door goes with its door (left {withDoor.left:P0}, doorGone {doorGone})");
            }
            foreach (string laid in new[] { "ns", "we" }) { var flat = Over(Block("game:planks-oak-" + laid), 72, 8, 4); Check(flat.left < .03 && flat.held > 8 && flat.end > 40, $"a house of planks laid {laid} as well: held for {N(flat.held)} seconds, {flat.left:P0} of it stand, gone after {N(flat.gone)} seconds"); }
            var rock1 = Over(stone, 62, 8, 4); Check(rock1.left == 1 && rock1.held == 0 && rock1.end > 40, $"a house of stone stays when a middling one goes over it: {rock1.left:P0} of it stand, it held the tornado for {N(rock1.held)} seconds"); var rock2 = Over(stone, 88, 14, 4); Check(rock2.left < .2, $"of the same house the strongest leaves {rock2.left:P0}");
            var big = Over(planks, 72, 8, 14); Check(big.held is > 40 and < 81, $"a hall of planks holds it for {N(big.held)} seconds, not for ever, and {big.left:P0} of it stand");
            Check(dear < .1, $"while one stands on a house and takes it down that costs {N(dear, "0.0000")} ms a tick at most");
            var ruin = Over(Block("game:microblock"), 88, 14, 2); Check(ruin.left == 1 && ruin.held == 0, $"a ruin of the world stays, {ruin.left:P0} of it, and nothing breaks off");
            var guard = LandClaim.CreateClaim("trader"); guard.AddArea(new Cuboidi(x - 10, y - 2, z - 10, x + 10, y + 20, z + 10)); var mine = Over(planks, 72, 8, 4, () => sapi.World.Claims.Add(guard)); sapi.World.Claims.Remove(guard); Check(mine.left == 1 && mine.held == 0, $"a trader's house stays, {mine.left:P0} of it, and holds nothing up"); Setting("light"); var soft = Over(planks, 72, 8, 4); Check(soft.left == 1 && soft.held == 0, $"with \"Light things\" houses stay, {soft.left:P0} of the planks"); Setting("everything"); Lay();
            // A body: carried round and up, one under a roof is left alone.
            var hare = sapi.World.GetEntityType(new AssetLocation("game:hare-european-adult-male")) ?? sapi.World.EntityTypes.First(q => q.Code.Path.StartsWith("hare") || q.Code.Path.StartsWith("sheep") || q.Code.Path.StartsWith("chicken")); var e = sapi.World.ClassRegistry.CreateEntity(hare);
            double Moved(double dx, double up) { e.Pos.SetPos(x + dx + .5, y + 1 + up, z + .5); e.Pos.Motion.Set(0, 0, 0); for (int i = 0; i < 10; i++) Tornado.Pull(sapi, w, t, e, w.Now, .05f); return e.Pos.Motion.Length() * 60; } double inside = Moved(8, .1), outside = Moved(100, .1); double lift = e.Pos.Motion.Y; Moved(2, .1); lift = e.Pos.Motion.Y * 60;
            for (int i = 6; i <= 10; i++) for (int j = -2; j <= 2; j++) World.SetBlock(stone, new BlockPos(x + i, y + 4, z + j, 0)); double roofed = Moved(8, .1); bool bed = Tornado.Covered(World, e.Pos); e.Pos.SetPos(x + 30.5, World.GetRainMapHeightAt(x + 30, z) + 1.1, z + .5); Check(bed && !Tornado.Covered(World, e.Pos), "who sleeps under a roof stays in bed, who sleeps in the open does not"); Check(inside > 5 && lift > 2 && outside == 0 && roofed == 0, $"in half a second a body at the core has {N(inside)} blocks a second, in the middle {N(lift)} upwards, 100 blocks off {N(outside)}, under a roof {N(roofed)}");
            void Plate(int id) { for (int i = 6; i <= 10; i++) for (int j = -2; j <= 2; j++) { var p = new BlockPos(x + i, y + 4, z + j, 0); World.SetBlock(0, p); World.SetBlock(id, p, BlockLayersAccess.Fluid); } } Plate(Block("game:water-still-7")); double dived = Moved(8, .1); Plate(0); Check(dived == 0, $"and three blocks under water {N(dived)}");
            // What nobody has set: houses go only in a world that was made with the mod.
            { string Set(string was, bool fresh) { var c = new Vintagestory.API.Datastructures.TreeAttribute(); if (was != null) c.SetString(Force.Setting, was); Force.Settle(c, fresh); return c.GetString(Force.Setting); } string old = Set(null, false), made = Set(null, true), kept = Set("everything", false), none = Set("nothing", true); Check(old == "light" && made == "everything" && kept == "everything" && none == "nothing", $"a world from before gets \"{old}\", a new one \"{made}\", and what is set stays: \"{kept}\", \"{none}\""); }
            // On a hill it blows around its foot as well, not around where it would lean to that high above the sea.
            { var flat = w.Sky.Land; w.Sky.Land = new HighLand(); w.Forget(); t.Where(w.Now, out double fx, out double fz); (double E, double S) Of(double dx) { w.Wind(fx + dx, w.Sea + 62, fz, out double e1, out double s1); w.Wind(fx + dx, w.Sea + 62, fz, out double e2, out double s2, false); return ((e1 - e2) * 15, (s1 - s2) * 15); } double Size((double E, double S) q) => Math.Sqrt(q.E * q.E + q.S * q.S); double calm = Size(Of(0)), rim = Size(Of(8)), other = Size(Of(-8)), oe = 0, os = 0, ou = 0; t.AddTo(fx, fz, w.Now, 62, ref oe, ref os, ref ou);
            Check(calm < 5 && rim > 50 && Math.Abs(rim - other) < 5, $"on a hill 60 blocks up it blows with {N(calm)} m/s in the middle of its foot and with {N(rim)} and {N(other)} on both sides; counted from the sea it would be {N(Size((oe, os)))} in the middle"); w.Sky.Land = flat; w.Forget(); }
            // Aboard: the ship's own way has no gusts, and who stands on what is no part of the land goes with it.
            double way = 12 / 15.0, blow = 13 / 15.0; Check(Force.Gust(way + blow, blow) < 34 && Force.Gust(way + blow, way + blow) > 34 && Math.Abs(Force.Gust(blow, blow) - 18.2) < .01 && Force.Gust(26 / 15.0, 26 / 15.0) > 34, $"a mill aboard at 12 blocks a second in 13 m/s feels gusts of {N(Force.Gust(way + blow, blow))}, one on land in 25 m/s {N(Force.Gust(way + blow, way + blow))}");
            bool Goes(double up, bool stands) { e.Pos.SetPos(x + 30.5, World.GetRainMapHeightAt(x + 30, z) + 1 + up, z + .5); e.OnGround = stands; e.World = sapi.World; return Force.Aboard(e); } Check(!Goes(0, true) && Goes(12, true) && !Goes(12, false), "who stands on the land is no ship's passenger, who stands on something above it is, who falls is not");
            // A trader and what is his are left alone, a hare beside is not.
            var claim = LandClaim.CreateClaim("trader"); claim.AddArea(new Cuboidi(x - 12, y - 2, z - 3, x - 5, y + 20, z + 3)); sapi.World.Claims.Add(claim); Entity Put(int dx, int dz) { var q = sapi.World.ClassRegistry.CreateEntity(hare); q.Pos.SetPos(x + dx + .5, y + 1, z + dz + .5); sapi.World.SpawnEntity(q); return q; } var his = Put(-8, 0); var wild = Put(0, -8);
            sapi.Event.RegisterCallback(_ => { t.Where(w.Now, out double nx, out double nz); t.X -= nx - x; t.Z -= nz - z; his.Pos.Motion.Set(0, 0, 0); wild.Pos.Motion.Set(0, 0, 0); double c1 = Cpu.Now; for (int i = 0; i < 5; i++) w.Tornado.Throw(t, .1f); double each = (Cpu.Now - c1) / 5; Check(his.Pos.Motion.Length() * 60 < 1 && wild.Pos.Motion.Length() * 60 > 4, $"a trader's animal gets {N(his.Pos.Motion.Length() * 60)} blocks a second, a wild one {N(wild.Pos.Motion.Length() * 60)}; {N(each, "0.000")} ms to look for bodies");
            sapi.World.Claims.Remove(claim); his.Die(); wild.Die(); OnlyTwist(0, 0, 0, 0); Only(null); Finish(); }, 1500);
        } });
    }

    /// <summary>Where the player is and how it goes with them.</summary>
    void Body(string[] _) { var e = sapi.World.AllOnlinePlayers[0].Entity; int ground = World.GetTerrainMapheightAt(e.Pos.AsBlockPos); var near = sapi.World.GetEntitiesAround(e.Pos.XYZ, 60, 80, q => q is EntityItem || q is EntityAgent && q is not EntityPlayer); Say($"BODY at {N(e.Pos.X - Spawn.X)} {N(e.Pos.Y - ground)} {N(e.Pos.Z - Spawn.Z)}, health {N(e.WatchedAttributes.GetTreeAttribute("health")?.GetFloat("currenthealth") ?? -1)}, warmth {N(e.WatchedAttributes.GetTreeAttribute("bodyTemp")?.GetFloat("bodytemp") ?? -1)}, {near.Length} others, highest {N(near.Length == 0 ? 0 : near.Max(q => q.Pos.Y - ground))}"); }
    /// <summary>A hole four deep with a lid, and the player in it.</summary>
    void Cellar(string[] _) { var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)e.Pos.X, z = (int)e.Pos.Z, g = World.GetTerrainMapheightAt(e.Pos.AsBlockPos), lid = Block("game:cobblestone-granite"); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { for (int k = 0; k < 4; k++) World.SetBlock(0, new BlockPos(x + i, g - k, z + j, 0)); World.SetBlock(lid, new BlockPos(x + i, g, z + j, 0)); } e.TeleportToDouble(x + .5, g - 3, z + .5); Say("in the cellar"); }
}
