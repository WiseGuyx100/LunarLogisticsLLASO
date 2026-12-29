using System.Collections.Generic;
using System.IO;
using System.Text;
using LLASO.PlayMode;
using TMPro;
using UnityEngine;

namespace LLASO.Loading
{
    // Everything the player sees of the rolling racks: the racks, the floor with its rails, the green outline and the scale above
    // the door. Made from plain boxes in the Pixel Packers colors.
    public class RackLook
    {
        public class Parts { public GameObject middle, straps; public TMP_Text tag; public Bolts bolts; public readonly List<Door> doors = new List<Door>(); }
        public class Door { public int cell; public Transform hinge; public float way; }        // way: 1 or -1, to which side it swings open

        static readonly Color Purple = new Color32(141, 58, 219, 255), Green = new Color32(10, 214, 0, 255), Black = new Color32(14, 12, 24, 255),
            Metal = new Color32(150, 156, 172, 255), Panel = new Color32(206, 208, 210, 255), Floor = new Color32(74, 78, 90, 255), Yellow = new Color32(255, 200, 20, 255), Red = new Color32(255, 60, 60, 255), Orange = new Color32(255, 120, 20, 255);

        readonly TMP_FontAsset font;
        readonly Material source;
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        // "source" is any material the scene can draw, the colors are made from it.
        public RackLook(Material source, TMP_FontAsset font)
        {
            this.source = source;
            this.font = font;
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

        public void Remove()
        {
            foreach (Material m in materials.Values) PlayLook.Discard(m);
            if (doorPaint != null) PlayLook.Discard(doorPaint);
            if (doorPicture != null) PlayLook.Discard(doorPicture);
            if (doorModels != null) foreach (DoorModel m in doorModels.Values) PlayLook.Discard(m.mesh);
        }

        GameObject Box(Transform parent, string name, Vector3 middle, Vector3 size, Material material, bool solid = false)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            if (!solid)
            {
                Collider c = g.GetComponent<Collider>();
                c.enabled = false;                  // Destroy only happens at the end of the frame
                PlayLook.Discard(c);
            }
            g.transform.SetParent(parent, false);
            g.transform.localPosition = middle;
            g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = material;
            return g;
        }

        // "turn" looks at the text from the reader's side.
        TextMeshPro Text(Transform parent, string name, Vector3 place, Quaternion turn, Vector2 size, Color color)
        {
            TextMeshPro t = new GameObject(name).AddComponent<TextMeshPro>();
            t.transform.SetParent(parent, false);
            t.transform.localPosition = place;
            t.transform.localRotation = turn;
            t.rectTransform.sizeDelta = size;
            if (font != null) t.font = font;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.1f;
            t.fontSizeMax = 10f;
            return t;
        }

        static GameObject Group(Transform parent, string name)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g;
        }

        // The locker door: a friend's model, stretched to three sizes (tools: lockerparts.py). Made once, shared by all racks.
        class DoorModel { public Mesh mesh; public string[] parts; }
        Dictionary<string, DoorModel> doorModels;
        Material doorPaint;
        Texture2D doorPicture;

        Material DoorPaint()
        {
            if (doorPaint != null) return doorPaint;
            doorPaint = new Material(source) { name = "Locker Door" };
            foreach (string c in new[] { "_BaseColor", "_Color" }) if (doorPaint.HasProperty(c)) doorPaint.SetColor(c, Color.white);
            if (doorPaint.HasProperty("_Metallic")) doorPaint.SetFloat("_Metallic", 0f);
            TextAsset file = Resources.Load<TextAsset>("LockerDoorImage");
            if (file == null) return doorPaint;
            doorPicture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Locker Door" };
            if (!doorPicture.LoadImage(file.bytes)) return doorPaint;
            doorPicture.filterMode = FilterMode.Point;
            doorPaint.mainTexture = doorPicture;
            if (doorPaint.HasProperty("_BaseMap")) doorPaint.SetTexture("_BaseMap", doorPicture);
            return doorPaint;
        }

