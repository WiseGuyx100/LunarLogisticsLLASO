// Pixel Packers - Transport Bot one-click setup.
// Menu: Pixel Packers > Build Transport Bot Prefab
// Works in Built-in and URP projects. Safe to run more than once.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class PP_TransportBotSetup
{
    struct WheelDef { public string name; public Vector3 center; public WheelDef(string n, Vector3 c) { name = n; center = c; } }

    static readonly WheelDef[] Wheels = new[] {
            new WheelDef("Wheel_FL", new Vector3(-0.4f, 0.095f, 0.4f)),
            new WheelDef("Wheel_FR", new Vector3(0.4f, 0.095f, 0.4f)),
            new WheelDef("Wheel_RL", new Vector3(-0.4f, 0.095f, -0.4f)),
            new WheelDef("Wheel_RR", new Vector3(0.4f, 0.095f, -0.4f))
    };

    // part name -> material names in submesh order (fallback if Unity renames imported materials)
    static readonly Dictionary<string, string[]> PartMats = new Dictionary<string, string[]> {
            { "Body_Skirt", new[] { "PP_Dark" } },
            { "Body_Shell", new[] { "PP_Shell" } },
            { "Body_UnderGlow", new[] { "PP_Glow" } },
            { "Wheel_FL_Tire", new[] { "PP_Dark" } },
            { "Wheel_FL_Hub", new[] { "PP_Accent" } },
            { "Wheel_FL_Cap", new[] { "PP_Glow" } },
            { "Wheel_FR_Tire", new[] { "PP_Dark" } },
            { "Wheel_FR_Hub", new[] { "PP_Accent" } },
            { "Wheel_FR_Cap", new[] { "PP_Glow" } },
            { "Wheel_RL_Tire", new[] { "PP_Dark" } },
            { "Wheel_RL_Hub", new[] { "PP_Accent" } },
            { "Wheel_RL_Cap", new[] { "PP_Glow" } },
            { "Wheel_RR_Tire", new[] { "PP_Dark" } },
            { "Wheel_RR_Hub", new[] { "PP_Accent" } },
            { "Wheel_RR_Cap", new[] { "PP_Glow" } },
            { "Lift_Edge", new[] { "PP_Accent" } },
            { "Lift_Plate", new[] { "PP_Shell" } },
            { "Lift_Pad", new[] { "PP_Dark" } },
            { "Camera_Pod", new[] { "PP_Dark" } },
            { "Camera_Ring", new[] { "PP_Glow" } },
            { "Camera_Lens", new[] { "PP_Lens" } },
            { "Light_Head", new[] { "PP_Glow" } },
            { "Light_Tail", new[] { "PP_Glow" } },
            { "Logo_Frame", new[] { "PP_Dark" } },
            { "Logo_Face", new[] { "PP_Logo" } },
            { "Screen_Frame", new[] { "PP_Dark" } },
            { "Screen_Face", new[] { "PP_Screen" } }
    };

    const float LiftY = 0.48f;
    const float CamY = 0.37f;
    const float CamZ = 0.6f + 0.04f;

    [MenuItem("Pixel Packers/Build Transport Bot Prefab")]
    public static void Build()
    {
        string[] guids = AssetDatabase.FindAssets("PP_TransportBot t:Model");
        if (guids.Length == 0) { Debug.LogError("PP_TransportBot.obj not found in the project."); return; }
        string modelPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        string root = Path.GetDirectoryName(Path.GetDirectoryName(modelPath)).Replace("\\", "/");
        string texDir = root + "/Textures";
        string matDir = root + "/Materials";
        string prefabDir = root + "/Prefabs";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(root, "Materials");
        if (!AssetDatabase.IsValidFolder(prefabDir)) AssetDatabase.CreateFolder(root, "Prefabs");

        bool urp = GraphicsSettings.currentRenderPipeline != null && Shader.Find("Universal Render Pipeline/Lit") != null;
        Shader shader = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");

        var mats = new Dictionary<string, Material>();
        //            name         texture               metallic smooth  emission  emissionStrength
        MakeMat(mats, shader, matDir, texDir, "PP_Shell",  "PP_Shell_Albedo.png",  0.15f, 0.70f, null,                0f);
        MakeMat(mats, shader, matDir, texDir, "PP_Dark",   "PP_Dark_Albedo.png",   0.30f, 0.35f, null,                0f);
        MakeMat(mats, shader, matDir, texDir, "PP_Accent", "PP_Accent_Albedo.png", 0.20f, 0.80f, null,                0f);
        MakeMat(mats, shader, matDir, texDir, "PP_Glow",   "PP_Glow.png",          0.00f, 0.50f, "PP_Glow.png",       2.0f);
        MakeMat(mats, shader, matDir, texDir, "PP_Logo",   "PP_Logo.png",          0.00f, 0.60f, "PP_Logo.png",       0.5f);
        MakeMat(mats, shader, matDir, texDir, "PP_Screen", "PP_Screen.png",        0.00f, 0.70f, "PP_Screen.png",     1.0f);
        MakeMat(mats, shader, matDir, texDir, "PP_Lens",   "PP_Lens.png",          0.60f, 0.95f, null,                0f);

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        GameObject inst = Object.Instantiate(model);
        inst.name = "PP_TransportBot";
        inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity;

        // 1) assign materials
        foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
        {
            var cur = r.sharedMaterials;
            var arr = new Material[cur.Length];
            PartMats.TryGetValue(r.gameObject.name, out string[] byIndex);
            for (int i = 0; i < arr.Length; i++)
            {
                string n = cur[i] != null ? cur[i].name : "";
                if (!mats.TryGetValue(n, out arr[i]) && byIndex != null && i < byIndex.Length) mats.TryGetValue(byIndex[i], out arr[i]);
                if (arr[i] == null) arr[i] = mats["PP_Shell"];
            }
            r.sharedMaterials = arr;
            r.shadowCastingMode = ShadowCastingMode.On;
        }

        // 2) group parts under pivots (wheels spin around their axle, lift moves as one)
        foreach (var w in Wheels) Group(inst.transform, w.name, w.center, w.name + "_");
        Group(inst.transform, "LiftPlatform", new Vector3(0, LiftY, 0), "Lift_");
        Group(inst.transform, "FrontCamera", new Vector3(0, CamY, CamZ), "Camera_");

        // 3) collider
        var bc = inst.AddComponent<BoxCollider>();
        bc.center = new Vector3(0, 0.27f, 0);
        bc.size = new Vector3(0.90f, 0.54f, 1.20f);

        string prefabPath = prefabDir + "/PP_TransportBot.prefab";
        PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Debug.Log("Pixel Packers: built " + prefabPath + (urp ? " (URP materials)" : " (Built-in materials)"));
    }

    static void Group(Transform root, string groupName, Vector3 pivot, string prefix)
    {
        var g = new GameObject(groupName).transform;
        g.SetParent(root, false);
        g.localPosition = pivot;
        var kids = new List<Transform>();
        foreach (Transform t in root) if (t != g && t.name.StartsWith(prefix)) kids.Add(t);
        foreach (var k in kids) k.SetParent(g, true);
    }

    static void MakeMat(Dictionary<string, Material> dict, Shader shader, string matDir, string texDir,
                        string name, string tex, float metallic, float smooth, string emissionTex, float emissionStrength)
    {
        string path = matDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/" + tex);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (emissionTex != null)
        {
            var e = AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "/" + emissionTex);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", e);
            m.SetColor("_EmissionColor", Color.white * emissionStrength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        EditorUtility.SetDirty(m);
        dict[name] = m;
    }
}
#endif
