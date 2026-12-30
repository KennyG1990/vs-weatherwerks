"""Pictures and checks in the real client, in a throwaway world. Uses the headless editor of the vs-live repository beside this one. Take the `game` lock first. Usage: client.py trial tools book winds weathers snow ranges lands second, or client.py ships with the other mods in MORE. Pictures go to run/test/client-*/shots."""
import importlib.util, json, os, re, shutil, subprocess, sys, time, uuid
from pathlib import Path
REPO = Path(__file__).resolve().parents[1]; T = REPO / "run/test"; ROOT = next(p / "vs-live" for p in REPO.parents if (p / "vs-live/scripts/harness").is_dir()); sys.dont_write_bytecode = True; spec = importlib.util.spec_from_file_location("weatherbuild", REPO / "tools/build.py"); build = importlib.util.module_from_spec(spec); spec.loader.exec_module(build)          # the editor's scripts have a "build" of their own
os.environ["VSLIVE_API_PORT"] = "47850"; sys.path.insert(0, str(ROOT / "scripts/harness/hotload8")); import test as h
spec = importlib.util.spec_from_file_location("cb1", ROOT / "scripts/harness/crossbow1/test.py"); cb1 = importlib.util.module_from_spec(spec); spec.loader.exec_module(cb1)
mods = [Path(m) for m in os.environ["BUILT"].split(";")] if os.environ.get("BUILT") else build.build(robot=True); assert not h.repo_processes("VsLive.Editor", "VsLive.Engine"), "an editor of that repository is already running"
WITH = Path(os.environ.get("WITH") or next((p / "run/test/with" for p in [REPO, *REPO.parents] if (p / "run/test/with").is_dir()), T / "with")); look = [] if os.environ.get("PLAIN") else sorted(WITH.glob("Sunbreak-*.zip"))[-1:]; assert look or os.environ.get("PLAIN"), f"no Sunbreak in {WITH}: name its folder with WITH, or PLAIN=1 for pictures without it"
tag = uuid.uuid4().hex[:6]; run = T / f"client-{tag}"; (run / "data/Mods").mkdir(parents=True); shots = run / "shots"; shots.mkdir(); [shutil.copyfile(m, run / "data/Mods" / m.name) for m in [*mods, *look, *map(Path, filter(None, os.environ.get("MORE", "").split(";")))]]          # the look is judged with the shader mod Sunbreak, PLAIN=1 leaves it out
blank = run / "blank"; (blank / "assets/weatherblank/lang").mkdir(parents=True); (blank / "assets/weatherblank/lang/en.json").write_text("{}"); (blank / "modinfo.json").write_text(json.dumps(dict(type="content", modid="weatherblank", name="Blank", version="0.0.1", dependencies={"game": "1.22.0"})))
env = os.environ.copy(); env.update(VSLIVE_DATA_PATH=str(run / "data"), VSLIVE_PREFS_PATH=str(run / "prefs.json"), VSLIVE_MCP_AGENTS_PATH=str(run / "agents.json"), VSLIVE_LAYOUT_PROFILE="weather-" + tag, VSLIVE_MUTE="1", VSLIVE_HEADLESS="1", VSLIVE_SCRUB_SIGNIN="1", VSLIVE_PLAYSTYLE="surviveandbuild", WTSNOW="deep" if "second" in sys.argv[1:] else "")
[env.pop(k, None) for k in ("VSLIVE_TEST_WORLD", "VSLIVE_MCP_TOKEN")]
for k in ("VSLIVE_DATA_PATH", "VSLIVE_PREFS_PATH", "VSLIVE_MCP_AGENTS_PATH"): os.environ[k] = env[k]
t0 = time.time(); logs = [run / "data/Logs/server-main.log", run / "data/Logs/client-main.log"]
def say(*a): print(f"[{time.time() - t0:4.0f}s]", *a, flush=True)
def lines(): return [[l.split("[wt] ", 1)[1] for l in f.read_text("utf-8", "replace").splitlines() if "[wt] " in l] if f.exists() else [] for f in logs]          # of the server and of the player, each for itself
def do(c, until=None, secs=60):
    was = [len(f) for f in lines()]; h.api("command", {"text": c, "wait_ms": 60}); end = time.time() + secs
    while until and time.time() < end:
        new = [l for f, n in zip(lines(), was) for l in f[n:]]
        if any(until in l for l in new): [say(l[:400]) for l in new if not l.startswith("DONE")]; return new
        time.sleep(.15)
    if until: say("FAIL no answer to", c); slow()
