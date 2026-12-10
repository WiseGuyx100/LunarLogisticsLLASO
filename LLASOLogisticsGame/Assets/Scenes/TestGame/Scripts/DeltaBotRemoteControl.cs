// Pixel Packers - Delta Bot remote control (temporary "0" key, until the computer GUI is finished)
//
//   Press 0  ->  screen fades, your view jumps to the robot's front camera (fullscreen) and you drive it
//                W / S = forward / reverse     A / D = turn (it can spin on the spot)
//   Press 0  ->  screen fades, your normal first-person view and controls come straight back
//
// SETUP: put this file anywhere in Assets (NOT in an Editor folder). That's it.
//   It finds the robot by name ("DeltaAsset", "TransportBotNoFace"...) and adds itself at Play.
//   If you would rather tune the numbers in the Inspector, add the component to the DeltaAsset
//   prefab yourself: Add Component > Pixel Packers > Delta Bot Remote Control.
//
// FOR THE GUI LATER: skip the key and just call
//      DeltaBotRemoteControl.Selected = theBot;     // optional - which robot the 0 key / GUI should use
//      theBot.EnterRemote();   theBot.ExitRemote();   theBot.ToggleRemote();
//      theBot.IsRemoteActive
//
// Written for Unity 6 + the new Input System (falls back to the old Input Manager if that is all you have).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]                       // run after the player's scripts so our camera pose wins
[AddComponentMenu("Pixel Packers/Delta Bot Remote Control")]
public class DeltaBotRemoteControl : MonoBehaviour
{
    // ------------------------------------------------------------------ tweak these
    [Header("Driving (tuned for a 1 m wide robot)")]
    [Tooltip("Top speed going forward, metres / second (about a brisk walk).")]
    public float maxForwardSpeed = 3.0f;
    [Tooltip("Top speed in reverse, metres / second.")]
    public float maxReverseSpeed = 1.5f;
    [Tooltip("How quickly it speeds up (m/s per second). Low enough that boxes on the flatbed don't slide.")]
    public float acceleration = 5.0f;
    [Tooltip("How quickly it stops when you let go of W/S.")]
    public float braking = 9.0f;
    [Tooltip("Turn rate in degrees / second.")]
    public float turnSpeed = 90f;
    [Tooltip("How quickly the turning speeds up. Lower = smoother, higher = snappier.")]
    public float turnAcceleration = 300f;
    [Tooltip("Stops the robot skating sideways.")]
    public float sideGrip = 12f;

    [Header("Camera")]
    [Tooltip("Where the lens is, in the robot's own space (metres). Default = the small camera on the front.")]
    public Vector3 cameraLocalPosition = new Vector3(0f, 0.265f, 0.57f);
    public float cameraFieldOfView = 80f;
    [Tooltip("Seconds for each half of the fade to black when switching view.")]
    public float fadeTime = 0.15f;

    [Header("Options")]
    [Tooltip("Robot is locked in place (kinematic) while nobody is driving it, so it can't drift or get shoved around.")]
    public bool freezeWhenNotDriven = true;
    public bool showHint = true;

    // ------------------------------------------------------------------ shared
    public static DeltaBotRemoteControl Selected;                  // set by your GUI later (optional)
    static readonly List<DeltaBotRemoteControl> All = new List<DeltaBotRemoteControl>();
    static readonly string[] BotNames = { "DeltaAsset", "TransportBotNoFace", "TransportBot" };
    static bool sceneHooked;

    public bool IsRemoteActive { get { return remote; } }

    // ------------------------------------------------------------------ state
    Rigidbody rb;
    Transform camMount;
    readonly List<Transform> wheelsL = new List<Transform>();
    readonly List<Transform> wheelsR = new List<Transform>();
    const float WheelRadius = 0.065f;
    const float HalfTrack = 0.465f;
    float spinL, spinR, yawRate, throttle, steer, fade;
    bool remote, busy;

    FPSMovement fps;
    Camera cam;
    Vector3 camLocalPos; Quaternion camLocalRot; float camFov;
    bool fpsWasEnabled;
    CursorLockMode prevLock; bool prevCursorVisible;
    GUIStyle hintStyle, tagStyle;

