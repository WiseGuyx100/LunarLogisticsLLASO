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

        // One of them, so every repair game can be tried.
        const string One = "LLASO/Break One Down (test)/";
        static void Break(string name) { Debug.Log("Breakdowns: " + (Breakdowns.Instance != null ? Breakdowns.Instance.BreakDownNow(name) : "they aren't running. Bob needs his bay: LLASO > Update Warehouse Floor.")); }

        [MenuItem(One + "Delta")] static void Delta() { Break(CartRobot.Name); }
        [MenuItem(One + "Hotel")] static void Hotel() { Break(PackRobot.Name); }
        [MenuItem(One + "Echo")] static void Echo() { Break(RackRobot.Name); }
        [MenuItem(One + "Charlie")] static void Charlie() { Break(SupportRobot.Name); }
        [MenuItem(One + "Foxtrot")] static void Foxtrot() { Break(RescueRobot.Name); }

        [MenuItem(One + "Delta", true)] static bool CanDelta() { return Application.isPlaying; }
        [MenuItem(One + "Hotel", true)] static bool CanHotel() { return Application.isPlaying; }
        [MenuItem(One + "Echo", true)] static bool CanEcho() { return Application.isPlaying; }
        [MenuItem(One + "Charlie", true)] static bool CanCharlie() { return Application.isPlaying; }
        [MenuItem(One + "Foxtrot", true)] static bool CanFoxtrot() { return Application.isPlaying; }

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
