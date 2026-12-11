import numpy as np, os, colorsys
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import gaussian_filter, sobel

OUT = '/home/claude/work/tex'
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

PURPLE = (0x8d, 0x3a, 0xdb); BLUE = (0x1b, 0x51, 0xdf); CYAN = (0x2d, 0xb9, 0xdc)
GREEN = (0x0a, 0xd6, 0x00); BLACK = (0, 0, 0)


def wnoise(n, sigma, shape=None):
    shape = shape or (n, n)
    a = gaussian_filter(rng.standard_normal(shape), sigma, mode='wrap')
    a = (a - a.mean()) / (a.std() + 1e-9)
    return a


def normal_from_height(h, strength=2.0):
    gx = sobel(h, axis=1, mode='wrap') / 8.0
    gy = sobel(h, axis=0, mode='wrap') / 8.0
    nx, ny, nz = -gx * strength, gy * strength, np.ones_like(h)
    l = np.sqrt(nx ** 2 + ny ** 2 + nz ** 2)
    n = np.stack([nx / l, ny / l, nz / l], -1)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)


def save(name, arr):
    Image.fromarray(arr).save(f'{OUT}/{name}.png')


def pack_ms(metal, smooth):
    """Unity packing: R=metallic, G=AO(1, for HDRP mask), B=0, A=smoothness."""
    m = np.clip(metal, 0, 1); s = np.clip(smooth, 0, 1)
    a = np.zeros(m.shape + (4,), np.uint8)
    a[..., 0] = (m * 255).astype(np.uint8)
    a[..., 1] = 255
    a[..., 3] = (s * 255).astype(np.uint8)
    return a


def rgb(c, scale=1.0):
    return np.array(c, np.float32) / 255.0 * scale


