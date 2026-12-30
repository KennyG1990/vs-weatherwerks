using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>Barometer, barograph, thermometer, hygrometer, wind vane, windsock and rain gauge. They only show what the air is like where they are.</summary>
    public sealed class BlockInstrument : Block
    {
        public override void OnNeighbourBlockChange(IWorldAccessor world, BlockPos pos, BlockPos neibpos)
        {
            // The two on poles need something to stand on.
            if (Variant["side"] == null && !Stands(world.BlockAccessor, pos)) { world.BlockAccessor.BreakBlock(pos, null); return; }
            base.OnNeighbourBlockChange(world, pos, neibpos);
        }
        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
        { if (Variant["side"] == null && !Stands(world.BlockAccessor, blockSel.Position)) { failureCode = "requiresolidground"; return false; } return base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode); }
        /// <summary>A rain gauge is emptied by hand.</summary>
        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is not Instrument i || !i.Gauge || !world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use)) return base.OnBlockInteractStart(world, byPlayer, blockSel);
            i.Empty(); if (world.Side == EnumAppSide.Client) world.PlaySoundAt(new AssetLocation("game:sounds/effect/water-pour"), blockSel.Position, 0, byPlayer); return true;
        }
        static bool Stands(IBlockAccessor w, BlockPos pos) { var b = w.GetBlock(pos.DownCopy()); return b.SideSolid[BlockFacing.UP.Index] || b is BlockInstrument == false && b.CollisionBoxes is { Length: > 0 }; }
    }

    public sealed class Instrument : BlockEntity, IRenderer
    {
        string kind; ICoreClientAPI capi; MultiTextureMeshRef[] moving; readonly Matrixf matrix = new(); float turn, to, bend, bendTo, speed, swing; double read; bool set;
        MultiTextureMeshRef curve; long drawn; double since, sum; long summed = long.MinValue;
        public bool Gauge => kind == "raingauge";
        public double RenderOrder => .5; public int RenderRange => kind is "windvane" or "windsock" ? 90 : 24;

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api); if (since == 0) since = api.World.Calendar.TotalDays; kind = Block.Attributes?["instrument"].AsString("barometer"); capi = api as ICoreClientAPI; if (capi == null) return;
            string[] shapes = kind switch { "thermometer" => new[] { "spirit" }, "windvane" => new[] { "arrow" }, "barograph" => new[] { "pen" }, "raingauge" => new[] { "water" }, "windsock" => new[] { "sockring", "sock0", "sock1", "sock2", "sock3" }, _ => new[] { "needle" } }; moving = new MultiTextureMeshRef[shapes.Length];
            for (int i = 0; i < shapes.Length; i++) moving[i] = Mesh(capi, Block, shapes[i]); Read(0); RegisterGameTickListener(Read, 500); capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "weatherwerks-instrument");
        }
        static MultiTextureMeshRef Mesh(ICoreClientAPI capi, Block block, string shape) => ObjectCacheUtil.GetOrCreate(capi, "weatherwerks-" + block.FirstCodePart() + shape, () =>
        { capi.Tesselator.TesselateShape(block, Shape.TryGet(capi, new AssetLocation("weatherwerks", "shapes/block/" + shape + ".json")), out var mesh); return capi.Render.UploadMultiTextureMesh(mesh); });
        /// <summary>The pointers are shared by all instruments of a world and go with it.</summary>
        public static void Forget(ICoreClientAPI capi) { foreach (var key in new System.Collections.Generic.List<string>(capi.ObjectCache.Keys)) if (key.StartsWith("weatherwerks-") && capi.ObjectCache[key] is MultiTextureMeshRef m) { m.Dispose(); capi.ObjectCache.Remove(key); } }

        // ------------------------------------------------------------ what it shows

        double Temperature => Api.World.BlockAccessor.GetClimateAt(Pos, EnumGetClimateMode.NowValues)?.Temperature ?? 0;
        double Pressure(Weather w, double days) => w.Mass(Pos.X, Pos.Z, days).Pressure.V;
        bool Open => Api.World.BlockAccessor.GetRainMapHeightAt(Pos) <= Pos.Y;
        /// <summary>Metres a second to the east and south at the top of the pole. A roof over it keeps the wind out.</summary>
        void Wind(out double east, out double south) { east = south = 0; if (!Open) return; var v = Api.World.BlockAccessor.GetWindSpeedAt(new Vec3d(Pos.X + .5, Pos.Y + 1, Pos.Z + .5)); east = v.X * Sky.GameWind; south = v.Z * Sky.GameWind; }

        void Read(float _)
        {
            var w = Weather.Client; if (w == null) return;
            switch (kind)
            {
                case "barograph": to = Up(Pressure(w, w.Now)); if (w.HasLand && (long)(w.Now * 24) != drawn) Draw(w); break;
                case "raingauge": Fill(w); to = (float)Math.Clamp(sum / 60 * 7.4, .02, 8.9); break;
                case "barometer": read = Pressure(w, w.Now); to = (float)(Math.Clamp((read - 1010) / 50, -1.15, 1.15) * -120); break;
                case "hygrometer": read = w.Humidity(Pos.X, Pos.Z, w.Now, Temperature); to = (float)((read - .5) * 2 * -120); break;
                case "thermometer": read = Temperature; to = (float)Math.Clamp((read + 30) / 80, .02, 1); break;
                default: Wind(out double e, out double s); speed = (float)Math.Sqrt(e * e + s * s); if (speed > .4) to = (float)(Math.Atan2(e, s) * GameMath.RAD2DEG); bendTo = (float)(82 * Math.Exp(-speed * speed / 40)); break;
            }
            if (!set) { turn = to; bend = bendTo; set = true; }
        }

        // ------------------------------------------------------------ what was: worked out again from the time, not written down

        const int Hours = 72; const double Low = 960, High = 1045;
        /// <summary>Sixteenths of a block above the lower edge of the paper.</summary>
        static float Up(double hpa) => (float)(3.8 + 8.4 * Math.Clamp((hpa - Low) / (High - Low), 0, 1));
        /// <summary>The line of the last three days, made anew once in an hour of the game.</summary>
        void Draw(Weather w)
        {
            drawn = (long)(w.Now * 24); var all = new System.Collections.Generic.List<ShapeElement>(); double was = Up(Pressure(w, w.Now - Hours / 24.0)); const int parts = 58;
            for (int i = 1; i <= parts; i++) { double h = Up(Pressure(w, w.Now - Hours / 24.0 * (1 - i / (double)parts))), x = 1.8 + 11.6 * (i - 1) / parts; all.Add(Bar(x, Math.Min(was, h) - .07, x + 11.6 / parts, Math.Max(was, h) + .07)); was = h; }
            var shape = new Shape { TextureWidth = 16, TextureHeight = 16, Elements = all.ToArray(), Textures = new() }; capi.Tesselator.TesselateShape(Block, shape, out var mesh); curve?.Dispose(); curve = capi.Render.UploadMultiTextureMesh(mesh);
        }
        static ShapeElement Bar(double x0, double y0, double x1, double y1) => new() { Name = "ink", From = new[] { x0, y0, 1.36 }, To = new[] { x1, y1, 1.45 }, FacesResolved = Array.ConvertAll(BlockFacing.ALLFACES, f => f == BlockFacing.SOUTH ? new ShapeElementFace { Texture = "dark", Enabled = true, Uv = new[] { 0f, 0, 1, 1 } } : null) };

        /// <summary>Millimetres of rain, or of melted snow, that fell in here since somebody emptied it. A rain of 1 is a downpour of 12 millimetres an hour. It holds 60.</summary>
        void Fill(Weather w)
        {
            long hour = (long)(w.Now * 24); if (hour == summed) return; if (summed == long.MinValue || hour < summed || w.Now - since < 1 / 24.0) { sum = 0; summed = (long)(Math.Max(since, w.Now - Back) * 24); } if (!Open) { summed = hour; return; }          // nothing falls in under a roof
            double c = Api.World.BlockAccessor.GetClimateAt(Pos, EnumGetClimateMode.WorldGenValues)?.Rainfall ?? .5; for (int most = 500; summed < hour && most > 0; summed++, most--) sum = Math.Min(60, sum + 12 * w.Cover(Pos.X, Pos.Z, (summed + .5) / 24, c).Rain);
        }
        /// <summary>It looks back so many days and no further.</summary>
        const double Back = 20;
        public void Empty() { since = Api.World.Calendar.TotalDays; sum = 0; summed = (long)(since * 24); MarkDirty(); }
        public override void ToTreeAttributes(Vintagestory.API.Datastructures.ITreeAttribute tree) { base.ToTreeAttributes(tree); tree.SetDouble("since", since); }
        public override void FromTreeAttributes(Vintagestory.API.Datastructures.ITreeAttribute tree, IWorldAccessor world) { base.FromTreeAttributes(tree, world); double s = tree.GetDouble("since"); if (s != since) summed = long.MinValue; since = s; }

        static string Trend(double by) => Lang.Get("weatherwerks:trend-" + (by > 1.6 ? "risefast" : by > .5 ? "rise" : by < -1.6 ? "fallfast" : by < -.5 ? "fall" : "steady"));
        static readonly string[] from = { "n", "ne", "e", "se", "s", "sw", "w", "nw" };
        public override void GetBlockInfo(IPlayer forPlayer, StringBuilder text)
        {
            base.GetBlockInfo(forPlayer, text); var w = Weather.Client; if (w == null) return;
            switch (kind)
            {
                // Sea level, as every barometer on a wall is set. The hand moves on by what it did in the last three hours.
                case "barometer": double now = Pressure(w, w.Now); text.AppendLine(Lang.Get("weatherwerks:shows-pressure", Math.Round(now), Trend(now - Pressure(w, w.Now - 3 / 24.0)))); break;
                case "barograph":
                    double p = Pressure(w, w.Now), low = p, high = p; int when = 0; for (int h = 1; h <= Hours; h++) { double q = Pressure(w, w.Now - h / 24.0); if (q < low) { low = q; when = h; } high = Math.Max(high, q); }
                    text.AppendLine(Lang.Get("weatherwerks:shows-pressure", Math.Round(p), Trend(p - Pressure(w, w.Now - 3 / 24.0)))); text.AppendLine(when == 0 ? Lang.Get("weatherwerks:shows-lowestnow", Math.Round(high)) : Lang.Get("weatherwerks:shows-threedays", Math.Round(high), Math.Round(low), when)); break;
                case "raingauge": if (!Open) { text.AppendLine(Lang.Get("weatherwerks:shows-norain")); break; } Fill(w); text.AppendLine(Lang.Get("weatherwerks:shows-rain", sum.ToString("0", GlobalConstants.DefaultCultureInfo), Math.Round(Math.Min(Back, w.Now - since) * 24))); break;
                case "hygrometer": text.AppendLine(Lang.Get("weatherwerks:shows-humidity", Math.Round(100 * w.Humidity(Pos.X, Pos.Z, w.Now, Temperature)))); break;
                case "thermometer": text.AppendLine(Lang.Get("weatherwerks:shows-temperature", Temperature.ToString("0.#", GlobalConstants.DefaultCultureInfo))); break;
                default:
                    if (!Open) { text.AppendLine(Lang.Get("weatherwerks:shows-nowind")); break; } Wind(out double e, out double s); double v = Math.Sqrt(e * e + s * s); if (v < .4) { text.AppendLine(Lang.Get("weatherwerks:shows-calm")); break; }
                    string dir = Lang.Get("weatherwerks:from-" + from[(int)Math.Round((Math.Atan2(-e, s) * GameMath.RAD2DEG + 360) / 45) % 8]); text.AppendLine(kind == "windvane" ? Lang.Get("weatherwerks:shows-wind", dir) : Lang.Get("weatherwerks:shows-windspeed", dir, Math.Round(v))); break;
            }
        }

        // ------------------------------------------------------------ the part that moves

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (moving == null || moving[0].Disposed) return; bool pole = kind is "windvane" or "windsock"; float k = Math.Min(1, dt * (pole ? 1.6f : 1.2f)); float by = to - turn; if (pole) { by = (by % 360 + 540) % 360 - 180; k *= Math.Min(1, .15f + speed / 6); } turn += by * k; bend += (bendTo - bend) * Math.Min(1, dt * 1.5f); swing += dt * (1 + speed * .5f);
            var r = capi.Render; var cam = capi.World.Player.Entity.CameraPos; r.GlDisableCullFace(); r.GlToggleBlend(true); var prog = r.PreparedStandardShader(Pos.X, Pos.InternalY, Pos.Z); prog.ViewMatrix = r.CameraMatrixOriginf; prog.ProjectionMatrix = r.CurrentProjectionMatrix;
            void Draw(int i) { prog.ModelMatrix = matrix.Values; r.RenderMultiTextureMesh(moving[i], "tex"); }
            matrix.Identity().Translate(Pos.X - cam.X, Pos.InternalY - cam.Y, Pos.Z - cam.Z).Translate(.5f, .5f, .5f);
            if (Gauge) { matrix.Translate(0, -.5f + 1.05f / 16, 0).Scale(1, Math.Max(.02f, turn), 1).Translate(-.5f, -1.05f / 16, -.5f); if (turn > .03f) Draw(0); }
            else if (kind == "barograph") { matrix.RotateYDeg(Block.Shape.rotateY).Translate(-.5f, -.5f, -.5f); if (curve != null && !curve.Disposed) { prog.ModelMatrix = matrix.Values; r.RenderMultiTextureMesh(curve, "tex"); } matrix.Translate(0, turn / 16, 0); Draw(0); }
            else if (!pole)
            {
                matrix.RotateYDeg(Block.Shape.rotateY); if (kind == "thermometer") matrix.Translate(0, -.5f + 3.6f / 16, 0).Scale(1, Math.Max(.05f, turn * 10), 1).Translate(-.5f, -3.6f / 16, -.5f); else matrix.RotateZDeg(turn).Translate(-.5f, -.5f, -.5f); Draw(0);
            }
            else if (kind == "windvane") { matrix.RotateYDeg(turn + 180 + 4 * GameMath.Sin(swing) * Math.Min(1, speed / 5)).RotateYDeg(180).Translate(-.5f, -.5f, -.5f); Draw(0); }
            else
            {
                // The ring sits beside the top of the pole. Each part of the sock hangs from the one before, lower the less wind there is.
                matrix.Translate(0, 1.22f, 0).RotateYDeg(turn + 3 * GameMath.Sin(swing)).Translate(0, 0, 3.2f / 16); matrix.Translate(-.5f, -.5f, 0); Draw(0); matrix.Translate(.5f, .5f, 0);
                for (int i = 1; i < 5; i++) { matrix.RotateXDeg(bend / (i == 1 ? 2.2f : 5) + 2.5f * GameMath.Sin(swing * 2 - i) * Math.Min(1, speed / 4)); matrix.Translate(-.5f, -.5f, 0); Draw(i); matrix.Translate(.5f, .5f, 4.3f / 16); }
            }
            prog.Stop();
        }

        void Gone() { capi?.Event.UnregisterRenderer(this, EnumRenderStage.Opaque); moving = null; curve?.Dispose(); curve = null; }
        public override void OnBlockRemoved() { base.OnBlockRemoved(); Gone(); }
        public override void OnBlockUnloaded() { base.OnBlockUnloaded(); Gone(); }
        public void Dispose() { curve?.Dispose(); curve = null; }
    }
}
