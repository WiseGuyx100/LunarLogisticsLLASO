#!/usr/bin/env python3
"""Build the NASA meeting room asset pack in the Pixel Packers style.

Writes, relative to this file's folder:
  ../Assets/NASAMeetingRoom/Textures/*.png    pixel textures in the brand palette
  ../Assets/NASAMeetingRoom/Models/*.obj      props (see AXES below)
  ../Assets/NASAMeetingRoom/Models/NASAMeetingRoom.mtl
  ../Assets/NASAMeetingRoom/Scripts/NasaMeetingRoomLayout.cs   placement table for the editor builder
  ../layout_preview.png                       top-down check of the layout

AXES
  Everything here is designed in Unity space (left-handed, Y up). Unity's OBJ importer
  negates X, which is why the earlier pack showed mirrored text. The writer pre-negates X
  (and fixes the winding), so after import each mesh is exactly what is designed here.
  Props face +Z (the readable side of every sign faces +Z).

ROOM FRAME (metres)
  Origin = floor corner where the DOOR wall meets the SOUTH wall.
  +X runs from the door wall to the window wall, +Z runs south to north, Y up.
  The Unity builder finds LLASO_L2_ConferenceRoom in the scene and maps this frame onto it,
  for the normal facility OBJ and for the MIRRORED one, without mirroring any mesh.
"""
import math
import os
import random

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import Rectangle  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

# ---- room measurements: LLASO_Facility.obj (v7), object LLASO_L2_ConferenceRoom ----
# OBJ file coordinates. Interior faces: door wall x=-24.85, window wall x=-36.05,
# south wall z=20.20, north wall z=26.25, floor y=4.35, ceiling y=9.00.
ROOM_W = 11.20   # door wall -> window wall
ROOM_D = 6.05    # south wall -> north wall
ROOM_H = 4.65
WALL_T = 0.20    # door wall thickness (x -24.85 .. -24.65)
DOOR_Z = 3.00    # door opening centre (OBJ z 22.30 .. 24.10)
DOOR_W = 1.80
DOOR_H = 2.60    # header underside at y 6.95
# Window wall features to keep clear (room frame z / height above floor)
WINDOW_Z = (1.20, 4.80)   # glass OBJ z 21.40 .. 25.00
WINDOW_Y = (0.60, 3.90)
ACCENT_Z = (0.60, 2.80)   # purple facility panel on the window wall
ACCENT_Y = (1.05, 3.95)
HERE = os.path.dirname(os.path.abspath(__file__))
ASSET_ROOT = os.path.normpath(os.path.join(HERE, "..", "Assets", "NASAMeetingRoom"))
TEX_DIR = os.path.join(ASSET_ROOT, "Textures")
MODEL_DIR = os.path.join(ASSET_ROOT, "Models")
SCRIPT_DIR = os.path.join(ASSET_ROOT, "Scripts")
PREVIEW_PATH = os.path.normpath(os.path.join(HERE, "..", "layout_preview.png"))

# ---- Pixel Packers palette (from the brand kit) ----
PURPLE = (0x8D, 0x3A, 0xDB)
BLUE = (0x1B, 0x51, 0xDF)
CYAN = (0x2B, 0xB9, 0xDE)
GREEN = (0x0A, 0xD6, 0x00)
BLACK = (0, 0, 0)
WHITE = (240, 243, 255)
NAVY = (10, 13, 32)
STEEL = (42, 48, 76)

FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf"

# material name -> texture file (without .png)
MATERIALS = {
    "m_metal": "tex_metal",
    "m_fabric": "tex_fabric",
    "m_table": "tex_table",
    "m_light": "tex_light",
    "m_leaf": "tex_leaf",
    "m_door": "tex_door",
    "m_whiteboard": "tex_whiteboard",
    "m_rug": "tex_rug",
    "m_patch": "tex_patch",
    "m_banner": "tex_banner",
    "m_screen": "tex_screen_main",
    "m_status": "tex_screen_status",
}


def font(size):
    try:
        return ImageFont.truetype(FONT_BOLD, size)
    except OSError:
        return ImageFont.load_default()


def shadow_text(draw, xy, text, fnt, fill):
    x, y = xy
    draw.text((x + 1, y + 1), text, font=fnt, fill=BLACK)
    draw.text((x, y), text, font=fnt, fill=fill)


def sprinkle_stars(draw, w, h, count, rnd):
    for _ in range(count):
        draw.point((rnd.randrange(w), rnd.randrange(h)),
                   fill=rnd.choice([WHITE, CYAN, PURPLE, (120, 130, 200)]))


def save_texture(img, name, size=None):
    if size is not None:
        img = img.resize(size, Image.NEAREST)
    img.save(os.path.join(TEX_DIR, name + ".png"))


# ---------------------------------------------------------------- textures

