import numpy as np
from scipy.spatial import ConvexHull

# ---------- transforms ----------
def T(x=0, y=0, z=0):
    m = np.eye(4); m[:3, 3] = (x, y, z); return m

def Rx(a):
    c, s = np.cos(a), np.sin(a); m = np.eye(4); m[1, 1] = c; m[1, 2] = -s; m[2, 1] = s; m[2, 2] = c; return m

def Ry(a):
    c, s = np.cos(a), np.sin(a); m = np.eye(4); m[0, 0] = c; m[0, 2] = s; m[2, 0] = -s; m[2, 2] = c; return m

def Rz(a):
    c, s = np.cos(a), np.sin(a); m = np.eye(4); m[0, 0] = c; m[0, 1] = -s; m[1, 0] = s; m[1, 1] = c; return m

def frame(p0, dirv, upv):
    d = np.asarray(dirv, float); d /= np.linalg.norm(d)
    u = np.asarray(upv, float); u = u - d * np.dot(u, d); u /= np.linalg.norm(u)
    s = np.cross(d, u)
    m = np.eye(4); m[:3, 0] = d; m[:3, 1] = u; m[:3, 2] = s; m[:3, 3] = p0
    return m

def rot_from_to(a, b):
    a = np.asarray(a, float); a /= np.linalg.norm(a); b = np.asarray(b, float); b /= np.linalg.norm(b)
    v = np.cross(a, b); c = np.dot(a, b)
    m = np.eye(4)
    if np.linalg.norm(v) < 1e-9:
        if c < 0:
            m[:3, :3] = np.diag([1, -1, -1])
        return m
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    m[:3, :3] = np.eye(3) + vx + vx @ vx * (1 / (1 + c))
    return m

# ---------- mesh: dict(P,N,UV,F,raw) ----------
def _mesh(P, N, UV, F, raw=False):
    return dict(P=np.asarray(P, float), N=np.asarray(N, float), UV=np.asarray(UV, float),
                F=np.asarray(F, int), raw=raw)

def apply(mesh, M):
    R = M[:3, :3]
    m = dict(mesh)
    m['P'] = mesh['P'] @ R.T + M[:3, 3]
    m['N'] = mesh['N'] @ R.T
    l = np.linalg.norm(m['N'], axis=1, keepdims=True); l[l == 0] = 1
    m['N'] = m['N'] / l
    return m

def _box_uv(P, n):
    ax = np.abs(n).argmax(1)
    uv = np.zeros((len(P), 2))
    for a, (i, j) in enumerate(((1, 2), (0, 2), (0, 1))):
        k = ax == a
        uv[k, 0] = P[k, i]; uv[k, 1] = P[k, j]
    return uv

class Builder:
    """Collects polygons (flat) into an indexed mesh."""
    def __init__(self):
        self.P = []; self.N = []; self.F = []; self.n = 0
    def poly(self, pts, normal=None):
        pts = np.asarray(pts, float)
        if normal is None:
            normal = np.cross(pts[1] - pts[0], pts[2] - pts[0])
            l = np.linalg.norm(normal)
            if l < 1e-12: return
            normal = normal / l
        for p in pts:
            self.P.append(p); self.N.append(normal)
        for i in range(1, len(pts) - 1):
            self.F.append((self.n, self.n + i, self.n + i + 1))
        self.n += len(pts)
    def mesh(self):
        P = np.array(self.P); N = np.array(self.N)
        return _mesh(P, N, _box_uv(P, N), self.F)

def convex_ccw(pts):
    pts = np.asarray(pts, float)
    h = ConvexHull(pts)
    return pts[h.vertices]          # scipy returns CCW for 2D

def offset_poly(poly, c):
    n = len(poly); out = []
    nrm = []
    for i in range(n):
        e = poly[(i + 1) % n] - poly[i]; e = e / np.linalg.norm(e)
        nrm.append(np.array([-e[1], e[0]]))   # inward for CCW
    for i in range(n):
        n0, n1 = nrm[i - 1], nrm[i]
        out.append(poly[i] + (n0 + n1) * c / (1 + np.dot(n0, n1)))
    return np.array(out)

def orient_out(m, center):
    d = ((m['P'] - np.asarray(center)) * m['N']).sum(1)
    N = m['N'].copy(); N[d < 0] *= -1
    m = dict(m); m['N'] = N
    return m

def bevel_extrude(poly, depth, c):
    """Convex CCW polygon in XY, extruded along Z, centered, chamfer c on both caps."""
    poly = np.asarray(poly, float)
    b = Builder(); z1 = depth / 2; n = len(poly)
    if c <= 1e-6:
        b.poly([(*p, z1) for p in poly], (0, 0, 1))
        b.poly([(*p, -z1) for p in poly[::-1]], (0, 0, -1))
        for i in range(n):
            a, d = poly[i], poly[(i + 1) % n]
            b.poly([(*a, -z1), (*d, -z1), (*d, z1), (*a, z1)])
        return fix_winding(orient_out(b.mesh(), (*poly.mean(0), 0)))
    pin = offset_poly(poly, c); zc = z1 - c
    b.poly([(*p, z1) for p in pin], (0, 0, 1))
    b.poly([(*p, -z1) for p in pin[::-1]], (0, 0, -1))
    for i in range(n):
        j = (i + 1) % n
        b.poly([(*pin[i], z1), (*poly[i], zc), (*poly[j], zc), (*pin[j], z1)][::-1][::-1])
        b.poly([(*poly[i], -zc), (*pin[i], -z1), (*pin[j], -z1), (*poly[j], -zc)])
        b.poly([(*poly[i], -zc), (*poly[j], -zc), (*poly[j], zc), (*poly[i], zc)])
    return fix_winding(orient_out(b.mesh(), (*poly.mean(0), 0)))

