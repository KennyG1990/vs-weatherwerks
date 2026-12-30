using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq;
using Vintagestory.API.Client; using Vintagestory.API.Common; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent; using WeatherWerks; using WeatherWerks.Air;

/// <summary>Runs inside the game and asks it for the weather in the way every other mod does. The commands are for the test scripts only.</summary>
public sealed partial class Robot : ModSystem
{
    ICoreServerAPI sapi; ICoreClientAPI capi; int bad;
    void Say(string s) => sapi.Logger.Notification("[wt] " + s); void Check(bool ok, string what) { Say((ok ? "PASS " : "FAIL ") + what); if (!ok) bad++; }
    static string N(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);
    IBlockAccessor World => sapi.World.BlockAccessor; double Now => sapi.World.Calendar.TotalDays; Vec3d Spawn => sapi.World.DefaultSpawnPosition.XYZ;

    public override double ExecuteOrder() => 2;
    /// <summary>How deep the snow gets is read once, when the world starts.</summary>
    public override void StartPre(ICoreAPI api) { if (api.Side == EnumAppSide.Server && Environment.GetEnvironmentVariable("WTSNOW") is { Length: > 0 } snow) api.World.Config.SetString("weatherwerksSnow", snow); }
    public override void StartServerSide(ICoreServerAPI api)
    {
        sapi = api; var parts = new Dictionary<string, Action<string[]>> { ["tore"] = Tore, ["bare"] = Bare, ["cell"] = Cell, ["low"] = Low, ["keep"] = Keep, ["put"] = Put, ["real"] = _ => { Only(null); }, ["say"] = SayHere, ["stand"] = Stand, ["land"] = LandTrue, ["climate"] = NewClimate, ["oldland"] = OldLand, ["together"] = Together, ["cost"] = CostOf, ["year"] = YearHere, ["snow"] = SnowHere, ["deep"] = Deep, ["hill"] = Hill, ["find"] = Find, ["breathe"] = q => Breathes(Cold(q, sapi.World.AllOnlinePlayers[0].Entity.Pos)), ["airs"] = Airs, ["beasts"] = Beasts, ["hills"] = Ridge, ["balance"] = Balance, ["ships"] = Ships, ["leave"] = Leave, ["show"] = Show, ["goto"] = Goto, ["open"] = Open, ["down"] = Down, ["mills"] = Mills, ["hang"] = Hang, ["order"] = Order, ["hooks"] = HooksFit, ["date"] = Date, ["range"] = Range, ["coast"] = Coast, ["strikes"] = Strikes, ["craft"] = Craft, ["storm"] = Storm, ["twist"] = Twist, ["twister"] = q => { var v = D(q); var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; OnlyTwist(p.X - v[0], p.Z - v[1], v[2], v[3], v.Length > 4 ? v[4] : 0, v.Length > 5 && v[5] > 0); Say($"{N(v[2])} m/s at {N(-v[0])} {N(-v[1])}"); }, ["body"] = Body, ["born"] = Born, ["house"] = House, ["away"] = Away, ["cellar"] = Cellar, ["typhoon"] = q => { var v = D(q); var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; double km = Weather.Server.Sky.Globe.KmPerBlock; Only(Array.Empty<Whirl>()); OnlyTyphoon(p.X - v[0] / km, p.Z + v[1] / km, v[2]); SayHere(q); }, ["calm"] = _ => { Only(Array.Empty<Whirl>()); }, ["hours"] = q => { sapi.World.Calendar.Add((float)D(q)[0]); } };
        api.ChatCommands.Create("wt").RequiresPrivilege("controlserver").WithArgs(api.ChatCommands.Parsers.Word("part"), api.ChatCommands.Parsers.OptionalAll("more")).HandleWith(a =>
        {
            string part = (string)a[0]; bad = 0; try { parts[part](((string)a[1] ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)); } catch (Exception e) { Say("FAIL " + part + " broke off: " + e); }
            if (busy == null) Say($"DONE {part} {(bad == 0 ? "ALL PASS" : bad + " FAILED")}"); return TextCommandResult.Success();
        });
    }
    static double[] D(string[] a) => a.Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();

    /// <summary>These lows and highs and no others, on both sides. Nothing gives the weather back to the world.</summary>
    static void Only(Whirl[] w) { foreach (var s in new[] { Weather.Server, Weather.Client }) if (s != null) { s.Sky.Only = w; s.Sky.NoBelts = w != null; s.Forget(); } Anew(); }
    /// <summary>The player's side draws, so it has to be asked where it draws.</summary>
    static void Anew() { if (Weather.Client is { } c) Eyes?.Event.EnqueueMainThreadTask(() => SkyView.Now?.Anew(), "weatherrobot-anew"); }
    static ICoreClientAPI Eyes;

