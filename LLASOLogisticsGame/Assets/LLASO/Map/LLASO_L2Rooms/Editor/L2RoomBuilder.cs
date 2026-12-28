#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LLASO.Rooms
{
    // Menu: LLASO > Build Level 2 Rooms
    //
    // Finds LLASO_Facility in the open scene and furnishes the level 2 rooms from L2RoomLayout:
    //   LLASO_Level2_Rooms
    //     BreakRoom / MeetingRoom / CommunicationsCenter / DataAnalysis / TechRoom
    //       <props...>, Door
    // The Executive Offices (player spawn) are not touched. The facility itself is not modified.
    //
    // Orientation: Unity's OBJ import negates X, so the normal LLASO_Facility.obj has these rooms at +X
    // and LLASO_Facility_MIRRORED.obj at -X. Either works, as does a moved/rotated/scaled facility.
    // Only the layout is mirrored when needed; meshes never are, so all text reads correctly.
    public static class L2RoomBuilder
    {
        public const string RootName = "LLASO_Level2_Rooms";
        const string OldMeetingRoot = "NASA_MeetingRoom";
        const string ModelFolder = "/LLASO_L2Rooms/Models/";

        [MenuItem("LLASO/Build Level 2 Rooms")]
        public static void BuildAll() { Build(null); }

        [MenuItem("LLASO/Rebuild One Level 2 Room/Break Room")] static void B1() { Build("BreakRoom"); }
        [MenuItem("LLASO/Rebuild One Level 2 Room/Meeting Room")] static void B2() { Build("MeetingRoom"); }
        [MenuItem("LLASO/Rebuild One Level 2 Room/Communications Center")] static void B3() { Build("CommunicationsCenter"); }
        [MenuItem("LLASO/Rebuild One Level 2 Room/Data Analysis")] static void B4() { Build("DataAnalysis"); }
        [MenuItem("LLASO/Rebuild One Level 2 Room/Tech Room")] static void B5() { Build("TechRoom"); }

        static void Build(string onlyRoom)
        {
            Transform frame;
            float sx;
            bool found = FindFacility(out frame, out sx);
            if (!found && !EditorUtility.DisplayDialog("Facility not found",
                    "LLASO_Facility isn't in the open scene, so the rooms can't be located.\n\n" +
                    "Build at the default position (normal LLASO_Facility.obj at the world origin)?", "Build anyway", "Cancel"))
                return;

            if (!RemoveOld(onlyRoom)) return;

            GameObject root = GameObject.Find(RootName);
            if (root == null)
            {
                root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Build Level 2 Rooms");
            }
            Vector3 up = found ? frame.TransformVector(Vector3.up) : Vector3.up;
            Vector3 north = found ? frame.TransformVector(Vector3.forward) : Vector3.forward;
            root.transform.position = found ? frame.position : Vector3.zero;
            root.transform.rotation = Quaternion.LookRotation(north.normalized, up.normalized);
            root.transform.localScale = Vector3.one * up.magnitude;

            Vector3 roomXLocal = new Vector3(sx, 0f, 0f);   // door wall -> far wall, facility-local
            Vector3 worldRoomX = found ? frame.TransformVector(roomXLocal) : roomXLocal;
            float xDir = Vector3.Dot(root.transform.right, worldRoomX) >= 0f ? 1f : -1f;

            int placed = 0, missing = 0;
            foreach (L2RoomLayout.Room room in L2RoomLayout.Rooms)
            {
                if (onlyRoom != null && room.key != onlyRoom) continue;

                Vector3 originLocal = new Vector3(sx * -L2RoomLayout.ObjDoorWallX, L2RoomLayout.ObjFloorY, room.objZ0);
                Vector3 originWorld = found ? frame.TransformPoint(originLocal) : originLocal;

                GameObject holder = new GameObject(room.key);
                Undo.RegisterCreatedObjectUndo(holder, "Build Level 2 Rooms");
                holder.transform.SetParent(root.transform, false);
                holder.transform.position = originWorld;
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localScale = Vector3.one;

                foreach (L2RoomLayout.Placement p in room.placements)
                {
                    GameObject prefab = FindModel(p.model);
                    if (prefab == null) { missing++; Debug.LogWarning("Missing model " + p.model + ".obj"); continue; }
                    GameObject g = new GameObject(p.name);
                    g.transform.SetParent(holder.transform, false);
                    g.transform.localPosition = new Vector3(xDir * p.position.x, p.position.y, p.position.z);
                    g.transform.localRotation = Quaternion.Euler(0f, xDir > 0f ? p.rotY : -p.rotY, 0f);
                    GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g.transform);
                    m.transform.localPosition = Vector3.zero;
                    m.transform.localRotation = Quaternion.identity;
                    m.transform.localScale = Vector3.one;
                    AddColliders(m);
                    placed++;
                }

                if (BuildDoor(holder.transform, room, xDir)) placed++; else missing++;
            }

            Selection.activeGameObject = root;
            string where = !found ? "the default position (facility not found)"
                : (xDir > 0f ? "the facility (normal orientation)" : "the facility (mirrored orientation)");
            Debug.Log("LLASO level 2 rooms built in " + where + ": " + placed + " objects placed, " + missing + " missing.");
            if (placed == 0)
                EditorUtility.DisplayDialog("Nothing built", "No models were found. Make sure the LLASO_L2Rooms folder is inside Assets.", "OK");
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

        static bool BuildDoor(Transform holder, L2RoomLayout.Room room, float xDir)
        {
            GameObject leafPrefab = FindModel(room.doorModel);
            if (leafPrefab == null) { Debug.LogWarning("Missing model " + room.doorModel + ".obj"); return false; }

            float gap = L2RoomLayout.DoorGap;
            float cx = -L2RoomLayout.WallThickness * 0.5f * xDir;    // middle of the door wall
            float width = room.doorHi - room.doorLo;
            Vector3 inward = new Vector3(xDir, 0f, 0f);

            GameObject door = new GameObject("Door");
            door.transform.SetParent(holder, false);
            door.transform.localPosition = new Vector3(cx, 0f, (room.doorLo + room.doorHi) * 0.5f);

            // E zone: whole opening, 1 m deep on each side of the wall
            BoxCollider zone = door.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, L2RoomLayout.DoorHeight * 0.5f, 0f);
            zone.size = new Vector3(2.0f, L2RoomLayout.DoorHeight + 0.2f, width + 0.6f);

            var hinges = new List<KeyValuePair<float, Vector3>>();   // hinge z, leaf direction
            hinges.Add(new KeyValuePair<float, Vector3>(room.doorHi - gap, Vector3.back));
            if (room.doubleDoor) hinges.Add(new KeyValuePair<float, Vector3>(room.doorLo + gap, Vector3.forward));

            var leaves = new List<Transform>();
            var angles = new List<float>();
            for (int i = 0; i < hinges.Count; i++)
            {
                GameObject hinge = new GameObject(hinges.Count > 1 ? (i == 0 ? "Hinge_North" : "Hinge_South") : "Hinge");
                hinge.transform.SetParent(door.transform, false);
                hinge.transform.localPosition = new Vector3(0f, 0f, hinges[i].Key - door.transform.localPosition.z);
                hinge.transform.localRotation = Quaternion.FromToRotation(Vector3.right, hinges[i].Value);

                GameObject leaf = (GameObject)PrefabUtility.InstantiatePrefab(leafPrefab, hinge.transform);
                leaf.name = "Leaf";
                leaf.transform.localPosition = Vector3.zero;
                leaf.transform.localRotation = Quaternion.identity;
                leaf.transform.localScale = Vector3.one;

                MeshFilter mf = leaf.GetComponentInChildren<MeshFilter>();
                foreach (MeshCollider mc in leaf.GetComponentsInChildren<MeshCollider>()) Object.DestroyImmediate(mc);
                if (mf != null && mf.sharedMesh != null)
                {
                    BoxCollider solid = mf.gameObject.AddComponent<BoxCollider>();
                    solid.center = mf.sharedMesh.bounds.center;
                    solid.size = mf.sharedMesh.bounds.size;
                }
                leaves.Add(leaf.transform);
                angles.Add(Vector3.SignedAngle(hinges[i].Value, inward, Vector3.up));   // open = pointing into the room
            }

            DoorInteractable di = door.AddComponent<DoorInteractable>();
            di.leaves = leaves.ToArray();
            di.openAngles = angles.ToArray();
            return true;
        }

        // Facility frame: the transform holding the facility mesh. sx = +1 when the rooms are on its local +X side.
        static bool FindFacility(out Transform frame, out float sx)
        {
            frame = null;
            sx = 1f;
            MeshFilter[] all = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MeshFilter mf in all)
            {
                if (mf.sharedMesh == null) continue;
                string n = mf.sharedMesh.name;
                if (n != "LLASO_L2_ConferenceRoom" && mf.gameObject.name != "LLASO_L2_ConferenceRoom") continue;
                frame = mf.transform;
                sx = mf.sharedMesh.bounds.center.x >= 0f ? 1f : -1f;
                return true;
            }
            foreach (MeshFilter mf in all)   // facility imported as one combined mesh
            {
                string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                if (path.EndsWith("LLASO_Facility.obj")) { frame = mf.transform; sx = 1f; return true; }
                if (path.EndsWith("LLASO_Facility_MIRRORED.obj")) { frame = mf.transform; sx = -1f; return true; }
            }
            return false;
        }

        // Removes the previous build: the whole LLASO_Level2_Rooms (or one room of it), the old NASA_MeetingRoom,
        // and loose props from older meeting-room builds. Only objects made purely of this pack's models are touched.
        static bool RemoveOld(string onlyRoom)
        {
            var del = new List<GameObject>();
            GameObject root = GameObject.Find(RootName);
            if (root != null)
            {
                if (onlyRoom == null) del.Add(root);
                else { Transform t = root.transform.Find(onlyRoom); if (t != null) del.Add(t.gameObject); }
            }
            if (onlyRoom == null || onlyRoom == "MeetingRoom")
            {
                GameObject oldMeeting = GameObject.Find(OldMeetingRoot);
                if (oldMeeting != null) del.Add(oldMeeting);
                foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (!IsOldPackMesh(mf)) continue;
                    if (root != null && mf.transform.IsChildOf(root.transform)) continue;
                    Transform top = mf.transform;
                    while (top.parent != null && OnlyOldPack(top.parent.gameObject)) top = top.parent;
                    if (!del.Contains(top.gameObject)) del.Add(top.gameObject);
                }
            }
            var keep = new List<GameObject>();
            foreach (GameObject g in del)
            {
                if (g == null) continue;
                bool nested = false;
                foreach (GameObject o in del) if (o != null && o != g && g.transform.IsChildOf(o.transform)) nested = true;
                if (!nested) keep.Add(g);
            }
            del = keep;
            if (del.Count == 0) return true;
            if (!EditorUtility.DisplayDialog("Rebuild?",
                    "Replace the previous build (" + del.Count + " object(s), including the old NASA meeting room props)?",
                    "Rebuild", "Cancel"))
                return false;
            foreach (GameObject g in del) if (g != null) Undo.DestroyObjectImmediate(g);
            return true;
        }

        static bool IsOldPackMesh(MeshFilter mf)
        {
            string p = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            return p.Contains("NASAMeetingRoom") && p.Contains("/Models/");
        }

        static bool OnlyOldPack(GameObject g)
        {
            var mfs = g.GetComponentsInChildren<MeshFilter>(true);
            if (mfs.Length == 0) return false;
            foreach (var mf in mfs) if (!IsOldPackMesh(mf)) return false;
            return g.GetComponentsInChildren<Transform>(true).Length < 200;
        }

        static GameObject FindModel(string model)
        {
            foreach (string guid in AssetDatabase.FindAssets(model + " t:GameObject"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (path.EndsWith(ModelFolder + model + ".obj")) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }
    }
}
#endif
