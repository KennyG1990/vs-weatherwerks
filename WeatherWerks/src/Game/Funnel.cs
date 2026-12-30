using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using WeatherWerks.Air;

namespace WeatherWerks
{
    /// <summary>What a player sees, hears and feels of a tornado: the funnel from the cloud to the ground, dust or spray at its foot, the roar, and the pull.</summary>
    public sealed class Funnel : IRenderer
    {
        const int Rings = 22, Sides = 18; readonly ICoreClientAPI api; readonly Weather weather; readonly long slow, fast; readonly Twister[] list = new Twister[3]; int count; MeshData data; MeshRef mesh; LoadedTexture skin; readonly Matrixf matrix = new(); double spin; ILoadedSound roar; float loud;
        public double RenderOrder => .82; public int RenderRange => 9999;
        /// <summary>How many are in sight.</summary>
        public int Seen => count;

        public Funnel(ICoreClientAPI api, Weather weather) { this.api = api; this.weather = weather; slow = api.Event.RegisterGameTickListener(Look, 500); fast = api.Event.RegisterGameTickListener(Feel, 20); api.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "weatherwerks-funnel"); }
        public void Dispose() { api.Event.UnregisterGameTickListener(slow); api.Event.UnregisterGameTickListener(fast); api.Event.UnregisterRenderer(this, EnumRenderStage.Opaque); mesh?.Dispose(); skin?.Dispose(); roar?.Stop(); roar?.Dispose(); mesh = null; skin = null; roar = null; }

        void Look(float _) { var p = api.World.Player?.Entity?.Pos; count = p == null || !Force.Here(p) ? 0 : weather.Sky.Twisters(p.X, p.Z, weather.Now, 1200, list); if (count == 0 && roar != null && loud < .01f) { roar.Stop(); roar.Dispose(); roar = null; } }

        void Feel(float dt)
        {
            if (count == 0 && roar == null) return; var me = api.World.Player.Entity; double now = weather.Now; float want = 0;
            for (int i = 0; i < count; i++)
            {
                var w = list[i]; double p = w.Power(now); if (p <= 0) continue; w.Where(now, out double x, out double z); double far = Math.Sqrt((x - me.Pos.X) * (x - me.Pos.X) + (z - me.Pos.Z) * (z - me.Pos.Z)); want = Math.Max(want, (float)(p * Math.Pow(Math.Max(0, 1 - far / 320), 1.6) * (w.Spout ? .6 : 1)));
                if (far < w.Reach && me.Alive && me.MountedOn == null && Force.Allowed(api) > 1 && Force.Here(me.Pos) && api.World.Player.WorldData.CurrentGameMode == EnumGameMode.Survival) Tornado.Pull(api, weather, w, me, now, Math.Min(dt, .1f)); if (far < 350) Dust(w, x, z, p, dt);
            }
            if (want > 0 && roar == null) { roar = api.World.LoadSound(new SoundParams { Location = new AssetLocation("game:sounds/weather/wind-leafless.ogg"), ShouldLoop = true, RelativePosition = true, Position = new Vec3f(), DisposeOnFinish = false, Volume = 0, Pitch = .5f, SoundType = EnumSoundType.Weather }); roar?.Start(); }
            loud += (want - loud) * Math.Min(1, dt * 1.5f); roar?.SetVolume(loud);
        }

