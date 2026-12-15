// v086 해왕성 표면 (배경 카메라 · 잔무늬는 알파 = sRGB 변환 없이 값 그대로): 등장방형 표면 그림 × 가까이 잔무늬 두 겹(경도 방향으로 천천히 흐름) · 해 쪽 램버트(터미네이터를 조금 넘어 감쌈)
//  · 밤 쪽 아주 옅게 · 가장자리(시선과 비스듬한 곳)에 대기 산란 빛 (해 쪽일수록 밝게)
Shader "ProjectN/Planet"
{
    Properties
    {
        _BaseMap ("Surface", 2D) = "white" {}
        _DetailMap ("Detail", 2D) = "gray" {}
        _Detail1 ("Detail A (tile x, tile y, flow, strength)", Vector) = (36, 18, 0.0006, 0.32)
        _Detail2 ("Detail B (tile x, tile y, flow, strength)", Vector) = (220, 110, -0.0012, 0.16)
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _AtmoColor ("Atmosphere", Color) = (0.36, 0.62, 1, 1)
        _Rim ("Rim (power, strength, wrap, night)", Vector) = (3.2, 0.85, 0.22, 0.035)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Planet"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _DetailMap_ST;
                float4 _Detail1;
                float4 _Detail2;
                half4 _Tint;
                half4 _AtmoColor;
                float4 _Rim;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                Light sun = GetMainLight();
                float t = _Time.y;
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb;
                half d1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv * _Detail1.xy + float2(t * _Detail1.z, 0)).a;
                half d2 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv * _Detail2.xy + float2(t * _Detail2.z, 0.37)).a;
                baseCol *= 1.0 + (d1 - 0.5) * 2.0 * _Detail1.w + (d2 - 0.5) * 2.0 * _Detail2.w;
                float ndl = dot(n, sun.direction);
                float diff = saturate((ndl + _Rim.z) / (1.0 + _Rim.z));
                half3 col = baseCol * (diff * sun.color + _Rim.w);
                float fres = pow(1.0 - saturate(dot(n, v)), _Rim.x);
                col += _AtmoColor.rgb * fres * _Rim.y * saturate(ndl * 0.9 + 0.3);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
