using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Robots;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Storage
{
    // Driving Bob by hand, from his control post, or from the robot screen of the office computer. The camera hangs in the air and looks at the place under his hook.
    //   W A S D   over there        mouse   look around, the wheel goes closer
    //   Shift     faster            F       he flies by himself: to the next thing, to the rack, or to the rescue pad
    //   E         take what is under the hook, or put it down
    //   R         turn it           Q or 0  leave
    //   B         he works alone, or takes a break (when he knows how)
    public partial class BobCrane
    {
        const float Catch = 0.7f, CatchRack = 1.25f, CatchRobot = 1.1f, CatchPad = 1.5f;            // metres from the hook: that is the thing, or the rack, the player means
        const float Faster = 2f;                                // with Shift
        const float Nearest = 4.5f, Farthest = 11f;             // of the camera

        bool driven, leave;
        int tookAt;
        GameObject player;
        Vector3 playerAt;
        Quaternion playerTurn;
        Camera eye;
        readonly List<Camera> camerasOff = new List<Camera>();
        ComputerFocus focus;
        MonoBehaviour delta;
        float yaw, pitch, away = 8.5f;
        bool focused;                                           // we switched the player's tools off
        bool flies;                                             // with F
        Vector3 flyTo;

        readonly HashSet<Rigidbody> shown = new HashSet<Rigidbody>();       // F was there already
        string prompt = "";
        bool can;

        public bool Driven { get { return driven; } }
        public bool IsControlled { get { return driven; } }     // for the computer

        public void TakeControl()
        {
            if (driven || rig == null) return;
            if (RobotControlHub.Controlled != null) return;
            if (StationPower.Empty(Name)) { station.Tell(Name + " is out of power. Bring a battery from the hangar.", 4f); return; }
            driven = true;
            leave = false;
            tookAt = Time.frameCount;
            RobotControlHub.Controlled = this;                  // the stations and the other robots don't listen now
            focus = DeliveryManager.Instance != null ? DeliveryManager.Instance.GetComponent<ComputerFocus>() : null;
            focused = focus != null && !focus.InUse;            // at the computer they are off already
            if (focused) focus.ToolsOff();
            flies = false;
            shown.Clear();
            DeltaBotRemoteControl d = FindFirstObjectByType<DeltaBotRemoteControl>();
            delta = d != null && d.enabled ? d : null;
            if (delta != null) delta.enabled = false;           // its 0 key works from everywhere

            yaw = post.eulerAngles.y + 180f;                    // the way the player looks
            pitch = 48f;
            camerasOff.Clear();
            Camera main = Camera.main;
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c.enabled && c.targetTexture == null) { c.enabled = false; camerasOff.Add(c); }
            eye = new GameObject("Bob's Camera").AddComponent<Camera>();
            eye.transform.SetParent(transform, false);
            eye.depth = 100f;
            eye.fieldOfView = 58f;
            eye.nearClipPlane = 0.1f;
            eye.farClipPlane = main != null ? main.farClipPlane : 300f;

            FirstPersonPickup hands = FindFirstObjectByType<FirstPersonPickup>(FindObjectsInactive.Include);
            CharacterController body = hands != null ? hands.GetComponentInParent<CharacterController>() : null;
            player = body != null ? body.gameObject : null;
            if (player != null)
            {
                playerAt = player.transform.position;
                playerTurn = player.transform.rotation;
                player.SetActive(false);                        // the same way the other robots do it
            }
            Look();
        }

        public void Release()
        {
            if (!driven) return;
            driven = false;
            prompt = "";
            HideMarks();
            flies = false;
            if (RobotControlHub.Controlled == (IRemoteRobot)this) RobotControlHub.Controlled = null;
            if (eye != null) Destroy(eye.gameObject);
            eye = null;
            if (player != null)
            {
                player.transform.SetPositionAndRotation(playerAt, playerTurn);
                player.SetActive(true);
                ForgetKeys();
            }
            foreach (Camera c in camerasOff) if (c != null) c.enabled = true;
            camerasOff.Clear();
            if (delta != null) delta.enabled = true;
            if (focused) focus.ToolsOn();
            focused = false;
            idle = 0f;
            if (hoisted != null && !lesson.known) station.Tell((hoisted.robot != null ? hoisted.Name : "The " + hoisted.Name) + " still hangs from " + Name + ".", 5f);
        }

        // Somebody who walked up to the post still has W in the memory of FPSMovement, and would walk on by themselves.
        void ForgetKeys()
        {
            FPSMovement walk = player.GetComponentInChildren<FPSMovement>();
            System.Reflection.FieldInfo f = typeof(FPSMovement).GetField("_moveInput", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (walk != null && f != null && f.FieldType == typeof(Vector2)) f.SetValue(walk, Vector2.zero);
        }

        // One turn at the controls, from Life().
        IEnumerator Drive()
        {
            homing = false;
            if (tip.y < FlyHeight - 0.02f) yield return Go(new Vector3(tip.x, FlyHeight, tip.z), Lifting);
            while (driven)
            {
                Keyboard k = Keyboard.current;
                HeavyThing thing;
                CargoRack rack;
                Vector3 at;
                bool pad;
                Aim(out thing, out rack, out at, out pad);
                if (k == null || leave) { Release(); yield break; }
                if (Time.frameCount <= tookAt + 1) { yield return null; continue; }          // that E was for the post
                if (k.fKey.wasPressedThisFrame && !RobotDriver.Halted) FlyToNext();
                if (k.rKey.wasPressedThisFrame && hoisted != null) handGoal += 90f;
                if (k.bKey.wasPressedThisFrame && lesson.known) onBreak = !onBreak;
                if (k.eKey.wasPressedThisFrame && can && !RobotDriver.Halted)
                {
                    flies = false;
                    prompt = "";
                    byPlayer = true;
                    if (hoisted == null) yield return Grab(thing);
                    else if (pad) yield return PutOnPad();
                    else if (rack != null) yield return PutOn(rack);
                    else yield return PutDown(at);
                    byPlayer = false;
                    continue;
                }
                Steer(k);
                yield return null;
            }
        }

        void Steer(Keyboard k)
        {
            Vector3 way = Vector3.zero;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) way.z += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) way.z -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) way.x += 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) way.x -= 1f;
            if (RobotDriver.Halted) { speed = Vector3.zero; return; }
            Vector3 want = Quaternion.Euler(0f, yaw, 0f) * way.normalized * Fast * (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed ? Faster : 1f);
            if (way != Vector3.zero) flies = false;             // the player takes over
            if (flies)
            {
                Vector3 left = flyTo - tip;
                left.y = 0f;
                float far = left.magnitude;
                if (far < 0.03f) { flies = false; speed = Vector3.zero; return; }
                want = left / far * Mathf.Min(Fast * Faster, Mathf.Sqrt(2f * Push * far) * 0.9f + 0.03f);
            }
            speed += Vector3.ClampMagnitude(want - speed, Push * 2f * Time.deltaTime);
            speed.y = 0f;
            Vector3 to = InReach(tip + speed * Time.deltaTime);
            tip = new Vector3(to.x, FlyHeight, to.z);
            PointFor(tip);
        }

        // F: where the player most likely wants to go now.
        void FlyToNext()
        {
            flies = true;
            Breakdowns down = Breakdowns.Instance;
            if (hoisted != null)
            {
                CargoRack bay = LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null;
                int shelf;
                Vector3 at;
                if (hoisted.robot != null) flyTo = InReach(down.PadMiddle);
                else if (bay != null && ShelfFor(bay, hoisted, out shelf) == Fit.Yes) flyTo = InReach(bay.transform.TransformPoint(new Vector3(0f, 0f, CargoRack.Depth * 0.5f + 0.4f)));
                else if (FreeFloor(tip, hoisted.Extents(hoisted.body.transform.rotation) * 2f, out at)) flyTo = at;
                else flies = false;
                return;
            }
            // the closest one where F wasn't yet: a broken robot first, then what only he can lift
            List<HeavyThing> all = Things().FindAll(t => t.rack == null);
            if (all.Count == 0) { flies = false; return; }
            if (!all.Exists(t => !shown.Contains(t.body))) shown.Clear();
            HeavyThing best = null;
            float least = 0f;
            foreach (HeavyThing t in all)
            {
                if (shown.Contains(t.body) && t.robot == null) continue;
                float d = Flat(t.Middle - tip) + (t.robot != null ? -1000f : TooHeavy.Is(t.body) ? 0f : 100f);
                if (best != null && d >= least) continue;
                best = t;
                least = d;
            }
            shown.Add(best.body);
            flyTo = InReach(best.Middle);
        }

        // Squares on what he can lift, and a line down from the hook.
        void ShowMarks()
        {
            int n = 0;
            if (hoisted == null && !busy)
                foreach (HeavyThing t in under)
                {
                    if (n == marks.Count) break;
                    if (t.body == null || t.body == aimed || !t.Free) continue;
                    Vector3 m = t.Middle, s = t.Extents(t.body.transform.rotation);
                    marks[n++].Show(new Vector3(m.x, t.Top, m.z), Quaternion.identity, new Vector2(s.x * 2f, s.z * 2f), true);
                }
            for (; n < marks.Count; n++) marks[n].Hide();
            if (busy) mark.Hide();
            float top = hoisted != null ? hoisted.Bottom : tip.y, low = !busy && mark.root.gameObject.activeSelf ? mark.root.position.y : floor;
            bool line = !busy && top - low > 0.2f;
            if (plumb.gameObject.activeSelf != line) plumb.gameObject.SetActive(line);
            if (!line) return;
            plumb.position = new Vector3(tip.x, (top + low) * 0.5f, tip.z);
            plumb.localScale = new Vector3(0.02f, top - low, 0.02f);
        }

        void HideMarks()
        {
            mark.Hide();
            foreach (StoreLook.Mark m in marks) m.Hide();
            if (plumb != null && plumb.gameObject.activeSelf) plumb.gameObject.SetActive(false);
        }

        Rigidbody aimed;                                        // under the hook
        List<HeavyThing> under = new List<HeavyThing>();
        float nextAim;

        // What E would do here.
        void Aim(out HeavyThing thing, out CargoRack rack, out Vector3 at, out bool pad)
        {
            pad = false;
            thing = null;
            aimed = null;
            rack = null;
            at = new Vector3(tip.x, floor, tip.z);
            can = false;
            prompt = "";
            Breakdowns down = Breakdowns.Instance;
            if (hoisted != null && hoisted.robot != null && down != null && Flat(down.PadMiddle - tip) < CatchPad)
            {
                pad = true;
                can = down.PadFree;
                prompt = can ? "Put " + hoisted.Name + " on the rescue pad" : "Something stands on the rescue pad.";
                mark.Show(new Vector3(down.PadMiddle.x, down.PadHeight, down.PadMiddle.z), down.PadTurn, new Vector2(2.4f, 2.5f), can);
                return;
            }
            if (hoisted != null)
            {
                CargoRack bay = LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null;
                if (bay != null && hoisted.robot == null && Flat(bay.transform.TransformPoint(new Vector3(0f, 0f, CargoRack.Depth * 0.5f)) - tip) < CatchRack)
                {
                    int shelf;
                    Fit fit = ShelfFor(bay, hoisted, out shelf);
                    rack = bay;
                    can = fit == Fit.Yes;
                    prompt = can ? "Put it on the rack" : LoadingStation.Why(fit);
                    mark.Show(new Vector3(bay.transform.position.x, floor, bay.transform.position.z), bay.transform.rotation, new Vector2(CargoRack.Width + 0.12f, CargoRack.Depth + 0.12f), can);
                    return;
                }
                Vector3 half = hoisted.Extents(Quaternion.Euler(0f, handGoal, 0f) * hoistedTurn);
                can = IsFree(at, half);
                prompt = can ? "Put it down" : "There is no room here.";
                mark.Show(at, Quaternion.identity, new Vector2(half.x * 2f, half.z * 2f), can);
                return;
            }
            if (Time.time >= nextAim || under.Exists(t => !t.Free)) { under = Things(); nextAim = Time.time + 0.2f; }
            float near = Catch;
            foreach (HeavyThing t in under)
            {
                float d = Flat((t.rack != null ? InFront(t.rack, t) : t.Middle) - tip) + (t.rack != null ? 0.1f : 0f);
                if (t.robot != null && d < CatchRobot) d = Mathf.Min(d, Catch - 0.01f);      // it is big
                if (d >= near) continue;
                near = d;
                thing = t;
            }
            if (thing == null) { mark.Show(at, Quaternion.identity, new Vector2(0.4f, 0.4f), false); return; }
            can = true;
            aimed = thing.body;
            prompt = "Lift " + thing.TheName + (thing.robot == null ? ", " + thing.body.mass.ToString("0") + " kg" : "");
            Vector3 m = thing.Middle, s = thing.Extents(thing.body.transform.rotation);
            mark.Show(new Vector3(m.x, thing.Top, m.z), Quaternion.identity, new Vector2(s.x * 2f + 0.1f, s.z * 2f + 0.1f), true);
        }

        // The camera goes along, and never through a wall or the roof.
        void Look()
        {
            if (eye == null) return;
            Keyboard k = Keyboard.current;
            if (k != null && Time.frameCount > tookAt + 1 && (k.qKey.wasPressedThisFrame || k.digit0Key.wasPressedThisFrame || k.numpad0Key.wasPressedThisFrame)) leave = true;
            if (leave && !busy) { Release(); return; }
            if (Mouse.current != null)
            {
                Vector2 d = Mouse.current.delta.ReadValue();
                yaw += d.x * 0.12f;
                pitch = Mathf.Clamp(pitch - d.y * 0.1f, 22f, 82f);
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (wheel != 0f) away = Mathf.Clamp(away - Mathf.Sign(wheel) * 0.8f, Nearest, Farthest);
            }
            Vector3 at = new Vector3(tip.x, floor + 1.4f, tip.z);
            Vector3 from = at - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * away;
            Vector3 p = warehouse.InverseTransformPoint(from);
            p = new Vector3(Mathf.Clamp(p.x, -11f, 12f), Mathf.Clamp(p.y, 1.8f, 8.6f), Mathf.Clamp(p.z, -29f, -1.2f));
            eye.transform.position = warehouse.TransformPoint(p);
            Vector3 way = at - eye.transform.position;
            eye.transform.rotation = Quaternion.LookRotation(way.sqrMagnitude > 0.01f ? way : Vector3.down);
        }

        // What there is to do, and what is on his rack.
        string Overview()
        {
            int heavy = 0;
            foreach (HeavyThing t in under) if (t.rack == null && t.robot == null && t.body != null) heavy++;
            CargoRack bay = LoadingStation.Instance != null ? LoadingStation.Instance.BayRack : null;
            string words = BrokenOne() != null ? Breakdowns.Broken.name + " needs help     " : "";
            words += "To lift: " + heavy + "     ";
            return words + (bay == null ? "No rack" : "Rack: " + CtbBag.Items(bay.Count) + ", " + bay.Load.ToString("0") + " kg");
        }

        void OnGUI()
        {
            if (!driven || Event.current.type != EventType.Repaint) return;
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f)), h = size * 2.1f;
            string now = RobotDriver.Halted ? "All robots are halted." : waitsForPerson ? "Somebody stands there. " + Name + " waits." : busy ? "" : prompt;
            if (now != "") CartStation.Line(now, can && !busy && !RobotDriver.Halted ? "E" : null, Screen.height * 0.72f, size, h);
            CartStation.Line(Overview(), null, Screen.height * 0.04f, size * 0.85f, size * 1.8f);
            string keys = "W A S D  move     Shift  faster     F  " + (hoisted == null ? "next thing" : hoisted.robot != null ? "rescue pad" : "rack") + "     "
                + (hoisted != null ? "R  turn     " : "") + (lesson.known ? "B  " + (onBreak ? "back to work" : "take a break") + "     " : "") + "Q  leave";
            CartStation.Line(keys, null, Screen.height * 0.86f, size * 0.85f, size * 1.8f);
        }
    }
}
