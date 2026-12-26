// v207 동료 테두리 (MateOutline.cs): 메시에 꼭짓점 사본 아홉 벌(제자리 + 여덟 방향)을 넣어 두고 uv0 = 방향 × _Width(화면 점)만큼 민다
//  → 팔·다리 사이까지 굵기가 고른 선. 안쪽은 스텐실(사람마다 다른 번호)로 비움
//  * 표시(제자리) = 색 안 씀 · 깊이 무시 / 선 = 앞에 있는 것에 가려짐 (ZTest LEqual)
//  * 투명 순서 앞쪽(2900대)에서 그림: 유리·이펙트는 선 위에 덮임
Shader "ProjectN/MateOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Width ("Width (px)", Float) = 0
        _Ref ("Stencil ref", Float) = 181
        _Comp ("Stencil comp", Float) = 8
        _Op ("Stencil pass", Float) = 2
        _ZT ("ZTest", Float) = 8
        _Mask ("Color mask", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "MATE"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest [_ZT] ColorMask [_Mask]
            Stencil { Ref [_Ref] Comp [_Comp] Pass [_Op] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Width;
            CBUFFER_END
            struct appdata { float4 vertex : POSITION; float2 dir : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.pos.xy += v.dir * (_Width * 2.0) / _ScreenParams.xy * o.pos.w;
                return o;
            }
            half4 frag (v2f i) : SV_Target { return half4(_Color.rgb, 1); }
            ENDHLSL
        }
    }
}
