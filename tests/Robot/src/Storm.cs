using System; using System.Diagnostics; using System.Linq;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.GameContent.Mechanics; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>A typhoon and no other weather, so many kilometres east and north of a place, with so many metres a second. Nothing takes it away.</summary>
    static void OnlyTyphoon(double x, double z, double strongest, double km = 200)
    {
        foreach (var s in new[] { Weather.Server, Weather.Client }) if (s != null) { s.Sky.OnlyStorm = strongest <= 0 ? null : new Typhoon { X = x, Z = z, Born = s.Now - 500, Life = 1000, Pole = -Globe.Half(s.Sky.Globe.Degrees(z)) }.Hold(strongest); s.Forget(); } SkyView.Now?.Anew();
    }

    /// <summary>What a storm takes and what it leaves: a field in the open, one behind a wall, one under a roof.</summary>
    void Storm(string[] _)
    {
        var w = Weather.Server; int x = (int)Spawn.X + 200, z = (int)Spawn.Z, y = World.GetRainMapHeightAt((int)Spawn.X, (int)Spawn.Z) + 1; double km = w.Sky.Globe.KmPerBlock; Later("storm");
        sapi.WorldManager.LoadChunkColumnPriority((x - 80) / 32, (z - 80) / 32, (x + 80) / 32, (z + 80) / 32, new Vintagestory.API.Server.ChunkLoadOptions { OnLoaded = () =>
        {
            int crop = Block("game:crop-rye-9"), hay = Block("game:hay-normal-ud"), stone = Block("game:cobblestone-granite"), planks = Block("game:planks-oak-ud"), soil = Block("game:soil-medium-none"); if (hay == 0) hay = sapi.World.Blocks.First(b => b.Code?.Path.StartsWith("hay") == true).Id; Check(crop > 0 && hay > 0 && stone > 0, "there are crops, hay and stone");
            // South of the middle of a storm of the northern half the wind comes from the west.
            Only(Array.Empty<Whirl>()); OnlyTyphoon(x, z - 60 / km, 68); w.Wind(x, y + 1, z, out double e, out double s); double v = Math.Sqrt(e * e + s * s) * 15; double gust = w.Force.Blows(x, z); Say($"wind {N(v)} m/s, gusts {N(gust)}, {N(e * 15)} east {N(s * 15)} south"); double ux = e * 15 / v, uz = s * 15 / v;
            void Field(int cx, int cz) { for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++) { World.SetBlock(soil, new BlockPos(cx + i, y - 1, cz + j, 0)); World.SetBlock(crop, new BlockPos(cx + i, y, cz + j, 0)); } } int Left(int cx, int cz) { int n = 0; for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++) if (World.GetBlock(new BlockPos(cx + i, y, cz + j, 0)).Id == crop) n++; return n; }
            void Wall(int cx, int cz) { for (int i = -3; i < 10; i++) for (int j = -3; j < 10; j++) if (i is -3 or 9 || j is -3 or 9) for (int k = 0; k < 4; k++) World.SetBlock(stone, new BlockPos(cx + i, y + k, cz + j, 0)); }
            void Roof(int cx, int cz) { for (int i = -1; i < 8; i++) for (int j = -1; j < 8; j++) World.SetBlock(planks, new BlockPos(cx + i, y + 3, cz + j, 0)); } void Again() { Field(x - 20, z - 20); Field(x + 14, z - 20); Wall(x + 14, z - 20); Field(x - 20, z + 14); Roof(x - 20, z + 14); for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++) World.SetBlock(hay, new BlockPos(x + 14 + i, y, z + 14 + j, 0)); }
            int Hay() { int n = 0; for (int i = 0; i < 5; i++) for (int j = 0; j < 5; j++) if (World.GetBlock(new BlockPos(x + 14 + i, y, z + 14 + j, 0)).Id == hay) n++; return n; }
            Again(); double open = w.Shelter(x - 60, y, z), near = w.Shelter(x + 17 + .5, y, z - 17 + .5), under = w.Shelter(x - 17, y, z + 17); double worst = 0; for (int i = 0; i < 7; i++) for (int j = 0; j < 7; j++) worst = Math.Max(worst, w.Shelter(x + 14 + i + .5, y + 1, z - 20 + j + .5)); Check(worst < .5, $"behind a wall one block thick no plant of the field gets more than {N(worst, "0.00")} of the wind"); Check(open > .95 && near < .5 && under < .4, $"of the wind {N(open, "0.00")} gets to the open field, {N(near, "0.00")} behind the wall, {N(under, "0.00")} under the roof");
            // Half an hour of play in the storm, as many looks as one player brings.
            // A trader's field, with nothing around it.
            Field(x + 30, z); var claim = LandClaim.CreateClaim("trader"); claim.AddArea(new Cuboidi(x + 28, y - 2, z - 2, x + 40, y + 6, z + 10)); sapi.World.Claims.Add(claim);
            // A large field: plants in its middle stand behind others of the same height and get the storm all the same.
            for (int i = 0; i < 21; i++) for (int j = 0; j < 21; j++) { World.SetBlock(soil, new BlockPos(x - 46 + i, y - 1, z - 12 + j, 0)); World.SetBlock(crop, new BlockPos(x - 46 + i, y, z - 12 + j, 0)); }
            const int looks = 48 * 60 * 30; w.Force.Look(x, z, gust, 100); double t = Cpu.Now; w.Force.Look(x, z, gust, looks); double ms = (Cpu.Now - t); int a = Left(x - 20, z - 20), b = Left(x + 14, z - 20), c = Left(x - 20, z + 14), h = Hay(), st = World.GetBlock(new BlockPos(x + 14 - 3, y + 3, z - 20 - 3, 0)).Id;
            Check(a < 22 && b > 40 && c == 49, $"half an hour at {N(v, "0")} m/s leaves {a} of 49 plants in the open, {b} behind the wall, {c} under the roof"); Check(h < 18 && st == stone && World.GetBlock(new BlockPos(x - 17, y + 3, z + 17, 0)).Id == planks, $"and {h} of 25 blocks of hay; stone and planks stay"); Check(Left(x + 30, z) == 49, $"a trader's field keeps {Left(x + 30, z)} of 49"); sapi.World.Claims.Remove(claim);
            int inner = 0; for (int i = 6; i < 15; i++) for (int j = 6; j < 15; j++) if (World.GetBlock(new BlockPos(x - 46 + i, y, z - 12 + j, 0)).Id == crop) inner++; Check(inner < 36, $"in the middle of a large field {inner} of 81 plants are left");
            double most = 64.0 / looks * ms; Check(most / 33 < .005, $"a server full of players in it spends {N(most / 33, "0.0000")} ms a tick on that, at most .005");
            OnlyTyphoon(x, z - 60 / km, 24); Again(); w.Force.Look(x, z, w.Force.Blows(x, z), looks); w.Wind(x, y + 1, z, out e, out s); int gale = Left(x - 20, z - 20), hays = Hay(); Check(gale == 49 && hays == 25, $"a gale of {N(Math.Sqrt(e * e + s * s) * 15, "0")} m/s takes nothing: {gale} plants, {hays} hay");
            // Whoever walks is pushed the way the wind goes, and less behind the wall. That runs on the player's computer; here is the sum it uses.
            Check((int)typeof(Weather).Assembly.GetType("WeatherWerks.Force+Chill").GetField("Places").GetValue(null) == 1, "the game's line for cold wind is found once");
            // What each setting of the world gives up, for a storm and for a tornado.
            Block Of(string start) => sapi.World.Blocks.First(q => q.Code?.Path.StartsWith(start) == true && !q.Code.Path.Contains("cactus")); string wrong = ""; foreach (var (code, storm2, storm3, twist1, twist2, twist3) in new[] { ("woodenfence-oak", 0, 50, 0, 0, 50), ("chest-", 0, 0, 0, 0, 0), ("trunk-", 0, 0, 0, 0, 0), ("planks-oak", 0, 0, 0, 0, 62), ("log-grown-oak", 0, 0, 0, 0, 0), ("debarkedlog-oak", 0, 0, 0, 0, 0), ("glass-plain", 48, 48, 0, 48, 48), ("ladder-wood", 0, 50, 0, 0, 50), ("crop-rye", 24, 24, 0, 24, 24), ("leaves-grown", 0, 0, 0, 40, 40), ("barrel", 0, 0, 0, 0, 0), ("windmillrotor", 0, 0, 0, 0, 0) })
            { var q = Of(code); var got = (Force.Holds(q, 2), Force.Holds(q, 3), Tornado.Loose(q, 1), Tornado.Loose(q, 2), Tornado.Loose(q, 3)); if (got != ((float)storm2, (float)storm3, (float)twist1, (float)twist2, (float)twist3)) wrong += $" {q.Code.Path} {got};"; } Check(wrong == "", "each setting gives up what its text says and no container" + wrong); var cactus = sapi.World.Blocks.FirstOrDefault(q => q.Code?.Path.Contains("cactus") == true && q.BlockMaterial == EnumBlockMaterial.Glass); Check(cactus == null || Force.Holds(cactus, 3) == 0, "a cactus is no glass");
            // The sails of a mill, in the open and in a trader's place.
            OnlyTyphoon(x, z - 60 / km, 68); w.Wind(x, y + 7, z, out e, out s); var mill = sapi.World.Blocks.First(q => q.Code?.Path.StartsWith("windmillrotor") == true && q.Code.Path.EndsWith(Math.Abs(e) > Math.Abs(s) ? "east" : "north")); int Sails(int mx, int mz) { var at = new BlockPos(mx, y + 7, mz, 0); World.SetBlock(mill.Id, at); var m = World.GetBlockEntity(at).GetBehavior<BEBehaviorWindmillRotor>(); HarmonyLib.AccessTools.Field(typeof(BEBehaviorWindmillRotor), "sailLength").SetValue(m, 4); var turn = HarmonyLib.AccessTools.Method(typeof(BEBehaviorWindmillRotor), "CheckWindSpeed"); for (int k = 0; k < 400; k++) turn.Invoke(m, new object[] { 1f }); int left = m.SailLength; World.SetBlock(0, at); return left; }
            int bare = Sails(x + 60, z + 40); var place = LandClaim.CreateClaim("trader"); place.AddArea(new Cuboidi(x + 55, y - 2, z + 35, x + 65, y + 12, z + 45)); sapi.World.Claims.Add(place); int kept = Sails(x + 60, z + 40); sapi.World.Claims.Remove(place); Check(bare < 4 && kept == 4, $"seven minutes in the storm leave {bare} of 4 sails on a mill in the open, {kept} on a trader's");
            // Lightning: a mast of 16 on a field. Strikes that would come down nearer to it than it is high go to the mast.
            for (int k = 0; k < 16; k++) World.SetBlock(stone, new BlockPos(x - 50, y + k, z + 50, 0)); int hit = 0, off = 0; var r = new Random(5); double c0 = Cpu.Now; for (int k = 0; k < 40; k++) { double turn = r.NextDouble() * 6.28, how = k < 20 ? 3 + 10 * r.NextDouble() : 20 + 7 * r.NextDouble(), lx = x - 50 + how * Math.Cos(turn), lz = z + 50 + how * Math.Sin(turn); w.Bolts.Tallest(ref lx, ref lz); bool at = (int)lx == x - 50 && (int)lz == z + 50; if (at) { if (k < 20) hit++; else off++; } }
            double each = (Cpu.Now - c0) / 40; Check(hit == 20 && off == 0 && each < 1, $"of 20 bolts within 13 blocks of a mast of 16 {hit} hit it, of 20 further than 20 blocks {off}; {N(each, "0.00")} ms a bolt");
            OnlyTyphoon(0, 0, 0); Only(null); Finish();
        } });
    }
}
