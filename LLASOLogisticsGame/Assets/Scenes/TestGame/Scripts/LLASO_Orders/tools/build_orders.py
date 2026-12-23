#!/usr/bin/env python3
"""Generates the LLASO_Orders pack: item textures, one placeholder model per catalog item, the delivery truck,
and Data/LunarItemCatalog.csv (the team's manifest plus the shop's Group and Price columns).

Run:  python3 tools/build_orders.py path/to/LunarItemCatalog.csv        (needs Pillow)

Item models: front = +Z (the way they travel), they stand on y = 0, and they are exactly as big as the catalog says.
"""
import csv
import shutil
import sys

from core import *  # noqa: F401,F403
from core import MATERIALS, _norm
import core
import prices

ITEM_DIR = os.path.join(ASSET_ROOT, "Resources", "ItemModels_Placeholder")
DATA = os.path.join(ASSET_ROOT, "Data", "LunarItemCatalog.csv")
LAY_DOWN = 60.0            # cm. Anything taller travels lying on its side, or it wouldn't fit through Alpha

# shop group: manifest categories, label colour
GROUPS = [
    ("Food", ("Food",), (230, 140, 52)),
    ("Water and Gas", ("Water", "Gas"), (52, 140, 230)),
    ("Clothing and Personal", ("Clothing", "Personal"), (200, 172, 50)),
    ("Hygiene and Waste", ("Hygiene", "Waste"), (214, 92, 170)),
    ("Medical and Safety", ("Medical", "Emergency"), (20, 160, 80)),
    ("Spacewalk", ("EVA",), (141, 58, 219)),
    ("Maintenance", ("Maintenance", "Power", "Fabrication"), (236, 120, 30)),
    ("Science", ("Science", "Cold"), (60, 170, 190)),
]
GROUP = {c: g for g, cats, _ in GROUPS for c in cats}


# ------------------------------------------------------------------ textures

def label(name, face, icon=None, text=None):
    """The label of the warehouse pack's supplies: coloured card, darker edge, white pixel icon."""
    edge = tuple(int(c * 0.68) for c in face)
    img = Image.new("RGB", (32, 32), face)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 31, 31], outline=edge)
    d.rectangle([0, 26, 31, 31], fill=edge)
    d.rectangle([1, 29, 30, 30], fill=face)
    if icon:
        icon(d)
    if text:
        ctext(d, (1, 5, 31, 23), text, 13, WHITE, shadow=False)
    save(img, "item_" + name, 4)


