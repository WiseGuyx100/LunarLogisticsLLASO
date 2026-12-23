#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Lobby
{
    // Menu: LLASO > Build Lobby, Gallery And Hallway
    //
    // Builds everything in LobbyLayout, lined up with the LLASO facility in the open scene:
    //   LLASO_Lobby
    //     Elevator, Entrance, Lobby, MissionGallery, Hallway, Signs, Lights, Hidden
    //
    // The elevator: the facility model is one single mesh, so its old elevator can't move. The builder saves a copy of that
    // mesh without the old elevator (Generated folder of this pack), shows the copy instead and puts a working elevator in
    // the gap. The facility file and the original object stay as they are: only its renderer and collider are switched off.
    // LLASO > Lobby Tools switches back at any time, and everything can be undone with Ctrl+Z.
    //
    // Orientation: Unity's OBJ import negates X. The layout is stored for the normal LLASO_Facility.obj and is mirrored
    // automatically for the _MIRRORED file. Props are never mirrored, only pieces built into the room.
    public static class LobbyBuilder
    {
        public const string RootName = "LLASO_Lobby";
        const string CutawayName = "LLASO_ElevatorCutaway";
        const string ModelFolder = "/LLASO_Lobby/Models/";
        const string TextureFolder = "/Textures/";

        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> facilityMaterials = new Dictionary<string, Material>();
        static string packDir;

        [MenuItem("LLASO/Build Lobby, Gallery And Hallway")]
        static void Build()
        {
            modelCache.Clear();
            packDir = null;
            if (FindModel("ElevatorCab") == null)
            {
                EditorUtility.DisplayDialog("Models not found",
                    "The lobby models weren't found, so nothing was changed.\n\n" +
                    "Make sure the whole LLASO_Lobby folder is inside Assets and keeps its name.", "OK");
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
            Undo.SetCurrentGroupName("Build Lobby, Gallery And Hallway");
            if (old != null) Undo.DestroyObjectImmediate(old);
            RemoveCutaways();
            CollectFacilityMaterials(facility);

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Lobby");
            float xs = Align(root.transform, facility.Count > 0 ? facility[0].transform : null, sx);
            var holders = new Dictionary<string, Transform>();
            foreach (string g in LobbyLayout.Groups) holders[g] = Empty(root.transform, g, Vector3.zero, 0f).transform;

            int placed = 0;
            var missing = new SortedSet<string>();
            var parts = new Parts();
            foreach (LobbyLayout.Placement p in LobbyLayout.Placements)
            {
                Vector3 pos = new Vector3(xs * p.position.x, p.position.y, p.position.z);
                float yaw = xs > 0f ? p.rotY : -p.rotY;
                if (Place(holders[p.group], p, pos, yaw, xs, parts)) placed++;
                else missing.Add(p.model + ".obj");
            }
            WireElevator(holders["Elevator"], parts, xs);
            WireEntrance(holders["Entrance"], parts, xs);
            int cut = CutOldElevator(facility, sx);

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(root.scene);
            string note = missing.Count == 0 ? "" : " Not found: " + string.Join(", ", new List<string>(missing).ToArray()) + ".";
            Debug.Log("LLASO lobby, mission gallery, hallway and elevator built: " + placed + " objects." +
                      (cut > 0 ? " The old elevator (" + cut + " triangles) is left out of the facility copy in this scene; the facility file is unchanged." : "") + note);
            if (facility.Count > 0 && cut == 0)
                Debug.LogWarning("The old elevator wasn't found in the facility mesh, so the new one may stand inside it.");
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

        // ------------------------------------------------------------ one placement

        class Parts
        {
            public Transform cab, cable;
            public readonly Transform[] doors = new Transform[6];
            public readonly List<TMP_Text> displays = new List<TMP_Text>();
            public readonly List<Transform> leaves = new List<Transform>();
            public readonly List<float> leafDir = new List<float>();
        }

        static bool Place(Transform holder, LobbyLayout.Placement p, Vector3 pos, float yaw, float xs, Parts parts)
        {
            if (p.kind == "light")
            {
                Color c = p.extra == "cold" ? new Color(0.72f, 0.88f, 1f) : p.extra == "warm" ? new Color(1f, 0.88f, 0.7f)
                        : p.extra == "purple" ? new Color(0.72f, 0.45f, 1f) : new Color(1f, 0.98f, 0.94f);
                GameObject l = Empty(holder, p.name, pos, 0f);
                AddLight(l.transform, "Lamp", LightType.Spot, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), c, p.a, p.b, 130f);
                return true;
            }

            bool built = p.kind == "baked" || p.kind == "cab";
            GameObject inst;
            GameObject g = Spawn(holder, p.name, p.model, pos, built ? 0f : yaw, out inst);
            if (g == null) return false;
            if (built) g.transform.localScale = new Vector3(xs, 1f, 1f);
            if (p.col == "mesh") AddColliders(inst);
            else if (p.col == "box") SolidBox(inst);

            switch (p.kind)
            {
                case "cab": parts.cab = g.transform; Kinematic(g); break;
                case "cable": parts.cable = g.transform; break;
                case "liftdoor": parts.doors[(int)p.a * 3 + (int)p.b] = g.transform; break;
                case "leaf": parts.leaves.Add(g.transform); parts.leafDir.Add(p.a); Kinematic(g); break;
                case "display":
                    parts.displays.Add(Digits(g.transform, "Number", new Vector3(0f, 0f, 0.037f), new Vector2(0.40f, 0.38f), new Color(0.35f, 1f, 0.3f), "1"));
                    break;
                case "spin": g.AddComponent<SlowSpin>().degreesPerSecond = p.a * xs; break;
                case "flipbook": AddFilm(g, inst, p); break;
                case "scale":
                    MoonScale s = g.AddComponent<MoonScale>();
                    s.earth = Digits(g.transform, "Earth", new Vector3(0.224f, 1.407f, -0.531f), new Vector2(0.36f, 0.42f), Color.white, "0");
                    s.moon = Digits(g.transform, "Moon", new Vector3(-0.224f, 1.407f, -0.531f), new Vector2(0.36f, 0.42f), Color.white, "0");
                    break;
            }
            return true;
        }

        static TMP_Text Digits(Transform parent, string name, Vector3 pos, Vector2 size, Color color, string text)
        {
            TextMeshPro t = MakeText(parent, name, pos, Vector3.forward, Vector3.up, size);
            t.color = color;
            t.text = text;
            return t;
        }

        static void Kinematic(GameObject g)
        {
            Rigidbody rb = g.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        // Moving pictures: every frame is one texture of the pack, shown on the model's first screen material.
        static void AddFilm(GameObject g, GameObject inst, LobbyLayout.Placement p)
        {
            var frames = new List<Texture2D>();
            for (int i = 0; i < (int)p.a; i++)
            {
                Texture2D t = AssetDatabase.LoadAssetAtPath<Texture2D>(packDir + TextureFolder + "tex_" + p.text + "_" + i.ToString("00") + ".png");
                if (t != null) frames.Add(t);
            }
            Renderer r = inst.GetComponentInChildren<Renderer>();
            if (r == null || frames.Count == 0) return;
            FlipbookScreen f = g.AddComponent<FlipbookScreen>();
            f.target = r;
            f.frames = frames.ToArray();
            f.framesPerScene = frames.Count;
            f.frameTime = p.b;
            for (int i = 0; i < r.sharedMaterials.Length; i++)
                if (r.sharedMaterials[i] != null && r.sharedMaterials[i].mainTexture != null && r.sharedMaterials[i].mainTexture.name.Contains(p.text)) f.materialIndex = i;
        }

        // ------------------------------------------------------------ elevator and entrance

        static Bounds Mirrored(Vector3 lo, Vector3 hi, float xs)
        {
            Bounds b = new Bounds();
            b.SetMinMax(new Vector3(Mathf.Min(xs * lo.x, xs * hi.x), lo.y, lo.z), new Vector3(Mathf.Max(xs * lo.x, xs * hi.x), hi.y, hi.z));
            return b;
        }

        static void WireElevator(Transform holder, Parts parts, float xs)
        {
            if (parts.cab == null) return;
            RobotElevator e = holder.gameObject.AddComponent<RobotElevator>();
            e.cab = parts.cab;
            e.cable = parts.cable;
            e.doorPanels = parts.doors;
            e.displays = parts.displays.ToArray();
            e.floorHeight = LobbyLayout.FloorHeight;
            e.cabBounds = Mirrored(LobbyLayout.CabMin + Vector3.up * LobbyLayout.CabFloor, LobbyLayout.CabMax, xs);
            e.doorBounds = Mirrored(LobbyLayout.DoorMin, LobbyLayout.DoorMax, xs);
            e.doorBlocks = new BoxCollider[2];
            for (int f = 0; f < 2; f++)
            {
                BoxCollider b = Empty(holder, "DoorBlock_" + (f + 1), Vector3.up * f * LobbyLayout.FloorHeight, 0f).AddComponent<BoxCollider>();
                b.center = e.doorBounds.center;
                b.size = e.doorBounds.size;
                e.doorBlocks[f] = b;
            }
            // Robots are longer than the round collider they drive with. This invisible stop keeps their noses off the glass.
            Bounds cab = e.cabBounds;
            BoxCollider stop = Empty(parts.cab, "RobotStop", Vector3.zero, 0f).AddComponent<BoxCollider>();
            float depth = LobbyLayout.RobotStop - cab.min.z;
            stop.center = new Vector3(xs * cab.center.x, 0.5f, cab.min.z + depth * 0.5f);
            stop.size = new Vector3(cab.size.x, 0.9f, depth);
        }

        static void WireEntrance(Transform holder, Parts parts, float xs)
        {
            if (parts.leaves.Count == 0) return;
            SlidingEntrance e = holder.gameObject.AddComponent<SlidingEntrance>();
            e.leaves = parts.leaves.ToArray();
            e.slide = new Vector3[parts.leaves.Count];
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < e.leaves.Length; i++)
            {
                e.slide[i] = Vector3.forward * parts.leafDir[i] * 1.12f;
                mid += e.leaves[i].localPosition / e.leaves.Length;
            }
            e.center = mid + Vector3.up;
        }

        // ------------------------------------------------------------ the facility copy without the old elevator

        // Copies each facility mesh that reaches into the elevator, minus the triangles that lie completely inside the cut
        // boxes. Works for the usual single-mesh import and for a facility split into separate objects.
        static int CutOldElevator(List<MeshFilter> facility, float sx)
        {
            int cut = 0, n = 0;
            foreach (MeshFilter mf in facility)
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                int here;
                Mesh copy = Trimmed(mf.sharedMesh, sx, out here);
                if (here == 0) continue;
                cut += here;
                string dir = packDir + "/Generated";
                if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(packDir, "Generated");
                string path = dir + "/FacilityWithoutElevator_" + (++n) + ".asset";
                Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved == null) AssetDatabase.CreateAsset(copy, path);
                else
                {
                    EditorUtility.CopySerialized(copy, saved);              // same asset again, so nothing loses its reference
                    Object.DestroyImmediate(copy);
                    copy = saved;
                }

                GameObject g = new GameObject(CutawayName);
                Undo.RegisterCreatedObjectUndo(g, "Facility Copy");
                g.transform.SetParent(mf.transform, false);
                g.layer = mf.gameObject.layer;
                g.tag = mf.gameObject.tag;
                GameObjectUtility.SetStaticEditorFlags(g, GameObjectUtility.GetStaticEditorFlags(mf.gameObject));
                g.AddComponent<MeshFilter>().sharedMesh = copy;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = mr.shadowCastingMode;
                r.receiveShadows = mr.receiveShadows;
                r.lightProbeUsage = mr.lightProbeUsage;
                r.reflectionProbeUsage = mr.reflectionProbeUsage;
                r.renderingLayerMask = mr.renderingLayerMask;

                FacilityCutaway link = g.AddComponent<FacilityCutaway>();
                link.original = mr;
                var cols = new List<Collider>();
                foreach (MeshCollider mc in mf.GetComponents<MeshCollider>())
                {
                    if (!mc.enabled || mc.sharedMesh != mf.sharedMesh) continue;
                    MeshCollider c = g.AddComponent<MeshCollider>();
                    c.sharedMesh = copy;
                    c.sharedMaterial = mc.sharedMaterial;
                    cols.Add(mc);
                }
                link.originalColliders = cols.ToArray();
                Undo.RecordObject(mr, "Facility Copy");
                mr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
                foreach (Collider c in cols)
                {
                    Undo.RecordObject(c, "Facility Copy");
                    c.enabled = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);
                }
            }
            return cut;
        }

        // MeshUtility reads imported meshes whether or not Read/Write is ticked, so no import setting has to change.
        static Mesh Trimmed(Mesh source, float sx, out int removed)
        {
            removed = 0;
            using (Mesh.MeshDataArray array = MeshUtility.AcquireReadOnlyMeshData(source))
            {
                Mesh.MeshData d = array[0];
                var verts = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp);
                d.GetVertices(verts);
                Vector3[] v = verts.ToArray();
                verts.Dispose();

                byte[] inBox = new byte[v.Length];                         // bit n: this corner lies in cut box n
                for (int b = 0; b < LobbyLayout.CutMin.Length; b++)
                {
                    Bounds box = Mirrored(LobbyLayout.CutMin[b], LobbyLayout.CutMax[b], sx);
                    for (int i = 0; i < v.Length; i++) if (box.Contains(v[i])) inBox[i] |= (byte)(1 << b);
                }

                var subs = new List<int[]>();
                for (int s = 0; s < d.subMeshCount; s++)
                {
                    SubMeshDescriptor sub = d.GetSubMesh(s);
                    var all = new NativeArray<int>(sub.indexCount, Allocator.Temp);
                    d.GetIndices(all, s);
                    var keep = new List<int>(all.Length);
                    for (int i = 0; i + 2 < all.Length; i += 3)
                    {
                        if ((inBox[all[i]] & inBox[all[i + 1]] & inBox[all[i + 2]]) != 0) { removed++; continue; }
                        keep.Add(all[i]); keep.Add(all[i + 1]); keep.Add(all[i + 2]);
                    }
                    all.Dispose();
                    subs.Add(keep.ToArray());
                }
                if (removed == 0) return null;

                Mesh m = new Mesh { name = source.name + "_WithoutElevator", indexFormat = IndexFormat.UInt32 };
                m.vertices = v;
                if (d.HasVertexAttribute(VertexAttribute.Normal))
                {
                    var a = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp);
                    d.GetNormals(a);
                    m.normals = a.ToArray();
                    a.Dispose();
                }
                if (d.HasVertexAttribute(VertexAttribute.Tangent))
                {
                    var a = new NativeArray<Vector4>(d.vertexCount, Allocator.Temp);
                    d.GetTangents(a);
                    m.tangents = a.ToArray();
                    a.Dispose();
                }
                for (int ch = 0; ch < 2; ch++)
                {
                    if (!d.HasVertexAttribute(ch == 0 ? VertexAttribute.TexCoord0 : VertexAttribute.TexCoord1)) continue;
                    var a = new NativeArray<Vector2>(d.vertexCount, Allocator.Temp);
                    d.GetUVs(ch, a);
                    m.SetUVs(ch, a.ToArray());
                    a.Dispose();
                }
                m.subMeshCount = subs.Count;
                for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
                m.RecalculateBounds();
                return m;
            }
        }

        static FacilityCutaway[] Cutaways()
        {
            return Object.FindObjectsByType<FacilityCutaway>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        static void Show(FacilityCutaway c, bool copy)
        {
            if (c.original != null) Undo.RecordObject(c.original, "Switch Elevator");
            foreach (Collider k in c.originalColliders) if (k != null) Undo.RecordObject(k, "Switch Elevator");
            Undo.RecordObject(c.gameObject, "Switch Elevator");
            c.ShowCopy(copy);
            if (c.original != null) PrefabUtility.RecordPrefabInstancePropertyModifications(c.original);
            foreach (Collider k in c.originalColliders) if (k != null) PrefabUtility.RecordPrefabInstancePropertyModifications(k);
        }

        // Rebuilding starts from the original facility again.
        static void RemoveCutaways()
        {
            foreach (FacilityCutaway c in Cutaways())
            {
                Show(c, false);
                Undo.DestroyObjectImmediate(c.gameObject);
            }
        }

        [MenuItem("LLASO/Lobby Tools/Switch Between New And Old Elevator")]
        static void SwitchElevator()
        {
            GameObject root = FindRoot(RootName);
            Transform lift = root != null ? root.transform.Find("Elevator") : null;
            FacilityCutaway[] cuts = Cutaways();
            if (lift == null || cuts.Length == 0)
            {
                EditorUtility.DisplayDialog("Elevator", "Build the lobby first: LLASO > Build Lobby, Gallery And Hallway.", "OK");
                return;
            }
            bool useNew = !lift.gameObject.activeSelf;
            Undo.RecordObject(lift.gameObject, "Switch Elevator");
            lift.gameObject.SetActive(useNew);
            foreach (FacilityCutaway c in cuts) Show(c, useNew);
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        // ------------------------------------------------------------ props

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

        // ------------------------------------------------------------ materials (facility surfaces, glass, glowing parts)

        // The rebuilt floor edge and railing use the same materials as the facility around them.
        static void CollectFacilityMaterials(List<MeshFilter> facility)
        {
            facilityMaterials.Clear();
            foreach (MeshFilter mf in facility)
            {
                Renderer r = mf.GetComponent<Renderer>();
                if (r == null) continue;
                foreach (Material m in r.sharedMaterials)
                    foreach (string key in new[] { "fac_white", "fac_floor", "fac_darkblue", "fac_glass" })
                        if (m != null && m.name.ToLowerInvariant().Contains(key) && !facilityMaterials.ContainsKey(key)) facilityMaterials[key] = m;
            }
        }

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
                    Material same = null;
                    foreach (KeyValuePair<string, Material> f in facilityMaterials) if (key.Contains(f.Key)) same = f.Value;
                    if (same != null) mats[i] = same;
                    else if (key.Contains("glass")) mats[i] = GlassMaterial();
                    else if (key.Contains("glow") || key.Contains("scr_") || key.Contains("sign_") || key.Contains("room_")) mats[i] = GlowMaterial(m);
                    else continue;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static string MaterialDir()
        {
            string dir = (packDir ?? "Assets/LLASO_Lobby") + "/Materials";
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
            string path = MaterialDir() + "/LB_Glass.mat";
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
            string path = MaterialDir() + "/LB_" + tex + ".mat";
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
