"""Props of the warehouse pack. Every model stands on y = 0, front = +Z, centred, unless noted."""
from core import *  # noqa: F401,F403
from core import _norm

BELT_TOP = 0.78        # matches Alpha's built-in scan bed
BELT_W = 0.90
CONV_W = 1.06          # outside of the side rails


def lname(L):
    return ("%.2f" % L).replace(".", "p")


def _legs(m, z, w=CONV_W, top=0.6):
    for s in (-1, 1):
        x = s * (w / 2 - 0.07)
        m.box(x - 0.035, 0.02, z - 0.035, x + 0.035, top, z + 0.035, "m_steel_dark")
        m.box(x - 0.07, 0, z - 0.07, x + 0.07, 0.02, z + 0.07, "m_galv")
    m.box(-w / 2 + 0.105, 0.24, z - 0.02, w / 2 - 0.105, 0.29, z + 0.02, "m_steel_dark")


def conveyor_frame(L, trim="m_purple", name=None, side=0, gap=None, cap=False):
    """Belt conveyor module, travel direction +Z, length L. gap=(z0, z1): opening in the side=+1/-1 (local x) rail
    where another belt feeds in, with transfer rollers level with both belts. cap: end plate at the start of the line."""
    m = Model(name or "Conveyor_%s_Frame" % lname(L))
    a, b = -L / 2 + 0.002, L / 2 - 0.002
    out = CONV_W / 2 - 0.014
    for s in (-1, 1):
        x0, x1 = sorted((s * BELT_W / 2, s * out))
        segs = [(a, b, 0.86)]
        if gap and s == side:
            g0, g1 = max(a, gap[0]), min(b, gap[1])
            segs = [(a, g0, 0.86), (g0, g1, 0.7), (g1, b, 0.86)]
            for x in (BELT_W / 2 + 0.018, BELT_W / 2 + 0.056):               # rollers carry a box across the seam
                pipe(m, (s * x, BELT_TOP - 0.017, g0 + 0.002), (s * x, BELT_TOP - 0.017, g1 - 0.002), 0.017, "m_chrome", n=8, caps=False)
            for z in gap:                                                    # yellow corner posts at the ends of the opening
                if a + 0.03 < z < b - 0.03:
                    x0_, x1_ = sorted((s * (BELT_W / 2 - 0.004), s * (out + 0.016)))
                    m.box(x0_, 0.64, z - 0.03 if z > sum(gap) / 2 else z - 0.02, x1_, 0.9, z + 0.02 if z > sum(gap) / 2 else z + 0.03, "m_yellow")
        for z0, z1, top in segs:
            if z1 - z0 < 0.005:
                continue
            m.box(x0, 0.6, z0, x1, top, z1, "m_metal")
            if top > 0.8:
                xa, xb = sorted((s * out, s * (out + 0.012)))
                m.box(xa, 0.68, z0, xb, 0.75, z1, trim)
    if cap:
        m.box(-out, 0.6, -L / 2 - 0.03, out, 0.86, -L / 2, "m_metal")
    m.box(-BELT_W / 2, 0.60, a, BELT_W / 2, 0.64, b, "m_steel_dark")
    n = max(2, int(round(L / 1.2)) + 1)
    for i in range(n):
        _legs(m, a + 0.16 + (b - a - 0.32) * i / (n - 1), w=2 * out)
    if L > 1.8:       # gear motor slung underneath
        m.box(-0.2, 0.36, -0.22, 0.2, 0.6, 0.22, "m_blue")
        m.box(0.2, 0.40, -0.12, 0.34, 0.56, 0.12, "m_steel_dark")
    return m


def conveyor_belt(L, name=None):
    """The moving surface on its own, so the texture can scroll: V runs along the travel direction, 1 tile is about 0.9 m."""
    m = Model(name or "Conveyor_%s_Belt" % lname(L))
    a, b, w = -L / 2 + 0.0005, L / 2 - 0.0005, BELT_W / 2 - 0.004
    v = max(1, round(L / 0.9))                # whole arrows only, so the pattern runs on from module to module
    m.quad("m_belt", [(-w, BELT_TOP, a), (w, BELT_TOP, a), (w, BELT_TOP, b), (-w, BELT_TOP, b)], (0, 1, 0), [(0, 0), (1, 0), (1, v), (0, v)])
    for z, n in ((a, -1), (b, 1)):
        m.quad("m_rubber", [(-w, 0.65, z), (w, 0.65, z), (w, BELT_TOP, z), (-w, BELT_TOP, z)], (0, 0, n))
    m.quad("m_rubber", [(-w, 0.65, a), (w, 0.65, a), (w, 0.65, b), (-w, 0.65, b)], (0, -1, 0))
    return m


