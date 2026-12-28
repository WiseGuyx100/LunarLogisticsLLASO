"""Geometry checks: flicker (faces less than 3 mm apart) and parts poking through each other."""
import math

import numpy as np


def tris_of(m):
    out = []
    for mat, items in m.groups.items():
        for kind, pts, uvs, n in items:
            for t in (((0, 1, 2),) if kind == "tri" else ((0, 1, 2), (0, 2, 3))):
                out.append([pts[k] for k in t])
    return np.array(out, float).reshape(-1, 3, 3)


def place(T, e):
    """Unity-local triangles -> file coordinates (x mirrored, so winding is reversed too)."""
    th = math.radians(e["rot"])
    x, z = T[..., 0], T[..., 2]
    R = np.stack([e["X"] - (x * math.cos(th) + z * math.sin(th)), e["Y"] + T[..., 1], e["Z"] - x * math.sin(th) + z * math.cos(th)], -1)
    return R[:, ::-1]


GAP, EPS, INSIDE = 0.0030, 0.0008, 0.001


def seg_hits(A, B, nB, dB):
    """Any edge of triangle set A passing through the paired triangle of set B (same length arrays)."""
    hit = np.zeros(len(A), bool)
    a, b, c = B[:, 0], B[:, 1], B[:, 2]
    for u, v in ((0, 1), (1, 2), (2, 0)):
        p, q = A[:, u], A[:, v]
        sp, sq = (p * nB).sum(1) - dB, (q * nB).sum(1) - dB
        cross = ((sp < -EPS) & (sq > EPS)) | ((sp > EPS) & (sq < -EPS))
        t = np.where(cross, sp / np.where(sp == sq, 1, sp - sq), 0)
        x = p + (q - p) * t[:, None]
        ok = cross
        for P0, P1 in ((a, b), (b, c), (c, a)):
            e = P1 - P0
            s = (np.cross(e, x - P0) * nB).sum(1) / np.maximum(np.linalg.norm(e, axis=1), 1e-12)
            ok = ok & (s > INSIDE)
        hit |= ok
    return hit


def flat_overlap(A, B, n):
    k = np.argmax(np.abs(n), axis=1)
    keep = np.array([[1, 2], [0, 2], [0, 1]])[k]
    i = np.arange(len(A))[:, None, None]
    a = A[i, np.arange(3)[None, :, None], keep[:, None, :]]
    b = B[i, np.arange(3)[None, :, None], keep[:, None, :]]
    ok = np.ones(len(A), bool)
    for poly in (a, b):
        for j in range(3):
            e = poly[:, (j + 1) % 3] - poly[:, j]
            ax = np.stack([-e[:, 1], e[:, 0]], -1) / np.maximum(np.linalg.norm(e, axis=1), 1e-12)[:, None]
            pa, pb = (a * ax[:, None]).sum(2), (b * ax[:, None]).sum(2)
            ok &= (pa.max(1) > pb.min(1) + 1e-3) & (pb.max(1) > pa.min(1) + 1e-3)
    return ok


def clash_check(objs, allowed):
    """objs: [(name, tris in file coords)]. Finds flicker (same-facing faces < 3 mm apart) and parts poking through each other."""
    data = []
    for nm, T in objs:
        n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
        ln = np.linalg.norm(n, axis=1)
        k = ln > 1e-9
        T, n = T[k], n[k] / ln[k][:, None]
        data.append((nm, T, n, (n * T[:, 0]).sum(1), T.min(1), T.max(1), T.min((0, 1)), T.max((0, 1))))
    res = {}
    for i in range(len(data)):
        A = data[i]
        for j in range(i, len(data)):
            B = data[j]
            if (A[6] > B[7] + GAP).any() or (B[6] > A[7] + GAP).any():
                continue
            if allowed(A[0], B[0]):
                continue
            ia = np.where(((A[4] <= B[7] + GAP) & (A[5] >= B[6] - GAP)).all(1))[0]
            ib = np.where(((B[4] <= A[7] + GAP) & (B[5] >= A[6] - GAP)).all(1))[0]
            for c in range(0, len(ia), 400):
                ic = ia[c:c + 400]
                near = ((A[4][ic][:, None] <= B[5][ib][None] + GAP) & (A[5][ic][:, None] >= B[4][ib][None] - GAP)).all(2)
                p, q = np.where(near)
                p, q = ic[p], ib[q]
                if i == j:
                    k = p < q
                    p, q = p[k], q[k]
                if not len(p):
                    continue
                dot = (A[2][p] * B[2][q]).sum(1)
                cop = (dot > 0.9999) & (np.abs(A[3][p] - B[3][q]) < GAP)
                if cop.any():
                    pp, qq = p[cop], q[cop]
                    o = flat_overlap(A[1][pp], B[1][qq], A[2][pp])
                    if o.any():
                        res.setdefault(("flicker", A[0], B[0]), A[1][pp[o][0]].mean(0))
                if i != j:
                    k = np.abs(dot) < 0.9999
                    pp, qq = p[k], q[k]
                    if len(pp):
                        h = seg_hits(A[1][pp], B[1][qq], B[2][qq], B[3][qq]) | seg_hits(B[1][qq], A[1][pp], A[2][pp], A[3][pp])
                        if h.any():
                            res.setdefault(("clips", A[0], B[0]), A[1][pp[h][0]].mean(0))
    return res
