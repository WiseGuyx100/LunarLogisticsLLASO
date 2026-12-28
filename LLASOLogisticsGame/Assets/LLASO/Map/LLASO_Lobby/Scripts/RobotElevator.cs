using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LLASO.Lobby
{
    // The two-floor elevator between the lobby and the upstairs hallway, for the player and for the robots.
    //
    //   In front of the doors: they open by themselves, or E calls the elevator when it is on the other floor.
    //   Inside:                E rides to the other floor.
    //
    // It works the same on foot and while driving a robot. Everybody standing in the cab comes along.
    //
    // For robot scripts (floors are 1 and 2):
    //   elevator.Call(1);            brings the cab to floor 1 and opens the doors
    //   elevator.SendTo(2);          closes the doors and rides to floor 2
    //   elevator.IsOpenAt(2)         true when a robot can drive in or out
    //   elevator.Arrived += f => ... called with the floor number each time the cab has arrived
    [DefaultExecutionOrder(-50)]         // moves the riders before their own scripts move them, so nobody jitters
    [DisallowMultipleComponent]
    public class RobotElevator : MonoBehaviour
    {
        [Header("Parts (filled in by the builder)")]
        public Transform cab;
        public Transform cable;
        public Transform[] doorPanels = new Transform[0];       // 3 for floor 1, then 3 for floor 2
        public BoxCollider[] doorBlocks = new BoxCollider[0];   // one per floor: solid while the door is shut
        public TMP_Text[] displays = new TMP_Text[0];
        public Bounds cabBounds;                                // inside of the cab on floor 1, local space
        public Bounds doorBounds;                               // doorway on floor 1, local space (front = +Z)
        public float floorHeight = 4.35f;

        [Header("Feel")]
        [Tooltip("Metres per second.")] public float speed = 1.7f;
        [Tooltip("Seconds to open or close.")] public float doorTime = 1.0f;
        [Tooltip("Seconds the doors stay open when nobody is near.")] public float stayOpen = 5f;
        [Tooltip("How far in front of the doors the elevator notices you, in metres.")] public float zoneDepth = 2.4f;
        [Range(0.02f, 0.08f)] public float promptScale = 0.038f;

        public event Action<int> Arrived;

        // 1 or 2: the floor the cab is at, or was at last while it moves
        public int Floor { get { return level + 1; } }
        public bool IsMoving { get { return moving; } }
        public bool IsOpenAt(int floor) { return !moving && floor == Floor && open[level] > 0.98f; }

        // Bring the cab to a floor (1 or 2) and open its doors.
        public void Call(int floor) { Request(floor); }

        // Ride to a floor (1 or 2). The same thing as Call, named for whoever is already inside.
        public void SendTo(int floor) { Request(floor); }

        const int PanelsPerDoor = 3;
        readonly float[] open = new float[2];                   // 0 shut .. 1 open
        readonly List<Transform> riders = new List<Transform>();
        int level, target;
        bool moving;
        float cabY, moveFrom, moveTime, moveLength, hold;
        Vector3 cabHome;
        Vector3[] panelHome;
        string prompt = "";
        bool promptKey;
        AudioSource voice;
        AudioClip chime;

        void Start()
        {
            if (cab == null || doorPanels.Length < 2 * PanelsPerDoor || doorBlocks.Length < 2) { enabled = false; return; }
            cabHome = cab.localPosition;
            panelHome = new Vector3[doorPanels.Length];
            for (int i = 0; i < doorPanels.Length; i++) panelHome[i] = doorPanels[i].localPosition;

            // The first elevator script looks for parts that aren't in the scene as separate objects. It would only get in the way.
            GameObject old = GameObject.Find("LLASO_ElevatorController");
            if (old != null) Destroy(old);

            chime = MakeChime();
            voice = cab.gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 2f;
            voice.maxDistance = 14f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.volume = 0.5f;
            Apply();
        }

        void Request(int floor)
        {
            int f = Mathf.Clamp(floor, 1, 2) - 1;
            if (moving && f == target) return;
            target = f;
            if (!moving && f == level) hold = stayOpen;
        }

        // ------------------------------------------------------------ every frame

        void Update()
        {
            float dt = Time.deltaTime;
            bool robot;
            Camera cam;
            Transform actor = Actor(out robot, out cam);
            bool inCab = false;
            int zone = -1;
            if (actor != null)
            {
                Vector3 p = transform.InverseTransformPoint(actor.position);
                inCab = InCab(p);
                if (!inCab) zone = ZoneOf(p, robot, cam);
            }

            prompt = "";
            if (!moving)
            {
                bool leaving = target != level;
                bool blocked = InDoorway(level);
                if (inCab && !leaving) Offer("Floor " + (2 - level), 2 - level);
                else if (zone >= 0 && zone != level && !leaving) Offer("Call elevator", zone + 1);
                leaving = target != level;

                bool wantOpen = leaving ? blocked : (inCab || zone == level || blocked || hold > 0f);
                if (leaving && blocked && inCab) { prompt = "Move away from the doors"; promptKey = false; }
                hold = inCab || zone == level ? stayOpen : Mathf.Max(0f, hold - dt);
                Slide(level, wantOpen, dt);
                Slide(1 - level, false, dt);
                if (leaving && !blocked && open[level] <= 0f) Depart();
            }
            else Travel(dt);

            Apply();
        }

        void Offer(string label, int floor)
        {
            prompt = label;
            promptKey = true;
            if (Pressed()) Request(floor);
        }

        void Slide(int f, bool wantOpen, float dt)
        {
            open[f] = Mathf.MoveTowards(open[f], wantOpen ? 1f : 0f, dt / Mathf.Max(0.05f, doorTime));
        }

        void Depart()
        {
            moving = true;
            moveFrom = cabY;
            moveTime = 0f;
            moveLength = Mathf.Max(0.5f, floorHeight / Mathf.Max(0.1f, speed)) * 1.25f;     // the ease-in and ease-out take a little longer
            FindRiders();
            ClearShaft();
        }

        void Travel(float dt)
        {
            moveTime += dt;
            float k = Mathf.Clamp01(moveTime / moveLength);
            float y = Mathf.Lerp(moveFrom, target * floorHeight, k * k * (3f - 2f * k));
            float dy = y - cabY;
            cabY = y;
            cab.localPosition = cabHome + Vector3.up * cabY;
            Vector3 step = transform.TransformVector(Vector3.up * dy);
            float cabFloor = cabBounds.min.y + cabY;
            foreach (Transform t in riders)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                // never below the cab's floor, whatever a rider's own gravity did last frame
                float sunk = cabFloor - (transform.InverseTransformPoint(t.position + step).y - FeetOffset(t));
                Shift(t, step + (sunk > 0.02f ? transform.TransformVector(Vector3.up * sunk) : Vector3.zero));
            }
            Physics.SyncTransforms();
            if (k < 1f) return;

            moving = false;
            level = target;
            hold = stayOpen;
            riders.Clear();
            if (voice != null) voice.PlayOneShot(chime);
            if (Arrived != null) Arrived(level + 1);
        }

        // ------------------------------------------------------------ who rides, who waits

        // The robot that is being driven, otherwise the player.
        Transform Actor(out bool robot, out Camera view)
        {
            view = ActiveCamera();
            Component driven = DrivenRobot();
            robot = driven != null;
            if (robot) return driven.transform;
            if (player == null || !player.gameObject.activeInHierarchy) player = FindPlayer(view);
            return player;
        }

        Transform player;

        static Transform FindPlayer(Camera view)
        {
            GameObject named = GameObject.Find("Player");
            CharacterController cc = named != null ? named.GetComponentInChildren<CharacterController>() : null;
            if (cc == null && view != null) cc = view.GetComponentInParent<CharacterController>();
            if (cc != null) return cc.transform;
            return named != null ? named.transform : null;
        }

        static Camera ActiveCamera()
        {
            Camera best = null;
            foreach (Camera c in Camera.allCameras)
                if (c.targetTexture == null && (best == null || c.depth > best.depth)) best = c;
            return best;
        }

        // RobotControlHub.Controlled, looked up by name so this pack also compiles in a project without the robots.
        static FieldInfo hubField;
        static bool hubSearched;

        internal static Component DrivenRobot()
        {
            if (!hubSearched)
            {
                hubSearched = true;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = a.GetType("RobotControlHub");
                    if (t == null) continue;
                    hubField = t.GetField("Controlled", BindingFlags.Public | BindingFlags.Static);
                    break;
                }
            }
            Component c = hubField != null ? hubField.GetValue(null) as Component : null;
            return c != null ? c : null;
        }

        bool InCab(Vector3 p)
        {
            return p.x > cabBounds.min.x && p.x < cabBounds.max.x && p.z > cabBounds.min.z && p.z < doorBounds.min.z
                   && p.y > cabY - 0.4f && p.y < cabY + 2.6f;
        }

        // 0 or 1: standing in front of that floor's doors. -1: not there. On foot you also have to face the elevator,
        // so E stays free for the office door right next to it.
        int ZoneOf(Vector3 p, bool robot, Camera cam)
        {
            float half = doorBounds.extents.x + 0.35f;
            if (Mathf.Abs(p.x - doorBounds.center.x) > half || p.z < doorBounds.min.z || p.z > doorBounds.max.z + zoneDepth) return -1;
            int f = p.y > -0.6f && p.y < 2.4f ? 0 : (p.y > floorHeight - 0.6f && p.y < floorHeight + 2.4f ? 1 : -1);
            if (f < 0 || robot || cam == null) return f;
            Vector3 look = transform.InverseTransformDirection(cam.transform.forward);
            look.y = 0f;
            Vector3 to = doorBounds.center - transform.InverseTransformPoint(cam.transform.position);
            to.y = 0f;
            return Vector3.Dot(look.normalized, to.normalized) > 0.55f ? f : -1;
        }

        Collider[] Overlap(Bounds local, float y)
        {
            Vector3 s = transform.lossyScale;
            Vector3 half = Vector3.Scale(local.extents, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
            return Physics.OverlapBox(transform.TransformPoint(local.center + Vector3.up * y), half, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        }

        // Something that moves on its own: the player, a robot, or a loose box.
        static Transform Mover(Collider c)
        {
            CharacterController cc = c.GetComponentInParent<CharacterController>();
            if (cc != null) return cc.transform;
            Rigidbody rb = c.attachedRigidbody;
            return rb != null && !rb.isKinematic ? rb.transform : null;
        }

        bool InDoorway(int f)
        {
            Bounds b = doorBounds;
            b.Expand(new Vector3(-0.1f, -0.1f, 0.06f));
            foreach (Collider c in Overlap(b, f * floorHeight))
                if (Mover(c) != null) return true;
            return false;
        }

        void FindRiders()
        {
            riders.Clear();
            Bounds b = cabBounds;
            b.Expand(-0.2f);                                             // not somebody brushing past outside the glass
            foreach (Collider c in Overlap(b, cabY))
            {
                Transform t = Mover(c);
                if (t == null || riders.Contains(t)) continue;
                bool carried = false;                                    // a box sitting on a robot already moves with the robot
                foreach (Transform r in riders) if (t.IsChildOf(r)) carried = true;
                if (carried) continue;
                riders.RemoveAll(r => r.IsChildOf(t));
                riders.Add(t);
            }
        }

        // Nobody should ever be under or on top of the cab. If somebody is, put them back in front of the doors.
        void ClearShaft()
        {
            Bounds b = cabBounds;
            b.Expand(-0.2f);
            float other = cabY > floorHeight * 0.5f ? 0f : floorHeight;
            foreach (Collider c in Overlap(b, other))
            {
                Transform t = Mover(c);
                if (t == null || riders.Contains(t)) continue;
                Vector3 p = new Vector3(doorBounds.center.x, other + FeetOffset(t) + 0.05f, doorBounds.max.z + 1.4f);
                Shift(t, transform.TransformPoint(p) - t.position);
            }
        }

        // how high an object's own position is above its feet
        static float FeetOffset(Transform t)
        {
            CharacterController cc = t.GetComponent<CharacterController>();
            if (cc == null) return -10f;                                 // loose boxes: physics keeps them on the floor
            return -(cc.center.y - Mathf.Max(cc.height * 0.5f, cc.radius)) * Mathf.Abs(t.lossyScale.y);
        }

        static void Shift(Transform t, Vector3 by)
        {
            CharacterController cc = t.GetComponent<CharacterController>();
            if (cc != null)
            {
                bool was = cc.enabled;                                   // a CharacterController ignores position changes while it is on
                cc.enabled = false;
                t.position += by;
                cc.enabled = was;
                return;
            }
            t.position += by;
        }

        // ------------------------------------------------------------ looks and sound

        void Apply()
        {
            for (int f = 0; f < 2; f++)
            {
                float k = open[f] * open[f] * (3f - 2f * open[f]);
                for (int i = 0; i < PanelsPerDoor; i++)
                {
                    int n = f * PanelsPerDoor + i;
                    // the three panels slide up behind each other and disappear above the frame
                    float up = (doorBounds.size.y + 0.03f) * (PanelsPerDoor - i) / PanelsPerDoor;
                    doorPanels[n].localPosition = panelHome[n] + Vector3.up * (up * k);
                }
                bool solid = open[f] < 0.85f && !(open[f] > 0f && InDoorway(f));
                if (doorBlocks[f].enabled != solid) doorBlocks[f].enabled = solid;
            }
            if (cable != null)
            {
                float roof = cabHome.y + cabY + 3.12f;
                cable.localScale = new Vector3(1f, Mathf.Max(0.01f, cable.localPosition.y - roof), 1f);
            }
            string now = cabY > floorHeight * 0.5f ? "2" : "1";
            foreach (TMP_Text t in displays)
                if (t != null && t.text != now) t.text = now;
        }

        // A soft two-note bell made in code, so the pack needs no sound file.
        static AudioClip MakeChime()
        {
            const int rate = 44100;
            float[] s = new float[(int)(rate * 1.1f)];
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)rate;
                float a = Mathf.Sin(2f * Mathf.PI * 784f * t) * Mathf.Exp(-4.5f * t);
                float u = t - 0.22f;
                float b = u > 0f ? Mathf.Sin(2f * Mathf.PI * 1046.5f * u) * Mathf.Exp(-4.5f * u) : 0f;
                s[i] = 0.28f * (a + b) * Mathf.Clamp01(t * 200f);
            }
            AudioClip c = AudioClip.Create("ElevatorChime", s.Length, 1, rate, false);
            c.SetData(s, 0);
            return c;
        }

        static bool Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }

        // ---- prompt: the same dark panel with a white key cap as the level 2 doors ----
        static GUIStyle textStyle, keyStyle;

        void OnGUI()
        {
            if (string.IsNullOrEmpty(prompt) || Event.current.type != EventType.Repaint) return;
            int size = Mathf.Max(20, Mathf.RoundToInt(Screen.height * promptScale));
            if (textStyle == null)
            {
                textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
                keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            textStyle.fontSize = size;
            keyStyle.fontSize = size;
            textStyle.normal.textColor = Color.white;
            keyStyle.normal.textColor = new Color(0.04f, 0.05f, 0.13f);

            Vector2 text = textStyle.CalcSize(new GUIContent(prompt));
            float pad = size * 0.6f, key = size * 1.5f, left = promptKey ? key + pad * 0.8f : 0f;
            float w = pad + left + text.x + pad, h = key + pad;
            Rect panel = new Rect((Screen.width - w) / 2f, Screen.height * 0.72f, w, h);
            Color old = GUI.color;
            Fill(new Rect(panel.x - 3, panel.y - 3, panel.width + 6, panel.height + 6), new Color(0.55f, 0.23f, 0.86f, 0.95f));
            Fill(panel, new Color(0.04f, 0.05f, 0.13f, 0.92f));
            Rect cap = new Rect(panel.x + pad, panel.y + pad / 2f, key, key);
            if (promptKey)
            {
                Fill(new Rect(cap.x - 2, cap.y - 2, cap.width + 4, cap.height + 4), new Color(0.04f, 0.84f, 0f));
                Fill(cap, Color.white);
            }
            GUI.color = old;
            if (promptKey) GUI.Label(cap, "E", keyStyle);
            GUI.Label(new Rect(panel.x + pad + left, panel.y, text.x + 4, h), prompt, textStyle);
        }

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(cabBounds.center + Vector3.up * cabY, cabBounds.size);
            Gizmos.color = Color.cyan;
            for (int f = 0; f < 2; f++)
                Gizmos.DrawWireCube(new Vector3(doorBounds.center.x, f * floorHeight + 1.1f, doorBounds.max.z + zoneDepth * 0.5f),
                                    new Vector3(doorBounds.size.x + 0.7f, 2.2f, zoneDepth));
        }
    }
}
