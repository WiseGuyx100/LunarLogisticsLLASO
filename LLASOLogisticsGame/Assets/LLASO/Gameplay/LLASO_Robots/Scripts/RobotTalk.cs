using System.Collections.Generic;
using UnityEngine;

namespace LLASO.Robots
{
    // A robot the player can look at and press E on.
    public interface ITalkingRobot
    {
        float Distance(Ray view, float reach);      // infinite when the view doesn't hit it
        string Prompt { get; }
        bool Answers { get; }                       // E does something, it isn't only an explanation
        void Use(bool wantsCart);
    }

    public static class RobotTalk
    {
        public static readonly List<ITalkingRobot> All = new List<ITalkingRobot>();

        // True while the player carries something for a robot, a spare battery for example. Then E is not for talking.
        public static bool HandsFull;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void NewGame() { HandsFull = false; }

        // The robot the player looks at, or null.
        public static ITalkingRobot Nearest(Ray view, float reach, out float distance)
        {
            ITalkingRobot found = null;
            distance = float.PositiveInfinity;
            if (HandsFull) return null;
            foreach (ITalkingRobot r in All)
            {
                float d = r.Distance(view, reach);
                if (d >= distance) continue;
                distance = d;
                found = r;
            }
            return found;
        }

        // Does the view hit a box around this robot? "size" and "middle" are in metres, seen from the robot.
        public static float Distance(Transform robot, Vector3 middle, Vector3 size, Ray view, float reach)
        {
            Quaternion back = Quaternion.Inverse(robot.rotation);
            float d;
            return new Bounds(middle, size).IntersectRay(new Ray(back * (view.origin - robot.position), back * view.direction), out d) && d <= reach ? Mathf.Max(0f, d) : float.PositiveInfinity;
        }
    }
}
