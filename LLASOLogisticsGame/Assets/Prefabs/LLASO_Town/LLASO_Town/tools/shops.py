"""The four requested buildings and the other shops. Front = +Z, origin = middle of the front at the ground."""
from kit import *  # noqa: F401,F403
from plushparts import ball


def tj_maxx():
    m = Model("TJMaxx")
    W, D, H = 38, 26, 7.6
    f, r, l, b = shell(m, W, D, H, "m_stucco_cream", trim="m_maroon", sides="m_stucco_beige")
    f.box("m_brick_tan", -W / 2, 0, W / 2, 1.1, 0, .14)
    # tall entrance portal with the sign
    f.box("m_stucco_cream", -9, 0, -6.4, 10.4, 0, 1.6, skip=())
    f.box("m_stucco_cream", 6.4, 0, 9, 10.4, 0, 1.6, skip=())
    f.box("m_stucco_cream", -6.4, 4.6, 6.4, 10.4, -.6, 1.6, skip=())
    f.box("m_tj_red", -9.3, 10.4, 9.3, 10.95, -.8, 1.9, skip=())
    f.sign("m_sign_tjmaxx", 0, 5.35, 12.2, 3.05 * 1.1, 1.78, edge="m_cream")
    f.box("m_tj_red", -6.4, 4.1, 6.4, 4.6, 0, 2.6, skip=())
    f.pic("m_shop_tj", -4.35, .15, 4.0, 3.9, .1, (0, 0, .4, 1))
    f.pic("m_shop_tj", 4.35, .15, 4.0, 3.9, .1, (.6, 0, 1, 1))
    for a in (-1.2, 1.2):
        f.pic("m_doors_red", a, .05, 2.2, 2.9, .12)
    f.box("m_tj_red", -2.35, 2.95, 2.35, 3.15, 0, .3)
    # side windows: clothes on rails
    for a, uv in ((-14, (0, 0, .5, 1)), (14, (.5, 0, 1, 1))):
        f.pic("m_shop_tj", a, 1.1, 7.6, 3.1, .08, uv)
        f.box("m_tj_red", a - 4, 4.35, a + 4, 4.7, 0, 1.3, skip=())
        f.box("m_white", a - 3.95, .98, a + 3.95, 1.1, 0, .3)
        f.box("m_stucco_beige", a - 4, 5.4, a + 4, 7, 0, .1)
    for a in (-18.6, -10, 10, 18.6):
        f.box("m_stucco_beige", a - .4, 0, a + .4, 8.3, 0, .3)
    for q in (r, l):
        for a in (-9, -3, 3, 9):
            q.box("m_stucco_cream", a - .35, 0, a + .35, 8.0, 0, .2)
        q.box("m_tj_red", -13, 6.2, 13, 6.5, 0, .08)
    for x, z in ((-11, -8), (-4, -15), (5, -9), (12, -17)):
        ac_unit(m, x, H, z, 1.2)
    for i in range(4):                                                   # shopping carts by the door
        cart(m, 8.3 + i * .38 + 1.8, 1.1, "m_tj_red")
    for a in (-5.2, 5.2):
        m.cylinder(-a, 2.9, .45, .0, .75, "m_offwhite", n=10, r_top=.55, cap="m_mulch")
        ball(m, "m_leafy", (-a, 1.15, 2.9), (.6, .6, .6), nu=8, nv=6)
    return m


def cart(m, x, z, c):
    m.box(x - .17, .45, z - .4, x + .17, .95, z + .4, "m_galv", faces={"+y": "m_steel_dark"})
    m.box(x - .24, 1.0, z - .5, x + .24, 1.06, z - .44, c)
    m.box(x - .15, .1, z - .35, x + .15, .16, z + .35, "m_steel_dark")
    m.box(x - .02, .16, z - .3, x + .02, .45, z - .26, "m_galv")


