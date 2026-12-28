#!/usr/bin/env python3
"""LLASO town: everything outside the windows.

Run: python3 build_town.py [LLASO_Facility.obj LLASO_Warehouse.obj LLASO_Exterior folder]   (needs Pillow and numpy)
Writes Textures, Models + Town.mtl and Scripts/TownLayout.cs. The three optional paths are only needed to refresh
src/footprint.json (where the existing site stands, so the town's ground stays out of it).

COORDINATES: GameTest world metres. x runs along the main hall (warehouse at x 12..42, hall at 45..93), z across it.
The builder turns the whole town with the facility if the facility was moved. rot = Unity yaw of a prop's front (+Z).
"""
import glob
import json
import sys

import numpy as np

import shops
import street
import textures
from core import *  # noqa: F401,F403
from kit import Wall

CELL = .5
X0, Z0, X1, Z1 = -112.0, -130.0, 156.0, 106.0                 # flat town; the hills start here
RING = (-68.0, -66.0, 128.0, 48.0)                            # centre lines of the ring road
HALF, WALK = 5.0, 2.5
BACK = dict(w=30.0, e=11.5, s=30.0, n=30.0)                   # depth of the hills on each side
MATS = {"G": ("m_grass", 6, .05), "R": ("m_asphalt_road", 8, .03), "P": ("m_asphalt_lot", 8, .03), "S": ("m_sidewalk", 3, .15), "V": ("m_pavers", 3, .06),
        "W": ("m_pond", 6, .02), "M": ("m_mulch", 3, .07), "B": ("m_teal", 3, .065), "U": ("m_grass", 6, .015)}       # U: lawn tucked under the edge of existing slabs
L, BLOCKERS = [], []


def P(group, model, x, z, rot=0, y=None, kind="prop", a=0.0, b=0.0, name=None, extra=""):
    L.append(dict(group=group, model=model, name=name or model, x=x, z=z, y=y, rot=rot % 360, kind=kind, a=a, b=b, extra=extra))


# ------------------------------------------------------------------ ground

def paint():
    nx, nz = int((X1 - X0) / CELL), int((Z1 - Z0) / CELL)
    g = np.full((nz, nx), "G")

    def r(t, x0, z0, x1, z1):
        g[max(0, int(round((z0 - Z0) / CELL))):int(round((z1 - Z0) / CELL)), max(0, int(round((x0 - X0) / CELL))):int(round((x1 - X0) / CELL))] = t
    a, b, c, d = RING
    k, w = HALF, HALF + WALK
    # sidewalks first, asphalt over them
    r("S", a - w - 2.5, b - w, c + w, d + w)
    r("G", a + w, b + w, c - w, d - w)
    r("S", X0, b - w, a, b + w)                                # west exit
    r("S", c - w, d, c + w, Z1)                                # north exit
    r("S", -14 - 4 - 2, d, -14 + 4 + 2, 88)                    # Crater Court
    r("S", -23, 78, -5, 92)
    for q in ((a - k, b - k, c + k, b + k), (a - k, d - k, c + k, d + k), (a - k, b - k, a + k, d + k), (c - k, b - k, c + k, d + k), (X0, b - k, a, b + k), (c - k, d, c + k, Z1),
              (-18, d, -10, 80), (-21, 80, -7, 90)):
        r("R", *q)
    r("R", -63, -15.5, -60.5, -1.5)                            # mouth of the truck road
    # car parks south of Tranquility Blvd
    r("P", -11, -86, 100, -73.5)
    r("S", -11, -86, 100, -83)
    for x in (-5, 33, 90):
        r("P", x - 3.5, -73.5, x + 3.5, -71)
    r("P", -32, -80, -12, -73.5)                               # diner
    r("P", -62, -84, -34, -73.5)                               # petrol station
    for x in (-57, -39, -22):
        r("P", x - 3, -73.5, x + 3, -71)
    r("V", 99, -80, 118, -73.5)                                # artist store's little square
    r("V", -79, -62, -75.5, 49)                                # west shops
    # staff car park inside the ring, with its drive
    r("P", 6, -56, 41, -33)
    r("P", 20, -58.5, 27, -56)
    r("P", 20, -61, 27, -58.5)
    # forecourt
    r("V", 53, -58.5, 60.5, -44)
    r("V", 60.5, -56, 84, -49)
    # rocket garden paths, sports court, playground, tank pad, launch pad
    r("V", 97, -43, 120.5, -40.5)
    r("V", 107.5, -58.5, 110, -27)
    r("B", -57, 20, -43, 36)
    r("M", -36, 20, -20, 34)
    r("S", 97, 12, 119, 40)
    r("S", 135.5, -20, 156, 3)
    # drives of the houses
    for x in (-56.2 + 7.7, -35.4 - 7.7, 6.8 + 8.2, 28.2 - 7.7):
        r("S", x - 2, 53, x + 2, 61.5)
    for z in (-54, -36, 20, 38):
        s = 7.7 if z in (-54, 20) else -7.7
        r("S", 133, z + s - 2, 141.5, z + s + 2)
    # pond
    zz, xx = np.mgrid[0:nz, 0:nx]
    X, Z = X0 + (xx + .5) * CELL, Z0 + (zz + .5) * CELL
    e = ((X + 40) / 14) ** 2 + ((Z + 38) / 8) ** 2 + .12 * np.sin(np.arctan2(Z + 38, X + 40) * 3)
    g[(e < 1.16) & (g == "G")] = "M"
    g[e < 1] = "W"
    foot = np.array([[c == "1" for c in row] for row in json.load(open(os.path.join(HERE, "src", "footprint.json")))])
    g[foot] = "."
    near = foot.copy()                                         # cells of the existing site within 1 m of the open
    for ax in (0, 1):
        for k in (-2, -1, 1, 2):
            near &= np.roll(foot, k, ax)
    g[foot & ~near] = "U"
    return g


