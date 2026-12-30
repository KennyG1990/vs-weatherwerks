using System;
using System.Threading;

namespace WeatherWerks.Air
{
    /// <summary>How high the land is, in blocks above the sea and never below it: the mean of a square of 32 blocks. Not a number where nobody knows. Sure is false where it is only a guess that may get better.</summary>
    public interface IHeights { double Top(int squareX, int squareZ, out bool sure); }

    /// <summary>
    /// What hills do to the wind. The land around a place, the mean of about a hundred blocks to each side, is what height is counted from: a summit stands up in the strong wind, a valley floor lies in the weak one. Down in a valley a part of the height over its own floor counts, so a taller tower has more wind there too.
    /// And a hill casts a shadow of calm, up to ten times as long as it is high. In the first four times all of it counts.
    /// The land does not change, so it is worked out once for a point every 32 blocks and for 16 directions, only where somebody asks, in tables that never grow, a megabyte at most. From any thread.
    /// </summary>
    public sealed class Hills
    {
        /// <summary>So much of the wind the full shadow takes.</summary>
        public const double Takes = .5;
        /// <summary>So much of the height over the ground right here counts where the land around is higher.</summary>
        public const double Own = .3;
        /// <summary>The shadow has no sharp edge. Less than so many blocks, and somebody walking over the crest would feel a jolt.</summary>
        const double Edge = 12;
        const int Side = 32, Ways = 16, Rim = 3, Tiles = 1 << 13, Points = 1 << 12; const long Again = 60000;
        // Blocks upwind. What is nearer is a wall, and that is looked at block by block where it matters.
        static readonly int[] Back = { 48, 64, 96, 128, 160, 208, 256, 320, 400, 480 }; static readonly double[] East = new double[Ways], South = new double[Ways];
        static Hills() { for (int i = 0; i < Ways; i++) (South[i], East[i]) = Math.SinCos(2 * Math.PI * i / Ways); }

        sealed class Tile { public int X, Z; public double Top; public bool Sure; public long Until; }
        /// <summary>For each direction how high the shadow reaches, and how high all of it reaches.</summary>
        internal sealed class Point { public int X, Z; public double Land, Here; public long Until; public readonly float[] High = new float[Ways], Full = new float[Ways]; }
        Tile[] tiles = new Tile[Tiles]; Point[] points = new Point[Points]; readonly IHeights heights; readonly Func<long> clock; int made;
        /// <summary>Points that were worked out so far.</summary>
        public int Made => made;

        /// <param name="clock">Milliseconds. What was a guess is looked up again after a minute.</param>
        public Hills(IHeights heights, Func<long> clock = null) { this.heights = heights; this.clock = clock ?? (() => Environment.TickCount64); }
        /// <summary>The land is known better now.</summary>
        public void Forget() { tiles = new Tile[Tiles]; points = new Point[Points]; }

