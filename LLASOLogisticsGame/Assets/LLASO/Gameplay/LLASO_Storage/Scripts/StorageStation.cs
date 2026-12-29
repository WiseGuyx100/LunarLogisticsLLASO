using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Saving;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Storage
{
    // One place for a cart on top of a red rack. Only Bob gets there.
    public class CartPlace
    {
        public string id;               // "RackRed_B1 L3_2"
        public Vector3 at;
        public Quaternion turn;         // the way the cart stands there, with its handle to the aisle
        public SupplyCart cart;
    }

    // The red racks. The two lower shelves are for single supplies, by hand:
    //   E with a checked supply, at a shelf     put it there
    //   E on a supply on a shelf                take it
    // The tops of the racks by the hall are for whole carts, and Bob the crane puts them there (BobCrane).
    // CartStation adds this when the game starts, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(-192)]       // between CartStation and LoadingStation, and before FirstPersonPickup
    public class StorageStation : MonoBehaviour
    {
        public const int Version = 1;
        public static StorageStation Instance { get; private set; }

        const float Reach = 2.6f;
        const string RackName = "RackRed_", PostSpot = "Bob's Control Post";
        static readonly Vector3 PostAt = new Vector3(6.85f, 0f, -7.9f);        // seen from the warehouse: at the end of the racks
        const float PostTurn = 270f;                                            // its front looks into the hall

        enum Do { Nothing, Explain, Put, Take }

        readonly List<StoreShelf> shelves = new List<StoreShelf>();
        readonly List<CartPlace> places = new List<CartPlace>();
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
        public IReadOnlyList<CartPlace> Places { get { return places; } }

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
                    else if (BobCrane.CanReach(warehouse, slot.position)) places.Add(PlaceOf(rack, slot));
                }

            Transform bob = Bob();
            if (bob == null) { Debug.LogWarning("Storage: Bob wasn't found, so only the lower shelves can be used."); places.Clear(); return; }
            foreach (CartPlace p in places) look.Place(things, p.at, p.turn);
            Vector3 at;
            Quaternion turn;
            Post(warehouse, out at, out turn);
            PlaySpot.Find(PostSpot, ref at, ref turn);
            Transform post = new GameObject("Bob's Post").transform;
            post.SetParent(transform, false);
            post.SetPositionAndRotation(at, turn);
            look.Post(post, true);
            BobCrane.StartUp(station, this, warehouse, bob, post, look, plain, font);
            Debug.Log("Storage: version " + Version + " is running, with " + shelves.Count + " shelves and " + places.Count + " places for carts.");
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

        // A bit to the aisle: over the back of these racks hangs the STORE sign.
        static CartPlace PlaceOf(Transform rack, Transform slot)
        {
            Vector3 p = rack.InverseTransformPoint(slot.position);
            return new CartPlace { id = rack.name + " " + slot.name.Substring(5), at = rack.TransformPoint(new Vector3(p.x, p.y + 0.011f, 0.08f)), turn = rack.rotation };
        }

        static Transform Bob()
        {
            foreach (string name in new[] { "Bob", "PP_RoofRailRobot" })
            {
                GameObject g = GameObject.Find(name);
                if (g != null && g.GetComponentInChildren<MeshRenderer>() != null) return g.transform;
            }
            return null;
        }

        static void Post(Transform warehouse, out Vector3 at, out Quaternion turn)
        {
            at = warehouse.TransformPoint(PostAt);
            turn = warehouse.rotation * Quaternion.Euler(0f, PostTurn, 0f);
        }

        // LLASO > Transform to Play Mode: Bob's post with his sign, and the places for the carts.
        public static void ShowInScene(PlayLook show, Transform warehouse, TMP_FontAsset font)
        {
            if (Racks(warehouse).Count == 0 || Bob() == null) return;
            StoreLook made = new StoreLook(show.Plain);
            show.After(made.Remove);
            Transform things = show.Group("Red Shelves");
            foreach (Transform rack in Racks(warehouse))
                foreach (Transform slot in Slots(rack))
                {
                    if (Level(slot) < 3 || !BobCrane.CanReach(warehouse, slot.position)) continue;
                    CartPlace p = PlaceOf(rack, slot);
                    made.Place(things, p.at, p.turn);
                }
            Vector3 at;
            Quaternion turn;
            Post(warehouse, out at, out turn);
            show.Spot(PostSpot, at, turn, place =>
            {
                made.Post(place, false);
                BobCrane.SignInScene(show, place, font);
            });
        }

        void OnDisable() { if (swallowed) GiveBackE(); if (ghost != null && ghost.root != null) ghost.Hide(); }

        void OnDestroy()
        {
            if (look != null) look.Remove();
            if (lines != null) lines.Remove();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- for Bob

        public CartPlace PlaceOf(SupplyCart c) { return places.Find(p => p.cart == c); }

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
            foreach (CartPlace p in places) p.cart = null;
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
                if (s != null) s.Read(state, items);
            }
        }

        // A cart on top of a rack. One that hangs from Bob is saved where he got it.
        public void WriteCart(SupplyCart c, CartState state)
        {
            CartPlace p = PlaceOf(c);
            if (p != null) { state.stored = p.id; return; }
            if (BobCrane.Instance != null) BobCrane.Instance.WriteCart(c, state);
        }

        public bool ReadCart(SupplyCart c, string id)
        {
            CartPlace p = places.Find(x => x.id == id && x.cart == null);
            if (p == null) p = places.Find(x => x.cart == null);
            if (p == null) { Vector3 at = c.transform.position; at.y = floor; c.transform.position = at; return false; }
            p.cart = c;
            c.transform.SetPositionAndRotation(p.at, p.turn);
            return true;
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
