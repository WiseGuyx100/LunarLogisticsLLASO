using System.Collections;
using LLASO.Carts;
using LLASO.Orders;
using LLASO.PlayMode;
using LLASO.Robots;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Storage
{
    // Driving Bob by hand, from his control post. The camera hangs in the air and looks at the place under his hook.
    //   W A S D   over there        mouse   look around
    //   E         take the cart under the hook, or put it down
    //   R         turn it           Q       leave
    //   B         he works alone, or takes a break (when he knows how)
    public partial class BobCrane
    {
        const float Catch = 0.85f, CatchPlace = 0.75f;          // metres from the hook: that is the cart, or the place, the player means
        const float CameraAway = 8.5f;

        bool driven, leave;
        int tookAt;
        GameObject player;
        Vector3 playerAt;
        Quaternion playerTurn;
        Camera eye;
        readonly System.Collections.Generic.List<Camera> camerasOff = new System.Collections.Generic.List<Camera>();
        ComputerFocus focus;
        MonoBehaviour delta;
        float yaw, pitch;
        string prompt = "";
        bool can;

        public bool Driven { get { return driven; } }

        public void TakeControl()
        {
            if (driven || rig == null) return;
            if (RobotControlHub.Controlled != null) return;
            driven = true;
            leave = false;
            tookAt = Time.frameCount;
            RobotControlHub.Controlled = this;                  // the stations and the other robots don't listen now
            focus = DeliveryManager.Instance != null ? DeliveryManager.Instance.GetComponent<ComputerFocus>() : null;
            if (focus != null) focus.ToolsOff();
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
            mark.Hide();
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
            if (focus != null) focus.ToolsOn();
            idle = 0f;
            if (hoisted != null && !lesson.known) station.Tell("The " + hoisted.Name + " still hangs from " + Name + ".", 5f);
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
                SupplyCart cart;
                CartPlace place;
                Vector3 at;
                float turn;
                Aim(out cart, out place, out at, out turn);
                if (k == null || leave) { Release(); yield break; }
                if (Time.frameCount <= tookAt + 1) { yield return null; continue; }          // that E was for the post
                if (k.rKey.wasPressedThisFrame && hoisted != null) handGoal += 90f;
                if (k.bKey.wasPressedThisFrame && lesson.known) onBreak = !onBreak;
                if (k.eKey.wasPressedThisFrame && can && !RobotDriver.Halted)
                {
                    prompt = "";
                    byPlayer = true;
                    if (hoisted == null) yield return Grab(cart);
                    else yield return PutDown(at, turn, place);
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
            Vector3 want = Quaternion.Euler(0f, yaw, 0f) * way.normalized * Fast;
            speed += Vector3.ClampMagnitude(want - speed, Push * 2f * Time.deltaTime);
            speed.y = 0f;
            Vector3 to = InReach(tip + speed * Time.deltaTime);
            tip = new Vector3(to.x, FlyHeight, to.z);
            PointFor(tip);
        }

        // What E would do here.
        void Aim(out SupplyCart cart, out CartPlace place, out Vector3 at, out float turn)
        {
            cart = null;
            place = null;
            at = new Vector3(tip.x, floor, tip.z);
            turn = 0f;
            can = false;
            prompt = "";
            float near = CatchPlace;
            if (hoisted != null)
            {
                foreach (CartPlace p in store.Places)
                {
                    float d = Flat(p.at - tip);
                    if (p.cart != null || d >= near) continue;
                    near = d;
                    place = p;
                }
                turn = Mathf.Repeat(handGoal + hoistedTurn, 360f);
                if (place != null) { at = place.at; turn = place.turn.eulerAngles.y; }
                can = place != null || IsFree(at, turn);
                prompt = place != null ? "Store it here" : can ? "Put it down" : "There is no room here.";
                Vector3 size = hoisted.Made.Outside;
                mark.Show(at, Quaternion.Euler(0f, turn, 0f), new Vector2(size.x, size.z), can);
                return;
            }
            near = Catch;
            foreach (SupplyCart c in station.Carts) Nearer(c, ref cart, ref near);
            foreach (SupplyCart c in station.Up) Nearer(c, ref cart, ref near);
            if (cart == null) { mark.Show(at, Quaternion.identity, new Vector2(0.4f, 0.4f), false); return; }
            string why = !Fits(cart) ? "The " + cart.Name + " is too big for " + Name + "." : cart.Count == 0 ? "This cart is empty." : cart == station.RobotHas ? CartRobot.Name + " has this one." : "";
            can = why == "" && CanTake(cart);
            prompt = why == "" ? "Take the " + cart.Name : why;
            Vector3 s = cart.Made.Outside;
            mark.Show(cart.transform.position, cart.transform.rotation, new Vector2(s.x + 0.12f, s.z + 0.12f), can);
        }

        void Nearer(SupplyCart c, ref SupplyCart best, ref float near)
        {
            float d = Flat(c.transform.position - tip);
            if (d >= near) return;
            near = d;
            best = c;
        }

        // The camera goes along, and never through a wall or the roof.
        void Look()
        {
            if (eye == null) return;
            Keyboard k = Keyboard.current;
            if (k != null && k.qKey.wasPressedThisFrame) leave = true;
            if (leave && !busy) { Release(); return; }
            if (Mouse.current != null)
            {
                Vector2 d = Mouse.current.delta.ReadValue();
                yaw += d.x * 0.12f;
                pitch = Mathf.Clamp(pitch - d.y * 0.1f, 22f, 82f);
            }
            Vector3 at = new Vector3(tip.x, floor + 1.4f, tip.z);
            Vector3 from = at - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * CameraAway;
            Vector3 p = warehouse.InverseTransformPoint(from);
            p = new Vector3(Mathf.Clamp(p.x, -11f, 12f), Mathf.Clamp(p.y, 1.8f, 8.6f), Mathf.Clamp(p.z, -29f, -1.2f));
            eye.transform.position = warehouse.TransformPoint(p);
            Vector3 way = at - eye.transform.position;
            eye.transform.rotation = Quaternion.LookRotation(way.sqrMagnitude > 0.01f ? way : Vector3.down);
        }

        void OnGUI()
        {
            if (!driven || Event.current.type != EventType.Repaint) return;
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f)), h = size * 2.1f;
            string now = RobotDriver.Halted ? "All robots are halted." : waitsForPerson ? "Somebody stands there. " + Name + " waits." : busy ? "" : prompt;
            if (now != "") CartStation.Line(now, can && !busy && !RobotDriver.Halted ? "E" : null, Screen.height * 0.72f, size, h);
            string keys = "W A S D  move     Mouse  look     " + (hoisted != null ? "R  turn     " : "") + (lesson.known ? "B  " + (onBreak ? "back to work" : "take a break") + "     " : "") + "Q  leave";
            CartStation.Line(keys, null, Screen.height * 0.86f, size * 0.85f, size * 1.8f);
        }
    }
}
