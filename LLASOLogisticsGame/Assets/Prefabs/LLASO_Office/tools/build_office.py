#!/usr/bin/env python3
"""LLASO Executive Office: asset generator (Pixel Packers style).

Furnishes the level 2 office (LLASO_L2_ExecutiveOffices, the player spawn) of LLASO_MainFacility_v7.

Writes into the LLASO_Office folder (this file lives in LLASO_Office/tools):
  Textures/*.png, Models/*.obj + Office.mtl, Scripts/OfficeLayout.cs (generated placement table),
  layout_preview.png (top view).
Run: python3 tools/build_office.py [--facility path/to/LLASO_Facility.obj]
     (needs Pillow and matplotlib; --facility only to redraw the facility blueprint, otherwise
      tools/src/facility_plan.png is reused)

AXES: designed in Unity space (left-handed, Y up). Unity's OBJ importer negates X, so the writer
pre-negates X and fixes the winding; meshes arrive exactly as designed. Props face +Z.

ROOM FRAME (metres): origin = floor corner where the DOOR wall (corridor side, OBJ x = -24.85) meets the
SOUTH wall (OBJ z = 3.35). +X runs to the exterior (window) wall, +Z runs north to the break room wall.
The office is 11.20 m deep (X), 9.65 m wide (Z) and 4.65 m high.
"""
import json
import math
import os
import random
import sys

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Circle, Polygon, Rectangle, Wedge  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
ASSET_ROOT = os.path.normpath(os.path.join(HERE, ".."))
TEX_DIR = os.path.join(ASSET_ROOT, "Textures")
MODEL_DIR = os.path.join(ASSET_ROOT, "Models")
SCRIPT_DIR = os.path.join(ASSET_ROOT, "Scripts")
SRC_DIR = os.path.join(HERE, "src")
PREVIEW_PATH = os.path.join(ASSET_ROOT, "layout_preview.png")
MTL_NAME = "Office.mtl"

ROOM_W = 11.20     # door wall (x = 0) to exterior wall
ROOM_D = 9.65      # south wall (z = 0) to north wall (break room partition face, OBJ z 13.00)
ROOM_H = 4.65
WALL_T = 0.20      # door wall thickness
DOOR_LO, DOOR_HI, DOOR_H = 7.65, 9.45, 2.60
OBJ_DOOR_WALL_X, OBJ_FLOOR_Y, OBJ_SOUTH_Z = -24.85, 4.35, 3.35

# windows (room frame). Exterior wall W: along z. South wall S: along x. Sill/top above the floor.
WINDOWS = [
    dict(name="Blind_ExteriorSouth", wall="W", lo=1.25, hi=4.45, y0=0.60, y1=3.90, recess=0.15),
    dict(name="Blind_ExteriorNorth", wall="W", lo=6.05, hi=9.25, y0=0.60, y1=3.90, recess=0.15),
    dict(name="Blind_South", wall="S", lo=4.95, hi=8.35, y0=0.60, y1=3.90, recess=0.15),
]

# Things already in the team's scene (room frame), measured from GameTest.unity on 2026-12-21
EXISTING_MONITOR = (7.62, 0.70, 4.38)      # desk "Monitor" with ComputerScreen (E to use). Base at 0.70 m.
EXISTING_MONITOR_HALF = (0.17, 0.52)        # half extents x (depth), z (width)
WALL_COMPUTER = (0.0, 2.59, 4.41, 0.73, 1.80)   # wall "ComputerScreen" box on the door wall: x, z0, z1, y0, y1
SPAWN = (9.51, 7.57)                         # Player start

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
RED = (230, 50, 60)
AMBER = (255, 190, 40)
TEAL = (57, 197, 187)

FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
MATERIALS = {}


def font(size):
    try:
        return ImageFont.truetype(FONT_BOLD, size)
    except OSError:
        return ImageFont.load_default()


def text(d, xy, s, size, fill, shadow=True, anchor=None):
    x, y = xy
    if shadow and sum(fill) > 200:
        d.text((x + 1, y + 1), s, font=font(size), fill=BLACK, anchor=anchor)
    d.text((x, y), s, font=font(size), fill=fill, anchor=anchor)


def stars(d, w, h, n, rnd, area=None):
    x0, y0, x1, y1 = area or (0, 0, w, h)
    for _ in range(n):
        d.point((rnd.randrange(x0, x1), rnd.randrange(y0, y1)), fill=rnd.choice([WHITE, CYAN, PURPLE, (120, 130, 200)]))


def save(img, name, scale=2):
    """Save a texture (nearest-neighbour upscale keeps the pixel look) and register m_<name>."""
    if scale != 1:
        img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(os.path.join(TEX_DIR, "tex_" + name + ".png"))
    MATERIALS["m_" + name] = "tex_" + name


def solid(name, col, size=8):
    save(Image.new("RGB", (size, size), col), name, scale=1)


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


# ------------------------------------------------------------------ mesh

def planar_uv(p, n, tile):
    if abs(n[0]) > 0.5:
        return (p[2] / tile, p[1] / tile)
    if abs(n[1]) > 0.5:
        return (p[0] / tile, p[2] / tile)
    return (p[0] / tile, p[1] / tile)


class Model:
    """Quads/triangles grouped by material, designed in Unity space."""

    def __init__(self, name):
        self.name = name
        self.groups = {}
        self.lo = [math.inf] * 3
        self.hi = [-math.inf] * 3

    def _grow(self, pts):
        for p in pts:
            for i in range(3):
                self.lo[i] = min(self.lo[i], p[i])
                self.hi[i] = max(self.hi[i], p[i])

    def _add(self, kind, mat, pts, normal, uvs):
        a, b, c = pts[0], pts[1], pts[2]
        ab = [b[i] - a[i] for i in range(3)]
        ac = [c[i] - a[i] for i in range(3)]
        cr = [ab[1] * ac[2] - ab[2] * ac[1], ab[2] * ac[0] - ab[0] * ac[2], ab[0] * ac[1] - ab[1] * ac[0]]
        if sum(cr[i] * normal[i] for i in range(3)) < 0:
            pts, uvs = list(pts)[::-1], list(uvs)[::-1]
        self._grow(pts)
        self.groups.setdefault(mat, []).append((kind, list(pts), list(uvs), normal))

    def quad(self, mat, pts, normal, uvs=None):
        self._add("quad", mat, pts, normal, uvs or [(0, 0), (1, 0), (1, 1), (0, 1)])

    def tri(self, mat, pts, normal, uvs=None):
        self._add("tri", mat, pts, normal, uvs or [(0.5, 0.5)] * 3)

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

    def bar_xz(self, ax, az, bx, bz, half_w, y0, y1, mat, ends=True):
        """Box running from (ax, az) to (bx, bz) in plan, half_w wide, between y0 and y1 (chair spokes)."""
        dx, dz = bx - ax, bz - az
        ln = math.hypot(dx, dz)
        ux, uz = dx / ln, dz / ln
        px, pz = -uz * half_w, ux * half_w
        c = [(ax + px, az + pz), (bx + px, bz + pz), (bx - px, bz - pz), (ax - px, az - pz)]
        for i in range(4):
            (x0, z0), (x1, z1) = c[i], c[(i + 1) % 4]
            nx, nz = z1 - z0, -(x1 - x0)
            nl = math.hypot(nx, nz)
            if not ends and i in (1, 3):
                continue
            self.quad(mat, [(x0, y0, z0), (x1, y0, z1), (x1, y1, z1), (x0, y1, z0)], (nx / nl, 0, nz / nl))
        self.quad(mat, [(x, y1, z) for x, z in c], (0, 1, 0))
        self.quad(mat, [(x, y0, z) for x, z in c], (0, -1, 0))

    def picture(self, mat, w, h, cx=0.0, cy=0.0, z=0.0):
        """Flat picture facing +Z, centred at (cx, cy, z). Reads correctly from the front."""
        pts = [(cx + w / 2, cy - h / 2, z), (cx - w / 2, cy - h / 2, z),
               (cx - w / 2, cy + h / 2, z), (cx + w / 2, cy + h / 2, z)]
        self.quad(mat, pts, (0, 0, 1), [(0, 0), (1, 0), (1, 1), (0, 1)])

    def picture_back(self, mat, w, h, cx=0.0, cy=0.0, z=0.0):
        """Flat picture facing -Z. A viewer at -Z looking along +Z has +X on their right."""
        pts = [(cx - w / 2, cy - h / 2, z), (cx + w / 2, cy - h / 2, z),
               (cx + w / 2, cy + h / 2, z), (cx - w / 2, cy + h / 2, z)]
        self.quad(mat, pts, (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])

    def picture_up(self, mat, w, d, cx=0.0, y=0.0, cz=0.0):
        """Flat picture facing +Y. Its top points to -Z (away from a viewer standing at +Z)."""
        pts = [(cx - w / 2, y, cz + d / 2), (cx + w / 2, y, cz + d / 2),
               (cx + w / 2, y, cz - d / 2), (cx - w / 2, y, cz - d / 2)]
        self.quad(mat, pts, (0, 1, 0), [(1, 0), (0, 0), (0, 1), (1, 1)])

    def cylinder(self, cx, cz, r, y0, y1, mat, n=14, cap=None, r_top=None, bottom=True, u_wrap=1.0):
        r_top = r if r_top is None else r_top
        ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            nx, nz = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
            ln = math.hypot(nx, nz)
            self.quad(mat, [(cx + a[0] * r, y0, cz + a[1] * r), (cx + b[0] * r, y0, cz + b[1] * r),
                            (cx + b[0] * r_top, y1, cz + b[1] * r_top), (cx + a[0] * r_top, y1, cz + a[1] * r_top)],
                      (nx / ln, (r - r_top) / max(1e-6, y1 - y0) * 0.5, nz / ln),
                      [(u_wrap * i / n, 0), (u_wrap * (i + 1) / n, 0), (u_wrap * (i + 1) / n, 1), (u_wrap * i / n, 1)])
        capm = cap or mat
        if r_top > 1e-4 and capm != "none":
            for i in range(1, n - 1):
                self.tri(capm, [(cx + ring[0][0] * r_top, y1, cz + ring[0][1] * r_top),
                                (cx + ring[i][0] * r_top, y1, cz + ring[i][1] * r_top),
                                (cx + ring[i + 1][0] * r_top, y1, cz + ring[i + 1][1] * r_top)], (0, 1, 0),
                         [(0.5 - ring[0][0] / 2, 0.5 - ring[0][1] / 2), (0.5 - ring[i][0] / 2, 0.5 - ring[i][1] / 2),
                          (0.5 - ring[i + 1][0] / 2, 0.5 - ring[i + 1][1] / 2)])
        if bottom:
            for i in range(1, n - 1):
                self.tri(mat, [(cx + ring[0][0] * r, y0, cz + ring[0][1] * r), (cx + ring[i][0] * r, y0, cz + ring[i][1] * r),
                               (cx + ring[i + 1][0] * r, y0, cz + ring[i + 1][1] * r)], (0, -1, 0))

    def cylinder_z(self, cx, cy, r, z0, z1, mat, n=10, cap=None):
        """Cylinder lying along Z (rolled plans, ear cups)."""
        ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            self.quad(mat, [(cx + a[0] * r, cy + a[1] * r, z0), (cx + b[0] * r, cy + b[1] * r, z0),
                            (cx + b[0] * r, cy + b[1] * r, z1), (cx + a[0] * r, cy + a[1] * r, z1)],
                      ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0), [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])
        capm = cap or mat
        for zz, nz in ((z0, -1), (z1, 1)):
            for i in range(1, n - 1):
                self.tri(capm, [(cx + ring[0][0] * r, cy + ring[0][1] * r, zz), (cx + ring[i][0] * r, cy + ring[i][1] * r, zz),
                                (cx + ring[i + 1][0] * r, cy + ring[i + 1][1] * r, zz)], (0, 0, nz),
                         [(0.5 + ring[0][0] / 2, 0.5 + ring[0][1] / 2), (0.5 + ring[i][0] / 2, 0.5 + ring[i][1] / 2),
                          (0.5 + ring[i + 1][0] / 2, 0.5 + ring[i + 1][1] / 2)])

    def sector(self, r0, r1, th0, th1, y0, y1, mats, n=16, cx=0.0, cz=0.0, tile=1.0):
        """Annular sector prism around (cx, cz). Angles in degrees from +X toward +Z.
        mats: dict top, bottom, inner, outer, ends (None = skip)."""
        ths = [math.radians(th0 + (th1 - th0) * i / n) for i in range(n + 1)]
        P = lambda r, t, y: (cx + r * math.cos(t), y, cz + r * math.sin(t))  # noqa: E731
        for i in range(n):
            a, b = ths[i], ths[i + 1]
            if mats.get("top"):
                pts = [P(r0, a, y1), P(r1, a, y1), P(r1, b, y1), P(r0, b, y1)]
                self.quad(mats["top"], pts, (0, 1, 0), [(p[0] / tile, p[2] / tile) for p in pts])
            if mats.get("bottom"):
                pts = [P(r0, a, y0), P(r0, b, y0), P(r1, b, y0), P(r1, a, y0)]
                self.quad(mats["bottom"], pts, (0, -1, 0), [(p[0] / tile, p[2] / tile) for p in pts])
            m = (a + b) / 2
            if mats.get("outer"):
                self.quad(mats["outer"], [P(r1, a, y0), P(r1, b, y0), P(r1, b, y1), P(r1, a, y1)],
                          (math.cos(m), 0, math.sin(m)),
                          [(r1 * a / tile, y0 / tile), (r1 * b / tile, y0 / tile), (r1 * b / tile, y1 / tile), (r1 * a / tile, y1 / tile)])
            if mats.get("inner"):
                self.quad(mats["inner"], [P(r0, b, y0), P(r0, a, y0), P(r0, a, y1), P(r0, b, y1)],
                          (-math.cos(m), 0, -math.sin(m)),
                          [(r0 * b / tile, y0 / tile), (r0 * a / tile, y0 / tile), (r0 * a / tile, y1 / tile), (r0 * b / tile, y1 / tile)])
        if mats.get("ends"):
            for t, s in ((ths[0], -1), (ths[-1], 1)):
                nrm = (-math.sin(t) * s, 0, math.cos(t) * s)
                self.quad(mats["ends"], [P(r0, t, y0), P(r1, t, y0), P(r1, t, y1), P(r0, t, y1)], nrm,
                          [(r0 / tile, y0 / tile), (r1 / tile, y0 / tile), (r1 / tile, y1 / tile), (r0 / tile, y1 / tile)])

    def write(self, path):
        """OBJ with X negated: Unity's import negates X back (and reverses winding)."""
        V, VT, VN, F = [], [], [], []
        for mat, items in self.groups.items():
            F.append("usemtl " + mat)
            for kind, pts, uvs, n in items:
                VN.append("vn %.4f %.4f %.4f" % (-n[0], n[1], n[2]))
                nidx = len(VN)
                idx = []
                for p, uv in zip(pts, uvs):
                    V.append("v %.4f %.4f %.4f" % (-p[0], p[1], p[2]))
                    VT.append("vt %.4f %.4f" % tuple(uv))
                    idx.append(len(V))
                tris = [idx] if kind == "tri" else [[idx[0], idx[1], idx[2]], [idx[0], idx[2], idx[3]]]
                for t in tris:
                    a, b, c = t[::-1]
                    F.append("f %d/%d/%d %d/%d/%d %d/%d/%d" % (a, a, nidx, b, b, nidx, c, c, nidx))
        header = ["# LLASO office asset: " + self.name,
                  "# X is pre-negated: Unity's OBJ import flips it back, so the mesh arrives as designed.",
                  "mtllib " + MTL_NAME, "o " + self.name]
        with open(path, "w") as fh:
            fh.write("\n".join(header + V + VT + VN + F) + "\n")


# ------------------------------------------------------------------ textures

