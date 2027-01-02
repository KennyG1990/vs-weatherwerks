using System; using System.Collections.Generic; using System.Linq; using System.Reflection;
using HarmonyLib; using Vintagestory.API.Client; using Vintagestory.API.Common; using Vintagestory.API.Config; using Vintagestory.API.MathTools; using Vintagestory.GameContent; using WeatherWerks; using WeatherWerks.Air;

/// <summary>What the player's side can be asked.</summary>
/// <summary>What the mod itself does on the player's side in each frame: everything that it draws and all its listeners, timed one by one.</summary>
static class Mine
{
    static readonly Dictionary<string, (double sum, double most, int n)> all = new(); static bool done;
    public static void Patch(Harmony h)
    {
        if (done) return; done = true; foreach (var t in typeof(SkyView).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract)) foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            var p = m.GetParameters(); if (m.Name.Contains('<') || m.Name.StartsWith("set_") || m.IsAbstract || m.ReturnType != typeof(void) || !(m.Name == "OnRenderFrame" || p.Length == 1 && p[0].ParameterType == typeof(float))) continue;
            h.Patch(m, new HarmonyMethod(typeof(Mine), nameof(In)), new HarmonyMethod(typeof(Mine), nameof(Out)));
        }
    }
    static void In(out long __state) => __state = System.Diagnostics.Stopwatch.GetTimestamp();
    static void Out(long __state, MethodBase __originalMethod) { double ms = System.Diagnostics.Stopwatch.GetElapsedTime(__state).TotalMilliseconds; string k = (Environment.CurrentManagedThreadId == main || main == 0 ? "" : "server ") + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name; lock (all) { all.TryGetValue(k, out var a); all[k] = (a.sum + ms, Math.Max(a.most, ms), a.n + 1); } }
    static int main; public static void Clear() { main = Environment.CurrentManagedThreadId; lock (all) all.Clear(); rubbish = GC.GetTotalPauseDuration().TotalMilliseconds; full = GC.CollectionCount(2); }
    static double rubbish; static int full;
    static double Of(bool server, int n) => all.Where(a => a.Key.StartsWith("server ") == server).Sum(a => a.Value.sum) / n;
    public static string Say(int frames) { lock (all) return $"{Of(false, frames):0.000} ms a frame, on the server {Of(true, 1):0.0} ms in all; the whole game stood still for {GC.GetTotalPauseDuration().TotalMilliseconds - rubbish:0} ms to clear memory, {GC.CollectionCount(2) - full} times all of it" + string.Concat(all.OrderByDescending(a => a.Value.sum).Take(8).Select(a => $"; {a.Key} {a.Value.sum / frames:0.0000} a frame, {a.Value.most:0.00} at most, {a.Value.n} times")); }
}

public sealed partial class Robot
{
    sealed class Watch : IRenderer { readonly System.Diagnostics.Stopwatch at = System.Diagnostics.Stopwatch.StartNew(); double was; public readonly List<double> Times = new(); public double RenderOrder => 0; public int RenderRange => 9999; public void Dispose() { } public void OnRenderFrame(float dt, EnumRenderStage stage) { double now = at.Elapsed.TotalMilliseconds; Times.Add(now - was); was = now; } }
    static readonly Dictionary<Type, object> skies = new();
    static void Saw(object r) { lock (skies) skies[r.GetType()] = r; }
    void Tell(bool? ok, string s) => capi.Logger.Notification("[wt] " + (ok == null ? "" : ok.Value ? "PASS " : "FAIL ") + s);

