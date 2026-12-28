// Pixel Packers - Inspector Bot material setup.
// Unity menu:  Pixel Packers > Setup Inspector Bot Materials
// Creates PBR materials from the texture maps and remaps them onto the imported OBJ.
// Works with Built-in (Standard) and URP (Lit).
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.IO;

public static class PPInspectorBotSetup
{
    const string Root = "Assets/PixelPackers/InspectorBot";
    static readonly string[] Names = { "Body", "Metal", "Rubber", "Trim", "Glass", "Glow", "Decal" };

    [MenuItem("Pixel Packers/Setup Inspector Bot Materials")]
    public static void Setup()
    {
        bool urp = GraphicsSettings.currentRenderPipeline != null;
        Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
        Directory.CreateDirectory(Root + "/Materials");

        var importer = AssetImporter.GetAtPath(Root + "/Models/PP_InspectorBot.obj") as ModelImporter;
        if (importer == null) { Debug.LogError("Put the folder at " + Root); return; }

        foreach (var n in Names)
        {
            string tex = Root + "/Textures/PP_" + n;
            SetNormal(tex + "_Normal.png");
            var mat = new Material(shader) { name = "PP_" + n };
            var baseMap = Load(tex + "_BaseMap.png");
            var normal = Load(tex + "_Normal.png");
            var ms = Load(tex + "_MetallicSmoothness.png");
            var emis = Load(tex + "_Emission.png");
            mat.SetTexture(urp ? "_BaseMap" : "_MainTex", baseMap);
            mat.SetColor(urp ? "_BaseColor" : "_Color", Color.white);
            mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f); mat.SetFloat("_GlossMapScale", 1f);
            if (n == "Glow" || n == "Trim" || n == "Decal" || n == "Glass")
            {
                mat.SetTexture("_EmissionMap", emis);
                mat.SetColor("_EmissionColor", Color.white * (n == "Glow" ? 2.5f : 1f));
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            string path = Root + "/Materials/PP_" + n + ".mat";
            AssetDatabase.CreateAsset(mat, path);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "PP_" + n), mat);
        }
        importer.SaveAndReimport();
        AssetDatabase.SaveAssets();
        Debug.Log("Inspector Bot materials ready (" + (urp ? "URP Lit" : "Standard") + ").");
    }

    static Texture2D Load(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

    static void SetNormal(string p)
    {
        var ti = AssetImporter.GetAtPath(p) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.NormalMap)
        { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
    }
}
