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
        _Night("Night (0 day, 1 night)", Range(0, 1)) = 0
        _MoonDir("Direction towards the moon", Vector) = (0.3, 0.6, 0.7, 0)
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
            half _Night;
            float4 _MoonDir;

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            // Night: deep blue above, a warm glow of the city along the horizon, stars, the moon with a halo, and the
            // clouds of the day panorama lit from below by the city and from above by the moon.
            half3 NightSky(float3 d, half3 tex)
            {
                half3 zenith = half3(0.004, 0.009, 0.034);
                half3 mid    = half3(0.016, 0.028, 0.080);
                half3 glow   = half3(0.135, 0.075, 0.075);
                half3 c = lerp(glow, mid, smoothstep(0.0, 0.30, d.y));
                c = lerp(c, zenith, smoothstep(0.25, 0.95, d.y));

                // stars: one in a few hundred cells of a fine grid shines, the brighter ones are rarer
                float3 g = d * 340.0;
                float3 cell = floor(g);
                float h = Hash13(cell);
                float star = smoothstep(0.9955, 1.0, h);
                star *= 0.6 + 1.4 * Hash13(cell + 7.7);
                float3 f = frac(g) - 0.5 - (Hash13(cell + 3.3) - 0.5) * 0.4;    // a round dot, not a square cell
                star *= smoothstep(0.34, 0.05, length(f));
                float aboveGlow = smoothstep(0.08, 0.45, d.y);

                // clouds: the panorama's clouds are white and its sky is blue, so the red channel tells them apart
                half cloud = saturate((min(tex.r, min(tex.g, tex.b)) - 0.22) * 2.4);
                half3 cloudLit = half3(0.060, 0.070, 0.115) + glow * (1.0 - smoothstep(0.0, 0.5, d.y)) * 0.85;
                c = lerp(c, cloudLit, cloud * 0.8);

                half3 col = c + star * aboveGlow * (1.0 - cloud) * half3(1.0, 0.95, 0.9) * 1.8;

                float m = dot(d, normalize(_MoonDir.xyz));
                float disc = smoothstep(0.99935, 0.99955, m);
                half3 moon = half3(2.6, 2.45, 2.1) * disc * (1.0 - cloud * 0.85);
                float halo = pow(saturate(m), 220.0) * 0.30 + pow(saturate(m), 24.0) * 0.045;
                col += moon + half3(0.55, 0.62, 0.95) * halo * (1.0 - cloud * 0.5);
                return col;
            }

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
                if (_Night > 0.001)
                {
                    half3 texN = min(c, 3.0);                       // the panorama's sun disc must not shine at night
                    c = lerp(c, NightSky(d, texN), _Night);
                }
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
