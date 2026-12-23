"""Trees, cars, people, street furniture and the big landmarks. Front = +Z, standing on y = 0."""
from kit import *  # noqa: F401,F403
from plushparts import ball, plush_base, dome


# ---------------------------------------------------------------- trees

def cone(m, mat, x, y, z, r, h, n, turn=0.0):
    for i in range(n):
        a, b = 2 * math.pi * i / n + turn, 2 * math.pi * (i + 1) / n + turn
        pa, pb, q = (x + math.cos(a) * r, y, z + math.sin(a) * r), (x + math.cos(b) * r, y, z + math.sin(b) * r), (x, y + h, z)
        c = (a + b) / 2
        up = r / h * .8 + .35
        P = [smooth_point(pa, _n((math.cos(a), up, math.sin(a)))), smooth_point(pb, _n((math.cos(b), up, math.sin(b)))), smooth_point(q, (0, 1, 0))]
        m.tri(mat, P, (math.cos(c), up, math.sin(c)), [(i / n * r * 1.6, 0), ((i + 1) / n * r * 1.6, 0), ((i + .5) / n * r * 1.6, h / 2.4)])


def _n(v):
    k = math.sqrt(sum(c * c for c in v))
    return tuple(c / k for c in v)


def blob(m, mat, c, r, nu=9, nv=6, seed=0):
    """Lumpy leaf ball, softly shaded."""
    rnd = random.Random(seed)
    k = {}
    def p(i, j):
        i %= nu
        if j in (0, nv):
            i = 0
        if (i, j) not in k:
            th, ph, g = 2 * math.pi * i / nu, math.pi * (j / nv - .5), rnd.uniform(.86, 1.12)
            k[i, j] = (math.cos(ph) * math.sin(th) * g, math.sin(ph) * g, math.cos(ph) * math.cos(th) * g)
        q = k[i, j]
        return smooth_point((c[0] + q[0] * r[0], c[1] + q[1] * r[1], c[2] + q[2] * r[2]), _n((q[0], q[1] + .25, q[2])))
    for i in range(nu):
        for j in range(nv):
            q = [p(i, j), p(i + 1, j), p(i + 1, j + 1), p(i, j + 1)]
            uv = [(i / nu * r[0] * 3, j / nv * r[1] * 1.6), ((i + 1) / nu * r[0] * 3, j / nv * r[1] * 1.6), ((i + 1) / nu * r[0] * 3, (j + 1) / nv * r[1] * 1.6), (i / nu * r[0] * 3, (j + 1) / nv * r[1] * 1.6)]
            mid = tuple(sum(v[a] for v in q) / 4 - c[a] for a in range(3))
            if j == 0:
                m.tri(mat, [q[0], q[2], q[3]], mid, [uv[0], uv[2], uv[3]])
            elif j == nv - 1:
                m.tri(mat, q[:3], mid, uv[:3])
            else:
                m.quad(mat, q, mid, uv)


def tree_leafy(name, mat, h, r, seed, trunk="m_bark"):
    m = Model(name)
    rnd = random.Random(seed)
    m.cylinder(0, 0, .2, 0, h * .55, trunk, n=7, r_top=.11)
    blob(m, mat, (0, h * .68, 0), (r, h * .3, r), seed=seed)
    for i in range(4):
        a = i * 1.57 + rnd.random()
        blob(m, mat, (math.cos(a) * r * .55, h * rnd.uniform(.5, .66), math.sin(a) * r * .55), (r * .62, h * .19, r * .62), 7, 5, seed + i + 1)
    blob(m, mat, (r * .1, h * .88, 0), (r * .6, h * .16, r * .6), 7, 5, seed + 9)
    return m


def tree_pine(name, h, r, seed):
    m = Model(name)
    m.cylinder(0, 0, .2, 0, h * .3, "m_bark", n=6, r_top=.15)
    for i, (y, rr, hh) in enumerate(((.14, 1, .42), (.34, .78, .36), (.54, .56, .30), (.72, .36, .28))):
        cone(m, "m_pine", 0, h * y, 0, r * rr, h * hh, 9, i * .4 + seed)
        m.cylinder(0, 0, r * rr * .97, h * y - .02, h * y, "m_leafdark", n=9)
    return m


def forest_tree(m, x, y, z, h, seed):
    """Background tree, cheap: hundreds of them are baked into the hills."""
    rnd = random.Random(seed)
    if rnd.random() < .6:
        r = h * rnd.uniform(.2, .27)
        for yy, rr, hh in ((.08, 1, .5), (.38, .72, .62)):
            cone(m, "m_pine", x, y + h * yy, z, r * rr, h * hh, 6, seed)
    else:
        r = h * rnd.uniform(.28, .36)
        blob(m, rnd.choice(["m_leafy", "m_leafy", "m_forest", "m_leafy_gold"]), (x, y + h * .52, z), (r, h * .46, r), 6, 4, seed)


def bush():
    m = Model("Bush")
    blob(m, "m_leafy", (0, .5, 0), (.8, .6, .7), 8, 5, 2)
    blob(m, "m_leafy", (.6, .36, .2), (.5, .45, .5), 7, 4, 3)
    return m


def flowerbed():
    m = Model("FlowerBed")
    m.box(-2, 0, -.7, 2, .42, .7, "m_stone", faces={"-y": None, "+y": "m_mulch"})
    rnd = random.Random(1)
    for i in range(30):
        x, z = rnd.uniform(-1.8, 1.8), rnd.uniform(-.52, .52)
        h = .58 + rnd.random() * .25
        m.box(x - .015, .42, z - .015, x + .015, h, z + .015, "m_leafdark")
        m.box(x - .075, h, z - .075, x + .075, h + .1, z + .075, rnd.choice(["m_flower_r", "m_flower_y", "m_flower_p", "m_white", "m_pink"]))
    for i in range(9):
        blob(m, "m_leafy", (-1.7 + i * .425, .46, (-1) ** i * .3), (.26, .17, .24), 6, 4, i)
    return m


