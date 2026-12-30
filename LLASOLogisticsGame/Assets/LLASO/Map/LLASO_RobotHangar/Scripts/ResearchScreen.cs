using System;
using System.Collections.Generic;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.RobotHangar
{
    // The upgrade console's screen: a tree with a branch for each robot. Click an upgrade to read about it, and spend points on it.
    // It draws whatever is in ResearchTree. Pictures come from Resources/Research.
    public class ResearchScreen
    {
        const float W = 1920f, H = 1080f, Top = 96f, Edge = 24f;
        const float TrunkY = 122f, HeadY = 144f, Head = 112f, TreeY = 348f, TreeEnd = 818f, InfoY = 846f, InfoHigh = 210f;
        const float Line = 6f, MostTile = 76f, MostStep = 122f;

        static readonly Color Dark = new Color32(16, 13, 30, 255), Off = new Color32(66, 60, 92, 255), Bar = new Color32(12, 10, 24, 235);

        // A line from one upgrade to the next, with a light that runs along it.
        class Way { public Vector2[] at; public RectTransform light; public float shift; }
        class Glow { public RawImage on; public float shift; }

        readonly HangarStations hangar;
        readonly TMP_FontAsset font;
        readonly GameObject root;
        readonly Action close;
        readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        readonly Dictionary<Upgrade, Rect> places = new Dictionary<Upgrade, Rect>();
        readonly List<Way> ways = new List<Way>();
        readonly List<Glow> glows = new List<Glow>();
        GameObject frame, info;
        RectTransform chosenFrame, pop, ring;
        RawImage ringLook;
        TextMeshProUGUI points, loaded;
        Image loadedBar;
        Upgrade chosen;
        string chosenRobot, state;
        float popped;

        public bool IsOpen { get { return root.activeSelf; } }

        public ResearchScreen(Transform parent, TMP_FontAsset font, HangarStations hangar, Action close)
        {
            this.font = font;
            this.hangar = hangar;
            this.close = close;
            root = HangarPanel.NewScreen(parent, "Research Tree (made in Play)", Dark);
        }

        public void Show()
        {
            Draw();
            root.SetActive(true);
        }

        public void Hide()
        {
            Clear();
            root.SetActive(false);
        }

        void Clear()
        {
            if (frame != null)
            {
                frame.SetActive(false);                 // it is only gone at the end of the frame
                UnityEngine.Object.Destroy(frame);
            }
            frame = info = null;
            chosenFrame = pop = ring = null;
            places.Clear();
            ways.Clear();
            glows.Clear();
        }

        // ---------------------------------------------------------------- the whole tree

        void Draw()
        {
            Clear();
            state = State();
            RectTransform f = Look.Place("Frame", root.transform, 0f, 0f, W, H).GetComponent<RectTransform>();
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            frame = f.gameObject;
            Picture("Sky", f, 0f, 0f, W, H, "ui_sky", Color.white);

            float wide = (W - 2f * Edge) / ResearchTree.Branches.Length;
            for (int i = 0; i < ResearchTree.Branches.Length; i++)
                Look.Box("Strip", f, Edge + i * wide + 5f, HeadY - 10f, wide - 10f, TreeEnd - HeadY + 14f, Fade(ResearchTree.Branches[i].color, 0.07f));

            // The trunk: from the points at the top to every robot.
            float middle = W * 0.5f, first = Edge + wide * 0.5f;
            Look.Box("Trunk", f, middle - Line * 0.5f, Top, Line, TrunkY - Top, Look.Purple);
            Look.Box("Trunk", f, first - Line * 0.5f, TrunkY - Line * 0.5f, wide * (ResearchTree.Branches.Length - 1) + Line, Line, Look.Purple);
            chosenFrame = Look.Place("Chosen", f, 0f, 0f, 10f, 10f).GetComponent<RectTransform>();
            Picture("Edge", chosenFrame, 0f, 0f, 10f, 10f, "ui_edge", Color.white);
            for (int i = 0; i < ResearchTree.Branches.Length; i++) DrawBranch(f, ResearchTree.Branches[i], Edge + i * wide, wide);

            DrawTop(f);
            foreach (Way w in ways) w.light = Look.Box("Light", f, 0f, 0f, 8f, 8f, Color.white).rectTransform;
            if (chosen != null || chosenRobot != null) Mark();
            else chosenFrame.gameObject.SetActive(false);
            DrawInfo();
            Refresh();
            Move();
        }

        void DrawTop(Transform f)
        {
            Look.Box("Top", f, 0f, 0f, W, Top, Look.Black);
            Look.Box("Under", f, 0f, Top - 6f, W, 6f, Look.Purple);
            Look.Text("Title", f, font, 36f, 0f, 560f, Top - 6f, "ROBOT RESEARCH", 76f, Color.white);
            Picture("Point", f, 700f, 13f, 64f, 64f, "ui_point", Color.white);
            points = Look.Text("Points", f, font, 780f, 0f, 380f, Top - 6f, "", 72f, Color.white);
            loaded = Look.Text("Loaded", f, font, 1180f, 8f, 460f, 46f, "", 38f, Look.Soft);
            Look.Box("Track", f, 1180f, 58f, 440f, 14f, Look.Dim);
            loadedBar = Look.Box("Bar", f, 1180f, 58f, 0f, 14f, Look.Green);
            HangarPanel.Press(f, font, W - 236f, 14f, 216f, 62f, Look.Purple, "Esc  close", 42f, close);
        }

        void DrawBranch(Transform f, Branch b, float left, float wide)
        {
            float middle = left + wide * 0.5f;
            List<Upgrade> mine = ResearchTree.All.FindAll(u => u.robot == b.robot);
            int done = mine.FindAll(u => hangar.Knows(u.id)).Count;

            // How big everything can be. With many rows or many upgrades next to each other it gets smaller by itself.
            var rows = new List<List<Upgrade>>();
            foreach (Upgrade u in mine)
            {
                int row = ResearchTree.Row(u);
                while (rows.Count <= row) rows.Add(new List<Upgrade>());
                rows[row].Add(u);
            }
            int most = 1;
            foreach (List<Upgrade> r in rows) most = Mathf.Max(most, r.Count);
            float step = Mathf.Min(MostStep, (TreeEnd - TreeY) / Mathf.Max(1, rows.Count));
            float tile = Mathf.Floor(Mathf.Min(MostTile, Mathf.Min(step * 0.62f, wide / most - 14f)));
            for (int r = 0; r < rows.Count; r++)
                for (int k = 0; k < rows[r].Count; k++)
                    places[rows[r][k]] = new Rect(Mathf.Round(left + wide * (k + 0.5f) / rows[r].Count - tile * 0.5f), Mathf.Round(TreeY + r * step), tile, tile);

            // Lines first, so they lie under everything.
            AddWay(f, new[] { new Vector2(W * 0.5f, TrunkY), new Vector2(middle, TrunkY), new Vector2(middle, HeadY) }, Look.Purple, done > 0, true);
            for (int bright = 0; bright < 3; bright++)              // where two lines share a piece, the brightest one is on top
                foreach (Upgrade u in mine)
                {
                    bool has = hangar.Knows(u.id);
                    if (ResearchTree.Row(u) == 0 && bright == (has ? 2 : 1)) Connect(f, new Vector2(middle, TreeY - 24f), places[u], b.color, bright);
                    foreach (string n in u.needs)
                    {
                        Upgrade before = ResearchTree.Of(n);
                        if (before == null || before.robot != b.robot || bright != (has ? 2 : hangar.Knows(n) ? 1 : 0)) continue;
                        Connect(f, new Vector2(places[before].center.x, places[before].yMax), places[u], b.color, bright);
                    }
                }

            Picture("Tile", f, middle - Head * 0.5f, HeadY, Head, Head, "ui_tile", Dark);
            RawImage edge = Picture("Edge", f, middle - Head * 0.5f, HeadY, Head, Head, "ui_edge", b.color);
            Picture("Robot", f, middle - 48f, HeadY + 8f, 96f, 96f, "robot_" + b.robot.ToLowerInvariant(), Color.white);
            Clickable(edge, () => { chosen = null; chosenRobot = b.robot; Choose(); });
            Look.Text("Name", f, font, left, HeadY + Head + 2f, wide, 42f, b.robot, 46f, Color.white, TextAlignmentOptions.Center);
            Look.Text("Done", f, font, left, HeadY + Head + 40f, wide, 30f, done + " / " + mine.Count, 32f, done > 0 ? (Color)b.color : Look.Soft, TextAlignmentOptions.Center);
            foreach (Upgrade u in mine) DrawUpgrade(f, u, b.color);
        }

        void DrawUpgrade(Transform f, Upgrade u, Color color)
        {
            Rect at = places[u];
            float s = at.width;
            bool has = hangar.Knows(u.id), open = hangar.Open(u), can = hangar.CanResearch(u);
            if (can)
            {
                float g = s * 1.5f;
                glows.Add(new Glow { on = Picture("Glow", f, at.center.x - g * 0.5f, at.center.y - g * 0.5f, g, g, "ui_glow", color), shift = at.x * 0.01f });
            }
            Transform t = Look.Place("Upgrade", f, at.x, at.y, s, s).transform;
            Picture("Tile", t, 0f, 0f, s, s, "ui_tile", has ? Color.Lerp(Dark, color, 0.5f) : Dark);
            RawImage edge = Picture("Edge", t, 0f, 0f, s, s, "ui_edge", has || can ? color : open ? Color.Lerp(Off, color, 0.45f) : Off);
            float p = Mathf.Max(16f, Mathf.Round(s * 0.62f / 16f) * 16f), q = (s - p) * 0.5f, k = Mathf.Min(1f, s / 64f);       // whole pixels stay sharp
            Picture("Picture", t, q, has ? q : q - 5f * k, p, p, u.picture, has || can ? Color.white : open ? new Color(0.72f, 0.72f, 0.8f) : new Color(0.3f, 0.3f, 0.4f));
            Clickable(edge, () => { chosen = u; chosenRobot = null; Choose(); });
            if (has) Picture("Check", t, s - 24f * k, -10f * k, 32f * k, 32f * k, "ui_check", Color.white);
            else
            {
                float w = (u.cost > 99 ? 62f : 50f) * k, h = 28f * k;
                Look.Box("Price", t, (s - w) * 0.5f, s - 15f * k, w, h, can ? color : open ? Look.Dim : Dark);
                Look.Text("Cost", t, font, (s - w) * 0.5f, s - 16f * k, w, h, u.cost.ToString(), 32f * k, can ? Look.Black : open ? Color.white : Look.Soft, TextAlignmentOptions.Center);
                if (!open) Picture("Lock", t, s - 20f * k, -8f * k, 32f * k, 32f * k, "ui_lock", Color.white);
            }
        }

        // Down, to the side, and down again.
        void Connect(Transform f, Vector2 from, Rect to, Color color, int bright)
        {
            float x = to.center.x, y = to.y - (from.y > to.y - 30f ? (to.y - from.y) * 0.5f : 15f);
            AddWay(f, new[] { from, new Vector2(from.x, y), new Vector2(x, y), new Vector2(x, to.y) }, bright == 2 ? color : bright == 1 ? Color.Lerp(Off, color, 0.4f) : Off, bright == 2, false);
        }

        void AddWay(Transform f, Vector2[] at, Color color, bool lit, bool drawn)
        {
            for (int i = drawn ? 1 : 0; i + 1 < at.Length; i++)
            {
                Vector2 a = Vector2.Min(at[i], at[i + 1]), b = Vector2.Max(at[i], at[i + 1]);
                Look.Box("Line", f, a.x - Line * 0.5f, a.y - (a.y == b.y ? Line * 0.5f : 0f), b.x - a.x + Line, Mathf.Max(Line, b.y - a.y), color);
            }
            if (lit) ways.Add(new Way { at = at, shift = ways.Count * 0.37f });
        }

        // ---------------------------------------------------------------- the one that was clicked

        void Choose()
        {
            Mark();
            DrawInfo();
        }

        void Mark()
        {
            Rect at;
            if (chosen == null || !places.TryGetValue(chosen, out at))
            {
                chosen = null;
                int i = Array.FindIndex(ResearchTree.Branches, b => b.robot == chosenRobot);
                float wide = (W - 2f * Edge) / ResearchTree.Branches.Length;
                chosenFrame.gameObject.SetActive(i >= 0);
                if (i < 0) return;
                at = new Rect(Edge + (i + 0.5f) * wide - Head * 0.5f, HeadY, Head, Head);
            }
            chosenFrame.gameObject.SetActive(true);
            chosenFrame.anchoredPosition = new Vector2(at.x - 8f, -(at.y - 8f));
            ((RectTransform)chosenFrame.GetChild(0)).sizeDelta = chosenFrame.sizeDelta = new Vector2(at.width + 16f, at.height + 16f);
        }

        void DrawInfo()
        {
            if (info != null) { info.SetActive(false); UnityEngine.Object.Destroy(info); }
            Branch b = ResearchTree.BranchOf(chosen != null ? chosen.robot : chosenRobot);
            Color color = b != null ? (Color)b.color : Look.Purple;
            Transform t = Look.Box("Info", frame.transform, Edge, InfoY, W - 2f * Edge, InfoHigh, Bar).transform;
            info = t.gameObject;
            Look.Box("Color", t, 0f, 0f, 8f, InfoHigh, color);
            if (b == null)
            {
                Look.Text("Words", t, font, 40f, 0f, W - 2f * Edge - 80f, InfoHigh, "Every item in the cargo container is one point. Click an upgrade.", 50f, Look.Soft, TextAlignmentOptions.Center);
                return;
            }
            Picture("Tile", t, 32f, 25f, 160f, 160f, "ui_tile", Dark);
            Picture("Edge", t, 32f, 25f, 160f, 160f, "ui_edge", color);
            if (chosen == null)
            {
                List<Upgrade> mine = ResearchTree.All.FindAll(u => u.robot == b.robot);
                Picture("Picture", t, 40f, 33f, 144f, 144f, "robot_" + b.robot.ToLowerInvariant(), Color.white);
                Look.Text("Title", t, font, 224f, 22f, 1100f, 64f, b.robot, 68f, Color.white);
                Look.Text("Words", t, font, 224f, 90f, 1100f, 50f, b.job + ".", 44f, Look.Soft);
                Look.Text("More", t, font, 224f, 140f, 1100f, 46f, mine.FindAll(u => hangar.Knows(u.id)).Count + " of " + mine.Count + " upgrades researched", 40f, color);
                return;
            }
            Upgrade one = chosen;
            Picture("Picture", t, 56f, 49f, 112f, 112f, one.picture, Color.white);
            Look.Text("Title", t, font, 224f, 14f, 1160f, 64f, one.name, 68f, Color.white);
            Look.Text("Words", t, font, 224f, 78f, 1160f, 76f, one.words, 40f, Look.Soft, TextAlignmentOptions.MidlineLeft, true);
            bool has = hangar.Knows(one.id), open = hangar.Open(one);
            Look.Text("More", t, font, 224f, 156f, 1160f, 42f, one.robot + (!open && !has ? "   Needs: " + string.Join(", ", Array.ConvertAll(one.needs, NameOf)) : ""), 38f, open || has ? color : Look.Warning);
            float x = W - 2f * Edge - 440f;
            if (has)
            {
                Picture("Check", t, x + 24f, 73f, 64f, 64f, "ui_check", Color.white);
                Look.Text("Done", t, font, x + 100f, 73f, 320f, 64f, "Researched", 56f, Look.Green);
                return;
            }
            Picture("Point", t, x + 20f, 24f, 64f, 64f, "ui_point", Color.white);
            Look.Text("Cost", t, font, x + 100f, 24f, 320f, 64f, Many(one.cost), 56f, Color.white);
            if (hangar.CanResearch(one)) HangarPanel.Press(t, font, x, 106f, 408f, 80f, Look.Purple, "Research", 56f, () => Buy(one));
            else
            {
                Look.Box("Not Yet", t, x, 106f, 408f, 80f, Look.Dim);
                Look.Text("Text", t, font, x, 106f, 408f, 80f, open ? Many(one.cost - hangar.Points) + " short" : "Locked", 48f, Look.Soft, TextAlignmentOptions.Center);
            }
        }

        static string NameOf(string id)
        {
            Upgrade u = ResearchTree.Of(id);
            return u != null ? u.name : id;
        }

        static string Many(int points) { return points + (points == 1 ? " point" : " points"); }

        void Buy(Upgrade u)
        {
            if (!hangar.Research(u)) return;
            Draw();
            Rect at = places[u];
            pop = Middle(Look.Place("Pop", frame.transform, 0f, 0f, at.width, at.height), at.center);
            Picture("Picture", pop, at.width * 0.17f, at.width * 0.17f, at.width * 0.66f, at.width * 0.66f, u.picture, Color.white);
            ringLook = Picture("Ring", frame.transform, 0f, 0f, at.width, at.height, "ui_edge", ResearchTree.BranchOf(u.robot).color);
            ring = Middle(ringLook.gameObject, at.center);
            popped = Time.unscaledTime;
            Move();
        }

        static RectTransform Middle(GameObject g, Vector2 at)
        {
            RectTransform r = (RectTransform)g.transform;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(at.x, -at.y);
            return r;
        }

        // ---------------------------------------------------------------- while it is open

        string State() { return hangar.Points + " " + hangar.BestLoad; }

        // A few times each second. Robots go on loading while the player looks at the tree.
        public void Refresh()
        {
            if (frame == null) return;
            if (state != State()) { Draw(); return; }
            points.text = Many(hangar.Points);
            int all = hangar.AllItems, now = Mathf.Min(hangar.BestLoad, all);
            loaded.text = now + " of " + all + " items loaded";
            loadedBar.rectTransform.sizeDelta = new Vector2(all > 0 ? Mathf.Round(440f * now / all) : 0f, 14f);
        }

        // Every frame.
        public void Move()
        {
            if (frame == null) return;
            float t = Time.unscaledTime;
            foreach (Glow g in glows) g.on.color = Fade(g.on.color, 0.55f + 0.4f * Mathf.Sin(t * 3.2f + g.shift));
            foreach (Way w in ways)
            {
                float all = 0f;
                for (int i = 0; i + 1 < w.at.Length; i++) all += Vector2.Distance(w.at[i], w.at[i + 1]);
                float s = Mathf.Repeat(t * 130f + w.shift * 200f, all + 160f);         // and a short pause
                w.light.gameObject.SetActive(s <= all);
                for (int i = 0; i + 1 < w.at.Length && s <= all; i++)
                {
                    float d = Vector2.Distance(w.at[i], w.at[i + 1]);
                    if (s > d && i + 2 < w.at.Length) { s -= d; continue; }
                    Vector2 p = Vector2.Lerp(w.at[i], w.at[i + 1], d > 0f ? s / d : 1f);
                    w.light.anchoredPosition = new Vector2(p.x - 4f, -(p.y - 4f));
                    break;
                }
            }
            if (pop == null) return;
            float k = (t - popped) / 0.6f;
            pop.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k * k * (3f - 2f * k));
            ring.localScale = Vector3.one * Mathf.Lerp(1f, 3.4f, k);
            ringLook.color = Fade(ringLook.color, 1f - k);
            if (k < 1f) return;
            UnityEngine.Object.Destroy(pop.gameObject);
            UnityEngine.Object.Destroy(ring.gameObject);
            pop = ring = null;
        }

        // ---------------------------------------------------------------- pictures

        static Color Fade(Color c, float a) { return new Color(c.r, c.g, c.b, Mathf.Clamp01(a)); }

        RawImage Picture(string name, Transform parent, float x, float y, float w, float h, string picture, Color color)
        {
            RawImage i = Look.Place(name, parent, x, y, w, h).AddComponent<RawImage>();
            i.texture = Load(picture);
            i.color = i.texture != null ? color : Color.clear;
            i.raycastTarget = false;
            return i;
        }

        Texture2D Load(string picture)
        {
            Texture2D t;
            if (pictures.TryGetValue(picture, out t)) return t;
            t = Resources.Load<Texture2D>("Research/" + picture);
            if (t == null) Debug.LogWarning("Research tree: the picture Resources/Research/" + picture + ".png is missing.");
            else t.filterMode = FilterMode.Point;
            pictures[picture] = t;
            return t;
        }

        static void Clickable(RawImage i, Action click)
        {
            i.raycastTarget = true;
            HangarPanel.MakeButton(i, click);
        }
    }
}
