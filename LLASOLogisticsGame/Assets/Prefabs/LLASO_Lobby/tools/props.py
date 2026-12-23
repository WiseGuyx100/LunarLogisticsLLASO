"""Models of the lobby pack. Every prop stands on y = 0 (or hangs / is wall-mounted as noted), front = +Z, centred.
Wall-mounted props have their back on z = 0. Baked parts (elevator, entrance, diorama ...) are in facility file coordinates."""
import random

from core import *  # noqa: F401,F403
from core import _norm
from textures import N_PHASE, ROOMS

F2 = 4.35


def ball(m, mat, c, r, nu=16, nv=10, keep=None, uv=None):
    """Ellipsoid with centre c and radii r. keep(x, y, z) on the unit sphere picks which facets stay."""
    def p(i, j):
        th, ph = 2 * math.pi * i / nu, math.pi * (j / nv - 0.5)
        return math.cos(ph) * math.sin(th), math.sin(ph), math.cos(ph) * math.cos(th)
    r = (r, r, r) if isinstance(r, (int, float)) else r
    for i in range(nu):
        for j in range(nv):
            q = [p(i, j), p(i + 1, j), p(i + 1, j + 1), p(i, j + 1)]
            mid = [sum(k[a] for k in q) / 4 for a in range(3)]
            if keep and not keep(*mid):
                continue
            pts = [smooth_point([c[a] + r[a] * k[a] for a in range(3)], tuple(_norm([k[a] / r[a] for a in range(3)]))) for k in q]
            nrm = tuple(_norm([mid[a] / r[a] for a in range(3)]))
            if uv == "globe":            # wrap a 2:1 picture round it, reading left to right from outside
                tx = [(1 - i / nu, j / nv), (1 - (i + 1) / nu, j / nv), (1 - (i + 1) / nu, (j + 1) / nv), (1 - i / nu, (j + 1) / nv)]
            else:
                tx = [uv(*k) for k in q] if uv else None
            if j == 0:
                m.tri(mat, [pts[0], pts[2], pts[3]], nrm, tx and [tx[0], tx[2], tx[3]])
            elif j == nv - 1:
                m.tri(mat, pts[:3], nrm, tx and tx[:3])
            else:
                m.quad(mat, pts, nrm, tx)


def dome(m, mat, cx, y, cz, r, h, n=18, k=6):
    ball(m, mat, (cx, y, cz), (r, h, r), nu=n, nv=2 * k, keep=lambda a, b, c: b > 0)


def ring(m, cx, cy, cz, R, w, t, mat, glow, seg=28):
    """Flat ring light: outside radius R, band w, thickness t, glowing underneath."""
    pts = [(math.cos(2 * math.pi * i / seg), math.sin(2 * math.pi * i / seg)) for i in range(seg + 1)]
    for (a, b), (c, d) in zip(pts, pts[1:]):
        r = R - w
        o = lambda q, u, y: (cx + u[0] * q, cy + y, cz + u[1] * q)
        p, q = (a, b), (c, d)
        n = tuple(_norm([a + c, 0, b + d]))
        m.quad(mat, [o(R, p, 0), o(R, q, 0), o(R, q, t), o(R, p, t)], n)
        m.quad(mat, [o(r, p, 0), o(r, q, 0), o(r, q, t), o(r, p, t)], tuple(-v for v in n))
        m.quad(mat, [o(r, p, t), o(r, q, t), o(R, q, t), o(R, p, t)], (0, 1, 0))
        m.quad(glow, [o(r, p, 0), o(r, q, 0), o(R, q, 0), o(R, p, 0)], (0, -1, 0))


def pic_back(m, mat, w, h, cy, z):
    m.quad(mat, [(-w / 2, cy - h / 2, z), (w / 2, cy - h / 2, z), (w / 2, cy + h / 2, z), (-w / 2, cy + h / 2, z)], (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])


def leaves(m, x0, x1, z0, z1, y, rnd, n, size=(0.12, 0.2), up=0.4):
    """Blocky pixel foliage, every block on its own level so nothing flickers."""
    for i in range(n):
        s = rnd.uniform(*size)
        x, z = rnd.uniform(x0 + s / 2, x1 - s / 2), rnd.uniform(z0 + s / 2, z1 - s / 2)
        h = y + up * rnd.random() + i * 0.0037
        m.box(x - s / 2, h, z - s / 2, x + s / 2, h + s, z + s / 2, "m_leaf", tile=0.3)


# ------------------------------------------------------------------ furniture

def sofa(name, W, fab="m_fabric_purple", seat="m_fabric_dark", cushions=True):
    """Free-standing sofa, seat facing +Z, back at -Z."""
    m = Model(name)
    w = W / 2
    m.box(-w + 0.08, 0, -0.40, w - 0.08, 0.10, 0.36, "m_black")
    m.box(-w + 0.23, 0.10, -0.24, w - 0.23, 0.36, 0.42, fab, tile=0.5)
    m.box(-w + 0.23, 0.10, -0.46, w - 0.23, 0.84, -0.24, fab, tile=0.5)
    for s in (-1, 1):
        a, b = sorted((s * (w - 0.23), s * w))
        m.box(a, 0.10, -0.46, b, 0.62, 0.44, fab, tile=0.5)
    n = max(1, round((W - 0.46) / 0.8))
    seg = (W - 0.46) / n
    for i in range(n):
        x = -w + 0.23 + i * seg
        m.box(x + 0.008, 0.36, -0.10, x + seg - 0.008, 0.48, 0.43, seat, tile=0.5)
        m.box(x + 0.008, 0.36, -0.238, x + seg - 0.008, 0.82, -0.104, seat, tile=0.5)
    if cushions:
        m.box(w - 0.60, 0.485, -0.10, w - 0.25, 0.78, 0.02, "m_green")
        if W > 1.2:
            m.box(-w + 0.25, 0.485, -0.10, -w + 0.60, 0.78, 0.02, "m_cyan")
    return m


def coffee_table():
    m = Model("CoffeeTable")
    m.box(-0.65, 0.36, -0.38, 0.65, 0.42, 0.38, "m_wood")
    m.box(-0.58, 0.12, -0.31, 0.58, 0.15, 0.31, "m_white")
    for x in (-0.6, 0.6):
        for z in (-0.33, 0.33):
            m.box(x - 0.02, 0, z - 0.02, x + 0.02, 0.36, z + 0.02, "m_steel_dark")
    m.picture_up("m_mag_a", 0.2, 0.27, -0.38, 0.424, 0.05)
    m.picture_up("m_mag_b", 0.2, 0.27, -0.12, 0.424, -0.08)
    m.picture_up("m_mag_c", 0.2, 0.27, 0.12, 0.424, 0.1)
    toy_rocket(m, 0.42, 0.42, -0.06, 0.05)
    return m


def toy_rocket(m, x, y, z, r, tall=6.0, body="m_white", nose="m_purple"):
    m.cylinder(x, z, r, y + r, y + r * tall, body, n=14)
    m.cylinder(x, z, r, y + r * tall, y + r * (tall + 2.4), nose, n=14, r_top=0.0)
    m.cylinder(x, z, r + 0.005, y + r * 3.4, y + r * 4.0, "m_blue", n=14)
    m.cylinder(x, z, r * 0.7, y + r * 0.5, y + r, "m_steel_dark", n=12)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        c, s = math.cos(a), math.sin(a)
        t = r * 0.12
        p = [(r * 0.9, r * 3.0), (r * 2.0, r * 1.2), (r * 2.0, 0), (r * 0.9, r * 1.1)]
        for q in (1, -1):
            pts = [(x + c * u - s * t * q, y + v, z + s * u + c * t * q) for u, v in p]
            m.quad(nose, pts, (-s * q, 0, c * q))
        for (u0, v0), (u1, v1) in zip(p[:3], p[1:]):
            m.quad(nose, [(x + c * u0 - s * t, y + v0, z + s * u0 + c * t), (x + c * u1 - s * t, y + v1, z + s * u1 + c * t),
                          (x + c * u1 + s * t, y + v1, z + s * u1 - c * t), (x + c * u0 + s * t, y + v0, z + s * u0 - c * t)],
                   (c * (v0 - v1), (u1 - u0) if u1 != u0 else 0.001, s * (v0 - v1)))


def rug():
    m = Model("StarRug")
    m.box(-2.1, 0, -1.6, 2.1, 0.012, 1.6, "m_fabric_purple", faces={"+y": None, "-y": None})
    m.picture_up("m_rug", 4.2, 3.2, 0, 0.012, 0)
    return m


def floor_lamp():
    m = Model("FloorLamp")
    m.cylinder(0, 0, 0.17, 0, 0.03, "m_steel_dark", n=16)
    m.cylinder(0, 0, 0.016, 0.03, 1.45, "m_gold", n=8)
    m.cylinder(0, 0, 0.21, 1.45, 1.78, "m_glow_warm", n=16, r_top=0.15, cap="m_cream")
    return m


def side_table():
    m = Model("SideTable")
    m.cylinder(0, 0, 0.24, 0.5, 0.54, "m_white", n=18)
    m.cylinder(0, 0, 0.03, 0.03, 0.5, "m_gold", n=8)
    m.cylinder(0, 0, 0.16, 0, 0.03, "m_gold", n=16)
    m.cylinder(0.05, 0.04, 0.042, 0.54, 0.63, "m_purple", n=12, cap="m_coffee")
    return m


def planter(name, L, seed):
    m = Model(name)
    m.box(-L / 2, 0.04, -0.2, L / 2, 0.52, 0.2, "m_white")
    m.box(-L / 2 + 0.04, 0, -0.16, L / 2 - 0.04, 0.04, 0.16, "m_black")
    m.box(-L / 2 - 0.006, 0.40, -0.206, L / 2 + 0.006, 0.44, 0.206, "m_purple")
    m.box(-L / 2 + 0.03, 0.52, -0.17, L / 2 - 0.03, 0.535, 0.17, "m_soil", tile=0.3, faces={"-y": None})
    leaves(m, -L / 2 + 0.02, L / 2 - 0.02, -0.19, 0.19, 0.536, random.Random(seed), int(L * 11), up=0.26)
    return m


def tall_plant():
    m = Model("TallPlant")
    m.cylinder(0, 0, 0.21, 0.0, 0.42, "m_white", n=16, r_top=0.25, cap="m_soil")
    m.cylinder(0, 0, 0.253, 0.36, 0.40, "m_purple", n=16)
    m.cylinder(0, 0, 0.03, 0.42, 1.25, "m_wood", n=6)
    rnd = random.Random(4)
    for i, (y, s, q) in enumerate(((0.95, 0.26, 0.24), (1.12, 0.3, 0.2), (1.3, 0.34, 0.16), (1.52, 0.28, 0.12), (1.72, 0.2, 0.04))):
        for k in range(4):
            a = math.pi / 2 * k + i * 0.7
            x, z = q * math.cos(a), q * math.sin(a)
            b = s * rnd.uniform(0.75, 1) / 2
            yy = y + k * 0.031 + i * 0.0021
            m.box(x - b, yy, z - b, x + b, yy + s * 0.7, z + b, "m_leaf", tile=0.3)
    return m


