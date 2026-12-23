"""Can every robot drive to every place it has to work at?

Each robot is a rectangle (its real size in GameTest plus 10 cm all round) that drives forward and backward and turns on
the spot. Everything lower than the robot is an obstacle. Starts in the hall doorway and floods the whole floor.
"""
import numpy as np
from PIL import Image, ImageDraw
from scipy.signal import fftconvolve

CELL, NDIR, MARGIN = 0.1, 24, 0.10
X0, X1, Z0, Z1 = -13.4, 18.6, -31.0, 6.0
SKIP = ("Floor", "Roof", "Ducts", "LightBars", "Exterior", "CraneRunway")


def obstacles(objs, h):
    img = Image.new("1", (int((X1 - X0) / CELL), int((Z1 - Z0) / CELL)))
    d = ImageDraw.Draw(img)
    for nm, T in objs:
        if nm in SKIP or nm.startswith(("FloorText", "FloorPaint")) or nm.endswith("Curtain"):
            continue
        for t in T[(T[..., 1].max(1) > 0.06) & (T[..., 1].min(1) < h)]:
            d.polygon([((x - X0) / CELL, (z - Z0) / CELL) for x, z in t[:, [0, 2]]], fill=1, outline=1)
    a = np.array(img)
    a[int((-29.9 - Z0) / CELL)] = True                         # docks: robots stay inside
    a[int((0 - Z0) / CELL):, :int((-5.9 - X0) / CELL)] = True   # hall side of the door
    a[int((0 - Z0) / CELL):, int((5.9 - X0) / CELL):] = True
    return a


def footprint(w, l, th):
    r = int(np.ceil(np.hypot(w, l) / 2 / CELL)) + 1
    z, x = np.mgrid[-r:r + 1, -r:r + 1] * CELL
    return (np.abs(x * np.cos(th) - z * np.sin(th)) <= w / 2) & (np.abs(x * np.sin(th) + z * np.cos(th)) <= l / 2)


def shift(a, dz, dx):
    out = np.zeros_like(a)
    H, W = a.shape
    out[max(dz, 0):H + min(dz, 0), max(dx, 0):W + min(dx, 0)] = a[max(-dz, 0):H + min(-dz, 0), max(-dx, 0):W + min(-dx, 0)]
    return out


def reach(ob, w, l):
    angs = [2 * np.pi * k / NDIR for k in range(NDIR)]
    free = []
    for th in angs[:NDIR // 2]:
        free.append(fftconvolve(ob.astype(np.float32), footprint(w + 2 * MARGIN, l + 2 * MARGIN, th).astype(np.float32), mode="same") < 0.5)
    free = np.array(free)                                     # a rectangle looks the same turned half way
    n = len(free)
    seen = np.zeros_like(free)
    zi, xi = int((2.6 - Z0) / CELL), int((0 - X0) / CELL)
    seen[0, zi, xi] = free[0, zi, xi]
    steps = []
    for th in angs[:n]:
        k = 1.0 / max(abs(np.sin(th)), abs(np.cos(th)))
        steps.append({(int(round(np.cos(th) * k * m)), int(round(np.sin(th) * k * m))) for m in (1, 2, 3)})
    while True:
        new = seen.copy()
        for i in range(n):
            for dz, dx in steps[i]:
                new[i] |= shift(seen[i], dz, dx) | shift(seen[i], -dz, -dx)
        for i in range(n):
            new[i] |= seen[(i + 1) % n] | seen[(i - 1) % n]
        new &= free
        if (new == seen).all():
            return seen, free
        seen = new


def run(objs, L, verbose=True):
    from build_warehouse import ROBOTS
    pts = {e["name"][6:]: (e["X"], e["Z"]) for e in L if e["name"].startswith("Point_")}
    for e in L:
        if e["name"].startswith(("RackRed", "RackCold", "ReceivingDesk", "ProblemItemsShelf", "InspectionTable")):
            pts[e["name"]] = (e["X"], e["Z"])
    probs = []
    for nm, (w, l, h) in ROBOTS.items():
        seen, free = reach(obstacles(objs, h + 0.05), w, l)
        any_, turn = seen.any(0), seen.all(0)
        zz, xx = np.nonzero(any_)
        X, Z = X0 + xx * CELL, Z0 + zz * CELL
        bad = []
        for p, (x, z) in pts.items():
            gap = np.hypot(X - x, Z - z).min() - l / 2 if len(X) else 99
            if gap > 1.3:
                bad.append("%s (%.1f m short)" % (p, gap))
        area = any_[int((-29.8 - Z0) / CELL):int((-0.7 - Z0) / CELL)].sum() * CELL ** 2
        if verbose:
            print("%-8s %.2f x %.2f m: reaches %d of %d places, can turn right round on %.0f m2" % (nm, w, l, len(pts) - len(bad), len(pts), turn.sum() * CELL ** 2))
        if bad:
            probs.append("%s can't get to %s" % (nm, ", ".join(bad)))
        run.maps[nm] = (any_, turn, area)
    return probs


run.maps = {}
