// v027 선택 외곽선 2/2 (Project_D SelectionOutline을 URP로 옮김): 물체를 화면에서 바깥쪽으로 몇 픽셀 부풀려 그리되,
//  스텐실(OutlineMask) 자리(물체 안쪽)는 빼고 테두리만. 가려져도 맨 위에 보임 (ZTest Always)
//  * 부풀리는 방향 = 묶음 중심(_Center, 월드) → 꼭짓점 (각진 상자 모델도 모서리가 끊기지 않음)
//  * _Width = 화면(도트 렌더 텍스처) 픽셀
Shader "ProjectN/OutlineEdge"
{
    Properties
    {
        _Color ("Color", Color) = (0.62, 1, 0.38, 1)
        _Width ("Width (px)", Float) = 1.5
        _Center ("Center (world)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 173 Comp NotEqual }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Width;
            float4 _Center;
            CBUFFER_END
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata v)
            {
                v2f o;
                float4 p = TransformObjectToHClip(v.vertex.xyz);
                float4 c = TransformWorldToHClip(_Center.xyz);
                float2 d = p.xy / p.w - c.xy / max(c.w, 1e-4);
                d.x *= _ScreenParams.x / _ScreenParams.y;          // 화면 비율 보정 (원형으로 부풀림)
                float len = length(d);
                d = len > 1e-5 ? d / len : float2(0, 1);
                d.x *= _ScreenParams.y / _ScreenParams.x;
                p.xy += d * (_Width * 2.0 / _ScreenParams.y) * p.w;
                o.pos = p;
                return o;
            }
            half4 frag (v2f i) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
