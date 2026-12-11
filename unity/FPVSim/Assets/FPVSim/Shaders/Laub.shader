// Trees: leaf cards, the crown's dark core and the bark, all moved by the same wind.
// Vertex colour: r = how open to the sky (1 at the crown's outside, dark inside), g = tint variation per spray,
// b = flutter phase, a = flutter weight (0 on the bark). Leaf cards are alpha-cut (soft edges with MSAA), lit from
// both sides with the crown's rounded normals, and let sunlight shine through.
Shader "FPVSim/Laub"
{
    Properties
    {
        [MainTexture] _BaseMap("Farbe (Alpha = Blatt)", 2D) = "white" {}
        [MainColor] _BaseColor("Tönung", Color) = (1, 1, 1, 1)
        [NoScaleOffset][Normal] _BumpMap("Normalen", 2D) = "bump" {}
        _BumpScale("Normalenstärke", Float) = 1
        // a second bark with its normals, only stored here: TreeField gives it to one tree variant as _BaseMap/_BumpMap
        [NoScaleOffset] _AltMap("Zweite Rinde (Platane)", 2D) = "white" {}
        [NoScaleOffset][Normal] _AltBump("Zweite Rinde: Normalen", 2D) = "bump" {}
        _Cutoff("Alpha-Schwelle (0 = aus)", Range(0, 1)) = 0
        _Translucency("Durchscheinen", Range(0, 2)) = 0
        _TransColor("Durchscheinendes Licht", Color) = (1, 0.93, 0.42, 1)
        _Gloss("Glanz", Range(0, 1)) = 0.2
        _Wind("Wind: Schwanken m, Flattern m", Vector) = (0.07, 0.02, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Toggle] _AlphaToMask("Weiche Kanten mit MSAA", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        // URP only declares its alpha-clip helpers (soft edges with MSAA) when this is defined
        #define _ALPHATEST_ON 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _TransColor;
            float4 _Wind;
            half _BumpScale;
            half _Cutoff;
            half _Translucency;
            half _Gloss;
            half _Cull;
            half _AlphaToMask;
        CBUFFER_END

        // The whole tree leans with slow gusts (more the higher up), the leaves flutter on top of that.
        float3 WindOffset(float3 positionWS, float heightOS, half4 color)
        {
            float4x4 m = GetObjectToWorldMatrix();
            float3 origin = float3(m._m03, m._m13, m._m23);
            float scale = length(float3(m._m01, m._m11, m._m21));
            float phase = dot(origin.xz, float2(0.37, 0.23));
            float t = _Time.y;
            float h = saturate(heightOS * 0.1);
            float2 gust = float2(sin(t * 0.9 + phase) + 0.5 * sin(t * 2.1 + phase * 1.7), cos(t * 0.7 + phase * 1.3));
            float3 sway = float3(gust.x, 0.0, gust.y) * (_Wind.x * h * h * scale);
            float p = color.b * 40.0;
            float3 flutter = float3(sin(t * 3.1 + p + positionWS.x * 1.3), sin(t * 2.3 + p * 0.8 + positionWS.z), sin(t * 2.7 + p * 0.6 + positionWS.y));
            return sway + flutter * (_Wind.y * color.a * scale);
        }

        half LeafAlpha(float2 uv)
        {
            return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a;
        }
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
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            // Leaves lie many deep in front of each other, and every layer is shaded. The 16-tap soft shadow of the
            // "high" setting cannot be told from the 4-tap one on them, so they always take the 4-tap one.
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += WindOffset(positionWS, input.positionOS.y, input.color);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half alpha = 1.0;
                if (_Cutoff > 0.0) alpha = AlphaClip(tex.a, _Cutoff);

                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 n0 = normalize(input.normalWS);
                // (trunks and cores drawn with the leaves have no usable tangent: they keep the plain normal)
                half3 tg = input.tangentWS.xyz - n0 * dot(input.tangentWS.xyz, n0);
                tg *= rsqrt(max(dot(tg, tg), 1e-5));
                half3 bt = cross(n0, tg) * input.tangentWS.w;
                half3 N = normalize(nTS.x * tg + nTS.y * bt + nTS.z * n0);
                half3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 L = sun.direction;
                half shadow = sun.shadowAttenuation;
                half open = input.color.r;                                      // 1 outside, dark inside the crown
                half3 albedo = tex.rgb * _BaseColor.rgb * lerp(0.84, 1.14, input.color.g);

                half ndl = dot(N, L);
                half wrap = saturate((ndl + 0.3) / 1.3);
                half3 direct = albedo * sun.color * (wrap * shadow * lerp(0.55, 1.0, open));
                // sunlight through the leaves: on the side away from the sun, brightest looking towards the sun
                half towards = saturate(dot(V, -L));
                half through = _Translucency * (0.5 * saturate(0.4 - ndl) + 0.85 * towards * towards * towards);
                half3 trans = albedo * _TransColor.rgb * sun.color * (through * lerp(0.45, 1.0, shadow) * lerp(0.6, 1.0, open));
                // light from the sky, part of it scattered around inside the crown
                half3 ambient = lerp(SampleSH(N), SampleSH(half3(0, 1, 0)), 0.35) * albedo * lerp(0.3, 1.0, open);
                // a little gloss on the leaves' upper sides
                half3 H = normalize(L + V);
                half spec = pow(saturate(dot(N, H)), 28.0) * _Gloss * 0.35 * shadow * open * saturate(ndl * 4.0);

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
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += WindOffset(positionWS, input.positionOS.y, input.color);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Cutoff > 0.0) clip(LeafAlpha(input.uv) - _Cutoff);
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += WindOffset(positionWS, input.positionOS.y, input.color);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Cutoff > 0.0) clip(LeafAlpha(input.uv) - _Cutoff);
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += WindOffset(positionWS, input.positionOS.y, input.color);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Cutoff > 0.0) clip(LeafAlpha(input.uv) - _Cutoff);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
