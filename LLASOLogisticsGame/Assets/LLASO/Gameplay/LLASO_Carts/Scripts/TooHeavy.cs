using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Robots;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Carts
{
    // Some things nobody can lift: spacesuits, and CTBs that are really full. Those are for Bob.
    //   E on one that lies on the floor        shove it along the floor (HeavyCarry keeps it down there)
    //   E on a heavy closed CTB on a bench     it slides onto the packing belt
    //   E on one anywhere else                 a line that says it is too heavy
    // StorageStation adds this when Bob has his bay. Without Bob everything can be carried, like before.
    [DefaultExecutionOrder(-198)]       // after PackingStation, before the other stations and FirstPersonPickup
    public class TooHeavy : MonoBehaviour
    {
        public const float Limit = 90f;                 // kg that a person still lifts
        public const string Words = "Too heavy to lift. That is a job for Bob.";
        const float Reach = 3f;                         // the same as FirstPersonPickup

        public static TooHeavy Instance { get; private set; }

        enum Do { Nothing, Explain, Shove, Belt }

        ComputerFocus focus;
        ItemInspector inspector;
        CharacterController player;
        Do action;
        CtbBag ctb;
        float beltAt;
        string prompt = "";
        bool swallowed;

        public string Prompt { get { return prompt; } }

        public static bool Is(Rigidbody body) { return Instance != null && !PlayerBuffs.Works && body != null && body.mass > Limit && body.mass * CtbUpgrades.Share(body.GetComponent<CtbBag>()) > Limit; }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            inspector = FindFirstObjectByType<ItemInspector>();
            if (DeliveryManager.Instance != null) focus = DeliveryManager.Instance.GetComponent<ComputerFocus>();
            FirstPersonPickup hands = FindFirstObjectByType<FirstPersonPickup>();
            if (hands != null) player = hands.GetComponentInParent<CharacterController>();
        }

        void Update()
        {
            LookAround();
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            bool pressed = (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
            if (!pressed || action == Do.Nothing || action == Do.Shove) return;         // the player's own hands take it from there
            AIHelper.IsChatOpen = true;                                                 // this E is only ours
            swallowed = true;
            if (action == Do.Belt && PackingBelt.Instance.Put(ctb, beltAt, 1.5f)) AIHelper.Report("Slid a heavy " + ctb.name + " onto the packing belt");
        }

        void LateUpdate() { if (swallowed) GiveBackE(); }
        void OnDisable() { if (swallowed) GiveBackE(); }

        void GiveBackE()
        {
            swallowed = false;
            AIHelper.IsChatOpen = false;
        }

        void LookAround()
        {
            action = Do.Nothing;
            prompt = "";
            Camera cam = Camera.main;
            if (cam == null || player == null || (inspector != null && inspector.heldItem != null) || CartStation.IsPushing || (focus != null && focus.InUse) || RobotControlHub.Controlled != null ||
                AIHelper.IsChatOpen || (PackingStation.Instance != null && PackingStation.Instance.HasE)) return;
            Ray view = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit near = default(RaycastHit);
            bool found = false;
            foreach (RaycastHit hit in Physics.RaycastAll(view, Reach))
            {
                if (hit.transform.IsChildOf(player.transform) || (found && hit.distance >= near.distance)) continue;
                near = hit;
                found = true;
            }
            if (!found) return;
            Rigidbody body = near.collider.attachedRigidbody;
            if (!Is(body) || body.GetComponent<ItemInfo>() == null) return;
            float close = CartStation.Distance(view);
            if (close < near.distance) return;
            SupplyItem supply = body.GetComponent<SupplyItem>();
            ctb = body.GetComponent<CtbBag>();
            bool loose = !body.isKinematic && body.useGravity;
            if (loose && supply != null && !supply.Approved) return;                     // Alpha has to see it first, so it may be carried back
            string name = CargoRack.NameOf(body);
            if (loose && near.collider.bounds.min.y < player.bounds.min.y + 0.3f)
            {
                action = Do.Shove;
                prompt = "Shove the " + name + ", " + body.mass.ToString("0") + " kg";
            }
            else if (loose && ctb != null && PackingBelt.Instance != null && !ctb.Scanned && PackingBelt.Instance.InReach(ctb, out beltAt))
            {
                action = Do.Belt;
                prompt = "Slide it onto the belt";
            }
            else
            {
                action = Do.Explain;
                prompt = Words;
            }
        }

        void OnGUI()
        {
            if (action == Do.Nothing || Event.current.type != EventType.Repaint) return;
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f));
            CartStation.Line(prompt, action == Do.Explain ? null : "E", Screen.height * 0.72f, size, size * 2.1f);
        }
    }
}
