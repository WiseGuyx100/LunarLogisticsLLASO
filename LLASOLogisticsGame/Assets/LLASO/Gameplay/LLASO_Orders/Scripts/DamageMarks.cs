using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Orders
{
    // Makes a supply look damaged: its own colors get dark and dirty, and it gets cracks and scorch marks on every side.
    // The dirt always works. For the cracks it draws the model's own surface once more with
    // Resources/DamageMarks, so it fits any model, the placeholders as well as the better ones that replace them.
    public static class DamageMarks
    {
        static Shader shader;
        static Texture2D picture;

        static bool warned;

        public static void Add(Transform item, Vector3 size)
        {
            if (shader == null) shader = Resources.Load<Shader>("DamageMarks");
            if (picture == null) picture = LoadPicture();
            bool cracks = shader != null && shader.isSupported && picture != null;
            Dirty(item, cracks ? new Color(0.62f, 0.52f, 0.45f) : new Color(0.42f, 0.27f, 0.2f));      // without cracks it has to be clearer
            if (!cracks)
            {
                if (!warned) Debug.LogWarning("Damage: the cracks can't be drawn (shader " + (shader == null ? "missing" : shader.isSupported ? "fine" : "doesn't compile") +
                                              ", picture " + (picture == null ? "missing" : "fine") + "). Damaged supplies are only dark brown.");
                warned = true;
                return;
            }

            // the item's box becomes 0 to 1 in every direction, and that is where the marks are placed
            Matrix4x4 toBox = Matrix4x4.TRS(new Vector3(0.5f, 0f, 0.5f), Quaternion.identity, new Vector3(1f / size.x, 1f / size.y, 1f / size.z)) *
                              item.worldToLocalMatrix;
            Vector2 shift = new Vector2(Random.value, Random.value);
            var parts = new List<MeshFilter>(item.GetComponentsInChildren<MeshFilter>());
            foreach (MeshFilter part in parts)
            {
                if (part.sharedMesh == null || part.GetComponent<MeshRenderer>() == null) continue;
                GameObject g = new GameObject("DamageMarks");
                g.layer = part.gameObject.layer;
                g.transform.SetParent(part.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;

                Material m = new Material(shader);
                m.mainTexture = picture;
                m.mainTextureOffset = shift;
                m.SetMatrix("_ToBox", toBox * part.transform.localToWorldMatrix);
                Material[] all = new Material[part.sharedMesh.subMeshCount];
                for (int i = 0; i < all.Length; i++) all[i] = m;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterials = all;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // The picture is a PNG inside a .bytes file, so no texture import settings can get in the way:
        // as a normal .png Unity imported it as a cube map, and then it can't be loaded as a Texture2D.
        static Texture2D LoadPicture()
        {
            TextAsset file = Resources.Load<TextAsset>("DamageMarksImage");
            if (file == null) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "DamageMarks" };
            if (!t.LoadImage(file.bytes)) return null;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Repeat;
            return t;
        }

        // Copies of the materials, so the undamaged supplies keep their colors.
        static void Dirty(Transform item, Color tint)
        {
            foreach (Renderer r in item.GetComponentsInChildren<Renderer>())
            {
                Material[] own = r.sharedMaterials;
                for (int i = 0; i < own.Length; i++)
                {
                    if (own[i] == null) continue;
                    own[i] = new Material(own[i]);
                    foreach (string name in Names)
                        if (own[i].HasProperty(name)) own[i].SetColor(name, own[i].GetColor(name) * tint);
                }
                r.sharedMaterials = own;
            }
        }

        static readonly string[] Names = { "_BaseColor", "_Color" };      // URP, and the built-in pipeline
    }
}
