// Pool of light of a street lamp at night. A box around the pool is drawn; for every pixel inside it the position
// in the world is rebuilt from the scene's depth, and the light of a lamp hanging above the centre falls on that
// point: falling off with distance, strongest straight below the lamp. The light is added to the colour the surface
// already has (the opaque texture), so dark asphalt stays darker than pale stone and cars, steps and walls take
// the light too. Drawn after the solid things, only when _Night is on (Look.cs).
Shader "FPVSim/Lichtpfuetze"
{
    Properties
    {
        [HDR] _LightColor("Light colour", Color) = (1.0, 0.70, 0.38, 1)
        _Radius("Radius m (half the box)", Float) = 7
        _LampHeight("Lamp height m", Float) = 6
        _Strength("Strength", Float) = 1
        _Falloff("Falloff with the squared distance", Float) = 0.06
        _Floor("Light on black (what a lit surface gets even when it is dark)", Float) = 0.045
        _Plane("1 = light the horizontal plane through the foot of the lamp (bridge decks do not show in the depth image)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-200" }

        Pass
        {
            Name "Pool"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LightColor;
                float _Radius;
                float _LampHeight;
                float _Strength;
                float _Falloff;
                float _Floor;
                float _Plane;
            CBUFFER_END
            float _Night;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 centreWS : TEXCOORD1;
                float3 posWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.centreWS = TransformObjectToWorld(float3(0, 0, 0));
                o.posWS = positionWS;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Night < 0.5) return 0;
                float2 uv = input.screenPos.xy / input.screenPos.w;
                float raw = SampleSceneDepth(uv);
                float3 p;
                if (_Plane > 0.5)
                {
                    // the horizontal plane through the lamp's foot, where the ray through this pixel meets it (the deck)
                    float3 cam = _WorldSpaceCameraPos;
                    float3 dir = input.posWS - cam;
                    float h = cam.y - input.centreWS.y;
                    if (h <= 0.05 || dir.y >= -1e-4) return 0;                 // under the plane, or looking up
                    float t = -h / dir.y;
                    if (t <= 0.0 || t > 1.0) return 0;                          // the plane is not inside the box on this ray
                    p = cam + dir * t;
                    float hitEye = dot(p - cam, -UNITY_MATRIX_V[2].xyz);
                    if (raw > 0.0001 && LinearEyeDepth(raw, _ZBufferParams) < hitEye - 0.4) return 0;   // something stands in front
                }
                else
                {
                    if (raw <= 0.0001) return 0;                               // sky
                    p = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                }
                // the lamp hangs above the centre of the box (its foot is the centre)
                float3 lamp = input.centreWS + float3(0, _LampHeight, 0);
                float3 d = p - lamp;
                float dist = length(d);
                float horizontal = length(d.xz);
                float inside = saturate(1.0 - horizontal / _Radius);
                inside *= inside;                                              // soft edge, no visible disc
                float vertical = saturate(1.0 - abs(p.y - input.centreWS.y) / (_LampHeight + 2.0));
                // an ordinary lamp: light falling with the square of the distance, a soft hot centre
                float atten = 1.0 / (1.0 + dist * dist * _Falloff);
                float lit = atten * inside * vertical * _Strength;
                half3 base = SampleSceneColor(uv);
                // surface colour times the light, plus a little glow in the air near the lamp
                half3 add = (base * 6.0 + _Floor) * _LightColor.rgb * lit;
                return half4(add, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
