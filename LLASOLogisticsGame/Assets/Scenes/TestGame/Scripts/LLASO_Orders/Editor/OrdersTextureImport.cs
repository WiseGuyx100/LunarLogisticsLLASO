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
            if (!assetPath.Replace('\\', '/').Contains("/LLASO_Orders/Textures/")) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
