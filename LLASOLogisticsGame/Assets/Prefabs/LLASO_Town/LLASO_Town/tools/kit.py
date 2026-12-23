"""Building kit: walls you can hang windows, signs, awnings and doors on. Front = +Z, origin = middle of the front at the ground."""
from core import *  # noqa: F401,F403

UP = (0.0, 1.0, 0.0)


class Wall:
    """A flat wall. a runs to the viewer's right along it, y is up, d is how far something sticks out."""

    def __init__(self, m, origin, normal):
        self.m, self.o, self.n = m, origin, normal
        self.u = (-normal[2], 0.0, normal[0])          # cross(up, forward) for somebody facing the wall

    def p(self, a, y, d=0.0):
        return tuple(self.o[i] + self.u[i] * a + UP[i] * y + self.n[i] * d for i in range(3))

    def pic(self, mat, a, y, w, h, d=0.03, uv=None):
        u0, v0, u1, v1 = uv or (0, 0, 1, 1)
        self.m.quad(mat, [self.p(a - w / 2, y, d), self.p(a + w / 2, y, d), self.p(a + w / 2, y + h, d), self.p(a - w / 2, y + h, d)],
                    self.n, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])

    def box(self, mat, a0, y0, a1, y1, d0, d1, front=None, tile=2.0, skip=("back",)):
        P = self.p
        neg = tuple(-c for c in self.u)
        S = {"front": ([P(a0, y0, d1), P(a1, y0, d1), P(a1, y1, d1), P(a0, y1, d1)], self.n, a1 - a0, y1 - y0),
             "back": ([P(a0, y0, d0), P(a1, y0, d0), P(a1, y1, d0), P(a0, y1, d0)], tuple(-c for c in self.n), a1 - a0, y1 - y0),
             "right": ([P(a1, y0, d1), P(a1, y0, d0), P(a1, y1, d0), P(a1, y1, d1)], self.u, d1 - d0, y1 - y0),
             "left": ([P(a0, y0, d0), P(a0, y0, d1), P(a0, y1, d1), P(a0, y1, d0)], neg, d1 - d0, y1 - y0),
             "top": ([P(a0, y1, d1), P(a1, y1, d1), P(a1, y1, d0), P(a0, y1, d0)], UP, a1 - a0, d1 - d0),
             "bottom": ([P(a0, y0, d0), P(a1, y0, d0), P(a1, y0, d1), P(a0, y0, d1)], (0, -1, 0), a1 - a0, d1 - d0)}
        for k, (pts, n, w, h) in S.items():
            if k in skip:
                continue
            q = (front, [(0, 0), (1, 0), (1, 1), (0, 1)]) if k == "front" and front else (mat, [(0, 0), (w / tile, 0), (w / tile, h / tile), (0, h / tile)])
            self.m.quad(q[0], pts, n, q[1])

    def sign(self, mat, a, y, w, h, t=.18, edge="m_steel_dark"):
        self.box(edge, a - w / 2, y, a + w / 2, y + h, 0, t, front=mat)

    def window(self, mat, a, y, w, h, sill="m_white", lintel=None):
        self.pic(mat, a, y, w, h, .04)
        self.box(sill, a - w / 2 - .12, y - .14, a + w / 2 + .12, y, 0, .2)
        if lintel:
            self.box(lintel, a - w / 2 - .1, y + h, a + w / 2 + .1, y + h + .22, 0, .12)

    def awning(self, mat, a, y, w, out=1.4, drop=.7):
        P = self.p
        x0, x1 = a - w / 2, a + w / 2
        k = w / 2.0
        nrm = tuple(self.n[i] * drop + UP[i] * out for i in range(3))
        self.m.quad(mat, [P(x0, y - drop, out), P(x1, y - drop, out), P(x1, y, .02), P(x0, y, .02)], nrm, [(0, 0), (k, 0), (k, 1), (0, 1)])
        self.m.quad(mat, [P(x0, y - drop - .28, out), P(x1, y - drop - .28, out), P(x1, y - drop, out), P(x0, y - drop, out)], self.n, [(0, 0), (k, 0), (k, .2), (0, .2)])
        self.m.quad("m_midgrey", [P(x0, y - drop, out - .02), P(x1, y - drop, out - .02), P(x1, y - .02, 0), P(x0, y - .02, 0)], tuple(-c for c in nrm))
        for s, xx in ((-1, x0), (1, x1)):
            self.m.tri("m_offwhite", [P(xx, y, .02), P(xx, y - drop, out), P(xx, y - drop, .02)], tuple(c * s for c in self.u))


