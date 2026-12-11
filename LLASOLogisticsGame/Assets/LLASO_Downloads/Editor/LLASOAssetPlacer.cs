using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Places every model under Assets/LLASO_Downloads in rows, outside the facility.
// Run from: Tools > LLASO > Place Downloaded Assets
// Re-running removes the previous LLASO_DownloadedAssets container and rebuilds it.
public static class LLASOAssetPlacer
{
    const string SourceRoot = "Assets/LLASO_Downloads";
    const string OriginName = "AssetPlacementOrigin";
    const string ContainerName = "LLASO_DownloadedAssets";
    const float RowSpacing = 8f;   // metres between category rows
    const float ItemGap = 0.6f;    // metres between items in a row

    [MenuItem("Tools/LLASO/Place Downloaded Assets")]
    public static void Place()
    {
        if (!AssetDatabase.IsValidFolder(SourceRoot))
        {
            Debug.LogError("Folder " + SourceRoot + " not found. Create it in Unity and drag your extracted asset folders into it.");
            return;
        }

        var scene = EditorSceneManager.GetActiveScene();

        // Origin object marks the grass spot where rows start. Create one at the Scene view pivot if missing.
        var origin = GameObject.Find(OriginName);
        if (origin == null)
        {
            origin = new GameObject(OriginName);
            var sv = SceneView.lastActiveSceneView;
            if (sv != null) origin.transform.position = new Vector3(sv.pivot.x, 0f, sv.pivot.z);
            Debug.LogWarning("Created " + OriginName + " at the Scene view pivot. Move it into the grass area, then run again.");
        }

        // Rebuild from scratch each run.
        var old = GameObject.Find(ContainerName);
        if (old != null) Object.DestroyImmediate(old);
        var container = new GameObject(ContainerName).transform;
        container.position = Vector3.zero;

        var guids = AssetDatabase.FindAssets("", new[] { SourceRoot });
        var paths = guids.Select(AssetDatabase.GUIDToAssetPath)
            .Where(IsModel)
            .OrderBy(p => p)
            .ToList();

        var groups = paths.GroupBy(GroupOf).OrderBy(g => g.Key).ToList();

        int placed = 0;
        var skipped = new System.Collections.Generic.List<string>();

        int row = 0;
        foreach (var grp in groups)
        {
            float z = origin.transform.position.z + row * RowSpacing;
            float xCursor = origin.transform.position.x;

            foreach (var path in grp)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (source == null)
                {
                    skipped.Add(path + "  (could not load; GLB needs glTFast, .blend must be exported)");
                    continue;
                }

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(source);
                inst.name = Path.GetFileNameWithoutExtension(path);
                inst.transform.SetParent(container, false);
                DisableCameras(inst);

                Bounds b = CombinedBounds(inst);
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (maxDim <= 0.0001f)
                {
                    Object.DestroyImmediate(inst);
                    skipped.Add(path + "  (no mesh bounds)");
                    continue;
                }

                // Scale to a reasonable size for its type.
                float scale = TargetSize(inst.name, path) / maxDim;
                inst.transform.localScale = Vector3.one * scale;

                // Stand it on the ground and line it up along x.
                b = CombinedBounds(inst);
                Vector3 desiredMin = new Vector3(xCursor, origin.transform.position.y, z);
                inst.transform.position += desiredMin - b.min;

                xCursor += b.size.x + ItemGap;
                placed++;
            }
            row++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string msg = "LLASO: placed " + placed + " models in " + groups.Count + " rows.";
        Debug.Log(msg);
        foreach (var s in skipped) Debug.LogWarning("Skipped: " + s);
    }

    static bool IsModel(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext == ".fbx" || ext == ".obj" || ext == ".glb" || ext == ".gltf";
    }

    // Group key = first folder under SourceRoot (one row per downloaded pack).
    static string GroupOf(string path)
    {
        string rel = path.Substring(SourceRoot.Length).TrimStart('/');
        int slash = rel.IndexOf('/');
        return slash < 0 ? "_loose" : rel.Substring(0, slash);
    }

    static float TargetSize(string name, string path)
    {
        string s = (name + " " + path).ToLowerInvariant();
        string[] small = { "mug", "cup", "phone", "button", "flag", "clipboard", "extinguisher", "keyboard", "mouse",
                           "headset", "glasses", "sticky", "pen", "telescope", "camera", "battery", "kit", "briefcase",
                           "bag", "pliers", "caliper", "wipes", "clothes", "lamp", "charger", "sign" };
        string[] large = { "crane", "gantry", "garage", "door", "conveyor", "conveyer", "stair", "racking", "shelv",
                           "catwalk", "duct", "warehouse", "chute", "pole", "bench", "bunker", "container" };
        if (small.Any(k => s.Contains(k))) return 0.5f;
        if (large.Any(k => s.Contains(k))) return 3.0f;
        return 1.5f;
    }

    static void DisableCameras(GameObject root)
    {
        foreach (var cam in root.GetComponentsInChildren<Camera>(true))
            cam.enabled = false;
    }

    static Bounds CombinedBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
