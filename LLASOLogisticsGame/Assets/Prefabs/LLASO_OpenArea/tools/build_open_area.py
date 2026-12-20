#!/usr/bin/env python3
"""LLASO open area: asset generator (Pixel Packers style).

Decorates the main open hall of LLASO_MainFacility_v7 (object LLASO_Facility in the OBJ):
container bays, warehouse roll-up doors, catwalks, mezzanine, robot lanes, docking pads,
conveyors, chute, glass food lab, quarantine cage, safety gear and signs.

Writes into the LLASO_OpenArea folder (this file lives in LLASO_OpenArea/tools):
  Textures/*.png, Models/*.obj + OpenArea.mtl, Scripts/OpenAreaLayout.cs, layout_preview.png
Run: python3 tools/build_open_area.py   (needs Pillow and matplotlib)

AXES: models are designed in Unity space (left-handed, Y up), front = +Z. Unity's OBJ importer
negates X, so the writer pre-negates X; meshes arrive exactly as designed.

LAYOUT: placements are written in LLASO_Facility.obj file coordinates (metres) and converted to
the facility's Unity-local frame (x -> -x). Hall interior: x -16.85..16.86, z 3.46..50.9, floor y 0.
Yaw: 0 = faces file +Z (north, front entrance), 180 = faces the warehouse, 270 = faces file +X
(robot hangar side), 90 = faces file -X (corridor/level-2 side).
"""
import math
import os
import random

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Rectangle, Polygon  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
ASSET_ROOT = os.path.normpath(os.path.join(HERE, ".."))
TEX_DIR = os.path.join(ASSET_ROOT, "Textures")
MODEL_DIR = os.path.join(ASSET_ROOT, "Models")
SCRIPT_DIR = os.path.join(ASSET_ROOT, "Scripts")
PREVIEW_PATH = os.path.join(ASSET_ROOT, "layout_preview.png")
MTL_NAME = "OpenArea.mtl"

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
CARD = (196, 150, 96)

FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"
MATERIALS = {}


def font(size):
    try:
        return ImageFont.truetype(FONT_BOLD, size)
    except OSError:
        return ImageFont.load_default()


def ctext(d, box, text, size, fill, shadow=True):
    """Centred text inside box (x0, y0, x1, y1)."""
    f = font(size)
    l, t, r, b = d.textbbox((0, 0), text, font=f)
    x = (box[0] + box[2] - (r - l)) / 2 - l
    y = (box[1] + box[3] - (b - t)) / 2 - t
    if shadow and sum(fill) > 300:
        d.text((x + 1, y + 1), text, font=f, fill=BLACK)
    d.text((x, y), text, font=f, fill=fill)


def save(img, name, scale=2):
    if scale != 1:
        img = img.resize((img.width * scale, img.height * scale), Image.NEAREST)
    img.save(os.path.join(TEX_DIR, "tex_" + name + ".png"))
    MATERIALS["m_" + name] = "tex_" + name


def solid(name, col, size=8):
    save(Image.new("RGB", (size, size), col), name, scale=1)


def hatch(w, h, a, b, step=8):
    img = Image.new("RGB", (w, h), a)
    d = ImageDraw.Draw(img)
    for k in range(-h, w + h, step * 2):
        d.polygon([(k, 0), (k + step, 0), (k + step - h, h), (k - h, h)], fill=b)
    return img


def make_textures():
    rnd = random.Random(11)
    img = Image.new("RGB", (32, 32), STEEL)
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 8):
        d.line([(x, 0), (x, 31)], fill=(58, 66, 100))
    d.line([(0, 0), (31, 0)], fill=(90, 140, 190))
    save(img, "metal")
    img = Image.new("RGB", (32, 32), LIGHTSTEEL)
    ImageDraw.Draw(img).rectangle([0, 0, 31, 31], outline=(160, 168, 196))
    save(img, "panel")
    solid("steel_dark", (28, 32, 52))
    solid("white", WHITE)
    solid("black", (14, 14, 20))
    solid("purple", PURPLE)
    solid("blue", BLUE)
    solid("green", GREEN)
    solid("red", RED)
    solid("navy", NAVY)
    solid("chrome", (205, 212, 230))
    solid("rubber", (24, 24, 28))
    solid("cable_yellow", YELLOW)
    solid("cable_orange", ORANGE)
    solid("glass", (150, 215, 240))
    solid("glow_white", (255, 255, 240))
    solid("glow_amber", (255, 176, 20))
    solid("glow_green", (60, 255, 90))
    solid("glow_red", (255, 50, 50))
    solid("lane_navy", (16, 30, 84))
    img = Image.new("RGB", (16, 16), YELLOW)
    d = ImageDraw.Draw(img)
    for _ in range(10):
        x, y = rnd.randrange(16), rnd.randrange(16)
        d.point((x, y), fill=(225, 180, 20))
    save(img, "yellow")
    save(hatch(32, 32, YELLOW, (20, 20, 24), 8), "hazard")
    save(hatch(32, 32, RED, WHITE, 8), "hazard_red")
    save(Image.new("RGB", (8, 8), (225, 40, 50)), "tape_red", 1)
    # catwalk grating
    img = Image.new("RGB", (16, 16), (40, 44, 64))
    d = ImageDraw.Draw(img)
    for k in range(0, 16, 4):
        d.line([(k, 0), (k, 15)], fill=(120, 128, 160))
    d.line([(0, 0), (15, 0)], fill=(120, 128, 160))
    d.line([(0, 8), (15, 8)], fill=(120, 128, 160))
    save(img, "grate", 2)
    # deck plate (mezzanine)
    img = Image.new("RGB", (16, 16), (70, 76, 104))
    d = ImageDraw.Draw(img)
    for y in range(0, 16, 4):
        for x in range((y // 4) % 2 * 2, 16, 4):
            d.line([(x, y), (x + 1, y + 1)], fill=(130, 138, 170))
    save(img, "deckplate", 2)
    # galvanised duct
    img = Image.new("RGB", (32, 32), (170, 178, 196))
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 8):
        d.line([(x, 0), (x, 31)], fill=(150, 158, 178))
    d.line([(0, 31), (31, 31)], fill=(120, 126, 150))
    save(img, "duct")
    # roll-up door slats: blue with a purple band and green stripe
    img = Image.new("RGB", (32, 32), BLUE)
    d = ImageDraw.Draw(img)
    for y in range(0, 32, 4):
        d.line([(0, y), (31, y)], fill=(16, 56, 170))
        d.line([(0, y + 1), (31, y + 1)], fill=(70, 120, 240))
    save(img, "slats")
    img = Image.new("RGB", (32, 32), PURPLE)
    d = ImageDraw.Draw(img)
    for y in range(0, 32, 4):
        d.line([(0, y), (31, y)], fill=(110, 40, 180))
    d.rectangle([0, 14, 31, 17], fill=GREEN)
    save(img, "slats_band")
    # wood, cardboard, wrap
    img = Image.new("RGB", (16, 16), WOOD)
    d = ImageDraw.Draw(img)
    for y in (3, 8, 12):
        d.line([(0, y), (15, y)], fill=(140, 96, 50))
    save(img, "wood", 2)
    img = Image.new("RGB", (32, 32), CARD)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 14, 31, 17], fill=(170, 126, 80))
    d.rectangle([4, 4, 13, 10], fill=WHITE)
    d.line([(5, 6), (12, 6)], fill=BLACK)
    d.line([(5, 8), (10, 8)], fill=BLACK)
    save(img, "box")
    img = Image.new("RGB", (16, 16), (205, 225, 240))
    d = ImageDraw.Draw(img)
    for k in range(0, 16, 5):
        d.line([(0, k), (15, k + 4)], fill=(235, 245, 255))
    save(img, "wrap", 2)
    img = Image.new("RGB", (16, 16), BLUE)
    d = ImageDraw.Draw(img)
    d.line([(0, 3), (15, 3)], fill=(10, 40, 150))
    d.line([(0, 12), (15, 12)], fill=(10, 40, 150))
    save(img, "drum", 2)
    # crate with LLASO stencil
    img = Image.new("RGB", (64, 32), (120, 84, 46))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 63, 31], outline=(80, 54, 28), width=2)
    ctext(d, (0, 0, 64, 32), "LLASO", 14, PURPLE, shadow=False)
    save(img, "crate")
    # conveyor belt
    img = Image.new("RGB", (16, 16), (22, 24, 34))
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (15, 0)], fill=(50, 54, 70))
    d.line([(0, 8), (15, 8)], fill=(50, 54, 70))
    save(img, "belt", 2)
    # habitat module panels
    img = Image.new("RGB", (64, 32), WHITE)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 12, 63, 17], fill=PURPLE)
    d.rectangle([0, 18, 63, 19], fill=GREEN)
    for x in range(0, 64, 16):
        d.line([(x, 0), (x, 31)], fill=(200, 206, 226))
    save(img, "module")
    img = Image.new("RGB", (32, 32), (210, 216, 232))
    d = ImageDraw.Draw(img)
    d.rectangle([2, 2, 29, 29], outline=(160, 168, 196))
    d.rectangle([12, 12, 19, 19], fill=BLUE)
    save(img, "module_cap")
    # inspection mat
    img = Image.new("RGB", (32, 32), (120, 190, 230))
    d = ImageDraw.Draw(img)
    for k in range(0, 32, 8):
        d.line([(k, 0), (k, 31)], fill=(90, 160, 210))
        d.line([(0, k), (31, k)], fill=(90, 160, 210))
    save(img, "mat")
    # screens
    def screen(name, title, lines, accent=GREEN, w=64, h=40):
        img = Image.new("RGB", (w, h), (6, 8, 20))
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, w - 1, h - 1], outline=BLUE)
        ctext(d, (0, 2, w, 12), title, 8, CYAN)
        for i, (txt, col) in enumerate(lines):
            d.text((4, 14 + i * 8), txt, font=font(7), fill=col)
        d.rectangle([4, h - 6, 4 + int((w - 8) * 0.7), h - 4], fill=accent)
        save(img, name, 4)
    screen("scr_charger", "CHARGE", [("BAT 78%", GREEN), ("READY", WHITE)])
    screen("scr_printer", "LABEL", [("TAG #0417", WHITE), ("PRINTING", AMBER)], AMBER)
    screen("scr_tablet", "INSPECT", [("ITEM OK", GREEN), ("SCAN >", WHITE)])
    screen("scr_lab", "FOOD QA", [("SAMPLE 12", WHITE), ("PASS", GREEN)])
    screen("scr_console", "HANGAR", [("BOTS 5/5", GREEN), ("BAY A OK", WHITE)])
    # exit sign
    img = Image.new("RGB", (64, 24), (10, 120, 30))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 63, 23], outline=(170, 255, 170))
    ctext(d, (0, 0, 44, 24), "EXIT", 14, WHITE)
    d.polygon([(48, 7), (56, 12), (48, 17)], fill=WHITE)
    save(img, "exit", 4)
    # wall signs
    def sign(name, top, bottom, bg, fg=WHITE, w=64, h=40, icon=None):
        img = Image.new("RGB", (w, h), bg)
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, w - 1, h - 1], outline=WHITE, width=2)
        if icon:
            icon(d)
        ctext(d, (0, 4, w, h // 2 + 2), top, 9, fg)
        ctext(d, (0, h // 2, w, h - 4), bottom, 9, fg)
        save(img, name, 4)
    sign("sign_fire", "FIRE", "EXTING.", (200, 30, 40))
    sign("sign_eyewash", "EYE", "WASH", (10, 150, 60))
    sign("sign_ppe", "HARD HAT", "& GLASSES", (20, 70, 200))
    # quarantine plate (baked, red on white)
    img = Image.new("RGB", (96, 24), WHITE)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 95, 23], outline=RED, width=3)
    ctext(d, (0, 0, 96, 24), "QUARANTINE", 12, RED, shadow=False)
    save(img, "sign_quarantine", 4)
    # editable sign blank
    img = Image.new("RGB", (32, 16), NAVY)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 31, 15], outline=PURPLE)
    d.line([(1, 14), (30, 14)], fill=GREEN)
    save(img, "sign_blank", 4)
    # days without incident board
    img = Image.new("RGB", (120, 72), NAVY)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 119, 71], outline=PURPLE, width=3)
    d.rectangle([3, 3, 116, 20], fill=GREEN)
    ctext(d, (3, 3, 117, 21), "DAYS WITHOUT", 11, BLACK, shadow=False)
    ctext(d, (0, 56, 120, 70), "AN INCIDENT", 10, WHITE)
    d.rectangle([28, 23, 91, 54], fill=(4, 6, 16), outline=BLUE)
    save(img, "days_board", 4)
    # docking pads 1..5
    for i in range(1, 6):
        img = Image.new("RGB", (48, 48), (20, 26, 60))
        d = ImageDraw.Draw(img)
        d.ellipse([1, 1, 46, 46], fill=(26, 34, 80), outline=GREEN, width=3)
        d.ellipse([8, 8, 39, 39], outline=PURPLE, width=2)
        for a in range(0, 360, 45):
            x = 24 + 19 * math.cos(math.radians(a))
            y = 24 + 19 * math.sin(math.radians(a))
            d.rectangle([x - 1, y - 1, x + 1, y + 1], fill=CYAN)
        ctext(d, (0, 0, 48, 48), str(i), 18, WHITE)
        save(img, "pad%d" % i, 4)
    # hard hats
    solid("hat_yellow", YELLOW)
    solid("hat_white", WHITE)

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

    def separate_coplanar(self, step=0.004, tries=6):
        """Pushes later faces off earlier ones they would z-fight with (same plane, same facing, overlapping).
        Detail parts (stripes, pictures, trims) are added after their base, so they end up on top."""
        faces = []
        for mat, items in self.groups.items():
            for idx, it in enumerate(items):
                kind, pts, uvs, n = it
                if kind != "quad":
                    continue
                ax = [i for i in range(3) if abs(n[i]) > 0.999]
                if not ax:
                    continue
                a = ax[0]
                c = sum(p[a] for p in pts) / 4.0
                if max(abs(p[a] - c) for p in pts) > 1e-5:
                    continue
                o = [i for i in range(3) if i != a]
                r = (min(p[o[0]] for p in pts), min(p[o[1]] for p in pts), max(p[o[0]] for p in pts), max(p[o[1]] for p in pts))
                faces.append([id(it), a, 1 if n[a] > 0 else -1, c, r, items, idx])
        order = {id(it): k for k, it in enumerate(self._order)}
        faces.sort(key=lambda f: order.get(f[0], 0))
        placed = []
        moved = 0
        for f in faces:
            _, a, sg, c, r, items, idx = f
            shift = 0.0
            for _ in range(tries):
                clash = False
                for g in placed:
                    if g[1] != a or g[2] != sg or abs(g[3] - (c + shift)) > step * 0.9:
                        continue
                    w = min(r[2], g[4][2]) - max(r[0], g[4][0])
                    h = min(r[3], g[4][3]) - max(r[1], g[4][1])
                    if w > 0.002 and h > 0.002:
                        clash = True
                        break
                if not clash:
                    break
                shift += sg * step
            if shift:
                kind, pts, uvs, n = items[idx]
                pts = [tuple(p[k] + (shift if k == a else 0.0) for k in range(3)) for p in pts]
                items[idx] = (kind, pts, uvs, n)
                moved += 1
            placed.append([f[0], a, sg, c + shift, r])
        return moved

    def write(self, path):
        """OBJ with X negated: Unity's import negates X back (and reverses winding)."""
        self.separate_coplanar()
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
        header = ["# LLASO open area asset: " + self.name,
                  "# X is pre-negated: Unity's OBJ import flips it back, so the mesh arrives as designed.",
                  "mtllib " + MTL_NAME, "o " + self.name]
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


