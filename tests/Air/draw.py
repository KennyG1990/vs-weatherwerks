import struct, sys, numpy as np, matplotlib; matplotlib.use("Agg"); import matplotlib.pyplot as plt
from pathlib import Path
D = Path(sys.argv[1])
def load(p):
    b = p.read_bytes(); nx, nz = struct.unpack_from("<ii", b); x0, z0, w, h, t = struct.unpack_from("<5d", b, 8); return nx, nz, x0, z0, w, h, t, np.frombuffer(b, "<f4", offset=48).reshape(nz, nx, 10)
def draw(ax, p, step):
    nx, nz, x0, z0, w, h, t, a = load(p); X = np.linspace(0, w / 1000, nx); Z = np.linspace(0, h / 1000, nz)
    ax.imshow(a[:, :, 1], extent=(0, w / 1000, h / 1000, 0), cmap="coolwarm", vmin=-9, vmax=9, alpha=.55, aspect="equal")
    ax.contourf(X, Z, a[:, :, 8], levels=[.25, .5, .75, 1.01], colors=["#bbbbbb", "#999999", "#777777"], alpha=.35)
    ax.contourf(X, Z, a[:, :, 2], levels=[.02, .15, .4, 1.1], colors=["#66c266", "#2e9e2e", "#0b6b0b"], alpha=.75); ax.contourf(X, Z, a[:, :, 3], levels=[.3, 1.1], colors=["#ffd000"])
    c = ax.contour(X, Z, a[:, :, 0], levels=np.arange(940, 1060, 4), colors="k", linewidths=.7); ax.clabel(c, fontsize=5)
    s = slice(step // 2, None, step); ax.quiver(X[s], Z[s], a[s, s, 6], -a[s, s, 7], scale=500, width=.0016, color="#102060"); ax.set_title(f"day {t:.1f}", fontsize=7); ax.tick_params(labelsize=5)
f, x = plt.subplots(2, 3, figsize=(17, 10)); [draw(q, D / f"mid{k}.map", 14) for k, q in enumerate(x.flat)]; f.tight_layout(); f.savefig(D / "mid.png", dpi=95)
f, x = plt.subplots(figsize=(15, 12)); draw(x, D / "world.map", 16); f.tight_layout(); f.savefig(D / "world.png", dpi=85)