def screen_base(w, h, rnd, title=None, sub=None, title_col=CYAN):
    img = Image.new("RGB", (w, h), (6, 8, 20))
    d = ImageDraw.Draw(img)
    stars(d, w, h, w * h // 600, rnd)
    if title:
        text(d, (5, 3), title, 10, title_col)
    if sub:
        text(d, (5, 16), sub, 8, WHITE)
    return img, d


def bars(d, x0, y0, x1, y1, n, rnd, cols=(GREEN, BLUE, PURPLE)):
    bw = (x1 - x0) / n
    for i in range(n):
        h = rnd.randint(int((y1 - y0) * 0.2), int(y1 - y0))
        d.rectangle([x0 + i * bw + 1, y1 - h, x0 + (i + 1) * bw - 2, y1], fill=rnd.choice(cols))


def pixel_icon(d, cx, cy, kind, s=1):
    """Tiny weather icons."""
    if kind in ("sun", "partly"):
        d.ellipse([cx - 6 * s, cy - 6 * s, cx + 6 * s, cy + 6 * s], fill=AMBER)
        for a in range(8):
            t = a * math.pi / 4
            d.line([(cx + math.cos(t) * 8 * s, cy + math.sin(t) * 8 * s), (cx + math.cos(t) * 10 * s, cy + math.sin(t) * 10 * s)],
                   fill=AMBER, width=s)
    if kind in ("cloud", "partly", "rain", "storm"):
        ox = 4 * s if kind == "partly" else 0
        col = (200, 206, 225) if kind != "storm" else (120, 126, 150)
        d.ellipse([cx - 9 * s + ox, cy - 2 * s, cx + 1 * s + ox, cy + 7 * s], fill=col)
        d.ellipse([cx - 4 * s + ox, cy - 6 * s, cx + 6 * s + ox, cy + 5 * s], fill=col)
        d.ellipse([cx + 1 * s + ox, cy - 1 * s, cx + 10 * s + ox, cy + 7 * s], fill=col)
        d.rectangle([cx - 6 * s + ox, cy + 2 * s, cx + 7 * s + ox, cy + 7 * s], fill=col)
    if kind == "rain":
        for i in range(4):
            d.line([(cx - 5 * s + i * 4 * s, cy + 9 * s), (cx - 7 * s + i * 4 * s, cy + 13 * s)], fill=CYAN, width=s)
    if kind == "storm":
        d.polygon([(cx, cy + 6 * s), (cx - 4 * s, cy + 13 * s), (cx, cy + 12 * s), (cx - 2 * s, cy + 18 * s), (cx + 4 * s, cy + 9 * s),
                   (cx, cy + 10 * s)], fill=AMBER)


def lower_third(d, w, h, caption, sub, rnd):
    d.rectangle([0, h - 30, w, h - 13], fill=(14, 10, 40))
    d.rectangle([0, h - 30, 4, h - 13], fill=PURPLE)
    text(d, (8, h - 30), caption, 9, WHITE)
    text(d, (8, h - 21), sub, 7, CYAN, shadow=False)
    d.rectangle([w - 46, 4, w - 4, 14], fill=(200, 30, 40))
    text(d, (w - 43, 4), "REPLAY", 8, WHITE)
    d.rectangle([0, h - 12, w, h], fill=(4, 4, 12))   # ticker band (live text goes here)


def news_frames(rnd):
    """Six 'NASA footage' scenes, three frames each. 192 x 108 pixels."""
    W, H = 192, 108
    frames = []

    def sky(top, bottom):
        img = Image.new("RGB", (W, H))
        d = ImageDraw.Draw(img)
        for y in range(H):
            d.line([(0, y), (W, y)], fill=lerp(top, bottom, y / (H - 1)))
        return img, d

    # 1 rocket launch
    for f in range(3):
        img, d = sky((20, 40, 110), (150, 170, 220))
        rise = f * 14
        d.rectangle([0, 86, W, H], fill=(70, 74, 60))
        d.rectangle([40, 30, 46, 86], fill=(120, 120, 130))          # launch tower
        for y in range(32, 86, 6):
            d.line([(40, y), (46, y + 6)], fill=(90, 90, 100))
        bx = 96
        top = 34 - rise
        d.rectangle([bx - 5, top, bx + 5, top + 44], fill=(230, 120, 40))       # core stage
        d.polygon([(bx - 5, top), (bx + 5, top), (bx, top - 12)], fill=(235, 235, 240))
        d.rectangle([bx - 10, top + 10, bx - 6, top + 46], fill=(240, 240, 245))   # boosters
        d.rectangle([bx + 6, top + 10, bx + 10, top + 46], fill=(240, 240, 245))
        for i in range(10 + f * 3):
            r = rnd.randint(4, 10)
            x = bx + rnd.randint(-20 - f * 6, 20 + f * 6)
            y = top + 50 + rnd.randint(0, 30)
            d.ellipse([x - r, y - r, x + r, y + r], fill=rnd.choice([(230, 230, 235), (200, 200, 210), (250, 250, 250)]))
        d.polygon([(bx - 8, top + 46), (bx + 8, top + 46), (bx + rnd.randint(-2, 2), top + 66)], fill=AMBER)
        d.polygon([(bx - 4, top + 46), (bx + 4, top + 46), (bx, top + 58)], fill=WHITE)
        lower_third(d, W, H, "ARTEMIS LAUNCH", "NASA FOOTAGE - KENNEDY SPACE CENTER", rnd)
        frames.append(img)
    # 2 spacewalk
    for f in range(3):
        img = Image.new("RGB", (W, H), (2, 3, 10))
        d = ImageDraw.Draw(img)
        stars(d, W, H, 60, random.Random(3))
        d.ellipse([-60, 70, 252, 260], fill=(30, 90, 190))
        d.ellipse([10, 78, 70, 98], fill=(240, 245, 255))
        d.ellipse([120, 84, 190, 104], fill=(60, 150, 70))
        d.rectangle([0, 30, W, 36], fill=(170, 170, 180))           # truss
        for x in range(0, W, 12):
            d.line([(x, 30), (x + 12, 36)], fill=(110, 110, 120))
        d.rectangle([20, 6, 60, 28], fill=(40, 60, 140))             # solar array
        for x in range(22, 60, 6):
            d.line([(x, 6), (x, 28)], fill=(80, 110, 200))
        ax = 110 + f * 3
        ay = 46 + (f % 2)
        d.rectangle([ax - 6, ay, ax + 6, ay + 16], fill=(245, 245, 245))   # suit
        d.ellipse([ax - 5, ay - 9, ax + 5, ay + 1], fill=(245, 245, 245))
        d.rectangle([ax - 3, ay - 6, ax + 3, ay - 2], fill=(220, 170, 40))  # visor
        d.rectangle([ax - 12, ay + 2, ax - 6, ay + 5], fill=(245, 245, 245))
        d.rectangle([ax + 6, ay - 4, ax + 9, ay + 3], fill=(245, 245, 245))
        d.line([(ax + 8, ay - 4), (ax + 8, 36)], fill=(230, 200, 60))         # tether
        lower_third(d, W, H, "SPACEWALK", "NASA FOOTAGE - STATION TRUSS REPAIR", rnd)
        frames.append(img)
    # 3 lunar rover
    for f in range(3):
        img = Image.new("RGB", (W, H), (0, 0, 4))
        d = ImageDraw.Draw(img)
        stars(d, W, 60, 40, random.Random(5))
        d.ellipse([150, 10, 172, 32], fill=(40, 100, 200))
        d.ellipse([154, 14, 164, 22], fill=(235, 240, 255))
        d.polygon([(0, 62), (40, 56), (90, 60), (140, 54), (W, 60), (W, H), (0, H)], fill=(120, 120, 124))
        for _ in range(14):
            x, y, r = rnd.randrange(W), rnd.randrange(66, 94), rnd.randint(2, 6)
            d.ellipse([x - r, y - r // 2, x + r, y + r // 2], fill=(92, 92, 98))
        rx = 40 + f * 10
        d.rectangle([rx, 64, rx + 34, 72], fill=(200, 200, 210))
        d.rectangle([rx + 22, 54, rx + 30, 64], fill=(170, 170, 185))
        d.line([(rx + 6, 64), (rx + 6, 52)], fill=(200, 200, 210))
        d.ellipse([rx + 4, 50, rx + 12, 54], fill=(220, 220, 230))
        for wx in (rx + 2, rx + 14, rx + 26):
            d.ellipse([wx, 70, wx + 8, 78], fill=(40, 40, 46))
        for i in range(f * 4 + 2):
            d.point((rx - 2 - i * 3, 76 + (i % 2)), fill=(80, 80, 86))
        lower_third(d, W, H, "LUNAR TERRAIN VEHICLE", "NASA FOOTAGE - SOUTH POLE TEST DRIVE", rnd)
        frames.append(img)
    # 4 earthrise
    for f in range(3):
        img = Image.new("RGB", (W, H), (0, 0, 3))
        d = ImageDraw.Draw(img)
        stars(d, W, H, 50, random.Random(9))
        ey = 52 - f * 6
        d.ellipse([70, ey, 122, ey + 52], fill=(36, 92, 200))
        d.ellipse([78, ey + 8, 100, ey + 24], fill=(245, 245, 255))
        d.ellipse([96, ey + 22, 116, ey + 36], fill=(70, 150, 80))
        d.ellipse([-80, 70, 272, 250], fill=(110, 110, 116))
        lower_third(d, W, H, "EARTHRISE", "NASA FOOTAGE - VIEW FROM LUNAR ORBIT", rnd)
        frames.append(img)
    # 5 mission update map
    for f in range(3):
        img, d = screen_base(W, H, random.Random(11), "ARTEMIS UPDATE", "LANDING SITE CANDIDATES")
        d.ellipse([56, 26, 136, 106], fill=(90, 90, 98), outline=CYAN)
        for _ in range(12):
            x, y, r = rnd.randrange(66, 126), rnd.randrange(36, 96), rnd.randint(2, 5)
            d.ellipse([x - r, y - r, x + r, y + r], outline=(70, 70, 78))
        for i, (x, y) in enumerate([(88, 82), (104, 90), (96, 70), (80, 92)]):
            r = 3 + ((f + i) % 3)
            d.ellipse([x - r, y - r, x + r, y + r], outline=GREEN if i else AMBER)
        text(d, (142, 40), "SITES 4", 8, WHITE)
        text(d, (142, 52), "CREW  4", 8, WHITE)
        text(d, (142, 64), "GO", 10, GREEN)
        lower_third(d, W, H, "ARTEMIS UPDATE", "NASA BRIEFING - LUNAR SOUTH POLE", rnd)
        frames.append(img)
    # 6 splashdown
    for f in range(3):
        img, d = sky((60, 120, 200), (170, 200, 235))
        d.rectangle([0, 80, W, H], fill=(20, 70, 140))
        for x in range(0, W, 10):
            d.line([(x + f * 3, 84), (x + 6 + f * 3, 84)], fill=(120, 170, 220))
        cy = 34 + f * 10
        for i, px in enumerate((76, 96, 116)):
            d.pieslice([px - 12, cy - 30, px + 12, cy - 6], 180, 360, fill=[(240, 90, 60), WHITE, (240, 90, 60)][i])
            d.line([(px, cy - 18), (96, cy)], fill=(230, 230, 230))
        d.polygon([(88, cy), (104, cy), (108, cy + 12), (84, cy + 12)], fill=(220, 220, 228))
        lower_third(d, W, H, "SPLASHDOWN", "NASA FOOTAGE - ORION RECOVERY", rnd)
        frames.append(img)
    for i, img in enumerate(frames):
        save(img, "scr_news_%02d" % i, 4)
    return len(frames)


def weather_pages(rnd):
    W, H = 160, 96
    # page 1: site weather
    img, d = screen_base(W, H, rnd, "LLASO SITE WEATHER", "TODAY")
    pixel_icon(d, 30, 52, "partly", 2)
    text(d, (62, 34), "72F", 20, WHITE)
    text(d, (62, 58), "PARTLY CLOUDY", 8, CYAN, shadow=False)
    text(d, (62, 70), "WIND 8 MPH NE", 7, WHITE, shadow=False)
    text(d, (62, 79), "HUMIDITY 54%", 7, WHITE, shadow=False)
    d.rectangle([122, 30, 154, 46], fill=(6, 60, 10), outline=GREEN)
    text(d, (126, 32), "GO", 10, GREEN)
    text(d, (118, 48), "LAUNCH", 7, WHITE, shadow=False)
    save(img, "scr_weather_00", 4)
    # page 2: forecast
    img, d = screen_base(W, H, rnd, "5 DAY FORECAST", None)
    days = [("MON", "sun", 74), ("TUE", "partly", 71), ("WED", "rain", 66), ("THU", "storm", 63), ("FRI", "sun", 70)]
    for i, (day, kind, t) in enumerate(days):
        x = 6 + i * 31
        d.rectangle([x, 20, x + 27, 90], fill=(14, 18, 44), outline=BLUE)
        text(d, (x + 3, 22), day, 8, CYAN, shadow=False)
        pixel_icon(d, x + 14, 48, kind, 1)
        text(d, (x + 3, 72), "%dF" % t, 9, WHITE)
    save(img, "scr_weather_01", 4)
    # page 3: space weather
    img, d = screen_base(W, H, rnd, "SPACE WEATHER", "SOLAR + LUNAR SURFACE")
    d.ellipse([8, 32, 46, 70], fill=AMBER)
    d.ellipse([18, 40, 26, 48], fill=(255, 140, 40))
    text(d, (54, 30), "FLARE  C2.1", 8, WHITE)
    text(d, (54, 42), "KP INDEX", 8, WHITE)
    for i in range(9):
        d.rectangle([54 + i * 10, 52, 61 + i * 10, 60], fill=(GREEN if i < 3 else (AMBER if i < 6 else RED)) if i < 3 else (30, 34, 60))
    text(d, (8, 74), "MOON DAY  +121C", 8, AMBER)
    text(d, (8, 84), "MOON NIGHT -173C", 8, CYAN)
    save(img, "scr_weather_02", 4)
    return 3


def blueprint_base(w, h, title, sub):
    img = Image.new("RGB", (w, h), (16, 44, 120))
    d = ImageDraw.Draw(img)
    for x in range(0, w, 8):
        d.line([(x, 0), (x, h)], fill=(26, 58, 140))
    for y in range(0, h, 8):
        d.line([(0, y), (w, y)], fill=(26, 58, 140))
    d.rectangle([2, 2, w - 3, h - 3], outline=WHITE)
    d.rectangle([w - 108, h - 26, w - 4, h - 4], fill=(16, 44, 120), outline=WHITE)
    text(d, (w - 104, h - 25), title, 8, WHITE, shadow=False)
    text(d, (w - 104, h - 15), sub, 7, CYAN, shadow=False)
    return img, d


def facility_plan(obj_path):
    """Two floor plans of LLASO_Facility.obj (ground floor and level 2), as seen in Unity (X mirrored)."""
    V, cur, mat, faces = [], None, None, []
    for line in open(obj_path):
        if line.startswith("v "):
            V.append(tuple(map(float, line.split()[1:4])))
        elif line.startswith("o "):
            cur = line.split(None, 1)[1].strip()
        elif line.startswith("usemtl"):
            mat = line.split()[1]
        elif line.startswith("f "):
            faces.append((cur, mat, [V[int(t.split("/")[0]) - 1] for t in line.split()[1:]]))
    groups = []
    for o, m, f in faces:
        if groups and groups[-1][0] == o and groups[-1][1] == m and set(f) & groups[-1][2]:
            groups[-1][2].update(f)
        else:
            groups.append([o, m, set(f)])
    boxes = []
    for o, m, s in groups:
        xs, ys, zs = [p[0] for p in s], [p[1] for p in s], [p[2] for p in s]
        boxes.append((o, m, min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)))
    W, H = 300, 200
    img, d = blueprint_base(W, H, "LLASO MAIN FACILITY", "FLOOR PLANS  1:400")
    walls = [b for b in boxes if b[1] not in ("Fac_Floor", "Fac_Roof", "Fac_Light") and b[5] - b[4] > 1.0
             and min(b[3] - b[2], b[7] - b[6]) <= 1.2 and max(b[3] - b[2], b[7] - b[6]) > 0.6
             and (b[4] < 1.2 < b[5] or b[4] < 5.5 < b[5])]
    x0, x1 = min(-b[3] for b in walls) - 1, max(-b[2] for b in walls) + 1     # Unity x (= -OBJ x)
    z0, z1 = min(b[6] for b in walls) - 1, max(b[7] for b in walls) + 1
    sc = min(140 / (x1 - x0), 160 / (z1 - z0))

    top = 20 + (148 - (z1 - z0) * sc) / 2

    def T(ox, x, z):
        return ox + (x - x0) * sc, top + (z1 - z) * sc

    for k, (ox, cut, label) in enumerate([(6, 1.2, "LEVEL 1"), (152, 5.5, "LEVEL 2")]):
        for o, m, bx0, bx1, by0, by1, bz0, bz1 in boxes:
            if m == "Fac_Floor" and abs(by1 - (0.0 if k == 0 else 4.35)) < 0.05:
                a, b = T(ox, -bx1, bz1), T(ox, -bx0, bz0)
                d.rectangle([a[0], a[1], b[0], b[1]], fill=(22, 56, 140))
        for o, m, bx0, bx1, by0, by1, bz0, bz1 in boxes:
            if not (by0 < cut < by1) or by1 - by0 < 1.0 or m in ("Fac_Floor", "Fac_Roof", "Fac_Light"):
                continue
            if min(bx1 - bx0, bz1 - bz0) > 1.2 or max(bx1 - bx0, bz1 - bz0) <= 0.6:
                continue
            a, b = T(ox, -bx1, bz1), T(ox, -bx0, bz0)
            d.rectangle([a[0], a[1], max(a[0] + 1, b[0]), max(a[1] + 1, b[1])],
                        fill=CYAN if m == "Fac_Glass" else WHITE)
        text(d, (ox + 2, 5), label, 8, WHITE, shadow=False)
    # you are here: office centre on level 2 (OBJ x -30.45, z 8.08)
    px, py = T(152, 30.45, 8.08)
    d.ellipse([px - 4, py - 4, px + 4, py + 4], outline=AMBER, width=2)
    d.line([(px - 4, py - 4), (px - 12, py - 12)], fill=AMBER)
    text(d, (px - 70, py - 22), "YOU ARE HERE", 7, AMBER, shadow=False)
    d.polygon([(286, 14), (282, 26), (290, 26)], fill=WHITE)
    text(d, (283, 26), "N", 7, WHITE, shadow=False)
    return img


def habitat_plan():
    """Lunar habitat blueprint, after the team's PixelPackersLunarHabitat scene (README dimensions)."""
    W, H = 300, 200
    img, d = blueprint_base(W, H, "LUNAR HABITAT", "SITE PLAN  1:1000")
    sc = 1.35   # px per metre
    cx = 120
    T = lambda x, z: (cx + x * sc, 100 - (z + 17) * sc)  # noqa: E731
    cy = T(0, 0)[1]
    a, b = T(-80, 120), T(80, -120)
    d.rectangle([max(4, a[0]), max(4, a[1]), min(W - 5, b[0]), min(H - 5, b[1])], outline=(120, 160, 230))   # 160 x 240 work area
    r = 48 * sc
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=WHITE, width=2)                    # 96 m dome
    for k in range(12):
        t = k * math.pi / 6
        d.line([(cx + math.cos(t) * r * 0.25, cy + math.sin(t) * r * 0.25), (cx + math.cos(t) * r, cy + math.sin(t) * r)],
               fill=(110, 150, 220))
    a, b = T(-7, -44), T(7, -56)
    d.rectangle([a[0], a[1], b[0], b[1]], outline=AMBER, width=2)                          # 14 m airlock
    text(d, (b[0] + 3, a[1] - 2), "AIRLOCK", 7, AMBER, shadow=False)
    a, b = T(-13, -60), T(13, -82)
    d.rectangle([a[0], a[1], b[0], b[1]], outline=GREEN)                                   # 26 x 22 pad
    text(d, (b[0] + 3, a[1] + 4), "RECEIVING PAD", 7, GREEN, shadow=False)
    d.line([T(0, -44), T(0, 30)], fill=GREEN)                                              # cargo aisle
    for i in range(6):                                                                     # six racks
        x = -30 + (i % 3) * 12
        z = -20 + (i // 3) * 16
        if i % 3 == 2:
            x = 18
        a, b = T(x - 4, z + 3), T(x + 4, z - 3)
        d.rectangle([a[0], a[1], b[0], b[1]], fill=PURPLE)
    a, b = T(-24, 40), T(24, 22)
    d.rectangle([a[0], a[1], b[0], b[1]], outline=CYAN, width=2)                           # 48 x 18 deck
    text(d, (a[0], a[1] - 10), "OPS DECK +4.4 M", 7, CYAN, shadow=False)
    a, b = T(24, 30), T(34, 25)
    d.rectangle([a[0], a[1], b[0], b[1]], outline=CYAN)                                    # 5 m ramp
    a, b = T(-8, 38), T(8, 30)
    d.rectangle([a[0], a[1], b[0], b[1]], fill=(40, 90, 190), outline=WHITE)               # observation room
    text(d, (8, 186), "DOME 96M DIA / 36M HIGH", 7, WHITE, shadow=False)
    return img


def make_textures(facility_obj):
    rnd = random.Random(21)

    # ---- shared ----
    img = Image.new("RGB", (32, 32), STEEL)
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 8):
        d.line([(x, 0), (x, 31)], fill=(58, 66, 100))
    d.line([(0, 0), (31, 0)], fill=(90, 140, 190))
    save(img, "metal", 2)
    img = Image.new("RGB", (16, 16), (200, 206, 222))
    d = ImageDraw.Draw(img)
    d.line([(0, 3), (15, 3)], fill=(235, 240, 250))
    d.line([(0, 11), (15, 11)], fill=(170, 176, 196))
    save(img, "chrome", 2)
    img = Image.new("RGB", (32, 32), (236, 238, 246))
    d = ImageDraw.Draw(img)
    for _ in range(10):
        d.point((rnd.randrange(32), rnd.randrange(32)), fill=(226, 228, 240))
    save(img, "white_gloss", 2)
    img = Image.new("RGB", (32, 32), (236, 238, 246))
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (31, 0)], fill=(205, 210, 228))
    save(img, "desk_top", 2)
    img = Image.new("RGB", (16, 16), (24, 26, 44))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 15, 2], fill=PURPLE)
    save(img, "desk_skirt", 2)
    img = Image.new("RGB", (32, 32), (90, 40, 150))
    d = ImageDraw.Draw(img)
    for k in range(0, 32, 4):
        d.line([(k, 0), (k, 31)], fill=(110, 56, 180))
    save(img, "fabric_purple", 2)
    img = Image.new("RGB", (32, 32), (26, 28, 44))
    d = ImageDraw.Draw(img)
    for k in range(0, 32, 4):
        d.line([(0, k), (31, k)], fill=(36, 38, 60))
    save(img, "fabric_dark", 2)
    img = Image.new("RGB", (32, 32), (236, 238, 246))
    d = ImageDraw.Draw(img)
    for k in range(0, 32, 4):
        d.line([(k, 0), (k, 31)], fill=(220, 224, 238))
    save(img, "fabric_white", 2)
    img = Image.new("RGB", (16, 16), GREEN)
    d = ImageDraw.Draw(img)
    for _ in range(8):
        x, y = rnd.randrange(14), rnd.randrange(14)
        d.rectangle([x, y, x + 1, y + 1], fill=(6, 150, 0))
    save(img, "leaf", 2)
    solid("dark", (18, 20, 34))
    solid("black", (6, 6, 10))
    solid("white", WHITE)
    solid("red", RED)
    solid("yellow", (250, 220, 40))
    solid("screen_black", (8, 10, 22))
    solid("glass", (170, 215, 240))
    solid("glow_purple", PURPLE)
    solid("glow_blue", BLUE)
    solid("glow_cyan", CYAN)
    solid("glow_green", GREEN)
    solid("glow_red", RED)
    solid("glow_warm", (255, 236, 200))
    solid("coffee_liquid", (70, 40, 20))
    solid("paper", (246, 246, 238))
    solid("pen_blue", BLUE)
    solid("pen_black", (20, 20, 24))
    solid("pen_red", RED)
    solid("pen_green", GREEN)
    solid("sticky_yellow", (255, 236, 90))
    solid("sticky_pink", (255, 140, 200))
    solid("sticky_green", (140, 240, 120))
    solid("blind", (226, 230, 240))
    solid("gold", (230, 190, 70))

    # hazard stripes
    img = Image.new("RGB", (16, 16), (250, 210, 30))
    d = ImageDraw.Draw(img)
    for k in range(-16, 16, 8):
        d.polygon([(k, 16), (k + 4, 16), (k + 20, 0), (k + 16, 0)], fill=BLACK)
    save(img, "hazard", 2)
    # red button label
    img = Image.new("RGB", (48, 12), (250, 210, 30))
    d = ImageDraw.Draw(img)
    text(d, (2, 0), "ROBOT HALT", 8, BLACK, shadow=False)
    save(img, "button_label", 4)
    # keyboard
    img = Image.new("RGB", (64, 20), (20, 22, 36))
    d = ImageDraw.Draw(img)
    for r in range(4):
        for c in range(14):
            d.rectangle([2 + c * 4 + (r % 2), 2 + r * 4, 4 + c * 4 + (r % 2), 4 + r * 4], fill=(70, 76, 110))
    d.rectangle([14, 18, 46, 19], fill=(70, 76, 110))
    d.line([(0, 0), (63, 0)], fill=PURPLE)
    save(img, "keyboard", 4)
    # mouse pad
    img = Image.new("RGB", (32, 28), NAVY)
    d = ImageDraw.Draw(img)
    stars(d, 32, 28, 12, rnd)
    d.rectangle([0, 0, 31, 27], outline=PURPLE)
    save(img, "mousepad", 4)
    # charging pad ring
    img = Image.new("RGB", (32, 32), (20, 22, 36))
    d = ImageDraw.Draw(img)
    d.ellipse([3, 3, 28, 28], outline=GREEN, width=2)
    d.polygon([(16, 9), (12, 17), (16, 17), (14, 23), (20, 14), (16, 14)], fill=GREEN)
    save(img, "glow_chargepad", 4)
    # phone screen
    img = Image.new("RGB", (16, 32), (10, 12, 30))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 10, 12, 20], outline=GREEN)
    d.rectangle([4, 15, 11, 19], fill=GREEN)
    d.rectangle([6, 9, 9, 10], fill=GREEN)
    save(img, "scr_phone", 4)
    # side monitors
    img, d = screen_base(128, 78, rnd, "ROBOT FLEET", "STATUS")
    for i, (n, ok) in enumerate([("ALPHA", 1), ("BRAVO", 1), ("CHARLIE", 1), ("DELTA", 0), ("ECHO", 1)]):
        y = 28 + i * 9
        d.ellipse([6, y + 1, 12, y + 7], fill=GREEN if ok else AMBER)
        text(d, (16, y - 1), n, 8, WHITE, shadow=False)
        d.rectangle([70, y + 2, 70 + (40 if ok else 18), y + 6], fill=BLUE if ok else AMBER)
    save(img, "scr_side_left", 4)
    img, d = screen_base(128, 78, rnd, "MANIFEST", "SHIFT 2")
    for i in range(5):
        y = 28 + i * 9
        d.rectangle([6, y + 1, 12, y + 7], outline=WHITE)
        if i < 3:
            d.line([(7, y + 4), (9, y + 6), (12, y + 1)], fill=GREEN)
        d.rectangle([16, y + 3, 16 + rnd.randint(40, 90), y + 5], fill=(110, 120, 170))
    bars(d, 98, 30, 122, 70, 4, rnd)
    save(img, "scr_side_right", 4)
    # clipboard checklist
    img = Image.new("RGB", (46, 64), (246, 246, 238))
    d = ImageDraw.Draw(img)
    text(d, (3, 2), "CHECKLIST", 7, BLUE, shadow=False)
    for i in range(7):
        y = 14 + i * 7
        d.rectangle([3, y, 7, y + 4], outline=STEEL)
        if i < 4:
            d.line([(3, y + 2), (5, y + 4), (8, y - 1)], fill=GREEN)
        d.line([(10, y + 2), (10 + rnd.randint(18, 32), y + 2)], fill=(90, 96, 120))
    save(img, "clipboard_paper", 4)
    img = Image.new("RGB", (16, 16), (150, 100, 60))
    d = ImageDraw.Draw(img)
    for k in range(0, 16, 3):
        d.line([(0, k), (15, k + 1)], fill=(135, 90, 52))
    save(img, "clipboard_board", 2)
    # logbook
    img = Image.new("RGB", (30, 42), (34, 30, 70))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 29, 41], outline=PURPLE)
    d.rectangle([5, 8, 24, 18], fill=(230, 226, 210))
    text(d, (7, 8), "LOG", 8, NAVY, shadow=False)
    d.line([(22, 0), (22, 41)], fill=(20, 20, 30), width=2)
    save(img, "logbook", 4)
    # mugs
    img = Image.new("RGB", (32, 16), PURPLE)
    d = ImageDraw.Draw(img)
    text(d, (2, 2), "LLASO", 9, WHITE)
    save(img, "mug_purple", 4)
    img = Image.new("RGB", (32, 16), WHITE)
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 4):
        d.rectangle([x, 6, x + 1, 9], fill=[PURPLE, BLUE, CYAN, GREEN][(x // 4) % 4])
    save(img, "mug_white", 4)
    # headset
    solid("headset", (30, 32, 52))
    img = Image.new("RGB", (16, 16), (30, 32, 52))
    d = ImageDraw.Draw(img)
    d.ellipse([3, 3, 12, 12], outline=GREEN)
    save(img, "headset_cup", 4)
    # lamp head
    solid("lamp", (40, 44, 70))
    # coffee machine
    img = Image.new("RGB", (48, 64), (22, 24, 36))
    d = ImageDraw.Draw(img)
    d.rectangle([6, 6, 41, 16], fill=(4, 30, 40))
    text(d, (9, 6), "BREW", 8, CYAN)
    d.rectangle([18, 26, 29, 30], fill=STEEL)
    d.rectangle([20, 30, 27, 36], fill=(60, 60, 70))
    d.rectangle([10, 50, 37, 54], fill=STEEL)
    d.ellipse([38, 20, 43, 25], fill=GREEN)
    save(img, "coffee", 4)
    # printer
    img = Image.new("RGB", (48, 32), (226, 230, 240))
    d = ImageDraw.Draw(img)
    d.rectangle([4, 4, 30, 10], fill=(30, 34, 60))
    d.rectangle([5, 5, 16, 9], fill=GREEN)
    d.rectangle([4, 18, 43, 22], fill=(40, 44, 70))
    d.ellipse([36, 4, 40, 8], fill=BLUE)
    save(img, "printer", 4)
    # credenza front
    img = Image.new("RGB", (64, 24), (236, 238, 246))
    d = ImageDraw.Draw(img)
    for x0 in (0, 16, 32, 48):
        d.rectangle([x0 + 1, 2, x0 + 14, 21], outline=(190, 196, 216))
        d.rectangle([x0 + 6, 4, x0 + 9, 5], fill=STEEL)
    d.rectangle([0, 22, 63, 23], fill=PURPLE)
    save(img, "credenza", 4)
    # couch pillows
    img = Image.new("RGB", (16, 16), GREEN)
    d = ImageDraw.Draw(img)
    d.rectangle([4, 4, 11, 11], fill=(6, 150, 0))
    save(img, "pillow_green", 2)
    img = Image.new("RGB", (16, 16), BLUE)
    d = ImageDraw.Draw(img)
    d.rectangle([4, 4, 11, 11], fill=CYAN)
    save(img, "pillow_blue", 2)
    # rug
    img = Image.new("RGB", (96, 48), NAVY)
    d = ImageDraw.Draw(img)
    for gy in range(0, 48, 8):
        for gx in range(0, 96, 8):
            if ((gx + gy) // 8) % 2 == 0:
                d.rectangle([gx, gy, gx + 7, gy + 7], fill=(16, 22, 52))
    d.rectangle([0, 0, 95, 47], outline=PURPLE, width=4)
    d.rectangle([7, 7, 88, 40], outline=BLUE)
    save(img, "rug", 2)
    # vents
    img = Image.new("RGB", (32, 32), (214, 218, 232))
    d = ImageDraw.Draw(img)
    for k in range(4, 29, 4):
        d.rectangle([k, 4, k + 1, 27], fill=(120, 126, 150))
    d.rectangle([0, 0, 31, 31], outline=(170, 176, 196), width=2)
    save(img, "vent", 2)
    img = Image.new("RGB", (32, 16), (214, 218, 232))
    d = ImageDraw.Draw(img)
    for k in range(3, 14, 3):
        d.line([(3, k), (28, k)], fill=(120, 126, 150))
    d.rectangle([0, 0, 31, 15], outline=(170, 176, 196))
    save(img, "vent_wall", 4)
    # thermostat
    img = Image.new("RGB", (20, 24), (236, 238, 246))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 3, 16, 12], fill=(6, 20, 30))
    text(d, (4, 3), "70", 8, CYAN, shadow=False)
    d.rectangle([4, 15, 8, 19], fill=(180, 186, 206))
    d.rectangle([11, 15, 15, 19], fill=(180, 186, 206))
    save(img, "scr_thermostat", 4)
    # light switch
    img = Image.new("RGB", (10, 16), (236, 238, 246))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 3, 6, 12], fill=(200, 204, 220), outline=(150, 156, 180))
    d.point((4, 1), fill=PURPLE)
    save(img, "switch", 4)
    # badge reader
    img = Image.new("RGB", (18, 28), (24, 26, 40))
    d = ImageDraw.Draw(img)
    d.rectangle([2, 2, 15, 11], fill=(6, 14, 30))
    text(d, (3, 3), "ID", 7, CYAN, shadow=False)
    d.rectangle([4, 15, 13, 25], outline=(70, 80, 120))
    d.arc([5, 16, 12, 23], 200, 340, fill=CYAN)
    d.arc([6, 18, 11, 23], 200, 340, fill=CYAN)
    save(img, "scr_badge", 4)
    # emergency phone
    img = Image.new("RGB", (24, 36), (200, 30, 40))
    d = ImageDraw.Draw(img)
    text(d, (2, 1), "SOS", 8, WHITE)
    d.rectangle([3, 12, 20, 32], fill=(170, 20, 30))
    for r in range(3):
        for c in range(3):
            d.rectangle([5 + c * 5, 22 + r * 3, 7 + c * 5, 23 + r * 3], fill=WHITE)
    save(img, "phone", 4)
    img = Image.new("RGB", (40, 10), (200, 30, 40))
    d = ImageDraw.Draw(img)
    text(d, (1, 0), "EMERGENCY", 7, WHITE, shadow=False)
    save(img, "phone_sign", 4)
    # first aid + AED
    img = Image.new("RGB", (32, 32), WHITE)
    d = ImageDraw.Draw(img)
    d.rectangle([12, 6, 19, 25], fill=(10, 150, 60))
    d.rectangle([6, 12, 25, 19], fill=(10, 150, 60))
    d.rectangle([0, 0, 31, 31], outline=(10, 150, 60), width=2)
    save(img, "firstaid", 4)
    img = Image.new("RGB", (32, 40), (10, 150, 60))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 3, 28, 36], fill=WHITE)
    d.polygon([(16, 26), (7, 16), (7, 11), (11, 8), (16, 12), (21, 8), (25, 11), (25, 16)], fill=RED)
    d.polygon([(17, 10), (13, 18), (16, 18), (14, 24), (20, 15), (17, 15)], fill=WHITE)
    text(d, (8, 27), "AED", 8, (10, 150, 60), shadow=False)
    save(img, "aed", 4)
    # security door leaf: corridor side and room side
    img = Image.new("RGB", (64, 96), (120, 128, 150))
    d = ImageDraw.Draw(img)
    d.rectangle([2, 2, 61, 93], outline=(90, 96, 120), width=2)
    d.rectangle([8, 14, 55, 30], fill=NAVY)
    text(d, (11, 14), "EXECUTIVE", 7, WHITE, shadow=False)
    text(d, (11, 22), "OFFICE", 7, CYAN, shadow=False)
    d.rectangle([8, 36, 55, 44], fill=(250, 210, 30))
    text(d, (10, 36), "BADGE ONLY", 7, BLACK, shadow=False)
    d.rectangle([0, 52, 63, 55], fill=PURPLE)
    for k in range(-16, 64, 8):
        d.polygon([(k, 96), (k + 4, 96), (k + 14, 86), (k + 10, 86)], fill=BLACK)
    d.rectangle([0, 86, 63, 86], fill=(250, 210, 30))
    save(img, "door_out", 4)
    img = Image.new("RGB", (64, 96), (120, 128, 150))
    d = ImageDraw.Draw(img)
    d.rectangle([2, 2, 61, 93], outline=(90, 96, 120), width=2)
    d.rectangle([0, 52, 63, 55], fill=PURPLE)
    d.rectangle([8, 36, 55, 44], fill=NAVY)
    text(d, (13, 36), "EXIT", 7, GREEN, shadow=False)
    save(img, "door_in", 4)
    # flags
    img = Image.new("RGB", (76, 40), WHITE)
    d = ImageDraw.Draw(img)
    for i in range(13):
        y0 = round(i * 40 / 13)
        y1 = round((i + 1) * 40 / 13) - 1
        d.rectangle([0, y0, 75, y1], fill=(190, 20, 40) if i % 2 == 0 else WHITE)
    d.rectangle([0, 0, 30, 21], fill=(30, 40, 110))
    for r in range(9):
        for c in range(6 if r % 2 == 0 else 5):
            x = 2 + c * 5 + (2 if r % 2 else 0)
            d.point((x, 1 + r * 2 + 1), fill=WHITE)
    save(img, "flag_us", 4)
    img = Image.new("RGB", (152, 80), (24, 54, 170))
    d = ImageDraw.Draw(img)
    d.ellipse([46, 6, 114, 74], fill=(11, 61, 145))
    for _ in range(22):
        x, y = rnd.randrange(54, 106), rnd.randrange(14, 66)
        if (x - 80) ** 2 + (y - 40) ** 2 < 30 ** 2:
            d.point((x, y), fill=WHITE)
    d.polygon([(40, 60), (78, 38), (122, 18), (86, 42), (60, 56)], fill=(220, 30, 40))
    d.ellipse([58, 26, 102, 54], outline=WHITE)
    text(d, (80, 40), "NASA", 15, WHITE, anchor="mm")
    save(img, "flag_nasa", 2)
    # team logo plaque
    logo = Image.open(os.path.join(SRC_DIR, "team_logo.png")).convert("RGB").resize((128, 128), Image.LANCZOS)
    img = Image.new("RGB", (136, 136), BLACK)
    img.paste(logo, (4, 4))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 135, 135], outline=PURPLE, width=3)
    save(img, "logo", 4)
    # plans
    plan_png = os.path.join(SRC_DIR, "facility_plan.png")
    if facility_obj:
        facility_plan(facility_obj).save(plan_png)
    save(Image.open(plan_png).convert("RGB"), "plan_facility", 4)
    save(habitat_plan(), "plan_habitat", 4)
    # clock faces (digits are live text on top)
    for name, label, sub in (("clock_earth", "EARTH", "LOCAL TIME"), ("clock_lunar", "LUNAR", "SOLAR TIME")):
        img = Image.new("RGB", (70, 38), (4, 6, 16))
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, 69, 9], fill=PURPLE if "earth" in name else BLUE)
        text(d, (3, 0), label, 8, WHITE)
        text(d, (38, 1), sub[:5], 6, WHITE, shadow=False)
        d.rectangle([0, 0, 69, 37], outline=(40, 46, 80))
        save(img, "scr_" + name, 4)
    # plush (teal twin-tail mini plush)
    solid("plush_hair", TEAL)
    solid("plush_hair_dark", (30, 140, 135))
    solid("plush_skin", (255, 226, 206))
    solid("plush_outfit", (150, 156, 168))
    solid("plush_trim", (40, 200, 190))
    solid("plush_dark", (40, 40, 52))
    # face: big sparkly eyes, a happy open smile and rosy cheeks (24 x 24; the top rows sit under the fringe)
    SKIN, EYE, EYE_LO, LASH = (255, 226, 206), (24, 92, 120), (57, 197, 187), (30, 34, 52)
    img = Image.new("RGB", (24, 24), SKIN)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 23, 6], fill=TEAL)                              # fringe line (mostly hidden by the bangs)
    for x0 in (7, 13):                                                 # big round sparkly eyes
        d.rectangle([x0 + 1, 10, x0 + 2, 10], fill=LASH)               # soft rounded top, no brows
        d.rectangle([x0, 11, x0 + 3, 14], fill=EYE)
        d.rectangle([x0 + 1, 15, x0 + 2, 15], fill=EYE)
        d.rectangle([x0, 13, x0 + 3, 14], fill=EYE_LO)
        d.point((x0 + 1, 11), fill=WHITE)
        d.point((x0 + 1, 12), fill=WHITE)
        d.point((x0 + 2, 14), fill=(220, 255, 250))
    for x0 in (3, 17):                                                 # rosy cheeks
        d.rectangle([x0, 16, x0 + 3, 17], fill=(255, 150, 168))
        d.point((x0 + 1, 16), fill=(255, 200, 210))
    d.point((9, 17), fill=(120, 30, 50))                               # happy closed smile
    d.point((14, 17), fill=(120, 30, 50))
    d.rectangle([10, 18, 13, 18], fill=(120, 30, 50))
    save(img, "plush_face", 8)
    # habitat dome model texture
    img = Image.new("RGB", (16, 16), (150, 200, 235))
    d = ImageDraw.Draw(img)
    d.line([(0, 8), (15, 8)], fill=WHITE)
    d.line([(8, 0), (8, 15)], fill=WHITE)
    save(img, "dome", 2)
    solid("regolith", (130, 130, 136))
    img = Image.new("RGB", (32, 16), (40, 90, 190))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 31, 15], outline=WHITE)
    d.line([(4, 4), (28, 4)], fill=WHITE)
    d.line([(4, 8), (20, 8)], fill=WHITE)
    save(img, "rolled_plan", 2)

    n_news = news_frames(rnd)
    n_weather = weather_pages(rnd)
    return n_news, n_weather