def make_screen(name, title, subtitle, mode, rnd):
    img = Image.new("RGB", (256, 144), (6, 8, 20))
    d = ImageDraw.Draw(img)
    sprinkle_stars(d, 256, 144, 70, rnd)
    shadow_text(d, (8, 6), title, font(12), CYAN)
    shadow_text(d, (8, 22), subtitle, font(8), WHITE)
    if mode == "bars":
        for i in range(10):
            h = rnd.randint(14, 62)
            x = 14 + i * 23
            d.rectangle([x, 136 - h, x + 13, 136], fill=rnd.choice([GREEN, BLUE, PURPLE]))
        d.line([(8, 136), (248, 136)], fill=WHITE)
    else:
        for y in (48, 68, 88, 108, 128):
            d.line([(8, y), (248, y)], fill=(30, 36, 70))
        pts, val = [], 90
        for x in range(8, 249, 6):
            val = max(50, min(128, val + rnd.randint(-9, 9)))
            pts.append((x, val))
        d.line(pts, fill=GREEN, width=2)
    save_texture(img, name, size=(512, 288))


def make_textures():
    rnd = random.Random(7)

    img = Image.new("RGB", (64, 64), STEEL)
    d = ImageDraw.Draw(img)
    for x in range(0, 64, 16):
        d.line([(x, 0), (x, 63)], fill=(58, 66, 100))
    d.line([(0, 0), (63, 0)], fill=(90, 140, 190))
    d.line([(0, 63), (63, 63)], fill=(24, 28, 50))
    save_texture(img, "tex_metal")

    img = Image.new("RGB", (64, 64), (20, 62, 170))
    d = ImageDraw.Draw(img)
    for y in range(64):
        for x in range(64):
            if rnd.random() < 0.18:
                d.point((x, y), fill=(34, 84, 205))
    for k in range(0, 64, 8):
        d.line([(k, 0), (k, 63)], fill=(30, 80, 200))
        d.line([(0, k), (63, k)], fill=(30, 80, 200))
    save_texture(img, "tex_fabric")

    img = Image.new("RGB", (64, 64), (30, 34, 66))
    d = ImageDraw.Draw(img)
    for y in range(8, 64, 8):
        d.line([(3, y), (60, y)], fill=(36, 40, 76))
    d.rectangle([0, 0, 63, 63], outline=BLUE, width=2)
    save_texture(img, "tex_table")

    img = Image.new("RGB", (64, 64), CYAN)
    d = ImageDraw.Draw(img)
    d.rectangle([12, 12, 51, 51], fill=WHITE)
    d.rectangle([0, 0, 63, 63], outline=BLUE, width=3)
    save_texture(img, "tex_light")

    img = Image.new("RGB", (32, 32), GREEN)
    d = ImageDraw.Draw(img)
    for _ in range(14):
        x, y = rnd.randrange(28), rnd.randrange(28)
        d.rectangle([x, y, x + 3, y + 3], fill=(6, 150, 0))
    save_texture(img, "tex_leaf")

    img = Image.new("RGB", (128, 256), STEEL)
    d = ImageDraw.Draw(img)
    d.rectangle([10, 10, 117, 245], outline=(58, 66, 100), width=4)
    d.line([(12, 128), (115, 128)], fill=(24, 28, 50), width=2)
    d.rectangle([110, 120, 116, 150], fill=GREEN)
    save_texture(img, "tex_door")

    img = Image.new("RGB", (256, 160), (232, 236, 246))
    d = ImageDraw.Draw(img)
    for k in range(0, 256, 16):
        d.line([(k, 0), (k, 159)], fill=(210, 218, 236))
    for k in range(0, 160, 16):
        d.line([(0, k), (255, k)], fill=(210, 218, 236))
    for _ in range(6):
        x, y = rnd.randrange(40, 200), rnd.randrange(30, 120)
        pts = [(x + rnd.randrange(-30, 30), y + rnd.randrange(-20, 20)) for _ in range(4)]
        d.line(pts, fill=rnd.choice([PURPLE, BLUE, GREEN]), width=2)
    save_texture(img, "tex_whiteboard")

    img = Image.new("RGB", (256, 192), NAVY)
    d = ImageDraw.Draw(img)
    for gy in range(0, 192, 16):
        for gx in range(0, 256, 16):
            if ((gx + gy) // 16) % 2 == 0:
                d.rectangle([gx, gy, gx + 15, gy + 15], fill=(16, 22, 52))
    d.rectangle([0, 0, 255, 191], outline=PURPLE, width=12)
    d.rectangle([18, 18, 237, 173], outline=BLUE, width=3)
    save_texture(img, "tex_rug")

    img = Image.new("RGB", (128, 128), NAVY)
    d = ImageDraw.Draw(img)
    sprinkle_stars(d, 128, 128, 60, rnd)
    d.ellipse([8, 8, 120, 120], outline=PURPLE, width=6)
    d.ellipse([20, 20, 108, 108], outline=BLUE, width=4)
    d.ellipse([46, 46, 82, 82], fill=CYAN)
    d.arc([32, 56, 96, 72], 200, 340, fill=GREEN, width=3)
    save_texture(img, "tex_patch")

    img = Image.new("RGB", (256, 160))
    d = ImageDraw.Draw(img)
    for y in range(160):
        t = y / 159
        d.line([(0, y), (255, y)],
               fill=tuple(round(PURPLE[i] + (BLUE[i] - PURPLE[i]) * t) for i in range(3)))
    sprinkle_stars(d, 256, 160, 110, rnd)
    d.ellipse([168, 26, 220, 78], fill=CYAN)
    d.arc([150, 40, 240, 66], 190, 350, fill=GREEN, width=2)
    shadow_text(d, (12, 12), "PIXEL PACKERS", font(11), GREEN)
    shadow_text(d, (12, 104), "LLASO PROJECT 1", font(10), WHITE)
    shadow_text(d, (12, 122), "LUNAR LOGISTICS", font(13), WHITE)
    save_texture(img, "tex_banner")

    make_screen("tex_screen_main", "LLASO PROJECT 1", "MEETING ROOM", "bars", rnd)
    make_screen("tex_screen_status", "MISSION STATUS", "SYSTEMS NOMINAL", "line", rnd)


def write_mtl():
    lines = []
    for mat, tex in MATERIALS.items():
        lines += ["newmtl " + mat, "Ka 1 1 1", "Kd 1 1 1", "Ks 0 0 0",
                  "map_Kd ../Textures/%s.png" % tex, ""]
    with open(os.path.join(MODEL_DIR, "NASAMeetingRoom.mtl"), "w") as fh:
        fh.write("\n".join(lines))


# ------------------------------------------------------------------ meshes

def planar_uv(p, n, tile):
    if abs(n[0]) > 0.5:
        return (p[2] / tile, p[1] / tile)
    if abs(n[1]) > 0.5:
        return (p[0] / tile, p[2] / tile)
    return (p[0] / tile, p[1] / tile)


class Model:
    """Quads grouped by material, designed in Unity space."""

    def __init__(self, name):
        self.name = name
        self.groups = {}
        self.lo = [math.inf] * 3
        self.hi = [-math.inf] * 3

    def quad(self, mat, pts, normal, uvs=None):
        if uvs is None:
            uvs = [(0, 0), (1, 0), (1, 1), (0, 1)]
        a, b, c = pts[0], pts[1], pts[2]
        ab = [b[i] - a[i] for i in range(3)]
        ac = [c[i] - a[i] for i in range(3)]
        cr = [ab[1] * ac[2] - ab[2] * ac[1],
              ab[2] * ac[0] - ab[0] * ac[2],
              ab[0] * ac[1] - ab[1] * ac[0]]
        if sum(cr[i] * normal[i] for i in range(3)) < 0:
            pts, uvs = list(pts)[::-1], list(uvs)[::-1]
        for p in pts:
            for i in range(3):
                self.lo[i] = min(self.lo[i], p[i])
                self.hi[i] = max(self.hi[i], p[i])
        self.groups.setdefault(mat, []).append((list(pts), list(uvs), normal))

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
            uvs = [(0, 0), (1, 0), (1, 1), (0, 1)] if stretch else [planar_uv(p, n, tile) for p in pts]
            self.quad(faces.get(face, mat), pts, n, uvs)

    def front_panel(self, mat, w, h, z):
        """Flat picture facing +Z. Unity space: a viewer in front (looking -Z) has -X on the right,
        so u runs from +X (left edge) to -X (right edge) and the image reads normally."""
        pts = [(w / 2, -h / 2, z), (-w / 2, -h / 2, z), (-w / 2, h / 2, z), (w / 2, h / 2, z)]
        self.quad(mat, pts, (0, 0, 1), [(0, 0), (1, 0), (1, 1), (0, 1)])

    def cylinder(self, cx, cz, r, y0, y1, mat, n=14):
        ring = [(cx + r * math.cos(2 * math.pi * i / n), cz + r * math.sin(2 * math.pi * i / n))
                for i in range(n)]
        for i in range(n):
            a, b = ring[i], ring[(i + 1) % n]
            nx, nz = (a[0] + b[0]) / 2 - cx, (a[1] + b[1]) / 2 - cz
            ln = math.hypot(nx, nz)
            self.quad(mat, [(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0], y1, b[1]), (a[0], y1, a[1])],
                      (nx / ln, 0, nz / ln),
                      [(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])
        top = [(x, y1, z) for x, z in ring]
        bot = [(x, y0, z) for x, z in ring]
        for i in range(1, n - 1):  # caps as fans, no degenerate triangles
            self.groups.setdefault(mat, []).append(("tri", [top[0], top[i], top[i + 1]], (0, 1, 0)))
            self.groups.setdefault(mat, []).append(("tri", [bot[0], bot[i], bot[i + 1]], (0, -1, 0)))

    def write(self, path):
        """Write as OBJ so Unity's import (which negates X) lands on the designed geometry:
        X is negated here and the winding reversed to stay outward-facing."""
        V, VT, VN, F = [], [], [], []

        def tri_ok(p, n):
            # orient p so it is counter-clockwise around n (right-hand rule) in design space
            ab = [p[1][i] - p[0][i] for i in range(3)]
            ac = [p[2][i] - p[0][i] for i in range(3)]
            cr = [ab[1] * ac[2] - ab[2] * ac[1], ab[2] * ac[0] - ab[0] * ac[2], ab[0] * ac[1] - ab[1] * ac[0]]
            return sum(cr[i] * n[i] for i in range(3)) >= 0

        for mat, items in self.groups.items():
            F.append("usemtl " + mat)
            for item in items:
                if item[0] == "tri":
                    _, pts, n = item
                    if not tri_ok(pts, n):
                        pts = pts[::-1]
                    uvs = [(0.5, 0.5)] * 3
                else:
                    pts, uvs, n = item
                VN.append("vn %.4f %.4f %.4f" % (-n[0], n[1], n[2]))
                nidx = len(VN)
                idx = []
                for p, uv in zip(pts, uvs):
                    V.append("v %.4f %.4f %.4f" % (-p[0], p[1], p[2]))
                    VT.append("vt %.4f %.4f" % tuple(uv))
                    idx.append(len(V))
                tris = [idx] if len(idx) == 3 else [[idx[0], idx[1], idx[2]], [idx[0], idx[2], idx[3]]]
                for t in tris:
                    a, b, c = t[::-1]  # mirrored X flips handedness; reverse to stay CCW in OBJ terms
                    F.append("f %d/%d/%d %d/%d/%d %d/%d/%d" % (a, a, nidx, b, b, nidx, c, c, nidx))
        header = ["# NASA meeting room asset: " + self.name,
                  "# Written with X negated: Unity's OBJ import negates X back, so the mesh",
                  "# arrives as designed (front = +Z, signs read correctly).",
                  "mtllib NASAMeetingRoom.mtl", "o " + self.name]
        with open(path, "w") as fh:
            fh.write("\n".join(header + V + VT + VN + F) + "\n")


TABLE_W, TABLE_D, TABLE_H = 3.6, 1.3, 0.76


def table_model():
    m = Model("Table")
    W, D, H = TABLE_W, TABLE_D, TABLE_H
    m.box(-W / 2, H - 0.04, -D / 2, W / 2, H, D / 2, "m_table")
    m.box(-W / 2 + 0.3, H, -0.03, W / 2 - 0.3, H + 0.006, 0.03, "m_light", stretch=True)  # LED strip
    for sx in (-1, 1):  # two pedestal bases instead of four corner legs, so chairs fit
        x = sx * (W / 2 - 0.6)
        m.box(x - 0.08, 0.02, -0.35, x + 0.08, H - 0.04, 0.35, "m_metal")
        m.box(x - 0.3, 0, -0.45, x + 0.3, 0.02, 0.45, "m_metal")
    return m


def chair_model():
    # front (the side you sit facing) = +Z, backrest at -Z
    m = Model("Chair")
    m.box(-0.25, 0.44, -0.25, 0.25, 0.50, 0.25, "m_fabric")
    m.box(-0.22, 0.50, -0.27, 0.22, 0.95, -0.23, "m_fabric")
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * 0.2, sz * 0.2
            m.box(x - 0.02, 0, z - 0.02, x + 0.02, 0.44, z + 0.02, "m_metal")
    return m


def panel_model(name, w, h, screen_mat, depth, frame=0.05):
    # wall-mounted: back of frame at z = 0 (touches the wall), picture faces +Z at z = depth
    m = Model(name)
    m.box(-w / 2 - frame, -h / 2 - frame, 0, w / 2 + frame, h / 2 + frame, depth, "m_metal")
    m.front_panel(screen_mat, w, h, depth + 0.004)
    return m


def cabinet_model(name, w, d, h, handles):
    # back at z = 0 against the wall, doors face +Z
    m = Model(name)
    m.box(-w / 2, 0, 0, w / 2, h, d, "m_metal")
    for hx in handles:
        m.box(hx - 0.02, h * 0.45, d, hx + 0.02, h * 0.45 + 0.18, d + 0.025, "m_light")
    m.box(-w / 2, h - 0.02, d - 0.004, w / 2, h, d + 0.002, "m_light")  # top accent strip
    return m


def plant_model():
    m = Model("Plant")
    m.cylinder(0, 0, 0.22, 0, 0.45, "m_metal")
    for x, y, z, s in [(0, 0.62, 0, 0.36), (-0.12, 0.9, 0.08, 0.22), (0.14, 0.86, -0.1, 0.24),
                       (0.02, 1.1, -0.02, 0.18)]:
        m.box(x - s / 2, y - s / 2, z - s / 2, x + s / 2, y + s / 2, z + s / 2, "m_leaf")
    return m


def ceiling_light_model():
    # origin on the ceiling, hangs down 5 cm
    m = Model("CeilingLight")
    m.box(-0.6, -0.05, -0.3, 0.6, 0, 0.3, "m_metal", faces={"-y": "m_light"}, stretch=True)
    return m


def rug_model():
    m = Model("Rug")
    m.box(-2.6, 0, -1.7, 2.6, 0.012, 1.7, "m_rug", stretch=True)
    return m


DOOR_GAP = 0.03      # clearance at each jamb and at the top
DOOR_T = 0.05        # leaf thickness
LEAF_W = DOOR_W - 2 * DOOR_GAP
LEAF_H = DOOR_H - DOOR_GAP


def door_leaf_model():
    # origin = hinge edge at floor level; leaf runs along +X, thickness centred on z = 0
    m = Model("DoorLeaf")
    m.box(0, 0, -DOOR_T / 2, LEAF_W, LEAF_H, DOOR_T / 2, "m_door", stretch=True)
    for s in (1, -1):  # handle on both faces, at the free edge
        z0, z1 = (DOOR_T / 2, DOOR_T / 2 + 0.04) if s > 0 else (-DOOR_T / 2 - 0.04, -DOOR_T / 2)
        m.box(LEAF_W - 0.12, 0.98, z0, LEAF_W - 0.06, 1.10, z1, "m_light")
    return m


def build_models():
    models = {
        "Table": table_model(),
        "Chair": chair_model(),
        "Display": panel_model("Display", 2.4, 1.4, "m_screen", depth=0.1),
        "Whiteboard": panel_model("Whiteboard", 2.0, 1.2, "m_whiteboard", depth=0.06),
        "StatusScreen": panel_model("StatusScreen", 1.0, 0.6, "m_status", depth=0.06),
        "Banner": panel_model("Banner", 1.2, 1.5, "m_banner", depth=0.04),
        "Poster": panel_model("Poster", 0.7, 0.9, "m_patch", depth=0.04, frame=0.03),
        "Cabinet": cabinet_model("Cabinet", 1.6, 0.5, 2.0, handles=(-0.06, 0.06)),
        "Credenza": cabinet_model("Credenza", 2.4, 0.45, 0.75, handles=(-0.66, -0.54, 0.54, 0.66)),
        "Plant": plant_model(),
        "CeilingLight": ceiling_light_model(),
        "Rug": rug_model(),
        "DoorLeaf": door_leaf_model(),
    }
    for name, m in models.items():
        m.write(os.path.join(MODEL_DIR, name + ".obj"))
    return models


# ------------------------------------------------------------------ layout
# Yaw follows Unity: rotY turns the prop's front (+Z) to (sin rotY, 0, cos rotY).
FACE_NORTH, FACE_EAST, FACE_SOUTH, FACE_WEST = 0, 90, 180, 270   # +Z, +X, -Z, -X in the room frame
# Room frame walls: DOOR wall x=0 (props there face +X), WINDOW wall x=ROOM_W,
# SOUTH wall z=0 (props face +Z), NORTH wall z=ROOM_D (props face -Z).


def layout():
    """(name, model, x, y, z, rotY). Room-frame metres. Wall props have their back on the wall."""
    cx, cz = ROOM_W / 2, ROOM_D / 2
    out = [("Rug", "Rug", cx, 0, cz, 0),
           ("ConferenceTable", "Table", cx, 0, cz, 0)]
    side_z = TABLE_D / 2 + 0.42
    for i, x in enumerate([cx - 1.35, cx - 0.45, cx + 0.45, cx + 1.35]):
        out.append(("Chair_North%d" % (i + 1), "Chair", x, 0, cz + side_z, FACE_SOUTH))
        out.append(("Chair_South%d" % (i + 1), "Chair", x, 0, cz - side_z, FACE_NORTH))
    end_x = TABLE_W / 2 + 0.45
    out.append(("Chair_DoorEnd", "Chair", cx - end_x, 0, cz, FACE_EAST))
    out.append(("Chair_WindowEnd", "Chair", cx + end_x, 0, cz, FACE_WEST))
    # north wall: credenza with the main display above it, posters either side
    out.append(("Credenza", "Credenza", cx, 0, ROOM_D, FACE_SOUTH))
    out.append(("Display", "Display", cx, 1.95, ROOM_D, FACE_SOUTH))
    out.append(("Poster_DoorSide", "Poster", cx - 3.0, 1.75, ROOM_D, FACE_SOUTH))
    out.append(("Poster_WindowSide", "Poster", cx + 3.0, 1.75, ROOM_D, FACE_SOUTH))
    # south wall: whiteboard opposite the display, tall cabinet toward the windows
    out.append(("Whiteboard", "Whiteboard", cx, 1.6, 0, FACE_NORTH))
    out.append(("Cabinet", "Cabinet", 9.0, 0, 0, FACE_NORTH))
    # door wall: banner south of the door, status screen north of it
    out.append(("Banner", "Banner", 0, 1.75, 1.0, FACE_EAST))
    out.append(("StatusScreen", "StatusScreen", 0, 1.6, 5.0, FACE_EAST))
    # window wall stays clear (glass + facility accent panel); plants in its corners
    out.append(("Plant_North", "Plant", ROOM_W - 0.45, 0, ROOM_D - 0.45, 0))
    out.append(("Plant_South", "Plant", ROOM_W - 0.45, 0, 0.35, 0))
    out.append(("Plant_Door", "Plant", 0.45, 0, ROOM_D - 0.45, 0))
    for i, (x, z) in enumerate([(cx - 3.0, cz - 1.5), (cx + 3.0, cz - 1.5),
                                (cx - 3.0, cz + 1.5), (cx + 3.0, cz + 1.5),
                                (cx, cz - 1.5), (cx, cz + 1.5)]):
        out.append(("CeilingLight%d" % (i + 1), "CeilingLight", x, ROOM_H, z, 0))
    return out


def door_spec():
    """Opening on the door wall (x = 0), centred in the wall's thickness."""
    return dict(center=(-WALL_T / 2, 0.0, DOOR_Z), inward=(1.0, 0.0, 0.0), width=DOOR_W,
                height=DOOR_H, gap=DOOR_GAP)


def rot_xz(lx, lz, rot):
    th = math.radians(rot)
    return lx * math.cos(th) + lz * math.sin(th), -lx * math.sin(th) + lz * math.cos(th)


def footprint(model, x, z, rot):
    pts = []
    for lx, lz in [(model.lo[0], model.lo[2]), (model.hi[0], model.lo[2]),
                   (model.hi[0], model.hi[2]), (model.lo[0], model.hi[2])]:
        dx, dz = rot_xz(lx, lz, rot)
        pts.append((x + dx, z + dz))
    xs, zs = [p[0] for p in pts], [p[1] for p in pts]
    return min(xs), min(zs), max(xs), max(zs)


def write_layout_cs(entries):
    d = door_spec()
    lines = [
        "// Generated by tools/build_assets.py. Edit the Python script and run it again.",
        "// Room frame (metres): origin = floor corner of the DOOR wall and the SOUTH wall,",
        "// +X = door wall -> window wall, +Z = south -> north. rotY: Unity yaw of the prop's front (+Z).",
        "using UnityEngine;",
        "",
        "public static class NasaMeetingRoomLayout",
        "{",
        "    public struct Placement",
        "    {",
        "        public string name;",
        "        public string model;",
        "        public Vector3 position;",
        "        public float rotY;",
        "    }",
        "",
        "    // LLASO_Facility.obj (file coordinates) of the room-frame origin, before Unity's X flip.",
        "    public static readonly Vector3 FacilityObjOrigin = new Vector3(-24.85f, 4.35f, 20.20f);",
        "    // -1: room-frame +X runs toward OBJ -X (door wall -24.85 -> window wall -36.05).",
        "    public const float ObjXDirection = -1f;",
        "    public static readonly Vector3 RoomSize = new Vector3(%.2ff, %.2ff, %.2ff);" % (ROOM_W, ROOM_H, ROOM_D),
        "",
        "    public static readonly Vector3 DoorCenter = new Vector3(%.3ff, %.3ff, %.3ff);" % d["center"],
        "    public static readonly Vector3 DoorInward = new Vector3(%.1ff, %.1ff, %.1ff);" % d["inward"],
        "    public const float DoorWidth = %.3ff;" % d["width"],
        "    public const float DoorHeight = %.3ff;" % d["height"],
        "    public const float DoorGap = %.3ff;" % d["gap"],
        "",
        "    public static readonly Placement[] Placements = new Placement[]",
        "    {",
    ]
    for name, model, x, y, z, rot in entries:
        lines.append('        new Placement { name = "%s", model = "%s", position = new Vector3(%.3ff, %.3ff, %.3ff), rotY = %.1ff },'
                     % (name, model, x, y, z, rot))
    lines += ["    };", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "NasaMeetingRoomLayout.cs"), "w") as fh:
        fh.write("\n".join(lines))


