"""Building shell of the warehouse, in LLASO_Warehouse.obj file coordinates (metres).

Outside is the team's LLASO_Warehouse_v2, number for number: 26 x 30 m, barrel roof, 4 truck bays, side exit door,
12 m opening to the facility, annex on the +X side, canopy, apron. Only the inside is new.
"""
from core import *  # noqa: F401,F403


HW, Z0, LEN = 13.0, -0.25, 30.0
Z1, T, H, RISE = Z0 - LEN, 0.4, 9.6, 2.0
RW = HW + 0.3
XI = HW - T                      # inner face of the side walls (12.6)
DZ = Z1 + T                      # inner face of the dock wall (-29.85)
HZ = Z0 - T                      # inner face of the hall wall (-0.65)
RB = [(-RW + i * (2 * RW) / 16) for i in range(17)]
BAY_W, BAY_H = 3.8, 4.4
BAY_X = (-9.75, -3.25, 3.25, 9.75)
RIBS = (-8.0, -15.0, -22.6, -29.0)
EXIT = (-27.4, -25.8)
ANNEX = (-13.3, -3.7, 13.0, 18.2)          # z0, z1, x0, x1 (outside volume unchanged)
ANNEX_H = 4.4
ANNEX_DOOR = (-8.9, -5.5, 3.9)             # the opening is narrower now, so it lands in the packing zone
WINDOWS = [(-7.0, -2.0), (-14.0, -9.0), (-21.0, -16.0), (-28.0, -23.0)]
WY0, WY1 = 6.0, 8.2
SPINE = 4.0                                # half-width of the robot crossing
STORE = (-17.6, -9.2)                      # z range of both stores
W_, DB, PU, LB, GR, DS, RF = "m_fac_white", "m_fac_darkblue", "m_fac_purple", "m_fac_lightblue", "m_fac_green", "m_fac_darksteel", "m_fac_roof"


def arch(x):
    return H - 0.1 + RISE * (1 - (x / RW) ** 2)


def under(x):
    for a, b in zip(RB, RB[1:]):
        if a <= x <= b:
            ya, yb = arch(a) - 0.05, arch(b) - 0.05
            return ya + (yb - ya) * (x - a) / (b - a)
    raise ValueError(x)


def chain(x0, x1):
    return [x0] + [b for b in RB if x0 < b < x1] + [x1]


def fb(m, mat, x0, x1, y0, y1, z0, z1, **kw):
    if x1 - x0 > 1e-6 and y1 - y0 > 1e-6 and z1 - z0 > 1e-6:
        fbox(m, x0, y0, z0, x1, y1, z1, mat, **kw)


def prism_z(m, mat, poly, z0, z1, tile=1.0):
    """Convex XY polygon (file coords) extruded along Z."""
    cx = sum(p[0] for p in poly) / len(poly)
    cy = sum(p[1] for p in poly) / len(poly)
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        nx, ny = b[1] - a[1], -(b[0] - a[0])
        if nx * ((a[0] + b[0]) / 2 - cx) + ny * ((a[1] + b[1]) / 2 - cy) < 0:
            nx, ny = -nx, -ny
        ln = math.hypot(nx, ny) or 1
        m.quad(mat, [(-a[0], a[1], z0), (-b[0], b[1], z0), (-b[0], b[1], z1), (-a[0], a[1], z1)], (-nx / ln, ny / ln, 0),
               [(0, z0 / tile), (1, z0 / tile), (1, z1 / tile), (0, z1 / tile)])
    for z, s in ((z1, 1), (z0, -1)):
        for i in range(1, n - 1):
            m.tri(mat, [(-poly[k][0], poly[k][1], z) for k in (0, i, i + 1)], (0, 0, s))


def wall(m, mat, axis, d0, d1, u0, u1, y0, y1, openings=(), tile=2.0):
    cuts = sorted({u0, u1, *[o[0] for o in openings if u0 < o[0] < u1], *[o[1] for o in openings if u0 < o[1] < u1]})
    merged = []
    for a, b in zip(cuts, cuts[1:]):
        mid, free = (a + b) / 2, [(y0, y1)]
        for ua, ub, ya, yb in openings:
            if ua < mid < ub:
                nf = []
                for f0, f1 in free:
                    if yb <= f0 or ya >= f1:
                        nf.append((f0, f1))
                        continue
                    if ya > f0:
                        nf.append((f0, ya))
                    if yb < f1:
                        nf.append((yb, f1))
                free = nf
        for fy in free:
            for g in merged:
                if g[2] == fy and abs(g[1] - a) < 1e-9:
                    g[1] = b
                    break
            else:
                merged.append([a, b, fy])
    for a, b, (f0, f1) in merged:
        if axis == "z":
            fb(m, mat, a, b, f0, f1, d0, d1, tile=tile)
        else:
            fb(m, mat, d0, d1, f0, f1, a, b, tile=tile)


