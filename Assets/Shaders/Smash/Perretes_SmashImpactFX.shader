Shader "Perretes/SmashImpactFX"
{
    Properties
    {
        [Enum(AirRing,0,HitStar,1,BiteSlashArc,2,RedLightning,3)] _ShapeMode ("Smash VFX Shape Mode", Float) = 0
        _CoreColor ("Core HDR Color", Color) = (2.2, 2.1, 1.9, 1)
        _OuterColor ("Outer Accent Color", Color) = (1.0, 0.45, 0.12, 1)
        _InkColor ("Dark Core / Ink Outline Color", Color) = (0.06, 0.02, 0.06, 1)
        _HdrBoost ("HDR Bloom Multiplier", Range(0.5, 4.0)) = 1.8
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SmashImpactPass"
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _ShapeMode;
                half4 _CoreColor;
                half4 _OuterColor;
                half4 _InkColor;
                half _HdrBoost;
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

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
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
                float2 p = (IN.uv - 0.5) * 2.0;
                float lifeFade = saturate(IN.color.a);
                int mode = (int)round(_ShapeMode);

                // =========================================================
                // MODE 0: CONCENTRIC DOUBLE-JUMP AIR RIPPLE RING
                // =========================================================
                if (mode == 0)
                {
                    float r = length(p);
                    if (r > 1.0) discard;

                    // Dos anillos concentricos nitidos que se adelgazan al expandirse
                    float outerRing = smoothstep(0.74, 0.83, r) * (1.0 - smoothstep(0.89, 0.98, r));
                    float innerRing = smoothstep(0.42, 0.50, r) * (1.0 - smoothstep(0.55, 0.63, r));
                    float angle = atan2(p.y, p.x);
                    float notches = step(-0.55, sin(angle * 6.0));
                    float mask = saturate(outerRing + innerRing * 0.75 * notches);

                    // Recorte limpio tipo comic (nunca neblina borrosa)
                    if (mask * lifeFade < 0.12) discard;

                    half3 col = lerp(_OuterColor.rgb * IN.color.rgb, _CoreColor.rgb, outerRing * 0.75h) * _HdrBoost;
                    return half4(col, saturate(mask * lifeFade * 1.35h));
                }

                // =========================================================
                // MODE 1: GEOMETRIC 4/8-POINT STARBURST HITMARK / FAST-FALL
                // =========================================================
                if (mode == 1)
                {
                    // Estrella astroid principal de 4 puntas afiladas + 4 puntas diagonales secundarias
                    float star4 = pow(abs(p.x), 0.46) + pow(abs(p.y), 0.46);
                    float2 rotP = float2(p.x + p.y, p.y - p.x) * 0.7071;
                    float starDiag = (pow(abs(rotP.x), 0.52) + pow(abs(rotP.y), 0.52)) * 1.38;
                    float starDist = min(star4, starDiag);

                    float cutoff = lerp(0.35, 1.02, lifeFade);
                    if (starDist > cutoff) discard;

                    half coreMask = 1.0h - smoothstep(0.0h, (half)(cutoff * 0.58), (half)starDist);
                    half rimMask = smoothstep((half)(cutoff * 0.80), (half)cutoff, (half)starDist);

                    half3 col = lerp(_OuterColor.rgb * IN.color.rgb, _CoreColor.rgb, coreMask) * _HdrBoost;
                    col = lerp(col, _InkColor.rgb, rimMask * 0.45h);
                    return half4(col, 1.0h);
                }

                // =========================================================
                // MODE 2: CRESCENT FANG / BITE SLASH ARC
                // =========================================================
                if (mode == 2)
                {
                    // Media luna afilada desplazando dos circulos + barrido angular
                    float rOuter = length(p);
                    float rInner = length(p - float2(-0.28, 0.0));
                    float crescent = step(rOuter, 0.96) * step(0.74, rInner) * step(0.0, p.x + 0.35);
                    if (crescent < 0.5) discard;

                    // Progreso a lo largo del arco (-1 abajo .. +1 arriba)
                    float arcT = saturate((p.y + 0.92) / 1.84);
                    // La cola del arco se erosiona rapidamente con el tiempo de vida
                    float erode = (1.0 - lifeFade) * 1.25;
                    float streakNoise = frac(sin(p.y * 28.0) * 43758.5453) * 0.18;
                    if (arcT + streakNoise < erode) discard;

                    half tipHot = smoothstep(0.45h, 0.95h, (half)arcT);
                    half edgeLine = smoothstep(0.88h, 0.96h, (half)rOuter);
                    half3 col = lerp(_OuterColor.rgb * IN.color.rgb, _CoreColor.rgb, tipHot) * _HdrBoost;
                    col = lerp(col, _CoreColor.rgb * 1.3h, edgeLine);
                    return half4(col, 1.0h);
                }

                // =========================================================
                // MODE 3: SMASH ULTIMATE LETHAL RED & BLACK KO LIGHTNING
                // =========================================================
                {
                    // Rayo quebrado a lo largo del eje X (-1..+1) con nucleo NEGRO puro y halo ROJO HDR
                    float u = IN.uv.x;
                    float seg = floor(u * 9.0);
                    float segFrac = frac(u * 9.0);
                    float y0 = (Hash11(seg + IN.color.g * 17.0) - 0.5) * 0.62;
                    float y1 = (Hash11(seg + 1.0 + IN.color.g * 17.0) - 0.5) * 0.62;
                    float centerLineY = lerp(y0, y1, segFrac) * sin(u * 3.14159);

                    float distY = abs(p.y - centerLineY);
                    // Afilado en ambos extremos del relampago
                    float taper = sin(saturate(u) * 3.14159);
                    float maxHalfWidth = 0.28 * taper * saturate(lifeFade * 1.35);

                    if (distY > maxHalfWidth || maxHalfWidth < 0.005) discard;

                    // Nucleo negro azabache + borde rojo carmesi incandescente (firma exacta de Smash Ultimate)
                    half innerBlack = 1.0h - smoothstep((half)(maxHalfWidth * 0.34), (half)(maxHalfWidth * 0.52), (half)distY);
                    half3 redGlow = _OuterColor.rgb * (_HdrBoost * 1.4h);
                    half3 col = lerp(redGlow, _InkColor.rgb, innerBlack);
                    return half4(col, 1.0h);
                }
            }
            ENDHLSL
        }
    }
}
