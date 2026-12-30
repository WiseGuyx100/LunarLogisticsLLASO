using UnityEngine;

namespace LLASO.Orders
{
    // An ordered supply in the world. The object itself (size, collider, weight) always comes from the catalog.
    // The model is only what it looks like, so it can be swapped without touching anything else:
    //   1. Resources/ItemModels/<item id>               for one item, for example FOOD-01.fbx or a FOOD-01 prefab
    //   2. Resources/ItemModels/<first part of the id>  for a whole family, for example FOOD.fbx
    //   3. Resources/ItemModels_Placeholder/<item id>   the simple models that come with this pack
    // Whatever size or pivot the model has, it is centred and scaled to the item's real size.
    public class SupplyItem : MonoBehaviour
    {
        public string id;
        public string itemName;
        public bool cold;               // belongs in the blue section
        public bool fragile;
        public Vector3 size;            // width, height, length in metres
        public bool damaged;            // arrived broken, and looks like it
        public bool inspected;          // Alpha let it through
        public bool bonus;              // Alpha fixed it: one more research point in the container, and it glimmers
        public bool wise;               // Alpha scanned it with "Mainframe": a robot that sees one good job with it knows that job at once
        public bool Gone { get; set; }  // on its way out of the game: sent back, or cleared for a new mission

        public Supply Supply { get; private set; }

        // Only these count as loaded. Without the sorting station nothing has to be inspected.
        public bool Approved { get { return inspected || DeliveryManager.Instance == null || !DeliveryManager.Instance.Inspecting; } }

        public Rigidbody Body { get; private set; }

        // FirstPersonPickup switches gravity off for as long as the player holds something. In a closed CTB it is held with the CTB.
        public bool Held { get { return Packed ? Carrier != null && !Carrier.useGravity : !Body.useGravity; } }

        // In a CTB (LLASO_Packing). It is still this object, but a child of the CTB, and switched off while the CTB is closed.
        public bool Packed { get; private set; }
        public int Day { get; private set; }                    // the mission day of that CTB, 0 when it is in none
        public Rigidbody Carrier { get; set; }                  // the CTB, once it is closed
        public Vector3 Place { get { return Carrier != null ? Carrier.position : transform.position; } }

        Transform looseParent;
        string scanId;

        Vector3 joinedFrom;             // where it was when it was put back on a belt
        Quaternion joinedTurn;
        float joining;                  // 1 to 0 while it slides to the middle

        public static SupplyItem Create(Supply supply, Transform parent, bool damaged = false)
        {
            GameObject g = new GameObject(supply.itemName);
            g.transform.SetParent(parent, false);

            SupplyItem item = g.AddComponent<SupplyItem>();
            item.Supply = supply;
            item.id = supply.id;
            item.itemName = supply.itemName;
            item.cold = supply.cold;
            item.fragile = supply.fragile;
            item.size = supply.size;
            g.AddComponent<ItemInfo>().itemId = SupplyScanData.Register(supply);        // makes it a thing the player can carry and scan

            BoxCollider box = g.AddComponent<BoxCollider>();
            box.size = supply.size;
            box.center = new Vector3(0f, supply.size.y / 2f, 0f);

            item.Body = g.AddComponent<Rigidbody>();
            item.Body.mass = Mathf.Max(0.1f, supply.mass);
            item.Body.isKinematic = true;               // the belt moves it, physics can't knock it off
            item.Body.interpolation = RigidbodyInterpolation.Interpolate;

            AddModel(g.transform, supply);
            item.damaged = damaged;
            if (damaged) DamageMarks.Add(g.transform, supply.size);
            return item;
        }

        // As good as new: a clean model instead of the one with the cracks.
        public void Fix(bool worthMore)
        {
            if (!damaged) return;
            damaged = false;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform old = transform.GetChild(i);
                old.SetParent(null, true);              // it is only gone at the end of the frame
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            AddModel(transform, Supply);
            if (worthMore) MakeBonus();
            Glimmers.Burst(this);
        }

        public void MakeBonus()
        {
            bonus = true;
            Glimmers.Add(this);
        }

        // Is there one in this CTB or cart, or on this rack? Also in closed ones.
        public static bool AnyWise(Component inside)
        {
            foreach (SupplyItem i in inside.GetComponentsInChildren<SupplyItem>(true)) if (i.wise && !i.Gone) return true;
            return false;
        }

