using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    public sealed partial class Sky
    {
        /// <summary>How many degrees the dew point lies below the mean temperature of the day: 2 in a rain forest, 20 in a desert. Air from the sea is damper, sinking air and air from the pole drier, and rain fills it up.</summary>
        public double Spread(in Mass m, double t, double climateRain, double wet)
        {
            double s = (2.5 + 19 * Math.Pow(1 - Clamp01(climateRain), 1.6)) * (.75 + .25 * Globe.Summer(t, m.Degrees.V));
            s *= (1 - .45 * Math.Min(1, m.Tropical)) * (1 + .4 * Math.Min(1, m.Polar) + .4 * m.Sinking);
            return Mix(s, Math.Min(s, 1), Step(wet, -.35, .15));
        }

        /// <summary>Degrees between the coldest and the warmest hour, as the game has it: more where it is dry. Cloud keeps the sun out by day and the warmth in by night.</summary>
        public static double Swing(double climateRain, double shade) => (18 - 13 * Clamp01(climateRain)) * (1 - .55 * Clamp01(shade));

        /// <summary>Degrees between temperature and dew point at this hour. Nothing left means that the air is full.</summary>
        public double Gap(in Mass m, double t, double climateRain, double wet, double shade) => Math.Max(0, Spread(m, t, climateRain, wet) + (Globe.Warmth(Globe.Hour(t)) - .5) * Swing(climateRain, shade));

        /// <summary>Pressure of the water in the air when it is full, in pascals (Magnus).</summary>
        public static double Full(double celsius) => 611.2 * Math.Exp(17.62 * celsius / (243.12 + celsius));
        /// <summary>Relative humidity, 0 to 1, from the degrees between temperature and dew point.</summary>
        public static double Humidity(double celsius, double gap) => Full(celsius - gap) / Full(celsius);

        /// <summary>A parcel of air that rises cools by a degree in about 125 metres more than its dew point does. There the cloud begins. In blocks above the ground.</summary>
        public static double Base(double gap) => gap * 125 / MetresUp;
    }
}
