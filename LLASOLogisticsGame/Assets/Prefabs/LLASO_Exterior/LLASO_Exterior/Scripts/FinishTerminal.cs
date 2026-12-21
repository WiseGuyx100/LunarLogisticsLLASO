using System;
using System.Reflection;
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
    // To stop the player from finishing too early, set a check from your own code:
    //   FinishTerminal.CanSubmit = () => allBoxesPacked ? null : "Pack all the cargo first";
    // (return null when it's OK, or the reason shown to the player).
    // The screens read the cargo numbers from LLASO.OpenArea.CargoStats (the open-area pack) when it exists.
    public class FinishTerminal : ExteriorInteractable
    {
        public static event Action<FinishTerminal> Submitted;
        public static Func<string> CanSubmit;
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
        float submittedAt;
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
                return Time.time < confirmUntil ? "Press again to confirm" : "Submit shipment";
            }
        }

        protected override bool ShowKey { get { return !IsSubmitted; } }

        protected override void Interact()
        {
            if (IsSubmitted) return;
            string reason = CanSubmit != null ? CanSubmit() : null;
            if (!string.IsNullOrEmpty(reason)) { Flash(reason); return; }
            if (requireConfirm && Time.time >= confirmUntil) { confirmUntil = Time.time + confirmWindow; return; }
            Submit();
        }

        // Finishes the shipment from code (skips the confirm step and CanSubmit).
        public void Submit()
        {
            if (IsSubmitted) return;
            IsSubmitted = true;
            submittedAt = Time.timeSinceLevelLoad;
            SetBeacons(true);
            foreach (GameObject g in enableOnSubmit) if (g != null) g.SetActive(true);
            foreach (GameObject g in disableOnSubmit) if (g != null) g.SetActive(false);
            Refresh();
            onSubmitted.Invoke();
            if (Submitted != null) Submitted(this);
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
            string cargo = has ? string.Format("CARGO  {0} / {1} BOXES", stored, total) : "CARGO  AWAITING MANIFEST";
            if (IsSubmitted)
            {
                float s = submittedAt;
                string time = string.Format("{0:00}:{1:00}", Mathf.FloorToInt(s / 60f), Mathf.FloorToInt(s % 60f));
                SetText(boardText, "<color=#0AD600>SHIPMENT DISPATCHED</color>\n" + cargo + "\nMISSION TIME  " + time +
                                   "\n<color=#C9A6FF>NEXT STOP: THE MOON</color>");
                SetText(kioskText, "<color=#0AD600>SUBMITTED</color>\n" + missionName + "\nGOOD WORK, TEAM");
            }
            else
            {
                bool confirming = Time.time < confirmUntil;
                SetText(boardText, "<color=#FFB020>AWAITING SHIPMENT</color>\n" + cargo + "\nTRANSPORTER  READY\nLAUNCH DOOR  CLOSED");
                SetText(kioskText, confirming ? "<color=#FFB020>CONFIRM?</color>\nPRESS E AGAIN" : "READY TO SHIP?\n" + cargo + "\nPRESS E TO SUBMIT");
            }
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
