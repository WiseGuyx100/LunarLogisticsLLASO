using System;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Exterior;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Saving;
using LLASO.Sorting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LLASO.Finish
{
    // The end of the game, and how long it took.
    //   The sign-off kiosk in the Dispatch Bay (FinishTerminal) accepts the shipment when every item of the manifest is in the container,
    //   or when the container is full. Then the timer stops and the win screen shows the final time and the score:
    //   up to 90 points for the items of the manifest that are on board, and up to 10 for a load that weighs the same left and right.
    //   The timer runs while the game plays. It is part of the saved mission, so it goes on after loading, and a new mission starts at 0.
    //   It is only shown in the bar at the bottom of the office computer and on the tablet's manifest, in red.
    // GameSave adds this when the game starts, so there is nothing to set up in the scene.
    public class MissionFinish : MonoBehaviour
    {
        const float UntilScreen = 1.6f;         // seconds, so the player sees the lights at the launch door first

        public const string Word = "Time: ";
        public static readonly Color Red = new Color32(255, 64, 64, 255);

        public static MissionFinish Instance { get; private set; }

        public double Played { get; private set; }          // seconds of this mission. After winning: the final time
        public bool Won { get; private set; }

        // ---- the numbers to play with ----
        const int ForCargo = 90, ForBalance = 10;
        const float Even = 0.10f, Crooked = 0.30f;          // the difference between left and right, as a part of the whole load: all the points, and none

        public int Score { get; private set; }              // of the shipment that was submitted
        public int Shipped { get; private set; }

        public static int BalancePoints(float tilt) { return Mathf.RoundToInt(ForBalance * Mathf.Clamp01((Crooked - tilt) / (Crooked - Even))); }
        public static int ScoreOf(int loaded, int needed, float tilt)
        {
            if (needed <= 0) return 0;
            return Mathf.FloorToInt(ForCargo * (float)Mathf.Min(loaded, needed) / needed + 0.0001f) + (loaded > 0 ? BalancePoints(tilt) : 0);
        }

        // The container is full, and something of the manifest is not on board.
        static bool WithoutTheRest()
        {
            LoadingStation l = LoadingStation.Instance;
            return l != null && l.Ready && l.Needed > 0 && l.Loaded < l.Needed && l.IsFull;
        }

        public static string TimeText { get { return Clock(Instance != null ? Instance.Played : 0); } }

        // 1:02:03
        public static string Clock(double seconds)
        {
            long s = seconds > 0 ? (long)seconds : 0;
            return s / 3600 + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        FinishTerminal terminal;
        readonly List<TMP_Text> labels = new List<TMP_Text>();
        string shown;
        WinScreen screen;
        float screenAt = -1f, openedAt;
        int closedFrame = -1;
        readonly List<Behaviour> lookedAway = new List<Behaviour>();

        public bool ScreenOpen { get; private set; }

        void Awake() { Instance = this; }

        void Start()
        {
            terminal = FindFirstObjectByType<FinishTerminal>();
            FinishTerminal.CanSubmit = WhatIsMissing;
            FinishTerminal.WithoutTheRest = WithoutTheRest;
            FinishTerminal.Submitted += Win;
            if (terminal == null) Debug.LogWarning("Finish: the sign-off kiosk isn't in this scene. Run LLASO > Build Exterior.");
            OnTheComputer();
        }

        void OnDestroy()
        {
            CloseScreen();
            if (closedFrame >= 0) GiveKeysBack();
            FinishTerminal.Submitted -= Win;
            if (Instance != this) return;
            Instance = null;
            FinishTerminal.CanSubmit = null;
            FinishTerminal.WithoutTheRest = null;
        }

        // For LLASO > Transform to Play Mode, when nothing is counted yet.
        public static int ItemsInCatalog()
        {
            SupplyShop shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            int n = 0;
            if (shop != null && shop.catalog != null) foreach (Supply s in SupplyCatalog.Read(shop.catalog)) n += s.needed;
            return n;
        }

        // ---------------------------------------------------------------- winning

        // Null when everything is loaded or the container is full, or else what the kiosk says.
        static string WhatIsMissing()
        {
            LoadingStation l = LoadingStation.Instance;
            if (l == null || !l.Ready || l.Needed <= 0) return "The cargo container isn't ready yet";
            int left = l.Needed - l.Loaded;
            if (left <= 0 || l.IsFull) return null;
            return left == 1 ? "1 item is still missing in the container" : left + " items are still missing in the container";
        }

        void Win(FinishTerminal t)
        {
            if (Won) return;
            Won = true;
            LoadingStation l = LoadingStation.Instance;
            Shipped = l != null ? Mathf.Min(l.Loaded, l.Needed) : 0;
            Score = l != null ? ScoreOf(l.Loaded, l.Needed, l.Tilt) : 0;
            screenAt = Time.unscaledTime + UntilScreen;
            if (GameSave.Instance != null) GameSave.Instance.SaveNow();
            Debug.Log("Finish: the shipment is on its way. Final time " + TimeText + ", score " + Score + " of 100.");
        }

        // ---------------------------------------------------------------- the saved game (GameSave calls these)

        public void Write(Mission m)
        {
            m.seconds = Played;
            m.won = Won;
            m.score = Won ? Score : 0;
            m.shipped = Won ? Shipped : 0;
        }

        public void Read(Mission m)
        {
            Played = m.seconds > 0 ? m.seconds : 0;             // older saves have no time yet, so they start at 0
            Won = m.won;
            Score = m.score;
            Shipped = m.shipped;
            screenAt = -1f;
            CloseScreen();
            if (terminal == null) terminal = FindFirstObjectByType<FinishTerminal>();
            if (terminal == null) return;
            if (Won) terminal.ShowSubmitted(); else terminal.ResetTerminal();
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (!Won && Time.timeScale > 0f) Played += Mathf.Min(Time.unscaledDeltaTime, 1f);     // no jump after a long pause
            string now = TimeText;
            if (now != shown)
            {
                shown = now;
                for (int i = 0; i < labels.Count; i++) if (labels[i] != null) labels[i].text = Word + now;
            }

            if (ScreenOpen)
            {
                screen.Move();
                Keyboard k = Keyboard.current;
                if (k != null && Time.unscaledTime > openedAt + 0.5f && (k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame)) CloseScreen();
            }
            else if (closedFrame >= 0) { if (Time.frameCount > closedFrame + 1) GiveKeysBack(); }
            else if (screenAt >= 0f && Time.unscaledTime >= screenAt && !AIHelper.IsChatOpen) OpenScreen();
        }

        // ---------------------------------------------------------------- the win screen

        void OpenScreen()
        {
            screenAt = -1f;
            LoadingStation l = LoadingStation.Instance;
            if (screen == null) screen = new WinScreen(transform, AlphaStation.Instance != null ? AlphaStation.Instance.font : null, CloseScreen);
            screen.Show(TimeText, Shipped, l != null ? l.Needed : 0, Score, l != null ? BalancePoints(l.Tilt) : 0);
            ScreenOpen = true;
            openedAt = Time.unscaledTime;
            TabletToggle tablet = FindFirstObjectByType<TabletToggle>();
            if (tablet != null) tablet.SetOut(false);
            ComputerFocus focus = GetComponent<ComputerFocus>();
            if (focus != null) focus.ToolsOff();
            AIHelper.IsChatOpen = true;                         // the team's switch for "no walking and no keys now"
            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b.enabled && b.GetType().Name == "CinemachineInputAxisController") { b.enabled = false; lookedAway.Add(b); }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void CloseScreen()
        {
            if (!ScreenOpen) return;
            ScreenOpen = false;
            screen.Hide();
            closedFrame = Time.frameCount;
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
            ComputerFocus focus = GetComponent<ComputerFocus>();
            if (focus != null) focus.ToolsOn();
        }

        // ---------------------------------------------------------------- where the timer is shown (the manifest draws its own)

        // In the bar at the bottom of the computer's desktop, next to its clock. The shop and the other programs leave that bar free.
        void OnTheComputer()
        {
            foreach (ClockText clock in FindObjectsByType<ClockText>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                GameObject mine = Instantiate(clock.gameObject, clock.transform.parent);
                mine.name = "Play Time (made in Play)";
                mine.transform.SetSiblingIndex(clock.transform.GetSiblingIndex());
                ClockText copy = mine.GetComponent<ClockText>();
                copy.enabled = false;
                Destroy(copy);
                LayoutElement room = clock.GetComponent<LayoutElement>();
                if (room != null) room.flexibleWidth = 0f;              // the timer takes the free part of the bar, so it ends right before the clock
                TMP_Text t = mine.GetComponent<TMP_Text>();
                t.margin = new Vector4(0f, 0f, 30f, 0f);
                t.color = Red;
                labels.Add(t);
                shown = null;
            }
        }
    }
}