def banded(m, axis, d0, d1, u0, u1, openings, out=0.05, inn=0.05):
    e = 0.01
    ops = [(a - e, b + e, ya, yb) for a, b, ya, yb in openings]
    wall(m, DB, axis, d0 - out, d1 + inn, u0 + e, u1 - e, 0.0, 0.9, ops)
    wall(m, LB, axis, d0 - out, d1 + inn, u0 + e, u1 - e, 0.9, 1.1, ops)


def walls():
    m = Model("LLASO_WH2_Walls")
    bays = [(cx - BAY_W / 2, cx + BAY_W / 2, 0.0, BAY_H) for cx in BAY_X]
    wall(m, W_, "z", Z1, DZ, -HW, HW, 0, H + 0.1, bays)
    banded(m, "z", Z1, DZ, -HW, HW, bays)
    hall = [(-6.0, 6.0, 0.0, 4.25)]
    wall(m, W_, "z", HZ, Z0, -HW, HW, 0, H + 0.1, hall)
    banded(m, "z", HZ, Z0, -HW, HW, hall, inn=-0.02)
    wins = [(a, b, WY0, WY1) for a, b in WINDOWS]
    door = (ANNEX_DOOR[0], ANNEX_DOOR[1], 0.0, ANNEX_DOOR[2])
    for x0, x1, extra in ((XI, HW, [door]), (-HW, -XI, [(EXIT[0], EXIT[1], 0.0, 2.6)])):
        wall(m, W_, "x", x0, x1, DZ, HZ, 0, H + 0.1, extra + wins)
        if x0 > 0:      # bands: inside all along; outside everywhere except behind the annex
            o = [(door[0] - 0.01, door[1] + 0.01, 0, 9)]
            wall(m, DB, "x", x0 - 0.05, x0 + 0.1, DZ + 0.07, HZ - 0.07, 0, 0.9, o)
            wall(m, LB, "x", x0 - 0.05, x0 + 0.1, DZ + 0.07, HZ - 0.07, 0.9, 1.1, o)
            o = [(ANNEX[0] - 0.36, ANNEX[1] + 0.36, 0, 9)]
            wall(m, DB, "x", x1 - 0.1, x1 + 0.05, DZ + 0.07, HZ - 0.07, 0, 0.9, o)
            wall(m, LB, "x", x1 - 0.1, x1 + 0.05, DZ + 0.07, HZ - 0.07, 0.9, 1.1, o)
        else:
            banded(m, "x", x0, x1, DZ + 0.06, HZ - 0.06, extra + wins)
    ped = [(-HW, H - 0.05), (HW, H - 0.05)] + [(x, under(x) + 0.05) for x in reversed(chain(-HW, HW))]
    prism_z(m, W_, ped, Z1, DZ)
    prism_z(m, W_, ped, HZ, Z0)
    # purple frame around the opening to the facility, green frame around the side exit
    for a, b in ((-6.35, -5.96), (5.96, 6.35)):
        fb(m, PU, a, b, 0, 4.6, HZ - 0.35, Z0 - 0.03)
    fb(m, PU, -5.96, 5.96, 4.21, 4.6, HZ - 0.35, Z0 - 0.03)
    for a, b in ((EXIT[0] - 0.12, EXIT[0] + 0.04), (EXIT[1] - 0.04, EXIT[1] + 0.12)):
        fb(m, GR, -HW - 0.06, -XI + 0.06, 0, 2.56, a, b)
    fb(m, GR, -HW - 0.06, -XI + 0.06, 2.56, 2.76, EXIT[0] - 0.12, EXIT[1] + 0.12)
    # annex doorway frame
    a, b, h = ANNEX_DOOR
    for z0, z1 in ((a - 0.25, a + 0.04), (b - 0.04, b + 0.25)):
        fb(m, "m_paint_purple", XI - 0.16, HW + 0.06, 0, h - 0.04, z0, z1)
    fb(m, "m_paint_purple", XI - 0.16, HW + 0.06, h - 0.04, h + 0.26, a - 0.25, b + 0.25)
    return m