# ------------------------------------------------------------------ models
# Conventions: origin at floor level (or the surface the prop sits on). "Wall" models have their back at
# z = 0 and face +Z. Free-standing models are centred on x/z. Every model's front is +Z.

DESK_TOP = 0.70
DESK_R0, DESK_R1, DESK_SPAN = 0.75, 1.55, 110.0


def disc_down(m, cx, cz, r, y, mat, n=14):
    ring = [(math.cos(2 * math.pi * i / n), math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(1, n - 1):
        m.tri(mat, [(cx + ring[0][0] * r, y, cz + ring[0][1] * r), (cx + ring[i][0] * r, y, cz + ring[i][1] * r),
                    (cx + ring[i + 1][0] * r, y, cz + ring[i + 1][1] * r)], (0, -1, 0),
              [(0.5 + ring[0][0] / 2, 0.5 + ring[0][1] / 2), (0.5 + ring[i][0] / 2, 0.5 + ring[i][1] / 2),
               (0.5 + ring[i + 1][0] / 2, 0.5 + ring[i + 1][1] / 2)])


def framed(name, w, h, mat, depth=0.04, frame=0.035, frame_mat="m_metal"):
    m = Model(name)
    m.box(-w / 2 - frame, -h / 2 - frame, 0, w / 2 + frame, h / 2 + frame, depth, frame_mat)
    m.picture(mat, w, h, 0, 0, depth + 0.004)
    return m


def horseshoe_desk():
    m = Model("HorseshoeDesk")   # origin = centre of the horseshoe (where the chair sits)
    s = DESK_SPAN
    m.sector(DESK_R0, DESK_R1, -s, s, DESK_TOP - 0.04, DESK_TOP,
             {"top": "m_desk_top", "bottom": "m_dark", "inner": "m_glow_purple", "outer": "m_white_gloss"}, n=28)
    m.sector(DESK_R1 - 0.07, DESK_R1 - 0.04, -s + 2, s - 2, 0.06, DESK_TOP - 0.04,
             {"outer": "m_desk_skirt", "inner": "m_dark"}, n=28, tile=0.6)    # modesty panel (ends hidden in the end panels)
    m.sector(DESK_R1 - 0.07, DESK_R1 - 0.03, -s + 2, s - 2, 0.0, 0.06,
             {"outer": "m_glow_blue", "top": "m_dark", "inner": "m_dark"}, n=28)                          # floor glow
    for a0, a1 in ((-s, -s + 3), (s - 3, s)):                                                            # end panels
        m.sector(DESK_R0, DESK_R1, a0, a1, 0.0, DESK_TOP - 0.04,
                 {"inner": "m_white_gloss", "outer": "m_white_gloss", "ends": "m_white_gloss", "top": None}, n=1)
    for a0, a1 in ((-82, -62), (62, 82)):                                                                # drawer pedestals
        m.sector(1.02, DESK_R1 - 0.07, a0, a1, 0.0, DESK_TOP - 0.04,
                 {"inner": "m_credenza", "ends": "m_white_gloss"}, n=4)
    return m


def side_monitor(name, mat, note=None):
    m = Model(name)   # sits on the desk; screen faces +Z
    m.box(-0.10, 0, -0.10, 0.10, 0.012, 0.04, "m_metal")
    m.box(-0.02, 0.012, -0.07, 0.02, 0.22, -0.045, "m_metal")
    m.box(-0.30, 0.17, -0.065, 0.30, 0.54, -0.03, "m_dark")
    m.picture(mat, 0.56, 0.33, 0, 0.355, -0.026)
    if note:
        m.box(0.20, 0.47, -0.025, 0.276, 0.546, -0.021, note)
    return m


def keyboard():
    m = Model("Keyboard")
    m.box(-0.22, 0, -0.07, 0.22, 0.018, 0.07, "m_dark", faces={"+y": None})
    m.picture_up("m_keyboard", 0.44, 0.14, 0, 0.018, 0)
    return m


def mouse():
    m = Model("Mouse")
    m.box(-0.13, 0, -0.11, 0.13, 0.003, 0.11, "m_dark", faces={"+y": None})
    m.picture_up("m_mousepad", 0.26, 0.22, 0, 0.003, 0)
    m.box(0.01, 0.003, -0.04, 0.07, 0.03, 0.06, "m_dark")
    m.box(0.035, 0.027, -0.034, 0.045, 0.034, 0.0, "m_glow_purple")
    return m


def charging_pad():
    m = Model("ChargingPad")
    m.cylinder(0, 0, 0.075, 0, 0.012, "m_dark", n=16, cap="m_glow_chargepad")
    m.box(-0.036, 0.012, -0.075, 0.036, 0.021, 0.075, "m_dark", faces={"+y": None})
    m.picture_up("m_scr_phone", 0.066, 0.14, 0, 0.0215, 0)
    return m


def headset_stand():
    m = Model("HeadsetStand")
    m.cylinder(0, 0, 0.07, 0, 0.015, "m_metal", n=12)
    m.box(-0.01, 0.015, -0.01, 0.01, 0.275, 0.01, "m_metal")
    m.box(-0.026, 0.266, -0.015, 0.026, 0.283, 0.015, "m_glow_green")
    n, r0, r1, cy = 12, 0.084, 0.097, 0.205   # headband: one continuous arched band over the hook
    arc = [(math.cos(math.pi * i / n), math.sin(math.pi * i / n)) for i in range(n + 1)]
    for i in range(n):
        (ca, sa), (cb, sb) = arc[i], arc[i + 1]
        mx, my = (ca + cb) / 2, (sa + sb) / 2
        m.quad("m_headset", [(ca * r1, cy + sa * r1, -0.02), (cb * r1, cy + sb * r1, -0.02),
                             (cb * r1, cy + sb * r1, 0.02), (ca * r1, cy + sa * r1, 0.02)], (mx, my, 0))
        m.quad("m_headset", [(cb * r0, cy + sb * r0, -0.02), (ca * r0, cy + sa * r0, -0.02),
                             (ca * r0, cy + sa * r0, 0.02), (cb * r0, cy + sb * r0, 0.02)], (-mx, -my, 0))
        for zz, nz in ((0.02, 1), (-0.02, -1)):
            m.quad("m_headset", [(ca * r0, cy + sa * r0, zz), (cb * r0, cy + sb * r0, zz),
                                 (cb * r1, cy + sb * r1, zz), (ca * r1, cy + sa * r1, zz)], (0, 0, nz))
    for sx in (-1, 1):
        x = sx * 0.095
        m.box(x - 0.022, 0.15, -0.045, x + 0.022, 0.24, 0.045, "m_headset",
              faces={"+x" if sx > 0 else "-x": "m_headset_cup"}, stretch=True)
    m.box(-0.11, 0.17, 0.04, -0.1, 0.18, 0.13, "m_headset")      # boom mic
    m.box(-0.115, 0.165, 0.125, -0.095, 0.185, 0.14, "m_glow_green")
    return m


def red_button_base():
    m = Model("RedButtonBase")
    m.box(-0.09, 0, -0.09, 0.09, 0.05, 0.09, "m_hazard", faces={"+z": "m_dark"}, tile=0.1)
    m.picture("m_button_label", 0.16, 0.035, 0, 0.026, 0.094)
    m.cylinder(0, 0, 0.068, 0.05, 0.062, "m_black", n=16)
    return m


def red_button_cap():
    m = Model("RedButtonCap")   # origin = top of the collar
    m.cylinder(0, 0, 0.055, 0, 0.03, "m_glow_red", n=16, r_top=0.05)
    m.cylinder(0, 0, 0.05, 0.03, 0.038, "m_glow_red", n=16, r_top=0.035)
    return m


def clipboard():
    m = Model("Clipboard")
    m.box(-0.115, 0, -0.16, 0.115, 0.008, 0.16, "m_clipboard_board")
    m.picture_up("m_clipboard_paper", 0.21, 0.28, 0, 0.012, 0.012)
    m.box(-0.04, 0.008, -0.158, 0.04, 0.022, -0.13, "m_chrome")
    return m


def logbook():
    m = Model("Logbook")
    m.box(-0.075, 0, -0.105, 0.075, 0.026, 0.105, "m_paper", faces={"+y": None, "-x": "m_logbook", "-y": "m_logbook"})
    m.picture_up("m_logbook", 0.15, 0.21, 0, 0.026, 0)
    m.box(0.045, 0.005, -0.109, 0.052, 0.030, 0.109, "m_black")  # elastic band
    return m


def pen_cup():
    m = Model("PenCup")
    m.cylinder(0, 0, 0.04, 0, 0.10, "m_glow_purple", n=12, cap="m_dark")
    for (x, z), mat, h in zip([(-0.015, -0.01), (0.012, 0.008), (0.0, 0.018), (0.018, -0.016)],
                              ["m_pen_blue", "m_pen_black", "m_pen_red", "m_pen_green"], [0.16, 0.15, 0.17, 0.155]):
        m.box(x - 0.004, 0.02, z - 0.004, x + 0.004, h, z + 0.004, mat)
        m.box(x - 0.005, h, z - 0.005, x + 0.005, h + 0.012, z + 0.005, "m_white")
    return m


def sticky_notes():
    m = Model("StickyNotes")
    m.box(-0.038, 0, -0.038, 0.038, 0.016, 0.038, "m_sticky_yellow")
    m.box(0.05, 0, -0.03, 0.126, 0.004, 0.046, "m_sticky_pink")
    m.box(-0.02, 0, 0.05, 0.056, 0.004, 0.126, "m_sticky_green")
    return m


def mug(name, mat):
    m = Model(name)
    m.cylinder(0, 0, 0.042, 0, 0.10, mat, n=14, cap="none")
    m.cylinder(0, 0, 0.037, 0.02, 0.092, "m_coffee_liquid", n=14, cap="m_coffee_liquid", bottom=False)
    m.box(0.040, 0.025, -0.006, 0.066, 0.031, 0.006, mat)
    m.box(0.060, 0.031, -0.006, 0.066, 0.075, 0.006, mat)
    m.box(0.040, 0.075, -0.006, 0.066, 0.081, 0.006, mat)
    return m


def desk_lamp():
    m = Model("DeskLamp")   # head points to +Z
    m.cylinder(0, 0, 0.08, 0, 0.02, "m_lamp", n=12)
    m.box(-0.012, 0.02, -0.012, 0.012, 0.40, 0.012, "m_lamp")
    m.box(-0.018, 0.39, -0.019, 0.018, 0.412, 0.30, "m_lamp")
    m.cylinder(0, 0.28, 0.07, 0.30, 0.395, "m_lamp", n=12, r_top=0.03, bottom=False)
    disc_down(m, 0, 0.28, 0.066, 0.306, "m_glow_warm", n=12)
    m.box(-0.08, 0.016, -0.006, 0.08, 0.026, 0.006, "m_glow_purple")
    return m


def chair_base(m):
    """Five-star base: a hub, five real spokes (no overlapping boxes) and casters."""
    m.cylinder(0, 0, 0.026, 0.085, 0.47, "m_chrome", n=10, bottom=False)          # gas lift (top hidden in the seat)
    m.cylinder(0, 0, 0.055, 0.03, 0.095, "m_chrome", n=10)                         # hub
    for a in range(5):
        th = 2 * math.pi * (a + 0.25) / 5
        c, s_ = math.cos(th), math.sin(th)
        m.bar_xz(c * 0.04, s_ * 0.04, c * 0.31, s_ * 0.31, 0.018, 0.04, 0.072, "m_chrome")
        x, z = c * 0.29, s_ * 0.29
        m.cylinder(x, z, 0.024, 0.0, 0.045, "m_black", n=8)                          # caster


def desk_chair():
    m = Model("DeskChair")   # executive chair, person faces +Z
    chair_base(m)
    m.box(-0.27, 0.46, -0.25, 0.27, 0.56, 0.27, "m_fabric_purple")
    m.box(-0.26, 0.56, -0.33, 0.26, 1.18, -0.21, "m_fabric_purple", faces={"-z": "m_fabric_dark"})
    m.box(-0.18, 1.18, -0.325, 0.18, 1.34, -0.222, "m_fabric_dark")
    m.box(-0.27, 0.70, -0.215, 0.27, 0.73, -0.205, "m_glow_purple")
    for sx in (-1, 1):
        m.box(sx * 0.29 - 0.03, 0.56, -0.20, sx * 0.29 + 0.03, 0.70, -0.16, "m_dark")
        m.box(sx * 0.29 - 0.035, 0.70, -0.20, sx * 0.29 + 0.035, 0.73, 0.18, "m_dark")
    return m


def office_chair():
    m = Model("OfficeChair")
    chair_base(m)
    m.box(-0.25, 0.46, -0.24, 0.25, 0.54, 0.24, "m_fabric_white")
    m.box(-0.23, 0.56, -0.29, 0.23, 1.02, -0.22, "m_fabric_purple", faces={"-z": "m_white_gloss"})
    m.box(-0.035, 0.50, -0.265, 0.035, 0.585, -0.235, "m_chrome")
    for sx in (-1, 1):
        m.box(sx * 0.275 - 0.025, 0.62, -0.18, sx * 0.275 + 0.025, 0.66, 0.15, "m_white_gloss")
        m.box(sx * 0.26 - 0.016, 0.49, -0.11, sx * 0.26 + 0.016, 0.625, -0.07, "m_chrome")
    return m


def round_glass_table():
    m = Model("RoundGlassTable")
    m.cylinder(0, 0, 0.70, 0.725, 0.745, "m_glass", n=28, cap="m_glass")
    m.cylinder(0, 0, 0.62, 0.705, 0.725, "m_white_gloss", n=24)
    m.cylinder(0, 0, 0.06, 0.025, 0.705, "m_white_gloss", n=12)
    m.cylinder(0, 0, 0.34, 0.0, 0.025, "m_white_gloss", n=20)
    return m


def white_table():
    m = Model("WhiteTable")   # 2.2 x 1.1 work table
    W, D, H = 2.2, 1.1, 0.76
    m.box(-W / 2, H - 0.04, -D / 2, W / 2, H, D / 2, "m_white_gloss")
    m.box(-W / 2 + 0.06, H - 0.12, -D / 2 + 0.06, W / 2 - 0.06, H - 0.04, D / 2 - 0.06, "m_white_gloss")
    m.box(-W / 2 + 0.1, H - 0.115, D / 2 - 0.07, W / 2 - 0.1, H - 0.095, D / 2 - 0.054, "m_glow_purple")
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * (W / 2 - 0.1), sz * (D / 2 - 0.1)
            m.box(x - 0.035, 0, z - 0.035, x + 0.035, H - 0.07, z + 0.035, "m_white_gloss")
    return m


def rolled_plans():
    m = Model("RolledPlans")
    for x, r, z0, z1 in ((-0.08, 0.035, -0.32, 0.30), (0.0, 0.03, -0.28, 0.33), (0.08, 0.04, -0.30, 0.28)):
        m.cylinder_z(x, r, r, z0, z1, "m_rolled_plan", n=10, cap="m_paper")
    return m


def habitat_model():
    m = Model("HabitatModel")   # desk-top model of the lunar habitat dome
    m.box(-0.22, 0, -0.22, 0.22, 0.03, 0.22, "m_regolith")
    rings = 6
    for i in range(rings):
        a0, a1 = math.pi / 2 * i / rings, math.pi / 2 * (i + 1) / rings
        m.cylinder(0, 0.0, 0.16 * math.cos(a0), 0.03 + 0.12 * math.sin(a0), 0.03 + 0.12 * math.sin(a1), "m_dome", n=16,
                   r_top=max(0.002, 0.16 * math.cos(a1)), cap="m_dome" if i == rings - 1 else "none", bottom=False)
    m.box(-0.03, 0.03, 0.14, 0.03, 0.08, 0.2, "m_white")
    m.box(-0.06, 0.026, 0.2, 0.06, 0.035, 0.224, "m_glow_green")
    return m


def tablet():
    m = Model("Tablet")
    m.box(-0.125, 0, -0.09, 0.125, 0.009, 0.09, "m_dark", faces={"+y": None})
    m.picture_up("m_scr_side_right", 0.24, 0.17, 0, 0.0092, 0)
    return m


def credenza():
    m = Model("Credenza")   # back against the wall (z = 0)
    m.box(-1.1, 0.06, 0.0, 1.1, 0.78, 0.5, "m_white_gloss", faces={"+z": None}, tile=0.5)
    m.quad("m_credenza", [(1.1, 0.06, 0.5), (-1.1, 0.06, 0.5), (-1.1, 0.78, 0.5), (1.1, 0.78, 0.5)], (0, 0, 1),
           [(0, 0), (2, 0), (2, 1), (0, 1)])
    m.box(-1.08, 0.0, 0.03, 1.08, 0.06, 0.45, "m_dark")
    m.box(-1.08, 0.0, 0.45, 1.08, 0.02, 0.455, "m_glow_purple")
    return m


def coffee_machine():
    m = Model("CoffeeMachine")
    m.box(-0.18, 0, -0.2, 0.18, 0.48, 0.2, "m_dark", faces={"+z": "m_coffee"}, stretch=True)
    m.box(-0.18, 0.48, -0.2, 0.18, 0.52, 0.2, "m_metal")
    return m


def printer():
    m = Model("Printer")
    m.box(-0.23, 0, -0.19, 0.23, 0.30, 0.19, "m_white", faces={"+z": "m_printer"}, stretch=True)
    m.box(-0.16, 0.30, -0.12, 0.16, 0.31, 0.1, "m_paper")
    m.box(-0.15, 0.12, 0.19, 0.15, 0.13, 0.30, "m_dark")
    return m


def couch():
    m = Model("Couch")   # back against the wall (z = 0), seat faces +Z
    W = 3.0
    m.box(-W / 2 + 0.08, 0.0, 0.06, W / 2 - 0.08, 0.12, 0.86, "m_black")                       # recessed plinth
    m.box(-W / 2 + 0.08, 0.02, 0.86, W / 2 - 0.08, 0.06, 0.87, "m_glow_cyan")                   # underglow
    m.box(-W / 2, 0.12, 0.0, W / 2, 0.42, 0.95, "m_fabric_purple", faces={"-z": None})
    m.box(-W / 2, 0.42, 0.0, W / 2, 0.92, 0.24, "m_fabric_purple", faces={"-z": None})
    m.box(-W / 2 - 0.006, 0.912, 0.0, W / 2 + 0.006, 0.936, 0.246, "m_glow_purple", faces={"-z": None})   # glowing cap
    for sx in (-1, 1):
        x0, x1 = (W / 2 - 0.22, W / 2 + 0.008) if sx > 0 else (-W / 2 - 0.008, -W / 2 + 0.22)
        m.box(x0, 0.40, 0.0, x1, 0.64, 0.958, "m_fabric_dark", faces={"-z": None})
    seg = (W - 0.44) / 3
    for i in range(3):
        x0 = -W / 2 + 0.22 + i * seg
        m.box(x0 + 0.01, 0.42, 0.24, x0 + seg - 0.01, 0.52, 0.93, "m_fabric_dark")
        m.box(x0 + 0.02, 0.52, 0.24, x0 + seg - 0.02, 0.86, 0.38, "m_fabric_purple")
    m.box(W / 2 - 0.60, 0.52, 0.38, W / 2 - 0.27, 0.84, 0.50, "m_pillow_green", stretch=True)
    m.box(-W / 2 + 0.27, 0.52, 0.38, -W / 2 + 0.60, 0.84, 0.50, "m_pillow_blue", stretch=True)
    return m


def plush():
    """Mini teal twin-tail plush (hidden easter egg). ~0.24 m tall."""
    m = Model("MiniPlush")
    k = 0.66
    B = lambda x0, y0, z0, x1, y1, z1, mat, **kw: m.box(x0 * k, y0 * k, z0 * k, x1 * k, y1 * k, z1 * k, mat, **kw)  # noqa: E731
    B(-0.07, 0, -0.06, 0.07, 0.03, 0.06, "m_plush_dark")
    B(-0.08, 0.03, -0.06, 0.08, 0.15, 0.06, "m_plush_outfit")
    B(-0.087, 0.021, -0.067, 0.087, 0.065, 0.067, "m_plush_dark")             # skirt band
    B(-0.025, 0.10, 0.06, 0.025, 0.145, 0.07, "m_plush_trim")                 # tie
    for sx in (-1, 1):
        B(min(sx * 0.08, sx * 0.11), 0.06, -0.025, max(sx * 0.08, sx * 0.11), 0.14, 0.025, "m_plush_skin")
    B(-0.1, 0.15, -0.09, 0.1, 0.33, 0.09, "m_plush_skin", faces={"+z": None})
    m.quad("m_plush_face", [(0.1 * k, 0.15 * k, 0.09 * k), (-0.1 * k, 0.15 * k, 0.09 * k), (-0.1 * k, 0.33 * k, 0.09 * k),
                            (0.1 * k, 0.33 * k, 0.09 * k)], (0, 0, 1))
    B(-0.114, 0.29, -0.108, 0.114, 0.35, 0.104, "m_plush_hair")               # top of the hair
    B(-0.108, 0.16, -0.102, 0.108, 0.292, -0.085, "m_plush_hair")             # back of the hair
    B(-0.106, 0.235, 0.07, -0.055, 0.30, 0.098, "m_plush_hair")               # side bangs
    B(0.055, 0.235, 0.07, 0.106, 0.30, 0.098, "m_plush_hair")
    for sx in (-1, 1):
        x = sx * 0.13
        B(x - 0.02, 0.297, -0.03, x + 0.02, 0.343, 0.03, "m_plush_dark")      # hair ties
        B(x - 0.03, 0.02, -0.035, x + 0.03, 0.30, 0.035, "m_plush_hair")    # long straight twintails
        B(x - 0.036, 0.014, -0.041, x + 0.036, 0.05, 0.041, "m_plush_hair_dark")
    return m


def plant():
    m = Model("Plant")
    m.cylinder(0, 0, 0.22, 0, 0.45, "m_dark", n=12)
    m.cylinder(0, 0, 0.225, 0.40, 0.42, "m_glow_purple", n=12, cap="none", bottom=False)
    for x, y, z, s in [(0, 0.62, 0, 0.36), (-0.12, 0.9, 0.08, 0.22), (0.14, 0.86, -0.1, 0.24), (0.02, 1.1, -0.02, 0.18)]:
        m.box(x - s / 2, y - s / 2, z - s / 2, x + s / 2, y + s / 2, z + s / 2, "m_leaf")
    return m


def rug():
    m = Model("Rug")
    m.box(-1.35, 0, -0.55, 1.35, 0.008, 0.55, "m_rug", faces={"+y": None})
    m.picture_up("m_rug", 2.7, 1.1, 0, 0.008, 0)
    return m


def trash_bin():
    m = Model("TrashBin")
    m.cylinder(0, 0, 0.17, 0, 0.55, "m_metal", n=14, cap="m_black")
    m.cylinder(0, 0, 0.176, 0.46, 0.49, "m_glow_green", n=14, cap="none", bottom=False)
    return m


def news_tv():
    m = Model("NewsTV")
    m.box(-0.83, -0.48, 0, 0.83, 0.48, 0.06, "m_dark")
    m.picture("m_scr_news_00", 1.6, 0.9, 0, 0, 0.065)
    m.box(-0.3, -0.50, 0.02, 0.3, -0.48, 0.05, "m_glow_purple")
    return m


def weather_panel():
    m = Model("WeatherPanel")
    m.box(-0.52, -0.32, 0, 0.52, 0.32, 0.05, "m_dark")
    m.picture("m_scr_weather_00", 1.0, 0.6, 0, 0, 0.055)
    return m


def clock_panel(name, mat):
    m = Model(name)
    m.box(-0.37, -0.21, 0, 0.37, 0.21, 0.05, "m_dark")
    m.picture(mat, 0.70, 0.38, 0, 0, 0.055)
    return m


def logo_plaque():
    m = Model("TeamLogo")
    m.box(-0.70, -0.70, 0, 0.70, 0.70, 0.012, "m_glow_purple")
    m.box(-0.65, -0.65, 0.012, 0.65, 0.65, 0.05, "m_black")
    m.picture("m_logo", 1.28, 1.28, 0, 0, 0.055)
    return m


def flag_pole(name, mat):
    """Indoor flag. Pole at the origin, flag hangs on the viewer's right with the hoist on the left
    (u = 0 at the pole), so the canton/insignia reads correctly from the front (+Z)."""
    m = Model(name)
    m.cylinder(0, 0, 0.2, 0, 0.05, "m_black", n=14)
    m.cylinder(0, 0, 0.018, 0.05, 2.45, "m_gold", n=8)
    m.cylinder(0, 0, 0.035, 2.45, 2.50, "m_gold", n=8)
    m.box(-0.012, 2.50, -0.012, 0.012, 2.58, 0.012, "m_gold")
    m.box(-0.98, 2.26, -0.008, 0.0, 2.28, 0.008, "m_gold")       # cross bar
    W, H, top = 0.95, 0.52, 2.255
    n = 6
    for i in range(n):
        xa, xb = -0.02 - W * i / n, -0.02 - W * (i + 1) / n
        za, zb = 0.03 * math.sin(i * 1.4), 0.03 * math.sin((i + 1) * 1.4)
        ua, ub = i / n, (i + 1) / n
        pts = [(xa, top - H, za), (xb, top - H, zb), (xb, top, zb), (xa, top, za)]
        m.quad(mat, pts, (0, 0, 1), [(ua, 0), (ub, 0), (ub, 1), (ua, 1)])
        pts_b = [(xb, top - H, zb), (xa, top - H, za), (xa, top, za), (xb, top, zb)]
        m.quad(mat, pts_b, (0, 0, -1), [(ub, 0), (ua, 0), (ua, 1), (ub, 1)])
    return m


def emergency_phone():
    m = Model("EmergencyPhone")
    m.box(-0.12, -0.18, 0, 0.12, 0.18, 0.08, "m_red", faces={"+z": "m_phone"}, stretch=True)
    m.box(-0.10, -0.06, 0.08, -0.05, 0.14, 0.12, "m_black")
    m.box(-0.20, 0.24, 0, 0.20, 0.34, 0.02, "m_red")
    m.picture("m_phone_sign", 0.38, 0.095, 0, 0.29, 0.025)
    m.box(-0.04, 0.36, 0, 0.04, 0.42, 0.05, "m_glow_red")
    return m


def wall_box(name, w, h, d, mat, body="m_white"):
    m = Model(name)
    m.box(-w / 2, -h / 2, 0, w / 2, h / 2, d, body, faces={"+z": None})
    m.picture(mat, w, h, 0, 0, d)
    return m


def downlight():
    m = Model("Downlight")   # origin on the ceiling surface
    m.cylinder(0, 0, 0.13, -0.035, 0.0, "m_white", n=16, bottom=False, cap="none")
    disc_down(m, 0, 0, 0.13, -0.035, "m_glow_warm", n=16)
    return m


def ceiling_vent():
    m = Model("CeilingVent")
    m.box(-0.3, -0.04, -0.3, 0.3, 0.0, 0.3, "m_white", faces={"-y": "m_vent"}, stretch=True)
    return m


def led_cove():
    """Purple LED cove strip around the ceiling, in room coordinates (place at the room origin)."""
    m = Model("LedCove")
    y0, y1, t = 4.46, 4.49, 0.03
    m.box(0.01, y0, 0.01, ROOM_W - 0.01, y1, 0.01 + t, "m_glow_purple")
    m.box(0.01, y0, ROOM_D - 0.01 - t, ROOM_W - 0.01, y1, ROOM_D - 0.01, "m_glow_purple")
    m.box(0.01, y0, 0.01 + t, 0.01 + t, y1, ROOM_D - 0.01 - t, "m_glow_purple")
    m.box(ROOM_W - 0.01 - t, y0, 0.01 + t, ROOM_W - 0.01, y1, ROOM_D - 0.01 - t, "m_glow_purple")
    # second, blue strip at chair-rail height along the north (plans) wall
    m.box(2.2, 0.98, ROOM_D - 0.02, 6.0, 1.0, ROOM_D - 0.005, "m_glow_blue")
    return m


SLIDE = DOOR_HI - DOOR_LO + 0.04   # door travel


def door_header():
    """Track/header for the sliding door, room coordinates (place at the room origin)."""
    m = Model("SecurityDoorHeader")
    z0 = DOOR_LO - SLIDE - 0.08
    m.box(0.0, DOOR_H + 0.02, z0, 0.15, DOOR_H + 0.22, ROOM_D, "m_metal")
    m.box(0.146, DOOR_H + 0.10, DOOR_LO, 0.155, DOOR_H + 0.13, DOOR_HI, "m_glow_green")
    return m


def door_leaf():
    m = Model("SecurityDoorLeaf")   # front (+Z) = room side, back = corridor side; slides along +X
    w = DOOR_HI - DOOR_LO + 0.06
    h = DOOR_H + 0.02
    m.box(-w / 2, 0, 0, w / 2, h, 0.05, "m_metal", faces={"+z": None, "-z": None})
    m.picture("m_door_in", w, h, 0, h / 2, 0.05)
    m.picture_back("m_door_out", w, h, 0, h / 2, 0.0)
    m.box(w / 2 - 0.05, 0.9, 0.05, w / 2 - 0.03, 1.4, 0.07, "m_chrome")       # pull handle (room side)
    return m


def build_models(n_news, n_weather):
    models = [
        horseshoe_desk(), side_monitor("SideMonitor_L", "m_scr_side_left", "m_sticky_yellow"),
        side_monitor("SideMonitor_R", "m_scr_side_right"), keyboard(), mouse(), charging_pad(), headset_stand(),
        red_button_base(), red_button_cap(), clipboard(), logbook(), pen_cup(), sticky_notes(),
        mug("Mug_Purple", "m_mug_purple"), mug("Mug_White", "m_mug_white"), desk_lamp(),
        desk_chair(), office_chair(), round_glass_table(), white_table(), rolled_plans(), habitat_model(), tablet(),
        credenza(), coffee_machine(), printer(), couch(), plush(), plant(), rug(), trash_bin(),
        news_tv(), weather_panel(), clock_panel("Clock_Earth", "m_scr_clock_earth"),
        clock_panel("Clock_Lunar", "m_scr_clock_lunar"), logo_plaque(),
        framed("Plan_Facility", 1.40, 0.93, "m_plan_facility"), framed("Plan_Habitat", 1.40, 0.93, "m_plan_habitat"),
        flag_pole("Flag_US", "m_flag_us"), flag_pole("Flag_NASA", "m_flag_nasa"),
        emergency_phone(), wall_box("FirstAidKit", 0.40, 0.40, 0.14, "m_firstaid"),
        wall_box("AEDCabinet", 0.40, 0.50, 0.16, "m_aed", body="m_white"),
        wall_box("Thermostat", 0.10, 0.12, 0.025, "m_scr_thermostat"), wall_box("LightSwitch", 0.08, 0.12, 0.012, "m_switch"),
        wall_box("BadgeReader", 0.09, 0.14, 0.03, "m_scr_badge", body="m_dark"),
        wall_box("WallVent", 0.60, 0.30, 0.03, "m_vent_wall"),
        downlight(), ceiling_vent(), led_cove(), door_header(), door_leaf(),
    ]
    out = {}
    for m in models:
        m.write(os.path.join(MODEL_DIR, m.name + ".obj"))
        out[m.name] = m
    return out


def write_mtl():
    lines = []
    for mat, tex in sorted(MATERIALS.items()):
        lines += ["newmtl " + mat, "Ka 1 1 1", "Kd 1 1 1", "Ks 0 0 0", "map_Kd ../Textures/%s.png" % tex, ""]
    with open(os.path.join(MODEL_DIR, MTL_NAME), "w") as fh:
        fh.write("\n".join(lines))


# ------------------------------------------------------------------ layout (room frame)

FACE_N, FACE_E, FACE_S, FACE_W = 0, 90, 180, 270   # front toward +Z, +X (exterior wall), -Z, -X (door wall)
DESK_C = (EXISTING_MONITOR[0] - 1.17, EXISTING_MONITOR[2])


def P(name, model, x, y, z, rot=0, kind="floor", group="Misc", collide=None):
    if collide is None:
        collide = kind == "floor"
    return dict(name=name, model=model, x=round(x, 3), y=round(y, 3), z=round(z, 3), rot=round(rot, 2) % 360,
                kind=kind, group=group, collide=collide)


def on_wall(name, model, wall, along, y, group, inset=0.0, kind="wall", collide=False):
    if wall == "S":
        return P(name, model, along, y, inset, FACE_N, kind, group, collide)
    if wall == "N":
        return P(name, model, along, y, ROOM_D - inset, FACE_S, kind, group, collide)
    if wall == "E":
        return P(name, model, inset, y, along, FACE_E, kind, group, collide)
    return P(name, model, ROOM_W - inset, y, along, FACE_W, kind, group, collide)


def on_desk(name, model, theta, r, group="Desk", y_extra=0.0, face_in=True, yaw_offset=0.0):
    t = math.radians(theta)
    x, z = DESK_C[0] + r * math.cos(t), DESK_C[1] + r * math.sin(t)
    yaw = math.degrees(math.atan2(-math.cos(t), -math.sin(t))) if face_in else 0.0
    return P(name, model, x, DESK_TOP + y_extra, z, yaw + yaw_offset, "desk", group, False)


def layout():
    cx, cz = DESK_C
    E = []
    # ---- desk (built around the team's existing monitor) ----
    E.append(P("HorseshoeDesk", "HorseshoeDesk", cx, 0, cz, 0, "floor", "Desk"))
    E.append(on_desk("SideMonitor_L", "SideMonitor_L", 48, 1.12))
    E.append(on_desk("SideMonitor_R", "SideMonitor_R", -48, 1.12))
    E.append(on_desk("Keyboard", "Keyboard", 0, 0.91))
    E.append(on_desk("Mouse", "Mouse", -26, 0.92))
    E.append(on_desk("CoffeeMug", "Mug_Purple", -44, 0.88))
    E.append(on_desk("StickyNotes", "StickyNotes", 62, 0.96))
    E.append(on_desk("RedButton", "RedButtonBase", 74, 1.10))
    E.append(on_desk("Logbook", "Logbook", 92, 1.13))
    E.append(on_desk("PenCup", "PenCup", 104, 1.22))
    E.append(on_desk("ChargingPad", "ChargingPad", -63, 1.02))
    E.append(on_desk("HeadsetStand", "HeadsetStand", -80, 1.14))
    E.append(on_desk("Clipboard", "Clipboard", -97, 1.12))
    E.append(on_desk("DeskLamp", "DeskLamp", -30, 1.33))
    E.append(P("DeskChair", "DeskChair", cx - 0.12, 0, cz, FACE_E, "floor", "Desk"))
    # ---- meeting nook: round glass table, four chairs, news screen ----
    tx, tz = 2.75, 1.85
    E.append(P("RoundGlassTable", "RoundGlassTable", tx, 0, tz, 0, "floor", "MeetingNook"))
    for i, (dx, dz, rot) in enumerate([(-0.95, 0, FACE_E), (0.95, 0, FACE_W), (0, -0.95, FACE_N), (0, 0.95, FACE_S)]):
        E.append(P("OfficeChair%d" % (i + 1), "OfficeChair", tx + dx, 0, tz + dz, rot, "floor", "MeetingNook"))
    E.append(on_wall("NewsTV", "NewsTV", "S", tx, 1.85, "Screens"))
    # ---- work table (large white table) with plans, habitat model, tablet; weather screen above ----
    wx, wz = 9.80, 1.05
    E.append(P("WhiteTable", "WhiteTable", wx, 0, wz, 0, "floor", "WorkTable"))
    E.append(P("RolledPlans", "RolledPlans", wx - 0.65, 0.76, wz, 90, "desk", "WorkTable"))
    E.append(P("HabitatModel", "HabitatModel", wx + 0.55, 0.76, wz - 0.05, 0, "desk", "WorkTable"))
    E.append(P("Tablet", "Tablet", wx - 0.05, 0.76, wz + 0.2, 0, "desk", "WorkTable"))
    E.append(on_wall("WeatherPanel", "WeatherPanel", "S", wx, 1.75, "Screens"))
    # ---- coffee + printer station on the door wall ----
    E.append(on_wall("Credenza", "Credenza", "E", 1.25, 0, "CoffeeStation", kind="floor", collide=True))
    E.append(P("CoffeeMachine", "CoffeeMachine", 0.27, 0.78, 0.60, FACE_E, "desk", "CoffeeStation"))
    E.append(P("CoffeeMug2", "Mug_White", 0.28, 0.78, 1.00, FACE_E, "desk", "CoffeeStation"))
    E.append(P("Printer", "Printer", 0.25, 0.78, 1.85, FACE_E, "desk", "CoffeeStation"))
    E.append(P("TrashBin", "TrashBin", 5.15, 0, 2.90, 0, "floor", "Desk"))
    # ---- lounge on the left wall: couch, rug, architectural plans ----
    E.append(on_wall("Couch", "Couch", "N", 3.95, 0, "Lounge", kind="floor", collide=True))
    E.append(P("Rug", "Rug", 3.95, 0, 8.05, 0, "floor", "Lounge", collide=False))
    E.append(on_wall("Plan_Facility", "Plan_Facility", "N", 3.10, 1.85, "Walls"))
    E.append(on_wall("Plan_Habitat", "Plan_Habitat", "N", 4.80, 1.85, "Walls"))
    E.append(P("Plant_Couch", "Plant", 5.90, 0, 9.20, 0, "floor", "Lounge"))
    E.append(P("Plant_Corner", "Plant", 10.75, 0, 9.20, 0, "floor", "Lounge"))
    # ---- exterior wall facing the desk: team logo, clocks, flags ----
    E.append(on_wall("TeamLogo", "TeamLogo", "W", 5.25, 2.15, "Walls"))
    E.append(on_wall("Clock_Earth", "Clock_Earth", "W", 5.62, 3.30, "Walls"))
    E.append(on_wall("Clock_Lunar", "Clock_Lunar", "W", 4.88, 3.30, "Walls"))
    E.append(P("Flag_US", "Flag_US", 10.90, 0, 3.45, FACE_W, "floor", "Walls"))
    E.append(P("Flag_NASA", "Flag_NASA", 10.90, 0, 7.05, FACE_W, "floor", "Walls"))
    # ---- door wall + left wall near the door: safety and controls ----
    E.append(on_wall("AEDCabinet", "AEDCabinet", "E", 4.85, 1.35, "Safety"))
    E.append(on_wall("FirstAidKit", "FirstAidKit", "E", 5.40, 1.45, "Safety"))
    E.append(on_wall("EmergencyPhone", "EmergencyPhone", "N", 1.62, 1.25, "Safety"))
    E.append(on_wall("BadgeReader_Inside", "BadgeReader", "N", 0.36, 1.20, "Door", collide=True))
    E.append(P("BadgeReader_Corridor", "BadgeReader", -WALL_T, 1.20, 7.22, FACE_W, "wall", "Door", True))
    E.append(on_wall("LightSwitch", "LightSwitch", "N", 0.68, 1.20, "Lighting", collide=True))
    E.append(on_wall("Thermostat", "Thermostat", "N", 1.00, 1.45, "HVAC"))
    E.append(on_wall("ReturnVent", "WallVent", "E", 1.25, 3.80, "HVAC"))
    E.append(P("CeilingVent1", "CeilingVent", 4.40, ROOM_H, 4.90, 0, "ceiling", "HVAC"))
    E.append(P("CeilingVent2", "CeilingVent", 8.90, ROOM_H, 5.00, 0, "ceiling", "HVAC"))
    # ---- lighting ----
    E.append(P("LedCove", "LedCove", 0, 0, 0, 0, "room", "Lighting"))
    for i, (x, z) in enumerate(DOWNLIGHTS):
        E.append(P("Downlight%d" % (i + 1), "Downlight", x, ROOM_H, z, 0, "ceiling", "Lighting"))
    # ---- door hardware (the leaf itself is placed by the builder) ----
    E.append(P("DoorHeader", "SecurityDoorHeader", 0, 0, 0, 0, "room", "Door"))
    # ---- easter egg: sitting on top of the door header, looking into the room ----
    E.append(P("MiniPlush", "MiniPlush", 0.075, DOOR_H + 0.22, 9.40, FACE_E, "desk", "Door"))
    return E


DOWNLIGHTS = [(6.45, 4.38), (2.75, 1.85), (3.95, 8.25), (9.80, 1.05), (8.40, 7.70)]
# (name, type, x, y, z, colour, intensity, range, spot angle). Dim by default; the light switch cycles modes.
LIGHTS = [
    ("Spot_Desk", "Spot", 6.45, ROOM_H - 0.05, 4.38, (1.0, 0.86, 0.70), 2.2, 6.0, 95),
    ("Spot_Table", "Spot", 2.75, ROOM_H - 0.05, 1.85, (1.0, 0.86, 0.70), 1.8, 6.0, 95),
    ("Spot_Couch", "Spot", 3.95, ROOM_H - 0.05, 8.25, (1.0, 0.86, 0.70), 1.6, 6.0, 95),
    ("Spot_WorkTable", "Spot", 9.80, ROOM_H - 0.05, 1.05, (1.0, 0.86, 0.70), 1.8, 6.0, 95),
    ("Spot_Entry", "Spot", 8.40, ROOM_H - 0.05, 7.70, (1.0, 0.86, 0.70), 1.4, 6.0, 95),
    ("LedWash_Couch", "Point", 3.95, 0.35, 8.50, (0.55, 0.23, 0.86), 1.2, 3.0, 0),
    ("LedWash_Desk", "Point", 6.45, 0.25, 4.38, (0.11, 0.32, 0.87), 1.0, 2.6, 0),
    ("LedWash_Cove", "Point", 5.60, 4.20, 4.70, (0.55, 0.23, 0.86), 0.8, 7.0, 0),
    # fill lights: only on in Bright mode (OfficeLights)
    ("Fill_West", "Point", 3.30, 3.70, 4.80, (0.96, 0.98, 1.0), 2.6, 9.0, 0),
    ("Fill_East", "Point", 8.30, 3.70, 4.80, (0.96, 0.98, 1.0), 2.6, 9.0, 0),
]
DESK_LAMP_LIGHT = (0.0, 0.29, 0.28)    # in the DeskLamp's own frame


# ------------------------------------------------------------------ checks

def rot_xz(lx, lz, rot):
    th = math.radians(rot)
    return lx * math.cos(th) + lz * math.sin(th), -lx * math.sin(th) + lz * math.cos(th)


def corners(m, e):
    out = []
    for lx, lz in [(m.lo[0], m.lo[2]), (m.hi[0], m.lo[2]), (m.hi[0], m.hi[2]), (m.lo[0], m.hi[2])]:
        dx, dz = rot_xz(lx, lz, e["rot"])
        out.append((e["x"] + dx, e["z"] + dz))
    return out


def footprint(m, e):
    pts = corners(m, e)
    return (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))


def poly_overlap(a, b, pad=0.0):
    """Separating-axis test for two convex quads (lists of (x, z))."""
    for poly in (a, b):
        for i in range(len(poly)):
            x0, z0 = poly[i]
            x1, z1 = poly[(i + 1) % len(poly)]
            nx, nz = z1 - z0, x0 - x1
            ln = math.hypot(nx, nz) or 1
            nx, nz = nx / ln, nz / ln
            pa = [p[0] * nx + p[1] * nz for p in a]
            pb = [p[0] * nx + p[1] * nz for p in b]
            if max(pa) <= min(pb) + pad or max(pb) <= min(pa) + pad:
                return False
    return True


def overlap(a, b, pad=0.0):
    return a[0] < b[2] - pad and b[0] < a[2] - pad and a[1] < b[3] - pad and b[1] < a[3] - pad


def read_obj_as_unity(path):
    V, VT, tris, mat = [], [], {}, None
    for line in open(path):
        if line.startswith("v "):
            x, y, z = map(float, line.split()[1:4])
            V.append((-x, y, z))
        elif line.startswith("vt "):
            VT.append(tuple(map(float, line.split()[1:3])))
        elif line.startswith("usemtl"):
            mat = line.split()[1]
        elif line.startswith("f "):
            ids = [t.split("/") for t in line.split()[1:]]
            tris.setdefault(mat, []).append(([V[int(i[0]) - 1] for i in ids][::-1], [VT[int(i[1]) - 1] for i in ids][::-1]))
    return tris


def picture_reads(model_name, mat, facing=1):
    """True if, after Unity's import, the picture faces +Z (or -Z) and reads left-to-right / bottom-to-top."""
    for pts, uvs in read_obj_as_unity(os.path.join(MODEL_DIR, model_name + ".obj"))[mat]:
        if abs(pts[0][2] - pts[1][2]) > 1e-6 or abs(pts[0][2] - pts[2][2]) > 1e-6:
            continue
        (x0, y0, _), (x1, y1, _), (x2, y2, _) = pts
        (u0, v0), (u1, v1), (u2, v2) = uvs
        det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(det) < 1e-9:
            continue
        du_dx = ((u1 - u0) * (y2 - y0) - (u2 - u0) * (y1 - y0)) / det
        dv_dy = ((v2 - v0) * (x1 - x0) - (v1 - v0) * (x2 - x0)) / det
        # Unity: front face is clockwise seen from the viewer -> (b-a)x(c-a) points away from the viewer
        cr_z = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)
        if facing > 0:
            return du_dx < 0 and dv_dy > 0 and cr_z > 0     # viewer at +Z has -X on the right
        return du_dx > 0 and dv_dy > 0 and cr_z < 0         # viewer at -Z has +X on the right
    return False


