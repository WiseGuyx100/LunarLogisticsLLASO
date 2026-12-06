import numpy as np, json
from geo import *
import geo

ROOF = 10.5
D = json.load(open('/home/claude/work/tex/decal_uv.json'))
TILES = {'PP_Armor': 1.0, 'PP_Plate': 1.0, 'PP_Purple': 1.0, 'PP_Blue': 1.0, 'PP_Metal': 1.0,
         'PP_Rail': 1.0, 'PP_Rubber': 0.5, 'PP_Glow': 1.0, 'PP_Lens': 1.0, 'PP_Decal': 1.0}
pi = np.pi
V = np.array


def glow(sc, p0, p1, w, h, up=(0, 1, 0)):
    p0 = V(p0, float); p1 = V(p1, float); L = np.linalg.norm(p1 - p0)
    M = frame((p0 + p1) / 2, p1 - p0, up)
    m = box(L, w, h, c=min(0.008, w * 0.3, h * 0.3))
    m['UV'] = np.stack([m['P'][:, 0] / L + 0.5, np.full(len(m['P']), 0.5)], 1); m['raw'] = True
    sc.add(m, 'PP_Glow', M)


def glow_ring(sc, r, h, pos, axis='y', M=None):
    sc.cyl('PP_Glow', r, h, pos, axis=axis, seg=48, raw=True, M=M)


def bolts(sc, n, rad, center, axis, y_off, r=0.035, h=0.04, mat='PP_Metal', M=None):
    """Bolt circle. axis 'x' => circle in YZ plane at x=center[0]+y_off; 'z' => circle in XY plane."""
    for k in range(n):
        a = 2 * pi * k / n
        if axis == 'x':
            pos = (center[0] + y_off, center[1] + rad * np.cos(a), center[2] + rad * np.sin(a))
        else:
            pos = (center[0] + rad * np.cos(a), center[1] + rad * np.sin(a), center[2] + y_off)
        sc.cyl(mat, r, h, pos, axis=axis, seg=6, M=M)


def piston(sc, p0, p1, jbody, jrod, r=0.12):
    p0 = V(p0, float); p1 = V(p1, float); mid = p0 + (p1 - p0) * 0.52
    sc.joint = jbody
    sc.strut('PP_Armor', p0, mid, r, seg=14)
    sc.strut('PP_Rail', p0 + (mid - p0) * 0.88, mid, r * 1.18, seg=14)
    sc.joint = jrod
    sc.strut('PP_Metal', mid - (p1 - p0) * 0.02, p1, r * 0.55, seg=12)
    for p, j in ((p0, jbody), (p1, jrod)):
        sc.joint = j
        sc.cyl('PP_Rail', r * 1.25, r * 3.0, tuple(p), axis='x', seg=14)


