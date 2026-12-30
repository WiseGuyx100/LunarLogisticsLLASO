using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Robots
{
    // Finds a way for a robot that drives forwards and backwards and turns on the spot, with its real shape. What it pushes
    // swings around with it, so a turn needs more room than driving straight. No Unity objects in here.
    public class RoutePlanner
    {
        const int Turns = 24;                               // directions it tries while it searches
        const float Angle = 360f / Turns, Side = 0.2f, Stride = 0.3f;
        const float Speed = 2f, TurnSpeed = 110f;           // only to compare routes
        const float Backwards = 1.7f, StopCost = 0.35f;
        const float Shared = 0.9f;                          // this much longer it may be to stay off the ways of other robots
        const int MostSteps = 60000;

        class Node { public Pose2 at; public Node from; public float cost, guess; public int move; }        // move: 1 ahead, -1 back, 0 turned

        readonly RobotMap map;
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        Shape shape;
        bool flipped;

        public List<Pose2> Route { get; private set; }      // close together, or null when there is no way
        public int Searched { get; private set; }

        public RoutePlanner(RobotMap map) { this.map = map; }

        // It thinks for a few milliseconds in every frame. The clock starts again AFTER the frame: the rest of the game's frame
        // doesn't count, or it would get only one step done per frame.
        // All robots together get about as much as one alone: whoever comes later in the same frame gets less.
        bool Late()
        {
            if (Time.frameCount != frame) { frame = Time.frameCount; spent = 0f; }
            float ms = (float)clock.Elapsed.TotalMilliseconds;
            if (ms < Mathf.Max(2f, 7f - spent)) return false;
            spent += ms;
            return true;
        }

        static int frame = -1;
        static float spent;

        // With some room around it, or if that doesn't work, closer along the walls: standing close to something is no reason to stay.
        public IEnumerator Find(Shape shape, Pose2 start, Pose2 goal)
        {
            Searched = 0;
            clock.Restart();
            yield return Search(shape, start, goal);
            if (Route == null && map.AnyBusy) { map.Clear(); Searched = 0; yield return Search(shape, start, goal); }        // then on the ways of the others too
            if (Route == null && Searched < MostSteps) yield return Search(shape.Tight(), start, goal);
        }

        IEnumerator Search(Shape shape, Pose2 start, Pose2 goal)
        {
            this.shape = shape;
            Route = null;
            if (!shape.Fits(map, goal) || !shape.Fits(map, start)) yield break;

            // It is easier to find the way out of a narrow corner than the way in, so it searches from the end with less room.
            flipped = map.Room(goal.x, goal.z) < map.Room(start.x, start.z);
            if (flipped) { Pose2 p = start; start = goal; goal = p; }

            // how far every place is from the goal, for a robot that never has to turn
            int w = (int)(map.wide * RobotMap.Cell / Side), d = (int)(map.deep * RobotMap.Cell / Side);
            var far = new float[w * d];
            for (int i = 0; i < far.Length; i++) far[i] = float.PositiveInfinity;
            var open = new Heap<int>();
            int g = Square(goal, w);
            far[g] = 0f;
            open.Add(g, 0f);
            while (open.Count > 0)
            {
                float c;
                int i = open.Take(out c);
                if (c > far[i]) continue;
                int x = i % w, z = i / w;
                for (int k = 0; k < 8; k++)
                {
                    int nx = x + Dx[k], nz = z + Dz[k];
                    if (nx < 0 || nz < 0 || nx >= w || nz >= d) continue;
                    int n = nz * w + nx;
                    float next = c + (k < 4 ? Side : Side * 1.4142f) * (map.IsBusy(map.left + (nx + 0.5f) * Side, map.bottom + (nz + 0.5f) * Side) ? 1f + Shared : 1f);
                    if (next >= far[n] || map.Room(map.left + (nx + 0.5f) * Side, map.bottom + (nz + 0.5f) * Side) < shape.Slim * 0.9f) continue;
                    far[n] = next;
                    open.Add(n, next);
                }
                if (Late()) { yield return null; clock.Restart(); }
            }

            var best = new Dictionary<long, float>();
            var queue = new Heap<Node>();
            Node end = null, first = new Node { at = start, move = 2 };
            queue.Add(first, 0f);
            while (queue.Count > 0 && Searched < MostSteps && end == null)
            {
                float f;
                Node n = queue.Take(out f);
                float known;
                if (best.TryGetValue(Key(n, w), out known) && known < n.cost - 0.0001f) continue;
                Searched++;
                float left = Left(far, n.at, w);
                if (left < 5f || Searched % 12 == 1)
                {
                    float cost;
                    if (flipped ? Straight(goal, n.at, out cost) : Straight(n.at, goal, out cost)) { end = new Node { at = goal, from = n, cost = n.cost + cost }; break; }
                }
                for (int m = 0; m < 4; m++)
                {
                    Pose2 p = n.at;
                    float cost;
                    int move = m == 0 ? 1 : m == 1 ? -1 : 0;
                    if (move != 0) { p = p.Moved(0f, Stride * move); cost = Stride / Speed * (move < 0 != flipped ? Backwards : 1f) * (map.IsBusy(p.x, p.z) ? 1f + Shared : 1f); }
                    else
                    {
                        float to = m == 2 ? Mathf.Floor(p.turn / Angle + 1.001f) * Angle : Mathf.Ceil(p.turn / Angle - 1.001f) * Angle;
                        cost = Mathf.Abs(to - p.turn) / TurnSpeed;
                        p.turn = to;
                    }
                    if (n.move != 2 && move != n.move) cost += StopCost;
                    Node next = new Node { at = p, from = n, move = move, cost = n.cost + cost };
                    long key = Key(next, w);
                    if (best.TryGetValue(key, out known) && known <= next.cost + 0.0001f) continue;
                    float guess = Left(far, p, w);
                    if (float.IsPositiveInfinity(guess) || !shape.Fits(map, p) || (move == 0 && !Spin(n.at, p.turn))) continue;
                    best[key] = next.cost;
                    queue.Add(next, next.cost + guess / Speed * 1.6f);
                }
                if (Late()) { yield return null; clock.Restart(); }
            }
            if (end == null) yield break;

            var stops = new List<Node>();
            for (Node n = end; n != null; n = n.from) stops.Add(n);
            if (!flipped) stops.Reverse();
            else
            {
                float whole = end.cost;
                foreach (Node n in stops) n.cost = whole - n.cost;
            }
            // as few pieces as possible: from every stop straight to the farthest one that it can reach
            for (int round = 0; round < 2; round++)
            {
                var fewer = new List<Node> { stops[0] };
                int at = 0;
                while (at < stops.Count - 1)
                {
                    int to = stops.Count - 1;
                    float cost = 0f;
                    for (; to > at + 1; to--)
                    {
                        if (Straight(stops[at].at, stops[to].at, out cost) && cost <= stops[to].cost - stops[at].cost + 0.15f) break;
                        if (Late()) { yield return null; clock.Restart(); }
                    }
                    fewer.Add(stops[to]);
                    at = to;
                }
                stops = round == 0 ? Halves(fewer) : fewer;
            }
            Route = Smooth(stops);
        }

        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

        int Square(Pose2 p, int w)
        {
            return Mathf.FloorToInt((p.z - map.bottom) / Side) * w + Mathf.FloorToInt((p.x - map.left) / Side);
        }

        // The squares right around it count too, because its middle may just stand in a square that is a bit too narrow.
        float Left(float[] far, Pose2 p, int w)
        {
            int i = Square(p, w);
            float best = far[i];
            for (int k = 0; k < 8; k++) best = Mathf.Min(best, far[i + Dz[k] * w + Dx[k]] + Side);
            return best;
        }

        long Key(Node n, int w)
        {
            int turn = Mathf.RoundToInt(Mathf.Repeat(n.at.turn, 360f) / Angle * 2f) % (Turns * 2);
            return (long)Square(n.at, w) * Turns * 2 + turn;
        }

        // ---------------------------------------------------------------- pieces: turn, drive straight, turn

        static float To(float from, float to) { return Mathf.DeltaAngle(from, to); }

        static float Heading(Pose2 a, Pose2 b) { return Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg; }

        // Straight from a to b, forwards or else backwards, with a turn on the spot at both ends. False when something is in the way.
        bool Straight(Pose2 a, Pose2 b, out float cost)
        {
            cost = 0f;
            float length = a.Distance(b);
            if (length < 0.01f) { cost = Mathf.Abs(To(a.turn, b.turn)) / TurnSpeed; return Spin(a, b.turn); }
            float ahead = Heading(a, b);
            bool back = Backs(a, b);
            for (int tries = 0; tries < 2; tries++, back = !back)
            {
                float h = back ? ahead + 180f : ahead;
                cost = Cost(a, b, h, length, back);
                if (tries == 1 && back) return false;           // forwards was blocked, and backwards would be a detour
                if (Clear(a, b, h, length)) return true;
            }
            return false;
        }

        float Cost(Pose2 a, Pose2 b, float h, float length, bool back)
        {
            float t1 = Mathf.Abs(To(a.turn, h)), t2 = Mathf.Abs(To(h, b.turn));
            int n = Mathf.Max(1, Mathf.CeilToInt(length / 0.4f)), with = 0;
            for (int i = 0; i < n; i++) if (map.IsBusy(Mathf.Lerp(a.x, b.x, (i + 0.5f) / n), Mathf.Lerp(a.z, b.z, (i + 0.5f) / n))) with++;
            return (t1 + t2) / TurnSpeed + (t1 > 1f ? StopCost : 0f) + (t2 > 1f ? StopCost : 0f) + length / Speed * (back ? Backwards : 1f) * (1f + Shared * with / n);
        }

        bool Backs(Pose2 a, Pose2 b)
        {
            float h = Heading(a, b), length = a.Distance(b);
            return Cost(a, b, h + 180f, length, true) < Cost(a, b, h, length, false);
        }

        bool Clear(Pose2 a, Pose2 b, float h, float length)
        {
            Pose2 p = new Pose2(b.x, b.z, h);
            if (!shape.Fits(map, p)) return false;
            int n = Mathf.CeilToInt(length / 0.12f);
            for (int i = 1; i < n; i++)
            {
                p.x = Mathf.Lerp(a.x, b.x, (float)i / n);
                p.z = Mathf.Lerp(a.z, b.z, (float)i / n);
                if (!shape.Fits(map, p)) return false;
            }
            return Spin(a, h) && Spin(new Pose2(b.x, b.z, h), b.turn);
        }

        bool Spin(Pose2 p, float to)
        {
            if (map.Room(p.x, p.z) > shape.Reach + shape.margin) return true;
            float by = To(p.turn, to);
            int n = Mathf.CeilToInt(Mathf.Abs(by) / 4f);
            float from = p.turn;
            for (int i = 0; i <= n; i++)
            {
                p.turn = from + (n == 0 ? 0f : by * i / n);
                if (!shape.Fits(map, p)) return false;
            }
            return true;
        }

        // Stops in the middle of every long piece give the second round something to cut corners with.
        List<Node> Halves(List<Node> stops)
        {
            var more = new List<Node> { stops[0] };
            for (int i = 1; i < stops.Count; i++)
            {
                Pose2 a = stops[i - 1].at, b = stops[i].at;
                float length = a.Distance(b), h = Heading(a, b) + (Backs(a, b) ? 180f : 0f), gap = stops[i].cost - stops[i - 1].cost;
                int n = Mathf.FloorToInt(length / 1.5f);
                for (int k = 1; k <= n; k++)
                {
                    float t = (float)k / (n + 1);
                    more.Add(new Node { at = new Pose2(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.z, b.z, t), h), cost = stops[i - 1].cost + gap * t });
                }
                more.Add(stops[i]);
            }
            return more;
        }

        // ---------------------------------------------------------------- the route itself

        List<Pose2> Smooth(List<Node> stops)
        {
            var corners = new List<Pose2>();                // every place with the direction in which it is left
            var back = new List<bool>();
            var via = new List<List<float>>();              // and the directions it turned through there, one after the other
            var turns = new List<float>();
            for (int i = 0; i + 1 < stops.Count; i++)
            {
                Pose2 a = stops[i].at, b = stops[i + 1].at;
                turns.Add(a.turn);
                if (a.Distance(b) < 0.01f) continue;
                bool b1 = Backs(a, b);
                float h = Heading(a, b);
                if (!Clear(a, b, b1 ? h + 180f : h, a.Distance(b)) && Clear(a, b, b1 ? h : h + 180f, a.Distance(b))) b1 = !b1;
                corners.Add(new Pose2(a.x, a.z, b1 ? h + 180f : h));
                back.Add(b1);
                via.Add(turns);
                turns = new List<float>();
            }
            Pose2 last = stops[stops.Count - 1].at, at = stops[0].at;
            var route = new List<Pose2> { at };
            for (int i = 0; i < corners.Count; i++)
            {
                Pose2 c = corners[i], next = i + 1 < corners.Count ? corners[i + 1] : last;
                Turn(route, c.turn, via[i]);
                // round the corner after this piece, if there is room and it goes on in the same direction
                bool rounded = false;
                float by = To(c.turn, next.turn);
                if (i + 1 < corners.Count && back[i] == back[i + 1] && Mathf.Abs(by) > 6f && Mathf.Abs(by) < 125f)
                {
                    Pose2 after = i + 2 < corners.Count ? corners[i + 2] : last;
                    float half = Mathf.Tan(Mathf.Abs(by) * 0.5f * Mathf.Deg2Rad), room = Mathf.Min(route[route.Count - 1].Distance(next) - 0.05f, next.Distance(after) * 0.5f);
                    foreach (float r in new[] { 2.2f, 1.5f, 1f, 0.65f })
                    {
                        if (r * half > room) continue;
                        List<Pose2> arc = Arc(next, c.turn, by, r, r * half, back[i]);
                        if (!arc.TrueForAll(p => shape.Fits(map, p))) continue;
                        Drive(route, arc[0]);
                        route.AddRange(arc);
                        rounded = true;
                        break;
                    }
                }
                if (!rounded) Drive(route, new Pose2(next.x, next.z, c.turn));
            }
            turns.Add(last.turn);
            Turn(route, last.turn, turns);
            return route;
        }

        static List<Pose2> Arc(Pose2 corner, float heading, float by, float r, float cut, bool back)
        {
            Pose2 p = new Pose2(corner.x, corner.z, heading).Moved(0f, back ? cut : -cut);
            var arc = new List<Pose2> { p };
            int n = Mathf.CeilToInt(Mathf.Abs(by) / 3f);
            float step = 2f * r * Mathf.Sin(Mathf.Abs(by) / n * 0.5f * Mathf.Deg2Rad) * (back ? -1f : 1f);
            for (int i = 0; i < n; i++)
            {
                p.turn += by / n * 0.5f;
                p = p.Moved(0f, step);
                p.turn += by / n * 0.5f;
                arc.Add(p);
            }
            return arc;
        }

        // Straight from one direction to the next, or the way the search turned here, which is known to be free.
        void Turn(List<Pose2> route, float to, List<float> via)
        {
            Pose2 p = route[route.Count - 1];
            if (!Spin(p, to)) foreach (float v in via) Around(route, v);
            Around(route, to);
        }

        static void Around(List<Pose2> route, float to)
        {
            Pose2 p = route[route.Count - 1];
            float from = p.turn, by = To(from, to);
            int n = Mathf.Abs(by) < 0.01f ? 0 : Mathf.CeilToInt(Mathf.Abs(by) / 3f);
            for (int i = 1; i <= n; i++) route.Add(new Pose2(p.x, p.z, from + by * i / n));
        }

        public static void Drive(List<Pose2> route, Pose2 to)
        {
            Pose2 p = route[route.Count - 1];
            int n = Mathf.CeilToInt(p.Distance(to) / 0.08f);
            for (int i = 1; i <= n; i++) route.Add(new Pose2(Mathf.Lerp(p.x, to.x, (float)i / n), Mathf.Lerp(p.z, to.z, (float)i / n), p.turn));
        }

        // The smallest number first.
        class Heap<T>
        {
            readonly List<T> what = new List<T>();
            readonly List<float> order = new List<float>();
            public int Count { get { return what.Count; } }

            public void Add(T t, float f)
            {
                int i = what.Count;
                what.Add(t);
                order.Add(f);
                while (i > 0 && order[(i - 1) / 2] > f)
                {
                    what[i] = what[(i - 1) / 2];
                    order[i] = order[(i - 1) / 2];
                    i = (i - 1) / 2;
                }
                what[i] = t;
                order[i] = f;
            }

            public T Take(out float f)
            {
                T top = what[0];
                f = order[0];
                int n = what.Count - 1;
                T t = what[n];
                float o = order[n];
                what.RemoveAt(n);
                order.RemoveAt(n);
                if (n == 0) return top;
                int i = 0;
                while (true)
                {
                    int k = 2 * i + 1;
                    if (k >= n) break;
                    if (k + 1 < n && order[k + 1] < order[k]) k++;
                    if (order[k] >= o) break;
                    what[i] = what[k];
                    order[i] = order[k];
                    i = k;
                }
                what[i] = t;
                order[i] = o;
                return top;
            }
        }
    }
}
