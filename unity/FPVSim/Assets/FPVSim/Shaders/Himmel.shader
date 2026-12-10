// Sky from a 360° HDR panorama (sky only). Below the horizon it runs into the haze colour, so the edge of the
// world never shows a mirrored sky. Sampled without mip maps: no seam where the panorama wraps around.
// Material setup: RenderSetup.SkyMaterial (Editor) and Look.Atmosphere (runtime).
Shader "FPVSim/Himmel"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Panorama (HDR, lat-long)", 2D) = "grey" {}
        _Exposure("Exposure", Range(0, 8)) = 1
        _Rotation("Rotation", Range(0, 360)) = 0
        _GroundColor("Below the horizon (haze, linear)", Vector) = (0.45, 0.48, 0.58, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _MainTex_HDR;
            half _Exposure;
            float _Rotation;
            float4 _GroundColor;   // a vector, not a colour: linear light, no gamma conversion

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                // world angle = panorama angle + rotation (same convention as Skybox/Panoramic)
                float lon = atan2(d.z, d.x) - _Rotation * UNITY_PI / 180.0;
                float lat = acos(clamp(d.y, -1.0, 1.0));
                float2 uv = float2(frac(0.5 - lon / (2.0 * UNITY_PI)), 1.0 - lat / UNITY_PI);
                uv.y = max(uv.y, 0.503);   // the lower half of a sky-only panorama is a blurred mirror image
                half4 tex = tex2Dlod(_MainTex, float4(uv, 0, 0));
                half3 c = DecodeHDR(tex, _MainTex_HDR) * _Exposure;
                // from just above the horizon downwards the sky runs into the haze: the far edge of the land
                // (which the haze pass fades into the same colour) then has no line to stand out against
                c = lerp(_GroundColor.rgb, c, smoothstep(-0.012, 0.035, d.y));
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