def bench(name="Bench", L=2.4, fab="m_fabric_purple"):
    m = Model(name)
    m.box(-L / 2, 0.36, -0.24, L / 2, 0.47, 0.24, fab, tile=0.5)
    m.box(-L / 2 + 0.05, 0.31, -0.2, L / 2 - 0.05, 0.36, 0.2, "m_wood")
    for x in (-L / 2 + 0.25, L / 2 - 0.25):
        m.box(x - 0.03, 0, -0.17, x + 0.03, 0.31, 0.17, "m_steel_dark")
    return m


def window_seat():
    m = bench("WindowSeat", 2.6, "m_fabric_blue")
    m.box(-1.25, 0.475, -0.21, -0.92, 0.74, -0.09, "m_yellow")
    m.box(0.92, 0.475, -0.21, 1.25, 0.74, -0.09, "m_green")
    return m


def bins():
    m = Model("RecyclingBins")
    for x, c in ((-0.3, "m_blue"), (0.3, "m_green")):
        m.box(x - 0.25, 0.03, -0.22, x + 0.25, 0.86, 0.22, "m_white")
        m.box(x - 0.23, 0, -0.2, x + 0.23, 0.03, 0.2, "m_black")
        m.box(x - 0.26, 0.86, -0.23, x + 0.26, 0.94, 0.23, c)
        m.box(x - 0.14, 0.70, 0.22, x + 0.14, 0.76, 0.224, "m_black")
        m.box(x - 0.07, 0.42, 0.22, x + 0.07, 0.56, 0.224, c)
    return m


def extinguisher():
    m = Model("FireExtinguisher")
    m.box(-0.2, 1.45, 0, 0.2, 1.8, 0.02, "m_red")
    m.box(-0.035, 1.5, 0.02, 0.035, 1.72, 0.024, "m_white")
    m.cylinder(0, 0.14, 0.09, 0.35, 0.95, "m_red", n=12)
    m.box(-0.03, 0.95, 0.1, 0.03, 1.05, 0.18, "m_black")
    m.box(-0.12, 0.30, 0.0, 0.12, 0.35, 0.05, "m_steel_dark")
    return m


# ------------------------------------------------------------------ lobby

def reception_desk():
    """Curved counter. Visitors stand at +Z, staff behind at -Z. Origin: middle of the counter's front, floor."""
    m = Model("ReceptionDesk")
    R, n, half = 3.2, 12, math.radians(42)

    def p(r, a, y):
        return (r * math.sin(a), y, r * math.cos(a) - R)

    def band(r0, r1, y0, y1, front, top="m_white", back=None, ends="m_white", under=True):
        for i in range(n):
            a, b = -half + 2 * half * i / n, -half + 2 * half * (i + 1) / n
            c = (a + b) / 2
            nm = (math.sin(c), 0, math.cos(c))
            L = 2 * half * r1 / n
            m.quad(front, [p(r1, a, y0), p(r1, b, y0), p(r1, b, y1), p(r1, a, y1)], nm, [(i * L, y0), ((i + 1) * L, y0), ((i + 1) * L, y1), (i * L, y1)])
            m.quad(back or front, [p(r0, a, y0), p(r0, b, y0), p(r0, b, y1), p(r0, a, y1)], tuple(-v for v in nm), [(i * L, y0), ((i + 1) * L, y0), ((i + 1) * L, y1), (i * L, y1)])
            m.quad(top, [p(r0, a, y1), p(r0, b, y1), p(r1, b, y1), p(r1, a, y1)], (0, 1, 0))
            if under:
                m.quad(top, [p(r0, a, y0), p(r0, b, y0), p(r1, b, y0), p(r1, a, y0)], (0, -1, 0))
        for a, s in ((-half, -1), (half, 1)):
            m.quad(ends, [p(r0, a, y0), p(r1, a, y0), p(r1, a, y1), p(r0, a, y1)], (s * math.cos(a), 0, -s * math.sin(a)))
    band(R - 0.16, R - 0.06, 0.0, 0.07, "m_black")
    band(R - 0.18, R, 0.07, 1.04, "m_slats", back="m_white")
    band(R, R + 0.012, 0.09, 0.115, "m_glow_green")
    band(R - 0.36, R + 0.07, 1.041, 1.09, "m_white")
    band(R - 0.95, R - 0.181, 0.70, 0.74, "m_wood", top="m_wood", ends="m_wood")
    for a in (-0.68, -0.02, 0.68):                       # drawer blocks under the work top
        x, _, z = p(R - 0.62, a, 0)
        m.box(x - 0.2, 0.0, z - 0.2, x + 0.2, 0.699, z + 0.2, "m_navy")
    y = 0.74
    for a in (-0.36, 0.34):                              # two screens and keyboards for the staff side
        x, _, z = p(R - 0.42, a, 0)
        m.box(x - 0.1, y, z - 0.07, x + 0.1, y + 0.015, z + 0.07, "m_steel_dark")
        m.box(x - 0.015, y + 0.015, z - 0.0, x + 0.015, y + 0.12, z + 0.03, "m_steel_dark")
        m.box(x - 0.25, y + 0.06, z - 0.03, x + 0.25, y + 0.38 - 0.06, z, "m_steel_dark")
        q = [(x - 0.235, y + 0.075, z - 0.034), (x + 0.235, y + 0.075, z - 0.034), (x + 0.235, y + 0.305, z - 0.034), (x - 0.235, y + 0.305, z - 0.034)]
        m.quad("m_scr_desk", q, (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])
        m.box(x - 0.2, y, z - 0.32, x + 0.2, y + 0.018, z - 0.18, "m_keyboard", stretch=True)
    # on the counter: bell, guest badges, a small rocket, brochures
    T = 1.09
    x, _, z = p(R - 0.14, 0.1, 0)
    m.cylinder(x, z, 0.055, T, T + 0.012, "m_steel_dark", n=14)
    dome(m, "m_gold", x, T + 0.012, z, 0.046, 0.04, n=14, k=4)
    m.cylinder(x, z, 0.008, T + 0.05, T + 0.065, "m_chrome", n=8)
    for i in range(3):
        x, _, z = p(R - 0.12, -0.2 + i * 0.05, 0)
        m.picture_up("m_badge", 0.09, 0.065, x, T + 0.004, z)
    x, _, z = p(R - 0.16, -0.52, 0)
    toy_rocket(m, x, T, z, 0.045)
    x, _, z = p(R - 0.14, 0.5, 0)
    m.box(x - 0.17, T, z - 0.05, x + 0.17, T + 0.02, z + 0.05, "m_steel_dark")
    for i, k in enumerate("abc"):
        xx = x - 0.11 + i * 0.11
        m.box(xx - 0.045, T + 0.02, z - 0.02, xx + 0.045, T + 0.15, z - 0.01, "m_white")
        m.picture("m_mag_" + k, 0.088, 0.115, xx, T + 0.08, z - 0.006)
    return m


def office_chair():
    m = Model("DeskChair")
    for a in range(5):
        th = 2 * math.pi * (a + 0.25) / 5
        c, s = math.cos(th), math.sin(th)
        pipe(m, (c * 0.05, 0.065, s * 0.05), (c * 0.28, 0.05, s * 0.28), 0.016, "m_chrome", n=6)
        m.cylinder(c * 0.29, s * 0.29, 0.024, 0, 0.045, "m_black", n=8)
    m.cylinder(0, 0, 0.05, 0.03, 0.1, "m_chrome", n=10)
    m.cylinder(0, 0, 0.024, 0.1, 0.46, "m_chrome", n=10)
    m.box(-0.25, 0.46, -0.24, 0.25, 0.54, 0.24, "m_fabric_dark", tile=0.5)
    m.box(-0.03, 0.40, -0.31, 0.03, 0.70, -0.285, "m_chrome")
    m.box(-0.03, 0.42, -0.285, 0.03, 0.455, -0.03, "m_chrome")
    m.box(-0.23, 0.58, -0.283, 0.23, 1.02, -0.225, "m_fabric_purple", tile=0.5)
    return m


def reception_wall():
    """Slatted feature wall with the name in lights. Back on the wall (z = 0)."""
    m = Model("ReceptionWall")
    m.box(-3.7, 0, 0, 3.7, 3.7, 0.07, "m_slats", tile=0.5)
    for s in (-1, 1):
        a, b = sorted((s * 3.7, s * 3.76))
        m.box(a, 0, 0, b, 3.7, 0.09, "m_glow_purple")
    m.box(-3.76, 3.7, 0, 3.76, 3.76, 0.09, "m_glow_purple")
    m.box(-2.46, 2.18, 0.07, 2.46, 3.22, 0.12, "m_steel_dark")
    m.picture("m_scr_reception", 4.8, 1.0, 0, 2.7, 0.124)
    m.box(-2.4, 2.10, 0.075, 2.4, 2.14, 0.10, "m_glow_green")
    for x, k in ((-2.95, 1), (2.95, 1)):                 # small shelves with keepsakes
        for y in (1.25, 1.75):
            m.box(x - 0.45, y, 0.07, x + 0.45, y + 0.035, 0.30, "m_white")
    ball(m, "m_globe_earth", (-3.15, 1.285 + 0.13, 0.19), 0.11, uv="globe", nu=18)
    ball(m, "m_globe_moon", (2.8, 1.785 + 0.10, 0.19), 0.09, uv="globe", nu=18)
    m.cylinder(-3.15, 0.19, 0.05, 1.285, 1.31, "m_gold", n=12)
    m.cylinder(2.8, 0.19, 0.04, 1.785, 1.80, "m_gold", n=12)
    toy_rocket(m, -2.8, 1.785, 0.19, 0.045)
    for i, c in enumerate(("m_purple", "m_blue", "m_green")):
        m.box(2.62 + i * 0.12, 1.285, 0.10, 2.71 + i * 0.12, 1.50 + 0.03 * i, 0.26, c)
    m.box(-3.2, 1.785, 0.13, -2.98, 1.93, 0.15, "m_gold")
    return m


def door_mat():
    m = Model("WelcomeMat")
    m.box(-1.8, 0, -0.9, 1.8, 0.018, 0.9, "m_rubber", faces={"+y": None, "-y": None})
    m.picture_up("m_mat", 3.6, 1.8, 0, 0.018, 0)
    return m


def emblem():
    m = Model("FloorEmblem")
    n, r = 40, 1.9
    for i in range(1, n - 1):
        pts, uv = [], []
        for k in (0, i, i + 1):
            a = 2 * math.pi * k / n
            pts.append((r * math.cos(a), 0.017, r * math.sin(a)))
            uv.append((0.5 - math.cos(a) / 2, 0.5 - math.sin(a) / 2))
        m.tri("m_emblem", pts, (0, 1, 0), uv)
    return m


