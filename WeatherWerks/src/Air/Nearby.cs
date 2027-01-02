using System;
using System.Runtime.CompilerServices;

namespace WeatherWerks.Air
{
    /// <summary>What a place gets from the creatures around it: degrees, metres a second of wind to the east, upward and to the south, from 0 to 1 what falls as rain or snow, what falls only as snow, and fog.</summary>
    public struct Felt { public double Degrees, East, Up, South, Wet, Snow, Fog; }

    /// <summary>
    /// Creatures that cool, heat, blow or make fog, as they were a moment ago. It never changes once it is made, so every thread may ask it.
    /// Cold or wet air is heavy: it sinks over the creature and flows away on all sides. Warm dry air rises and draws in the air around. In the middle it is still, a quarter of the way out it blows hardest.
    /// They lie in squares of 128 blocks, so that whoever asks far from all of them looks into one empty place.
    /// </summary>
    public sealed class Nearby
    {
        /// <summary>Numbers for each: x, y, z, reach in blocks, degrees in the middle, hardest wind, rain or snow, fog, kind, number of the creature.</summary>
        public const int Numbers = 10;
        /// <summary>The kind that never brings rain: where it is too warm for snow, nothing falls from it.</summary>
        public const int Blizzard = 0;
        /// <summary>No more than so many. The server asks for all of the world at once, and there is no nearest one to keep.</summary>
        public const int Most = 1024;
        const int Side = 7, Slots = 4096, Each = 9; const double Farthest = 128, Calm = .25;
        readonly double[] of; readonly short[] first = new short[Slots], next, whose; readonly int[] cellX, cellZ; int nodes;
        public int Count { get; }

        public Nearby(double[] list, int count)
        {
            count = Math.Clamp(count, 0, Math.Min(Most, list.Length / Numbers)); of = new double[count * Numbers]; next = new short[count * Each]; whose = new short[count * Each]; cellX = new int[count * Each]; cellZ = new int[count * Each]; Array.Fill(first, (short)-1); int n = 0;
            for (int i = 0; i < count; i++)
            {
                // What is no number, or has no reach, is left out.
                bool good = list[i * Numbers + 3] >= 1; for (int k = 0; k < Numbers; k++) good &= double.IsFinite(list[i * Numbers + k]); if (!good) continue;
                int at = n * Numbers; Array.Copy(list, i * Numbers, of, at, Numbers); of[at + 3] = Math.Min(of[at + 3], Farthest); of[at + 4] = Math.Clamp(of[at + 4], -60, 60); of[at + 5] = Math.Clamp(of[at + 5], 0, 30); of[at + 6] = Sums.Clamp01(of[at + 6]); of[at + 7] = Sums.Clamp01(of[at + 7]);
                double r = of[at + 3]; for (int cx = Cell(of[at] - r); cx <= Cell(of[at] + r); cx++) for (int cz = Cell(of[at + 2] - r); cz <= Cell(of[at + 2] + r); cz++) { int s = Slot(cx, cz); cellX[nodes] = cx; cellZ[nodes] = cz; whose[nodes] = (short)n; next[nodes] = first[s]; first[s] = (short)nodes++; }
                n++;
            }
            Count = n;
        }
        static int Cell(double v) => (int)Math.Floor(v) >> Side; static int Slot(int cx, int cz) => (cx * 73856093 ^ cz * 19349663) >> 3 & Slots - 1;

        /// <summary>What gets to a point, without the creature of this number (0 for all of them). False if nothing does.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool At(double x, double y, double z, long without, out Felt f)
        {
            int cx = Cell(x), cz = Cell(z), n = first[Slot(cx, cz)];
            if (n < 0) { f = default; return false; }
            return AtCore(cx, cz, n, x, y, z, without, out f);
        }

        bool AtCore(int cx, int cz, int n, double x, double y, double z, long without, out Felt f)
        {
            f = default; double dry = 1, bare = 1, clear = 1; bool any = false;
            for (; n >= 0; n = next[n])
            {
                if (cellX[n] != cx || cellZ[n] != cz) continue; int i = whose[n] * Numbers; double dx = x - of[i], dy = y - of[i + 1], dz = z - of[i + 2], reach = of[i + 3], d2 = dx * dx + dy * dy + dz * dz; if (d2 >= reach * reach || (long)of[i + 9] == without) continue;
                any = true; double d = Math.Sqrt(d2), q = d / reach, left = (1 - q) * (1 - q); f.Degrees += of[i + 4] * left; if (of[i + 8] == Blizzard) bare *= 1 - of[i + 6] * left; else dry *= 1 - of[i + 6] * left; clear *= 1 - of[i + 7] * left;
                double wind = of[i + 5]; if (wind <= 0) continue; bool rises = of[i + 4] > 0 && of[i + 6] <= 0; if (rises) wind = -wind;
                double far = (1 - q) / (1 - Calm), blows = q < Calm ? 1 / (Calm * reach) : far * far / d; f.East += wind * blows * dx; f.South += wind * blows * dz;
                double core = 1 - (dx * dx + dz * dz) / (.09 * reach * reach); if (core > 0) f.Up -= wind * .5 * core * left;
            }
            if (!any) return false;
            f.Degrees = Math.Clamp(f.Degrees, -45, 40); f.Wet = 1 - dry; f.Snow = 1 - bare; f.Fog = 1 - clear; f.Up = Math.Clamp(f.Up, -25, 25); double v = Math.Sqrt(f.East * f.East + f.South * f.South); if (v > 25) { f.East *= 25 / v; f.South *= 25 / v; }
            return true;
        }
    }
}
