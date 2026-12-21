#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Office
{
    // Menu: LLASO > Build Office
    //
    // Furnishes the level 2 Executive Office (the player spawn) from OfficeLayout:
    //   LLASO_Office
    //     Desk, MeetingNook, WorkTable, CoffeeStation, Lounge, Walls, Screens, Safety, Door, Lighting, HVAC, Blinds
    // The facility is not modified. Nothing of the team's is deleted or moved:
    //   * the working desk computer (the "Monitor" with ComputerScreen) is found and the horseshoe desk is built
    //     under it, so its E interaction keeps working;
    //   * if OfficeChairR6 / DeskLampR6 are already at the desk, this pack's desk chair / lamp are added switched off.
    public static class OfficeBuilder
    {
        public const string RootName = "LLASO_Office";
        const string ModelFolder = "/LLASO_Office/Models/";
        static string packDir;
        static readonly Dictionary<string, GameObject> modelCache = new Dictionary<string, GameObject>();

        [MenuItem("LLASO/Build Office")]
        public static void Build()
        {
            modelCache.Clear();
            packDir = null;
            Transform frame;
            float sx;
            bool found = FindFacility(out frame, out sx);
            if (!found && !EditorUtility.DisplayDialog("Facility not found",
                    "LLASO_Facility isn't in the open scene, so the office can't be located.\n\n" +
                    "Build at the default position (normal LLASO_Facility.obj at the world origin)?", "Build anyway", "Cancel"))
                return;
            if (FindModel("HorseshoeDesk") == null)
            {
                EditorUtility.DisplayDialog("Models missing", "Couldn't find LLASO_Office/Models. Put the LLASO_Office folder inside Assets.", "OK");
                return;
            }
            if (!RemoveOld()) return;

            // ---- room frame ----
            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Office");
            Vector3 originLocal = new Vector3(sx * -OfficeLayout.ObjDoorWallX, OfficeLayout.ObjFloorY, OfficeLayout.ObjSouthZ);
            Vector3 up = found ? frame.TransformVector(Vector3.up) : Vector3.up;
            Vector3 north = found ? frame.TransformVector(Vector3.forward) : Vector3.forward;
            root.transform.position = found ? frame.TransformPoint(originLocal) : originLocal;
            root.transform.rotation = Quaternion.LookRotation(north.normalized, up.normalized);
            root.transform.localScale = Vector3.one * up.magnitude;
            Vector3 worldRoomX = found ? frame.TransformVector(new Vector3(sx, 0f, 0f)) : new Vector3(sx, 0f, 0f);
            float xDir = Vector3.Dot(root.transform.right, worldRoomX) >= 0f ? 1f : -1f;

            // ---- the team's things already in the office ----
            Vector3 deskShift = Vector3.zero;
            string monitorNote = "the desk computer wasn't found, so the desk is at its measured spot";
            Component monitor = FindNear(root.transform, xDir, "ComputerScreen", OfficeLayout.ExpectedMonitor, 1.5f, true);
            if (monitor != null)
            {
                Vector3 m = RoomPoint(root.transform, xDir, monitor.transform.position);
                deskShift = new Vector3(m.x - OfficeLayout.ExpectedMonitor.x, 0f, m.z - OfficeLayout.ExpectedMonitor.z);
                monitorNote = "desk built under the existing computer \"" + monitor.gameObject.name + "\"";
                Renderer mr = monitor.GetComponentInChildren<Renderer>();
                if (mr != null)
                {
                    float baseY = RoomPoint(root.transform, xDir, mr.bounds.min).y;
                    if (Mathf.Abs(baseY - OfficeLayout.DeskTop) > 0.03f)
                        Debug.LogWarning("[LLASO Office] The desk computer's base is at " + baseY.ToString("0.00") +
                                         " m above the floor; the desk top is " + OfficeLayout.DeskTop.ToString("0.00") +
                                         " m. Move the monitor so it sits on the desk.");
                }
            }
            Vector3 deskChairSpot = PlacementPos("DeskChair") + deskShift;
            bool teamChair = FindNear(root.transform, xDir, "OfficeChairR6", deskChairSpot, 1.5f, false) != null;
            bool teamLamp = FindNear(root.transform, xDir, "DeskLampR6", PlacementPos("HorseshoeDesk") + deskShift, 2.0f, false) != null;

            var groups = new Dictionary<string, Transform>();
            var made = new Dictionary<string, GameObject>();
            int placed = 0, missing = 0;
            foreach (OfficeLayout.Placement p in OfficeLayout.Placements)
            {
                GameObject prefab = FindModel(p.model);
                if (prefab == null) { missing++; Debug.LogWarning("[LLASO Office] Missing model " + p.model + ".obj"); continue; }
                Transform parent = Group(root.transform, groups, p.group);
                Vector3 pos = p.position + (p.group == "Desk" ? deskShift : Vector3.zero);
                GameObject g = Place(parent, p.name, prefab, pos, p.rotY, xDir);
                if (xDir < 0f && (p.model == "LedCove" || p.model == "SecurityDoorHeader"))
                    g.transform.localScale = new Vector3(-1f, 1f, 1f);   // these two meshes are drawn in room coordinates
                if (p.collide) AddColliders(g, IsSmall(p.name));
                made[p.name] = g;
                placed++;
            }

            // ---- interactive pieces ----
            SetupRedButton(made);
            SecurityDoor door = BuildDoor(Group(root.transform, groups, "Door"), xDir);
            foreach (string reader in new[] { "BadgeReader_Inside", "BadgeReader_Corridor" })
                if (made.ContainsKey(reader)) made[reader].AddComponent<BadgeReader>().door = door;
            OfficeLights lights = BuildLights(Group(root.transform, groups, "Lighting"), xDir, deskShift, made, teamLamp);
            if (made.ContainsKey("LightSwitch")) made["LightSwitch"].AddComponent<OfficeLightSwitch>().lights = lights;
            SetupClock(made, "Clock_Earth", OfficeClock.Kind.Earth, new Color(0.17f, 0.73f, 0.87f));
            SetupClock(made, "Clock_Lunar", OfficeClock.Kind.Lunar, new Color(0.04f, 0.84f, 0f));
            SetupScreen(made, "NewsTV", "tex_scr_news_", OfficeLayout.NewsFrames, 3, 0.45f, 6f);
            SetupScreen(made, "WeatherPanel", "tex_scr_weather_", OfficeLayout.WeatherPages, 1, 1f, 7f);
            SetupTicker(made);
            BuildBlinds(Group(root.transform, groups, "Blinds"), xDir);
            if (teamChair && made.ContainsKey("DeskChair")) made["DeskChair"].SetActive(false);
            if (teamLamp && made.ContainsKey("DeskLamp")) made["DeskLamp"].SetActive(false);
            root.AddComponent<OfficeInteractor>();
            ConvertMaterials(root);

            Selection.activeGameObject = root;
            string where = !found ? "the default position (facility not found)"
                : (xDir > 0f ? "the facility (normal orientation)" : "the facility (mirrored orientation)");
            Debug.Log("[LLASO Office] Built in " + where + ": " + placed + " objects, " + missing + " missing; " + monitorNote +
                      (teamChair ? "; the existing OfficeChairR6 is kept (this pack's DeskChair is switched off)" : "") +
                      (teamLamp ? "; the existing DeskLampR6 is kept (this pack's DeskLamp is switched off)" : "") + ".");
        }

        // ------------------------------------------------------------ placement helpers

        static Vector3 PlacementPos(string name)
        {
            foreach (OfficeLayout.Placement p in OfficeLayout.Placements) if (p.name == name) return p.position;
            return Vector3.zero;
        }

        static Transform Group(Transform root, Dictionary<string, Transform> groups, string name)
        {
            Transform t;
            if (groups.TryGetValue(name, out t)) return t;
            GameObject g = new GameObject(name);
            g.transform.SetParent(root, false);
            groups[name] = g.transform;
            return g.transform;
        }

        static GameObject Place(Transform parent, string name, GameObject prefab, Vector3 roomPos, float rotY, float xDir)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(xDir * roomPos.x, roomPos.y, roomPos.z);
            g.transform.localRotation = Quaternion.Euler(0f, xDir > 0f ? rotY : -rotY, 0f);
            GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g.transform);
            m.transform.localPosition = Vector3.zero;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localScale = Vector3.one;
            return g;
        }

        static bool IsSmall(string name)
        {
            return name.StartsWith("BadgeReader") || name == "LightSwitch";
        }

        static void AddColliders(GameObject g, bool box)
        {
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                if (box)
                {
                    BoxCollider bc = g.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size + new Vector3(0.02f, 0.02f, 0.02f);
                    continue;
                }
                MeshCollider mc = mf.GetComponent<MeshCollider>();
                if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        static Vector3 RoomPoint(Transform root, float xDir, Vector3 world)
        {
            Vector3 l = root.InverseTransformPoint(world);
            return new Vector3(l.x * xDir, l.y, l.z);
        }

        // Finds a component (by type name) or a GameObject (by name prefix) outside LLASO_Office near a room-frame spot.
        static Component FindNear(Transform root, float xDir, string name, Vector3 roomSpot, float radius, bool byType)
        {
            Component best = null;
            float bestD = radius;
            if (byType)
            {
                foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (mb == null || mb.GetType().Name != name || mb.transform.IsChildOf(root)) continue;
                    Vector3 r = RoomPoint(root, xDir, mb.transform.position);
                    float d = Vector2.Distance(new Vector2(r.x, r.z), new Vector2(roomSpot.x, roomSpot.z));
                    if (d < bestD) { bestD = d; best = mb; }
                }
                return best;
            }
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith(name) || t.IsChildOf(root)) continue;
                Vector3 r = RoomPoint(root, xDir, t.position);
                float d = Vector2.Distance(new Vector2(r.x, r.z), new Vector2(roomSpot.x, roomSpot.z));
                if (d < bestD && Mathf.Abs(r.y) < 3f) { bestD = d; best = t; }
            }
            return best;
        }

        // ------------------------------------------------------------ interactive pieces

        static void SetupRedButton(Dictionary<string, GameObject> made)
        {
            GameObject b;
            if (!made.TryGetValue("RedButton", out b)) return;
            GameObject capPrefab = FindModel("RedButtonCap");
            Transform cap = null;
            if (capPrefab != null)
            {
                GameObject c = (GameObject)PrefabUtility.InstantiatePrefab(capPrefab, b.transform);
                c.name = "Cap";
                c.transform.localPosition = new Vector3(0f, 0.062f, 0f);
                c.transform.localRotation = Quaternion.identity;
                cap = c.transform;
            }
            BoxCollider bc = b.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.055f, 0f);
            bc.size = new Vector3(0.19f, 0.11f, 0.19f);
            b.AddComponent<RobotHaltButton>().cap = cap;
        }

        static SecurityDoor BuildDoor(Transform parent, float xDir)
        {
            GameObject leafPrefab = FindModel("SecurityDoorLeaf");
            GameObject d = new GameObject("SecurityDoor");
            d.transform.SetParent(parent, false);
            float midZ = (OfficeLayout.DoorLo + OfficeLayout.DoorHi) * 0.5f;
            BoxCollider zone = d.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(-xDir * OfficeLayout.WallThickness * 0.5f, OfficeLayout.DoorHeight * 0.5f, midZ);
            zone.size = new Vector3(2.4f, OfficeLayout.DoorHeight + 0.2f, OfficeLayout.DoorHi - OfficeLayout.DoorLo + 0.4f);
            SecurityDoor door = d.AddComponent<SecurityDoor>();
            if (leafPrefab == null) return door;
            GameObject leaf = Place(d.transform, "Leaf", leafPrefab, new Vector3(0.03f, 0f, midZ), 90f, xDir);
            MeshFilter mf = leaf.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                BoxCollider solid = mf.gameObject.AddComponent<BoxCollider>();
                solid.center = mf.sharedMesh.bounds.center;
                solid.size = mf.sharedMesh.bounds.size;
            }
            door.leaf = leaf.transform;
            door.closedLocal = leaf.transform.localPosition;
            door.openLocal = leaf.transform.localPosition + new Vector3(0f, 0f, -OfficeLayout.DoorSlide);
            return door;
        }

        static OfficeLights BuildLights(Transform parent, float xDir, Vector3 deskShift, Dictionary<string, GameObject> made, bool teamLamp)
        {
            var down = new List<Light>();
            var wash = new List<Light>();
            var fill = new List<Light>();
            foreach (OfficeLayout.LightSpec s in OfficeLayout.Lights)
            {
                Vector3 p = s.position + (s.name.EndsWith("Desk") ? deskShift : Vector3.zero);
                GameObject go = new GameObject(s.name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(xDir * p.x, p.y, p.z);
                go.transform.localRotation = s.type == LightType.Spot ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
                Light l = go.AddComponent<Light>();
                l.type = s.type;
                l.color = s.color;
                l.intensity = s.intensity;
                l.range = s.range;
                if (s.type == LightType.Spot) l.spotAngle = s.spotAngle;
                l.shadows = LightShadows.None;
                (s.type == LightType.Spot ? down : s.name.StartsWith("Fill") ? fill : wash).Add(l);
            }
            GameObject lamp;
            if (made.TryGetValue("DeskLamp", out lamp))
            {
                GameObject go = new GameObject("LampLight");
                go.transform.SetParent(lamp.transform, false);
                go.transform.localPosition = OfficeLayout.DeskLampLight;
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.88f, 0.7f);
                l.intensity = 1.6f;
                l.range = 2.5f;
                l.spotAngle = 80f;
                l.shadows = LightShadows.None;
            }
            OfficeLights ol = parent.gameObject.AddComponent<OfficeLights>();
            ol.downlights = down.ToArray();
            ol.ledWash = wash.ToArray();
            ol.fill = fill.ToArray();
            ol.roomMin = Vector3.zero;
            ol.roomMax = new Vector3(xDir * OfficeLayout.Size.x, OfficeLayout.Size.y, OfficeLayout.Size.z);
            return ol;
        }

        static TextMeshPro Text(Transform parent, Vector3 localPos, float w, float h, Color col, TextAlignmentOptions align)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // TMP reads from its -Z side; panels face +Z
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.05f;
            t.fontSizeMax = 10f;
            t.alignment = align;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.color = col;
            return t;
        }

        static void SetupClock(Dictionary<string, GameObject> made, string name, OfficeClock.Kind kind, Color col)
        {
            GameObject g;
            if (!made.TryGetValue(name, out g)) return;
            TextMeshPro t = Text(g.transform, new Vector3(0f, -0.045f, 0.056f), 0.64f, 0.26f, col, TextAlignmentOptions.Center);
            t.text = kind == OfficeClock.Kind.Earth ? "12:00:00" : "12:00 LST";
            OfficeClock c = g.AddComponent<OfficeClock>();
            c.kind = kind;
            c.label = t;
        }

        static void SetupScreen(Dictionary<string, GameObject> made, string name, string prefix, int count, int perScene, float frameTime, float sceneTime)
        {
            GameObject g;
            if (!made.TryGetValue(name, out g)) return;
            Renderer r = g.GetComponentInChildren<Renderer>();
            if (r == null) return;
            var frames = new List<Texture2D>();
            for (int i = 0; i < count; i++)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(packDir + "/Textures/" + prefix + i.ToString("00") + ".png");
                if (tex != null) frames.Add(tex);
            }
            int slot = 0;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].mainTexture != null && mats[i].mainTexture.name.StartsWith(prefix)) slot = i;
            FlipbookScreen fb = g.AddComponent<FlipbookScreen>();
            fb.target = r;
            fb.materialIndex = slot;
            fb.frames = frames.ToArray();
            fb.framesPerScene = perScene;
            fb.frameTime = frameTime;
            fb.sceneTime = sceneTime;
        }

        static void SetupTicker(Dictionary<string, GameObject> made)
        {
            GameObject g;
            if (!made.TryGetValue("NewsTV", out g)) return;
            // bottom band of the 1.6 x 0.9 screen (front at z = 0.062)
            TextMeshPro t = Text(g.transform, new Vector3(0f, -0.40f, 0.066f), 1.54f, 0.08f, Color.white, TextAlignmentOptions.MidlineLeft);
            t.fontSizeMax = 1.2f;
            t.text = "<mspace=0.6em>LUNAR NEWS NETWORK  +++  LIVE</mspace>";
            g.AddComponent<NewsTicker>().label = t;
        }

        static void BuildBlinds(Transform parent, float xDir)
        {
            Material mat = BlindMaterial();
            foreach (OfficeLayout.WindowSpec w in OfficeLayout.Windows)
            {
                GameObject b = new GameObject(w.name);
                b.transform.SetParent(parent, false);
                float mid = (w.lo + w.hi) * 0.5f;
                float inset = w.recess * 0.45f;   // inside the window reveal, in front of the glass
                Vector3 pos = w.exteriorWall ? new Vector3(OfficeLayout.Size.x + inset, w.y1, mid) : new Vector3(mid, w.y1, -inset);
                float rot = w.exteriorWall ? 270f : 0f;
                b.transform.localPosition = new Vector3(xDir * pos.x, pos.y, pos.z);
                b.transform.localRotation = Quaternion.Euler(0f, xDir > 0f ? rot : -rot, 0f);
                b.AddComponent<MeshFilter>();
                b.AddComponent<MeshRenderer>().sharedMaterial = mat;
                WindowBlind wb = b.AddComponent<WindowBlind>();
                wb.width = w.hi - w.lo - 0.04f;
                wb.drop = w.y1 - w.y0;
                BoxCollider bc = b.AddComponent<BoxCollider>();   // sized by the blind at runtime
                bc.center = new Vector3(0f, -wb.drop / 2f, 0f);
                bc.size = new Vector3(wb.width, wb.drop, 0.08f);
            }
        }

        // ------------------------------------------------------------ materials

        static void ConvertMaterials(GameObject root)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<WindowBlind>() != null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    string key = (m.name + " " + (m.mainTexture != null ? m.mainTexture.name : "")).ToLowerInvariant();
                    if (key.Contains("tex_glass")) { mats[i] = GlassMaterial(); changed = true; }
                    else if (key.Contains("tex_glow") || key.Contains("tex_scr_") || key.Contains("tex_logo"))
                    {
                        mats[i] = GlowMaterial(m, key.Contains("tex_glow") ? 2.0f : 1.1f);
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static string MaterialDir()
        {
            string dir = (packDir ?? "Assets/LLASO_Office") + "/Materials";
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
            string path = MaterialDir() + "/Office_Glass.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard"));
            Color c = new Color(0.7f, 0.88f, 0.97f, 0.28f);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.95f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.95f);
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

        static Material GlowMaterial(Material src, float strength)
        {
            string tex = src.mainTexture != null ? src.mainTexture.name : src.name;
            string path = MaterialDir() + "/Office_" + tex + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(src);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", src.mainTexture);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white * strength);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static Material BlindMaterial()
        {
            string path = MaterialDir() + "/Office_Blind.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard"));
            Color c = new Color(0.88f, 0.9f, 0.94f);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0);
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
                if (mf.sharedMesh.name != "LLASO_L2_ExecutiveOffices" && mf.gameObject.name != "LLASO_L2_ExecutiveOffices" &&
                    mf.sharedMesh.name != "LLASO_L2_ConferenceRoom" && mf.gameObject.name != "LLASO_L2_ConferenceRoom") continue;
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

        static bool RemoveOld()
        {
            GameObject old = GameObject.Find(RootName);
            if (old == null) return true;
            if (!EditorUtility.DisplayDialog("Rebuild?", "Replace the previous office build?", "Rebuild", "Cancel")) return false;
            Undo.DestroyObjectImmediate(old);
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