def hanging_moon():
    """Origin: the ceiling. The moon turns, and the little cargo pod flies round it."""
    lamp = Model("MoonLamp_Ring")
    ring(lamp, 0, -0.16, 0, 1.55, 0.12, 0.07, "m_white", "m_glow_warm", seg=36)
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        lamp.cylinder(1.49 * math.cos(a), 1.49 * math.sin(a), 0.008, -0.09, 0, "m_steel_dark", n=6)
    lamp.cylinder(0, 0, 0.012, -0.2, 0, "m_steel_dark", n=8)
    lamp.cylinder(0, 0, 0.07, -0.03, -0.004, "m_steel_dark", n=12)
    globe = Model("MoonLamp_Moon")
    ball(globe, "m_globe_moon", (0, -0.64, 0), 0.45, nu=28, nv=16, uv="globe")
    orbit = Model("MoonLamp_Pod")
    pipe(orbit, (0, -0.21, 0), (0.92, -0.42, 0), 0.006, "m_steel_dark", n=6)
    orbit.box(0.82, -0.56, -0.13, 1.02, -0.42, 0.10, "m_white")
    orbit.box(0.815, -0.52, -0.08, 1.025, -0.47, 0.03, "m_green")
    orbit.box(0.87, -0.54, 0.10, 0.97, -0.44, 0.17, "m_purple")
    for s in (-1, 1):
        a, b = sorted((0.92 + s * 0.105, 0.92 + s * 0.30))
        orbit.box(a, -0.495, -0.07, b, -0.485, 0.05, "m_solar", stretch=True)
    return [lamp, globe, orbit]


def display_case(name, kind):
    m = Model(name)
    m.box(-0.38, 0.06, -0.38, 0.38, 0.92, 0.38, "m_navy")
    m.box(-0.33, 0, -0.33, 0.33, 0.06, 0.33, "m_glow_purple")
    m.box(-0.40, 0.92, -0.40, 0.40, 0.97, 0.40, "m_white")
    for x in (-0.36, 0.36):
        for z in (-0.36, 0.36):
            m.box(x - 0.012, 0.97, z - 0.012, x + 0.012, 1.62, z + 0.012, "m_chrome")
    m.box(-0.375, 1.62, -0.375, 0.375, 1.65, 0.375, "m_white")
    m.box(-0.2, 1.612, -0.2, 0.2, 1.62, 0.2, "m_glow_white")
    for s in (-1, 1):
        a, b = sorted((s * 0.356, s * 0.362))
        m.box(a, 0.975, -0.345, b, 1.615, 0.345, "m_glass")
        m.box(-0.345, 0.975, a, 0.345, 1.615, b, "m_glass")
    m.box(-0.17, 0.97, -0.17, 0.17, 1.05, 0.17, "m_fabric_purple", tile=0.4)
    if kind == "rock":
        ball(m, "m_rock", (0, 1.2, 0), (0.17, 0.13, 0.14), nu=8, nv=6)
        ball(m, "m_rock", (0.09, 1.13, 0.08), (0.08, 0.06, 0.07), nu=7, nv=5)
    elif kind == "rocket":
        toy_rocket(m, 0, 1.05, 0, 0.06)
    else:
        m.box(-0.15, 1.052, -0.12, 0.15, 1.24, 0.12, "m_white")
        for s in (-1, 1):
            a, b = sorted((s * 0.152, s * 0.11))
            m.box(a, 1.056, -0.124, b, 1.244, 0.124, "m_green")
        m.box(-0.05, 1.24, -0.012, 0.05, 1.27, 0.012, "m_black")
    return m


def coffee_bar():
    m = Model("CoffeeBar")
    m.box(-1.2, 0.08, 0.0, 1.2, 0.88, 0.56, "m_navy")
    m.box(-1.16, 0, 0.04, 1.16, 0.08, 0.50, "m_black")
    m.box(-1.24, 0.88, 0, 1.24, 0.93, 0.62, "m_wood")
    for i in range(4):
        m.box(-1.17 + i * 0.59, 0.12, 0.56, -0.62 + i * 0.59, 0.84, 0.575, "m_white")
        m.box(-0.66 + i * 0.59, 0.55, 0.575, -0.64 + i * 0.59, 0.75, 0.6, "m_gold")
    T = 0.93
    m.box(-1.05, T, 0.1, -0.6, T + 0.42, 0.44, "m_steel_dark")                  # espresso machine
    m.box(-1.07, T + 0.42, 0.08, -0.58, T + 0.46, 0.46, "m_purple")
    m.box(-1.0, T + 0.02, 0.44, -0.65, T + 0.04, 0.56, "m_chrome")
    m.box(-0.87, T + 0.22, 0.44, -0.78, T + 0.28, 0.52, "m_chrome")
    m.box(-1.0, T + 0.33, 0.44, -0.86, T + 0.38, 0.444, "m_glow_green")
    m.cylinder(-0.825, 0.5, 0.035, T + 0.04, T + 0.11, "m_white", n=12, cap="m_coffee")
    for i in range(4):                                                            # cups
        m.cylinder(-0.42 + i * 0.1, 0.2, 0.038, T, T + 0.10 + (i % 2) * 0.03, ("m_purple", "m_cyan", "m_green", "m_yellow")[i], n=12, cap="m_white")
    m.cylinder(0.22, 0.28, 0.11, T, T + 0.02, "m_white", n=18)                    # cookies under a dome
    for i, (x, z) in enumerate(((0.17, 0.25), (0.27, 0.26), (0.22, 0.34))):
        m.cylinder(x, z, 0.036, T + 0.02, T + 0.035 + i * 0.002, "m_wood", n=10, cap="m_plush_cocoa")
    dome(m, "m_glass", 0.22, T + 0.021, 0.28, 0.10, 0.13, n=16, k=5)
    ball(m, "m_gold", (0.22, T + 0.165, 0.28), 0.014, nu=8, nv=6)
    m.box(0.55, T, 0.12, 1.05, T + 0.04, 0.46, "m_white")                         # fruit
    for i, (x, z, c) in enumerate(((0.66, 0.22, "m_red"), (0.78, 0.3, "m_green"), (0.9, 0.22, "m_orange"), (0.68, 0.36, "m_orange"), (0.92, 0.36, "m_red"))):
        ball(m, c, (x, T + 0.081, z), 0.046, nu=10, nv=8)
    return m


def water_station():
    m = Model("WaterStation")
    m.box(-0.18, 0.03, 0.04, 0.18, 1.0, 0.40, "m_white")
    m.box(-0.16, 0, 0.06, 0.16, 0.03, 0.38, "m_black")
    m.box(-0.13, 0.62, 0.40, 0.13, 0.88, 0.404, "m_navy")
    for x, c in ((-0.06, "m_blue"), (0.06, "m_red")):
        m.box(x - 0.02, 0.78, 0.404, x + 0.02, 0.83, 0.45, c)
    m.box(-0.12, 0.58, 0.40, 0.12, 0.61, 0.47, "m_steel_dark")
    m.cylinder(0, 0.22, 0.135, 1.0, 1.34, "m_water", n=16, cap="m_water")
    return m


def umbrella_stand():
    m = Model("UmbrellaStand")
    m.cylinder(0, 0, 0.14, 0, 0.5, "m_steel_dark", n=14, cap="m_black")
    m.cylinder(0, 0, 0.144, 0.4, 0.44, "m_green", n=14)
    for x, z, c in ((-0.05, 0.03, "m_purple"), (0.05, 0.05, "m_yellow"), (0.02, -0.06, "m_cyan")):
        m.cylinder(x, z, 0.03, 0.5, 0.78, c, n=8, r_top=0.012)
        m.cylinder(x, z, 0.009, 0.78, 0.92, "m_wood", n=6)
    return m


def flag(name, mat):
    """Indoor flag on a stand. The flag hangs to the viewer's right of the pole."""
    m = Model(name)
    m.cylinder(0, 0, 0.18, 0, 0.05, "m_black", n=16)
    m.cylinder(0, 0, 0.017, 0.05, 2.5, "m_gold", n=8)
    ball(m, "m_gold", (0, 2.53, 0), 0.04, nu=10, nv=8)
    W, H, top, n = 1.05, 0.62, 2.42, 7
    for i in range(n):
        xa, xb = -0.02 - W * i / n, -0.02 - W * (i + 1) / n
        za, zb = 0.035 * math.sin(i * 1.3), 0.035 * math.sin((i + 1) * 1.3)
        for s in (1, -1):
            o = s * 0.0022
            m.quad(mat, [(xa, top - H, za + o), (xb, top - H, zb + o), (xb, top, zb + o), (xa, top, za + o)], (0, 0, s),
                   [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])
    return m


def two_sided(name, a, b, w, h, rods=0.0):
    """Hanging sign: origin at the top centre (the ceiling when rods is its drop)."""
    m = Model(name)
    y1, y0 = -rods, -rods - h
    m.box(-w / 2 - 0.03, y0 - 0.03, -0.03, w / 2 + 0.03, y1 + 0.03, 0.03, "m_steel_dark")
    m.picture(a, w, h, 0, (y0 + y1) / 2, 0.034)
    pic_back(m, b, w, h, (y0 + y1) / 2, -0.034)
    if rods > 0.04:
        for x in (-w / 2 + 0.2, w / 2 - 0.2):
            m.box(x - 0.012, y1 + 0.03, -0.012, x + 0.012, 0, 0.012, "m_steel_dark")
    return m


def directory(fl):
    """Free-standing directory totem."""
    m = Model("Directory_%d" % fl)
    m.box(-0.5, 0.0, -0.16, 0.5, 0.05, 0.16, "m_steel_dark")
    m.box(-0.46, 0.05, -0.05, 0.46, 1.95, 0.05, "m_white")
    m.box(-0.47, 1.95, -0.06, 0.47, 2.0, 0.06, "m_purple")
    m.picture("m_directory_%d" % fl, 0.84, 1.07, 0, 1.33, 0.054)
    m.box(-0.42, 0.68, 0.05, 0.42, 0.70, 0.056, "m_glow_green")
    return m


def panel_light():
    """Flat ceiling light. Origin on the ceiling."""
    m = Model("CeilingPanel")
    m.box(-0.75, -0.05, -0.16, 0.75, 0, 0.16, "m_white", faces={"-y": None})
    m.quad("m_white", [(-0.75, -0.05, -0.16), (0.75, -0.05, -0.16), (0.75, -0.05, 0.16), (-0.75, -0.05, 0.16)], (0, -1, 0))
    m.quad("m_glow_white", [(-0.7, -0.054, -0.12), (0.7, -0.054, -0.12), (0.7, -0.054, 0.12), (-0.7, -0.054, 0.12)], (0, -1, 0))
    return m


