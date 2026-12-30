using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using static WeatherWerks.Air.Sums;

namespace WeatherWerks
{
    /// <summary>The ring around the sun or a bright moon in a high veil of ice, 22 degrees wide as outdoors, reddish inside and pale outside. Only drawn when it is there.</summary>
    public sealed class Halo : IRenderer
    {
        const int Parts = 72; static readonly (double At, int R, int G, int B, double Seen)[] bands = { (20.6, 255, 235, 220, 0), (21.7, 255, 205, 175, .8), (22.6, 255, 246, 232, 1), (24.2, 226, 238, 255, .45), (28.5, 226, 238, 255, 0) };
        readonly ICoreClientAPI api; readonly MeshRef mesh; LoadedTexture white; readonly float[] matrix = Mat4f.Create();
        // After Sunbreak has drawn its sky a second time, behind the land.
        public double RenderOrder => .39; public int RenderRange => 9999;
        /// <summary>How clear it stands around the sun and around the moon.</summary>
        public float Sun { get; private set; } public float Moon { get; private set; }

        public Halo(ICoreClientAPI api)
        {
            this.api = api; var m = new MeshData(bands.Length * (Parts + 1), (bands.Length - 1) * Parts * 6, false, true, true, false);
            for (int b = 0; b < bands.Length; b++) for (int i = 0; i <= Parts; i++) { double a = Math.PI * 2 * i / Parts, r = Math.Tan(bands[b].At * Math.PI / 180); m.AddVertexSkipTex((float)(r * Math.Cos(a)), (float)(r * Math.Sin(a)), 1, ColorUtil.ToRgba((int)(255 * bands[b].Seen), bands[b].B, bands[b].G, bands[b].R)); }
            for (int b = 0; b < bands.Length - 1; b++) for (int i = 0; i < Parts; i++) { int p = b * (Parts + 1) + i, q = p + Parts + 1; m.AddIndices(p, p + 1, q + 1, p, q + 1, q); }
            mesh = api.Render.UploadMesh(m); white = new LoadedTexture(api, 0, 1, 1); api.Render.LoadOrUpdateTextureFromRgba(new[] { -1 }, false, 0, ref white); api.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "weatherwerks-halo");
        }
        public void Dispose() { api.Event.UnregisterRenderer(this, EnumRenderStage.Opaque); mesh.Dispose(); white?.Dispose(); white = null; }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            double ring = SkyView.Now?.Ring ?? 0; var c = api.World.Calendar; if (ring < .02 || white == null) { Sun = Moon = 0; return; } var sun = c.SunPositionNormalized; var moon = c.MoonPosition.Clone().Normalize();
            Sun = (float)(ring * Step(sun.Y, 0, .22)); Moon = (float)(ring * Step(moon.Y, .05, .3) * Step(-sun.Y, .02, .2) * Step(c.MoonPhaseBrightness, .45, .9)); if (Sun > .02f) Draw(sun, .5f * Sun); if (Moon > .02f) Draw(moon, .22f * Moon);
        }

        void Draw(Vec3f to, float seen)
        {
            // As far out as the land is drawn, so that hills stand in front of it.
            float far = Math.Max(120, .92f * api.Settings.Int["viewDistance"]); var side = new Vec3f(to.Z, 0, -to.X); if (side.Length() < .01f) side.Set(1, 0, 0); side.Normalize(); var up = to.Cross(side);
            for (int i = 0; i < 3; i++) { matrix[i] = side[i] * far; matrix[4 + i] = up[i] * far; matrix[8 + i] = to[i] * far; matrix[12 + i] = 0; } matrix[15] = 1;
            var r = api.Render; var me = api.World.Player.Entity.Pos.AsBlockPos; var prog = r.PreparedStandardShader(me.X, me.Y, me.Z); prog.Tex2D = white.TextureId; prog.RgbaLightIn = new Vec4f(1, 1, 1, 1); prog.RgbaAmbientIn = new Vec3f(1, 1, 1); prog.RgbaTint = new Vec4f(1, 1, 1, seen); prog.FogDensityIn = 0; prog.FogMinIn = 0; prog.NormalShaded = 0; prog.ExtraGlow = 0; prog.AlphaTest = 0; prog.DontWarpVertices = 1; prog.ViewMatrix = r.CameraMatrixOriginf; prog.ProjectionMatrix = r.CurrentProjectionMatrix; prog.ModelMatrix = matrix; prog.Uniform("viewDistance", 9999f);          // or the far part fades away with the land; the game sets it anew each time
            r.GlDisableCullFace(); r.GlToggleBlend(true); r.GLDepthMask(false); r.RenderMesh(mesh); r.GLDepthMask(true); prog.RgbaTint = ColorUtil.WhiteArgbVec; prog.AlphaTest = .05f; prog.Stop(); r.GlEnableCullFace();
        }
    }
}
