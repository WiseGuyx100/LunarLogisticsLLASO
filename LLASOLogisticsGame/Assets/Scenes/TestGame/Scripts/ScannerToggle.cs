using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Puts the scanner away / takes it out (key 1 or the top gamepad button).
//
// NEW: the scanner model now has its own screen on top of it.
//   - nothing happening  -> black screen with white "SCAN ANYTHING" text
//   - scan worked        -> green screen with a check mark
//   - nothing scanned    -> red screen with an X
// The screen, the textures and the "held in your hand" position are all set up
// by this script when you press Play. You only have to drag the model into the
// Scanner slot below.
public class ScannerToggle : MonoBehaviour
{
    [Header("Drag your scanner here (the NewScanner model)")]
    public GameObject scanner;

    [Header("Does the scanner start out showing?")]
    public bool startEquipped = true;

    [Header("Animation")]
    public float hideDistance = 0.6f;  // how far down it slides
    public float slideSpeed = 8f;      // higher = faster

    [Header("Scanner screen")]
    public bool buildScreen = true;
    public float resultSeconds = 2.5f;                  // how long the green / red screen stays
    public Color idleColor = Color.black;
    public Color successColor = new Color32(22, 163, 74, 255);
    public Color failColor = new Color32(220, 38, 38, 255);

    [Header("Screen fine-tuning (only if it looks off)")]
    [Range(0.6f, 1f)] public float screenFit = 0.94f;   // 1 = fills the whole recess
    public Vector2 screenNudge = Vector2.zero;          // move the picture (fractions of the screen size)
    public bool screenUpsideDown = false;
    public bool screenOnOppositeSide = false;
    public bool screenOnOppositeEnd = false;             // use if the picture sits too far toward the nose

    [Header("Hold the scanner in the player's hand automatically")]
    public bool autoPlaceInHand = true;                 // untick to place it yourself in the editor
    public Vector3 handPosition = new Vector3(0.11f, -0.13f, 0.42f);  // where the screen sits (camera space)
    public Vector3 handRotation = new Vector3(18f, 10f, -5f);         // tilt toward the player
    public float screenHeightMeters = 0.14f;            // how big the screen is in the world
    [Range(0f, 2f)] public float handSway = 1f;         // how much it lags behind when you look around
    public float handBob = 1f;                          // gentle breathing movement (0 = off)

    [Header("Scanner textures (filled in for you in the editor)")]
    public bool applyLook = true;
    public Texture2D baseColor;
    public Texture2D normalMap;
    public Texture2D metallicSmooth;
    public Texture2D occlusion;
    public Material scannerMaterial;

    private InputAction toggleAction;
    private bool isEquipped;
    public bool IsEquipped { get { return isEquipped; } }
    private Vector3 equippedPosition;
    private Vector3 hiddenPosition;
    private Quaternion baseLocalRotation;
    private Vector3 lastCamEuler;
    private Vector2 swayAngles;
    private Transform camT;

    // ---------- screen state ----------
    private enum ScreenState { Idle, Success, Fail }
    private ScreenState state = ScreenState.Idle;
    private float stateStart;

    private RectTransform screenRoot;
    private Image bg;
    private GameObject idleGroup, okGroup, failGroup;
    private RectTransform sweepLine, bracketBox, okIcon, failIcon;
    private TextMeshProUGUI scanText, okTitle, okDetail, failTitle, failDetail;
    private float canvasW = 480f, canvasH = 1600f;

    private static Sprite whiteSprite, pillSprite, ringSprite, discSprite;

    public bool HasScreen { get { return screenRoot != null; } }

    void Awake()
    {
        toggleAction = new InputAction(
            "ToggleScanner",
            InputActionType.Button,
            "<Keyboard>/1");
        toggleAction.AddBinding("<Gamepad>/buttonNorth");
    }

    void OnEnable()
    {
        toggleAction.Enable();
    }

    void OnDisable()
    {
        toggleAction.Disable();
    }

