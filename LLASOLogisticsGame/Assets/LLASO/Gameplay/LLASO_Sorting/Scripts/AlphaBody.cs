using TMPro;
using UnityEngine;

namespace LLASO.Sorting
{
    public enum Tone { Normal, Question, Good, Bad }

    // The robot itself: a light sweeps over the supply, and the monitor shows what Alpha is thinking.
    // Unity imports the team's model as one single mesh, so the monitor and the tunnel have no objects of their own.
    // Their places are written down here instead, in the model's own metres (see the README of PixelPackers_InspectionRobot).
    public class AlphaBody
    {
        const float W = 1600f, H = 450f;                                // the monitor in pixels
        static readonly Vector3 ScreenMiddle = new Vector3(0f, 2.4141f, -0.0079f);
        static readonly Vector3 ScreenUp = new Vector3(0f, 0.4456f, 0.0626f);           // from its lower to its upper edge
        static readonly Vector3 ScreenRight = new Vector3(0.8f, 0f, 0f);
        static readonly Vector3 TunnelMiddle = new Vector3(0f, 1.21f, 0f);
        const float TunnelWidth = 1.02f, TunnelHeight = 0.8f, Sweep = 0.45f, WideSweep = 0.95f;
        static readonly Vector3 WholeSize = new Vector3(2.4f, 2.7f, 1.9f);              // when the robot can't be found

        // Where E works.
        public Bounds Bounds { get; private set; }

        readonly Transform model;
        readonly GameObject beam;
        Transform monitor;
        readonly TextMeshProUGUI big, small;

        // "place" is the middle of the belt under Alpha. E works there even if the robot isn't found.
        public AlphaBody(Transform alpha, Vector3 place, TMP_FontAsset font)
        {
            Bounds = new Bounds(new Vector3(place.x, place.y + 0.55f, place.z), WholeSize);
            if (alpha == null) return;
            bool first = true;
            Bounds all = Bounds;
            foreach (Renderer r in alpha.GetComponentsInChildren<Renderer>())
            {
                if (first) all = r.bounds;
                else all.Encapsulate(r.bounds);
                if (first) model = r.transform;
                first = false;
            }
            if (first) return;
            all.Encapsulate(Bounds);
            Bounds = all;
            try { Decorate(font, out big, out small, out beam); }
            catch (System.Exception e) { Debug.LogException(e); }       // only for looks: E has to work anyway
        }

        void Decorate(TMP_FontAsset font, out TextMeshProUGUI big, out TextMeshProUGUI small, out GameObject beam)
        {
            Vector3 up = model.TransformVector(ScreenUp), right = model.TransformVector(ScreenRight);
            Vector3 front = Vector3.Cross(right, up).normalized;
            if (Vector3.Dot(front, model.forward) < 0f) front = -front;
            RectTransform c = Plate("Alpha Monitor (made in Play)", model.TransformPoint(ScreenMiddle) + front * 0.015f, -front, up, right.magnitude, up.magnitude, W, H);
            monitor = c;
            Look.Box("Background", c, 0f, 0f, W, H, Look.Black);
            Look.Box("Top", c, 0f, 0f, W, 84f, Look.Purple);
            Look.Text("Name", c, font, 40f, 0f, 800f, 84f, "ALPHA", 80f, Color.white);
            big = Look.Text("Big", c, font, 40f, 96f, W - 80f, 190f, "", 150f, Color.white, TextAlignmentOptions.Center);
            small = Look.Text("Small", c, font, 40f, 290f, W - 80f, 130f, "", 104f, Color.white, TextAlignmentOptions.Center);
            big.enableAutoSizing = small.enableAutoSizing = true;       // long names get smaller instead of running off the monitor
            big.fontSizeMin = small.fontSizeMin = 50f;
            big.fontSizeMax = 210f;
            small.fontSizeMax = 104f;

            // the scan light: a thin frame as big as the tunnel, that can be seen from both ends
            float w = 510f, h = 400f, edge = 14f;
            RectTransform b = Plate("Alpha Scan Light (made in Play)", model.TransformPoint(TunnelMiddle), model.right, model.up,
                model.TransformVector(Vector3.forward * TunnelWidth).magnitude, model.TransformVector(Vector3.up * TunnelHeight).magnitude, w, h);
            Color light = new Color32(45, 220, 255, 255), glass = new Color32(45, 220, 255, 60);
            Look.Box("Glow", b, 0f, 0f, w, h, glass);
            Look.Box("Top", b, 0f, 0f, w, edge, light);
            Look.Box("Bottom", b, 0f, h - edge, w, edge, light);
            Look.Box("Left", b, 0f, 0f, edge, h, light);
            Look.Box("Right", b, w - edge, 0f, edge, h, light);
            beam = b.gameObject;
            beam.SetActive(false);
        }

        // A flat screen in the world. "away" points from the viewer into the screen.
        static RectTransform Plate(string name, Vector3 middle, Vector3 away, Vector3 up, float width, float height, float w, float h)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            RectTransform r = (RectTransform)g.transform;
            r.sizeDelta = new Vector2(w, h);
            r.SetPositionAndRotation(middle, Quaternion.LookRotation(away, up));
            r.localScale = new Vector3(width / w, height / h, 1f);
            return r;
        }

        // For the Scene view, which keeps everything in one place.
        public void MoveUnder(Transform parent)
        {
            if (monitor != null) monitor.SetParent(parent, true);
            if (beam != null) beam.transform.SetParent(parent, true);
        }

        public void Show(string title, string line, Tone tone)
        {
            if (big == null) return;
            big.text = title;
            small.text = line;
            big.color = small.color = Look.Of(tone);
        }

        // "wide": over three supplies at once
        public void Animate(bool scanning, bool wide = false)
        {
            if (beam == null) return;
            if (beam.activeSelf != scanning) beam.SetActive(scanning);
            if (scanning) beam.transform.position = model.TransformPoint(TunnelMiddle + Vector3.right * (Mathf.Sin(Time.time * 7f) * (wide ? WideSweep : Sweep)));
        }

        static bool LooksLikeAlpha(Mesh mesh)
        {
            return mesh != null && (mesh.bounds.size - new Vector3(1.206f, 2.669f, 1.9f)).magnitude < 0.05f;
        }

        // The Alpha that stands at the belts. There may be more robots of this kind, so the nearest one counts.
        public static Transform FindNear(Vector3 place)
        {
            Transform best = null;
            float nearest = 2.5f;
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Transform robot = null;
                for (Transform t = r.transform; t != null; t = t.parent)
                    if (t.name.StartsWith("Alpha") || t.name.StartsWith("PP_InspectionRobot") || t.name.StartsWith("Inspection")) robot = t;
                MeshFilter mesh = r.GetComponent<MeshFilter>();
                if (robot == null && LooksLikeAlpha(mesh != null ? mesh.sharedMesh : null)) robot = r.transform;    // whatever it is called
                if (robot == null) continue;
                Vector3 to = r.bounds.center - place;
                to.y = 0f;
                if (to.magnitude >= nearest) continue;
                nearest = to.magnitude;
                best = robot;
            }
            return best;
        }
    }
}
