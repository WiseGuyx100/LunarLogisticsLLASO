using System.Collections.Generic;
using LLASO.PlayMode;
using TMPro;
using UnityEngine;

namespace LLASO.OpenArea
{
    // Live monitor around the cargo container. The screen's picture only has the frame and header baked in;
    // this draws the numbers and bars on top from CargoStats, and redraws whenever CargoStats changes.
    // In edit mode it shows sample numbers so the scene doesn't look empty (untick Preview In Editor to see real ones).
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class CargoScreen : MonoBehaviour
    {
        public enum Layout { LoadPlan, Manifest, Overview }

        public Layout layout = Layout.LoadPlan;
        [Header("Screen surface (local space of this object)")]
        public Vector3 screenCenter = new Vector3(0f, 0.8f, 0.01f);
        public Vector3 screenNormal = Vector3.forward;
        public Vector3 screenUp = Vector3.up;
        public Vector2 screenSize = new Vector2(3.2f, 1.6f);
        [Tooltip("Size of the baked picture in pixels. Used to line the live text up with the frame.")]
        public Vector2 pixelSize = new Vector2(160f, 80f);

        [Header("Look")]
        public bool previewInEditor = true;
        public Color textColor = Color.white;
        public Color labelColor = new Color(0.30f, 0.85f, 1f);
        public Color goodColor = new Color(0.04f, 0.84f, 0f);
        public Color midColor = new Color(0.30f, 0.85f, 1f);
        public Color lowColor = new Color(1f, 0.70f, 0.10f);
        public Color alertColor = new Color(1f, 0.25f, 0.30f);
        public Color trackColor = new Color(0.16f, 0.20f, 0.36f);

        const int Rows = 6;
        Transform live;
        readonly List<TextMeshPro> texts = new List<TextMeshPro>();
        readonly List<SpriteRenderer> fills = new List<SpriteRenderer>();
        readonly List<Vector4> fillRects = new List<Vector4>();   // x0, y0, width, height in pixels
        int drawnVersion = -1;
        bool drawnPreview;
        static Sprite white;

        void OnEnable()
        {
            Build();
            CargoStats.Changed += Redraw;
            Redraw();
        }

        void OnDisable()
        {
            CargoStats.Changed -= Redraw;
            if (live != null)
            {
                if (Application.isPlaying) Destroy(live.gameObject); else DestroyImmediate(live.gameObject);
            }
            live = null;
            texts.Clear(); fills.Clear(); fillRects.Clear();
        }

        void OnValidate() { drawnVersion = -1; }

        void Update()
        {
            bool preview = UsePreview;
            if (live == null) Build();
            if (drawnVersion != CargoStats.Version || drawnPreview != preview) Redraw();
        }

        bool UsePreview { get { return previewInEditor && !Application.isPlaying && !PlayLook.On; } }

        // ------------------------------------------------------------ building the live layer

        void Build()
        {
            Transform old = transform.Find("Live");
            if (old != null) DestroyImmediate(old.gameObject);
            texts.Clear(); fills.Clear(); fillRects.Clear();

            GameObject go = new GameObject("Live");
            go.hideFlags = HideFlags.DontSave;   // rebuilt every time, never saved into the scene
            live = go.transform;
            live.SetParent(transform, false);
            Vector3 n = screenNormal.sqrMagnitude > 0f ? screenNormal.normalized : Vector3.forward;
            live.localPosition = screenCenter + n * 0.004f;
            live.localRotation = Quaternion.LookRotation(-n, screenUp);   // TMP and sprites read from the -Z side

            switch (layout)
            {
                case Layout.LoadPlan:
                    for (int i = 0; i < Rows; i++)
                    {
                        float y = 20 + i * 8;
                        Text(5, y, 46, 7, TextAlignmentOptions.Left);            // zone name
                        Bar(52, y + 1.5f, 44, 4.5f);                              // zone bar
                        Text(97, y, 20, 7, TextAlignmentOptions.Right);           // count
                    }
                    Text(5, 69, 111, 7, TextAlignmentOptions.Left);               // status line
                    Text(119, 21, 36, 9, TextAlignmentOptions.Center);            // "PACKED"
                    Text(119, 31, 36, 20, TextAlignmentOptions.Center);           // big %
                    Text(119, 52, 36, 10, TextAlignmentOptions.Center);           // day
                    Text(119, 63, 36, 10, TextAlignmentOptions.Center);           // boxes
                    break;
                default:
                    Text(4, 13, pixelSize.x - 8, 9, TextAlignmentOptions.Left);
                    Text(4, 22, pixelSize.x - 8, 9, TextAlignmentOptions.Left);
                    Bar(4, pixelSize.y - 7, pixelSize.x - 8, 3);
                    break;
            }
            drawnVersion = -1;
        }

        Vector3 Local(float px, float py)   // pixel (from top-left) -> live-layer local position
        {
            return new Vector3((px / pixelSize.x - 0.5f) * screenSize.x, (0.5f - py / pixelSize.y) * screenSize.y, 0f);
        }

        Vector2 Size(float pw, float ph) { return new Vector2(pw / pixelSize.x * screenSize.x, ph / pixelSize.y * screenSize.y); }

        void Text(float px, float py, float pw, float ph, TextAlignmentOptions align)
        {
            GameObject go = new GameObject("Text");
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(live, false);
            Vector2 s = Size(pw, ph);
            go.transform.localPosition = Local(px, py) + new Vector3(s.x / 2f, -s.y / 2f, -0.002f);
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = s;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.05f;
            t.fontSizeMax = 20f;
            t.alignment = align;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.margin = Vector4.zero;
            t.color = textColor;
            t.text = "";
            texts.Add(t);
        }

        void Bar(float px, float py, float pw, float ph)
        {
            Sprite(px, py, pw, ph, trackColor, 0f, "Track");
            fills.Add(Sprite(px, py, pw, ph, goodColor, -0.001f, "Fill"));
            fillRects.Add(new Vector4(px, py, pw, ph));
        }

        SpriteRenderer Sprite(float px, float py, float pw, float ph, Color c, float z, string name)
        {
            if (white == null)
            {
                Texture2D tex = new Texture2D(4, 4) { hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point };
                Color[] px4 = new Color[16];
                for (int i = 0; i < 16; i++) px4[i] = Color.white;
                tex.SetPixels(px4);
                tex.Apply();
                white = UnityEngine.Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                white.hideFlags = HideFlags.DontSave;
            }
            GameObject go = new GameObject(name);
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(live, false);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = white;
            r.color = c;
            Place(go.transform, px, py, pw, ph, z);
            return r;
        }

        void Place(Transform t, float px, float py, float pw, float ph, float z)
        {
            Vector2 s = Size(pw, ph);
            t.localPosition = Local(px, py) + new Vector3(s.x / 2f, -s.y / 2f, z);
            t.localScale = new Vector3(Mathf.Max(0.0001f, s.x), Mathf.Max(0.0001f, s.y), 1f);
        }

        void SetBar(int i, float f, Color c)
        {
            if (i >= fills.Count || fills[i] == null) return;
            Vector4 r = fillRects[i];
            f = Mathf.Clamp01(f);
            fills[i].enabled = f > 0.001f;
            fills[i].color = c;
            Place(fills[i].transform, r.x, r.y, r.z * f, r.w, -0.001f);
        }

        void SetText(int i, string s, Color c)
        {
            if (i >= texts.Count || texts[i] == null) return;
            texts[i].text = s;
            texts[i].color = c;
        }

        Color FillColor(float f) { return f >= 0.999f ? goodColor : (f >= 0.5f ? midColor : lowColor); }

        // ------------------------------------------------------------ drawing

        struct Snapshot
        {
            public List<CargoStats.Zone> zones;
            public int stored, total, day, totalDays, emergency;
            public string status, last;
            public bool hasData;
            public float Load { get { return total > 0 ? Mathf.Clamp01((float)stored / total) : 0f; } }
        }

        Snapshot Take()
        {
            Snapshot s = new Snapshot();
            if (UsePreview)
            {
                s.zones = new List<CargoStats.Zone>
                {
                    new CargoStats.Zone { name = "EVA GEAR", stored = 9, total = 10 },
                    new CargoStats.Zone { name = "FOOD", stored = 12, total = 16 },
                    new CargoStats.Zone { name = "MEDICAL", stored = 6, total = 6 },
                    new CargoStats.Zone { name = "SCIENCE", stored = 3, total = 8 },
                    new CargoStats.Zone { name = "GAS TANKS", stored = 4, total = 6 },
                    new CargoStats.Zone { name = "REPAIR AND POWER", stored = 7, total = 14 },
                };
                s.stored = 41; s.total = 60; s.day = 3; s.totalDays = 14; s.emergency = 0;
                s.status = "LOADING"; s.last = "EVA-01 STORED"; s.hasData = true;
                return s;
            }
            s.zones = new List<CargoStats.Zone>(CargoStats.Zones);
            s.stored = CargoStats.boxesStored; s.total = CargoStats.boxesTotal;
            s.day = CargoStats.day; s.totalDays = CargoStats.totalDays; s.emergency = CargoStats.emergencyLeft;
            s.status = CargoStats.status; s.last = CargoStats.lastItem; s.hasData = CargoStats.hasData;
            return s;
        }

        void Redraw()
        {
            if (this == null) return;
            if (live == null) Build();
            drawnVersion = CargoStats.Version;
            drawnPreview = UsePreview;
            Snapshot s = Take();
            int pct = Mathf.RoundToInt(s.Load * 100f);
            Color statusCol = s.emergency > 0 ? alertColor : (s.total > 0 && s.stored >= s.total ? goodColor : textColor);

            switch (layout)
            {
                case Layout.LoadPlan:
                {
                    // biggest zones first when there are more than fit
                    List<CargoStats.Zone> z = s.zones;
                    if (z.Count > Rows) { z.Sort((a, b) => b.total.CompareTo(a.total)); z = z.GetRange(0, Rows); }
                    for (int i = 0; i < Rows; i++)
                    {
                        bool has = i < z.Count;
                        SetText(i * 2, has ? z[i].name : (i == 0 && !s.hasData ? "NO LOAD PLAN YET" : ""), has ? textColor : labelColor);
                        SetText(i * 2 + 1, has ? z[i].stored + "/" + z[i].total : "", textColor);
                        SetBar(i, has ? z[i].Fraction : 0f, has ? FillColor(z[i].Fraction) : trackColor);
                    }
                    int t = Rows * 2;
                    SetText(t, string.IsNullOrEmpty(s.last) || s.emergency > 0 ? s.status : s.last + "   |   " + s.status, statusCol);
                    SetText(t + 1, "PACKED", labelColor);
                    SetText(t + 2, s.hasData ? pct + "%" : "--", s.hasData ? FillColor(s.Load) : labelColor);
                    SetText(t + 3, "DAY " + s.day + "/" + s.totalDays, textColor);
                    SetText(t + 4, s.hasData ? s.stored + "/" + s.total + " BOXES" : "", textColor);
                    break;
                }
                case Layout.Manifest:
                    SetText(0, s.hasData ? "BOXES " + s.stored + "/" + s.total : "NO MANIFEST", textColor);
                    SetText(1, !string.IsNullOrEmpty(s.last) && s.emergency == 0 ? s.last : (s.hasData ? s.status : "SCAN ITEM"),
                            s.emergency > 0 ? alertColor : goodColor);
                    SetBar(0, s.Load, FillColor(s.Load));
                    break;
                case Layout.Overview:
                    SetText(0, s.hasData ? "LOAD " + pct + "%" : "LOAD --", s.hasData ? FillColor(s.Load) : textColor);
                    SetText(1, "DAY " + s.day + "/" + s.totalDays, textColor);
                    SetBar(0, s.Load, FillColor(s.Load));
                    break;
            }
        }
    }
}