def top_reads(model_name, mat):
    """Desk-top pictures: facing +Y, top of the image away from a viewer standing at +Z."""
    flat = [(pts, uvs) for pts, uvs in read_obj_as_unity(os.path.join(MODEL_DIR, model_name + ".obj"))[mat]
            if max(p[1] for p in pts) - min(p[1] for p in pts) < 1e-6]
    pts, uvs = max(flat, key=lambda t: t[0][0][1])
    (x0, _, z0), (x1, _, z1), (x2, _, z2) = pts
    (u0, v0), (u1, v1), (u2, v2) = uvs
    det = (x1 - x0) * (z2 - z0) - (x2 - x0) * (z1 - z0)
    if abs(det) < 1e-12:
        return False
    du_dx = ((u1 - u0) * (z2 - z0) - (u2 - u0) * (z1 - z0)) / det
    dv_dz = ((v2 - v0) * (x1 - x0) - (v1 - v0) * (x2 - x0)) / det
    ny = (z1 - z0) * (x2 - x0) - (x1 - x0) * (z2 - z0)
    return du_dx < 0 and dv_dz < 0 and ny > 0


PICTURES = {("NewsTV", "m_scr_news_00", 1), ("WeatherPanel", "m_scr_weather_00", 1), ("Clock_Earth", "m_scr_clock_earth", 1),
            ("Clock_Lunar", "m_scr_clock_lunar", 1), ("TeamLogo", "m_logo", 1), ("Plan_Facility", "m_plan_facility", 1),
            ("Plan_Habitat", "m_plan_habitat", 1), ("SideMonitor_L", "m_scr_side_left", 1),
            ("SideMonitor_R", "m_scr_side_right", 1), ("EmergencyPhone", "m_phone_sign", 1), ("AEDCabinet", "m_aed", 1),
            ("Thermostat", "m_scr_thermostat", 1), ("BadgeReader", "m_scr_badge", 1), ("RedButtonBase", "m_button_label", 1),
            ("SecurityDoorLeaf", "m_door_in", 1), ("SecurityDoorLeaf", "m_door_out", -1)}
