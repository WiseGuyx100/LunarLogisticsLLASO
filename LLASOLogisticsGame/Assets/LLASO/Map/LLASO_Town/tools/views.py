"""Looks at the finished town from where players stand, and counts how much bare baseplate they could see.

python3 views.py <LLASO_Facility.obj> <LLASO_Warehouse.obj> <LLASO_Exterior folder> <output folder>   (needs moderngl)
"""
import json, os, re, sys
import numpy as np
from PIL import Image
import core, gl, host


def scene(fac, wh, ext, w=960, h=540):
    S = gl.Scene(core.TEX_DIR, w, h)
    mats = dict(re.findall(r"newmtl (\S+).*?map_Kd \.\./Textures/(\S+)\.png", open(os.path.join(core.MODEL_DIR, core.MTL_NAME)).read(), re.S))
    cs = open(os.path.join(core.SCRIPT_DIR, "TownLayout.cs")).read()
    num = r"([-\d.]+)f"
    cache = {}

    def model(n):
        if n not in cache:
            cache[n] = gl.load_obj(os.path.join(core.MODEL_DIR, n + ".obj"))
        return cache[n]
    batch = {}
    glow = lambda m: 1.0 if "back_" in m else .8 if any(k in m for k in ("sign", "shop", "aisle", "poster")) else 0.0

    def put(n, x, y, z, r, s=1.0):
        for m, a in model(n).items():
            b = a.copy(); b[:, :3] *= s
            batch.setdefault(m, []).append(gl.moved(b, x, y, z, r))
    for g, nm, m, k, x, y, z, r, a, e in re.findall(r'I\("(\w+)", "(\w+)", "(\w+)", "(\w+)", %s, %s, %s, %s, %s, "([^"]*)"\)' % ((num,) * 5), cs):
        put(m, float(x), float(y), float(z), float(r), float(a) if k == "tree" else 1.0)
        if k == "ferris":
            cab = e.split(";")
            for i in range(12):
                t = 2 * np.pi * i / 12
                put(cab[i % 3], float(x) + 11 * np.cos(t), float(y) + 11 * np.sin(t), float(z), float(r))
    put("BackroomsFigure", -78 - 7.6, .06, -8.6 - 4.6, 90)        # one of the places it can be
    paths = [[(float(a), float(b)) for a, b in re.findall(r"Vector2\(%s, %s\)" % (num, num), p)] for p in re.findall(r"new\[\] \{ (.*?) \},\n", cs)]
    for p, m, s, v in re.findall(r'path = (\d+), model = "(\w+)", start = %s, speed = %s' % (num, num), cs):
        P = np.array(paths[int(p)] + paths[int(p)][:1])
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]
        t = float(s) * d[-1]
        i = np.searchsorted(d, t, side="right") - 1
        q, dr = P[i] + (P[i + 1] - P[i]) * (t - d[i]) / (d[i + 1] - d[i]), P[i + 1] - P[i]
        yaw = np.degrees(np.arctan2(dr[0], dr[1]))
        walk = m.startswith("Walker")
        put(m, q[0], .15 if walk else .03, q[1], yaw)
        if walk:
            for o in (-.1, .1):
                put(m + "_Leg", q[0] + o * np.cos(np.radians(yaw)), .97, q[1] - o * np.sin(np.radians(yaw)), yaw)
    for m, a in batch.items():
        S.add(np.concatenate(a), tex=mats[m], glow=glow(m), tag=100)
    hb = {}
    for m, d, a in host.load(fac, wh, ext):
        hb.setdefault((m, d), []).append(a)
    for (m, d), a in hb.items():
        a = np.concatenate(a)
        glass = "lass" in m
        t = os.path.join(d, "tex_" + m[2:]) if d else None
        S.add(a, tex=t if t and os.path.exists(t + ".png") else None, color=host.FCOL.get(m, (150, 150, 160)), tint=(1, 1, 1, .16 if glass else 1), tag=50, cull=not ("chainlink" in m))
    q = [(-530, 0, -550), (470, 0, -550), (470, 0, 450), (-530, 0, 450)]
    base = np.array([p + (0, 1, 0, 0, 0) for p in (q[0], q[2], q[1], q[0], q[3], q[2])], "f4")
    S.add(base, color=(60, 210, 60), tag=200, cull=False)
    return S


