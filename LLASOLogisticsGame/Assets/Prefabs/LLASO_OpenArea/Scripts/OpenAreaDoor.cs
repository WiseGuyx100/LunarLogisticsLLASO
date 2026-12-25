using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LLASO.OpenArea
{
    // E-to-open door for the LLASO open area: roll-up warehouse doors and the lab's sliding glass door.
    // Sits on the door root, which holds a trigger BoxCollider covering both sides of the opening.
    // RollUp: the curtain (part) shrinks up into its housing. Slide: the leaf (part) moves by slideOffset.
    [DisallowMultipleComponent]
    public class OpenAreaDoor : MonoBehaviour
    {
        public enum Mode { RollUp, Slide }

        public Mode mode = Mode.RollUp;
        [Tooltip("Curtain (roll-up) or leaf (slide). Filled by LLASO > Build Open Area Decorations.")]
        public Transform part;
        [Tooltip("Roll-up: curtain height left showing when fully open, as a fraction.")]
        [Range(0.01f, 0.5f)] public float openScaleY = 0.04f;
        [Tooltip("Slide: local offset of the leaf when open.")]
        public Vector3 slideOffset = new Vector3(1.25f, 0f, 0f);
        [Tooltip("Fraction of the full travel per second.")]
        public float speed = 0.4f;
        public string openLabel = "Raise door";
        public string closeLabel = "Lower door";
        public bool startOpen;

        [Tooltip("Used only when the new Input System is disabled.")]
        public KeyCode fallbackKey = KeyCode.E;
        [Tooltip("Tag on the player object. A CharacterController on the player also counts.")]
        public string playerTag = "Player";
        [Tooltip("Prompt text height as a fraction of the screen height.")]
        [Range(0.02f, 0.08f)] public float promptScale = 0.038f;

        bool isOpen;
        int playersInside;
        Transform player;
        float t;
        Vector3 closedPos, closedScale;

        // All doors the player is standing in. Only one of them (the "focused" one) reacts to E and
        // shows a prompt, so standing between the two warehouse doors never toggles both at once.
        static readonly System.Collections.Generic.List<OpenAreaDoor> inRange = new System.Collections.Generic.List<OpenAreaDoor>();
        static OpenAreaDoor focused;
        static int focusFrame = -1;

        // Robots that drive by themselves open the door with this. They never get the E prompt; one that somebody steers does.
        readonly System.Collections.Generic.HashSet<Collider> robots = new System.Collections.Generic.HashSet<Collider>();

        public bool FullyOpen { get { return t > 0.98f; } }
        public Bounds Zone { get { return GetComponent<BoxCollider>().bounds; } }
        public void Open() { isOpen = true; }

        bool Someone()
        {
            if (playersInside > 0) return true;
            foreach (Collider c in robots)
            {
                IComputerLinkRobot r = c != null ? c.GetComponentInParent<IComputerLinkRobot>() : null;
                if (r != null && r.IsControlled) return true;
            }
            return false;
        }

        void Awake()
        {
            if (part != null) { closedPos = part.localPosition; closedScale = part.localScale; }
            isOpen = startOpen;
            t = startOpen ? 1f : 0f;
            ApplyPose();
        }

        void Update()
        {
            if (Someone() && Focused() == this && InteractPressed()) isOpen = !isOpen;
            float target = isOpen ? 1f : 0f;
            if (!Mathf.Approximately(t, target))
            {
                t = Mathf.MoveTowards(t, target, speed * Time.deltaTime);
                ApplyPose();
            }
        }

        void ApplyPose()
        {
            if (part == null) return;
            if (mode == Mode.RollUp)
                part.localScale = new Vector3(closedScale.x, Mathf.Lerp(closedScale.y, closedScale.y * openScaleY, t), closedScale.z);
            else
                part.localPosition = closedPos + slideOffset * Mathf.SmoothStep(0f, 1f, t);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other)) return;
            if (other.GetComponentInParent<IComputerLinkRobot>() != null) robots.Add(other);
            else
            {
                playersInside++;
                player = other.transform;
            }
            if (!inRange.Contains(this)) inRange.Add(this);
            focusFrame = -1;
        }

        void OnTriggerExit(Collider other)
        {
            if (!IsPlayer(other)) return;
            if (!robots.Remove(other)) playersInside = Mathf.Max(0, playersInside - 1);
            if (playersInside == 0) player = null;
            if (playersInside == 0 && robots.Count == 0) { inRange.Remove(this); player = null; focusFrame = -1; }
        }

        void OnDisable() { playersInside = 0; robots.Clear(); player = null; inRange.Remove(this); focusFrame = -1; }

        // Picks one door per frame: the one the camera looks at most directly, with distance as the tie-breaker.
        static OpenAreaDoor Focused()
        {
            if (focusFrame == Time.frameCount) return focused;
            focusFrame = Time.frameCount;
            focused = null;
            float best = float.MaxValue;
            Camera cam = Camera.main;
            for (int i = inRange.Count - 1; i >= 0; i--)
            {
                OpenAreaDoor d = inRange[i];
                if (d == null || (d.playersInside == 0 && d.robots.Count == 0)) { inRange.RemoveAt(i); continue; }
                if (!d.Someone()) continue;
                Vector3 target = d.FocusPoint();
                Vector3 eye = cam != null ? cam.transform.position : (d.player != null ? d.player.position : target);
                Vector3 to = target - eye;
                float dist = to.magnitude;
                float facing = cam != null && dist > 0.01f ? Vector3.Dot(cam.transform.forward, to / dist) : 0f;
                float score = dist - facing * 6f;   // looking at a door beats being a little closer to the other one
                if (score < best) { best = score; focused = d; }
            }
            return focused;
        }

        Vector3 FocusPoint()
        {
            BoxCollider zone = GetComponent<BoxCollider>();
            Vector3 c = zone != null && zone.isTrigger ? zone.center : Vector3.zero;
            return transform.TransformPoint(new Vector3(c.x, Mathf.Min(c.y, 1.6f), c.z));
        }

        bool IsPlayer(Collider other)
        {
            if (other.isTrigger) return false;
            bool tagged = false;
            try { tagged = other.CompareTag(playerTag); } catch (UnityException) { }
            return tagged || other.GetComponentInParent<CharacterController>() != null;
        }

        bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(fallbackKey);
