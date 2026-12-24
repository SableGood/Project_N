// v089 PS1 화면 마감 (PixelRender → GrayboxHUD.OnGUI 맨 앞에서 한 번): 배경(_BackTex) 위에 정거장 화면(_MainTex, 투명 바탕)을 겹친 뒤
//  · 색을 채널마다 32단계로 (PS1 15비트 색) · 4×4 바이어 디더로 단계 사이를 메움 (디더 격자 = 낮은 해상도 화면의 도트 하나)
//  · v089b IMGUI는 감마 값을 그대로 화면에 씀 (sRGB 쓰기 없음 · Unity GUI 셰이더도 sRGB 그림은 직접 감마로 바꿈 = _ManualTex2SRGB)
//    → 읽은 값(리니어 빛)을 감마로 바꾼 뒤 겹치고 · 자르고 · 감마 그대로 냄 (_ToGamma = 리니어 프로젝트, v091: 리니어 포맷 RT도)
//    v089 첫 판은 마지막에 리니어로 되돌려 화면이 어둡고 채도가 높았음 · _Retro 0이면 겹치기만
//  · UI 그림(모듈 그림 · 적 그림 · 초상화)에도 씀: _HasBack 0 · 알파 그대로 · 섞기 = 알파 (C#이 _SrcBlend/_DstBlend를 넣음)
//  · v119 정거장 화면은 '미리 곱한 알파'로 겹침 (바탕을 지운 색 _Clear를 빼고 · 리니어에서 겹친 뒤 감마로)
//    예전 = 색 × 알파 → 더하기 이펙트(알파 0을 씀: 총구 섬광 · 레일건 빛줄기 · 불티 · 분사 불꽃)가 우주 배경 위에선 0이 돼 안 보이고
//    정거장 모델과 겹친 곳(알파 1)에서만 보였음 (사용자 v118 확인). 알파가 0·1인 곳은 예전과 똑같음
Shader "ProjectN/PS1Composite"
{
    Properties
    {
        _MainTex ("Scene", 2D) = "black" {}
        _BackTex ("Backdrop", 2D) = "black" {}
        _Grid ("Pixel grid (w, h)", Vector) = (640, 360, 0, 0)
        _HasBack ("Has backdrop", Float) = 0
        _Retro ("Retro (0 off, 1 on)", Float) = 1
        _Dither ("Dither strength", Float) = 1
        _KeepAlpha ("Keep alpha", Float) = 0
        _Tint ("Tint (UI: GUI.color)", Color) = (1, 1, 1, 1)
        _ToGamma ("Texture is sRGB in linear project", Float) = 1
        _Clear ("Scene clear color (RT space, rgb)", Vector) = (0, 0, 0, 0)
        _BackDim ("Backdrop (x brightness, y saturation)", Vector) = (1, 1, 0, 0)
        _SrcBlend ("Src blend", Float) = 1
        _DstBlend ("Dst blend", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Overlay" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BackTex;
            float4 _Grid;
            float _HasBack, _Retro, _Dither, _KeepAlpha;
            float4 _Tint;
            float _ToGamma;
            float4 _Clear;
            float4 _BackDim;

            float3 G(float3 c) { return _ToGamma > 0.5 ? LinearToGammaSpace(saturate(c)) : c; }

            // (정점 색은 안 씀: Graphics.DrawTexture는 회색 0.5를 기본으로 넘김)
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // 4×4 바이어 (0~15)
            static const float BayerM[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            float Bayer(int2 p)
            {
                return BayerM[(p.y & 3) * 4 + (p.x & 3)];
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 m = tex2D(_MainTex, i.uv);
                float3 c;
                if (_HasBack > 0.5)
                {
                    // v119 미리 곱한 알파: 바탕(지운 색 × 안 덮인 만큼)을 빼면 남는 게 정거장 화면이 더한 빛 → 그 위에 배경을 (1 - 알파)만큼
                    float3 sc = max(m.rgb - _Clear.rgb * (1.0 - m.a), 0.0);
                    float3 b = tex2D(_BackTex, i.uv).rgb;
                    // v127 전투 중 배경(우주·해왕성·트리톤)을 눌러 정거장·적·데브리가 앞으로 나오게 (채도 · 밝기)
                    b = lerp(dot(b, float3(0.2126, 0.7152, 0.0722)).xxx, b, _BackDim.y) * _BackDim.x;
                    c = G(sc + b * (1.0 - m.a));
                }
                else c = G(m.rgb);
                if (_Retro > 0.5)
                {
                    int2 px = int2(floor(i.uv * _Grid.xy));
                    float d = lerp(0.5, (Bayer(px) + 0.5) / 16.0, _Dither);
                    const float s = 255.0 / 8.0;   // 채널마다 32단계 (PS1 15비트 색)
                    c = min(floor(saturate(c) * s + d) / s, 1.0);
                }
                float a = _KeepAlpha > 0.5 ? m.a : 1.0;
                return float4(c, a) * _Tint;
            }
            ENDCG
        }
    }
}
