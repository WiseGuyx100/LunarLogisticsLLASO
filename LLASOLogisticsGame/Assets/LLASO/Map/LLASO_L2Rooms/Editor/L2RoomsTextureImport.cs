#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Rooms
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur.
    public class L2RoomsTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/LLASO_L2Rooms/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
