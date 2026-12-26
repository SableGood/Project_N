// v047 선(LineRenderer) 질감 셰이더 (BeamTex.cs): 텍스처 × 꼭짓점 색 · 양면 · 깊이 안 씀
//  _MainTex_ST = 무늬 반복(길이 방향 m당) · _Scroll = 초당 몇 마디가 선 끝 쪽으로 흐르는지 (재질 오프셋 대신 셰이더에서 _Time으로)
//  v156 부드러운 반투명 대신 점 디더 (알파만큼 4×4 바이어 점을 켬) + 색 단계 — FxGlow(대형 포탑 이펙트)와 같은 격자 · _Additive 1 = 빛(더하기) · 0 = 덮어 그림
Shader "ProjectN/LineTex"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Scroll ("Scroll", Float) = 0
        _Additive ("Additive", Float) = 0
        _Levels ("Color Levels", Float) = 6
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "LineTex"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Scroll;
                half _Additive;
                half _Levels;
            CBUFFER_END

            static const float Bayer[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                o.uv.x -= frac(_Scroll * _Time.y);
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                uint2 px = (uint2)i.positionCS.xy & 3u;
                clip(c.a - (Bayer[px.y * 4u + px.x] + 0.5) / 16.0);
                half lv = max((half)2.0, _Levels);
                c.rgb = floor(saturate(c.rgb) * lv + 0.5h) / lv;
                return half4(c.rgb, (half)1.0 - saturate(_Additive));
            }
            ENDHLSL
        }
    }
}