# ------------------------------------------------------------------ checks

def read_obj_as_unity(path):
    """Simulate Unity's OBJ import: negate X. Returns {mat: [(pts, uvs)]} triangles."""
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
            # Unity also reverses the winding when it converts handedness
            tris.setdefault(mat, []).append(([V[int(i[0]) - 1] for i in ids][::-1], [VT[int(i[1]) - 1] for i in ids][::-1]))
    return tris


def check_picture_reads(name, mat):
    """In Unity space, a viewer standing in front of the picture looks along -front.
    Unity's right vector for view direction f is cross(up, f). Text reads correctly if u
    increases to the viewer's right and v increases upward."""
    tris = read_obj_as_unity(os.path.join(MODEL_DIR, name + ".obj"))[mat]
    pts, uvs = tris[0]
    # solve gradient of u and v over the triangle (in the panel plane x/y)
    (x0, y0, _), (x1, y1, _), (x2, y2, _) = pts
    (u0, v0), (u1, v1), (u2, v2) = uvs
    det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
    du_dx = ((u1 - u0) * (y2 - y0) - (u2 - u0) * (y1 - y0)) / det
    dv_dy = ((v2 - v0) * (x1 - x0) - (v1 - v0) * (x2 - x0)) / det
    view = (0, 0, -1)                      # standing at +Z, looking back at the panel
    right = (view[2], 0, -view[0])         # Vector3.Cross(up, view) = (view.z, 0, -view.x)
    # also confirm the Unity-front of the triangle faces +Z (clockwise seen from +Z in Unity)
    a, b, c = pts
    cr_z = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    faces_front = cr_z > 0   # Unity front face: (b-a)x(c-a) points at the viewer (+Z)
    return (du_dx * right[0] > 0) and dv_dy > 0, faces_front