def textures():
    def fork(d):
        d.rectangle([9, 5, 10, 22], fill=WHITE)
        d.rectangle([7, 5, 12, 11], outline=WHITE)
        d.rectangle([19, 5, 22, 13], fill=WHITE)
        d.rectangle([20, 13, 21, 22], fill=WHITE)

    def drop(d):
        d.polygon([(16, 4), (22, 14), (10, 14)], fill=WHITE)
        d.ellipse([9, 9, 23, 22], fill=WHITE)

    def shirt(d):
        d.polygon([(10, 5), (22, 5), (27, 10), (23, 13), (21, 11), (21, 22), (11, 22), (11, 11), (9, 13), (5, 10)], fill=WHITE)

    def bottle(d):
        d.rectangle([14, 4, 18, 7], fill=WHITE)
        d.rectangle([11, 9, 21, 22], fill=WHITE)
        d.rectangle([13, 13, 19, 17], fill=(214, 92, 170))

    def cross(d):
        d.rectangle([13, 5, 18, 22], fill=WHITE)
        d.rectangle([7, 11, 24, 16], fill=WHITE)

    def helmet(d):
        d.ellipse([7, 4, 25, 22], fill=WHITE)
        d.rectangle([11, 9, 22, 16], fill=(40, 20, 90))
        d.rectangle([12, 10, 14, 12], fill=(190, 170, 255))

    def wrench(d):
        d.line([(9, 20), (21, 8)], fill=WHITE, width=4)
        d.ellipse([18, 3, 26, 11], fill=WHITE)
        d.rectangle([22, 3, 26, 7], fill=(236, 120, 30))

    def flask(d):
        d.rectangle([14, 4, 18, 12], fill=WHITE)
        d.rectangle([12, 4, 20, 5], fill=WHITE)
        d.polygon([(14, 11), (18, 11), (25, 22), (7, 22)], fill=WHITE)
        d.polygon([(13, 16), (19, 16), (22, 21), (10, 21)], fill=(60, 170, 190))

    def flake(d):
        for a, b in (((16, 4), (16, 22)), ((8, 8), (24, 18)), ((24, 8), (8, 18))):
            d.line([a, b], fill=WHITE, width=2)

    def bolt(d):
        d.polygon([(18, 3), (9, 15), (15, 15), (13, 23), (23, 11), (17, 11)], fill=(250, 210, 40))

    for (group, _, col), icon in zip(GROUPS, (fork, drop, shirt, bottle, cross, helmet, wrench, flask)):
        label(key(group), col, icon)
    label("cold", (40, 110, 225), flake)
    label("battery", (50, 54, 72), bolt)
    label("oxygen", (40, 170, 90), text="O2")
    label("nitrogen", (110, 116, 140), text="N2")
    label("co2", (226, 60, 60), text="CO2")

    for name, col in (("white", (236, 239, 248)), ("grey", (150, 158, 184)), ("dark", STEEL), ("black", (18, 20, 34)), ("purple", PURPLE),
                      ("blue", BLUE), ("green", GREEN), ("red", RED), ("yellow", YELLOW), ("orange", ORANGE), ("cyan", CYAN), ("rubber", (26, 28, 38)),
                      ("gold", (226, 170, 60)), ("visor", (54, 40, 96))):
        solid("o_" + name, col)
    img = Image.new("RGB", (32, 32), (196, 150, 96))
    d = ImageDraw.Draw(img)
    d.rectangle([13, 0, 18, 31], fill=(222, 190, 140))
    d.rectangle([0, 0, 31, 31], outline=(166, 122, 74))
    save(img, "o_carton", 2)
    for name, col in (("cloth_yellow", (212, 186, 84)), ("cloth_navy", (60, 74, 130)), ("cloth_white", (224, 228, 240)), ("cloth_grey", (140, 148, 172))):
        img = Image.new("RGB", (16, 16), col)
        d = ImageDraw.Draw(img)
        for y in range(16):
            for x in range(y % 2, 16, 2):
                d.point((x, y), fill=tuple(int(c * 0.92) for c in col))
        save(img, "o_" + name, 2)
    img = Image.new("RGB", (32, 16), (226, 230, 240))
    d = ImageDraw.Draw(img)
    for x in range(0, 32, 4):
        d.rectangle([x, 0, x + 1, 15], fill=(176, 184, 206))
    save(img, "o_pleats", 2)

    # truck: the same side, rear and deck as the parked trailers in the exterior pack
    img = Image.new("RGB", (256, 64), (232, 235, 244))
    d = ImageDraw.Draw(img)
    for x in range(0, 256, 16):
        d.line([(x, 0), (x, 63)], fill=(210, 214, 226))
    d.rectangle([0, 46, 255, 52], fill=PURPLE)
    d.rectangle([0, 53, 255, 55], fill=GREEN)
    ctext(d, (40, 6, 216, 34), "LLASO", 30, PURPLE, shadow=False)
    ctext(d, (40, 34, 216, 46), "LUNAR LOGISTICS", 9, NAVY, shadow=False)
    save(img, "t_side", 4)
    img = Image.new("RGB", (64, 64), (226, 229, 238))
    d = ImageDraw.Draw(img)
    for y in range(0, 64, 8):
        d.line([(0, y), (63, y)], fill=(176, 182, 200))
        d.line([(0, y + 1), (63, y + 1)], fill=(244, 246, 252))
    for k in range(0, 64, 8):
        d.rectangle([k, 50, k + 3, 57], fill=RED)
        d.rectangle([k + 4, 50, k + 7, 57], fill=WHITE)
    save(img, "t_door", 4)
    img = Image.new("RGB", (16, 16), (70, 76, 104))
    d = ImageDraw.Draw(img)
    for y in range(0, 16, 4):
        for x in range((y // 4) % 2 * 2, 16, 4):
            d.line([(x, y), (x + 1, y + 1)], fill=(130, 138, 170))
    save(img, "t_deck", 2)


def key(group):
    return group.split()[0].lower()


# ------------------------------------------------------------------ item looks. Each one fills a W x H x L box.

def tile(m, mat, w, x, y, z, up=False):
    """A square label: on the side facing +X / -X (x != 0) or on top."""
    h = w / 2
    if up:
        m.quad(mat, [(x + h, y, z - h), (x + h, y, z + h), (x - h, y, z + h), (x - h, y, z - h)], (0, 1, 0))
        return
    s = 1 if x > 0 else -1
    m.quad(mat, [(x, y - h, z - h * s), (x, y - h, z + h * s), (x, y + h, z + h * s), (x, y + h, z - h * s)], (s, 0, 0))


def labels(m, lab, W, H, L, top=None, side=True, y=None):
    """Labels on both long sides and on top, 3 mm proud."""
    if side:
        s = min(H * 0.72, L * 0.5)
        for x in (-W / 2 + 0.0, W / 2 - 0.0):
            tile(m, lab, s, x, y or H / 2, 0)
    tile(m, lab, min(W, L) * 0.55, 0, H if top is None else top, 0, up=True)


def carton(m, W, H, L, lab):
    m.box(-W / 2 + .003, 0, -L / 2, W / 2 - .003, H - .003, L / 2, "m_o_carton", stretch=True)
    labels(m, lab, W, H, L)


def tote(m, W, H, L, lab, col="m_o_white", lid="m_o_grey"):
    """Lidded crate."""
    e = 0.012
    m.box(-W / 2 + e, 0, -L / 2 + e, W / 2 - e, H * .8, L / 2 - e, col)
    m.box(-W / 2, H * .8, -L / 2, W / 2, H - .003, L / 2, lid)
    for z in (-L * .36, L * .36):
        m.box(-W / 2 + .004, H * .1, z - .012, W / 2 - .004, H * .8, z + .012, lid)
    for s in (-1, 1):
        tile(m, lab, min(H * .66, L * .45), s * (W / 2 - e + .003), H * .4, 0)
    tile(m, lab, min(W, L) * .55, 0, H, 0, up=True)


def case(m, W, H, L, lab, col="m_o_dark", trim="m_o_grey"):
    """Hard case with a handle and two latches on one long side."""
    e = 0.014
    m.box(-W / 2, 0, -L / 2, W / 2 - e, H * .48, L / 2, col)
    m.box(-W / 2, H * .52, -L / 2, W / 2 - e, H - .003, L / 2, col)
    m.box(-W / 2 + .006, H * .48, -L / 2 + .006, W / 2 - e - .006, H * .52, L / 2 - .006, trim)
    for z in (-L * .32, L * .32):
        m.box(W / 2 - e, H * .4, z - L * .05, W / 2 - .004, H * .62, z + L * .05, trim)
    m.box(W / 2 - e, H * .44, -L * .14, W / 2, H * .56, L * .14, "m_o_black")
    tile(m, lab, min(W, L) * .55, 0, H, 0, up=True)


def soft(m, W, H, L, lab, col="m_o_cloth_grey", strap="m_o_purple"):
    """Strapped fabric bundle: folded clothes, towels, garments."""
    n = 3
    for i in range(n):
        e = .008 if i % 2 else 0
        m.box(-W / 2 + e, H * i / n + .002, -L / 2 + e, W / 2 - e, H * (i + 1) / n - .003, L / 2 - e, col, tile=.2)
    for z in (-L * .33, L * .33):
        m.box(-W / 2 - .0, .001, z - .012, W / 2 + .0, H - .001, z + .012, strap)
    tile(m, lab, min(W, L * .55) * .8, 0, H, 0, up=True)


def pouch(m, W, H, L, lab, col="m_o_white"):
    """Sealed pack: a pillow with flat crimped ends."""
    a, b = L / 2, L * .36
    for s in (-1, 1):
        m.box(-W / 2 + .004, H * .42, min(s * a, s * b), W / 2 - .004, H * .5, max(s * a, s * b), "m_o_grey")
    prof = [(-W / 2, H * .3), (-W * .32, 0), (W * .32, 0), (W / 2, H * .3), (W / 2, H * .7), (W * .32, H - .003), (-W * .32, H - .003), (-W / 2, H * .7)]
    prism(m, col, prof, -b, b)
    tile(m, lab, min(W * .6, b * 1.7), 0, H, 0, up=True)


def prism(m, mat, prof, z0, z1):
    n = len(prof)
    for i in range(n):
        p, q = prof[i], prof[(i + 1) % n]
        nm = _norm([(q[1] - p[1]), -(q[0] - p[0]), 0])
        m.quad(mat, [(p[0], p[1], z0), (q[0], q[1], z0), (q[0], q[1], z1), (p[0], p[1], z1)], tuple(nm))
    for z, s in ((z0, -1), (z1, 1)):
        for i in range(1, n - 1):
            m.tri(mat, [(prof[0][0], prof[0][1], z), (prof[i][0], prof[i][1], z), (prof[i + 1][0], prof[i + 1][1], z)], (0, 0, s))


def bag(m, W, H, L, lab, col="m_o_cloth_navy"):
    """Duffel with a carrying strap."""
    h = H * .84
    prism(m, col, [(-W / 2, h * .25), (-W * .4, 0), (W * .4, 0), (W / 2, h * .25), (W / 2, h * .7), (W * .3, h), (-W * .3, h), (-W / 2, h * .7)], -L / 2, L / 2)
    for z in (-L * .22, L * .22):
        m.box(-.012, h, z - .012, .012, H, z + .012, "m_o_purple")
    m.box(-.012, H - .02, -L * .22, .012, H, L * .22, "m_o_purple")
    for s in (-1, 1):
        tile(m, lab, min(h * .42, L * .5), s * (W / 2 + .001) * .998, h * .475, 0)


def water(m, W, H, L, lab):
    """Contingency water container: a soft blue tank with a cap."""
    h = H * .9
    prism(m, "m_o_blue", [(-W / 2, h * .2), (-W * .42, 0), (W * .42, 0), (W / 2, h * .2), (W / 2, h * .8), (W * .42, h), (-W * .42, h), (-W / 2, h * .8)], -L / 2, L / 2)
    m.box(-W * .42, h, -L * .3, W * .42, h + .004, L * .1, "m_o_white")
    tile(m, lab, L * .36, 0, h + .007, -L * .1, up=True)
    m.cylinder(0, L * .3, .035, h, H, "m_o_white", n=10)
    for s in (-1, 1):
        tile(m, lab, h * .56, s * (W / 2 + .001) * .998, h / 2, 0)


def tank(m, W, H, L, lab, col):
    """High-pressure tank, lying in a cradle."""
    r = W / 2 - .001
    y = H / 2
    pipe(m, (0, y, -L * .36), (0, y, L * .34), r, "m_o_white", n=16)
    pipe(m, (0, y, -L * .1), (0, y, L * .1), r + .001, col, n=16)
    pipe(m, (0, y, -L * .45), (0, y, -L * .36), r * .8, "m_o_white", n=16)
    pipe(m, (0, y, L * .34), (0, y, L * .42), r * .8, "m_o_white", n=16)
    pipe(m, (0, y, L * .42), (0, y, L / 2), r * .22, "m_o_gold", n=8)
    pipe(m, (0, y, -L / 2), (0, y, -L * .45), r * .3, "m_o_dark", n=8)
    for z in (-L * .26, L * .24):
        m.box(-W * .46, 0, z - .02, W * .46, H * .16, z + .02, "m_o_dark")
    tile(m, lab, W * .4, 0, H, 0, up=True)


def canister(m, W, H, L, lab, col="m_o_white", band="m_o_red"):
    """Upright round canister, or a row of them when the pack is longer than it is wide."""
    n = max(1, int(L / W + .8))
    r = min(W, L / n) / 2 - .001
    m.box(-W / 2, 0, -L / 2, W / 2, .012, L / 2, "m_o_dark")
    for i in range(n):
        z = (i - (n - 1) / 2) * L / n
        m.cylinder(0, z, r, .012, H * .88, col, n=14, cap="m_o_grey")
        m.cylinder(0, z, r + .001, H * .3, H * .5, band, n=14)
        m.cylinder(0, z, r * .5, H * .88, H - .003, "m_o_dark", n=12)
        tile(m, lab, r * .68, 0, H, z, up=True)


def battery(m, W, H, L, lab):
    m.box(-W / 2, 0, -L / 2, W / 2, H * .84, L / 2, "m_o_dark")
    m.box(-W / 2 - .0, H * .6, -L / 2 - .0, W / 2 + .0, H * .7, L / 2 + .0, "m_o_yellow")
    for z, c in ((-L * .32, "m_o_grey"), (L * .32, "m_o_red")):
        m.box(-W * .12, H * .84, z - W * .12, W * .12, H, z + W * .12, c)
    tile(m, lab, min(W * .8, L * .36), 0, H * .84 + .003, 0, up=True)
    for s in (-1, 1):
        tile(m, lab, H * .5, s * (W / 2 + .001) * .998, H * .3, 0)


def machine(m, W, H, L, lab):
    """Spare unit in a carrying frame."""
    t = .016
    for x in (-W / 2, W / 2 - t):
        for z in (-L / 2, L / 2 - t):
            m.box(x, 0, z, x + t, H, z + t, "m_o_purple")
        for y in (0, H - t):
            m.box(x, y, -L / 2 + t, x + t, y + t, L / 2 - t, "m_o_purple")
    m.box(-W / 2 + t, .006, -L / 2 + .02, W / 2 - t, H * .82, L / 2 - .02, "m_o_white")
    m.cylinder(0, L * .2, min(W, L) * .16, H * .82, H - .01, "m_o_grey", n=10)
    for s in (-1, 1):
        tile(m, lab, min(H * .5, L * .4), s * (W / 2 - t + .003), H * .45, 0)
    tile(m, lab, min(W * .55, L * .36), 0, H * .82 + .003, -L * .16, up=True)


def coil(m, W, H, L, lab, col="m_o_orange"):
    """Coiled hoses, cables or straps on a tray."""
    m.box(-W / 2, 0, -L / 2, W / 2, H * .2, L / 2, "m_o_dark")
    r = H * .19
    for i, y in enumerate((.4, .75)):
        R = W / 2 - r - .004
        for s in (-1, 1):
            m.torus(0, H * y, s * (L / 2 - W / 2), R - i * .008, r, col if i else "m_o_grey", col if i else "m_o_grey", seg=12, side=6)
    tile(m, lab, W * .42, 0, H * .2 + .003, 0, up=True)


def filt(m, W, H, L, lab):
    t = .014
    m.box(-W / 2, 0, -L / 2, W / 2, H * .9, -L / 2 + t, "m_o_green")
    m.box(-W / 2, 0, L / 2 - t, W / 2, H * .9, L / 2, "m_o_green")
    m.box(-W / 2, 0, -L / 2 + t, -W / 2 + t, H * .9, L / 2 - t, "m_o_green")
    m.box(W / 2 - t, 0, -L / 2 + t, W / 2, H * .9, L / 2 - t, "m_o_green")
    m.box(-W / 2 + t, 0, -L / 2 + t, W / 2 - t, H * .8, L / 2 - t, "m_o_pleats", tile=.12)
    m.box(-W * .2, H * .8, -W * .2, W * .2, H - .003, W * .2, "m_o_green")
    tile(m, lab, W * .36, 0, H, 0, up=True)


def spool(m, W, H, L, lab):
    m.cylinder(0, 0, W / 2, 0, H * .14, "m_o_dark", n=16)
    m.cylinder(0, 0, W * .42, H * .14, H * .86, "m_o_purple", n=16)
    m.cylinder(0, 0, W / 2, H * .86, H - .003, "m_o_dark", n=16)
    tile(m, lab, W * .5, 0, H, 0, up=True)


def sheets(m, W, H, L, lab):
    cols = ("m_o_grey", "m_o_white", "m_o_cyan", "m_o_grey", "m_o_white")
    for i, c in enumerate(cols):
        e = .004 * (i % 2)
        m.box(-W / 2 + e, H * i / 5, -L / 2 + e, W / 2 - e, H * (i + 1) / 5 - .003, L / 2 - e, c)
    tile(m, lab, W * .5, 0, H, 0, up=True)


def cooler(m, W, H, L, lab):
    m.box(-W / 2 + .006, 0, -L / 2 + .006, W / 2 - .006, H * .74, L / 2 - .006, "m_o_white")
    m.box(-W / 2, H * .74, -L / 2, W / 2, H * .94, L / 2, "m_o_blue")
    m.box(-W * .3, H * .94, -.014, W * .3, H, .014, "m_o_white")
    for s in (-1, 1):
        tile(m, lab, min(H * .6, L * .5), s * (W / 2 - .003), H * .37, 0)
        tile(m, lab, min(W * .6, L * .3), 0, H * .94 + .003, s * L * .28, up=True)


def locker(m, W, H, L, lab):
    m.box(-W / 2, 0, -L / 2, W / 2, H - .003, L / 2 - .02, "m_o_white")
    m.box(-W / 2 + .02, .02, L / 2 - .02, W / 2 - .02, H - .02, L / 2 - .006, "m_o_blue")
    m.box(-W * .3, H * .42, L / 2 - .006, W * .3, H * .56, L / 2, "m_o_dark")
    labels(m, lab, W, H, L)


def suit(m, W, H, L, lab):
    """A spacesuit lying on its back on a padded tray, helmet first."""
    m.box(-W / 2, 0, -L / 2, W / 2, .05, L / 2, "m_o_dark")
    m.box(-W * .3, .05, -L * .02, W * .3, H * .36, L * .28, "m_o_grey")                              # backpack
    m.box(-W * .3, H * .36, -L * .06, W * .3, H * .8, L * .28, "m_o_cloth_white", tile=.2)           # chest
    m.box(-W * .14, H * .8, L * .06, W * .14, H * .92, L * .22, "m_o_grey")
    tile(m, lab, W * .2, 0, H * .92 + .003, L * .14, up=True)
    for s in (-1, 1):
        m.box(*sorted((s * W * .32, s * W * .48))[:1], H * .4, -L * .12, sorted((s * W * .32, s * W * .48))[1], H * .7, L * .26, "m_o_cloth_white", tile=.2)
        m.box(*sorted((s * W * .33, s * W * .47))[:1], H * .42, -L * .2, sorted((s * W * .33, s * W * .47))[1], H * .66, -L * .12, "m_o_purple")
        m.box(*sorted((s * W * .04, s * W * .27))[:1], H * .36, -L * .42, sorted((s * W * .04, s * W * .27))[1], H * .72, -L * .06, "m_o_cloth_white", tile=.2)
        m.box(*sorted((s * W * .03, s * W * .28))[:1], H * .3, -L * .49, sorted((s * W * .03, s * W * .28))[1], H * .86, -L * .42, "m_o_grey")
    pipe(m, (0, H * .3, L * .385), (0, H, L * .385), W * .19, "m_o_white", n=14, cap_mat="m_o_visor")
    m.box(-W * .13, H * .36, L * .27, W * .13, H * .7, L * .31, "m_o_grey")


def tool(kind):
    """Long hand tools on a thin foam tray, so they lie still."""
    def draw(m, W, H, L, lab):
        t = H * .3
        m.box(-W / 2, 0, -L / 2, W / 2, t, L / 2, "m_o_dark")
        r = min(.012, H * .3)
        y = t + r
        a, b = -L * .46, L * .46
        if kind == "tongs":
            for s in (-1, 1):
                strut(m, (s * W * .3, y, a), (s * W * .1, y, b), r, "m_o_grey")
            m.box(-W * .36, t, a, W * .36, H, a + .05, "m_o_red")
        else:
            pipe(m, (0, y, a), (0, y, b * .8), r, "m_o_grey", n=8)
            m.box(-r * 1.6, t, a, r * 1.6, H, a + L * .22, "m_o_red")
            z = b * .8
            if kind == "hammer":
                m.box(-W * .44, t, z, W * .44, H, z + L * .08, "m_o_grey")
            elif kind == "scoop":
                m.box(-W * .4, t, z - L * .12, W * .4, H, z + L * .08, "m_o_cyan")
            elif kind == "rake":
                m.box(-W * .46, t, z, W * .46, H * .7, z + .03, "m_o_grey")
                for i in range(7):
                    x = -W * .43 + i * W * .143
                    m.box(x - .006, t, z + .03, x + .006, H, b, "m_o_yellow")
            elif kind == "gnomon":
                m.box(-W * .3, t, z, W * .3, H, z + .03, "m_o_gold")
                for i, c in enumerate(("m_o_red", "m_o_blue", "m_o_green")):
                    m.box(-W * .34, t, (i - 1) * .05 - .02, W * .34, t + .012, (i - 1) * .05 + .02, c)
            else:
                m.box(-W * .2, t, z, W * .2, H, b, "m_o_purple")
        tile(m, lab, W * .4, W * .27, t + .003, -L * .12, up=True)
        m.box(-.001, H - .001, -.001, .001, H, .001, "m_o_dark")
    return draw


def roll(m, W, H, L, lab):
    """Rolled tool pouch."""
    pipe(m, (0, H / 2, -L / 2), (0, H / 2, L / 2), H / 2 - .001, "m_o_orange", n=12, cap_mat="m_o_dark")
    for z in (-L * .3, L * .3):
        pipe(m, (0, H / 2, z - .014), (0, H / 2, z + .014), H / 2, "m_o_black", n=12)
    m.box(-W / 2, 0, -L * .46, W / 2, .012, L * .46, "m_o_dark")
    tile(m, lab, H * .5, 0, H, 0, up=True)


def tubes(m, W, H, L, lab):
    for x in (-W / 4, W / 4):
        for y in (H / 4, H * .75):
            pipe(m, (x, y, -L / 2), (x, y, L / 2), W / 4 - .001, "m_o_grey", n=10, cap_mat="m_o_red")
    for z in (-L * .3, L * .3):
        m.box(-W / 2, 0, z - .012, W / 2, H - .003, z + .012, "m_o_dark")
    tile(m, lab, W * .7, 0, H, 0, up=True)


LOOK = {
    "FOOD": tote, "FOOD-09": carton, "FOOD-10": carton, "FOOD-11": carton, "FOOD-12": pouch, "FOOD-14": cooler,
    "WATER": water, "GAS": tank, "CLOTH": soft, "CLOTH-08": carton,
    "HYG": carton, "HYG-02": bag, "HYG-06": case, "HYG-08": pouch, "HYG-09": pouch, "HYG-10": soft, "HYG-11": soft,
    "CREW": bag, "CREW-03": case, "CREW-04": carton, "MED": pouch, "MED-05": case, "MED-06": case, "MED-07": cooler,
    "WASTE": carton, "WASTE-02": canister, "WASTE-04": pouch, "EMER-01": canister, "EMER-02": case,
    "EVA": case, "EVA-01": suit, "EVA-02": battery, "EVA-03": pouch, "EVA-04": pouch, "EVA-05": coil, "EVA-06": soft, "EVA-10": soft, "EVA-11": machine,
    "EVA-14": carton, "EVA-15": filt, "EVA-16": coil, "EVA-17": tool("hammer"), "EVA-18": tool("scoop"), "EVA-19": tool("tongs"), "EVA-20": tool("rake"),
    "EVA-21": tool("handle"), "EVA-22": tool("gnomon"), "EVA-23": carton, "EVA-24": bag,
    "MAINT": carton, "MAINT-01": filt, "MAINT-02": machine, "MAINT-03": machine, "MAINT-04": coil, "MAINT-05": case, "MAINT-06": coil, "MAINT-10": case,
    "MAINT-11": roll, "MAINT-12": case, "MAINT-13": case, "POWER": battery, "FAB-01": spool, "FAB-02": sheets,
    "SCI": case, "SCI-03": machine, "SCI-04": machine, "SCI-06": carton, "SCI-08": tote, "SCI-09": tubes, "SCI-10": pouch, "SCI-11": cooler, "SCI-12": cooler,
    "SCI-13": sheets, "COLD": locker,
}


def item(row):
    iid = row["Id"]
    fam = iid.split("-")[0]
    W, H, L = (float(row[k + "Cm"]) / 100 for k in ("Width", "Height", "Length"))
    if H * 100 > LAY_DOWN:
        H, L = L, H
        H, W = min(H, W), max(H, W)
    lab = "m_item_" + key(GROUP[row["Category"]])
    if row["Section"] == "Blue":
        lab = "m_item_cold"
    look = LOOK.get(iid, LOOK.get(fam))
    m = Model(iid)
    if look is tank:
        n2 = "Nitrogen" in row["Name"]
        tank(m, W, H, L, "m_item_nitrogen" if n2 else "m_item_oxygen", "m_o_purple" if n2 else "m_o_green")
    elif look is canister:
        canister(m, W, H, L, "m_item_co2" if fam == "EMER" else lab, band="m_o_red" if fam == "EMER" else "m_o_purple")
    elif look is soft:
        soft(m, W, H, L, lab, {"CLOTH": "m_o_cloth_yellow", "HYG": "m_o_cloth_white", "EVA": "m_o_cloth_grey"}[fam])
    else:
        look(m, W, H, L, "m_item_battery" if look is battery else lab)
    return m, (W, H, L)


# ------------------------------------------------------------------ truck. Origin: ground, middle of the rear doors. Rear = +Z (into the dock).

DECK, ROLL = 1.25, 1.27
TL, TW, TH = 16.15, 2.6, 4.1


def truck():
    m = Model("DeliveryTruck_Body")
    x, t = TW / 2, .06
    for s in (-1, 1):
        a, b = (0, -TL) if s > 0 else (-TL, 0)      # the picture reads left to right as seen from that side
        m.quad("m_t_side", [(s * x, DECK, b), (s * x, DECK, a), (s * x, TH, a), (s * x, TH, b)], (s, 0, 0), [(0, 0), (1, 0), (1, 1), (0, 1)])
        xi = s * (x - t)
        m.quad("m_o_white", [(xi, DECK, -TL + t), (xi, DECK, 0), (xi, TH - t, 0), (xi, TH - t, -TL + t)], (-s, 0, 0))
        m.box(*sorted((s * (x - t), s * x))[:1], DECK, 0, sorted((s * (x - t), s * x))[1], TH, .004, "m_o_grey")
        m.box(s * 1.12 - .1, .95, -.02, s * 1.12 + .1, 1.08, .02, "m_o_red")
        m.box(s * .56 - .02, TH - t - .03, -TL + .3, s * .56 + .02, TH - t, -.3, "m_t_glow")
    m.box(-x, TH - t, -TL, x, TH, 0, "m_o_white")
    m.box(-x, DECK, -TL, x, TH - t, -TL + t, "m_o_white")
    m.box(-x + .02, DECK - .14, -TL + .02, x - .02, DECK - .002, -.005, "m_o_dark")
    m.quad("m_t_deck", [(-x + t, DECK, -TL + t), (x - t, DECK, -TL + t), (x - t, DECK, 0), (-x + t, DECK, 0)], (0, 1, 0), [(0, 0), (5, 0), (5, 32), (0, 32)])
    for s in (-1, 1):                               # roller lane down the middle
        m.box(s * .47 - .02, DECK, -TL + .3, s * .47 + .02, DECK + .05, -.02, "m_o_yellow")
    for i in range(52):
        z = -.18 - i * .3
        m.box(-.45, DECK + .002, z - .03, .45, ROLL, z + .03, "m_o_grey")
    m.box(-.5, .95, -TL + .4, .5, DECK - .14, -.4, "m_o_dark")
    m.box(-1.1, .55, -.3, 1.1, .7, -.2, "m_o_dark")
    for z in (-1.4, -2.7, -14.0, -15.2):
        wheels(m, z, (-1.0, -.66, .66, 1.0))
    # tractor: cab-over in the brand purple
    f = -TL - .7
    m.box(-.45, .62, f - 2.2, .45, .9, -13.4, "m_o_dark")
    m.box(-1.2, .6, f - 2.3, 1.2, 1.35, f, "m_o_purple")
    prof = [(f, 1.35), (f, 3.5), (f - 1.75, 3.5), (f - 2.3, 2.6), (f - 2.3, 1.35)]
    for s in (-1, 1):
        for i in range(1, 4):
            m.tri("m_o_purple", [(s * 1.2, prof[0][1], prof[0][0]), (s * 1.2, prof[i][1], prof[i][0]), (s * 1.2, prof[i + 1][1], prof[i + 1][0])], (s, 0, 0))
        m.box(*sorted((s * 1.2, s * 1.206))[:1], 2.1, f - 1.7, sorted((s * 1.2, s * 1.206))[1], 2.95, f - .7, "m_o_visor")
        m.box(*sorted((s * 1.2, s * 1.21))[:1], 1.5, f - 2.25, sorted((s * 1.2, s * 1.21))[1], 1.62, f - .05, "m_o_green")
        m.box(*sorted((s * 1.24, s * 1.42))[:1], 2.1, f - 2.3, sorted((s * 1.24, s * 1.42))[1], 2.7, f - 2.2, "m_o_black")
        m.box(s * .9 - .16, .8, f - 2.33, s * .9 + .16, 1.0, f - 2.3, "m_t_glow")
    for i in range(1, 4):
        p, q = prof[i], prof[(i + 1) % 5]
        nm = _norm([0, -(q[0] - p[0]), (q[1] - p[1])])
        m.quad("m_o_purple", [(-1.2, p[1], p[0]), (1.2, p[1], p[0]), (1.2, q[1], q[0]), (-1.2, q[1], q[0])], tuple(nm))
    m.quad("m_o_purple", [(-1.2, 1.35, f), (1.2, 1.35, f), (1.2, 3.5, f), (-1.2, 3.5, f)], (0, 0, 1))
    n = _norm([0, .55, -.9])
    P = [(-1.05, 2.68, f - 2.25), (1.05, 2.68, f - 2.25), (1.05, 3.4, f - 1.81), (-1.05, 3.4, f - 1.81)]
    m.quad("m_o_visor", [(a + n[0] * .01, b + n[1] * .01, c + n[2] * .01) for a, b, c in P], tuple(n))
    m.box(-1.05, 2.0, f - 2.31, 1.05, 2.58, f - 2.3, "m_o_visor")
    m.box(-.7, 1.4, f - 2.32, .7, 1.85, f - 2.3, "m_o_black")
    m.box(-1.2, .42, f - 2.4, 1.2, .72, f - 2.25, "m_o_dark")
    wheels(m, f - 1.35, (-1.03, 1.03))
    return m


def wheels(m, z, xs):
    for x in xs:
        pipe(m, (x - .14, .5, z), (x + .14, .5, z), .5, "m_o_rubber", n=14, cap_mat="m_o_grey")
    m.box(-1.1, .45, z - .08, 1.1, .55, z + .08, "m_o_dark")


def door():
    """Roll-up rear door. Origin: its top edge, so scaling Y rolls it up."""
    m = Model("DeliveryTruck_Door")
    w, h = TW / 2 - .06, TH - .06 - DECK
    m.box(-w, -h, -.05, w, 0, -.01, "m_o_white", faces={"+z": None})
    m.quad("m_t_door", [(w, -h, -.01), (-w, -h, -.01), (-w, 0, -.01), (w, 0, -.01)], (0, 0, 1))
    return m


RAMP_Z, RAMP_Y = 1.17, .79         # where the ramp ends: just above the loader's belt


def ramp():
    """Roller slide from the truck bed down to the belt. Origin: the edge of the truck bed."""
    m = Model("DeliveryTruck_Ramp")
    dy = RAMP_Y - ROLL
    for s in (-1, 1):
        x0, x1 = sorted((s * .45, s * .5))
        for top, bot in ((.07, -.07),):
            A, B = [(0, bot), (0, top), (RAMP_Z, dy + top), (RAMP_Z, dy + bot)], (x0, x1)
            for x, n in ((x0, -1), (x1, 1)):
                m.quad("m_o_yellow", [(x, y, z) for z, y in A], (n, 0, 0))
            m.quad("m_o_yellow", [(x0, top, 0), (x1, top, 0), (x1, dy + top, RAMP_Z), (x0, dy + top, RAMP_Z)], (0, 1, .4))
            m.quad("m_o_yellow", [(x0, bot, 0), (x1, bot, 0), (x1, dy + bot, RAMP_Z), (x0, dy + bot, RAMP_Z)], (0, -1, -.4))
            m.quad("m_o_yellow", [(x0, dy + bot, RAMP_Z), (x1, dy + bot, RAMP_Z), (x1, dy + top, RAMP_Z), (x0, dy + top, RAMP_Z)], (0, 0, 1))
    n = 11
    for i in range(n):
        k = (i + .5) / n
        pipe(m, (-.45, dy * k - .026, RAMP_Z * k), (.45, dy * k - .026, RAMP_Z * k), .022, "m_o_grey", n=8, caps=False)
    return m


# ------------------------------------------------------------------ catalog

def write_mtl(folder, tex):
    with open(os.path.join(folder, core.MTL_NAME), "w") as fh:
        for mat, t in sorted(MATERIALS.items()):
            fh.write("newmtl %s\nKa 1 1 1\nKd 1 1 1\nKs 0 0 0\nmap_Kd %s/%s.png\n\n" % (mat, tex, t))


def main():
    rows = list(csv.DictReader(open(sys.argv[1], encoding="utf-8-sig")))
    for d in (ITEM_DIR, MODEL_DIR, TEX_DIR):
        shutil.rmtree(d, ignore_errors=True)
        os.makedirs(d)
    textures()
    solid("t_glow", (255, 250, 235))
    for r in rows:
        m, (W, H, L) = item(r)
        size = [m.hi[i] - m.lo[i] for i in range(3)]
        assert all(size[i] <= w + .0075 and size[i] >= w * .9 for i, w in enumerate((W, H, L))) and abs(m.lo[1]) < .002, (r["Id"], size, (W, H, L))
        m.write(os.path.join(ITEM_DIR, r["Id"] + ".obj"))
        r["Group"] = GROUP[r["Category"]]
        r["Price"], basis = prices.P[r["Id"]]
        r["PriceBasis"] = prices.BASIS[basis]
    for m in (truck(), door(), ramp()):
        m.write(os.path.join(MODEL_DIR, m.name + ".obj"))
    write_mtl(MODEL_DIR, "../Textures")
    write_mtl(ITEM_DIR, "../../Textures")
    keep = list(rows[0].keys())
    with open(DATA, "w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, keep, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    print(len(rows), "items, full quota costs ${:,}".format(sum(int(r["Qty"]) * r["Price"] for r in rows)))


if __name__ == "__main__":
    main()
