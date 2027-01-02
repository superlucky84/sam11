Shader "Sam11/Plot"
{
    // 시설을 짓는 육각 땅의 테두리와 바탕 (DC-44). uv.x는 가장자리에서 안쪽으로 들어온 길이(m)다.
    Properties
    {
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Common.hlsl"

            float4 _Tint;
            float _Fill;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float edge : TEXCOORD1; };

            Varyings Vertex(float3 p : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.edge = uv.x;
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                float w = max(fwidth(i.edge), .25);
                float line_ = smoothstep(.3 - w, .3 + w, i.edge) * (1 - smoothstep(1.5, 1.5 + w, i.edge));
                float glow = _Fill * (.35 + .65 * exp(-i.edge * .22));
                return float4(Haze(_Tint.rgb, i.positionWS), saturate(max(line_, glow)) * _Tint.a);
            }
            ENDHLSL
        }
    }
}