def height(g, x, z):
    i, j = int((x - X0) / CELL), int((z - Z0) / CELL)
    if 0 <= j < g.shape[0] and 0 <= i < g.shape[1] and g[j, i] != ".":
        return MATS[g[j, i]][2]
    return .05


def ground(g):
    """Every patch is a flat rectangle next to its neighbours, never on top of one, so nothing can flicker."""
    m = Model("TownGround")
    nz, nx = g.shape
    done = np.zeros_like(g, bool)
    for j in range(nz):
        i = 0
        while i < nx:
            t = g[j, i]
            if done[j, i] or t == ".":
                i += 1
                continue
            e = i
            while e < nx and g[j, e] == t and not done[j, e] and e - i < 96:
                e += 1
            f = j + 1
            while f < nz and f - j < 96 and (g[f, i:e] == t).all() and not done[f, i:e].any():
                f += 1
            done[j:f, i:e] = True
            mat, tile, y = MATS[t]
            q = [(X0 + a * CELL, y, Z0 + b * CELL) for a, b in ((i, j), (e, j), (e, f), (i, f))]
            m.quad(mat, q, (0, 1, 0), [(p[0] / tile, p[2] / tile) for p in q])
            i = e
    H = np.array([[MATS[c][2] if c != "." else 0 for c in row] for row in g])
    side = {v[2]: v[0] for v in MATS.values()}
    side[MATS["S"][2]] = "m_offwhite"
    for ax in (0, 1):                                          # kerbs, and thin edges wherever two levels meet
        A = H if ax == 0 else H.T
        for k in range(1, A.shape[0]):
            dif = A[k] - A[k - 1]
            s = 0
            while s < len(dif):
                if abs(dif[s]) < .004:
                    s += 1
                    continue
                e = s
                while e < len(dif) and dif[e] == dif[s] and A[k][e] == A[k][s]:
                    e += 1
                lo, hi = sorted((A[k][s], A[k - 1][s]))
                sg = -1 if dif[s] > 0 else 1
                if ax == 0:
                    z = Z0 + k * CELL
                    q, n = [(X0 + s * CELL, lo, z), (X0 + e * CELL, lo, z), (X0 + e * CELL, hi, z), (X0 + s * CELL, hi, z)], (0, 0, sg)
                else:
                    x = X0 + k * CELL
                    q, n = [(x, lo, Z0 + s * CELL), (x, lo, Z0 + e * CELL), (x, hi, Z0 + e * CELL), (x, hi, Z0 + s * CELL)], (sg, 0, 0)
                m.quad(side[round(hi, 3)], q, n, [(p[0] / 6 + p[2] / 6, p[1] / 6) for p in q])
                s = e
    return m