busy = 0
def slow():
    """A computer that is too busy to answer gives no pictures either. Then the turn goes to somebody else."""
    global busy; busy += 1
    if busy >= 3: raise SystemExit("the computer is too busy for the game, stopped")
bars = True
def clean(on=True):
    """Bars, map and hands out of the picture. The handbook needs them back."""
    global bars
    if bars == on: do(".wthud"); bars = not on
def shot(name, yaw=0, pitch=0, wait=2.5): do(f".wtlook {yaw} {pitch}"); time.sleep(wait); cb1.save_shot_fast(shots / (name + ".png"))
# Where the player stands: kilometres east and north of the middle of a low with its fronts.
TRIAL = dict(veil=(-22, 420, 14, 620, 260), warmfront=(-22, 420, 14, 420, 60), warmair=(-22, 420, 14, 180, -330), coldfront=(-22, 420, 14, 20, -330), behind=(-22, 420, 14, -330, -200), high=(16, 700, 0, 0, 0))
def trial():
    do("/wt stand", "DONE"); do("/time set 11:00"); do(".wtshaders", "SHADERS", 10); do(".wtagree", "server and client"); time.sleep(12); do(".wtagree", "server and client")
    do(".wtshared", "SHARED", 10)
    for mode in ("sunbreak", 1, 2):
        do(".sunbreak on" if mode == "sunbreak" else ".sunbreak off"); do(f".wtclouds {1 if mode == 'sunbreak' else mode}"); time.sleep(3)
        for name, a in TRIAL.items():
            do("/wt put " + " ".join(map(str, a)), "DONE"); time.sleep(2); shot(f"{name}-{mode}-level", 20, 8, 3); do(".wtsight", "SIGHT", 10)
            if name in ("veil", "coldfront"): shot(f"{name}-{mode}-up", 20, 50, 1)
    do(".sunbreak on"); do("/wt real", "DONE")
def tools():
    do("/wt stand", "DONE"); do("/time set 12:00"); do("/wt craft", "DONE"); do("/wt put -22 420 14 420 60", "DONE"); do("/wt show", "DONE"); time.sleep(4)
    for yaw in (0, 180): shot(f"tools-low-{yaw}", yaw, 0, 2)
    do(".wtread", "can be read", 10); do("/wt put 16 700 0 0 0", "DONE"); time.sleep(9); shot("tools-high-0", 0, 0, 1); shot("tools-high-180", 180, 0, 1); do(".wtread", "can be read", 10); do(".wtwords", "WORDS", 10)
def book():
    clean(False)
    for page in ("air", "wind", "fronts", "clouds", "land", "climate", "instruments", "storms", "signs"): do(f".wtpage weatherwerks-{page}", "PAGE", 20); time.sleep(3 if page == "air" else 1); cb1.save_shot_fast(shots / f"book-{page}.png")
    [(do(f".wtpage block-weatherwerks:{b}", "PAGE", 20), time.sleep(1), cb1.save_shot_fast(shots / f"book-{b}.png")) for b in ("barometer-north", "thermometer-north", "hygrometer-north", "windvane", "windsock", "barograph-north", "raingauge")]; do(".wtclose"); time.sleep(1)
def winds():
    """A gale of one strength from four sides: clouds, plants and water."""
    clean(); do("/wt calm"); do("/wt stand", "DONE"); do("/time set 12:00")
    for name, east, north in (("west", 0, -420), ("east", 0, 420), ("south", 420, 0), ("north", -420, 0)):
        do(f"/wt put -34 420 0 {east} {north}", "DONE"); time.sleep(6); do(".wtsway", "SWAY", 10); do(".wtsight", "SIGHT", 10); shot(f"gale-from-{name}", 0, -14, 1); shot(f"gale-from-{name}-side", 90, 4, 1); do(".wtdrift", "DONE drift", 20)
    do(".wtclouds 1"); time.sleep(3); do(".wtdrift", "DONE drift", 20); do("/wt put -34 420 0 0 -420", "DONE"); time.sleep(6); do(".wtdrift", "DONE drift", 20); do(".wtclouds 2")
