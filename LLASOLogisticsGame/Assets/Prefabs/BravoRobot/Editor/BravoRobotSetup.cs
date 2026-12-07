// Pixel Packers - Inspection Unit BRAVO : one-click setup.
// Menu:  Pixel Packers > Setup Inspection Robot BRAVO
// Creates the materials (URP/Lit or Standard, auto-detected), wires textures + emission,
// adds simple box colliders, and saves Inspection_Robot_Bravo.prefab next to the model.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class BravoRobotSetup
{
    [MenuItem("Pixel Packers/Setup Inspection Robot BRAVO")]
    public static void Run()
    {
        string modelPath = null;
        foreach (string guid in AssetDatabase.FindAssets("BravoRobot"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.EndsWith("BravoRobot.obj")) { modelPath = p; break; }
        }
        if (modelPath == null) { Debug.LogError("BravoRobot.obj not found in the project."); return; }

        string root = Path.GetDirectoryName(Path.GetDirectoryName(modelPath)).Replace("\\", "/");
        string texDir = root + "/Textures";
        string matDir = root + "/Materials";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(root, "Materials");

        // the normal map must be flagged as a normal map
        var ni = AssetImporter.GetAtPath(texDir + "/BRV_Body_Normal.png") as TextureImporter;
        if (ni != null && ni.textureType != TextureImporterType.NormalMap)
        { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }

        bool urp = GraphicsSettings.currentRenderPipeline != null;
        Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
        if (shader == null) { shader = Shader.Find("Standard"); urp = false; }

        Color purple = Hex("8d3adb"), blue = Hex("1b51df"), cyan = Hex("2db9dc");
        Color green = Hex("0ad600"), trim = Hex("14171f");
        Color red = Hex("f21a1a"), amber = Hex("ffa60d");

        var mats = new Dictionary<string, Material>();
        mats["BRV_Body"]         = Make(matDir, "BRV_Body", shader, urp, new Color(0.84f, 0.86f, 0.90f), Tex(texDir, "BRV_Body_Albedo"), Tex(texDir, "BRV_Body_Normal"), false, Color.black, 0.55f, 0.55f, false, null);
        mats["BRV_Trim"]         = Make(matDir, "BRV_Trim", shader, urp, trim, null, null, false, Color.black, 0.4f, 0.45f, false, null);
        mats["BRV_AccentPurple"] = Make(matDir, "BRV_AccentPurple", shader, urp, purple, null, null, false, Color.black, 0.2f, 0.55f, false, null);
        mats["BRV_AccentBlue"]   = Make(matDir, "BRV_AccentBlue", shader, urp, blue, null, null, false, Color.black, 0.2f, 0.55f, false, null);
        mats["BRV_GlowCyan"]     = Make(matDir, "BRV_GlowCyan", shader, urp, cyan, null, null, true, cyan * 2.5f, 0f, 0.3f, false, null);
        mats["BRV_Lens"]         = Make(matDir, "BRV_Lens", shader, urp, new Color(0.02f, 0.03f, 0.06f), null, null, false, Color.black, 0.9f, 0.95f, false, null);
        foreach (string n in new[] { "BRV_Logo", "BRV_InfoPanel", "BRV_Sign", "BRV_ScreenChecklist", "BRV_ScreenApproved" })
        {
            Texture2D t = Tex(texDir, n + "_Albedo");
            mats[n] = Make(matDir, n, shader, urp, Color.white, t, null, true, Color.white * 1.3f, 0f, 0.7f, false, t);
        }
        mats["BRV_LightRed"]   = Make(matDir, "BRV_LightRed", shader, urp, red, null, null, true, red * 2f, 0f, 0.8f, false, null);
        mats["BRV_LightAmber"] = Make(matDir, "BRV_LightAmber", shader, urp, amber, null, null, true, amber * 2f, 0f, 0.8f, false, null);
        mats["BRV_LightGreen"] = Make(matDir, "BRV_LightGreen", shader, urp, green, null, null, true, green * 2f, 0f, 0.8f, false, null);
        mats["BRV_ScanBeam"]   = Make(matDir, "BRV_ScanBeam", shader, urp, new Color(cyan.r, cyan.g, cyan.b, 0.22f), null, null, true, cyan * 1.2f, 0f, 0f, true, null);

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        GameObject inst = Object.Instantiate(model);
        inst.name = "Inspection_Robot_Bravo";
        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
        {
            Material[] arr = r.sharedMaterials;
            for (int i = 0; i < arr.Length; i++)
            {
                string key = arr[i] != null ? arr[i].name.Replace(" (Instance)", "") : "";
                if (mats.ContainsKey(key)) arr[i] = mats[key];
            }
            r.sharedMaterials = arr;
            if (r.name.StartsWith("ScanBeam")) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // simple compound collider: two towers + header beam (the opening stays clear for CTBs)
        AddBox(inst, new Vector3(-1.125f, 1.185f, 0f), new Vector3(0.55f, 2.13f, 1.0f));
        AddBox(inst, new Vector3( 1.125f, 1.185f, 0f), new Vector3(0.55f, 2.13f, 1.0f));
        AddBox(inst, new Vector3(0f, 1.825f, 0f), new Vector3(1.7f, 0.85f, 1.0f));

        string prefabPath = root + "/Inspection_Robot_Bravo.prefab";
        PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
        Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Debug.Log("BRAVO ready: " + prefabPath + " (" + (urp ? "URP/Lit" : "Standard") + " materials)");
    }

    static void AddBox(GameObject go, Vector3 c, Vector3 s)
    {
        var b = go.AddComponent<BoxCollider>(); b.center = c; b.size = s;
    }

    static Color Hex(string h)
    {
        Color c; ColorUtility.TryParseHtmlString("#" + h, out c); return c;
    }

    static Texture2D Tex(string dir, string name)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + name + ".png");
    }

    static Material Make(string dir, string name, Shader sh, bool urp, Color col, Texture2D albedo, Texture2D normal,
                         bool emissive, Color emis, float metal, float smooth, bool transparent, Texture2D emisMap)
    {
        string path = dir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetColor(urp ? "_BaseColor" : "_Color", col);
        if (albedo != null) m.SetTexture(urp ? "_BaseMap" : "_MainTex", albedo);
        m.SetFloat("_Metallic", metal);
        m.SetFloat(urp ? "_Smoothness" : "_Glossiness", smooth);
        if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emis);
            if (emisMap != null) m.SetTexture("_EmissionMap", emisMap);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        if (transparent)
        {
            if (urp)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                m.SetFloat("_Mode", 3f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_ALPHABLEND_ON");
            }
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
        }
        EditorUtility.SetDirty(m);
        return m;
    }
}
