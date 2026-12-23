#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Lobby
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur. Mipmaps stay on so nothing shimmers.
    public class LobbyTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/LLASO_Lobby/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
