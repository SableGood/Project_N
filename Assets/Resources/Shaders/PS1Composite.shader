// v089 PS1 화면 마감 (PixelRender → GrayboxHUD.OnGUI 맨 앞에서 한 번): 배경(_BackTex) 위에 정거장 화면(_MainTex, 투명 바탕)을 겹친 뒤
//  · 색을 채널마다 32단계로 (PS1 15비트 색) · 4×4 바이어 디더로 단계 사이를 메움 (디더 격자 = 낮은 해상도 화면의 도트 하나)
//  · v089b IMGUI는 감마 값을 그대로 화면에 씀 (sRGB 쓰기 없음 · Unity GUI 셰이더도 sRGB 그림은 직접 감마로 바꿈 = _ManualTex2SRGB)
//    → 읽은 값(리니어 빛)을 감마로 바꾼 뒤 겹치고 · 자르고 · 감마 그대로 냄 (_ToGamma = 리니어 프로젝트, v091: 리니어 포맷 RT도)
//    v089 첫 판은 마지막에 리니어로 되돌려 화면이 어둡고 채도가 높았음 · _Retro 0이면 겹치기만
//  · UI 그림(모듈 그림 · 적 그림 · 초상화)에도 씀: _HasBack 0 · 알파 그대로 · 섞기 = 알파 (C#이 _SrcBlend/_DstBlend를 넣음)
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
                float3 c = G(m.rgb);
                if (_HasBack > 0.5)
                {
                    float3 b = G(tex2D(_BackTex, i.uv).rgb);
                    c = c * m.a + b * (1.0 - m.a);   // 예전 GUI.DrawTexture 알파 겹치기와 같게 (감마 공간)
                }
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
