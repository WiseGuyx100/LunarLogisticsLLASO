#if UNITY_EDITOR
using LLASO.Orders;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LLASO.Manifest
{
    // Menu: LLASO > Build Manifest Tablet
    //
    // Puts one LLASO_Manifest object in the scene and switches the old see-through manifest off (it isn't deleted).
    // Safe to run again: it keeps the settings changed in the Inspector. Ctrl+Z undoes it.
    public static class ManifestBuilder
    {
        const string Step = "Build Manifest Tablet";

        [MenuItem("LLASO/Build Manifest Tablet")]
        static void Build()
        {
            TabletToggle toggle = InScene<TabletToggle>();
            TabletUI ui = InScene<TabletUI>();
            if (toggle == null || ui == null || ui.screenGroup == null)
            {
                Say("The player's tablet isn't in the open scene, so nothing was changed.\n\nOpen GameTest first.");
                return;
            }
            SupplyShop shop = InScene<SupplyShop>();
            if (shop == null || shop.catalog == null || InScene<DeliveryManager>() == null)
            {
                Say("The shop deliveries aren't in the open scene, so nothing was changed.\n\nRun LLASO > Build Shop Deliveries first.");
                return;
            }

            ManifestTablet manifest = InScene<ManifestTablet>();
            if (manifest == null)
            {
                GameObject root = new GameObject("LLASO_Manifest");
                Undo.RegisterCreatedObjectUndo(root, Step);
                manifest = root.AddComponent<ManifestTablet>();
            }
            Undo.RecordObject(manifest, Step);
            manifest.catalog = shop.catalog;            // the shop's own list, so the two always agree
            if (manifest.font == null) manifest.font = PixelFont();
            GameObject crosshair = GameObject.Find("Canvas/Crosshair");
            if (crosshair != null) manifest.hideWhileReading = new[] { crosshair };
            else if (manifest.hideWhileReading == null) manifest.hideWhileReading = new GameObject[0];
            EditorUtility.SetDirty(manifest);

            ManifestManager old = InScene<ManifestManager>();
            if (old != null)
            {
                Undo.RecordObject(old, Step);
                old.enabled = false;
                EditorUtility.SetDirty(old);
                if (old.canvasGroup != null)
                {
                    Undo.RecordObject(old.canvasGroup.gameObject, Step);
                    old.canvasGroup.gameObject.SetActive(false);
                }
            }

            EditorSceneManager.MarkSceneDirty(manifest.gameObject.scene);
            Selection.activeGameObject = manifest.gameObject;
            Say("The manifest is on the player's tablet now.\n\nSave the scene, press Play and press M.");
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
            EditorUtility.DisplayDialog("Manifest tablet", text, "OK");
        }
    }
}
#endif
