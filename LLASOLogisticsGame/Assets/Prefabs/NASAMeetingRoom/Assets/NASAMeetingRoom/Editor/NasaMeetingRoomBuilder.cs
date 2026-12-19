#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Menu: LLASO > Build NASA Meeting Room
//
// Finds the facility's LLASO_L2_ConferenceRoom in the open scene and places every prop from
// NasaMeetingRoomLayout inside it. No manual positioning is needed.
//
// Orientation: Unity's OBJ importer negates X, so the normal LLASO_Facility.obj puts this room at
// +X in Unity and LLASO_Facility_MIRRORED.obj puts it at -X. A negative scale on the facility
// mirrors it too. The builder detects all of these and mirrors the *layout* to match. Prop meshes
// are never mirrored, so screen and poster text always reads correctly.
//
// The facility is not modified. Props go under a separate "NASA_MeetingRoom" object.
public static class NasaMeetingRoomBuilder
{
    const string RootName = "NASA_MeetingRoom";
    const string RoomMeshName = "LLASO_L2_ConferenceRoom";
    const string ModelFolderSuffix = "/Models/";

    [MenuItem("LLASO/Build NASA Meeting Room")]
    public static void Build()
    {
        if (!RemoveOldBuild()) return;

        Transform frame;
        float sx;
        bool found = FindRoom(out frame, out sx);
        if (!found && !EditorUtility.DisplayDialog("Facility not found",
                "No " + RoomMeshName + " mesh is in the open scene, so the room can't be located.\n\n" +
                "Build at the default position (normal LLASO_Facility.obj at the world origin, no rotation)?",
                "Build anyway", "Cancel"))
            return;

        // Room-frame origin and +X axis in the facility's Unity-local space.
        // Unity flips the file's X, so file x = -24.85 becomes +24.85 for the normal OBJ (sx = +1).
        Vector3 o = NasaMeetingRoomLayout.FacilityObjOrigin;
        Vector3 originLocal = new Vector3(sx * -o.x, o.y, o.z);
        Vector3 roomXLocal = new Vector3(sx * -NasaMeetingRoomLayout.ObjXDirection, 0f, 0f);

        Vector3 worldOrigin = found ? frame.TransformPoint(originLocal) : originLocal;
        Vector3 worldRoomX = found ? frame.TransformVector(roomXLocal) : roomXLocal;
        Vector3 worldUp = found ? frame.TransformVector(Vector3.up) : Vector3.up;
        Vector3 worldNorth = found ? frame.TransformVector(Vector3.forward) : Vector3.forward;
        float scale = worldUp.magnitude;

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build NASA Meeting Room");
        root.transform.position = worldOrigin;
        root.transform.rotation = Quaternion.LookRotation(worldNorth.normalized, worldUp.normalized);
        root.transform.localScale = Vector3.one * scale;
        // +1 when the room frame's +X matches the root's +X, -1 when the room is mirrored.
        float xDir = Vector3.Dot(root.transform.right, worldRoomX) >= 0f ? 1f : -1f;

        int placed = 0, missing = 0;
        foreach (NasaMeetingRoomLayout.Placement p in NasaMeetingRoomLayout.Placements)
        {
            GameObject prefab = FindModel(p.model);
            if (prefab == null) { missing++; Debug.LogWarning("Missing model " + p.model + ".obj"); continue; }

            GameObject holder = new GameObject(p.name);
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = new Vector3(xDir * p.position.x, p.position.y, p.position.z);
            // Mirroring the layout mirrors which way a prop faces (yaw -> -yaw), never the mesh.
            holder.transform.localRotation = Quaternion.Euler(0f, xDir > 0f ? p.rotY : -p.rotY, 0f);

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            AddMeshColliders(model);
            placed++;
        }

        GameObject leafPrefab = FindModel("DoorLeaf");
        if (leafPrefab != null) { BuildDoor(root.transform, leafPrefab, xDir); placed++; }
        else { missing++; Debug.LogWarning("Missing model DoorLeaf.obj"); }

        Selection.activeGameObject = root;
        if (placed == 0)
            EditorUtility.DisplayDialog("Meeting room not built",
                "No models were found. Make sure the NASAMeetingRoom/Models folder (with the .obj files) is in Assets.", "OK");
        string where = !found ? "the default position (facility not found)"
            : (xDir > 0f ? "the facility (normal orientation)" : "the facility (mirrored orientation)") + ", using " + frame.name;
        Debug.Log("NASA meeting room built in " + where + ": " + placed + " placed, " + missing + " missing.");
    }

