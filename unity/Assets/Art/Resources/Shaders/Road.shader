Shader "Sam11/Road"
{
    // 멀리서 보는 길과 뱃길 (Roads.cs). 법선 자리에는 길의 옆 방향이, uv에는 (좌우, 길을 따라간 길이, 뱃길이면 1)이 들어 있다.
    Properties
    {
        // 모든 길과 고른 길의 재질이 저마다 제 값을 쓴다. 여기에 적지 않으면 한 묶음으로 그려져 첫 재질의 값만 쓰인다.
        _Tint ("색", Color) = (1, 1, 1, 1)
        _Wide ("굵기", Float) = 1
        _Shown ("짙기", Float) = 1
        _Dash ("토막의 길이", Float) = 100
        _Flow ("빛이 길을 따라 흐르는 빠르기. 0이면 흐르지 않는다", Float) = 0
        _Own ("뱃길처럼 끊긴 선도 제 색으로 그릴지", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Common.hlsl"

            float4 _Tint;
            float _Wide, _Shown, _Dash, _Own, _Flow;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 along : TEXCOORD1; };

            Varyings Vertex(float3 p : POSITION, float3 side : NORMAL, float3 uv : TEXCOORD0)
            {
                Varyings o;
                float away = distance(p, _WorldSpaceCameraPos);
                // 땅을 거칠게 그리는 먼 곳에서 파묻히지 않게 조금 띄운다.
                p += side * max(3, away * .0013) * _Wide + float3(0, 1 + away * .005, 0);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.along = uv;
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                float side = abs(i.along.x), w = fwidth(i.along.x);
                float alpha = smoothstep(1, 1 - max(w, .25), side);
                float3 color = lerp(_Tint.rgb, float3(.16, .10, .05), smoothstep(.45, .75, side) * .8);
                float3 ship = lerp(float3(.80, .90, .95), float3(.10, .18, .26), smoothstep(.5, .8, side) * .7);
                float part = abs(frac(i.along.y / _Dash) - .5) * 2, pw = max(fwidth(i.along.y / _Dash) * 2, .02);
                color = lerp(color, lerp(lerp(ship, _Tint.rgb, _Wide > 1.5 ? .6 : 0), color, _Own), i.along.z);
                float run = frac(i.along.y / (_Dash * 2.5) - _Time.y * _Flow);
                color = lerp(color, float3(1, 1, .92), smoothstep(.45, 1, run) * (1 - smoothstep(.5, .8, side)) * .85 * step(.001, _Flow));
                alpha *= lerp(1, smoothstep(.62 + pw, .62 - pw, part), i.along.z);
                return float4(Haze(color, i.positionWS), alpha * _Tint.a * _Shown);
            }
            ENDHLSL
        }
    }
}