#endif
        }

        // ---- prompt: dark panel, white text, key cap (same look as the level 2 doors). Scales with the screen. ----
        static GUIStyle textStyle, keyStyle;

        void OnGUI()
        {
            if (!Someone() || Focused() != this) return;
            int size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * promptScale));
            if (textStyle == null)
            {
                textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
                keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            textStyle.fontSize = size;
            keyStyle.fontSize = size;
            textStyle.normal.textColor = Color.white;
            keyStyle.normal.textColor = new Color(0.04f, 0.05f, 0.13f);

            string label = isOpen ? closeLabel : openLabel;
            Vector2 textSize = textStyle.CalcSize(new GUIContent(label));
            float pad = size * 0.6f;
            float key = size * 1.5f;
            float w = pad + key + pad * 0.8f + textSize.x + pad;
            float h = key + pad;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);

            Color old = GUI.color;
            Fill(new Rect(panel.x - 3, panel.y - 3, panel.width + 6, panel.height + 6), new Color(0.55f, 0.23f, 0.86f, 0.95f));
            Fill(panel, new Color(0.04f, 0.05f, 0.13f, 0.92f));
            Rect keyRect = new Rect(panel.x + pad, panel.y + pad / 2f, key, key);
            Fill(new Rect(keyRect.x - 2, keyRect.y - 2, keyRect.width + 4, keyRect.height + 4), new Color(0.04f, 0.84f, 0f));
            Fill(keyRect, Color.white);
            GUI.color = old;
            GUI.Label(keyRect, "E", keyStyle);
            GUI.Label(new Rect(keyRect.xMax + pad * 0.8f, panel.y, textSize.x + 4, h), label, textStyle);
        }

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }
    }
}
