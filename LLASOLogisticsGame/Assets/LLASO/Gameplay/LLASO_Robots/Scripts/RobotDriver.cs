using System;
using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Office;
using LLASO.OpenArea;
using UnityEngine;

namespace LLASO.Robots
{
    public enum Trip { Arrived, NoWay, Stopped }

    // Drives one of the team's robots by itself. It plans a route, follows it, opens the warehouse doors on the way and keeps to
    // the safety rules, whatever the robot has learned:
    //   it stops for people, and waits until they are out of the way
    //   it stops before it touches anything, looks again, and finds another way
    //   it stops at once when the red halt button in the office is pressed
    // Any robot with a CharacterController can use it. Every move is a coroutine: yield return driver.GoTo(...), then read Result.
    public class RobotDriver
    {
        public const float PeopleGap = 0.15f, Careful = 0.5f; // metres it always keeps from people, and where it starts to creep
        const float SlowDown = 1.6f, Brake = 6f, SpeedUp = 1.4f;
        const float Creep = 0.4f, Cautious = 0.35f;                       // so a person who stands right next to it doesn't lock it in
        const float TurnArm = 0.9f;                         // a turn counts as driving this far from the middle

        static readonly List<RobotDriver> all = new List<RobotDriver>();      // so they keep out of each other's way
        public static IReadOnlyList<RobotDriver> All { get { return all; } }

        readonly Transform robot;
        readonly CharacterController body;
        readonly RobotMap map;
        readonly RoutePlanner planner;
        readonly Shape alone;
        readonly OpenAreaDoor[] doors;

        public float speed = 2.6f;                          // metres a second
        public float pace = 1f;                             // times that speed (RobotPower)
        public Shape shape;                                 // what has to fit, with or without a load
        public Action<Pose2> moved;                         // called after every step, to take the load along
        public Func<Collider, bool> ignore;                 // the robot's own load
        public Func<bool> stop;                             // give up this trip
        public bool away;                                   // it hangs from Bob or rides on Foxtrot, so it isn't in anybody's way
        public Func<List<Block>> others;                    // more things to plan around

        // A robot that only stands there to help steps aside when it is asked to: this is where the other one wants to drive.
        public bool polite;
        public List<Pose2> askedFor { get; private set; }
        public float AskedAt { get; private set; } = -100f;
        public float askedWide { get; private set; }        // how far it has to stay away from that way
        RobotDriver without;                                // plan as if this one weren't there

        public Trip Result { get; private set; }
        public float NoWayAt { get; private set; } = -100f;  // the last time it found no way at all
        public void Blocked() { NoWayAt = Time.time; }      // its robot found out by itself that there is no way
        public float Going { get; private set; }            // metres a second, right now
        public bool Planning { get; private set; }
        public bool WaitsForPerson { get; private set; }
        public bool WaitsForDoor { get; private set; }
        public bool SomethingInTheWay { get; private set; }
        public static bool Halted { get { return RobotHaltButton.HaltEngaged; } }
        public Pose2 At { get { return Pose2.Of(robot); } }
        public RobotMap Map { get { return map; } }
        public Shape Alone { get { return alone; } }
        public IReadOnlyList<Pose2> Route { get { return route; } }

        List<Pose2> route = new List<Pose2>();
        List<float> limits = new List<float>(), lengths = new List<float>();

        public RobotDriver(Transform robot, CharacterController body, RobotMap map, Shape alone)
        {
            all.RemoveAll(d => d.robot == null);
            all.Add(this);
            this.robot = robot;
            this.body = body;
            this.map = map;
            this.alone = shape = alone;
            planner = new RoutePlanner(map);
            doors = UnityEngine.Object.FindObjectsByType<OpenAreaDoor>(FindObjectsSortMode.None);
        }

        // ---------------------------------------------------------------- where it is free

        // Looks at everything that can move, before Fits is asked. People only count when they have been in the way for a while.
        public IEnumerator Look(bool people = false) { yield return map.Draw(Things(people)); }

