// Far trees (Game/TreeField.cs): one camera-facing card per tree in static meshes of 200 m blocks (one draw call
// per block). The card shows the tree's Blender rendering from the side the camera looks from: 8 views around the
// tree, the two nearest blended. Colour = albedo with the crown's own shade, normal map = the view's normals, so
// the far tree is lit like the near one. Blends in from the last level with the same dither (_LodRange).
// Vertex: position = the tree's root (world), uv0 = corner (0..1), uv1 = (card size, card bottom) in metres,
// uv2 = (rotation of the tree in radians, first atlas column, atlas row, tint 0..1).
Shader "FPVSim/BaumImpostor"
{
    Properties
    {
        [MainTexture] _BaseMap("Ansichten (Farbe, Alpha)", 2D) = "white" {}
        [NoScaleOffset] _NormalMap("Ansichten (Normalen)", 2D) = "bump" {}
        _BaseColor("Tönung", Color) = (1, 1, 1, 1)
        _Grid("Spalten, Zeilen, Ansichten", Vector) = (16, 12, 8, 0)
        _Cutoff("Alpha-Schwelle", Range(0, 1)) = 0.5
        _Translucency("Durchscheinen", Range(0, 2)) = 0.6
        _TransColor("Durchscheinendes Licht", Color) = (1, 0.93, 0.5, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "BaumCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _Grid;
            half _Cutoff;
            half _Translucency;
            half4 _TransColor;
        CBUFFER_END

        struct Attributes
        {
            float3 root : POSITION;
            float2 corner : TEXCOORD0;
            float2 card : TEXCOORD1;
            float4 info : TEXCOORD2;
        };

        struct Card
        {
            float3 positionWS; float3 right; float3 toCam; float dist;
            float2 uvA; float2 uvB; float blend;
        };

        Card MakeCard(Attributes v)
        {
            Card c;
            float3 d = _WorldSpaceCameraPos.xyz - v.root;
            c.dist = length(d);
            float2 h = d.xz;
            float hl = length(h);
            h = hl > 1e-3 ? h / hl : float2(1, 0);
            c.toCam = float3(h.x, 0, h.y);
            c.right = float3(-h.y, 0, h.x);
            float S = v.card.x;
            float3 p = v.root + c.right * (v.corner.x - 0.5) * S + float3(0, v.card.y + v.corner.y * S, 0);
            // a gentle sway of the card's top with the wind
            float ph = TreePhase(v.root);
            float2 wd = _FPVWind.xz;
            p.xz += wd * (v.corner.y * v.corner.y * S * 0.01 * _FPVWind.w * (0.7 + 0.3 * sin(_Time.y * 0.9 + ph)));
            // pull the card a little towards the camera so it does not cut into the ground or a wall behind it
            p += c.toCam * min(S * 0.15, 2.0);
            c.positionWS = p;
            // view in the tree's own frame: which of the 8 renderings, and the next one
            float rot = v.info.x;
            float lx = h.x * cos(rot) - h.y * sin(rot);
            float lz = h.x * sin(rot) + h.y * cos(rot);
            float a = atan2(lz, lx);
            float frames = _Grid.z;
            float f = frac(a / 6.2831853) * frames;
            float f0 = floor(f);
            c.blend = f - f0;
            float f1 = fmod(f0 + 1, frames);
            float2 cell = 1.0 / _Grid.xy;
            float row = v.info.z;
            c.uvA = float2((v.info.y + f0 + v.corner.x) * cell.x, 1.0 - (row + 1.0 - v.corner.y) * cell.y);
            c.uvB = float2((v.info.y + f1 + v.corner.x) * cell.x, c.uvA.y);
            return c;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 right : TEXCOORD2;
                float3 toCam : TEXCOORD3;
                float3 misc : TEXCOORD4;   // blend, distance, tint
                half fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                Card c = MakeCard(v);
                o.positionWS = c.positionWS;
                o.positionCS = LodCulled(c.dist) ? float4(0, 0, 2, 1) : TransformWorldToHClip(c.positionWS);
                o.uv = float4(c.uvA, c.uvB);
                o.right = c.right; o.toCam = c.toCam;
                o.misc = float3(c.blend, c.dist, v.info.w);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                LodClip(i.misc.y, i.positionCS);
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy);
                half4 b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw);
                half4 tex = lerp(a, b, i.misc.x);
                clip(tex.a - _Cutoff);
                half3 na = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv.xy).xyz;
                half3 nb = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv.zw).xyz;
                half3 nc = lerp(na, nb, i.misc.x) * 2.0 - 1.0;
                half3 N = normalize(nc.x * i.right + nc.y * half3(0, 1, 0) + nc.z * i.toCam);
                half tv = i.misc.z * 2.0 - 1.0;
                half3 albedo = tex.rgb * _BaseColor.rgb * half3(1.0 + tv * 0.07, 1.0 + tv * 0.03, 1.0 - tv * 0.12);
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(N, sun.direction);
                half wrap = saturate((ndl + 0.35) / 1.35);
                half towards = saturate(dot(V, -sun.direction));
                half3 direct = albedo * sun.color * wrap * sun.shadowAttenuation;
                half3 trans = albedo * _TransColor.rgb * sun.color * _Translucency * 0.85 * towards * towards * towards;
                half3 ambient = lerp(SampleSH(N), SampleSH(half3(0, 1, 0)), 0.35) * albedo;
                half3 color = MixFog(direct + trans + ambient, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float2 misc : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                Card c = MakeCard(v);
                o.positionCS = LodCulled(c.dist) ? float4(0, 0, 2, 1) : TransformWorldToHClip(c.positionWS);
                o.uv = float4(c.uvA, c.uvB);
                o.misc = float2(c.blend, c.dist);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                LodClip(i.misc.y, i.positionCS);
                half a = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).a, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.zw).a, i.misc.x);
                clip(a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