def hedge():
    m = Model("Hedge")
    m.box(-2, 0, -.35, 2, .85, .35, "m_leafy", tile=1)
    return m


def iron_fence():
    m = Model("IronFence")
    K = "m_steel_dark"
    m.box(-2, .12, -.03, 2, .18, .03, K)
    m.box(-2, 1.42, -.03, 2, 1.48, .03, K)
    for i in range(20):
        x = -1.9 + i * .2
        m.box(x - .013, .18, -.013, x + .013, 1.42, .013, K, faces={"+y": None, "-y": None})
    for x in (-2, ):
        m.box(x - .06, 0, -.06, x + .06, 1.65, .06, K)
        m.box(x - .08, 1.65, -.08, x + .08, 1.72, .08, "m_purple")
    return m


# ---------------------------------------------------------------- cars (front = +Z = the way they drive)

def prism(m, prof, w, mat, mats=None):
    """Extrudes a side outline (z, y), listed going round, to width w. w may be a function of y."""
    W = w if callable(w) else (lambda y: w)
    n = len(prof)
    cz, cy = sum(p[0] for p in prof) / n, sum(p[1] for p in prof) / n
    area = sum(prof[i][0] * prof[(i + 1) % n][1] - prof[(i + 1) % n][0] * prof[i][1] for i in range(n))
    sg = 1 if area > 0 else -1
    for i in range(n):
        a, b = prof[i], prof[(i + 1) % n]
        nz, ny = (b[1] - a[1]) * sg, -(b[0] - a[0]) * sg
        m.quad((mats or {}).get(i, mat), [(-W(a[1]), a[1], a[0]), (W(a[1]), a[1], a[0]), (W(b[1]), b[1], b[0]), (-W(b[1]), b[1], b[0])], (0, ny, nz))
    for s in (-1, 1):
        for i in range(1, n - 1):
            q = [prof[0], prof[i], prof[i + 1]]
            m.tri(mat, [(s * W(p[1]), p[1], p[0]) for p in q], (s, 0, 0))


def wheels(m, x, zs, r=.34, w=.22):
    for z in zs:
        for s in (-1, 1):
            pipe(m, (s * x, r, z), (s * (x - w), r, z), r, "m_rubber", n=12)
            pipe(m, (s * (x + .012), r, z), (s * (x - .02), r, z), r * .55, "m_chrome", n=8)


def lamps(m, x, y, zf, zr, w=.32, h=.14):
    for s in (-1, 1):
        m.box(s * x - w / 2, y, zf - .03, s * x + w / 2, y + h, zf + .02, "m_head")
        m.box(s * x - w / 2, y + .04, zr - .02, s * x + w / 2, y + h + .04, zr + .03, "m_tail")


def car(name, col, kind="sedan"):
    m = Model(name)
    G = "m_glassdark"
    if kind == "sedan":
        prism(m, [(-2.25, .28), (2.2, .28), (2.25, .62), (2.1, .78), (1.05, .92), (-1.55, .95), (-2.2, .9)], .9, col)
        cab = [(1.0, .9), (.28, 1.42), (-.95, 1.44), (-1.75, .92)]
        L, zs = 2.25, (1.38, -1.35)
    elif kind == "suv":
        prism(m, [(-2.3, .34), (2.25, .34), (2.3, .8), (2.1, .98), (1.0, 1.08), (-2.3, 1.1)], .95, col)
        cab = [(1.0, 1.05), (.35, 1.72), (-2.05, 1.74), (-2.27, 1.07)]
        L, zs = 2.3, (1.42, -1.4)
    elif kind == "pickup":
        prism(m, [(-2.7, .42), (2.6, .42), (2.65, .85), (2.45, 1.02), (1.3, 1.1), (-2.7, 1.1)], .97, col)
        cab = [(1.3, 1.07), (.7, 1.75), (-.75, 1.76), (-.85, 1.07)]
        L, zs = 2.65, (1.65, -1.65)
        m.box(-.8, 1.09, -2.6, .8, 1.115, -.95, "m_black")
        for s in (-1, 1):
            m.box(s * .88 - .07, 1.1, -2.7, s * .88 + .07, 1.32, -.86, col)
        m.box(-.95, 1.1, -2.7, .95, 1.32, -2.62, col)
    else:                                                             # van
        prism(m, [(-2.6, .34), (2.3, .34), (2.35, .9), (1.75, 1.15), (1.0, 1.98), (-2.55, 2.0)], .97, col, mats={3: G})
        L, zs, cab = 2.35, (1.45, -1.55), None
        for s in (-1, 1):
            q = Wall(m, (s * .97, 0, 0), (s, 0, 0))
            q.pic(G, s * .75, 1.2, 1.0, .6, .012)
    if cab:
        yb, yt = cab[0][1], cab[1][1]
        wd = lambda y: .84 - .16 * (y - yb) / (yt - yb)
        prism(m, cab, wd, G)
        a, b = cab[1], cab[2]
        m.quad(col, [(-.69, yt + .015, a[0] + .04), (.69, yt + .015, a[0] + .04), (.69, yt + .03, b[0] - .04), (-.69, yt + .03, b[0] - .04)], (0, 1, 0))
        zc = (a[0] + b[0]) / 2
        for s in (-1, 1):
            m.quad(col, [(s * (wd(yb) + .012), yb, zc - .06), (s * (wd(yb) + .012), yb, zc + .06), (s * (wd(yt) + .012), yt, zc + .06), (s * (wd(yt) + .012), yt, zc - .06)], (s, .2, 0))
    rear = {"sedan": -2.23, "suv": -2.3, "pickup": -2.7}.get(kind, -2.59)
    hy = {"sedan": .56, "suv": .72, "pickup": .72}.get(kind, .7)
    lamps(m, .62, hy, L - .02, rear)
    m.box(-.85, .3, L - .06, .85, .46, L + .06, "m_steel_dark")
    m.box(-.85, .3, rear - .06, .85, .46, rear + .06, "m_steel_dark")
    m.box(-.24, .5, rear - .04, .24, .62, rear, "m_white")
    wheels(m, .93, zs, .36 if kind != "sedan" else .32)
    return m


