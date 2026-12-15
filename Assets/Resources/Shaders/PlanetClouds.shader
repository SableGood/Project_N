// v086 해왕성 높은 메탄 구름층 (표면보다 조금 큰 구): 그림 밝기 = 구름 짙기(알파) · 해 쪽만 하얗게 (밤 쪽 구름은 어둡게, 빛나지 않음)
//  · 잔무늬로 구름 결을 더하고 경도 방향으로 천천히 흐름
Shader "ProjectN/PlanetClouds"
{
    Properties
    {
        _BaseMap ("Cloud density", 2D) = "black" {}
        _DetailMap ("Detail", 2D) = "gray" {}
        _Detail1 ("Detail (tile x, tile y, flow, strength)", Vector) = (60, 30, 0.0015, 0.5)
        _Color ("Color", Color) = (0.94, 0.97, 1, 1)
        _Params ("Params (density, wrap, night, limb fade)", Vector) = (1.15, 0.15, 0.02, 2.5)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "PlanetClouds"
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
                half4 _Color;
                float4 _Params;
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
                half dens = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a;   // 알파 = 구름 짙기
                half d = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv * _Detail1.xy + float2(_Time.y * _Detail1.z, 0)).a;
                dens = saturate(dens * _Params.x * (1.0 + (d - 0.5) * 2.0 * _Detail1.w));
                float ndl = dot(n, sun.direction);
                float diff = saturate((ndl + _Params.y) / (1.0 + _Params.y));
                half3 col = _Color.rgb * (diff * sun.color + _Params.z);
                // 가장자리로 갈수록 옅게 (구름층 테두리가 밝은 선처럼 보이지 않게)
                half edge = saturate(dot(n, v) * _Params.w);
                return half4(col, dens * edge);
            }
            ENDHLSL
        }
    }
}
