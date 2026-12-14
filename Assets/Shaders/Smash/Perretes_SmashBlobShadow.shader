Shader "Perretes/SmashBlobShadow"
{
    Properties
    {
        _ShadowColor ("Shadow Color", Color) = (0.05, 0.04, 0.10, 0.56)
        _RingColor ("Accent Rim Color", Color) = (0.93, 0.26, 0.27, 0.35)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
        }

        Pass
        {
            Name "BlobShadow"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowColor;
                half4 _RingColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 d = (IN.uv - 0.5) * 2.0;
                float r = length(d);
                if (r > 1.0) discard;

                half coreAlpha = (1.0h - smoothstep(0.32h, 0.96h, (half)r)) * _ShadowColor.a * IN.color.a;
                half ringMask = smoothstep(0.72h, 0.84h, (half)r) * (1.0h - smoothstep(0.86h, 0.98h, (half)r));
                half3 col = lerp(_ShadowColor.rgb, _RingColor.rgb, ringMask * 0.65h);
                half alpha = saturate(coreAlpha + ringMask * _RingColor.a * IN.color.a);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
