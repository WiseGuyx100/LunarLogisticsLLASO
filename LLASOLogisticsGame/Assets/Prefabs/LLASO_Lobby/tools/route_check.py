"""Can every robot drive to every place in the lobby, the gallery and the upstairs hallway?

Each robot is a rectangle (its real size in GameTest plus 7 cm all round). Everything lower than the robot is an obstacle.
"""
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import label
from scipy.signal import fftconvolve

CELL, NDIR, MARGIN = 0.05, 24, 0.07        # their capsules are up to 7 cm wider than the body on each side
X0, X1, Z0, Z1 = -40.0, -17.0, 2.0, 54.0
SKIP = ("WelcomeMat", "StarRug", "FloorEmblem")
FLOORS = {
    1: ((-19.0, 15.0), {"main entrance": (-34.0, 15.0), "elevator, floor 1": (-23.53, 11.2), "reception": (-30.4, 18.8), "lounge": (-26.2, 8.0),
                        "gallery": (-23.6, 34.0), "moon base": (-24.8, 40.6), "hall side of the gallery": (-19.0, 39.0), "bag sizes": (-30.0, 45.2), "gallery stairs": (-23.7, 50.0)}),
    2: ((-23.53, 11.2), {"office door": (-23.6, 11.9), "break room door": (-23.2, 16.7), "meeting room door": (-23.2, 23.2), "comms door": (-23.2, 31.2),
                         "data door": (-23.5, 45.9), "server door": (-23.5, 50.0), "bridge": (-22.6, 27.7)})}


def obstacles(objs, y, h):
    img = Image.new("1", (int((X1 - X0) / CELL), int((Z1 - Z0) / CELL)))
    d = ImageDraw.Draw(img)
    for nm, T in objs:
        if nm in SKIP:
            continue
        for t in T[(T[..., 1].max(1) > y + 0.06) & (T[..., 1].min(1) < y + h)]:
            d.polygon([((x - X0) / CELL, (z - Z0) / CELL) for x, z in t[:, [0, 2]]], fill=1, outline=1)
    return np.array(img)


def footprint(w, l, th):
    r = int(np.ceil(np.hypot(w, l) / 2 / CELL)) + 1
    z, x = np.mgrid[-r:r + 1, -r:r + 1] * CELL
    return (np.abs(x * np.cos(th) - z * np.sin(th)) <= w / 2) & (np.abs(x * np.sin(th) + z * np.cos(th)) <= l / 2)


def reach(ob, w, l, start):
    free = np.array([fftconvolve(ob.astype(np.float32), footprint(w + 2 * MARGIN, l + 2 * MARGIN, np.pi * k / 12).astype(np.float32), mode="same") < 0.5
                     for k in range(NDIR // 2)])
    lab, _ = label(np.concatenate([free, free, free]))        # three half turns, so turning wraps round
    lab = lab[len(free):2 * len(free)]
    zi, xi = int((start[1] - Z0) / CELL), int((start[0] - X0) / CELL)
    ids = set(lab[:, zi - 5:zi + 6, xi - 5:xi + 6].ravel()) - {0}
    return np.isin(lab, list(ids)).any(0) if ids else np.zeros(ob.shape, bool)


def run(objs):
    from build_lobby import F2, ROBOTS
    probs = []
    for nm, (w, l, h) in ROBOTS.items():
        n = m = 0
        for fl, (start, pts) in FLOORS.items():
            seen = reach(obstacles(objs, F2 * (fl - 1), h + 0.05), w, l, start)
            run.maps[nm, fl] = seen
            zz, xx = np.nonzero(seen)
            for p, (x, z) in pts.items():
                m += 1
                gap = np.hypot(X0 + xx * CELL - x, Z0 + zz * CELL - z).min() if len(xx) else 99
                n += gap < 0.45
                if gap >= 0.45:
                    bare = reach(obstacles([o for o in objs if o[0].startswith("fac:")], F2 * (fl - 1), h + 0.05), w, l, start)
                    zb, xb = np.nonzero(bare)
                    if not len(xb) or np.hypot(X0 + xb * CELL - x, Z0 + zb * CELL - z).min() >= 0.45:
                        print("   (the empty building is already too narrow for %s at the %s)" % (nm, p))
                        continue
                    probs.append("%s can't get to the %s (%.1f m short)" % (nm, p, gap))
        print("%-8s %.2f x %.2f m: reaches %d of %d places" % (nm, w, l, n, m))
    return probs


run.maps = {}
