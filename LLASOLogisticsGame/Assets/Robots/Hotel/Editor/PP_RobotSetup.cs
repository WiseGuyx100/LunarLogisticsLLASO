#if UNITY_EDITOR
// Pixel Packers - Installer Robot setup. Works in Built-in and URP. Safe to run repeatedly.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelPackers
{
    public static class PP_RobotSetup
    {
        class M { public string name, tex, flags; public Color col, emis; public float metal, smooth, ei;
            public M(string n,float r,float g,float b,float me,float sm,string t,string f,float er,float eg,float eb,float e)
            { name=n; col=new Color(r,g,b,1); metal=me; smooth=sm; tex=t; flags=f; emis=new Color(er,eg,eb,1); ei=e; } }
        class N { public string name, parent, mesh; public Vector3 pos, rot;
            public N(string n,string p,string m,Vector3 po,Vector3 r){ name=n; parent=p; mesh=m; pos=po; rot=r; } }

        static readonly M[] Mats = {
        new M("PP_Hull",1.000f,1.000f,1.000f,0.080f,0.620f,"PP_Hull","NMSE",1.000f,1.000f,1.000f,1.60f),
        new M("PP_White",0.920f,0.930f,0.960f,0.050f,0.600f,null,"",0.000f,0.000f,0.000f,0.00f),
        new M("PP_Metal",1.000f,1.000f,1.000f,0.850f,0.450f,"PP_Metal","NM",0.000f,0.000f,0.000f,0.00f),
        new M("PP_Rubber",1.000f,1.000f,1.000f,0.000f,0.250f,"PP_Rubber","NM",0.000f,0.000f,0.000f,0.00f),
        new M("PP_Logo",1.000f,1.000f,1.000f,0.000f,0.500f,"PP_Logo","E",1.000f,1.000f,1.000f,1.30f),
        new M("PP_Panel",1.000f,1.000f,1.000f,0.000f,0.500f,"PP_Panel","E",1.000f,1.000f,1.000f,1.50f),
        new M("PP_Glass",0.020f,0.030f,0.050f,0.300f,0.950f,null,"",0.000f,0.000f,0.000f,0.00f),
        new M("PP_GlowCyan",0.180f,0.730f,0.860f,0.000f,0.500f,null,"",0.180f,0.730f,0.860f,2.50f),
        new M("PP_Purple",0.553f,0.227f,0.859f,0.200f,0.700f,null,"",0.000f,0.000f,0.000f,0.00f),
        new M("PP_Blue",0.106f,0.318f,0.875f,0.200f,0.700f,null,"",0.000f,0.000f,0.000f,0.00f),
        };
        static readonly N[] Nodes = {
        new N("Body",null,"PP_Body",new Vector3(0.000f,0.000f,0.000f),new Vector3(0.0f,0.0f,0f)),
        new N("Turret","Body","PP_Turret",new Vector3(0.000f,0.995f,-0.100f),new Vector3(0.0f,0.0f,0f)),
        new N("Arm_L_Upper","Turret","PP_ArmUpper",new Vector3(-0.245f,0.160f,0.000f),new Vector3(-65.0f,0.0f,0f)),
        new N("Arm_L_Fore","Arm_L_Upper","PP_ArmFore",new Vector3(0.000f,0.000f,0.500f),new Vector3(90.0f,0.0f,0f)),
        new N("Arm_L_Gripper","Arm_L_Fore","PP_Gripper",new Vector3(0.000f,0.000f,0.440f),new Vector3(0.0f,0.0f,0f)),
        new N("Arm_R_Upper","Turret","PP_ArmUpper",new Vector3(0.245f,0.160f,0.000f),new Vector3(-65.0f,0.0f,0f)),
        new N("Arm_R_Fore","Arm_R_Upper","PP_ArmFore",new Vector3(0.000f,0.000f,0.500f),new Vector3(90.0f,0.0f,0f)),
        new N("Arm_R_Gripper","Arm_R_Fore","PP_Gripper",new Vector3(0.000f,0.000f,0.440f),new Vector3(0.0f,0.0f,0f)),
        new N("Pod_FL","Body","PP_Pod",new Vector3(-0.380f,0.350f,0.270f),new Vector3(0.0f,0.0f,0f)),
        new N("Pod_FR","Body","PP_Pod",new Vector3(0.380f,0.350f,0.270f),new Vector3(0.0f,0.0f,0f)),
        new N("Pod_RL","Body","PP_Pod",new Vector3(-0.380f,0.350f,-0.300f),new Vector3(0.0f,0.0f,0f)),
        new N("Pod_RR","Body","PP_Pod",new Vector3(0.380f,0.350f,-0.300f),new Vector3(0.0f,0.0f,0f)),
        };

        static string Root()
        {
            foreach (var g in AssetDatabase.FindAssets("PP_RobotSetup t:MonoScript"))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith("PP_RobotSetup.cs")) return Path.GetDirectoryName(Path.GetDirectoryName(p)).Replace("\\", "/");
            }
            return null;
        }

        [MenuItem("Pixel Packers/Build Installer Robot Prefab")]
        public static void BuildMenu() { Build(true); }

        public static bool Build(bool verbose)
        {
            string root = Root(); if (root == null) return false;
            string mdl = root + "/Models/", tx = root + "/Textures/", mt = root + "/Materials/";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(mdl + "PP_Body.obj") == null) { if (verbose) Debug.LogWarning("PP Robot: models not imported yet."); return false; }
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "..", mt));
            AssetDatabase.Refresh();
            FixTextures(tx);
            var made = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var m in Mats) made[m.name] = MakeMaterial(m, tx, mt);

            GameObject rootGo = new GameObject("PP_InstallerRobot");
            var byName = new System.Collections.Generic.Dictionary<string, Transform>();
            foreach (var n in Nodes)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(mdl + n.mesh + ".obj");
                var go = Object.Instantiate(src); go.name = n.name;
                go.transform.SetParent(n.parent == null ? rootGo.transform : byName[n.parent], false);
                go.transform.localPosition = n.pos; go.transform.localRotation = Quaternion.Euler(n.rot);
                go.transform.localScale = Vector3.one;
                ApplyMaterials(go, made);
                byName[n.name] = go.transform;
            }
            var bc = rootGo.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.85f, -0.02f); bc.size = new Vector3(0.92f, 1.7f, 1.1f);
            string prefabPath = root + "/PP_InstallerRobot.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
            Object.DestroyImmediate(rootGo);
            AssetDatabase.SaveAssets();
            if (verbose) { Debug.Log("PP Robot: prefab built at " + prefabPath); Selection.activeObject = prefab; EditorGUIUtility.PingObject(prefab); }
            return true;
        }

        [MenuItem("Pixel Packers/Apply Robot Materials To Selection")]
        public static void ApplyToSelection()
        {
            string root = Root(); if (root == null || Selection.activeGameObject == null) return;
            var made = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var m in Mats) made[m.name] = MakeMaterial(m, root + "/Textures/", root + "/Materials/");
            ApplyMaterials(Selection.activeGameObject, made);
        }

        static void ApplyMaterials(GameObject go, System.Collections.Generic.Dictionary<string, Material> made)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var cur = r.sharedMaterials; var arr = new Material[cur.Length];
                for (int i = 0; i < cur.Length; i++)
                {
                    string nm = cur[i] != null ? cur[i].name.Replace(" (Instance)", "") : "";
                    arr[i] = made.ContainsKey(nm) ? made[nm] : made["PP_White"];
                }
                r.sharedMaterials = arr;
            }
        }

        static void FixTextures(string tx)
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { tx.TrimEnd('/') }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g); var ti = AssetImporter.GetAtPath(p) as TextureImporter; if (ti == null) continue;
                bool dirty = false;
                if (p.Contains("_Normal")) { if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; } }
                else if (p.Contains("_MetalSmooth")) { if (ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; } }
                if (p.Contains("_Hull_") || p.Contains("_Logo_") || p.Contains("_Panel_")) { if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; dirty = true; } }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        static Texture2D T(string tx, string n) { return AssetDatabase.LoadAssetAtPath<Texture2D>(tx + n + ".png"); }

        static Material MakeMaterial(M d, string tx, string mt)
        {
            bool urp = GraphicsSettings.currentRenderPipeline != null && Shader.Find("Universal Render Pipeline/Lit") != null;
            Shader sh = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            string path = mt + d.name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); } else mat.shader = sh;
            string cP = urp ? "_BaseColor" : "_Color", tP = urp ? "_BaseMap" : "_MainTex", sP = urp ? "_Smoothness" : "_Glossiness";
            mat.SetColor(cP, d.col); mat.SetFloat("_Metallic", d.metal); mat.SetFloat(sP, d.smooth);
            if (d.tex != null)
            {
                var a = T(tx, d.tex + "_Albedo"); if (a != null) mat.SetTexture(tP, a);
                if (d.flags.Contains("N")) { var n = T(tx, d.tex + "_Normal"); if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); } }
                if (d.flags.Contains("M")) { var s = T(tx, d.tex + "_MetalSmooth"); if (s != null) { mat.SetTexture("_MetallicGlossMap", s); mat.EnableKeyword(urp ? "_METALLICSPECGLOSSMAP" : "_METALLICGLOSSMAP"); mat.SetFloat(sP, 1f); if (!urp) mat.SetFloat("_GlossMapScale", 1f); mat.SetFloat("_Metallic", 1f); } }
                if (d.flags.Contains("E")) { var e = T(tx, d.tex + "_Emission"); if (e != null) mat.SetTexture("_EmissionMap", e); }
            }
            if (d.ei > 0)
            {
                mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", d.emis * d.ei);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            EditorUtility.SetDirty(mat); return mat;
        }
    }

    [InitializeOnLoad]
    static class PP_RobotAutoBuild
    {
        static PP_RobotAutoBuild()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool("PP_Robot_Auto", false)) return;
                SessionState.SetBool("PP_Robot_Auto", true);
                var g = AssetDatabase.FindAssets("PP_InstallerRobot t:Prefab");
                if (g.Length == 0) PP_RobotSetup.Build(false);
            };
        }
    }
}
#endif
