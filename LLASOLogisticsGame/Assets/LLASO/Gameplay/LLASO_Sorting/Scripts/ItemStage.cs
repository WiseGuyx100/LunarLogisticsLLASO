using System.Collections.Generic;
using LLASO.Orders;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LLASO.Sorting
{
    // Takes the picture on Alpha's screen and in the shop: a copy of the supply turns in front of its own little camera, far below the map.
    public class ItemStage
    {
        const float FieldOfView = 28f, DegreesPerSecond = 45f;

        // Two soft lamps, left and right of the camera, so a side that turns past them hardly changes its brightness. Together
        // with the ambient light, which is different in every room (see OfficeLights), they always add up to the same.
        // With one strong lamp every side lit up for a moment.
        const float LampAngle = 50f, LampHeight = 0.35f, LampsAway = 3f, Brightness = 1f, Exposure = 0.79f;

        readonly GameObject root;
        readonly Transform table;
        readonly Camera camera;
        readonly Light[] lamps = new Light[2];
        readonly List<Material> matte = new List<Material>();
        GameObject copy;
        float lampDistance;

        public RenderTexture Picture { get; private set; }

        // Two stages need a different depth, or each would see the other's supply.
        public ItemStage(string name = "Alpha Item Picture (made in Play)", float depth = 300f)
        {
            root = new GameObject(name);
            root.transform.position = Vector3.down * depth;
            table = new GameObject("Turntable").transform;
            table.SetParent(root.transform, false);

            Picture = new RenderTexture(640, 640, 24) { name = name, filterMode = FilterMode.Bilinear };
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.targetTexture = Picture;
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(38, 33, 62, 255);

            camera.depth = -50f;            // before the player's camera, so the picture is ready when the screen is drawn
            camera.GetUniversalAdditionalCameraData().renderShadows = false;     // or the map, far above, could switch the sun on and off

            for (int i = 0; i < lamps.Length; i++)
            {
                lamps[i] = new GameObject("Lamp " + (i + 1)).AddComponent<Light>();
                lamps[i].transform.SetParent(root.transform, false);
                lamps[i].type = LightType.Point;
            }
            root.SetActive(false);
        }

        // Null puts the camera to sleep.
        public void Show(SupplyItem item)
        {
            Clear();
            if (item == null || item.transform.childCount == 0) return;
            Put(Object.Instantiate(item.transform.GetChild(0).gameObject, table), item.size);       // only the looks, no physics
        }

        // Anything else, a CTB for example. "model" has its middle in the middle. Returns the copy that turns.
        public GameObject ShowCopy(GameObject model, Vector3 size)
        {
            Drop();
            GameObject g = Object.Instantiate(model, table);
            g.transform.localPosition = Vector3.up * (size.y / 2f);
            g.transform.localRotation = Quaternion.identity;
            Put(g, size);
            return g;
        }

        // For a supply that isn't in the world yet. It gets the same model as an ordered one.
        public void ShowNew(Supply supply)
        {
            Drop();                         // the camera stays awake from one supply to the next
            GameObject model = new GameObject(supply.id);
            model.transform.SetParent(table, false);
            SupplyItem.AddModel(model.transform, supply);
            Put(model, supply.size);
        }

        public void Clear()
        {
            Drop();
            if (root != null) root.SetActive(false);
        }

        void Drop()
        {
            if (copy != null) Object.Destroy(copy);
            copy = null;
            foreach (Material m in matte) Object.Destroy(m);
            matte.Clear();
            if (table != null) table.localRotation = Quaternion.identity;
        }

        // Without shine, and a little darker, because the sun shines on the top as well. Only this copy: the supply keeps its materials.
        void MakeMatte(GameObject model)
        {
            var made = new Dictionary<Material, Material>();
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetFloat("_PictureOnly", 1f);
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<TMPro.TMP_Text>() != null) continue;         // words look after their own material
                Material[] all = r.sharedMaterials;
                for (int i = 0; i < all.Length; i++)
                {
                    Material old = all[i], m;
                    if (old == null) continue;
                    if (!made.TryGetValue(old, out m))
                    {
                        made[old] = m = new Material(old);
                        matte.Add(m);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
                        if (m.HasProperty("_BaseColor"))
                        {
                            Color c = m.GetColor("_BaseColor");
                            m.SetColor("_BaseColor", new Color(c.r * Exposure, c.g * Exposure, c.b * Exposure, c.a));
                        }
                    }
                    all[i] = m;
                }
                r.sharedMaterials = all;
                r.SetPropertyBlock(block);      // keeps it out of the GPU Resident Drawer, which is meant for things that stay
            }
        }

        // The room's ambient light fades when the player walks through a door, so this is done all the time.
        void SetLamps()
        {
            float room = RenderSettings.ambientMode == AmbientMode.Flat ? RenderSettings.ambientLight.linear.maxColorComponent : 0.3f;
            foreach (Light lamp in lamps) lamp.intensity = Mathf.Max(0.2f, Brightness - room) * lampDistance * lampDistance;
        }

        void Put(GameObject model, Vector3 size)
        {
            copy = model;
            MakeMatte(copy);
            root.SetActive(true);
            copy.transform.localPosition += Vector3.down * (size.y / 2f);

            float radius = size.magnitude / 2f;
            float distance = radius / Mathf.Sin(FieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            Vector3 from = new Vector3(0f, 0.42f, -1f).normalized * distance;
            camera.transform.localPosition = from;
            camera.transform.localRotation = Quaternion.LookRotation(-from);
            lampDistance = distance * LampsAway;                                            // far away, so near and far sides get the same
            for (int i = 0; i < lamps.Length; i++)
            {
                Vector3 to = Quaternion.Euler(0f, i == 0 ? LampAngle : -LampAngle, 0f) * new Vector3(0f, LampHeight, -1f).normalized;
                lamps[i].transform.localPosition = to * lampDistance;
                lamps[i].range = lampDistance * 4f;
            }
            SetLamps();
        }

        public void Turn()
        {
            if (copy == null) return;
            SetLamps();
            table.Rotate(0f, DegreesPerSecond * Time.unscaledDeltaTime, 0f);
        }

        public void Remove()
        {
            Drop();
            if (root != null) Object.Destroy(root);
            Picture.Release();
        }
    }
}
