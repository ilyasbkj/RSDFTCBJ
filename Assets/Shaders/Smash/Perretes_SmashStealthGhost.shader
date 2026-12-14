Shader "Perretes/SmashStealthGhost"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo Fur Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _StealthAlpha ("Stealth Opacity", Range(0.0, 1.0)) = 0.12
        _GhostRimColor ("Ghost Rim Color", Color) = (0.18, 0.96, 1.0, 1.0)
        _GhostRimPower ("Ghost Rim Power", Range(1.0, 6.0)) = 2.6
        _GhostRimIntensity ("Ghost Rim Intensity", Range(0.0, 3.0)) = 1.25
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
        }

        Pass
        {
            Name "StealthGhost"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _StealthAlpha;
                half4 _GhostRimColor;
                half _GhostRimPower;
                half _GhostRimIntensity;
            CBUFFER_END

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float fresnel = pow(saturate(1.0 - dot(N, V)), _GhostRimPower);

                // Ligero pulso de camuflaje optico
                float shimmer = 0.90 + 0.10 * sin(_Time.y * 8.0 + IN.positionWS.y * 14.0);
                half3 tintCol = lerp(tex.rgb, _GhostRimColor.rgb, saturate(fresnel * 0.72 + 0.14));
                half3 finalCol = tintCol + _GhostRimColor.rgb * (fresnel * _GhostRimIntensity * shimmer);

                half alpha = saturate((_StealthAlpha + fresnel * _StealthAlpha * 1.45) * shimmer);
                return half4(finalCol, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
