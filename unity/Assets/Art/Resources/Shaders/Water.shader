Shader "Sam11/Water"
{
    Properties
    {
        // 전장의 물과 대륙의 물이 저마다 제 바닥의 높이를 읽는다.
        _Bed ("바닥의 높이", 2D) = "black" {}
        _BedRect ("왼쪽 아래 x·z, 1/너비, 1/깊이", Vector) = (0, 0, 1, 1)
        // 배로 다니는 전장의 물에만 칸을 그린다. 대륙의 물은 너비가 0이라 그리지 않는다.
        _HexPaint ("칸 표시", 2D) = "black" {}
        _HexSize ("칸의 크기", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Common.hlsl"
            #include "Hexes.hlsl"

            TEXTURE2D(_Bed); SAMPLER(sampler_Bed);
            float4 _BedRect;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vertex(float3 p : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                float3 p = i.positionWS;
                float depth = p.y - SAMPLE_TEXTURE2D_LOD(_Bed, sampler_Bed, (p.xz - _BedRect.xy) * _BedRect.zw, 0).r;
                float2 flow = float2(.012, -.05) * _Time.y;
                float2 a = SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, p.xz * .050 + flow * .5).xy * 2 - 1;
                float2 b = SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, p.xz * .13 + flow.yx * .35 + flow).xy * 2 - 1;
                float2 w = SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, p.xz * float2(.011, .019) + flow * .2).xy * 2 - 1;
                // 멀리서는 잔물결 무늬가 바둑판처럼 되풀이되어 보이므로 지운다.
                float calm = saturate((distance(p, _WorldSpaceCameraPos) - 500) / 2200);
                float3 n = normalize(float3(a.x + b.x * .8 + w.x * 1.6, 7.5 + calm * 90, a.y + b.y * .8 + w.y * 1.6));
                float3 v = normalize(_WorldSpaceCameraPos - p);
                Light sun = GetMainLight(TransformWorldToShadowCoord(p));
                float shadow = Shadow(sun, p);
                float fresnel = .05 + .95 * pow(1 - saturate(dot(n, v)), 4);
                float murk = lerp(Noise(p.xz * .013 + flow * .1).r, Noise(p.xz * .00041).r, calm);
                float3 body = lerp(float3(.120, .135, .075), lerp(float3(.016, .060, .052), float3(.040, .085, .060), murk), saturate(depth * .55));
                body *= _AmbientUp * 1.3 + sun.color * shadow * .32;
                float3 c = lerp(body, SkyColor(reflect(-v, n)), fresnel * .9);
                float glint = pow(saturate(dot(n, normalize(sun.direction + v))), 260);
                c += sun.color * glint * shadow * 2.2;
                float ripple = lerp(Noise(p.xz * .075 + flow * 1.3).g, .5, calm);
                float foam = smoothstep(.26, .02, depth + (ripple - .5) * .4) + smoothstep(.70, .95, ripple) * smoothstep(.9, .3, depth) * .7;
                c = lerp(c, _AmbientUp * .55 + sun.color * shadow * .30, saturate(foam) * .42);
                float alpha = saturate(depth * .85 + .22 + foam * .3) * saturate(depth * 7);
                float3 marks = _HexSize.y > 0 ? HexLight(p, distance(p, _WorldSpaceCameraPos), c) : 0;
                c += marks;
                return float4(Haze(c, p), alpha);
            }
            ENDHLSL
        }
    }
}