def bus():
    m = Model("Bus")
    m.box(-1.25, .4, -5.6, 1.25, 3.0, 5.6, "m_white", faces={"+y": "m_lightgrey"})
    for s in (-1, 1):
        q = Wall(m, (s * 1.25, 0, 0), (s, 0, 0))
        q.box("m_blue", -5.6, .7, 5.6, 1.2, 0, .012)
        for i in range(8):
            q.pic("m_glassdark", -4.75 + i * 1.32, 1.5, 1.16, 1.0, .015)
        q.pic("m_sign_llaso2", 0, 1.22, 3.2, .26, .02)
    f, r = Wall(m, (0, 0, 5.6), (0, 0, 1)), Wall(m, (0, 0, -5.6), (0, 0, -1))
    f.pic("m_glassdark", 0, 1.25, 2.2, 1.25, .015)
    f.pic("m_sign_bus", 0, 2.58, .8, .34, .02, (0, .3, 1, .7))
    r.pic("m_glassdark", 0, 1.7, 1.8, .8, .015)
    lamps(m, .9, .62, 5.6, -5.6)
    wheels(m, 1.285, (3.6, -3.4), .48, .3)
    return m


def box_truck():
    m = Model("BoxTruck")
    m.box(-1.2, .8, -4.0, 1.2, 3.3, 1.6, "m_white")
    m.box(-.9, .5, -3.9, .9, .8, 3.3, "m_steel_dark")
    prism(m, [(1.75, .55), (3.6, .55), (3.65, 1.35), (3.2, 2.45), (1.75, 2.5)], 1.1, "m_purple", mats={2: "m_glassdark"})
    for s in (-1, 1):
        q = Wall(m, (s * 1.2, 0, -1.2), (s, 0, 0))
        q.pic("m_sign_tank", 0, 1.7, 4.2, 1.05, .015)
        q.box("m_green", -2.8, 1.15, 2.8, 1.3, 0, .012)
        Wall(m, (s * 1.1, 0, 2.6), (s, 0, 0)).pic("m_glassdark", 0, 1.5, .9, .7, .012)
    lamps(m, .8, .8, 3.64, -4.0)
    wheels(m, 1.15, (2.7, -2.5), .45, .3)
    return m


# ---------------------------------------------------------------- people

def walker(name, skin, hair, top, legs, long_hair=False, bag=None):
    m = Model(name)
    m.box(-.2, .82, -.12, .2, 1.42, .12, top)
    for s in (-1, 1):
        m.box(s * .26 - .055, .86, -.07, s * .26 + .055, 1.4, .07, top)
        m.box(s * .26 - .045, .78, -.06, s * .26 + .045, .86, .06, skin)
    m.box(-.06, 1.42, -.06, .06, 1.48, .06, skin)
    m.box(-.13, 1.48, -.13, .13, 1.76, .13, skin)
    m.box(-.15, 1.68, -.15, .15, 1.82, .15, hair)
    m.box(-.15, 1.5 if not long_hair else 1.28, -.17, .15, 1.68, -.08, hair)
    for s in (-1, 1):
        m.box(s * .06 - .017, 1.6, .13, s * .06 + .017, 1.65, .135, "m_black")
    if bag:
        m.box(.33, .5, -.16, .4, .8, .16, bag)
    g = Model(name + "_Leg")                              # hangs from the hip, so it can swing
    g.box(-.075, -.74, -.08, .075, 0, .08, legs)
    g.box(-.08, -.82, -.09, .08, -.74, .15, "m_black")
    return [m, g]


def hero():
    """Rusty Vale, our own last-one-standing hero: he landed here by glider, lost the match, and took up jogging."""
    m, g = walker("Walker_Rusty", "m_skin_a", "m_hero_hair", "m_hero_jacket", "m_hero_pants")
    J, O = "m_hero_jacket", "m_orange"
    m.box(-.215, 1.06, -.135, .215, 1.14, .135, "m_cream")                 # stripe round the jacket
    m.box(-.17, 1.4, -.14, .17, 1.5, .14, J)                               # collar turned up
    m.box(-.21, .82, -.13, .21, .9, .13, "m_brown")                        # belt with pouches
    for x in (-.15, .13):
        m.box(x - .05, .8, .13, x + .05, .91, .19, "m_wood_dark")
    for s in (-1, 1):
        m.box(s * .26 - .075, 1.3, -.09, s * .26 + .075, 1.43, .09, O)     # shoulder pads
        m.box(s * .13 - .025, .9, .12, s * .13 + .025, 1.42, .145, O)      # pack straps
        m.box(s * .06 - .035, 1.655, .13, s * .06 + .035, 1.675, .15, "m_hero_hair")
        m.box(s * .07 - .055, 1.71, .145, s * .07 + .055, 1.79, .175, "m_sky")          # goggles pushed up
    m.box(-.155, 1.72, -.155, .155, 1.78, .155, "m_steel_dark")
    m.box(-.155, 1.8, -.12, .1, 1.89, .15, "m_hero_hair")                  # hair swept to one side
    m.box(-.1, 1.88, -.06, .14, 1.95, .13, "m_hero_hair")
    m.box(-.03, 1.545, .13, .05, 1.56, .137, "m_brown")                    # half a grin
    m.box(-.19, .92, -.34, .19, 1.42, -.12, O)                             # folded glider on his back
    pipe(m, (-.42, 1.44, -.24), (.42, 1.44, -.24), .06, "m_cream", n=8)
    for s in (-1, 1):
        pipe(m, (s * .42, 1.44, -.24), (s * .5, 1.44, -.24), .065, O, n=8)
    g.box(-.085, -.42, -.09, .085, -.3, .1, "m_steel_dark")                # knee pads
    return [m, g]


# ---------------------------------------------------------------- street furniture