        public void GoIntoBag(Transform bag, int day)
        {
            Packed = true;
            Day = day;
            looseParent = transform.parent;
            if (!Body.isKinematic) Body.linearVelocity = Body.angularVelocity = Vector3.zero;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
            foreach (Collider c in GetComponents<Collider>()) c.enabled = false;
            ItemInfo info = GetComponent<ItemInfo>();           // the CTB is the box now, or the cargo screens would count both
            scanId = info.itemId;
            StopGlow(info);
            Destroy(info);
            transform.SetParent(bag, true);
        }

        public void ComeOut()
        {
            Packed = false;
            Day = 0;
            Carrier = null;
            transform.SetParent(looseParent, true);
            gameObject.AddComponent<ItemInfo>().itemId = scanId;
            foreach (Collider c in GetComponents<Collider>()) c.enabled = true;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.useGravity = true;
            Body.isKinematic = false;
        }

        // Out of the game at once. Destroy alone would leave it standing until the end of the frame.
        public void Remove()
        {
            Gone = true;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        // The tablet's find-glow would stay on a box that changes while it glows.
        public static void StopGlow(ItemInfo info)
        {
            if (info != null && ItemTracker.Instance != null && ItemTracker.Instance.Highlighted == info) ItemTracker.Instance.ClearHighlight();
        }

        // From the belt to the player's hands, or to normal physics.
        public void LeaveBelt()
        {
            Body.isKinematic = false;
        }

        public void JoinBelt()
        {
            joinedFrom = transform.position;
            joinedTurn = transform.rotation;
            joining = 1f;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.isKinematic = true;
        }

        public void Ride(Vector3 position, Quaternion turn, float dt)
        {
            if (joining > 0f)
            {
                joining = Mathf.Max(0f, joining - dt / 0.3f);
                float k = Mathf.SmoothStep(0f, 1f, joining);
                position = Vector3.Lerp(position, joinedFrom, k);
                turn = Quaternion.Slerp(turn, joinedTurn, k);
            }
            Body.MovePosition(position);
            Body.MoveRotation(turn);
        }

        // Also for the pictures on the screens: only the looks, no physics.
        public static void AddModel(Transform root, Supply supply)
        {
            GameObject source = Resources.Load<GameObject>("ItemModels/" + supply.id);
            if (source == null) source = Resources.Load<GameObject>("ItemModels/" + supply.id.Split('-')[0]);
            if (source == null) source = Resources.Load<GameObject>("ItemModels_Placeholder/" + supply.id);

            GameObject model = source != null ? Instantiate(source) : GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.name = "Model";
            foreach (Joint j in model.GetComponentsInChildren<Joint>()) Destroy(j);
            foreach (Rigidbody rb in model.GetComponentsInChildren<Rigidbody>())
            {
                rb.isKinematic = true;          // Destroy only happens at the end of the frame, it must not fall until then
                Destroy(rb);
            }
            foreach (Collider c in model.GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
                Destroy(c);                     // the player's hands measure every collider, also the ones that are off
            }
            Fit(root, model.transform, supply.size);
        }

        // Turns the model the way it fits best, scales it evenly and stands it on the middle of the item's floor.
        static void Fit(Transform root, Transform model, Vector3 size)
        {
            Transform holder = new GameObject("Fit").transform;
            model.position = Vector3.zero;
            model.SetParent(holder, true);

            Quaternion best = Quaternion.identity;
            float bestScale = 0f;
            foreach (Quaternion turn in Turns)
            {
                holder.rotation = turn;
                Vector3 s = ModelBounds(holder).size;
                float scale = Mathf.Min(size.x / Mathf.Max(s.x, 0.0001f), size.y / Mathf.Max(s.y, 0.0001f), size.z / Mathf.Max(s.z, 0.0001f));
                if (scale <= bestScale * 1.05f) continue;       // turn it only when that clearly helps
                bestScale = scale;
                best = turn;
            }
            holder.rotation = best;
            holder.localScale = Vector3.one * bestScale;
            Bounds b = ModelBounds(holder);
            Vector3 offset = new Vector3(-b.center.x, -b.min.y, -b.center.z);

            holder.SetParent(root, false);
            holder.localPosition = offset;
            holder.localRotation = best;
        }

        // upright first, then lying down (tall things such as gas tanks travel on their side)
        static readonly Quaternion[] Turns =
        {
            Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(0f, 90f, 90f),
        };

        // Measured from the corners of every mesh, so it is exact at any angle and doesn't wait for a frame.
        static Bounds ModelBounds(Transform model)
        {
            Bounds all = new Bounds();
            bool first = true;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                Bounds b = r.localBounds;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                    corner = m.MultiplyPoint3x4(corner);
                    if (first) all = new Bounds(corner, Vector3.zero);
                    else all.Encapsulate(corner);
                    first = false;
                }
            }
            return all;
        }
    }
}