def home_depot():
    m = Model("HomeDepot")
    O = "m_hd_orange"
    W, D, H = 50, 38, 9.4
    f, r, l, b = shell(m, W, D, H, "m_stucco_beige", trim=O, sides="m_concrete_wall")
    f.box(O, -W / 2, 7.4, W / 2, 9.4, 0, .12)
    f.box("m_tan", -W / 2, 0, W / 2, 1.2, 0, .12)
    # main entrance: gabled portal carrying the big sign
    x = 8.5
    f.box("m_stucco_beige", -x, 0, -x + 1.6, 9.2, 0, 3, skip=())
    f.box("m_stucco_beige", x - 1.6, 0, x, 9.2, 0, 3, skip=())
    f.box("m_stucco_beige", -x + 1.6, 4.8, x - 1.6, 9.2, 0, 3, skip=())
    gable(m, -x, x, -1.2, 3.0, 9.2, 3.2, "m_galv", "m_stucco_beige", along="z", over=.4)
    f.sign("m_sign_homedepot", 0, 5.5, 15.4, 2.41, 3.2, edge=O)
    f.sign("m_sign_hdbadge", 0, 8.35, 2.7, 2.7, 3.3, edge=O)
    for a in (-3.2, 3.2):
        f.pic("m_aisle", a, .05, 5.6, 4.1, .1)
        f.box("m_steel_dark", a - 2.9, 4.15, a + 2.9, 4.4, 0, .3)
    for a in (-6.15, 0, 6.15):
        f.box("m_steel_dark", a - .14, 0, a + .14, 4.4, 0, .3)
    # lumber entrance on the left, plain bays between
    f.pic("m_aisle", -18, .05, 6.4, 4.6, .1)
    f.box(O, -21.5, 4.7, -14.5, 5.8, 0, .9, front="m_sign_pro", skip=())
    f.box("m_steel_dark", -21.4, 0, -21.1, 4.7, 0, .3)
    f.box("m_steel_dark", -14.9, 0, -14.6, 4.7, 0, .3)
    for a in (-23.4, -11, 11.2, 17.5, 23.6):
        f.box("m_tan", a - .5, 0, a + .5, 7.4, 0, .3)
    f.pic("m_win_wide", 14.4, 1.4, 4.6, 2.6, .05)
    f.pic("m_win_wide", 20.6, 1.4, 4.6, 2.6, .05)
    for q in (r, l):
        for a in range(-16, 17, 8):
            q.box("m_stucco_beige", a - .4, 0, a + .4, 9.4, 0, .22)
        q.box(O, -D / 2, 7.4, D / 2, 9.4, 0, .1)
    for X in (-16, -6, 6, 16):
        for z in (-9, -24):
            ac_unit(m, X, H, z, 1.5)
    # what's always stacked out front
    for i, a in enumerate((-10.6, -12.2)):
        for k in range(5):
            m.box(-a - .7, .1 + k * .3, .5, -a + .7, .34 + k * .3, 3.9, "m_wood" if k % 2 else "m_tan")
    for i in range(6):
        cart(m, 9.6 + i * .42, 1.4, O)
    for i in range(4):                                                   # grills
        X = -11.6 - i * 1.5
        m.box(X - .5, .55, .7, X + .5, .95, 1.3, "m_black")
        ball(m, "m_red" if i % 2 else "m_black", (X, .95, 1.0), (.5, .32, .3), nu=8, nv=6, keep=lambda a, b, c: b > 0)
        for s in (-.4, .4):
            m.box(X + s - .04, 0, .96, X + s + .04, .55, 1.04, "m_steel_dark")
    for i in range(3):                                                   # mowers
        X = -18.4 - i * 1.6
        m.box(X - .35, .2, .7, X + .35, .5, 1.5, O)
        m.box(X - .15, .5, .95, X + .15, .7, 1.25, "m_black")
        for sx in (-.4, .4):
            for zz in (.8, 1.4):
                pipe(m, (X + sx - .05, .16, zz), (X + sx + .05, .16, zz), .16, "m_black", n=8)
        strut(m, (X - .25, .4, .75), (X - .25, 1.1, .1), .05, "m_steel_dark")
        strut(m, (X + .25, .4, .75), (X + .25, 1.1, .1), .05, "m_steel_dark")
        strut(m, (X - .25, 1.1, .1), (X + .25, 1.1, .1), .05, "m_steel_dark")
    # garden centre: fenced, shaded, full of plants (on the viewer's right)
    g0, g1 = -W / 2 - 12, -W / 2
    for X in (g0, (g0 + g1) / 2):
        for z in (0, -9, -18):
            m.box(X - .15, 0, z - .15, X + .15, 4.4, z + .15, "m_steel_dark")
    for k in range(6):
        z = -1.5 - k * 3
        m.box(g0, 4.4, z - 1.1, g1, 4.5, z + 1.1, "m_white" if k % 2 else "m_mint")
    gf = Wall(m, ((g0 + g1) / 2, 0, .2), (0, 0, 1))
    gf.sign("m_sign_garden", 0, 4.6, 10, 1.56, .3, edge=O)
    for i in range(25):
        X = g0 + i * .5
        m.box(X - .025, 0, -.02, X + .025, 2.4, .03, "m_steel_dark")
    for y in (.3, 2.35):
        m.box(g0, y, -.04, g1, y + .07, .05, "m_steel_dark")
    rnd = random.Random(5)
    for row in range(4):
        z = -2.2 - row * 4
        m.box(g0 + .8, .5, z - .6, g1 - .8, .62, z + .6, "m_wood")
        for i in range(11):
            X = g0 + 1.2 + i * .96
            c = rnd.choice(["m_flower_r", "m_flower_y", "m_flower_p", "m_leafy", "m_pink"])
            m.cylinder(X, z, .16, .62, .85, "m_brown", n=6)
            ball(m, "m_leafy", (X, 1.0, z), (.26, .22, .26), nu=6, nv=4)
            ball(m, c, (X, 1.18, z), (.2, .14, .2), nu=6, nv=4)
    return m