    /// <summary>One low in the running game. Four vanes around it, near the ground and high up.</summary>
    void Low(string[] _)
    {
        var sky = Weather.Server.Sky; double km = sky.Globe.KmPerBlock, x = Spawn.X, z = Spawn.Z, far = 420 / km; bool north = sky.Globe.Degrees(z).V > 0; int sea = sapi.World.SeaLevel; Say($"{N(km * 1000, "0")} m a block, {N(sky.Globe.Degrees(z).V)} degrees, time {N(sky.Globe.Haste, "0.00")} times as fast");
        double t = Now; Only(new[] { new Whirl { X = x, Z = z, Born = t - 45, Life = 100, Depth = -25, Size = 420, Pole = north ? -1 : 1 } });
        foreach (var (above, from, to) in new[] { (2, 15.0, 50.0), (110, -4.0, 8.0) })
        {
            bool ok = true; string saw = ""; foreach (var (dx, dz, dir) in new[] { (far, 0.0, 0.0), (0.0, -far, 270.0), (-far, 0.0, 180.0), (0.0, far, 90.0) })
            { var w = World.GetWindSpeedAt(new Vec3d(x + dx, sea + above, z + dz)); double b = Math.Atan2(w.X, -w.Z) * 180 / Math.PI, round = north ? dir : dir + 180, lean = (b - round + 900) % 360 - 180, inward = north ? -lean : lean; ok &= inward > from && inward < to; saw += $" {N((b + 360) % 360, "0")} at {N(w.Length() * 15)} m/s;"; }
            Check(ok, $"four vanes {above} blocks up turn round the low, leaning in {from} to {to} degrees:{saw}");
        }
        int right = 0; for (int i = 0; i < 24; i++) { double an = i * Math.PI / 12, dx = far * Math.Cos(an), dz = far * Math.Sin(an); var w = World.GetWindSpeedAt(new Vec3d(x + dx, sea + 5, z + dz)); double side = w.X * -dz - w.Z * -dx; if (north ? side < 0 : side > 0) right++; }
        Check(right == 24, $"back to the wind, the low is on the {(north ? "left" : "right")} at {right} of 24 places");
        double inMiddle = Weather.Server.Mass(x, z, t).Pressure.V, outside = Weather.Server.Mass(x + 3 * far, z, t).Pressure.V; Check(inMiddle < 992 && outside > 1010, $"the glass shows {N(inMiddle)} in the middle and {N(outside)} outside");
        var ws = sapi.ModLoader.GetModSystem<WeatherSystemServer>(); double said = ws.WeatherDataSlowAccess.GetWindSpeed(new Vec3d(x + far, sea + 5, z)), asked = World.GetWindSpeedAt(new Vec3d(x + far, sea + 5, z)).Length(); Check(Math.Abs(said - asked) < .02, $"who asks only for strength gets the same: {N(said, "0.000")} and {N(asked, "0.000")}");
        // Rain that somebody orders by command has a cloud to fall from, and dry weather by command an open sky.
        Cover Ordered(float? v, double at) { ws.OverridePrecipitation = v; var c = Weather.Server.Cover(at, z + 5, t, .5); ws.OverridePrecipitation = null; return c; } Cover open = Ordered(null, x + 5 * far), wet = Ordered(.8f, x + 5 * far), inLow = Ordered(null, x + 5), dry = Ordered(-1f, x + 5);
        Check(open.Rain == 0 && wet.Rain > .7 && wet.Deck > .9 && inLow.Rain > 0 && dry.Rain == 0 && dry.Deck < .1, $"rain by command has its cloud, {N(open.Deck, "0.00")} becomes {N(wet.Deck, "0.00")} of the sky, and dry weather by command an open sky, {N(inLow.Deck, "0.00")} becomes {N(dry.Deck, "0.00")}");
        // Without the mod the game's own code answers, and it knows only the east.
        var keep = Weather.Server; ws.getOrCreateWeatherSimForRegion((int)x / 512, (int)z / 512)?.SetWindPattern("storm", true); Weather.Server = null; var own = World.GetWindSpeedAt(new Vec3d(x, sea + 5, z)); Weather.Server = keep; Check(own.X > .1 && own.Z == 0, $"without the air model the game's wind has no south part: {N(own.X, "0.000")} {N(own.Z, "0.000")}");
        Only(null);
    }

