using UnityEngine;

namespace LLASO.Office
{
    // Horizontal slat blind, built as one mesh at runtime. Aim at it and press E to cycle:
    // lowered with open slats -> lowered and closed -> raised -> lowered with open slats ...
    // Object frame: origin at the top centre of the window, +X along the width, the blind hangs down -Y,
    // the front (+Z) faces into the room.
    [DisallowMultipleComponent, ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WindowBlind : MonoBehaviour, IOfficeInteractable
    {
        public float width = 3.0f;
        public float drop = 3.3f;
        public enum State { LoweredOpen, LoweredClosed, Raised }
        public State state = State.LoweredOpen;

        [Tooltip("Slat spacing when lowered, metres.")]
        public float pitch = 0.06f;
        [Tooltip("Slat spacing when raised (stacked under the headrail).")]
        public float stackPitch = 0.009f;
        public float slatDepth = 0.05f;
        public float speed = 1.2f;   // lowering progress per second (0..1)

        const float RailH = 0.05f;
        float lowered = 1f, tilt;    // tilt 0 = open (horizontal), 1 = closed
        float shownLowered = -1f, shownTilt = -1f;
        Mesh mesh;
        BoxCollider box;

        public string Prompt
        {
            get
            {
                switch (state)
                {
                    case State.LoweredOpen: return "Close blinds";
                    case State.LoweredClosed: return "Raise blinds";
                    default: return "Lower blinds";
                }
            }
        }

        public void Interact()
        {
            state = state == State.LoweredOpen ? State.LoweredClosed : state == State.LoweredClosed ? State.Raised : State.LoweredOpen;
        }

        void Awake()
        {
            mesh = new Mesh { name = "BlindMesh", hideFlags = HideFlags.DontSave };   // rebuilt on load, never saved
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            lowered = state == State.Raised ? 0f : 1f;
            tilt = state == State.LoweredClosed ? 1f : 0f;
            Rebuild();
        }

        void OnDestroy()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }

        void Update()
        {
            if (mesh == null) return;
            float wantLower = state == State.Raised ? 0f : 1f;
            float wantTilt = state == State.LoweredClosed ? 1f : 0f;
            // close the slats before raising, open them only once lowered
            if (wantLower < lowered && tilt > 0f) wantTilt = 0f;
            tilt = Mathf.MoveTowards(tilt, wantTilt, Time.deltaTime * 2.5f);
            if (Mathf.Approximately(tilt, wantTilt) || wantLower > lowered)
                lowered = Mathf.MoveTowards(lowered, wantLower, Time.deltaTime * speed);
            if (!Mathf.Approximately(lowered, shownLowered) || !Mathf.Approximately(tilt, shownTilt)) Rebuild();
        }

        void Rebuild()
        {
            shownLowered = lowered;
            shownTilt = tilt;
            // keep the bottom rail (0.02 tall, centred on its y) at least 5 mm above the window sill
            int n = Mathf.Max(2, Mathf.FloorToInt((drop - RailH - 0.01f - 0.015f) / pitch) - 1);
            float step = Mathf.Lerp(stackPitch, pitch, lowered);
            var v = new System.Collections.Generic.List<Vector3>();
            var nrm = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var tri = new System.Collections.Generic.List<int>();
            float hw = width / 2f;
            AddBox(v, nrm, uv, tri, new Vector3(0f, -RailH / 2f, 0f), new Vector3(width + 0.02f, RailH, 0.07f), 0f);   // headrail
            float angle = Mathf.Lerp(0f, 78f, tilt);
            float y = -RailH - 0.01f;
            for (int i = 0; i < n; i++)
            {
                y -= step;
                AddBox(v, nrm, uv, tri, new Vector3(0f, y, 0f), new Vector3(width, 0.004f, slatDepth), angle);
            }
            y -= step;
            AddBox(v, nrm, uv, tri, new Vector3(0f, y, 0f), new Vector3(width, 0.02f, slatDepth + 0.006f), 0f);       // bottom rail
            for (int s = -1; s <= 1; s += 2)                                                                             // ladder cords
                AddBox(v, nrm, uv, tri, new Vector3(s * hw * 0.7f, (y - RailH) / 2f, slatDepth / 2f + 0.002f),
                       new Vector3(0.004f, -y - RailH, 0.002f), 0f);
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            box.center = new Vector3(0f, y / 2f, 0f);
            box.size = new Vector3(width + 0.02f, -y + 0.02f, 0.08f);
        }

        static void AddBox(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> nrm,
                           System.Collections.Generic.List<Vector2> uv, System.Collections.Generic.List<int> tri,
                           Vector3 c, Vector3 size, float tiltDeg)
        {
            Quaternion q = Quaternion.Euler(tiltDeg, 0f, 0f);
            Vector3 h = size / 2f;
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (Vector3 f in n)
            {
                Vector3 a = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 b = Vector3.Cross(f, a);
                int start = v.Count;
                Vector3[] corners = { -a - b, a - b, a + b, -a + b };
                for (int k = 0; k < 4; k++)
                {
                    Vector3 p = f + corners[k];
                    v.Add(c + q * Vector3.Scale(p, h));
                    nrm.Add(q * f);
                    uv.Add(new Vector2(k == 1 || k == 2 ? 1f : 0f, k >= 2 ? 1f : 0f));
                }
                // Unity front faces: Cross(b - a, c - a) points along the face normal
                tri.Add(start); tri.Add(start + 1); tri.Add(start + 2);
                tri.Add(start); tri.Add(start + 2); tri.Add(start + 3);
            }
        }
    }
}
