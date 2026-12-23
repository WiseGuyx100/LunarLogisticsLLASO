"""Pixel textures for the robot hangar pack."""
import math
import random

from core import *  # noqa: F401,F403
import core

SRC = os.path.join(core.HERE, "src")
INK = (6, 10, 28)
SKY = (8, 10, 30)
SKIN = (255, 228, 210)
LILAC = (190, 120, 255)
# robot -> (colour, glow material)
CREW = {"DELTA": (GREEN, "m_glow_green"), "CHARLIE": (LILAC, "m_glow_purple"), "ECHO": (CYAN, "m_glow_cyan"),
        "HOTEL": ((90, 150, 255), "m_glow_blue"), "FOXTROT": (AMBER, "m_glow_amber")}


def canvas(w, h, bg=INK):
    img = Image.new("RGB", (w, h), bg)
    return img, ImageDraw.Draw(img)


def stars(d, x0, y0, x1, y1, n, rnd):
    for _ in range(n):
        d.point((rnd.randrange(x0, x1), rnd.randrange(y0, y1)), fill=rnd.choice([(255, 255, 255), (150, 170, 230), (110, 120, 170), (200, 170, 255)]))


def moon(d, cx, cy, r, base=(206, 210, 224)):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=base)
    for a, b, k in ((-.4, -.3, .22), (.3, .1, .28), (-.1, .5, .18), (.45, -.45, .13), (-.55, .25, .12)):
        x, y, q = cx + a * r, cy + b * r, k * r
        d.ellipse([x - q, y - q, x + q, y + q], fill=tuple(int(c * .86) for c in base))


def earth(d, cx, cy, r):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(40, 110, 220))
    for a, b, p, q in ((-.45, -.35, .38, .3), (.3, .25, .36, .42), (-.2, .45, .2, .25), (.45, -.45, .22, .2)):
        d.ellipse([cx + (a - p) * r * .9, cy + (b - q) * r * .9, cx + (a + p) * r * .9, cy + (b + q) * r * .9], fill=(60, 180, 90))
    d.line([(cx - r * .55, cy - r * .1), (cx + r * .1, cy - r * .1)], fill=WHITE, width=max(1, int(r / 9)))
    d.line([(cx - r * .1, cy + r * .62), (cx + r * .4, cy + r * .62)], fill=WHITE, width=max(1, int(r / 9)))


def rocket(d, x, y, s, flame=0):
    """Nose at (x, y), s = body half width."""
    d.polygon([(x, y), (x + s, y + 2.2 * s), (x - s, y + 2.2 * s)], fill=PURPLE)
    d.rectangle([x - s, y + 2.2 * s, x + s, y + 8 * s], fill=(236, 240, 250))
    d.rectangle([x - s, y + 4.4 * s, x + s, y + 5.1 * s], fill=BLUE)
    d.ellipse([x - s * .5, y + 2.8 * s, x + s * .5, y + 3.8 * s], fill=(60, 180, 240))
    d.polygon([(x - s, y + 6 * s), (x - 2.1 * s, y + 8.6 * s), (x - s, y + 8 * s)], fill=PURPLE)
    d.polygon([(x + s, y + 6 * s), (x + 2.1 * s, y + 8.6 * s), (x + s, y + 8 * s)], fill=PURPLE)
    if flame:
        d.polygon([(x - s * .8, y + 8 * s), (x + s * .8, y + 8 * s), (x, y + (8 + flame) * s)], fill=(255, 170, 40))
        d.polygon([(x - s * .4, y + 8 * s), (x + s * .4, y + 8 * s), (x, y + (8 + flame * .6) * s)], fill=(255, 244, 170))


def ridge(d, w, h, y, col, a=5, seed=0):
    d.polygon([(0, h)] + [(x, y + int(a * math.sin(x / 17 + seed) + a * .6 * math.sin(x / 7 + seed))) for x in range(0, w + 4, 4)] + [(w + 4, h)], fill=col)


