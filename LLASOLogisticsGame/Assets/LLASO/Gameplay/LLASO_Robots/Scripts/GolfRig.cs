using System.Collections.Generic;
using LLASO.Loading;
using LLASO.PlayMode;
using UnityEngine;

namespace LLASO.Robots
{
    // How Golf stands: where its bridge and carriage are, and what its arm does. In the space of the CargoGrid, in metres and degrees.
    public struct GolfPose
    {
        public float z, x;                      // the bridge along the container, the carriage across it
        public float turn;                      // where the arm points: 0 = right (+z), 180 = left, 90 = out of the door
        public float reach, high;               // from the column to the wrist, and how high the wrist is
        public float hand;                      // 0 = the fingers point ahead, 90 = down
        public float lift;                      // the column slides up, 0 to 0.17
    }

    // Golf inside the container. It is the team's own rail arm, at the size it was drawn (its README says it is made for a container).
    // Resources/GolfParts has the very same triangles, cut at the joints. Its rail lies across the container now, on two runners, so
    // it is a bridge: that way its hand gets everywhere, although the racks leave only 45 cm under the ceiling.
    public class GolfRig
    {
        public const float Top = 2.285f;                        // of its rail. The ceiling is at 2.294 where it is lowest
        const float MiddleX = -0.03f, OnRail = 0.84f;           // the middle of the container, and how far the carriage goes from there
        public const float EndZ = 5.7f;
        const float ShoulderY = -0.65f, Upper = 0.36f, Lower = 0.34f, UpperAngle = 30f, LowerAngle = 70f;    // of the model
        public const float HandLong = 0.30f;                    // from the wrist to the fingertips
        public const float MaxLift = 0.17f;

        readonly Transform root, bridge;
        readonly ModelParts made;
        readonly Dictionary<string, Transform> parts;
        readonly Vector3 inner, left, right;
        readonly Transform grid;

        public GolfPose Now { get; private set; }
        public Transform Root { get { return root; } }
        public Transform Column { get { return parts["Turntable"]; } }
        public Transform Hand { get { return parts["Gripper"]; } }
        public Transform Part(string name) { return parts[name]; }

        // The Golf of the scene, which hangs outside. Null when it isn't there.
        public static Renderer InTheScene(out GameObject g)
        {
            g = GameObject.Find("Golf");
            Renderer best = null;
            if (g != null) foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true)) if (best == null || r.sharedMaterials.Length > best.sharedMaterials.Length) best = r;
            return best;
        }

        public static GolfRig Make(Renderer like, Transform grid, Transform parent)
        {
            TextAsset data = Resources.Load<TextAsset>("GolfParts");
            return data != null && like != null ? new GolfRig(like, grid, parent, data.bytes) : null;
        }

        GolfRig(Renderer like, Transform grid, Transform parent, byte[] data)
        {
            this.grid = grid;
            root = new GameObject("Golf (in the container, made in Play)").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(grid.TransformPoint(new Vector3(MiddleX, Top, 0f)), grid.rotation);
            bridge = new GameObject("Bridge").transform;
            bridge.SetParent(root, false);
            made = new ModelParts(data, like, bridge, "Golf ");
            parts = made.parts;
            string[] chain = { "Carriage", "ColumnOuter", "ColumnInner", "Turntable", "Shoulder", "UpperArm", "Forearm", "Wrist", "Gripper" };
            for (int i = 1; i < chain.Length; i++) Hang(chain[i], chain[i - 1]);
            Hang("FingerL", "Gripper");
            Hang("FingerR", "Gripper");
            inner = parts["ColumnInner"].localPosition;
            left = parts["FingerL"].localPosition;
            right = parts["FingerR"].localPosition;
        }

        void Hang(string part, string on)
        {
            parts[part].SetParent(parts[on], false);
            parts[part].localPosition = made.pivots[part] - made.pivots[on];
        }

        public void Remove() { made.Remove(); }

        public static float ClampX(float x) { return Mathf.Clamp(x, MiddleX - OnRail, MiddleX + OnRail); }

        // Right away. "closed": the fingers, from 0 to 1.
        public void Set(GolfPose p, float closed)
        {
            p.x = ClampX(p.x);
            p.z = Mathf.Clamp(p.z, -EndZ, EndZ);
            p.lift = Mathf.Clamp(p.lift, 0f, MaxLift);
            Now = p;
            bridge.localPosition = new Vector3(0f, 0f, p.z);
            parts["Carriage"].localPosition = new Vector3(p.x - MiddleX, 0f, 0f);
            parts["ColumnInner"].localPosition = inner + Vector3.up * p.lift;
            parts["Turntable"].localRotation = Quaternion.Euler(0f, p.turn, 0f);

            // The elbow, from the lengths of the arm.
            float down = Top + ShoulderY + p.lift - p.high, d = Mathf.Clamp(Mathf.Sqrt(p.reach * p.reach + down * down), Upper - Lower + 0.02f, Upper + Lower - 0.001f);
            float straight = Mathf.Atan2(down, p.reach) * Mathf.Rad2Deg;
            float upper = straight - Corner(Upper, d, Lower), lower = straight + Corner(Lower, d, Upper);
            parts["UpperArm"].localRotation = Quaternion.Euler(upper - UpperAngle, 0f, 0f);
            parts["Forearm"].localRotation = Quaternion.Euler(lower - LowerAngle - (upper - UpperAngle), 0f, 0f);
            parts["Wrist"].localRotation = Quaternion.Euler(p.hand - 90f - (lower - LowerAngle), 0f, 0f);
            Vector3 in_ = new Vector3(0.03f * Mathf.Clamp01(closed), 0f, 0f);
            parts["FingerL"].localPosition = left - in_ * Mathf.Sign(left.x);
            parts["FingerR"].localPosition = right - in_ * Mathf.Sign(right.x);
        }

        // The corner of a triangle between the sides a and b, in degrees. c is across from it.
        static float Corner(float a, float b, float c) { return Mathf.Acos(Mathf.Clamp((a * a + b * b - c * c) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg; }

        // Between the fingertips, in the space of the CargoGrid.
        public static Vector3 TipOf(GolfPose p)
        {
            float a = p.hand * Mathf.Deg2Rad, r = p.reach + HandLong * Mathf.Cos(a), t = p.turn * Mathf.Deg2Rad;
            return new Vector3(p.x + r * Mathf.Sin(t), p.high - HandLong * Mathf.Sin(a), p.z + r * Mathf.Cos(t));
        }

        // How far a point on the floor is from the column and the hand.
        public static float Away(GolfPose p, Vector3 at)
        {
            Vector3 tip = TipOf(p);
            Vector2 a = new Vector2(p.x, p.z), way = new Vector2(tip.x, tip.z) - a, to = new Vector2(at.x, at.z) - a;
            float l = way.x * way.x + way.y * way.y, k = l > 0.0001f ? Mathf.Clamp01((to.x * way.x + to.y * way.y) / l) : 0f;
            return (to - way * k).magnitude;
        }
    }
}