def street_lamp():
    m = Model("StreetLamp")
    m.cylinder(0, 0, .16, 0, .6, "m_steel_dark", n=8, r_top=.1)
    m.cylinder(0, 0, .07, .6, 6.2, "m_steel_dark", n=8, r_top=.05)
    pipe(m, (0, 6.1, 0), (0, 6.4, 1.6), .045, "m_steel_dark", n=6)
    m.box(-.16, 6.33, 1.4, .16, 6.45, 2.2, "m_steel_dark")
    m.box(-.12, 6.31, 1.5, .12, 6.33, 2.1, "m_head")
    m.box(-.03, 4.2, -.62, .03, 5.4, -.1, "m_purple")
    return m


def bench():
    m = Model("Bench")
    for k in range(3):
        m.box(-.8, .43, -.2 + k * .15, .8, .47, -.08 + k * .15, "m_wood")
    for k in range(2):
        m.box(-.8, .6 + k * .17, -.29, .8, .72 + k * .17, -.25, "m_wood")
    for x in (-.65, .65):
        m.box(x - .03, 0, -.22, x + .03, .43, -.16, "m_steel_dark")
        m.box(x - .03, 0, .16, x + .03, .43, .22, "m_steel_dark")
        m.box(x - .03, .43, -.25, x + .03, .9, -.21, "m_steel_dark")
    return m


def hydrant():
    m = Model("Hydrant")
    m.cylinder(0, 0, .16, 0, .06, "m_red", n=8)
    m.cylinder(0, 0, .11, .06, .55, "m_red", n=8)
    dome(m, "m_red", 0, .55, 0, .13, .14, 8, 3)
    pipe(m, (-.2, .4, 0), (.2, .4, 0), .055, "m_chrome", n=6)
    return m


def mailbox():
    m = Model("Mailbox")
    m.box(-.28, .25, -.25, .28, 1.0, .25, "m_blue")
    pipe(m, (-.275, 1.0, 0), (.275, 1.0, 0), .245, "m_blue", n=12)
    for x in (-.22, .22):
        for z in (-.19, .19):
            m.box(x - .03, 0, z - .03, x + .03, .25, z + .03, "m_steel_dark")
    m.box(-.2, .82, .25, .2, .92, .262, "m_white")
    return m


def trash_can():
    m = Model("TrashCan")
    m.cylinder(0, 0, .26, 0, .85, "m_leafdark", n=10, cap="m_black")
    m.cylinder(0, 0, .3, .85, .92, "m_steel_dark", n=10, cap="m_black")
    return m


def stop_sign():
    m = Model("StopSign")
    m.box(-.03, 0, -.03, .03, 2.9, .03, "m_galv")
    P = [(.4 * math.cos(math.pi * (i + .5) / 4), 2.5 + .4 * math.sin(math.pi * (i + .5) / 4)) for i in range(8)]
    for i in range(1, 7):
        q = [P[0], P[i], P[i + 1]]
        m.tri("m_sign_stop", [(-x, y, .05) for x, y in q], (0, 0, 1), [((x + .4) / .8, (y - 2.1) / .8) for x, y in q])
        m.tri("m_galv", [(-x, y, .035) for x, y in q], (0, 0, -1))
    return m


def street_sign(key):
    m = Model("StreetSign_" + key)
    m.box(-.035, 0, -.035, .035, 3.0, .035, "m_galv")
    for z, n in ((.03, 1), (-.03, -1)):
        Wall(m, (0, 0, z), (0, 0, n)).pic("m_st_" + key if False else "m_sign_st_" + key, 0, 3.0, 1.7, .32, 0)
    return m


def bus_stop():
    m = Model("BusStop")
    for x in (-1.9, 1.9):
        for z in (-.7, .6):
            m.box(x - .05, 0, z - .05, x + .05, 2.5, z + .05, "m_steel_dark")
    m.box(-2.2, 2.5, -.95, 2.2, 2.62, 1.0, "m_purple")
    m.box(-1.85, .3, -.72, 1.85, 2.3, -.69, "m_sky")
    m.box(-1.4, .42, -.5, .8, .5, -.05, "m_wood")
    for x in (-1.2, .6):
        m.box(x - .04, 0, -.32, x + .04, .42, -.24, "m_steel_dark")
    m.box(1.3, .5, -.68, 1.75, 1.9, -.6, "m_steel_dark")
    Wall(m, (1.525, 0, -.6), (0, 0, 1)).pic("m_poster_moon", 0, .55, .4, 1.3, .01)
    m.box(2.5, 0, .6, 2.56, 2.8, .66, "m_galv")
    for z, n in ((.665, 1), (.595, -1)):
        Wall(m, (2.53, 0, z), (0, 0, n)).pic("m_sign_bus", 0, 2.2, .5, .5, .005)
    return m


def flagpole(name, mat):
    m = Model(name)
    m.cylinder(0, 0, .35, 0, .25, "m_stone", n=10)
    m.cylinder(0, 0, .07, .25, 10.2, "m_chrome", n=8, r_top=.045)
    ball(m, "m_gold", (0, 10.28, 0), .11, nu=8, nv=6)
    n = 5                                               # gently rippling cloth, readable from both sides
    for i in range(n):
        x0, x1 = .06 + i * .56, .06 + (i + 1) * .56
        z0, z1 = .14 * math.sin(i * 1.25), .14 * math.sin((i + 1) * 1.25)
        nz = (z0 - z1, 0, .56)
        a, b = i / n, (i + 1) / n
        m.quad(mat, [(-x0, 8.5, z0), (-x1, 8.5, z1), (-x1, 10.0, z1), (-x0, 10.0, z0)], (-nz[0], 0, nz[2]), [(a, 0), (b, 0), (b, 1), (a, 1)])
        m.quad(mat, [(-x0, 8.5, z0 - .012), (-x1, 8.5, z1 - .012), (-x1, 10.0, z1 - .012), (-x0, 10.0, z0 - .012)], (nz[0], 0, -nz[2]), [(a, 0), (b, 0), (b, 1), (a, 1)])
    return m


