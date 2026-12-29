using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Manifest;
using LLASO.OpenArea;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.PlayMode;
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
    //   hold R on a rack in the container                    pull it back out
    // Only what stands on a rack in the container counts as loaded.
    // Echo can bring racks too, and the rails pull those in by themselves (LoadingStation.Echo.cs).
    // One more rack stands under Bob, who puts the heavy things on it. That one rolls freely over the floor (LoadingStation.Pushing.cs).
    [DefaultExecutionOrder(-190)]       // right after PackingStation, and before FirstPersonPickup
    public partial class LoadingStation : MonoBehaviour, IPlayModeLook
    {
        public static LoadingStation Instance { get; private set; }

        public const int Version = 5;

        [Header("LOADING VERSION 5 (December 29, 2026). Filled in by LLASO > Build Rolling Racks.")]
        public TMP_FontAsset font;
        [Tooltip("The team's old shelves in the container. They are switched off, not deleted.")]
        public GameObject oldRacks;

        [Header("Using it")]
        public float reach = 2.6f;
        [Tooltip("How far the player can be from a rack to push or pull it.")]
        public float pushReach = 1.7f;
        public float emptySpeed = 1.5f, fullSpeed = 0.9f;             // metres a second

        [Header("Balance (difference between left and right, as a part of everything loaded)")]
        public float balanced = 0.05f;
        public float almost = 0.15f;

        enum Do { Nothing, Explain, Put, Take, Push, Roll }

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
        bool canPull;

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
            Weigh(made.Balance(place), 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                Transform r = show.Group("Rolling Rack");
                r.SetPositionAndRotation(at.transform.TransformPoint(Rails.Place(i, null, 0f)), TurnIn(at.transform));
                made.Rack(r).straps.SetActive(false);
            }
            TextAsset catalog = Catalog();
            if (catalog == null || FindFirstObjectByType<CargoStatsFeed>() == null) return;
            ManifestCounts empty = new ManifestCounts(catalog, at);
            empty.Refresh();
            TellScreens(empty, 0);
            show.After(CargoStats.ResetAll);
        }

        static Quaternion TurnIn(Transform container) { return container.rotation * Quaternion.Euler(0f, 90f, 0f); }

        void OnDisable() { LetGoOfRack(false); if (swallowed) GiveBackE(); if (ghost != null && ghost.root != null) ghost.Hide(); }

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

        CargoRack NewRack(int spot)
        {
            CargoRack r = CargoRack.Create(look, transform);
            r.Spot = spot;
            racks.Add(r);
            Stand(r);
            return r;
        }

        void Stand(CargoRack r)
        {
            if (r.Spot == Loose) return;                    // it stays where the player left it
            if (r.Spot == BaySpot) { r.transform.SetPositionAndRotation(bayAt, bayTurn); return; }
            r.transform.SetPositionAndRotation(grid.transform.TransformPoint(Rails.Place(r.Spot, r.Lane, r.At)), TurnIn(grid.transform));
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
        void Refill()
        {
            for (int i = 0; i < 2; i++)
                if (AtSpot(i) == null && !kept[i] && MoreRacks) NewRack(i);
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
            if (Time.time >= nextCount) Count();
            Glide();
            RollByThemselves();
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
                rolling = null;
                atDoor = false;
                message = null;
            }
            LookAround();
            if (action != Do.Nothing && UsePressed()) Act();
            else if (canPull && PullPressed()) Grab(true);
            else if (canFree && PullPressed()) GrabFree(rack);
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
            canPull = canFree = false;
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
            if (byThemselves.Contains(rack)) { body = held != null ? held.GetComponent<Rigidbody>() : null; action = Do.Explain; prompt = "This one rolls in by itself."; return; }
            if (held != null) { WithBox(held.GetComponent<Rigidbody>()); return; }

            // Something loose in front of it: E picks that up.
            RaycastHit near;
            if (Physics.Raycast(view, out near, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                near.transform.GetComponentInParent<ItemInfo>() != null) { rack = null; return; }

            bool filling = rack.At <= 0f && !IsParked(rack);
            if (filling && body != null && rack.InFront(view.origin) && !TooHeavy.Is(body))
            {
                action = Do.Take;
                prompt = "Take off the " + CargoRack.NameOf(body);
                return;
            }
            canPull = rack.At > 0f && (!IsParked(rack) || rack.Lane.racks[rack.Lane.racks.Count - 1] == rack);
            if (IsParked(rack))
            {
                action = Do.Explain;
                prompt = canPull ? "Hold R to pull it out" : "Another rack stands in front of it.";
                return;
            }
            if (rack.Count == 0)
            {
                action = Do.Explain;
                prompt = rack.Spot == BaySpot ? "Bob's rack is empty." : "Put a closed CTB on a shelf.";
                return;
            }
            if (rack.Spot >= BaySpot)
            {
                action = Do.Roll;
                prompt = "Roll the rack, " + rack.Load.ToString("0") + " kg";
                return;
            }
            canFree = hasBay && rack.At <= 0f;
            action = Do.Push;
            if (rack.At < Rails.ToDoor) { prompt = canFree ? "Hold E to roll it to the door, press R to roll it away" : "Hold E to roll it to the door"; return; }
            if (rack.Lane == null || rack.At < Rails.ToCommit)
            {
                int side = SideOf(view, rack);
                bool stuck;
                Lane lane = Choose(rack, side, out stuck);
                string name = side > 0 ? "right" : "left";
                if (lane == null) { action = Do.Explain; prompt = "The " + name + " side is full."; return; }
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
            if (rack.At > 0f || IsParked(rack)) { prompt = "This rack is strapped. Fill the one next to the ramp."; return; }
            List<Boxed> places;
            bool fold;
            Fit fit = rack.Check(held, shelf, out places, out fold);
            if (fit != Fit.Yes) { prompt = Why(fit); return; }
            action = Do.Put;
            prompt = "Put it on the rack";
            ghost.Show(rack.transform, rack.Outline(fold ? 0 : shelf, places[places.Count - 1]));
        }

        public static string Why(Fit fit)
        {
            switch (fit)
            {
                case Fit.NotSorted: return "Alpha hasn't checked this one yet.";
                case Fit.NeedsCtb: return "This has to go in a CTB first.";
                case Fit.NoRoom: return "No room on this shelf.";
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
                    leaving = body;
                    leavingFrom = rack;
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
            }
        }

        // With an explanation the box stays in the player's hands, and pushing isn't picking up.
        void SwallowIfOurs()
        {
            if (action != Do.Explain && action != Do.Push && action != Do.Roll) return;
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
                    if (held) AIHelper.Report("Took the " + CargoRack.NameOf(body) + " off a rack");
                    else { rack.LetPass(body, false); leaving = null; rack.Put(body, shelf); }      // the hands couldn't reach it
                }
                else
                {
                    if (held && Time.frameCount < waitUntil) return;
                    if (!held && rack.Put(body, shelf)) AIHelper.Report("Put the " + CargoRack.NameOf(body) + " on a rolling rack");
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
                Vector3 p = leavingFrom.transform.InverseTransformPoint(leaving.worldCenterOfMass);
                if (p.z < CargoRack.Depth * 0.5f + 0.5f && Mathf.Abs(p.x) < 1.1f) return;
                leavingFrom.LetPass(leaving, false);
            }
            leavingFrom = null;
            leaving = null;
        }

        // ---------------------------------------------------------------- rolling

        void Grab(bool pull)
        {
            rolling = rack;
            pulling = pull;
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
                r.Lane = lane;                              // it can still change its mind until the rack is in the door
            }
            float goal = r.At < Rails.ToDoor ? Rails.ToDoor : Rails.Length(r.Lane, r.Lane.racks.Count);
            if (!Move(r, goal, 1f)) return;
            if (goal == Rails.ToDoor) { atDoor = true; return; }           // the next push says left or right
            Stored(r);
            r.Lane.racks.Add(r);
            r.Spot = -1;
            r.Speed = 0f;
            rolling = null;
            AIHelper.Report("Rolled a rack into the " + (r.Lane.side > 0 ? "right" : "left") + " side of the container (" + r.Load.ToString("0") + " kg)");
            Refill();
            Count();
        }

        void PullOut(CargoRack r)
        {
            if (IsParked(r))
            {
                CargoRack other = racks.Find(o => o != r && o.Spot >= 0 && o.At >= Rails.ToDoor);
                if (other != null) { Tell("There is a rack at the door.", 0.3f); return; }
                int spot = FreeSpot();
                if (spot < 0) { Tell("Both loading spots are in use.", 0.3f); return; }
                if (AtSpot(spot) != null) Drop(AtSpot(spot));
                r.Lane.racks.Remove(r);
                r.Spot = spot;
            }
            if (!Move(r, 0f, -1f)) return;
            r.Lane = null;
            r.Speed = 0f;
            r.Strap(false);
            rolling = null;
            Count();
        }

        // A spot with nothing on it, or with an empty rack that can go.
        int FreeSpot()
        {
            for (int i = 0; i < 2; i++) if (AtSpot(i) == null) return i;
            for (int i = 0; i < 2; i++) if (AtSpot(i).Count == 0) return i;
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
            float top = Mathf.Lerp(emptySpeed, fullSpeed, r.Load / CargoRack.Limit);
            r.Speed = Mathf.MoveTowards(r.Speed, top, Time.deltaTime * 2f);
            float next = Mathf.MoveTowards(r.At, goal, r.Speed * Time.deltaTime);
            string why = InTheWay(r, Rails.Place(r.Spot, r.Lane, next));
            if (why != null) { r.Speed = 0f; Tell(why, 0.3f); return false; }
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
            if (cam != null && Closes(from, to, grid.transform.InverseTransformPoint(cam.transform.position), CargoRack.Depth * 0.5f + 0.24f, CargoRack.Width * 0.5f + 0.24f))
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
                m.racks.Add(state);
            }
        }

        public void Clear()
        {
            waiting = action = Do.Nothing;
            rack = rolling = leavingFrom = pushed = gliding = null;
            body = leaving = null;
            atDoor = canPull = canFree = false;
            message = null;
            ghost.Hide();
            ForgetEcho();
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
                    CargoRack free = NewRack(state.spot == BaySpot && hasBay && AtSpot(BaySpot) == null ? BaySpot : Loose);
                    if (free.Spot == Loose) free.transform.SetPositionAndRotation(state.stood, state.turned);
                    free.Read(state, items, ctbs);
                    if (state.onEcho != 0 && Robots.RackRobot.Instance != null) Robots.RackRobot.Instance.TakeBack(free, state.onEcho, state.turnedOnEcho);
                    continue;
                }
                if (parked ? lane == null || lane.Full : state.spot > 1 || AtSpot(state.spot) != null) { lane = null; parked = false; }
                int spot = parked ? -1 : state.spot >= 0 && state.spot < 2 && AtSpot(state.spot) == null ? state.spot : FreeSpot();
                if (!parked && (spot < 0 || AtSpot(spot) != null)) continue;
                CargoRack r = NewRack(spot);
                r.Lane = lane;
                r.At = parked ? Rails.Length(lane, lane.racks.Count) : lane != null || state.at <= Rails.ToCommit ? Mathf.Max(0f, state.at) : 0f;
                if (parked) lane.racks.Add(r);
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
            Left = Right = 0f;
            int parked = 0;
            foreach (Lane l in lanes)
                foreach (CargoRack r in l.racks)
                {
                    if (l.side > 0) Right += r.Load; else Left += r.Load;
                    parked++;
                }
            float tilt = Tilt;
            Weigh(scale, Left, Right);
            if (counts == null) return;
            counts.Refresh();
            if (feed != null) TellScreens(counts, parked);
            bool all379 = counts.Needed > 0 && counts.Loaded >= counts.Needed;
            if (all379 && !done) Tell("Everything is loaded! " + (tilt <= balanced ? "And it is balanced." : "Now balance both sides."), 10f);
            done = all379;
        }

        void Weigh(RackLook.Scale on, float left, float right)
        {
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
            CargoRack shown = pushed != null ? pushed : rolling != null ? rolling : action != Do.Nothing ? rack : null;
            if (!telling && shown == null) return;

            float size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.038f)), y = Screen.height * 0.72f, h = size * 2.1f;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bool key = !telling && action != Do.Explain;
            string words = telling ? message : pushed != null ? (dock < 0 ? "Let go" : dock < BaySpot ? "Roll it onto the rails" : "Put it back under Bob") : rolling != null ? "" : prompt;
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
            GUI.Label(new Rect(panel.x, y, half, h), new GUIContent(r.Count == 0 ? "EMPTY RACK" : r.Days != "" ? r.Days : "WATER AND GEAR"), style);
            style.fontSize = Mathf.RoundToInt(size * 0.62f);
            Rect right = new Rect(panel.x + half + pad * 0.5f, y, half - pad * 1.5f, h);
            GUI.Label(new Rect(right.x, y + h * 0.06f, right.width, h * 0.5f), new GUIContent(r.Load.ToString("0") + " of " + CargoRack.Limit.ToString("0") + " kg"), style);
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
