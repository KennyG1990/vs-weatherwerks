using System;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>
    /// The climate of land that is made from now on. The map generator's own layer still decides the temperature and how restless the ground is. The rain comes from the belts, the sea and the ranges.
    /// Land that exists keeps what it has, and next to it the new climate begins softly.
    /// </summary>
    public sealed class NewLand : MapLayerBase
    {
        public const string Mark = "weatherwerks"; public const string Setting = "weatherwerksClimate";
        readonly MapLayerBase own; readonly ICoreServerAPI api; readonly Sky sky; readonly bool seas; readonly float wetter; readonly int px, region;
        NewLand(ICoreServerAPI api, MapLayerBase own, Sky sky, int px) : base(0)
        {
            this.api = api; this.own = own; this.sky = sky; this.px = px; region = api.WorldManager.RegionSize; var c = api.World.Config; wetter = Number(c, "globalPrecipitation", 1); seas = Number(c, "landcover", 1) < .995f;
        }
        static float Number(ITreeAttribute c, string key, float or) => float.TryParse(c.GetString(key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : or;

        /// <summary>Goes in front of the game's layer of climates, unless the world is one of patches or its owner said no.</summary>
        public static void Lay(ICoreServerAPI api, Sky sky)
        {
            var maps = api.ModLoader.GetModSystem<GenMaps>(); if (sky.Land == null || sky.Globe.Patchy || maps?.climateGen == null || !api.World.Config.GetBool(Setting, true)) return;
            maps.climateGen = new NewLand(api, maps.climateGen is NewLand old ? old.own : maps.climateGen, sky, api.WorldManager.RegionSize / maps.noiseSizeClimate); api.Logger.Notification("[weatherwerks] New land gets its climate from belts, winds, seas and ranges.");
        }

        [ThreadStatic] static long existing, made;
        static long Key(int rx, int rz) => ((long)rz << 32 | (uint)rx) + 1;          // never nothing

        public override int[] GenLayer(int x, int z, int sizeX, int sizeZ)
        {
            bool patient = LandMap.Server.Patient; LandMap.Server.Patient = true; try { return Lay(x, z, sizeX, sizeZ); } finally { LandMap.Server.Patient = patient; }
        }

        int[] Lay(int x, int z, int sizeX, int sizeZ)
        {
            var a = own.GenLayer(x, z, sizeX, sizeZ); int rx = (int)Math.Floor((x + sizeX * .5) * px / region), rz = (int)Math.Floor((z + sizeZ * .5) * px / region); made = 0;
            // A world from before 1.22.7 has its regions made again when they grow. They are not new, and nothing in them changes.
            if (existing == Key(rx, rz) || api.WorldManager.GetMapRegion(rx, rz) is { } there && !New(there)) return a;
            Span<bool> old = stackalloc bool[9]; bool any = false; for (int i = 0; i < 9; i++) if (i != 4 && Read.Region(api, rx + i % 3 - 1, rz + i / 3 - 1) is { } n && !New(n)) any = old[i] = true;
            for (int j = 0; j < sizeZ; j++) for (int i = 0; i < sizeX; i++)
            {
                double bx = (x + i + .5) * px, bz = (z + j + .5) * px; ref int c = ref a[j * sizeX + i]; double was = (c >> 8 & 255) / 255.0, real = Math.Min(1, sky.Climate(bx, bz, Math.Min(1, was / wetter), seas) * wetter);
                if (any)
                {
                    double near = 1e9; for (int k = 0; k < 9; k++) if (old[k]) { double x0 = (rx + k % 3 - 1) * (double)region, z0 = (rz + k / 3 - 1) * (double)region, dx = Math.Max(0, Math.Max(x0 - bx, bx - x0 - region)), dz = Math.Max(0, Math.Max(z0 - bz, bz - z0 - region)); near = Math.Min(near, Math.Sqrt(dx * dx + dz * dz)); }
                    real = Sums.Mix(was, real, Sums.Step(near, 32, region - 32));
                }
                c = c & ~0xff00 | (int)(real * 255) << 8;
            }
            made = Key(rx, rz); return a;
        }

        static bool New(IMapRegion r) => r.GetModdata(Mark) != null;
        /// <summary>Written into the region, so that later its neighbours know it for new land.</summary>
        public static void Marked(IMapRegion r, int rx, int rz, ITreeAttribute _) { if (made == Key(rx, rz)) r.SetModdata(Mark, new byte[] { 1 }); }

        /// <summary>The game reads a region from the disk just before it makes it again. Nothing read means that the land is new.</summary>
        [HarmonyPatch] internal static class Read
        {
            static MethodBase TargetMethod() => AccessTools.Method(AccessTools.TypeByName("Vintagestory.Server.ServerSystemSupplyChunks"), "TryLoadMapRegion");
            static object supply; static MethodInfo load;
            static void Postfix(object __instance, MethodInfo __originalMethod, object __result, int regionX, int regionZ) { supply = __instance; load = __originalMethod; existing = __result == null ? 0 : Key(regionX, regionZ); }
            public static void Forget() { supply = null; }

            /// <summary>A region that is there already, in memory or still on the disk. One that cannot be read stays as it is.</summary>
            public static IMapRegion Region(ICoreServerAPI api, int rx, int rz)
            {
                if (rx < 0 || rz < 0 || rx >= api.WorldManager.MapSizeX / api.WorldManager.RegionSize || rz >= api.WorldManager.MapSizeZ / api.WorldManager.RegionSize) return null;
                if (api.WorldManager.GetMapRegion(rx, rz) is { } there) return there; if (supply == null) return null; long was = existing;
                try { return (IMapRegion)load.Invoke(supply, new object[] { rx, rz }); } catch (TargetInvocationException) { return null; } finally { existing = was; }
            }
        }
    }
}
