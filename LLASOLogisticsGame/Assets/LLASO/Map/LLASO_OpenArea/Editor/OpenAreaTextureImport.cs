#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.OpenArea
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur.
    public class OpenAreaTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/LLASO_OpenArea/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
