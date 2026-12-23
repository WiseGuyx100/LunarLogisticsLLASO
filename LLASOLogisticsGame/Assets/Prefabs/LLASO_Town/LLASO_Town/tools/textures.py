"""Every picture in the town, drawn here: walls, windows, shop fronts, signs."""
import math
import random

from core import *  # noqa: F401,F403

LIB = "/usr/share/fonts/truetype/liberation/Liberation"
SANSB, SANSBI = LIB + "Sans-Bold.ttf", LIB + "Sans-BoldItalic.ttf"
SERIFB, SERIFBI = LIB + "Serif-Bold.ttf", LIB + "Serif-BoldItalic.ttf"

COLORS = dict(
    white=(236, 238, 242), offwhite=(226, 222, 212), black=(20, 20, 26), purple=PURPLE, blue=BLUE, green=GREEN, red=(206, 44, 48), navy=(20, 28, 62),
    steel_dark=(44, 48, 62), chrome=(196, 202, 212), galv=(150, 156, 166), rubber=(28, 28, 32), lightgrey=(200, 204, 212), midgrey=(128, 132, 142),
    cream=(238, 228, 204), beige=(214, 198, 168), tan=(190, 166, 128), sand=(206, 188, 150), brown=(112, 78, 54), wood=(168, 122, 74), wood_dark=(112, 78, 50),
    orange=(248, 118, 24), hd_orange=(249, 99, 2), tj_red=(190, 20, 40), yellow=(246, 204, 52), gold=(214, 170, 66), teal=(42, 150, 150), mint=(170, 222, 200),
    pink=(240, 150, 176), sky=(140, 190, 232), maroon=(122, 36, 44), brick_red=(158, 74, 58), leafdark=(48, 98, 52), stone=(172, 168, 160), glassdark=(52, 72, 96),
    car_red=(196, 40, 44), car_blue=(44, 92, 180), car_white=(232, 234, 238), car_black=(34, 36, 44), car_silver=(172, 178, 188), car_green=(56, 118, 84),
    car_yellow=(240, 190, 40), car_teal=(60, 150, 160), head=(255, 252, 226), tail=(214, 34, 34), amber=(255, 176, 40), siding_blue=(132, 160, 186),
    siding_sage=(156, 176, 146), siding_yellow=(234, 212, 150), siding_white=(232, 232, 226), siding_rose=(212, 160, 150), paint_white=(228, 230, 234),
    paint_yellow=(240, 190, 44), skin_a=(240, 200, 168), skin_b=(176, 122, 84), skin_c=(110, 74, 54), hair_a=(60, 42, 34), hair_b=(196, 150, 80), hair_c=(28, 26, 30),
    jeans=(62, 82, 124), carpet=(176, 158, 84), backyellow=(206, 186, 92), bark=(100, 74, 54), birch=(214, 208, 196), rock=(134, 132, 130), playblue=(40, 120, 220),
    duck=(150, 106, 70), duckhead=(30, 110, 70), backdark=(38, 34, 16), hedge=(64, 112, 54), flower_r=(226, 74, 88), flower_y=(250, 210, 80), flower_p=(176, 120, 226),
    plush_skin=(255, 224, 200), plush_cream=(255, 250, 240), plush_gold=(255, 208, 84), plush_berry=(240, 104, 128), plush_mint=(168, 232, 206),
    plush_cocoa=(120, 74, 52), plush_coral=(255, 150, 130), plush_coral_dark=(236, 116, 100), hero_hair=(150, 62, 34), hero_jacket=(24, 116, 122), hero_pants=(98, 96, 66), plush_honey=(236, 190, 120), leaf=(96, 160, 72),
)


def F(path, size):
    return ImageFont.truetype(path, size)


def fit(d, box, text, path, fill, size=400, spacing=4, stroke=0, stroke_fill=None):
    x0, y0, x1, y1 = box
    lo, hi = 6, size
    while lo < hi:
        s = (lo + hi + 1) // 2
        l, t, r, b = d.multiline_textbbox((0, 0), text, font=F(path, s), align="center", spacing=spacing, stroke_width=stroke)
        if r - l <= x1 - x0 and b - t <= y1 - y0:
            lo = s
        else:
            hi = s - 1
    f = F(path, lo)
    l, t, r, b = d.multiline_textbbox((0, 0), text, font=f, align="center", spacing=spacing, stroke_width=stroke)
    d.multiline_text(((x0 + x1 - r - l) / 2, (y0 + y1 - b - t) / 2), text, font=f, fill=fill, align="center", spacing=spacing, stroke_width=stroke, stroke_fill=stroke_fill)


