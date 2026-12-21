using System;
using UnityEngine;

namespace LLASO.Exterior
{
    // Cantilever slide gate of the truck yard, plus its two boom barriers.
    // Locked by default, so the player can't leave the site: walking up to it only shows "Gate locked".
    // When the team adds trucks, open it from code:  YardGate.Main.Open();  ...  YardGate.Main.Close();
    // Untick "Locked" to let the player open it with E (handy for testing).
    public class YardGate : ExteriorInteractable
    {
        public static YardGate Main { get; private set; }
        public static event Action<YardGate, bool> Moved;   // (gate, opening)

        [Tooltip("The sliding gate panel. Filled by LLASO > Build Exterior.")]
        public Transform panel;
        [Tooltip("Local offset of the panel when fully open.")]
        public Vector3 openOffset = new Vector3(-14.6f, 0f, 0f);
        [Tooltip("Boom arms that lift with the gate.")]
        public Transform[] boomArms = new Transform[0];
        public float boomAngle = 85f;
        [Tooltip("Seconds for a full open or close.")]
        public float travelTime = 9f;
        public bool locked = true;
        public string lockedMessage = "Gate locked: trucks only";

        bool isOpen;
        float t;
        Vector3 closedPos;
        Quaternion[] boomClosed;

        public bool IsOpen { get { return isOpen; } }
        public float OpenAmount { get { return t; } }

        void Awake()
        {
            if (Main == null) Main = this;
            if (panel != null) closedPos = panel.localPosition;
            boomClosed = new Quaternion[boomArms.Length];
            for (int i = 0; i < boomArms.Length; i++)
                if (boomArms[i] != null) boomClosed[i] = boomArms[i].localRotation;
        }

        void OnDestroy() { if (Main == this) Main = null; }

        protected override string Label { get { return locked ? lockedMessage : (isOpen ? "Close gate" : "Open gate"); } }
        protected override bool ShowKey { get { return !locked; } }

        protected override void Interact()
        {
            if (locked) return;
            if (isOpen) Close(); else Open();
        }

        public void Open() { if (!isOpen) { isOpen = true; if (Moved != null) Moved(this, true); } }
        public void Close() { if (isOpen) { isOpen = false; if (Moved != null) Moved(this, false); } }

        protected override void Update()
        {
            base.Update();
            float target = isOpen ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.deltaTime / Mathf.Max(0.1f, travelTime));
            float s = Mathf.SmoothStep(0f, 1f, t);
            if (panel != null) panel.localPosition = closedPos + openOffset * s;
            // booms go up first when opening and come down last when closing
            float b = Mathf.Clamp01(t * 3f);
            for (int i = 0; i < boomArms.Length; i++)
                if (boomArms[i] != null) boomArms[i].localRotation = boomClosed[i] * Quaternion.Euler(0f, 0f, boomAngle * Mathf.SmoothStep(0f, 1f, b));
        }
    }
}
