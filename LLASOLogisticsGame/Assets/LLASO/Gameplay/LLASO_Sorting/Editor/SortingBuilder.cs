#if UNITY_EDITOR
using LLASO.Orders;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace LLASO.Sorting
{
    // Menu: LLASO > Build Sorting Station
    //
    // Puts one LLASO_Sorting object in the scene, connects it to the Alpha that stands at the belts, and gives the first
    // unused button on the computer's desktop a job. Safe to run again: it keeps the settings changed in the Inspector.
    // Ctrl+Z undoes it.
    public static class SortingBuilder
    {
        const string Step = "Build Sorting Station";
        const string Label = "SORT WITH ALPHA";

        [MenuItem("LLASO/Build Sorting Station")]
        static void Build()
        {
            SupplyShop shop = InScene<SupplyShop>();
            DeliveryManager deliveries = InScene<DeliveryManager>();
            if (shop == null || shop.catalog == null || deliveries == null)
            {
                Say("The shop deliveries aren't in the open scene, so nothing was changed.\n\nOpen GameTest and run LLASO > Build Shop Deliveries first.");
                return;
            }

            AlphaStation station = InScene<AlphaStation>();
            if (station == null)
            {
                GameObject root = new GameObject("LLASO_Sorting");
                Undo.RegisterCreatedObjectUndo(root, Step);
                station = root.AddComponent<AlphaStation>();
            }
            Undo.RecordObject(station, Step);
            station.catalog = shop.catalog;             // the shop's own list, so the groups always agree
            if (station.font == null) station.font = PixelFont();
            GameObject spot = GameObject.Find(deliveries.warehouseName + "/RobotSpots/Spot_Alpha");
            if (spot != null) station.alpha = AlphaBody.FindNear(spot.transform.position + Vector3.up);
            if (station.desktopButton == null) station.desktopButton = FreeButton(shop);
            EditorUtility.SetDirty(station);

            EditorSceneManager.MarkSceneDirty(station.gameObject.scene);
            Selection.activeGameObject = station.gameObject;
            Say("Alpha is ready to learn.\n\n" +
                (station.alpha != null ? "" : "Alpha isn't standing at the belts. Put the robot on RobotSpots/Spot_Alpha and run this again.\n\n") +
                (station.desktopButton != null ? "" : "There was no unused button on the computer's desktop. Drag one into Desktop Button on LLASO_Sorting.\n\n") +
                "Save the scene, press Play and order something.");
        }

        // The team's placeholders are called "[3] BUTTON ONE" and "[4] BUTTON ONE".
        static Button FreeButton(SupplyShop shop)
        {
            if (shop.mainPanels == null) return null;
            foreach (Button b in shop.mainPanels.GetComponentsInChildren<Button>(true))
            {
                TMP_Text text = b.GetComponentInChildren<TMP_Text>(true);
                if (text == null || !(text.text.Contains("BUTTON ONE") || text.text == Label)) continue;
                Undo.RecordObject(text, Step);
                text.text = Label;
                EditorUtility.SetDirty(text);
                return b;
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
            EditorUtility.DisplayDialog("Sorting station", text, "OK");
        }
    }
}
#endif