def artist_store():
    m = Model("ArtistStore")
    W, D, H = 18, 14, 7.2
    cols = ["m_red", "m_orange", "m_yellow", "m_green", "m_blue", "m_purple"]
    f, r, l, b = shell(m, W, D, H, "m_brick_white", trim="m_steel_dark", tile=2.4)
    f.pic("m_shop_art", -4.6, .7, 7.2, 2.9, .06, (0, 0, .5, 1))
    f.pic("m_shop_art", 4.6, .7, 7.2, 2.9, .06, (.5, 0, 1, 1))
    f.box("m_wood", -8.4, .5, -1.0, .7, 0, .3)
    f.box("m_wood", 1.0, .5, 8.4, .7, 0, .3)
    f.pic("m_doors_glass", 0, .05, 1.8, 2.8, .07)
    for i in range(6):                                                   # awning in six paints
        f.awning(cols[i], -7 + i * 2.8, 4.45, 2.8, 1.5, .6)
    f.sign("m_sign_artist", 0, 5.1, 11.4, 2.5, .25)
    # giant pencils hold up the corners
    for s, c in ((-1, "m_yellow"), (1, "m_blue")):
        X = s * (W / 2 + .1)
        m.cylinder(X, .55, .5, .55, 7.6, c, n=6)
        m.cylinder(X, .55, .52, .0, .35, "m_pink", n=12)
        m.cylinder(X, .55, .53, .35, .55, "m_gold", n=12)
        m.cylinder(X, .55, .5, 7.6, 8.6, "m_sand", n=6, r_top=.16)
        m.cylinder(X, .55, .16, 8.6, 8.95, c, n=6, r_top=.0)
    for q in (l, r):
        q.pic("m_mural_brush", 0, 1.2, 12, 4.5, .04)
    # palette and brush on the roof
    P = Wall(m, (0, 0, -2.4), (0, 0, 1))
    n = 26
    ring_ = [(2.9 * math.cos(2 * math.pi * i / n) * (1 + .1 * math.cos(4 * math.pi * i / n)), 9.9 + 1.95 * math.sin(2 * math.pi * i / n)) for i in range(n)]
    for i in range(n):
        a, c = ring_[i], ring_[(i + 1) % n]
        for d, nn in ((.2, 1), (-.2, -1)):
            m.tri("m_wood", [P.p(0, 9.9, d), P.p(*a, d), P.p(*c, d)], (0, 0, nn))
        m.quad("m_wood_dark", [P.p(*a, -.2), P.p(*c, -.2), P.p(*c, .2), P.p(*a, .2)], (-(a[0] + c[0]), a[1] + c[1] - 19.8, 0))
    for i, c in enumerate(cols):
        t = math.radians(20 + i * 42)
        x, y, _ = P.p(1.9 * math.cos(t), 9.9 + 1.2 * math.sin(t))
        ball(m, c, (x, y, -2.2), (.46, .42, .22), nu=10, nv=6)
    x, y, _ = P.p(1.1, 9.0)
    ball(m, "m_brick_white", (x, y, -2.2), (.4, .3, .03), nu=10, nv=6)
    pipe(m, (3.6, 8.2, -2.0), (-1.4, 11.6, -2.0), .1, "m_wood_dark", n=8)
    pipe(m, (-1.4, 11.6, -2.0), (-2.0, 12.0, -2.0), .14, "m_chrome", n=8)
    pipe(m, (-2.0, 12.0, -2.0), (-2.9, 12.6, -2.0), .2, "m_red", n=8)
    for s in (-1.5, 1.5):
        m.box(s - .08, H, -2.5, s + .08, 9, -2.3, "m_steel_dark")
    # an easel outside with the Moon on it, and paint tins
    easel(m, 5.6, 2.4)
    easel(m, -6.2, 2.6)
    for i, c in enumerate(cols[:4]):
        m.cylinder(3.0 + i * .42, 1.9, .17, 0, .4, "m_chrome", n=8, cap=c)
    ac_unit(m, 4, H, -9)
    return m


def easel(m, x, z):
    for s in (-1, 1):
        strut(m, (x + s * .55, 0, z + .25), (x + s * .1, 2.1, z - .1), .07, "m_wood")
    strut(m, (x, 0, z - .8), (x, 2.0, z - .12), .07, "m_wood")
    m.box(x - .7, .85, z + .02, x + .7, .92, z + .2, "m_wood")
    m.box(x - .74, .92, z + .05, x + .74, 2.04, z + .1, "m_offwhite")
    m.picture("m_canvas_moon", 1.36, 1.02, x, 1.48, z + .115)


