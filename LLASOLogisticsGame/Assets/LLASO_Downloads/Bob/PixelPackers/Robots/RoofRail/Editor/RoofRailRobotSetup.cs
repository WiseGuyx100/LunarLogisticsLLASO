#if UNITY_EDITOR
// Pixel Packers - Roof Rail Packing/Install Robot : one-click setup.
// Import the package, wait for Unity to finish importing, and the prefab is built automatically:
//   Assets/PixelPackers/Robots/RoofRail/Prefabs/PP_RoofRailRobot.prefab
// If it does not appear, run:  Pixel Packers > Robots > Build Roof Rail Robot Prefab
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PixelPackers.Robots
{
    [InitializeOnLoad]
    public class RoofRailRobotSetup : AssetPostprocessor
    {
        const string Root = "Assets/PixelPackers/Robots/RoofRail";
        const string ModelPath = Root + "/Models/RoofRailRobot.obj";
        const string PrefabDir = Root + "/Prefabs";
        const string PrefabPath = PrefabDir + "/PP_RoofRailRobot.prefab";
        const string MatDir = Root + "/Materials";
        const string TexDir = Root + "/Textures";

        // Joint hierarchy (model space, meters, as authored). Rotation axes = world axes at rest pose.
        static readonly string[] JointNames = {
        "Root",
        "Rail",
        "Carriage",
        "Turret",
        "Mast",
        "Shoulder",
        "Elbow",
        "Wrist",
        "HandRoll",
        "FingerL",
        "FingerR",
        };
        static readonly string[] JointParents = {
        "",
        "Root",
        "Root",
        "Carriage",
        "Turret",
        "Mast",
        "Shoulder",
        "Elbow",
        "Wrist",
        "HandRoll",
        "HandRoll",
        };
        static readonly Vector3[] JointPos = {
        new Vector3(0.0000f, -10.5000f, 0.0000f),
        new Vector3(0.0000f, -10.5000f, 0.0000f),
        new Vector3(0.0000f, -2.1000f, 0.0000f),
        new Vector3(0.0000f, -2.5000f, 0.0000f),
        new Vector3(0.0000f, -3.8000f, 0.0000f),
        new Vector3(0.0000f, -7.2000f, 0.3000f),
        new Vector3(0.0000f, -6.2323f, 4.1812f),
        new Vector3(0.0000f, -7.3268f, 7.1882f),
        new Vector3(0.0000f, -7.6768f, 7.1882f),
        new Vector3(0.5800f, -8.6368f, 7.1882f),
        new Vector3(-0.5800f, -8.6368f, 7.1882f),
        };

        struct MatDef
        {
            public string name, tex; public Color tint; public float emis;
            public MatDef(string n, string t, Color c, float e) { name = n; tex = t; tint = c; emis = e; }
        }
        static readonly MatDef[] Mats = {
        new MatDef("PP_Armor", "PP_Armor", new Color(1.000f, 1.000f, 1.000f, 1f), 0.00f),
        new MatDef("PP_Plate", "PP_Plate", new Color(0.930f, 0.940f, 0.970f, 1f), 0.00f),
        new MatDef("PP_Purple", "PP_Plate", new Color(0.553f, 0.227f, 0.859f, 1f), 0.00f),
        new MatDef("PP_Blue", "PP_Plate", new Color(0.106f, 0.318f, 0.875f, 1f), 0.00f),
        new MatDef("PP_Metal", "PP_Metal", new Color(1.000f, 1.000f, 1.000f, 1f), 0.00f),
        new MatDef("PP_Rail", "PP_Metal", new Color(0.520f, 0.550f, 0.620f, 1f), 0.00f),
        new MatDef("PP_Rubber", "PP_Rubber", new Color(1.000f, 1.000f, 1.000f, 1f), 0.00f),
        new MatDef("PP_Glow", "PP_Glow", new Color(1.000f, 1.000f, 1.000f, 1f), 2.20f),
        new MatDef("PP_Lens", "PP_Lens", new Color(1.000f, 1.000f, 1.000f, 1f), 2.00f),
        new MatDef("PP_Decal", "PP_Decal", new Color(1.000f, 1.000f, 1.000f, 1f), 1.60f),
        };

        static RoofRailRobotSetup()
        {
            EditorApplication.delayCall += BuildIfMissing;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var p in imported)
            {
                if (p.StartsWith(Root) && !p.EndsWith(".cs") && !p.EndsWith(".prefab") && !p.EndsWith(".mat"))
                {
                    EditorApplication.delayCall += BuildIfMissing;
                    return;
                }
            }
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexDir)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            if (n.EndsWith("_Normal")) ti.textureType = TextureImporterType.NormalMap;
            if (n.EndsWith("_MetalSmooth")) ti.sRGBTexture = false;
            if (n.StartsWith("PP_Glow") || n.StartsWith("PP_Decal") || n.StartsWith("PP_Lens"))
            {
                ti.wrapMode = TextureWrapMode.Clamp;
                if (n.StartsWith("PP_Glow")) ti.filterMode = FilterMode.Point;
            }
            ti.maxTextureSize = 2048;
        }

        void OnPreprocessModel()
        {
            if (assetPath != ModelPath) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.importNormals = ModelImporterNormals.Import;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importBlendShapes = false;
        }

        static void BuildIfMissing()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null) return;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/PP_Decal_BaseColor.png") == null) return;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/PP_Armor_Normal.png") == null) return;
            Build();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Texture2D Tex(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + name + ".png");
        }

        static Shader PickShader(out bool urp, out bool hdrp)
        {
            urp = false; hdrp = false;
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            string rn = rp != null ? rp.GetType().Name : "";
            Shader s = null;
            if (rn.Contains("HD")) { s = Shader.Find("HDRP/Lit"); hdrp = s != null; }
            else if (rn.Contains("Universal")) { s = Shader.Find("Universal Render Pipeline/Lit"); urp = s != null; }
            if (s == null) { s = Shader.Find("Standard"); urp = false; hdrp = false; }
            return s;
        }

        static Material GetOrCreateMat(MatDef d)
        {
            bool urp, hdrp;
            Shader sh = PickShader(out urp, out hdrp);
            string path = MatDir + "/" + d.name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;

            Texture2D bc = Tex(d.tex + "_BaseColor"), nm = Tex(d.tex + "_Normal"),
                      ms = Tex(d.tex + "_MetalSmooth"), em = Tex(d.tex + "_Emission");
            bool emissive = em != null && d.emis > 0f;

            if (hdrp)
            {
                mat.SetTexture("_BaseColorMap", bc); mat.SetColor("_BaseColor", d.tint);
                if (nm != null) { mat.SetTexture("_NormalMap", nm); mat.EnableKeyword("_NORMALMAP"); mat.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
                if (ms != null) { mat.SetTexture("_MaskMap", ms); mat.EnableKeyword("_MASKMAP"); mat.SetFloat("_Metallic", 1f); mat.SetFloat("_Smoothness", 1f); }
                if (emissive) { mat.SetTexture("_EmissiveColorMap", em); mat.SetColor("_EmissiveColor", Color.white * d.emis); mat.EnableKeyword("_EMISSIVE_COLOR_MAP"); }
            }
            else if (urp)
            {
                mat.SetTexture("_BaseMap", bc); mat.SetColor("_BaseColor", d.tint);
                if (nm != null) { mat.SetTexture("_BumpMap", nm); mat.EnableKeyword("_NORMALMAP"); }
                if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_Metallic", 1f); mat.SetFloat("_Smoothness", 1f); }
                if (emissive) { mat.SetTexture("_EmissionMap", em); mat.SetColor("_EmissionColor", Color.white * d.emis); mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
            }
            else
            {
                mat.SetTexture("_MainTex", bc); mat.SetColor("_Color", d.tint);
                if (nm != null) { mat.SetTexture("_BumpMap", nm); mat.EnableKeyword("_NORMALMAP"); }
                if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICGLOSSMAP"); mat.SetFloat("_GlossMapScale", 1f); }
                if (emissive) { mat.SetTexture("_EmissionMap", em); mat.SetColor("_EmissionColor", Color.white * d.emis); mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        [MenuItem("Pixel Packers/Robots/Build Roof Rail Robot Prefab")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) { Debug.LogError("[PixelPackers] Model not found at " + ModelPath); return; }
            EnsureFolder(MatDir); EnsureFolder(PrefabDir);

            var mats = new Dictionary<string, Material>();
            foreach (var d in Mats) mats[d.name] = GetOrCreateMat(d);
            AssetDatabase.SaveAssets();

            var src = (GameObject)Object.Instantiate(model);
            var renderers = src.GetComponentsInChildren<Renderer>(true);

            // Detect whether the importer mirrored X (OBJ is right-handed, Unity left-handed).
            float sx = 1f;
            foreach (var r in renderers)
                if (r.name.StartsWith("FingerL__")) { sx = r.bounds.center.x < 0f ? -1f : 1f; break; }

            var root = new GameObject("PP_RoofRailRobot");
            var joints = new Dictionary<string, Transform>();
            for (int i = 0; i < JointNames.Length; i++)
            {
                var g = new GameObject(JointNames[i]);
                g.transform.position = new Vector3(JointPos[i].x * sx, JointPos[i].y, JointPos[i].z);
                joints[JointNames[i]] = g.transform;
            }
            for (int i = 0; i < JointNames.Length; i++)
            {
                Transform parent = string.IsNullOrEmpty(JointParents[i]) ? root.transform : joints[JointParents[i]];
                joints[JointNames[i]].SetParent(parent, true);
            }

            foreach (var r in renderers)
            {
                string[] bits = r.name.Split(new[] { "__" }, System.StringSplitOptions.None);
                if (bits.Length >= 2 && joints.ContainsKey(bits[0]))
                {
                    r.transform.SetParent(joints[bits[0]], true);
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    Material m; mats.TryGetValue(bits[1], out m);
                    for (int k = 0; k < arr.Length; k++) arr[k] = m;
                    if (m != null) r.sharedMaterials = arr;
                }
                else
                {
                    // fallback: map by imported material name
                    var old = r.sharedMaterials; bool changed = false;
                    for (int k = 0; k < old.Length; k++)
                    {
                        Material m;
                        if (old[k] != null && mats.TryGetValue(old[k].name, out m)) { old[k] = m; changed = true; }
                    }
                    if (changed) r.sharedMaterials = old;
                    r.transform.SetParent(root.transform, true);
                }
            }
            Object.DestroyImmediate(src);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Selection.activeObject = prefab;
            Debug.Log("[PixelPackers] Roof rail robot prefab built: " + PrefabPath);
        }
    }
}
#endif
