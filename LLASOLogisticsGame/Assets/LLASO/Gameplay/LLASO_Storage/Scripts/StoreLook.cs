using System.Collections.Generic;
using LLASO.PlayMode;
using UnityEngine;

namespace LLASO.Storage
{
    // Everything new the player sees in the storage: Bob's control post, the frame for his rack, the slings, and the ring under the hook.
    // Made from plain boxes in the Pixel Packers colors.
    public class StoreLook
    {
        static readonly Color Purple = new Color32(141, 58, 219, 255), Green = new Color32(10, 214, 0, 255), Blue = new Color32(27, 81, 223, 255), Black = new Color32(14, 12, 24, 255),
            Metal = new Color32(150, 156, 172, 255), Red = new Color32(255, 92, 92, 255);

        readonly Material source;
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        public StoreLook(Material source)
        {
            this.source = source;
        }

        Material Of(Color color, float glow = 0f)
        {
            Color key = new Color(color.r, color.g, color.b, glow);
            Material m;
            if (materials.TryGetValue(key, out m)) return m;
            m = new Material(source);
            m.mainTexture = null;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (glow > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(color.r * glow, color.g * glow, color.b * glow, 1f));
            }
            return materials[key] = m;
        }

        public void Remove() { foreach (Material m in materials.Values) PlayLook.Discard(m); }

