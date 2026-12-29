"""Models of the robot hangar pack. Every prop stands on y = 0 (or hangs / is wall-mounted as noted), front = +Z, centred.
Wall props have their back on z = 0. Baked parts (deck, floor paint, cable tray) are in facility file coordinates."""
from parts import *  # noqa: F401,F403
from core import _norm
from textures import CREW, MODULES, PAINTS

WALL_E, WALL_W, WALL_S, WALL_N, CEIL = 37.55, 22.25, 7.25, 46.35, 9.0      # inside faces of the hangar
BAY_W, BAY_Z0 = 3.6, 8.0                                                    # the four small bays along the east wall
FOX_X = 26.6                                                                # Foxtrot's straight line: bay, main lane, repair dock
CHG = 0.78                                                                  # chargers never reach further out than this
DECK = dict(x1=24.6, z0=19.5, z1=34.5, y=4.35, steps=25, run=0.26, sx0=22.30, sx1=23.40)


def annulus(m, mat, r0, r1, y, seg=40, a0=0.0, a1=2 * math.pi, cx=0.0, cz=0.0):
    for i in range(seg):
        a, b = a0 + (a1 - a0) * i / seg, a0 + (a1 - a0) * (i + 1) / seg
        P = [(cx + r * math.cos(t), y, cz + r * math.sin(t)) for r, t in ((r0, a), (r0, b), (r1, b), (r1, a))]
        m.quad(mat, P, (0, 1, 0))


def cable(m, pts, r, mat="m_rubber", n=8):
    for a, b in zip(pts, pts[1:]):
        pipe(m, a, b, r, mat, n=n)
    for p in pts[1:-1]:
        ball(m, mat, p, r * 1.02, nu=8, nv=6)


def sag(a, b, drop, k=8):
    return [tuple(a[i] + (b[i] - a[i]) * t - (drop * 4 * t * (1 - t) if i == 1 else 0) for i in range(3)) for t in [j / k for j in range(k + 1)]]


def wheel(m, c, r, w, hub="m_purple", glow="m_glow_cyan", axis=0):
    """Robot wheel, axle along x (0) or z (2)."""
    d = [0, 0, 0]
    d[axis] = 1
    e = lambda t: tuple(c[i] + d[i] * t for i in range(3))
    pipe(m, e(-w / 2), e(w / 2), r, "m_tire", n=18, cap_mat="m_rubber")
    pipe(m, e(-w / 2 - .012), e(w / 2 + .012), r * .62, hub, n=14)
    pipe(m, e(-w / 2 - .022), e(w / 2 + .022), r * .25, glow, n=10)


# ------------------------------------------------------------------ charging bays

def bay_floor(robot):
    big = robot == "FOXTROT"
    w, d = (4.6, 7.67) if big else (3.2, 3.467)
    z0 = 0.96 if big else 0.80
    m = Model("BayFloor_" + robot.title())
    m.box(-w / 2, 0, z0, w / 2, 0.012, z0 + d, "m_steel_dark", faces={"+y": None, "-y": None})
    m.picture_up("m_floor_" + robot.lower(), w, d, 0, 0.012, z0 + d / 2)
    return m


def bay_sign(robot):
    big = robot == "FOXTROT"
    w, h = (4.0, 1.0) if big else (2.6, 0.65)
    m = panel_model("BaySign_" + robot.title(), w, h, "m_sign_" + robot.lower(), depth=0.10, frame=0.05)
    g = CREW[robot][1]
    m.box(-w / 2 - .05, -.10, .02, w / 2 + .05, -.055, .08, g)
    return m


def bay_divider():
    m = Model("BayDivider")
    L = 3.25
    m.box(-.06, .10, .0, .06, 1.05, L, "m_white")
    m.box(-.075, 0, .0, .075, .10, L + .015, "m_steel_dark")
    m.box(-.075, 1.05, .0, .075, 1.11, L + .015, "m_purple")
    m.box(-.03, 1.11, .30, .03, 1.135, L - .05, "m_glow_purple")
    m.box(-.075, .10, L, .075, 1.05, L + .08, "m_hazard", tile=.4)
    m.box(-.065, .55, .25, .065, .63, L, "m_blue")
    m.box(-.06, 1.11, 0, .06, 4.30, .16, "m_steel_dark")            # light post on the wall
    m.box(-.025, 1.3, .16, .025, 4.2, .175, "m_glow_purple")
    return m


def screen_post(m, robot, x, y, z, w=.44, h=.55, body=True):
    if body:
        m.box(x - .05, .0, z - .13, x + .05, y - h / 2, z - .03, "m_steel_dark")
    m.box(x - w / 2 - .03, y - h / 2 - .03, z - .12, x + w / 2 + .03, y + h / 2 + .03, z, "m_black")
    m.picture("m_scr_" + robot.lower(), w, h, x, y, z + .004)


def contacts(m, y, z, xs, h=.16):
    for x in xs:
        m.box(x - .07, y - h / 2, z - .10, x + .07, y + h / 2, z - .03, "m_black")
        m.box(x - .045, y - h / 2 + .03, z - .03, x + .045, y + h / 2 - .03, z, "m_copper")


def charger_delta():
    """A low dock, like the ones little round vacuum robots have. Only a lot bigger."""
    m, g = Model("Charger_Delta"), CREW["DELTA"][1]
    m.box(-.80, 0, 0, .80, .50, .46, "m_white")
    m.box(-.86, .50, 0, .86, .58, .50, "m_green")
    m.box(-.72, .06, .46, .72, .40, .49, "m_black")
    m.box(-.60, .33, .49, .60, .36, .50, g)
    contacts(m, .19, .62, (-.30, .30))
    for x in (-.30, .30):
        m.box(x - .05, .14, .49, x + .05, .24, .52, "m_steel_dark")
    for s in (-1, 1):
        m.box(s * .93 - .07, 0, 0, s * .93 + .07, .30, .60, "m_steel_dark")       # guides
        m.box(s * .93 - .03, .30, .06, s * .93 + .03, .32, .56, g)
    m.box(-.10, .58, .04, .10, 1.25, .14, "m_steel_dark")
    screen_post(m, "DELTA", 0, 1.62, .20, .56, .70, body=False)
    m.cylinder(0, .14, .035, 2.0, 2.10, g, n=10)
    return m


def charger_charlie():
    """Slim tower with a bent arm that holds the plug over the robot's back."""
    m, g = Model("Charger_Charlie"), CREW["CHARLIE"][1]
    m.box(-.60, 0, 0, .60, .14, .70, "m_steel_dark")
    m.box(-.60, .14, .60, .60, .16, .70, "m_hazard", tile=.3)
    m.box(-.36, .14, .04, .36, 2.35, .44, "m_white")
    for s in (-1, 1):
        a, b = sorted((s * .36, s * .41))
        m.box(a, .30, .10, b, 2.2, .38, "m_purple")
        a, b = sorted((s * .41, s * .425))
        m.box(a, .40, .20, b, 2.1, .28, g)
    m.box(-.40, 2.35, .0, .40, 2.45, .48, "m_purple")
    screen_post(m, "CHARLIE", 0, 1.78, .46, .52, .65, body=False)
    m.box(-.26, .92, .44, .26, 1.28, .50, "m_black")
    contacts(m, 1.10, .64, (-.13, .13), .2)
    for x in (-.13, .13):
        m.box(x - .04, 1.05, .50, x + .04, 1.15, .54, "m_steel_dark")
    m.cylinder(-.22, .24, .045, 2.45, 2.60, g, n=12)
    arm = [(.18, 2.45, .24), (.18, 2.95, .24), (.18, 2.95, .66)]
    cable(m, arm, .045, "m_chrome", 10)
    m.box(.09, 2.62, .60, .27, 2.93, .74, "m_steel_dark")
    m.box(.13, 2.55, .63, .23, 2.62, .71, "m_copper")
    cable(m, sag((.40, .70, .52), (.50, 2.30, .30), 0.0, 1), .022)
    return m


def charger_echo():
    """A wide, low power bar that meets Echo's flat back, with a big panel behind it."""
    m, g = Model("Charger_Echo"), CREW["ECHO"][1]
    m.box(-1.0, 0, 0, 1.0, .12, .60, "m_steel_dark")
    m.box(-.95, .12, 0, .95, .95, .42, "m_white")
    m.box(-1.0, .95, 0, 1.0, 1.05, .46, "m_cyan")
    m.box(-.80, .30, .42, .80, .78, .47, "m_black")
    m.box(-.74, .70, .47, .74, .73, .478, g)
    for x in (-.45, .45):
        pipe(m, (x, .50, .47), (x, .50, .60), .05, "m_chrome", n=10)
    contacts(m, .50, .70, (-.45, .45), .24)
    m.box(-.62, 1.05, .02, .62, 2.55, .16, "m_steel_dark")
    m.box(-.62, 2.55, .02, .62, 2.62, .20, "m_cyan")
    screen_post(m, "ECHO", 0, 1.95, .24, .72, .90, body=False)
    for s in (-1, 1):
        m.box(s * .55 - .03, 1.15, .16, s * .55 + .03, 2.45, .175, g)
        m.box(s * .86 - .05, 1.05, .10, s * .86 + .05, 1.55, .20, "m_steel_dark")
        cable(m, sag((s * .86, 1.50, .22), (s * .66, 1.12, .30), .10, 6), .022)
        m.cylinder(s * .86, .15, .05, 1.55, 1.66, g, n=10)
    return m


