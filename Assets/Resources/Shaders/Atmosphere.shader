// v086 해왕성 대기 띠 (행성보다 조금 큰 껍질 · 뒷면만 그림 · 더하기): 행성 가장자리 바로 바깥에 푸른 빛 띠 → 바깥쪽으로 옅어짐
//  · 해 쪽이 밝고 밤 쪽으로 사라짐 · 해를 마주 보면(역광) 더 밝게 (앞으로 흩어지는 빛)
//  _Params.x = 껍질 가장자리에서 행성 가장자리까지 cos (C#이 껍질 배율로 계산: sqrt(1 - (1/배율)²))
Shader "ProjectN/Atmosphere"
{
    Properties
    {
        _Color ("Color", Color) = (0.4, 0.68, 1, 1)
        _Params ("Params (edge cos, power, strength, forward)", Vector) = (0.24, 1.6, 1.4, 0.8)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Front

        Pass
        {
            Name "Atmosphere"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Params;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                Light sun = GetMainLight();
                float k = saturate(dot(n, -v) / max(_Params.x, 1e-3));   // 0 = 껍질 바깥 가장자리 · 1 = 행성 가장자리
                float glow = pow(k, _Params.y);
                float lit = smoothstep(-0.35, 0.45, dot(n, sun.direction));
                float fwd = pow(saturate(dot(-v, sun.direction)), 6.0) * _Params.w;
                half3 col = _Color.rgb * glow * _Params.z * (lit + fwd) * sun.color;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
