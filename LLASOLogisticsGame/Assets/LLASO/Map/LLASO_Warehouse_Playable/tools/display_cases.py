#!/usr/bin/env python3
"""Glass for the CTBs that are only there to look at (CTB supply room). Writes Models/CTBGlass_*.obj.

    python3 tools/display_cases.py

CTBGlass_Shelf goes over a CTBShelf (same origin, back = -Z). CTBGlass_Tanks and CTBGlass_Suits stand on the floor against
the wall: origin on the wall side, middle of the width, front = +Z. WarehouseGlass.cs puts them in the scene.
Panes are thin boxes, slanted streaks 6 mm in front of them give them the shine.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import core
from core import Model
from props import CTB_SHELF_LEVELS

# m_curtain_glass: the panes, clearer than the other glass here (WarehouseGlass.cs makes the material). m_glass: the streaks.
FRAME, GLASS, SHINE, DARK, GLOW = "m_purple", "m_curtain_glass", "m_glass", "m_black", "m_glow_white"
T = 0.012                                               # a pane


def shine(m, x0, x1, y0, y1, z, side=None):
    """Two slanted streaks in front of a pane. side: the pane looks to +X or -X, x is z then."""
    w, h = x1 - x0, y1 - y0
    lean = min(h * 0.45, w * 0.4)
    for a, b in ((0.16, 0.13), (0.36, 0.045)):
        xa, xb = x0 + w * a, x0 + w * (a + b)
        lo, hi = y0 + h * 0.07, y1 - h * 0.07
        pts = [(xa, lo), (xb, lo), (xb + lean, hi), (xa + lean, hi)]
        if side is None:
            m.quad(SHINE, [(x, y, z + 0.006) for x, y in pts], (0, 0, 1))
        else:
            m.quad(SHINE, [(z + side * 0.006, y, x) for x, y in pts], (side, 0, 0))


def shelf():
    m = Model("CTBGlass_Shelf")
    w, d = 1.45, 0.36
    top = 3.0
    levels = list(CTB_SHELF_LEVELS)
    for i, y in enumerate(levels):
        up = levels[i + 1] - 0.09 if i + 1 < len(levels) else top
        for x0, x1 in ((-w + 0.06, -0.03), (0.03, w - 0.06)):
            m.box(x0, y, 0.318, x1, up, 0.318 + T, GLASS)
            shine(m, x0, x1, y, up, 0.318 + T)
            # a thin light over every compartment
            m.box(x0 + 0.04, up - 0.012 if up == top else up + 0.034, 0.2, x1 - 0.04, up if up == top else up + 0.05, 0.24, GLOW)
    for s in (-1, 1):
        x = s * (w - 0.03)
        m.box(x - T / 2, 0.06, -d + 0.06, x + T / 2, top, d - 0.06, GLASS)
        shine(m, -d + 0.06, d - 0.06, 0.06, top, x + s * T / 2, s)
    m.box(-w - 0.02, top, -d, w + 0.02, top + 0.07, d + 0.02, FRAME)
    return m


def floor_case(name, w, d, h, posts):
    """posts: x of the uprights between the two corners, where nothing stands."""
    m = Model(name)
    x0, x1, t = -w / 2, w / 2, 0.05
    ups = [x0] + [p - t / 2 for p in posts] + [x1 - t]
    # plinth, uprights, top frame
    m.box(x0, 0, d - t, x1, 0.09, d + 0.015, DARK)
    for x in (x0 - 0.015, x1 - t):
        m.box(x, 0, 0, x + t + 0.015, 0.09, d - t, DARK)
    for x in ups:
        m.box(x, 0.09, d - t, x + t, h - t, d, FRAME)
    for x in (x0, x1 - t):
        m.box(x, 0.09, 0, x + t, h - t, t, FRAME)
        m.box(x, h - t, 0, x + t, h, d, FRAME)
    m.box(x0 + t, h - t, d - t, x1 - t, h, d, FRAME)
    m.box(x0 + t, h - t, 0, x1 - t, h, t, FRAME)
    m.box(x0 + t + 0.03, h - t - 0.014, d - t + 0.008, x1 - t - 0.03, h - t, d - 0.008, GLOW)
    # glass: front, sides, top
    for a, b in zip(ups, ups[1:]):
        z = d - t / 2
        m.box(a + t, 0.09, z - T / 2, b, h - t - 0.014, z + T / 2, GLASS)
        shine(m, a + t, b, 0.09, h - t - 0.014, z + T / 2)
    for s in (-1, 1):
        x = s * (w / 2 - t / 2)
        m.box(x - T / 2, 0.09, t, x + T / 2, h - t, d - t, GLASS)
        shine(m, t, d - t, 0.09, h - t, x + s * T / 2, s)
    m.box(x0 + t, h - t / 2 - T / 2, t, x1 - t, h - t / 2 + T / 2, d - t, GLASS)
    return m


# The size of each floor case and where its uprights go. In the room (file coordinates): wall z, middle x.
# Tanks: 14.2, 15.1 and the closed 6.0 CTB at 16.35. Suits: 13.85, 14.5, the 6.0 CTB's lid at 15.3 and the open 6.0 CTB at 16.35.
# x here is Unity's: minus the file's.
CASES = {"CTBGlass_Tanks": (15.38, -13.266, 3.16, 1.03, (14.65, 15.64)), "CTBGlass_Suits": (15.19, -3.734, 3.54, 1.06, (14.825, 15.825))}
HEIGHT = 1.62


def models():
    out = [shelf()]
    for name, (x, z, w, d, posts) in CASES.items():
        s = -1 if z < -8 else 1                          # against the south wall it is not turned, against the north wall it is
        out.append(floor_case(name, w, d, HEIGHT, sorted(s * (p - x) for p in posts)))
    return out


if __name__ == "__main__":
    for m in models():
        m.write(os.path.join(core.MODEL_DIR, m.name + ".obj"))
        print(m.name, [round(v, 3) for v in m.lo], [round(v, 3) for v in m.hi])
