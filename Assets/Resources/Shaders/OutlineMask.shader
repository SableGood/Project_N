// v027 선택 외곽선 1/2 (Project_D SelectionOutline을 URP로 옮김): 물체 모양을 스텐실에 표시 (색 안 씀, 깊이 무시)
//  가장자리(OutlineEdge)보다 먼저 그리도록 큐 Overlay+9. 같은 선택의 모든 조각이 먼저 표시되고 나서 테두리를 그려 안쪽에 선이 안 생김
Shader "ProjectN/OutlineMask"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay+9" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "MASK"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest Always ColorMask 0
            Stencil { Ref 173 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert (appdata v) { v2f o; o.pos = TransformObjectToHClip(v.vertex.xyz); return o; }
            half4 frag (v2f i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
