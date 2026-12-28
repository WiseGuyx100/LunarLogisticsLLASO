#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Exterior
{
    // Menu: LLASO > Build Exterior (Dispatch Bay + Truck Yard)
    //
    // Builds the two areas that seal the site, from ExteriorLayout:
    //   LLASO_Exterior
    //     DispatchBay  (aligned to LLASO_Facility: the "finish" room on the main hall's big north opening)
    //     TruckYard    (aligned to LLASO_Warehouse: fenced concrete truck court outside the 4 dock bays)
    // Neither the facility nor the warehouse is modified. Trees are only hidden if you use
    // LLASO > Exterior Tools > Hide Trees On The Truck Road (and can be shown again).
    //
    // Orientation: Unity's OBJ import negates X. The layout is stored for the normal OBJ files and is mirrored
    // automatically for the _MIRRORED files. Meshes are never mirrored (except baked ground/shell pieces).
    public static class ExteriorBuilder
    {
        public const string RootName = "LLASO_Exterior";
        const string ModelFolder = "/LLASO_Exterior/Models/";

        static readonly HashSet<string> NoCollider = new HashSet<string>
        {
            "DispatchFloorPaint", "FloorText_Dispatch", "FloorText_Stop", "YardPaint", "WarningBeacon", "HighBayLight",
            "HallDispatchSign", "Sign_LaunchSite", "PatchRow", "Mural", "ChecklistBoard", "ShadeUmbrella", "SpeedBump",
            "MiniPlush_Neru", "PerimeterFence",   // the fence is blocked by tall invisible boxes instead (FenceBlocker_*)
        };

        [MenuItem("LLASO/Build Exterior (Dispatch Bay + Truck Yard)")] public static void BuildAll() { Build(null); }
        [MenuItem("LLASO/Rebuild Exterior Part/Dispatch Bay")] static void BuildDispatch() { Build("dispatch"); }
        [MenuItem("LLASO/Rebuild Exterior Part/Truck Yard")] static void BuildYard() { Build("yard"); }

        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
        static string packDir;

        // collected while building, wired at the end
        static FinishTerminal terminal;
        static TextMeshPro boardText;
        static readonly List<BeaconSpin> finishBeacons = new List<BeaconSpin>();
        static YardGate gate;
        static readonly Dictionary<string, Transform> boomArms = new Dictionary<string, Transform>();
        static Transform dropPoint;

        static void Build(string onlySite)
        {
            modelCache.Clear();
            packDir = null;
            terminal = null; boardText = null; gate = null; dropPoint = null;
            finishBeacons.Clear(); boomArms.Clear();

            Transform facFrame, whFrame;
            float facSx, whSx;
            bool facFound = FindFacility(out facFrame, out facSx);
            bool whFound = FindWarehouse(out whFrame, out whSx);
            bool wantDispatch = onlySite == null || onlySite == "dispatch";
            bool wantYard = onlySite == null || onlySite == "yard";

            if (wantDispatch && !facFound && !EditorUtility.DisplayDialog("Facility not found",
                    "LLASO_Facility isn't in the open scene, so the Dispatch Bay can't be lined up with the main hall.\n\n" +
                    "Build it at the default position (normal facility at the world origin)?", "Build anyway", "Skip it"))
                wantDispatch = false;
            if (wantYard && !whFound)
            {
                if (facFound)
                    Debug.Log("LLASO exterior: LLASO_Warehouse not found, so the truck yard is placed from the facility " +
                              "(the warehouse normally sits 0.41 m further out). Check it lines up with the dock bays.");
                else if (!EditorUtility.DisplayDialog("Warehouse not found",
                        "Neither LLASO_Warehouse nor LLASO_Facility is in the open scene.\n\nBuild the truck yard at the world origin?",
                        "Build anyway", "Skip it"))
                    wantYard = false;
            }
            if (!wantDispatch && !wantYard) return;
            if (!RemoveOld(wantDispatch, wantYard)) return;

            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Build Exterior");
            }

            int placed = 0, missing = 0;
            float xsDispatch = 1f, xsYard = 1f;
            if (wantDispatch)
            {
                Transform site = SiteRoot(root.transform, "DispatchBay", facFound ? facFrame : null, Vector3.zero, out xsDispatch, facSx);
                BuildSite(site, "dispatch", ExteriorLayout.DispatchGroups, xsDispatch, ref placed, ref missing);
            }
            if (wantYard)
            {
                Transform frame = whFound ? whFrame : (facFound ? facFrame : null);
                float sx = whFound ? whSx : facSx;
                // warehouse origin relative to the facility (from the GameTest scene), in the facility's Unity-local frame
                Vector3 fallbackOffset = whFound ? Vector3.zero : new Vector3(0.03f * sx, -0.01f, 0.41f);
                Transform site = SiteRoot(root.transform, "TruckYard", frame, fallbackOffset, out xsYard, sx);
                BuildSite(site, "yard", ExteriorLayout.YardGroups, xsYard, ref placed, ref missing);
            }
            Transform db = root.transform.Find("DispatchBay");
            if (db != null) db.SetSiblingIndex(0);

            Wire();

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            int trees = wantYard ? CountTreesOnRoad(false) : 0;
            Debug.Log("LLASO exterior built: " + placed + " objects placed, " + missing + " missing." +
                      (wantDispatch ? (facFound ? " Dispatch Bay lined up with LLASO_Facility" + (xsDispatch < 0 ? " (mirrored)." : ".") : " Dispatch Bay at the default position.") : "") +
                      (wantYard ? (whFound ? " Truck yard lined up with LLASO_Warehouse" + (xsYard < 0 ? " (mirrored)." : ".") : " Truck yard placed from the facility.") : "") +
                      (trees > 0 ? " " + trees + " tree(s) stand on the new access road: LLASO > Exterior Tools > Hide Trees On The Truck Road." : ""));
            if (placed == 0)
                EditorUtility.DisplayDialog("Nothing built", "No models were found. Make sure the LLASO_Exterior folder is inside Assets.", "OK");
        }

        static Transform SiteRoot(Transform root, string name, Transform frame, Vector3 localOffset, out float xs, float sx)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Build Exterior");
            go.transform.SetParent(root, false);
            Vector3 up = frame != null ? frame.TransformVector(Vector3.up) : Vector3.up;
            Vector3 north = frame != null ? frame.TransformVector(Vector3.forward) : Vector3.forward;
            go.transform.position = frame != null ? frame.TransformPoint(localOffset) : localOffset;
            go.transform.rotation = Quaternion.LookRotation(north.normalized, up.normalized);
            go.transform.localScale = Vector3.one * up.magnitude;
            Vector3 worldX = frame != null ? frame.TransformVector(Vector3.right) : Vector3.right;
            float flip = Vector3.Dot(go.transform.right, worldX) >= 0f ? 1f : -1f;
            xs = sx * flip;
            return go.transform;
        }

        static void BuildSite(Transform site, string siteName, string[] groups, float xs, ref int placed, ref int missing)
        {
            var holders = new Dictionary<string, Transform>();
            foreach (string g in groups)
            {
                GameObject h = new GameObject(g);
                h.transform.SetParent(site, false);
                holders[g] = h.transform;
            }
            foreach (ExteriorLayout.Placement p in ExteriorLayout.Placements)
            {
                if (p.site != siteName) continue;
                Transform holder = holders[p.group];
                Vector3 pos = new Vector3(xs * p.position.x, p.position.y, p.position.z);
                float yaw = xs > 0f ? p.rotY : -p.rotY;
                bool ok;
                switch (p.kind)
                {
                    case "blocker": ok = BuildBlocker(holder, p, pos, yaw); break;
                    case "gate": ok = BuildGate(holder, p, pos, yaw, xs); break;
                    case "boom": ok = BuildBoom(holder, p, pos, xs > 0f ? yaw : yaw + 180f); break;
                    case "exit_door": ok = BuildExitDoor(holder, p, pos, yaw, xs); break;
                    default: ok = BuildProp(holder, p, pos, yaw, xs); break;
                }
                if (ok) placed++; else missing++;
            }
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

        static bool BuildProp(Transform holder, ExteriorLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            GameObject inst;
            if (p.kind == "baked") yaw = 0f;
            GameObject g = Spawn(holder, p.name, p.model, pos, yaw, out inst);
            if (g == null) return false;
            if (p.kind == "baked") g.transform.localScale = new Vector3(xs, 1f, 1f);
            if (!NoCollider.Contains(p.model)) AddColliders(inst);

            switch (p.kind)
            {
                case "kiosk":
                {
                    BoxCollider zone = g.AddComponent<BoxCollider>();
                    zone.isTrigger = true;
                    zone.center = new Vector3(0f, 1.1f, 1.1f);
                    zone.size = new Vector3(2.4f, 2.2f, 2.4f);
                    terminal = g.AddComponent<FinishTerminal>();
                    Vector3 n = new Vector3(0f, 0.55f, 0.83f).normalized;
                    Vector3 up = new Vector3(0f, 0.83f, -0.55f).normalized;
                    terminal.kioskText = MakeText(g.transform, "ScreenText", new Vector3(0f, 1.23f, -0.03f) + n * 0.012f, n, up, new Vector2(0.68f, 0.44f));
                    break;
                }
                case "status_board":
                    boardText = MakeText(g.transform, "BoardText", new Vector3(0f, 1.25f, 0.135f), Vector3.forward, Vector3.up, new Vector2(5.5f, 2.3f));
                    break;
                case "transporter":
                {
                    GameObject d = new GameObject("ContainerDropPoint");
                    d.transform.SetParent(g.transform, false);
                    d.transform.localPosition = new Vector3(0f, p.a, 0f);
                    dropPoint = d.transform;
                    break;
                }
            }

            switch (p.fx)
            {
                case "highbay":
                    AddLight(g.transform, "Lamp", LightType.Spot, new Vector3(0f, -0.05f, 0f), Quaternion.Euler(90f, 0f, 0f),
                             new Color(1f, 0.97f, 0.9f), 3f, 14f, 110f);
                    break;
                case "pole":
                    for (int s = -1; s <= 1; s += 2)
                        AddLight(g.transform, "Lamp", LightType.Spot, new Vector3(0.9f * s, 8.8f, 0.9f), Quaternion.Euler(70f, 0f, 0f),
                                 new Color(1f, 0.96f, 0.88f), 4f, 26f, 95f);
                    break;
                case "finish_beacon":
                {
                    GameObject spin = new GameObject("Spinner");
                    spin.transform.SetParent(g.transform, false);
                    spin.transform.localPosition = new Vector3(0f, 0.17f, 0f);
                    AddLight(spin.transform, "Beam", LightType.Spot, Vector3.zero, Quaternion.Euler(12f, 0f, 0f),
                             new Color(0.2f, 1f, 0.3f), 3f, 12f, 45f);
                    BeaconSpin bs = g.AddComponent<BeaconSpin>();
                    bs.spinner = spin.transform;
                    finishBeacons.Add(bs);
                    break;
                }
            }
            return true;
        }

        static TextMeshPro MakeText(Transform parent, string name, Vector3 localPos, Vector3 normal, Vector3 up, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(-normal, up);   // TMP reads from its -Z side
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = size;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.05f;
            t.fontSizeMax = 6f;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.richText = true;
            t.color = Color.white;
            t.text = "";
            return t;
        }

        static bool BuildBlocker(Transform holder, ExteriorLayout.Placement p, Vector3 pos, float yaw)
        {
            GameObject g = new GameObject(p.name);
            g.transform.SetParent(holder, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            BoxCollider b = g.AddComponent<BoxCollider>();
            b.center = new Vector3(0f, p.b / 2f, 0f);
            b.size = new Vector3(p.a, p.b, 0.4f);
            return true;
        }

        static bool BuildGate(Transform holder, ExteriorLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            GameObject g = new GameObject(p.name);
            g.transform.SetParent(holder, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject panel = new GameObject("Panel");
            panel.transform.SetParent(g.transform, false);
            GameObject prefab = FindModel(p.model);
            if (prefab == null) { Debug.LogWarning("Missing model " + p.model + ".obj"); Object.DestroyImmediate(g); return false; }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, panel.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            FixMaterials(inst);
            // tall solid box that travels with the panel (taller than the fence, so it can't be jumped)
            BoxCollider solid = panel.AddComponent<BoxCollider>();
            solid.center = new Vector3(-2.3f, 3f, 0f);
            solid.size = new Vector3(19.1f, 6f, 0.4f);
            // the player can only reach the gate from inside the yard (local -Z side, since the gate faces out)
            BoxCollider zone = g.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 1.2f, -2.2f);
            zone.size = new Vector3(14f, 2.4f, 3.6f);
            gate = g.AddComponent<YardGate>();
            gate.panel = panel.transform;
            gate.openOffset = new Vector3(-p.a * xs, 0f, 0f);
            return true;
        }

        static bool BuildBoom(Transform holder, ExteriorLayout.Placement p, Vector3 pos, float yaw)
        {
            GameObject inst;
            GameObject g = Spawn(holder, p.name, p.model, pos, yaw, out inst);
            if (g == null) return false;
            AddColliders(inst);
            GameObject armPrefab = FindModel(p.extra);
            if (armPrefab == null) { Debug.LogWarning("Missing model " + p.extra + ".obj"); return false; }
            GameObject arm = new GameObject("Arm");
            arm.transform.SetParent(g.transform, false);
            arm.transform.localPosition = new Vector3(0f, 0.95f, 0.40f);
            GameObject ai = (GameObject)PrefabUtility.InstantiatePrefab(armPrefab, arm.transform);
            ai.transform.localPosition = Vector3.zero;
            ai.transform.localRotation = Quaternion.identity;
            ai.transform.localScale = Vector3.one;
            FixMaterials(ai);
            SolidBox(ai);
            boomArms[p.name] = arm.transform;
            return true;
        }

        static bool BuildExitDoor(Transform holder, ExteriorLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            GameObject door = new GameObject(p.name);
            door.transform.SetParent(holder, false);
            door.transform.localPosition = pos;
            door.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            GameObject hinge = new GameObject("Hinge");
            hinge.transform.SetParent(door.transform, false);
            GameObject prefab = FindModel(p.model);
            if (prefab == null) { Debug.LogWarning("Missing model " + p.model + ".obj"); Object.DestroyImmediate(door); return false; }
            GameObject li = (GameObject)PrefabUtility.InstantiatePrefab(prefab, hinge.transform);
            li.transform.localPosition = Vector3.zero;
            li.transform.localRotation = Quaternion.identity;
            li.transform.localScale = Vector3.one;
            FixMaterials(li);
            SolidBox(li);
            BoxCollider zone = door.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(p.a / 2f, 1.2f, 0f);
            zone.size = new Vector3(p.a + 0.8f, 2.4f, 3.4f);
            ExteriorDoor d = door.AddComponent<ExteriorDoor>();
            d.hinge = hinge.transform;
            d.openAngle = 95f * xs;
            return true;
        }

        static void Wire()
        {
            if (terminal != null)
            {
                terminal.boardText = boardText != null ? boardText : terminal.boardText;
                if (finishBeacons.Count > 0) terminal.beacons = finishBeacons.ToArray();
                if (dropPoint != null) terminal.containerDropPoint = dropPoint;
                EditorUtility.SetDirty(terminal);
            }
            if (gate != null)
            {
                var arms = new List<Transform>();
                foreach (var kv in boomArms) arms.Add(kv.Value);
                gate.boomArms = arms.ToArray();
                EditorUtility.SetDirty(gate);
            }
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

        // ------------------------------------------------------------ materials (glass, glowing parts, chain-link cutout)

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
                    else if (key.Contains("chainlink")) { mats[i] = CutoutMaterial(m); changed = true; }
                    else if (key.Contains("glow") || key.Contains("scr_") || key.Contains("sign_exit")) { mats[i] = GlowMaterial(m); changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static string MaterialDir()
        {
            string dir = (packDir ?? "Assets/LLASO_Exterior") + "/Materials";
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
            string path = MaterialDir() + "/EX_Glass.mat";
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

        static Material CutoutMaterial(Material src)
        {
            string path = MaterialDir() + "/EX_ChainLink.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(src);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", src.mainTexture);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            if (!Urp && mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 1);
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material GlowMaterial(Material src)
        {
            string tex = src.mainTexture != null ? src.mainTexture.name : src.name;
            string path = MaterialDir() + "/EX_" + tex + ".mat";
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

        // ------------------------------------------------------------ scene lookups

        // Facility frame: the transform holding the facility mesh. sx = +1 for the normal LLASO_Facility.obj, -1 for the mirrored one.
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

        // Warehouse frame: the LLASO_WH_* parts of LLASO_Warehouse.obj. sx from the CTB side wall (file +X -> Unity -x when normal).
        static bool FindWarehouse(out Transform frame, out float sx)
        {
            frame = null;
            sx = 1f;
            MeshFilter[] all = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MeshFilter mf in all)
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.sharedMesh.name;
                if (n != "LLASO_WH_SideWall_CTB" && mf.gameObject.name != "LLASO_WH_SideWall_CTB") continue;
                frame = mf.transform;
                sx = mf.sharedMesh.bounds.center.x <= 0f ? 1f : -1f;
                return true;
            }
            foreach (MeshFilter mf in all)
            {
                string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                if (path.EndsWith("LLASO_Warehouse.obj")) { frame = mf.transform; sx = 1f; return true; }
                if (path.EndsWith("LLASO_Warehouse_MIRRORED.obj")) { frame = mf.transform; sx = -1f; return true; }
            }
            return false;
        }

        static bool RemoveOld(bool dispatch, bool yard)
        {
            GameObject root = GameObject.Find(RootName);
            if (root == null) return true;
            var targets = new List<GameObject>();
            if (dispatch && root.transform.Find("DispatchBay") != null) targets.Add(root.transform.Find("DispatchBay").gameObject);
            if (yard && root.transform.Find("TruckYard") != null) targets.Add(root.transform.Find("TruckYard").gameObject);
            if (targets.Count == 0) return true;
            if (!EditorUtility.DisplayDialog("Rebuild?", "Replace the previous " + (targets.Count == 2 ? "exterior" : targets[0].name) + " build?",
                    "Rebuild", "Cancel"))
                return false;
            foreach (GameObject t in targets) Undo.DestroyObjectImmediate(t);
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

        // ------------------------------------------------------------ trees on the new access road

        static readonly string[] TreeNames = { "Tree", "PineTree", "FirTree", "NorwaySpruce" };

        [MenuItem("LLASO/Exterior Tools/Hide Trees On The Truck Road")]
        static void HideTrees()
        {
            int n = CountTreesOnRoad(true);
            EditorUtility.DisplayDialog("Trees", n == 0 ? "No trees stand on the access road." :
                n + " tree(s) on the access road were hidden (not deleted). Use LLASO > Exterior Tools > Show Hidden Trees to bring them back.", "OK");
        }

        [MenuItem("LLASO/Exterior Tools/Show Hidden Trees")]
        static void ShowTrees()
        {
            GameObject root = GameObject.Find(RootName);
            ExteriorHiddenTrees list = root != null ? root.GetComponent<ExteriorHiddenTrees>() : null;
            if (list == null || list.hidden.Count == 0) { EditorUtility.DisplayDialog("Trees", "No trees were hidden by the exterior pack.", "OK"); return; }
            foreach (GameObject g in list.hidden)
                if (g != null) { Undo.RecordObject(g, "Show Trees"); g.SetActive(true); }
            Undo.RecordObject(list, "Show Trees");
            list.hidden.Clear();
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        static int CountTreesOnRoad(bool hide)
        {
            GameObject root = GameObject.Find(RootName);
            Transform yard = root != null ? root.transform.Find("TruckYard") : null;
            if (yard == null) return 0;
            Rect road = ExteriorLayout.RoadRect;
            int count = 0;
            ExteriorHiddenTrees list = null;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t.IsChildOf(root.transform)) continue;
                bool isTree = false;
                foreach (string n in TreeNames) if (t.name == n || t.name.StartsWith(n + " (")) { isTree = true; break; }
                if (!isTree || t.GetComponentInChildren<Renderer>() == null) continue;
                if (t.parent != null)
                {
                    bool parentTree = false;
                    foreach (string n in TreeNames) if (t.parent.name == n || t.parent.name.StartsWith(n + " (")) parentTree = true;
                    if (parentTree) continue;
                }
                Vector3 l = yard.InverseTransformPoint(t.position);
                if (!road.Contains(new Vector2(l.x, l.z))) continue;   // the road is symmetric, so mirroring doesn't matter
                count++;
                if (!hide) continue;
                if (list == null)
                {
                    list = root.GetComponent<ExteriorHiddenTrees>();
                    if (list == null) list = Undo.AddComponent<ExteriorHiddenTrees>(root);
                }
                Undo.RecordObject(list, "Hide Trees");
                list.hidden.Add(t.gameObject);
                Undo.RecordObject(t.gameObject, "Hide Trees");
                t.gameObject.SetActive(false);
            }
            if (hide && count > 0) EditorSceneManager.MarkSceneDirty(root.scene);
            return count;
        }
    }
}
#endif