# ------------------------------------------------------------------ gallery

def plinth_sign(m, mat, w, h, y, z, tilt=0.0):
    m.box(-w / 2 - 0.02, y - 0.02, z, w / 2 + 0.02, y + h + 0.02, z + 0.02, "m_steel_dark")
    m.picture(mat, w, h, 0, y + h / 2, z + 0.024)


def ctb_display():
    """The bag sizes side by side: real sizes, 1U to 6U."""
    m = Model("CTBSizes")
    m.box(-2.7, 0.05, -0.5, 2.7, 0.42, 0.5, "m_navy")
    m.box(-2.64, 0, -0.44, 2.64, 0.05, 0.44, "m_glow_purple")
    m.box(-2.74, 0.42, -0.54, 2.74, 0.46, 0.54, "m_white")
    T = 0.46
    xs = (-2.2, -1.25, -0.25, 0.85, 2.05)
    for x, (n, w, h, d, c) in zip(xs, (("1u", .502, .248, .425, "m_yellow"), ("2u", .502, .502, .425, "m_red"), ("3u", .749, .502, .425, "m_orange"),
                                       ("4u", .897, .533, .508, "m_purple"), ("6u", .897, .533, .819, "m_blue"))):
        m.box(x - w / 2, T, -d / 2, x + w / 2, T + h, d / 2, "m_steel_dark")
        for s in (-1, 1):
            a, b = sorted((x + s * (w / 2 + 0.006), x + s * (w / 2 - 0.035)))
            m.box(a, T + 0.004, -d / 2 - 0.006, b, T + h + 0.006, d / 2 + 0.006, c)
        m.box(x - 0.09, T + h, -0.014, x + 0.09, T + h + 0.03, 0.014, "m_black")
        m.box(x - 0.17, 0.16, 0.5, x + 0.17, 0.33, 0.51, "m_steel_dark")
        m.picture("m_ctb_" + n, 0.31, 0.15, x, 0.245, 0.514)
    return m


def big_rocket():
    m = Model("RocketModel")
    m.cylinder(0, 0, 0.85, 0, 0.22, "m_navy", n=28, cap="m_white")
    m.cylinder(0, 0, 0.858, 0.09, 0.12, "m_glow_cyan", n=28)
    y = 0.22
    for k in range(3):
        a = 2 * math.pi * k / 3
        pipe(m, (0.42 * math.cos(a), y, 0.42 * math.sin(a)), (0.2 * math.cos(a), y + 0.42, 0.2 * math.sin(a)), 0.022, "m_steel_dark", n=6)
    m.cylinder(0, 0, 0.13, y + 0.18, y + 0.4, "m_steel_dark", n=18, r_top=0.09)
    m.cylinder(0, 0, 0.27, y + 0.4, y + 1.5, "m_white", n=24)
    m.cylinder(0, 0, 0.274, y + 0.78, y + 0.9, "m_blue", n=24)
    m.cylinder(0, 0, 0.274, y + 1.3, y + 1.34, "m_black", n=24)
    m.cylinder(0, 0, 0.27, y + 1.5, y + 1.62, "m_steel_dark", n=24, r_top=0.31)
    m.cylinder(0, 0, 0.31, y + 1.62, y + 2.3, "m_white", n=24)
    m.cylinder(0, 0, 0.314, y + 1.72, y + 1.8, "m_purple", n=24)
    m.cylinder(0, 0, 0.31, y + 2.3, y + 2.62, "m_white", n=24, r_top=0.21)
    m.cylinder(0, 0, 0.21, y + 2.62, y + 2.88, "m_purple", n=24, r_top=0.0)
    for s in (-1, 1):
        x = s * 0.38
        m.cylinder(x, 0, 0.1, y + 0.36, y + 1.12, "m_white", n=16)
        m.cylinder(x, 0, 0.1, y + 1.12, y + 1.36, "m_purple", n=16, r_top=0.0)
        m.cylinder(x, 0, 0.07, y + 0.26, y + 0.36, "m_steel_dark", n=14, r_top=0.05)
    m.box(-0.36, 0.13, 0.86, 0.36, 0.30, 0.88, "m_steel_dark")
    m.box(-0.06, 0.012, 0.80, 0.06, 0.125, 0.875, "m_steel_dark")
    m.picture("m_sign_rocket", 0.68, 0.14, 0, 0.215, 0.884)
    return m


def suit_case():
    m = Model("SpacesuitCase")
    m.box(-0.6, 0.05, -0.5, 0.6, 0.3, 0.5, "m_navy")
    m.box(-0.55, 0, -0.45, 0.55, 0.05, 0.45, "m_glow_cyan")
    m.box(-0.62, 2.5, -0.52, 0.62, 2.6, 0.52, "m_navy")
    m.box(-0.3, 2.49, -0.25, 0.3, 2.5, 0.25, "m_glow_white")
    for x in (-0.58, 0.58):
        for z in (-0.48, 0.48):
            m.box(x - 0.015, 0.3, z - 0.015, x + 0.015, 2.5, z + 0.015, "m_chrome")
    for s in (-1, 1):
        a, b = sorted((s * 0.576, s * 0.582))
        m.box(a, 0.305, -0.46, b, 2.495, 0.46, "m_glass")
        m.box(-0.56, 0.305, 0.476 if s > 0 else -0.482, 0.56, 2.495, 0.482 if s > 0 else -0.476, "m_glass")
    y = 0.3
    for s in (-1, 1):                                       # boots, legs, arms, gloves
        ball(m, "m_lightgrey", (s * 0.13, y + 0.07, 0.04), (0.09, 0.07, 0.15), nu=12, nv=8)
        m.cylinder(s * 0.13, 0, 0.085, y + 0.1, y + 0.78, "m_white", n=14, r_top=0.11)
        m.cylinder(s * 0.13, 0, 0.105, y + 0.42, y + 0.47, "m_purple", n=14)
        pipe(m, (s * 0.25, y + 1.26, 0), (s * 0.37, y + 0.86, 0.08), 0.075, "m_white", n=12)
        ball(m, "m_white", (s * 0.25, y + 1.26, 0), 0.1, nu=12, nv=8)
        pipe(m, (s * 0.325, y + 1.01, 0.05), (s * 0.34, y + 0.96, 0.06), 0.08, "m_purple", n=12)
        ball(m, "m_lightgrey", (s * 0.38, y + 0.81, 0.09), 0.075, nu=12, nv=8)
    ball(m, "m_white", (0, y + 1.06, 0), (0.25, 0.36, 0.19), nu=18, nv=12)
    m.box(-0.13, y + 0.98, 0.15, 0.13, y + 1.16, 0.22, "m_lightgrey")
    for i, c in enumerate(("m_red", "m_glow_green", "m_blue")):
        m.box(-0.09 + i * 0.07, y + 1.05, 0.22, -0.05 + i * 0.07, y + 1.09, 0.23, c)
    m.box(-0.2, y + 0.86, -0.34, 0.2, y + 1.42, -0.15, "m_white")
    m.cylinder(0, 0, 0.15, y + 1.36, y + 1.43, "m_chrome", n=18)
    R = (0.2, 0.21, 0.2)
    front = lambda a, b, c: c > 0.35 and -0.6 < b < 0.62
    ball(m, "m_white", (0, y + 1.6, 0), R, nu=20, nv=14, keep=lambda *k: not front(*k))
    ball(m, "m_visor", (0, y + 1.6, 0), R, nu=20, nv=14, keep=front)
    m.box(-0.3, 0.1, 0.5, 0.3, 0.23, 0.51, "m_steel_dark")
    m.picture("m_sign_suit", 0.58, 0.12, 0, 0.165, 0.514)
    return m


def rock_table():
    m = Model("MoonRockTable")
    m.cylinder(0, 0, 0.42, 0.06, 0.78, "m_navy", n=24, r_top=0.6)
    m.cylinder(0, 0, 0.36, 0, 0.06, "m_black", n=24)
    m.cylinder(0, 0, 0.66, 0.78, 0.83, "m_white", n=28, cap="m_regolith")
    for x, z, r, h in ((-0.28, 0.1, 0.17, 0.13), (0.14, -0.2, 0.2, 0.16), (0.3, 0.2, 0.12, 0.09), (-0.05, 0.36, 0.08, 0.06)):
        ball(m, "m_rock", (x, 0.83 + h * 0.55, z), (r, h, r * 0.85), nu=8, nv=6)
    m.box(-0.34, 0.5, 0.60, 0.34, 0.66, 0.62, "m_steel_dark")
    m.box(-0.04, 0.55, 0.50, 0.04, 0.61, 0.60, "m_steel_dark")
    m.picture("m_sign_rocks", 0.64, 0.134, 0, 0.58, 0.624)
    return m


def moon_scale():
    """Scale plate with a screen post behind it (at -Z). Readout text is added by the builder."""
    m = Model("MoonScale")
    m.box(-0.55, 0, -0.45, 0.55, 0.045, 0.65, "m_steel_dark", faces={"+y": "m_tread"}, tile=0.4)
    m.box(-0.5, 0.045, 0.56, 0.5, 0.05, 0.6, "m_glow_green")
    m.box(-0.06, 0, -0.62, 0.06, 1.1, -0.52, "m_white")
    m.box(-0.5, 1.1, -0.62, 0.5, 1.84, -0.54, "m_steel_dark")
    m.picture("m_scr_scale", 0.92, 0.69, 0, 1.47, -0.536)
    m.box(-0.5, 1.88, -0.6, 0.5, 2.08, -0.56, "m_steel_dark")
    m.box(-0.03, 1.84, -0.59, 0.03, 1.88, -0.57, "m_steel_dark")
    m.picture("m_sign_scale", 0.94, 0.17, 0, 1.98, -0.556)
    return m


def kids_table():
    """Low table with blocks, two mushroom stools and a drawing."""
    m = Model("KidsTable")
    m.cylinder(0, 0, 0.45, 0.42, 0.46, "m_yellow", n=24)
    for k in range(3):
        a = 2 * math.pi * k / 3
        m.cylinder(0.3 * math.cos(a), 0.3 * math.sin(a), 0.03, 0, 0.42, "m_white", n=8)
    for x, z, c in ((-0.75, 0.12, "m_purple"), (0.7, 0.3, "m_green"), (0.1, -0.78, "m_cyan")):
        m.cylinder(x, z, 0.12, 0, 0.24, "m_white", n=14)
        ball(m, c, (x, 0.24, z), (0.19, 0.09, 0.19), nu=16, nv=8)
    m.picture_up("m_drawing", 0.24, 0.24, -0.16, 0.464, 0.14)
    for x, y, z, c in ((0.16, 0, -0.12, "m_red"), (0.26, 0, -0.1, "m_blue"), (0.205, 0.0905, -0.11, "m_green"), (0.05, 0, -0.26, "m_purple")):
        m.box(x - 0.045, 0.46 + y, z - 0.045, x + 0.045, 0.55 + y, z + 0.045, c)
    for i, c in enumerate(("m_red", "m_blue", "m_green")):
        pipe(m, (0.08 + i * 0.05, 0.469, 0.14), (0.12 + i * 0.05, 0.469, 0.26), 0.008, c, n=6)
    return m


