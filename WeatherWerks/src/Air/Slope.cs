using System;

namespace WeatherWerks.Air
{
    /// <summary>A number on the map together with how steeply it climbs to the east (X) and to the south (Z), per block. Sums and products keep the slope exact, so wind never needs a second look around.</summary>
    public readonly struct Slope
    {
        public readonly double V, X, Z;
        public Slope(double v, double x = 0, double z = 0) { V = v; X = x; Z = z; }
        public static implicit operator Slope(double v) => new(v);
        public static Slope operator +(in Slope a, in Slope b) => new(a.V + b.V, a.X + b.X, a.Z + b.Z);
        public static Slope operator -(in Slope a, in Slope b) => new(a.V - b.V, a.X - b.X, a.Z - b.Z);
        public static Slope operator -(in Slope a) => new(-a.V, -a.X, -a.Z);
        public static Slope operator *(in Slope a, in Slope b) => new(a.V * b.V, a.X * b.V + a.V * b.X, a.Z * b.V + a.V * b.Z);
        public static Slope operator *(in Slope a, double k) => new(a.V * k, a.X * k, a.Z * k);
        public static Slope operator /(in Slope a, double k) => a * (1 / k);
        Slope With(double v, double d) => new(v, X * d, Z * d);
        public Slope Exp() { double e = Math.Exp(V); return With(e, e); }
        public Slope Sqrt() { double r = Math.Sqrt(V); return With(r, r > 1e-12 ? .5 / r : 0); }
        /// <summary>From 0 to 1 while the value goes from a to b, without corners.</summary>
        public Slope Step(double a, double b)
        {
            double u = (V - a) / (b - a); if (u <= 0) return 0; if (u >= 1) return 1;
            return With(u * u * (3 - 2 * u), 6 * u * (1 - u) / (b - a));
        }
        /// <summary>One in the middle, half at the given distance to either side, then next to nothing.</summary>
        public Slope Bell(double half) { double u = V / half, e = Math.Exp(-.6931 * u * u); return With(e, -1.3863 * u / half * e); }
    }

    /// <summary>Small sums that everything here shares.</summary>
    public static class Sums
    {
        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static double Step(double v, double a, double b) { double u = Clamp01((v - a) / (b - a)); return u * u * (3 - 2 * u); }
        public static double Mix(double a, double b, double u) => a + (b - a) * u;
        /// <summary>A value between knots, level at each knot.</summary>
        public static Slope Through(in Slope at, double[] knots, double[] values)
        {
            if (at.V <= knots[0]) return values[0]; int n = knots.Length - 1; if (at.V >= knots[n]) return values[n];
            int i = 1; while (at.V > knots[i]) i++;
            return values[i - 1] + at.Step(knots[i - 1], knots[i]) * (values[i] - values[i - 1]);
        }
        /// <summary>The same dice for the same numbers, on every computer.</summary>
        public static ulong Dice(long seed, long a, long b, long c, long d)
        {
            ulong h = (ulong)seed * 0x9E3779B97F4A7C15UL;
            h = Stir(h ^ (ulong)a * 0xC2B2AE3D27D4EB4FUL); h = Stir(h ^ (ulong)b * 0x165667B19E3779F9UL); h = Stir(h ^ (ulong)c * 0xD6E8FEB86659FD93UL); return Stir(h ^ (ulong)d * 0xA0761D6478BD642FUL);
        }
        static ulong Stir(ulong h) { h ^= h >> 32; h *= 0xE7037ED1A0B428DBUL; h ^= h >> 29; h *= 0x8EBC6AF09C88C6E3UL; return h ^ h >> 32; }
        /// <summary>Takes the next number between 0 and 1 out of the dice.</summary>
        public static double Next(ref ulong h) { double v = (h >> 11) * (1.0 / (1UL << 53)); h = Stir(h + 0x9E3779B97F4A7C15UL); return v; }
        /// <summary>Smooth noise between -1 and 1, one number wide in each direction.</summary>
        public static double Noise(long seed, double x, double z)
        {
            double fx = Math.Floor(x), fz = Math.Floor(z), u = x - fx, v = z - fz; long i = (long)fx, j = (long)fz; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            double At(long a, long b) => (Dice(seed, a, b, 0, 0) >> 11) * (2.0 / (1UL << 53)) - 1;
            return Mix(Mix(At(i, j), At(i + 1, j), u), Mix(At(i, j + 1), At(i + 1, j + 1), u), v);
        }
    }
}
