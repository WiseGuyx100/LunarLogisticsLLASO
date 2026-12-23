"""Draws layout_preview.png: the hangar from above, with the ceiling off."""
import os

import numpy as np
from PIL import Image

import core
from checks import place, tris_of


def mat_color(mat, cache={}):
    if mat not in cache:
        f = os.path.join(core.TEX_DIR, "tex_%s.png" % mat[2:])
        cache[mat] = tuple(np.asarray(Image.open(f).convert("RGB"), float).reshape(-1, 3).mean(0) / 255) if os.path.exists(f) else (0.45, 0.5, 0.6)
    return cache[mat]


def draw(models, L, fac):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.collections import PolyCollection
    from matplotlib.patches import Rectangle
    from build_hangar import BODY
    fig, ax = plt.subplots(figsize=(9.5, 17), dpi=100)
    fig.patch.set_facecolor("#0c1022")
    ax.set_facecolor("#0c1022")
    polys, cols, ys = [], [], []

    def add(T, c, cut):
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        k = (n[:, 1] > 0.3 * np.maximum(np.linalg.norm(n, axis=1), 1e-9)) & (T[..., 1].max(1) < cut)
        for t, cc in zip(T[k], [q for q, z in zip(c, k) if z]):
            polys.append(t[:, [0, 2]]); cols.append(cc); ys.append(t[:, 1].max())
    for nm, T in fac:
        add(T, [(0.80, 0.83, 0.88)] * len(T), 0.5)
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        up = (np.abs(n[:, 1]) < 0.1 * np.maximum(np.linalg.norm(n, axis=1), 1e-9)) & (T[..., 1].max(1) > 2.5) & (T[..., 1].min(1) < 0.5)
        for t in T[up]:
            polys.append(t[:, [0, 2]]); cols.append((0.35, 0.25, 0.6)); ys.append(99)
    for e in L:
        if not e["model"] or e["name"] in ("HighBay", "CeilingFan", "UpgradeRing", "CableTray"):
            continue
        m = models[e["model"]]
        c, g = [], []
        for mat, items in m.groups.items():
            for kind, *_ in items:
                r = 1 if kind == "tri" else 2
                c += [mat_color(mat)] * r
                g += ["glass" in mat] * r
        T, g = place(tris_of(m), e), np.array(g)
        add(T[~g], [q for q, z in zip(c, g) if not z], 3.7 if e["name"] == "PaintBooth" else 9)
    order = np.argsort(ys, kind="stable")
    ax.add_collection(PolyCollection([polys[i] for i in order], facecolors=[cols[i] for i in order], edgecolors=[cols[i] for i in order], linewidths=0.4))
    for e in L:                                          # where each robot stands, at its GameTest size
        if e["kind"] != "spot":
            continue
        r = e["extra"].split(";")[0]
        w, b, f, h = BODY[r]
        box = (e["X"] - f, e["Z"] - w / 2, b + f, w) if e["rot"] == 90 else (e["X"] - w / 2, e["Z"] - b, w, b + f)
        ax.add_patch(Rectangle(box[:2], box[2], box[3], fc=(1, 1, 1, 0.25), ec="white", lw=1.6, ls="--", zorder=8))
        ax.text(box[0] + box[2] / 2, box[1] + box[3] / 2, r, color="white", fontsize=11, ha="center", va="center", weight="bold", zorder=9)
    ax.set_xlim(15.5, 38.6)
    ax.set_ylim(47.4, 6.2)
    ax.set_aspect("equal")
    ax.axis("off")
    for x, z, s in ((19, 27, "TO MAIN HALL"), (26.6, 38.4, "REPAIR DOCK"), (33.4, 36.2, "UPGRADES"), (34.3, 44.3, "PAINT BOOTH"), (27.4, 45.2, "DRESS-UP"), (23.0, 40.5, "WORKSHOP"),
                    (35.9, 27, "CONTROL"), (23.4, 30.5, "OBSERVATION\nDECK"), (23.3, 9.9, "BATTERIES"), (31.4, 7.9, "POWER")):
        ax.text(x, z, s, color="white", fontsize=9, ha="center", va="center", weight="bold", zorder=9, bbox=dict(boxstyle="round,pad=0.3", fc="#4a2080", ec="white", lw=1))
    ax.set_title("Robot hangar from above (dashed: robots at their current size)", color="white", fontsize=12)
    fig.tight_layout()
    fig.savefig(os.path.join(os.path.dirname(core.HERE), "layout_preview.png"), facecolor=fig.get_facecolor())
    plt.close(fig)