# ------------------------------------------------------------------ models

def panel_model(name, w, h, mat, depth=0.04, frame=0.03, frame_mat="m_steel_dark"):
    m = Model(name)
    m.box(-w / 2 - frame, -frame, 0, w / 2 + frame, h + frame, depth, frame_mat)
    m.picture(mat, w, h, 0, h / 2, depth + 0.002)
    return m


def garage_frame(name, w, H):
    """Roll-up door guides + coil housing. Origin: floor centre of the opening plane, front (+Z) = hall side."""
    m = Model(name)
    for s in (-1, 1):
        x0 = s * (w / 2 + 0.02)
        x1 = s * (w / 2 + 0.16)
        m.box(min(x0, x1), 0, -0.02, max(x0, x1), H, 0.16, "m_steel_dark")
        m.box(min(x0, x1), 0, 0.16, max(x0, x1), 1.0, 0.18, "m_hazard", stretch=False, tile=0.5)
    m.box(-w / 2 - 0.25, H - 0.02, 0.0, w / 2 + 0.25, H + 0.5, 0.55, "m_metal")
    m.box(-w / 2 - 0.25, H + 0.02, 0.551, w / 2 + 0.25, H + 0.12, 0.56, "m_purple")
    m.box(-w / 2 - 0.25, H + 0.38, 0.551, w / 2 + 0.25, H + 0.44, 0.56, "m_green")
    # control box on the right guide
    m.box(w / 2 + 0.2, 1.1, 0.0, w / 2 + 0.5, 1.6, 0.18, "m_panel")
    m.box(w / 2 + 0.28, 1.4, 0.181, w / 2 + 0.36, 1.48, 0.19, "m_glow_green")
    m.box(w / 2 + 0.38, 1.4, 0.181, w / 2 + 0.46, 1.48, 0.19, "m_glow_red")
    return m


def garage_curtain(name, w, h):
    """Slatted curtain hanging from its origin (top centre) down to y = -h."""
    m = Model(name)
    band = 0.6
    m.box(-w / 2, -h + 0.12, -0.04, w / 2, -h + 0.12 + (h - 0.12) * 0.45, 0.04, "m_slats", tile=1.0)
    m.box(-w / 2, -h + 0.12 + (h - 0.12) * 0.45, -0.04, w / 2, -h + 0.12 + (h - 0.12) * 0.45 + band, 0.04, "m_slats_band", tile=1.0)
    m.box(-w / 2, -h + 0.12 + (h - 0.12) * 0.45 + band, -0.04, w / 2, 0, 0.04, "m_slats", tile=1.0)
    m.box(-w / 2, -h, -0.05, w / 2, -h + 0.12, 0.05, "m_rubber")
    return m


def work_light():
    m = Model("WorkLight")
    hub = (0, 1.0, 0)
    for a in (90, 210, 330):
        x, z = 0.6 * math.cos(math.radians(a)), 0.6 * math.sin(math.radians(a))
        pipe(m, hub, (x, 0.0, z), 0.025, "m_yellow", n=6)
        m.box(x - 0.05, 0, z - 0.05, x + 0.05, 0.03, z + 0.05, "m_rubber")
    pipe(m, (0, 0.95, 0), (0, 2.2, 0), 0.03, "m_steel_dark", n=8)
    pipe(m, (-0.4, 2.2, 0), (0.4, 2.2, 0), 0.025, "m_steel_dark", n=6)
    for s in (-1, 1):
        x = s * 0.3
        m.box(x - 0.18, 2.05, -0.06, x + 0.18, 2.35, 0.1, "m_yellow")
        m.box(x - 0.15, 2.08, 0.101, x + 0.15, 2.32, 0.11, "m_glow_white")
    m.box(-0.1, 0.5, -0.08, 0.1, 0.65, 0.08, "m_purple")
    return m


def rack_stack():
    """Spare pallet-rack upright frames lying flat on dunnage. 4.6 (X) x 1.1 (Z)."""
    m = Model("SpareRackFrames")
    for x in (-1.8, 0, 1.8):
        m.box(x - 0.05, 0, -0.55, x + 0.05, 0.1, 0.55, "m_wood")
    y = 0.1
    for i in range(4):
        for z in (-0.45, 0.45):
            m.box(-2.3, y, z - 0.05, 2.3, y + 0.09, z + 0.05, "m_blue")
        for k in range(6):
            x0 = -2.2 + k * 0.75
            strut(m, (x0, y + 0.045, -0.42), (x0 + 0.7, y + 0.045, 0.42), 0.04, "m_chrome")
        y += 0.12
    m.box(-2.35, y, -0.5, 2.35, y + 0.02, -0.46, "m_hazard")
    return m


def rail_bundle():
    """Bundle of spare beams and guide rails on dunnage. 4.4 (X) x 0.9 (Z)."""
    m = Model("SpareRails")
    for x in (-1.7, 0, 1.7):
        m.box(x - 0.05, 0, -0.45, x + 0.05, 0.1, 0.45, "m_wood")
    y = 0.1
    for row in range(3):
        for k in range(5):
            z = -0.36 + k * 0.18
            mat = "m_purple" if row % 2 == 0 else "m_chrome"
            m.box(-2.2, y, z - 0.07, 2.2, y + 0.12, z + 0.07, mat)
        y += 0.13
    for x in (-1.2, 1.2):
        m.box(x - 0.03, 0.1, -0.46, x + 0.03, y + 0.01, 0.46, "m_black")
    return m


def rolling_stair(rise=2.8, steps=12):
    """Mobile stair. Low end at +Z, platform at -Z (put the -Z end against the container). 1.0 x 3.6 m."""
    m = Model("RollingStair")
    W, L = 1.0, 3.6
    plat_d = 1.0
    run = (L - plat_d - 0.2) / steps
    zf = L / 2 - 0.1
    for s in (-1, 1):
        m.box(s * W / 2 - 0.05, 0.12, -L / 2, s * W / 2 + 0.05, 0.22, L / 2, "m_yellow")
        for zz in (-L / 2 + 0.1, L / 2 - 0.1):
            m.cylinder(s * (W / 2 - 0.05), zz, 0.06, 0.0, 0.12, "m_rubber", n=8)
        # stringer
        strut(m, (s * W / 2, 0.22, zf), (s * W / 2, rise, -L / 2 + plat_d), 0.08, "m_yellow")
        for zz in (-L / 2 + 0.05, -L / 2 + plat_d):
            pipe(m, (s * W / 2, 0.22, zz), (s * W / 2, rise, zz), 0.035, "m_yellow", n=6)
        # handrail
        strut(m, (s * W / 2, 1.0, zf), (s * W / 2, rise + 1.0, -L / 2 + plat_d), 0.05, "m_yellow")
        pipe(m, (s * W / 2, 0.22, zf), (s * W / 2, 1.0, zf), 0.025, "m_yellow", n=6)
    for i in range(steps):
        y = 0.22 + (rise - 0.22) * (i + 1) / (steps + 1)
        z = zf - run * i
        m.box(-W / 2 + 0.05, y - 0.04, z - run, W / 2 - 0.05, y, z, "m_grate", tile=0.5)
        m.box(-W / 2 + 0.05, y - 0.005, z - 0.05, W / 2 - 0.05, y + 0.003, z, "m_hazard", tile=0.3)
    m.box(-W / 2, rise - 0.08, -L / 2, W / 2, rise, -L / 2 + plat_d, "m_grate", tile=0.5)
    m.box(-W / 2, rise - 0.15, -L / 2, W / 2, rise - 0.08, -L / 2 + plat_d, "m_hazard", tile=0.3)
    for s in (-1, 1):
        pipe(m, (s * W / 2, rise, -L / 2 + plat_d), (s * W / 2, rise + 1.0, -L / 2 + plat_d), 0.03, "m_yellow", n=6)
        pipe(m, (s * W / 2, rise + 1.0, -L / 2 + plat_d), (s * W / 2, rise + 1.0, -L / 2 + 0.05), 0.03, "m_yellow", n=6)
        pipe(m, (s * W / 2, rise + 0.5, -L / 2 + plat_d), (s * W / 2, rise + 0.5, -L / 2 + 0.05), 0.02, "m_yellow", n=6)
        pipe(m, (s * W / 2, rise, -L / 2 + 0.05), (s * W / 2, rise + 1.0, -L / 2 + 0.05), 0.03, "m_yellow", n=6)
    # bumper at the container end
    m.box(-W / 2, rise - 0.3, -L / 2 - 0.06, W / 2, rise - 0.1, -L / 2, "m_rubber")
    return m


def beacon():
    m = Model("WarningBeacon")
    m.box(-0.08, 0, -0.08, 0.08, 0.05, 0.08, "m_steel_dark")
    m.cylinder(0, 0, 0.07, 0.05, 0.1, "m_black", n=10)
    m.cylinder(0, 0, 0.065, 0.1, 0.24, "m_glow_amber", n=10, r_top=0.045)
    return m


def pallet_base(m, L=2.0, W=1.2):
    for x in (-L / 2 + 0.05, 0, L / 2 - 0.05):
        m.box(x - 0.05, 0, -W / 2, x + 0.05, 0.1, W / 2, "m_wood")
    m.box(-L / 2, 0.1, -W / 2, L / 2, 0.15, W / 2, "m_wood", tile=0.5)


def staging_pallet(kind):
    m = Model("StagingPallet_" + kind)
    pallet_base(m)
    if kind == "Boxes":
        for i, (x, y) in enumerate([(-0.5, 0.15), (0.5, 0.15), (-0.5, 0.6), (0.5, 0.6), (0, 1.05)]):
            m.box(x - 0.48, y, -0.55, x + 0.48, y + 0.45, 0.55, "m_box", stretch=True)
        m.box(-0.99, 0.15, -0.585, 0.99, 1.0, -0.58, "m_wrap", tile=0.6)
        m.box(-0.99, 0.15, 0.58, 0.99, 1.0, 0.585, "m_wrap", tile=0.6)
        for x in (-0.6, 0.6):
            m.box(x - 0.03, 0.15, -0.59, x + 0.03, 1.51, 0.59, "m_purple")
    elif kind == "Drums":
        for x in (-0.48, 0.48):
            for z in (-0.3, 0.3):
                m.cylinder(x, z, 0.28, 0.15, 1.05, "m_drum", n=14, cap="m_steel_dark")
        m.box(-0.99, 0.6, -0.6, 0.99, 0.66, 0.6, "m_black")
    else:
        m.box(-0.95, 0.15, -0.55, 0.95, 1.25, 0.55, "m_crate", stretch=True)
        m.box(-0.97, 1.0, -0.57, 0.97, 1.08, 0.57, "m_steel_dark")
        m.box(-0.97, 0.3, -0.57, 0.97, 0.38, 0.57, "m_steel_dark")
        m.box(-0.3, 1.25, -0.2, 0.3, 1.26, 0.2, "m_white")
    return m


def hand_truck():
    m = Model("HandTruck")
    for s in (-1, 1):
        pipe(m, (s * 0.2, 0.08, -0.02), (s * 0.2, 1.3, -0.2), 0.02, "m_purple", n=6)
        m.cylinder(s * 0.27, -0.12, 0.13, 0.0, 0.02, "m_rubber", n=12)
        pipe(m, (s * 0.22, 0.13, -0.12), (s * 0.32, 0.13, -0.12), 0.13, "m_rubber", n=12, cap_mat="m_chrome")
    pipe(m, (-0.2, 1.3, -0.2), (0.2, 1.3, -0.2), 0.02, "m_black", n=6)
    for y in (0.45, 0.85):
        pipe(m, (-0.2, y, -0.02 - (y - 0.08) * 0.15), (0.2, y, -0.02 - (y - 0.08) * 0.15), 0.012, "m_purple", n=6)
    m.box(-0.22, 0.0, -0.02, 0.22, 0.02, 0.22, "m_chrome")
    pipe(m, (-0.27, 0.13, -0.12), (0.27, 0.13, -0.12), 0.015, "m_steel_dark", n=6)
    return m


def conveyor_straight(L=2.0):
    m = Model("ConveyorStraight")
    W, H = 0.8, 0.85
    m.box(-W / 2 + 0.06, H - 0.04, -L / 2, W / 2 - 0.06, H, L / 2, "m_belt", tile=0.5)
    for s in (-1, 1):
        m.box(s * W / 2 - 0.06, H - 0.16, -L / 2, s * W / 2 + 0.0 if s < 0 else s * W / 2, H + 0.06, L / 2, "m_purple")
        m.box(min(s * W / 2, s * (W / 2 - 0.06)), H + 0.06, -L / 2, max(s * W / 2, s * (W / 2 - 0.06)), H + 0.09, L / 2, "m_green")
        for z in (-L / 2 + 0.15, L / 2 - 0.15):
            m.box(s * (W / 2 - 0.03) - 0.03, 0, z - 0.03, s * (W / 2 - 0.03) + 0.03, H - 0.16, z + 0.03, "m_steel_dark")
            m.box(s * (W / 2 - 0.03) - 0.06, 0, z - 0.06, s * (W / 2 - 0.03) + 0.06, 0.02, z + 0.06, "m_black")
    for z in (-L / 2 + 0.15, L / 2 - 0.15):
        m.box(-W / 2 + 0.03, 0.25, z - 0.02, W / 2 - 0.03, 0.29, z + 0.02, "m_steel_dark")
    m.box(-W / 2 + 0.07, H - 0.14, -L / 2, W / 2 - 0.07, H - 0.05, L / 2, "m_steel_dark")
    return m


def conveyor_end():
    m = Model("ConveyorEndStop")
    m.box(-0.42, 0.7, -0.05, 0.42, 1.05, 0.05, "m_yellow")
    m.box(-0.42, 0.95, 0.051, 0.42, 1.0, 0.06, "m_hazard")
    for s in (-1, 1):
        m.box(s * 0.37 - 0.03, 0, -0.03, s * 0.37 + 0.03, 0.7, 0.03, "m_steel_dark")
    return m


def catwalk(name, L=3.0, rail_out=True, rail_wall=True):
    """Wall catwalk. Deck top at y 0, 1.0 wide (X -0.5..0.5), length along Z. Wall side = -X (knee braces)."""
    m = Model(name)
    W = 1.0
    m.box(-W / 2, -0.05, -L / 2, W / 2, 0, L / 2, "m_grate", tile=0.5)
    for s in (-1, 1):
        m.box(s * W / 2 - 0.04, -0.2, -L / 2, s * W / 2 + 0.04, 0.0, L / 2, "m_steel_dark")
    for z in (-L / 2 + 0.05, L / 2 - 0.05) if L >= 1.4 else (0,):
        m.box(-W / 2, -0.2, z - 0.04, W / 2, -0.05, z + 0.04, "m_steel_dark")
        strut(m, (W / 2 - 0.05, -0.2, z), (-W / 2 - 0.02, -1.0, z), 0.06, "m_steel_dark")
        m.box(-W / 2 - 0.05, -1.1, z - 0.1, -W / 2, -0.1, z + 0.1, "m_metal")
    for s, on in ((1, rail_out), (-1, rail_wall)):
        if not on:
            continue
        x = s * (W / 2 - 0.03)
        m.box(x - 0.01, 0, -L / 2, x + 0.01, 0.12, L / 2, "m_hazard", tile=0.4)
        railing_line(m, (x, 0, -L / 2 + 0.02), (x, 0, L / 2 - 0.02), "m_yellow", post=1.5)
    return m