VIEWS = {   # name: eye, yaw, pitch
    "lobby_door": ((56.7, 1.7, -43.6), 180, 0), "lobby_window": ((60.4, 1.7, -43.8), 200, 0), "office_window": ((47.9, 6.0, -43.6), 180, -2),
    "office_window_left": ((51.9, 6.0, -44.0), 215, -4), "office_side_window": ((45.6, 6.0, -40.3), 270, -3), "gallery_window": ((75, 1.75, -44.0), 170, 2), "gallery_window_2": ((81, 1.75, -44.0), 150, 2),
    "upstairs_right": ((87.2, 6.1, -43.9), 160, -3), "hallway_end": ((93.2, 6.0, -30), 90, -4), "forecourt": ((57, 1.7, -50), 180, 3), "forecourt_east": ((60, 1.7, -53), 110, 2), "forecourt_west": ((85, 1.7, -53), 255, 2),
    "yard_gate": ((-15, 1.7, -8.6), 270, 2), "yard_north": ((-6, 1.7, 6), 350, 4), "yard_north_west": ((0, 1.7, 5), 315, 4), "yard_south_west": ((0, 1.7, -22), 235, 4), "yard_south": ((14, 1.7, -24), 180, 4),
    "patio": ((14, 1.7, -27), 200, 2), "yard_from_dock": ((9, 1.7, -8.6), 270, 0), "hall_to_rocket": ((50, 1.7, -8.6), 90, 9), "hangar_deck": ((64, 6.05, 20), 0, 5), "see_backrooms": ((-70, 2.2, -8.6), 270, 6), "see_backrooms_road": ((-40, 1.7, -8.6), 270, 3), "see_tj": ((14, 2, -70), 188, 9), "see_art": ((103, 2, -66), 160, 10), "see_diner": ((-35, 3, -60), 185, 2),
    "see_west": ((-60, 2.5, -30), 245, 6), "see_homes": ((-25, 3, 44), 350, 4), "see_east": ((118, 3, -20), 70, 14), "see_garden": ((96, 6.0, -30), 100, -2), "see_plush": ((74.6, 1.5, -51.2), 108, -16), "see_park": ((-24, 4, 12), 300, -4), "see_apartments": ((60, 4, 34), 20, 14),
    "see_fountain": ((62, 3.5, -46), 135, -8), "hall_sky": ((70, 1.7, 5), 0, 25)}
SEALED = ["lobby_door", "office_window", "office_side_window", "gallery_window", "upstairs_right", "hallway_end", "forecourt", "yard_gate", "yard_north", "yard_south", "hangar_deck", "hall_to_rocket"]


def seal(S):
    """Full circle from each spot, also from 2 m higher than anyone can stand. Existing walls are left out, so this is stricter than the game."""
    keep = S.items
    S.items = [i for i in keep if i[6] != 50]
    import build_town as bt                    # floors and yard concrete count as covered ground
    rows = json.load(open(os.path.join(core.HERE, "src", "footprint.json")))
    q = []
    for j, r in enumerate(rows):
        for m in re.finditer("1+", r):
            x0, x1, z0, z1 = bt.X0 + m.start() * bt.CELL, bt.X0 + m.end() * bt.CELL, bt.Z0 + j * bt.CELL, bt.Z0 + (j + 1) * bt.CELL
            c = [(x0, .03, z0), (x1, .03, z0), (x1, .03, z1), (x0, .03, z1)]
            q += [c[k] + (0, 1, 0, 0, 0) for k in (0, 2, 1, 0, 3, 2)]
    S.add(np.array(q, "f4"), color=(0, 0, 0), tag=100, cull=False)
    S.size(480, 480)
    worst = {}
    for n in SEALED:
        (x, y, z), _, _ = VIEWS[n]
        for up in (0, 2):
            bare = tot = 0
            spots = []
            for yaw in range(0, 360, 60):
                im = np.asarray(S.render((x, y + up, z), yaw, 0, 62, ids=True))[..., 0]
                b = im == 200
                bare += b.sum(); tot += im.size
                if b.any():
                    r = np.argwhere(b)
                    spots.append((yaw, int(b.sum()), int(r[:, 0].min())))
            worst[(n, up)] = (bare, tot, spots)
    S.items = keep
    return worst


if __name__ == "__main__":
    S = scene(*sys.argv[1:4])
    out = sys.argv[4]
    os.makedirs(out, exist_ok=True)
    for n, (e, y, p) in VIEWS.items():
        S.render(e, y, p, 62).save(os.path.join(out, n + ".png"))
    S.render((22, 400, -12), 0, -89.9, ortho=160).save(os.path.join(out, "plan.png"))
    S.render((-150, 95, -170), 42, -24, 50).save(os.path.join(out, "air_sw.png"))
    S.render((190, 95, 150), 222, -24, 50).save(os.path.join(out, "air_ne.png"))
    for k, (b, t, s) in seal(S).items():
        print(k, "bare %.3f%%" % (100 * b / t), s)
