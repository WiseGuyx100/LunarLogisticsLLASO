#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Warehouse
{
    // Menu: LLASO > Put Display CTBs Behind Glass
    //
    // The CTBs in the CTB supply room are only there to look at. This puts glass in front of the three shelves and glass cases
    // over the big ones on the floor, in the open scene. It moves and changes nothing that is there already.
    // Used again, it makes the glass new, so it also works after "Build Warehouse". Ctrl+Z takes it back.
    public static class WarehouseGlass
    {
        const string RootName = "LLASO_Warehouse_Playable", Room = "CTBSupply", HolderName = "DisplayGlass";
        const string Title = "Put display CTBs behind glass";

        struct Case
        {
            public string model;
            public Vector3 at;                                  // on the wall side, seen from the warehouse
            public float yaw;
            public Case(string model, float x, float z, float yaw) { this.model = model; at = new Vector3(x, 0f, z); this.yaw = yaw; }
        }

        // the same places as in tools/display_cases.py
        static readonly Case[] Cases =
        {
            new Case("CTBGlass_Tanks", -15.38f, -13.266f, 0f), new Case("CTBGlass_Suits", -15.19f, -3.734f, 180f),
        };

        [MenuItem("LLASO/Put Display CTBs Behind Glass")]
        static void Make()
        {
            if (Application.isPlaying) { EditorUtility.DisplayDialog(Title, "Stop Play mode first.", "OK"); return; }
            Transform root = null;
            foreach (GameObject g in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                if (g.name == RootName) root = g.transform;
            Transform room = root != null ? root.Find(Room) : null;
            var shelves = new List<Transform>();
            if (room != null)
                foreach (Transform t in room)
                    if (t.name.StartsWith("CTBShelf_")) shelves.Add(t);
            if (shelves.Count == 0) { EditorUtility.DisplayDialog(Title, "The CTB supply room isn't in the open scene. Open the game's scene first.", "OK"); return; }

            GameObject shelfGlass = Find<GameObject>("CTBGlass_Shelf", ".obj");
            var models = new List<GameObject>();
            foreach (Case c in Cases) models.Add(Find<GameObject>(c.model, ".obj"));
            if (shelfGlass == null || models.Contains(null)) { EditorUtility.DisplayDialog(Title, "The CTBGlass models weren't found. Import the whole package again.", "OK"); return; }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(Title);
            int undo = Undo.GetCurrentGroup();
            Transform old = room.Find(HolderName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            GameObject holder = new GameObject(HolderName);
            Undo.RegisterCreatedObjectUndo(holder, Title);
            holder.transform.SetParent(room, false);

            foreach (Transform s in shelves)
                Add(holder.transform, shelfGlass, "Glass_" + s.name, s.localPosition, s.localRotation, 1f);
            // An old warehouse that was mirrored has this room on the other side.
            float side = shelves[0].localPosition.x > 0f ? -1f : 1f;
            for (int i = 0; i < Cases.Length; i++)
                Add(holder.transform, models[i], Cases[i].model, new Vector3(side * Cases[i].at.x, 0f, Cases[i].at.z),
                    Quaternion.Euler(0f, Cases[i].yaw, 0f), side);

            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Selection.activeGameObject = holder;
            Debug.Log("Display CTBs are behind glass: " + shelves.Count + " shelves and " + Cases.Length + " floor cases.");
            EditorUtility.DisplayDialog(Title, "Done: " + shelves.Count + " shelves and " + Cases.Length + " floor cases.\n\nCtrl+Z takes it back. Don't forget to save the scene.", "OK");
        }

        static void Add(Transform holder, GameObject model, string name, Vector3 at, Quaternion turn, float side)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(holder, false);
            g.transform.localPosition = at;
            g.transform.localRotation = turn;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model, g.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = new Vector3(side, 1f, 1f);

            Material glass = Find<Material>("WH_Glass", ".mat"), glow = Find<Material>("WH_tex_glow_white", ".mat"), pane = Pane(glass);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name.Contains("curtain_glass") && pane != null) mats[i] = pane;
                    else if (mats[i].name.Contains("glass") && glass != null) mats[i] = glass;
                    else if (mats[i].name.Contains("glow") && glow != null) mats[i] = glow;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.Off;    // glass would throw a dark shadow on the CTBs
            }

            // One solid block, CTBs included: nobody reaches in, and E stops at the glass.
            Bounds b = new Bounds();
            bool any = false;
            foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                if (any) b.Encapsulate(mf.sharedMesh.bounds);
                else b = mf.sharedMesh.bounds;
                any = true;
            }
            if (!any) return;
            BoxCollider box = g.AddComponent<BoxCollider>();
            box.center = new Vector3(side * b.center.x, b.center.y, b.center.z);
            box.size = b.size;
        }

        // The warehouse's own glass, but clearer, so the CTBs can be seen well. To change it, change WH_CaseGlass.
        static Material Pane(Material glass)
        {
            Material pane = Find<Material>("WH_CaseGlass", ".mat");
            if (pane != null || glass == null) return pane;
            string path = AssetDatabase.GetAssetPath(glass).Replace('\\', '/');
            pane = new Material(glass);
            Color c = new Color(0.62f, 0.85f, 0.97f, 0.1f);
            pane.color = c;
            if (pane.HasProperty("_BaseColor")) pane.SetColor("_BaseColor", c);
            AssetDatabase.CreateAsset(pane, path.Substring(0, path.LastIndexOf('/')) + "/WH_CaseGlass.mat");
            return pane;
        }

        static T Find<T>(string name, string ending) where T : Object
        {
            foreach (string guid in AssetDatabase.FindAssets(name))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                if (path.EndsWith("/" + name + ending)) return AssetDatabase.LoadAssetAtPath<T>(path);
            }
            return null;
        }
    }
}
#endif