def gift_shelf():
    m = Model("GiftShelf")
    m.box(-1.1, 0, 0, 1.1, 2.0, 0.03, "m_slats", tile=0.5)
    for s in (-1, 1):
        a, b = sorted((s * 1.1, s * 1.05))
        m.box(a, 0, 0.03, b, 2.0, 0.4, "m_white")
    for y in (0.1, 0.62, 1.12, 1.62):
        m.box(-1.05, y, 0.03, 1.05, y + 0.035, 0.38, "m_white")
    m.box(-1.1, 2.0, 0, 1.1, 2.05, 0.42, "m_purple")
    for i in range(5):                                      # toy rockets
        toy_rocket(m, -0.84 + i * 0.42, 1.155, 0.2, 0.036, body=("m_white", "m_yellow", "m_cyan", "m_white", "m_green")[i], nose=("m_purple", "m_blue", "m_red", "m_green", "m_purple")[i])
    for i in range(6):                                      # moon cushions
        ball(m, "m_globe_moon", (-0.85 + i * 0.34, 0.655 + 0.13, 0.2), 0.13, nu=16, nv=10, uv="globe")
    for i in range(7):                                      # mugs
        c = ("m_purple", "m_blue", "m_green", "m_white")[i % 4]
        m.cylinder(-0.87 + i * 0.29, 0.2, 0.045, 1.655, 1.755, c, n=12, cap="m_black")
        m.box(-0.87 + i * 0.29 + 0.044, 1.68, 0.192, -0.87 + i * 0.29 + 0.07, 1.735, 0.208, c)
    for i, c in enumerate(("m_blue", "m_purple", "m_green", "m_cyan")):   # boxes
        m.box(-0.95 + i * 0.5, 0.135, 0.08, -0.58 + i * 0.5, 0.4 + 0.04 * (i % 2), 0.34, c)
        m.box(-0.95 + i * 0.5 + 0.15, 0.133, 0.078, -0.58 + i * 0.5 - 0.15, 0.403 + 0.04 * (i % 2), 0.343, "m_white")
    return m


def film_screen():
    m = Model("FilmScreen")
    m.box(-2.52, 0.72, 0, 2.52, 3.28, 0.08, "m_steel_dark")
    m.picture("m_scr_film_00", 4.88, 2.44, 0, 2.0, 0.084)
    m.box(-2.52, 0.66, 0.0, 2.52, 0.70, 0.06, "m_glow_purple")
    for s in (-1, 1):
        x = s * 2.85
        m.box(x - 0.16, 0.8, 0, x + 0.16, 2.1, 0.22, "m_black")
        for y, r in ((1.1, 0.11), (1.45, 0.11), (1.8, 0.06)):
            pipe(m, (x, y, 0.22), (x, y, 0.23), r, "m_steel_dark", n=16)
            pipe(m, (x, y, 0.23), (x, y, 0.236), r * 0.4, "m_purple", n=12)
    return m


def hanging_globe(name, mat, r, drop):
    m = Model(name)
    m.cylinder(0, 0, 0.007, -drop + r - 0.01, 0, "m_steel_dark", n=6)
    ball(m, mat, (0, -drop, 0), r, nu=26, nv=16, uv="globe")
    return m


def rope_post():
    m = Model("RopePost")
    m.cylinder(0, 0, 0.15, 0, 0.025, "m_gold", n=16)
    m.cylinder(0, 0, 0.022, 0.025, 0.92, "m_gold", n=10)
    ball(m, "m_gold", (0, 0.94, 0), 0.036, nu=10, nv=8)
    return m


# diorama: file coordinates
DIO = dict(x0=-33.8, x1=-26.8, z0=37.9, z1=43.3, h=0.42)
CRATERS = ((-32.3, 39.4, 0.62, 0.13), (-28.2, 42.2, 0.75, 0.15), (-30.6, 42.5, 0.36, 0.08), (-31.5, 41.1, 0.28, 0.06), (-27.7, 38.7, 0.34, 0.07), (-29.6, 38.6, 0.24, 0.05))


def ground(x, z):
    """Height of the diorama's surface."""
    y = 0.50 + 0.035 * math.sin(x * 2.1) * math.cos(z * 1.7) + 0.02 * math.sin(x * 4.3 + z * 3.1)
    for cx, cz, r, d in CRATERS:
        q = math.hypot(x - cx, z - cz) / r
        if q < 1.5:
            y += -d * (1 - q * q) if q < 0.9 else d * 0.45 * math.exp(-((q - 1.05) / 0.18) ** 2)
    e = min(x - DIO["x0"], DIO["x1"] - x, z - DIO["z0"], DIO["z1"] - z)
    return DIO["h"] + 0.01 + (y - DIO["h"] - 0.01) * min(1, max(0, e - 0.06) / 0.35)


def diorama():
    m = Model("MoonBaseDiorama")
    x0, x1, z0, z1, h = (DIO[k] for k in ("x0", "x1", "z0", "z1", "h"))
    fbox(m, x0, 0.06, z0, x1, h, z1, "m_navy", faces={"+y": None})
    fbox(m, x0 + 0.05, 0, z0 + 0.05, x1 - 0.05, 0.06, z1 - 0.05, "m_glow_blue", faces={"+y": None})
    for a in ((x0 - 0.04, z0 - 0.04, x1 + 0.04, z0 + 0.05), (x0 - 0.04, z1 - 0.05, x1 + 0.04, z1 + 0.04), (x0 - 0.04, z0 + 0.05, x0 + 0.05, z1 - 0.05), (x1 - 0.05, z0 + 0.05, x1 + 0.04, z1 - 0.05)):
        fbox(m, a[0], h, a[1], a[2], h + 0.05, a[3], "m_white")
    nx, nz = 70, 54
    ax, bx, az, bz = x0 + 0.045, x1 - 0.045, z0 + 0.045, z1 - 0.045
    P = lambda i, j: (ax + (bx - ax) * i / nx, az + (bz - az) * j / nz)

    def v(i, j):
        x, z = P(i, j)
        e = 0.05
        n = _norm([-(ground(x + e, z) - ground(x - e, z)), 2 * e, -(ground(x, z + e) - ground(x, z - e))])
        return smooth_point((-x, ground(x, z), z), (-n[0], n[1], n[2]))
    V = [[v(i, j) for j in range(nz + 1)] for i in range(nx + 1)]
    for i in range(nx):
        for j in range(nz):
            q = [V[i][j], V[i + 1][j], V[i + 1][j + 1], V[i][j + 1]]
            for t in ((0, 1, 2), (0, 2, 3)):
                p = [q[k] for k in t]
                m.tri("m_regolith", p, (0, 1, 0), [(a[0] / 1.2, a[2] / 1.2) for a in p])

    def at(X, Z, dy=0.0):
        return -X, ground(X, Z) + dy, Z
    # lander
    x, y, z = at(-28.2, 42.2)
    for k in range(4):
        a = math.pi / 4 + math.pi / 2 * k
        c, s = math.cos(a), math.sin(a)
        gy = ground(-(x + 0.42 * c), z + 0.42 * s)
        m.cylinder(x + 0.42 * c, z + 0.42 * s, 0.06, gy - 0.02, gy + 0.02, "m_gold", n=10)
        pipe(m, (x + 0.42 * c, gy + 0.015, z + 0.42 * s), (x + 0.2 * c, y + 0.42, z + 0.2 * s), 0.014, "m_chrome", n=6)
    m.cylinder(x, z, 0.09, y + 0.16, y + 0.26, "m_steel_dark", n=14, r_top=0.05)
    m.cylinder(x, z, 0.28, y + 0.26, y + 0.5, "m_gold", n=8)
    m.cylinder(x, z, 0.21, y + 0.5, y + 0.78, "m_white", n=8, r_top=0.17)
    m.cylinder(x, z, 0.215, y + 0.56, y + 0.6, "m_purple", n=8, r_top=0.21)
    m.cylinder(x, z, 0.006, y + 0.78, y + 0.98, "m_chrome", n=6)
    dome(m, "m_white", x, y + 0.9, z, 0.05, -0.0 + 0.03, n=10, k=3)
    # habitat domes joined by a corridor, with a glowing door
    for X, Z, r in ((-31.0, 39.5, 0.62), (-29.7, 40.4, 0.45)):
        x, y, z = at(X, Z, -0.05)
        m.cylinder(x, z, r + 0.02, y, y + 0.1, "m_lightgrey", n=22)
        dome(m, "m_white", x, y + 0.1, z, r, r * 0.82, n=22, k=6)
        m.cylinder(x, z, 0.09, y + 0.1 + r * 0.8, y + 0.1 + r * 0.86, "m_purple", n=14)
        for k in range(5):
            a = 2 * math.pi * k / 5 + 0.4
            q = r * 0.93
            ball(m, "m_glow_warm", (x + q * math.cos(a), y + 0.1 + r * 0.32, z + q * math.sin(a)), 0.05, nu=8, nv=6)
    a, b = at(-31.0, 39.5), at(-29.7, 40.4)
    pipe(m, (a[0], a[1] + 0.13, a[2]), (b[0], b[1] + 0.13, b[2]), 0.13, "m_lightgrey", n=14, caps=False)
    x, y, z = at(-31.0, 40.12)
    m.box(x - 0.13, y - 0.05, z - 0.12, x + 0.13, y + 0.26, z + 0.06, "m_white")
    m.box(x - 0.08, y, z + 0.06, x + 0.08, y + 0.2, z + 0.066, "m_glow_green")
    # solar panels
    for k in range(3):
        x, y, z = at(-33.1 + k * 0.02, 41.0 + k * 0.62)
        m.cylinder(x, z, 0.014, y - 0.03, y + 0.21, "m_chrome", n=6)
        c, s = math.cos(0.6), math.sin(0.6)
        p = [(x - 0.26, y + 0.21 - 0.2 * s, z + 0.2 * c), (x + 0.26, y + 0.21 - 0.2 * s, z + 0.2 * c), (x + 0.26, y + 0.21 + 0.2 * s, z - 0.2 * c), (x - 0.26, y + 0.21 + 0.2 * s, z - 0.2 * c)]
        m.quad("m_solar", p, (0, c, s))
        m.quad("m_lightgrey", [(q[0], q[1] - 0.008, q[2] - 0.004) for q in p], (0, -c, -s))
    # rover
    x, y, z = at(-30.0, 41.9, 0.06)
    for dx in (-0.13, 0.13):
        for dz in (-0.16, 0, 0.16):
            pipe(m, (x + dx - 0.02, y, z + dz), (x + dx + 0.02, y, z + dz), 0.055, "m_steel_dark", n=12)
    m.box(x - 0.1, y + 0.02, z - 0.2, x + 0.1, y + 0.13, z + 0.2, "m_white")
    m.box(x - 0.104, y + 0.07, z - 0.204, x + 0.104, y + 0.09, z + 0.204, "m_green")
    m.box(x - 0.07, y + 0.13, z - 0.17, x + 0.07, y + 0.22, z - 0.02, "m_blue")
    m.cylinder(x, z + 0.13, 0.008, y + 0.13, y + 0.32, "m_chrome", n=6)
    m.box(x - 0.045, y + 0.32, z + 0.10, x + 0.045, y + 0.37, z + 0.16, "m_steel_dark")
    m.box(x - 0.03, y + 0.335, z + 0.16, x + 0.03, y + 0.36, z + 0.163, "m_glow_cyan")
    # supplies stacked by the lander, flag, antenna, stones
    for k, (dx, dz, dy, c) in enumerate(((0, 0, 0, "m_purple"), (0.2, 0.01, 0, "m_blue"), (0.1, 0.0, 0.121, "m_green"), (0.42, 0.05, 0, "m_yellow"))):
        x, y, z = at(-29.35, 42.75)
        m.box(x + dx - 0.08, y + dy - (0.03 if not dy else 0), z + dz - 0.07, x + dx + 0.08, y + dy + 0.12, z + dz + 0.07, "m_steel_dark")
        for s in (-1, 1):
            p, q = sorted((x + dx + s * 0.084, x + dx + s * 0.066))
            m.box(p, y + dy + 0.002, z + dz - 0.074, q, y + dy + 0.124, z + dz + 0.074, c)
    x, y, z = at(-27.5, 41.0)
    m.cylinder(x, z, 0.008, y - 0.02, y + 0.55, "m_chrome", n=6)
    for s in (1, -1):
        o = 0.0025 * s
        m.quad("m_flag_us", [(x - 0.012, y + 0.33, z + o), (x - 0.35, y + 0.33, z + o), (x - 0.35, y + 0.52, z + o), (x - 0.012, y + 0.52, z + o)], (0, 0, s))
    x, y, z = at(-32.9, 38.6)
    m.cylinder(x, z, 0.05, y - 0.03, y + 0.08, "m_lightgrey", n=10)
    m.cylinder(x, z, 0.012, y + 0.08, y + 0.6, "m_chrome", n=6)
    ball(m, "m_glow_red", (x, y + 0.61, z), 0.022, nu=8, nv=6)
    rnd = random.Random(6)
    for _ in range(26):
        X, Z = rnd.uniform(x0 + 0.4, x1 - 0.4), rnd.uniform(z0 + 0.4, z1 - 0.4)
        if any(math.hypot(X - a, Z - b) < r for a, b, r in ((-31, 39.5, 1), (-29.7, 40.4, .8), (-28.2, 42.2, .8), (-30, 41.9, .5), (-29.6, 42.75, .7), (-33.1, 41.6, 1), (-31, 40.4, .5), (-27.5, 41, .3), (-32.9, 38.6, .2),
                                                          (-30.95, 41.25, .35), (-30.6, 42.5, .3))):
            continue
        r = rnd.uniform(0.03, 0.08)
        x, y, z = at(X, Z)
        ball(m, "m_rock", (x, y, z), (r, r * 0.7, r * 0.9), nu=7, nv=5)
    # glass guard on all four sides
    gy0, gy1 = h + 0.05, 1.02
    for a, b in (((x0, z0), (x1, z0)), ((x1, z0), (x1, z1)), ((x1, z1), (x0, z1)), ((x0, z1), (x0, z0))):
        L = math.dist(a, b)
        n = round(L / 1.4)
        ux, uz = (b[0] - a[0]) / L, (b[1] - a[1]) / L
        for k in range(n):
            s, e = L * k / n + 0.03, L * (k + 1) / n - 0.03
            pa, pb = (a[0] + ux * s, a[1] + uz * s), (a[0] + ux * e, a[1] + uz * e)
            fbox(m, min(pa[0], pb[0]) - 0.004 * abs(uz), gy0 + 0.02, min(pa[1], pb[1]) - 0.004 * abs(ux), max(pa[0], pb[0]) + 0.004 * abs(uz), gy1 - 0.02, max(pa[1], pb[1]) + 0.004 * abs(ux), "m_glass")
            c = (a[0] + ux * L * k / n, a[1] + uz * L * k / n)
            fbox(m, c[0] - 0.018, gy0, c[1] - 0.018, c[0] + 0.018, gy1, c[1] + 0.018, "m_chrome")
    # sign on the lane side and on the theatre side
    fbox(m, x1, 0.14, 40.0, x1 + 0.02, 0.32, 41.2, "m_steel_dark")
    X, w = x1 + 0.024, 0.56
    m.quad("m_sign_base", [(-X, 0.155, 40.6 - w + 0.02), (-X, 0.155, 40.6 + w - 0.02), (-X, 0.305, 40.6 + w - 0.02), (-X, 0.305, 40.6 - w + 0.02)], (-1, 0, 0), [(1, 0), (0, 0), (0, 1), (1, 1)])
    fbox(m, -30.9, 0.14, z0 - 0.02, -29.7, 0.32, z0, "m_steel_dark")
    m.quad("m_sign_base", [(30.3 - 0.54, 0.155, z0 - 0.024), (30.3 + 0.54, 0.155, z0 - 0.024), (30.3 + 0.54, 0.305, z0 - 0.024), (30.3 - 0.54, 0.305, z0 - 0.024)], (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])
    return m


