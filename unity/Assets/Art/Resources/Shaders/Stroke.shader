Shader "Sam11/Stroke"
{
    // 전법의 궤적을 그리는 붓자국 (Strokes.cs). 늘 눈을 마주 보는 띠이고, 붓이 지나간 뒤 마르면서 갈라져 사라진다.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" }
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

            // 획 하나에 float4 세 개: (시작, 긋기 시작한 때) (끝, 걸리는 시간) (너비, 옆으로 휨, 위로 휨, 색의 번호 + 씨앗)
            StructuredBuffer<float4> _Items;
            float _Guide;       // 1이면 사라지지 않고 머무는 화살표

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 at : TEXCOORD1;
                nointerpolation float4 kind : TEXCOORD2;     // 지난 시간의 비율, 길이, 색의 번호, 씨앗
            };

            // 붓끝이 지나간 자리
            float Head(float age) { return 1 - pow(1 - saturate(age / .38), 2); }

            Varyings Vertex(float3 v : POSITION, uint id : SV_InstanceID)
            {
                float4 from = _Items[id * 3], to = _Items[id * 3 + 1], look = _Items[id * 3 + 2];
                float age = _Guide > 0 ? .5 : (_Time.y - from.w) / to.w, t = v.z;
                float3 path = to.xyz - from.xyz;
                float3 side = normalize(cross(float3(0, 1, 0), path + float3(0, 0, .0001)));
                float3 arc = side * look.y + float3(0, look.z, 0);
                float3 p = from.xyz + path * t + arc * 4 * t * (1 - t);
                float3 ahead = normalize(path + arc * 4 * (1 - 2 * t) + float3(0, .0001, 0));
                float3 across = normalize(cross(ahead, _WorldSpaceCameraPos - p));
                // 붓을 대는 곳은 빨리 굵어지고, 떼는 곳은 길게 빠진다.
                float width = look.x * smoothstep(0, .2, t) * (1 - .88 * t * t * t) * sqrt(saturate((Head(age) + .02 - t) / .3));
                if (_Guide > 0) width = look.x * (t < .72 ? .34 : 1.25 * (1 - t) / .28);
                bool shown = age > 0 && age < 1;
                Varyings o;
                o.positionWS = p + across * v.x * width;
                o.positionCS = shown ? TransformWorldToHClip(o.positionWS) : float4(2, 2, 2, 1);
                // 병사들에게 묻히지 않게 깊이만 눈 쪽으로 당긴다. 산이나 성 뒤로는 그대로 가려진다.
                float4 nearer = TransformWorldToHClip(o.positionWS + normalize(_WorldSpaceCameraPos - o.positionWS) * 7);
                if (shown) o.positionCS.z = nearer.z / nearer.w * o.positionCS.w;
                o.at = float2(v.x, t);
                o.kind = float4(age, length(path), floor(look.w), frac(look.w));
                return o;
            }

            static const float3 Colors[6] = { float3(.035, .03, .03), float3(.97, .95, .90), float3(1, .72, .22), float3(.72, .07, .04), float3(.66, .56, .40), float3(.10, .32, .78) };

            float4 Fragment(Varyings i) : SV_Target
            {
                float age = i.kind.x, t = i.at.y, seed = i.kind.w;
                float ink = smoothstep(Head(age) + .02, Head(age) - .06, t);
                // 붓털의 결. 획을 따라 길게 늘인다.
                float hair = Noise(float2(i.at.x * .42 + seed * 7.1, t * i.kind.y * .005 + seed * 3.3)).r;
                float patch = Noise(float2(i.at.x * .05 + seed * 2.7, t * i.kind.y * .03 + seed)).g;
                float body = 1 - abs(i.at.x);
                // 화살표는 마르지 않고, 가는 쪽으로 밝은 마디가 흐른다.
                if (_Guide > 0)
                {
                    float3 tint = Colors[(int)i.kind.z] * (.9 + .9 * smoothstep(.75, 1, frac(t * 2 - _Time.y * .9)));
                    return float4(tint, .82 * smoothstep(0, .25, body) * smoothstep(0, .12, t));
                }
                float dry = t * .30 + smoothstep(.34, 1, age + (1 - t) * .22) * 1.25;
                float alpha = ink * smoothstep(dry, dry + .2, hair * .85 + patch * .25 + body * .30);
                // 먼지는 결 없이 뿌옇게 일었다가 흩어진다.
                if (i.kind.z == 4) alpha = .34 * ink * (1 - age) * smoothstep(0, .9, body) * smoothstep(.25, .75, patch + body * .25);
                float3 color = Colors[(int)i.kind.z] * lerp(.82, 1.12, hair);
                return float4(Haze(color, i.positionWS), alpha * .9);
            }
            ENDHLSL
        }
    }
}
