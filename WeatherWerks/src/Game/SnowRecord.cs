using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WeatherWerks
{
    /// <summary>
    /// The game writes down for every region how much snow fell or melted in each hour, and lays the snow from that, also on land that comes back after a month. That record is all that is left to do for the regions:
    /// the game rolls no patterns and no storms for them any more. The game's own thread only looks which regions are behind. The sums are done beside it.
    /// </summary>
    sealed class SnowRecord : IDisposable
    {
        readonly ICoreServerAPI api; readonly WeatherSystemServer game; readonly Queue<long> round = new(); Task work = Task.CompletedTask; volatile bool gone; long ticks;
        public const string Setting = "weatherwerksSnow";
        /// <summary>
        /// The heights of snow that may fall, each an eighth of a block. The game has blocks for seven and lays three, however long it snows. With deep snow it lays all seven.
        /// Not a full block: up to seven one sinks in, a full one is higher than a player can step. A list that somebody else has changed stays.
        /// Off until it is chosen: beside bare ground five layers and more have an edge of a quarter block, and what slides fast is stopped by it.
        /// </summary>
        public static AssetLocation[] Heights(IWorldAccessor world, AssetLocation[] own)
        {
            var all = Enumerable.Range(1, 7).Select(i => new AssetLocation("snowlayer-" + i)).ToArray(); return world.Config.GetString(Setting, "thin") != "deep" || own == null || !own.SequenceEqual(all.Take(3)) ? own : all;
        }

        /// <summary>So many regions in one look, five looks a second.</summary>
        const int AtOnce = 48;
        public double Beside => System.Threading.Interlocked.Read(ref ticks) * 1000.0 / Stopwatch.Frequency;
        public SnowRecord(ICoreServerAPI api, WeatherSystemServer game) { this.api = api; this.game = game; }
        public void Dispose() { gone = true; Rest(); }
        void Rest() { try { work.Wait(5000); } catch (AggregateException) { } }

        public void Tick()
        {
            if (!work.IsCompleted || gone) return; if (round.Count == 0) foreach (long key in api.WorldManager.AllLoadedMapRegions.Keys.ToArray()) round.Enqueue(key);
            double now = api.World.Calendar.TotalHours, year = api.World.Calendar.DaysPerYear * (double)api.World.Calendar.HoursPerDay; List<WeatherSimulationRegion> behind = null;
            for (int i = 0; i < AtOnce && round.Count > 0; i++)
            {
                long key = round.Dequeue(); if (api.WorldManager.GetMapRegion(key) is not { } map || game.getOrCreateWeatherSimForRegion(key, map) is not { } region || now - region.LastUpdateTotalHours < 1) continue;
                // The record goes back a year, no further.
                if (now - region.LastUpdateTotalHours > year) region.LastUpdateTotalHours = now - year; (behind ??= new()).Add(region);
            }
            if (behind != null) work = Task.Run(() => Write(behind, now));
        }

        void Write(List<WeatherSimulationRegion> behind, double now)
        {
            long from = Stopwatch.GetTimestamp();
            try { foreach (var r in behind) for (int owed; !gone && (owed = (int)(now - r.LastUpdateTotalHours)) > 0;) { double was = r.LastUpdateTotalHours; r.UpdateSnowAccumulation(Math.Min(owed, 24)); if (r.LastUpdateTotalHours == was) break; } }          // no progress: the region has gone
            catch (Exception e) { if (!gone) { api.Logger.Error("[weatherwerks] The record of the snow was not written."); api.Logger.Error(e); } }
            System.Threading.Interlocked.Add(ref ticks, Stopwatch.GetTimestamp() - from);
        }

        /// <summary>Until every region that is loaded now is up to date.</summary>
        public void Settle() { Rest(); round.Clear(); do { Tick(); Rest(); } while (round.Count > 0 && !gone); }
    }
}
