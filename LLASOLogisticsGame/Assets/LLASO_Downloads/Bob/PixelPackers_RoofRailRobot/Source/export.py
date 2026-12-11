import numpy as np, json, os, shutil, struct, io, tarfile, uuid, hashlib
from PIL import Image
from robot import build, ROOF
from mats import MATS

TEX = '/home/claude/work/tex'
OUT = '/mnt/user-data/outputs/PixelPackers_RoofRailRobot'
UROOT = f'{OUT}/Unity_Assets/PixelPackers/Robots/RoofRail'
sc, J = build()
SH = np.array([0, -ROOF, 0.0])      # origin = ceiling mounting plane
Jp = {k: (v[0], np.array(v[1], float) + SH) for k, v in J.items()}

# ---- merge chunks per (joint, material)
parts = {}
for (j, m), chunks in sc.parts.items():
    P = np.vstack([c['P'] for c in chunks]) + SH
    N = np.vstack([c['N'] for c in chunks]); UV = np.vstack([c['UV'] for c in chunks])
    off = 0; F = []
    for c in chunks:
        F.append(c['F'] + off); off += len(c['P'])
    parts[(j, m)] = dict(P=P, N=N, UV=UV, F=np.vstack(F))

ORDER = ['Root', 'Rail', 'Carriage', 'Turret', 'Mast', 'Shoulder', 'Elbow', 'Wrist', 'HandRoll', 'FingerL', 'FingerR']
total_tris = sum(len(p['F']) for p in parts.values())
print('parts', len(parts), 'tris', total_tris)

# ---------------- textures used ----------------
used = sorted({MATS[m]['tex'] for (_, m) in parts})
os.makedirs(f'{UROOT}/Textures', exist_ok=True)
for f in sorted(os.listdir(TEX)):
    if f.endswith('.png') and any(f.startswith(u + '_') for u in used):
        shutil.copy(f'{TEX}/{f}', f'{UROOT}/Textures/{f}')

# ---------------- OBJ ----------------
os.makedirs(f'{UROOT}/Models', exist_ok=True)
lines = ['# Pixel Packers - Roof Rail Packing/Install Robot', '# Units: meters. Origin: ceiling mounting plane, centered on rail. +Z = arm reach, +Y up.',
         'mtllib RoofRailRobot.mtl']
voff = 1
for jn in ORDER:
    for (j, m), p in sorted(parts.items()):
        if j != jn: continue
        lines.append(f'o {j}__{m}')
        lines += [f'v {x:.5f} {y:.5f} {z:.5f}' for x, y, z in p['P']]
        lines += [f'vt {u:.5f} {v:.5f}' for u, v in p['UV']]
        lines += [f'vn {x:.4f} {y:.4f} {z:.4f}' for x, y, z in p['N']]
        lines.append(f'usemtl {m}'); lines.append('s 1')
        lines += [f'f {a + voff}/{a + voff}/{a + voff} {b + voff}/{b + voff}/{b + voff} {c + voff}/{c + voff}/{c + voff}' for a, b, c in p['F']]
        voff += len(p['P'])
open(f'{UROOT}/Models/RoofRailRobot.obj', 'w').write('\n'.join(lines) + '\n')
mtl = []
for m, d in MATS.items():
    mtl += [f'newmtl {m}', 'Ka 0 0 0', f'Kd {d["tint"][0]:.3f} {d["tint"][1]:.3f} {d["tint"][2]:.3f}', 'Ks 0.3 0.3 0.3', 'Ns 60',
            f'map_Kd ../Textures/{d["tex"]}_BaseColor.png']
    if d['emis']: mtl.append(f'Ke 1 1 1'); mtl.append(f'map_Ke ../Textures/{d["tex"]}_Emission.png')
    mtl.append('')
open(f'{UROOT}/Models/RoofRailRobot.mtl', 'w').write('\n'.join(mtl))