    static void AddMeshColliders(GameObject model)
    {
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
        }
    }

    // sx = +1 when the room mesh lies on its local +X side (normal OBJ import), -1 on the -X side (MIRRORED OBJ).
    static bool FindRoom(out Transform frame, out float sx)
    {
        frame = null;
        sx = 1f;
        foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null) continue;
            if (mf.sharedMesh.name != RoomMeshName && mf.gameObject.name != RoomMeshName) continue;
            frame = mf.transform;
            sx = mf.sharedMesh.bounds.center.x >= 0f ? 1f : -1f;
            return true;
        }
        // Fallback: the facility imported as one combined mesh. Use the file name to tell the two apart.
        foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            if (path.EndsWith("LLASO_Facility.obj")) { frame = mf.transform; sx = 1f; return true; }
            if (path.EndsWith("LLASO_Facility_MIRRORED.obj")) { frame = mf.transform; sx = -1f; return true; }
        }
        return false;
    }

    static void BuildDoor(Transform root, GameObject leafPrefab, float xDir)
    {
        float w = NasaMeetingRoomLayout.DoorWidth;
        float gap = NasaMeetingRoomLayout.DoorGap;
        Vector3 c = NasaMeetingRoomLayout.DoorCenter;
        Vector3 inward = NasaMeetingRoomLayout.DoorInward;
        c.x *= xDir;
        inward.x *= xDir;

        // Hinge on the north jamb; the leaf runs south to the other jamb.
        Vector3 along = Vector3.forward;
        Vector3 hinge = c + along * (w * 0.5f - gap);
        Vector3 leafDir = -along;

        GameObject pivot = new GameObject("Door");
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = hinge;
        // DoorLeaf.obj runs along its local +X from the hinge: point that at the other jamb.
        pivot.transform.localRotation = Quaternion.FromToRotation(Vector3.right, leafDir);

        GameObject leaf = (GameObject)PrefabUtility.InstantiatePrefab(leafPrefab, pivot.transform);
        leaf.name = "Leaf";
        leaf.transform.localPosition = Vector3.zero;
        leaf.transform.localRotation = Quaternion.identity;
        leaf.transform.localScale = Vector3.one;

        MeshFilter mf = leaf.GetComponentInChildren<MeshFilter>();
        Bounds b = mf != null && mf.sharedMesh != null
            ? mf.sharedMesh.bounds
            : new Bounds(new Vector3(w * 0.5f, 1.3f, 0f), new Vector3(w - 2f * gap, 2.57f, 0.05f));
        foreach (MeshCollider mc in leaf.GetComponentsInChildren<MeshCollider>()) Object.DestroyImmediate(mc);

        // Solid panel that swings with the leaf.
        GameObject meshObj = mf != null ? mf.gameObject : leaf;
        BoxCollider solid = meshObj.AddComponent<BoxCollider>();
        solid.center = b.center;
        solid.size = b.size;

        // E zone on the pivot (doesn't move): the whole opening, 1 m deep on each side of the wall.
        BoxCollider zone = pivot.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(b.center.x, b.center.y, 0f);
        zone.size = new Vector3(b.size.x + 0.6f, b.size.y + 0.2f, 2.0f);

        DoorInteractable door = pivot.AddComponent<DoorInteractable>();
        door.leaf = leaf.transform;
        // Open = leaf pointing into the room.
        door.openAngle = Vector3.SignedAngle(leafDir, inward, Vector3.up);
    }

    // Deletes the previous NASA_MeetingRoom plus loose props from an older build that were moved
    // out of it. Only objects that contain one of this pack's models are touched.
    static bool RemoveOldBuild()
    {
        var toDelete = new List<GameObject>();
        GameObject old = GameObject.Find(RootName);
        if (old != null) toDelete.Add(old);

        var names = new HashSet<string> { "Door", "Chair_West", "Chair_East", "Poster_West", "Poster_East", "Plant" };
        foreach (var p in NasaMeetingRoomLayout.Placements) names.Add(p.name);
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!names.Contains(t.name) || (old != null && t.IsChildOf(old.transform))) continue;
            if (t.parent != null && names.Contains(t.parent.name)) continue;   // outer holder only
            if (ContainsPackModel(t.gameObject)) toDelete.Add(t.gameObject);
        }
        if (toDelete.Count == 0) return true;

        if (!EditorUtility.DisplayDialog("Rebuild meeting room?",
                "Delete the previous meeting room (" + toDelete.Count + " object(s), including loose props from an older build) and rebuild?",
                "Rebuild", "Cancel"))
            return false;
        foreach (GameObject g in toDelete) if (g != null) Undo.DestroyObjectImmediate(g);
        return true;
    }

    static bool ContainsPackModel(GameObject g)
    {
        foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
        {
            string path = mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            if (path.Contains("NASAMeetingRoom") && path.Contains(ModelFolderSuffix)) return true;
        }
        return false;
    }

    // Finds Models/<name>.obj anywhere in the project.
    static GameObject FindModel(string model)
    {
        foreach (string guid in AssetDatabase.FindAssets(model + " t:GameObject"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(ModelFolderSuffix + model + ".obj"))
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }
}
#endif
