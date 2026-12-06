// Pixel Packers - Transport Bot one-click setup.
// Unity menu: Pixel Packers > Build Transport Bot Prefab
// Creates the material (URP or Built-in, auto-detected), fixes wheel pivots,
// adds a CargoAnchor + BoxCollider and saves TransportBotNoFace.prefab next to the model.
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class TransportBotNoFaceSetup
{
    const float PadTop = 0.385f;   // height of the cargo plate surface (metres)

    [MenuItem("Pixel Packers/Build Transport Bot Prefab")]
    public static void Build()
    {
        string modelPath = AssetDatabase.FindAssets("TransportBotNoFace t:Model")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p) == "TransportBotNoFace")
            .OrderByDescending(p => p.EndsWith(".obj")).FirstOrDefault();
        if (modelPath == null) { Debug.LogError("TransportBotNoFace model not found. Is the folder inside Assets?"); return; }
        string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');

        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/TransportBotNoFace_Albedo.png");
        var emission = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/TransportBotNoFace_Emission.png");
        if (albedo == null || emission == null) { Debug.LogError("Textures not found next to the model."); return; }

        // ---- material
        Shader sh = GraphicsSettings.currentRenderPipeline != null ? Shader.Find("Universal Render Pipeline/Lit") : null;
        if (sh == null) sh = Shader.Find("Standard");
        string matPath = folder + "/TransportBotNoFace_Mat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
        mat.shader = sh;
        mat.SetTexture("_BaseMap", albedo);  mat.SetTexture("_MainTex", albedo);      // URP / Built-in
        mat.SetColor("_BaseColor", Color.white); mat.SetColor("_Color", Color.white);
        mat.SetTexture("_EmissionMap", emission);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.white * 1.4f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        mat.SetFloat("_Metallic", 0.05f);
        mat.SetFloat("_Smoothness", 0.55f); mat.SetFloat("_Glossiness", 0.55f);
        EditorUtility.SetDirty(mat);

        // ---- prefab
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var root = Object.Instantiate(model);
        root.name = "TransportBotNoFace";
        foreach (var r in root.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();

        // wheel pivots: each wheel gets a pivot at its own centre, so wheel.Rotate(...) spins it in place
        int wheels = 0;
        foreach (var t in root.GetComponentsInChildren<Transform>().Where(x => x.name.StartsWith("Wheel_")).ToArray())
        {
            var r = t.GetComponent<Renderer>(); if (r == null) continue;
            var pivot = new GameObject(t.name + "_Pivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.position = r.bounds.center;
            t.SetParent(pivot, true);
            wheels++;
        }
        if (wheels == 0) Debug.LogWarning("Wheels were not imported as separate objects - the model still works, you just cannot spin them individually.");

        var anchor = new GameObject("CargoAnchor").transform;   // put boxes here (centre of the flatbed surface)
        anchor.SetParent(root.transform, false);
        anchor.localPosition = new Vector3(0f, PadTop, 0f);

        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, PadTop / 2f, 0f);
        col.size = new Vector3(1.04f, PadTop, 1.04f);

        string prefabPath = folder + "/TransportBotNoFace.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        Debug.Log("Transport Bot prefab created: " + prefabPath);
    }
}
#endif