# ---------------- GLB (hierarchy w/ pivots) ----------------
def glb():
    buf = bytearray(); views = []; accs = []; images = []; textures = []; samplers = []; materials = []; meshes = []; nodes = []
    def view(data, target=None):
        while len(buf) % 4: buf.append(0)
        views.append(dict(buffer=0, byteOffset=len(buf), byteLength=len(data), **({'target': target} if target else {})))
        buf.extend(data); return len(views) - 1
    def png_bytes(arr):
        b = io.BytesIO(); Image.fromarray(arr).save(b, 'PNG'); return b.getvalue()
    samplers.append(dict(magFilter=9729, minFilter=9987, wrapS=10497, wrapT=10497))
    samplers.append(dict(magFilter=9728, minFilter=9728, wrapS=33071, wrapT=33071))   # point/clamp (LED pixels)
    imgidx = {}
    def add_img(key, arr):
        if key in imgidx: return imgidx[key]
        images.append(dict(bufferView=view(png_bytes(arr)), mimeType='image/png')); imgidx[key] = len(images) - 1
        textures.append(dict(source=imgidx[key], sampler=1 if key.startswith('PP_Glow') else 0)); imgidx[key] = len(textures) - 1
        return imgidx[key]
    matidx = {}
    for m, d in MATS.items():
        t = d['tex']
        pm = dict(baseColorFactor=[*d['tint'], 1.0], metallicFactor=1.0, roughnessFactor=1.0)
        pm['baseColorTexture'] = dict(index=add_img(t + '_b', np.asarray(Image.open(f'{TEX}/{t}_BaseColor.png').convert('RGB'))))
        ms = np.asarray(Image.open(f'{TEX}/{t}_MetalSmooth.png').convert('RGBA'))
        mr = np.zeros(ms.shape[:2] + (3,), np.uint8); mr[..., 1] = 255 - ms[..., 3]; mr[..., 2] = ms[..., 0]
        pm['metallicRoughnessTexture'] = dict(index=add_img(t + '_mr', mr))
        mat = dict(name=m, pbrMetallicRoughness=pm,
                   normalTexture=dict(index=add_img(t + '_n', np.asarray(Image.open(f'{TEX}/{t}_Normal.png').convert('RGB')))))
        if d['emis']:
            mat['emissiveTexture'] = dict(index=add_img(t + '_e', np.asarray(Image.open(f'{TEX}/{t}_Emission.png').convert('RGB'))))
            mat['emissiveFactor'] = [1, 1, 1]
            mat['extensions'] = {'KHR_materials_emissive_strength': {'emissiveStrength': float(d['emis'])}}
        materials.append(mat); matidx[m] = len(materials) - 1
    # joint nodes
    nid = {}
    for jn in ORDER:
        nid[jn] = len(nodes); nodes.append(dict(name=jn, children=[]))
    for jn in ORDER:
        par, pos = Jp[jn]
        if par:
            ppos = Jp[par][1]
            nodes[nid[jn]]['translation'] = [float(v) for v in (pos - ppos)]
            nodes[nid[par]]['children'].append(nid[jn])
    for (j, m), p in sorted(parts.items()):
        pivot = Jp[j][1]
        P = (p['P'] - pivot).astype(np.float32); N = p['N'].astype(np.float32)
        UV = p['UV'].astype(np.float32).copy(); UV[:, 1] = 1 - UV[:, 1]
        F = p['F'].astype(np.uint32)
        a_pos = view(P.tobytes(), 34962); a_n = view(N.tobytes(), 34962); a_uv = view(UV.astype(np.float32).tobytes(), 34962); a_i = view(F.tobytes(), 34963)
        base = len(accs)
        accs.append(dict(bufferView=a_pos, componentType=5126, count=len(P), type='VEC3', min=[float(v) for v in P.min(0)], max=[float(v) for v in P.max(0)]))
        accs.append(dict(bufferView=a_n, componentType=5126, count=len(N), type='VEC3'))
        accs.append(dict(bufferView=a_uv, componentType=5126, count=len(UV), type='VEC2'))
        accs.append(dict(bufferView=a_i, componentType=5125, count=int(F.size), type='SCALAR'))
        meshes.append(dict(name=f'{j}__{m}', primitives=[dict(attributes=dict(POSITION=base, NORMAL=base + 1, TEXCOORD_0=base + 2), indices=base + 3, material=matidx[m])]))
        nodes.append(dict(name=f'{j}__{m}', mesh=len(meshes) - 1))
        nodes[nid[j]]['children'].append(len(nodes) - 1)
    for n in nodes:
        if not n.get('children'): n.pop('children', None)
    gl = dict(asset=dict(version='2.0', generator='Pixel Packers roof-rail robot builder'), scene=0, scenes=[dict(nodes=[nid['Root']])],
              nodes=nodes, meshes=meshes, materials=materials, textures=textures, images=images, samplers=samplers,
              accessors=accs, bufferViews=views, buffers=[dict(byteLength=len(buf))],
              extensionsUsed=['KHR_materials_emissive_strength'])
    js = json.dumps(gl, separators=(',', ':')).encode()
    while len(js) % 4: js += b' '
    while len(buf) % 4: buf.append(0)
    out = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(buf)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(buf), 0x004E4942) + bytes(buf)
    os.makedirs(f'{OUT}/Other_Formats', exist_ok=True)
    open(f'{OUT}/Other_Formats/PP_RoofRailRobot.glb', 'wb').write(out)
