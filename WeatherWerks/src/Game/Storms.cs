using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WeatherWerks
{
    /// <summary>Lightning strikes where a thundercloud stands, around players, by the game's own bolts. The air says where, dice only say when.</summary>
    public sealed class Storms : IDisposable
    {
        readonly ICoreServerAPI api; readonly Weather weather; readonly long listener;
        /// <summary>Strikes a second within 200 blocks under the strongest storm: three a minute, as the game has in its heavy ones.</summary>
        const double Rate = .05;
        public Storms(ICoreServerAPI api, Weather weather) { this.api = api; this.weather = weather; listener = api.Event.RegisterGameTickListener(Strike, 1000); }
        public void Dispose() => api.Event.UnregisterGameTickListener(listener);

        void Strike(float dt)
        {
            var all = api.World.AllOnlinePlayers; var r = api.World.Rand;
            for (int i = 0; i < all.Length; i++)
            {
                var p = all[i].Entity?.Pos; if (p == null || !Force.Here(p) || r.NextDouble() > Rate * dt) continue;
                // Friends who stand together share their storm.
                bool shared = false; for (int j = 0; j < i && !shared; j++) shared = all[j].Entity?.Pos is { } q && Math.Abs(q.X - p.X) < 200 && Math.Abs(q.Z - p.Z) < 200; if (shared) continue;
                double x = p.X + (r.NextDouble() - .5) * 400, z = p.Z + (r.NextDouble() - .5) * 400; var at = new BlockPos((int)x, weather.Sea, (int)z, 0); if (api.World.BlockAccessor.GetMapChunkAtBlockPos(at) == null || weather.Thunder(x, z) < r.NextDouble()) continue;
                Tallest(ref x, ref z); weather.Game.SpawnLightningFlash(new Vec3d(x, weather.Sea, z));          // the bolt finds the ground by itself
            }
        }

        /// <summary>A bolt on its way down goes to whatever stands higher than it is far away: a mast, a tower, a tree on its own. That is the cone of 45 degrees that a tall thing keeps free around itself.</summary>
        public void Tallest(ref double x, ref double z)
        {
            const int around = 28; var a = api.World.BlockAccessor; int cx = (int)x, cz = (int)z, tx = cx, tz = cz; double best = a.GetRainMapHeightAt(cx, cz) + 1.5;
            for (int i = -around; i <= around; i++) for (int j = -around; j <= around; j++) { int h = a.GetRainMapHeightAt(cx + i, cz + j); if (h <= best) continue; double reach = h - Math.Sqrt(i * i + j * j); if (reach > best) { best = reach; tx = cx + i; tz = cz + j; } }
            if (tx != cx || tz != cz) { x = tx + .5; z = tz + .5; }
        }
    }
}
