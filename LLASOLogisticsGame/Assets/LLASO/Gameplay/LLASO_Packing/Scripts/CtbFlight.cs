using System.Collections.Generic;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Saving;
using LLASO.Storage;
using UnityEngine;

namespace LLASO.Packing
{
    // Bravo's upgrade "wha...what?": an inspected CTB of 2U or less grows white wings and flies slowly from the belt to the cargo
    // container. It lands on the floor next to the container's door and waits there until somebody puts it on a rack.
    public class CtbFlight : MonoBehaviour
    {
        // ---- the numbers to play with ----
        const int Biggest = 2;                                  // U
        const float Speed = 1.7f, Push = 1.2f, Lift = 1f;       // metres a second (and how quickly it gets there), and how fast it goes up and down
        const float High = 3.6f;                                // metres above the floor, over all heads
        const float Grow = 0.8f;                                // seconds until the wings are there
        const float FlapsPerSecond = 2.2f, FlapAngle = 38f;
        const float Between = 0.75f;                            // metres from one landing place to the next
        const int OnTop = 3;                                    // so many lie on each other there

        // Seen from the container: x goes out of its door, z to its side. Racks, Echo and Delta stay between them.
        static readonly Vector2[] Fields = { new Vector2(5.2f, 8.4f), new Vector2(5.2f, -8.4f), new Vector2(9.6f, 6f), new Vector2(9.6f, -6f) };

        static readonly List<CtbFlight> all = new List<CtbFlight>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewGame() { all.Clear(); white = null; }

        enum Step { Up, Over, Down, Fold }

        CtbBag bag;
        Transform left, right;
        readonly List<Transform> tips = new List<Transform>();
        Vector3 land;                                           // where its middle will be
        Quaternion turn;
        Step step;
        float grown, pace, clock;
        static Material white;

        public static int Flying { get { return all.Count; } }

        public static bool Wants(CtbBag b) { return b.Scanned && !b.IsOpen && b.Kind.Units <= Biggest && LoadingStation.Instance != null && LoadingStation.Instance.Ready; }

        // False when there is no free place on the floor. The caller lets go of it.
        public static bool Start(CtbBag b)
        {
            Vector3 at;
            Quaternion turn;
            if (!FindPlace(b, out at, out turn)) return false;
            CtbFlight f = b.gameObject.AddComponent<CtbFlight>();
            f.bag = b;
            f.land = at;
            f.turn = turn;
            all.Add(f);
            new HeavyThing(b.Body).Take();                      // for everybody else it is in somebody's hands
            f.left = f.Wing(-1f);
            f.right = f.Wing(1f);
            f.Pose();
            AIHelper.Report("The " + b.name + " grew wings and flies to the cargo container");
            return true;
        }

        // ---------------------------------------------------------------- where it lands

