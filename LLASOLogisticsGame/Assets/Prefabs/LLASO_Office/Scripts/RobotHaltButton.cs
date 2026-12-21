using System;
using UnityEngine;
using UnityEngine.Events;

namespace LLASO.Office
{
    // The big red button on the office desk. Aim at it and press E.
    // Latching (default): first press engages "halt all robots", the next press releases it.
    // Robot code can listen in two ways:
    //   RobotHaltButton.HaltChanged += engaged => { ... };      (static, from any script)
    //   or the onHalt / onResume UnityEvents in the Inspector.
    // RobotHaltButton.HaltEngaged tells whether the halt is currently on.
    [DisallowMultipleComponent]
    public class RobotHaltButton : MonoBehaviour, IOfficeInteractable
    {
        [Tooltip("The red cap that moves down when pressed.")]
        public Transform cap;
        public bool latching = true;
        public UnityEvent onHalt = new UnityEvent();
        public UnityEvent onResume = new UnityEvent();

        public static event Action<bool> HaltChanged;
        public static bool HaltEngaged { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { HaltChanged = null; HaltEngaged = false; }

        Vector3 capUp;
        float pressTimer;

        public string Prompt { get { return HaltEngaged && latching ? "Release robot halt" : "HALT all robots"; } }

        public void Interact()
        {
            pressTimer = 0.18f;
            bool engage = latching ? !HaltEngaged : true;
            HaltEngaged = latching && engage;
            if (engage) onHalt.Invoke(); else onResume.Invoke();
            if (HaltChanged != null) HaltChanged(engage);
            Debug.Log(engage ? "[LLASO] Robot halt engaged." : "[LLASO] Robot halt released.");
        }

        void Awake()
        {
            if (cap != null) capUp = cap.localPosition;
        }

        void Update()
        {
            if (cap == null) return;
            if (pressTimer > 0f) pressTimer -= Time.deltaTime;
            float down = pressTimer > 0f ? 0.014f : (HaltEngaged ? 0.008f : 0f);
            cap.localPosition = Vector3.MoveTowards(cap.localPosition, capUp - new Vector3(0f, down, 0f), Time.deltaTime * 0.2f);
        }
    }
}
