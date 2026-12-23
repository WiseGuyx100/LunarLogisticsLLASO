"""Draws layout_preview.png: both floors from above, with the ceiling off."""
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
    fig, axes = plt.subplots(1, 2, figsize=(17, 11), dpi=110)
    fig.patch.set_facecolor("#0c1022")
    for ax, y0, cut, title in ((axes[0], 0.0, 3.3, "Floor 1: lobby and mission gallery"), (axes[1], 4.35, 7.6, "Floor 2: hallway")):
        ax.set_facecolor("#0c1022")
        polys, cols, ys = [], [], []

        def add(T, c):
            n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
            k = (n[:, 1] > 0.3 * np.maximum(np.linalg.norm(n, axis=1), 1e-9)) & (T[..., 1].max(1) < cut) & (T[..., 1].max(1) > y0 - 0.02)
            for t, cc in zip(T[k], [q for q, z in zip(c, k) if z]):
                polys.append(t[:, [0, 2]])
                cols.append(cc)
                ys.append(t[:, 1].max())
        for nm, T in fac:
            if y0 and "Offices" not in nm and "L2" not in nm and "Stairs" not in nm and "Link_IDK_Lobby" not in nm:
                continue
            n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
            add(T, [(0.80, 0.83, 0.88)] * len(T))
            up = (np.abs(n[:, 1]) < 0.1 * np.maximum(np.linalg.norm(n, axis=1), 1e-9)) & (T[..., 1].max(1) > y0 + 2.5) & (T[..., 1].min(1) < y0 + 0.5)
            for t in T[up]:
                polys.append(t[:, [0, 2]])
                cols.append((0.35, 0.25, 0.6))
                ys.append(99)
        for e in L:
            if not e["model"] or (e["kind"] == "baked" and "Ceiling" in e["name"]):
                continue
            m = models[e["model"]]
            mats = [mat_color(mat) for mat, items in m.groups.items() for kind, *_ in items for _ in range(1 if kind == "tri" else 2)]
            glass = np.array([("glass" in mat) for mat, items in m.groups.items() for kind, *_ in items for _ in range(1 if kind == "tri" else 2)])
            T = place(tris_of(m), e)
            add(T[~glass], [c for c, g in zip(mats, glass) if not g])
        order = np.argsort(ys, kind="stable")
        ax.add_collection(PolyCollection([polys[i] for i in order], facecolors=[cols[i] for i in order], edgecolors=[cols[i] for i in order], linewidths=0.5))
        import route_check as rc
        if ("Echo", 1 if not y0 else 2) in rc.run.maps:
            yes = rc.run.maps["Echo", 1 if not y0 else 2]
            rgba = np.zeros(yes.shape + (4,))
            rgba[yes] = (0.2, 0.9, 0.3, 0.22)
            ax.imshow(rgba, extent=(rc.X0, rc.X0 + yes.shape[1] * rc.CELL, rc.Z0 + yes.shape[0] * rc.CELL, rc.Z0), origin="upper", zorder=6, interpolation="nearest")
        ax.set_xlim(-39.5, -17.5)
        ax.set_ylim(53, 2.4)
        ax.set_aspect("equal")
        ax.axis("off")
        ax.set_title(title, color="white", fontsize=15)

        def tag(x, z, s, c="#4a2080"):
            ax.text(x, z, s, color="white", fontsize=10, ha="center", va="center", weight="bold", zorder=9, bbox=dict(boxstyle="round,pad=0.3", fc=c, ec="white", lw=1))
        tag(-23.5, 7.9, "ELEVATOR", "#0b8a20")
        if not y0:
            for a in ((-38, 15, "ENTRANCE"), (-18.7, 15, "MAIN HALL"), (-18.7, 39, "MAIN HALL"), (-30.4, 19.6, "RECEPTION"), (-31.2, 4.4, "LOUNGE"), (-30.4, 40.6, "MOON BASE"), (-30.6, 31, "THEATER")):
                tag(*a)
        else:
            for a in ((-30, 8, "OFFICE"), (-30, 16.7, "BREAK ROOM"), (-30, 23.2, "MEETING ROOM"), (-30, 36, "COMMS CENTER"), (-30, 46, "DATA ROOM"), (-30, 50.4, "SERVER ROOM")):
                tag(*a)
    fig.text(0.5, 0.02, "Green shading: where the middle of Echo can drive", color="white", ha="center", fontsize=12)
    fig.tight_layout(rect=(0, 0.03, 1, 1))
    fig.savefig(os.path.join(os.path.dirname(core.HERE), "layout_preview.png"), facecolor=fig.get_facecolor())
    plt.close(fig)
