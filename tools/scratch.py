"""Where a run puts what nobody needs afterwards: one folder, for the programs it starts as well, deleted when the run ends, also when it fails.
It lies in the shared `.tmp` of the workspace if there is one, else in the temporary folder of the computer. Nothing downloaded goes in there, because a workspace may leave that place out of its virus scan."""
import atexit, os, shutil, tempfile, time
from pathlib import Path
REPO = Path(__file__).resolve().parents[1]; NAME = "WEATHERWERKS_SCRATCH"; SHARED = (".tmp/claude-fixes", ".tmp"); DAY = 86400; mine = None; deleted = 0
def drop(d, secs=10):
    """Deletes a folder and counts its files. A program that has just ended can hold a file for a moment."""
    global deleted; d = Path(d); end = time.monotonic() + secs; n = sum(len(f) for _, _, f in os.walk(d))
    while d.exists():
        shutil.rmtree(d, ignore_errors=True)
        if d.exists():
            if time.monotonic() > end: print("LEFT BEHIND", d, flush=True); return
            time.sleep(.25)
    deleted += n
def sweep(folder, *names):
    """What a run left that was ended from outside. Only folders with these names, and only after a day."""
    for d in [d for n in names for d in Path(folder).glob(n)]:
        if d.is_dir() and time.time() - d.stat().st_mtime > DAY: drop(d, 0)
def folder():
    """The folder of this run. A run that was started by another one gets its own inside."""
    global mine
    if mine: return mine
    top = os.environ.get(NAME); base = Path(top) if top else next((p / s for p in REPO.parents for s in SHARED if (p / s).is_dir()), Path(tempfile.gettempdir())) / "runs/weatherwerks"
    base.mkdir(parents=True, exist_ok=True); top or sweep(base, "run-*"); mine = Path(tempfile.mkdtemp(prefix="run-", dir=base)); atexit.register(end)
    os.environ[NAME] = os.environ["TEMP"] = os.environ["TMP"] = str(mine); return mine
def end(): drop(mine); print(f"files made and deleted again: {deleted}", flush=True)
def keep(name, files):
    """The logs of a part that failed, in run/reports/failed. Only the last ones of each part stay."""
    to = REPO / "run/reports/failed" / name; shutil.rmtree(to, ignore_errors=True); to.mkdir(parents=True, exist_ok=True); [shutil.copyfile(f, to / f.name) for f in files if f.is_file()]; print("logs in", to.relative_to(REPO).as_posix(), flush=True)
class Log:
    """A log that is still being written. It stays open and only what is new is read."""
    def __init__(self, path): self.path = Path(path); self.f = None; self.text = b""
    def read(self):
        if self.f is None:
            if not self.path.is_file(): return ""
            self.f = self.path.open("rb"); self.text = b""
        if os.fstat(self.f.fileno()).st_size < len(self.text): self.f.seek(0); self.text = b""          # begun anew
        self.text += self.f.read(); return self.text.decode("utf-8-sig", "replace").replace("\r\n", "\n")
    def close(self):
        if self.f: self.f.close(); self.f = None
