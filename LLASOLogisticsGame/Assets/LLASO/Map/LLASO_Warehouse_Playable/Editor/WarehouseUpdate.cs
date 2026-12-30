#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LLASO.Warehouse
{
    // Menu: LLASO > Update Warehouse Floor
    //
    // December 2026: a smaller storage and cold store, so Bob the crane gets a bay of his own. "Build Warehouse" would make the whole
    // warehouse again. This only takes away, moves and adds what is different, and keeps everything else in the scene the way it is.
    // It also takes away the electric tug that was parked in front of the docks, where the delivery trucks come.
    // It can be used twice without harm, and Ctrl+Z takes it back.
    public static partial class WarehouseBuilder
    {
        struct Old
        {
            public string group, name;
            public float x, z;
            public Old(string group, string name, float x, float z) { this.group = group; this.name = name; this.x = x; this.z = z; }
        }

        // What stood there before, seen from the warehouse. Something with a new place in WarehouseLayout goes there, the rest goes away.
        static readonly Old[] Before =
        {
            new Old("ColdRoom", "DoorCurtain", -4.2f, -13f), new Old("ColdRoom", "SouthDoorCurtain", -7.1f, -16.1f),
            new Old("RedStore", "RackRed_B1", 6.72f, -16.2f), new Old("RedStore", "FragileCabinet_1", 5.86f, -16.2f),
            new Old("RedStore", "RackRed_B2", 6.72f, -13.4f), new Old("RedStore", "FragileCabinet_2", 5.86f, -13.4f),
            new Old("RedStore", "RackRed_B3", 6.72f, -10.6f), new Old("RedStore", "FragileCabinet_3", 5.86f, -10.6f),
            new Old("ColdStore", "RackCold_B1", -6f, -9.97f), new Old("ColdStore", "RackCold_B2", -8.76f, -9.97f),
            new Old("Signs", "Sign_Store", 6.22f, -13.4f), new Old("Signs", "Sign_ColdStore", -4.3f, -13f), new Old("Signs", "Sign_ColdStore_South", -7.1f, -16f),
            new Old("Signs", "ColdRoomDisplay", -10.6f, -16.202f), new Old("Signs", "FloorText_red", 9.2f, -18.2f), new Old("Signs", "FloorText_cold", -7.1f, -17.6f),
            new Old("Safety", "SafetyBollard", -3.84f, -15.35f), new Old("Safety", "SafetyBollard", -3.84f, -10.6f),
            new Old("Safety", "SafetyBollard", -9.48f, -16.5f), new Old("Safety", "SafetyBollard", 4.9f, -9f),
            new Old("Lights", "ColdRoomLight", -7.6f, -14.6f), new Old("Lights", "ColdRoomLight", -7.6f, -11.2f),
            new Old("RobotSpots", "Point_ColdRoomDoor", -3.4f, -13f), new Old("RobotSpots", "Point_ColdRoomSouthDoor", -7.1f, -17.2f),
        };

        // What has to be there now, by its place in WarehouseLayout.
        static readonly Old[] Now =
        {
            new Old("ColdRoom", "DoorCurtain", -8.2f, -13f), new Old("LoadingArea", "RescuePad", 6.2f, -12.6f),
            new Old("Signs", "Sign_Store", 10.9f, -13.4f), new Old("Signs", "Sign_ColdStore", -8.3f, -13f), new Old("Signs", "ColdRoomDisplay", -8.75f, -16.202f),
            new Old("Signs", "FloorText_bob", 6.2f, -18.1f), new Old("Signs", "FloorText_cold", -10.2f, -17f),
            new Old("Safety", "SafetyBollard", -7.84f, -15.35f), new Old("Safety", "SafetyBollard", -7.84f, -10.6f), new Old("Safety", "SafetyBollard", -12f, -16.5f),
            new Old("Lights", "ColdRoomLight", -10.1f, -14.6f), new Old("Lights", "ColdRoomLight", -10.1f, -11.2f),
            new Old("RobotSpots", "Point_ColdRoomDoor", -7.4f, -13f), new Old("RobotSpots", "Point_Rescue", 6.2f, -12.6f),
        };

        const float Near = 0.3f;                                // metres

        [MenuItem("LLASO/Update Warehouse Floor")]
        static void UpdateFloor()
        {
            const string title = "Update the warehouse floor";
            GameObject root = FindRoot(RootName);
            if (root == null) { EditorUtility.DisplayDialog(title, RootName + " isn't in the open scene. Open the game's scene first.", "OK"); return; }
            if (Application.isPlaying) { EditorUtility.DisplayDialog(title, "Stop Play mode first.", "OK"); return; }
            modelCache.Clear();
            packDir = null;
            if (FindModel("RescuePad") == null) { EditorUtility.DisplayDialog(title, "RescuePad.obj wasn't found. Import the whole package again.", "OK"); return; }

            // An old warehouse that was mirrored has everything on the other side.
            Transform sign = root.transform.Find("CTBSupply"), desk = sign != null && sign.childCount > 0 ? sign.GetChild(0) : null;
            float xs = 1f;
            if (desk != null)
                foreach (WarehouseLayout.Placement p in WarehouseLayout.Placements)
                    if (p.group == "CTBSupply" && p.name == desk.name && Mathf.Abs(p.position.x) > 1f) { xs = Mathf.Sign(p.position.x * desk.localPosition.x); break; }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Update Warehouse Floor");
            int undo = Undo.GetCurrentGroup(), gone = 0, moved = 0, added = 0;

            var free = new List<Transform>();                   // these lose their place
            foreach (Old o in Before)
            {
                Transform t = At(root.transform, o, xs, null);
                if (t != null && !free.Contains(t)) free.Add(t);
            }
            foreach (Old n in Now)
            {
                if (At(root.transform, n, xs, free) != null) continue;      // it is there already
                WarehouseLayout.Placement p;
                if (!Find(n, out p)) continue;
                Vector3 pos = new Vector3(xs * p.position.x, p.position.y, p.position.z);
                float yaw = xs > 0f ? p.rotY : -p.rotY;
                Transform t = free.Find(f => f.name == n.name);
                if (t != null)
                {
                    free.Remove(t);
                    Undo.RecordObject(t, "Update Warehouse Floor");
                    t.localPosition = pos;
                    if (p.kind != "light") t.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    moved++;
                    continue;
                }
                Transform holder = root.transform.Find(n.group);
                if (holder == null)
                {
                    holder = Empty(root.transform, n.group, Vector3.zero, 0f).transform;
                    Undo.RegisterCreatedObjectUndo(holder.gameObject, "Update Warehouse Floor");
                }
                int before = holder.childCount;
                if (!Place(holder, p, pos, yaw, xs)) continue;
                for (int i = before; i < holder.childCount; i++) Undo.RegisterCreatedObjectUndo(holder.GetChild(i).gameObject, "Update Warehouse Floor");
                added++;
            }
            foreach (Transform t in free)
            {
                Undo.DestroyObjectImmediate(t.gameObject);
                gone++;
            }
            foreach (Transform t in ParkedAtDocks(root.transform))
            {
                Undo.DestroyObjectImmediate(t.gameObject);          // only in the scene, its prefab stays in Assets/Vehicles
                gone++;
            }
            Undo.CollapseUndoOperations(undo);

            string what = gone + moved + added == 0 ? "The floor is up to date already." :
                "Taken away: " + gone + ". Moved: " + moved + ". New: " + added + ".\n\nCtrl+Z takes it back. Don't forget to save the scene.";
            if (gone + moved + added > 0) EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("Warehouse floor updated. Taken away: " + gone + ", moved: " + moved + ", new: " + added + ".");
            EditorUtility.DisplayDialog(title, what, "OK");
        }

        // The electric tugs right outside the four docks. One that stands anywhere else stays.
        static List<Transform> ParkedAtDocks(Transform warehouse)
        {
            var found = new List<Transform>();
            foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (m == null || m.GetType().Name != "ElectricTugController" || found.Contains(m.transform)) continue;
                Vector3 p = warehouse.InverseTransformPoint(m.transform.position);
                if (Mathf.Abs(p.x) < 13f && p.z < -28f && p.z > -50f) found.Add(m.transform);
            }
            return found;
        }

        // Something with that name at that place. A name that is there only once may have been moved a bit by hand.
        static Transform At(Transform root, Old o, float xs, List<Transform> not)
        {
            Transform holder = root.Find(o.group), only = null;
            int n = 0;
            if (holder == null) return null;
            foreach (Transform t in holder)
            {
                if (t.name != o.name || (not != null && not.Contains(t))) continue;
                n++;
                only = t;
                if (Mathf.Abs(t.localPosition.x - xs * o.x) < Near && Mathf.Abs(t.localPosition.z - o.z) < Near) return t;
            }
            if (n != 1 || not != null) return null;
            foreach (Old now in Now)                            // unless it stands at its new place
                if (now.name == o.name && Mathf.Abs(only.localPosition.x - xs * now.x) < Near && Mathf.Abs(only.localPosition.z - now.z) < Near) return null;
            return o.name == "SafetyBollard" || o.name == "ColdRoomLight" ? null : only;
        }

        static bool Find(Old o, out WarehouseLayout.Placement found)
        {
            foreach (WarehouseLayout.Placement p in WarehouseLayout.Placements)
            {
                found = p;
                if (p.group == o.group && p.name == o.name && Mathf.Abs(p.position.x - o.x) < 0.01f && Mathf.Abs(p.position.z - o.z) < 0.01f) return true;
            }
            found = default(WarehouseLayout.Placement);
            return false;
        }
    }
}
#endif
