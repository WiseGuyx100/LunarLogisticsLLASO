"""Cuts the hangar models that move or can be carried into parts, for Resources/HangarParts.bytes.

Every triangle, normal and picture place is the same as in the OBJ files. A part is what props.py made while m.tag had
its name; the rest of a model is the part "". usage: python3 pieces.py
"""
import os
import struct
import sys

import numpy as np

import props
import textures
from core import ASSET_ROOT

MODELS = ("BatteryRack", "RepairDock", "PartsRack", "WheelRack", "ToolChest", "UpgradeRing", "ModuleWall", "PaintBooth", "PaintShelf",
          "DressUpWall", "ShellRack")
OUT = os.path.join(ASSET_ROOT, "Resources", "HangarParts.bytes")
text = lambda t: struct.pack("<B", len(t)) + t.encode()


def corners(pts, uvs, n, kind):
    c = [(tuple(p), tuple(getattr(p, "n", None) or n), tuple(uv)) for p, uv in zip(pts, uvs)]
    return [c] if kind == "tri" else [[c[0], c[1], c[2]], [c[0], c[2], c[3]]]


def pivot(tag, lo, hi):
    """Carried things turn round the middle of their bottom, fans round their middle, the rest round the model's own zero."""
    if tag.split("_")[0] in ("battery", "module", "can", "hat", "panel", "wheel", "cable", "toolbox"):
        return np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
    if tag.startswith(("fan", "bow")):
        return (lo + hi) / 2
    return np.zeros(3)


def pack(m):
    m.separate_coplanar()
    parts = {}
    for mat, items in m.groups.items():
        for (kind, pts, uvs, n), tag in zip(items, m.tags[mat]):
            ln = max(1e-9, sum(v * v for v in n) ** .5)
            parts.setdefault(tag, {}).setdefault(mat, []).extend(corners(pts, uvs, tuple(v / ln for v in n), kind))
    out = text(m.name) + struct.pack("<i", len(parts))
    count = 0
    for tag, mats in parts.items():
        allp = np.array([c[0] for t in mats.values() for tri in t for c in tri])
        piv = pivot(tag, allp.min(0), allp.max(0))
        idx, rows, subs = {}, [], []
        for mat, tris in mats.items():
            s = []
            for tri in tris:
                for c in tri:
                    k = tuple(np.round(np.r_[np.array(c[0]) - piv, c[1], c[2]], 5))
                    if k not in idx:
                        idx[k] = len(rows)
                        rows.append(k)
                    s.append(idx[k])
            subs.append((mat, s))
            count += len(tris)
        a = np.array(rows)
        assert len(a) < 65536
        pos, nor, uv = a[:, :3], a[:, 3:6], a[:, 6:]
        lo, sz = pos.min(0), np.maximum(np.ptp(pos, 0), 1e-6)
        ul, us = uv.min(0), np.maximum(np.ptp(uv, 0), 1e-6)
        out += text(tag) + struct.pack("<3fi", *piv, len(a)) + struct.pack("<6f4f", *lo, *sz, *ul, *us)
        out += np.round((pos - lo) / sz * 65535).astype("<u2").tobytes()
        out += np.round(nor / np.linalg.norm(nor, axis=1)[:, None] * 127).astype("i1").tobytes()
        out += np.round((uv - ul) / us * 65535).astype("<u2").tobytes() + struct.pack("<i", len(subs))
        for mat, s in subs:
            out += text(mat) + struct.pack("<i", len(s)) + np.array(s, "<u2").tobytes()
    return out, count, sorted(parts)


# The screens that are live in Play, in their own pixels, without the values that the game draws on top.
SCREENS = ["scr_batt", "scr_crew", "scr_map", "scr_power", "scr_desk_a", "scr_desk_b", "scr_desk_c", "scr_upgrade", "sign_repair"] + [
    "scr_" + n.lower() for n in textures.CREW]


def screens():
    """textures.py draws them once more, but the batteries stay empty and nothing is written into Textures."""
    got = {}
    keep = textures.save, textures.battery, textures.solid
    textures.save = lambda img, name, scale=2: got.__setitem__(name, img)
    textures.solid = lambda *a, **k: None
    textures.battery = lambda d, x, y, w, h, c, level=1.0, cells=5: keep[1](d, x, y, w, h, c, 0, cells)
    try:
        textures.make_textures()
    finally:
        textures.save, textures.battery, textures.solid = keep
    out = struct.pack("<i", len(SCREENS))
    for n in SCREENS:
        img = got[n].convert("RGB")
        if len(img.getcolors(1 << 20)) > 256:
            img = img.quantize(256).convert("RGB")
        a = np.array(img)
        colors, index = np.unique(a.reshape(-1, 3), axis=0, return_inverse=True)
        out += text(n) + struct.pack("<HHH", a.shape[1], a.shape[0], len(colors)) + colors.astype("u1").tobytes() + index.ravel().astype("u1").tobytes()
        print("%-12s %d x %d" % (n, a.shape[1], a.shape[0]))
    return out


def main():
    made = {m.name: m for m in props.build_all()}
    data = b"HNG1" + struct.pack("<i", len(MODELS))
    for name in MODELS:
        d, n, tags = pack(made[name])
        data += d
        print("%-12s %5d triangles: %s" % (name, n, ", ".join(t or "(rest)" for t in tags)))
    data += screens()
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as fh:
        fh.write(data)
    print(len(data), "bytes")


if __name__ == "__main__":
    sys.dont_write_bytecode = True
    main()