def build():
    sc = geo.Scene(TILES)
    J = {}   # joint name -> (parent, pos)

    # =============================== RAIL (static) ===============================
    sc.joint = 'Rail'
    for zr in (-1.15, 1.15):
        for x0 in (-9, -3, 3):
            xc = x0 + 3; L = 5.96
            sc.box('PP_Rail', (L, 0.08, 0.5), (xc, 9.36, zr), c=0.012)
            sc.box('PP_Rail', (L, 0.08, 0.5), (xc, 8.84, zr), c=0.012)
            sc.box('PP_Rail', (L, 0.44, 0.12), (xc, 9.10, zr), c=0.01)
            for s in (-1, 1):
                glow(sc, (xc - 2.85, 8.795, zr + s * 0.17), (xc + 2.85, 8.795, zr + s * 0.17), 0.035, 0.02)
        for xs in (-3, 3):
            for s in (-1, 1):
                sc.box('PP_Metal', (0.7, 0.4, 0.03), (xs, 9.1, zr + s * 0.075), c=0.01)
                for bx in (-0.25, 0, 0.25):
                    for by in (-0.12, 0.12):
                        sc.cyl('PP_Rail', 0.028, 0.03, (xs + bx, 9.1 + by, zr + s * 0.1), axis='z', seg=6)
        for sx in (-1, 1):   # end stops
            sc.box('PP_Armor', (0.28, 0.66, 0.78), (sx * 9.14, 9.1, zr), c=0.04)
            sc.cyl('PP_Rubber', 0.16, 0.2, (sx * 8.96, 9.1, zr), axis='x', seg=14)
            sc.box('PP_Purple', (0.3, 0.06, 0.8), (sx * 9.14, 9.38, zr), c=0.01)
    for x in range(-9, 10, 3):
        sc.box('PP_Armor', (0.5, 0.22, 3.3), (x, 9.51, 0), c=0.035)
        sc.box('PP_Purple', (0.52, 0.04, 3.32), (x, 9.58, 0), c=0.01)
        for zr in (-1.15, 1.15):
            sc.cyl('PP_Metal', 0.07, ROOF - 0.06 - 9.62, (x, (9.62 + ROOF - 0.06) / 2, zr), seg=12)
            sc.box('PP_Rail', (0.7, 0.06, 0.7), (x, ROOF - 0.03, zr), c=0.015)
            sc.cyl('PP_Rail', 0.12, 0.08, (x, 9.68, zr), seg=14)
            sc.cyl('PP_Rail', 0.1, 0.06, (x, ROOF - 0.09, zr), seg=14)
            for s in (-1, 1):
                if abs(x + s * 1.0) > 9.3: continue
                sc.obox('PP_Rail', (x, 10.25, zr), (x + s * 1.0, 9.62, zr), 0.09, 0.06, c=0.01)
        sc.box('PP_Rail', (0.06, 0.24, 0.54), (x + 0.45, 9.37, 1.9), c=0.01)
    # cable tray
    sc.box('PP_Armor', (18.3, 0.04, 0.5), (0, 9.28, 1.9), c=0.01)
    for s in (-1, 1):
        sc.box('PP_Armor', (18.3, 0.2, 0.03), (0, 9.39, 1.9 + s * 0.235), c=0.008)
    for i, (mat, z) in enumerate((('PP_Rubber', 1.78), ('PP_Blue', 1.9), ('PP_Rubber', 2.02))):
        sc.cyl(mat, 0.05, 18.0, (0, 9.35, z), axis='x', seg=10)
    for k in range(21):
        sc.box('PP_Rail', (0.06, 0.24, 0.54), (-9 + k * 0.9, 9.38, 1.9), c=0.008)
    glow(sc, (-9, 9.405, 2.16), (9, 9.405, 2.16), 0.03, 0.02)

    # =============================== CARRIAGE ===============================
    sc.joint = 'Carriage'
    for zr in (-1.15, 1.15):
        for xb in (-1.2, 1.2):
            for xo in (-0.28, 0.28):
                for zo in (-0.17, 0.17):
                    sc.cyl('PP_Rubber', 0.19, 0.1, (xb + xo, 9.07, zr + zo), axis='z', seg=22)
                    sc.cyl('PP_Metal', 0.1, 0.12, (xb + xo, 9.07, zr + zo), axis='z', seg=14)
                sc.cyl('PP_Metal', 0.04, 0.82, (xb + xo, 9.07, zr), axis='z', seg=8)
                for s in (-1, 1):
                    sc.cyl('PP_Metal', 0.07, 0.04, (xb + xo, 9.07, zr + s * 0.37), axis='z', seg=6)
            for s in (-1, 1):
                sc.box('PP_Armor', (0.95, 1.0, 0.07), (xb, 8.95, zr + s * 0.31), c=0.03)
                sc.box('PP_Purple', (0.9, 0.06, 0.08), (xb, 8.58, zr + s * 0.31), c=0.008)
                sc.box('PP_Rail', (0.5, 0.06, 0.08), (xb, 9.38, zr + s * 0.31), c=0.008)
            so = np.sign(zr); zp = zr + so * 0.345
            # cog + drive motor on outer plate
            sc.cyl('PP_Metal', 0.28, 0.05, (xb, 8.8, zp + so * 0.03), axis='z', seg=28)
            for k in range(14):
                a = 2 * pi * k / 14
                sc.box('PP_Metal', (0.07, 0.07, 0.05), (xb + 0.31 * np.cos(a), 8.8 + 0.31 * np.sin(a), zp + so * 0.03), c=0,
                       M=None)
            sc.cyl('PP_Armor', 0.2, 0.3, (xb, 8.8, zp + so * 0.2), axis='z', seg=20)
            sc.cyl('PP_Rail', 0.14, 0.05, (xb, 8.8, zp + so * 0.37), axis='z', seg=16)
            for k in range(6):
                a = 2 * pi * k / 6
                sc.cyl('PP_Metal', 0.02, 0.03, (xb + 0.09 * np.cos(a), 8.8 + 0.09 * np.sin(a), zp + so * 0.4), axis='z', seg=6)
    sc.box('PP_Armor', (4.2, 0.55, 3.4), (0, 8.425, 0), c=0.05)
    sc.box('PP_Purple', (4.24, 0.06, 3.44), (0, 8.33, 0), c=0.01)
    for s in (-1, 1):
        glow(sc, (-1.9, 8.55, s * 1.705), (1.9, 8.55, s * 1.705), 0.04, 0.02)
        glow(sc, (s * 2.105, 8.55, -1.45), (s * 2.105, 8.55, 1.45), 0.04, 0.02, up=(0, 1, 0))
        sc.decal(D['pixeltrail'], (0.0, 8.28, s * 1.7), (s, 0, 0), (0, 1, 0), 1.6, 0.17)
    # power core between rails
    sc.box('PP_Plate', (2.6, 0.62, 1.5), (0, 9.01, 0), c=0.05)
    sc.box('PP_Purple', (2.64, 0.05, 1.54), (0, 8.84, 0), c=0.01)
    for k in range(9):
        sc.box('PP_Metal', (0.05, 0.05, 1.3), (-1.0 + k * 0.25, 9.335, 0), c=0.008)
    for s in (-1, 1):
        sc.cyl('PP_Lens', 0.13, 0.04, (s * 1.31, 9.01, 0), axis='x', seg=24, raw=True)
        glow(sc, (-1.1, 9.1, s * 0.76), (1.1, 9.1, s * 0.76), 0.035, 0.02)
        sc.vent((1.0, 0.3), (0.0, 8.98, s * 0.76), n=4, M=(np.eye(4) if s > 0 else Ry(pi)) @ T(0, 0, 0))
    # slew ring
    sc.cyl('PP_Rail', 1.12, 0.08, (0, 8.11, 0), seg=48)
    sc.cyl('PP_Metal', 1.0, 0.1, (0, 8.1, 0), seg=48)
    for k in range(16):
        a = 2 * pi * k / 16
        sc.cyl('PP_Metal', 0.035, 0.04, (1.07 * np.cos(a), 8.155, 1.07 * np.sin(a)), seg=6)
    J['Carriage'] = ('Root', (0, 8.4, 0))

    # =============================== TURRET ===============================
    sc.joint = 'Turret'
    glow_ring(sc, 1.15, 0.05, (0, 8.035, 0))
    sc.box('PP_Armor', (2.3, 1.25, 2.1), (0, 7.375, 0), c=0.07)
    sc.box('PP_Purple', (2.34, 0.07, 2.14), (0, 7.94, 0), c=0.01)
    sc.box('PP_Purple', (2.34, 0.07, 2.14), (0, 6.82, 0), c=0.01)
    sc.decal(D['logo'], (1.15, 7.4, 0), (0, 0, -1), (0, 1, 0), 1.7, 1.088)
    sc.decal(D['logo'], (-1.15, 7.4, 0), (0, 0, 1), (0, 1, 0), 1.7, 1.088)
    sc.decal(D['wordmark'], (0, 7.0, 1.05), (1, 0, 0), (0, 1, 0), 1.7, 0.325)
    sc.decal(D['stencil'], (0, 7.0, -1.05), (-1, 0, 0), (0, 1, 0), 1.7, 0.357)
    sc.decal(D['caution'], (0, 7.55, -1.05), (-1, 0, 0), (0, 1, 0), 0.5, 0.33)
    sc.vent((0.9, 0.5), (0.55, 7.58, 1.05), n=6, M=Ry(pi) @ T(0, 0, 0) @ T(-1.1, 0, 0) if False else np.eye(4))
    sc.vent((0.7, 0.5), (-0.65, 7.55, 1.05), n=6)
    for s in (-1, 1):
        sc.vent((0.9, 0.5), (s * 0.35, 7.55, 1.05), n=1, M=Ry(pi)) if False else None
    # sensor head
    sc.box('PP_Armor', (1.0, 0.38, 0.35), (0, 7.68, 1.2), c=0.04)
    sc.cyl('PP_Lens', 0.115, 0.05, (0, 7.68, 1.39), axis='z', seg=28, raw=True)
    for s in (-1, 1):
        sc.cyl('PP_Lens', 0.06, 0.05, (s * 0.34, 7.68, 1.39), axis='z', seg=20, raw=True)
        sc.cyl('PP_Rail', 0.075, 0.03, (s * 0.34, 7.68, 1.375), axis='z', seg=20)
    sc.cyl('PP_Rail', 0.14, 0.03, (0, 7.68, 1.375), axis='z', seg=28)
    glow(sc, (-0.4, 7.52, 1.38), (0.4, 7.52, 1.38), 0.03, 0.015)
    # side service panels
    for s in (-1, 1):
        for k in range(3):
            sc.box('PP_Plate', (0.04, 0.2, 0.5), (s * 1.16, 6.98 + 0.0, 0.0), c=0.01) if False else None
    J['Turret'] = ('Carriage', (0, 8.0, 0))

    # =============================== MAST ===============================
    sc.joint = 'Mast'
    sc.box('PP_Rail', (1.4, 0.1, 1.4), (0, 6.7, 0), c=0.03)
    sc.box('PP_Armor', (0.98, 1.25, 0.98), (0, 6.075, 0), c=0.04)
    for sx in (-1, 1):
        for sz in (-1, 1):
            sc.box('PP_Metal', (0.06, 1.2, 0.06), (sx * 0.51, 6.075, sz * 0.51), c=0.008)
    sc.box('PP_Rail', (1.12, 0.12, 1.12), (0, 5.45, 0), c=0.03)
    glow(sc, (0.3, 5.55, 0.495), (0.3, 6.6, 0.495), 0.03, 0.012, up=(0, 0, 1))
    glow(sc, (-0.3, 5.55, 0.495), (-0.3, 6.6, 0.495), 0.03, 0.012, up=(0, 0, 1))
    sc.box('PP_Plate', (0.8, 1.0, 0.8), (0, 5.05, 0), c=0.03)
    sc.box('PP_Rail', (0.92, 0.1, 0.92), (0, 4.62, 0), c=0.025)
    sc.box('PP_Rail', (0.16, 0.8, 0.02), (0, 5.0, 0.41), c=0.005)
    for k in range(15):
        sc.box('PP_Metal', (0.14, 0.025, 0.03), (0, 4.72 + k * 0.055, 0.425), c=0)
    sc.box('PP_Armor', (0.62, 0.6, 0.62), (0, 4.35, 0), c=0.03)
    sc.box('PP_Purple', (0.64, 0.05, 0.64), (0, 4.1, 0), c=0.008)
    for off in (-0.12, 0.12):
        sc.tube('PP_Rubber', [(off, 6.7, -0.55), (off + 0.08, 6.0, -0.64), (off + 0.1, 5.0, -0.52), (off + 0.05, 4.4, -0.42), (off, 4.0, -0.35)], 0.04)
    sc.tube('PP_Blue', [(0.0, 6.7, -0.55), (0.04, 6.0, -0.62), (0.08, 5.0, -0.5), (0.03, 4.4, -0.4), (0.0, 4.0, -0.33)], 0.04)
    # shoulder housing + counterweight
    S = V((0, 3.3, 0.3)); E5 = np.radians(14)
    sc.box('PP_Armor', (1.5, 1.5, 1.7), (0, 3.35, 0.15), c=0.07)
    sc.box('PP_Purple', (1.54, 0.06, 1.74), (0, 4.0, 0.15), c=0.01)
    sc.box('PP_Purple', (1.54, 0.06, 1.74), (0, 2.7, 0.15), c=0.01)
    for s in (-1, 1):
        sc.box('PP_Plate', (0.04, 1.0, 1.3), (s * 0.77, 3.35, 0.15), c=0.012)
        sc.decal(D['caution'], (s * 0.795, 3.35, 0.35), (0, 0, -s), (0, 1, 0), 0.55, 0.36)
        glow(sc, (s * 0.8, 3.0, -0.45), (s * 0.8, 3.0, 0.55), 0.035, 0.015, up=(0, 1, 0))
    sc.box('PP_Armor', (1.2, 0.9, 0.8), (0, 3.3, -0.95), c=0.06)
    sc.box('PP_Purple', (1.0, 0.05, 0.82), (0, 3.6, -0.95), c=0.01)
    sc.vent((0.8, 0.5), (0, 3.2, -1.36), n=5, M=Ry(pi) @ T(0, 0, 0)) if False else None
    for k in range(5):
        sc.box('PP_Rubber', (0.8, 0.05, 0.02), (0, 3.05 + k * 0.1, -1.355), c=0)
    J['Mast'] = ('Turret', (0, 6.7, 0))

    # =============================== SHOULDER + UPPER ARM ===============================
    sc.joint = 'Shoulder'
    sc.cyl('PP_Metal', 0.65, 2.1, tuple(S), axis='x', seg=40)
    for s in (-1, 1):
        sc.cyl('PP_Rail', 0.74, 0.1, (s * 1.1, S[1], S[2]), axis='x', seg=40)
        glow_ring(sc, 0.5, 0.045, (s * 1.16, S[1], S[2]), axis='x')
        sc.cyl('PP_Armor', 0.36, 0.06, (s * 1.17, S[1], S[2]), axis='x', seg=32)
        bolts(sc, 12, 0.62, S, 'x', s * 1.16, M=None)
    dU = V((0, np.sin(E5), np.cos(E5)))
    MU = frame(S, dU, (0, 1, 0)); sU = MU[:3, 2]; uU = MU[:3, 1]
    LU = 4.0
    body = [(a, b * 1.22) for a, b in [(0.0, -0.5), (1.2, -0.72), (3.4, -0.52), (4.0, -0.40), (4.0, 0.40), (3.4, 0.55), (1.2, 0.80), (0.0, 0.55)]]
    sc.add(prism(body, 0.9, 0.05), 'PP_Armor', MU)
    plate = [(a, b * 1.22) for a, b in [(0.55, -0.42), (1.2, -0.62), (3.2, -0.42), (3.2, 0.45), (1.2, 0.70), (0.55, 0.47)]]
    for c in (-1, 1):
        sc.add(prism(plate, 0.04, 0.012), 'PP_Plate', MU @ T(0, 0, c * 0.465))
        sc.box('PP_Purple', (2.9, 0.06, 0.03), (1.9, -0.53, c * 0.49), c=0.008, M=MU)
        glow(sc, MU @ V([1.0, -0.54, c * 0.46, 1]) if False else (MU @ V([1.0, -0.70, c * 0.456, 1]))[:3],
             (MU @ V([3.3, -0.70, c * 0.456, 1]))[:3], 0.03, 0.02, up=uU)
        ctr = (MU @ V([1.9, 0.12, c * 0.49, 1]))[:3]
        sc.decal(D['logo'], ctr, MU[:3, 0] * c, uU, 1.65, 1.056)
        for k in range(10):
            a = 0.7 + k * 0.28
            sc.cyl('PP_Metal', 0.02, 0.02, tuple((MU @ V([a, -0.36 - 0.0, c * 0.49, 1]))[:3]), axis='z', seg=6, M=None) if False else None
    # sensor pod on top
    sc.box('PP_Armor', (0.5, 0.2, 0.34), (3.0, 0.84, 0), c=0.03, M=MU)
    sc.cyl('PP_Lens', 0.085, 0.04, (3.0 + 0.22, 0.84, 0), axis='x', seg=24, raw=True, M=MU)
    # dorsal ridge cover
    sc.box('PP_Rail', (1.6, 0.06, 0.5), (2.0, 0.98, 0), c=0.015, M=MU)
    for k in range(7):
        sc.box('PP_Metal', (0.05, 0.05, 0.4), (1.3 + k * 0.2, 1.0, 0), c=0.008, M=MU)
    # elbow housing
    EP = (MU @ V([LU, 0, 0, 1]))[:3]
    sc.cyl('PP_Metal', 0.6, 1.5, (LU, 0, 0), axis='z', seg=40, M=MU)
    for c in (-1, 1):
        sc.cyl('PP_Rail', 0.68, 0.1, (LU, 0, c * 0.8), axis='z', seg=40, M=MU)
        glow_ring(sc, 0.46, 0.045, (LU, 0, c * 0.86), axis='z', M=MU)
        sc.cyl('PP_Armor', 0.3, 0.06, (LU, 0, c * 0.87), axis='z', seg=28, M=MU)
        for k in range(10):
            a = 2 * pi * k / 10
            sc.cyl('PP_Metal', 0.035, 0.04, (LU + 0.58 * np.cos(a), 0.58 * np.sin(a), c * 0.86), axis='z', seg=6, M=MU)
    J['Shoulder'] = ('Mast', tuple(S))

    # =============================== FOREARM ===============================
    sc.joint = 'Elbow'
    a30 = np.radians(-20)
    dF = V((0, np.sin(a30), np.cos(a30)))
    MF = frame(EP, dF, (0, 1, 0)); uF = MF[:3, 1]
    LF = 3.2
    fbody = [(a, b * 1.22) for a, b in [(0, -0.5), (0.8, -0.62), (2.8, -0.38), (3.2, -0.34), (3.2, 0.34), (2.8, 0.40), (0.8, 0.66), (0, 0.5)]]
    sc.add(prism(fbody, 0.7, 0.05), 'PP_Armor', MF)
    fplate = [(a, b * 1.22) for a, b in [(0.7, -0.42), (1.0, -0.52), (2.8, -0.28), (2.8, 0.30), (1.0, 0.56), (0.7, 0.42)]]
    for c in (-1, 1):
        sc.add(prism(fplate, 0.04, 0.012), 'PP_Plate', MF @ T(0, 0, c * 0.365))
        sc.box('PP_Purple', (2.2, 0.06, 0.03), (1.75, -0.44, c * 0.39), c=0.008, M=MF)
        glow(sc, (MF @ V([1.0, -0.58, c * 0.356, 1]))[:3], (MF @ V([2.9, -0.58, c * 0.356, 1]))[:3], 0.03, 0.02, up=uF)
        ctr = (MF @ V([1.75, 0.12, c * 0.39, 1]))[:3]
        sc.decal(D['wordmark'], ctr, MF[:3, 0] * c, uF, 1.9, 0.363)
        ctr2 = (MF @ V([1.75, -0.14, c * 0.39, 1]))[:3]
    # wrist
    WP = (MF @ V([LF, 0, 0, 1]))[:3]
    sc.cyl('PP_Metal', 0.38, 1.0, (LF, 0, 0), axis='z', seg=36, M=MF)
    for c in (-1, 1):
        sc.cyl('PP_Rail', 0.44, 0.1, (LF, 0, c * 0.55), axis='z', seg=36, M=MF)
        glow_ring(sc, 0.28, 0.04, (LF, 0, c * 0.6), axis='z', M=MF)
        for k in range(8):
            a = 2 * pi * k / 8
            sc.cyl('PP_Metal', 0.03, 0.04, (LF + 0.36 * np.cos(a), 0.36 * np.sin(a), c * 0.6), axis='z', seg=6, M=MF)
    J['Elbow'] = ('Shoulder', tuple(EP))

    # --- pistons
    for c in (-1, 1):
        # shoulder lift cylinders: housing -> upper arm lug
        lug = (MU @ V([1.5, -0.84, c * 0.86, 1]))[:3]
        sc.joint = 'Shoulder'
        sc.box('PP_Armor', (0.3, 0.26, 0.4), (1.5, -0.84, c * 0.68), c=0.03, M=MU)
        piston(sc, (-c * 0.86 * -1 * -1 * 1 if False else c * -0.0 + (-c) * 0.0 + (lug[0] * 0 + (-c) * 0 + lug[0]), 3.95, -0.45), lug, 'Mast', 'Shoulder', 0.12) if False else None
        anchor = (lug[0], 3.9, -0.35)
        piston(sc, anchor, lug, 'Mast', 'Shoulder', 0.12)
        # elbow cylinders: upper arm top -> forearm top
        pu = (MU @ V([1.15, 0.98, c * 0.62, 1]))[:3]
        pf = (MF @ V([0.75, 0.72, c * 0.5, 1]))[:3]
        sc.joint = 'Shoulder'
        sc.box('PP_Armor', (0.3, 0.2, 0.34), (1.15, 1.0, c * 0.56), c=0.03, M=MU)
        sc.joint = 'Elbow'
        sc.box('PP_Armor', (0.3, 0.2, 0.34), (0.75, 0.74, c * 0.46), c=0.03, M=MF)
        piston(sc, pu, pf, 'Shoulder', 'Elbow', 0.1)
    # hose along upper arm side
    sc.joint = 'Shoulder'
    for c, mat in ((1, 'PP_Rubber'), (-1, 'PP_Rubber')):
        pts = [(MU @ V([a, b, c * 0.56, 1]))[:3] for a, b in ((0.3, -0.42), (0.9, -0.76), (2.0, -0.74), (3.2, -0.6), (3.9, -0.5))]
        sc.tube(mat, pts, 0.04)

    # =============================== HAND / GRIPPER ===============================
    W = V(WP)
    sc.joint = 'HandRoll'
    sc.cyl('PP_Armor', 0.32, 0.35, (W[0], W[1] - 0.35, W[2]), seg=32)
    sc.cyl('PP_Rail', 0.38, 0.06, (W[0], W[1] - 0.56, W[2]), seg=32)
    glow_ring(sc, 0.335, 0.03, (W[0], W[1] - 0.42, W[2]))
    yp = W[1] - 0.86
    sc.box('PP_Armor', (1.1, 0.5, 0.75), (W[0], yp, W[2]), c=0.06)
    for s in (-1, 1):
        sc.box('PP_Plate', (0.9, 0.3, 0.03), (W[0], yp + 0.0, W[2] + s * 0.385), c=0.008)
        glow(sc, (W[0] - 0.4, yp - 0.2, W[2] + s * 0.385), (W[0] + 0.4, yp - 0.2, W[2] + s * 0.385), 0.03, 0.015)
        sc.box('PP_Purple', (1.14, 0.05, 0.79), (W[0], yp + 0.2, W[2]), c=0.008) if s == 1 else None
    sc.cyl('PP_Lens', 0.12, 0.04, (W[0], yp - 0.255, W[2]), seg=28, raw=True)
    yb = yp - 0.25
    for s, jn in ((1, 'FingerL'), (-1, 'FingerR')):
        sc.joint = jn
        fx = W[0] + s * 0.58; fz = W[2]
        sc.box('PP_Armor', (0.28, 0.34, 0.55), (W[0] + s * 0.55, yb - 0.12, fz), c=0.04)
        sc.obox('PP_Armor', (fx, yb - 0.2, fz), (fx + s * 0.02, yb - 0.9, fz), 0.34, 0.2, c=0.03)
        sc.cyl('PP_Metal', 0.12, 0.4, (fx + s * 0.02, yb - 0.92, fz), axis='z', seg=18)
        sc.obox('PP_Armor', (fx + s * 0.02, yb - 0.92, fz), (fx - s * 0.12, yb - 1.55, fz), 0.30, 0.17, c=0.03)
        sc.obox('PP_Rubber', (fx + s * 0.02 - s * 0.095, yb - 1.0, fz), (fx - s * 0.12 - s * 0.085, yb - 1.52, fz), 0.26, 0.04, c=0.005)
        sc.box('PP_Purple', (0.19, 0.08, 0.32), (fx - s * 0.12, yb - 1.57, fz), c=0.01)
        sc.strut('PP_Metal', (fx + s * 0.2, yb - 0.1, fz + 0.12), (fx + s * 0.1, yb - 0.6, fz + 0.12), 0.04, seg=8)
        sc.strut('PP_Metal', (fx + s * 0.2, yb - 0.1, fz - 0.12), (fx + s * 0.1, yb - 0.6, fz - 0.12), 0.04, seg=8)
        glow(sc, (fx + s * 0.12, yb - 0.25, fz + 0.171), (fx + s * 0.1, yb - 0.85, fz + 0.171), 0.025, 0.012, up=(0, 0, 1))
        J[jn] = ('HandRoll', (fx, yb - 0.2, fz))
    J['HandRoll'] = ('Wrist', (W[0], W[1] - 0.35, W[2]))
    J['Wrist'] = ('Elbow', tuple(WP))
    J['Rail'] = ('Root', (0, 0, 0))
    J['Root'] = (None, (0, 0, 0))
    return sc, J


if __name__ == '__main__':
    sc, J = build()
    print('tris', sc.tris(), 'parts', len(sc.parts))
