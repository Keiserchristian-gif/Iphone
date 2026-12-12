// Film mode (Runtime/Game/Kino.cs): adds a picture, scaled by _W, onto what is already in the target (blend One One). The motion blur
// of a frame is the mean of its sub-frames; summing them on the GPU in a half-float texture (in linear light, like a real shutter)
// saves reading every sub-frame back to the CPU. Blit with this material: the source arrives as _MainTex.
Shader "FPVSim/KinoAccum"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _W("Weight", Float) = 1
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _W;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            fixed4 frag(v2f i) : SV_Target { return tex2D(_MainTex, i.uv) * _W; }
            ENDCG
        }
    }
}
