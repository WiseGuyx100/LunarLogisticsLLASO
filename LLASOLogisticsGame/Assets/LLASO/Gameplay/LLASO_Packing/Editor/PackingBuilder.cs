#if UNITY_EDITOR
using LLASO.Manifest;
using LLASO.Orders;
using LLASO.Sorting;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LLASO.Packing
{
    // Menu: LLASO > Build Packing Station
    //
    // Puts one LLASO_Packing object in the scene and hands it the team's CTB models. The benches and the CTB screen are the
    // ones that already stand in the warehouse. Safe to run again, and Ctrl+Z undoes it.
    public static class PackingBuilder
    {
        const string Step = "Build Packing Station";

        [MenuItem("LLASO/Build Packing Station")]
        static void Build()
        {
            DeliveryManager deliveries = InScene<DeliveryManager>();
            if (deliveries == null)
            {
                Say("The shop deliveries aren't in the open scene, so nothing was changed.\n\nOpen GameTest and run LLASO > Build Shop Deliveries first.");
                return;
            }
            if (GameObject.Find(deliveries.warehouseName + "/PackingArea/CTBKiosk") == null)
            {
                Say("The packing area isn't in the open scene, so nothing was changed.\n\nRun LLASO > Build Warehouse first, or switch " + deliveries.warehouseName + " on.");
                return;
            }

            PackingStation station = InScene<PackingStation>();
            if (station == null)
            {
                GameObject root = new GameObject("LLASO_Packing");
                Undo.RegisterCreatedObjectUndo(root, Step);
                station = root.AddComponent<PackingStation>();
            }
            Undo.RecordObject(station, Step);
            if (station.font == null) station.font = PixelFont();
            string missing = "";
            station.closedModels = new GameObject[CtbKinds.All.Length];
            for (int i = 0; i < CtbKinds.All.Length; i++)
            {
                CtbKind kind = CtbKinds.All[i];
                if (kind.model == null) continue;                   // it borrows one (CtbKind.like)
                station.closedModels[kind.id] = Model(kind);
                if (station.closedModels[kind.id] == null) missing += (missing != "" ? ", " : "") + kind.name;
            }
            EditorUtility.SetDirty(station);

            EditorSceneManager.MarkSceneDirty(station.gameObject.scene);
            Selection.activeGameObject = station.gameObject;
            Say("The packing area is ready (version " + PackingStation.Version + ").\n\n" +
                (missing == "" ? "" : "No CTB model was found for " + missing + ". Those bags get a plain box.\n\n") +
                (InScene<AlphaStation>() != null ? "" : "The sorting station isn't in the scene. Run LLASO > Build Sorting Station too.\n\n") +
                (InScene<ManifestTablet>() != null ? "" : "The manifest tablet isn't in the scene. Run LLASO > Build Manifest Tablet too.\n\n") +
                "Save the scene and press Play.");
        }

        // The prefab with that name, but only when it really has that size.
        static GameObject Model(CtbKind kind)
        {
            foreach (string guid in AssetDatabase.FindAssets(kind.model + " t:Prefab"))
            {
                GameObject g = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                BoxCollider box = g != null && g.name == kind.model ? g.GetComponent<BoxCollider>() : null;
                if (box != null && (box.size - kind.size).magnitude < 0.01f && g.GetComponentInChildren<MeshRenderer>(true) != null) return g;
            }
            return null;
        }

        static TMP_FontAsset PixelFont()
        {
            foreach (string guid in AssetDatabase.FindAssets("VT323 t:TMP_FontAsset"))
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            return null;                                // TextMeshPro's normal font
        }

        static T InScene<T>() where T : Component
        {
            foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        static void Say(string text)
        {
            EditorUtility.DisplayDialog("Packing station", text, "OK");
        }
    }
}
#endif
