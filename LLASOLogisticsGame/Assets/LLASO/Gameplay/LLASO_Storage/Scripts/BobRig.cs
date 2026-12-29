using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace LLASO.Storage
{
    // Lets the team's Bob move. Their model is one piece, so it can't bend. Resources/BobParts has the very same triangles, cut at
    // the joints (tools_test/storage/bobparts.py makes it from RoofRailRobot.obj), and this puts them together again with Bob's own
    // materials. Until he moves he looks exactly like the one in the scene.
    //
    // Everything in here is in Bob's own space: x along his rail, z the way his arm points, y up. Only Tip is in world space.
    public class BobRig
    {
        // from the model
        const float ShoulderY = -7.2f, ShoulderZ = 0.3f, WristToTip = 2.7232f, WristToHand = 0.35f, FingerY = -8.6368f;
        static readonly Vector2 UpperRest = new Vector2(3.8812f, 0.9677f), LowerRest = new Vector2(3.007f, -1.0945f);     // z, y
        const float MastUp = 1.1f, MastDown = 1.2f;            // how far the mast slides in and out
        const float OnRail = 7f;                                // how far the carriage goes from the middle of the rail
        static readonly Vector3 RestTip = new Vector3(0f, -10.05f, 7.1882f);

        readonly Transform root;
        readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        readonly Dictionary<string, Vector3> pivots = new Dictionary<string, Vector3>();
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly Renderer whole;                                // the one-piece Bob of the scene
        readonly Collider[] solid;
        readonly Transform bridge;                              // the warehouse's crane bridge, which carries his rail
        readonly Vector3 bridgeAt;
        readonly float low, high;                               // how far the bridge can go, along z

        // What it is doing now.
        float along, slide, turn, grip;
        Vector3 reached;

        public Transform Root { get { return root; } }
        public float Scale { get; private set; }
        public Vector3 RestAt { get { return root.TransformPoint(RestTip); } }
        public Vector3 Tip { get { return root.TransformPoint(reached); } }         // between his fingertips
        public float Bridge { get { return along * Scale; } }                        // metres from where it was
        public float ElbowHeight { get; private set; }
        public Vector3 Elbow { get; private set; }
        public Vector3 Wrist { get; private set; }

        // Null when Bob, or the data, isn't there. "runway" are the crane's rails under the roof.
        public static BobRig Make(Transform bob, Transform bridge, Transform runway, Transform parent)
        {
            TextAsset data = Resources.Load<TextAsset>("BobParts");
            Renderer whole = null;
            foreach (MeshRenderer r in bob.GetComponentsInChildren<MeshRenderer>()) if (whole == null || r.sharedMaterials.Length > whole.sharedMaterials.Length) whole = r;
            if (data == null || whole == null) return null;
            return new BobRig(bob, whole, bridge, runway, parent, data.bytes);
        }

        BobRig(Transform bob, Renderer whole, Transform bridge, Transform runway, Transform parent, byte[] data)
        {
            this.whole = whole;
            this.bridge = bridge;
            if (bridge != null) bridgeAt = bridge.position;
            root = new GameObject("Bob (moving, made in Play)").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(whole.transform.position, whole.transform.rotation);
            root.localScale = whole.transform.lossyScale;
            Scale = root.lossyScale.x;
            Read(data, whole.sharedMaterials);
            solid = bob.GetComponentsInChildren<Collider>();

            // The bridge stays on its runway.
            low = -8f / Scale;
            high = 9f / Scale;
            MeshRenderer rails = runway != null ? runway.GetComponentInChildren<MeshRenderer>() : null;
            if (rails != null && rails.bounds.size.x > 5f)
            {
                Vector3 ahead = root.forward;
                const float end = 1.35f;                        // half of the bridge, and the stops
                float a = Vector3.Dot(rails.bounds.min + new Vector3(end, 0f, 0f) - root.position, ahead) / Scale;
                float b = Vector3.Dot(rails.bounds.max - new Vector3(end, 0f, 0f) - root.position, ahead) / Scale;
                if (Mathf.Abs(ahead.x) > 0.9f) { low = Mathf.Min(a, b); high = Mathf.Max(a, b); }
            }
            Rest();
        }

        void Read(byte[] data, Material[] materials)
        {
            using (BinaryReader r = new BinaryReader(new MemoryStream(data), Encoding.ASCII))
            {
                r.ReadBytes(4);
                int count = r.ReadInt32();
                for (int p = 0; p < count; p++)
                {
                    string name = Name(r);
                    Vector3 pivot = Three(r);
                    int n = r.ReadInt32();
                    Vector3 min = Three(r), size = Three(r);
                    float u = r.ReadSingle(), v = r.ReadSingle(), us = r.ReadSingle(), vs = r.ReadSingle();
                    var at = new Vector3[n];
                    var normals = new Vector3[n];
                    var uv = new Vector2[n];
                    for (int i = 0; i < n; i++) at[i] = min + Vector3.Scale(size, new Vector3(r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f, r.ReadUInt16() / 65535f));
                    for (int i = 0; i < n; i++) normals[i] = new Vector3(r.ReadSByte() / 127f, r.ReadSByte() / 127f, r.ReadSByte() / 127f).normalized;
                    for (int i = 0; i < n; i++) uv[i] = new Vector2(u + us * r.ReadUInt16() / 65535f, v + vs * r.ReadUInt16() / 65535f);
                    int subs = r.ReadInt32();
                    var used = new Material[subs];
                    Mesh mesh = new Mesh { name = "Bob " + name };
                    mesh.vertices = at;
                    mesh.normals = normals;
                    mesh.uv = uv;
                    mesh.subMeshCount = subs;
                    for (int s = 0; s < subs; s++)
                    {
                        string material = Name(r);
                        var triangles = new int[r.ReadInt32()];
                        for (int i = 0; i < triangles.Length; i++) triangles[i] = r.ReadUInt16();
                        mesh.SetTriangles(triangles, s);
                        used[s] = Find(materials, material);
                    }
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    meshes.Add(mesh);
                    GameObject g = new GameObject(name);
                    g.transform.SetParent(root, false);
                    g.transform.localPosition = pivot;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer shown = g.AddComponent<MeshRenderer>();
                    shown.sharedMaterials = used;
                    shown.shadowCastingMode = whole.shadowCastingMode;
                    g.layer = whole.gameObject.layer;
                    parts[name] = g.transform;
                    pivots[name] = pivot;
                }
            }
        }

        static string Name(BinaryReader r) { return Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte())); }
        static Vector3 Three(BinaryReader r) { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, z); }

        static Material Find(Material[] all, string name)
        {
            foreach (Material m in all) if (m != null && m.name.StartsWith(name)) return m;
            return all.Length > 0 ? all[0] : null;
        }

        // The moving Bob is there, the one of the scene isn't, or the other way around. The scene itself doesn't change.
        public void Show(bool moving)
        {
            root.gameObject.SetActive(moving);
            if (whole != null) whole.enabled = !moving;
            foreach (Collider c in solid) if (c != null) c.enabled = !moving;
            if (!moving && bridge != null) bridge.position = bridgeAt;
        }

        public void Remove() { foreach (Mesh m in meshes) Object.Destroy(m); }

        public void Rest() { Reach(RestAt, RestTip.z * Scale, 0f, 0f, 0f); }

        // Puts the fingertips there, right away. "radius" is how far, in metres, his arm reaches out if he can choose. "side" is the way it
        // points: 0 = to Alpha, 180 = to packing. "hand" turns the fingers, in degrees of the world. "closed" goes from 0 to 1.
        public void Reach(Vector3 world, float radius, float side, float hand, float closed)
        {
            Vector3 tip = root.InverseTransformPoint(world);
            float r = radius / Scale;

            // The carriage goes along the rail and the bridge along its runway, so the arm can keep its reach.
            slide = Mathf.Clamp(tip.x - r * Mathf.Sin(side * Mathf.Deg2Rad), -OnRail, OnRail);
            float across = Mathf.Clamp(tip.x - slide, -r, r), out_ = Mathf.Sqrt(Mathf.Max(0f, r * r - across * across));
            along = Mathf.Clamp(tip.z - (Mathf.Cos(side * Mathf.Deg2Rad) >= 0f ? out_ : -out_), low, high);
            Vector3 flat = new Vector3(tip.x - slide, 0f, tip.z - along);
            float far = flat.magnitude;
            if (far > 0.05f) turn = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;

            // The mast slides, so the elbow never has to bend too sharply.
            float wristY = tip.y + WristToTip;
            float mast = Mathf.Clamp(wristY - UpperRest.y - LowerRest.y - ShoulderY, -MastDown, MastUp);
            float a = UpperRest.magnitude, b = LowerRest.magnitude, z = far - ShoulderZ, y = wristY - (ShoulderY + mast), d = Mathf.Sqrt(z * z + y * y);
            if (d > a + b - 0.01f)                              // out of reach: as far as it goes
            {
                float k = (a + b - 0.01f) / d;
                if (Mathf.Abs(z) < a + b - 0.01f) y = -Mathf.Sqrt((a + b - 0.01f) * (a + b - 0.01f) - z * z) * (y > 0f ? -1f : 1f);
                else { z *= k; y *= k; }
                d = Mathf.Sqrt(z * z + y * y);
            }
            d = Mathf.Max(d, a - b + 0.05f);
            float up = Mathf.Atan2(y, z) + Mathf.Acos(Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f));
            Vector2 elbow = new Vector2(a * Mathf.Cos(up), a * Mathf.Sin(up)), wrist = new Vector2(z, y);
            float down = Mathf.Atan2(wrist.y - elbow.y, wrist.x - elbow.x);

            Quaternion yaw = Quaternion.Euler(0f, turn, 0f);
            Vector3 mid = new Vector3(slide, 0f, along);
            Vector3 shoulder = mid + yaw * new Vector3(0f, ShoulderY + mast, ShoulderZ);
            Vector3 e = shoulder + yaw * new Vector3(0f, elbow.y, elbow.x), w = shoulder + yaw * new Vector3(0f, wrist.y, wrist.x);
            grip = closed;
            Quaternion palm = Quaternion.Inverse(root.rotation) * Quaternion.Euler(0f, hand, 0f) * root.rotation;

            Put("Rail", new Vector3(0f, 0f, along), Quaternion.identity);
            Put("Carriage", mid, Quaternion.identity);
            Put("Turret", mid, yaw);
            Put("MastOuter", mid, yaw);
            Put("MastMiddle", mid + Vector3.up * (pivots["MastMiddle"].y + mast * 0.5f), yaw, 1f + Mathf.Max(0f, -mast * 0.5f) / 0.98f);
            Put("MastCollar", mid + Vector3.up * (pivots["MastCollar"].y + mast * 0.5f), yaw);
            Put("MastInner", mid + Vector3.up * (pivots["MastInner"].y + mast), yaw, 1f + Mathf.Max(0f, -mast * 0.5f) / 0.55f);
            Put("MastHose", mid + Vector3.up * pivots["MastHose"].y, yaw, 1f - mast / 2.71f);
            Put("MastFoot", mid + Vector3.up * (pivots["MastFoot"].y + mast), yaw);
            Put("Shoulder", shoulder, yaw * Quaternion.Euler(-(up - Mathf.Atan2(UpperRest.y, UpperRest.x)) * Mathf.Rad2Deg, 0f, 0f));
            Put("Elbow", e, yaw * Quaternion.Euler(-(down - Mathf.Atan2(LowerRest.y, LowerRest.x)) * Mathf.Rad2Deg, 0f, 0f));
            Put("HandRoll", w + Vector3.down * WristToHand, palm);
            float inward = 0.3f * closed, drop = -7.3268f - FingerY;
            Put("FingerL", w + Vector3.down * drop + palm * new Vector3(inward, 0f, 0f), palm);
            Put("FingerR", w + Vector3.down * drop + palm * new Vector3(-inward, 0f, 0f), palm);
            reached = w + Vector3.down * WristToTip;
            if (bridge != null) bridge.position = bridgeAt + root.TransformVector(new Vector3(0f, 0f, along));
            Elbow = root.TransformPoint(e);
            Wrist = root.TransformPoint(w);
            ElbowHeight = Elbow.y;
        }

        void Put(string name, Vector3 at, Quaternion turned, float tall = 1f)
        {
            Transform t;
            if (!parts.TryGetValue(name, out t)) return;
            t.localPosition = at;
            t.localRotation = turned;
            t.localScale = new Vector3(1f, tall, 1f);
        }
    }
}
