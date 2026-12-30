"""A throwaway dedicated server with the mod and the test robot. Never touches the player's own data. Usage: server.py low keep ..."""
import json, os, re, shutil, socket, subprocess, sys, tempfile, threading, time
from pathlib import Path
REPO = Path(__file__).resolve().parents[1]; sys.path.insert(0, str(REPO / "tools")); import build
GAME = build.G; T = REPO / "run/test"; WITH = Path(os.environ.get("WITH") or T / "with")          # the other mods as zips
def port():
    with socket.socket() as s: s.bind(("127.0.0.1", 0)); return s.getsockname()[1]
class Server:
    """One world. It can be stopped and started again. A flat one has the same map of climates and is there in seconds."""
    def __init__(self, name, mods, seed="71", kind="superflat", config=None):
        T.mkdir(parents=True, exist_ok=True); self.data = Path(tempfile.mkdtemp(prefix=name + "-", dir=T)); self.log = self.data / "Logs/server-main.log"; self.port = port()
        env = {k: v for k, v in os.environ.items() if not k.upper().startswith("VSLIVE_") and k.upper() not in ("DOTNET_STARTUP_HOOKS", "DOTNET_MODIFIABLE_ASSEMBLIES")}; env["APPDATA"] = env["LOCALAPPDATA"] = str(self.data)
        self.cmd = [str(GAME / "VintagestoryServer.exe"), "--dataPath", str(self.data)]; self.opt = dict(cwd=self.data, env=env, creationflags=subprocess.CREATE_NO_WINDOW | subprocess.IDLE_PRIORITY_CLASS)
        subprocess.run([*self.cmd, "--genconfig"], **self.opt, timeout=90, capture_output=True, check=True); f = self.data / "serverconfig.json"; c = json.loads(f.read_text("utf-8-sig"))
        c.update(AdvertiseServer=False, Ip="127.0.0.1", Port=self.port, Upnp=False, WhitelistMode=1); c["WorldConfig"].update(WorldName=name, PlayStyle="surviveandbuild" if kind == "standard" else "creativebuilding", WorldType=kind, Seed=seed); c["WorldConfig"].setdefault("WorldConfiguration", {}); c["WorldConfig"]["WorldConfiguration"] = {**(c["WorldConfig"]["WorldConfiguration"] or {}), "worldClimate": "realistic", **(config or {})}; f.write_text(json.dumps(c, indent=2), "utf-8")
        (self.data / "Mods").mkdir(exist_ok=True); [shutil.copyfile(m, self.data / "Mods" / Path(m).name) for m in mods]
    def read(self): return self.log.read_text("utf-8-sig", "replace") if self.log.is_file() else ""
    def wait(self, what, secs):
        end = time.monotonic() + secs
        while time.monotonic() < end and self.p.poll() is None:
            t = self.read()
            if what in t: return True
            if "[Fatal]" in t: return False
            time.sleep(.3)
        return False
    def start(self, secs=300):
        if self.log.exists(): self.log.unlink()
        self.out = (self.data / "console.txt").open("ab"); self.p = subprocess.Popen([*self.cmd, "--ip", "127.0.0.1", "--port", str(self.port)], **self.opt, stdin=subprocess.PIPE, stdout=self.out, stderr=subprocess.STDOUT); return self.wait("Dedicated Server now running", secs)
    def say(self, s): self.p.stdin.write((s + "\r\n").encode()); self.p.stdin.flush()
    def ask(self, part, more="", secs=120): self.say(f"/wt {part} {more}".strip()); return self.wait(f"DONE {part}", secs)
    def stop(self):
        if self.p.poll() is None:
            self.say("/stop")
            try: self.p.wait(60)
            except subprocess.TimeoutExpired: self.p.kill(); self.p.wait()
        self.out.close(); return self.p.returncode
def report(name, s, ok, rc, seen=0, but="(?!)"):
    text = s.read(); lines = [l.split("[wt] ", 1)[1] for l in text.splitlines() if "[wt] " in l]; errs = sorted({l[:260] for l in text.splitlines() if re.search(r"\[(Error|Fatal)\]|Exception|weatherwerks.*\bwarn", l) and not re.search(but, l)})
    good = ok and rc == 0 and not errs and any(l.startswith("PASS") for l in lines) and not any(l.startswith("FAIL") for l in lines); print(f"== {name}: {'ok' if good else 'NOT OK'} (started {ok}, ended with {rc})", *lines, *["LOG " + e for e in errs[:12]], sep="\n", flush=True); return good
