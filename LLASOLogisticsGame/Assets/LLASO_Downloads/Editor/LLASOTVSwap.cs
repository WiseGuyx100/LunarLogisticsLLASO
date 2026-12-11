using System.Text;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Swaps the visual model of the wall "Television_Screen" for the imported TVset prefab.
// Only the look changes: the original object stays in place (so nothing that references it breaks),
// its renderers are turned off, and the new TV is placed at the same spot and sized to match.
// Editor-only tool. No game code is changed.
// Results are written to LLASO_TVSwap_status.txt in the project folder (next to Assets).
[InitializeOnLoad]
public static class LLASOTVSwap
{
    const string PrefabPath = "Assets/TV/prefabs/TVset.prefab";
    const string TargetName = "Television_Screen";
    const string NewName = "TVset_Swapped";
    const string RanKey = "LLASOTVSwap.Ran.v2";

    static LLASOTVSwap()
    {
        if (SessionState.GetBool(RanKey, false)) return;
        // Poll each editor frame until the GameTest scene has loaded, then run once.
        EditorApplication.update += TryAutoRun;
    }

    static void TryAutoRun()
    {
        if (SessionState.GetBool(RanKey, false))
        {
            EditorApplication.update -= TryAutoRun;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!HasTarget()) return;
        SessionState.SetBool(RanKey, true);
        EditorApplication.update -= TryAutoRun;
        Run();
    }

    [MenuItem("Tools/Office/Swap TV Model")]
    public static void Run()
    {
        var log = new StringBuilder();
        log.AppendLine("LLASO TV swap run at " + System.DateTime.Now);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            log.AppendLine("ERROR: could not load " + PrefabPath);
            Write(log);
            Debug.LogWarning("LLASO TV: could not load " + PrefabPath);
            return;
        }

        int found = 0, swapped = 0;
        foreach (var old in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (old == null || old.name != TargetName) continue;
            found++;
            Transform parent = old.parent;
            if (parent != null && parent.Find(NewName) != null)
            {
                log.AppendLine("skip: already swapped under " + parent.name);
                continue;
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.gameObject.scene);
            inst.name = NewName;
            inst.transform.SetParent(parent, true);
            inst.transform.position = old.position;
            inst.transform.rotation = old.rotation;
            inst.transform.localScale = Vector3.one;

            float oldMax = MaxSize(old.gameObject);
            float newMax = MaxSize(inst);
            log.AppendLine("sizes: old " + oldMax + " new " + newMax);
            if (oldMax > 0f && newMax > 0f)
                inst.transform.localScale = Vector3.one * (oldMax / newMax);

            foreach (var r in old.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(inst.transform))
                    r.enabled = false;

            swapped++;
        }

        log.AppendLine("found " + found + " '" + TargetName + "', swapped " + swapped);

        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine("scene saved: " + scene.path);
        Write(log);
        Debug.Log("LLASO TV: swapped " + swapped + " '" + TargetName + "' object(s) for the TVset model.");
    }

    static bool HasTarget()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.name == TargetName) return true;
        return false;
    }

    static void Write(StringBuilder log)
    {
        try
        {
            string path = Path.Combine(Application.dataPath, "..", "LLASO_TVSwap_status.txt");
            File.WriteAllText(path, log.ToString());
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("LLASO TV: could not write status file: " + e.Message);
        }
    }

    static float MaxSize(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0f;
        var b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        Vector3 s = b.size;
        return Mathf.Max(s.x, s.y, s.z);
    }
}