def monument():
    m = Model("MonumentSign")
    m.box(-3.4, 0, -.45, 3.4, .5, .45, "m_stone")
    m.box(-3.1, .5, -.3, 3.1, 2.6, .3, "m_navy")
    m.box(-3.2, 2.6, -.36, 3.2, 2.75, .36, "m_green")
    for z, n in ((.3, 1), (-.3, -1)):
        q = Wall(m, (0, 0, z), (0, 0, n))
        q.pic("m_sign_llaso", 0, 1.1, 4.6, 1.44, .02)
        q.pic("m_sign_llaso2", 0, .6, 3.4, .45, .02)
    ball(m, "m_lightgrey", (2.62, 3.3, 0), .62, nu=14, nv=10)
    for x, y, z, r in ((2.45, 3.5, .52, .16), (2.85, 3.2, .55, .12), (2.5, 3.0, -.52, .15), (2.8, 3.5, -.5, .13)):
        ball(m, "m_midgrey", (x, y, z), (r, r, r * .5), nu=8, nv=6)
    return m


def moon_fountain():
    m = Model("MoonFountain")
    m.cylinder(0, 0, 3.0, 0, .55, "m_stone", n=24, cap="m_stone")
    m.cylinder(0, 0, 2.7, .55, .57, "m_stone", n=24, cap="m_pond")
    m.cylinder(0, 0, .5, .57, 1.0, "m_stone", n=12, r_top=.35)
    ball(m, "m_lightgrey", (0, 1.95, 0), 1.0, nu=18, nv=12)
    rnd = random.Random(6)
    for _ in range(14):
        a, b, r = rnd.random() * 6.28, rnd.uniform(-.9, 1.1), rnd.uniform(.1, .24)
        d = (math.cos(b) * math.cos(a), math.sin(b), math.cos(b) * math.sin(a))
        ball(m, "m_midgrey", tuple(.96 * d[i] + (1.95 if i == 1 else 0) for i in range(3)), (r, r, r), nu=7, nv=5)
    for i in range(10):
        a = i * math.pi / 5
        pipe(m, (math.cos(a) * 2.2, .57, math.sin(a) * 2.2), (math.cos(a) * 1.75, 1.15, math.sin(a) * 1.75), .035, "m_white", n=5)
        pipe(m, (math.cos(a) * 1.75, 1.15, math.sin(a) * 1.75), (math.cos(a) * 1.35, .57, math.sin(a) * 1.35), .035, "m_white", n=5)
    return m


def water_tower():
    m = Model("WaterTower")
    for i in range(6):
        a, b = i * math.pi / 3, (i + 1) * math.pi / 3
        p = lambda t, r, y: (math.cos(t) * r, y, math.sin(t) * r)
        pipe(m, p(a, 6.2, 0), p(a, 5.0, 22), .28, "m_white", n=6)
        for y0, y1, r0, r1 in ((0, 11, 6.2, 5.6), (11, 22, 5.6, 5.0)):
            strut(m, p(a, r0, y0), p(b, r1, y1), .1, "m_galv")
        pipe(m, p(a, 5.6, 11), p(b, 5.6, 11), .12, "m_white", n=5)
    m.cylinder(0, 0, .6, 0, 22, "m_white", n=8)
    n = 24
    m.cylinder(0, 0, 4.6, 20.6, 22.4, "m_white", n=n, r_top=6.4)
    m.cylinder(0, 0, 6.4, 22.4, 28.1, "m_white", n=n)
    m.cylinder(0, 0, 6.8, 28.12, 28.2, "m_purple", n=n)
    m.cylinder(0, 0, 6.5, 22.2, 22.5, "m_purple", n=n, caps=False)
    m.cylinder(0, 0, 6.5, 27.8, 28.12, "m_purple", n=n, caps=False)
    cone(m, "m_purple", 0, 28.2, 0, 6.8, 2.8, n)
    for side in range(3):                              # lettering wrapped round the tank
        t0 = side * 2 * math.pi / 3
        k, span = 8, 1.7
        for i in range(k):
            a, b = t0 + span * (i / k - .5), t0 + span * ((i + 1) / k - .5)
            R = 6.47
            P = lambda t, y: (-math.sin(t) * R, y, math.cos(t) * R)
            c = (a + b) / 2
            m.quad("m_sign_tank", [P(a, 23.8), P(b, 23.8), P(b, 26.6), P(a, 26.6)], (-math.sin(c), 0, math.cos(c)), [(i / k, 0), ((i + 1) / k, 0), ((i + 1) / k, 1), (i / k, 1)])
    return m


def ferris():
    """Wheel and frame are separate so the wheel can turn. The cabins hang level by script."""
    fr = Model("FerrisFrame")
    for z in (-1.6, 1.6):
        for s in (-1, 1):
            pipe(fr, (s * 6.5, 0, z * 1.6), (0, 14, z), .28, "m_white", n=6)
    pipe(fr, (0, 14, -2), (0, 14, 2), .45, "m_steel_dark", n=10)
    fr.box(-8, 0, -4, 8, .5, 4, "m_steel_dark", faces={"+y": "m_wood"})
    fr.box(-9.5, 0, 3, -7.4, 2.6, 5, "m_red")
    fr.box(-9.8, 2.6, 2.7, -7.1, 2.9, 5.3, "m_white")
    w = Model("FerrisWheel")
    n, R = 12, 11.0
    for z in (-1.1, 1.1):
        for i in range(n * 2):
            a, b = math.pi * i / n, math.pi * (i + 1) / n
            pipe(w, (math.cos(a) * R, math.sin(a) * R, z), (math.cos(b) * R, math.sin(b) * R, z), .14, "m_purple", n=5)
            pipe(w, (math.cos(a) * R * .55, math.sin(a) * R * .55, z), (math.cos(b) * R * .55, math.sin(b) * R * .55, z), .08, "m_sky", n=4)
        for i in range(n):
            a = 2 * math.pi * i / n
            strut(w, (0, 0, z), (math.cos(a) * R, math.sin(a) * R, z), .13, "m_white")
    for i in range(n):
        a = 2 * math.pi * i / n
        pipe(w, (math.cos(a) * R, math.sin(a) * R, -1.1), (math.cos(a) * R, math.sin(a) * R, 1.1), .08, "m_white", n=5)
    out = [fr, w]
    for c in ("red", "yellow", "blue"):
        k = Model("FerrisCabin_" + c)
        k.box(-.75, -2.2, -.7, .75, -1.35, .7, "m_" + c)
        k.box(-.8, -.55, -.75, .8, -.4, .75, "m_" + c)
        for x in (-.7, .7):
            for z in (-.65, .65):
                k.box(x - .04, -1.35, z - .04, x + .04, -.55, z + .04, "m_white")
        k.box(-.05, -.4, -.7, .05, .06, .7, "m_white")
        out.append(k)
    return out