    void Start()
    {
        if (scanner == null)
        {
            Debug.LogError("ScannerToggle: drag your scanner model into the Scanner slot.");
            enabled = false;
            return;
        }

#if UNITY_EDITOR
        // Textures not linked yet? Find them now.
        if (applyLook && (baseColor == null || scannerMaterial == null)) EditorSetup();
#endif
        if (applyLook) ApplyLook();
        if (buildScreen) BuildScreen();
        if (autoPlaceInHand && screenRoot != null) PlaceInHand();

        // Remember where the scanner is now (in hand, or where you placed it in the editor)
        baseLocalRotation = scanner.transform.localRotation;
        camT = scanner.transform.parent;
        if (camT != null) lastCamEuler = camT.eulerAngles;
        equippedPosition = scanner.transform.localPosition;
        hiddenPosition = equippedPosition + Vector3.down * hideDistance;

        isEquipped = startEquipped;

        if (isEquipped)
        {
            scanner.transform.localPosition = equippedPosition;
            scanner.SetActive(true);
        }
        else
        {
            scanner.transform.localPosition = hiddenPosition;
            scanner.SetActive(false);
        }
    }

    void Update()
    {
        if (toggleAction.WasPressedThisFrame())
        {
            isEquipped = !isEquipped;

            // Show it right away so you can see it slide up
            if (isEquipped)
            {
                scanner.SetActive(true);
                if (screenRoot != null) SetState(ScreenState.Idle);
            }
        }

        // Pick where the scanner should be heading
        Vector3 target = isEquipped ? equippedPosition : hiddenPosition;
        if (isEquipped && handBob > 0f)
        {
            float t = Time.time;
            target += new Vector3(Mathf.Sin(t * 0.9f) * 0.0025f, Mathf.Sin(t * 1.7f) * 0.003f, 0f) * handBob;
        }

        // Slide toward it
        scanner.transform.localPosition = Vector3.Lerp(
            scanner.transform.localPosition,
            target,
            slideSpeed * Time.deltaTime);

        // Once it has slid all the way down, hide it
        if (!isEquipped &&
            Vector3.Distance(scanner.transform.localPosition, hiddenPosition) < 0.01f)
        {
            scanner.SetActive(false);
        }

        // The scanner lags a little behind when you turn, so it feels held
        if (camT != null && handSway > 0f)
        {
            Vector3 e = camT.eulerAngles;
            float dYaw = Mathf.DeltaAngle(lastCamEuler.y, e.y);
            float dPitch = Mathf.DeltaAngle(lastCamEuler.x, e.x);
            lastCamEuler = e;

            Vector2 want = new Vector2(Mathf.Clamp(-dPitch, -6f, 6f), Mathf.Clamp(-dYaw, -6f, 6f)) * (0.9f * handSway);
            swayAngles = Vector2.Lerp(swayAngles, want, 1f - Mathf.Exp(-10f * Time.deltaTime));
            scanner.transform.localRotation = baseLocalRotation * Quaternion.Euler(swayAngles.x, swayAngles.y, swayAngles.y * 0.5f);
        }

        if (screenRoot != null) AnimateScreen();
    }

    // =====================================================================
    //  Other scripts call these to change what the scanner screen shows
    // =====================================================================

    // Green screen + check mark
    public void ShowScanSuccess(string title = "SCANNED", string detail = "")
    {
        ShowResult(true, title, detail);
    }

    // Red screen + X
    public void ShowScanFail(string title = "NO ITEM", string detail = "NOTHING SCANNED")
    {
        ShowResult(false, title, detail);
    }

    public void ShowResult(bool success, string title, string detail)
    {
        if (screenRoot == null) return;

        if (success)
        {
            okTitle.text = title;
            okDetail.text = detail;
        }
        else
        {
            failTitle.text = title;
            failDetail.text = detail;
        }

        SetState(success ? ScreenState.Success : ScreenState.Fail);
    }

    // Back to the black "scan anything" screen
    public void ShowIdle()
    {
        if (screenRoot != null) SetState(ScreenState.Idle);
    }

    // =====================================================================
    //  Looks (textures)
    // =====================================================================

