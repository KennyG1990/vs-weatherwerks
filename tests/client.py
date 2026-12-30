"""Pictures and checks in the real client, in a throwaway world. Uses the headless editor of the vs-live repository beside this one. Take the `game` lock first. Usage: client.py trial ... Pictures go to run/test/client-*/shots."""
import importlib.util, json, os, re, shutil, subprocess, sys, time, uuid
from pathlib import Path
REPO = Path(__file__).resolve().parents[1]; T = REPO / "run/test"; ROOT = REPO.parent / "vs-live"; sys.path.insert(0, str(REPO / "tools")); sys.dont_write_bytecode = True; import build
os.environ["VSLIVE_API_PORT"] = "47810"; sys.path.insert(0, str(ROOT / "scripts/harness/hotload8")); import test as h
spec = importlib.util.spec_from_file_location("cb1", ROOT / "scripts/harness/crossbow1/test.py"); cb1 = importlib.util.module_from_spec(spec); spec.loader.exec_module(cb1)
mods = build.build(robot=True); assert not h.repo_processes("VsLive.Editor", "VsLive.Engine"), "an editor of that repository is already running"
tag = uuid.uuid4().hex[:6]; run = T / f"client-{tag}"; (run / "data/Mods").mkdir(parents=True); shots = run / "shots"; shots.mkdir(); [shutil.copyfile(m, run / "data/Mods" / m.name) for m in [*mods, *map(Path, filter(None, os.environ.get("MORE", "").split(";")))]]
blank = run / "blank"; (blank / "assets/weatherblank/lang").mkdir(parents=True); (blank / "assets/weatherblank/lang/en.json").write_text("{}"); (blank / "modinfo.json").write_text(json.dumps(dict(type="content", modid="weatherblank", name="Blank", version="0.0.1", dependencies={"game": "1.22.0"})))
env = os.environ.copy(); env.update(VSLIVE_DATA_PATH=str(run / "data"), VSLIVE_PREFS_PATH=str(run / "prefs.json"), VSLIVE_MCP_AGENTS_PATH=str(run / "agents.json"), VSLIVE_LAYOUT_PROFILE="weather-" + tag, VSLIVE_MUTE="1", VSLIVE_HEADLESS="1", VSLIVE_SCRUB_SIGNIN="1", VSLIVE_PLAYSTYLE="surviveandbuild")
[env.pop(k, None) for k in ("VSLIVE_TEST_WORLD", "VSLIVE_MCP_TOKEN")]
for k in ("VSLIVE_DATA_PATH", "VSLIVE_PREFS_PATH", "VSLIVE_MCP_AGENTS_PATH"): os.environ[k] = env[k]
t0 = time.time(); logs = [run / "data/Logs/server-main.log", run / "data/Logs/client-main.log"]
def say(*a): print(f"[{time.time() - t0:4.0f}s]", *a, flush=True)
def lines(): return [l.split("[wt] ", 1)[1] for f in logs if f.exists() for l in f.read_text("utf-8", "replace").splitlines() if "[wt] " in l]
def do(c, until=None, secs=60):
    n = len(lines()); h.api("command", {"text": c}); end = time.time() + secs
    while until and time.time() < end:
        new = lines()[n:]
        if any(until in l for l in new): [say(l[:400]) for l in new if not l.startswith("DONE")]; return new
        time.sleep(.15)
    if until: say("FAIL no answer to", c)
def shot(name, yaw=0, pitch=0, wait=2.5): do(f".wtlook {yaw} {pitch}"); time.sleep(wait); cb1.save_shot_fast(shots / (name + ".png")); say("shot", name)
# Where the player stands: kilometres east and north of the middle of a low with its fronts.
TRIAL = dict(veil=(-22, 420, 14, 620, 260), warmfront=(-22, 420, 14, 420, 60), warmair=(-22, 420, 14, 180, -330), coldfront=(-22, 420, 14, 20, -330), behind=(-22, 420, 14, -330, -200), high=(16, 700, 0, 0, 0))
def trial():
    do("/wt stand", "DONE"); do("/time set 11:00"); do(".wtagree", "server and client")
    for mode in (1, 2):
        do(f".wtclouds {mode}"); time.sleep(3)
        for name, a in TRIAL.items():
            do("/wt put " + " ".join(map(str, a)), "DONE"); time.sleep(2); shot(f"{name}-{mode}-level", 20, 8, 3)
            if name in ("veil", "coldfront"): shot(f"{name}-{mode}-up", 20, 50, 1)
    do("/wt real", "DONE")
def tools():
    do("/wt stand", "DONE"); do("/time set 12:00"); do("/wt put -22 420 14 420 60", "DONE"); do("/wt show", "DONE"); time.sleep(3)
    for yaw in (0, 180): shot(f"tools-{yaw}", yaw, 0, 2)
    do("/wt put 16 700 0 0 0", "DONE"); time.sleep(8); shot("tools-high", 180, 0, 2); shot("tools-high-0", 0, 0, 2)
def lands():
    for name, lat, east in (("desert", 27, 0), ("rainforest", 3, 0), ("north", 60, 0)):
        do(f"/wt goto {lat} {east}", "DONE", 120); time.sleep(12); do("/time set 11:00"); shot(name, 30, -4, 3); shot(name + "-far", 210, -4, 2); do("/wt say", "DONE")
PARTS = {k: v for k, v in globals().items() if callable(v) and k in ("trial", "tools", "lands")}
world = "weather-test-" + tag; ed = cb1.launch_editor(world, blank, env, play=True)
try:
    h.ready(world); say("in the world"); h.api("command", {"text": "/gamemode creative"}); h.api("viewport", {"mode": "free", "cameraMode": "firstperson"}); time.sleep(3)
    for p in sys.argv[1:] or ["trial"]: say("----", p); PARTS[p]()
    say("failures", str(h.api("failures").get("last"))[:300])
finally:
    try: cb1.stop_and_close_editor(ed.pid); say("closed", h.repo_processes("VsLive.Editor", "VsLive.Engine"))
    except Exception as e:
        say("FAIL the game did not close by itself:", e)          # only the one started here is ended
        ask = "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like '*" + run.name + "*' -and $_.Name -like 'VsLive.E*' } | ForEach-Object { taskkill /F /PID $_.ProcessId }"; subprocess.run(["powershell", "-NoProfile", "-Command", ask], capture_output=True)
    for n in ("clientsettings.json", "clientsettings.json.bkp", "clientsettings.bkp"): (run / "data" / n).unlink(missing_ok=True)          # copies hold sign-in data
    errs = {l[20:280] for f in logs if f.exists() for l in f.read_text("utf-8", "replace").splitlines() if re.search(r"\[(Error|Fatal)\]|Exception|weatherwerks.*(missing|not found|could not)", l, re.I)}; print(*sorted(errs)[:12], shots, sep="\n")
