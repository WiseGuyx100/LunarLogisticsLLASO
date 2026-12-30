using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Orders
{
    // Little golden stars on the parts that are worth a bonus research point, and a burst of them when Alpha fixes something.
    // The stars don't belong to the part itself, so nothing that measures, copies or hides a part has to know about them.
    public class Glimmers : MonoBehaviour
    {
        const int Most = 40;
        const float See = 14f, Life = 0.75f, Every = 0.05f;

        class Star { public SpriteRenderer on; public float left, size; public Vector3 drift; }

        static Glimmers instance;
        static readonly Color Gold = new Color(1f, 0.82f, 0.25f), Pale = new Color(1f, 0.97f, 0.75f);

        readonly List<SupplyItem> parts = new List<SupplyItem>();
        readonly List<Star> stars = new List<Star>();
        Sprite picture;
        float next;

        static Glimmers Get()
        {
            if (instance == null) instance = new GameObject("Glimmers (made in Play)").AddComponent<Glimmers>();
            return instance;
        }

        public static void Add(SupplyItem part)
        {
            Glimmers g = Get();
            if (!g.parts.Contains(part)) g.parts.Add(part);
        }

        public static void Burst(SupplyItem part)
        {
            for (int i = 0; i < 9; i++) Get().Twinkle(part, 1.5f);
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void LateUpdate()
        {
            Camera eyes = Camera.main;
            float dt = Time.deltaTime;
            foreach (Star s in stars)
            {
                if (s.left <= 0f) continue;
                s.left -= dt;
                s.on.enabled = s.left > 0f;
                Transform t = s.on.transform;
                t.position += s.drift * dt;
                if (eyes != null) t.rotation = eyes.transform.rotation;
                t.localScale = Vector3.one * (s.size * Mathf.Sin(Mathf.PI * Mathf.Clamp01(s.left / Life)));
            }
            if (Time.time < next || eyes == null || parts.Count == 0) return;
            next = Time.time + Every;
            parts.RemoveAll(p => p == null || p.Gone || !p.bonus);
            // A few tries: most of them can be in a closed CTB or far away.
            for (int i = 0; i < 4 && parts.Count > 0; i++)
            {
                SupplyItem p = parts[Random.Range(0, parts.Count)];
                if (!p.gameObject.activeInHierarchy || (p.transform.position - eyes.transform.position).sqrMagnitude > See * See) continue;
                Twinkle(p, 1f);
                return;
            }
        }

        // Somewhere on the outside of its box.
        void Twinkle(SupplyItem part, float big)
        {
            Star s = stars.Find(x => x.left <= 0f);
            if (s == null)
            {
                if (stars.Count >= Most) return;
                s = new Star { on = new GameObject("Star").AddComponent<SpriteRenderer>() };
                s.on.transform.SetParent(transform, false);
                s.on.sprite = Picture();
                stars.Add(s);
            }
            Vector3 at = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0f, 1f), Random.Range(-0.5f, 0.5f));
            int side = Random.Range(0, 5);
            if (side == 0) at.y = 1f;
            else if (side < 3) at.x = side == 1 ? 0.5f : -0.5f;
            else at.z = side == 3 ? 0.5f : -0.5f;
            Vector3 middle = new Vector3(0f, part.size.y * 0.5f, 0f), place = Vector3.Scale(at, part.size);
            place += (place - middle).normalized * 0.03f;
            s.left = Life;
            s.size = Random.Range(0.06f, 0.12f) * big;
            s.drift = Vector3.up * 0.06f;
            s.on.color = Random.value < 0.35f ? Pale : Gold;
            s.on.enabled = true;
            s.on.transform.position = part.transform.position + part.transform.rotation * place;
            s.on.transform.localScale = Vector3.zero;
        }

        // A star with four points, 11 x 11 pixels.
        Sprite Picture()
        {
            if (picture != null) return picture;
            const int n = 11, m = n / 2;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int dx = Mathf.Abs(x - m), dy = Mathf.Abs(y - m);
                    bool on = dx == 0 || dy == 0 || dx + dy <= 2;
                    pixels[y * n + x] = on ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Star", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(pixels);
            t.Apply();
            return picture = Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }
}
