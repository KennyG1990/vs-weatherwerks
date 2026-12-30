using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>A coarse map of the land: how many blocks it stands above the sea, and how much of it is water (0 to 1). Known for the whole world, also where nobody has been.</summary>
    public interface ILand { void At(double x, double z, out double top, out double water); }

    /// <summary>What the land does to the air over it. Without a map everything is flat and dry land.</summary>
    public struct Ground
    {
        /// <summary>Blocks above the sea, and 0 on land to 1 on open water.</summary>
        public double Top, Water;
        /// <summary>Air pushed up a slope by the wind (above zero) or sinking behind a range (below), -1 to 1.</summary>
        public double Climb;
        /// <summary>How deep in the lee of a range it lies, 0 to 1.</summary>
        public double Lee;
        /// <summary>How much of the way here the air came over water, 0 to 1.</summary>
        public double Sea;
        /// <summary>From the water to the land across the nearest coast, as long as the coast is near: 1 on the beach, 0 far off.</summary>
        public double InlandX, InlandZ;
        /// <summary>Blocks the land rises for one block to the east and to the south.</summary>
        public double RiseX, RiseZ;
    }

    public sealed partial class Sky
    {
        public ILand Land;
        // Upwind of the place, in blocks. A block across stands for 200 m, so the last one is 500 km away.
        static readonly double[] Back = { 192, 384, 640, 960, 1400, 1900, 2500 };

        /// <summary>Looks at the land from where the wind comes.</summary>
        public Ground Under(in Mass m, double x, double z, double t)
        {
            var g = new Ground(); if (Land == null) return g; Land.At(x, z, out g.Top, out g.Water);
            const double near = 80; Land.At(x + near, z, out double e, out double we); Land.At(x - near, z, out double w, out double ww); Land.At(x, z + near, out double s, out double ws); Land.At(x, z - near, out double n, out double wn);
            g.RiseX = (Math.Max(0, e) - Math.Max(0, w)) / (2 * near); g.RiseZ = (Math.Max(0, s) - Math.Max(0, n)) / (2 * near);
            Coast(ref g, x, z, we, ww, ws, wn);
            Wind(m, t, 40, 0, out double u, out double v); double speed = Math.Sqrt(u * u + v * v); if (speed >= .5) Upwind(ref g, x, z, u / speed, v / speed, speed, 1); return g;
        }

        /// <summary>Follows the wind back to where it comes from: what it had to climb, what it crossed. The reach stretches the look for the climate of a year.</summary>
        void Upwind(ref Ground g, double x, double z, double u, double v, double speed, double reach)
        {
            double here = Math.Max(0, g.Top), barrier = 0, sea = .5 * g.Water, all = .5; Land.At(x + u * 96, z + v * 96, out double ahead, out _); double behind = here;
            for (int i = 0; i < Back.Length; i++)
            {
                double far = i == 0 ? Back[0] : Back[i] * reach; Land.At(x - u * far, z - v * far, out double top, out double water); top = Math.Max(0, top); if (i == 0) behind = top;
                double k = Math.Exp(-far / (1200 * reach)); barrier = Math.Max(barrier, (top - here - 12) * k); sea += water * k; all += k;
            }
            // Metres a second upwards for the large weather, where a block across is eight times as long as one up.
            double up = speed * (Math.Max(0, ahead) - behind) / 288 / 8; g.Sea = sea / all; g.Lee = Clamp01(barrier / 45) * Step(speed, 2, 8);
            g.Climb = up > 0 ? Math.Min(1, up / .3) * (1 - .8 * g.Lee) : 0; g.Climb -= Math.Max(Math.Min(1, -up / .3), .85 * g.Lee) * (up > 0 ? g.Lee : 1);
        }

        /// <summary>Air that lost its rain on the far side of a range comes down warmer than it went up.</summary>
        public static double Foehn(in Ground g) => 3 * g.Lee * g.Lee;

        void Coast(ref Ground g, double x, double z, double we, double ww, double ws, double wn)
        {
            double gx = ww - we, gz = wn - ws; const double far = 260; Land.At(x + far, z, out _, out double fe); Land.At(x - far, z, out _, out double fw); Land.At(x, z + far, out _, out double fs); Land.At(x, z - far, out _, out double fn);
            gx = gx * .6 + (fw - fe) * .5; gz = gz * .6 + (fn - fs) * .5; double k = Math.Sqrt(gx * gx + gz * gz); if (k > 1) { gx /= k; gz /= k; } g.InlandX = gx; g.InlandZ = gz;
        }

        /// <summary>The wind with what the land adds: a breeze from the water by day and from the land by night, strong under a clear sky while the large wind is weak. It is a few hundred metres deep, and above it the air flows back.</summary>
        public void Wind(in Mass m, in Ground g, double shade, double t, double above, out double east, out double south)
        {
            Wind(m, t, above, g.Water, out east, out south); double coast = g.InlandX * g.InlandX + g.InlandZ * g.InlandZ; if (coast < 1e-4) return;
            double warmth = Globe.Warmth(Globe.Hour(t) - 1), warm = Step(Globe.Usual(t, m.Degrees.V) + m.Warmth.V, 2, 22), drive = warmth > .45 ? 6 * Step(warmth, .45, .95) * (1 - .8 * shade) * warm : -2.6 * Step(.45 - warmth, 0, .4) * (1 - .6 * shade) * (.4 + .6 * warm);
            double large = Math.Sqrt(east * east + south * south), up = above * MetresUp, deep = Math.Exp(-up / 350) - .35 * Math.Exp(-Math.Pow((up - 1300) / 500, 2)); drive *= deep / (1 + Math.Pow(large / 6.5, 3));
            east += g.InlandX * drive; south += g.InlandZ * drive;
        }

        // ------------------------------------------------------------ up and down

        const double Pitch2 = 90, BlobLife = .02;
        /// <summary>
        /// Metres a second upwards. Sunny ground sends up columns of warm air, a stone's throw wide, from late morning until evening, as high as the clouds they make. Between them the air sinks slowly. Wind goes up a slope and down behind it.
        /// A thundercloud draws air in from below and its rain pulls cold air down.
        /// </summary>
        public double Up(in Mass m, in Cover c, in Ground g, double gap, double x, double z, double t, double above)
        {
            if (above <= 0) return 0; Wind(m, g, c.Shade, t, 10, out double e, out double s); double speed = Math.Sqrt(e * e + s * s), up = Math.Clamp(.45 * (e * g.RiseX + s * g.RiseZ), -5, 5) * Math.Exp(-above / 70) * (1 - Math.Exp(-above / 6));
            double top = Math.Clamp(Base(gap), 12, 120), q = above / top, sun = Step(Globe.Warmth(Globe.Hour(t)), .4, .95) * Step(Globe.Usual(t, m.Degrees.V) + m.Warmth.V, 2, 24) * (1 - c.Shade) * (1 - .9 * g.Water) * (1 - .4 * m.Sinking) / (1 + speed * speed / 200);
            if (sun > .02 && q < 1.15) up += 4.2 * sun * Math.Pow(q, 1 / 3.0) * (1 - q / 1.15) * 1.6 * Blobs(x, z, t, m.Degrees.V);
            if (c.Tower > .2) { double high = above / 160; up += 9 * Step(c.Tower, .3, 1) * Math.Min(1, above / 40) * Math.Exp(-high * high) * (1 - Clamp01(c.Rain)) * (.4 + .6 * c.Thunder); }
            return up - 3 * Clamp01(c.Rain) * Clamp01(c.Tower) * (1 - Math.Exp(-above / 8)) * Math.Exp(-above / 150);
        }

        /// <summary>1 in the middle of a rising column, a little below 0 between them, nothing on average.</summary>
        double Blobs(double x, double z, double t, double degrees)
        {
            t += Shift; double sum = 0, drift = Travel(degrees) * .5 * t; const double size = 21; long row0 = (long)Math.Floor(z / Pitch2), slot0 = (long)Math.Floor((x - drift) / Pitch2);
            for (long row = row0 - 1; row <= row0 + 1; row++) for (long slot = slot0 - 1; slot <= slot0 + 1; slot++)
            {
                ulong h = Dice(Globe.Seed, row, slot, 9, 9); double start = Next(ref h); long life = (long)Math.Floor(t / BlobLife + start); double age = t / BlobLife + start - life; h = Dice(Globe.Seed, row, slot, life, 10);
                double dx = x - drift - (slot + .5 + (Next(ref h) - .5) * .6) * Pitch2, dz = z - (row + .5 + (Next(ref h) - .5) * .6) * Pitch2; sum += (.5 + Next(ref h)) * Whirl.Strength(age) * Math.Exp(-(dx * dx + dz * dz) / (2 * size * size));
            }
            return sum - Mean;
        }
        /// <summary>What the columns come to when they are spread out evenly.</summary>
        static readonly double Mean = MeanBlob();
        static double MeanBlob() { double s = 0; for (int i = 0; i < 1000; i++) s += Whirl.Strength((i + .5) / 1000); return s / 1000 * 2 * Math.PI * 21 * 21 / (Pitch2 * Pitch2); }
    }
}
