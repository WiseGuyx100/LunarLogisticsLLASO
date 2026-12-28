using UnityEngine;

namespace LLASO.Exterior
{
    // Swing door (the warehouse's side exit to the break patio). E opens and closes it.
    // The leaf turns about its hinge, which is the "Hinge" child set up by the builder.
    public class ExteriorDoor : ExteriorInteractable
    {
        [Tooltip("Hinge transform; the leaf is its child.")]
        public Transform hinge;
        [Tooltip("Open angle in degrees. Positive swings the leaf outward.")]
        public float openAngle = 95f;
        public float speed = 1.6f;
        public string openLabel = "Open door";
        public string closeLabel = "Close door";
        public bool startOpen;

        bool isOpen;
        float t;
        Quaternion closedRot;

        void Awake()
        {
            if (hinge != null) closedRot = hinge.localRotation;
            isOpen = startOpen;
            t = startOpen ? 1f : 0f;
            Apply();
        }

        protected override string Label { get { return isOpen ? closeLabel : openLabel; } }

        protected override void Interact() { isOpen = !isOpen; }

        public void Open() { isOpen = true; }
        public void Close() { isOpen = false; }

        protected override void Update()
        {
            base.Update();
            float target = isOpen ? 1f : 0f;
            if (!Mathf.Approximately(t, target))
            {
                t = Mathf.MoveTowards(t, target, speed * Time.deltaTime);
                Apply();
            }
        }

        void Apply()
        {
            if (hinge != null) hinge.localRotation = closedRot * Quaternion.Euler(0f, openAngle * Mathf.SmoothStep(0f, 1f, t), 0f);
        }
    }
}
