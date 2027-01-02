using System; using System.Collections.Generic; using System.Diagnostics; using System.Linq; using System.Threading.Tasks; using WeatherWerks.Air;
static partial class Program
{
    /// <summary>Tornadoes, waterspouts and hail: where and when they come, how they go, what is inside.</summary>
    static void Twister()
    {
        const double year = 108; var globe = World(); var four = new ParallelOptions { MaxDegreeOfParallelism = Threads };
        // How many come in sight of a place in a year, and how many right over it. Each is counted once.
        (double sight, double hit, double cold, double top, List<(Twister w, Sky sky)> all) Year(double lat, bool sea, int worlds = 24, double pole = 50000)
        {
            var list = new List<(Twister, Sky)>(); int hit = 0, cold = 0; Parallel.For(0, worlds, four, k => { var sky = new Sky(World(700 + k, 108, pole)); if (sea) sky.Land = new Ocean(); double z = At(sky.Globe, lat); var into = new Twister[8]; var known = new Dictionary<Twister, double>();
                for (double t = 500; t < 500 + year; t += .016) { int n = sky.Twisters(Mid, z, t, 400, into); for (int i = 0; i < n; i++) { into[i].Where(t, out double x, out double zz); double d = Math.Sqrt((x - Mid) * (x - Mid) + (zz - z) * (zz - z)); known[into[i]] = Math.Min(d, known.GetValueOrDefault(into[i], 1e9)); } }
                lock (list) foreach (var (w, d) in known) if (d < 400) { list.Add((w, sky)); if (d < 40) hit++; if (globe.Summer(w.Mid, lat) < -.3) cold++; } });
            return (list.Count / (double)worlds, hit / (double)worlds, list.Count == 0 ? 0 : cold / (double)list.Count, list.Count == 0 ? 0 : list.Max(p => p.Item1.Top), list);
        }
        var plain = Year(42, false); Check(plain.sight is > .4 and < 2 && plain.hit < .35, $"on a plain at 42 degrees {plain.sight:0.0} a year come within 400 blocks, {plain.hit:0.00} within 40, up to {plain.top:0} m/s"); Check(plain.cold < .05, $"{100 * plain.cold:0} % of them in winter");
        var south = Year(-42, false, 12); Check(south.sight is > .3 and < 2.4, $"{south.sight:0.0} a year at 42 degrees south");
        var pole = Year(68, false, 12); var line = Year(3, false, 12); Check(pole.sight < .15 && line.sight < .15, $"hardly any at 68 degrees ({pole.sight:0.00}) and at the equator ({line.sight:0.00})");
        var warm = Year(22, true, 12); Check(warm.sight is > .4 and < 4 && warm.all.All(p => p.w.Spout) && warm.top < 51, $"over a warm sea {warm.sight:0.0} waterspouts a year in sight, up to {warm.top:0} m/s");
        var spare0 = new Twister[8]; if (plain.all.Count == 0) { Check(false, "there are tornadoes at all"); return; }
        // Each belongs to a thundercloud, with a falling glass and never a high.
        int cloud = 0, high = 0, sun = 0; foreach (var (w, sky) in plain.all.Concat(south.all)) { double best = 0; for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++) { var m = sky.At(w.X + i * 60, w.Z + j * 60, w.Mid); best = Math.Max(best, sky.Clouds(m, w.X + i * 60, w.Z + j * 60, w.Mid, .6, default).Thunder); } if (best > .5) cloud++; var here = sky.At(w.X, w.Z, w.Mid); if (here.Sinking > .5) high++; if (globe.Hour(w.Mid) is > 11 and < 21) sun++; }
        int all = plain.all.Count + south.all.Count; Check(cloud >= .97 * all && high == 0, $"{cloud} of {all} hang from a thundercloud, {high} under a high"); Check(sun > .6 * all, $"{sun} of {all} between eleven and nine in the evening");