def weathers():
    """Fog on a clear morning in the rain forest, a thunderstorm on a July afternoon, snow in January."""
    clean(); do("/wt goto 3 0", "DONE", 150); do("/wt date 9.6 5.8", "DONE"); do("/wt put 5 900 0 0 0", "DONE"); time.sleep(12); do(".wtsight", "SIGHT", 10); do("/wt say", "DONE"); do(".wtsway", "SWAY", 10); shot("fog", 30, 0, 1); do("/time set 14:00"); time.sleep(9); do("/wt say", "DONE"); shot("fog-gone", 30, 0, 1)
    do("/wt open 47", "DONE", 150); time.sleep(15); do("/wt date 6.5 15", "DONE"); do("/wt put -26 420 16 20 -330", "DONE"); do("/wt strikes from"); time.sleep(4); shot("thunder", 20, 8, 1)
    for i in range(14): time.sleep(1.2); cb1.save_shot_fast(shots / f"thunder-{i:02}.png")
    time.sleep(30); do("/wt strikes", "STRIKES")
def snow():
    clean(); do("/wt goto 58 0", "DONE", 150); do("/wt date 0.6 11", "DONE"); time.sleep(8)
    for name, a in (("west", "0 -300"), ("east", "300 380")): do(f"/wt put -24 420 6 {a}", "DONE"); time.sleep(9); do(".wtsway", "SWAY", 10); [shot(f"snow-{name}-{y}", y, -6, 1) for y in (0, 90, 180, 270)]
    do("/wt put -40 420 12 -330 -200", "DONE"); time.sleep(8); do("/wt say", "DONE"); shot("blizzard", 30, 0, 1); do("/wt put 16 700 0 0 0", "DONE"); time.sleep(9); shot("blizzard-over", 30, 0, 1)
    do("/wt put -22 420 12 420 60", "DONE"); [(do("/wt hours 3", "DONE"), time.sleep(5)) for _ in range(4)]; do("/time set 12:00"); time.sleep(6); do("/wt say", "DONE"); shot("snow-lies", 30, -25, 1)
def ranges():
    clean(); do("/wt date 6.2 13", "DONE"); do("/wt range find", "DONE", 60)
    for side in ("west", "east"): do(f"/wt range {side}", "DONE", 150); time.sleep(12); do("/wt say", "DONE"); shot(f"range-{side}-90", 90, 4, 1); shot(f"range-{side}-270", 270, 4, 1)
    do("/wt coast", "DONE", 150); time.sleep(8)
    for hour in ("15:00", "04:00"): do(f"/time set {hour}"); time.sleep(4); do("/wt say", "DONE"); shot(f"coast-{hour[:2]}", 90, -6, 1); shot(f"coast-{hour[:2]}-w", 270, -6, 1)
def lands():
    clean(); do("/wt date 6.2 11", "DONE"); do("/wt real", "DONE")
    for name, lat, east in (("desert", 27, 0), ("rainforest", 3, 0), ("north", 60, 0)):
        do(f"/wt goto {lat} {east}", "DONE", 150); time.sleep(14); do("/time set 11:00"); shot(name, 30, -4, 3); shot(name + "-far", 210, -4, 2); do("/wt say", "DONE")
def frames(name, secs=8): do(f".wtframes {name} {secs}", "FRAMES", secs + 25)
def life():
    """A rope, a cone whose dust climbs first, and a wedge, each from the first turning of the cloud to its end."""
    clean(); do("/wt open 42", "DONE", 150); do("/wt date 5.5 15", "DONE"); time.sleep(20); do("/wt put -22 420 14 20 -330", "DONE"); time.sleep(8); do(".wtsight", "SIGHT", 10)
    for name, west, core, secs, seed, up in (("rope", 75, 3, 40, 3, ""), ("cone", 85, 8, 40, 2, "up"), ("wedge", 140, 18, 44, 5, "")):
        do(".wtlook 90 14"); do(f"/wt born {west} 0 {core} {secs} {seed} {up}", "DONE"); t = time.time()
        for i in range(10): time.sleep(max(0, t + 1.5 + i * (secs - 3) / 9 - time.time())); cb1.save_shot_fast(shots / f"life-{name}-{i}.png")
    for name, far, core in (("cone", 90, 8), ("close", 40, 8), ("wedge", 120, 18), ("far", 250, 12)): do(f"/wt twister {far} 0 80 {core}", "DONE"); do(".wtlook 90 14"); time.sleep(3); cb1.save_shot_fast(shots / f"stand-{name}.png"); frames(name, 5)
    do("/wt twister 0 0 0 0", "DONE")
