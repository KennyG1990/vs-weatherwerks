using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using WeatherWerks.Air;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks
{
    /// <summary>What a player sees, hears and feels of a tornado: the funnel from the cloud to the ground, dust or spray at its foot, the roar, and the pull.</summary>
    public sealed class Funnel : IRenderer
    {
        readonly ICoreClientAPI api; readonly Weather weather; readonly long slow, fast; readonly Twister[] list = new Twister[3]; int count; ILoadedSound roar; float loud;
        // After rain and water, or the lake behind it would be painted over its foot.
        public double RenderOrder => .9; public int RenderRange => 9999;
        /// <summary>How many are in sight.</summary>
        public int Seen => count;

        public Funnel(ICoreClientAPI api, Weather weather) { this.api = api; this.weather = weather; slow = api.Event.RegisterGameTickListener(Look, 500); fast = api.Event.RegisterGameTickListener(Feel, 20); api.Event.RegisterRenderer(this, EnumRenderStage.AfterOIT, "weatherwerks-funnel"); api.Event.ReloadShader += Load; Load(); api.Network.GetChannel(LandMap.Channel).SetMessageHandler<Stands>(Heard); }
        /// <summary>What the server said last about one that stands or stood on a house, and how many seconds ago. It says it twice a second.</summary>
        readonly Dictionary<long, (Stands said, float quiet)> stood = new(); double before;
        /// <summary>One in sight goes there by and by. One that nobody sees yet is there at once.</summary>
        void Heard(Stands s) { Twister w = null; for (int i = 0; i < count; i++) if (list[i].Id == s.Id) w = list[i]; if (w == null || Math.Abs(w.AsideX - s.X) + Math.Abs(w.AsideZ - s.Z) > 9) { weather.Sky.Hold(s.Id, s.Held, s.X, s.Z); if (w != null) weather.Sky.Hold(w, s.Held, s.X, s.Z); } else weather.Sky.Hold(w, s.Held, w.AsideX, w.AsideZ); stood[s.Id] = (s, 0); }
        void Follow(Twister w, float dt, double passed)
        {
            if (!stood.TryGetValue(w.Id, out var k)) return; k.quiet += dt; bool still = k.said.Still && k.quiet < 1.5f; double dx = k.said.X - w.AsideX, dz = k.said.Z - w.AsideZ, far = Math.Sqrt(dx * dx + dz * dz), step = far < .01 ? 1 : Math.Min(1, 2.5 * dt / far); if (!still && step >= 1) stood.Remove(w.Id); else stood[w.Id] = k;
            weather.Sky.Hold(w, still && passed is > 0 and < .001 ? Math.Min(Twister.Longest, w.Held + passed) : w.Held, w.AsideX + dx * step, w.AsideZ + dz * step);
        }
        public void Dispose() { api.Event.UnregisterGameTickListener(slow); api.Event.UnregisterGameTickListener(fast); api.Event.UnregisterRenderer(this, EnumRenderStage.AfterOIT); api.Event.ReloadShader -= Load; hull?.Dispose(); lands?.Dispose(); prog?.Dispose(); roar?.Stop(); roar?.Dispose(); hull = null; lands = null; roar = null; works = false; }

        void Look(float _) { var p = api.World.Player?.Entity?.Pos; count = p == null || !Force.Here(p) ? 0 : weather.Sky.Twisters(p.X, p.Z, weather.Now, 1200, list); if (count == 0 && roar != null && loud < .01f) { roar.Stop(); roar.Dispose(); roar = null; } }

        void Feel(float dt)
        {
            double now = weather.Now, passed = now - before; before = now; if (count == 0 && roar == null) { stood.Clear(); return; } var me = api.World.Player.Entity; float want = 0; if (stood.Count > 0) for (int i = 0; i < count; i++) Follow(list[i], dt, passed);
            Twister close = null; double closest = 260, cx = 0, cz = 0; for (int i = 0; i < count; i++)
            {
                var w = list[i]; if (!w.Lives(now)) continue; double p = w.Power(now); w.Where(now, out double x, out double z); double far = Math.Sqrt((x - me.Pos.X) * (x - me.Pos.X) + (z - me.Pos.Z) * (z - me.Pos.Z)), carry = 240 + 14 * w.Core; if (far < closest) { closest = far; close = w; cx = x; cz = z; }
                want = Math.Max(want, (float)(Math.Max(p, .3 * w.Lid(now)) * Math.Pow(Math.Max(0, 1 - far / carry), 1.6) * (w.Spout ? .6 : 1)));
                if (p > 0 && far < w.Reach && me.Alive && me.MountedOn == null && Force.Allowed(api) > 1 && Force.Here(me.Pos) && api.World.Player.WorldData.CurrentGameMode == EnumGameMode.Survival) Tornado.Pull(api, weather, w, me, now, Math.Min(dt, .1f)); double d = w.Dust(now); if (d > .05 && far < 300) Debris(w, x, z, d, dt);
            }
            if (close != null) Survey(close, cx, cz);
            if (want > 0 && roar == null) { roar = api.World.LoadSound(new SoundParams { Location = new AssetLocation("game:sounds/weather/wind-leafless.ogg"), ShouldLoop = true, RelativePosition = true, Position = new Vec3f(), DisposeOnFinish = false, Volume = 0, Pitch = .5f, SoundType = EnumSoundType.Weather }); roar?.Start(); }
            loud += (want - loud) * Math.Min(1, dt * 1.5f); roar?.SetVolume(loud);
        }

        float puff; readonly SimpleParticleProperties bits = new(1, 0, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.5f, .12f, .12f, .5f, EnumParticleModel.Cube) { WithTerrainCollision = false, SelfPropelled = false, ShouldDieInLiquid = false };
        static readonly int[] torn = { ColorUtil.ToRgba(255, 52, 84, 40), ColorUtil.ToRgba(255, 40, 66, 92), ColorUtil.ToRgba(255, 58, 78, 98), ColorUtil.ToRgba(255, 30, 44, 60), ColorUtil.ToRgba(255, 60, 100, 70) };
        /// <summary>Leaves, twigs and clods that fly around with it, or drops over water.</summary>
        void Debris(Twister w, double x, double z, double much, float dt)
        {
            if ((puff += dt) < .05f) return; puff = 0; var r = api.World.Rand; var a = api.World.BlockAccessor; int n = (int)Math.Ceiling(much * (3 + w.Core * .5)); for (int i = 0; i < n; i++)
            {
                double turn = r.NextDouble() * Math.PI * 2, far = w.Core * (.6 + 1.7 * r.NextDouble()), dx = Math.Cos(turn) * far, dz = Math.Sin(turn) * far; int y = a.GetRainMapHeightAt((int)(x + dx), (int)(z + dz)); if (y <= 0) continue; float v = (float)((9 + 6 * r.NextDouble()) * (.6 + .4 * w.Top / 70)), size = .12f + .4f * (float)(r.NextDouble() * r.NextDouble());
                bits.MinSize = bits.MaxSize = w.Spout ? size * .6f : size; bits.Color = w.Spout ? ColorUtil.ToRgba(200, 240, 236, 228) : torn[r.Next(torn.Length)]; bits.MinPos.Set(x + dx, y + 1 + r.NextDouble() * r.NextDouble() * (4 + 1.6 * w.Core), z + dz); bits.LifeLength = .8f + 1.2f * (float)r.NextDouble();
                bits.MinVelocity.Set((float)(w.Side * dz / far * v - dx / far * 2), 1 + 7 * (float)r.NextDouble(), (float)(-w.Side * dx / far * v - dz / far * 2)); api.World.SpawnParticles(bits);
            }
        }

        // ------------------------------------------------------------ the ground under it

        const int Map = 160; readonly int[] land = new int[Map * Map]; LoadedTexture lands; int row, sent = -1; long mapped = -1; int highest, lowest; bool fresh;

        /// <summary>How high the ground and the roofs are around the one that is near: a few rows of the map each time. So it lies on a hill and on a house, and none of it is in a room.</summary>
        void Survey(Twister w, double x, double z)
        {
            var a = api.World.BlockAccessor; if (mapped != w.Key) { mapped = w.Key; row = 0; fresh = false; } int ox = (int)Math.Floor(x) - Map / 2, oz = (int)Math.Floor(z) - Map / 2, looks = 700; bool whole = fresh;
            for (int rows = 0; rows < 4 && looks > 0; rows++)
            {
                int wz = oz + row, tz = GameMath.Mod(wz, Map) * Map; for (int i = 0; i < Map; i++)
                {
                    int wx = ox + i, y = a.GetRainMapHeightAt(wx, wz); looks--;
                    // Leaves are no roof. What is under them counts.
                    for (at.Set(wx, y, wz); at.Y > 1 && y - at.Y < 24; at.Y--) { var b = a.GetBlock(at); looks--; if (b.Id != 0 && b.BlockMaterial != EnumBlockMaterial.Leaves && b.BlockMaterial != EnumBlockMaterial.Plant && b.BlockMaterial != EnumBlockMaterial.Snow || looks < -900) break; }
                    int h = at.Y + 1; land[tz + GameMath.Mod(wx, Map)] = 255 << 24 | h >> 8 << 16 | (h & 255) << 8 | h >> 8;
                }
                if (++row < Map) continue; row = 0; fresh = true;
            }
            // Its foot is as low as the land under it. But dust flies further, and has to know every roof that it may meet.
            int foot = (int)(2 * w.Core + 6), reach = (int)Math.Min(77, 3.6 * w.Core + 9), lo = int.MaxValue, hi = 0; if (fresh) { for (int i = -reach; i <= reach; i += 3) for (int j = -reach; j <= reach; j += 3) { int off = i * i + j * j; if (off > reach * reach) continue; int h = Height((int)x + i, (int)z + j); if (h < lo && off <= foot * foot) lo = h; if (h > hi) hi = h; } lowest = lo; highest = hi; }
            if (row / 32 != sent || fresh != whole) { sent = row / 32; lands ??= new LoadedTexture(api, 0, Map, Map); api.Render.LoadOrUpdateTextureFromRgba(land, false, 0, ref lands); }
        }
        readonly BlockPos at = new(0); readonly float[] cloud = new float[9];
        int Height(int x, int z) { int c = land[GameMath.Mod(z, Map) * Map + GameMath.Mod(x, Map)]; return (c >> 8 & 255) | (c & 255) << 8; }

        // ------------------------------------------------------------ the funnel

        IShaderProgram prog; bool works; MeshRef hull; readonly Matrixf back = new(); double turn; readonly Dictionary<long, double> foot = new();

        bool Load()
        {
            prog = api.Shader.NewShaderProgram(); prog.AssetDomain = "weatherwerks"; prog.VertexShader = api.Shader.NewShader(EnumShaderType.VertexShader); prog.FragmentShader = api.Shader.NewShader(EnumShaderType.FragmentShader); api.Shader.RegisterFileShaderProgram("tornado", prog);
            works = prog.Compile(); if (!works) api.Logger.Error("[weatherwerks] the shader of the tornado does not work here, so none is drawn"); return works;
        }

        /// <summary>A round hull, seen from the inside. So there is always just one wall of it behind each dot, also for somebody who stands in it.</summary>
        void Hull()
        {
            const int n = 20; var m = new MeshData(2 * n + 2, 12 * n, false, false, true, false); for (int y = 0; y < 2; y++) for (int i = 0; i < n; i++) m.AddVertexSkipTex((float)Math.Cos(2 * Math.PI * i / n), y, (float)Math.Sin(2 * Math.PI * i / n)); m.AddVertexSkipTex(0, 0, 0); m.AddVertexSkipTex(0, 1, 0);
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; m.AddIndices(i, j, n + j, i, n + j, n + i); m.AddIndices(j, i, 2 * n, n + i, n + j, 2 * n + 1); } hull = api.Render.UploadMesh(m);
        }

        /// <summary>How wide the cloud of it is at a height, in blocks. The shader does the same sum.</summary>
        static double Wide(Twister w, double core, double h, double rope)
        {
            double one = Math.Min(w.Cone, 1), two = Math.Max(w.Cone - 1, 0), a = Mix(Mix(.30, .36, one), .80, two), b = Mix(Mix(.16, .55, one), .75, two), c = Mix(Mix(.75, 1.25, one), 1.10, two); return core * (a + b * h + c * h * h * h) * (1 - .4 * rope * (1 - h * h));
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (count == 0 || SkyView.Now == null || !works) return; double now = weather.Now; if (!api.IsGamePaused) turn = (turn + dt) % 3600; 
            // A picture is never worth the game. If it cannot be drawn, it is left out from then on.
            // list is nearest-first; draw farthest-to-nearest so nearer funnels blend in front.
            try { for (int i = count - 1; i >= 0; i--) if (list[i].Lives(now)) Draw(list[i], now, dt); }
            catch (Exception e) { works = false; RestoreState(api.Render, prog); api.Logger.Error("[weatherwerks] the tornado cannot be drawn here, so none is: " + e); }
        }

        /// <summary>Restores the graphics state expected after AfterOIT (back faces hidden, depth writes and depth test enabled).</summary>
        public static void RestoreState(IRenderAPI r, IShaderProgram prog) { try { if (prog != null && r.CurrentActiveShader == prog) prog.Stop(); } catch (Exception) { } r.GlEnableCullFace(); r.GLDepthMask(true); r.GLEnableDepthTest(); }

        /// <summary>Draws the funnel hull without writing depth and restores back-face culling and depth state afterwards.</summary>
        public static void RenderHull(IRenderAPI r, MeshRef hull, IShaderProgram prog)
        {
            r.GLDisableDepthTest(); r.GLDepthMask(false); r.GlToggleBlend(true); r.GlEnableCullFace();
            try { r.RenderMesh(hull); }
            finally { r.GlEnableCullFace(); r.GLDepthMask(true); r.GLEnableDepthTest(); prog?.Stop(); }
        }

        void Draw(Twister w, double now, float dt)
        {
            if (hull == null) Hull(); var r = api.Render; var cam = api.World.Player.Entity.CameraPos; w.Where(now, out double x, out double z); bool mine = mapped == w.Key && fresh && lands != null; double low = mine ? lowest : api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z) + 1; if (low < 2) low = weather.Sea;
            // It goes up and down with the land, without a jerk.
            if (!foot.TryGetValue(w.Key, out double floor)) { if (foot.Count > 40) foot.Clear(); floor = low; } foot[w.Key] = floor += Math.Clamp(low - floor, -9 * dt, 9 * dt) + (low < floor - 12 ? low - floor : 0);
            double tall = Math.Max(30, weather.Sea + SkyView.Now.Level + 10 - floor), rope = w.Rope(now), grown = .45 + .55 * Math.Max(w.Power(now), 1 - w.Tip(now)), core = Math.Max(1.5, w.Core * grown), lid = (core * 3.6 + 11) * 1.85, dust = (core * 2 + 4) * 1.8, over = (core * .8 + 2.5) * 3.2 + (mine ? Math.Max(0, highest + 1 - floor) : 0); w.Spine(1, now, tall, out double tx, out double tz);
            double most = 0; for (int i = 0; i <= 32; i++) { double h = i / 32.0; w.Spine(h, now, tall, out double sx, out double sz); sx -= tx * h; sz -= tz * h; most = Math.Max(most, Math.Sqrt(sx * sx + sz * sz) + Math.Max(1.75 * Wide(w, core, h, rope), h > .68 ? lid : h * tall < over ? dust : 0) - Mix(dust, lid, h)); }
            var amb = api.Ambient; var u = r.ShaderUniforms; var sun = u.LightPosition3D; var light = amb.BlendedAmbientColor; var glow = api.World.Calendar.SunColor; float shine = u.DropShadowIntensity * .38f; var fog = amb.BlendedFogColor; bool ours = api.ObjectCache.TryGetValue("sunbreak.cloudlight", out object asked) && asked is System.Func<float[], bool> ask && ask(cloud); double days = w.Sway(now);
            prog.Use(); prog.UniformMatrix("projectionMatrix", r.CurrentProjectionMatrix); prog.UniformMatrix("viewMatrix", r.CameraMatrixOriginf); prog.UniformMatrix("back", back.Set(r.CurrentProjectionMatrix).Mul(r.CameraMatrixOriginf).Invert().Values);
            prog.Uniform("eye", (float)(cam.X - x), (float)(cam.Y - floor), (float)(cam.Z - z)); prog.Uniform("top", (float)tx, (float)tall, (float)tz); prog.Uniform("broad", (float)(dust + most), (float)(lid + most)); prog.Uniform("tall", (float)tall); prog.Uniform("core", (float)core); prog.Uniform("turn", (float)turn); prog.Uniform("sway", (float)days); prog.Uniform("side", (float)w.Side); prog.Uniform("seed", (float)(w.Key % 7));
            prog.Uniform("lean", (float)(w.LeanX * tall), (float)(w.LeanZ * tall)); prog.Uniform("bend", (float)w.Winds(now, tall), (float)w.Waves); prog.Uniform("cone", (float)w.Cone); prog.Uniform("down", (float)w.Tip(now)); prog.Uniform("rise", (float)w.Climbs(now)); prog.Uniform("rope", (float)rope); prog.Uniform("lidUp", (float)w.Lid(now)); prog.Uniform("dustUp", (float)w.Dust(now)); prog.Uniform("wet", w.Spout ? 1f : 0f);
            prog.Uniform("place", (float)GameMath.Mod(x, Map), (float)GameMath.Mod(z, Map), (float)floor, mine ? (float)(highest + 1 - floor) : 0f); prog.Uniform("sunDir", sun.X, sun.Y, sun.Z); // Sunbreak lights its clouds in its own way, and tells how.
            float Lit(int i, float a, float f) => ours ? cloud[i] * 1.55f : .55f * a + .75f * f; float Sunny(int i, float g) => ours ? Math.Max(0, cloud[i + 3] - cloud[i]) * 1.25f : g * shine; float Haze(int i, float f) => ours ? cloud[i + 6] : f;
            prog.Uniform("lit", Lit(0, light.R, fog.R), Lit(1, light.G, fog.G), Lit(2, light.B, fog.B)); prog.Uniform("deck", Haze(0, fog.R) * .95f, Haze(1, fog.G) * .95f, Haze(2, fog.B) * .95f); prog.Uniform("sunlit", Sunny(0, glow.R), Sunny(1, glow.G), Sunny(2, glow.B)); prog.Uniform("haze", Haze(0, fog.R), Haze(1, fog.G), Haze(2, fog.B), amb.BlendedFogDensity * .35f);
            prog.BindTexture2D("depthTex", r.FrameBuffers[(int)EnumFrameBuffer.Primary].DepthTextureId, 0); if (lands != null) prog.BindTexture2D("land", lands.TextureId, 1);
            // The land in front of it is looked up in the shader. So the hull itself is drawn over everything and leaves no trace in the depth.
            RenderHull(r, hull, prog);
        }
    }
}
