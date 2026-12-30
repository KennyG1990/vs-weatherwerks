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
        /// <summary>Milliseconds that the record of the snow has taken so far, on a thread of its own.</summary>
        public double Beside => Snow?.Beside ?? 0;
        /// <summary>The map of the land around has arrived, or there is none to wait for.</summary>
        public bool HasLand => land == null || land.Known > 0;
        /// <summary>Waits until the record of the snow is as far as it can get now.</summary>
        public void Settle() => Snow?.Settle();
        public void Dispose() { Api.ObjectCache.Remove(Far); Snow?.Dispose(); land?.Dispose(); storms?.Dispose(); Force?.Dispose(); Tornado?.Dispose(); }

        public Weather(ICoreAPI api, WeatherSystemBase game)
        {
            Api = api; Game = game; calendar = api.World.Calendar; Sea = api.World.SeaLevel; var config = api.World.Config;
            // The game's map generator reads the same two settings in the same way.
            double pole = config.GetString("polarEquatorDistance", "50000").ToInt(50000); bool patchy = config.GetString("worldClimate", "realistic") != "realistic";
            Sky = new Sky(new Globe(api.World.Seed, pole, calendar.DaysPerYear, calendar.HoursPerDay, z => calendar.OnGetLatitude(z), patchy)); if (api is Vintagestory.API.Server.ICoreServerAPI server) { Snow = new SnowRecord(server, (WeatherSystemServer)game); storms = new Storms(server, this); Force = new Force(server, this); Tornado = new Tornado(server, this); }
            Sky.Land = land = api is Vintagestory.API.Server.ICoreServerAPI s ? LandMap.Server.For(s, News) : new LandMap.Client((Vintagestory.API.Client.ICoreClientAPI)api, News);
            api.ObjectCache[Far] = (System.Func<double, double, double, double[], int>)FarStorms;
        }

        /// <summary>For other mods, on the server and on the player's computer, without a reference to this one: api.ObjectCache["weatherwerks.storms"] is a System.Func&lt;double, double, double, double[], int&gt;.</summary>
        public const string Far = "weatherwerks.storms";
        /// <summary>
        /// The storms at sea around a place now: x, z, how many blocks far (20,000 at most), and a list to fill in. Six numbers for each storm: x and z of the middle, metres a second of the strongest wind over water, blocks from the middle to where the gale ends, and blocks a day it goes east and south.
        /// Returns how many there are, never more than fit. If there are more, the strongest stay. In no order. From any thread. Meant for a question every few seconds.
        /// </summary>
        int FarStorms(double x, double z, double blocks, double[] into)
        {
            if (into == null || into.Length < 6 || !(blocks > 0)) return 0; var list = new FarStorm[Math.Min(into.Length / 6, 16)]; int n = Sky.Storms(x, z, Now, Math.Min(blocks, 20000), list);
            for (int i = 0; i < n; i++) { var s = list[i]; int k = i * 6; into[k] = s.X; into[k + 1] = s.Z; into[k + 2] = s.Wind; into[k + 3] = s.Wide; into[k + 4] = s.East; into[k + 5] = s.South; }
            return n;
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

        /// <summary>The wind at a point as the game counts it: 1 is 15 metres a second. East and south.</summary>
        public void Wind(double x, double y, double z, out double east, out double south, bool twister = true)
        {
            double days = Now, above = Math.Max(0, y - Sea); ref Cell c = ref At(x, z, days); if (c.Ground.InlandX != 0 || c.Ground.InlandZ != 0) { if (double.IsNaN(c.Shade)) c.Shade = Sky.Clouds(c.Mass, (c.X << 4) + 8, (c.Z << 4) + 8, (c.T + .5) / 1440, .5, c.Ground).Shade; } else c.Shade = 0;
            Sky.Wind(c.Mass, c.Ground, c.Shade, days, above, out east, out south); double k = Sky.Gust(c.Mass, x, z, days, above) / Sky.GameWind; if (y < Sea) k /= 1 + (Sea - y) / 4;          // the game lets the wind die away in the ground like this
            east *= k; south *= k; if (twister && Twist(ref c) is { } w) { double e = 0, s = 0, up = 0; w.AddTo(x, z, days, y - Sea, ref e, ref s, ref up); east += e / Sky.GameWind; south += s / Sky.GameWind; }
        }
        /// <summary>The tornado that can be felt from this square, if there is one.</summary>
        Twister Twist(ref Cell c) { if (!c.Asked) { c.Asked = true; var one = found.Value; c.Twist = Sky.Twisters((c.X << 4) + 8, (c.Z << 4) + 8, (c.T + .5) / 1440, 160, one) > 0 ? one[0] : null; } return c.Twist; }
        readonly ThreadLocal<Twister[]> found = new(() => new Twister[2]);

        /// <summary>Relative humidity, 0 to 1, for air of this temperature.</summary>
        public double Humidity(double x, double z, double days, double celsius) { ref Cell c = ref At(x, z, days); double w = Climate(ref c); var cover = Cover(x, z, days, w); return Sky.Humidity(celsius, Sky.Gap(c.Mass, days, w, cover.Wet, cover.Shade, c.Ground)); }

        /// <summary>How thundery it is here now, 0 to 1. Too cold for thunder it is snow.</summary>
        public double Thunder(double x, double z) { double days = Now; ref Cell c = ref At(x, z, days); double t = Cover(x, z, days, Climate(ref c)).Thunder; return t < .05 || Sky.Globe.Usual(days, c.Mass.Degrees.V) + c.Mass.Warmth.V < 5 ? 0 : t; }

        /// <summary>Hail instead of rain, 0 to 1.</summary>
        public double Hail(double x, double z) { double days = Now; ref Cell c = ref At(x, z, days); return Cover(x, z, days, Climate(ref c)).Hail; }

        /// <summary>And upwards, over sunny ground, slopes and under thunderclouds. The land below is what the game has there now.</summary>
        public double Up(double x, double y, double z)
        {
            double days = Now, above = y - Math.Max(Sea, Api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z)); if (above <= 0) return 0; ref Cell c = ref At(x, z, days); double w = Climate(ref c); var cover = Cover(x, z, days, w);
            double up = Sky.Up(c.Mass, cover, c.Ground, Sky.Gap(c.Mass, days, w, cover.Wet, cover.Shade, c.Ground), x, z, days, above); if (Twist(ref c) is { } t) { double e = 0, s = 0; t.AddTo(x, z, days, above, ref e, ref s, ref up); } return up / Sky.GameWind;
        }
        // Every block near by, or a thin wall would fall between two looks. Further off it is woods and hills that count, and those are thick.
        static readonly int[] upwind = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 20, 23, 26 };
        /// <summary>How much of the wind gets to somebody or something here, 0 to 1: less under a roof, and less behind a wall, a wood or a hill, up to ten times as far away as it is high, and most of it up to four times, as behind a windbreak outdoors.</summary>
        public double Shelter(double x, double y, double z)
        {
            var a = Api.World.BlockAccessor; double left = a.GetRainMapHeightAt((int)x, (int)z) > y + 1.2 ? .3 : 1, hide = 0; Wind(x, y + 1, z, out double e, out double s); double v = Math.Sqrt(e * e + s * s); if (v < .05) return left; e /= v; s /= v;
            foreach (int far in upwind) { if (hide >= 1) break; double high = a.GetRainMapHeightAt((int)(x - e * far), (int)(z - s * far)) + 1 - y; if (high > .5) hide = Math.Max(hide, Sums.Clamp01((10 * high / far - 1) / 1.5)); }
            return left * (1 - .8 * hide);
        }
        public double Strength(double x, double y, double z, bool twister = true) { Wind(x, y, z, out double e, out double s, twister); return Math.Sqrt(e * e + s * s); }
    }
}
