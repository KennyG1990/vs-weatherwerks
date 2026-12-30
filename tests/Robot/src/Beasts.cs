using System; using System.Collections.Generic; using System.Diagnostics;
using Vintagestory.API.Common; using Vintagestory.API.Common.Entities; using Vintagestory.API.MathTools; using WeatherWerks; using WeatherWerks.Air;

public sealed partial class Robot
{
    /// <summary>One creature that makes weather, at once and without waiting for the next question, or none. The ten numbers of the list: place, reach, degrees, wind, wet, fog, kind, number.</summary>
    void Breathes(params double[] one) => Breathe(sapi, Weather.Server.Creatures, one);
    static void Breathe(ICoreAPI api, Creatures who, double[] one)
    {
        int List(int dimension, double x, double y, double z, double far, double[] into) { one.CopyTo(into, 0); return 1; } if (one.Length == 10) api.ObjectCache[Creatures.Theirs] = (Func<int, double, double, double, double, double[], int>)List; else api.ObjectCache.Remove(Creatures.Theirs);
        typeof(Creatures).GetMethod("Ask", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(who, new object[] { 0f });
    }
    /// <summary>For pictures: something cold that blows and snows, so many blocks east of the player, or nothing. Both sides have to be told, breathe and .wtbreathe.</summary>
    static double[] Cold(string[] a, EntityPos p) => a.Length == 0 ? Array.Empty<double>() : new[] { p.X + D(a)[0], p.Y + 1, p.Z, 40, -22, 12, .8, .5, 0, 9 };
    /// <summary>Weather that creatures make, with a made-up list in the place of the other mod: one cold and wet, one hot and dry. What the thermometer, the wind and the snowfall say near them, that it is gone with the list, and what twenty cost.</summary>
    void Beasts(string[] a)
    {
        Later("beasts"); const string theirs = "aetherkin.weather.sources", ours = "weatherwerks.creatures"; var w = Weather.Server; var cache = sapi.ObjectCache; int asked = 0; bool fails = false; var all = new List<double[]>(); double day = Now, x = Spawn.X, z = Spawn.Z; int ground = World.GetRainMapHeightAt((int)x + 40, (int)z); double y = ground + 15;
        int List(int dimension, double px, double py, double pz, double far, double[] into) { asked++; if (fails) throw new InvalidOperationException("made up by the check"); int n = Math.Min(all.Count, into.Length / 10); for (int i = 0; i < n; i++) all[i].CopyTo(into, i * 10); return n; }
        ClimateCondition Air(double px, double pz, EnumGetClimateMode mode, double when) => World.GetClimateAt(new BlockPos((int)px, (int)y, (int)pz, 0), mode, when); var of = EnumGetClimateMode.ForSuppliedDateValues; var now = EnumGetClimateMode.NowValues;
        void Then(int ms, Action next) => sapi.Event.RegisterCallback(_ => { try { next(); } catch (Exception e) { Say("FAIL beasts broke off: " + e); bad++; cache.Remove(theirs); Finish(); } }, ms);
        Check(!cache.ContainsKey(ours), "without a list there is no entry for the other mod"); var config = sapi.World.Config; bool noted = config.GetBool(Creatures.Runs); config.SetBool(Creatures.Setting, false); noted &= config.GetBool(Creatures.Runs); config.SetBool(Creatures.Setting, true); Check(noted, "the server has noted that it makes this weather, and the note stays when the setting is changed"); double coldX = x + 40, hotX = x - 60; float was = Air(coldX + 5, z, of, day).Temperature;
        all.Add(new[] { coldX + .5, y + .5, z + .5, 40, -20, 10, .8, .5, 0, 7 }); all.Add(new[] { hotX + .5, y + .5, z + .5, 30, 15, 6, 0, .4, 4, 8 }); cache[theirs] = (Func<int, double, double, double, double, double[], int>)List;
        Then(700, () =>
        {
            Check(cache.TryGetValue(ours, out object o) && o is Func<int, double, double, double, long, double[], bool>, "with a list the entry is there"); var part = (Func<int, double, double, double, long, double[], bool>)o; Check(asked is >= 1 and <= 4, $"the list was asked for {asked} times in 0.7 s");
            var here = Air(coldX + 5, z, now, 0); var usual = Air(coldX + 5, z, of, Now); double want = -20 * Math.Pow(1 - 5 / 40.0, 2); Check(Math.Abs(here.Temperature - usual.Temperature - want) < .3, $"five blocks from the cold one it is {N(here.Temperature - usual.Temperature)} degrees colder, {N(want)} by the rule");
            // A blizzard gives snow where it is cold enough, and never rain.
            string fell = ""; bool asRuled = true; foreach (int far in new[] { 1, 5, 12, 25 }) { var n1 = Air(coldX + far, z, now, 0); var n0 = Air(coldX + far, z, of, Now); double by = .8 * Math.Pow(1 - far / 40.0, 2), got = 1 - (1 - n1.Rainfall) / Math.Max(.001, 1 - n0.Rainfall); asRuled &= Math.Abs(got - (n1.Temperature < 1.5 ? by : 0)) < .05; fell += $" {N(n1.Temperature)} degrees {N(got, "0.00")},"; } Check(asRuled, $"it snows below 1.5 degrees and nothing falls above:{fell.TrimEnd(',')}"); Check(Air(coldX + 5, z, of, day).Temperature == was, "who asks for a day gets the weather without them");
            // What the wind is without creatures, a moment earlier or later.
            double East(double px) { w.Wind(px, y + .5, z + .5, out double e, out double _, false); return (World.GetWindSpeedAt(new Vec3d(px, y + .5, z + .5)).X - e) * Sky.GameWind; } double right = East(coldX + 10.5), left = East(coldX - 9.5), draw = East(hotX + 8), edge = East(coldX + 41); Check(right > 9.5 && left < -9.5 && draw < -5.5 && Math.Abs(edge) < .01, $"wind flows out of the cold with {N(right)} and {N(-left)} m/s, into the heat with {N(-draw)}, and {N(Math.Abs(edge), "0.00")} at the edge");
            var into = new double[6]; bool some = part(0, coldX + 5, y, z, 0, into); double full = into[0]; bool none = part(0, coldX + 5, y, z, 7, into), other = part(1, coldX + 5, y, z, 0, into); Check(some && full < -10 && !none && into[0] == 0 && !other, $"its own part can be left out: {N(full)} degrees with it, nothing without, nothing in another dimension"); part(0, coldX + 1.5, ground + 12, z + .5, 0, into); double sinks = into[2]; part(0, coldX + 1.5, ground + 1, z + .5, 0, into); Check(sinks < -1 && Math.Abs(into[2]) < Math.Abs(sinks) / 2, $"the cold air sinks with {N(-sinks)} m/s and with {N(-into[2])} next to the ground");
            // Twenty of them far apart, and what one round and one question cost.
            all.Clear(); for (int i = 0; i < 20; i++) all.Add(new[] { x + i * 700, y, z + i * 300, 60, -20, 10, .5, .5, 0, 100.0 + i }); var c = w.Creatures; double spent = c.Spent; int rounds = c.Asked;
            Then(3000, () =>
            {
                double round = (c.Spent - spent) / Math.Max(1, c.Asked - rounds), sum = 0; double Each(double px, double pz) { long t = 0; for (int r = 0; r < 3; r++) { t = Stopwatch.GetTimestamp(); for (int i = 0; i < 300000; i++) if (c.At(px + (i & 31), y, pz, 0, out var f)) sum += f.Degrees; t = Stopwatch.GetTimestamp() - t; } return t * 1e6 / Stopwatch.Frequency / 300000 * 1000; }
                double far = Each(x + 350, z + 5000), close = Each(x + 700, z + 300), tick = round * 4 / 30 + 500 * far / 1e6; Check(c.Asked - rounds is > 4 and < 15 && tick < .005, $"{c.Asked - rounds} rounds in 3 s, one with twenty takes {N(round, "0.0000")} ms, a question far from all {N(far)} ns, next to one {N(close)} ns: {N(tick, "0.0000")} ms a tick with five hundred questions, limit 0.005");
                // More of them than the list has room for at first. The last one, farthest from the corner of the world, must not be left out.
                all.Clear(); for (int i = 0; i < 300; i++) all.Add(new[] { x + i * 130, y, z + i * 90, 60, -20, 10, 0, 0, 0, 1000.0 + i }); Then(600, () => { int felt = 0; for (int i = 0; i < 300; i++) if (c.At(x + i * 130, y, z + i * 90, 0, out var f) && f.Degrees == -20) felt++; Check(felt == 300, $"with 300 in the world {felt} of them are felt where they are"); cache.Remove(theirs); Then(600, () =>
                {
                    Check(!cache.ContainsKey(ours) && !c.At(x, y, z, 0, out _), "without the list the entry and the weather are gone"); cache[theirs] = (Func<int, double, double, double, double, double[], int>)List; Then(600, () =>
                    {
                        bool again = cache.ContainsKey(ours); fails = true; Then(600, () => { int then = asked; Check(again && !cache.ContainsKey(ours) && !c.At(x, y, z, 0, out _), "a list that fails is dropped, and the entry with it"); Then(700, () => { Check(asked == then, "and is not asked again"); cache.Remove(theirs); Finish(); }); });
                    });
                }); });
            });
        });
    }
}
