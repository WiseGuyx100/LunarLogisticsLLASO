using System.Collections.Generic;
using LLASO.Orders;
using LLASO.PlayMode;
using TMPro;
using UnityEngine;

namespace LLASO.Carts
{
    // Everything the player sees of the carts and their places at the belt. Made from plain boxes, in the colors of the CTBs.
    public class CartLook
    {
        static readonly Color Purple = new Color32(141, 58, 219, 255), Green = new Color32(10, 214, 0, 255), Black = new Color32(14, 12, 24, 255),
            Metal = new Color32(120, 126, 142, 255), Rubber = new Color32(38, 38, 48, 255);

        readonly TMP_FontAsset font;
        readonly Material source;
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        // "source" is any material the scene can draw, the colors are made from it.
        public CartLook(Material source, TMP_FontAsset font)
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

        public void Remove() { foreach (Material m in materials.Values) PlayLook.Discard(m); }

        static GameObject Box(Transform parent, string name, Vector3 middle, Vector3 size, Material material, bool solid = false)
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
        void Text(Transform parent, string text, Vector3 place, Quaternion turn, Vector2 size, Color color)
        {
            TextMeshPro t = new GameObject("Text").AddComponent<TextMeshPro>();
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
            t.text = text;
        }

        static string Words(CargoKind kind) { return SupplyCart.NameOf(kind).ToUpper(); }

        public void Cart(Transform cart, SupplyCart.Model made, CargoKind kind)
        {
            const float wall = SupplyCart.Wall;
            Vector3 room = made.room, size = made.Outside;
            Material color = Of(kind.color, 0.15f), metal = Of(Metal), black = Of(Black), rubber = Of(Rubber);
            float middle = (made.floor + made.rim) * 0.5f, high = made.rim - made.floor;

            Box(cart, "Floor", new Vector3(0f, made.floor - 0.02f, 0f), new Vector3(size.x, 0.04f, size.z), black);
            for (int k = -1; k <= 1; k += 2)
            {
                float x = k * (size.x - wall) * 0.5f, z = k * (size.z - wall) * 0.5f;
                Box(cart, "Side", new Vector3(x, middle, 0f), new Vector3(wall, high, size.z), color);
                Box(cart, "End", new Vector3(0f, middle, z), new Vector3(room.x, high, wall), color);
                Box(cart, "Rim", new Vector3(x, made.rim, 0f), new Vector3(wall + 0.014f, 0.024f, size.z + 0.014f), black);
                Box(cart, "Rim", new Vector3(0f, made.rim, z), new Vector3(room.x, 0.024f, wall + 0.014f), black);
                foreach (float end in new[] { -1f, 1f })
                {
                    Vector3 wheel = new Vector3(k * (size.x * 0.5f - 0.07f), 0.055f, end * (size.z * 0.5f - 0.1f));
                    Box(cart, "Wheel", wheel, new Vector3(0.04f, 0.11f, 0.11f), rubber);
                    Box(cart, "Fork", wheel + Vector3.up * ((made.floor - 0.04f) * 0.5f + 0.01f), new Vector3(0.05f, Mathf.Max(0.02f, made.floor - 0.1f), 0.05f), metal);
                }
                // the handle
                float out_ = size.z * 0.5f + SupplyCart.HandleOut - 0.02f;
                Box(cart, "Handle Post", new Vector3(x, (made.floor + SupplyCart.HandleHeight) * 0.5f, size.z * 0.5f + 0.012f), new Vector3(0.024f, SupplyCart.HandleHeight - made.floor, 0.024f), Of(Purple));
                Box(cart, "Handle Arm", new Vector3(x, SupplyCart.HandleHeight, (size.z * 0.5f + out_) * 0.5f), new Vector3(0.024f, 0.024f, out_ - size.z * 0.5f), Of(Purple));
                Vector2 wide = new Vector2(size.z * 0.8f, high * 0.55f), narrow = new Vector2(room.x * 0.86f, high * 0.5f);
                Text(cart, Words(kind), new Vector3(k * (size.x * 0.5f + 0.003f), middle, 0f), Quaternion.LookRotation(Vector3.left * k, Vector3.up), wide, kind.Ink);
                Text(cart, Words(kind), new Vector3(0f, middle, k * (size.z * 0.5f + 0.003f)), Quaternion.LookRotation(Vector3.back * k, Vector3.up), narrow, kind.Ink);
            }
            Box(cart, "Handle", new Vector3(0f, SupplyCart.HandleHeight, size.z * 0.5f + SupplyCart.HandleOut - 0.02f), new Vector3(size.x, 0.034f, 0.034f), Of(Green, 0.6f));
        }

