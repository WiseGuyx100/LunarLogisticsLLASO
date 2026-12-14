// RobotControlHub.cs
// Shared control state for every Pixel Packers robot script. Keep this file in the project once.
// It makes sure only one robot is controlled at a time, and that one key press only acts once,
// even when several robots from this set are in the scene.

using UnityEngine;

public interface IRemoteRobot
{
    void Release();
}

public static class RobotControlHub
{
    public static IRemoteRobot Controlled;
    public static int LastToggleFrame = -1;

    // Domain reload can be turned off in the Editor, so reset the shared state when Play starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        Controlled = null;
        LastToggleFrame = -1;
    }
}
