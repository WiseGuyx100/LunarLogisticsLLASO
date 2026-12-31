using LLASO.PlayMode;
using TMPro;
using UnityEngine;

namespace LLASO.Robots
{
    // The little sign above a robot's head: its name, what it is doing, a light for every good job it has seen, and its battery.
    // It always turns to the player.
    public class RobotSign
    {
        static readonly Color Purple = new Color32(141, 58, 219, 255), Green = new Color32(10, 214, 0, 255), Black = new Color32(14, 12, 24, 255),
            Dark = new Color32(70, 62, 96, 255), Red = new Color32(255, 92, 92, 255), Gold = new Color32(255, 210, 60, 255), White = Color.white;

        const float Wide = 1.1f;
        const int Blocks = 10;                                  // of the battery

        readonly Transform root;
        readonly Transform robot;
        float height;
        readonly TextMeshPro name_, words;
        readonly MeshRenderer[] lights, battery;
        readonly MeshRenderer frame;
        readonly bool helped;                                   // it is one of those that Charlie makes faster
        readonly Material purple, green, gold, black, dark, red;
        float bump;
        int lit = -1;
        string shown;
        public System.Func<Vector3> where;                      // where the robot is, when the sign hangs somewhere else

        public RobotSign(Transform robot, string name, float height, int steps, Material source, TMP_FontAsset font, Transform parent, bool hasBattery = false)
        {
            this.robot = robot;
            this.height = height;
            helped = name != SupportRobot.Name;
            purple = Of(source, Purple, 0.3f);
            green = Of(source, Green, 0.9f);
            black = Of(source, Black, 0f);
            gold = Of(source, Gold, 0.9f);
            dark = Of(source, Dark, 0f);
            red = Of(source, Red, 0.6f);
            float High = hasBattery ? 0.48f : 0.4f, up = hasBattery ? 0.04f : 0f;
            root = new GameObject(name + "'s Sign").transform;
            root.SetParent(parent, false);
            frame = Box("Frame", new Vector3(0f, 0f, 0.012f), new Vector3(Wide + 0.04f, High + 0.04f, 0.012f), purple);
            Box("Board", Vector3.zero, new Vector3(Wide, High, 0.016f), black);
            Box("Stem", new Vector3(0f, -High * 0.5f - 0.08f, 0.012f), new Vector3(0.03f, 0.12f, 0.012f), purple);
            name_ = Text(font, new Vector3(-Wide * 0.5f + 0.27f, up + 0.104f, -0.012f), new Vector2(0.46f, 0.144f), Green);
            name_.text = name.ToUpper();
            words = Text(font, new Vector3(0f, up - 0.068f, -0.012f), new Vector2(Wide - 0.08f, 0.2f), White);
            lights = new MeshRenderer[steps];
            for (int i = 0; i < steps; i++)
                lights[i] = Box("Light", new Vector3(Wide * 0.5f - 0.09f - (steps - 1 - i) * 0.13f, up + 0.104f, -0.006f), new Vector3(0.09f, 0.09f, 0.016f), dark);
            battery = new MeshRenderer[hasBattery ? Blocks : 0];
            const float gap = 0.012f, one = (Wide - 0.1f + gap) / Blocks;
            for (int i = 0; i < battery.Length; i++)
                battery[i] = Box("Battery", new Vector3((i - (Blocks - 1) * 0.5f) * one, -High * 0.5f + 0.05f, -0.006f), new Vector3(one - gap, 0.045f, 0.016f), green);
            Place();
        }

        // For LLASO > Transform to Play Mode: as it is when nobody taught the robot anything yet.
        public static void ShowInScene(PlayLook show, Transform parent, Transform robot, string name, float height, int steps, TMP_FontAsset font, string words = null, bool battery = false)
        {
            RobotSign sign = new RobotSign(robot, name, height, steps, show.Plain, font, parent, battery);
            sign.Show(words ?? "Watching: 0 of " + steps, 0);
            show.After(sign.Remove);
        }

        static Material Of(Material source, Color color, float glow)
        {
            Material m = new Material(source);
            m.mainTexture = null;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (glow > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(color.r * glow, color.g * glow, color.b * glow, 1f));
            }
            return m;
        }

        MeshRenderer Box(string name, Vector3 middle, Vector3 size, Material material)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            Collider c = g.GetComponent<Collider>();
            c.enabled = false;
            PlayLook.Discard(c);
            g.transform.SetParent(root, false);
            g.transform.localPosition = middle;
            g.transform.localScale = size;
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        TextMeshPro Text(TMP_FontAsset font, Vector3 place, Vector2 size, Color color)
        {
            TextMeshPro t = new GameObject("Text").AddComponent<TextMeshPro>();
            t.transform.SetParent(root, false);
            t.transform.localPosition = place;
            t.rectTransform.sizeDelta = size;
            if (font != null) t.font = font;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.1f;
            t.fontSizeMax = 1.6f;
            return t;
        }

        // What every robot's sign says now, by its name in capitals. Charlie reads them.
        public static readonly System.Collections.Generic.Dictionary<string, string> Says = new System.Collections.Generic.Dictionary<string, string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewGame() { Says.Clear(); }

        // "good" lights are green. Below zero, all of them are red: that one was a mistake.
        public void Show(string text, int good, RobotPower power = null)
        {
            if (power != null && battery.Length > 0) Show(power);
            Says[name_.text] = text;
            Material around = helped && SupportRobot.Covers(where != null ? where() : robot.position) ? green : purple;       // green while Charlie is close
            if (frame.sharedMaterial != around) frame.sharedMaterial = around;
            string now = text + good;
            if (now != shown)
            {
                if (shown != null) bump = 1f;
                shown = now;
                words.text = text;
                for (int i = 0; i < lights.Length; i++) lights[i].sharedMaterial = good < 0 ? red : i < good ? green : dark;
            }
            bump = Mathf.Max(0f, bump - Time.deltaTime * 4f);
            Place();
        }

        // Red when it is low. Without a change nothing is touched.
        void Show(RobotPower power)
        {
            int now = RobotPower.BlocksOf(power.Level), key = power.Low && !power.Charging ? -10 - now : power.Level > 1.005f ? 100 : now;     // gold: more than fits in
            if (key == lit) return;
            lit = key;
            for (int i = 0; i < battery.Length; i++) battery[i].sharedMaterial = i >= now ? dark : key < 0 ? red : key == 100 ? gold : green;
        }

        // Higher, when the robot carries something.
        public void Up(float to) { height = Mathf.MoveTowards(height, to, Time.deltaTime * 2.5f); }

        public void Hide(bool hidden) { if (root.gameObject.activeSelf == hidden) root.gameObject.SetActive(!hidden); }

        void Place()
        {
            root.position = robot.position + Vector3.up * height;
            root.localScale = Vector3.one * (1f + 0.12f * bump);
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 away = root.position - cam.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f) root.rotation = Quaternion.LookRotation(away);
        }

        public void Remove() { foreach (Material m in new[] { purple, green, gold, black, dark, red }) PlayLook.Discard(m); }
    }
}