        // Where a full cart goes: the same frame, without the slide. +Z is the side of the handle. It is as thick as the hall's
        // own floor signs and starts below the floor, so the two never fight over the same height.
        public void Goal(Transform place, SupplyCart.Model made, CargoKind kind)
        {
            const float top = 0.032f, thick = 0.05f, middle = top - thick * 0.5f;
            float x = made.Outside.x * 0.5f + 0.1f, near = -made.Outside.z * 0.5f - 0.1f, far = made.Outside.z * 0.5f + SupplyCart.HandleOut + 0.42f;
            Material color = Of(kind.color, 0.3f);
            for (int k = -1; k <= 1; k += 2) Box(place, "Line", new Vector3(k * x, middle, (near + far) * 0.5f), new Vector3(0.05f, thick, far - near - 0.05f), color);
            Box(place, "Line", new Vector3(0f, middle, near), new Vector3(2f * x + 0.05f, thick, 0.05f), color);
            Box(place, "Line", new Vector3(0f, middle, far), new Vector3(2f * x + 0.05f, thick, 0.05f), color);
            Box(place, "Plate", new Vector3(0f, middle, far - 0.18f), new Vector3(2f * x - 0.06f, thick, 0.24f), color);
            Text(place, Words(kind), new Vector3(0f, top + 0.006f, far - 0.18f), Quaternion.LookRotation(Vector3.down, Vector3.back), new Vector2(2f * x - 0.14f, 0.2f), kind.Ink);
        }

        // The place of a cart: a frame on the floor with its name, and a slide from the belt. +Z points away from the belt.
        public void Bay(Transform bay, SupplyCart.Model made, CargoKind kind, float beltEdge, float beltHeight, bool withSlide)
        {
            Vector3 size = made.Outside;
            float x = size.x * 0.5f + 0.04f, near = -size.z * 0.5f - 0.02f, far = size.z * 0.5f + SupplyCart.HandleOut + 0.42f, low = 0.006f;
            Material color = Of(kind.color, 0.3f);
            for (int k = -1; k <= 1; k += 2) Box(bay, "Line", new Vector3(k * x, low, (near + far) * 0.5f), new Vector3(0.05f, 0.008f, far - near), color);
            Box(bay, "Line", new Vector3(0f, low, far), new Vector3(2f * x + 0.05f, 0.008f, 0.05f), color);
            Box(bay, "Plate", new Vector3(0f, low, far - 0.18f), new Vector3(2f * x - 0.06f, 0.008f, 0.24f), color);
            Text(bay, Words(kind), new Vector3(0f, low + 0.006f, far - 0.18f), Quaternion.LookRotation(Vector3.down, Vector3.back), new Vector2(2f * x - 0.14f, 0.2f), kind.Ink);

            if (!withSlide) return;
            // from the edge of the belt down to the cart's rim
            float end = -size.z * 0.5f + 0.03f, drop = beltHeight - 0.01f - (made.rim + 0.03f), run = end - beltEdge;
            GameObject slide = Box(bay, "Slide", new Vector3(0f, beltHeight - 0.02f - drop * 0.5f, (beltEdge + end) * 0.5f), new Vector3(size.x * 0.86f, 0.012f, Mathf.Sqrt(run * run + drop * drop)), color);
            slide.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -drop, run), Vector3.up);
        }

        public void EndStop(Transform parent, Vector3 place, Quaternion turn)
        {
            GameObject g = Box(parent, "End Stop", place + Vector3.up * 0.06f, new Vector3(0.9f, 0.14f, 0.05f), Of(Purple, 0.2f), true);
            g.transform.rotation = turn;
        }
    }
}
