using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>A storm at sea as somebody far away needs to know it: where its middle is, metres a second of its strongest wind over water, how many blocks from the middle it still blows a gale, and how many blocks a day it goes east and south.</summary>
    public struct FarStorm { public double X, Z, Wind, Wide, East, South; }

    public sealed partial class Sky
    {
        /// <summary>From here on the wind makes waves that run far: a gale, metres a second.</summary>
        const double Gale = 17;

        /// <summary>
        /// The storms at sea around a place: typhoons and deep lows. Only those whose middle lies within so many blocks and that blow a gale over water now. If there are more than the list holds, the strongest stay. Returns how many.
        /// For a question every few seconds, not every tick: it looks at the wind around each of them.
        /// </summary>
        public int Storms(double x, double z, double t, double blocks, FarStorm[] into)
        {
            int count = 0; if (Land == null || into.Length == 0) return 0; double km = Globe.KmPerBlock, now = t + Shift;
            void Add(double cx, double cz, double ring, double east, double south, Func<double, double> falls)
            {
                if ((cx - x) * (cx - x) + (cz - z) * (cz - z) > blocks * blocks) return; double v = 0;
                for (int i = 0; i < 8; i++)
                {
                    double px = cx + ring / km * Math.Cos(i * Math.PI / 4), pz = cz + ring / km * Math.Sin(i * Math.PI / 4); Land.At(px, pz, out _, out double water); if (water < .5) continue;
                    Wind(At(px, pz, t), t, 0, 1, out double e, out double s); v = Math.Max(v, Math.Sqrt(e * e + s * s));
                }
                if (v < Gale) return; double wide = ring; while (wide < 1500 && v * falls(wide / ring) > Gale) wide += .1 * ring;
                int at = count; if (count < into.Length) count++; else { at = 0; for (int i = 1; i < count; i++) if (into[i].Wind < into[at].Wind) at = i; if (into[at].Wind >= v) return; }
                into[at] = new FarStorm { X = cx, Z = cz, Wind = v, Wide = wide / km, East = east, South = south };
            }
            void Big(Typhoon s) { if (s.Power(now) < Gale) return; s.Where(now, out double cx, out double cz); s.Going(now, out double e, out double south); Add(cx, cz, WeatherWerks.Air.Typhoon.Wall * 1.05, e, south, u => Math.Pow(u, -.58)); }
            // The slope of a low is steepest at its size and falls off from there like this.
            void Low(in Whirl w) { if (w.Contrast > 0 && Whirl.Strength(w.Age(now)) > .1) Add(w.Middle(now), w.Z, w.Size, w.Speed, 0, u => u * Math.Exp(.5 - .5 * u * u)); }

            if (Only != null) { foreach (var w in Only) Low(w); if (OnlyStorm != null) Big(OnlyStorm); return count; }
            if (!Globe.Patchy) { var found = new Typhoon[24]; int n = Typhoons(x, z, now, blocks * km, found); for (int i = 0; i < n; i++) Big(found[i]); }
            long up = (long)Math.Ceiling(blocks / RowHeight), side = (long)Math.Ceiling(blocks / SlotWidth) + 1, row0 = (long)Math.Floor(z / RowHeight);
            for (long row = row0 - up; row <= row0 + up; row++)
            {
                double middle = (row + .5) * RowHeight, speed = Travel(Globe.Degrees(middle).V); long slot0 = (long)Math.Floor((x - speed * now) / SlotWidth);
                for (long slot = slot0 - side; slot <= slot0 + side; slot++) { ulong h = Dice(Globe.Seed, row, slot, 0, 11); double start = Next(ref h); long life = (long)Math.Floor(now / Life + start); if (Make(row, slot, 0, life, (life - start) * Life, speed, middle, out var w)) Low(w); }
            }
            return count;
        }
    }
}
