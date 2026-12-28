using UnityEngine;

namespace LLASO.Lobby
{
    // The lobby's glass doors: they slide apart when the player or a robot comes close, from either side.
    [DisallowMultipleComponent]
    public class SlidingEntrance : MonoBehaviour
    {
        public Transform[] leaves = new Transform[0];
        [Tooltip("Which way each leaf slides, in this object's local space.")] public Vector3[] slide = new Vector3[0];
        public Vector3 center;
        [Tooltip("How close somebody has to be, in metres.")] public float range = 3.4f;
        public float openTime = 0.8f;

        Vector3[] home;
        float open;

        void Start()
        {
            home = new Vector3[leaves.Length];
            for (int i = 0; i < leaves.Length; i++) home[i] = leaves[i].localPosition;
        }

        void Update()
        {
            open = Mathf.MoveTowards(open, SomebodyNear() ? 1f : 0f, Time.deltaTime / Mathf.Max(0.05f, openTime));
            float k = open * open * (3f - 2f * open);
            for (int i = 0; i < leaves.Length; i++) leaves[i].localPosition = home[i] + slide[i] * k;
        }

        bool SomebodyNear()
        {
            foreach (Collider c in Physics.OverlapSphere(transform.TransformPoint(center), range, ~0, QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<CharacterController>() != null) return true;
            return false;
        }
    }
}