        DoorModel ModelOf(string name)
        {
            if (doorModels == null) ReadDoors();
            DoorModel m;
            return doorModels.TryGetValue(name, out m) ? m : null;
        }

        void ReadDoors()
        {
            doorModels = new Dictionary<string, DoorModel>();
            TextAsset file = Resources.Load<TextAsset>("LockerParts");
            if (file == null) { Debug.LogError("Rolling racks: LLASO_Loading/Resources/LockerParts.bytes is missing, so the lockers have no doors."); return; }
            using (BinaryReader r = new BinaryReader(new MemoryStream(file.bytes), Encoding.ASCII))
            {
                r.ReadBytes(4);
                for (int left = r.ReadInt32(); left > 0; left--)
                {
                    string name = Name(r);
                    int n = r.ReadInt32();
                    Mesh mesh = new Mesh { name = "Locker Door " + name };
                    mesh.vertices = Threes(r, n);
                    mesh.normals = Threes(r, n);
                    var uv = new Vector2[n];
                    for (int i = 0; i < n; i++) { float u = r.ReadSingle(), v = r.ReadSingle(); uv[i] = new Vector2(u, v); }
                    mesh.uv = uv;
                    DoorModel model = new DoorModel { mesh = mesh, parts = new string[r.ReadInt32()] };
                    mesh.subMeshCount = model.parts.Length;
                    for (int s = 0; s < model.parts.Length; s++)
                    {
                        model.parts[s] = Name(r);
                        var triangles = new int[r.ReadInt32()];
                        for (int i = 0; i < triangles.Length; i++) triangles[i] = r.ReadUInt16();
                        mesh.SetTriangles(triangles, s);
                    }
                    mesh.RecalculateBounds();
                    doorModels[name] = model;
                }
            }
        }