def markings():
    m = Model("RoadPaint")
    Y = .045
    up = (0, 1, 0)

    def r(c, x0, z0, x1, z1):
        m.quad(c, [(x0, Y, z0), (x1, Y, z0), (x1, Y, z1), (x0, Y, z1)], up)

    def line(ax, at, p0, p1, c="m_paint_yellow", w=.12, dash=None):
        p = p0
        while p < p1:
            q = min(p1, p + (dash or p1 - p0))
            r(c, *((p, at - w / 2, q, at + w / 2) if ax == "x" else (at - w / 2, p, at + w / 2, q)))
            p = q + (dash * 1.3 if dash else 0)
    a, b, c, d = RING
    k = HALF + 1
    for s in (-.14, .14):
        line("x", b + s, a + k + 5, c - k - 5); line("x", b + s, X0, a - k - 5)
        line("x", d + s, a + k, c - k - 5)
        line("z", a + s, b + k + 5, -20); line("z", a + s, 3, d - k)
        line("z", c + s, b + k, d - k - 5); line("z", c + s, d + k + 5, Z1)
    line("z", -14, d + k, 78, dash=2)
    for s in (-1, 1):                                          # edge lines
        e = s * (HALF - .35)
        line("x", b + e, a + k + 5, c - k - 5, "m_paint_white", .1); line("x", d + e, a + k, c - k - 5, "m_paint_white", .1)
        line("z", a + e, b + k + 5, d - k, "m_paint_white", .1); line("z", c + e, b + k, d - k - 5, "m_paint_white", .1)

    def zebra(ax, cx, cz):
        for i in range(8):
            q = -4.35 + i * 1.16
            r("m_paint_white", *((cx - 1.5, cz + q, cx + 1.5, cz + q + .58) if ax == "x" else (cx + q, cz - 1.5, cx + q + .58, cz + 1.5)))
    zebra("x", a + k + 2.6, b); zebra("x", a - k - 2.6, b); zebra("z", a, b + k + 2.6)
    zebra("x", c - k - 2.6, d); zebra("z", c, d + k + 2.6)
    zebra("x", 56.75, b)                                       # facility to the shops
    zebra("z", a, 2.6)
    # parking bays
    for i in range(38):
        x = -9.5 + i * 2.8
        if not any(abs(x - q) < 4.4 for q in (-5, 33, 90)):
            r("m_paint_white", x - .05, -78.6, x + .05, -73.8)
    for row, z0, z1 in ((0, -55.6, -50.8), (1, -45.6, -40.8), (2, -38.2, -33.4)):
        for i in range(13):
            x = 7 + i * 2.75
            if row or abs(x - 23.5) > 4.4:
                r("m_paint_white", x - .05, z0, x + .05, z1)
    for i in range(7):
        r("m_paint_white", -31 + i * 2.9 - .05, -79.4, -31 + i * 2.9 + .05, -76)
    # basketball court
    Y = .075
    for q in ((-56.6, 20.4, -43.4, 20.5), (-56.6, 35.5, -43.4, 35.6), (-56.6, 20.5, -56.5, 35.5), (-43.5, 20.5, -43.4, 35.5), (-56.5, 27.95, -43.5, 28.05)):
        r("m_paint_white", *q)
    for z0, z1 in ((20.5, 25), (31, 35.5)):
        r("m_orange", -51.8, z0, -48.2, z1)
    return m


# ------------------------------------------------------------------ hills

def hill_y(x, z):
    dx = (X0 - x) / BACK["w"] if x < X0 else (x - X1) / BACK["e"] if x > X1 else 0
    dz = (Z0 - z) / BACK["s"] if z < Z0 else (z - Z1) / BACK["n"] if z > Z1 else 0
    t = max(dx, dz)
    if t <= 0:
        return 0.0
    if t >= 1:
        return 0.0
    f = min(1, t / .6)
    f = f * f * (3 - 2 * f) if t <= .6 else math.cos((t - .6) / .4 * math.pi / 2)
    n = 3.2 * math.sin(x * .031 + 1.3) + 2.6 * math.sin(z * .043 + .5) + 1.8 * math.sin((x + z) * .083)
    return f * ((12.5 if dx == t and x > X1 else 17) + n)


