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
    public sealed class Weather
    {
        public static Weather Server, Client;
        public static Weather Of(ICoreAPI api) => api == null ? null : api.Side == EnumAppSide.Client ? Client : Server;

        public readonly ICoreAPI Api; public readonly WeatherSystemBase Game; public readonly Sky Sky; public readonly int Sea; readonly IGameCalendar calendar;
        public double Now => calendar.TotalDays;
        /// <summary>On the server only.</summary>
        internal SnowRecord Snow;

        public Weather(ICoreAPI api, WeatherSystemBase game)
        {
            Api = api; Game = game; calendar = api.World.Calendar; Sea = api.World.SeaLevel; var config = api.World.Config;
            // The game's map generator reads the same two settings in the same way.
            double pole = config.GetString("polarEquatorDistance", "50000").ToInt(50000); bool patchy = config.GetString("worldClimate", "realistic") != "realistic";
            Sky = new Sky(new Globe(api.World.Seed, pole, calendar.DaysPerYear, calendar.HoursPerDay, z => calendar.OnGetLatitude(z), patchy)); if (api is Vintagestory.API.Server.ICoreServerAPI server) Snow = new SnowRecord(server, (WeatherSystemServer)game);
        }

        // ------------------------------------------------------------ what was worked out already

        struct Cell { public long X, Z, T; public int Age; public Mass Mass; public Cover Cover; public double For; }
        const int Cells = 512; readonly ThreadLocal<Cell[]> cells = new(() => new Cell[Cells]); int age = 1;
        /// <summary>After somebody changed the weather itself: a trial, or a command.</summary>
        public void Forget() => Interlocked.Increment(ref age);

        ref Cell At(double x, double z, double days)
        {
            long cx = (long)Math.Floor(x) >> 4, cz = (long)Math.Floor(z) >> 4, ct = (long)Math.Floor(days * 1440);
            ref Cell c = ref cells.Value[(int)((ulong)(cx * 73856093 ^ cz * 19349663 ^ ct * 83492791) % Cells)];
            if (c.Age != age || c.X != cx || c.Z != cz || c.T != ct) { if (Sky.Shift != Game.RainCloudDaysOffset) { Sky.Shift = Game.RainCloudDaysOffset; Forget(); } c.X = cx; c.Z = cz; c.T = ct; c.Age = age; c.For = double.NaN; c.Mass = Sky.At((cx << 4) + 8, (cz << 4) + 8, (ct + .5) / 1440); }
            return ref c;
        }

        /// <summary>The air over a place: pressure, where it comes from, what goes up and down in it.</summary>
        public ref readonly Mass Mass(double x, double z, double days) => ref At(x, z, days).Mass;

        /// <summary>Clouds, rain and thunder over a place whose climate has so much rain (0 to 1, from the map of the world).</summary>
        public ref readonly Cover Cover(double x, double z, double days, double climateRain)
        {
            ref Cell c = ref At(x, z, days);
            if (!(Math.Abs(c.For - climateRain) < .004)) { c.For = climateRain; c.Cover = Sky.Clouds(c.Mass, (c.X << 4) + 8, (c.Z << 4) + 8, (c.T + .5) / 1440, climateRain, Land(x, z)); }
            return ref c.Cover;
        }

        public Ground Land(double x, double z) => default;

        // ------------------------------------------------------------ wind

        /// <summary>The wind at a point as the game counts it: 1 is 15 metres a second. East and south.</summary>
        public void Wind(double x, double y, double z, out double east, out double south)
        {
            double days = Now, above = Math.Max(0, y - Sea); ref readonly var m = ref Mass(x, z, days); Sky.Wind(m, days, above, Land(x, z).Water, out east, out south);
            double k = Sky.Gust(m, x, z, days, above) / Sky.GameWind; if (y < Sea) k /= 1 + (Sea - y) / 4;          // the game lets the wind die away in the ground like this
            east *= k; south *= k;
        }
        public double Strength(double x, double y, double z) { Wind(x, y, z, out double e, out double s); return Math.Sqrt(e * e + s * s); }
    }
}