def backrooms():
    """No name over the door. It is simply open, and yellow, and it gets darker the further in you look."""
    m = Model("TheBackrooms")
    W, D, H = 22, 20, 6.4
    wall, op = "m_stucco_grim", 5.4
    y1 = 3.5
    # shell with a real opening in the front
    f, r, l, b = Wall(m, (0, 0, 0), (0, 0, 1)), Wall(m, (W / 2, 0, -D / 2), (1, 0, 0)), Wall(m, (-W / 2, 0, -D / 2), (-1, 0, 0)), Wall(m, (0, 0, -D), (0, 0, -1))
    for q, L in ((r, D), (l, D), (b, W)):
        m.quad(wall, [q.p(-L / 2, 0), q.p(L / 2, 0), q.p(L / 2, H + .6), q.p(-L / 2, H + .6)], q.n, [(0, 0), (L / 7, 0), (L / 7, 1), (0, 1)])
    for a0, y0, a1, yy in ((-W / 2, 0, -op, H + .6), (op, 0, W / 2, H + .6), (-op, y1, op, H + .6)):
        m.quad(wall, [f.p(a0, y0), f.p(a1, y0), f.p(a1, yy), f.p(a0, yy)], f.n, [(a0 / 7, y0 / 7), (a1 / 7, y0 / 7), (a1 / 7, yy / 7), (a0 / 7, yy / 7)])
    m.quad("m_roof_flat", [(-W / 2, H, 0), (W / 2, H, 0), (W / 2, H, -D), (-W / 2, H, -D)], UP, [(0, 0), (6, 0), (6, 5), (0, 5)])
    f.box("m_midgrey", -W / 2 - .1, H + .6, W / 2 + .1, H + .8, -.3, .1, skip=())
    f.box("m_brown", -W / 2, 0, -op, .5, 0, .06)
    f.box("m_brown", op, 0, W / 2, .5, 0, .06)
    for a0, a1 in ((-op - .16, -op), (op, op + .16)):
        f.box("m_steel_dark", a0, 0, a1, y1 + .16, -.3, .12, skip=())
    f.box("m_steel_dark", -op, y1, op, y1 + .16, -.3, .12, skip=())
    # inside, in three stages: lit, half lit, hardly lit. These pictures aren't touched by the sun, see TownBuilder.
    edge = [0, -6.0, -11.5, -17.0]
    zone = lambda z: "" if z > edge[1] else "2" if z > edge[2] else "3"
    for i in range(3):
        k, z0, z1 = ("", "2", "3")[i], edge[i], edge[i + 1]
        m.quad("m_back_carpet" + k, [(-10, .03, z0), (10, .03, z0), (10, .03, z1), (-10, .03, z1)], UP, [(-10 / 2.5, z0 / 2.5), (10 / 2.5, z0 / 2.5), (10 / 2.5, z1 / 2.5), (-10 / 2.5, z1 / 2.5)])
        m.quad("m_back_ceiling" + k, [(-10, y1, z0), (10, y1, z0), (10, y1, z1), (-10, y1, z1)], (0, -1, 0), [(-10 / 2.5, z0 / 2.5), (10 / 2.5, z0 / 2.5), (10 / 2.5, z1 / 2.5), (-10 / 2.5, z1 / 2.5)])

    def wl(x0, z0, x1, z1, n, k=None):
        k = zone((z0 + z1) / 2) if k is None else k
        L = math.hypot(x1 - x0, z1 - z0) / 1.6
        m.quad("m_back_wall" + k, [(x0, .03, z0), (x1, .03, z1), (x1, y1, z1), (x0, y1, z0)], n, [(0, 0), (L, 0), (L, 2.1), (0, 2.1)])
        e = .03
        m.quad("m_back_skirt" if k == "" else "m_back_black", [(x0 + n[0] * e, .03, z0 + n[2] * e), (x1 + n[0] * e, .03, z1 + n[2] * e), (x1 + n[0] * e, .2, z1 + n[2] * e), (x0 + n[0] * e, .2, z0 + n[2] * e)], n)

    def block(x0, z0, x1, z1):
        k = zone(z1)
        wl(x0, z1, x1, z1, (0, 0, 1), k); wl(x1, z1, x1, z0, (1, 0, 0), "3" if k else "2"); wl(x0, z0, x0, z1, (-1, 0, 0), "3" if k else "2")
    for i in range(3):
        wl(-10, edge[i], -10, edge[i + 1], (1, 0, 0)); wl(10, edge[i + 1], 10, edge[i], (-1, 0, 0))
    wl(-10, -17.0, 10, -17.0, (0, 0, 1), "3")
    for x0, x1 in ((-10, -op), (op, 10)):
        m.quad("m_back_wall2", [(x0, 0, -.3), (x1, 0, -.3), (x1, y1, -.3), (x0, y1, -.3)], (0, 0, -1), [(0, 0), (3, 0), (3, 2), (0, 2)])
    block(-3.4, -6.4, -.6, -5.2)
    block(2.4, -4.4, 3.4, -3.4)
    block(1.4, -10.5, 6.5, -9.4)
    block(-7.4, -10.6, -4.6, -8.8)
    block(-2.0, -14.0, -.8, -11.0)
    m.quad("m_back_black", [(-.7, .04, -16.96), (1.2, .04, -16.96), (1.2, 2.5, -16.96), (-.7, 2.5, -16.96)], (0, 0, 1))
    for x, z, on in ((-4, -2.2, 0), (1, -2.2, 1), (6, -2.2, 1), (-1.5, -8, 0), (4, -7.2, 1), (-7, -13, 0), (3, -13, 0)):
        m.box(x - 1.2, y1 - .05, z - .3, x + 1.2, y1 - .01, z + .3, "m_back_lamp" if on else "m_back_wall3")
    # footprints: they go in
    for i in range(17):
        z, s = 1.7 - i * .62, -1 if i % 2 else 1
        x, y = .15 + .5 * math.sin(i * .28) + s * .13, .05 if z < 0 else .015
        m.quad("m_back_skirt" if z < 0 else "m_brown", [(x - .055, y, z + .14), (x + .055, y, z + .14), (x + .055, y, z - .14), (x - .055, y, z - .14)], UP)
    m.box(-7.4, 0, .8, -6.8, .45, 1.4, "m_midgrey")          # one chair outside, facing the wall
    m.box(-7.4, .45, 1.35, -6.8, 1.0, 1.4, "m_midgrey")
    ac_unit(m, 4, H, -8)
    return m


