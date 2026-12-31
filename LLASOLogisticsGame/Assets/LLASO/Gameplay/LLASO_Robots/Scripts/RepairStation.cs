using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LLASO.Robots
{
    // A broken robot can be repaired by hand: look at it from close by, and click or press E. Then there is a little game on the screen, another
    // one for every robot (RepairGames). As long as the player is at it, Bob and Foxtrot wait. Esc closes it, and the robot stays broken.
    //
    // Breakdowns adds this when the game starts.
    [DefaultExecutionOrder(230)]            // after Breakdowns
    public class RepairStation : MonoBehaviour, ITalkingRobot
    {
        public static RepairStation Instance { get; private set; }

        const float Glad = 1.3f;                                // seconds that the screen stays when it is done
        const float W = 1200f, H = 860f;
        const int OnTop = 950;                                  // the same height as Alpha's and Bravo's screens

        CartStation station;
        TMP_FontAsset font;
        ComputerFocus focus;
        readonly List<Behaviour> lookedAway = new List<Behaviour>();
        Breakable robot;
        RepairGame game;
        GameObject root;
        TextMeshProUGUI says;
        Image edge;
        bool open;
        int wantsOpen = -1, closedFrame = -1;
        float openedAt, doneFor;

        public bool IsOpen { get { return open; } }
        public RepairGame Game { get { return game; } }

        public static void StartUp(CartStation station, TMP_FontAsset font)
        {
            RepairStation r = station.gameObject.AddComponent<RepairStation>();
            r.station = station;
            r.font = font;
            RobotTalk.All.Add(r);
            Instance = r;
            Debug.Log("Repairs: version 1 is running. The emptier its battery, the easier a robot breaks down. Every robot has its own repair game.");
        }

        void Start() { if (DeliveryManager.Instance != null) focus = DeliveryManager.Instance.GetComponent<ComputerFocus>(); }

        void OnDisable()
        {
            Close();
            if (closedFrame >= 0) GiveKeysBack();
        }

        void OnDestroy()
        {
            RobotTalk.All.Remove(this);
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- E and the mouse button

        public float Distance(Ray view, float reach)
        {
            Breakable b = Breakdowns.Broken;
            if (open || b == null || !b.CanMend) return float.PositiveInfinity;
            return RobotTalk.Distance(b.robot, b.middle, b.size, view, reach + 0.6f);
        }

        public bool Answers { get { return true; } }
        public string Prompt { get { Breakable b = Breakdowns.Broken; return b != null ? "Fix " + b.name : ""; } }
        public void Use(bool wantsCart) { wantsOpen = Time.frameCount; }

        void Update()
        {
            if (open) { Play(); return; }
            Mouse m = Mouse.current;
            if (wantsOpen < 0 && m != null && m.leftButton.wasPressedThisFrame && station.LooksAt(this)) wantsOpen = Time.frameCount;
            else if (wantsOpen >= 0 && Time.frameCount > wantsOpen) Open();        // CartStation still holds the keys in the frame of the E
            else if (closedFrame >= 0 && Time.frameCount > closedFrame + 1) GiveKeysBack();
        }

        void Play()
        {
            if (robot == null || robot.robot == null || !robot.Broken) { Close(); return; }
            Keyboard k = Keyboard.current;
            if (k != null && (k.escapeKey.wasPressedThisFrame || (!game.Done && k.eKey.wasPressedThisFrame && Time.unscaledTime > openedAt + 0.25f))) { Leave(); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            game.Tick(dt, Keys(k));
            says.text = game.says;
            says.color = Look.Of(game.tone);
            edge.color = game.tone == Tone.Normal ? Look.Purple : says.color;
            if (!game.Done) return;
            doneFor += dt;
            if (doneFor >= Glad) Leave();
        }

        // When the game is done, the robot works again, also when the player closed the screen faster than it does by itself.
        void Leave()
        {
            Breakable b = robot;
            bool done = game != null && game.Done;
            Close();
            if (done && Breakdowns.Instance != null) Breakdowns.Instance.MendedByHand(b);
        }

        RepairKeys Keys(Keyboard k)
        {
            RepairKeys r = new RepairKeys();
            Mouse m = Mouse.current;
            r.hold = m != null && m.leftButton.isPressed;
            bool click = m != null && m.leftButton.wasPressedThisFrame;
            if (game is WheelGame) r.press = click;             // in the others the player clicks on things
            if (k == null) return r;
            r.hold |= k.spaceKey.isPressed;
            r.press |= k.spaceKey.wasPressedThisFrame;
            r.left = k.aKey.isPressed || k.leftArrowKey.isPressed;
            r.right = k.dKey.isPressed || k.rightArrowKey.isPressed;
            r.up = k.wKey.isPressed || k.upArrowKey.isPressed;
            r.down = k.sKey.isPressed || k.downArrowKey.isPressed;
            if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) r.step.x--;
            if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) r.step.x++;
            if (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame) r.step.y--;
            if (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame) r.step.y++;
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) r.number = 1;
            else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) r.number = 2;
            else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) r.number = 3;
            else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) r.number = 4;
            else if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) r.number = 5;
            else if (k.digit6Key.wasPressedThisFrame || k.numpad6Key.wasPressedThisFrame) r.number = 6;
            else if (k.digit7Key.wasPressedThisFrame || k.numpad7Key.wasPressedThisFrame) r.number = 7;
            else if (k.digit8Key.wasPressedThisFrame || k.numpad8Key.wasPressedThisFrame) r.number = 8;
            else if (k.digit9Key.wasPressedThisFrame || k.numpad9Key.wasPressedThisFrame) r.number = 9;
            return r;
        }

        // ---------------------------------------------------------------- the screen

        void Open()
        {
            wantsOpen = -1;
            Breakable b = Breakdowns.Broken;
            if (open || b == null || !b.CanMend) return;        // somebody was faster
            if (PlayerBuffs.Fixes) { Breakdowns.Instance.MendedByHand(b); return; }        // "Machine Love" with Major: no game needed
            try
            {
                robot = b;
                game = RepairGame.For(b.name);
                Build();
            }
            catch (Exception e)
            {
                if (root != null) Destroy(root);
                root = null;
                robot = null;
                Debug.LogException(e);
                station.Tell("The repair screen couldn't open: " + e.Message, 15f);
                return;
            }
            open = true;
            b.mending = true;
            doneFor = 0f;
            openedAt = Time.unscaledTime;
            closedFrame = -1;
            TabletToggle tablet = FindFirstObjectByType<TabletToggle>();
            if (tablet != null) tablet.SetOut(false);
            if (focus != null) focus.ToolsOff();
            AIHelper.IsChatOpen = true;                         // the team's switch for "no walking and no keys now"
            foreach (Behaviour c in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (c.enabled && c.GetType().Name == "CinemachineInputAxisController")      // the mouse moves the pointer, not the head
                {
                    c.enabled = false;
                    lookedAway.Add(c);
                }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            wantsOpen = -1;
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            if (robot != null) robot.mending = false;
            robot = null;
            game = null;
            if (root != null) Destroy(root);
            root = null;
            foreach (Behaviour b in lookedAway) if (b != null) b.enabled = true;
            lookedAway.Clear();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Not in the same frame, or the player's hands would react to the same E.
        void GiveKeysBack()
        {
            closedFrame = -1;
            AIHelper.IsChatOpen = false;
            if (focus != null) focus.ToolsOn();
        }

        void Build()
        {
            root = new GameObject("Repair Screen (made in Play)", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = OnTop;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root.AddComponent<GraphicRaycaster>();

            Image shade = Look.Box("Shade", root.transform, 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.55f));
            shade.raycastTarget = true;                         // no clicks on what is behind it
            RectTransform s = shade.rectTransform;
            s.anchorMin = Vector2.zero;
            s.anchorMax = Vector2.one;
            s.sizeDelta = Vector2.zero;

            RectTransform f = Look.Box("Frame", root.transform, 0f, 0f, W + 12f, H + 12f, Look.Purple).rectTransform;
            f.anchorMin = f.anchorMax = f.pivot = new Vector2(0.5f, 0.5f);
            f.anchoredPosition = Vector2.zero;
            Transform panel = Look.Box("Panel", f, 6f, 6f, W, H, Look.Black).transform;
            Look.Box("Top", panel, 0f, 0f, W, 96f, Look.Purple);
            Look.Text("Title", panel, font, 36f, 0f, 700f, 96f, "FIX " + robot.name.ToUpper(), 84f, Color.white);
            Image back = Look.Box("Close", panel, W - 236f, 16f, 216f, 64f, Look.Black);
            back.raycastTarget = true;
            Button close = back.gameObject.AddComponent<Button>();
            close.targetGraphic = back;
            Navigation n = close.navigation;
            n.mode = Navigation.Mode.None;
            close.navigation = n;
            close.onClick.AddListener(Leave);
            Look.Text("Text", back.transform, font, 0f, 0f, 216f, 64f, "Esc  close", 42f, Color.white, TextAlignmentOptions.Center);

            Image bubble = Look.Box("Says", panel, 32f, 112f, RepairGame.W, 76f, Look.Panel);
            edge = Look.Box("Edge", bubble.transform, 0f, 0f, 10f, 76f, Look.Purple);
            says = Look.Text("Text", bubble.transform, font, 30f, 0f, RepairGame.W - 50f, 76f, game.job + ".", 50f, Color.white);
            game.says = game.job + ".";
            game.Build(Look.Place("Game", panel, 32f, 204f, RepairGame.W, RepairGame.H).transform, font);
            Look.Text("Keys", panel, font, 32f, 780f, RepairGame.W, 64f, game.keys, 50f, Look.Soft, TextAlignmentOptions.Center);
            game.Tick(0f, new RepairKeys());
        }
    }
}
