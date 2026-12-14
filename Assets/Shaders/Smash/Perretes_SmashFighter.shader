Shader "Perretes/SmashFighter"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo Fur Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _UseHuskyCoat ("Use Husky Top And Underside", Float) = 0
        _HuskyTopColor ("Husky Saddle", Color) = (0.025, 0.032, 0.045, 1)
        _HuskyBottomColor ("Husky Underside", Color) = (0.91, 0.88, 0.81, 1)
        _HuskyBoundary ("Husky Coat Boundary", Range(0.1, 1.0)) = 0.56
        _HuskyBlendWidth ("Husky Coat Blend Width", Range(0.03, 0.35)) = 0.18
        _HuskyMaskNoise ("Husky Marking Softness", Range(0, 0.08)) = 0.025
        _HuskyDetailStrength ("Husky Fur Texture Detail", Range(0, 0.15)) = 0.06
        _ShadowTint ("Stylized Shadow Tint (Never Black)", Color) = (0.58, 0.53, 0.74, 1)
        _BandSoftness ("Toon Band Softness", Range(0.01, 0.35)) = 0.11
        _BandOffset ("Toon Band Threshold", Range(-0.3, 0.3)) = -0.02
        _MinCharacterLight ("Decoupled Min Brightness", Range(0.25, 0.85)) = 0.58

        [Header(Smash Ultimate Fresnel Rim Light)]
        _RimColor ("Rim Base Color", Color) = (1.0, 0.95, 0.84, 1)
        _PlayerAccentColor ("Player Slot Accent", Color) = (0.93, 0.26, 0.27, 1)
        _PlayerRimBlend ("Player Accent Blend in Rim", Range(0, 1)) = 0.28
        _RimPower ("Rim Fresnel Power", Range(1.2, 6.0)) = 3.0
        _RimIntensity ("Rim Intensity (HDR)", Range(0.0, 2.5)) = 0.88

        [Header(Cartoon Ink Outline)]
        _OutlineColor ("Ink Outline Color", Color) = (0.09, 0.06, 0.12, 1)
        _OutlineWidth ("Screen Outline Width (px)", Range(0.0, 4.0)) = 1.38
        _OutlineZPush ("Outline Depth Bias (m)", Range(0.0, 0.08)) = 0.020

        [Header(Impact Hit Flash)]
        [PerRendererData] _HitFlashAmount ("Hit Flash Amount", Range(0, 1)) = 0
        _HitFlashColor ("Hit Flash Color (HDR)", Color) = (2.0, 1.95, 1.85, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _UseHuskyCoat;
            half4 _HuskyTopColor;
            half4 _HuskyBottomColor;
            half _HuskyBoundary;
            half _HuskyBlendWidth;
            half _HuskyMaskNoise;
            half _HuskyDetailStrength;
            half4 _ShadowTint;
            half _BandSoftness;
            half _BandOffset;
            half _MinCharacterLight;
            half4 _RimColor;
            half _PlayerRimBlend;
            half _RimPower;
            half _RimIntensity;
            half4 _OutlineColor;
            half _OutlineWidth;
            half _OutlineZPush;
        CBUFFER_END

        // Propiedades por Renderer (MaterialPropertyBlock compatibles con URP)
        half4 _PlayerAccentColor;
        half _HitFlashAmount;
        half4 _HitFlashColor;

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL

        // =====================================================================
        // PASS 1: STYLIZED SMASH BROS CHARACTER LIGHTING + FRESNEL RIM + FLASH
        // =====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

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
                float  fogFactor  : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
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
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                if (_UseHuskyCoat > 0.5h)
                {
                    // mesh_0's local Z is vertical and local Y points toward the muzzle.
                    // Build the husky's dark saddle and cream underside from model space,
                    // so the UV atlas cannot turn its coat into disconnected patches.
                    float3 p = IN.positionOS;
                    float edgeNoise = sin(dot(p, float3(9.7, 6.1, 11.3))) *
                                      cos(dot(p, float3(4.3, 12.7, 7.9)));
                    float height = p.z + edgeNoise * _HuskyMaskNoise;
                    float darkSaddle = smoothstep(
                        _HuskyBoundary - _HuskyBlendWidth,
                        _HuskyBoundary + _HuskyBlendWidth,
                        height);
                    half3 husky = lerp(_HuskyBottomColor.rgb, _HuskyTopColor.rgb, darkSaddle);

                    // Keep the original fur fibers as a quiet surface detail only.
                    float furDetail = lerp(1.0 - _HuskyDetailStrength,
                                           1.0 + _HuskyDetailStrength,
                                           saturate(texCol.r));
                    texCol.rgb = husky * furDetail;
                }
                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Luz principal con sombras suaves
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half NdotL = dot(N, mainLight.direction);
                half rawTerm = NdotL * lerp(0.35h, 1.0h, mainLight.shadowAttenuation) - _BandOffset;
                half litBand = smoothstep(-_BandSoftness, _BandSoftness, rawTerm);

                // Iluminacion desacoplada estilo Smash Ultimate: sombra teñida viva + suelo minimo garantizado
                half3 lightTint = max(mainLight.color, half3(_MinCharacterLight, _MinCharacterLight, _MinCharacterLight));
                half3 shadowCol = texCol.rgb * _ShadowTint.rgb * max(_MinCharacterLight, 0.52h);
                half3 litCol = texCol.rgb * lerp(half3(1, 1, 1), lightTint, 0.48h) * 1.08h;
                half3 shaded = lerp(shadowCol, litCol, litBand);

                // Luces puntuales adicionales (ej. neones del Coliseo Nocturno) suavizadas para no quemar al perro
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                half3 extraLight = half3(0, 0, 0);
                for (uint li = 0u; li < pixelLightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, IN.positionWS);
                    half addNdotL = saturate(dot(N, addLight.direction) * 0.5h + 0.5h);
                    extraLight += addLight.color * (addLight.distanceAttenuation * addNdotL * 0.35h);
                }
                shaded += texCol.rgb * min(extraLight, half3(0.55h, 0.55h, 0.55h));
                #endif

                // Fresnel Rim Light constante (separa silueta en fondos oscuros y brillantes)
                half fresnel = pow(1.0h - saturate(dot(N, V)), _RimPower);
                // Mas intenso en la mitad superior y bordes laterales (como luz cenital de estadio Smash)
                half rimMask = saturate(N.y * 0.45h + 0.75h);
                half3 rimTint = lerp(_RimColor.rgb, _PlayerAccentColor.rgb * 1.25h, _PlayerRimBlend);
                shaded += fresnel * rimMask * _RimIntensity * rimTint;

                // Niebla atenuada al 25% en personajes para que nunca pierdan contraste respecto al fondo
                half3 fogged = MixFog(shaded, IN.fogFactor);
                shaded = lerp(shaded, fogged, 0.25h);

                // Hit-Flash instantaneo (1-2 frames blanco/HDR al recibir impacto)
                shaded = lerp(shaded, _HitFlashColor.rgb, saturate(_HitFlashAmount));

                return half4(shaded, 1.0h);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 2: INVERTED-HULL SCREEN-SPACE CARTOON INK OUTLINE
        // =====================================================================
        Pass
        {
            Name "SRPDefaultUnlit"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertOutline
            #pragma fragment fragOutline

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vertOutline(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 posVS = TransformWorldToView(posWS);

                // Ligero Z-bias en View Space (aleja 2cm de la camara) para que pliegues internos de labios/dientes
                // nunca atraviesen el hocico mientras toda la silueta exterior y las patas lucen reborde negro nitido!
                posVS.z -= _OutlineZPush;

                float4 clipPos = TransformWViewToHClip(posVS);

                if (_OutlineWidth > 0.001)
                {
                    float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                    float3 normalCS = TransformWorldToHClipDir(normalWS);
                    float2 screenRatio = float2(_ScreenParams.y / max(1.0, _ScreenParams.x), 1.0);
                    float2 offset = normalize(normalCS.xy + float2(1e-5, 1e-5)) * screenRatio;
                    // Ancho constante en pixeles (~1.38 px) independientemente del zoom de camara (6m..42m)
                    clipPos.xy += offset * clipPos.w * (_OutlineWidth * 0.00185);
                }

                OUT.positionCS = clipPos;
                return OUT;
            }

            half4 fragOutline(Varyings IN) : SV_Target
            {
                if (_OutlineWidth <= 0.001) discard;
                half3 col = lerp(_OutlineColor.rgb, _HitFlashColor.rgb, saturate(_HitFlashAmount));
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 3: SHADOW CASTER (URP)
        // =====================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowPassFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // =====================================================================
        // PASS 4: DEPTH ONLY (URP)
        // =====================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthOnlyFragment(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