def charger_hotel():
    """A tall frame with a socket for the back and a rest for each hand."""
    m, g = Model("Charger_Hotel"), CREW["HOTEL"][1]
    m.box(-1.08, 0, 0, 1.08, .12, .62, "m_steel_dark")
    for s in (-1, 1):
        m.box(s * .90 - .16, .12, .04, s * .90 + .16, 2.95, .42, "m_white")
        m.box(s * .90 - .04, .30, .42, s * .90 + .04, 2.80, .432, g)
        m.box(s * .90 - .13, 1.18, .42, s * .90 + .13, 1.30, .72, "m_steel_dark")    # hand rest
        m.box(s * .90 - .11, 1.30, .46, s * .90 + .11, 1.33, .70, "m_blue")
    m.box(-1.08, 2.95, 0, 1.08, 3.15, .48, "m_blue")
    m.box(-.74, .12, .04, .74, 2.95, .14, "m_steel_dark")
    m.box(-.30, .50, .14, .30, 1.45, .46, "m_white")
    m.box(-.24, .60, .46, .24, 1.35, .49, "m_black")
    contacts(m, .98, .64, (-.11, .11), .3)
    for x in (-.11, .11):
        m.box(x - .04, .90, .49, x + .04, 1.06, .54, "m_steel_dark")
    screen_post(m, "HOTEL", 0, 2.25, .24, .80, 1.0, body=False)
    for s in (-1, 1):
        cable(m, sag((s * .30, .75, .30), (s * .74, 1.6, .24), .30, 8), .024)
    m.box(-.5, 2.88, .2, .5, 2.95, .4, "m_glow_white")
    return m


def charger_foxtrot():
    """Everything Foxtrot does is oversized, so this is basically a small power station."""
    m, g = Model("Charger_Foxtrot"), CREW["FOXTROT"][1]
    m.box(-2.0, 0, 0, 2.0, .16, .74, "m_steel_dark")
    m.box(-2.0, .0, .74, 2.0, .16, .76, "m_hazard", tile=.4)
    for s in (-1, 1):
        a, b = sorted((s * .85, s * 1.90))
        m.box(a, .16, .02, b, 2.55, .62, "m_white")
        m.box(a - .03, 2.55, .0, b + .03, 2.67, .66, "m_orange")
        m.box(a + .10, .35, .62, b - .10, 1.05, .635, "m_vent", tile=.5)
        for k in range(4):
            m.box(a + .14, 1.25 + k * .28, .62, b - .14, 1.37 + k * .28, .635, g if k < 3 else "m_glow_green")
        x = (a + b) / 2
        for q in (-.25, 0, .25):                                       # insulators
            m.cylinder(x + q, .33, .07, 2.67, 2.76, "m_steel_dark", n=10)
            m.cylinder(x + q, .33, .05, 2.76, 2.92, "m_orange", n=10)
            m.cylinder(x + q, .33, .025, 2.92, 3.0, "m_copper", n=8)
    m.box(-.85, .16, .02, .85, 2.30, .40, "m_steel_dark")
    screen_post(m, "FOXTROT", 0, 1.80, .50, .72, .90, body=False)
    m.box(-.62, .50, .40, .62, 1.05, .56, "m_black")
    m.box(-.55, .96, .56, .55, 1.0, .57, g)
    contacts(m, .72, .86, (-.36, .36), .36)
    for x in (-.36, .36):
        m.box(x - .06, .60, .56, x + .06, .84, .76, "m_chrome")
    for s in (-1, 1):
        cable(m, sag((s * .60, 1.18, .46), (s * .95, .95, .70), .40, 8), .045)
        m.box(s * .95 - .07, .88, .63, s * .95 + .07, 1.02, .72, "m_orange")
    return m


def cable_tray():
    """Baked. Power for the bays: a tray along the east wall with a drop to every sign."""
    m = Model("CableTray")
    x0, x1 = WALL_E - .34, WALL_E - .04
    z0, z1 = 7.6, 22.6
    fbox(m, x0, 4.62, z0, x1, 4.66, z1, "m_steel")
    fbox(m, x0 - .02, 4.60, z0, x0, 4.76, z1, "m_steel")
    fbox(m, x1, 4.60, z0, x1 + .02, 4.76, z1, "m_steel")
    for i, c in enumerate(("m_rubber", "m_purple", "m_cyan", "m_orange")):
        x = x0 + .05 + i * .066
        pipe(m, (-x, 4.695, z0 + .02), (-x, 4.695, z1 - .02), .028, c, n=8)
    for k in range(5):
        z = BAY_Z0 + k * BAY_W
        fbox(m, WALL_E - .30, 4.50, z - .03, WALL_E, 4.60, z + .03, "m_steel_dark")
    for k in range(4):
        z = BAY_Z0 + (k + .5) * BAY_W
        for q in (-.12, .12):
            pipe(m, (-(WALL_E - .08), 4.62, z + q), (-(WALL_E - .08), 4.115, z + q), .025, "m_rubber", n=8)
    # and round the corner to the power cabinets on the south wall
    pipe(m, (-(WALL_E - .2), 4.69, z0), (-(WALL_E - .2), 4.69, WALL_S + .15), .05, "m_rubber")
    pipe(m, (-(WALL_E - .2), 4.69, WALL_S + .15), (-31.4, 4.69, WALL_S + .15), .05, "m_rubber")
    ball(m, "m_rubber", (-(WALL_E - .2), 4.69, WALL_S + .15), .052)
    pipe(m, (-31.4, 4.69, WALL_S + .15), (-31.4, 2.62, WALL_S + .15), .05, "m_rubber")
    ball(m, "m_rubber", (-31.4, 4.69, WALL_S + .15), .052)
    return m


def power_cabinets():
    m = Model("PowerCabinets")
    for i in range(4):
        x = -1.6 + i * .8
        m.box(x + .01, .08, 0, x + .79, 2.45, .58, "m_white")
        m.box(x + .06, .16, .58, x + .74, 2.36, .60, "m_lightgrey")
        m.box(x + .14, .28, .60, x + .66, .80, .61, "m_vent", tile=.5)
        m.box(x + .64, 1.15, .60, x + .68, 1.45, .64, "m_chrome")
        for k, c in enumerate(("m_glow_green", "m_glow_green", "m_glow_amber")):
            m.box(x + .16 + k * .12, 2.18, .60, x + .22 + k * .12, 2.24, .612, c)
    m.box(-1.6, 0, 0, 1.6, .08, .55, "m_black")
    m.box(-1.62, 2.45, 0, 1.62, 2.58, .62, "m_purple")
    m.box(-.74, 1.52, .60, -.06, 2.08, .62, "m_black")
    m.picture("m_scr_desk_b", .60, .3375, -.40, 1.80, .623)
    for x in (-1.2, 1.2):
        m.picture("m_sign_volt", .30, .30, x, 1.80, .603)
    m.picture("m_scr_desk_c", .52, .2925, .4, 1.80, .603)
    return m


def battery_pack(m, x, y, z, w=.52, h=.56, d=.44, c="m_blue"):
    """Spare robot battery, front at +Z."""
    m.box(x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2, "m_steel_dark")
    m.box(x - w / 2 - .01, y + h * .72, z - d / 2 - .01, x + w / 2 + .01, y + h * .88, z + d / 2 + .01, c)
    m.box(x - .12, y + .08, z + d / 2, x + .12, y + .13, z + d / 2 + .04, "m_chrome")
    m.picture("m_scr_batt", w * .72, w * .24, x, y + h * .46, z + d / 2 + .006)
    for s in (-1, 1):
        m.box(x + s * .14 - .03, y + h, z - .04, x + s * .14 + .03, y + h + .04, z + .04, "m_copper")


BATT = dict(n=5, pitch=.72, rows=(.22, 1.12), empty=(3, 1))


def battery_rack():
    m = Model("BatteryRack")
    w = BATT["n"] * BATT["pitch"] / 2
    for i in range(BATT["n"] + 1):
        x = -w + i * BATT["pitch"]
        m.box(x - .025, 0, .02, x + .025, 2.0, .60, "m_white" if i in (0, BATT["n"]) else "m_steel")
    for y in (.14, 1.04, 1.96):
        m.box(-w - .03, y, .015, w + .03, y + .06, .62, "m_purple" if y > 1.5 else "m_steel_dark")
    m.box(-w, .20, .0, w, 1.96, .02, "m_navy")
    for r, y in enumerate(BATT["rows"]):
        for i in range(BATT["n"]):
            if (i, r) == BATT["empty"]:
                continue
            m.tag = "battery_%d_%d" % (r, i)
            battery_pack(m, -w + (i + .5) * BATT["pitch"], y - .02, .34, c=("m_blue", "m_purple", "m_green", "m_cyan", "m_orange")[(i + r * 2) % 5])
    m.tag = ""
    m.box(-.75, 2.02, .08, .75, 2.36, .14, "m_black")
    m.picture("m_sign_battery", 1.4, .275, 0, 2.19, .145)
    return m