def hills():
    m = Model("Hills")
    xs = sorted(set([X0 - BACK["w"] * i / 7 for i in range(8)] + [X0 + (X1 - X0) * i / 54 for i in range(55)] + [X1 + BACK["e"] * i / 5 for i in range(6)]))
    zs = sorted(set([Z0 - BACK["s"] * i / 7 for i in range(8)] + [Z0 + (Z1 - Z0) * i / 47 for i in range(48)] + [Z1 + BACK["n"] * i / 7 for i in range(8)]))
    sg = lambda x, z: _nrm((hill_y(x - .5, z) - hill_y(x + .5, z), 1, hill_y(x, z - .5) - hill_y(x, z + .5)))
    for x0, x1 in zip(xs, xs[1:]):
        for z0, z1 in zip(zs, zs[1:]):
            if x0 >= X0 - 1e-6 and x1 <= X1 + 1e-6 and z0 >= Z0 - 1e-6 and z1 <= Z1 + 1e-6:
                continue
            q = [smooth_point((x, .05 + hill_y(x, z), z), sg(x, z)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
            uv = [(p[0] / 16, p[2] / 16) for p in q]
            m.tri("m_forest", [q[0], q[1], q[2]], (0, 1, 0), uv[:3])
            m.tri("m_forest", [q[0], q[2], q[3]], (0, 1, 0), [uv[0], uv[2], uv[3]])
    return m


def _nrm(v):
    k = math.sqrt(sum(c * c for c in v))
    return tuple(c / k for c in v)


def forest():
    """About a thousand cheap trees, baked into chunks."""
    rnd = random.Random(21)
    chunks, pts = {}, []
    ax0, ax1, az0, az1 = X0 - BACK["w"], X1 + BACK["e"], Z0 - BACK["s"], Z1 + BACK["n"]
    tries = 0
    while tries < 9000:
        tries += 1
        x, z = rnd.uniform(ax0 + 2, ax1 - 1.5), rnd.uniform(az0 + 2, az1 - 2)
        inside = min(x - X0, X1 - x, z - Z0, Z1 - z)
        if inside > -1.5:
            continue
        if (abs(z - RING[1]) < 11 and X0 - 17 < x < X0) or (abs(x - RING[2]) < 11 and Z1 < z < Z1 + 17):      # tunnels
            continue
        if any((x - a) ** 2 + (z - b) ** 2 < 14 for a, b in pts):
            continue
        pts.append((x, z))
        h = rnd.uniform(7, 12.5)
        key = (int((x - ax0) // 100), int((z - az0) // 100))
        c = chunks.setdefault(key, Model("Forest_%d%d" % key))
        street.forest_tree(c, x, .05 + hill_y(x, z) - .4, z, h, len(pts))
    return [chunks[k] for k in sorted(chunks)]


# ------------------------------------------------------------------ layout

def layout(g):
    rnd = random.Random(5)
    S = "Shops"
    # south side, straight across from the lobby
    P(S, "HomeDepot", 71, -86.0); P(S, "TJMaxx", 10, -86.0); P(S, "ArtistStore", 108.5, -80)
    P(S, "CraterDiner", -22, -80.5); P(S, "CometGas", -48, -83)
    # west side: what you see through the truck gate
    P(S, "TheBackrooms", -78, -8.6, 90)
    for n, z in (("Starcade", -52), ("GravityBooks", -39), ("MoonPizza", -27.2), ("PetalPushers", 10), ("OrbitDonuts", 20.6), ("SpinCycle", 32), ("TideAndStarCafe", 43.5)):
        P(S, n, -78, z, 90)
    H = "Homes"
    P(H, "House_Blue", -56.2, 61, 180); P(H, "House_White", -35.4, 61, 180); P(H, "House_Yellow", 6.8, 61, 180); P(H, "House_Sage", 28.2, 61, 180)
    P(H, "House_Rose", -27, 82, 90); P(H, "House_Blue", -1, 82, 270); P(H, "House_White", -14, 95, 180)
    P(H, "House_Rose", 141, -54, 270); P(H, "House_Sage", 141, -36, 270); P(H, "House_White", 141, 38, 270); P(H, "House_Yellow", 141, 20, 270)
    P(H, "Apartments_Brick", 56, 60, 180); P(H, "Apartments_Tan", 81, 60, 180); P(H, "Apartments_Dark", 106, 60, 180)
    T = "Skyline"
    P(T, "Tower_Blue", 68, 84, 180); P(T, "Tower_Warm", 97, 85, 180); P(T, "Tower_Dark", 42, 86, 180); P(T, "Tower_Dark", -95.5, 24, 90)
    P(T, "Tower_Blue", -21, -107); P(T, "Tower_Warm", -47, -108); P(T, "Tower_Warm", -95.5, -40, 90)
    P(T, "WaterTower", -98, 66, 60)
    P(T, "FerrisFrame", -62, 91, 180)
    P(T, "FerrisWheel", -62, 91, 180, y=14.05, kind="ferris", a=3.0, extra="FerrisCabin_red;FerrisCabin_yellow;FerrisCabin_blue")
    P(T, "LaunchRocket", 146.5, -8.6, 180)
    for x, z in ((103, 19), (112.5, 19), (103, 30), (112.5, 30)):
        P(T, "TankSphere", x, z)
    P(T, "TunnelPortal", X0 - 1, RING[1], 90); P(T, "TunnelPortal", RING[2], Z1 + 1, 180)

    # facility forecourt
    F = "Forecourt"
    for i in range(12):
        x = 47.2 + i * 4
        if x < 94:
            P(F, "IronFence", x, -58.75)
    for x in (45.2, 93.8):
        for z in (-56.7, -52.7, -48.7):
            P(F, "IronFence", x, z, 90)
    for x in (47.4, 51.42, 63.4, 67.5, 71.6, 75.7, 79.8, 83.9, 88):
        P(F, "Hedge", x, -57.9)
    P(F, "MoonFountain", 72, -52.5)
    P(F, "FlagPole_US", 64.5, -55, 0); P(F, "FlagPole_LLASO", 80, -55, 0)
    for x in (66.6, 77.4):
        P(F, "Bench", x, -52.5, 90 if x < 70 else 270)
    P(F, "MiniPlush_Coco", 77.42, -52.03, 270, y=.532, kind="small")       # on the bench, facing the fountain
    for x in (62.7, 68, 76, 82):
        P(F, "FlowerBed", x, -47.6)
    P(F, "FlowerBed", 51.6, -51.5, 90)
    P(F, "Tree_Round", 91.3, -55.2, 40)                        # kept to the corner: the other spots block office windows
    for x, z in ((47.3, -55), (47.2, -47.2), (87.5, -52.5), (91.6, -47.4)):
        P(F, "Bush", x, z, rnd.randrange(360))
    BLOCKERS.extend([(69.5, -58.75, 49, .3), (45.2, -51.8, .3, 14), (93.8, -51.8, .3, 14)])
    P(F, "MonumentSign", 34, -60 + 2.7, 180); P(F, "MonumentSign", -56.5, -20.5, 270)

    # staff car park
    C = "ParkedCars"
    cars = list(street.CARS)

    def park(x, z, rot, chance=.72):
        if rnd.random() < chance:
            P(C, "Car_" + rnd.choice(cars), x + rnd.uniform(-.12, .12), z + rnd.uniform(-.2, .2), rot)
    for row, z, rot in ((0, -53.2, 180), (1, -43.2, 0), (2, -35.8, 180)):
        for i in range(12):
            x = 8.375 + i * 2.75
            if row or abs(x - 23.5) > 4.6:
                park(x, z, rot, .66)
    for i in range(37):
        x = -8.1 + i * 2.8
        if not any(abs(x - q) < 5.4 for q in (-5, 33, 90)) and x < 98:
            park(x, -76.2, rnd.choice((0, 180)), .7)
    for i in range(6):
        if abs(-29.55 + i * 2.9 + 22) > 4.2:
            park(-29.55 + i * 2.9, -77.4, 180, .8)
    P(C, "Car_Taxi", -45.6 - 5, -80.3, 90); P(C, "Car_Pickup_White", -41, -85.8, 270)
    for m_, x, z, rot in (("Sedan_Red", -48.5, 58.7, 180), ("SUV_Silver", 15.0, 58.7, 180), ("Van_White", 20.5, 58.8, 0), ("Pickup_Blue", 138.7, -46.3, 90), ("Sedan_Teal", 138.7, 30.3, 270)):
        P(C, "Car_" + m_, x, z, rot)
    P(C, "BoxTruck", 97.3, -79.0 + 1, 0)

    # rocket garden
    R = "RocketGarden"
    P(R, "GardenRocket", 103, -35); P(R, "GardenCapsule", 114.5, -35, 200); P(R, "GardenLander", 103.4, -49.4, 30); P(R, "GardenRocket", 115, -49)
    for x, z, r in ((108.7, -30, 180), (99, -39.4, 180), (118.6, -39.4, 180)):
        P(R, "Bench", x, z, r)
    for x in (100, 117):
        P(R, "FlowerBed", x, -45)

    # park and pond
    K = "Park"
    P(K, "BasketballHoop", -50, 20.9, 0); P(K, "BasketballHoop", -50, 35.1, 180)
    P(K, "Playground", -30.5, 26, 270)
    for x, z, r in ((-38, 27, 90), (-41.5, 24, 270), (-41.5, 32, 270), (-40, -27.2, 180), (-26, -47.5, 315), (-55, -47, 45)):
        P(K, "Bench", x, z, r)
    for x, z, r in ((-44, -36, 40), (-42.6, -37, 60), (-34, -41, 200), (-46.5, -41, 300), (-37, -35, 110)):
        P(K, "Duck", x, z, r, y=.02, kind="bob")

    # street furniture on the ring
    U = "Street"
    a, b, c, d = RING
    e = HALF + .7
    for x in range(-50, 121, 21):
        P(U, "StreetLamp", x, b + e, 180); P(U, "StreetLamp", x + 10, d - e, 0)
    for z in (-48, -26, 6, 28):
        P(U, "StreetLamp", a + e, z, 270)
    for z in (-46, -24, -2, 20):
        P(U, "StreetLamp", c - e, z, 90)
    for x, z in ((40.5, b - e), (-71, b - e - .3), (-34, d - e), (c + e, 8)):
        P(U, "Hydrant", x, z)
    for x, z, r in ((44, b - e - .3, 0), (a - e - .6, 7.6, 90), (30, d + e + .3, 180)):
        P(U, "Mailbox", x, z, r)
    for x, z in ((62, b + e), (47, b - e - .3), (a - e - .6, -17.6), (a - e - .6, 29), (108, b - e - .3)):
        P(U, "TrashCan", x, z)
    P(U, "BusStop", 14, b + 8.1, 180)
    P(U, "BusStop", -59.9, -24.5, 270, name="BusStop_TruckGate")
    for x, z, r in ((a + 5.6, .2, 90), (-9.2, d + 5.7, 0), (a - 5.8, b + 6.6, 270), (c + 5.6, d + 5.8, 0)):
        P(U, "StopSign", x, z, r)
    for m_, x, z, r in (("tranq", a + 5.6, b + 5.6, 0), ("luna", a + 5.6, b + 5.6, 90), ("tranq", c - 5.6, b + 5.6, 0), ("orbit", c - 5.6, b + 5.6, 90), ("apollo", c - 5.6, d - 5.6, 0),
                        ("orbit", c - 5.6, d - 5.6, 90), ("apollo", a + 5.6, d - 5.6, 0), ("luna", a + 5.6, d - 5.6, 90), ("crater", -20.4, d + 5.6, 90)):
        P(U, "StreetSign_" + m_, x, z, r, y=.52 if m_ in ("luna", "orbit") else .15)         # crossing blades: one above the other
    for z in (-43.2, -19.6, 18, 40):
        P(U, "Bench", -74.3, z, 90)

    # trees
    T = "Trees"
    occupied = [(o["x"], o["z"]) for o in L]

    def tree(x, z, kind=None, s=None):
        P(T, "Tree_" + (kind or rnd.choice(("Oak", "Oak", "Round", "Gold"))), x, z, rnd.randrange(360), kind="tree", a=s or round(rnd.uniform(.85, 1.2), 2))
    for x in range(-55, 121, 12):                               # street trees, kept off the shop fronts
        if not (-10 < x < 30 or 44 < x < 95):
            tree(x, b + 7.4 + .8)
    for x in (-34, 37, 42.5, 119.6):
        tree(x, b - 9.2 if x < 90 else b - 9.0, "Round")
    for z in (-58, -45.6, -33.4, -22, 4.6, 15.6, 26.4, 37.6):
        tree(-74.4, z, "Round", .8)
    for x in range(-52, 120, 11):
        tree(x, d - 8.6)
        if abs(x + 14) > 7 and not any(abs(x - q) < 3.4 for q in (-48.5, -43.1, 15.0, 20.5)) and x not in (-30, 58, 80):
            tree(x, d + 8.8, "Round", .8)
    for z in range(-50, 40, 12):
        tree(c - 8.6, z)
        if not (-24 < z < 8) and not any(abs(z - q) < 3.4 for q in (-46.3, -43.7, 27.7, 30.3)):
            tree(c + 8.8, z, "Round", .8)
    for x, z in ((-56, -30), (-57, -40), (-52, -52), (-38, -54), (-25, -52), (-24, -33), (-30, -23), (-45, -22), (-54, 4), (-46, 3), (-36, 5), (-27, 4), (-57, 13), (-40, 14), (-28, 15),
                 (-18, 38), (-8, 30), (2, 36), (12, 28), (22, 36), (32, 30), (40, 37), (-10, 18), (4, 18), (18, 17), (30, 18), (40, 18), (48, 35), (58, 36), (68, 35), (78, 36), (88, 35),
                 (3, -36), (3, -46), (2, -54), (-8, -36), (-14, -44), (-6, -50), (-18, -34), (119, -30), (98.5, -56), (119, -56), (119.5, 5)):
        tree(x, z)
    # back gardens and the gaps behind the first row of buildings
    def clear(x, z, r):
        for o in L:
            w = BOX.get(o["model"])
            if not w or o["group"] in ("Trees", "ParkedCars"):
                continue
            t = math.radians(o["rot"])
            dx, dz = x - o["x"], z - o["z"]
            lx, lz = dx * math.cos(t) - dz * math.sin(t), dx * math.sin(t) + dz * math.cos(t)
            if w[0] - r < lx < w[2] + r and w[1] - r < lz < w[3] + r:
                return False
        return True
    n = 0
    pts = [(o["x"], o["z"]) for o in L if o["group"] == "Trees"]
    for _ in range(6000):
        x, z = rnd.uniform(X0 + 2, X1 - 2), rnd.uniform(Z0 + 2, Z1 - 2)
        if RING[0] - 9 < x < RING[2] + 9 and RING[1] - 9 < z < RING[3] + 9:
            continue
        i, j = int((x - X0) / CELL), int((z - Z0) / CELL)
        if (g[max(0, j - 3):j + 4, max(0, i - 3):i + 4] != "G").any():
            continue
        if any((x - p) ** 2 + (z - q) ** 2 < 30 for p, q in pts) or not clear(x, z, 3.4):
            continue
        pts.append((x, z))
        tree(x, z, rnd.choice(("Pine", "Pine", "Oak", "Gold", "Round")), round(rnd.uniform(.9, 1.35), 2))
        n += 1
        if n >= 170:
            break
    for x, z in ((14, -31), (28, -30.6), (36, -30.8), (96, -26), (96, 38), (119.6, 9.5), (-58, 38), (-20.5, 14), (43, 20)):
        P(T, "Bush", x, z, rnd.randrange(360))
    for o in L:
        if o["y"] is None:
            o["y"] = height(g, o["x"], o["z"])


def rounded(x0, z0, x1, z1, r, ccw):
    pts = []
    for cx, cz, t0 in ((x1 - r, z0 + r, -90), (x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180)):
        for i in range(7):
            t = math.radians(t0 + i * 15)
            pts.append((round(cx + r * math.cos(t), 2), round(cz + r * math.sin(t), 2)))
    return pts if ccw else pts[::-1]


def movers():
    """(path, model, start 0..1, speed). Traffic keeps right; everybody on one path goes at one speed, so nobody bumps."""
    a, b, c, d = RING
    o, w = 2.35, 6.6
    paths = [rounded(a - o, b - o, c + o, d + o, 6.5, True), rounded(a + o, b + o, c - o, d - o, 4.5, False),
             rounded(a - w - 1.0, b - w - .2, c + w, d + w, 1.0, True), rounded(a + w, b + w, c - w, d - w, 1.0, False)]
    M = []
    A = ["Car_Sedan_Red", "Car_SUV_Silver", "Bus", "Car_Taxi", "Car_Pickup_White", "Car_Sedan_Blue", "Car_Van_Red", "Car_SUV_Black", "Car_Sedan_White"]
    B = ["Car_Sedan_Teal", "BoxTruck", "Car_SUV_Green", "Car_Sedan_White", "Car_Pickup_Blue", "Car_Taxi", "Car_Van_White", "Car_Sedan_Red", "Car_SUV_Silver"]
    J = random.Random(2)
    for p, S, v in ((0, A, 8.5), (1, B, 7.8)):
        for i, n in enumerate(S):
            M.append((p, n, round((i + J.uniform(-.25, .25)) / len(S) % 1, 4), v))
    W = "ABCDE"
    for p, n, v in ((2, 9, 1.3), (3, 6, 1.2)):
        for i in range(n):
            M.append((p, "Walker_" + W[(i + p) % 5], round((i + J.uniform(-.3, .3)) / n % 1, 4), v))
    k = next(i for i, q in enumerate(M) if q[0] == 3)
    M[k] = (3, "Walker_Rusty") + M[k][2:]                      # the inner loop runs right past the forecourt and the truck gate
    return paths, M


BOX, SINGLE = {}, []


def merge(models):
    """Trees, street furniture and parked cars become a few big pieces. Hundreds of small objects are what makes a scene slow."""
    global L
    SINGLE[:] = L
    keep, cells = [], {}
    for o in L:
        if o["group"] in ("Trees", "Street", "ParkedCars") and o["model"] != "BusStop":
            cells.setdefault((o["group"], int((o["x"] - X0) // 68), int((o["z"] - Z0) // 60)), []).append(o)
        else:
            keep.append(o)
    out = []
    for (g, i, j), objs in sorted(cells.items()):
        m = Model("%s_%d%d" % (g, i, j))
        for o in objs:
            models[o["model"]].separate_coplanar()
            m.add(models[o["model"]], o["x"], o["y"], o["z"], o["rot"], o["a"] if o["kind"] == "tree" else 1.0)
        out.append(m)
        near = any(-55 < o["x"] < 130 and -80 < o["z"] < 50 for o in objs)
        keep.append(dict(group=g, model=m.name, name=m.name, x=0, y=0, z=0, rot=0, kind="prop" if near else "far", a=0, b=0, extra=""))
    L[:] = keep
    return out


def write_mtl():
    with open(os.path.join(MODEL_DIR, MTL_NAME), "w") as fh:
        fh.write("# LLASO town materials. Colours come from ../Textures.\n")
        for m in sorted(MATERIALS):
            fh.write("\nnewmtl %s\nKa 1 1 1\nKd 1 1 1\nKs 0 0 0\nd 1\nillum 1\nmap_Kd ../Textures/%s.png\n" % (m, MATERIALS[m]))


def dips(g, path):
    """Stretches of a walking line that cross a road or a drive: distance where it starts, where it ends, height of the ground there."""
    out, at = [], 0.0
    for (x0, z0), (x1, z1) in zip(path, path[1:] + path[:1]):
        n = math.hypot(x1 - x0, z1 - z0)
        k = max(1, int(n / .25))
        for i in range(k):
            y = height(g, x0 + (x1 - x0) * i / k, z0 + (z1 - z0) * i / k)
            d = at + n * i / k
            if abs(y - .15) > .01:
                if out and d - out[-1][1] < .6 and out[-1][2] == y:
                    out[-1][1] = d
                else:
                    out.append([d, d, y])
        at += n
    return out


def write_cs(paths, M, g):
    f = lambda v: "%.3ff" % v
    out = ["// Generated by tools/build_town.py. Edit the Python script and run it again.", "// Positions are GameTest world metres; the builder turns them with the facility.",
           "using UnityEngine;", "", "namespace LLASO.Town", "{", "    public static class TownLayout", "    {",
           "        public struct Item { public string group, name, model, kind, extra; public Vector3 pos; public float rotY, a; }",
           "        public struct Mover { public int path; public string model; public float start, speed; }", "",
           "        // where LLASO_Facility stands in GameTest when these numbers fit", "        public static readonly Vector3 FacilityPosition = new Vector3(41.66f, 0.03f, -8.58f);",
           "        public const float FacilityYaw = 90f;", "",
           "        public static readonly string[] Groups = { %s };" % ", ".join('"%s"' % g for g in dict.fromkeys(o["group"] for o in L)), "",
           "        static Item I(string group, string name, string model, string kind, float x, float y, float z, float rotY, float a, string extra)", "        {",
           "            return new Item { group = group, name = name, model = model, kind = kind, pos = new Vector3(x, y, z), rotY = rotY, a = a, extra = extra };", "        }", "",
           "        public static readonly Item[] Items =", "        {"]
    for o in L:
        out.append('            I("%s", "%s", "%s", "%s", %s, %s, %s, %s, %s, "%s"),' % (o["group"], o["name"], o["model"], o["kind"], f(o["x"]), f(o["y"]), f(o["z"]), f(o["rot"]), f(o["a"]), o["extra"]))
    out += ["        };", "", "        // invisible walls round the forecourt: x, z, width, depth", "        public static readonly Vector4[] Blockers = { %s };" % ", ".join("new Vector4(%s)" % ", ".join(f(v) for v in b) for b in BLOCKERS), "",
            "        // closed loops the traffic and the people follow (x, z)", "        public static readonly Vector2[][] Paths =", "        {"]
    for p in paths:
        out.append("            new[] { %s }," % ", ".join("new Vector2(%s, %s)" % (f(x), f(z)) for x, z in p))
    out += ["        };", "", "        // where people step down off the kerb: from, to (metres along the path), height", "        public static readonly Vector3[][] Dips =", "        {"]
    for i, p in enumerate(paths):
        out.append("            new Vector3[] { %s }," % ", ".join("new Vector3(%s, %s, %s)" % tuple(f(v) for v in q) for q in (dips(g, p) if i > 1 else [])))
    out += ["        };", "", "        public static readonly Mover[] Movers =", "        {"]
    for p, n, s, v in M:
        out.append('            new Mover { path = %d, model = "%s", start = %s, speed = %s },' % (p, n, f(s), f(v)))
    out += ["        };", "    }", "}", ""]
    open(os.path.join(SCRIPT_DIR, "TownLayout.cs"), "w").write("\n".join(out))


def main():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR, os.path.join(HERE, "src")):
        os.makedirs(d, exist_ok=True)
    if len(sys.argv) > 3:
        import host
        g = host.footprint(host.load(*sys.argv[1:4]), X0, Z0, int((X1 - X0) / CELL), int((Z1 - Z0) / CELL), CELL)
        json.dump(["".join("1" if c else "0" for c in r) for r in g], open(os.path.join(HERE, "src", "footprint.json"), "w"))
    for f in glob.glob(os.path.join(MODEL_DIR, "*.obj")) + glob.glob(os.path.join(TEX_DIR, "*.png")):
        os.remove(f)
    textures.make_textures()
    models = {m.name: m for m in shops.shops() + street.props()}
    for n, m in models.items():
        BOX[n] = (m.lo[0], m.lo[2], m.hi[0], m.hi[2])
    g = paint()
    layout(g)
    paths, M = movers()
    pieces = merge(models)
    models.update({m.name: m for m in pieces})
    big = [ground(g), markings(), hills()] + forest()
    used = {o["model"] for o in L} | {n for _, n, _, _ in M} | {n for o in L for n in o["extra"].split(";") if n} | {n + "_Leg" for _, n, _, _ in M if n.startswith("Walker")} | {"BackroomsFigure"}
    for m in big:
        L.insert(0, dict(group="Ground", model=m.name, name=m.name, x=0, y=0, z=0, rot=0, kind="ground" if m.name == "TownGround" else "far", a=0, b=0, extra=""))
        models[m.name] = m
        used.add(m.name)
    for n in sorted(used):
        models[n].write(os.path.join(MODEL_DIR, n + ".obj"), separate=n not in {b.name for b in big + pieces})
    write_mtl()
    write_cs(paths, M, g)
    unused = sorted(set(models) - used - {o["model"] for o in SINGLE})
    tri = sum(models[o["model"]].tris() for o in L) + sum(models[n].tris() for _, n, _, _ in M)
    print("placed %d, moving %d, models %d, triangles in the scene %d, unused %s" % (len(L), len(M), len(used), tri, unused))
    for b in big:
        print("  %-12s %d" % (b.name, b.tris()))
    return models, g, paths, M


if __name__ == "__main__":
    main()
