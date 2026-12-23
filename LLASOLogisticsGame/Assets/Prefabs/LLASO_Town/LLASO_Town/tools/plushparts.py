"""Small props shared with the other LLASO packs. Front = +Z, standing on y = 0 (wall props: back on z = 0)."""
import random

from core import *  # noqa: F401,F403
from core import _norm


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


def side_table():
    m = Model("SideTable")
    m.cylinder(0, 0, 0.24, 0.5, 0.54, "m_white", n=18)
    m.cylinder(0, 0, 0.03, 0.03, 0.5, "m_gold", n=8)
    m.cylinder(0, 0, 0.16, 0, 0.03, "m_gold", n=16)
    m.cylinder(0.05, 0.04, 0.042, 0.54, 0.63, "m_purple", n=12, cap="m_coffee")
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


def framed(name, mat, w, h):
    m = Model(name)
    m.box(-w / 2 - 0.03, -h / 2 - 0.03, 0, w / 2 + 0.03, h / 2 + 0.03, 0.035, "m_steel_dark")
    m.picture(mat, w, h, 0, 0, 0.039)
    return m


def stool():
    m = Model("Stool")
    m.cylinder(0, 0, 0.17, 0.44, 0.52, "m_fabric_purple", n=16)
    m.cylinder(0, 0, 0.022, 0.03, 0.44, "m_chrome", n=8)
    m.cylinder(0, 0, 0.17, 0, 0.03, "m_steel_dark", n=16)
    return m


def star(m, mat, c, r, d):
    P = [(c[0] + math.sin(math.pi * i / 5) * (r if i % 2 == 0 else r * 0.52), c[1] + math.cos(math.pi * i / 5) * (r if i % 2 == 0 else r * 0.52), c[2]) for i in range(10)]
    for z in (d, -d):
        for i in range(10):
            a, b = P[i], P[(i + 1) % 10]
            m.tri(mat, [a, b, (c[0], c[1], c[2] + z)], tuple(_norm([(a[0] + b[0]) / 2 - c[0], (a[1] + b[1]) / 2 - c[1], z * 1.5])))


def plush_base(name, hair, coat, coat_dark, face):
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
    for x, w, y in ((-0.052, 0.024, 0.236), (-0.018, 0.024, 0.242), (0.018, 0.025, 0.24), (0.052, 0.0245, 0.2355)):
        ball(m, hair, (x, y, 0.066 - abs(x) * 0.32), (w, 0.022, 0.016), nu=12, nv=8)
    ball(m, hair, (0, 0.2333, 0.0071), (0.0891, 0.0553, 0.0697), nu=22, nv=12, keep=lambda x, y, z: y > 0.05)
    return m



def dome(m, mat, cx, y, cz, r, h, n=18, k=6):
    ball(m, mat, (cx, y, cz), (r, h, r), nu=n, nv=2 * k, keep=lambda a, b, c: b > 0)
