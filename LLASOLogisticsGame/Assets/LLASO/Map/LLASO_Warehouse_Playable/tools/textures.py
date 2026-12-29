"""Pixel textures for the warehouse pack."""
import math
import random

from core import *  # noqa: F401,F403
from core import MATERIALS, TEX_DIR  # noqa: F401
import core

ZONE = {"order": (30, 170, 190), "inspect": (255, 128, 20), "red": (222, 40, 44), "cold": (40, 80, 225),
        "pack": PURPLE, "out": (20, 170, 70)}
# floor tints: polished concrete washed with the zone colour
FLOOR = {"plain": (176, 180, 192), "order": (166, 194, 202), "inspect": (226, 196, 164), "red": (222, 172, 174),
         "cold": (168, 188, 232), "pack": (200, 180, 226), "spine": (150, 154, 168), "out": (170, 208, 182)}


def concrete(name, col, seed, joint=None):
    rnd = random.Random(seed)
    img = Image.new("RGB", (64, 64), col)
    noise(img, rnd, [tuple(max(0, c - 7) for c in col), tuple(min(255, c + 7) for c in col)], 420)
    d = ImageDraw.Draw(img)
    j = joint or tuple(int(c * 0.84) for c in col)
    d.line([(0, 0), (63, 0)], fill=j)
    d.line([(0, 0), (0, 63)], fill=j)
    save(img, name, 2)


def zone_sign(name, title, col, w=192, h=52):
    img = Image.new("RGB", (w, h), NAVY)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, w - 1, h - 1], outline=col, width=3)
    d.rectangle([3, h - 9, w - 4, h - 4], fill=col)
    ctext(d, (6, 4, w - 6, h - 10), title, 34, WHITE, shadow=False)
    save(img, name, 4)


def floor_text(name, text, bg, fg, w=128, h=32):
    img = Image.new("RGB", (w, h), bg)
    ctext(ImageDraw.Draw(img), (0, 0, w, h), text, h - 4, fg, shadow=False)
    save(img, name, 4)


def screen(name, title, draw=None, col=PURPLE, w=128, h=72):
    img = Image.new("RGB", (w, h), (6, 10, 28))
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, w - 1, 12], fill=col)
    ctext(d, (0, 0, w, 13), title, 10, WHITE, shadow=False)
    d.rectangle([0, 0, w - 1, h - 1], outline=(60, 90, 200))
    if draw:
        draw(d)
    save(img, name, 4)


def label_box(name, base, dark, icon=None, text=None, fg=WHITE):
    img = Image.new("RGB", (32, 32), base)
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, 31, 31], outline=dark)
    d.rectangle([0, 26, 31, 28], fill=dark)
    if icon:
        icon(d)
    if text:
        ctext(d, (2, 3, 30, 24), text, 12, fg, shadow=False)
    save(img, name, 4)