def main(parts):
    mods = build.build(robot=True); good = True
    if "storms" in parts:
        s = Server("storms", mods); ok = s.start() and s.ask("storm"); ok = ok and s.ask("twist"); rc = s.stop(); this = report("what storms do", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "hills" in parts:
        s = Server("hills", mods); ok = s.start() and s.ask("hills", secs=240); rc = s.stop(); this = report("hills and the wind", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "balance" in parts:
        s = Server("balance", mods, kind="standard"); ok = s.start() and s.ask("balance", secs=400); rc = s.stop(); this = report("a year on hills and in valleys", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "airs" in parts:          # alone, and with an Atlas Core that asks for the air (after 0.3.0-rc.12)
        s = Server("airs", mods); ok = s.start() and s.ask("airs"); rc = s.stop(); this = report("the air to fly in", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
        if not os.environ.get("WITH"): print("LEFT OUT the half with Atlas Core: WITH=folder names the folder with one that asks for the air", flush=True)
        else:
            more = sorted(WITH.glob("AtlasCore*.zip")); assert len(more) == 1, f"put one Atlas Core into {WITH}"
            s = Server("airs-with", [*mods, *more]); ok = s.start() and s.ask("airs", "with"); rc = s.stop(); this = report("the same with Atlas Core", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "low" in parts:
        s = Server("low", mods); t = time.time(); ok = s.start(); print(f"server up in {time.time() - t:.0f} s"); ok = ok and s.ask("low"); ok = ok and s.ask("mills"); ok = ok and s.ask("hang"); ok = ok and s.ask("hooks"); ok = ok and s.ask("keep"); rc = s.stop(); good &= report("one low", s, ok, rc)
        ok = s.start() and s.ask("keep"); rc = s.stop(); good &= report("after a restart", s, ok, rc)
        o = Server("seed", mods, seed="72"); shutil.copyfile(s.data / "kept.txt", o.data / "kept.txt"); ok = o.start() and o.ask("keep"); rc = o.stop(); good &= report("another seed", o, ok, rc)
        if good: [shutil.rmtree(x.data, ignore_errors=True) for x in (s, o)]
    if "land" in parts:
        s = Server("land", mods, kind="standard", config=dict(landcover="0.7", oceanscale="2", upheavelCommonness="0.4")); t = time.time(); ok = s.start(); print(f"server up in {time.time() - t:.0f} s", flush=True); ok = ok and s.ask("order") and s.ask("land", secs=240); rc = s.stop(); this = report("the map of the land", s, ok, rc); good &= this
        if this: shutil.rmtree(s.data, ignore_errors=True)
    if "climate" in parts:
        s = Server("climate", mods, kind="standard"); ok = s.start() and s.ask("climate", "on"); rc = s.stop(); this = report("the climate of new land", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "cost" in parts:
        s = Server("cost", mods); ok = s.start() and s.ask("cost"); rc = s.stop(); this = report("what it costs", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "year" in parts:
        s = Server("year", mods, config=dict(weatherwerksClimate=False)); ok = s.start() and s.ask("year") and s.ask("snow"); rc = s.stop(); this = report("a year for the farmer", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "deep" in parts:
        s = Server("deep", mods, config=dict(weatherwerksSnow="deep")); ok = s.start() and s.ask("deep"); rc = s.stop(); this = report("deep snow and its thaw", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "beasts" in parts:          # the list that fails is meant to
        s = Server("beasts", mods, config=dict(weatherwerksCreatures=True)); ok = s.start() and s.ask("beasts"); rc = s.stop(); this = report("weather that creatures make", s, ok, rc, but="list of creatures that make weather|made up by the check"); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "ships" in parts:          # Atlas Core and Horizons & Hulls as they are published, from run/test/with
        more = sorted((T / "with").glob("AtlasCore*.zip")) + sorted((T / "with").glob("HorizonsAndHulls*.zip")); assert len(more) == 2, "put the two published mods into run/test/with"
        s = Server("ships", [*mods, *more]); ok = s.start() and s.ask("ships") and s.ask("low"); rc = s.stop(); this = report("with Atlas Core and Horizons & Hulls", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "together" in parts:          # every mod of the family as published, from run/test/with
        more = [z for z in sorted((T / "with").glob("*.zip")) if not re.search("sunbreak|harbour", z.name, re.I)]; s = Server("together", [*mods, *more], kind="standard"); ok = s.start(400) and s.ask("together", secs=300); rc = s.stop(); this = report("all our mods in one server", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "without" in parts:
        s = Server("without", mods); ok = s.start() and s.ask("leave"); rc = s.stop(); this = report("a world with the mod", s, ok, rc); [(s.data / "Mods" / Path(m).name).unlink() for m in mods]
        ok = s.start(); time.sleep(8); rc = s.stop(); text = s.read(); bad = sorted({l[:240] for l in text.splitlines() if re.search(r"\[(Error|Fatal)\]|Exception", l) and "Failed loading blockentity WeatherWerksInstrument" not in l}); fine = ok and rc == 0 and not bad; print(f"== the same world without it: {'ok' if fine else 'NOT OK'}", ("PASS" if fine else "FAIL") + " it starts, runs and saves", *bad[:8], sep="\n"); good &= this and fine; shutil.rmtree(s.data, ignore_errors=True) if this and fine else None
    if "dice" in parts:
        s = Server("dice", mods, kind="standard", config=dict(weatherwerksClimate=False)); ok = s.start() and s.ask("climate", "off"); rc = s.stop(); this = report("with the setting off", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    if "oldland" in parts:
        s = Server("oldland", mods, kind="standard", config=dict(weatherwerksClimate=False)); ok = s.start() and s.ask("oldland", "1", 400); rc = s.stop(); this = report("a world from before", s, ok, rc)
        # This asks for land in 36 regions at once, and every request brings its unfinished neighbours. The game gives up when more than 2000 columns wait.
        magic = s.data / "servermagicnumbers.json"; m = json.loads(magic.read_text("utf-8-sig")); m["RequestChunkColumnsQueueSize"] = 8000; magic.write_text(json.dumps(m, indent=2), "utf-8")
        ok = s.start() and s.ask("oldland", "2", 400); rc = s.stop(); this &= report("the same world with the new climate", s, ok, rc); good &= this; shutil.rmtree(s.data, ignore_errors=True) if this else None
    return 0 if good else 1
if __name__ == "__main__": sys.exit(main(sys.argv[1:] or ["low"]))
