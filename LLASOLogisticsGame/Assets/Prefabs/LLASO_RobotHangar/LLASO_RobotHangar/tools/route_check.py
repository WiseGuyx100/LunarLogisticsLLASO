"""Can every robot drive from its bay to every work place in the hangar, and out into the main hall?

Each robot is a rectangle (its real size in GameTest plus 7 cm all round). Everything lower than the robot is an obstacle.
"""
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import label
from scipy.signal import fftconvolve

CELL, NDIR, MARGIN = 0.05, 24, 0.07        # their capsules are up to 7 cm wider than the body on each side
X0, X1, Z0, Z1 = 12.0, 40.0, 5.0, 48.0
SKIP = ("HangarFloorPaint", "FloorEmblem")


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
    from build_hangar import DOCK_Z, FOX_X, ROBOTS, BODY, TURN, build_layout
    LAYOUT = build_layout()
    probs = []
    tests = [(k, v) for k, v in ROBOTS.items()] + [("Foxtrot at scale 1.65", tuple(v * 1.65 / 2 for v in ROBOTS["Foxtrot"]))]
    for nm, (w, l, h) in tests:
        r = nm.split()[0]
        e = next(e for e in LAYOUT if e["kind"] == "spot" and e["extra"].split(";")[0] == r)
        _, back, front, _ = BODY[r]
        mid = (front - back) / 2 * (h / ROBOTS[r][2])                     # the pivot isn't the middle of the robot
        start = (e["X"] - mid, e["Z"]) if e["rot"] == 90 else (e["X"], e["Z"] + mid)
        seen = reach(obstacles(objs, 0.0, h + 0.05), w, l, start)
        run.maps[nm] = seen
        zz, xx = np.nonzero(seen)
        pts = {"repair dock": (FOX_X, DOCK_Z), "main lane": (29.5, 27.0), "main hall": (14.5, 27.0)}
        if r != "Foxtrot":
            pts.update({"upgrade turntable": TURN, "paint booth": (34.4, 44.0)})
            for o in LAYOUT:
                if o["kind"] == "spot" and "Foxtrot" not in o["extra"] and o is not e:
                    pts["front of %s's bay" % o["extra"]] = (32.0, o["Z"])
        n = 0
        for p, (x, z) in pts.items():
            gap = np.hypot(X0 + xx * CELL - x, Z0 + zz * CELL - z).min() if len(xx) else 99
            n += gap < 0.45
            if gap >= 0.45:
                if nm == "Foxtrot" and p == "main hall":
                    print("   (Foxtrot at scale 2 is %.2f m tall and the hangar opening is 4.00 m, so it can't leave at that size)" % h)
                    continue
                probs.append("%s can't get to the %s (%.1f m short)" % (nm, p, gap))
        print("%-22s %.2f x %.2f x %.2f m: reaches %d of %d places" % (nm, w, l, h, n, len(pts)))
    return probs


run.maps = {}
