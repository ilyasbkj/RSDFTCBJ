Shader "Perretes/SmashFinishZoomFS"
{
    Properties
    {
        _ZoomIntensity ("Finish Zoom Intensity", Range(0, 1)) = 0
        _FocusViewport ("Impact Viewport Pos (XY)", Vector) = (0.5, 0.5, 0, 0)
        _LeftColor ("Smash Speedline Cyan", Color) = (0.04, 0.78, 1.0, 1)
        _RightColor ("Smash Speedline Crimson", Color) = (1.0, 0.12, 0.28, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SmashFinishZoomFullScreen"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _ZoomIntensity;
            float4 _FocusViewport;
            half4 _LeftColor;
            half4 _RightColor;

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                half intensity = saturate((half)_ZoomIntensity);
                if (intensity <= 0.001h)
                {
                    return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                }

                float2 center = _FocusViewport.xy;
                float2 delta = uv - center;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 deltaAspect = float2(delta.x * aspect, delta.y);
                float dist = length(deltaAspect);

                // 1. Aberracion cromatica radial + ligero zoom blur hacia el punto del golpe
                float2 dir = dist > 1e-4 ? (delta / dist) : float2(0.0, 0.0);
                float caOffset = 0.0085 * intensity * saturate(dist * 1.4);

                half rCh = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv + dir * caOffset)).r;
                half gCh = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).g;
                half bCh = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, saturate(uv - dir * caOffset)).b;
                half3 sceneCol = half3(rCh, gCh, bCh);

                // 2. Aumentar contraste del centro (los dos perros chocando) y oscurecer/desaturar ligeramente el fondo exterior
                half luma = dot(sceneCol, half3(0.299h, 0.587h, 0.114h));
                half outerMask = smoothstep(0.24h, 0.78h, (half)dist);
                sceneCol = lerp(sceneCol, half3(luma, luma, luma) * 0.65h, outerMask * intensity * 0.55h);

                // 3. Lineas de velocidad radiales estilo Super Smash Bros. Ultimate (Azul Electrico Izq vs Carmesi Der)
                float angle = atan2(deltaAspect.y, deltaAspect.x);
                float sector = floor((angle + 3.14159265) * 34.0);
                float spikeRand = Hash11(sector + floor(_Time.y * 24.0) * 0.37);
                float innerRadius = lerp(0.30, 0.58, spikeRand);
                float speedLine = smoothstep(innerRadius, innerRadius + 0.08, dist) * step(0.32, spikeRand);

                // Trama halftone de comic sutil en los bordes
                float2 grid = frac(uv * float2(96.0 * aspect, 96.0)) - 0.5;
                float halftone = step(length(grid), outerMask * 0.42) * 0.28;

                half sideBlend = smoothstep(-0.22h, 0.22h, (half)delta.x);
                half3 smashHue = lerp(_LeftColor.rgb, _RightColor.rgb, sideBlend);

                half overlayMask = saturate((half)(speedLine * 0.82 + halftone + outerMask * 0.36)) * intensity;
                half3 finalCol = lerp(sceneCol, smashHue * 1.35h, overlayMask * 0.72h);

                // Anillo blanco de onda de choque expandiendose desde el punto de impacto
                float shockRadius = (1.0 - intensity) * 0.85 + 0.08;
                float shockRing = smoothstep(shockRadius - 0.025, shockRadius, dist) * (1.0 - smoothstep(shockRadius, shockRadius + 0.025, dist));
                finalCol += half3(1.6h, 1.65h, 1.8h) * (half)(shockRing * intensity * 0.85);

                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
}