def rocket(name="LaunchRocket", s=1.0, gantry=True):
    m = Model(name)
    n = 20
    b = 2.6 if gantry else .9
    m.cylinder(0, 0, 1.55, b, b + 1.8, "m_steel_dark", n=n, r_top=1.7)
    m.cylinder(0, 0, 1.7, b + 1.8, b + 15, "m_white", n=n)
    for y0, y1, c in ((3.2, 4.0, "m_purple"), (9.6, 10.0, "m_steel_dark"), (14.4, 15.0, "m_green")):
        m.cylinder(0, 0, 1.73, b + y0, b + y1, c, n=n, caps=False)
    m.cylinder(0, 0, 1.7, b + 15, b + 16.2, "m_steel_dark", n=n, r_top=1.35)
    m.cylinder(0, 0, 1.35, b + 16.2, b + 22, "m_white", n=n)
    m.cylinder(0, 0, 1.6, b + 22, b + 22.8, "m_purple", n=n)
    m.cylinder(0, 0, 1.6, b + 22.8, b + 25.8, "m_white", n=n)
    m.cylinder(0, 0, 1.6, b + 25.8, b + 28.4, "m_white", n=n, r_top=.75)
    ball(m, "m_white", (0, b + 28.4, 0), (.75, .8, .75), nu=n, nv=8)
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        c, d = math.cos(a), math.sin(a)
        P = [(1.65, b + 1.6), (3.3, b + .2), (3.3, b + 1.6), (1.65, b + 5.2)]
        for sg in (1, -1):
            m.quad("m_purple", [(c * r - d * .07 * sg, y, d * r + c * .07 * sg) for r, y in P], (-d * sg, 0, c * sg))
        for j in range(4):
            p, q = P[j], P[(j + 1) % 4]
            m.quad("m_purple", [(c * p[0] - d * .07, p[1], d * p[0] + c * .07), (c * p[0] + d * .07, p[1], d * p[0] - c * .07), (c * q[0] + d * .07, q[1], d * q[0] - c * .07), (c * q[0] - d * .07, q[1], d * q[0] + c * .07)],
                   (c * (q[1] - p[1]), -(q[0] - p[0]), d * (q[1] - p[1])))
        m.cylinder(c * .8, d * .8, .55, b - .9, b, "m_midgrey", n=8, r_top=.3)
    for t0 in (0, math.pi / 2, math.pi, 3 * math.pi / 2):           # lettering up the side
        k = 4
        for i in range(k):
            a, e = t0 + 1.1 * (i / k - .5), t0 + 1.1 * ((i + 1) / k - .5)
            q = lambda t, y: (-math.sin(t) * 1.725, y, math.cos(t) * 1.725)
            m.quad("m_sign_tank", [q(a, b + 5), q(e, b + 5), q(e, b + 9), q(a, b + 9)], (-math.sin((a + e) / 2), 0, math.cos((a + e) / 2)), [(0, 1 - i / k), (0, 1 - (i + 1) / k), (1, 1 - (i + 1) / k), (1, 1 - i / k)])
    if gantry:
        m.cylinder(0, 0, 7.6, 0, .7, "m_concrete_wall", n=24, cap="m_sidewalk")
        m.cylinder(0, 0, 2.6, .7, 1.7, "m_steel_dark", n=16)
        gx, w = 5.2, 1.35
        for x in (gx - w, gx + w):
            for z in (-w, w):
                m.box(x - .16, .7, z - .16, x + .16, 33, z + .16, "m_red")
        for k in range(9):
            y = 4 + k * 3.6
            for z in (-w, w):
                m.box(gx - w, y - .1, z - .1, gx + w, y + .1, z + .1, "m_red")
                strut(m, (gx - w, y - 3.5, z), (gx + w, y - .1, z), .12, "m_white")
            for x in (gx - w, gx + w):
                m.box(x - .1, y - .1, -w, x + .1, y + .1, w, "m_red")
            m.box(gx - w, y + .1, -w, gx + w, y + .16, w, "m_galv")
        for y in (12, 20, 27.5):
            m.box(1.7, y, -.45, gx - w, y + .9, .45, "m_galv")
        m.cylinder(gx, 0, .08, 33, 39, "m_galv", n=6)
        ball(m, "m_red", (gx, 39, 0), .22, nu=8, nv=6)
        for x, z in ((-7, 6.5), (-7, -6.5)):
            m.cylinder(x, z, .12, .0, 26, "m_galv", n=6, r_top=.05)
    if s != 1:
        t = Model(name)
        t.add(m, s=s)
        m = t
    return m


def garden_rocket():
    """Small display rocket for the lawn, on a plinth."""
    m = rocket("GardenRocket", .5, gantry=False)
    m.cylinder(0, 0, 2.3, -.06, .32, "m_stone", n=16)
    m.cylinder(0, 0, .9, .32, .5, "m_steel_dark", n=12)
    return m


