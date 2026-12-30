using System;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks.Air
{
    /// <summary>What kinds of cloud stand over a place, each 0 to 1.</summary>
    public struct Cover
    {
        /// <summary>A closed deck, a thin high veil, small heaps, and a tower that rains by itself.</summary>
        public double Deck, Veil, Heaps, Tower;
        /// <summary>Rain or snow as the game counts it, and thunder.</summary>
        public double Rain, Thunder;
        /// <summary>Hail from the heart of the tallest towers, where the updraft carries drops up into the frost again and again. In warm countries it melts on its way down.</summary>
        public double Hail;
        /// <summary>How far the air is from raining, see <see cref="Sky.Wet"/>.</summary>
        public double Wet;
        /// <summary>How much of the sun they take away.</summary>
        public double Shade => Clamp01(Math.Max(Math.Max(.75 * Deck + .25 * Rain, Tower), Math.Max(.35 * Heaps, .2 * Veil)));
    }

    /// <summary>One tile of cloud: how thick, how bright, flat (1) or heaped (0), and how dense.</summary>
    public struct Tile
    {
        public double Thick, Bright, Flat, Dense;
        /// <summary>How many blocks it reaches up from its lower edge, the way the game draws a tile: what is heaped grows with its thickness, what is flat does not.</summary>
        public double Tall => Thick <= .1 ? 0 : 500 * (1 - Flat) * Math.Max(0, 1 - 3 * Flat) * (Thick - .1) * (Thick - .1);
    }

    public sealed partial class Sky
    {
        public Cover Clouds(in Mass m, double x, double z, double t, double climateRain, in Ground g)
        {
            double ready = Ready(m, t, climateRain, g.Water) * (1 + .25 * g.Climb), large = Large(m) + Slopes(m, g) - Bar(m.Degrees.V, climateRain), tower = (1 - m.Eye) * Showers(ready, x, z, t, out double thunder, out double anvil); thunder *= 1 - m.Eye;
            var c = new Cover { Wet = large + tower, Thunder = thunder, Tower = Clamp01(tower), Veil = Clamp01(m.Veil) }; c.Rain = Falls(c.Wet);
            if (thunder > .5) { double warm = Globe.Usual(t, m.Degrees.V) + m.Warmth.V; c.Hail = Step(thunder, .52, .85) * Step(warm, 7, 12) * (1 - Step(warm, 23, 30)); }
            c.Deck = Math.Max(Math.Max(Step(large, -.2 + .12 * climateRain, -.02), .85 * Clamp01(m.Sheet)), .95 * Step(anvil, .25, .6) * (1 - m.Eye));
            double day = Step(Globe.Warmth(Globe.Hour(t)), .2, .8), damp = Step(climateRain, .08, .7); c.Heaps = Clamp01((.12 + .55 * Clamp01(ready) + .35 * Math.Min(1, m.Polar)) * (.35 + .65 * Math.Max(day, g.Water)) * (.25 + .75 * damp) * (1 - .8 * m.Sinking));
            return c;
        }

        /// <summary>How clear a ring stands around the sun, 0 to 1. The ice in a high veil bends the light by 22 degrees. Lower cloud hides it.</summary>
        public static double Ring(in Cover c) => Step(c.Veil, .15, .6) * (1 - Step(Math.Max(Math.Max(c.Deck, c.Tower), .8 * c.Heaps), .12, .45)) * (1 - Step(c.Rain, 0, .1));

        /// <summary>Somebody ordered rain or dry weather, from -1 to 1. The sky goes along with it.</summary>
        public static void Ordered(ref Cover c, double v) { c.Rain = Clamp01(v); c.Deck = Step(v, -.35, .02); c.Tower = c.Thunder = c.Hail = 0; c.Veil *= 1 - c.Deck; c.Heaps *= 1 - c.Deck; c.Wet = v; }

        /// <summary>The tile of cloud with this number in the field that drifts with the wind. The same tile keeps its shape while the weather changes it.</summary>
        public Tile Look(in Cover c, double px, double pz)
        {
            double n = Clamp01(.5 + .75 * (.6 * Noise(Globe.Seed ^ 41, px / 3.4, pz / 3.4) + .4 * Noise(Globe.Seed ^ 42, px / 1.45, pz / 1.45))), rough = Noise(Globe.Seed ^ 43, px * .77, pz * .77);
            // The highest cloud that is there wins the tile: tower, deck, heap, veil.
            if (c.Tower > .1 && n < .35 + c.Tower) return Towers(c, rough);
            if (c.Deck > .05 && n < c.Deck * 1.2) return Decks(c, rough);
            if (n < c.Heaps) return Heaped(c, n, rough);
            double streak = .5 + .5 * Noise(Globe.Seed ^ 44, (px + .4 * pz) / 8, (pz - .4 * px) / 1.7); if (c.Veil > .04 && streak < .25 + c.Veil) return new Tile { Thick = .14 + .06 * c.Veil, Bright = 1, Flat = 1, Dense = .06 + .22 * c.Veil * (.6 + .4 * streak) };
            return default;
        }
        static Tile Towers(in Cover c, double rough) => new() { Thick = Math.Min(1, .42 + .5 * c.Tower + .1 * rough), Bright = .95 - .5 * c.Tower, Flat = 0, Dense = 1 };
        static Tile Decks(in Cover c, double rough) => new() { Thick = Math.Min(1, .22 + .3 * c.Deck + .3 * c.Rain + .06 * rough), Bright = Mix(.97, .8, c.Deck) - .32 * c.Rain, Flat = Mix(.45, .12, Math.Max(c.Rain, c.Deck - .4)), Dense = Mix(.35, 1, c.Deck) };
        static Tile Heaped(in Cover c, double n, double rough) => new() { Thick = .16 + .55 * Math.Min(.6, c.Heaps - n) + .04 * rough, Bright = 1, Flat = 0, Dense = .9 };

        /// <summary>Where the clouds of a place begin, in blocks above the land around. A grey deck without rain hangs a little higher than what rains.</summary>
        public static double Edge(in Cover c, double gap) => Ceiling(gap) + 26 * c.Deck * (1 - c.Rain);

        /// <summary>How many blocks the tallest cloud over a place reaches up from where the clouds begin: 340 for a full thunderstorm, 150 under steady rain, up to 80 for the heaps of a fair day, nothing without cloud. The thin veil hangs above all of them and does not count.</summary>
        public static double Tall(in Cover c) => Math.Max(Math.Max(Step(c.Tower, .02, .1) * Towers(c, 0).Tall, Step(c.Deck, 0, .1) * Decks(c, 0).Tall), Heaped(c, .05, 0).Tall);
    }
}