TOPS = {("Keyboard", "m_keyboard"), ("Clipboard", "m_clipboard_paper"), ("Logbook", "m_logbook"), ("Tablet", "m_scr_side_right"),
        ("ChargingPad", "m_scr_phone")}


def check(entries, models):
    probs = []
    by = {e["name"]: e for e in entries}
    fp = {e["name"]: footprint(models[e["model"]], e) for e in entries}
    cx, cz = DESK_C
    floor = [e for e in entries if e["kind"] == "floor" and e["collide"] and e["name"] != "HorseshoeDesk"]
    # 1. floor furniture: no overlaps (chairs may tuck under their own table)
    for i, a in enumerate(floor):
        for b in floor[i + 1:]:
            names = a["name"] + b["name"]
            if "Chair" in names and ("Table" in names or "Desk" in names):
                continue
            if overlap(fp[a["name"]], fp[b["name"]], 0.01):
                probs.append("overlap %s / %s" % (a["name"], b["name"]))
    # 2. floor furniture clear of the desk ring (except the desk chair in the middle)
    for e in floor:
        if e["name"] == "DeskChair":
            continue
        for (x, z) in corners(models[e["model"]], e):
            if math.hypot(x - cx, z - cz) < DESK_R1 + 0.05:
                probs.append("%s touches the desk" % e["name"])
                break
    # 3. inside the room
    for e in entries:
        if e["kind"] in ("room",) or e["name"] == "BadgeReader_Corridor":
            continue
        x0, z0, x1, z1 = fp[e["name"]]
        if x0 < -0.001 or z0 < -0.001 or x1 > ROOM_W + 0.001 or z1 > ROOM_D + 0.001:
            probs.append("%s outside the room %s" % (e["name"], [round(v, 2) for v in fp[e["name"]]]))
    # 4. spawn and the door-to-spawn walkway stay clear
    for e in floor:
        x0, z0, x1, z1 = fp[e["name"]]
        dx = max(x0 - SPAWN[0], 0, SPAWN[0] - x1)
        dz = max(z0 - SPAWN[1], 0, SPAWN[1] - z1)
        if math.hypot(dx, dz) < 1.0:
            probs.append("%s within 1 m of the player spawn" % e["name"])
        if overlap(fp[e["name"]], (0.0, 6.95, 9.0, 8.45)):
            probs.append("%s blocks the walkway" % e["name"])
    # 5. sliding door pocket and the wall computer
    for e in entries:
        x0, z0, x1, z1 = fp[e["name"]]
        if e["kind"] in ("room", "ceiling") or e["name"].startswith("BadgeReader_Corridor"):
            continue
        y0, y1 = e["y"] + models[e["model"]].lo[1], e["y"] + models[e["model"]].hi[1]
        if overlap((x0, z0, x1, z1), (0.0, DOOR_LO - SLIDE - 0.1, 0.25, ROOM_D)) and y0 < DOOR_H + 0.25:
            if e["name"] not in ("MiniPlush",):
                probs.append("%s in the sliding door's path" % e["name"])
        wx, wz0, wz1, wy0, wy1 = WALL_COMPUTER
        if overlap((x0, z0, x1, z1), (0.0, wz0, 0.4, wz1)) and y0 < wy1 and y1 > wy0:
            probs.append("%s covers the wall computer" % e["name"])
    # 6. wall items clear of windows
    for e in entries:
        if e["kind"] != "wall":
            continue
        x0, z0, x1, z1 = fp[e["name"]]
        y0, y1 = e["y"] + models[e["model"]].lo[1], e["y"] + models[e["model"]].hi[1]
        for w in WINDOWS:
            if w["wall"] == "W" and x1 > ROOM_W - 0.3 and z0 < w["hi"] and z1 > w["lo"] and y0 < w["y1"] and y1 > w["y0"]:
                probs.append("%s covers a window" % e["name"])
            if w["wall"] == "S" and z0 < 0.3 and x0 < w["hi"] and x1 > w["lo"] and y0 < w["y1"] and y1 > w["y0"]:
                probs.append("%s covers a window" % e["name"])
    # 7. desk items: on the desk top, off the existing monitor, not on each other
    mx, my, mz = EXISTING_MONITOR
    mon = (mx - EXISTING_MONITOR_HALF[0], mz - EXISTING_MONITOR_HALF[1], mx + EXISTING_MONITOR_HALF[0], mz + EXISTING_MONITOR_HALF[1])
    desk_items = [e for e in entries if e["group"] == "Desk" and e["kind"] == "desk"]
    for e in desk_items:
        for (x, z) in corners(models[e["model"]], e):
            r = math.hypot(x - cx, z - cz)
            th = math.degrees(math.atan2(z - cz, x - cx))
            if not (DESK_R0 + 0.005 < r < DESK_R1 - 0.005) or abs(th) > DESK_SPAN - 0.5:
                probs.append("%s hangs off the desk (r %.2f, %.0f deg)" % (e["name"], r, th))
                break
        mon_poly = [(mon[0], mon[1]), (mon[2], mon[1]), (mon[2], mon[3]), (mon[0], mon[3])]
        if poly_overlap(corners(models[e["model"]], e), mon_poly) and e["name"] != "DeskLamp":
            probs.append("%s on top of the existing monitor" % e["name"])
    for i, a in enumerate(desk_items):
        for b in desk_items[i + 1:]:
            if poly_overlap(corners(models[a["model"]], a), corners(models[b["model"]], b), 0.005) and "DeskLamp" not in (a["name"], b["name"]):
                probs.append("desk overlap %s / %s" % (a["name"], b["name"]))
    # monitor sits on the desk top
    r_back = math.hypot(mx + EXISTING_MONITOR_HALF[0] - cx, EXISTING_MONITOR_HALF[1])
    if not (DESK_R0 < mx - EXISTING_MONITOR_HALF[0] - cx and r_back < DESK_R1):
        probs.append("existing monitor not fully on the desk")
    return probs


