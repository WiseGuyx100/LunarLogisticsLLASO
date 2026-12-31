using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Manifest;
using LLASO.Orders;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Packing
{
    // Packing CTBs by hand, in the warehouse's packing area. Everything is the E key:
    //   on the CTB screen            pick a day, what goes in and a size, the open bag stands on a bench
    //   with a supply, at the bag    it goes in, if there is room and it isn't too heavy
    //   on a supply in the bag       take it out again
    //   on the bag's lid             close it. From then on it is a box to carry.
    //   with a CTB, at a free bench  open it again
    //   with a CTB, at the belt      it rides through the inspection (PackingBelt, BravoStation) to the green rollers
    [DefaultExecutionOrder(-200)]       // looks at the E before FirstPersonPickup does
    public class PackingStation : MonoBehaviour, IPlayModeLook
    {
        public static PackingStation Instance { get; private set; }

        public const int Version = 14;

        [Header("PACKING VERSION 8 (December 28, 2026). Filled in by LLASO > Build Packing Station.")]
        public TMP_FontAsset font;
        [Tooltip("The closed CTB models, in the order of CtbKind.id.")]
        public GameObject[] closedModels = new GameObject[5];

        [Header("Using it")]
        public float reach = 2.6f;                          // the player's hands reach 3 m

        [Header("Where a bag stands on a bench (metres from its middle, on the floor)")]
        public Vector3 onBench = new Vector3(-0.1f, 0.92f, 0f);

        enum Do { Nothing, Explain, Screen, Put, Take, Close, Return, Reopen, Belt }

        class Bench
        {
            public Transform place;
            public CtbBag bag;                              // the open one that stands on it
        }

        readonly List<Bench> benches = new List<Bench>();
        readonly List<CtbBag> bags = new List<CtbBag>();
        List<Supply> supplies = new List<Supply>();
        DeliveryManager deliveries;
        ComputerFocus focus;
        ItemInspector inspector;
        CtbLook look;
        PackingBelt belt;
        float beltAt;                                       // where on the belt the player wants to put it
        PackingScreen screen;
        Bounds kiosk;
        TMP_Text board;
        float nextCount;
        bool ready;

        // what E would do right now
        Do action;
        CtbBag bag;
        Bench bench;
        SupplyItem item;
        string prompt = "";

        // waits for the player's hands, which move later in the same frame
        Do waiting;
        int waitUntil;
        bool swallowed;

        bool open;
        int closedFrame = -1;
        float openedAt, messageUntil;
        string message;
        readonly List<Behaviour> lookedAway = new List<Behaviour>();

        public IReadOnlyList<CtbBag> Bags { get { return bags; } }
        public bool IsOpen { get { return open; } }
        public bool HasE { get { return action != Do.Nothing || waiting != Do.Nothing || open; } }     // the next E is for this station

        void Awake()
        {
            Instance = this;
            ManifestCounts.Packing = true;
            ManifestCounts.IsInspected = i => i.Carrier != null && i.Carrier.GetComponent<CtbBag>() is CtbBag b && b.Scanned;
            if (GetComponent<HeavyCarry>() == null) gameObject.AddComponent<HeavyCarry>();
        }

        void Start()
        {
            deliveries = DeliveryManager.Instance;
            string warehouseName = deliveries != null ? deliveries.warehouseName : "LLASO_Warehouse_Playable";
            GameObject warehouse = GameObject.Find(warehouseName);
            Transform area = warehouse != null ? warehouse.transform.Find("PackingArea") : null;
            Transform screenModel = area != null ? area.Find("CTBKiosk") : null;
            if (area != null)
                foreach (Transform t in area)
                    if (t.name.StartsWith("PackingBench")) benches.Add(new Bench { place = t });
            if (screenModel == null || benches.Count == 0)
            {
                ManifestCounts.Packing = false;             // or nothing could ever count as loaded
                Tell("Packing: the packing benches weren't found. Is " + warehouseName + " switched on?", 20f);
                Debug.LogError(message);
                return;
            }
            kiosk = new Bounds(screenModel.position + Vector3.up * 1.2f, new Vector3(1.1f, 1.1f, 0.5f));
            foreach (Renderer r in screenModel.GetComponentsInChildren<Renderer>()) kiosk.Encapsulate(r.bounds);
            foreach (TMP_Text t in warehouse.GetComponentsInChildren<TMP_Text>(true)) if (t.name == "Count_Packed") board = t;

            if (deliveries != null) focus = deliveries.GetComponent<ComputerFocus>();
            inspector = FindFirstObjectByType<ItemInspector>();
            var models = new GameObject[CtbKinds.All.Length];
            for (int i = 0; i < models.Length && i < closedModels.Length; i++) models[i] = closedModels[i];
            look = new CtbLook(models, font);
            ManifestTablet tablet = FindFirstObjectByType<ManifestTablet>(FindObjectsInactive.Include);
            SupplyShop shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            supplies = SupplyCatalog.Read(tablet != null && tablet.catalog != null ? tablet.catalog : shop != null ? shop.catalog : null);
            belt = PackingBelt.StartUp(gameObject, warehouse.transform);
            if (belt != null) BravoStation.StartUp(gameObject, belt, font);
            ready = true;
            Debug.Log("Packing: station version " + Version + " is running, with " + benches.Count + " benches.");
        }

        // LLASO > Transform to Play Mode. CTBs only come from the CTB screen, so their places get lines.
        public void ShowInScene(PlayLook look)
        {
            DeliveryManager from = FindFirstObjectByType<DeliveryManager>();
            GameObject warehouse = GameObject.Find(from != null ? from.warehouseName : "LLASO_Warehouse_Playable");
            if (warehouse == null) return;
            Vector3 size = CtbKinds.All[CtbKinds.All.Length - 1].size;
            Transform area = warehouse.transform.Find("PackingArea");
            if (area != null)
                foreach (Transform t in area)
                    if (t.name.StartsWith("PackingBench")) look.Mark("Open CTB", t.TransformPoint(onBench + Vector3.up * size.y * 0.5f), t.rotation, size);
            PackingBelt.ShowInScene(look, warehouse.transform, size, font);
        }

        void Update()
        {
            if (!ready) return;
            if (open) { ReadKeys(); return; }
            if (closedFrame >= 0)
            {
                if (Time.frameCount > closedFrame + 1) GiveKeysBack();
                action = Do.Nothing;
                return;
            }
            if (Time.time >= nextCount) CountPacked();
            if (waiting != Do.Nothing) return;

            LookAround();
            if (action != Do.Nothing && UsePressed()) Act();
        }

        void OnDisable()
        {
            Close();
            if (closedFrame >= 0) GiveKeysBack();
            if (swallowed) GiveBackE();
        }

        void OnDestroy()
        {
            if (look != null) look.Remove();
            if (Instance != this) return;
            Instance = null;
            ManifestCounts.Packing = false;
            ManifestCounts.IsInspected = null;
        }

        // ---------------------------------------------------------------- what is in front of the player

        void LookAround()
        {
            action = Do.Nothing;
            bag = null;
            bench = null;
            item = null;
            prompt = "";
            Camera cam = View();
            if (cam == null || (focus != null && focus.InUse) || RobotControlHub.Controlled != null || AIHelper.IsChatOpen || CartStation.IsPushing) return;
            Ray view = new Ray(cam.transform.position, cam.transform.forward);

            ItemInfo held = inspector != null ? inspector.heldItem : null;
            if (held != null)
            {
                SupplyItem supply = held.GetComponent<SupplyItem>();
                CtbBag carried = held.GetComponent<CtbBag>();
                if (supply != null) WithSupply(view, supply);
                else if (carried != null) WithBag(view, carried);
                return;
            }

            float distance;
            SupplyItem hit;
            Aim(view, out bag, out distance, out hit);
            float d;
            if (kiosk.IntersectRay(view, out d) && d <= reach && d < distance)
            {
                bag = null;
                distance = d;
                action = Do.Screen;
                prompt = "Get a CTB";
            }
            else if (bag != null)
            {
                item = hit;
                action = item != null ? Do.Take : bag.Count > 0 ? Do.Close : Do.Return;
                prompt = item != null ? "Take out " + item.itemName : (bag.Count > 0 ? "Close the " : "Put away the ") + Name(bag);
            }
            if (bag != null && bag.ByRobot) { item = null; action = Do.Explain; prompt = PackRobot.Name + " is packing this one."; }
            if (CartStation.Distance(view) < distance) { action = Do.Nothing; bag = null; return; }      // a cart stands in front of it
            // Something loose in front of it: E picks that up.
            RaycastHit near;
            if (action != Do.Nothing && Physics.Raycast(view, out near, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                near.transform.GetComponentInParent<ItemInfo>() != null)
            {
                action = Do.Nothing;
                bag = null;
            }
        }

        void WithSupply(Ray view, SupplyItem supply)
        {
            float distance;
            SupplyItem hit;
            Aim(view, out bag, out distance, out hit);
            if (CartStation.Distance(view) < distance) { bag = null; return; }
            if (bag == null)                                // or holds it right over the bag, whatever they look at
                foreach (Bench b in benches)
                    if (b.bag != null && !b.bag.Busy && b.bag.Below(supply.Body.worldCenterOfMass)) bag = b.bag;
            if (bag == null) return;

            item = supply;
            if (bag.ByRobot) { action = Do.Explain; prompt = PackRobot.Name + " is packing this one."; return; }
            Room room = bag.Check(supply);
            action = room == Room.Yes ? Do.Put : Do.Explain;
            prompt = room == Room.Yes ? "Pack " + supply.itemName : Why(room, bag, supply);
        }

        void WithBag(Ray view, CtbBag carried)
        {
            if (carried.IsOpen) return;
            float s;
            if (TooHeavy.Is(carried.Body))                              // it slides over the floor, and stays there
            {
                if (belt == null || !belt.Aim(view, reach, out s)) return;
                bag = carried;
                action = Do.Explain;
                prompt = TooHeavy.Words;
                return;
            }
            if (belt != null && belt.Aim(view, reach, out s))
            {
                bag = carried;
                beltAt = s;
                bool past = belt.PastTheScanner(carried, s), room = !past && belt.Room(carried, ref s);
                action = room ? Do.Belt : Do.Explain;
                prompt = room ? "Put it on the belt" : past ? "Put it on the belt before the scanner." : "No room on the belt here.";
                return;
            }
            foreach (Bench b in benches)
            {
                float d;
                Bounds top = new Bounds(b.place.position + Vector3.up * 1.1f, new Vector3(1.9f, 0.6f, 1.9f));
                Vector3 to = b.place.position - view.origin;
                to.y = 0f;
                if (!top.IntersectRay(view, out d) || to.magnitude > reach || !IsFree(b, carried)) continue;
                bench = b;
                bag = carried;
                action = Do.Reopen;
                prompt = "Open it on the bench";
                return;
            }
        }

        // The open bag the player looks at.
        void Aim(Ray view, out CtbBag found, out float distance, out SupplyItem hit)
        {
            found = null;
            hit = null;
            distance = reach;
            foreach (Bench b in benches)
            {
                float d;
                SupplyItem i;
                if (b.bag == null || b.bag.Busy || !b.bag.Hit(view, out d, out i) || d > distance) continue;
                distance = d;
                found = b.bag;
                hit = i;
            }
        }

        static string Name(CtbBag b) { return "day " + b.Day + " " + b.Cargo.name + " CTB"; }

        // How many of this supply still have to go in a CTB for that day.
        public int ToPack(Supply s, int day)
        {
            if (!s.NeedsCtb) return 0;
            int n = s.days[day];
            foreach (CtbBag b in bags) if (b != null && b.Day == day) n -= b.CountOf(s.id);
            return Mathf.Max(0, n);
        }

        public bool KnowsDays { get { return supplies.Count > 0; } }        // without the item catalog there is nothing to count

        // Of one kind, or of all kinds when "kind" is null.
        public int ToPack(int day, CargoKind kind = null)
        {
            int n = 0;
            foreach (Supply s in supplies) if (kind == null || s.group == kind.group) n += ToPack(s, day);
            return n;
        }

        // How many go in CTBs on that day, packed or not.
        public int Needs(int day, CargoKind kind)
        {
            int n = 0;
            foreach (Supply s in supplies) if (s.NeedsCtb && s.group == kind.group) n += s.days[day];
            return n;
        }

        // The first day, from day 14 down, that still needs this supply packed. 0 when none does.
        int NextDay(Supply s)
        {
            foreach (int d in MissionDays.InOrder) if (ToPack(s, d) > 0) return d;
            return 0;
        }

        int NextDay()
        {
            foreach (int d in MissionDays.InOrder) if (ToPack(d) > 0) return d;
            return 0;
        }

        public static string Why(Room room, CtbBag bag, SupplyItem item)
        {
            switch (room)
            {
                case Room.NotSorted: return "Alpha hasn't checked this one yet.";
                case Room.OwnCarrier: return "This doesn't go in a CTB.";
                case Room.OtherKind:
                    CargoKind kind = CargoKind.Of(item.Supply);
                    return "Not in a " + bag.Cargo.name + " CTB. " + kind.name + " is " + kind.colorName + ".";
                case Room.OtherDay:
                    int next = Instance != null ? Instance.NextDay(item.Supply) : 0;
                    if (next == 0) return "Every day already has enough of these.";
                    int needed = item.Supply.days[bag.Day];
                    return "Day " + bag.Day + (needed == 0 ? " doesn't need this." : needed == 1 ? " already has the one it needs." : " already has all " + needed + " it needs.") + " This one is for day " + next + ".";
                case Room.TooHeavy: return "Too heavy for this " + bag.Kind.name + ". It holds " + bag.Kind.limit.ToString("0.#") + " kg.";
                case Room.Full: return "No room left for this one.";
                case Room.TooBig:
                    foreach (CtbKind k in CtbKinds.All)
                        if (BagSpace.FitsEmpty(k.size, item.size)) return "Too big for a " + bag.Kind.name + ". It needs a " + k.name + ".";
                    return "Too big for a CTB.";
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
                case Do.Screen:
                    Open();
                    break;
                case Do.Close:
                    SwallowE();
                    bag.Close();
                    AIHelper.Report("Closed a " + Name(bag) + " with " + CtbBag.Items(bag.Count));
                    break;
                case Do.Return:
                    SwallowE();
                    Forget(bag);
                    Destroy(bag.gameObject);
                    break;
                case Do.Take:                               // from here the player's own hands pick it up, with this same E
                    bag.Take(item);
                    Physics.SyncTransforms();
                    Wait(Do.Take, 0);
                    break;
                case Do.Put:                                // the hands let go with this same E, then it is ours
                case Do.Reopen:
                case Do.Belt:
                    Wait(action, 2);
                    break;
            }
        }

        void Wait(Do what, int frames)
        {
            waiting = what;
            waitUntil = Time.frameCount + frames;
        }

        void LateUpdate()
        {
            if (swallowed) GiveBackE();
            foreach (Bench b in benches) if (b.bag != null && !b.bag.IsOpen) b.bag = null;      // closed: it is just a box now
            if (waiting == Do.Nothing) return;
            bool gone = bag == null || (waiting != Do.Reopen && waiting != Do.Belt && item == null);

            if (!gone && waiting == Do.Take)
            {
                if (item.Held) AIHelper.Report("Took " + item.itemName + " out of a CTB");
                else bag.Put(item);                         // the hands couldn't reach it
            }
            else if (!gone)
            {
                bool held = waiting == Do.Put ? item.Held : !bag.Body.useGravity;
                if (held && Time.frameCount < waitUntil) return;
                if (!held && waiting == Do.Put && bag.Put(item))
                    AIHelper.Report("Packed " + item.itemName + " in a " + Name(bag) + " (" + CtbBag.Items(bag.Count) + " in it now)");
                if (!held && waiting == Do.Belt && belt.Put(bag, beltAt)) AIHelper.Report("Put a " + Name(bag) + " on the packing belt");
                if (!held && waiting == Do.Reopen)
                {
                    bag.OpenAt(StandOn(bench, bag.Kind), bench.place.rotation);
                    bench.bag = bag;
                }
            }
            waiting = Do.Nothing;
            action = Do.Nothing;
            CountPacked();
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

        // The same way FirstPersonPickup hears it, so both always act in the same frame.
        static bool UsePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
        }

        // ---------------------------------------------------------------- benches and bags

        Vector3 StandOn(Bench b, CtbKind kind)
        {
            return b.place.TransformPoint(onBench) + Vector3.up * (kind.size.y / 2f + 0.013f);
        }

        // No open bag, and no box or supply lying where the bag would stand.
        bool IsFree(Bench b, CtbBag except)
        {
            if (b.bag != null) return false;
            Vector3 half = new Vector3(0.45f, 0.24f, 0.33f);
            foreach (Collider c in Physics.OverlapBox(b.place.TransformPoint(onBench) + Vector3.up * 0.26f, half, b.place.rotation))
            {
                ItemInfo info = c.GetComponentInParent<ItemInfo>();
                if (info != null && (except == null || info.gameObject != except.gameObject)) return false;
            }
            return true;
        }

        public bool HasFreeBench { get { return benches.Exists(b => IsFree(b, null)); } }

        // A new, open bag on the free bench that is closest to the player. Null when there is none.
        public CtbBag GetBag(int size, CargoKind cargo, int day)
        {
            Camera cam = View();
            Vector3 from = cam != null ? cam.transform.position : transform.position;
            Bench best = null;
            foreach (Bench b in benches)
                if (IsFree(b, null) && (best == null || (b.place.position - from).sqrMagnitude < (best.place.position - from).sqrMagnitude)) best = b;
            return best != null ? NewBag(best, size, cargo, day) : null;
        }

        CtbBag NewBag(Bench best, int size, CargoKind cargo, int day)
        {
            CtbBag made = CtbBag.Create(CtbKinds.At(size), cargo, day, look, transform);
            made.transform.SetPositionAndRotation(StandOn(best, made.Kind), best.place.rotation);
            best.bag = made;
            bags.Add(made);
            AIHelper.Report("Got an empty " + Name(made) + " (" + made.Kind.name + ")");
            return made;
        }

        // ---------------------------------------------------------------- for the robots

        public int Benches { get { return benches.Count; } }
        public Transform BenchAt(int i) { return benches[i].place; }
        public bool IsFree(int i) { return IsFree(benches[i], null); }
        public CtbBag GetBagAt(int i, int size, CargoKind cargo, int day) { return IsFree(i) ? NewBag(benches[i], size, cargo, day) : null; }
        public Vector3 StandOn(int i, CtbKind kind) { return StandOn(benches[i], kind); }

        // The bench that a bag stands on, open or closed. -1 when it is somewhere else.
        public int BenchOf(CtbBag b)
        {
            for (int i = 0; i < benches.Count; i++)
            {
                if (benches[i].bag == b) return i;
                Vector3 p = benches[i].place.InverseTransformPoint(b.transform.position);
                if (Mathf.Abs(p.x) < 0.9f && Mathf.Abs(p.z) < 0.4f && p.y > 0.9f && p.y < 1.4f) return i;
            }
            return -1;
        }

        public void PutAway(CtbBag b)
        {
            Forget(b);
            Destroy(b.gameObject);
        }

        void Forget(CtbBag gone)
        {
            bags.Remove(gone);
            foreach (Bench b in benches) if (b.bag == gone) b.bag = null;
        }

        void CountPacked()
        {
            nextCount = Time.time + 1f;
            int n = 0;
            foreach (CtbBag b in bags) if (b != null) n += b.Count;
            if (board != null) board.text = n.ToString();
        }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        public bool Ready { get { return ready; } }

        // Returns the bags in the order in which they were written, for the racks.
        public List<CtbBag> Write(Mission m, System.Func<SupplyItem, int> number)
        {
            var written = new List<CtbBag>();
            foreach (CtbBag b in bags)
            {
                if (b == null) continue;
                CtbState state = b.Write(number);
                state.bench = benches.FindIndex(x => x.bag == b);
                m.ctbs.Add(state);
                written.Add(b);
            }
            return written;
        }

        public void Clear()
        {
            waiting = action = Do.Nothing;
            bag = null;
            bench = null;
            item = null;
            if (belt != null) belt.Clear();
            foreach (Bench b in benches) b.bag = null;
            foreach (CtbBag b in bags)
            {
                if (b == null) continue;
                b.gameObject.SetActive(false);
                Destroy(b.gameObject);
            }
            bags.Clear();
            CountPacked();
        }

        // After Clear. The list has the same order as the one in the save file, with null for a bag that can't be made any more.
        public List<CtbBag> Read(Mission m, List<SupplyItem> items)
        {
            var all = new List<CtbBag>();
            foreach (CtbState state in m.ctbs)
            {
                all.Add(null);
                CtbKind size = CtbKinds.ById(state.kind);
                bool known = size != null;
                if (known && size.adaptive && state.size.x > 0.1f && state.size.y > 0.1f && state.size.z > 0.1f)
                {
                    size.size = state.size;
                    size.empty *= size.Volume / CtbKinds.All[0].Volume;
                }
                bool open = state.open && state.bench >= 0 && state.bench < benches.Count && benches[state.bench].bag == null;
                if (open && state.robot && state.things.Count == 0) continue;           // Hotel was on its way for the first supply. It gets a new one, this one would block the bench
                if (!known || (!open && !state.things.Exists(p => GameSave.At(items, p.item) != null))) continue;       // nobody can close an empty one
                CtbBag b = CtbBag.Create(size, CargoKind.Of(state.cargo), state.day, look, transform);
                if (open)
                {
                    Bench on = benches[state.bench];
                    b.transform.SetPositionAndRotation(StandOn(on, b.Kind), on.place.rotation);
                    on.bag = b;
                }
                else b.transform.SetPositionAndRotation(state.at, state.turn);
                b.Read(state, items, open);
                bags.Add(b);
                all[all.Count - 1] = b;
            }
            CountPacked();
            return all;
        }

        // ---------------------------------------------------------------- the CTB screen

        void Open()
        {
            try
            {
                if (screen != null && screen.HasAdaptive != CtbUpgrades.Adaptive) { screen.Remove(); screen = null; }        // it was just researched
                if (screen == null) screen = new PackingScreen(transform, font, this);
                screen.Show(true);
                int next = NextDay();                       // stay on the same day until it is packed
                screen.PickDay(ToPack(screen.PickedDay) == 0 && next > 0 ? next : screen.PickedDay);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                Tell("The CTB screen couldn't open: " + e.Message, 15f);
                return;
            }
            open = true;
            openedAt = Time.unscaledTime;
            TabletToggle tablet = FindFirstObjectByType<TabletToggle>();
            if (tablet != null) tablet.SetOut(false);
            if (focus != null) focus.ToolsOff();
            AIHelper.IsChatOpen = true;                     // the team's switch for "no walking and no keys now"
            foreach (Behaviour b in FindObjectsByType<Behaviour>(FindObjectsSortMode.None))
                if (b.enabled && b.GetType().Name == "CinemachineInputAxisController")      // the mouse moves the pointer, not the head
                {
                    b.enabled = false;
                    lookedAway.Add(b);
                }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            screen.Show(false);
            foreach (Behaviour b in lookedAway) if (b != null) b.enabled = true;
            lookedAway.Clear();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // Not in the same frame, or the player's hands would react to the same E.
        void GiveKeysBack()
        {
            closedFrame = -1;
            AIHelper.IsChatOpen = false;
            if (focus != null) focus.ToolsOn();
        }

        // The green button, and Enter.
        public void Confirm()
        {
            if (!open) return;
            if (KnowsDays && ToPack(screen.PickedDay, screen.PickedCargo) == 0)
                screen.Say(ToPack(screen.PickedDay) == 0 ? "Day " + screen.PickedDay + " is packed. Pick another day." : "Nothing left to pack for that. Pick another color.");
            else if (GetBag(screen.PickedSize, screen.PickedCargo, screen.PickedDay) != null) Close();
            else screen.Say("Both benches are in use. Clear one first.");
        }

        void ReadKeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.escapeKey.wasPressedThisFrame || (k.eKey.wasPressedThisFrame && Time.unscaledTime > openedAt + 0.25f)) { Close(); return; }
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { Confirm(); return; }
            if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) screen.PickSize(0);
            else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) screen.PickSize(1);
            else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) screen.PickSize(2);
            else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) screen.PickSize(3);
            else if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) screen.PickSize(4);
            else if (k.digit6Key.wasPressedThisFrame || k.numpad6Key.wasPressedThisFrame) screen.PickSize(5);
            else if (k.digit7Key.wasPressedThisFrame || k.numpad7Key.wasPressedThisFrame) screen.PickSize(6);
            if (k.hKey.wasPressedThisFrame) screen.SwitchHotel();
            if (k.upArrowKey.wasPressedThisFrame) screen.PickDay(screen.PickedDay % MissionDays.Count + 1);
            else if (k.downArrowKey.wasPressedThisFrame) screen.PickDay((screen.PickedDay + MissionDays.Count - 2) % MissionDays.Count + 1);
            if (k.rightArrowKey.wasPressedThisFrame) screen.StepCargo(1);
            else if (k.leftArrowKey.wasPressedThisFrame) screen.StepCargo(-1);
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

        void Tell(string text, float seconds)
        {
            message = text;
            messageUntil = Time.unscaledTime + seconds;
        }

        void OnGUI()
        {
            if (open || Event.current.type != EventType.Repaint) return;
            bool telling = message != null && Time.unscaledTime < messageUntil;
            if (!telling && action == Do.Nothing) return;
            if (CartStation.AtScreen)
            {
                if (telling) CartStation.Small(message);
                return;
            }

            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f));
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bool key = !telling && action != Do.Explain;
            string words = telling ? message : prompt;
            style.fontSize = Mathf.RoundToInt(size * (key ? 1f : 0.8f));
            GUIContent label = new GUIContent(words);
            float text = style.CalcSize(label).x, pad = size * 0.6f, cap = key ? size * 1.5f : 0f;
            float w = pad * 2f + cap + (key ? pad * 0.8f : 0f) + text + 4f, h = size * 1.5f + pad;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, w + 6f, h + 6f), key ? Purple : Amber);
            Fill(panel, Dark);
            if (key)
            {
                Rect c = new Rect(panel.x + pad, panel.y + pad / 2f, cap, cap);
                Fill(new Rect(c.x - 2f, c.y - 2f, cap + 4f, cap + 4f), Green);
                Fill(c, Color.white);
                style.normal.textColor = Dark;
                GUI.Label(c, "E", style);
            }
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(panel.xMax - pad - text - 4f, panel.y, text + 4f, h), label, style);
            if (!telling && bag != null && bag.IsOpen) DrawBag(panel.y + h + size * 0.45f, size);
        }

        // How full the bag is: room on the left, weight on the right.
        void DrawBag(float y, float size)
        {
            float w = size * 17f, h = size * 2.1f, half = w / 2f, pad = size * 0.5f, tag = size * 4.2f;
            Rect panel = new Rect((Screen.width - w) / 2f, y, w, h);
            Fill(new Rect(panel.x - tag, y, tag, h), bag.Cargo.color);
            Fill(panel, Dark);
            style.fontSize = Mathf.RoundToInt(size * 0.95f);
            style.normal.textColor = bag.Cargo.Ink;
            GUI.Label(new Rect(panel.x - tag, y, tag, h), new GUIContent("DAY " + bag.Day), style);
            style.normal.textColor = Color.white;
            style.fontSize = Mathf.RoundToInt(size * 0.62f);
            Meter(new Rect(panel.x + pad, y, half - pad * 1.5f, h), Mathf.RoundToInt(bag.Filled * 100f) + "% full", bag.Filled);
            if (bag.Kind.adaptive) Meter(new Rect(panel.x + half + pad * 0.5f, y, half - pad * 1.5f, h), bag.Load.ToString("0.#") + " kg, now like a " + bag.Kind.Units + "U", 0f);
            else Meter(new Rect(panel.x + half + pad * 0.5f, y, half - pad * 1.5f, h),
                bag.Load.ToString("0.#") + " of " + bag.Kind.limit.ToString("0.#") + " kg", bag.Load / bag.Kind.limit);
        }

        static void Meter(Rect r, string text, float share)
        {
            GUI.Label(new Rect(r.x, r.y + r.height * 0.06f, r.width, r.height * 0.5f), new GUIContent(text), style);
            Rect bar = new Rect(r.x, r.y + r.height * 0.62f, r.width, r.height * 0.2f);
            Fill(bar, Track);
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(share), bar.height), Green);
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
