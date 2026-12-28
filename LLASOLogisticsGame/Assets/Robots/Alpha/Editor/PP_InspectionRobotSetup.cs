// Pixel Packers - Inspection Robot one-click setup.
// Menu: Pixel Packers > Setup Inspection Robot (Materials + Prefab)
// Works with the Built-in pipeline and URP. (HDRP: assign materials by hand, see README.)
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.IO;

public static class PP_InspectionRobotSetup
{
    [MenuItem("Pixel Packers/Setup Inspection Robot (Materials + Prefab)")]
    public static void Setup()
    {
        string[] guids = AssetDatabase.FindAssets("PP_InspectionRobot t:Model");
        if (guids.Length == 0) { Debug.LogError("PP_InspectionRobot.obj not found in the project."); return; }
        string modelPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        string root = Path.GetDirectoryName(modelPath).Replace('\\', '/');
        string texDir = root + "/Textures";
        string matDir = root + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(root, "Materials");

        bool urp = GraphicsSettings.currentRenderPipeline != null;
        Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
        if (shader == null) { Debug.LogError("Could not find a Lit shader."); return; }

        // Metallic/Smoothness map must be linear (not sRGB)
        var ms = AssetImporter.GetAtPath(texDir + "/PP_Atlas_MetallicSmoothness.png") as TextureImporter;
        if (ms != null && ms.sRGBTexture) { ms.sRGBTexture = false; ms.SaveAndReimport(); }

        Material atlas = MakeMat(matDir, "PP_Atlas", shader, urp, texDir + "/PP_Atlas_Albedo.png",
                                 texDir + "/PP_Atlas_Emission.png", texDir + "/PP_Atlas_MetallicSmoothness.png", 1.5f);
        Material screen = MakeMat(matDir, "PP_Screen", shader, urp, texDir + "/PP_Screen.png", texDir + "/PP_Screen.png", null, 1.2f);
        Material logo = MakeMat(matDir, "PP_LogoPlate", shader, urp, texDir + "/PP_LogoPlate.png", texDir + "/PP_LogoPlate.png", null, 0.6f);
        Material panel = MakeMat(matDir, "PP_ControlPanel", shader, urp, texDir + "/PP_ControlPanel.png", texDir + "/PP_ControlPanel.png", null, 0.9f);

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        inst.name = "PP_InspectionRobot";
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var slots = r.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                string key = (slots[i] != null ? slots[i].name : "") + "|" + r.name;
                if (key.Contains("PP_Screen")) slots[i] = screen;
                else if (key.Contains("PP_LogoPlate")) slots[i] = logo;
                else if (key.Contains("PP_ControlPanel")) slots[i] = panel;
                else slots[i] = atlas;
            }
            r.sharedMaterials = slots;
        }
        string prefabPath = root + "/PP_InspectionRobot.prefab";
        PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();
        Debug.Log("Pixel Packers: created prefab at " + prefabPath + " (" + (urp ? "URP" : "Built-in") + " materials).");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
    }

    static Material MakeMat(string dir, string name, Shader sh, bool urp, string albedo, string emission, string metal, float emI)
    {
        string path = dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } else m.shader = sh;
        var a = AssetDatabase.LoadAssetAtPath<Texture2D>(albedo);
        var e = AssetDatabase.LoadAssetAtPath<Texture2D>(emission);
        var mm = metal != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(metal) : null;
        m.SetColor(urp ? "_BaseColor" : "_Color", Color.white);
        m.SetTexture(urp ? "_BaseMap" : "_MainTex", a);
        if (mm != null)
        {
            m.SetTexture("_MetallicGlossMap", mm);
            m.EnableKeyword(urp ? "_METALLICSPECGLOSSMAP" : "_METALLICGLOSSMAP");
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f);
        }
        else
        {
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.1f);
            float sm = name == "PP_Screen" ? 0.85f : 0.5f;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", sm);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sm);
        }
        m.EnableKeyword("_EMISSION");
        m.SetTexture("_EmissionMap", e);
        m.SetColor("_EmissionColor", Color.white * emI);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }
}
