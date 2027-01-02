using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>What a tornado does on the server: it throws creatures and loose things about and tears up what is not fast. While none is near a player this only looks once in five seconds.</summary>
    public sealed class Tornado : IDisposable
    {
        const int Most = 3, Looks = 6;
        readonly ICoreServerAPI api; readonly Weather weather; readonly long listener; readonly Twister[] found = new Twister[4]; readonly List<Twister> near = new(); readonly Random dice = new(); readonly BlockPos at = new(0); float[] loose; bool[] house; int wait;
        public int Took { get; private set; } public double Spent { get; private set; }

        public Tornado(ICoreServerAPI api, Weather weather) { this.api = api; this.weather = weather; listener = api.Event.RegisterGameTickListener(Tick, 100); api.Event.PlayerNowPlaying += Tell; }
        /// <summary>Who joins later must know which have stood still, or he sees them somewhere else.</summary>
        void Tell(IServerPlayer p) { foreach (var (id, s) in sites) if (s.Held > 0) api.Network.GetChannel(LandMap.Channel).SendPacket(Said(id, s), p); }
        public void Dispose() { api.Event.UnregisterGameTickListener(listener); api.Event.PlayerNowPlaying -= Tell; }

        void Tick(float dt)
        {
            // What holds how fast is looked up once, right after the start and not when the first one comes.
            if (loose == null) Weigh();
            if (--wait <= 0) { wait = 50; near.Clear(); if (Force.Allowed(api) > 1) foreach (var p in api.World.AllOnlinePlayers) if (p.Entity?.Pos is { } e && Force.Here(e)) { int n = weather.Sky.Twisters(e.X, e.Z, weather.Now, Twister.Furthest + 110, found); for (int i = 0; i < n && near.Count < Most; i++) if (!near.Contains(found[i])) near.Add(found[i]); } Leave(); }
            if (near.Count == 0) return; long t = System.Diagnostics.Stopwatch.GetTimestamp();
            foreach (var w in near) { Throw(w, Math.Min(dt, .25f)); Tear(w, weather.Now); Stand(w, weather.Now); } Spent += System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }

        /// <summary>Where nobody is near any more nothing is torn, so it does not stand there either. Who sees it from afar must hear that.</summary>
        void Leave() { foreach (var (id, s) in sites) if (s.Still && !near.Exists(w => w.Id == id)) { s.Still = false; Tell(id, s); } }
        void Tell(long id, Site s) => api.Network.GetChannel(LandMap.Channel).BroadcastPacket(Said(id, s));
        static Stands Said(long id, Site s) => new() { Id = id, Held = s.Held, Still = s.Still, X = s.AsideX, Z = s.AsideZ };

        /// <summary>Animals and things that lie about, but not a trader or what is his. Players are moved on their own computer. Whoever sits on a mount in it is thrown off first.</summary>
        public void Throw(Twister w, float dt)
        {
            double now = weather.Now; if (w.Power(now) <= 0) return; w.Where(now, out double x, out double z); int y = api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z); if (y <= 0) return;
            foreach (var e in api.World.GetEntitiesAround(new Vec3d(x, y + 18, z), (float)(3 * w.Core), 22, e => e is EntityItem or EntityAgent && Force.Here(e.Pos)))
            {
                if (e is EntityPlayer me) { if (me.MountedOn == null || me.Player?.WorldData.CurrentGameMode != EnumGameMode.Survival) continue; double ex = 0, ez = 0, up = 0; w.AddTo(e.Pos.X, e.Pos.Z, now, 1, ref ex, ref ez, ref up); if (ex * ex + ez * ez + up * up > 45 * 45 && !Covered(api.World.BlockAccessor, e.Pos)) me.TryUnmount(); continue; }
                if (!weather.Force.Kept(at.Set((int)e.Pos.X, (int)e.Pos.Y, (int)e.Pos.Z))) Pull(api, weather, w, e, now, dt);
            }
        }

        /// <summary>One body in the wind of the tornado. 70 metres a second carry it along with 12 blocks a second. What is under a roof or in a hole is left alone.</summary>
        public static bool Pull(ICoreAPI api, Weather weather, Twister w, Entity e, double now, float dt)
        {
            var p = e.Pos; int roof = Roof(api.World.BlockAccessor, (int)p.X, (int)p.Y, (int)p.Z); if (roof > p.Y + 1.2) return false; double x = 0, z = 0, up = 0; w.AddTo(p.X, p.Z, now, p.Y - roof, ref x, ref z, ref up); double v = Math.Sqrt(x * x + z * z + up * up); if (v < 18) return false;
            double k = Math.Min(1, dt * 5 * Math.Min(1.5, v * v / 2000)), to = 12.0 / 70 / 60; p.Motion.X += (x * to - p.Motion.X) * k; p.Motion.Z += (z * to - p.Motion.Z) * k; p.Motion.Y += Math.Max(0, up * to * 1.3 - p.Motion.Y) * k + Vintagestory.API.Config.GlobalConstants.GravityPerSecond * dt * Math.Min(1, up / 22); return true;
        }

        /// <summary>The height of what keeps the wind off a place: the top of the ground, of a roof or of the water. Leaves are none.</summary>
        /// <summary>Under a roof, in a cellar or under water: there it takes nobody, awake or asleep.</summary>
        public static bool Covered(IBlockAccessor a, EntityPos p) => Roof(a, (int)p.X, (int)p.Y, (int)p.Z) > p.Y + 1.2;
        static int Roof(IBlockAccessor a, int x, int y, int z)
        {
            int top = a.GetRainMapHeightAt(x, z); if (top <= y + 1) return top; var at = new BlockPos(x, top, z, 0);
            for (; at.Y > y + 1; at.Y--) { var b = a.GetBlock(at); if (b.Id != 0 && b.BlockMaterial != EnumBlockMaterial.Leaves && b.BlockMaterial != EnumBlockMaterial.Plant && (b.CollisionBoxes?.Length > 0 || b.IsLiquid())) return at.Y; } return Math.Min(top, y + 1);
        }

        /// <summary>Metres a second that it takes to tear a block loose. Nothing for what stays.</summary>
        public static float Loose(Block b, int all)
        {
            if (b?.Code == null || b.Id == 0 || all < 2) return 0; float storm = Force.Holds(b, all); if (storm > 0) return storm;
            if (b.BlockMaterial == EnumBlockMaterial.Leaves) return 40;
            // Leaves are leaves in every mod. What else another mod calls a plant may be something that somebody grows.
            if (b.BlockMaterial == EnumBlockMaterial.Plant && b.Replaceable > 500 && b.Code.Domain == "game") return 28; return 0;
        }

        /// <summary>Metres a second that it takes to tear a piece out of a house, if storms may take everything. Nothing for what is no part of a house.</summary>
        public static float House(Block b)
        {
            if (b?.Code == null || b.Id == 0 || b.Code.Domain != "game") return 0; string p = b.Code.Path; bool door = p.StartsWith("door-") || p.StartsWith("trapdoor"); if (door) return 56; if (b.EntityClass != null && b is not Vintagestory.GameContent.BlockChisel) return 0; // What a player has chiselled. The ruins of the world are something else and stay.
            if (b.EntityClass != null) return 72; if (p.StartsWith("slantedroofing") || p.StartsWith("mudbrick") || p.StartsWith("cob") && !p.StartsWith("cobble") || p.StartsWith("daub") || p.StartsWith("wattle")) return 56; if (p.StartsWith("plank") || p.StartsWith("plaster")) return 60;
            if (p.StartsWith("log-placed") || p.StartsWith("debarkedlog")) return 68; if (p.StartsWith("cobblestone") || p.StartsWith("drystone")) return 70; return p.StartsWith("stonebrick") || p.StartsWith("claybrick") || p.StartsWith("rockpolished") || p.StartsWith("ashlar") ? 76 : 0;
        }

        /// <summary>One that has a house under it which it can take.</summary>
        sealed class Site { public double Last, Held, Told, AsideX, AsideZ, MidX, MidZ; public int X, Z; public float Found; public bool Still; }
        readonly Dictionary<long, Site> sites = new(); const double Second = 1 / 2880.0;

        /// <summary>While there is something left of the house it stays there, and it goes right on top of it. Not for ever: a castle does not hold it.</summary>
        public void Stand(Twister w, double now)
        {
            if (sites.Count > 40) foreach (var old in sites.Where(p => now - p.Value.Last > .2).Select(p => p.Key).ToArray()) sites.Remove(old); if (!sites.TryGetValue(w.Id, out var s)) sites[w.Id] = s = new Site { Last = now, Held = w.Held, AsideX = w.AsideX, AsideZ = w.AsideZ }; double since = Math.Clamp(now - s.Last, 0, Second); s.Last = now; s.Found *= .985f;
            bool still = s.Found > .35f && w.Power(now) > .5 && s.Held < Twister.Longest; 
            if (still)
            {
                w.Where(now, out double x, out double z); double dx = s.MidX - x, dz = s.MidZ - z, far = Math.Sqrt(dx * dx + dz * dz), step = far < .01 ? 0 : Math.Min(1, 1.5 * since / Second / far); s.AsideX = Math.Clamp(s.AsideX + dx * step, -Twister.Aside, Twister.Aside); s.AsideZ = Math.Clamp(s.AsideZ + dz * step, -Twister.Aside, Twister.Aside);
                weather.Sky.Hold(w, s.Held = Math.Min(Twister.Longest, s.Held + since), s.AsideX, s.AsideZ);
            }
            if (still == s.Still && (!still || now - s.Told < .5 * Second)) return;
            s.Still = still; s.Told = now; Tell(w.Id, s);
        }

        /// <summary>For trials: the setting has changed.</summary>
        public void Anew() { loose = null; sites.Clear(); }
        void Weigh() { int all = Force.Allowed(api); loose = new float[api.World.Blocks.Count]; house = new bool[loose.Length]; for (int i = 0; i < loose.Length; i++) { var b = api.World.Blocks[i]; loose[i] = Loose(b, all); if (all > 2 && House(b) is > 0 and var h) { house[i] = true; if (loose[i] == 0) loose[i] = h; } } }

        int beat;
        /// <summary>A few looks at what stands on top within the strong wind, and one block torn, ten times a second. Of a house it takes two at a time.</summary>
        public void Tear(Twister w, double now)
        {
            w.Where(now, out double x, out double z); if (loose == null) Weigh(); double full = w.Top * w.Power(now); if (full < 28) return; sites.TryGetValue(w.Id, out var s);
            // Where it has found a house it works on that. Every fourth time it takes from the trees and plants around.
            if (s != null && s.Found > .05f && (++beat & 3) != 0) { int took = 0; for (int i = 0; i < 16 && took < 2; i++) { bool last = (i & 1) == 1; double wide = last ? 5 : 9; if (Take(w, now, x, z, full, (last ? s.X + .5 : s.MidX) + (dice.NextDouble() * 2 - 1) * wide, (last ? s.Z + .5 : s.MidZ) + (dice.NextDouble() * 2 - 1) * wide, true)) took++; } if (took > 0) return; }
            // A wide one is over more land, so it looks at more of it.
            for (int i = 0, looks = (int)(Looks * Math.Clamp(w.Core / 8, 1, 2)); i < looks; i++) { double r = 2.4 * w.Core * Math.Sqrt(dice.NextDouble()), turn = dice.NextDouble() * Math.PI * 2; if (Take(w, now, x, z, full, x + r * Math.Cos(turn), z + r * Math.Sin(turn), false)) return; }
        }

        /// <summary>Resolves a multiblock placeholder (such as the upper half of a door or gate) to its control block, refusing if the placeholder itself is protected.</summary>
        public static Block ResolveBlock(IBlockAccessor a, BlockPos at, Force force = null)
        {
            var b = a.GetBlock(at);
            if (b is Vintagestory.GameContent.BlockMultiblock mb)
            {
                if (force != null && force.Kept(at)) return null;
                if (mb.GetControlBlockPos(at) is not { } ctrl) return null;
                at.Set(ctrl);
                b = a.GetBlock(at);
            }
            return b;
        }

        bool Take(Twister w, double now, double x, double z, double full, double bx, double bz, bool only)
        {
            var a = api.World.BlockAccessor; int y = a.GetRainMapHeightAt((int)bx, (int)bz); if (y <= 0) return false; float hold = 0; Block b = null; int px = (int)bx, pz = (int)bz;
            for (int up1 = 1; up1 >= 0 && hold == 0; up1--) { b = ResolveBlock(a, at.Set(px, y + up1, pz), weather.Force); hold = b != null && b.Id < loose.Length ? loose[b.Id] : 0; }
            if (hold == 0 || full * 1.1 < hold || only && !house[b.Id]) return false;
            // It never stands quite still, so all of a house within its core gets the strongest wind at some time.
            double e = 0, so = 0, up = 0, v = full; if (!house[b.Id] || (bx - x) * (bx - x) + (bz - z) * (bz - z) > w.Core * w.Core) { w.AddTo(bx, bz, now, 1, ref e, ref so, ref up); v = Math.Sqrt(e * e + so * so + up * up); } if (v < hold || weather.Force.Kept(at)) return false;
            // A block that cannot bear to be broken by nobody stays from then on. The server goes on.
            try { a.BreakBlock(at, null, b.BlockMaterial is EnumBlockMaterial.Leaves or EnumBlockMaterial.Plant ? .08f : .5f); } catch (Exception wrong) { loose[b.Id] = 0; api.Logger.Warning("[weatherwerks] a tornado leaves {0} alone from now on: {1}", b.Code, wrong.Message); return false; }
            Took++; if (!house[b.Id] || !sites.TryGetValue(w.Id, out var s)) return true; if (s.Found < .05f) { s.MidX = bx; s.MidZ = bz; } else { s.MidX += (bx - s.MidX) * .04; s.MidZ += (bz - s.MidZ) * .04; } s.Found = 1; s.X = at.X; s.Z = at.Z; return true;
        }
    }
}