def check_pictures():
    bad = [p[:2] for p in PICTURES if not picture_reads(*p)]
    bad += [t for t in TOPS if not top_reads(*t)]
    return bad


# ------------------------------------------------------------------ 3D clash check (z-fighting + clipping)

SHELL_PATH = os.path.join(SRC_DIR, "office_shell.json")   # facility triangles around the office (room frame)
CLASH_GAP = 0.003      # same-facing surfaces closer than this flicker (z-fighting)
CLIP_EPS = 0.0005      # how far an edge must poke through another prop's face to count as clipping


def facility_shell(obj_path):
    """Cut the office walls, windows and door frame out of the facility OBJ, in room coordinates.
    Unity negates X on import, which also flips the winding, so normals are reversed here to match."""
    V, tris = [], []
    for line in open(obj_path):
        if line.startswith("v "):
            x, y, z = map(float, line.split()[1:4])
            V.append((-x + OBJ_DOOR_WALL_X, y - OBJ_FLOOR_Y, z - OBJ_SOUTH_Z))
        elif line.startswith("f "):
            ids = [int(t.split("/")[0]) - 1 for t in line.split()[1:]]
            for i in range(1, len(ids) - 1):
                t = [V[ids[0]], V[ids[i + 1]], V[ids[i]]]     # reversed winding
                lo = [min(p[k] for p in t) for k in range(3)]
                hi = [max(p[k] for p in t) for k in range(3)]
                if hi[0] > -0.5 and lo[0] < ROOM_W + 0.5 and hi[2] > -0.5 and lo[2] < ROOM_D + 0.5 and hi[1] > -0.3 and lo[1] < ROOM_H + 0.3:
                    tris.append([[round(c, 4) for c in p] for p in t])
    with open(SHELL_PATH, "w") as fh:
        json.dump(tris, fh)
    return tris