    void ApplyLook()
    {
        Material mat = scannerMaterial;

        if (mat == null && baseColor != null)
        {
            mat = new Material(DefaultLitShader());
            ApplyTextures(mat);
        }

        if (mat == null) return;   // no textures found, keep the model's own material

        Renderer[] renderers = scanner.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!(renderers[i] is MeshRenderer)) continue;

            Material[] mats = new Material[renderers[i].sharedMaterials.Length];
            for (int m = 0; m < mats.Length; m++) mats[m] = mat;
            renderers[i].sharedMaterials = mats;
        }
    }

    static Shader DefaultLitShader()
    {
        RenderPipelineAsset rp = GraphicsSettings.currentRenderPipeline;
        if (rp != null && rp.defaultMaterial != null) return rp.defaultMaterial.shader;
        return Shader.Find("Standard");
    }

    // Works for the Standard (built-in) shader and for URP Lit
    void ApplyTextures(Material m)
    {
        if (baseColor != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", baseColor);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", baseColor);
            if (m.HasProperty("_BaseColorMap")) m.SetTexture("_BaseColorMap", baseColor);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);

        if (normalMap != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normalMap);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
        }

        if (metallicSmooth != null && m.HasProperty("_MetallicGlossMap"))
        {
            m.SetTexture("_MetallicGlossMap", metallicSmooth);
            m.EnableKeyword("_METALLICGLOSSMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 1f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 1f);
        if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f);

        if (occlusion != null && m.HasProperty("_OcclusionMap"))
        {
            m.SetTexture("_OcclusionMap", occlusion);
            if (m.HasProperty("_OcclusionStrength")) m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_OCCLUSIONMAP");
        }
    }

    // =====================================================================
    //  Screen: find the panel on the model and build the UI on it
    // =====================================================================

    void BuildScreen()
    {
        // Pick the biggest mesh on the scanner
        MeshFilter mf = null;
        float bestVolume = 0f;
        MeshFilter[] filters = scanner.GetComponentsInChildren<MeshFilter>(true);
        for (int i = 0; i < filters.Length; i++)
        {
            if (filters[i].sharedMesh == null) continue;
            Vector3 s = filters[i].sharedMesh.bounds.size;
            float vol = s.x * s.y * s.z;
            if (vol > bestVolume) { bestVolume = vol; mf = filters[i]; }
        }

        if (mf == null)
        {
            Debug.LogWarning("ScannerToggle: no mesh found on the scanner, so no screen was built.");
            return;
        }

        Transform meshT = mf.transform;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 size = b.size;
        Vector3 min = b.min;
        Vector3 max = b.max;

        // Does this look like NewScanner.fbx? (tall, deep, narrow)
        float ratioY = size.y / Mathf.Max(size.x, 0.0001f);
        float ratioZ = size.z / Mathf.Max(size.x, 0.0001f);
        if (Mathf.Abs(ratioY - 1.62f) > 0.5f || Mathf.Abs(ratioZ - 2.49f) > 0.8f)
        {
            Debug.LogWarning("ScannerToggle: this mesh doesn't look like NewScanner.fbx, so the screen may be in the wrong place. " +
                "Try 'Screen On Opposite Side' or 'Screen Nudge'.");
        }

        // The panel is on the end of the model that the pivot sits closest to
        float dirZ = ((0f - min.z) / size.z > 0.5f) ? 1f : -1f;
        float dirY = ((0f - min.y) / size.y > 0.5f) ? 1f : -1f;
        if (screenOnOppositeSide) dirZ = -dirZ;
        if (screenOnOppositeEnd) dirY = -dirY;

        // Where the screen recess is (measured from the model file)
        float topY = dirY > 0f ? max.y : min.y;
        float topZ = dirZ > 0f ? max.z : min.z;
        float yc = topY - dirY * size.y * 0.33316f;
        float zc = topZ - dirZ * size.z * (0.01874f - 0.006f);   // a hair above the glass
        float xc = b.center.x;
        float wLocal = size.x * 0.57512f * screenFit;
        float hLocal = size.y * 0.58041f * screenFit;

        // Face outward, with a tiny tilt that matches the glass
        Vector3 nOut = new Vector3(0f, 0.011f * dirY, dirZ).normalized;
        Vector3 up = new Vector3(0f, dirY, 0f);
        Quaternion q = Quaternion.LookRotation(-nOut, up);
        if (screenUpsideDown) q = q * Quaternion.Euler(0f, 0f, 180f);

        Vector3 rightL = q * Vector3.right;
        Vector3 upL = q * Vector3.up;

        // Real-world shape of the screen (so the picture isn't stretched)
        float worldW = meshT.TransformVector(rightL * wLocal).magnitude;
        float worldH = meshT.TransformVector(upL * hLocal).magnitude;
        float aspect = worldW / Mathf.Max(worldH, 0.0001f);
        canvasW = 480f;
        canvasH = Mathf.Clamp(canvasW / Mathf.Max(aspect, 0.01f), 300f, 3000f);

        // Remove an old one
        Transform old = meshT.Find("Scanner Screen (built)");
        if (old != null) Destroy(old.gameObject);

        GameObject go = new GameObject("Scanner Screen (built)", typeof(RectTransform));
        go.layer = meshT.gameObject.layer;
        go.transform.SetParent(meshT, false);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        CanvasGroup group = go.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        screenRoot = go.GetComponent<RectTransform>();
        screenRoot.pivot = new Vector2(0.5f, 0.5f);
        screenRoot.sizeDelta = new Vector2(canvasW, canvasH);
        screenRoot.localRotation = q;
        screenRoot.localPosition = new Vector3(xc, yc, zc)
            + rightL * (screenNudge.x * wLocal)
            + upL * (screenNudge.y * hLocal);
        screenRoot.localScale = new Vector3(wLocal / canvasW, hLocal / canvasH, wLocal / canvasW);

        BuildScreenUI();
        SetState(ScreenState.Idle);
        bg.color = idleColor;
    }

    // Turns the scanner so the screen faces the player, sizes it and puts it in the hand
    void PlaceInHand()
    {
        Camera cam = null;
        ItemInspector inspector = FindFirstObjectByType<ItemInspector>();
        if (inspector != null) cam = inspector.playerCamera;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Transform ct = cam.transform;
        if (!scanner.transform.IsChildOf(ct)) scanner.transform.SetParent(ct, true);

        // 1) turn the screen toward the player (tilted back a little)
        Quaternion want = ct.rotation * Quaternion.Euler(handRotation);
        Quaternion delta = want * Quaternion.Inverse(screenRoot.rotation);
        scanner.transform.rotation = delta * scanner.transform.rotation;

        // 2) make the screen the right size
        Vector3[] corners = new Vector3[4];
        screenRoot.GetWorldCorners(corners);
        float h = (corners[1] - corners[0]).magnitude;
        if (h > 0.0001f) scanner.transform.localScale *= screenHeightMeters / h;

        // 3) move it so the middle of the screen is at the hand position
        Vector3 targetPoint = ct.TransformPoint(handPosition);
        scanner.transform.position += targetPoint - screenRoot.position;
    }

    // =====================================================================
    //  Screen UI (all built from code, no extra files)
    // =====================================================================

    void BuildScreenUI()
    {
        Color softGray = new Color32(150, 155, 166, 255);
        Color white = Color.white;

        // Background
        RectTransform bgRect = NewRect("Background", screenRoot);
        Stretch(bgRect);
        bg = AddImage(bgRect, WhiteSprite(), idleColor, false);

        // ---------------- idle: black + white text ----------------
        idleGroup = StretchGroup("Idle", screenRoot);
        Transform idleD = DesignRect(idleGroup.transform);

        // thin line that sweeps up and down like a scanner beam
        RectTransform sweep = Place("Sweep", idleGroup.transform, 0.5f, canvasW * 0.86f, 4f);
        RectTransform glow = Place("Glow", sweep, 0.5f, canvasW * 0.86f, 130f);
        glow.anchorMin = glow.anchorMax = new Vector2(0.5f, 0.5f);
        AddImage(glow, WhiteSprite(), new Color(1f, 1f, 1f, 0.045f), false);
        AddImage(sweep, WhiteSprite(), new Color(1f, 1f, 1f, 0.30f), false);
        sweepLine = sweep;

        TextMeshProUGUI label = AddText(Place("Label", idleD, 0.95f, 480f, 50f),
            "SCANNER", 28f, softGray, FontStyles.Normal, 40f);
        label.name = "Label";
        AddImage(Place("LabelLine", idleD, 0.922f, 190f, 2f), WhiteSprite(), new Color(1f, 1f, 1f, 0.30f), false);

        // viewfinder corners
        bracketBox = Place("Viewfinder", idleD, 0.76f, 260f, 260f);
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                Vector2 corner = new Vector2(sx * 118f, sy * 118f);
                Bar(bracketBox, corner, new Vector2(sx * 58f, sy * 118f), 12f, new Color(1f, 1f, 1f, 0.92f));
                Bar(bracketBox, corner, new Vector2(sx * 118f, sy * 58f), 12f, new Color(1f, 1f, 1f, 0.92f));
            }
        }
        RectTransform dot = NewRect("Ring", bracketBox);
        CenterSize(dot, 64f, 64f);
        AddImage(dot, RingSprite(), new Color(1f, 1f, 1f, 0.85f), false);
        RectTransform dot2 = NewRect("Dot", bracketBox);
        CenterSize(dot2, 16f, 16f);
        AddImage(dot2, DiscSprite(), Color.white, false);

        scanText = AddText(Place("Scan", idleD, 0.515f, 480f, 170f),
            "SCAN", 140f, white, FontStyles.Bold, 8f);
        TextMeshProUGUI any = AddText(Place("Anything", idleD, 0.415f, 480f, 80f),
            "ANYTHING", 54f, new Color(0.93f, 0.93f, 0.96f, 1f), FontStyles.Normal, 34f);
        any.name = "Anything";
        RectTransform accent = Place("Accent", idleD, 0.36f, 90f, 5f);
        AddImage(accent, PillSprite(), new Color(1f, 1f, 1f, 0.85f), true);

        AddText(Place("Press", idleD, 0.19f, 480f, 40f),
            "PRESS", 26f, softGray, FontStyles.Normal, 40f);
        RectTransform pillOuter = Place("KeyPill", idleD, 0.125f, 262f, 80f);
        AddImage(pillOuter, PillSprite(), new Color(1f, 1f, 1f, 0.6f), true);
        RectTransform pillInner = NewRect("Inner", pillOuter);
        Stretch(pillInner);
        pillInner.offsetMin = new Vector2(4f, 4f);
        pillInner.offsetMax = new Vector2(-4f, -4f);
        AddImage(pillInner, PillSprite(), Color.black, true);
        RectTransform keyText = NewRect("Keys", pillOuter);
        Stretch(keyText);
        AddText(keyText, "Q  /  ZR", 38f, white, FontStyles.Bold, 10f);

        // ---------------- success: green + check ----------------
        okGroup = StretchGroup("Success", screenRoot);
        Transform okD = DesignRect(okGroup.transform);
        okIcon = Place("Icon", okD, 0.68f, 330f, 330f);
        RectTransform okRing = NewRect("Ring", okIcon);
        Stretch(okRing);
        AddImage(okRing, RingSprite(), white, false);
        Bar(okIcon, new Vector2(-70f, 0f), new Vector2(-22f, -48f), 32f, white);
        Bar(okIcon, new Vector2(-22f, -48f), new Vector2(74f, 54f), 32f, white);
        okTitle = AddText(Place("Title", okD, 0.43f, 480f, 100f),
            "SCANNED", 70f, white, FontStyles.Bold, 12f);
        okDetail = AddText(Place("Detail", okD, 0.28f, 440f, 220f),
            "", 42f, new Color(1f, 1f, 1f, 0.92f), FontStyles.Normal, 4f);
        okDetail.enableAutoSizing = true;
        okDetail.fontSizeMin = 24f;
        okDetail.fontSizeMax = 44f;

        // ---------------- fail: red + X ----------------
        failGroup = StretchGroup("Fail", screenRoot);
        Transform failD = DesignRect(failGroup.transform);
        failIcon = Place("Icon", failD, 0.68f, 330f, 330f);
        RectTransform failRing = NewRect("Ring", failIcon);
        Stretch(failRing);
        AddImage(failRing, RingSprite(), white, false);
        Bar(failIcon, new Vector2(-52f, 52f), new Vector2(52f, -52f), 32f, white);
        Bar(failIcon, new Vector2(-52f, -52f), new Vector2(52f, 52f), 32f, white);
        failTitle = AddText(Place("Title", failD, 0.43f, 480f, 100f),
            "NO ITEM", 70f, white, FontStyles.Bold, 12f);
        failDetail = AddText(Place("Detail", failD, 0.28f, 440f, 220f),
            "", 42f, new Color(1f, 1f, 1f, 0.92f), FontStyles.Normal, 4f);
        failDetail.enableAutoSizing = true;
        failDetail.fontSizeMin = 24f;
        failDetail.fontSizeMax = 40f;
    }

    // Everything is laid out on a 480 x 1000 sheet that is shrunk to fit the real screen shape
    Transform DesignRect(Transform parent)
    {
        RectTransform r = NewRect("Design", parent);
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(480f, 1000f);
        r.anchoredPosition = Vector2.zero;
        float k = Mathf.Min(canvasW / 480f, canvasH / 1000f);
        r.localScale = new Vector3(k, k, 1f);
        return r;
    }

    void SetState(ScreenState s)
    {
        state = s;
        stateStart = Time.unscaledTime;
        idleGroup.SetActive(s == ScreenState.Idle);
        okGroup.SetActive(s == ScreenState.Success);
        failGroup.SetActive(s == ScreenState.Fail);
    }

    void AnimateScreen()
    {
        float dt = Time.unscaledDeltaTime;
        float time = Time.unscaledTime;

        Color target = idleColor;
        if (state == ScreenState.Success) target = successColor;
        else if (state == ScreenState.Fail) target = failColor;
        bg.color = Color.Lerp(bg.color, target, 1f - Mathf.Exp(-20f * dt));

        if (state == ScreenState.Idle)
        {
            // beam sweeping up and down
            float t = 0.5f + 0.5f * Mathf.Sin(time * 1.1f);
            float y = Mathf.Lerp(0.05f, 0.95f, t);
            sweepLine.anchorMin = new Vector2(0.5f, y);
            sweepLine.anchorMax = new Vector2(0.5f, y);
            sweepLine.anchoredPosition = Vector2.zero;

            // gentle breathing
            Color c = scanText.color;
            c.a = 0.86f + 0.14f * Mathf.Sin(time * 2.2f);
            scanText.color = c;
            bracketBox.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(time * 2.6f));
        }
        else
        {
            float t = time - stateStart;
            RectTransform icon = state == ScreenState.Success ? okIcon : failIcon;

            float k = Mathf.Clamp01(t / 0.4f);
            icon.localScale = Vector3.one * EaseOutBack(k);

            // the X gives a little shake
            float shake = 0f;
            if (state == ScreenState.Fail && t < 0.45f) shake = Mathf.Sin(t * 70f) * (1f - t / 0.45f) * 14f;
            icon.anchoredPosition = new Vector2(shake, icon.anchoredPosition.y);

            if (t >= resultSeconds) SetState(ScreenState.Idle);
        }
    }

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    // ---------- tiny UI helpers ----------

    RectTransform NewRect(string name, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(RectTransform));
        g.layer = parent.gameObject.layer;
        RectTransform r = g.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        return r;
    }

    void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }

    GameObject StretchGroup(string name, Transform parent)
    {
        RectTransform r = NewRect(name, parent);
        Stretch(r);
        return r.gameObject;
    }

    // Centered horizontally, yFrac of the way up the screen
    RectTransform Place(string name, Transform parent, float yFrac, float w, float h)
    {
        RectTransform r = NewRect(name, parent);
        r.anchorMin = new Vector2(0.5f, yFrac);
        r.anchorMax = new Vector2(0.5f, yFrac);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = Vector2.zero;
        return r;
    }

    void CenterSize(RectTransform r, float w, float h)
    {
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition = Vector2.zero;
    }

    Image AddImage(RectTransform r, Sprite s, Color c, bool sliced)
    {
        Image img = r.gameObject.AddComponent<Image>();
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        if (sliced) img.type = Image.Type.Sliced;
        return img;
    }

    TextMeshProUGUI AddText(RectTransform r, string text, float size, Color c, FontStyles style, float spacing)
    {
        TextMeshProUGUI t = r.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = c;
        t.fontStyle = style;
        t.characterSpacing = spacing;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    // A rounded bar from point a to point b (used for the check mark, X and corners)
    void Bar(Transform parent, Vector2 a, Vector2 b, float thickness, Color c)
    {
        RectTransform r = NewRect("Bar", parent);
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        Vector2 d = b - a;
        r.sizeDelta = new Vector2(d.magnitude + thickness, thickness);
        r.anchoredPosition = (a + b) * 0.5f;
        r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        AddImage(r, PillSprite(), c, true);
    }

    // ---------- sprites made in code ----------

    static Sprite WhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[16];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        return whiteSprite;
    }

    // Round sprite. innerRadius 0 = filled disc, bigger = ring.
    static Sprite MakeRound(int size, float innerRadius, bool sliced)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[size * size];
        float r = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r;
                float dy = y + 0.5f - r;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - dist);
                if (innerRadius > 0f) a *= Mathf.Clamp01(dist - innerRadius);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        if (sliced)
        {
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    static Sprite PillSprite()
    {
        if (pillSprite == null) pillSprite = MakeRound(64, 0f, true);
        return pillSprite;
    }

    static Sprite RingSprite()
    {
        if (ringSprite == null) ringSprite = MakeRound(256, 106f, false);
        return ringSprite;
    }

    static Sprite DiscSprite()
    {
        if (discSprite == null) discSprite = MakeRound(128, 0f, false);
        return discSprite;
    }

    // =====================================================================
    //  Editor only: finds the textures and makes the material for you
    // =====================================================================
#if UNITY_EDITOR
    private bool editorSetupQueued = false;

    void Reset()
    {
        QueueEditorSetup();
    }

    void OnValidate()
    {
        if (Application.isPlaying) return;
        if (baseColor != null && scannerMaterial != null) return;
        QueueEditorSetup();
    }

    void QueueEditorSetup()
    {
        if (editorSetupQueued) return;
        editorSetupQueued = true;
        EditorApplication.delayCall += EditorSetup;
    }

    [ContextMenu("Find Scanner Textures")]
    void EditorSetup()
    {
        editorSetupQueued = false;
        if (this == null) return;

        bool changed = false;
        changed |= FindTexture(ref baseColor, "Scanner_BaseColor");
        changed |= FindTexture(ref normalMap, "Scanner_Normal");
        changed |= FindTexture(ref metallicSmooth, "Scanner_MetallicSmooth");
        changed |= FindTexture(ref occlusion, "Scanner_AO");

        if (scannerMaterial == null && baseColor != null)
        {
            string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(baseColor)).Replace('\\', '/');
            string path = folder + "/Scanner_Material.mat";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(DefaultLitShader());
                ApplyTextures(mat);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                ApplyTextures(mat);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();

            scannerMaterial = mat;
            changed = true;
        }

        if (changed) EditorUtility.SetDirty(this);
    }

    static bool FindTexture(ref Texture2D slot, string fileName)
    {
        if (slot != null) return false;

        string[] guids = AssetDatabase.FindAssets(fileName + " t:Texture2D");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == fileName)
            {
                slot = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                return slot != null;
            }
        }
        return false;
    }
#endif
}