        // Neighbours never share a place in a table, only squares some thousand blocks apart.
        static int Slot(int x, int z, int wide) => x & wide - 1 | (z & 63) * wide;
        Tile Square(int x, int z)
        {
            var all = tiles; ref Tile at = ref all[Slot(x, z, Tiles / 64)]; var t = at; if (t != null && t.X == x && t.Z == z && (t.Sure || clock() < t.Until)) return t;
            double top = heights.Top(x, z, out bool sure); return at = new Tile { X = x, Z = z, Top = top, Sure = sure, Until = sure ? 0 : clock() + Again };
        }
        /// <summary>Between the middles of four squares. Those that nobody knows are left out, and if nobody knows any it is no number.</summary>
        double Height(double x, double z, ref bool sure)
        {
            double fx = x / Side - .5, fz = z / Side - .5, sum = 0, all = 0; int cx = (int)Math.Floor(fx), cz = (int)Math.Floor(fz); fx -= cx; fz -= cz;
            for (int i = 0; i < 4; i++) { double k = ((i & 1) == 0 ? 1 - fx : fx) * (i < 2 ? 1 - fz : fz); if (k <= 0) continue; var t = Square(cx + (i & 1), cz + (i >> 1)); sure &= t.Sure; if (!double.IsNaN(t.Top)) { sum += k * t.Top; all += k; } }
            return all > 0 ? sum / all : double.NaN;
        }
        Point Get(int x, int z)
        {
            // Two places for each, or two mills far apart that share one would push each other out for ever.
            var all = points; int slot = Slot(x, z, Points / 64); var p = all[slot]; if (Fits(p, x, z)) return p; var old = p; p = all[slot ^ Points / 2]; if (Fits(p, x, z)) return p;
            double sum = 0, here = 0; int n = 0; bool sure = true; for (int i = -Rim; i <= Rim; i++) for (int j = -Rim; j <= Rim; j++) { var t = Square(x + i, z + j); sure &= t.Sure; if (!double.IsNaN(t.Top)) { sum += t.Top; n++; } if (i == 0 && j == 0) here = t.Top; }
            // Not all of them in the same moment.
            p = new Point { X = x, Z = z, Land = n > 0 ? sum / n : 0, Until = sure ? 0 : Later(x, z) }; p.Here = double.IsNaN(here) ? p.Land : here; Array.Fill(p.Full, float.NaN); Interlocked.Increment(ref made); if (old != null && (old.X != x || old.Z != z)) all[slot ^ Points / 2] = old; return all[slot] = p;
        }
        bool Fits(Point p, int x, int z) { if (p == null || p.X != x || p.Z != z) return false; long until = Volatile.Read(ref p.Until); return until == 0 || clock() < until; }
        long Later(int x, int z) => clock() + Again + ((x * 7 + z * 13) & 31) * 500;
        void Upwind(Point p, int way)
        {
            double x = (p.X + .5) * Side, z = (p.Z + .5) * Side, high = -1e6, full = -1e6; bool sure = true;
            foreach (int far in Back) { double h = Height(x - East[way] * far, z - South[way] * far, ref sure); if (double.IsNaN(h)) continue; high = Math.Max(high, h - far / 10.0); full = Math.Max(full, h - far / 4.0); }
            if (!sure && p.Until == 0) Volatile.Write(ref p.Until, Later(p.X, p.Z)); p.High[way] = (float)high; Volatile.Write(ref p.Full[way], (float)full);
        }

        /// <summary>The four points around a place, to be asked once for the land and then for the shadow.</summary>
        public Spot At(double x, double z)
        {
            double fx = x / Side - .5, fz = z / Side - .5; int cx = (int)Math.Floor(fx), cz = (int)Math.Floor(fz); return new Spot(this, Get(cx, cz), Get(cx + 1, cz), Get(cx, cz + 1), Get(cx + 1, cz + 1), fx - cx, fz - cz);
        }

        public readonly struct Spot
        {
            readonly Hills of; readonly Point a, b, c, d; readonly double x, z;
            internal Spot(Hills of, Point a, Point b, Point c, Point d, double x, double z) { this.of = of; this.a = a; this.b = b; this.c = c; this.d = d; this.x = x; this.z = z; }
            double Mix(double p, double q, double r, double s) => (p + (q - p) * x) * (1 - z) + (r + (s - r) * x) * z;
            /// <summary>Blocks above the sea of the land around.</summary>
            public double Land => Mix(a.Land, b.Land, c.Land, d.Land);
            /// <summary>How far above the ground something so many blocks above the sea is for the wind: over the land around, or a part of what it is over the ground right here if that is more. Never below 0.</summary>
            public double Above(double y) => Math.Max(0, Math.Max(y - Land, Own * (y - Here)));
            double Here => Mix(a.Here, b.Here, c.Here, d.Here);
            /// <summary>The other way round: how many blocks above the sea one has to be, to be so many above the ground for the wind.</summary>
            public double Level(double above) => Math.Min(Land + above, Here + above / Own);
            /// <summary>How deep in the shadow of a hill something so many blocks above the sea is, 0 to 1, in a wind that goes this way.</summary>
            public double Hidden(double y, double east, double south)
            {
                if (east == 0 && south == 0) return 0; double way = Math.Atan2(south, east) * (Ways / (2 * Math.PI)); if (way < 0) way += Ways; int i = (int)way & Ways - 1; way -= Math.Floor(way);
                Look(i, out double h0, out double f0); double high = h0, full = f0; if (way > 0) { Look(i + 1 & Ways - 1, out double h1, out double f1); high += (h1 - h0) * way; full += (f1 - f0) * way; }
                return y >= high ? 0 : Sums.Clamp01((high - y) / Math.Max(Edge, high - full));
            }
            void Look(int way, out double high, out double full)
            {
                Ready(a, way); Ready(b, way); Ready(c, way); Ready(d, way); high = Mix(a.High[way], b.High[way], c.High[way], d.High[way]); full = Mix(a.Full[way], b.Full[way], c.Full[way], d.Full[way]);
            }
            void Ready(Point p, int way) { if (float.IsNaN(Volatile.Read(ref p.Full[way]))) of.Upwind(p, way); }
        }
    }
}