def catwalk_corner():
    """1 x 1 corner deck, rails on the -X (wall) and +Z (wall) sides."""
    m = Model("CatwalkCorner")
    m.box(-0.5, -0.05, -0.5, 0.5, 0, 0.5, "m_grate", tile=0.5)
    m.box(-0.54, -0.2, -0.5, 0.54, 0, -0.46, "m_steel_dark")
    m.box(-0.54, -0.2, 0.46, 0.54, 0, 0.54, "m_steel_dark")
    strut(m, (0.45, -0.2, 0.45), (-0.52, -1.0, 0.45), 0.06, "m_steel_dark")
    railing_line(m, (-0.47, 0, -0.48), (-0.47, 0, 0.47), "m_yellow", post=1.0)
    railing_line(m, (-0.47, 0, 0.47), (0.48, 0, 0.47), "m_yellow", post=1.0)
    m.box(-0.48, 0, -0.5, -0.46, 0.12, 0.48, "m_hazard", tile=0.4)
    m.box(-0.48, 0, 0.46, 0.5, 0.12, 0.48, "m_hazard", tile=0.4)
    return m


def catwalk_end():
    m = Model("CatwalkEndRail")
    m.box(-0.5, 0, -0.01, 0.5, 0.12, 0.01, "m_hazard", tile=0.4)
    railing_line(m, (-0.48, 0, 0), (0.48, 0, 0), "m_yellow", post=1.0)
    return m


def stair(name, rise, run_per, width, rails=(True, True), mat="m_yellow"):
    """Fixed stair rising toward +Z from (y 0, z 0). Steps of 0.2 m max."""
    m = Model(name)
    n = int(math.ceil(rise / 0.2))
    h = rise / n
    L = run_per * n
    for i in range(n):
        y = h * (i + 1)
        z0 = run_per * i
        m.box(-width / 2, y - 0.05, z0, width / 2, y, z0 + run_per, "m_grate", tile=0.5)
        m.box(-width / 2, y - 0.004, z0, width / 2, y + 0.002, z0 + 0.05, "m_hazard", tile=0.3)
        m.box(-width / 2, 0, z0, width / 2, y - 0.05, z0 + 0.02, "m_steel_dark") if i == 0 else None
    for s in (-1, 1):
        strut(m, (s * width / 2, 0.0, 0.0), (s * width / 2, rise, L), 0.12, "m_steel_dark")
    for s, on in zip((-1, 1), rails):
        if not on:
            continue
        x = s * (width / 2 + 0.02)
        k = max(2, int(L / 1.2) + 1)
        for i in range(k):
            t = i / (k - 1)
            p = (x, rise * t, L * t)
            pipe(m, p, (x, p[1] + 1.0, p[2]), 0.025, mat, n=6)
        strut(m, (x, 1.0, 0), (x, rise + 1.0, L), 0.05, mat)
        strut(m, (x, 0.5, 0), (x, rise + 0.5, L), 0.035, mat)
    return m


def mezzanine():
    """Mezzanine balcony. Local frame: X -2.225..2.225 (+X = hall side), Z -10..10, deck top 4.6."""
    m = Model("Mezzanine")
    hx, hz, top = 2.225, 10.0, 4.6
    m.box(-hx, top - 0.12, -hz, hx, top, hz, "m_deckplate", tile=0.5)
    for x in (-hx + 0.1, hx - 0.1):
        m.box(x - 0.1, top - 0.5, -hz, x + 0.1, top - 0.12, hz, "m_blue")
    z = -hz
    while z <= hz + 1e-6:
        m.box(-hx, top - 0.4, z - 0.07, hx, top - 0.12, z + 0.07, "m_steel_dark")
        z += 2.5
    m.box(hx, top - 0.5, -hz, hx + 0.02, top, hz, "m_hazard", tile=0.5)
    for zc in (-9.8, -5.0, 5.0, 9.8):
        for xc in (-hx + 0.12, hx - 0.12):
            m.box(xc - 0.12, 0, zc - 0.12, xc + 0.12, top - 0.5, zc + 0.12, "m_purple")
            m.box(xc - 0.13, 0, zc - 0.13, xc + 0.13, 1.0, zc + 0.13, "m_hazard", tile=0.3)
            m.box(xc - 0.25, 0, zc - 0.25, xc + 0.25, 0.03, zc + 0.25, "m_steel_dark")
    # guard rails: hall side, both ends (north end leaves the stair opening at the wall side)
    railing_line(m, (hx - 0.05, top, -hz + 0.05), (hx - 0.05, top, hz - 0.05), "m_yellow", post=1.6)
    m.box(hx - 0.07, top, -hz, hx - 0.03, top + 0.12, hz, "m_hazard", tile=0.4)
    railing_line(m, (-hx + 0.05, top, -hz + 0.05), (hx - 0.05, top, -hz + 0.05), "m_yellow", post=1.5)
    railing_line(m, (-0.9, top, hz - 0.05), (hx - 0.05, top, hz - 0.05), "m_yellow", post=1.5)
    m.box(-hx, top, -hz + 0.03, hx, top + 0.12, -hz + 0.07, "m_hazard", tile=0.4)
    m.box(-0.9, top, hz - 0.07, hx, top + 0.12, hz - 0.03, "m_hazard", tile=0.4)
    return m


def mezz_console():
    m = Model("MezzConsole")
    m.box(-0.9, 0, -0.35, 0.9, 0.75, 0.35, "m_metal")
    m.box(-0.95, 0.75, -0.4, 0.95, 0.8, 0.4, "m_panel")
    for x in (-0.45, 0.45):
        m.box(x - 0.33, 0.85, -0.1, x + 0.33, 1.27, -0.05, "m_black")
        m.picture("m_scr_console", 0.6, 0.36, x, 1.06, -0.049)
        m.box(x - 0.03, 0.8, -0.1, x + 0.03, 0.88, -0.05, "m_steel_dark")
    return m


def scissor_lift():
    m = Model("ScissorLiftTable")
    L, W, H = 1.6, 1.0, 0.9
    m.box(-W / 2, 0, -L / 2, W / 2, 0.12, L / 2, "m_yellow")
    m.box(-W / 2 - 0.01, 0.02, -L / 2 - 0.01, W / 2 + 0.01, 0.1, -L / 2 + 0.1, "m_hazard", tile=0.3)
    for s in (-1, 1):
        x = s * (W / 2 - 0.12)
        strut(m, (x, 0.14, -L / 2 + 0.15), (x, H - 0.08, L / 2 - 0.15), 0.07, "m_purple")
        strut(m, (x, 0.14, L / 2 - 0.15), (x, H - 0.08, -L / 2 + 0.15), 0.07, "m_purple")
        pipe(m, (x - 0.04, (H + 0.06) / 2, 0), (x + 0.04, (H + 0.06) / 2, 0), 0.04, "m_chrome", n=8)
    m.box(-W / 2, H - 0.08, -L / 2, W / 2, H, L / 2, "m_deckplate", tile=0.4)
    m.box(-W / 2 - 0.01, H - 0.08, L / 2 - 0.04, W / 2 + 0.01, H, L / 2 + 0.01, "m_hazard", tile=0.3)
    m.box(W / 2 - 0.05, 0.12, L / 2 - 0.3, W / 2 + 0.1, 0.5, L / 2 - 0.15, "m_panel")
    return m


def quarantine_cage():
    """6.0 (X) x 4.5 (Z) x 2.6 m wire cage; gate on the +Z side."""
    m = Model("QuarantineCage")
    hx, hz, H = 3.0, 2.25, 2.6
    gate = (0.8, 2.2)    # gate opening along X on the +Z side
    for xc in (-hx, hx):
        for zc in (-hz, hz):
            m.box(xc - 0.05, 0, zc - 0.05, xc + 0.05, H, zc + 0.05, "m_steel_dark")
    def mesh_side(a, b, skip=None):
        L = math.dist(a, b)
        n = int(L / 0.16)
        for i in range(1, n):
            t = i / n
            x = a[0] + (b[0] - a[0]) * t
            z = a[1] + (b[1] - a[1]) * t
            if skip and skip[0] < x < skip[1] and abs(a[1] - b[1]) < 1e-6:
                continue
            m.box(x - 0.008, 0.1, z - 0.008, x + 0.008, H - 0.05, z + 0.008, "m_chrome")
        for y in (0.1, 1.3, H - 0.05):
            if skip and abs(a[1] - b[1]) < 1e-6:
                m.box(a[0], y - 0.02, a[1] - 0.02, skip[0], y + 0.02, a[1] + 0.02, "m_purple")
                m.box(skip[1], y - 0.02, a[1] - 0.02, b[0], y + 0.02, a[1] + 0.02, "m_purple")
            else:
                m.box(min(a[0], b[0]) - 0.02, y - 0.02, min(a[1], b[1]) - 0.02,
                      max(a[0], b[0]) + 0.02, y + 0.02, max(a[1], b[1]) + 0.02, "m_purple")
    mesh_side((-hx, -hz), (hx, -hz))
    mesh_side((-hx, hz), (hx, hz), skip=gate)
    mesh_side((-hx, -hz), (-hx, hz))
    mesh_side((hx, -hz), (hx, hz))
    # gate (open, swung outward) and posts
    for x in gate:
        m.box(x - 0.04, 0, hz - 0.04, x + 0.04, H, hz + 0.04, "m_steel_dark")
    gx = gate[0]
    for k in range(9):
        zz = hz + 0.15 * (k + 1)
        m.box(gx - 0.008, 0.15, zz - 0.008, gx + 0.008, 2.35, zz + 0.008, "m_chrome")
    for y in (0.15, 2.35):
        m.box(gx - 0.02, y - 0.02, hz + 0.05, gx + 0.02, y + 0.02, hz + 1.4, "m_purple")
    # roof bars
    for i in range(1, 12):
        x = -hx + i * (2 * hx / 12)
        m.box(x - 0.01, H - 0.03, -hz, x + 0.01, H - 0.01, hz, "m_chrome")
    m.box(-hx, H - 0.06, -hz - 0.02, hx, H, -hz + 0.02, "m_purple")
    m.box(-hx, H - 0.06, hz - 0.02, hx, H, hz + 0.02, "m_purple")
    # sign on the front, right of the gate
    m.box(-2.9, 1.7, hz + 0.02, -0.9, 2.25, hz + 0.05, "m_white")
    m.picture("m_sign_quarantine", 1.9, 0.48, -1.9, 1.975, hz + 0.052)
    # contents: damaged / wrong items
    m.box(-2.6, 0, -1.9, -1.6, 0.7, -1.1, "m_box", stretch=True)
    m.box(-2.5, 0.7, -1.8, -1.8, 1.2, -1.2, "m_box", stretch=True)
    m.box(-1.2, 0, -1.9, 0.6, 1.0, -0.9, "m_crate", stretch=True)
    m.cylinder(1.6, -1.4, 0.28, 0.0, 0.9, "m_drum", n=12, cap="m_steel_dark")
    m.box(1.0, 0, 0.3, 2.0, 0.15, 1.5, "m_wood")
    m.box(1.15, 0.15, 0.45, 1.85, 0.55, 1.35, "m_box", stretch=True)
    m.box(1.4, 0.55, 0.7, 1.6, 0.56, 1.0, "m_red")
    return m


def inspection_table(size, L, W):
    m = Model("InspectionTable_" + size)
    H = 0.9
    m.box(-L / 2, H - 0.05, -W / 2, L / 2, H, W / 2, "m_metal")
    m.picture_up("m_mat", L - 0.1, W - 0.1, 0, H + 0.002, 0)
    for x in (-L / 2 + 0.06, L / 2 - 0.06):
        for z in (-W / 2 + 0.06, W / 2 - 0.06):
            m.box(x - 0.03, 0, z - 0.03, x + 0.03, H - 0.05, z + 0.03, "m_steel_dark")
    m.box(-L / 2 + 0.06, 0.25, -W / 2 + 0.06, L / 2 - 0.06, 0.28, W / 2 - 0.06, "m_panel")
    m.box(-L / 2, H - 0.12, W / 2, L / 2, H - 0.05, W / 2 + 0.005, "m_purple")
    # tablet device lying on the table
    tx = L / 2 - 0.3
    m.box(tx - 0.14, H, -0.1, tx + 0.14, H + 0.012, 0.1, "m_black")
    m.picture_up("m_scr_tablet", 0.24, 0.17, tx, H + 0.013, 0)
    if L > 1.2:
        # magnifier lamp
        bx = -L / 2 + 0.2
        m.box(bx - 0.08, H, -W / 2 + 0.05, bx + 0.08, H + 0.03, -W / 2 + 0.2, "m_steel_dark")
        strut(m, (bx, H + 0.03, -W / 2 + 0.12), (bx, H + 0.55, -W / 2 + 0.2), 0.03, "m_purple")
        strut(m, (bx, H + 0.55, -W / 2 + 0.2), (bx + 0.25, H + 0.45, 0.0), 0.03, "m_purple")
        m.cylinder(bx + 0.28, 0.02, 0.1, H + 0.38, H + 0.43, "m_purple", n=12, cap="m_glass")
    if size == "L":
        m.box(-0.2, H, -0.2, 0.25, H + 0.3, 0.2, "m_box", stretch=True)
    return m


def label_printer_big():
    m = Model("LabelPrinter_Large")
    m.box(-0.5, 0, -0.4, 0.5, 0.75, 0.4, "m_panel")
    m.box(-0.5, 0.75, -0.4, 0.5, 1.3, 0.35, "m_metal")
    m.box(-0.5, 0.0, 0.4, 0.5, 0.06, 0.41, "m_purple")
    m.box(-0.4, 0.9, 0.35, 0.1, 0.92, 0.6, "m_white")   # label web out of the slot
    m.box(-0.42, 0.88, 0.35, 0.12, 0.9, 0.38, "m_black")
    m.box(0.15, 1.0, 0.35, 0.45, 1.22, 0.38, "m_black")
    m.picture("m_scr_printer", 0.28, 0.2, 0.3, 1.11, 0.381)
    m.cylinder(-0.15, -0.05, 0.18, 1.3, 1.32, "m_steel_dark", n=12)
    m.box(-0.48, 1.3, -0.38, 0.48, 1.34, 0.33, "m_purple")
    m.box(-0.45, 0.05, 0.401, -0.05, 0.7, 0.41, "m_steel_dark")
    return m


def label_printer_small():
    m = Model("LabelPrinter_Small")
    m.box(-0.35, 0, -0.3, 0.35, 0.9, 0.3, "m_metal")
    m.box(-0.38, 0.9, -0.33, 0.38, 0.94, 0.33, "m_panel")
    m.box(-0.15, 0.94, -0.15, 0.15, 1.12, 0.12, "m_white")
    m.box(-0.13, 1.0, 0.12, 0.13, 1.02, 0.25, "m_white")
    m.box(0.05, 1.05, 0.121, 0.13, 1.1, 0.125, "m_glow_green")
    m.box(-0.12, 1.12, -0.12, 0.12, 1.13, 0.08, "m_purple")
    for k in range(4):
        m.box(-0.32 + k * 0.08, 0.94, -0.3, -0.27 + k * 0.08, 1.0, -0.2, "m_yellow")
    return m