def loader_body(L=1.53):
    """Telescopic truck loader, parked. Truck side = -Z. The boom is a separate model."""
    m = Model("TruckLoader_Body")
    a, b = -L / 2, L / 2 - 0.002
    m.box(-0.50, 0.05, a, 0.50, 0.52, b, "m_steel_dark")
    m.box(-0.53, 0.52, a, -BELT_W / 2, 0.86, b, "m_metal")
    m.box(BELT_W / 2, 0.52, a, 0.53, 0.86, b, "m_metal")
    m.box(-BELT_W / 2, 0.52, a, BELT_W / 2, 0.64, b, "m_steel_dark")
    for s in (-1, 1):
        x0, x1 = sorted((s * 0.50, s * 0.512))
        m.box(x0, 0.16, a + 0.06, x1, 0.40, b - 0.06, "m_hazard", tile=0.5)
        x0, x1 = sorted((s * 0.53, s * 0.542))
        m.box(x0, 0.70, a, x1, 0.77, b, "m_cyan")
    for z in (a + 0.12, b - 0.12):
        for s in (-1, 1):
            m.box(s * 0.4 - 0.06, 0, z - 0.06, s * 0.4 + 0.06, 0.05, z + 0.06, "m_rubber")
    return m


def loader_boom(L=1.3):
    """Slides along -Z out of the loader and into a truck (nested under the body's belt when parked)."""
    m = Model("TruckLoader_Boom")
    m.box(-0.36, 0.655, -L / 2, 0.36, 0.735, L / 2, "m_yellow")
    m.box(-0.36, 0.655, -L / 2 - 0.05, 0.36, 0.735, -L / 2, "m_red")
    return m


def transfer_deck(name="TransferDeck", trim="m_purple"):
    """Square roller-ball deck where belts meet or turn."""
    m = Model(name)
    h = CONV_W / 2 - 0.002
    m.box(-h, 0.60, -h, h, 0.765, h, "m_metal")
    for i in range(6):
        for j in range(6):
            x, z = -0.42 + i * 0.168, -0.42 + j * 0.168
            m.box(x - 0.03, 0.765, z - 0.03, x + 0.03, BELT_TOP, z + 0.03, "m_chrome", faces={"-y": None})
    for z in (-0.38, 0.38):
        _legs(m, z)
    m.box(-0.22, 0.34, -0.22, 0.22, 0.6, 0.22, trim)
    return m


def deck_guard():
    """Low side guard for the closed sides of a transfer deck (stands on the -Z edge)."""
    m = Model("DeckGuard")
    m.box(-0.52, 0.62, -0.03, 0.52, 0.95, 0.0, "m_yellow")
    return m


def pickup_station(color, name, L=1.2):
    """End of a line: free rollers and a coloured stop where a robot takes the supply. Travel +Z."""
    m = Model(name)
    a, b = -L / 2 + 0.002, L / 2
    for s in (-1, 1):
        x0, x1 = sorted((s * BELT_W / 2, s * CONV_W / 2))
        m.box(x0, 0.6, a, x1, 0.86, b, color)
    n = 9
    for i in range(n):
        z = a + 0.07 + (b - 0.09 - a - 0.07) * i / (n - 1)
        pipe(m, (-BELT_W / 2, BELT_TOP - 0.045, z), (BELT_W / 2, BELT_TOP - 0.045, z), 0.045, "m_chrome", n=8, caps=False)
    m.box(-CONV_W / 2, 0.6, b, CONV_W / 2, 1.0, b + 0.05, color)
    m.box(-0.3, 0.88, b + 0.05, 0.3, 0.96, b + 0.055, "m_white")
    for z in (a + 0.16, b - 0.16):
        _legs(m, z)
    return m


def estop():
    m = Model("EStopPost")
    m.box(-0.11, 0, -0.11, 0.11, 0.03, 0.11, "m_steel_dark")
    m.cylinder(0, 0, 0.03, 0.03, 1.0, "m_yellow", n=8)
    m.box(-0.09, 1.0, -0.06, 0.09, 1.2, 0.06, "m_yellow")
    pipe(m, (0, 1.1, 0.06), (0, 1.1, 0.10), 0.05, "m_red", n=10)
    return m


RACK_W, RACK_D = 2.72, 1.10
RACK_LEVELS = (0.14, 1.62, 3.10)        # shelf tops


def storage_rack(color, name):
    """Open rack bay, 3 levels. Shelf clear height 1.3 m."""
    m = Model(name)
    w, d = RACK_W / 2, RACK_D / 2
    for x in (-w + 0.05, w - 0.05):
        for z in (-d + 0.05, d - 0.05):
            m.box(x - 0.05, 0.02, z - 0.05, x + 0.05, 3.7, z + 0.05, color)
            m.box(x - 0.08 if x > 0 else x - 0.05, 0, z - 0.05, x + 0.05 if x > 0 else x + 0.08, 0.02, z + 0.05, "m_galv")
        for y0, y1 in ((0.3, 1.4), (1.8, 2.9)):
            strut(m, (x, y0, -d + 0.1), (x, y1, d - 0.1), 0.03, color)
    for y in RACK_LEVELS:
        for z in (-d + 0.03, d - 0.03):
            m.box(-w + 0.1, y - 0.12, z - 0.03, w - 0.1, y, z + 0.03, "m_orange" if color != "m_blue" else "m_cyan")
        m.box(-w + 0.1, y - 0.05, -d + 0.06, w - 0.1, y - 0.01, d - 0.06, "m_mesh", tile=0.5)
    return m