        static Transform Box(Transform parent, string name, Vector3 middle, Vector3 size, Material material)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Collider c = g.GetComponent<Collider>();
            c.enabled = false;                                  // Destroy only happens at the end of the frame
            PlayLook.Discard(c);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = middle;
            g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = material;
            return g.transform;
        }

        static Transform Group(Transform parent, string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ---- the control post. The player stands at +Z.
        public static readonly Vector3 PostSize = new Vector3(0.74f, 1.14f, 0.5f);
        public const float SignHeight = 1.95f;

        public void Post(Transform post, bool solid)
        {
            Transform t = Group(post, "Control Post");
            Box(t, "Foot", new Vector3(0f, 0.03f, 0f), new Vector3(0.7f, 0.06f, 0.46f), Of(Purple));
            Box(t, "Leg", new Vector3(0f, 0.47f, -0.02f), new Vector3(0.44f, 0.82f, 0.26f), Of(Black));
            for (int s = -1; s <= 1; s += 2) Box(t, "Stripe", new Vector3(s * 0.2f, 0.47f, 0.112f), new Vector3(0.025f, 0.82f, 0.012f), Of(Green, 0.8f));
            Transform top = Group(t, "Top");
            top.localPosition = new Vector3(0f, 0.95f, 0.01f);
            top.localRotation = Quaternion.Euler(24f, 0f, 0f);                      // tilted to the player
            Box(top, "Rim", Vector3.zero, new Vector3(0.74f, 0.07f, 0.46f), Of(Purple));
            Box(top, "Desk", new Vector3(0f, 0.037f, 0f), new Vector3(0.68f, 0.012f, 0.4f), Of(Black));
            Box(top, "Screen Rim", new Vector3(0f, 0.045f, -0.085f), new Vector3(0.36f, 0.014f, 0.2f), Of(Blue, 0.4f));
            Box(top, "Screen", new Vector3(0f, 0.05f, -0.085f), new Vector3(0.33f, 0.014f, 0.17f), Of(Black));
            // a small crane, in pixels
            Material line = Of(Green, 1.2f);
            Box(top, "Pixels", new Vector3(0f, 0.058f, -0.145f), new Vector3(0.24f, 0.004f, 0.014f), line);
            Box(top, "Pixels", new Vector3(-0.05f, 0.058f, -0.115f), new Vector3(0.014f, 0.004f, 0.05f), line);
            Box(top, "Pixels", new Vector3(-0.05f, 0.058f, -0.06f), new Vector3(0.06f, 0.004f, 0.045f), Of(Purple, 1f));
            for (int s = -1; s <= 1; s += 2)
            {
                Box(top, "Stick Foot", new Vector3(s * 0.25f, 0.05f, 0.05f), new Vector3(0.09f, 0.02f, 0.09f), Of(Metal));
                Box(top, "Stick", new Vector3(s * 0.25f, 0.1f, 0.05f), new Vector3(0.022f, 0.1f, 0.022f), Of(Metal));
                Box(top, "Knob", new Vector3(s * 0.25f, 0.16f, 0.05f), new Vector3(0.05f, 0.045f, 0.05f), Of(s < 0 ? Purple : Green, 0.5f));
            }
            for (int i = 0; i < 3; i++) Box(top, "Button", new Vector3((i - 1) * 0.09f, 0.05f, 0.12f), new Vector3(0.05f, 0.022f, 0.05f), Of(i == 0 ? Green : i == 1 ? Blue : Purple, 0.6f));
            if (!solid) return;
            BoxCollider c = post.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, PostSize.y * 0.5f, 0f);
            c.size = PostSize;
        }

        // The frame on the floor where Bob's rolling rack stands.
        public void RackFrame(Transform parent, Vector3 at, Quaternion turn)
        {
            Transform t = Group(parent, "Rack Frame");
            t.SetPositionAndRotation(at, turn);
            const float w = 1.34f, d = 1.14f, thin = 0.05f, up = 0.012f;
            Material m = Of(Green, 0.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(t, "Line", new Vector3(s * (w - thin) * 0.5f, up, 0f), new Vector3(thin, 0.008f, d), m);
                Box(t, "Line", new Vector3(0f, up, s * (d - thin) * 0.5f), new Vector3(w - thin * 2f, 0.008f, thin), m);
            }
        }

        // Two blocks on the rescue pad. A robot stands on them, so Foxtrot's forks fit under it. "top" is how high they reach.
        public void PadBlocks(Transform parent, Vector3 at, Quaternion turn, float top, bool solid)
        {
            Transform t = Group(parent, "Rescue Blocks");
            t.SetPositionAndRotation(new Vector3(at.x, top, at.z), turn);
            float high = LLASO.Robots.Breakdowns.BlockHigh;
            for (int s = -1; s <= 1; s += 2)
            {
                Transform b = Box(t, "Block", new Vector3(s * 0.7f, -high * 0.5f, 0f), new Vector3(0.12f, high, 2.1f), Of(Black));
                Box(t, "Stripe", new Vector3(s * 0.7f, -0.012f, 0f), new Vector3(0.124f, 0.03f, 2.104f), Of(Green, 0.5f));
                if (solid) b.gameObject.AddComponent<BoxCollider>();
            }
        }

        // ---- the slings between Bob's fingers and what he lifts
        public class Slings
        {
            public Transform root;
            public readonly Transform[] ropes = new Transform[4];
            public readonly Transform[] hooks = new Transform[4];

            // "corners" in world space. "out" goes from 0, rolled up, to 1.
            public void Show(Vector3 ring, Quaternion turn, Vector3[] corners, float out_)
            {
                if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
                root.SetPositionAndRotation(ring, turn);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 end = Vector3.Lerp(ring + Vector3.down * 0.1f, corners[i], out_), way = end - ring;
                    ropes[i].position = ring + way * 0.5f;
                    if (way.sqrMagnitude > 0.0001f) ropes[i].rotation = Quaternion.LookRotation(way);
                    ropes[i].localScale = new Vector3(0.018f, 0.018f, way.magnitude);
                    hooks[i].position = end;
                }
            }

            public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }
        }

        public Slings MakeSlings(Transform parent)
        {
            Slings s = new Slings { root = Group(parent, "Slings") };
            Box(s.root, "Ring", new Vector3(0f, 0.03f, 0f), new Vector3(0.13f, 0.09f, 0.13f), Of(Purple, 0.3f));
            for (int i = 0; i < 4; i++)
            {
                s.ropes[i] = Box(s.root, "Rope", Vector3.zero, Vector3.one, Of(Green, 0.3f));
                s.hooks[i] = Box(s.root, "Hook", Vector3.zero, new Vector3(0.05f, 0.05f, 0.05f), Of(Metal));
            }
            s.Hide();
            return s;
        }

        // ---- the square on the floor, straight under the hook
        public class Mark
        {
            public Transform root;
            public Material good, bad;
            public MeshRenderer[] lines;

            public void Show(Vector3 at, Quaternion turn, Vector2 size, bool ok)
            {
                root.gameObject.SetActive(true);
                root.SetPositionAndRotation(at + Vector3.up * 0.03f, turn);
                const float thin = 0.045f;
                for (int i = 0; i < 4; i++)
                {
                    float s = (i & 1) * 2 - 1;
                    lines[i].transform.localPosition = i < 2 ? new Vector3(s * size.x * 0.5f, 0f, 0f) : new Vector3(0f, 0f, s * size.y * 0.5f);
                    lines[i].transform.localScale = i < 2 ? new Vector3(thin, 0.02f, size.y) : new Vector3(size.x, 0.02f, thin);
                    lines[i].sharedMaterial = ok ? good : bad;
                }
            }

            public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }
        }

        // A small purple square on everything he can lift, while the player drives him.
        public Mark MakeSmallMark(Transform parent)
        {
            Mark m = MakeMark(parent);
            m.good = Of(Purple, 2f);
            return m;
        }

        // From the hook straight down, to see where he is.
        public Transform MakePlumb(Transform parent)
        {
            Transform t = Box(parent, "Plumb Line", Vector3.zero, Vector3.one, Of(Green, 1.5f));
            t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.gameObject.SetActive(false);
            return t;
        }

        public Mark MakeMark(Transform parent)
        {
            Mark m = new Mark { root = Group(parent, "Hook Mark"), good = Of(Green, 2f), bad = Of(Red, 1.5f), lines = new MeshRenderer[4] };
            for (int i = 0; i < 4; i++) m.lines[i] = Box(m.root, "Line", Vector3.zero, Vector3.one, m.good).GetComponent<MeshRenderer>();
            m.Hide();
            return m;
        }
    }
}
