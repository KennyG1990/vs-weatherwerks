using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WeatherWerks
{
    public sealed class WeatherWerksMod : ModSystem
    {
        ICoreAPI api; SkyView view; Funnel funnel; Halo halo; bool hooked;
        /// <summary>After the game's own weather and temperature have started.</summary>
        public override double ExecuteOrder() => 1.5;

        public override void Start(ICoreAPI api) { this.api = api; LandMap.Register(api); api.RegisterBlockClass("WeatherWerksInstrument", typeof(BlockInstrument)); api.RegisterBlockEntityClass("WeatherWerksInstrument", typeof(Instrument)); Hooks.In(api.Side == EnumAppSide.Client); Flying.In(api); hooked = true; }

        // The size of the world and its latitude are known once the map generator is set up. That is before the first land is made, and again when somebody has the generator set up anew.
        public override void StartServerSide(ICoreServerAPI api)
        {
            void Set() { Force.Settle(api.World.Config, api.WorldManager.SaveGame.IsNew); Weather.Server?.Dispose(); Weather.Server = Calm(new Weather(api, api.ModLoader.GetModSystem<WeatherSystemServer>())); NewLand.Lay(api, Weather.Server.Sky); }
            foreach (string kind in new[] { "standard", "superflat" }) { api.Event.InitWorldGenerator(Set, kind); api.Event.MapRegionGeneration(NewLand.Marked, kind); }
            api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () => { if (Weather.Server == null) Set(); });
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            api.Event.LevelFinalize += () => { Weather.Client = Calm(new Weather(api, api.ModLoader.GetModSystem<WeatherSystemClient>())); view = new SkyView(api, Weather.Client); funnel = new Funnel(api, Weather.Client); halo = new Halo(api); };
            api.Event.LeaveWorld += () => { halo?.Dispose(); halo = null; funnel?.Dispose(); funnel = null; view?.Dispose(); view = null; Weather.Client?.Dispose(); Weather.Client = null; Instrument.Forget(api); };
        }

        /// <summary>The game makes the whole world warmer or colder at once by two waves of noise. Here the air does that, place by place.</summary>
        static Weather Calm(Weather w)
        {
            var t = w.Api.ModLoader.GetModSystem<ModTemperature>(); if (t != null) t.YearlyTemperatureNoise = t.DailyTemperatureNoise = new Vintagestory.API.MathTools.SimplexNoise(System.Array.Empty<double>(), System.Array.Empty<double>(), 0);
            return w;
        }

        public override void Dispose()
        {
            if (api?.Side == EnumAppSide.Client) { halo?.Dispose(); halo = null; funnel?.Dispose(); funnel = null; view?.Dispose(); view = null; Weather.Client?.Dispose(); Weather.Client = null; } else if (Weather.Server?.Api == api) { Weather.Server.Dispose(); Weather.Server = null; NewLand.Read.Forget(); }
            if (hooked) { Hooks.Out(); Flying.Out(); } hooked = false;
        }
    }
}
