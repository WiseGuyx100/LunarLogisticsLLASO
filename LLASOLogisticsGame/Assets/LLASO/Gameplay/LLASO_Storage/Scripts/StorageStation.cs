using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Storage
{
    // The red racks. The two lower shelves are for single supplies, by hand:
    //   E with a checked supply, at a shelf     put it there
    //   E on a supply on a shelf                take it
    // It also sets up Bob's bay: his control post, the place for the Water and Gear cart, and the place for the rolling rack.
    // CartStation adds this when the game starts, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(-192)]       // between CartStation and LoadingStation, and before FirstPersonPickup
    public class StorageStation : MonoBehaviour
    {
        public const int Version = 2;
        public static StorageStation Instance { get; private set; }

        const float Reach = 2.6f;
        const string RackName = "RackRed_", PostSpot = "Bob's Control Post", RackSpot = "Bob's Rack", CartSpot = "Bob's Water and Gear Place";

        // Bob's bay, seen from the warehouse. The post looks to the wall, so the player looks into the hall.
        static readonly Vector3 PostAt = new Vector3(8.7f, 0f, -9.6f), RackAt = new Vector3(5.7f, 0f, -7.1f), CartAt = new Vector3(5.7f, 0f, -16.4f);
        const float PostTurn = 90f, RackTurn = 180f, CartTurn = 270f;

        enum Do { Nothing, Explain, Put, Take }

        readonly List<StoreShelf> shelves = new List<StoreShelf>();
        CartStation station;
        float floor;
        ComputerFocus focus;
        ItemInspector inspector;
        StoreLook look;
        RackLook lines;
        RackLook.Outline ghost;

        Do action, waiting;
        StoreShelf shelf;
        SupplyItem item;
        string prompt = "";
        int waitUntil;
        bool swallowed;
        SupplyItem leaving;             // just taken, still between the shelves
        StoreShelf leavingFrom;

        public IReadOnlyList<StoreShelf> Shelves { get { return shelves; } }
        public bool HasBay { get; private set; }                        // Bob works here
        public Vector3 GearPlace { get; private set; }                  // for the Water and Gear cart
        public Quaternion GearTurn { get; private set; }

        // ---------------------------------------------------------------- setting up

        public static void StartUp(CartStation station, Transform warehouse, TMP_FontAsset font)
        {
            if (station.GetComponent<StorageStation>() != null) return;
            StorageStation s = station.gameObject.AddComponent<StorageStation>();
            s.station = station;
            s.SetUp(warehouse, font);
        }

        void SetUp(Transform warehouse, TMP_FontAsset font)
        {
            Instance = this;
            floor = warehouse.position.y;
            List<Transform> racks = Racks(warehouse);
            if (racks.Count == 0) { Debug.LogWarning("Storage: the red racks weren't found, so nothing can be stored."); return; }
            focus = DeliveryManager.Instance != null ? DeliveryManager.Instance.GetComponent<ComputerFocus>() : null;
            inspector = FindFirstObjectByType<ItemInspector>();
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material plain = cube.GetComponent<MeshRenderer>().sharedMaterial;
            cube.SetActive(false);
            Destroy(cube);
            look = new StoreLook(plain);
            lines = new RackLook(plain, font);
            ghost = lines.Ghost(transform);
            Transform things = new GameObject("Red Shelves").transform;
            things.SetParent(transform, false);
            foreach (Transform rack in racks)
                foreach (Transform slot in Slots(rack))
                {
                    if (Level(slot) < 3) shelves.Add(new StoreShelf(rack, slot, Level(slot) == 1 ? 1.3f : 1.0f, things));
                }

            Transform bob = Bob();
            if (bob == null) { Debug.LogWarning("Storage: Bob wasn't found, so nobody lifts the heavy cargo."); return; }
            if (!HasNewFloor(warehouse))
            {
                Debug.LogWarning("Storage: Bob's bay isn't there yet. Stop, and use the menu LLASO > Update Warehouse Floor once.");
                station.Tell("Bob needs his bay: stop, and use the menu LLASO > Update Warehouse Floor.", 15f);
                return;
            }
            Vector3 at;
            Quaternion turn;
            Place(warehouse, PostAt, PostTurn, out at, out turn);
            PlaySpot.Find(PostSpot, ref at, ref turn);
            Transform post = new GameObject("Bob's Post").transform;
            post.SetParent(transform, false);
            post.SetPositionAndRotation(at, turn);
            look.Post(post, true);
            BobCrane.StartUp(station, this, warehouse, bob, post, look, plain, font);
            if (BobCrane.Instance == null) return;

            Place(warehouse, RackAt, RackTurn, out at, out turn);
            PlaySpot.Find(RackSpot, ref at, ref turn);
            look.RackFrame(things, at, turn);
            LoadingStation.UseBay(at, turn);
            Place(warehouse, CartAt, CartTurn, out at, out turn);
            PlaySpot.Find(CartSpot, ref at, ref turn);
            GearPlace = at;
            GearTurn = turn;
            HasBay = true;
            Breakdowns.StartUp(station, warehouse, plain, font);
            look.PadBlocks(things, Breakdowns.Instance.PadMiddle, Breakdowns.Instance.PadTurn, Breakdowns.Instance.PadHeight, true);
            if (station.GetComponent<TooHeavy>() == null) station.gameObject.AddComponent<TooHeavy>();
            Debug.Log("Storage: version " + Version + " is running, with " + shelves.Count + " shelves and Bob's bay.");
        }

        // The old floor has racks where Bob's bay is now.
        static bool HasNewFloor(Transform warehouse) { return warehouse.Find("LoadingArea/RescuePad") != null && warehouse.Find("RedStore/RackRed_B1") == null; }

        static void Place(Transform warehouse, Vector3 local, float yaw, out Vector3 at, out Quaternion turn)
        {
            at = warehouse.TransformPoint(local);
            turn = warehouse.rotation * Quaternion.Euler(0f, yaw, 0f);
        }

        static List<Transform> Racks(Transform warehouse)
        {
            var all = new List<Transform>();
            foreach (Transform t in warehouse.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(RackName) && t.gameObject.activeInHierarchy) all.Add(t);
            all.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return all;
        }

        // The racks have empty objects where things can stand: Slot_L2_3 is the third place on the second shelf.
        static List<Transform> Slots(Transform rack)
        {
            var all = new List<Transform>();
            foreach (Transform t in rack.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Slot_L") && Level(t) > 0) all.Add(t);
            all.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return all;
        }

        static int Level(Transform slot) { return slot.name.Length > 6 ? Mathf.Clamp(slot.name[6] - '0', 0, 3) : 0; }

        static Transform Bob()
        {
            foreach (string name in new[] { "Bob", "PP_RoofRailRobot" })
            {
                GameObject g = GameObject.Find(name);
                if (g != null && g.GetComponentInChildren<MeshRenderer>() != null) return g.transform;
            }
            return null;
        }

        // LLASO > Transform to Play Mode: Bob's post with his sign, and the places for the rolling rack and the cart. All three can be dragged.
        public static void ShowInScene(PlayLook show, Transform warehouse, CartLook carts, TMP_FontAsset font)
        {
            if (Bob() == null || !HasNewFloor(warehouse)) return;
            StoreLook made = new StoreLook(show.Plain);
            show.After(made.Remove);
            RackLook racks = new RackLook(show.Plain, font);
            show.After(racks.Remove);
            Vector3 at;
            Quaternion turn;
            Place(warehouse, PostAt, PostTurn, out at, out turn);
            show.Spot(PostSpot, at, turn, place =>
            {
                made.Post(place, false);
                BobCrane.SignInScene(show, place, font);
            });
            Place(warehouse, RackAt, RackTurn, out at, out turn);
            show.Spot(RackSpot, at, turn, place =>
            {
                made.RackFrame(place, place.position, place.rotation);
                racks.Rack(place, RackKind.All[RackKind.Platform]).straps.SetActive(false);
            });
            Transform pad = warehouse.Find("LoadingArea/RescuePad");
            Pose2 way = Breakdowns.Way(warehouse, pad);
            made.PadBlocks(show.Group("Rescue Pad"), pad.position, way.Rotation, Breakdowns.HeightOf(pad), false);
            RescueRobot.ShowInScene(show, font);
            Place(warehouse, CartAt, CartTurn, out at, out turn);
            show.Spot(CartSpot, at, turn, place => carts.Goal(place, SupplyCart.ModelOf(SupplyCart.Gear), SupplyCart.Gear));
        }

        // Is there a bay for Bob in this scene?
        public static bool BayIn(Transform warehouse) { return Bob() != null && HasNewFloor(warehouse); }

        void OnDisable() { if (swallowed) GiveBackE(); if (ghost != null && ghost.root != null) ghost.Hide(); }

        void OnDestroy()
        {
            if (look != null) look.Remove();
            if (lines != null) lines.Remove();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- the lower shelves, by hand

        // How far away the shelf is that the player looks at, when E would do something there. Infinite when it wouldn't.
        public static float Distance(Ray view)
        {
            StorageStation s = Instance;
            float d;
            StoreShelf hit;
            SupplyItem on;
            if (s == null || !s.Aim(view, out hit, out on, out d)) return float.PositiveInfinity;
            return on != null || (s.inspector != null && s.inspector.heldItem != null) ? d : float.PositiveInfinity;
        }

        bool Aim(Ray view, out StoreShelf found, out SupplyItem on, out float distance)
        {
            found = null;
            on = null;
            distance = Reach;
            foreach (StoreShelf s in shelves)
            {
                float d;
                SupplyItem i;
                if (!s.Hit(view, out d, out i) || d > distance) continue;
                distance = d;
                found = s;
                on = i;
            }
            return found != null;
        }

        bool CanUse()
        {
            return !CartStation.IsPushing && View() != null && (focus == null || !focus.InUse) && RobotControlHub.Controlled == null && !AIHelper.IsChatOpen &&
                   (PackingStation.Instance == null || !PackingStation.Instance.HasE);
        }

        void Update()
        {
            LetGo();
            if (waiting != Do.Nothing) return;
            LookAround();
            if (action != Do.Nothing && UsePressed()) Act();
        }

        void LookAround()
        {
            action = Do.Nothing;
            shelf = null;
            item = null;
            prompt = "";
            if (ghost == null) return;
            ghost.Hide();
            if (!CanUse()) return;
            Camera cam = View();
            Ray view = new Ray(cam.transform.position, cam.transform.forward);
            float distance;
            SupplyItem on;
            if (!Aim(view, out shelf, out on, out distance) || CartStation.Distance(view) < distance) { shelf = null; return; }

            ItemInfo held = inspector != null ? inspector.heldItem : null;
            if (held != null)
            {
                item = held.GetComponent<SupplyItem>();
                if (item == null) return;                                       // a CTB: that one goes on a rolling rack
                if (TooHeavy.Is(item.Body)) { action = Do.Explain; prompt = TooHeavy.Words; return; }
                Boxed place;
                Fit fit = shelf.Check(item, out place);
                action = fit == Fit.Yes ? Do.Put : Do.Explain;
                prompt = fit == Fit.Yes ? "Put it on the shelf" : fit == Fit.NotSorted ? "Alpha hasn't checked this one yet." : fit == Fit.TooBig ? "This is too big for a shelf." : "This part of the shelf is full.";
                if (fit == Fit.Yes) ghost.Show(shelf.Root, shelf.Outline(place));
                return;
            }
            if (on == null) return;
            // Something loose in front of it: E picks that up.
            RaycastHit near;
            if (Physics.Raycast(view, out near, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && near.transform.GetComponentInParent<ItemInfo>() != null) return;
            item = on;
            if (TooHeavy.Is(on.Body)) { action = Do.Explain; prompt = TooHeavy.Words; return; }
            action = Do.Take;
            prompt = "Take " + on.itemName;
        }

        void Act()
        {
            switch (action)
            {
                case Do.Explain:                            // it stays in the player's hands
                    AIHelper.IsChatOpen = true;
                    swallowed = true;
                    break;
                case Do.Take:                               // from here the player's own hands pick it up, with this same E
                    shelf.Take(item);
                    shelf.OpenUp(true);
                    shelf.LetPass(item.Body, true);
                    leaving = item;
                    leavingFrom = shelf;
                    Physics.SyncTransforms();
                    waiting = Do.Take;
                    waitUntil = Time.frameCount;
                    break;
                case Do.Put:                                // the hands let go with this same E, then it is ours
                    waiting = Do.Put;
                    waitUntil = Time.frameCount + 2;
                    break;
            }
        }

        void GiveBackE()
        {
            swallowed = false;
            AIHelper.IsChatOpen = false;
        }

        void LateUpdate()
        {
            if (swallowed) GiveBackE();
            foreach (StoreShelf s in shelves) s.Settle(Time.deltaTime);
            if (waiting == Do.Nothing) return;
            if (item != null && shelf != null)
            {
                if (waiting == Do.Take)
                {
                    shelf.OpenUp(false);
                    if (!item.Held) { shelf.LetPass(item.Body, false); leaving = null; shelf.Put(item); }       // the hands couldn't reach it
                }
                else
                {
                    if (item.Held && Time.frameCount < waitUntil) return;
                    if (!item.Held && shelf.Put(item)) AIHelper.Report("Put " + AIHelper.Describe(item.GetComponent<ItemInfo>()) + " in the red storage");
                }
            }
            waiting = action = Do.Nothing;
        }

        // The rack is solid again for a supply once it is out.
        void LetGo()
        {
            if (leavingFrom == null) return;
            if (leaving != null && !leavingFrom.Away(leaving)) return;
            if (leaving != null) leavingFrom.LetPass(leaving.Body, false);
            leavingFrom = null;
            leaving = null;
        }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        public void Write(Mission m, System.Func<SupplyItem, int> number)
        {
            foreach (StoreShelf s in shelves)
            {
                ShelfState state = s.Write(number);
                if (state.things.Count > 0) m.shelves.Add(state);
            }
        }

        // CartStation clears the carts.
        public void Clear()
        {
            foreach (StoreShelf s in shelves) s.Clear();
            waiting = action = Do.Nothing;
            leaving = null;
            leavingFrom = null;
            shelf = null;
            item = null;
            if (ghost != null) ghost.Hide();
        }

        public void Read(Mission m, List<SupplyItem> items)
        {
            if (m.shelves == null) return;
            foreach (ShelfState state in m.shelves)
            {
                StoreShelf s = shelves.Find(x => x.Id == state.shelf);
                if (s == null) s = shelves.Find(x => x.Count == 0 && x.Id.Contains(" L1")) ?? shelves.Find(x => x.Count == 0);       // that rack is gone
                if (s != null) s.Read(state, items);
            }
        }

        // In the first version carts could stand on top of the racks. Such a cart comes back on the floor.
        public void ReadCart(SupplyCart c)
        {
            Vector3 at = c.transform.position;
            Physics.SyncTransforms();
            if (BobCrane.Instance != null) BobCrane.Instance.FreeFloor(at, new Vector3(1.4f, 1f, 1.4f), out at);
            at.y = floor;
            c.transform.position = at;
        }

        // ---------------------------------------------------------------- keys, view and the line at the bottom of the view

        static bool UsePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
        }

        static Camera View() { return Camera.main; }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (focus != null && focus.InUse) || action == Do.Nothing || prompt == "" || RobotControlHub.Controlled != null) return;
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f));
            CartStation.Line(prompt, action == Do.Explain ? null : "E", Screen.height * 0.72f, size, size * 2.1f);
        }
    }
}