def fragile_cabinet():
    """Foam-lined cabinet with glass doors for fragile kit."""
    m = Model("FragileCabinet")
    w, d, h = 1.36, 0.28, 2.2
    m.box(-w, 0.08, -d, w, h, -d + 0.03, "m_white")
    for x0, x1 in ((-w, -w + 0.04), (w - 0.04, w), (-0.02, 0.02)):
        m.box(x0, 0.08, -d + 0.03, x1, h, d, "m_white")
    m.box(-w, 0, -d + 0.02, w, 0.08, d - 0.04, "m_steel_dark")
    m.box(-w, h, -d, w, h + 0.05, d + 0.02, "m_red")
    for x0, x1 in ((-w + 0.04, -0.02), (0.02, w - 0.04)):
        for y in (0.1, 0.62, 1.14, 1.66):
            m.box(x0, y, -d + 0.03, x1, y + 0.05, d - 0.04, "m_foam")
        m.box(x0, 0.1, d - 0.015, x1, h - 0.02, d - 0.005, "m_glass")
    for x in (-0.09, 0.09):
        m.box(x - 0.015, 0.95, d, x + 0.015, 1.3, d + 0.03, "m_chrome")
    m.picture("m_sign_fragile", 1.2, 0.3, 0, h + 0.24, 0.022)
    m.box(-0.62, h + 0.05, -0.01, 0.62, h + 0.42, 0.018, "m_red")
    return m


def freezer():
    m = Model("FreezerCabinet")
    w, d, h = 0.7, 0.4, 2.1
    m.box(-w, 0.1, -d, w, h, d - 0.06, "m_white")
    m.box(-w + 0.05, 0, -d + 0.05, w - 0.05, 0.1, d - 0.12, "m_steel_dark")
    for x0, x1 in ((-w + 0.02, -0.01), (0.01, w - 0.02)):
        m.box(x0, 0.14, d - 0.06, x1, h - 0.24, d, "m_coldpanel")
        m.box(x0 + 0.08, 0.7, d + 0.006, x1 - 0.08, h - 0.36, d + 0.012, "m_glass")
    m.box(-w + 0.02, h - 0.2, d - 0.06, w - 0.02, h - 0.03, d - 0.02, "m_paint_cold")
    m.box(0.3, h - 0.16, d - 0.02, 0.56, h - 0.07, d - 0.015, "m_glow_cyan")
    for x in (-0.06, 0.06):
        m.box(x - 0.012, 0.8, d, x + 0.012, 1.3, d + 0.035, "m_chrome")
    return m


def strip_curtain(w, h, name):
    """Clear plastic strips hanging from y = 0 down. No collider."""
    m = Model(name)
    n = max(3, int(round(w / 0.24)))
    s = w / n
    for i in range(n):
        x = -w / 2 + s * (i + 0.5)
        z = 0.012 if i % 2 else -0.012
        m.box(x - s * 0.47, -h, z - 0.003, x + s * 0.47, 0, z + 0.003, "m_curtain_glass")
    m.box(-w / 2, -0.06, -0.03, w / 2, 0.0, 0.03, "m_galv")
    return m


def bin_box(tex, name):
    m = Model(name)
    w, d, h, t = 0.3, 0.38, 0.32, 0.02
    m.box(-w, 0, -d, w, 0.02, d, "m_" + tex, tile=0.5)
    m.box(-w, 0.02, -d, -w + t, h, d, "m_" + tex, tile=0.76)
    m.box(w - t, 0.02, -d, w, h, d, "m_" + tex, tile=0.76)
    m.box(-w + t, 0.02, -d, w - t, h, -d + t, "m_" + tex, tile=0.6)
    m.box(-w + t, 0.02, d - t, w - t, h * 0.62, d, "m_" + tex, tile=0.6)
    return m


def pack_bench():
    """Packing bench. Worker side = +Z."""
    m = Model("PackingBench")
    m.box(-0.95, 0.86, -0.36, 0.95, 0.92, 0.36, "m_wood")
    m.box(-0.95, 0.80, -0.36, 0.95, 0.86, 0.36, "m_purple")
    for x in (-0.88, 0.88):
        for z in (-0.3, 0.3):
            m.box(x - 0.035, 0, z - 0.035, x + 0.035, 0.8, z + 0.035, "m_steel_dark")
        m.box(x - 0.02, 0.2, -0.265, x + 0.02, 0.25, 0.265, "m_steel_dark")
    m.box(-0.84, 0.25, -0.26, 0.84, 0.28, 0.26, "m_mesh", tile=0.5)
    # tape gun and label roll
    m.box(0.62, 0.92, -0.2, 0.78, 1.0, -0.06, "m_green")
    pipe(m, (0.64, 1.0, 0.12), (0.76, 1.0, 0.12), 0.07, "m_white", n=10)
    m.box(0.6, 0.92, 0.04, 0.8, 0.935, 0.2, "m_steel_dark")
    return m


