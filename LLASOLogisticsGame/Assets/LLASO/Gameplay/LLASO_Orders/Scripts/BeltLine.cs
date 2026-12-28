using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Orders
{
    // One supply riding the line. The scene object that shows it is in "item".
    public class BeltLoad
    {
        public BeltTrack track, from;   // where it is, and the track it came from
        public float s, half, wide;     // distance along the track, half its own length and half its width (metres)
        public bool cold;               // picks the way at the sorter
        public bool passed;             // may go past "stopAt"
        public float exitAt = float.PositiveInfinity;   // on the last track: stops here, until something takes it off (the carts)
        public SupplyItem item;
    }

    // One stretch of conveyor: a line of points that loads travel along, front one first in "loads".
    public class BeltTrack
    {
        public readonly List<BeltLoad> loads = new List<BeltLoad>();
        public readonly List<BeltTrack> into = new List<BeltTrack>();    // the track after this one (at the sorter: red, then cold)
        public readonly List<BeltTrack> feeds = new List<BeltTrack>();   // the tracks that end where this one starts
        public float gate = float.PositiveInfinity;                      // loads wait in front of this distance (closed truck door)
        public float stopAt = float.PositiveInfinity;                    // the middle of a load stops here until it has passed (Alpha)
        public BeltTrack lastServed;                                     // whose turn it was at the merge

        readonly Vector3[] points;
        readonly float[] at;

        public float Length { get { return at[at.Length - 1]; } }
        public BeltLoad Last { get { return loads.Count > 0 ? loads[loads.Count - 1] : null; } }

        public BeltTrack(params Vector3[] points)
        {
            this.points = points;
            at = new float[points.Length];
            for (int i = 1; i < points.Length; i++) at[i] = at[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        }

        // Makes the last stretch longer, or shorter.
        public void EndAt(float length)
        {
            int last = points.Length - 1;
            points[last] = points[last - 1] + (points[last] - points[last - 1]).normalized * (length - at[last - 1]);
            at[last] = length;
        }

        public void LeadsTo(BeltTrack next)
        {
            into.Add(next);
            next.feeds.Add(this);
        }

        public BeltTrack NextFor(BeltLoad load)
        {
            return into.Count == 0 ? null : into[load.cold && into.Count > 1 ? 1 : 0];
        }

        public Vector3 Point(float s)
        {
            int i = 1;
            while (i < at.Length - 1 && s > at[i]) i++;
            return Vector3.LerpUnclamped(points[i - 1], points[i], (s - at[i - 1]) / (at[i] - at[i - 1]));
        }

        // Which way the track runs there, seen from above.
        public Vector3 Heading(float s)
        {
            int i = 1;
            while (i < at.Length - 1 && s > at[i]) i++;
            Vector3 d = points[i] - points[i - 1];
            d.y = 0f;
            return d.normalized;
        }

        // The point on the track closest to a place in the world. Returns how far away it is.
        public float Nearest(Vector3 place, out float s)
        {
            float best = float.PositiveInfinity;
            s = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 d = points[i] - points[i - 1];
                float k = Mathf.Clamp01(Vector3.Dot(place - points[i - 1], d) / d.sqrMagnitude);
                float away = Vector3.Distance(place, points[i - 1] + d * k);
                if (away >= best) continue;
                best = away;
                s = at[i - 1] + (at[i] - at[i - 1]) * k;
            }
            return best;
        }

        // How far along the track one of its own points is.
        public float DistanceOf(int point) { return at[point]; }
    }

    // Moves every load along the conveyors. Nothing can jam, because nothing is left to chance: a load only moves into
    // space that is really free, loads queue up behind each other, and where two belts join they take turns.
    public class BeltLine
    {
        public float speed = 0.8f;      // metres per second
        public float gap = 0.12f;       // space between two loads
        const float Hold = 0.55f;       // loads stop this far before a merge or the sorter until the way is clear
        const float Clear = 0.5f;       // and it is clear once the last load is this far past it
        const float Round = 0.35f;      // how widely loads take the corners

        readonly List<BeltTrack> tracks = new List<BeltTrack>();

        public IEnumerable<BeltTrack> Tracks { get { return tracks; } }

        // Add the end of the line first, so the loads in front make room before the ones behind them move.
        public BeltTrack Add(BeltTrack t) { tracks.Add(t); return t; }

        public bool HasRoom(BeltTrack t, float half)
        {
            return t.Last == null || t.Last.s - t.Last.half >= 2f * half + gap;
        }

        public void Put(BeltTrack t, BeltLoad load, float s)
        {
            load.track = t;
            load.from = null;
            load.s = s;
            t.loads.Add(load);
        }

        // Puts something back on the line where it lies, if there is a big enough gap in the queue. Never at a merge or the sorter.
        public bool TryJoin(BeltLoad load, Vector3 place)
        {
            BeltTrack track = null;
            float best = 0.4f, s = 0f;
            foreach (BeltTrack t in tracks)
            {
                float along, away = t.Nearest(place, out along);
                if (away >= best) continue;
                best = away;
                track = t;
                s = along;
            }
            if (track == null) return false;

            load.track = track;
            load.from = null;
            BeltTrack next = track.NextFor(load);
            if (next == null) s = Mathf.Min(s, track.Length - load.half);
            load.s = s;

            int i = 0;
            while (i < track.loads.Count && track.loads[i].s >= s) i++;
            if (i > 0 && s > Behind(track.loads[i - 1], 0f, load)) return false;
            if (i == 0 && next != null)
            {
                if ((track.into.Count > 1 || next.feeds.Count > 1) && s + load.half > track.Length - Hold) return false;
                if (next.Last != null && s > Behind(next.Last, track.Length, load)) return false;
            }
            if (i < track.loads.Count)
            {
                if (track.loads[i].s > Behind(load, 0f, track.loads[i])) return false;
            }
            else
            {
                foreach (BeltTrack feed in track.feeds)
                {
                    if ((track.feeds.Count > 1 || feed.into.Count > 1) && s - load.half < Clear) return false;
                    if (feed.loads.Count > 0 && feed.NextFor(feed.loads[0]) == track &&
                        feed.loads[0].s > Behind(load, feed.Length, feed.loads[0])) return false;
                }
            }
            track.loads.Insert(i, load);
            return true;
        }

        public void Remove(BeltLoad load) { load.track.loads.Remove(load); }

        public void Step(float dt)
        {
            foreach (BeltTrack t in tracks)
                for (int i = 0; i < t.loads.Count; i++)
                {
                    BeltLoad load = t.loads[i];
                    float limit = i > 0 ? Behind(t.loads[i - 1], 0f, load) : FrontLimit(t, load);
                    if (load.s + load.half <= t.gate) limit = Mathf.Min(limit, t.gate - load.half);
                    if (!load.passed && load.s <= t.stopAt) limit = Mathf.Min(limit, t.stopAt);
                    if (t.into.Count == 0) limit = Mathf.Min(limit, load.exitAt);
                    load.s = Mathf.Max(load.s, Mathf.Min(load.s + speed * dt, limit));

                    BeltTrack next = t.NextFor(load);
                    if (next == null || load.s < t.Length) continue;
                    load.s -= t.Length;
                    load.from = t;
                    load.track = next;
                    t.loads.RemoveAt(i--);
                    next.loads.Add(load);
                }
        }

        float Behind(BeltLoad front, float offset, BeltLoad load)
        {
            float space = gap;
            if (Vector3.Dot(Heading(front, Round), Heading(load, -Round)) < 0.99f) space += front.wide + load.wide;    // a corner: leave room to turn
            return offset + front.s - front.half - space - load.half;
        }

        float FrontLimit(BeltTrack t, BeltLoad load)
        {
            BeltTrack next = t.NextFor(load);
            if (next == null) return t.Length - load.half;                  // end of the line
            float limit = next.Last != null ? Behind(next.Last, t.Length, load) : float.PositiveInfinity;
            float hold = t.Length - load.half - Hold;
            if (load.s <= hold + 0.0001f && !MayEnter(t, next, hold - load.s)) limit = Mathf.Min(limit, hold);
            return limit;
        }

        // Merges and the sorter: one belt at a time.
        bool MayEnter(BeltTrack t, BeltTrack next, float distance)
        {
            foreach (BeltTrack other in t.into)                             // the load before this one went the other way
                if (other != next && other.Last != null && other.Last.s - other.Last.half < Clear) return false;
            if (next.feeds.Count < 2) return true;

            foreach (BeltLoad l in next.loads)
                if (l.from != t && l.s - l.half < Clear) return false;
            bool othersWait = false;
            foreach (BeltTrack other in next.feeds)
            {
                if (other == t || other.loads.Count == 0) continue;
                BeltLoad l = other.loads[0];
                float left = other.Length - l.half - Hold - l.s;
                if (left < -0.0001f) return false;                          // it is on its way in already
                if (left < 0.02f) othersWait = true;
            }
            if (distance > 0.02f) return false;                             // not there yet: no need to decide
            if (othersWait && next.lastServed == t) return false;           // their turn
            next.lastServed = t;
            return true;
        }

        // Where a load is, and which way it faces. Taking the middle between a point ahead and one behind rounds the corners.
        public void Pose(BeltLoad load, out Vector3 position, out Vector3 forward)
        {
            float r = Mathf.Min(Round, load.track.Length - load.s + (load.track.into.Count > 0 ? Round : 0f));
            Vector3 ahead = Along(load, r), behind = Along(load, -r);
            position = (ahead + behind) * 0.5f;
            position.y = Mathf.Max(position.y, load.track.Point(load.s).y);         // never sink into the truck's edge or the belt
            forward = ahead - behind;
            if (forward.sqrMagnitude < 0.000001f) forward = load.track.Point(load.track.Length) - load.track.Point(load.track.Length - 0.1f);
        }

        static Vector3 Heading(BeltLoad load, float offset)
        {
            float s = load.s + offset;
            BeltTrack t = load.track;
            if (s > t.Length && t.into.Count > 0) return t.NextFor(load).Heading(s - t.Length);
            if (s < 0f && load.from != null) return load.from.Heading(load.from.Length + s);
            return t.Heading(s);
        }

        static Vector3 Along(BeltLoad load, float offset)
        {
            float s = load.s + offset;
            BeltTrack t = load.track;
            if (s > t.Length && t.into.Count > 0) return t.NextFor(load).Point(s - t.Length);
            if (s < 0f && load.from != null) return load.from.Point(load.from.Length + s);
            return t.Point(s);
        }
    }
}
