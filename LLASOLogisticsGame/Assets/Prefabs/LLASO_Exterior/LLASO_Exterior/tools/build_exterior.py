#!/usr/bin/env python3
"""LLASO exterior: asset generator (Pixel Packers style).

Seals the two open sides of the LLASO site with two new areas:
  * DISPATCH BAY (the "finish" room) on the big opening in the north wall of the main hall
    (LLASO_MainFacility_v7, object LLASO_Facility). Payload transporter, shipment sign-off kiosk,
    live status board, control booth, mural. Closed launch-site door at the far end.
  * TRUCK YARD outside the four dock bays of the team's warehouse (LLASO_Warehouse_v2). Concrete truck
    court around the existing apron, perimeter fence with barbed wire, locked cantilever gate, boom
    barriers, gatehouse, trailer drop stalls, light poles, break patio by the side exit door.

Writes into the LLASO_Exterior folder (this file lives in LLASO_Exterior/tools):
  Textures/*.png, Models/*.obj + Exterior.mtl, Scripts/ExteriorLayout.cs, layout_preview.png
Run: python3 tools/build_exterior.py   (needs Pillow and matplotlib)

AXES: models are designed in Unity space (left-handed, Y up), front = +Z. Unity's OBJ importer
negates X, so the writer pre-negates X; meshes arrive exactly as designed.

LAYOUT: placements are written in OBJ file coordinates (metres) of their host model and converted to
that host's Unity-local frame (x -> -x):
  site "dispatch": LLASO_Facility.obj   (north opening x -4.86..4.86 on the wall z 50.85..51.15)
  site "yard":     LLASO_Warehouse.obj  (dock wall outer face z -30.25, apron x -15..15, z -30.25..-54.25)
Yaw: 0 = front faces file +Z, 180 = faces file -Z, 270 = faces file +X, 90 = faces file -X.
"""
import json
import math
import os
import sys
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
MTL_NAME = "Exterior.mtl"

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
    save(Image.new("RGB", (size, size), col), name, scale=1)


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


def make_textures():
    rnd = random.Random(7)
    for n, c in [("white", WHITE), ("black", (14, 14, 20)), ("purple", PURPLE), ("blue", BLUE), ("green", GREEN),
                 ("red", RED), ("navy", NAVY), ("steel_dark", (28, 32, 52)), ("chrome", (205, 212, 230)),
                 ("rubber", (24, 24, 28)), ("glass", (150, 215, 240)), ("glow_white", (255, 255, 240)),
                 ("glow_amber", (255, 176, 20)), ("glow_green", (60, 255, 90)), ("glow_red", (255, 50, 50)),
                 ("orange", ORANGE), ("galv", (168, 174, 186)), ("cyan", CYAN), ("lightgrey", (205, 210, 222)),
                 ("paint_white", (236, 238, 244)), ("paint_yellow", (250, 205, 30)), ("paint_green", (30, 200, 70)),
                 ("glow_cyan", (120, 230, 255)), ("barb", (70, 72, 80))]:
        solid(n, c)
    # steel panel
    img = Image.new("RGB", (32, 32), STEEL)
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 8):
        d.line([(x, 0), (x, 31)], fill=(58, 66, 100))
    d.line([(0, 0), (31, 0)], fill=(90, 140, 190))
    save(img, "metal")
    img = Image.new("RGB", (16, 16), YELLOW)
    noise(img, rnd, [(225, 180, 20)], 10)
    save(img, "yellow")
    save(hatch(32, 32, YELLOW, (20, 20, 24), 8), "hazard")
    save(hatch(32, 32, RED, WHITE, 8), "hazard_red")
    # concrete: 4 m tile with saw-cut joints on two edges
    img = Image.new("RGB", (64, 64), (150, 152, 158))
    noise(img, rnd, [(138, 140, 146), (162, 164, 170), (144, 146, 152)], 700)
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (63, 0)], fill=(104, 106, 112))
    d.line([(0, 0), (0, 63)], fill=(104, 106, 112))
    save(img, "concrete", 2)
    # polished interior concrete (dispatch bay)
    img = Image.new("RGB", (64, 64), (196, 200, 210))
    noise(img, rnd, [(188, 192, 202), (204, 208, 218)], 500)
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (63, 0)], fill=(168, 172, 184))
    d.line([(0, 0), (0, 63)], fill=(168, 172, 184))
    save(img, "floor_bay", 2)
    # asphalt
    img = Image.new("RGB", (32, 32), (52, 54, 60))
    noise(img, rnd, [(44, 46, 52), (64, 66, 72), (58, 60, 66)], 400)
    save(img, "asphalt", 2)
    # curb: concrete with yellow nose
    img = Image.new("RGB", (16, 16), (170, 172, 178))
    noise(img, rnd, [(155, 157, 163)], 30)
    save(img, "curb", 2)
    # exterior cladding: light ribbed metal panel
    img = Image.new("RGB", (32, 32), (196, 200, 212))
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 4):
        d.line([(x, 0), (x, 31)], fill=(170, 174, 188))
    save(img, "cladding")
    # interior wall panel
    img = Image.new("RGB", (32, 32), (214, 218, 232))
    ImageDraw.Draw(img).rectangle([0, 0, 31, 31], outline=(176, 182, 202))
    save(img, "wallpanel")
    # chain link with alpha (cutout): diamond mesh
    img = Image.new("RGBA", (32, 32), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    col = (176, 182, 194, 255)
    for k in range(-32, 64, 8):
        d.line([(k, 0), (k + 32, 32)], fill=col)
        d.line([(k + 32, 0), (k, 32)], fill=col)
    img.resize((64, 64), Image.NEAREST).save(os.path.join(TEX_DIR, "tex_chainlink.png"))
    MATERIALS["m_chainlink"] = "tex_chainlink"
    # vertical lift door slats (dispatch launch door)
    img = Image.new("RGB", (32, 32), (36, 70, 190))
    d = ImageDraw.Draw(img)
    for y in range(0, 32, 4):
        d.line([(0, y), (31, y)], fill=(20, 46, 150))
        d.line([(0, y + 1), (31, y + 1)], fill=(80, 130, 245))
    save(img, "slats")
    # transporter deck plate
    img = Image.new("RGB", (16, 16), (70, 76, 104))
    d = ImageDraw.Draw(img)
    for y in range(0, 16, 4):
        for x in range((y // 4) % 2 * 2, 16, 4):
            d.line([(x, y), (x + 1, y + 1)], fill=(130, 138, 170))
    save(img, "deck", 2)
    # wood
    img = Image.new("RGB", (16, 16), WOOD)
    d = ImageDraw.Draw(img)
    for y in (3, 8, 12):
        d.line([(0, y), (15, y)], fill=(140, 96, 50))
    save(img, "wood", 2)
    # trailer side: white box with purple / green stripe and LLASO logo, ribs
    img = Image.new("RGB", (256, 64), (232, 235, 244))
    d = ImageDraw.Draw(img)
    for x in range(0, 256, 16):
        d.line([(x, 0), (x, 63)], fill=(210, 214, 226))
    d.rectangle([0, 46, 255, 52], fill=PURPLE)
    d.rectangle([0, 53, 255, 55], fill=GREEN)
    ctext(d, (40, 8, 216, 44), "LLASO", 30, PURPLE, shadow=False)
    ctext(d, (40, 33, 216, 46), "LUNAR LOGISTICS", 9, NAVY, shadow=False)
    save(img, "trailer_side", 4)
    img = Image.new("RGB", (64, 64), (226, 229, 238))
    d = ImageDraw.Draw(img)
    d.line([(32, 0), (32, 63)], fill=(120, 124, 140), width=2)
    for x in (12, 20, 44, 52):
        d.line([(x, 2), (x, 61)], fill=(150, 154, 170))
    d.rectangle([2, 50, 61, 58], fill=hatch(1, 1, RED, WHITE).getpixel((0, 0)))
    for k in range(2, 62, 6):
        d.rectangle([k, 50, k + 2, 58], fill=WHITE)
    save(img, "trailer_rear", 4)
    # boom arm stripes
    save(hatch(32, 8, RED, WHITE, 6), "boom", 2)
    # dumpster
    img = Image.new("RGB", (32, 32), (30, 120, 70))
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 6):
        d.line([(x, 0), (x, 31)], fill=(20, 96, 54))
    save(img, "dumpster")
    img = Image.new("RGB", (32, 32), (40, 70, 170))
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 6):
        d.line([(x, 0), (x, 31)], fill=(30, 54, 140))
    save(img, "dumpster_blue")
    # pallet / box
    img = Image.new("RGB", (32, 32), (196, 150, 96))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 14, 31, 17], fill=(170, 126, 80))
    save(img, "box")
    make_signs()
    make_pictures()


def make_signs():
    sign_tex("sign_speed", "SPEED\nLIMIT\n5", WHITE, BLACK, 64, 80, border=BLACK)
    sign_tex("sign_checkin", "ALL TRUCKS\nCHECK IN AT\nGATEHOUSE", NAVY, WHITE, 128, 80, border=PURPLE)
    sign_tex("sign_restricted", "RESTRICTED AREA\nAUTHORIZED\nPERSONNEL ONLY", RED, WHITE, 128, 72, border=WHITE)
    sign_tex("sign_backin", "TRUCKS\nBACK IN\nTO DOCK", NAVY, YELLOW, 96, 80, border=YELLOW)
    sign_tex("sign_break", "BREAK\nAREA", (20, 120, 60), WHITE, 96, 56, border=WHITE)
    sign_tex("sign_nopeds", "NO PEDESTRIANS\nIN TRUCK COURT", YELLOW, BLACK, 128, 56, border=BLACK)
    sign_tex("sign_exit_gate", "EXIT\nDRIVE SLOW", (20, 120, 60), WHITE, 96, 56, border=WHITE)
    sign_tex("sign_gate", "LLASO RECEIVING", PURPLE, WHITE, 192, 40, border=WHITE,
             sub=None)
    sign_tex("sign_security", "SECURITY", NAVY, WHITE, 128, 28)
    sign_tex("sign_stop", "STOP", RED, WHITE, 64, 64, border=WHITE)
    sign_tex("sign_dispatch", "DISPATCH", PURPLE, WHITE, 192, 40, border=GREEN)
    sign_tex("sign_auth", "AUTHORIZED\nPERSONNEL ONLY", NAVY, WHITE, 128, 56, border=PURPLE)
    sign_tex("sign_inspect", "FINAL INSPECTION\n& SEAL", NAVY, WHITE, 128, 48, border=GREEN)
    sign_tex("sign_launch", "TO LAUNCH SITE", NAVY, AMBER, 192, 32, border=AMBER)
    sign_tex("sign_control", "DISPATCH CONTROL", NAVY, WHITE, 160, 28, border=PURPLE)
    sign_tex("sign_hardhat", "HARD HAT\nAREA", YELLOW, BLACK, 80, 56, border=BLACK)
    sign_tex("sign_exit", "EXIT", (20, 150, 60), WHITE, 64, 24)
    MATERIALS["m_sign_exit"] = "tex_sign_exit"


def pixel_circle(d, cx, cy, r, fill):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=fill)


