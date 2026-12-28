#!/usr/bin/env python3
"""LLASO Level 2 rooms: asset generator (Pixel Packers style).

Builds props for five rooms on the second floor of LLASO_MainFacility_v7:
  MeetingRoom (L2_ConferenceRoom), BreakRoom (L2_BreakRoom),
  CommunicationsCenter (L2_MissionControl), DataAnalysis (L2_Communications),
  TechRoom (L2_ServerRoom). The Executive Offices (player spawn) are left alone.

Writes into the LLASO_L2Rooms folder (this file lives in LLASO_L2Rooms/tools):
  Textures/*.png, Models/*.obj + L2Rooms.mtl,
  Scripts/L2RoomLayout.cs (generated placement table), layout_preview.png (top view of every room).
Run: python3 tools/build_l2_rooms.py   (needs Pillow and matplotlib)

AXES: designed in Unity space (left-handed, Y up). Unity's OBJ importer negates X, so the
writer pre-negates X and fixes the winding; meshes arrive exactly as designed. Props face +Z.

ROOM FRAME (per room, metres): origin = floor corner where the DOOR wall (corridor side,
OBJ x = -24.85) meets the room's SOUTH wall. +X runs to the far (window) wall, +Z runs north.
All rooms are 11.20 m deep (door wall to far wall) and 4.65 m high.
"""
import math
import os
import random

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Arc, Rectangle  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
ASSET_ROOT = os.path.normpath(os.path.join(HERE, ".."))   # the LLASO_L2Rooms folder
TEX_DIR = os.path.join(ASSET_ROOT, "Textures")
MODEL_DIR = os.path.join(ASSET_ROOT, "Models")
SCRIPT_DIR = os.path.join(ASSET_ROOT, "Scripts")
PREVIEW_PATH = os.path.join(ASSET_ROOT, "layout_preview.png")
MTL_NAME = "L2Rooms.mtl"

ROOM_W = 11.20     # door wall (x=0) to far wall
ROOM_H = 4.65
WALL_T = 0.20      # door wall thickness
DOOR_H = 2.60
DOOR_GAP = 0.03
DOOR_T = 0.05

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
PINK = (255, 120, 190)

FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
MATERIALS = {}   # material name -> texture name, filled by tex()


def font(size):
    try:
        return ImageFont.truetype(FONT_BOLD, size)
    except OSError:
        return ImageFont.load_default()


def shadow_text(d, xy, text, size, fill):
    x, y = xy
    if sum(fill) > 200:   # shadow only behind light text
        d.text((x + 1, y + 1), text, font=font(size), fill=BLACK)
    d.text((x, y), text, font=font(size), fill=fill)


def stars(d, w, h, n, rnd):
    for _ in range(n):
        d.point((rnd.randrange(w), rnd.randrange(h)), fill=rnd.choice([WHITE, CYAN, PURPLE, (120, 130, 200)]))


def save(img, name, scale=2):
    """Save a texture (nearest-neighbour upscale keeps the pixel look) and register m_<name>."""
    if scale != 1:
        img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(os.path.join(TEX_DIR, "tex_" + name + ".png"))
    MATERIALS["m_" + name] = "tex_" + name


def solid(name, col, size=8):
    save(Image.new("RGB", (size, size), col), name, scale=1)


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

    def quad(self, mat, pts, normal, uvs=None):
        uvs = uvs or [(0, 0), (1, 0), (1, 1), (0, 1)]
        a, b, c = pts[0], pts[1], pts[2]
        ab = [b[i] - a[i] for i in range(3)]
        ac = [c[i] - a[i] for i in range(3)]
        cr = [ab[1] * ac[2] - ab[2] * ac[1], ab[2] * ac[0] - ab[0] * ac[2], ab[0] * ac[1] - ab[1] * ac[0]]
        if sum(cr[i] * normal[i] for i in range(3)) < 0:
            pts, uvs = list(pts)[::-1], list(uvs)[::-1]
        self._grow(pts)
        self.groups.setdefault(mat, []).append(("quad", list(pts), list(uvs), normal))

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

    def cylinder(self, cx, cz, r, y0, y1, mat, n=14, cap=None, r_top=None):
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
        header = ["# LLASO L2 rooms asset: " + self.name,
                  "# X is pre-negated: Unity's OBJ import flips it back, so the mesh arrives as designed.",
                  "mtllib " + MTL_NAME, "o " + self.name]
        with open(path, "w") as fh:
            fh.write("\n".join(header + V + VT + VN + F) + "\n")


# ------------------------------------------------------------------ textures