def garden_capsule():
    m = Model("GardenCapsule")
    m.cylinder(0, 0, 2.2, 0, .3, "m_stone", n=16)
    m.cylinder(0, 0, 1.5, .5, .75, "m_brown", n=18, r_top=1.65)
    m.cylinder(0, 0, 1.65, .75, 2.6, "m_white", n=18, r_top=.6)
    m.cylinder(0, 0, .5, 2.6, 2.9, "m_steel_dark", n=12)
    m.cylinder(0, 0, .5, .3, .5, "m_steel_dark", n=8)
    for a in (0, 1.57, 3.14, 4.71):
        ball(m, "m_glassdark", (math.sin(a) * 1.14, 1.65, math.cos(a) * 1.14), (.24, .26, .24), nu=8, nv=6)
    return m


def garden_lander():
    m = Model("GardenLander")
    m.cylinder(0, 0, 3.0, 0, .3, "m_stone", n=18)
    m.cylinder(0, 0, 1.35, 1.3, 2.2, "m_gold", n=8)
    m.cylinder(0, 0, .55, .9, 1.3, "m_steel_dark", n=10, r_top=.3)
    m.box(-.95, 2.2, -.9, .95, 3.5, .9, "m_lightgrey")
    m.box(-.55, 3.5, -.5, .55, 3.9, .5, "m_lightgrey")
    for s in (-1, 1):
        m.box(s * .45 - .22, 2.8, .9, s * .45 + .22, 3.2, .92, "m_glassdark")
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        c, d = math.cos(a), math.sin(a)
        pipe(m, (c * 1.2, 2.0, d * 1.2), (c * 2.35, .42, d * 2.35), .08, "m_gold", n=6)
        m.cylinder(c * 2.35, d * 2.35, .38, .3, .4, "m_gold", n=10)
    m.cylinder(.5, -.3, .03, 3.9, 4.7, "m_chrome", n=5)
    dome(m, "m_chrome", -.4, 3.9, .1, .3, .2, 8, 3)
    return m


def tank_sphere():
    m = Model("TankSphere")
    ball(m, "m_white", (0, 5.4, 0), 3.6, nu=20, nv=14)
    for i in range(6):
        a = i * math.pi / 3
        pipe(m, (math.cos(a) * 3.4, 0, math.sin(a) * 3.4), (math.cos(a) * 3.3, 5.0, math.sin(a) * 3.3), .16, "m_galv", n=6)
    m.cylinder(0, 0, 3.66, 5.2, 5.6, "m_purple", n=20)
    pipe(m, (0, 9, 0), (0, 9.8, 0), .15, "m_galv", n=6)
    return m


def tunnel():
    m = Model("TunnelPortal")
    n, R, W, H = 10, 5.6, 9.5, 9.0
    arc = [(-R * math.cos(math.pi * i / n), 1.6 + R * math.sin(math.pi * i / n)) for i in range(n + 1)]
    f = Wall(m, (0, 0, 0), (0, 0, 1))
    for s in (-1, 1):
        f.m.quad("m_concrete_wall", [(s * R, 0, 0), (s * W, 0, 0), (s * W, H, 0), (s * R, H, 0)], (0, 0, 1), [(0, 0), (2, 0), (2, 4.5), (0, 4.5)])
        m.quad("m_concrete_wall", [(s * W, 0, 0), (s * W, 0, -14), (s * W, H, -14), (s * W, H, 0)], (s, 0, 0), [(0, 0), (7, 0), (7, 4.5), (0, 4.5)])
        m.quad("m_steel_dark", [(s * R, 0, 0), (s * R, 1.6, 0), (s * R, 1.6, -8), (s * R, 0, -8)], (-s, 0, 0))
    for (x0, y0), (x1, y1) in zip(arc, arc[1:]):
        m.quad("m_concrete_wall", [(x0, y0, 0), (x1, y1, 0), (x1, H, 0), (x0, H, 0)], (0, 0, 1), [(x0 / 2, y0 / 2), (x1 / 2, y1 / 2), (x1 / 2, H / 2), (x0 / 2, H / 2)])
        m.quad("m_steel_dark", [(x0, y0, 0), (x1, y1, 0), (x1, y1, -8), (x0, y0, -8)], (-(x0 + x1), 3.2 - y0 - y1, 0))
    m.quad("m_black", [(-R, 0, -8), (R, 0, -8), (R, 7.5, -8), (-R, 7.5, -8)], (0, 0, 1))
    m.box(-W - .2, H, -14, W + .2, H + .6, .4, "m_stone", tile=2)
    m.quad("m_asphalt_road", [(-R, .03, 0), (R, .03, 0), (R, .03, -8), (-R, .03, -8)], (0, 1, 0), [(0, 0), (2.8, 0), (2.8, 2), (0, 2)])
    for x in (-2, 2):
        m.box(x - .5, 6.4, -6, x + .5, 6.5, -1, "m_head")
    return m


def playground():
    m = Model("Playground")
    for x in (-1, 1):
        for z in (-1, 1):
            m.box(x - .07, 0, z - .07, x + .07, 3.0, z + .07, "m_yellow")
    m.box(-1.1, 1.5, -1.1, 1.1, 1.62, 1.1, "m_playblue")
    cone(m, "m_red", 0, 3.0, 0, 1.9, 1.3, 4, math.pi / 4)
    m.quad("m_green", [(-.45, 1.6, 1.1), (.45, 1.6, 1.1), (.45, .15, 4.0), (-.45, .15, 4.0)], (0, 2.9, 1.45))
    m.quad("m_green", [(-.45, 1.5, 1.1), (.45, 1.5, 1.1), (.45, .05, 4.0), (-.45, .05, 4.0)], (0, -2.9, -1.45))
    for s in (-1, 1):
        q = [(s * .45, 1.55, 1.1), (s * .45, 1.9, 1.1), (s * .45, .4, 4.0), (s * .45, .1, 4.0)]
        double_quad(m, "m_yellow", q, (s, 0, 0), [(0, 0)] * 4)
    for k in range(5):
        m.box(-1.75, .25 + k * .28, -.35, -1.1 - (4 - k) * 0, .3 + k * .28, .35, "m_red") if k == 4 else m.box(-1.75 + k * .12, .25 + k * .28, -.35, -1.6 + k * .12, .3 + k * .28, .35, "m_red")
    for z in (-1, 1):                                               # swings
        for s in (-1, 1):
            pipe(m, (5, 2.6, z * 2.2), (5 + s * 1.0, 0, z * 2.2), .06, "m_playblue", n=6)
    pipe(m, (5, 2.6, -2.2), (5, 2.6, 2.2), .06, "m_playblue", n=6)
    for z in (-1, 1):
        for d in (-.22, .22):
            pipe(m, (5, 2.6, z + d), (5, .55, z + d), .015, "m_steel_dark", n=4)
        m.box(4.85, .5, z - .27, 5.15, .55, z + .27, "m_black")
    return m


