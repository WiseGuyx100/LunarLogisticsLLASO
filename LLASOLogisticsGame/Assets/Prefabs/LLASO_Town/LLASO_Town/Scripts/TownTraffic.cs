using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Town
{
    // Moves the cars and the people round the streets. Everything on one path goes at one speed, so nobody bumps into anybody.
    public class TownTraffic : MonoBehaviour
    {
        [System.Serializable]
        public class Rider
        {
            public Transform body, legLeft, legRight;
            public int path;
            public float start, speed;
        }

        [Tooltip("1 = normal, 0 = everything stands still")]
        public float speed = 1f;
        public List<Rider> riders = new List<Rider>();

        const float RoadHeight = 0.03f, PavementHeight = 0.15f, HipHeight = 0.82f, Stride = 1.35f;
        float[][] lengths;      // distance from the start of each path to each of its corners; last one is the whole loop
        double clock;           // double, so nothing starts to judder when the game has been open for hours

        void OnEnable() { Measure(); }

        void Update()
        {
            clock += (double)Time.deltaTime * speed;
            Place(clock);
        }

        void Measure()
        {
            lengths = new float[TownLayout.Paths.Length][];
            for (int p = 0; p < lengths.Length; p++)
            {
                Vector2[] c = TownLayout.Paths[p];
                lengths[p] = new float[c.Length + 1];
                for (int i = 0; i < c.Length; i++)
                    lengths[p][i + 1] = lengths[p][i] + Vector2.Distance(c[i], c[(i + 1) % c.Length]);
            }
        }

        // Puts everybody where they are after that many seconds. The builder uses it too, so the streets aren't empty in the editor.
        public void Place(double seconds)
        {
            if (lengths == null) Measure();
            foreach (Rider r in riders)
            {
                if (r.body == null) continue;
                bool walks = r.legLeft != null;
                float loop = lengths[r.path][lengths[r.path].Length - 1];
                float d = Mathf.Repeat((float)((r.start * loop + r.speed * seconds) % loop), loop);
                float half = walks ? 0.25f : 1.4f;                  // front and back axle: makes cars swing smoothly through a bend
                Vector2 front = Along(r.path, d + half), back = Along(r.path, d - half);
                Vector2 mid = (front + back) * 0.5f;
                Vector2 dir = front - back;

                float y = walks ? Pavement(r.path, d) : RoadHeight;
                if (walks)
                {
                    float phase = d / Stride * Mathf.PI * 2f;
                    float swing = Mathf.Sin(phase) * 26f;
                    r.legLeft.localRotation = Quaternion.Euler(swing, 0f, 0f);
                    r.legRight.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                    y -= (1f - Mathf.Cos(swing * Mathf.Deg2Rad)) * HipHeight;      // a stride lowers the hips a little
                }
                r.body.localPosition = new Vector3(mid.x, y, mid.y);
                if (dir.sqrMagnitude > 0.0001f)
                    r.body.localRotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, 0f);
            }
        }

        Vector2 Along(int path, float d)
        {
            float[] l = lengths[path];
            Vector2[] c = TownLayout.Paths[path];
            d = Mathf.Repeat(d, l[l.Length - 1]);
            int i = 0;
            while (i < c.Length - 1 && l[i + 1] < d) i++;
            return Vector2.Lerp(c[i], c[(i + 1) % c.Length], (d - l[i]) / Mathf.Max(0.001f, l[i + 1] - l[i]));
        }

        static float Pavement(int path, float d)
        {
            const float ramp = 0.3f;
            foreach (Vector3 dip in TownLayout.Dips[path])
            {
                if (d < dip.x - ramp || d > dip.y + ramp) continue;
                float edge = Mathf.Min(d - dip.x, dip.y - d);
                return Mathf.Lerp(PavementHeight, dip.z, Mathf.Clamp01(edge / ramp + 1f));
            }
            return PavementHeight;
        }
    }
}
