// Rhine and Moselle: a flat plane that looks like river water. Four layers of ripples at different sizes drift in
// different directions (their slopes come from one tiling map, Water.cs), calmer and rougher patches break the
// repetition. The surface reflects the sky more the flatter one looks at it, glitters towards the sun, shows the
// river's own colour looking down, and lets the ground show through at the very edge of the shore.
// Drawn after everything solid, so the scene's depth texture holds the river bed: that gives the depth of the water.
Shader "FPVSim/Wasser"
{
    Properties
    {
        [NoScaleOffset] _WaveMap("Wellen (Steigung in RG)", 2D) = "black" {}
        _DeepColor("Farbe tiefes Wasser", Color) = (0.20, 0.30, 0.27, 1)
        _ShallowColor("Farbe am Ufer", Color) = (0.42, 0.44, 0.34, 1)
        _WaveStrength("Wellenstärke", Range(0, 0.5)) = 0.1
        _ShoreFade("Weicher Uferrand m", Range(0.01, 2)) = 0.3
        _DepthFade("Tiefe bis zur vollen Farbe m", Range(0.1, 10)) = 2.2
        _Glitter("Sonnenglitzern: Schärfe nah, fern, Stärke", Vector) = (700, 90, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            float _Night;     // global, set by Look: 0 day, 1 night

            TEXTURE2D(_WaveMap); SAMPLER(sampler_WaveMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                float4 _Glitter;
                half _WaveStrength;
                half _ShoreFade;
                half _DepthFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // one layer of ripples: the map turned by (c, s), one repeat every `metres`, drifting with `drift` m/s
            float2 Ripples(float2 p, float c, float s, float metres, float2 drift)
            {
                float2 q = float2(c * p.x - s * p.y, s * p.x + c * p.y);
                float2 g = SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, (q + drift * _Time.y) / metres).rg;
                return float2(c * g.x + s * g.y, -s * g.x + c * g.y);   // the slopes turned back
            }

            // Night: the lit city mirrored in the river. The reflected ray is marched through the scene's depth and
            // the colour at the hit is taken from the opaque texture, a few taps stretched downwards so lamps
            // become the long wobbling streaks of real water. a = how much of a reflection was found.
            half4 MirrorTaps(float2 uv, half2 slope)
            {
                // streaks: the reflection of a light is a vertical smear on the water
                float2 shimmer = float2(slope.x * 0.02, 0.0);
                half3 c = 0;
                c += SampleSceneColor(uv + shimmer) * 0.30;
                c += SampleSceneColor(uv + shimmer + float2(0.0, 0.006)) * 0.24;
                c += SampleSceneColor(uv + shimmer + float2(0.0, 0.014)) * 0.18;
                c += SampleSceneColor(uv + shimmer + float2(0.0, 0.026)) * 0.14;
                c += SampleSceneColor(uv + shimmer + float2(0.0, -0.005)) * 0.14;
                float2 e = min(uv, 1.0 - uv);
                half edge = saturate(min(e.x, e.y) * 14.0);
                return half4(c, edge);
            }

            // How far the point pos lies behind what the screen shows there (> 0: behind), and its screen position.
            float Behind(float3 pos, out float2 uv, out bool off)
            {
                float4 clip = TransformWorldToHClip(pos);
                off = clip.w <= 0.1;
                float4 sp = ComputeScreenPos(clip);
                uv = sp.xy / max(sp.w, 1e-4);
                off = off || uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0;
                if (off) return 0;
                return clip.w - LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            float _WaterMirrorOld;   // global test switch (-dbgMirrorOld 1): the earlier march with 30 even steps

            // Night: the lit city mirrored in the river. The reflected ray is marched through the scene's depth and
            // the colour at the hit is taken from the opaque texture, a few taps stretched downwards so lamps
            // become the long wobbling streaks of real water. a = how much of a reflection was found.
            // 14 steps growing by half each (out to about 2 km), and where the ray first passes behind something
            // the crossing is found by halving the last step four times: as exact as the former 30 steps, half the cost.
            half4 NightMirror(float3 P, half3 R, half3 N, half2 slope)
            {
                float2 uv; bool off;
                if (_WaterMirrorOld > 0.5)
                {
                    float stepLen0 = 1.5;
                    float3 p0 = P + half3(0, 0.05, 0);
                    [loop] for (int i = 0; i < 30; i++)
                    {
                        p0 += R * stepLen0;
                        stepLen0 *= 1.2;
                        float b0 = Behind(p0, uv, off);
                        if (off) break;
                        if (b0 > 0.0 && b0 < max(stepLen0 * 1.6, 2.0)) return MirrorTaps(uv, slope);
                    }
                    return 0;
                }
                float stepLen = 2.0;
                float3 prev = P + half3(0, 0.05, 0);
                [loop] for (int i = 0; i < 14; i++)
                {
                    float3 pos = prev + R * stepLen;
                    float behind = Behind(pos, uv, off);
                    if (off) break;
                    if (behind > 0.0 && behind < max(stepLen * 1.6, 2.0))
                    {
                        float3 a = prev, b = pos;
                        [unroll] for (int k = 0; k < 4; k++)
                        {
                            float3 m = 0.5 * (a + b);
                            float2 uvm; bool offm;
                            float bm = Behind(m, uvm, offm);
                            if (!offm && bm > 0.0) { b = m; uv = uvm; } else a = m;
                        }
                        return MirrorTaps(uv, slope);
                    }
                    prev = pos;
                    stepLen *= 1.5;
                }
                return 0;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 positionWS = input.positionWS;
                float2 p = positionWS.xz;
                float3 toCam = _WorldSpaceCameraPos - positionWS;
                float dist = length(toCam);
                half3 V = toCam / dist;

                // calmer and rougher patches a few hundred metres across, drifting slowly
                float2 calm = SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, p / 530.0 + _Time.y * float2(0.0011, 0.0006)).rg;
                float rough = clamp(0.85 + 0.9 * calm.x + 0.5 * calm.y, 0.45, 1.5);
                float2 slope = Ripples(p, 1.0, 0.0, 67.0, float2(0.35, 0.10)) * 0.55
                             + Ripples(p, 0.829, 0.559, 23.0, float2(-0.20, 0.30)) * 0.75
                             + Ripples(p, 0.276, 0.961, 7.3, float2(0.25, -0.15)) * 0.8
                             + Ripples(p, -0.616, 0.788, 2.1, float2(-0.12, -0.22)) * 0.55;
                slope *= _WaveStrength * rough;
                half3 N = normalize(half3(-slope.x, 1.0, -slope.y));

                // how deep the water is here: the scene behind the surface is the river bed
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float bedEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float depth = max(0.0, (bedEye - input.screenPos.w) * saturate(V.y + 0.08));

                Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1));
                half shadow = sun.shadowAttenuation;

                // the river's own colour, lit by sky and sun
                half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depth / _DepthFade));
                body *= SampleSH(half3(0, 1, 0)) + sun.color * (saturate(sun.direction.y) * shadow * 0.45);

                // the sky's reflection: weak looking down, strong at a flat angle
                half ndv = saturate(dot(N, V));
                half fresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);
                half3 R = reflect(-V, N);
                R.y = abs(R.y) + 0.02;
                half3 sky = GlossyEnvironmentReflection(normalize(R), positionWS, 0.04, 1.0, screenUV);

                // glitter towards the sun: needle-sharp close by, a broad bright path far away
                half3 H = normalize(sun.direction + V);
                float away = saturate(dist / 1400.0);
                float power = lerp(_Glitter.x, _Glitter.y, sqrt(away));
                float glitter = pow(saturate(dot(N, H)), power) * (power + 8.0) * 0.0398 * _Glitter.z;
                half3 sunSpec = sun.color * (glitter * shadow * lerp(0.06, 1.0, fresnel));

                half reflect_ = fresnel;
                if (_Night > 0.5)
                {
                    half4 m = NightMirror(positionWS, R, N, slope);
                    sky = lerp(sky, m.rgb, m.a);
                    sunSpec *= 2.5;                       // moon glitter
                    reflect_ = saturate(fresnel * 2.2 + 0.16);
                }
                half3 color = lerp(body, sky, reflect_) + sunSpec;
                color = MixFog(color, input.fogFactor);
                half alpha = saturate(depth / _ShoreFade);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
