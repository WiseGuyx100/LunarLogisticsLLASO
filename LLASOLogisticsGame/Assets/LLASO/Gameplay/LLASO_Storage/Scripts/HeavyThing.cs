using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.Storage
{
    // Something for Bob to lift: a supply that never goes in a CTB, a closed CTB, or a robot that broke down. It knows where it is now.
    public class HeavyThing
    {
        public readonly Rigidbody body;
        public readonly CtbBag ctb;             // one of these three
        public readonly SupplyItem supply;
        public readonly Breakable robot;
        public SupplyCart cart;                 // where it is now. All empty: on the floor
        public PackingBelt belt;
        public CargoRack rack;
        readonly Vector3 half;                  // half its size, when it isn't turned

        public HeavyThing(Rigidbody body)
        {
            this.body = body;
            ctb = body.GetComponent<CtbBag>();
            supply = body.GetComponent<SupplyItem>();
            half = (ctb != null ? ctb.Kind.size : supply.size) * 0.5f;
        }

        public HeavyThing(Breakable robot)
        {
            this.robot = robot;
            body = robot.Handle;
            half = robot.size * 0.5f;
        }

        public string Name { get { return robot != null ? robot.name : CargoRack.NameOf(body); } }
        public string TheName { get { return robot != null ? robot.name : "the " + Name; } }

        // A supply has its pivot on its floor, a CTB in its middle, and a robot somewhere between its wheels.
        Vector3 Up { get { return robot != null ? robot.middle : supply != null ? new Vector3(0f, half.y, 0f) : Vector3.zero; } }
        public Vector3 Middle { get { return body.transform.position + body.transform.rotation * Up; } }
        public float Top { get { return Middle.y + Extents(body.transform.rotation).y; } }
        public float Bottom { get { return Middle.y - Extents(body.transform.rotation).y; } }

        public void Stand(Vector3 middle, Quaternion turn) 
        {
            if (robot != null) robot.Stand(middle - turn * Up, turn);
            else body.transform.SetPositionAndRotation(middle - turn * Up, turn);
        }

        // How far it reaches to all sides from its middle, when it is turned like that.
        public Vector3 Extents(Quaternion turn)
        {
            Vector3 x = turn * new Vector3(half.x, 0f, 0f), y = turn * new Vector3(0f, half.y, 0f), z = turn * new Vector3(0f, 0f, half.z);
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }

        public static bool IsLoose(Rigidbody b) { return b != null && b.useGravity && !b.isKinematic && b.gameObject.activeInHierarchy; }

        // Is it still there, and does nobody else have it?
        public bool Free
        {
            get
            {
                if (body == null) return false;
                if (robot != null) return robot.CanMend && robot.Where == Stands.OnTheFloor && !robot.mending;
                if (cart != null) return CartStation.Instance != null && cart != CartStation.Instance.Pushed && !CartStation.Instance.RobotHolds(cart) && cart.Items().Contains(supply);
                if (belt != null) return belt.Has(ctb);
                if (rack != null) return rack.Holds(body) && LoadingStation.Instance != null && LoadingStation.Instance.BayRack == rack;
                return IsLoose(body);
            }
        }

        // Does something in the same cart lie on top of it?
        public bool Covered(List<SupplyItem> others)
        {
            Vector3 m = Middle, e = Extents(body.transform.rotation);
            foreach (SupplyItem i in others)
            {
                if (i == supply) continue;
                HeavyThing o = new HeavyThing(i.Body);
                Vector3 p = o.Middle, q = o.Extents(i.transform.rotation);
                if (p.y > m.y + 0.02f && p.y + q.y > m.y + e.y + 0.02f && Mathf.Abs(p.x - m.x) < e.x + q.x - 0.03f && Mathf.Abs(p.z - m.z) < e.z + q.z - 0.03f) return true;
            }
            return false;
        }

        // From here on it hangs from Bob. For everybody else it is in somebody's hands.
        public void Take()
        {
            if (robot != null) { robot.Is(Stands.OnTheHook); return; }
            if (cart != null) cart.Take(supply);
            else if (belt != null) belt.Take(ctb);
            else if (rack != null) rack.Take(body);
            cart = null;
            belt = null;
            rack = null;
            if (supply != null) SupplyItem.StopGlow(supply.GetComponent<ItemInfo>());
            if (!body.isKinematic) body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.useGravity = false;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = false;
        }

        // And from here on it is a loose thing again.
        public void Leave()
        {
            if (robot != null) { robot.Is(Stands.OnTheFloor); return; }
            foreach (Collider c in body.GetComponents<Collider>()) c.enabled = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.useGravity = true;
            body.isKinematic = false;
        }
    }
}