def ctb_kiosk():
    """Touch screen where the player will choose the CTB size and colour."""
    m = Model("CTBKiosk")
    m.box(-0.28, 0, -0.2, 0.28, 0.05, 0.2, "m_steel_dark")
    m.box(-0.07, 0.05, -0.07, 0.07, 1.05, 0.05, "m_purple")
    m.box(-0.5, 1.05, -0.05, 0.5, 1.66, 0.03, "m_steel_dark")
    m.picture("m_scr_ctb", 0.92, 0.52, 0, 1.355, 0.034)
    return m


def golf_rail_mount():
    """Bracketed beam on the wall that Golf's ceiling rail bolts under. Origin: wall face, floor level. Beam underside 4.35."""
    m = Model("GolfRailMount")
    for x in (-2.0, 0.0, 2.0):
        m.box(x - 0.12, 4.0, 0, x + 0.12, 5.2, 0.05, "m_steel_dark")
        m.box(x - 0.06, 4.55, 0.05, x + 0.06, 4.75, 1.62, "m_purple")
        strut(m, (x, 4.08, 0.05), (x, 4.6, 0.95), 0.07, "m_purple")
    m.box(-2.35, 4.35, 1.3, 2.35, 4.55, 1.62, "m_yellow")
    m.box(-2.4, 4.33, 1.28, -2.35, 4.58, 1.64, "m_red")
    m.box(2.35, 4.33, 1.28, 2.4, 4.58, 1.64, "m_red")
    return m


def lift_table():
    m = Model("BigCTB_LiftTable")
    m.box(-1.05, 0, -0.85, 1.05, 0.08, 0.85, "m_steel_dark")
    for x in (-0.8, 0.8):
        strut(m, (x, 0.1, -0.7), (x, 0.36, 0.7), 0.05, "m_galv")
        strut(m, (x * 0.93, 0.36, -0.7), (x * 0.93, 0.1, 0.7), 0.05, "m_galv")
    m.box(-1.05, 0.40, -0.85, 1.05, 0.5, 0.85, "m_deck", tile=0.5)
    for a in ((-1.05, 0.41, 0.85, 1.05, 0.49, 0.856), (-1.05, 0.41, -0.856, 1.05, 0.49, -0.85)):
        m.box(*a, "m_hazard_green", tile=0.5)
    return m


def staging_pad():
    """Low steel cradle Foxtrot can get its forks under."""
    m = Model("LoadingCradle")
    for x in (-0.62, 0.0, 0.62):
        m.box(x - 0.08, 0, -0.75, x + 0.08, 0.14, 0.75, "m_steel_dark")
    m.box(-0.75, 0.14, -0.75, 0.75, 0.18, 0.75, "m_mesh", tile=0.5)
    for x in (-0.72, 0.72):
        for z in (-0.72, 0.72):
            m.box(x - 0.03, 0.18, z - 0.03, x + 0.03, 0.34, z + 0.03, "m_green")
    return m


def rescue_pad():
    """A broken robot stands on this one, high enough for forks or for Echo's lift to get under."""
    m = Model("RescuePad")
    for x in (-1.12, 1.12):
        m.box(x - 0.07, 0, -1.15, x + 0.07, 0.04, 1.15, "m_steel_dark")
        for z in (-1.05, 1.05):
            m.box(x - 0.05, 0.04, z - 0.05, x + 0.05, 0.30, z + 0.05, "m_steel_dark")
    m.box(-1.2, 0.30, -1.15, 1.2, 0.36, 1.15, "m_deck", tile=0.5)
    for a in ((-1.2, 0.30, 1.15, 1.2, 0.36, 1.156), (-1.2, 0.30, -1.156, 1.2, 0.36, -1.15)):
        m.box(*a, "m_hazard_green", tile=0.5)
    return m


def seal_cabinet():
    m = Model("SealCabinet")
    m.box(-0.7, 0, 0, 0.7, 1.9, 0.45, "m_navy")
    for x0, x1 in ((-0.67, -0.01), (0.01, 0.67)):
        m.box(x0, 0.06, 0.45, x1, 1.84, 0.47, "m_purple")
    for x in (-0.07, 0.07):
        m.box(x - 0.012, 0.85, 0.47, x + 0.012, 1.1, 0.5, "m_chrome")
    m.box(-0.5, 1.45, 0.47, 0.5, 1.72, 0.476, "m_steel_dark")
    m.picture("m_sign_seal", 0.96, 0.24, 0, 1.585, 0.48)
    return m


def inspection_table():
    m = Model("InspectionTable")
    m.box(-0.9, 0.86, -0.4, 0.9, 0.92, 0.4, "m_chrome")
    for x in (-0.82, 0.82):
        for z in (-0.33, 0.33):
            m.box(x - 0.03, 0, z - 0.03, x + 0.03, 0.86, z + 0.03, "m_steel_dark")
    m.box(-0.79, 0.25, -0.3, 0.79, 0.28, 0.3, "m_mesh", tile=0.5)
    m.box(-0.84, 0.92, -0.36, -0.78, 1.7, -0.3, "m_steel_dark")
    m.box(-0.84, 1.64, -0.3, -0.78, 1.7, 0.2, "m_steel_dark")
    m.box(-0.95, 1.58, 0.0, -0.4, 1.64, 0.2, "m_glow_white")
    m.box(0.35, 0.92, -0.3, 0.8, 1.32, -0.24, "m_steel_dark")
    m.picture("m_scr_inspect", 0.41, 0.34, 0.575, 1.12, -0.236)
    return m