def cable_reel(color):
    m = Model("CableReel_" + color.capitalize())
    mat = "m_cable_" + color
    for s in (-1, 1):
        pipe(m, (s * 0.25, 0.35, 0), (s * 0.3, 0.35, 0), 0.35, mat if s > 0 else mat, n=16, cap_mat="m_black")
        strut(m, (s * 0.33, 0.0, -0.3), (s * 0.33, 0.35, 0), 0.04, "m_steel_dark")
        strut(m, (s * 0.33, 0.0, 0.3), (s * 0.33, 0.35, 0), 0.04, "m_steel_dark")
    pipe(m, (-0.25, 0.35, 0), (0.25, 0.35, 0), 0.26, "m_black", n=16)
    pipe(m, (-0.26, 0.35, 0), (0.26, 0.35, 0), 0.24, mat, n=16)
    pipe(m, (0.0, 0.11, 0.2), (0.0, 0.02, 0.6), 0.025, mat, n=6)
    pipe(m, (0.0, 0.02, 0.6), (0.4, 0.02, 1.0), 0.025, mat, n=6)
    m.box(0.35, 0, 0.95, 0.5, 0.12, 1.1, "m_black")
    m.box(-0.36, 0.62, -0.03, 0.36, 0.66, 0.03, "m_steel_dark")
    pipe(m, (-0.2, 0.66, 0), (-0.2, 0.9, 0), 0.02, "m_steel_dark", n=6)
    pipe(m, (0.2, 0.66, 0), (0.2, 0.9, 0), 0.02, "m_steel_dark", n=6)
    pipe(m, (-0.22, 0.9, 0), (0.22, 0.9, 0), 0.03, "m_black", n=8)
    return m


def sprinkler_pipe(L=6.0):
    m = Model("SprinklerPipe")
    pipe(m, (0, 0, -L / 2), (0, 0, L / 2), 0.05, "m_red", n=8)
    for z in (-L / 2 + 0.3, L / 2 - 0.3):
        pipe(m, (0, 0.05, z), (0, 0.31, z), 0.01, "m_steel_dark", n=4)
        m.box(-0.07, -0.07, z - 0.02, 0.07, 0.07, z + 0.02, "m_steel_dark")
    return m


def sprinkler_head():
    m = Model("FireSprinkler")
    pipe(m, (0, 0, 0), (0, -0.12, 0), 0.015, "m_chrome", n=6)
    m.cylinder(0, 0, 0.025, -0.14, -0.12, "m_chrome", n=8)
    m.cylinder(0, 0, 0.05, -0.16, -0.15, "m_chrome", n=10)
    m.box(-0.006, -0.15, -0.006, 0.006, -0.13, 0.006, "m_glow_red")
    return m


def duct_segment(L=6.0, W=1.6, Hh=1.0):
    """Rectangular duct hanging under the trusses. Origin at duct top centre, length along Z."""
    m = Model("VentDuct")
    m.box(-W / 2, -Hh, -L / 2, W / 2, 0, L / 2, "m_duct", tile=1.0)
    for z in (-L / 2 + 0.05, 0.0, L / 2 - 0.05):
        m.box(-W / 2 - 0.05, -Hh - 0.05, z - 0.05, W / 2 + 0.05, 0.05, z + 0.05, "m_steel_dark")
    for z in (-L / 2 + 1.5, L / 2 - 1.5):
        m.box(-0.35, -Hh - 0.06, z - 0.35, 0.35, -Hh, z + 0.35, "m_panel")
        for k in range(4):
            m.box(-0.3, -Hh - 0.065, z - 0.28 + k * 0.17, 0.3, -Hh - 0.06, z - 0.2 + k * 0.17, "m_steel_dark")
    for z in (-L / 2 + 0.3,):
        for s in (-1, 1):
            pipe(m, (s * (W / 2 + 0.05), -Hh - 0.08, z), (s * (W / 2 + 0.05), 0.46, z), 0.012, "m_steel_dark", n=4)
        m.box(-W / 2 - 0.1, -Hh - 0.1, z - 0.04, W / 2 + 0.1, -Hh - 0.06, z + 0.04, "m_steel_dark")
    return m


def duct_end(W=1.6, Hh=1.0):
    """End cap with a big round down-drop diffuser."""
    m = Model("VentDuctEnd")
    m.box(-W / 2, -Hh, -0.4, W / 2, 0, 0.0, "m_duct")
    m.box(-W / 2 - 0.05, -Hh - 0.05, -0.05, W / 2 + 0.05, 0.05, 0.0, "m_steel_dark")
    m.cylinder(0, -0.6, 0.5, -Hh - 0.9, -Hh, "m_duct", n=16)
    m.cylinder(0, -0.6, 0.7, -Hh - 1.05, -Hh - 0.9, "m_panel", n=16, cap="m_steel_dark")
    m.box(-W / 2, -Hh, -1.1, W / 2, 0, -0.4, "m_duct")
    m.box(-W / 2, -Hh, -1.12, W / 2, 0, -1.1, "m_steel_dark")
    return m


def exhaust_fan():
    m = Model("WallExhaustFan")
    m.box(-0.8, -0.8, 0, 0.8, 0.8, 0.45, "m_duct")
    m.box(-0.7, -0.7, 0.451, 0.7, 0.7, 0.46, "m_steel_dark")
    for k in range(7):
        y = -0.6 + k * 0.2
        m.box(-0.66, y, 0.46, 0.66, y + 0.06, 0.52, "m_panel")
    m.box(-0.8, 0.8, 0, 0.8, 0.86, 0.47, "m_purple")
    return m


def eyewash():
    m = Model("EyewashStation")
    m.cylinder(0, 0, 0.18, 0, 0.04, "m_green", n=12)
    pipe(m, (0, 0.04, 0), (0, 1.0, 0), 0.04, "m_green", n=8)
    m.cylinder(0, 0.12, 0.22, 1.0, 1.12, "m_yellow", n=14, cap="m_chrome")
    pipe(m, (0, 0.6, 0), (0, 0.6, 0.25), 0.02, "m_green", n=6)
    m.box(-0.12, 0.55, 0.25, 0.12, 0.65, 0.3, "m_green")
    pipe(m, (0, 1.0, 0), (0, 2.2, 0), 0.03, "m_green", n=8)
    pipe(m, (0, 2.2, 0), (0, 2.2, 0.45), 0.03, "m_green", n=8)
    m.cylinder(0, 0.5, 0.15, 2.05, 2.2, "m_yellow", n=12, r_top=0.04)
    pipe(m, (0, 1.8, 0.0), (0.0, 1.5, 0.3), 0.01, "m_chrome", n=4)
    m.box(-0.27, 2.38, -0.06, 0.27, 2.72, -0.021, "m_white")
    m.picture("m_sign_eyewash", 0.5, 0.31, 0, 2.55, -0.016)
    return m


def extinguisher():
    """Wall unit: back at z 0, bottom of bracket at y 0. Sign above."""
    m = Model("FireExtinguisher")
    m.box(-0.12, 0.0, 0.0, 0.12, 0.7, 0.03, "m_steel_dark")
    m.cylinder(0, 0.16, 0.1, 0.05, 0.62, "m_red", n=12, cap="m_red")
    m.cylinder(0, 0.16, 0.035, 0.62, 0.7, "m_black", n=8)
    m.box(-0.05, 0.7, 0.11, 0.08, 0.73, 0.2, "m_black")
    pipe(m, (0.05, 0.66, 0.2), (0.12, 0.25, 0.22), 0.012, "m_black", n=4)
    m.box(-0.11, 0.3, 0.25, 0.11, 0.4, 0.26, "m_white")
    m.box(-0.2, 0.85, 0.0, 0.2, 1.1, 0.02, "m_white")
    m.picture("m_sign_fire", 0.37, 0.23, 0, 0.975, 0.021)
    return m


def ppe_dispenser():
    """Wall cabinet with hard hat cubbies and a safety glasses box. Back at z 0, bottom at y 0."""
    m = Model("PPEDispenser")
    W, H, D = 1.1, 1.3, 0.38
    m.box(-W / 2, 0, 0, W / 2, H, 0.03, "m_metal")
    m.box(-W / 2, 0, 0, -W / 2 + 0.03, H, D, "m_metal")
    m.box(W / 2 - 0.03, 0, 0, W / 2, H, D, "m_metal")
    for y in (0.0, 0.42, 0.84, H - 0.03):
        m.box(-W / 2, y, 0, W / 2, y + 0.03, D, "m_metal")
    m.box(-0.02, 0.03, 0, 0.02, 0.84, D, "m_metal")
    for row, y in enumerate((0.03, 0.45)):
        for col, x in enumerate((-0.27, 0.27)):
            mat = "m_hat_yellow" if (row + col) % 2 == 0 else "m_hat_white"
            m.cylinder(x, 0.2, 0.15, y, y + 0.03, mat, n=12)
            m.cylinder(x, 0.2, 0.12, y + 0.03, y + 0.18, mat, n=12, r_top=0.05)
    m.box(-0.45, 0.87, 0.05, 0.45, 1.05, 0.33, "m_white")
    for k in range(4):
        x = -0.38 + k * 0.2
        m.box(x, 1.05, 0.12, x + 0.14, 1.09, 0.26, "m_black")
    m.box(-W / 2, H, 0, W / 2, H + 0.32, 0.02, "m_white")
    m.picture("m_sign_ppe", 0.48, 0.3, 0, H + 0.16, 0.021)
    return m


def exit_sign():
    m = Model("ExitSign")
    m.box(-0.38, 0, 0, 0.38, 0.3, 0.08, "m_white")
    m.picture("m_exit", 0.7, 0.26, 0, 0.15, 0.081)
    m.box(-0.38, -0.02, 0, 0.38, 0.0, 0.08, "m_glow_green")
    return m


def wall_sign():
    """Editable wall sign face 1.8 x 0.55 (text added in Unity). Back at z 0."""
    m = Model("WallSign")
    m.box(-0.95, 0, 0, 0.95, 0.65, 0.04, "m_purple")
    m.picture("m_sign_blank", 1.8, 0.55, 0, 0.325, 0.041)
    return m


def hanging_sign(chain=4.0):
    """Double-sided editable sign 3.0 x 0.8, hung on chains (origin at the sign's bottom centre)."""
    m = Model("HangingSign")
    m.box(-1.55, -0.05, -0.05, 1.55, 0.85, 0.05, "m_purple")
    m.picture("m_sign_blank", 3.0, 0.8, 0, 0.4, 0.051)
    m.quad("m_sign_blank", [(-1.5, 0.0, -0.051), (1.5, 0.0, -0.051), (1.5, 0.8, -0.051), (-1.5, 0.8, -0.051)],
           (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])
    for x in (-1.3, 1.3):
        pipe(m, (x, 0.85, 0), (x, 0.85 + chain, 0), 0.012, "m_chrome", n=4)
    return m


def days_board():
    m = Model("DaysWithoutIncidentBoard")
    W, H = 3.0, 1.8
    m.box(-W / 2 - 0.06, -0.06, 0, W / 2 + 0.06, H + 0.06, 0.06, "m_purple")
    m.picture("m_days_board", W, H, 0, H / 2, 0.061)
    for x in (-W / 2 - 0.1, W / 2 + 0.1):
        m.box(x - 0.04, H - 0.2, 0.0, x + 0.04, H - 0.1, 0.25, "m_steel_dark")
        m.box(x - 0.08, H - 0.28, 0.2, x + 0.08, H - 0.1, 0.32, "m_glow_amber")
    return m


def module_stand():
    """Module work stand: habitat module segment (dia 2.0, 3.2 long, axis along X) on two cradles."""
    m = Model("ModuleWorkStand")
    pipe(m, (-1.6, 1.4, 0), (1.6, 1.4, 0), 1.0, "m_module", n=20, cap_mat="m_module_cap")
    for x in (-1.62, 1.62):
        pipe(m, (x - 0.03, 1.4, 0), (x + 0.03, 1.4, 0), 1.05, "m_purple", n=20)
    for x in (-1.1, 1.1):
        m.box(x - 0.15, 0, -1.0, x + 0.15, 0.12, 1.0, "m_yellow")
        strut(m, (x, 0.12, -0.9), (x, 0.75, -0.55), 0.12, "m_yellow")
        strut(m, (x, 0.12, 0.9), (x, 0.75, 0.55), 0.12, "m_yellow")
        m.box(x - 0.12, 0.6, -0.8, x + 0.12, 0.75, 0.8, "m_steel_dark")
        for z in (-0.85, 0.85):
            m.cylinder(x, z, 0.07, 0, 0.06, "m_rubber", n=8)
    m.box(-1.25, 0.04, -0.06, 1.25, 0.12, 0.06, "m_steel_dark")
    # work platform step
    m.box(-0.7, 0, 1.15, 0.7, 0.45, 1.7, "m_metal")
    m.box(-0.7, 0.45, 1.15, 0.7, 0.47, 1.7, "m_grate", tile=0.4)
    m.box(-0.7, 0.4, 1.7, 0.7, 0.47, 1.72, "m_hazard", tile=0.3)
    return m


def tool_chest():
    m = Model("ToolChest")
    m.box(-0.5, 0.08, -0.3, 0.5, 1.0, 0.3, "m_purple")
    for k in range(5):
        y = 0.15 + k * 0.17
        m.box(-0.46, y, 0.3, 0.46, y + 0.14, 0.31, "m_blue")
        m.box(-0.2, y + 0.05, 0.31, 0.2, y + 0.08, 0.33, "m_chrome")
    m.box(-0.52, 1.0, -0.32, 0.52, 1.04, 0.32, "m_black")
    for x in (-0.42, 0.42):
        for z in (-0.22, 0.22):
            m.cylinder(x, z, 0.05, 0, 0.08, "m_rubber", n=8)
    return m


def chute():
    """Box drop chute: hopper on a frame, vertical tube, then a slide out to +Z ending at conveyor height."""
    m = Model("BoxChute")
    for x in (-0.8, 0.8):
        for z in (-0.8, 0.8):
            m.box(x - 0.06, 0, z - 0.06, x + 0.06, 5.6, z + 0.06, "m_purple")
            m.box(x - 0.07, 0, z - 0.07, x + 0.07, 1.0, z + 0.07, "m_hazard", tile=0.3)
    for y in (1.8, 3.7, 5.5):
        m.box(-0.86, y, -0.86, 0.86, y + 0.08, -0.74, "m_steel_dark")
        m.box(-0.86, y, 0.74, 0.86, y + 0.08, 0.86, "m_steel_dark")
        m.box(-0.86, y, -0.86, -0.74, y + 0.08, 0.86, "m_steel_dark")
        m.box(0.74, y, -0.86, 0.86, y + 0.08, 0.86, "m_steel_dark")
    # hopper (4 sloped sides)
    t, b = (1.0, 6.6), (0.4, 5.6)
    for k in range(4):
        def rot(x, z):
            c, s = [(1, 0), (0, 1), (-1, 0), (0, -1)][k]
            return (x * c - z * s, z * c + x * s)
        p0 = rot(-b[0], b[0]) + (b[1],)
        p1 = rot(b[0], b[0]) + (b[1],)
        p2 = rot(t[0], t[0]) + (t[1],)
        p3 = rot(-t[0], t[0]) + (t[1],)
        pts = [(p[0], p[2], p[1]) for p in (p0, p1, p2, p3)]
        cx, cz = rot(0, 1)
        m.quad("m_metal", pts, (cx, 0.5, cz))
        m.quad("m_metal", pts[::-1], (-cx, -0.5, -cz))
    for k in range(4):
        x0, z0, x1, z1 = [(-1.02, -1.02, 1.02, -0.98), (-1.02, 0.98, 1.02, 1.02), (-1.02, -1.02, -0.98, 1.02), (0.98, -1.02, 1.02, 1.02)][k]
        m.box(x0, 6.6, z0, x1, 6.72, z1, "m_hazard", tile=0.3)
    # vertical tube
    m.box(-0.4, 2.0, -0.4, 0.4, 5.6, 0.4, "m_chrome", tile=1.0)
    m.box(-0.42, 3.6, -0.42, 0.42, 3.7, 0.42, "m_steel_dark")
    # slide: from (z 0.4, y 2.0) to (z 2.8, y 1.0), U-channel 0.8 wide
    a, b2 = (0.4, 2.0), (2.8, 1.0)
    for s in (-1, 1):
        m.quad("m_chrome", [(s * 0.4, a[1], a[0]), (s * 0.4, b2[1], b2[0]), (s * 0.4, b2[1] + 0.3, b2[0]), (s * 0.4, a[1] + 0.3, a[0])], (s, 0, 0))
        m.quad("m_chrome", [(s * 0.4, a[1] + 0.3, a[0]), (s * 0.4, b2[1] + 0.3, b2[0]), (s * 0.4, b2[1], b2[0]), (s * 0.4, a[1], a[0])], (-s, 0, 0))
    m.quad("m_chrome", [(-0.4, a[1], a[0]), (0.4, a[1], a[0]), (0.4, b2[1], b2[0]), (-0.4, b2[1], b2[0])], (0, 1, 0.4))
    m.quad("m_chrome", [(-0.4, b2[1], b2[0]), (0.4, b2[1], b2[0]), (0.4, a[1], a[0]), (-0.4, a[1], a[0])], (0, -1, -0.4))
    m.box(-0.4, 0.0, 2.6, -0.34, 1.0, 2.66, "m_steel_dark")
    m.box(0.34, 0.0, 2.6, 0.4, 1.0, 2.66, "m_steel_dark")
    return m


