using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WeatherWerks
{
    /// <summary>Lightning strikes where a thundercloud stands, around players, by the game's own bolts. The air says where, dice only say when.</summary>
    sealed class Storms : IDisposable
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
                var p = all[i].Entity?.Pos; if (p == null || r.NextDouble() > Rate * dt) continue;
                // Friends who stand together share their storm.
                bool shared = false; for (int j = 0; j < i && !shared; j++) shared = all[j].Entity?.Pos is { } q && Math.Abs(q.X - p.X) < 200 && Math.Abs(q.Z - p.Z) < 200; if (shared) continue;
                double x = p.X + (r.NextDouble() - .5) * 400, z = p.Z + (r.NextDouble() - .5) * 400; var at = new BlockPos((int)x, weather.Sea, (int)z, 0); if (api.World.BlockAccessor.GetMapChunkAtBlockPos(at) == null || weather.Thunder(x, z) < r.NextDouble()) continue;
                weather.Game.SpawnLightningFlash(new Vec3d(x, weather.Sea, z));          // the bolt finds the ground by itself
            }
        }
    }
}