        float puff; readonly SimpleParticleProperties dust = new(1, 1, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.6f, -.02f, 1.2f, 3.4f, EnumParticleModel.Quad) { WithTerrainCollision = false, SelfPropelled = false, OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -90), SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 2.2f) };
        void Dust(Twister w, double x, double z, double p, float dt)
        {
            if ((puff += dt) < .06f) return; puff = 0; var r = api.World.Rand; var pos = new BlockPos((int)x, 0, (int)z, 0); pos.Y = api.World.BlockAccessor.GetRainMapHeightAt(pos); if (pos.Y <= 0) return; int color = w.Spout ? ColorUtil.ToRgba(150, 235, 240, 245) : ColorUtil.ToRgba(150, 96, 112, 128);
            for (int i = 0; i < 9 * p; i++)
            {
                double a = r.NextDouble() * Math.PI * 2, far = w.Core * (.5 + 1.3 * r.NextDouble()), dx = Math.Cos(a) * far, dz = Math.Sin(a) * far; float v = 9 + 5 * (float)r.NextDouble(); dust.MinQuantity = 1; dust.AddQuantity = 0; dust.Color = color; dust.MinPos.Set(x + dx, pos.Y + 1 + r.NextDouble() * 3, z + dz);
                dust.MinVelocity.Set((float)(w.Side * dz / far * v), 1 + 6 * (float)r.NextDouble(), (float)(-w.Side * dx / far * v)); api.World.SpawnParticles(dust);
            }
        }

        // ------------------------------------------------------------ the funnel

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (count == 0 || SkyView.Now == null) return; double now = weather.Now; spin += dt; var r = api.Render; var cam = api.World.Player.Entity.CameraPos; if (skin == null) Paint();
            for (int i = 0; i < count; i++)
            {
                var w = list[i]; double p = w.Power(now); if (p <= 0) continue; w.Where(now, out double x, out double z); int foot = api.World.BlockAccessor.GetRainMapHeightAt((int)x, (int)z); if (foot <= 0) foot = weather.Sea; double top = Math.Max(30, weather.Sea + SkyView.Now.Level + 12 - foot); Shape(w, p, top);
                var me = api.World.Player.Entity.Pos; var prog = r.PreparedStandardShader((int)me.X, Math.Min(api.World.BlockAccessor.MapSizeY - 2, api.World.BlockAccessor.GetRainMapHeightAt((int)me.X, (int)me.Z) + 2), (int)me.Z); prog.Tex2D = skin.TextureId; prog.FogDensityIn = api.Ambient.BlendedFogDensity * .35f; prog.AlphaTest = .02f;          // it hangs behind the rain, so it shows through it as a dark shape
                prog.NormalShaded = 0; prog.DontWarpVertices = 1; prog.ViewMatrix = r.CameraMatrixOriginf; prog.ProjectionMatrix = r.CurrentProjectionMatrix; prog.ModelMatrix = matrix.Identity().Translate(x - cam.X, foot - cam.Y, z - cam.Z).Values;
                r.GlDisableCullFace(); r.GlToggleBlend(true); r.RenderMesh(mesh); prog.AlphaTest = .05f; prog.Stop(); r.GlEnableCullFace();          // a value can only be set while the shader is on
            }
        }

        /// <summary>A hose that is narrow at the ground and wide in the cloud, that sways, and that comes down from the cloud when it is born.</summary>
        void Shape(Twister w, double p, double top)
        {
            bool fresh = data == null; data ??= new MeshData((Rings + 1) * (Sides + 1), Rings * Sides * 6, false, true, true, false); data.VerticesCount = 0; if (fresh) data.IndicesCount = 0; double down = 1 - Math.Min(1, p * 1.15), core = w.Core * (w.Spout ? .5 : .7) * (.55 + .45 * p); int shade = w.Spout ? 205 : 118;
            for (int j = 0; j <= Rings; j++)
            {
                double h = down + (1 - down) * j / Rings, thin = Math.Min(1, (h - down) * 5 + .25), r = core * (.75 + .5 * h + (w.Spout ? 2.2 : 4.2) * h * h * h * h) * thin, sx = Math.Sin(h * 2.6 + spin * .5 + w.Key % 9) * 7 * h - 9 * h * h, sz = Math.Cos(h * 2.1 + spin * .37 + w.Key % 4) * 6 * h; double fade = Math.Min(1, (1 - h) * 5) * (down > 0 ? Math.Min(1, (h - down) * 6 + .1) : 1);
                byte grey = (byte)Math.Min(255, shade * (.72 + .28 * h) + 14 * Math.Sin(h * 40 + spin * 3)); int color = ColorUtil.ToRgba((int)(238 * fade), grey, grey, (int)(grey * (w.Spout ? .97 : .94)));
                for (int i = 0; i <= Sides; i++) { double a = Math.PI * 2 * i / Sides; data.AddVertexSkipTex((float)(sx + r * Math.Cos(a)), (float)(h * top), (float)(sz + r * Math.Sin(a)), color); int n = data.VerticesCount - 1; data.Uv[n * 2] = (float)(3.0 * i / Sides + w.Side * spin * (1.7 - h)); data.Uv[n * 2 + 1] = (float)(h * top / 26 - spin * .55); }
            }
            if (fresh) { for (int j = 0; j < Rings; j++) for (int i = 0; i < Sides; i++) { int a = j * (Sides + 1) + i, b = a + Sides + 1; data.AddIndices(a, a + 1, b + 1, a, b + 1, b); } mesh = api.Render.UploadMesh(data); } else api.Render.UpdateMesh(mesh, data);
        }

        /// <summary>Streaks of cloud, made once: soft bands that run round and a little up.</summary>
        void Paint()
        {
            const int n = 64; var px = new int[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double u = x * Math.PI * 2 / n, v = y * Math.PI * 2 / n, s = .5 + .18 * Math.Sin(3 * v + u) + .14 * Math.Sin(7 * v - 2 * u + 1) + .10 * Math.Sin(13 * v + 3 * u + 2) + .08 * Math.Sin(5 * u + 2 * v); int g = (int)Math.Clamp(175 + 80 * s, 0, 255); px[y * n + x] = (int)Math.Clamp(205 + 60 * s, 0, 255) << 24 | g << 16 | g << 8 | g; }
            skin = new LoadedTexture(api, 0, n, n); api.Render.LoadOrUpdateTextureFromRgba(px, true, 0, ref skin);
        }
    }
}