        // Who looks from elsewhere sees the same one.
        var (one, its) = plain.all.MaxBy(p => p.w.Top); int same = 0; var spare = new Twister[8]; for (int i = 0; i < 40; i++) { var other = new Sky(its.Globe); int n = other.Twisters(one.X + (i - 20) * 15, one.Z + (i % 7 - 3) * 60, one.Mid, 900, spare); if (spare.Take(n).Any(w => w.Key == one.Key && Math.Abs(w.X - one.X) < 1e-6 && w.Top == one.Top)) same++; } Check(same == 40, $"from {same} of 40 places the same tornado is seen");
        // It hangs from a cloud that covers the sky for whoever stands near it.
        double open = 1, usualDeck = 0; foreach (var (w, sky) in plain.all) { double thin = 1; for (int i = 0; i < 8; i++) { double x = w.X + 150 * Math.Cos(i * Math.PI / 4), z = w.Z + 150 * Math.Sin(i * Math.PI / 4); thin = Math.Min(thin, sky.Clouds(sky.At(x, z, w.Mid), x, z, w.Mid, .6, default).Deck); } open = Math.Min(open, thin); usualDeck += thin / plain.all.Count; } Check(open > .8, $"150 blocks from one the sky is covered by {open:P0} at least, usually by {usualDeck:P0}");
        // Also after it has stood on a house as long as it may, whoever is near finds it. In a world that is twice as wide as well, where the weather goes faster.
        int lost = 0, looked = 0; double behind = 0; foreach (var (w, sky) in plain.all.Concat(Year(42, false, 12, 100000).all)) foreach (double near in new[] { 40.0, -40, 100, -100 }) { double t = w.Mid + .3 * w.Half; sky.Hold(w, WeatherWerks.Air.Twister.Longest, near > 0 ? -WeatherWerks.Air.Twister.Aside : WeatherWerks.Air.Twister.Aside, WeatherWerks.Air.Twister.Aside); w.Where(t, out double x, out double z); behind = Math.Max(behind, Math.Abs(w.Drift * w.Held)); looked++; int n = sky.Twisters(x + near, z, t, 160, spare0); if (!spare0.Take(n).Any(q => q.Id == w.Id && Math.Abs(q.Held - w.Held) < 1e-9)) lost++; sky.Hold(w, 0, 0, 0); } Check(lost == 0, $"one that has stood still hangs up to {behind:0} blocks behind, and is found {looked - lost} of {looked} times");
        // How it goes: a person who runs does 6 blocks a second, a day has 2880 of them.
        double life = 2 * one.Half * 2880, fast = 0, jump = 0, px = 0, pz = 0; for (double t = one.Mid - one.Half; t < one.Mid + one.Half; t += .2 / 2880) { one.Where(t, out double x, out double z); if (px != 0) { double d = Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)); jump = Math.Max(jump, d); fast = Math.Max(fast, d * 5); } px = x; pz = z; }
        Check(life is > 90 and < 240 && fast < 5.5 && jump < 1.2, $"it stands for {life:0} seconds of play and goes at most {fast:0.0} blocks a second, slower than somebody who runs");
        // Big ones and little ones, each with a shape of its own.
        var made = plain.all.Concat(south.all).Select(p => p.w).ToList(); double least = made.Min(w => w.Core), widest = made.Max(w => w.Core), usual = made.Select(w => w.Core).Order().ElementAt(made.Count / 2); Check(least < 5 && widest > 11 && usual < .55 * widest && widest <= WeatherWerks.Air.Twister.Widest, $"from {least:0.0} to {widest:0.0} blocks to the strongest wind, half of them under {usual:0.0}");
        Check(made.Min(w => w.Cone) < .5 && made.Max(w => w.Cone) > 1.4 && made.Select(w => w.Bend).Distinct().Count() == made.Count && made.Any(w => w.Rises) && made.Any(w => !w.Rises), $"ropes, cones and wedges ({made.Min(w => w.Cone):0.0} to {made.Max(w => w.Cone):0.0}), no two of {made.Count} wind alike, with {made.Count(w => w.Rises)} the dust climbs first"); Check(made.Where(w => w.Core > .7 * widest).Average(w => w.Top) > made.Where(w => w.Core < usual).Average(w => w.Top) + 10, "the wide ones blow harder");
        // It comes, it stands, it goes. It does no harm before it is down, and nothing of it ever jumps.
        int early = 0, whole = 0, gone = 0; double bendy = 0, leap = 0, warn = 1e9; foreach (var w in made)
        {
            double tip = 1, t0 = w.Mid - w.Half, qx = 0, qz = 0; bool stood = false, first = true; double down = 0; for (double t = t0; t <= w.Mid + w.Half; t += .2 / 2880) { if (w.Power(t) > .01 && w.Tip(t) > .12 && w.Rope(t) == 0) early++; if (w.Tip(t) < .01 && w.Power(t) > .99) { if (!stood) down = (t - t0) * 2880; stood = true; } leap = Math.Max(leap, Math.Abs(w.Tip(t) - tip)); tip = w.Tip(t); w.Spine(.6, t, 100, out double sx, out double sz); if (!first) bendy = Math.Max(bendy, Math.Sqrt((sx - qx) * (sx - qx) + (sz - qz) * (sz - qz)) * 5); qx = sx; qz = sz; first = false; }
            if (stood) { whole++; warn = Math.Min(warn, down); } if (w.Power(w.Mid + w.Half) == 0 && w.Lid(w.Mid + .9999 * w.Half) < .01 && !w.Lives(w.Mid + w.Half)) gone++;
        }
        Check(early == 0 && whole == made.Count && gone == made.Count, $"{whole} of {made.Count} touch down and end, none blows before it is down, the quickest is down after {warn:0} seconds"); Check(leap < .03 && bendy is > .5 and < 15, $"it bends with up to {bendy:0.0} blocks a second and never jumps, its tip goes at most {100 * leap:0.0} % of the way in a fifth of a second");
        // What is inside.
        (double v, double e, double s, double up) In(double r, double angle, double above) { double e = 0, s = 0, up = 0; one.Where(one.Mid, out double x, out double z); if (above > 6) { one.Spine(above / 100, one.Mid, 100, out double bx, out double bz); x += bx; z += bz; } one.AddTo(x + r * Math.Cos(angle), z + r * Math.Sin(angle), one.Mid, above, ref e, ref s, ref up); return (Math.Sqrt(e * e + s * s), e, s, up); }
        double most = 0, at = 0; for (double r = 0; r < 100; r += .5) { double v = In(r, 1, 30).v; if (v > most) { most = v; at = r; } } Check(Math.Abs(at - one.Core) < 1 && Math.Abs(most / one.Top - 1) < .06, $"strongest at the edge of its core, {most:0} m/s at {at:0.0} blocks"); double far = In(one.Core * 5, 2, 30).v; Check(In(one.Core * 14.5, 2, 1).v == 0 && far < .25 * one.Top * 1.2, $"five cores away {far:0} m/s, fourteen away nothing");
        Check(In(one.Core * 2, 0, 30).s < 0, "it turns against the clock in the north"); Check(In(one.Core * 2, 0, 0).e < 0 && In(0, 0, 8).up > 12, $"near the ground it draws in, in the middle it lifts with {In(0, 0, 8).up:0} m/s");
        // Hail: hours of it at a place. Never in winter or without thunder.
        (double spells, double winter, double wrong) Hail(double lat) { int n = 0, cold = 0, wrong = 0; object gate = new(); Parallel.For(0, 24, four, k => { var sky = new Sky(World(700 + k)); double z = At(sky.Globe, lat), last = -9; for (double t = 500; t < 500 + year; t += .02) { var m = sky.At(Mid, z, t); var c = sky.Clouds(m, Mid, z, t, .6, default); if (c.Hail < .3) continue; lock (gate) { if (t - last > .3) { n++; if (globe.Summer(t, lat) < -.5) cold++; } if (c.Thunder < .5 || c.Rain < .3) wrong++; } last = t; } }); return (n / 24.0, n == 0 ? 0 : cold / (double)n, wrong); }
        var h45 = Hail(45); var h3 = Hail(3); Check(h45.spells is > .7 and < 6 && h45.winter < .05 && h45.wrong == 0, $"hail falls {h45.spells:0.0} times a year on a place at 45 degrees, {100 * h45.winter:0} % of it in the depth of winter, always with thunder and rain"); Check(h3.spells < .35 * h45.spells, $"{h3.spells:0.0} times at the equator");
        // Four tornadoes within 1200 blocks: the nearest three are kept even when the closest lies last in grid order.
        {
            var buf = new Twister[3]; Span<double> d = stackalloc double[3]; int kn = 0;
            var ids = new[] { (1L, 900.0), (2L, 350.0), (3L, 720.0), (4L, 80.0), (5L, 1050.0) };
            foreach (var (id, dist) in ids) kn = Sky.KeepNearest(new Twister { Id = id }, dist * dist, buf, d, kn);
            Check(kn == 3 && buf[0].Id == 4 && buf[1].Id == 2 && buf[2].Id == 3, $"KeepNearest keeps the nearest three in order: [{string.Join(", ", buf.Select(w => w.Id))}]");
            var sky4 = new Sky(World(12345)); double z4 = At(sky4.Globe, 42), t4 = 500;
            var map = (System.Collections.Concurrent.ConcurrentDictionary<(long, long, long), Twister>)typeof(Sky).GetField("twisters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(sky4);
            var rowTravel = typeof(Sky).GetMethod("RowTravel", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            const double pitch = 460, cellLife = .15;
            double wide4 = 1200 + .35 * pitch + 112;
            var keys = new List<(long, long, long)>();
            for (; ; t4 += .05)
            {
                keys.Clear(); double at4 = t4 + sky4.Shift;
                for (long row = (long)Math.Ceiling((z4 - wide4) / pitch - .5); row <= (long)Math.Floor((z4 + wide4) / pitch - .5) && keys.Count < 4; row++)
                {
                    double travel = (double)rowTravel.Invoke(sky4, new object[] { row }), drift = travel * at4;
                    for (long slot = (long)Math.Ceiling((Mid - drift - wide4) / pitch - .5); slot <= (long)Math.Floor((Mid - drift + wide4) / pitch - .5) && keys.Count < 4; slot++)
                    {
                        ulong h = Sums.Dice(sky4.Globe.Seed, row, slot, 5, 5);
                        double start = Sums.Next(ref h);
                        long cLife = (long)Math.Floor(at4 / cellLife + start); double age = at4 / cellLife + start - cLife;
                        if (Math.Abs(age - .47) > .16) continue;
                        h = Sums.Dice(sky4.Globe.Seed, row, slot, cLife, 9);
                        double luck = Sums.Next(ref h);
                        if (luck <= .4) keys.Add((row, slot, cLife));
                    }
                }
                if (keys.Count == 4) break;
            }
            // Place distances in descending order so the closest tornado is visited LAST by Sky.Twisters.
            var offs = new[] { 1050.0, 720.0, 350.0, 80.0 };
            for (int i = 0; i < keys.Count; i++)
                map[keys[i]] = new Twister { Id = i + 1, Place = keys[i], X = Mid + offs[i], Z = z4, Mid = t4, Half = 1, Top = 60, Core = 8, Side = 1, Key = i + 1 };
            var got3 = new Twister[3]; int n3 = sky4.Twisters(Mid, z4, t4, 1200, got3);
            Check(keys.Count == 4 && n3 == 3 && got3[0].Id == 4 && got3[1].Id == 3 && got3[2].Id == 2, $"Sky.Twisters keeps the nearest 3 of 4 within 1200 blocks (got {n3}: [{string.Join(", ", got3.Take(n3).Select(w => w.Id))}])");
        }
        // What it costs to ask.
        int seen = 0; double ns = 1e9; for (int k = 0; k < 8; k++) { const int asks = 30000; var clock = Stopwatch.StartNew(); for (int i = 0; i < asks; i++) seen += its.Twisters(Mid + i % 3000, At(globe, 42) + i % 700, one.Mid + i * 1e-5, 150, spare); ns = Math.Min(ns, clock.Elapsed.TotalMilliseconds * 1e6 / asks); } Check(ns < 700, $"to ask for tornadoes takes {ns:0} ns");
    }
}
