// New city trees (tools/vegetation, Game/TreeField.cs): bark and sprays of leaves of the Blender trees, drawn
// GPU-instanced. Wind per vertex (BaumCommon.hlsl): the trunk bends little, branches swing with their own phase,
// leaves flutter; every tree has its own phase. Levels of detail blend by distance with a dither (_LodRange per draw).
// Vertex colour: r = how open to the sky (dark inside the crown), g = sway (0 trunk .. 1 twig tip), b = branch
// phase, a = leaf flutter. In the far levels wood and leaves share this material: wood has u shifted by 2 (no
// alpha cut, colour from the bark swatch of the leaf atlas).
Shader "FPVSim/Baum"
{
    Properties
    {
        [MainTexture] _BaseMap("Farbe (Alpha = Blatt)", 2D) = "white" {}
        [MainColor] _BaseColor("Tönung", Color) = (1, 1, 1, 1)
        [NoScaleOffset][Normal] _BumpMap("Normalen", 2D) = "bump" {}
        _BumpScale("Normalenstärke", Float) = 1
        _Cutoff("Alpha-Schwelle (0 = Rinde)", Range(0, 1)) = 0.45
        _Translucency("Durchscheinen", Range(0, 2)) = 1
        _TransColor("Durchscheinendes Licht", Color) = (1, 0.93, 0.5, 1)
        _Gloss("Glanz", Range(0, 1)) = 0.25
        _TintVar("Farbstreuung je Baum", Range(0, 0.3)) = 0.12
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
        [Toggle] _AlphaToMask("Weiche Kanten mit MSAA", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #define _ALPHATEST_ON 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "BaumCommon.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _TransColor;
            half _BumpScale;
            half _Cutoff;
            half _Translucency;
            half _Gloss;
            half _TintVar;
            half _Cull;
            half _AlphaToMask;
        CBUFFER_END
        float _TreeTop;   // model height of the drawn tree type (per draw)

        struct TreeVert { float3 positionWS; float3 origin; float dist; float heightRel; float scaleY; };

        TreeVert TreeTransform(float3 positionOS, float3 normalWS, half4 color)
        {
            TreeVert o;
            float4x4 m = GetObjectToWorldMatrix();
            o.origin = float3(m._m03, m._m13, m._m23);
            o.scaleY = length(float3(m._m01, m._m11, m._m21));
            o.heightRel = saturate(positionOS.y / max(_TreeTop, 1.0));
            float3 p = TransformObjectToWorld(positionOS);
            p += TreeWind(p, o.origin, _TreeTop * o.scaleY, o.heightRel, color.g, color.b, color.a, normalWS);
            o.positionWS = p;
            o.dist = distance(_WorldSpaceCameraPos.xyz, o.origin);
            return o;
        }

        // wood of the far levels: u shifted by 2
        bool IsWood(float2 uv) { return uv.x > 1.5; }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull[_Cull]
            ZWrite On
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #if defined(_SHADOWS_SOFT) || defined(_SHADOWS_SOFT_MEDIUM) || defined(_SHADOWS_SOFT_HIGH)
                #undef _SHADOWS_SOFT
                #undef _SHADOWS_SOFT_MEDIUM
                #undef _SHADOWS_SOFT_HIGH
                #define _SHADOWS_SOFT_LOW 1
            #endif
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                half4 color : TEXCOORD4;
                half fogFactor : TEXCOORD5;
                float2 lod : TEXCOORD6;     // x = distance to the tree, y = tint of this tree
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                TreeVert tv = TreeTransform(input.positionOS.xyz, n, input.color);
                o.positionWS = tv.positionWS;
                o.positionCS = LodCulled(tv.dist) ? float4(0, 0, 2, 1) : TransformWorldToHClip(tv.positionWS);
                o.normalWS = n;
                o.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.uv = input.uv;
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.lod = float2(tv.dist, TreePhase(tv.origin) / 6.2831);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                LodClip(input.lod.x, input.positionCS);
                bool wood = IsWood(input.uv);
                float2 uv = wood ? input.uv - float2(2, 0) : input.uv;
                if (_Cutoff <= 0.0) uv = TRANSFORM_TEX(uv, _BaseMap);    // bark tiles
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half alpha = 1.0;
                if (_Cutoff > 0.0 && !wood) alpha = AlphaClip(tex.a, _Cutoff);

                half3 n0 = normalize(input.normalWS);
                half3 N = n0;
                if (!wood)
                {
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                    half3 tg = input.tangentWS.xyz - n0 * dot(input.tangentWS.xyz, n0);
                    tg *= rsqrt(max(dot(tg, tg), 1e-5));
                    half3 bt = cross(n0, tg) * input.tangentWS.w;
                    N = normalize(nTS.x * tg + nTS.y * bt + nTS.z * n0);
                }
                half3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 L = sun.direction;
                half shadow = sun.shadowAttenuation;
                half open = input.color.r;
                // every tree a little different: lighter, darker, yellower, bluer
                half tv = input.lod.y * 2.0 - 1.0;
                half3 tint = _Cutoff > 0.0 ? half3(1.0 + tv * _TintVar * 0.6, 1.0 + tv * _TintVar * 0.25, 1.0 - tv * _TintVar) : half3(1, 1, 1);
                half3 albedo = tex.rgb * _BaseColor.rgb * tint;
                bool leaf = _Cutoff > 0.0 && !wood;

                half ndl = dot(N, L);
                half wrap = leaf ? saturate((ndl + 0.35) / 1.35) : saturate(ndl);
                half3 direct = albedo * sun.color * (wrap * shadow * lerp(0.5, 1.0, open));
                half towards = saturate(dot(V, -L));
                half through = leaf ? _Translucency * (0.45 * saturate(0.4 - ndl) + 0.85 * towards * towards * towards) : 0.0;
                half3 trans = albedo * _TransColor.rgb * sun.color * (through * lerp(0.4, 1.0, shadow) * lerp(0.55, 1.0, open));
                half3 ambient = lerp(SampleSH(N), SampleSH(half3(0, 1, 0)), leaf ? 0.35 : 0.15) * albedo * lerp(0.28, 1.0, open);
                half3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), leaf ? 28.0 : 12.0) * _Gloss * 0.35 * shadow * open * saturate(ndl * 4.0);

                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                    ambient *= ssao.indirectAmbientOcclusion;
                    direct *= ssao.directAmbientOcclusion;
                #endif
                half3 color = direct + trans + ambient + sun.color * spec;
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float dist : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                TreeVert tv = TreeTransform(input.positionOS.xyz, normalWS, input.color);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - tv.positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(tv.positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = LodCulled(tv.dist) ? float4(0, 0, 2, 1) : positionCS;
                o.uv = input.uv;
                o.dist = tv.dist;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                LodClipShadow(input.dist);
                bool wood = IsWood(input.uv);
                if (_Cutoff > 0.0 && !wood) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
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
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float dist : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                TreeVert tv = TreeTransform(input.positionOS.xyz, TransformObjectToWorldNormal(input.normalOS), input.color);
                o.positionCS = LodCulled(tv.dist) ? float4(0, 0, 2, 1) : TransformWorldToHClip(tv.positionWS);
                o.uv = input.uv;
                o.dist = tv.dist;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                LodClip(input.dist, input.positionCS);
                if (_Cutoff > 0.0 && !IsWood(input.uv)) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half3 normalWS : TEXCOORD1; float dist : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = TransformObjectToWorldNormal(input.normalOS);
                TreeVert tv = TreeTransform(input.positionOS.xyz, n, input.color);
                o.positionCS = LodCulled(tv.dist) ? float4(0, 0, 2, 1) : TransformWorldToHClip(tv.positionWS);
                o.normalWS = n;
                o.uv = input.uv;
                o.dist = tv.dist;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                LodClip(input.dist, input.positionCS);
                if (_Cutoff > 0.0 && !IsWood(input.uv)) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
