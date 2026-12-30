using System;
using System.Collections.Generic;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.RobotHangar
{
    // The screen of the hangar's desks: one row for each robot, with up to three buttons. In the same look as Alpha's screen.
    public class HangarPanel
    {
        public class Choice { public string words; public Color color; public Action click; }

        public class Row
        {
            public string name;
            public Color color;
            public Func<string> words;
            public readonly List<Choice> choices = new List<Choice>();
            public Row Add(string words, Color color, Action click)
            {
                choices.Add(new Choice { words = words, color = color, click = click });
                return this;
            }
        }

        const float W = 1640f, High = 104f;
        const int OnTop = 950;                          // above the HUD, below the tablet's pop-up

        readonly GameObject root;
        readonly TMP_FontAsset font;
        readonly List<KeyValuePair<TextMeshProUGUI, Func<string>>> live = new List<KeyValuePair<TextMeshProUGUI, Func<string>>>();
        GameObject frame;

        public HangarPanel(Transform parent, TMP_FontAsset font)
        {
            this.font = font;
            root = NewScreen(parent, "Hangar Panel (made in Play)", new Color(0f, 0f, 0f, 0.55f));
        }

        // Over the whole view, 1920 x 1080 whatever the real size is. Also for the research tree.
        public static GameObject NewScreen(Transform parent, string name, Color behind)
        {
            GameObject root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();
            Image shade = Look.Box("Shade", root.transform, 0f, 0f, 0f, 0f, behind);
            shade.raycastTarget = true;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;
            root.SetActive(false);
            return root;
        }

        public void Show(string title, Func<string> under, List<Row> rows, Action close)
        {
            Clear();
            float h = 96f + 84f + rows.Count * (High + 12f) + 24f;
            RectTransform f = Look.Box("Frame", root.transform, 0f, 0f, W + 12f, h + 12f, Look.Purple).rectTransform;
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            frame = f.gameObject;
            Transform panel = Look.Box("Panel", f, 6f, 6f, W, h, Look.Black).transform;
            Look.Box("Top", panel, 0f, 0f, W, 96f, Look.Purple);
            Look.Text("Title", panel, font, 36f, 0f, W - 300f, 96f, title, 80f, Color.white);
            Press(panel, font, W - 236f, 16f, 216f, 64f, Look.Black, "Esc  close", 42f, close);
            Live(Look.Text("Under", panel, font, 36f, 100f, W - 72f, 72f, "", 40f, Look.Soft), under);
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                Transform row = Look.Box("Row", panel, 32f, 180f + i * (High + 12f), W - 64f, High, Look.Panel).transform;
                Look.Box("Color", row, 0f, 0f, 12f, High, r.color);
                Look.Text("Name", row, font, 32f, 0f, 240f, High, r.name, 50f, Color.white);
                float wide = r.choices.Count > 0 ? 232f : 0f;
                Live(Look.Text("Words", row, font, 272f, 0f, W - 64f - 304f - wide * r.choices.Count, High, "", 36f, Look.Soft, TextAlignmentOptions.MidlineLeft, true), r.words);
                for (int k = 0; k < r.choices.Count; k++)
                    Press(row, font, W - 64f - wide * (r.choices.Count - k), 14f, wide - 14f, High - 28f, r.choices[k].color, r.choices[k].words, 36f, r.choices[k].click);
            }
            root.SetActive(true);
        }

        void Live(TextMeshProUGUI text, Func<string> words)
        {
            text.text = words();
            live.Add(new KeyValuePair<TextMeshProUGUI, Func<string>>(text, words));
        }

        // The numbers go on while the player looks at it.
        public void Refresh()
        {
            foreach (var l in live)
            {
                string now = l.Value();
                if (l.Key.text != now) l.Key.text = now;
            }
        }

        public static void Press(Transform parent, TMP_FontAsset font, float x, float y, float w, float h, Color color, string words, float size, Action click)
        {
            Image image = Look.Box("Button", parent, x, y, w, h, color);
            image.raycastTarget = true;
            MakeButton(image, click);
            Look.Text("Text", image.transform, font, 6f, 0f, w - 12f, h, words, size, Color.white, TextAlignmentOptions.Center);
        }

        public static void MakeButton(Graphic image, Action click)
        {
            Button b = image.gameObject.AddComponent<Button>();
            b.targetGraphic = image;
            Navigation n = b.navigation;
            n.mode = Navigation.Mode.None;
            b.navigation = n;
            ColorBlock colors = b.colors;
            colors.normalColor = colors.selectedColor = colors.disabledColor = Color.white;
            colors.highlightedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.pressedColor = new Color(0.6f, 0.6f, 0.6f);
            b.colors = colors;
            b.onClick.AddListener(() => click());
        }

        void Clear()
        {
            live.Clear();
            if (frame != null) UnityEngine.Object.Destroy(frame);
            frame = null;
        }

        public void Hide()
        {
            Clear();
            root.SetActive(false);
        }
    }
}
