using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Version 2. Places newly imported extra models in one row on the grass field.
// Each model becomes a normal scene object under "LLASO_Extras", so it can be moved freely.
// Running the menu again only places models that are not already in LLASO_Extras.
public static class LLASOExtrasPlacerV2
{
    static readonly string[] ModelExt = { ".fbx", ".glb", ".obj" };
    static readonly DateTime Cutoff = new DateTime(2026, 12, 3, 22, 40, 0);
    const float Spacing = 8f;

    [MenuItem("Tools/Office/Place Extras On Grass Row V2")]
    public static void Place()
    {
        GameObject parent = GameObject.Find("LLASO_Extras");
        if (parent == null) parent = new GameObject("LLASO_Extras");

        var existingNames = new HashSet<string>();
        for (int i = 0; i < parent.transform.childCount; i++)
            existingNames.Add(parent.transform.GetChild(i).name);

        var sources = new List<string>();
        var noModel = new List<string>();
        foreach (var entry in Directory.GetFileSystemEntries(Application.dataPath))
        {
            string name = Path.GetFileName(entry);
            if (name.EndsWith(".meta")) continue;
            if (!ImportedRecently(entry)) continue;
            if (Directory.Exists(entry))
            {
                string model = FindModel(entry);
                if (model != null) sources.Add(model);
                else noModel.Add(name);
            }
            else if (IsModel(name))
            {
                sources.Add("Assets/" + name);
            }
        }

        Vector3 pivot = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        float z = pivot.z - 25f;
        int index = parent.transform.childCount;

        var failed = new List<string>();
        int placed = 0;
        foreach (var path in sources)
        {
            string goName = Path.GetFileNameWithoutExtension(path);
            if (existingNames.Contains(goName)) continue;

            var src = AssetDatabase.LoadMainAssetAtPath(path) as GameObject;
            if (src == null) { failed.Add(path); continue; }

            var go = PrefabUtility.InstantiatePrefab(src) as GameObject;
            if (go == null) go = UnityEngine.Object.Instantiate(src);
            go.name = goName;
            go.transform.SetParent(parent.transform, true);
            go.transform.position = new Vector3(pivot.x + index * Spacing, 0f, z);

            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.position += new Vector3(0f, -b.min.y, 0f);
            }

            existingNames.Add(goName);
            index++;
            placed++;
        }

        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("LLASO extras V2: placed " + placed + " new model(s) from " + sources.Count + " found. Failed to load: " + failed.Count
            + (failed.Count > 0 ? " (" + string.Join(", ", failed) + ")" : "")
            + ". Folders with no model file: " + noModel.Count
            + (noModel.Count > 0 ? " (" + string.Join(", ", noModel) + ")" : ""));
    }

    // Unity writes a .meta file the moment it imports an asset, so its date shows when the item was pasted in.
    static bool ImportedRecently(string entry)
    {
        string meta = entry + ".meta";
        DateTime t = File.Exists(meta) ? File.GetLastWriteTime(meta) : File.GetLastWriteTime(entry);
        return t >= Cutoff;
    }

    static bool IsModel(string name)
    {
        return ModelExt.Contains(Path.GetExtension(name).ToLowerInvariant());
    }

    static string FindModel(string folderFull)
    {
        string best = Directory.GetFiles(folderFull, "*.*", SearchOption.AllDirectories)
            .Where(IsModel)
            .OrderBy(f => Array.IndexOf(ModelExt, Path.GetExtension(f).ToLowerInvariant()))
            .FirstOrDefault();
        if (best == null) return null;
        return "Assets" + best.Substring(Application.dataPath.Length).Replace('\\', '/');
    }
}
