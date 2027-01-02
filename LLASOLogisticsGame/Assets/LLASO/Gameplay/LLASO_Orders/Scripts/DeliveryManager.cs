using System.Collections;
using System.Collections.Generic;
using LLASO.PlayMode;
using LLASO.Saving;
using TMPro;
using UnityEngine;

namespace LLASO.Orders
{
    // Runs the deliveries: every order gets a truck at a free dock, the truck puts its supplies on the belt, and the belts
    // carry them through Alpha to the red or blue pickup. Lives on the LLASO_Orders object and finds the warehouse itself,
    // so the warehouse can be rebuilt without setting anything up again.
    [DefaultExecutionOrder(-100)]       // lets go of a supply before FirstPersonPickup starts to move it
    public class DeliveryManager : MonoBehaviour, IPlayModeLook
    {
        public static DeliveryManager Instance { get; private set; }

        [Header("Setup (filled in by LLASO > Build Shop Deliveries)")]
        public DeliveryTruck truckPrefab;
        public string warehouseName = "LLASO_Warehouse_Playable";

        [Header("Belts")]
        public float beltSpeed = 0.8f;
        public float gapBetweenItems = 0.12f;

        [Header("Orders")]
        [Tooltip("Orders that may wait while all four docks are busy.")]
        public int maxWaitingOrders = 4;

        [Header("Inspection (only used while the sorting station is in the scene)")]
        [Tooltip("The chance that a supply arrives broken. 0.25 = one in four on average. Each one is a throw of the dice, so a truck can be lucky or unlucky.")]
        [Range(0f, 1f)] public float brokenChance = 0.25f;

        const float SlotReach = 0.6f;           // a supply this close to a rack slot counts as stored

        class Parcel
        {
            public Supply supply;
            public bool damaged;
        }

        class Order : List<Parcel>
        {
            public bool alphas;                 // Alpha ordered it, not the player
        }

        class Dock
        {
            public LineLayout.Lane lane;
            public Transform items;
            public readonly Queue<Parcel> inTruck = new Queue<Parcel>();    // didn't fit in the truck's row yet
            public bool busy;
            public Order order;                 // for the truck that isn't here yet
            public bool alphas, open;           // Alpha's truck, and its door is open
            public float stays;                 // Alpha's truck waits this long for one more
        }

        readonly List<Dock> docks = new List<Dock>();
        readonly List<Order> waiting = new List<Order>();
        readonly Dictionary<string, int> ordered = new Dictionary<string, int>();
        readonly Dictionary<string, TMP_Text> board = new Dictionary<string, TMP_Text>();
        readonly Dictionary<Mesh, Material> beltMaterials = new Dictionary<Mesh, Material>();
        readonly Dictionary<Material, float> beltTiles = new Dictionary<Material, float>();
        readonly BeltLine line = new BeltLine();
        readonly List<SupplyItem> offBelt = new List<SupplyItem>();     // carried, stored or lying around
        readonly List<Vector3> rackSlots = new List<Vector3>();
        LineLayout layout;
        float nextCount;
        int orderedCount, inspectedCount, storedCount;

        // Where a kind of supply leaves the belt, when it is sorted into carts (LLASO_Carts).
        public class Exit
        {
            public bool cold;               // on the blue side of the sorter
            public float at;                // metres from the middle of the sorter
        }

        System.Func<Supply, Exit> exits;
        System.Func<SupplyItem, bool> takeOff;

        public bool Ready { get { return docks.Count > 0 && truckPrefab != null; } }
        public bool CanOrder { get { return Ready && waiting.FindAll(o => !o.alphas).Count < maxWaitingOrders; } }      // Alpha's don't keep the player waiting

        // The ids of broken supplies that went back and weren't ordered again yet. Alpha's Instinct works on this list.
        public List<string> Broken { get { return broken; } }
        readonly List<string> broken = new List<string>();