def glass_lab():
    """Glass-walled mini lab 6.0 (X) x 7.0 (Z) x 3.0. Door opening on the +Z side at X -2.6..-1.4."""
    m = Model("GlassLab")
    hx, hz, H = 3.0, 3.5, 3.0
    door = (-2.6, -1.4)
    m.box(-hx, 0, -hz, hx, 0.02, hz, "m_panel", tile=1.0)
    # posts
    def posts(a, b, n):
        for i in range(n + 1):
            t = i / n
            x = a[0] + (b[0] - a[0]) * t
            z = a[1] + (b[1] - a[1]) * t
            m.box(x - 0.05, 0, z - 0.05, x + 0.05, H, z + 0.05, "m_steel_dark")
    posts((-hx, -hz), (hx, -hz), 4)
    posts((-hx, -hz), (-hx, hz), 5)
    posts((hx, -hz), (hx, hz), 5)
    for x in (-hx, door[0], door[1], hx):
        m.box(x - 0.05, 0, hz - 0.05, x + 0.05, H, hz + 0.05, "m_steel_dark")
    # glass panes (single quads both ways) + rails
    def pane(x0, z0, x1, z1, y0=0.1, y1=H - 0.1):
        nx, nz = (0, 1) if abs(z0 - z1) < 1e-6 else (1, 0)
        p = [(x0, y0, z0), (x1, y0, z1), (x1, y1, z1), (x0, y1, z0)]
        m.quad("m_glass", p, (nx, 0, nz), [(0, 0), (1, 0), (1, 1), (0, 1)])
        m.quad("m_glass", p[::-1], (-nx, 0, -nz), [(0, 1), (1, 1), (1, 0), (0, 0)])
    pane(-hx, -hz, hx, -hz)
    pane(-hx, -hz, -hx, hz)
    pane(hx, -hz, hx, hz)
    pane(-hx, hz, door[0], hz)
    pane(door[1], hz, hx, hz)
    pane(door[0], hz, door[1], hz, 2.3, H - 0.1)
    for y in (0.0, 1.0, H - 0.1):
        for (x0, z0, x1, z1) in [(-hx, -hz, hx, -hz), (-hx, -hz, -hx, hz), (hx, -hz, hx, hz), (-hx, hz, door[0], hz), (door[1], hz, hx, hz)]:
            m.box(min(x0, x1) - 0.03, y, min(z0, z1) - 0.03, max(x0, x1) + 0.03, y + 0.1, max(z0, z1) + 0.03,
                  "m_purple" if y == 1.0 else "m_steel_dark")
    m.box(door[0], 2.2, hz - 0.04, door[1], 2.3, hz + 0.04, "m_steel_dark")
    # roof
    m.box(-hx - 0.05, H, -hz - 0.05, hx + 0.05, H + 0.12, hz + 0.05, "m_panel")
    m.box(-hx - 0.06, H + 0.02, hz + 0.05, hx + 0.06, H + 0.1, hz + 0.07, "m_green")
    m.box(-1.0, H - 0.03, -1.0, 1.0, H, 1.0, "m_glow_white")
    # bench along the back (-Z) wall
    m.box(-2.7, 0, -3.35, 2.7, 0.9, -2.6, "m_metal")
    m.box(-2.75, 0.9, -3.4, 2.75, 0.95, -2.55, "m_white")
    m.box(-2.7, 0.1, -2.6, 2.7, 0.85, -2.59, "m_blue")
    # sink
    m.box(1.6, 0.9, -3.25, 2.3, 0.96, -2.75, "m_chrome")
    pipe(m, (1.95, 0.95, -3.3), (1.95, 1.25, -3.3), 0.02, "m_chrome", n=6)
    pipe(m, (1.95, 1.25, -3.3), (1.95, 1.25, -3.05), 0.02, "m_chrome", n=6)
    # microscope
    m.box(-0.4, 0.95, -3.2, -0.1, 0.98, -2.9, "m_white")
    pipe(m, (-0.25, 0.98, -3.15), (-0.25, 1.3, -3.1), 0.03, "m_white", n=6)
    pipe(m, (-0.25, 1.3, -3.1), (-0.25, 1.15, -2.95), 0.035, "m_black", n=8)
    # sample trays
    for k in range(4):
        x = -2.4 + k * 0.4
        m.box(x, 0.95, -3.1, x + 0.32, 0.99, -2.8, "m_white")
        for j in range(3):
            m.cylinder(x + 0.06 + j * 0.1, -2.95, 0.03, 0.99, 1.06, ["m_red", "m_green", "m_yellow"][j], n=6)
    # terminal
    m.box(0.5, 0.95, -3.3, 1.2, 1.4, -3.25, "m_black")
    m.picture("m_scr_lab", 0.64, 0.4, 0.85, 1.175, -3.249)
    # sample fridge in the corner (-X, +Z inside)
    m.box(-2.9, 0, 2.6, -2.2, 1.9, 3.35, "m_white")
    m.box(-2.2, 0.05, 2.65, -2.19, 1.85, 3.3, "m_glass")
    m.box(-2.19, 0.9, 3.15, -2.16, 1.4, 3.2, "m_chrome")
    # side table + stool
    m.box(2.2, 0, 0.0, 2.9, 0.9, 2.2, "m_metal")
    m.box(2.15, 0.9, -0.05, 2.95, 0.95, 2.25, "m_white")
    m.cylinder(0.3, -2.1, 0.2, 0.6, 0.66, "m_purple", n=10)
    pipe(m, (0.3, 0.0, -2.1), (0.3, 0.6, -2.1), 0.03, "m_steel_dark", n=6)
    m.cylinder(0.3, -2.1, 0.25, 0.0, 0.03, "m_steel_dark", n=10)
    return m


def glass_lab_door():
    """Sliding glass door leaf 1.2 x 2.2 (origin bottom centre)."""
    m = Model("GlassLabDoor")
    w, h = 1.2, 2.2
    m.box(-w / 2, 0, -0.03, w / 2, 0.08, 0.03, "m_steel_dark")
    m.box(-w / 2, h - 0.08, -0.03, w / 2, h, 0.03, "m_steel_dark")
    m.box(-w / 2, 0, -0.03, -w / 2 + 0.05, h, 0.03, "m_steel_dark")
    m.box(w / 2 - 0.05, 0, -0.03, w / 2, h, 0.03, "m_steel_dark")
    m.box(-w / 2 + 0.05, 0.08, -0.005, w / 2 - 0.05, h - 0.08, 0.005, "m_glass")
    m.box(-w / 2 + 0.05, 0.95, -0.012, w / 2 - 0.05, 1.05, 0.012, "m_purple")
    m.box(w / 2 - 0.15, 0.9, 0.03, w / 2 - 0.1, 1.3, 0.06, "m_chrome")
    return m


def bollard():
    m = Model("SafetyBollard")
    m.cylinder(0, 0, 0.1, 0, 1.0, "m_yellow", n=12, cap="m_yellow")
    m.cylinder(0, 0, 0.102, 0.7, 0.8, "m_black", n=12)
    m.cylinder(0, 0, 0.16, 0, 0.03, "m_steel_dark", n=12)
    return m


# ------------------------------------------------------------------ baked floor markings
# Built straight in the facility's Unity-local frame (x = -file x), placed at the facility origin.

def floor_rect(m, X0, Z0, X1, Z1, y0, y1, mat, tile=0.5):
    m.box(-max(X0, X1), y0, min(Z0, Z1), -min(X0, X1), y1, max(Z0, Z1), mat, tile=tile,
          faces={"-y": None})


def outline(m, X0, Z0, X1, Z1, mat, w=0.08, y=0.036):
    floor_rect(m, X0, Z0, X1, Z0 + w, 0.0, y, mat)
    floor_rect(m, X0, Z1 - w, X1, Z1, 0.0, y, mat)
    floor_rect(m, X0, Z0, X0 + w, Z1, 0.0, y, mat)
    floor_rect(m, X1 - w, Z0, X1, Z1, 0.0, y, mat)


WALKWAY_BEDS = [  # navy lane beds the facility doesn't already have (file coords x0, z0, x1, z1)
    (0.70, 26.40, 16.80, 27.60),     # spine -> robot hangar door
]
WALKWAY_STRIPES = [  # yellow/black robot walkway edges
    (-0.92, 3.60, -0.72, 26.20), (-0.92, 27.80, -0.72, 50.80),       # spine, west edge (gap for the container spur)
    (0.72, 3.60, 0.92, 26.20), (0.72, 27.80, 0.92, 50.80),           # spine, east edge (gap for the hangar lane)
    (-10.90, 26.20, -0.92, 26.40), (-10.90, 27.60, -0.92, 27.80),    # spur to the container door
    (0.92, 26.20, 16.80, 26.40), (0.92, 27.60, 16.80, 27.80),        # lane to the hangar
]


def robot_walkways():
    m = Model("RobotWalkways")
    for x0, z0, x1, z1 in WALKWAY_BEDS:
        floor_rect(m, x0, z0, x1, z1, 0.0, 0.031, "m_lane_navy")
    for x0, z0, x1, z1 in WALKWAY_STRIPES:
        floor_rect(m, x0, z0, x1, z1, 0.0, 0.034, "m_hazard", tile=0.4)
    return m


RED_ZONES = [  # red floor tape outlines
    (-16.75, 44.00, -10.40, 50.75, "Quarantine cage"),
    (-16.80, 42.35, -15.55, 43.70, "Eyewash"),
    (-5.60, 3.60, 5.60, 6.30, "Warehouse door keep-clear"),
    (10.95, 45.75, 13.05, 47.85, "Chute"),
    (-3.75, 22.00, -2.25, 24.00, "Scissor lift"),
    (5.10, 12.40, 8.90, 15.50, "Module stand"),
    (-3.80, 18.10, -2.60, 19.90, "Cable reel (yellow)"),
    (9.60, 19.90, 10.80, 21.70, "Cable reel (orange)"),
    (11.25, 8.05, 13.35, 10.55, "Shrink wrapper"),
]


def red_tape():
    m = Model("RedTapeZones")
    for x0, z0, x1, z1, _ in RED_ZONES:
        outline(m, x0, z0, x1, z1, "m_tape_red")
    floor_rect(m, -5.6, 6.1, 5.6, 6.3, 0.0, 0.037, "m_hazard_red", tile=0.4)
    return m


# ------------------------------------------------------------------ round 2: container centrepiece + replacements

CONT = dict(x0=-14.78, x1=-12.22, z0=20.85, z1=33.35)      # existing container footprint (file coords)
GANTRY = dict(cx=-13.5, cz=27.0, hx=2.8, hz=7.4, h=5.4)    # portal frame over the container


def make_textures_round2():
    rnd = random.Random(5)
    # big cargo status screen
    img = Image.new("RGB", (160, 80), (6, 8, 20))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 159, 79], outline=PURPLE, width=2)
    d.rectangle([2, 2, 157, 15], fill=PURPLE)
    ctext(d, (2, 2, 158, 16), "CARGO MODULE - LOAD PLAN", 10, WHITE)
    # live screen: only the frame and header are baked; CargoScreen.cs draws the numbers at runtime
    d.rectangle([118, 19, 156, 76], outline=(40, 50, 110))
    save(img, "scr_cargo", 4)
    # floor stencil
    img = Image.new("RGB", (128, 48), (16, 30, 84))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 127, 47], outline=YELLOW, width=3)
    ctext(d, (0, 2, 128, 26), "CARGO", 18, YELLOW, shadow=False)
    ctext(d, (0, 24, 128, 46), "MODULE", 13, WHITE, shadow=False)
    save(img, "floor_logo", 4)
    # terminal + console screens
    def screen(name, title, lines, accent=GREEN, w=64, h=40, live=False):
        img = Image.new("RGB", (w, h), (6, 8, 20))
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, w - 1, h - 1], outline=BLUE)
        ctext(d, (0, 2, w, 12), title, 8, CYAN)
        if not live:
            for i, (txt, col) in enumerate(lines):
                d.text((4, 14 + i * 8), txt, font=font(7), fill=col)
            d.rectangle([4, h - 6, 4 + int((w - 8) * 0.68), h - 4], fill=accent)
        save(img, name, 4)
    # live screens: CargoScreen.cs fills in the lines and the bar
    screen("scr_console", "CARGO", [], live=True)
    screen("scr_terminal", "MANIFEST", [], live=True)
    screen("scr_packing", "PACK", [("BOX 0417", WHITE), ("12.4 kg", GREEN)])
    img = Image.new("RGB", (32, 12), (6, 8, 20))
    d = ImageDraw.Draw(img)
    ctext(d, (0, 0, 32, 12), "0412", 9, GREEN)
    save(img, "scr_scale", 4)
    img = Image.new("RGB", (48, 48), WHITE)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 47, 47], outline=(10, 150, 60), width=3)
    d.rectangle([19, 8, 28, 30], fill=(10, 150, 60))
    d.rectangle([12, 15, 35, 23], fill=(10, 150, 60))
    ctext(d, (0, 32, 48, 46), "FIRST AID", 7, (10, 150, 60), shadow=False)
    save(img, "sign_firstaid", 4)
    img = Image.new("RGB", (48, 24), YELLOW)
    d = ImageDraw.Draw(img)
    ctext(d, (0, 0, 48, 24), "SPILL KIT", 9, BLACK, shadow=False)
    save(img, "sign_spill", 4)
    solid("bin_blue", BLUE)
    solid("bin_green", (20, 160, 60))
    solid("rack_orange", (255, 120, 20))