    // ================================================================== startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); Selected = null; sceneHooked = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!sceneHooked) { sceneHooked = true; SceneManager.sceneLoaded += (s, m) => ScanForBots(); }
        ScanForBots();
    }

    static bool NameMatches(string n)
    {
        for (int i = 0; i < BotNames.Length; i++)
            if (n == BotNames[i] || n.StartsWith(BotNames[i] + " ") || n.StartsWith(BotNames[i] + "(")) return true;
        return false;
    }

    static void ScanForBots()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (!NameMatches(t.name)) continue;
            bool ancestorMatches = false;
            for (Transform p = t.parent; p != null; p = p.parent)
                if (NameMatches(p.name)) { ancestorMatches = true; break; }
            if (ancestorMatches) continue;                                   // only the robot's root
            if (t.GetComponentInParent<DeltaBotRemoteControl>() != null) continue;
            t.gameObject.AddComponent<DeltaBotRemoteControl>();
        }
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb == null) { rb = gameObject.AddComponent<Rigidbody>(); rb.mass = 60f; }
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.centerOfMass = new Vector3(0f, 0.12f, 0f);                       // low centre of mass = no tipping
        rb.maxDepenetrationVelocity = 1.5f;                                 // when it rolls into something, push apart SLOWLY (this stops the "jump")
        rb.maxAngularVelocity = 4f;                                         // can never spin wildly (this stops the "360")
        rb.isKinematic = freezeWhenNotDriven;

        if (GetComponentInChildren<Collider>() == null) AddFallbackCollider();

        camMount = new GameObject("RemoteCamMount").transform;
        camMount.SetParent(transform, false);
        camMount.localPosition = cameraLocalPosition;
        camMount.localRotation = Quaternion.identity;

        // wheel pivots made by the setup script (Wheel_xx_Pivot); each one spins around its own axle
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.StartsWith("Wheel_") || !t.name.EndsWith("_Pivot")) continue;
            if (transform.InverseTransformPoint(t.position).x < 0f) wheelsL.Add(t); else wheelsR.Add(t);
        }
    }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }

    void OnDisable()
    {
        All.Remove(this);
        if (Selected == this) Selected = null;
        if (remote) EndRemoteNow();                                         // never leave the player stuck in the robot's view
        fade = 0f; busy = false;
    }

    void AddFallbackCollider()
    {
        var rs = GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = new Bounds(transform.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
        foreach (var r in rs)
        {
            Vector3 c = r.bounds.center, e = r.bounds.extents;
            for (int i = 0; i < 8; i++)
                b.Encapsulate(transform.InverseTransformPoint(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
        }
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = b.center; box.size = b.size;
    }

    // ================================================================== public API
    public static void Select(DeltaBotRemoteControl bot) { Selected = bot; }
    public void EnterRemote() { if (!remote && !busy) StartCoroutine(EnterRoutine()); }
    public void ExitRemote() { if (remote && !busy) StartCoroutine(ExitRoutine()); }
    public void ToggleRemote() { if (remote) ExitRemote(); else EnterRemote(); }

    // ================================================================== per-frame
    void Update()
    {
        if (ZeroPressed() && ReferenceEquals(Resolve(), this)) ToggleRemote();
        ReadDriveInput();
        AnimateWheels();
    }

    void FixedUpdate()
    {
        if (!remote) return;
        float dt = Time.fixedDeltaTime;

        float target = throttle >= 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
        float rate = Mathf.Abs(throttle) > 0.01f ? acceleration : braking;

        Vector3 lv = transform.InverseTransformDirection(rb.linearVelocity);
        lv.z = Mathf.MoveTowards(lv.z, target, rate * dt);                  // uses the REAL speed, so no "wind-up" against walls
        lv.z = Mathf.Clamp(lv.z, -maxReverseSpeed, maxForwardSpeed);        // SPEED LIMIT: a bump can never make it faster than top speed
        lv.x = Mathf.MoveTowards(lv.x, 0f, sideGrip * dt);
        lv.y = Mathf.Min(lv.y, 0.5f);                                       // bumps can't throw it into the air (falling is untouched)
        rb.linearVelocity = transform.TransformDirection(lv);

        yawRate = Mathf.MoveTowards(yawRate, steer * turnSpeed, turnAcceleration * dt);
        // Turn by setting the spin speed (instead of teleporting the rotation). This resets any
        // extra spin a collision added, so the robot can't do a surprise 360.
        rb.angularVelocity = new Vector3(0f, yawRate * Mathf.Deg2Rad, 0f);
    }

    void LateUpdate()
    {
        if (!remote || cam == null) return;
        cam.transform.SetPositionAndRotation(camMount.position, camMount.rotation);
        cam.fieldOfView = cameraFieldOfView;
    }

    void AnimateWheels()
    {
        float v = remote ? transform.InverseTransformDirection(rb.linearVelocity).z : 0f;
        float w = remote ? yawRate * Mathf.Deg2Rad : 0f;
        float k = Mathf.Rad2Deg / WheelRadius * Time.deltaTime;
        spinL = Mathf.Repeat(spinL + (v + w * HalfTrack) * k, 360f);
        spinR = Mathf.Repeat(spinR + (v - w * HalfTrack) * k, 360f);
        for (int i = 0; i < wheelsL.Count; i++) wheelsL[i].localRotation = Quaternion.Euler(spinL, 0f, 0f);
        for (int i = 0; i < wheelsR.Count; i++) wheelsR[i].localRotation = Quaternion.Euler(spinR, 0f, 0f);
    }

    // ================================================================== enter / exit
    IEnumerator EnterRoutine()
    {
        busy = true;
        if (fps == null) fps = FindFirstObjectByType<FPSMovement>();
        if (fps == null) { Debug.LogWarning("[DeltaBot] No FPSMovement player found."); busy = false; yield break; }
        if (!fps.enabled) { busy = false; yield break; }                    // player is busy (e.g. driving the tug) - ignore
        Camera c = fps.GetComponentInChildren<Camera>();
        if (c == null) c = Camera.main;
        if (c == null) { Debug.LogWarning("[DeltaBot] No player camera found."); busy = false; yield break; }

        yield return Fade(0f, 1f);
        BeginRemoteNow(c);
        yield return Fade(1f, 0f);
        busy = false;
    }

    IEnumerator ExitRoutine()
    {
        busy = true;
        yield return Fade(0f, 1f);
        EndRemoteNow();
        yield return Fade(1f, 0f);
        busy = false;
    }

    IEnumerator Fade(float from, float to)
    {
        float d = Mathf.Max(0.0001f, fadeTime), t = 0f;
        while (t < d) { t += Time.unscaledDeltaTime; fade = Mathf.Lerp(from, to, t / d); yield return null; }
        fade = to;
    }

    void BeginRemoteNow(Camera c)
    {
        cam = c;
        camLocalPos = cam.transform.localPosition;
        camLocalRot = cam.transform.localRotation;
        camFov = cam.fieldOfView;

        fpsWasEnabled = fps.enabled;
        fps.enabled = false;                                                // player stops walking / looking

        prevLock = Cursor.lockState; prevCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;

        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        yawRate = 0f; throttle = 0f; steer = 0f;
        remote = true;
        LateUpdate();                                                       // first frame already shows the robot's view
    }

    void EndRemoteNow()
    {
        remote = false;
        throttle = 0f; steer = 0f; yawRate = 0f;
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
        if (freezeWhenNotDriven) rb.isKinematic = true;

        if (cam != null)                                                    // put the player's camera back exactly as it was
        {
            cam.transform.localPosition = camLocalPos;
            cam.transform.localRotation = camLocalRot;
            cam.fieldOfView = camFov;
        }
        if (fps != null) fps.enabled = fpsWasEnabled;

        Cursor.lockState = prevLock; Cursor.visible = prevCursorVisible;
        cam = null;
    }

    // ================================================================== which robot does "0" control?
    static DeltaBotRemoteControl Resolve()
    {
        for (int i = 0; i < All.Count; i++) if (All[i].remote || All[i].busy) return All[i];
        if (Selected != null && Selected.isActiveAndEnabled) return Selected;
        if (All.Count == 0) return null;
        var p = FindFirstObjectByType<FPSMovement>();
        if (p == null) return All[0];
        DeltaBotRemoteControl best = null; float bd = float.MaxValue;
        for (int i = 0; i < All.Count; i++)
        {
            float d = (All[i].transform.position - p.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = All[i]; }
        }
        return best;
    }

    // ================================================================== input
    static bool ZeroPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.digit0Key.wasPressedThisFrame || k.numpad0Key.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0);
#endif
    }

    void ReadDriveInput()
    {
        throttle = 0f; steer = 0f;
        if (!remote || busy) return;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return;
        if (k.wKey.isPressed || k.upArrowKey.isPressed) throttle += 1f;
        if (k.sKey.isPressed || k.downArrowKey.isPressed) throttle -= 1f;
        if (k.aKey.isPressed || k.leftArrowKey.isPressed) steer -= 1f;
        if (k.dKey.isPressed || k.rightArrowKey.isPressed) steer += 1f;
#else
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) throttle += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) throttle -= 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) steer -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) steer += 1f;
#endif
    }

    // ================================================================== tiny HUD + fade (IMGUI, works in any render pipeline)
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.depth = -1000;
        if (remote && showHint && fade < 0.5f)
        {
            if (hintStyle == null)
            {
                hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                tagStyle = new GUIStyle(hintStyle) { alignment = TextAnchor.MiddleLeft };
            }
            int fs = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.024f));
            hintStyle.fontSize = fs; tagStyle.fontSize = fs;

            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            float w = Screen.height * 0.9f, h = fs * 2.2f;
            Rect bar = new Rect((Screen.width - w) * 0.5f, Screen.height - h - Screen.height * 0.03f, w, h);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.18f, 0.72f, 0.88f, 1f);                  // brand cyan
            GUI.Label(bar, "W / S  drive      A / D  turn      0  exit camera", hintStyle);
            GUI.Label(new Rect(Screen.height * 0.03f, Screen.height * 0.03f, 400f, h), "\u25CF ROBOT CAM", tagStyle);
            GUI.color = old;
        }
        if (fade > 0.001f)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}