#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Warehouse
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur. Mipmaps stay on so nothing shimmers.
    public class WarehouseTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/LLASO_Warehouse_Playable/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