def windows():
    m = Model("LLASO_WH2_Windows")
    for x0, x1 in ((XI, HW), (-HW, -XI)):
        xm = (x0 + x1) / 2
        for a, b in WINDOWS:
            fb(m, "m_glass", xm - 0.03, xm + 0.03, WY0 + 0.12, WY1 - 0.12, a + 0.1, b - 0.1)
            for y0, y1 in ((WY0 - 0.04, WY0 + 0.12), (WY1 - 0.12, WY1 + 0.04)):
                fb(m, DS, x0 - 0.04, x1 + 0.04, y0, y1, a - 0.04, b + 0.04)
            c = (a + b) / 2
            for z0, z1 in ((a - 0.04, a + 0.1), (b - 0.1, b + 0.04), (c - 0.05, c + 0.05)):
                fb(m, DS, x0 - 0.04, x1 + 0.04, WY0 + 0.12, WY1 - 0.12, z0, z1)
    return m


def roof():
    m = Model("LLASO_WH2_Roof")
    for a, b in zip(RB, RB[1:]):
        seg = [(a, arch(a) - 0.05), (b, arch(b) - 0.05), (b, arch(b) + 0.30), (a, arch(a) + 0.30)]
        prism_z(m, RF, seg, Z1 - 0.2, Z0)
        prism_z(m, DB, seg, Z1 - 0.4, Z1 - 0.2)
    rc = chain(-12.9, 12.9)
    for z in RIBS:
        for a, b in zip(rc, rc[1:]):
            prism_z(m, DS, [(a, under(a) - 0.4), (b, under(b) - 0.4), (b, under(b)), (a, under(a))], z - 0.15, z + 0.15)
        for x0, x1 in ((-XI, -XI + 0.3), (XI - 0.3, XI)):
            y0 = ANNEX_DOOR[2] + 0.26 if x0 > 0 and ANNEX_DOOR[0] < z < ANNEX_DOOR[1] else 0.0
            fb(m, DS, x0, x1, y0, H, z - 0.15, z + 0.15)
    return m


def floor_rects():
    """Zone floor: rectangles that touch but never overlap (x0, x1, z0, z1, tint)."""
    s0, s1 = STORE
    ins = (-25.1, -18.9)
    return [(-HW, HW, Z1, ins[0], "order"),
            (-HW, HW, ins[0], ins[1], "inspect"),
            (-HW, -SPINE, ins[1], s1, "red"), (SPINE, HW, ins[1], s1, "cold"), (-SPINE, SPINE, ins[1], Z0, "spine"),
            (SPINE, HW, s1, Z0, "pack"), (-HW, -SPINE, s1, Z0, "out")]


def floor():
    m = Model("LLASO_WH2_Floor")
    for x0, x1, z0, z1, c in floor_rects():
        fb(m, "m_floor_" + c, x0, x1, -0.6, 0.0, z0, z1, tile=4.0)
    return m


def paint_rect(m, mat, x0, x1, z0, z1, w=0.18, y=0.008):
    for a in ((x0, x1, z0, z0 + w), (x0, x1, z1 - w, z1), (x0, x0 + w, z0 + w, z1 - w), (x1 - w, x1, z0 + w, z1 - w)):
        fb(m, mat, a[0], a[1], 0, y, a[2], a[3], faces={"-y": None})


