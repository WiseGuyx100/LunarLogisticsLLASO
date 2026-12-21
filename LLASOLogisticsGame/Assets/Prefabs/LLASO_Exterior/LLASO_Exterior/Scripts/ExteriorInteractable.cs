using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LLASO.Exterior
{
    // Base for everything in the exterior pack that reacts to E: the sign-off kiosk, the yard gate and the side exit door.
    // Sits on an object with a trigger collider. Only one interactable (the one the camera looks at most directly)
    // shows its prompt and answers E at a time, the same way the open-area doors work.
    public abstract class ExteriorInteractable : MonoBehaviour
    {
        [Tooltip("Used only when the new Input System is disabled.")]
        public KeyCode fallbackKey = KeyCode.E;
        [Tooltip("Tag on the player object. A CharacterController on the player also counts.")]
        public string playerTag = "Player";
        [Tooltip("Prompt text height as a fraction of the screen height.")]
        [Range(0.02f, 0.08f)] public float promptScale = 0.038f;

        protected int playersInside;
        protected Transform player;
        string flash;
        float flashUntil;

        static readonly List<ExteriorInteractable> inRange = new List<ExteriorInteractable>();
        static ExteriorInteractable focused;
        static int focusFrame = -1;

        // Text next to the E key. Return null to show no prompt.
        protected abstract string Label { get; }
        // False shows the label as a notice with no key (for example "Gate locked").
        protected virtual bool ShowKey { get { return true; } }
        protected abstract void Interact();

        protected virtual void Update()
        {
            if (playersInside > 0 && Focused() == this && InteractPressed()) Interact();
        }

        // Shows a short message in place of the prompt (for example why a shipment can't be submitted yet).
        public void Flash(string message, float seconds = 2.5f)
        {
            flash = message;
            flashUntil = Time.unscaledTime + seconds;
        }

        protected virtual void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other)) return;
            playersInside++;
            player = other.transform;
            if (!inRange.Contains(this)) inRange.Add(this);
            focusFrame = -1;
        }

        protected virtual void OnTriggerExit(Collider other)
        {
            if (!IsPlayer(other)) return;
            playersInside = Mathf.Max(0, playersInside - 1);
            if (playersInside == 0) { inRange.Remove(this); player = null; focusFrame = -1; }
        }

        protected virtual void OnDisable() { playersInside = 0; player = null; inRange.Remove(this); focusFrame = -1; }

        public bool PlayerNearby { get { return playersInside > 0; } }

        static ExteriorInteractable Focused()
        {
            if (focusFrame == Time.frameCount) return focused;
            focusFrame = Time.frameCount;
            focused = null;
            float best = float.MaxValue;
            Camera cam = Camera.main;
            for (int i = inRange.Count - 1; i >= 0; i--)
            {
                ExteriorInteractable d = inRange[i];
                if (d == null || d.playersInside == 0) { inRange.RemoveAt(i); continue; }
                Vector3 target = d.FocusPoint();
                Vector3 eye = cam != null ? cam.transform.position : (d.player != null ? d.player.position : target);
                Vector3 to = target - eye;
                float dist = to.magnitude;
                float facing = cam != null && dist > 0.01f ? Vector3.Dot(cam.transform.forward, to / dist) : 0f;
                float score = dist - facing * 6f;
                if (score < best) { best = score; focused = d; }
            }
            return focused;
        }

        protected virtual Vector3 FocusPoint()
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

        protected bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(fallbackKey);
#endif
        }

        // ---- prompt: dark panel, white text, key cap (same look as the other LLASO doors). Scales with the screen. ----
        static GUIStyle textStyle, keyStyle;

        protected virtual void OnGUI()
        {
            if (playersInside == 0 || Focused() != this) return;
            bool flashing = flash != null && Time.unscaledTime < flashUntil;
            string label = flashing ? flash : Label;
            if (string.IsNullOrEmpty(label)) return;
            bool key = !flashing && ShowKey;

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

            Vector2 textSize = textStyle.CalcSize(new GUIContent(label));
            float pad = size * 0.6f;
            float keyW = key ? size * 1.5f : 0f;
            float w = pad + (key ? keyW + pad * 0.8f : 0f) + textSize.x + pad;
            float h = size * 1.5f + pad;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);

            Color old = GUI.color;
            Color edge = flashing || !key ? new Color(1f, 0.69f, 0.08f, 0.95f) : new Color(0.55f, 0.23f, 0.86f, 0.95f);
            Fill(new Rect(panel.x - 3, panel.y - 3, panel.width + 6, panel.height + 6), edge);
            Fill(panel, new Color(0.04f, 0.05f, 0.13f, 0.92f));
            float tx = panel.x + pad;
            if (key)
            {
                Rect keyRect = new Rect(panel.x + pad, panel.y + pad / 2f, keyW, keyW);
                Fill(new Rect(keyRect.x - 2, keyRect.y - 2, keyRect.width + 4, keyRect.height + 4), new Color(0.04f, 0.84f, 0f));
                Fill(keyRect, Color.white);
                GUI.color = old;
                GUI.Label(keyRect, "E", keyStyle);
                tx = keyRect.xMax + pad * 0.8f;
            }
            GUI.color = old;
            GUI.Label(new Rect(tx, panel.y, textSize.x + 4, h), label, textStyle);
        }

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }
    }
}
