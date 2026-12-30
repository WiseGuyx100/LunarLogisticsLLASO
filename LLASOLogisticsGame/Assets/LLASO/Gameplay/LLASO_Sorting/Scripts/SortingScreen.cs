using System.Collections.Generic;
using LLASO.Orders;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Sorting
{
    // Alpha's screen: the supply on the left, the answers in the middle, what Alpha has learned on the right.
    public class SortingScreen
    {
        const float W = 1680f, H = 930f;
        const int OnTop = 950;              // above the computer (900), below the tablet's pop-up (1000)

        class Choice { public Button button; public Image back; public TextMeshProUGUI text; public string answer; }
        class LessonRow { public Image back; public TextMeshProUGUI name; public Image[] steps; }

        readonly GameObject root;
        readonly RawImage picture;
        readonly TextMeshProUGUI empty, itemName, contents, says, known;
        readonly Image edge;
        readonly Choice[] choices = new Choice[SortingLessons.Choices + 1];     // the last one is Damaged
        readonly List<LessonRow> rows = new List<LessonRow>();
        readonly TMP_FontAsset font;
        readonly AlphaStation station;
        readonly Transform panel;

        public SortingScreen(Transform parent, TMP_FontAsset font, AlphaStation station)
        {
            this.font = font;
            this.station = station;
            root = new GameObject("Alpha Screen (made in Play)", typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;       // everything stays visible on narrow and on wide screens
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
            panel = Look.Box("Panel", f, 6f, 6f, W, H, Look.Black).transform;

            Look.Box("Top", panel, 0f, 0f, W, 96f, Look.Purple);
            Look.Text("Title", panel, font, 36f, 0f, 600f, 96f, "ALPHA", 84f, Color.white);
            Button close = Clickable(Look.Box("Close", panel, W - 236f, 16f, 216f, 64f, Look.Black));
            Look.Text("Text", close.transform, font, 0f, 0f, 216f, 64f, "Esc  close", 42f, Color.white, TextAlignmentOptions.Center);
            close.onClick.AddListener(station.Close);

            // ---- the supply
            Image back = Look.Box("Picture Back", panel, 32f, 128f, 520f, 520f, Look.Panel);
            empty = Look.Text("Empty", back.transform, font, 20f, 160f, 480f, 200f, "Waiting for the next one.", 48f, Look.Soft, TextAlignmentOptions.Center, true);
            picture = Look.Place("Picture", back.transform, 0f, 0f, 520f, 520f).AddComponent<RawImage>();
            picture.raycastTarget = false;
            itemName = Look.Text("Name", panel, font, 32f, 664f, 520f, 110f, "", 56f, Color.white, TextAlignmentOptions.TopLeft, true);
            contents = Look.Text("Contents", panel, font, 32f, 780f, 520f, 126f, "", 38f, Look.Soft, TextAlignmentOptions.TopLeft, true);

            // ---- the answers
            Image bubble = Look.Box("Says", panel, 584f, 128f, 640f, 150f, Look.Panel);
            edge = Look.Box("Edge", bubble.transform, 0f, 0f, 10f, 150f, Look.Purple);
            says = Look.Text("Text", bubble.transform, font, 34f, 8f, 590f, 134f, "", 54f, Color.white, TextAlignmentOptions.MidlineLeft, true);
            for (int i = 0; i < choices.Length; i++)
            {
                bool last = i == choices.Length - 1;
                float x = last ? 584f : 584f + i % 2 * 328f, y = last ? 726f : 302f + i / 2 * 204f, w = last ? 640f : 312f, h = last ? 120f : 188f;
                Choice c = choices[i] = new Choice { back = Look.Box("Answer " + (i + 1), panel, x, y, w, h, Look.Blue) };
                c.button = Clickable(c.back);
                c.button.onClick.AddListener(() => station.Pick(c.answer));
                Look.Text("Key", c.back.transform, font, 16f, 6f, 60f, 44f, (i + 1).ToString(), 40f, Look.Soft);
                c.text = Look.Text("Text", c.back.transform, font, 20f, last ? 0f : 34f, w - 40f, last ? h : h - 44f, "", 52f, Color.white, TextAlignmentOptions.Center, true);
            }

            // ---- what Alpha knows
            Look.Text("Knows", panel, font, 1256f, 122f, 250f, 56f, "ALPHA KNOWS", 46f, Look.Soft);
            known = Look.Text("Known", panel, font, 1506f, 122f, 142f, 56f, "", 46f, Color.white, TextAlignmentOptions.MidlineRight);
            root.SetActive(false);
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

        // "right" is the answer that turns green, once it is known.
        public void Draw(SupplyItem item, SortingLessons lessons, string line, Tone tone, bool asking, string right, bool alone)
        {
            picture.enabled = item != null;
            empty.enabled = item == null;
            itemName.text = item != null ? item.itemName : "";
            contents.text = item != null ? item.Supply.contents : "";
            says.text = line;
            says.color = edge.color = Look.Of(tone);
            if (tone == Tone.Normal) edge.color = Look.Purple;

            for (int i = 0; i < choices.Length; i++)
            {
                Choice c = choices[i];
                bool damage = i == choices.Length - 1;
                c.answer = damage ? SortingLessons.Damage : lessons.choices[i];
                bool wrong = item != null && c.answer != null && lessons.tried.Contains(c.answer);
                bool good = right != null && c.answer == right;
                bool ready = asking && !wrong;
                c.back.gameObject.SetActive(!alone && (asking || right != null));
                c.button.interactable = ready;
                c.back.color = good ? Look.Green : ready ? (damage ? Look.Purple : Look.Blue) : Look.Dim;
                c.text.color = good ? Look.Black : wrong || !ready ? Look.Soft : Color.white;
                c.text.fontStyle = wrong ? FontStyles.Strikethrough : FontStyles.Normal;
                c.text.text = c.answer;
            }

            known.text = lessons.Known + " of " + lessons.lessons.Count;
            for (int i = 0; i < lessons.lessons.Count; i++)
            {
                if (i == rows.Count) rows.Add(MakeRow(i, lessons));
                Lesson l = lessons.lessons[i];
                bool knows = lessons.Knows(l);
                rows[i].back.color = knows ? Look.Green : Look.Panel;
                rows[i].name.color = knows ? Look.Black : Color.white;
                for (int k = 0; k < rows[i].steps.Length; k++)
                {
                    rows[i].steps[k].enabled = !knows;
                    rows[i].steps[k].color = k < l.inARow ? Look.Green : Look.Dim;
                }
            }
        }

        LessonRow MakeRow(int i, SortingLessons lessons)
        {
            float step = 720f / lessons.lessons.Count, h = step - 10f, w = 392f, inner = w - 32f;
            LessonRow r = new LessonRow { steps = new Image[lessons.needInARow] };
            r.back = Look.Box("Lesson", panel, 1256f, 186f + i * step, w, h, Look.Panel);
            r.name = Look.Text("Name", r.back.transform, font, 16f, 4f, inner, h - 26f, lessons.lessons[i].name, 42f, Color.white);
            float each = inner / r.steps.Length;
            for (int k = 0; k < r.steps.Length; k++) r.steps[k] = Look.Box("Step", r.back.transform, 16f + k * each, h - 20f, each - 8f, 12f, Look.Dim);
            return r;
        }
    }
}
