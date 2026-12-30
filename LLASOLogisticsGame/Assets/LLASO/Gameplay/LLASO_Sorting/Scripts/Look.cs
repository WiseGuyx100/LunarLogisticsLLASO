using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Sorting
{
    // The Pixel Packers colors, and the boxes and texts that Alpha's screens are made of. Measured from the top left.
    public static class Look
    {
        public static readonly Color Purple = new Color32(141, 58, 219, 255);
        public static readonly Color Blue = new Color32(27, 81, 223, 255);
        public static readonly Color Green = new Color32(10, 214, 0, 255);
        public static readonly Color Black = new Color32(8, 7, 14, 255);
        public static readonly Color Panel = new Color32(26, 22, 44, 255);
        public static readonly Color Dim = new Color32(58, 52, 80, 255);
        public static readonly Color Soft = new Color32(196, 184, 226, 255);
        public static readonly Color Warning = new Color32(255, 128, 120, 255);
        public static readonly Color Question = new Color32(120, 200, 255, 255);

        public static Color Of(Tone tone)
        {
            return tone == Tone.Good ? Green : tone == Tone.Bad ? Warning : tone == Tone.Question ? Question : Color.white;
        }

        public static Image Box(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            Image i = Place(name, parent, x, y, w, h).AddComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float x, float y, float w, float h,
            string text, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool wrap = false)
        {
            TextMeshProUGUI t = Place(name, parent, x, y, w, h).AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            t.richText = false;
            // TextMesh Pro shows nothing at all when a line is higher than its box, so the box gets a bit more room above and below.
            float room = Mathf.Max(0f, size * 1.12f - h) * 0.5f;
            if (room > 0f) t.margin = new Vector4(0f, -room, 0f, -room);
            t.text = text;
            return t;
        }

        public static GameObject Place(string name, Transform parent, float x, float y, float w, float h)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.layer = parent.gameObject.layer;
            RectTransform r = (RectTransform)g.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return g;
        }
    }
}
