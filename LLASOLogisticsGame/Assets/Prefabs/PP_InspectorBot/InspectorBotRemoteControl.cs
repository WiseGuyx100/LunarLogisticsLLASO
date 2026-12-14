// InspectorBotRemoteControl.cs
// Remote control and first-person robot cam HUD for the Pixel Packers Inspector Bot (PP_InspectorBot).
// Press 0 from anywhere to take control. Press 0 again to release.
//
// Setup (no rebuild needed):
// 1. Add this script to the root object of the Inspector Bot (PP_InspectorBot) in the scene.
//    The root must sit on the floor with the robot facing +Z.
// 2. Optional: drag your player into "Player". If empty, the script finds the object tagged "Player",
//    then the first other CharacterController in the scene. The Console says which one it used.
// 3. Set Unit Name, Team Name and the team colours. Optionally drag a team logo into "Team Logo".
// 4. Driving values and the HUD style are already tuned for this robot's size. Adjust them in the Inspector if needed.
//
// How control works: the bot gets its own camera at its camera point. Taking control turns off every
// other camera and turns on the robot camera, then switches the player off. Releasing reverses all of it.
//
// Controls: W/S or Up/Down = drive, A/D or Left/Right = turn, 0 = take control / release.
// For a UI button later, call ToggleControl() (or TakeControl() / Release()) from the button's OnClick.

