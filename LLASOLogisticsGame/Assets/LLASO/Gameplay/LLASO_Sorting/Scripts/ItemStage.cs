using LLASO.Orders;
using UnityEngine;

namespace LLASO.Sorting
{
    // Takes the picture on Alpha's screen: a copy of the supply turns in front of its own little camera, far below the map.
    public class ItemStage
    {
        static readonly Vector3 Place = new Vector3(0f, -300f, 0f);
        const float FieldOfView = 28f, DegreesPerSecond = 45f;

        readonly GameObject root;
        readonly Transform table;
        readonly Camera camera;
        GameObject copy;

        public RenderTexture Picture { get; private set; }

        public ItemStage()
        {
            root = new GameObject("Alpha Item Picture (made in Play)");
            root.transform.position = Place;
            table = new GameObject("Turntable").transform;
            table.SetParent(root.transform, false);

            Picture = new RenderTexture(640, 640, 24) { name = "AlphaItem", filterMode = FilterMode.Bilinear };
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.targetTexture = Picture;
            camera.fieldOfView = FieldOfView;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(38, 33, 62, 255);

            Light light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(camera.transform, false);
            light.type = LightType.Point;
            light.range = 12f;
            root.SetActive(false);
        }

        // Null puts the camera to sleep.
        public void Show(SupplyItem item)
        {
            if (copy != null) Object.Destroy(copy);
            copy = null;
            if (item == null || item.transform.childCount == 0)
            {
                root.SetActive(false);
                return;
            }
            root.SetActive(true);
            table.localRotation = Quaternion.identity;
            copy = Object.Instantiate(item.transform.GetChild(0).gameObject, table);        // only the looks, no physics
            copy.transform.localPosition += Vector3.down * (item.size.y / 2f);

            float radius = item.size.magnitude / 2f;
            float distance = radius / Mathf.Sin(FieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
            Vector3 from = new Vector3(0f, 0.42f, -1f).normalized * distance;
            camera.transform.localPosition = from;
            camera.transform.localRotation = Quaternion.LookRotation(-from);
            Light light = camera.GetComponentInChildren<Light>();
            light.transform.localPosition = new Vector3(-0.35f, 0.35f, 0f) * distance;
            light.intensity = 1.2f * distance * distance;                                   // the same brightness for big and small things
        }

        public void Turn()
        {
            if (copy != null) table.Rotate(0f, DegreesPerSecond * Time.unscaledDeltaTime, 0f);
        }

        public void Remove()
        {
            if (root != null) Object.Destroy(root);
            Picture.Release();
        }
    }
}
