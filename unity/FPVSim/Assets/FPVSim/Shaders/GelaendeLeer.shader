// The terrain engine draws a second pass for a terrain's fifth to eighth layer with the shader named as
// "AddPassShader". FPVSim/Gelaende draws all its grounds in the first pass, so this one has no pass that the render
// pipeline picks up: nothing is drawn.
Shader "Hidden/FPVSim/GelaendeLeer"
{
    SubShader
    {
        Tags { "Queue" = "Geometry-99" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Leer"
            Tags { "LightMode" = "FPVSimNie" }
            ColorMask 0
            ZWrite Off
            ZTest Never
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return float4(0.0, 0.0, 0.0, 1.0); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
