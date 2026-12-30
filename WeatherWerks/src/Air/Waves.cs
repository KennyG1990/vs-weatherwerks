using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>
    /// The long waves of the upper air, thousands of kilometres from crest to crest and slow as weeks. Where they pile up a ridge, a high stays in place and leads the lows around it: heat and drought in summer, hard frost in winter.
    /// Where they make a trough, one low follows the other. Three waves of different length run through each other, so no two years are alike.
    /// </summary>
    public sealed partial class Sky
    {
        /// <summary>For trials: without the long waves.</summary>
        public bool NoWaves;
        // Kilometres from crest to crest, days of the real weather that one takes to pass, hectopascals.
        static readonly (double Length, double Days, double High)[] waves = { (6100, 41, 5.0), (8700, -58, 5.4), (12500, 83, 4.2) };

        double[] waveStart;
        double[] WaveStarts() { var all = new double[waves.Length * 2]; for (int i = 0; i < all.Length; i++) { ulong h = Dice(Globe.Seed, i / 2, i % 2, 0, 21); all[i] = Next(ref h) * 2 * Math.PI; } return all; }

        void LongWaves(ref Mass m, double x, double z, double t)
        {
            double at = Math.Abs(m.Degrees.V); if (NoWaves || at is < 20 or > 82) return; var far = m.Degrees.V < 0 ? -m.Degrees : m.Degrees; var belt = far.Step(20, 40) * (1 - far.Step(64, 82)); double v = 0, dx = 0, dz = 0; int half = m.Degrees.V < 0 ? 1 : 0; var starts = waveStart ??= WaveStarts();
            for (int i = 0; i < waves.Length; i++)
            {
                double k = 2 * Math.PI * Globe.KmPerBlock / waves[i].Length, tilt = .35 * k * (i - 1);          // the crests do not all lie north to south
                var (sin, cos) = Math.SinCos(starts[i * 2 + half] + k * x + tilt * z - 2 * Math.PI * t * Globe.Haste / waves[i].Days); v += sin * waves[i].High; dx += k * cos * waves[i].High; dz += tilt * cos * waves[i].High;
            }
            var sum = new Slope(v, dx, dz) * belt; m.Pressure += sum; m.Ridge = sum.V; if (sum.V > 0) m.Sinking = Math.Min(1, m.Sinking + .075 * sum.V);
        }
    }
}