def talk():
    """Stays in the world and takes lines from run/test/talk.txt as they are added: shot NAME YAW PITCH, frames NAME, sleep SECONDS, part NAME, clean or clean off, end, or a command of the game, with what to wait for after a bar. Ends by itself after ten quiet minutes."""
    f = T / "talk.txt"; f.write_text(""); done = 0; quiet = time.time(); say("READY to talk")
    while time.time() - quiet < 600:
        new = f.read_text("utf-8").splitlines()[done:]
        if not new: time.sleep(.3); continue
        for line in new:
            done += 1; quiet = time.time(); w = line.split()
            if not w: continue
            if w[0] == "end": return
            if w[0] == "shot": shot(w[1], *w[2:4], .8)
            elif w[0] == "quick": cb1.save_shot_fast(shots / (w[1] + ".png"))
            elif w[0] == "frames": frames(w[1], 5)
            elif w[0] == "part": one(w[1])
            elif w[0] == "clean": clean(w[1:] != ["off"])
            elif w[0] == "sleep": time.sleep(float(w[1]))
            else: c, _, until = line.partition("|"); do(c.strip(), until.strip() or None)
            say("OK", line)
def house():
    """It stands on a house of stone. Inside there is none of it, through the door it can be seen."""
    do("/wt down", "DONE"); do("/wt house", "DONE"); do("/wt twister 3 0 80 8", "DONE"); time.sleep(4)
    for name, yaw, pitch in (("door", 90, 5), ("wall", 0, 5), ("roof", 90, 60), ("corner", 230, 10)): shot(f"house-{name}", yaw, pitch, 1)
    do("/wt away 45", "DONE"); time.sleep(2); shot("house-outside", 90, 4, 1); shot("house-outside-up", 90, 30, 1); time.sleep(12); shot("house-later", 90, 4, 1); do("/wt twister 0 0 0 0", "DONE")
# A player who looks at 90 degrees looks west, at 270 east. More than 0 is up. The tornado stands in the west.
def twisters():
    """A tornado from far to over the player, what it does to a body and to things, a waterspout, hail, and a typhoon with its eye."""
    clean(); do("/wt open 42", "DONE", 150); do("/wt date 5.5 15", "DONE"); time.sleep(20); do("/wt put 16 700 0 0 0", "DONE"); time.sleep(9); do(".wtlook 90 8"); time.sleep(2); frames("fair"); do("/wt put -22 420 14 20 -330", "DONE"); time.sleep(6); frames("front")
    for name, far in (("far", 260), ("near", 90), ("close", 45)): do(f"/wt twister {far} 0 75 8", "DONE"); time.sleep(2.5); shot(f"tornado-{name}", 90, 8, 1); shot(f"tornado-{name}-up", 90, 35, 1)
    do("/wt twister 70 0 75 0", "DONE"); do(".wtlook 90 8"); time.sleep(2.5); frames("tornado"); do("/wt twister 0 0 0 0", "DONE")
    do("/gamemode survival"); do("/wt down", "DONE"); do(".wtlook 90 12"); do("/wt twister 60 0 75 8 5", "DONE"); [(do("/wt body", "BODY", 10), cb1.save_shot_fast(shots / f"tornado-over-{i}.png"), time.sleep(1.2)) for i in range(14)]
    do("/wt twister 0 0 0 0", "DONE"); do("/gamemode creative"); do("/wt open 42", "DONE", 150); do("/gamemode survival"); do("/wt cellar", "DONE"); do("/wt twister 30 0 75 8 5", "DONE"); [(do("/wt body", "BODY", 10), time.sleep(2)) for _ in range(6)]; do("/wt twister 0 0 0 0", "DONE"); do("/gamemode creative")
    do("/wt open 40 sea", "DONE", 150); time.sleep(20); do("/wt twister 70 0 40 4 0 1", "DONE"); time.sleep(2.5); shot("spout", 90, 8, 1); shot("spout-up", 90, 30, 1); do("/wt twister 0 0 0 0", "DONE")
def typhoon():
    clean(); do("/wt open 20 sea", "DONE", 150); do("/wt date 8 12", "DONE"); time.sleep(20)
    for name, a in (("ahead", "420 0 65"), ("rain", "120 0 65"), ("wall", "46 0 65"), ("eye", "0 0 65")): do(f"/wt typhoon {a}", "DONE"); time.sleep(9); do("/wt say", "DONE"); do(".wtsight", "SIGHT", 10); frames(f"typhoon-{name}", 6); shot(f"typhoon-{name}", 90, 4, 1); shot(f"typhoon-{name}-up", 90, 40, 1)
    do("/wt typhoon 0 0 0", "DONE"); do("/wt real", "DONE")