def reject_shelf():
    m = Model("ProblemItemsShelf")
    for x in (-0.9, 0.9):
        for z in (-0.25, 0.25):
            m.box(x - 0.03, 0, z - 0.03, x + 0.03, 1.8, z + 0.03, "m_orange")
    for y in (0.25, 0.85, 1.45):
        m.box(-0.87, y, -0.28, 0.87, y + 0.04, 0.28, "m_mesh", tile=0.5)
    m.box(-0.75, 1.8, -0.01, 0.75, 2.12, 0.02, "m_steel_dark")
    m.box(-0.87, 1.76, -0.02, 0.87, 1.8, 0.02, "m_orange")
    m.picture("m_sign_reject", 1.4, 0.28, 0, 1.96, 0.024)
    return m


def order_desk():
    """Receiving desk with a live order screen. Worker side = +Z."""
    m = Model("ReceivingDesk")
    m.box(-0.8, 0.72, -0.35, 0.8, 0.76, 0.35, "m_white")
    for x0, x1 in ((-0.78, -0.4), (0.4, 0.78)):
        m.box(x0, 0, -0.3, x1, 0.72, 0.3, "m_navy")
        for y in (0.1, 0.32, 0.54):
            m.box(x0 + 0.03, y, 0.3, x1 - 0.03, y + 0.17, 0.315, "m_cyan")
    m.box(-0.06, 0.76, -0.2, 0.06, 0.95, -0.14, "m_steel_dark")
    m.box(-0.2, 0.76, -0.27, 0.2, 0.775, -0.07, "m_steel_dark")
    m.box(-0.42, 0.95, -0.2, 0.42, 1.45, -0.15, "m_steel_dark")
    m.picture("m_scr_order", 0.78, 0.44, 0, 1.2, -0.146)
    m.box(-0.22, 0.76, 0.05, 0.22, 0.78, 0.2, "m_black")
    return m


CTB_SHELF_LEVELS = (0.12, 0.98, 1.66, 2.34)


def ctb_shelf():
    """Shelf for the CTB models. Back = -Z."""
    m = Model("CTBShelf")
    w, d = 1.45, 0.36
    for x in (-w + 0.03, 0, w - 0.03):
        for z in (-d + 0.03, d - 0.03):
            m.box(x - 0.03, 0, z - 0.03, x + 0.03, 3.0, z + 0.03, "m_purple")
    for y in CTB_SHELF_LEVELS:
        m.box(-w + 0.06, y - 0.04, -d + 0.06, -0.03, y, d - 0.06, "m_mesh", tile=0.5)
        m.box(0.03, y - 0.04, -d + 0.06, w - 0.06, y, d - 0.06, "m_mesh", tile=0.5)
        m.box(-w + 0.06, y - 0.09, d - 0.05, -0.03, y - 0.0, d - 0.01, "m_navy")
        m.box(0.03, y - 0.09, d - 0.05, w - 0.06, y - 0.0, d - 0.01, "m_navy")
    return m


def status_board():
    """Big live board: four columns, one per step. Origin: bottom centre of the back."""
    return panel_model("WarehouseStatusBoard", 6.4, 2.4, "m_scr_board", depth=0.12, frame=0.1)


def wall_screen(name, mat, w=1.6, h=0.9):
    return panel_model(name, w, h, mat, depth=0.06)


def hanging_sign(name, mat, w, h):
    """Two-sided sign, origin at the bottom centre."""
    m = Model(name)
    m.box(-w / 2 - 0.05, -0.05, -0.05, w / 2 + 0.05, h + 0.05, 0.05, "m_steel_dark")
    m.picture(mat, w, h, 0, h / 2, 0.054)
    pts = [(-w / 2, 0, -0.054), (w / 2, 0, -0.054), (w / 2, h, -0.054), (-w / 2, h, -0.054)]
    m.quad(mat, pts, (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])
    return m


def sign_rods(name, w, L):
    m = Model(name)
    for x in (-w / 2 + 0.2, w / 2 - 0.2):
        m.box(x - 0.02, 0, -0.02, x + 0.02, L, 0.02, "m_steel_dark")
    return m


def first_aid():
    m = Model("FirstAidBox")
    m.box(-0.25, 1.2, 0, 0.25, 1.6, 0.16, "m_white")
    m.box(-0.04, 1.28, 0.16, 0.04, 1.52, 0.166, "m_green")
    m.box(-0.12, 1.36, 0.16, -0.04, 1.44, 0.166, "m_green")
    m.box(0.04, 1.36, 0.16, 0.12, 1.44, 0.166, "m_green")
    return m


