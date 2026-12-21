#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Office
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur.
    public class OfficeTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/LLASO_Office/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = false;
        }
    }
}
#endif
