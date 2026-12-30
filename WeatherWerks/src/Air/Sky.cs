using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>
    /// The weather of the whole world for any place and any day, past or coming. Nothing is kept and nothing is moved on: the same seed, day and place always give the same weather, so server and players agree without a word,
    /// and land that nobody has been to for a month gets the snow it should have.
    /// </summary>
    public sealed partial class Sky
    {
        public readonly Globe Globe;
        /// <summary>For trials: these lows and highs and no others.</summary>
        public Whirl[] Only;
        /// <summary>For trials: no belts, the same pressure everywhere but for the lows and highs.</summary>
        public bool NoBelts;
        /// <summary>Days that the weather runs ahead of the calendar. The game has a command to skip a rain, which moves the weather and not the clock.</summary>
        public double Shift;
        public Sky(Globe globe) { Globe = globe; RowHeight = 1400 / globe.KmPerBlock; SlotWidth = 3000 / globe.KmPerBlock; Life = 5.5 / globe.Haste; cache = new System.Threading.ThreadLocal<Near[]>(() => new Near[Slots]); }

        // ------------------------------------------------------------ belts, and what travels in them

        static readonly double[] BeltAt = { 0, 30, 61, 90 }, BeltWinter = { 1010, 1021, 1000, 1017 }, BeltSummer = { 1009, 1019, 1005, 1012 };
        static readonly double[] SteerAt = { 0, 14, 27, 47, 62, 80 }, Steer = { -5, -6, 0, 11, 8, 1 };          // metres a second to the east
        readonly double RowHeight, SlotWidth, Life;

        static double Table(double at, double[] knots, double[] values) => Through(at, knots, values).V;

        /// <summary>Blocks a day to the east that weather travels at this latitude.</summary>
        public double Travel(double degrees) => Table(Math.Abs(degrees), SteerAt, Steer) * 86.4 / Globe.KmPerBlock * Globe.Haste;

        /// <summary>The place where the sun stands highest moves with the season and takes the belts along, a third of the way.</summary>
        void Belts(ref Mass m, double t)
        {
            double summer = Globe.Summer(t, 1); var from = m.Degrees - 7 * summer; double side = from.V < 0 ? -1 : 1, winter = .5 - .5 * summer * side; var far = from * side;
            m.Pressure = Through(far, BeltAt, BeltWinter) * winter + Through(far, BeltAt, BeltSummer) * (1 - winter);
        }

        struct Near { public long X, Z, T; public Sky Of; public Whirl[] List; public int Count; public Typhoon[] StormList; public int Storms, StormAge; }
        const int Slots = 64; const double CellSize = 2048, CellTime = .25;
        readonly System.Threading.ThreadLocal<Near[]> cache;

        ref Near Around(double x, double z, double t)
        {
            long cx = (long)Math.Floor(x / CellSize), cz = (long)Math.Floor(z / CellSize), ct = (long)Math.Floor(t / CellTime);
            ref Near n = ref cache.Value[(int)((ulong)(cx * 73856093 ^ cz * 19349663 ^ ct * 83492791) % Slots)];
            if (n.List == null || n.X != cx || n.Z != cz || n.T != ct || n.StormAge != stormAge) { n.X = cx; n.Z = cz; n.T = ct; n.List ??= new Whirl[24]; n.StormList ??= new Typhoon[6]; Gather(ref n, (cx + .5) * CellSize, (cz + .5) * CellSize, (ct + .5) * CellTime); GatherStorms(ref n, (cx + .5) * CellSize, (cz + .5) * CellSize, (ct + .5) * CellTime); }
            return ref n;
        }

        void Gather(ref Near n, double x, double z, double t)
        {
            n.Count = 0; double km = Globe.KmPerBlock, half = CellSize * .71 * km; long row0 = (long)Math.Floor(z / RowHeight);
            for (long row = row0 - 2; row <= row0 + 2; row++)
            {
                double middle = (row + .5) * RowHeight; var deg = Globe.Degrees(middle); double speed = Travel(deg.V); long slot0 = (long)Math.Floor((x - speed * t) / SlotWidth);
                for (long slot = slot0 - 1; slot <= slot0 + 1; slot++)
                    for (int kind = 0; kind < 2; kind++)
                    {
                        ulong h0 = Dice(Globe.Seed, row, slot, kind, 11); double start = Next(ref h0); long life = (long)Math.Floor(t / Life + start);
                        if (!Make(row, slot, kind, life, (life - start) * Life, speed, middle, out var w)) continue;
                        // Out of reach for the whole quarter of a day?
                        double dx = Math.Abs(x - w.Middle(t)) * km - Math.Abs(speed) * CellTime * .5 * km, dz = Math.Abs(z - w.Z) * km; if (dx < 0) dx = 0;
                        if (Math.Sqrt(dx * dx + dz * dz) - half < w.Reach && n.Count < n.List.Length) n.List[n.Count++] = w;
                        // One life may end and the next begin within the quarter.
                        long other = (long)Math.Floor((t + CellTime / 2) / Life + start); if (other == life) other = (long)Math.Floor((t - CellTime / 2) / Life + start);
                        if (other != life && n.Count < n.List.Length && Make(row, slot, kind, other, (other - start) * Life, speed, middle, out w)) n.List[n.Count++] = w;
                    }
            }
        }

        /// <summary>The low (kind 0) or high (kind 1) of one life in one slot of a belt. Lows come one behind the other with highs in the gaps.</summary>
        bool Make(long row, long slot, int kind, long life, double born, double speed, double middle, out Whirl w)
        {
            ulong h = Dice(Globe.Seed, row, slot, kind, 1000 + life); double a = Next(ref h), b = Next(ref h), c = Next(ref h), d = Next(ref h), e = Next(ref h), f = Next(ref h);
            double z = middle + (a - .5) * RowHeight * .9; var here = Globe.Degrees(z); double far = Math.Abs(here.V), winter = .5 - .5 * Globe.Summer(born + Life / 2, here.V), storm = Math.Exp(-Math.Pow((far - (53 - 6 * winter)) / 18, 2)) * (.7 + .3 * winter);
            w = new Whirl { Born = born, Life = Life, Speed = speed * (.85 + .3 * f), Z = z, Pole = -Globe.Half(here) };
            w.X = (slot + .5 + (kind == 1 ? .5 : 0) + (b - .5) * .45) * SlotWidth + speed * born;
            if (kind == 1) { w.Depth = (4 + 9 * c) * (.35 + .65 * Math.Exp(-Math.Pow((far - 42) / 22, 2))); w.Size = 520 + 330 * d; return true; }
            if (far < 27) { w.Depth = -(1.5 + 3.5 * c) * Step(27 - far, 0, 8); w.Size = 260 + 160 * d; return w.Depth < -.3; }
            w.Depth = -(6 + 9 * c + 24 * c * c * c) * storm; w.Size = 330 + 190 * d; w.Contrast = (8 + 8 * e) * Math.Min(1, storm * 1.5); return w.Depth < -1;
        }

        /// <summary>Pressure and kind of air at a place, without what the land does.</summary>
        public Mass At(double x, double z, double t)
        {
            var m = new Mass { Degrees = Globe.Degrees(z) }; if (NoBelts) m.Pressure = 1013; else Belts(ref m, t);
            t += Shift; if (Only != null) { foreach (var w in Only) w.AddTo(ref m, x, z, t, Globe.KmPerBlock); OnlyStorm?.AddTo(ref m, x, z, t, Globe); return m; }
            LongWaves(ref m, x, z, t); ref var n = ref Around(x, z, t); for (int i = 0; i < n.Count; i++) n.List[i].AddTo(ref m, x, z, t, Globe.KmPerBlock); for (int i = 0; i < n.Storms; i++) n.StormList[i].AddTo(ref m, x, z, t, Globe);
            return m;
        }

        // ------------------------------------------------------------ wind

        /// <summary>One block up is so many metres of air. Atlas Core reckons the thinning of the air with the same number.</summary>
        public const double MetresUp = 25;
        /// <summary>What the game calls a wind of 1, in metres a second.</summary>
        public const double GameWind = 15;

        /// <summary>
        /// Metres a second to the east and to the south, so many blocks above the ground. Three forces balance: the slope of the pressure pushes, the turning of the earth pulls aside, the ground holds back.
        /// High up only the first two are left and the wind follows the lines of equal pressure. Near the ground it leans in towards the low. Where it is warmer on one side, the wind changes with altitude.
        /// </summary>
        public void Wind(in Mass m, double t, double above, double water, out double east, out double south)
        {
            double perMetre = 1 / (Globe.KmPerBlock * 1000), up = Math.Max(0, above) * MetresUp;
            double gx = m.Pressure.X * 100 * perMetre / 1.22, gz = m.Pressure.Z * 100 * perMetre / 1.22;
            if (up > 100)
            {
                double usual = NoBelts ? 0 : (Globe.Usual(t, m.Degrees.V + 1) - Globe.Usual(t, m.Degrees.V - 1)) * .5, tx = m.Warmth.X * perMetre, tz = (m.Warmth.Z + usual * m.Degrees.Z) * perMetre, steep = Math.Sqrt(tx * tx + tz * tz);
                double k = 9.81 * Math.Min(up, 6000) / 280 / (1 + steep / 1.2e-5); gx += tx * k; gz += tz * k;
            }
            double turn = 1.4584e-4 * Math.Sin(Math.Abs(m.Degrees.V) * Math.PI / 180) * Globe.Half(m.Degrees), few = Math.Exp(-up / 350), drag = Mix(8.5e-5, 3e-5, water) * few + 1.5e-5 * (1 - Math.Min(1, Math.Abs(turn) / 5e-5));
            double by = (1 - Mix(.4, .22, water) * Math.Exp(-up / 250)) / (turn * turn + drag * drag + 4e-10);
            east = (turn * gz - drag * gx) * by; south = -(turn * gx + drag * gz) * by;
            // Round a deep low the air goes in a tight curve, and that takes from the wind. The worst winter storms have 30 metres a second over land and 42 over the sea.
            double lid = Mix(30, 42, water); lid += (70 - lid) * Math.Min(1, up / 1500); double sq = (east * east + south * south) / (lid * lid), most = 1 / Math.Sqrt(Math.Sqrt(1 + sq * sq)); east *= most; south *= most; if (m.SpinX == 0 && m.SpinZ == 0) return;
            // Around a typhoon the wind leans in towards the middle near the ground. Rough land holds it back, high up it dies away.
            double low = Math.Exp(-up / 350), lean = .4 * low, k2 = (1 - Mix(.34, .02, water) * low) * (1 - .8 * Step(up, 3000, 14000)), side = Globe.Half(m.Degrees), c = Math.Cos(lean) * k2, l = Math.Sin(lean) * k2 * side; east += m.SpinX * c + m.SpinZ * l; south += m.SpinZ * c - m.SpinX * l;
        }

        /// <summary>The wind comes and goes. More so in a squall and in cold air over warm ground, less high up.</summary>
        public double Gust(in Mass m, double x, double z, double t, double above)
        {
            double clock = t * 2880, rough = (.10 + .13 * m.Polar + .3 * m.Squall + .004 * Math.Min(35, Math.Abs(m.SpinX) + Math.Abs(m.SpinZ))) * (.4 + .6 * Math.Exp(-above / 30));
            return 1 + rough * (Noise(Globe.Seed ^ 77, clock / 9 + x / 70, z / 70) + .6 * Noise(Globe.Seed ^ 78, clock / 2.7 + x / 25, z / 25));
        }

        // ------------------------------------------------------------ showers

        /// <summary>How ready the air is to bubble up, 0 to about 1.5: warm ground in the afternoon, cold air over it, moisture in it. Nothing under a high or a thick sheet of cloud.</summary>
        public double Ready(in Mass m, double t, double climateRain, double water)
        {
            double warm = Step(Globe.Usual(t, m.Degrees.V) + m.Warmth.V, 5, 27), day = Step(Globe.Warmth(Globe.Hour(t)), .35, 1) * (1 - .85 * water);
            double r = 1.15 * day * warm * (1 - .85 * m.Sinking) * (1 - .6 * m.Sheet) + .5 * m.Polar * (.45 + .55 * day) + .25 * m.Tropical * warm + .8 * m.Squall * Step(warm, 0, .5) + .2 * water * warm
                + .45 * (1 - Step(Math.Abs(m.Degrees.V - 7 * Globe.Summer(t, 1)), 4, 17)) * (1 - .5 * day);          // where the trade winds meet it rains by night as well
            return r * (.25 + .75 * Step(climateRain, .05, .65));
        }

        sealed class RowAt { public long Row; public double Travel; } readonly RowAt[] rows = new RowAt[64];
        /// <summary>How fast the clouds of a row go. It never changes, so it is worked out once.</summary>
        double RowTravel(long row) { ref RowAt r = ref rows[row & 63]; var known = r; if (known == null || known.Row != row) r = known = new RowAt { Row = row, Travel = Travel(Globe.Degrees((row + .5) * Pitch).V) }; return known.Travel; }

        const double Pitch = 460, CellLife = .15;
        /// <summary>Single clouds that rain by themselves, each with its place, its size and its hour or three. How many of them grow, and how high, follows from <see cref="Ready"/>. Gives rain (0 to 1.3) and thunder (0 to 1).</summary>
        public double Showers(double ready, double x, double z, double t, out double thunder) => Showers(ready, x, z, t, out thunder, out _);
        /// <summary>And how much of the sky the top of a thundercloud covers. That spreads further than its rain, so nobody sees a storm hang from an open sky.</summary>
        public double Showers(double ready, double x, double z, double t, out double thunder, out double anvil)
        {
            t += Shift; thunder = anvil = 0; if (ready < .06) return 0; double sum = 0; long row0 = (long)Math.Floor(z / Pitch);
            for (long row = row0 - 1; row <= row0 + 1; row++)
            {
                double drift = RowTravel(row) * t; long slot0 = (long)Math.Floor((x - drift) / Pitch);
                for (long slot = slot0 - 1; slot <= slot0 + 1; slot++)
                {
                    ulong h = Dice(Globe.Seed, row, slot, 5, 5); double start = Next(ref h); long life = (long)Math.Floor(t / CellLife + start); double age = t / CellLife + start - life;
                    h = Dice(Globe.Seed, row, slot, life, 6); double power = Next(ref h), grown = Step(ready, 1.15 - 1.1 * power, 1.45 - 1.1 * power); if (grown <= 0) continue;
                    double dx = x - drift - (slot + .5 + (Next(ref h) - .5) * .7) * Pitch, dz = z - (row + .5 + (Next(ref h) - .5) * .7) * Pitch, size = 125 + 125 * Next(ref h), d = (dx * dx + dz * dz) / (size * size); if (d > 4) continue;
                    double whole = grown * Whirl.Strength(age), here = whole * Math.Exp(-1.1 * d), fierce = Step(ready * (.6 + .4 * power), .55, 1.05); sum += here; thunder = Math.Max(thunder, here * fierce); anvil = Math.Max(anvil, whole * fierce * (1 - Step(d, 3.2, 4)));
                }
            }
            return Math.Min(1.3, sum * 1.25);
        }

        // ------------------------------------------------------------ rain

        /// <summary>How much the large weather wants to rain here, without showers and before asking how dry the climate is.</summary>
        public static double Large(in Mass m) => m.Lift + .2 * Math.Clamp((1012 - m.Pressure.V) / 14, -1.3, 1.3) - .35 * m.Sinking - 1.6 * m.Eye;

        /// <summary>From here on it rains: high in a dry climate, low in a wet one. The table comes from <c>tests/Air calibrate</c> and makes the rain of a year what the game's own climate has.</summary>
        public static double Bar(double degrees, double climateRain)
        {
            double b = Math.Min(Math.Abs(degrees) / 5, RainTable.Bands - 1.001), c = Math.Clamp(climateRain, 0, 1) * 10; int i = (int)b, j = Math.Min(9, (int)c); b -= i; c -= j;
            var q = RainTable.Bar; return Mix(Mix(q[i, j], q[i, j + 1], c), Mix(q[i + 1, j], q[i + 1, j + 1], c), b);
        }
        /// <summary>The average rain of a year that the game's own weather gives to a climate, measured.</summary>
        public static double YearlyRain(double climateRain) { double c = Math.Clamp(climateRain, 0, 1) * 10; int i = Math.Min(9, (int)c); return Mix(gameRain[i], gameRain[i + 1], c - i); }
        static readonly double[] gameRain = { .0123, .0123, .0215, .0359, .0576, .0882, .1283, .1766, .2333, .2980, .3683 };

        /// <summary>What a slope adds to the rain of the large weather, and a lee takes away. More where the air is rising already.</summary>
        static double Slopes(in Mass m, in Ground g) => g.Climb * (.07 + .2 * Clamp01(m.Lift));

        /// <summary>How far the air is from raining: above zero it rains by that much, down to about half below zero there is low cloud.</summary>
        public double Wet(in Mass m, double x, double z, double t, double climateRain, in Ground g, out double thunder) => (1 - m.Eye) * Showers(Ready(m, t, climateRain, g.Water) * (1 + .25 * g.Climb), x, z, t, out thunder) + Large(m) + Slopes(m, g) - Bar(m.Degrees.V, climateRain);

        /// <summary>Rain or snow as the game counts it, 0 to 1.</summary>
        public double Rain(double x, double z, double t, double climateRain, in Ground g) { var m = At(x, z, t); return Falls(Wet(m, x, z, t, climateRain, g, out _)); }
        public static double Falls(double wet) => wet <= 0 ? 0 : Math.Min(1, wet * 2.2);
    }
}