def floor_paint():
    m = Model("LLASO_WH2_FloorPaint")
    s0, s1 = STORE
    e = 0.12
    paint_rect(m, "m_paint_cyan", -12.4, 12.4, -29.7, -25.1 - e)
    paint_rect(m, "m_paint_orange", -12.4, 12.4, -25.1 + e, -18.9 - e)
    paint_rect(m, "m_paint_red", -12.4, -SPINE - e, -18.9 + e, s1 - e)
    paint_rect(m, "m_paint_cold", SPINE + e, 12.4, -18.9 + e, COLD[2] - 0.3)       # strip in front of the cold room
    paint_rect(m, "m_paint_purple", SPINE + e, 12.4, s1 + e, -0.8)
    paint_rect(m, "m_paint_green", -12.4, -SPINE - e, s1 + e, -0.8)
    # robot crossing: lane edges out to the facility door + a turning circle big enough for Foxtrot
    for x in (-3.75, 3.65):
        fb(m, "m_paint_white", x, x + 0.1, 0, 0.008, -8.6, -0.7, faces={"-y": None})
    for k in range(4):
        fb(m, "m_paint_yellow", -0.06, 0.06, 0, 0.008, -8.4 + k * 0.86, -8.0 + k * 0.86, faces={"-y": None})
    cz, r, n = -12.6, 3.75, 40
    for i in range(n):
        if i % 2:
            continue
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p = [(-(r - 0.12) * math.cos(a), 0.008, cz + (r - 0.12) * math.sin(a)), (-(r - 0.12) * math.cos(b), 0.008, cz + (r - 0.12) * math.sin(b)),
             (-r * math.cos(b), 0.008, cz + r * math.sin(b)), (-r * math.cos(a), 0.008, cz + r * math.sin(a))]
        m.quad("m_paint_yellow", p, (0, 1, 0))
    # through-aisle in the red store (docks <-> stores <-> packing)
    for x in (-11.0, -7.45):
        fb(m, "m_paint_white", x, x + 0.08, 0, 0.008, s0, s1 - 0.4, faces={"-y": None})
    return m


def dock_hardware():
    m = Model("LLASO_WH2_Docks")
    for cx in BAY_X:
        xa, xb = cx - BAY_W / 2, cx + BAY_W / 2
        fb(m, DS, xa - 0.28, xa + 0.04, 0, BAY_H + 0.3, Z1 - 0.25, DZ + 0.12)
        fb(m, DS, xb - 0.04, xb + 0.28, 0, BAY_H + 0.3, Z1 - 0.25, DZ + 0.12)
        fb(m, DS, xa + 0.04, xb - 0.04, BAY_H - 0.04, BAY_H + 0.3, Z1 - 0.25, DZ + 0.12)
        fb(m, "m_fac_grey", xa - 0.1, xb + 0.1, BAY_H + 0.3, BAY_H + 0.95, DZ + 0.0, DZ + 0.6)
        for a, b in ((xa - 0.68, xa - 0.28), (xb + 0.28, xb + 0.68)):
            fb(m, DS, a, b, 1.0, 1.6, Z1 - 0.3, Z1)
        fb(m, DS, xa + 0.15, xb - 0.15, 0.0, 0.05, Z1, DZ + 0.4)
        fb(m, "m_hazard", xa + 0.15, xb - 0.15, 0.0, 0.05, DZ + 0.4, DZ + 0.6, tile=0.5)
        fb(m, PU, cx - 0.7, cx + 0.7, 5.5, 6.1, Z1 - 0.07, Z1)
        fb(m, GR, xb + 0.35, xb + 0.6, 2.6, 2.85, Z1 - 0.12, Z1)
        fb(m, DS, cx - 0.05, cx + 0.05, 5.05, 5.12, Z1 - 0.9, Z1)
        fb(m, "m_glow_white", cx - 0.3, cx + 0.3, 4.98, 5.05, Z1 - 1.0, Z1 - 0.7)
    return m


def exterior():
    m = Model("LLASO_WH2_Exterior")
    cd = 5.0
    fb(m, RF, -HW - 0.3, HW + 0.3, 6.35, 6.65, Z1 - cd + 0.2, Z1)
    fb(m, DB, -HW - 0.3, HW + 0.3, 6.35, 6.65, Z1 - cd, Z1 - cd + 0.2)
    for x in (-HW, -6.5, 0.0, 6.5, HW):
        fb(m, DS, x - 0.15, x + 0.15, 0.02, 6.35, Z1 - cd + 0.3, Z1 - cd + 0.6)
    fb(m, "m_fac_concrete", -HW - 2, HW + 2, -0.6, 0.02, Z1 - 24, Z1, tile=4)
    for x in (-HW, -6.5, 0.0, 6.5, HW):
        fb(m, W_, x - 0.08, x + 0.08, 0.02, 0.04, Z1 - 23, Z1 - 5.0)
    for cx in BAY_X:
        fb(m, "m_fac_yellow", cx - 2.6, cx + 2.6, 0.02, 0.04, Z1 - 23.2, Z1 - 22.9)
        fb(m, GR, cx - 0.1, cx + 0.1, 0.02, 0.04, Z1 - 22.7, Z1 - 7.0)
    fb(m, PU, -0.5, 0.5, 6.7, H, Z1 - 0.1, Z1)
    for x in (-HW, HW - 0.3):
        fb(m, GR, x, x + 0.3, 1.1, 6.35, Z1 - 0.06, Z1)
        fb(m, GR, x, x + 0.3, 6.65, H, Z1 - 0.06, Z1)
    return m


