// The city's terrain: URP's terrain shader with its own forward pass (GelaendeForward.hlsl), which draws all grounds
// in one pass with firm borders and lays them like the street surfaces. Shadow and depth passes are URP's.
// The weights and scans are set on the material by CityImporter; the terrain engine's own layer textures
// (_Control, _Splat0..3) are not used for the picture.
Shader "FPVSim/Gelaende"
{
    Properties
    {
        _CtlA("Weights: aerial image, paving, lawn, asphalt", 2D) = "red" {}
        _CtlB("Weights: rock, lawn, earth, -", 2D) = "black" {}
        _Ortho("Aerial image", 2D) = "grey" {}
        _ScanP("Paving", 2D) = "grey" {}
        [Normal] _ScanPn("Paving normal", 2D) = "bump" {}
        _ScanG("Lawn", 2D) = "grey" {}
        [Normal] _ScanGn("Lawn normal", 2D) = "bump" {}
        _ScanGw("Lawn, worn", 2D) = "grey" {}
        _ScanA("Asphalt", 2D) = "grey" {}
        [Normal] _ScanAn("Asphalt normal", 2D) = "bump" {}
        _ScanAw("Asphalt, worn", 2D) = "grey" {}
        _ScanR("Rock", 2D) = "grey" {}
        [Normal] _ScanRn("Rock normal", 2D) = "bump" {}
        _ScanE("Earth", 2D) = "grey" {}
        [Normal] _ScanEn("Earth normal", 2D) = "bump" {}
        _NoiseMap("Four soft noises", 2D) = "grey" {}
        _LookP("Paving: 1/m, turned copy, variation, gloss", Vector) = (0.4, 0, 1, 0.6)
        _LookG("Lawn", Vector) = (0.5, 1, 1, 0.2)
        _LookA("Asphalt", Vector) = (0.45, 1, 1, 0.5)
        _LookR("Rock", Vector) = (0.11, 1, 1, 0.3)
        _LookE("Earth", Vector) = (0.33, 1, 1, 0.2)
        _TintP("Paving: tint, smoothness", Vector) = (1, 1, 1, 0.18)
        _TintG("Lawn", Vector) = (1, 1, 1, 0.08)
        _TintA("Asphalt", Vector) = (1, 1, 1, 0.2)
        _TintR("Rock", Vector) = (1, 1, 1, 0.1)
        _TintE("Earth", Vector) = (1, 1, 1, 0.06)
        _MeanP("Paving: mean, 1/m worn, worn amount, worn brightness", Vector) = (0.3, 1, 0, 1)
        _MeanG("Lawn", Vector) = (0.14, 1, 0, 1)
        _MeanA("Asphalt", Vector) = (0.18, 1, 0, 1)
        _MeanR("Rock", Vector) = (0.26, 1, 0, 1)
        _MeanE("Earth", Vector) = (0.2, 1, 0, 1)
        _Bumps("Normal strength: paving, lawn, asphalt, rock", Vector) = (1, 1, 1, 1)
        _BumpE("Normal strength: earth", Vector) = (1, 0, 0, 0)
        _Kanten("Borders: relief, width, 1/m per weight pixel", Vector) = (0.22, 0.05, 0.9, 0)

        // set by the terrain engine
        [HideInInspector] [PerRendererData] _NumLayersCount("Total Layer Count", Float) = 1.0
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3("Layer 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Splat0("Layer 0 (R)", 2D) = "grey" {}
        [HideInInspector] _Normal3("Normal 3 (A)", 2D) = "bump" {}
        [HideInInspector] _Normal2("Normal 2 (B)", 2D) = "bump" {}
        [HideInInspector] _Normal1("Normal 1 (G)", 2D) = "bump" {}
        [HideInInspector] _Normal0("Normal 0 (R)", 2D) = "bump" {}
        [HideInInspector] _Mask3("Mask 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Mask2("Mask 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Mask1("Mask 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Mask0("Mask 0 (R)", 2D) = "grey" {}
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Main Color", Color) = (1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("Holes Map (RGB)", 2D) = "white" {}
    }

    HLSLINCLUDE
    #pragma multi_compile_fragment __ _ALPHATEST_ON
    ENDHLSL

    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "False" "TerrainCompatible" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex SplatmapVert
            #pragma fragment GelaendeFragment

            #define _METALLICSPECGLOSSMAP 1
            #define _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A 1
            // the scans always carry normal maps
            #define _NORMALMAP 1

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fragment _ LIGHTMAP_BICUBIC_SAMPLING
            #pragma multi_compile_fragment _ REFLECTION_PROBE_ROTATION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile_fragment _ DEBUG_DISPLAY
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "GelaendeForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }

        // for the ambient occlusion: the terrain's own normals, without the scans' relief
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalOnlyVertex
            #pragma fragment DepthNormalOnlyFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitDepthNormalsPass.hlsl"
            ENDHLSL
        }

        UsePass "Hidden/Nature/Terrain/Utilities/PICKING"
    }

    // from the fifth layer on the terrain engine draws this shader over the first pass: nothing, here
    Dependency "AddPassShader" = "Hidden/FPVSim/GelaendeLeer"
    Dependency "BaseMapShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)"
    Dependency "BaseMapGenShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Gen)"

    Fallback "Hidden/Universal Render Pipeline/FallbackError"
}
