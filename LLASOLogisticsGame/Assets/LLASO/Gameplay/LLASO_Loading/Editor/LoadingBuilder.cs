#if UNITY_EDITOR
using LLASO.Packing;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LLASO.Loading
{
    // Menu: LLASO > Build Rolling Racks
    //
    // Puts one LLASO_Loading object in the scene and switches the old shelves in the container off. The racks themselves are made
    // when the game starts. Safe to run again, and Ctrl+Z undoes it.
    public static class LoadingBuilder
    {
        const string Step = "Build Rolling Racks";

        [MenuItem("LLASO/Build Rolling Racks")]
        static void Build()
        {
            GridContainer grid = InScene<GridContainer>();
            if (grid == null)
            {
                Say("The cargo container's CargoGrid isn't in the open scene, so nothing was changed.\n\nOpen GameTest first.");
                return;
            }
            PackingStation packing = InScene<PackingStation>();
            LoadingStation station = InScene<LoadingStation>();
            if (station == null)
            {
                GameObject root = new GameObject("LLASO_Loading");
                Undo.RegisterCreatedObjectUndo(root, Step);
                station = root.AddComponent<LoadingStation>();
            }
            Undo.RecordObject(station, Step);
            if (station.font == null && packing != null) station.font = packing.font;
            Transform old = grid.transform.Find("Racks (built)");
            if (old != null)
            {
                Undo.RecordObject(old.gameObject, Step);
                old.gameObject.SetActive(false);
                station.oldRacks = old.gameObject;
            }
            EditorUtility.SetDirty(station);
            EditorSceneManager.MarkSceneDirty(station.gameObject.scene);
            Selection.activeGameObject = station.gameObject;
            Say("The rolling racks are ready (version " + LoadingStation.Version + "). They appear when you press Play.\n\n" +
                (old != null ? "The old shelves in the container are switched off, not deleted: CargoGrid > Racks (built).\n\n" : "") +
                (packing != null ? "" : "The packing station isn't in the scene. Run LLASO > Build Packing Station too.\n\n") +
                "Save the scene and press Play.");
        }

        static T InScene<T>() where T : Component
        {
            foreach (T t in Resources.FindObjectsOfTypeAll<T>())
                if (t.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(t)) return t;
            return null;
        }

        static void Say(string text) { EditorUtility.DisplayDialog(Step, text, "OK"); }
    }
}
#endif
