using System.Collections.Generic;
using LLASO.Packing;
using UnityEngine;

namespace LLASO.Loading
{
    // One box on a shelf, by its real size.
    public class Boxed
    {
        public Vector3 size;            // the way it is made: width, height, depth
        public bool upright;            // CTBs stay upright, so their labels can be read. Tanks and water may lie on any side.
        public Vector3 min;             // where it stands: measured from the shelf's lowest left back corner
        public int turn;                // index in BagSpace.Turns

        public Vector3 Turned { get { return BagSpace.Turned(size, turn); } }
        public Vector3 Max { get { return min + Turned; } }
        public Vector3 Middle { get { return min + Turned * 0.5f; } }
        public Boxed Copy() { return (Boxed)MemberwiseClone(); }
    }

    // Finds a place on a shelf. Boxes stand on the shelf or on each other, never half in the air. Knows nothing about the game.
    public static class RackSpace
    {
        const float Slack = 0.0005f, Gap = 0.004f, Support = 0.6f;     // at least this part of its floor stands on something

        // Finds room for one more. When it doesn't fit next to the others, they are all put down again in a better order.
        // Returns where everything goes, the new one last, or null. The boxes that are passed in aren't changed.
        public static List<Boxed> Add(Vector3 shelf, List<Boxed> now, Boxed extra)
        {
            var all = new List<Boxed>();
            foreach (Boxed b in now) all.Add(b.Copy());
            Boxed one = extra.Copy();
            if (Place(shelf, all, one, 0)) { all.Add(one); return all; }
            if (now.Count == 0) return null;
            all.Add(one);
            return Tidy(shelf, all);
        }

        // Puts all of them down again, the big ones first. The answer has the same order as the question.
        public static List<Boxed> Tidy(Vector3 shelf, List<Boxed> boxes)
        {
            for (int way = 0; way < 12; way++)
            {
                var order = new List<int>();
                for (int i = 0; i < boxes.Count; i++) order.Add(i);
                order.Sort((a, b) =>
                {
                    int c = Weight(boxes[b].size, way / 3).CompareTo(Weight(boxes[a].size, way / 3));
                    return c != 0 ? c : a.CompareTo(b);
                });
                var placed = new List<Boxed>();
                var result = new Boxed[boxes.Count];
                foreach (int i in order)
                {
                    Boxed b = boxes[i].Copy();
                    if (!Place(shelf, placed, b, way % 3)) break;
                    placed.Add(b);
                    result[i] = b;
                }
                if (placed.Count == boxes.Count) return new List<Boxed>(result);
            }
            return null;
        }

        static float Weight(Vector3 s, int way)
        {
            float volume = s.x * s.y * s.z;
            return way == 0 ? volume : way == 1 ? s.x * s.z : way == 2 ? Mathf.Max(s.x, Mathf.Max(s.y, s.z)) : s.y;
        }

        // The lowest place, then the one closest to the back, then the most to the left.
        // "turned" 1 likes them narrow, 2 likes them shallow.
        static bool Place(Vector3 shelf, List<Boxed> placed, Boxed box, int turned)
        {
            float best = float.PositiveInfinity;
            Vector3 bestMin = Vector3.zero;
            int bestTurn = 0;
            for (int t = 0; t < (box.upright ? 2 : BagSpace.Turns.Length); t++)
            {
                Vector3 s = BagSpace.Turned(box.size, t);
                if (s.x > shelf.x + Slack || s.y > shelf.y + Slack || s.z > shelf.z + Slack) continue;
                var xs = new List<float> { 0f, shelf.x - s.x };
                var ys = new List<float> { 0f };
                var zs = new List<float> { 0f, shelf.z - s.z };
                foreach (Boxed p in placed)
                {
                    Vector3 max = p.Max;
                    xs.Add(max.x + Gap); xs.Add(p.min.x); xs.Add(p.min.x - Gap - s.x);
                    ys.Add(max.y);
                    zs.Add(p.min.z - Gap - s.z); zs.Add(max.z - s.z); zs.Add(max.z + Gap);
                }
                foreach (float y in ys)
                {
                    if (y + s.y > shelf.y + Slack) continue;
                    foreach (float z in zs)
                    {
                        if (z < -Slack || z + s.z > shelf.z + Slack) continue;
                        foreach (float x in xs)
                        {
                            if (x < -Slack || x + s.x > shelf.x + Slack) continue;
                            float score = y * 100f + z + x * 0.1f + t * 0.001f + (turned == 1 ? s.x * 0.05f : turned == 2 ? s.z * 0.05f : 0f);
                            Vector3 min = new Vector3(Mathf.Max(0f, x), y, Mathf.Max(0f, z));
                            if (score >= best || !Free(placed, min, s) || !Stands(placed, min, s)) continue;
                            best = score;
                            bestMin = min;
                            bestTurn = t;
                        }
                    }
                }
            }
            if (float.IsPositiveInfinity(best)) return false;
            box.min = bestMin;
            box.turn = bestTurn;
            return true;
        }

        static bool Free(List<Boxed> placed, Vector3 min, Vector3 s)
        {
            foreach (Boxed p in placed)
            {
                Vector3 max = p.Max;
                if (Over(p.min.x, max.x, min.x, min.x + s.x) > Slack && Over(p.min.y, max.y, min.y, min.y + s.y) > Slack &&
                    Over(p.min.z, max.z, min.z, min.z + s.z) > Slack) return false;
            }
            return true;
        }

        static bool Stands(List<Boxed> placed, Vector3 min, Vector3 s)
        {
            if (min.y < Slack) return true;
            float under = 0f;
            foreach (Boxed p in placed)
            {
                Vector3 max = p.Max;
                if (Mathf.Abs(max.y - min.y) > Slack) continue;
                under += Mathf.Max(0f, Over(p.min.x, max.x, min.x, min.x + s.x)) * Mathf.Max(0f, Over(p.min.z, max.z, min.z, min.z + s.z));
            }
            return under >= s.x * s.z * Support;
        }

        static float Over(float a0, float a1, float b0, float b1) { return Mathf.Min(a1, b1) - Mathf.Max(a0, b0); }
    }
}
