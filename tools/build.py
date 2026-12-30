"""Builds the mod against the installed game and packs run/dist/weatherwerks.zip. With --robot also the test mod, into run/test, never into the package. Only what changed is built."""
import hashlib, json, os, subprocess, sys, zipfile
from pathlib import Path
import scratch
REPO = Path(__file__).resolve().parents[1]; G = Path(os.environ.get("VINTAGE_STORY") or Path(os.environ["APPDATA"]) / "Vintagestory"); W = REPO / "run/build"; MOD = REPO / "WeatherWerks"
REFS = [G / n for n in ("VintagestoryAPI.dll", "VintagestoryLib.dll", "Mods/VSEssentials.dll", "Mods/VSSurvivalMod.dll", "Mods/VSCreativeMod.dll", "Lib/0Harmony.dll", "Lib/protobuf-net.dll", "Lib/cairo-sharp.dll", "Lib/Newtonsoft.Json.dll")]
def compile(name, src, refs, version):
    d = W / name; d.mkdir(parents=True, exist_ok=True); dll = d / "out" / f"{name}.dll"; files = sorted(src.rglob("*.cs"))
    mark = hashlib.sha256(b"".join(f.as_posix().encode() + f.read_bytes() for f in files) + version.encode() + b"".join(f"{r}{r.stat().st_size}{r.stat().st_mtime_ns}".encode() for r in refs)).hexdigest(); seen = d / "built.txt"
    if dll.exists() and seen.exists() and seen.read_text() == mark: return dll
    number = version.partition("-")[0] + ".0"
    (d / f"{name}.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>disable</ImplicitUsings><Nullable>disable</Nullable><AssemblyName>{name}</AssemblyName>
<AssemblyVersion>{number}</AssemblyVersion><FileVersion>{number}</FileVersion><InformationalVersion>{version}</InformationalVersion><IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>
<EnableDefaultCompileItems>false</EnableDefaultCompileItems><AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath><GenerateDependencyFile>false</GenerateDependencyFile><DebugType>none</DebugType><PathMap>{REPO}=/src</PathMap></PropertyGroup>
<ItemGroup><Compile Include="{src}/**/*.cs" />{"".join(f'<Reference Include="{r}" Private="false" />' for r in refs)}</ItemGroup></Project>""", "utf-8")
    scratch.folder(); b = subprocess.run(["dotnet", "build", str(d), "-c", "Release", "-o", str(d / "out"), "--nologo", "-v", "q", "-warnaserror", "-p:UseSharedCompilation=false", "-nodeReuse:false"], capture_output=True, text=True)
    if b.returncode: sys.exit(f"{name} does not build:\n" + "\n".join(sorted({l.strip()[:300] for l in b.stdout.splitlines() if "error" in l})))
    seen.write_text(mark); return dll
def pack(to, dll, root, more=()):
    to.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(to, "w", zipfile.ZIP_DEFLATED) as z:
        z.write(dll, dll.name)
        for f in ("modinfo.json", "modicon.png", "worldconfig.json"):
            if (root / f).exists(): z.write(root / f, f)
        for f in more: z.write(f, f.name + ".txt" if f.name == "LICENSE" else f.name)
        for f in sorted((root / "assets").rglob("*")):
            if f.is_file(): z.write(f, f.relative_to(root).as_posix())
    return to
def build(robot=False):
    v = json.loads((MOD / "modinfo.json").read_text("utf-8"))["version"]; dll = compile("WeatherWerks", MOD / "src", REFS, v); out = [pack(REPO / "run/dist/weatherwerks.zip", dll, MOD, [REPO / "LICENSE"])]
    if robot: r = REPO / "tests/Robot"; out.append(pack(REPO / "run/test/weatherrobot.zip", compile("WeatherRobot", r / "src", [*REFS, dll], "0.0.1"), r))
    return out
if __name__ == "__main__": print(*(f"built {p.relative_to(REPO).as_posix()} {p.stat().st_size // 1024} KB" for p in build("--robot" in sys.argv)), sep="\n")
