"""Offline regression checks for #87: Tornado nearest-3 selection, door multiblock resolution, and Funnel GL CullFace restoration."""
import os, subprocess, sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "tools"))
import build

W = REPO / "run/tornado87"
W.mkdir(parents=True, exist_ok=True)
build.build(robot=False)
WW_DLL = REPO / "run/build/WeatherWerks/out/WeatherWerks.dll"

PROGRAM = r"""
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using WeatherWerks;
using WeatherWerks.Air;

class FakeAccessor : DispatchProxy
{
    public readonly Dictionary<(int, int, int), Block> Blocks = new();
    public readonly Block Air = new() { BlockId = 0, Code = new AssetLocation("game:air") };
    protected override object Invoke(MethodInfo target, object[] args)
    {
        if (target.Name == "GetBlock" && args.Length >= 1 && args[0] is BlockPos p)
            return Blocks.TryGetValue((p.X, p.Y, p.Z), out var b) ? b : Air;
        return target.ReturnType.IsValueType && target.ReturnType != typeof(void) ? Activator.CreateInstance(target.ReturnType) : null;
    }
}

class FakeShader : DispatchProxy
{
    public bool Active = true;
    public int Stops;
    protected override object Invoke(MethodInfo target, object[] args)
    {
        if (target.Name == "Stop") { Active = false; Stops++; return null; }
        return target.ReturnType.IsValueType && target.ReturnType != typeof(void) ? Activator.CreateInstance(target.ReturnType) : null;
    }
}

class FakeRender : DispatchProxy
{
    public bool CullFace = true;
    public bool DepthTest = true;
    public bool DepthMask = true;
    public bool Blend = false;
    public bool ThrowOnMesh;
    public bool CullDuringDraw;
    public bool DepthTestDuringDraw;
    public bool DepthMaskDuringDraw;
    public IShaderProgram ActiveShader;
    protected override object Invoke(MethodInfo target, object[] args)
    {
        switch (target.Name)
        {
            case "GlEnableCullFace": CullFace = true; return null;
            case "GlDisableCullFace": CullFace = false; return null;
            case "GLEnableDepthTest": DepthTest = true; return null;
            case "GLDisableDepthTest": DepthTest = false; return null;
            case "GLDepthMask": DepthMask = (bool)args[0]; return null;
            case "GlToggleBlend": Blend = (bool)args[0]; return null;
            case "get_CurrentActiveShader": return ActiveShader;
            case "RenderMesh":
                CullDuringDraw = CullFace; DepthTestDuringDraw = DepthTest; DepthMaskDuringDraw = DepthMask;
                if (ThrowOnMesh) throw new InvalidOperationException("simulated mesh draw fault");
                return null;
        }
        return target.ReturnType.IsValueType && target.ReturnType != typeof(void) ? Activator.CreateInstance(target.ReturnType) : null;
    }
}

static class Program
{
    static int Main(string[] args)
    {
        var dirs = args;
        AssemblyLoadContext.Default.Resolving += (_, name) =>
        {
            foreach (var dir in dirs)
            {
                var p = Path.Combine(dir, name.Name + ".dll");
                if (File.Exists(p)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(p);
            }
            return null;
        };
        return Tests.Run();
    }
}

static class Tests
{
    static int bad;
    static void Check(bool ok, string label) { Console.WriteLine((ok ? "PASS " : "FAIL ") + label); if (!ok) bad++; }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static int Run()
    {
        // 1. Nearest 3 of 4 tornadoes kept in ascending distance order.
        var buf = new Twister[3];
        Span<double> d2 = stackalloc double[3];
        int n = 0;
        foreach (var (id, dist) in new[] { (1L, 1100.0), (2L, 640.0), (3L, 280.0), (4L, 45.0) })
            n = Sky.KeepNearest(new Twister { Id = id }, dist * dist, buf, d2, n);
        Check(n == 3 && buf[0].Id == 4 && buf[1].Id == 3 && buf[2].Id == 2,
            $"nearest 3 of 4 kept in order: [{buf[0].Id}, {buf[1].Id}, {buf[2].Id}]");

        // 2. Tornado.ResolveBlock resolves BlockMultiblock upper half of a 2-tall door and 3-tall gate to its control block.
        var baProxy = DispatchProxy.Create<IBlockAccessor, FakeAccessor>();
        var ba = (FakeAccessor)(object)baProxy;
        var door = new Block { BlockId = 10, Code = new AssetLocation("game:door-solid-oak") };
        var gate = new Block { BlockId = 11, Code = new AssetLocation("game:door-1x3gate-oak") };
        var bed = new Block { BlockId = 12, Code = new AssetLocation("game:bed-wood-head-north") };
        var mbDoor = new BlockMultiblock { BlockId = 20, Code = new AssetLocation("game:multiblock-monolithic-0-p1-0"), Offset = new Vec3i(0, 1, 0), OffsetInv = new Vec3i(0, -1, 0) };
        var mbGate = new BlockMultiblock { BlockId = 21, Code = new AssetLocation("game:multiblock-monolithic-0-p2-0"), Offset = new Vec3i(0, 2, 0), OffsetInv = new Vec3i(0, -2, 0) };
        var mbBed = new BlockMultiblock { BlockId = 22, Code = new AssetLocation("game:multiblock-monolithic-p1-0-0"), Offset = new Vec3i(1, 0, 0), OffsetInv = new Vec3i(-1, 0, 0) };
        ba.Blocks[(5, 10, 5)] = door; ba.Blocks[(5, 11, 5)] = mbDoor;
        ba.Blocks[(8, 10, 5)] = gate; ba.Blocks[(8, 12, 5)] = mbGate;
        ba.Blocks[(12, 10, 5)] = bed; ba.Blocks[(13, 10, 5)] = mbBed;

        var pos = new BlockPos(5, 11, 5, 0);
        var gotDoor = Tornado.ResolveBlock(baProxy, pos);
        Check(gotDoor == door && pos.X == 5 && pos.Y == 10 && pos.Z == 5 && Tornado.House(gotDoor) == 56,
            $"2-tall door upper multiblock resolves to control block at ({pos.X},{pos.Y},{pos.Z}) hold={Tornado.House(gotDoor)}");

        pos.Set(8, 12, 5);
        var gotGate = Tornado.ResolveBlock(baProxy, pos);
        Check(gotGate == gate && pos.X == 8 && pos.Y == 10 && pos.Z == 5 && Tornado.House(gotGate) == 56,
            $"3-tall gate upper multiblock resolves to control block at ({pos.X},{pos.Y},{pos.Z}) hold={Tornado.House(gotGate)}");

        pos.Set(13, 10, 5);
        var gotBed = Tornado.ResolveBlock(baProxy, pos);
        Check(gotBed == bed && Tornado.House(gotBed) == 0,
            $"non-door multiblock resolves to non-house block hold={Tornado.House(gotBed)}");

        // 3. Funnel.RenderHull restores back-face culling (CullFace == true), depth test, depth mask, and stops shader on both normal and throwing paths.
        var rProxy = DispatchProxy.Create<IRenderAPI, FakeRender>();
        var r = (FakeRender)(object)rProxy;
        var sProxy = DispatchProxy.Create<IShaderProgram, FakeShader>();
        var s = (FakeShader)(object)sProxy;
        r.ActiveShader = sProxy;
        Funnel.RenderHull(rProxy, null, sProxy);
        Check(r.CullDuringDraw && !r.DepthTestDuringDraw && !r.DepthMaskDuringDraw && r.CullFace && r.DepthTest && r.DepthMask && !s.Active,
            $"RenderHull normal draw keeps back faces hidden after draw (cull={r.CullFace}, depthTest={r.DepthTest}, depthMask={r.DepthMask}, shaderActive={s.Active})");

        r.CullFace = false; r.DepthTest = false; r.DepthMask = false; s.Active = true; r.ThrowOnMesh = true;
        bool threw = false;
        try { Funnel.RenderHull(rProxy, null, sProxy); } catch (InvalidOperationException) { threw = true; }
        Check(threw && r.CullFace && r.DepthTest && r.DepthMask && !s.Active,
            $"RenderHull throwing draw still restores GL state (threw={threw}, cull={r.CullFace}, depthTest={r.DepthTest}, depthMask={r.DepthMask}, shaderActive={s.Active})");

        r.CullFace = false; r.DepthTest = false; r.DepthMask = false; s.Active = true; r.ActiveShader = sProxy;
        Funnel.RestoreState(rProxy, sProxy);
        Check(r.CullFace && r.DepthTest && r.DepthMask && !s.Active,
            $"RestoreState hides back faces and restores depth state (cull={r.CullFace}, depthTest={r.DepthTest}, depthMask={r.DepthMask}, shaderActive={s.Active})");

        Console.WriteLine(bad == 0 ? "ALL PASS" : $"{bad} FAILED");
        return bad == 0 ? 0 : 1;
    }
}
"""

(W / "Program.cs").write_text(PROGRAM.strip() + "\n", "utf-8")
refs = "".join(f'<Reference Include="{r}" Private="false" />' for r in (*build.REFS, WW_DLL))
(W / "tornado87.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>disable</Nullable>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="Program.cs" />
    {refs}
  </ItemGroup>
</Project>
""", "utf-8")

b = subprocess.run(["dotnet", "build", str(W), "-c", "Release", "-o", str(W / "out"), "--nologo", "-v:q", "-warnaserror", "-p:UseSharedCompilation=false", "-nodeReuse:false"], capture_output=True, text=True)
if b.returncode:
    sys.exit("tornado87 test build failed:\n" + b.stdout + b.stderr)
r = subprocess.run(["dotnet", str(W / "out/tornado87.dll"), str(WW_DLL.parent), str(build.G), str(build.G / "Mods"), str(build.G / "Lib")], capture_output=True, text=True)
print(r.stdout.rstrip())
if r.stderr.strip():
    print(r.stderr.rstrip(), file=sys.stderr)
sys.exit(r.returncode)
