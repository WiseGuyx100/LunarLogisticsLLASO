using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // Gives one robot other colors. The team's textures and materials are never changed: the robot in the scene gets copies of them,
    // in which the purple parts, the light body parts, or both have a new color. Logos, screens, glass and lights keep theirs.
    public class RobotPaint
    {
        static readonly string[] Never = { "logo", "screen", "panel", "glow", "glass", "lens", "decal", "rubber", "metal" };
        const int Largest = 1024;

        readonly string robot;
        readonly Transform root;
        readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        readonly Dictionary<Texture, Texture2D> pictures = new Dictionary<Texture, Texture2D>();
        int seen;

        public RobotPaint(string robot, Transform root)
        {
            this.robot = robot;
            this.root = root;
        }

        public bool Busy { get; private set; }

        // Null is the robot's own color. Works a little in each frame, so the game doesn't stop for it.
        public IEnumerator Apply(Color? purple, Color? body)
        {
            while (Busy) yield return null;
            Busy = true;
            var newCopies = new Dictionary<Material, Material>();
            var newPictures = new Dictionary<Texture, Texture2D>();
            if (purple.HasValue || body.HasValue)
                foreach (Material m in Own())
                {
                    if (m == null || newCopies.ContainsKey(m) || !Allowed(m.name)) continue;
                    Material copy = new Material(m) { name = m.name };          // the robot's other scripts find it by its name
                    Texture map = m.mainTexture;
                    if (map == null) copy.color = Flat(m, purple, body);
                    else
                    {
                        Texture2D picture;
                        if (!newPictures.TryGetValue(map, out picture))
                        {
                            Color32[] p;
                            int w, h;
                            Read(map, out p, out w, out h);
                            yield return null;
                            for (int y = 0; y < h; y += 128)
                            {
                                Recolor(robot, m.name, p, w, h, y, Mathf.Min(h, y + 128), purple, body);
                                yield return null;
                            }
                            picture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = map.name + " (painted)", filterMode = map.filterMode, wrapMode = map.wrapMode };
                            picture.SetPixels32(p);
                            picture.Apply(true, true);
                            newPictures[map] = picture;
                            yield return null;
                        }
                        copy.mainTexture = picture;
                    }
                    newCopies[m] = copy;
                }
            Undo();
            Forget();
            foreach (var c in newCopies) copies[c.Key] = c.Value;
            foreach (var c in newPictures) pictures[c.Key] = c.Value;
            Wear();
            Busy = false;
        }

        // Its own parts, also those that another script hides or adds later. Call this now and then.
        public void Wear()
        {
            if (copies.Count == 0 || root == null) return;
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            if (all.Length == seen) return;
            seen = all.Length;
            foreach (Renderer r in all)
            {
                Material[] own = r.sharedMaterials;
                Material[] painted = System.Array.ConvertAll(own, m => m != null && copies.ContainsKey(m) ? copies[m] : m);
                for (int i = 0; i < own.Length; i++)
                {
                    if (ReferenceEquals(own[i], painted[i])) continue;
                    r.sharedMaterials = painted;
                    break;
                }
            }
        }

        // A part that was made while the robot was painted has the copies from the start: "copies" knows where they came from.
        void Undo()
        {
            if (root != null && copies.Count > 0)
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterials = System.Array.ConvertAll(r.sharedMaterials, Original);
            seen = 0;
        }

        Material Original(Material m)
        {
            foreach (var c in copies) if (ReferenceEquals(c.Value, m)) return c.Key;
            return m;
        }

        void Forget()
        {
            foreach (Material m in copies.Values) Object.Destroy(m);
            foreach (Texture2D t in pictures.Values) Object.Destroy(t);
            copies.Clear();
            pictures.Clear();
        }

        public void Remove() { Forget(); }

        List<Material> Own()
        {
            var all = new List<Material>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials) if (m != null) all.Add(Original(m));
            return all;
        }

        static bool Allowed(string material)
        {
            string low = material.ToLowerInvariant();
            foreach (string n in Never) if (low.Contains(n)) return false;
            return !low.Contains("text");
        }

        static Color Flat(Material m, Color? purple, Color? body)
        {
            Color c = m.color;
            float light;
            if (purple.HasValue && Purple(c.r, c.g, c.b, out light)) return Shade(purple.Value, light, c.a);
            if (body.HasValue && Light(c.r, c.g, c.b, out light)) return Shade(body.Value, light, c.a);
            return c;
        }

        // The textures can't be read directly. The graphics card draws a copy that can.
        static void Read(Texture map, out Color32[] pixels, out int w, out int h)
        {
            float k = Mathf.Min(1f, (float)Largest / Mathf.Max(map.width, map.height));
            w = Mathf.RoundToInt(map.width * k);
            h = Mathf.RoundToInt(map.height * k);
            RenderTexture small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            Graphics.Blit(map, small);
            RenderTexture.active = small;
            Texture2D copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            pixels = copy.GetPixels32();
            Object.Destroy(copy);
        }

        // ---------------------------------------------------------------- the colors

        // Rows "from" to "to" of a picture, whose first row is the bottom one.
        public static void Recolor(string robot, string material, Color32[] p, int w, int h, int from, int to, Color? purple, Color? body)
        {
            bool dark = robot == "Charlie" && material.ToLowerInvariant().Contains("body");        // Charlie's body is black, not white
            for (int y = from; y < to; y++)
            {
                float v = (y + 0.5f) / h;                                       // 0 = bottom, 1 = top
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    if (robot == "Delta" && v < 0.5f) continue;                 // the logo and the little screen
                    if (robot == "Foxtrot" && v < 0.75f && v > 0.5f && u < 0.5f) continue;     // the logo
                    int i = y * w + x;
                    float r = p[i].r / 255f, g = p[i].g / 255f, b = p[i].b / 255f, light;
                    Color to32;
                    if (purple.HasValue && Purple(r, g, b, out light)) to32 = Shade(purple.Value, light, 1f);
                    else if (!body.HasValue) continue;
                    else if (dark) to32 = Shade(body.Value, Mathf.Clamp(Mathf.Max(r, Mathf.Max(g, b)) / 0.125f, 0.4f, 1.3f), 1f);
                    else if (robot == "Foxtrot" && v > 0.75f && u > 0.25f && u < 0.5f) to32 = Shade(body.Value, Mathf.Clamp(Mathf.Max(r, Mathf.Max(g, b)) / 0.21f, 0.3f, 1.3f), 1f);     // the grey plates
                    else if (Light(r, g, b, out light)) to32 = Shade(body.Value, light, 1f);
                    else continue;
                    Color32 c = to32;
                    c.a = p[i].a;
                    p[i] = c;
                }
            }
        }

        // Brand purple in any brightness. "light" is 1 for exactly #8d3adb.
        static bool Purple(float r, float g, float b, out float light)
        {
            float most = Mathf.Max(r, Mathf.Max(g, b)), least = Mathf.Min(r, Mathf.Min(g, b));
            light = most / 0.859f;
            if (most < 0.12f || (most - least) / most < 0.3f || b < most) return false;
            float hue = 240f + 60f * (r - g) / (most - least);
            return hue > 252f && hue < 296f;
        }

        // White and light grey.
        static bool Light(float r, float g, float b, out float light)
        {
            float most = Mathf.Max(r, Mathf.Max(g, b)), least = Mathf.Min(r, Mathf.Min(g, b));
            light = most / 0.94f;
            return most > 0.55f && (most - least) / most < 0.16f;
        }

        static Color Shade(Color c, float light, float a)
        {
            float more = Mathf.Max(0f, light - 1f);         // brighter than the paint itself: towards white
            light = Mathf.Min(1f, light);
            return new Color(Mathf.Clamp01(c.r * light + more * 0.5f), Mathf.Clamp01(c.g * light + more * 0.5f), Mathf.Clamp01(c.b * light + more * 0.5f), a);
        }
    }
}
