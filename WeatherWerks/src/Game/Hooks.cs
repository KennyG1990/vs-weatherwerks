using System;
using System.Collections.Generic;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;
using Vintagestory.ServerMods;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>The places where the game makes its own weather. Each asks the air model instead. Where there is none, the game's own code runs.</summary>
    static class Hooks
    {
        const string Id = "weatherwerks"; static Harmony harmony; static int users; static bool client;

        /// <summary>Server and client may live in one process. The first one puts the hooks in, the last one takes them out.</summary>
        public static void In(bool clientSide)
        {
            // Server and client of one player start and stop on threads of their own.
            lock (Id) {
            harmony ??= new Harmony(Id); void Put(params Type[] all) { foreach (var t in all) harmony.CreateClassProcessor(t).Patch(); }
            if (users++ == 0) Put(typeof(Wind), typeof(Strength), typeof(Rain), typeof(Hail), typeof(Warmth), typeof(Regions), typeof(Deeper), typeof(Creatures.Breath), typeof(Mill), typeof(Torn), typeof(Force.Push), typeof(Force.Often), typeof(Force.Chill), typeof(OneAtATime), typeof(NewLand.Read));
            if (clientSide && !client) { client = true; Put(typeof(SwayAll), typeof(Around), typeof(PaintClassic), typeof(PaintFluffy), typeof(DriftClassic), typeof(DriftFluffy), typeof(Lean), typeof(LeanTo), typeof(Streaks), typeof(Drops), typeof(Snow)); }
            }
        }
        public static void Out() { lock (Id) { if (--users > 0) return; users = 0; harmony?.UnpatchAll(Id); harmony = null; client = false; } }

        /// <summary>Everyone who asks the world for the wind. Changes that the game makes afterwards, in the places of its story, still come on top.</summary>
        [HarmonyPatch(typeof(WeatherSystemBase), "Event_OnGetWindSpeed")] static class Wind
        {
            static bool Prefix(WeatherSystemBase __instance, Vec3d pos, ref Vec3d windSpeed)
            {
                var w = Weather.Of(__instance.api); if (w == null) return true;
                w.Wind(pos.X, pos.Y, pos.Z, out double e, out double s); windSpeed.X = e; windSpeed.Y = w.Up(pos.X, pos.Y, pos.Z); windSpeed.Z = s; return false;
            }
        }

        /// <summary>Some ask the weather itself, and only for strength.</summary>
        [HarmonyPatch(typeof(WeatherDataReader), nameof(WeatherDataReader.GetWindSpeed))] static class Strength
        {
            static readonly AccessTools.FieldRef<WeatherDataReaderBase, ICoreAPI> api = AccessTools.FieldRefAccess<WeatherDataReaderBase, ICoreAPI>("api");
            static bool Prefix(WeatherDataReader __instance, Vec3d pos, ref double __result) { var w = Weather.Of(api(__instance)); if (w == null) return true; __result = w.Strength(pos.X, pos.Y, pos.Z); return false; }
        }

        /// <summary>All rain and snow of the game goes through here: a half and more is rain, less is cloud. A rain that somebody ordered by command stays.</summary>
        [HarmonyPatch(typeof(WeatherSystemBase), nameof(WeatherSystemBase.GetRainCloudness))] static class Rain
        {
            static bool Prefix(WeatherSystemBase __instance, ClimateCondition conds, double posX, double posZ, double totalDays, ref float __result)
            {
                var w = Weather.Of(__instance.api); if (w == null || __instance.OverridePrecipitation.HasValue) return true;
                ref readonly var c = ref w.Cover(posX, posZ, totalDays, conds?.Rainfall ?? .5); __result = (float)(c.Rain > 0 ? .5 + c.Rain : .49 * Math.Max(c.Deck, c.Tower)); return false;
            }
        }

        /// <summary>The game has hail, with its look, its sound and what it does to whoever stands in it. It falls where the air says.</summary>
        [HarmonyPatch(typeof(WeatherDataReader), nameof(WeatherDataReader.GetPrecType))] static class Hail
        {
            static readonly AccessTools.FieldRef<WeatherDataReaderBase, ICoreAPI> api = AccessTools.FieldRefAccess<WeatherDataReaderBase, ICoreAPI>("api");
            static bool Prefix(WeatherDataReader __instance, Vec3d pos, ref EnumPrecipitationType __result) { var w = Weather.Of(api(__instance)); if (w == null) return true; __result = w.Hail(pos.X, pos.Z) > .3 ? EnumPrecipitationType.Hail : EnumPrecipitationType.Auto; return false; }
        }

        /// <summary>Air from elsewhere brings its warmth or cold along.</summary>
        [HarmonyPatch(typeof(ModTemperature), "Event_OnGetClimate")] static class Warmth
        {
            static readonly AccessTools.FieldRef<ModTemperature, ICoreAPI> api = AccessTools.FieldRefAccess<ModTemperature, ICoreAPI>("api");
            static void Prefix(ref ClimateCondition climate, out float __state) => __state = climate?.Rainfall ?? 0;
            static void Postfix(ModTemperature __instance, ref ClimateCondition climate, BlockPos pos, EnumGetClimateMode mode, double totalDays, float __state)
            {
                if (mode == EnumGetClimateMode.WorldGenValues || climate == null) return; var w = Weather.Of(api(__instance)); if (w == null) return;
                double shade = w.Cover(pos.X, pos.Z, totalDays, __state).Shade; var g = w.Ground(pos.X, pos.Z, totalDays);
                climate.Temperature += (float)(w.Mass(pos.X, pos.Z, totalDays).Warmth.V + Sky.Foehn(g) - (Globe.Warmth(totalDays % 1 * 24) - .5) * (Sky.Swing(__state, 0) - Sky.Swing(__state, shade) * (1 - .6 * g.Water)));
            }
        }

        /// <summary>Five times a second the game goes through every region that is loaded and rolls its weather. Only the record of the snow is left of that.</summary>
        [HarmonyPatch(typeof(WeatherSystemServer), "OnServerGameTick")] static class Regions { static bool Prefix() { if (Weather.Server?.Snow == null) return true; Weather.Server.Snow.Tick(); return false; } }

        /// <summary>Before the game looks up the heights of snow that it lays, it gets the four that are missing.</summary>
        [HarmonyPatch(typeof(WeatherSystemConfig), "Init")] static class Deeper { static void Prefix(WeatherSystemConfig __instance, IWorldAccessor world) { if (world.Side == EnumAppSide.Server) __instance.SnowLayerBlockCodes = SnowRecord.Heights(world, __instance.SnowLayerBlockCodes); } }

        /// <summary>The map generator writes its odds for the landforms into a list that all of its layers share. The coarse map asks the same question from another thread, so they take turns.</summary>
        [HarmonyPatch(typeof(NoiseLandforms), nameof(NoiseLandforms.GetParentLandformIndexAt))] static class OneAtATime
        { static readonly object turn = new(); static void Prefix(out bool __state) { __state = false; System.Threading.Monitor.Enter(turn, ref __state); } static void Finalizer(bool __state) { if (__state) System.Threading.Monitor.Exit(turn); } }

        /// <summary>The sails of a mill stand fast. They take the wind that comes along their axle, from the front or from behind. A mill aboard a ship is Atlas Core's, which looks after this one.</summary>
        [HarmonyPatch(typeof(BEBehaviorWindmillRotor), "CheckWindSpeed"), HarmonyPriority(Priority.First)] static class Mill
        {
            static readonly AccessTools.FieldRef<BEBehaviorWindmillRotor, double> wind = AccessTools.FieldRefAccess<BEBehaviorWindmillRotor, double>("windSpeed"); static readonly AccessTools.FieldRef<BEBehaviorMPRotor, BlockFacing> front = AccessTools.FieldRefAccess<BEBehaviorMPRotor, BlockFacing>("ownFacing");
            static void Postfix(BEBehaviorWindmillRotor __instance)
            {
                if (Weather.Of(__instance.Api) == null || wind(__instance) <= 0 || front(__instance) is not { } f) return; var p = __instance.Blockentity.Pos; var w = __instance.Api.World.BlockAccessor.GetWindSpeedAt(new Vec3d(p.X + .5, p.InternalY + .5, p.Z + .5));
                wind(__instance) = Math.Abs(w.X * f.Normali.X + w.Z * f.Normali.Z);
            }
        }
        /// <summary>Last of all, when the wind on the sails is settled, also for a mill aboard.</summary>
        [HarmonyPatch(typeof(BEBehaviorWindmillRotor), "CheckWindSpeed"), HarmonyPriority(Priority.Last)] static class Torn
        { static readonly AccessTools.FieldRef<BEBehaviorWindmillRotor, double> wind = AccessTools.FieldRefAccess<BEBehaviorWindmillRotor, double>("windSpeed"); static void Postfix(BEBehaviorWindmillRotor __instance) { if (Weather.Of(__instance.Api) != null) Force.Sails(__instance, wind(__instance)); } }

        // ------------------------------------------------------------ client

        /// <summary>Plants, water and leaves take the wind to the east for its strength. Here they get all of it.</summary>
        [HarmonyPatch(typeof(DefaultShaderUniforms), nameof(DefaultShaderUniforms.Update))] static class SwayAll
        {
            static void Prefix(out float __state) { var v = GlobalConstants.CurrentSurfaceWindSpeedClient; __state = v.X; if (Weather.Client != null) v.X = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z); }
            static void Postfix(float __state) => GlobalConstants.CurrentSurfaceWindSpeedClient.X = __state;
        }

        /// <summary>The game's plants all lean to the east. One line of its shader is turned to where the wind goes. If that line is not there as expected, because the game or another mod changed it, everything stays as it is.</summary>
        [HarmonyPatch(typeof(ShaderRegistry), "InsertIncludedFile")] static class Lean
        {
            const string File = "vertexwarp.vsh", East = "worldPos.x += bend + strength *", First = "uniform float windSpeed;"; public const string Name = "weatherLean";
            static void Prefix(string filename, Dictionary<string, string> ___includes)
            {
                if (filename != File || !___includes.TryGetValue(File, out string text) || text.Contains(Name)) return; int at = text.IndexOf(East, StringComparison.Ordinal); if (at < 0 || text.IndexOf(East, at + 1, StringComparison.Ordinal) > 0 || !text.Contains(First)) return;
                ___includes[File] = text.Replace(First, First + "\nuniform vec2 " + Name + " = vec2(1.0, 0.0);").Replace(East, "worldPos.xz += bend * " + Name + "; worldPos.x += strength *");
            }
        }
        [HarmonyPatch(typeof(ShaderProgramBase), nameof(ShaderProgramBase.Use))] static class LeanTo
        { static void Postfix(ShaderProgramBase __instance) { if (SkyView.Now is { } v && __instance.uniformLocations.TryGetValue(Lean.Name, out int at) && at >= 0) __instance.Uniform(Lean.Name, v.LeanX, v.LeanZ); } }

        /// <summary>The game turns every streak of rain to the same side, whichever way the drop flies. One line of its shader is changed so that the streak lies along the way of the drop. If the line is not there as expected, everything stays as it is.</summary>
        [HarmonyPatch(typeof(ShaderRegistry), "HandleIncludes")] static class Streaks
        {
            const string Turn = "mvmat = mvmat * rotationZ(zangle);"; public const string Name = "mvmat[1].xyz = mat3(modelViewMatrix) * -normalize(particleDir.xyz);";
            static void Prefix(ref string shaderCode) { if (shaderCode != null && shaderCode.IndexOf(Turn, StringComparison.Ordinal) is > 0 and var at && shaderCode.IndexOf(Turn, at + 1, StringComparison.Ordinal) < 0 && shaderCode.Contains("in vec4 particleDir;")) shaderCode = shaderCode.Replace(Turn, Name); }
        }

        /// <summary>Rain begins above the player and the wind carries it off, so in a gale most of it would come down behind. It begins on the side the wind comes from.</summary>
        [HarmonyPatch(typeof(WeatherSimulationParticles), "SpawnRainParticles")] static class Drops
        { static void Prefix(ref IAsyncParticleManager manager, Vec3f ___windSpeed) { if (Weather.Client != null && ___windSpeed != null) manager = new Aside { To = manager, Rain = true, X = Math.Clamp(-8.4f * ___windSpeed.X, -25, 25), Z = Math.Clamp(-8.4f * ___windSpeed.Z, -25, 25) }; } }

        /// <summary>The game lets snow begin on the side the wind comes from, but only for winds to the east and south, the ones it knew. For the others it is moved over here.</summary>
        [HarmonyPatch(typeof(WeatherSimulationParticles), "SpawnSnowParticles")] static class Snow
        {
            static void Prefix(ref IAsyncParticleManager manager, Vec3f ___windSpeed) { if (Weather.Client != null && ___windSpeed != null && (___windSpeed.X < 0 || ___windSpeed.Z < 0)) manager = new Aside { To = manager, X = Math.Max(0, -___windSpeed.X) * 22, Z = Math.Max(0, -___windSpeed.Z) * 22 }; }
        }
        sealed class Aside : IAsyncParticleManager
        {
            public IAsyncParticleManager To; public float X, Z; public bool Rain; public IBlockAccessor BlockAccess => To.BlockAccess; public int ParticlesAlive(EnumParticleModel model) => To.ParticlesAlive(model);
            // The splashes on the ground come with the rain. They stay where they are.
            public int Spawn(IParticlePropertiesProvider p) { if (p is SimpleParticleProperties s) { if (!Rain) { s.MinPos.Add(X, 0, Z); s.AddPos.Add(X, 0, Z); } else if (s.VertexFlags < 0) s.MinPos.Add(X, 0, Z); } return To.Spawn(p); }
        }

        /// <summary>Haze, light, thunder and the sound of the wind around the player.</summary>
        [HarmonyPatch(typeof(WeatherDataReaderPreLoad), nameof(WeatherDataReaderPreLoad.UpdateAdjacentAndBlendWeatherData))] static class Around
        { static void Postfix(WeatherDataReaderPreLoad __instance) => SkyView.Now?.Light(__instance); }

        [HarmonyPatch(typeof(CloudRenderer), nameof(CloudRenderer.UpdateCloudTilesOffThread))] static class PaintClassic { static bool Prefix(CloudRenderer __instance, int changeSpeed) => SkyView.Now?.Paint(__instance, changeSpeed) != true; }
        [HarmonyPatch(typeof(FluffyClouds.CloudRendererMap), nameof(FluffyClouds.CloudRendererMap.UpdateCloudTilesOffThread))] static class PaintFluffy { static bool Prefix(FluffyClouds.CloudRendererMap __instance, int changeSpeed) => SkyView.Now?.Paint(__instance, changeSpeed) != true; }
        [HarmonyPatch(typeof(CloudRenderer), nameof(CloudRenderer.CloudTick))] static class DriftClassic { static void Prefix(CloudRenderer __instance) => SkyView.Now?.Drift(__instance); }
        [HarmonyPatch(typeof(FluffyClouds.CloudRendererMap), nameof(FluffyClouds.CloudRendererMap.CloudTick))] static class DriftFluffy { static void Prefix(FluffyClouds.CloudRendererMap __instance) => SkyView.Now?.Drift(__instance); }
    }
}
