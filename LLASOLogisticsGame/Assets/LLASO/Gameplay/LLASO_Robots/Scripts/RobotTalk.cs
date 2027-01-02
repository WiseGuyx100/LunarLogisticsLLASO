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
        static void NewGame() { HandsFull = false; asked = null; since.Clear(); }

        // ---- breaks. One E could be meant for something else, so it takes two. And nobody is forgotten.
        const float Again = 4f, Remember = 240f;                // seconds
        static ITalkingRobot asked;
        static float askedAt;
        static readonly Dictionary<ITalkingRobot, float> since = new Dictionary<ITalkingRobot, float>();

        // The player pressed E at it. True when its break really begins or ends now.
        public static bool Break(ITalkingRobot robot, string name, bool onBreak)
        {
            if (!onBreak && (asked != robot || Time.time - askedAt > Again || Time.time < askedAt))
            {
                asked = robot;
                askedAt = Time.time;
                Tell("Press E again to give " + name + " a break.", Again);
                return false;
            }
            asked = null;
            since.Remove(robot);
            Tell(onBreak ? name + " is back at work." : name + " takes a break now.", 4f);
            AIHelper.Report(onBreak ? "Called the robot " + name + " back to work" : "Gave the robot " + name + " a break");
            return true;
        }

        // Every frame: a robot that has been on a break for a long time says so now and then.
        public static void Remind(ITalkingRobot robot, string name, bool onBreak)
        {
            float from;
            if (!onBreak) { if (since.Count > 0) since.Remove(robot); return; }
            if (!since.TryGetValue(robot, out from) || Time.time < from) { since[robot] = Time.time; return; }
            if (Time.time - from < Remember) return;
            since[robot] = Time.time;
            Tell(name + " is still on a break.", 5f);
        }

        static void Tell(string words, float seconds) { if (Carts.CartStation.Instance != null) Carts.CartStation.Instance.Tell(words, seconds); }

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
