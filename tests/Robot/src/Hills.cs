using System; using System.Linq; using System.Reflection;
using Vintagestory.API.Common; using Vintagestory.API.Common.Entities; using Vintagestory.API.MathTools; using Vintagestory.API.Server; using Vintagestory.GameContent; using Vintagestory.GameContent.Mechanics; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>A ridge from north to south, 40 high, is written into the game's own map of the heights of a flat world. The wind comes from the west. What do vanes, mills, people and crops get on it and behind it?</summary>
    void Ridge(string[] _)
    {
        Later("hills"); var w = Weather.Server; int sea = sapi.World.SeaLevel, x0 = (int)Spawn.X, z0 = (int)Spawn.Z, c0 = x0 / 32, d0 = z0 / 32; const int Long = 20, Wide = 9;
        double High(double x) => 40 * Math.Exp(-(x - x0) * (x - x0) / 6400);
        void Go()
        {
            void Write(System.Func<double, double> high) { for (int cx = c0 - Long; cx <= c0 + Long; cx++) for (int cz = d0 - Wide; cz <= d0 + Wide; cz++) { var map = World.GetMapChunk(cx, cz).WorldGenTerrainHeightMap; for (int i = 0; i < 1024; i++) map[i] = (ushort)Math.Round(sea - 1 + high(cx * 32 + i % 32 + .5)); } w.Hills.Forget(); w.Forget(); }
            // South of a low the wind of the northern half comes from the west.
            Only(new[] { new Whirl { X = x0, Z = z0 - 2100, Born = Now - 45, Life = 100, Depth = -25, Size = 420, Pole = -1 } }); double Asked(double x, double y) => World.GetWindSpeedAt(new Vec3d(x, y, z0 + .5)) is var v ? Math.Sqrt(v.X * v.X + v.Z * v.Z) * 15 : 0; int[] at = { 0, 130, 200, 450 };
            Write(_ => 0); var sides = World.GetWindSpeedAt(new Vec3d(x0, sea + 1, z0)); var open = new double[2]; w.OpenWind(x0 + 130, z0, open); var plain = at.Select(d => Asked(x0 + d, sea + 1)).ToArray(); Say($"on the plain {N(plain[0])} m/s, {N(sides.X * 15)} east {N(sides.Z * 15)} south"); Check(w.Shadows, "without Atlas Core beside it hills cast their shadow");
            double Turns(int d, double ground) { var pos = new BlockPos(x0 + d, sea + (int)ground + 8, z0, 0); var b = sapi.World.SearchBlocks(new AssetLocation("game:windmillrotor-*-east")).FirstOrDefault() ?? sapi.World.SearchBlocks(new AssetLocation("game:windmillrotor-east")).First(); World.SetBlock(b.Id, pos); var m = World.GetBlockEntity(pos).GetBehavior<BEBehaviorWindmillRotor>(); typeof(BEBehaviorWindmillRotor).GetMethod("CheckWindSpeed", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, new object[] { 1f }); double v = (double)typeof(BEBehaviorWindmillRotor).GetField("windSpeed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(m); World.SetBlock(0, pos); return v; }
            double millPlain = Turns(0, 0);
            // Down in a gorge 50 deep, without the shadow, as it is beside Atlas Core.
            Write(x => 60 - 50 / (1 + Math.Pow((x - x0) / 48, 6))); w.Shadows = false; double millLow = Turns(0, 10), millHigh = Turns(0, 26); w.Shadows = true; Check(millLow > .5 * millPlain && millHigh > 1.12 * millLow, $"on the floor of a gorge 50 deep a mill 8 blocks up works with {N(millLow, "0.00")}, one 24 up with {N(millHigh, "0.00")}, on the plain {N(millPlain, "0.00")}");

            Write(High); var hill = at.Select((d, i) => Asked(x0 + d, sea + High(x0 + d) + 1) / plain[i]).ToArray(); Check(hill[0] is > 1.4 and < 2.1 && hill[1] is > .35 and < .6 && hill[2] > hill[1] && hill[3] is > .93 and < 1.07, $"who asks the game gets {N(hill[0], "0.00")} times the wind of the plain on the top, {N(hill[1], "0.00")} at the foot behind it, {N(hill[2], "0.00")} at 200 blocks and {N(hill[3], "0.00")} at 450");
            double lee = x0 + 130, foot = sea + High(lee); double above = Asked(lee, foot + 45), under = Asked(lee, foot + 1); w.Shadows = false; double above2 = Asked(lee, foot + 45), under2 = Asked(lee, foot + 1), top2 = Asked(x0, sea + 41) / plain[0]; w.Shadows = true; Check(Math.Abs(above - above2) < 1e-6 && under < .55 * under2 && top2 > 1.4, $"45 blocks over the foot the shadow is gone ({N(above)} m/s), at the foot it leaves {N(under)} of {N(under2)}, and without shadows the top is windy all the same");
            var ws = sapi.ModLoader.GetModSystem<WeatherSystemServer>(); double said = ws.WeatherDataSlowAccess.GetWindSpeed(new Vec3d(lee, foot + 1, z0 + .5)) * 15; Check(Math.Abs(said - under) < .3, $"who asks only for strength gets the same, {N(said)} and {N(under)}");
            double millTop = Turns(0, High(x0)), millLee = Turns(130, High(lee)); Check(millTop > 1.15 * millPlain && millLee < .8 * millPlain, $"a mill works with {N(millTop, "0.00")} on the hill, {N(millLee, "0.00")} behind it and {N(millPlain, "0.00")} on the plain");

            // ---- a wall behind the hill: what leaves less counts, not both
            int px = (int)lee, py = (int)Math.Ceiling(foot), stone = Block("game:cobblestone-granite"); double Gets() => w.Strength(px + .5, py + 1, z0 + .5) * w.Shelter(px + .5, py, z0 + .5) * 15; void Wall(int block) { for (int j = -14; j <= 14; j++) for (int k = 0; k < 4; k++) World.SetBlock(block, new BlockPos(px - 3, py + k, z0 + j, 0)); }
            double calm = Gets(); Wall(stone); double both = Gets(); w.Shadows = false; double wall = Gets(); Wall(0); double bare = Gets(); w.Shadows = true; Check(calm < .55 * bare && wall < .3 * bare && Math.Abs(both - wall) < .02 * bare, $"somebody there gets {N(bare)} m/s without hill and wall, {N(calm)} behind the hill, {N(wall)} behind a wall and {N(both)} behind both");

            // ---- a creature that blows, behind the hill: the hill holds nothing of it back, a wall takes its part, and what a storm breaks does not count it
            double East() { w.Wind(px + .5, py + 1, z0 + .5, out double e, out double _); return e * 15; } double e0 = East(), storm0 = w.Force.Blows(px, z0), felt0 = w.Felt(px + .5, py, z0 + .5); Breathes(px - 9.5, py + 1.5, z0 + .5, 40, 0, 10, 0, 0, 0, 3); double adds = East() - e0, own = w.Creatures.At(px + .5, py + 1, z0 + .5, 0, out var breath) ? breath.East : 0, storm1 = w.Force.Blows(px, z0), felt1 = w.Felt(px + .5, py, z0 + .5); Wall(stone); double walled = Gets(); w.Shadows = false; double walled2 = Gets(); w.Shadows = true; Wall(0); Breathes();
            Check(own > 5 && Math.Abs(adds - own) < 1e-6 && walled > wall && Math.Abs(walled - walled2) < .02 * walled2 && storm1 == storm0 && felt1 == felt0 && Math.Abs(East() - e0) < 1e-6, $"a creature that blows with {N(own)} m/s adds {N(adds)} behind the hill, behind a wall there it is {N(walled)} with the hill and {N(walled2)} without, and a storm does not count it");

            // A mill aboard stands in a dimension of its own. There the wind of a creature cannot be told from that of a storm, so it tears nothing. On land, without a creature, the same wind takes all sails.
            var tear = typeof(Force).GetMethod("Sails", BindingFlags.Static | BindingFlags.NonPublic); int Torn(int dimension) { var pos = new BlockPos(px, py + 8, z0, 0); World.SetBlock((sapi.World.SearchBlocks(new AssetLocation("game:windmillrotor-*-east")).FirstOrDefault() ?? sapi.World.SearchBlocks(new AssetLocation("game:windmillrotor-east")).First()).Id, pos); var m = World.GetBlockEntity(pos).GetBehavior<BEBehaviorWindmillRotor>(); HarmonyLib.AccessTools.Field(typeof(BEBehaviorWindmillRotor), "sailLength").SetValue(m, 4); m.Blockentity.Pos.dimension = dimension; for (int k = 0; k < 200; k++) tear.Invoke(null, new object[] { m, 80 / 15.0 }); int left = m.SailLength; m.Blockentity.Pos.dimension = 0; World.SetBlock(0, pos); return left; }
            int ashore = Torn(0); Breathes(px - 9.5, py + 1.5, z0 + .5, 40, 0, 10, 0, 0, 0, 3); int aboard = Torn(1); Breathes(); int alone = Torn(1); Check(ashore == 0 && alone == 0 && aboard == 4, $"80 m/s leave {ashore} of 4 sails on land, {alone} aboard, and {aboard} aboard while a creature blows somewhere");

            // ---- a storm: hay on the hill, on the plain and behind the hill
            int hay = Block("game:hay-normal-ud"); if (hay == 0) hay = sapi.World.Blocks.First(b => b.Code?.Path.StartsWith("hay") == true).Id; double holds = Force.Holds(sapi.World.GetBlock(hay), 2), km = w.Sky.Globe.KmPerBlock, wind = 0; Only(Array.Empty<Whirl>()); double strong = 30; for (; strong < 90; strong += 2) { OnlyTyphoon(x0, z0 - 60 / km, strong); if ((wind = w.Force.Blows(x0 + 130, z0)) > holds * 1.4) break; }
            int Left(int d) { int gx = x0 + d, gy = sea + (int)Math.Ceiling(High(gx)), n = 0; for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) World.SetBlock(hay, new BlockPos(gx + i, gy, z0 + j, 0)); w.Force.Look(gx, z0, w.Force.Blows(gx, z0), 48 * 60 * 60); for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) { var pos = new BlockPos(gx + i, gy, z0 + j, 0); if (World.GetBlock(pos).Id == hay) { n++; World.SetBlock(0, pos); } } return n; }
            int onTop = Left(0), behind = Left(130); Check(wind > holds && onTop < 25 && behind == 49, $"an hour of a storm with gusts of {N(wind)} m/s over the plain, where hay bears {N(holds)}, leave {onTop} of 49 on the hill and {behind} behind it");

            // ---- the wind over open water, for the waves
            OnlyTyphoon(0, 0, 0); Only(new[] { new Whirl { X = x0, Z = z0 - 2100, Born = Now - 45, Life = 100, Depth = -25, Size = 420, Pole = -1 } }); OnlyTwist(lee, z0, 75, 8); var now = new double[2]; bool ok = ((System.Func<double, double, double[], bool>)sapi.ObjectCache["weatherwerks.openwind"])(lee, z0, now); Check(ok && Math.Abs(now[0] - open[0]) + Math.Abs(now[1] - open[1]) < .02 && Math.Sqrt(now[0] * now[0] + now[1] * now[1]) > plain[1], $"the wind over open water stays {N(now[0])} east {N(now[1])} south behind a hill and in a tornado"); Check(!w.OpenWind(lee, z0, null) && !w.OpenWind(lee, z0, new double[1]), "and a list that is too short is no accident"); OnlyTwist(0, 0, 0, 1);

            // ---- what it costs. Twenty players far apart, one question each a tick, all of them on fast mounts: fifteen blocks a second, half a new column of points
            double sum = 0; double Each(int n, Action<int> what) { double best = 1e9; for (int k = 0; k < 5; k++) { double t = Cpu.Now; for (int i = 0; i < n; i++) what(i); best = Math.Min(best, (Cpu.Now - t) / n); } return best; }
            void Ask(double x, double z) { var h = w.Hills.At(x, z); sum += h.Land + h.Hidden(5, 1, .3); } Each(20000, i => Ask(x0 + i % 90, z0 + i % 50)); double known = Each(400000, i => Ask(x0 + i % 90, z0 + i % 50));
            int made = 0; double fresh = Each(40, _ => { w.Hills.Forget(); int m0 = w.Hills.Made; for (int cx = c0 - 4; cx < c0 + Long - 4; cx += 2) for (int cz = d0 - Wide + 1; cz < d0 + Wide - 4; cz += 2) Ask(cx * 32 + 40, cz * 32 + 40); made = w.Hills.Made - m0; }) / made; double tick = 20 * known + 20 * 15 / 32.0 * 2 / 30 * fresh; if (sum == 42) Say("");
            Check(tick < .002, $"twenty players who all travel fast cost {N(tick, "0.00000")} ms a tick, 0.002 allowed: a question more {N(known * 1e6, "0")} ns, a new point {N(fresh * 1000, "0.00")} microseconds");
            Only(null); Finish();
        }
        sapi.WorldManager.LoadChunkColumnPriority(c0 - Long, d0 - Wide, c0 + Long, d0 + Wide, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => sapi.Event.RegisterCallback(_ => { try { Go(); } catch (Exception e) { Say("FAIL hills broke off: " + e); bad++; Finish(); } }, 1000) });
    }
    /// <summary>
    /// A year on land that the game made: how much a mill does and how often a storm reaches the crops, on hills, in valleys and on the land between. Counted three ways: height from the sea as before, height from the land around, and with the shadow of hills on top.
    /// </summary>
    void Balance(string[] _)
    {
        Later("balance"); var w = Weather.Server; int c0 = (int)Spawn.X / 32, d0 = (int)Spawn.Z / 32, sea = sapi.World.SeaLevel; const int Around = 14, Near = 6;
        void Go()
        {
            var sky = w.Sky; var kinds = new[] { "valleys", "ordinary land", "hills" }; var n = new int[3]; var work = new double[3, 3]; var storms = new double[3, 3]; double plain = 0, plainStorms = 0; int all = 0;
            for (int cx = c0 - Near; cx <= c0 + Near; cx++) for (int cz = d0 - Near; cz <= d0 + Near; cz++)
            {
                double x = cx * 32 + 16, z = cz * 32 + 16, top = World.GetMapChunk(cx, cz).WorldGenTerrainHeightMap[16 * 32 + 16] + 1 - sea; if (top < 1) continue; var h = w.Hills.At(x, z); double over = top - h.Land; int kind = over < -4 ? 0 : over > 6 ? 2 : 1; n[kind]++; all++;
                var did = new double[4, 2]; var last = new double[] { -9, -9, -9, -9 }; var hit = new int[4]; int times = 0;
                for (double t = 1.02; t < 109; t += .125)
                {
                    var m = sky.At(x, z, t); times++;
                    for (int way = 0; way < 4; way++)          // from the sea, from the land, with the shadow, and on a plain beside it
                    {
                        double Left(double up, double east, double south) => way == 2 ? 1 - Hills.Takes * h.Hidden(top + up, east, south) : 1; double Above(double up) => way == 0 ? top + up : way == 3 ? up : h.Above(top + up);
                        sky.Wind(m, t, Above(10), 0, out double e, out double s); double k = Left(10, e, s) / Sky.GameWind; did[way, 0] += Math.Min(.6, Math.Abs(e) * k); did[way, 1] += Math.Min(.6, Math.Abs(s) * k);          // counted as in the checks of the air model: the game's own wind gives a mill .34
                        sky.Wind(m, t, Above(2), 0, out e, out s); if (Math.Sqrt(e * e + s * s) * Left(2, e, s) * Force.Gusts * sky.Gust(m, x, z, t, 2) > 24) { if (t - last[way] > .5) hit[way]++; last[way] = t; }
                    }
                }
                for (int way = 0; way < 3; way++) { work[kind, way] += Math.Max(did[way, 0], did[way, 1]) / times; storms[kind, way] += hit[way]; } plain += Math.Max(did[3, 0], did[3, 1]) / times; plainStorms += hit[3];
            }
            Check(all > 60 && n[1] > 20, $"{all} places on land: {n[0]} in valleys, {n[1]} ordinary, {n[2]} on hills"); plain /= all; plainStorms /= all; Say($"on an open plain in this weather: a mill {N(plain, "0.00")}, storms for crops {N(plainStorms)} a year");
            for (int kind = 0; kind < 3; kind++) if (n[kind] > 0) Say($"{kinds[kind]}: a mill gets {N(work[kind, 0] / n[kind], "0.00")} as it was, {N(work[kind, 1] / n[kind], "0.00")} with height from the land, {N(work[kind, 2] / n[kind], "0.00")} with the shadow of hills; a storm reaches the crops {N(storms[kind, 0] / n[kind])}, {N(storms[kind, 1] / n[kind])} and {N(storms[kind, 2] / n[kind])} times a year");
            double mill = work[1, 2] / n[1], crops = storms[1, 2] / n[1]; Check(mill is > .2 and < .5, $"on ordinary land a mill gets {N(mill, "0.00")} over a year, the game's own wind gives .34"); double open = work[1, 1] / n[1], bare = storms[1, 1] / n[1]; Check(open is > .2 and < .5 && bare <= 14, $"and beside Atlas Core, where hills throw no shadow, {N(open, "0.00")} with {N(bare)} storms a year"); Check(crops > .3 * plainStorms && crops <= 14, $"and {N(crops)} storms a year reach the crops there, {N(plainStorms)} on an open plain"); if (n[2] > 3) Check(work[2, 2] / n[2] > 1.1 * mill, "a mill on a hill does more"); if (n[0] > 3) { double low = work[0, 1] / n[0], calm = work[0, 2] / n[0]; Check(calm < .95 * mill, "and one in a valley less"); Check(low >= .12, $"but it does not stand still: {N(low, "0.00")} without the shadow of hills, .12 asked for"); Check(calm > .25 * mill, $"and {N(calm, "0.00")} with it, at least a quarter of one on ordinary land"); } Finish();
        }
        sapi.WorldManager.LoadChunkColumnPriority(c0 - Around, d0 - Around, c0 + Around, d0 + Around, new ChunkLoadOptions { KeepLoaded = true, OnLoaded = () => sapi.Event.RegisterCallback(_ => { try { Go(); } catch (Exception e) { Say("FAIL balance broke off: " + e); bad++; Finish(); } }, 1000) });
    }
}
