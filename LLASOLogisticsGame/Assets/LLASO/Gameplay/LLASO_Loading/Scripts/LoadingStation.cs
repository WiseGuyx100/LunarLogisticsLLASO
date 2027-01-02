using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Manifest;
using LLASO.OpenArea;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
using LLASO.Robots;
using LLASO.Saving;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LLASO.Loading
{
    // Loading the cargo container by hand, with rolling racks. Two empty racks stand next to the ramp.
    //   E with a CTB (or water, a tank, a suit) at a shelf   it goes on
    //   E on a box, with empty hands                         take it off again
    //   hold E on the rack's side or an empty shelf          push it: to the door, and then in, to the side the player looks at
    //   hold E on a rack in the container                    lock it (LoadingStation.Golf.cs)
    // A rack can go in empty or half full. In the container it is filled and unloaded the same way, box by box (LoadingStation.Inside.cs).
    //   hold R on a rack in the container                    pull it back out
    //   R at an empty rack next to the ramp                  another kind of rack (RackKind)
    // Only what stands on a rack in the container counts as loaded.
    // Echo can bring racks too, and the rails pull those in by themselves (LoadingStation.Echo.cs).
    // One more rack stands under Bob, who puts the heavy things on it. That one rolls freely over the floor (LoadingStation.Pushing.cs).
    [DefaultExecutionOrder(-190)]       // right after PackingStation, and before FirstPersonPickup
    public partial class LoadingStation : MonoBehaviour, IPlayModeLook
    {
        public static LoadingStation Instance { get; private set; }

        public const int Version = 11;

        [Header("LOADING VERSION 10 (December 30, 2026). Filled in by LLASO > Build Rolling Racks.")]
        public TMP_FontAsset font;
        [Tooltip("The team's old shelves in the container. They are switched off, not deleted.")]
        public GameObject oldRacks;

        [Header("Using it")]
        public float reach = 2.6f;
        [Tooltip("How far the player can be from a rack to push or pull it.")]
        public float pushReach = 1.7f;
        public float emptySpeed = 1.5f, fullSpeed = 0.9f;             // metres a second

        [Header("What the container carries")]
        [Tooltip("kg of cargo. 3750 is what NASA's Enhanced Cygnus carries under pressure. The whole mission is about 2870 kg.")]
        public float cargoLimit = 3750f;

        [Header("Balance (difference between left and right, as a part of everything loaded)")]
        public float balanced = 0.05f;
        public float almost = 0.15f;

        enum Do { Nothing, Explain, Put, Take, Push, Roll, Lock }

        readonly List<CargoRack> racks = new List<CargoRack>();
        readonly Lane[] lanes =
        {
            new Lane { side = -1, back = true }, new Lane { side = -1, back = false }, new Lane { side = 1, back = true }, new Lane { side = 1, back = false },
        };
        GridContainer grid;
        ItemInspector inspector;
        ComputerFocus focus;
        RackLook look;
        RackLook.Outline ghost;
        RackLook.Scale scale;
        ManifestCounts counts;
        CargoStatsFeed feed;
        float nextCount;
        bool ready, done;

        Do action;
        CargoRack rack;
        Rigidbody body;
        int shelf;
        string prompt = "";
        bool canPull, canSwap;

        Do waiting;                     // for the player's hands, which move later in the same frame
        int waitUntil;
        bool swallowed;
        CargoRack rolling;              // the one in the player's hands
        bool pulling;
        bool atDoor;                    // it stopped at the door, and goes on with the next push
        Rigidbody leaving;              // just taken, still between the shelves
        CargoRack leavingFrom;
        string message;
        float messageUntil;

        public IReadOnlyList<CargoRack> Racks { get { return racks; } }
        public IReadOnlyList<Lane> Lanes { get { return lanes; } }
        public float Left { get; private set; }
        public float Right { get; private set; }
        // In CTBs of size 1U: what the cargo in the container takes, and what NASA would count for that many racks.
        public float Used { get; private set; }
        public int Room { get { return Places * RatedUnits; } }
        // 0 = the same on both sides, 1 = everything on one side. For the score.
        public float Tilt { get { return Left + Right > 0f ? Mathf.Abs(Left - Right) / (Left + Right) : 0f; } }

        void Awake() { Instance = this; hasBay = false; pushed = null; }

        void Start()
        {
            grid = FindFirstObjectByType<GridContainer>();
            if (grid == null)
            {
                Tell("Rolling racks: the cargo container's CargoGrid wasn't found.", 20f);
                Debug.LogError(message);
                return;
            }
            if (oldRacks != null) oldRacks.SetActive(false);
            inspector = FindFirstObjectByType<ItemInspector>();
            if (DeliveryManager.Instance != null) focus = DeliveryManager.Instance.GetComponent<ComputerFocus>();

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            look = new RackLook(cube.GetComponent<MeshRenderer>().sharedMaterial, font);
            cube.SetActive(false);
            Destroy(cube);
            look.Ground(grid.transform);
            if (GolfRobot.StartUp(this, font)) look.Runners(grid.transform);
            scale = look.Balance(grid.transform);
            ghost = look.Ghost(transform);

            TextAsset catalog = Catalog();
            if (catalog != null) counts = new ManifestCounts(catalog, grid);
            feed = FindFirstObjectByType<CargoStatsFeed>();
            if (feed != null && counts != null) feed.readFromScene = false;        // that one counts the old shelves

            ManifestCounts.OnRack = IsOnRack;
            for (int i = 0; i < 2; i++) NewRack(i);
            ready = true;
            Count();
            Debug.Log("Loading: rolling racks version " + Version + " are running.");
        }

        static TextAsset Catalog()
        {
            ManifestTablet tablet = FindFirstObjectByType<ManifestTablet>(FindObjectsInactive.Include);
            SupplyShop shop = FindFirstObjectByType<SupplyShop>(FindObjectsInactive.Include);
            return tablet != null && tablet.catalog != null ? tablet.catalog : shop != null ? shop.catalog : null;
        }

        // LLASO > Transform to Play Mode: the rails, two empty racks, the scale, and the numbers of an empty container.
        public void ShowInScene(PlayLook show)
        {
            GridContainer at = FindFirstObjectByType<GridContainer>();
            if (at == null) return;
            show.Hide(oldRacks);
            RackLook made = new RackLook(show.Plain, font);
            show.After(made.Remove);
            Transform place = show.Copy(at.transform);
            made.Ground(place);
            if (GolfRobot.ShowInScene(show, at.transform, font)) made.Runners(place);
            Weigh(made.Balance(place), 0f, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                Transform r = show.Group("Rolling Rack");
                r.SetPositionAndRotation(at.transform.TransformPoint(Rails.Place(i, null, 0f)), TurnIn(at.transform));
                made.Rack(r, RackKind.All[RackKind.Order[i]]).straps.SetActive(false);
            }
            TextAsset catalog = Catalog();
            if (catalog == null || FindFirstObjectByType<CargoStatsFeed>() == null) return;
            ManifestCounts empty = new ManifestCounts(catalog, at);
            empty.Refresh();
            TellScreens(empty, 0);
            show.After(CargoStats.ResetAll);
        }

        static Quaternion TurnIn(Transform container) { return container.rotation * Quaternion.Euler(0f, 90f, 0f); }

        void OnDisable() { LetGoOfRack(false); Slim(false); if (swallowed) GiveBackE(); if (ghost != null && ghost.root != null) ghost.Hide(); }

        void OnDestroy()
        {
            if (look != null) look.Remove();
            if (Instance != this) return;
            Instance = null;
            ManifestCounts.OnRack = null;
        }

        static bool IsOnRack(SupplyItem item)
        {
            Transform t = item.Carrier != null ? item.Carrier.transform : item.transform;
            return t.parent != null && t.parent.GetComponent<CargoRack>() != null;
        }

        // ---------------------------------------------------------------- racks

        // Bob gets an open platform, because only that holds a spacesuit. The others get the kind that there is the least of.
        int NextKind(int spot)
        {
            if (spot >= BaySpot) return RackKind.Platform;
            int best = RackKind.Order[0], least = int.MaxValue;
            foreach (int kind in RackKind.Order)
            {
                int n = racks.FindAll(r => r.KindNumber == kind && r.Spot != BaySpot).Count;
                if (n >= least) continue;
                least = n;
                best = kind;
            }
            return best;
        }

        // Only an empty one next to the ramp can change.
        bool CanSwap(CargoRack r)
        {
            return r != null && r.Count == 0 && r.Spot >= 0 && r.Spot < BaySpot && r.At <= 0f && !r.Carried && r != gliding && r != pushed && r != rolling;
        }

        // The player wants another kind.
        public bool Swap(CargoRack r)
        {
            if (!CanSwap(r)) return false;
            if (r == leavingFrom) StopLeaving();            // the box that was taken off last still lies close to it
            int spot = r.Spot, kind = (r.KindNumber + 1) % RackKind.All.Length;
            Drop(r);
            rack = NewRack(spot, kind);
            return true;
        }

        CargoRack NewRack(int spot, int kind = -1)
        {
            CargoRack r = CargoRack.Create(look, transform, kind >= 0 ? kind : NextKind(spot));
            r.Spot = spot;
            racks.Add(r);
            Stand(r);
            return r;
        }

        void Stand(CargoRack r)
        {
            if (r.Spot == Loose) return;                    // it stays where the player left it
            if (r.Spot == BaySpot) { r.transform.SetPositionAndRotation(bayAt, bayTurn); return; }
            r.transform.SetPositionAndRotation(grid.transform.TransformPoint(Rails.Place(r.Spot, r.Lane, r.At)), TurnIn(grid.transform) * Quaternion.Euler(0f, 180f * Turned(r), 0f));
        }

        // How far away the rack is that the player looks at. Infinite when it is none.
        public float Distance(Ray view)
        {
            float nearest = float.PositiveInfinity;
            foreach (CargoRack r in racks)
            {
                if (r.Carried) continue;
                float d;
                int s;
                Rigidbody b;
                if (r.Hit(view, out d, out s, out b) && d <= reach) nearest = Mathf.Min(nearest, d);
            }
            return nearest;
        }

        CargoRack AtSpot(int spot) { return racks.Find(r => r.Spot == spot); }

        static bool IsParked(CargoRack r) { return r.Lane != null && r.Spot < 0; }

        // An empty one comes back as soon as the last one has its place, as long as there is room for it in the container.
        // It waits while the player, a robot or another rack is in its place, and comes when that is gone.
        void Refill()
        {
            for (int i = 0; i < 2; i++)
                if (AtSpot(i) == null && !kept[i] && MoreRacks && SpotClear(i)) NewRack(i);
        }

        bool SpotClear(int spot)
        {
            Vector3 at;
            Quaternion turn;
            PlaceOf(spot, out at, out turn);
            Camera cam = View();
            if (cam != null && Mathf.Abs(cam.transform.position.y - at.y) < 3f && Gap(at, turn, cam.transform.position) < 0.35f) return false;
            foreach (CargoRack r in racks) if (!IsParked(r) && Flat(r.transform.position - at) < CargoRack.Depth) return false;
            foreach (Collider c in Physics.OverlapBox(at + Vector3.up * 0.95f, new Vector3(CargoRack.Width * 0.5f, 0.8f, CargoRack.Depth * 0.5f), turn))
                if (!c.isTrigger && c.GetComponentInParent<CharacterController>() != null) return false;
            return true;
        }

        // The best row on that side: one where nothing that is needed earlier gets stuck. Null when both are full.
        public Lane Choose(CargoRack r, int side, out bool stuck)
        {
            Lane best = null;
            int bestFirst = 0;
            stuck = false;
            foreach (Lane l in lanes)
            {
                if (l.side != side || l.Full) continue;
                if (r.Count == 0) return l;                 // the back row first, so there is a lot of room to walk in and fill it
                int first = l.FirstDay;
                bool blocks = r.FirstDay > 0 && first > 0 && first < r.FirstDay;
                if (best != null && (blocks && !stuck || (blocks == stuck && !Closer(first, bestFirst)))) continue;
                best = l;
                bestFirst = first;
                stuck = blocks;
            }
            return best;
        }

        // The row that already goes to the lowest day fits best, an empty one is kept for later.
        static bool Closer(int first, int than) { return first > 0 && (than == 0 || first < than); }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (!ready) return;
            LetGo();
            InTheRows();
            if (Time.time >= nextCount) Count();
            Glide();
            LeaveItToGolf();
            RollByThemselves();
            Refill();
            RefillBay();
            if (waiting != Do.Nothing) return;
            if (pushed != null)
            {
                Pushing();
                return;
            }
            if (rolling != null)
            {
                bool held = pulling ? PullHeld() : UseHeld();
                if (held && CanUse()) { Roll(rolling); return; }
                rolling.Speed = 0f;
                if (!pulling) OnlyATap(rolling);
                rolling = null;
                atDoor = false;
                message = null;
            }
            if (Locking()) return;
            LookAround();
            if (action != Do.Nothing && UsePressed()) Act();
            else if (canPull && PullPressed()) Grab(true);
            else if (canFree && PullPressed()) GrabFree(rack);
            else if (canSwap && PullPressed()) Swap(rack);
        }

        bool CanUse()
        {
            return (CartStation.Instance == null || CartStation.Instance.Pushed == null) && View() != null && (focus == null || !focus.InUse) && RobotControlHub.Controlled == null && !AIHelper.IsChatOpen &&
                   (PackingStation.Instance == null || !PackingStation.Instance.IsOpen);
        }

        void LookAround()
        {
            action = Do.Nothing;
            rack = null;
            body = null;
            canPull = canFree = canSwap = false;
            prompt = "";
            ghost.Hide();
            if (!CanUse()) return;
            Camera cam = View();
            Ray view = new Ray(cam.transform.position, cam.transform.forward);

            float distance = Mathf.Min(reach, CartStation.Distance(view));
            foreach (CargoRack r in racks)
            {
                float d;
                int s;
                Rigidbody b;
                if (r.Carried || !r.Hit(view, out d, out s, out b) || d > distance) continue;
                distance = d;
                rack = r;
                shelf = s;
                body = b;
            }
            if (rack == null) return;

            ItemInfo held = inspector != null ? inspector.heldItem : null;
            if (byThemselves.Contains(rack)) { body = held != null ? held.GetComponent<Rigidbody>() : null; action = Do.Explain; prompt = GolfWorks ? "Golf takes care of this one." : "This one rolls in by itself."; return; }
            if (rack == golfHas) { action = Do.Explain; prompt = "Golf has this one."; return; }
            if (held != null) { WithBox(held.GetComponent<Rigidbody>()); return; }
            if ((rack.At <= 0f || IsParked(rack)) && rack.InFront(view.origin)) rack.Open(shelf, 0.6f);

            // Something loose in front of it: E picks that up.
            RaycastHit near;
            if (Physics.Raycast(view, out near, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                near.transform.GetComponentInParent<ItemInfo>() != null) { rack = null; return; }

            bool filling = rack.At <= 0f || IsParked(rack);
            canPull = rack.At > 0f && (!IsParked(rack) || rack.Lane.racks[rack.Lane.racks.Count - 1] == rack);
            if (filling && body != null && rack.InFront(view.origin) && !TooHeavy.Is(body))
            {
                action = Do.Take;
                prompt = "Take off the " + CargoRack.NameOf(body);
                return;
            }
            if (IsParked(rack))
            {
                action = rack.Locked ? Do.Explain : Do.Lock;
                prompt = !rack.Locked ? canPull ? "Hold to lock it, or hold R to pull it out" : "Hold to lock it" : canPull ? "Put CTBs in it, or hold R to unlock it and pull it out" : "Put CTBs in it. Another rack stands in front of it.";
                return;
            }
            if (rack.Count == 0 && rack.Spot == BaySpot) { action = Do.Explain; prompt = "Bob's rack is empty."; return; }
            if (rack.Spot >= BaySpot)
            {
                action = Do.Roll;
                prompt = "Roll the rack, " + rack.Load.ToString("0") + " kg";
                return;
            }
            canFree = hasBay && rack.At <= 0f && rack.Count > 0;
            canSwap = CanSwap(rack);
            action = Do.Push;
            if (rack.At >= Rails.ToDoor && rack.At < Rails.ToCommit && TooMuch(rack)) { action = Do.Explain; prompt = Heavy(rack); return; }
            if (rack.At < Rails.ToDoor) { prompt = canSwap ? "Fill it, hold E to roll it in empty, or press R for another kind" : canFree ? "Hold E to roll it to the door, press R to roll it away" : "Hold E to roll it to the door"; return; }
            if (rack.Lane == null || rack.At < Rails.ToCommit)
            {
                int side = SideOf(view, rack);
                bool stuck;
                Lane lane = Choose(rack, side, out stuck);
                string name = side > 0 ? "right" : "left";
                if (lane == null) { action = Do.Explain; prompt = "The " + name + " side is full." + (EmptyInFront(side) ? " Hold R at an empty rack there to pull it out." : ""); return; }
                prompt = "Hold E to roll it in, to the " + name + (stuck ? ". Day " + lane.FirstDay + " gets stuck behind it!" : "");
                Vector3 to = Rails.Place(rack.Spot, lane, Rails.Length(lane, lane.racks.Count));
                ghost.Show(grid.transform, new Bounds(to + Vector3.up * CargoRack.Height * 0.5f, new Vector3(CargoRack.Depth, CargoRack.Height, CargoRack.Width)));
            }
            else prompt = "Hold E to push, hold R to pull";
        }

        void WithBox(Rigidbody held)
        {
            if (held == null || (held.GetComponent<CtbBag>() == null && held.GetComponent<SupplyItem>() == null)) return;
            body = held;
            action = Do.Explain;
            if (TooHeavy.Is(held)) { prompt = TooHeavy.Words; return; }
            bool inside = IsParked(rack);
            if (rack.At > 0f && !inside) { prompt = "This rack is strapped. Roll it in first, or back to the ramp."; return; }
            if (inside && InTheContainer(null) + held.mass > cargoLimit) { prompt = "Too heavy for the container. It carries " + cargoLimit.ToString("0") + " kg."; return; }
            List<Boxed> places;
            bool fold;
            Fit fit = rack.Closest(held, ref shelf, out places, out fold);
            if (rack.InFront(View().transform.position)) rack.Open(shelf, 0.6f);
            if (fit != Fit.Yes) { prompt = Why(fit); return; }
            action = Do.Put;
            SupplyItem supply = held.GetComponent<SupplyItem>();
            bool cold = supply != null && supply.Supply != null && supply.Supply.powerW > 0f && !rack.Kind.power;
            prompt = cold ? "Put it on the rack. Only an EXPRESS rack has power for it!" : "Put it on the rack" + (inside ? StuckWith(rack, held) : "");
            ghost.Show(rack.transform, rack.Outline(fold ? 0 : shelf, places[places.Count - 1]));
        }

        public static string Why(Fit fit)
        {
            switch (fit)
            {
                case Fit.NotSorted: return "Alpha hasn't checked this one yet.";
                case Fit.NeedsCtb: return "This has to go in a CTB first.";
                case Fit.NotInspected: return "Bravo hasn't checked this CTB yet.";
                case Fit.NoRoom: return "No room for it on this rack.";
                case Fit.SmallLocker: return "Too big for the lockers of this rack.";
                case Fit.NeedsPlatform: return "Too tall for lockers. It needs a stowage platform.";
                case Fit.TooHeavy: return "Too heavy. A rack holds " + CargoRack.Limit.ToString("0") + " kg.";
                case Fit.TooBig: return "This doesn't fit on a rack.";
            }
            return "";
        }

        // The half of the rack the player looks at. Right is right as seen from the hall.
        int SideOf(Ray view, CargoRack r)
        {
            Vector3 from = grid.transform.InverseTransformPoint(view.origin), along = grid.transform.InverseTransformDirection(view.direction);
            float middle = grid.transform.InverseTransformPoint(r.transform.position).x;
            float far = Mathf.Abs(along.x) > 0.05f ? (middle - from.x) / along.x : 0f;
            return from.z + along.z * Mathf.Max(0f, far) >= 0f ? 1 : -1;
        }

        // ---------------------------------------------------------------- E

        void Act()
        {
            SwallowIfOurs();
            switch (action)
            {
                case Do.Take:                               // from here the player's own hands pick it up, with this same E
                    rack.Take(body);
                    rack.OpenUp(true);
                    rack.LetPass(body, true);
                    if (IsParked(rack)) PassAll(body);
                    else
                    {
                        leaving = body;
                        leavingFrom = rack;
                    }
                    Physics.SyncTransforms();
                    Wait(Do.Take, 0);
                    break;
                case Do.Put:                                // the hands let go with this same E, then it is ours
                    Wait(Do.Put, 2);
                    break;
                case Do.Push:
                    Grab(false);
                    break;
                case Do.Roll:
                    GrabFree(rack);
                    break;
                case Do.Lock:
                    locking = rack;
                    lockFor = 0f;
                    break;
            }
        }

        // With an explanation the box stays in the player's hands, and pushing isn't picking up.
        void SwallowIfOurs()
        {
            if (action != Do.Explain && action != Do.Push && action != Do.Roll && action != Do.Lock) return;
            AIHelper.IsChatOpen = true;                     // one frame. FirstPersonPickup doesn't listen while the chat is open
            swallowed = true;
        }

        void GiveBackE()
        {
            swallowed = false;
            AIHelper.IsChatOpen = false;
        }

        void Wait(Do what, int frames)
        {
            waiting = what;
            waitUntil = Time.frameCount + frames;
        }

        void LateUpdate()
        {
            if (swallowed) GiveBackE();
            if (pushed != null) RollFree();
            if (waiting == Do.Nothing) return;
            if (body != null && rack != null)
            {
                bool held = !body.useGravity;
                if (waiting == Do.Take)
                {
                    rack.OpenUp(false);
                    if (held)
                    {
                        if (IsParked(rack)) TakenInside(rack, body);
                        AIHelper.Report("Took the " + CargoRack.NameOf(body) + " off a rack" + (IsParked(rack) ? " in the container" : ""));
                    }
                    else { rack.LetPass(body, false); leaving = null; rack.Put(body, shelf); }      // the hands couldn't reach it
                }
                else
                {
                    if (held && Time.frameCount < waitUntil) return;
                    if (!held && rack.Put(body, shelf))
                    {
                        AIHelper.Report("Put the " + CargoRack.NameOf(body) + " on a rolling rack" + (IsParked(rack) ? " in the container" : ""));
                        if (IsParked(rack)) FilledInside(rack);
                    }
                }
            }
            waiting = Do.Nothing;
            action = Do.Nothing;
        }

        // The shelves are solid again for a box once it is out.
        void LetGo()
        {
            if (leavingFrom == null) return;
            if (leaving != null && leaving.transform.parent != leavingFrom.transform)
            {
                // Still between the shelves? Next to the rack, behind it or in front of it, it is out.
                Vector3 p = leavingFrom.transform.InverseTransformPoint(leaving.worldCenterOfMass), half = leaving.GetComponent<Collider>().bounds.extents;
                float around = Mathf.Max(half.x, half.z) + 0.05f;
                if (Mathf.Abs(p.z) < CargoRack.Depth * 0.5f + around && Mathf.Abs(p.x) < CargoRack.Width * 0.5f + around && p.y < CargoRack.Height + half.y) return;
            }
            StopLeaving();
        }

        void StopLeaving()
        {
            if (leavingFrom != null && leaving != null) leavingFrom.LetPass(leaving, false);
            leavingFrom = null;
            leaving = null;
        }

        // ---------------------------------------------------------------- rolling

        void Grab(bool pull)
        {
            rolling = rack;
            pulling = pull;
            unlocking = null;
            if (!pull) comesOut = null;
            atDoor = false;
            ghost.Hide();
        }

        void Roll(CargoRack r)
        {
            action = Do.Nothing;
            Camera cam = View();
            if (Away(r, cam.transform.position) > pushReach) { r.Speed = 0f; Tell("Stay close to the rack.", 0.3f); return; }
            if (atDoor) return;
            if (pulling) { PullOut(r); return; }

            if (r.At >= Rails.ToDoor && r.At < Rails.ToCommit)
            {
                bool stuck;
                Lane lane = Choose(r, SideOf(new Ray(cam.transform.position, cam.transform.forward), r), out stuck);
                if (lane == null) { r.Speed = 0f; return; }
                if (TooMuch(r)) { r.Speed = 0f; Tell(Heavy(r), 0.3f); return; }
                r.Lane = lane;                              // it can still change its mind until the rack is in the door
            }
            float goal = r.At < Rails.ToDoor ? Rails.ToDoor : Rails.Length(r.Lane, r.Lane.racks.Count);
            if (!Move(r, goal, 1f)) return;
            if (goal == Rails.ToDoor) { atDoor = true; return; }           // the next push says left or right
            Stored(r);
            rolling = null;
            AIHelper.Report("Rolled a rack into the " + (r.Lane.side > 0 ? "right" : "left") + " side of the container (" + r.Load.ToString("0") + " kg)");
            Park(r);
        }

        const float UnlockTime = 1f;                            // seconds of R until the bolts of a locked rack come up
        CargoRack unlocking;
        float unlockFor;

        void PullOut(CargoRack r)
        {
            comesOut = r;
            if (IsParked(r))
            {
                CargoRack other = racks.Find(o => o != r && o.At > 0f && !IsParked(o) && (o.Spot >= 0 || byThemselves.Contains(o)));
                if (other != null || byThemselves.Count > 0) { Tell("Another rack is on its way in. Wait for it.", 0.3f); return; }
                int spot = FreeSpot();
                if (spot < 0) { Tell("Both loading spots are in use.", 0.3f); return; }
                if (r.Locked)                                   // the bolts first
                {
                    unlockFor = unlocking == r ? unlockFor + Time.deltaTime : 0f;
                    unlocking = r;
                    Tell("Unlocking it...", 0.3f);
                    if (unlockFor < UnlockTime) return;
                    unlocking = null;
                    r.Locked = false;
                    AIHelper.Report("Unlocked a rack in the container");
                }
                if (AtSpot(spot) != null) Drop(AtSpot(spot));
                r.Lane.racks.Remove(r);
                r.Locked = false;
                r.Spot = spot;
                quietSince = Time.time;
            }
            if (!Move(r, 0f, -1f)) return;
            r.Lane = null;
            r.Speed = 0f;
            r.Strap(false);
            rolling = null;
            Count();
        }

        // With this one the container would weigh more than it may. That takes a lot more than the manifest asks for.
        public bool TooMuch(CargoRack r) { return r.Count > 0 && InTheContainer(r) + r.Load > cargoLimit; }

        string Heavy(CargoRack r) { return "Too heavy for the container: " + (InTheContainer(r) + r.Load).ToString("0") + " of " + cargoLimit.ToString("0") + " kg."; }

        // kg on the racks that are in, or that are on their way through the door.
        float InTheContainer(CargoRack without)
        {
            float all = 0f;
            foreach (CargoRack r in racks) if (r != without && (IsParked(r) || (r.Lane != null && r.At >= Rails.ToCommit))) all += r.Load;
            return all;
        }

        // A spot with nothing on it, or with an empty rack that can go.
        int FreeSpot()
        {
            for (int i = 0; i < 2; i++) if (AtSpot(i) == null && !kept[i]) return i;           // Echo comes with one to a kept place
            for (int i = 0; i < 2; i++) if (AtSpot(i) != null && AtSpot(i).Count == 0 && !kept[i]) return i;
            return -1;
        }

        void Drop(CargoRack empty)
        {
            racks.Remove(empty);
            Destroy(empty.gameObject);
        }

        // One step along the rails. True when it is there.
        bool Move(CargoRack r, float goal, float way)
        {
            float top = Mathf.Lerp(Mathf.Lerp(emptySpeed, fullSpeed, r.Felt / CargoRack.Limit), emptySpeed * CtbUpgrades.Quick, r.Lifted);
            r.Speed = Mathf.MoveTowards(r.Speed, top, Time.deltaTime * 2f);
            float next = Mathf.MoveTowards(r.At, goal, r.Speed * Time.deltaTime);
            string why = BecauseOfGolf(r, next) ?? InTheWay(r, Rails.Place(r.Spot, r.Lane, next));
            if (why != null) { r.Speed = 0f; stopped = why; Tell(why, 0.3f); return false; }
            bool there = Mathf.Abs(next - goal) < 0.0001f;
            r.At = there ? goal : next;
            r.Strap(r.At > 0f);
            Stand(r);
            return there;
        }

        // What the rack would bump into there. Things it already touches don't count, or it could never get away from them.
        string InTheWay(CargoRack r, Vector3 to)
        {
            Vector3 from = grid.transform.InverseTransformPoint(r.transform.position);
            foreach (CargoRack o in racks)
                if (o != r && Closes(from, to, grid.transform.InverseTransformPoint(o.transform.position), CargoRack.Depth, CargoRack.Width)) return "Another rack is in the way.";
            Camera cam = View();
            bool turns = Turns(r);                                  // its corners need more room then
            if (cam != null && Closes(from, to, grid.transform.InverseTransformPoint(cam.transform.position), turns ? TurnRoom : CargoRack.Depth * 0.5f + 0.24f, turns ? TurnRoom : CargoRack.Width * 0.5f + 0.24f))
                return "You are in the way. Step aside.";
            Vector3 middle = grid.transform.TransformPoint(to + Vector3.up * (CargoRack.Height * 0.5f + 0.06f));
            foreach (Collider c in Physics.OverlapBox(middle, new Vector3(CargoRack.Width * 0.5f, CargoRack.Height * 0.5f - 0.08f, CargoRack.Depth * 0.5f), r.transform.rotation))
            {
                bool box = c.GetComponentInParent<ItemInfo>() != null;
                CharacterController robot = box ? null : c.GetComponentInParent<CharacterController>();
                if (!box && (robot == null || (cam != null && cam.transform.IsChildOf(robot.transform)))) continue;
                Vector3 at = grid.transform.InverseTransformPoint(c.bounds.center);
                Vector3 before = at - from, after = at - to;
                before.y = after.y = 0f;
                if (after.sqrMagnitude < before.sqrMagnitude && box) Aside(c.attachedRigidbody, at);
                if (after.sqrMagnitude < before.sqrMagnitude) return box ? "A box is in the way." : "A robot is in the way.";
            }
            return null;
        }

        static bool Closes(Vector3 from, Vector3 to, Vector3 at, float x, float z)
        {
            const float touch = 0.002f;
            if (Mathf.Abs(to.x - at.x) >= x - touch || Mathf.Abs(to.z - at.z) >= z - touch) return false;
            Vector3 before = at - from, after = at - to;
            before.y = after.y = 0f;
            return after.sqrMagnitude < before.sqrMagnitude;
        }

        // How far the player is from the side of the rack.
        static float Away(CargoRack r, Vector3 eye)
        {
            Vector3 p = r.transform.InverseTransformPoint(eye);
            float x = Mathf.Max(0f, Mathf.Abs(p.x) - CargoRack.Width * 0.5f), z = Mathf.Max(0f, Mathf.Abs(p.z) - CargoRack.Depth * 0.5f);
            return Mathf.Sqrt(x * x + z * z);
        }

        // ---------------------------------------------------------------- saved games (LLASO_Save)

        public bool Ready { get { return ready; } }
        public int Loaded { get { return counts != null ? counts.Loaded : 0; } }
        public int BonusLoaded { get { return counts != null ? counts.Bonus : 0; } }       // the ones that Alpha fixed
        public int InspectedLoaded { get { return counts != null ? counts.Inspected : 0; } }        // the points in CTBs that Bravo inspected
        public int Needed { get { return counts != null ? counts.Needed : 0; } }

        public void Write(Mission m, System.Func<SupplyItem, int> number, List<CtbBag> ctbs)
        {
            var order = new List<CargoRack>();                      // the ones in the container first, from the far end to the door
            foreach (Lane l in lanes) order.AddRange(l.racks);
            foreach (CargoRack r in racks) if (!order.Contains(r)) order.Add(r);
            foreach (CargoRack r in order)
            {
                RackState state = r.Write(number, ctbs);
                state.lane = System.Array.IndexOf(lanes, r.Lane);
                state.rollsIn = byThemselves.Contains(r);
                if (r == tidying) { state.spot = -1; state.unlocked = true; }       // as if it stands in its row already
                m.racks.Add(state);
            }
        }

        public void Clear()
        {
            waiting = action = Do.Nothing;
            rack = rolling = leavingFrom = pushed = gliding = null;
            body = leaving = null;
            atDoor = canPull = canFree = canSwap = false;
            message = null;
            ghost.Hide();
            ForgetEcho();
            ForgetGolf();
            ForgetInside();
            foreach (Lane l in lanes) l.racks.Clear();
            foreach (CargoRack r in racks)
            {
                r.gameObject.SetActive(false);
                Destroy(r.gameObject);
            }
            racks.Clear();
        }

        // After Clear. Empty racks come by themselves.
        public void Read(Mission m, List<SupplyItem> items, List<CtbBag> ctbs)
        {
            foreach (RackState state in m.racks)
            {
                Lane lane = state.lane >= 0 && state.lane < lanes.Length ? lanes[state.lane] : null;
                bool parked = state.spot < 0;
                if (state.spot == BaySpot || state.spot == Loose)
                {
                    CargoRack free = NewRack(state.spot == BaySpot && hasBay && AtSpot(BaySpot) == null ? BaySpot : Loose, RackKind.Known(state.kind));
                    if (free.Spot == Loose) free.transform.SetPositionAndRotation(state.stood, state.turned);
                    free.Read(state, items, ctbs);
                    if (state.onEcho != 0 && Robots.RackRobot.Instance != null) Robots.RackRobot.Instance.TakeBack(free, state.onEcho, state.turnedOnEcho);
                    continue;
                }
                if (parked ? lane == null || lane.racks.Count >= Rails.PerLane : state.spot > 1 || AtSpot(state.spot) != null) { lane = null; parked = false; }
                int spot = parked ? -1 : state.spot >= 0 && state.spot < 2 && AtSpot(state.spot) == null ? state.spot : FreeSpot();
                if (!parked && (spot < 0 || AtSpot(spot) != null)) continue;
                CargoRack r = NewRack(spot, RackKind.Known(state.kind));
                r.Lane = lane;
                r.At = parked ? Rails.Length(lane, lane.racks.Count) : lane != null || state.at <= Rails.ToCommit ? Mathf.Max(0f, state.at) : 0f;
                if (parked) { lane.racks.Add(r); r.Locked = !state.unlocked; }      // racks from before there were bolts are locked
                Stand(r);
                Physics.SyncTransforms();
                r.Read(state, items, ctbs);
                r.Strap(r.At > 0f);
                if (!parked && state.rollsIn) RollIn(r);
            }
            Refill();
            done = true;                                            // or it would cheer again
            Count();
            message = null;
        }

        // ---------------------------------------------------------------- counting

        void Count()
        {
            nextCount = Time.time + 0.5f;
            Left = Right = Used = 0f;
            int parked = 0;
            foreach (Lane l in lanes)
                foreach (CargoRack r in l.racks)
                {
                    if (l.side > 0) Right += r.Load; else Left += r.Load;
                    Used += r.Used;
                    parked++;
                }
            float tilt = Tilt;
            Weigh(scale, Left, Right, Used);
            if (counts == null) return;
            counts.Refresh();
            if (feed != null) TellScreens(counts, parked);
            bool all379 = counts.Needed > 0 && counts.Loaded >= counts.Needed;
            if (all379 && !done) Tell("Everything is loaded! " + (tilt > balanced ? "Now balance it." : Unlocked > 0 ? "Now lock the red racks." : "And balanced."), 8f);
            done = all379;
        }

        void Weigh(RackLook.Scale on, float left, float right, float used)
        {
            on.room.text = (IsFull ? "CONTAINER FULL" : "RACKS " + RacksIn + " / " + Places) + "     ROOM " + used.ToString("0") + " / " + Room + "     CARGO " + (left + right).ToString("0") + " / " + cargoLimit.ToString("0") + " kg";
            on.room.color = left + right > cargoLimit ? Red : IsFull ? Green : Color.white;
            float all = left + right, tilt = all > 0f ? Mathf.Abs(left - right) / all : 0f;
            on.left.text = "LEFT\n" + left.ToString("0") + " kg";
            on.right.text = "RIGHT\n" + right.ToString("0") + " kg";
            on.says.text = all <= 0f ? "EMPTY" : tilt <= balanced ? "BALANCED" : (tilt <= almost ? "A BIT " : "TOO ") + (left > right ? "HEAVY ON THE LEFT" : "HEAVY ON THE RIGHT");
            on.says.color = all <= 0f ? Color.white : tilt <= balanced ? Green : tilt <= almost ? Amber : Red;
            // Seen by the reader the heavy side goes down. The board looks the other way, so left is +x on it.
            on.beam.localRotation = Quaternion.Euler(0f, 0f, all > 0f ? Mathf.Clamp((right - left) / all, -1f, 1f) * 14f : 0f);
        }

        // The cargo screens in the hall.
        static void TellScreens(ManifestCounts counts, int parked)
        {
            var have = new Dictionary<CargoKind, int>();
            var need = new Dictionary<CargoKind, int>();
            foreach (ManifestDay d in counts.days)
                foreach (ManifestLine l in d.lines)
                {
                    CargoKind k = CargoKind.Of(l.supply);
                    int n;
                    need.TryGetValue(k, out n);
                    need[k] = n + l.Needed;
                    have.TryGetValue(k, out n);
                    have[k] = n + Mathf.Min(l.loaded, l.Needed);
                }
            CargoStats.ClearZones();
            foreach (KeyValuePair<CargoKind, int> k in need) CargoStats.SetZone(k.Key == CargoKind.Of("Water and Gas") ? "WATER AND GAS" : k.Key.name.ToUpper(), have[k.Key], k.Value);
            CargoStats.boxesTotal = CargoStats.unitsTotal = counts.Needed;
            CargoStats.boxesStored = CargoStats.unitsStored = counts.Loaded;
            CargoStats.emergencyLeft = 0;
            CargoStats.hasData = true;
            CargoStats.day = counts.DayToLoad > 0 ? counts.DayToLoad : 1;
            CargoStats.totalDays = MissionDays.Count;
            CargoStats.lastItem = parked == 0 ? "" : parked + (parked == 1 ? " RACK LOADED" : " RACKS LOADED");
            CargoStats.status = counts.Loaded >= counts.Needed ? "FULLY LOADED" : counts.Loaded == 0 ? "READY TO LOAD" : "LOADING";
            CargoStats.Notify();
        }

        // ---------------------------------------------------------------- keys and view

        // The same way FirstPersonPickup hears it, so both always act in the same frame.
        static bool UsePressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.eKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame);
        }

        static bool UseHeld()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.eKey.isPressed) || (p != null && p.buttonEast.isPressed);
        }

        static bool PullPressed()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.rKey.wasPressedThisFrame) || (p != null && p.dpad.down.wasPressedThisFrame);
        }

        static bool PullHeld()
        {
            Keyboard k = Keyboard.current;
            Gamepad p = Gamepad.current;
            return (k != null && k.rKey.isPressed) || (p != null && p.dpad.down.isPressed);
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
            Green = new Color(0.04f, 0.84f, 0f), Amber = new Color(1f, 0.69f, 0.08f, 0.95f), Red = new Color(1f, 0.35f, 0.3f), Track = new Color(0.23f, 0.2f, 0.32f);
        static GUIStyle style;

        void Tell(string text, float seconds)
        {
            if (farAway) return;                                    // about a rack that rolls by itself, and the player isn't there
            message = text;
            messageUntil = Time.unscaledTime + seconds;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            bool telling = message != null && Time.unscaledTime < messageUntil;
            if (Carts.CartStation.AtScreen)
            {
                if (telling) Carts.CartStation.Small(message);
                return;
            }
            CargoRack shown = pushed != null ? pushed : rolling != null ? rolling : action != Do.Nothing ? rack : null;
            if (!telling && shown == null) return;

            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f)), y = Screen.height * 0.72f, h = size * 2.1f;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bool key = !telling && action != Do.Explain;
            string words = telling ? message : locking != null ? "Locking... " + Mathf.RoundToInt(Mathf.Clamp01(lockFor / LockTime) * 100f) + "%" : pushed != null ? (dock < 0 ? "Let go" : dock < BaySpot ? "Roll it onto the rails" : "Put it back under Bob") : rolling != null ? "" : prompt;
            if (words != "")
            {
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
                    GUI.Label(c, "E", style);
                }
                style.normal.textColor = Color.white;
                GUI.Label(new Rect(panel.xMax - pad - text - 4f, panel.y, text + 4f, h), label, style);
            }
            if (shown != null) DrawRack(shown, y + h + size * 0.45f, size);
        }

        // The rack's days on the left, its weight on the right.
        void DrawRack(CargoRack r, float y, float size)
        {
            float w = size * 17f, h = size * 2.1f, half = w / 2f, pad = size * 0.5f;
            Rect panel = new Rect((Screen.width - w) / 2f, y, w, h);
            Fill(panel, Dark);
            style.normal.textColor = Color.white;
            style.fontSize = Mathf.RoundToInt(size * 0.72f);
            GUI.Label(new Rect(panel.x, y, half, h), new GUIContent(r.Count == 0 ? r.Kind.name : r.Days != "" ? r.Days : "WATER AND GEAR"), style);
            style.fontSize = Mathf.RoundToInt(size * 0.62f);
            Rect right = new Rect(panel.x + half + pad * 0.5f, y, half - pad * 1.5f, h);
            GUI.Label(new Rect(right.x, y + h * 0.06f, right.width, h * 0.5f), new GUIContent(r.Load.ToString("0") + " / " + CargoRack.Limit.ToString("0") + " kg     " + r.Used.ToString("0") + " / " + CargoRack.Units + " CTB"), style);
            Rect bar = new Rect(right.x, y + h * 0.62f, right.width, h * 0.2f);
            Fill(bar, Track);
            Fill(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(r.Load / CargoRack.Limit), bar.height), Green);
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