def panel_height(N, panels, variant_seed, groove=7, bevel=14, screws=True):
    """Tileable panel-plate height map. panels x panels grid."""
    r = np.random.default_rng(variant_seed)
    h = np.zeros((N, N), np.float32)
    ps = N // panels
    yy, xx = np.mgrid[0:N, 0:N]
    lx = (xx % ps).astype(np.float32); ly = (yy % ps).astype(np.float32)
    d = np.minimum(np.minimum(lx, ps - 1 - lx), np.minimum(ly, ps - 1 - ly))  # dist to panel edge
    h += np.clip(d / bevel, 0, 1) * 0.35                       # bevelled plate edge
    h -= (d < groove).astype(np.float32) * 0.6                 # seam groove
    pid = (yy // ps) * panels + (xx // ps)
    deco = np.zeros((N, N), np.float32)
    for p in range(panels * panels):
        m = pid == p
        kind = r.integers(0, 4)
        px0, py0 = (p % panels) * ps, (p // panels) * ps
        if kind == 0:   # recessed inset
            ins = int(ps * 0.16)
            inner = (lx > ins) & (lx < ps - ins) & (ly > ins) & (ly < ps - ins) & m
            deco -= inner * 0.18
            edge = (lx > ins - 5) & (lx < ps - ins + 5) & (ly > ins - 5) & (ly < ps - ins + 5) & m & ~inner
            deco -= edge * 0.1
        elif kind == 1:  # vent slots
            for k in range(7):
                y0 = int(ps * 0.28) + k * int(ps * 0.07)
                s = (lx > ps * 0.22) & (lx < ps * 0.78) & (ly > y0) & (ly < y0 + int(ps * 0.035)) & m
                deco -= s * 0.55
        elif kind == 2:  # raised rib / center strip
            s = (lx > ps * 0.4) & (lx < ps * 0.6) & (ly > ps * 0.12) & (ly < ps * 0.88) & m
            deco += s * 0.12
        # kind 3: plain
    h += deco
    if screws:
        for gy in range(panels):
            for gx in range(panels):
                for (ox, oy) in ((26, 26), (ps - 27, 26), (26, ps - 27), (ps - 27, ps - 27)):
                    cx, cy = gx * ps + ox, gy * ps + oy
                    rr = (xx - cx) ** 2 + (yy - cy) ** 2
                    h += np.where(rr < 81, 0.25 * (1 - rr / 81.0), 0) - np.where((rr >= 81) & (rr < 144), 0.12, 0)
    return h, d, pid


def painted_set(name, base, panels, seed, grime=0.5, N=1024):
    h, d, pid = panel_height(N, panels, seed)
    fine = wnoise(N, 1.2) * 0.02 + wnoise(N, 6) * 0.03
    scr = np.zeros((N, N), np.float32)
    r = np.random.default_rng(seed + 1)
    img = Image.new('L', (N, N), 0); dr = ImageDraw.Draw(img)
    for _ in range(70):
        x, y = r.integers(0, N, 2); a = r.uniform(0, np.pi); l = r.integers(20, 140)
        for ox in (-N, 0, N):
            for oy in (-N, 0, N):
                dr.line([(x + ox, y + oy), (x + ox + l * np.cos(a), y + oy + l * np.sin(a))], fill=255, width=1)
    scr = gaussian_filter(np.asarray(img, np.float32) / 255, 0.7, mode='wrap')
    H = h + fine - scr * 0.1
    save(f'{name}_Normal', normal_from_height(H, 3.0))
    # albedo
    base = rgb(base)
    var = np.zeros((N, N), np.float32)
    nb = int(np.sqrt(pid.max() + 1))
    pj = np.random.default_rng(seed + 2).uniform(-0.05, 0.05, pid.max() + 1)
    var = pj[pid]
    dirt = wnoise(N, 40) * 0.5 + wnoise(N, 10) * 0.3
    dirt_streak = np.clip(wnoise(N, (2, 60), ) * 0.5, -1, 1)
    edge_wear = np.clip(1 - d / 5.0, 0, 1) * (d >= 7)
    groove = (d < 8).astype(np.float32)
    col = base[None, None, :] * (1 + var[..., None] + dirt[..., None] * 0.05 * grime + fine[..., None])
    col = col * (1 - groove[..., None] * 0.55)
    col = col + edge_wear[..., None] * 0.10 + scr[..., None] * 0.12
    col = col * (1 - np.clip(dirt_streak, 0, 1)[..., None] * 0.08 * grime)
    save(f'{name}_BaseColor', (np.clip(col, 0, 1) * 255).astype(np.uint8))
    metal = 0.15 + edge_wear * 0.6 + scr * 0.4 + (name == 'PP_Armor') * 0.25
    smooth = 0.55 - dirt * 0.04 - edge_wear * 0.2 - groove * 0.25 + (name == 'PP_Plate') * 0.05
    save(f'{name}_MetalSmooth', pack_ms(metal, smooth))


def metal_set(name='PP_Metal', base=(185, 189, 198), N=1024):
    brushed = gaussian_filter(rng.standard_normal((N, N)), (0.6, 28), mode='wrap')
    brushed = brushed / brushed.std()
    coarse = wnoise(N, 30)
    save(f'{name}_Normal', normal_from_height(brushed * 0.05 + wnoise(N, 0.8) * 0.01, 2.5))
    col = rgb(base)[None, None, :] * (1 + brushed[..., None] * 0.05 + coarse[..., None] * 0.04)
    save(f'{name}_BaseColor', (np.clip(col, 0, 1) * 255).astype(np.uint8))
    save(f'{name}_MetalSmooth', pack_ms(np.full((N, N), 0.92) + brushed * 0.02, 0.58 + brushed * 0.07 - np.abs(coarse) * 0.05))


def rubber_set(name='PP_Rubber', N=512):
    g = wnoise(N, 0.9)
    save(f'{name}_Normal', normal_from_height(g * 0.04 + wnoise(N, 4) * 0.02, 2.0))
    col = np.array([14, 15, 20], np.float32)[None, None, :] / 255 * (1 + g[..., None] * 0.15)
    save(f'{name}_BaseColor', (np.clip(col, 0, 1) * 255).astype(np.uint8))
    save(f'{name}_MetalSmooth', pack_ms(np.zeros((N, N)) + 0.02, 0.22 + g * 0.04))


def glow_set(name='PP_Glow'):
    """Segmented pixel LED strip: 32 blocks, palette gradient mirrored (seamless on rings)."""
    nb, bw, bh = 32, 16, 16
    pal = [PURPLE, BLUE, CYAN, GREEN]
    half = []
    for i in range(nb // 2):
        t = i / (nb // 2 - 1) * (len(pal) - 1)
        k = min(int(t), len(pal) - 2); f = t - k
        c = [pal[k][j] * (1 - f) + pal[k + 1][j] * f for j in range(3)]
        half.append(c)
    cols = half + half[::-1]
    r = np.random.default_rng(3)
    img = np.zeros((bh, nb * bw, 3), np.uint8)
    for i, c in enumerate(cols):
        on = r.random() > 0.12 or i % 4 == 0
        img[:, i * bw:(i + 1) * bw] = np.array(c, np.uint8) if on else (np.array(c) * 0.12).astype(np.uint8)
    # thin dark gap between blocks
    for i in range(nb):
        img[:, i * bw] = (img[:, i * bw] * 0.35).astype(np.uint8)
    save(f'{name}_Emission', img)
    save(f'{name}_BaseColor', (img * 0.25).astype(np.uint8))
    n = np.zeros((bh, nb * bw, 3), np.uint8); n[...] = (128, 128, 255)
    save(f'{name}_Normal', n)
    save(f'{name}_MetalSmooth', pack_ms(np.full((bh, nb * bw), 0.0), np.full((bh, nb * bw), 0.8)))


def lens_set(name='PP_Lens', N=256):
    yy, xx = np.mgrid[0:N, 0:N]
    r = np.sqrt((xx - N / 2) ** 2 + (yy - N / 2) ** 2) / (N / 2)
    base = np.stack([np.full((N, N), 6), np.full((N, N), 8), np.full((N, N), 14)], -1).astype(np.float32)
    ring = np.exp(-((r - 0.62) / 0.05) ** 2) + np.exp(-((r - 0.30) / 0.04) ** 2) * 0.6
    core = np.exp(-(r / 0.16) ** 2)
    em = np.zeros((N, N, 3), np.float32)
    c = np.array(CYAN, np.float32)
    em += ring[..., None] * c * 0.7 + core[..., None] * np.array([200, 255, 255], np.float32)
    em *= (r < 0.96)[..., None]
    base[r > 0.88] = (20, 22, 30)
    save(f'{name}_BaseColor', base.astype(np.uint8))
    save(f'{name}_Emission', np.clip(em, 0, 255).astype(np.uint8))
    h = -np.clip(1 - r, 0, 1) * 0.3
    save(f'{name}_Normal', normal_from_height(h.astype(np.float32), 1.0))
    save(f'{name}_MetalSmooth', pack_ms(np.full((N, N), 0.3), np.full((N, N), 0.95)))


def crop_logo(path, box, scale_w, pad=0):
    im = Image.open(path).convert('RGB')
    s = im.size[0] / 1456.0
    b = tuple(int(v * s) for v in box)
    c = im.crop(b)
    h = int(c.size[1] * scale_w / c.size[0])
    return c.resize((scale_w, h), Image.LANCZOS)


def decal_atlas():
    W, H = 2048, 1024
    bg = (9, 10, 16)
    atlas = Image.new('RGB', (W, H), bg)
    em = Image.new('RGB', (W, H), (0, 0, 0))
    d = ImageDraw.Draw(atlas); de = ImageDraw.Draw(em)
    cells = {}

    def border(x, y, w, h, col, t=5):
        d.rectangle([x + 2, y + 2, x + w - 3, y + h - 3], outline=col, width=t)
        de.rectangle([x + 2, y + 2, x + w - 3, y + h - 3], outline=tuple(int(c * .55) for c in col), width=t)

    # A: Logo (cropped from the brand kit: color logo on black)
    logo = crop_logo('/home/claude/work/brand/5.png', (690, 195, 1360, 600), 900)
    A = (0, 0, 1000, 640)
    ax = A[0] + (A[2] - logo.size[0]) // 2; ay = A[1] + (A[3] - logo.size[1]) // 2
    atlas.paste(logo, (ax, ay))
    # emission for saturated (ribbon) colours
    la = np.asarray(logo).astype(np.float32) / 255
    mx = la.max(-1); mn = la.min(-1); sat = (mx - mn) / (mx + 1e-6)
    lem = (la * (sat > 0.45)[..., None] * 0.9 * 255).astype(np.uint8)
    em.paste(Image.fromarray(lem), (ax, ay))
    border(*A, PURPLE)
    cells['logo'] = A

    # B: wordmark crop from brand kit slide 2
    wm = crop_logo('/home/claude/work/brand/2.png', (390, 120, 1100, 222), 1000)
    B = (1000, 0, 1048, 200)
    atlas.paste(wm.resize((1000, 120)), (1024, 40))
    wa = np.asarray(wm.resize((1000, 120))).astype(np.float32) / 255
    wsat = (wa.max(-1) - wa.min(-1)) / (wa.max(-1) + 1e-6)
    em.paste(Image.fromarray((wa * (wsat > 0.5)[..., None] * 0.8 * 255).astype(np.uint8)), (1024, 40))
    border(*B, GREEN, 4)
    cells['wordmark'] = B

    # C: stencil text
    font_b = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf', 78)
    font_s = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf', 44)
    C = (1000, 210, 1048, 220)
    d.rectangle([C[0] + 24, C[1] + 28, C[0] + 40, C[1] + C[3] - 28], fill=CYAN); de.rectangle([C[0] + 24, C[1] + 28, C[0] + 40, C[1] + C[3] - 28], fill=CYAN)
    d.text((C[0] + 70, C[1] + 26), 'ROOF RAIL UNIT 01', font=font_b, fill=(225, 230, 240))
    d.text((C[0] + 70, C[1] + 130), 'PACK + INSTALL // PP-RB-01', font=font_s, fill=CYAN)
    de.text((C[0] + 70, C[1] + 130), 'PACK + INSTALL // PP-RB-01', font=font_s, fill=tuple(int(c * .6) for c in CYAN))
    border(*C, PURPLE, 4)
    cells['stencil'] = C

    # D: pixel-trail strip (echo of the logo's pixel tail)
    D = (1000, 440, 1048, 120)
    border(*D, BLUE, 4)
    r = np.random.default_rng(11)
    pal = [PURPLE, BLUE, CYAN, GREEN]
    s = 24
    for gx in range(0, 42):
        p = gx / 41
        for gy in range(3):
            prob = 1.0 - p * 0.85 if gy == 1 else 0.75 - p * 0.9
            if r.random() < prob:
                k = min(int(p * 3.999), 3); c = pal[k]
                x0 = D[0] + 20 + gx * s; y0 = D[1] + 18 + gy * s
                d.rectangle([x0, y0, x0 + s - 3, y0 + s - 3], fill=c)
                de.rectangle([x0, y0, x0 + s - 3, y0 + s - 3], fill=tuple(int(v * .85) for v in c))
    cells['pixeltrail'] = D

    # E: purple/black hazard chevrons
    E = (1000, 570, 1048, 70)
    for x in range(E[0] + 6, E[0] + E[2] - 6, 56):
        d.polygon([(x, E[1] + E[3] - 8), (x + 28, E[1] + E[3] - 8), (x + 56, E[1] + 8), (x + 28, E[1] + 8)], fill=PURPLE)
    cells['hazard'] = E

    # F: barcode / ID plate
    F = (0, 660, 1000, 364)
    border(*F, CYAN, 4)
    rr = np.random.default_rng(5)
    x = F[0] + 50
    while x < F[0] + 940:
        w = int(rr.choice([4, 6, 10, 14])); d.rectangle([x, F[1] + 40, x + w, F[1] + 160], fill=(230, 232, 240)); x += w + int(rr.choice([5, 8, 12]))
    d.text((F[0] + 50, F[1] + 180), 'SN 0001-PP  //  RAIL 01', font=font_s, fill=(225, 230, 240))
    d.text((F[0] + 50, F[1] + 250), 'MAX LOAD 500 KG', font=font_s, fill=GREEN)
    de.text((F[0] + 50, F[1] + 250), 'MAX LOAD 500 KG', font=font_s, fill=tuple(int(c * .5) for c in GREEN))
    cells['idplate'] = F

    # G: warning triangle + arrows
    G = (1000, 660, 480, 364)
    border(*G, PURPLE, 4)
    cx, cy = G[0] + 240, G[1] + 190
    d.polygon([(cx, cy - 130), (cx + 150, cy + 100), (cx - 150, cy + 100)], outline=(235, 235, 245), width=12)
    d.rectangle([cx - 10, cy - 50, cx + 10, cy + 20], fill=(235, 235, 245)); d.rectangle([cx - 10, cy + 40, cx + 10, cy + 62], fill=(235, 235, 245))
    cells['warning'] = G

    # H: "CAUTION: OVERHEAD ROBOT"
    Hc = (1500, 660, 548, 364)
    border(*Hc, BLUE, 4)
    font_m = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSansMono-Bold.ttf', 54)
    d.text((Hc[0] + 36, Hc[1] + 60), 'CAUTION', font=font_m, fill=(235, 235, 245))
    d.text((Hc[0] + 36, Hc[1] + 140), 'OVERHEAD', font=font_m, fill=CYAN)
    d.text((Hc[0] + 36, Hc[1] + 220), 'ROBOT ZONE', font=font_m, fill=(235, 235, 245))
    cells['caution'] = Hc

    save('PP_Decal_BaseColor', np.asarray(atlas))
    save('PP_Decal_Emission', np.asarray(em))
    n = np.zeros((H, W, 3), np.uint8); n[...] = (128, 128, 255)
    save('PP_Decal_Normal', n)
    save('PP_Decal_MetalSmooth', pack_ms(np.full((H, W), 0.1), np.full((H, W), 0.5)))
    import json
    json.dump({k: [v[0] / W, 1 - (v[1] + v[3]) / H, (v[0] + v[2]) / W, 1 - v[1] / H] for k, v in cells.items()},
              open(f'{OUT}/decal_uv.json', 'w'), indent=1)


if __name__ == '__main__':
    painted_set('PP_Armor', (34, 37, 48), 2, 101, grime=1.0)
    painted_set('PP_Plate', (226, 229, 238), 2, 202, grime=0.8)
    metal_set('PP_Metal')
    rubber_set()
    glow_set()
    lens_set()
    decal_atlas()
    print(sorted(os.listdir(OUT)))