def gantry():
    """Portal frame over the container: 4 columns, header beams, floodlight bars. Local frame = container centre."""
    m = Model("CargoGantry")
    hx, hz, H = GANTRY["hx"], GANTRY["hz"], GANTRY["h"]
    for x in (-hx, hx):
        for z in (-hz, hz):
            m.box(x - 0.15, 0, z - 0.15, x + 0.15, H, z + 0.15, "m_purple")
            m.box(x - 0.16, 0, z - 0.16, x + 0.16, 1.2, z + 0.16, "m_hazard", tile=0.4)
            m.box(x - 0.3, 0, z - 0.3, x + 0.3, 0.04, z + 0.3, "m_steel_dark")
    for z in (-hz, hz):
        m.box(-hx - 0.15, H, z - 0.2, hx + 0.15, H + 0.45, z + 0.2, "m_blue")
        m.box(-hx - 0.15, H + 0.18, z + 0.2, hx + 0.15, H + 0.27, z + 0.21, "m_green")
        m.box(-hx - 0.15, H + 0.18, z - 0.21, hx + 0.15, H + 0.27, z - 0.2, "m_green")
    for x in (-hx, hx):
        m.box(x - 0.15, H, -hz + 0.2, x + 0.15, H + 0.45, hz - 0.2, "m_blue")
        # floodlight bar under each long beam
        for z in (-4.5, -1.5, 1.5, 4.5):
            m.box(x - 0.18, H - 0.25, z - 0.35, x + 0.18, H, z + 0.35, "m_steel_dark")
            m.box(x - 0.15, H - 0.26, z - 0.32, x + 0.15, H - 0.25, z + 0.32, "m_glow_white")
    # knee braces
    for x in (-hx, hx):
        for z in (-hz, hz):
            dz = 1.0 if z < 0 else -1.0
            strut(m, (x, H - 1.0, z), (x, H, z + dz), 0.08, "m_purple")
            dx = 1.0 if x < 0 else -1.0
            strut(m, (x, H - 1.0, z), (x + dx, H, z), 0.08, "m_purple")
    return m


def cargo_screen():
    m = Model("CargoStatusScreen")
    W, Hh = 3.2, 1.6
    m.box(-W / 2 - 0.08, -0.08, -0.1, W / 2 + 0.08, Hh + 0.08, 0.0, "m_steel_dark")
    m.picture("m_scr_cargo", W, Hh, 0, Hh / 2, 0.002)
    for x in (-1.2, 1.2):
        pipe(m, (x, Hh + 0.08, -0.05), (x, Hh + 0.55, -0.05), 0.02, "m_chrome", n=4)
    return m


def container_barrier():
    """Stanchion posts with belts around the container (baked in facility-local coords)."""
    m = Model("ContainerBarrier")
    W0, W1 = -15.6, -11.3
    S0, S1 = 19.95, 34.25
    runs = [((W0, S0), (W0, S1)), ((W0, S0), (W1, S0)), ((W0, S1), (W1, S1)),
            ((W1, S0), (W1, 25.4)), ((W1, 28.6), (W1, 30.2)), ((W1, 31.8), (W1, S1))]
    def P(X, Z, y=0.0):
        return (-X, y, Z)
    posts = set()
    for (ax, az), (bx, bz) in runs:
        L = math.dist((ax, az), (bx, bz))
        n = max(1, int(round(L / 1.8)))
        prev = None
        for i in range(n + 1):
            t = i / n
            X, Z = ax + (bx - ax) * t, az + (bz - az) * t
            key = (round(X, 2), round(Z, 2))
            if key not in posts:
                posts.add(key)
                m.cylinder(-X, Z, 0.17, 0.0, 0.03, "m_steel_dark", n=10)
                m.cylinder(-X, Z, 0.03, 0.03, 0.95, "m_chrome", n=8)
                m.cylinder(-X, Z, 0.045, 0.95, 1.0, "m_purple", n=8)
            if prev:
                a, b = P(prev[0], prev[1], 0.86), P(X, Z, 0.86)
                if abs(a[0] - b[0]) < 1e-6:
                    m.box(a[0] - 0.006, 0.82, min(a[2], b[2]) + 0.03, a[0] + 0.006, 0.9, max(a[2], b[2]) - 0.03, "m_hazard", tile=0.3)
                else:
                    m.box(min(a[0], b[0]) + 0.03, 0.82, a[2] - 0.006, max(a[0], b[0]) - 0.03, 0.9, a[2] + 0.006, "m_hazard", tile=0.3)
            prev = (X, Z)
    return m


def cargo_bay_floor():
    """Painted frame around the container pad (baked)."""
    m = Model("CargoBayFloor")
    X0, Z0, X1, Z1 = -16.05, 19.65, -10.95, 34.35
    w = 0.25
    for (a, b, c, d) in [(X0, Z0, X1, Z0 + w), (X0, Z1 - w, X1, Z1), (X0, Z0, X0 + w, Z1), (X1 - w, Z0, X1, Z1)]:
        floor_rect(m, a, b, c, d, 0.0, 0.034, "m_purple")
    g = 0.06
    X0i, Z0i, X1i, Z1i = X0 + w + 0.05, Z0 + w + 0.05, X1 - w - 0.05, Z1 - w - 0.05
    for (a, b, c, d) in [(X0i, Z0i, X1i, Z0i + g), (X0i, Z1i - g, X1i, Z1i), (X0i, Z0i, X0i + g, Z1i), (X1i - g, Z0i, X1i, Z1i)]:
        floor_rect(m, a, b, c, d, 0.0, 0.035, "m_green")
    for (cx, cz) in [(X0, Z0), (X1, Z0), (X0, Z1), (X1, Z1)]:
        sx = 1 if cx == X0 else -1
        sz = 1 if cz == Z0 else -1
        floor_rect(m, min(cx, cx + sx * 0.8), min(cz, cz + sz * 0.25), max(cx, cx + sx * 0.8), max(cz, cz + sz * 0.25), 0.0, 0.037, "m_hazard", tile=0.4)
        floor_rect(m, min(cx, cx + sx * 0.25), min(cz, cz + sz * 0.8), max(cx, cx + sx * 0.25), max(cz, cz + sz * 0.8), 0.0, 0.037, "m_hazard", tile=0.4)
    return m


def floor_logo():
    m = Model("CargoFloorLogo")
    m.picture_up("m_floor_logo", 2.6, 0.975, 0, 0.0, 0)
    return m


def door_ramp():
    """Low steel ramp up to the container door. High edge at -Z (put it against the container)."""
    m = Model("ContainerDoorRamp")
    w, d, h = 1.7, 1.0, 0.1
    m.quad("m_deckplate", [(-w / 2, h, -d / 2), (w / 2, h, -d / 2), (w / 2, 0.0, d / 2), (-w / 2, 0.0, d / 2)], (0, 1, 0.1),
           [(0, 0), (1.7, 0), (1.7, 1), (0, 1)])
    for s in (-1, 1):
        m.tri("m_hazard", [(s * w / 2, 0, -d / 2), (s * w / 2, h, -d / 2), (s * w / 2, 0, d / 2)], (s, 0, 0))
    m.box(-w / 2, 0, -d / 2, w / 2, h, -d / 2 + 0.02, "m_steel_dark")
    m.box(-w / 2, 0.0, d / 2 - 0.08, w / 2, 0.012, d / 2, "m_hazard", tile=0.3)
    return m


def loading_terminal():
    m = Model("LoadingTerminal")
    m.box(-0.25, 0, -0.2, 0.25, 0.05, 0.2, "m_steel_dark")
    m.box(-0.08, 0.05, -0.08, 0.08, 1.0, 0.08, "m_purple")
    m.box(-0.3, 1.0, -0.22, 0.3, 1.05, 0.22, "m_metal")
    m.quad("m_scr_terminal", [(0.27, 1.06, 0.2), (-0.27, 1.06, 0.2), (-0.27, 1.3, -0.12), (0.27, 1.3, -0.12)], (0, 0.8, 0.6))
    m.box(-0.3, 1.05, -0.22, 0.3, 1.32, -0.14, "m_metal")
    m.box(0.12, 1.0, 0.15, 0.24, 1.08, 0.22, "m_black")
    return m


def pallet_rack():
    """One bay of pallet racking (2.7 wide, 1.1 deep, 4.4 tall), loaded. Front = +Z."""
    m = Model("PalletRack")
    W, D, H = 2.7, 1.1, 4.4
    for x in (-W / 2, W / 2):
        for z in (-D / 2, D / 2):
            m.box(x - 0.05, 0, z - 0.04, x + 0.05, H, z + 0.04, "m_blue")
            m.box(x - 0.09, 0, z - 0.09, x + 0.09, 0.02, z + 0.09, "m_steel_dark")
        for k in range(6):
            y0 = 0.3 + k * 0.7
            strut(m, (x, y0, -D / 2 + 0.05), (x, y0 + 0.6, D / 2 - 0.05), 0.03, "m_blue")
        m.box(x - 0.06, 0, D / 2 - 0.05, x + 0.06, 0.6, D / 2 + 0.06, "m_yellow")
    levels = [1.5, 3.0]
    for y in levels:
        for z in (-D / 2, D / 2):
            m.box(-W / 2 + 0.05, y - 0.12, z - 0.05, W / 2 - 0.05, y, z + 0.05, "m_rack_orange")
        for x in (-0.9, 0.0, 0.9):
            m.box(x - 0.02, y - 0.03, -D / 2, x + 0.02, y, D / 2, "m_steel_dark")
    # loads: floor level, level 1, level 2
    def pallet_at(x, y):
        for xx in (x - 0.55, x, x + 0.55):
            m.box(xx - 0.05, y, -0.5, xx + 0.05, y + 0.1, 0.5, "m_wood")
        m.box(x - 0.6, y + 0.1, -0.5, x + 0.6, y + 0.14, 0.5, "m_wood", tile=0.5)
    pallet_at(-0.65, 0.0)
    m.box(-1.22, 0.14, -0.45, -0.08, 1.0, 0.45, "m_box", stretch=True)
    pallet_at(0.65, 0.0)
    for x in (0.36, 0.94):
        for z in (-0.25, 0.25):
            m.cylinder(x, z, 0.22, 0.14, 0.95, "m_drum", n=12, cap="m_steel_dark")
    pallet_at(-0.65, 1.5)
    m.box(-1.2, 1.64, -0.45, -0.1, 2.5, 0.45, "m_crate", stretch=True)
    pallet_at(0.65, 1.5)
    m.box(0.1, 1.64, -0.45, 0.62, 2.15, 0.0, "m_box", stretch=True)
    m.box(0.68, 1.64, -0.45, 1.2, 2.15, 0.0, "m_box", stretch=True)
    m.box(0.1, 1.64, 0.02, 1.2, 2.3, 0.45, "m_box", stretch=True)
    pallet_at(-0.65, 3.0)
    m.box(-1.22, 3.14, -0.45, -0.08, 3.7, 0.45, "m_wrap", tile=0.5)
    pallet_at(0.65, 3.0)
    m.box(0.1, 3.14, -0.45, 1.2, 4.0, 0.45, "m_box", stretch=True)
    return m


def packing_station():
    m = Model("PackingStation")
    L, D, H = 2.0, 0.8, 0.9
    m.box(-L / 2, H - 0.05, -D / 2, L / 2, H, D / 2, "m_panel")
    for x in (-L / 2 + 0.05, L / 2 - 0.05):
        for z in (-D / 2 + 0.05, D / 2 - 0.05):
            m.box(x - 0.03, 0, z - 0.03, x + 0.03, H - 0.05, z + 0.03, "m_steel_dark")
    m.box(-L / 2 + 0.05, 0.2, -D / 2 + 0.05, L / 2 - 0.05, 0.23, D / 2 - 0.05, "m_metal")
    for k in range(3):
        m.box(-0.9 + k * 0.05, 0.23 + k * 0.08, -0.3, -0.3 + k * 0.05, 0.3 + k * 0.08, 0.3, "m_box", stretch=True)
    # shelf + roll of tape + monitor
    for x in (-0.95, 0.95):
        pipe(m, (x, H, -D / 2 + 0.05), (x, H + 0.9, -D / 2 + 0.05), 0.02, "m_steel_dark", n=6)
    m.box(-0.97, H + 0.85, -D / 2, 0.97, H + 0.9, -D / 2 + 0.3, "m_metal")
    m.box(-0.2, H + 0.3, -D / 2 + 0.05, 0.25, H + 0.6, -D / 2 + 0.08, "m_black")
    m.picture("m_scr_packing", 0.42, 0.27, 0.025, H + 0.45, -D / 2 + 0.081)
    m.box(0.3, H, -0.05, 0.75, H + 0.04, 0.3, "m_steel_dark")
    m.box(0.33, H + 0.04, -0.02, 0.72, H + 0.05, 0.27, "m_chrome")
    m.box(-0.75, H, -0.1, -0.35, H + 0.3, 0.25, "m_box", stretch=True)
    m.cylinder(0.0, 0.15, 0.08, H, H + 0.05, "m_cable_yellow", n=10)
    return m


def shrink_wrapper():
    m = Model("ShrinkWrapper")
    m.cylinder(0, 0, 0.85, 0, 0.1, "m_steel_dark", n=24, cap="m_metal")
    m.box(0.85, 0, -0.25, 1.25, 0.4, 0.25, "m_purple")
    m.box(0.95, 0.4, -0.12, 1.15, 2.6, 0.12, "m_purple")
    m.box(0.8, 1.2, -0.18, 0.98, 1.6, 0.18, "m_steel_dark")
    m.cylinder(0.8, 0.0, 0.06, 1.15, 1.65, "m_wrap", n=10)
    m.box(1.0, 1.8, 0.12, 1.12, 2.0, 0.14, "m_glow_green")
    # wrapped pallet on the turntable
    for xx in (-0.55, 0.0, 0.55):
        m.box(xx - 0.05, 0.1, -0.5, xx + 0.05, 0.2, 0.5, "m_wood")
    m.box(-0.6, 0.2, -0.5, 0.6, 0.24, 0.5, "m_wood")
    m.box(-0.58, 0.24, -0.48, 0.58, 1.3, 0.48, "m_wrap", tile=0.5)
    return m


def floor_scale():
    m = Model("FloorScale")
    m.box(-0.75, 0, -0.75, 0.75, 0.06, 0.75, "m_deckplate", tile=0.5)
    m.box(-0.77, 0, -0.77, 0.77, 0.05, -0.7, "m_hazard", tile=0.3)
    m.box(-0.77, 0, 0.7, 0.77, 0.05, 0.77, "m_hazard", tile=0.3)
    pipe(m, (0.95, 0, -0.6), (0.95, 1.2, -0.6), 0.03, "m_steel_dark", n=6)
    m.cylinder(0.95, -0.6, 0.16, 0, 0.03, "m_steel_dark", n=10)
    m.box(0.8, 1.2, -0.68, 1.1, 1.4, -0.56, "m_metal")
    m.picture("m_scr_scale", 0.26, 0.1, 0.95, 1.3, -0.559)
    return m


def pallet_jack():
    m = Model("PalletJack")
    for x in (-0.2, 0.2):
        m.box(x - 0.08, 0.03, -0.6, x + 0.08, 0.08, 0.6, "m_yellow")
        m.cylinder(x, -0.55, 0.04, 0.0, 0.06, "m_rubber", n=8)
    m.box(-0.3, 0.03, 0.6, 0.3, 0.3, 0.75, "m_yellow")
    m.cylinder(0, 0.75, 0.09, 0.0, 0.05, "m_rubber", n=10)
    strut(m, (0, 0.3, 0.7), (0, 1.15, 0.95), 0.04, "m_steel_dark")
    pipe(m, (-0.15, 1.15, 0.95), (0.15, 1.15, 0.95), 0.025, "m_black", n=6)
    return m


def empty_pallets():
    m = Model("EmptyPalletStack")
    for k in range(7):
        y = k * 0.15
        for x in (-0.55, 0.0, 0.55):
            m.box(x - 0.05, y, -0.5, x + 0.05, y + 0.1, 0.5, "m_wood")
        m.box(-0.6, y + 0.1, -0.5, 0.6, y + 0.145, 0.5, "m_wood", tile=0.5)
    return m


