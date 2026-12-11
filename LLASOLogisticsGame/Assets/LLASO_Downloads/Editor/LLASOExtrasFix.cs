using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Turns off cameras and audio listeners that came in with the imported extras under "LLASO_Extras".
// Imported models sometimes carry their own camera, which takes over the Game view.
// Cameras are disabled rather than deleted, because URP's camera data blocks deleting them.
// Runs once automatically when the GameTest scene is open, and can also be run from the menu.
[InitializeOnLoad]
public static class LLASOExtrasFix
{
    const string RanKey = "LLASOExtrasFix.Ran.v3";

    static LLASOExtrasFix()
    {
        if (SessionState.GetBool(RanKey, false)) return;
        EditorApplication.delayCall += () =>
        {
            if (SessionState.GetBool(RanKey, false)) return;
            if (GameObject.Find("LLASO_Extras") == null) return;
            SessionState.SetBool(RanKey, true);
            Run();
        };
    }

    [MenuItem("Tools/Office/Fix Extras Cameras")]
    public static void Run()
    {
        var parent = GameObject.Find("LLASO_Extras");
        if (parent == null)
        {
            Debug.LogWarning("LLASO fix: no LLASO_Extras object found.");
            return;
        }

        int cameras = 0, listeners = 0, tags = 0;

        foreach (var cam in parent.GetComponentsInChildren<Camera>(true))
        {
            if (cam.enabled) cameras++;
            cam.enabled = false;
        }

        foreach (var al in parent.GetComponentsInChildren<AudioListener>(true))
        {
            if (al.enabled) listeners++;
            al.enabled = false;
        }

        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
        {
            if (t.gameObject.CompareTag("MainCamera"))
            {
                t.gameObject.tag = "Untagged";
                tags++;
            }
        }

        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("LLASO fix: disabled " + cameras + " camera(s), " + listeners + " audio listener(s), cleared " + tags + " MainCamera tag(s) under LLASO_Extras.");
    }
}