def waste_bins():
    m = Model("WasteBins")
    for x, c in ((-0.36, "m_blue"), (0.36, "m_green")):
        m.box(x - 0.28, 0.04, -0.28, x + 0.28, 0.9, 0.28, "m_steel_dark")
        m.box(x - 0.3, 0.9, -0.3, x + 0.3, 1.0, 0.3, c)
        m.box(x - 0.16, 1.0, -0.1, x + 0.16, 1.006, 0.1, "m_black")
    return m


def guard_rail(L=1.3):
    m = Model("GuardRail")
    for x in (-L / 2 + 0.08, L / 2 - 0.08):
        m.box(x - 0.06, 0.02, -0.06, x + 0.06, 0.62, 0.06, "m_yellow")
        m.box(x - 0.1, 0, -0.1, x + 0.1, 0.02, 0.1, "m_steel_dark")
    m.box(-L / 2, 0.36, 0.06, L / 2, 0.56, 0.1, "m_yellow")
    m.box(-L / 2, 0.42, 0.1, L / 2, 0.5, 0.106, "m_black")
    return m


# ------------------------------------------------------------------ supplies (what the player orders)

def _sup(name, mat, w, h, d, top="m_white"):
    m = Model(name)
    m.box(-w / 2, 0, -d / 2, w / 2, h, d / 2, mat, stretch=False, faces={"+z": None, "-z": None, "+x": None, "-x": None, "+y": None, "-y": None})
    for z, n in ((d / 2, 1), (-d / 2, -1)):
        if n > 0:
            m.picture(mat, w, h, 0, h / 2, z)
        else:
            m.quad(mat, [(-w / 2, 0, z), (w / 2, 0, z), (w / 2, h, z), (-w / 2, h, z)], (0, 0, -1), [(0, 0), (1, 0), (1, 1), (0, 1)])
    m.quad(mat, [(w / 2, 0, -d / 2), (w / 2, 0, d / 2), (w / 2, h, d / 2), (w / 2, h, -d / 2)], (1, 0, 0), [(0, 0), (1, 0), (1, 1), (0, 1)])
    m.quad(mat, [(-w / 2, 0, d / 2), (-w / 2, 0, -d / 2), (-w / 2, h, -d / 2), (-w / 2, h, d / 2)], (-1, 0, 0), [(0, 0), (1, 0), (1, 1), (0, 1)])
    m.picture_up(mat, w, d, 0, h, 0)
    m.quad(mat, [(-w / 2, 0, -d / 2), (w / 2, 0, -d / 2), (w / 2, 0, d / 2), (-w / 2, 0, d / 2)], (0, -1, 0), [(0, 0), (1, 0), (1, 0.1), (0, 0.1)])
    return m


def supplies():
    water = _sup("Supply_Water", "m_sup_water", 0.34, 0.30, 0.22)
    water.cylinder(0, 0, 0.045, 0.30, 0.35, "m_white", n=10)
    food = _sup("Supply_Food", "m_sup_food", 0.40, 0.18, 0.30)
    med = _sup("Supply_Medical", "m_sup_medical", 0.36, 0.26, 0.24)
    med.box(-0.08, 0.26, -0.015, 0.08, 0.30, 0.015, "m_green")
    bat = _sup("Supply_Battery", "m_sup_battery", 0.32, 0.24, 0.20)
    for x in (-0.09, 0.09):
        bat.box(x - 0.025, 0.24, -0.025, x + 0.025, 0.27, 0.025, "m_red" if x > 0 else "m_chrome")
    sam = Model("Supply_Samples")
    sam.cylinder(0, 0, 0.15, 0, 0.34, "m_sup_samples", n=12, cap="m_white")
    sam.cylinder(0, 0, 0.09, 0.34, 0.42, "m_chrome", n=12)
    tools = _sup("Supply_Tools", "m_sup_tools", 0.50, 0.20, 0.30)
    tools.box(-0.12, 0.20, -0.02, 0.12, 0.25, 0.02, "m_black")
    cloth = _sup("Supply_Clothing", "m_sup_clothing", 0.44, 0.24, 0.32)
    oxy = Model("Supply_Oxygen")
    oxy.cylinder(0, 0, 0.13, 0, 0.62, "m_sup_oxygen", n=14, cap="m_purple")
    oxy.cylinder(0, 0, 0.13, 0.62, 0.70, "m_purple", n=14, r_top=0.05)
    oxy.cylinder(0, 0, 0.04, 0.70, 0.78, "m_chrome", n=8)
    fil = _sup("Supply_Filter", "m_sup_filter", 0.24, 0.32, 0.24)
    return [water, food, med, bat, sam, tools, cloth, oxy, fil]


