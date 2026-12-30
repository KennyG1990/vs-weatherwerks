using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WeatherWerks
{
    /// <summary>
    /// The game writes down for every region how much snow fell or melted in each hour, and lays the snow from that, also on land that comes back after a month. That record is all that is left to do for the regions:
    /// the game rolls no patterns and no storms for them any more. A few regions at a time, and never longer than a moment.
    /// </summary>
    sealed class SnowRecord
    {
        readonly ICoreServerAPI api; readonly WeatherSystemServer game; readonly Queue<long> round = new(); readonly Stopwatch watch = new();
        /// <summary>Longest stay in one go, in milliseconds. The game calls five times a second.</summary>
        const double Longest = 1; const int AtOnce = 24;
        public SnowRecord(ICoreServerAPI api, WeatherSystemServer game) { this.api = api; this.game = game; }

        public void Tick()
        {
            if (round.Count == 0) foreach (long key in api.WorldManager.AllLoadedMapRegions.Keys.ToArray()) round.Enqueue(key);
            double now = api.World.Calendar.TotalHours; watch.Restart();
            for (int i = 0; i < AtOnce && round.Count > 0; i++)
            {
                long key = round.Peek(); var map = api.WorldManager.GetMapRegion(key); var region = map == null ? null : game.getOrCreateWeatherSimForRegion(key, map);
                // Somebody who comes home after twenty days finds twenty days of snow. The game goes no further back either.
                if (region != null) { if (now - region.LastUpdateTotalHours > 480) region.LastUpdateTotalHours = now - 480; for (int owed; (owed = (int)(now - region.LastUpdateTotalHours)) > 0;) { double was = region.LastUpdateTotalHours; region.UpdateSnowAccumulation(Math.Min(owed, 12)); if (region.LastUpdateTotalHours == was) break; if (watch.Elapsed.TotalMilliseconds > Longest) return; } }
                round.Dequeue();
            }
        }
    }
}
