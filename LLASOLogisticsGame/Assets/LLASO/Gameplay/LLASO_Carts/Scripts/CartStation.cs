using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using LLASO.Storage;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Carts
{
    // Behind Alpha everything drops into a cart of its own color, and the player pushes the cart to the packing benches.
    //   E on the green handle          hold on to it. The cart rolls in front of the player. E again lets go
    //   E on a supply in the cart      take it out
    //   E with a supply, at the cart   put it (back) in
    // AlphaStation adds this when the game starts, so there is nothing to set up in the scene.
    [DefaultExecutionOrder(-195)]       // between PackingStation and LoadingStation, and before FirstPersonPickup
    public class CartStation : MonoBehaviour
    {
        public const int Version = 9;

        public static CartStation Instance { get; private set; }

        // The carts' places, in metres from the middle of the sorter: along the belt, and which side of it.
        const float Inner = 1.40f, Outer = 2.50f, BeltHalf = 0.50f, Gap = 0.10f, BeltPiece = 1.31f, FirstPiece = 0.53f;
        const float BeltEnd = FirstPiece + 2f * BeltPiece - 0.05f;
        // group in the shop, cold side of the sorter or not, place along the belt, side of the belt
        static readonly object[][] Plan =
        {
            new object[] { "Food", false, Inner, 1 },      new object[] { "Clothing and Personal", false, Inner, -1 },
            new object[] { "Hygiene and Waste", false, Outer, 1 }, new object[] { "Medical and Safety", false, Outer, -1 },
            new object[] { "Spacewalk", true, Inner, 1 },  new object[] { "Maintenance", true, Inner, -1 },
            new object[] { "Science", true, Outer, 1 },    new object[] { "Water and Gas", true, Outer, -1 },
        };

        const float Reach = 2.4f;                   // for the hands
        const float Arms = 0.42f;                   // from the player's middle to the handle
        const float LetGoAt = 1.1f;                 // the cart is stuck, and the player walked on
        const float FoldAway = 3f;                  // an empty cart disappears when the player is this far away

        class Bay
        {
            public CargoKind kind;
            public DeliveryManager.Exit exit;
            public Transform place;                 // where the cart stands. +Z points away from the belt
            public SupplyCart cart;                 // null while a new one is on its way
            public readonly List<SupplyItem> coming = new List<SupplyItem>();      // let through by Alpha, not in the cart yet
            public float askAgain;
            public bool room = true, told;
            public SupplyItem asked;
        }

        enum Do { Nothing, Explain, Push, Take, Put, Robot }

        readonly List<Bay> bays = new List<Bay>();
        readonly List<SupplyCart> carts = new List<SupplyCart>();
        readonly List<SupplyCart> folding = new List<SupplyCart>();
        DeliveryManager deliveries;
        ComputerFocus focus;
        ItemInspector inspector;
        CharacterController player;
        CartLook look;
        bool ready;

        Do action;
        SupplyCart cart;
        SupplyItem item;
        string prompt = "";
        Do waiting;                     // for the player's hands, which move later in the same frame
        int waitUntil;
        bool swallowed;
        SupplyItem leaving;             // just taken, still in the cart
        SupplyCart leavingFrom;

        SupplyCart pushing;
        Vector3 off;                    // how far the cart is from where the player holds it
        string message;
        float messageUntil;

        public IReadOnlyList<SupplyCart> Carts { get { return carts; } }
        public SupplyCart Pushed { get { return pushing; } }
        public static bool IsPushing { get { return (Instance != null && Instance.pushing != null) || LoadingStation.Pushed != null; } }        // a cart, or a rolling rack

        // ---------------------------------------------------------------- setting up

        public static CartStation StartUp(GameObject on, DeliveryManager deliveries, TMP_FontAsset font)
        {
            CartStation station = on.GetComponent<CartStation>();
            if (station == null) station = on.AddComponent<CartStation>();
            return station.SetUp(deliveries, font) ? station : null;
        }

        bool SetUp(DeliveryManager from, TMP_FontAsset font)
        {
            if (ready) return true;
            GameObject warehouse = GameObject.Find(from.warehouseName);
            if (warehouse == null) return false;
            deliveries = from;
            focus = from.GetComponent<ComputerFocus>();
            inspector = FindFirstObjectByType<ItemInspector>();
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            look = new CartLook(cube.GetComponent<MeshRenderer>().sharedMaterial, font);
            cube.SetActive(false);
            Destroy(cube);

            Sorter sorter = new Sorter(from.BehindSorter(false, 0f), from.BehindSorter(true, 1f), warehouse.transform.position.y);
            foreach (GameObject old in Belts(look, sorter, warehouse.transform, transform)) old.SetActive(false);
            foreach (object[] p in Plan)
            {
                CargoKind kind = CargoKind.Of((string)p[0]);
                Vector3 at;
                Quaternion turn;
                sorter.Usual(p, out at, out turn);
                Bay bay = new Bay { kind = kind, exit = new DeliveryManager.Exit { cold = (bool)p[1], at = (float)p[2] } };
                if (PlaySpot.Find(SpotOf(kind), ref at, ref turn)) bay.exit = sorter.ExitFor(at);       // dragged in the Scene view
                bay.place = new GameObject(SupplyCart.NameOf(kind) + " Cart Place").transform;
                bay.place.SetParent(transform, false);
                bay.place.SetPositionAndRotation(at, turn);
                sorter.Draw(look, bay.place, kind);
                bays.Add(bay);
                Refill(bay);
            }
            from.SortInto(BeltEnd, s => BayOf(s).exit, Drop);
            Instance = this;
            ready = true;
            StorageStation.StartUp(this, warehouse.transform, font);         // first: the robots have to know where its control post stands
            CartRobot.StartUp(this, font);
            PackRobot.StartUp(this, font);
            ParkedRobot.StartUp(this, font);
            Debug.Log("Carts: version " + Version + " is running, with " + bays.Count + " sorting carts.");
            return true;
        }

        // The sorter at the end of Alpha's belt, and where the carts stand around it.
        class Sorter
        {
            readonly Vector3 middle, right, across;             // right = to the blue side
            readonly float floor;

            public Sorter(Vector3 middle, Vector3 onTheBlueSide, float floor)
            {
                this.middle = middle;
                this.floor = floor;
                right = (onTheBlueSide - middle).normalized;
                across = Vector3.Cross(right, Vector3.up).normalized;
            }

            public Vector3 Middle { get { return middle; } }
            public Vector3 Along(bool cold) { return cold ? right : -right; }

            // Where a cart stands when nobody moved its place.
            public void Usual(object[] plan, out Vector3 at, out Quaternion turn)
            {
                Vector3 outward = across * (int)plan[3];
                float away = BeltHalf + Gap + SupplyCart.ModelOf(CargoKind.Of((string)plan[0])).Outside.z * 0.5f;
                at = middle + Along((bool)plan[1]) * (float)plan[2] + outward * away;
                at.y = floor;
                turn = Quaternion.LookRotation(outward);
            }

            // The supplies leave the belt where it is closest to the cart.
            public DeliveryManager.Exit ExitFor(Vector3 at)
            {
                float s = Vector3.Dot(at - middle, right);
                return new DeliveryManager.Exit { cold = s > 0f, at = Mathf.Clamp(Mathf.Abs(s), 1f, Outer) };
            }

            // The frame on the floor, with a slide when the cart stands straight and close enough to the belt.
            public void Draw(CartLook look, Transform place, CargoKind kind)
            {
                SupplyCart.Model made = SupplyCart.ModelOf(kind);
                Vector3 to = place.position - middle;
                float side = Vector3.Dot(to, across), s = Mathf.Abs(Vector3.Dot(to, right)), away = Mathf.Abs(side), gap = away - BeltHalf - made.Outside.z * 0.5f;
                bool slide = Vector3.Dot(place.forward, across * Mathf.Sign(side)) > 0.99f && gap > 0.05f && gap < 0.6f && s > 0.9f && s < Outer + 0.1f;
                look.Bay(place, made, kind, BeltHalf - away, middle.y - floor, slide);
            }
        }

        public static string SpotOf(CargoKind kind) { return SupplyCart.NameOf(kind) + " Cart Place"; }

        // LLASO > Transform to Play Mode. An empty cart at each place, as when the game starts.
        public static void ShowInScene(PlayLook show, DeliveryManager from, LineLayout line, TMP_FontAsset font)
        {
            Transform warehouse = GameObject.Find(from.warehouseName).transform;
            CartLook look = new CartLook(show.Plain, font);
            show.After(look.Remove);
            Sorter sorter = new Sorter(line.red.Point(0f), line.cold.Point(1f), warehouse.position.y);
            foreach (GameObject old in Belts(look, sorter, warehouse, show.Group("Sorting Belts"))) show.Hide(old);
            foreach (object[] p in Plan)
            {
                CargoKind kind = CargoKind.Of((string)p[0]);
                Vector3 at;
                Quaternion turn;
                sorter.Usual(p, out at, out turn);
                show.Spot(SpotOf(kind), at, turn, place =>
                {
                    sorter.Draw(look, place, kind);
                    look.Cart(place, SupplyCart.ModelOf(kind), kind);
                });
            }
            StorageStation.ShowInScene(show, warehouse, look, font);
            CartRobot.ShowInScene(show, look, font);
            PackRobot.ShowInScene(show, font);
            RackRobot.ShowInScene(show, font);
            SupportRobot.ShowInScene(show, font);
        }

        // Two more pieces of belt and an end stop on both sides. Returns the short pickups that were there instead.
        static List<GameObject> Belts(CartLook look, Sorter sorter, Transform warehouse, Transform parent)
        {
            var old = new List<GameObject>();
            foreach (bool cold in new[] { false, true })
            {
                Vector3 along = sorter.Along(cold);
                Lengthen(warehouse, cold, along, sorter.Middle, parent, old);
                look.EndStop(parent, sorter.Middle + along * (BeltEnd + 0.03f), Quaternion.LookRotation(along));
            }
            return old;
        }

        // The short pickup makes room for two more pieces of the warehouse's own belt.
        static void Lengthen(Transform warehouse, bool cold, Vector3 along, Vector3 middle, Transform parent, List<GameObject> old)
        {
            Transform pickup = warehouse.Find(cold ? "ColdLine/Pickup_Cold" : "RedLine/Pickup_Red");
            if (pickup != null) old.Add(pickup.gameObject);
            foreach (string part in new[] { "MainBelt/FromAlpha", "MainBelt/FromAlpha_Belt" })
            {
                Transform piece = warehouse.Find(part);
                if (piece == null) { Debug.LogWarning("Carts: " + part + " wasn't found, so a piece of belt is missing."); continue; }
                for (int i = 0; i < 2; i++)
                {
                    GameObject g = Instantiate(piece.gameObject, parent);
                    g.name = piece.name + (cold ? " (blue side " : " (red side ") + (i + 1) + ")";
                    Vector3 at = middle + along * (FirstPiece + BeltPiece * (i + 0.5f));
                    at.y = piece.position.y;
                    g.transform.SetPositionAndRotation(at, Quaternion.LookRotation(along));
                    foreach (ConveyorBelt b in g.GetComponentsInChildren<ConveyorBelt>(true)) { b.center = at; b.direction = along; }
                }
            }
        }

        void OnDisable()
        {
            LetGo();
            if (swallowed) GiveBackE();
        }

        void OnDestroy()
        {
            if (look != null) look.Remove();
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- from the belt into the carts

        Bay BayOf(Supply s)
        {
            CargoKind kind = SupplyCart.KindOf(s);
            return bays.Find(b => b.kind == kind);
        }

        // Alpha asks this before it lets a supply through. What is still on the way to the cart needs room too.
        public bool HasRoom(SupplyItem supply)
        {
            Bay b = BayOf(supply.Supply);
            if (b.asked == supply && Time.time < b.askAgain) return b.room;
            b.asked = supply;
            b.askAgain = Time.time + 0.25f;
            CartFit fit = b.cart != null && !Held(b.cart) ? b.cart.Room(supply) : SupplyCart.CheckEmpty(supply, b.coming);
            b.room = fit == CartFit.Yes;
            if (!b.room) TellFull(b);
            return b.room;
        }

        public void Expect(SupplyItem supply)
        {
            Bay b = BayOf(supply.Supply);
            b.asked = null;
            b.coming.Add(supply);
            KeepPlaces(b);
        }

        // Everything that is on its way has a place in the cart.
        void KeepPlaces(Bay b)
        {
            if (b.cart == null || Held(b.cart)) return;
            foreach (SupplyItem i in b.coming) if (i != null) b.cart.Keep(i);
        }

        // Somebody took one off the belt on its way here.
        void DropLost(Bay b)
        {
            for (int i = b.coming.Count - 1; i >= 0; i--)
            {
                SupplyItem lost = b.coming[i];
                if (lost != null && !lost.Held) continue;
                b.coming.RemoveAt(i);
                if (b.cart != null) b.cart.Forget(lost);
            }
        }

        public string FullCart(SupplyItem supply) { return "The " + SupplyCart.NameOf(BayOf(supply.Supply).kind) + " cart is full."; }

        void TellFull(Bay b)
        {
            if (b.told) return;
            b.told = true;
            bool echo = RackRobot.Instance != null && RackRobot.Instance.Helps;
            if (echo && !CartRobot.Instance.Works) Tell("The " + SupplyCart.NameOf(b.kind) + " cart is full. " + RackRobot.Name + "'s on it.", 3f);
            else if (CartRobot.Instance != null && CartRobot.Instance.Works) Tell("The " + SupplyCart.NameOf(b.kind) + " cart is full. " + CartRobot.Name + "'s on it.", 3f);
            else Tell("The " + SupplyCart.NameOf(b.kind) + " cart is full. Push it to " + (b.kind == SupplyCart.Gear ? (StorageStation.Instance != null && StorageStation.Instance.HasBay ? "Bob's bay." : "the container.") : "packing."), 5f);
        }

        // A supply stands at its cart. True when it dropped in.
        bool Drop(SupplyItem supply)
        {
            Bay b = BayOf(supply.Supply);
            if (b.cart == null || Held(b.cart) || !b.cart.Ready) return false;
            if (!b.cart.Put(supply, true)) { TellFull(b); return false; }
            b.coming.Remove(supply);
            LastDrop = Time.time;
            return true;
        }

        // A new empty cart rolls up as soon as the old one is out of the way.
        void Refill(Bay b)
        {
            Camera cam = View();
            Vector3 at = b.place.position;
            SupplyCart.Model made = SupplyCart.ModelOf(b.kind);
            if (cam != null && Flat(cam.transform.position - at) < made.Outside.magnitude * 0.5f + 0.4f) return;
            Vector3 half = new Vector3(made.Outside.x * 0.5f, 0.35f, made.Outside.z * 0.5f);
            foreach (Collider c in Physics.OverlapBox(at + Vector3.up * 0.5f, half, b.place.rotation))
                if (!c.isTrigger && (c.GetComponentInParent<SupplyCart>() != null || c.GetComponentInParent<ItemInfo>() != null || c.GetComponentInParent<CharacterController>() != null)) return;
            b.cart = SupplyCart.Create(b.kind, look, transform);
            b.cart.transform.SetPositionAndRotation(at, b.place.rotation);
            b.told = false;
            b.asked = null;
            carts.Add(b.cart);
            KeepPlaces(b);
        }

        static float Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z).magnitude; }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            LookForScreens();
            if (!ready) return;
            foreach (Bay b in bays)
            {
                DropLost(b);
                if (b.cart == null) Refill(b);
            }
            Fold();
            LeaveCart();
            if (waiting != Do.Nothing) return;
            if (pushing != null)
            {
                action = Do.Nothing;
                if (!CanUse()) { LetGo(); return; }
                if (UsePressed() && !AtDoor()) { SwallowE(); LetGo(); }
                return;
            }
            LookAround();
            if (action != Do.Nothing && UsePressed()) Act();
        }

        bool CanUse()
        {
            return View() != null && (focus == null || !focus.InUse) && RobotControlHub.Controlled == null && !AIHelper.IsChatOpen && LoadingStation.Pushed == null;
        }

        // Does the prompt on the screen belong to that robot now? For the mouse button.
        public bool LooksAt(ITalkingRobot r) { return action == Do.Robot && cart == null && robot == r && CanUse(); }

        // How far away the cart is that the player looks at, so the other stations know whose E it is. Infinite when it is none.
        public static float Distance(Ray view)
        {
            float distance;
            SupplyItem hit;
            if (Instance != null && Instance.Aim(view, out distance, out hit) != null) return distance;
            RobotTalk.Nearest(view, Reach, out distance);
            return distance;
        }

        SupplyCart Aim(Ray view, out float distance, out SupplyItem hit)
        {
            SupplyCart found = null;
            distance = Reach;
            hit = null;
            foreach (SupplyCart c in carts)
            {
                float d;
                SupplyItem i;
                if (!c.Ready || onEcho.Contains(c) || !c.Hit(view, out d, out i) || d > distance) continue;
                distance = d;
                found = c;
                hit = i;
            }
            return found;
        }

        void LookAround()
        {
            action = Do.Nothing;
            cart = null;
            item = null;
            prompt = "";
            if (!CanUse() || (PackingStation.Instance != null && PackingStation.Instance.HasE)) return;
            Camera cam = View();
            Ray view = new Ray(cam.transform.position, cam.transform.forward);
            float distance;
            SupplyItem hit;
            cart = Aim(view, out distance, out hit);
            if (cart != null && cart == robotHas) { action = Do.Robot; prompt = "Take over from " + CartRobot.Name; return; }
            robot = cart == null && (inspector == null || inspector.heldItem == null) ? RobotTalk.Nearest(view, Reach, out distance) : null;
            if (robot != null)
            {
                prompt = robot.Prompt;
                action = robot.Answers ? Do.Robot : prompt != "" ? Do.Explain : Do.Nothing;
                return;
            }
            if (cart == null || (LoadingStation.Instance != null && LoadingStation.Instance.Distance(view) <= distance) || StorageStation.Distance(view) <= distance) { cart = null; return; }

            ItemInfo held = inspector != null ? inspector.heldItem : null;
            if (held != null)
            {
                item = held.GetComponent<SupplyItem>();
                if (item == null) { cart = null; return; }
                if (TooHeavy.Is(item.Body)) { action = Do.Explain; prompt = TooHeavy.Words; return; }
                CartFit fit = cart.Check(item);
                action = fit == CartFit.Yes ? Do.Put : Do.Explain;
                prompt = fit == CartFit.Yes ? "Put it in the " + cart.Name : Why(fit, item);
                return;
            }
            // Something loose in front of it: E picks that up.
            RaycastHit near;
            if (Physics.Raycast(view, out near, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                near.transform.GetComponentInParent<ItemInfo>() != null) { cart = null; return; }

            if (hit != null)
            {
                item = hit;
                if (TooHeavy.Is(hit.Body) && !cart.AtHandle(cam.transform.position)) { action = Do.Explain; prompt = TooHeavy.Words; return; }
                if (TooHeavy.Is(hit.Body)) { action = Do.Push; prompt = "Push the " + cart.Name; return; }
                action = Do.Take;
                prompt = "Take out " + hit.itemName;
                return;
            }
            bool handle = cart.AtHandle(cam.transform.position);
            action = handle ? Do.Push : Do.Explain;
            prompt = handle ? "Push the " + cart.Name : "Push it by the green handle.";
        }

        string Why(CartFit fit, SupplyItem supply)
        {
            switch (fit)
            {
                case CartFit.NotSorted: return "Alpha hasn't checked this one yet.";
                case CartFit.OtherCart: return "This one goes in the " + SupplyCart.NameOf(SupplyCart.KindOf(supply.Supply)) + " cart.";
                case CartFit.TooHeavy: return "Too heavy. This cart holds " + cart.Made.limit.ToString("0") + " kg.";
                case CartFit.Full: return "This cart is full.";
            }
            return "";
        }

        // ---------------------------------------------------------------- E

        void Act()
        {
            switch (action)
            {
                case Do.Explain:
                    SwallowE();                             // it stays in the player's hands
                    break;
                case Do.Robot:
                    SwallowE();
                    if (cart != null) CartRobot.Instance.Use(true);
                    else if (robot != null) robot.Use(false);
                    break;
                case Do.Push:
                    SwallowE();
                    Grab(cart);
                    break;
                case Do.Take:                               // from here the player's own hands pick it up, with this same E
                    cart.Take(item);
                    cart.OpenUp(true);
                    cart.LetPass(item.Body, true);
                    leaving = item;
                    leavingFrom = cart;
                    Physics.SyncTransforms();
                    Wait(Do.Take, 0);
                    break;
                case Do.Put:                                // the hands let go with this same E, then it is ours
                    Wait(Do.Put, 2);
                    break;
            }
        }

        void Wait(Do what, int frames)
        {
            waiting = what;
            waitUntil = Time.frameCount + frames;
        }

        // FirstPersonPickup doesn't listen while the chat is open. One frame of that, and this E was only ours.
        void SwallowE()
        {
            AIHelper.IsChatOpen = true;
            swallowed = true;
        }

        void GiveBackE()
        {
            swallowed = false;
            AIHelper.IsChatOpen = false;
        }

        void LateUpdate()
        {
            if (swallowed) GiveBackE();
            if (pushing != null) Roll();
            if (waiting == Do.Nothing) return;
            if (item != null && cart != null)
            {
                if (waiting == Do.Take)
                {
                    cart.OpenUp(false);
                    if (!item.Held)                         // the hands couldn't reach it
                    {
                        cart.LetPass(item.Body, false);
                        leaving = null;
                        cart.Put(item, false);
                    }
                }
                else
                {
                    if (item.Held && Time.frameCount < waitUntil) return;
                    if (!item.Held) cart.Put(item, false);
                }
            }
            waiting = Do.Nothing;
            action = Do.Nothing;
        }

        // The cart is solid again for a supply once it is out.
        void LeaveCart()
        {
            if (leavingFrom != null && leaving != null)
            {
                if (leaving.transform.parent != leavingFrom.transform)
                {
                    float up = leaving.Body.worldCenterOfMass.y - leavingFrom.transform.position.y;
                    if (up < leavingFrom.Made.rim + leaving.size.magnitude * 0.5f && leavingFrom.Away(leaving.Body.worldCenterOfMass) < leaving.size.magnitude * 0.5f + 0.05f) return;
                }
                leavingFrom.LetPass(leaving.Body, false);
            }
            leavingFrom = null;
            leaving = null;
        }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        public bool Ready { get { return ready; } }

        public void Write(Mission m, System.Func<SupplyItem, int> number)
        {
            foreach (SupplyCart c in carts)
            {
                CartState state = c.Write(number);
                state.inPlace = InPlace(c);
                if (onEcho.Contains(c)) state.at.y = Floor(c);                  // Echo takes it back on its back (RobotStates)
                if (state.inPlace || c.Count > 0) m.carts.Add(state);
            }
        }

        // Takes all carts away. New ones roll up by themselves, unless Read puts others there in the same frame.
        public void Clear()
        {
            pushing = robotHas = null;
            onEcho.Clear();
            leaving = null;
            leavingFrom = null;
            waiting = action = Do.Nothing;
            cart = null;
            item = null;
            message = null;
            carts.AddRange(folding);
            folding.Clear();
            if (StorageStation.Instance != null) StorageStation.Instance.Clear();
            foreach (SupplyCart c in carts)
            {
                c.gameObject.SetActive(false);
                Destroy(c.gameObject);
            }
            carts.Clear();
            foreach (Bay b in bays)
            {
                b.cart = null;
                b.coming.Clear();
                b.asked = null;
                b.told = false;
            }
        }

        // After Clear. "sorted" are the supplies that are on their way here on the belt.
        public void Read(Mission m, List<SupplyItem> items, List<SupplyItem> sorted)
        {
            foreach (CartState state in m.carts)
            {
                Bay b = bays.Find(x => x.kind.group == state.cargo);
                if (b == null) continue;
                bool inPlace = state.inPlace && b.cart == null;
                SupplyCart c = SupplyCart.Create(b.kind, look, transform);
                c.transform.SetPositionAndRotation(inPlace ? b.place.position : state.at, inPlace ? b.place.rotation : state.turn);
                c.Read(state, items);
                if (!string.IsNullOrEmpty(state.stored) && !inPlace && StorageStation.Instance != null) StorageStation.Instance.ReadCart(c);
                carts.Add(c);
                if (inPlace) b.cart = c;
                else c.ForgetAll();
            }
            foreach (SupplyItem s in sorted) BayOf(s.Supply).coming.Add(s);
            foreach (Bay b in bays) KeepPlaces(b);
            if (StorageStation.Instance != null) StorageStation.Instance.Read(m, items);
        }

        // ---------------------------------------------------------------- pushing

        void Grab(SupplyCart c)
        {
            if (player == null)
            {
                FirstPersonPickup hands = FindFirstObjectByType<FirstPersonPickup>();
                if (hands != null) player = hands.GetComponentInParent<CharacterController>();
            }
            pushing = c;
            c.ForgetAll();                      // what is still on the belt goes in the next one
            message = null;
            off = c.transform.position - Goal(c, c.transform.rotation);
            off.y = 0f;
            if (PlayerTook != null) PlayerTook(c);
        }

        void LetGo()
        {
            if (pushing == null) return;
            SupplyCart c = pushing;
            pushing = null;
            Bay b = bays.Find(x => x.cart == c);
            if (b == null) AIHelper.Report("Pushed the " + c.Name + " (" + CtbBag.Items(c.Count) + ")");
            else BackInPlace(b);
            if (PlayerLeft != null) PlayerLeft(c);
        }

        // It hardly moved.
        void BackInPlace(Bay b)
        {
            b.cart.transform.SetPositionAndRotation(b.place.position, b.place.rotation);
            KeepPlaces(b);
        }

        // ---------------------------------------------------------------- for the robots

        // The frame on the floor by the cargo container, with the name of the cart that goes there.
        public Transform MarkGoal(CargoKind kind, Vector3 at, Quaternion turn)
        {
            Transform place = new GameObject(SupplyCart.NameOf(kind) + " Goal").transform;
            place.SetParent(transform, false);
            place.SetPositionAndRotation(at, turn);
            look.Goal(place, SupplyCart.ModelOf(kind), kind);
            return place;
        }

        SupplyCart robotHas;
        ITalkingRobot robot;                                        // the one the player looks at

        public event System.Action<SupplyCart> PlayerTook, PlayerLeft;
        public float LastDrop { get; private set; }                 // when something last fell into a cart
        public SupplyCart RobotHas { get { return robotHas; } }

        readonly List<SupplyCart> onEcho = new List<SupplyCart>();  // on its back, or on their way up or down

        bool Held(SupplyCart c) { return c == pushing || RobotHolds(c); }
        public bool RobotHolds(SupplyCart c) { return c != null && (c == robotHas || onEcho.Contains(c)); }

        // Up it goes. A new one comes to its place at the belt.
        public bool EchoTakes(SupplyCart c)
        {
            if (c == null || Held(c) || !c.Ready) return false;
            onEcho.Add(c);
            c.ForgetAll();
            c.OpenUp(true);                                         // nobody bumps into it up there
            Bay b = bays.Find(q => q.cart == c);
            if (b != null) b.cart = null;
            return true;
        }

        // It stands on the floor again.
        public void EchoPuts(SupplyCart c)
        {
            if (!onEcho.Remove(c) || c == null) return;
            Vector3 p = c.transform.position;
            p.y = Floor(c);
            c.transform.position = p;
            c.OpenUp(false);
        }

        float Floor(SupplyCart c) { return CartRobot.Floor(c.transform.position, bays[0].place.position.y); }

        public bool InPlace(SupplyCart c) { return bays.Exists(b => b.cart == c); }

        // Alpha has something for this cart that doesn't fit any more.
        public bool IsFull(SupplyCart c) { return bays.Exists(b => b.cart == c && b.told); }

        // Is anything on its way to this cart?
        public bool Expects(SupplyCart c) { return bays.Exists(b => b.cart == c && b.coming.Count > 0); }

        // From here on the robot moves the cart. False when somebody has it already.
        public bool RobotTakes(SupplyCart c)
        {
            if (c == null || Held(c) || robotHas != null || !c.Ready) return false;
            robotHas = c;
            c.ForgetAll();
            return true;
        }

        public void RobotMoves(Vector3 to, Quaternion turn)
        {
            Transform t = robotHas.transform;
            to.y = t.position.y;
            t.SetPositionAndRotation(to, turn);
            Ground(robotHas);
            OnItsWay(robotHas);
        }

        public void RobotLeaves()
        {
            Bay b = bays.Find(x => x.cart == robotHas);
            robotHas = null;
            if (b != null) BackInPlace(b);
        }

        // Out of its place, so a new one can come.
        void OnItsWay(SupplyCart c)
        {
            Bay b = bays.Find(q => q.cart == c);
            if (b != null && Flat(c.transform.position - b.place.position) > 0.5f) b.cart = null;
        }

        Vector3 Feet()
        {
            if (player != null) return player.transform.position;
            return View().transform.position;
        }

        // Where the cart belongs while the player holds it: the handle at arm's length.
        Vector3 Goal(SupplyCart c, Quaternion turn)
        {
            Vector3 p = Feet() - turn * Vector3.forward * (c.Made.Outside.z * 0.5f + SupplyCart.HandleOut + Arms);
            p.y = c.transform.position.y;
            return p;
        }

        void Roll()
        {
            SupplyCart c = pushing;
            Transform t = c.transform;
            Vector3 ahead = View().transform.forward;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 0.0001f) return;
            float dt = Time.deltaTime;
            Quaternion now = t.rotation, turn = Quaternion.Slerp(now, Quaternion.LookRotation(-ahead.normalized), 1f - Mathf.Exp(-10f * dt));
            off *= Mathf.Exp(-7f * dt);
            Vector3 from = t.position, to = Goal(c, turn) + off, step = to - from;
            if (step.magnitude > 0.25f) to = from + step.normalized * 0.25f;

            bool blocked = !CanStand(c, to, turn);
            if (!blocked) t.SetPositionAndRotation(to, turn);
            else if (Around(c, from, to, now, turn, out to, out turn)) t.SetPositionAndRotation(to, turn);
            if (blocked || step.magnitude > 0.25f)
            {
                off = t.position - Goal(c, t.rotation);
                off.y = 0f;
            }
            Ground(c);

            OnItsWay(c);
            if (off.magnitude <= LetGoAt) return;
            LetGo();
            Tell("The cart is stuck.", 2f);
        }

        // Blocked: it slides along the wall if it can, or squeezes a little sideways around a corner, and turns as far as there is room.
        bool Around(SupplyCart c, Vector3 from, Vector3 to, Quaternion now, Quaternion turn, out Vector3 place, out Quaternion facing)
        {
            Vector3 side = now * Vector3.right * (2.5f * Time.deltaTime), x = new Vector3(to.x, from.y, from.z), z = new Vector3(from.x, from.y, to.z);
            Vector3[] places = { x, z, to + side, to - side, from + side, from - side, from };
            for (int half = 0; half < 3; half++)
            {
                facing = Quaternion.Slerp(turn, now, half * 0.5f);
                if (half > 0 && CanStand(c, to, facing)) { place = to; return true; }
                for (int i = 0; i < places.Length; i++)
                {
                    if ((half == 2 && i == places.Length - 1) || !CanStand(c, places[i], facing)) continue;
                    place = places[i];
                    return true;
                }
            }
            place = from;
            facing = now;
            return false;
        }

        // Is there room for it? Things it touches already don't count, or it could never get away from them.
        bool CanStand(SupplyCart c, Vector3 at, Quaternion turn)
        {
            Transform t = c.transform;
            Vector3 feet = Feet();
            float before = c.Away(feet), after = c.Away(at, turn, feet);
            if (after < 0.24f && after < before) return false;                      // not through the player's legs
            List<Collider> hits = InTheWay(c, at, turn);
            if (hits.Count == 0) return true;
            List<Collider> already = InTheWay(c, t.position, t.rotation);
            foreach (Collider hit in hits) if (!already.Contains(hit)) return false;
            return true;
        }

        List<Collider> InTheWay(SupplyCart c, Vector3 at, Quaternion turn)
        {
            var found = new List<Collider>();
            Vector3 size = c.Made.Outside;
            float low = 0.12f, high = 1.0f;                                         // it rolls over door sills
            Vector3 middle = at + turn * new Vector3(0f, (low + high) * 0.5f, SupplyCart.HandleOut * 0.5f);
            foreach (Collider hit in Physics.OverlapBox(middle, new Vector3(size.x * 0.5f, (high - low) * 0.5f, (size.z + SupplyCart.HandleOut) * 0.5f), turn))
            {
                if (hit.isTrigger || hit.transform.IsChildOf(c.transform)) continue;
                if (player != null && hit.transform.IsChildOf(player.transform)) continue;
                found.Add(hit);
            }
            return found;
        }

        // Follows the floor, also up and down a ramp.
        void Ground(SupplyCart c)
        {
            Transform t = c.transform;
            float best = float.NegativeInfinity;
            foreach (RaycastHit hit in Physics.RaycastAll(new Ray(t.position + Vector3.up * 0.3f, Vector3.down), 0.8f))
            {
                if (hit.collider.isTrigger || hit.transform.IsChildOf(c.transform) || hit.transform.GetComponentInParent<ItemInfo>() != null) continue;
                if (player != null && hit.transform.IsChildOf(player.transform)) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            if (float.IsNegativeInfinity(best)) return;
            Vector3 p = t.position;
            p.y = Mathf.MoveTowards(p.y, best, Time.deltaTime * 1.5f);
            t.position = p;
        }

        // Next to one of the hall's doors E works the door, and the cart stays in the player's hands.
        public bool AtDoor()
        {
            Vector3 p = Feet() + Vector3.up;
            foreach (OpenArea.OpenAreaDoor d in FindObjectsByType<OpenArea.OpenAreaDoor>(FindObjectsSortMode.None))
            {
                BoxCollider zone = d.GetComponent<BoxCollider>();
                if (zone != null && zone.bounds.Contains(p)) return true;
            }
            return false;
        }

        // An empty cart that is left somewhere folds away. Its place at the belt has a new one already.
        void Fold()
        {
            Camera cam = View();
            for (int i = carts.Count - 1; i >= 0; i--)
            {
                SupplyCart c = carts[i];
                if (c.Count > 0 || Held(c) || c == leavingFrom || waiting != Do.Nothing || cam == null || bays.Exists(b => b.cart == c)) continue;
                if (Flat(cam.transform.position - c.transform.position) < FoldAway) continue;
                carts.RemoveAt(i);
                folding.Add(c);
            }
            for (int i = folding.Count - 1; i >= 0; i--)
            {
                Transform t = folding[i].transform;
                float s = t.localScale.x - Time.deltaTime / 0.35f;
                t.localScale = Vector3.one * Mathf.Max(0.01f, s);
                if (s > 0.01f) continue;
                Destroy(folding[i].gameObject);
                folding.RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- keys and view

        // The same way FirstPersonPickup hears it, so both always act in the same frame.
        static bool UsePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
        }

        static Camera View()
        {
            if (Camera.main != null) return Camera.main;
            foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c.isActiveAndEnabled && c.targetTexture == null) return c;
            return null;
        }

        // ---------------------------------------------------------------- the line at the bottom of the view

        static readonly Color Purple = new Color(0.55f, 0.23f, 0.86f, 0.95f), Dark = new Color(0.04f, 0.05f, 0.13f, 0.92f),
            Green = new Color(0.04f, 0.84f, 0f), Amber = new Color(1f, 0.69f, 0.08f, 0.95f), Track = new Color(0.23f, 0.2f, 0.32f);
        static GUIStyle style;

        public void Tell(string text, float seconds)
        {
            message = text;
            messageUntil = Time.unscaledTime + seconds;
        }

        // The player looks at a screen: the office computer, Alpha's or the packing screen, the hangar's, the tablet, the chat, or
        // through a robot's camera. Then messages are small and at the very bottom, so they cover nothing.
        public static bool AtScreen { get { return Instance != null && Instance.screenFor > 0.1f; } }
        float screenFor;                                        // a moment, because some scripts switch the chat on for one frame

        void LookForScreens()
        {
            bool now = (focus != null && focus.InUse) || AIHelper.IsChatOpen || RobotControlHub.Controlled != null || TabletToggle.IsOut;
            screenFor = now ? screenFor + Time.unscaledDeltaTime : 0f;
        }

        static int smallFrame = -1, smallRow;

        // The first one of a frame is the lowest, the next ones come above it.
        public static void Small(string words)
        {
            smallRow = smallFrame == Time.frameCount ? smallRow + 1 : 0;
            smallFrame = Time.frameCount;
            float size = Mathf.Max(12f, Screen.height * 0.0185f), h = size * 1.4f;
            float under = RobotControlHub.Controlled != null ? Screen.height * 0.13f : 3f;      // a steered robot has its battery there
            Line(words, null, Screen.height - under - (h + 6f) * (smallRow + 1), size, h);
        }

        void OnGUI()
        {
            if (!ready || Event.current.type != EventType.Repaint) return;
            if (AtScreen)
            {
                if (message != null && Time.unscaledTime < messageUntil) Small(message);
                if (focus != null && focus.InUse) return;
            }
            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f)), y = Screen.height * 0.72f, h = size * 2.1f;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            if (!AtScreen && message != null && Time.unscaledTime < messageUntil) Line(message, false, Screen.height * 0.16f, size, h);        // high up: E has its line below
            SupplyCart shown = pushing != null ? pushing : action != Do.Nothing ? cart : null;
            if (shown == null && action != Do.Nothing && prompt != "") Line(prompt, action != Do.Explain, y, size, h);
            if (shown == null) return;
            Line(pushing != null ? "Let go" : prompt, pushing != null || action != Do.Explain, y, size, h);
            DrawCart(shown, y + h + size * 0.45f, size);
        }

        static void Line(string words, bool key, float y, float size, float h) { Line(words, key ? "E" : null, y, size, h); }

        // Also for the storage. "letter" is the key to press, null when it is only an explanation.
        public static void Line(string words, string letter, float y, float size, float h)
        {
            bool key = letter != null;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.fontSize = Mathf.RoundToInt(size * (key ? 1f : 0.8f));
            GUIContent label = new GUIContent(words);
            float text = style.CalcSize(label).x, pad = size * 0.6f, cap = key ? size * 1.5f : 0f;
            float w = pad * 2f + cap + (key ? pad * 0.8f : 0f) + text + 4f;
            Rect panel = new Rect((Screen.width - w) / 2f, y, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, w + 6f, h + 6f), key ? Purple : Amber);
            Fill(panel, Dark);
            if (key)
            {
                Rect c = new Rect(panel.x + pad, panel.y + pad / 2f, cap, cap);
                Fill(new Rect(c.x - 2f, c.y - 2f, cap + 4f, cap + 4f), Green);
                Fill(c, Color.white);
                style.normal.textColor = Dark;
                GUI.Label(c, letter, style);
            }
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(panel.xMax - pad - text - 4f, panel.y, text + 4f, h), label, style);
        }

        // Its name in its color on the left, then how many are in it and the weight.
        static void DrawCart(SupplyCart c, float y, float size)
        {
            float w = size * 17f, h = size * 2.1f, tag = size * 7f, pad = size * 0.5f;
            Rect panel = new Rect((Screen.width - w) / 2f, y, w, h);
            Fill(panel, Dark);
            Fill(new Rect(panel.x, y, tag, h), c.Cargo.color);
            style.fontSize = Mathf.RoundToInt(size * 0.72f);
            style.normal.textColor = c.Cargo.Ink;
            GUI.Label(new Rect(panel.x, y, tag, h), new GUIContent(SupplyCart.NameOf(c.Cargo).ToUpper()), style);
            style.normal.textColor = Color.white;
            style.fontSize = Mathf.RoundToInt(size * 0.62f);
            Rect right = new Rect(panel.x + tag + pad, y, w - tag - pad * 2f, h);
            GUI.Label(new Rect(right.x, y + h * 0.06f, right.width, h * 0.5f),
                new GUIContent(CtbBag.Items(c.Count) + ", " + c.Load.ToString("0") + " of " + c.Made.limit.ToString("0") + " kg"), style);
            Rect bar = new Rect(right.x, y + h * 0.62f, right.width, h * 0.2f);
            Fill(bar, Track);
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(c.Load / c.Made.limit), bar.height), Green);
        }

        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
