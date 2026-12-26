// v221 무너지는 트리톤 겉면 (배경 카메라): 지각 → 갈라진 지각 → 얼음 맨틀을 화면 점마다 섞음
//  예전 = 삼각형 하나를 통째로 셋 중 한 재질로 칠함 → 경계가 큰 네모·톱니로 깨져 보였음 (사용자 12-26)
//  uv2 = (깎인 깊이 0~1 · 무너지는 자리 안쪽 정도 0~1) — TritonBreak.Set이 넣음
//  - 갈라진 지각: 안쪽 정도에 겉면 높낮이를 섞어 서서히
//  - 얼음 맨틀: 깊이가 _Deep.x를 넘는 곳부터 · 갈라진 틈(높이 그림의 낮은 곳)이 먼저 드러나 경계가 틈을 따라감 · 경계 띠는 그늘
//  - 틈 바닥에 차가운 빛 (_Glow.a = 세기)
Shader "ProjectN/TritonCrust"
{
    Properties
    {
        _BaseMap ("Crust", 2D) = "white" {}
        _CrackMap ("Cracked Crust", 2D) = "white" {}
        _MantleMap ("Ice Mantle", 2D) = "white" {}
        [Normal] _BumpMap ("Crust Normal", 2D) = "bump" {}
        [Normal] _CrackBump ("Cracked Normal", 2D) = "bump" {}
        _BaseHeight ("Crust Height", 2D) = "white" {}
        _CrackHeight ("Cracked Height", 2D) = "white" {}
        _Tile ("Tile (crust xy, mantle xy)", Vector) = (4, 2, 5, 2.5)
        _Albedo ("Albedo (crust, mantle)", Vector) = (0.36, 0.25, 0, 0)
        _Deep ("Mantle (depth, softness, height push, edge dark)", Vector) = (0.07, 0.01, 0.05, 0.6)
        [HDR] _Glow ("Fissure Glow (a = strength)", Color) = (0.62, 0.95, 1.2, 0.35)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "TritonCrust"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_CrackMap); SAMPLER(sampler_CrackMap);
            TEXTURE2D(_MantleMap); SAMPLER(sampler_MantleMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_CrackBump); SAMPLER(sampler_CrackBump);
            TEXTURE2D(_BaseHeight); SAMPLER(sampler_BaseHeight);
            TEXTURE2D(_CrackHeight); SAMPLER(sampler_CrackHeight);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Tile;
                float4 _Albedo;
                float4 _Deep;
                float4 _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 brk : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;      // xy 자리 · zw 깊이, 안쪽 정도
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.tangentWS = float4(TransformObjectToWorldDir(i.tangentOS.xyz), i.tangentOS.w * GetOddNegativeScale());
                o.uv = float4(i.uv, i.brk);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uc = i.uv.xy * _Tile.xy, um = i.uv.xy * _Tile.zw;
                float depth = i.uv.z, zone = i.uv.w;
                float hs = SAMPLE_TEXTURE2D(_BaseHeight, sampler_BaseHeight, uc).r;
                float hc = SAMPLE_TEXTURE2D(_CrackHeight, sampler_CrackHeight, uc).r;

                // 섞는 정도
                float k1 = smoothstep(0.02, 0.34, zone + (hs - 0.5) * 0.3) * step(0.0001, zone);
                float e = depth + (0.5 - hc) * _Deep.z;
                float k2 = smoothstep(_Deep.x - _Deep.y, _Deep.x + _Deep.y, e) * step(0.0001, zone);
                float edge = (1.0 - saturate(abs(e - _Deep.x) / (_Deep.y * 2.0))) * step(0.0001, zone);

                float3 crust = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uc).rgb, SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, uc).rgb, k1) * _Albedo.x;
                float3 ice = SAMPLE_TEXTURE2D(_MantleMap, sampler_MantleMap, um).rgb;
                float3 col = lerp(crust, ice * _Albedo.y * float3(1.0, 1.03, 1.1), k2);
                col *= 1.0 - edge * _Deep.w;

                // 요철
                float3 na = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uc));
                float3 nb = UnpackNormal(SAMPLE_TEXTURE2D(_CrackBump, sampler_CrackBump, uc));
                float3 nt = lerp(na, nb, k1);
                nt.xy *= 1.0 - 0.6 * k2;
                float3 n0 = normalize(i.normalWS);
                float3 t0 = i.tangentWS.xyz;
                float3 b0 = cross(n0, t0) * i.tangentWS.w;
                float3 n = normalize(t0 * nt.x + b0 * nt.y + n0 * max(nt.z, 0.05));
                float occ = lerp(1.0, lerp(hs, hc, k1), 0.55);

                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 sc = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    float4 sc = TransformWorldToShadowCoord(i.positionWS);
                #endif
                Light sun = GetMainLight(sc);
                float lit = saturate(dot(n, sun.direction)) * sun.shadowAttenuation * sun.distanceAttenuation;
                float3 o = col * (SampleSH(n) * occ + sun.color * lit);

                // 그늘에서도 얼음이 조금 보이게 · 틈 바닥의 차가운 빛
                o += ice * float3(0.06, 0.07, 0.085) * k2;
                float f = saturate((0.34 - hc) / 0.34);
                o += _Glow.rgb * (f * sqrt(f) * k1 * (1.0 - k2) * _Glow.a);
                return half4(o, 1);
            }
            ENDHLSL
        }
    }
}