def make_pictures():
    rnd = random.Random(3)
    # ---- mural: NEXT STOP: THE MOON (Earth, rocket trail, Moon), 96 x 40 px, shown 12 x 5 m
    W, H = 192, 80
    img = Image.new("RGB", (W, H), (8, 10, 30))
    d = ImageDraw.Draw(img)
    for _ in range(140):
        x, y = rnd.randrange(W), rnd.randrange(H)
        d.point((x, y), fill=rnd.choice([(255, 255, 255), (180, 190, 255), (140, 120, 220)]))
    # Earth (left, big)
    pixel_circle(d, 30, 58, 30, (30, 80, 210))
    for cx, cy, r in [(20, 48, 8), (36, 62, 10), (14, 70, 6), (44, 44, 5), (28, 36, 4)]:
        pixel_circle(d, cx, cy, r, (30, 170, 60))
    d.arc([0, 28, 60, 88], 200, 300, fill=(200, 230, 255), width=2)
    # Moon (right)
    pixel_circle(d, 164, 22, 15, (200, 202, 214))
    for cx, cy, r in [(158, 18, 3), (170, 28, 4), (166, 14, 2), (156, 28, 2)]:
        pixel_circle(d, cx, cy, r, (160, 162, 176))
    # dotted trajectory
    pts = [(60 + t * 1.0, 50 - 28 * math.sin(math.pi * t / 120)) for t in range(0, 92, 4)]
    for x, y in pts:
        d.rectangle([x, y, x + 1, y + 1], fill=(141, 58, 219))
    # rocket
    rx, ry = 152, 36
    d.polygon([(rx - 8, ry + 6), (rx + 4, ry - 4), (rx + 8, ry), (rx - 4, ry + 10)], fill=(235, 238, 248))
    d.polygon([(rx + 4, ry - 4), (rx + 10, ry - 8), (rx + 8, ry)], fill=(141, 58, 219))
    d.polygon([(rx - 8, ry + 6), (rx - 13, ry + 13), (rx - 4, ry + 10)], fill=(255, 150, 30))
    ctext(d, (64, 54, 190, 78), "NEXT STOP: THE MOON", 13, WHITE, shadow=True)
    save(img, "mural", 4)
    # ---- final checklist board
    W, H = 128, 96
    img = Image.new("RGB", (W, H), NAVY)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, W - 1, 15], fill=PURPLE)
    ctext(d, (0, 0, W, 16), "BEFORE YOU SHIP", 11, WHITE, shadow=False)
    items = ["PACK ALL CARGO", "BALANCE THE LOAD", "INSPECT & SEAL", "SIGN OFF AT KIOSK"]
    for i, t in enumerate(items):
        y = 22 + i * 18
        d.rectangle([6, y, 17, y + 11], outline=GREEN, width=2)
        d.text((24, y - 1), "%d %s" % (i + 1, t), font=font(10), fill=WHITE)
    save(img, "checklist", 4)
    # ---- mission patches (3 roundels)
    W, H = 192, 64
    img = Image.new("RGB", (W, H), (214, 218, 232))
    d = ImageDraw.Draw(img)
    specs = [(32, "LLASO", PURPLE, GREEN), (96, "EARTH\nPHASE", BLUE, WHITE), (160, "PIXEL\nPACKERS", (20, 20, 30), PURPLE)]
    for cx, txt, bg, ring in specs:
        pixel_circle(d, cx, 32, 29, ring)
        pixel_circle(d, cx, 32, 25, bg)
        ctext(d, (cx - 22, 12, cx + 22, 52), txt, 12, WHITE, shadow=False)
    save(img, "patches", 4)
    # ---- kiosk / status / booth screen frames (frame only; live text drawn in Unity)
    for name, title in [("scr_kiosk", "SHIPMENT SIGN-OFF"), ("scr_status", "DISPATCH STATUS"), ("scr_booth", "TRANSPORTER"),
                        ("scr_guard", "GATE CAM")]:
        img = Image.new("RGB", (128, 72), (6, 10, 28))
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, 127, 11], fill=PURPLE)
        ctext(d, (0, 0, 128, 12), title, 9, WHITE, shadow=False)
        d.rectangle([0, 0, 127, 71], outline=(60, 90, 200))
        if name == "scr_booth":
            d.rectangle([20, 34, 108, 46], outline=GREEN)
            for x in range(26, 104, 10):
                pixel_circle(d, x, 50, 3, (120, 120, 140))
        if name == "scr_guard":
            for i, (x0, y0) in enumerate([(4, 16), (66, 16), (4, 44), (66, 44)]):
                d.rectangle([x0, y0, x0 + 57, y0 + 24], fill=(30, 36, 48), outline=(90, 100, 120))
                d.rectangle([x0 + 8, y0 + 14, x0 + 50, y0 + 18], fill=(90, 92, 98))
                d.text((x0 + 2, y0 + 1), "CAM%d" % (i + 1), font=font(7), fill=GREEN)
        save(img, name, 4)
    # ---- floor stencil "DISPATCH" (white on transparent-looking floor colour)
    img = Image.new("RGB", (192, 40), (196, 200, 210))
    d = ImageDraw.Draw(img)
    ctext(d, (0, 0, 192, 40), "DISPATCH", 34, PURPLE, shadow=False)
    save(img, "floor_dispatch", 4)
    img = Image.new("RGB", (96, 40), (150, 152, 158))
    d = ImageDraw.Draw(img)
    ctext(d, (0, 0, 96, 40), "STOP", 34, WHITE, shadow=False)
    save(img, "floor_stop", 4)
    img = Image.new("RGB", (128, 32), (150, 152, 158))
    d = ImageDraw.Draw(img)
    ctext(d, (0, 0, 128, 32), "WALKWAY", 26, (30, 200, 70), shadow=False)
    save(img, "floor_walkway", 4)
    # numbers for trailer stalls / docks
    for n in range(1, 5):
        img = Image.new("RGB", (32, 32), NAVY)
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, 31, 31], outline=YELLOW, width=2)
        ctext(d, (0, 0, 32, 32), str(n), 24, YELLOW, shadow=False)
        save(img, "dock%d" % n, 4)
    # gate sign plate with bolts
    img = Image.new("RGB", (16, 16), (205, 212, 230))
    save(img, "plate", 1)
    # hidden mini plush: blonde side-ponytail girl with a flip phone and a grumpy little pout
    solid("neru_hair", (247, 214, 74))
    solid("neru_hair_dark", (206, 164, 40))
    solid("neru_skin", (255, 226, 206))
    solid("neru_outfit", (72, 74, 88))
    solid("neru_trim", (250, 205, 30))
    solid("neru_dark", (32, 32, 44))
    solid("neru_phone", (238, 196, 34))
    solid("neru_screen", (120, 230, 255))
    HAIR, SKIN, IRIS, IRIS_LO, LID = (247, 214, 74), (255, 226, 206), (176, 110, 20), (236, 170, 40), (40, 34, 40)
    img = Image.new("RGB", (24, 24), SKIN)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 23, 6], fill=HAIR)                              # fringe line (mostly under the bangs)
    d.line([(6, 8), (10, 9)], fill=LID)                                # cross little brows
    d.line([(13, 9), (17, 8)], fill=LID)
    for x0 in (7, 13):                                                 # half-lidded "hmph" eyes
        d.rectangle([x0, 11, x0 + 3, 11], fill=LID)
        d.rectangle([x0, 12, x0 + 3, 14], fill=IRIS)
        d.rectangle([x0, 14, x0 + 3, 14], fill=IRIS_LO)
        d.point((x0 + 2, 12), fill=WHITE)
    for x0 in (3, 17):                                                 # big blush
        d.rectangle([x0, 16, x0 + 3, 17], fill=(255, 140, 160))
        d.point((x0 + 1, 16), fill=(255, 196, 206))
    d.rectangle([10, 18, 13, 18], fill=(120, 30, 50))                  # small pout
    d.point((10, 17), fill=(120, 30, 50))
    d.point((13, 17), fill=(120, 30, 50))
    save(img, "neru_face", 8)