def annex():
    """CTB supply room: the old link corridor's outside volume, with a proper room inside."""
    m = Model("LLASO_WH2_CTBSupplyRoom")
    za, zb, x0, x1 = ANNEX
    fb(m, "m_floor_pack", x0, x1, -0.6, 0.0, za - 0.3, zb + 0.3, tile=4)
    for a, b, d0, d1 in ((za - 0.3, za, za - 0.34, za + 0.03), (zb, zb + 0.3, zb - 0.03, zb + 0.34)):
        fb(m, W_, x0, x1 - 0.3, 0, ANNEX_H, a, b, tile=2)
        fb(m, DB, x0, x1 - 0.32, 0, 0.9, d0, d1)
    fb(m, RF, x0, x1 - 0.3, ANNEX_H - 0.3, ANNEX_H, za, zb)
    fb(m, W_, x1 - 0.3, x1, 0, ANNEX_H, za - 0.3, zb + 0.3, tile=2)
    for z in (-11.0, -8.5, -6.0):
        fb(m, "m_glow_white", 14.0, 17.0, ANNEX_H - 0.36, ANNEX_H - 0.3, z - 0.12, z + 0.12)
    return m


COLD = (SPINE + 0.1, 12.28, -16.2, STORE[1], 4.5)      # x0, x1, z0, z1, height (outer)
COLD_T = 0.2
COLD_DOOR = (-14.9, -11.1, 3.9)       # to the robot crossing: z0, z1, height
COLD_DOOR_S = (5.2, 9.0, 3.9)         # to the pickup side: x0, x1, height


def cold_room():
    m = Model("LLASO_WH2_ColdRoom")
    x0, x1, z0, z1, h = COLD
    t = COLD_T
    zd0, zd1, dh = COLD_DOOR
    P, B = "m_coldpanel", "m_paint_cold"
    # glass band so the player can watch the robots work inside
    GY0, GY1 = 1.2, 3.0
    west = [(zd0, zd1, 0, dh)]
    wall(m, P, "x", x0, x0 + t, z0, z1, 0, h, west)
    xd0, xd1, dh2 = COLD_DOOR_S
    south = [(xd0, xd1, 0, dh2), (9.5, 11.7, GY0, GY1)]
    wall(m, P, "z", z0, z0 + t, x0 + t, x1, 0, h, south)
    wall(m, P, "z", z1 - t, z1, x0 + t, x1, 0, h, [])
    fb(m, P, x1 - 0.04, x1, 0, h, z0 + t, z1 - t, tile=2)
    fb(m, P, x0, x1, h, h + 0.15, z0, z1, tile=2)
    zm = z0 + t / 2
    fb(m, "m_glass", 9.5, 11.7, GY0, GY1, zm - 0.02, zm + 0.02)
    # door frame + lintel stripe
    for a, b in ((zd0 - 0.2, zd0 + 0.03), (zd1 - 0.03, zd1 + 0.2)):
        fb(m, B, x0 - 0.05, x0 + t + 0.05, 0, dh - 0.03, a, b)
    fb(m, B, x0 - 0.05, x0 + t + 0.05, dh - 0.03, dh + 0.2, zd0 - 0.2, zd1 + 0.2)
    for a, b in ((xd0 - 0.2, xd0 + 0.03), (xd1 - 0.03, xd1 + 0.2)):
        fb(m, B, a, b, 0, dh2 - 0.03, z0 - 0.05, z0 + t + 0.05)
    fb(m, B, xd0 - 0.2, xd1 + 0.2, dh2 - 0.03, dh2 + 0.2, z0 - 0.05, z0 + t + 0.05)
    # blue rim + kick strip outside
    fb(m, B, x0 - 0.03, x0, 0, 0.35, z0, zd0 - 0.2)
    fb(m, B, x0 - 0.03, x0, 0, 0.35, zd1 + 0.2, z1)
    fb(m, B, x0 - 0.03, x0, h - 0.25, h + 0.15, z0, z1)
    # ceiling lights and evaporator units
    for z in (-14.8, -12.7, -10.6):
        fb(m, "m_glow_cyan", 5.4, 11.2, h - 0.08, h, z - 0.08, z + 0.08)
    for z in (-14.7, -12.1):
        fb(m, "m_galv", 10.3, 11.6, h - 0.75, h, z - 0.7, z + 0.7)
        fb(m, "m_louvre", 10.26, 10.3, h - 0.68, h - 0.07, z - 0.6, z + 0.6)
    return m