# ------------------------------------------------------------------ mission desk and wall screens

def crew_screens():
    m = Model("CrewScreens")
    for x, w, t in ((0, 5.0, "m_scr_crew"), (-3.47, 1.667, "m_scr_map"), (3.47, 1.667, "m_scr_power")):
        m.box(x - w / 2 - .05, -.05, 0, x + w / 2 + .05, 2.05, .09, "m_black")
        m.picture(t, w, 2.0, x, 1.0, .094)
    m.box(-4.36, 2.09, .0, 4.36, 2.17, .13, "m_purple")
    m.box(-4.30, 2.10, .13, 4.30, 2.13, .14, "m_glow_purple")
    m.box(-4.36, -.15, .0, 4.36, -.09, .13, "m_purple")
    return m


def fleet_desk():
    """Long curved desk. The people sit on the +Z side and look towards -Z, at the wall screens."""
    m = Model("FleetDesk")
    seg = [(-1.55, 18), (0, 0), (1.55, -18)]
    for x, a in seg:
        t = math.radians(a)
        dz = .24 if a else 0
        c, s = math.cos(t), math.sin(t)

        def T(px, py, pz):
            return (x + c * px + s * pz, py, dz - s * px + c * pz)

        def bx(x0, y0, z0, x1, y1, z1, mat, glow=None):
            P = lambda i, j, k: T((x0, x1)[i], (y0, y1)[j], (z0, z1)[k])
            for ax, ps, n in (("+x", [(1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)], (c, 0, -s)), ("-x", [(0, 0, 0), (0, 1, 0), (0, 1, 1), (0, 0, 1)], (-c, 0, s)),
                              ("+y", [(0, 1, 0), (1, 1, 0), (1, 1, 1), (0, 1, 1)], (0, 1, 0)), ("-y", [(0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)], (0, -1, 0)),
                              ("+z", [(1, 0, 1), (0, 0, 1), (0, 1, 1), (1, 1, 1)], (s, 0, c)), ("-z", [(1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)], (-s, 0, -c))):
                m.quad(mat, [P(*p) for p in ps], n)
        w = .74
        bx(-w, 0, -.32, w, .70, -.22, "m_purple")
        bx(-w + .02, .12, -.335, w - .02, .16, -.32, "m_glow_purple")
        for q in (-w + .03, w - .09):
            bx(q, 0, -.22, q + .06, .70, .28, "m_white")
        bx(-w, .70, -.36, w, .76, .36, "m_white")
        bx(-.05, .76, -.24, .05, .95, -.18, "m_steel_dark")
        bx(-.42, .92, -.20, .42, 1.42, -.15, "m_black")
        k = {18: "a", 0: "b", -18: "c"}[a]
        P = [T(.38, .955, -.144), T(-.38, .955, -.144), T(-.38, 1.385, -.144), T(.38, 1.385, -.144)]
        m.quad("m_scr_desk_" + k, P, (s, 0, c), [(0, 0), (1, 0), (1, 1), (0, 1)])
        P = [T(-.25, .772, .22), T(.25, .772, .22), T(.25, .772, .04), T(-.25, .772, .04)]
        m.quad("m_keyboard", P, (0, 1, 0), [(1, 0), (0, 0), (0, 1), (1, 1)])
    m.cylinder(.55, .16, .042, .76, .86, "m_green", n=12, cap="m_coffee")
    return m


# ------------------------------------------------------------------ repair dock (big enough for Foxtrot at its GameTest size)

DOCK = dict(ix=2.10, cx=2.30, z=3.5, top=5.6, hook=4.80)


def repair_dock():
    m = Model("RepairDock")
    X, Z = DOCK["cx"], DOCK["z"]
    for x in (-X, X):
        for z in (-Z, Z):
            m.box(x - .19, .06, z - .19, x + .19, 5.25, z + .19, "m_yellow")
            m.box(x - .26, 0, z - .26, x + .26, .06, z + .26, "m_steel_dark")
            m.box(x - .20, .30, z - .20, x + .20, 1.30, z + .20, "m_hazard", tile=.5)
        s = 1 if x < 0 else -1
        a, b = sorted((x + s * .19, x + s * .205))
        for z in (-Z, Z):
            m.box(a, 1.5, z - .04, b, 5.0, z + .04, "m_glow_white")
        m.box(x - .19, 5.25, -Z - .19, x + .19, 5.60, Z + .19, "m_yellow")
        m.box(x - .05, 5.60, -Z, x + .05, 5.68, Z, "m_steel_dark")                # hoist rail
        for z in (-1.75, 1.75):                                                   # tool reels
            q = x + s * .10
            m.tag = ""
            m.box(q - .10, 4.98, z - .12, q + .10, 5.25, z + .12, "m_purple")
            m.tag = "tool_%d_%d" % (x > 0, z > 0)
            pipe(m, (q, 4.98, z), (q, 2.55, z), .012, "m_orange", n=6)
            m.box(q - .035, 2.25, z - .03, q + .035, 2.55, z + .03, "m_steel_dark")
            m.box(q - .035, 2.44, z + .03, q + .035, 2.55, z + .20, "m_green")
            pipe(m, (q, 2.495, z + .20), (q, 2.495, z + .30), .018, "m_chrome", n=8)
        m.tag = ""
    for z in (-Z, Z):
        m.box(-X + .19, 5.28, z - .13, X - .19, 5.55, z + .13, "m_yellow")
        m.box(-X + .30, 5.265, z - .06, X - .30, 5.28, z + .06, "m_glow_white")
    m.tag = "bridge"
    m.box(-X - .10, 5.68, .40, X + .10, 5.98, .76, "m_orange")                     # bridge
    m.box(-.35, 5.98, .32, .35, 6.20, .84, "m_steel_dark")
    m.box(-.22, 5.36, .40, .22, 5.68, .76, "m_steel_dark")
    m.tag = "rope"
    for x in (-.07, .07):
        pipe(m, (x, 5.36, .58), (x, 5.12, .58), .012, "m_chrome", n=6)
    m.tag = "hook"
    m.box(-.13, 4.98, .50, .13, 5.12, .66, "m_yellow")
    cable(m, [(0, 4.98, .58), (0, 4.90, .58), (.08, 4.84, .58), (0, 4.80, .58), (-.07, 4.85, .58)], .02, "m_chrome")
    m.tag = ""
    m.box(-1.80, 5.62, Z + .02, 1.80, 6.22, Z + .10, "m_black")
    m.picture("m_sign_repair", 3.5, .557, 0, 5.92, Z + .104)
    return m


def dock_floor():
    m = Model("RepairDockFloor")
    w, z, b = 1.95, 3.9, .22
    m.box(-w, 0, -z, w, .010, z, "m_tread", tile=.5)
    for x0, z0, x1, z1 in ((-w, -z, -w + b, z), (w - b, -z, w, z), (-w + b, -z, w - b, -z + b)):
        m.box(x0, 0, z0, x1, .014, z1, "m_hazard", tile=.6)
    for x in (-1.0, 1.0):
        m.box(x - .28, 0, -2.6, x + .28, .015, 2.6, "m_steel_dark")
    return m


def workbench():
    m = Model("Workbench")
    w = 1.2
    m.box(-w, .86, .02, w, .93, .76, "m_wood")
    m.box(-w + .03, .30, .06, w - .03, .34, .70, "m_steel")
    for x in (-w + .06, w - .06):
        for z in (.09, .69):
            m.box(x - .04, 0, z - .04, x + .04, .86, z + .04, "m_steel_dark")
    m.box(.30, .42, .10, .98, .86, .70, "m_purple")
    for k in range(3):
        m.box(.33, .45 + k * .135, .70, .95, .57 + k * .135, .715, "m_lightgrey")
        m.box(.56, .52 + k * .135, .715, .72, .54 + k * .135, .735, "m_chrome")
    m.box(-w, 1.12, .0, w, 2.30, .04, "m_pegboard", tile=.5)
    m.box(-w, 2.30, .0, w, 2.36, .30, "m_steel_dark")
    m.box(-w + .1, 2.285, .16, w - .1, 2.30, .26, "m_glow_white")
    for i in range(6):                                                   # spanners, small to large
        x, h = -1.05 + i * .13, .20 + i * .035
        m.box(x - .016, 2.05 - h, .045, x + .016, 2.05, .06, "m_chrome")
        for y in (2.05, 2.05 - h - .06):
            m.box(x - .036, y, .045, x + .036, y + .06, .062, "m_chrome")
    for i, c in enumerate(("m_red", "m_orange", "m_green", "m_blue")):    # screwdrivers
        x = -.12 + i * .11
        m.box(x - .022, 1.88, .045, x + .022, 2.04, .085, c)
        m.box(x - .008, 1.66, .055, x + .008, 1.88, .07, "m_chrome")
    m.box(.46, 1.60, .045, .52, 2.0, .08, "m_wood")                      # hammer
    m.box(.38, 2.0, .045, .60, 2.09, .10, "m_steel")
    pipe(m, (.86, 1.82, .045), (.86, 1.82, .10), .17, "m_orange", n=18, cap_mat="m_orange")
    pipe(m, (.86, 1.82, .10), (.86, 1.82, .115), .09, "m_black", n=14)
    for i, c in enumerate(("m_blue", "m_yellow", "m_green", "m_red", "m_cyan")):
        x = -1.02 + i * .23
        m.box(x - .10, 1.16, .045, x + .10, 1.34, .20, c)
        m.box(x - .08, 1.335, .06, x + .08, 1.345, .185, "m_black")
    m.box(-.98, .93, .30, -.70, .99, .58, "m_steel")                      # vise
    m.box(-.93, .99, .33, -.75, 1.12, .41, "m_blue")
    m.box(-.93, .99, .47, -.75, 1.12, .55, "m_blue")
    pipe(m, (-.84, 1.04, .55), (-.84, 1.04, .74), .015, "m_chrome", n=8)
    wheel(m, (-.32, .93 + .075, .42), .075, .06)                         # something being fixed
    m.box(-.10, .93, .32, .14, 1.02, .52, "m_steel_dark")
    m.box(-.06, 1.02, .36, .10, 1.035, .48, "m_glow_green")
    pipe(m, (.98, .93, .22), (.98, 1.28, .22), .014, "m_steel_dark", n=8)
    pipe(m, (.98, 1.28, .22), (.70, 1.42, .40), .014, "m_steel_dark", n=8)
    m.cylinder(.70, .40, .09, 1.33, 1.42, "m_purple", n=12, r_top=.03)
    m.cylinder(.70, .40, .07, 1.322, 1.33, "m_glow_white", n=12)
    return m


