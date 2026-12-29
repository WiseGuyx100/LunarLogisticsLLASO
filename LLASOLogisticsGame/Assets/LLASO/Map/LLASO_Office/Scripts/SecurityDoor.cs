using UnityEngine;

namespace LLASO.Office
{
    // Sliding security door. Look at the door itself (or at a BadgeReader) and press E to swipe the badge.
    // Stays open while someone is in the doorway, then closes by itself. The leaf has a solid collider, so the door blocks the player when shut.
    // Sits on the "SecurityDoor" object, which also holds a trigger BoxCollider covering both sides of the opening.
    [DisallowMultipleComponent]
    public class SecurityDoor : MonoBehaviour, IOfficeInteractable
    {
        [Tooltip("Door leaf. Slides between its closed and open local positions.")]
        public Transform leaf;
        public Vector3 closedLocal;
        public Vector3 openLocal;

        [Tooltip("Metres per second.")]
        public float speed = 1.4f;

        [Tooltip("Seconds the door stays open after the doorway is clear.")]
        public float autoCloseDelay = 3f;

        [Tooltip("When on, the readers only open the door if PlayerHasBadge is true.")]
        public bool requireBadge = true;

        [Tooltip("Tag on the player object. A CharacterController on the player also counts.")]
        public string playerTag = "Player";

        // Hook for the team's inventory: set false until the player picks up a badge.
        public static bool PlayerHasBadge = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { PlayerHasBadge = true; }

        public bool IsOpen { get; private set; }
        int inside;
        float timer;

        public bool CanOpen { get { return !requireBadge || PlayerHasBadge; } }

        // Tells the readers to light up: true = accepted, false = no badge.
        public event System.Action<bool> Swiped;

        // True while the leaf is still sliding open.
        bool Opening { get { return IsOpen && leaf != null && leaf.localPosition != openLocal; } }

        // ---- aiming at the door leaf (OfficeInteractor finds this through the leaf's collider) ----
        public string Prompt
        {
            get
            {
                if (Opening) return null;
                if (IsOpen) return "Close door";
                return CanOpen ? "Swipe badge" : "Badge required";
            }
        }

        public void Interact()
        {
            // the leaf is still in front of the player while it slides, so a second press must not stop it halfway
            if (Opening) return;
            if (IsOpen) Close();
            else Swipe();
        }

        // Swipe the badge, from the door or from a reader.
        public void Swipe()
        {
            bool ok = CanOpen;
            if (ok) Open();
            if (Swiped != null) Swiped(ok);
        }

        public void Open()
        {
            IsOpen = true;
            timer = autoCloseDelay;
        }

        public void Close()
        {
            IsOpen = false;
        }

        void Update()
        {
            if (IsOpen)
            {
                if (inside > 0) timer = autoCloseDelay;
                else
                {
                    timer -= Time.deltaTime;
                    if (timer <= 0f) IsOpen = false;
                }
            }
            if (leaf == null) return;
            Vector3 target = IsOpen ? openLocal : closedLocal;
            // never close onto someone standing in the doorway
            if (!IsOpen && inside > 0) target = leaf.localPosition;
            leaf.localPosition = Vector3.MoveTowards(leaf.localPosition, target, speed * Time.deltaTime);
        }

        void OnTriggerEnter(Collider other) { if (IsPlayer(other)) inside++; }
        void OnTriggerExit(Collider other) { if (IsPlayer(other)) inside = Mathf.Max(0, inside - 1); }
        void OnDisable() { inside = 0; }

        bool IsPlayer(Collider other)
        {
            if (other.isTrigger) return false;
            bool tagged = false;
            try { tagged = other.CompareTag(playerTag); } catch (UnityException) { }
            return tagged || other.GetComponentInParent<CharacterController>() != null;
        }
    }
}
