// v086 해왕성 고리 (얇은 원판 · 양면 · 반투명): 그림 가로 = 안 → 밖 반지름 · 세로 = 각도 · 알파 = 먼지 짙기
//  · 햇빛 × (해 쪽을 바라보면 앞으로 흩어져 더 밝음) · 행성 그림자 안은 어둡게 (_Planet = 가운데 xyz · 반지름 w)
Shader "ProjectN/PlanetRing"
{
    Properties
    {
        _BaseMap ("Ring", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Planet ("Planet (center xyz, radius w)", Vector) = (0, -4510, 300, 4000)
        _Params ("Params (opacity, forward, shadow, ambient)", Vector) = (0.55, 2.2, 0.08, 0.12)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-5" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "PlanetRing"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Color;
                float4 _Planet;
                float4 _Params;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                Light sun = GetMainLight();
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                // 행성 그림자: 이 점에서 해 쪽으로 쏜 줄이 행성 구를 지나면 그늘
                float3 oc = i.positionWS - _Planet.xyz;
                float b = dot(oc, sun.direction);
                float disc = b * b - (dot(oc, oc) - _Planet.w * _Planet.w);
                float shade = (b < 0.0) ? smoothstep(0.0, _Planet.w * _Planet.w * 0.02, disc) : 0.0;
                float lit = lerp(1.0, _Params.z, shade);
                float fwd = 1.0 + _Params.y * pow(saturate(dot(-v, sun.direction)), 4.0);
                half3 col = c.rgb * _Color.rgb * (sun.color * lit * fwd + _Params.w);
                return half4(col, c.a * _Params.x);
            }
            ENDHLSL
        }
    }
}