def make_textures():
    rnd = random.Random(11)
    for n, c in [("white", WHITE), ("black", (14, 14, 20)), ("purple", PURPLE), ("blue", BLUE), ("green", GREEN),
                 ("red", RED), ("navy", NAVY), ("steel_dark", (28, 32, 52)), ("chrome", (205, 212, 230)),
                 ("rubber", (24, 24, 28)), ("glow_white", (255, 255, 246)),
                 ("glow_amber", (255, 176, 20)), ("glow_green", (60, 255, 90)), ("glow_red", (255, 50, 50)),
                 ("glow_cyan", (120, 230, 255)), ("glow_blue", (90, 150, 255)), ("orange", ORANGE), ("galv", (168, 174, 186)),
                 ("cyan", CYAN), ("lightgrey", (205, 210, 222)), ("plate", (205, 212, 230)), ("foam", (56, 58, 72)),
                 ("glass", (150, 215, 240)), ("curtain_glass", (150, 200, 255)),
                 ("paint_white", (236, 238, 244)), ("paint_yellow", (250, 205, 30)), ("paint_green", (30, 200, 70)),
                 ("paint_red", ZONE["red"]), ("paint_cold", ZONE["cold"]), ("paint_orange", ZONE["inspect"]),
                 ("paint_purple", PURPLE), ("paint_cyan", ZONE["order"]),
                 # shell colours: same values as the team's Fac_* materials, so the outside keeps matching the facility
                 ("fac_white", (245, 247, 250)), ("fac_grey", (148, 156, 171)), ("fac_darkblue", (13, 31, 84)),
                 ("fac_purple", (97, 61, 168)), ("fac_lightblue", (158, 212, 247)), ("fac_green", (46, 199, 107)),
                 ("fac_darksteel", (77, 82, 94)), ("fac_roof", (224, 230, 237)), ("fac_concrete", (117, 122, 135)),
                 ("fac_yellow", (242, 199, 26)),
                 # Luma and Pippa, the plush people
                 ("plush_skin", (255, 228, 210)), ("plush_cream", (255, 250, 240)), ("plush_gold", (255, 208, 84)),
                 ("plush_peach", (255, 170, 160)), ("plush_lilac", (206, 186, 250)), ("plush_lilac_dark", (170, 146, 228)),
                 ("plush_caramel", (188, 122, 78)), ("plush_honey", (255, 204, 96)), ("plush_honey_dark", (236, 170, 70)),
                 ("plush_berry", (240, 104, 128)), ("plush_cocoa", (120, 74, 52))]:
        solid(n, c)
    for k, c in FLOOR.items():
        concrete("floor_" + k, c, len(k) * 7)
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
    save(hatch(32, 32, (10, 200, 30), (20, 20, 24), 8), "hazard_green")
    # insulated cold-room panel: white with a blue pinstripe and joints
    img = Image.new("RGB", (32, 32), (226, 234, 248))
    d = ImageDraw.Draw(img)
    d.line([(0, 0), (0, 31)], fill=(178, 192, 222))
    d.line([(16, 0), (16, 31)], fill=(206, 216, 238))
    save(img, "coldpanel")
    img = Image.new("RGB", (32, 32), (206, 214, 230))
    d = ImageDraw.Draw(img)
    for y in range(0, 32, 4):
        d.line([(0, y), (31, y)], fill=(150, 160, 186))
    save(img, "louvre")
    # belt: dark rubber with cross ribs and a direction chevron (u across, v along the travel direction)
    img = Image.new("RGB", (32, 32), (44, 46, 56))
    d = ImageDraw.Draw(img)
    for y in range(0, 32, 8):
        d.line([(0, y), (31, y)], fill=(30, 31, 40))
    for k in range(5):
        d.point((11 + k, 20 - k), fill=(120, 126, 150))
        d.point((20 - k, 20 - k), fill=(120, 126, 150))
        d.point((11 + k, 21 - k), fill=(120, 126, 150))
        d.point((20 - k, 21 - k), fill=(120, 126, 150))
    save(img, "belt", 2)
    img = Image.new("RGB", (16, 16), (70, 76, 104))
    d = ImageDraw.Draw(img)
    for y in range(0, 16, 4):
        for x in range((y // 4) % 2 * 2, 16, 4):
            d.line([(x, y), (x + 1, y + 1)], fill=(130, 138, 170))
    save(img, "deck", 2)
    # wire mesh shelf deck (opaque look)
    img = Image.new("RGB", (16, 16), (92, 98, 122))
    d = ImageDraw.Draw(img)
    for k in range(0, 16, 4):
        d.line([(k, 0), (k, 15)], fill=(160, 168, 190))
        d.line([(0, k), (15, k)], fill=(160, 168, 190))
    save(img, "mesh", 2)
    for nm, c in (("bin_red", (214, 60, 62)), ("bin_blue", (60, 100, 226)), ("bin_grey", (120, 126, 146))):
        img = Image.new("RGB", (16, 16), c)
        d = ImageDraw.Draw(img)
        d.rectangle([3, 5, 12, 10], fill=(240, 242, 250))
        d.line([(4, 7), (10, 7)], fill=(60, 60, 80))
        d.line([(4, 9), (8, 9)], fill=(60, 60, 80))
        save(img, nm, 2)
    img = Image.new("RGB", (32, 32), (196, 150, 96))
    ImageDraw.Draw(img).rectangle([0, 14, 31, 17], fill=(170, 126, 80))
    save(img, "box")
    img = Image.new("RGB", (16, 16), WOOD)
    d = ImageDraw.Draw(img)
    for y in (3, 8, 12):
        d.line([(0, y), (15, y)], fill=(140, 96, 50))
    save(img, "wood", 2)
    make_supply_textures()
    make_signs()


def make_supply_textures():
    def drop(d):
        d.polygon([(16, 4), (22, 14), (10, 14)], fill=WHITE)
        d.ellipse([9, 9, 23, 22], fill=WHITE)

    def cross(d):
        d.rectangle([13, 5, 18, 22], fill=(20, 160, 80))
        d.rectangle([7, 11, 24, 16], fill=(20, 160, 80))

    def bolt(d):
        d.polygon([(18, 3), (9, 15), (15, 15), (13, 23), (23, 11), (17, 11)], fill=(250, 210, 40))

    def flake(d):
        for a, b in (((16, 4), (16, 22)), ((8, 8), (24, 18)), ((24, 8), (8, 18))):
            d.line([a, b], fill=WHITE, width=2)

    def wrench(d):
        d.line([(9, 20), (21, 8)], fill=WHITE, width=4)
        d.ellipse([18, 3, 26, 11], fill=WHITE)
        d.rectangle([22, 3, 26, 7], fill=(236, 120, 30))

    def shirt(d):
        d.polygon([(10, 5), (22, 5), (27, 10), (23, 13), (21, 11), (21, 22), (11, 22), (11, 11), (9, 13), (5, 10)], fill=WHITE)

    def fork(d):
        d.rectangle([9, 5, 10, 22], fill=WHITE)
        d.rectangle([7, 5, 12, 11], outline=WHITE)
        d.rectangle([19, 5, 22, 13], fill=WHITE)
        d.rectangle([20, 13, 21, 22], fill=WHITE)

    label_box("sup_water", (52, 140, 230), (30, 96, 180), drop)
    label_box("sup_food", (230, 140, 52), (176, 98, 30), fork)
    label_box("sup_medical", (240, 244, 250), (170, 190, 200), cross)
    label_box("sup_battery", (50, 54, 72), (28, 30, 44), bolt)
    label_box("sup_samples", (60, 170, 190), (30, 120, 140), flake)
    label_box("sup_tools", (236, 120, 30), (170, 80, 16), wrench)
    label_box("sup_clothing", (200, 172, 50), (150, 126, 30), shirt)
    label_box("sup_oxygen", (140, 114, 230), (96, 74, 180), text="O2")
    label_box("sup_filter", (226, 60, 60), (160, 34, 36), text="CO2")


def make_signs():
    Z = ZONE
    for nm, title, k in (("order", "ORDER", "order"), ("inspect", "INSPECT", "inspect"), ("store", "STORE", "red"), ("coldstore", "COLD STORE", "cold"),
                         ("pack", "PACK", "pack"), ("out", "READY TO LOAD", "out"), ("ctb", "CTB SUPPLY", "pack")):
        zone_sign("sign_" + nm, title, Z[k])
    zone_sign("sign_hall", "MAIN FACILITY", Z["out"], w=192, h=44)
    for n in range(1, 5):
        img = Image.new("RGB", (64, 32), NAVY)
        d = ImageDraw.Draw(img)
        d.rectangle([0, 0, 63, 31], outline=Z["order"], width=2)
        ctext(d, (0, 0, 64, 32), "DOCK %d" % n, 14, WHITE, shadow=False)
        save(img, "dock%d" % n, 4)
    sign_tex("sign_fragile", "FRAGILE", Z["red"], WHITE, 128, 32, border=WHITE)
    sign_tex("sign_reject", "PROBLEM ITEMS", Z["inspect"], (20, 20, 24), 128, 28, border=(20, 20, 24))
    sign_tex("sign_crane", "CRANE OVERHEAD", YELLOW, (20, 20, 24), 128, 28, border=(20, 20, 24))
    sign_tex("sign_exit", "EXIT", (20, 150, 60), WHITE, 64, 24)
    sign_tex("sign_seal", "SEAL CHECK", Z["pack"], WHITE, 96, 24, border=WHITE)
    sign_tex("sign_bulk", "BIG CTB", Z["pack"], WHITE, 96, 24, border=WHITE)
    for k, c in (("ORDER", "order"), ("INSPECT", "inspect"), ("STORE", "red"), ("STORE", "cold"), ("PACK", "pack")):
        nm = "ftext_" + (k.lower() if k != "STORE" else "store_" + c)
        floor_text(nm, "COLD" if c == "cold" else k, FLOOR[c], ZONE[c])
    floor_text("ftext_load", "LOAD", FLOOR["out"], ZONE["out"])
    floor_text("ftext_bob", "BOB", FLOOR["spine"], (255, 214, 40))
    floor_text("ftext_robots", "ROBOTS", FLOOR["spine"], (236, 238, 244))
    img = Image.new("RGB", (32, 32), FLOOR["spine"])
    d = ImageDraw.Draw(img)
    d.polygon([(16, 3), (27, 15), (20, 15), (20, 28), (12, 28), (12, 15), (5, 15)], fill=(236, 238, 244))
    save(img, "ftext_arrow", 4)

    # ---- wall mural: a quiet night on the Moon
    W, H = 256, 64
    img = Image.new("RGB", (W, H), (8, 10, 30))
    d = ImageDraw.Draw(img)
    rnd = random.Random(5)
    for _ in range(90):
        d.point((rnd.randrange(W), rnd.randrange(44)), fill=rnd.choice([(255, 255, 255), (150, 170, 230), (110, 120, 170)]))
    d.ellipse([196, 6, 224, 34], fill=(40, 110, 220))
    d.ellipse([200, 11, 211, 20], fill=(60, 180, 90))
    d.ellipse([209, 20, 219, 29], fill=(60, 180, 90))
    d.line([(203, 9), (214, 9)], fill=WHITE)
    d.polygon([(0, 64)] + [(x, 48 + int(5 * math.sin(x / 17) + 3 * math.sin(x / 7))) for x in range(0, W + 1, 4)] + [(W, 64)], fill=(150, 156, 176))
    for x, y, r in ((30, 58, 7), (86, 60, 5), (150, 57, 8), (226, 59, 6)):
        d.ellipse([x - r, y - 2, x + r, y + 2], fill=(112, 118, 140))
    for x, c in ((104, PURPLE), (113, BLUE), (122, GREEN)):          # three cargo pods
        d.rectangle([x, 45, x + 7, 52], fill=(40, 46, 70), outline=c)
    d.rectangle([56, 36, 72, 50], fill=(210, 216, 232))                # habitat
    d.pieslice([56, 28, 72, 44], 180, 360, fill=(230, 235, 246))
    d.rectangle([61, 41, 66, 50], fill=PURPLE)
    save(img, "mural_moon", 4)

    # ---- screens (frame only where the team will write live text)
    def cols(d):
        for i, c in enumerate(("order", "inspect", "red", "pack")):
            x = 3 + i * 63
            d.rectangle([x, 16, x + 60, 27], fill=Z[c])
            ctext(d, (x, 16, x + 61, 28), ("ORDERED", "INSPECTED", "STORED", "PACKED")[i], 9, WHITE, shadow=False)
            d.rectangle([x, 28, x + 60, 91], outline=Z[c])
    screen("scr_board", "WAREHOUSE STATUS", cols, w=256, h=96)
    screen("scr_order", "INCOMING ORDER", col=Z["order"])
    screen("scr_inspect", "INSPECTION LOG", col=(200, 96, 10))
    screen("scr_temp", "COLD ROOM", lambda d: ctext(d, (0, 14, 128, 70), "-20 C", 34, (120, 230, 255), shadow=False), col=Z["cold"])

    def sizes(d):
        for i, (t, w_, h_) in enumerate((("0.5", 7, 6), ("1.0", 12, 7), ("2.0", 12, 14), ("3.0", 17, 14), ("4.0", 19, 15), ("6.0", 19, 24))):
            x = 3 + i * 21
            d.rectangle([x, 50 - h_, x + w_, 50], fill=(80, 88, 110), outline=(150, 100, 240))
            ctext(d, (x - 2, 54, x + 20, 68), t, 9, WHITE, shadow=False)
    screen("scr_ctb", "CTB SIZES", sizes)
    # ---- plush faces: big shiny eyes low on the face, blush, a tiny smile
    for nm, iris, light, happy in (("a", (150, 84, 190), (222, 160, 246), False), ("b", (128, 76, 48), (222, 150, 92), True)):
        img = Image.new("RGB", (64, 56), (255, 228, 210))
        d = ImageDraw.Draw(img)
        for cx in (18, 45):
            d.ellipse([cx - 7, 21, cx + 7, 39], fill=(64, 38, 58))
            d.ellipse([cx - 5, 24, cx + 5, 38], fill=iris)
            d.ellipse([cx - 4, 31, cx + 4, 37], fill=light)
            d.ellipse([cx - 5, 23, cx - 1, 28], fill=WHITE)
            d.ellipse([cx + 2, 32, cx + 4, 34], fill=WHITE)
            s = -1 if cx < 32 else 1
            d.line([(cx + s * 6, 23), (cx + s * 9, 20)], fill=(64, 38, 58), width=2)
            d.ellipse([cx + s * 4 - 5, 40, cx + s * 4 + 5, 44], fill=(255, 172, 172))
        if happy:
            d.pieslice([27, 38, 36, 47], 0, 180, fill=(214, 88, 96))
        else:
            d.arc([26, 38, 31, 43], 0, 180, fill=(170, 76, 92), width=1)
            d.arc([31, 38, 36, 43], 0, 180, fill=(170, 76, 92), width=1)
        save(img, "plush_face_" + nm, 4)
