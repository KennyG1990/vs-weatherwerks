using System;
using System.Collections.Concurrent;
using System.Linq;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using WeatherWerks.Air;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks
{
    /// <summary>What the player sees and hears of the weather: the clouds, how high they hang and where they go, haze and light. The game draws, this fills in the numbers it draws from.</summary>
    public sealed class SkyView : IDisposable
    {
        public static SkyView Now;
        readonly ICoreClientAPI api; readonly Weather weather; readonly long listener; readonly int size; Sky Sky => weather.Sky;

        public SkyView(ICoreClientAPI api, Weather weather)
        {
            this.api = api; this.weather = weather; size = weather.Game.CloudTileSize; region = api.World.BlockAccessor.RegionSize; Look(1e9f);
            listener = api.Event.RegisterGameTickListener(Look, 50); Now = this; api.ObjectCache[Shared] = (System.Func<double, double, float[], bool>)Over;
        }
        public void Dispose() { api.Event.UnregisterGameTickListener(listener); api.ObjectCache.Remove(Shared); if (Now == this) Now = null; }

        /// <summary>For other mods on the player's computer that draw a sky of their own, without a reference to this one: api.ObjectCache["weatherwerks.sky"] is a System.Func&lt;double, double, float[], bool&gt;.</summary>
        public const string Shared = "weatherwerks.sky";
        /// <summary>The sky over a place (x and z in blocks) now. Fills in, as far as the list is long: closed deck, high veil, heaps, tower, rain or snow, thunder (each 0 to 1), blocks above the sea where the clouds begin, the wind up there in blocks a second as clouds drift, east and south, then blocks to the east and to the south from here to the middle of the nearest typhoon and its strongest wind now in metres a second (below zero where it turns to the right, 0 when none reaches here), blocks above the sea that the tallest cloud here reaches, and blocks from the middle of a typhoon to its strongest wind. This order stays as it is, anything new comes at the end. From any thread. A question costs about two millionths of a second.</summary>
        bool Over(double x, double z, float[] into)
        {
            if (into == null) return false; double days = weather.Now, w = RainOf(x, z); var m = Sky.At(x, z, days); var g = Sky.Under(m, x, z, days); var c = Sky.Clouds(m, x, z, days, w, g); if (weather.Game.OverridePrecipitation is { } order) Sky.Ordered(ref c, order);
            double at = Math.Max(0, g.Top) + Sky.Edge(c, Sky.Gap(m, days, w, c.Wet, c.Shade, g)); Sky.Wind(m, days, at, 0, out double e, out double s); double k = Drifting, storm = Sky.Nearest(x, z, days, out double te, out double ts);
            for (int i = 0; i < into.Length; i++) into[i] = (float)(i switch { 0 => c.Deck, 1 => c.Veil, 2 => c.Heaps, 3 => c.Tower, 4 => c.Rain, 5 => c.Thunder, 6 => at, 7 => e * k, 8 => s * k, 9 => te, 10 => ts, 11 => storm, 12 => at + Sky.Tall(c), 13 => Typhoon.Wall / Sky.Globe.KmPerBlock, _ => 0 }); return true;
        }
        /// <summary>Metres a second of wind in blocks a second on the map.</summary>
        double Drifting => 86.4 / Sky.Globe.KmPerBlock * Sky.Globe.Haste * 60 * api.World.Calendar.CalendarSpeedMul / (3600 * api.World.Calendar.HoursPerDay);

        // ------------------------------------------------------------ the air where the player is

        /// <summary>Clouds at the player, drawn out over a few seconds.</summary>
        double deck, tower, rain, gap, hail, white; double level = double.NaN, looked = double.NaN; double driftX, driftZ, mist, inCloud, floor, breath; float strength;

        /// <summary>Blocks above the sea where the clouds hang. The land around lifts them with it.</summary>
        public double Level => level;

        /// <summary>Where plants lean, one block long.</summary>
        public float LeanX { get; private set; } = 1; public float LeanZ { get; private set; }

        void Look(float dt)
        {
            var p = api.World.Player?.Entity?.Pos; if (p == null) return; double days = weather.Now, w = RainOf(p.X, p.Z), k = Math.Min(1, dt / 3);
            ref readonly var m = ref weather.Mass(p.X, p.Z, days); var c = weather.Cover(p.X, p.Z, days, w);
            deck += (c.Deck - deck) * k; tower += (c.Tower - tower) * k; rain += (c.Rain - rain) * k; hail = weather.Hail(p.X, p.Z); Ring += (Sky.Ring(c) - Ring) * k; gap = Sky.Gap(m, days, w, c.Wet, c.Shade, weather.Ground(p.X, p.Z, days));
            // One ceiling for the whole sky, so the cloud that matters most here decides. It comes down and goes up a little at a time, as it does outdoors.
            double land = Math.Max(0, weather.Ground(p.X, p.Z, days).Top), low = Sky.Edge(c, gap), veil = c.Veil * (1 - Clamp01(c.Deck * 2 + c.Tower * 3 + c.Heaps)), want = land + Mix(low, 185, veil * veil);
            // After a night's sleep it is there at once, like the clouds themselves.
            bool leapt = !(Math.Abs(days - looked) < .02); looked = days; if (double.IsNaN(level) || k >= 1 || leapt) level = want; else level += Math.Clamp(want - level, -1.2 * dt, 1.2 * dt);
            weather.Game.CloudLevelRel = (float)((weather.Sea + level) / api.World.BlockAccessor.MapSizeY);
            Sky.Wind(m, days, level, 0, out double e, out double s); double scale = Drifting; driftX = e * scale; driftZ = s * scale;
            strength = (float)weather.Strength(p.X, Math.Max(p.Y, weather.Sea), p.Z);
            weather.Wind(p.X, Math.Max(p.Y, weather.Sea), p.Z, out double le, out double ls); double lx = LeanX + le * dt * 3, lz = LeanZ + ls * dt * 3, ll = Math.Sqrt(lx * lx + lz * lz); if (ll > .01) { LeanX = (float)(lx / ll); LeanZ = (float)(lz / ll); }
            // Fog lies on the ground when the air is full and hardly moves. Rain washes it out. And who climbs into the cloud has it around.
            double ground = api.World.BlockAccessor.GetRainMapHeightAt((int)p.X, (int)p.Z) - weather.Sea, slow = weather.Over(p.X, weather.Sea, p.Z) * Sky.GameWind; mist += (Step(gap, 1.25, .62) * (1 - Step(slow, 2.5, 6)) * (1 - Step(c.Rain, 0, .06)) - mist) * k; floor = k >= 1 ? ground : floor + Math.Clamp(ground - floor, -4 * dt, 4 * dt);
            // As far up as the cloud is drawn, and in a tower as well as in a deck.
            double tall = Math.Max(24, Sky.Tall(c)); inCloud = Math.Max(deck, Step(tower, .2, .6)) * Step(p.Y - weather.Sea, level - 3, level + 5) * (1 - Step(p.Y - weather.Sea, level + tall, level + tall + 10)); Far(p, dt); breath += ((weather.Creatures.At(p.X, p.Y, p.Z, 0, out var b) ? b.Fog : 0) - breath) * Math.Min(1, dt); if ((blown -= dt) <= 0) { blown = 1; whiter = White(p, c.Rain); } white += (whiter - white) * Math.Min(1, dt / 2);
        }

        float blown; double whiter;
        /// <summary>A blizzard, 0 to 1: below zero a strong wind lifts dry snow from the ground, and what falls flies past level. Then one hardly sees one's own hand.</summary>
        double White(Vintagestory.API.Common.Entities.EntityPos p, double falls)
        {
            double wind = strength * Sky.GameWind, blow = Step(wind, 8, 17); if (blow <= 0) return 0; var a = api.World.BlockAccessor; double cold = 1 - Step(a.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.NowValues)?.Temperature ?? 9, -2.5, .5); if (cold <= 0) return 0;
            int lies = 0; var at = new BlockPos(0); for (int i = 0; i < 9; i++) { int x = (int)p.X + (i % 3 - 1) * 14, z = (int)p.Z + (i / 3 - 1) * 14, y = a.GetRainMapHeightAt(x, z); if (a.GetBlock(at.Set(x, y, z)).BlockMaterial == EnumBlockMaterial.Snow || a.GetBlock(at.Set(x, y + 1, z)) is { } b && (b.BlockMaterial == EnumBlockMaterial.Snow || b.snowLevel > 0) || a.GetBlock(at.Set(x, y, z)).snowLevel > 0) lies++; }
            // In a cellar or a cave there is none of it.
            return blow * cold * Math.Min(1, .75 * lies / 9 + Step(falls, .05, .4) * .6) * (1 - Step(a.GetRainMapHeightAt((int)p.X, (int)p.Z) - p.Y, 3, 9));
        }
        /// <summary>For trials: how much of a blizzard there is.</summary>
        public double Blizzard => white;
        /// <summary>How clear a ring stands around sun and moon.</summary>
        public double Ring { get; private set; }

        float wait;
        /// <summary>A storm that has not come yet is heard and seen from far off: a rumble and a glow on the clouds, weaker the further away it is.</summary>
        void Far(Vintagestory.API.Common.Entities.EntityPos p, float dt)
        {
            wait -= dt; if (wait > 0) return; wait = 1; var r = api.World.Rand; double way = 250 + 750 * r.NextDouble(), turn = r.NextDouble() * Math.PI * 2; if (weather.Thunder(p.X + way * Math.Cos(turn), p.Z + way * Math.Sin(turn)) < r.NextDouble() * 2.5) return;
            float near = (float)(1 - way / 1100), under = (float)Clamp01((weather.Sea - p.Y) / 30); wait = 2.5f; ((WeatherSystemClient)weather.Game).simLightning?.CreateSceneFlash(.06f + .1f * near, .2f + .5f * near);
            api.Event.RegisterCallback(_ => api.World.PlaySoundAt(new AssetLocation("sounds/weather/lightning-distant.ogg"), 0, 0, 0, null, EnumSoundType.Weather, .7f + .25f * near + .1f * (float)r.NextDouble(), 32, (.15f + .75f * near) * (1 - under)), (int)(way * 4));
        }

        /// <summary>Light and haze. The game asks for this every frame.</summary>
        public void Light(WeatherDataReaderPreLoad reader)
        {
            if (reader != ((WeatherSystemClient)weather.Game).WeatherDataAtPlayer) return; var d = reader.BlendedWeatherData; var a = d.Ambient; float grey = (float)Clamp01(Math.Max(.55 * deck + .45 * rain, .9 * tower)), damp = (float)Sky.Humidity(15, gap);
            a.SceneBrightness.Set(1 - .33f * grey, 1); a.FogBrightness.Set(1 - .42f * grey * (1 - .65f * (float)white), 1); a.CloudBrightness.Set(1, 1); a.CloudDensity.Set((float)deck, 1);
            a.FogDensity.Set(.0007f + .0016f * damp * damp * damp + .0045f * (float)rain, 1); a.FogDensity.Value += (float)(.045 * inCloud + .004 * mist + .06 * white + .05 * breath); a.FlatFogDensity.Set(-.16f * (float)mist, 1); a.FlatFogYPos.Set((float)(floor + 7), 1);
            d.nearLightningRate = d.distantLightningRate = 0; d.lightningMinTemp = 5; d.snowThresholdTemp = Creatures.SnowBelow; d.BlendedPrecType = d.nowPrecType = hail > .3 ? EnumPrecipitationType.Hail : EnumPrecipitationType.Auto; d.curWindSpeed.X = strength;
        }

        // ------------------------------------------------------------ how dry the land is under each cloud

        readonly int region; readonly ConcurrentDictionary<long, float> seen = new(); float last = .5f;

        /// <summary>The rain in the climate of a place. The player's computer only has the map of the land around. Further out the nearest land that is known stands in for it.</summary>
        double RainOf(double x, double z)
        {
            int rx = (int)Math.Floor(x / region), rz = (int)Math.Floor(z / region); long key = ((long)rz << 32) + (uint)rx; var map = api.World.BlockAccessor.GetMapRegion(rx, rz)?.ClimateMap;
            if (map?.Data != null && map.Size > 0 && map.InnerSize > 0) { float r = ((map.GetUnpaddedColorLerped((float)(x / region - rx) * map.InnerSize, (float)(z / region - rz) * map.InnerSize) >> 8) & 255) / 255f; if (!seen.ContainsKey(key)) seen[key] = r; return last = r; }
            if (seen.TryGetValue(key, out float known)) return known;
            double sum = 0, all = 0; for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) if (seen.TryGetValue(((long)(rz + j) << 32) + (uint)(rx + i), out float n)) { double k = 1.0 / (i * i + j * j); sum += n * k; all += k; }
            return all > 0 ? sum / all : last;
        }

        // ------------------------------------------------------------ clouds

        /// <summary>The two ways the game draws clouds keep their tiles in two classes of the same shape.</summary>
        interface ITiles { int Count { get; } void At(int i, out int x, out int z); void Aim(int i, in Tile t); void Step(int i, int most); }
        static short S(double v) => (short)(Clamp01(v) * 32767); static short To(int now, int aim, int most) => (short)(now + Math.Clamp(aim - now, -most, most));

        readonly struct Classic : ITiles
        {
            readonly CloudTile[] t; readonly int row; public Classic(CloudTile[] t, int row) { this.t = t; this.row = row; } public int Count => t.Length;
            public void At(int i, out int x, out int z) { x = t[i].GridXOffset; z = t[i].GridZOffset; }
            public void Aim(int i, in Tile l) { var c = t[i]; c.TargetThickness = S(l.Thick); c.TargetBrightnes = S(l.Bright); c.TargetThinCloudMode = S(l.Flat); c.TargetCloudOpaquenes = S(l.Dense); c.TargetUndulatingCloudMode = 0; }
            public void Step(int i, int most)
            {
                var c = t[i]; c.SelfThickness = To(c.SelfThickness, c.TargetThickness, most); c.Brightness = To(c.Brightness, c.TargetBrightnes, most); c.ThinCloudMode = To(c.ThinCloudMode, c.TargetThinCloudMode, most); c.CloudOpaqueness = To(c.CloudOpaqueness, c.TargetCloudOpaquenes, most); c.UndulatingCloudMode = To(c.UndulatingCloudMode, 0, most);
                // Each tile knows how thick its neighbours are, for its sides.
                if (i % row > 0) t[i - 1].NorthTileThickness = c.SelfThickness; if (i % row < row - 1) t[i + 1].SouthTileThickness = c.SelfThickness; if (i + row < t.Length) t[i + row].EastTileThickness = c.SelfThickness; if (i >= row) t[i - row].WestTileThickness = c.SelfThickness;
            }
        }
        readonly struct Fluffy : ITiles
        {
            readonly FluffyClouds.CloudTile[] t; public Fluffy(FluffyClouds.CloudTile[] t) => this.t = t; public int Count => t.Length;
            public void At(int i, out int x, out int z) { x = t[i].GridXOffset; z = t[i].GridZOffset; }
            public void Aim(int i, in Tile l) { var c = t[i]; c.TargetThickness = S(l.Thick); c.TargetBrightnes = S(l.Bright); c.TargetThinCloudMode = S(l.Flat); c.TargetCloudOpaquenes = S(l.Dense); c.TargetUndulatingCloudMode = 0; }
            public void Step(int i, int most) { var c = t[i]; c.SelfThickness = To(c.SelfThickness, c.TargetThickness, most); c.Brightness = To(c.Brightness, c.TargetBrightnes, most); c.ThinCloudMode = To(c.ThinCloudMode, c.TargetThinCloudMode, most); c.CloudOpaqueness = To(c.CloudOpaqueness, c.TargetCloudOpaquenes, most); c.UndulatingCloudMode = To(c.UndulatingCloudMode, 0, most); }
        }

        /// <summary>A sky of 40,000 tiles is not looked at anew every time: some of them each time, a thousand at most.</summary>
        sealed class Turn { public int At, Length; public double Day = double.NaN; public int Age; public float? Order; }
        readonly Turn classic = new(), fluffy = new(); int again = 1;
        /// <summary>The whole sky at once, after the weather or the clock was set.</summary>
        public void Anew() { again++; Look(1e9f); }

        static readonly AccessTools.FieldRef<CloudRenderer, CloudTile[]> tiles = AccessTools.FieldRefAccess<CloudRenderer, CloudTile[]>("Tiles"); static readonly AccessTools.FieldRef<CloudRenderer, CloudTilesState> state = AccessTools.FieldRefAccess<CloudRenderer, CloudTilesState>("offThreadState");

        public bool Paint(CloudRenderer r, int speed) { var s = state(r); Paint(new Classic(tiles(r), r.CloudTileLength), classic, s.CenterTilePos, s.WindTileOffsetX, s.WindTileOffsetZ, speed); return true; }
        public bool Paint(FluffyClouds.CloudRendererMap r, int speed) { var s = r.offThreadState; Paint(new Fluffy(r.Tiles), fluffy, s.CenterTilePos, s.WindTileOffsetX, s.WindTileOffsetZ, speed); return true; }

        void Paint<T>(in T t, Turn turn, Vec3i centre, int windX, int windZ, int speed) where T : struct, ITiles
        {
            double days = weather.Now; var order = weather.Game.OverridePrecipitation; int n = t.Count, some = Math.Clamp(n / 8, 200, 1000); bool all = speed >= 32767 || turn.Length != n || turn.Age != again || turn.Order != order || !(Math.Abs(days - turn.Day) < .02); turn.Length = n; turn.Age = again; turn.Order = order; turn.Day = days;
            for (int k = all ? n : some; k > 0; k--)
            {
                int i = turn.At = (turn.At + 1) % n; t.At(i, out int gx, out int gz); double x = (centre.X + gx + .5) * size, z = (centre.Z + gz + .5) * size, w = RainOf(x, z);
                var m = Sky.At(x, z, days); var c = Sky.Clouds(m, x, z, days, w, Sky.Under(m, x, z, days)); if (order is { } v) Sky.Ordered(ref c, v); t.Aim(i, Sky.Look(c, centre.X + gx - windX, centre.Z + gz - windZ));
            }
            for (int i = 0; i < n; i++) t.Step(i, all ? 32767 : 110);          // from nothing to a full cloud in twelve seconds
        }

        // The game adds a drift by dice to three times the strength of the wind. Both cloud skies get the wind that blows up there instead.
        static AccessTools.FieldRef<T, F> Field<T, F>(string name) => AccessTools.FieldRefAccess<T, F>(name);
        static readonly AccessTools.FieldRef<CloudRenderer, long> cDice = Field<CloudRenderer, long>("windChangeTimer"); static readonly AccessTools.FieldRef<CloudRenderer, float> cx = Field<CloudRenderer, float>("cloudSpeedX"), cz = Field<CloudRenderer, float>("cloudSpeedZ"), ctx = Field<CloudRenderer, float>("targetCloudSpeedX"), ctz = Field<CloudRenderer, float>("targetCloudSpeedZ");
        static readonly AccessTools.FieldRef<FluffyClouds.CloudRendererMap, long> fDice = Field<FluffyClouds.CloudRendererMap, long>("windChangeTimer"); static readonly AccessTools.FieldRef<FluffyClouds.CloudRendererMap, float> fx = Field<FluffyClouds.CloudRendererMap, float>("cloudSpeedX"), fz = Field<FluffyClouds.CloudRendererMap, float>("cloudSpeedZ"), ftx = Field<FluffyClouds.CloudRendererMap, float>("targetCloudSpeedX"), ftz = Field<FluffyClouds.CloudRendererMap, float>("targetCloudSpeedZ");
        float Own => 3f * (float)((WeatherSystemClient)weather.Game).WeatherDataAtPlayer.GetWindSpeed(api.World.Player.Entity.Pos.Y);
        public void Drift(CloudRenderer r) { cDice(r) = api.ElapsedMilliseconds + 100000; cx(r) = (float)driftX; cz(r) = ctz(r) = (float)driftZ; ctx(r) = (float)driftX - Own; }
        public void Drift(FluffyClouds.CloudRendererMap r) { fDice(r) = api.ElapsedMilliseconds + 100000; fx(r) = (float)driftX; fz(r) = ftz(r) = (float)driftZ; ftx(r) = (float)driftX - Own; }
    }
}
