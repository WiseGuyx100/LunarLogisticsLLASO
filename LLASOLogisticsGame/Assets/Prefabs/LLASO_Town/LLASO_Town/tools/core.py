"""Shared mesh / texture helpers for the LLASO town generator (same family as the other LLASO packs).

AXES: models are designed in Unity space (left-handed, Y up), front = +Z. Unity's OBJ importer negates X,
so the writer pre-negates X and meshes arrive exactly as designed.
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ASSET_ROOT = os.path.normpath(os.path.join(HERE, ".."))
TEX_DIR = os.path.join(ASSET_ROOT, "Textures")
MODEL_DIR = os.path.join(ASSET_ROOT, "Models")
SCRIPT_DIR = os.path.join(ASSET_ROOT, "Scripts")
MTL_NAME = "Town.mtl"

# ---- Pixel Packers palette ----
PURPLE = (0x8D, 0x3A, 0xDB)
BLUE = (0x1B, 0x51, 0xDF)
CYAN = (0x2B, 0xB9, 0xDE)
GREEN = (0x0A, 0xD6, 0x00)
BLACK = (0, 0, 0)
WHITE = (240, 243, 255)
NAVY = (10, 13, 32)
STEEL = (42, 48, 76)
LIGHTSTEEL = (190, 198, 220)
RED = (230, 60, 70)
AMBER = (255, 190, 40)
YELLOW = (250, 205, 30)
ORANGE = (255, 130, 30)
WOOD = (176, 126, 70)

FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
FONT_SANS = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
MATERIALS = {}
PALETTE = {}          # plain colours: they all share one small picture, so a whole street is one material
PAL_N = 16


def font(size, sans=False):
    try:
        return ImageFont.truetype(FONT_SANS if sans else FONT_BOLD, size)
    except OSError:
        return ImageFont.load_default()


def ctext(d, box, text, size, fill, shadow=True, sans=False):
    """Centred text inside box (x0, y0, x1, y1); shrinks to fit."""
    while True:
        f = font(size, sans)
        l, t, r, b = d.multiline_textbbox((0, 0), text, font=f, align="center")
        if (r - l) <= (box[2] - box[0]) - 4 and (b - t) <= (box[3] - box[1]) - 2 or size <= 6:
            break
        size -= 1
    x = (box[0] + box[2] - (r - l)) / 2 - l
    y = (box[1] + box[3] - (b - t)) / 2 - t
    if shadow and sum(fill) > 300:
        d.multiline_text((x + 1, y + 1), text, font=f, fill=BLACK, align="center")
    d.multiline_text((x, y), text, font=f, fill=fill, align="center")


def save(img, name, scale=2):
    if scale != 1:
        img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(os.path.join(TEX_DIR, "tex_" + name + ".png"))
    MATERIALS["m_" + name] = "tex_" + name


def solid(name, col, size=8):
    PALETTE["m_" + name] = (len(PALETTE), tuple(int(c) for c in col))


def save_palette():
    img = Image.new("RGB", (PAL_N * 8, PAL_N * 8), (128, 128, 128))
    d = ImageDraw.Draw(img)
    for i, c in PALETTE.values():
        x, y = i % PAL_N * 8, i // PAL_N * 8
        d.rectangle([x, y, x + 7, y + 7], fill=c)
    save(img, "palette", 4)


def pal_uv(i):
    return ((i % PAL_N + 0.5) / PAL_N, 1 - (i // PAL_N + 0.5) / PAL_N)


def hatch(w, h, a, b, step=8):
    img = Image.new("RGB", (w, h), a)
    d = ImageDraw.Draw(img)
    for k in range(-h, w + h, step * 2):
        d.polygon([(k, 0), (k + step, 0), (k + step - h, h), (k - h, h)], fill=b)
    return img


def noise(img, rnd, cols, n):
    d = ImageDraw.Draw(img)
    for _ in range(n):
        d.point((rnd.randrange(img.width), rnd.randrange(img.height)), fill=rnd.choice(cols))


def sign_tex(name, lines, bg, fg, w=128, h=64, border=None, sub=None):
    img = Image.new("RGB", (w, h), bg)
    d = ImageDraw.Draw(img)
    if border:
        d.rectangle([1, 1, w - 2, h - 2], outline=border, width=3)
    if sub:
        d.rectangle([4, h - 16, w - 5, h - 6], fill=sub[1])
        ctext(d, (4, h - 17, w - 4, h - 5), sub[0], 9, sub[2], shadow=False)
        ctext(d, (6, 4, w - 6, h - 18), lines, 30, fg, shadow=False)
    else:
        ctext(d, (6, 4, w - 6, h - 4), lines, 30, fg, shadow=False)
    save(img, name, 4)


def planar_uv(p, n, tile):
    if abs(n[0]) > 0.5:
        return (p[2] / tile, p[1] / tile)
    if abs(n[1]) > 0.5:
        return (p[0] / tile, p[2] / tile)
    return (p[0] / tile, p[1] / tile)



class SmoothPoint(tuple):
    """A corner with its own normal, for round shapes that should shade softly."""
    n = None


def smooth_point(p, n):
    q = SmoothPoint(p)
    q.n = n
    return q


class Model:
    """Quads/triangles grouped by material, designed in Unity space."""

    def __init__(self, name):
        self.name = name
        self.groups = {}
        self._order = []
        self.lo = [math.inf] * 3
        self.hi = [-math.inf] * 3

    def _grow(self, pts):
        for p in pts:
            for i in range(3):
                self.lo[i] = min(self.lo[i], p[i])
                self.hi[i] = max(self.hi[i], p[i])

    def quad(self, mat, pts, normal, uvs=None):
        uvs = uvs or [(0, 0), (1, 0), (1, 1), (0, 1)]
        a, b, c = pts[0], pts[1], pts[2]
        ab = [b[i] - a[i] for i in range(3)]
        ac = [c[i] - a[i] for i in range(3)]
        cr = [ab[1] * ac[2] - ab[2] * ac[1], ab[2] * ac[0] - ab[0] * ac[2], ab[0] * ac[1] - ab[1] * ac[0]]
        if sum(cr[i] * normal[i] for i in range(3)) < 0:
            pts, uvs = list(pts)[::-1], list(uvs)[::-1]
        self._grow(pts)
        it = ("quad", list(pts), list(uvs), normal)
        self.groups.setdefault(mat, []).append(it)
        self._order.append(it)

    def tri(self, mat, pts, normal, uvs=None):
        uvs = uvs or [(0.5, 0.5)] * 3
        a, b, c = pts
        ab = [b[i] - a[i] for i in range(3)]
        ac = [c[i] - a[i] for i in range(3)]
        cr = [ab[1] * ac[2] - ab[2] * ac[1], ab[2] * ac[0] - ab[0] * ac[2], ab[0] * ac[1] - ab[1] * ac[0]]
        if sum(cr[i] * normal[i] for i in range(3)) < 0:
            pts, uvs = list(pts)[::-1], list(uvs)[::-1]
        self._grow(pts)
        self.groups.setdefault(mat, []).append(("tri", list(pts), list(uvs), normal))

    def box(self, x0, y0, z0, x1, y1, z1, mat, faces=None, stretch=False, tile=1.0):
        faces = faces or {}
        spec = {
            "+x": ([(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)], (1, 0, 0)),
            "-x": ([(x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (x0, y0, z0)], (-1, 0, 0)),
            "+y": ([(x0, y1, z0), (x0, y1, z1), (x1, y1, z1), (x1, y1, z0)], (0, 1, 0)),
            "-y": ([(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], (0, -1, 0)),
            "+z": ([(x1, y0, z1), (x0, y0, z1), (x0, y1, z1), (x1, y1, z1)], (0, 0, 1)),
            "-z": ([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0)], (0, 0, -1)),
        }
        for face, (pts, n) in spec.items():
            m = faces.get(face, mat)
            if m is None:
                continue
            uvs = [(0, 0), (1, 0), (1, 1), (0, 1)] if stretch else [planar_uv(p, n, tile) for p in pts]
            self.quad(m, pts, n, uvs)

    def picture(self, mat, w, h, cx=0.0, cy=0.0, z=0.0, flip_u=False):
        """Flat picture facing +Z, centred at (cx, cy, z). Reads correctly from the front."""
        pts = [(cx + w / 2, cy - h / 2, z), (cx - w / 2, cy - h / 2, z),
               (cx - w / 2, cy + h / 2, z), (cx + w / 2, cy + h / 2, z)]
        self.quad(mat, pts, (0, 0, 1), [(0, 0), (1, 0), (1, 1), (0, 1)])

    def picture_up(self, mat, w, d, cx=0.0, y=0.0, cz=0.0):
        """Flat picture facing +Y (a table top). Top of the image points to -Z (away from a viewer at +Z)."""
        pts = [(cx - w / 2, y, cz + d / 2), (cx + w / 2, y, cz + d / 2),
               (cx + w / 2, y, cz - d / 2), (cx - w / 2, y, cz - d / 2)]
        # viewer at +Z looking down/forward: their right is -X in Unity, so u runs +X -> -X
        self.quad(mat, pts, (0, 1, 0), [(1, 0), (0, 0), (0, 1), (1, 1)])

    def cylinder(self, cx, cz, r, y0, y1, mat, n=14, cap=None, r_top=None, caps=True):
        r_top = r if r_top is None else r_top
        ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            nx, nz = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
            ln = math.hypot(nx, nz)
            self.quad(mat, [(cx + a[0] * r, y0, cz + a[1] * r), (cx + b[0] * r, y0, cz + b[1] * r),
                            (cx + b[0] * r_top, y1, cz + b[1] * r_top), (cx + a[0] * r_top, y1, cz + a[1] * r_top)],
                      (nx / ln, (r - r_top) / max(1e-6, y1 - y0) * 0.5, nz / ln),
                      [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])
        if not caps:
            return
        capm = cap or mat
        if r_top > 1e-4:
            for i in range(1, n - 1):
                self.tri(capm, [(cx + ring[0][0] * r_top, y1, cz + ring[0][1] * r_top),
                                (cx + ring[i][0] * r_top, y1, cz + ring[i][1] * r_top),
                                (cx + ring[i + 1][0] * r_top, y1, cz + ring[i + 1][1] * r_top)], (0, 1, 0),
                         [(0.5 + ring[0][0] / 2, 0.5 + ring[0][1] / 2), (0.5 + ring[i][0] / 2, 0.5 + ring[i][1] / 2),
                          (0.5 + ring[i + 1][0] / 2, 0.5 + ring[i + 1][1] / 2)])
        for i in range(1, n - 1):
            self.tri(mat, [(cx + ring[0][0] * r, y0, cz + ring[0][1] * r), (cx + ring[i][0] * r, y0, cz + ring[i][1] * r),
                           (cx + ring[i + 1][0] * r, y0, cz + ring[i + 1][1] * r)], (0, -1, 0))

    def cone_x(self, cx, cy, cz, r, length, mat, n=8, direction=1):
        """Cone lying along X (tip at cx + direction*length). Used for the plush's drill twintails."""
        ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
        tip = (cx + direction * length, cy, cz)
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            pa = (cx, cy + a[0] * r, cz + a[1] * r)
            pb = (cx, cy + b[0] * r, cz + b[1] * r)
            nm = (direction * 0.4, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
            self.tri(mat, [pa, pb, tip], nm)
            self.tri(mat, [(cx, cy, cz), pb, pa], (-direction, 0, 0))

    def cone_y(self, cx, cy, cz, r, length, mat, n=8):
        """Cone pointing down (-Y) from (cx, cy, cz)."""
        ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
        tip = (cx, cy - length, cz)
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            pa = (cx + a[0] * r, cy, cz + a[1] * r)
            pb = (cx + b[0] * r, cy, cz + b[1] * r)
            self.tri(mat, [pa, pb, tip], ((a[0] + b[0]) / 2, -0.4, (a[1] + b[1]) / 2))
            self.tri(mat, [(cx, cy, cz), pb, pa], (0, 1, 0))

    def torus(self, cx, cy, cz, R, r, mat_top, mat_bottom, seg=12, side=6):
        for i in range(seg):
            for j in range(side):
                quad, nrm = [], [0, 0, 0]
                for di, dj in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    th = 2 * math.pi * (i + di) / seg
                    ph = 2 * math.pi * (j + dj) / side
                    nx, ny, nz = math.cos(th) * math.cos(ph), math.sin(ph), math.sin(th) * math.cos(ph)
                    quad.append((cx + (R + r * math.cos(ph)) * math.cos(th), cy + r * math.sin(ph),
                                 cz + (R + r * math.cos(ph)) * math.sin(th)))
                    nrm = [nrm[0] + nx, nrm[1] + ny, nrm[2] + nz]
                top = math.sin(2 * math.pi * (j + 0.5) / side) > -0.1
                self.quad(mat_top if top else mat_bottom, quad, tuple(nrm),
                          [(i / seg, j / side), ((i + 1) / seg, j / side), ((i + 1) / seg, (j + 1) / side),
                           (i / seg, (j + 1) / side)])

    def separate_coplanar(self, step=0.012, tries=6):
        """Pushes later faces off earlier ones they would flicker with (same plane, same facing, overlapping)."""
        faces, where = [], {}
        for items in self.groups.values():
            for idx, it in enumerate(items):
                where[id(it)] = (items, idx)
        for it in self._order:
            kind, pts, uvs, n = it
            ax = [i for i in range(3) if abs(n[i]) > 0.999]
            if not ax or id(it) not in where:
                continue
            a = ax[0]
            c = sum(p[a] for p in pts) / 4.0
            if max(abs(p[a] - c) for p in pts) > 1e-5:
                continue
            o = [i for i in range(3) if i != a]
            r = (min(p[o[0]] for p in pts), min(p[o[1]] for p in pts), max(p[o[0]] for p in pts), max(p[o[1]] for p in pts))
            faces.append((it, a, 1 if n[a] > 0 else -1, c, r))
        placed = {}
        for it, a, sg, c, r in faces:
            shift = 0.0
            for _ in range(tries):
                clash = False
                b = int(math.floor((c + shift) / step))
                for k in (b - 1, b, b + 1):
                    for c2, r2 in placed.get((a, sg, k), ()):
                        if abs(c2 - (c + shift)) < step * 0.9 and min(r[2], r2[2]) - max(r[0], r2[0]) > 0.004 and min(r[3], r2[3]) - max(r[1], r2[1]) > 0.004:
                            clash = True
                            break
                    if clash:
                        break
                if not clash:
                    break
                shift += sg * step
            if shift:
                items, idx = where[id(it)]
                kind, pts, uvs, n = items[idx]
                items[idx] = (kind, [tuple(p[k] + (shift if k == a else 0.0) for k in range(3)) for p in pts], uvs, n)
            placed.setdefault((a, sg, int(math.floor((c + shift) / step))), []).append((c + shift, r))

    def add(self, other, x=0.0, y=0.0, z=0.0, rot=0.0, s=1.0):
        """Merges a copy of another model, turned by a Unity yaw and moved."""
        c, k = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        mv = lambda p: (x + (p[0] * c + p[2] * k) * s, y + p[1] * s, z + (-p[0] * k + p[2] * c) * s)
        tn = lambda n: (n[0] * c + n[2] * k, n[1], -n[0] * k + n[2] * c)
        for mat, items in other.groups.items():
            out = self.groups.setdefault(mat, [])
            for kind, pts, uvs, n in items:
                q = []
                for p in pts:
                    w = mv(p)
                    q.append(smooth_point(w, tn(p.n)) if getattr(p, "n", None) else w)
                self._grow(q)
                out.append((kind, q, uvs, tn(n)))

    def tris(self):
        return sum(len(p) - 2 for items in self.groups.values() for _, p, _, _ in items)

    def write(self, path, separate=True):
        """OBJ with X negated: Unity's import negates X back (and reverses winding)."""
        if separate:
            self.separate_coplanar()
        V, VT, VN, F = [], [], [], []
        vi, ti, ni = {}, {}, {}

        def idx(table, out, key, text):
            if key not in table:
                table[key] = len(table) + 1
                out.append(text)
            return table[key]
        merged = {}
        for mat, items in self.groups.items():
            if mat in PALETTE:
                merged.setdefault("m_palette", []).append((pal_uv(PALETTE[mat][0]), items))
            else:
                assert mat in MATERIALS, (self.name, mat)
                merged.setdefault(mat, []).append((None, items))
        for mat, sets in merged.items():
            F.append("usemtl " + mat)
            for flat, items in sets:
                for kind, pts, uvs, n in items:
                    row = []
                    ln = math.sqrt(sum(c * c for c in n)) or 1.0
                    for p, uv in zip(pts, uvs):
                        q = getattr(p, "n", None) or tuple(c / ln for c in n)
                        uv = flat or uv
                        a = "%.3f %.3f %.3f" % (-p[0], p[1], p[2])
                        b = "%.4f %.4f" % tuple(uv)
                        c = "%.3f %.3f %.3f" % (-q[0], q[1], q[2])
                        row.append("%d/%d/%d" % (idx(vi, V, a, "v " + a), idx(ti, VT, b, "vt " + b), idx(ni, VN, c, "vn " + c)))
                    for t in range(1, len(row) - 1):
                        F.append("f %s %s %s" % (row[t + 1], row[t], row[0]))
        header = ["# LLASO town asset: " + self.name, "mtllib " + MTL_NAME, "o " + self.name]
        with open(path, "w") as fh:
            fh.write("\n".join(header + V + VT + VN + F) + "\n")


# ------------------------------------------------------------------ geometry helpers

def _sub(a, b):
    return [a[i] - b[i] for i in range(3)]


def _cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def _norm(a):
    ln = math.sqrt(sum(v * v for v in a)) or 1.0
    return [v / ln for v in a]


def pipe(m, a, b, r, mat, n=10, caps=True, cap_mat=None):
    """Cylinder from point a to point b (Unity space)."""
    ax = _norm(_sub(b, a))
    ref = [0, 1, 0] if abs(ax[1]) < 0.9 else [1, 0, 0]
    u = _norm(_cross(ax, ref))
    v = _cross(ax, u)
    ring = []
    for i in range(n):
        t = 2 * math.pi * i / n
        ring.append([math.cos(t) * u[k] + math.sin(t) * v[k] for k in range(3)])
    for i in range(n):
        p, q = ring[i], ring[(i + 1) % n]
        nm = _norm([p[k] + q[k] for k in range(3)])
        m.quad(mat, [tuple(a[k] + p[k] * r for k in range(3)), tuple(a[k] + q[k] * r for k in range(3)),
                     tuple(b[k] + q[k] * r for k in range(3)), tuple(b[k] + p[k] * r for k in range(3))],
               tuple(nm), [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])
    if caps:
        cm = cap_mat or mat
        for end, sgn in ((a, -1), (b, 1)):
            for i in range(1, n - 1):
                m.tri(cm, [tuple(end[k] + ring[0][k] * r for k in range(3)),
                           tuple(end[k] + ring[i][k] * r for k in range(3)),
                           tuple(end[k] + ring[i + 1][k] * r for k in range(3))], tuple(sgn * ax[k] for k in range(3)))


def bar(m, a, b, t, mat):
    """Square bar of thickness t from a to b (axis-aligned only)."""
    lo = [min(a[i], b[i]) - t / 2 for i in range(3)]
    hi = [max(a[i], b[i]) + t / 2 for i in range(3)]
    m.box(lo[0], lo[1], lo[2], hi[0], hi[1], hi[2], mat)


def strut(m, a, b, t, mat):
    """Thin square-ish bar between two arbitrary points (4-sided pipe)."""
    pipe(m, a, b, t * 0.6, mat, n=4)


def railing_line(m, a, b, mat="m_yellow", h=1.1, post=1.5, mid=True):
    """Guard rail on the floor line from a to b (y is the walking surface)."""
    L = math.dist((a[0], a[2]), (b[0], b[2]))
    n = max(1, int(round(L / post)))
    for i in range(n + 1):
        t = i / n
        p = [a[k] + (b[k] - a[k]) * t for k in range(3)]
        pipe(m, p, (p[0], p[1] + h, p[2]), 0.025, mat, n=6)
    pipe(m, (a[0], a[1] + h, a[2]), (b[0], b[1] + h, b[2]), 0.03, mat, n=6)
    if mid:
        pipe(m, (a[0], a[1] + h * 0.5, a[2]), (b[0], b[1] + h * 0.5, b[2]), 0.02, mat, n=6)


def disc(m, cx, cz, r, y0, y1, side_mat, top_mat, n=24):
    """Flat disc with a picture on top (top of image toward -Z, as seen from +Z)."""
    m.cylinder(cx, cz, r, y0, y1, side_mat, n=n, cap=top_mat)




# ------------------------------------------------------------------ helpers for this pack

def fbox(m, X0, y0, Z0, X1, y1, Z1, mat, **kw):
    """Box given in OBJ file coordinates (X is negated into Unity space)."""
    m.box(-max(X0, X1), y0, min(Z0, Z1), -min(X0, X1), y1, max(Z0, Z1), mat, **kw)


def double_quad(m, mat, pts, n, uvs):
    m.quad(mat, pts, n, uvs)
    m.quad(mat, list(pts)[::-1], tuple(-v for v in n), list(uvs)[::-1])


def panel_model(name, w, h, mat, depth=0.05, frame=0.04, frame_mat="m_steel_dark", y0=0.0):
    """Wall-mounted picture panel. Origin: bottom centre of the back, front = +Z."""
    m = Model(name)
    m.box(-w / 2 - frame, y0 - frame, 0, w / 2 + frame, y0 + h + frame, depth, frame_mat)
    m.picture(mat, w, h, 0, y0 + h / 2, depth + 0.003)
    return m
