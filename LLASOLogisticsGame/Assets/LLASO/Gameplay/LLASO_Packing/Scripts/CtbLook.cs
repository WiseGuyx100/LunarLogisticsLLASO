using System.Collections.Generic;
using LLASO.Orders;
using TMPro;
using UnityEngine;

namespace LLASO.Packing
{
    // How the bags look. Closed: the team's own CTB model with the rim and labels in the color of what is in it. Open: made here from plain boxes in
    // the same materials, because the team's models are solid.
    public class CtbLook
    {
        const float PlateGlow = 0.35f;              // still easy to read in the dark
        const float RimGlow = 1.6f;                 // the same as in CargoBoxMaker

        readonly TMP_FontAsset font;
        readonly GameObject[] models;               // one per size, from Prefabs/CargoBoxes
        readonly Material body, liner;
        readonly Dictionary<CargoKind, Material> rims = new Dictionary<CargoKind, Material>(), plates = new Dictionary<CargoKind, Material>();
        readonly Material rimSource;
        Material clip, clipBack;                    // the latches
        readonly List<Material> own = new List<Material>();

        public CtbLook(GameObject[] models, TMP_FontAsset font)
        {
            this.font = font;
            this.models = models;
            foreach (GameObject model in models)
            {
                if (model == null) continue;
                foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
                    if (IsRim(r)) rimSource = r.sharedMaterial;
                    else body = r.sharedMaterial;
                if (body != null && rimSource != null) break;
            }
            if (body == null || rimSource == null)          // the team's prefabs aren't there: Unity's own material still works
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Material plain = cube.GetComponent<MeshRenderer>().sharedMaterial;
                Object.Destroy(cube);
                body = Copy(plain, new Color(0.30f, 0.33f, 0.37f), 0f);
                rimSource = plain;
            }
            liner = Copy(body, new Color(0.62f, 0.6f, 0.72f), 0f);
            if (liner.HasProperty("_Metallic")) liner.SetFloat("_Metallic", 0f);
            if (liner.HasProperty("_Smoothness")) liner.SetFloat("_Smoothness", 0.1f);
        }

        // The rim is a child called Rim with a material called Rim_FOOD and so on.
        static bool IsRim(Renderer r)
        {
            return r.name.StartsWith("Rim") || (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Rim"));
        }

        Material Rim(CargoKind cargo)
        {
            Material m;
            if (!rims.TryGetValue(cargo, out m)) rims[cargo] = m = Copy(rimSource, cargo.color, RimGlow);
            return m;
        }

        Material Plate(CargoKind cargo)
        {
            Material m;
            if (!plates.TryGetValue(cargo, out m)) plates[cargo] = m = Copy(rimSource, cargo.color, PlateGlow);
            return m;
        }

        Material Copy(Material source, Color color, float glow)
        {
            Material m = new Material(source);
            own.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (!m.HasProperty("_EmissionColor")) return m;
            if (glow > 0f) m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(color.r * glow, color.g * glow, color.b * glow, 1f));
            return m;
        }

