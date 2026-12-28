#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Orders
{
    // Keeps the pack's pixel textures crisp, like the other LLASO packs. Mipmaps stay on so nothing shimmers.
    public class OrdersTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("/LLASO_Orders/Textures/") && !path.EndsWith("/LLASO_Orders/Resources/DamageMarksPicture.png")) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
