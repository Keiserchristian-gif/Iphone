// Headlight beam of a moving car at night. A box lying in front of the car is drawn; for every pixel inside it the
// position in the world is rebuilt from the scene's depth, and the light of the two low beams falls on that point:
// a cone that widens with the distance and fades out, close to the ground only (the low beam lights the road and
// the lower part of what stands on it). Like the pool of a street lamp (Lichtpfuetze.shader) it adds to the colour
// the surface already has, so it costs one box per car and no real light. Drawn only when _Night is on (Look.cs).
Shader "FPVSim/Scheinwerfer"
{
    Properties
    {
        [HDR] _LightColor("Light colour", Color) = (1.0, 0.93, 0.80, 1)
        _Strength("Strength", Float) = 1
        _Spread("Widening per metre", Float) = 0.17
        _Start("Half width at the car m", Float) = 0.9
        _Reach("Height of the light above the road m", Float) = 1.7
        _Floor("Light on black (what a lit surface gets even when it is dark)", Float) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-190" }

        Pass
        {
            Name "Beam"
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
                float _Strength;
                float _Spread;
                float _Start;
                float _Reach;
                float _Floor;
            CBUFFER_END
            float _Night;

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 centreWS : TEXCOORD1;
                float3 axisX : TEXCOORD2;     // box side, world, length = width
                float3 axisZ : TEXCOORD3;     // box front, world, length = length
                float3 axisY : TEXCOORD4;     // box up, world, length = height
                float3 posWS : TEXCOORD5;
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
                o.axisX = TransformObjectToWorldDir(float3(1, 0, 0), false);
                o.axisZ = TransformObjectToWorldDir(float3(0, 0, 1), false);
                o.axisY = TransformObjectToWorldDir(float3(0, 1, 0), false);
                o.posWS = positionWS;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_Night < 0.5) return 0;
                float2 uv = input.screenPos.xy / input.screenPos.w;
                float raw = SampleSceneDepth(uv);
                // the plane of the road: parallel to the box's floor, 0.25 m above its bottom. The ray through this pixel meets
                // it inside the box; the depth image only tells whether something stands in front (roads and decks may not
                // show in it, so it is not used to find the point itself).
                float height = length(input.axisY);
                float3 up = input.axisY / height;
                float3 cam = _WorldSpaceCameraPos;
                float3 q0 = input.centreWS + up * (0.25 - height * 0.5);
                float3 dir = input.posWS - cam;
                float h = dot(cam - q0, up);
                float dn = dot(dir, up);
                if (h <= 0.05 || dn >= -1e-4) return 0;                        // under the road, or looking up
                float t = -h / dn;
                if (t <= 0.0 || t > 1.0) return 0;
                float3 p = cam + dir * t;
                float hitEye = dot(p - cam, -UNITY_MATRIX_V[2].xyz);
                if (raw > 0.0001 && LinearEyeDepth(raw, _ZBufferParams) < hitEye - 0.4) return 0;   // something stands in front
                float3 d = p - input.centreWS;
                float width = length(input.axisX), len = length(input.axisZ);
                float lx = dot(d, input.axisX) / (width * width);              // -0.5 .. 0.5 across
                float lz = dot(d, input.axisZ) / (len * len);                  // -0.5 .. 0.5 along
                if (abs(lx) > 0.5 || abs(lz) > 0.5) return 0;
                float f = (lz + 0.5) * len;                                    // metres in front of the bumper
                float side = abs(lx) * width;                                  // metres from the axis
                float half_ = _Start + f * _Spread;
                float across = saturate(1.0 - side / half_);
                across = across * across * (3.0 - 2.0 * across);               // soft edge
                float along = saturate(f * 0.5 + 0.15) * pow(saturate(1.0 - f / len), 1.5);
                float lit = across * along * _Strength;
                half3 base = SampleSceneColor(uv);
                half3 add = (base * 5.0 + _Floor) * _LightColor.rgb * lit;
                return half4(add, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
