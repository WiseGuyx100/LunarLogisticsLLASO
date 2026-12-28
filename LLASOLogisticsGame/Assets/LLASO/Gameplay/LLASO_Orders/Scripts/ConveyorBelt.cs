using UnityEngine;

namespace LLASO.Orders
{
    // Pushes loose physics objects that land on a belt, such as a CTB the player puts down: forward, and gently to the
    // middle so they don't catch on the rails. A supply that is put back on
    // a belt joins the line again as soon as there is a gap for it.
    // DeliveryManager adds this to every belt when the game starts.
    public class ConveyorBelt : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;     // world space
        public Vector3 center;                          // any point on the middle line
        public float speed = 0.8f;

        void OnCollisionStay(Collision hit)
        {
            Rigidbody rb = hit.rigidbody;
            if (rb == null || rb.isKinematic || !rb.useGravity) return;     // no gravity: the player is holding it

            SupplyItem supply = rb.GetComponent<SupplyItem>();
            if (supply != null && DeliveryManager.Instance != null && DeliveryManager.Instance.PutBack(supply)) return;

            Vector3 side = Vector3.Cross(Vector3.up, direction);
            float off = Vector3.Dot(rb.worldCenterOfMass - center, side);
            Vector3 v = direction * speed - side * Mathf.Clamp(off * 3f, -speed, speed);
            v.y = rb.linearVelocity.y;
            rb.linearVelocity = v;
            rb.angularVelocity = Vector3.zero;
        }
    }
}