def second():
    """What the second version adds: a hilltop and a valley in the same gale, a gale in a desert, a creature in its own weather, deep snow. The windsock beside the player shows the wind."""
    do("/wt date 6.5 13", "DONE")
    for place in ("top", "floor"): do(f"/wt hill {place}", "DONE", 240); do("/wt put -34 420 0 0 -420", "DONE"); time.sleep(10); do("/wt say", "DONE"); [shot(f"hill-{place}-{y}", y, 0, 1) for y in (0, 90, 180, 270)]
    do("/wt goto 27 0", "DONE", 150); do("/wt put -38 420 6 0 -420", "DONE"); time.sleep(14); do("/wt say", "DONE"); [shot(f"dust-{y}", y, 0, 1) for y in (0, 90, 180, 270)]
    do("/wt goto 45 0", "DONE", 150); do("/time set 12:00"); do("/wt put 16 700 0 0 0", "DONE"); time.sleep(8); do("/wt say", "DONE"); shot("creature-before", 90, 0, 1)
    do("/wt breathe 12"); do(".wtbreathe 12", "BREATHES", 10); time.sleep(6); do("/wt say", "DONE"); [shot(f"creature-{y}", y, 0, 1) for y in (90, 270)]; do("/wt breathe"); do(".wtbreathe", "BREATHES", 10); time.sleep(6); do("/wt say", "DONE"); shot("creature-gone", 90, 0, 1)
    do("/wt goto 58 0", "DONE", 150); do("/wt date 0.6 11", "DONE"); do("/wt put -22 420 12 420 60", "DONE"); [(do("/wt hours 6", "DONE"), time.sleep(5)) for _ in range(8)]; do("/wt put 16 700 0 0 0", "DONE"); do("/time set 12:00"); time.sleep(8); do("/wt say", "DONE"); [shot(f"deep-{y}", y, -25, 1) for y in (30, 210)]
def ships():
    """With Atlas Core, Horizons & Hulls and its practice harbour, given in MORE."""
    do("/time set 12:00"); time.sleep(10)
    for name, east, north in (("west", 0, -420), ("north", -420, 0), ("east", 0, 420)):
        do(f"/wt put -34 420 0 {east} {north}", "DONE"); time.sleep(10); do(".wtsway", "SWAY", 10); [shot(f"ships-{name}-{y}", y, -8, 1) for y in (90, 150, 210)]
def one(p):
    say("----", p)
    try: PARTS[p]()
    except Exception as e: say("FAIL", p, "broke off:", repr(e)[:300]); slow()
PARTS = {k: v for k, v in globals().items() if callable(v) and k in ("trial", "tools", "book", "winds", "weathers", "snow", "ranges", "lands", "ships", "talk", "life", "house", "twisters", "typhoon", "second")}
world = ("atlas-ship-test-" if "ships" in sys.argv[1:] else "weather-test-") + tag; ed = cb1.launch_editor(world, blank, env, play=True)
try:
    for n in range(4):          # another game that loads at the same time makes this one slow to answer
        try: h.ready(world); break
        except Exception as e:
            say("not ready yet:", repr(e)[:160])
            if n == 3: raise
            time.sleep(8)
    say("in the world"); h.api("command", {"text": "/gamemode creative"}); h.api("viewport", {"mode": "free", "cameraMode": "firstperson"}); time.sleep(3)
    for p in sys.argv[1:] or ["trial"]: one(p)
    say("failures", str(h.api("failures").get("last"))[:300])
finally:
    try: cb1.stop_and_close_editor(ed.pid); say("closed", h.repo_processes("VsLive.Editor", "VsLive.Engine"))
    except Exception as e:
        say("FAIL the game did not close by itself:", e)          # only the one started here is ended
        ask = "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -like '*" + run.name + "*' -and $_.Name -like 'VsLive.E*' } | ForEach-Object { taskkill /F /PID $_.ProcessId }"; subprocess.run(["powershell", "-NoProfile", "-Command", ask], capture_output=True)
    for n in ("clientsettings.json", "clientsettings.json.bkp", "clientsettings.bkp"): (run / "data" / n).unlink(missing_ok=True)          # copies hold sign-in data
    errs = {l[20:280] for f in logs if f.exists() for l in f.read_text("utf-8", "replace").splitlines() if re.search(r"\[(Error|Fatal)\]|Exception|weatherwerks.*(missing|not found|could not)", l, re.I)}; print(*sorted(errs)[:12], shots, sep="\n")