def backrooms_figure():
    """It's probably just a coat stand. A script moves it whenever the lights go out."""
    m = Model("BackroomsFigure")
    K = "m_back_black"
    for s in (-1, 1):
        m.box(s * .1 - .06, 0, -.06, s * .1 + .06, 1.25, .06, K)
        strut(m, (s * .24, 2.2, 0), (s * .33, 1.0, .04), .07, K)
    m.box(-.24, 1.25, -.1, .24, 2.25, .1, K)
    ball(m, K, (.05, 2.55, 0), (.17, .25, .18), nu=10, nv=8)
    return m


def shop(name, w, d, h, wall, front, sign_mat, awning=None, floors=1, win="m_win_dark", trim="m_white", top=None, uv=(0, 0, 1, 1), sign_w=None, lintel=None):
    """Ordinary street shop, with flats above when floors > 1."""
    m = Model(name)
    f, r, l, b = shell(m, w, d, h, wall, trim=trim, tile=2.4)
    door = w / 2 - 1.6
    f.pic(front, -1.4, .55, w - 4.4, 2.75, .06, uv)
    f.box(trim, -w / 2 + .5, .35, w / 2 - 3.1, .55, 0, .22)
    f.pic("m_doors_glass", door, .05, 1.7, 2.7, .07)
    sw = sign_w or min(w - 1.2, 8)
    f.sign(sign_mat, 0, 3.75 if not awning else 4.15, sw, sw / 4, .2)
    if awning:
        f.awning(awning, 0, 4.0, w - .5, 1.3, .55)
    for k in range(1, floors):
        y = 4.5 + sw / 8 + (k - 1) * 3.1 + 1.2
        n = max(2, int(w / 2.8))
        for i in range(n):
            f.window(win, -w / 2 + (i + .5) * w / n, y, 1.15, 1.7, trim, lintel)
        for q in (r, l):
            for a in (-d / 4, d / 4):
                q.window(win, a, y, 1.15, 1.7, trim, lintel)
    f.box(trim, -w / 2 - .08, h - .1, w / 2 + .08, h + .12, 0, .28, skip=())
    ac_unit(m, w / 5, h, -d * .6)
    if top:
        top(m, h + .88, w)
    return m


def donut_top(m, y, w):
    m2 = Model("t")
    m2.torus(0, 0, 0, 1.5, .72, "m_pink", "m_tan", seg=20, side=10)
    rnd = random.Random(3)
    for i in range(34):
        t, p = rnd.random() * 6.283, rnd.uniform(.35, 1.4)
        c, s = math.cos(t), math.sin(t)
        R = 1.5 + .74 * math.cos(p)
        m2.box(R * c - .09, .74 * math.sin(p) - .04, R * s - .04, R * c + .09, .74 * math.sin(p) + .05, R * s + .04, rnd.choice(["m_white", "m_yellow", "m_sky", "m_green", "m_purple"]))
    # stand the ring up facing the street
    for mat, items in list(m2.groups.items()):
        for kind, pts, uvs, n in items:
            tr = lambda v: (v[0], v[2], v[1])
            q = [(p[0], p[2] + y + 2.1, p[1] - 1.6) for p in pts]
            (m.quad if kind == "quad" else m.tri)(mat, q, tr(n), uvs)
    for s in (-.5, .5):
        m.box(s - .08, y - .9, -1.7, s + .08, y + .25, -1.5, "m_steel_dark")