        // Only the pictures are taken from the prefab. Its ItemInfo and collider stay out of the game.
        // "inside" is only for an Adaptive one: its shape follows what is in it.
        public GameObject Closed(CtbKind kind, CargoKind cargo, int day, Transform parent, List<Spot> inside = null)
        {
            GameObject g = new GameObject("Closed");
            g.transform.SetParent(parent, false);
            AddLabels(g.transform, kind.size, cargo, day);
            if (kind.adaptive) { Shape(g.transform, kind.size, cargo, inside); return g; }
            GameObject model = models[kind.id];
            Transform holder = g.transform;
            CtbKind like = model == null && kind.like != null ? CtbKinds.Named(kind.like) : null;
            if (like != null && models[like.id] != null)            // a size without a model of its own: the other one, made to fit
            {
                model = models[like.id];
                holder = new GameObject("Fitted").transform;
                holder.SetParent(g.transform, false);
                holder.localScale = new Vector3(kind.size.x / like.size.x, kind.size.y / like.size.y, kind.size.z / like.size.z);
            }
            if (model == null)
            {
                Vector3 s = kind.size;
                Box(g.transform, "Body", Vector3.zero, s - Vector3.one * 0.012f, body);
                foreach (int side in new[] { -1, 1 })
                    Box(g.transform, "Rim", new Vector3(side * s.x * 0.36f, 0f, 0f), new Vector3(0.03f, s.y, s.z), Rim(cargo));
                return g;
            }
            Transform root = model.transform;
            foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                GameObject part = new GameObject(r.name);
                part.transform.SetParent(holder, false);
                if (r.transform != root)
                {
                    part.transform.localPosition = r.transform.localPosition;
                    part.transform.localRotation = r.transform.localRotation;
                    part.transform.localScale = r.transform.localScale;
                }
                part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = IsRim(r) ? Rim(cargo) : r.sharedMaterial;
            }
            return g;
        }

        // An Adaptive one has no model. It is a body with a thick pad on every side, where the labels and latches are, and a bump
        // wherever something in it sticks out into a corner. So no two of them look the same.
        const float Pad = 0.8f;

        void Shape(Transform t, Vector3 s, CargoKind cargo, List<Spot> inside)
        {
            Box(t, "Body", Vector3.zero, new Vector3(s.x, s.y * Pad, s.z * Pad) - Vector3.one * 0.008f, body);
            Box(t, "Body", Vector3.zero, new Vector3(s.x * Pad, s.y, s.z * Pad) - Vector3.one * 0.008f, body);
            Box(t, "Body", Vector3.zero, new Vector3(s.x * Pad, s.y * Pad, s.z) - Vector3.one * 0.008f, body);
            foreach (int side in new[] { -1, 1 })
            {
                Box(t, "Rim", new Vector3(side * s.x * 0.36f, 0f, 0f), new Vector3(0.028f, s.y, s.z * Pad + 0.004f), Rim(cargo));
                Box(t, "Rim", new Vector3(side * s.x * 0.36f, 0f, 0f), new Vector3(0.028f, s.y * Pad + 0.004f, s.z), Rim(cargo));
            }
            if (inside == null) return;
            const float skin = 0.022f;
            Vector3 h = s * 0.5f, edge = h * Pad;
            for (int corner = 0; corner < 12; corner++)                 // the twelve edges between two pads
            {
                int along = corner / 4, a = (along + 1) % 3, b = (along + 2) % 3;
                float sa = corner % 2 * 2 - 1, sb = corner / 2 % 2 * 2 - 1;
                foreach (Spot spot in inside)
                {
                    Vector3 middle = spot.Middle - h, half = spot.size * 0.5f + Vector3.one * skin, low = middle - half, high = middle + half;
                    if (sa > 0f ? high[a] <= edge[a] : low[a] >= -edge[a]) continue;
                    if (sb > 0f ? high[b] <= edge[b] : low[b] >= -edge[b]) continue;
                    low = Vector3.Max(low, -h + Vector3.one * 0.006f);
                    high = Vector3.Min(high, h - Vector3.one * 0.006f);
                    Box(t, "Bump", (low + high) * 0.5f, high - low, body);
                }
            }
        }

        const string Latch = "Latch ";

        // Two on the front, above the label, and on the big ones two on the back as well. All of them are open, so they can't be seen.
        public void AddLatches(Transform parent, CtbKind kind)
        {
            if (clip == null)
            {
                clip = Copy(rimSource, new Color32(10, 214, 0, 255), 0.6f);
                clipBack = Copy(rimSource, new Color32(14, 12, 24, 255), 0f);
            }
            Vector3 h = kind.size * 0.5f;
            float high = Mathf.Min(0.075f, h.y * 0.36f);                        // the label leaves the upper quarter free
            for (int i = 0; i < BravoStation.Latches(kind); i++)
            {
                Transform t = new GameObject(Latch + (i + 1)).transform;
                t.SetParent(parent, false);
                float face = i < 2 ? 1f : -1f;
                t.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * h.x * 0.45f, h.y * 0.75f, face * h.z);
                Box(t, "Back", Vector3.zero, new Vector3(high * 1.5f, high, 0.008f), clipBack);
                Box(t, "Clip", new Vector3(0f, 0f, face * 0.002f), new Vector3(high * 1.05f, high * 0.55f, 0.008f), clip);
                t.gameObject.SetActive(false);
            }
        }

        // Also for a copy of a closed CTB.
        public static void ShowLatches(Transform closed, int locked)
        {
            foreach (Transform t in closed)
            {
                int n;
                if (t.name.StartsWith(Latch) && int.TryParse(t.name.Substring(Latch.Length), out n)) t.gameObject.SetActive(n <= locked);
            }
        }

        // A plate in the CTB's color on the top and on all four sides, so it can be read however the CTBs are stacked:
        // what is in it, and the day below that.
        void AddLabels(Transform parent, Vector3 s, CargoKind cargo, int day)
        {
            Vector3 h = s * 0.5f;
            Vector2 wide = new Vector2(s.x * 0.62f, s.y * 0.5f), narrow = new Vector2(s.z * 0.66f, s.y * 0.5f), top = new Vector2(s.x * 0.62f, s.z * 0.55f);
            Label(parent, cargo, day, new Vector3(0f, 0f, h.z), Quaternion.LookRotation(Vector3.back, Vector3.up), wide);
            Label(parent, cargo, day, new Vector3(0f, 0f, -h.z), Quaternion.LookRotation(Vector3.forward, Vector3.up), wide);
            Label(parent, cargo, day, new Vector3(h.x, 0f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up), narrow);
            Label(parent, cargo, day, new Vector3(-h.x, 0f, 0f), Quaternion.LookRotation(Vector3.right, Vector3.up), narrow);
            Label(parent, cargo, day, new Vector3(0f, h.y, 0f), Quaternion.LookRotation(Vector3.down, Vector3.back), top);
        }

        // "turn" looks into the CTB.
        void Label(Transform parent, CargoKind cargo, int day, Vector3 place, Quaternion turn, Vector2 size)
        {
            Transform label = new GameObject("Label").transform;
            label.SetParent(parent, false);
            label.localPosition = place;
            label.localRotation = turn;
            Box(label, "Plate", Vector3.zero, new Vector3(size.x, size.y, 0.005f), Plate(cargo));

            TextMeshPro t = new GameObject("Text").AddComponent<TextMeshPro>();
            t.transform.SetParent(label, false);
            t.transform.localPosition = new Vector3(0f, 0f, -0.0045f);
            t.rectTransform.sizeDelta = size * 0.9f;
            if (font != null) t.font = font;
            t.color = cargo.Ink;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;                      // as big as the plate allows
            t.fontSizeMin = 0.1f;
            t.fontSizeMax = 10f;
            t.text = cargo.name.ToUpper() + "\n<size=75%>DAY " + day + "</size>";
        }

        // The inside is exactly as big as the CTB, the walls stand around it. The front is +Z. The lid hangs on the back, and the
        // upper half of the front folds down, or a player couldn't look into the big ones.
        public GameObject Open(CtbKind kind, CargoKind cargo, Transform parent, float wall, out Transform lid, out Transform front)
        {
            GameObject g = new GameObject("Open");
            Transform t = g.transform;
            t.SetParent(parent, false);
            Material rim = Rim(cargo);
            Vector3 s = kind.size, h = s * 0.5f;
            float w = wall, thin = w * 0.5f, post = 0.03f, edge = 0.022f;

            Shell(t, "Floor", new Vector3(0f, -h.y - thin, 0f), new Vector3(s.x + 2f * w, w, s.z + 2f * w), Vector3.up);
            Vector3 upright = new Vector3(post, s.y - edge - 0.01f, 0.004f), halfFront = new Vector3(s.x, h.y, w);
            front = new GameObject("Front").transform;
            front.SetParent(t, false);
            front.localPosition = new Vector3(0f, 0f, h.z + w);
            Shell(t, "Wall", new Vector3(0f, 0f, -h.z - thin), new Vector3(s.x, s.y, w), Vector3.forward);
            Shell(t, "Wall", new Vector3(0f, -h.y * 0.5f, h.z + thin), halfFront, Vector3.back);
            Shell(front, "Wall", new Vector3(0f, h.y * 0.5f, -thin), halfFront, Vector3.back);
            Box(t, "Rim", new Vector3(0f, h.y - edge * 0.5f, -h.z - thin), new Vector3(s.x - 0.008f, edge, w + 0.008f), rim);
            Box(front, "Rim", new Vector3(0f, h.y - edge * 0.5f, -thin), new Vector3(s.x - 0.008f, edge, w + 0.008f), rim);
            for (int k = -1; k <= 1; k += 2)
            {
                Shell(t, "Side", new Vector3(k * (h.x + thin), 0f, 0f), new Vector3(w, s.y, s.z + 2f * w), Vector3.left * k);
                Box(t, "Rim", new Vector3(k * (h.x + thin), h.y - edge * 0.5f, 0f), new Vector3(w + 0.008f, edge, s.z + 2f * w + 0.008f), rim);
                for (int j = -1; j <= 1; j += 2)
                    Box(t, "Rim", new Vector3(k * (h.x + w - post * 0.5f + 0.003f), -edge * 0.5f, j * (h.z + w + 0.001f)), upright, rim);
            }

            lid = new GameObject("Lid").transform;
            lid.SetParent(t, false);
            lid.localPosition = new Vector3(0f, h.y + thin, -h.z - w);
            Vector3 top = new Vector3(s.x + 2f * w, w, s.z + 2f * w), middle = new Vector3(0f, 0f, top.z * 0.5f);
            Shell(lid, "Top", middle, top, Vector3.down);
            for (int k = -1; k <= 1; k += 2)
            {
                Box(lid, "Rim", middle + new Vector3(k * (top.x - edge) * 0.5f, 0.001f, 0f), new Vector3(edge + 0.004f, w + 0.006f, top.z + 0.004f), rim);
                Box(lid, "Rim", middle + new Vector3(0f, 0.001f, k * (top.z - edge) * 0.5f), new Vector3(top.x - 2f * edge - 0.004f, w + 0.006f, edge + 0.004f), rim);
            }
            return g;
        }

        // A wall with the bag's color outside and light cloth on the inside.
        void Shell(Transform parent, string name, Vector3 middle, Vector3 size, Vector3 inward)
        {
            Box(parent, name, middle, size, body);
            Vector3 flat = new Vector3(Mathf.Abs(inward.x), Mathf.Abs(inward.y), Mathf.Abs(inward.z));
            float thick = Vector3.Dot(size, flat), lining = 0.002f;
            Vector3 cloth = size - flat * (thick - lining) - (Vector3.one - flat) * 0.026f;
            Box(parent, "Lining", middle + inward * (thick * 0.5f - lining * 0.5f + 0.0008f), cloth, liner);
        }

        static void Box(Transform parent, string name, Vector3 middle, Vector3 size, Material material)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Collider c = g.GetComponent<Collider>();
            c.enabled = false;                      // Destroy only happens at the end of the frame
            Object.Destroy(c);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = middle;
            g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        public void Remove()
        {
            foreach (Material m in own) Object.Destroy(m);
        }
    }
}
