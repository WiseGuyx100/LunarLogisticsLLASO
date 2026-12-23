#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LLASO.Orders
{
    // Menu: LLASO > Build Shop Deliveries
    //
    // Makes the truck prefab, puts one LLASO_Orders object in the scene, and moves the computer's shop screen from ShopApp to
    // SupplyShop with all its buttons and texts connected. Safe to run again: it keeps the settings changed in the Inspector.
    // The warehouse, the facility and the team's own scripts are not changed. Ctrl+Z undoes the scene part.
    public static class OrdersBuilder
    {
        const string RootName = "LLASO_Orders";
        const string Marker = "/LLASO_Orders/Models/DeliveryTruck_Body.obj";
        const int OldBudget = 5000, RealBudget = 70000000;      // the whole mission costs about 62.6 million at real prices
        static string pack;         // the folder this pack is in

        [MenuItem("LLASO/Build Shop Deliveries")]
        static void Build()
        {
            pack = null;
            foreach (string guid in AssetDatabase.FindAssets("DeliveryTruck_Body"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(Marker)) pack = path.Substring(0, path.Length - "/Models/DeliveryTruck_Body.obj".Length);
            }
            TextAsset csv = pack != null ? AssetDatabase.LoadAssetAtPath<TextAsset>(pack + "/Data/LunarItemCatalog.csv") : null;
            if (csv == null)
            {
                Say("The pack's files weren't found, so nothing was changed.\n\nPut the whole LLASO_Orders folder inside Assets and keep its name.");
                return;
            }

            ShopApp oldShop = InScene<ShopApp>();
            SupplyShop shop = InScene<SupplyShop>();
            if (oldShop == null && shop == null)
            {
                Say("The shop screen (ShopApp) isn't in the open scene, so nothing was changed.\n\nOpen GameTest first.");
                return;
            }
            DeliveryTruck truck = MakeTruck();
            if (truck == null)
            {
                Say("The truck models couldn't be loaded, so nothing was changed.");
                return;
            }

            DeliveryManager manager = InScene<DeliveryManager>();
            if (manager == null)
            {
                GameObject root = new GameObject(RootName);
                Undo.RegisterCreatedObjectUndo(root, "Build Shop Deliveries");
                manager = root.AddComponent<DeliveryManager>();
            }
            Undo.RecordObject(manager, "Build Shop Deliveries");
            manager.truckPrefab = truck;
            EditorUtility.SetDirty(manager);

            if (oldShop != null) shop = TakeOver(oldShop, shop);
            Undo.RecordObject(shop, "Build Shop Deliveries");
            shop.catalog = csv;
            if (shop.budget <= OldBudget) shop.budget = RealBudget;
            EditorUtility.SetDirty(shop);
            TallButton(shop.minusButton);
            TallButton(shop.plusButton);

            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            Selection.activeGameObject = manager.gameObject;
            bool warehouse = GameObject.Find(manager.warehouseName + "/BeltPaths") != null;
            Say("The shop now sells " + SupplyCatalog.Read(csv).Count + " supplies, and trucks deliver them.\n\n" +
                (warehouse ? "Save the scene, press Play and order something." :
                             manager.warehouseName + " isn't in the scene yet. Run LLASO > Build Warehouse, then press Play."));
        }

        // ---------- the shop screen ----------

        static SupplyShop TakeOver(ShopApp old, SupplyShop shop)
        {
            if (shop == null) shop = Undo.AddComponent<SupplyShop>(old.gameObject);
            Undo.RecordObject(shop, "Build Shop Deliveries");
            shop.mainPanels = old.mainPanels;
            shop.shopApp = old.shopApp;
            shop.openButton = old.openButton;
            shop.backButton = old.backButton;
            shop.mainGroup = old.mainGroup;
            shop.shopGroup = old.shopGroup;
            shop.itemButtonPrefab = old.itemButtonPrefab;
            shop.itemListContent = old.itemListContent;
            shop.selectedNameText = old.selectedNameText;
            shop.selectedSwatch = old.selectedSwatch;
            shop.priceText = old.priceText;
            shop.quantityText = old.quantityText;
            shop.totalText = old.totalText;
            shop.statusText = old.statusText;
            shop.fundsText = old.fundsText;
            shop.minusButton = old.minusButton;
            shop.plusButton = old.plusButton;
            shop.purchaseButton = old.purchaseButton;
            shop.useBudget = old.useBudget;
            shop.maxItemsPerOrder = old.maxQuantity;
            shop.fadeOutTime = old.fadeOutTime;
            shop.fadeInTime = old.fadeInTime;
            shop.startScale = old.startScale;
            foreach (TMP_Text t in old.shopApp.GetComponentsInChildren<TMP_Text>(true))
                if (t.name == "LogTitle") shop.listTitle = t;
            Undo.DestroyObjectImmediate(old);       // both would answer the same buttons
            return shop;
        }

        // The - and + buttons had no height of their own, so they were only a few pixels tall.
        static void TallButton(Button b)
        {
            LayoutElement e = b != null ? b.GetComponent<LayoutElement>() : null;
            if (e == null || e.preferredHeight > 0f) return;
            Undo.RecordObject(e, "Build Shop Deliveries");
            e.preferredHeight = 80f;
            EditorUtility.SetDirty(e);
        }

        // ---------- the truck prefab ----------

        static DeliveryTruck MakeTruck()
        {
            GameObject g = new GameObject("DeliveryTruck");
            var solid = new List<Material>();
            var faded = new List<Material>();
            Transform body = Part(g.transform, "DeliveryTruck_Body", "Body", Vector3.zero, solid, faded);
            Transform door = Part(g.transform, "DeliveryTruck_Door", "Door", new Vector3(0f, 4.04f, 0f), solid, faded);
            Transform ramp = Part(g.transform, "DeliveryTruck_Ramp", "Ramp", new Vector3(0f, DeliveryTruck.BedHeight, 0f), solid, faded);
            DeliveryTruck result = null;
            if (body != null && door != null && ramp != null)
            {
                Box(g, new Vector3(0f, 2.05f, -8.08f), new Vector3(2.6f, 4.1f, 16.15f));       // closed, so nobody ends up inside
                Box(g, new Vector3(0f, 1.95f, -18f), new Vector3(2.4f, 3.1f, 2.4f));
                DeliveryTruck t = g.AddComponent<DeliveryTruck>();
                t.door = door;
                t.ramp = ramp;
                t.solid = solid.ToArray();
                t.faded = faded.ToArray();
                Folder("Prefabs");
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(g, pack + "/Prefabs/DeliveryTruck.prefab");
                result = saved != null ? saved.GetComponent<DeliveryTruck>() : null;
            }
            Object.DestroyImmediate(g);
            AssetDatabase.SaveAssets();
            return result;
        }

        static Transform Part(Transform parent, string model, string name, Vector3 position, List<Material> solid, List<Material> faded)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(pack + "/Models/" + model + ".obj");
            if (source == null) return null;
            GameObject part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(source, part.transform);
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material normal = Copy(mats[i], false);
                    if (!solid.Contains(normal))
                    {
                        solid.Add(normal);
                        faded.Add(Copy(mats[i], true));
                    }
                    mats[i] = normal;
                }
                r.sharedMaterials = mats;
            }
            return part.transform;
        }

        static void Box(GameObject g, Vector3 center, Vector3 size)
        {
            BoxCollider b = g.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
        }

        static Material Copy(Material source, bool seeThrough)
        {
            Texture tex = source != null ? source.mainTexture : null;
            string name = "OR_" + (tex != null ? tex.name : "plain") + (seeThrough ? "_Fade" : "");
            Folder("Materials");
            string path = pack + "/Materials/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;

            bool urp = GraphicsSettings.currentRenderPipeline != null;
            m = new Material(Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard"));
            m.mainTexture = tex;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            if (name.Contains("glow"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", Color.white * 1.4f);
            }
            if (seeThrough)
            {
                // it still writes depth, so the truck fades as one solid shape instead of showing its insides
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWriteControl", 1f);
                m.SetFloat("_ZWrite", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_BlendModePreserveSpecular", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void Folder(string name)
        {
            if (!AssetDatabase.IsValidFolder(pack + "/" + name)) AssetDatabase.CreateFolder(pack, name);
        }

        // ---------- small helpers ----------

        // The computer's screen can be switched off in the scene, so inactive objects count too.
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
            EditorUtility.DisplayDialog("Shop deliveries", text, "OK");
        }
    }
}
#endif
