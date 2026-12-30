using System;

namespace WeatherWerks.Air
{
    /// <summary>The world as the air sees it: how large it is, where its poles are, how long its year is.</summary>
    public sealed class Globe
    {
        public readonly long Seed;
        /// <summary>From equator to pole there are 10,000 km on earth and so many blocks here. That makes 200 m a block in a normal world.</summary>
        public readonly double KmPerBlock;
        /// <summary>A year is shorter here than outdoors, and the weather goes by faster to match: by the root of it, twice as fast in a year of 108 days, so that a front still takes hours.</summary>
        public readonly double Haste;
        public readonly double DaysPerYear, HoursPerDay;
        /// <summary>1 at the north pole, 0 at the equator, -1 at the south pole, for a place so far south on the map.</summary>
        public readonly Func<double, double> Latitude;
        /// <summary>A world of patches has the same latitude everywhere. Its winds blow as if it lay in the middle of the northern half.</summary>
        public readonly bool Patchy;

        public Globe(long seed, double poleToEquator, double daysPerYear, double hoursPerDay, Func<double, double> latitude, bool patchy)
        {
            Seed = seed; KmPerBlock = 10000.0 / Math.Max(1000, poleToEquator); DaysPerYear = Math.Max(4, daysPerYear); HoursPerDay = hoursPerDay; Latitude = latitude; Patchy = patchy;
            Haste = Math.Clamp(Math.Sqrt(365.25 / DaysPerYear), 1, 3);
        }

        /// <summary>Degrees from the equator, north positive, with the slope over the map.</summary>
        public Slope Degrees(double z)
        {
            if (Patchy) return new Slope(48, 0, -.009 * KmPerBlock);
            double a = Latitude(z - 8), b = Latitude(z + 8); return new Slope((a + b) * 45, 0, (b - a) * 90 / 16);
        }

        /// <summary>1 where the pole lies up the map, to the north, and -1 where it lies down the map. That is what turns the wind to one side or the other. Beyond the poles the map goes on, as in a mirror.</summary>
        public static double Half(in Slope degrees) => degrees.V * degrees.Z < 0 ? 1 : -1;

        /// <summary>1 at the height of summer on this half of the world, -1 in the depth of winter. The game has its coldest day in the middle of January.</summary>
        public double Summer(double days, double degrees) => -Math.Cos(2 * Math.PI * (days / DaysPerYear - .5 / 12)) * (degrees < 0 ? -1 : 1);

        /// <summary>The usual temperature at sea level here at this time of the year, as the game's own climate has it, without day and night.</summary>
        public double Usual(double days, double degrees)
        {
            double far = Math.Abs(degrees) / 90, month = days / DaysPerYear * 12 % 12, cold = degrees < 0 ? 6.5 : .5, u = Math.Abs(month - cold); if (u > 6) u = 12 - u; u /= 6;
            return 37.6 - 60 * far + 65 * far * (u * u * u * (u * (u * 6 - 15) + 10) - .5);
        }

        public double Hour(double days) => (days - Math.Floor(days)) * 24;
        /// <summary>0 at four in the morning, when it is coldest, 1 at four in the afternoon.</summary>
        public static double Warmth(double hour) { double u = Math.Abs(hour - 4); if (u > 12) u = 24 - u; u /= 12; return u * u * (3 - 2 * u); }
    }
}
