using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using Vintagestory.GameContent.Mechanics;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>
    /// What a storm does: it flattens crops, takes thatch and cloth, breaks glass, tears the sails of a mill that nobody furled, and pushes whoever walks in it. What stands in the lee is safe.
    /// It costs nothing in fair weather. In a storm there is a fixed number of looks a second near players, and a ceiling for the whole server.
    /// </summary>
    public sealed class Force : IDisposable
    {
        public const string Setting = "weatherwerksStorm";
        /// <summary>0 nothing, 1 plants, 2 light things as well, 3 also light wood that stands free.</summary>
        public static int Allowed(ICoreAPI api) => api.World.Config.GetString(Setting, "everything") switch { "nothing" => 0, "plants" => 1, "everything" => 3, _ => 2 };

        /// <summary>The game writes the setting only into a world that is made with the mod. One from before gets "Light things": nobody there was asked about houses.</summary>
        public static void Settle(ITreeAttribute world, bool fresh) { if (!world.HasAttribute(Setting)) world.SetString(Setting, fresh ? "everything" : "light"); }

        // Looks for one player and for everybody, four times a second.
        const int Each = 12, All = 16, Around = 48; const double Rises = 24;
        /// <summary>What breaks things is the gust of a few seconds. Over open land it is this much more than the wind of ten minutes.</summary>
        public const double Gusts = 1.4;
        /// <summary>What a crop bears and what a pane of glass bears, in metres a second.</summary>
        const float Crop = 24, Pane = 48;
        readonly ICoreServerAPI api; readonly Weather weather; readonly long listener; readonly Random dice = new(); readonly BlockPos at = new(0); readonly List<(EntityPos Pos, double Wind)> outside = new(); float[] holds; int wait, allowed;
        /// <summary>Blocks that the wind took since the start, and milliseconds that all of this has cost.</summary>
        public int Took { get; private set; } public double Spent { get; private set; }

        public Force(ICoreServerAPI api, Weather weather) { this.api = api; this.weather = weather; listener = api.Event.RegisterGameTickListener(Tick, 250); }
        public void Dispose() => api.Event.UnregisterGameTickListener(listener);

        /// <summary>Metres a second from which on the wind takes a block. Nothing for what it never takes.</summary>
        public static float Holds(Block b, int all)
        {
            float h = Holds(b); return h > 1000 ? all > 2 ? h - 1000 : 0 : h < 0 ? all > 1 ? -h : 0 : all > 0 ? h : 0;
        }
        // The game counts paintings in caves and the nests of locusts as cloth too.
        static readonly string[] cloth = { "linen", "wool", "leather", "rug", "rushmat", "smallcarpet", "mediumcarpet" };
        // Below zero: a light thing and no plant. Above a thousand: only where everything may go.
        static float Holds(Block b)
        {
            if (b?.Code == null || b.Id == 0) return 0; string p = b.Code.Path; bool sprout = p.StartsWith("sapling-");
            // Whoever made a block may say how strong a gust it bears, of a crop as well. 999 is more than there ever is.
            float says = b.Attributes?["weatherwerksHolds"].AsFloat(0) ?? 0; if (says > 0) return Math.Min(says, 999) * (b is BlockCrop || sprout ? 1 : -1); if (b is BlockCrop) return Crop; if (sprout) return 34;
            // What another mod has built stays. And nothing goes that holds something.
            if (b.Code.Domain != "game" || b.EntityClass != null && !p.StartsWith("sign")) return 0;
            if (p.StartsWith("hay") || p.Contains("thatch") || p.StartsWith("slantedroofing") && (p.Contains("reed") || p.Contains("hay") || p.Contains("papyrus"))) return -34; if (p.StartsWith("paperlantern")) return -28;
            if (b.BlockMaterial == EnumBlockMaterial.Cloth && cloth.Any(p.StartsWith)) return -36; if (Glass(b)) return -Pane;
            return b.BlockMaterial == EnumBlockMaterial.Wood && (p.Contains("fence") || p.StartsWith("sign") || p.StartsWith("ladder") || p.StartsWith("slantedroofing")) ? 1050 : 0;          // everything: 50
        }
        void Weigh() { var all = api.World.Blocks; holds = new float[all.Count]; allowed = Allowed(api); for (int i = 0; i < all.Count; i++) holds[i] = Holds(all[i], allowed); }
        /// <summary>Panes and blocks of glass. The game also counts a cactus as glass.</summary>
        public static bool Glass(Block b) => b.BlockMaterial == EnumBlockMaterial.Glass && b.Code.Path.Contains("glass");
        /// <summary>The other world of the story has weather of its own.</summary>
        internal static bool Here(EntityPos p) => p.Dimension != Vintagestory.API.Config.Dimensions.AltWorld;

        void Tick(float dt)
        {
            // In fair weather only this: once in five seconds, how hard it blows where each player is.
            if (--wait <= 0) { wait = 20; if (holds == null) Weigh(); outside.Clear(); if (allowed > 0) foreach (var p in api.World.AllOnlinePlayers) if (p.Entity?.Pos is { } e && Here(e) && Math.Max(Blows(e.X, e.Z), weather.Hail(e.X, e.Z) > .3 ? Rises + .1 : 0) is var v && v > Rises) outside.Add((e, v)); }
            if (outside.Count == 0) return; long t = System.Diagnostics.Stopwatch.GetTimestamp(); int looks = Math.Min(Each, All / outside.Count); if (looks < 1) looks = 1; int done = 0;
            for (int k = dice.Next(outside.Count), n = outside.Count; n > 0 && done < All; n--, k++) { var (e, v) = outside[k % outside.Count]; Look(e.X, e.Z, v, looks, .25 * Each / looks * Math.Max(1, outside.Count * looks / (double)All)); done += looks; }
            Spent += System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        }

        /// <summary>What is reinforced holds. And the places of traders and of the story are not the wind's to take apart.</summary>
        internal bool Kept(BlockPos pos) { if ((plumb ??= api.ModLoader.GetModSystem<ModSystemBlockReinforcement>())?.IsReinforced(pos) == true) return true; var all = api.World.Claims.Get(pos); if (all != null) foreach (var c in all) if (string.IsNullOrEmpty(c.OwnedByPlayerUid) && c.OwnedByPlayerGroupUid == 0) return true; return false; }
        ModSystemBlockReinforcement plumb;

        /// <summary>Metres a second in the gusts over open ground here.</summary>
        public double Blows(double x, double z) => weather.Over(x, api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z) + 2, z) * Sky.GameWind * Gusts;

        /// <summary>So many looks at the tops around a place where the gusts are that strong. Each stands for so many seconds over its share of the ground.</summary>
        public void Look(double x, double z, double gusts, int looks, double weight = .25)
        {
            if (holds == null) Weigh(); var a = api.World.BlockAccessor; int here = a.GetRainMapHeightAt((int)x, (int)z);
            for (int i = 0; i < looks; i++)
            {
                int bx = (int)x + dice.Next(-Around, Around + 1), bz = (int)z + dice.Next(-Around, Around + 1), y = a.GetRainMapHeightAt(bx, bz); if (y <= 0) continue; var b = a.GetBlock(at.Set(bx, y, bz)); float hold = b.Id < holds.Length ? holds[b.Id] : 0;
                // What the rain falls through, the map does not name. It stands one higher.
                if (hold == 0) { b = a.GetBlock(at.Set(bx, y + 1, bz)); if (b.Id == 0 || (hold = b.Id < holds.Length ? holds[b.Id] : 0) == 0) continue; y++; }
                // Up on a hill it blows harder than where the player is. What bears even that is not looked at more closely.
                double wind = gusts * (1.15 + Math.Clamp((y - here) * .05, 0, .7)) <= hold ? 0 : weather.Felt(bx + .5, y + 1, bz + .5) * Sky.GameWind * Gusts;          // from its top, so that plants of one field do not hide each other
                // Hail comes from above, no wall keeps it off. It beats down crops and breaks the glass of a roof.
                if ((b is BlockCrop || Glass(b)) && weather.Hail(bx, bz) is > .3 and var hail) wind = Math.Max(wind, (b is BlockCrop ? Crop : Pane) * (1 + .35 * hail)); if (wind <= hold) continue;
                // Twice the wind, four times the push. At half as much again as it bears a thing is gone in some minutes.
                double push = wind * wind / (hold * hold) - 1; if (dice.NextDouble() > push * .1 * weight * 4 || Kept(at)) continue; a.BreakBlock(at, null, b is BlockCrop ? .3f : .6f); Took++;
            }
        }

        // ------------------------------------------------------------ the places in the game where wind meets a body

        /// <summary>The game has a wind that pushes whoever walks, and leaves it off. It looks every five seconds and knows no walls. A player gets the true wind here, behind a wall less of it.</summary>
        [HarmonyPatch(typeof(PModuleWind), nameof(PModuleWind.UpdateWindForce))] internal static class Push
        {
            static bool Prefix(Entity entity, Vec3d ___windForce)
            {
                if (entity is not EntityPlayer || !Here(entity.Pos)) return true; var w = Weather.Of(entity.Api); if (w == null || Allowed(entity.Api) == 0) return true; ___windForce.Set(0, 0, 0); if (!entity.Alive) return false; var p = entity.Pos; w.Wind(p.X, p.Y + 1, p.Z, out double e, out double s);
                double v = Math.Sqrt(e * e + s * s); if (v < .8 || Aboard(entity)) return false; v *= w.Shelter(p.X, p.Y, p.Z); if (v < .8) return false; double f = Math.Min(.045, (v - .8) / 40) / Math.Sqrt(e * e + s * s); ___windForce.X = e * f; ___windForce.Z = s * f; return false;
            }
        }
        /// <summary>Who stands on something that is no part of the land goes with it, and a ship already drifts with this wind.</summary>
        public static bool Aboard(Entity e)
        {
            if (!e.OnGround) return false; var a = e.World.BlockAccessor; var at = new BlockPos(e.Pos.Dimension); for (int i = 0; i < 4; i++) for (int down = 0; down < 2; down++) { at.Set((int)Math.Floor(e.Pos.X + (i < 2 ? -.29 : .29)), (int)Math.Floor(e.Pos.Y - .05) - down, (int)Math.Floor(e.Pos.Z + ((i & 1) == 0 ? -.29 : .29))); if (a.GetBlock(at) is { Id: not 0 } b && b.GetCollisionBoxes(a, at) is { Length: > 0 }) return false; }
            return true;
        }
        [HarmonyPatch(typeof(PModuleWind), nameof(PModuleWind.DoApply))] internal static class Often { static void Prefix(Entity entity, ref float ___accum) { if (___accum > .4f && entity is EntityPlayer && Weather.Of(entity.Api) != null) ___accum = 6; } }

        /// <summary>Cold wind. The game takes two degrees an hour for a wind of 1, in a warm storm as in a blizzard. Here the wind takes what the published table of wind chill says, and less behind a wall.</summary>
        [HarmonyPatch(typeof(EntityBehaviorBodyTemperature), "updateBodyTemperature")] internal static class Chill
        {
            public static int Places;
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                var length = AccessTools.Method(typeof(Vec3d), nameof(Vec3d.Length)); var list = new List<CodeInstruction>(code); var where = new List<int>(); for (int i = 0; i + 1 < list.Count; i++) if (list[i].Calls(length) && list[i + 1].opcode == OpCodes.Ldc_R8 && list[i + 1].operand is double d && Math.Abs(d - .15) < 1e-6) where.Add(i);
                Places = where.Count; if (where.Count != 1) return list; int at = where[0]; list[at] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Chill), nameof(Takes))) { labels = list[at].labels }; list.Insert(at, new CodeInstruction(OpCodes.Ldarg_0)); return list;
            }
            /// <summary>The wind that makes the game's sum come out right: it takes off .15 and doubles the rest, in degrees an hour, and a sixth of every degree that it feels colder.</summary>
            public static double Takes(Vec3d wind, EntityBehaviorBodyTemperature who)
            {
                var w = Weather.Of(who.entity.Api); if (w == null) return wind.Length(); var p = who.entity.Pos; double v = Math.Sqrt(wind.X * wind.X + wind.Z * wind.Z) * Sky.GameWind * w.Shelter(p.X, p.Y, p.Z), t = who.entity.World.BlockAccessor.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.NowValues)?.Temperature ?? 10;
                return .15 + (t - Sky.Feels(t, v)) / 12;
            }
        }

        /// <summary>The hardest gust along the axle of a mill in metres a second, from what blows along it and the wind itself. Aboard, a part of the first is the ship's own way, and that has no gusts.</summary>
        public static double Gust(double along, double wind) => (along + (Gusts - 1) * Math.Min(along, wind)) * Sky.GameWind;

        /// <summary>From gusts of 34 metres a second along its axle a mill loses its sails, one after the other. Whoever saw the storm coming took them in.</summary>
        internal static void Sails(BEBehaviorWindmillRotor mill, double along)
        {
            double gust = Gust(along, along); if (gust < 34 || mill.Api is not ICoreServerAPI api || mill.SailLength <= 0 || Allowed(api) < 2 || Weather.Server is not { } w) return;
            // What a creature blows tears nothing. Aboard a ship nobody here knows where the mill really is, so there nothing is torn while there is such a creature.
            var p = mill.Blockentity.Pos; if (p.dimension != 0 && w.Creatures.Any) return; if (p.dimension == 0 && w.Creatures.At(p.X + .5, p.Y + .5, p.Z + .5, 0, out var b)) gust -= Math.Sqrt(b.East * b.East + b.South * b.South) * Gusts; if (p.dimension == 0) gust *= w.Shelter(p.X + .5, p.Y, p.Z + .5); else gust = Gust(along, api.World.BlockAccessor.GetWindSpeedAt(p).Length()); if (gust < 34 || w.Force.Kept(p) || api.World.Rand.NextDouble() > .004 * (gust - 30)) return;
            var stack = (ItemStack)Stack.Invoke(mill, null); Length(mill)--; if (stack != null) api.World.SpawnItemEntity(stack.Clone(), mill.Blockentity.Pos); api.World.PlaySoundAt(new AssetLocation("game:sounds/effect/clothrip"), mill.Blockentity.Pos, 0, null, true, 32); mill.Blockentity.MarkDirty(true); mill.Network?.updateNetwork(0);
        }
        static readonly System.Reflection.MethodInfo Stack = AccessTools.PropertyGetter(typeof(BEBehaviorWindmillRotor), "SailStack"); static readonly AccessTools.FieldRef<BEBehaviorWindmillRotor, int> Length = AccessTools.FieldRefAccess<BEBehaviorWindmillRotor, int>("sailLength");
    }
}