def pizza_top(m, y, w):
    c = (0, y + .1, -1.4)
    for d, n in ((.2, 1), (-.2, -1)):
        m.tri("m_yellow", [(-1.5, y + 3.0, c[2] + d), (1.5, y + 3.0, c[2] + d), (0, y - .1, c[2] + d)], (0, 0, n))
    pipe(m, (-1.75, y + 3.1, c[2]), (1.75, y + 3.1, c[2]), .3, "m_tan", n=8)
    for x, yy, r in ((-.6, 2.4, .3), (.6, 2.3, .28), (0, 1.5, .3), (.1, .7, .18)):
        for d in (.2, -.2):
            ball(m, "m_red", (x, y + yy, c[2] + d), (r, r, .06), nu=10, nv=6)
    m.box(-.07, y - .9, c[2] - .07, .07, y + .4, c[2] + .07, "m_steel_dark")


def arcade_top(m, y, w):
    A = ["..#.....#..", "...#...#...", "..#######..", ".##.###.##.", "###########", "#.#######.#", "#.#.....#.#", "...##.##..."]
    for r, row in enumerate(A):
        for c, ch in enumerate(row):
            if ch == "#":
                x, yy = (c - 5.5) * .34, y + (len(A) - r) * .34 - .1
                m.box(x, yy, -1.3, x + .34, yy + .34, -1.0, "m_green", faces={"+y": "m_mint"})
    for s in (-1, 1):
        m.box(s - .06, y - .9, -1.2, s + .06, y + .4, -1.1, "m_steel_dark")


def diner():
    m = Model("CraterDiner")
    W, D, H = 17, 9, 4.3
    f, r, l, b = shell(m, W, D, H, "m_corrugated", trim="m_red", parapet=.5)
    f.box("m_red", -W / 2, 1.0, W / 2, 1.3, 0, .06)
    f.box("m_mint", -W / 2, 1.35, W / 2, 1.5, 0, .06)
    f.pic("m_shop_diner", -4.6, 1.55, 6.8, 2.0, .05, (0, 0, .5, 1))
    f.pic("m_shop_diner", 4.6, 1.55, 6.8, 2.0, .05, (.5, 0, 1, 1))
    f.pic("m_doors_red", 0, .05, 1.8, 2.7, .07)
    f.box("m_red", -8.7, 3.75, 8.7, 4.0, 0, .9, skip=())
    f.sign("m_sign_diner", 0, 4.9, 9, 2.25, .3)
    for q in (r, l):
        q.pic("m_shop_diner", 0, 1.55, 6, 2.0, .05, (0, 0, .5, 1))
        q.box("m_red", -D / 2, 1.0, D / 2, 1.3, 0, .06)
    m.box(-9.9, 0, .4, -9.6, 8.6, .7, "m_galv")                # tall sign with a moon
    ball(m, "m_yellow", (-9.75, 9.4, .55), (1.1, 1.1, .3), nu=14, nv=8)
    for x, y, q in ((-10.1, 9.7, .22), (-9.4, 9.2, .3), (-9.8, 8.8, .16)):
        ball(m, "m_gold", (x, y, .75), (q, q, .15), nu=8, nv=6)
    ac_unit(m, -4, H, -5)
    return m


def gas_station():
    m = Model("CometGas")
    b = shop("x", 13, 8, 4.4, "m_stucco_grey", "m_shop_mart", "m_sign_gas", trim="m_blue", sign_w=5)
    m.add(b, 0, 0, -9)
    m.box(-8.5, 5.0, -4.5, 8.5, 5.9, 4.5, "m_white")
    w = Wall(m, (0, 0, 4.5), (0, 0, 1))
    w.box("m_blue", -8.5, 5.25, 8.5, 5.65, 0, .06)
    w.sign("m_sign_gas", 0, 5.05, 3.2, .8, .12)
    for s, n in ((-1, (-1, 0, 0)), (1, (1, 0, 0))):
        q = Wall(m, (s * 8.5, 0, 0), n)
        q.box("m_blue", -4.5, 5.25, 4.5, 5.65, 0, .06)
    for x in (-5, 5):
        m.box(x - .2, 0, -.2, x + .2, 5.0, .2, "m_galv")
        m.box(x - 2.4, 0, -.6, x + 2.4, .16, .6, "m_sidewalk")
        for dx in (-1.3, 1.3):
            m.box(x + dx - .4, .16, -.28, x + dx + .4, 1.9, .28, "m_white", faces={"+z": "m_red", "-z": "m_red"})
            for zz, nn in ((.29, 1), (-.31, -1)):
                m.box(x + dx - .28, 1.2, zz, x + dx + .28, 1.65, zz + .02, "m_steel_dark")
    m.box(-11.2, 0, 4.0, -10.9, 6.0, 4.3, "m_galv")
    m.box(-12.3, 3.0, 3.95, -9.8, 6.8, 4.35, "m_blue")
    for z, n in ((4.38, 1), (3.92, -1)):
        q = Wall(m, (-11.05, 0, z), (0, 0, n))
        q.pic("m_sign_prices", 0, 3.15, 2.1, 2.7, 0.0)
        q.pic("m_sign_gas", 0, 5.95, 2.3, .6, 0.0)
    return m


