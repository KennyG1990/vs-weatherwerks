"""All checks that need no picture: the air model alone, then the mod in throwaway servers, two at a time, or one with ONE=1 when the computer is full. Usage: run.py, or run.py with parts of server.py. Reports go to run/reports."""
import os, subprocess, sys, time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
T = Path(__file__).resolve().parent; REPO = T.parent; R = REPO / "run/reports"; R.mkdir(parents=True, exist_ok=True); sys.path.insert(0, str(REPO / "tools")); import build
PARTS = ["low", "land", "climate", "dice", "oldland", "year", "deep", "beasts", "airs", "cost", "without", "hills", "balance", "ships", "storms", "together"]
def one(name):
    t = time.time(); cmd = [sys.executable, str(T / "Air/run.py")] if name == "air" else [sys.executable, str(T / "server.py"), name]; r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace"); text = (r.stdout + r.stderr).replace("\0", ""); (R / f"{name}.txt").write_text(text, "utf-8")
    print(f"{'PASS' if r.returncode == 0 else 'FAIL'} {name}: {text.count('PASS ')} checks, {time.time() - t:.0f} s", *[l[:400] for l in text.splitlines() if l.startswith(("FAIL", "LOG"))], sep="\n  ", flush=True); return r.returncode
build.build(robot=True); parts = sys.argv[1:]; bad = 0
if not parts: bad += one("air")
with ThreadPoolExecutor(1 if os.environ.get("ONE") else 2) as pool: bad += sum(map(bool, pool.map(one, parts or PARTS)))
print("ALL PASS" if not bad else f"{bad} PARTS FAILED"); sys.exit(bool(bad))
