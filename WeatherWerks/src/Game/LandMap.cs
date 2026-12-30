using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>Which pieces of the land map a player's computer would like to have.</summary>
    [ProtoContract] public sealed class LandWish { [ProtoMember(1)] public long[] Keys; }
    /// <summary>A piece of the land map: blocks above the sea and tenths of water for 32 by 32 squares of 128 blocks.</summary>
    [ProtoContract] public sealed class LandPiece { [ProtoMember(1)] public long Key; [ProtoMember(2)] public byte[] Top; [ProtoMember(3)] public byte[] Water; }

    /// <summary>The coarse map of the land that the weather looks at. The server works it out with the world's own map generator, also for land that nobody has seen, and players get the pieces around them.</summary>
    public abstract class LandMap : ILand, IDisposable
    {
        public const int Square = 128, Side = 32, Piece = Square * Side; const string Channel = "weatherwerks-land";
        protected sealed class Part { public short[] Top = new short[Side * Side]; public byte[] Water = new byte[Side * Side]; }
        protected readonly ConcurrentDictionary<long, Part> parts = new();
        protected static long Key(int px, int pz) => ((long)pz << 32) | (uint)px;
        [ThreadStatic] static LandMap lastOf; [ThreadStatic] static long lastKey; [ThreadStatic] static Part last;
        protected abstract Part Missing(long key);
        protected void Drop() { lastOf = null; }

        Part Get(int px, int pz) { long key = Key(px, pz); if (lastOf == this && lastKey == key) return last; if (!parts.TryGetValue(key, out var p) && (p = Missing(key)) == null) return null; lastOf = this; lastKey = key; return last = p; }

        public void At(double x, double z, out double top, out double water)
        {
            double fx = x / Square - .5, fz = z / Square - .5; int cx = (int)Math.Floor(fx), cz = (int)Math.Floor(fz); fx -= cx; fz -= cz; top = water = 0;
            for (int i = 0; i < 4; i++)
            {
                int ax = cx + (i & 1), az = cz + (i >> 1); double k = ((i & 1) == 0 ? 1 - fx : fx) * (i < 2 ? 1 - fz : fz); var p = Get(ax >> 5, az >> 5); if (p == null) { top += 8 * k; continue; }
                int at = (az & 31) * Side + (ax & 31); top += p.Top[at] * k; water += p.Water[at] * .01 * k;
            }
        }
        public virtual void Dispose() { }
        static LandPiece Pack(long key, Part p) { var b = new byte[p.Top.Length * 2]; Buffer.BlockCopy(p.Top, 0, b, 0, b.Length); return new LandPiece { Key = key, Top = b, Water = p.Water }; }

        // ------------------------------------------------------------ server

        public sealed class Server : LandMap
        {
            readonly ICoreServerAPI api; readonly IServerNetworkChannel channel; readonly long listener; readonly object one = new(); readonly HashSet<long> under = new(); readonly int sea, region;
            readonly MapLayerBase landforms, ocean, uplift; readonly int landformPx, oceanPx, upliftPx; readonly NormalizedSimplexNoise bumps; readonly float[][] surfaces; readonly float deep;

            /// <summary>Nothing for flat worlds, and where another mod makes the land its own way.</summary>
            public static Server For(ICoreServerAPI api)
            {
                if (api.WorldManager.SaveGame.WorldType != "standard") return null; var maps = api.ModLoader.GetModSystem<GenMaps>(); var terra = api.ModLoader.GetModSystem<GenTerra>();
                if (maps?.landformsGen == null || maps.oceanGen == null || maps.upheavelGen == null || terra == null || NoiseLandforms.landforms?.LandFormsByIndex == null) { api.Logger.Warning("[weatherwerks] The map generator is not the game's own. The weather takes the land for flat."); return null; }
                return new Server(api, maps, terra);
            }

            Server(ICoreServerAPI api, GenMaps maps, GenTerra terra)
            {
                this.api = api; sea = api.World.SeaLevel; region = api.WorldManager.RegionSize; landforms = Copy(maps.landformsGen); ocean = Copy(maps.oceanGen); uplift = Copy(maps.upheavelGen);
                landformPx = region / maps.noiseSizeLandform; oceanPx = region / maps.noiseSizeOcean; upliftPx = region / maps.noiseSizeUpheavel; bumps = (NormalizedSimplexNoise)AccessTools.Field(typeof(GenTerra), "geoUpheavalNoise").GetValue(terra);
                deep = api.WorldManager.MapSizeY / 256 * .33333f; surfaces = NoiseLandforms.landforms.LandFormsByIndex.Select(l => new[] { .38f, .5f, .62f }.Select(q => (float)Math.Max(1, Array.FindLastIndex(l.TerrainYThresholds, v => v <= q))).ToArray()).ToArray();
                channel = api.Network.GetChannel(Channel).SetMessageHandler<LandWish>(Asked); listener = api.Event.RegisterGameTickListener(Ahead, 2000);
            }
            public override void Dispose() => api.Event.UnregisterGameTickListener(listener);

            static readonly MethodInfo shallow = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            /// <summary>A layer of the map generator keeps its dice in itself. A copy with its own dice can be asked at any time from any thread, and the one that makes the land never notices.</summary>
            static T Copy<T>(T of) where T : NoiseBase
            {
                var c = (T)shallow.Invoke(of, null);
                for (var type = of.GetType(); type != null && type != typeof(object); type = type.BaseType) foreach (var f in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) if (f.GetValue(of) is NoiseBase inner) f.SetValue(c, Copy(inner));
                return c;
            }

            /// <summary>The landform at a place, as the map generator will choose it.</summary>
            public int Landform(int x, int z) { lock (one) return landforms.GenLayer((int)Math.Floor((double)x / landformPx), (int)Math.Floor((double)z / landformPx), 1, 1)[0]; }

            static int[] Layer(MapLayerBase from, int px, int x0, int z0, out int n, int pad = 5) { n = Piece / px + 2 * pad; return from.GenLayer(x0 / px - pad, z0 / px - pad, n, n); }

            Part Make(long key)
            {
                lock (one)
                {
                    if (parts.TryGetValue(key, out var p)) return p; int x0 = (int)(uint)key * Piece, z0 = (int)(key >> 32) * Piece; p = new Part(); var sea1 = Layer(ocean, oceanPx, x0, z0, out int no); var up1 = Layer(uplift, upliftPx, x0, z0, out int nu);
                    for (int j = 0; j < Side; j++) for (int i = 0; i < Side; i++)
                    {
                        double top = 0, water = 0; for (int k = 0; k < 4; k++)
                        {
                            int dx = i * Square + 32 + 64 * (k & 1), dz = j * Square + 32 + 64 * (k >> 1); var s = surfaces[landforms.GenLayer((x0 + dx) / landformPx, (z0 + dz) / landformPx, 1, 1)[0]];
                            double low = sea1[(dz / oceanPx + 5) * no + dx / oceanPx + 5] * deep + up1[(dz / upliftPx + 5) * nu + dx / upliftPx + 5] * Math.Min(0, .5 - .9 * bumps.Noise((x0 + dx) / 400.0, (z0 + dz) / 400.0));
                            foreach (float y in s) { double t = Math.Min(y - low, api.WorldManager.MapSizeY - 20) - sea; top += t; if (t < 0) water++; }
                        }
                        p.Top[j * Side + i] = (short)(top / 12); p.Water[j * Side + i] = (byte)(water / 12 * 100);
                    }
                    parts[key] = p; return p;
                }
            }
            protected override Part Missing(long key) => Make(key);

            /// <summary>The land around every player is looked up before anybody needs it, beside the game and not in it.</summary>
            void Ahead(float dt)
            {
                List<long> need = null; foreach (var p in api.World.AllOnlinePlayers) { var e = p.Entity?.Pos; if (e == null) continue; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { long key = Key((int)Math.Floor((e.X + i * 3400) / Piece), (int)Math.Floor((e.Z + j * 3400) / Piece)); if (!parts.ContainsKey(key) && under.Add(key)) (need ??= new()).Add(key); } }
                if (need != null) Task.Run(() => { foreach (long k in need) Make(k); });
            }

            void Asked(IServerPlayer who, LandWish wish)
            {
                var e = who.Entity?.Pos; if (e == null || wish?.Keys == null) return; var keys = wish.Keys.Take(32).Where(k => Math.Abs(((int)(uint)k + .5) * Piece - e.X) < 20000 && Math.Abs(((int)(k >> 32) + .5) * Piece - e.Z) < 20000).ToArray(); if (keys.Length == 0) return;
                Task.Run(() => { var all = keys.Select(k => Pack(k, Make(k))).ToArray(); api.Event.EnqueueMainThreadTask(() => { if (who.ConnectionState == EnumClientState.Playing || who.ConnectionState == EnumClientState.Connected) foreach (var p in all) channel.SendPacket(p, who); }, "weatherwerks-land"); });
            }
        }

        // ------------------------------------------------------------ client

        public sealed class Client : LandMap
        {
            readonly ICoreClientAPI api; readonly IClientNetworkChannel channel; readonly long listener; readonly ConcurrentDictionary<long, long> wish = new(); readonly Action news;
            public Client(ICoreClientAPI api, Action news) { this.api = api; this.news = news; channel = api.Network.GetChannel(Channel).SetMessageHandler<LandPiece>(Got); listener = api.Event.RegisterGameTickListener(Ask, 250); }
            public override void Dispose() => api.Event.UnregisterGameTickListener(listener);
            protected override Part Missing(long key) { wish.TryAdd(key, 0); return null; }
            void Ask(float dt) { if (!channel.Connected) return; long now = api.ElapsedMilliseconds; var ask = wish.Where(w => w.Value == 0 || now - w.Value > 20000).Select(w => w.Key).Take(32).ToArray(); if (ask.Length == 0) return; foreach (long k in ask) wish[k] = now; channel.SendPacket(new LandWish { Keys = ask }); }
            void Got(LandPiece p) { if (p.Top?.Length != Side * Side * 2 || p.Water?.Length != Side * Side) return; var part = new Part { Water = p.Water }; Buffer.BlockCopy(p.Top, 0, part.Top, 0, p.Top.Length); parts[p.Key] = part; wish.TryRemove(p.Key, out _); news(); }
        }

        public static void Register(ICoreAPI api) => api.Network.RegisterChannel(Channel).RegisterMessageType<LandWish>().RegisterMessageType<LandPiece>();
    }
}