def apartments(name, w, d, floors, wall, trim, win, balcony="m_steel_dark"):
    m = Model(name)
    H = floors * 3.1 + 1.0
    f, r, l, b = shell(m, w, d, H, wall, trim=trim, tile=2.4)
    n = int(w / 3.4)
    for k in range(floors):
        y = 1.2 + k * 3.1
        for q, L, nn in ((f, w, n), (b, w, n), (r, d, int(d / 4)), (l, d, int(d / 4))):
            for i in range(nn):
                a = -L / 2 + (i + .5) * L / nn
                if q in (f, b) and i % 3 == 1:
                    if k:
                        q.pic("m_win_dark", a, y - .9, 1.9, 2.5, .04)
                        q.box("m_offwhite", a - 1.4, y - 1.15, a + 1.4, y - .98, 0, 1.3, skip=())
                        for dd in (1.24,):
                            q.box(balcony, a - 1.4, y - .1, a + 1.4, y - .02, dd, dd + .06, skip=())
                        for j in range(8):
                            aa = a - 1.36 + j * 2.72 / 7
                            q.box(balcony, aa - .02, y - .98, aa + .02, y - .1, 1.24, 1.29, skip=("back", "top", "bottom"))
                        for s in (-1.4, 1.36):
                            q.box(balcony, a + s, y - .98, a + s + .04, y - .02, 0, 1.24, skip=())
                    else:
                        q.pic("m_doors_glass", a, .05, 2.0, 2.6, .05)
                        q.box(trim, a - 1.5, 2.8, a + 1.5, 3.0, 0, 1.2, skip=())
                else:
                    lit = (i * 7 + k * 5) % 6 == 0
                    q.window("m_win_lit" if lit else win, a, y, 1.3, 1.6, trim)
    f.box(trim, -w / 2, 3.35, w / 2, 3.6, 0, .12)
    ac_unit(m, -w / 5, H, -d / 2)
    ac_unit(m, w / 5, H, -d / 2, 1.3)
    m.box(-1.6, H, -d * .75, 1.6, H + 2.6, -d * .45, wall, tile=2.4)
    return m


def tower(name, w, d, floors, skin, trim="m_steel_dark"):
    m = Model(name)
    H = floors * 3.4
    for q, L in ((Wall(m, (0, 0, 0), (0, 0, 1)), w), (Wall(m, (w / 2, 0, -d / 2), (1, 0, 0)), d), (Wall(m, (-w / 2, 0, -d / 2), (-1, 0, 0)), d), (Wall(m, (0, 0, -d), (0, 0, -1)), w)):
        m.quad(skin, [q.p(-L / 2, 4), q.p(L / 2, 4), q.p(L / 2, H), q.p(-L / 2, H)], q.n, [(0, 0), (round(L / 3.2) / 6, 0), (round(L / 3.2) / 6, (H - 4) / 13.6), (0, (H - 4) / 13.6)])
        q.box("m_stone", -L / 2, 0, L / 2, 4, -.4, .1)
        for a in range(int(-L / 2) + 2, int(L / 2) - 1, 4):
            q.pic("m_win_wide", a + .3, .4, 3.2, 3, .14)
        q.box(trim, -L / 2 - .1, H, L / 2 + .1, H + 1, -.4, .1, skip=())
    m.quad("m_roof_flat", [(-w / 2, H, 0), (w / 2, H, 0), (w / 2, H, -d), (-w / 2, H, -d)], UP)
    m.box(-w / 4, H, -d * .7, w / 4, H + 3, -d * .3, "m_stucco_grey", tile=2)
    m.cylinder(0, -d / 2, .12, H + 3, H + 10, "m_galv", n=6)
    ball(m, "m_red", (0, H + 10.1, -d / 2), .25, nu=8, nv=6)
    return m


