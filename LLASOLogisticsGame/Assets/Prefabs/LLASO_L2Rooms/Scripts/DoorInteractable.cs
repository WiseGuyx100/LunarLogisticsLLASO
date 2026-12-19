using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LLASO.Rooms
{
    // Hinged door (single or double) for the LLASO level 2 rooms.
    // Sits on the "Door" object, which holds a trigger BoxCollider covering both sides of the opening.
    // Each leaf turns around its hinge (its parent) and has a solid BoxCollider, so it blocks the player when shut.
    [DisallowMultipleComponent]
    public class DoorInteractable : MonoBehaviour
    {
        [Tooltip("Door leaves. Each rotates around its parent hinge. Filled by LLASO > Build Level 2 Rooms.")]
        public Transform[] leaves = new Transform[0];

        [Tooltip("Local Y angle of each leaf when open. Set by the builder so the door swings into the room.")]
        public float[] openAngles = new float[0];

        [Tooltip("Degrees per second while swinging.")]
        public float swingSpeed = 120f;

        [Tooltip("Used only when the new Input System is disabled.")]
        public KeyCode fallbackKey = KeyCode.E;

        [Tooltip("Tag on the player object. A CharacterController on the player also counts.")]
        public string playerTag = "Player";

        [Tooltip("Prompt text height as a fraction of the screen height.")]
        [Range(0.02f, 0.08f)] public float promptScale = 0.038f;

        bool isOpen;
        int playersInside;

        void Update()
        {
            if (playersInside > 0 && InteractPressed()) isOpen = !isOpen;

            for (int i = 0; i < leaves.Length; i++)
            {
                if (leaves[i] == null) continue;
                float a = isOpen && i < openAngles.Length ? openAngles[i] : 0f;
                leaves[i].localRotation = Quaternion.RotateTowards(leaves[i].localRotation,
                    Quaternion.Euler(0f, a, 0f), swingSpeed * Time.deltaTime);
            }
        }

        void OnTriggerEnter(Collider other) { if (IsPlayer(other)) playersInside++; }
        void OnTriggerExit(Collider other) { if (IsPlayer(other)) playersInside = Mathf.Max(0, playersInside - 1); }
        void OnDisable() { playersInside = 0; }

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
            if (kb != null) return kb.eKey.wasPressedThisFrame;
            return false;
#else
            return Input.GetKeyDown(fallbackKey);
#endif
        }

        // ---- prompt: dark panel, white text, key cap. Scales with the screen. ----
        static GUIStyle textStyle, keyStyle;

        void OnGUI()
        {
            if (playersInside == 0) return;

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

            string label = isOpen ? "Close door" : "Open door";
            Vector2 textSize = textStyle.CalcSize(new GUIContent(label));
            float pad = size * 0.6f;
            float key = size * 1.5f;
            float w = pad + key + pad * 0.8f + textSize.x + pad;
            float h = key + pad;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);

            Color old = GUI.color;
            Fill(new Rect(panel.x - 3, panel.y - 3, panel.width + 6, panel.height + 6), new Color(0.55f, 0.23f, 0.86f, 0.95f)); // purple border
            Fill(panel, new Color(0.04f, 0.05f, 0.13f, 0.92f));                                                              // dark panel
            Rect keyRect = new Rect(panel.x + pad, panel.y + pad / 2f, key, key);
            Fill(new Rect(keyRect.x - 2, keyRect.y - 2, keyRect.width + 4, keyRect.height + 4), new Color(0.04f, 0.84f, 0f)); // green rim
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
