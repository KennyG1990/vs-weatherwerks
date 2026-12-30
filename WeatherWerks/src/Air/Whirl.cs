using System;

namespace WeatherWerks.Air
{
    /// <summary>
    /// A low or a high on its way over the map. It is born, deepens, fills and is gone. A low of the middle latitudes has a warm front ahead of it and a cold front behind, with warm air between them,
    /// and the cold front catches up as it grows old. Distances in here are kilometres of the weather map, east and towards the pole.
    /// </summary>
    public struct Whirl
    {
        /// <summary>Where its middle is at the day <see cref="Born"/>, and how many blocks a day it goes east.</summary>
        public double X, Z, Speed;
        public double Born, Life;
        /// <summary>Hectopascals at its deepest (below zero) or highest.</summary>
        public double Depth;
        /// <summary>Kilometres from the middle to where the slope is steepest.</summary>
        public double Size;
        /// <summary>Degrees between the warm air and the cold air at its fronts. Nothing for highs and for the lows of the tropics.</summary>
        public double Contrast;
        /// <summary>-1 where the pole is up the map (north), 1 where it is down.</summary>
        public double Pole;

        public double Age(double t) => (t - Born) / Life;
        public double Middle(double t) => X + Speed * (t - Born);
        /// <summary>How far it has come: nothing at birth, all of it a little before half its life, nothing at the end.</summary>
        public static double Strength(double age) { return age <= 0 || age >= 1 ? 0 : .5 - .5 * Math.Cos(2 * Math.PI * age * (1.3 - .3 * age)); }

        /// <summary>Everything ends here, in kilometres from the middle.</summary>
        public double Reach => Contrast > 0 ? 2.9 * Size + 250 : 2.7 * Size;

        static readonly double WarmS = Math.Sin(.42), WarmC = Math.Cos(.42);

        public void AddTo(ref Mass m, double x, double z, double t, double kmPerBlock)
        {
            double dx = (x - Middle(t)) * kmPerBlock, dz = (z - Z) * kmPerBlock * Pole, far2 = dx * dx + dz * dz, reach = Reach; if (far2 > reach * reach) return;
            double age = Age(t), s = Strength(age); if (s < .004) return;
            var e = new Slope(dx, kmPerBlock); var n = new Slope(dz, 0, kmPerBlock * Pole);
            var r = (e * e + n * n + 1e-6).Sqrt(); var edge = 1 - r.Step(reach * .7, reach); var u = r / Size;
            m.Pressure += (u * u * -.5).Exp() * edge * (Depth * s);
            if (Contrast <= 0)
            {
                // A wave in the trade winds is a day of showers. A high presses the air down and keeps it dry.
                double w = Math.Exp(-.5 * u.V * u.V) * edge.V * s; if (Depth < 0) m.Lift += .8 * w * Math.Min(1, -Depth / 4); else m.Sinking += w * Math.Min(1, Depth / 12); return;
            }
            // The tip of the warm air moves away from the middle as the cold front catches up. The two fronts start there.
            double old = Sums.Step(age, .3, .85), tip = old * 1.1 * Size; var te = e - tip * .82; var tn = n + tip * .57;
            // Ahead of the warm front, towards the pole and the east. Behind the cold front, to the west of it. The cold front trails back in a curve, and stands steeper with age.
            var ahead = te * WarmS + tn * WarmC; double lean = Sums.Mix(.55, .25, old); var back = tn.V < 0 ? tn * tn * (-.35 / Size) : (Slope)0; var behind = (tn * lean + back - te) * (1 / Math.Sqrt(1 + lean * lean));
            double full = s * Math.Min(1, -Depth / 14), k = edge.V;
            var warm = (1 - ahead.Step(-170, 60)) * (1 - behind.Step(-30, 45)) * edge * (u * u * -.16).Exp(); var cold = behind.Step(-25, 60) * edge * (u * u * -.2).Exp();
            m.Warmth += (warm * .62 - cold * .5) * (Contrast * s);
            // The pressure has a kink along the fronts. The wind turns there at once, not little by little.
            var down = -tn; var souths = down.Step(-.1 * Size, .15 * Size) * (1 - down.Step(1.7 * Size, 2.5 * Size)); var easts = te.Step(-.1 * Size, .15 * Size) * (1 - te.Step(1.6 * Size, 2.3 * Size)); double south = souths.V, east = easts.V;
            if (south > 0) m.Pressure -= (behind.Bell(80) * 1.8 + behind.Bell(320) * 6.4) * edge * souths * full; if (east > 0) m.Pressure -= ahead.Bell(320) * edge * easts * (4.4 * full);
            // Warm air glides up over the cold air ahead: a high veil far out, sheets of cloud nearer, rain in front of the line. Cold air pushes in under the warm air: one narrow, towering band.
            double a = ahead.V, b = behind.V, glide = Sums.Step(a, -40, 90) * (1 - Sums.Step(a, 200, 430)) * east, push = Math.Exp(-.6931 * (b - 12) * (b - 12) / (52.0 * 52)) * south;
            // Where the fronts have met, the band goes from the tip to the middle and curls around it.
            double along = Math.Clamp((e.V * .82 - n.V * .57) / Math.Max(tip, 1), 0, 1), oe = e.V - along * tip * .82, on = n.V + along * tip * .57, off = Math.Sqrt(oe * oe + on * on), wrap = Math.Exp(-.6931 * off * off / (130.0 * 130)) * (.35 + .65 * old) + .5 * Math.Exp(-.5 * far2 / (.45 * .45 * Size * Size));
            m.Lift += k * full * (.95 * glide + 1.15 * push + .9 * wrap);
            m.Veil = Math.Max(m.Veil, k * s * Sums.Step(a, -80, 60) * (1 - Sums.Step(a, 600, 1000)) * Sums.Step(te.V, -.3 * Size, .1 * Size)); m.Sheet = Math.Max(m.Sheet, k * s * Math.Max(wrap, Sums.Step(a, -60, 60) * (1 - Sums.Step(a, 330, 640)) * east));
            m.Squall = Math.Max(m.Squall, k * full * push); m.Tropical += k * s * warm.V; m.Polar += k * s * cold.V * (1 - Sums.Step(b, 700, 1500));
        }
    }

    /// <summary>The air over a place: what the belts and the travelling lows and highs add up to.</summary>
    public struct Mass
    {
        /// <summary>Hectopascals at sea level.</summary>
        public Slope Pressure;
        /// <summary>Degrees warmer or colder than usual, because the air comes from elsewhere.</summary>
        public Slope Warmth;
        public Slope Degrees;
        /// <summary>Air going up over fronts and around lows (0 to about 1.5), and coming down in highs (0 to 1).</summary>
        public double Lift, Sinking;
        /// <summary>High veil, layered cloud, and the narrow band of a cold front, 0 to 1.</summary>
        public double Veil, Sheet, Squall;
        /// <summary>Warm moist air between the fronts, and cold air behind them, 0 to 1.</summary>
        public double Tropical, Polar;
        /// <summary>The wind around a typhoon in the open, metres a second to the east and south. Its pressure makes no other wind: so close to the middle the turning of the air itself holds against it.</summary>
        public double SpinX, SpinZ;
        /// <summary>1 in the eye of a typhoon. There the air comes down and dries, however damp the land is.</summary>
        public double Eye;
        /// <summary>Hectopascals that the long waves of the upper air add. Well above zero a high stays for weeks.</summary>
        public double Ridge;
    }
}