def fix_winding(m):
    """Make triangle winding agree with stored normals."""
    P, F, N = m['P'], m['F'].copy(), m['N']
    a, b, c = P[F[:, 0]], P[F[:, 1]], P[F[:, 2]]
    fn = np.cross(b - a, c - a)
    bad = (fn * N[F[:, 0]]).sum(1) < 0
    F[bad] = F[bad][:, ::-1]
    m = dict(m); m['F'] = F
    return m

def box(sx, sy, sz, c=0.02):
    c = min(c, 0.45 * min(sx, sy, sz))
    hx, hy = sx / 2, sy / 2
    if c > 1e-6:
        poly = np.array([(hx - c, -hy), (hx, -hy + c), (hx, hy - c), (hx - c, hy),
                         (-hx + c, hy), (-hx, hy - c), (-hx, -hy + c), (-hx + c, -hy)])
    else:
        poly = np.array([(hx, -hy), (hx, hy), (-hx, hy), (-hx, -hy)])
    return bevel_extrude(poly, sz, c)

def prism(poly2d, depth, c=0.03):
    poly = convex_ccw(poly2d)
    return bevel_extrude(poly, depth, min(c, 0.45 * depth))

def cylinder(r0, r1, h, seg=24, caps=True, raw=False, y0=0.0):
    """Along +Y from y0 to y0+h. Smooth sides."""
    P = []; N = []; UV = []; F = []
    ravg = (r0 + r1) / 2
    slope = (r0 - r1) / h if h > 0 else 0
    for i in range(seg + 1):
        a = 2 * np.pi * i / seg; ca, sa = np.cos(a), np.sin(a)
        n = np.array([ca, slope, sa]); n /= np.linalg.norm(n)
        for (r, y, v) in ((r0, y0, 0.0), (r1, y0 + h, h)):
            P.append((r * ca, y, r * sa)); N.append(n)
            UV.append((i / seg, v / max(h, 1e-6)) if raw else (a * ravg, v))
    for i in range(seg):
        a, b, c, d = 2 * i, 2 * i + 1, 2 * i + 2, 2 * i + 3
        F += [(a, c, b), (b, c, d)]
    m = _mesh(P, N, UV, F, raw)
    if caps:
        for (r, y, ny) in ((r0, y0, -1), (r1, y0 + h, 1)):
            if r <= 1e-6: continue
            base = len(m['P']); cp = []; cn = []; cu = []
            cp.append((0, y, 0)); cn.append((0, ny, 0)); cu.append((0.5, 0.5) if raw else (0, 0))
            for i in range(seg):
                a = 2 * np.pi * i / seg
                cp.append((r * np.cos(a), y, r * np.sin(a))); cn.append((0, ny, 0))
                cu.append((0.5 + 0.5 * np.cos(a), 0.5 + 0.5 * np.sin(a)) if raw else (r * np.cos(a), r * np.sin(a)))
            ff = [(base, base + 1 + i, base + 1 + (i + 1) % seg) if ny > 0 else (base, base + 1 + (i + 1) % seg, base + 1 + i) for i in range(seg)]
            m = dict(P=np.vstack([m['P'], cp]), N=np.vstack([m['N'], cn]), UV=np.vstack([m['UV'], cu]),
                     F=np.vstack([m['F'], ff]), raw=raw)
    return fix_winding(m)

def torus(R, r, segR=40, segr=10, raw=False):
    P = []; N = []; UV = []; F = []
    for i in range(segR + 1):
        a = 2 * np.pi * i / segR
        for j in range(segr + 1):
            b = 2 * np.pi * j / segr
            cx, cy = np.cos(b), np.sin(b)
            P.append(((R + r * cx) * np.cos(a), r * cy, (R + r * cx) * np.sin(a)))
            N.append((cx * np.cos(a), cy, cx * np.sin(a)))
            UV.append((i / segR, j / segr) if raw else (a * R, b * r))
    for i in range(segR):
        for j in range(segr):
            a = i * (segr + 1) + j; b = a + 1; c = a + segr + 1; d = c + 1
            F += [(a, c, b), (b, c, d)]
    return fix_winding(_mesh(P, N, UV, F, raw))

def quad(w, h, uvrect):
    """Quad facing +Z, centered, u along +X, v along +Y. raw uv."""
    u0, v0, u1, v1 = uvrect
    P = [(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)]
    return _mesh(P, [(0, 0, 1)] * 4, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], [(0, 1, 2), (0, 2, 3)], True)

