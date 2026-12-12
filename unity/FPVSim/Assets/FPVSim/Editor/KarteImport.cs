using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Import settings of the map pictures (Textures/Karte/Resources): full 4096 px, mip maps for the zoomed out view, no wrap,
    /// compressed.  Without this the default import would scale them down to 2048 px.  Applied when the files are (re)imported.
    /// </summary>
    public class KarteImport : AssetPostprocessor
    {
        const string Folder = "Assets/FPVSim/Textures/Karte/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.None;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.isReadable = false;
            ti.mipmapEnabled = true;
            ti.streamingMipmaps = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = false;
        }
    }
}
