using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Drone models from Blender (Resources/Drones/&lt;id&gt;/, see FPVSim.Game.BlenderDroneModel):
    ///  * import settings for their FBX files and textures (metres, Unity axes baked in, no cameras/lights/animation;
    ///    *_normal textures as normal maps, *_mask / *_mr linear),
    ///  * before a build, Ensure() writes a .mat asset per material of the model's table into Resources/Drones/&lt;id&gt;/Materials, so the
    ///    URP/Lit variants they need (transparent, normal map, metallic map) are part of the app (same trick as KinoAssets).
    /// </summary>
    public sealed class BlenderDroneAssets : AssetPostprocessor
    {
        static bool IsDroneAsset(string path) => path.Replace('\\', '/').Contains("/Resources/Drones/");

        void OnPreprocessModel()
        {
            if (!IsDroneAsset(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.addCollider = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        void OnPreprocessTexture()
        {
            if (!IsDroneAsset(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 4096;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.anisoLevel = 4;
            if (n.EndsWith("_normal") || n.EndsWith("_n")) ti.textureType = TextureImporterType.NormalMap;
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !(n.EndsWith("_mask") || n.EndsWith("_mr"));
                ti.alphaIsTransparency = n.Contains("blur");
            }
        }

        /// <summary>Writes Materials/&lt;name&gt;.mat for every model folder that has a &lt;id&gt;_model.json table.</summary>
        public static void Ensure()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:TextAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!IsDroneAsset(path) || !path.EndsWith("_model.json")) continue;
                string dir = Path.GetDirectoryName(path).Replace('\\', '/');
                var def = JsonUtility.FromJson<BlenderDroneModel>(File.ReadAllText(path));
                if (def == null || def.materials == null) continue;
                string matDir = dir + "/Materials";
                if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(dir, "Materials");
                foreach (var d in def.materials)
                {
                    if (d == null || string.IsNullOrEmpty(d.name)) continue;
                    var made = BlenderDroneModel.Make(d, tex => string.IsNullOrEmpty(tex) ? null : FindTexture(dir, tex));
                    string mp = matDir + "/" + d.name + ".mat";
                    var old = AssetDatabase.LoadAssetAtPath<Material>(mp);
                    if (old == null) AssetDatabase.CreateAsset(made, mp);
                    else
                    {
                        old.shader = made.shader;
                        old.CopyPropertiesFromMaterial(made);
                        old.shaderKeywords = made.shaderKeywords;
                        old.renderQueue = made.renderQueue;
                        old.SetOverrideTag("RenderType", made.GetTag("RenderType", false));
                        foreach (var pass in new[] { "DepthOnly", "ShadowCaster" }) old.SetShaderPassEnabled(pass, made.GetShaderPassEnabled(pass));
                        EditorUtility.SetDirty(old);
                        Object.DestroyImmediate(made);
                    }
                }
            }
            AssetDatabase.SaveAssets();
        }

        static Texture2D FindTexture(string dir, string file)
        {
            foreach (var ext in new[] { "", ".png", ".jpg", ".tga" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/" + (ext == "" ? file : BlenderDroneModel.StripExt(file) + ext));
                if (t != null) return t;
            }
            return null;
        }
    }
}