def tube(path, r, seg=8, closed_ends=False):
    path = np.asarray(path, float)
    # catmull-rom resample
    pts = [path[0]] + list(path) + [path[-1]]
    out = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for t in np.linspace(0, 1, 10, endpoint=False):
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(path[-1]); path = np.array(out)
    tg = np.gradient(path, axis=0); tg /= np.linalg.norm(tg, axis=1, keepdims=True) + 1e-12
    ref = np.array([0, 1, 0]) if abs(tg[0][1]) < 0.9 else np.array([1, 0, 0])
    nrm = np.cross(tg[0], ref); nrm /= np.linalg.norm(nrm)
    P = []; N = []; UV = []; F = []; L = 0
    for k, (p, t) in enumerate(zip(path, tg)):
        nrm = nrm - t * np.dot(nrm, t); nrm /= np.linalg.norm(nrm)
        bn = np.cross(t, nrm)
        if k: L += np.linalg.norm(p - path[k - 1])
        for j in range(seg + 1):
            a = 2 * np.pi * j / seg
            d = np.cos(a) * nrm + np.sin(a) * bn
            P.append(p + d * r); N.append(d); UV.append((L, a * r))
    for k in range(len(path) - 1):
        for j in range(seg):
            a = k * (seg + 1) + j; b = a + 1; c = a + seg + 1; d = c + 1
            F += [(a, c, b), (b, c, d)]
    return fix_winding(_mesh(P, N, UV, F))

def merge(meshes):
    P = []; N = []; UV = []; F = []; off = 0
    for m in meshes:
        P.append(m['P']); N.append(m['N']); UV.append(m['UV']); F.append(m['F'] + off); off += len(m['P'])
    return dict(P=np.vstack(P), N=np.vstack(N), UV=np.vstack(UV), F=np.vstack(F))

# ---------- scene: parts keyed by (joint, material) ----------
class Scene:
    def __init__(self, tiles):
        self.tiles = tiles; self.parts = {}
        self.joint = 'Root'; self.shift = np.zeros(3)
    def add(self, mesh, mat, M=None, joint=None):
        if M is not None: mesh = apply(mesh, M)
        uv = mesh['UV'].copy()
        if not mesh.get('raw'):
            uv = uv / self.tiles[mat]
        m = dict(P=mesh['P'], N=mesh['N'], UV=uv, F=mesh['F'])
        self.parts.setdefault((joint or self.joint, mat), []).append(m)
    def tris(self):
        return sum(len(m['F']) for v in self.parts.values() for m in v)

    # helpers
    def box(self, mat, size, pos, c=0.02, M=None):
        self.add(box(*size, c=c), mat, (M if M is not None else np.eye(4)) @ T(*pos))
    def cyl(self, mat, r, h, pos, axis='y', seg=20, r1=None, raw=False, M=None, caps=True):
        m = cylinder(r, r if r1 is None else r1, h, seg, caps, raw, y0=-h / 2)
        R = {'y': np.eye(4), 'x': Rz(-np.pi / 2), 'z': Rx(np.pi / 2)}[axis]
        self.add(m, mat, (M if M is not None else np.eye(4)) @ T(*pos) @ R)
    def strut(self, mat, p0, p1, r, seg=12, raw=False):
        p0 = np.asarray(p0, float); p1 = np.asarray(p1, float); d = p1 - p0; L = np.linalg.norm(d)
        m = cylinder(r, r, L, seg, True, raw)
        self.add(m, mat, T(*p0) @ rot_from_to([0, 1, 0], d))
    def obox(self, mat, p0, p1, w, d, c=0.02, up=(0, 0, 1)):
        """Box whose long axis runs p0->p1; cross-section w (in-plane), d (along `up`)."""
        p0 = np.asarray(p0, float); p1 = np.asarray(p1, float)
        dv = p1 - p0; L = np.linalg.norm(dv)
        M = frame((p0 + p1) / 2, dv, up)       # local X = dv, Y = up-perp, Z = side
        self.add(box(L, w, d, c=c), mat, M)
    def decal(self, uvrect, center, u, v, w, h, off=0.004):
        u = np.asarray(u, float); v = np.asarray(v, float)
        n = np.cross(u, v)
        M = np.eye(4); M[:3, 0] = u; M[:3, 1] = v; M[:3, 2] = n; M[:3, 3] = np.asarray(center) + n * off
        self.add(quad(w, h, uvrect), 'PP_Decal', M)
    def tube(self, mat, path, r, seg=8):
        self.add(tube(path, r, seg), mat)
    def vent(self, size, pos, n=5, M=None, axis_dir='y', mat='PP_Rubber'):
        """n slots stacked along local Y on a +Z facing surface at pos."""
        w, h = size
        for k in range(n):
            y = (k - (n - 1) / 2) * (h / n)
            self.add(box(w, h / n * 0.45, 0.02, c=0), mat, (M if M is not None else np.eye(4)) @ T(pos[0], pos[1] + y, pos[2]))
