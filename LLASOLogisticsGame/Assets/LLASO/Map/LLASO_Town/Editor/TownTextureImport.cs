#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace LLASO.Town
{
    // Smooth in the distance so far-off bricks and signs don't shimmer. The pixel look is already drawn into the pictures.
    public class TownTextureImport : AssetPostprocessor
    {
        // Plain scenery: no animation, cameras, lights or spare data to carry around.
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/LLASO_Town/Models/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importAnimation = false;
            mi.importBlendShapes = false;
            mi.importCameras = false;
            mi.importLights = false;
        }

        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.Contains("/LLASO_Town/Textures/")) return;
            var ti = (TextureImporter)assetImporter;
            bool colours = p.EndsWith("/tex_palette.png");           // one square per plain colour: must never blend into its neighbours
            ti.filterMode = colours ? FilterMode.Point : FilterMode.Trilinear;
            ti.mipmapEnabled = !colours;
            ti.anisoLevel = colours ? 1 : 8;
            ti.textureCompression = colours ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            ti.npotScale = TextureImporterNPOTScale.ToLarger;
            ti.wrapMode = TextureWrapMode.Repeat;
        }
    }
}
#endif