def house(name, siding, roof, w=11, d=9, two=True, garage=True, mirror=False, door="m_frontdoor", win="m_win_white"):
    m = Model(name)
    s = -1 if mirror else 1
    h = 5.6 if two else 3.1
    W = [Wall(m, (0, 0, 0), (0, 0, 1)), Wall(m, (w / 2, 0, -d / 2), (1, 0, 0)), Wall(m, (-w / 2, 0, -d / 2), (-1, 0, 0)), Wall(m, (0, 0, -d), (0, 0, -1))]
    for q, L in zip(W, (w, d, d, w)):
        m.quad(siding, [q.p(-L / 2, 0), q.p(L / 2, 0), q.p(L / 2, h), q.p(-L / 2, h)], q.n, [(0, 0), (L / 1.6, 0), (L / 1.6, h / 1.6), (0, h / 1.6)])
        q.box("m_stone", -L / 2, 0, L / 2, .45, 0, .08)
        for a in (-L / 2, L / 2 - .2):
            q.box("m_white", a, .45, a + .2, h, 0, .05)
    gable(m, -w / 2, w / 2, -d, 0, h, 2.6, roof, siding, wt=1.6)
    f = W[0]
    for y in ((3.6,) if two else ()):
        for a in (-w * .32, 0, w * .32):
            f.window(win, a, y, 1.2, 1.4, "m_white")
    f.pic("m_win_wide", -s * w * .27, 1.0, 2.4, 1.55, .04)
    f.box("m_white", -s * w * .27 - 1.3, .88, -s * w * .27 + 1.3, 1.0, 0, .22)
    f.box("m_leafy", -s * w * .27 - 1.5, .0, -s * w * .27 + 1.5, .65, .3, .95, skip=(), tile=1)
    f.pic(door, s * w * .08, .3, 1.05, 2.15, .05)
    # porch
    a0, a1 = s * w * .08 - 1.6, s * w * .08 + 1.6
    f.box("m_offwhite", a0, 0, a1, .3, .0, 1.8, skip=())
    f.box("m_offwhite", s * w * .08 - .7, 0, s * w * .08 + .7, .15, 1.8, 2.15, skip=())
    for a in (a0 + .1, a1 - .22):
        f.box("m_white", a, .3, a + .12, 2.65, 1.6, 1.72, skip=())
    f.box(roof, a0 - .15, 2.65, a1 + .15, 2.8, 0, 1.95, skip=())
    for q in W[1:]:
        for y in ((1.0, 3.6) if two else (1.0,)):
            for a in (-2, 2):
                q.window(win, a, y, 1.1, 1.4, "m_white")
    if garage:
        gx = s * (w / 2 + 2.2)
        q = Wall(m, (-gx, 0, -1.2), (0, 0, 1))
        X0, X1 = -gx - 2.2, -gx + 2.2
        m.box(X0, 0, -d + .7, X1, 2.8, -1.2, siding, tile=1.6, faces={"+y": None, "-y": None})
        gable(m, X0, X1, -d + .7, -1.2, 2.8, 1.5, roof, siding, along="z", over=.3, wt=1.6)
        q.pic("m_garage", 0, .05, 3.4, 2.4, .05)
        f.box("m_brick", -s * w * .36 - .5, h, -s * w * .36 + .5, h + 3.4, -d * .62, -d * .62 + .9, skip=())
    return m


def shops():
    return [tj_maxx(), home_depot(), artist_store(), backrooms(), backrooms_figure(), diner(), gas_station(),
            shop("MoonPizza", 11, 11, 6.9, "m_brick", "m_shop_food", "m_sign_moonpie", "m_awning_red", top=pizza_top),
            shop("GravityBooks", 10, 12, 9.0, "m_brick_dark", "m_shop_book", "m_sign_books", "m_awning_green", 2, "m_win_white", lintel="m_stone"),
            shop("SpinCycle", 11, 11, 6.5, "m_stucco_grey", "m_shop_wash", "m_sign_wash", trim="m_blue"),
            shop("Starcade", 13, 13, 6.4, "m_stucco_grey", "m_shop_arcade", "m_sign_arcade", trim="m_purple", top=arcade_top),
            shop("OrbitDonuts", 10, 10, 6.9, "m_stucco_cream", "m_shop_food", "m_sign_donut", "m_awning_red", trim="m_pink", top=donut_top),
            shop("TideAndStarCafe", 10, 12, 11.8, "m_brick_tan", "m_shop_food", "m_sign_cafe", "m_awning_blue", 3, "m_win_white_b", lintel="m_stone"),
            shop("PetalPushers", 9, 11, 9.0, "m_siding_sage_w", "m_shop_book", "m_sign_flowers", "m_awning_green", 2, "m_win_white"),
            apartments("Apartments_Brick", 24, 13, 5, "m_brick", "m_offwhite", "m_win_white"),
            apartments("Apartments_Tan", 21, 13, 6, "m_brick_tan", "m_white", "m_win_white_b"),
            apartments("Apartments_Dark", 24, 13, 4, "m_brick_dark", "m_stone", "m_win_white"),
            tower("Tower_Blue", 19, 16, 14, "m_tower_blue"), tower("Tower_Dark", 16, 16, 18, "m_tower_dark"), tower("Tower_Warm", 19, 16, 11, "m_tower_warm"),
            house("House_Blue", "m_siding_blue_w", "m_shingle_grey"),
            house("House_Sage", "m_siding_sage_w", "m_shingle_brown", mirror=True, win="m_win_white_b"),
            house("House_Yellow", "m_siding_yellow_w", "m_shingle_grey", two=False, w=12),
            house("House_White", "m_siding_white_w", "m_shingle_red", mirror=True),
            house("House_Rose", "m_siding_rose_w", "m_shingle_brown", w=10, win="m_win_white_b")]
