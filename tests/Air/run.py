"""Checks the air model without the game, in seconds. Usage: run.py [low large year damp land climate typhoon spells signs twister gales far cost calibrate maps skies], nothing for all checks. Four parts run side by side, two with THREADS=2 when the computer is full, the cost alone at the end."""
import hashlib, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
T = Path(__file__).resolve().parent; REPO = T.parents[1]; W = REPO / "run/air"; W.mkdir(parents=True, exist_ok=True); EXE = W / "out/air.exe"; MAPS = W / "maps"; sys.path.insert(0, str(REPO / "tools")); import scratch
def build():
    files = sorted([*(REPO / "WeatherWerks/src/Air").glob("*.cs"), *(T / "src").glob("*.cs"), T / "air.csproj.txt"]); mark = hashlib.sha256(b"".join(f.read_bytes() for f in files)).hexdigest(); seen = W / "built.txt"
    if EXE.exists() and seen.exists() and seen.read_text() == mark: return
    (W / "air.csproj").write_text((T / "air.csproj.txt").read_text().replace("SRC", (REPO / "WeatherWerks/src/Air").as_posix()).replace("TESTS", (T / "src").as_posix()))
    scratch.folder(); b = subprocess.run(["dotnet", "build", str(W), "-c", "Release", "-o", str(W / "out"), "--nologo", "-v", "q", "-p:UseSharedCompilation=false", "-nodeReuse:false"], capture_output=True, text=True)
    if b.returncode: sys.exit("\n".join(sorted({l.strip()[:300] for l in b.stdout.splitlines() if "error" in l})))
    seen.write_text(mark)
build(); parts = sys.argv[1:] or ["low", "large", "year", "damp", "land", "climate", "typhoon", "spells", "signs", "twister", "gales", "far", "cost"]; bad = 0
if "calibrate" in parts:
    subprocess.run([str(EXE), "calibrate", str(MAPS)], check=True); (REPO / "WeatherWerks/src/Air/RainTable.cs").write_text((MAPS / "RainTable.cs").read_text()); parts.remove("calibrate"); parts and build()
if "maps" in parts: subprocess.run([str(EXE), "maps", str(MAPS)], check=True); subprocess.run([sys.executable, str(T / "draw.py"), str(MAPS)], check=True); parts.remove("maps")
if "skies" in parts: subprocess.run([str(EXE), "skies", str(MAPS)], check=True); subprocess.run([sys.executable, str(T / "draw.py"), str(MAPS), "skies"], check=True); parts.remove("skies")
for group in ([p for p in parts if p != "cost"], [p for p in parts if p == "cost"]):
    with ThreadPoolExecutor(2 if os.environ.get("THREADS") == "2" else 4) as pool:
        for r in pool.map(lambda p: subprocess.run([str(EXE), p, str(MAPS)], stdout=subprocess.PIPE, text=True), group): print(r.stdout.rstrip()); bad |= r.returncode
sys.exit(bad)
