using System; using System.Collections.Generic; using System.Linq;
using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.API.Util; using WeatherWerks; using WeatherWerks.Air;

/// <summary>Sets for pictures.</summary>
public sealed partial class Robot
{
    int Block(string code) => sapi.World.GetBlock(new AssetLocation(code))?.Id ?? 0;
    /// <summary>A wall with the three that hang, on the look-out, and the two that stand on poles beside it.</summary>
    void Show(string[] _)
    {
        var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; int x = (int)p.X, y = (int)p.Y, z = (int)p.Z, w = Block("game:planks-oak-ud"); for (int i = -3; i <= 3; i++) { World.SetBlock(w, new BlockPos(x + i, y - 1, z - 3, 0)); if (Math.Abs(i) < 2) for (int j = 0; j < 3; j++) World.SetBlock(w, new BlockPos(x + i, y + j, z - 3, 0)); }
        int k = -1; foreach (string s in new[] { "barometer", "thermometer", "hygrometer" }) { World.SetBlock(Block($"weatherwerks:{s}-north"), new BlockPos(x + k, y + 1, z - 2, 0)); k++; }
        World.SetBlock(Block("weatherwerks:barograph-north"), new BlockPos(x, y, z - 2, 0)); World.SetBlock(Block("weatherwerks:raingauge"), new BlockPos(x + 2, y, z - 3, 0));
        World.SetBlock(Block("weatherwerks:windvane"), new BlockPos(x - 3, y, z - 3, 0)); World.SetBlock(Block("weatherwerks:windsock"), new BlockPos(x + 3, y, z - 3, 0)); Say("on show");
    }
    /// <summary>Forward to when a thundercloud stands over the player, within two days: cell, or cell 1 for hail.</summary>
    void Cell(string[] a)
    {
        var w = Weather.Server; var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; double rain = World.GetClimateAt(new BlockPos((int)p.X, w.Sea, (int)p.Z, 0), EnumGetClimateMode.WorldGenValues).Rainfall, best = 0, when = w.Now; for (double t = w.Now + .01; t < w.Now + 2; t += .003) { var c = w.Cover(p.X, p.Z, t, rain); double it = a.Length > 0 ? c.Hail : c.Thunder; if (it > best) { best = it; when = t; } }
        w.Sky.Only?.ToList().ForEach(q => q.Born += when - w.Now); sapi.World.Calendar.Add((float)((when - w.Now) * sapi.World.Calendar.HoursPerDay)); w.Forget(); Say($"CELL {(a.Length > 0 ? "hail" : "thunder")} {N(best, "0.00")} at hour {N(sapi.World.Calendar.HourOfDay)}");
    }
    /// <summary>Takes trees and bushes out of the view to the west.</summary>
    void Bare(string[] _)
    {
        var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)e.Pos.X, z = (int)e.Pos.Z; var a = sapi.World.BulkBlockAccessor; for (int i = -115; i <= 60; i++) for (int j = -40; j <= 40; j++) { if (Math.Abs(i) < 3 && Math.Abs(j) < 3) continue; int g = World.GetTerrainMapheightAt(new BlockPos(x + i, 0, z + j, 0)), top = World.GetRainMapHeightAt(x + i, z + j); for (int y = g + 1; y <= top + 1; y++) { var p = new BlockPos(x + i, y, z + j, 0); if (World.GetBlock(p) is { Id: not 0 } b && !b.IsLiquid()) a.SetBlock(0, p); } } a.Commit(); Say("bare");
    }
    /// <summary>To a latitude, so many blocks east: goto lat east. Waits for the land there.</summary>
    void Goto(string[] a)
    {
        var v = D(a); var g = Weather.Server.Sky.Globe; var e = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)(Spawn.X + v[1]), z = (int)(Spawn.Z + (v[0] - g.Degrees(Spawn.Z).V) / g.Degrees(Spawn.Z).Z); Later("goto");
        sapi.WorldManager.LoadChunkColumnPriority((x - 48) / 32, (z - 48) / 32, (x + 48) / 32, (z + 48) / 32, new ChunkLoadOptions { OnLoaded = () => { int top = 0; for (int i = -20; i <= 20; i++) for (int j = -20; j <= 20; j++) top = Math.Max(top, World.GetRainMapHeightAt(x + i, z + j)); int planks = Block("game:planks-oak-ud"); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) World.SetBlock(planks, new BlockPos(x + i, top + 3, z + j, 0)); e.TeleportToDouble(x + .5, top + 4, z + .5); var c = World.GetClimateAt(new BlockPos(x, sapi.World.SeaLevel, z, 0), EnumGetClimateMode.WorldGenValues); Say($"at {N(v[0])} degrees, climate {N(c.Rainfall, "0.00")}, {N(c.Temperature)} C, standing at {top + 4}"); Finish(); } });
    }

    /// <summary>Forward to a time of the year, in twelfths, and an hour: date month hour. The time in between passes at once.</summary>
    void Date(string[] a)
    {
        var v = D(a); var c = sapi.World.Calendar; double year = c.DaysPerYear, day = Math.Floor(v[0] / 12 * year) + v[1] / c.HoursPerDay, now = c.TotalDays % year, way = (day - now + year) % year; c.Add((float)(way * c.HoursPerDay)); if (sapi.ModLoader.GetModSystem<Vintagestory.GameContent.SystemTemporalStability>()?.StormData is { } odd) { odd.nowStormActive = false; odd.nextStormTotalDays = c.TotalDays + 1000; } Say($"month {c.Month}, hour {N(c.HourOfDay)}, season {c.GetSeason(sapi.World.AllOnlinePlayers[0].Entity.Pos.AsBlockPos)}");
    }
    void To(int x, int z, string what)
    {
        Later(what); var e = sapi.World.AllOnlinePlayers[0].Entity; sapi.WorldManager.LoadChunkColumnPriority((x - 48) / 32, (z - 48) / 32, (x + 48) / 32, (z + 48) / 32, new ChunkLoadOptions { OnLoaded = () =>
        { int top = 0, w = Block("game:planks-oak-ud"); for (int i = -20; i <= 20; i++) for (int j = -20; j <= 20; j++) top = Math.Max(top, World.GetRainMapHeightAt(x + i, z + j)); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) World.SetBlock(w, new BlockPos(x + i, top + 3, z + j, 0)); e.TeleportToDouble(x + .5, top + 4, z + .5); Say($"standing at {top + 4}, {N(top - sapi.World.SeaLevel, "0")} above the sea"); Finish(); } });
    }
    /// <summary>The top of the highest hill or the floor of the deepest valley near the start, with a windsock beside the player: hill top, hill floor.</summary>
    void Hill(string[] a)
    {
        Later("hill"); int c0 = (int)Spawn.X / 32, d0 = (int)Spawn.Z / 32, sign = a.Length > 0 && a[0] == "floor" ? -1 : 1; const int Far = 9; var w = Weather.Server;
        sapi.WorldManager.LoadChunkColumnPriority(c0 - Far, d0 - Far, c0 + Far, d0 + Far, new ChunkLoadOptions { OnLoaded = () =>
        {
            w.Hills.Forget(); w.Forget(); double best = 0; int x = 0, z = 0; for (int cx = c0 - Far; cx <= c0 + Far; cx++) for (int cz = d0 - Far; cz <= d0 + Far; cz++) { if (World.GetMapChunk(cx, cz)?.WorldGenTerrainHeightMap is not { } map) continue; for (int i = 4; i < 32; i += 8) for (int j = 4; j < 32; j += 8) { double top = map[j * 32 + i] + 1 - w.Sea, over = sign * (top - w.Hills.At(cx * 32 + i, cz * 32 + j).Land); if (top >= 1 && over > best) { best = over; x = cx * 32 + i; z = cz * 32 + j; } } }
            if (best < 3) { Say($"FAIL no hill or valley near the start, {N(best)} blocks at most"); bad++; Finish(); return; } int y = 0, planks = Block("game:planks-oak-ud"); for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) y = Math.Max(y, World.GetRainMapHeightAt(x + i, z + j)); y++;
            for (int i = -1; i <= 3; i++) for (int j = -1; j <= 1; j++) World.SetBlock(planks, new BlockPos(x + i, y, z + j, 0)); World.SetBlock(planks, new BlockPos(x + 3, y + 1, z, 0)); World.SetBlock(Block("weatherwerks:windsock"), new BlockPos(x + 3, y + 2, z, 0)); sapi.World.AllOnlinePlayers[0].Entity.TeleportToDouble(x + .5, y + 1, z + .5); Say($"standing {N(y - w.Sea, "0")} above the sea, the land here lies {N(best, "0")} {(sign > 0 ? "above" : "below")} the land around"); Finish();
        } });
    }
    static readonly Dictionary<string, System.Func<Cover, bool>> skiesOf = new() { ["clear"] = c => c.Deck < .05 && c.Veil < .2 && c.Heaps < .25 && c.Tower < .05, ["veil"] = c => c.Veil > .5 && c.Deck < .1 && c.Tower < .05, ["front"] = c => c.Deck > .92 && c.Rain is > .2 and < .7 && c.Tower < .1, ["shower"] = c => c.Tower > .5 && c.Rain > .15 && c.Deck < .2 };
    /// <summary>The next sky of a kind in the weather that this world really has, for pictures and for other mods that draw the sky: find clear, veil, front or shower. Worked out from the air model where the player stands, within the next year, between ten and four, and so that it still holds twenty minutes later. The time in between passes at once.</summary>
    void Find(string[] a)
    {
        if (a.Length != 1 || !skiesOf.TryGetValue(a[0], out var fits)) { Say("FAIL find " + string.Join(", ", skiesOf.Keys)); bad++; return; }
        Only(null); var w = Weather.Server; var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; var cal = sapi.World.Calendar; double rain = World.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.WorldGenValues).Rainfall, day = cal.HoursPerDay, from = Now; bool At(double t) => fits(w.Cover(p.X, p.Z, t, rain));
        for (double t = from + .02; t < from + cal.DaysPerYear; t += 1 / 144.0) { double hour = t % 1 * 24; if (hour is < 10 or > 16 || !At(t) || !At(t + 1 / 144.0) || !At(t + 2 / 144.0)) continue; cal.Add((float)((t + 1 / 144.0 - from) * day)); Say($"FOUND {a[0]} after {N(t - from)} days"); SayHere(a); return; }
        Say($"FAIL no {a[0]} here within a year"); bad++;
    }
    /// <summary>To flat land with few trees near a latitude and a free view to the west: open degrees. With "sea" to a shore with the water in the west.</summary>
    void Open(string[] a)
    {
        var w = Weather.Server; var g = w.Sky.Globe; bool sea = a.Length > 1; var e = sapi.World.AllOnlinePlayers[0].Entity; int row = (int)(Spawn.Z + (D(a[..1])[0] - g.Degrees(Spawn.Z).V) / g.Degrees(Spawn.Z).Z), cx = 0, cz = 0; double best = 1e9; LandMap.Server.Patient = true;
        for (int i = -24; i <= 24; i++) for (int j = -3; j <= 3; j++)
        {
            double x = Spawn.X + i * 320, z = row + j * 320, rise = 0, wet = 0; w.Sky.Land.At(x, z, out double top, out double here); if (top < 1 || here > .25) continue; for (int k = 1; k <= 4; k++) { w.Sky.Land.At(x - k * 70, z, out double t, out double s); rise = Math.Max(rise, Math.Abs(t - top)); wet += s / 4; }
            double score = rise + .4 * top + 3 * Math.Max(0, top - 14) + 40 * (World.GetClimateAt(new BlockPos((int)x, sapi.World.SeaLevel, (int)z, 0), EnumGetClimateMode.WorldGenValues)?.ForestDensity ?? .3) + (sea ? 80 * (1 - wet) : 40 * wet); if (score < best) { best = score; cx = (int)x; cz = (int)z; }
        }
        LandMap.Server.Patient = false; Later("open"); int reach = 144; sapi.WorldManager.LoadChunkColumnPriority((cx - reach) / 32, (cz - reach) / 32, (cx + reach) / 32, (cz + reach) / 32, new ChunkLoadOptions { OnLoaded = () =>
        {
            double least = 1e9; int bx = cx, bz = cz; for (int x = cx - 24; x <= cx + reach - 16; x += 6) for (int z = cz - reach + 24; z <= cz + reach - 24; z += 6)
            { int ground = World.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)), top = World.GetRainMapHeightAt(x, z); if (top != ground || World.GetBlock(new BlockPos(x, top, z, 0)).IsLiquid()) continue; double worst = -9; for (int d = 8; d <= 116; d += 6) for (int k = -1; k <= 1; k++) worst = Math.Max(worst, (World.GetRainMapHeightAt(x - d, z + k * (3 + d / 10)) - ground - 4.5) / d); if (sea && !World.GetBlock(new BlockPos(x - 70, World.GetRainMapHeightAt(x - 70, z), z, 0)).IsLiquid()) worst += .5; worst += .03 * Math.Max(0, ground - sapi.World.SeaLevel - 14); if (worst < least) { least = worst; bx = x; bz = z; } }          // not up in the clouds
            int y = World.GetTerrainMapheightAt(new BlockPos(bx, 0, bz, 0)); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) World.SetBlock(Block("game:planks-oak-ud"), new BlockPos(bx + i, y + 3, bz + j, 0)); if (!e.Alive) e.Revive(); e.TeleportToDouble(bx + .5, y + 4, bz + .5);
            Say($"OPEN at {bx - (int)Spawn.X} {bz - (int)Spawn.Z}, {y - sapi.World.SeaLevel} above the sea, the view to the west rises by {N(100 * least)} in a hundred"); Finish();
        } });
    }
    /// <summary>From the look-out down to the ground beside it, alive and well.</summary>
    void Down(string[] _) { var e = sapi.World.AllOnlinePlayers[0].Entity; if (!e.Alive) e.Revive(); int x = (int)e.Pos.X + 4, z = (int)e.Pos.Z; e.TeleportToDouble(x + .5, World.GetTerrainMapheightAt(new BlockPos(x, 0, z, 0)) + 1, z + .5); e.WatchedAttributes.GetTreeAttribute("health")?.SetFloat("currenthealth", 15); e.WatchedAttributes.MarkPathDirty("health"); Say("on the ground"); }
    (int X, int Z)? found;
    /// <summary>The two sides of a range in a west wind: range find, then range west and range east. The air is the same at both, only the land is not.</summary>
    void Range(string[] a)
    {
        double km = Weather.Server.Sky.Globe.KmPerBlock; var land = Weather.Server.Sky.Land; LandMap.Server.Patient = true;
        if (a[0] == "find")
        {
            double best = 0; for (int i = -40; i <= 40; i++) for (int j = -12; j <= 12; j++) { double x = Spawn.X + i * 384, z = Spawn.Z + j * 384; land.At(x, z, out double top, out _); land.At(x - 1100, z, out double w, out double seaW); land.At(x + 1100, z, out double e, out double seaE); double s = top - Math.Max(w, e) - 60 * (seaW + seaE); if (s > best) { best = s; found = ((int)x, (int)z); } }
            LandMap.Server.Patient = false; Check(found != null, $"a range {N(best, "0")} blocks above the land on both sides, {found?.X - (int)Spawn.X} east and {found?.Z - (int)Spawn.Z} south of the start"); return;
        }
        LandMap.Server.Patient = false; var (fx, fz) = found.Value; int at = fx + (a[0] == "west" ? -500 : 900); Only(new[] { new Whirl { X = at, Z = fz - 420 / km, Born = Now - 42, Life = 100, Depth = -22, Size = 420, Pole = -1 } }); To(at, fz, "range");
    }
    /// <summary>A coast with the sea to the west or the east, without any weather from elsewhere.</summary>
    void Coast(string[] a)
    {
        var land = Weather.Server.Sky.Land; LandMap.Server.Patient = true; double best = .5; (int, int)? here = null; for (int i = -60; i <= 60; i++) for (int j = -40; j <= 40; j++) { double x = Spawn.X + i * 512, z = Spawn.Z + j * 512; land.At(x, z, out double top, out double sea); if (sea > .3 || top < 1) continue; foreach (int side in new[] { -1, 1 }) { double wet = 0, dry = 0; for (int k = 1; k <= 4; k++) { land.At(x + side * k * 250, z, out _, out double s1); wet += s1 / 4; land.At(x - side * k * 250, z, out _, out double s2); dry += s2 / 4; } if (wet - dry > best) { best = wet - dry; here = ((int)x, (int)z); Say($"sea to the {(side < 0 ? "west" : "east")}"); } } }
        LandMap.Server.Patient = false; if (here is not var (cx, cz)) { Say("no coast within reach"); return; } Only(Array.Empty<Whirl>()); To(cx, cz, "coast");
    }
    static int struck; static void Struck(Vec3d pos) { struck++; }
    /// <summary>Counts the bolts from now on, and says how many there were since.</summary>
    void Strikes(string[] a)
    {
        var h = new HarmonyLib.Harmony("weatherrobot-strikes"); var m = typeof(Vintagestory.GameContent.WeatherSystemServer).GetMethod("SpawnLightningFlash"); if (a.Length > 0 && a[0] == "from") { struck = 0; h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(Robot).GetMethod(nameof(Struck), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic))); return; }
        Say($"STRIKES {struck}"); h.UnpatchAll("weatherrobot-strikes");
    }
    /// <summary>Every recipe laid out in the crafting grid, with the first thing that fits in each place.</summary>
    void Craft(string[] a)
    {
        var who = sapi.World.AllOnlinePlayers[0]; var made = new System.Collections.Generic.HashSet<string>(); foreach (var r in sapi.World.GridRecipes.Where(r => r.Output?.ResolvedItemStack?.Collectible.Code.Domain == "weatherwerks"))
        {
            var slots = Enumerable.Range(0, 9).Select(i => (ItemSlot)new DummySlot()).ToArray(); for (int y = 0; y < r.Height; y++) for (int x = 0; x < r.Width; x++) { var want = r.ResolvedIngredients[y * r.Width + x]; if (want == null) continue; var c = want.ResolvedItemStack?.Collectible ?? sapi.World.Collectibles.FirstOrDefault(q => q.Code != null && q.ItemClass == want.Type && WildcardUtil.Match(want.Code, q.Code, want.AllowedVariants)); if (c != null) slots[y * 3 + x].Itemstack = new ItemStack(c, want.Quantity); }
            if (r.Matches(who, sapi.World, slots, 3)) made.Add(r.Output.ResolvedItemStack.Collectible.FirstCodePart());
        }
        Check(made.Count == 7, "can be made in the crafting grid: " + string.Join(", ", made));
    }
}
