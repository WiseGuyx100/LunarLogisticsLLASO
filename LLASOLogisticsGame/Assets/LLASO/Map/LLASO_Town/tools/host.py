"""The things that already stand in GameTest: facility, warehouse and the exterior pack. Only used to check the town against them."""
import glob, math, os, re
import numpy as np
import gl

FAC, WH = (41.66, .03, -8.58, 90), (42.07, .02, -8.61, 90)
FCOL = dict(Fac_DarkBlue=(16, 28, 74), Fac_White=(214, 216, 224), Fac_Roof=(120, 124, 136), Fac_Purple=(120, 60, 190), Fac_Floor=(196, 200, 210), Fac_Grey=(140, 144, 154),
            Fac_LightBlue=(130, 180, 220), Fac_Light=(255, 255, 240), Fac_Green=(20, 190, 40), Fac_DarkSteel=(48, 52, 64), Fac_Yellow=(240, 200, 50), Fac_Concrete=(128, 128, 132))


def place(a, h):
    return gl.moved(a, *h)


def load(fac, wh, ext):
    out = []                                     # (material, texture dir or None, world triangles)
    for path, h in ((fac, FAC), (wh, WH)):
        for m, a in gl.load_obj(path).items():
            out.append((m, None, place(a, h)))
    if ext:
        cs = open(os.path.join(ext, "Scripts/ExteriorLayout.cs")).read()
        cache = {}
        for site, model, kind, x, y, z, r in re.findall(r'site = "(\w+)".*?model = "(\w*)", kind = "(\w+)".*?Vector3\(([-\d.]+)f, ([-\d.]+)f, ([-\d.]+)f\), rotY = ([-\d.]+)f', cs):
            p = os.path.join(ext, "Models", model + ".obj")
            if not os.path.exists(p):
                continue
            if model not in cache:
                cache[model] = gl.load_obj(p)
            for m, a in cache[model].items():
                out.append((m, os.path.join(ext, "Textures"), place(gl.moved(a, float(x), float(y), float(z), 0 if kind == "baked" else float(r)), FAC if site == "dispatch" else WH)))
    return out


def footprint(objs, x0, z0, nx, nz, cell, ymax=.45):
    """True where something of the existing site touches the ground (so the town's ground stays out)."""
    g = np.zeros((nz, nx), bool)
    k = 4
    for m, d, a in objs:
        t = a[:, :3].reshape(-1, 3, 3)
        t = t[t[:, :, 1].min(1) < ymax]
        for q in t:
            p = q[:, [0, 2]]
            lo, hi = p.min(0), p.max(0)
            i0, i1 = int((lo[0] - x0) / cell), int((hi[0] - x0 - 1e-4) / cell)
            j0, j1 = int((lo[1] - z0) / cell), int((hi[1] - z0 - 1e-4) / cell)
            i0, j0, i1, j1 = max(i0, 0), max(j0, 0), min(i1, nx - 1), min(j1, nz - 1)
            if i1 < i0 or j1 < j0:
                continue
            e1, e2 = p[1] - p[0], p[2] - p[0]
            den = e1[0] * e2[1] - e1[1] * e2[0]
            if abs(den) < 1e-5 or (i1 == i0 or j1 == j0):
                n = max(2, int(max(hi - lo) / cell * 4))
                for u, v in ((0, 1), (1, 2), (2, 0)):
                    s = p[u] + (p[v] - p[u]) * np.linspace(0, 1, n)[:, None]
                    I, J = ((s[:, 0] - x0) / cell).astype(int), ((s[:, 1] - z0) / cell).astype(int)
                    ok = (I >= 0) & (I < nx) & (J >= 0) & (J < nz)
                    g[J[ok], I[ok]] = True
                continue
            xs = x0 + (np.arange(i0, i1 + 1)[:, None] + (np.arange(k) + .5) / k).ravel() * cell
            zs = z0 + (np.arange(j0, j1 + 1)[:, None] + (np.arange(k) + .5) / k).ravel() * cell
            X, Z = np.meshgrid(xs - p[0, 0], zs - p[0, 1])
            a_, b_ = (X * e2[1] - Z * e2[0]) / den, (e1[0] * Z - e1[1] * X) / den
            ins = (a_ >= -1e-6) & (b_ >= -1e-6) & (a_ + b_ <= 1 + 1e-6)
            g[j0:j1 + 1, i0:i1 + 1] |= ins.reshape(j1 - j0 + 1, k, i1 - i0 + 1, k).any((1, 3))
    return g
