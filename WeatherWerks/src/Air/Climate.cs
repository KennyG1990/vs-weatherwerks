using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    public sealed partial class Sky
    {
        // Rain of a year by belt, 0 to 1 as the map of climates has it: wet where the trade winds meet, dry under the highs at 25 to 30 degrees, wet again in the westerlies, dry at the poles.
        static readonly double[] WetAt = { 0, 8, 19, 26, 34, 45, 57, 70, 90 }, WetIs = { .86, .8, .4, .13, .2, .46, .58, .36, .14 };
        // The wind of a year near the ground: to the east, and towards the equator, in metres a second.
        static readonly double[] UsualAt = { 0, 6, 15, 24, 31, 40, 50, 60, 68, 80 }, UsualEast = { -3, -4, -5.5, -3.5, 1, 5, 6, 4, -1.5, -3 }, UsualDown = { 0, 2, 3, 2, 0, -1, -1.5, -.5, 1.5, 1 };

        /// <summary>
        /// How wet the climate of a place is when real causes decide: its belt, how far the wind of the year has come over land, and whether it has to climb a range on the way or has one behind it.
        /// Some of what the game's own dice said stays in, for the valleys and hollows that a coarse map does not know. Without any sea in the world the belts and ranges are left.
        /// </summary>
        public double Climate(double x, double z, double was, bool seas)
        {
            // The causes are looked up at corners 128 blocks apart and drawn out between them, so that the climate has no edges.
            double fx = x / 128, fz = z / 128, i = Math.Floor(fx), j = Math.Floor(fz); fx = Step(fx - i, 0, 1); fz = Step(fz - j, 0, 1);
            return Math.Clamp(Mix(Mix(Causes(i, j, seas), Causes(i + 1, j, seas), fx), Mix(Causes(i, j + 1, seas), Causes(i + 1, j + 1, seas), fx), fz) + .28 * (was - .45), .01, 1);
        }

        // A number and not the sky itself, so that a world that was left is not kept in memory by a thread that remembers it.
        static long skies; readonly long number = System.Threading.Interlocked.Increment(ref skies);
        struct Cause { public double I, J, Wet; public long Of; }
        [ThreadStatic] static Cause[] causes;
        double Causes(double i, double j, bool seas)
        {
            causes ??= new Cause[1024]; ref var c = ref causes[(int)((ulong)((long)i * 73856093 ^ (long)j * 19349663) % 1024)]; if (c.Of == number && c.I == i && c.J == j) return c.Wet;
            double x = i * 128, z = j * 128; var deg = Globe.Degrees(z); double far = Math.Abs(deg.V), east = Table(far, UsualAt, UsualEast), down = Table(far, UsualAt, UsualDown) * Globe.Half(deg), speed = Math.Sqrt(east * east + down * down) + .01;
            var g = new Ground(); if (Land != null) { Land.At(x, z, out g.Top, out g.Water); Upwind(ref g, x, z, east / speed, down / speed, Math.Max(speed, 6), 1.6); }
            double wet = Table(far, WetAt, WetIs), sea = seas ? Clamp01(g.Sea * 2.2) : .4;          // half of the way over water is a coast as wet as they come
            c = new Cause { Of = number, I = i, J = j, Wet = wet * (.8 + .5 * sea) + (.35 + wet) * (.3 * Math.Max(0, g.Climb) - .3 * Math.Max(g.Lee, Math.Max(0, -g.Climb))) }; return c.Wet;
        }
    }
}
