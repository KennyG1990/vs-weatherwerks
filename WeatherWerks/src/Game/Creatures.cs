using System;
using System.Diagnostics;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>
    /// Creatures that cool, heat, blow or make fog. Another mod knows them and offers a list. Four times a second that list is asked for, and what is in it goes into every answer about the weather of now.
    /// Whoever asks for a day gets the weather without them: the dragon that sits by the field today was not there last week.
    /// While this runs there is an entry for the other mod to find, and that mod stops making this weather itself. Without a list, or when it fails, the entry goes.
    /// </summary>
    public sealed class Creatures : IDisposable
    {
        public const string Setting = "weatherwerksCreatures";
        /// <summary>The server notes here at its start whether it makes this weather. A player who joins after the setting was changed goes by the note, so that both sides do the same until the next start.</summary>
        public const string Runs = "weatherwerksCreaturesRun";
        /// <summary>Below this it snows, above it rains. The same as in the sky.</summary>
        public const float SnowBelow = 1.5f;
        /// <summary>Theirs, a System.Func&lt;int, double, double, double, double, double[], int&gt;: dimension, x, y, z, how many blocks far, a list to fill in with ten numbers for each, see Nearby. Returns how many are in it.</summary>
        public const string Theirs = "aetherkin.weather.sources";
        /// <summary>Ours, a System.Func&lt;int, double, double, double, long, double[], bool&gt;: dimension, x, y, z, number of a creature to leave out or 0, a list to fill in: degrees, wind to the east, upward and to the south in blocks a second, rain or snow, fog. Returns whether anything gets there. From any thread.</summary>
        public const string Ours = "weatherwerks.creatures";

        readonly ICoreAPI api; readonly long listener; double[] list = new double[256 * Nearby.Numbers]; volatile Nearby near; bool offered, failed;
        /// <summary>Milliseconds that the asking has cost since the start, and how often it was done.</summary>
        public double Spent { get; private set; } public int Asked { get; private set; }

        public Creatures(ICoreAPI api) { this.api = api; var config = api.World.Config; bool server = api.Side == EnumAppSide.Server, on = config.GetBool(server ? Setting : Runs); if (server) config.SetBool(Runs, on); if (on) listener = api.Event.RegisterGameTickListener(Ask, 250); }
        public void Dispose() { if (listener != 0) api.Event.UnregisterGameTickListener(listener); Stop(); }
        void Stop() { near = null; if (offered) api.ObjectCache.Remove(Ours); offered = false; }

        /// <summary>Whether any creature makes weather now, anywhere.</summary>
        public bool Any => near != null;

        void Ask(float dt)
        {
            if (failed) return; if (!api.ObjectCache.TryGetValue(Theirs, out object o) || o is not Func<int, double, double, double, double, double[], int> sources) { Stop(); return; }
            long from = Stopwatch.GetTimestamp();
            try
            {
                // The server wants all of them, a player's computer those it can know of.
                double x = 0, y = 0, z = 0, far = 1e9; if (api is ICoreClientAPI client) { if (client.World.Player?.Entity?.Pos is not { } p) return; x = p.X; y = p.Y; z = p.Z; far = 300; }
                int n = sources(0, x, y, z, far, list);
                // A full list has left out those farthest away, and for the server that is the far end of the world. So there is more room, and the question again.
                while (n * Nearby.Numbers >= list.Length && list.Length < Nearby.Most * Nearby.Numbers) { list = new double[list.Length * 2]; n = sources(0, x, y, z, far, list); }
                near = n > 0 ? new Nearby(list, n) : null; if (!offered) { api.ObjectCache[Ours] = (Func<int, double, double, double, long, double[], bool>)Part; offered = true; }
            }
            catch (Exception e) { failed = true; Stop(); api.Logger.Error("[weatherwerks] The list of creatures that make weather failed. They are left out until the next start."); api.Logger.Error(e); }
            Spent += Stopwatch.GetElapsedTime(from).TotalMilliseconds; Asked++;
        }

        /// <summary>What gets here from the creatures now. False if nothing does.</summary>
        public bool At(double x, double y, double z, long without, out Felt f)
        {
            if (near is not { } n) { f = default; return false; } if (!n.At(x, y, z, without, out f)) return false;
            if (f.Up != 0) f.Up *= Sums.Clamp01((y - api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z)) / 4); return true;          // the ground stops what rises and sinks
        }

        bool Part(int dimension, double x, double y, double z, long without, double[] into)
        {
            Felt f = default; bool any = dimension == 0 && At(x, y, z, without, out f); if (into == null) return any;
            for (int i = 0; i < into.Length; i++) into[i] = i switch { 0 => f.Degrees, 1 => f.East, 2 => f.Up, 3 => f.South, 4 => 1 - (1 - f.Wet) * (1 - f.Snow), 5 => f.Fog, _ => 0 }; return any;
        }

        /// <summary>Warmth, rain and snow, for whoever asks for now: what warms a player, what falls around one, the thermometer, snow that thaws.</summary>
        [HarmonyPatch(typeof(WeatherSystemBase), "Event_OnGetClimate")] internal static class Breath
        {
            static void Postfix(WeatherSystemBase __instance, ref ClimateCondition climate, BlockPos pos, EnumGetClimateMode mode)
            {
                if (mode != EnumGetClimateMode.NowValues || climate == null || pos.dimension != 0 || Weather.Of(__instance.api)?.Creatures is not { } all || !all.At(pos.X + .5, pos.Y + .5, pos.Z + .5, 0, out var f)) return;
                climate.Temperature += (float)f.Degrees; if (climate.Temperature < SnowBelow) f.Wet = 1 - (1 - f.Wet) * (1 - f.Snow); if (f.Wet > 0) climate.Rainfall = (float)(1 - (1 - Sums.Clamp01(climate.Rainfall)) * (1 - f.Wet));
            }
        }
    }
}
