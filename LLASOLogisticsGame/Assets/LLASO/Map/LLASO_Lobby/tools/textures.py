"""Pixel textures for the lobby, gallery, hallway and elevator pack."""
import math
import random

from core import *  # noqa: F401,F403
import core

SRC = os.path.join(core.HERE, "src")
INK = (6, 10, 28)
SKY = (8, 10, 30)
SKIN = (255, 228, 210)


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


def lander(d, x, y, s, col=(230, 235, 246)):
    """Feet centre at (x, y)."""
    d.rectangle([x - 2 * s, y - 4 * s, x + 2 * s, y - 2 * s], fill=(214, 170, 70))
    d.rectangle([x - 1.4 * s, y - 6.4 * s, x + 1.4 * s, y - 4 * s], fill=col)
    d.rectangle([x - .6 * s, y - 5.7 * s, x + .6 * s, y - 4.9 * s], fill=(60, 180, 240))
    for k in (-1, 1):
        d.line([(x + k * 1.6 * s, y - 2 * s), (x + k * 3 * s, y)], fill=(180, 186, 204), width=max(1, int(s / 2)))
        d.line([(x + k * 2.4 * s, y), (x + k * 3.6 * s, y)], fill=(180, 186, 204), width=max(1, int(s / 2)))


def ridge(d, w, h, y, col, a=5, seed=0):
    d.polygon([(0, h)] + [(x, y + int(a * math.sin(x / 17 + seed) + a * .6 * math.sin(x / 7 + seed))) for x in range(0, w + 4, 4)] + [(w + 4, h)], fill=col)


def pod(d, x, y, w, h, c):
    d.rectangle([x, y, x + w, y + h], fill=(40, 46, 70), outline=c)


def label(name, text, w, h, bg=NAVY, fg=WHITE, border=PURPLE, size=30, scale=4, bar=None):
    img, d = canvas(w, h, bg)
    if border:
        d.rectangle([0, 0, w - 1, h - 1], outline=border, width=2)
    if bar:
        d.rectangle([2, h - 6, w - 3, h - 3], fill=bar)
    ctext(d, (3, 1, w - 3, h - (5 if bar else 1)), text, size, fg, shadow=False)
    save(img, name, scale)