def ball(m, mat, c, r, nu=16, nv=10, keep=None, uv=None):
    """Ellipsoid with centre c and radii r. keep(x, y, z) on the unit sphere picks which facets stay."""
    def p(i, j):
        th, ph = 2 * math.pi * i / nu, math.pi * (j / nv - 0.5)
        return math.cos(ph) * math.sin(th), math.sin(ph), math.cos(ph) * math.cos(th)
    for i in range(nu):
        for j in range(nv):
            q = [p(i, j), p(i + 1, j), p(i + 1, j + 1), p(i, j + 1)]
            mid = [sum(k[a] for k in q) / 4 for a in range(3)]
            if keep and not keep(*mid):
                continue
            pts = [smooth_point([c[a] + r[a] * k[a] for a in range(3)], tuple(_norm([k[a] / r[a] for a in range(3)]))) for k in q]
            nrm = tuple(_norm([mid[a] / r[a] for a in range(3)]))
            tx = [uv(*k) for k in q] if uv else None
            if j == 0:
                m.tri(mat, [pts[0], pts[2], pts[3]], nrm, tx and [tx[0], tx[2], tx[3]])
            elif j == nv - 1:
                m.tri(mat, pts[:3], nrm, tx and tx[:3])
            else:
                m.quad(mat, pts, nrm, tx)


def plush_girl(name, hair, coat, coat_dark, face, style):
    """Easter egg: a palm-sized plush person sitting down, legs forward. Front = +Z. Both are our own characters."""
    m = Model(name)
    SK, HY = "m_plush_skin", 0.196
    ball(m, coat, (0, 0.072, 0), (0.066, 0.068, 0.056))                                   # puffy coat
    ball(m, "m_plush_cream", (0, 0.122, 0.004), (0.05, 0.017, 0.046), nv=6)               # fluffy collar
    for s in (-1, 1):
        ball(m, coat_dark, (s * 0.034, 0.024, 0.062), (0.024, 0.022, 0.044), nu=12, nv=8)       # legs
        ball(m, "m_plush_cream", (s * 0.036, 0.03, 0.108), (0.026, 0.029, 0.021), nu=12, nv=8)  # boots
        ball(m, coat, (s * 0.056, 0.082, 0.034), (0.02, 0.021, 0.04), nu=12, nv=8)              # arms round to the front
        ball(m, SK, (s * 0.034, 0.078, 0.07), (0.014, 0.014, 0.014), nu=10, nv=6)               # hands
    R = (0.09, 0.08, 0.078)
    face_on = lambda x, y, z: z > 0.45 and abs(x) < 0.8 and -0.75 < y < 0.45
    ball(m, SK, (0, HY, 0), R, nu=24, nv=14, keep=lambda *d: not face_on(*d))
    # the picture is wrapped on the front of the head. A viewer in front sees +X on their left, so u runs from +X to -X
    ball(m, face, (0, HY, 0), R, nu=24, nv=14, keep=face_on, uv=lambda x, y, z: (0.5 - x / 1.8, (y + 0.85) / 1.5))
    # hair: a closed shape set a little back, so it frames the face and covers the whole back of the head
    ball(m, hair, (0, HY + 0.008, -0.022), (0.1007, 0.0893, 0.0834), nu=24, nv=14)
    for x, w, y in ((-0.052, 0.024, 0.236), (-0.018, 0.024, 0.242), (0.018, 0.025, 0.24), (0.052, 0.024, 0.234)):   # soft fringe
        dy = 0 if style == "buns" else -0.013                                              # below the brim of the hat
        ball(m, hair, (x, y + dy, 0.066 - abs(x) * 0.32 + dy * -0.3), (w, 0.022, 0.016), nu=12, nv=8)
    if style == "buns":                      # Luma: two puffy buns, a star clip, hugging a star cushion
        # crown of the head, between the fringe and the back
        ball(m, hair, (0, 0.2333, 0.0071), (0.0891, 0.0553, 0.0697), nu=22, nv=12, keep=lambda x, y, z: y > 0.05)
        for s in (-1, 1):
            ball(m, hair, (s * 0.066, 0.282, -0.008), (0.034, 0.033, 0.033), nu=14, nv=8)
            ball(m, "m_plush_cream", (s * 0.056, 0.258, -0.007), (0.022, 0.01, 0.022), nu=12, nv=6)
            ball(m, hair, (s * 0.0835, 0.172, 0.027), (0.0193, 0.0412, 0.0257), nu=12, nv=8)      # side locks
        star(m, "m_plush_gold", (-0.058, 0.226, 0.071), 0.017, 0.008)
        star(m, "m_plush_gold", (0, 0.082, 0.088), 0.046, 0.02)
    else:                                    # Pippa: bobble hat, two short plaits, a mug of cocoa
        ball(m, "m_plush_berry", (0, 0.224, -0.014), (0.1035, 0.0846, 0.0967), nu=24, nv=14, keep=lambda x, y, z: y > 0.3)
        ball(m, "m_plush_cream", (0, 0.2435, -0.012), (0.1087, 0.0217, 0.1031), nu=24, nv=10)
        ball(m, "m_plush_cream", (0, 0.318, -0.014), (0.0263, 0.0251, 0.0263), nu=12, nv=8)
        for s in (-1, 1):
            for k, (dy, r) in enumerate(((0.17, 0.021), (0.142, 0.019), (0.117, 0.016))):
                ball(m, hair, (s * (0.088 + 0.003 * k), dy, 0.018 + 0.004 * k), (r, r, r), nu=12, nv=8)
            ball(m, "m_plush_berry", (s * 0.095, 0.101, 0.031), (0.012, 0.007, 0.012), nu=10, nv=6)
        m.cylinder(0, 0.08, 0.019, 0.058, 0.096, "m_plush_cream", n=12, cap="m_plush_cocoa")
    return m


