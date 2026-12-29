using UnityEditor;
using UnityEngine;

namespace LLASO.Robots.EditorTools
{
    // LLASO > Break Down a Robot (test): so nobody has to wait for it. Only in Play.
    public static class BreakdownTest
    {
        const string Menu = "LLASO/Break Down a Robot (test)";

        [MenuItem(Menu)]
        static void Now()
        {
            Debug.Log("Breakdowns: " + (Breakdowns.Instance != null ? Breakdowns.Instance.BreakDownNow() : "they aren't running. Bob needs his bay: LLASO > Update Warehouse Floor."));
        }

        [MenuItem(Menu, true)]
        static bool CanNow() { return Application.isPlaying; }

        const string Low = "LLASO/Run the Robots' Batteries Down (test)";

        [MenuItem(Low)]
        static void Empty()
        {
            foreach (RobotPower p in RobotPower.All) p.RunDown();
            Debug.Log("Batteries: they are nearly empty now. Every robot goes to charge after what it is doing.");
        }

        [MenuItem(Low, true)]
        static bool CanEmpty() { return Application.isPlaying; }
    }
}
