using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Orders
{
    // The middle of the shop's order panel: the selected supply turns in a frame of its group's color, and next to it stands
    // what it is and why NASA needs it. It is built around the color bar that the screen already has, so the scene stays as it is.
    // The picture shows the same model as the delivered supply (see SupplyItem), so better models show up here by themselves.
    public class ShopShowcase
    {
        const float Depth = 340f;           // Alpha's picture is taken at 300
        const float Side = 290f, Border = 8f;

        static readonly Color Bright = new Color32(184, 245, 200, 255);
        static readonly Color Soft = new Color32(127, 217, 154, 255);
        static readonly Color Gold = new Color32(255, 200, 87, 255);

        readonly RawImage picture;
        readonly TextMeshProUGUI what, title, why;
        ItemStage stage;                    // made with the first picture
        bool showing;

        public ShopShowcase(Image swatch, TMP_Text status, TMP_FontAsset font)
        {
            Transform screen = swatch.transform.parent;
            RectTransform row = New("Showcase (made in Play)", screen);
            row.SetSiblingIndex(swatch.transform.GetSiblingIndex());
            Size(row.gameObject, -1f, Side, 1f);
            HorizontalLayoutGroup across = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            across.spacing = 24f;
            across.childControlWidth = across.childControlHeight = true;
            across.childForceExpandWidth = across.childForceExpandHeight = false;

            // the color bar becomes the frame of the picture
            swatch.transform.SetParent(row, false);
            Size(swatch.gameObject, Side, Side, 0f);
            RectTransform back = New("Picture Back", swatch.transform);
            Fill(back, Border);
            Image dark = back.gameObject.AddComponent<Image>();
            dark.color = new Color32(38, 33, 62, 255);          // the same as behind the supply
            dark.raycastTarget = false;
            RectTransform image = New("Picture", back);
            Fill(image, 0f);
            picture = image.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.enabled = false;
            AspectRatioFitter square = image.gameObject.AddComponent<AspectRatioFitter>();
            square.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            square.aspectRatio = 1f;

            RectTransform column = New("Texts", row);
            Size(column.gameObject, 0f, Side, 0f).flexibleWidth = 1f;
            VerticalLayoutGroup down = column.gameObject.AddComponent<VerticalLayoutGroup>();
            down.spacing = 6f;
            down.childControlWidth = down.childControlHeight = true;
            down.childForceExpandWidth = true;
            down.childForceExpandHeight = false;
            what = Text("What", column, font, 34f, 78f, Bright);
            title = Text("Why Title", column, font, 34f, 36f, Gold);
            why = Text("Why", column, font, 34f, 156f, Soft);
            title.text = "WHY NASA NEEDS IT";

            LayoutElement line = status.GetComponent<LayoutElement>();
            if (line == null) line = status.gameObject.AddComponent<LayoutElement>();
            line.preferredHeight = 40f;                         // the rest of the panel goes to the showcase now
            line.flexibleHeight = 0f;
        }

        // Null when nothing is selected.
        public void Show(Supply s)
        {
            showing = s != null;
            picture.enabled = showing;
            what.text = showing ? s.what : "";
            why.text = showing ? s.why : "";
            title.enabled = showing && s.why != "";
            if (!showing)
            {
                if (stage != null) stage.Clear();
                return;
            }
            if (stage == null) stage = new ItemStage("Shop Item Picture (made in Play)", Depth);
            picture.texture = stage.Picture;
            stage.ShowNew(s);
        }

        public void Turn()
        {
            if (showing && stage != null) stage.Turn();
        }

        // The shop or the computer was closed.
        public void Sleep()
        {
            showing = false;
            if (stage != null) stage.Clear();
        }

        public void Remove()
        {
            if (stage != null) stage.Remove();
        }

        static RectTransform New(string name, Transform parent)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.layer = parent.gameObject.layer;
            g.transform.SetParent(parent, false);
            return (RectTransform)g.transform;
        }

        static void Fill(RectTransform r, float border)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.one * border;
            r.offsetMax = Vector2.one * -border;
        }

        static LayoutElement Size(GameObject g, float width, float height, float growHeight)
        {
            LayoutElement e = g.GetComponent<LayoutElement>();
            if (e == null) e = g.AddComponent<LayoutElement>();
            e.preferredWidth = width;
            e.preferredHeight = height;
            e.flexibleHeight = growHeight;
            return e;
        }

        // Gets smaller by itself when a text is too long for its place.
        static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, float height, Color color)
        {
            RectTransform r = New(name, parent);
            Size(r.gameObject, 0f, height, 0f);
            TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = 20f;
            t.color = color;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            t.richText = false;
            return t;
        }
    }
}
