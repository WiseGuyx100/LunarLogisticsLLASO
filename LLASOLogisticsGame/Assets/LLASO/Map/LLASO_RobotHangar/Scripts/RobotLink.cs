using System;
using System.Collections.Generic;
using System.Reflection;
using LLASO.Robots;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // The robots' batteries, their way to a station and their repairs belong to the robot scripts (RobotPower and Breakdowns in
    // LLASO_Robots). This asks for them by name, so the hangar still compiles and runs when an older version of those is in the project:
    // then the batteries always look full, and a robot has to be steered to a station by hand.
    public static class RobotLink
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;

        static readonly Type power = Find("LLASO.Robots.RobotPower"), breakdowns = Find("LLASO.Robots.Breakdowns"), breakable = Find("LLASO.Robots.Breakable"),
            talk = typeof(RobotTalk), save = Find("LLASO.Saving.GameSave");
        static readonly Dictionary<string, MemberInfo> members = new Dictionary<string, MemberInfo>();

        static Type Find(string name) { return typeof(RobotTalk).Assembly.GetType(name); }

        public static bool Batteries { get { return power != null; } }

        public static object Of(string robot) { return power != null ? Call(power, null, "Of", robot) : null; }

        static MemberInfo Member(Type type, string name)
        {
            MemberInfo m;
            string key = type.Name + "." + name;
            if (!members.TryGetValue(key, out m)) members[key] = m = (MemberInfo)type.GetProperty(name, Any) ?? type.GetField(name, Any);
            return m;
        }

        static T Get<T>(Type type, object of, string name, T otherwise)
        {
            if (type == null) return otherwise;
            MemberInfo m = Member(type, name);
            object found = m is PropertyInfo ? ((PropertyInfo)m).GetValue(of) : m is FieldInfo ? ((FieldInfo)m).GetValue(of) : null;
            return found is T ? (T)found : otherwise;
        }

        static void Set(Type type, object of, string name, object value)
        {
            MemberInfo m = type != null ? Member(type, name) : null;
            if (m is FieldInfo) ((FieldInfo)m).SetValue(of, value);
            else if (m is PropertyInfo && ((PropertyInfo)m).CanWrite) ((PropertyInfo)m).SetValue(of, value);
        }

        static object Call(Type type, object of, string name, params object[] with)
        {
            MethodInfo m = type != null ? type.GetMethod(name, Any) : null;
            return m != null && m.GetParameters().Length == with.Length ? m.Invoke(m.IsStatic ? null : of, with) : null;
        }

        // ---------------------------------------------------------------- one robot's battery

        public static float Level(object p) { return p != null ? Mathf.Clamp01(Get(power, p, "Level", 1f)) : 1f; }
        public static bool Low(object p) { return p != null && Get(power, p, "Low", false); }
        public static bool Charging(object p) { return p != null && Get(power, p, "Charging", false); }
        public static bool Visiting(object p) { return p != null && Get(power, p, "Visiting", false); }
        public static bool AtVisit(object p) { return p != null && Get(power, p, "AtVisit", false); }
        public static void Refill(object p) { if (p != null) Call(power, p, "Refill"); }
        public static bool Visit(object p, Pose2 place, Func<bool> stay) { return p != null && true.Equals(Call(power, p, "Visit", place, stay)); }
        public static void EndVisit(object p) { if (p != null && Visiting(p)) Call(power, p, "EndVisit"); }
        public static void Factor(object p, string name, float value) { if (p != null) Set(power, p, name, value); }

        // ---------------------------------------------------------------- repairs

        public static Transform BrokenRobot
        {
            get
            {
                object b = Get<object>(breakdowns, null, "Broken", null);
                return b != null ? Get<Transform>(breakable, b, "robot", null) : null;
            }
        }

        public static float RepairProgress { get { return Mathf.Clamp01(Get(breakdowns, Boss, "RepairProgress", 0f)); } }
        public static void FinishRepair() { Call(breakdowns, Boss, "FinishRepair"); }
        static object Boss { get { return Get<object>(breakdowns, null, "Instance", null); } }

        // ---------------------------------------------------------------- hands and saved games

        public static bool HandsFull { set { Set(talk, null, "HandsFull", value); } }

        public static bool Keep(string name, Func<string> write, Action<string> read)
        {
            if (save == null || save.GetMethod("Also", Any) == null) return false;
            Call(save, null, "Also", name, write, read);
            return true;
        }
    }
}
