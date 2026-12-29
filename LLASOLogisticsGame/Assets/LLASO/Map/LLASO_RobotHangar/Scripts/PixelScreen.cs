using System.Collections.Generic;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // A live screen: starts as the picture that is on it in the scene, and the game draws the values on top, pixel by pixel.
    // The materials stay as they are, only this one surface shows the new picture.
    public class PixelScreen
    {
        public static readonly Color32 Ink = new Color32(6, 10, 28, 255), Soft = new Color32(150, 164, 214, 255), White = new Color32(240, 243, 255, 255),
            Green = new Color32(10, 214, 0, 255), Purple = new Color32(141, 58, 219, 255), Blue = new Color32(27, 81, 223, 255),
            Amber = new Color32(255, 190, 40, 255), Red = new Color32(255, 80, 80, 255), Track = new Color32(40, 50, 90, 255);

        public readonly int width, height;
        readonly Color32[] start, pixels, flipped;
        readonly Texture2D picture;
        readonly List<KeyValuePair<Renderer, int>> on = new List<KeyValuePair<Renderer, int>>();

        public PixelScreen(HangarParts.Picture from)
        {
            width = from.width;
            height = from.height;
            start = from.pixels;
            pixels = (Color32[])start.Clone();
            flipped = new Color32[start.Length];
            picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        }

        public bool Used { get { return on.Count > 0; } }

        // Every surface under "place" that has this picture in the scene.
        public PixelScreen On(Transform place, string material)
        {
            foreach (MeshRenderer r in place.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled) continue;
                Material[] all = r.sharedMaterials;
                for (int i = 0; i < all.Length; i++) if (all[i] != null && HangarParts.Plain(all[i].name) == material) Put(r, i);
            }
            return this;
        }

        void Put(Renderer r, int surface)
        {
            on.Add(new KeyValuePair<Renderer, int>(r, surface));
            var block = new MaterialPropertyBlock();
            foreach (string slot in new[] { "_BaseMap", "_MainTex", "_EmissionMap" }) block.SetTexture(slot, picture);
            r.SetPropertyBlock(block, surface);
        }

        public void Begin() { System.Array.Copy(start, pixels, pixels.Length); }

        public void Show()
        {
            for (int y = 0; y < height; y++) System.Array.Copy(pixels, y * width, flipped, (height - 1 - y) * width, width);      // Unity's first row is at the bottom
            picture.SetPixels32(flipped);
            picture.Apply(false);
        }

        // The scene's own picture is back.
        public void Remove()
        {
            foreach (var o in on) if (o.Key != null) o.Key.SetPropertyBlock(null, o.Value);
            PlayMode.PlayLook.Discard(picture);
        }

        // ---------------------------------------------------------------- drawing, from the top left

        public Color32 At(int x, int y) { return pixels[y * width + x]; }

        public void Dot(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < width && y < height) pixels[y * width + x] = c; }

        public void Box(int x, int y, int w, int h, Color32 c)
        {
            for (int j = Mathf.Max(0, y); j < Mathf.Min(height, y + h); j++)
                for (int i = Mathf.Max(0, x); i < Mathf.Min(width, x + w); i++) pixels[j * width + i] = c;
        }

        public void Ball(int x, int y, int r, Color32 c)
        {
            for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) if (i * i + j * j <= r * r + 1) Dot(x + i, y + j, c);
        }

        // The five cells of a battery whose frame is drawn already.
        public void Cells(int x, int y, int w, int h, float level, Color32 c)
        {
            float s = (w - 6) / 5f;
            int full = level > 0.99f ? 5 : Mathf.Clamp(Mathf.CeilToInt(level * 5f), 0, 5);
            for (int i = 0; i < full; i++)
            {
                int a = Mathf.RoundToInt(x + 4 + i * s), b = Mathf.RoundToInt(x + 2 + (i + 1) * s);
                Box(a, y + 4, b - a + 1, h - 7, c);
            }
        }

        public static int Wide(string words, int size) { return (words.Length * 6 - 1) * size; }

        public void Middle(string words, int x, int y, Color32 c, int size = 1) { Text(words, x - Wide(words, size) / 2, y, c, size); }

        public void Text(string words, int x, int y, Color32 c, int size = 1)
        {
            foreach (char one in words.ToUpperInvariant())
            {
                int at = Letters.IndexOf(one);
                for (int i = 0; at >= 0 && i < 5; i++)
                {
                    int column = Shapes[at * 5 + i];
                    for (int j = 0; j < 7; j++) if ((column >> j & 1) != 0) Box(x + i * size, y + j * size, size, size, c);
                }
                x += 6 * size;
            }
        }

        // 5 x 7 pixels each: five columns, the top pixel is the lowest bit.
        const string Letters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ!%+-./:";
        static readonly byte[] Shapes =
        {
            0x3E, 0x51, 0x49, 0x45, 0x3E, 0x00, 0x42, 0x7F, 0x40, 0x00, 0x42, 0x61, 0x51, 0x49, 0x46, 0x21, 0x41, 0x45, 0x4B, 0x31, 0x18, 0x14, 0x12, 0x7F, 0x10,
            0x27, 0x45, 0x45, 0x45, 0x39, 0x3C, 0x4A, 0x49, 0x49, 0x30, 0x01, 0x71, 0x09, 0x05, 0x03, 0x36, 0x49, 0x49, 0x49, 0x36, 0x06, 0x49, 0x49, 0x29, 0x1E,
            0x7E, 0x11, 0x11, 0x11, 0x7E, 0x7F, 0x49, 0x49, 0x49, 0x36, 0x3E, 0x41, 0x41, 0x41, 0x22, 0x7F, 0x41, 0x41, 0x22, 0x1C, 0x7F, 0x49, 0x49, 0x49, 0x41,
            0x7F, 0x09, 0x09, 0x09, 0x01, 0x3E, 0x41, 0x49, 0x49, 0x7A, 0x7F, 0x08, 0x08, 0x08, 0x7F, 0x00, 0x41, 0x7F, 0x41, 0x00, 0x20, 0x40, 0x41, 0x3F, 0x01,
            0x7F, 0x08, 0x14, 0x22, 0x41, 0x7F, 0x40, 0x40, 0x40, 0x40, 0x7F, 0x02, 0x0C, 0x02, 0x7F, 0x7F, 0x04, 0x08, 0x10, 0x7F, 0x3E, 0x41, 0x41, 0x41, 0x3E,
            0x7F, 0x09, 0x09, 0x09, 0x06, 0x3E, 0x41, 0x51, 0x21, 0x5E, 0x7F, 0x09, 0x19, 0x29, 0x46, 0x46, 0x49, 0x49, 0x49, 0x31, 0x01, 0x01, 0x7F, 0x01, 0x01,
            0x3F, 0x40, 0x40, 0x40, 0x3F, 0x1F, 0x20, 0x40, 0x20, 0x1F, 0x3F, 0x40, 0x38, 0x40, 0x3F, 0x63, 0x14, 0x08, 0x14, 0x63, 0x07, 0x08, 0x70, 0x08, 0x07,
            0x61, 0x51, 0x49, 0x45, 0x43,
            0x00, 0x00, 0x5F, 0x00, 0x00, 0x23, 0x13, 0x08, 0x64, 0x62, 0x08, 0x08, 0x3E, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x08, 0x00, 0x60, 0x60, 0x00, 0x00,
            0x20, 0x10, 0x08, 0x04, 0x02, 0x00, 0x36, 0x36, 0x00, 0x00,
        };
    }
}