        // How many of this item were ordered so far.
        public int Ordered(string id)
        {
            int n;
            return ordered.TryGetValue(id, out n) ? n : 0;
        }

        void Awake()
        {
            Instance = this;
            if (GetComponent<ComputerFocus>() == null) gameObject.AddComponent<ComputerFocus>();
            if (GetComponent<GameSave>() == null) gameObject.AddComponent<GameSave>();
            GameObject warehouse = GameObject.Find(warehouseName);
            Transform paths = warehouse != null ? warehouse.transform.Find("BeltPaths") : null;
            if (paths == null)
            {
                Debug.LogError("Deliveries: " + warehouseName + " isn't in the scene (or is switched off). Run LLASO > Build Warehouse.");
                return;
            }
            line.speed = beltSpeed;
            line.gap = gapBetweenItems;
            BuildLine(paths);
            SetUpBelts(warehouse.transform);
            foreach (TMP_Text t in warehouse.GetComponentsInChildren<TMP_Text>(true))
                if (t.name.StartsWith("Count_")) board[t.name.Substring(6)] = t;
            foreach (Transform t in warehouse.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Slot_L")) rackSlots.Add(t.position);
            RefreshBoard();
        }

        // ---------------------------------------------------------------- orders

        // Sends a truck. Returns the dock number, or 0 when the order waits for a free dock.
        public int PlaceOrder(List<Supply> supplies) { return Send(Pack(supplies)); }

        // Alpha orders one supply after the other, or a whole day. A few of them ride in the truck of Alpha that is here already or on
        // its way, so they don't need a dock each.
        public void OrderForAlpha(List<Supply> supplies)
        {
            Order order = Pack(supplies);
            order.alphas = true;
            if (order.Count <= FewParcels)
            {
                Order coming = waiting.Find(o => o.alphas && o.Count + order.Count <= TruckHolds);
                foreach (Dock d in docks) if (coming == null && d.order != null && d.order.alphas && d.order.Count + order.Count <= TruckHolds) coming = d.order;
                if (coming != null) { coming.AddRange(order); return; }
                foreach (Dock d in docks)
                    if (d.alphas && d.open && d.inTruck.Count + order.Count <= TruckHolds)
                    {
                        foreach (Parcel p in order) d.inTruck.Enqueue(p);
                        d.stays = Time.time + AlphasPatience;
                        return;
                    }
            }
            for (int i = 0; i < order.Count; i += TruckHolds)
            {
                Order truck = new Order { alphas = true };
                truck.AddRange(order.GetRange(i, Mathf.Min(TruckHolds, order.Count - i)));
                Send(truck);
            }
        }

        const int TruckHolds = 20, FewParcels = 4;
        const float AlphasPatience = 7f;        // seconds. A bit more than Alpha needs between two parts

        Order Pack(List<Supply> supplies)
        {
            foreach (Supply s in supplies)
            {
                ordered[s.id] = Ordered(s.id) + 1;
                broken.Remove(s.id);                            // this is the new one
            }
            orderedCount += supplies.Count;
            RefreshBoard();

            Order parcels = new Order();
            int bad = 0;
            foreach (Supply s in supplies)
            {
                Parcel p = new Parcel { supply = s, damaged = Inspecting && Random.value < brokenChance };
                if (p.damaged) bad++;
                parcels.Add(p);
            }
            if (Inspecting) Debug.Log("Deliveries: " + bad + " of the " + parcels.Count + " supplies in this order arrive damaged.");
            return parcels;
        }

        int Send(Order parcels)
        {
            foreach (Dock d in docks)
            {
                if (d.busy) continue;
                StartCoroutine(Deliver(d, parcels));
                return d.lane.dock;
            }
            waiting.Add(parcels);
            return 0;
        }

        IEnumerator Deliver(Dock dock, Order supplies)
        {
            dock.busy = true;
            dock.alphas = supplies.alphas;
            dock.order = supplies;
            while (SomeoneInTheWay(dock)) yield return null;

            DeliveryTruck truck = Instantiate(truckPrefab, dock.lane.truckPosition, Quaternion.LookRotation(dock.lane.direction), transform);
            truck.name = "Truck_Dock" + dock.lane.dock;
            yield return truck.Appear();

            dock.lane.track.gate = dock.lane.doorAt;
            FillTruck(dock, supplies);
            dock.order = null;
            yield return truck.Open();

            dock.lane.track.gate = float.PositiveInfinity;
            dock.open = true;
            dock.stays = dock.alphas ? Time.time + AlphasPatience : 0f;
            while (!Unloaded(dock) || (Time.time < dock.stays && waiting.Count == 0)) yield return null;
            dock.open = false;

            yield return truck.Close();
            yield return truck.Vanish();
            Destroy(truck.gameObject);

            dock.busy = false;
            if (waiting.Count == 0) yield break;
            Order next = waiting.Find(o => !o.alphas) ?? waiting[0];        // the player's orders go first
            waiting.Remove(next);
            StartCoroutine(Deliver(dock, next));
        }

        // Never drops a truck on top of the player.
        bool SomeoneInTheWay(Dock dock)
        {
            Vector3 middle = dock.lane.truckPosition + Vector3.up * 2f - dock.lane.direction * 9.5f;
            foreach (Collider c in Physics.OverlapBox(middle, new Vector3(1.6f, 2f, 10f), Quaternion.LookRotation(dock.lane.direction)))
                if (c is CharacterController) return true;
            return false;
        }

        // The first item stands at the door, the rest in a row behind it. What doesn't fit moves up from the front later.
        void FillTruck(Dock dock, List<Parcel> supplies)
        {
            float s = dock.lane.doorAt - 0.05f;
            foreach (Parcel supply in supplies)
            {
                float length = supply.supply.size.z;
                if (dock.inTruck.Count > 0 || s - length < 0f)
                {
                    dock.inTruck.Enqueue(supply);
                    continue;
                }
                Spawn(dock, supply, s - length / 2f);
                s -= length + line.gap;
            }
        }

        void Spawn(Dock dock, Parcel parcel, float s)
        {
            Supply supply = parcel.supply;
            BeltLoad load = NewLoad(SupplyItem.Create(supply, dock.items, parcel.damaged));
            line.Put(dock.lane.track, load, s);
            Vector3 position, forward;
            line.Pose(load, out position, out forward);
            load.item.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
        }

        BeltLoad NewLoad(SupplyItem item)
        {
            BeltLoad load = new BeltLoad { half = item.size.z / 2f, wide = item.size.x / 2f, cold = item.cold, item = item, passed = item.inspected };
            Exit exit = exits != null ? exits(item.Supply) : null;
            if (exit == null) return load;
            load.cold = exit.cold;
            load.exitAt = exit.at;
            return load;
        }

        bool Unloaded(Dock dock)
        {
            BeltLoad last = dock.lane.track.Last;
            return dock.inTruck.Count == 0 && (last == null || last.s - last.half >= dock.lane.beltAt);
        }

        // ---------------------------------------------------------------- moving

        void FixedUpdate()
        {
            if (docks.Count == 0) return;
            LetGoOfTaken();

            foreach (Dock d in docks)
                if (d.inTruck.Count > 0 && line.HasRoom(d.lane.track, d.inTruck.Peek().supply.size.z / 2f))
                {
                    Parcel next = d.inTruck.Dequeue();
                    Spawn(d, next, next.supply.size.z / 2f);
                }

            int before = layout.red.loads.Count + layout.cold.loads.Count;
            line.Step(Time.fixedDeltaTime);
            int through = layout.red.loads.Count + layout.cold.loads.Count - before;
            if (through > 0)
            {
                inspectedCount += through;                      // they have been through Alpha
                RefreshBoard();
            }

            TakeOff(layout.red);
            TakeOff(layout.cold);
            foreach (BeltTrack track in line.Tracks) Move(track);
            if (Time.time >= nextCount)
            {
                nextCount = Time.time + 1f;
                CountStored();
            }
        }

        // The player can take a supply from anywhere on the line. The ones behind it move up.
        void LetGoOfTaken()
        {
            foreach (BeltTrack track in line.Tracks)
                for (int i = track.loads.Count - 1; i >= 0; i--)
                {
                    SupplyItem item = track.loads[i].item;
                    if (item != null && !item.Held) continue;
                    track.loads.RemoveAt(i);
                    if (item == null) continue;
                    item.LeaveBelt();
                    offBelt.Add(item);
                }
        }

        // Called by ConveyorBelt when a loose supply lies on a belt. False while there is no gap for it.
        public bool PutBack(SupplyItem item)
        {
            if (docks.Count == 0) return false;
            BeltLoad load = NewLoad(item);
            if (!line.TryJoin(load, item.transform.position)) return false;
            bool afterAlpha = load.track == layout.red || load.track == layout.cold;
            if (exits != null && afterAlpha && (!item.inspected || load.track != (load.cold ? layout.cold : layout.red)))
            {
                line.Remove(load);                      // Alpha hasn't seen it, or its cart is on the other side
                return !item.inspected && InFrontOfAlphaAgain(item);
            }
            item.JoinBelt();
            offBelt.Remove(item);
            return true;
        }

        // One that Alpha hasn't checked goes back in the line in front of it, as soon as there is a gap. It slides there.
        public bool InFrontOfAlphaAgain(SupplyItem item)
        {
            if (layout == null || docks.Count == 0 || item == null || item.inspected) return false;
            for (float s = layout.trunk.Length / 2f - 0.9f; s > 0.3f; s -= 0.2f)
            {
                BeltLoad load = NewLoad(item);
                if (!line.TryJoin(load, layout.trunk.Point(s))) continue;
                if (load.track == layout.trunk) { item.JoinBelt(); offBelt.Remove(item); return true; }
                line.Remove(load);
            }
            return false;
        }

        // Where a robot brings such a one.
        public Vector3 BeforeAlpha { get { return layout != null ? layout.trunk.Point(Mathf.Max(0.3f, layout.trunk.Length / 2f - 1.2f)) : transform.position; } }

        void Move(BeltTrack track)
        {
            foreach (BeltLoad load in track.loads)
            {
                if (load.item == null) continue;
                Vector3 position, forward;
                line.Pose(load, out position, out forward);
                load.item.Ride(position, Quaternion.LookRotation(forward), Time.fixedDeltaTime);
            }
        }

        void LateUpdate()
        {
            foreach (KeyValuePair<Material, float> m in beltTiles)
                m.Key.mainTextureOffset = new Vector2(0f, -Mathf.Repeat(Time.time * beltSpeed / m.Value, 1f));
        }

        // ---------------------------------------------------------------- inspection (LLASO_Sorting)

        public bool Inspecting { get; private set; }

        // Every supply stops in the middle of Alpha from now on, until PassInspection or SendBack is called.
        public void StartInspecting()
        {
            if (layout == null) return;
            Inspecting = true;
            layout.trunk.stopAt = layout.trunk.Length / 2f;
        }

        public Vector3 InspectionPoint { get { return layout != null ? layout.trunk.Point(layout.trunk.Length / 2f) : transform.position; } }

        // The supply that stands still under Alpha, or null.
        public SupplyItem UnderAlpha()
        {
            BeltLoad load = Stopped();
            return load != null ? load.item : null;
        }

        BeltLoad Stopped()
        {
            if (!Inspecting) return null;
            foreach (BeltLoad load in layout.trunk.loads)
                if (!load.passed && Mathf.Abs(load.s - layout.trunk.stopAt) < 0.002f) return load.item != null ? load : null;
            return null;
        }

        // It is fine: on to the red or the cold pickup.
        public void PassInspection()
        {
            BeltLoad load = Stopped();
            if (load != null) Pass(load.item);
        }

        // The same for one that hasn't stopped, or that stands behind the one under Alpha.
        public void Pass(SupplyItem item)
        {
            BeltLoad load = OnTrunk(item);
            if (load == null) return;
            load.passed = true;
            item.inspected = true;
        }

        BeltLoad OnTrunk(SupplyItem item) { return item != null && layout != null ? layout.trunk.loads.Find(l => l.item == item) : null; }

        // What Alpha still has to look at, from the one under it back to "metres" in front of it. The first one is the next one.
        public List<SupplyItem> InFrontOfAlpha(float metres)
        {
            var list = new List<SupplyItem>();
            if (Inspecting)
                foreach (BeltLoad load in layout.trunk.loads)
                    if (!load.passed && load.item != null && !load.item.Held && load.s <= layout.trunk.stopAt + 0.002f && load.s >= layout.trunk.stopAt - metres) list.Add(load.item);
            return list;
        }

        // It is damaged: it goes back to the seller. The price is refunded, and it no longer counts as ordered.
        public void SendBack()
        {
            BeltLoad load = Stopped();
            if (load != null) SendBack(load.item);
        }

        public void SendBack(SupplyItem item)
        {
            BeltLoad load = OnTrunk(item);
            if (load == null) return;
            line.Remove(load);
            broken.Add(item.id);
            ordered[item.id] = Mathf.Max(0, Ordered(item.id) - 1);
            orderedCount = Mathf.Max(0, orderedCount - 1);
            SupplyShop shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            if (shop != null) shop.Refund(item.Supply);
            item.Gone = true;
            StartCoroutine(Shrink(item));
            RefreshBoard();
        }

        IEnumerator Shrink(SupplyItem item)
        {
            foreach (Collider c in item.GetComponents<Collider>()) c.enabled = false;       // too late to grab it
            for (float t = 0f; t < 0.35f && item != null; t += Time.deltaTime)
            {
                item.transform.localScale = Vector3.one * Mathf.SmoothStep(1f, 0.01f, t / 0.35f);
                yield return null;
            }
            if (item != null) Destroy(item.gameObject);
        }

        // ---------------------------------------------------------------- sorting into carts (LLASO_Carts)

        // From now on everything rides to an exit of its own behind the sorter. "take" is asked about each supply that stands at
        // its exit, and says true when it has taken it. Until then it waits there.
        public void SortInto(float beltLength, System.Func<Supply, Exit> exitOf, System.Func<SupplyItem, bool> take)
        {
            exits = exitOf;
            takeOff = take;
            layout.red.EndAt(beltLength);
            layout.cold.EndAt(beltLength);
        }

        // A point on the belt behind the sorter, "s" metres from the sorter's middle.
        public Vector3 BehindSorter(bool coldSide, float s) { return (coldSide ? layout.cold : layout.red).Point(s); }

        void TakeOff(BeltTrack track)
        {
            if (takeOff == null) return;
            for (int i = track.loads.Count - 1; i >= 0; i--)
            {
                BeltLoad load = track.loads[i];
                if (load.item == null || load.s < load.exitAt - 0.002f || !takeOff(load.item)) continue;
                track.loads.RemoveAt(i);
                offBelt.Add(load.item);
            }
        }

        // ---------------------------------------------------------------- pickups

        // For the robots: the supply waiting at the end of the red or the blue line, or null. It stays there until it is taken.
        public SupplyItem WaitingAtPickup(bool coldSide)
        {
            BeltLoad load = Arrived(coldSide);
            return load != null ? load.item : null;
        }

        // Takes that supply off the line. The caller moves it from here on (it is kinematic), and the next one rolls up.
        public SupplyItem TakeFromPickup(bool coldSide)
        {
            BeltLoad load = Arrived(coldSide);
            if (load == null) return null;
            line.Remove(load);
            offBelt.Add(load.item);
            return load.item;
        }

        BeltLoad Arrived(bool coldSide)
        {
            if (layout == null) return null;
            BeltTrack track = coldSide ? layout.cold : layout.red;
            if (track.loads.Count == 0) return null;
            BeltLoad front = track.loads[0];
            return front.s + front.half > track.Length - 0.01f ? front : null;
        }

        // Stored = put down on one of the warehouse racks.
        void CountStored()
        {
            int n = 0;
            for (int i = offBelt.Count - 1; i >= 0; i--)
            {
                SupplyItem item = offBelt[i];
                if (item == null) offBelt.RemoveAt(i);
                else if (!item.Held && OnRack(item.Place)) n++;
            }
            if (n == storedCount) return;
            storedCount = n;
            RefreshBoard();
        }

        bool OnRack(Vector3 place)
        {
            foreach (Vector3 slot in rackSlots)
                if ((slot - place).sqrMagnitude < SlotReach * SlotReach) return true;
            return false;
        }

        void RefreshBoard()
        {
            Show("Ordered", orderedCount);
            Show("Inspected", inspectedCount);
            Show("Stored", storedCount);
        }

        void Show(string column, int count)
        {
            TMP_Text t;
            if (board.TryGetValue(column, out t)) t.text = count.ToString();
        }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        bool StillInTruck(Dock d, BeltLoad load) { return d.busy && load.s - load.half < d.lane.beltAt; }

        // "number" gives a supply its place in the list of items. What is still in a truck isn't in that list.
        public void Write(Mission m, System.Func<SupplyItem, int> number)
        {
            foreach (KeyValuePair<string, int> o in ordered) m.ordered.Add(new OrderCount { id = o.Key, count = o.Value });
            m.orderedCount = orderedCount;
            m.inspectedCount = inspectedCount;
            m.broken.AddRange(broken);

            foreach (Dock d in docks)
            {
                if (!d.busy) continue;
                TruckState truck = new TruckState { dock = d.lane.dock };
                foreach (BeltLoad load in d.lane.track.loads)
                    if (load.item != null && StillInTruck(d, load)) truck.parcels.Add(new ParcelState { id = load.item.id, damaged = load.item.damaged });
                Write(truck, d.inTruck);
                if (d.order != null) Write(truck, d.order);
                if (truck.parcels.Count > 0) m.trucks.Add(truck);
            }
            foreach (Order order in waiting)
            {
                TruckState truck = new TruckState();
                Write(truck, order);
                m.trucks.Add(truck);
            }

            var tracks = new List<BeltTrack>(line.Tracks);
            m.tracks = tracks.Count;
            for (int t = 0; t < tracks.Count; t++)
                foreach (BeltLoad load in tracks[t].loads)
                {
                    int i = load.item != null ? number(load.item) : -1;
                    if (i >= 0) m.belts.Add(new RideState { item = i, track = t, from = load.from != null ? tracks.IndexOf(load.from) : -1, s = load.s });
                }
        }

        static void Write(TruckState truck, IEnumerable<Parcel> parcels)
        {
            foreach (Parcel p in parcels) truck.parcels.Add(new ParcelState { id = p.supply.id, damaged = p.damaged });
        }

        public HashSet<SupplyItem> InTrucks()
        {
            var all = new HashSet<SupplyItem>();
            foreach (Dock d in docks)
                foreach (BeltLoad load in d.lane.track.loads) if (load.item != null && StillInTruck(d, load)) all.Add(load.item);
            return all;
        }

        // Empties the belts and the docks. The supplies themselves are removed by GameSave.
        public void Clear()
        {
            StopAllCoroutines();
            foreach (DeliveryTruck truck in GetComponentsInChildren<DeliveryTruck>(true))
            {
                truck.gameObject.SetActive(false);
                Destroy(truck.gameObject);
            }
            foreach (Dock d in docks)
            {
                d.busy = d.alphas = d.open = false;
                d.order = null;
                d.inTruck.Clear();
                d.lane.track.gate = float.PositiveInfinity;
            }
            foreach (BeltTrack track in line.Tracks) { track.loads.Clear(); track.lastServed = null; }
            waiting.Clear();
            broken.Clear();
            ordered.Clear();
            offBelt.Clear();
            orderedCount = inspectedCount = storedCount = 0;
            RefreshBoard();
        }

        // After Clear. "items" are the supplies of the save file, already in the world. An entry is null when the catalog lost it.
        // Returns the ones that Alpha let through and that are on their way to a cart.
        public List<SupplyItem> Read(Mission m, List<SupplyItem> items, Dictionary<string, Supply> catalog)
        {
            foreach (OrderCount o in m.ordered) ordered[o.id] = o.count;
            orderedCount = m.orderedCount;
            inspectedCount = m.inspectedCount;
            if (m.broken != null) broken.AddRange(m.broken);

            var tracks = new List<BeltTrack>(line.Tracks);
            var riding = new HashSet<SupplyItem>();
            var sorted = new List<SupplyItem>();
            if (m.tracks == tracks.Count)                           // else the warehouse was rebuilt, and they are loose supplies
                foreach (RideState r in m.belts)
                {
                    SupplyItem item = GameSave.At(items, r.item);
                    if (item == null || r.track < 0 || r.track >= tracks.Count) continue;
                    BeltLoad load = NewLoad(item);
                    line.Put(tracks[r.track], load, r.s);
                    if (r.from >= 0 && r.from < tracks.Count) load.from = tracks[r.from];
                    item.Body.isKinematic = true;
                    Vector3 position, forward;
                    line.Pose(load, out position, out forward);
                    item.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
                    riding.Add(item);
                    BeltTrack on = tracks[r.track];
                    if (item.inspected && (on == layout.trunk || on == layout.red || on == layout.cold)) sorted.Add(item);
                }
            foreach (SupplyItem item in items) if (item != null && !riding.Contains(item)) offBelt.Add(item);

            foreach (TruckState truck in m.trucks)
            {
                Order parcels = new Order();
                foreach (ParcelState p in truck.parcels)
                {
                    Supply s;
                    if (catalog.TryGetValue(p.id, out s)) parcels.Add(new Parcel { supply = s, damaged = p.damaged });
                }
                if (parcels.Count == 0) continue;
                Dock dock = docks.Find(d => d.lane.dock == truck.dock && !d.busy);
                if (dock == null) dock = docks.Find(d => !d.busy);
                if (dock != null) StartCoroutine(Deliver(dock, parcels));
                else waiting.Add(parcels);
            }
            RefreshBoard();
            return sorted;
        }

        // ---------------------------------------------------------------- building the line from the warehouse's BeltPaths

        void BuildLine(Transform paths)
        {
            layout = Plan(line, paths);
            foreach (LineLayout.Lane lane in layout.lanes)
            {
                Dock d = new Dock { lane = lane, items = new GameObject("Items_Dock" + lane.dock).transform };
                d.items.SetParent(transform, false);
                docks.Add(d);
            }
        }

        static LineLayout Plan(BeltLine line, Transform paths)
        {
            var lanes = new Vector3[4][];
            for (int i = 0; i < 4; i++) lanes[i] = Points(paths, "Path_Dock" + (i + 1) + "_To_Sorter");
            return new LineLayout(line, lanes, Points(paths, "Path_Sorter_To_Red"), Points(paths, "Path_Sorter_To_Cold"));
        }

        // The same outside of Play. Null when the warehouse isn't there.
        public LineLayout Plan()
        {
            GameObject warehouse = GameObject.Find(warehouseName);
            Transform paths = warehouse != null ? warehouse.transform.Find("BeltPaths") : null;
            return paths != null ? Plan(new BeltLine(), paths) : null;
        }

        // LLASO > Transform to Play Mode. A truck only comes with an order, so its place gets lines.
        public void ShowInScene(PlayLook look)
        {
            LineLayout plan = Plan();
            if (plan == null) return;
            foreach (LineLayout.Lane lane in plan.lanes)
                look.Mark("Truck, dock " + lane.dock, lane.truckPosition + Vector3.up * 2f - lane.direction * 9.5f, Quaternion.LookRotation(lane.direction), new Vector3(2.6f, 4f, 19f));
        }

        static Vector3[] Points(Transform paths, string name)
        {
            Transform path = paths.Find(name);
            var points = new Vector3[path.childCount];
            for (int i = 0; i < points.Length; i++) points[i] = path.Find("P" + i).position;
            return points;
        }

        // ---------------------------------------------------------------- the belts themselves

        void SetUpBelts(Transform warehouse)
        {
            foreach (MeshRenderer r in warehouse.GetComponentsInChildren<MeshRenderer>())
            {
                Transform belt = r.transform;
                while (belt != warehouse && !belt.name.EndsWith("_Belt")) belt = belt.parent;
                if (belt == warehouse) continue;
                ScrollBelt(r);
                Push(r.gameObject, belt.position, belt.forward);
            }
            Vector3 along = (layout.trunk.Point(layout.trunk.Length) - layout.trunk.Point(0f)).normalized;
            Vector3 toRed = (layout.red.Point(1f) - layout.red.Point(0f)).normalized;
            Deck(warehouse, "MainBelt/MergeDeck", along);
            Deck(warehouse, "MainBelt/SorterDeck", toRed);
            Deck(warehouse, "RedLine/Pickup_Red", toRed);
            Deck(warehouse, "ColdLine/Pickup_Cold", (layout.cold.Point(1f) - layout.cold.Point(0f)).normalized);
            Deck(warehouse, "PackingLine/Pickup_Packed", null);

            // Alpha has no collider, so loose boxes get an invisible bed through it
            GameObject bed = new GameObject("AlphaBed");
            bed.transform.SetParent(transform, false);
            bed.transform.SetPositionAndRotation(layout.trunk.Point(layout.trunk.Length / 2f), Quaternion.LookRotation(along));
            bed.transform.position = new Vector3(bed.transform.position.x, layout.trunk.Point(0f).y - LineLayout.OnBelt - 0.05f, bed.transform.position.z);
            bed.AddComponent<BoxCollider>().size = new Vector3(0.9f, 0.1f, 2.44f);
            Push(bed, bed.transform.position, along);
        }

        void Deck(Transform warehouse, string path, Vector3? direction)
        {
            Transform deck = warehouse.Find(path);
            if (deck == null) return;
            foreach (Collider c in deck.GetComponentsInChildren<Collider>()) Push(c.gameObject, deck.position, direction ?? deck.forward);
        }

        void Push(GameObject surface, Vector3 center, Vector3 direction)
        {
            ConveyorBelt b = surface.AddComponent<ConveyorBelt>();
            b.center = center;
            b.direction = direction;
            b.speed = beltSpeed;
        }

        // All belts of one length share a material, so the arrows run at the real speed and cost next to nothing.
        void ScrollBelt(MeshRenderer r)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i].mainTexture == null || !mats[i].mainTexture.name.EndsWith("belt")) continue;
                Material moving;
                if (!beltMaterials.TryGetValue(mf.sharedMesh, out moving))
                {
                    moving = new Material(mats[i]);
                    beltMaterials[mf.sharedMesh] = moving;
                    float length = mf.sharedMesh.bounds.size.z;
                    beltTiles[moving] = length / Mathf.Max(1f, Mathf.Round(length / 0.9f));     // one picture is about 0.9 m
                }
                mats[i] = moving;
            }
            r.sharedMaterials = mats;
        }

        void OnDestroy()
        {
            foreach (Material m in beltMaterials.Values) Destroy(m);
            if (Instance == this) Instance = null;
        }
    }
}
