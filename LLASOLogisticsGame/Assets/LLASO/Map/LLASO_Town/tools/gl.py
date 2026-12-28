"""Small off-screen renderer for checking the town by eye (needs moderngl)."""
import math, os
import numpy as np
import moderngl
from PIL import Image

VS = """#version 330
in vec3 p; in vec3 n; in vec2 t; uniform mat4 M; out vec3 N; out vec2 T; out vec3 W;
void main(){ gl_Position = M*vec4(p,1); N=n; T=t; W=p; }"""
FS = """#version 330
in vec3 N; in vec2 T; in vec3 W; out vec4 c; uniform sampler2D s; uniform vec4 tint; uniform float glow; uniform int flat_;
void main(){ vec4 q = texture(s,T)*tint; if(q.a<.2) discard; vec3 n=normalize(N); float d=max(dot(n,normalize(vec3(-.45,.8,-.35))),0.);
 float a = .52+.16*n.y; vec3 col = flat_==1 ? q.rgb : q.rgb*mix(a+.55*d, 1.05, glow); c=vec4(col,q.a);} """


class Scene:
    def __init__(self, texdir, w=960, h=540):
        self.ctx = moderngl.create_standalone_context(backend="egl")
        self.prog = self.ctx.program(vertex_shader=VS, fragment_shader=FS)
        self.texdir, self.items, self.tex = texdir, [], {}
        self.size(w, h)

    def size(self, w, h):
        self.w, self.h = w, h
        s = min(4, self.ctx.max_samples)
        self.ms = self.ctx.framebuffer([self.ctx.renderbuffer((w, h), samples=s)], self.ctx.depth_renderbuffer((w, h), samples=s))
        self.fb = self.ctx.framebuffer([self.ctx.renderbuffer((w, h))], self.ctx.depth_renderbuffer((w, h)))

    def texture(self, name):
        if name not in self.tex:
            im = Image.open(os.path.join(self.texdir, name + ".png")).convert("RGBA").transpose(Image.FLIP_TOP_BOTTOM)
            t = self.ctx.texture(im.size, 4, im.tobytes(), alignment=1)
            t.build_mipmaps(); t.filter = (moderngl.LINEAR_MIPMAP_LINEAR, moderngl.LINEAR); t.anisotropy = 8
            self.tex[name] = t
        return self.tex[name]

    def solid(self, col):
        k = tuple(col)
        if k not in self.tex:
            self.tex[k] = self.ctx.texture((1, 1), 3, bytes(k[:3]))
        return self.tex[k]

    def add(self, arr, tex=None, color=None, tint=(1, 1, 1, 1), glow=0.0, cull=True, tag=0):
        """arr: (n*3, 8) floats p,n,uv in Unity coordinates."""
        a = np.asarray(arr, "f4").copy()
        a[:, 2] *= -1; a[:, 5] *= -1                      # to a right-handed viewer
        vb = self.ctx.buffer(a.tobytes())
        va = self.ctx.vertex_array(self.prog, [(vb, "3f 3f 2f", "p", "n", "t")])
        self.items.append((va, tex, color, tint, glow, cull, tag))

    def render(self, eye, yaw, pitch=0, fov=60, bg=(.62, .75, .94), ids=False, ortho=None):
        e = np.array([eye[0], eye[1], -eye[2]], float)
        y, p = math.radians(yaw), math.radians(pitch)
        f = np.array([math.sin(y) * math.cos(p), math.sin(p), -math.cos(y) * math.cos(p)])
        r = np.cross(f, (0, 1, 0)); r = r / np.linalg.norm(r) if np.linalg.norm(r) > 1e-6 else np.array([1., 0, 0])
        u = np.cross(r, f)
        V = np.eye(4); V[0, :3], V[1, :3], V[2, :3] = r, u, -f; V[:3, 3] = -V[:3, :3] @ e
        asp, n, fr = self.w / self.h, .15, 900.
        if ortho:
            P = np.diag([1 / (ortho * asp), 1 / ortho, -2 / (fr - n), 1.]); P[2, 3] = -(fr + n) / (fr - n)
        else:
            t = 1 / math.tan(math.radians(fov) / 2)
            P = np.zeros((4, 4)); P[0, 0], P[1, 1], P[2, 2], P[2, 3], P[3, 2] = t / asp, t, (fr + n) / (n - fr), 2 * fr * n / (n - fr), -1
        fb = self.fb if ids else self.ms
        fb.use(); self.ctx.clear(*(bg if not ids else (0, 0, 0)), depth=1.)
        self.ctx.enable(moderngl.DEPTH_TEST)
        self.prog["M"].write((P @ V).T.astype("f4").tobytes())
        for blend in (0, 1):
            for va, tex, color, tint, glow, cull, tag in self.items:
                if (tint[3] < 1) != bool(blend):
                    continue
                if ids and blend:
                    continue
                (self.ctx.enable if blend else self.ctx.disable)(moderngl.BLEND)
                (self.ctx.enable if cull else self.ctx.disable)(moderngl.CULL_FACE)
                if ids:
                    self.solid((tag, 0, 0)).use(); self.prog["tint"] = (1, 1, 1, 1); self.prog["flat_"] = 1
                else:
                    (self.texture(tex) if tex else self.solid(color)).use(); self.prog["tint"] = tint; self.prog["flat_"] = 0
                self.prog["glow"] = glow
                va.render()
        if not ids:
            self.ctx.copy_framebuffer(self.fb, self.ms)
        return Image.frombytes("RGB", (self.w, self.h), self.fb.read(components=3, alignment=1)).transpose(Image.FLIP_TOP_BOTTOM)


def load_obj(path):
    """-> {material: (n, 8) array} in Unity coordinates (x flipped back, winding reversed, as Unity's importer does)."""
    v, t, n, out, cur = [], [], [], {}, None
    for line in open(path):
        k = line.split()
        if not k: continue
        if k[0] == "v": v.append((-float(k[1]), float(k[2]), float(k[3])))
        elif k[0] == "vt": t.append((float(k[1]), float(k[2])))
        elif k[0] == "vn": n.append((-float(k[1]), float(k[2]), float(k[3])))
        elif k[0] == "usemtl": cur = out.setdefault(k[1], [])
        elif k[0] == "f":
            q = [x.split("/") for x in k[1:]]
            row = [v[int(a[0]) - 1] + (n[int(a[2]) - 1] if len(a) > 2 and a[2] else (0, 1, 0)) + (t[int(a[1]) - 1] if len(a) > 1 and a[1] else (0, 0)) for a in q]
            for i in range(1, len(row) - 1):
                cur.extend((row[0], row[i], row[i + 1]))      # after the x flip this is clockwise in Unity = counter-clockwise once z is mirrored for GL
    return {m: np.array(a, "f4") for m, a in out.items() if a}


def moved(a, x, y, z, rot):
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    b = a.copy()
    b[:, 0], b[:, 2] = a[:, 0] * c + a[:, 2] * s + x, -a[:, 0] * s + a[:, 2] * c + z
    b[:, 1] = a[:, 1] + y
    b[:, 3], b[:, 5] = a[:, 3] * c + a[:, 5] * s, -a[:, 3] * s + a[:, 5] * c
    return b