def star_ceiling():
    """Dark raft full of stars over the moon base. File coordinates."""
    m = Model("StarCeiling")
    x0, x1, z0, z1 = -34.2, -26.4, 37.5, 43.7
    fbox(m, x0, 3.90, z0, x1, 3.995, z1, "m_steel_dark", faces={"-y": None, "+y": None})
    m.quad("m_glow_stars", [(-x0, 3.90, z0), (-x1, 3.90, z0), (-x1, 3.90, z1), (-x0, 3.90, z1)], (0, -1, 0))
    for a in ((x0 - 0.05, z0 - 0.05, x1 + 0.05, z0), (x0 - 0.05, z1, x1 + 0.05, z1 + 0.05), (x0 - 0.05, z0, x0, z1), (x1, z0, x1 + 0.05, z1)):
        fbox(m, a[0], 3.88, a[1], a[2], 3.995, a[3], "m_purple", faces={"+y": None})
    return m


# ------------------------------------------------------------------ hallway

def room_sign(key):
    """Blade sign on a bracket: reads from both directions along the hallway. Back plate on the wall at z = 0, blade toward +Z."""
    m = Model("RoomSign_" + key)
    m.box(-0.05, -0.17, 0, 0.05, 0.17, 0.03, "m_steel_dark")
    m.box(-0.02, -0.16, 0.03, 0.02, 0.16, 1.27, "m_steel_dark")
    for s in (-1, 1):
        X = s * 0.024
        u = [(0, 0), (1, 0), (1, 1), (0, 1)]
        a, b = (1.25, 0.05) if s > 0 else (0.05, 1.25)      # reads left to right from either side
        m.quad("m_room_" + key, [(X, -0.15, b), (X, -0.15, a), (X, 0.15, a), (X, 0.15, b)], (s, 0, 0), [u[0], u[1], u[2], u[3]] if False else ([(0, 0), (1, 0), (1, 1), (0, 1)]))
    return m


def mural(k):
    m = Model("HallPicture_" + k)
    m.box(-1.66, -0.81, 0, 1.66, 0.81, 0.05, "m_white")
    m.picture("m_mural_" + k, 3.2, 1.5, 0, 0, 0.054)
    return m


def framed(name, mat, w, h):
    m = Model(name)
    m.box(-w / 2 - 0.03, -h / 2 - 0.03, 0, w / 2 + 0.03, h / 2 + 0.03, 0.035, "m_steel_dark")
    m.picture(mat, w, h, 0, 0, 0.039)
    return m


def phase(k):
    m = Model("MoonPhase_%d" % k)
    n, r = 28, 0.42
    P = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
    pipe(m, (0, 0, 0.015), (0, 0, 0.05), r + 0.04, "m_navy", n=n)
    pipe(m, (0, 0, 0.0), (0, 0, 0.015), r + 0.07, "m_glow_warm", n=n)
    for i in range(1, n - 1):
        q = [P[0], P[i], P[i + 1]]
        m.tri("m_scr_phase_%d" % k, [(a * r, b * r, 0.054) for a, b in q], (0, 0, 1), [(0.5 - a * 0.46, 0.5 + b * 0.46) for a, b in q])
    return m


def lockers():
    m = Model("CrewLockers")
    n, w = 6, 0.42
    L = n * w
    m.box(-L / 2, 0.08, 0, L / 2, 1.82, 0.44, "m_steel_dark")
    m.box(-L / 2 + 0.02, 0, 0.03, L / 2 - 0.02, 0.08, 0.40, "m_black")
    m.box(-L / 2 - 0.01, 1.82, 0, L / 2 + 0.01, 1.86, 0.47, "m_white")
    for i in range(n):
        x = L / 2 - w * (i + 0.5)
        m.box(x - w / 2 + 0.008, 0.1, 0.44, x + w / 2 - 0.008, 1.8, 0.456, "m_" + ("purple", "blue", "green")[i % 3], faces={"+z": None})
        m.picture("m_locker_" + ("purple", "blue", "green")[i % 3], w - 0.016, 1.7, x, 0.95, 0.456)
    m.box(-L / 2 + 0.2, 1.86, 0.08, -L / 2 + 0.55, 2.1, 0.36, "m_purple")
    ball(m, "m_white", (L / 2 - 0.4, 2.0, 0.22), (0.15, 0.14, 0.15), nu=16, nv=10)          # a helmet left on top
    ball(m, "m_visor", (L / 2 - 0.4, 2.0, 0.265), (0.12, 0.10, 0.12), nu=14, nv=8, keep=lambda a, b, c: c > 0.2)
    return m


def fountain():
    m = Model("WaterFountain")
    m.box(-0.22, 0.55, 0, 0.22, 0.9, 0.34, "m_chrome")
    m.box(-0.24, 0.9, 0, 0.24, 0.94, 0.38, "m_white")
    m.box(-0.16, 0.941, 0.1, 0.16, 0.944, 0.32, "m_water")
    m.box(-0.22, 0.94, 0, 0.22, 1.5, 0.06, "m_white")
    m.box(-0.1, 1.2, 0.06, 0.1, 1.42, 0.07, "m_navy")
    m.box(-0.06, 1.36, 0.07, 0.06, 1.39, 0.074, "m_glow_cyan")
    pipe(m, (-0.14, 0.94, 0.12), (-0.14, 1.02, 0.17), 0.012, "m_chrome", n=8)
    return m