def shell(m, w, d, h, wall, tile=2.0, roof="m_roof_flat", trim="m_white", parapet=.7, sides=None, back=None):
    """Plain box building with a parapet round a flat roof. Returns its front, left, right and back walls (as seen from the street)."""
    sides, back = sides or wall, back or sides or wall
    W = [Wall(m, (0, 0, 0), (0, 0, 1)), Wall(m, (w / 2, 0, -d / 2), (1, 0, 0)), Wall(m, (-w / 2, 0, -d / 2), (-1, 0, 0)), Wall(m, (0, 0, -d), (0, 0, -1))]
    for q, mat, L in zip(W, (wall, sides, sides, back), (w, d, d, w)):
        H = h + parapet
        m.quad(mat, [q.p(-L / 2, 0), q.p(L / 2, 0), q.p(L / 2, H), q.p(-L / 2, H)], q.n, [(0, 0), (L / tile, 0), (L / tile, H / tile), (0, H / tile)])
    m.quad(roof, [(-w / 2, h, 0), (w / 2, h, 0), (w / 2, h, -d), (-w / 2, h, -d)], UP, [(0, 0), (w / 4, 0), (w / 4, d / 4), (0, d / 4)])
    t, y = .3, h + parapet
    for x0, z0, x1, z1 in ((-w / 2 - .1, -t, w / 2 + .1, .1), (-w / 2 - .1, -d - .1, w / 2 + .1, -d + t), (-w / 2 - .1, -d + t, -w / 2 + t, -t), (w / 2 - t, -d + t, w / 2 + .1, -t)):
        m.box(x0, y, z0, x1, y + .18, z1, trim, tile=2)
    for q, L in zip(W, (w, d, d, w)):          # inside of the parapet
        m.quad(wall, [q.p(-L / 2, h, -t), q.p(L / 2, h, -t), q.p(L / 2, y, -t), q.p(-L / 2, y, -t)], tuple(-c for c in q.n), [(0, 0), (L / tile, 0), (L / tile, .3), (0, .3)])
    return W


def ac_unit(m, x, y, z, s=1.0):
    m.box(x - 1.1 * s, y, z - .8 * s, x + 1.1 * s, y + 1.2 * s, z + .8 * s, "m_galv", faces={"-y": None})
    m.cylinder(x, z, .55 * s, y + 1.2 * s, y + 1.32 * s, "m_steel_dark", n=10)
    m.box(x - 1.13 * s, y + .25 * s, z - .5 * s, x - 1.1 * s, y + .95 * s, z + .5 * s, "m_steel_dark")
    m.box(x - .8 * s, y + .3 * s, z + .8 * s, x + .8 * s, y + .9 * s, z + .83 * s, "m_steel_dark")


def gable(m, x0, x1, z0, z1, y, rise, mat, wall, over=.45, along="x", tile=2.0, wt=2.0):
    """Pitched roof. The ridge runs along x or z. Gable ends get the wall material."""
    if along == "z":
        t = Model("t")
        gable(t, z0, z1, -x1, -x0, y, rise, mat, wall, over, "x", tile, wt)
        m.add(t, rot=-90)
        return
    zc, half = (z0 + z1) / 2, (z1 - z0) / 2
    X0, X1 = x0 - over, x1 + over
    sl = math.hypot(half + over, rise * (half + over) / half)
    drop = rise * over / half
    for s in (1, -1):
        e = zc + s * (half + over)
        n = (0, half, s * rise)
        m.quad(mat, [(X0, y - drop, e), (X1, y - drop, e), (X1, y + rise, zc), (X0, y + rise, zc)], n,
               [(0, 0), ((X1 - X0) / tile, 0), ((X1 - X0) / tile, sl / tile), (0, sl / tile)])
        k = .16
        m.quad("m_white", [(X0, y - drop - k, e), (X1, y - drop - k, e), (X1, y - drop, e), (X0, y - drop, e)], (0, 0, s))
        m.quad("m_offwhite", [(X0, y - drop - k, e), (X1, y - drop - k, e), (X1, y + rise - k, zc), (X0, y + rise - k, zc)], tuple(-c for c in n))
        for sx, X in ((-1, X0), (1, X1)):
            m.quad("m_white", [(X, y - drop - k, e), (X, y + rise - k, zc), (X, y + rise, zc), (X, y - drop, e)], (sx, 0, 0))
    for sx, X in ((-1, x0), (1, x1)):
        m.tri(wall, [(X, y, z0), (X, y, z1), (X, y + rise, zc)], (sx, 0, 0), [(z0 / wt, y / wt), (z1 / wt, y / wt), (zc / wt, (y + rise) / wt)])