def crane_runway():
    """Overhead runway for Bob: two rails along the building and a bridge his own rail bolts under."""
    m = Model("LLASO_WH2_CraneRunway")
    for x in (-6.4, 6.4):
        fb(m, "m_yellow", x - 0.14, x + 0.14, 10.05, 10.35, -23.0, -3.2)
        fb(m, "m_steel_dark", x - 0.05, x + 0.05, 10.0, 10.05, -23.0, -3.2)
        for z in (-8.0, -15.0, -22.6):
            fb(m, "m_steel_dark", x - 0.08, x + 0.08, 10.35, under(x) - 0.32, z - 0.08, z + 0.08)
        for z in (-23.0, -3.3):
            fb(m, "m_red", x - 0.18, x + 0.18, 9.9, 10.4, z, z + 0.1)
    # stay rods at the free end of the runway
    for x in (-6.4, 6.4):
        fb(m, "m_steel_dark", x - 0.04, x + 0.04, 10.35, under(x) + 0.02, -3.9, -3.8)
    return m


BOB_Y = 9.65          # underside of the bridge = Bob's ceiling mounting plane


def crane_bridge():
    m = Model("CraneBridge")
    for z in (-0.35, 0.35):
        m.box(-6.35, BOB_Y, z - 0.1, 6.35, BOB_Y + 0.3, z + 0.1, "m_yellow")
    for x in (-5.0, -2.5, 0.0, 2.5, 5.0):
        m.box(x - 0.06, BOB_Y + 0.08, -0.25, x + 0.06, BOB_Y + 0.22, 0.25, "m_steel_dark")
    for x in (-6.4, 6.4):
        m.box(x - 0.2, BOB_Y + 0.05, -0.7, x + 0.2, BOB_Y + 0.34, 0.7, "m_steel_dark")
    for x in (-3.8, 3.8):
        m.box(x - 0.5, BOB_Y + 0.04, 0.45, x + 0.5, BOB_Y + 0.26, 0.47, "m_hazard", tile=0.5)
    return m


def light_bars():
    m = Model("LLASO_WH2_LightBars")
    for x, y in ((-9.3, 8.7), (9.3, 8.7), (0.0, 10.75)):
        for zc in (-4.5, -11.5, -18.8, -26.0):
            fb(m, "m_glow_white", x - 0.15, x + 0.15, y, y + 0.1, zc - 1.8, zc + 1.8)
            for dz in (-1.5, 1.5):
                fb(m, "m_steel_dark", x - 0.02, x + 0.02, y + 0.1, under(x) + 0.02, zc + dz - 0.02, zc + dz + 0.02)
    return m


def ducts():
    m = Model("LLASO_WH2_Ducts")
    for x in (-11.4, 11.4):
        pipe(m, (-x, 8.75, -29.6), (-x, 8.75, -0.9), 0.32, "m_galv", n=12)
        for z in (-26.0, -19.0, -11.5, -4.5):
            fb(m, "m_steel_dark", x - 0.36, x + 0.36, 9.0, 9.1, z - 0.04, z + 0.04)
            fb(m, "m_steel_dark", x - 0.02, x + 0.02, 9.1, under(x) + 0.02, z - 0.02, z + 0.02)
            fb(m, "m_louvre", x - 0.25, x + 0.25, 8.36, 8.46, z - 0.9, z - 0.3)
    return m


def build_shell():
    return [walls(), windows(), roof(), floor(), floor_paint(), dock_hardware(), exterior(), annex(), cold_room(), crane_runway(),
            crane_bridge(), light_bars(), ducts()]
