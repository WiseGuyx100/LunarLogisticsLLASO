#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.RobotHangar
{
    // Menu: LLASO > Build Robot Hangar
    //
    // Builds everything in HangarLayout, lined up with the LLASO facility in the open scene, under LLASO_RobotHangar.
    // The facility and the robots aren't touched. LLASO > Hangar Tools > Park The Robots In Their Bays moves the five
    // driving robots onto their chargers, only when you choose it. Ctrl+Z undoes either one.
    //
    // Orientation: Unity's OBJ import negates X. The layout is stored for the normal LLASO_Facility.obj and is mirrored
    // automatically for the _MIRRORED file. Props are never mirrored, only pieces built into the room.
    public static class HangarBuilder
    {
        public const string RootName = "LLASO_RobotHangar";
        const string ModelFolder = "/LLASO_RobotHangar/Models/";

        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
        static string packDir;

        [MenuItem("LLASO/Build Robot Hangar")]
        static void Build()
        {
            modelCache.Clear();
            packDir = null;
            if (FindModel("RepairDock") == null)
            {
                EditorUtility.DisplayDialog("Models not found",
                    "The hangar models weren't found, so nothing was changed.\n\n" +
                    "Make sure the whole LLASO_RobotHangar folder is inside Assets and keeps its name.", "OK");
                return;
            }

            float sx;
            List<MeshFilter> facility = FindFacility(out sx);
            if (facility.Count == 0 && !EditorUtility.DisplayDialog("Facility not found",
                    "LLASO_Facility isn't in the open scene, so nothing can be lined up with it.\n\n" +
                    "Build at the world origin instead?", "Build at the origin", "Cancel"))
                return;

            GameObject old = FindRoot(RootName);
            if (old != null && !EditorUtility.DisplayDialog("Rebuild?",
                    "This replaces " + RootName + ". Anything you added inside it goes with it, so drag your own objects out first.",
                    "Rebuild", "Cancel"))
                return;

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Build Robot Hangar");
            if (old != null) Undo.DestroyObjectImmediate(old);

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Robot Hangar");
            float xs = Align(root.transform, facility.Count > 0 ? facility[0].transform : null, sx);
            var holders = new Dictionary<string, Transform>();
            foreach (string g in HangarLayout.Groups) holders[g] = Empty(root.transform, g, Vector3.zero, 0f).transform;

            int placed = 0;
            var missing = new SortedSet<string>();
            foreach (HangarLayout.Placement p in HangarLayout.Placements)
            {
                Vector3 pos = new Vector3(xs * p.position.x, p.position.y, p.position.z);
                float yaw = xs > 0f ? p.rotY : -p.rotY;
                if (Place(holders[p.group], p, pos, yaw, xs)) placed++;
                else missing.Add(p.model + ".obj");
            }

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("LLASO robot hangar built: " + placed + " objects." +
                      (missing.Count == 0 ? "" : " Not found: " + string.Join(", ", new List<string>(missing).ToArray()) + "."));
        }

        static bool Place(Transform holder, HangarLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            if (p.kind == "light")
            {
                GameObject l = Empty(holder, p.name, pos, 0f);
                Color c = p.extra == "cold" ? new Color(0.72f, 0.88f, 1f) : new Color(1f, 0.98f, 0.94f);
                AddLight(l.transform, "Lamp", LightType.Spot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), c, p.a, p.b, 130f);
                return true;
            }
            if (p.kind == "spot" || p.kind == "point")          // empty markers: where a robot stands, facing blue (+Z)
            {
                Empty(holder, p.name, pos, yaw);
                return true;
            }

            bool built = p.kind == "baked";
            GameObject inst;
            GameObject g = Spawn(holder, p.name, p.model, pos, built ? 0f : yaw, out inst);
            if (g == null) return false;
            if (built) g.transform.localScale = new Vector3(xs, 1f, 1f);
            if (p.col == "mesh") AddColliders(inst);
            if (p.kind == "spin") g.AddComponent<SlowSpin>().degreesPerSecond = p.a * xs;
            return true;
        }

        // ------------------------------------------------------------ robots

        // Moves the five driving robots onto their chargers. They keep their size, their height above the floor and all settings.
        [MenuItem("LLASO/Hangar Tools/Park The Robots In Their Bays")]
        static void ParkRobots()
        {
            GameObject root = FindRoot(RootName);
            Transform spots = root != null ? root.transform.Find("RobotSpots") : null;
            if (spots == null)
            {
                EditorUtility.DisplayDialog("Robots", "Build the hangar first: LLASO > Build Robot Hangar.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Park The Robots");
            var done = new List<string>();
            var notFound = new List<string>();
            foreach (HangarLayout.Placement p in HangarLayout.Placements)
            {
                if (p.kind != "spot") continue;
                Transform spot = spots.Find(p.name);
                if (spot == null) continue;
                GameObject robot = null;
                foreach (string n in p.extra.Split(';'))
                    if (robot == null) robot = FindRoot(n);
                if (robot == null) { notFound.Add(p.extra.Split(';')[0]); continue; }

                Transform t = robot.transform;
                Undo.RecordObject(t, "Park The Robots");
                Quaternion upright = Quaternion.Inverse(Quaternion.Euler(0f, t.eulerAngles.y, 0f)) * t.rotation;
                t.SetPositionAndRotation(new Vector3(spot.position.x, t.position.y, spot.position.z), spot.rotation * upright);
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                done.Add(robot.name);
            }
            Undo.CollapseUndoOperations(undo);
            if (done.Count > 0) EditorSceneManager.MarkSceneDirty(root.scene);
            EditorUtility.DisplayDialog("Robots",
                (done.Count > 0 ? "Parked: " + string.Join(", ", done.ToArray()) + "." : "No robot was moved.") +
                (notFound.Count > 0 ? "\n\nNot found at the top level of the scene: " + string.Join(", ", notFound.ToArray()) + "." : ""), "OK");
        }

        [MenuItem("LLASO/Hangar Tools/Park The Robots In Their Bays", true)]
        static bool CanParkRobots() { return !Application.isPlaying; }

        // ------------------------------------------------------------ helpers

        static void FixMaterials(GameObject inst)
        {
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    string key = (m.name + " " + (m.mainTexture != null ? m.mainTexture.name : "")).ToLowerInvariant();
                    if (key.Contains("glass")) mats[i] = GlassMaterial();
                    else if (key.Contains("glow") || key.Contains("scr_") || key.Contains("sign_")) mats[i] = GlowMaterial(m);
                    else continue;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        // Puts the root on the facility's frame. Returns +1, or -1 when the layout has to be mirrored.
        static float Align(Transform root, Transform frame, float sx)
        {
            if (frame == null) return sx;
            Vector3 up = frame.TransformVector(Vector3.up);
            Vector3 north = frame.TransformVector(Vector3.forward);
            root.position = frame.position;
            root.rotation = Quaternion.LookRotation(north.normalized, up.normalized);
            root.localScale = Vector3.one * up.magnitude;
            float flip = Vector3.Dot(root.right, frame.TransformVector(Vector3.right)) >= 0f ? 1f : -1f;
            return sx * flip;
        }

        static GameObject Empty(Transform parent, string name, Vector3 pos, float yaw)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        static GameObject Spawn(Transform holder, string name, string model, Vector3 pos, float yaw, out GameObject inst)
        {
            inst = null;
            GameObject prefab = FindModel(model);
            if (prefab == null) { Debug.LogWarning("Missing model " + model + ".obj"); return null; }
            GameObject g = new GameObject(name);
            g.transform.SetParent(holder, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            FixMaterials(inst);
            return g;
        }

        static void AddLight(Transform parent, string name, LightType type, Vector3 pos, Quaternion rot, Color col,
                             float intensity, float range, float angle)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            Light l = go.AddComponent<Light>();
            l.type = type;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            if (type == LightType.Spot) l.spotAngle = angle;
            l.shadows = LightShadows.None;
        }

        static void AddColliders(GameObject model)
        {
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                MeshCollider mc = mf.GetComponent<MeshCollider>();
                if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        static string MaterialDir()
        {
            string dir = (packDir ?? "Assets/LLASO_RobotHangar") + "/Materials";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                string parent = dir.Substring(0, dir.LastIndexOf('/'));
                AssetDatabase.CreateFolder(parent, "Materials");
            }
            return dir;
        }

        static bool Urp { get { return GraphicsSettings.currentRenderPipeline != null; } }

        static Material GlassMaterial()
        {
            string path = MaterialDir() + "/RH_Glass.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard"));
            Color c = new Color(0.62f, 0.85f, 0.97f, 0.25f);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.9f);
            if (Urp)
            {
                mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_Cull", 2);        // one side only: glass that draws its back faces too flickers
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Mode", 3); mat.SetInt("_SrcBlend", 5); mat.SetInt("_DstBlend", 10); mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_ALPHABLEND_ON"); mat.renderQueue = 3000;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material GlowMaterial(Material src)
        {
            string tex = src.mainTexture != null ? src.mainTexture.name : src.name;
            string path = MaterialDir() + "/RH_" + tex + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(src);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", src.mainTexture);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * 1.4f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // The facility's meshes. One when it is imported as a single mesh (as in GameTest), several when it is split up.
        // sx is -1 for the _MIRRORED file.
        static List<MeshFilter> FindFacility(out float sx)
        {
            sx = 1f;
            var found = new List<MeshFilter>();
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh).Replace('\\', '/') : "";
                bool mirrored = path.EndsWith("LLASO_Facility_MIRRORED.obj");
                if (!mirrored && !path.EndsWith("LLASO_Facility.obj")) continue;
                if (found.Count > 0 && mf.transform.parent != found[0].transform.parent) continue;     // a second facility: leave it alone
                sx = mirrored ? -1f : 1f;
                found.Add(mf);
            }
            return found;
        }

        static GameObject FindModel(string model)
        {
            GameObject cached;
            if (modelCache.TryGetValue(model, out cached) && cached != null) return cached;
            foreach (string guid in AssetDatabase.FindAssets(model + " t:GameObject"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (!path.EndsWith(ModelFolder + model + ".obj")) continue;
                if (packDir == null) packDir = path.Substring(0, path.IndexOf(ModelFolder) + ModelFolder.Length - "/Models/".Length);
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                modelCache[model] = go;
                return go;
            }
            return null;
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
