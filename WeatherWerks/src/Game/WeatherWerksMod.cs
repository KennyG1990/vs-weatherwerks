using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WeatherWerks
{
    public sealed class WeatherWerksMod : ModSystem
    {
        ICoreAPI api; SkyView view; bool hooked;
        /// <summary>After the game's own weather and temperature have started.</summary>
        public override double ExecuteOrder() => 1.5;

        public override void Start(ICoreAPI api) { this.api = api; LandMap.Register(api); Hooks.In(api.Side == EnumAppSide.Client); hooked = true; }

        // The calendar, the size of the world and its latitude are known once the map generator is set up, before the first land is made.
        public override void StartServerSide(ICoreServerAPI api) => api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => Weather.Server = Calm(new Weather(api, api.ModLoader.GetModSystem<WeatherSystemServer>())));

        public override void StartClientSide(ICoreClientAPI api)
        {
            api.Event.LevelFinalize += () => { Weather.Client = Calm(new Weather(api, api.ModLoader.GetModSystem<WeatherSystemClient>())); view = new SkyView(api, Weather.Client); };
            api.Event.LeaveWorld += () => { view?.Dispose(); view = null; Weather.Client?.Dispose(); Weather.Client = null; };
        }

        /// <summary>The game makes the whole world warmer or colder at once by two waves of noise. Here the air does that, place by place.</summary>
        static Weather Calm(Weather w)
        {
            var t = w.Api.ModLoader.GetModSystem<ModTemperature>(); if (t != null) t.YearlyTemperatureNoise = t.DailyTemperatureNoise = new Vintagestory.API.MathTools.SimplexNoise(System.Array.Empty<double>(), System.Array.Empty<double>(), 0);
            return w;
        }

        public override void Dispose()
        {
            if (api?.Side == EnumAppSide.Client) { view?.Dispose(); view = null; Weather.Client?.Dispose(); Weather.Client = null; } else if (Weather.Server?.Api == api) { Weather.Server.Dispose(); Weather.Server = null; }
            if (hooked) Hooks.Out(); hooked = false;
        }
    }
}
