using System.Collections.Generic;
using System.Reflection;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Robots
{
    // Stronger hands for the player, with Charlie's "Machine Love":
    //   E on another one while the hands are full    takes it too: five items, or three CTBs. They wait small at the side of the view, and
    //                                                the next one comes into the hands as soon as the one before it is put down
    //   G on a robot                                 lifts it over the player's head. G again puts it down. A broken one can be carried to
    //                                                the repair dock
    // FirstPersonPickup still does the picking up and putting down of the one in the hands. PlayerBuffs adds this.
    [DefaultExecutionOrder(-197)]       // after PackingStation and TooHeavy, before the carts, the racks and the player's own hands
    public class PlayerHands : MonoBehaviour
    {
        const float Reach = 3f;                                 // the same as FirstPersonPickup
        const float RobotReach = 3.2f, Over = 0.35f;            // metres, and how far over the player's head a robot hangs
        const float Small = 0.2f;                               // metres: how big they look at the side
        const float DockNear = 3.5f;

        FirstPersonPickup hands;
        ItemInspector inspector;
        CharacterController player;
        MethodInfo grab;

        class Extra { public HeavyThing thing; public Vector3 scale; public float size; }
        readonly List<Extra> extras = new List<Extra>();
        HeavyThing next;                                        // the one that E would take now
        float freeFor;
        bool swallowed;
        string prompt = "", robotPrompt = "";
        Breakable lifted, aimed;

        public static PlayerHands Instance { get; private set; }
        public int Extras { get { return extras.Count; } }
        public Breakable Lifted { get { return lifted; } }
        public string Prompt { get { return prompt; } }
        public string RobotPrompt { get { return robotPrompt; } }

        public void SetUp(FirstPersonPickup hands, ItemInspector inspector, CharacterController player)
        {
            Instance = this;
            this.hands = hands;
            this.inspector = inspector;
            this.player = player;
            grab = typeof(FirstPersonPickup).GetMethod("TryPickupObject", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnDisable() { if (swallowed) GiveBackE(); }

        void GiveBackE() { swallowed = false; AIHelper.IsChatOpen = false; }

        void Update()
        {
            prompt = robotPrompt = "";
            next = null;
            extras.RemoveAll(e => e.thing.body == null);
            PlayerBuffs buffs = PlayerBuffs.Instance;
            if (buffs == null || inspector == null || player == null) return;
            bool free = buffs.Free;
            Rigidbody held = inspector.heldItem != null ? inspector.heldItem.GetComponent<Rigidbody>() : null;
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;

            if (lifted != null) { WithRobot(free, k); return; }
            if (!free) { freeFor = 0f; return; }
            if (held == null)
            {
                freeFor += Time.deltaTime;
                if (extras.Count > 0 && freeFor > 0.12f) { GiveNext(); return; }
                if (extras.Count == 0 && PlayerBuffs.Works) AimRobot(k);
                return;
            }
            freeFor = 0f;
            if (!PlayerBuffs.Works) return;
            Aim(held);
            if (next == null || !((k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame))) return;
            AIHelper.IsChatOpen = true;                         // this E is only ours
            swallowed = true;
            Take(next);
        }

        // ---------------------------------------------------------------- more than one

        void Aim(Rigidbody held)
        {
            if (PackingStation.Instance != null && PackingStation.Instance.HasE) return;
            bool ctbs = held.GetComponent<CtbBag>() != null;
            int most = ctbs ? PlayerBuffs.MostCtbs : PlayerBuffs.MostItems;
            Camera cam = Camera.main;
            Ray view = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit near = default(RaycastHit);
            bool found = false;
            foreach (RaycastHit hit in Physics.RaycastAll(view, Reach))
            {
                if (hit.collider.isTrigger || hit.transform.IsChildOf(player.transform) || hit.collider.attachedRigidbody == held || (found && hit.distance >= near.distance)) continue;
                near = hit;
                found = true;
            }
            Rigidbody body = found ? near.collider.attachedRigidbody : null;
            if (body == null || body.GetComponent<ItemInfo>() == null) return;
            CtbBag ctb = body.GetComponent<CtbBag>();
            SupplyItem supply = body.GetComponent<SupplyItem>();
            if ((ctb != null) != ctbs || (ctb == null && (supply == null || !supply.Approved || supply.damaged || supply.Packed))) return;
            PackingBelt belt = ctb != null && PackingBelt.Instance != null && PackingBelt.Instance.Has(ctb) ? PackingBelt.Instance : null;
            if (belt != null ? !belt.StandsStill(ctb) || !ctb.Scanned : !HeavyThing.IsLoose(body)) return;
            if (CartStation.Distance(view) < near.distance) return;                 // it lies in a cart: E puts the other one in there too
            if (extras.Count + 1 >= most) { prompt = ctbs ? "You carry three CTBs already" : "You carry five items already"; return; }
            next = new HeavyThing(body) { belt = belt };
            prompt = "Take this one too, " + (extras.Count + 2) + " of " + most;
        }

        void Take(HeavyThing t)
        {
            t.Take();
            Vector3 size = t.Extents(Quaternion.identity) * 2f;
            extras.Add(new Extra { thing = t, scale = t.body.transform.localScale, size = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) });
            AIHelper.Report("Took the " + t.Name + " too, that makes " + (extras.Count + 1));
            next = null;
            prompt = "";
        }

        // Right in front of the eyes, and FirstPersonPickup takes it from there.
        void GiveNext()
        {
            Extra e = extras[0];
            extras.RemoveAt(0);
            freeFor = 0f;
            Transform eyes = Camera.main.transform, t = e.thing.body.transform;
            t.localScale = e.scale;
            Vector3 flat = eyes.forward;
            flat.y = 0f;
            Quaternion turn = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : t.rotation;
            Vector3 half = e.thing.Extents(turn);
            e.thing.Stand(eyes.position + eyes.forward * (0.3f + half.magnitude), turn);
            e.thing.Leave();
            Physics.SyncTransforms();
            if (grab == null || hands == null || !hands.isActiveAndEnabled) return;
            grab.Invoke(hands, null);
            if (inspector.heldItem != null && inspector.heldItem.gameObject == e.thing.body.gameObject) return;
            e.thing.Take();                                     // a wall or something else was in the way: it waits a little longer
            extras.Insert(0, e);
        }

        void LateUpdate()
        {
            if (swallowed) GiveBackE();
            Camera cam = Camera.main;
            if (cam != null)
                for (int i = 0; i < extras.Count; i++)
                {
                    Extra e = extras[i];
                    if (e.thing.body == null) continue;
                    float k = Mathf.Min(1f, Small / Mathf.Max(0.01f, e.size));
                    Transform t = e.thing.body.transform;
                    t.localScale = e.scale * k;
                    t.SetPositionAndRotation(cam.transform.position + cam.transform.rotation * new Vector3(0.62f, -0.36f + i * 0.17f, 0.9f), cam.transform.rotation * Quaternion.Euler(0f, 25f, 0f));
                }
            if (lifted != null) Hold();
        }

        // ---------------------------------------------------------------- robots

        void AimRobot(Keyboard k)
        {
            Transform eyes = Camera.main.transform;
            Ray view = new Ray(eyes.position, eyes.forward);
            aimed = null;
            float best = float.PositiveInfinity;
            foreach (RobotPower p in RobotPower.All)
            {
                Breakable b = Breakdowns.Find(p.Name);
                if (b == null || !p.Robot.gameObject.activeInHierarchy) continue;
                float d = RobotTalk.Distance(p.Robot, b.middle, b.size, view, RobotReach);
                if (d >= best) continue;
                best = d;
                aimed = b;
            }
            if (aimed == null) return;
            RobotPower power = RobotPower.Of(aimed.name);
            bool may = !power.Steered && !aimed.Loaded && !aimed.mending && (!aimed.Broken || aimed.CanMend);
            if (!may) return;
            robotPrompt = "Pick up " + aimed.name;
            if (k == null || !k.gKey.wasPressedThisFrame) return;
            lifted = aimed;
            lifted.Lift(true);
            robotPrompt = "";
            AIHelper.Report("Picked up the robot " + lifted.name);
        }

        void WithRobot(bool free, Keyboard k)
        {
            if (lifted.robot == null || !lifted.Lifted) { lifted = null; return; }
            if (!free) return;
            robotPrompt = "Put " + lifted.name + " down";
            if (k != null && k.gKey.wasPressedThisFrame) PutDown();
        }

        void Hold()
        {
            Transform eyes = Camera.main != null ? Camera.main.transform : player.transform;
            Vector3 flat = eyes.forward;
            flat.y = 0f;
            Quaternion turn = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat) : lifted.robot.rotation;
            Vector3 at = eyes.position;
            at.y += Over + lifted.size.y * 0.5f;
            lifted.Stand(at - turn * lifted.middle, turn);
        }

        public void PutDown()
        {
            if (lifted == null) return;
            Breakable b = lifted;
            lifted = null;
            if (b.robot == null) return;
            Vector3 flat = Camera.main != null ? Camera.main.transform.forward : player.transform.forward;
            flat.y = 0f;
            Pose2 place = Pose2.Of(player.transform.position, flat).Moved(0f, 0.9f + b.size.z * 0.5f), dock;
            RobotPower power = RobotPower.Of(b.name);
            if (b.Broken)
            {
                bool home = Breakdowns.DockFor(b, out dock) && dock.Distance(place) < DockNear;
                b.Lift(false);
                b.StandAt(home ? dock : place);
                b.Is(home ? Stands.AtHome : Stands.OnTheFloor);
            }
            else
            {
                if (power != null) power.PutNear(place, player.transform.position.y);
                b.Lift(false);
            }
            Physics.SyncTransforms();
            AIHelper.Report("Put the robot " + b.name + " down");
        }

        // Everything is about to be replaced (a saved game, or a new mission).
        public void StartFresh()
        {
            foreach (Extra e in extras) if (e.thing.body != null) { e.thing.body.transform.localScale = e.scale; e.thing.Leave(); }
            extras.Clear();
            if (lifted != null) PutDown();
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (prompt == "" && robotPrompt == "")) return;
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f));
            if (prompt != "") CartStation.Line(prompt, next != null ? "E" : null, Screen.height * 0.72f, size, size * 2.1f);
            if (robotPrompt != "") CartStation.Line(robotPrompt, "G", Screen.height * 0.72f + size * 2.55f, size, size * 2.1f);
        }
    }
}
