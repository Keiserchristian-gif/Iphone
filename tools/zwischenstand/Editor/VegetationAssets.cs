using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Assets of the new vegetation (tools/vegetation -> Art/Vegetation/Resources/Vegetation):
    /// the material templates Baum.mat (FPVSim/Baum), BaumImpostor.mat (FPVSim/BaumImpostor) and Bewuchs.mat, so the
    /// shaders are in the built app (the game makes its materials at runtime), and the import settings of the
    /// textures: leaf and impostor atlases keep their alpha coverage in the mipmaps (sprays do not thin out in the
    /// distance) and do not wrap; *_n are normal maps, except the impostor's normals, which the shader decodes itself.
    /// </summary>
    [InitializeOnLoad]
    public static class VegetationAssets
    {
        public const string Dir = "Assets/FPVSim/Art/Vegetation/Resources/Vegetation";

        static VegetationAssets()
        {
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Ensure(); };
        }

        public static void Ensure()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) return;
            Make("Baum", "FPVSim/Baum");
            Make("BaumImpostor", "FPVSim/BaumImpostor");
        }

        static void Make(string name, string shaderName)
        {
            string path = Dir + "/" + name + ".mat";
            var sh = Shader.Find(shaderName);
            if (sh == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && m.shader == sh) return;
            if (m == null)
            {
                m = new Material(sh) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(m, path);
            }
            else { m.shader = sh; EditorUtility.SetDirty(m); }
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>Import settings of the vegetation textures (see <see cref="VegetationAssets"/>).</summary>
    public class VegetationTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Art/Vegetation/")) return;
            var imp = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool normal = name.EndsWith("_n");
            bool atlas = name.StartsWith("laub_") || name.StartsWith("baum_impostor") || name.StartsWith("bewuchs");
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            if (name.StartsWith("baum_impostor") && normal)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 4096;
                return;
            }
            if (normal)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.wrapMode = atlas ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.maxTextureSize = atlas ? 2048 : 1024;
                return;
            }
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            if (atlas)
            {
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;      // the atlases carry colour under their transparent pixels
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = name.StartsWith("baum_impostor") ? 0.5f : 0.45f;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 4096;
            }
            else
            {
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.maxTextureSize = 1024;
            }
        }
    }
}