def tool_chest():
    m = Model("ToolChest")
    for x in (-.36, .36):
        for z in (-.18, .18):
            pipe(m, (x - .02, .06, z), (x + .02, .06, z), .06, "m_rubber", n=12)
            m.box(x - .035, .06, z - .03, x - .021, .13, z + .03, "m_steel")
    m.box(-.45, .13, -.26, .45, 1.02, .26, "m_purple", faces={"+z": None})
    m.quad("m_drawers", [(.45, .13, .26), (-.45, .13, .26), (-.45, 1.02, .26), (.45, 1.02, .26)], (0, 0, 1))
    m.box(-.46, 1.02, -.27, .46, 1.06, .27, "m_black")
    m.tag = "toolbox"
    m.box(-.28, 1.06, -.13, .22, 1.26, .13, "m_red")
    m.box(-.10, 1.26, -.02, .04, 1.31, .02, "m_black")
    m.box(-.28, 1.18, .13, .22, 1.195, .135, "m_black")
    m.tag = ""
    m.cylinder(.35, .05, .045, 1.06, 1.16, "m_cyan", n=12, cap="m_coffee")
    return m


def parts_rack():
    m = Model("PartsRack")
    w = 1.2
    for x in (-w + .03, w - .03):
        for z in (.06, .58):
            m.box(x - .03, 0, z - .03, x + .03, 2.45, z + .03, "m_blue")
    for y in (.15, .80, 1.45, 2.05):
        m.box(-w + .06, y, .04, w - .06, y + .04, .60, "m_steel")
    for i in range(3):                                                   # wheels standing on the lowest shelf
        wheel(m, (-.80 + i * .56, .19 + .25, .32), .25, .20, hub=("m_purple", "m_cyan", "m_green")[i])
    m.box(.72, .19, .12, 1.08, .52, .52, "m_orange")
    for i, c in enumerate(("m_purple", "m_cyan", "m_white", "m_green", "m_orange")):
        x = -.94 + i * .47
        m.box(x - .19, .84, .12, x + .19, 1.12, .56, c)
        m.box(x - .165, 1.11, .145, x + .165, 1.125, .535, "m_black")
        m.box(x - .08, .92, .56, x + .08, 1.0, .566, "m_white" if c != "m_white" else "m_navy")
    for i in range(4):                                                   # spare camera eyes
        x = -.9 + i * .36
        m.box(x - .12, 1.49, .22, x + .12, 1.71, .46, "m_white")
        pipe(m, (x, 1.60, .46), (x, 1.60, .52), .08, "m_black", n=14)
        pipe(m, (x, 1.60, .52), (x, 1.60, .53), .05, "m_glow_cyan", n=12)
    for i in range(3):                                                   # rolls of cable
        x = .56 + i * .20
        m.tag = "cable" if i == 1 else ""
        pipe(m, (x - .07, 1.63, .34), (x + .07, 1.63, .34), .14, ("m_rubber", "m_orange", "m_purple")[i], n=14, cap_mat="m_lightgrey")
    m.tag = ""
    m.box(-.95, 2.09, .12, -.25, 2.36, .52, "m_steel_dark")
    m.box(-.90, 2.20, .52, -.30, 2.24, .526, "m_glow_amber")
    m.box(.05, 2.09, .12, .95, 2.30, .50, "m_lightgrey")
    m.box(-.80, 2.47, .30, .80, 2.77, .36, "m_black")
    m.picture("m_sign_parts", 1.54, .265, 0, 2.62, .364)
    for x in (-.6, .6):
        m.box(x - .02, 2.09, .31, x + .02, 2.47, .35, "m_steel_dark")
    return m


def wheel_rack():
    m = Model("WheelRack")
    for x in (-1.15, 1.15):
        m.box(x - .04, 0, .04, x + .04, 2.1, .12, "m_steel_dark")
        m.box(x - .04, 0, .12, x + .04, .08, .66, "m_steel_dark")
    for y in (.62, 1.62):
        m.tag = ""
        m.box(-1.11, y - .04, .05, 1.11, y + .04, .11, "m_steel")
        for i in range(3):
            x = -.76 + i * .76
            big = y < 1
            m.tag = ""
            pipe(m, (x, y, .11), (x, y, .60), .03, "m_chrome", n=8)
            m.tag = "wheel" if (i, big) == (1, True) else ""
            wheel(m, (x, y, .34), .36 if big else .28, .26 if big else .20, hub=("m_purple", "m_blue", "m_green", "m_cyan", "m_orange", "m_white")[i + 3 * (not big)], axis=2)
    return m


def welding_cart():
    m = Model("WeldingCart")
    m.box(-.30, .10, -.26, .30, .15, .28, "m_steel_dark")
    for x in (-.33, .33):
        pipe(m, (x - .02, .11, -.18), (x + .02, .11, -.18), .11, "m_rubber", n=14)
    for x in (-.27, .27):
        m.cylinder(x, .22, .035, 0, .10, "m_rubber", n=10)
    for x, c in ((-.14, "m_green"), (.14, "m_orange")):
        m.cylinder(x, -.12, .11, .15, 1.15, c, n=14)
        m.cylinder(x, -.12, .11, 1.15, 1.26, c, n=14, r_top=.04)
        m.cylinder(x, -.12, .035, 1.26, 1.36, "m_gold", n=10)
    m.box(-.24, .15, .02, .24, .60, .27, "m_blue")
    m.box(-.18, .40, .27, .18, .54, .275, "m_black")
    m.box(-.14, .44, .275, .02, .50, .28, "m_glow_amber")
    for x in (-.28, .28):
        pipe(m, (x, .15, -.25), (x, 1.05, -.30), .014, "m_chrome", n=8)
    pipe(m, (-.28, 1.05, -.30), (.28, 1.05, -.30), .014, "m_chrome", n=8)
    ball(m, "m_purple", (.02, .72, .14), (.13, .15, .14), nu=14, nv=10)       # welding mask
    m.box(-.05, .72, .26, .09, .80, .285, "m_visor")
    return m


def floor_jack():
    m = Model("FloorJack")
    m.box(-.17, .07, -.42, .17, .19, .42, "m_red")
    for x in (-.19, .19):
        for z in (-.32, .32):
            pipe(m, (x - .025, .065, z), (x + .025, .065, z), .065, "m_rubber", n=12)
    m.cylinder(0, .28, .10, .19, .27, "m_steel_dark", n=14)
    pipe(m, (0, .16, -.40), (0, .95, -.78), .022, "m_chrome", n=8)
    pipe(m, (0, .83, -.722), (0, .95, -.78), .032, "m_black", n=8)
    return m


# ------------------------------------------------------------------ upgrades

def turntable():
    m = Model("UpgradeTurntable")
    R = 2.1
    m.cylinder(0, 0, R, 0, .012, "m_steel_dark", n=40)
    annulus(m, "m_hazard_purple", R - .16, R - .02, .017)
    annulus(m, "m_glow_cyan", R - .28, R - .20, .017)
    annulus(m, "m_tread", .62, R - .32, .017)
    annulus(m, "m_glow_cyan", .52, .58, .017)
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        annulus(m, "m_glow_purple", 1.10, 1.22, .021, 8, a - .35, a + .35)
    return m