def first_aid():
    m = Model("FirstAidStation")
    m.box(-0.35, 0, 0, 0.35, 0.6, 0.18, "m_white")
    m.picture("m_sign_firstaid", 0.4, 0.4, 0, 0.3, 0.181)
    m.box(0.25, 0.25, 0.18, 0.29, 0.35, 0.2, "m_chrome")
    return m


def spill_kit():
    m = Model("SpillKit")
    m.cylinder(0, 0, 0.32, 0, 0.85, "m_yellow", n=14, cap="m_yellow")
    m.cylinder(0, 0, 0.34, 0.85, 0.92, "m_black", n=14)
    m.picture("m_sign_spill", 0.4, 0.2, 0, 0.55, 0.325)
    return m


def recycle_bins():
    m = Model("RecycleBins")
    for x, mat in ((-0.35, "m_bin_blue"), (0.35, "m_bin_green")):
        m.box(x - 0.3, 0, -0.3, x + 0.3, 0.9, 0.3, mat)
        m.box(x - 0.32, 0.9, -0.32, x + 0.32, 0.95, 0.32, "m_black")
    return m


# ------------------------------------------------------------------ model list

PAD_D = [1.4, 1.7, 2.0, 2.3, 2.6]
INNER_DOOR = dict(w=11.28, h=3.9)
OUTER_DOOR = dict(w=11.28, h=3.7)


def build_models():
    models = [
        garage_frame("GarageDoorFrame_Inner", INNER_DOOR["w"], INNER_DOOR["h"]),
        garage_frame("GarageDoorFrame_Outer", OUTER_DOOR["w"], OUTER_DOOR["h"]),
        garage_curtain("GarageDoorCurtain_Inner", INNER_DOOR["w"], INNER_DOOR["h"]),
        garage_curtain("GarageDoorCurtain_Outer", OUTER_DOOR["w"], OUTER_DOOR["h"]),
        work_light(), rack_stack(), rail_bundle(), rolling_stair(), beacon(),
        staging_pallet("Boxes"), staging_pallet("Drums"), staging_pallet("Crate"),
        hand_truck(), conveyor_straight(), conveyor_end(),
        catwalk("Catwalk_EW", 3.02), catwalk("Catwalk_EW_Open", 3.02, rail_out=False),
        catwalk("Catwalk_NS", 3.161), catwalk("CatwalkLanding", 1.2, rail_out=False),
        catwalk_corner(), catwalk_end(),
        stair("MezzStair_Floor", 4.6, 0.28, 1.1), stair("MezzStair_Catwalk", 2.4, 0.25, 1.1),
        mezzanine(), mezz_console(), scissor_lift(), quarantine_cage(),
        inspection_table("S", 1.0, 0.7), inspection_table("M", 1.6, 0.8),
        inspection_table("L", 2.4, 1.0), label_printer_big(), label_printer_small(),
        cable_reel("yellow"), cable_reel("orange"), sprinkler_pipe(), sprinkler_head(),
        duct_segment(), duct_end(), eyewash(), extinguisher(), ppe_dispenser(), exit_sign(),
        wall_sign(), hanging_sign(), days_board(), module_stand(), tool_chest(), chute(),
        glass_lab(), glass_lab_door(), bollard(), red_tape(),
        gantry(), cargo_screen(), container_barrier(), cargo_bay_floor(), floor_logo(), door_ramp(),
        loading_terminal(), pallet_rack(), packing_station(), shrink_wrapper(), floor_scale(), pallet_jack(),
        empty_pallets(), first_aid(), spill_kit(), recycle_bins(), robot_walkways(),
    ]
    banner = hanging_sign(0.25)
    banner.name = "BannerSign"
    models.append(banner)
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


# ------------------------------------------------------------------ layout (file coordinates)

N, S, E, W = 0, 180, 270, 90     # yaw that makes a prop's front face file +Z / -Z / +X / -X
CAT_Y = 7.0
MEZZ_Y = 4.6
WALL_W, WALL_E, WALL_S = -17.0, 17.0, 3.47
GROUPS = ["WarehouseDoors", "CargoContainer", "ContainerStaging", "StagingArea", "Racking", "Mezzanine",
          "Catwalks", "Conveyors", "FoodLab", "Quarantine", "Inspection", "Workshop", "Ventilation",
          "FireSafety", "SafetyGear", "Signs", "RobotWalkways"]


def face_to(dx, dz):
    """Yaw that points a prop's front along file direction (dx, dz)."""
    return round(math.degrees(math.atan2(-dx, dz)) % 360, 1)


def P(group, name, model, X, Y, Z, rot=0, kind="floor", text="", fx="", a=0.0, b=0.0, extra=""):
    assert group in GROUPS, group
    return dict(group=group, name=name, model=model, X=round(X, 3), Y=round(Y, 3), Z=round(Z, 3), rot=rot % 360,
                kind=kind, text=text, fx=fx, a=a, b=b, extra=extra)


def pad_centres():
    out = []
    z = 4.2
    for i, d in enumerate(PAD_D):
        z += 0.7 + d / 2
        out.append(round(z, 3))
        z += d / 2
    return out


def layout():
    L = []
    # ---- warehouse roll-up doors (the facility's two green frames: hall side and warehouse side of the vestibule)
    L.append(P("WarehouseDoors", "WarehouseDoor_Hall", "GarageDoorFrame_Inner", 0, 0, 3.47, N, kind="door_rollup",
               a=INNER_DOOR["w"], b=INNER_DOOR["h"], extra="GarageDoorCurtain_Inner"))
    L.append(P("WarehouseDoors", "WarehouseDoor_Warehouse", "GarageDoorFrame_Outer", 0, 0, 0.14, N, kind="door_rollup",
               a=OUTER_DOOR["w"], b=OUTER_DOOR["h"], extra="GarageDoorCurtain_Outer"))
    for x in (-5.0, 5.0):
        L.append(P("WarehouseDoors", "DoorBeacon", "WarningBeacon", x, 4.4, 3.74, N, kind="high", fx="beacon"))
    for x in (-6.3, 6.5):
        L.append(P("WarehouseDoors", "Bollard", "SafetyBollard", x, 0, 4.3))
    # ---- the cargo container: the centrepiece of the hall (nothing is placed inside or under it)
    g = GANTRY
    L.append(P("CargoContainer", "CargoBayFloor", "CargoBayFloor", 0, 0, 0, 0, kind="baked"))
    L.append(P("CargoContainer", "ContainerBarrier", "ContainerBarrier", 0, 0, 0, 0, kind="baked"))
    L.append(P("CargoContainer", "CargoGantry", "CargoGantry", g["cx"], 0, g["cz"], N, kind="structure", fx="gantry"))
    for z in (g["cz"] - g["hz"], g["cz"] + g["hz"]):
        L.append(P("CargoContainer", "GantryBeacon", "WarningBeacon", g["cx"] + g["hx"], g["h"] + 0.45, z, N, kind="high", fx="beacon"))
    L.append(P("CargoContainer", "Banner_South", "BannerSign", g["cx"], g["h"] - 1.1, g["cz"] - g["hz"], S, kind="sign_hang",
               text="LLASO CARGO MODULE"))
    L.append(P("CargoContainer", "Banner_North", "BannerSign", g["cx"], g["h"] - 1.1, g["cz"] + g["hz"], N, kind="sign_hang",
               text="LLASO CARGO MODULE"))
    L.append(P("CargoContainer", "CargoStatusScreen", "CargoStatusScreen", g["cx"] + g["hx"] + 0.15, g["h"] - 2.15, g["cz"], E, kind="high"))
    L.append(P("CargoContainer", "CargoFloorLogo", "CargoFloorLogo", -6.2, 0.036, 29.4, E, kind="decal"))
    L.append(P("RobotWalkways", "RobotWalkways", "RobotWalkways", 0, 0, 0, 0, kind="baked"))
    L.append(P("CargoContainer", "ContainerDoorRamp", "ContainerDoorRamp", -11.45, 0, 27.05, E, kind="decal"))
    L.append(P("CargoContainer", "LoadingTerminal", "LoadingTerminal", -10.6, 0, 24.6, E))
    # ---- around the container
    L.append(P("ContainerStaging", "RollingStair", "RollingStair", -10.0, 0, 31.0, E))
    for nm, mdl, x, z in [("StagingPallet_A1", "StagingPallet_Boxes", -8.5, 21.4), ("StagingPallet_A2", "StagingPallet_Drums", -5.8, 21.4),
                          ("StagingPallet_A3", "StagingPallet_Crate", -8.5, 23.9)]:
        L.append(P("ContainerStaging", nm, mdl, x, 0, z, N))
    L.append(P("ContainerStaging", "SpareRackFrames", "SpareRackFrames", -13.0, 0, 18.4, N))
    L.append(P("ContainerStaging", "SpareRails", "SpareRails", -5.3, 0, 33.1, N))
    L.append(P("ContainerStaging", "CableReel_Yellow", "CableReel_Yellow", -3.2, 0, 18.6, N))
    L.append(P("ContainerStaging", "ScissorLiftTable", "ScissorLiftTable", -3.0, 0, 23.0, N))
    L.append(P("ContainerStaging", "HandTruck_1", "HandTruck", -6.5, 0, 30.0, 30))
    L.append(P("ContainerStaging", "HandTruck_2", "HandTruck", -2.8, 0, 35.5, 200))
    # ---- staging area (hangar side)
    for nm, mdl, x, z in [("StagingPallet_B1", "StagingPallet_Boxes", 10.0, 34.0), ("StagingPallet_B2", "StagingPallet_Drums", 10.0, 41.0),
                          ("StagingPallet_B3", "StagingPallet_Crate", 10.0, 43.4)]:
        L.append(P("StagingArea", nm, mdl, x, 0, z, N))
    for i, (x, z) in enumerate([(8.6, 32.2), (3.0, 33.0), (3.0, 45.6)]):
        L.append(P("StagingArea", "WorkLight_%d" % (i + 1), "WorkLight", x, 0, z, face_to(6.3 - x, 39.2 - z), fx="worklight"))
    L.append(P("StagingArea", "FloorScale", "FloorScale", 6.3, 0, 35.0, N))
    L.append(P("StagingArea", "PalletJack", "PalletJack", 6.0, 0, 38.8, 15))
    L.append(P("StagingArea", "EmptyPalletStack", "EmptyPalletStack", 6.3, 0, 42.4, N))
    L.append(P("StagingArea", "PackingStation", "PackingStation", 6.5, 0, 45.2, S))
    L.append(P("StagingArea", "RecycleBins", "RecycleBins", 8.6, 0, 45.3, S))
    L.append(P("StagingArea", "HandTruck_3", "HandTruck", 2.6, 0, 44.0, 70))
    # ---- pallet racking + packing (south-east corner)
    for i, z in enumerate((5.1, 8.05, 11.0, 13.95)):
        L.append(P("Racking", "PalletRack_%d" % (i + 1), "PalletRack", 16.29, 0, z, W))
    L.append(P("Racking", "ShrinkWrapper", "ShrinkWrapper", 12.3, 0, 9.5, W))
    L.append(P("Racking", "PackingStation_2", "PackingStation", 9.8, 0, 6.5, E))
    L.append(P("Racking", "PalletJack_2", "PalletJack", 13.5, 0, 14.6, W))
    L.append(P("Racking", "EmptyPalletStack_2", "EmptyPalletStack", 13.0, 0, 5.0, N))
    L.append(P("Racking", "HandTruck_4", "HandTruck", 10.5, 0, 12.0, 340))
    L.append(P("Racking", "CableReel_Orange", "CableReel_Orange", 10.2, 0, 20.4, N))
    L.append(P("FireSafety", "RedTapeZones", "RedTapeZones", 0, 0, 0, 0, kind="baked"))
    # ---- mezzanine by the hangar door
    L.append(P("Mezzanine", "Mezzanine", "Mezzanine", 14.625, 0, 27.0, N, kind="structure"))
    L.append(P("Mezzanine", "MezzStair_Floor", "MezzStair_Floor", 16.17, 0, 37.0 + 0.28 * 23, S))
    L.append(P("Mezzanine", "MezzStair_Catwalk", "MezzStair_Catwalk", 15.15, MEZZ_Y, 29.8, N, kind="high"))
    L.append(P("Mezzanine", "MezzConsole", "MezzConsole", 13.0, MEZZ_Y, 24.5, E, kind="high"))
    L.append(P("Mezzanine", "ToolChest_Mezz", "ToolChest", 16.3, MEZZ_Y, 19.0, W, kind="high"))
    L.append(P("Mezzanine", "HandTruck_5", "HandTruck", 13.0, MEZZ_Y, 35.0, 120, kind="high"))
    for z in (17.1, 36.9):
        L.append(P("Mezzanine", "MezzBeacon", "WarningBeacon", 12.45, MEZZ_Y + 1.13, z, N, kind="high", fx="beacon"))
    # ---- catwalks around the roof (loop) + landing to the mezzanine stair
    xw, xe = -16.30, 16.31
    zs, zn = 4.06, 50.36
    L.append(P("Catwalks", "Catwalk_CornerSW", "CatwalkCorner", xw, CAT_Y, zs, S, kind="high"))
    L.append(P("Catwalks", "Catwalk_CornerNW", "CatwalkCorner", xw, CAT_Y, zn, W, kind="high"))
    L.append(P("Catwalks", "Catwalk_CornerNE", "CatwalkCorner", xe, CAT_Y, zn, N, kind="high"))
    L.append(P("Catwalks", "Catwalk_CornerSE", "CatwalkCorner", xe, CAT_Y, zs, E, kind="high"))
    for k in range(15):
        z = 4.56 + 1.51 + 3.02 * k
        L.append(P("Catwalks", "Catwalk_W%02d" % k, "Catwalk_EW", xw, CAT_Y, z, S, kind="high"))
        open_seg = abs(z - 33.3) < 1.5
        L.append(P("Catwalks", "Catwalk_E%02d" % k, "Catwalk_EW_Open" if open_seg else "Catwalk_EW", xe, CAT_Y, z, N, kind="high"))
    for k in range(10):
        x = -15.80 + 3.161 * (k + 0.5)
        L.append(P("Catwalks", "Catwalk_N%02d" % k, "Catwalk_NS", x, CAT_Y, zn, W, kind="high"))
        L.append(P("Catwalks", "Catwalk_S%02d" % k, "Catwalk_NS", x, CAT_Y, zs, E, kind="high"))
    L.append(P("Catwalks", "CatwalkLanding", "CatwalkLanding", 15.15, CAT_Y, 33.3, W, kind="high"))
    L.append(P("Catwalks", "CatwalkLanding_EndRail", "CatwalkEndRail", 14.55, CAT_Y, 33.3, W, kind="high"))
    # ---- conveyors + chute
    L.append(P("Conveyors", "BoxChute", "BoxChute", 12.0, 0, 46.8, W))
    L.append(P("Conveyors", "ChuteBeacon", "WarningBeacon", 11.0, 6.72, 47.8, N, kind="high", fx="beacon"))
    for i, x in enumerate((8.2, 6.2, 4.2, 2.2)):
        L.append(P("Conveyors", "ConveyorA_%d" % (i + 1), "ConveyorStraight", x, 0, 46.8, W))
    L.append(P("Conveyors", "ConveyorA_End", "ConveyorEndStop", 1.15, 0, 46.8, W))
    for i, z in enumerate((5.0, 7.0, 9.0, 11.0)):
        L.append(P("Conveyors", "ConveyorB_%d" % (i + 1), "ConveyorStraight", -9.6, 0, z, N))
    L.append(P("Conveyors", "ConveyorB_End", "ConveyorEndStop", -9.6, 0, 12.05, N))
    L.append(P("Conveyors", "LabelPrinter_Large", "LabelPrinter_Large", -8.4, 0, 3.9, N))
    L.append(P("Conveyors", "LabelPrinter_Small", "LabelPrinter_Small", -7.2, 0, 3.8, N))
    # ---- glass mini lab for food checks
    L.append(P("FoodLab", "GlassLab", "GlassLab", -13.45, 0, 7.2, N, fx="lab"))
    L.append(P("FoodLab", "GlassLabDoor", "GlassLabDoor", -11.45, 0, 10.78, N, kind="door_slide", a=1.25))
    # ---- quarantine cage + eyewash
    L.append(P("Quarantine", "QuarantineCage", "QuarantineCage", -14.25, 0, 47.4, E))
    L.append(P("SafetyGear", "EyewashStation", "EyewashStation", -16.45, 0, 43.0, E))
    # ---- inspection tables (S, M, L)
    for nm, x, z in [("L", -9.4, 46.4), ("M", -6.6, 46.5), ("S", -4.4, 46.6)]:
        L.append(P("Inspection", "InspectionTable_" + nm, "InspectionTable_" + nm, x, 0, z, S))
    # ---- workshop: module work stand, tool chest
    L.append(P("Workshop", "ModuleWorkStand", "ModuleWorkStand", 7.0, 0, 13.6, N))
    L.append(P("Workshop", "WorkLight_Module", "WorkLight", 4.0, 0, 11.2, face_to(3.0, 2.4), fx="worklight"))
    L.append(P("Workshop", "ToolChest", "ToolChest", 4.0, 0, 15.5, N))
    # ---- ventilation ducts
    for x in (-6.5, 5.5):
        for k in range(7):
            L.append(P("Ventilation", "VentDuct", "VentDuct", x, 8.8, 9.0 + 6 * k, N, kind="high"))
        L.append(P("Ventilation", "VentDuctEnd", "VentDuctEnd", x, 8.8, 6.0, N, kind="high"))
        L.append(P("Ventilation", "VentDuctEnd", "VentDuctEnd", x, 8.8, 48.0, S, kind="high"))
    # ---- fire safety: sprinklers, extinguishers
    for x in (-12.0, -2.5, 2.5, 12.0):
        for k in range(7):
            L.append(P("FireSafety", "SprinklerPipe", "SprinklerPipe", x, 8.95, 9.0 + 6 * k, N, kind="high"))
        for k in range(15):
            L.append(P("FireSafety", "FireSprinkler", "FireSprinkler", x, 8.9, 6.0 + 3 * k, N, kind="high"))
    for x, y, z, r in [(WALL_W, 1.05, 11.6, E), (WALL_W, 1.05, 42.0, E), (WALL_E, 1.05, 20.8, W), (WALL_E, 1.05, 45.5, W),
                       (-6.4, 1.05, WALL_S, N), (6.5, 1.05, WALL_S, N), (WALL_E, MEZZ_Y + 1.05, 30.5, W)]:
        L.append(P("FireSafety", "FireExtinguisher", "FireExtinguisher", x, y, z, r, kind="wall"))
    # ---- safety gear
    for z in (18.3, 35.6):
        L.append(P("SafetyGear", "PPEDispenser", "PPEDispenser", WALL_W, 1.05, z, E, kind="wall"))
    L.append(P("SafetyGear", "PPEDispenser", "PPEDispenser", WALL_E, 1.05, 33.0, W, kind="wall"))
    for z in (15.0, 39.0):
        L.append(P("SafetyGear", "ExitSign", "ExitSign", WALL_W, 4.5, z, E, kind="wall", fx="exit"))
    L.append(P("SafetyGear", "ExitSign", "ExitSign", 1.586, 6.45, 49.86, S, kind="high", fx="exit"))
    L.append(P("SafetyGear", "FirstAidStation", "FirstAidStation", 11.8, 1.2, WALL_S, N, kind="wall"))
    L.append(P("SafetyGear", "SpillKit", "SpillKit", -7.3, 0, 9.5, N))
    # ---- signs (editable text) + days-without-incident board
    L.append(P("Signs", "DaysWithoutIncident", "DaysWithoutIncidentBoard", 9.0, 1.4, WALL_S, N, kind="days", text="0"))
    L.append(P("Signs", "Sign_Warehouse", "WallSign", 0.0, 5.05, WALL_S, N, kind="sign_wall", text="WAREHOUSE"))
    L.append(P("Signs", "Sign_Container", "WallSign", WALL_W, 4.6, 27.0, E, kind="sign_wall", text="CARGO CONTAINER"))
    L.append(P("Signs", "Sign_Lab", "WallSign", -13.45, 3.12, 10.77, N, kind="sign_wall", text="FOOD SAFETY LAB"))
    L.append(P("Signs", "Sign_Staging", "HangingSign", 7.2, 4.4, 39.2, W, kind="sign_hang", text="STAGING AREA"))
    L.append(P("Signs", "Sign_Racking", "HangingSign", 13.3, 4.4, 9.5, W, kind="sign_hang", text="PALLET RACKING"))
    L.append(P("Signs", "Sign_Inspection", "HangingSign", -6.8, 4.4, 45.2, N, kind="sign_hang", text="INSPECTION"))
    L.append(P("Signs", "Sign_Quarantine", "WallSign", -11.95, 0.95, 45.5, E, kind="sign_wall", text="DAMAGED / WRONG ITEMS"))
    return L