def frame_tv(k, n, rnd_seed=3):
    """Lobby TV loop: three slides, the last one with a small animation."""
    w, h = 160, 90
    img, d = canvas(w, h, SKY)
    rnd = random.Random(rnd_seed)
    stars(d, 0, 0, w, h, 70, rnd)
    s = k // 4
    if s == 0:
        earth(d, 34, 52, 20)
        moon(d, 134, 28, 11)
        for i in range(8):
            t = i / 7
            x, y = 50 + 74 * t, 44 - 22 * math.sin(math.pi * t * .8) - 6 * t
            d.point((x, y), fill=(120, 230, 255))
        t = ((k % 4) + .5) / 4
        x, y = 50 + 74 * t, 44 - 22 * math.sin(math.pi * t * .8) - 6 * t
        pod(d, x - 4, y - 3, 8, 6, GREEN)
        ctext(d, (0, 66, w, 88), "EARTH TO MOON", 16, WHITE)
    elif s == 1:
        ridge(d, w, h, 62, (150, 156, 176))
        lander(d, 44, 62, 5)
        for i, c in enumerate((PURPLE, BLUE, GREEN, CYAN)):
            if i <= k % 4:
                pod(d, 78 + (i % 2) * 13, 56 - (i // 2) * 9, 11, 8, c)
        d.pieslice([112, 40, 142, 78], 180, 360, fill=(230, 235, 246))
        d.rectangle([124, 52, 131, 59], fill=PURPLE)
        ctext(d, (0, 70, w, 90), "SUPPLIES LANDED", 15, WHITE)
    else:
        d.rectangle([0, 58, w, h], fill=(30, 34, 58))
        for i, (n_, c) in enumerate((("DELTA", GREEN), ("ECHO", CYAN), ("CHARLIE", PURPLE))):
            x = 14 + i * 48 + (1 if (k + i) % 2 else -1)
            robot_icon(d, x, 20, n_, c, 1.5)
        ctext(d, (0, 66, w, 88), "MEET THE CREW", 16, WHITE)
    d.rectangle([0, 0, w - 1, h - 1], outline=(30, 40, 90))
    save(img, "scr_tv_%02d" % k, 4)


def frame_launch(k, n):
    """Gallery film: countdown, lift-off, orbit, landing."""
    w, h = 192, 96
    rnd = random.Random(8)
    if k < 8:
        f = max(0, k - 2) / 5
        top = tuple(int(a + (b - a) * f) for a, b in zip((70, 110, 200), SKY))
        img, d = canvas(w, h, top)
        if k > 4:
            stars(d, 0, 0, w, 60, 50, rnd)
        lift = int(6 * max(0, k - 2) ** 1.9)
        g = 80 + lift // 2
        d.rectangle([0, g, w, h + 60], fill=(60, 120, 80))
        d.rectangle([70, g - 4, 122, g], fill=(120, 126, 146))
        d.rectangle([112, g - 54, 116, g - 4], fill=(220, 80, 60))
        for y in range(g - 50, g - 4, 8):
            d.line([(112, y), (116, y + 5)], fill=(255, 220, 200))
        ry = 30 - max(0, lift - 14) // 3
        rocket(d, 96, ry, 5, flame=0 if k < 2 else 2 + k)
        if 1 < k < 6:
            for i in range(14):
                x = 96 + (i - 7) * (3 + k)
                d.ellipse([x - 6, g - 9 - rnd.randrange(6), x + 6, g + 4], fill=(230, 234, 244))
        if k < 3:
            ctext(d, (8, 10, 60, 50), str(3 - k), 34, WHITE)
        else:
            ctext(d, (4, 74, 80, 94), "LIFT-OFF", 14, WHITE)
    elif k < 12:
        img, d = canvas(w, h, SKY)
        stars(d, 0, 0, w, h, 110, rnd)
        earth(d, 30, 96, 52)
        t = (k - 8) / 3
        moon(d, 160, 24, 9 + 5 * t)
        x, y = 70 + 60 * t, 56 - 22 * t
        d.rectangle([x - 9, y - 4, x + 9, y + 4], fill=(236, 240, 250))
        d.polygon([(x + 9, y - 4), (x + 16, y), (x + 9, y + 4)], fill=PURPLE)
        for s in (-1, 1):
            d.rectangle([x - 3, y + s * 6 - 1, x + 3, y + s * 16], fill=BLUE) if s > 0 else d.rectangle([x - 3, y - 16, x + 3, y - 5], fill=BLUE)
        ctext(d, (100, 76, 190, 94), "ON THE WAY", 14, WHITE)
    else:
        img, d = canvas(w, h, SKY)
        stars(d, 0, 0, w, 60, 90, rnd)
        earth(d, 160, 20, 10)
        ridge(d, w, h, 72, (150, 156, 176))
        y = (40, 56, 72, 72)[k - 12]
        if k < 14:
            d.polygon([(90, y - 8), (102, y - 8), (96, y + 6)], fill=(255, 190, 70))
        lander(d, 96, y, 6)
        if k == 15:
            for i, c in enumerate((PURPLE, BLUE, GREEN)):
                pod(d, 126 + i * 13, 64, 11, 9, c)
        ctext(d, (4, 76, 100, 94), "TOUCHDOWN" if k > 13 else "DESCENT", 14, WHITE)
    d.rectangle([0, 0, w - 1, h - 1], outline=(30, 40, 90))
    save(img, "scr_film_%02d" % k, 4)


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


def room_icon(d, x, y, k, c=WHITE):
    if k == "office":
        d.rectangle([x + 1, y + 2, x + 14, y + 10], outline=c, width=2); d.rectangle([x + 6, y + 11, x + 9, y + 13], fill=c); d.line([(x + 3, y + 14), (x + 12, y + 14)], fill=c, width=2)
    elif k == "break":
        d.rectangle([x + 2, y + 5, x + 10, y + 13], fill=c); d.arc([x + 8, y + 6, x + 15, y + 12], 270, 90, fill=c, width=2)
        for a in (4, 8):
            d.line([(x + a, y + 1), (x + a, y + 3)], fill=c)
    elif k == "meeting":
        for a in (3, 12):
            d.ellipse([x + a - 2, y + 2, x + a + 2, y + 6], fill=c); d.rectangle([x + a - 3, y + 7, x + a + 3, y + 12], fill=c)
    elif k == "comms":
        d.pieslice([x + 1, y + 1, x + 13, y + 13], 60, 240, fill=c); d.line([(x + 7, y + 7), (x + 13, y + 2)], fill=c, width=2); d.line([(x + 4, y + 14), (x + 12, y + 14)], fill=c, width=2)
    elif k == "data":
        for i, q in enumerate((5, 9, 12)):
            d.rectangle([x + 1 + i * 5, y + 14 - q, x + 4 + i * 5, y + 14], fill=c)
    else:
        for i in range(3):
            d.rectangle([x + 1, y + 1 + i * 5, x + 14, y + 4 + i * 5], outline=c); d.point((x + 12, y + 2 + i * 5), fill=c)


ROOMS = [("office", "OFFICE", PURPLE), ("break", "BREAK ROOM", (20, 170, 70)), ("meeting", "MEETING ROOM", BLUE),
         ("comms", "COMMS CENTER", PURPLE), ("data", "DATA ANALYSIS", BLUE), ("server", "SERVER ROOM", (20, 170, 70))]
N_TV, N_FILM, N_PHASE = 12, 16, 8


def make_textures():
    rnd = random.Random(21)
    for n, c in [("white", WHITE), ("black", (14, 14, 20)), ("purple", PURPLE), ("blue", BLUE), ("green", GREEN), ("red", RED), ("navy", NAVY),
                 ("steel_dark", (28, 32, 52)), ("chrome", (205, 212, 230)), ("galv", (168, 174, 186)), ("lightgrey", (205, 210, 222)), ("cyan", CYAN),
                 ("gold", (222, 180, 70)), ("rubber", (24, 24, 28)), ("cream", (250, 244, 232)), ("orange", ORANGE), ("yellow", YELLOW),
                 ("glow_white", (255, 255, 246)), ("glow_warm", (255, 236, 200)), ("glow_purple", (176, 100, 255)), ("glow_green", (60, 255, 90)),
                 ("glow_cyan", (120, 230, 255)), ("glow_blue", (90, 150, 255)), ("glow_red", (255, 60, 60)),
                 ("glass", (150, 215, 240)), ("water", (90, 180, 240)), ("coffee", (70, 40, 26)), ("visor", (255, 190, 70)),
                 # same values as the team's Fac_* materials (the builder uses the facility's own materials when it finds them)
                 ("fac_white", (245, 247, 250)), ("fac_floor", (214, 219, 230)), ("fac_darkblue", (13, 31, 84)), ("fac_glass", (184, 224, 247)),
                 # plush people
                 ("plush_skin", SKIN), ("plush_cream", (255, 250, 240)), ("plush_gold", (255, 208, 84)), ("plush_cocoa", (120, 74, 52)),
                 ("plush_snow", (238, 232, 246)), ("plush_mint", (168, 232, 206)), ("plush_mint_dark", (124, 204, 172)), ("plush_berry", (240, 104, 128)),
                 ("plush_rose", (232, 150, 170)), ("plush_sky", (170, 208, 250)), ("plush_sky_dark", (130, 176, 232))]:
        solid(n, c)
    for n in ("logo", "flag_us"):
        im = Image.open(os.path.join(SRC, "tex_%s.png" % n)).convert("RGB")
        save(im, n, 1)
    # ---- fabrics, wood, leaves, stone
    for nm, a, b in (("fabric_purple", (110, 50, 176), (96, 42, 156)), ("fabric_dark", (38, 42, 66), (32, 35, 56)), ("fabric_blue", (44, 88, 190), (36, 76, 170)),
                     ("fabric_grey", (150, 156, 176), (138, 144, 164))):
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
    img, d = canvas(64, 64, (168, 172, 186))
    noise(img, rnd, [(150, 154, 170), (186, 190, 204), (158, 162, 178)], 900)
    save(img, "regolith", 2)
    img, d = canvas(16, 16, (120, 124, 140))
    noise(img, rnd, [(90, 94, 110), (150, 154, 170)], 90)
    save(img, "rock", 2)
    img, d = canvas(8, 32, (44, 34, 70))          # slatted feature wall
    d.rectangle([0, 0, 1, 31], fill=(18, 14, 34))
    d.line([(2, 0), (2, 31)], fill=(84, 60, 130))
    save(img, "slats", 2)
    img, d = canvas(16, 16, (178, 186, 210))      # elevator door panel
    d.rectangle([0, 0, 15, 15], outline=(140, 148, 176))
    d.line([(0, 8), (15, 8)], fill=(150, 158, 186))
    save(img, "liftdoor", 2)
    img, d = canvas(16, 16, (58, 64, 92))         # tread plate
    for y in range(0, 16, 4):
        for x in range((y // 4) % 2 * 2, 16, 4):
            d.line([(x, y), (x + 1, y + 1)], fill=(120, 128, 160))
    save(img, "tread", 2)
    save(hatch(32, 32, (150, 80, 230), (24, 24, 40), 8), "hazard_purple")
    img, d = canvas(32, 32, (24, 26, 34))
    for y in range(4, 32, 9):
        d.rectangle([2, y, 29, y + 6], fill=(50, 54, 70))
        for x in range(4, 28, 4):
            d.rectangle([x, y + 1, x + 2, y + 4], fill=(180, 186, 204))
    save(img, "keyboard", 2)

    # ---- globes (wrapped all the way round)
    img, d = canvas(128, 64, (200, 204, 218))
    noise(img, rnd, [(188, 192, 208), (214, 218, 230)], 700)
    for _ in range(34):
        x, y, r = rnd.randrange(8, 120), rnd.randrange(8, 56), rnd.choice((2, 2, 3, 4, 6))
        d.ellipse([x - r, y - r, x + r, y + r], fill=(168, 172, 190), outline=(222, 226, 238))
    for x, y, r in ((40, 24, 12), (56, 34, 9), (30, 38, 8)):
        d.ellipse([x - r, y - r, x + r, y + r], fill=(172, 176, 196))
    save(img, "globe_moon", 4)
    img, d = canvas(128, 64, (36, 104, 214))
    for pts in ([(10, 14), (34, 10), (38, 20), (30, 28), (24, 30), (16, 24)], [(28, 32), (38, 36), (36, 48), (30, 56), (27, 42)],
                [(58, 24), (72, 22), (78, 34), (70, 50), (64, 40), (56, 32)], [(60, 12), (96, 8), (116, 14), (108, 26), (94, 32), (84, 26), (66, 20)],
                [(102, 40), (114, 38), (116, 48), (106, 50)]):
        d.polygon(pts, fill=(64, 176, 88))
    d.rectangle([0, 0, 127, 4], fill=WHITE)
    d.rectangle([0, 59, 127, 63], fill=WHITE)
    for _ in range(16):
        x, y = rnd.randrange(0, 110), rnd.randrange(10, 54)
        d.rectangle([x, y, x + rnd.randrange(6, 16), y + 1], fill=(226, 236, 252))
    save(img, "globe_earth", 4)

    # ---- star ceiling (glows softly) and the mural you ride past
    img, d = canvas(128, 112, (10, 12, 38))
    stars(d, 0, 0, 128, 112, 260, rnd)
    for _ in range(12):
        x, y = rnd.randrange(4, 124), rnd.randrange(4, 108)
        d.line([(x - 1, y), (x + 1, y)], fill=WHITE)
        d.line([(x, y - 1), (x, y + 1)], fill=WHITE)
    for a, b in (((20, 20), (34, 28)), ((34, 28), (46, 22)), ((46, 22), (60, 34)), ((84, 70), (96, 60)), ((96, 60), (110, 74)), ((110, 74), (98, 88)), ((98, 88), (84, 70))):
        d.line([a, b], fill=(70, 80, 150))
        for p in (a, b):
            d.rectangle([p[0] - 1, p[1] - 1, p[0] + 1, p[1] + 1], fill=(255, 244, 200))
    save(img, "glow_stars", 4)
    w, h = 72, 240
    img, d = canvas(w, h)
    grad = [(0, (8, 10, 30)), (.45, (16, 20, 62)), (.68, (52, 92, 190)), (.84, (130, 190, 240)), (1, (190, 226, 250))]
    for y in range(h):
        t = (y // 4 * 4) / h
        for (a, ca), (b, cb) in zip(grad, grad[1:]):
            if a <= t <= b:
                k = (t - a) / (b - a)
                d.line([(0, y), (w, y)], fill=tuple(int(p + (q - p) * k) for p, q in zip(ca, cb)))
                break
    stars(d, 0, 0, w, 130, 120, rnd)
    moon(d, 36, 36, 20)
    lander(d, 52, 21, 2)
    pod(d, 12, 74, 10, 7, GREEN)
    d.line([(9, 77), (12, 77)], fill=(120, 230, 255))
    rocket(d, 40, 112, 4, flame=5)
    for x, y in ((8, 178), (44, 188), (20, 164)):
        for a, b, r in ((0, 0, 5), (6, -2, 6), (13, 0, 5)):
            d.ellipse([x + a - r, y + b - r // 2, x + a + r, y + b + r // 2], fill=(244, 248, 255))
    ridge(d, w, h, 222, (70, 160, 90), 4)
    d.rectangle([12, 212, 34, 228], fill=(236, 240, 250))
    d.rectangle([12, 212, 34, 214], fill=PURPLE)
    d.rectangle([20, 220, 26, 228], fill=BLUE)
    save(img, "ride_mural", 4)

    # ---- lobby
    img, d = canvas(144, 72, (40, 44, 66))
    noise(img, rnd, [(48, 52, 78), (34, 38, 58)], 1800)
    d.rectangle([4, 4, 139, 67], outline=PURPLE, width=2)
    ctext(d, (8, 8, 136, 64), "WELCOME", 30, WHITE, shadow=False)
    save(img, "mat", 3)
    img, d = canvas(128, 128, (214, 219, 230))
    d.ellipse([0, 0, 127, 127], fill=PURPLE)
    d.ellipse([5, 5, 122, 122], fill=NAVY)
    d.ellipse([9, 9, 118, 118], outline=GREEN)
    im = Image.open(os.path.join(SRC, "tex_logo.png")).convert("RGB").resize((80, 80), Image.NEAREST)
    mask = Image.new("L", (80, 80), 0)
    ImageDraw.Draw(mask).ellipse([0, 0, 79, 79], fill=255)
    base = Image.new("RGB", (80, 80), NAVY)
    px, bp = im.load(), base.load()
    for y in range(80):
        for x in range(80):
            if sum(px[x, y]) > 60:
                bp[x, y] = px[x, y]
    img.paste(base, (24, 24), mask)
    save(img, "emblem", 4)
    img, d = canvas(192, 40, NAVY)
    ctext(d, (0, 0, 192, 26), "LUNAR LOGISTICS", 26, WHITE, shadow=False)
    ctext(d, (0, 24, 192, 40), "EARTH  -  ORBIT  -  MOON", 11, (120, 230, 255), shadow=False)
    save(img, "scr_reception", 4)
    img, d = canvas(64, 40, INK)
    d.rectangle([0, 0, 63, 8], fill=PURPLE)
    ctext(d, (0, -4, 64, 11), "VISITORS", 9, WHITE, shadow=False)
    for i in range(4):
        d.rectangle([4, 13 + i * 7, 8, 16 + i * 7], fill=(GREEN, GREEN, CYAN, AMBER)[i])
        d.line([(12, 14 + i * 7), (30 + (i * 13) % 20, 14 + i * 7)], fill=(150, 160, 200))
    save(img, "scr_desk", 4)
    img, d = canvas(32, 24, (250, 250, 252))
    d.rectangle([0, 0, 31, 5], fill=PURPLE)
    ctext(d, (0, 5, 32, 24), "GUEST", 9, NAVY, shadow=False)
    save(img, "badge", 4)
    for nm, bg, f in (("a", NAVY, lambda d: (moon(d, 16, 24, 9), rocket(d, 25, 6, 2, 3))), ("b", (230, 90, 120), lambda d: earth(d, 16, 24, 10)),
                      ("c", (30, 150, 160), lambda d: lander(d, 16, 34, 3))):
        img, d = canvas(32, 42, bg)
        f(d)
        d.rectangle([2, 2, 29, 5], fill=WHITE)
        save(img, "mag_" + nm, 3)
    img, d = canvas(96, 80, (56, 46, 104))         # star rug
    d.rectangle([3, 3, 92, 76], outline=(150, 110, 230), width=2)
    for _ in range(38):
        x, y = rnd.randrange(8, 88), rnd.randrange(8, 72)
        d.rectangle([x, y, x + 1, y + 1], fill=rnd.choice([(250, 214, 110), (190, 170, 250), (120, 210, 240)]))
    moon(d, 48, 40, 16, (236, 226, 200))
    save(img, "rug", 3)
    for k in range(N_TV):
        frame_tv(k, N_TV)
    img, d = canvas(192, 100, NAVY)                # crew wall
    names = ("ALPHA", "BRAVO", "CHARLIE", "DELTA", "ECHO", "FOXTROT", "GOLF", "HOTEL", "BOB")
    d.rectangle([0, 0, 191, 13], fill=PURPLE)
    ctext(d, (0, 0, 192, 14), "OUR ROBOT CREW", 12, WHITE, shadow=False)
    for i, n in enumerate(names):
        r, c = (0, i) if i < 5 else (1, i - 5)
        x = 4 + c * 37.4 + (18.7 if r else 0)
        y = 16 + r * 42
        col = (GREEN, CYAN, (190, 120, 255), GREEN, CYAN, AMBER, (190, 120, 255), GREEN, YELLOW)[i]
        d.rectangle([x, y, x + 34, y + 39], fill=(24, 30, 60), outline=(60, 72, 130))
        robot_icon(d, x + 7, y + 3, n, col, 1.0)
        ctext(d, (x - 3, y + 29, x + 38, y + 40), n, 8, WHITE, shadow=False)
    save(img, "robotcrew", 4)
    # ---- posters
    img, d = canvas(64, 96, SKY)
    stars(d, 0, 0, 64, 70, 60, rnd)
    moon(d, 32, 24, 15)
    rocket(d, 32, 42, 3, flame=4)
    ctext(d, (0, 82, 64, 96), "TO THE MOON", 9, WHITE, shadow=False)
    save(img, "poster_a", 4)
    img, d = canvas(64, 96, (246, 190, 120))
    d.ellipse([12, 12, 52, 52], fill=(250, 232, 190))
    ridge(d, 64, 96, 62, (150, 100, 190), 4)
    ridge(d, 64, 96, 72, (92, 60, 150), 4, 2)
    lander(d, 30, 64, 4)
    ctext(d, (0, 82, 64, 96), "VISIT THE MOON", 9, WHITE, shadow=False)
    save(img, "poster_b", 4)
    img, d = canvas(64, 96, (22, 120, 140))
    for i, (c, w_, h_) in enumerate(((GREEN, 12, 8), (CYAN, 16, 12), (PURPLE, 22, 16), (AMBER, 28, 20))):
        y = 74 - sum((8, 12, 16, 20)[j] for j in range(i + 1, 4))
        pod(d, 32 - w_ // 2, y - h_, w_, h_ - 1, c)
    ctext(d, (0, 82, 64, 96), "PACK IT RIGHT", 9, WHITE, shadow=False)
    save(img, "poster_c", 4)
    img, d = canvas(64, 96, (30, 26, 70))
    earth(d, 32, 40, 22)
    d.arc([2, 26, 62, 54], 0, 360, fill=(120, 230, 255))
    pod(d, 52, 30, 7, 5, GREEN)
    ctext(d, (0, 78, 64, 94), "HOME", 14, WHITE, shadow=False)
    save(img, "poster_d", 4)

    # ---- directory, floor numbers, signs
    for fl, here in ((1, 0), (2, 1)):
        img, d = canvas(88, 112, NAVY)
        rows = [("2", ("OFFICE", "BREAK ROOM", "MEETING ROOM", "COMMS CENTER", "DATA ANALYSIS", "SERVER ROOM")), ("1", ("LOBBY", "GALLERY", "MAIN HALL", "WAREHOUSE"))]
        y = 3
        for n, items in rows:
            hh = 8 * len(items) + 6
            on = (n == str(fl))
            d.rectangle([3, y, 18, y + hh], fill=PURPLE if on else (44, 50, 84))
            ctext(d, (3, y, 19, y + hh), n, 18, WHITE, shadow=False)
            for i, t in enumerate(items):
                d.text((22, y + 2 + i * 8), t, font=font(8), fill=WHITE if on else (150, 160, 200))
            y += hh + 6
        save(img, "directory_%d" % fl, 4)
        img, d = canvas(64, 88, (92, 48, 160))
        ctext(d, (0, 0, 64, 88), str(fl), 92, (246, 240, 255), shadow=False)
        save(img, "bignum_%d" % fl, 4)
        label("sign_floor%d" % fl, "FLOOR %d" % fl, 96, 28, bar=GREEN, size=19)
    for nm, t, c in (("hall", "MAIN HALL", (20, 170, 70)), ("gallery", "MISSION GALLERY", BLUE), ("lobby", "LOBBY", PURPLE), ("film", "THEATER", PURPLE)):
        label("sign_" + nm, t, 144, 28, border=c, bar=c, size=19)
    label("sign_exit", "EXIT", 64, 22, bg=(20, 150, 60), border=None)
    for k, t, c in ROOMS:
        img, d = canvas(112, 28, NAVY)
        d.rectangle([0, 0, 25, 27], fill=c)
        room_icon(d, 5, 6, k)
        d.rectangle([0, 0, 111, 27], outline=c)
        ctext(d, (27, 0, 111, 28), t, 15, WHITE, shadow=False)
        save(img, "room_" + k, 4)
    img, d = canvas(24, 32, (30, 34, 56))          # lift buttons
    for i, t in enumerate(("2", "1")):
        d.ellipse([5, 2 + i * 15, 18, 15 + i * 15], fill=WHITE, outline=(60, 255, 90))
        ctext(d, (5, 2 + i * 15, 19, 16 + i * 15), t, 10, NAVY, shadow=False)
    save(img, "scr_buttons", 4)

    # ---- gallery
    for k in range(N_FILM):
        frame_launch(k, N_FILM)
    img, d = canvas(288, 72, SKY)                  # the journey, as one long picture
    stars(d, 0, 0, 288, 72, 240, rnd)
    earth(d, 26, 58, 34)
    d.rectangle([44, 24, 50, 30], fill=(236, 240, 250))
    rocket(d, 62, 30, 3, flame=5)
    d.line([(110, 30), (134, 30)], fill=(180, 186, 204), width=2)
    d.rectangle([116, 24, 128, 36], fill=(236, 240, 250))
    for x in (106, 131):
        d.rectangle([x, 20, x + 7, 40], fill=BLUE, outline=CYAN)
    pod(d, 164, 26, 14, 10, GREEN)
    d.polygon([(178, 26), (184, 31), (178, 36)], fill=PURPLE)
    moon(d, 262, 72, 38)
    lander(d, 256, 35, 3)
    for x in range(72, 230, 6):
        y = 40 - 16 * math.sin((x - 60) / 176 * math.pi)
        d.point((x, y + 12), fill=(120, 230, 255))
    for x0, x1, t in ((56, 100, "LAUNCH"), (98, 146, "ORBIT"), (148, 198, "TRANSFER"), (204, 252, "LANDING")):
        d.rectangle([x0 + 1, 57, x1 - 1, 69], fill=NAVY)
        ctext(d, (x0, 56, x1, 70), t, 9, WHITE)
    save(img, "scr_journey", 4)
    for t in ("1U", "2U", "3U", "4U", "6U"):
        label("ctb_" + t.lower(), t, 32, 16, border=GREEN, size=12)
    label("sign_ctb", "CARGO TRANSFER BAGS", 144, 20)
    label("sign_rocks", "MOON ROCKS", 96, 20)
    label("sign_suit", "SPACESUIT", 96, 20)
    label("sign_scale", "MOON WEIGHT", 96, 20)
    label("sign_base", "MOON BASE", 96, 20)
    label("sign_rocket", "CARGO ROCKET", 96, 20)
    img, d = canvas(80, 60, INK)
    for i, (t, c) in enumerate((("EARTH", (60, 140, 240)), ("MOON", (200, 206, 224)))):
        d.rectangle([2 + i * 39, 2, 38 + i * 39, 57], outline=c)
        d.rectangle([2 + i * 39, 2, 38 + i * 39, 14], fill=c)
        ctext(d, (2 + i * 39, 2, 39 + i * 39, 15), t, 9, NAVY, shadow=False)
    save(img, "scr_scale", 4)
    img, d = canvas(32, 32, (24, 40, 110))
    d.rectangle([0, 0, 31, 31], outline=(170, 178, 200))
    for k in range(8, 32, 8):
        d.line([(k, 0), (k, 31)], fill=(90, 120, 220))
        d.line([(0, k), (31, k)], fill=(90, 120, 220))
    save(img, "solar", 2)
    img, d = canvas(48, 48, (250, 236, 200))       # kids' drawing
    d.ellipse([28, 4, 42, 18], fill=(255, 214, 80))
    d.rectangle([10, 20, 20, 40], fill=(230, 100, 110))
    d.polygon([(10, 20), (15, 10), (20, 20)], fill=(90, 130, 230))
    d.polygon([(12, 40), (18, 40), (15, 46)], fill=ORANGE)
    d.arc([26, 26, 40, 40], 0, 360, fill=(110, 90, 200))
    save(img, "drawing", 3)

    # ---- hallway
    for k in range(N_PHASE):                       # new moon first, seen from the northern half of the Earth
        img, d = canvas(48, 48, (10, 12, 38))
        moon(d, 24, 24, 21)
        px = img.load()
        a = 2 * math.pi * k / 8
        for y in range(48):
            for x in range(48):
                u, v = (x - 23.5) / 21, (y - 23.5) / 21
                if u * u + v * v <= 1.02:
                    e = math.sqrt(max(0, 1 - v * v))
                    lit = (u > e * math.cos(a)) if k <= 4 else (u < -e * math.cos(a))
                    if k == 0 or not lit:
                        px[x, y] = tuple(int(c * .2) + (6, 8, 20)[i] for i, c in enumerate(px[x, y]))
        save(img, "scr_phase_%d" % k, 4)
    W_, H_ = 128, 60
    for nm in ("a", "b", "c"):
        img, d = canvas(W_, H_, SKY)
        if nm == "a":
            d.rectangle([0, 0, W_, H_], fill=(150, 200, 244))
            for x, y in ((20, 12), (90, 18), (60, 8)):
                for q in (0, 7, 14):
                    d.ellipse([x + q - 6, y - 3, x + q + 6, y + 4], fill=WHITE)
            ridge(d, W_, H_, 44, (84, 176, 104), 3)
            d.rectangle([16, 26, 60, 50], fill=(236, 240, 250)); d.rectangle([16, 26, 60, 29], fill=PURPLE)
            for x in (22, 36, 50):
                d.rectangle([x, 36, x + 7, 50], fill=(60, 80, 140))
            d.rectangle([76, 40, 104, 49], fill=BLUE); d.rectangle([105, 43, 113, 49], fill=(236, 240, 250))
            for x in (82, 98, 109):
                d.ellipse([x - 3, 47, x + 3, 53], fill=(20, 20, 26))
        elif nm == "b":
            stars(d, 0, 0, W_, H_, 80, rnd)
            earth(d, 64, 84, 52)
            d.line([(40, 20), (88, 20)], fill=(180, 186, 204), width=2)
            d.rectangle([54, 13, 74, 27], fill=(236, 240, 250)); d.rectangle([60, 17, 67, 23], fill=PURPLE)
            for x in (32, 80):
                d.rectangle([x, 8, x + 16, 16], fill=BLUE, outline=CYAN); d.rectangle([x, 24, x + 16, 32], fill=BLUE, outline=CYAN)
            pod(d, 100, 20, 11, 8, GREEN)
        else:
            stars(d, 0, 0, W_, 40, 70, rnd)
            earth(d, 104, 14, 9)
            ridge(d, W_, H_, 46, (160, 166, 186), 3)
            d.pieslice([14, 28, 50, 64], 180, 360, fill=(230, 235, 246)); d.rectangle([28, 38, 36, 46], fill=PURPLE)
            lander(d, 72, 47, 4)
            for i, c in enumerate((PURPLE, GREEN, CYAN)):
                pod(d, 90 + i * 11, 41, 9, 7, c)
        d.rectangle([0, 0, W_ - 1, H_ - 1], outline=(40, 46, 80))
        save(img, "mural_" + nm, 4)
    for nm, c in (("purple", (124, 64, 196)), ("blue", (52, 96, 210)), ("green", (40, 164, 88))):
        img, d = canvas(24, 56, c)
        dk = tuple(int(v * .72) for v in c)
        d.rectangle([0, 0, 23, 55], outline=dk)
        for y in (6, 9, 12, 46, 49):
            d.line([(7, y), (16, y)], fill=dk)
        d.rectangle([18, 26, 20, 32], fill=(220, 224, 236))
        k = {"purple": 0, "blue": 1, "green": 2}[nm]
        if k == 0:
            d.polygon([(8, 20), (10, 24), (14, 24), (11, 27), (12, 31), (8, 28), (4, 31), (5, 27), (2, 24), (6, 24)], fill=(255, 220, 90))
        elif k == 1:
            moon(d, 8, 25, 5)
        else:
            d.rectangle([5, 22, 12, 28], fill=(255, 250, 240)); d.ellipse([6, 24, 7, 25], fill=NAVY); d.ellipse([10, 24, 11, 25], fill=NAVY)
        save(img, "locker_" + nm, 3)
    img, d = canvas(112, 64, (196, 150, 100))      # notice board
    noise(img, rnd, [(180, 134, 86), (210, 166, 116)], 700)
    d.rectangle([0, 0, 111, 63], outline=(110, 78, 46), width=2)
    for x, y, w, h, c in ((6, 7, 26, 34, WHITE), (38, 6, 20, 16, (255, 240, 140)), (38, 28, 28, 28, (250, 250, 252)), (72, 7, 32, 22, (190, 230, 255)), (74, 36, 16, 16, (255, 190, 210)), (94, 38, 13, 15, (190, 240, 190))):
        d.rectangle([x, y, x + w, y + h], fill=c)
        d.rectangle([x + w // 2 - 1, y - 1, x + w // 2 + 1, y + 1], fill=RED)
        for q in range(y + 6, y + h - 3, 4):
            d.line([(x + 3, q), (x + w - 4 - (q * 7) % 6, q)], fill=tuple(int(v * .7) for v in c))
    rocket(d, 52, 32, 2, 3)
    save(img, "noticeboard", 4)

    # ---- plush faces: big shiny eyes low on the face, blush, a tiny smile
    for nm, iris, light, mouth in (("c", (60, 140, 120), (160, 236, 206), "w"), ("d", (70, 100, 200), (170, 206, 255), "o")):
        img, d = canvas(64, 56, SKIN)
        for cx in (18, 45):
            d.ellipse([cx - 7, 21, cx + 7, 39], fill=(64, 42, 62))
            d.ellipse([cx - 5, 24, cx + 5, 38], fill=iris)
            d.ellipse([cx - 4, 31, cx + 4, 37], fill=light)
            d.ellipse([cx - 5, 23, cx - 1, 28], fill=WHITE)
            d.ellipse([cx + 2, 32, cx + 4, 34], fill=WHITE)
            s = -1 if cx < 32 else 1
            d.line([(cx + s * 6, 28), (cx + s * 9, 30)], fill=(64, 42, 62), width=1)
            d.arc([cx - 5, 14, cx + 5, 22], 215, 325, fill=(150, 104, 108))
            d.ellipse([cx + s * 4 - 5, 40, cx + s * 4 + 5, 44], fill=(255, 172, 172))
        if mouth == "w":
            d.arc([26, 38, 31, 43], 0, 180, fill=(170, 76, 92))
            d.arc([31, 38, 36, 43], 0, 180, fill=(170, 76, 92))
        else:
            d.pieslice([28, 38, 35, 46], 0, 180, fill=(214, 88, 96))
        save(img, "plush_face_" + nm, 4)