def upgrade_ring():
    """Hangs from the ceiling: a halo with three folded tool arms, high enough for Hotel to stand under."""
    m = Model("UpgradeRing")
    D = 4.0
    m.cylinder(0, 0, .30, -.12, 0, "m_steel_dark", n=18)
    m.tag = "pole"
    m.cylinder(0, 0, .10, -D + .35, -.12, "m_white", n=14)
    m.tag = "ring"
    m.cylinder(0, 0, .17, -2.2, -1.9, "m_purple", n=16)
    m.cylinder(0, 0, .34, -D + .05, -D + .35, "m_purple", n=20)
    m.cylinder(0, 0, .24, -D - .02, -D + .05, "m_glow_cyan", n=20)
    ring(m, 0, -D, 0, 1.55, .16, .14, "m_white", "m_glow_white", seg=36)
    for k, tip in enumerate(("m_glow_amber", "m_glow_green", "m_glow_purple")):
        a = 2 * math.pi * k / 3 + .5
        c, s = math.cos(a), math.sin(a)
        P = lambda r, y: (c * r, y, s * r)
        pipe(m, P(.32, -D + .2), P(1.42, -D + .2), .05, "m_white", n=10)
        pipe(m, P(1.47, -D - .02), P(1.47, -D - .30), .07, "m_purple", n=12)
        ball(m, "m_steel_dark", P(1.47, -D - .36), .095, nu=12, nv=8)
        pipe(m, P(1.47, -D - .36), P(1.05, -D - .85), .045, "m_white", n=10)
        ball(m, "m_steel_dark", P(1.05, -D - .85), .08, nu=12, nv=8)
        pipe(m, P(1.05, -D - .85), P(1.20, -D - 1.20), .04, "m_white", n=10)
        pipe(m, P(1.20, -D - 1.20), P(1.235, -D - 1.29), .055, tip, n=10)
    return m