def check_and_preview(entries, models):
    boxes = [(name, model, footprint(models[model], x, z, rot), y, rot) for name, model, x, y, z, rot in entries]
    problems = []
    floor_skip = {"Rug", "CeilingLight"}
    wall_mounted = {"Display", "Whiteboard", "StatusScreen", "Banner", "Poster"}
    solid = [b for b in boxes if b[1] not in floor_skip and b[1] not in wall_mounted]
    for i in range(len(solid)):
        for j in range(i + 1, len(solid)):
            a, b = solid[i][2], solid[j][2]
            if a[0] < b[2] - 0.01 and b[0] < a[2] - 0.01 and a[1] < b[3] - 0.01 and b[1] < a[3] - 0.01:
                problems.append("overlap: %s / %s" % (solid[i][0], solid[j][0]))
    for name, model, (x0, z0, x1, z1), y, rot in boxes:
        if x0 < -0.005 or z0 < -0.005 or x1 > ROOM_W + 0.005 or z1 > ROOM_D + 0.005:
            problems.append("outside room: " + name)
    # wall-mounted items vs door opening, window and accent panel
    for name, model, (x0, z0, x1, z1), y, rot in boxes:
        if model not in wall_mounted:
            continue
        m = models[model]
        y0, y1 = y + m.lo[1], y + m.hi[1]
        if x0 < 0.2 and z1 > DOOR_Z - DOOR_W / 2 - 0.1 and z0 < DOOR_Z + DOOR_W / 2 + 0.1:
            problems.append("blocks door: " + name)
        if x1 > ROOM_W - 0.2 and z1 > min(WINDOW_Z[0], ACCENT_Z[0]) and z0 < WINDOW_Z[1]:
            problems.append("on window wall: " + name)
        if y1 > ROOM_H - 0.05 or y0 < 0.3:
            problems.append("bad height: " + name)
    # door swing: quarter circle from the hinge (north jamb) into the room must be clear
    hz = DOOR_Z + DOOR_W / 2 - DOOR_GAP
    for name, model, (x0, z0, x1, z1), y, rot in boxes:
        if model in floor_skip or model in wall_mounted:
            continue
        nx, nz = min(max(-WALL_T / 2, x0), x1), min(max(hz - LEAF_W, z0), z1)
        if math.hypot(nx + WALL_T / 2, nz - hz) < LEAF_W + 0.1 and nz <= hz + 0.05:
            problems.append("in door swing: " + name)
    # chairs must face the table
    for name, model, x, y, z, rot in entries:
        if model == "Chair":
            fx, fz = math.sin(math.radians(rot)), math.cos(math.radians(rot))
            if fx * (ROOM_W / 2 - x) + fz * (ROOM_D / 2 - z) <= 0:
                problems.append("chair faces away from table: " + name)
    # pictures read the right way round after Unity import
    text_report = {}
    for model, mat in [("Display", "m_screen"), ("Whiteboard", "m_whiteboard"), ("StatusScreen", "m_status"),
                       ("Banner", "m_banner"), ("Poster", "m_patch")]:
        reads, front = check_picture_reads(model, mat)
        text_report[model] = (reads, front)
        if not reads:
            problems.append("mirrored picture: " + model)
        if not front:
            problems.append("picture faces the wall: " + model)

    colors = {"Table": PURPLE, "Chair": BLUE, "Display": CYAN, "Whiteboard": CYAN, "StatusScreen": CYAN,
              "Banner": CYAN, "Poster": CYAN, "Cabinet": GREEN, "Credenza": GREEN, "Plant": GREEN,
              "CeilingLight": WHITE, "Rug": NAVY}
    fig, ax = plt.subplots(figsize=(ROOM_W * 1.1, ROOM_D * 1.35), dpi=110)
    ax.set_facecolor("#05071a")
    ax.add_patch(Rectangle((0, 0), ROOM_W, ROOM_D, fill=False, ec="#8d3adb", lw=3))
    ax.add_patch(Rectangle((-WALL_T, DOOR_Z - DOOR_W / 2), WALL_T, DOOR_W, color="#0ad600"))
    ax.add_patch(Rectangle((ROOM_W, WINDOW_Z[0]), 0.12, WINDOW_Z[1] - WINDOW_Z[0], color="#2bb9de"))
    ax.add_patch(Rectangle((ROOM_W - 0.04, ACCENT_Z[0]), 0.04, ACCENT_Z[1] - ACCENT_Z[0], color="#8d3adb"))
    from matplotlib.patches import Arc
    ax.add_patch(Arc((-WALL_T / 2, hz), 2 * LEAF_W, 2 * LEAF_W, theta1=270, theta2=360, color="#0ad600", ls="--"))
    ax.plot([-WALL_T / 2, -WALL_T / 2 + LEAF_W], [hz, hz], color="#0ad600", lw=2)
    for name, model, (x0, z0, x1, z1), y, rot in boxes:
        if model == "CeilingLight":
            ax.add_patch(Rectangle((x0, z0), x1 - x0, z1 - z0, fill=False, ec="#ffffff", lw=0.6, ls="--"))
            continue
        c = "#%02x%02x%02x" % colors.get(model, WHITE)
        ax.add_patch(Rectangle((x0, z0), x1 - x0, z1 - z0, fc=c, ec="#ffffff", lw=0.4, alpha=0.85))
        if model == "Chair":  # arrow = way the sitter faces
            fx, fz = math.sin(math.radians(rot)), math.cos(math.radians(rot))
            ax.arrow((x0 + x1) / 2, (z0 + z1) / 2, fx * 0.2, fz * 0.2, color="white", width=0.01, head_width=0.08)
        if model in ("Display", "Whiteboard", "StatusScreen", "Banner", "Poster"):  # arrow = picture faces
            fx, fz = math.sin(math.radians(rot)), math.cos(math.radians(rot))
            ax.arrow((x0 + x1) / 2, (z0 + z1) / 2, fx * 0.35, fz * 0.35, color="#0ad600", width=0.015, head_width=0.1)
        if model not in ("Chair", "Rug"):
            ax.text((x0 + x1) / 2, (z0 + z1) / 2 + (0.0 if model in ("Table",) else 0.0), name.replace("_", "\n"),
                    color="white", fontsize=6, ha="center", va="center")
    kw = dict(color="white", fontsize=8, ha="center", va="center")
    ax.text(-0.55, ROOM_D / 2, "DOOR WALL\n(green = opening,\nswings in)", rotation=90, **kw)
    ax.text(ROOM_W + 0.5, ROOM_D / 2, "WINDOW WALL (blue = glass, purple = accent panel)", rotation=270, **kw)
    ax.text(ROOM_W / 2, ROOM_D + 0.3, "NORTH WALL", **kw)
    ax.text(ROOM_W / 2, -0.3, "SOUTH WALL (shared with Break Room)", **kw)
    ax.set_xlim(-1.0, ROOM_W + 1.0)
    ax.set_ylim(-1.3, ROOM_D + 0.7)
    ax.set_aspect("equal")
    ax.text(ROOM_W / 2, -0.95,
            "Unity, normal LLASO_Facility.obj: door wall at x=24.85, window wall at x=36.05, south z=20.20, floor y=4.35",
            color="#9aa", fontsize=7, ha="center")
    ax.set_title("NASA meeting room, top view (L2 ConferenceRoom %.2f x %.2f x %.2f m)" % (ROOM_W, ROOM_D, ROOM_H),
                 color="white", fontsize=10)
    ax.tick_params(colors="white", labelsize=7)
    fig.patch.set_facecolor("#05071a")
    fig.savefig(PREVIEW_PATH, facecolor=fig.get_facecolor(), bbox_inches="tight")
    return problems, text_report


def main():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
    make_textures()
    write_mtl()
    models = build_models()
    entries = layout()
    write_layout_cs(entries)
    problems, text_report = check_and_preview(entries, models)
    print("models:", len(models), "| placements:", len(entries) + 1, "(incl. door)")
    for k, (reads, front) in text_report.items():
        print("  %-12s reads correctly: %s | faces into room: %s" % (k, reads, front))
    print("problems:", problems or "none")


if __name__ == "__main__":
    main()