def telescope():
    m = Model("Telescope")
    for k in range(3):
        a = 2 * math.pi * k / 3 + math.pi / 2
        pipe(m, (0.42 * math.cos(a), 0.012, 0.42 * math.sin(a)), (0.03 * math.cos(a), 1.05, 0.03 * math.sin(a)), 0.018, "m_wood", n=8)
    m.cylinder(0, 0, 0.055, 1.02, 1.12, "m_steel_dark", n=12)
    a, b = (0, 1.02, -0.45), (0, 1.42, 0.50)
    pipe(m, a, b, 0.065, "m_white", n=16)
    u = _norm([b[i] - a[i] for i in range(3)])
    q = lambda t: tuple(a[i] + u[i] * t for i in range(3))
    L = math.dist(a, b)
    pipe(m, q(L - 0.02), q(L + 0.12), 0.078, "m_purple", n=16, cap_mat="m_glow_cyan")
    pipe(m, q(0.25), q(0.29), 0.069, "m_gold", n=16)
    pipe(m, q(-0.1), q(0.0), 0.032, "m_steel_dark", n=12)
    pipe(m, (0.09, 1.30, 0.02), (0.09, 1.38, 0.21), 0.016, "m_steel_dark", n=10)
    return m


def stool():
    m = Model("Stool")
    m.cylinder(0, 0, 0.17, 0.44, 0.52, "m_fabric_purple", n=16)
    m.cylinder(0, 0, 0.022, 0.03, 0.44, "m_chrome", n=8)
    m.cylinder(0, 0, 0.17, 0, 0.03, "m_steel_dark", n=16)
    return m


def ring_light(name, R, drop):
    m = Model(name)
    ring(m, 0, -drop, 0, R, 0.09, 0.07, "m_white", "m_glow_warm", seg=30)
    for k in range(3):
        a = 2 * math.pi * k / 3
        m.cylinder((R - 0.045) * math.cos(a), (R - 0.045) * math.sin(a), 0.006, -drop + 0.07, 0, "m_steel_dark", n=6)
    return m


def noticeboard():
    return framed("NoticeBoard", "m_noticeboard", 1.75, 1.0)


# ------------------------------------------------------------------ easter eggs

def star(m, mat, c, r, d):
    P = [(c[0] + math.sin(math.pi * i / 5) * (r if i % 2 == 0 else r * 0.52), c[1] + math.cos(math.pi * i / 5) * (r if i % 2 == 0 else r * 0.52), c[2]) for i in range(10)]
    for z in (d, -d):
        for i in range(10):
            a, b = P[i], P[(i + 1) % 10]
            m.tri(mat, [a, b, (c[0], c[1], c[2] + z)], tuple(_norm([(a[0] + b[0]) / 2 - c[0], (a[1] + b[1]) / 2 - c[1], z * 1.5])))


def plush_girl(name, hair, coat, coat_dark, face, style):
    """Palm-sized plush person sitting down, legs forward. Front = +Z. Our own characters, same family as Luma and Pippa."""
    m = Model(name)
    SK, HY = "m_plush_skin", 0.196
    ball(m, coat, (0, 0.072, 0), (0.066, 0.068, 0.056))
    ball(m, "m_plush_cream", (0, 0.122, 0.004), (0.05, 0.017, 0.046), nv=6)
    for s in (-1, 1):
        ball(m, coat_dark, (s * 0.034, 0.024, 0.062), (0.024, 0.022, 0.044), nu=12, nv=8)
        ball(m, "m_plush_cream", (s * 0.036, 0.03, 0.108), (0.026, 0.029, 0.021), nu=12, nv=8)
        ball(m, coat, (s * 0.056, 0.082, 0.034), (0.02, 0.021, 0.04), nu=12, nv=8)
        ball(m, SK, (s * 0.034, 0.078, 0.07), (0.014, 0.014, 0.014), nu=10, nv=6)
    R = (0.09, 0.08, 0.078)
    face_on = lambda x, y, z: z > 0.45 and abs(x) < 0.8 and -0.75 < y < 0.45
    ball(m, SK, (0, HY, 0), R, nu=24, nv=14, keep=lambda *d: not face_on(*d))
    ball(m, face, (0, HY, 0), R, nu=24, nv=14, keep=face_on, uv=lambda x, y, z: (0.5 - x / 1.8, (y + 0.85) / 1.5))
    ball(m, hair, (0, HY + 0.008, -0.022), (0.1007, 0.0893, 0.0834), nu=24, nv=14)
    for x, w, y in ((-0.052, 0.024, 0.236), (-0.018, 0.024, 0.242), (0.018, 0.025, 0.24), (0.052, 0.024, 0.234)):
        ball(m, hair, (x, y, 0.066 - abs(x) * 0.32), (w, 0.022, 0.016), nu=12, nv=8)
    ball(m, hair, (0, 0.2333, 0.0071), (0.0891, 0.0553, 0.0697), nu=22, nv=12, keep=lambda x, y, z: y > 0.05)
    if style == "bob":                       # Mimi: snowy bob, strawberry clip, a little watering can
        for s in (-1, 1):
            ball(m, hair, (s * 0.083, 0.168, 0.02), (0.024, 0.05, 0.034), nu=12, nv=8)
        ball(m, hair, (0, 0.155, -0.055), (0.085, 0.04, 0.04), nu=16, nv=8)
        ball(m, "m_plush_berry", (0.062, 0.243, 0.06), (0.016, 0.018, 0.012), nu=10, nv=8)
        for k in (-1, 0, 1):
            ball(m, "m_leaf", (0.062 + k * 0.009, 0.261, 0.061), (0.006, 0.006, 0.005), nu=8, nv=6)
        m.cylinder(0, 0.086, 0.021, 0.056, 0.09, "m_plush_gold", n=12, cap="m_water")
        pipe(m, (-0.018, 0.064, 0.09), (-0.048, 0.088, 0.104), 0.005, "m_plush_gold", n=6)
    else:                                    # Nova: low twin tails, a round space helmet pushed back, holds a star
        for s in (-1, 1):
            ball(m, "m_plush_gold", (s * 0.094, 0.165, 0.0), (0.012, 0.012, 0.012), nu=10, nv=6)
            ball(m, hair, (s * 0.112, 0.128, 0.006), (0.024, 0.042, 0.024), nu=12, nv=8)
        for s in (-1, 1):                                                    # bear-free: two tiny antennae with stars
            pipe(m, (s * 0.03, 0.276, 0.0), (s * 0.046, 0.318, 0.004), 0.0035, "m_plush_cream", n=6)
            star(m, "m_plush_gold", (s * 0.048, 0.328, 0.005), 0.015, 0.006)
        star(m, "m_plush_gold", (0, 0.084, 0.088), 0.04, 0.018)
    return m


# ------------------------------------------------------------------ entrance (file coordinates)

ENT = dict(z0=12.75, z1=17.25, top=3.8, head=2.92, x=-36.225, leaf=1.25)


def entrance():
    """Frame, side panes and the pane above. The two sliding leaves are separate models."""
    m = Model("EntranceFrame")
    z0, z1, top, H, x = ENT["z0"], ENT["z1"], ENT["top"], ENT["head"], ENT["x"]
    a, b = x - 0.09, x + 0.09
    fr = "m_steel_dark"
    for za, zb in ((z0 + 0.002, z0 + 0.07), (z1 - 0.07, z1 - 0.002)):
        fbox(m, a, 0, za, b, top - 0.002, zb, fr)
    fbox(m, a, H, z0 + 0.07, b, H + 0.12, z1 - 0.07, fr)
    fbox(m, a, top - 0.07, z0 + 0.07, b, top - 0.002, z1 - 0.07, fr)
    fbox(m, x + 0.09, H + 0.03, 13.6, x + 0.094, H + 0.06, 16.4, "m_glow_green")
    for z in (13.72, 16.28):
        fbox(m, a + 0.005, 0.0, z - 0.03, x - 0.02, H, z + 0.03, fr)
        fbox(m, x - 0.03, H + 0.12, z - 0.02, x + 0.03, top - 0.07, z + 0.02, fr)
    for za, zb in ((z0 + 0.07, 13.69), (16.31, z1 - 0.07)):
        fbox(m, x - 0.055, 0.08, za + 0.01, x - 0.045, H - 0.01, zb - 0.01, "m_glass")
        fbox(m, x - 0.08, 0, za, x - 0.02, 0.07, zb, fr)
    for za, zb in ((z0 + 0.07, 13.70), (13.74, 16.26), (16.30, z1 - 0.07)):
        fbox(m, x - 0.005, H + 0.13, za + 0.01, x + 0.005, top - 0.08, zb - 0.01, "m_glass")
    return m


def entrance_leaf():
    """One sliding leaf. Origin: its middle, floor. Local X runs along the wall."""
    m = Model("EntranceLeaf")
    w, H = ENT["leaf"] / 2 - 0.004, ENT["head"] - 0.012
    for s in (-1, 1):
        p, q = sorted((s * w, s * (w - 0.06)))
        m.box(p, 0.015, -0.025, q, H, 0.025, "m_white")
    m.box(-w + 0.06, 0.015, -0.025, w - 0.06, 0.12, 0.025, "m_white")
    m.box(-w + 0.06, H - 0.07, -0.025, w - 0.06, H, 0.025, "m_white")
    m.box(-w + 0.066, 0.126, -0.004, w - 0.066, H - 0.076, 0.004, "m_glass")
    for z in (0.012, -0.018):
        m.box(-w + 0.06, 1.08, z, w - 0.06, 1.14, z + 0.006, "m_purple")
    return m


# ------------------------------------------------------------------ elevator (file coordinates)

LIFT = dict(x0=-24.53, x1=-22.49, z0=6.50, z1=9.215, ox0=-24.53, ox1=-22.53, door=2.97, top=9.0, step=0.03)
SLAB = (-24.55, -22.55, 3.35, 6.438)
Z_DOOR = (9.245, 9.275, 9.305)            # the three door panels run in their own tracks


