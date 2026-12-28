using UnityEngine;

namespace LLASO.PlayMode
{
    // A place that the game uses in Play and that can be dragged in the Scene view. It is saved with the scene.
    // As long as nobody moved it, the game works the place out by itself. To put one back: the three dots on this component > Put Back.
    [SelectionBase, DisallowMultipleComponent]
    public class PlaySpot : MonoBehaviour
    {
        public const string RootName = "LLASO_PlaySpots";

        [HideInInspector] public string id;
        [HideInInspector] public Vector3 usualPlace;
        [HideInInspector] public Quaternion usualTurn = Quaternion.identity;

        public bool Moved
        {
            get { return Vector3.Distance(transform.position, usualPlace) > 0.01f || Quaternion.Angle(transform.rotation, usualTurn) > 0.5f; }
        }

        // On the floor and upright, whatever way it was dragged.
        public void Settle()
        {
            Vector3 at = transform.position, ahead = transform.forward;
            at.y = usualPlace.y;
            ahead.y = 0f;
            transform.SetPositionAndRotation(at, ahead.sqrMagnitude > 0.001f ? Quaternion.LookRotation(ahead) : usualTurn);
            transform.localScale = Vector3.one;
        }

        [ContextMenu("Put Back")]
        public void PutBack()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.Undo.RecordObject(transform, "Put Back");
#endif
            transform.SetPositionAndRotation(usualPlace, usualTurn);
            transform.localScale = Vector3.one;
        }

        // The place somebody dragged in the Scene view. False when it is where it always was, and the game's own place counts.
        public static bool Find(string id, ref Vector3 at, ref Quaternion turn)
        {
            foreach (PlaySpot s in FindObjectsByType<PlaySpot>(FindObjectsSortMode.None))
            {
                if (s.id != id || !s.Moved) continue;
                Vector3 p = s.transform.position, ahead = s.transform.forward;
                p.y = at.y;                                 // the floor may have changed since
                ahead.y = 0f;
                at = p;
                if (ahead.sqrMagnitude > 0.001f) turn = Quaternion.LookRotation(ahead);
                return true;
            }
            return false;
        }
    }
}
