// v110 유인 포탑 3D 이펙트 셰이더 (TurretFx · FxKit) · v112 도트 스타일
//  텍스처 × _Color × 꼭짓점 색 · 양면 · 깊이 안 씀 · 미리 곱한 알파 하나로 두 가지: _Additive 1 = 더하기(빛·불꽃·섬광) · 0 = 불투명 점(연기·탄피·파편)
//  v112: 부드러운 반투명 대신 '점' — 알파를 4×4 바이어 디더로 켜고 끔 (화면 렌더 해상도의 한 점 단위 · PS1 마감과 같은 격자)
//        색은 _Levels 단계로 끊음 · _Soft = 면마다 각진 명암 (화면을 보는 면 밝게 · 옆면 어둡게, 낮은 면 수 덩어리처럼)
//        _Raw 1 = 디더·색 단계 없이 옅게 (조종석 유리)
Shader "ProjectN/FxGlow"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Additive ("Additive", Float) = 1
        _Soft ("Facet Shade", Float) = 0
        _Levels ("Color Levels", Float) = 5
        _Raw ("Raw (no dither, cockpit glass)", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "FxGlow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Additive;
                half _Soft;
                half _Levels;
                half _Raw;
            CBUFFER_END

            static const float Bayer[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                o.color = i.color;
                o.positionWS = p;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _Color * i.color;
                // 각진 명암: 면 법선 = 화면 미분 (낮은 면 수 덩어리 · 세 단계)
                float3 fn = normalize(cross(ddy(i.positionWS), ddx(i.positionWS)) + 1e-6);
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.positionWS + 1e-6);
                half ndv = (half)abs(dot(fn, v));
                half shade = ndv > 0.72h ? 1.0h : (ndv > 0.4h ? 0.74h : 0.5h);
                c.rgb *= lerp((half)1.0, shade, saturate(_Soft));
                // 조종석 유리처럼 아주 옅은 막은 디더 없이 그대로 (미리 곱한 알파)
                if (_Raw > 0.5h) return half4(c.rgb * c.a, (1.0h - saturate(_Additive)) * c.a);
                // 점 디더: 알파만큼의 점만 켬 (4×4 바이어)
                uint2 px = (uint2)i.positionCS.xy & 3u;
                float th = (Bayer[px.y * 4u + px.x] + 0.5) / 16.0;
                clip(c.a - th);
                // 색 단계: 밝기만 끊고 색조는 그대로 (v172 — 예전엔 R·G·B를 따로 반올림해 회색 연기가 식는 동안 검붉은색·보라색 판으로 보였음)
                half lv = max((half)2.0, _Levels);
                c.rgb = saturate(c.rgb);
                half m = max(c.r, max(c.g, c.b));
                half q = floor(sqrt(m) * lv + 0.5h) / lv;
                c.rgb *= q * q / max(m, (half)1e-3);
                return half4(c.rgb, (half)1.0 - saturate(_Additive));
            }
            ENDHLSL
        }
    }
}
