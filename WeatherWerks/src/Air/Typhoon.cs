using System;
using System.Collections.Concurrent;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>
    /// A storm over warm sea, a typhoon or hurricane. It goes west with the trade winds and bends towards the pole and back east. Over warm water it grows, over land and cold water it starves.
    /// Its whole life is worked out once from where its way leads, so it needs no steps to be taken and is the same for everybody.
    /// </summary>
    public sealed class Typhoon
    {
        public double Born, Life, X, Z, Pole, West, Up, Side; readonly float[] power = new float[Steps + 1]; const int Steps = 40;
        /// <summary>The strongest wind of its whole life, in metres a second.</summary>
        public double Most;

        /// <summary>Kilometres from the middle to the strongest wind, and to where all of it ends.</summary>
        public const double Wall = 45, Reach = 1250;
        /// <summary>From the gradual fall of a smooth step: how far it has carried something by now.</summary>
        static double Carried(double age, double from) { double u = Clamp01((age - from) / (1 - from)); return (1 - from) * u * u * u * (1 - .5 * u); }

        public void Where(double t, out double x, out double z) { double a = (t - Born) / Life; x = X + Life * (-West * a + (West + Side) * Carried(a, .4)); z = Z + Pole * Life * (.25 * Up * a + Up * Carried(a, .3)); }
        void Going(double t, out double east, out double south) { double a = (t - Born) / Life; east = -West + (West + Side) * Step(a, .4, 1); south = Pole * (.25 * Up + Up * Step(a, .3, 1)); }

        /// <summary>Metres a second of the strongest wind at this time.</summary>
        public double Power(double t) { double a = (t - Born) / Life * Steps; if (a <= 0 || a >= Steps) return 0; int i = (int)a; return Mix(power[i], power[i + 1], a - i); }

        /// <summary>How warm the sea is: it lags behind the land by a month and a half.</summary>
        static double Sea(Globe g, double z, double t) => g.Usual(t - g.DaysPerYear / 8, g.Degrees(z).V);
        /// <summary>The strongest wind that water of this warmth can feed. Nothing under 26 degrees.</summary>
        static double Feeds(double warm) => 70 * Clamp01((warm - 25.5) / 7);

        /// <summary>Follows it along its way. False if it never comes to anything.</summary>
        public bool Live(Globe g, ILand land)
        {
            double water(double x, double z) { double s = 0; for (int k = -1; k <= 1; k++) { land.At(x + 250 * k, z + 150 * k, out _, out double w); s += w / 3; } return s; }
            if (water(X, Z) < .7 || Sea(g, Z, Born) < 26.5) return false; double now = 11, days = Life / Steps * g.Haste;
            for (int i = 0; i <= Steps; i++)
            {
                double t = Born + Life * i / Steps; Where(t, out double x, out double z); double w = water(x, z), feeds = Math.Max(Math.Min(now, 12), w > .5 ? Feeds(Sea(g, z, t)) * Math.Min(1, 2 * w - .4) : 0), slow = feeds > now ? 1.5 : Mix(.44, 1.1, w);          // over land as measured on real ones: down to a tenth of what is above 12 m/s in a day
                now += (feeds - now) * (1 - Math.Exp(-days / slow)); power[i] = (float)(now * Step(i, 0, 5) * (1 - Step(i, Steps - 5, Steps))); Most = Math.Max(Most, power[i]);
            }
            return Most > 17;
        }

        /// <summary>For trials: as strong as this all its life.</summary>
        public Typhoon Hold(double strongest) { Array.Fill(power, (float)strongest); Most = strongest; return this; }

        public void AddTo(ref Mass m, double x, double z, double t, Globe g)
        {
            Where(t, out double cx, out double cz); double km = g.KmPerBlock, dx = (x - cx) * km, dz = (z - cz) * km, r = Math.Sqrt(dx * dx + dz * dz); if (r > Reach) return; double v = Power(t); if (v < 1) return;
            // The strongest wind is 6.3 times the root of the missing pressure.
            double edge = 1 - Step(r, .55 * Reach, Reach), q = Wall / Math.Max(r, 1), missing = v / 6.3 * (v / 6.3), full = Math.Min(1, v / 40); m.Pressure += -missing * (r < 1 ? 1 : 1 - Math.Exp(-Math.Pow(q, 1.15))) * edge;
            double around = v * (r < Wall ? Math.Pow(r / Wall, 1.6) : Math.Pow(q, .58)) * edge / Math.Max(r, 1), half = Globe.Half(m.Degrees); double e = dz * around * half, s = -dx * around * half;
            // Its own way comes on top, so the side towards the pole of a storm that goes west is the worse one.
            Going(t, out double ge, out double gs); double on = .45 * around * r / Math.Max(v, 1) * km / 86.4 / g.Haste; m.SpinX += e + ge * on; m.SpinZ += s + gs * on;
            double eye = (1 - Step(r, 14, 30)) * Step(v, 28, 40); double u = (r - Wall - 6) / 20, angle = Math.Atan2(dz * half, dx), arm = r < 60 ? 0 : .5 + .5 * Math.Cos(2 * angle - 5.5 * Math.Log(r / Wall)); arm *= arm;
            double bands = Step(r, 55, 100) * (1 - Step(r, 260, 520)); m.Lift = (m.Lift + full * (1.5 * Math.Exp(-u * u) + bands * (.18 + 1.0 * arm) + .25 * (1 - Step(r, 60, 160)))) * (1 - eye); m.Sinking = Mix(m.Sinking, 1, eye); m.Eye = Math.Max(m.Eye, eye);
            m.Sheet = Math.Max(m.Sheet, full * (1 - Step(r, 170, 420)) * (.55 + .45 * arm)) * (1 - eye); m.Veil = Math.Max(m.Veil, full * (1 - Step(r, 700, 1150))) * (1 - .8 * eye); m.Tropical = Math.Max(m.Tropical, full * (1 - Step(r, 300, 700)) * (1 - eye));
        }
    }

    public sealed partial class Sky
    {
        const int Kept = 1500; readonly ConcurrentDictionary<(long, long, long), Typhoon> storms = new();
        /// <summary>The map of the land has news, so ways over land and sea have to be looked at again.</summary>
        public void LandChanged() { storms.Clear(); twisters.Clear(); System.Threading.Interlocked.Increment(ref stormAge); }
        int stormAge;
        /// <summary>For trials: this storm and no other.</summary>
        public Typhoon OnlyStorm;

        /// <summary>The strongest wind now of the nearest typhoon in metres a second, below zero where it turns to the right, and how many blocks to the east and south its middle is. 0 when none reaches here.</summary>
        public double Nearest(double x, double z, double t, out double east, out double south)
        {
            t += Shift; east = south = 0; double best = Typhoon.Reach / Globe.KmPerBlock, wind = 0; ref var n = ref Around(x, z, t);
            for (int i = 0, all = Only != null ? OnlyStorm == null ? 0 : 1 : n.Storms; i < all; i++)
            {
                var s = Only != null ? OnlyStorm : n.StormList[i]; double v = s.Power(t); if (v < 1) continue; s.Where(t, out double cx, out double cz); double dx = cx - x, dz = cz - z, r = Math.Sqrt(dx * dx + dz * dz); if (r >= best) continue;
                best = r; east = dx; south = dz; wind = v * Globe.Half(Globe.Degrees(cz));
            }
            return wind;
        }

        // Where they are born: every nine days of the weather one chance in two in each box, 3000 km wide and ten degrees tall.
        double StormRow => 1111 / Globe.KmPerBlock; double StormSlot => 3000 / Globe.KmPerBlock; double StormLife => 9 / Globe.Haste;

        /// <summary>Storms that come near a place within a quarter of a day.</summary>
        void GatherStorms(ref Near n, double x, double z, double t)
        {
            n.Storms = 0; n.StormAge = stormAge; if (Land == null || Globe.Patchy || Math.Abs(Globe.Degrees(z).V) is > 52 or < 2) return; double half = CellSize * .71 * Globe.KmPerBlock + CellTime * 700 * Globe.Haste; long row0 = (long)Math.Floor(z / StormRow), slot0 = (long)Math.Floor(x / StormSlot);
            for (long row = row0 - 4; row <= row0 + 4; row++)
            {
                double far = Math.Abs(Globe.Degrees((row + .5) * StormRow).V); if (far is > 23 or < 3) continue;
                for (long slot = slot0 - 2; slot <= slot0 + 2; slot++)
                {
                    ulong h0 = Dice(Globe.Seed, row, slot, 20, 11); double start = Next(ref h0); long life = (long)Math.Floor((t - CellTime / 2) / StormLife + start), until = (long)Math.Floor((t + CellTime / 2) / StormLife + start);
                    for (; life <= until; life++)
                    {
                        ulong h = Dice(Globe.Seed, row, slot, 20, 1000 + life); if (Next(ref h) > .5) continue; if (storms.TryGetValue((row, slot, life), out var s) && s == null) continue;
                        if (s == null)
                        {
                            double a = Next(ref h), b = Next(ref h), c = Next(ref h), d = Next(ref h), e = Next(ref h), sz = (row + a) * StormRow, day = 86.4 / Globe.KmPerBlock * Globe.Haste; var here = Globe.Degrees(sz); if (Math.Abs(here.V) is > 19 or < 7) continue;
                            s = new Typhoon { Born = (life - start) * StormLife, Life = StormLife, X = (slot + b) * StormSlot, Z = sz, Pole = -Globe.Half(here), West = (4 + 3 * c) * day, Up = (3.5 + 3.5 * d) * day, Side = (4 + 8 * e) * day };
                            // Only one that comes this way is worth a look at the land under it.
                            if (Apart(s, x, z, t) > half) continue; int before = stormAge; bool lives = s.Live(Globe, Land); if (storms.Count > Kept) storms.Clear();
                            // News of the land may have come in meanwhile. Then the answer is old and is not kept.
                            if (before == stormAge) storms[(row, slot, life)] = lives ? s : null; if (!lives) continue;
                        }
                        if (Apart(s, x, z, t) < half && n.Storms < n.StormList.Length) n.StormList[n.Storms++] = s;
                    }
                }
            }
        }
        double Apart(Typhoon s, double x, double z, double t) { s.Where(Math.Clamp(t, s.Born, s.Born + s.Life), out double cx, out double cz); return Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) * Globe.KmPerBlock - Typhoon.Reach; }
    }
}
