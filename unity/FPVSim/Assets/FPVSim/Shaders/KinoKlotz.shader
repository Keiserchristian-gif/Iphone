// Film mode (Runtime/Game/Kino.cs): the buildings as white clay blocks that grow out of the ground, from the middle of the
// city outwards. A plain matt white, lit by the sun (with shadows), the sky and the ambient occlusion pass of the renderer.
//
// What is visible is decided per pixel from the world position: the reveal radius _KinoReveal.z around the centre
// (_KinoReveal.xy) says how far the city has risen; inside it, a wall is drawn up to the height the "growth" has reached
// above the ground (the ground comes from a height texture the film mode bakes from the terrain, _KinoHeight), so the
// edge of the reveal is a ring of houses that are still rising. Beyond the radius nothing is drawn. Cull is off and the
// back faces take the front's colour, so a half grown house is a solid block cut off at the top, not a hollow shell.
//
// Used only in the film mode: the material sits in Resources (Editor/KinoAssets.cs) so the built app keeps the shader.
Shader "FPVSim/KinoKlotz"
{
    Properties
    {
        _BaseColor("Colour", Color) = (0.93, 0.92, 0.89, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
        CBUFFER_END

        // set by Kino.cs
        float4 _KinoReveal;        // x, y: centre (world x, z), z: radius, w: soft width in metres
        float4 _KinoHeightRect;    // x0, z0, 1 / width, 1 / depth of the height texture
        float _KinoMaxGrow;        // metres a fully built house may be tall
        TEXTURE2D(_KinoHeight);    SAMPLER(sampler_KinoHeight);

        // > 0 where the block is drawn
        float KlotzVisible(float3 p)
        {
            float d = length(p.xz - _KinoReveal.xy);
            // a ragged edge instead of a circle
            float wob = sin(p.x * 0.013 + 1.3) * sin(p.z * 0.011 + 0.4) * 0.5 + sin(p.x * 0.037) * sin(p.z * 0.029 + 2.0) * 0.25;
            d += wob * _KinoReveal.w * 0.6;
            float grow = saturate((_KinoReveal.z - d) / max(_KinoReveal.w, 1.0)) * _KinoMaxGrow;
            float2 uv = (p.xz - _KinoHeightRect.xy) * _KinoHeightRect.zw;
            float ground = SAMPLE_TEXTURE2D_LOD(_KinoHeight, sampler_KinoHeight, uv, 0).r;
            // nothing at all while the growth is below half a metre (otherwise ground-level slivers flicker on the clay)
            return (grow < 0.5) ? -1.0 : grow - (p.y - ground) - 0.001;
        }

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                clip(KlotzVisible(i.positionWS));
                half3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(facing, n, -n);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light l = GetMainLight(shadowCoord);
                half3 direct = l.color * (l.shadowAttenuation * saturate(dot(n, l.direction)));
                half3 c = _BaseColor.rgb * (direct + SampleSH(n));
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - o.positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(KlotzVisible(i.positionWS));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            Varyings Vert(Attributes a)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(a.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            half Frag(Varyings i) : SV_Target
            {
                clip(KlotzVisible(i.positionWS));
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
