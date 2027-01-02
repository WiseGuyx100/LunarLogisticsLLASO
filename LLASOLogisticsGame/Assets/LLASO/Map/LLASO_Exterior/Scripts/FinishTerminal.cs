using System;
using System.Reflection;
using LLASO.PlayMode;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace LLASO.Exterior
{
    // The "finish" of the Earth Phase: the shipment sign-off kiosk in the Dispatch Bay.
    // E -> "Submit shipment", E again within a few seconds to confirm. Then:
    //   * onSubmitted (Inspector) and the static FinishTerminal.Submitted event fire  <- hook the end screen / score here
    //   * the status board and kiosk screen switch to "SHIPMENT DISPATCHED"
    //   * the launch-door beacons start spinning and anything in enableOnSubmit is switched on
    //
    // LLASO_Finish decides when the shipment is complete (CanSubmit), keeps the time and shows the win screen.
    // The screens read the cargo numbers from LLASO.OpenArea.CargoStats (the open-area pack) when it exists.
    public class FinishTerminal : ExteriorInteractable, IPlayModeLook
    {
        public static event Action<FinishTerminal> Submitted;
        public static Func<string> CanSubmit;           // null when it's OK, or the reason shown to the player
        public static Func<bool> WithoutTheRest;        // true when the container is full, but not everything is on board
        public static bool IsSubmitted { get; private set; }

        [Header("Wiring (filled by LLASO > Build Exterior)")]
        public TextMeshPro kioskText;
        public TextMeshPro boardText;
        public BeaconSpin[] beacons = new BeaconSpin[0];
        public GameObject[] enableOnSubmit = new GameObject[0];
        public GameObject[] disableOnSubmit = new GameObject[0];
        [Tooltip("Where a container would sit on the payload transporter, if your code moves it there.")]
        public Transform containerDropPoint;

        [Header("Behaviour")]
        public bool requireConfirm = true;
        public float confirmWindow = 4f;
        public string missionName = "LLASO EARTH PHASE";
        public UnityEvent onSubmitted = new UnityEvent();

        float confirmUntil = -1f;
        float nextRefresh;

        static Type statsType;
        static bool statsLooked;

        void Start()
        {
            IsSubmitted = false;
            SetBeacons(false);
            Refresh();
        }

        protected override string Label
        {
            get
            {
                if (IsSubmitted) return "Shipment submitted";
                return Time.time < confirmUntil ? Early ? "Press again to ship without the rest" : "Press again to confirm" : Early ? "The container is full. Ship it now" : "Submit shipment";
            }
        }

        static bool Early { get { return WithoutTheRest != null && WithoutTheRest(); } }

        protected override bool ShowKey { get { return !IsSubmitted; } }

        protected override void Interact()
        {
            if (IsSubmitted || AIHelper.IsChatOpen) return;             // a screen is open
            string reason = CanSubmit != null ? CanSubmit() : null;
            if (!string.IsNullOrEmpty(reason)) { confirmUntil = -1f; Flash(reason, 4f); return; }
            if (requireConfirm && Time.time >= confirmUntil) { confirmUntil = Time.time + confirmWindow; return; }
            Submit();
        }

        // Finishes the shipment from code (skips the confirm step and CanSubmit).
        public void Submit()
        {
            if (IsSubmitted) return;
            ShowSubmitted();
            onSubmitted.Invoke();
            if (Submitted != null) Submitted(this);
        }

        // The bay after the finish, without telling anybody. Also for a saved game that was won already.
        public void ShowSubmitted()
        {
            IsSubmitted = true;
            SetBeacons(true);
            foreach (GameObject g in enableOnSubmit) if (g != null) g.SetActive(true);
            foreach (GameObject g in disableOnSubmit) if (g != null) g.SetActive(false);
            Refresh();
        }

        // Back to "awaiting shipment" (for replaying the level).
        public void ResetTerminal()
        {
            IsSubmitted = false;
            confirmUntil = -1f;
            SetBeacons(false);
            foreach (GameObject g in enableOnSubmit) if (g != null) g.SetActive(false);
            foreach (GameObject g in disableOnSubmit) if (g != null) g.SetActive(true);
            Refresh();
        }

        void SetBeacons(bool on)
        {
            foreach (BeaconSpin b in beacons)
            {
                if (b == null) continue;
                b.enabled = on;
                foreach (Light l in b.GetComponentsInChildren<Light>(true)) l.enabled = on;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (Time.time >= nextRefresh) { nextRefresh = Time.time + 0.5f; Refresh(); }
        }

        void Refresh()
        {
            int stored, total;
            bool has = ReadCargo(out stored, out total);
            bool ready = CanSubmit == null || string.IsNullOrEmpty(CanSubmit());
            SetText(boardText, Board(IsSubmitted, has, stored, total));
            SetText(kioskText, Kiosk(IsSubmitted, ready, Time.time < confirmUntil, has, stored, total));
        }

        static string Cargo(bool has, int stored, int total) { return has ? "CARGO  " + stored + " / " + total + " ITEMS" : "CARGO  AWAITING MANIFEST"; }

        static string Board(bool submitted, bool has, int stored, int total)
        {
            if (submitted) return "<color=#0AD600>SHIPMENT DISPATCHED</color>\n" + Cargo(has, stored, total) + "\n<color=#C9A6FF>NEXT STOP: THE MOON</color>";
            return "<color=#FFB020>AWAITING SHIPMENT</color>\n" + Cargo(has, stored, total) + "\nTRANSPORTER  READY\nLAUNCH DOOR  CLOSED";
        }

        string Kiosk(bool submitted, bool ready, bool confirming, bool has, int stored, int total)
        {
            if (submitted) return "<color=#0AD600>SUBMITTED</color>\n" + missionName + "\nGOOD WORK, TEAM";
            if (!ready) return "<color=#FFB020>NOT READY</color>\n" + Cargo(has, stored, total);
            if (Early) return confirming ? "<color=#FFB020>WITHOUT THE REST?</color>\nPRESS E AGAIN" : "<color=#0AD600>CONTAINER FULL</color>\n" + Cargo(has, stored, total) + "\nPRESS E TO SUBMIT";
            return confirming ? "<color=#FFB020>CONFIRM?</color>\nPRESS E AGAIN" : "<color=#0AD600>READY TO SHIP</color>\n" + Cargo(has, stored, total) + "\nPRESS E TO SUBMIT";
        }

        // Another screen covers the view, so no line at the bottom.
        protected override void OnGUI() { if (!AIHelper.IsChatOpen) base.OnGUI(); }

        // LLASO > Transform to Play Mode: the two screens at the start of a mission.
        public void ShowInScene(PlayLook look)
        {
            int total = LLASO.Finish.MissionFinish.ItemsInCatalog();
            ShowText(look, boardText, Board(false, total > 0, 0, total));
            ShowText(look, kioskText, Kiosk(false, false, false, total > 0, 0, total));
        }

        static void ShowText(PlayLook look, TextMeshPro like, string words)
        {
            if (like == null) return;
            TextMeshPro t = Instantiate(like.gameObject, look.Copy(like.transform)).GetComponent<TextMeshPro>();
            t.transform.localPosition = Vector3.zero;
            t.transform.localRotation = Quaternion.identity;
            t.transform.localScale = Vector3.one;
            t.text = words;
        }

        static void SetText(TextMeshPro t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        // Reads LLASO.OpenArea.CargoStats by reflection so this pack works with or without the open-area pack.
        static bool ReadCargo(out int stored, out int total)
        {
            stored = total = 0;
            if (!statsLooked)
            {
                statsLooked = true;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    statsType = a.GetType("LLASO.OpenArea.CargoStats");
                    if (statsType != null) break;
                }
            }
            if (statsType == null) return false;
            FieldInfo fs = statsType.GetField("boxesStored"), ft = statsType.GetField("boxesTotal"), fh = statsType.GetField("hasData");
            if (fs == null || ft == null) return false;
            stored = (int)fs.GetValue(null);
            total = (int)ft.GetValue(null);
            bool has = fh == null || (bool)fh.GetValue(null);
            return has && total > 0;
        }
    }
}