def placed_tris(m, e):
    out = []
    for mat, items in m.groups.items():
        for kind, pts, uvs, n in items:
            for t in ([pts] if kind == "tri" else [[pts[0], pts[1], pts[2]], [pts[0], pts[2], pts[3]]]):
                q = []
                for lx, ly, lz in t:
                    dx, dz = rot_xz(lx, lz, e["rot"])
                    q.append((e["x"] + dx, e["y"] + ly, e["z"] + dz))
                out.append(q)
    return out


def clash_check(entries, models):
    """Every prop triangle against every other one and against the facility shell:
    - ZFIGHT: two surfaces facing the same way, closer than CLASH_GAP and overlapping (flicker in game)
    - CLIP:   an edge of one prop passing through a face of another prop or of the facility.
    The sliding door leaf is tested both closed and fully open. Faces pressed flat against a wall,
    the floor or the ceiling (facing into it) can't be seen and are skipped."""
    import numpy as np
    T, tag = [], []
    for e in entries:
        for t in placed_tris(models[e["model"]], e):
            T.append(t)
            tag.append(e["name"])
    mid = (DOOR_LO + DOOR_HI) / 2
    for name, zc in (("DoorLeaf(closed)", mid), ("DoorLeaf(open)", mid - SLIDE)):
        for t in placed_tris(models["SecurityDoorLeaf"], dict(x=0.03, y=0.0, z=zc, rot=90)):
            T.append(t)
            tag.append(name)
    if os.path.exists(SHELL_PATH):
        for t in json.load(open(SHELL_PATH)):
            T.append(t)
            tag.append("facility")
    T = np.array(T, float)
    tag = np.array(tag)
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    ln = np.linalg.norm(n, axis=1)
    ok = ln > 2e-9
    n = n / np.maximum(ln, 1e-12)[:, None]
    d = (n * T[:, 0]).sum(1)
    # faces flat against the room shell, facing into it
    cen = T.mean(1)
    hidden = np.zeros(len(T), bool)
    for axis, val, sign in ((0, 0.0, -1), (0, ROOM_W, 1), (2, 0.0, -1), (2, ROOM_D, 1), (1, 0.0, -1), (1, ROOM_H, 1)):
        hidden |= (np.abs(T[:, :, axis] - val).max(1) < 0.001) & (n[:, axis] * sign > 0.99)
    hidden &= tag != "facility"
    lo, hi = T.min(1) - CLASH_GAP, T.max(1) + CLASH_GAP

    def sat(a, b):
        for poly in (a, b):
            for i in range(3):
                ex, ey = poly[(i + 1) % 3] - poly[i]
                ax_ = np.array([-ey, ex])
                la = np.linalg.norm(ax_)
                if la < 1e-12:
                    return False
                pa, pb = a @ ax_ / la, b @ ax_ / la
                if pa.max() <= pb.min() + 1e-4 or pb.max() <= pa.min() + 1e-4:
                    return False
        return True

    def pierces(p, q, i):
        sp, sq = p @ n[i] - d[i], q @ n[i] - d[i]
        if not ((sp < -CLIP_EPS and sq > CLIP_EPS) or (sp > CLIP_EPS and sq < -CLIP_EPS)):
            return False
        x = p + (q - p) * (sp / (sp - sq))
        a, b, c = T[i]
        v0, v1, v2 = b - a, c - a, x - a
        d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
        den = d00 * d11 - d01 * d01
        if abs(den) < 1e-18:
            return False
        v = (d11 * d20 - d01 * d21) / den
        w = (d00 * d21 - d01 * d20) / den
        return v > 1e-3 and w > 1e-3 and 1 - v - w > 1e-3

    found = {}
    order = np.argsort(lo[:, 0])
    for a_ in range(len(order)):
        i = order[a_]
        if not ok[i] or hidden[i]:
            continue
        for b_ in range(a_ + 1, len(order)):
            j = order[b_]
            if lo[j, 0] > hi[i, 0]:
                break
            if not ok[j] or hidden[j] or (lo[j] > hi[i]).any() or (lo[i] > hi[j]).any():
                continue
            ti, tj = tag[i], tag[j]
            if ti == tj == "facility" or {ti, tj} == {"DoorLeaf(closed)", "DoorLeaf(open)"}:
                continue
            dot = n[i] @ n[j]
            if dot > 0.9999:
                if abs(d[i] - d[j]) < CLASH_GAP:
                    k = int(np.argmax(np.abs(n[i])))
                    keep = [c for c in range(3) if c != k]
                    if sat(T[i][:, keep], T[j][:, keep]):
                        found[("z-fighting", ) + tuple(sorted((ti, tj)))] = True
                continue
            if dot < -0.9999 or ti == tj:
                continue
            for u, v in ((0, 1), (1, 2), (2, 0)):
                if pierces(T[i][u], T[i][v], j) or pierces(T[j][u], T[j][v], i):
                    found[("clips into", ) + tuple(sorted((ti, tj)))] = True
                    break
    return ["%s %s" % (k[0], " / ".join(k[1:])) if k[1] == k[2] else "%s %s %s" % (k[1], k[0], k[2]) for k in sorted(found)]