def robot_icon(d, x, y, name, c, s=1.0):
    """Little cartoon of each robot, about 20 x 26 units, top left at (x, y)."""
    R = lambda a, b, p, q, f: d.rectangle([x + a * s, y + b * s, x + p * s, y + q * s], fill=f)
    W, K, G = (232, 236, 248), (30, 34, 54), (150, 158, 180)

    def eyes(cx, cy, k=1.5):
        for e in (-3.2, 3.2):
            d.ellipse([x + (cx + e - k) * s, y + (cy - k) * s, x + (cx + e + k) * s, y + (cy + k) * s], fill=c)
    if name == "ALPHA":
        R(1, 4, 19, 22, K); R(6, 11, 14, 22, G); R(4, 0, 16, 4, G); eyes(10, 7.5); R(0, 20, 20, 22, c)
    elif name == "BRAVO":
        R(3, 2, 17, 24, W); R(5, 5, 15, 12, K); eyes(10, 8.5); R(3, 15, 17, 17, c); R(1, 24, 19, 26, K)
    elif name == "CHARLIE":
        R(5, 2, 15, 9, W); R(6, 4, 14, 8, K); eyes(10, 6, 1.2); R(9, 9, 11, 14, G); R(3, 14, 17, 21, W); R(3, 17, 17, 18, c)
        for a in (5, 15):
            d.ellipse([x + (a - 3) * s, y + 19 * s, x + (a + 3) * s, y + 25 * s], fill=K)
    elif name == "DELTA":
        R(1, 15, 19, 22, W); R(4, 17, 16, 20, K); eyes(10, 18.5, 1.2); R(1, 13, 19, 15, c); R(3, 22, 17, 24, K)
    elif name == "ECHO":
        R(1, 8, 19, 21, W); R(4, 11, 16, 16, K); eyes(10, 13.5, 1.4); R(0, 6, 20, 8, c)
        for a in (5, 15):
            d.ellipse([x + (a - 3) * s, y + 19 * s, x + (a + 3) * s, y + 25 * s], fill=K)
    elif name == "FOXTROT":
        R(5, 3, 17, 21, W); R(7, 6, 15, 12, K); eyes(11, 9, 1.4); R(1, 0, 3, 24, c); R(-2, 22, 5, 24, G); R(5, 15, 17, 17, c)
        for a in (8, 15):
            d.ellipse([x + (a - 3) * s, y + 19 * s, x + (a + 3) * s, y + 25 * s], fill=K)
    elif name == "GOLF":
        R(0, 0, 20, 3, c); R(8, 3, 12, 7, G); d.line([(x + 10 * s, y + 7 * s), (x + 4 * s, y + 14 * s), (x + 11 * s, y + 20 * s)], fill=W, width=max(2, int(3 * s)))
        R(7, 19, 15, 24, K); eyes(11, 21.5, 1)
    elif name == "HOTEL":
        R(5, 1, 15, 8, W); R(6, 3, 14, 7, K); eyes(10, 5, 1.2); R(4, 9, 16, 19, W); R(4, 13, 16, 14, c); R(0, 10, 3, 18, G); R(17, 10, 20, 18, G); R(2, 20, 18, 24, K)
    else:
        R(0, 0, 20, 4, c); R(4, 4, 16, 11, W); R(5, 5, 15, 10, K); eyes(10, 7.5, 1.4); R(9, 11, 11, 19, G)
        d.arc([x + 6 * s, y + 16 * s, x + 14 * s, y + 25 * s], 300, 200, fill=W, width=max(1, int(2 * s)))



def sign(name, text, w, h, bg=NAVY, fg=WHITE, border=PURPLE, size=30, scale=4):
    img, d = canvas(w, h, bg)
    if border:
        d.rectangle([0, 0, w - 1, h - 1], outline=border, width=2)
    ctext(d, (4, 1, w - 4, h - 1), text, size, fg, shadow=False)
    save(img, name, scale)


def dim(c, k):
    return tuple(int(v * k) for v in c)


def battery(d, x, y, w, h, c, level=1.0, cells=5):
    d.rectangle([x, y, x + w, y + h], outline=c, width=2)
    d.rectangle([x + w + 1, y + h * .3, x + w + 3, y + h * .7], fill=c)
    s = (w - 6) / cells
    for i in range(int(round(cells * level))):
        d.rectangle([x + 4 + i * s, y + 4, x + 2 + (i + 1) * s, y + h - 4], fill=c)