def shaft():
    """Everything that stands still: glass shaft, frames, sills, the shorter piece of floor and the stair glass."""
    L = LIFT
    m = Model("ElevatorShaft")
    T, st = L["top"] - 0.002, "m_steel_dark"
    # west side: solid panel with the picture you ride past on the inside
    fbox(m, -24.549, 0, 6.44, -24.53, 4.0, 9.348, "m_white", faces={"-x": None})
    fbox(m, -24.549, 4.0, 6.44, -24.53, T, 9.348, "m_white", faces={"-x": None, "-y": None})
    X = -24.527
    m.quad("m_ride_mural", [(-X, 0.03, 6.52), (-X, 0.03, 9.2), (-X, T, 9.2), (-X, T, 6.52)], (-1, 0, 0), [(1, 0), (0, 0), (0, 1), (1, 1)])
    # east side: glass in a slim frame
    for y0, y1 in ((0.0, 3.98), (4.37, T)):
        fbox(m, -22.485, y0 + 0.06, 6.56, -22.475, y1 - 0.06, 9.18, "m_glass")
        for a, b in ((y0, y0 + 0.05), (y1 - 0.05, y1)):
            fbox(m, -22.49, a, 6.50, -22.47, b, 9.24, st)
    fbox(m, -22.49, 3.98, 6.50, -22.47, 4.37, 9.348, st)
    for y0, y1 in ((0.05, 3.93), (4.42, T - 0.05)):
        for z0, z1 in ((6.50, 6.55), (9.19, 9.24)):
            fbox(m, -22.49, y0, z0, -22.47, y1, z1, st)
    # back: glass
    for y0, y1 in ((0.0, 3.98), (4.37, T)):
        fbox(m, -24.47, y0 + 0.06, 6.466, -22.55, y1 - 0.06, 6.476, "m_glass")
        for a, b in ((y0, y0 + 0.05), (y1 - 0.05, y1)):
            fbox(m, -24.53, a, 6.445, -22.47, b, 6.498, st)
        for a, b in ((-24.53, -24.48), (-22.54, -22.47)):
            fbox(m, a, y0 + 0.05, 6.445, b, y1 - 0.05, 6.498, st)
    fbox(m, -24.53, 3.98, 6.445, -22.47, 4.37, 6.498, st)
    # front frames, one per floor
    H = L["door"]
    for f, ceil in ((0.0, 3.998), (F2, T)):
        fbox(m, -24.64, f + 0.002, 9.352, -24.53, f + H, 9.40, "m_purple")
        fbox(m, -22.53, f + 0.002, 9.352, -22.465, f + H, 9.40, "m_purple")
        fbox(m, -24.64, f + H, 9.352, -22.465, ceil, 9.40, "m_navy")
        fbox(m, -24.52, f + H + 0.02, 9.40, -22.54, f + H + 0.045, 9.406, "m_glow_green")
        # sill: a gentle ramp in front, tread plate up to the cab
        s = f + L["step"]
        fbox(m, -24.53, f + 0.001 if f == 0 else 4.02, 9.225, -22.53, s, 9.349, "m_tread", tile=0.4)
        a, b = 24.528, 22.532
        m.quad("m_tread", [(a, s, 9.349), (b, s, 9.349), (b, f + 0.003, 9.56), (a, f + 0.003, 9.56)], (0, 1, 0.14), [(0, 0), (5, 0), (5, .5), (0, .5)])
        for x, q in ((a, 1), (b, -1)):
            m.tri("m_steel_dark", [(x, s, 9.352), (x, f + 0.003, 9.56), (x, f + 0.003, 9.352)], (q, 0, 0))
        fbox(m, -24.625, f + 1.0, 9.40, -24.545, f + 1.24, 9.412, "m_steel_dark")            # call buttons
        for y in (1.06, 1.15):
            fbox(m, -24.605, f + y, 9.412, -24.565, f + y + 0.04, 9.422, "m_glow_green")
    # machinery under the roof
    fbox(m, -24.5, 8.72, 7.78, -22.51, 8.86, 7.94, "m_yellow")
    pipe(m, (23.7, 8.62, 7.86), (23.3, 8.62, 7.86), 0.16, "m_steel_dark", n=18)
    fbox(m, -23.29, 8.45, 7.72, -22.95, 8.71, 8.0, "m_blue")
    # the piece of floor behind the shaft (the old one was longer)
    x0, x1, z0, z1 = SLAB
    fbox(m, x0, 4.0, z0, x1, F2, z1, "m_fac_white", faces={"+y": "m_fac_floor", "-z": None}, tile=1.0)
    # glass rail along the stairs, behind and in front of the shaft
    for za, zb, xa, xb in ((5.152, 6.438, -22.628, -22.552), (9.405, 11.868, -22.546, -22.526)):
        c = (xa + xb) / 2
        fbox(m, xa, F2 + 1.05, za, xb, F2 + 1.11, zb, "m_fac_darkblue")
        fbox(m, c - 0.006, F2 + 0.03, za + 0.01, c + 0.006, F2 + 1.045, zb - 0.01, "m_glass")
        fbox(m, xa, F2 - 0.10 if xa > -22.6 else F2 + 0.001, za, xb, F2 + 0.025, zb, "m_fac_darkblue")
    return m


def lift_cab():
    """The part that moves, parked on floor 1."""
    L = LIFT
    m = Model("ElevatorCab")
    x0, x1, z0, z1 = L["x0"] + 0.01, L["x1"] - 0.01, 6.51, 9.215
    st = "m_steel_dark"
    fbox(m, x0, 0.006, z0, x1, L["step"], z1, st, faces={"+y": "m_tread"}, tile=0.4)
    for x in (x0, x1 - 0.02):
        for z in (z0, z1 - 0.05):
            fbox(m, x, L["step"], z, x + 0.02, 3.0, z + 0.05, "m_chrome")
    fbox(m, x0, 3.0, z0, x1, 3.06, z1, "m_white")
    fbox(m, x0 + 0.25, 2.985, z0 + 0.35, x1 - 0.25, 3.0, z1 - 0.35, "m_glow_white")
    fbox(m, x0 + 0.15, 2.99, z0 + 0.25, x1 - 0.15, 3.0, z1 - 0.25, "m_purple")
    # thin padded bumper across the back (an invisible stop in front of it keeps robot noses off the glass)
    fbox(m, x0 + 0.02, 0.32, z0 + 0.01, x1 - 0.02, 0.98, z0 + 0.07, "m_fabric_purple", tile=0.5)
    fbox(m, x0 + 0.02, 0.98, z0 + 0.01, x1 - 0.02, 1.02, z0 + 0.09, "m_white")
    fbox(m, x0 + 0.02, 0.60, z0 + 0.07, x1 - 0.02, 0.70, z0 + 0.075, "m_hazard_purple", tile=0.4)
    # button panel above it
    fbox(m, -23.72, 1.10, z0 + 0.02, -23.30, 1.66, z0 + 0.06, st)
    fbox(m, -23.55, 1.02, z0 + 0.025, -23.47, 1.10, z0 + 0.055, st)
    m.picture("m_scr_buttons", 0.36, 0.48, 23.51, 1.38, z0 + 0.064)
    fbox(m, -23.62, 3.06, 7.76, -23.38, 3.16, 7.96, "m_yellow")
    return m


def lift_door():
    """One of the three panels of a door. Origin: bottom centre, front +Z. They stack behind the frame's top when open."""
    w, h = 0.995, LIFT["door"] / 3
    m = Model("ElevatorDoorPanel")
    m.box(-w, 0.002, -0.011, w, h + 0.01, 0.011, "m_liftdoor", tile=0.5)
    for z, q in ((0.011, 0.013), (-0.013, -0.011)):
        m.box(-w, 0.03, z, w, 0.07, q, "m_purple")
    return m


def floor_display():
    """Dark plate the live floor number is written on. Back on the wall, centred."""
    m = Model("FloorDisplay")
    m.box(-0.25, -0.24, 0, 0.25, 0.24, 0.03, "m_steel_dark")
    m.box(-0.22, -0.21, 0.03, 0.22, 0.21, 0.034, "m_black")
    return m


def lift_cable():
    """1 m of cable hanging down from the origin; the script stretches it."""
    m = Model("ElevatorCable")
    for x in (-0.06, 0.06):
        m.cylinder(x, 0, 0.009, -1.0, 0, "m_steel_dark", n=6)
    return m


def baked():
    return [shaft(), lift_cab(), entrance(), diorama(), star_ceiling()]


def build_props():
    out = [lift_door(), lift_cable(), floor_display(), entrance_leaf(), reception_desk(), office_chair(), reception_wall(), door_mat(), emblem()] + hanging_moon()
    out += [sofa("Sofa", 2.86), sofa("Armchair", 1.1, "m_fabric_blue"), coffee_table(), rug(), floor_lamp(), side_table(), planter("Planter", 1.8, 3), planter("PlanterShort", 1.1, 9),
            tall_plant(), bench(), window_seat(), bench("FilmBench", 3.2, "m_fabric_blue"), bins(), extinguisher(), coffee_bar(), water_station(), umbrella_stand(),
            flag("Flag_US", "m_flag_us"), flag("Flag_Team", "m_logo"), display_case("DisplayCase_Rock", "rock"), display_case("DisplayCase_Rocket", "rocket"), display_case("DisplayCase_Bag", "bag"),
            panel_model("LobbyTV", 2.4, 1.35, "m_scr_tv_00", depth=0.06), panel_model("RobotCrewWall", 3.84, 2.0, "m_robotcrew", frame_mat="m_purple"),
            directory(1), directory(2), panel_light(),
            two_sided("Sign_MainHall", "m_sign_hall", "m_sign_lobby", 2.8, 0.54), two_sided("Sign_Gallery", "m_sign_gallery", "m_sign_lobby", 2.8, 0.54),
            two_sided("Sign_GalleryHall", "m_sign_hall", "m_sign_gallery", 2.8, 0.54),
            panel_model("Sign_Exit", 0.48, 0.165, "m_sign_exit", depth=0.03, frame=0.008), panel_model("Sign_Floor1", 1.36, 0.4, "m_sign_floor1", depth=0.03, frame=0.02),
            panel_model("Sign_Floor2", 1.36, 0.4, "m_sign_floor2", depth=0.03, frame=0.02), panel_model("BigNumber_1", 1.6, 2.2, "m_bignum_1", depth=0.02, frame=0.03, frame_mat="m_purple"),
            panel_model("Sign_Theater", 1.8, 0.35, "m_sign_film", depth=0.03, frame=0.02), two_sided("Sign_CTB", "m_sign_ctb", "m_sign_ctb", 2.88, 0.4),
            ctb_display(), big_rocket(), suit_case(), rock_table(), moon_scale(), kids_table(), gift_shelf(), film_screen(),
            hanging_globe("HangingEarth", "m_globe_earth", 0.42, 0.95),
            panel_model("JourneyWall", 9.6, 2.4, "m_scr_journey", depth=0.08, frame=0.06), noticeboard(), lockers(), fountain(), telescope(), stool(),
            ring_light("RingLight_L", 0.62, 1.15), ring_light("RingLight_S", 0.4, 0.85),
            plush_girl("MiniPlush_Mimi", "m_plush_snow", "m_plush_mint", "m_plush_mint_dark", "m_plush_face_c", "bob"),
            plush_girl("MiniPlush_Nova", "m_plush_rose", "m_plush_sky", "m_plush_sky_dark", "m_plush_face_d", "tails")]
    out += [mural(k) for k in "abc"] + [phase(k) for k in range(N_PHASE)] + [room_sign(k) for k, _, _ in ROOMS]
    out += [framed("Poster_" + k, "m_poster_" + k, 0.9, 1.35) for k in "abcd"]
    return out
