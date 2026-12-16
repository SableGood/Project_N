// v086 해왕성 높은 메탄 구름층 (표면보다 조금 큰 구): 그림 밝기 = 구름 짙기(알파) · 해 쪽만 하얗게 (밤 쪽 구름은 어둡게, 빛나지 않음)
//  · 잔무늬로 구름 결을 더하고 경도 방향으로 천천히 흐름
//  v092 폭풍 (NeptuneSpin이 자리를 넣음): 타원 안 구름이 소용돌이침 (두 위상을 번갈아 = 감기지 않음) · 흑점 = 짙은 남색 + 가장자리 흰 구름 + 가끔 번개
//  v093 뺐다가 v094 작은 것 8개로 다시 (대흑점은 너무 커서 뺌) · 시간 = _SpinT (실제 시간 · 메뉴는 timeScale 0이라 _Time이 멈춤)
//    _SnA = (u, v, 경도 반지름 rad, 위도 반지름 rad) · _SnB = (어둡기, 밝은 구름, 소용돌이 rad/8초, 씨앗)
Shader "ProjectN/PlanetClouds"
{
    Properties
    {
        _BaseMap ("Cloud density", 2D) = "black" {}
        _DetailMap ("Detail", 2D) = "gray" {}
        _Detail1 ("Detail (tile x, tile y, flow, strength)", Vector) = (60, 30, 0.0015, 0.5)
        _Color ("Color", Color) = (0.94, 0.97, 1, 1)
        _Params ("Params (density, wrap, night, limb fade)", Vector) = (1.15, 0.15, 0.02, 2.5)
        _StormDark ("Storm dark", Color) = (0.03, 0.07, 0.2, 1)
        _SpinT ("Time (real)", Float) = 0
        _S0A ("Storm 0 A", Vector) = (0, 0.5, 0, 0)
        _S0B ("Storm 0 B", Vector) = (0, 0, 0, 0)
        _S1A ("Storm 1 A", Vector) = (0, 0.5, 0, 0)
        _S1B ("Storm 1 B", Vector) = (0, 0, 0, 0)
        _S2A ("Storm 2 A", Vector) = (0, 0.5, 0, 0)
        _S2B ("Storm 2 B", Vector) = (0, 0, 0, 0)
        _S3A ("Storm 3 A", Vector) = (0, 0.5, 0, 0)
        _S3B ("Storm 3 B", Vector) = (0, 0, 0, 0)
        _S4A ("Storm 4 A", Vector) = (0, 0.5, 0, 0)
        _S4B ("Storm 4 B", Vector) = (0, 0, 0, 0)
        _S5A ("Storm 5 A", Vector) = (0, 0.5, 0, 0)
        _S5B ("Storm 5 B", Vector) = (0, 0, 0, 0)
        _S6A ("Storm 6 A", Vector) = (0, 0.5, 0, 0)
        _S6B ("Storm 6 B", Vector) = (0, 0, 0, 0)
        _S7A ("Storm 7 A", Vector) = (0, 0.5, 0, 0)
        _S7B ("Storm 7 B", Vector) = (0, 0, 0, 0)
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
                half4 _StormDark;
                float _SpinT;
                float4 _S0A, _S0B, _S1A, _S1B, _S2A, _S2B, _S3A, _S3B, _S4A, _S4B, _S5A, _S5B, _S6A, _S6B, _S7A, _S7B;
            CBUFFER_END

            // 폭풍 가운데 기준 타원 좌표 (1 = 타원 가장자리) · 경도는 이음매를 넘어 감쌈
            float2 StormQ(float2 uv, float4 a)
            {
                if (a.z <= 0.0) return float2(99.0, 99.0);
                float lat = (a.y - 0.5) * PI;
                float du = frac(uv.x - a.x + 0.5) - 0.5;
                return float2(du * 2.0 * PI * cos(lat) / a.z, (uv.y - a.y) * PI / a.w);
            }

            // 타원 좌표 차이 → uv 차이 (제자리 uv에 더함 = 경도 이음매에서도 uv가 끊기지 않음)
            float2 StormDUV(float2 dq, float4 a)
            {
                float lat = (a.y - 0.5) * PI;
                return float2(dq.x * a.z / (2.0 * PI * max(cos(lat), 0.05)), dq.y * a.w / PI);
            }

            float2 Rot(float2 q, float ang) { float c = cos(ang), s = sin(ang); return float2(q.x * c - q.y * s, q.x * s + q.y * c); }

            void Pick(float2 uv, float4 a, float4 b, inout float r, inout float2 q, inout float4 sa, inout float4 sb)
            {
                float2 qq = StormQ(uv, a);
                float rr = length(qq);
                if (rr < r) { r = rr; q = qq; sa = a; sb = b; }
            }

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
                float t = _SpinT;
                // v092 가장 가까운 폭풍 하나
                float r = 99.0; float2 q = 0; float4 sa = 0, sb = 0;
                Pick(i.uv, _S0A, _S0B, r, q, sa, sb);
                Pick(i.uv, _S1A, _S1B, r, q, sa, sb);
                Pick(i.uv, _S2A, _S2B, r, q, sa, sb);
                Pick(i.uv, _S3A, _S3B, r, q, sa, sb);
                Pick(i.uv, _S4A, _S4B, r, q, sa, sb);
                Pick(i.uv, _S5A, _S5B, r, q, sa, sb);
                Pick(i.uv, _S6A, _S6B, r, q, sa, sb);
                Pick(i.uv, _S7A, _S7B, r, q, sa, sb);
                float2 uv0 = i.uv, uv1 = i.uv;
                float w0 = 1.0;
                if (r < 1.5)
                {
                    // 소용돌이: 가운데일수록 많이 돎 · 8초 두 위상을 엇갈려 섞음 (끝없이 감기지 않게)
                    float f = saturate(1.0 - r / 1.5); f *= f;
                    float ph = frac(t / 8.0 + sb.w);
                    float ph1 = frac(ph + 0.5);
                    uv0 = i.uv + StormDUV(Rot(q, (ph - 0.5) * sb.z * f) - q, sa);
                    uv1 = i.uv + StormDUV(Rot(q, (ph1 - 0.5) * sb.z * f) - q, sa);
                    w0 = 1.0 - abs(ph * 2.0 - 1.0);
                }
                half dens = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv1).a, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv0).a, w0);   // 알파 = 구름 짙기
                half d = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, uv0 * _Detail1.xy + float2(t * _Detail1.z, 0)).a;
                dens = saturate(dens * _Params.x * (1.0 + (d - 0.5) * 2.0 * _Detail1.w));
                // 폭풍 모양: 짙은 타원(가장자리가 잔무늬로 울퉁불퉁) · 밝은 동반 구름 (흑점이면 한쪽 가장자리 초승달 · 아니면 가운데 길쭉한 덩어리)
                float rn = r * (1.0 + (d - 0.5) * 0.45);
                float core = r < 1.5 ? 1.0 - smoothstep(0.45, 1.0, rn) : 0.0;
                float rq = (rn - 1.1) / 0.28;
                float ring = r < 1.5 ? exp(-rq * rq) : 0.0;
                float side = smoothstep(-0.3, 0.7, -q.y * 0.8 + q.x * 0.35);   // 한쪽(아래 · 흐름 쪽)만
                float patch = saturate(dens * 1.6 + (d - 0.45) * 1.4);         // 구름 그림을 따라 얼룩덜룩
                float dark = sb.x * core;
                dens *= 1.0 - dark * 0.75;   // v094 흑점 안은 구름이 걷힘 (줄무늬 구름에 덮여 안 보이던 것)
                float bright = sb.y * (sb.x > 0.01 ? ring * side : core) * patch;
                dens = saturate(dens + bright);
                float da = dark * (1.0 - dens);
                // 번개: 대흑점 안에서 가끔 번쩍 (씨앗마다 다른 때)
                float flash = 0.0;
                if (sb.x > 0.5 && core > 0.0)
                {
                    float k = floor(t * 7.0 + sb.w * 31.0);
                    float h = frac(sin(k * 12.9898 + sb.w * 78.233) * 43758.5453);
                    float2 fc = float2(frac(sin(k * 3.7) * 917.3) - 0.5, frac(sin(k * 5.1) * 613.7) - 0.5) * 0.9;
                    flash = step(0.965, h) * saturate(1.0 - length(q - fc) / 0.35);
                }
                float ndl = dot(n, sun.direction);
                float diff = saturate((ndl + _Params.y) / (1.0 + _Params.y));
                half3 light = diff * sun.color + _Params.z;
                half3 col = _Color.rgb * light;
                // v092 흑점(짙은 남색)은 구름 아래에 깔리듯: 구름 + 흑점을 한 장으로
                float a = dens + da;
                col = (col * dens + _StormDark.rgb * light * da) / max(a, 1e-3);
                col += half3(0.55, 0.7, 1.0) * flash * 1.6;
                a = saturate(a + flash * 0.6);
                // 가장자리로 갈수록 옅게 (구름층 테두리가 밝은 선처럼 보이지 않게)
                half edge = saturate(dot(n, v) * _Params.w);
                return half4(col, a * edge);
            }
            ENDHLSL
        }
    }
}
