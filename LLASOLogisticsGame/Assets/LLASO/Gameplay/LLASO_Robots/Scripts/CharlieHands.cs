using System.Collections;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Robots
{
    // Charlie's upgrade "One for All": it does the jobs of the robots that are near it, without any training. It has no hands, so
    // things float over on a beam of small golden cubes. That is slower than the robot that is made for it.
    //   Alpha     scans everything (AlphaStation asks Covers)
    //   Bravo     inspects every size (BravoStation asks it too)
    //   Hotel     packs supplies from the carts into CTBs (PackRobot.Charlie.cs)
    //   Delta     takes the packed CTBs from the rollers to a rack
    //   Echo      brings the full racks to the ramp, and lets them roll in
    //   Golf      locks the racks in the container
    //   Foxtrot   repairs a broken robot, right where it stands
    // SupportRobot adds this.
    public class CharlieHands : MonoBehaviour
    {
        // ---- the numbers to play with. Seconds, and Charlie's own speed makes them shorter ----
        const float RepairTakes = 14f, CtbTakes = 3.5f, RackTakes = 6f, LockTakes = 2f;
        public const float ItemTakes = 1.8f;                    // for every supply that goes into a CTB
        const float FullEnough = 0.8f, Quiet = 40f;             // a rack goes when it is that full, or after that long without anything new

        [System.NonSerialized] public Transform charlie;
        [System.NonSerialized] public float head;
        [System.NonSerialized] public SupportRobot.Stream stream, second;
        string packs = "", moves = "", mends = "";
        Vector3? packsAt, movesAt;

        // On its sign.
        public string Says { get { return !Works ? "" : mends != "" ? mends : packs != "" ? packs : moves; } }

        public static bool Works { get { return CharlieUpgrades.OneForAll && SupportRobot.Instance != null && SupportRobot.Instance.Helps; } }
        // Does Charlie do the job of a robot that stands there?
        public static bool Covers(Vector3 at) { return CharlieUpgrades.OneForAll && SupportRobot.Covers(at); }

        // Its own time. It stands still while Charlie can't help.
        public float Step { get { return Works && !RobotDriver.Halted ? Time.deltaTime * SupportRobot.Boost(charlie.position) : 0f; } }

        void Start() { Go(); }

        // Everything is about to be replaced.
        public void StartFresh()
        {
            StopAllCoroutines();
            packs = moves = mends = "";
            packsAt = movesAt = null;
            mending = 0f;
            if (PackRobot.Instance != null) PackRobot.Instance.CharlieLetsGo();
            if (isActiveAndEnabled) Go();
        }

        void Go()
        {
            StartCoroutine(Pack());
            StartCoroutine(Carry());
        }

        void LateUpdate()
        {
            if (charlie == null) return;
            Vector3 from = charlie.position + Vector3.up * head;
            stream.Show(Works && packsAt != null, from, packsAt ?? from);
            second.Show(Works && movesAt != null, from, movesAt ?? from);
        }

        // ---------------------------------------------------------------- Hotel's job

        public void Packs(string what, Vector3? at) { packs = what; packsAt = at; }

        IEnumerator Pack()
        {
            yield return null;
            while (true)
            {
                if (Works && PackRobot.Instance != null) yield return PackRobot.Instance.PackForCharlie(this);
                Packs("", null);
                yield return new WaitForSeconds(0.7f);
            }
        }

        // ---------------------------------------------------------------- Foxtrot's job

        float mending;

        void Update()
        {
            Breakable b = Breakdowns.Broken;
            if (b == null || !Works || !b.CanMend || b.mending || b.robot == charlie || !Covers(b.Middle)) { mending = 0f; mends = ""; return; }
            mends = "Repairing " + b.name;
            movesAt = b.Middle;
            mending += Step;
            if (mending < RepairTakes) return;
            mending = 0f;
            movesAt = null;
            mends = "";
            Breakdowns.Instance.MendedByHand(b, SupportRobot.Name);
        }

        // ---------------------------------------------------------------- the jobs of Delta, Echo and Golf

        IEnumerator Carry()
        {
            yield return null;
            while (true)
            {
                if (mends == "") movesAt = null;
                moves = "";
                yield return new WaitForSeconds(0.5f);
                LoadingStation racks = LoadingStation.Instance;
                if (!Works || mends != "" || racks == null || !racks.Ready) continue;
                CtbBag b = NextCtb();
                if (b != null) { yield return ToRack(b); continue; }
                CargoRack r = racks.ToLock;
                if (r != null && Covers(r.transform.position) && !racks.OnTheRails) { yield return Lock(r); continue; }
                int spot;
                r = NextRack(out spot);
                if (r != null) { yield return ToRamp(r, spot); continue; }
                LetRoll();
            }
        }

        static bool PlayerAt(Vector3 at, float near)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 d = cam.transform.position - at;
            return new Vector2(d.x, d.z).magnitude < near;
        }

        // One that waits on the rollers, with a rack for it. Not when Bob and Delta or Echo are at it.
        static CtbBag NextCtb()
        {
            PackingBelt belt = PackingBelt.Instance;
            if (belt == null || CtbRide.SomebodyComes || (BobCrane.Instance != null && BobCrane.Instance.BringsToSomebody)) return null;
            foreach (CtbBag b in CtbUpgrades.InOrder(belt.Waiting))
            {
                if (!belt.StandsStill(b) || !Covers(b.transform.position) || PlayerAt(b.transform.position, 2f)) continue;
                CargoRack r = CartRobot.RackFor(b);
                if (r != null && Covers(r.transform.position)) return b;
            }
            return null;
        }

        IEnumerator ToRack(CtbBag b)
        {
            CargoRack r = CartRobot.RackFor(b);
            int shelf;
            if (r == null || !CartRobot.ShelfFor(r, b, out shelf)) yield break;
            moves = "A CTB for the Moon";
            HeavyThing t = new HeavyThing(b.Body) { belt = PackingBelt.Instance };
            t.Take();
            Transform rack = r.transform;
            Vector3 from = b.transform.position, half = b.Kind.size * 0.5f;
            Quaternion turn = b.transform.rotation;
            RackCell cell = r.Kind.cells[shelf];
            Vector3 place = new Vector3(cell.Middle.x, cell.min.y + half.y + 0.02f, CargoRack.Depth * 0.5f + half.z + 0.15f);
            Vector3 front = rack.TransformPoint(place), inside = rack.TransformPoint(new Vector3(place.x, place.y, 0.05f));
            Quaternion straight = rack.rotation;
            for (float k = 0f; k < 1f && b != null; )
            {
                k = Mathf.Min(1f, k + Step / CtbTakes);
                if (r != null && k > 0.6f) r.Open(shelf, 1.5f);
                float over = Mathf.Clamp01(k / 0.75f), into = Mathf.Clamp01((k - 0.75f) / 0.25f);
                Vector3 p = Vector3.Lerp(from, front, Mathf.SmoothStep(0f, 1f, over)) + Vector3.up * (Mathf.Sin(over * Mathf.PI) * 0.9f);
                b.transform.SetPositionAndRotation(into > 0f ? Vector3.Lerp(front, inside, into) : p, Quaternion.Slerp(turn, straight, over));
                movesAt = b.transform.position;
                yield return null;
            }
            movesAt = null;
            if (b == null) yield break;
            // Somebody may have moved the rack, or filled that shelf. Then it goes back to where it was.
            bool there = r != null && CartRobot.AtRamp(r) && (rack.position - (front - straight * place)).magnitude < 0.3f && CartRobot.ShelfFor(r, b, out shelf);
            if (!there) b.transform.SetPositionAndRotation(from + Vector3.up * 0.02f, turn);
            t.Leave();
            Physics.SyncTransforms();
            if (there && r.Put(b.Body, shelf)) AIHelper.Report(SupportRobot.Name + " brought the " + b.name + " to a rack at the cargo container");
        }

        static bool Finished(CargoRack r)
        {
            float quiet = Time.time - r.ChangedAt;
            if (quiet < 4f || PlayerAt(r.transform.position, 3.5f) || LoadingStation.Instance.TooMuch(r) || LoadingStation.Instance.RoomInside <= 0) return false;
            return r.Load >= FullEnough * CargoRack.Limit || r.Used >= FullEnough * CargoRack.Units || (quiet > Quiet && NextCtb() == null);
        }

        // A full one that stands under Bob or somewhere on the floor, when there is a spot for it at the ramp.
        static CargoRack NextRack(out int spot)
        {
            LoadingStation racks = LoadingStation.Instance;
            spot = racks.SpotFree(0) ? 0 : 1;
            if (!racks.SpotFree(spot) || !Covers(racks.SpotAt(spot))) return null;
            if (RackRobot.Instance != null && RackRobot.Instance.Works && RackRobot.Instance.Doing != "") return null;       // Echo is at it
            foreach (CargoRack r in racks.Racks)
                if (racks.CanTake(r) && Covers(r.transform.position) && Finished(r) && (BobCrane.Instance == null || BobCrane.Instance.NothingToDo)) return r;
            return null;
        }

        IEnumerator ToRamp(CargoRack r, int spot)
        {
            LoadingStation racks = LoadingStation.Instance;
            if (!racks.Keep(spot)) yield break;
            if (!racks.EchoTakes(r)) { racks.KeepNot(spot); yield break; }
            moves = "A rack for the Moon";
            racks.EchoHas(r);
            Vector3 from = r.transform.position, to = racks.SpotAt(spot);
            Quaternion turn = r.transform.rotation, straight = racks.SpotTurn;
            for (float k = 0f; k < 1f && r != null; )
            {
                k = Mathf.Min(1f, k + Step / RackTakes);
                float s = Mathf.SmoothStep(0f, 1f, k);
                r.transform.SetPositionAndRotation(Vector3.Lerp(from, to, s) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.5f), Quaternion.Slerp(turn, straight, s));
                movesAt = r.transform.position + Vector3.up;
                yield return null;
            }
            movesAt = null;
            if (r == null) { racks.KeepNot(spot); yield break; }
            racks.EchoBrings(r, spot);                          // and from there it rolls in
            AIHelper.Report(SupportRobot.Name + " brought a rack to the cargo container");
        }

        // What stands at the ramp and is full goes in.
        static void LetRoll()
        {
            LoadingStation racks = LoadingStation.Instance;
            if (racks.RackAtDoor) return;
            for (int i = 0; i < 2; i++)
            {
                CargoRack r = racks.MayRollIn(i);
                if (r == null || !Covers(r.transform.position) || !Finished(r) || racks.TooEmpty(r) || racks.StaysOut(r)) continue;
                r.Strap(true);
                racks.RollIn(r);
                return;
            }
        }

        IEnumerator Lock(CargoRack r)
        {
            moves = "Locking a rack";
            for (float t = 0f; t < LockTakes && r != null; t += Step) { movesAt = r.transform.position + Vector3.up; yield return null; }
            movesAt = null;
            if (r != null && LoadingStation.Instance != null && LoadingStation.Instance.ToLock == r) LoadingStation.Instance.Lock(r);
        }
    }
}
