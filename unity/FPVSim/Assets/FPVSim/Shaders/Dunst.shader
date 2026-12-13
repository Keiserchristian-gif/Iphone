// Haze with height ("Dunst"): one full-screen pass after the scene, blended over it. Thick near the rivers, thin
// higher up, brighter and warmer towards the sun. Replaces the built-in distance fog (Look.Atmosphere switches that
// off while this pass is active). Added to the renderer by RenderSetup (Editor); values come from Look as globals.
Shader "FPVSim/Dunst"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Dunst"
            ZWrite Off ZTest Always Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes { uint vertexID : SV_VertexID; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            float4 _DunstColor;      // rgb: haze away from the sun
            float4 _DunstSunColor;   // rgb: haze towards the sun, a: how much of it
            float4 _DunstParams;     // x: density per metre at the base height, y: 1 / scale height, z: base height, w: most haze (0..1)
            float4 _DunstSunDir;     // xyz: direction towards the sun
            float4 _DunstWorld;      // xy: centre of the modelled land (x, z), zw: half its size
            float4 _DunstEdge;       // x: width of the band along its edge that dissolves into haze
            float4 _DunstBlau;       // x: aerial perspective (Grafik 2): thin haze bluer than the horizon's, 0 = off

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = GetFullScreenTriangleVertexPosition(input.vertexID);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (raw <= 0.0) return half4(0, 0, 0, 0);     // sky: the panorama has its own haze
                float depth = raw;
            #else
                if (raw >= 1.0) return half4(0, 0, 0, 0);
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                float3 positionWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = positionWS - _WorldSpaceCameraPos;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-3);

                // density falls off exponentially with height: integrate it along the ray in closed form
                float k = _DunstParams.y;
                float t = clamp(k * ray.y, -40.0, 40.0);
                float f = abs(t) > 1e-3 ? (1.0 - exp(-t)) / t : 1.0 - 0.5 * t;
                float atCamera = exp(clamp(-k * (_WorldSpaceCameraPos.y - _DunstParams.z), -40.0, 1.0));
                float opticalDepth = _DunstParams.x * atCamera * dist * f;
                float haze = saturate(1.0 - exp(-opticalDepth)) * _DunstParams.w;

                // the modelled land ends somewhere: its last stretch dissolves into the haze completely
                float2 inside = _DunstWorld.zw - abs(positionWS.xz - _DunstWorld.xy);
                float edge = 1.0 - saturate(min(inside.x, inside.y) / max(_DunstEdge.x, 1.0));
                haze = max(haze, edge * edge * (3.0 - 2.0 * edge));

                float towardsSun = pow(saturate(dot(dir, _DunstSunDir.xyz)), 6.0) * _DunstSunColor.a;
                float3 c = lerp(_DunstColor.rgb, _DunstSunColor.rgb, towardsSun);
                // aerial perspective: the first veil of haze is the scattered blue of the sky, a thick one takes the
                // horizon's grey-blue; looking towards the sun it stays warm
                float blue = _DunstBlau.x * saturate(1.0 - haze * 1.3) * (1.0 - towardsSun);
                c *= lerp(float3(1.0, 1.0, 1.0), float3(0.76, 0.90, 1.22), blue);
                return half4(c, haze);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