glb()

# ---------------- Unity editor script ----------------
def cs():
    jn = ''.join(f'        "{j}",\n' for j in ORDER)
    jpar = ''.join(f'        "{Jp[j][0] or ""}",\n' for j in ORDER)
    jpos = ''.join(f'        new Vector3({Jp[j][1][0]:.4f}f, {Jp[j][1][1]:.4f}f, {Jp[j][1][2]:.4f}f),\n' for j in ORDER)
    mats = ''
    for m, d in MATS.items():
        mats += f'        new MatDef("{m}", "{d["tex"]}", new Color({d["tint"][0]:.3f}f, {d["tint"][1]:.3f}f, {d["tint"][2]:.3f}f, 1f), {float(d["emis"] or 0):.2f}f),\n'
    src = open('/home/claude/work/RoofRailRobotSetup.cs.tpl').read()
    src = src.replace('//JOINT_NAMES', jn).replace('//JOINT_PARENTS', jpar).replace('//JOINT_POS', jpos).replace('//MATS', mats)
    os.makedirs(f'{UROOT}/Editor', exist_ok=True)
    open(f'{UROOT}/Editor/RoofRailRobotSetup.cs', 'w').write(src)
cs()

# ---------------- .unitypackage ----------------
def make_package():
    tarpath = f'{OUT}/PixelPackers_RoofRailRobot.unitypackage'
    entries = []
    base = f'{OUT}/Unity_Assets'
    folders = set()
    for root, _, files in os.walk(base):
        for f in files:
            full = os.path.join(root, f); rel = 'Assets/' + os.path.relpath(full, base).replace(os.sep, '/')
            entries.append((rel, full))
            p = rel
            while '/' in p:
                p = p.rsplit('/', 1)[0]; folders.add(p)
    def guid(s): return hashlib.md5(('pixelpackers:' + s).encode()).hexdigest()
    with tarfile.open(tarpath, 'w:gz') as tf:
        def addbytes(name, data):
            ti = tarfile.TarInfo(name); ti.size = len(data); ti.mtime = 1700000000; tf.addfile(ti, io.BytesIO(data))
        for fo in sorted(folders):
            g = guid(fo)
            if fo == 'Assets': continue
            addbytes(f'{g}/pathname', fo.encode()); addbytes(f'{g}/asset.meta', f'fileFormatVersion: 2\nguid: {g}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'.encode())
        for rel, full in sorted(entries):
            g = guid(rel)
            addbytes(f'{g}/pathname', rel.encode())
            addbytes(f'{g}/asset', open(full, 'rb').read())
            addbytes(f'{g}/asset.meta', f'fileFormatVersion: 2\nguid: {g}\n'.encode())
    print('package', os.path.getsize(tarpath) // 1024, 'KB')
make_package()
print('done')
