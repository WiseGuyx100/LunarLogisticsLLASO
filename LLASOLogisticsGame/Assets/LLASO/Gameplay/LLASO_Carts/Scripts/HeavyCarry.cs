using System.Collections.Generic;
using System.Reflection;
using LLASO.Loading;
using LLASO.Orders;
using LLASO.Packing;
using TMPro;
using UnityEngine;

namespace LLASO.Carts
{
    // Makes carrying feel like carrying. The heavier the thing in the player's hands, the slower they walk, and it stays right in
    // front of them. (Bravo's upgrades make CTBs lighter: CtbUpgrades.) Big things are held low and turn see-through, so they don't block the view. A cart slows the player down too,
    // but far less than carrying the same weight. What is too heavy to lift (TooHeavy) stays on the floor and slides.
    //
    // FirstPersonPickup still does the picking up and the putting down, and FPSMovement the walking. Neither script is changed:
    // this one runs after them, and sets the speeds of FPSMovement for as long as something is carried.
    // PackingStation adds this when the game starts.
    [DefaultExecutionOrder(300)]
    public class HeavyCarry : MonoBehaviour
    {
        public static HeavyCarry Instance { get; private set; }

        // ---- the numbers to play with ----
        const float NoWeight = 4f;              // kg that nobody feels
        const float HalfSpeedAt = 32f;          // this many kg more, and the player walks half as fast
        const float Slowest = 0.24f;            // of the normal speed
        const float Robotic = 0.2f;             // of the weight, with Charlie's "Machine Love"
        const float NoRunning = 15f;            // kg from which running is walking
        const float CartEmpty = 0.9f, CartFull = 0.5f, RackFull = 0.42f;
        const float SeeThrough = 0.35f;         // how solid a big thing still looks, 1 = not see-through
        const float BigFrom = 0.45f;            // metres. CTBs are always big

        const float Grip = 30f, TurnGrip = 25f; // how firmly it is held

        ItemInspector inspector;
        FirstPersonPickup hands;
        CharacterController player;
        GridContainer container;

        Rigidbody body;                         // what the player holds
        Vector3 size;
        bool big, shoved;
        CargoRack rack;                         // the one the player pushes, it is see-through too
        Quaternion hold;                        // how it is turned, seen from the player
        float oldTopSpin;

        class Seen { public Renderer renderer; public Material[] before; }
        readonly List<Seen> seen = new List<Seen>();
        readonly List<Renderer> texts = new List<Renderer>();
        readonly Dictionary<Material, Material> clear = new Dictionary<Material, Material>();

        Component walker;
        FieldInfo walk, run, crouch, jump;
        float walk0, run0, crouch0, jump0;
        float pace = 1f;

        public float Pace { get { return pace; } }              // 1 = normal speed
        public bool IsBig { get { return body != null && big; } }

        void Awake() { Instance = this; }

        void Start()
        {
            inspector = FindFirstObjectByType<ItemInspector>();
            hands = FindFirstObjectByType<FirstPersonPickup>();
            container = FindFirstObjectByType<GridContainer>();
            if (hands != null) player = hands.GetComponentInParent<CharacterController>();
            FPSMovement w = player != null ? player.GetComponent<FPSMovement>() : null;
            if (w == null) w = FindFirstObjectByType<FPSMovement>();
            if (w == null) { Debug.LogWarning("Carrying: FPSMovement wasn't found, so heavy things don't slow the player down."); return; }
            walk = Field("walkSpeed");
            run = Field("runSpeed");
            crouch = Field("crouchSpeed");
            jump = Field("jumpForce");
            if (walk == null || run == null) { Debug.LogWarning("Carrying: walkSpeed and runSpeed weren't found in FPSMovement, so heavy things don't slow the player down."); return; }
            walker = w;
        }

        static FieldInfo Field(string name) { return typeof(FPSMovement).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); }

        void OnDisable()
        {
            End();
            SetPace(1f, true, 1f);
        }

        void OnDestroy()
        {
            foreach (Material m in clear.Values) Destroy(m);
            if (Instance == this) Instance = null;
        }

