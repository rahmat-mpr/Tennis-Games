// Futuristic see-through hands: a faint blue fill, a glowing fresnel rim (HDR, so bloom picks it up), slow scan
// lines, and a fade toward the wrist so the cut end of the hand mesh never shows.
Shader "TennisArcade/Hologram Hand"
{
    Properties
    {
        _FillColor ("Fill", Color) = (0.1, 0.45, 1, 0.22)
        [HDR] _RimColor ("Rim", Color) = (0.5, 1.4, 3.5, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.2
        _LineColor ("Scan Lines", Color) = (0.45, 0.85, 1, 0.12)
        _LineDensity ("Scan Lines per Metre", Float) = 90
        _WristFade ("Wrist Fade (object z from, to)", Vector) = (-0.1, -0.05, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _FillColor;
            half4 _RimColor;
            half _RimPower;
            half4 _LineColor;
            float _LineDensity;
            float4 _WristFade;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float fade : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = positions.positionCS;
            output.positionWS = positions.positionWS;
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fade = saturate((input.positionOS.z - _WristFade.x) / (_WristFade.y - _WristFade.x));
            return output;
        }
        ENDHLSL

        // Depth first, so overlapping fingers hide each other instead of stacking up.
        Pass
        {
            Name "HologramDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.fade - 0.01); // the faded wrist hides nothing behind it
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.0 - saturate(dot(n, v)), _RimPower);
                half scan = step(0.8, frac(input.positionWS.y * _LineDensity - _Time.y * 1.5)) * _LineColor.a;
                half3 color = _FillColor.rgb + _RimColor.rgb * rim + _LineColor.rgb * scan;
                half alpha = saturate(_FillColor.a + rim * _RimColor.a + scan) * input.fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
