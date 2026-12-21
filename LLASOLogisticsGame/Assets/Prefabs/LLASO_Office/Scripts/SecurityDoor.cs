using UnityEngine;

namespace LLASO.Office
{
    // Sliding security door. Opens when a BadgeReader is used, stays open while someone is in the doorway,
    // then closes by itself. The leaf has a solid collider, so the door blocks the player when shut.
    // Sits on the "SecurityDoor" object, which also holds a trigger BoxCollider covering both sides of the opening.
    [DisallowMultipleComponent]
    public class SecurityDoor : MonoBehaviour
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
