#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Exterior
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur. The chain-link keeps its alpha.
    public class ExteriorTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/LLASO_Exterior/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Repeat;
            if (p.EndsWith("tex_chainlink.png"))
            {
                ti.alphaIsTransparency = true;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.mipmapEnabled = false;
            }
        }
    }
}
#endif
