"""Draws layout_preview.png: the warehouse from above with the roof off, docks at the top, facility door at the bottom."""
import os

import numpy as np
from PIL import Image

import core

CUT = 3.6          # everything above this height is left out


def mat_color(mat, cache={}):
    if mat not in cache:
        f = os.path.join(core.TEX_DIR, "tex_%s.png" % mat[2:])
        if os.path.exists(f):
            cache[mat] = tuple(np.asarray(Image.open(f).convert("RGB"), float).reshape(-1, 3).mean(0) / 255)
        else:
            cache[mat] = (0.45, 0.5, 0.6)
    return cache[mat]


def draw(models, L, objs):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.collections import PolyCollection
    from matplotlib.patches import Rectangle
    from build_warehouse import model_for, tris_of, place

    polys, cols, ys = [], [], []
    for e in L:
        m = model_for(e, models)
        if m is None or e["name"] in ("Roof", "LightBars", "Ducts", "CraneRunway", "CraneBridge", "Exterior") or "Curtain" in e["name"]:
            continue
        T = place(tris_of(m), e)
        mats = [mat for mat, items in m.groups.items() for kind, *_ in items for _ in range(1 if kind == "tri" else 2)]
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        up = np.abs(n[:, 1]) > 0.3 * np.maximum(np.linalg.norm(n, axis=1), 1e-9)
        keep = up & (T[..., 1].min(1) < CUT) & (T[..., 2].max(1) > -31)
        for t, mat in zip(T[keep], [mt for mt, k in zip(mats, keep) if k]):
            if "glass" in mat:
                continue
            polys.append(np.stack([t[:, 0], t[:, 2]], 1))
            cols.append(mat_color(mat))
            ys.append(t[:, 1].max())
    order = np.argsort(ys)
    fig, ax = plt.subplots(figsize=(15, 15.5), dpi=110)
    fig.patch.set_facecolor("#0c1022")
    ax.set_facecolor("#0c1022")
    ax.add_collection(PolyCollection([polys[i] for i in order], facecolors=[cols[i] for i in order], edgecolors=[cols[i] for i in order], linewidths=0.3))

    def tag(x, z, s, c="#0c1022", size=12):
        ax.text(x, z, s, color="white", fontsize=size, ha="center", va="center", weight="bold", zorder=9,
                bbox=dict(boxstyle="round,pad=0.3", fc=c, ec="white", lw=1))

    for i, e in enumerate(k for k in L if k["name"].startswith("DockNumber")):
        tag(e["X"], -30.7, "DOCK %d" % (i + 1), "#12707c", 11)
    tag(0, -28.6, "ORDER", "#12707c", 14)
    tag(-7.4, -21.6, "INSPECT", "#c86010", 14)
    tag(-11.4, -13.4, "STORE", "#b01c24", 11)
    tag(-6.2, -16.0, "BOB'S BAY", "#7a6000", 13); tag(-6.2, -12.6, "RESCUE PAD", "#0b8a20", 10); tag(-6.2, -7.2, "RACK FOR HEAVY THINGS", "#0b8a20", 10)
    tag(10.2, -13.2, "COLD STORE", "#1b3fb4", 14)
    tag(8.6, -7.0, "PACK", "#6a2bb0", 14)
    tag(15.0, -8.5, "CTB SUPPLY", "#6a2bb0", 13)
    tag(-8.4, -6.4, "READY TO LOAD", "#0b8a20", 13)
    tag(0, 0.35, "roll-up door to the main hall", "#4a2080", 11)
    sizes = {"Alpha": (2.2, 2.2), "Bravo": (1.6, 4.35), "Golf": (4.4, 1.2), "Bob": (11.3, 1.6)}
    for e in L:
        if e["kind"] == "spot":
            nm = e["name"][5:]
            w, d = sizes[nm]
            ax.add_patch(Rectangle((e["X"] - w / 2, e["Z"] - d / 2), w, d, fill=False, ec="#ffe14a", lw=2, ls="--", zorder=8))
            off = {"Alpha": (0, 0), "Bravo": (0, 1.2), "Golf": (0, 0), "Bob": (0, 0)}[nm]
            tag(e["X"] + off[0], e["Z"] + off[1], nm.upper(), "#7a6000", 10)
        elif e["kind"] == "path":
            p = np.array([[float(a) for a in q.split(",")] for q in e["text"].split(";")])
            ax.plot(-p[:, 0], p[:, 2], color="#ffffff", lw=1.2, ls=":", zorder=7)
    import route_check as rc
    if "Foxtrot" in rc.run.maps:
        yes = rc.run.maps["Foxtrot"][0]
        rgba = np.zeros(yes.shape + (4,))
        rgba[yes] = (1, 1, 1, 0.38)
        ax.imshow(rgba, extent=(rc.X0, rc.X0 + yes.shape[1] * rc.CELL, rc.Z0 + yes.shape[0] * rc.CELL, rc.Z0), origin="upper", zorder=6, interpolation="nearest")
    ax.set_xlim(-14, 19)
    ax.set_ylim(1.2, -31.6)
    ax.set_aspect("equal")
    ax.axis("off")
    ax.set_title("LLASO warehouse, roof off (dashed yellow = your robots' spots, dotted = belt paths, shading = where Foxtrot's middle can go)", color="white", fontsize=15)
    fig.tight_layout()
    fig.savefig(os.path.join(os.path.dirname(core.HERE), "layout_preview.png"), facecolor=fig.get_facecolor())
    plt.close(fig)