using System.Collections.Generic;
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class InspectorBotRemoteControl : MonoBehaviour, IRemoteRobot, IComputerLinkRobot
{
    [Header("Player")]
    [Tooltip("The player's root object. Leave empty to auto-find it (tag 'Player', or the first other CharacterController).")]
    public GameObject player;

    [Header("Computer Link")]
    [Tooltip("Untick this so the 0 key can only RELEASE control. The computer app starts control instead.")]
    public bool allowToggleKey = true;

    // The computer app checks this to know when you have left the robot
    public bool IsControlled { get { return occupied; } }

    [Header("Identity and HUD")]
    public string unitName = "INSPECTOR-01";
    public string teamName = "PIXEL PACKERS";
    public string roleLabel = "INSPECTOR BOT";
    public Texture2D teamLogo;

    [Header("Team Colours (Pixel Packers brand kit)")]
    [Tooltip("Main HUD colour: brackets, title, compass ticks.")]
    public Color primaryColor = new Color(0.176f, 0.722f, 0.878f);
    [Tooltip("Second HUD colour: heading readout, north marker, control labels.")]
    public Color accentColor = new Color(0.553f, 0.227f, 0.859f);
    [Tooltip("Third colour: team name and control-hint edge.")]
    public Color secondaryColor = new Color(0.039f, 0.839f, 0.000f);
    [Tooltip("Fourth colour: panel tint and the start of the speed and throttle gradient.")]
    public Color tertiaryColor = new Color(0.106f, 0.318f, 0.875f);

    [Header("Driving (tuned for this robot's size)")]
    [Tooltip("Top speed in metres per second.")]
    public float maxSpeed = 3.0f;
    [Tooltip("Lower = snappier acceleration and braking.")]
    public float speedSmoothTime = 0.30f;
    [Tooltip("Top turn rate in degrees per second.")]
    public float maxTurnRate = 100.0f;
    public float turnSmoothTime = 0.15f;
    public float gravity = -20f;
    [Tooltip("Set to -1 if the wheels spin the wrong way.")]
    public float wheelSpinSign = 1f;

    [Header("Body")]
    [Tooltip("Capsule radius for walls and other robots. Roughly half the robot's width.")]
    public float colliderRadius = 0.50f;
    [Tooltip("Capsule height. Must be at least twice the radius.")]
    public float colliderHeight = 1.25f;

    [Header("Robot Cam")]
    [Tooltip("Where the robot's camera sits, in its local space (metres). Origin on the floor, robot faces +Z.")]
    public Vector3 camPoint = new Vector3(0.00f, 1.10f, 0.90f);
    [Tooltip("Hide the whole robot while you are in control, so nothing sits in front of the view.")]
    public bool hideBodyWhileControlled = true;
    public float fpvFieldOfView = 70.0f;
    public float fpvNearClip = 0.05f;
    public float maxLeanDeg = 3.0f;
    public float maxPitchDeg = 1.5f;

    [Header("HUD Style (same layout on every robot, different feel)")]
    [Tooltip("0 = corner brackets, 1 = rotating dot ring, 2 = thick cross with diamond.")]
    public int reticleStyle = 1;
    [Tooltip("0 = plain panels, 1 = hazard stripes on the bottom panels.")]
    public int barStyle = 0;
    [Range(0f, 1f)] public float panelAlpha = 0.55f;
    [Range(0f, 1f)] public float scanlineAlpha = 0.30f;
    [Tooltip("How fast the sweep line crosses the screen.")]
    public float sweepSpeed = 0.45f;
    [Tooltip("Multiplier on the corner bracket and crosshair thickness.")]
    public float bracketThickness = 1.0f;
    [Tooltip("Multiplier on all HUD text size.")]
    public float textScale = 0.95f;

    CharacterController controller;
    Transform[] wheels;
    float[] wheelRadii;
    Transform camRig;
    Camera robotCam;
    Renderer[] allRenderers;
    readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    readonly List<Camera> camerasSwitchedOff = new List<Camera>();

    bool occupied;
    float verticalVelocity;
    float speed, speedVel;
    float turnRate, turnVel;
    float lean, pitch;
    float entryTime = -100f;

    Vector3 savedPlayerPos;
    Quaternion savedPlayerRot;

    Texture2D whiteTex, vignetteTex, scanTex, hazardTex;
    GUIStyle textStyle, titleStyle, rightStyle, centerStyle;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.radius = colliderRadius;
        controller.height = Mathf.Max(colliderHeight, colliderRadius * 2f);
        controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
        controller.stepOffset = 0.05f;

        // Turn off any collider on the root (for example a prefab BoxCollider), so it cannot fight the CharacterController.
        foreach (var c in GetComponents<Collider>())
            if (c != controller) c.enabled = false;

        // Wheels: the Wheel_XX objects, not their _Pivot parents. Robots without them simply do not spin anything.
        var foundWheels = new List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Wheel_") && !t.name.EndsWith("_Pivot")) foundWheels.Add(t);
        wheels = foundWheels.ToArray();
        wheelRadii = new float[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            var r = wheels[i].GetComponent<Renderer>();
            wheelRadii[i] = r != null ? Mathf.Max(r.bounds.extents.y, 0.01f) : 0.1f;
        }

        // Robot cam rig sits at the camera point and sways with the drive.
        camRig = new GameObject("RobotCam_Rig").transform;
        camRig.SetParent(transform, false);
        camRig.localPosition = camPoint;
        camRig.localRotation = Quaternion.identity;

        // The robot's own camera. It is separate from the player's camera, so nothing the player does can move it.
        var camGo = new GameObject("RobotCam");
        camGo.transform.SetParent(camRig, false);
        robotCam = camGo.AddComponent<Camera>();
        robotCam.depth = 100f;
        robotCam.fieldOfView = fpvFieldOfView;
        robotCam.nearClipPlane = fpvNearClip;
        robotCam.enabled = false;

        allRenderers = GetComponentsInChildren<Renderer>(true);

        BuildHudTextures();
    }

    void Start()
    {
        ResolvePlayer();
    }

    void Update()
    {
        // Each key press is handled by exactly one robot, once per frame, so several robots cannot cancel each other out.
        if (TogglePressed() && RobotControlHub.LastToggleFrame != Time.frameCount && (allowToggleKey || occupied))
        {
            if (RobotControlHub.Controlled == null || RobotControlHub.Controlled == (IRemoteRobot)this)
            {
                RobotControlHub.LastToggleFrame = Time.frameCount;
                ToggleControl();
            }
        }

        if (occupied)
        {
            Drive();
            UpdateCamPose();
        }
        else
        {
            Idle();
        }
    }

    void OnDisable()
    {
        // If the bot is switched off or destroyed while controlled, hand the player and cameras back.
        if (occupied) Release();
    }

    // ---- public control API (keybind today, UI button later)

    public void ToggleControl()
    {
        if (occupied) Release();
        else TakeControl();
    }

    public void TakeControl()
    {
        if (occupied) return;

        // Taking control of this bot drops control of any other bot first.
        if (RobotControlHub.Controlled != null && RobotControlHub.Controlled != (IRemoteRobot)this)
            RobotControlHub.Controlled.Release();

        ResolvePlayer();

        occupied = true;
        RobotControlHub.Controlled = this;
        entryTime = Time.time;
        verticalVelocity = 0f;
        speed = speedVel = 0f;
        turnRate = turnVel = 0f;

        // Switch the view: turn off every other camera, then turn on the robot camera.
        camerasSwitchedOff.Clear();
        foreach (var c in Camera.allCameras)
        {
            if (c != null && c != robotCam && c.enabled)
            {
                c.enabled = false;
                camerasSwitchedOff.Add(c);
            }
        }
        robotCam.enabled = true;

        if (hideBodyWhileControlled)
        {
            hiddenRenderers.Clear();
            foreach (var r in allRenderers)
            {
                if (r != null && r.enabled)
                {
                    r.enabled = false;
                    hiddenRenderers.Add(r);
                }
            }
        }

        // Switch the player off so its own controls cannot move it.
        if (player != null)
        {
            savedPlayerPos = player.transform.position;
            savedPlayerRot = player.transform.rotation;
            player.SetActive(false);
        }
    }

    public void Release()
    {
        if (!occupied) return;
        occupied = false;
        if (RobotControlHub.Controlled == (IRemoteRobot)this) RobotControlHub.Controlled = null;

        robotCam.enabled = false;

        foreach (var r in hiddenRenderers) if (r != null) r.enabled = true;
        hiddenRenderers.Clear();

        if (player != null)
        {
            player.transform.SetPositionAndRotation(savedPlayerPos, savedPlayerRot);
            player.SetActive(true);
        }

        // Turn the player's cameras back on, after the player is active again.
        foreach (var c in camerasSwitchedOff) if (c != null) c.enabled = true;
        camerasSwitchedOff.Clear();

        speed = turnRate = lean = pitch = 0f;
        if (camRig != null) camRig.localRotation = Quaternion.identity;
    }

    // Finds the player if it was not assigned in the Inspector. Logs what it picked, so setup problems are visible.
    void ResolvePlayer()
    {
        if (player != null) return;

        player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            foreach (var cc in FindObjectsOfType<CharacterController>())
            {
                if (cc == controller) continue;
                if (cc.GetComponent<IRemoteRobot>() != null) continue;
                player = cc.gameObject;
                break;
            }
        }

        if (player != null)
            Debug.Log("InspectorBotRemoteControl: using player '" + player.name + "'.", this);
        else
            Debug.LogWarning("InspectorBotRemoteControl: no player found. Assign one in the Inspector or tag it 'Player'. The bot will still be controllable.", this);
    }

    // ---- driving

    void Drive()
    {
        Vector2 input = DriveInput(); // x = turn, y = forward/back
        float dt = Time.deltaTime;

        // SmoothDamp gives the ramp-up, coasting and turn-in that make it feel fluid.
        speed = Mathf.SmoothDamp(speed, input.y * maxSpeed, ref speedVel, speedSmoothTime);
        turnRate = Mathf.SmoothDamp(turnRate, input.x * maxTurnRate, ref turnVel, turnSmoothTime);
        transform.Rotate(0f, turnRate * dt, 0f);

        UpdateVerticalVelocity();
        Vector3 velocity = transform.forward * speed + Vector3.up * verticalVelocity;
        controller.Move(velocity * dt);

        SpinWheels(speed * dt);
    }

    void Idle()
    {
        // Not driven: gravity only.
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
            float degrees = distance / wheelRadii[i] * Mathf.Rad2Deg * wheelSpinSign;
            wheels[i].Rotate(Vector3.right, degrees, Space.Self);
        }
    }

    // The camera sways into turns and dips under acceleration, like a camera on a moving rig.
    void UpdateCamPose()
    {
        float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
        float targetLean = -(turnRate / maxTurnRate) * maxLeanDeg;
        float targetPitch = (speed / maxSpeed) * maxPitchDeg;
        lean = Mathf.Lerp(lean, targetLean, k);
        pitch = Mathf.Lerp(pitch, targetPitch, k);
        camRig.localRotation = Quaternion.Euler(pitch, 0f, lean);
    }

    // ---- robot cam HUD (drawn only while in control)

    void OnGUI()
    {
        if (!occupied || whiteTex == null) return;
        EnsureStyles();

        float w = Screen.width, h = Screen.height;
        float u = h / 1080f;               // layout scales with screen height
        float fu = u * textScale;          // text scales with the style's text size
        float tile = 32f * u;              // hazard stripe period
        Color main = primaryColor;
        Color acc = accentColor;
        Color sec = secondaryColor;
        // Panels are a dark tint of the fourth colour so they sit in the palette.
        Color dark = new Color(tertiaryColor.r * 0.2f, tertiaryColor.g * 0.2f, tertiaryColor.b * 0.2f, panelAlpha);
        float m = 36f * u, len = 110f * u, t = Mathf.Max(2f, 3f * u * bracketThickness);
        float cx = w * 0.5f, cy = h * 0.5f;

        // Overlay: vignette, scanlines and a sweep line
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(0, 0, w, h), vignetteTex);
        GUI.color = new Color(1f, 1f, 1f, scanlineAlpha);
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, w, h), scanTex, new Rect(0, 0, 1, h / 4f));
        GUI.color = Color.white;
        float sweepY = Mathf.Repeat(Time.time * sweepSpeed, 1f) * h;
        Fill(0, sweepY - 40f * u, w, 40f * u, new Color(main.r, main.g, main.b, 0.04f));
        Fill(0, sweepY, w, 2f * u, new Color(main.r, main.g, main.b, 0.18f));

        // Corner brackets
        Corner(m, m, len, t, 1, 1, main);
        Corner(w - m, m, len, t, -1, 1, main);
        Corner(m, h - m, len, t, 1, -1, main);
        Corner(w - m, h - m, len, t, -1, -1, main);

        // Centre reticle
        float gap = 8f * u, arm = 16f * u, ct = Mathf.Max(2f, 2f * u * bracketThickness);
        float pulse = 40f * u + Mathf.Sin(Time.time * 3f) * 4f * u;
        if (reticleStyle == 2)
        {
            float thick = ct * 2.5f;
            Fill(cx - gap - arm, cy - thick * 0.5f, arm, thick, main);
            Fill(cx + gap, cy - thick * 0.5f, arm, thick, main);
            Fill(cx - thick * 0.5f, cy - gap - arm, thick, arm, main);
            Fill(cx - thick * 0.5f, cy + gap, thick, arm, main);
            Matrix4x4 prev = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, cy));
            Fill(cx - 6f * u, cy - 6f * u, 12f * u, 12f * u, acc);
            GUI.matrix = prev;
        }
        else
        {
            Fill(cx - gap - arm, cy - ct * 0.5f, arm, ct, main);
            Fill(cx + gap, cy - ct * 0.5f, arm, ct, main);
            Fill(cx - ct * 0.5f, cy - gap - arm, ct, arm, main);
            Fill(cx - ct * 0.5f, cy + gap, ct, arm, main);
            if (reticleStyle == 1)
            {
                for (int i = 0; i < 24; i++)
                {
                    float a = (i * 15f + Time.time * 60f) * Mathf.Deg2Rad;
                    float dx = cx + Mathf.Cos(a) * pulse;
                    float dy = cy + Mathf.Sin(a) * pulse;
                    bool bright = i % 6 == 0;
                    Fill(dx - 3f * u, dy - 3f * u, 6f * u, 6f * u, bright ? main : new Color(main.r, main.g, main.b, 0.5f));
                }
            }
            else
            {
                float bl = 12f * u;
                Corner(cx - pulse, cy - pulse, bl, t, 1, 1, main);
                Corner(cx + pulse, cy - pulse, bl, t, -1, 1, main);
                Corner(cx - pulse, cy + pulse, bl, t, 1, -1, main);
                Corner(cx + pulse, cy + pulse, bl, t, -1, -1, main);
            }
        }

        // Top-left: unit identity panel
        float px = m + 24f * u, py = m + 24f * u, pw = 440f * u, ph = 120f * u;
        Fill(px, py, pw, ph, dark);
        Fill(px, py, 4f * u, ph, main);
        Fill(px + pw - 14f * u, py + 8f * u, 6f * u, 6f * u, acc);
        float tx = px + 18f * u;
        if (teamLogo != null)
        {
            float logo = 84f * u;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(px + 18f * u, py + 18f * u, logo, logo), teamLogo, ScaleMode.ScaleToFit, true);
            tx = px + logo + 36f * u;
        }
        titleStyle.fontSize = Mathf.RoundToInt(34f * fu);
        titleStyle.normal.textColor = main;
        GUI.Label(new Rect(tx, py + 12f * u, pw, 44f * u), "UNIT " + unitName, titleStyle);
        textStyle.fontSize = Mathf.RoundToInt(20f * fu);
        textStyle.normal.textColor = sec;
        GUI.Label(new Rect(tx, py + 58f * u, pw, 28f * u), teamName, textStyle);
        textStyle.normal.textColor = acc;
        GUI.Label(new Rect(tx, py + 84f * u, pw, 26f * u), roleLabel + " // ROBOT CAM", textStyle);

        // Top-right: REC indicator and clock
        bool blink = Mathf.Sin(Time.time * 4f) > 0f;
        rightStyle.fontSize = Mathf.RoundToInt(24f * fu);
        rightStyle.normal.textColor = blink ? new Color(1f, 0.25f, 0.25f) : new Color(0.5f, 0.15f, 0.15f);
        GUI.Label(new Rect(w - m - 24f * u - 360f * u, m + 24f * u, 360f * u, 30f * u), "REC", rightStyle);
        textStyle.fontSize = Mathf.RoundToInt(20f * fu);
        textStyle.normal.textColor = Color.white;
        rightStyle.fontSize = Mathf.RoundToInt(20f * fu);
        rightStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(w - m - 24f * u - 360f * u, m + 58f * u, 360f * u, 26f * u),
                  DateTime.Now.ToString("yyyy-MM-dd  HH:mm:ss"), rightStyle);

        // Top-centre: compass tape with 8-point names
        DrawCompassTape(cx, m + 24f * u, u, fu, main, acc);

        // Right edge: throttle gauge (real speed, same gradient as the speed bar)
        int segs = 20;
        float gx = w - m - 40f * u, gTop = h * 0.3f, gBottom = h * 0.7f;
        float segH = (gBottom - gTop) / segs;
        float thr = Mathf.Clamp01(Mathf.Abs(speed) / maxSpeed);
        int litSegs = Mathf.RoundToInt(thr * segs);
        for (int i = 0; i < segs; i++)
        {
            float y = gBottom - (i + 1) * segH + 2f * u;
            Color c = i < litSegs
                ? SegmentColor(Mathf.RoundToInt(i * 9f / (segs - 1)))
                : new Color(1f, 1f, 1f, 0.1f);
            Fill(gx, y, 14f * u, segH - 3f * u, c);
        }
        textStyle.fontSize = Mathf.RoundToInt(16f * fu);
        textStyle.normal.textColor = acc;
        GUI.Label(new Rect(gx - 60f * u, gTop - 30f * u, 90f * u, 24f * u), "THR", textStyle);
        GUI.Label(new Rect(gx - 60f * u, gBottom + 6f * u, 90f * u, 24f * u),
                  Mathf.RoundToInt(thr * 100f) + "%", textStyle);

        // Bottom-left: telemetry line and speed readout
        float bw = 360f * u, bh = 110f * u;
        float bx = m + 24f * u, by = h - m - 24f * u - bh;
        Vector3 p = transform.position;
        textStyle.fontSize = Mathf.RoundToInt(18f * fu);
        textStyle.normal.textColor = sec;
        GUI.Label(new Rect(bx, by - 30f * u, bw * 2f, 24f * u),
                  "X " + p.x.ToString("000.0") + "   Z " + p.z.ToString("000.0") +
                  "   YAW " + transform.eulerAngles.y.ToString("000.0"), textStyle);
        Fill(bx, by, bw, bh, dark);
        Fill(bx, by, 4f * u, bh, main);
        if (barStyle == 1) DrawHazard(bx, by - 10f * u, bw, 8f * u, tile);
        textStyle.fontSize = Mathf.RoundToInt(18f * fu);
        textStyle.normal.textColor = acc;
        GUI.Label(new Rect(bx + 18f * u, by + 12f * u, bw, 24f * u), "GROUND SPEED", textStyle);
        titleStyle.fontSize = Mathf.RoundToInt(34f * fu);
        titleStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(bx + 18f * u, by + 34f * u, bw, 44f * u), Mathf.Abs(speed).ToString("0.0") + " m/s", titleStyle);
        float segW = (bw - 36f * u) / 10f;
        int speedSegs = Mathf.RoundToInt(thr * 10f);
        for (int i = 0; i < 10; i++)
        {
            Fill(bx + 18f * u + i * segW, by + bh - 22f * u, segW - 4f * u, 10f * u,
                 i < speedSegs ? SegmentColor(i) : new Color(1f, 1f, 1f, 0.12f));
        }

        // Bottom-right: control hints
        float rx = w - m - 24f * u - 320f * u, ry = h - m - 24f * u - bh;
        Fill(rx, ry, 320f * u, bh, dark);
        Fill(rx + 316f * u, ry, 4f * u, bh, sec);
        if (barStyle == 1) DrawHazard(rx, ry - 10f * u, 320f * u, 8f * u, tile);
        rightStyle.fontSize = Mathf.RoundToInt(20f * fu);
        rightStyle.normal.textColor = Color.white;
        GUI.Label(new Rect(rx + 16f * u, ry + 14f * u, 280f * u, 26f * u), "W / S   DRIVE", rightStyle);
        GUI.Label(new Rect(rx + 16f * u, ry + 46f * u, 280f * u, 26f * u), "A / D   TURN", rightStyle);
        rightStyle.normal.textColor = acc;
        GUI.Label(new Rect(rx + 16f * u, ry + 78f * u, 280f * u, 26f * u), "0   RELEASE CONTROL", rightStyle);

        // Link-established typewriter message
        float age = Time.time - entryTime;
        if (age < 3f)
        {
            float alpha = age < 2.2f ? 1f : Mathf.Clamp01(1f - (age - 2.2f) / 0.8f);
            string msg = "ROBOT LINK ESTABLISHED // " + unitName;
            int shown = Mathf.Min(msg.Length, Mathf.FloorToInt(age * 28f));
            bool cursor = Mathf.Sin(Time.time * 10f) > 0f;
            string text = msg.Substring(0, shown) + (shown < msg.Length && cursor ? "_" : "");
            centerStyle.fontSize = Mathf.RoundToInt(26f * fu);
            centerStyle.normal.textColor = new Color(main.r, main.g, main.b, alpha);
            GUI.Label(new Rect(0, h * 0.78f, w, 40f * u), text, centerStyle);
        }

        GUI.color = Color.white;
    }

    // Tape compass: heading scrolls under a fixed centre marker. Major ticks every 45 degrees carry 8-point names.
    void DrawCompassTape(float cx, float y, float u, float fu, Color main, Color acc)
    {
        float heading = transform.eulerAngles.y;   // 0 = +Z (north), increases clockwise
        float pxPerDeg = 5f * u;
        string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        centerStyle.fontSize = Mathf.RoundToInt(18f * fu);
        for (float a = Mathf.Floor((heading - 45f) / 5f) * 5f; a <= heading + 45f; a += 5f)
        {
            float d = Mathf.DeltaAngle(heading, a);
            if (Mathf.Abs(d) > 45f) continue;

            int norm = ((Mathf.RoundToInt(a) % 360) + 360) % 360;
            bool major = norm % 45 == 0;
            bool mid = norm % 15 == 0;
            float x = cx + d * pxPerDeg;
            float tickH = major ? 18f * u : (mid ? 12f * u : 6f * u);
            Color c = norm == 0 ? acc : (major ? main : new Color(main.r, main.g, main.b, 0.6f));
            Fill(x - u, y, Mathf.Max(2f, 2f * u), tickH, c);

            if (major)
            {
                centerStyle.normal.textColor = norm == 0 ? acc : Color.white;
                GUI.Label(new Rect(x - 40f * u, y + 20f * u, 80f * u, 24f * u), names[norm / 45], centerStyle);
            }
        }

        // Fixed centre marker
        Fill(cx - 2f * u, y - 10f * u, 4f * u, 8f * u, acc);

        // Readout: 8-point direction and degrees
        int hdg = Mathf.RoundToInt(heading) % 360;
        string dir = names[Mathf.RoundToInt(heading / 45f) % 8];
        centerStyle.fontSize = Mathf.RoundToInt(22f * fu);
        centerStyle.normal.textColor = acc;
        GUI.Label(new Rect(cx - 140f * u, y + 48f * u, 280f * u, 28f * u),
                  dir + "  " + hdg.ToString("000") + "°", centerStyle);
    }

    // Speed bar and throttle run through the first three colours across 10 steps.
    Color SegmentColor(int i)
    {
        float t = Mathf.Clamp01(i / 9f);
        return t < 0.5f
            ? Color.Lerp(tertiaryColor, primaryColor, t * 2f)
            : Color.Lerp(primaryColor, accentColor, (t - 0.5f) * 2f);
    }

    void DrawHazard(float x, float y, float w, float h, float tile)
    {
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(new Rect(x, y, w, h), hazardTex, new Rect(0f, 0f, w / tile, h / tile));
    }

    void Corner(float x, float y, float len, float t, float sx, float sy, Color c)
    {
        // (x, y) is the corner point; sx and sy say which way the two arms run.
        Fill(sx > 0 ? x : x - len, sy > 0 ? y : y - t, len, t, c);
        Fill(sx > 0 ? x : x - t, sy > 0 ? y : y - len, t, len, c);
    }

    void Fill(float x, float y, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(x, y, w, h), whiteTex);
        GUI.color = Color.white;
    }

    void EnsureStyles()
    {
        if (textStyle != null) return;
        textStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        titleStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleLeft };
        rightStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleRight };
        centerStyle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter };
    }

    void BuildHudTextures()
    {
        whiteTex = new Texture2D(1, 1) { wrapMode = TextureWrapMode.Clamp };
        whiteTex.SetPixel(0, 0, Color.white);
        whiteTex.Apply();

        // Soft dark vignette around the edges
        const int s = 256;
        vignetteTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - s * 0.5f) / (s * 0.5f);
                float dy = (y - s * 0.5f) / (s * 0.5f);
                float r = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.6f) / 0.4f);
                vignetteTex.SetPixel(x, y, new Color(0f, 0f, 0f, r * r * 0.7f));
            }
        vignetteTex.Apply();

        // One line every 4 pixels, repeated over the screen. Its strength is set by scanlineAlpha in OnGUI.
        scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point
        };
        for (int y = 0; y < 4; y++)
            scanTex.SetPixel(0, y, y == 0 ? new Color(0f, 0f, 0f, 1f) : new Color(0f, 0f, 0f, 0f));
        scanTex.Apply();

        // Hazard stripes in the accent colour and black
        hazardTex = new Texture2D(64, 64, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point
        };
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                hazardTex.SetPixel(x, y, ((x + y) / 16) % 2 == 0 ? accentColor : new Color(0f, 0f, 0f, 1f));
        hazardTex.Apply();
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
