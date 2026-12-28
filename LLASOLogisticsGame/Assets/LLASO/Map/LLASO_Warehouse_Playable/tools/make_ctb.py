#!/usr/bin/env python3
"""Builds the 6.0 CTB and the flat 2.0 CTB from the team's own CTB models (needs numpy, trimesh, shapely, mapbox_earcut).

    python3 tools/make_ctb.py <folder with CTB_Box_Square.obj and CTB_Box_Long.obj>

Uses the same fitting as the team's CargoBoxMaker: rims, pockets and edges keep their real thickness and only the flat
walls stretch. Sizes come from the CTB table in RackBuilder.cs. Writes Models/CTB_*.obj (one object each, no material:
the Unity builder puts the team's CargoBody and Rim_* materials on them).
"""
import os
import sys

import numpy as np
import trimesh
from shapely.geometry import Polygon, box

OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Models")
ZONES = {"Square": ((-0.100, 0.100), (-0.105, 0.005), (-0.100, 0.100)), "Long": ((-0.325, 0.325), (-0.105, 0.005), (-0.100, 0.100))}
SIX = (0.897, 0.533, 0.819)            # x, height, z of the 6.0 CTB
FLAT = (0.850, 0.248, 0.502)           # two 1.0 CTBs side by side
INNER = (0.856, 0.508, 0.750)          # room inside the 6.0 for 2 x 3 upright 1.0 CTBs
FLOOR = 0.012
LID = 0.125                            # height of the lid


def load(path):
    V, objs, cur = [], {}, None
    for line in open(path):
        s = line.split()
        if not s:
            continue
        if s[0] == "o":
            cur = objs.setdefault(s[1], [])
        elif s[0] == "v":
            V.append([float(a) for a in s[1:4]])
        elif s[0] == "f":
            i = [int(a.split("/")[0]) - 1 for a in s[1:]]
            cur += [[i[0], i[k], i[k + 1]] for k in range(1, len(i) - 1)]
    V = np.array(V)
    return {k: trimesh.Trimesh(V, np.array(f), process=True) for k, f in objs.items()}


def fit(objs, zones, size):
    allv = np.concatenate([m.vertices for m in objs.values()])
    mn, mx = allv.min(0), allv.max(0)
    c = (mn + mx) / 2
    lo = np.array([z[0] for z in zones]) + c
    hi = np.array([z[1] for z in zones]) + c
    border = (lo - mn) + (mx - hi)
    size = np.array(size, float)
    u = min(1.0, (0.85 * size / border).min())
    out = {}
    for k, m in objs.items():
        v = m.vertices
        a = -size / 2 + (v - mn) * u
        b = size / 2 - (mx - v) * u
        mid = -size / 2 + (lo - mn) * u + (v - lo) * (size - u * border) / (hi - lo)
        out[k] = trimesh.Trimesh(np.where(v <= lo, a, np.where(v >= hi, b, mid)), m.faces, process=False)
    return out


def liner(y0, y1, up):
    """Inside faces of the cavity between y0 and y1. up: open at the top (tray) or at the bottom (lid)."""
    m = trimesh.creation.box(extents=(INNER[0], y1 - y0, INNER[2]))
    m.apply_translation((0, (y0 + y1) / 2, 0))
    m.invert()
    m.update_faces(m.face_normals[:, 1] < 0.9 if not up else m.face_normals[:, 1] > -0.9)
    return m


def ring(body, y, up):
    """Flat rim between the outside of the crate and the cavity."""
    sec = body.section(plane_origin=(0, y, 0), plane_normal=(0, 1, 0))
    loops = [Polygon(d[:, [0, 2]]) for d in sec.discrete]
    outer = max(loops, key=lambda p: p.area)
    face = outer.difference(box(-INNER[0] / 2, -INNER[2] / 2, INNER[0] / 2, INNER[2] / 2))
    parts = []
    for g in getattr(face, "geoms", [face]):
        v, f = trimesh.creation.triangulate_polygon(g, engine="earcut")
        m = trimesh.Trimesh(np.c_[v[:, 0], np.full(len(v), y), v[:, 1]], f, process=False)
        if (m.face_normals[:, 1].mean() > 0) != up:
            m.invert()
        parts.append(m)
    return trimesh.util.concatenate(parts)


def write(name, m):
    """Flat-shaded triangles (hard edges, like the team's CTBs). Every model is symmetric, so Unity's x flip doesn't matter."""
    m = trimesh.Trimesh(m.vertices, m.faces, process=False)
    m.update_faces(m.nondegenerate_faces())
    m = trimesh.Trimesh(m.vertices[m.faces].reshape(-1, 3), np.arange(len(m.faces) * 3).reshape(-1, 3), process=False)
    with open(os.path.join(OUT, name + ".obj"), "w") as fh:
        fh.write("# %s, metres, fitted from the team's CTB_Box models by tools/make_ctb.py\no %s\n" % (name, name))
        for v in m.vertices:
            fh.write("v %.5f %.5f %.5f\n" % tuple(v))
        for n in m.face_normals:
            fh.write("vn %.4f %.4f %.4f\n" % tuple(n))
        for i in range(len(m.faces)):
            fh.write("f " + " ".join("%d//%d" % (i * 3 + k + 1, i + 1) for k in range(3)) + "\n")
    print(name, len(m.faces), "triangles", m.extents.round(4).tolist())


def main(src):
    six = fit(load(os.path.join(src, "CTB_Box_Square.obj")), ZONES["Square"], SIX)
    flat = fit(load(os.path.join(src, "CTB_Box_Long.obj")), ZONES["Long"], FLAT)
    for k in ("Body", "Rim"):
        write("CTB_6U_" + k, six[k])
        write("CTB_2U_Flat_" + k, flat[k])
    # the open version: a crate and a separate lid with one cavity through both
    half = SIX[1] / 2
    cut, y0 = half - LID, -half + FLOOR
    y1 = y0 + INNER[1]
    n = np.array([0, 1.0, 0])
    body, rim = six["Body"], six["Rim"]
    for tag, sign, up, a, b in (("Crate", -1, True, y0, cut), ("Lid", 1, False, cut, y1)):
        part = body.slice_plane((0, cut, 0), n * sign)
        out = trimesh.util.concatenate([part, liner(a, b, up), ring(body, cut, up)])
        bands = [r for r in rim.split(only_watertight=False) if (r.vertices[:, 1].mean() - cut) * sign > 0]
        for nm, m in (("Body", out), ("Rim", trimesh.util.concatenate(bands) if bands else None)):
            if m is None:
                continue
            m = m.copy()
            m.apply_translation((0, -cut if tag == "Lid" else half, 0))       # origins: crate on its floor, lid on its rim
            write("CTB_6U_Open_%s_%s" % (tag, nm), m)
    print("room inside", INNER, "lid seam at", round(half + cut, 4), "above the bottom")


if __name__ == "__main__":
    main(sys.argv[1])
