Shader "Perretes/CartoonSmokeVoronoi"
{
    Properties
    {
        _LightColor ("Cartoon Puff Top Color", Color) = (0.99, 0.97, 0.93, 1)
        _MidColor ("Cartoon Puff Shadow Color", Color) = (0.83, 0.79, 0.86, 1)
        _EdgeColor ("Voronoi Cut Rim Color", Color) = (0.20, 0.17, 0.28, 1)
        _CellDensity ("Voronoi Cell Density", Range(3.0, 18.0)) = 7.5
        _EdgeWidth ("Comic Rim Thickness", Range(0.01, 0.16)) = 0.065
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest+25"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CartoonVoronoiSmoke"
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LightColor;
                half4 _MidColor;
                half4 _EdgeColor;
                half _CellDensity;
                half _EdgeWidth;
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

            float2 Hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float Voronoi2D(float2 uv, float density)
            {
                float2 g = floor(uv * density);
                float2 f = frac(uv * density);
                float minDist = 1.0;

                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 lattice = float2((float)x, (float)y);
                        float2 offset = Hash22(g + lattice);
                        float2 diff = lattice + offset - f;
                        float d = dot(diff, diff);
                        minDist = min(minDist, d);
                    }
                }
                return sqrt(minDist);
            }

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
                // El canal Alpha del ParticleSystem (1 -> 0) gobierna el progreso de erosion Voronoi (0 -> 1)
                half dissolve = saturate(1.0h - IN.color.a);

                float2 centered = (IN.uv - 0.5) * 2.0;

                // Silueta cartoon de nube con 3 lobulos redondeados en lugar de un circulo aburrido
                float d0 = length(centered);
                float d1 = length(centered - float2(-0.24, -0.06)) * 1.18;
                float d2 = length(centered - float2(0.24, -0.04)) * 1.18;
                float d3 = length(centered - float2(0.0, 0.20)) * 1.22;
                float cloudDist = min(min(d0 * 1.06, d1), min(d2, d3));

                if (cloudDist > 1.0) discard;

                // Semilla sutil derivada del tinte RGB para variedad celular
                float2 seedOffset = float2(IN.color.r * 2.7, IN.color.b * 3.1);
                float vor = Voronoi2D(IN.uv + seedOffset, _CellDensity);

                // Mascara final: el exterior se recorta primero y el interior explota en huecos celulares limpios
                half radialMask = saturate(1.0h - (half)cloudDist);
                half smokeField = saturate(radialMask * 0.78h + (half)vor * 0.58h);
                half threshold = dissolve * 1.24h;

                half diff = smokeField - threshold;
                if (diff < 0.0h) discard;

                // Sombreado cel-shaded en 2 bandas dentro del puff (arriba cremoso calido, abajo sombra fria)
                half celLit = smoothstep(-0.12h, 0.16h, (half)centered.y + (half)vor * 0.22h);
                half3 puffBody = lerp(_MidColor.rgb, _LightColor.rgb, celLit) * IN.color.rgb;

                // Borde de tinta/luz nitido alrededor de cada corte celular estilo Super Smash Bros.
                half rimMask = 1.0h - smoothstep(0.0h, _EdgeWidth, diff);
                half outerRim = smoothstep(0.84h, 0.98h, (half)cloudDist);
                half totalRim = saturate(max(rimMask * 0.85h, outerRim * 0.75h));

                half3 finalCol = lerp(puffBody, _EdgeColor.rgb, totalRim);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
}