# ------------------------------------------------------------------ mesh model (same as the other LLASO packs)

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
        header = ["# LLASO exterior asset: " + self.name,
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


def post_sign(name, mat, w, h, post_h=2.0, two_posts=False):
    """Sign on galvanised post(s). Origin at ground; face toward +Z."""
    m = Model(name)
    xs = (-w / 2 + 0.12, w / 2 - 0.12) if two_posts else (0.0,)
    for x in xs:
        m.cylinder(x, -0.04, 0.04, 0, post_h + h, "m_galv", n=8)
    m.box(-w / 2, post_h, 0.0, w / 2, post_h + h, 0.03, "m_plate")
    m.picture(mat, w - 0.04, h - 0.04, 0, post_h + h / 2, 0.033)
    return m


def beacon(name="WarningBeacon"):
    m = Model(name)
    m.box(-0.1, 0, -0.1, 0.1, 0.06, 0.1, "m_steel_dark")
    m.cylinder(0, 0, 0.08, 0.06, 0.26, "m_glow_amber", n=10, cap="m_glow_amber")
    return m


def extinguisher():
    m = Model("FireExtinguisher")
    m.box(-0.2, 1.4, 0, 0.2, 1.75, 0.02, "m_red")
    m.cylinder(0, 0.14, 0.09, 0.35, 0.95, "m_red", n=12)
    m.box(-0.03, 0.95, 0.1, 0.03, 1.05, 0.18, "m_black")
    m.box(-0.12, 0.3, 0.0, 0.12, 0.34, 0.05, "m_steel_dark")
    return m


def wall_vent():
    m = Model("WallVent")
    m.box(-0.45, 0, 0, 0.45, 0.45, 0.06, "m_galv")
    for k in range(5):
        m.box(-0.4, 0.05 + k * 0.08, 0.06, 0.4, 0.09 + k * 0.08, 0.08, "m_steel_dark")
    return m


def bollard():
    m = Model("SafetyBollard")
    m.cylinder(0, 0, 0.11, 0.0, 1.1, "m_yellow", n=12, cap="m_yellow")
    m.cylinder(0, 0, 0.115, 0.75, 0.85, "m_black", n=12)
    return m


def high_bay():
    m = Model("HighBayLight")
    m.cylinder(0, 0, 0.012, 0.35, 1.2, "m_steel_dark", n=6)
    m.cylinder(0, 0, 0.32, 0.0, 0.35, "m_galv", n=16, r_top=0.12)
    m.cylinder(0, 0, 0.30, -0.01, 0.0, "m_glow_white", n=16, cap="m_glow_white")
    return m


# ------------------------------------------------------------------ DISPATCH BAY (facility coords)

D = dict(x_in=13.85, x_out=14.15, z0=51.15, z_in=71.0, z_out=71.3, h=10.0, ceil=9.7, floor_z=51.3)
APRON = (-9.0, 51.3, 9.0, 57.3)          # the facility's own front apron slab (top y 0): our floor goes around it
DOOR = dict(w=12.0, h=7.0)               # closed launch-site door on the north wall
TRANS = dict(cx=0.0, z0=55.8, z1=69.8, w=3.2, deck=1.25)


def dispatch_shell():
    m = Model("DispatchShell")
    xi, xo, z0, zi, zo, H, C = D["x_in"], D["x_out"], D["z0"], D["z_in"], D["z_out"], D["h"], D["ceil"]
    # floor (top y 0) around the facility's apron
    fz = D["floor_z"]
    for X0, Z0, X1, Z1 in [(-xo, fz, APRON[0], APRON[3]), (APRON[2], fz, xo, APRON[3]), (-xo, APRON[3], xo, zo)]:
        fbox(m, X0, -0.6, Z0, X1, 0.0, Z1, "m_floor_bay", tile=4.0)
    # side walls (west X<0, east X>0): interior panel faces, exterior cladding
    for s in (-1, 1):
        a, b = (s * xi, s * xo) if s > 0 else (s * xo, s * xi)
        inner = "-x" if s < 0 else "+x"     # Unity-space face pointing into the room
        outer = "+x" if s < 0 else "-x"
        fbox(m, a, 0, z0, b, H, zo, "m_wallpanel", faces={outer: "m_cladding", "+y": "m_purple"}, tile=2.0)
    fbox(m, -xo, 0, zi, xo, H, zo, "m_wallpanel", faces={"+z": "m_cladding", "+y": "m_purple"}, tile=2.0)
    # roof slab + parapet cap
    fbox(m, -xo, C, z0 + 0.005, xo, H, zo, "m_steel_dark", faces={"+y": "m_metal"}, tile=2.0)
    # interior bands: navy base 0..1.2, purple stripe, green pin-stripe (west, east, north inner faces)
    for y0, y1, mat in [(0.0, 1.2, "m_navy"), (1.2, 1.32, "m_purple"), (1.32, 1.36, "m_green")]:
        fbox(m, -xi, y0, z0 + 0.0, -xi + 0.004, y1, zi, mat)
        fbox(m, xi - 0.004, y0, z0, xi, y1, zi, mat)
        fbox(m, -xi, y0, zi - 0.004, xi, y1, zi, mat)
    # exterior bands: navy plinth, purple fascia
    for y0, y1, mat in [(0.0, 0.8, "m_navy"), (9.3, 10.0, "m_purple")]:
        fbox(m, -xo - 0.004, y0, z0, -xo, y1, zo + 0.004, mat)
        fbox(m, xo, y0, z0, xo + 0.004, y1, zo + 0.004, mat)
        fbox(m, -xo, y0, zo, xo, y1, zo + 0.004, mat)
    # roof trusses: purple bottom chord + top chord + vertical posts
    for z in (55.0, 59.0, 63.0, 67.0):
        fbox(m, -xi, 8.85, z - 0.08, xi, 9.0, z + 0.08, "m_purple")
        fbox(m, -xi, 9.55, z - 0.08, xi, 9.7, z + 0.08, "m_purple")
        x = -xi + 0.6
        while x < xi - 0.5:
            fbox(m, x - 0.04, 9.0, z - 0.04, x + 0.04, 9.55, z + 0.04, "m_purple")
            x += 1.8
    # purlins
    for X in (-9.0, -3.0, 3.0, 9.0):
        fbox(m, X - 0.06, 9.55, z0 + 0.3, X + 0.06, 9.7, zi, "m_steel_dark")
    return m


def launch_door():
    """Closed vertical-lift door, mounted proud of the north wall. Origin: floor centre at the wall face, front = +Z."""
    w, h = DOOR["w"], DOOR["h"]
    m = Model("LaunchDoor")
    m.box(-w / 2, 0.0, 0.02, w / 2, h, 0.12, "m_slats", tile=1.0)
    for k in range(1, 4):
        m.box(-w / 2, h * k / 4 - 0.04, 0.12, w / 2, h * k / 4 + 0.04, 0.15, "m_steel_dark")
    m.box(-w / 2, 0.0, 0.12, w / 2, 0.25, 0.16, "m_rubber")
    for s in (-1, 1):
        x0, x1 = (w / 2, w / 2 + 0.3) if s > 0 else (-w / 2 - 0.3, -w / 2)
        m.box(x0, 0, 0, x1, h + 0.3, 0.25, "m_steel_dark")
        m.box(x0, 0, 0.25, x1, 1.2, 0.27, "m_hazard", tile=0.5)
    m.box(-w / 2 - 0.4, h, 0, w / 2 + 0.4, h + 0.8, 0.7, "m_metal")
    m.box(-w / 2 - 0.4, h + 0.05, 0.7, w / 2 + 0.4, h + 0.15, 0.71, "m_purple")
    # window strip in the door
    for k in range(6):
        x = -w / 2 + 1.0 + k * 2.0
        m.box(x, 4.3, 0.12, x + 1.0, 4.7, 0.13, "m_glass")
    return m


def transporter():
    """Multi-axle payload transporter waiting for the container. Origin: floor centre, front (+Z) = toward the launch door."""
    L, W, D_ = TRANS["z1"] - TRANS["z0"], TRANS["w"], TRANS["deck"]
    m = Model("PayloadTransporter")
    hl = L / 2
    m.box(-W / 2, D_ - 0.35, -hl, W / 2, D_, hl, "m_purple")
    m.box(-W / 2 + 0.02, D_, -hl + 0.02, W / 2 - 0.02, D_ + 0.02, hl - 0.02, "m_deck")
    m.box(-W / 2, D_ - 0.35, -hl - 0.01, W / 2, D_ - 0.05, -hl, "m_hazard", tile=0.5)
    m.box(-W / 2, D_ - 0.35, hl, W / 2, D_ - 0.05, hl + 0.01, "m_hazard", tile=0.5)
    m.box(-0.5, 0.45, -hl + 0.3, 0.5, D_ - 0.35, hl - 0.3, "m_steel_dark")
    # 7 axle lines, 4 wheels each
    for i in range(7):
        z = -hl + 1.2 + i * (L - 2.4) / 6
        m.box(-1.4, 0.45, z - 0.12, 1.4, 0.62, z + 0.12, "m_steel_dark")
        for x in (-1.25, -0.72, 0.72, 1.25):
            pipe(m, (x - 0.2, 0.45, z), (x + 0.2, 0.45, z), 0.45, "m_rubber", n=12, cap_mat="m_galv")
    # container corner locks / saddle guides (sized for the team's 2.56 x 12.5 m container)
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.box(sx * 1.28 - 0.12 * (sx > 0) - 0.0, D_ + 0.02, sz * 6.25 - 0.12 * (sz > 0), sx * 1.28 + 0.12 * (sx < 0), D_ + 0.3,
                  sz * 6.25 + 0.12 * (sz < 0), "m_yellow")
    # drawbar + control pod at the front
    m.box(-0.2, 0.55, hl, 0.2, 0.75, hl + 0.9, "m_steel_dark")
    m.box(-0.8, D_ + 0.02, hl - 1.0, -0.2, D_ + 0.9, hl - 0.3, "m_navy")
    m.picture("m_glow_green", 0.4, 0.25, -0.5, D_ + 0.55, hl - 0.297)
    for x in (-1.4, 1.4):
        m.cylinder(x, hl - 0.2, 0.07, D_ + 0.02, D_ + 0.2, "m_glow_amber", n=8, cap="m_glow_amber")
    return m


def kiosk():
    """Shipment sign-off kiosk. Origin: floor centre, front (+Z) = the player's side."""
    m = Model("SignOffKiosk")
    m.box(-0.45, 0, -0.35, 0.45, 0.95, 0.15, "m_purple")
    m.box(-0.47, 0, -0.37, 0.47, 0.08, 0.17, "m_steel_dark")
    m.box(-0.45, 0.6, 0.151, 0.45, 0.64, 0.155, "m_green")
    # sloped screen head
    pts = [(-0.45, 0.95, 0.15), (0.45, 0.95, 0.15), (0.45, 1.55, -0.25), (-0.45, 1.55, -0.25)]
    m.quad("m_steel_dark", pts, (0, 0.55, 0.83))
    m.box(-0.45, 0.95, -0.35, 0.45, 1.6, -0.25, "m_purple")
    for s in (-1, 1):
        x = s * 0.45
        m.tri("m_purple", [(x, 0.95, 0.15), (x, 0.95, -0.25), (x, 1.55, -0.25)], (s, 0, 0))
    # screen picture on the slope (slightly proud)
    a, b = (-0.38, 1.0, 0.12), (0.38, 1.0, 0.12)
    c, d = (0.38, 1.5, -0.21), (-0.38, 1.5, -0.21)
    off = (0, 0.0055 * 0.83, 0.0055 * 0.55)
    q = [tuple(p[i] + off[i] for i in range(3)) for p in (b, a, d, c)]
    m.quad("m_scr_kiosk", q, (0, 0.55, 0.83), [(0, 0), (1, 0), (1, 1), (0, 1)])
    # big green confirm button on the ledge
    m.box(-0.45, 0.95, 0.15, 0.45, 0.98, 0.3, "m_steel_dark")
    m.cylinder(0.3, 0.23, 0.05, 0.98, 1.02, "m_glow_green", n=10, cap="m_glow_green")
    # "SIGN OFF HERE" topper sign
    m.box(-0.45, 1.6, -0.32, 0.45, 1.9, -0.28, "m_navy")
    m.picture("m_sign_dispatch", 0.86, 0.18, 0, 1.75, -0.278)
    return m


def status_board():
    m = Model("StatusBoard")
    w, h = 6.0, 3.0
    m.box(-w / 2 - 0.1, -0.1, 0, w / 2 + 0.1, h + 0.1, 0.12, "m_steel_dark")
    m.picture("m_scr_status", w, h, 0, h / 2, 0.123)
    return m


def booth():
    """Glass dispatch-control booth, 5 x 6 m. Origin: floor centre; front (+Z) = the door side (faces file +X)."""
    m = Model("ControlBooth")
    hw, hd, H = 3.0, 2.5, 3.0         # local x half (along file Z), local z half (along file X)
    t = 0.08
    # corner posts and rails
    for x in (-hw, hw):
        for z in (-hd, hd):
            m.box(x - t, 0, z - t, x + t, H, z + t, "m_steel_dark")
    door = (0.8, 2.0)    # doorway in the front wall (local x)
    for y0, y1 in ((0, 0.9), (2.4, H)):
        segs = [(-hw, -hd - t, hw, -hd + t), (-hw - t, -hd, -hw + t, hd), (hw - t, -hd, hw + t, hd)]
        if y0 == 0:
            segs += [(-hw, hd - t, door[0], hd + t), (door[1], hd - t, hw, hd + t)]
        else:
            segs += [(-hw, hd - t, hw, hd + t)]
        for (x0, z0, x1, z1) in segs:
            m.box(x0, y0, z0, x1, y1, z1, "m_purple" if y0 == 0 else "m_navy")
    # glass
    for (x0, z0, x1, z1) in [(-hw, -hd - 0.01, hw, -hd + 0.01), (-hw - 0.01, -hd, -hw + 0.01, hd), (hw - 0.01, -hd, hw + 0.01, hd),
                             (-hw, hd - 0.01, door[0], hd + 0.01), (door[1], hd - 0.01, hw, hd + 0.01)]:
        m.box(x0, 0.9, z0, x1, 2.4, z1, "m_glass")
    # cut the doorway out of the lower rail by rebuilding it in two parts: overwrite with posts
    m.box(door[0] - 0.06, 0, hd - t, door[0], 2.4, hd + t, "m_steel_dark")
    m.box(door[1], 0, hd - t, door[1] + 0.06, 2.4, hd + t, "m_steel_dark")
    m.box(-hw - 0.15, H, -hd - 0.15, hw + 0.15, H + 0.15, hd + 0.15, "m_steel_dark", faces={"+y": "m_metal"})
    m.picture("m_sign_control", 2.4, 0.42, -0.9, 2.7, hd + t + 0.003)
    return m


def booth_rail_fix(m):
    return m


def booth_desk():
    m = Model("BoothDesk")
    m.box(-2.0, 0.72, -0.35, 2.0, 0.76, 0.35, "m_white")
    for x in (-1.9, 0, 1.9):
        m.box(x - 0.04, 0, -0.3, x + 0.04, 0.72, 0.3, "m_steel_dark")
    for x in (-1.2, 0.0, 1.2):
        m.box(x - 0.04, 0.76, -0.2, x + 0.04, 0.95, -0.12, "m_steel_dark")
        m.box(x - 0.5, 0.95, -0.22, x + 0.5, 1.5, -0.16, "m_black")
        m.picture("m_scr_booth", 0.94, 0.5, x, 1.225, -0.157)
    m.box(-0.3, 0.76, 0.0, 0.3, 0.78, 0.18, "m_black")
    return m


def chair():
    m = Model("OpsChair")
    m.cylinder(0, 0, 0.3, 0.0, 0.05, "m_black", n=5)
    m.cylinder(0, 0, 0.03, 0.05, 0.45, "m_galv", n=6)
    m.box(-0.25, 0.45, -0.25, 0.25, 0.53, 0.25, "m_purple")
    m.box(-0.23, 0.53, -0.27, 0.23, 1.05, -0.2, "m_purple")
    return m


def seal_station():
    """Final inspection & seal bench. Origin: floor at the back edge centre (against the wall), front = +Z."""
    m = Model("SealStation")
    m.box(-1.5, 0.86, 0.0, 1.5, 0.92, 0.8, "m_steel_dark", faces={"+y": "m_galv"})
    for x in (-1.45, 1.45):
        for z in (0.05, 0.75):
            m.box(x - 0.03, 0, z - 0.03, x + 0.03, 0.86, z + 0.03, "m_steel_dark")
    m.box(-1.45, 0.25, 0.05, 1.45, 0.28, 0.75, "m_steel_dark")
    m.box(-1.5, 0.92, 0.0, 1.5, 1.6, 0.04, "m_metal")
    m.picture("m_sign_inspect", 1.6, 0.6, 0, 1.28, 0.043)
    # seal tag dispenser, tag printer, clipboard, seals
    m.box(-1.2, 0.92, 0.2, -0.8, 1.18, 0.5, "m_purple")
    m.box(-1.1, 1.18, 0.25, -0.9, 1.2, 0.45, "m_yellow")
    m.box(0.3, 0.92, 0.15, 0.8, 1.12, 0.55, "m_white")
    m.box(0.35, 1.12, 0.2, 0.75, 1.13, 0.5, "m_black")
    m.box(-0.35, 0.92, 0.3, -0.05, 0.93, 0.72, "m_wood")
    m.box(-0.33, 0.93, 0.33, -0.07, 0.932, 0.68, "m_white")
    for k in range(5):
        m.cylinder(0.95 + k * 0.08, 0.6, 0.02, 0.92, 0.95, "m_red" if k % 2 else "m_glow_green", n=6)
    return m


def tie_down_rack():
    m = Model("TieDownRack")
    m.box(-2.0, 1.0, 0, 2.0, 2.4, 0.05, "m_metal")
    for k in range(8):
        x = -1.75 + k * 0.5
        m.box(x - 0.03, 2.15, 0.05, x + 0.03, 2.2, 0.2, "m_galv")
        m.box(x - 0.06, 1.25, 0.12, x + 0.06, 2.15, 0.16, "m_yellow" if k < 5 else "m_orange")
    m.picture("m_hazard", 4.0, 0.12, 0, 2.34, 0.052)
    return m


def wheel_chock(name="WheelChockPair"):
    m = Model(name)
    for x in (-0.25, 0.25):
        m.tri("m_yellow", [(x - 0.1, 0, -0.2), (x - 0.1, 0, 0.2), (x - 0.1, 0.25, -0.2)], (-1, 0, 0))
        m.tri("m_yellow", [(x + 0.1, 0, -0.2), (x + 0.1, 0, 0.2), (x + 0.1, 0.25, -0.2)], (1, 0, 0))
        m.quad("m_yellow", [(x - 0.1, 0, 0.2), (x + 0.1, 0, 0.2), (x + 0.1, 0.25, -0.2), (x - 0.1, 0.25, -0.2)], (0, 0.85, 0.53))
        m.box(x - 0.1, 0, -0.21, x + 0.1, 0.25, -0.2, "m_yellow")
    m.box(-0.15, 0.08, -0.21, 0.15, 0.1, -0.19, "m_galv")
    return m


def traffic_signal():
    m = Model("TrafficSignal")
    m.cylinder(0, 0, 0.06, 0, 2.3, "m_galv", n=8)
    m.box(-0.18, 2.3, -0.1, 0.18, 3.2, 0.12, "m_black")
    for y, mat in ((2.95, "m_red"), (2.55, "m_glow_green")):
        pts = [(0.12, y - 0.12, 0.121), (-0.12, y - 0.12, 0.121), (-0.12, y + 0.12, 0.121), (0.12, y + 0.12, 0.121)]
        m.quad(mat, pts, (0, 0, 1))
        m.box(-0.15, y + 0.12, 0.12, 0.15, y + 0.15, 0.25, "m_black")
    return m


def floor_paint_dispatch():
    """Yellow lane lines from the opening + hazard frame round the transporter (file coords, baked)."""
    m = Model("DispatchFloorPaint")
    y0, y1 = 0.001, 0.035
    for X in (-2.45, 2.25):
        fbox(m, X, y0, 51.4, X + 0.2, y1, TRANS["z0"] - 0.3, "m_paint_yellow")
    x0, x1 = -TRANS["w"] / 2 - 0.5, TRANS["w"] / 2 + 0.5
    z0, z1 = TRANS["z0"] - 0.5, TRANS["z1"] + 0.5
    for X0, Z0, X1, Z1 in [(x0, z0, -0.75, z0 + 0.25), (0.75, z0, x1, z0 + 0.25), (x0, z1 - 0.25, x1, z1),
                           (x0, z0 + 0.25, x0 + 0.25, z1 - 0.25), (x1 - 0.25, z0 + 0.25, x1, z1 - 0.25)]:
        fbox(m, X0, y0, Z0, X1, y1, Z1, "m_hazard", tile=0.5)
    # green pedestrian lane to the kiosk and booth
    fbox(m, 6.2, y0, 53.4, 10.6, y1, 53.6, "m_paint_green")
    fbox(m, 6.2, y0, 54.6, 10.6, y1, 54.8, "m_paint_green")
    return m


def floor_decal(name, mat, w, d, y=0.004):
    m = Model(name)
    m.picture_up(mat, w, d, 0, y, 0)
    return m


def hall_sign():
    """Big DISPATCH sign seen from the main hall through the glass. Front (+Z) faces the hall."""
    m = Model("HallDispatchSign")
    m.box(-4.0, 0, 0, 4.0, 1.4, 0.12, "m_navy")
    m.picture("m_sign_dispatch", 7.7, 1.2, 0, 0.7, 0.123)
    for x in (-3.0, 3.0):
        m.box(x - 0.03, 1.4, 0.03, x + 0.03, 3.35, 0.09, "m_steel_dark")
    return m


# ------------------------------------------------------------------ TRUCK YARD (warehouse coords)

Y = dict(W=-21.0, E=21.0, S=-62.0, N=-20.5, wall=13.16, dock=-30.25, gate=7.0)
APRON_WH = (-15.0, -54.25, 15.0, -30.25)
BAY_X = [-9.75, -3.25, 3.25, 9.75]
EXIT_DOOR = dict(z0=-27.32, z1=-25.88, h=2.54, x=-12.97)


def yard_ground():
    m = Model("YardConcrete")
    top = 0.02
    W, E, S, N = Y["W"] - 0.25, Y["E"] + 0.25, Y["S"] - 0.25, Y["N"] + 0.25
    pieces = [(W, Y["dock"], -13.0, N), (W, APRON_WH[1], APRON_WH[0], Y["dock"]), (W, S, E, APRON_WH[1]),
              (APRON_WH[2], APRON_WH[1], E, Y["dock"]), (13.0, Y["dock"], E, N)]
    for X0, Z0, X1, Z1 in pieces:
        fbox(m, X0, -0.4, Z0, X1, top, Z1, "m_concrete", tile=4.0)
    return m


def yard_paint():
    m = Model("YardPaint")
    y0, y1 = 0.02, 0.035
    # trailer drop stalls (west + east strips)
    for X in (-20.1, -16.1, 16.1, 20.1):
        fbox(m, X - 0.08, y0, -31.5, X + 0.08, y1, -50.5, "m_paint_yellow")
    for X0, X1 in ((-20.1, -16.1), (16.1, 20.1)):
        fbox(m, X0, y0, -50.66, X1, y1, -50.5, "m_paint_yellow")
    # lane split, stop bar, gate approach
    fbox(m, -0.08, y0, -61.8, 0.08, y1, -56.8, "m_paint_yellow")
    fbox(m, 0.6, y0, -58.15, 6.9, y1, -57.85, "m_paint_white")
    # walkway from the side exit door into the break patio
    for k in range(6):
        X = -13.4 - k * 0.6
        fbox(m, X - 0.3, y0, -27.3, X, y1, -25.9, "m_paint_green")
    # hatched no-parking box in front of the gatehouse door
    fbox(m, 10.0, y0, -55.6, 12.6, y1, -54.4, "m_hazard", tile=0.5)
    return m


def road():
    """Asphalt access road outside the gate (file coords)."""
    m = Model("AccessRoad")
    fbox(m, -7.0, -0.4, -104.0, 7.0, 0.015, Y["S"] - 0.25, "m_asphalt", tile=3.0)
    for X in (-6.7, 6.55):
        fbox(m, X, 0.015, -104.0, X + 0.15, 0.025, Y["S"] - 0.4, "m_paint_white")
    z = -64.0
    while z > -103:
        fbox(m, -0.08, 0.015, z - 3.0, 0.08, 0.025, z, "m_paint_yellow")
        z -= 6.0
    return m


def fence_run(m, a, b, out, skip_first=False):
    """Chain-link fence along a->b (file XZ) with posts, rails and a barbed-wire outrigger leaning to `out` (unit XZ)."""
    ax, az = a
    bx, bz = b
    L = math.dist(a, b)
    n = max(1, int(math.ceil(L / 3.0)))
    ux, uz = (bx - ax) / L, (bz - az) / L
    H = 2.4
    for i in range(1 if skip_first else 0, n + 1):
        t = i / n
        X, Z = ax + (bx - ax) * t, az + (bz - az) * t
        p = (-X, 0, Z)
        pipe(m, p, (-X, 2.5, Z), 0.04 if 0 < i < n else 0.055, "m_galv", n=8)
        top = (-X - out[0] * 0.45, 2.95, Z + out[1] * 0.45)
        pipe(m, (-X, 2.45, Z), top, 0.022, "m_galv", n=5)
        m.box(-X - 0.06, 2.5, Z - 0.06, -X + 0.06, 2.56, Z + 0.06, "m_purple")
    for y, r, mat in ((H, 0.025, "m_purple"), (0.08, 0.008, "m_galv")):
        pipe(m, (-ax, y, az), (-bx, y, bz), r, mat, n=6, caps=False)
    for k in range(3):
        f = (k + 1) / 3
        pipe(m, (-ax - out[0] * 0.45 * f, 2.5 + 0.45 * f, az + out[1] * 0.45 * f),
             (-bx - out[0] * 0.45 * f, 2.5 + 0.45 * f, bz + out[1] * 0.45 * f), 0.006, "m_barb", n=4, caps=False)
    # fabric: one double-sided quad (cutout material), UV 1 tile = 1 m
    pts = [(-ax, 0.05, az), (-bx, 0.05, bz), (-bx, H, bz), (-ax, H, az)]
    nrm = (uz, 0, ux)       # perpendicular in Unity XZ (sign irrelevant, both sides written)
    uvs = [(0, 0), (L, 0), (L, H), (0, H)]
    double_quad(m, "m_chainlink", pts, nrm, uvs)


FENCE_RUNS = [  # (a, b, outward)   outward is a file-XZ unit vector
    ((-Y["wall"], Y["N"]), (Y["W"], Y["N"]), (0, 1)),
    ((Y["W"], Y["N"]), (Y["W"], Y["S"]), (-1, 0)),
    ((Y["W"], Y["S"]), (-7.3, Y["S"]), (0, -1)),
    ((7.3, Y["S"]), (Y["E"], Y["S"]), (0, -1)),
    ((Y["E"], Y["S"]), (Y["E"], Y["N"]), (1, 0)),
    ((Y["E"], Y["N"]), (Y["wall"], Y["N"]), (0, 1)),
]


def perimeter_fence():
    m = Model("PerimeterFence")
    prev = None
    for a, b, out in FENCE_RUNS:
        fence_run(m, a, b, out, skip_first=(prev == a))
        prev = b
    # heavy gate posts + operator
    for X in (-7.15, 7.15):
        fbox(m, X - 0.12, 0.005, Y["S"] - 0.12, X + 0.12, 3.0, Y["S"] + 0.12, "m_steel_dark")
        fbox(m, X - 0.13, 2.9, Y["S"] - 0.13, X + 0.13, 3.05, Y["S"] + 0.13, "m_purple")
    fbox(m, -8.4, 0, Y["S"] + 0.15, -7.4, 1.1, Y["S"] + 0.75, "m_navy")       # gate operator (inside)
    fbox(m, -8.3, 1.1, Y["S"] + 0.2, -7.5, 1.15, Y["S"] + 0.7, "m_purple")
    # roller posts for the cantilever tail / open gate (outside the fence line)
    for X in (-9.0, -12.0):
        fbox(m, X - 0.1, 0, Y["S"] - 0.85, X + 0.1, 0.9, Y["S"] - 0.65, "m_steel_dark")
    return m


GATE = dict(w=14.4, tail=4.6, h=2.6, z=-62.55)


def slide_gate():
    """Cantilever slide gate. Origin: floor centre of the closed opening. Placed with yaw 180 (front faces out of the
    yard). Local +x = file +X, so the tail and the opening travel point to local -x."""
    w, tail, h = GATE["w"], GATE["tail"], GATE["h"]
    m = Model("SlideGate")
    x0, x1 = -w / 2 - tail, w / 2
    for y in (0.2, h - 0.1):
        m.box(x0, y - 0.06, -0.06, x1, y + 0.06, 0.06, "m_purple" if y > 1 else "m_steel_dark")
    for k in range(int((x1 - x0) / 2.4) + 1):
        x = min(x1, x0 + k * 2.4)
        m.box(x - 0.04, 0.14, -0.04, x + 0.04, h - 0.04, 0.04, "m_steel_dark")
    m.box(x1 - 0.08, 0.14, -0.065, x1, h, 0.065, "m_steel_dark")
    # diagonal truss in the tail
    pipe(m, (-w / 2, 0.26, 0), (x0, h - 0.16, 0), 0.03, "m_steel_dark", n=5)
    pts = [(x0 + 0.05, 0.26, 0.0), (x1 - 0.05, 0.26, 0.0), (x1 - 0.05, h - 0.16, 0.0), (x0 + 0.05, h - 0.16, 0.0)]
    double_quad(m, "m_chainlink", pts, (0, 0, 1), [(0, 0), (x1 - x0, 0), (x1 - x0, h), (0, h)])
    for k in range(3):
        y = h + 0.1 + k * 0.13
        pipe(m, (x0, y, 0), (x1, y, 0), 0.006, "m_barb", n=4, caps=False)
    for x in (x0, -w / 2, 0, x1 - 0.05):
        m.box(x - 0.02, h, -0.02, x + 0.02, h + 0.4, 0.02, "m_galv")
    m.box(-2.4, 1.0, 0.065, 2.4, 1.8, 0.09, "m_plate")
    m.picture("m_sign_gate", 4.7, 0.98 - 0.2, 0, 1.4, 0.093)
    m.box(-2.4, 1.0, -0.09, 2.4, 1.8, -0.065, "m_plate")
    return m


def boom_pedestal():
    m = Model("BoomPedestal")
    m.box(-0.25, 0, -0.25, 0.25, 1.05, 0.25, "m_purple")
    m.box(-0.27, 1.05, -0.27, 0.27, 1.12, 0.27, "m_steel_dark")
    m.cylinder(0, 0, 0.05, 1.12, 1.3, "m_glow_red", n=8, cap="m_glow_red")
    return m


def boom_arm(L=6.7):
    """Arm pivoting at the origin, along local +x."""
    m = Model("BoomArm")
    m.box(-0.35, -0.08, -0.06, L, 0.08, 0.06, "m_boom", tile=0.6)
    m.box(-0.6, -0.12, -0.1, -0.3, 0.12, 0.1, "m_steel_dark")
    return m


def intercom():
    m = Model("IntercomPedestal")
    m.cylinder(0, 0, 0.07, 0, 1.6, "m_galv", n=8)
    m.box(-0.18, 1.3, -0.1, 0.18, 1.85, 0.1, "m_navy")
    m.box(-0.12, 1.55, 0.1, 0.12, 1.75, 0.105, "m_glow_cyan")
    m.box(-0.06, 1.38, 0.1, 0.06, 1.46, 0.11, "m_glow_green")
    return m


def gatehouse():
    """Security gatehouse, 3.6 x 3.8 m on a curb island. Origin: floor centre. Front (+Z) = the yard side with the door
    (faces file +Z). Local +x = file -X (toward the lane/gate)."""
    m = Model("Gatehouse")
    # island curb (file X 8.6..13.6 -> local x around -2.5..2.5 when centred at X 11.1)
    m.box(-2.5, 0.0, -2.7, 2.5, 0.15, 2.7, "m_curb", tile=1.0)
    m.box(-2.52, 0.0, -2.72, 2.52, 0.14, 2.72, "m_yellow")
    hw, hd = 1.8, 1.9
    t = 0.12
    y0 = 0.15
    walls = {  # side: (x0, z0, x1, z1)
        "back": (-hw, -hd, hw, -hd + t), "front": (-hw, hd - t, hw, hd), "left": (-hw, -hd, -hw + t, hd), "right": (hw - t, -hd, hw, hd)}
    door = (-1.25, -0.35)    # local x span of the doorway in the front wall (file X 11.45..12.35)
    for side, (x0, z0, x1, z1) in walls.items():
        m.box(x0, y0 + 2.5, z0, x1, y0 + 2.85, z1, "m_cladding")
        parts = [(x0, x1)] if side != "front" else [(x0, door[0]), (door[1], x1)]
        for a, b in parts:
            m.box(a, y0, z0, b, y0 + 1.0, z1, "m_cladding")
            m.box(a + 0.01, y0 + 1.0, z0 + 0.01, b - 0.01, y0 + 2.5, z1 - 0.01, "m_glass")
    # doorway: replace the front wall part with posts around an opening
    m.box(door[0] - 0.06, y0, hd - t - 0.01, door[0], y0 + 2.5, hd + 0.01, "m_steel_dark")
    m.box(door[1], y0, hd - t - 0.01, door[1] + 0.06, y0 + 2.5, hd + 0.01, "m_steel_dark")
    m.box(-hw - 0.5, y0 + 2.85, -hd - 0.5, hw + 0.5, y0 + 3.1, hd + 0.5, "m_navy", faces={"+y": "m_metal"})
    m.box(-hw - 0.5, y0 + 2.95, -hd - 0.51, hw + 0.5, y0 + 3.05, hd + 0.51, "m_purple")
    # SECURITY sign on the lane side (local +x face)
    m.quad("m_sign_security", [(hw + 0.003, y0 + 2.3, -hd + 0.3), (hw + 0.003, y0 + 2.3, hd - 0.3),
                               (hw + 0.003, y0 + 2.8, hd - 0.3), (hw + 0.003, y0 + 2.8, -hd + 0.3)], (1, 0, 0),
           [(0, 0), (1, 0), (1, 1), (0, 1)])
    # interior: desk along the gate-facing (back) wall, monitor, chair
    m.box(-1.6, y0 + 0.72, -hd + t, 1.0, y0 + 0.76, -hd + t + 0.6, "m_white")
    m.box(-1.6, y0, -hd + t, -1.55, y0 + 0.72, -hd + t + 0.6, "m_steel_dark")
    m.box(0.95, y0, -hd + t, 1.0, y0 + 0.72, -hd + t + 0.6, "m_steel_dark")
    m.box(-0.5, y0 + 0.76, -hd + t + 0.05, 0.3, y0 + 1.25, -hd + t + 0.1, "m_black")
    m.picture("m_scr_guard", 0.76, 0.45, -0.1, y0 + 1.005, -hd + t + 0.103)
    m.cylinder(0.0, -0.6, 0.25, y0, y0 + 0.05, "m_black", n=5)
    m.cylinder(0.0, -0.6, 0.03, y0 + 0.05, y0 + 0.45, "m_galv", n=6)
    m.box(-0.22, y0 + 0.45, -0.82, 0.22, y0 + 0.52, -0.38, "m_purple")
    m.box(-0.2, y0 + 0.52, -0.35, 0.2, y0 + 0.95, -0.3, "m_purple")
    return m


def trailer():
    """53 ft box trailer parked on its landing gear. Origin: ground centre; front (+Z) = the nose (kingpin end)."""
    L, W, H, deck = 16.15, 2.6, 4.1, 1.25
    m = Model("BoxTrailer")
    hl = L / 2
    m.box(-W / 2, deck, -hl, W / 2, H, hl, "m_white", faces={"+x": None, "-x": None, "-y": "m_steel_dark", "-z": None})
    # side panels: image runs along the trailer (left to right as seen from that side), its bottom at the floor line
    x = W / 2
    m.quad("m_trailer_side", [(x, deck, -hl), (x, deck, hl), (x, H, hl), (x, H, -hl)], (1, 0, 0),
           [(0, 0), (1, 0), (1, 1), (0, 1)])
    m.quad("m_trailer_side", [(-x, deck, hl), (-x, deck, -hl), (-x, H, -hl), (-x, H, hl)], (-1, 0, 0),
           [(0, 0), (1, 0), (1, 1), (0, 1)])
    # rear doors: viewer behind the trailer looks along +z, so their right is +x
    m.quad("m_trailer_rear", [(-x, deck, -hl), (x, deck, -hl), (x, H, -hl), (-x, H, -hl)], (0, 0, -1),
           [(0, 0), (1, 0), (1, 1), (0, 1)])
    m.box(-W / 2 + 0.02, deck - 0.14, -hl + 0.02, W / 2 - 0.02, deck, hl - 0.02, "m_steel_dark")
    m.box(-0.5, 1.0, -hl + 0.2, 0.5, deck - 0.14, hl - 0.5, "m_steel_dark")
    # tandem axles at the rear
    for z in (-hl + 1.4, -hl + 2.7):
        for x in (-1.0, -0.65, 0.65, 1.0):
            pipe(m, (x - 0.14, 0.5, z), (x + 0.14, 0.5, z), 0.5, "m_rubber", n=12, cap_mat="m_galv")
        m.box(-1.2, 0.45, z - 0.08, 1.2, 0.55, z + 0.08, "m_steel_dark")
    # landing gear near the nose
    for x in (-0.9, 0.9):
        m.box(x - 0.07, 0.0, hl - 3.6, x + 0.07, deck, hl - 3.45, "m_galv")
        m.box(x - 0.18, 0.0, hl - 3.7, x + 0.18, 0.05, hl - 3.35, "m_steel_dark")
    # rear bumper + lights
    m.box(-1.1, 0.6, -hl - 0.15, 1.1, 0.75, -hl - 0.05, "m_steel_dark")
    for x in (-1.1, 1.1):
        m.box(x - 0.12, 1.3, -hl - 0.02, x + 0.12, 1.45, -hl, "m_glow_red")
    return m


def light_pole():
    """Yard light pole. Origin: ground; heads reach toward +Z (the yard)."""
    m = Model("LightPole")
    m.box(-0.35, 0, -0.35, 0.35, 0.6, 0.35, "m_concrete")
    m.cylinder(0, 0, 0.12, 0.6, 9.0, "m_galv", n=10, r_top=0.08)
    for s in (-1, 1):
        pipe(m, (0, 8.8, 0), (s * 0.9, 8.95, 0.9), 0.04, "m_galv", n=6)
        cx, cz = s * 0.9, 0.9
        m.box(cx - 0.35, 8.85, cz - 0.25, cx + 0.35, 9.05, cz + 0.25, "m_steel_dark")
        m.box(cx - 0.3, 8.84, cz - 0.2, cx + 0.3, 8.85, cz + 0.2, "m_glow_white")
    return m


def dumpster(color="dumpster"):
    m = Model("Dumpster" if color == "dumpster" else "Dumpster_Recycle")
    m.box(-1.0, 0.15, -0.85, 1.0, 1.4, 0.85, "m_" + color)
    m.box(-1.02, 1.4, -0.87, 1.02, 1.48, 0.87, "m_black")
    for x in (-0.8, 0.8):
        for z in (-0.65, 0.65):
            m.cylinder(x, z, 0.08, 0.0, 0.15, "m_rubber", n=8)
    m.box(-1.05, 0.9, -0.9, 1.05, 1.0, -0.85, "m_steel_dark")
    return m


def compactor():
    m = Model("TrashCompactor")
    m.box(-1.1, 0, -1.6, 1.1, 1.9, 1.6, "m_purple")
    m.box(-1.1, 1.9, -1.6, 1.1, 2.1, -0.4, "m_steel_dark")
    m.box(-0.6, 1.9, -0.4, 0.6, 2.6, 0.4, "m_navy")
    m.box(-1.12, 0.3, 1.0, 1.12, 0.45, 1.3, "m_hazard", tile=0.5)
    m.box(1.1, 0.9, -0.3, 1.25, 1.5, 0.3, "m_steel_dark")
    m.box(1.25, 1.2, -0.08, 1.27, 1.35, 0.08, "m_glow_green")
    return m


def pallet_stack():
    m = Model("PalletStack")
    for k in range(8):
        y = k * 0.145
        m.box(-0.6, y, -0.5, 0.6, y + 0.03, 0.5, "m_wood")
        for z in (-0.45, 0.0, 0.45):
            m.box(-0.6, y + 0.03, z - 0.05, 0.6, y + 0.115, z + 0.05, "m_wood")
        m.box(-0.6, y + 0.115, -0.5, 0.6, y + 0.145, 0.5, "m_wood")
    return m


def neru_plush():
    """Mini blonde side-ponytail plush with a flip phone (hidden easter egg, user request). ~0.24 m tall.
    Front (+Z) = her face; her left (local -x) carries the long ponytail."""
    m = Model("MiniPlush_Neru")
    k = 0.66
    B = lambda x0, y0, z0, x1, y1, z1, mat, **kw: m.box(x0 * k, y0 * k, z0 * k, x1 * k, y1 * k, z1 * k, mat, **kw)  # noqa: E731
    B(-0.07, 0, -0.06, 0.07, 0.03, 0.06, "m_neru_dark")                     # shoes
    B(-0.08, 0.03, -0.06, 0.08, 0.15, 0.06, "m_neru_outfit")
    B(-0.087, 0.021, -0.067, 0.087, 0.065, 0.067, "m_neru_dark")           # skirt
    B(-0.081, 0.135, -0.061, 0.081, 0.146, 0.061, "m_neru_trim")           # yellow collar trim
    for sx in (-1, 1):
        B(min(sx * 0.08, sx * 0.11), 0.06, -0.025, max(sx * 0.08, sx * 0.11), 0.14, 0.025, "m_neru_skin")
    # flip phone held up in her right hand (local +x), screen toward her
    B(0.045, 0.085, 0.07, 0.095, 0.175, 0.09, "m_neru_phone")
    B(0.052, 0.13, 0.064, 0.088, 0.168, 0.0699, "m_neru_screen")
    B(-0.1, 0.15, -0.09, 0.1, 0.33, 0.09, "m_neru_skin", faces={"+z": None})
    m.quad("m_neru_face", [(0.1 * k, 0.15 * k, 0.09 * k), (-0.1 * k, 0.15 * k, 0.09 * k), (-0.1 * k, 0.33 * k, 0.09 * k),
                           (0.1 * k, 0.33 * k, 0.09 * k)], (0, 0, 1))
    B(-0.114, 0.29, -0.108, 0.114, 0.35, 0.104, "m_neru_hair")              # top of the hair
    B(-0.111, 0.16, -0.102, 0.111, 0.29, -0.085, "m_neru_hair")             # back of the hair
    B(-0.106, 0.235, 0.07, -0.055, 0.30, 0.098, "m_neru_hair")              # side bangs
    B(0.055, 0.235, 0.07, 0.106, 0.30, 0.098, "m_neru_hair")
    # one long side ponytail on her left, tied high
    B(-0.15, 0.30, -0.03, -0.11, 0.345, 0.03, "m_neru_dark")
    B(-0.185, 0.04, -0.04, -0.125, 0.31, 0.04, "m_neru_hair")
    B(-0.19, 0.025, -0.046, -0.12, 0.06, 0.046, "m_neru_hair_dark")
    return m


def propane_cage():
    m = Model("PropaneCage")
    m.box(-0.8, 0, -0.45, 0.8, 0.05, 0.45, "m_steel_dark")
    for x in (-0.78, 0.78):
        for z in (-0.43, 0.43):
            m.box(x - 0.025, 0, z - 0.025, x + 0.025, 1.6, z + 0.025, "m_steel_dark")
    m.box(-0.8, 1.6, -0.45, 0.8, 1.64, 0.45, "m_steel_dark")
    for k in range(6):
        x = -0.55 + (k % 3) * 0.55
        z = -0.18 if k < 3 else 0.18
        m.cylinder(x, z, 0.15, 0.05, 1.25, "m_white", n=10, cap="m_galv")
    pts = [(-0.8, 0.05, 0.45), (0.8, 0.05, 0.45), (0.8, 1.6, 0.45), (-0.8, 1.6, 0.45)]
    double_quad(m, "m_chainlink", pts, (0, 0, 1), [(0, 0), (1.6, 0), (1.6, 1.55), (0, 1.55)])
    return m


def picnic_table():
    m = Model("PicnicTable")
    m.box(-0.9, 0.72, -0.4, 0.9, 0.77, 0.4, "m_wood")
    for z in (-0.72, 0.72):
        m.box(-0.9, 0.42, z - 0.15, 0.9, 0.46, z + 0.15, "m_wood")
    for x in (-0.7, 0.7):
        m.box(x - 0.04, 0.0, -0.85, x + 0.04, 0.06, 0.85, "m_steel_dark")
        pipe(m, (x, 0.04, -0.8), (x, 0.74, 0.0), 0.03, "m_purple", n=5)
        pipe(m, (x, 0.04, 0.8), (x, 0.74, 0.0), 0.03, "m_purple", n=5)
    return m


def umbrella():
    m = Model("ShadeUmbrella")
    m.cylinder(0, 0, 0.025, 0.0, 2.5, "m_galv", n=6)
    n = 8
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        p0 = (1.4 * math.cos(a0), 2.05, 1.4 * math.sin(a0))
        p1 = (1.4 * math.cos(a1), 2.05, 1.4 * math.sin(a1))
        mat = "m_purple" if i % 2 else "m_green"
        m.tri(mat, [p0, p1, (0, 2.45, 0)], (0, 1, 0))
        m.tri(mat, [p1, p0, (0, 2.45, 0)], (0, -1, 0))
    return m


def bins():
    m = Model("BinPair")
    for x, mat in ((-0.35, "m_navy"), (0.35, "m_blue")):
        m.cylinder(x, 0, 0.28, 0.0, 0.95, mat, n=12, cap="m_black")
    return m


def hydrant():
    m = Model("FireHydrant")
    m.cylinder(0, 0, 0.14, 0.05, 0.75, "m_red", n=10)
    m.cylinder(0, 0, 0.16, 0.75, 0.85, "m_red", n=10, r_top=0.1)
    pipe(m, (-0.25, 0.5, 0), (0.25, 0.5, 0), 0.06, "m_red", n=8)
    m.cylinder(0, 0, 0.18, 0, 0.05, "m_yellow", n=10)
    return m


def speed_bump():
    m = Model("SpeedBump")
    m.box(-6.9, 0, -0.2, 6.9, 0.07, 0.2, "m_hazard", tile=0.5)
    return m


def exit_door_leaf():
    """Push-bar emergency door leaf. Origin: bottom of the hinge edge; leaf runs along local +x; front (+Z) = inside."""
    w, h = EXIT_DOOR["z1"] - EXIT_DOOR["z0"], EXIT_DOOR["h"]
    m = Model("ExitDoorLeaf")
    m.box(0.0, 0.01, -0.025, w, h, 0.025, "m_green")
    m.box(0.1, 1.7, 0.025, w - 0.1, 2.1, 0.03, "m_glass")
    m.box(0.15, 0.95, 0.025, w - 0.12, 1.05, 0.11, "m_steel_dark")
    m.box(w - 0.2, 0.9, -0.08, w - 0.1, 1.1, -0.025, "m_galv")
    m.picture("m_sign_exit", 0.6, 0.22, w / 2, 1.45, 0.028)
    return m


def build_models():
    models = [
        dispatch_shell(), launch_door(), transporter(), kiosk(), status_board(), booth(), booth_desk(), chair(),
        seal_station(), tie_down_rack(), wheel_chock(), traffic_signal(), floor_paint_dispatch(), hall_sign(),
        panel_model("Mural", 10.0, 4.17, "m_mural"), panel_model("ChecklistBoard", 3.0, 2.25, "m_checklist"),
        panel_model("PatchRow", 6.0, 2.0, "m_patches"),
        panel_model("Sign_LaunchSite", 6.0, 1.0, "m_sign_launch"),
        panel_model("Sign_Authorized", 1.4, 0.62, "m_sign_auth"),
        panel_model("Sign_HardHat", 0.8, 0.56, "m_sign_hardhat"),
        floor_decal("FloorText_Dispatch", "m_floor_dispatch", 4.2, 0.88),
        beacon(), extinguisher(), wall_vent(), bollard(), high_bay(),
        # yard
        yard_ground(), yard_paint(), road(), perimeter_fence(), slide_gate(), boom_pedestal(), boom_arm(), intercom(),
        gatehouse(), trailer(), light_pole(), dumpster(), dumpster("dumpster_blue"), compactor(), pallet_stack(), neru_plush(),
        propane_cage(), picnic_table(), umbrella(), bins(), hydrant(), speed_bump(), exit_door_leaf(),
        floor_decal("FloorText_Stop", "m_floor_stop", 2.4, 1.0),
        floor_decal("FloorText_Walkway", "m_floor_walkway", 2.6, 0.65),
        post_sign("Sign_Speed", "m_sign_speed", 0.6, 0.75),
        post_sign("Sign_CheckIn", "m_sign_checkin", 1.5, 0.94, post_h=1.6, two_posts=True),
        post_sign("Sign_BackIn", "m_sign_backin", 0.9, 0.75),
        post_sign("Sign_NoPeds", "m_sign_nopeds", 1.3, 0.57),
        post_sign("Sign_ExitGate", "m_sign_exit_gate", 1.0, 0.58),
        post_sign("Sign_Break", "m_sign_break", 0.9, 0.53),
        panel_model("FenceSign_Restricted", 1.4, 0.79, "m_sign_restricted", depth=0.02, frame=0.02),
        panel_model("FenceSign_CheckIn", 1.4, 0.88, "m_sign_checkin", depth=0.02, frame=0.02),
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


# ------------------------------------------------------------------ layout

N, S, E, W = 0, 180, 270, 90     # yaw that makes a prop's front face file +Z / -Z / +X / -X
GROUPS = {
    "dispatch": ["Shell", "Transporter", "SignOff", "ControlBooth", "WallDisplays", "Lighting", "Safety"],
    "yard": ["Ground", "Fence", "Gate", "Gatehouse", "TrailerParking", "Docks", "BreakPatio", "Utility", "Signs", "Lighting"],
}


def face_to(dx, dz):
    return round(math.degrees(math.atan2(-dx, dz)) % 360, 1)


def P(site, group, name, model, X, Y, Z, rot=0, kind="floor", text="", fx="", a=0.0, b=0.0, extra=""):
    assert group in GROUPS[site], (site, group)
    return dict(site=site, group=group, name=name, model=model, X=round(X, 3), Y=round(Y, 3), Z=round(Z, 3), rot=rot % 360,
                kind=kind, text=text, fx=fx, a=a, b=b, extra=extra)


def dispatch_layout():
    L = []
    d = lambda *a, **k: L.append(P("dispatch", *a, **k))
    xi, zi = D["x_in"] - 0.005, D["z_in"] - 0.005
    d("Shell", "DispatchShell", "DispatchShell", 0, 0, 0, 0, kind="baked")
    d("Shell", "FloorPaint", "DispatchFloorPaint", 0, 0, 0, 0, kind="baked")
    d("Shell", "LaunchDoor", "LaunchDoor", 0, 0, zi, S, kind="wall")
    d("Shell", "Sign_ToLaunchSite", "Sign_LaunchSite", 0, 8.05, zi, S, kind="wall")
    d("Shell", "HallSign_Dispatch", "HallDispatchSign", 0, 6.35, 51.35, S, kind="high")
    d("Shell", "FloorText_Dispatch", "FloorText_Dispatch", -5.0, 0, 53.3, S, kind="decal")   # beside the robot lane
    d("Transporter", "PayloadTransporter", "PayloadTransporter", TRANS["cx"], 0, (TRANS["z0"] + TRANS["z1"]) / 2, N,
      kind="transporter", a=TRANS["deck"] + 0.02)
    for X in (-0.985, 0.985):
        d("Transporter", "WheelChocks", "WheelChockPair", X, 0, TRANS["z1"] - 1.2 + 0.62, N, kind="under")
    d("Transporter", "TieDownRack", "TieDownRack", xi, 0, 66.0, W, kind="wall")
    d("SignOff", "SignOffKiosk", "SignOffKiosk", 11.4, 0, 54.1, W, kind="kiosk")
    d("SignOff", "StatusBoard", "StatusBoard", 10.0, 3.0, zi, S, kind="status_board")
    for X in (-6.0, 6.0):
        d("SignOff", "LaunchBeacon", "WarningBeacon", X, 7.8, zi - 0.45, S, kind="high", fx="finish_beacon")
    d("SignOff", "TrafficSignal", "TrafficSignal", -5.6, 0, 51.75, S)
    d("ControlBooth", "ControlBooth", "ControlBooth", -11.12, 0, 67.75, E)
    d("ControlBooth", "BoothDesk", "BoothDesk", -13.18, 0, 67.75, E, kind="inside")
    d("ControlBooth", "OpsChair", "OpsChair", -12.3, 0, 66.8, W, kind="inside")
    d("ControlBooth", "OpsChair", "OpsChair", -12.3, 0, 68.6, W, kind="inside")
    d("WallDisplays", "Mural_NextStopTheMoon", "Mural", -xi, 1.8, 59.0, E, kind="wall")
    d("WallDisplays", "SealStation", "SealStation", -xi, 0, 59.0, E)
    d("WallDisplays", "ChecklistBoard", "ChecklistBoard", xi, 1.4, 59.5, W, kind="wall")
    d("WallDisplays", "MissionPatches", "PatchRow", xi, 4.2, 59.5, W, kind="wall")
    for X in (-7.0, 7.0):
        for Z in (56.0, 62.0, 68.0):
            d("Lighting", "HighBayLight", "HighBayLight", X, 7.5, Z, N, kind="high", fx="highbay")
    d("Safety", "FireExtinguisher", "FireExtinguisher", -xi, 0, 52.6, E, kind="wall")
    d("Safety", "FireExtinguisher", "FireExtinguisher", xi, 0, 69.5, W, kind="wall")
    d("Safety", "Sign_Authorized", "Sign_Authorized", -xi, 2.2, 52.85, E, kind="wall")
    d("Safety", "Sign_HardHat", "Sign_HardHat", xi, 2.2, 52.8, W, kind="wall")
    for Z in (55.0, 65.0):
        d("Safety", "WallVent", "WallVent", xi, 7.0, Z, W, kind="wall")
    d("Safety", "WallVent", "WallVent", -xi, 7.0, 62.0, E, kind="wall")
    return L


def yard_layout():
    L = []
    y = lambda *a, **k: L.append(P("yard", *a, **k))
    for nm in ("YardConcrete", "YardPaint", "AccessRoad"):
        y("Ground", nm, nm, 0, 0, 0, 0, kind="baked")
    y("Fence", "PerimeterFence", "PerimeterFence", 0, 0, 0, 0, kind="baked")
    for i, (a, b, out) in enumerate(FENCE_RUNS):
        cx, cz = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
        Lr = math.dist(a, b)
        yaw = 0 if abs(b[1] - a[1]) < 0.01 else 90
        y("Fence", "FenceBlocker_%d" % (i + 1), "", cx, 0, cz, yaw, kind="blocker", a=Lr + 0.3, b=6.0)
    y("Fence", "FenceSign_CheckIn", "FenceSign_CheckIn", 10.0, 1.0, Y["S"] - 0.04, S, kind="wall")
    y("Fence", "FenceSign_Restricted", "FenceSign_Restricted", 16.5, 1.0, Y["S"] - 0.04, S, kind="wall")
    # gate + boom barriers (the gate script drives the booms)
    y("Gate", "SlideGate", "SlideGate", 0, 0.02, GATE["z"], S, kind="gate", a=GATE["w"] + 0.2, extra="Boom_In;Boom_Out")
    y("Gate", "Boom_In", "BoomPedestal", 7.75, 0.02, -59.3, N, kind="boom", extra="BoomArm")
    y("Gate", "Boom_Out", "BoomPedestal", -7.75, 0.02, -59.3, S, kind="boom", extra="BoomArm")
    y("Gate", "SpeedBump", "SpeedBump", 0, 0.02, -55.4, N, kind="decal")
    y("Gate", "FloorText_Stop", "FloorText_Stop", 3.75, 0.02, -58.9, N, kind="decal")   # reads for trucks heading out
    y("Gatehouse", "Gatehouse", "Gatehouse", 11.1, 0.02, -58.5, N)
    y("Gatehouse", "Intercom", "IntercomPedestal", 8.9, 0.17, -60.6, W, kind="inside")
    y("TrailerParking", "Trailer_West", "BoxTrailer", -18.1, 0.02, -40.2, N)
    y("TrailerParking", "Trailer_East", "BoxTrailer", 18.1, 0.02, -42.5, N)
    for i, cx in enumerate(BAY_X):
        y("Docks", "WheelChocks_Dock%d" % (i + 1), "WheelChockPair", cx + 2.45, 0.02, -31.0, N)
    # break patio by the warehouse's side exit door
    y("BreakPatio", "ExitDoor", "ExitDoorLeaf", EXIT_DOOR["x"], 0.02, EXIT_DOOR["z0"], E, kind="exit_door",
      a=EXIT_DOOR["z1"] - EXIT_DOOR["z0"], b=EXIT_DOOR["h"])
    y("BreakPatio", "PicnicTable", "PicnicTable", -19.2, 0.02, -22.4, N)
    y("BreakPatio", "ShadeUmbrella", "ShadeUmbrella", -19.2, 0.02, -22.4, N, kind="high")
    y("BreakPatio", "PicnicTable", "PicnicTable", -19.4, 0.02, -28.2, N)
    y("BreakPatio", "Bins", "BinPair", -14.0, 0.02, -29.4, E)
    y("BreakPatio", "Sign_BreakArea", "Sign_Break", -20.5, 0.02, -25.0, E)
    y("BreakPatio", "Sign_NoPedestrians", "Sign_NoPeds", -16.0, 0.02, -30.0, N)
    y("Utility", "Dumpster", "Dumpster", 14.0, 0.02, -22.0, W)
    y("Utility", "Dumpster_Recycle", "Dumpster_Recycle", 14.0, 0.02, -24.4, W)
    y("Utility", "TrashCompactor", "TrashCompactor", 14.4, 0.02, -27.9, N)
    y("Utility", "PalletStack", "PalletStack", 17.0, 0.02, -29.0, N)
    # easter egg: mini plush tucked on the back corner of the pallet stack, glaring at the docks
    y("Utility", "MiniPlush_Neru", "MiniPlush_Neru", 17.38, 0.02 + 8 * 0.145, -28.7, face_to(-1.0, -0.6), kind="inside")
    y("Utility", "PropaneCage", "PropaneCage", 19.8, 0.02, -21.6, S)
    y("Utility", "FireHydrant", "FireHydrant", -20.2, 0.02, -59.6, N)
    y("Signs", "Sign_Speed5", "Sign_Speed", 14.6, 0.02, -55.0, S)
    y("Signs", "Sign_BackInToDock", "Sign_BackIn", -15.6, 0.02, -52.5, S)
    y("Signs", "Sign_ExitDriveSlow", "Sign_ExitGate", -8.6, 0.02, -60.4, N)
    for X, Z, yaw in ((-20.5, -30.6, E), (-20.5, -56.0, E), (20.5, -30.6, W), (20.5, -56.0, W), (-12.0, -61.0, N)):
        y("Lighting", "LightPole", "LightPole", X, 0.02, Z, yaw, kind="floor", fx="pole")
    return L


# ------------------------------------------------------------------ checks

def rot_xz(lx, lz, rot):
    th = math.radians(rot)
    return lx * math.cos(th) + lz * math.sin(th), -lx * math.sin(th) + lz * math.cos(th)


def footprint(m, e):
    if e["kind"] == "baked":
        return (-m.hi[0], m.lo[2], -m.lo[0], m.hi[2])
    if e["kind"] == "blocker":
        hx = e["a"] / 2 if e["rot"] == 0 else 0.2
        hz = e["a"] / 2 if e["rot"] != 0 else 0.2
        return (e["X"] - hx, e["Z"] - hz, e["X"] + hx, e["Z"] + hz)
    pts = []
    for lx, lz in [(m.lo[0], m.lo[2]), (m.hi[0], m.lo[2]), (m.hi[0], m.hi[2]), (m.lo[0], m.hi[2])]:
        ux, uz = rot_xz(lx, lz, e["rot"])
        pts.append((e["X"] - ux, e["Z"] + uz))
    return (min(p[0] for p in pts), min(p[1] for p in pts), max(p[0] for p in pts), max(p[1] for p in pts))


BOUNDS = {"dispatch": (-D["x_in"], D["z0"], D["x_in"], D["z_in"]),
          "yard": (Y["W"], Y["S"], Y["E"], Y["N"])}
KEEP = {
    "dispatch": [(-4.9, 51.13, 4.9, 54.9, "the opening into the hall"),
                 (5.9, 51.9, 6.3, 52.5, "facility bollard"), (5.9, 54.1, 6.3, 54.7, "facility bollard"),
                 (-6.3, 51.9, -5.9, 52.5, "facility bollard"), (-6.3, 54.1, -5.9, 54.7, "facility bollard")],
    "yard": [(cx - 2.0, -54.0, cx + 2.0, -30.3, "truck approach to dock %d" % (i + 1)) for i, cx in enumerate(BAY_X)] + [
             (-7.0, -62.0, 7.0, -59.6, "gate lanes"),
             (-15.2, -28.3, -13.05, -24.9, "exit door swing"),
             (-17.9, -26.2, -17.3, -25.6, "tree"), (-15.7, -22.5, -15.1, -21.9, "tree"), (18.8, -25.5, 19.4, -24.9, "tree")],
}
FLOOR_KINDS = ("floor", "kiosk", "transporter", "gate")


def check(L, models):
    probs = []
    for e in L:
        if e["kind"] in ("baked", "blocker"):
            continue
        m = models[e["model"]]
        x0, z0, x1, z1 = footprint(m, e)
        b = BOUNDS[e["site"]]
        pad = 0.45 if e["site"] == "yard" else 0.02
        if e["kind"] not in ("gate",) and (x0 < b[0] - pad or x1 > b[2] + pad or z0 < b[1] - pad or z1 > b[3] + pad):
            if not (e["site"] == "yard" and e["name"].startswith("FenceSign")):
                probs.append("%s outside its area: %.2f %.2f %.2f %.2f" % (e["name"], x0, z0, x1, z1))
    floor = [e for e in L if e["kind"] in FLOOR_KINDS and e["Y"] < 0.5]
    for e in floor:
        a = footprint(models[e["model"]], e)
        for kx0, kz0, kx1, kz1, label in KEEP[e["site"]]:
            if e["kind"] == "gate":
                continue
            if a[0] < kx1 - 0.02 and a[2] > kx0 + 0.02 and a[1] < kz1 - 0.02 and a[3] > kz0 + 0.02:
                probs.append("%s blocks %s" % (e["name"], label))
    for i, e in enumerate(floor):
        a = footprint(models[e["model"]], e)
        for f in floor[i + 1:]:
            if f["site"] != e["site"]:
                continue
            b = footprint(models[f["model"]], f)
            if a[0] < b[2] - 0.02 and a[2] > b[0] + 0.02 and a[1] < b[3] - 0.02 and a[3] > b[1] + 0.02:
                probs.append("overlap: %s / %s" % (e["name"], f["name"]))
    return probs


# ------------------------------------------------------------------ 3D clash check (z-fighting + clipping)

SRC_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "src")
SHELLS = {"dispatch": ("LLASO_Facility.obj", (-17.5, 48.5, -1.0, 17.5, 73.5, 12.0)),
          "yard": ("LLASO_Warehouse.obj", (-24.0, -66.0, -1.0, 24.0, -18.0, 12.0))}
BOOM_PIVOT = (0.0, 0.95, 0.40)   # arm pivot on the pedestal (ExteriorBuilder uses the same numbers)
CLASH_GAP = 0.003      # same-facing surfaces closer than this flicker (z-fighting)
CLIP_EPS = 0.0005      # how far an edge must poke through another prop's face to count as clipping
# props built to pass through each other on purpose (umbrella pole through the table hole, etc.)
CLASH_WHERE = bool(os.environ.get("CLASH_WHERE"))
CLASH_OK = {frozenset(("PicnicTable", "ShadeUmbrella"))}


def host_shell(site, obj_path=None):
    """Host model triangles around the new area, in OBJ file coordinates (cached in tools/src)."""
    cache = os.path.join(SRC_DIR, "shell_%s.json" % site)
    if obj_path is None:
        return json.load(open(cache)) if os.path.exists(cache) else []
    x0, z0, y0, x1, z1, y1 = SHELLS[site][1]
    V, tris = [], []
    for line in open(obj_path):
        if line.startswith("v "):
            V.append(tuple(map(float, line.split()[1:4])))
        elif line.startswith("f "):
            ids = [int(t.split("/")[0]) - 1 for t in line.split()[1:]]
            for i in range(1, len(ids) - 1):
                t = [V[ids[0]], V[ids[i]], V[ids[i + 1]]]
                lo = [min(p[k] for p in t) for k in range(3)]
                hi = [max(p[k] for p in t) for k in range(3)]
                if hi[0] > x0 and lo[0] < x1 and hi[2] > z0 and lo[2] < z1 and hi[1] > y0 and lo[1] < y1:
                    tris.append([[round(c, 4) for c in p] for p in t])
    os.makedirs(SRC_DIR, exist_ok=True)
    with open(cache, "w") as fh:
        json.dump(tris, fh)
    return tris


def placed_tris(m, X, Y, Z, rot, pre=None):
    """Model triangles in OBJ file coordinates (Unity x negated, winding reversed to keep normals right).
    pre(p) moves a local point first (an opened gate, a raised boom arm, a swung door)."""
    out = []
    for mat, items in m.groups.items():
        for kind, pts, uvs, n in items:
            for t in ([pts] if kind == "tri" else [[pts[0], pts[1], pts[2]], [pts[0], pts[2], pts[3]]]):
                q = []
                for p in t:
                    lx, ly, lz = pre(p) if pre else p
                    ux, uz = rot_xz(lx, lz, rot)
                    q.append((X - ux, Y + ly, Z + uz))
                out.append(q[::-1])
    return out


def moving_parts(e, models):
    """Extra copies for the parts that move: (tag, triangles)."""
    out = []
    if e["kind"] == "gate":
        out.append((e["name"] + "(open)", placed_tris(models[e["model"]], e["X"], e["Y"], e["Z"], e["rot"],
                                                      lambda p: (p[0] - e["a"], p[1], p[2]))))
    if e["kind"] == "boom":
        arm = models[e["extra"]]
        for nm, ang in (("(down)", 0.0), ("(up)", 85.0)):
            c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
            f = lambda p, c=c, s=s: (p[0] * c - p[1] * s, BOOM_PIVOT[1] + p[0] * s + p[1] * c, BOOM_PIVOT[2] + p[2])
            out.append((e["name"] + "Arm" + nm, placed_tris(arm, e["X"], e["Y"], e["Z"], e["rot"], f)))
    if e["kind"] == "exit_door":
        for nm, ang in (("(closed)", 0.0), ("(open)", 95.0)):
            c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
            f = lambda p, c=c, s=s: (p[0] * c + p[2] * s, p[1], -p[0] * s + p[2] * c)
            out.append((e["name"] + nm, placed_tris(models[e["model"]], e["X"], e["Y"], e["Z"], e["rot"], f)))
    return out


def clash_check(L, models):
    """Every prop triangle against every other prop and the host model (facility / warehouse), per site:
    - z-fighting: two surfaces facing the same way, closer than CLASH_GAP and overlapping (flicker in game)
    - clips into: an edge of one object passing through a face of another."""
    import numpy as np
    res = []
    for site in ("dispatch", "yard"):
        T, tag = [], []
        for e in L:
            if e["site"] != site or e["kind"] == "blocker" or not e["model"]:
                continue
            if e["kind"] in ("gate", "boom", "exit_door"):
                parts = moving_parts(e, models)
                if e["kind"] == "gate":
                    parts.append((e["name"], placed_tris(models[e["model"]], e["X"], e["Y"], e["Z"], e["rot"])))
                if e["kind"] == "boom":
                    parts.append((e["name"], placed_tris(models[e["model"]], e["X"], e["Y"], e["Z"], e["rot"])))
            else:
                parts = [(e["name"], placed_tris(models[e["model"]], e["X"], e["Y"], e["Z"], e["rot"]))]
            for nm, ts in parts:
                T += ts
                tag += [nm] * len(ts)
        for t in host_shell(site):
            T.append(t)
            tag.append("host")
        T = np.array(T, float)
        tag = np.array(tag)
        base = np.array([t.split("(")[0] for t in tag])
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        ln = np.linalg.norm(n, axis=1)
        ok = ln > 2e-9
        n = n / np.maximum(ln, 1e-12)[:, None]
        d = (n * T[:, 0]).sum(1)
        lo, hi = T.min(1) - CLASH_GAP, T.max(1) + CLASH_GAP
        # ground: up-facing host floors and every face of our slabs at or below ground level (their edges sit in the dirt)
        low = T[:, :, 1].max(1) < 0.04
        ground = low & (((n[:, 1] > 0.999) & (base == "host")) | np.isin(base, ["YardConcrete", "AccessRoad", "DispatchShell"]))
        model_of = {e["name"]: e["model"] for e in L}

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
            if not (v > 0 and w > 0 and 1 - v - w > 0):
                return False
            # at least 1 mm inside the face (touching edges are fine)
            for P, Q in ((a, b), (b, c), (c, a)):
                e_ = Q - P
                if np.linalg.norm(np.cross(e_, x - P)) / max(np.linalg.norm(e_), 1e-12) < 1e-3:
                    return False
            return True

        found = {}
        order = np.argsort(lo[:, 0])
        for a_ in range(len(order)):
            i = order[a_]
            if not ok[i]:
                continue
            for b_ in range(a_ + 1, len(order)):
                j = order[b_]
                if lo[j, 0] > hi[i, 0]:
                    break
                if not ok[j] or (lo[j] > hi[i]).any() or (lo[i] > hi[j]).any():
                    continue
                ti, tj = tag[i], tag[j]
                if ti == tj == "host" or (base[i] == base[j] and ti != tj):
                    continue
                if frozenset((model_of.get(base[i]), model_of.get(base[j]))) in CLASH_OK:
                    continue
                dot = n[i] @ n[j]
                if dot > 0.9999:
                    if abs(d[i] - d[j]) < CLASH_GAP:
                        k = int(np.argmax(np.abs(n[i])))
                        keep = [c for c in range(3) if c != k]
                        if sat(T[i][:, keep], T[j][:, keep]):
                            found.setdefault(("z-fighting",) + tuple(sorted((ti, tj))), (T[i].mean(0), T[j].mean(0)))
                    continue
                if dot < -0.9999 or ti == tj:
                    continue
                # posts, walls and slab edges standing in the ground are fine; a moving part going into it is not
                if (ground[i] and "(" not in tj) or (ground[j] and "(" not in ti):
                    continue
                for u, v in ((0, 1), (1, 2), (2, 0)):
                    if pierces(T[i][u], T[i][v], j) or pierces(T[j][u], T[j][v], i):
                        found.setdefault(("clips into",) + tuple(sorted((ti, tj))), (T[i].mean(0), T[j].mean(0)))
                        break
        res += [("%s: %s %s" % (site, k[0], k[1]) if k[1] == k[2] else "%s: %s %s %s" % (site, k[1], k[0], k[2]))
                + (" near %s" % ", ".join("%.2f" % c for c in found[k][0]) if CLASH_WHERE else "") for k in sorted(found)]
    return res


# ------------------------------------------------------------------ C# layout

def cs_v(x, y, z):
    return "new Vector3(%.3ff, %.3ff, %.3ff)" % (x, y, z)


def cs_s(s):
    return '"' + s.replace('"', '\\"') + '"'


def write_layout_cs(L):
    out = ["// Generated by tools/build_exterior.py. Edit the Python script and run it again.",
           "// Positions are in the host model's Unity-local frame (OBJ x negated, metres):",
           "//   site \"dispatch\" -> LLASO_Facility (main facility), site \"yard\" -> LLASO_Warehouse.",
           "// rotY: Unity yaw of the prop's front (+Z) in that frame.",
           "using UnityEngine;", "", "namespace LLASO.Exterior", "{",
           "    public static class ExteriorLayout", "    {",
           "        public struct Placement",
           "        {",
           "            public string site, group, name, model, kind, text, fx, extra;",
           "            public Vector3 position;",
           "            public float rotY, a, b;",
           "        }", "",
           "        public static readonly string[] DispatchGroups = { " + ", ".join(cs_s(g) for g in GROUPS["dispatch"]) + " };",
           "        public static readonly string[] YardGroups = { " + ", ".join(cs_s(g) for g in GROUPS["yard"]) + " };", "",
           "        // Truck yard and access road outline in the warehouse frame (x0, z0, x1, z1), used to find trees in the way.",
           "        public static readonly Rect YardRect = Rect.MinMaxRect(%.2ff, %.2ff, %.2ff, %.2ff);" % (-Y["E"], Y["S"], -Y["W"], Y["N"]),
           "        public static readonly Rect RoadRect = Rect.MinMaxRect(%.2ff, %.2ff, %.2ff, %.2ff);" % (-7.5, -104.0, 7.5, Y["S"]),
           "",
           "        public static readonly Placement[] Placements = new Placement[]", "        {"]
    for e in L:
        out.append("            new Placement { site = %s, group = %s, name = %s, model = %s, kind = %s, text = %s, fx = %s, extra = %s, "
                   "position = %s, rotY = %.1ff, a = %.3ff, b = %.3ff }," % (
                       cs_s(e["site"]), cs_s(e["group"]), cs_s(e["name"]), cs_s(e["model"]), cs_s(e["kind"]), cs_s(e["text"]),
                       cs_s(e["fx"]), cs_s(e["extra"]), cs_v(-e["X"], e["Y"], e["Z"]), e["rot"], e["a"], e["b"]))
    out += ["        };", "    }", "}", ""]
    with open(os.path.join(SCRIPT_DIR, "ExteriorLayout.cs"), "w") as fh:
        fh.write("\n".join(out))


# ------------------------------------------------------------------ preview (Unity top view of GameTest: file +Z right, file +X up)

GROUP_COL = {"Shell": "#9aa3b8", "Transporter": "#8d3adb", "SignOff": "#0ad600", "ControlBooth": "#2bb9de", "WallDisplays": "#1b51df",
             "Lighting": "#f5c518", "Safety": "#e63c46", "Ground": "#9aa3b8", "Fence": "#c0c6d4", "Gate": "#8d3adb",
             "Gatehouse": "#2bb9de", "TrailerParking": "#e8e8f0", "Docks": "#f5c518", "BreakPatio": "#0ad600",
             "Utility": "#1b51df", "Signs": "#ffffff"}


def preview(L, models):
    fig, axs = plt.subplots(1, 2, figsize=(20, 11), facecolor="#0a0d20", gridspec_kw=dict(width_ratios=[1, 1.45]))
    for ax, site in zip(axs, ("dispatch", "yard")):
        ax.set_facecolor("#141a33")

        def R(x0, z0, x1, z1, **kw):
            ax.add_patch(Rectangle((z0, x0), z1 - z0, x1 - x0, **kw))
        if site == "dispatch":
            R(-17, 3.46, 17, 51.0, fc="#20264a", ec="#8d3adb", lw=2)
            R(-14.15, 51.13, 14.15, 71.3, fc="#2a3160", ec="#8d3adb", lw=3)
            R(-4.86, 50.8, 4.86, 51.2, fc="#0ad600", ec="none")
            ax.text(48.0, 0, "MAIN HALL", color="white", ha="center", va="center", fontsize=11, fontweight="bold", rotation=90)
            ax.text(52.6, -8.0, "opening\n(9.7 m)", color="#0ad600", ha="center", fontsize=8)
            ax.text(71.9, 0, "launch-site door (closed)", color="#f5c518", rotation=90, ha="left", va="center", fontsize=8)
            ax.set_xlim(44, 74)
            ax.set_ylim(-17, 17)
            ax.set_title("DISPATCH BAY (finish) - north end of the main hall", color="white", fontsize=12)
        else:
            R(-13, -30.25, 13, -0.25, fc="#20264a", ec="#1b51df", lw=2)
            R(-15, -54.25, 15, -30.25, fc="#3a3f52", ec="none")
            for x0, z0, x1, z1 in [(-21.25, -30.25, -13, -20.25), (-21.25, -54.25, -15, -30.25), (-21.25, -62.25, 21.25, -54.25),
                                   (15, -54.25, 21.25, -30.25), (13, -30.25, 21.25, -20.25)]:
                R(x0, z0, x1, z1, fc="#55596a", ec="none")
            R(-7, -104, 7, -62.25, fc="#2a2c33", ec="none")
            for a, b, _ in FENCE_RUNS:
                ax.plot([a[1], b[1]], [a[0], b[0]], color="#c0c6d4", lw=2.5)
            ax.plot([GATE["z"], GATE["z"]], [-7.2, 7.2], color="#8d3adb", lw=4)
            ax.text(-15.0, 0, "WAREHOUSE\n(team model)", color="white", ha="center", va="center", fontsize=11, fontweight="bold", rotation=90)
            ax.text(-42.0, 0, "existing apron\n+ 4 dock bays", color="#c0c6d4", ha="center", va="center", fontsize=9, rotation=90)
            ax.text(-80.0, 0, "access road", color="#9aa3b8", ha="center", va="center", fontsize=9, rotation=90)
            ax.text(-64.5, -3.0, "gate", color="#b07de8", ha="center", fontsize=9, fontweight="bold")
            for X, Z in [(-17.57, -25.91), (-15.37, -22.21), (19.13, -25.2), (-21.97, -28.41), (-0.4, -66.4), (0.8, -71.7),
                         (-8.4, -66.4), (10.0, -66.4), (-5.1, -71.3), (6.6, -71.0)]:
                ax.add_patch(plt.Circle((Z, X), 0.7, color="#2f8f4e", alpha=0.8))
            ax.set_xlim(-106, -16)
            ax.set_ylim(-25, 25)
            ax.set_title("TRUCK YARD - outside the warehouse dock bays (green dots = team trees)", color="white", fontsize=12)
        for e in L:
            if e["site"] != site or e["kind"] in ("baked",):
                continue
            if e["kind"] == "blocker":
                continue
            m = models[e["model"]]
            x0, z0, x1, z1 = footprint(m, e)
            high = e["kind"] in ("high", "wall") or e["Y"] > 3
            col = GROUP_COL[e["group"]]
            R(x0, z0, x1, z1, fill=not high, fc=col, alpha=0.4 if high else 0.8, ec=col, lw=0.8, ls="--" if high else "-")
        labels = {"dispatch": [(0, 62.5, "payload\ntransporter"), (11.4, 55.6, "sign-off\nkiosk"), (-11.1, 67.75, "control\nbooth"),
                               (-12.3, 59.0, "mural + seal\nstation"), (12.6, 59.5, "checklist"), (10.0, 70.2, "status\nboard")],
                  "yard": [(-18.1, -40.2, "trailer"), (18.1, -42.5, "trailer"), (11.1, -58.5, "gate\nhouse"), (-18.0, -25.5, "break\npatio"),
                           (16.5, -25.5, "bins &\ncompactor")]}[site]
        for x, z, t in labels:
            ax.text(z, x, t, color="white", ha="center", va="center", fontsize=8, fontweight="bold")
        ax.set_aspect("equal")
        ax.tick_params(colors="#8a90b0")
    fig.suptitle("LLASO exterior - Unity top view of GameTest (solid = floor, dashed = wall/overhead)", color="white", fontsize=14)
    plt.tight_layout()
    plt.savefig(PREVIEW_PATH, dpi=80, facecolor=fig.get_facecolor())
    plt.close(fig)


def main():
    for d in (TEX_DIR, MODEL_DIR, SCRIPT_DIR):
        os.makedirs(d, exist_ok=True)
    make_textures()
    models = build_models()
    write_mtl()
    L = dispatch_layout() + yard_layout()
    probs = check(L, models)
    if len(sys.argv) > 2:      # python3 build_exterior.py <LLASO_Facility.obj> <LLASO_Warehouse.obj> refreshes tools/src
        print("host shells: %d + %d triangles" % (len(host_shell("dispatch", sys.argv[1])), len(host_shell("yard", sys.argv[2]))))
    clashes = clash_check(L, models)
    print("3D clash check (z-fighting / clipping, gate, booms and door open and closed): %s" % ("clean" if not clashes else "%d found" % len(clashes)))
    probs += clashes
    write_layout_cs(L)
    preview(L, models)
    print("%d models, %d placements, %d materials" % (len(models), len(L), len(MATERIALS)))
    for p in probs:
        print("CHECK:", p)
    if not probs:
        print("checks passed")
    return models, L


if __name__ == "__main__":
    main()
