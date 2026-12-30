using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Loading;
using LLASO.OpenArea;
using LLASO.Orders;
using UnityEngine;

namespace LLASO.Robots
{
    // Where a robot stands, seen from above: metres, and degrees from +Z like Unity's rotation around Y.
    public struct Pose2
    {
        public float x, z, turn;
        public Pose2(float x, float z, float turn) { this.x = x; this.z = z; this.turn = turn; }
        public Vector3 Forward { get { float a = turn * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); } }
        public Vector3 At(float y) { return new Vector3(x, y, z); }
        public Quaternion Rotation { get { return Quaternion.Euler(0f, turn, 0f); } }
        // "right" and "ahead" in metres, seen from this place
        public Pose2 Moved(float right, float ahead)
        {
            float a = turn * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a);
            return new Pose2(x + right * c + ahead * s, z - right * s + ahead * c, turn);
        }
        public float Distance(Pose2 o) { return Mathf.Sqrt((x - o.x) * (x - o.x) + (z - o.z) * (z - o.z)); }
        public static Pose2 Of(Transform t) { return Of(t.position, t.forward); }
        public static Pose2 Of(Vector3 at, Vector3 forward) { return new Pose2(at.x, at.z, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg); }
    }

    // A box on the floor, seen from above.
    public struct Block
    {
        public Pose2 at;                // its middle
        public float halfWide, halfLong;
        public Block(Pose2 at, float wide, float length) { this.at = at; halfWide = wide * 0.5f; halfLong = length * 0.5f; }

        public float Away(float x, float z)
        {
            float a = at.turn * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), dx = x - at.x, dz = z - at.z;
            float right = Mathf.Max(0f, Mathf.Abs(dx * c - dz * s) - halfWide), ahead = Mathf.Max(0f, Mathf.Abs(dx * s + dz * c) - halfLong);
            return Mathf.Sqrt(right * right + ahead * ahead);
        }

        // The same box for a robot that stands at "p".
        public Block For(Pose2 p) { Block b = this; b.at = p.Moved(at.x, at.z); b.at.turn = p.turn + at.turn; return b; }

        // Is there less than "gap" between these two?
        public static bool Touch(Block a, Block b, float gap) { return Gap(a, b) < gap; }

        // The metres between them. Below zero, that is how deep they are in each other.
        public static float Gap(Block a, Block b)
        {
            float most = float.NegativeInfinity;
            Vector3 between = b.at.At(0f) - a.at.At(0f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = new Pose2(0f, 0f, (i < 2 ? a.at.turn : b.at.turn) + i % 2 * 90f).Forward;
                most = Mathf.Max(most, Mathf.Abs(Vector3.Dot(between, way)) - a.Half(way) - b.Half(way));
            }
            return most;
        }

        float Half(Vector3 way)
        {
            float ahead = Mathf.Abs(Vector3.Dot(at.Forward, way));
            return halfLong * ahead + halfWide * Mathf.Sqrt(Mathf.Max(0f, 1f - ahead * ahead));
        }
    }

    // The floor plan the robots plan their routes on, in squares of 10 cm. It is measured from the scene's own colliders once,
    // when the game runs, so it always fits the building. What can move (carts, boxes, robots) is drawn in again for every route.
    public class RobotMap
    {
        public const float Cell = 0.1f;
        const float Low = 0.09f;                            // everything between here and "high" is in the way. Door sills are lower
        public readonly float high;
        const int Tile = 32, Far = 60000;

        public readonly int wide, deep;
        public readonly float left, bottom, floor;
        readonly bool[] walls;
        readonly ushort[] near;                             // how far it is to the nearest obstacle, 3 = one square
        bool[] reached;
        readonly Collider[] found = new Collider[48];
        readonly Dictionary<Collider, bool> stays = new Dictionary<Collider, bool>();
        readonly HashSet<Transform> curtains = new HashSet<Transform>();

        public bool Ready { get; private set; }

        public RobotMap(Bounds area, float floor, float high = 1.45f)       // a taller robot needs a higher map
        {
            this.high = high;
            this.floor = floor;
            left = area.min.x;
            bottom = area.min.z;
            wide = (Mathf.CeilToInt(area.size.x / Cell) / Tile + 1) * Tile;
            deep = (Mathf.CeilToInt(area.size.z / Cell) / Tile + 1) * Tile;
            walls = new bool[wide * deep];
            near = new ushort[wide * deep];
        }

        // ---------------------------------------------------------------- measuring the building

        // Takes a few seconds, a small piece in every frame.
        public IEnumerator Measure()
        {
            foreach (OpenAreaDoor d in Object.FindObjectsByType<OpenAreaDoor>(FindObjectsSortMode.None)) if (d.part != null) curtains.Add(d.part);
            while (turn != null && turn != this && Time.frameCount - lastTurn < 4 && Time.frameCount >= lastTurn) yield return null;       // one robot after the other, for the frame rate
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int z = 0; z < deep; z += Tile)
                for (int x = 0; x < wide; x += Tile)
                {
                    turn = this;
                    lastTurn = Time.frameCount;
                    Look(x, z, Tile);
                    if (clock.ElapsedMilliseconds < 4) continue;
                    yield return null;
                    clock.Restart();
                }
            Ready = true;
            turn = null;
        }

        static RobotMap turn;                               // the one that is measured now
        static int lastTurn;

        // A whole tile at once if it is empty, or in four parts, down to one square.
        void Look(int x, int z, int size)
        {
            float half = size * Cell * 0.5f;
            Vector3 middle = new Vector3(left + x * Cell + half, floor + (Low + high) * 0.5f, bottom + z * Cell + half);
            int n = Physics.OverlapBoxNonAlloc(middle, new Vector3(half, (high - Low) * 0.5f, half), found, Quaternion.identity);
            bool any = n == found.Length && size > 1;       // there may be more than we can see
            for (int i = 0; i < n && !any; i++) any = Stays(found[i]);
            if (!any) return;
            if (size == 1) { walls[z * wide + x] = true; return; }
            int h = size / 2;
            Look(x, z, h);
            Look(x + h, z, h);
            Look(x, z + h, h);
            Look(x + h, z + h, h);
        }

        // Part of the building, or something that can move or open?
        bool Stays(Collider c)
        {
            bool yes;
            if (stays.TryGetValue(c, out yes)) return yes;
            yes = !c.isTrigger && !(c is CharacterController) && c.attachedRigidbody == null && c.GetComponentInParent<SupplyCart>() == null &&
                  c.GetComponentInParent<CargoRack>() == null && c.GetComponentInParent<DeliveryTruck>() == null && c.GetComponentInParent<ItemInfo>() == null && c.GetComponentInParent<CharacterController>() == null;
            for (Transform t = c.transform; yes && t != null; t = t.parent) if (curtains.Contains(t)) yes = false;
            return stays[c] = yes;
        }

        public bool Knows(float x, float z) { return x > left + 0.5f && z > bottom + 0.5f && x < left + wide * Cell - 0.5f && z < bottom + deep * Cell - 0.5f; }

        public bool Wall(float x, float z)
        {
            int i = Mathf.FloorToInt((x - left) / Cell), k = Mathf.FloorToInt((z - bottom) / Cell);
            return i < 0 || k < 0 || i >= wide || k >= deep || walls[k * wide + i];
        }

        // ---------------------------------------------------------------- for one route

        // Draws the things that can move, and works out for every square how much room there is around it.
        public IEnumerator Draw(List<Block> things)
        {
            for (int i = 0; i < near.Length; i++) near[i] = walls[i] ? (ushort)0 : (ushort)Far;
            foreach (Block b in things)
            {
                float reach = Mathf.Sqrt(b.halfWide * b.halfWide + b.halfLong * b.halfLong) + Cell;
                int x0 = Mathf.Max(0, X(b.at.x - reach)), x1 = Mathf.Min(wide - 1, X(b.at.x + reach)), z0 = Mathf.Max(0, Z(b.at.z - reach)), z1 = Mathf.Min(deep - 1, Z(b.at.z + reach));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                        if (b.Away(left + (x + 0.5f) * Cell, bottom + (z + 0.5f) * Cell) < Cell * 0.5f) near[z * wide + x] = 0;
            }
            yield return null;
            for (int x = 0; x < wide; x++) near[x] = near[(deep - 1) * wide + x] = 0;           // the map ends here
            for (int z = 0; z < deep; z++) near[z * wide] = near[z * wide + wide - 1] = 0;
            for (int z = 1; z < deep - 1; z++)
                for (int x = 1, i = z * wide + 1; x < wide - 1; x++, i++)
                    near[i] = Least(near[i], near[i - 1] + 3, near[i - wide] + 3, near[i - wide - 1] + 4, near[i - wide + 1] + 4);
            yield return null;
            for (int z = deep - 2; z > 0; z--)
                for (int x = wide - 2, i = z * wide + x; x > 0; x--, i--)
                    near[i] = Least(near[i], near[i + 1] + 3, near[i + wide] + 3, near[i + wide + 1] + 4, near[i + wide - 1] + 4);
            yield return null;
        }

        // ---- where other robots are driving: free, but better to stay away from, in squares of 0.4 m

        const float Wide = 0.4f;
        readonly Dictionary<int, bool> busy = new Dictionary<int, bool>();

        public void Clear() { busy.Clear(); }
        public bool AnyBusy { get { return busy.Count > 0; } }

        public void Busy(Pose2 p, float round)
        {
            int n = Mathf.CeilToInt(round / Wide), x = Mathf.FloorToInt((p.x - left) / Wide), z = Mathf.FloorToInt((p.z - bottom) / Wide);
            for (int i = -n; i <= n; i++)
                for (int k = -n; k <= n; k++)
                    if ((i * i + k * k) * Wide * Wide <= round * round) busy[(z + k) * 4096 + x + i] = true;
        }

        public bool IsBusy(float x, float z) { return busy.Count > 0 && busy.ContainsKey(Mathf.FloorToInt((z - bottom) / Wide) * 4096 + Mathf.FloorToInt((x - left) / Wide)); }

        static ushort Least(int a, int b, int c, int d, int e)
        {
            if (b < a) a = b;
            if (c < a) a = c;
            if (d < a) a = d;
            if (e < a) a = e;
            return (ushort)a;
        }

        int X(float x) { return Mathf.FloorToInt((x - left) / Cell); }
        int Z(float z) { return Mathf.FloorToInt((z - bottom) / Cell); }

        // Metres of free floor around a point. A little less than the truth, never more.
        public float Room(float x, float z)
        {
            int i = (int)((x - left) / Cell), k = (int)((z - bottom) / Cell);
            if (x < left || z < bottom || i >= wide || k >= deep) return 0f;
            return near[k * wide + i] * (Cell / 3.17f) - Cell * 0.5f;
        }

        // Marks every place that something this wide can get to from here. Reached is only a first sieve: it knows no corners.
        public void Spread(float x, float z, float half)
        {
            if (reached == null) reached = new bool[walls.Length];
            System.Array.Clear(reached, 0, reached.Length);
            if (!Knows(x, z)) return;                           // it stands outside of the floor plan
            ushort need = (ushort)((half + Cell * 0.5f) * 3.17f / Cell);
            var next = new Queue<int>();
            int first = Z(z) * wide + X(x);
            if (near[first] < need) need = (ushort)(near[first] * 0.9f);         // it stands close to something now, and must get away from there
            reached[first] = true;
            next.Enqueue(first);
            while (next.Count > 0)
            {
                int i = next.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int n = i + (k == 0 ? 1 : k == 1 ? -1 : k == 2 ? wide : -wide);
                    if (n < 0 || n >= reached.Length || reached[n] || near[n] < need) continue;
                    reached[n] = true;
                    next.Enqueue(n);
                }
            }
        }

        public bool Reached(float x, float z) { return reached != null && Knows(x, z) && reached[Z(z) * wide + X(x)]; }
    }

    // The shape of a robot, with or without what it pushes. Made of a few boxes, seen from the robot's middle.
    public class Shape
    {
        const float Step = 0.2f;
        readonly List<Vector2> points = new List<Vector2>();        // right and ahead
        public readonly List<Block> boxes = new List<Block>();
        public readonly float margin;
        public float Reach { get; private set; }                    // to the farthest corner
        public float Slim { get; private set; }                     // half the width of the robot, which comes first

        public Shape(float margin, params Block[] parts)
        {
            this.margin = margin;
            Slim = Mathf.Min(parts[0].halfWide, parts[0].halfLong);
            foreach (Block b in parts)
            {
                boxes.Add(b);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Reach = Mathf.Max(Reach, new Vector2(b.at.x + sx * b.halfWide, b.at.z + sz * b.halfLong).magnitude);
                int nx = Mathf.Max(1, Mathf.CeilToInt(2f * b.halfWide / Step)), nz = Mathf.Max(1, Mathf.CeilToInt(2f * b.halfLong / Step));
                float dx = 2f * b.halfWide / nx, dz = 2f * b.halfLong / nz;
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                        if (i == 0 || k == 0 || i == nx - 1 || k == nz - 1 || (i % 2 == 0 && k % 2 == 0))
                            points.Add(new Vector2(b.at.x - b.halfWide + (i + 0.5f) * dx, b.at.z - b.halfLong + (k + 0.5f) * dz));
            }
        }

        // The same without the extra room around it.
        public Shape Tight() { return new Shape(margin - 0.09f, boxes.ToArray()); }

        // Only looks at the building itself, square by square, not at what can move.
        public bool FitsWalls(RobotMap map, Pose2 p)
        {
            foreach (Block b in boxes)
            {
                int nx = Mathf.CeilToInt(b.halfWide * 2f / 0.09f), nz = Mathf.CeilToInt(b.halfLong * 2f / 0.09f);
                for (int i = 0; i <= nx; i++)
                    for (int k = 0; k <= nz; k++)
                    {
                        Pose2 q = p.Moved(b.at.x + b.halfWide * (2f * i / nx - 1f), b.at.z + b.halfLong * (2f * k / nz - 1f));
                        if (map.Wall(q.x, q.z)) return false;
                    }
            }
            return true;
        }

        public bool Fits(RobotMap map, Pose2 p)
        {
            float room = map.Room(p.x, p.z);
            if (room > Reach + margin) return true;
            if (room < Slim * 0.7f) return false;
            float a = p.turn * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), need = Step * 0.7072f + margin;
            foreach (Vector2 q in points)
                if (map.Room(p.x + q.x * c + q.y * s, p.z - q.x * s + q.y * c) < need) return false;
            return true;
        }

        // How far a point on the floor is from it.
        public float Away(Pose2 at, float x, float z)
        {
            float best = float.PositiveInfinity;
            foreach (Block b in boxes)
            {
                Pose2 p = at.Moved(b.at.x, b.at.z);
                p.turn = at.turn;
                best = Mathf.Min(best, new Block(p, b.halfWide * 2f, b.halfLong * 2f).Away(x, z));
            }
            return best;
        }
    }
}
