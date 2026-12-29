using UnityEngine;

namespace LLASO.Robots
{
    // The two arms on Hotel's turret: shoulder, elbow, gripper. Give each hand a place in the world, and the arm bends to it as far
    // as it can reach. Without a place it goes back to how the model was made.
    public class RobotArms
    {
        public float pace = 1f;                         // for upgrades
        const float Speed = 4.5f;                       // metres a second

        class Arm
        {
            public Transform upper, fore;
            public Quaternion upperRest, foreRest;
            public float first, second, out_;           // lengths in metres, and which way is outward
            public Vector3 hand;                        // where the hand is, in metres seen from the robot
            public Vector3 rest;
            public Vector3? goal;
        }

        readonly Transform robot;
        readonly Arm left, right;

        public bool Found { get { return left != null && right != null; } }

        public RobotArms(Transform robot)
        {
            this.robot = robot;
            left = Find("Arm_L", -1f);
            right = Find("Arm_R", 1f);
            if (!Found) Debug.LogWarning(robot.name + ": the arms weren't found in the model, so it works without moving them.");
        }

        Arm Find(string name, float outward)
        {
            Arm a = new Arm { out_ = outward };
            Transform grip = null;
            foreach (Transform t in robot.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name + "_Upper") a.upper = t;
                else if (t.name == name + "_Fore") a.fore = t;
                else if (t.name == name + "_Gripper") grip = t;
            }
            if (a.upper == null || a.fore == null || grip == null) return null;
            float size = Mathf.Abs(robot.lossyScale.y);
            a.first = a.fore.localPosition.magnitude * size;
            a.second = (grip.localPosition.magnitude + 0.15f) * size;       // up to the finger tips
            a.upperRest = a.upper.localRotation;
            a.foreRest = a.fore.localRotation;
            a.hand = a.rest = Seen(a.fore.position + a.fore.rotation * Vector3.forward * a.second);
            return a;
        }

        Vector3 Seen(Vector3 world) { return Quaternion.Inverse(robot.rotation) * (world - robot.position); }
        Vector3 World(Vector3 seen) { return robot.position + robot.rotation * seen; }

        // Null lets that arm rest.
        public void Reach(Vector3? leftHand, Vector3? rightHand)
        {
            if (!Found) return;
            left.goal = leftHand;
            right.goal = rightHand;
        }

        public Vector3 LeftHand { get { return Found ? World(left.hand) : robot.position; } }
        public Vector3 RightHand { get { return Found ? World(right.hand) : robot.position; } }

        public bool IsRight(Vector3 point) { return Seen(point).x >= 0f; }

        public void Move(float dt)
        {
            if (!Found) return;
            Move(left, dt);
            Move(right, dt);
        }

        void Move(Arm a, float dt)
        {
            Vector3 goal = a.goal != null ? Seen(a.goal.Value) : a.rest, way = goal - a.hand;
            float far = way.magnitude, step = Mathf.Min(far, Mathf.Max(0.6f, Mathf.Min(Speed, far * 9f)) * pace * dt);
            if (far > 0.0001f) a.hand += way * (step / far);
            if (a.goal == null && far < 0.005f)
            {
                a.upper.localRotation = a.upperRest;
                a.fore.localRotation = a.foreRest;
                return;
            }
            Vector3 shoulder = a.upper.position, to = World(a.hand) - shoulder;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a.first - a.second) + 0.02f, (a.first + a.second) * 0.995f);
            to = to.sqrMagnitude > 0.0001f ? to.normalized : robot.forward;
            float along = (a.first * a.first + d * d - a.second * a.second) / (2f * d), up = Mathf.Sqrt(Mathf.Max(0f, a.first * a.first - along * along));
            Vector3 bend = Vector3.up + robot.right * (0.3f * a.out_) - robot.forward * 0.2f;       // the elbow points up, and a bit outward
            bend = (bend - to * Vector3.Dot(bend, to)).normalized;
            Vector3 elbow = shoulder + to * along + bend * up, tip = shoulder + to * d;
            a.upper.rotation = Quaternion.LookRotation(elbow - shoulder, bend);
            a.fore.rotation = Quaternion.LookRotation(tip - elbow, bend);
        }
    }
}
