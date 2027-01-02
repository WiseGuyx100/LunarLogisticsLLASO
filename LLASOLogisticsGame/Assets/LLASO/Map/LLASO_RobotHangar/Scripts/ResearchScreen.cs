using System;
using System.Collections.Generic;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LLASO.RobotHangar
{
    // The upgrade console's screen: a row for each robot, with its tree growing to the right. The mouse wheel, the arrow keys or the
    // small robots on the right scroll to another one. Click an upgrade to read about it, and spend points on it.
    // It draws whatever is in ResearchTree. Pictures come from Resources/Research.
    public class ResearchScreen
    {
        const float W = 1920f, H = 1080f, Top = 96f, Edge = 24f;
        const float ViewY = 104f, ViewHigh = 696f, InfoY = 812f, InfoHigh = 252f;
        const float RowHigh = 336f, RowGap = 12f, Step = RowHigh + RowGap;      // two robots and a bit of the next one, so it is clear that there are more
        const float NavWide = 76f, ViewWide = W - 2f * Edge - NavWide - 16f;    // the small robots on the right
        const float Card = 292f, TreeX = Card + 56f, MostStep = 288f, NameHigh = 34f;
        const float Line = 6f, MostTile = 104f, MaxTile = 124f;

        static readonly Color Dark = new Color32(16, 13, 30, 255), Off = new Color32(66, 60, 92, 255), Bar = new Color32(12, 10, 24, 235);
        static readonly Color Gold = new Color32(255, 205, 70, 255), GoldDark = new Color32(74, 48, 14, 255), Red = new Color32(255, 78, 84, 255);

        // A line from one upgrade to the next, with a light that runs along it.
        class Way { public Vector2[] at; public RectTransform light; public float shift; }
        class Glow { public RawImage on; public float shift; }
        class Twinkle { public RectTransform on; public float shift; }

        readonly HangarStations hangar;
        readonly TMP_FontAsset font;
        readonly GameObject root;
        readonly Action close;
        readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        readonly Dictionary<Upgrade, Rect> places = new Dictionary<Upgrade, Rect>();        // in "rows", which is what scrolls
        readonly Dictionary<Upgrade, Transform> tiles = new Dictionary<Upgrade, Transform>();
        readonly List<Way> ways = new List<Way>();
        readonly List<Glow> glows = new List<Glow>();
        readonly List<RectTransform> rays = new List<RectTransform>();
        readonly List<Twinkle> twinkles = new List<Twinkle>();
        readonly List<RawImage> nav = new List<RawImage>();
        GameObject frame, info;
        RectTransform rows, chosenFrame, pop, ring, coin;
        RawImage ringLook;
        TextMeshProUGUI points, loaded;
        Image loadedBar;
        Upgrade chosen;
        string chosenRobot, state, typed;               // "typed" is null until the coin was clicked
        float popped, scroll, scrollTo, coinAt = -9f;

        static float MostScroll { get { return Mathf.Max(0f, ResearchTree.Branches.Length * Step - RowGap - ViewHigh); } }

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
            typed = null;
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
            rows = chosenFrame = pop = ring = coin = null;
            places.Clear();
            tiles.Clear();
            ways.Clear();
            glows.Clear();
            rays.Clear();
            twinkles.Clear();
            nav.Clear();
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

            GameObject view = Look.Place("View", f, Edge, ViewY, ViewWide, ViewHigh);
            view.AddComponent<RectMask2D>();                                        // no clicks on what is scrolled away either
            rows = Look.Place("Rows", view.transform, 0f, 0f, ViewWide, ResearchTree.Branches.Length * Step).GetComponent<RectTransform>();
            Look.Box("Trunk", rows, Card * 0.5f - Line * 0.5f, 0f, Line, (ResearchTree.Branches.Length - 1) * Step + 40f, Look.Purple);       // from robot to robot
            for (int i = 0; i < ResearchTree.Branches.Length; i++) DrawBranch(rows, ResearchTree.Branches[i], i * Step);
            chosenFrame = Look.Place("Chosen", rows, 0f, 0f, 10f, 10f).GetComponent<RectTransform>();
            Picture("Edge", chosenFrame, 0f, 0f, 10f, 10f, "ui_edge", Color.white);
            foreach (Way w in ways) w.light = Look.Box("Light", rows, 0f, 0f, 8f, 8f, Color.white).rectTransform;

            DrawTop(f);
            DrawNav(f);
            Mark();
            DrawInfo();
            Refresh();
            Move();
        }

        void DrawTop(Transform f)
        {
            Look.Box("Top", f, 0f, 0f, W, Top, Look.Black);
            Look.Box("Under", f, 0f, Top - 6f, W, 6f, Look.Purple);
            Look.Text("Title", f, font, 36f, 0f, 560f, Top - 6f, "ROBOT RESEARCH", 76f, Color.white);
            RawImage point = Picture("Point", f, 700f, 13f, 64f, 64f, "ui_point", Color.white);
            coin = Middle(point.gameObject, new Vector2(732f, 45f));
            point.raycastTarget = true;
            HangarPanel.MakeButton(point, () => typed = "");
            points = Look.Text("Points", f, font, 780f, 0f, 380f, Top - 6f, "", 72f, Color.white);
            loaded = Look.Text("Loaded", f, font, 1180f, 8f, 480f, 46f, "", 38f, Look.Soft);
            Look.Box("Track", f, 1180f, 58f, 440f, 14f, Look.Dim);
            loadedBar = Look.Box("Bar", f, 1180f, 58f, 0f, 14f, Look.Green);
            HangarPanel.Press(f, font, W - 236f, 14f, 216f, 62f, Look.Purple, "Esc  close", 42f, close);
        }

        // Every robot, small. A click scrolls to its tree.
        void DrawNav(Transform f)
        {
            float x = W - Edge - NavWide, each = ViewHigh / ResearchTree.Branches.Length, s = Mathf.Min(NavWide, each - 6f);
            for (int i = 0; i < ResearchTree.Branches.Length; i++)
            {
                Branch b = ResearchTree.Branches[i];
                float y = ViewY + i * each + (each - s) * 0.5f, to = i * Step;
                Picture("Tile", f, x, y, s, s, "ui_tile", Dark);
                RawImage edge = Picture("Nav", f, x, y, s, s, "ui_edge", b.color);
                Picture("Robot", f, x + (s - 48f) * 0.5f, y + (s - 48f) * 0.5f, 48f, 48f, "robot_" + b.robot.ToLowerInvariant(), Color.white);
                Clickable(edge, () => ScrollTo(to));
                nav.Add(edge);
            }
        }

        void DrawBranch(Transform f, Branch b, float top)
        {
            List<Upgrade> mine = ResearchTree.All.FindAll(u => u.robot == b.robot);
            int done = mine.FindAll(u => hangar.Knows(u.id)).Count, most = ResearchTree.Most(b.robot, hangar.Knows);
            Look.Box("Strip", f, 0f, top, ViewWide, RowHigh, Fade(Color.Lerp(Dark, b.color, 0.16f), 0.82f));
            Look.Box("Color", f, 0f, top, 8f, RowHigh, b.color);

            // the robot itself
            const float big = 160f;
            float left = (Card - big) * 0.5f + 4f, middle = top + RowHigh * 0.5f;
            Picture("Tile", f, left, top + 24f, big, big, "ui_tile", Dark);
            RawImage edge = Picture("Edge", f, left, top + 24f, big, big, "ui_edge", b.color);
            Picture("Robot", f, left + 8f, top + 32f, 144f, 144f, "robot_" + b.robot.ToLowerInvariant(), Color.white);
            Clickable(edge, () => { chosen = null; chosenRobot = b.robot; Choose(); });
            Look.Box("Name Back", f, 12f, top + 192f, Card - 12f, 124f, Color.Lerp(Dark, b.color, 0.16f));
            Look.Text("Name", f, font, 12f, top + 192f, Card - 12f, 58f, b.robot, 64f, Color.white, TextAlignmentOptions.Center);
            Look.Text("Job", f, font, 12f, top + 246f, Card - 12f, 34f, b.job, 31f, Look.Soft, TextAlignmentOptions.Center);
            Look.Text("Done", f, font, 12f, top + 278f, Card - 12f, 36f, done >= most ? "MAX" : done + " / " + most, 36f, done >= most ? Gold : done > 0 ? (Color)b.color : Look.Soft, TextAlignmentOptions.Center);

            // How big everything can be. With many columns, or many upgrades above each other, it gets smaller by itself.
            var columns = new List<List<Upgrade>>();
            foreach (Upgrade u in mine)
            {
                int c = ResearchTree.Column(u);
                while (columns.Count <= c) columns.Add(new List<Upgrade>());
                columns[c].Add(u);
            }
            float step = Mathf.Min(MostStep, (ViewWide - TreeX - 8f) / Mathf.Max(1, columns.Count));
            for (int c = 0; c < columns.Count; c++)
            {
                float high = RowHigh / Mathf.Max(1, columns[c].Count);
                float tile = Mathf.Floor(Mathf.Min(MostTile, Mathf.Min(step * 0.6f, high - NameHigh - 18f))), max = Mathf.Min(MaxTile, tile + 20f, high - NameHigh - 16f);
                for (int k = 0; k < columns[c].Count; k++)
                {
                    float s = columns[c][k].max ? max : tile, y = top + RowHigh * (k + 0.5f) / columns[c].Count - NameHigh * 0.5f;
                    places[columns[c][k]] = new Rect(Mathf.Round(TreeX + step * (c + 0.5f) - s * 0.5f), Mathf.Round(y - s * 0.5f), s, s);
                }
            }

            // Lines first, so they lie under everything. Where two lines share a piece, the brightest one is on top.
            Vector2 start = new Vector2(Card, middle - NameHigh * 0.5f);
            for (int bright = 0; bright < 3; bright++)
                foreach (Upgrade u in mine)
                {
                    bool has = hangar.Knows(u.id), shut = hangar.ShutBy(u) != null;
                    if (ResearchTree.Column(u) == 0 && bright == (has ? 2 : 1)) Connect(f, start, places[u], b.color, bright);
                    foreach (string n in ResearchTree.Before(u))
                    {
                        Upgrade before = ResearchTree.Of(n);
                        if (before == null || before.robot != b.robot || bright != (!hangar.Knows(n) || shut ? 0 : has ? 2 : 1)) continue;
                        Connect(f, new Vector2(places[before].xMax, places[before].center.y), places[u], b.color, bright);
                    }
                }
            foreach (Upgrade u in mine)                             // only one of these two
                foreach (string other in u.shuts)
                {
                    Upgrade o = ResearchTree.Of(other);
                    if (o == null || !ResearchTree.Locks(u, hangar.Knows) || !places.ContainsKey(o) || places[o].y <= places[u].y || Array.IndexOf(o.shuts, u.id) < 0) continue;
                    float x = places[u].center.x, y = (places[u].yMax + NameHigh + places[o].y) * 0.5f + 2f;
                    float room = places[o].y - places[u].yMax - NameHigh;           // three above each other leave less for it
                    Look.Text("Or", f, font, x - 40f, y - 16f, 80f, 32f, "or", Mathf.Clamp(room + 6f, 22f, 34f), Look.Soft, TextAlignmentOptions.Center);
                }
            foreach (Upgrade u in mine) DrawUpgrade(f, u, b.color, step);
        }

        void DrawUpgrade(Transform f, Upgrade u, Color branch, float wide)
        {
            Rect at = places[u];
            float s = at.width;
            bool has = hangar.Knows(u.id), open = hangar.Open(u), can = hangar.CanResearch(u), shut = hangar.ShutBy(u) != null;
            Color color = u.max ? Gold : branch;
            if (u.max && !shut)
            {
                float r = s * 1.9f;
                RawImage ray = Picture("Rays", f, 0f, 0f, r, r, "ui_rays", Fade(Gold, has || can ? 0.6f : 0.3f));
                rays.Add(Middle(ray.gameObject, at.center));
            }
            if (can || (u.max && has))
            {
                float g = s * 1.5f;
                glows.Add(new Glow { on = Picture("Glow", f, at.center.x - g * 0.5f, at.center.y - g * 0.5f, g, g, "ui_glow", color), shift = at.x * 0.01f });
            }
            Transform t = Look.Place("Upgrade", f, at.x, at.y, s, s).transform;
            tiles[u] = t;
            RawImage edge;
            if (u.max)
            {
                Picture("Tile", t, 0f, 0f, s, s, "ui_tile", shut ? Dark : Color.Lerp(Dark, GoldDark, has ? 1f : 0.6f));
                edge = Picture("Edge", t, 0f, 0f, s, s, "ui_gold", shut ? new Color(0.35f, 0.33f, 0.38f) : has || can ? Color.white : new Color(0.82f, 0.78f, 0.74f));
            }
            else
            {
                Picture("Tile", t, 0f, 0f, s, s, "ui_tile", has ? Color.Lerp(Dark, color, 0.5f) : Dark);
                edge = Picture("Edge", t, 0f, 0f, s, s, "ui_edge", has || can ? color : open ? Color.Lerp(Off, color, 0.45f) : Off);
            }
            float p = Mathf.Max(16f, Mathf.Round(s * 0.62f / 16f) * 16f), q = Mathf.Round((s - p) * 0.5f), k = Mathf.Min(1f, s / 80f);       // whole pixels stay sharp
            Picture("Picture", t, q, has ? q : q - 5f * k, p, p, u.picture, shut || (has && !hangar.Active(u.id)) ? new Color(0.2f, 0.2f, 0.27f) : has || can ? Color.white : u.max ? new Color(0.8f, 0.8f, 0.84f) : open ? new Color(0.72f, 0.72f, 0.8f) : new Color(0.45f, 0.45f, 0.55f));
            Clickable(edge, () => { chosen = u; chosenRobot = null; Choose(); });
            if (u.max && !shut)
                for (int i = 0; i < 4; i++)
                {
                    float z = 24f * k;
                    RawImage star = Picture("Twinkle", t, 0f, 0f, z, z, "ui_star", new Color(1f, 0.95f, 0.7f));
                    twinkles.Add(new Twinkle { on = Middle(star.gameObject, new Vector2(i % 2 == 0 ? s * 0.06f : s * 0.94f, i < 2 ? s * (0.1f + 0.2f * i) : s * (1.2f - 0.15f * i))), shift = i * 0.27f + at.y * 0.01f });
                }
            bool choice = hangar.Switchable(u), on = hangar.Active(u.id);
            if (choice)                                              // it clashes with another one: is it on?
            {
                float w = 64f * k, h = 34f * k;
                Look.Box("Switch", t, (s - w) * 0.5f, s - 19f * k, w, h, on ? Look.Green : Look.Dim);
                Look.Text("On", t, font, (s - w) * 0.5f, s - 20f * k, w, h, on ? "ON" : "OFF", 36f * k, on ? Look.Black : Look.Soft, TextAlignmentOptions.Center);
            }
            if (has) Picture("Check", t, s - 30f * k, -10f * k, 40f * k, 40f * k, "ui_check", Color.white);
            else if (shut) Picture("Shut", t, s - 30f * k, -10f * k, 40f * k, 40f * k, "ui_shut", Color.white);
            else
            {
                float w = (u.cost > 99 || u.soon ? 72f : 58f) * k, h = 34f * k;
                Look.Box("Price", t, (s - w) * 0.5f, s - 19f * k, w, h, can ? color : open ? Look.Dim : Dark);
                Look.Text("Cost", t, font, (s - w) * 0.5f, s - 20f * k, w, h, u.soon ? "SOON" : u.cost.ToString(), (u.soon ? 28f : 38f) * k, can ? Look.Black : u.max ? Gold : open ? Color.white : Look.Soft, TextAlignmentOptions.Center);
                if (!open) Picture("Lock", t, s - 28f * k, -10f * k, 40f * k, 40f * k, "ui_lock", Color.white);
            }
            Look.Text("Label", f, font, at.center.x - wide * 0.5f + 2f, at.yMax + 14f * k, wide - 4f, NameHigh, u.name, Mathf.Min(34f, Mathf.Floor(wide * 0.128f), Mathf.Floor((wide - 4f) / (0.4f * u.name.Length))),      // a letter is 0.4 wide: long names get smaller
                shut ? Off : u.max ? Gold : has || can ? Color.white : Look.Soft, TextAlignmentOptions.Center);
        }

        // To the right, up or down, and to the right again.
        void Connect(Transform f, Vector2 from, Rect to, Color color, int bright)
        {
            float x = from.x + (to.x - from.x) * 0.5f, y = to.center.y;
            AddWay(f, new[] { from, new Vector2(x, from.y), new Vector2(x, y), new Vector2(to.x, y) }, bright == 2 ? color : bright == 1 ? Color.Lerp(Off, color, 0.4f) : Off, bright == 2);
        }

        void AddWay(Transform f, Vector2[] at, Color color, bool lit)
        {
            for (int i = 0; i + 1 < at.Length; i++)
            {
                Vector2 a = Vector2.Min(at[i], at[i + 1]), b = Vector2.Max(at[i], at[i + 1]);
                if (a.y == b.y) Look.Box("Line", f, a.x - Line * 0.5f, a.y - Line * 0.5f, b.x - a.x + Line, Line, color);
                else Look.Box("Line", f, a.x - Line * 0.5f, a.y - Line * 0.5f, Line, b.y - a.y + Line, color);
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
                chosenFrame.gameObject.SetActive(i >= 0);
                if (i < 0) return;
                at = new Rect((Card - 160f) * 0.5f + 4f, i * Step + 24f, 160f, 160f);
            }
            chosenFrame.gameObject.SetActive(true);
            chosenFrame.anchoredPosition = new Vector2(at.x - 8f, -(at.y - 8f));
            ((RectTransform)chosenFrame.GetChild(0)).sizeDelta = chosenFrame.sizeDelta = new Vector2(at.width + 16f, at.height + 16f);
            chosenFrame.SetAsLastSibling();
            if (chosen != null) chosenFrame.SetSiblingIndex(tiles[chosen].GetSiblingIndex());       // behind its price and check
        }

        void DrawInfo()
        {
            if (info != null) { info.SetActive(false); UnityEngine.Object.Destroy(info); }
            Branch b = ResearchTree.BranchOf(chosen != null ? chosen.robot : chosenRobot);
            Color color = b == null ? Look.Purple : chosen != null && chosen.max ? Gold : (Color)b.color;
            const float wide = W - 2f * Edge, tile = 176f, textX = 240f, right = wide - 440f, textWide = right - textX - 32f;       // the price and the button start at "right"
            Transform t = Look.Box("Info", frame.transform, Edge, InfoY, wide, InfoHigh, Bar).transform;
            info = t.gameObject;
            Look.Box("Color", t, 0f, 0f, 8f, InfoHigh, color);
            if (b == null)
            {
                Look.Text("Words", t, font, 40f, 0f, wide - 80f, InfoHigh, "Every item in the cargo container is one point. Teaching robots and approved CTBs give some too. Click an upgrade. Scroll to see the other robots.", 46f, Look.Soft, TextAlignmentOptions.Center);
                return;
            }
            float tileY = (InfoHigh - tile) * 0.5f;
            Picture("Tile", t, 36f, tileY, tile, tile, "ui_tile", chosen != null && chosen.max ? GoldDark : Dark);
            Picture("Edge", t, 36f, tileY, tile, tile, chosen != null && chosen.max ? "ui_gold" : "ui_edge", chosen != null && chosen.max ? Color.white : color);
            if (chosen == null)
            {
                int done = ResearchTree.All.FindAll(u => u.robot == b.robot && hangar.Knows(u.id)).Count, most = ResearchTree.Most(b.robot, hangar.Knows);
                Picture("Picture", t, 52f, tileY + 16f, 144f, 144f, "robot_" + b.robot.ToLowerInvariant(), Color.white);
                Look.Text("Title", t, font, textX, 38f, textWide, 64f, b.robot, 68f, Color.white);
                Look.Text("Words", t, font, textX, 106f, textWide, 50f, b.job + ".", 44f, Look.Soft);
                Look.Text("More", t, font, textX, 156f, textWide, 46f, done >= most ? "MAX. Nothing left to research" : done + " of " + most + " upgrades researched", 40f, color);
                return;
            }
            Upgrade one = chosen;
            Picture("Picture", t, 60f, tileY + 24f, 128f, 128f, one.picture, Color.white);
            bool has = hangar.Knows(one.id), open = hangar.Open(one);
            Upgrade by = hangar.ShutBy(one);
            Look.Text("Title", t, font, textX, 8f, textWide, 58f, one.name, 64f, one.max ? Gold : Color.white);
            bool quoted = one.quote != "";
            if (quoted) Look.Text("Quote", t, font, textX, 66f, textWide, 36f, one.quote, 36f, Red);
            TextMeshProUGUI words = Look.Text("Words", t, font, textX, quoted ? 102f : 68f, textWide, quoted ? 106f : 132f, "", ResearchTree.Fit(one.words, textWide, quoted ? 106f : 132f, quoted ? 34f : 42f), Look.Soft, quoted ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft, true);
            words.richText = true;          // some words have their own color
            words.text = one.words;
            string more = one.robot + (one.max ? "   Max Upgrade" : "");
            if (by != null) more += "   Locked out by " + by.name;
            else if (!open && !has) more += "   Needs: " + string.Join(", ", Array.ConvertAll(one.needs, NameOf)) + string.Join(" or ", Array.ConvertAll(one.needsOne, NameOf));
            else if (hangar.Switchable(one)) more += "   Can't work together with " + string.Join(", ", hangar.ClashesWith(one).ConvertAll(o => o.name));
            else if (!has && one.shuts.Length > 0 && ResearchTree.Locks(one, hangar.Knows)) more += "   Locks out " + string.Join(", ", ShutWith(one));
            Look.Text("More", t, font, textX, 208f, wide - textX - 24f, 38f, more, 36f, (open || has) && by == null ? color : Look.Warning);
            float x = right;
            if (has && hangar.Switchable(one))
            {
                bool on = hangar.Active(one.id);
                Picture("Check", t, x + 24f, 42f, 64f, 64f, "ui_check", on ? Color.white : new Color(0.35f, 0.33f, 0.38f));
                Look.Text("Done", t, font, x + 100f, 42f, 320f, 64f, on ? "Is ON" : "Is OFF", 56f, on ? Look.Green : Look.Soft);
                HangarPanel.Press(t, font, x, 128f, 408f, 80f, on ? Look.Dim : Look.Purple, on ? "Turn it off" : "Turn it on", 52f, () => { hangar.Toggle(one); Draw(); });
                return;
            }
            if (has)
            {
                Picture("Check", t, x + 24f, 94f, 64f, 64f, "ui_check", Color.white);
                Look.Text("Done", t, font, x + 100f, 94f, 320f, 64f, "Researched", 56f, Look.Green);
                return;
            }
            Picture("Point", t, x + 20f, 42f, 64f, 64f, "ui_point", Color.white);
            Look.Text("Cost", t, font, x + 100f, 42f, 320f, 64f, one.soon ? "Not ready" : Many(one.cost), 56f, Color.white);
            if (hangar.CanResearch(one)) HangarPanel.Press(t, font, x, 128f, 408f, 80f, Look.Purple, "Research", 56f, () => Buy(one));
            else
            {
                Look.Box("Not Yet", t, x, 128f, 408f, 80f, Look.Dim);
                Look.Text("Text", t, font, x, 128f, 408f, 80f, one.soon ? "Coming soon" : by != null ? "Locked out" : open ? Many(one.cost - hangar.Points) + " short" : "Locked", 48f, Look.Soft, TextAlignmentOptions.Center);
            }
        }

        // Everything that is lost by buying this one, so nobody finds out too late.
        static List<string> ShutWith(Upgrade u)
        {
            var names = new List<string>();
            foreach (Upgrade other in ResearchTree.All) if (ResearchTree.ShutBy(other, id => id == u.id) == u) names.Add(other.name);
            return names;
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
            pop = Middle(Look.Place("Pop", rows, 0f, 0f, at.width, at.height), at.center);
            Picture("Picture", pop, at.width * 0.17f, at.width * 0.17f, at.width * 0.66f, at.width * 0.66f, u.picture, Color.white);
            ringLook = Picture("Ring", rows, 0f, 0f, at.width, at.height, "ui_edge", u.max ? Gold : (Color)ResearchTree.BranchOf(u.robot).color);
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

        string State() { return hangar.Points + " " + hangar.BestLoad + " " + hangar.Unlimited + " " + hangar.Offs; }        // a new one draws everything again

        // A few times each second. Robots go on loading while the player looks at the tree.
        public void Refresh()
        {
            if (frame == null) return;
            if (state != State()) { Draw(); return; }
            points.text = hangar.Unlimited ? "Unlimited" : Many(hangar.Points);
            int all = hangar.AllItems, now = Mathf.Min(hangar.BestLoad, all);
            loaded.text = now + " of " + all + " items loaded" + (hangar.ExtraPoints > 0 ? " +" + hangar.ExtraPoints : "");
            loadedBar.rectTransform.sizeDelta = new Vector2(all > 0 ? Mathf.Round(440f * now / all) : 0f, 14f);
        }

        void ScrollTo(float y) { scrollTo = Mathf.Clamp(y, 0f, MostScroll); }

        // The wheel gives 120 for one click on some computers and 1 on others. A touchpad gives many small numbers.
        void ReadKeys(float dt)
        {
            Mouse m = Mouse.current;
            float wheel = m != null ? m.scroll.ReadValue().y : 0f;
            if (wheel != 0f) ScrollTo(scrollTo - Mathf.Clamp(Mathf.Abs(wheel) >= 60f ? wheel / 120f : wheel, -3f, 3f) * Step * 0.5f);
            Keyboard k = Keyboard.current;
            if (k == null) return;
            float way = (k.downArrowKey.isPressed ? 1f : 0f) - (k.upArrowKey.isPressed ? 1f : 0f);
            if (way != 0f) ScrollTo(scrollTo + way * dt * 1100f);
            if (typed == null) return;
            if (k.lKey.wasPressedThisFrame) typed += "l";
            if (k.aKey.wasPressedThisFrame) typed += "a";
            if (k.sKey.wasPressedThisFrame) typed += "s";
            if (k.oKey.wasPressedThisFrame) typed += "o";
            if (!typed.EndsWith("llaso", StringComparison.Ordinal)) return;
            typed = null;
            coinAt = Time.unscaledTime;
            hangar.SwitchUnlimited();
            Draw();
        }

        // Every frame.
        public void Move()
        {
            if (frame == null) return;
            float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            scrollTo = Mathf.Clamp(scrollTo, 0f, MostScroll);
            scroll = Mathf.Lerp(scroll, scrollTo, 1f - Mathf.Exp(-14f * dt));
            if (Mathf.Abs(scroll - scrollTo) < 0.5f) scroll = scrollTo;
            rows.anchoredPosition = new Vector2(0f, scroll);
            for (int i = 0; i < nav.Count; i++)
            {
                float y = i * Step - scroll;
                bool seen = y > -RowHigh * 0.5f && y + RowHigh * 0.5f < ViewHigh;
                nav[i].color = Fade(ResearchTree.Branches[i].color, seen ? 1f : 0.28f);
            }
            float flip = (t - coinAt) / 0.9f;                       // the coin turns round when the secret word was right
            coin.localScale = flip < 1f ? new Vector3(Mathf.Cos(flip * Mathf.PI * 6f), 1f + 0.3f * Mathf.Sin(flip * Mathf.PI), 1f) : Vector3.one;

            foreach (Glow g in glows) g.on.color = Fade(g.on.color, 0.55f + 0.4f * Mathf.Sin(t * 3.2f + g.shift));
            foreach (RectTransform r in rays) r.localRotation = Quaternion.Euler(0f, 0f, t * 14f);
            foreach (Twinkle w in twinkles)
            {
                float s = Mathf.Repeat(t * 0.55f + w.shift, 1f) * 2.5f;             // on for a while, then a pause
                w.on.localScale = Vector3.one * (s < 1f ? Mathf.Sin(s * Mathf.PI) : 0f);
            }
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
            if (pop != null)
            {
                float k = (t - popped) / 0.6f;
                pop.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k * k * (3f - 2f * k));
                ring.localScale = Vector3.one * Mathf.Lerp(1f, 3.4f, k);
                ringLook.color = Fade(ringLook.color, 1f - k);
                if (k >= 1f)
                {
                    UnityEngine.Object.Destroy(pop.gameObject);
                    UnityEngine.Object.Destroy(ring.gameObject);
                    pop = ring = null;
                }
            }
            ReadKeys(dt);                                           // last, because it can draw everything again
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
