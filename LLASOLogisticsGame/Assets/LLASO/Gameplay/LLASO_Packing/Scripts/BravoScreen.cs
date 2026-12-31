using System.Collections.Generic;
using LLASO.Orders;
using LLASO.Robots;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Packing
{
    // Bravo's screen, in the same look as Alpha's: the CTB on the left, what Bravo knows on the right. In the middle first the six
    // sides as the scanner sees them, some with a fault, then the bar with the light that locks the latches.
    public class BravoScreen
    {
        const float W = 1680f, H = 930f, Mid = 584f, MidW = 640f;
        const float TileW = 312f, TileH = 200f, ViewW = 296f, ViewH = 148f;     // a side of the CTB, and the part of it with the drawing
        const float BarW = MidW - 64f;
        const int OnTop = 950;                                  // the same height as Alpha's screen

        // The drawing of one side.
        class Tile
        {
            public Button button;
            public Image back, body, label;
            public TextMeshProUGUI caption, what, day;
            public readonly Image[] straps = new Image[2];
            public Image rest;                                  // the lower half of a torn strap
            public readonly Image[] threads = new Image[4], hole = new Image[4];
        }

        class Row { public Image back; public TextMeshProUGUI name; public Image[] steps; }

        readonly GameObject root;
        readonly BravoStation station;
        readonly RawImage picture;
        readonly TextMeshProUGUI empty, bagName, contents, good, says, known;
        readonly Image edge, green, light;
        readonly GameObject scan, latches;
        readonly Tile[] tiles = new Tile[6];
        readonly Image[] locks = new Image[4];
        readonly TextMeshProUGUI[] lockTexts = new TextMeshProUGUI[4];
        readonly GameObject own;                                // over the list, with the upgrade "nah, imma do my own thing"
        readonly Row[] rows = new Row[CtbKinds.All.Length];

        public BravoScreen(Transform parent, TMP_FontAsset font, BravoStation station)
        {
            this.station = station;
            root = new GameObject("Bravo Screen (made in Play)", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();

            Image shade = Look.Box("Shade", root.transform, 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.55f));
            shade.raycastTarget = true;                                         // no clicks on what is behind it
            RectTransform s = shade.rectTransform;
            s.anchorMin = Vector2.zero;
            s.anchorMax = Vector2.one;
            s.sizeDelta = Vector2.zero;

            Image frame = Look.Box("Frame", root.transform, 0f, 0f, W + 12f, H + 12f, Look.Purple);
            RectTransform f = frame.rectTransform;
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            Transform panel = Look.Box("Panel", f, 6f, 6f, W, H, Look.Black).transform;

            Look.Box("Top", panel, 0f, 0f, W, 96f, Look.Purple);
            Look.Text("Title", panel, font, 36f, 0f, 600f, 96f, "BRAVO", 84f, Color.white);
            Button close = Clickable(Look.Box("Close", panel, W - 236f, 16f, 216f, 64f, Look.Black));
            Look.Text("Text", close.transform, font, 0f, 0f, 216f, 64f, "Esc  close", 42f, Color.white, TextAlignmentOptions.Center);
            close.onClick.AddListener(station.Close);

            // ---- the CTB
            Image back = Look.Box("Picture Back", panel, 32f, 128f, 520f, 520f, Look.Panel);
            empty = Look.Text("Empty", back.transform, font, 20f, 160f, 480f, 200f, "Waiting for the next one.", 48f, Look.Soft, TextAlignmentOptions.Center, true);
            picture = Look.Place("Picture", back.transform, 0f, 0f, 520f, 520f).AddComponent<RawImage>();
            picture.raycastTarget = false;
            good = Look.Text("Good", back.transform, font, 0f, 462f, 520f, 54f, "A GOOD ONE", 46f, Look.Soft, TextAlignmentOptions.Center);
            bagName = Look.Text("Name", panel, font, 32f, 664f, 520f, 110f, "", 56f, Color.white, TextAlignmentOptions.TopLeft, true);
            contents = Look.Text("Contents", panel, font, 32f, 780f, 520f, 126f, "", 42f, Look.Soft, TextAlignmentOptions.TopLeft, true);

            Image bubble = Look.Box("Says", panel, Mid, 128f, MidW, 150f, Look.Panel);
            edge = Look.Box("Edge", bubble.transform, 0f, 0f, 10f, 150f, Look.Purple);
            says = Look.Text("Text", bubble.transform, font, 34f, 8f, 590f, 134f, "", 54f, Color.white, TextAlignmentOptions.MidlineLeft, true);

            // ---- first: what is wrong with it?
            scan = Look.Place("Scan", panel, Mid, 294f, MidW, 612f);
            for (int i = 0; i < tiles.Length; i++)
            {
                int n = i;
                tiles[i] = NewTile(font, i);
                tiles[i].button.onClick.AddListener(() => station.Pick(n));
            }

            // ---- then: lock it
            latches = Look.Place("Latches", panel, Mid, 294f, MidW, 612f);
            Look.Box("Back", latches.transform, 0f, 0f, MidW, 612f, Look.Panel);
            for (int i = 0; i < locks.Length; i++)
            {
                locks[i] = Look.Box("Latch " + (i + 1), latches.transform, 0f, 40f, 130f, 130f, Look.Dim);
                lockTexts[i] = Look.Text("Text", locks[i].transform, font, 0f, 0f, 130f, 130f, "", 46f, Color.white, TextAlignmentOptions.Center);
            }
            Look.Box("Bar Edge", latches.transform, 26f, 224f, BarW + 12f, 112f, Look.Soft);
            Transform bar = Look.Box("Bar", latches.transform, 32f, 230f, BarW, 100f, Look.Black).transform;
            green = Look.Box("Green Part", bar, 0f, 0f, BarW * BravoStation.GreenPart, 100f, Look.Green);
            light = Look.Box("Light", bar, 0f, -10f, 14f, 120f, Color.white);
            Look.Box("Key Edge", latches.transform, 120f, 396f, 400f, 140f, Look.Green);
            Look.Box("Key Back", latches.transform, 126f, 402f, 388f, 128f, Look.Black);
            Look.Text("Key", latches.transform, font, 126f, 402f, 388f, 128f, "Space  lock", 68f, Color.white, TextAlignmentOptions.Center);

            // ---- what Bravo knows
            Look.Text("Knows", panel, font, 1256f, 122f, 250f, 56f, "BRAVO KNOWS", 46f, Look.Soft);
            known = Look.Text("Known", panel, font, 1506f, 122f, 142f, 56f, "", 46f, Color.white, TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < rows.Length; i++)
            {
                const float w = 392f, inner = w - 32f;
                float all = 720f / rows.Length, h = all - 10f;
                Row r = rows[i] = new Row { steps = new Image[station.Lessons[i].need] };
                r.back = Look.Box("Size", panel, 1256f, 186f + i * all, w, h, Look.Panel);
                r.name = Look.Text("Name", r.back.transform, font, 16f, 4f, inner, h - 34f, CtbKinds.All[i].name, 68f, Color.white);
                float each = inner / r.steps.Length;
                for (int k = 0; k < r.steps.Length; k++) r.steps[k] = Look.Box("Step", r.back.transform, 16f + k * each, h - 26f, each - 8f, 14f, Look.Dim);
            }
            own = Look.Box("Own Thing", panel, 1240f, 112f, 424f, 800f, Look.Black).gameObject;
            Look.Box("Edge", own.transform, 16f, 10f, 392f, 780f, Look.Purple);
            Look.Box("Back", own.transform, 22f, 16f, 380f, 768f, Look.Panel);
            Texture2D gear = Resources.Load<Texture2D>("Research/gear_points");
            if (gear != null)
            {
                RawImage icon = Look.Place("Picture", own.transform, 116f, 60f, 192f, 192f).AddComponent<RawImage>();
                icon.texture = gear;
                icon.raycastTarget = false;
            }
            Look.Text("Title", own.transform, font, 40f, 280f, 344f, 130f, "\"nah, imma do my own thing\"", 54f, Color.white, TextAlignmentOptions.Center, true);
            Look.Text("Off", own.transform, font, 40f, 440f, 344f, 130f, "Automatic inspection is off", 48f, new Color32(255, 92, 92, 255), TextAlignmentOptions.Center, true);
            Look.Text("Points", own.transform, font, 40f, 590f, 344f, 130f, "1.5x research points when loaded", 48f, new Color32(255, 210, 60, 255), TextAlignmentOptions.Center, true);
            own.SetActive(false);
            root.SetActive(false);
        }

        Tile NewTile(TMP_FontAsset font, int i)
        {
            Tile t = new Tile { back = Look.Box("Side " + (i + 1), scan.transform, i % 2 * 328f, i / 2 * 206f, TileW, TileH, Look.Blue) };
            t.button = Clickable(t.back);
            t.caption = Look.Text("Caption", t.back.transform, font, 14f, 2f, 284f, 40f, (i + 1) + "  " + station.sides[i].name, 40f, Color.white);
            Transform view = Look.Box("View", t.back.transform, 8f, 44f, ViewW, ViewH, new Color32(20, 26, 58, 255)).transform;
            t.body = Piece("CTB", view, new Color32(94, 102, 120, 255));
            Color dark = new Color32(46, 48, 62, 255);
            for (int k = 0; k < t.hole.Length; k++) t.hole[k] = Piece("Hole", view, dark);
            for (int k = 0; k < 2; k++) t.straps[k] = Piece("Strap", view, Color.white);
            t.rest = Piece("Strap", view, Color.white);
            for (int k = 0; k < t.threads.Length; k++) t.threads[k] = Piece("Thread", view, Color.white);
            t.label = Piece("Label", view, Color.white);
            t.label.rectTransform.pivot = new Vector2(0.5f, 0.5f);              // it turns around its middle
            t.what = LabelText("What", t.label.transform, font);
            t.day = LabelText("Day", t.label.transform, font);
            return t;
        }

        static Image Piece(string name, Transform view, Color color) { return Look.Box(name, view, 0f, 0f, 1f, 1f, color); }

        static TextMeshProUGUI LabelText(string name, Transform label, TMP_FontAsset font)
        {
            TextMeshProUGUI t = Look.Text(name, label, font, 0f, 0f, 1f, 1f, "", 44f, Color.black, TextAlignmentOptions.Center);
            t.enableAutoSizing = true;
            t.fontSizeMin = 14f;
            t.fontSizeMax = 44f;
            t.margin = new Vector4(0f, 0f, 0f, 0f);          // Look.Text made room for the small box it got
            return t;
        }

        // Every side as big as it fits, and the straps and the label where the real CTB has them.
        static void Draw(Tile t, BravoStation.Side side, Vector3 size, CargoKind cargo)
        {
            float wide = side.name == "LEFT" || side.name == "RIGHT" ? size.z : size.x, high = side.name == "TOP" || side.name == "BOTTOM" ? size.z : size.y;
            float scale = Mathf.Min((ViewW - 16f) / wide, (ViewH - 12f) / high), w = wide * scale, h = high * scale;
            float x = (ViewW - w) * 0.5f, y = (ViewH - h) * 0.5f;
            Put(t.body, x, y, w, h);

            bool torn = side.Bad && side.fault == BravoStation.Fault.TornStrap, hole = side.Bad && side.fault == BravoStation.Fault.Hole;
            const float strap = 12f, gap = 12f;
            float cut = h * Mathf.Lerp(0.2f, 0.8f, side.where);
            for (int i = 0; i < 2; i++)
            {
                bool half = torn && i == (side.second ? 1 : 0);
                float at = x + w * (i == 0 ? 0.13f : 0.87f) - strap * 0.5f;
                t.straps[i].enabled = side.straps;
                t.straps[i].color = cargo.color;
                Put(t.straps[i], at, y, strap, half ? cut - gap * 0.5f : h);
                if (!half) continue;
                Put(t.rest, at + 3f, y + cut + gap * 0.5f, strap, h - cut - gap * 0.5f);
                for (int k = 0; k < t.threads.Length; k++)      // two at each end
                    Put(t.threads[k], at + (k % 2 == 0 ? 1f : 8f) + (k < 2 ? 0f : 3f), y + cut + (k < 2 ? -gap * 0.5f : gap * 0.5f - 4f), 3f, 4f);
            }
            t.rest.enabled = torn;
            t.rest.color = cargo.color;
            foreach (Image i in t.threads) { i.enabled = torn; i.color = cargo.color; }

            // a ragged patch, above or below the label
            float hx = x + w * Mathf.Lerp(0.24f, 0.7f, side.where), hy = y + h * (side.second ? 0.875f : 0.125f) - 8f;
            Put(t.hole[0], hx, hy + 4f, 22f, 8f);
            Put(t.hole[1], hx + 4f, hy, 10f, 16f);
            Put(t.hole[2], hx + 14f, hy + 8f, 5f, 7f);
            Put(t.hole[3], hx - 4f, hy + 7f, 5f, 3f);
            foreach (Image i in t.hole) i.enabled = hole;

            t.label.gameObject.SetActive(side.label);
            float lw = w * 0.62f, lh = h * 0.5f;
            Put(t.label, ViewW * 0.5f, ViewH * 0.5f, lw, lh);   // its middle
            t.label.color = cargo.color;
            t.label.rectTransform.localRotation = Quaternion.Euler(0f, 0f, side.turn);
            Put(t.what, 3f, 1f, lw - 6f, lh * 0.55f);
            Put(t.day, 3f, lh * 0.53f, lw - 6f, lh * 0.45f);
            t.what.text = side.text;
            t.day.text = "DAY " + side.day;
            t.what.color = t.day.color = cargo.Ink;
        }

        static void Put(Graphic i, float x, float y, float w, float h)
        {
            i.rectTransform.anchoredPosition = new Vector2(x, -y);
            i.rectTransform.sizeDelta = new Vector2(w, h);
        }

        static Button Clickable(Image image)
        {
            image.raycastTarget = true;
            Button b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            Navigation n = b.navigation;
            n.mode = Navigation.Mode.None;          // or Enter and Space would press the last button again
            b.navigation = n;
            ColorBlock colors = b.colors;
            colors.normalColor = colors.selectedColor = colors.disabledColor = Color.white;
            colors.highlightedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.pressedColor = new Color(0.6f, 0.6f, 0.6f);
            b.colors = colors;
            return b;
        }

        public void Show(bool on, Texture image)
        {
            root.SetActive(on);
            if (image != null) picture.texture = image;
        }

        // From 0 to 1, along the bar.
        public void MoveLight(float at) { light.rectTransform.anchoredPosition = new Vector2(at * BarW - 7f, 10f); }

        // "looking": the six sides. "locking": the bar.
        public void Draw(CtbBag bag, string line, Tone tone, bool looking, bool locking)
        {
            picture.enabled = bag != null;
            empty.enabled = bag == null;
            bagName.text = bag != null ? "Day " + bag.Day + " " + bag.Cargo.name + " CTB" : "";
            contents.text = bag != null ? CtbBag.Items(bag.Count) + ", " + bag.Body.mass.ToString("0.#") + " kg" : "";
            says.text = line;
            says.color = edge.color = Look.Of(tone);
            if (tone == Tone.Normal) edge.color = Look.Purple;

            scan.SetActive(bag != null && looking);
            latches.SetActive(bag != null && locking);
            good.enabled = scan.activeSelf;                     // the picture has no faults, so it is the one to compare with
            if (scan.activeSelf)
            {
                for (int i = 0; i < tiles.Length; i++)
                {
                    BravoStation.Side side = station.sides[i];
                    Draw(tiles[i], side, bag.Kind.size, bag.Cargo);
                    tiles[i].button.interactable = station.IsAsking && !side.found && !side.tried;
                    tiles[i].back.color = side.found ? Look.Green : side.tried ? Look.Dim : Look.Blue;
                    tiles[i].caption.color = side.found ? Look.Black : side.tried ? Look.Soft : Color.white;
                }
            }
            if (latches.activeSelf)
            {
                int all = BravoStation.Latches(bag.Kind);
                for (int i = 0; i < locks.Length; i++)
                {
                    bool closed = i < station.Locked;
                    locks[i].gameObject.SetActive(i < all);
                    locks[i].rectTransform.anchoredPosition = new Vector2((MidW - all * 150f + 20f) * 0.5f + i * 150f, -40f);
                    locks[i].color = closed ? Look.Green : i == station.Locked ? Look.Blue : Look.Dim;
                    lockTexts[i].text = closed ? "LOCKED" : "OPEN";
                    lockTexts[i].color = closed ? Look.Black : Color.white;
                }
                green.enabled = light.enabled = station.Locked < all;
                green.rectTransform.anchoredPosition = new Vector2((station.Green - BravoStation.GreenPart * 0.5f) * BarW, 0f);
                MoveLight(station.Light);
            }

            if (own.activeSelf != station.AlwaysAsks) own.SetActive(station.AlwaysAsks);
            known.text = station.Known + " of " + rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                RobotLesson l = station.Lessons[i];
                bool knows = station.Knows(CtbKinds.All[i]);
                rows[i].back.color = knows ? Look.Green : Look.Panel;
                rows[i].name.color = knows ? Look.Black : Color.white;
                for (int k = 0; k < rows[i].steps.Length; k++)
                {
                    rows[i].steps[k].enabled = !knows;
                    rows[i].steps[k].color = k < l.inARow ? Look.Green : Look.Dim;
                }
            }
        }
    }
}