def star(m, mat, c, r, d):
    """Puffy five-pointed star facing +Z."""
    ring = [(c[0] + math.sin(math.pi * i / 5) * (r if i % 2 == 0 else r * 0.52), c[1] + math.cos(math.pi * i / 5) * (r if i % 2 == 0 else r * 0.52), c[2])
            for i in range(10)]
    for z in (d, -d):
        for i in range(10):
            a, b = ring[i], ring[(i + 1) % 10]
            mx, my = (a[0] + b[0]) / 2 - c[0], (a[1] + b[1]) / 2 - c[1]
            m.tri(mat, [a, b, (c[0], c[1], c[2] + z)], tuple(_norm([mx, my, z * 1.5])))


LEN_A, LEN_B = 2.4375, 1.31
MERGE_GAPS = {1: (-LEN_A / 2, -LEN_A / 2 + 1.06), 3: (LEN_A / 2 - 0.81, LEN_A / 2), 4: (-LEN_A / 2, -LEN_A / 2 + 0.25)}


def build_props():
    from shell import COLD_DOOR, under
    ROD = under(2.24) - 7.35 - 0.006
    out = []
    for L in (LEN_A, LEN_B):
        out += [conveyor_frame(L), conveyor_belt(L)]
    # collector modules with an open rail where a truck lane feeds in (West flows +X, East flows -X; the docks are on its right / left)
    for tag, s in (("West", -1), ("East", 1)):
        for k, g in MERGE_GAPS.items():
            out.append(conveyor_frame(LEN_A, name="Conveyor_Merge%s_%d" % (tag, k), side=s, gap=g, cap=k == 1))
    out += [loader_body(), loader_boom(), conveyor_belt(1.53, "TruckLoader_Belt"), transfer_deck(), deck_guard(),
            pickup_station("m_red", "PickupStation_Red"), pickup_station("m_blue", "PickupStation_Cold"), pickup_station("m_green", "PickupStation_Packed"),
            estop(), storage_rack("m_red", "StorageRack_Red"), storage_rack("m_blue", "StorageRack_Cold"),
            fragile_cabinet(), freezer(),
            strip_curtain(COLD_DOOR[1] - COLD_DOOR[0] - 0.08, 3.7, "StripCurtain_Door"),
            bin_box("bin_red", "Bin_Red"), bin_box("bin_blue", "Bin_Blue"),
            pack_bench(), ctb_kiosk(), golf_rail_mount(), lift_table(), staging_pad(), rescue_pad(), seal_cabinet(), inspection_table(), reject_shelf(), order_desk(),
            ctb_shelf(), status_board(), wall_screen("ColdRoomDisplay", "m_scr_temp", 1.2, 0.68),
            first_aid(), waste_bins(), guard_rail(), beacon(), extinguisher(), bollard(), high_bay(),
            panel_model("Sign_Order", 4.8, 1.3, "m_sign_order"), hanging_sign("Sign_Inspect", "m_sign_inspect", 4.8, 1.3), sign_rods("Sign_Inspect_Rods", 4.8, ROD),
            hanging_sign("Sign_Store", "m_sign_store", 4.0, 1.08), panel_model("Sign_ColdStore", 3.4, 0.92, "m_sign_coldstore"),
            panel_model("Sign_Pack", 4.4, 1.19, "m_sign_pack"), panel_model("Sign_ReadyToLoad", 4.4, 1.19, "m_sign_out"),
            panel_model("Sign_CTBSupply", 3.2, 0.87, "m_sign_ctb", depth=0.34), panel_model("Sign_MainFacility", 3.6, 0.82, "m_sign_hall"),
            panel_model("Mural_Moon", 6.2, 1.55, "m_mural_moon"), panel_model("Sign_Exit", 0.9, 0.34, "m_sign_exit"),
            panel_model("Sign_BigCTB", 1.2, 0.3, "m_sign_bulk", depth=0.03, frame=0.02), plush_girl("MiniPlush_Luma", "m_plush_peach", "m_plush_lilac", "m_plush_lilac_dark", "m_plush_face_a", "buns"),
            plush_girl("MiniPlush_Pippa", "m_plush_caramel", "m_plush_honey", "m_plush_honey_dark", "m_plush_face_b", "hat")]
    out += [panel_model("DockNumber_%d" % n, 1.4, 0.7, "m_dock%d" % n) for n in range(1, 5)]
    for n, mat, w, d in (("order", "order", 4.4, 1.1), ("inspect", "inspect", 4.4, 1.1), ("red", "store_red", 2.8, 0.7), ("cold", "store_cold", 2.8, 0.7),
                         ("pack", "pack", 3.2, 0.8), ("load", "load", 3.2, 0.8), ("robots", "robots", 2.8, 0.7), ("bob", "bob", 2.8, 0.7), ("arrow", "arrow", 1.2, 1.2)):
        m = Model("FloorText_" + n)
        m.picture_up("m_ftext_" + mat, w, d, 0, 0.008, 0)
        out.append(m)
    return out + supplies()
