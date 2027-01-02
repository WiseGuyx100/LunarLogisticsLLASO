using System.Collections.Generic;
using LLASO.Orders;
using LLASO.Packing;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Loading
{
    // How much goes in the container, and what happens when every place for a rack is taken.
    //   Ten racks have a place: both rows at the back wall, and one more at each far end. The rest of the floor stays free, so a person or a
    //   robot can get to every rack. NASA keeps a way of 800 mm free between cargo on the ISS (SSP 50621F, table 4.1-1), here it is over a metre.
    //   When all ten are in, racks still come to the ramp. Golf takes the boxes off them, one by one, and puts them where there is room left.
    //   It also carries single boxes to the lighter side when everything is in and one side is too heavy.
    //   Robots keep places for the racks with water, tanks and spacesuits, because those fit nowhere else.
    public partial class LoadingStation
    {
        // ---- the numbers to play with ----
        public const int RatedUnits = 18;                       // NASA counts 18 CTBs of size 1U for a resupply stowage rack (SSP 50621F, tables 4.2-1 and 4.11-1)
        const float FullAt = 0.70f;                             // all places taken, and that much of the room used: the container is full
        const float HalfFull = 0.5f;                            // robots don't send a rack in that is emptier, as long as more is coming
        const float WaitForMore = 180f;                         // but after so many seconds without anything new they do
        const float Untouched = 4f;                             // seconds since somebody put something on a rack, before Golf empties it
        const float CanGive = 2f;                               // metres: the player is further away from it than that

        public int Places { get { int n = 0; foreach (Lane l in lanes) n += l.Places; return n; } }
        public int RacksIn { get { int n = 0; foreach (Lane l in lanes) n += l.racks.Count; return n; } }

        // No place for another rack, and the ones that are in have a good load. Or it can't carry more.
        public bool IsFull { get { return ready && ((RoomInside <= 0 && byThemselves.Count == 0 && (Used >= FullAt * Room || (Used >= HalfFull * Room && NothingFits))) || Left + Right >= cargoLimit * 0.98f); } }

        // There are boxes on the racks at the ramp, and none of them finds a place in there.
        bool NothingFits
        {
            get
            {
                bool any = false;
                for (int i = 0; i < 2; i++)
                {
                    CargoRack r = AtSpot(i);
                    if (r == null || r.Count == 0) continue;
                    any = true;
                    if (SomethingFits(r)) return false;
                }
                return any;
            }
        }

        // ---------------------------------------------------------------- is it worth a place?

        // Things that belong to the mission and are not in the container or on a rack yet.
        bool MoreToCome
        {
            get
            {
                if (counts == null) return false;
                int waits = 0;
                foreach (CargoRack r in racks) if (!IsParked(r)) waits += r.Items;
                return counts.Loaded + waits < counts.Needed;
            }
        }

        // For the robots: a rack that is not even half full can wait for more.
        public bool TooEmpty(CargoRack r)
        {
            return r.Used < HalfFull * CargoRack.Units && r.Load < HalfFull * CargoRack.Limit && MoreToCome && Time.time - r.ChangedAt < WaitForMore;
        }

        // A robot doesn't bring this one in: there is no place, or only one that the water, tanks and spacesuits need. Golf takes its boxes.
        public bool StaysOut(CargoRack r)
        {
            if (r == null || r.Count == 0 || !GolfWorks) return false;
            int room = RoomInside;
            if (room > 0 && (r.HasGear || room > GearRacks)) return false;
            if (room <= 0) return true;
            return SomethingFits(r);
        }

        // Would at least one of its boxes find a place in the container? Asked often, so the answer counts for a second.
        class Answer { public float until; public int count; public bool yes; }
        readonly Dictionary<CargoRack, Answer> fits = new Dictionary<CargoRack, Answer>();

        public bool SomethingFits(CargoRack r)
        {
            Answer a;
            if (!fits.TryGetValue(r, out a)) fits[r] = a = new Answer();
            if (Time.time < a.until && a.count == r.Count) return a.yes;
            a.until = Time.time + 1f + Random.value * 0.5f;
            a.count = r.Count;
            a.yes = false;
            int shelf;
            foreach (Rigidbody b in r.Bodies) if (b != null && BestInside(b, r, 0, out shelf) != null) { a.yes = true; break; }
            if (fits.Count > 30) fits.Clear();
            return a.yes;
        }

        // ---------------------------------------------------------------- places for water, tanks and spacesuits

        readonly Dictionary<string, int> perBay = new Dictionary<string, int>();

        // How many of these fit in one bay. 0 = it needs two.
        int PerBay(Supply s, Vector3 size)
        {
            int n;
            if (perBay.TryGetValue(s.id, out n)) return n;
            var on = new List<Boxed>();
            while (on != null && on.Count < 20) { n = on.Count; on = RackSpace.Add(CargoRack.Shelf, on, new Boxed { size = size }); }
            return perBay[s.id] = n;
        }

        float gearAt;
        int gearRacks;

        // So many racks it takes for what is still missing of those.
        int GearRacks
        {
            get
            {
                if (counts == null || Time.time < gearAt) return gearRacks;
                gearAt = Time.time + 1f;
                float bays = 0f;
                foreach (Manifest.ManifestDay d in counts.days)
                    foreach (Manifest.ManifestLine l in d.lines)
                    {
                        int left = l.Needed - l.loaded;
                        if (l.supply.NeedsCtb || left <= 0) continue;
                        int n = PerBay(l.supply, l.supply.size);
                        bays += n > 0 ? left / (float)n : left * 2f;
                    }
                return gearRacks = Mathf.CeilToInt(bays / CargoRack.Bays - 0.05f);
            }
        }

        // ---------------------------------------------------------------- single boxes, for Golf

        // The best place in the container for a box. "side": only there, 0 = anywhere.
        CargoRack BestInside(Rigidbody body, CargoRack from, int side, out int shelf, CargoRack not = null)
        {
            CtbBag ctb = body.GetComponent<CtbBag>();
            CargoRack best = null;
            float most = float.NegativeInfinity;
            int light = Mathf.Abs(Left - Right) < 60f ? 0 : Left < Right ? -1 : 1;
            shelf = 0;
            foreach (Lane l in lanes)
                foreach (CargoRack r in l.racks)
                {
                    if (r == from || r == not || r == rolling || r == locking || r == golfHas || (side != 0 && l.side != side) || (rack == r && waiting != Do.Nothing)) continue;
                    float score = r.Used / CargoRack.Units + (l.side == light ? 1f : 0f) - (ctb != null && StuckDay(r, ctb.Day) > 0 ? 3f : 0f);
                    if (score <= most) continue;
                    int cell;
                    if (!FitsIn(r, body, out cell)) continue;
                    most = score;
                    best = r;
                    shelf = cell;
                }
            return best;
        }

        // The smallest place that is big enough, so the big ones stay free. A rack folds its shelf for a spacesuit too.
        static bool FitsIn(CargoRack r, Rigidbody body, out int shelf)
        {
            shelf = 0;
            float smallest = float.PositiveInfinity;
            for (int i = 0; i < r.Cells; i++)
            {
                List<Boxed> places;
                bool fold;
                if (r.Check(body, i, out places, out fold) != Fit.Yes) continue;
                Vector3 s = r.Kind.cells[i].size;
                float v = s.x * s.y * s.z + (fold ? 10f : 0f);
                if (v >= smallest) continue;
                smallest = v;
                shelf = i;
            }
            return !float.IsPositiveInfinity(smallest);
        }

        float nextBox;

        // The next box that Golf should carry, and where it goes.
        public bool BoxToCarry(out Rigidbody body, out CargoRack from, out CargoRack to, out int shelf)
        {
            body = null;
            from = to = null;
            shelf = 0;
            if (Time.time < nextBox || OnTheRails || golfHas != null || gliding != null) return false;
            for (int i = 0; i < 2; i++)
            {
                CargoRack r = AtSpot(i);
                if (!CanGiveTo(r) || !StaysOut(r)) continue;
                var all = r.Bodies;
                all.RemoveAll(b => b == null);
                all.Sort((a, b) => b.mass.CompareTo(a.mass));
                bool keep = big != null && IsParked(bigGoes) && OutsideHolds(big);          // that place is being cleared for the big one
                foreach (Rigidbody b in all)
                {
                    to = Left + Right + b.mass > cargoLimit ? null : BestInside(b, r, 0, out shelf, keep && b != big ? bigGoes : null);
                    if (to == null) continue;
                    body = b;
                    from = r;
                    if (b == big) { big = null; bigMoves = 0; }
                    return true;
                }
            }
            if (RoomFor(out body, out from, out to, out shelf)) return true;
            if (search != null || moves != null) return false;   // it is still thinking
            if (Lighter(out body, out from, out to, out shelf)) return true;
            nextBox = Time.time + 0.5f;
            return false;
        }

        // A big box that fits nowhere although there is room enough: small ones from one shelf go to other racks, until it fits there.
        Rigidbody big;
        CargoRack bigGoes;
        int bigShelf;
        float bigLater;

        bool RoomFor(out Rigidbody body, out CargoRack from, out CargoRack to, out int shelf)
        {
            body = null;
            from = to = null;
            shelf = 0;
            if (RoomInside > 0) search = moves = null;
            if (RoomInside > 0 || Time.time < bigLater) return false;
            CargoRack at = null;
            for (int i = 0; i < 2 && at == null; i++)           // the one with the big box that it makes room for, or else one after the other
            {
                CargoRack r = AtSpot((i + otherRack) % 2);
                if (big != null && OutsideHolds(big) && (r == null || !r.Holds(big))) continue;
                if (big != null && r != null && r.Holds(big) && !CanGiveTo(r)) return false;
                if (CanGiveTo(r)) at = r;
            }
            if (at == null) { search = moves = null; return false; }
            List<Rigidbody> gone = null;
            if (big != null && at.Holds(big) && IsParked(bigGoes)) gone = bigGoes.InItsPlace(big, bigShelf);
            if (gone == null)
            {
                moves = null;
                if (search == null || searchAt != at) { big = null; searchAt = at; search = PickShelf(at); }
                bigLater = 0f;
                if (search.MoveNext()) return false;            // it thinks a little every frame
                search = null;
                if (big != null && at.Holds(big) && IsParked(bigGoes)) gone = bigGoes.InItsPlace(big, bigShelf);
            }
            bigLater = Time.time + 20f;                         // when nothing works out
            if (gone == null) { big = null; otherRack = 1 - otherRack; return false; }
            if (moves == null && ++bigMoves > 40) { bigMoves = 0; bigLater = Time.time + 120f; big = null; return false; }       // it only goes around in circles
            foreach (Rigidbody b in gone)
            {
                to = BestInside(b, bigGoes, 0, out shelf);
                if (to == null) continue;
                body = b;
                from = bigGoes;
                bigLater = 0f;
                return true;
            }
            foreach (Rigidbody b in gone)                       // or it changes places with the big one: out to the ramp for a while
            {
                to = Smaller(gone, big) ? BestOutside(b, out shelf) : null;
                if (to == null) continue;
                body = b;
                from = bigGoes;
                bigLater = 0f;
                return true;
            }
            if (moves == null) moves = Moves(gone, bigGoes);    // nowhere yet: something has to move for that one first
            bigLater = 0f;
            if (moves.MoveNext()) return false;
            moves = null;
            if (step.body != null && step.from != null && step.from.Holds(step.body))
            {
                body = step.body;
                from = step.from;
                to = step.to;
                shelf = step.shelf;
                return true;
            }
            bigLater = Time.time + 20f;
            big = null;
            return false;
        }

        int bigMoves, otherRack;
        IEnumerator<int> moves;

        IEnumerator<int> Moves(List<Rigidbody> gone, CargoRack not)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (Rigidbody b in gone)
            {
                IEnumerator<int> one = MovesFor(b, not, watch);
                while (one.MoveNext()) yield return 0;
                if (step.body != null) yield break;
            }
        }

        // One box that has to go from another rack, before this one fits there. Also in small steps. The answer is in "step".
        struct Step { public Rigidbody body; public CargoRack from, to; public int shelf; }
        Step step;

        IEnumerator<int> MovesFor(Rigidbody b, CargoRack not, System.Diagnostics.Stopwatch watch)
        {
            List<Rigidbody> least = null;
            var found = new Step();
            step = found;
            for (int i = 0; i < lanes.Length * Rails.AtTheBack; i++)
                for (int s = 0; s < 8; s++)
                {
                    if (watch.Elapsed.TotalMilliseconds > Thinking) { yield return 0; watch.Restart(); }
                    Lane l = lanes[i / Rails.AtTheBack];
                    int row = i % Rails.AtTheBack;
                    if (b == null || row >= l.racks.Count || l.racks[row] == not || s >= l.racks[row].Cells) break;
                    CargoRack r = l.racks[row];
                    List<Rigidbody> gone = r.InItsPlace(b, s);
                    if (gone == null || gone.Count == 0 || gone.Count > 4 || (least != null && gone.Count >= least.Count) || gone.Exists(g => !Smaller(g, b))) continue;
                    Step first = new Step { body = gone[0], from = r };
                    bool all = true;
                    for (int g = 0; g < gone.Count && all; g++)
                    {
                        if (watch.Elapsed.TotalMilliseconds > Thinking) { yield return 0; watch.Restart(); }
                        int cell = 0;
                        CargoRack to = gone[g] != null && r.Holds(gone[g]) ? BestInside(gone[g], r, 0, out cell, not) : null;
                        if (g == 0) { first.to = to; first.shelf = cell; }
                        all = to != null;
                    }
                    if (!all) continue;
                    least = gone;
                    found = first;
                }
            step = found;
        }

        bool OutsideHolds(Rigidbody b)
        {
            for (int i = 0; i < 2; i++) { CargoRack r = AtSpot(i); if (r != null && r.Holds(b)) return true; }
            return false;
        }

        // A place on the racks at the ramp.
        CargoRack BestOutside(Rigidbody body, out int shelf)
        {
            shelf = 0;
            for (int i = 0; i < 2; i++)
            {
                CargoRack r = AtSpot(i);
                if (CanHold(r) && FitsIn(r, body, out shelf)) return r;
            }
            return null;
        }

        bool CanHold(CargoRack r)
        {
            if (r == null || r.Carried || r.At > 0f || r == pushed || r == rolling || r == gliding || r == leavingFrom || byThemselves.Contains(r) || (rack == r && waiting != Do.Nothing)) return false;
            Camera cam = View();
            return cam == null || Flat(cam.transform.position - r.transform.position) > CanGive;
        }

        // All of these together are smaller than that one, so the container gets fuller with every change and it comes to an end.
        static bool Smaller(List<Rigidbody> all, Rigidbody b)
        {
            float sum = 0f;
            foreach (Rigidbody a in all) { Vector3 x = CargoRack.SizeOf(a); sum += x.x * x.y * x.z; }
            Vector3 y = CargoRack.SizeOf(b);
            return sum < y.x * y.y * y.z * 0.95f;
        }

        static bool Smaller(Rigidbody a, Rigidbody b)
        {
            Vector3 x = CargoRack.SizeOf(a), y = CargoRack.SizeOf(b);
            return x.x * x.y * x.z < y.x * y.y * y.z * 0.99f;
        }

        IEnumerator<int> search;
        CargoRack searchAt;

        // The shelf where the least has to move for one of the boxes of this rack. First with a place for everything that moves, then
        // with some of it going out to the ramp, then with boxes of a third rack moving too. Small steps, so that no frame takes long.
        IEnumerator<int> PickShelf(CargoRack at)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int pass = 0; pass < 3; pass++)
            {
                List<Rigidbody> least = null;
                Rigidbody found = null;
                CargoRack goes = null;
                int place = 0;
                foreach (Rigidbody b in at.Bodies)
                    for (int i = 0; i < lanes.Length * Rails.AtTheBack; i++)
                        for (int s = 0; s < 8; s++)
                        {
                            if (watch.Elapsed.TotalMilliseconds > Thinking) { yield return 0; watch.Restart(); }
                            Lane l = lanes[i / Rails.AtTheBack];
                            int row = i % Rails.AtTheBack;
                            if (b == null || !at.Holds(b) || Left + Right + b.mass > cargoLimit || row >= l.racks.Count || s >= l.racks[row].Cells) break;
                            CargoRack r = l.racks[row];
                            List<Rigidbody> gone = r.InItsPlace(b, s);
                            if (gone == null || gone.Count == 0 || gone.Count > 6 || (least != null && gone.Count >= least.Count) || (pass == 1 && !Smaller(gone, b))) continue;
                            bool all = true;
                            for (int g = 0; g < gone.Count && all; g++)
                            {
                                if (watch.Elapsed.TotalMilliseconds > Thinking) { yield return 0; watch.Restart(); }
                                int cell;
                                if (gone[g] == null || !r.Holds(gone[g])) all = false;
                                else all = BestInside(gone[g], r, 0, out cell) != null || (pass == 1 && BestOutside(gone[g], out cell) != null);
                                if (all || pass < 2 || gone[g] == null) continue;
                                IEnumerator<int> other = MovesFor(gone[g], r, watch);
                                while (other.MoveNext()) yield return 0;
                                all = step.body != null;
                            }
                            if (!all) continue;
                            least = gone;
                            found = b;
                            goes = r;
                            place = s;
                        }
                if (least == null) continue;
                big = found;
                bigGoes = goes;
                bigShelf = place;
                yield break;
            }
        }

        const double Thinking = 2.0;                            // milliseconds a frame

        bool CanGiveTo(CargoRack r)
        {
            if (r == null || r.Count == 0 || r.Carried || r.At > 0f || r == pushed || r == rolling || r == leavingFrom || byThemselves.Contains(r) || (rack == r && waiting != Do.Nothing)) return false;
            Camera cam = View();
            return Time.time - r.ChangedAt > Untouched && (cam == null || Flat(cam.transform.position - r.transform.position) > CanGive);
        }

        // Everything is in, or nothing more goes in, and one side is too heavy: one box from there to the other side.
        bool Lighter(out Rigidbody body, out CargoRack from, out CargoRack to, out int shelf)
        {
            body = null;
            from = to = null;
            shelf = 0;
            if (Tilt <= balanced || Time.time < quietSince + 10f || counts == null || (counts.Loaded < counts.Needed && !IsFull)) return false;
            Camera cam = View();
            if (cam != null && Inside(cam.transform.position)) return false;
            int heavy = Left > Right ? -1 : 1;
            float off = Mathf.Abs(Left - Right), best = off * 0.98f;
            foreach (Lane l in lanes)
                if (l.side == heavy)
                    foreach (CargoRack r in l.racks)
                        foreach (Rigidbody b in r.Bodies)
                        {
                            if (b == null) continue;
                            float then = Mathf.Abs(off - 2f * b.mass);
                            int cell;
                            if (then >= best) continue;
                            CargoRack there = BestInside(b, r, -heavy, out cell);
                            if (there == null) continue;
                            best = then;
                            body = b;
                            from = r;
                            to = there;
                            shelf = cell;
                        }
            return body != null;
        }

        // From here on it belongs to the other rack, and counts as loaded. Golf still has it in its hand.
        public bool GolfCarries(Rigidbody body, CargoRack from, CargoRack to, int shelf)
        {
            List<Boxed> places;
            bool fold;
            if (body == null || from == null || to == null || !from.Holds(body) || !(IsParked(to) || (IsParked(from) && CanHold(to))) || to.Check(body, shelf, out places, out fold) != Fit.Yes) return false;
            from.Take(body);
            if (!to.Put(body, shelf, true)) { from.Put(body, 0); return false; }
            if (IsParked(from)) quietSince = Time.time - 9f;
            fits.Clear();
            Physics.SyncTransforms();
            Count();
            return true;
        }

        // Where a box of this rack comes out, in the space of the container.
        public Vector3 InFrontOf(CargoRack r, Vector3 world)
        {
            Vector3 p = r.transform.InverseTransformPoint(world);
            return grid.transform.InverseTransformPoint(r.transform.TransformPoint(new Vector3(p.x, p.y, CargoRack.Depth * 0.5f + 0.42f)));
        }
    }
}