def upgrade_console():
    m = Model("UpgradeConsole")
    m.box(-.45, 0, -.22, .45, .10, .22, "m_steel_dark")
    m.box(-.34, .10, -.16, .34, .95, .12, "m_white")
    m.box(-.06, .20, .12, .06, .85, .13, "m_glow_cyan")
    P = [(.50, .98, .28), (-.50, .98, .28), (-.50, 1.24, -.18), (.50, 1.24, -.18)]
    lo = [(p[0], p[1] - .08, p[2]) for p in P]
    n = _norm([0, .46, .26])
    m.quad("m_purple", P, n)
    m.quad("m_purple", lo, [-v for v in n])
    m.quad("m_purple", [lo[0], lo[1], P[1], P[0]], (0, 0, 1))
    m.quad("m_purple", [lo[2], lo[3], P[3], P[2]], (0, 0, -1))
    m.quad("m_purple", [lo[0], P[0], P[3], lo[3]], (1, 0, 0))
    m.quad("m_purple", [lo[1], P[1], P[2], lo[2]], (-1, 0, 0))

    def on(u0, v0, u1, v1, mat, h=.006):
        q = lambda u, v: tuple((P[1][i] + (P[0][i] - P[1][i]) * u) + (P[2][i] - P[1][i]) * v + n[i] * h for i in range(3))
        m.quad(mat, [q(u1, v0), q(u0, v0), q(u0, v1), q(u1, v1)], n, [(0, 0), (1, 0), (1, 1), (0, 1)])
    on(.38, .10, .96, .90, "m_black")
    on(.42, .16, .92, .84, "m_scr_upgrade", .010)
    for i, c in enumerate(("m_glow_green", "m_glow_amber", "m_glow_purple", "m_glow_red")):
        on(.06 + (i % 2) * .15, .20 + (i // 2) * .34, .17 + (i % 2) * .15, .44 + (i // 2) * .34, c)
    return m


def holo_pod():
    m = Model("HoloPod")
    m.cylinder(0, 0, .48, 0, .10, "m_steel_dark", n=24)
    m.cylinder(0, 0, .40, .10, .80, "m_white", n=24, r_top=.34)
    m.cylinder(0, 0, .415, .30, .36, "m_glow_cyan", n=24)
    m.cylinder(0, 0, .44, .80, .88, "m_purple", n=24)
    annulus(m, "m_glow_cyan", .20, .34, .885, 24)
    return m


def hologram():
    """A little see-through-blue robot that turns slowly above the pod."""
    m, H = Model("Hologram"), "m_glow_holo"
    m.box(-.17, .0, -.13, .17, .17, .13, H)
    m.box(-.03, .17, -.03, .03, .23, .03, H)
    m.box(-.15, .23, -.11, .15, .43, .11, H)
    m.box(-.12, .27, .11, .12, .39, .115, "m_navy")
    for x in (-.055, .055):
        m.box(x - .022, .305, .115, x + .022, .355, .12, "m_white")
    for x in (-.22, .22):
        m.box(x - .03, .02, -.05, x + .03, .15, .05, H)
    for x in (-.11, .11):
        pipe(m, (x - .03, -.02, .0), (x + .03, -.02, .0), .055, H, n=10)
    m.cylinder(0, 0, .008, .43, .52, H, n=6)
    ball(m, "m_white", (0, .54, 0), .025, nu=8, nv=6)
    ring(m, 0, -.20, 0, .30, .02, .012, H, H, seg=24)
    return m


def module_shape(m, key, x, y, z):
    """The upgrade itself, about 40 cm, standing on y."""
    if key == "battery":
        battery_pack(m, x, y, z, .34, .40, .26, "m_green")
    elif key == "motor":
        pipe(m, (x - .16, y + .17, z), (x + .12, y + .17, z), .15, "m_steel", n=16)
        for q in (-.10, -.02, .06):
            pipe(m, (x + q - .015, y + .17, z), (x + q + .015, y + .17, z), .17, "m_copper", n=16)
        pipe(m, (x + .12, y + .17, z), (x + .22, y + .17, z), .035, "m_chrome", n=10)
        m.box(x - .14, y, z - .11, x + .10, y + .035, z + .11, "m_steel_dark")
    elif key == "eye":
        m.box(x - .05, y, z - .05, x + .05, y + .10, z + .05, "m_steel_dark")
        ball(m, "m_white", (x, y + .25, z), .17)
        pipe(m, (x, y + .25, z + .12), (x, y + .25, z + .185), .10, "m_black", n=16)
        pipe(m, (x, y + .25, z + .185), (x, y + .25, z + .195), .06, "m_glow_cyan", n=14)
    elif key == "grip":
        m.cylinder(x, z, .10, y, y + .10, "m_steel_dark", n=14)
        m.cylinder(x, z, .05, y + .10, y + .20, "m_white", n=12)
        for s in (-1, 1):
            m.box(x + s * .11 - .025, y + .20, z - .04, x + s * .11 + .025, y + .40, z + .04, "m_orange")
            m.box(x + s * .07 - .02, y + .36, z - .035, x + s * .07 + .02, y + .42, z + .035, "m_black")
        m.box(x - .135, y + .18, z - .05, x + .135, y + .235, z + .05, "m_steel")
    elif key == "armor":
        P = [(-.17, .42), (.17, .42), (.17, .18), (0, .02), (-.17, .18)]
        for zz, sg in ((z + .05, 1), (z - .05, -1)):
            for i in range(1, 4):
                m.tri("m_purple", [(x + P[j][0], y + P[j][1], zz) for j in (0, i, i + 1)], (0, 0, sg))
        for i in range(5):
            a, b = P[i], P[(i + 1) % 5]
            m.quad("m_chrome", [(x + a[0], y + a[1], z - .05), (x + b[0], y + b[1], z - .05), (x + b[0], y + b[1], z + .05), (x + a[0], y + a[1], z + .05)],
                   (a[0] + b[0], (a[1] + b[1]) / 2 - .24, 0))
        star(m, "m_gold", (x, y + .27, z + .052), .09, .02)
        m.box(x - .08, y, z - .06, x + .08, y + .03, z + .06, "m_steel_dark")
    elif key == "antenna":
        m.cylinder(x, z, .12, y, y + .06, "m_steel_dark", n=16)
        m.cylinder(x, z, .015, y + .06, y + .40, "m_chrome", n=8)
        ball(m, "m_glow_red", (x, y + .42, z), .03, nu=10, nv=8)
        dome(m, "m_white", x + .08, y + .06, z + .06, .07, .06)
    elif key == "lamp":
        m.box(x - .19, y, z - .06, x + .19, y + .06, z + .06, "m_steel_dark")
        for q in (-.10, .10):
            pipe(m, (x + q, y + .17, z - .08), (x + q, y + .17, z + .06), .085, "m_orange", n=14)
            pipe(m, (x + q, y + .17, z + .06), (x + q, y + .17, z + .07), .07, "m_glow_white", n=14)
    elif key == "chip":
        m.box(x - .05, y, z - .03, x + .05, y + .08, z + .03, "m_steel_dark")
        m.box(x - .17, y + .08, z - .02, x + .17, y + .42, z + .02, "m_green")
        m.box(x - .09, y + .16, z + .02, x + .09, y + .34, z + .045, "m_black")
        m.box(x - .05, y + .20, z + .045, x + .05, y + .30, z + .05, "m_glow_purple")
        for q in range(5):
            m.box(x - .135 + q * .06, y + .10, z + .02, x - .105 + q * .06, y + .13, z + .026, "m_gold")
    elif key == "thruster":
        m.cylinder(x, z, .15, y + .03, y + .20, "m_steel_dark", n=18, r_top=.08)
        m.cylinder(x, z, .13, y, y + .03, "m_glow_cyan", n=18)
        m.cylinder(x, z, .10, y + .20, y + .36, "m_white", n=16)
        m.cylinder(x, z, .10, y + .36, y + .44, "m_purple", n=16, r_top=.03)
    else:
        m.box(x - .17, y, z - .05, x + .17, y + .34, z + .05, "m_steel_dark")
        for i in range(3):
            pipe(m, (x, y + .17, z + .05 + i * .004), (x, y + .17, z + .056 + i * .004), .145 - i * .05, ("m_cyan", "m_navy", "m_glow_cyan")[i], n=16)


def module_wall():
    m = Model("ModuleWall")
    n, pw, W = 5, 1.12, 5.6
    ys = (.62, 1.62)
    m.box(-W / 2, 0, 0, W / 2, .50, .55, "m_steel_dark")
    m.box(-W / 2 + .02, .50, 0, W / 2 - .02, 2.62, .05, "m_navy")
    m.box(-W / 2, .44, .55, W / 2, .50, .565, "m_glow_cyan")
    for i in range(n + 1):
        x = -W / 2 + i * pw
        a, b = max(-W / 2, x - .04), min(W / 2, x + .04)
        m.box(a, .50, .05, b, 2.62, .55, "m_white")
    for y in ys:
        m.box(-W / 2 + .04, y - .12, .05, W / 2 - .04, y, .53, "m_white")
    m.box(-W / 2, 2.62, 0, W / 2, 2.74, .60, "m_purple")
    for k, (key, _) in enumerate(MODULES):
        i, r = k % n, k // n
        x, y = -W / 2 + (n - 1 - i + .5) * pw, ys[1 - r]                    # first one top left as you look at it
        m.cylinder(x, .30, .24, y, y + .05, "m_steel_dark", n=20)
        m.cylinder(x, .30, .19, y + .05, y + .06, "m_glow_cyan", n=20)
        m.tag = "module_" + key
        module_shape(m, key, x, y + .06, .30)
        m.tag = ""
        m.box(x - .47, y + .84 - .06, .07, x + .47, y + .84 - .03, .16, "m_glow_white")
        m.picture("m_sign_mod_" + key, .46, .115, x, y - .06, .535)
    m.box(-1.35, 2.76, .10, 1.35, 3.22, .18, "m_black")
    m.picture("m_sign_upgrade", 2.6, .4225, 0, 2.99, .185)
    return m


# ------------------------------------------------------------------ paint booth and dress-up

BOOTH = dict(w=6.2, d=4.1, h=3.9)


def paint_booth():
    """Back against the wall (z = 0), open to +Z."""
    m = Model("PaintBooth")
    w, d, h = BOOTH["w"] / 2, BOOTH["d"], BOOTH["h"]
    m.box(-w + .10, 0, .10, w - .10, .014, d - .02, "m_grating", tile=.5)
    m.box(-w, 0, 0, w, h, .10, "m_white")
    for s in (-1, 1):
        a, b = sorted((s * w, s * (w - .10)))
        for z0, z1 in ((.10, .22), (d / 2 - .06, d / 2 + .06), (d - .12, d)):
            m.box(a, 0, z0, b, h, z1, "m_pink" if z1 == d else "m_white")
        a2, b2 = a + .03, b - .03
        for z0, z1 in ((.22, d / 2 - .06), (d / 2 + .06, d - .12)):
            m.box(a, 0, z0, b, .80, z1, "m_white")
            m.box(a2, .82, z0 + .01, b2, h - .02, z1 - .01, "m_glass")
        q = s * (w - .30)                                                  # rail with spray nozzles
        m.box(q - .06, .014, 1.90, q + .06, 3.3, 2.02, "m_steel_dark")
        for i in range(6):
            y = .45 + i * .5
            m.box(q - .09, y - .06, 1.88, q + .09, y + .06, 2.06, "m_steel")
            pipe(m, (q - s * .09, y, 1.97), (q - s * .19, y, 1.97), .025, ["m_purple", "m_cyan", "m_green", "m_yellow", "m_orange", "m_pink"][i], n=8)
    m.box(-w, h, 0, w, h + .12, d, "m_white")
    m.box(-w, h + .12, d - .20, w, h + .22, d, "m_pink")
    for x in (-1.8, 0, 1.8):
        m.box(x - .65, h - .03, .70, x + .65, h, 3.4, "m_glow_white")
    for x in (-1.9, 1.9):                                                  # extractor fans
        m.box(x - .75, 1.2, .10, x + .75, 2.7, .16, "m_steel_dark")
        m.tag = "fan_%d" % (x > 0)
        pipe(m, (x, 1.95, .16), (x, 1.95, .19), .62, "m_vent", n=24)
        pipe(m, (x, 1.95, .19), (x, 1.95, .22), .14, "m_pink", n=14)
        m.tag = ""
    rnd = random.Random(5)
    for i in range(22):                                                    # years of happy accidents
        x, y = rnd.uniform(-.95, .95), rnd.uniform(.4, 3.2)
        r = rnd.uniform(.05, .17)
        c = "m_" + PAINTS[i % 7][0] if PAINTS[i % 7][0] != "white" else "m_pink"
        pipe(m, (x, y, .096 - i * .004), (x, y, .108 + (i % 8) * .008), r, c, n=10)
        if r > .09:
            m.box(x - .018, y - r - rnd.uniform(.1, .3), .10, x + .018, y - r * .6, .104 + (i % 8) * .008, c, faces={"-z": None})
    for i in range(9):
        x, z, r = rnd.uniform(-2.2, 2.2), rnd.uniform(.6, 3.6), rnd.uniform(.05, .16)
        m.cylinder(x, z, r, .014, .018 + i * .0035, "m_" + PAINTS[i % 7][0], n=10)
    m.box(-1.75, h + .24, d - .16, 1.75, h + .80, d - .08, "m_black")
    m.picture("m_sign_paint", 3.4, .502, 0, h + .52, d - .076)
    return m


def paint_shelf():
    m = Model("PaintShelf")
    w = .65
    for x in (-w + .02, w - .02):
        m.box(x - .02, 0, .0, x + .02, 2.0, .40, "m_white")
    for y in (.20, .80, 1.40, 1.96):
        m.box(-w + .04, y, .0, w - .04, y + .04, .40, "m_steel")
    k = 0
    for y in (.24, .84, 1.44):
        for x in (-.40, 0, .40):
            if k >= len(PAINTS):
                continue
            nm = PAINTS[k][0]
            m.tag = "can_" + nm
            m.cylinder(x, .20, .14, y, y + .32, "m_chrome", n=16, cap="m_" + nm)
            m.cylinder(x, .20, .147, y + .07, y + .23, "m_" + nm, n=16)
            m.box(x - .02, y + .20, .20 + .146, x + .02, y + .32, .20 + .158, "m_" + nm)       # a drip
            k += 1
    m.tag = ""
    pipe(m, (.40, 1.44, .20), (.40, 1.72, .20), .05, "m_fabric_purple", n=10)                   # roller sleeve
    return m


def hat(m, kind, x, y, z):
    """Hats for robots, about 40 cm wide."""
    cyl = m.cylinder
    if kind == "party":
        cyl(x, z, .17, y, y + .44, "m_pink", n=16, r_top=.0)
        for i in range(3):
            t = .10 + i * .11
            cyl(x, z, .17 * (1 - t / .44) + .005, y + t, y + t + .03, ("m_yellow", "m_cyan", "m_green")[i], n=16, r_top=.17 * (1 - (t + .03) / .44) + .005)
        ball(m, "m_yellow", (x, y + .45, z), .045, nu=10, nv=8)
    elif kind == "crown":
        cyl(x, z, .19, y, y + .12, "m_gold", n=16, cap="m_fabric_purple")
        for i in range(8):
            a = math.pi / 4 * i
            px, pz = x + .172 * math.cos(a), z + .172 * math.sin(a)
            cyl(px, pz, .035, y + .12, y + .25, "m_gold", n=6, r_top=.0)
            ball(m, ("m_red", "m_cyan")[i % 2], (px, y + .26, pz), .022, nu=8, nv=6)
    elif kind == "top":
        cyl(x, z, .25, y, y + .025, "m_black", n=20)
        cyl(x, z, .155, y + .025, y + .36, "m_black", n=18, r_top=.17)
        cyl(x, z, .163, y + .04, y + .10, "m_purple", n=18)
    elif kind == "cat":
        for s in (-1, 1):
            for mat, r, h, dz in (("m_black", .10, .20, 0), ("m_pink", .06, .13, .055)):
                P = [(x + s * .13 - r, y + .10, z + dz), (x + s * .13 + r, y + .10, z + dz), (x + s * .15, y + .10 + h, z + dz)]
                m.tri(mat, P, (0, 0, 1))
                if dz == 0:
                    A = [(p[0], p[1], z + .05) for p in P]
                    m.tri(mat, A, (0, 0, 1))
                    m.tri(mat, [(p[0], p[1], z - .05) for p in P], (0, 0, -1))
                    for i, j, n_ in ((0, 1, (0, -1, 0)), (1, 2, (1, .4, 0)), (2, 0, (-1, .4, 0))):
                        m.quad(mat, [A[i], A[j], (A[j][0], A[j][1], z - .05), (A[i][0], A[i][1], z - .05)], n_)
        prev = None
        for i in range(13):
            a = math.pi * i / 12
            q = (x + .21 * math.cos(a), y + .02 + .13 * math.sin(a), z)
            if prev:
                pipe(m, prev, q, .02, "m_black", n=6)
            prev = q
    elif kind == "hard":
        dome(m, "m_yellow", x, y + .03, z, .19, .19)
        cyl(x, z, .22, y, y + .03, "m_yellow", n=20)
        m.box(x - .025, y + .10, z - .15, x + .025, y + .235, z + .15, "m_orange")
        m.box(x - .05, y + .08, z + .17, x + .05, y + .15, z + .21, "m_glow_white")
    elif kind == "prop":
        dome(m, "m_red", x, y, z, .18, .19)
        ball(m, "m_yellow", (x, y, z), (.184, .194, .184), nu=16, nv=12, keep=lambda a, b, c: b > 0 and int((math.atan2(a, c) + math.pi) / (math.pi / 4)) % 2 == 0)
        cyl(x, z, .012, y + .18, y + .27, "m_chrome", n=6)
        m.box(x - .19, y + .27, z - .03, x + .19, y + .285, z + .03, "m_blue")
        ball(m, "m_green", (x, y + .295, z), .025, nu=8, nv=6)
    else:
        cyl(x, z, .15, y, y + .16, "m_white", n=16)
        for i in range(7):
            a = 2 * math.pi * i / 6
            q = 0 if i == 6 else .10
            ball(m, "m_cream", (x + q * math.cos(a), y + .22 + (.05 if i == 6 else 0) + i * .002, z + q * math.sin(a)), .095, nu=10, nv=8)


def dress_up():
    """Wall shelf with hats and bow ties. Every robot deserves a party hat."""
    m = Model("DressUpWall")
    w = 1.75
    m.box(-w, .75, 0, w, 2.55, .04, "m_fabric_purple", tile=.5)
    for s in (-1, 1):
        a, b = sorted((s * w, s * (w + .05)))
        m.box(a, .70, 0, b, 2.60, .10, "m_white")
    m.box(-w, 2.55, 0, w, 2.60, .10, "m_white")
    m.box(-w, .70, 0, w, .75, .10, "m_white")
    for y in (1.20, 1.85):
        m.box(-w, y - .04, .04, w, y, .52, "m_white")
        m.box(-w, y - .06, .10, w, y - .04, .13, "m_glow_white")
    for i, k in enumerate(("cat", "party", "top", "crown")):
        m.tag = "hat_" + k
        hat(m, k, -1.26 + i * .84, 1.85, .30)
    for i, k in enumerate(("prop", "chef", "hard")):
        m.tag = "hat_" + k
        hat(m, k, -1.05 + i * 1.05, 1.20, .30)
    for i, c in enumerate(("m_red", "m_cyan", "m_green", "m_yellow", "m_pink", "m_purple")):   # bow ties
        x = -1.40 + i * .56
        m.tag = "bow_" + c[2:]
        for s in (-1, 1):
            m.tri(c, [(x, .95, .062), (x + s * .15, 1.03, .062), (x + s * .15, .87, .062)], (0, 0, 1))
        m.box(x - .028, .92, .04, x + .028, .98, .075, "m_white")
    m.tag = ""
    m.box(-.62, 2.66, 0, .62, 2.94, .06, "m_black")
    m.picture("m_sign_dress", 1.2, .236, 0, 2.80, .064)
    return m


def shell_rack():
    """Spare body panels in every colour, standing in slots like records."""
    m = Model("ShellRack")
    w = 1.1
    m.box(-w, 0, .0, w, .14, .66, "m_steel_dark")
    m.box(-w, .14, .0, w, .22, .10, "m_steel_dark")
    m.box(-w, 1.30, .0, w, 1.36, .10, "m_steel_dark")
    for x in (-w + .03, w - .03):
        m.box(x - .03, .22, .02, x + .03, 1.30, .08, "m_steel_dark")
    for i, (nm, _) in enumerate(PAINTS):
        x = -w + .16 + i * .255
        m.tag = "panel_" + nm
        m.box(x - .035, .14, .10, x + .035, 1.18, .62, "m_" + nm)
        m.box(x - .037, .55, .62, x + .037, .75, .635, "m_black")
        m.box(x - .015, .60, .635, x + .015, .70, .642, "m_glow_cyan")
        m.box(x - .045, .90, .12, x + .045, .95, .625, "m_steel")
    return m


# ------------------------------------------------------------------ observation deck, floor paint (baked, file coordinates)

def deck():
    m, D = Model("ObservationDeck"), DECK
    x1, z0, z1, y = D["x1"], D["z0"], D["z1"], D["y"]
    fbox(m, WALL_W, y - .05, z0, x1, y, z1, "m_tread", tile=.5)
    fbox(m, WALL_W, 4.12, z0 + .02, x1 - .02, y - .05, z1 - .02, "m_white")
    fbox(m, x1 - .02, 4.08, z0, x1 + .06, y + .10, z1, "m_purple")
    fbox(m, x1 + .06, 4.12, z0 + .05, x1 + .072, 4.16, z1 - .05, "m_glow_purple")
    fbox(m, WALL_W, 4.10, z1 - .02, x1 - .02, y + .10, z1 + .04, "m_purple")
    fbox(m, D["sx1"] + .06, 4.10, z0 - .04, x1 - .02, y + .10, z0 + .02, "m_purple")
    for z in (19.8, 22.05, 31.95, 34.2):
        fbox(m, 24.30, .08, z - .09, 24.48, 4.12, z + .09, "m_white")
        fbox(m, 24.25, 0, z - .14, 24.53, .08, z + .14, "m_steel_dark")
        fbox(m, 24.285, .30, z - .105, 24.495, 1.1, z + .105, "m_hazard", tile=.5)
    for z in (20.6, 24.0, 27.0, 30.0, 33.2):
        fbox(m, 22.9, 4.095, z - .5, 23.9, 4.12, z + .5, "m_glow_white")

    def rail(ax, az, bx, bz):
        L = math.hypot(bx - ax, bz - az)
        n = max(1, round(L / 1.5))
        for i in range(n + 1):
            t = i / n
            px, pz = ax + (bx - ax) * t, az + (bz - az) * t
            fbox(m, px - .025, y, pz - .025, px + .025, y + 1.05, pz + .025, "m_steel_dark")
            if i < n:
                qx, qz = ax + (bx - ax) * (i + 1) / n, az + (bz - az) * (i + 1) / n
                if abs(bx - ax) > abs(bz - az):
                    fbox(m, px + .06, y + .12, pz - .008, qx - .06, y + .98, pz + .008, "m_glass")
                else:
                    fbox(m, px - .008, y + .12, pz + .06, px + .008, y + .98, qz - .06, "m_glass")
        fbox(m, min(ax, bx) - .035, y + 1.05, min(az, bz) - .035, max(ax, bx) + .035, y + 1.11, max(az, bz) + .035, "m_purple")
    e = .06
    rail(x1 - e, z0 + e, x1 - e, z1 - e)
    rail(WALL_W + .08, z1 - e, x1 - e - .10, z1 - e)
    rail(D["sx1"] + .10, z0 + e, x1 - e - .10, z0 + e)
    # stairs down along the west wall
    n, run, rise = D["steps"], D["run"], y / D["steps"]
    for i in range(n - 1):
        top, za = y - rise * (i + 1), z0 - run * (i + 1)
        fbox(m, D["sx0"] + .05, max(0.0, top - .19), za, D["sx1"] - .05, top - .03, za + run - .012, "m_white")
        fbox(m, D["sx0"] + .05, top - .03, za - .02, D["sx1"] - .05, top, za + run - .02 - .001, "m_tread", tile=.5)
        fbox(m, D["sx0"] + .05, top - .025, za - .032, D["sx1"] - .05, top - .004, za - .02, "m_yellow")
    foot = z0 - run * (n - 1)
    slope = lambda z: y - rise + (z - (z0 - run)) * rise / run
    for xs in (D["sx0"] + .025, D["sx1"] - .025):
        a, b = (-(xs - .024), 0, 0), (-(xs + .024), 0, 0)
        zz = (foot - .02, z0 - .045)
        P = lambda x, z, k: (x, max(0.0, slope(z) + k), z)
        for x, nn in ((-(xs - .024), 1), (-(xs + .024), -1)):
            m.quad("m_purple", [P(x, zz[0], -.26), P(x, zz[1], -.26), P(x, zz[1], .10), P(x, zz[0], .10)], (nn, 0, 0))
        for k, nn in ((.10, 1), (-.26, -1)):
            m.quad("m_purple", [P(a[0], zz[0], k), P(b[0], zz[0], k), P(b[0], zz[1], k), P(a[0], zz[1], k)], (0, nn, -nn * .5))
        m.quad("m_purple", [P(a[0], zz[0], -.26), P(b[0], zz[0], -.26), P(b[0], zz[0], .10), P(a[0], zz[0], .10)], (0, 0, -1))
        m.quad("m_purple", [P(a[0], zz[1], -.26), P(b[0], zz[1], -.26), P(b[0], zz[1], .10), P(a[0], zz[1], .10)], (0, 0, 1))
    x = -(D["sx1"] - .025)
    zs = [foot + .10 + (z0 - .15 - foot - .10) * i / 4 for i in range(5)]
    for z in zs:
        pipe(m, (x, slope(z) + .05, z), (x, slope(z) + .95, z), .02, "m_steel_dark", n=8)
    for h, r in ((.95, .03), (.52, .016)):
        pipe(m, (x, slope(zs[0]) + h, zs[0]), (x, slope(zs[-1]) + h, zs[-1]), r, "m_yellow", n=8)
    # sign over the way out, readable from inside the hangar (that is from +X in the file, so it sits on the fascia)
    xx = x1 + .10
    fbox(m, x1 + .072, 4.42, 25.5, xx, 4.98, 28.5, "m_black")
    P = [(-(xx + .004), 4.45, 25.55), (-(xx + .004), 4.45, 28.45), (-(xx + .004), 4.95, 28.45), (-(xx + .004), 4.95, 25.55)]
    m.quad("m_sign_mainhall", P, (-1, 0, 0), [(1, 0), (0, 0), (0, 1), (1, 1)])
    return m


def deck_desk():
    m = Model("DeckDesk")
    m.box(-.70, .96, -.17, .70, 1.0, .17, "m_wood")
    for x in (-.6, .6):
        m.box(x - .03, 0, -.12, x + .03, .96, .12, "m_steel_dark")
    m.box(-.34, 1.0, -.10, .0, 1.02, .06, "m_black")
    m.box(-.32, 1.02, -.10, -.02, 1.24, -.085, "m_black")
    m.picture("m_scr_desk_c", .28, .1575, -.17, 1.13, -.081)
    m.cylinder(.35, .0, .04, 1.0, 1.09, "m_pink", n=12, cap="m_coffee")
    return m


def floor_paint():
    m = Model("HangarFloorPaint")

    def strip(x0, z0, x1, z1, mat, y=.006):
        m.quad(mat, [(-x0, y, z0), (-x1, y, z0), (-x1, y, z1), (-x0, y, z1)], (0, 1, 0), [(x0, z0), (x1, z0), (x1, z1), (x0, z1)])

    def line(x0, z0, x1, z1, w, mat, dash=0.0, gap=0.0):
        L = abs(x1 - x0) + abs(z1 - z0)
        t = 0.0
        while t < L - .05:
            q = min(L, t + (dash or L))
            if abs(x1 - x0) > abs(z1 - z0):
                strip(x0 + t, z0 - w / 2, x0 + q, z0 + w / 2, mat)
            else:
                strip(x0 - w / 2, z0 + t, x0 + w / 2, z0 + q, mat)
            t = q + (gap or L)
    for z in (22.95, 31.05):                                   # main lane from the hall to the desk
        line(24.75, z, 34.2, z, .14, "m_yellow")
    for x in (FOX_X - 2.0, FOX_X + 2.0):                       # Foxtrot's straight line, bay to repair dock
        line(x, 16.1, x, 22.6, .10, "m_orange", .6, .4)
        line(x, 31.4, x, 34.2, .10, "m_orange", .6, .4)
    line(33.0, 8.0, 33.0, 22.6, .10, "m_purple", .8, .4)       # lane in front of the four bays
    for x in (31.4, 35.4):
        line(x, 31.4, x, 34.0, .10, "m_cyan", .4, .3)
        line(x, 38.6, x, 42.0, .10, "m_pink", .4, .3)
    return m


def emblem():
    m = Model("FloorEmblem")
    r, n, y = 2.0, 40, .016
    c = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    uv = lambda p: (.5 - p[0] / r * .49, .5 - p[1] / r * .49)
    for i in range(n):
        a, b = c[i], c[(i + 1) % n]
        m.tri("m_emblem", [(0, y, 0), (a[0], y, a[1]), (b[0], y, b[1])], (0, 1, 0), [(.5, .5), uv(a), uv(b)])
    return m


# ------------------------------------------------------------------ ceiling, safety, easter egg

def highbay():
    """Origin on the ceiling."""
    m = Model("HighBay")
    for z in (-.8, .8):
        m.cylinder(0, z, .012, -.45, 0, "m_steel_dark", n=6)
    m.box(-.18, -.55, -1.2, .18, -.45, 1.2, "m_white")
    m.box(-.14, -.565, -1.15, .14, -.55, 1.15, "m_glow_white")
    return m


def fan():
    m = Model("CeilingFan")
    m.cylinder(0, 0, .05, -.75, 0, "m_steel_dark", n=10)
    m.cylinder(0, 0, .24, -1.0, -.75, "m_purple", n=18)
    for k in range(6):
        a = math.pi / 3 * k
        c, s = math.cos(a), math.sin(a)
        P = lambda r, w, y: (c * r - s * w, y, s * r + c * w)
        for (y0, y1, n) in ((-.86, -.91, 1), (-.885, -.935, -1)):
            m.quad("m_white" if n > 0 else "m_lightgrey", [P(.22, -.10, y0), P(2.0, -.10, y0), P(2.0, .10, y1), P(.22, .10, y1)], (0, n, 0))
        m.quad("m_glow_purple", [P(2.0, -.10, -.86), P(2.0, .10, -.91), P(2.0, .10, -.935), P(2.0, -.10, -.885)], (c, 0, s))
        for w, y0, y1, n in ((-.10, -.86, -.885, 1), (.10, -.91, -.935, -1)):
            m.quad("m_white", [P(.22, w, y0), P(2.0, w, y0), P(2.0, w, y1), P(.22, w, y1)], (s * n, 0, -c * n))
    return m


def bollard():
    m = Model("Bollard")
    m.cylinder(0, 0, .14, 0, .03, "m_steel_dark", n=14)
    m.cylinder(0, 0, .08, .03, .95, "m_yellow", n=14)
    m.cylinder(0, 0, .084, .45, .60, "m_black", n=14)
    m.cylinder(0, 0, .084, .75, .82, "m_glow_amber", n=14)
    return m


def cone():
    m = Model("TrafficCone")
    m.box(-.17, 0, -.17, .17, .03, .17, "m_black")
    m.cylinder(0, 0, .12, .03, .50, "m_orange", n=12, r_top=.03)
    m.cylinder(0, 0, .092 + .006, .20, .30, "m_white", n=14, r_top=.078)
    return m


def plush():
    """Tinka: lavender bun, goggles, dungarees, and a spanner bigger than she can lift. Our own character."""
    hair = "m_plush_lavender"
    m = plush_base("MiniPlush_Tinka", hair, "m_plush_denim", "m_plush_denim_dark", "m_plush_face")
    ball(m, hair, (0, .305, -.03), (.042, .036, .04), nu=14, nv=10)                     # bun
    ball(m, "m_plush_berry", (0, .279, -.028), (.034, .009, .033), nu=14, nv=6)
    for s in (-1, 1):
        ball(m, hair, (s * .088, .165, .028), (.017, .044, .02), nu=12, nv=8)           # side locks
        ball(m, "m_plush_gold", (s * .031, .262, .066), (.025, .022, .012), nu=14, nv=8)
        ball(m, "m_glow_cyan", (s * .031, .263, .073), (.017, .015, .009), nu=12, nv=8)
        ball(m, "m_plush_gold", (s * .026, .098, .05), (.008, .008, .006), nu=8, nv=6)
    pipe(m, (-.052, .062, .088), (.048, .090, .088), .0085, "m_chrome", n=8)            # spanner, hugged
    for x, y, a in ((-.052, .062, -1), (.048, .090, 1)):
        for q in (-1, 1):
            pipe(m, (x, y, .088), (x + a * .017 - q * .005, y + a * .005 + q * .017, .088), .008, "m_chrome", n=6)
    return m


def build_all():
    out = [deck(), floor_paint(), cable_tray(), emblem(), bay_divider(), charger_delta(), charger_charlie(), charger_echo(), charger_hotel(), charger_foxtrot(),
           power_cabinets(), battery_rack(), crew_screens(), fleet_desk(), office_chair(), repair_dock(), dock_floor(), workbench(), tool_chest(), parts_rack(), wheel_rack(),
           welding_cart(), floor_jack(), turntable(), upgrade_ring(), upgrade_console(), holo_pod(), hologram(), module_wall(), paint_booth(), paint_shelf(), dress_up(),
           shell_rack(), deck_desk(), stool(), sofa("Sofa", 2.2), side_table(), tall_plant(), bins(), extinguisher(), highbay(), fan(), bollard(), cone(), plush(),
           panel_model("Mural_Crew", 9.6, 2.933, "m_mural_crew", depth=.08, frame=.06), panel_model("Mural_Charge", 9.6, 2.933, "m_mural_charge", depth=.08, frame=.06),
           panel_model("Sign_Hangar", 3.0, .6, "m_sign_hangar", depth=.05, frame=.04), panel_model("Sign_Deck", 1.6, .24, "m_sign_deck", depth=.04, frame=.03),
           framed("Poster_Month", "m_poster_month", .96, 1.2)]
    for r in CREW:
        out += [bay_floor(r), bay_sign(r), framed("Poster_" + r.title(), "m_poster_" + r.lower(), .54, .72)]
    return out
