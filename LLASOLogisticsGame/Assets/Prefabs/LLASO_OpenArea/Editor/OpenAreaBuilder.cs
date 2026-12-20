#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.OpenArea
{
    // Menu: LLASO > Build Open Area Decorations
    //
    // Finds LLASO_Facility in the open scene and decorates the main open hall from OpenAreaLayout:
    //   LLASO_OpenArea
    //     WarehouseDoors / CargoContainer / ContainerStaging / StagingArea / ... (one child per group)
    // The facility itself is never modified. Bay A's roller snaps under the scene's existing container
    // when one is found near the container pad.
    //
    // Orientation: Unity's OBJ import negates X. The layout is stored for the normal LLASO_Facility.obj and
    // mirrored automatically for LLASO_Facility_MIRRORED.obj or a mirrored transform. Meshes are never
    // mirrored (except flat floor markings), so text always reads correctly.
    public static class OpenAreaBuilder
    {
        public const string RootName = "LLASO_OpenArea";
        const string ModelFolder = "/LLASO_OpenArea/Models/";

        static readonly HashSet<string> NoCollider = new HashSet<string>
        {
            "FireSprinkler", "SprinklerPipe", "VentDuct", "VentDuctEnd", "WarningBeacon", "ExitSign", "HangingSign",
            "RedTapeZones", "RobotWalkways", "BannerSign", "CargoFloorLogo", "CargoBayFloor", "ContainerDoorRamp",
        };

        [MenuItem("LLASO/Build Open Area Decorations")] public static void BuildAll() { Build(null); }

        [MenuItem("LLASO/Rebuild One Open Area Group/Warehouse Doors")] static void G00() { Build("WarehouseDoors"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Cargo Container")] static void G01() { Build("CargoContainer"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Container Staging")] static void G02() { Build("ContainerStaging"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Staging Area")] static void G03() { Build("StagingArea"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Pallet Racking")] static void G04() { Build("Racking"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Mezzanine")] static void G05() { Build("Mezzanine"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Catwalks")] static void G06() { Build("Catwalks"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Conveyors and Chute")] static void G07() { Build("Conveyors"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Food Lab")] static void G08() { Build("FoodLab"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Quarantine")] static void G09() { Build("Quarantine"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Inspection")] static void G10() { Build("Inspection"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Workshop")] static void G11() { Build("Workshop"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Ventilation")] static void G12() { Build("Ventilation"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Fire Safety")] static void G13() { Build("FireSafety"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Safety Gear")] static void G14() { Build("SafetyGear"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Signs")] static void G15() { Build("Signs"); }
        [MenuItem("LLASO/Rebuild One Open Area Group/Robot Walkways")] static void G16() { Build("RobotWalkways"); }

        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
        static string packDir;

        static void Build(string onlyGroup)
        {
            modelCache.Clear();
            packDir = null;

            Transform frame;
            float sx;
            bool found = FindFacility(out frame, out sx);
            if (!found && !EditorUtility.DisplayDialog("Facility not found",
                    "LLASO_Facility isn't in the open scene, so the open area can't be located.\n\n" +
                    "Build at the default position (normal LLASO_Facility.obj at the world origin)?", "Build anyway", "Cancel"))
                return;

            if (!RemoveOld(onlyGroup)) return;

            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Build Open Area");
            }
            Vector3 up = found ? frame.TransformVector(Vector3.up) : Vector3.up;
            Vector3 north = found ? frame.TransformVector(Vector3.forward) : Vector3.forward;
            root.transform.position = found ? frame.position : Vector3.zero;
            root.transform.rotation = Quaternion.LookRotation(north.normalized, up.normalized);
            root.transform.localScale = Vector3.one * up.magnitude;

            Vector3 worldX = found ? frame.TransformVector(Vector3.right) : Vector3.right;
            float flip = Vector3.Dot(root.transform.right, worldX) >= 0f ? 1f : -1f;
            float xs = sx * flip;    // +1: layout as stored, -1: mirrored

            var holders = new Dictionary<string, Transform>();
            foreach (string g in OpenAreaLayout.Groups)
            {
                if (onlyGroup != null && g != onlyGroup) continue;
                Transform t = root.transform.Find(g);
                if (t == null)
                {
                    GameObject h = new GameObject(g);
                    Undo.RegisterCreatedObjectUndo(h, "Build Open Area");
                    h.transform.SetParent(root.transform, false);
                    t = h.transform;
                }
                holders[g] = t;
            }
            // keep the group order in the hierarchy
            int idx = 0;
            foreach (string g in OpenAreaLayout.Groups)
            {
                Transform t = root.transform.Find(g);
                if (t != null) t.SetSiblingIndex(idx++);
            }

            int placed = 0, missing = 0;
            string snapNote = "";
            foreach (OpenAreaLayout.Placement p in OpenAreaLayout.Placements)
            {
                if (!holders.ContainsKey(p.group)) continue;
                Transform holder = holders[p.group];
                Vector3 pos = new Vector3(xs * p.position.x, p.position.y, p.position.z);
                float yaw = xs > 0f ? p.rotY : -p.rotY;

                if (p.extra == "snap")
                {
                    Vector3 snapped;
                    bool turn;
                    float bottom;
                    if (FindContainer(root.transform, pos, out snapped, out turn, out bottom))
                    {
                        pos = new Vector3(snapped.x, pos.y, snapped.z);
                        if (turn) yaw += 90f;
                        snapNote = " Bay A roller placed under the existing container.";
                        if (bottom < 0.30f)
                            Debug.LogWarning("LLASO open area: the container's underside is " + bottom.ToString("0.00") +
                                " m above the floor, so it sinks into the 0.34 m roller. Raise the container by " +
                                (0.34f - bottom).ToString("0.00") + " m if you want it to sit on top.");
                    }
                }

                bool ok;
                switch (p.kind)
                {
                    case "door_rollup": ok = BuildRollUpDoor(holder, p, pos, yaw); break;
                    case "door_slide": ok = BuildSlideDoor(holder, p, pos, yaw, xs); break;
                    default: ok = BuildProp(holder, p, pos, yaw, xs); break;
                }
                if (ok) placed++; else missing++;
            }

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            string where = !found ? "the default position (facility not found)"
                : (xs > 0f ? "the facility (normal orientation)" : "the facility (mirrored orientation)");
            Debug.Log("LLASO open area built in " + where + ": " + placed + " objects placed, " + missing + " missing." + snapNote);
            if (placed == 0)
                EditorUtility.DisplayDialog("Nothing built", "No models were found. Make sure the LLASO_OpenArea folder is inside Assets.", "OK");
        }

        // ------------------------------------------------------------ props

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

        static bool BuildProp(Transform holder, OpenAreaLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            GameObject inst;
            if (p.kind == "baked") yaw = 0f;
            GameObject g = Spawn(holder, p.name, p.model, pos, yaw, out inst);
            if (g == null) return false;
            if (p.kind == "baked") g.transform.localScale = new Vector3(xs, 1f, 1f);   // flat markings: mirror with the layout
            if (!NoCollider.Contains(p.model)) AddColliders(inst);

            switch (p.kind)
            {
                case "sign_wall":
                    AddSign(g, p.text, false, new[] { Face(g.transform, new Vector3(0f, 0.325f, 0.052f), false, 1.7f, 0.5f) });
                    break;
                case "sign_hang":
                    AddSign(g, p.text, false, new[] {
                        Face(g.transform, new Vector3(0f, 0.4f, 0.064f), false, 2.85f, 0.7f),
                        Face(g.transform, new Vector3(0f, 0.4f, -0.064f), true, 2.85f, 0.7f) });
                    break;
                case "days":
                    AddSign(g, p.text, true, new[] { Face(g.transform, new Vector3(0f, 0.825f, 0.074f), false, 1.5f, 0.75f) });
                    break;
            }

            AddLiveScreens(g, p.model);

            switch (p.fx)
            {
                case "worklight":
                    for (int s = -1; s <= 1; s += 2)
                        AddLight(g.transform, "Lamp", LightType.Spot, new Vector3(0.3f * s, 2.2f, 0.15f), Quaternion.Euler(28f, 0f, 0f),
                                 new Color(1f, 0.95f, 0.85f), 2.5f, 13f, 75f);
                    break;
                case "exit":
                    AddLight(g.transform, "Glow", LightType.Point, new Vector3(0f, 0.15f, 0.3f), Quaternion.identity,
                             new Color(0.3f, 1f, 0.4f), 0.8f, 2.5f, 0f);
                    break;
                case "lab":
                    AddLight(g.transform, "LabLight", LightType.Point, new Vector3(0f, 2.75f, 0f), Quaternion.identity,
                             new Color(0.9f, 0.97f, 1f), 1.5f, 7f, 0f);
                    break;
                case "gantry":
                    // floodlights under the gantry's top beams, aimed down onto the container
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            AddLight(g.transform, "Flood", LightType.Spot, new Vector3(1.6f * sx, 5.0f, 3.4f * sz),
                                     Quaternion.Euler(90f, 0f, 0f), new Color(1f, 0.97f, 0.9f), 3f, 9f, 70f);
                    break;
                case "beacon":
                    GameObject spin = new GameObject("Spinner");
                    spin.transform.SetParent(g.transform, false);
                    spin.transform.localPosition = new Vector3(0f, 0.17f, 0f);
                    AddLight(spin.transform, "Beam", LightType.Spot, Vector3.zero, Quaternion.Euler(12f, 0f, 0f),
                             new Color(1f, 0.6f, 0.05f), 3f, 9f, 45f);
                    BeaconSpin bs = g.AddComponent<BeaconSpin>();
                    bs.spinner = spin.transform;
                    break;
            }
            return true;
        }

        // Monitors around the container: live numbers from CargoStats instead of a fixed picture.
        static void AddLiveScreens(GameObject g, string model)
        {
            switch (model)
            {
                case "CargoStatusScreen":
                    LiveScreen(g, CargoScreen.Layout.LoadPlan, new Vector3(0f, 0.8f, 0.006f), Vector3.forward, Vector3.up,
                               new Vector2(3.2f, 1.6f), new Vector2(160f, 80f));
                    break;
                case "LoadingTerminal":
                    LiveScreen(g, CargoScreen.Layout.Manifest, new Vector3(0f, 1.18f, 0.04f), new Vector3(0f, 0.8f, 0.6f),
                               new Vector3(0f, 0.6f, -0.8f), new Vector2(0.54f, 0.4f), new Vector2(64f, 40f));
                    break;
                case "MezzConsole":
                    for (int i = 0; i < 2; i++)
                    {
                        GameObject child = new GameObject(i == 0 ? "LiveScreen_Load" : "LiveScreen_Manifest");
                        child.transform.SetParent(g.transform, false);
                        LiveScreen(child, i == 0 ? CargoScreen.Layout.Overview : CargoScreen.Layout.Manifest,
                                   new Vector3(i == 0 ? -0.45f : 0.45f, 1.06f, -0.045f), Vector3.forward, Vector3.up,
                                   new Vector2(0.6f, 0.36f), new Vector2(64f, 40f));
                    }
                    break;
                default:
                    return;
            }
            // one feed per scene reads the team's cargo gameplay into CargoStats
            if (Object.FindFirstObjectByType<CargoStatsFeed>() == null)
            {
                GameObject feed = new GameObject("CargoStatsFeed");
                feed.transform.SetParent(g.transform.parent, false);
                feed.AddComponent<CargoStatsFeed>();
            }
        }

        static void LiveScreen(GameObject g, CargoScreen.Layout layout, Vector3 centre, Vector3 normal, Vector3 up,
                               Vector2 size, Vector2 pixels)
        {
            g.SetActive(false);   // set everything before OnEnable builds the live layer
            CargoScreen cs = g.AddComponent<CargoScreen>();
            cs.layout = layout;
            cs.screenCenter = centre;
            cs.screenNormal = normal;
            cs.screenUp = up;
            cs.screenSize = size;
            cs.pixelSize = pixels;
            g.SetActive(true);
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

        // ------------------------------------------------------------ signs

        static TextMeshPro Face(Transform parent, Vector3 localPos, bool back, float w, float h)
        {
            GameObject go = new GameObject(back ? "TextBack" : "Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = back ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);  // TMP reads from its -Z side
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.1f;
            t.fontSizeMax = 10f;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.color = Color.white;
            return t;
        }

        static void AddSign(GameObject g, string text, bool board, TextMeshPro[] faces)
        {
            EditableSign sign;
            if (board)
            {
                IncidentBoard ib = g.AddComponent<IncidentBoard>();
                int d;
                ib.days = int.TryParse(text, out d) ? d : 0;
                sign = ib;
            }
            else
            {
                sign = g.AddComponent<EditableSign>();
                sign.text = text;
            }
            sign.faces = faces;
            sign.Apply();
        }

        // ------------------------------------------------------------ doors

        static bool BuildRollUpDoor(Transform holder, OpenAreaLayout.Placement p, Vector3 pos, float yaw)
        {
            GameObject frameInst;
            GameObject door = Spawn(holder, p.name, p.model, pos, yaw, out frameInst);
            if (door == null) return false;
            AddColliders(frameInst);
            float w = p.a, h = p.b;

            GameObject curtainPrefab = FindModel(p.extra);
            if (curtainPrefab == null) { Debug.LogWarning("Missing model " + p.extra + ".obj"); return false; }
            GameObject curtain = new GameObject("Curtain");
            curtain.transform.SetParent(door.transform, false);
            curtain.transform.localPosition = new Vector3(0f, h, 0.06f);
            GameObject ci = (GameObject)PrefabUtility.InstantiatePrefab(curtainPrefab, curtain.transform);
            ci.transform.localPosition = Vector3.zero;
            ci.transform.localRotation = Quaternion.identity;
            ci.transform.localScale = Vector3.one;
            FixMaterials(ci);
            SolidBox(ci);

            BoxCollider zone = door.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, h * 0.5f, 0f);
            zone.size = new Vector3(w + 1.0f, h, 3.0f);   // shallow, so the two vestibule doors' zones never meet

            OpenAreaDoor d = door.AddComponent<OpenAreaDoor>();
            d.mode = OpenAreaDoor.Mode.RollUp;
            d.part = curtain.transform;
            d.speed = 0.35f;
            d.openLabel = "Raise door";
            d.closeLabel = "Lower door";
            return true;
        }

        static bool BuildSlideDoor(Transform holder, OpenAreaLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            GameObject door = new GameObject(p.name);
            door.transform.SetParent(holder, false);
            door.transform.localPosition = pos;
            door.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject prefab = FindModel(p.model);
            if (prefab == null) { Debug.LogWarning("Missing model " + p.model + ".obj"); Object.DestroyImmediate(door); return false; }
            GameObject leaf = new GameObject("Leaf");
            leaf.transform.SetParent(door.transform, false);
            GameObject li = (GameObject)PrefabUtility.InstantiatePrefab(prefab, leaf.transform);
            li.transform.localPosition = Vector3.zero;
            li.transform.localRotation = Quaternion.identity;
            li.transform.localScale = Vector3.one;
            FixMaterials(li);
            SolidBox(li);

            BoxCollider zone = door.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 1.2f, 0f);
            zone.size = new Vector3(2.6f, 2.4f, 3.0f);

            OpenAreaDoor d = door.AddComponent<OpenAreaDoor>();
            d.mode = OpenAreaDoor.Mode.Slide;
            d.part = leaf.transform;
            d.slideOffset = new Vector3(p.a * xs, 0f, 0f);
            d.speed = 1.5f;
            d.openLabel = "Open door";
            d.closeLabel = "Close door";
            return true;
        }

        static void SolidBox(GameObject model)
        {
            foreach (MeshCollider mc in model.GetComponentsInChildren<MeshCollider>()) Object.DestroyImmediate(mc);
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                BoxCollider b = mf.gameObject.AddComponent<BoxCollider>();
                b.center = mf.sharedMesh.bounds.center;
                b.size = mf.sharedMesh.bounds.size;
            }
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

        // ------------------------------------------------------------ materials (glass + glowing parts)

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
                    if (key.Contains("glass")) { mats[i] = GlassMaterial(); changed = true; }
                    else if (key.Contains("glow") || key.Contains("exit") || key.Contains("scr_")) { mats[i] = GlowMaterial(m); changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static string MaterialDir()
        {
            string dir = (packDir ?? "Assets/LLASO_OpenArea") + "/Materials";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                string parent = dir.Substring(0, dir.LastIndexOf('/'));
                AssetDatabase.CreateFolder(parent, "Materials");
            }
            return dir;
        }

        static Material GlassMaterial()
        {
            string path = MaterialDir() + "/OA_Glass.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            bool urp = GraphicsSettings.currentRenderPipeline != null;
            mat = new Material(Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard"));
            Color c = new Color(0.62f, 0.85f, 0.97f, 0.25f);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.9f);
            if (urp)
            {
                mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_Cull", 0);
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
            string path = MaterialDir() + "/OA_" + tex + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(src);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", src.mainTexture);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * 1.6f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------ scene lookups

        // Facility frame: the transform holding the facility mesh. sx = +1 when the level 2 rooms are on its local +X side
        // (normal LLASO_Facility.obj), -1 for the mirrored file.
        static bool FindFacility(out Transform frame, out float sx)
        {
            frame = null;
            sx = 1f;
            MeshFilter[] all = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MeshFilter mf in all)
            {
                if (mf.sharedMesh == null) continue;
                if (mf.sharedMesh.name != "LLASO_L2_ConferenceRoom" && mf.gameObject.name != "LLASO_L2_ConferenceRoom") continue;
                frame = mf.transform;
                sx = mf.sharedMesh.bounds.center.x >= 0f ? 1f : -1f;
                return true;
            }
            foreach (MeshFilter mf in all)
            {
                string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                if (path.EndsWith("LLASO_Facility.obj")) { frame = mf.transform; sx = 1f; return true; }
                if (path.EndsWith("LLASO_Facility_MIRRORED.obj")) { frame = mf.transform; sx = -1f; return true; }
            }
            return false;
        }

        // Looks for the scene's cargo container (an object named like "container", 8-20 m long) near the planned bay.
        static bool FindContainer(Transform root, Vector3 planned, out Vector3 local, out bool turn, out float bottom)
        {
            local = planned;
            turn = false;
            bottom = 0f;
            float best = 4.0f;
            bool hit = false;
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r.transform.IsChildOf(root)) continue;
                Transform t = r.transform;
                bool named = false;
                for (int k = 0; k < 4 && t != null; k++, t = t.parent)
                    if (t.name.ToLowerInvariant().Contains("container")) { named = true; break; }
                if (!named) continue;
                Bounds b = r.bounds;
                float longest = Mathf.Max(b.size.x, b.size.z);
                if (longest < 8f || longest > 20f) continue;
                Vector3 c = root.InverseTransformPoint(b.center);
                float dist = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(planned.x, planned.z));
                if (dist > best) continue;
                Vector3 sz = root.InverseTransformVector(b.size);
                best = dist;
                local = c;
                turn = Mathf.Abs(sz.x) > Mathf.Abs(sz.z);
                bottom = root.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
                hit = true;
            }
            return hit;
        }

        static bool RemoveOld(string onlyGroup)
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null) return true;
            GameObject target = root;
            if (onlyGroup != null)
            {
                Transform t = root.transform.Find(onlyGroup);
                if (t == null) return true;
                target = t.gameObject;
            }
            if (!EditorUtility.DisplayDialog("Rebuild?",
                    onlyGroup == null ? "Replace the previous open area build?" : "Replace the previous " + onlyGroup + " build?",
                    "Rebuild", "Cancel"))
                return false;
            Undo.DestroyObjectImmediate(target);
            return true;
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
    }
}
#endif