        static string Name(BinaryReader r) { return Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); }

        static Vector3[] Threes(BinaryReader r, int n)
        {
            var all = new Vector3[n];
            for (int i = 0; i < n; i++) { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); all[i] = new Vector3(x, y, z); }
            return all;
        }

        const float DoorFront = 0.441f;                                 // between the cargo and the front of the posts

        // "middle" and "width" of the door in the rack's space. The hinge is on its right for the reader (-x), or on the left with way -1.
        void AddDoor(Parts parts, Transform rack, int cell, string name, Vector3 middle, float width, float way, Color32 accent)
        {
            DoorModel model = ModelOf(name);
            if (model == null) return;
            Transform hinge = Group(rack, "Door " + (cell + 1)).transform;
            hinge.localPosition = middle - new Vector3(way * width * 0.5f, 0f, 0f);
            GameObject g = Group(hinge, "Locker Door");
            g.transform.localPosition = new Vector3(way * width * 0.5f, 0f, 0f);
            g.AddComponent<MeshFilter>().sharedMesh = model.mesh;
            var used = new Material[model.parts.Length];
            for (int i = 0; i < used.Length; i++) used[i] = model.parts[i] == "plate" ? DoorPaint() : model.parts[i] == "handle" ? Of(accent, 0.25f) : Of(Metal);
            g.AddComponent<MeshRenderer>().sharedMaterials = used;
            parts.doors.Add(new Door { cell = cell, hinge = hinge, way = way });
        }

        // The walls of the lockers, their doors, the name on both sides, and the sockets of the EXPRESS rack.
        void Lockers(Parts parts, Transform rack, RackKind kind)
        {
            Material wall = Of(Panel), accent = Of(kind.accent, 0.3f);
            const float low = CargoRack.FirstShelf, high = CargoRack.Height - 0.03f, tall = high - low, middle = (low + high) * 0.5f;
            for (int x = -1; x <= 1; x += 2)
            {
                Box(rack, "Side", new Vector3(x * 0.525f, middle, 0f), new Vector3(0.006f, tall, 0.85f), wall);
                Box(rack, "Stripe", new Vector3(x * 0.529f, 1.42f, 0f), new Vector3(0.004f, 0.2f, 0.848f), accent);
                Text(rack, "Name", new Vector3(x * 0.5325f, 1.42f, 0f), Quaternion.Euler(0f, x * -90f, 0f), new Vector2(0.78f, 0.13f), Color.white).text = kind.name;
            }
            Box(rack, "Back", new Vector3(0f, middle, -0.429f), new Vector3(1.05f, tall, 0.006f), wall);
            Box(rack, "Lid", new Vector3(0f, CargoRack.Height - 0.02f, 0f), new Vector3(1.05f, 0.012f, 0.85f), wall);
            for (int bay = 0; bay < CargoRack.Bays; bay++)
            {
                RackCell[] cells = System.Array.FindAll(kind.cells, c => c.bay == bay);
                Vector3 room = CargoRack.Shelf, at = new Vector3(0f, CargoRack.FloorOf(bay) + room.y * 0.5f, 0f);
                if (cells.Length > 1) Box(rack, "Wall", at, new Vector3(RackKind.Wall - 0.004f, room.y, room.z), wall);
                if (cells.Length > 2) Box(rack, "Wall", at, new Vector3(room.x, RackKind.Wall - 0.004f, room.z), wall);
            }
            for (int i = 0; i < kind.cells.Length; i++)
            {
                RackCell c = kind.cells[i];
                if (!c.door) continue;
                Vector3 at = c.Middle;
                at.z = DoorFront;
                if (c.size.x < 0.6f) AddDoor(parts, rack, i, c.size.y < 0.4f ? "Single" : "Double", at, 0.504f, 1f, kind.accent);
                else for (int x = -1; x <= 1; x += 2) AddDoor(parts, rack, i, x < 0 ? "Right" : "Left", at + new Vector3(x * 0.26f, 0f, 0f), 0.516f, -x, kind.accent);
            }
            if (!kind.power) return;
            float y = CargoRack.FloorOf(0) + 0.42f;
            Box(rack, "Power", new Vector3(0f, y, -0.422f), new Vector3(0.9f, 0.1f, 0.006f), Of(Black));
            foreach (float x in new[] { -0.26f, 0.26f })
            {
                Box(rack, "Socket", new Vector3(x, y, -0.418f), new Vector3(0.09f, 0.05f, 0.006f), Of(Metal));
                Box(rack, "Power Light", new Vector3(x + 0.09f, y, -0.418f), new Vector3(0.02f, 0.02f, 0.006f), Of(Green, 2f));
            }
        }

        public Parts Rack(Transform rack, RackKind kind)
        {
            const float w = CargoRack.Width, d = CargoRack.Depth, h = CargoRack.Height, post = 0.025f;
            Parts parts = new Parts();
            Material purple = Of(Purple), metal = Of(Metal), black = Of(Black);
            for (int x = -1; x <= 1; x += 2)
            {
                float px = x * (w - post) * 0.5f;
                for (int z = -1; z <= 1; z += 2)
                {
                    float pz = z * (d - post) * 0.5f;
                    Box(rack, "Post", new Vector3(px, h * 0.5f + 0.035f, pz), new Vector3(post, h - 0.07f, post), purple);
                    Box(rack, "Wheel", new Vector3(px - x * 0.05f, 0.035f, pz - z * 0.08f), new Vector3(0.035f, 0.07f, 0.07f), black);
                }
                Box(rack, "Push Bar", new Vector3(px, 1.02f, 0f), new Vector3(0.022f, 0.035f, d - 2f * post), Of(Green, 0.6f));
                Box(rack, "Top", new Vector3(px, h - 0.0125f, 0f), new Vector3(post, post, d - 2f * post), purple);
            }
            for (int z = -1; z <= 1; z += 2)
                Box(rack, "Top", new Vector3(0f, h - 0.0125f, z * (d - post) * 0.5f), new Vector3(w - 2f * post, post, post), purple);
            for (int i = 0; i < CargoRack.Bays; i++)
            {
                float y = CargoRack.FirstShelf + i * (CargoRack.Clear + CargoRack.Board) - CargoRack.Board * 0.5f;
                GameObject shelf = Group(rack, "Shelf " + (i + 1));
                Box(shelf.transform, "Board", new Vector3(0f, y, 0f), new Vector3(w - 0.004f, CargoRack.Board, d - 0.03f), metal);
                Box(shelf.transform, "Edge", new Vector3(0f, y, d * 0.5f - 0.0125f), new Vector3(w - 2f * post, CargoRack.Board + 0.004f, 0.022f), purple);
                if (i == 1 && kind.folds) parts.middle = shelf;
            }
            bool lockers = kind != RackKind.All[RackKind.Platform];
            if (lockers) Lockers(parts, rack, kind);

            parts.bolts = BoltsOf(rack);
            parts.straps = Group(rack, "Straps");
            Transform s = parts.straps.transform;
            Material orange = Of(Orange, 0.25f);
            float front = d * 0.5f + (lockers ? 0.02f : 0.008f);            // the tag hangs in front of the handles
            if (!lockers) foreach (float x in new[] { -0.36f, 0f, 0.36f }) Box(s, "Strap", new Vector3(x, h * 0.5f + 0.03f, front), new Vector3(0.03f, h - 0.1f, 0.005f), orange);
            // An open bay has straps, a locker has its door.
            foreach (float y in !lockers ? new[] { 0.38f, 0.95f, 1.5f } : kind.cells[0].door ? new float[0] : new[] { 0.25f, 0.5f }) Box(s, "Strap", new Vector3(0f, y, front + 0.004f), new Vector3(w, 0.03f, 0.005f), orange);
            Box(s, "Tag", new Vector3(0f, 1.5f, front + 0.012f), new Vector3(0.62f, 0.24f, 0.01f), black);
            Box(s, "Tag Rim", new Vector3(0f, 1.5f, front + 0.008f), new Vector3(0.65f, 0.27f, 0.008f), purple);
            parts.tag = Text(s, "Tag Text", new Vector3(0f, 1.5f, front + 0.0185f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.58f, 0.21f), Color.white);
            return parts;
        }

        // What holds a rack in the container: four bolts that go down onto the floor's rails, and a light on every side.
        public class Bolts
        {
            public GameObject root;
            public Transform[] bolts = new Transform[4];
            public MeshRenderer[] lights = new MeshRenderer[4];
            public Material open, shut;
            const float High = 0.072f, Low = 0.028f;

            // "down" goes from 0 to 1.
            public void Set(bool shown, float down)
            {
                if (root.activeSelf != shown) root.SetActive(shown);
                if (!shown) return;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = bolts[i].localPosition;
                    p.y = Mathf.Lerp(High, Low, down);
                    bolts[i].localPosition = p;
                    lights[i].sharedMaterial = down >= 1f ? shut : open;
                }
            }
        }

        Bolts BoltsOf(Transform rack)
        {
            Bolts b = new Bolts { root = Group(rack, "Bolts"), open = Of(Red, 1.5f), shut = Of(Green, 1.5f) };
            for (int i = 0; i < 4; i++)
            {
                float way = (i & 1) * 2 - 1;
                b.bolts[i] = Box(b.root.transform, "Bolt", new Vector3(way * 0.3f, 0.07f, ((i & 2) - 1) * 0.36f), new Vector3(0.12f, 0.05f, 0.08f), Of(Purple)).transform;
                bool side = i > 1;
                b.lights[i] = Box(b.root.transform, "Bolt Light", side ? new Vector3(way * 0.5505f, 1.7875f, 0f) : new Vector3(0f, 1.7875f, way * 0.4505f), side ? new Vector3(0.003f, 0.018f, 0.3f) : new Vector3(0.3f, 0.018f, 0.003f), b.open).GetComponent<MeshRenderer>();
            }
            b.root.SetActive(false);
            return b;
        }

        // The two runners under the ceiling for Golf's bridge.
        public void Runners(Transform grid)
        {
            Transform g = Group(grid, "Golf's Runners (made in Play)").transform;
            foreach (float x in new[] { -1.11f, 1.075f })
            {
                float out_ = Mathf.Sign(x);
                Box(g, "Runner", new Vector3(x, 2.12f, 0f), new Vector3(0.09f, 0.036f, 12.08f), Of(Metal));
                Box(g, "Runner Edge", new Vector3(x - out_ * 0.047f, 2.12f, 0f), new Vector3(0.004f, 0.04f, 12.08f), Of(Purple, 0.3f));
                foreach (float z in new[] { -6.0f, 6.0f }) Box(g, "Stop", new Vector3(x, 2.17f, z), new Vector3(0.07f, 0.06f, 0.05f), Of(Green, 0.4f));
            }
        }

        // Four legs that slide out to the front and the back and push the rack up, high and wide enough for Echo to drive under it.
        public class Legs
        {
            public GameObject root;
            public Transform[] arms = new Transform[4], posts = new Transform[4], feet = new Transform[4];
            public const float Out = 1.03f, Thick = 0.05f;             // from the middle of the rack to the middle of a leg

            public void Set(float reach, float up)
            {
                bool on = reach > 0.001f;
                if (root.activeSelf != on) root.SetActive(on);
                if (!on) return;
                const float inside = 0.2f, high = 0.045f;
                float end = Mathf.Lerp(CargoRack.Depth * 0.5f - Thick, Out, reach);
                for (int i = 0; i < 4; i++)
                {
                    float x = ((i & 1) * 2 - 1) * (CargoRack.Width * 0.5f - 0.09f), z = (i & 2) - 1;
                    arms[i].localPosition = new Vector3(x, high, z * (inside + end) * 0.5f);
                    arms[i].localScale = new Vector3(0.04f, 0.035f, end - inside);
                    float top = high + 0.03f, low = 0.02f - up;
                    posts[i].localPosition = new Vector3(x, (top + low) * 0.5f, z * end);
                    posts[i].localScale = new Vector3(Thick, top - low, Thick);
                    feet[i].localPosition = new Vector3(x, 0.01f - up, z * end);
                }
            }
        }

        public Legs LongLegs(Transform rack)
        {
            Legs l = new Legs { root = Group(rack, "Long Legs") };
            for (int i = 0; i < 4; i++)
            {
                l.arms[i] = Box(l.root.transform, "Arm", Vector3.zero, Vector3.one, Of(Metal)).transform;
                l.posts[i] = Box(l.root.transform, "Leg", Vector3.zero, Vector3.one, Of(Purple)).transform;
                l.feet[i] = Box(l.root.transform, "Foot", Vector3.zero, new Vector3(0.1f, 0.02f, 0.1f), Of(Green, 0.6f)).transform;
            }
            l.root.SetActive(false);
            return l;
        }

        // The floor in the container and the rails, in the space of the CargoGrid.
        public void Ground(Transform grid)
        {
            Transform g = Group(grid, "Rolling Rack Rails (made in Play)").transform;
            Box(g, "Deck", new Vector3(-0.03f, Rails.Deck - 0.03f, 0f), new Vector3(2.24f, 0.06f, 12.12f), Of(Floor), true);
            Box(g, "Sill", new Vector3(1.30f, Rails.Deck - 0.03f, 0f), new Vector3(0.44f, 0.06f, 1.62f), Of(Floor), true);
            Material yellow = Of(Yellow, 0.2f), purple = Of(Purple, 0.3f);
            float top = Rails.Deck + 0.002f, low = Rails.Hall + 0.006f;
            foreach (float lane in new[] { Rails.BackX, Rails.FrontX })
                foreach (float side in new[] { -0.36f, 0.36f })
                    Box(g, "Rail", new Vector3(lane + side, top, 0f), new Vector3(0.03f, 0.006f, 12f), yellow);
            foreach (float z in new[] { -0.47f, 0.47f }) Box(g, "Rail", new Vector3(0.12f, top + 0.001f, z), new Vector3(2.4f, 0.006f, 0.03f), yellow);
            for (int spot = -1; spot <= 1; spot += 2)
            {
                foreach (float x in new[] { -0.52f, 0.52f }) Box(g, "Spot", new Vector3(Rails.SpotX + x, low, spot * Rails.SpotZ), new Vector3(0.04f, 0.006f, 1.24f), purple);
                foreach (float z in new[] { -0.6f, 0.6f }) Box(g, "Spot", new Vector3(Rails.SpotX, low, spot * Rails.SpotZ + z), new Vector3(1.0f, 0.006f, 0.04f), purple);
            }
        }

        // Twelve thin green edges. Show() moves them around a place.
        public class Outline
        {
            public GameObject root;
            public Transform[] edges;

            public void Show(Transform parent, Bounds b)
            {
                root.SetActive(true);
                root.transform.SetParent(parent, false);
                Vector3 e = b.extents;
                const float thin = 0.014f;
                for (int i = 0; i < 12; i++)
                {
                    int axis = i / 4;
                    float p = (i & 1) * 2 - 1, q = (i & 2) - 1;
                    edges[i].localPosition = b.center + (axis == 0 ? new Vector3(0f, p * e.y, q * e.z) : axis == 1 ? new Vector3(p * e.x, 0f, q * e.z) : new Vector3(p * e.x, q * e.y, 0f));
                    edges[i].localScale = axis == 0 ? new Vector3(b.size.x, thin, thin) : axis == 1 ? new Vector3(thin, b.size.y, thin) : new Vector3(thin, thin, b.size.z);
                }
            }

            public void Hide() { root.SetActive(false); }
        }

        public Outline Ghost(Transform parent)
        {
            Outline o = new Outline { root = Group(parent, "Outline"), edges = new Transform[12] };
            for (int i = 0; i < 12; i++) o.edges[i] = Box(o.root.transform, "Edge", Vector3.zero, Vector3.one, Of(Green, 2f)).transform;
            o.Hide();
            return o;
        }

        // The scale above the door: the beam tips to the heavy side.
        public class Scale
        {
            public Transform beam;
            public TMP_Text left, right, says, room;
        }

        public Scale Balance(Transform grid)
        {
            Transform g = Group(grid, "Balance Scale (made in Play)").transform;
            g.localPosition = new Vector3(1.31f, 2.19f, 0f);
            g.localRotation = Quaternion.Euler(0f, 90f, 0f);                   // +z out of the door, so left for the reader is +x here
            Scale s = new Scale();
            Box(g, "Rim", new Vector3(0f, 0f, -0.012f), new Vector3(2.04f, 0.44f, 0.03f), Of(Purple, 0.3f));
            Box(g, "Panel", Vector3.zero, new Vector3(2f, 0.40f, 0.03f), Of(Black));
            Quaternion reader = Quaternion.Euler(0f, 180f, 0f);
            s.left = Text(g, "Left", new Vector3(0.72f, 0.04f, 0.02f), reader, new Vector2(0.5f, 0.27f), Color.white);
            s.right = Text(g, "Right", new Vector3(-0.72f, 0.04f, 0.02f), reader, new Vector2(0.5f, 0.27f), Color.white);
            s.says = Text(g, "Says", new Vector3(0f, -0.075f, 0.02f), reader, new Vector2(0.9f, 0.09f), Color.white);
            s.room = Text(g, "Room", new Vector3(0f, -0.155f, 0.02f), reader, new Vector2(1.9f, 0.075f), Color.white);
            s.beam = Group(g, "Beam").transform;
            s.beam.localPosition = new Vector3(0f, 0.095f, 0.024f);
            Box(s.beam, "Bar", Vector3.zero, new Vector3(0.8f, 0.022f, 0.012f), Of(Green, 1.2f));
            for (int k = -1; k <= 1; k += 2) Box(s.beam, "Pan", new Vector3(k * 0.38f, -0.03f, 0f), new Vector3(0.14f, 0.03f, 0.012f), Of(Green, 1.2f));
            Box(g, "Foot", new Vector3(0f, 0.05f, 0.02f), new Vector3(0.03f, 0.09f, 0.01f), Of(Metal));
            return s;
        }
    }
}
