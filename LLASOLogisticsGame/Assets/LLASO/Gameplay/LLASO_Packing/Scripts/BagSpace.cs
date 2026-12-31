using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Packing
{
    // Where one thing lies in the bag. Measured from the bag's lowest left back corner.
    public struct Spot
    {
        public Vector3 min, size;       // size as it lies there
        public int turn;                // index in BagSpace.Turns
        public Vector3 Max { get { return min + size; } }
        public Vector3 Middle { get { return min + size * 0.5f; } }
    }

    // Finds room in a bag for boxes of any size, by their real sizes. Knows nothing about the game.
    public static class BagSpace
    {
        const float Slack = 0.0005f;        // half a millimetre, so rounding never keeps something out

        // The six ways to lay a box down. The first two keep it upright.
        // It lies where it belongs. Then nothing is moved any more, because Unity works on everything that a script moves.
        public static bool Lies(Transform t, Vector3 place, Quaternion turn)
        {
            return (t.localPosition - place).sqrMagnitude < 1e-9f && Mathf.Abs(Quaternion.Dot(t.localRotation, turn)) > 0.999999f;
        }

        public static readonly Quaternion[] Turns =
        {
            Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(90f, 0f, 0f),
            Quaternion.Euler(0f, 0f, 90f), Quaternion.Euler(90f, 90f, 0f), Quaternion.Euler(0f, 90f, 90f),
        };

        public static Vector3 Turned(Vector3 size, int turn)
        {
            Vector3 x = Turns[turn] * new Vector3(size.x, 0f, 0f), y = Turns[turn] * new Vector3(0f, size.y, 0f), z = Turns[turn] * new Vector3(0f, 0f, size.z);
            return new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                               Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
        }

        public static bool FitsEmpty(Vector3 bag, Vector3 item)
        {
            Spot spot;
            return Find(bag, new List<Spot>(), item, false, out spot);
        }

        // Room for one more. First without touching the rest; when that fails everything is laid out again, big things first.
        // "tidy" = false leaves that second try out: with dozens of things in there it takes too long for one frame.
        // "result" has the spots of the old things in the same order, then the new one.
        public static bool Add(Vector3 bag, List<Spot> now, List<Vector3> sizes, Vector3 item, List<Spot> result, bool tidy = true)
        {
            result.Clear();
            float volume = item.x * item.y * item.z;
            foreach (Vector3 s in sizes) volume += s.x * s.y * s.z;
            if (volume > bag.x * bag.y * bag.z * 1.001f) return false;

            Spot spot;
            if (Find(bag, now, item, false, out spot) || Find(bag, now, item, true, out spot))
            {
                result.AddRange(now);
                result.Add(spot);
                return true;
            }
            if (sizes.Count == 0 || !tidy) return false;

            var all = new List<Vector3>(sizes);
            all.Add(item);
            for (int way = 0; way < 8; way++)
                if (LayOut(bag, all, way, result)) return true;
            result.Clear();
            return false;
        }

        static bool LayOut(Vector3 bag, List<Vector3> sizes, int way, List<Spot> result)
        {
            var order = new List<int>();
            for (int i = 0; i < sizes.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int c = Weight(sizes[b], way / 2).CompareTo(Weight(sizes[a], way / 2));
                return c != 0 ? c : a.CompareTo(b);
            });
            var placed = new List<Spot>();
            var byItem = new Spot[sizes.Count];
            foreach (int i in order)
            {
                Spot spot;
                if (!Find(bag, placed, sizes[i], way % 2 == 1, out spot)) return false;
                placed.Add(spot);
                byItem[i] = spot;
            }
            result.Clear();
            result.AddRange(byItem);
            return true;
        }

        static float Weight(Vector3 s, int way)
        {
            float longest = Mathf.Max(s.x, Mathf.Max(s.y, s.z)), shortest = Mathf.Min(s.x, Mathf.Min(s.y, s.z)), volume = s.x * s.y * s.z;
            return way == 0 ? volume : way == 1 ? longest : way == 2 ? volume / shortest : shortest;
        }

        // The lowest free spot, against the back and the left. byTop looks at how high the item would reach instead.
        static bool Find(Vector3 bag, List<Spot> placed, Vector3 item, bool byTop, out Spot best)
        {
            best = new Spot();
            float bestScore = float.PositiveInfinity;
            for (int t = 0; t < Turns.Length; t++)
            {
                Vector3 size = Turned(item, t);
                if (size.x > bag.x + Slack || size.y > bag.y + Slack || size.z > bag.z + Slack) continue;
                for (int i = -1; i < placed.Count * 3; i++)
                {
                    Spot s = new Spot { size = size, turn = t };
                    if (i >= 0)
                    {
                        Spot by = placed[i / 3];
                        Vector3 max = by.Max;
                        s.min = i % 3 == 0 ? new Vector3(max.x, by.min.y, by.min.z) : i % 3 == 1 ? new Vector3(by.min.x, max.y, by.min.z)
                                                                                                 : new Vector3(by.min.x, by.min.y, max.z);
                    }
                    if (!Free(bag, placed, s)) continue;
                    for (int push = 0; push < 2; push++)            // nothing floats, and nothing leaves a gap it doesn't need
                    {
                        s.min.y = Slide(placed, s, 1);
                        s.min.z = Slide(placed, s, 2);
                        s.min.x = Slide(placed, s, 0);
                    }
                    s.min.y = Slide(placed, s, 1);
                    float score = (byTop ? s.min.y + size.y : s.min.y) * 100f + s.min.z + s.min.x * 0.1f + t * 0.0001f;
                    if (score >= bestScore) continue;
                    bestScore = score;
                    best = s;
                }
            }
            return bestScore < float.PositiveInfinity;
        }

        static bool Free(Vector3 bag, List<Spot> placed, Spot s)
        {
            Vector3 max = s.Max;
            if (max.x > bag.x + Slack || max.y > bag.y + Slack || max.z > bag.z + Slack) return false;
            foreach (Spot p in placed)
                if (Over(p, s, 0) && Over(p, s, 1) && Over(p, s, 2)) return false;
            return true;
        }

        static float Slide(List<Spot> placed, Spot s, int axis)
        {
            float stop = 0f;
            int a = (axis + 1) % 3, b = (axis + 2) % 3;
            foreach (Spot p in placed)
            {
                float end = p.min[axis] + p.size[axis];
                if (end <= s.min[axis] + Slack && end > stop && Over(p, s, a) && Over(p, s, b)) stop = end;
            }
            return stop;
        }

        static bool Over(Spot p, Spot s, int axis)
        {
            return p.min[axis] < s.min[axis] + s.size[axis] - Slack && s.min[axis] < p.min[axis] + p.size[axis] - Slack;
        }
    }
}