    void ClientMore(ICoreClientAPI api)
    {
        var words = api.ChatCommands.Parsers; void Command(string name, Action<string> does) => api.ChatCommands.Create(name).WithArgs(words.OptionalAll("what")).HandleWith(a => { try { does((string)a[0] ?? ""); } catch (Exception e) { Tell(false, name + " broke off: " + e); } return TextCommandResult.Success(); });
        var h = new Harmony("weatherrobot-client"); foreach (var m in typeof(SkyView).GetMethods().Where(m => m.Name == "Drift")) h.Patch(m, prefix: new HarmonyMethod(typeof(Robot).GetMethod(nameof(Saw), BindingFlags.Static | BindingFlags.NonPublic)) { }); api.Event.LeaveWorld += () => { h.UnpatchAll("weatherrobot-client"); skies.Clear(); };
        Command("wtpage", code => { api.LinkProtocols["handbook"].Invoke(new LinkTextComponent("handbook://" + code)); Tell(null, "PAGE " + code); });
        // How long frames take where the player stands, for as many seconds as asked, with nothing holding the picture back.
        Command("wtframes", what =>
        {
            var a = what.Split(' ', StringSplitOptions.RemoveEmptyEntries); string name = a.Length > 0 ? a[0] : "here"; int secs = a.Length > 1 ? int.Parse(a[1]) : 8; api.Settings.Int["maxFps"] = 241; api.Settings.Int["vsyncMode"] = 0; var watch = new Watch(); Mine.Patch(h); api.Event.RegisterCallback(_ =>
            {
                Mine.Clear(); api.Event.RegisterRenderer(watch, EnumRenderStage.Before, "weatherrobot-frames"); api.Event.RegisterCallback(_ =>
                {
                    api.Event.UnregisterRenderer(watch, EnumRenderStage.Before); var t = watch.Times.Skip(1).OrderBy(v => v).ToArray(); if (t.Length < 20) { Tell(false, $"FRAMES {name}: only {t.Length} frames"); return; }
                    double mean = t.Average(), worst = t.Skip(t.Length * 99 / 100).Average(); Tell(null, $"FRAMES {name}: {N(1000 / mean, "0")} a second, {N(mean, "0.0")} ms on average, {N(t[t.Length / 2], "0.0")} in the middle, {N(worst, "0.0")} for the slowest hundredth, {N(t[^1], "0.0")} at most, {t.Length} frames, {api.World.LoadedEntities.Count} beings"); Tell(null, $"MINE {name}: " + Mine.Say(t.Length));
                }, secs * 1000);
            }, 500);
        });
        // Bars, map and hands out of the picture, or back.
        Command("wthud", _ => { api.Settings.Bool["immersiveFpMode"] = false; api.Input.GetHotKeyByCode("togglehud")?.Handler(null); });
        Command("wtclose", _ => { foreach (var g in api.Gui.OpenedGuis.ToArray()) if (g.DialogType == EnumDialogType.Dialog) g.TryClose(); });
        // How far the clouds go in ten seconds, against the wind that blows up there.
        Command("wtdrift", _ =>
        {
            (double x, double z) Where(object r) { var t = r.GetType(); object s = AccessTools.Field(t, "mainThreadState").GetValue(r); double F(object o, string n) => Convert.ToDouble(AccessTools.Field(o.GetType(), n).GetValue(o)); double size = Weather.Client.Game.CloudTileSize; return (F(s, "WindTileOffsetX") * size + F(r, "windOffsetX"), F(s, "WindTileOffsetZ") * size + F(r, "windOffsetZ")); }
            var was = skies.ToDictionary(k => k.Key, k => Where(k.Value)); api.Event.RegisterCallback(_ =>
            {
                var p = api.World.Player.Entity.Pos; var w = Weather.Client; w.Sky.Wind(w.Mass(p.X, p.Z, w.Now), w.Now, SkyView.Now.Level, 0, out double e, out double s);
                foreach (var (t, r) in skies.ToArray()) { if ((t.Name == "CloudRendererMap") != (api.Settings.Int.Get("cloudRenderMode", 0) == 1)) continue; var (x, z) = Where(r); double dx = (x - was[t].x) / 10, dz = (z - was[t].z) / 10, v = Math.Sqrt(dx * dx + dz * dz), wind = Math.Sqrt(e * e + s * s), cos = (dx * e + dz * s) / v / wind; Tell(v > .05 && cos > .95, $"DRIFT {t.Name}: {N(dx, "0.00")} east {N(dz, "0.00")} south, blocks a second, {N(Math.Acos(Math.Clamp(cos, -1, 1)) * 180 / Math.PI, "0")} degrees from the wind up there of {N(e)} east {N(s)} south m/s"); }
                Tell(null, "DONE drift");
            }, 10000);
        });
        // What the instruments nearby say to somebody who looks at them.
        Command("wtread", _ =>
        {
            var at = api.World.Player.Entity.Pos.AsBlockPos; int n = 0; api.World.BlockAccessor.WalkBlocks(at.AddCopy(-8, -4, -8), at.AddCopy(8, 6, 8), (b, x, y, z) => { if (b is not BlockInstrument) return; n++; var p = new BlockPos(x, y, z, 0); Tell(null, $"READS {b.Code.Path}: {b.GetPlacedBlockName(api.World, p)}: {b.GetPlacedBlockInfo(api.World, p, api.World.Player).Trim().Replace("\n", " | ").Replace("\r", "")}"); });
            Tell(n == 7, $"{n} instruments can be read");
        });
        // The same strength from four sides moves plants and water by the same numbers, and plants lean to where the wind goes.
        Command("wtsway", _ => { var u = api.Render.ShaderUniforms; var v = GlobalConstants.CurrentSurfaceWindSpeedClient; Tell(null, $"SWAY strength {N(u.WindSpeed, "0.00")} water {N(u.WaterWaveIntensity, "0.00")}, wind {N(v.X, "0.00")} east {N(v.Z, "0.00")} south, plants lean {N(SkyView.Now.LeanX, "0.00")} east {N(SkyView.Now.LeanZ, "0.00")} south, fog {N(u.FlagFogDensity, "0.000")} light {N(u.DropShadowIntensity, "0.00")}"); });
        Command("wtwords", _ => { var bad = new[] { "game:tabname-weatherwerks", "worldattribute-weatherwerksClimate", "worldattribute-weatherwerksClimate-desc" }.Where(k => !Lang.HasTranslation(k)).ToArray(); Tell(bad.Length == 0, "WORDS " + (bad.Length == 0 ? "are all there" : "missing: " + string.Join(", ", bad))); });
        // What other mods are told about the sky is what this one shows.
        Command("wtshared", _ =>
        {
            var p = api.World.Player.Entity.Pos; var w = Weather.Client; var o = new float[14]; bool ok = api.ObjectCache.TryGetValue("weatherwerks.sky", out object f) && f is System.Func<double, double, float[], bool> ask && ask(p.X, p.Z, o); var c = w.Cover(p.X, p.Z, w.Now, api.World.BlockAccessor.GetClimateAt(p.AsBlockPos, EnumGetClimateMode.WorldGenValues).Rainfall);
            Tell(ok && Math.Abs(o[0] - c.Deck) < .06 && Math.Abs(o[4] - c.Rain) < .06 && o[6] >= 40 && o[12] >= o[6] && o[12] < o[6] + 410, $"SHARED sky: deck {N(o[0], "0.00")} veil {N(o[1], "0.00")} heaps {N(o[2], "0.00")} tower {N(o[3], "0.00")} rain {N(o[4], "0.00")} thunder {N(o[5], "0.00")}, clouds {N(o[6], "0")} to {N(o[12], "0")} above the sea, the fog of the cloud from {N(SkyView.Now.Level, "0")}, drift {N(o[7])} east {N(o[8])} south; here deck {N(c.Deck, "0.00")} rain {N(c.Rain, "0.00")}");
        });
        // How far one can see before nine tenths are haze. In the cloud and in fog it may be short, everywhere else not.
        // What the player's own computer lets fall here now.
        Command("wtfalls", _ => { var p = api.World.Player.Entity.Pos; var c = Weather.Client; double here = c.Hail(p.X, p.Z), seen = (double)typeof(SkyView).GetField("hail", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(SkyView.Now); var kind = ((WeatherSystemClient)c.Game).BlendedWeatherData.BlendedPrecType; Tell(here > .3 == (kind == EnumPrecipitationType.Hail), $"FALLS {kind}, hail {N(here, "0.00")}, in the picture {N(seen, "0.00")}"); });
        Command("wtsight", _ => { var p = api.World.Player.Entity.Pos; double far = Math.Log(10) / Math.Max(1e-6, api.Ambient.BlendedFogDensity), up = p.Y - Weather.Client.Sea; Tell(far > 200 || api.Ambient.BlendedFlatFogDensity < -.02 || up > SkyView.Now.Level - 5, $"SIGHT {N(far, "0")} blocks, clouds {N(SkyView.Now.Level - up, "0")} above the player, flat fog {N(api.Ambient.BlendedFlatFogDensity, "0.000")}"); });
        Command("wtbreathe", q => { Breathe(api, Weather.Client.Creatures, Cold(q.Split(' ', StringSplitOptions.RemoveEmptyEntries), api.World.Player.Entity.Pos)); Tell(null, "BREATHES " + q); });
        // Both changed lines of the shaders are in what the graphics card got.
        Command("wtshaders", _ => { var all = Enum.GetValues<EnumShaderProgram>().Select(e => { try { return api.Shader.GetProgram((int)e); } catch { return null; } }).Where(s => s?.VertexShader?.Code != null).ToArray(); int lean = all.Count(s => s.VertexShader.Code.Contains("weatherLean")), rain = all.Count(s => s.VertexShader.Code.Contains("mat3(modelViewMatrix) * -normalize")); Tell(lean > 3 && rain == 1 && all.All(s => !s.LoadError), $"SHADERS {all.Length} loaded, plants lean in {lean}, rain follows its way in {rain}"); });
    }
}