def bolt(d, x, y, s, c):
    d.polygon([(x + 5 * s, y), (x, y + 7 * s), (x + 4 * s, y + 7 * s), (x + 2 * s, y + 13 * s), (x + 9 * s, y + 5 * s), (x + 5 * s, y + 5 * s), (x + 8 * s, y)], fill=c)


# what each upgrade module looks like on its little screen: (key, name)
MODULES = [("battery", "BATTERY"), ("motor", "MOTOR"), ("eye", "VISION"), ("grip", "GRIPPER"), ("armor", "ARMOR"),
           ("antenna", "SIGNAL"), ("lamp", "LIGHTS"), ("chip", "BRAIN"), ("thruster", "BOOST"), ("cooler", "COOLING")]
PAINTS = [("purple", PURPLE), ("blue", BLUE), ("green", GREEN), ("cyan", CYAN), ("orange", ORANGE), ("yellow", YELLOW), ("pink", (255, 130, 180)), ("white", WHITE)]


def make_textures():
    rnd = random.Random(8)
    for n, c in [("white", WHITE), ("black", (14, 14, 20)), ("purple", PURPLE), ("blue", BLUE), ("green", GREEN), ("red", RED), ("navy", NAVY), ("pink", (255, 130, 180)),
                 ("steel_dark", (28, 32, 52)), ("steel", (92, 100, 128)), ("chrome", (205, 212, 230)), ("lightgrey", (205, 210, 222)), ("cyan", CYAN), ("copper", (224, 140, 80)),
                 ("gold", (222, 180, 70)), ("rubber", (24, 24, 28)), ("cream", (250, 244, 232)), ("orange", ORANGE), ("yellow", YELLOW),
                 ("glow_white", (255, 255, 246)), ("glow_purple", (176, 100, 255)), ("glow_green", (60, 255, 90)), ("glow_amber", (255, 190, 60)),
                 ("glow_cyan", (120, 230, 255)), ("glow_blue", (90, 150, 255)), ("glow_red", (255, 60, 60)), ("glow_holo", (110, 240, 255)),
                 ("glass", (150, 215, 240)), ("coffee", (70, 40, 26)), ("visor", (255, 190, 70)),
                 ("plush_skin", SKIN), ("plush_cream", (255, 250, 240)), ("plush_gold", (255, 208, 84)), ("plush_lavender", (206, 182, 246)),
                 ("plush_denim", (116, 150, 214)), ("plush_denim_dark", (90, 122, 190)), ("plush_berry", (240, 104, 128))]:
        solid(n, c)
    save(Image.open(os.path.join(SRC, "tex_logo.png")).convert("RGB"), "logo", 1)
    for nm, a, b in (("fabric_purple", (110, 50, 176), (96, 42, 156)), ("fabric_dark", (38, 42, 66), (32, 35, 56))):
        img, d = canvas(16, 16, a)
        for y in range(16):
            for x in range((y % 2) * 2, 16, 4):
                d.point((x, y), fill=b)
        save(img, nm, 2)
    img, d = canvas(32, 32, (188, 142, 92))
    for y in range(0, 32, 8):
        d.line([(0, y), (31, y)], fill=(150, 108, 64))
        for _ in range(4):
            x = rnd.randrange(26)
            d.line([(x, y + 2 + rnd.randrange(5)), (x + 5, y + 2 + rnd.randrange(5))], fill=(172, 126, 78))
    save(img, "wood", 2)
    img, d = canvas(16, 16, (44, 150, 64))
    noise(img, rnd, [(30, 120, 50), (90, 200, 90), (60, 176, 76)], 70)
    save(img, "leaf", 2)
    img, d = canvas(16, 16, (80, 54, 40))
    noise(img, rnd, [(60, 40, 30), (104, 72, 52)], 50)
    save(img, "soil", 2)
    img, d = canvas(16, 16, (66, 72, 100))                 # tread plate
    for y in range(0, 16, 4):
        for x in range((y // 4) % 2 * 2, 16, 4):
            d.line([(x, y), (x + 1, y + 1)], fill=(112, 120, 152))
    save(img, "tread", 2)
    img, d = canvas(16, 16, (40, 46, 70))                  # floor of the bays
    noise(img, rnd, [(46, 52, 78), (36, 42, 64)], 60)
    d.line([(0, 0), (15, 0)], fill=(54, 62, 92)); d.line([(0, 0), (0, 15)], fill=(54, 62, 92))
    save(img, "baytile", 2)
    img, d = canvas(16, 16, (70, 76, 96))                  # paint booth grating
    for y in range(1, 16, 4):
        for x in range(1, 16, 4):
            d.rectangle([x, y, x + 1, y + 1], fill=(20, 22, 32))
    save(img, "grating", 2)
    save(hatch(32, 32, YELLOW, (24, 24, 28), 8), "hazard")
    save(hatch(32, 32, (150, 80, 230), (24, 24, 40), 8), "hazard_purple")
    img, d = canvas(32, 32, (24, 26, 34))
    for y in range(4, 32, 9):
        d.rectangle([2, y, 29, y + 6], fill=(50, 54, 70))
        for x in range(4, 28, 4):
            d.rectangle([x, y + 1, x + 2, y + 4], fill=(180, 186, 204))
    save(img, "keyboard", 2)
    img, d = canvas(16, 16, (52, 58, 84))                  # pegboard
    for y in range(2, 16, 4):
        for x in range(2, 16, 4):
            d.point((x, y), fill=(20, 24, 40))
    save(img, "pegboard", 2)
    img, d = canvas(24, 48, (110, 60, 180))                # tool chest drawers
    for y in range(2, 48, 9):
        d.rectangle([2, y, 21, y + 6], fill=(130, 76, 204), outline=(80, 40, 140))
        d.line([(7, y + 2), (16, y + 2)], fill=(226, 230, 244))
    save(img, "drawers", 3)
    img, d = canvas(16, 16, (30, 32, 40))                  # wheel tread
    for y in range(0, 16, 4):
        d.line([(0, y), (15, y)], fill=(58, 60, 72), width=2)
    save(img, "tire", 2)
    img, d = canvas(24, 24, (40, 44, 60))                  # vents
    for y in range(3, 24, 5):
        d.line([(3, y), (20, y)], fill=(14, 16, 26), width=2)
    save(img, "vent", 2)

    # ---- bays: floor picture with the name at the front, header sign, charger screen, a poster each
    for n, (c, _) in CREW.items():
        big = n == "FOXTROT"
        W_, H_ = (96, 160) if big else (96, 104)
        img, d = canvas(W_, H_, (40, 46, 70))
        noise(img, rnd, [(46, 52, 78), (36, 42, 64)], 900)
        d.rectangle([1, 1, W_ - 2, H_ - 2], outline=c, width=3)
        for k in range(2 if not big else 5):               # arrows pointing into the bay
            y = 14 + k * 20
            d.line([(W_ / 2 - 12, y + 10), (W_ / 2, y), (W_ / 2 + 12, y + 10)], fill=dim(c, .75), width=4)
        d.rectangle([4, H_ - 30, W_ - 5, H_ - 5], fill=c)
        ctext(d, (6, H_ - 30, W_ - 6, H_ - 5), n, 24, INK, shadow=False)
        save(img, "floor_" + n.lower(), 4)
        img, d = canvas(160, 40, NAVY)
        d.rectangle([0, 0, 159, 39], outline=c, width=2)
        d.rectangle([3, 3, 36, 36], fill=(24, 30, 60))
        robot_icon(d, 10, 6, n, c, 1.0)
        ctext(d, (40, 2, 158, 38), n, 30, WHITE, shadow=False)
        save(img, "sign_" + n.lower(), 4)
        img, d = canvas(64, 80, INK)
        d.rectangle([0, 0, 63, 13], fill=dim(c, .8))
        ctext(d, (0, 2, 64, 13), n, 9, INK, shadow=False)
        robot_icon(d, 17, 15, n, c, 1.45)
        battery(d, 9, 58, 42, 16, c)
        for x in range(2, 64, 6):
            d.point((x, 54), fill=(70, 84, 130))
        save(img, "scr_" + n.lower(), 4)
    for n in CREW:                                         # one poster per robot, a joke about the job
        c = CREW[n][0]
        img, d = canvas(48, 64, SKY)
        if n == "DELTA":
            for y in range(6, 60, 9):
                d.line([(2, y), (rnd.randrange(8, 20), y)], fill=CYAN)
            robot_icon(d, 16, 16, n, c, 1.3)
            for y in range(3):
                for x in range(12):
                    d.rectangle([x * 4, 50 + y * 3, x * 4 + 3, 52 + y * 3], fill=WHITE if (x + y) % 2 else (20, 20, 26))
        elif n == "CHARLIE":
            d.rectangle([0, 0, 47, 63], fill=(60, 40, 100))
            d.ellipse([8, 8, 38, 38], fill=(170, 220, 250), outline=(230, 234, 246), width=3)
            d.line([(34, 35), (43, 50)], fill=(222, 180, 70), width=5)
            robot_icon(d, 14, 12, n, c, .85)
            d.line([(6, 55), (30, 55)], fill=c, width=2)
        elif n == "ECHO":
            d.rectangle([0, 0, 47, 63], fill=(20, 60, 96))
            for i, (w, q) in enumerate(((30, BLUE), (24, WHITE), (18, PURPLE), (12, GREEN), (7, YELLOW))):
                d.rectangle([24 - w / 2, 34 - i * 7, 24 + w / 2, 39 - i * 7], fill=q, outline=INK)
            robot_icon(d, 12, 34, n, c, 1.15)
        elif n == "HOTEL":
            d.rectangle([0, 0, 47, 63], fill=(24, 36, 84))
            robot_icon(d, 11, 24, n, c, 1.3)
            d.line([(6, 20), (18, 8)], fill=CHR, width=3); d.ellipse([15, 3, 23, 11], outline=CHR, width=3)
            d.line([(42, 20), (32, 8)], fill=ORANGE, width=4); d.line([(32, 8), (28, 4)], fill=CHR, width=2)
        else:
            img, d = canvas(96, 128, (255, 190, 40))
            d.rectangle([4, 4, 91, 123], outline=INK, width=4)
            robot_icon(d, 25, 46, n, PURPLE, 2.4)
            ctext(d, (8, 10, 88, 42), "WIDE LOAD", 20, INK, shadow=False)
        d.rectangle([0, 0, img.width - 1, img.height - 1], outline=dim(c, .6))
        save(img, "poster_" + n.lower(), 192 // img.width)

    # ---- the big crew screens
    img, d = canvas(300, 120, INK)
    d.rectangle([0, 0, 299, 17], fill=PURPLE)
    ctext(d, (0, 2, 300, 16), "ROBOT CREW", 12, WHITE, shadow=False)
    for i, (n, (c, _)) in enumerate(CREW.items()):
        x = 5 + i * 59
        d.rectangle([x, 20, x + 54, 115], fill=(18, 24, 54), outline=dim(c, .7))
        robot_icon(d, x + 13, 28, n, c, 1.4)
        ctext(d, (x, 68, x + 55, 82), n, 11, WHITE, shadow=False)
        battery(d, x + 8, 88, 34, 14, c)
        d.ellipse([x + 46, 24, x + 50, 28], fill=GREEN)
    save(img, "scr_crew", 4)
    img, d = canvas(100, 120, INK)                          # hangar map
    ctext(d, (0, 2, 100, 15), "HANGAR", 11, CYAN, shadow=False)
    d.rectangle([22, 16, 80, 115], outline=(110, 130, 200), width=2)      # as seen from above, main hall on the left
    d.rectangle([20, 53, 24, 77], fill=INK)
    for k, n in enumerate(("HOTEL", "ECHO", "CHARLIE", "DELTA")):
        d.rectangle([66, 19 + k * 8, 77, 24 + k * 8], fill=CREW[n][0])
    d.rectangle([30, 20, 46, 45], fill=AMBER)
    d.rectangle([30, 83, 46, 109], outline=AMBER, width=2)
    d.ellipse([54, 83, 72, 101], outline=CYAN, width=2)
    d.rectangle([54, 105, 77, 113], outline=(255, 130, 180), width=2)
    d.line([(12, 65), (76, 65)], fill=(70, 84, 130))
    save(img, "scr_map", 4)
    img, d = canvas(100, 120, INK)                          # power use
    ctext(d, (0, 3, 100, 16), "POWER", 11, GREEN, shadow=False)
    bolt(d, 40, 18, 2, YELLOW)
    y0 = 90
    for i in range(12):
        q = 14 + int(12 * math.sin(i * .8) + 10 * rnd.random())
        d.rectangle([8 + i * 7, 112 - q, 12 + i * 7, 112], fill=GREEN if i % 3 else CYAN)
    d.line([(5, 113), (94, 113)], fill=(110, 130, 200)); d.line([(5, 60), (94, 60)], fill=(40, 50, 90))
    save(img, "scr_power", 4)
    for k, (nm, c) in enumerate((("a", CYAN), ("b", LILAC), ("c", GREEN))):   # console screens
        img, d = canvas(64, 36, INK)
        d.rectangle([0, 0, 63, 5], fill=dim(c, .7))
        if k == 0:
            d.rectangle([4, 10, 34, 32], outline=c); robot_icon(d, 12, 10, "CHARLIE", LILAC, .75)
            for y in range(11, 32, 4):
                d.line([(39, y), (39 + rnd.randrange(8, 21), y)], fill=dim(c, .8))
        elif k == 1:
            P = [(2 + i * 4, 21 + int(8 * math.sin(i * .9)) - (6 if i % 5 == 0 else 0)) for i in range(16)]
            d.line(P, fill=c, width=2)
        else:
            for i in range(5):
                d.rectangle([6, 9 + i * 5, 26, 11 + i * 5], fill=list(CREW.values())[i][0])
                d.line([(34, 10 + i * 5), (58, 10 + i * 5)], fill=(60, 74, 120), width=2)
        save(img, "scr_desk_" + nm, 4)
    img, d = canvas(48, 32, INK)                            # upgrade console
    robot_icon(d, 4, 3, "ECHO", CYAN, 1.0)
    d.polygon([(37, 5), (45, 14), (40, 14), (40, 26), (34, 26), (34, 14), (29, 14)], fill=GREEN)
    save(img, "scr_upgrade", 4)
    for key, name in MODULES:                               # name strips under the modules
        img, d = canvas(56, 14, INK)
        d.rectangle([0, 0, 55, 13], outline=(70, 90, 170))
        ctext(d, (2, 0, 54, 13), name, 10, WHITE, shadow=False)
        save(img, "sign_mod_" + key, 4)
    img, d = canvas(48, 16, INK)
    battery(d, 4, 2, 34, 11, GREEN)
    save(img, "scr_batt", 4)

    # ---- signs
    sign("sign_hangar", "ROBOT HANGAR", 200, 40, size=26)
    sign("sign_mainhall", "MAIN HALL", 160, 28, size=20)
    sign("sign_repair", "REPAIR DOCK", 176, 28, border=AMBER, size=22)
    sign("sign_upgrade", "UPGRADES", 160, 26, border=CYAN, size=20)
    sign("sign_paint", "PAINT BOOTH", 176, 26, border=(255, 130, 180), size=20)
    sign("sign_parts", "SPARE PARTS", 128, 22, size=16)
    sign("sign_battery", "BATTERIES", 112, 22, border=GREEN, size=16)
    sign("sign_dress", "DRESS-UP", 112, 22, border=(255, 130, 180), size=16)
    sign("sign_deck", "OBSERVATION DECK", 160, 24, border=CYAN, size=15)
    img, d = canvas(24, 24, YELLOW)
    d.polygon([(12, 2), (22, 21), (2, 21)], fill=INK); bolt(d, 8, 7, 1, YELLOW)
    save(img, "sign_volt", 4)
    # robot of the month: a proud Delta with a rosette
    img, d = canvas(128, 160, (250, 244, 232))
    d.rectangle([0, 0, 127, 159], outline=(222, 180, 70), width=7)
    ctext(d, (8, 9, 120, 27), "ROBOT OF THE", 14, (90, 50, 140), shadow=False)
    ctext(d, (8, 26, 120, 46), "MONTH", 19, (90, 50, 140), shadow=False)
    d.rectangle([20, 50, 107, 126], fill=(150, 210, 250))
    robot_icon(d, 33, 46, "DELTA", GREEN, 3.0)
    d.ellipse([86, 46, 108, 68], fill=(255, 208, 84)); d.ellipse([92, 52, 102, 62], fill=RED)
    ctext(d, (8, 128, 120, 150), "DELTA", 20, (90, 50, 140), shadow=False)
    save(img, "poster_month", 2)

    # ---- murals high on the end walls
    W_, H_ = 288, 88
    img, d = canvas(W_, H_, SKY)
    stars(d, 0, 0, W_, 66, 240, rnd)
    earth(d, 238, 24, 15)
    ridge(d, W_, H_, 62, (120, 126, 150), 4, 1)
    ridge(d, W_, H_, 72, (168, 172, 190), 3, 3)
    for i, (n, s) in enumerate((("DELTA", 1.2), ("CHARLIE", 1.7), ("ECHO", 1.6), ("HOTEL", 2.1), ("FOXTROT", 2.5))):
        x = (16, 58, 108, 158, 214)[i]
        robot_icon(d, x, 82 - 25 * s, n, CREW[n][0], s)
    rocket(d, 30, 8, 3, 4)
    d.rectangle([0, 0, W_ - 1, H_ - 1], outline=PURPLE, width=2)
    save(img, "mural_crew", 4)
    img, d = canvas(W_, H_, (30, 16, 60))
    for i, c in enumerate(((60, 30, 110), (90, 44, 160), PURPLE, (170, 100, 240))):
        d.polygon([(i * 26, 0), (i * 26 + 26, 0), (i * 26 + 70, H_ / 2), (i * 26 + 26, H_), (i * 26, H_), (i * 26 + 44, H_ / 2)], fill=c)
        d.polygon([(W_ - i * 26, 0), (W_ - i * 26 - 26, 0), (W_ - i * 26 - 70, H_ / 2), (W_ - i * 26 - 26, H_), (W_ - i * 26, H_), (W_ - i * 26 - 44, H_ / 2)], fill=c)
    bolt(d, 124, 5, 4.2, YELLOW)
    battery(d, 114, 62, 58, 16, GREEN)
    save(img, "mural_charge", 4)
    img, d = canvas(96, 96, (214, 219, 230))                # floor emblem
    d.ellipse([1, 1, 94, 94], fill=NAVY, outline=PURPLE, width=5)
    d.ellipse([12, 12, 83, 83], outline=CYAN, width=1)
    d.rectangle([28, 34, 67, 62], fill=WHITE); d.rectangle([33, 39, 62, 57], fill=INK)
    for x in (41, 54):
        d.ellipse([x - 4, 43, x + 4, 51], fill=CYAN)
    d.line([(47, 34), (47, 25)], fill=WHITE, width=2); d.ellipse([44, 20, 51, 27], fill=GREEN)
    for x in (24, 68):
        d.rectangle([x, 42, x + 3, 54], fill=PURPLE)
    d.arc([42, 48, 53, 55], 20, 160, fill=CYAN)
    save(img, "emblem", 4)

    # ---- plush face: big shiny violet eyes, blush, tiny smile
    img, d = canvas(64, 56, SKIN)
    for cx in (18, 45):
        d.ellipse([cx - 7, 21, cx + 7, 39], fill=(64, 42, 62)); d.ellipse([cx - 5, 24, cx + 5, 38], fill=(128, 84, 196))
        d.ellipse([cx - 4, 31, cx + 4, 37], fill=(206, 176, 255)); d.ellipse([cx - 5, 23, cx - 1, 28], fill=WHITE); d.ellipse([cx + 2, 32, cx + 4, 34], fill=WHITE)
        s = -1 if cx < 32 else 1
        d.line([(cx + s * 6, 28), (cx + s * 9, 30)], fill=(64, 42, 62)); d.arc([cx - 5, 14, cx + 5, 22], 215, 325, fill=(150, 104, 108))
        d.ellipse([cx + s * 4 - 5, 40, cx + s * 4 + 5, 44], fill=(255, 172, 172))
    d.pieslice([28, 38, 35, 46], 0, 180, fill=(214, 88, 96))
    save(img, "plush_face", 4)


CHR = (205, 212, 230)