    /// <summary>A hundred places and days, written down, and held against what an earlier run wrote down.</summary>
    void Keep(string[] a)
    {
        var w = Weather.Server; var r = new Random(7); var lines = new List<string> { "seed " + sapi.World.Seed };
        for (int i = 0; i < 100; i++) { double x = Spawn.X + (r.NextDouble() - .5) * 120000, z = Spawn.Z + (r.NextDouble() - .5) * 120000, t = 400 * r.NextDouble(); var m = w.Mass(x, z, t); var c = w.Cover(x, z, t, .5); w.Sky.Wind(m, t, 10, 0, out double e, out double s); lines.Add(string.Join(" ", new[] { x, z, t, m.Pressure.V, m.Warmth.V, e, s, c.Rain, c.Deck }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))); }
        string to = Path.Combine(Vintagestory.API.Config.GamePaths.DataPath, "kept.txt"); if (!File.Exists(to)) { File.WriteAllLines(to, lines); Say("wrote down 100 places"); return; }
        var were = File.ReadAllLines(to); bool same = were.Skip(1).SequenceEqual(lines.Skip(1)), seed = were[0] == lines[0]; Check(same == seed, seed ? $"the same weather after a restart at {lines.Skip(1).Zip(were.Skip(1)).Count(p => p.First == p.Second)} of 100 places" : "another seed has other weather");
    }

    /// <summary>For pictures: a low or a high stands still, with the player so many kilometres east and north of its middle. put depth size contrast east north</summary>
    void Put(string[] a)
    {
        var v = D(a); var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; double km = Weather.Server.Sky.Globe.KmPerBlock; bool north = Weather.Server.Sky.Globe.Degrees(p.Z).V > 0;
        Only(new[] { new Whirl { X = p.X - v[3] / km, Z = p.Z + v[4] / km, Born = Now - 42, Life = 100, Depth = v[0], Size = v[1], Contrast = v[2], Pole = north ? -1 : 1 } }); SayHere(a);
    }
    void SayHere(string[] _)
    {
        var p = sapi.World.AllOnlinePlayers[0].Entity.Pos; var w = Weather.Server; var cl = World.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.NowValues); var m = w.Mass(p.X, p.Z, Now); var c = w.Cover(p.X, p.Z, Now, cl.WorldgenRainfall); w.Wind(p.X, p.Y, p.Z, out double e, out double s);
        Say($"AIR {N(m.Pressure.V)} hPa, wind from {N((Math.Atan2(-e, s) * 180 / Math.PI + 360) % 360, "0")} at {N(Math.Sqrt(e * e + s * s) * 15)} m/s, {N(cl.Temperature)} C, rain {N(cl.Rainfall, "0.00")}, climate {N(cl.WorldgenRainfall, "0.00")}, deck {N(c.Deck, "0.00")} veil {N(c.Veil, "0.00")} heaps {N(c.Heaps, "0.00")} tower {N(c.Tower, "0.00")}, clouds {N(SkyView.Now?.Level ?? 0)} up, hour {N(sapi.World.Calendar.HourOfDay)}, humidity {N(100 * w.Humidity(p.X, p.Z, Now, cl.Temperature), "0")} %; player {N(p.Y - w.Sea, "0")} up, land around {N(Math.Max(0, w.Ground(p.X, p.Z, Now).Top), "0")}, snow {World.GetBlock(new BlockPos((int)p.X + 9, World.GetRainMapHeightAt((int)p.X + 9, (int)p.Z), (int)p.Z, 0)).Code.Path}");
    }

    /// <summary>A look-out over the trees, so that pictures show the sky.</summary>
    void Stand(string[] _)
    {
        var p = sapi.World.AllOnlinePlayers[0].Entity; int x = (int)Spawn.X, z = (int)Spawn.Z, top = 0; for (int i = -24; i <= 24; i++) for (int j = -24; j <= 24; j++) top = Math.Max(top, World.GetRainMapHeightAt(x + i, z + j));
        int planks = World.GetBlock(new AssetLocation("game:planks-oak-ud"))?.Id ?? World.GetBlock(new AssetLocation("game:rock-granite")).Id; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) World.SetBlock(planks, new BlockPos(x + i, top + 6, z + j, 0));
        p.TeleportToDouble(x + .5, top + 7, z + .5); Say($"standing at {top + 7}, sea at {sapi.World.SeaLevel}");
    }

    // ------------------------------------------------------------ client
    public override void StartClientSide(ICoreClientAPI api)
    {
        capi = Eyes = api; ClientMore(api); api.ChatCommands.Create("wtlook").WithArgs(api.ChatCommands.Parsers.Float("yaw"), api.ChatCommands.Parsers.Float("pitch")).HandleWith(a =>
        { float yaw = (float)a[0], pitch = (float)a[1]; api.Input.MouseYaw = yaw * GameMath.DEG2RAD; api.Input.MousePitch = pitch * GameMath.DEG2RAD; var p = api.World.Player.Entity.Pos; p.Yaw = api.Input.MouseYaw; p.Pitch = api.Input.MousePitch; return TextCommandResult.Success(); });
        api.ChatCommands.Create("wtclouds").WithArgs(api.ChatCommands.Parsers.Int("mode")).HandleWith(a => { api.Settings.Int["cloudRenderMode"] = (int)a[0]; return TextCommandResult.Success(); });
        api.ChatCommands.Create("wtagree").HandleWith(_ => { int same = 0; var r = new Random(3); var s = Weather.Server; var c = Weather.Client; var p = api.World.Player.Entity.Pos; for (int i = 0; i < 100; i++) { double x = 512000 + p.X + (r.NextDouble() - .5) * 12000, z = p.Z + (r.NextDouble() - .5) * 12000, t = 400 * r.NextDouble(); if (s.Mass(x, z, t).Pressure.V == c.Mass(x, z, t).Pressure.V && s.Cover(x, z, t, .5).Wet == c.Cover(x, z, t, .5).Wet) same++; } api.Logger.Notification($"[wt] {(same == 100 && s != c ? "PASS" : "FAIL")} server and client have the same weather at {same} of 100 places around the player on 100 days"); return TextCommandResult.Success(); });
    }
}
