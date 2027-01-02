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

        // ---- how it looks: no two are alike

        /// <summary>0 a thin rope, 1 a cone, 2 a wide wedge.</summary>
        public double Cone = 1;
        /// <summary>How far its top stands beside its foot, in parts of its height.</summary>
        public double LeanX = .18, LeanZ = .05;
        /// <summary>How much it winds, in tenths of its height, and how many times.</summary>
        public double Bend = 1, Waves = .8;
        /// <summary>The part of half its life in which it comes, and the part in which it goes.</summary>
        public double Comes = .35, Goes = .4;
        /// <summary>With some the dust climbs from the ground before the cloud reaches down.</summary>
        public bool Rises;

        double Age(double t) => (t - Mid) / Half;
        /// <summary>Something of it can be seen, even if it does not touch the ground yet.</summary>
        public bool Lives(double t) => Math.Abs(Age(t)) < 1;
        /// <summary>What it does on the ground, 0 to 1. Nothing before it has touched down, and less and less when it thins out.</summary>
        public double Power(double t) { double u = Age(t); return Math.Abs(u) >= 1 ? 0 : Step(u, -1 + .9 * Comes, -1 + 1.35 * Comes) * (1 - Step(u, 1 - Goes, 1 - .35 * Goes)); }
        /// <summary>The turning cloud above, 0 to 1. It is the first that can be seen.</summary>
        public double Lid(double t) { double u = Age(t); return Step(u, -1, -1 + .5 * Comes) * (1 - Step(u, 1 - .3 * Goes, 1)); }
        /// <summary>Where the tip hangs: 1 in the cloud, 0 on the ground. At the end what is left goes up again.</summary>
        public double Tip(double t) { double u = Age(t); return Math.Max(1 - Step(u, -1 + .25 * Comes, -1 + Comes), .9 * Step(u, 1 - .5 * Goes, 1)); }
        /// <summary>How far the dust has climbed by itself.</summary>
        public double Climbs(double t) { double u = Age(t); return Rises ? .75 * Step(u, -1 + .1 * Comes, -1 + Comes) * (1 - Step(u, -1 + Comes, -1 + 1.6 * Comes)) : 0; }
        /// <summary>What it whirls up at its foot, 0 to 1. It begins a little before the funnel is down.</summary>
        public double Dust(double t) { double u = Age(t); return (Rises ? Step(u, -1, -1 + .5 * Comes) : Step(u, -1 + .55 * Comes, -1 + 1.1 * Comes)) * (1 - Step(u, 1 - Goes, 1 - .2 * Goes)); }
        /// <summary>0 whole, 1 torn: at the end it is a thin rope that winds more and more and breaks.</summary>
        public double Rope(double t) => Step(Age(t), 1 - Goes, 1);
        /// <summary>Seconds of its life at the usual speed of the calendar, 0 in the middle of it.</summary>
        public double Sway(double t) => (t - Mid) * 2880;
        /// <summary>How many blocks its middle is beside its foot at a height, 0 on the ground to 1 in the cloud. It bends all the time. The shader does the same sum.</summary>
        public void Spine(double h, double t, double tall, out double x, out double z)
        {
            double e = Winds(t, tall) * (3.2 * h * (1 - h) + .25 * h), a = 2 * Math.PI * Waves * h, s = Sway(t), k = Key % 7; x = LeanX * tall * h * Math.Sqrt(h) + e * Math.Sin(a - .21 * s + k); z = LeanZ * tall * h * Math.Sqrt(h) + e * Math.Cos(.83 * a - .17 * s + 1.7 * k);
        }
        /// <summary>How far it winds, in blocks.</summary>
        public double Winds(double t, double tall) => .1 * tall * Bend * (1 + 1.2 * Rope(t));

        /// <summary>Its own number, and how many days it has stood still so far, because it stood on a house. The server decides that and tells the players.</summary>
        public long Id; public double Held; internal (long, long, long) Place;
        /// <summary>No longer than so many days: 80 seconds.</summary>
        public const double Longest = 80 / 2880.0;
        /// <summary>How many blocks it has gone out of its way, to the house. At most so many on each side.</summary>
        public double AsideX, AsideZ; public const double Aside = 24;
        /// <summary>It does not go quite straight.</summary>
        public void Where(double t, out double x, out double z) { double a = (t - Mid) * 260; x = X + AsideX + Drift * (t - Mid - Held) + 5 * Math.Sin(a + Key % 7); z = Z + AsideZ + 7 * Math.Sin(a * .6 + Key % 5); }

        /// <summary>The widest there is, and how far that one can be felt. Nothing of one is felt further away than its reach.</summary>
        public const double Widest = 20, Furthest = 150; public double Reach => Math.Min(14 * Core, Furthest);
        /// <summary>Its wind in metres a second: like a wheel inside the core, ever less outside. Near the ground it also draws in, in the middle it lifts.</summary>
        public void AddTo(double x, double z, double t, double above, ref double east, ref double south, ref double up)
        {
            double p = Power(t); if (p <= 0) return; Where(t, out double cx, out double cz); if (above > 6) { Spine(Math.Min(1, above / 100), t, 100, out double bx, out double bz); cx += bx; cz += bz; } double dx = x - cx, dz = z - cz, r = Math.Sqrt(dx * dx + dz * dz); if (r > Reach) return;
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

        /// <summary>Keeps up to <paramref name="into"/>.Length nearest tornadoes sorted by ascending squared distance.</summary>
        public static int KeepNearest(Twister w, double d2, Twister[] into, Span<double> dist, int n)
        {
            if (into == null || into.Length == 0) return 0;
            if (n == into.Length && d2 >= dist[n - 1]) return n;
            int at = n < into.Length ? n++ : n - 1;
            while (at > 0 && d2 < dist[at - 1]) { into[at] = into[at - 1]; dist[at] = dist[at - 1]; at--; }
            into[at] = w; dist[at] = d2;
            return n;
        }

        /// <summary>Tornadoes that are down now within so many blocks, nearest first. Writes them into the list and says how many.</summary>
        public int Twisters(double x, double z, double t, double reach, Twister[] into)
        {
            if (into == null || into.Length == 0) return 0;
            int n = 0; if (OnlyTwister != null) { if (OnlyTwister.Lives(t)) { OnlyTwister.Where(t, out double ax, out double az); if (Math.Abs(ax - x) < reach && Math.Abs(az - z) < reach) into[n++] = OnlyTwister; } return n; }
            if (Only != null) return 0; // A cloud stands at most this far from the middle of its square, and the tornado at the edge of the cloud.
            Span<double> dist = into.Length <= 32 ? stackalloc double[into.Length] : new double[into.Length];
            bool stood = !held.IsEmpty; double at = t + Shift, wide = reach + .35 * Pitch + 112 + (stood ? Twister.Aside : 0); long last = (long)Math.Floor((z + wide) / Pitch - .5);
            for (long row = (long)Math.Ceiling((z - wide) / Pitch - .5); row <= last; row++)
            {
                double travel = RowTravel(row), drift = travel * at, far = stood ? wide + Math.Abs(travel) * Twister.Longest : wide; long end = (long)Math.Floor((x - drift + far) / Pitch - .5);          // one that has stood still hangs behind its cloud
                for (long slot = (long)Math.Ceiling((x - drift - far) / Pitch - .5); slot <= end; slot++)
                {
                    ulong h = Dice(Globe.Seed, row, slot, 5, 5); double start = Next(ref h); long life = (long)Math.Floor(at / CellLife + start); double age = at / CellLife + start - life; if (Math.Abs(age - MidAge) > HalfAge) continue;
                    h = Dice(Globe.Seed, row, slot, life, 9); double luck = Next(ref h); if (luck > Chance) continue;
                    if (!twisters.TryGetValue((row, slot, life), out var w)) { int before = stormAge; w = Made(row, slot, life, start, travel, luck / Chance, Next(ref h)); if (twisters.Count > 3000) twisters.Clear(); if (before == stormAge) twisters[(row, slot, life)] = w; }
                    if (w == null || !w.Lives(t)) continue; w.Where(t, out double wx, out double wz); double dx = wx - x, dz = wz - z; if (Math.Abs(dx) < reach && Math.Abs(dz) < reach) n = KeepNearest(w, dx * dx + dz * dz, into, dist, n);
                }
            }
            return n;
        }
        readonly ConcurrentDictionary<long, (double days, double x, double z)> held = new();
        /// <summary>This one has stood still for so many days, and has gone so many blocks out of its way.</summary>
        public void Hold(long id, double days, double x = 0, double z = 0) { if (held.Count > 2000) held.Clear(); held[id] = (days, x, z); if (OnlyTwister is { } o && o.Id == id) Set(o, days, x, z); foreach (var (_, w) in twisters) if (w != null && w.Id == id) Set(w, days, x, z); }
        static void Set(Twister w, double days, double x, double z) { w.Held = days; w.AsideX = x; w.AsideZ = z; }
        /// <summary>The same for one that is at hand. When the land has changed there may be a second one of the same, and both must know.</summary>
        public void Hold(Twister w, double days, double x, double z) { if (held.Count > 2000) held.Clear(); held[w.Id] = (days, x, z); Set(w, days, x, z); if (twisters.TryGetValue(w.Place, out var o) && o != null && o.Id == w.Id) Set(o, days, x, z); }
        const double Chance = .4, MidAge = .47, HalfAge = .16;

        /// <summary>The tornado of one cloud, if the air there at that hour is right for it.</summary>
        Twister Made(long row, long slot, long life, double start, double travel, double luck, double size)
        {
            ulong h = Dice(Globe.Seed, row, slot, life, 6); double power = Next(ref h), ox = Next(ref h), oz = Next(ref h), wide = 125 + 125 * Next(ref h), mid = (life - start + MidAge) * CellLife; if (power < .5) return null;
            double cx = travel * mid + (slot + .5 + (ox - .5) * .7) * Pitch, cz = (row + .5 + (oz - .5) * .7) * Pitch; var deg = Globe.Degrees(cz); double half = Globe.Half(deg), away = Math.Sign(deg.V * deg.Z);          // away: 1 where the pole lies down the map
            double mx = cx, mz = cz; cx -= .4 * wide * Math.Sign(travel); cz -= .4 * wide * away; double t = mid - Shift; var m = At(cx, cz, t); var g = Under(m, cx, cz, t); double s = Turning(m, g, t, out bool spout); if (luck > s) return null; double rain = Showers(Ready(m, t, .6, g.Water), mx, mz, t, out double thunder); if (spout ? rain < .3 : thunder < .55) return null;
            // Most are small. A strong one is wide as well, and the widest are wedges.
            double strong = s * (.35 + .65 * size); h = Dice(Globe.Seed, row, slot, life, 13); double Any() => Next(ref h); double hard = Math.Min(1, strong / .7), core = spout ? 2.5 + 3 * size : 3 + (Twister.Widest - 3) * Math.Min(1, hard * hard * (.3 + .9 * Any())), cone = spout ? .6 * Any() : Math.Clamp((core - 3) / 6 + .8 * (Any() - .5), 0, 2);
            long id = row * 73856093 ^ slot * 19349663 ^ life * 83492791; held.TryGetValue(id, out var stood); return new Twister { Id = id, Place = (row, slot, life), Held = stood.days, AsideX = stood.x, AsideZ = stood.z, X = cx, Z = cz, Drift = travel, Mid = t, Half = HalfAge * CellLife, Top = spout ? 26 + 24 * strong : 42 + 48 * strong, Core = core, Side = half, Spout = spout, Key = Math.Abs(row * 31 + slot * 17 + life),
                Cone = cone, LeanX = Math.Sign(travel) * (.04 + .3 * Any()), LeanZ = .3 * (Any() - .5), Bend = (.35 + 1.1 * Any()) * (1.3 - .5 * cone), Waves = .5 + .9 * Any(), Comes = .3 + .4 * Any(), Goes = .3 + .35 * Any(), Rises = Any() < .3 };
        }
    }
}
