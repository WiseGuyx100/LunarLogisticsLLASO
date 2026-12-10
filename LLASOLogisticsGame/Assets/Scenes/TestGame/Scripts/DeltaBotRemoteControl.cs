// DeltaBotRemoteControl.cs
// Press 0 near the Transport Bot to get into it. The player disappears, the camera
// moves behind the bot, and WASD drives it. Press 0 again to get out.
//
// Setup:
// 1. Build the prefab: menu Pixel Packers > Build Transport Bot Prefab.
// 2. Drag TransportBotNoFace.prefab into the scene.
// 3. Add this script to the bot's root object (TransportBotNoFace).
// 4. Drag your Player GameObject into the "Player" slot, or tag the player "Player".
// 5. Optional: drag your player's camera into "Player Camera". Otherwise Camera.main is used.
//
// Controls while driving: W/S (or Up/Down) = forward/back, A/D (or Left/Right) = turn, 0 = get out.

using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class DeltaBotRemoteControl : MonoBehaviour
{
    [Header("Player")]
    public GameObject player;
    public Camera playerCamera;
    [Tooltip("How close (metres) the player must be to press 0 and get in.")]
    public float enterDistance = 3f;
    [Tooltip("How far (metres) to the robot's right the player appears when getting out.")]
    public float exitDistance = 1.5f;

    [Header("Driving")]
    public float moveSpeed = 4f;
    public float turnSpeed = 110f;
    public float gravity = -20f;
    [Tooltip("Set to -1 if the wheels spin the wrong way.")]
    public float wheelSpinSign = 1f;

    [Header("Chase Camera")]
    [Tooltip("Camera position relative to the bot. The bot faces +Z, so negative Z is behind it.")]
    public Vector3 cameraOffset = new Vector3(0f, 2.2f, -4f);
    public float cameraLookHeight = 0.6f;
    public float cameraSmoothing = 8f;

    CharacterController controller;
    Transform[] wheels;
    float[] wheelRadii;
    bool occupied;
    float verticalVelocity;
    Camera cam;
    Transform savedCamParent;
    Vector3 savedCamLocalPos;
    Quaternion savedCamLocalRot;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.center = new Vector3(0f, 0.5f, 0f);
        controller.height = 1f;
        controller.radius = 0.5f;
        controller.stepOffset = 0.05f;

        // The prefab has a BoxCollider on its root. The CharacterController replaces it,
        // and keeping both would make the bot collide with itself.
        foreach (var c in GetComponents<Collider>())
            if (c != controller) c.enabled = false;

        // Find the wheels (the Wheel_XX objects, not their _Pivot parents).
        var found = new System.Collections.Generic.List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>())
            if (t.name.StartsWith("Wheel_") && !t.name.EndsWith("_Pivot")) found.Add(t);

        wheels = found.ToArray();
        wheelRadii = new float[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            var r = wheels[i].GetComponent<Renderer>();
            wheelRadii[i] = r != null ? Mathf.Max(r.bounds.extents.y, 0.01f) : 0.1f;
        }
    }

    void Start()
    {
        if (player == null) player = GameObject.FindWithTag("Player");
        if (player == null)
            Debug.LogError("DeltaBotRemoteControl: no Player assigned and no object tagged 'Player'.");
    }

    void Update()
    {
        if (player == null) return;

        if (TogglePressed())
        {
            if (occupied) GetOut();
            else if (PlayerInRange()) GetIn();
        }

        if (occupied) Drive();
        else Idle();
    }

    void LateUpdate()
    {
        if (!occupied || cam == null) return;

        Vector3 wantedPos = transform.TransformPoint(cameraOffset);
        float t = 1f - Mathf.Exp(-cameraSmoothing * Time.deltaTime);
        cam.transform.position = Vector3.Lerp(cam.transform.position, wantedPos, t);

        Vector3 lookTarget = transform.position + Vector3.up * cameraLookHeight;
        cam.transform.rotation = Quaternion.LookRotation(lookTarget - cam.transform.position);
    }

    void OnGUI()
    {
        if (player == null) return;

        if (occupied)
            GUI.Label(new Rect(10, 10, 420, 20), "Driving DeltaBot: W/S move, A/D turn, 0 to get out");
        else if (PlayerInRange())
            GUI.Label(new Rect(10, 10, 420, 20), "Press 0 to get into DeltaBot");
    }

    // ---- getting in and out

    bool PlayerInRange()
    {
        Vector3 a = transform.position;
        Vector3 b = player.transform.position;
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b) <= enterDistance;
    }

    void GetIn()
    {
        cam = playerCamera != null ? playerCamera : Camera.main;
        if (cam != null)
        {
            // Remember where the camera lived so it can go back there on exit.
            savedCamParent = cam.transform.parent;
            savedCamLocalPos = cam.transform.localPosition;
            savedCamLocalRot = cam.transform.localRotation;
            // Detach it first, so it keeps working after the player is hidden.
            cam.transform.SetParent(null, true);
        }

        player.SetActive(false);
        verticalVelocity = 0f;
        occupied = true;
    }

    void GetOut()
    {
        // Put the player on the ground to the robot's right, outside its footprint.
        Vector3 exit = transform.position + transform.right * exitDistance;
        if (Physics.Raycast(exit + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f))
            exit = hit.point;

        player.transform.position = exit;
        player.SetActive(true);

        if (cam != null)
        {
            cam.transform.SetParent(savedCamParent, false);
            cam.transform.localPosition = savedCamLocalPos;
            cam.transform.localRotation = savedCamLocalRot;
        }

        occupied = false;
    }

    // ---- driving

    void Drive()
    {
        Vector2 input = DriveInput(); // x = turn, y = forward/back

        transform.Rotate(0f, input.x * turnSpeed * Time.deltaTime, 0f);

        UpdateVerticalVelocity();
        Vector3 velocity = transform.forward * (input.y * moveSpeed) + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);

        SpinWheels(input.y * moveSpeed * Time.deltaTime);
    }

    void Idle()
    {
        // Not driven: just let gravity keep the bot on the ground.
        UpdateVerticalVelocity();
        controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
    }

    void UpdateVerticalVelocity()
    {
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
    }

    void SpinWheels(float distance)
    {
        for (int i = 0; i < wheels.Length; i++)
        {
            // Arc length / radius gives the rotation angle in radians.
            float degrees = distance / wheelRadii[i] * Mathf.Rad2Deg * wheelSpinSign;
            wheels[i].Rotate(Vector3.right, degrees, Space.Self);
        }
    }

    // ---- input (works with the legacy Input Manager and the new Input System)

    static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        return kb != null && (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0);
#endif
    }

    static Vector2 DriveInput()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return Vector2.zero;
        float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
#else
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
    }
}