def hoop():
    m = Model("BasketballHoop")
    m.box(-.08, 0, -1.2, .08, 3.4, -1.04, "m_steel_dark")
    m.box(-.06, 3.2, -1.1, .06, 3.32, -.1, "m_steel_dark")
    m.box(-.9, 2.9, -.1, .9, 3.95, -.05, "m_white")
    m.box(-.3, 3.1, -.05, .3, 3.5, -.035, "m_orange")
    m.torus(0, 3.05, .22, .23, .02, "m_orange", "m_orange", seg=10, side=4)
    return m


def duck():
    m = Model("Duck")
    ball(m, "m_duck", (0, .12, 0), (.14, .1, .24), nu=8, nv=6)
    ball(m, "m_duckhead", (0, .32, .17), (.075, .085, .085), nu=8, nv=6)
    m.box(-.03, .28, .24, .03, .32, .34, "m_yellow")
    m.cylinder(0, .15, .045, .16, .28, "m_white", n=6)
    return m


def plush():
    """Coco: strawberry-blonde ponytail and a paint-splashed smock, resting by the moon fountain. Our own character."""
    hair = "m_plush_honey"
    m = plush_base("MiniPlush_Coco", hair, "m_plush_coral", "m_plush_coral_dark", "m_plush_face")
    ball(m, "m_plush_berry", (0, .285, -.012), (.082, .026, .074), nu=18, nv=8)          # beret, a bit too big
    ball(m, "m_plush_berry", (.03, .3, -.01), (.06, .022, .056), nu=16, nv=8)
    pipe(m, (.03, .318, -.01), (.036, .338, -.01), .006, "m_plush_berry", n=6)
    ball(m, hair, (0, .2, -.115), (.032, .036, .03), nu=12, nv=8)                       # ponytail
    ball(m, hair, (0, .15, -.13), (.028, .05, .025), nu=12, nv=8)
    ball(m, "m_plush_mint", (0, .225, -.1), (.02, .02, .016), nu=10, nv=6)
    for s in (-1, 1):
        ball(m, hair, (s * .086, .17, .03), (.016, .04, .02), nu=10, nv=8)
    pipe(m, (-.045, .068, .092), (.05, .118, .085), .006, "m_wood", n=6)                 # paintbrush
    ball(m, "m_chrome", (.05, .118, .085), (.009, .009, .009), nu=8, nv=6)
    ball(m, "m_sky", (.058, .124, .085), (.013, .013, .011), nu=8, nv=6)
    for x, y, c in ((-.03, .1, "m_plush_gold"), (.02, .062, "m_sky"), (-.008, .05, "m_plush_mint")):
        ball(m, c, (x, y, .052), (.011, .011, .008), nu=8, nv=6)
    return m


CARS = {"Sedan_Red": ("m_car_red", "sedan"), "Sedan_White": ("m_car_white", "sedan"), "Sedan_Blue": ("m_car_blue", "sedan"), "Sedan_Teal": ("m_car_teal", "sedan"),
        "SUV_Black": ("m_car_black", "suv"), "SUV_Silver": ("m_car_silver", "suv"), "SUV_Green": ("m_car_green", "suv"),
        "Pickup_Blue": ("m_car_blue", "pickup"), "Pickup_White": ("m_car_white", "pickup"), "Taxi": ("m_car_yellow", "sedan"), "Van_White": ("m_car_white", "van"), "Van_Red": ("m_car_red", "van")}
WALKERS = [("Walker_A", "m_skin_a", "m_hair_a", "m_red", "m_jeans", False, None), ("Walker_B", "m_skin_b", "m_hair_c", "m_yellow", "m_steel_dark", True, "m_tj_red"),
           ("Walker_C", "m_skin_c", "m_hair_c", "m_teal", "m_jeans", False, None), ("Walker_D", "m_skin_a", "m_hair_b", "m_purple", "m_navy", True, None),
           ("Walker_E", "m_skin_b", "m_hair_a", "m_hd_orange", "m_brown", False, "m_hd_orange")]


def props():
    out = [tree_leafy("Tree_Oak", "m_leafy", 7.5, 2.6, 1), tree_leafy("Tree_Round", "m_leafy", 6.0, 2.0, 5), tree_leafy("Tree_Gold", "m_leafy_gold", 6.6, 2.1, 9, "m_birch"),
           tree_pine("Tree_Pine", 9.5, 2.3, 0), bush(), flowerbed(), hedge(), iron_fence(), bus(), box_truck(), street_lamp(), bench(), hydrant(), mailbox(), trash_can(), stop_sign(),
           bus_stop(), flagpole("FlagPole_US", "m_flag_us"), flagpole("FlagPole_LLASO", "m_flag_llaso"), monument(), moon_fountain(), water_tower(), rocket(), garden_rocket(), garden_capsule(),
           garden_lander(), tank_sphere(), tunnel(), playground(), hoop(), duck(), plush()]
    out += [car("Car_" + k, *v) for k, v in CARS.items()]
    for w in WALKERS:
        out += walker(*w)
    out += hero()
    out += ferris()
    out += [street_sign(k) for k in ("apollo", "tranq", "orbit", "luna", "crater")]
    return out