        List<Block> Things(bool people)
        {
            List<Block> all = others != null ? others() : new List<Block>();
            foreach (RobotDriver d in Others()) foreach (Block b in d.shape.boxes) all.Add(b.For(d.At));
            var seen = new HashSet<Transform>();
            foreach (Rigidbody r in UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(robot) || r.GetComponentInParent<SupplyCart>() != null) continue;     // carts come from "others"
                seen.Add(r.transform);
                foreach (Collider c in r.GetComponentsInChildren<Collider>()) if (ignore == null || !ignore(c)) Add(all, c);
            }
            foreach (Loading.CargoRack k in UnityEngine.Object.FindObjectsByType<Loading.CargoRack>(FindObjectsSortMode.None))
            {
                if (!seen.Contains(k.transform)) foreach (Collider c in k.GetComponentsInChildren<Collider>()) Add(all, c);
                Collider any = k.Carried ? k.GetComponent<Collider>() : null;            // on its long legs, higher than some robots
                if (any != null && (ignore == null || !ignore(any))) all.Add(new Block(Pose2.Of(k.transform), Loading.CargoRack.Width, 2f * Loading.RackLook.Legs.Out + 0.1f));
            }
            foreach (CharacterController c in UnityEngine.Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
            {
                if (c == body || RobotDriver.all.Exists(d => d.body == c)) continue;
                bool machine = IsRobot(c);
                if (!machine && !people) continue;
                Vector3 p = c.transform.position;
                float r0 = c.radius * c.transform.lossyScale.x, wide = 2f * r0;
                if (!machine) wide = 2f * Mathf.Max(0.05f, Mathf.Min(r0 + PeopleGap + 0.1f, shape.Away(At, p.x, p.z) - Cautious));
                all.Add(new Block(new Pose2(p.x, p.z, 0f), wide, wide));
                if (!machine) continue;
                foreach (Renderer r in c.GetComponentsInChildren<Renderer>()) Add(all, r.bounds);
            }
            return all;
        }

        IEnumerable<RobotDriver> Others()
        {
            foreach (RobotDriver d in RobotDriver.all) if (d != this && d != without && !d.away && d.robot != null) yield return d;
        }

        // Would it touch another robot there, or what that one pushes? When it is too close already, it may still drive away from it.
        bool Meets(Pose2 p, float gap, bool later = false)
        {
            Pose2 now = At;
            foreach (RobotDriver d in Others())
                foreach (Block theirs in d.shape.boxes)
                    foreach (Block mine in shape.boxes)
                    {
                        float then = Block.Gap(mine.For(p), theirs.For(d.At));
                        if (then < gap && then < Block.Gap(mine.For(now), theirs.For(d.At)) - 0.01f) return true;
                        if (!later || d.Going < 0.2f) continue;
                        then = Block.Gap(mine.For(p), theirs.For(d.soon));                 // it comes this way
                        if (then < gap && then < Block.Gap(mine.For(now), theirs.For(d.soon)) - 0.01f) return true;
                    }
            return false;
        }

        static bool IsRobot(Collider c) { return c.GetComponentInParent<IComputerLinkRobot>() != null; }

        void Add(List<Block> all, Collider c)
        {
            if (!c.enabled || c.isTrigger) return;
            BoxCollider box = c as BoxCollider;
            Vector3 up = c.transform.up;
            if (box == null || Mathf.Abs(up.y) < 0.99f) { Add(all, c.bounds); return; }
            if (c.bounds.min.y > map.floor + map.high - 0.05f || c.bounds.max.y < map.floor + 0.1f) return;
            Pose2 p = Pose2.Of(c.transform.TransformPoint(box.center), c.transform.forward);
            Vector3 s = c.transform.lossyScale;
            all.Add(new Block(p, box.size.x * Mathf.Abs(s.x), box.size.z * Mathf.Abs(s.z)));
        }

        void Add(List<Block> all, Bounds b)
        {
            if (b.min.y > map.floor + map.high - 0.05f || b.max.y < map.floor + 0.1f) return;
            all.Add(new Block(new Pose2(b.center.x, b.center.z, 0f), b.size.x, b.size.z));
        }

        // ---------------------------------------------------------------- driving

