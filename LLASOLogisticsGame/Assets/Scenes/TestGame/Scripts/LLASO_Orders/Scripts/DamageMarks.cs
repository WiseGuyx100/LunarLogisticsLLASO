using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LLASO.Orders
{
    // Makes a supply look damaged: cracks and scorch marks on every side. It draws the model's own surface once more with
    // Resources/DamageMarks, so it fits any model, the placeholders as well as the better ones that replace them.
    public static class DamageMarks
    {
        static Shader shader;
        static Texture2D picture;

        // False when it couldn't be made visible. Such a supply must not count as damaged, because nobody could tell.
        public static bool Add(Transform item, Vector3 size)
        {
            if (shader == null) shader = Resources.Load<Shader>("DamageMarks");
            if (picture == null) picture = Resources.Load<Texture2D>("DamageMarksPicture");
            if (shader == null || !shader.isSupported || picture == null) return false;

            // the item's box becomes 0 to 1 in every direction, and that is where the marks are placed
            Matrix4x4 toBox = Matrix4x4.TRS(new Vector3(0.5f, 0f, 0.5f), Quaternion.identity, new Vector3(1f / size.x, 1f / size.y, 1f / size.z)) *
                              item.worldToLocalMatrix;
            Vector2 shift = new Vector2(Random.value, Random.value);
            var parts = new List<MeshFilter>(item.GetComponentsInChildren<MeshFilter>());
            int made = 0;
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
                made++;
            }
            return made > 0;
        }
    }
}