def canvas(w, h, bg):
    im = Image.new("RGB", (w, h), bg)
    return im, ImageDraw.Draw(im)


def jit(c, a, rnd):
    k = rnd.randint(-a, a)
    return tuple(max(0, min(255, v + k)) for v in c)


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def speck(name, base, amp, size=64, cells=1, scale=4, extra=None):
    rnd = random.Random(name)
    im, d = canvas(size, size, base)
    for y in range(0, size, cells):
        for x in range(0, size, cells):
            d.rectangle([x, y, x + cells - 1, y + cells - 1], fill=jit(base, amp, rnd))
    if extra:
        extra(d, rnd, size)
    save(im, name, scale)


def brick(name, base, mortar, rnd):
    im, d = canvas(64, 64, mortar)
    for r in range(8):
        for c in range(-1, 5):
            x = c * 16 + (8 if r % 2 else 0)
            d.rectangle([x, r * 8, x + 14, r * 8 + 6], fill=jit(base, 14, rnd))
    # wrap the seam
    im.paste(im.crop((0, 0, 1, 64)), (0, 0))
    save(im, name, 4)


def siding(name, base):
    im, d = canvas(32, 32, base)
    for y in range(0, 32, 8):
        d.line([0, y, 32, y], fill=mix(base, (0, 0, 0), .28))
        d.line([0, y + 1, 32, y + 1], fill=mix(base, (255, 255, 255), .25))
    save(im, name, 4)