        // The part of the normal speed that is left with this many kg in the player's hands.
        public static float PaceWith(float kg)
        {
            return Mathf.Max(Slowest, 1f / (1f + Mathf.Max(0f, kg - NoWeight) / HalfSpeedAt));
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            Rigidbody now = Held();
            if (now != body)
            {
                End();
                if (now != null) Begin(now);
            }
            CargoRack rolls = LoadingStation.Pushed;
            if (rolls != rack)
            {
                if (rack != null && body == null) Solid();
                rack = rolls;
                if (rack != null) Fade(rack);
            }
            SupplyCart cart = CartStation.Instance != null ? CartStation.Instance.Pushed : null;
            if (cart != null) SetPace(Mathf.Lerp(CartEmpty, CartFull, cart.Load / cart.Made.limit), false, 0f);
            else if (rack != null) SetPace(Mathf.Lerp(Mathf.Lerp(CartEmpty, RackFull, rack.Felt / CargoRack.Limit), CtbUpgrades.Quick, rack.Lifted), false, 0f);
            else if (body != null)
            {
                CtbBag ctb = body.GetComponent<CtbBag>();
                float kg = CtbUpgrades.Felt(body) * (Robots.PlayerBuffs.Works ? Robotic : 1f), slow = PaceWith(ctb != null ? kg + NoWeight : kg);       // every CTB is felt, even a 1U
                if (CtbUpgrades.Lifts(ctb)) SetPace(CtbUpgrades.Quick, true, 1f);
                else SetPace(slow, kg < NoRunning, Mathf.Lerp(0.4f, 1f, slow));
            }
            else SetPace(1f, true, 1f);

            if (body == null) return;
            // The arrow keys: FirstPersonPickup has turned it already in this frame.
            if (!shoved && (GameControls.TurnLeftHeld() || GameControls.TurnRightHeld() || GameControls.TipUpHeld() || GameControls.TipDownHeld()))
                hold = Quaternion.Inverse(Facing()) * body.rotation;
        }

        void LateUpdate()
        {
            if (body != null && Held() != body) End();              // put down in this frame
            Camera cam = Camera.main;
            if (body == null || cam == null) return;
            foreach (Renderer t in texts)                           // only the signs on the player's side, or the others show through
                if (t != null) t.enabled = Vector3.Dot(t.transform.forward, t.transform.position - cam.transform.position) > 0f;
        }

        Rigidbody Held()
        {
            ItemInfo info = inspector != null && hands != null && hands.isActiveAndEnabled ? inspector.heldItem : null;
            if (info == null) return null;
            Rigidbody b = info.GetComponent<Rigidbody>();
            return b != null && !b.useGravity && !b.isKinematic ? b : null;
        }

        static Quaternion Facing()
        {
            Camera cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(f.normalized) : Quaternion.identity;
        }

        void Begin(Rigidbody b)
        {
            body = b;
            CtbBag ctb = b.GetComponent<CtbBag>();
            SupplyItem supply = b.GetComponent<SupplyItem>();
            BoxCollider box = b.GetComponent<BoxCollider>();
            size = ctb != null ? ctb.Kind.size : supply != null ? supply.size : box != null ? Vector3.Scale(box.size, b.transform.lossyScale) : Vector3.one * 0.3f;
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            big = ctb != null || Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > BigFrom;
            hold = Quaternion.Inverse(Facing()) * b.rotation;
            shoved = TooHeavy.Is(b);
            if (big && !shoved) hold = Square(hold);
            oldTopSpin = b.maxAngularVelocity;
            b.maxAngularVelocity = 20f;
            if (big) Fade(b);
        }

        void End()
        {
            if (body != null) body.maxAngularVelocity = oldTopSpin;     // FirstPersonPickup puts everything else back
            body = null;
            Solid();
        }

        void Solid()
        {
            foreach (Seen s in seen) if (s.renderer != null) s.renderer.sharedMaterials = s.before;
            seen.Clear();
            foreach (Renderer t in texts) if (t != null) t.enabled = true;
            texts.Clear();
        }

        // Straight in the arms, with the long side across.
        Quaternion Square(Quaternion q)
        {
            Vector3 f = Axis(q * Vector3.forward), u = q * Vector3.up;
            u -= f * Vector3.Dot(u, f);
            q = Quaternion.LookRotation(f, Axis(u));
            return Reach(q, Vector3.forward) > Reach(q, Vector3.right) + 0.01f ? Quaternion.Euler(0f, 90f, 0f) * q : q;
        }

