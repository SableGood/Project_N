// v045 툰 셰이딩 (정거장 모듈 · 1인칭 무기·팔): URP Lit 재질의 셰이더만 바꿔 끼움 (ToonShading.cs) → 속성 이름을 Lit과 같게 둠
//  _BaseMap · _BaseColor · _Cutoff(_ALPHATEST_ON) · _Smoothness · _Metallic · _EmissionColor · _EmissionMap(_EMISSION) · _Cull · _AlphaToMask
//  - 햇빛(메인 라이트 + 그림자)을 세 단계로: 그늘 0 · 중간 0.55 · 밝음 1 (경계는 좁게 부드럽게)
//  - 그늘은 주변광(SH, 해왕성 쪽이 푸름) + 해왕성 반사광(전역 _PN_FillDir·_PN_FillColor, GrayboxGame이 넣음, 한 단계)
//  - 매끈할수록 작고 또렷한 반사점 · 밝은 쪽 가장자리에 옅은 테두리 빛 · 발광은 그대로 더함
//  - 패스: UniversalForward · ShadowCaster · DepthOnly · DepthNormals (SSAO를 다시 켜도 되게)
//  - v112 _HitFlash (0~1): 맞은 순간 하얗게 번쩍 (속성 블록으로 렌더러마다 · HitFlash.cs)
//  - v127 _RimColor (rgb · a = 세기): 빛과 상관없이 가장자리를 그 색으로 (적 = 붉게 · EnemyTint) → 그늘·먼 데서도 실루엣이 보임
Shader "ProjectN/ToonLit"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _Smoothness ("Smoothness", Range(0, 1)) = 0.15
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionMap ("Emission Map", 2D) = "white" {}
        _Cull ("Cull", Float) = 2
        _AlphaToMask ("Alpha To Mask", Float) = 0
        _HitFlash ("Hit Flash", Range(0, 1)) = 0
        _RimColor ("Rim Color (a = strength)", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Cutoff;
            half _Smoothness;
            half _Metallic;
            half _Cull;
            half _AlphaToMask;
            half _HitFlash;
            half4 _RimColor;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap);
        SAMPLER(sampler_EmissionMap);

        void ToonClip(float2 uv)
        {
            #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a - _Cutoff);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // v047 추가 광원(점광원: 추진기 불꽃·주인공 기체 분사구 등). Forward+ = _CLUSTER_LIGHT_LOOP (URP 17.1+), 아니면 _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float4 _PN_FillDir;     // 해왕성 반사광 쪽 (빛이 오는 방향)
            float4 _PN_FillColor;   // 선형 색 × 세기

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            float Band(float x, float edge)
            {
                return smoothstep(edge - 0.025, edge + 0.025, x);
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                    clip(albedo.a - _Cutoff);
                #endif
                float3 n = normalize(i.normalWS);
                n = IS_FRONT_VFACE(facing, n, -n);

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 sc = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light L = GetMainLight(sc);
                float ndl = saturate(dot(n, L.direction));
                float lit = ndl * L.shadowAttenuation * L.distanceAttenuation;
                float tone = Band(lit, 0.06) * 0.55 + Band(lit, 0.45) * 0.45;   // 그늘 0 · 중간 0.55 · 밝음 1

                float3 amb = SampleSH(n);
                float fill = Band(saturate(dot(n, _PN_FillDir.xyz)), 0.3);
                float3 diff = albedo.rgb * (1.0 - _Metallic * 0.4);
                float3 col = diff * (amb + L.color * tone + _PN_FillColor.rgb * fill);

                // 반사점: 매끈할수록 작고 또렷 (금속은 바탕색을 띰)
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 h = normalize(L.direction + v);
                float spec = Band(pow(saturate(dot(n, h)), lerp(8.0, 96.0, _Smoothness)), 0.5) * _Smoothness * tone;
                col += L.color * spec * lerp(float3(1.0, 1.0, 1.0), albedo.rgb, _Metallic) * 0.6;

                // 테두리 빛: 밝은 쪽 가장자리만 옅게
                float rim = Band(1.0 - saturate(dot(n, v)), 0.72) * tone;
                col += L.color * albedo.rgb * rim * 0.25;

                // v047 추가 광원: 부드럽게 (툰 단계 없이) 바탕색에 더함 — 점광원이 주변 모듈을 비춤
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    float3 addCol = 0;
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light al = GetAdditionalLight(lightIndex, i.positionWS);
                        addCol += al.color * (saturate(dot(n, al.direction)) * al.distanceAttenuation);
                    LIGHT_LOOP_END
                    col += diff * addCol;
                #endif

                #if defined(_EMISSION)
                    col += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                #endif
                // v127 색 규칙: 적 테두리 빛 (빛과 상관없이 · 두 단계)
                float fr = 1.0 - saturate(dot(n, v));
                col = lerp(col, _RimColor.rgb, (Band(fr, 0.5) * 0.6 + Band(fr, 0.72) * 0.4) * _RimColor.a);
                col = lerp(col, float3(1.15, 1.12, 1.05), saturate(_HitFlash));   // v112 맞은 순간 번쩍
                return half4(col, albedo.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            ShadowVaryings vertShadow(ShadowAttributes v)
            {
                ShadowVaryings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 nrm = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 ld = normalize(_LightPosition - p);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, nrm, ld));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = c;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 fragShadow(ShadowVaryings i) : SV_Target
            {
                ToonClip(i.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma shader_feature_local_fragment _ALPHATEST_ON

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            DepthVaryings vertDepth(DepthAttributes v)
            {
                DepthVaryings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half fragDepth(DepthVaryings i) : SV_Target
            {
                ToonClip(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vertNormals
            #pragma fragment fragNormals
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct NormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct NormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            NormalsVaryings vertNormals(NormalsAttributes v)
            {
                NormalsVaryings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 fragNormals(NormalsVaryings i) : SV_Target
            {
                ToonClip(i.uv);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float3 nw = normalize(i.normalWS);
                    float2 oct = PackNormalOctQuadEncode(nw);
                    float2 rem = saturate(oct * 0.5 + 0.5);
                    return half4(PackFloat2To888(rem), 0.0);
                #else
                    return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