        // Finds its own way. When something new blocks it, it looks for another way, a few times. Not patient: it could go
        // somewhere else too, so it gives up as soon as somebody stands in the only way.
        public IEnumerator GoTo(Pose2 goal, bool patient = true)
        {
            Result = Trip.NoWay;
            without = null;
            int blocked = 0;
            bool people = Time.time < rememberPeople;
            while (blocked < 6)
            {
                if (Stops()) yield break;
                Planning = true;
                yield return Look(people);
                if (!shape.Fits(map, At)) { yield return Free(); if (Stops()) yield break; }
                yield return planner.Find(shape, At, goal);
                bool none = planner.Route == null;
                if (none) yield return AskForRoom(shape, At, goal, people);
                Planning = false;
                if (Stops()) yield break;
                if (none && asked)
                {
                    blocked++;
                    yield return Wait(1.5f);
                    continue;
                }
                if (none)
                {
                    NoWayAt = Time.time;
                    if (people ? !patient : blocked == 0) { Result = Trip.NoWay; yield break; }
                    blocked++;                              // it knew a way before, so what is in the way may leave again
                    people = !people;
                    yield return Wait(1.5f);
                    continue;
                }
                yield return Follow(planner.Route, true);
                if (Result != Trip.NoWay) yield break;
                blocked++;
                people = personFor > 0f;
                if (people) rememberPeople = Time.time + 10f;
            }
        }

        // There is no way. Would there be one if a polite robot stepped aside? Then it asks that one, and the answer is in "asked".
        IEnumerator AskForRoom(Shape load, Pose2 from, Pose2 goal, bool people)
        {
            asked = false;
            foreach (RobotDriver d in RobotDriver.all.ToArray())
            {
                if (d == this || d.away || !d.polite || d.robot == null) continue;
                without = d;
                yield return Look(people);
                yield return planner.Find(load, from, goal);
                without = null;
                if (planner.Route == null || !d.polite) continue;
                d.askedFor = new List<Pose2>(planner.Route);
                d.askedWide = load.Reach;
                d.AskedAt = Time.time;
                asked = true;
                yield break;
            }
        }

        bool asked;

        // It stands right against something, a cart that it let go for example: a little back or ahead to where it can move.
        IEnumerator Free()
        {
            Pose2 p = At;
            bool ahead = true, back = true;                 // what is still worth a try
            for (float d = 0.1f; d < 1.6f; d += 0.1f)
                for (int way = -1; way <= 1; way += 2)
                {
                    if (!(way < 0 ? back : ahead)) continue;
                    if (!shape.Fits(map, p.Moved(0f, d * way))) continue;
                    var line = new List<Pose2> { p };
                    RoutePlanner.Drive(line, p.Moved(0f, d * way));
                    yield return Follow(line, true, 0.5f);
                    if (Result != Trip.NoWay) yield break;
                    if (way < 0) back = false;
                    else ahead = false;
                }
        }

        // Only looks if there is a way, with another load or from another place. The answer is in Result.
        public IEnumerator Check(Shape load, Pose2 from, Pose2 goal)
        {
            Planning = true;
            without = null;
            yield return Look();
            yield return planner.Find(load, from, goal);
            bool way = planner.Route != null;
            if (!way) { yield return AskForRoom(load, from, goal, false); way = asked; }
            Planning = false;
            Result = way ? Trip.Arrived : Trip.NoWay;
            Stops();
        }

        // Exactly straight ahead, or back with a minus: to a cart and away from it. The caller has checked that there is room.
        public IEnumerator Straight(float metres, float slowly = 0.8f)
        {
            Pose2 from = At;
            var line = new List<Pose2> { from };
            RoutePlanner.Drive(line, from.Moved(0f, metres));
            yield return Follow(line, false, slowly);
        }

        // On the spot. Only when there is room all around.
        public IEnumerator Face(float turn)
        {
            Pose2 p = At;
            float by = Mathf.DeltaAngle(p.turn, turn);
            var line = new List<Pose2> { p };
            int n = Mathf.CeilToInt(Mathf.Abs(by) / 3f);
            for (int i = 1; i <= n; i++) line.Add(new Pose2(p.x, p.z, p.turn + by * i / n));
            yield return Follow(line, false);
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds && !Stops(); t += Time.deltaTime) { Going = 0f; Stand(); yield return null; }
        }

        bool Stops()
        {
            if (stop == null || !stop()) return false;
            Result = Trip.Stopped;
            Going = 0f;
            Planning = WaitsForPerson = WaitsForDoor = SomethingInTheWay = false;
            return true;
        }

        float personFor, rememberPeople;
        Pose2 soon;                                         // where it would stand if it braked in a moment

