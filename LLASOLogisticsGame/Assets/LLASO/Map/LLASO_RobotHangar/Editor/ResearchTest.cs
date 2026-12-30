#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.RobotHangar.EditorTools
{
    // To try the research tree without loading the container first. Only in Play.
    public static class ResearchTest
    {
        const string Give = "LLASO/Give 50 Research Points (test)", Reset = "LLASO/Reset Research (test)";

        [MenuItem(Give)]
        static void GiveNow()
        {
            HangarStations.Instance.GivePoints(50);
            Debug.Log("Research: 50 points more. There are " + HangarStations.Instance.Points + " now.");
        }

        [MenuItem(Reset)]
        static void ResetNow()
        {
            HangarStations.Instance.ForgetResearch();
            Debug.Log("Research: every upgrade is gone, and so are the test points. " + HangarStations.Instance.Points + " points from loaded items.");
        }

        [MenuItem(Give, true)]
        static bool CanGive() { return Playing; }

        [MenuItem(Reset, true)]
        static bool CanReset() { return Playing; }

        static bool Playing { get { return Application.isPlaying && HangarStations.Instance != null; } }
    }
}
#endif
