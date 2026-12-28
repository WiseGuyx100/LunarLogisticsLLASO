"""Finds flickering faces inside each model and buildings, cars or trees that stand in each other or in the road."""
import math
import sys
import numpy as np
import build_town as bt
import core


def tris(m):
    """Triangles, and for each the colour it shows (two touching faces of one plain colour can't be told apart)."""
    out, look = [], []
    for mat, items in m.groups.items():
        for kind, p, uv, n in items:
            plain = mat if mat in core.PALETTE else None
            for t in range(1, len(p) - 1):
                out.append([p[0], p[t], p[t + 1]])
                look.append(plain or len(look))
    return np.array(out, float), look


def flat_pairs(T, look):
    """Same-facing faces on (nearly) the same plane that overlap by more than a sliver."""
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    ln = np.linalg.norm(n, axis=1)
    k = ln > 1e-7
    look = [c for c, q in zip(look, k) if q]
    T, n = T[k], n[k] / ln[k][:, None]
    d = (n * T[:, 0]).sum(1)
    b = {}
    for i in range(len(T)):
        key = tuple(np.round(n[i], 2) + 0.0)
        for q in (math.floor(d[i] / .02), math.floor(d[i] / .02) + 1):
            b.setdefault((key, q), []).append(i)
    bad = set()
    for ids in b.values():
        for x in range(len(ids)):
            for y in range(x + 1, len(ids)):
                i, j = ids[x], ids[y]
                if abs(d[i] - d[j]) > .0045 or (i, j) in bad or look[i] == look[j]:
                    continue
                a = int(np.argmax(np.abs(n[i])))
                o = [c for c in range(3) if c != a]
                P, Q = T[i][:, o], T[j][:, o]
                if (P.max(0) - .01 < Q.min(0)).any() or (Q.max(0) - .01 < P.min(0)).any():
                    continue
                sep = False
                for A in (P, Q):
                    for e in range(3):
                        v = A[(e + 1) % 3] - A[e]
                        w = np.array([-v[1], v[0]]) / (np.linalg.norm(v) + 1e-9)
                        p, q = P @ w, Q @ w
                        if p.max() < q.min() + .01 or q.max() < p.min() + .01:
                            sep = True
                if not sep:
                    bad.add((i, j))
    return [(T[i].mean(0).round(2).tolist(), T[j].mean(0).round(2).tolist()) for i, j in bad]


def corners(o, box, shrink=0.0):
    t = math.radians(o["rot"])
    out = []
    for x, z in ((box[0] + shrink, box[1] + shrink), (box[2] - shrink, box[1] + shrink), (box[2] - shrink, box[3] - shrink), (box[0] + shrink, box[3] - shrink)):
        out.append((o["x"] + x * math.cos(t) + z * math.sin(t), o["z"] - x * math.sin(t) + z * math.cos(t)))
    return np.array(out)


def square(o, r=.3):
    return np.array([(o["x"] + a, o["z"] + b) for a, b in ((-r, -r), (r, -r), (r, r), (-r, r))])


def hit(P, Q):
    for A in (P, Q):
        for e in range(len(A)):
            v = A[(e + 1) % len(A)] - A[e]
            w = np.array([-v[1], v[0]])
            p, q = P @ w, Q @ w
            if p.max() <= q.min() or q.max() <= p.min():
                return False
    return True


if __name__ == "__main__":
    sys.argv = sys.argv[:1]
    models, g, paths, M = bt.main()
    n = 0
    for name, m in models.items():
        if name.startswith(("Forest", "Hills", "MiniPlush", "Trees_", "Street_", "ParkedCars_")):
            continue
        b = flat_pairs(*tris(m))
        if b:
            n += len(b)
            print("flicker", name, len(b), b[:3])
    objs = []
    for o in bt.SINGLE:
        if o["group"] == "Ground" or o["kind"] in ("ferris", "bob", "small"):
            continue
        b = bt.BOX[o["model"]]
        if o["group"] == "Trees" and "Tree" in o["model"]:
            b = tuple(c * o["a"] * .72 for c in b)            # crowns may touch each other, not a wall
        if o["model"].startswith(("StreetLamp", "StreetSign", "StopSign")):
            b = (-.12, -.12, .12, .12)                        # only the pole: the rest is overhead
        objs.append((o, corners(o, b, .05)))
    for i in range(len(objs)):
        for j in range(i + 1, len(objs)):
            a, b = objs[i], objs[j]
            if {a[0]["group"], b[0]["group"]} <= {"Trees"} or abs(a[0]["x"] - b[0]["x"]) + abs(a[0]["z"] - b[0]["z"]) > 90:
                continue
            names = a[0]["model"] + " " + b[0]["model"]
            if names.count("StreetSign") == 2 or "Car_" in names and ("CometGas" in names or "House_" in names):
                continue                                      # crossing blades on one pole; cars at the pumps and in the drives
            ca, cb = a[1], b[1]
            for me, other in ((a, b), (b, a)):                # low things may stand under a crown, not in the trunk
                if "Tree_" in me[0]["model"] and models[other[0]["model"]].hi[1] < 3.4:
                    t = square(me[0])
                    ca, cb = (t, cb) if me is a else (ca, t)
            if hit(ca, cb):
                n += 1
                print("overlap", [(o["model"], o["x"], o["z"]) for o in (a[0], b[0])])
    # nothing may stand in a lane or on somebody's walking line
    for pi, p in enumerate(paths):
        w = 1.35 if pi < 2 else .4
        for (x0, z0), (x1, z1) in zip(p, p[1:] + p[:1]):
            L = math.hypot(x1 - x0, z1 - z0)
            if L < .01:
                continue
            u, v = (x1 - x0) / L, (z1 - z0) / L
            R = np.array([(x0 - v * w, z0 + u * w), (x1 - v * w, z1 + u * w), (x1 + v * w, z1 - u * w), (x0 + v * w, z0 - u * w)])
            for o, c in objs:
                if "Tree_" in o["model"]:
                    c = square(o)
                if hit(R, c):
                    n += 1
                    print("in the way of path", pi, o["model"], o["x"], o["z"])
    foot = [[c == "1" for c in r] for r in __import__("json").load(open("src/footprint.json"))]
    for o, c in objs:
        for x, z in c:
            i, j = int((x - bt.X0) / bt.CELL), int((z - bt.Z0) / bt.CELL)
            if 0 <= j < len(foot) and 0 <= i < len(foot[0]) and foot[j][i]:
                n += 1
                print("inside the facility", o["model"], o["x"], o["z"])
                break
    print("problems:", n)
