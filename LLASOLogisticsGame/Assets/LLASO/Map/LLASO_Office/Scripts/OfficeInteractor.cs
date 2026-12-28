using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LLASO.Office
{
    // Anything in the office the player can aim at and press E on (badge readers, blinds, the red button, the light switch).
    public interface IOfficeInteractable
    {
        string Prompt { get; }   // e.g. "Lower blinds"
        void Interact();
    }

    // One per office (on LLASO_Office). Casts a ray from the main camera, shows a prompt when it hits an
    // IOfficeInteractable within reach, and calls Interact() when E is pressed.
    // It ignores trigger colliders, so door zones never block the ray. The team's own ComputerScreen is not touched.
    [DisallowMultipleComponent]
    public class OfficeInteractor : MonoBehaviour
    {
        [Tooltip("How far the player can reach, in metres.")]
        public float reach = 3f;

        [Tooltip("Used only when the new Input System is disabled.")]
        public KeyCode fallbackKey = KeyCode.E;

        [Tooltip("Prompt text height as a fraction of the screen height.")]
        [Range(0.02f, 0.08f)] public float promptScale = 0.038f;

        IOfficeInteractable current;

        void Update()
        {
            current = null;
            Camera cam = Camera.main;
            if (cam == null) return;
            RaycastHit hit;
            if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, reach, ~0, QueryTriggerInteraction.Ignore))
                return;
            current = hit.collider.GetComponentInParent<IOfficeInteractable>();
            if (current != null && Pressed()) current.Interact();
        }

        bool Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(fallbackKey);
#endif
        }

        // ---- prompt: dark panel, white text, white E key cap (same look as the level 2 doors) ----
        static GUIStyle textStyle, keyStyle;

        void OnGUI()
        {
            if (current == null) return;
            string label = current.Prompt;
            if (string.IsNullOrEmpty(label)) return;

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
