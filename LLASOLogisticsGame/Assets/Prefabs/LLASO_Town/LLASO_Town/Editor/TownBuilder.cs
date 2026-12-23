#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Town
{
    // Menu: LLASO > Build Town
    //
    // Builds everything in TownLayout around the LLASO facility in the open scene, under one object called LLASO_Town.
    // The facility, the warehouse, the terrain and your own objects aren't touched. Ctrl+Z undoes it.
    // LLASO > Town Tools > Show Or Hide The Town switches the whole town off while you work, and on again.
    public static class TownBuilder
    {
        public const string RootName = "LLASO_Town";
        const string ModelFolder = "/LLASO_Town/Models/";
        const float WallHeight = 7f;

        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
        static string packDir;

        [MenuItem("LLASO/Build Town")]
        static void Build()
        {
            modelCache.Clear();
            materialCache.Clear();
            packDir = null;
            if (FindModel("TownGround") == null)
            {
                EditorUtility.DisplayDialog("Models not found",
                    "The town models weren't found, so nothing was changed.\n\n" +
                    "Make sure the whole LLASO_Town folder is inside Assets and keeps its name.", "OK");
                return;
            }

            bool mirrored;
            Transform facility = FindFacility(out mirrored);
            if (mirrored)
            {
                EditorUtility.DisplayDialog("Mirrored facility",
                    "This scene uses the mirrored facility. The town is laid out for the normal LLASO_Facility.obj (the one in GameTest), " +
                    "so its roads would run through the building. Nothing was changed.", "OK");
                return;
            }
            if (facility == null && !EditorUtility.DisplayDialog("Facility not found",
                    "LLASO_Facility isn't in the open scene, so the town can't be lined up with it.\n\n" +
                    "Build it where the facility stands in GameTest instead?", "Build it there", "Cancel"))
                return;

            GameObject old = FindRoot(RootName);
            if (old != null && !EditorUtility.DisplayDialog("Rebuild?",
                    "This replaces " + RootName + ". Anything you added inside it goes with it, so drag your own objects out first.",
                    "Rebuild", "Cancel"))
                return;

            CheckTextures();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Town");
            if (old != null) Undo.DestroyObjectImmediate(old);

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Town");
            Align(root.transform, facility);

            var holders = new Dictionary<string, Transform>();
            foreach (string g in TownLayout.Groups) holders[g] = Empty(root.transform, g, Vector3.zero, 0f);

            int placed = 0;
            var missing = new SortedSet<string>();
            try
            {
                for (int i = 0; i < TownLayout.Items.Length; i++)
                {
                    TownLayout.Item it = TownLayout.Items[i];
                    if (i % 20 == 0) EditorUtility.DisplayProgressBar("Building the town", it.name, i / (float)TownLayout.Items.Length);
                    if (Place(holders[it.group], it, missing)) placed++;
                }
                placed += Traffic(root.transform, missing);
            }
            finally { EditorUtility.ClearProgressBar(); }
            Walls(root.transform);

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("LLASO town built: " + placed + " objects." +
                      (missing.Count == 0 ? "" : " Not found: " + string.Join(", ", new List<string>(missing).ToArray()) + "."));
        }

        [MenuItem("LLASO/Town Tools/Show Or Hide The Town")]
        static void Toggle()
        {
            GameObject root = FindRoot(RootName);
            if (root == null)
            {
                EditorUtility.DisplayDialog("Town", "Build the town first: LLASO > Build Town.", "OK");
                return;
            }
            Undo.RecordObject(root, "Show Or Hide The Town");
            root.SetActive(!root.activeSelf);
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        // ------------------------------------------------------------ building

        static bool Place(Transform holder, TownLayout.Item it, SortedSet<string> missing)
        {
            GameObject g = Spawn(holder, it.name, it.model, it.pos, it.rotY, missing);
            if (g == null) return false;
            if (it.kind == "tree") g.transform.localScale = Vector3.one * it.a;

            bool moves = it.kind == "ferris" || it.kind == "bob";
            // Far-off things throw no shadow: nobody sees it, and shadows are the most expensive part of a scene this size.
            bool shadows = it.kind != "far" && it.kind != "ground" && it.group != "Skyline";
            Finish(g, !moves, shadows);

            if (it.kind == "ground") AddColliders(g);
            else if (it.group == "Forecourt" && it.kind != "small") AddBox(g, it.model);
            if (it.kind == "bob") g.AddComponent<PondBob>();
            if (it.kind == "ferris") Ferris(g, it, missing);
            if (it.model == "TheBackrooms") Backrooms(g, missing);
            return true;
        }

        static void Ferris(GameObject g, TownLayout.Item it, SortedSet<string> missing)
        {
            FerrisWheel f = g.AddComponent<FerrisWheel>();
            f.wheel = g.transform.GetChild(0);
            f.degreesPerSecond = it.a;
            string[] kinds = it.extra.Split(';');
            var cabins = new List<Transform>();
            for (int i = 0; i < 12; i++)
            {
                GameObject c = Spawn(g.transform, "Cabin_" + (i + 1), kinds[i % kinds.Length], Vector3.zero, 0f, missing);
                if (c == null) continue;
                Finish(c, false, true);
                cabins.Add(c.transform);
            }
            f.cabins = cabins.ToArray();
            f.Pose(0f);
        }

        static void Backrooms(GameObject shop, SortedSet<string> missing)
        {
            Renderer room = shop.GetComponentInChildren<Renderer>();
            if (room == null) return;
            // its materials change while playing, so it can't be glued to its neighbours
            GameObjectUtility.SetStaticEditorFlags(room.gameObject, StaticEditorFlags.OccludeeStatic);
            var inside = new List<int>();
            for (int i = 0; i < room.sharedMaterials.Length; i++)
                if (room.sharedMaterials[i] != null && room.sharedMaterials[i].name.StartsWith("TN_tex_back_")) inside.Add(i);

            BackroomsLights l = shop.AddComponent<BackroomsLights>();
            l.room = room;
            l.inside = inside.ToArray();
            l.spots = new[] { new Vector3(1.9f, 0.03f, -15.2f), new Vector3(4.6f, 0.03f, -7.6f), new Vector3(-3.7f, 0.03f, -12.6f), new Vector3(0.4f, 0.03f, -11.6f) };
            GameObject who = Spawn(shop.transform, "CoatStand", "BackroomsFigure", l.spots[0], 0f, missing);
            if (who == null) return;
            Finish(who, false, false);
            l.figure = who.transform;
        }

        static int Traffic(Transform root, SortedSet<string> missing)
        {
            Transform holder = Empty(root, "Traffic", Vector3.zero, 0f);
            TownTraffic t = holder.gameObject.AddComponent<TownTraffic>();
            foreach (TownLayout.Mover m in TownLayout.Movers)
            {
                GameObject g = Spawn(holder, m.model, m.model, Vector3.zero, 0f, missing);
                if (g == null) continue;
                var r = new TownTraffic.Rider { body = g.transform, path = m.path, start = m.start, speed = m.speed };
                if (m.model.StartsWith("Walker"))
                {
                    r.legLeft = Leg(g.transform, m.model, -0.1f, missing);
                    r.legRight = Leg(g.transform, m.model, 0.1f, missing);
                }
                Finish(g, false, true);
                t.riders.Add(r);
            }
            t.Place(0f);
            return t.riders.Count;
        }

        static Transform Leg(Transform body, string model, float x, SortedSet<string> missing)
        {
            GameObject g = Spawn(body, x < 0f ? "LegLeft" : "LegRight", model + "_Leg", new Vector3(x, 0.82f, 0f), 0f, missing);
            return g != null ? g.transform : null;
        }

        // Invisible walls along the forecourt fence, so nobody hops over it and wanders off the map.
        static void Walls(Transform root)
        {
            Transform holder = Empty(root, "ForecourtWalls", Vector3.zero, 0f);
            foreach (Vector4 b in TownLayout.Blockers)
            {
                BoxCollider c = Empty(holder, "Wall", new Vector3(b.x, WallHeight / 2f, b.y), 0f).gameObject.AddComponent<BoxCollider>();
                c.size = new Vector3(b.z, WallHeight, b.w);
            }
        }

        // ------------------------------------------------------------ helpers

        // The layout holds GameTest positions. This turns and moves them along with the facility, wherever it stands.
        static void Align(Transform root, Transform facility)
        {
            if (facility == null) return;
            Vector3 up = facility.TransformVector(Vector3.up);
            Quaternion turn = Quaternion.LookRotation(facility.TransformVector(Vector3.forward).normalized, up.normalized);
            root.rotation = turn * Quaternion.Inverse(Quaternion.Euler(0f, TownLayout.FacilityYaw, 0f));
            root.localScale = Vector3.one * up.magnitude;
            root.position = facility.position - root.rotation * (TownLayout.FacilityPosition * up.magnitude);
        }

        static Transform Empty(Transform parent, string name, Vector3 pos, float yaw)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        // Simple boxes: cheaper than the exact shape, and a player can't get snagged on a flower.
        static void AddBox(GameObject g, string model)
        {
            BoxCollider box;
            if (model.StartsWith("Tree_") || model.StartsWith("FlagPole"))          // only the trunk or the pole
            {
                box = g.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 2f, 0f);
                box.size = new Vector3(0.5f, 4f, 0.5f);
                return;
            }
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                box = mf.gameObject.AddComponent<BoxCollider>();
                box.center = mf.sharedMesh.bounds.center;
                box.size = mf.sharedMesh.bounds.size;
            }
        }

        static GameObject Spawn(Transform holder, string name, string model, Vector3 pos, float yaw, SortedSet<string> missing)
        {
            GameObject prefab = FindModel(model);
            if (prefab == null) { missing.Add(model + ".obj"); return null; }
            GameObject g = Empty(holder, name, pos, yaw).gameObject;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            return g;
        }

        static void Finish(GameObject g, bool still, bool shadows)
        {
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Shared(mats[i]);
                r.sharedMaterials = mats;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (still) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
        }

        static void AddColliders(GameObject g)
        {
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }

        // One material per picture for the whole town. Every OBJ brings its own copies otherwise, which Unity can't draw together.
        static Material Shared(Material src)
        {
            if (src == null) return null;
            if (src.name.StartsWith("TN_")) return src;
            Texture tex = src.mainTexture;
            string key = tex != null ? tex.name : "tex_" + (src.name.StartsWith("m_") ? src.name.Substring(2) : src.name);
            Material mat;
            if (materialCache.TryGetValue(key, out mat) && mat != null) return mat;

            if (tex == null) tex = AssetDatabase.LoadAssetAtPath<Texture2D>(packDir + "/Textures/" + key + ".png");
            if (tex == null) return src;
            string path = MaterialDir() + "/TN_" + key + ".mat";
            mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool urp = GraphicsSettings.currentRenderPipeline != null;
            bool unlit = key.StartsWith("tex_back_");                // inside the Backrooms the sun has no say
            Shader shader = Shader.Find(urp ? "Universal Render Pipeline/" + (unlit ? "Unlit" : "Lit") : unlit ? "Unlit/Texture" : "Standard");
            if (mat == null)
            {
                if (shader == null) return src;
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null) mat.shader = shader;            // made by an earlier version of the pack: bring it up to date
            if (shader != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_Color")) mat.color = Color.white;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.05f);
                float glow = Glow(key);
                if (glow > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * glow);
                }
                EditorUtility.SetDirty(mat);
            }
            materialCache[key] = mat;
            return mat;
        }

        // Shop windows and lit signs shine a little by themselves. Road signs don't.
        static float Glow(string key)
        {
            if (key.Contains("_st_") || key.Contains("stop") || key.Contains("tank")) return 0f;
            if (key.Contains("aisle") || key.Contains("shop_")) return 0.6f;
            if (key.Contains("sign_") || key.Contains("poster")) return 0.4f;
            return 0f;
        }

        // The import settings only apply once the pack's scripts are compiled. If the pictures came in first, import them again.
        static void CheckTextures()
        {
            var ti = AssetImporter.GetAtPath(packDir + "/Textures/tex_palette.png") as TextureImporter;
            if (ti != null && ti.mipmapEnabled)
                AssetDatabase.ImportAsset(packDir + "/Textures", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }

        static string MaterialDir()
        {
            string dir = packDir + "/Materials";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(packDir, "Materials");
            return dir;
        }

        static Transform FindFacility(out bool mirrored)
        {
            mirrored = false;
            Transform found = null;
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh).Replace('\\', '/') : "";
                if (path.EndsWith("LLASO_Facility.obj")) { mirrored = false; return mf.transform; }
                if (path.EndsWith("LLASO_Facility_MIRRORED.obj")) { mirrored = true; found = mf.transform; }
            }
            return found;
        }

        static GameObject FindModel(string model)
        {
            GameObject cached;
            if (modelCache.TryGetValue(model, out cached) && cached != null) return cached;
            if (packDir == null)
                foreach (string guid in AssetDatabase.FindAssets("TownGround t:GameObject"))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                    if (p.EndsWith(ModelFolder + "TownGround.obj")) packDir = p.Substring(0, p.Length - "/Models/TownGround.obj".Length);
                }
            if (packDir == null) return null;
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(packDir + "/Models/" + model + ".obj");
            if (go != null) modelCache[model] = go;
            return go;
        }

        // Finds a top-level scene object by name, also when it is switched off.
        static GameObject FindRoot(string name)
        {
            foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (g.name == name) return g;
            return null;
        }
    }
}
#endif