        // The first free place, on the floor or on another CTB. Not where another one is about to land.
        static bool FindPlace(CtbBag b, out Vector3 at, out Quaternion turn)
        {
            Transform box = LoadingStation.Instance.Container;
            turn = Quaternion.Euler(0f, box.eulerAngles.y + 90f, 0f);
            at = Vector3.zero;
            Vector3 half = b.Kind.size * 0.5f;
            foreach (Vector2 f in Fields)
                for (int level = 0; level < OnTop; level++)
                    for (int k = 0; k < 9; k++)
                    {
                        Vector3 p = box.TransformPoint(new Vector3(f.x + (k % 3 - 1) * Between, 0f, f.y + (k / 3 - 1) * Between));
                        RaycastHit hit;
                        if (!Physics.Raycast(new Vector3(p.x, box.position.y + 2.2f, p.z), Vector3.down, out hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        CtbBag under = hit.collider.GetComponentInParent<CtbBag>();
                        if (level == 0 ? under != null || hit.point.y > box.position.y + 0.3f : under == null || under.IsOpen || hit.point.y > box.position.y + 1.1f) continue;
                        at = new Vector3(p.x, hit.point.y + half.y + 0.01f, p.z);
                        if (level > 0) at = new Vector3(under.transform.position.x, at.y, under.transform.position.z);
                        Vector3 to = at;
                        if (all.Exists(o => o != null && Mathf.Abs(o.land.x - to.x) < Between - 0.05f && Mathf.Abs(o.land.z - to.z) < Between - 0.05f)) continue;
                        if (Physics.CheckBox(at + Vector3.up * 0.03f, half + new Vector3(0.04f, 0f, 0.04f), turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        return true;
                    }
            return false;
        }

        // ---------------------------------------------------------------- the way

        float Top { get { return LoadingStation.Instance.Container.position.y + High; } }

        void Update()
        {
            if (bag == null || LoadingStation.Instance == null) { Remove(); return; }
            float dt = Time.deltaTime;
            clock += dt;
            grown = step == Step.Fold ? grown - dt / Grow : Mathf.Min(1f, grown + dt / Grow);
            Flap();
            Vector3 p = transform.position;
            if (step == Step.Up && grown >= 1f)
            {
                p.y = Mathf.MoveTowards(p.y, Top, Lift * dt);
                if (p.y >= Top - 0.001f) step = Step.Over;
            }
            else if (step == Step.Over)
            {
                Vector3 way = new Vector3(land.x - p.x, 0f, land.z - p.z);
                float far = way.magnitude;
                pace = Mathf.MoveTowards(pace, Mathf.Min(Speed, Mathf.Sqrt(2f * Push * far) + 0.05f), Push * dt);
                if (far <= pace * dt + 0.005f) { p.x = land.x; p.z = land.z; step = Step.Down; }
                else
                {
                    p += way / far * (pace * dt);
                    Turn(far > 1.5f ? Quaternion.LookRotation(way) : turn, dt);
                }
                p.y = Mathf.MoveTowards(p.y, Top, Lift * dt);
            }
            else if (step == Step.Down)
            {
                Turn(turn, dt);
                p.y = Mathf.MoveTowards(p.y, land.y, Mathf.Clamp((p.y - land.y) * 1.5f, 0.15f, Lift) * dt);
                if (p.y <= land.y + 0.001f && Quaternion.Angle(transform.rotation, turn) < 0.5f)
                {
                    step = Step.Fold;
                    new HeavyThing(bag.Body).Leave();           // from here on it is a normal CTB on the floor
                    transform.rotation = turn;
                }
            }
            if (step != Step.Fold) transform.position = p;
            else if (grown <= 0f || !bag.Body.useGravity) Remove();
        }

        void Turn(Quaternion to, float dt) { transform.rotation = Quaternion.RotateTowards(transform.rotation, to, 70f * dt); }

        void Remove()
        {
            if (left != null) Destroy(left.gameObject);
            if (right != null) Destroy(right.gameObject);
            all.Remove(this);
            Destroy(this);
        }

        void OnDestroy() { all.Remove(this); }

        // ---------------------------------------------------------------- the wings

        // Three rows of feathers each, from plain boxes. The outer half hangs on the inner one and moves a little later.
        Transform Wing(float side)
        {
            if (white == null)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                white = new Material(c.GetComponent<MeshRenderer>().sharedMaterial);
                c.SetActive(false);
                Destroy(c);
                foreach (string name in new[] { "_BaseColor", "_Color" }) if (white.HasProperty(name)) white.SetColor(name, new Color(0.97f, 0.97f, 1f));
            }
            Vector3 h = bag.Kind.size * 0.5f;
            Transform inner = New("Wing (made in Play)", transform, new Vector3(side * h.x, h.y * 0.6f, 0f));
            Transform outer = New("Tip", inner, new Vector3(side * 0.30f, 0f, 0f));
            tips.Add(outer);
            for (int i = 0; i < 3; i++)
            {
                Feather(inner, new Vector3(side * 0.15f, -0.012f * i, 0.09f - i * 0.13f), new Vector3(0.31f, 0.022f, 0.125f));
                Feather(outer, new Vector3(side * (0.17f - i * 0.045f), -0.012f * i, 0.07f - i * 0.115f), new Vector3(0.34f - i * 0.09f, 0.018f, 0.105f));
            }
            return inner;
        }

        static Transform New(string name, Transform parent, Vector3 at)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        static void Feather(Transform on, Vector3 at, Vector3 size)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Feather";
            Collider c = g.GetComponent<Collider>();
            c.enabled = false;
            Destroy(c);
            g.transform.SetParent(on, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = white;
        }

        void Pose() { Flap(); }

        void Flap()
        {
            float size = Mathf.SmoothStep(0.02f, 1f, grown), beat = clock * FlapsPerSecond * 2f * Mathf.PI;
            float up = Mathf.Sin(beat) * FlapAngle + 8f, tip = Mathf.Sin(beat - 0.9f) * FlapAngle * 0.7f;
            left.localScale = right.localScale = Vector3.one * size;
            left.localRotation = Quaternion.Euler(0f, 0f, -up);
            right.localRotation = Quaternion.Euler(0f, 0f, up);
            tips[0].localRotation = Quaternion.Euler(0f, 0f, -tip);
            tips[1].localRotation = Quaternion.Euler(0f, 0f, tip);
        }

        // ---------------------------------------------------------------- saved games: it has landed there already

        static CtbFlight Of(CtbBag b) { return all.Find(f => f != null && f.bag == b && f.step != Step.Fold); }

        public static Vector3 PlaceToSave(CtbBag b)
        {
            CtbFlight f = Of(b);
            return f != null ? f.land : BobCrane.PlaceToSave(b.transform);
        }

        public static Quaternion TurnToSave(CtbBag b)
        {
            CtbFlight f = Of(b);
            return f != null ? f.turn : b.transform.rotation;
        }
    }
}
