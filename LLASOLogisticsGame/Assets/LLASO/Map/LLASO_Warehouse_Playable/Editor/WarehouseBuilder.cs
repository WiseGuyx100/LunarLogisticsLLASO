#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Warehouse
{
    // Menu: LLASO > Build Warehouse
    //
    // Builds the remade warehouse from WarehouseLayout, exactly where the old LLASO_Warehouse stands (same size, same doors):
    //   LLASO_Warehouse_Playable
    //     Building, ColdRoom, Lanes, MainBelt, RedLine, ColdLine, PackingLine, RedStore, ColdStore, CTBSupply, PackingArea,
    //     LoadingArea, InspectArea, CraneAndRails, Signs, Safety, Lights, RobotSpots, BeltPaths
    // The old warehouse is only switched off (never deleted), the facility isn't touched, and neither are DeliveryPoint
    // and InventoryManager. Everything can be undone with Ctrl+Z.
    //
    // Orientation: Unity's OBJ import negates X. The layout is stored for the normal LLASO_Warehouse.obj and is mirrored
    // automatically for the _MIRRORED file. Props are never mirrored, only the building itself.
    public static partial class WarehouseBuilder
    {
        public const string RootName = "LLASO_Warehouse_Playable";
        const string CopiesName = "RobotCopies";
        const string FloorBoxesName = "CargoBoxes";
        const string GolfMount = "GolfRailMount";
        const string ModelFolder = "/LLASO_Warehouse_Playable/Models/";

        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, GameObject> ctbCache = new Dictionary<string, GameObject>();
        static string packDir;

        [MenuItem("LLASO/Build Warehouse")]
        static void Build()
        {
            modelCache.Clear();
            ctbCache.Clear();
            packDir = null;

            Transform frame;
            float sx;
            bool found = FindWarehouse(out frame, out sx);
            if (!found && !EditorUtility.DisplayDialog("Old warehouse not found",
                    "LLASO_Warehouse isn't in the open scene, so the new one can't be lined up with it.\n\n" +
                    "Build it at the world origin instead?", "Build at the origin", "Cancel"))
                return;

            GameObject old = FindRoot(RootName);
            if (old != null)
            {
                if (!EditorUtility.DisplayDialog("Rebuild the warehouse?",
                        "This replaces " + RootName + ". Anything you added inside it (robot copies too) goes with it, " +
                        "so drag your own objects out first.", "Rebuild", "Cancel"))
                    return;
                Undo.DestroyObjectImmediate(old);
            }

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Warehouse");
            float xs = Align(root.transform, found ? frame : null, sx);

            var holders = new Dictionary<string, Transform>();
            foreach (string g in WarehouseLayout.Groups)
            {
                GameObject h = new GameObject(g);
                h.transform.SetParent(root.transform, false);
                holders[g] = h.transform;
            }

            int placed = 0;
            var missing = new SortedSet<string>();
            foreach (WarehouseLayout.Placement p in WarehouseLayout.Placements)
            {
                Vector3 pos = new Vector3(xs * p.position.x, p.position.y, p.position.z);
                float yaw = xs > 0f ? p.rotY : -p.rotY;
                if (Place(holders[p.group], p, pos, yaw, xs)) placed++;
                else missing.Add(p.model != "" ? p.model + ".obj" : p.extra + ".prefab");
            }

            if (placed == 0 || missing.Contains("LLASO_WH2_Walls.obj"))
            {
                Undo.DestroyObjectImmediate(root);
                EditorUtility.DisplayDialog("Models not found",
                    "The warehouse models weren't found, so nothing was changed.\n\n" +
                    "Make sure the whole LLASO_Warehouse_Playable folder is inside Assets and keeps its name.", "OK");
                return;
            }

            int glass = FixPackGlass();
            if (found) SetActive(OldRoot(frame), false);
            GameObject boxes = FindRoot(FloorBoxesName);
            if (boxes != null && boxes.activeSelf && EditorUtility.DisplayDialog("Boxes on the floor",
                    "The team's " + FloorBoxesName + " object still has its boxes spread over the old empty floor. " +
                    "Some of them now stand inside the new belts and racks.\n\n" +
                    "Switch them off for now? They are not deleted: LLASO > Warehouse Tools > Show or Hide Floor Boxes.",
                    "Switch them off", "Leave them"))
                SetActive(boxes, false);

            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            string note = missing.Count == 0 ? "" : " Not found: " + string.Join(", ", new List<string>(missing).ToArray()) + ".";
            Debug.Log("LLASO warehouse built: " + placed + " objects" +
                      (found ? ", lined up with LLASO_Warehouse" + (xs < 0f ? " (mirrored)" : "") + ". The old one is switched off, not deleted." : " at the world origin.") +
                      (glass > 0 ? " Fixed the glass in " + glass + " other LLASO pack(s)." : "") + note);
        }

        // Puts the root on the old warehouse's frame. Returns +1, or -1 when the layout has to be mirrored.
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

        // ------------------------------------------------------------ one placement

        static bool Place(Transform holder, WarehouseLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            switch (p.kind)
            {
                case "spot":
                case "point": Empty(holder, p.name, pos, yaw); return true;
                case "path": BuildPath(holder, p, xs); return true;
                case "ctb": return BuildCtb(holder, p, pos, yaw);
                case "crate": return BuildCrate(holder, p, pos, yaw, xs);
                case "label":
                {
                    GameObject l = Empty(holder, p.name, pos, yaw);
                    MakeText(l.transform, "Text", Vector3.zero, Vector3.forward, Vector3.up, new Vector2(p.a, p.b)).text = p.text;
                    return true;
                }
                case "light":
                {
                    GameObject l = Empty(holder, p.name, pos, 0f);
                    Color c = p.extra == "cold" ? new Color(0.72f, 0.9f, 1f) : new Color(1f, 0.97f, 0.9f);
                    AddLight(l.transform, "Lamp", LightType.Spot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), c, p.a, p.b, 120f);
                    return true;
                }
            }

            GameObject inst;
            bool baked = p.kind == "baked";
            GameObject g = Spawn(holder, p.name, p.model, pos, baked ? 0f : yaw, out inst);
            if (g == null) return false;
            if (baked) g.transform.localScale = new Vector3(xs, 1f, 1f);
            if (p.col == "mesh") AddColliders(inst);
            else if (p.col == "box") SolidBox(inst);

            if (p.kind == "rack") BuildSlots(g.transform);
            else if (p.kind == "board") BuildBoard(g.transform);
            if (p.name == GolfMount) g.SetActive(false);     // the beam only makes sense with Golf on it: PlaceRobots shows it
            return true;
        }

        static GameObject Empty(Transform parent, string name, Vector3 pos, float yaw)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return g;
        }

        // Empty objects on every shelf, 3 levels x 3 slots per rack: where a robot can put a supply down.
        static void BuildSlots(Transform rack)
        {
            Transform slots = Empty(rack, "Slots", Vector3.zero, 0f).transform;
            for (int l = 0; l < WarehouseLayout.RackLevels.Length; l++)
                for (int s = 0; s < WarehouseLayout.RackSlots.Length; s++)
                    Empty(slots, "Slot_L" + (l + 1) + "_" + (s + 1),
                          new Vector3(WarehouseLayout.RackSlots[s], WarehouseLayout.RackLevels[l], 0.05f), 0f);
        }

        // Four live-text columns on the big status board (Count_Ordered, Count_Inspected, Count_Stored, Count_Packed).
        static void BuildBoard(Transform board)
        {
            string[] names = { "Ordered", "Inspected", "Stored", "Packed" };
            for (int i = 0; i < names.Length; i++)
            {
                // the picture is 256 x 96 pixels on a 6.4 x 2.4 m board: 0.025 m per pixel, origin at the bottom centre
                float x = (3f + i * 63f + 30f - 128f) * 0.025f;
                float y = (96f - 59.5f) * 0.025f;
                MakeText(board, "Count_" + names[i], new Vector3(-x, y, 0.135f), Vector3.forward, Vector3.up, new Vector2(1.35f, 1.3f)).text = "0";
            }
        }

        static void BuildPath(Transform holder, WarehouseLayout.Placement p, float xs)
        {
            Transform path = Empty(holder, p.name, Vector3.zero, 0f).transform;
            string[] pts = p.text.Split(';');
            for (int i = 0; i < pts.Length; i++)
            {
                string[] v = pts[i].Split(',');
                Empty(path, "P" + i, new Vector3(xs * Num(v[0]), Num(v[1]), Num(v[2])), 0f);
            }
        }

        static float Num(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        // A display copy of one of the team's own CTB prefabs. The gameplay parts are taken off the copy,
        // so the manifest and the racks never count it. The prefab itself isn't changed.
        static bool BuildCtb(Transform holder, WarehouseLayout.Placement p, Vector3 pos, float yaw)
        {
            GameObject prefab = FindCtb(p.extra);
            if (prefab == null) return false;
            GameObject g = Empty(holder, p.name, pos, yaw);
            GameObject c = Object.Instantiate(prefab, g.transform);
            c.name = p.extra;
            c.transform.localPosition = Vector3.zero;
            c.transform.localRotation = Quaternion.identity;
            foreach (MonoBehaviour mb in c.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null && mb.GetType().Name == "ItemInfo") Object.DestroyImmediate(mb);
            foreach (Rigidbody rb in c.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            return true;
        }

        static GameObject FindCtb(string id)
        {
            GameObject go;
            if (ctbCache.TryGetValue(id, out go)) return go;
            go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CargoBoxes/" + id + ".prefab");
            if (go == null)
                foreach (string guid in AssetDatabase.FindAssets(id + " t:Prefab"))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                    if (path.EndsWith("/CargoBoxes/" + id + ".prefab")) { go = AssetDatabase.LoadAssetAtPath<GameObject>(path); break; }
                }
            ctbCache[id] = go;
            return go;
        }

        // ------------------------------------------------------------ the 6.0 CTB and the flat 2.0 CTB

        static readonly Vector3 SixSize = new Vector3(0.897f, 0.533f, 0.819f);
        static readonly Vector3 FlatSize = new Vector3(0.850f, 0.248f, 0.502f);
        const float SixSeam = 0.408f;                   // where the open crate ends and its lid starts
        const float InsideMiddle = 0.012f + 0.251f;     // middle of a 1.0 CTB standing on the crate's floor

        static bool BuildCrate(Transform holder, WarehouseLayout.Placement p, Vector3 pos, float yaw, float xs)
        {
            GameObject prefab = CratePrefab(p.extra);
            if (prefab == null) return false;
            GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            g.name = p.name;
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Rigidbody rb = g.GetComponent<Rigidbody>();
            if (rb != null) rb.isKinematic = true;       // on display: it stays where it is
            Material rim = TeamMaterial(p.text);
            if (rim != null)
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                    if (r.name == "Rim") r.sharedMaterial = rim;
            Transform lid = g.transform.Find("Lid");
            if (lid != null && p.a != 0f) lid.localPosition = new Vector3(xs * p.a, 0.002f, 0f);
            return true;
        }

        // Makes the prefab once, in the pack's own Prefabs folder. The team's CargoBoxes folder isn't changed.
        static GameObject CratePrefab(string name)
        {
            GameObject bodyModel = FindModel(name == "CTB_6U_Open" ? "CTB_6U_Open_Crate_Body" : name + "_Body");
            if (bodyModel == null || packDir == null) return null;
            string path = packDir + "/Prefabs/" + name + ".prefab";
            GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (saved != null) return saved;
            if (!AssetDatabase.IsValidFolder(packDir + "/Prefabs")) AssetDatabase.CreateFolder(packDir, "Prefabs");

            GameObject go = new GameObject(name);
            bool ok;
            float mass;
            if (name == "CTB_6U_Open")
            {
                ok = AddPart(go.transform, "CTB_6U_Open_Crate_Body", "Body") & AddPart(go.transform, "CTB_6U_Open_Crate_Rim", "Rim");
                GameObject lid = new GameObject("Lid");
                lid.transform.SetParent(go.transform, false);
                lid.transform.localPosition = new Vector3(0f, SixSeam, 0f);
                ok &= AddPart(lid.transform, "CTB_6U_Open_Lid_Body", "Body") & AddPart(lid.transform, "CTB_6U_Open_Lid_Rim", "Rim");
                float h = SixSize.y - SixSeam;
                Box(lid, new Vector3(0f, h - 0.006f, 0f), new Vector3(SixSize.x, 0.012f, SixSize.z));
                // floor and four walls, so things can really be put inside
                float wx = (SixSize.x - 0.856f) / 2f, wz = (SixSize.z - 0.750f) / 2f;
                Box(go, new Vector3(0f, 0.006f, 0f), new Vector3(SixSize.x, 0.012f, SixSize.z));
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(go, new Vector3(s * (SixSize.x - wx) / 2f, SixSeam / 2f, 0f), new Vector3(wx, SixSeam, SixSize.z));
                    Box(go, new Vector3(0f, SixSeam / 2f, s * (SixSize.z - wz) / 2f), new Vector3(SixSize.x, SixSeam, wz));
                }
                AddFits(go.transform);
                mass = 113.7f;
            }
            else
            {
                ok = AddPart(go.transform, name + "_Body", "Body") & AddPart(go.transform, name + "_Rim", "Rim");
                Box(go, Vector3.zero, name == "CTB_6U" ? SixSize : FlatSize);
                mass = name == "CTB_6U" ? 113.7f : 31f;  // full weights from the CTB table in RackBuilder
            }
            if (ok)
            {
                go.AddComponent<Rigidbody>().mass = mass;
                saved = PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            Object.DestroyImmediate(go);
            return saved;
        }

        // Empty objects showing where smaller CTBs go inside the 6.0. Put a CTB on one at local zero and it fits.
        static void AddFits(Transform crate)
        {
            Transform one = Empty(crate, "Fit_6x1U", Vector3.zero, 0f).transform;
            Transform two = Empty(crate, "Fit_3x2U_Flat", Vector3.zero, 0f).transform;
            Transform three = Empty(crate, "Fit_2x3U", Vector3.zero, 0f).transform;
            // a team 1.0 CTB is 0.502 x 0.248 x 0.425: stood on its end it takes 0.425 x 0.248 of floor
            Quaternion onEnd = Quaternion.LookRotation(Vector3.right, Vector3.forward);
            Quaternion onSide = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            for (int z = 0; z < 3; z++)
            {
                for (int x = 0; x < 2; x++)
                    Empty(one, "Slot_" + (z * 2 + x + 1), new Vector3((x * 2 - 1) * 0.2135f, InsideMiddle, (z - 1) * 0.2485f), 0f).transform.localRotation = onEnd;
                Empty(two, "Slot_" + (z + 1), new Vector3(0f, InsideMiddle, (z - 1) * 0.2485f), 0f).transform.localRotation = onSide;
            }
            for (int x = 0; x < 2; x++)
                Empty(three, "Slot_" + (x + 1), new Vector3((x * 2 - 1) * 0.2135f, InsideMiddle, 0f), 90f);
        }

        static bool AddPart(Transform parent, string model, string name)
        {
            GameObject source = FindModel(model);
            MeshFilter mf = source != null ? source.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null) { Debug.LogWarning("Missing model " + model + ".obj"); return false; }
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            Material mat = TeamMaterial(name == "Rim" ? "Rim_CREW" : "CargoBody");
            g.AddComponent<MeshRenderer>().sharedMaterial = mat != null ? mat : source.GetComponentInChildren<Renderer>().sharedMaterial;
            return true;
        }

        static void Box(GameObject g, Vector3 center, Vector3 size)
        {
            BoxCollider b = g.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
        }

        // CargoBody and Rim_* are the materials the team's CTBs already use.
        static Material TeamMaterial(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Material"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (path.EndsWith("/CargoBoxes/Materials/" + name + ".mat")) return AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            return null;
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
            t.fontSizeMax = 8f;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.richText = true;
            t.color = Color.white;
            t.text = "";
            return t;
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

        // ------------------------------------------------------------ materials (glass, glowing parts)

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
                    else if (key.Contains("glow") || key.Contains("scr_") || key.Contains("sign_exit")) { mats[i] = GlowMaterial(m); changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static string MaterialDir()
        {
            string dir = (packDir ?? "Assets/LLASO_Warehouse_Playable") + "/Materials";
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
            string path = MaterialDir() + "/WH_Glass.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) { OneSided(mat); return mat; }
            mat = new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard"));
            Color c = new Color(0.62f, 0.85f, 0.97f, 0.25f);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.9f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.9f);
            if (Urp)
            {
                mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_Cull", 2);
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

        // Glass panes are thin boxes. Drawing their back faces too makes the two sides fight each other (flicker, wrong order).
        static bool OneSided(Material glass)
        {
            if (!glass.HasProperty("_Cull") || Mathf.Approximately(glass.GetFloat("_Cull"), 2f)) return false;
            glass.SetFloat("_Cull", 2f);
            glass.doubleSidedGI = false;
            EditorUtility.SetDirty(glass);
            return true;
        }

        // The same fix for the glass in the other LLASO packs (exit door, office, open area). Only their own *_Glass materials.
        static int FixPackGlass()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("Glass t:Material"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                foreach (string own in PackGlass)
                {
                    if (!path.EndsWith(own)) continue;
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m != null && OneSided(m)) n++;
                }
            }
            if (n > 0) AssetDatabase.SaveAssets();
            return n;
        }

        static readonly string[] PackGlass =
        {
            "/LLASO_Exterior/Materials/EX_Glass.mat", "/LLASO_OpenArea/Materials/OA_Glass.mat", "/LLASO_Office/Materials/Office_Glass.mat",
        };

        static Material GlowMaterial(Material src)
        {
            string tex = src.mainTexture != null ? src.mainTexture.name : src.name;
            string path = MaterialDir() + "/WH_" + tex + ".mat";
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

        // The object to switch on and off: the top of the old LLASO_Warehouse model.
        static GameObject OldRoot(Transform frame)
        {
            Transform t = frame;
            while (t.parent != null && t.parent.name.StartsWith("LLASO_Warehouse")) t = t.parent;
            return t.gameObject;
        }

        // Finds a top-level scene object by name, also when it is switched off.
        static GameObject FindRoot(string name)
        {
            foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (g.name == name) return g;
            return null;
        }

        static void SetActive(GameObject g, bool on)
        {
            Undo.RecordObject(g, on ? "Show " + g.name : "Hide " + g.name);
            g.SetActive(on);
            EditorSceneManager.MarkSceneDirty(g.scene);
        }

        // ------------------------------------------------------------ LLASO > Warehouse Tools

        [MenuItem("LLASO/Warehouse Tools/Switch Between Old And New Warehouse")]
        static void SwapWarehouses()
        {
            Transform frame;
            float sx;
            GameObject now = FindRoot(RootName);
            if (now == null || !FindWarehouse(out frame, out sx))
            {
                EditorUtility.DisplayDialog("Warehouse", "Both the old LLASO_Warehouse and the new " + RootName + " have to be in the scene.", "OK");
                return;
            }
            bool showOld = now.activeSelf;
            SetActive(now, !showOld);
            SetActive(OldRoot(frame), showOld);
        }

        [MenuItem("LLASO/Warehouse Tools/Show Or Hide Floor Boxes")]
        static void ToggleFloorBoxes()
        {
            GameObject boxes = FindRoot(FloorBoxesName);
            if (boxes == null) { EditorUtility.DisplayDialog("Floor boxes", "There is no " + FloorBoxesName + " object in this scene.", "OK"); return; }
            SetActive(boxes, !boxes.activeSelf);
        }

        [MenuItem("LLASO/Warehouse Tools/Put Copies Of The Robots On Their Spots")]
        static void PlaceRobots()
        {
            GameObject root = FindRoot(RootName);
            if (root == null) { EditorUtility.DisplayDialog("Robots", "Build the warehouse first: LLASO > Build Warehouse.", "OK"); return; }

            Transform before = root.transform.Find(CopiesName);
            if (before != null)
            {
                if (!EditorUtility.DisplayDialog("Robots", "Replace the robot copies that are already there?", "Replace", "Cancel")) return;
                Undo.DestroyObjectImmediate(before.gameObject);
            }
            GameObject holder = new GameObject(CopiesName);
            Undo.RegisterCreatedObjectUndo(holder, "Place Robot Copies");
            holder.transform.SetParent(root.transform, false);

            var done = new List<string>();
            var notFound = new List<string>();
            Transform spots = root.transform.Find("RobotSpots");
            foreach (WarehouseLayout.Placement p in WarehouseLayout.Placements)
            {
                if (p.kind != "spot") continue;
                Transform spot = spots != null ? spots.Find(p.name) : null;
                if (spot == null) continue;
                GameObject robot = null;
                foreach (string n in p.extra.Split(';'))
                    if (robot == null) robot = FindRoot(n);
                if (robot == null) { notFound.Add(p.extra.Replace(";", " or ")); continue; }

                GameObject copy = Object.Instantiate(robot);
                copy.name = robot.name + "_Warehouse";
                Quaternion upright = Quaternion.Inverse(Quaternion.Euler(0f, robot.transform.eulerAngles.y, 0f)) * robot.transform.rotation;
                copy.transform.position = spot.position;
                copy.transform.rotation = spot.rotation * upright;
                copy.transform.SetParent(holder.transform, true);     // keeps the size the robot has in the hangar
                done.Add(robot.name);
                Transform beam = p.extra == "Golf" ? root.transform.Find("CraneAndRails/" + GolfMount) : null;
                if (beam != null) SetActive(beam.gameObject, true);
            }
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorUtility.DisplayDialog("Robots",
                (done.Count > 0 ? "Copied: " + string.Join(", ", done.ToArray()) + ". The originals in the hangar weren't moved." : "Nothing was copied.") +
                (notFound.Count > 0 ? "\n\nNot found at the top level of the scene: " + string.Join(", ", notFound.ToArray()) + "." : ""), "OK");
        }
    }
}
#endif
