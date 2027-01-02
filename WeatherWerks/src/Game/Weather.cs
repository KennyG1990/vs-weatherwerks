using System;
using System.Threading;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>
    /// The air model tied to one world: one for the server, one for the client, which are both in the same process when somebody plays alone. It remembers what it worked out for a place of 16 blocks and a minute of the game,
    /// so that the game can ask as often as it likes.
    /// </summary>
    public sealed class Weather : IDisposable
    {
        public static Weather Server, Client;
        public static Weather Of(ICoreAPI api) => api == null ? null : api.Side == EnumAppSide.Client ? Client : Server;

        public readonly ICoreAPI Api; public readonly WeatherSystemBase Game; public readonly Sky Sky; public readonly int Sea; readonly IGameCalendar calendar;
        public double Now => calendar.TotalDays;
        /// <summary>On the server only.</summary>
        internal SnowRecord Snow; readonly LandMap land; readonly Storms storms; public Storms Bolts => storms;
        /// <summary>What a storm does to things. On the server only.</summary>
        public readonly Force Force; public readonly Tornado Tornado;
        /// <summary>What hills do to the wind.</summary>
        public readonly Hills Hills;
        /// <summary>
        /// Whether a hill casts its shadow of calm. Atlas Core takes the wind for every wave of the server at one ship. As long as it does not ask for the wind over open water instead,
        /// one ship in a sheltered harbour would calm the sea for everybody, so beside Atlas Core the shadow is off.
        /// </summary>
        public bool Shadows;
        const string OpenKey = "weatherwerks.openwind";
        /// <summary>Weather that creatures make around them.</summary>
        public readonly Creatures Creatures;
        /// <summary>Milliseconds that the record of the snow has taken so far, on a thread of its own.</summary>
        public double Beside => Snow?.Beside ?? 0;
        /// <summary>The map of the land around has arrived, or there is none to wait for.</summary>
        public bool HasLand => land == null || land.Known > 0;
        /// <summary>Waits until the record of the snow is as far as it can get now.</summary>
        public void Settle() => Snow?.Settle();
        public void Dispose() { Api.ObjectCache.Remove(OpenKey); Snow?.Dispose(); land?.Dispose(); storms?.Dispose(); Force?.Dispose(); Tornado?.Dispose(); Creatures?.Dispose(); }

        public Weather(ICoreAPI api, WeatherSystemBase game)
        {
            Api = api; Game = game; calendar = api.World.Calendar; Sea = api.World.SeaLevel; var config = api.World.Config;
            // The game's map generator reads the same two settings in the same way.
            double pole = config.GetString("polarEquatorDistance", "50000").ToInt(50000); bool patchy = config.GetString("worldClimate", "realistic") != "realistic";
            Sky = new Sky(new Globe(api.World.Seed, pole, calendar.DaysPerYear, calendar.HoursPerDay, z => calendar.OnGetLatitude(z), patchy)); if (api is Vintagestory.API.Server.ICoreServerAPI server) { Snow = new SnowRecord(server, (WeatherSystemServer)game); storms = new Storms(server, this); Force = new Force(server, this); Tornado = new Tornado(server, this); }
            Sky.Land = land = api is Vintagestory.API.Server.ICoreServerAPI s ? LandMap.Server.For(s, News) : new LandMap.Client((Vintagestory.API.Client.ICoreClientAPI)api, News);
            Creatures = new Creatures(api); Hills = new Hills(new Heights(api.World.BlockAccessor, land, Sea)); Shadows = !api.ModLoader.IsModEnabled("atlasphysics"); api.ObjectCache[OpenKey] = (System.Func<double, double, double[], bool>)OpenWind;
        }

        // ------------------------------------------------------------ what was worked out already

        struct Cell { public long X, Z, T; public int Age; public Mass Mass; public Ground Ground; public Cover Cover; public double For, Climate, Shade; public bool Asked; public Twister Twist; }
        const int Cells = 512; readonly ThreadLocal<Cell[]> cells = new(() => new Cell[Cells]); int age = 1; float? ordered;
        /// <summary>After somebody changed the weather itself: a trial, or a command.</summary>
        public void Forget() => Interlocked.Increment(ref age);

        void News() { Sky.LandChanged(); Forget(); }

        ref Cell At(double x, double z, double days)
        {
            long cx = (long)Math.Floor(x) >> 4, cz = (long)Math.Floor(z) >> 4, ct = (long)Math.Floor(days * 1440);
            ref Cell c = ref cells.Value[(int)((ulong)(cx * 73856093 ^ cz * 19349663 ^ ct * 83492791) % Cells)];
            if (c.Age != age || c.X != cx || c.Z != cz || c.T != ct) { if (Sky.Shift != Game.RainCloudDaysOffset) { Sky.Shift = Game.RainCloudDaysOffset; Forget(); } c.X = cx; c.Z = cz; c.T = ct; c.Age = age; c.For = c.Climate = c.Shade = double.NaN; c.Asked = false; c.Twist = null; c.Mass = Sky.At((cx << 4) + 8, (cz << 4) + 8, (ct + .5) / 1440); c.Ground = Sky.Under(c.Mass, (cx << 4) + 8, (cz << 4) + 8, (ct + .5) / 1440); }
            return ref c;
        }

        /// <summary>The air over a place: pressure, where it comes from, what goes up and down in it.</summary>
        public ref readonly Mass Mass(double x, double z, double days) => ref At(x, z, days).Mass;

        /// <summary>Clouds, rain and thunder over a place whose climate has so much rain (0 to 1, from the map of the world).</summary>
        public ref readonly Cover Cover(double x, double z, double days, double climateRain)
        {
            // In steps of a 256th, so that it does not matter who asked first.
            var order = Game.OverridePrecipitation; if (order != ordered) { ordered = order; Forget(); } ref Cell c = ref At(x, z, days); climateRain = Math.Round(climateRain * 256) / 256;
            if (c.For != climateRain) { c.For = climateRain; c.Cover = Sky.Clouds(c.Mass, (c.X << 4) + 8, (c.Z << 4) + 8, (c.T + .5) / 1440, climateRain, c.Ground); if (order is { } v) Sky.Ordered(ref c.Cover, v); }
            return ref c.Cover;
        }

        /// <summary>The land under the air and upwind of it.</summary>
        public ref readonly Ground Ground(double x, double z, double days) => ref At(x, z, days).Ground;

        // ------------------------------------------------------------ wind

        /// <summary>The rain in the climate here, from the map of the world.</summary>
        double Climate(ref Cell c) { if (double.IsNaN(c.Climate)) { if (Api.World.BlockAccessor.GetClimateAt(new BlockPos((int)(c.X << 4) + 8, Sea, (int)(c.Z << 4) + 8, 0), EnumGetClimateMode.WorldGenValues) is not { } map) return .5; c.Climate = map.Rainfall; } return c.Climate; }

        /// <summary>How often the wind was asked for since the start, about: threads may count over each other.</summary>
        public long Winds;

        /// <summary>The wind at a point as the game counts it: 1 is 15 metres a second. East and south. Without what passes by is without tornado and creatures, for what a storm breaks.</summary>
        public void Wind(double x, double y, double z, out double east, out double south, bool twister = true) => Blow(x, y, z, twister, Shadows, out east, out south, out _);

        /// <summary>
        /// Near the ground the wind is slow. Height counts from the land around and not from the sea: a summit stands up in the strong wind, a valley floor lies in the weak one. Down there the height over the floor counts for a part. Behind a hill it is calmer still.
        /// Left is what the hills have left of it, 1 over open ground.
        /// </summary>
        void Blow(double x, double y, double z, bool twister, bool hills, out double east, out double south, out double left)
        {
            double days = Now; var land = Hills.At(x, z); double above = land.Above(y - Sea); Winds++; ref Cell c = ref At(x, z, days); if (c.Ground.InlandX != 0 || c.Ground.InlandZ != 0) { if (double.IsNaN(c.Shade)) c.Shade = Sky.Clouds(c.Mass, (c.X << 4) + 8, (c.Z << 4) + 8, (c.T + .5) / 1440, .5, c.Ground).Shade; } else c.Shade = 0;
            Sky.Wind(c.Mass, c.Ground, c.Shade, days, above, out east, out south); left = hills ? 1 - Hills.Takes * land.Hidden(y - Sea, east, south) : 1; double k = Sky.Gust(c.Mass, x, z, days, above) * left / Sky.GameWind; if (y < Sea) k /= 1 + (Sea - y) / 4;          // the game lets the wind die away in the ground like this
            east *= k; south *= k; if (!twister) return;
            // What passes by comes from close at hand, and no hill holds it back.
            double e = 0, s = 0, up = 0; if (Twist(ref c) is { } w) w.AddTo(x, z, days, y - Sea - Math.Max(0, c.Ground.Top), ref e, ref s, ref up);          // it leans from where it stands, and that may be a hill
            if (Creatures != null && Creatures.At(x, y, z, 0, out var b)) { e += b.East; s += b.South; } if (e == 0 && s == 0) return;
            e /= Sky.GameWind; s /= Sky.GameWind; double e0 = east / left + e, s0 = south / left + s; east += e; south += s; if (left < 1) left = Math.Min(1, Math.Sqrt((east * east + south * south) / Math.Max(1e-9, e0 * e0 + s0 * s0)));
        }

        /// <summary>How hard it blows over open ground, at least two blocks above the land around, without what a hill or a tornado does to it.</summary>
        public double Over(double x, double y, double z) { Blow(x, Math.Max(y, Sea + Hills.At(x, z).Level(2)), z, false, false, out double e, out double s, out _); return Math.Sqrt(e * e + s * s); }

        /// <summary>
        /// For other mods, without a reference to this one: api.ObjectCache["weatherwerks.openwind"] is a System.Func&lt;double, double, double[], bool&gt; on the server and on the player's side.
        /// x, z, and a list that gets the wind to the east and to the south in metres a second, as it is over open water there: without hills, tornadoes and gusts. That is what makes waves.
        /// </summary>
        public bool OpenWind(double x, double z, double[] into)
        {
            if (into == null || into.Length < 2) return false; double days = Now; ref Cell c = ref At(x, z, days); Sky.Wind(c.Mass, days, 1, 1, out into[0], out into[1]); return true;
        }
        /// <summary>The tornado that can be felt from this square, if there is one.</summary>
        Twister Twist(ref Cell c) { if (!c.Asked) { c.Asked = true; var one = found.Value; c.Twist = Sky.Twisters((c.X << 4) + 8, (c.Z << 4) + 8, (c.T + .5) / 1440, 160, one) > 0 ? one[0] : null; } return c.Twist; }
        readonly ThreadLocal<Twister[]> found = new(() => new Twister[2]);

        /// <summary>Relative humidity, 0 to 1, for air of this temperature.</summary>
        public double Humidity(double x, double z, double days, double celsius) { ref Cell c = ref At(x, z, days); double w = Climate(ref c); var cover = Cover(x, z, days, w); return Sky.Humidity(celsius, Sky.Gap(c.Mass, days, w, cover.Wet, cover.Shade, c.Ground)); }

        /// <summary>The water in the air over a square of 64 blocks for ten minutes of the game, which is twenty seconds of play. It makes two percent of the density at most.</summary>
        struct Water { public long X, Z, T; public int Age, Floor; public double Vapour, Celsius; } readonly ThreadLocal<Water[]> waters = new(() => new Water[256]);
        /// <summary>The air that something flies in: the pressure at sea level, as a barometer shows it, and that of the water vapour at this altitude, both in pascals.</summary>
        public void Air(double x, double y, double z, out double sea, out double vapour)
        {
            double days = Now; sea = At(x, z, days).Mass.Pressure.V * 100; long wx = (long)Math.Floor(x) >> 6, wz = (long)Math.Floor(z) >> 6, wt = (long)Math.Floor(days * 144); ref Water v = ref waters.Value[(int)((wx & 15) | (wz & 15) << 4)];
            if (v.Age != age || v.X != wx || v.Z != wz || v.T != wt)
            {
                int mx = (int)(wx << 6) + 32, mz = (int)(wz << 6) + 32; v.Floor = Math.Max(Sea, Api.World.BlockAccessor.GetRainMapHeightAt(mx, mz)); v.Celsius = Api.World.BlockAccessor.GetClimateAt(new BlockPos(mx, v.Floor, mz, 0), EnumGetClimateMode.ForSuppliedDateValues, days)?.Temperature ?? 15;          // for a day and not for now, or a hot creature in the middle would thin the air of the whole square
                v.Vapour = Humidity(mx, mz, days, v.Celsius) * Sky.Full(v.Celsius); v.X = wx; v.Z = wz; v.T = wt; v.Age = age;
            }
            vapour = Sky.Aloft(v.Vapour, v.Celsius, y - v.Floor);
        }

        /// <summary>How thundery it is here now, 0 to 1. Too cold for thunder it is snow.</summary>
        public double Thunder(double x, double z) { double days = Now; ref Cell c = ref At(x, z, days); double t = Cover(x, z, days, Climate(ref c)).Thunder; return t < .05 || Sky.Globe.Usual(days, c.Mass.Degrees.V) + c.Mass.Warmth.V < 5 ? 0 : t; }

        /// <summary>Hail instead of rain, 0 to 1.</summary>
        public double Hail(double x, double z) { double days = Now; ref Cell c = ref At(x, z, days); return Cover(x, z, days, Climate(ref c)).Hail; }

        /// <summary>And upwards, over sunny ground, slopes and under thunderclouds. The land below is what the game has there now.</summary>
        public double Up(double x, double y, double z)
        {
            double days = Now, above = y - Math.Max(Sea, Api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z)); if (above <= 0) return 0; ref Cell c = ref At(x, z, days); double w = Climate(ref c); var cover = Cover(x, z, days, w);
            double up = Sky.Up(c.Mass, cover, c.Ground, Sky.Gap(c.Mass, days, w, cover.Wet, cover.Shade, c.Ground), x, z, days, above); if (Twist(ref c) is { } t) { double e = 0, s = 0; t.AddTo(x, z, days, above, ref e, ref s, ref up); } if (Creatures != null && Creatures.At(x, y, z, 0, out var b)) up += b.Up; return up / Sky.GameWind;
        }
        // Every block near by, or a thin wall would fall between two looks. Further off it is woods and hills that count, and those are thick.
        static readonly int[] upwind = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 20, 23, 26 };
        /// <summary>
        /// How much of the wind here gets to somebody or something, 0 to 1: less under a roof, and less behind a wall, a wood or a bank, up to ten times as far away as it is high, and most of it up to four times, as behind a windbreak outdoors.
        /// A wall behind a hill does not count on top of it. What leaves less of the wind counts.
        /// </summary>
        public double Shelter(double x, double y, double z) { Blow(x, y + 1, z, true, Shadows, out double e, out double s, out double left); return Gets(x, y, z, e, s, left); }
        /// <summary>The wind that something here gets, as the game counts it: behind hills and walls, without a tornado.</summary>
        public double Felt(double x, double y, double z) { Blow(x, Math.Max(y + 1, Sea + 2), z, false, Shadows, out double e, out double s, out double left); return Math.Sqrt(e * e + s * s) * Gets(x, y, z, e, s, left); }
        double Gets(double x, double y, double z, double e, double s, double left)
        {
            var a = Api.World.BlockAccessor; double roof = a.GetRainMapHeightAt((int)x, (int)z) > y + 1.2 ? .3 : 1, hide = 0, v = Math.Sqrt(e * e + s * s); if (v < .05) return roof; e /= v; s /= v;
            foreach (int far in upwind) { if (hide >= 1) break; double high = a.GetRainMapHeightAt((int)(x - e * far), (int)(z - s * far)) + 1 - y; if (high > .5) hide = Math.Max(hide, Sums.Clamp01((10 * high / far - 1) / 1.5)); }
            return roof * Math.Min(1, (1 - .8 * hide) / left);
        }
        public double Strength(double x, double y, double z, bool twister = true) { Wind(x, y, z, out double e, out double s, twister); return Math.Sqrt(e * e + s * s); }
    }
}