# ------------------------------------------------------------------ checks

def rot_xz(lx, lz, rot):
    th = math.radians(rot)
    return lx * math.cos(th) + lz * math.sin(th), -lx * math.sin(th) + lz * math.cos(th)


def footprint(m, e):
    """File-coordinate XZ box of a placed model."""
    pts = []
    for lx, lz in [(m.lo[0], m.lo[2]), (m.hi[0], m.lo[2]), (m.hi[0], m.hi[2]), (m.lo[0], m.hi[2])]:
        ux, uz = rot_xz(lx, lz, e["rot"])
        pts.append((e["X"] - ux, e["Z"] + uz))     # unity local x = -file X
    return (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))


HALL = (-16.85, 3.46, 16.86, 50.88)
KEEP = [  # walkways and openings that floor props must leave clear (file coords)
    (-1.0, 3.46, 1.0, 50.88, "spine robot lane"),
    (-16.85, 12.45, -11.0, 17.55, "corridor door (south)"),
    (-16.85, 36.45, -11.0, 41.55, "corridor door (north)"),
    (16.0, 22.5, 16.86, 31.5, "hangar opening"),
    (-6.0, 3.46, 6.0, 6.3, "warehouse doorway"),
    (-5.1, 47.5, 5.1, 50.88, "front entrance"),
    (-11.7, 26.2, -0.92, 27.8, "container spur walkway"),
    (0.92, 26.2, 16.8, 27.8, "hangar walkway"),
    (-12.1, 25.5, -10.0, 28.5, "container door"),
    (CONT["x0"] - 0.3, CONT["z0"] - 0.3, CONT["x1"] + 0.3, CONT["z1"] + 0.3, "cargo container"),
]


def y_range(m, e):
    return e["Y"] + m.lo[1], e["Y"] + m.hi[1]


def check(L, models):
    probs = []
    floor = [e for e in L if e["kind"] in ("floor", "door_slide") and e["Y"] < 0.5]
    for e in L:
        if e["kind"] in ("baked",):
            continue
        m = models[e["model"]]
        x0, z0, x1, z1 = footprint(m, e)
        if e["kind"] not in ("door_rollup",) and (x0 < HALL[0] - 0.4 or x1 > HALL[2] + 0.4 or z0 < HALL[1] - 0.4 or z1 > HALL[3] + 0.4):
            probs.append("%s outside the hall: %.2f %.2f %.2f %.2f" % (e["name"], x0, z0, x1, z1))
    for e in floor:
        m = models[e["model"]]
        a = footprint(m, e)
        for kx0, kz0, kx1, kz1, label in KEEP:
            if a[0] < kx1 - 0.02 and a[2] > kx0 + 0.02 and a[1] < kz1 - 0.02 and a[3] > kz0 + 0.02:
                probs.append("%s blocks %s" % (e["name"], label))
    for i, e in enumerate(floor):
        a = footprint(models[e["model"]], e)
        for f in floor[i + 1:]:
            b = footprint(models[f["model"]], f)
            if a[0] < b[2] - 0.02 and a[2] > b[0] + 0.02 and a[1] < b[3] - 0.02 and a[3] > b[1] + 0.02:
                probs.append("overlap: %s / %s" % (e["name"], f["name"]))
    return probs


# ------------------------------------------------------------------ C# layout

def cs_v(x, y, z):
    return "new Vector3(%.3ff, %.3ff, %.3ff)" % (x, y, z)


def cs_s(s):
    return '"' + s.replace('"', '\\"') + '"'


def write_layout_cs(L):
    out = ["// Generated by tools/build_open_area.py. Edit the Python script and run it again.",
           "// Positions are in the facility's Unity-local frame (LLASO_Facility.obj x negated, metres).",
           "// rotY: Unity yaw of the prop's front (+Z) in that frame.",
           "using UnityEngine;", "", "namespace LLASO.OpenArea", "{",
           "    public static class OpenAreaLayout", "    {",
           "        public struct Placement",
           "        {",
           "            public string group, name, model, kind, text, fx, extra;",
           "            public Vector3 position;",
           "            public float rotY, a, b;",
           "        }", "",
           "        public static readonly string[] Groups = { " + ", ".join(cs_s(g) for g in GROUPS) + " };", "",
           "        // Planned centre of container bay A (where the existing container sits), facility-local.",
           "        public static readonly Vector3 BayACentre = %s;" % cs_v(13.5, 0, 27.0), "",
           "        public static readonly Placement[] Placements = new Placement[]", "        {"]
    for e in L:
        out.append("            new Placement { group = %s, name = %s, model = %s, kind = %s, text = %s, fx = %s, extra = %s, "
                   "position = %s, rotY = %.1ff, a = %.3ff, b = %.3ff }," % (
                       cs_s(e["group"]), cs_s(e["name"]), cs_s(e["model"]), cs_s(e["kind"]), cs_s(e["text"]), cs_s(e["fx"]),
                       cs_s(e["extra"]), cs_v(-e["X"], e["Y"], e["Z"]), e["rot"], e["a"], e["b"]))
    out += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "OpenAreaLayout.cs"), "w") as fh:
        fh.write("\n".join(out))


# ------------------------------------------------------------------ preview (Unity top view of GameTest)
# GameTest has the facility at yaw 90, so in the Scene view's top view file +Z points right and file +X points up.

GROUP_COL = {"RobotWalkways": "#f5c518", "WarehouseDoors": "#1b51df", "CargoContainer": "#8d3adb", "ContainerStaging": "#b07de8", "StagingArea": "#b07de8",
             "Racking": "#1b51df", "Mezzanine": "#2bb9de", "Catwalks": "#f5c518", "Conveyors": "#ff8c1a", "FoodLab": "#7fd4ff",
             "Quarantine": "#e63c46", "Inspection": "#2bb9de", "Workshop": "#ff8c1a", "Ventilation": "#9aa3b8",
             "FireSafety": "#e63c46", "SafetyGear": "#0ad600", "Signs": "#ffffff"}


def preview(L, models):
    fig, ax = plt.subplots(figsize=(17, 13), facecolor="#0a0d20")
    ax.set_facecolor("#141a33")
    def R(x0, z0, x1, z1, **kw):
        ax.add_patch(Rectangle((z0, x0), z1 - z0, x1 - x0, **kw))
    R(HALL[0], HALL[1], HALL[2], HALL[3], fill=True, fc="#20264a", ec="#8d3adb", lw=3)
    R(-6, -0.25, 6, 3.46, fc="#20264a", ec="#8d3adb", lw=1.5)
    R(-0.6, 0.1, 0.6, 56.8, fc="#10204f", ec="none")
    R(-15.3, 20.3, -11.7, 33.7, fc="#10204f", ec="none")
    R(-11.7, 26.4, -0.7, 27.6, fc="#10204f", ec="none")
    R(-16.05, 19.65, -10.95, 34.35, fill=False, ec="#8d3adb", lw=3)
    for x0, z0, x1, z1 in WALKWAY_BEDS:
        R(x0, z0, x1, z1, fc="#10204f", ec="none")
    for x0, z0, x1, z1 in WALKWAY_STRIPES:
        R(x0, z0, x1, z1, fc="#f5c518", ec="none")
    for x0, z0, x1, z1, _ in RED_ZONES:
        R(x0, z0, x1, z1, fill=False, ec="#ff3040", lw=1.2)
    order = {"high": 2, "wall": 1}
    for e in sorted(L, key=lambda e: order.get(e["kind"], 0)):
        if e["kind"] == "baked":
            continue
        m = models[e["model"]]
        x0, z0, x1, z1 = footprint(m, e)
        high = e["kind"] == "high" or e["Y"] > 3
        col = GROUP_COL[e["group"]]
        R(x0, z0, x1, z1, fill=not high, fc=col, alpha=0.35 if high else 0.75, ec=col, lw=0.8,
          ls="--" if high else "-")
    # the existing container
    R(CONT["x0"], CONT["z0"], CONT["x1"], CONT["z1"], fill=True, fc="#e8e8f0", ec="white", lw=2, alpha=0.9)
    ax.text(27.1, -13.5, "CONTAINER", color="#0a0d20", ha="center", va="center", fontsize=9, fontweight="bold")
    labels = [(-1.5, -2.5, "WAREHOUSE\n(2 roll-up doors)"), (19.2, 27.0, "ROBOT HANGAR"), (-18.5, 15.0, "corridor door"),
              (-18.5, 39.0, "corridor door"), (0, 53.0, "FRONT\nENTRANCE"), (-13.5, 7.2, "glass\nfood lab"),
              (-14.25, 47.4, "quarantine\ncage"), (15.0, 9.5, "pallet\nracking"), (14.6, 27.0, "mezzanine\n(above hangar door)"),
              (6.3, 39.2, "staging\narea"), (12.0, 46.8, "chute"), (5.0, 46.0, "conveyor A"),
              (-9.6, 8.0, "conv. B"), (7.0, 13.6, "module\nstand"), (-6.8, 47.3, "inspection S/M/L"), (9.0, 2.6, "days board"),
              (-16.9, 5.5, "catwalk loop at 7 m (dashed)"), (-9.0, 31.0, "CARGO CONTAINER\n(gantry, banners, barrier)")]
    for x, z, t in labels:
        if t:
            ax.text(z, x, t, color="white", ha="center", va="center", fontsize=8.5, fontweight="bold")
    ax.set_xlim(-3.5, 58)
    ax.set_ylim(-20, 21)
    ax.set_aspect("equal")
    ax.tick_params(colors="#8a90b0")
    ax.set_title("LLASO open area - Unity top view of GameTest (solid = floor, dashed = overhead)", color="white", fontsize=13)
    plt.tight_layout()
    plt.savefig(PREVIEW_PATH, dpi=85, facecolor=fig.get_facecolor())
    plt.close(fig)


def main():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
    make_textures()
    make_textures_round2()
    models = build_models()
    write_mtl()
    L = layout()
    probs = check(L, models)
    write_layout_cs(L)
    preview(L, models)
    print("%d models, %d placements, %d textures" % (len(models), len(L), len(MATERIALS)))
    for p in probs:
        print("CHECK:", p)
    if not probs:
        print("checks passed")


if __name__ == "__main__":
    main()
