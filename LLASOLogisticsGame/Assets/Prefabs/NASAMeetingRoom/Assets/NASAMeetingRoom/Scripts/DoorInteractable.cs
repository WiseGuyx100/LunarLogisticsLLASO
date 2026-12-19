using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Hinged door for the NASA meeting room.
// Put on the door pivot (the placement object at the hinge). The pivot holds a
// trigger BoxCollider that says where the player can press E. The child "Leaf"
// rotates around the hinge and carries a solid BoxCollider, so it blocks the
// player while closed.
[DisallowMultipleComponent]
public class DoorInteractable : MonoBehaviour
{
    [Tooltip("Door panel that rotates around this pivot. Built by NASA Meeting Room > Build.")]
    public Transform leaf;

    [Tooltip("Local Y angle of the leaf when open. Set by the builder so the door swings into the room.")]
    public float openAngle = -90f;

    [Tooltip("Degrees per second while swinging.")]
    public float swingSpeed = 120f;

    [Tooltip("Used only when the new Input System is disabled.")]
    public KeyCode fallbackKey = KeyCode.E;

    [Tooltip("Tag on the player object. The CharacterController check is a fallback.")]
    public string playerTag = "Player";

    bool isOpen;
    bool playerInside;

    void Awake()
    {
        if (leaf == null)
        {
            Transform found = transform.Find("Leaf");
            if (found != null) leaf = found;
        }
    }

    void Update()
    {
        if (leaf == null) return;

        if (playerInside && InteractPressed())
            isOpen = !isOpen;

        Quaternion target = Quaternion.Euler(0f, isOpen ? openAngle : 0f, 0f);
        leaf.localRotation = Quaternion.RotateTowards(leaf.localRotation, target, swingSpeed * Time.deltaTime);
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other)) playerInside = true;
    }

    void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other)) playerInside = false;
    }

    bool IsPlayer(Collider other)
    {
        return other.CompareTag(playerTag) || other.GetComponentInParent<CharacterController>() != null;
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

    void OnGUI()
    {
        if (!playerInside) return;

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            fontSize = 18
        };
        style.normal.textColor = new Color(0.04f, 0.84f, 0f); // Pixel Packers green
        string text = isOpen ? "E to close door" : "E to open door";
        GUI.Label(new Rect(Screen.width / 2f - 120f, Screen.height - 120f, 240f, 32f), text, style);
    }
}
