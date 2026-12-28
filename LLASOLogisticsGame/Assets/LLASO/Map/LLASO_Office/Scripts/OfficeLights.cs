using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Office
{
    // Office lighting with three clearly different moods. The wall switch by the door cycles
    // Dim -> Bright -> LEDs only -> Dim ...
    //
    //   Dim       warm, low downlights, LED strips at normal glow, room ambient pulled down (default)
    //   Bright    cool white downlights at full power plus two fill lights, ambient at the scene's normal level
    //   LEDs only downlights off (their glowing discs go dark too), LED strips and colour wash turned way up,
    //             ambient almost black, so the room is lit purple/blue by the strips
    //
    // Why the ambient: the scene uses a strong flat ambient colour, which lights everything evenly and drowns
    // out small lamps. While the camera is inside the office this component scales the ambient for the
    // current mode, fading in and out at the door, and puts it back exactly as it was on leaving
    // (or when disabled). Turn off "Adjust Ambient Inside" if the team prefers not to touch it.
    [DisallowMultipleComponent]
    public class OfficeLights : MonoBehaviour
    {
        public enum Mode { Dim, Bright, LedsOnly }

        [System.Serializable]
        public struct ModeSettings
        {
            public float downlight;      // multiplier on each downlight's built intensity
            public Color downColour;
            public float wash;           // multiplier on the LED colour-wash point lights
            public float fill;           // multiplier on the fill lights (Bright mode)
            public float ledGlow;        // multiplier on the glow of the LED strip materials
            public float discGlow;       // multiplier on the glow of the downlight discs
            public float ambient;        // multiplier on the scene ambient while inside the office
        }

        public Mode mode = Mode.Dim;
        public Light[] downlights = new Light[0];
        public Light[] ledWash = new Light[0];
        public Light[] fill = new Light[0];

        public ModeSettings dim = new ModeSettings
        { downlight = 1f, downColour = new Color(1f, 0.80f, 0.58f), wash = 1f, fill = 0f, ledGlow = 1f, discGlow = 0.8f, ambient = 0.35f };
        public ModeSettings bright = new ModeSettings
        { downlight = 3.2f, downColour = new Color(0.96f, 0.98f, 1f), wash = 0.4f, fill = 1f, ledGlow = 0.55f, discGlow = 1.6f, ambient = 1f };
        public ModeSettings ledsOnly = new ModeSettings
        { downlight = 0f, downColour = new Color(1f, 0.80f, 0.58f), wash = 2.6f, fill = 0f, ledGlow = 2.4f, discGlow = 0f, ambient = 0.12f };

        [Header("Ambient")]
        public bool adjustAmbientInside = true;
        [Tooltip("Room bounds in this object's local space (set by the builder).")]
        public Vector3 roomMin = Vector3.zero, roomMax = new Vector3(11.2f, 4.65f, 9.65f);
        public float fadeSeconds = 0.6f;

        float[] baseDown, baseWash, baseFill;
        struct Glow { public Renderer r; public int index; public Color baseColour; public bool led; }
        readonly List<Glow> glows = new List<Glow>();
        MaterialPropertyBlock mpb;

        bool ambientCaptured;
        Color ambFlat, ambSky, ambEquator, ambGround;
        SphericalHarmonicsL2 ambProbe;
        float ambNow = 1f;

        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        void Awake()
        {
            baseDown = Capture(downlights);
            baseWash = Capture(ledWash);
            baseFill = Capture(fill);
            FindGlows();
            Apply();
        }

        static float[] Capture(Light[] ls)
        {
            var f = new float[ls.Length];
            for (int i = 0; i < ls.Length; i++) f[i] = ls[i] != null ? ls[i].intensity : 0f;
            return f;
        }

        // LED strips (purple / blue / cyan glow) and downlight discs (warm glow) anywhere in the office,
        // except the desk lamp, which has its own light.
        void FindGlows()
        {
            glows.Clear();
            Transform root = transform.parent != null ? transform.parent : transform;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponentInParent<WindowBlind>() != null) continue;
                bool lamp = false;
                for (Transform t = r.transform; t != null && t != root; t = t.parent)
                    if (t.name == "DeskLamp") { lamp = true; break; }
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || !m.HasProperty(EmissionColor)) continue;
                    string n = m.name.ToLowerInvariant();
                    bool led = n.Contains("glow_purple") || n.Contains("glow_blue") || n.Contains("glow_cyan");
                    bool disc = n.Contains("glow_warm") && !lamp;
                    if (!led && !disc) continue;
                    glows.Add(new Glow { r = r, index = i, baseColour = m.GetColor(EmissionColor), led = led });
                }
            }
        }

        public ModeSettings Current
        {
            get { return mode == Mode.Bright ? bright : mode == Mode.LedsOnly ? ledsOnly : dim; }
        }

        public void Next()
        {
            mode = (Mode)(((int)mode + 1) % 3);
            Apply();
        }

        public void Apply()
        {
            if (baseDown == null) return;
            ModeSettings s = Current;
            for (int i = 0; i < downlights.Length; i++)
            {
                if (downlights[i] == null) continue;
                downlights[i].intensity = baseDown[i] * s.downlight;
                downlights[i].color = s.downColour;
                downlights[i].enabled = s.downlight > 0f;
            }
            for (int i = 0; i < ledWash.Length; i++)
                if (ledWash[i] != null) { ledWash[i].intensity = baseWash[i] * s.wash; ledWash[i].enabled = s.wash > 0f; }
            for (int i = 0; i < fill.Length; i++)
                if (fill[i] != null) { fill[i].intensity = baseFill[i] * s.fill; fill[i].enabled = s.fill > 0f; }
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (Glow g in glows)
            {
                if (g.r == null) continue;
                g.r.GetPropertyBlock(mpb, g.index);
                mpb.SetColor(EmissionColor, g.baseColour * (g.led ? s.ledGlow : s.discGlow));
                g.r.SetPropertyBlock(mpb, g.index);
            }
        }

        // ------------------------------------------------------------ ambient while inside

        void LateUpdate()
        {
            if (!adjustAmbientInside) return;
            Camera cam = Camera.main;
            bool inside = false;
            if (cam != null)
            {
                Vector3 p = transform.InverseTransformPoint(cam.transform.position);
                Vector3 lo = Vector3.Min(roomMin, roomMax), hi = Vector3.Max(roomMin, roomMax);
                inside = p.x > lo.x && p.x < hi.x && p.y > lo.y - 0.5f && p.y < hi.y && p.z > lo.z && p.z < hi.z;
            }
            float target = inside ? Current.ambient : 1f;
            if (!ambientCaptured)
            {
                if (Mathf.Approximately(target, 1f)) return;   // nothing to do until we first step inside
                CaptureAmbient();
            }
            float step = Time.deltaTime / Mathf.Max(0.01f, fadeSeconds);
            float next = Mathf.MoveTowards(ambNow, target, step);
            if (Mathf.Approximately(next, ambNow)) return;
            ambNow = next;
            SetAmbient(ambNow);
            if (Mathf.Approximately(ambNow, 1f)) ambientCaptured = false;   // fully restored: re-read next time
        }

        void CaptureAmbient()
        {
            ambFlat = RenderSettings.ambientLight;
            ambSky = RenderSettings.ambientSkyColor;
            ambEquator = RenderSettings.ambientEquatorColor;
            ambGround = RenderSettings.ambientGroundColor;
            ambProbe = RenderSettings.ambientProbe;
            ambientCaptured = true;
            ambNow = 1f;
        }

        void SetAmbient(float k)
        {
            if (!ambientCaptured) return;
            switch (RenderSettings.ambientMode)
            {
                case AmbientMode.Skybox:
                    SphericalHarmonicsL2 sh = ambProbe;
                    sh *= k;
                    RenderSettings.ambientProbe = sh;
                    break;
                case AmbientMode.Trilight:
                    RenderSettings.ambientSkyColor = ambSky * k;
                    RenderSettings.ambientEquatorColor = ambEquator * k;
                    RenderSettings.ambientGroundColor = ambGround * k;
                    break;
                default:
                    RenderSettings.ambientLight = ambFlat * k;
                    break;
            }
        }

        void OnDisable()
        {
            if (ambientCaptured)
            {
                SetAmbient(1f);
                ambientCaptured = false;
                ambNow = 1f;
            }
        }
    }
}