        IEnumerator Follow(List<Pose2> line, bool careful, float top = 0f)
        {
            route = line;
            Measure(top > 0f ? Mathf.Min(top, speed * pace) : speed * pace);
            float along = 0f, end = lengths[lengths.Count - 1], nextLook = 0f, blockedFor = 0f, offFor = 0f;
            int i = 0;
            Going = 0f;
            personFor = 0f;
            while (along < end - 0.001f)
            {
                if (Stops()) yield break;
                float haste = SupportRobot.Boost(robot.position), real = Time.deltaTime, dt = real * haste;      // next to Charlie everything goes faster, and it looks farther ahead
                float braking = Going * Going / (2f * Brake);
                int then = i;
                soon = PlaceAt(ref then, Mathf.Min(end, along + braking + Going * 0.35f * haste));
                float gap = PersonAhead(i, along, braking + Mathf.Max(0.35f, Going * 0.5f * haste));
                bool person = gap < PeopleGap;
                bool door = careful && DoorAhead(i, along, braking + 1.2f);
                if (careful && Time.time >= nextLook)
                {
                    nextLook = Time.time + 0.2f / haste;
                    if (Blocked(i, along, braking + 0.45f + Going * 0.25f)) blockedFor += 0.2f / haste;
                    else blockedFor = 0f;
                }
                if (!careful)                               // only another robot can come in between here
                {
                    int k = i;
                    blockedFor = Meets(PlaceAt(ref k, Mathf.Min(end, along + braking + 0.12f)), 0.04f) ? blockedFor + real : 0f;
                }
                WaitsForPerson = person;
                WaitsForDoor = door;
                SomethingInTheWay = blockedFor > 0f;
                personFor = person && !Halted ? personFor + real : 0f;
                float want = Halted || person || door || blockedFor > 0f ? 0f : Allowed(ref i, along);
                if (gap < Careful) want = Mathf.Min(want, Creep);
                Going = want < Going ? Mathf.Max(want, Going - (want > 0f ? SlowDown * 1.6f : Brake) * dt) : Mathf.Min(want, Going + SpeedUp * dt);
                if (blockedFor > 1.5f || personFor > 7f || offFor > 1.2f)
                {
                    Result = Trip.NoWay;                    // GoTo looks for another way
                    WaitsForPerson = WaitsForDoor = SomethingInTheWay = false;
                    Going = 0f;
                    yield break;
                }
                along = Mathf.Min(end, along + Going * dt);
                Pose2 place = PlaceAt(ref i, along);
                Vector3 step = place.At(0f) - robot.position;
                step.y = 0f;
                float off = step.magnitude;
                offFor = off > 0.25f ? offFor + real : 0f;
                step = Vector3.ClampMagnitude(step, Mathf.Max(Going, 1f) * 1.5f * dt);
                robot.rotation = place.Rotation;
                body.Move(step + Vector3.down * (2f * dt));
                if (moved != null) moved(At);
                yield return null;
            }
            WaitsForPerson = WaitsForDoor = SomethingInTheWay = false;
            Going = 0f;
            Result = Trip.Arrived;
        }

        void Stand() { if (moved != null) moved(At); }

        // How fast it may go at every point: slower in curves, a stop between driving and turning, and in time for the end.
        void Measure(float top)
        {
            int n = route.Count;
            limits.Clear();
            lengths.Clear();
            float length = 0f, before = 0f;
            for (int k = 0; k < n; k++)
            {
                lengths.Add(length);
                limits.Add(top);
                if (k + 1 == n) break;
                float drive = route[k].Distance(route[k + 1]), turn = Mathf.Abs(Mathf.DeltaAngle(route[k].turn, route[k + 1].turn)) * Mathf.Deg2Rad * TurnArm;
                float total = drive + turn, share = total > 0f ? drive / total : before;
                if (Vector3.Dot(route[k + 1].At(0f) - route[k].At(0f), route[k].Forward) < 0f) { share = -share; limits[k] = Mathf.Min(top, 1.2f); }
                else limits[k] = Mathf.Min(top, Mathf.Lerp(1.5f, top, Mathf.Clamp01(share * 2f - 1f)));
                if (k > 0 && Mathf.Abs(share - before) > 0.45f) limits[k] = 0.25f;
                before = share;
                length += total;
            }
            limits[n - 1] = 0.12f;
            for (int k = n - 2; k >= 0; k--) limits[k] = Mathf.Min(limits[k], Mathf.Sqrt(limits[k + 1] * limits[k + 1] + 2f * SlowDown * (lengths[k + 1] - lengths[k])));
        }

        float Allowed(ref int i, float along)
        {
            PlaceAt(ref i, along);
            int k = Mathf.Min(i + 1, limits.Count - 1);
            return Mathf.Max(0.1f, Mathf.Max(Mathf.Min(limits[i], limits[k] + 0.3f), 0.1f));
        }