def window(name, frame, curtain, lit=False, w=48, h=64, cross=True):
    rnd = random.Random(name)
    im, d = canvas(w, h, frame)
    sky = (255, 226, 150) if lit else (96, 132, 168)
    d.rectangle([4, 4, w - 5, h - 5], fill=mix(sky, (30, 40, 60), .35))
    for y in range(4, h - 4):
        d.line([4, y, w - 5, y], fill=mix(sky, (34, 46, 70), min(1, .15 + .8 * y / h)))
    if curtain:
        for s in (0, 1):
            for k in range(5):
                x = 4 + k * 2 if s == 0 else w - 6 - k * 2
                d.rectangle([x, 4, x + 1, h - 5], fill=mix(curtain, (0, 0, 0), .12 * (k % 2)))
    d.line([w * .3, 6, 8, h * .45], fill=mix(sky, (255, 255, 255), .45), width=2)
    if cross:
        d.rectangle([w // 2 - 1, 4, w // 2, h - 5], fill=frame)
        d.rectangle([4, h // 2 - 1, w - 5, h // 2], fill=frame)
    save(im, name, 4)


def person(d, x, y, s, rnd):
    skin = rnd.choice([(236, 196, 164), (172, 118, 82), (108, 72, 54)])
    top = rnd.choice([(190, 50, 60), (50, 90, 170), (230, 220, 210), (60, 130, 90), (240, 180, 60), (120, 70, 160)])
    d.rectangle([x, y - 14 * s, x + 6 * s, y - 7 * s], fill=top)
    d.rectangle([x + s, y - 7 * s, x + 5 * s, y], fill=(50, 56, 80))
    d.rectangle([x + 1.4 * s, y - 18 * s, x + 4.6 * s, y - 14 * s], fill=skin)
    d.rectangle([x + 1.2 * s, y - 19 * s, x + 4.8 * s, y - 17 * s], fill=rnd.choice([(50, 36, 30), (180, 130, 70), (24, 24, 28)]))


def interior(name, wall, floor, items, w=256, h=112, panes=5, frame=(44, 48, 62), people=3, kind="shelf"):
    """A lit shop seen through its front window, so an empty building looks busy."""
    rnd = random.Random(name)
    im, d = canvas(w, h, wall)
    hor = int(h * .66)
    for y in range(hor):
        d.line([0, y, w, y], fill=mix(wall, (255, 255, 246), .35 - .5 * abs(y / hor - .3)))
    d.rectangle([0, hor, w, h], fill=floor)
    for x in range(10, w, 38):
        d.rectangle([x, 6, x + 20, 9], fill=(255, 255, 240))
        d.rectangle([x + 6, 14, x + 16, 15], fill=(255, 255, 240))
    if kind == "shelf":
        for x in range(6, w - 26, 44):
            for r in range(4):
                y = 34 + r * 14
                d.rectangle([x, y + 10, x + 36, y + 11], fill=mix(wall, (0, 0, 0), .45))
                xx = x
                while xx < x + 33:
                    ww, hh = rnd.randint(2, 5), rnd.randint(4, 9)
                    d.rectangle([xx, y + 10 - hh, xx + ww, y + 9], fill=rnd.choice(items))
                    xx += ww + rnd.randint(1, 2)
    elif kind == "rack":
        for x in range(8, w - 30, 40):
            y = rnd.choice([44, 50, 56])
            d.rectangle([x, y, x + 30, y + 1], fill=(120, 120, 130))
            d.line([x + 2, y, x + 2, y + 34], fill=(120, 120, 130))
            d.line([x + 28, y, x + 28, y + 34], fill=(120, 120, 130))
            for k in range(x + 3, x + 27, 3):
                d.rectangle([k, y + 2, k + 2, y + 2 + rnd.randint(14, 22)], fill=rnd.choice(items))
    elif kind == "table":
        for x in range(10, w - 24, 36):
            d.rectangle([x, 72, x + 22, 74], fill=mix(floor, (0, 0, 0), .4))
            d.rectangle([x + 10, 74, x + 12, 88], fill=mix(floor, (0, 0, 0), .5))
            for s in (-5, 23):
                d.rectangle([x + s, 66, x + s + 4, 88], fill=rnd.choice(items))
            d.ellipse([x + 7, 24, x + 15, 32], fill=(255, 226, 150))
            d.line([x + 11, 0, x + 11, 24], fill=(60, 60, 66))
    elif kind == "machine":
        for x in range(6, w - 18, 24):
            c = rnd.choice(items)
            d.rectangle([x, 40, x + 19, 88], fill=c)
            d.ellipse([x + 3, 56, x + 16, 69], fill=(60, 80, 110), outline=(230, 230, 236))
            d.rectangle([x + 3, 43, x + 12, 47], fill=(230, 230, 236))
    elif kind == "arcade":
        for x in range(6, w - 18, 22):
            c = rnd.choice(items)
            d.rectangle([x, 34, x + 15, 90], fill=mix(c, (10, 10, 20), .45))
            d.rectangle([x + 2, 42, x + 13, 56], fill=c)
            d.rectangle([x + 1, 35, x + 14, 40], fill=mix(c, (255, 255, 255), .5))
            d.rectangle([x + 2, 62, x + 13, 65], fill=(230, 230, 240))
    for _ in range(people):
        person(d, rnd.randint(10, w - 20), rnd.randint(94, 104), rnd.choice([2, 2, 3]), rnd)
    ov = Image.new("RGB", (w, h), (190, 215, 240))
    mk = Image.new("L", (w, h), 26)
    md = ImageDraw.Draw(mk)
    for k in range(0, w, 90):
        md.polygon([(k + 30, 0), (k + 58, 0), (k + 18, h), (k - 10, h)], fill=70)
    im.paste(ov, (0, 0), mk)
    d = ImageDraw.Draw(im)
    for i in range(panes + 1):
        x = min(w - 3, int(i * w / panes))
        d.rectangle([x - 1, 0, x + 2, h], fill=frame)
    d.rectangle([0, 0, w, 3], fill=frame)
    d.rectangle([0, h - 5, w, h], fill=frame)
    save(im, name, 3)


def doors(name, frame, glass, bar=(220, 224, 230), text=None):
    im, d = canvas(64, 80, frame)
    for x in (4, 34):
        d.rectangle([x, 4, x + 25, 77], fill=glass)
        d.polygon([(x + 14, 4), (x + 22, 4), (x + 8, 77), (x, 77)], fill=mix(glass, (255, 255, 255), .22))
    d.rectangle([24, 38, 26, 54], fill=bar)
    d.rectangle([37, 38, 39, 54], fill=bar)
    if text:
        d.rectangle([8, 20, 24, 27], fill=(240, 240, 240))
        ctext(d, (7, 19, 26, 28), text, 7, (200, 30, 40), shadow=False)
    save(im, name, 4)


def sign(name, text, bg, fg, w=512, h=128, path=SANSB, border=None, pad=.12, stroke=0, sf=None):
    im, d = canvas(w, h, bg)
    if border:
        d.rectangle([4, 4, w - 5, h - 5], outline=border, width=6)
    p = int(h * pad)
    fit(d, (p * 2, p, w - p * 2, h - p), text, path, fg, stroke=stroke, stroke_fill=sf)
    save(im, "sign_" + name, 1)


def stencil(im, box, n, bg):
    """Cuts the thin bridges of a stencil typeface."""
    d = ImageDraw.Draw(im)
    x0, y0, x1, y1 = box
    for i in range(n):
        x = x0 + (i + .5) * (x1 - x0) / n
        d.rectangle([x - 2, y0, x + 1, y1], fill=bg)


def brand_signs():
    # TJ Maxx: red lettering on a plain cream storefront
    im, d = canvas(1024, 256, (244, 238, 226))
    f1 = F(SANSBI, 236)
    red = (200, 16, 46)
    x = 60
    for t, f, y in (("T", f1, 4), ("J", f1, 4)):
        d.text((x, y), t, font=f, fill=red)
        x += d.textlength(t, font=f) - 6
        d.ellipse([x, 196, x + 30, 226], fill=red)
        x += 40
    d.text((x + 2, 32), "maxx", font=F(SANSBI, 208), fill=red)
    save(im, "sign_tjmaxx", 1)
    # Home Depot: white stencil letters on orange, square badge with the lettering climbing across it
    O = COLORS["hd_orange"]
    im, d = canvas(1024, 160, O)
    fit(d, (24, 22, 1000, 138), "THE HOME DEPOT", SANSB, (255, 255, 255))
    save(im, "sign_homedepot", 1)
    im, d = canvas(512, 512, O)
    layer = Image.new("L", (760, 420), 0)
    ld = ImageDraw.Draw(layer)
    for i, (t, h) in enumerate((("THE", 76), ("HOME", 138), ("DEPOT", 138))):
        fit(ld, (20, [0, 100, 262][i], 740 if i else 260, [0, 100, 262][i] + h), t, SANSB, 255)
    for x in range(60, 760, 92):
        ld.rectangle([x, 96, x + 5, 420], fill=0)
    r = layer.rotate(38, expand=True, resample=Image.BICUBIC)
    r = r.resize((int(r.width * .60), int(r.height * .60)))
    im.paste((255, 255, 255), ((512 - r.width) // 2, (512 - r.height) // 2), r)
    ImageDraw.Draw(im).rectangle([6, 6, 505, 505], outline=(255, 255, 255), width=8)
    save(im, "sign_hdbadge", 1)
    # Artist store
    im, d = canvas(1024, 224, (250, 246, 236))
    cols = [(232, 72, 84), (250, 150, 40), (246, 204, 52), (70, 180, 100), (50, 130, 220), (140, 80, 210)]
    f = F(SERIFBI, 150)
    t = "The Artist Store"
    x = (1024 - d.textlength(t, font=f)) / 2
    for i, ch in enumerate(t):
        d.text((x, 18), ch, font=f, fill=cols[i % 6])
        x += d.textlength(ch, font=f)
    for i, c in enumerate(cols):
        d.ellipse([92 + i * 146, 184, 92 + i * 146 + 110, 208], fill=c)
    save(im, "sign_artist", 1)


def wall_art():
    # rainbow brush stroke mural for the side of the artist store
    im, d = canvas(256, 96, (246, 242, 232))
    cols = [(232, 72, 84), (250, 150, 40), (246, 204, 52), (70, 180, 100), (50, 130, 220), (140, 80, 210)]
    for i, c in enumerate(cols):
        for x in range(0, 256):
            y = 30 + i * 7 + 14 * math.sin(x / 34.0 + .3) * (1 - x / 420)
            if x > 214 + (i * 37 % 26):
                continue
            d.rectangle([x, y, x, y + 7], fill=mix(c, (255, 255, 255), .12 if (x * 7 + i) % 5 == 0 else 0))
    for i, (x, l) in enumerate(((40, 14), (92, 20), (150, 10), (188, 16))):
        d.rectangle([x, 70, x + 3, 74 + l], fill=cols[5])
    save(im, "mural_brush", 4)
    # a framed canvas: the Moon over the town, thickly painted
    im, d = canvas(96, 72, (24, 34, 90))
    rnd = random.Random(8)
    for _ in range(420):
        x, y = rnd.randrange(96), rnd.randrange(56)
        a = math.atan2(y - 22, x - 66)
        c = mix((30, 50, 130), (120, 170, 230), rnd.random())
        d.line([x, y, x - 5 * math.sin(a), y + 5 * math.cos(a)], fill=c)
    d.ellipse([54, 8, 82, 36], fill=(250, 230, 150))
    d.ellipse([58, 12, 78, 32], fill=(255, 246, 200))
    for x in range(0, 96, 9):
        h = rnd.randint(8, 20)
        d.rectangle([x, 72 - h, x + 8, 72], fill=(16, 20, 44))
        d.point((x + 3, 72 - h + 4), fill=(255, 220, 110))
        d.rectangle([x + 4, 72 - h + 6, x + 5, 72 - h + 7], fill=(255, 220, 110))
    save(im, "canvas_moon", 4)
    # aisle seen through the warehouse store's doorway
    im, d = canvas(160, 96, (70, 66, 62))
    O = COLORS["hd_orange"]
    d.polygon([(0, 96), (160, 96), (92, 48), (68, 48)], fill=(150, 146, 140))
    for s in (0, 1):
        for k in range(6):
            x0 = k * 11 if s == 0 else 160 - k * 11
            x1 = x0 + 10 if s == 0 else x0 - 10
            top, bot = 8 + k * 6, 94 - k * 7
            d.rectangle([min(x0, x1), top, max(x0, x1), bot], fill=(50, 46, 44))
            d.rectangle([min(x0, x1), top, min(x0, x1) + 1, bot], fill=O)
            rr = random.Random(k + s * 9)
            for y in range(top + 2, bot - 4, 8):
                d.rectangle([min(x0, x1) + 2, y, max(x0, x1) - 1, y + 5], fill=rr.choice([(196, 152, 96), (230, 226, 214), (90, 130, 170), (200, 60, 50), (120, 150, 80)]))
                d.rectangle([min(x0, x1), y + 6, max(x0, x1), y + 6], fill=O)
    for k in range(5):
        d.rectangle([62 + k * 3, 6 + k * 9, 98 - k * 3, 8 + k * 9], fill=(255, 252, 232))
    rnd = random.Random(3)
    person(d, 60, 90, 2, rnd)
    person(d, 96, 80, 2, rnd)
    save(im, "aisle", 4)
    # Backrooms: wallpaper, carpet, ceiling tiles, each in three stages of going dark
    for k, dim, wear in (("", .95, 5), ("2", .5, 11), ("3", .2, 16)):
        c = lambda *v: tuple(int(q * dim) for q in v)
        rnd = random.Random("rooms" + k)
        im, d = canvas(64, 64, c(206, 186, 92))
        for x in range(0, 64, 8):
            d.line([x, 0, x, 64], fill=c(190, 168, 78))
            for y in range((x // 8 % 2) * 8, 64, 16):
                d.polygon([(x + 4, y), (x + 6, y + 4), (x + 4, y + 8), (x + 2, y + 4)], fill=c(193, 172, 80))
        for _ in range(wear):                                # damp running down from the ceiling
            x, w, h = rnd.randrange(60), rnd.randint(1, 3), rnd.randint(8, 40)
            d.rectangle([x, 0, x + w, h], fill=c(150, 128, 58))
            d.rectangle([x, h, x + w - 1, h + 6], fill=c(170, 148, 68))
        for _ in range(wear // 3):                           # paper coming off
            x, y = rnd.randrange(50), rnd.randrange(20, 54)
            d.polygon([(x, y), (x + 9, y + 1), (x + 6, y + 8), (x + 1, y + 5)], fill=c(120, 106, 74))
        save(im, "back_wall" + k, 4)
        im, d = canvas(64, 64, c(206, 198, 150))
        for q in (0, 32):
            d.line([q, 0, q, 64], fill=c(130, 122, 84))
            d.line([0, q, 64, q], fill=c(130, 122, 84))
        d.ellipse([36, 6, 58, 26], fill=c(168, 146, 88))
        if k:
            d.rectangle([1, 33, 31, 63], fill=(8, 8, 6))     # a tile is missing
        save(im, "back_ceiling" + k, 4)
        speck("back_carpet" + k, c(156, 134, 66), int(9 * dim) + 1, extra=lambda d, r, s: [d.ellipse([a, b, a + w, b + h], fill=c(116, 96, 44)) for a, b, w, h in ((4, 8, 20, 12), (36, 34, 14, 18), (20, 48, 12, 7))])
    for n, q in (("back_black", (9, 8, 6)), ("back_skirt", (112, 94, 44)), ("back_lamp", (255, 250, 206))):
        save(canvas(16, 16, q)[0], n, 1)

    def streaks(d, r, s):
        for _ in range(34):
            x, w, h = r.randrange(s), r.randint(1, 3), r.randint(10, 90)
            d.rectangle([x, 0, x + w, h], fill=r.choice([(138, 128, 106), (124, 116, 98), (146, 134, 108)]))
        for _ in range(30):
            x, h = r.randrange(s), r.randint(4, 22)
            d.rectangle([x, s - h, x + 3, s], fill=(118, 112, 94))
    speck("stucco_grim", (164, 154, 130), 6, 128, 2, 4, streaks)


def make_textures():
    rnd = random.Random(11)
    for n, c in COLORS.items():
        solid(n, c)
    # ground
    speck("grass", (92, 142, 66), 9, 128, 2, 4, lambda d, r, s: [d.point((r.randrange(s), r.randrange(s)), fill=r.choice([(120, 168, 84), (74, 120, 54), (108, 156, 72)])) for _ in range(1500)])
    speck("asphalt_road", (74, 76, 82), 5, 128, 1, 4, lambda d, r, s: [d.line([x, y, x + r.randint(-14, 14), y + r.randint(4, 18)], fill=(62, 64, 70)) for x, y in [(r.randrange(s), r.randrange(s)) for _ in range(7)]])
    speck("asphalt_lot", (98, 100, 106), 6, 128, 1, 4)

    def joints(d, r, s):
        for k in (0, 32):
            d.line([k, 0, k, s], fill=(150, 148, 142))
            d.line([0, k, s, k], fill=(150, 148, 142))
    speck("sidewalk", (184, 182, 176), 5, 64, 1, 4, joints)

    def pavers(d, r, s):
        for y in range(0, s, 8):
            for x in range(0, s, 16):
                d.rectangle([x + y % 16, y, x + y % 16 + 14, y + 6], fill=jit((196, 188, 178), 10, r))
    speck("pavers", (160, 152, 144), 0, 64, 64, 4, pavers)
    speck("pond", (76, 134, 176), 6, 64, 2, 4, lambda d, r, s: [d.line([x, y, x + 8, y], fill=(150, 196, 222)) for x, y in [(r.randrange(s - 8), r.randrange(s)) for _ in range(26)]])
    speck("mulch", (112, 82, 58), 14, 64, 2, 4)
    speck("leafy", (84, 138, 62), 16, 64, 4, 4, lambda d, r, s: [d.rectangle([x, y, x + 1, y + 1], fill=(134, 180, 92)) for x, y in [(r.randrange(s), r.randrange(s)) for _ in range(90)]])
    speck("leafy_gold", (120, 146, 58), 16, 64, 4, 4)
    speck("pine", (46, 92, 60), 12, 64, 4, 4, lambda d, r, s: [d.rectangle([x, y, x + 1, y + 1], fill=(76, 124, 82)) for x, y in [(r.randrange(s), r.randrange(s)) for _ in range(80)]])
    speck("forest", (62, 104, 54), 14, 128, 4, 4, lambda d, r, s: [d.rectangle([x, y, x + 5, y + 5], fill=r.choice([(48, 86, 46), (76, 120, 62)])) for x, y in [(r.randrange(s), r.randrange(s)) for _ in range(150)]])
    # walls
    brick("brick", (160, 78, 60), (196, 184, 170), rnd)
    brick("brick_dark", (108, 62, 58), (140, 128, 122), rnd)
    brick("brick_tan", (200, 172, 132), (222, 212, 194), rnd)
    brick("brick_white", (226, 222, 214), (196, 192, 184), rnd)
    speck("stucco_cream", (236, 226, 204), 4, 64, 2, 4)
    speck("stucco_beige", (212, 200, 176), 5, 64, 2, 4)
    speck("stucco_grey", (188, 190, 194), 5, 64, 2, 4)
    speck("concrete_wall", (176, 176, 172), 6, 64, 2, 4, lambda d, r, s: [d.line([0, 0, s, 0], fill=(146, 146, 142)), d.line([0, 0, 0, s], fill=(146, 146, 142))])
    for n in ("siding_blue", "siding_sage", "siding_yellow", "siding_white", "siding_rose"):
        siding(n + "_w", COLORS[n])
    for n, c in (("shingle_grey", (92, 94, 104)), ("shingle_brown", (110, 82, 68)), ("shingle_red", (140, 70, 62))):
        im, d = canvas(32, 32, c)
        for r in range(4):
            for k in range(-1, 5):
                d.rectangle([k * 8 + r % 2 * 4, r * 8, k * 8 + r % 2 * 4 + 6, r * 8 + 6], fill=jit(c, 12, rnd))
        save(im, n, 4)
    speck("roof_flat", (150, 152, 158), 5, 64, 2, 4)
    im, d = canvas(32, 32, (206, 210, 216))
    for x in range(0, 32, 4):
        d.line([x, 0, x, 32], fill=(170, 176, 186))
    save(im, "corrugated", 4)
    im, d = canvas(64, 64, (238, 238, 240))
    for x in range(0, 64, 16):
        d.rectangle([x, 0, x + 7, 64], fill=(206, 44, 48))
    save(im, "awning_red", 4)
    im, d = canvas(64, 64, (238, 238, 240))
    for x in range(0, 64, 16):
        d.rectangle([x, 0, x + 7, 64], fill=(40, 110, 90))
    save(im, "awning_green", 4)
    im, d = canvas(64, 64, (238, 238, 240))
    for x in range(0, 64, 16):
        d.rectangle([x, 0, x + 7, 64], fill=(50, 90, 180))
    save(im, "awning_blue", 4)
    # windows
    window("win_white", (240, 240, 238), (226, 200, 170))
    window("win_white_b", (240, 240, 238), (150, 176, 200))
    window("win_dark", (50, 52, 60), None)
    window("win_lit", (240, 240, 238), (240, 180, 110), lit=True)
    window("win_wide", (62, 66, 78), (214, 208, 196), w=72, h=56)
    # office tower skin: one tile = 4 floors x 6 bays
    for nm, g, fr in (("tower_blue", (96, 140, 184), (206, 214, 224)), ("tower_dark", (58, 78, 108), (86, 94, 112)), ("tower_warm", (120, 130, 140), (206, 178, 146))):
        im, d = canvas(96, 64, fr)
        for r in range(4):
            for c in range(6):
                q = mix(g, (190, 216, 240), rnd.random() * .45)
                if rnd.random() < .12:
                    q = (250, 226, 160)
                d.rectangle([c * 16 + 2, r * 16 + 3, c * 16 + 13, r * 16 + 13], fill=q)
                d.line([c * 16 + 4, r * 16 + 11, c * 16 + 9, r * 16 + 4], fill=mix(q, (255, 255, 255), .3))
        save(im, nm, 4)
    im, d = canvas(64, 48, (224, 226, 228))
    for y in range(0, 48, 12):
        d.line([0, y, 64, y], fill=(178, 182, 188))
    for x in range(0, 64, 16):
        d.rectangle([x + 3, 3, x + 12, 8], fill=(120, 150, 180))
    save(im, "garage", 4)
    im, d = canvas(32, 64, (132, 60, 50))
    for y in (6, 34):
        for x in (4, 18):
            d.rectangle([x, y, x + 9, y + 20], outline=(96, 40, 34))
    d.rectangle([26, 32, 28, 35], fill=(230, 200, 90))
    save(im, "frontdoor", 4)
    doors("doors_glass", (60, 64, 76), (98, 132, 160), text="OPEN")
    doors("doors_red", (170, 24, 40), (120, 150, 170))
    # shop interiors
    mixc = [(206, 60, 60), (60, 110, 190), (240, 200, 70), (80, 160, 100), (230, 230, 226), (160, 90, 190), (240, 140, 60)]
    interior("shop_tj", (240, 230, 214), (206, 196, 182), [(190, 40, 60), (50, 70, 120), (230, 190, 170), (90, 90, 100), (240, 240, 236), (120, 160, 140), (220, 160, 60)], kind="rack", people=4)
    interior("shop_art", (250, 244, 230), (190, 150, 108), mixc, people=2)
    interior("shop_book", (214, 180, 136), (140, 96, 66), [(140, 40, 40), (40, 70, 120), (50, 110, 70), (200, 170, 90), (90, 60, 110), (230, 220, 200)], people=2)
    interior("shop_food", (236, 196, 140), (150, 90, 66), [(180, 40, 40), (120, 70, 50)], kind="table", people=4)
    interior("shop_diner", (180, 226, 226), (220, 220, 224), [(206, 44, 60), (206, 44, 60)], kind="table", people=4)
    interior("shop_wash", (214, 232, 240), (196, 206, 214), [(240, 242, 246), (214, 222, 232)], kind="machine", people=2)
    interior("shop_arcade", (40, 24, 70), (30, 24, 48), [(240, 60, 160), (60, 200, 240), (120, 240, 90), (250, 200, 60)], kind="arcade", people=4)
    interior("shop_mart", (240, 242, 240), (200, 204, 206), mixc, people=2)
    brand_signs()
    wall_art()
    # other signs
    sign("garden", "GARDEN CENTER", COLORS["hd_orange"], (255, 255, 255), 512, 80)
    sign("pro", "PRO  LUMBER", COLORS["hd_orange"], (255, 255, 255), 512, 80)
    sign("moonpie", "MOON PIZZA", (190, 40, 40), (255, 236, 190), path=SERIFB, border=(255, 214, 120))
    sign("books", "GRAVITY BOOKS", (36, 60, 48), (236, 214, 150), path=SERIFB, border=(236, 214, 150))
    sign("wash", "SPIN CYCLE LAUNDRY", (32, 110, 190), (255, 255, 255), border=(150, 220, 255))
    sign("arcade", "STARCADE", (30, 16, 60), (90, 240, 255), stroke=5, sf=(240, 60, 170), border=(240, 60, 170))
    sign("donut", "ORBIT DONUTS", (250, 170, 196), (110, 54, 44), border=(255, 240, 246))
    sign("diner", "CRATER DINER", (206, 44, 60), (255, 250, 236), path=SANSBI, border=(180, 230, 230))
    sign("gas", "COMET GAS", (20, 90, 170), (255, 220, 70), path=SANSBI)
    sign("prices", "REGULAR\n3.19\nDIESEL\n3.84", (24, 26, 34), (255, 220, 70), 160, 256, pad=.04)
    sign("cafe", "TIDE & STAR CAFE", (72, 52, 44), (250, 232, 206), path=SERIFBI)
    sign("flowers", "PETAL PUSHERS", (240, 232, 222), (190, 70, 120), path=SERIFBI, border=(120, 170, 110))
    sign("llaso", "LLASO", (18, 20, 44), PURPLE, 512, 160, border=GREEN)
    sign("llaso2", "LUNAR LOGISTICS", (18, 20, 44), (240, 243, 255), 512, 72)
    sign("tank", "LLASO", (236, 238, 242), PURPLE, 512, 128)
    sign("bus", "BUS", (28, 84, 180), (255, 255, 255), 128, 128)
    for nm, t in (("st_apollo", "APOLLO AVE"), ("st_tranq", "TRANQUILITY BLVD"), ("st_orbit", "ORBIT LN"), ("st_luna", "LUNA ST"), ("st_crater", "CRATER CT")):
        sign(nm, t, (22, 110, 70), (255, 255, 255), 512, 96, border=(255, 255, 255))
    im, d = canvas(128, 128, (150, 160, 170))
    d.regular_polygon((64, 64, 63), 8, rotation=22.5, fill=(255, 255, 255))
    d.regular_polygon((64, 64, 57), 8, rotation=22.5, fill=(200, 26, 34))
    fit(d, (18, 42, 110, 86), "STOP", SANSB, (255, 255, 255))
    save(im, "sign_stop", 1)
    # US flag for the forecourt
    im, d = canvas(76, 40, (240, 240, 244))
    for i in range(0, 13, 2):
        d.rectangle([0, i * 40 / 13, 76, (i + 1) * 40 / 13 - 1], fill=(190, 30, 50))
    d.rectangle([0, 0, 31, 21], fill=(40, 54, 110))
    for y in range(3, 20, 4):
        for x in range(3 + (y // 4 % 2) * 2, 30, 5):
            d.point((x, y), fill=(255, 255, 255))
    save(im, "flag_us", 4)
    im, d = canvas(76, 40, (18, 20, 44))
    d.rectangle([0, 34, 76, 40], fill=GREEN)
    ctext(d, (4, 4, 72, 32), "LLASO", 24, PURPLE, shadow=False)
    save(im, "flag_llaso", 4)
    # poster for the bus stop
    im, d = canvas(64, 96, (24, 24, 60))
    d.ellipse([12, 18, 52, 58], fill=(214, 216, 226))
    for a, b, r in ((22, 28, 4), (36, 40, 6), (40, 26, 3)):
        d.ellipse([a - r, b - r, a + r, b + r], fill=(184, 188, 202))
    ctext(d, (2, 66, 62, 90), "NEXT STOP\nTHE MOON", 11, (255, 220, 120), shadow=False)
    save(im, "poster_moon", 4)
    # chain/iron fence uses solid bars; plush face
    SK = COLORS["plush_skin"]
    im, d = canvas(64, 56, SK)
    for cx in (18, 45):
        s = -1 if cx < 32 else 1
        d.ellipse([cx - 7, 21, cx + 7, 39], fill=(84, 46, 58))
        d.ellipse([cx - 5, 24, cx + 5, 38], fill=(196, 96, 70))
        d.ellipse([cx - 4, 31, cx + 4, 37], fill=(255, 190, 140))
        d.ellipse([cx - 5, 23, cx - 1, 28], fill=(255, 255, 255))
        d.ellipse([cx + 2, 32, cx + 4, 34], fill=(255, 255, 255))
        d.line([(cx + s * 6, 28), (cx + s * 9, 30)], fill=(84, 46, 58), width=1)
        d.arc([cx - 5, 14, cx + 5, 22], 215, 325, fill=(160, 100, 90))
        d.ellipse([cx + s * 4 - 5, 40, cx + s * 4 + 5, 44], fill=(255, 160, 160))
    d.pieslice([27, 37, 36, 47], 0, 180, fill=(214, 84, 92))
    save(im, "plush_face", 4)
    save_palette()
