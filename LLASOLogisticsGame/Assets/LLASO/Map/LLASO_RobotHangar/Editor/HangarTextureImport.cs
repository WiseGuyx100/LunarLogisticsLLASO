#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.RobotHangar
{
    // Keeps the pack's pixel textures crisp: point filtering, no compression blur. Mipmaps stay on so nothing shimmers.
    public class HangarTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            bool onScreen = p.Contains("/LLASO_RobotHangar/Resources/Research/");       // also for a picture that is put in there later
            if (!onScreen && !p.Contains("/LLASO_RobotHangar/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = !onScreen;
            ti.wrapMode = onScreen ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (!onScreen) return;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
        }
    }
}
#endif