def screen_base(w, h, rnd, title=None, sub=None):
    img = Image.new("RGB", (w, h), (6, 8, 20))
    d = ImageDraw.Draw(img)
    stars(d, w, h, w * h // 500, rnd)
    if title:
        shadow_text(d, (6, 4), title, 11, CYAN)
    if sub:
        shadow_text(d, (6, 18), sub, 8, WHITE)
    return img, d


def bars(d, x0, y0, x1, y1, n, rnd, cols=(GREEN, BLUE, PURPLE)):
    bw = (x1 - x0) / n
    for i in range(n):
        h = rnd.randint(int((y1 - y0) * 0.2), int(y1 - y0))
        d.rectangle([x0 + i * bw + 1, y1 - h, x0 + (i + 1) * bw - 2, y1], fill=rnd.choice(cols))
    d.line([(x0, y1), (x1, y1)], fill=WHITE)


def line_graph(d, x0, y0, x1, y1, rnd, col=GREEN, step=5):
    for gy in range(y0, y1 + 1, max(6, (y1 - y0) // 4)):
        d.line([(x0, gy), (x1, gy)], fill=(30, 36, 70))
    val, pts = (y0 + y1) / 2, []
    for x in range(x0, x1 + 1, step):
        val = max(y0 + 2, min(y1 - 2, val + rnd.randint(-6, 6)))
        pts.append((x, val))
    d.line(pts, fill=col, width=2)


def make_textures():
    rnd = random.Random(7)

    # ---- shared materials ----
    img = Image.new("RGB", (32, 32), STEEL)
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 8):
        d.line([(x, 0), (x, 31)], fill=(58, 66, 100))
    d.line([(0, 0), (31, 0)], fill=(90, 140, 190))
    save(img, "metal", 2)
    img = Image.new("RGB", (32, 32), LIGHTSTEEL)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 31, 31], outline=(160, 168, 196))
    save(img, "panel", 2)
    img = Image.new("RGB", (32, 32), (20, 62, 170))
    d = ImageDraw.Draw(img)
    for k in range(0, 32, 4):
        d.line([(k, 0), (k, 31)], fill=(30, 80, 200))
        d.line([(0, k), (31, k)], fill=(30, 80, 200))
    save(img, "fabric", 2)
    img = Image.new("RGB", (32, 32), (90, 40, 150))
    d = ImageDraw.Draw(img)
    for k in range(0, 32, 4):
        d.line([(k, 0), (k, 31)], fill=(110, 56, 180))
    save(img, "fabric_purple", 2)
    img = Image.new("RGB", (32, 32), (30, 34, 66))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 31, 31], outline=BLUE)
    save(img, "table", 2)
    img = Image.new("RGB", (32, 32), CYAN)
    d = ImageDraw.Draw(img)
    d.rectangle([6, 6, 25, 25], fill=WHITE)
    d.rectangle([0, 0, 31, 31], outline=BLUE, width=2)
    save(img, "light", 2)
    img = Image.new("RGB", (16, 16), GREEN)
    d = ImageDraw.Draw(img)
    for _ in range(8):
        x, y = rnd.randrange(14), rnd.randrange(14)
        d.rectangle([x, y, x + 1, y + 1], fill=(6, 150, 0))
    save(img, "leaf", 2)
    img = Image.new("RGB", (64, 128), STEEL)
    d = ImageDraw.Draw(img)
    d.rectangle([5, 5, 58, 122], outline=(58, 66, 100), width=2)
    d.rectangle([8, 54, 55, 58], fill=PURPLE)
    d.rectangle([52, 60, 56, 76], fill=GREEN)
    save(img, "door", 2)
    solid("screen_black", (8, 10, 22))
    solid("glow_green", GREEN)
    solid("glow_cyan", CYAN)
    solid("red", RED)
    solid("white", WHITE)
    solid("dark", (18, 20, 34))
    solid("amber", AMBER)

    # whiteboard
    img = Image.new("RGB", (128, 80), (232, 236, 246))
    d = ImageDraw.Draw(img)
    for _ in range(5):
        x, y = rnd.randrange(20, 100), rnd.randrange(15, 60)
        d.line([(x + rnd.randrange(-15, 15), y + rnd.randrange(-10, 10)) for _ in range(4)],
               fill=rnd.choice([PURPLE, BLUE, GREEN]), width=1)
    shadow_text(d, (4, 2), "SPRINT GOALS", 8, BLUE)
    save(img, "whiteboard", 4)
    # rug
    img = Image.new("RGB", (128, 96), NAVY)
    d = ImageDraw.Draw(img)
    for gy in range(0, 96, 8):
        for gx in range(0, 128, 8):
            if ((gx + gy) // 8) % 2 == 0:
                d.rectangle([gx, gy, gx + 7, gy + 7], fill=(16, 22, 52))
    d.rectangle([0, 0, 127, 95], outline=PURPLE, width=6)
    d.rectangle([9, 9, 118, 86], outline=BLUE, width=2)
    save(img, "rug", 2)
    # mission patch poster
    img = Image.new("RGB", (64, 82), NAVY)
    d = ImageDraw.Draw(img)
    stars(d, 64, 82, 30, rnd)
    d.ellipse([6, 10, 58, 62], outline=PURPLE, width=3)
    d.ellipse([14, 18, 50, 54], outline=BLUE, width=2)
    d.ellipse([25, 29, 39, 43], fill=CYAN)
    shadow_text(d, (6, 66), "LLASO-1", 9, GREEN)
    save(img, "patch", 4)
    # banner
    img = Image.new("RGB", (128, 160))
    d = ImageDraw.Draw(img)
    for y in range(160):
        t = y / 159
        d.line([(0, y), (127, y)], fill=tuple(round(PURPLE[i] + (BLUE[i] - PURPLE[i]) * t) for i in range(3)))
    stars(d, 128, 160, 60, rnd)
    d.ellipse([70, 40, 110, 80], fill=CYAN)
    shadow_text(d, (8, 8), "PIXEL", 14, GREEN)
    shadow_text(d, (8, 24), "PACKERS", 14, GREEN)
    shadow_text(d, (8, 120), "LUNAR", 12, WHITE)
    shadow_text(d, (8, 136), "LOGISTICS", 12, WHITE)
    save(img, "banner", 4)
    # meeting room screens
    img, d = screen_base(256, 144, rnd, "LLASO PROJECT 1", "MEETING ROOM")
    bars(d, 14, 60, 244, 136, 10, rnd)
    save(img, "screen_main", 2)
    img, d = screen_base(256, 144, rnd, "MISSION STATUS", "SYSTEMS NOMINAL")
    line_graph(d, 8, 44, 248, 136, rnd)
    save(img, "screen_status", 2)

    # ---- break room ----
    img = Image.new("RGB", (32, 32), (205, 212, 230))
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (31, 0)], fill=BLUE, width=2)
    save(img, "counter", 2)
    img = Image.new("RGB", (48, 32), WHITE)
    d = ImageDraw.Draw(img)
    for x0 in (0, 24):
        d.rectangle([x0 + 1, 1, x0 + 22, 30], outline=(170, 178, 205))
        d.rectangle([x0 + 18, 12, x0 + 19, 20], fill=STEEL)
    save(img, "cabinet_front", 4)
    img = Image.new("RGB", (48, 64), (22, 24, 36))
    d = ImageDraw.Draw(img)
    d.rectangle([6, 6, 41, 16], fill=(4, 30, 40))
    shadow_text(d, (9, 6), "BREW", 8, CYAN)
    d.rectangle([18, 26, 29, 30], fill=STEEL)
    d.rectangle([20, 30, 27, 36], fill=(60, 60, 70))
    d.rectangle([10, 50, 37, 54], fill=STEEL)
    d.ellipse([38, 20, 43, 25], fill=GREEN)
    save(img, "coffee", 4)
    img = Image.new("RGB", (64, 40), (220, 224, 236))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 4, 44, 35], fill=(20, 24, 40), outline=STEEL)
    d.rectangle([48, 4, 60, 10], fill=(4, 30, 40))
    shadow_text(d, (49, 2), "0:30", 6, GREEN)
    for r in range(3):
        for c in range(3):
            d.rectangle([49 + c * 4, 14 + r * 5, 51 + c * 4, 16 + r * 5], fill=STEEL)
    save(img, "microwave", 4)
    img = Image.new("RGB", (40, 96), WHITE)
    d = ImageDraw.Draw(img)
    d.line([(0, 34), (39, 34)], fill=(170, 178, 205), width=2)
    d.rectangle([33, 10, 35, 28], fill=STEEL)
    d.rectangle([33, 40, 35, 70], fill=STEEL)
    # a few fridge magnets (no logo)
    d.rectangle([8, 46, 12, 50], fill=PURPLE)
    d.rectangle([16, 52, 20, 56], fill=GREEN)
    d.rectangle([11, 58, 15, 62], fill=(27, 81, 223))
    save(img, "fridge", 4)
    # snack vending machine
    img = Image.new("RGB", (64, 112), (30, 34, 70))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 12, 44, 92], fill=(12, 16, 34), outline=CYAN)
    snack_cols = [RED, AMBER, GREEN, PINK, CYAN, PURPLE, (255, 140, 40)]
    for r in range(5):
        for c in range(4):
            col = snack_cols[(r * 4 + c * 3) % len(snack_cols)]
            d.rectangle([6 + c * 10, 16 + r * 15, 12 + c * 10, 25 + r * 15], fill=col)
        d.line([(4, 27 + r * 15), (43, 27 + r * 15)], fill=LIGHTSTEEL)
    d.rectangle([0, 0, 63, 10], fill=PURPLE)
    shadow_text(d, (6, 0), "SNACKS", 9, WHITE)
    d.rectangle([48, 14, 60, 22], fill=(4, 30, 40))
    for r in range(4):
        for c in range(3):
            d.rectangle([48 + c * 4, 26 + r * 5, 50 + c * 4, 28 + r * 5], fill=LIGHTSTEEL)
    d.rectangle([6, 96, 40, 106], fill=BLACK)
    save(img, "vend_snack", 4)
    img = Image.new("RGB", (64, 112), (16, 60, 160))
    d = ImageDraw.Draw(img)
    d.rectangle([3, 12, 44, 92], fill=(10, 20, 44), outline=WHITE)
    can_cols = [RED, CYAN, GREEN, AMBER]
    for r in range(5):
        for c in range(5):
            d.rectangle([6 + c * 8, 16 + r * 15, 10 + c * 8, 26 + r * 15], fill=can_cols[(r + c) % 4])
    d.rectangle([0, 0, 63, 10], fill=CYAN)
    shadow_text(d, (4, 0), "HYDRATE", 9, NAVY)
    d.rectangle([48, 14, 60, 22], fill=(4, 30, 40))
    d.rectangle([6, 96, 40, 106], fill=BLACK)
    save(img, "vend_drink", 4)
    # donuts
    img = Image.new("RGB", (16, 16), PINK)
    d = ImageDraw.Draw(img)
    for _ in range(14):
        d.point((rnd.randrange(16), rnd.randrange(16)), fill=rnd.choice([WHITE, CYAN, GREEN, AMBER, BLUE]))
    save(img, "donut_pink", 4)
    img = Image.new("RGB", (16, 16), (92, 52, 30))
    d = ImageDraw.Draw(img)
    for _ in range(10):
        d.point((rnd.randrange(16), rnd.randrange(16)), fill=rnd.choice([WHITE, PINK, AMBER]))
    save(img, "donut_choc", 4)
    img = Image.new("RGB", (16, 16), (240, 236, 250))
    d = ImageDraw.Draw(img)
    for _ in range(10):
        d.point((rnd.randrange(16), rnd.randrange(16)), fill=rnd.choice([PURPLE, BLUE, GREEN]))
    save(img, "donut_vanilla", 4)
    solid("dough", (214, 160, 92))
    img = Image.new("RGB", (64, 24), (255, 230, 240))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 63, 5], fill=PINK)
    shadow_text(d, (6, 8), "DONUTS", 9, PURPLE)
    save(img, "donutbox", 4)
    img = Image.new("RGB", (16, 16), WHITE)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 6, 15, 9], fill=BLUE)
    save(img, "cup", 2)
    img = Image.new("RGB", (16, 32), (120, 200, 255))
    d = ImageDraw.Draw(img)
    d.line([(3, 0), (3, 31)], fill=(200, 240, 255))
    save(img, "water", 2)
    # menu board
    img = Image.new("RGB", (128, 96), (14, 18, 34))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 127, 95], outline=PURPLE, width=3)
    shadow_text(d, (8, 6), "BREAK ROOM", 12, GREEN)
    for i, line in enumerate(["DONUT FRIDAY", "COFFEE....FREE", "FREEZE-DRIED", "  ICE CREAM..1C", "FUEL CELLS: 2"]):
        shadow_text(d, (8, 26 + i * 13), line, 8, WHITE if i else PINK)
    save(img, "menu", 4)
    img = Image.new("RGB", (64, 88), NAVY)
    d = ImageDraw.Draw(img)
    stars(d, 64, 88, 25, rnd)
    d.polygon([(32, 14), (40, 34), (40, 56), (24, 56), (24, 34)], fill=WHITE)
    d.polygon([(24, 50), (16, 62), (24, 58)], fill=RED)
    d.polygon([(40, 50), (48, 62), (40, 58)], fill=RED)
    d.polygon([(27, 58), (37, 58), (32, 70)], fill=AMBER)
    d.ellipse([29, 30, 35, 36], fill=CYAN)
    shadow_text(d, (6, 2), "FUEL UP", 10, GREEN)
    shadow_text(d, (4, 74), "FOR LAUNCH", 8, WHITE)
    save(img, "poster_break", 4)
    img, d = screen_base(256, 144, rnd, "LLASO NEWS", "LUNAR CARGO RUN #42 ON SCHEDULE")
    d.ellipse([150, 40, 230, 120], fill=(180, 186, 200))
    for _ in range(9):
        x, y = rnd.randrange(160, 220), rnd.randrange(50, 110)
        d.ellipse([x, y, x + 8, y + 8], fill=(140, 146, 162))
    d.rectangle([0, 124, 255, 143], fill=PURPLE)
    shadow_text(d, (6, 127), "WEATHER: 0 ATM  |  TEMP -173C  |  DONUTS IN BREAK ROOM", 8, WHITE)
    line_graph(d, 8, 40, 140, 112, rnd, CYAN)
    save(img, "tv_news", 2)
    img = Image.new("RGB", (16, 32), (30, 140, 60))
    d = ImageDraw.Draw(img)
    d.polygon([(8, 8), (12, 16), (4, 16)], outline=WHITE)
    save(img, "bin_recycle", 2)
    solid("bin_grey", (80, 86, 104))

    # ---- communications center ----
    img, d = screen_base(232, 210, rnd, "ORBIT TRACK", "LUNAR RELAY NETWORK")
    d.ellipse([40, 50, 190, 200], fill=(150, 156, 172), outline=WHITE)
    for _ in range(18):
        x, y = rnd.randrange(60, 170), rnd.randrange(70, 180)
        d.ellipse([x, y, x + rnd.randrange(5, 14), y + rnd.randrange(5, 14)], fill=(118, 124, 140))
    d.ellipse([10, 30, 220, 205], outline=GREEN)
    d.ellipse([20, 70, 210, 185], outline=CYAN)
    for (x, y, c) in [(18, 110, GREEN), (205, 140, CYAN), (115, 33, GREEN)]:
        d.rectangle([x - 3, y - 3, x + 3, y + 3], fill=c)
    shadow_text(d, (150, 4), "AOS 00:14", 9, GREEN)
    save(img, "wall_orbit", 2)
    img, d = screen_base(232, 210, rnd, "SIGNAL / DSN", "LINK MARGIN dB")
    for k, col in enumerate([GREEN, CYAN, PURPLE]):
        line_graph(d, 10, 40 + k * 55, 222, 85 + k * 55, rnd, col, 6)
        shadow_text(d, (12, 40 + k * 55), ["UPLINK", "DOWNLINK", "RELAY"][k], 8, col)
    save(img, "wall_signal", 2)
    img, d = screen_base(232, 210, rnd, "TELEMETRY", "LLASO CARGO FLEET")
    rows = ["UNIT  PWR  TEMP  STAT", "AMR01  98%  -12  OK", "AMR02  91%  -15  OK", "TUG01  76%  -20  OK",
            "TUG02  64%  -22  CHRG", "MULE1  88%  -11  OK", "CART3  52%  -30  CHRG", "BOT07  99%  -10  OK"]
    for i, r in enumerate(rows):
        shadow_text(d, (10, 40 + i * 18), r, 9, CYAN if i == 0 else (AMBER if "CHRG" in r else GREEN))
    save(img, "wall_telemetry", 2)
    monitor_kinds = []
    for k in range(4):
        img, d = screen_base(64, 40, rnd)
        if k == 0:
            line_graph(d, 3, 6, 60, 36, rnd, GREEN, 3)
        elif k == 1:
            bars(d, 4, 6, 60, 36, 7, rnd)
        elif k == 2:
            for i in range(6):
                d.line([(4, 6 + i * 5), (4 + rnd.randrange(20, 56), 6 + i * 5)], fill=rnd.choice([GREEN, CYAN, WHITE]))
        else:
            d.ellipse([16, 4, 48, 36], outline=CYAN)
            d.line([(32, 20), (44, 10)], fill=GREEN, width=2)
        save(img, "mon%d" % k, 4)
        monitor_kinds.append("m_mon%d" % k)
    img = Image.new("RGB", (128, 28), (4, 6, 14))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 127, 27], outline=PURPLE, width=2)
    shadow_text(d, (6, 2), "MET", 8, CYAN)
    shadow_text(d, (6, 11), "012:04:33:17", 12, GREEN)
    save(img, "clock", 4)
    img = Image.new("RGB", (32, 80), (26, 30, 48))
    d = ImageDraw.Draw(img)
    for y in range(4, 76, 9):
        d.rectangle([2, y, 29, y + 7], fill=(40, 46, 70), outline=(60, 68, 100))
        for i in range(4):
            d.point((5 + i * 3, y + 3), fill=rnd.choice([GREEN, GREEN, CYAN, AMBER]))
        d.rectangle([20, y + 2, 27, y + 5], fill=(10, 12, 20))
    save(img, "rack_comms", 4)
    img = Image.new("RGB", (32, 16), (36, 40, 64))
    d = ImageDraw.Draw(img)
    for i in range(6):
        d.rectangle([2 + i * 5, 4, 4 + i * 5, 7], fill=rnd.choice([GREEN, CYAN, AMBER, RED]))
    d.line([(0, 0), (31, 0)], fill=CYAN)
    save(img, "console", 4)
    # Teto-style plush (original blocky chibi)
    solid("plush_hair", (225, 64, 98))
    solid("plush_hair_dark", (170, 36, 70))
    solid("plush_skin", (255, 222, 200))
    solid("plush_outfit", (52, 52, 64))
    solid("plush_trim", (205, 30, 60))
    img = Image.new("RGB", (16, 16), (255, 222, 200))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 15, 3], fill=(225, 64, 98))          # fringe
    d.rectangle([1, 3, 3, 5], fill=(225, 64, 98))
    d.rectangle([12, 3, 14, 5], fill=(225, 64, 98))
    d.rectangle([4, 6, 5, 9], fill=(200, 30, 60))            # eyes (red)
    d.rectangle([10, 6, 11, 9], fill=(200, 30, 60))
    d.point((4, 6), fill=WHITE)
    d.point((10, 6), fill=WHITE)
    d.line([(6, 12), (9, 12)], fill=(120, 40, 40))           # smile
    d.point((5, 11), fill=(120, 40, 40))
    d.point((10, 11), fill=(120, 40, 40))
    d.rectangle([2, 10, 3, 10], fill=(255, 170, 170))       # blush
    d.rectangle([12, 10, 13, 10], fill=(255, 170, 170))
    save(img, "plush_face", 8)

    # ---- data analysis ----
    img, d = screen_base(200, 110, rnd, "THROUGHPUT", "CARGO / SOL")
    bars(d, 10, 36, 190, 104, 12, rnd)
    save(img, "chart_bars", 2)
    img, d = screen_base(200, 110, rnd, "ROUTE MIX", "BY ZONE")
    d.pieslice([20, 32, 92, 104], 0, 140, fill=PURPLE)
    d.pieslice([20, 32, 92, 104], 140, 250, fill=BLUE)
    d.pieslice([20, 32, 92, 104], 250, 360, fill=GREEN)
    for i, (lbl, c) in enumerate([("ZONE A 39%", PURPLE), ("ZONE B 31%", BLUE), ("ZONE C 30%", GREEN)]):
        d.rectangle([104, 44 + i * 18, 112, 52 + i * 18], fill=c)
        shadow_text(d, (116, 42 + i * 18), lbl, 8, WHITE)
    save(img, "chart_pie", 2)
    img, d = screen_base(200, 110, rnd, "DELAY vs LOAD", "SCATTER")
    for _ in range(60):
        x = rnd.randrange(14, 190)
        y = int(100 - (x - 14) * 0.35 + rnd.randrange(-14, 14))
        d.rectangle([x, y, x + 2, y + 2], fill=rnd.choice([CYAN, GREEN, PURPLE]))
    d.line([(14, 100), (190, 38)], fill=AMBER, width=1)
    save(img, "chart_scatter", 2)
    img, d = screen_base(200, 110, rnd, "HEATMAP", "DOCK UTILISATION")
    for r in range(6):
        for c in range(14):
            v = rnd.random()
            col = tuple(int(BLUE[i] + (GREEN[i] - BLUE[i]) * v) if v < 0.7 else int(AMBER[i]) for i in range(3))
            d.rectangle([12 + c * 13, 36 + r * 11, 23 + c * 13, 45 + r * 11], fill=col)
    save(img, "chart_heat", 2)
    img = Image.new("RGB", (160, 64), (14, 16, 30))
    d = ImageDraw.Draw(img)
    for gx in range(0, 160, 8):
        d.line([(gx, 0), (gx, 63)], fill=(26, 32, 60))
    for gy in range(0, 64, 8):
        d.line([(0, gy), (159, gy)], fill=(26, 32, 60))
    for _ in range(14):
        x, y, r = rnd.randrange(160), rnd.randrange(64), rnd.randrange(3, 9)
        d.ellipse([x - r, y - r, x + r, y + r], outline=(70, 80, 120))
    pts = [(10, 50), (40, 30), (70, 36), (100, 14), (140, 22)]
    d.line(pts, fill=GREEN, width=2)
    d.line([(10, 10), (60, 20), (90, 50), (150, 54)], fill=PURPLE, width=2)
    for p in pts:
        d.rectangle([p[0] - 2, p[1] - 2, p[0] + 2, p[1] + 2], fill=CYAN)
    shadow_text(d, (4, 2), "SURFACE ROUTES", 8, CYAN)
    save(img, "table_map", 4)
    img = Image.new("RGB", (32, 48), (180, 188, 210))
    d = ImageDraw.Draw(img)
    for i in range(3):
        d.rectangle([2, 2 + i * 15, 29, 15 + i * 15], outline=(120, 128, 150))
        d.rectangle([12, 7 + i * 15, 19, 9 + i * 15], fill=STEEL)
    save(img, "filing", 4)
    img = Image.new("RGB", (32, 24), (210, 214, 228))
    d = ImageDraw.Draw(img)
    d.rectangle([4, 4, 27, 8], fill=(40, 44, 60))
    d.rectangle([22, 12, 28, 16], fill=(4, 30, 40))
    d.point((24, 14), fill=GREEN)
    save(img, "printer", 4)
    img, d = screen_base(128, 96, rnd, "KPIs", None)
    for i, (k, v, c) in enumerate([("ON-TIME", "97%", GREEN), ("UPTIME", "99.2%", CYAN), ("BACKLOG", "12", AMBER)]):
        shadow_text(d, (6, 22 + i * 24), k, 8, WHITE)
        shadow_text(d, (70, 20 + i * 24), v, 11, c)
    save(img, "kpi", 4)

    # ---- tech room ----
    img = Image.new("RGB", (24, 88), (16, 18, 28))
    d = ImageDraw.Draw(img)
    for y in range(3, 84, 6):
        d.rectangle([2, y, 21, y + 4], fill=(30, 34, 52))
        for i in range(3):
            d.point((4 + i * 2, y + 2), fill=rnd.choice([GREEN, GREEN, CYAN, BLUE, AMBER]))
        d.line([(12, y + 2), (19, y + 2)], fill=(50, 56, 80))
    d.rectangle([0, 0, 23, 87], outline=(60, 68, 100))
    save(img, "server", 4)
    img = Image.new("RGB", (48, 96), (200, 206, 222))
    d = ImageDraw.Draw(img)
    for y in range(8, 60, 4):
        d.line([(6, y), (41, y)], fill=(150, 158, 180))
    d.rectangle([8, 66, 26, 76], fill=(4, 30, 40))
    shadow_text(d, (9, 66), "18C", 7, CYAN)
    shadow_text(d, (4, 82), "CRAC-1", 7, BLUE)
    save(img, "crac", 4)
    img = Image.new("RGB", (16, 16), (170, 176, 196))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 15, 15], outline=(120, 126, 150))
    for y in range(3, 14, 3):
        for x in range(3, 14, 3):
            d.point((x, y), fill=(110, 116, 140))
    save(img, "floor_tile", 4)
    img = Image.new("RGB", (64, 48), AMBER)
    d = ImageDraw.Draw(img)
    for x in range(-48, 64, 8):
        d.polygon([(x, 0), (x + 4, 0), (x + 4 + 10, 10), (x + 10, 10)], fill=BLACK)
    d.rectangle([2, 12, 61, 45], fill=AMBER)
    shadow_text(d, (5, 14), "AUTHORIZED", 8, BLACK)
    shadow_text(d, (5, 24), "PERSONNEL", 8, BLACK)
    shadow_text(d, (5, 34), "ONLY", 8, BLACK)
    save(img, "warning", 4)
    img, d = screen_base(200, 110, rnd, "SERVER STATUS", "RACKS 01-26")
    for i in range(26):
        c = GREEN if rnd.random() > 0.12 else AMBER
        d.rectangle([10 + (i % 13) * 14, 44 + (i // 13) * 26, 20 + (i % 13) * 14, 62 + (i // 13) * 26], fill=c)
    save(img, "server_status", 2)
    return monitor_kinds


# ------------------------------------------------------------------ models
# Conventions: origin at floor level. "Wall" models have their back at z = 0 and face +Z.
# Free-standing models are centred on x/z. Every model's front is +Z.

def panel(name, w, h, mat, depth=0.05, frame=0.04):
    m = Model(name)
    if frame > 0:
        m.box(-w / 2 - frame, -h / 2 - frame, 0, w / 2 + frame, h / 2 + frame, depth, "m_metal")
    else:
        m.box(-w / 2, -h / 2, 0, w / 2, h / 2, depth, "m_screen_black")
    m.picture(mat, w, h, 0, 0, depth + 0.004)
    return m


def chair():
    m = Model("Chair")
    m.box(-0.25, 0.44, -0.25, 0.25, 0.50, 0.25, "m_fabric")
    m.box(-0.22, 0.50, -0.27, 0.22, 0.95, -0.23, "m_fabric")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box(sx * 0.2 - 0.02, 0, sz * 0.2 - 0.02, sx * 0.2 + 0.02, 0.44, sz * 0.2 + 0.02, "m_metal")
    return m


def office_chair():
    m = Model("OfficeChair")
    m.box(-0.25, 0.46, -0.24, 0.25, 0.54, 0.24, "m_fabric")
    m.box(-0.23, 0.56, -0.28, 0.23, 1.05, -0.21, "m_fabric")
    m.box(-0.03, 0.08, -0.03, 0.03, 0.46, 0.03, "m_metal")
    for a in range(5):
        th = 2 * math.pi * a / 5
        x, z = math.cos(th) * 0.27, math.sin(th) * 0.27
        m.box(min(0, x) - 0.02, 0.0, min(0, z) - 0.02, max(0, x) + 0.02, 0.06, max(0, z) + 0.02, "m_metal")
    for sx in (-1, 1):
        m.box(sx * 0.27 - 0.025, 0.62, -0.18, sx * 0.27 + 0.025, 0.66, 0.15, "m_metal")
    return m


def plant():
    m = Model("Plant")
    m.cylinder(0, 0, 0.22, 0, 0.45, "m_metal")
    for x, y, z, s in [(0, 0.62, 0, 0.36), (-0.12, 0.9, 0.08, 0.22), (0.14, 0.86, -0.1, 0.24), (0.02, 1.1, -0.02, 0.18)]:
        m.box(x - s / 2, y - s / 2, z - s / 2, x + s / 2, y + s / 2, z + s / 2, "m_leaf")
    return m


def ceiling_light():
    m = Model("CeilingLight")   # origin on the ceiling surface
    m.box(-0.6, -0.05, -0.3, 0.6, 0, 0.3, "m_metal", faces={"-y": "m_light"}, stretch=True)
    return m


def conf_table():
    m = Model("ConferenceTable")
    W, D, H = 3.6, 1.3, 0.76
    m.box(-W / 2, H - 0.04, -D / 2, W / 2, H, D / 2, "m_table")
    m.box(-W / 2 + 0.3, H, -0.03, W / 2 - 0.3, H + 0.006, 0.03, "m_light", stretch=True)
    for sx in (-1, 1):
        x = sx * (W / 2 - 0.6)
        m.box(x - 0.08, 0.02, -0.35, x + 0.08, H - 0.04, 0.35, "m_metal")
        m.box(x - 0.3, 0, -0.45, x + 0.3, 0.02, 0.45, "m_metal")
    return m


def wall_cabinet(name, w, d, h, front_mat="m_metal", handles=(), top_strip=True, body="m_metal"):
    m = Model(name)
    m.box(-w / 2, 0, 0, w / 2, h, d, body, faces={"+z": None} if front_mat != body else None)
    if front_mat != body:
        m.quad(front_mat, [(w / 2, 0, d), (-w / 2, 0, d), (-w / 2, h, d), (w / 2, h, d)], (0, 0, 1),
               [(0, 0), (1, 0), (1, 1), (0, 1)])
    for hx in handles:
        m.box(hx - 0.02, h * 0.45, d, hx + 0.02, h * 0.45 + 0.16, d + 0.025, "m_light")
    if top_strip:
        m.box(-w / 2, h - 0.02, d - 0.004, w / 2, h, d + 0.002, "m_light")
    return m


def rug():
    m = Model("Rug")
    m.box(-2.6, 0, -1.7, 2.6, 0.012, 1.7, "m_rug", stretch=True)
    return m


def door_model_name(opening, double=False):
    return "DoorLeaf_%d%s" % (round(opening * 100), "_half" if double else "")


def door_leaf(opening, double=False):
    lw = opening / 2 - 1.5 * DOOR_GAP if double else opening - 2 * DOOR_GAP
    lh = DOOR_H - DOOR_GAP
    m = Model(door_model_name(opening, double))
    m.box(0, 0, -DOOR_T / 2, lw, lh, DOOR_T / 2, "m_door", stretch=True)
    for s in (1, -1):
        z0, z1 = (DOOR_T / 2, DOOR_T / 2 + 0.04) if s > 0 else (-DOOR_T / 2 - 0.04, -DOOR_T / 2)
        m.box(lw - 0.12, 0.98, z0, lw - 0.06, 1.10, z1, "m_light")
    return m


# ---- break room ----
COUNTER_H = 0.92


def counter(length):
    m = Model("Counter")
    d = 0.62
    m.box(-length / 2, 0.1, 0, length / 2, COUNTER_H - 0.04, d - 0.02, "m_panel", faces={"+z": None})
    n = max(1, round(length / 0.6))
    seg = length / n
    for i in range(n):  # cabinet doors
        x0 = -length / 2 + i * seg
        m.quad("m_cabinet_front", [(x0 + seg, 0.1, d - 0.02), (x0, 0.1, d - 0.02), (x0, COUNTER_H - 0.04, d - 0.02),
                                   (x0 + seg, COUNTER_H - 0.04, d - 0.02)], (0, 0, 1), [(0, 0), (0.5, 0), (0.5, 1), (0, 1)])
    m.box(-length / 2, 0, 0.05, length / 2, 0.1, d - 0.08, "m_dark")                  # kick plate
    m.box(-length / 2 - 0.01, COUNTER_H - 0.04, 0, length / 2 + 0.01, COUNTER_H, d, "m_counter")
    # inset sink near the left end (viewer's left = +X)
    sx = length / 2 - 0.7
    m.box(sx - 0.3, COUNTER_H, 0.12, sx + 0.3, COUNTER_H + 0.004, 0.5, "m_metal")
    m.box(sx - 0.02, COUNTER_H, 0.05, sx + 0.02, COUNTER_H + 0.3, 0.09, "m_metal")
    m.box(sx - 0.02, COUNTER_H + 0.26, 0.09, sx + 0.02, COUNTER_H + 0.3, 0.25, "m_metal")
    return m


def upper_cabinets(length):
    m = Model("UpperCabinets")
    m.box(-length / 2, 0, 0, length / 2, 0.7, 0.35, "m_panel", faces={"+z": None})
    n = max(1, round(length / 0.6))
    seg = length / n
    for i in range(n):
        x0 = -length / 2 + i * seg
        m.quad("m_cabinet_front", [(x0 + seg, 0, 0.35), (x0, 0, 0.35), (x0, 0.7, 0.35), (x0 + seg, 0.7, 0.35)],
               (0, 0, 1), [(0, 0), (0.5, 0), (0.5, 1), (0, 1)])
    return m


def coffee_machine():
    m = Model("CoffeeMachine")   # sits on the counter, centred, back toward -Z
    m.box(-0.18, 0, -0.2, 0.18, 0.48, 0.2, "m_dark", faces={"+z": "m_coffee"}, stretch=True)
    m.box(-0.18, 0.48, -0.2, 0.18, 0.52, 0.2, "m_metal")
    return m


def microwave():
    m = Model("Microwave")
    m.box(-0.25, 0, -0.18, 0.25, 0.3, 0.18, "m_white", faces={"+z": "m_microwave"}, stretch=True)
    return m


def cup_stack():
    m = Model("CupStack")
    for i, (x, z) in enumerate([(0, 0), (0.09, 0.02), (-0.08, 0.04)]):
        m.cylinder(x, z, 0.04, 0, 0.1 + 0.05 * (i % 2), "m_cup", n=8, r_top=0.045)
    return m


def donut_box():
    m = Model("DonutBox")   # open box with six donuts
    m.box(-0.22, 0, -0.17, 0.22, 0.06, 0.17, "m_donutbox", stretch=True)
    m.box(-0.22, 0.06, -0.18, 0.22, 0.30, -0.17, "m_donutbox", stretch=True)   # open lid at the back
    mats = ["m_donut_pink", "m_donut_choc", "m_donut_vanilla"]
    k = 0
    for x in (-0.14, 0.0, 0.14):
        for z in (-0.07, 0.07):
            m.torus(x, 0.085, z, 0.045, 0.025, mats[k % 3], "m_dough", seg=10, side=6)
            k += 1
    return m


def donut_plate():
    m = Model("DonutPlate")
    m.cylinder(0, 0, 0.14, 0, 0.015, "m_white", n=12)
    m.torus(-0.05, 0.04, 0.0, 0.045, 0.025, "m_donut_pink", "m_dough", seg=10, side=6)
    m.torus(0.06, 0.04, 0.03, 0.045, 0.025, "m_donut_choc", "m_dough", seg=10, side=6)
    m.cylinder(0.02, -0.09, 0.04, 0.015, 0.12, "m_cup", n=8, r_top=0.045)
    return m


def fridge():
    m = Model("Fridge")
    m.box(-0.4, 0, 0, 0.4, 1.9, 0.72, "m_white", faces={"+z": "m_fridge"}, stretch=True)
    return m


def vending(name, mat):
    m = Model(name)
    m.box(-0.5, 0, 0, 0.5, 1.9, 0.85, "m_metal", faces={"+z": mat}, stretch=True)
    m.box(-0.5, 1.9, 0, 0.5, 1.93, 0.85, "m_glow_cyan" if "Drink" in name else "m_glow_green")
    return m


def water_cooler():
    m = Model("WaterCooler")
    m.box(-0.17, 0, 0.02, 0.17, 1.0, 0.36, "m_white")
    m.box(-0.06, 0.8, 0.36, 0.06, 0.86, 0.39, "m_glow_cyan")
    m.cylinder(0, 0.19, 0.14, 1.0, 1.42, "m_water", n=10, r_top=0.1)
    return m


def cafe_table():
    m = Model("CafeTable")
    m.cylinder(0, 0, 0.45, 0.72, 0.75, "m_table", n=16, cap="m_table")
    m.cylinder(0, 0, 0.04, 0.02, 0.72, "m_metal", n=8)
    m.cylinder(0, 0, 0.25, 0, 0.02, "m_metal", n=12)
    return m


def sofa():
    m = Model("Sofa")   # back against the wall (z = 0), seat faces +Z
    W = 2.2
    m.box(-W / 2, 0, 0, W / 2, 0.42, 0.85, "m_fabric_purple")
    m.box(-W / 2, 0.42, 0, W / 2, 0.85, 0.22, "m_fabric_purple")
    for sx in (-1, 1):
        m.box(sx * W / 2 - (0.18 if sx > 0 else 0), 0.42, 0, sx * W / 2 + (0 if sx > 0 else 0.18), 0.62, 0.85, "m_fabric_purple")
    m.box(-W / 2 + 0.2, 0.42, 0.22, W / 2 - 0.2, 0.5, 0.82, "m_fabric")
    return m


def coffee_table():
    m = Model("CoffeeTable")
    m.box(-0.55, 0.38, -0.3, 0.55, 0.42, 0.3, "m_table")
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box(sx * 0.48 - 0.03, 0, sz * 0.23 - 0.03, sx * 0.48 + 0.03, 0.38, sz * 0.23 + 0.03, "m_metal")
    return m


def bin_model(name, mat):
    m = Model(name)
    m.box(-0.18, 0, -0.18, 0.18, 0.7, 0.18, mat, faces={"+z": mat}, stretch=True)
    m.box(-0.19, 0.7, -0.19, 0.19, 0.74, 0.19, "m_metal")
    return m


# ---- communications center ----
def station(name, mon_a, mon_b):
    """Operator station: desk 1.3 x 0.8, two monitors facing +Z (the operator sits at +Z)."""
    m = Model(name)
    W, D, H = 1.3, 0.8, 0.76
    m.box(-W / 2, H - 0.04, -D / 2, W / 2, H, D / 2, "m_table")
    m.box(-W / 2, 0, -D / 2, W / 2, H - 0.04, -D / 2 + 0.06, "m_metal")             # modesty panel (far side)
    for sx in (-1, 1):
        m.box(sx * W / 2 - (0.05 if sx > 0 else 0), 0, -D / 2, sx * W / 2 + (0 if sx > 0 else 0.05), H - 0.04, D / 2, "m_metal")
    m.box(-W / 2, H, -D / 2, W / 2, H + 0.12, -D / 2 + 0.12, "m_metal", faces={"+z": "m_console"}, stretch=True)
    for cx, mat in ((0.3, mon_a), (-0.3, mon_b)):
        m.box(cx - 0.03, H, -0.22, cx + 0.03, H + 0.18, -0.18, "m_metal")
        m.box(cx - 0.29, H + 0.16, -0.2, cx + 0.29, H + 0.52, -0.16, "m_metal")
        m.picture(mat, 0.54, 0.32, cx, H + 0.34, -0.155)
    m.box(-0.22, H, 0.05, 0.22, H + 0.02, 0.2, "m_dark")                                 # keyboard
    return m


def comms_rack():
    m = Model("CommsRack")
    m.box(-0.35, 0, 0, 0.35, 2.0, 0.9, "m_metal", faces={"+z": "m_rack_comms"}, stretch=True)
    m.box(-0.35, 2.0, 0, 0.35, 2.03, 0.9, "m_glow_green")
    return m


def plush():
    """Small original blocky chibi plush: red drill twintails (Teto easter egg). ~0.36 m tall."""
    m = Model("TetoPlush")
    m.box(-0.07, 0, -0.06, 0.07, 0.03, 0.06, "m_plush_outfit")                      # feet/base
    m.box(-0.08, 0.03, -0.06, 0.08, 0.15, 0.06, "m_plush_outfit")                   # body
    m.box(-0.081, 0.11, -0.061, 0.081, 0.13, 0.061, "m_plush_trim")                 # belt
    m.box(-0.03, 0.13, 0.06, 0.03, 0.15, 0.065, "m_plush_trim")                     # tie
    for sx in (-1, 1):
        m.box(min(sx * 0.08, sx * 0.11), 0.06, -0.025, max(sx * 0.08, sx * 0.11), 0.14, 0.025, "m_plush_skin")  # arms
    m.box(-0.1, 0.15, -0.09, 0.1, 0.33, 0.09, "m_plush_skin", faces={"+z": None})   # head
    m.quad("m_plush_face", [(0.1, 0.15, 0.09), (-0.1, 0.15, 0.09), (-0.1, 0.33, 0.09), (0.1, 0.33, 0.09)], (0, 0, 1))
    m.box(-0.105, 0.29, -0.095, 0.105, 0.35, 0.095, "m_plush_hair")                  # hair cap
    m.box(-0.105, 0.17, -0.095, 0.105, 0.33, -0.08, "m_plush_hair")                  # back hair
    m.box(-0.015, 0.35, -0.01, 0.015, 0.39, 0.02, "m_plush_hair")                    # ahoge
    for sx in (-1, 1):
        x = sx * 0.125
        m.box(x - 0.025, 0.27, -0.03, x + 0.025, 0.33, 0.03, "m_plush_hair_dark")    # tie point
        for i, r in enumerate((0.05, 0.042, 0.034, 0.024)):                         # drill twintail coils
            y = 0.25 - i * 0.055
            m.cylinder(x, 0, r, y - 0.05, y, "m_plush_hair" if i % 2 == 0 else "m_plush_hair_dark", n=8, r_top=r * 0.75)
        m.cone_y(x, 0.03, 0.0, 0.02, 0.05, "m_plush_hair", n=6)
    return m


# ---- data analysis ----
def work_desk(name, mons):
    """Wall desk 1.6 x 0.75, back at z = 0, monitors face +Z toward the chair."""
    m = Model(name)
    W, D, H = 1.6, 0.75, 0.76
    m.box(-W / 2, H - 0.04, 0, W / 2, H, D, "m_table")
    for sx in (-1, 1):
        m.box(sx * W / 2 - (0.05 if sx > 0 else 0), 0, 0, sx * W / 2 + (0 if sx > 0 else 0.05), H - 0.04, D, "m_metal")
    m.box(-W / 2, 0.3, 0, W / 2, H - 0.04, 0.04, "m_metal")
    n = len(mons)
    for i, mat in enumerate(mons):
        cx = (i - (n - 1) / 2) * -0.5
        m.box(cx - 0.03, H, 0.12, cx + 0.03, H + 0.16, 0.16, "m_metal")
        m.box(cx - 0.25, H + 0.14, 0.12, cx + 0.25, H + 0.46, 0.15, "m_metal")
        m.picture(mat, 0.46, 0.28, cx, H + 0.30, 0.155)
    m.box(-0.22, H, 0.4, 0.22, H + 0.02, 0.55, "m_dark")
    return m


def touch_table():
    m = Model("TouchTable")
    W, D, H = 2.4, 0.9, 0.95
    m.box(-W / 2, H - 0.06, -D / 2, W / 2, H, D / 2, "m_metal", faces={"+y": None})
    m.picture_up("m_table_map", W - 0.08, D - 0.08, 0, H + 0.002, 0)
    m.box(-W / 2, H, -D / 2, W / 2, H + 0.002, -D / 2 + 0.04, "m_glow_cyan")
    m.box(-W / 2, H, D / 2 - 0.04, W / 2, H + 0.002, D / 2, "m_glow_cyan")
    m.box(-W / 2 + 0.3, 0, -0.2, W / 2 - 0.3, H - 0.06, 0.2, "m_metal")
    return m


def printer():
    m = Model("Printer")
    m.box(-0.3, 0, 0, 0.3, 0.6, 0.5, "m_metal")
    m.box(-0.28, 0.6, 0.02, 0.28, 0.9, 0.48, "m_white", faces={"+z": "m_printer"}, stretch=True)
    return m


# ---- tech room ----
def server_rack():
    m = Model("ServerRack")
    m.box(-0.3, 0, 0, 0.3, 2.2, 1.0, "m_dark", faces={"+z": "m_server"}, stretch=True)
    m.box(-0.3, 2.2, 0, 0.3, 2.22, 1.0, "m_metal")
    return m


def crac():
    m = Model("CoolingUnit")
    m.box(-0.5, 0, 0, 0.5, 2.0, 0.9, "m_white", faces={"+z": "m_crac"}, stretch=True)
    return m


def cable_tray(length):
    m = Model("CableTray")   # hangs from the ceiling; origin on the ceiling surface, runs along X
    drop = ROOM_H - 2.55
    m.box(-length / 2, -drop - 0.08, -0.25, length / 2, -drop, 0.25, "m_metal", faces={"+y": "m_dark"})
    for i in range(int(length // 1.5) + 1):
        x = -length / 2 + 0.1 + i * ((length - 0.2) / max(1, int(length // 1.5)))
        for sz in (-0.22, 0.22):
            m.box(x - 0.01, -drop, sz - 0.01, x + 0.01, 0, sz + 0.01, "m_metal")
    return m


def floor_tiles(w, d):
    m = Model("RaisedFloor")
    m.box(0, 0, 0, w, 0.012, d, "m_floor_tile", tile=0.6)
    return m


def extinguisher():
    m = Model("Extinguisher")
    m.box(-0.12, 0.25, 0, 0.12, 0.85, 0.04, "m_metal")
    m.cylinder(0, 0.13, 0.08, 0.3, 0.8, "m_red", n=10)
    m.box(-0.03, 0.8, 0.1, 0.03, 0.88, 0.16, "m_dark")
    return m


def build_models(monitors):
    mons = monitors
    models = [
        chair(), office_chair(), plant(), ceiling_light(), conf_table(), rug(),
        panel("Display", 2.4, 1.4, "m_screen_main", depth=0.1),
        panel("Whiteboard", 2.0, 1.2, "m_whiteboard", depth=0.06),
        panel("StatusScreen", 1.0, 0.6, "m_screen_status", depth=0.06),
        panel("Banner", 1.2, 1.5, "m_banner", depth=0.04),
        panel("Poster", 0.7, 0.9, "m_patch", depth=0.04, frame=0.03),
        wall_cabinet("StorageCabinet", 1.6, 0.5, 2.0, handles=(-0.06, 0.06)),
        wall_cabinet("Credenza", 2.4, 0.45, 0.75, handles=(-0.66, -0.54, 0.54, 0.66)),
        door_leaf(1.8), door_leaf(1.6), door_leaf(2.4, double=True),
        # break room
        counter(4.2), upper_cabinets(4.2), coffee_machine(), microwave(), cup_stack(), donut_box(), donut_plate(),
        fridge(), vending("VendingSnacks", "m_vend_snack"), vending("VendingDrinks", "m_vend_drink"),
        water_cooler(), cafe_table(), sofa(), coffee_table(),
        bin_model("TrashBin", "m_bin_grey"), bin_model("RecycleBin", "m_bin_recycle"),
        panel("MenuBoard", 1.2, 0.9, "m_menu", depth=0.04),
        panel("BreakPoster", 0.7, 0.96, "m_poster_break", depth=0.03, frame=0.03),
        panel("NewsTV", 1.6, 0.9, "m_tv_news", depth=0.08),
        # communications center
        station("Station_A", mons[0], mons[1]), station("Station_B", mons[2], mons[3]),
        station("Station_C", mons[1], mons[3]),
        panel("VideoWall_Orbit", 3.16, 2.86, "m_wall_orbit", depth=0.02, frame=0),
        panel("VideoWall_Signal", 3.16, 2.86, "m_wall_signal", depth=0.02, frame=0),
        panel("VideoWall_Telemetry", 3.16, 2.86, "m_wall_telemetry", depth=0.02, frame=0),
        panel("MissionClock", 1.6, 0.35, "m_clock", depth=0.05),
        comms_rack(), plush(),
        wall_cabinet("FilingCabinet", 0.5, 0.6, 1.3, front_mat="m_filing", top_strip=False, body="m_panel"),
        # data analysis
        work_desk("AnalystDesk", [mons[0], "m_chart_bars", mons[3]]),
        work_desk("AnalystDesk_B", [mons[2], "m_chart_scatter", mons[1]]),
        touch_table(), printer(),
        panel("Chart_Bars", 2.0, 1.1, "m_chart_bars", depth=0.06),
        panel("Chart_Pie", 2.0, 1.1, "m_chart_pie", depth=0.06),
        panel("Chart_Scatter", 2.0, 1.1, "m_chart_scatter", depth=0.06),
        panel("Chart_Heat", 2.0, 1.1, "m_chart_heat", depth=0.06),
        panel("KPIBoard", 1.2, 0.9, "m_kpi", depth=0.05),
        # tech room
        server_rack(), crac(), cable_tray(8.0), floor_tiles(ROOM_W, 3.55), extinguisher(),
        panel("WarningSign", 0.5, 0.375, "m_warning", depth=0.02, frame=0.02),
        panel("ServerStatus", 1.2, 0.66, "m_server_status", depth=0.06),
    ]
    out = {}
    for m in models:
        assert m.name not in out, m.name
        m.write(os.path.join(MODEL_DIR, m.name + ".obj"))
        out[m.name] = m
    return out


def write_mtl():
    lines = []
    for mat, tex in sorted(MATERIALS.items()):
        lines += ["newmtl " + mat, "Ka 1 1 1", "Kd 1 1 1", "Ks 0 0 0", "map_Kd ../Textures/%s.png" % tex, ""]
    with open(os.path.join(MODEL_DIR, MTL_NAME), "w") as fh:
        fh.write("\n".join(lines))


# ------------------------------------------------------------------ rooms
# Facility OBJ coordinates. Every room spans x -36.05 (far wall) .. -24.85 (door wall).
# keepouts: (wall, from, to, y0, y1, label). Walls: E = door wall (x = 0), W = far wall (x = ROOM_W),
# S = z 0, N = z D. "from/to" run along the wall (z for E/W, x for N/S); heights are above the floor.
ROOMS = [
    dict(key="BreakRoom", label="Break Room", facility="LLASO_L2_BreakRoom", z0=13.20, z1=20.00,
         door=(15.80, 17.60), double=False,
         keepouts=[("W", 0.80, 3.40, 0.60, 3.90, "window"), ("W", 3.80, 6.40, 0.60, 3.90, "window")],
         builtin_lights=True),
    dict(key="MeetingRoom", label="Meeting Room", facility="LLASO_L2_ConferenceRoom", z0=20.20, z1=26.25,
         door=(22.30, 24.10), double=False,
         keepouts=[("W", 1.20, 4.80, 0.60, 3.90, "window"), ("W", 0.60, 2.80, 1.05, 3.95, "accent panel")],
         builtin_lights=False),
    dict(key="CommunicationsCenter", label="Communications Center", facility="LLASO_L2_MissionControl",
         z0=29.25, z1=43.00, door=(30.00, 32.40), double=True,
         keepouts=[("E", 4.35, 11.55, 0.60, 4.00, "corridor window")],
         builtin_lights=True),
    dict(key="DataAnalysis", label="Data Analysis", facility="LLASO_L2_Communications", z0=43.20, z1=48.50,
         door=(45.00, 46.80), double=False,
         keepouts=[("W", 1.40, 3.40, 0.95, 3.25, "window")], builtin_lights=False),
    dict(key="TechRoom", label="Tech Room", facility="LLASO_L2_ServerRoom", z0=48.70, z1=52.25,
         door=(49.70, 51.30), double=False, keepouts=[], builtin_lights=False),
]
for _r in ROOMS:
    _r["D"] = round(_r["z1"] - _r["z0"], 3)
    _r["door_lo"] = round(_r["door"][0] - _r["z0"], 3)
    _r["door_hi"] = round(_r["door"][1] - _r["z0"], 3)
    _r["door_w"] = round(_r["door_hi"] - _r["door_lo"], 3)

FACE_N, FACE_E, FACE_S, FACE_W = 0, 90, 180, 270   # +Z, +X (toward far wall), -Z, -X (toward door wall)


def P(name, model, x, y, z, rot=0, kind="floor"):
    return dict(name=name, model=model, x=round(x, 3), y=round(y, 3), z=round(z, 3), rot=rot, kind=kind)


def on_wall(name, model, wall, along, y, D, kind="wall", inset=0.0):
    """Model with its back at z = 0, mounted on a wall (or standing against it, kind="floor")."""
    if wall == "S":
        return P(name, model, along, y, inset, FACE_N, kind)
    if wall == "N":
        return P(name, model, along, y, D - inset, FACE_S, kind)
    if wall == "E":
        return P(name, model, inset, y, along, FACE_E, kind)
    return P(name, model, ROOM_W - inset, y, along, FACE_W, kind)


def lights(cx_list, cz_list):
    out, i = [], 1
    for x in cx_list:
        for z in cz_list:
            out.append(P("CeilingLight%d" % i, "CeilingLight", x, ROOM_H, z, 0, "ceiling"))
            i += 1
    return out


def layout_meeting(r):
    D, cx, cz = r["D"], ROOM_W / 2, r["D"] / 2
    out = [P("Rug", "Rug", cx, 0, cz, 0, "cover"), P("ConferenceTable", "ConferenceTable", cx, 0, cz)]
    side = 1.3 / 2 + 0.42
    for i, x in enumerate([cx - 1.35, cx - 0.45, cx + 0.45, cx + 1.35]):
        out.append(P("Chair_North%d" % (i + 1), "Chair", x, 0, cz + side, FACE_S))
        out.append(P("Chair_South%d" % (i + 1), "Chair", x, 0, cz - side, FACE_N))
    out.append(P("Chair_DoorEnd", "Chair", cx - 2.25, 0, cz, FACE_E))
    out.append(P("Chair_WindowEnd", "Chair", cx + 2.25, 0, cz, FACE_W))
    out += [on_wall("Credenza", "Credenza", "N", cx, 0, D, "floor"),
            on_wall("Display", "Display", "N", cx, 1.95, D),
            on_wall("Poster_DoorSide", "Poster", "N", cx - 3.0, 1.75, D),
            on_wall("Poster_WindowSide", "Poster", "N", cx + 3.0, 1.75, D),
            on_wall("Whiteboard", "Whiteboard", "S", cx, 1.6, D),
            on_wall("StorageCabinet", "StorageCabinet", "S", 9.0, 0, D, "floor"),
            on_wall("Banner", "Banner", "E", 1.0, 1.75, D),
            on_wall("StatusScreen", "StatusScreen", "E", 5.0, 1.6, D),
            P("Plant_North", "Plant", ROOM_W - 0.45, 0, D - 0.45),
            P("Plant_South", "Plant", ROOM_W - 0.45, 0, 0.35),
            P("Plant_Door", "Plant", 0.45, 0, D - 0.45)]
    out += lights([cx - 3.0, cx, cx + 3.0], [cz - 1.5, cz + 1.5])
    return out


def layout_break(r):
    D = r["D"]
    cx_counter = 2.75
    out = [on_wall("Counter", "Counter", "S", cx_counter, 0, D, "floor"),
           on_wall("UpperCabinets", "UpperCabinets", "S", cx_counter, 1.55, D),
           P("CoffeeMachine", "CoffeeMachine", 2.05, COUNTER_H, 0.32, FACE_N, "on"),
           P("CupStack", "CupStack", 2.5, COUNTER_H, 0.35, FACE_N, "on"),
           P("Microwave", "Microwave", 3.15, COUNTER_H, 0.3, FACE_N, "on"),
           P("DonutBox", "DonutBox", 1.25, COUNTER_H, 0.36, FACE_N, "on"),
           on_wall("Fridge", "Fridge", "S", 5.35, 0, D, "floor"),
           P("TrashBin", "TrashBin", 6.05, 0, 0.25),
           P("RecycleBin", "RecycleBin", 6.5, 0, 0.25),
           on_wall("MenuBoard", "MenuBoard", "S", 8.0, 1.7, D),
           on_wall("VendingSnacks", "VendingSnacks", "N", 1.4, 0, D, "floor"),
           on_wall("VendingDrinks", "VendingDrinks", "N", 2.55, 0, D, "floor"),
           on_wall("WaterCooler", "WaterCooler", "N", 3.55, 0, D, "floor"),
           on_wall("Sofa", "Sofa", "N", 7.4, 0, D, "floor"),
           P("CoffeeTable", "CoffeeTable", 7.4, 0, D - 1.45),
           on_wall("NewsTV", "NewsTV", "N", 7.4, 1.95, D),
           on_wall("BreakPoster", "BreakPoster", "E", 5.6, 1.65, D),
           on_wall("BreakPoster_2", "BreakPoster", "N", 4.6, 1.7, D),
           P("Plant_South", "Plant", ROOM_W - 0.45, 0, 0.4),
           P("Plant_Door", "Plant", 0.42, 0, D - 0.4)]
    for t, (tx, tz) in enumerate([(5.0, 2.9), (8.3, 2.9)]):
        out.append(P("CafeTable%d" % (t + 1), "CafeTable", tx, 0, tz))
        for c, (dx, dz, rot) in enumerate([(0, -0.7, FACE_N), (0, 0.7, FACE_S), (-0.7, 0, FACE_E), (0.7, 0, FACE_W)]):
            out.append(P("CafeChair%d_%d" % (t + 1, c + 1), "Chair", tx + dx, 0, tz + dz, rot))
        out.append(P("DonutPlate%d" % (t + 1), "DonutPlate", tx, 0.75, tz, 30 * t, "on"))
    return out


def layout_comms(r):
    D = r["D"]
    out = []
    # video wall: one screen in front of each of the facility's three built-in wall panels
    for name, z in [("VideoWall_Orbit", 3.35), ("VideoWall_Signal", 6.75), ("VideoWall_Telemetry", 10.15)]:
        out.append(on_wall(name, name, "W", z, 2.60, D, inset=0.05))
    # three rows of operator stations facing the video wall, two banks per row with a centre aisle
    rows = [("Row1", 8.6), ("Row2", 6.3), ("Row3", 4.0)]
    banks = [1.85, 3.15, 4.45, 5.75, 7.85, 9.15, 10.45, 11.75]
    kinds = ["Station_A", "Station_B", "Station_C"]
    for ri, (rn, x) in enumerate(rows):
        for si, z in enumerate(banks):
            out.append(P("%s_Station%d" % (rn, si + 1), kinds[(ri + si) % 3], x, 0, z, FACE_W))
            out.append(P("%s_Chair%d" % (rn, si + 1), "OfficeChair", x - 0.72, 0, z, FACE_E))
    out.append(on_wall("MissionClock", "MissionClock", "N", 6.3, 3.3, D))
    for i, x in enumerate([0.75, 1.5, 2.25, 3.0]):
        out.append(on_wall("CommsRack%d" % (i + 1), "CommsRack", "N", x, 0, D, "floor"))
    out.append(on_wall("FilingCabinet", "FilingCabinet", "N", ROOM_W - 0.4, 0, D, "floor"))
    out.append(P("TetoPlush", "TetoPlush", ROOM_W - 0.4, 1.3, D - 0.3, 205, "on"))
    out.append(P("Plant_SouthFar", "Plant", ROOM_W - 0.45, 0, 0.45))
    out.append(P("Plant_NorthDoor", "Plant", 0.45, 0, D - 1.35))
    out.append(on_wall("Banner", "Banner", "S", 2.2, 1.9, D))
    return out


def layout_data(r):
    D = r["D"]
    out = []
    for i, x in enumerate([1.6, 3.5, 5.4, 7.3]):
        out.append(on_wall("DeskNorth%d" % (i + 1), "AnalystDesk" if i % 2 == 0 else "AnalystDesk_B", "N", x, 0, D, "floor"))
        out.append(P("ChairNorth%d" % (i + 1), "OfficeChair", x, 0, D - 1.05, FACE_N))
        out.append(on_wall("DeskSouth%d" % (i + 1), "AnalystDesk_B" if i % 2 == 0 else "AnalystDesk", "S", x, 0, D, "floor"))
        out.append(P("ChairSouth%d" % (i + 1), "OfficeChair", x, 0, 1.05, FACE_S))
    out += [on_wall("Chart_Bars", "Chart_Bars", "N", 2.55, 2.2, D),
            on_wall("Chart_Pie", "Chart_Pie", "N", 6.35, 2.2, D),
            on_wall("Chart_Scatter", "Chart_Scatter", "S", 2.55, 2.2, D),
            on_wall("Chart_Heat", "Chart_Heat", "S", 6.35, 2.2, D),
            P("TouchTable", "TouchTable", 6.0, 0, D / 2, FACE_N),
            on_wall("KPIBoard", "KPIBoard", "E", 4.45, 1.65, D),
            on_wall("Printer", "Printer", "N", 9.1, 0, D, "floor"),
            on_wall("FilingCabinet_North", "FilingCabinet", "W", D - 0.6, 0, D, "floor"),
            on_wall("FilingCabinet_South", "FilingCabinet", "W", 0.6, 0, D, "floor"),
            P("Plant_Door", "Plant", 0.45, 0, 0.45),
            P("Plant_Far", "Plant", 9.0, 0, 0.45)]
    out += lights([2.8, 5.6, 8.4], [D / 2])
    return out


def layout_tech(r):
    D = r["D"]
    out = [P("RaisedFloor", "RaisedFloor", 0, 0, 0, 0, "cover")]
    xs = [2.3 + 0.62 * i for i in range(13)]
    for i, x in enumerate(xs):
        out.append(on_wall("RackSouth%02d" % (i + 1), "ServerRack", "S", x, 0.012, D, "floor"))
        out.append(on_wall("RackNorth%02d" % (i + 1), "ServerRack", "N", x, 0.012, D, "floor"))
    mid = (xs[0] + xs[-1]) / 2
    out += [P("CableTray_South", "CableTray", mid, ROOM_H, 0.5, 0, "ceiling"),
            P("CableTray_North", "CableTray", mid, ROOM_H, D - 0.5, 0, "ceiling"),
            on_wall("CoolingUnit_South", "CoolingUnit", "W", 0.6, 0.012, D, "floor"),
            on_wall("CoolingUnit_North", "CoolingUnit", "W", D - 0.6, 0.012, D, "floor"),
            on_wall("ServerStatus", "ServerStatus", "W", D / 2, 1.7, D),
            on_wall("WarningSign", "WarningSign", "E", 0.45, 1.6, D),
            on_wall("Extinguisher", "Extinguisher", "E", D - 0.35, 0, D, "floor")]
    out += lights([3.0, 6.0, 9.0], [D / 2])
    return out


LAYOUTS = {"MeetingRoom": layout_meeting, "BreakRoom": layout_break, "CommunicationsCenter": layout_comms,
           "DataAnalysis": layout_data, "TechRoom": layout_tech}


# ------------------------------------------------------------------ C# layout table

def cs_v(x, y, z):
    return "new Vector3(%.3ff, %.3ff, %.3ff)" % (x, y, z)


def write_layout_cs(plans):
    L = ["// Generated by tools/build_l2_rooms.py. Edit the Python script and run it again.",
         "// Room frame (metres): origin = floor corner of the room's DOOR wall and SOUTH wall,",
         "// +X = door wall -> far wall, +Z = south -> north. rotY: Unity yaw of the prop's front (+Z).",
         "using UnityEngine;", "", "namespace LLASO.Rooms", "{",
         "    public static class L2RoomLayout", "    {",
         "        public struct Placement { public string name; public string model; public Vector3 position; public float rotY; }",
         "",
         "        public class Room",
         "        {",
         "            public string key;            // name of the room's parent object in the hierarchy",
         "            public string facilityMesh;   // matching object inside LLASO_Facility.obj",
         "            public float objZ0;           // OBJ z of the room's south interior face",
         "            public Vector3 size;          // depth (x), height (y), width (z)",
         "            public float doorLo, doorHi;  // door opening along the door wall (room frame z)",
         "            public bool doubleDoor;",
         "            public string doorModel;",
         "            public Placement[] placements;",
         "        }", "",
         "        // OBJ file x of every room's door wall (interior face) and the level-2 floor height.",
         "        public const float ObjDoorWallX = -24.85f;",
         "        public const float ObjFloorY = 4.35f;",
         "        public const float WallThickness = %.2ff;" % WALL_T,
         "        public const float DoorHeight = %.2ff;" % DOOR_H,
         "        public const float DoorGap = %.3ff;" % DOOR_GAP, "",
         "        public static readonly Room[] Rooms = new Room[]", "        {"]
    for r, entries in plans:
        L += ["            new Room",
              "            {",
              '                key = "%s", facilityMesh = "%s", objZ0 = %.3ff,' % (r["key"], r["facility"], r["z0"]),
              "                size = %s, doorLo = %.3ff, doorHi = %.3ff, doubleDoor = %s, doorModel = \"%s\"," % (
                  cs_v(ROOM_W, ROOM_H, r["D"]), r["door_lo"], r["door_hi"], "true" if r["double"] else "false",
                  door_model_name(r["door_w"], r["double"])),
              "                placements = new Placement[]", "                {"]
        for e in entries:
            L.append('                    new Placement { name = "%s", model = "%s", position = %s, rotY = %.1ff },' % (
                e["name"], e["model"], cs_v(e["x"], e["y"], e["z"]), e["rot"]))
        L += ["                }", "            },"]
    L += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "L2RoomLayout.cs"), "w") as fh:
        fh.write("\n".join(L))


# ------------------------------------------------------------------ checks

def rot_xz(lx, lz, rot):
    th = math.radians(rot)
    return lx * math.cos(th) + lz * math.sin(th), -lx * math.sin(th) + lz * math.cos(th)


def footprint(m, e):
    pts = []
    for lx, lz in [(m.lo[0], m.lo[2]), (m.hi[0], m.lo[2]), (m.hi[0], m.hi[2]), (m.lo[0], m.hi[2])]:
        dx, dz = rot_xz(lx, lz, e["rot"])
        pts.append((e["x"] + dx, e["z"] + dz))
    return (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))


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


def picture_reads(model_name, mat):
    """True if, after Unity's import, the picture faces +Z and reads left-to-right / bottom-to-top."""
    tris = read_obj_as_unity(os.path.join(MODEL_DIR, model_name + ".obj"))[mat]
    for pts, uvs in tris:
        if abs(pts[0][2] - pts[1][2]) > 1e-6 or abs(pts[0][2] - pts[2][2]) > 1e-6:
            continue
        (x0, y0, _), (x1, y1, _), (x2, y2, _) = pts
        (u0, v0), (u1, v1), (u2, v2) = uvs
        det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(det) < 1e-9:
            continue
        du_dx = ((u1 - u0) * (y2 - y0) - (u2 - u0) * (y1 - y0)) / det
        dv_dy = ((v2 - v0) * (x1 - x0) - (v1 - v0) * (x2 - x0)) / det
        cr_z = (x1 - x0) * (y2 - y0) - (y1 - y0) * (x2 - x0)
        return du_dx < 0 and dv_dy > 0 and cr_z > 0   # viewer at +Z has -X on the right
    return False


def table_reads(model_name, mat):
    tris = read_obj_as_unity(os.path.join(MODEL_DIR, model_name + ".obj"))[mat]
    pts, uvs = tris[0]
    (x0, _, z0), (x1, _, z1), (x2, _, z2) = pts
    (u0, v0), (u1, v1), (u2, v2) = uvs
    det = (x1 - x0) * (z2 - z0) - (x2 - x0) * (z1 - z0)
    du_dx = ((u1 - u0) * (z2 - z0) - (u2 - u0) * (z1 - z0)) / det
    dv_dz = ((v2 - v0) * (x1 - x0) - (v1 - v0) * (x2 - x0)) / det
    # Unity front: (b-a)x(c-a) has +Y component
    ny = (z1 - z0) * (x2 - x0) - (x1 - x0) * (z2 - z0)
    return du_dx < 0 and dv_dz < 0 and ny > 0


PICTURES = {"Display": "m_screen_main", "Whiteboard": "m_whiteboard", "StatusScreen": "m_screen_status",
            "Banner": "m_banner", "Poster": "m_patch", "MenuBoard": "m_menu", "BreakPoster": "m_poster_break",
            "NewsTV": "m_tv_news", "VideoWall_Orbit": "m_wall_orbit", "VideoWall_Signal": "m_wall_signal",
            "VideoWall_Telemetry": "m_wall_telemetry", "MissionClock": "m_clock", "Chart_Bars": "m_chart_bars",
            "Chart_Pie": "m_chart_pie", "Chart_Scatter": "m_chart_scatter", "Chart_Heat": "m_chart_heat",
            "KPIBoard": "m_kpi", "WarningSign": "m_warning", "ServerStatus": "m_server_status"}


def check_room(r, entries, models):
    D = r["D"]
    probs = []
    names = [e["name"] for e in entries]
    if len(set(names)) != len(names):
        probs.append("duplicate names")
    fl = [e for e in entries if e["kind"] == "floor"]
    boxes = {e["name"]: footprint(models[e["model"]], e) for e in entries}
    for i in range(len(fl)):
        for j in range(i + 1, len(fl)):
            a, b = boxes[fl[i]["name"]], boxes[fl[j]["name"]]
            if a[0] < b[2] - 0.01 and b[0] < a[2] - 0.01 and a[1] < b[3] - 0.01 and b[1] < a[3] - 0.01:
                probs.append("overlap %s / %s" % (fl[i]["name"], fl[j]["name"]))
    for e in entries:
        x0, z0, x1, z1 = boxes[e["name"]]
        if x0 < -0.005 or z0 < -0.005 or x1 > ROOM_W + 0.005 or z1 > D + 0.005:
            probs.append("outside room: " + e["name"])
        m = models[e["model"]]
        top = e["y"] + m.hi[1]
        if top > ROOM_H + 0.001:
            probs.append("through ceiling: " + e["name"])
    # door swing (hinges at the jambs, leaves sweep into the room)
    hz_n = r["door_hi"] - DOOR_GAP
    hz_s = r["door_lo"] + DOOR_GAP
    if r["double"]:
        lw = r["door_w"] / 2 - 1.5 * DOOR_GAP
        hinges = [(hz_n, -1), (hz_s, 1)]
    else:
        lw = r["door_w"] - 2 * DOOR_GAP
        hinges = [(hz_n, -1)]
    for e in fl:
        x0, z0, x1, z1 = boxes[e["name"]]
        for hz, sgn in hinges:
            nx = min(max(-WALL_T / 2, x0), x1)
            nz = min(max(min(hz, hz + sgn * lw), z0), z1)
            in_quadrant = (nz <= hz + 0.05) if sgn < 0 else (nz >= hz - 0.05)
            if math.hypot(nx + WALL_T / 2, nz - hz) < lw + 0.1 and in_quadrant:
                probs.append("in door swing: " + e["name"])
    # wall-mounted items: door opening, keep-outs, sensible height
    for e in entries:
        if e["kind"] != "wall":
            continue
        m = models[e["model"]]
        x0, z0, x1, z1 = boxes[e["name"]]
        y0, y1 = e["y"] + m.lo[1], e["y"] + m.hi[1]
        wall = "E" if x0 < 0.3 else "W" if x1 > ROOM_W - 0.3 else "S" if z0 < 0.3 else "N"
        a0, a1 = (z0, z1) if wall in "EW" else (x0, x1)
        if wall == "E" and a1 > r["door_lo"] - 0.1 and a0 < r["door_hi"] + 0.1 and y0 < DOOR_H + 0.2:
            probs.append("over the door: " + e["name"])
        for kw, k0, k1, ky0, ky1, label in r["keepouts"]:
            if kw == wall and a1 > k0 and a0 < k1 and y1 > ky0 and y0 < ky1 and not e["name"].startswith("VideoWall"):
                probs.append("covers %s: %s" % (label, e["name"]))
        if y0 < 0.3:
            probs.append("too low: " + e["name"])
    # floor items in front of windows that rise above the sill
    for e in fl:
        m = models[e["model"]]
        x0, z0, x1, z1 = boxes[e["name"]]
        y1 = e["y"] + m.hi[1]
        for kw, k0, k1, ky0, ky1, label in r["keepouts"]:
            near = (kw == "W" and x1 > ROOM_W - 0.4) or (kw == "E" and x0 < 0.4)
            if near and z1 > k0 and z0 < k1 and y1 > ky0 + 0.05:
                probs.append("blocks %s: %s" % (label, e["name"]))
    # seats face their table / station
    return probs


def check_pictures():
    out = {}
    for model, mat in PICTURES.items():
        out[model] = picture_reads(model, mat)
    for st in ("Station_A", "Station_B", "Station_C"):
        out[st] = all(picture_reads(st, mat) for mat in models_mats(st) if mat.startswith("m_mon"))
    out["TouchTable"] = table_reads("TouchTable", "m_table_map")
    out["TetoPlush face"] = picture_reads("TetoPlush", "m_plush_face")
    return out


def models_mats(name):
    return list(read_obj_as_unity(os.path.join(MODEL_DIR, name + ".obj")).keys())


# ------------------------------------------------------------------ preview

COLORS = {"floor": "#1b51df", "wall": "#2bb9de", "on": "#0ad600", "cover": "#10162f", "ceiling": None}


def preview(plans, models):
    total_z = ROOMS[-1]["z1"] - ROOMS[0]["z0"] + 1
    fig, ax = plt.subplots(figsize=(total_z * 0.62, ROOM_W * 0.62 + 2.4), dpi=120)
    ax.set_facecolor("#05071a")
    fig.patch.set_facecolor("#05071a")
    zbase = ROOMS[0]["z0"]
    for r, entries in plans:
        oz = r["z0"] - zbase

        def T(x, z):   # draw: horizontal = facility z (south -> north), vertical = room x (door wall at bottom)
            return oz + z, x
        D = r["D"]
        ax.add_patch(Rectangle(T(0, 0), D, ROOM_W, fill=False, ec="#8d3adb", lw=2.5))
        ax.text(oz + D / 2, ROOM_W + 0.35, r["label"], color="white", fontsize=10, ha="center", weight="bold")
        ax.add_patch(Rectangle((oz + r["door_lo"], -WALL_T), r["door_w"], WALL_T, color="#0ad600"))
        for kw, k0, k1, ky0, ky1, label in r["keepouts"]:
            x = ROOM_W if kw == "W" else -0.12
            ax.add_patch(Rectangle((oz + k0, x), k1 - k0, 0.12, color="#8d3adb" if "accent" in label else "#7fd8ff"))
        for e in entries:
            if e["kind"] == "ceiling":
                continue
            x0, z0, x1, z1 = footprint(models[e["model"]], e)
            c = COLORS[e["kind"]]
            if e["model"] == "TetoPlush":
                c = "#ff4f7b"
            ax.add_patch(Rectangle(T(x0, z0), z1 - z0, x1 - x0, fc=c, ec="#ffffff", lw=0.3, alpha=0.9))
            if e["model"] in ("Chair", "OfficeChair"):
                fx, fz = math.sin(math.radians(e["rot"])), math.cos(math.radians(e["rot"]))
                cxp, czp = (x0 + x1) / 2, (z0 + z1) / 2
                ax.arrow(oz + czp, cxp, fz * 0.18, fx * 0.18, color="white", width=0.01, head_width=0.08)
            elif e["kind"] in ("floor", "wall") and "Rack" not in e["name"] and "Station" not in e["name"] \
                    and not e["name"].startswith(("Desk", "Chair")):
                ax.text(oz + (z0 + z1) / 2, (x0 + x1) / 2, e["name"].replace("_", "\n"), color="white", fontsize=4.5,
                        ha="center", va="center")
        # door swing arcs
        if r["double"]:
            lw = r["door_w"] / 2 - 1.5 * DOOR_GAP
            for hz, a0, a1 in [(r["door_hi"] - DOOR_GAP, 90, 180), (r["door_lo"] + DOOR_GAP, 0, 90)]:
                ax.add_patch(Arc((oz + hz, -WALL_T / 2), 2 * lw, 2 * lw, theta1=a0, theta2=a1,
                                 color="#0ad600", ls="--"))
        else:
            lw = r["door_w"] - 2 * DOOR_GAP
            hz = r["door_hi"] - DOOR_GAP
            ax.add_patch(Arc((oz + hz, -WALL_T / 2), 2 * lw, 2 * lw, theta1=90, theta2=180, color="#0ad600", ls="--"))
    ax.text(-1.2, ROOM_W / 2, "OFFICE\n(spawn)\n<- not\ntouched", color="#9aa", fontsize=8, ha="center", va="center")
    ax.text(total_z / 2, -1.0, "CORRIDOR side (doors, green)                      facility south -> north",
            color="#9aa", fontsize=8, ha="center")
    ax.text(total_z / 2, ROOM_W + 1.0, "Level 2 rooms, top view. Far (exterior) wall at the top; light blue = windows.",
            color="white", fontsize=9, ha="center")
    ax.set_xlim(-2.2, total_z)
    ax.set_ylim(-1.5, ROOM_W + 1.4)
    ax.set_aspect("equal")
    ax.axis("off")
    fig.savefig(PREVIEW_PATH, facecolor=fig.get_facecolor(), bbox_inches="tight")


def main():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
        for f in os.listdir(d):
            if f.endswith((".png", ".obj", ".mtl")) and d != SCRIPT_DIR:
                os.remove(os.path.join(d, f))
    monitors = make_textures()
    models = build_models(monitors)
    write_mtl()
    plans = []
    all_ok = True
    for r in ROOMS:
        entries = LAYOUTS[r["key"]](r)
        for e in entries:
            assert e["model"] in models, e["model"]
        plans.append((r, entries))
        probs = check_room(r, entries, models)
        all_ok &= not probs
        print("%-22s %3d props + door | %s" % (r["key"], len(entries), "; ".join(probs) or "OK"))
    pics = check_pictures()
    bad = [k for k, v in pics.items() if not v]
    print("pictures read correctly after Unity import: %d/%d %s" % (len(pics) - len(bad), len(pics), bad or ""))
    write_layout_cs(plans)
    preview(plans, models)
    print("models:", len(models), "| materials:", len(MATERIALS))
    return all_ok and not bad


if __name__ == "__main__":
    raise SystemExit(0 if main() else 1)
