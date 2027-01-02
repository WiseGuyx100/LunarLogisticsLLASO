using System.Collections;
using System.Collections.Generic;
using LLASO.Carts;
using LLASO.Saving;
using UnityEngine;

namespace LLASO.Robots
{
    // Echo moves the sorted carts like Delta, but two at once. Delta pushes one. Echo stops in front of a cart, the cart goes up on its back, and
    // when there is a second one it gets that too. Which cart, when, and where it belongs: that is what Delta has learned (CartRobot.Echo).
    // Delta goes first. Echo takes what Delta leaves, or everything while Delta is on a break, charges or is broken.
    public partial class RackRobot
    {
        // ---- the numbers to play with ----
        const int CartsAtOnce = 2;
        const float CartEmpty = 1.6f, CartFull = 1.05f;         // metres a second. Delta: 2.1 and 1.4
        const float SecondShare = 0.5f;                         // the second cart goes along when it is half as full as the first has to be
        const float SecondWithin = 14f;                         // metres to the second one
        const float HoistTime = 1.5f, CartGap = 0.25f, OnDeck = 0.01f;

        // On its back. "ahead": the one in front, with its handle to Echo's front. The one behind has it at Echo's back.
        class OnBack { public SupplyCart cart; public bool ahead, moves; }
        readonly List<OnBack> carts = new List<OnBack>();
        readonly Dictionary<SupplyCart, float> cartLater = new Dictionary<SupplyCart, float>();        // not before this time
        SupplyCart wanted;                                      // it is on the way to this one
        bool oneMore;                                           // it hasn't looked for a second one yet
        int noPlace;                                            // so many times in a row it found no place for the cart
        float triesSince;

        public int Carts { get { return carts.Count; } }
        public int CartsBrought { get; private set; }           // since the game started
        // Delta leaves this cart to Echo.
        public bool Gets(SupplyCart c) { return c != null && c == wanted; }

        static float LongOf(SupplyCart c) { return c.Made.Outside.z + SupplyCart.HandleOut; }

        bool MayTake(SupplyCart c)
        {
            float until;
            if (cartLater.TryGetValue(c, out until) && Time.time < until) return false;
            if (c.Made.Outside.x > size.size.x) return false;
            float all = LongOf(c);
            foreach (OnBack o in carts) all += LongOf(o.cart);
            if (all > size.size.z + 0.02f) return false;        // the two big ones don't fit together
            return carts.Count == 0 || Flat(c.transform.position - bot.transform.position) < SecondWithin;
        }

        SupplyCart NextCart() { return Helps && carts.Count < CartsAtOnce ? CartRobot.Instance.ForEcho(MayTake, carts.Count > 0 ? SecondShare : 1f) : null; }

        float nextAsk;
        bool something;

        // While it waits. Not in every frame.
        bool SomethingForDelta()
        {
            if (Time.time < nextAsk) return something;
            nextAsk = Time.time + 0.4f;
            return something = Helps && (NextCart() != null || CtbsWait());
        }

        // ---------------------------------------------------------------- where it stands for a cart

        // Next to a cart, or to the place for one: first with its front to the handle, else with its side, or at another side of the cart.
        // "over": where nothing else works, from behind the cart next to it. The one it gets goes up and over that.
        IEnumerable<Pose2> Beside(Pose2 cart, SupplyCart c, bool over = false)
        {
            foreach (float gap in over ? Gaps3 : Gaps2)
            {
                bool far = gap > 1f;
                foreach (int side in far ? Ends : Sides)
                {
                    Vector3 s = c.Made.Outside;
                    Pose2 edge = cart;
                    edge.turn += side * 90f;
                    edge = edge.Moved(0f, (side == 0 ? s.z * 0.5f + SupplyCart.HandleOut : side == 2 ? s.z * 0.5f : s.x * 0.5f) + gap);
                    edge.turn += 180f;                          // it looks at the cart from there
                    yield return edge.Moved(0f, -size.max.z);
                    for (int turned = 90; turned >= -90; turned -= 180)
                    {
                        Pose2 p = edge.Moved(0f, -size.extents.x - Mathf.Abs(size.center.x));
                        p.turn += turned;
                        yield return p;
                    }
                }
            }
        }

        static readonly float[] Gaps2 = { CartGap, CartGap + 0.15f }, Gaps3 = { CartGap, CartGap + 0.15f, CartGap + 0.35f, CartGap + 0.55f, 2.35f, 2.55f, 2.8f };
        static readonly int[] Sides = { 0, 1, -1, 2 }, Ends = { 2, 0 };        // the handle, right, left, and the end without a handle

        // ---------------------------------------------------------------- up and down

