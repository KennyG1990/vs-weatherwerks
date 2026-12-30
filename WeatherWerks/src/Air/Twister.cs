using System;
using System.Collections.Concurrent;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>
    /// A tornado under one of the strongest thunderclouds, or a waterspout over warm water. It hangs at the rear of its cloud, on the side of the equator, and goes with it. It lives for about an hour of the game.
    /// Like every cloud it follows from the seed, the day and the place, so server and players agree without a word.
    /// </summary>
    public sealed class Twister
    {
        /// <summary>Where it is at the day <see cref="Mid"/>, in blocks, and how many blocks a day it goes east.</summary>
        public double X, Z, Drift, Mid, Half;
        /// <summary>Metres a second at the edge of its core when it is strongest, and how many blocks from the middle that is.</summary>
        public double Top, Core;
        /// <summary>1 where it turns to the left as seen from above, as in the northern half, -1 where to the right.</summary>
        public double Side; public bool Spout; public long Key;

        /// <summary>0 to 1: it comes down, stands, and thins out.</summary>
        public double Power(double t) { double u = (t - Mid) / Half; return Math.Abs(u) >= 1 ? 0 : Math.Min(1, 2 * (1 - u * u)); }
        /// <summary>It does not go quite straight.</summary>
        public void Where(double t, out double x, out double z) { double a = (t - Mid) * 260; x = X + Drift * (t - Mid) + 5 * Math.Sin(a + Key % 7); z = Z + 7 * Math.Sin(a * .6 + Key % 5); }

        /// <summary>Nothing of it is felt further away than this.</summary>
        public double Reach => 14 * Core;
        /// <summary>Its wind in metres a second: like a wheel inside the core, ever less outside. Near the ground it also draws in, in the middle it lifts.</summary>
        public void AddTo(double x, double z, double t, double above, ref double east, ref double south, ref double up)
        {
            double p = Power(t); if (p <= 0) return; Where(t, out double cx, out double cz); double dx = x - cx, dz = z - cz, r = Math.Sqrt(dx * dx + dz * dz); if (r > Reach) return;
            double v = Top * p * (r < Core ? r / Core : Core / r) * (1 - Step(r, Reach * .6, Reach)), q = r < .01 ? 0 : v / r, draw = .45 * Math.Exp(-Math.Max(0, above) / 9) * (r > .4 * Core ? 1 : 0);
            // x east, z south. Turning left as seen from above: east of it the wind goes north.
            east += q * (Side * dz - draw * dx); south += q * (-Side * dx - draw * dz); double c = r / (1.3 * Core); up += .55 * Top * p * Math.Exp(-c * c) * Math.Min(1, .25 + Math.Max(0, above) / 6) * Math.Exp(-Math.Max(0, above) / 45);
        }
    }

    public sealed partial class Sky
    {
        /// <summary>For trials: this one and no other.</summary>
        public Twister OnlyTwister;
        readonly ConcurrentDictionary<(long, long, long), Twister> twisters = new();

        /// <summary>How well the air can make a tornado, 0 to 1: warm damp air at the ground, a cold front lifting it, wind that changes with altitude. Over warm water less is enough, for a weaker one.</summary>
        double Turning(in Mass m, in Ground g, double t, out bool spout)
        {
            double warm = Globe.Usual(t, m.Degrees.V) + m.Warmth.V, ready = Ready(m, t, .6, g.Water); spout = g.Water > .6;
            if (spout) return Step(warm, 17, 24) * Step(ready, .3, .75) * (1 - Clamp01(m.Sinking)) * .6;
            return Step(warm, 13, 22) * Step(ready, .75, 1.3) * Step(Math.Max(m.Squall, .7 * m.Tropical), .2, .65) * (1 - Clamp01(m.Sinking));
        }

        /// <summary>Tornadoes that are down now within so many blocks. Writes them into the list and says how many.</summary>
        public int Twisters(double x, double z, double t, double reach, Twister[] into)
        {
            int n = 0; if (OnlyTwister != null) { if (OnlyTwister.Power(t) > 0) { OnlyTwister.Where(t, out double ax, out double az); if (Math.Abs(ax - x) < reach && Math.Abs(az - z) < reach) into[n++] = OnlyTwister; } return n; }
            if (Only != null) return 0; // A cloud stands at most this far from the middle of its square, and the tornado at the edge of the cloud.
            double at = t + Shift, wide = reach + .35 * Pitch + 112; long last = (long)Math.Floor((z + wide) / Pitch - .5);
            for (long row = (long)Math.Ceiling((z - wide) / Pitch - .5); row <= last; row++)
            {
                double travel = RowTravel(row), drift = travel * at; long end = (long)Math.Floor((x - drift + wide) / Pitch - .5);
                for (long slot = (long)Math.Ceiling((x - drift - wide) / Pitch - .5); slot <= end; slot++)
                {
                    ulong h = Dice(Globe.Seed, row, slot, 5, 5); double start = Next(ref h); long life = (long)Math.Floor(at / CellLife + start); double age = at / CellLife + start - life; if (Math.Abs(age - MidAge) > HalfAge) continue;
                    h = Dice(Globe.Seed, row, slot, life, 9); double luck = Next(ref h); if (luck > Chance || n == into.Length) continue;
                    if (!twisters.TryGetValue((row, slot, life), out var w)) { int before = stormAge; w = Made(row, slot, life, start, travel, luck / Chance, Next(ref h)); if (twisters.Count > 3000) twisters.Clear(); if (before == stormAge) twisters[(row, slot, life)] = w; }
                    if (w == null || w.Power(t) <= 0) continue; w.Where(t, out double wx, out double wz); if (Math.Abs(wx - x) < reach && Math.Abs(wz - z) < reach) into[n++] = w;
                }
            }
            return n;
        }
        const double Chance = .4, MidAge = .47, HalfAge = .16;

        /// <summary>The tornado of one cloud, if the air there at that hour is right for it.</summary>
        Twister Made(long row, long slot, long life, double start, double travel, double luck, double size)
        {
            ulong h = Dice(Globe.Seed, row, slot, life, 6); double power = Next(ref h), ox = Next(ref h), oz = Next(ref h), wide = 125 + 125 * Next(ref h), mid = (life - start + MidAge) * CellLife; if (power < .5) return null;
            double cx = travel * mid + (slot + .5 + (ox - .5) * .7) * Pitch, cz = (row + .5 + (oz - .5) * .7) * Pitch; var deg = Globe.Degrees(cz); double half = Globe.Half(deg), away = Math.Sign(deg.V * deg.Z);          // away: 1 where the pole lies down the map
            double mx = cx, mz = cz; cx -= .4 * wide * Math.Sign(travel); cz -= .4 * wide * away; double t = mid - Shift; var m = At(cx, cz, t); var g = Under(m, cx, cz, t); double s = Turning(m, g, t, out bool spout); if (luck > s) return null; double rain = Showers(Ready(m, t, .6, g.Water), mx, mz, t, out double thunder); if (spout ? rain < .3 : thunder < .55) return null;
            double strong = s * (.35 + .65 * size); return new Twister { X = cx, Z = cz, Drift = travel, Mid = t, Half = HalfAge * CellLife, Top = spout ? 26 + 24 * strong : 42 + 48 * strong, Core = spout ? 3 + 2 * size : 4 + 6 * strong, Side = half, Spout = spout, Key = Math.Abs(row * 31 + slot * 17 + life) };
        }
    }
}