        Pose2 PlaceAt(ref int i, float along)
        {
            while (i + 2 < lengths.Count && lengths[i + 1] <= along) i++;
            if (i + 1 >= route.Count) return route[route.Count - 1];
            float gap = lengths[i + 1] - lengths[i], t = gap > 0f ? Mathf.Clamp01((along - lengths[i]) / gap) : 1f;
            Pose2 a = route[i], b = route[i + 1];
            return new Pose2(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.z, b.z, t), a.turn + Mathf.DeltaAngle(a.turn, b.turn) * t);
        }

        // ---------------------------------------------------------------- the safety rules

        // How close will it come to somebody? A person who already stands next to it doesn't keep it from driving away.
        float PersonAhead(int i, float along, float look)
        {
            float least = float.PositiveInfinity;
            foreach (CharacterController c in People())
            {
                Vector3 p = c.transform.position;
                if (Mathf.Abs(p.y - robot.position.y) > 1.5f) continue;
                float r = c.radius * c.transform.lossyScale.x, now = shape.Away(At, p.x, p.z) - r;
                if (now > look + Careful + 1.5f) continue;
                int k = i;
                for (float s = 0.1f; s <= look + 0.1f; s += 0.15f)
                {
                    if (along + s > lengths[lengths.Count - 1] + 0.1f) break;
                    float then = shape.Away(PlaceAt(ref k, Mathf.Min(along + s, lengths[lengths.Count - 1])), p.x, p.z) - r;
                    if (then < now - 0.03f) least = Mathf.Min(least, then);
                }
            }
            return least;
        }

        CharacterController[] people = new CharacterController[0];
        float nextPeople;

        // Robots are not people: they are in the plan, and Blocked sees them.
        IEnumerable<CharacterController> People()
        {
            if (Time.time >= nextPeople)
            {
                nextPeople = Time.time + 0.5f;
                people = Array.FindAll(UnityEngine.Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None), c => !IsRobot(c));
            }
            foreach (CharacterController c in people) if (c != null && c.gameObject.activeInHierarchy) yield return c;
        }

        // Opens a warehouse door before it gets there, and waits until it is up.
        bool DoorAhead(int i, float along, float near)
        {
            bool wait = false;
            foreach (OpenAreaDoor d in doors)
            {
                if (d == null || d.part == null || d.FullyOpen) continue;
                Bounds zone = d.Zone;
                int k = i;
                for (float s = 0f; s <= near + 2.5f && along + s <= lengths[lengths.Count - 1]; s += 0.3f)
                {
                    Pose2 p = PlaceAt(ref k, along + s);
                    if (!Touches(zone, p)) continue;
                    d.Open();
                    if (s <= near) wait = true;
                    break;
                }
            }
            return wait;
        }

        bool Touches(Bounds zone, Pose2 p)
        {
            foreach (Block b in shape.boxes)
            {
                Pose2 front = p.Moved(b.at.x, b.at.z + b.halfLong), end = p.Moved(b.at.x, b.at.z - b.halfLong);
                if (Inside(zone, p) || Inside(zone, front) || Inside(zone, end)) return true;
            }
            return false;
        }

        static bool Inside(Bounds b, Pose2 p) { return p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z; }

        readonly Collider[] hits = new Collider[32];

        // The last check, with the real colliders: is there anything where it is about to be?
        bool Blocked(int i, float along, float look)
        {
            int k = i;
            float tall = (map.high - 0.55f) * 0.5f, y = map.floor + 0.17f + tall, end = lengths[lengths.Count - 1];
            for (float s = Mathf.Min(0.3f, look); s <= look + 0.01f; s += 0.3f)
            {
                Pose2 p = PlaceAt(ref k, Mathf.Min(along + s, end));
                if (Meets(p, 0.1f, true)) return true;
                foreach (Block b in shape.boxes)
                {
                    Pose2 m = p.Moved(b.at.x, b.at.z);
                    int n = Physics.OverlapBoxNonAlloc(new Vector3(m.x, y, m.z), new Vector3(b.halfWide - 0.02f, tall, b.halfLong - 0.02f), hits, p.Rotation);
                    for (int h = 0; h < n; h++)
                    {
                        Collider c = hits[h];
                        if (c.isTrigger || c.transform.IsChildOf(robot) || (c is CharacterController && !IsRobot(c)) || (ignore != null && ignore(c)) || RobotDriver.all.Exists(d => d.body == c)) continue;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
