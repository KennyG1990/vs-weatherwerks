using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    public sealed partial class Sky
    {
        /// <summary>How many degrees the dew point lies below the mean temperature of the day: 3 in a rain forest, 20 in a desert. Air from the sea and under a trough of the long waves is damper, sinking air, air from the pole and air behind a range are drier, and rain fills it up.</summary>
        public double Spread(in Mass m, double t, double climateRain, double wet, in Ground g = default)
        {
            double s = (3.5 + 24 * Math.Pow(1 - Clamp01(climateRain), 1.6)) * (.75 + .25 * Globe.Summer(t, m.Degrees.V));
            s *= (1 - .45 * Math.Min(1, m.Tropical)) * (1 + .4 * Math.Min(1, m.Polar) + .4 * m.Sinking + .035 * Math.Min(0, m.Ridge)) * (1 - .3 * g.Sea) * (1 + .35 * g.Lee);
            return Mix(s, Math.Min(s, 1), Step(wet, -.35, .15));
        }

        /// <summary>Degrees between the coldest and the warmest hour, as the game has it: more where it is dry. Cloud keeps the sun out by day and the warmth in by night.</summary>
        public static double Swing(double climateRain, double shade) => (18 - 13 * Clamp01(climateRain)) * (1 - .55 * Clamp01(shade));

        /// <summary>Degrees between temperature and dew point at this hour. Next to nothing left means that the air is full. On the way there dew falls, which dries the air and keeps the night from getting colder, so it comes close by little and little.</summary>
        public double Gap(in Mass m, double t, double climateRain, double wet, double shade, in Ground land = default) { double g = Spread(m, t, climateRain, wet, land) + (Globe.Warmth(Globe.Hour(t)) - .5) * Swing(climateRain, shade) * (1 - .6 * land.Water); return .5 * (g + Math.Sqrt(g * g + 1.5)); }

        /// <summary>Pressure of the water in the air when it is full, in pascals (Magnus).</summary>
        public static double Full(double celsius) => 611.2 * Math.Exp(17.62 * celsius / (243.12 + celsius));
        /// <summary>Relative humidity, 0 to 1, from the degrees between temperature and dew point.</summary>
        public static double Humidity(double celsius, double gap) => Full(celsius - gap) / Full(celsius);

        /// <summary>The air gets this much colder with every block up, in the game as outdoors: 6.3 degrees in a thousand metres.</summary>
        public const double Cooler = .158;
        /// <summary>
        /// Pressure of the water vapour so many blocks above the ground, in pascals, from what it is at the ground and how warm it is there. It falls to a tenth in 5000 metres, as balloons have measured it in the free air (Suering),
        /// much faster than the air itself. There is never more of it than the air up there can hold. What is too much is cloud.
        /// </summary>
        public static double Aloft(double vapour, double celsius, double above) { double up = Math.Max(0, above); return Math.Min(vapour * Math.Pow(10, -up * MetresUp / 5000), Full(celsius - Cooler * up)); }

        /// <summary>How cold air of this temperature feels on the skin in a wind, by the table that weather services publish for frost and up to 10 degrees. Above that the difference fades, and at 33 degrees, as warm as skin, wind takes nothing.</summary>
        public static double Feels(double celsius, double wind)
        {
            double kmh = wind * 3.6; if (kmh < 5 || celsius >= 33) return celsius; double at = Math.Min(celsius, 10), v = Math.Pow(Math.Min(kmh, 200), .16), feels = Math.Min(at, 13.12 + .6215 * at - 11.37 * v + .3965 * at * v);
            return celsius - (at - feels) * (celsius > 10 ? (33 - celsius) / 23 : 1);
        }

        /// <summary>A parcel of air that rises cools by a degree in about 125 metres more than its dew point does. There the cloud begins. In blocks above the ground.</summary>
        public static double Base(double gap) => gap * 125 / MetresUp;
        /// <summary>Where the clouds of the whole sky begin, in blocks above the land around: 1000 metres is the lowest, as under most rain. A cloud further down is fog, and that has its own rule.</summary>
        public static double Ceiling(double gap) => Math.Max(40, Base(gap));
    }
}
