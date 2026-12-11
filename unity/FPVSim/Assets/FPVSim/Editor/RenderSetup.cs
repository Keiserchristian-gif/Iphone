using System.IO;
using FPVSim.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// The render pipeline's settings, applied from code (the pipeline assets under Assets/Settings are not in the
    /// repository): edge smoothing, HDR colour grading, soft shadows, a stronger and wider ambient occlusion and the
    /// haze pass. Also imports the sky panorama and builds its material. The graphics presets (Quality) change
    /// some of these values again at runtime.
    /// </summary>
    public static class RenderSetup
    {
        public const string Art = "Assets/FPVSim/Art";
        const string SkyTexture = Art + "/Sky/himmel_sommer_4k.hdr";
        // materials made here live with the other generated assets (Art holds only what is in the repository)
        const string Generated = "Assets/FPVSim/Generated";
        const string SkyMat = Generated + "/Himmel.mat";
        const string HazeMat = Generated + "/Dunst.mat";

        [MenuItem("FPV Sim/Grafikeinstellungen anwenden")]
        public static void Apply()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) Pipeline(asset);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data != null) Renderer(data);
            }
            AssetDatabase.SaveAssets();
        }

        static void Pipeline(UniversalRenderPipelineAsset a)
        {
            a.supportsHDR = true;
            a.msaaSampleCount = 4;
            a.colorGradingMode = ColorGradingMode.HighDynamicRange;
            a.colorGradingLutSize = 32;
            a.supportsCameraDepthTexture = true;      // haze and water read the scene's depth
            a.supportsCameraOpaqueTexture = true;      // cameras opt in (Look.Setup): the night river mirrors the lit city from it
            var so = new SerializedObject(a);
            Set(so, "m_SoftShadowsSupported", true);
            Set(so, "m_SoftShadowQuality", 3);        // high
            Set(so, "m_SupportsLightCookies", true);  // cloud shadows
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(a);
        }

        static void Renderer(UniversalRendererData data)
        {
            foreach (var f in data.rendererFeatures)
            {
                if (!(f is ScreenSpaceAmbientOcclusion)) continue;
                // out of the box it is a faint 30 cm contact shadow; here it darkens corners, eaves, window
                // recesses and the foot of walls over 1.4 m
                var so = new SerializedObject(f);
                Set(so, "m_Settings.AOMethod", 0);            // blue noise
                Set(so, "m_Settings.Downsample", true);
                // after the opaque pass and from depth alone: the other way round the whole scene (every tree leaf
                // included) is drawn once more just for depth and normals, which cost about a sixth of the frame rate
                Set(so, "m_Settings.AfterOpaque", true);
                Set(so, "m_Settings.Source", 0);              // depth
                Set(so, "m_Settings.NormalSamples", 1);
                Set(so, "m_Settings.Intensity", 1.0f);
                Set(so, "m_Settings.DirectLightingStrength", 0.3f);
                Set(so, "m_Settings.Radius", 1.4f);
                // 12 samples and the depth-aware blur: with 8 samples and the plain blur the noise showed as grain
                // on smooth surfaces like car paint, because after the opaque pass it also lies over sunlit areas.
                // Both run on the half-size image, so they cost little.
                Set(so, "m_Settings.Samples", 0);             // high (12)
                Set(so, "m_Settings.BlurQuality", 0);         // high (bilateral)
                Set(so, "m_Settings.Falloff", 220f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(f);
            }
            Haze(data);
            EditorUtility.SetDirty(data);
        }

        /// <summary>Makes sure the renderer has the haze pass (Shaders/Dunst.shader) with its material.</summary>
        static void Haze(UniversalRendererData data)
        {
            var shader = Shader.Find("FPVSim/Dunst");
            if (shader == null) { Debug.LogWarning("FPV Sim: Shader FPVSim/Dunst fehlt – kein Dunst-Pass"); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(HazeMat));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(HazeMat);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Dunst" };
                AssetDatabase.CreateAsset(mat, HazeMat);
            }
            else if (mat.shader != shader) mat.shader = shader;

            FullScreenPassRendererFeature feature = null;
            foreach (var f in data.rendererFeatures)
                if (f is FullScreenPassRendererFeature fs && f.name == Quality.HazeFeature) feature = fs;
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = Quality.HazeFeature;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                // the same two lists the renderer's inspector fills when a feature is added by hand
                var so = new SerializedObject(data);
                var features = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.fetchColorBuffer = false;            // the pass blends its haze over the image itself
            feature.bindDepthStencilAttachment = false;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.passMaterial = mat;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
        }

        /// <summary>The panorama sky's material (null without the panorama: the caller falls back to a plain sky).</summary>
        public static Material SkyMaterial()
        {
            var shader = Shader.Find("FPVSim/Himmel");
            var imp = AssetImporter.GetAtPath(SkyTexture) as TextureImporter;
            if (shader == null || imp == null) return null;
            if (imp.mipmapEnabled || imp.wrapModeU != TextureWrapMode.Repeat || imp.wrapModeV != TextureWrapMode.Clamp
                || imp.maxTextureSize != 4096 || imp.textureCompression != TextureImporterCompression.CompressedHQ
                || imp.npotScale != TextureImporterNPOTScale.None || imp.textureShape != TextureImporterShape.Texture2D)
            {
                imp.textureShape = TextureImporterShape.Texture2D;
                imp.mipmapEnabled = false;       // sampled at full size; mip maps would draw a seam where it wraps
                imp.wrapModeU = TextureWrapMode.Repeat;
                imp.wrapModeV = TextureWrapMode.Clamp;
                imp.maxTextureSize = 4096;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexture);
            if (tex == null) return null;
            Directory.CreateDirectory(Generated);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyMat);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Himmel" };
                AssetDatabase.CreateAsset(mat, SkyMat);
            }
            else if (mat.shader != shader) mat.shader = shader;
            mat.SetTexture("_MainTex", tex);
            Look.ApplySky(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Set(SerializedObject so, string path, bool v)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning("FPV Sim: Einstellung " + path + " nicht gefunden"); return; }
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v; else p.intValue = v ? 1 : 0;
        }

        static void Set(SerializedObject so, string path, int v)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning("FPV Sim: Einstellung " + path + " nicht gefunden"); return; }
            if (p.propertyType == SerializedPropertyType.Enum) p.enumValueIndex = v;
            else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v != 0;
            else p.intValue = v;
        }

        static void Set(SerializedObject so, string path, float v)
        {
            var p = so.FindProperty(path);
            if (p == null) { Debug.LogWarning("FPV Sim: Einstellung " + path + " nicht gefunden"); return; }
            p.floatValue = v;
        }
    }
}