        Vector3 PlaceOnBack(OnBack o, out Quaternion turn)
        {
            Transform t = bot.transform;
            turn = t.rotation * Quaternion.Euler(0f, o.ahead ? 0f : 180f, 0f);
            float z = SupplyCart.HandleOut + o.cart.Made.Outside.z * 0.5f;
            return t.position + t.rotation * new Vector3(size.center.x, Deck + OnDeck, o.ahead ? size.max.z - z : size.min.z + z);
        }

        void RideCarts()
        {
            carts.RemoveAll(o => o.cart == null);
            foreach (OnBack o in carts)
            {
                if (o.moves) continue;
                Quaternion turn;
                Vector3 at = PlaceOnBack(o, out turn);
                o.cart.transform.SetPositionAndRotation(at, turn);
            }
        }

        // Up, over, and down. It finishes that also when the player takes Echo over in the middle of it.
        IEnumerator Hoist(OnBack o, bool up, Pose2 floor)
        {
            Transform t = o.cart.transform;
            Vector3 from = t.position;
            Quaternion turn = t.rotation;
            o.moves = true;
            float over = bot.transform.position.y + Deck + 0.12f + (carts.Count > 1 ? SupplyCart.HandleHeight + 0.05f : 0f);
            Vector3 flat = from - bot.transform.position;
            flat.y = 0f;
            if (up && flat.magnitude > 3.2f) over = Mathf.Max(over, bot.transform.position.y + SupplyCart.HandleHeight + 0.35f);    // there is another cart in between
            for (float k = 0f; k < 1f; )
            {
                if (o.cart == null) yield break;
                k = Mathf.Min(1f, k + Step() / HoistTime);
                Quaternion straight = floor.Rotation;
                Vector3 to = up ? PlaceOnBack(o, out straight) : floor.At(CartRobot.Floor(floor.At(bot.transform.position.y), bot.transform.position.y));
                Vector3 a = new Vector3(from.x, over, from.z), b = new Vector3(to.x, over, to.z);
                Vector3 p = k < 0.3f ? Vector3.Lerp(from, a, Mathf.SmoothStep(0f, 1f, k / 0.3f)) : k < 0.7f ? Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.4f)) : Vector3.Lerp(b, to, Mathf.SmoothStep(0f, 1f, (k - 0.7f) / 0.3f));
                t.SetPositionAndRotation(p, Quaternion.Slerp(turn, straight, Mathf.Clamp01((k - 0.3f) / 0.4f)));
                yield return null;
            }
            o.moves = false;
        }

        // ---------------------------------------------------------------- getting them

        float CartSpeed
        {
            get
            {
                float full = 0f;
                foreach (OnBack o in carts) full = Mathf.Max(full, o.cart.Filled);
                return Mathf.Lerp(CartEmpty, CartFull, full);
            }
        }

        IEnumerator FetchCart(SupplyCart c)
        {
            wanted = c;
            yield return GetCart(c);
            wanted = null;
        }

        IEnumerator GetCart(SupplyCart c)
        {
            bool second = carts.Count > 0;
            RobotDriver d = second ? high : low;
            if (second) WithLoad(CartSpeed); else Alone();
            d.stop = () => Off || c == null || c == station.Pushed || station.RobotHolds(c);
            doing = second ? "One more cart" : "Getting " + SupplyCart.NameOf(c.Cargo);
            // is there a place for it, next to the one that is on its back already?
            yield return FindPlaces(c, carts.Count + 1, false);
            if (c == null || Off) yield break;
            if (places.Count <= carts.Count) { cartLater[c] = Time.time + 8f; if (!second) { doing = CartRobot.Instance.Full(c); yield return Pause(1.5f); } yield break; }
            Pose2 stood = Pose2.Of(c.transform);
            bool found = false;
            yield return low.Look();
            yield return high.Look();
            foreach (Pose2 p in Beside(stood, c, true))
            {
                if (!low.Alone.Fits(low.Map, p) || !high.Alone.Fits(high.Map, p)) continue;
                yield return d.GoTo(p);
                if (d.Result == Trip.Stopped || c == null) yield break;
                found = d.Result == Trip.Arrived;
                if (found) break;
                yield return low.Look();
                yield return high.Look();
            }
            if (!found) { cartLater[c] = Time.time + 15f; yield break; }
            while (!Off && c != null && PlayerAway(c.transform.position) < 1.1f) { doing = "After you!"; yield return null; }
            if (Off || c == null || Pose2.Of(c.transform).Distance(stood) > 0.05f || !station.EchoTakes(c)) yield break;
            doing = "Up you go!";
            OnBack o = new OnBack { cart = c, ahead = carts.Exists(x => !x.ahead) };
            carts.Add(o);
            noPlace = 0;
            wayOut = Pose2.Of(bot.transform);
            yield return Hoist(o, true, stood);
        }

        IEnumerator WithCarts()
        {
            yield return Prepare();
            // a second one, when it is ready too
            SupplyCart more = oneMore && !Power.HasErrand ? NextCart() : null;
            if (more != null) { yield return FetchCart(more); if (carts.Count < CartsAtOnce) yield return null; else oneMore = false; yield break; }
            oneMore = false;
            yield return BringCarts();
        }

        // ---------------------------------------------------------------- bringing them

        Block? puts;                                            // it is putting one down here: the others keep away
        public static IEnumerable<Block> PutsDown { get { if (Instance != null && Instance.puts.HasValue) yield return Instance.puts.Value; } }
        Block? planned;                                         // where the cart will stand, while it thinks about that
        Pose2 wayOut;                                           // it got the last cart there, so it has to get back there too

        struct Target { public Pose2 cart, stand; }
        readonly List<Target> places = new List<Target>();

        // Free places for that cart, with room for Echo next to it. "anywhere": around here, no matter where it belongs.
        IEnumerator FindPlaces(SupplyCart c, int most, bool anywhere)
        {
            places.Clear();
            yield return high.Look();
            if (c == null || CartRobot.Instance == null) yield break;
            Pose2 me = high.At;
            high.Map.Spread(me.x, me.z, high.Alone.Slim * 0.9f);
            Vector3 s = c.Made.Outside;
            Shape roomy = new Shape(0.2f, new Block(new Pose2(0f, SupplyCart.HandleOut * 0.5f, 0f), s.x, s.z + SupplyCart.HandleOut));
            int n = 0;
            foreach (Pose2 p in anywhere ? AroundHere(me) : CartRobot.Instance.PlacesFor(c))
            {
                if (++n % 150 == 0) yield return null;
                if (c == null) yield break;
                if (!roomy.Fits(high.Map, p) || places.Exists(t => t.cart.Distance(p) < LongOf(c) + 0.3f)) continue;
                foreach (Pose2 stand in Beside(p, c))
                {
                    if (!high.Map.Reached(stand.x, stand.z) || !high.Alone.Fits(high.Map, stand)) continue;
                    places.Add(new Target { cart = p, stand = stand });
                    break;
                }
                if (places.Count >= most) break;
            }
        }

        // To the open floor in front of the belt, when it isn't there already.
        IEnumerator WaitOutside()
        {
            yield return high.Look();
            Pose2 belt;
            if (!FreeNear(wayOut, out belt) || belt.Distance(high.At) < 5f) yield break;
            int n = 0;
            foreach (Pose2 p in AroundHere(belt))
            {
                if (high.Map.Room(p.x, p.z) < high.Alone.Reach + 0.5f) continue;
                doing = "I'll wait over there";
                yield return high.GoTo(p, false);
                if (high.Result != Trip.NoWay || ++n == 3) yield break;
            }
        }

        // Something may stand close to where it got the cart by now. Then a little farther back.
        bool FreeNear(Pose2 p, out Pose2 free)
        {
            for (float d = 0f; d < 2f; d += 0.1f)
                for (int way = -1; way <= 1; way += 2)
                    if (high.Alone.Fits(high.Map, free = p.Moved(0f, d * way))) return true;
            free = p;
            return false;
        }

        static IEnumerable<Pose2> AroundHere(Pose2 me)
        {
            for (float far = 2f; far < 8f; far += 0.5f)
                for (int k = 0; k < 16; k++)
                    for (int turned = 0; turned < 2; turned++)
                    {
                        Pose2 p = me;
                        p.turn += k * 22.5f;
                        p = p.Moved(0f, far);
                        p.turn = me.turn + turned * 90f;
                        yield return p;
                    }
        }

        IEnumerator BringCarts()
        {
            WithLoad(CartSpeed);
            OnBack o = carts.Find(x => x.ahead) ?? carts[0];    // the one in front comes down first
            SupplyCart c = o.cart;
            string where = c.Cargo == SupplyCart.Gear ? "Gear " + CartRobot.Instance.PlaceName(c) : SupplyCart.NameOf(c.Cargo) + " to packing";
            doing = carts.Count > 1 ? "Two carts at once" : where;
            if (noPlace == 0) triesSince = Time.time;
            bool anywhere = noPlace >= 8 || (noPlace > 1 && Time.time - triesSince > 60f);      // it doesn't wait here forever. Somebody gets it again later
            int tried = anywhere ? 0 : noPlace * 4;             // the next best ones, when the first ones didn't work
            yield return FindPlaces(c, tried + 4, anywhere);
            if (c == null || Off) yield break;
            if (places.Count > tried) places.RemoveRange(0, tried);
            var tries = new List<Target>(places);
            bool found = false;
            Target to = new Target();
            foreach (Target t in tries)
            {
                // could it still leave when the cart stands there? It must not wall itself in
                planned = new Block(new Pose2(t.cart.x, t.cart.z, t.cart.turn), c.Made.Outside.x, c.Made.Outside.z + 2f * SupplyCart.HandleOut);
                yield return high.Look();
                Pose2 back;
                if (!anywhere && FreeNear(wayOut, out back))
                {
                    yield return high.Check(high.Alone, back, t.stand);
                    planned = null;
                    if (high.Result == Trip.Stopped || c == null) yield break;
                    if (high.Result != Trip.Arrived) continue;
                }
                planned = null;
                yield return high.GoTo(t.stand, false);
                if (high.Result == Trip.Stopped || c == null) yield break;
                if (high.Result != Trip.Arrived) continue;
                to = t;
                found = true;
                break;
            }
            if (found)                                          // is it still free?
            {
                while (!Off && PlayerAway(to.cart.At(0f)) < 1.3f) { doing = "After you!"; yield return null; }
                if (Off) yield break;
                Vector3 s = c.Made.Outside;
                puts = new Block(to.cart.Moved(0f, SupplyCart.HandleOut * 0.5f), s.x, s.z + SupplyCart.HandleOut);      // from now on the others plan around it
                for (float t = 0f; t < 10f && !Off && high.SomebodyPasses(puts.Value, 0.2f); t += Time.deltaTime) { doing = "After you!"; yield return null; }
                if (Off) { puts = null; yield break; }
                yield return high.Look();
                found = new Shape(0.12f, new Block(new Pose2(0f, SupplyCart.HandleOut * 0.5f, 0f), s.x, s.z + SupplyCart.HandleOut)).Fits(high.Map, to.cart);
            }
            if (!found)
            {
                puts = null;
                noPlace++;
                doing = tries.Count == 0 ? CartRobot.Instance.Full(c) : "I can't get through";
                high.Blocked();
                if (noPlace == 3) yield return WaitOutside();   // Hotel and Delta can't make room while it stands between them
                if (WalledIn()) { yield return ComesOut(); yield break; }
                high.polite = true;
                for (float t = 0f; t < 3f && !Off; t += Time.deltaTime) { if (high.Asked) yield return high.MakeRoom(); yield return null; }
                high.polite = false;
                yield break;
            }
            doing = "There you go!";
            yield return Hoist(o, false, to.cart);
            puts = null;
            carts.Remove(o);
            if (c == null) yield break;
            station.EchoPuts(c);
            if (anywhere) { cartLater[c] = Time.time + 30f; AIHelper.Report(Name + " found no room and put the " + c.Name + " down on the way"); }
            else { CartsBrought++; AIHelper.Report(Name + " brought the " + c.Name + " (" + Packing.CtbBag.Items(c.Count) + ") " + CartRobot.Instance.PlaceName(c)); }
            noPlace = 0;
        }

        // ---------------------------------------------------------------- saved games

        void ForgetCarts()
        {
            foreach (OnBack o in carts) if (o.cart != null && station.RobotHolds(o.cart)) station.EchoPuts(o.cart);
            carts.Clear();
            planned = puts = null;
            cartLater.Clear();
            wanted = null;
            oneMore = something = false;
            noPlace = 0;
        }

        void KeepState(RobotState s)
        {
            s.onBreak = onBreak;
            foreach (OnBack o in carts) if (o.cart != null) s.carts.Add(o.cart.transform.position);
            foreach (Packing.CtbBag b in OnItsBack) if (b != null) s.ctbs.Add(b.transform.position);
        }

        // What was on its back is there again.
        void BackState(RobotState s)
        {
            onBreak = s.onBreak;
            if (s.carts != null) foreach (Vector3 at in s.carts)
            {
                SupplyCart c = RobotStates.CartAt(at);
                if (c == null || carts.Count >= CartsAtOnce || !station.EchoTakes(c)) continue;
                carts.Add(new OnBack { cart = c, ahead = carts.Exists(x => !x.ahead) });
            }
            if (s.ctbs != null) foreach (Vector3 at in s.ctbs) TakeCtbBack(Packing.PackingStation.Instance != null ? RobotStates.CtbAt(at) : null);
            wayOut = Pose2.Of(bot.transform);
            RideCarts();
            RideCtbs();
        }
    }
}
