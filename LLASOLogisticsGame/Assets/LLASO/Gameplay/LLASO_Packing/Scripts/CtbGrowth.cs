using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Packing
{
    // How big an Adaptive CTB has to be for what is in it. It grows to the sides where the new thing needs room, so something small makes
    // it a little bigger, and something big a lot. First it stays as wide and deep as a 6U, then as big as a shelf of a rolling rack, and
    // after that there is no limit: it only gets higher.
    public static class CtbGrowth
    {
        static readonly float[] Wide = { 0.502f, 0.6f, 0.7f, 0.8f, 0.897f, 1.02f }, High = { 0.248f, 0.32f, 0.4f, 0.46f, 0.533f }, Deep = { 0.425f, 0.51f, 0.6f, 0.7f, 0.819f, 0.84f };
        public static readonly Vector3 Largest6U = new Vector3(0.897f, 0.533f, 0.819f), Shelf = new Vector3(1.02f, 0.533f, 0.84f);
        const float KgPerM3 = 507f;                     // the same as a full 1U. Heavy things make it grow too

        static List<Vector3> steps;

        // From small to big, and everything that fits in a 6U first.
        static List<Vector3> Steps
        {
            get
            {
                if (steps != null) return steps;
                steps = new List<Vector3>();
                foreach (float x in Wide) foreach (float y in High) foreach (float z in Deep) steps.Add(new Vector3(x, y, z));
                steps.Sort((a, b) => { int c = In(a, Largest6U) == In(b, Largest6U) ? 0 : In(a, Largest6U) ? -1 : 1; return c != 0 ? c : Volume(a).CompareTo(Volume(b)); });
                return steps;
            }
        }

        static float Volume(Vector3 s) { return s.x * s.y * s.z; }
        static bool In(Vector3 a, Vector3 b) { return a.x <= b.x + 0.0005f && a.y <= b.y + 0.0005f && a.z <= b.z + 0.0005f; }
        static bool Carries(Vector3 s, float kg) { return kg <= Volume(s) * KgPerM3 + 0.01f; }

        // One more thing. "spots" comes back with the places of all things, the new one last, and "size" is how big the CTB is then.
        public static Vector3 Add(Vector3 now, List<Spot> old, List<Vector3> sizes, Vector3 item, float kg, List<Spot> spots)
        {
            if (Carries(now, kg) && BagSpace.Add(now, old, sizes, item, spots)) return now;
            foreach (Vector3 s in Steps)
            {
                Vector3 to = Vector3.Max(s, now);
                if (Volume(to) <= Volume(now) || to != s && !In(now, Shelf) || !Carries(to, kg) || !BagSpace.Add(to, old, sizes, item, spots, false)) continue;
                return Tight(now, to, spots, kg);
            }
            foreach (Vector3 big in new[] { Largest6U, Shelf })                     // everything in it moves up a bit
                if (Carries(big, kg) && BagSpace.Add(big, old, sizes, item, spots)) return Tight(CtbKinds.All[0].size, big, spots, kg);

            float longest = Mathf.Max(item.x, Mathf.Max(item.y, item.z));
            Vector3 endless = Vector3.Max(now, new Vector3(Mathf.Max(Shelf.x, longest), Shelf.y, Shelf.z));
            for (int i = 0; i < 400; i++, endless.y += 0.12f)
                if (BagSpace.Add(endless, old, sizes, item, spots, false)) return Tight(now, endless, spots, 0f);
            spots.Clear();
            return now;
        }

        // After something was taken out: as small as it can be without moving the rest.
        public static Vector3 Around(List<Spot> spots, float kg)
        {
            Vector3 one = CtbKinds.All[0].size, need = Reach(one, spots);
            if (Carries(need, kg)) return need;
            foreach (Vector3 s in Steps) if (In(need, s) && Carries(s, kg)) return Tight(one, s, spots, kg);
            return need;
        }

        static Vector3 Reach(Vector3 atLeast, List<Spot> spots)
        {
            foreach (Spot s in spots) atLeast = Vector3.Max(atLeast, s.Max);
            return atLeast;
        }

        // The step was a rough guess. This is only as big as it has to be, for the room and for the weight.
        static Vector3 Tight(Vector3 atLeast, Vector3 step, List<Spot> spots, float kg)
        {
            Vector3 need = Reach(atLeast, spots);
            for (int i = 0; i < 10; i++)
            {
                Vector3 s = Vector3.Lerp(need, Vector3.Max(need, step), i / 10f);
                if (Carries(s, kg)) return s;
            }
            return Vector3.Max(need, step);
        }
    }
}