# ------------------------------------------------------------------ C# layout table

def cs_v(x, y, z):
    return "new Vector3(%.3ff, %.3ff, %.3ff)" % (x, y, z)


def cs_c(c):
    return "new Color(%.2ff, %.2ff, %.2ff)" % c


def write_layout_cs(entries, n_news, n_weather):
    L = ["// Generated by tools/build_office.py. Edit the Python script and run it again.",
         "// Room frame (metres): origin = floor corner of the office's DOOR wall and SOUTH wall,",
         "// +X = door wall -> exterior (window) wall, +Z = south -> north (break room). rotY: yaw of the prop's front (+Z).",
         "using UnityEngine;", "", "namespace LLASO.Office", "{",
         "    public static class OfficeLayout", "    {",
         "        public struct Placement",
         "        {",
         "            public string name, model, group;",
         "            public Vector3 position;",
         "            public float rotY;",
         "            public bool collide;",
         "        }", "",
         "        public struct LightSpec",
         "        {",
         "            public string name;",
         "            public LightType type;",
         "            public Vector3 position;",
         "            public Color color;",
         "            public float intensity, range, spotAngle;",
         "        }", "",
         "        public struct WindowSpec",
         "        {",
         "            public string name;",
         "            public bool exteriorWall;      // true: window in the exterior wall (x = size.x), false: south wall (z = 0)",
         "            public float lo, hi, y0, y1;   // opening along the wall and its sill/top above the floor",
         "            public float recess;           // depth of the window reveal",
         "        }", "",
         "        // OBJ file coordinates of the room origin (door wall interior face, floor, south wall interior face)",
         "        public const float ObjDoorWallX = %.2ff;" % OBJ_DOOR_WALL_X,
         "        public const float ObjFloorY = %.2ff;" % OBJ_FLOOR_Y,
         "        public const float ObjSouthZ = %.2ff;" % OBJ_SOUTH_Z,
         "        public static readonly Vector3 Size = %s;" % cs_v(ROOM_W, ROOM_H, ROOM_D),
         "        public const float WallThickness = %.2ff;" % WALL_T,
         "        public const float DoorLo = %.2ff, DoorHi = %.2ff, DoorHeight = %.2ff, DoorSlide = %.2ff;" % (DOOR_LO, DOOR_HI, DOOR_H, SLIDE),
         "",
         "        // The team's working desk computer (Monitor + ComputerScreen) as measured in GameTest on 2026-12-21.",
         "        public static readonly Vector3 ExpectedMonitor = %s;" % cs_v(*EXISTING_MONITOR),
         "        public const float DeskTop = %.2ff;" % DESK_TOP,
         "        public static readonly Vector3 PlayerSpawn = %s;" % cs_v(SPAWN[0], 0, SPAWN[1]),
         "        public const int NewsFrames = %d, WeatherPages = %d;" % (n_news, n_weather),
         "        public static readonly Vector3 DeskLampLight = %s;" % cs_v(*DESK_LAMP_LIGHT), "",
         "        public static readonly Placement[] Placements = new Placement[]", "        {"]
    for e in entries:
        L.append('            new Placement { name = "%s", model = "%s", group = "%s", position = %s, rotY = %.1ff, collide = %s },' % (
            e["name"], e["model"], e["group"], cs_v(e["x"], e["y"], e["z"]), e["rot"], "true" if e["collide"] else "false"))
    L += ["        };", "", "        public static readonly LightSpec[] Lights = new LightSpec[]", "        {"]
    for n, t, x, y, z, c, i, r, a in LIGHTS:
        L.append('            new LightSpec { name = "%s", type = LightType.%s, position = %s, color = %s, intensity = %.2ff, range = %.1ff, spotAngle = %.0ff },' % (
            n, t, cs_v(x, y, z), cs_c(c), i, r, a))
    L += ["        };", "", "        public static readonly WindowSpec[] Windows = new WindowSpec[]", "        {"]
    for w in WINDOWS:
        L.append('            new WindowSpec { name = "%s", exteriorWall = %s, lo = %.2ff, hi = %.2ff, y0 = %.2ff, y1 = %.2ff, recess = %.2ff },' % (
            w["name"], "true" if w["wall"] == "W" else "false", w["lo"], w["hi"], w["y0"], w["y1"], w["recess"]))
    L += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "OfficeLayout.cs"), "w") as fh:
        fh.write("\n".join(L))


# ------------------------------------------------------------------ preview

GROUP_COL = {"Desk": "#1b51df", "MeetingNook": "#2bb9de", "WorkTable": "#2bb9de", "CoffeeStation": "#6a7bb0",
             "Lounge": "#8d3adb", "Walls": "#0ad600", "Screens": "#0ad600", "Safety": "#e63c46", "Door": "#ffbe28",
             "Lighting": "#ffbe28", "HVAC": "#9aa", "Misc": "#9aa"}


def preview(entries, models):
    """True top view seen from above with the door wall at the bottom: walking in (up the page),
    the left wall is on the left of the picture."""
    fig, ax = plt.subplots(figsize=(ROOM_D * 0.95 + 2, ROOM_W * 0.95 + 1.6), dpi=110)
    bg = "#05071a"
    ax.set_facecolor(bg)
    fig.patch.set_facecolor(bg)
    H = lambda z: ROOM_D - z  # noqa: E731   horizontal page coordinate (north wall on the left)

    def T(x, z):
        return H(z), x
    ax.add_patch(Rectangle((0, 0), ROOM_D, ROOM_W, fill=False, ec="#8d3adb", lw=3))
    for w in WINDOWS:
        if w["wall"] == "W":
            ax.add_patch(Rectangle((H(w["hi"]), ROOM_W), w["hi"] - w["lo"], 0.15, color="#7fd8ff"))
        else:
            ax.add_patch(Rectangle((ROOM_D, w["lo"]), 0.15, w["hi"] - w["lo"], color="#7fd8ff"))
    ax.add_patch(Rectangle((H(DOOR_HI), -WALL_T), DOOR_HI - DOOR_LO, WALL_T, color="#0ad600"))
    ax.annotate("", xy=(H(DOOR_LO - SLIDE) - 0.9, 0.12), xytext=(H(DOOR_LO) - 0.9, 0.12),
                arrowprops=dict(arrowstyle="->", color="#0ad600", lw=1.2))
    ax.text(H((DOOR_LO + DOOR_HI) / 2), -0.75, "sliding\nsecurity door", color="#0ad600", fontsize=7, ha="center")
    ax.add_patch(Rectangle((H(8.45), 0), 1.5, 9.0, fill=False, ec="#445", ls=":", lw=0.8))
    ax.text(H(7.7), 4.6, "walkway kept clear", color="#667", fontsize=6, ha="center", rotation=90)
    ax.add_patch(Rectangle((H(WALL_COMPUTER[2]), -0.12), WALL_COMPUTER[2] - WALL_COMPUTER[1], 0.12, color="#555a70"))
    ax.text(H((WALL_COMPUTER[1] + WALL_COMPUTER[2]) / 2), -0.45, "wall computer (to be moved)", color="#888", fontsize=6,
            ha="center")
    mx, _, mz = EXISTING_MONITOR
    hx, hz = EXISTING_MONITOR_HALF
    ax.add_patch(Rectangle((H(mz + hz), mx - hx), 2 * hz, 2 * hx, fc="#ffffff", ec="#0ad600", lw=1.2))
    ax.text(H(mz), mx + 0.32, "existing monitor\n(kept, E to use)", color="white", fontsize=6, ha="center")
    cx, cz = DESK_C
    ax.add_patch(Wedge((H(cz), cx), DESK_R1, 90 - DESK_SPAN, 90 + DESK_SPAN, width=DESK_R1 - DESK_R0, fc="#1b51df",
                       ec="white", lw=0.6, alpha=0.85))
    quiet = ("Rug", "TeamLogo", "MiniPlush", "Tablet", "Clock_Earth", "Clock_Lunar", "Thermostat", "LightSwitch", "BadgeReader_Inside", "ReturnVent",
             "CoffeeMachine", "CoffeeMug2", "Printer")
    for e in entries:
        if e["kind"] in ("ceiling", "room") or e["name"] == "HorseshoeDesk":
            continue
        m = models[e["model"]]
        pts = [T(x, z) for (x, z) in corners(m, e)]
        col = GROUP_COL.get(e["group"], "#9aa")
        if e["model"] == "MiniPlush":
            col = "#39c5bb"
        alpha = 0.55 if e["kind"] == "desk" or (not e["collide"] and e["kind"] == "floor") else 0.9
        ax.add_patch(Polygon(pts, closed=True, fc=col, ec="white", lw=0.3, alpha=alpha))
        if "Chair" in e["name"]:
            fx, fz = math.sin(math.radians(e["rot"])), math.cos(math.radians(e["rot"]))
            ax.arrow(H(e["z"]), e["x"], -fz * 0.2, fx * 0.2, color="white", width=0.01, head_width=0.08)
        elif e["group"] == "Desk" and e["kind"] == "desk":
            ax.text(H(e["z"]), e["x"], e["name"].replace("_", "\n"), color="#cfe", fontsize=3.8, ha="center", va="center")
        elif e["name"] not in quiet:
            dy = 0.35 if e["x"] < 0.4 else (-0.35 if e["x"] > ROOM_W - 0.4 else 0)
            dx = -0.5 if e["z"] > ROOM_D - 0.3 else (0.5 if e["z"] < 0.3 else 0)
            ax.text(H(e["z"]) + dx, e["x"] + dy, e["name"].replace("_", " "), color="white", fontsize=5.5,
                    ha="center", va="center", rotation=90 if dx else 0)
    ax.text(H(5.25), ROOM_W - 0.4, "logo + Earth/Lunar clocks", color="white", fontsize=5.5, ha="center")
    ax.text(H(9.45) + 1.25, 1.05, "inside badge reader,\nlight switch, thermostat", color="white", fontsize=5, ha="center")
    ax.text(H(1.25), 0.9, "coffee + printer", color="white", fontsize=5.5, ha="center")
    ax.text(H(9.2) + 1.25, 0.45, "mini plush (on door header)", color="#39c5bb", fontsize=5, ha="center")
    for (x, z) in DOWNLIGHTS:
        ax.add_patch(Circle((H(z), x), 0.13, fc="#ffe9c0", ec="none", alpha=0.7))
    ax.add_patch(Circle((H(SPAWN[1]), SPAWN[0]), 0.35, fc="none", ec="#ffbe28", lw=1.5, ls="--"))
    ax.text(H(SPAWN[1]), SPAWN[0] - 0.55, "player spawn", color="#ffbe28", fontsize=7, ha="center")
    ax.text(ROOM_D / 2, ROOM_W + 0.55, "EXTERIOR WALL (windows with blinds)", color="white", fontsize=8, ha="center")
    ax.text(ROOM_D / 2, -1.25, "DOOR WALL (corridor)", color="#9aa", fontsize=8, ha="center")
    ax.text(-0.55, ROOM_W / 2, "LEFT WALL as you walk in\n(plans, couch)", color="white", fontsize=8, ha="center",
            va="center", rotation=90)
    ax.text(ROOM_D + 0.55, ROOM_W / 2, "SOUTH WALL (screens, window)", color="white", fontsize=8, ha="center",
            va="center", rotation=270)
    ax.text(ROOM_D / 2, ROOM_W + 1.15, "LLASO Executive Office, top view", color="white", fontsize=11, ha="center",
            weight="bold")
    ax.set_xlim(-1.2, ROOM_D + 1.2)
    ax.set_ylim(-1.5, ROOM_W + 1.4)
    ax.set_aspect("equal")
    ax.axis("off")
    fig.savefig(PREVIEW_PATH, facecolor=fig.get_facecolor(), bbox_inches="tight")


def main():
    facility = None
    if "--facility" in sys.argv:
        facility = sys.argv[sys.argv.index("--facility") + 1]
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
        if d != SCRIPT_DIR:
            for f in os.listdir(d):
                if f.endswith((".png", ".obj", ".mtl")):
                    os.remove(os.path.join(d, f))
    n_news, n_weather = make_textures(facility)
    models = build_models(n_news, n_weather)
    write_mtl()
    entries = layout()
    for e in entries:
        assert e["model"] in models, e["model"]
    probs = check(entries, models)
    bad = check_pictures()
    if facility:
        print("facility shell: %d triangles saved" % len(facility_shell(facility)))
    clashes = clash_check(entries, models)
    print("office: %d props | %s" % (len(entries), "; ".join(probs) or "layout OK"))
    print("3D clash check (z-fighting / clipping, door open and closed): %s" % ("; ".join(clashes) or "clean"))
    print("pictures read correctly after Unity import: %s" % ("all" if not bad else "PROBLEMS " + str(bad)))
    write_layout_cs(entries, n_news, n_weather)
    preview(entries, models)
    print("models:", len(models), "| materials:", len(MATERIALS))
    return not probs and not bad and not clashes


if __name__ == "__main__":
    raise SystemExit(0 if main() else 1)