        static Vector3 Axis(Vector3 v)
        {
            float x = Mathf.Abs(v.x), y = Mathf.Abs(v.y), z = Mathf.Abs(v.z);
            return x >= y && x >= z ? new Vector3(Mathf.Sign(v.x), 0f, 0f) : y >= z ? new Vector3(0f, Mathf.Sign(v.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(v.z));
        }

        // Half as long as it is in that direction, when it is turned like that.
        float Reach(Quaternion turn, Vector3 way)
        {
            Vector3 v = Quaternion.Inverse(turn) * way;
            return 0.5f * (Mathf.Abs(v.x) * size.x + Mathf.Abs(v.y) * size.y + Mathf.Abs(v.z) * size.z);
        }

        // ---------------------------------------------------------------- holding it

        // FirstPersonPickup moved it a moment ago, slower the heavier it is. That made it trail behind the player.
        void FixedUpdate()
        {
            if (body == null || Held() != body) return;
            Camera cam = Camera.main;
            if (cam == null || (container != null && container.IsInside(cam.transform.position + cam.transform.forward)))     // there it keeps to the grid
            {
                body.constraints = RigidbodyConstraints.FreezeRotation;
                return;
            }
            Vector3 along = player != null ? player.velocity : Vector3.zero;
            if (shoved)
            {
                Vector3 v = along + Limit((OnTheFloor(cam) - body.worldCenterOfMass) * 12f, 3f);
                v.y = -0.3f;
                body.linearVelocity = v;
            }
            else if (big) body.linearVelocity = along + Limit((InTheArms(cam) - body.worldCenterOfMass) * Grip, 10f);
            else body.linearVelocity += along;

            body.constraints = RigidbodyConstraints.None;
            float angle;
            Vector3 axis;
            (Facing() * hold * Quaternion.Inverse(body.rotation)).ToAngleAxis(out angle, out axis);
            if (angle > 180f) angle -= 360f;
            body.angularVelocity = Mathf.Abs(angle) < 0.05f ? Vector3.zero : Limit(axis * (angle * Mathf.Deg2Rad * TurnGrip), 18f);
        }

        static Vector3 Limit(Vector3 v, float most) { return v.magnitude > most ? v.normalized * most : v; }

        // In front of the player's feet.
        Vector3 OnTheFloor(Camera cam)
        {
            Quaternion facing = Facing();
            Vector3 flat = facing * Vector3.forward, p = cam.transform.position + flat * (Reach(facing * hold, flat) + 0.5f);
            p.y = body.worldCenterOfMass.y;
            return p;
        }

        // The place for the middle of a big thing: against the chest, a little below the eyes. It goes up and down with the view.
        public Vector3 InTheArms(Camera cam)
        {
            Quaternion facing = Facing();
            Vector3 flat = facing * Vector3.forward;
            float deep = Reach(facing * hold, flat), high = Reach(facing * hold, Vector3.up);
            float up = Mathf.Clamp(cam.transform.forward.y, -0.75f, 0.6f), level = Mathf.Sqrt(1f - up * up), arm = 0.42f + deep;
            return cam.transform.position + flat * Mathf.Max(arm * level, deep + 0.34f) + Vector3.up * (arm * up - 0.15f - high);
        }

        // ---------------------------------------------------------------- walking

        void SetPace(float part, bool running, float jumping)
        {
            if (walker == null) return;
            bool free = part == 1f;
            part *= Robots.PlayerBuffs.Speed;                   // "Machine Love"
            if (pace == 1f)
            {
                if (part == 1f) return;
                walk0 = (float)walk.GetValue(walker);               // whatever the team has set there
                run0 = (float)run.GetValue(walker);
                crouch0 = crouch != null ? (float)crouch.GetValue(walker) : 0f;
                jump0 = jump != null ? (float)jump.GetValue(walker) : 0f;
            }
            pace = part;
            if (free) { running = true; jumping = 1f; }
            walk.SetValue(walker, walk0 * part);
            run.SetValue(walker, (running ? run0 : walk0) * part);
            if (crouch != null) crouch.SetValue(walker, crouch0 * part);
            if (jump != null) jump.SetValue(walker, jump0 * jumping);
        }

        // ---------------------------------------------------------------- see-through

        void Fade(Component b)
        {
            foreach (Renderer r in b.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (r.GetComponent<TMP_Text>() != null) { texts.Add(r); continue; }
                Material[] before = r.sharedMaterials, now = new Material[before.Length];
                for (int i = 0; i < now.Length; i++) now[i] = Clear(before[i]);
                seen.Add(new Seen { renderer = r, before = before });
                r.sharedMaterials = now;
            }
        }

        // The same material, but like glass. Works for URP Lit and Unlit. Anything else becomes a plain Lit one in its color.
        Material Clear(Material from)
        {
            if (from == null) return null;
            Material m;
            if (clear.TryGetValue(from, out m) && m != null) return m;
            m = new Material(from);
            if (!m.HasProperty("_Surface"))
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                if (lit != null)
                {
                    Destroy(m);
                    m = new Material(lit);
                    m.SetColor("_BaseColor", from.HasProperty("_BaseColor") ? from.GetColor("_BaseColor") : from.HasProperty("_Color") ? from.GetColor("_Color") : Color.white);
                    Texture picture = from.HasProperty("_BaseMap") ? from.GetTexture("_BaseMap") : from.HasProperty("_MainTex") ? from.GetTexture("_MainTex") : null;
                    if (picture != null) m.SetTexture("_BaseMap", picture);
                }
            }
            foreach (string name in new[] { "_BaseColor", "_Color" })
            {
                if (!m.HasProperty(name)) continue;
                Color c = m.GetColor(name);
                c.a = SeeThrough;
                m.SetColor(name, c);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_SrcBlend", 5f);                // SrcAlpha
            m.SetFloat("_DstBlend", 10f);               // OneMinusSrcAlpha
            m.SetFloat("_SrcBlendAlpha", 1f);
            m.SetFloat("_DstBlendAlpha", 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 2f);                    // no insides
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.renderQueue = 3000;
            clear[from] = m;
            return m;
        }
    }
}
