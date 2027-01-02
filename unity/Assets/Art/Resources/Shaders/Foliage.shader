Shader "Sam11/Foliage"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Common.hlsl"
        #define CUTOUT
        #define BRUSH .5
        #include "Passes.hlsl"
        // 나무 하나에 float4 두 개: (위치, 방향) (크기, 난수, 기울기 x, 기울기 z)
        TEXTURE2D(_Leaves); SAMPLER(sampler_Leaves);
        float3 _LeafA, _LeafB, _LeafC;
        float _LeafSide, _Sway;

        void Place(Attributes v, uint id, inout Varyings o)
        {
            uint k = (_First + id) * 2;
            float4 at = _Items[k], kind = _Items[k + 1];
            float3 p = Turn(v.positionOS, at.w) * kind.x;
            p.xz += kind.zw * p.y;
            float phase = _Time.y * 1.1 + dot(at.xz, float2(.07, .05));
            float gust = .6 + .4 * sin(_Time.y * .35 + at.x * .02);
            p.xz += float2(.9, .45) * (sin(phase) * .010 + .006) * gust * p.y * _Sway;
            if (v.uv1.x > .5 && v.uv1.x < 1.5) p += sin(_Time.y * 3.1 + v.uv2.x * 40 + at.x) * .022 * gust * _Sway;
            o.positionWS = at.xyz + p;
            o.normalWS = Turn(v.normalOS, at.w);
            o.a = float4(v.uv0, v.uv1.x, v.uv3.x);
            o.b = float4(kind.y, v.uv2.x, v.positionOS.y, 0);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            uint part = (uint)(i.a.z + .5);
            if (part == 1)
            {
                float2 uv = float2((i.a.x + _LeafSide) * .5, i.a.y);
                float4 t = SAMPLE_TEXTURE2D(_Leaves, sampler_Leaves, uv);
                float lod = _Leaves.CalculateLevelOfDetail(sampler_Leaves, uv);
                // 카메라를 가리는 나무는 비쳐 보이게 한다.
                float clear = smoothstep(7, 17, distance(i.positionWS, _WorldSpaceCameraPos));
                float weave = frac(52.98 * frac(dot(floor(i.positionCS.xy), float2(.0671, .00584))));
                s.alpha = saturate(t.a * (1 + max(0, lod) * .55)) * step(weave, clear + .001);
                float3 c = lerp(_LeafA, _LeafB, saturate(i.b.y * .8 + Noise(i.positionWS.xz * .03).r * .5 - .1));
                c = lerp(c, _LeafC, smoothstep(.45, 1, i.b.x) * .75);
                s.albedo = c * (.35 + .85 * t.r);
                s.through = .55; s.smoothness = .22;
                s.occlusion = lerp(.45, 1, saturate(s.normal.y * .6 + .45));
            }
            else if (part == 2)
            {
                float4 n = Noise(i.positionWS.xz * .31 + i.positionWS.y * .23);
                s.albedo = lerp(float3(.115, .105, .090), float3(.30, .275, .235), n.g) * lerp(.8, 1.15, i.b.x);
                s.albedo = lerp(s.albedo, float3(.10, .115, .045), smoothstep(.55, .9, s.normal.y) * n.r * .7);
                s.normal = Bump(s.normal, i.positionWS, n.g, .12);
                s.occlusion = i.a.w;
            }
            else
            {
                float n = Noise(float2(i.positionWS.x + i.positionWS.z, i.positionWS.y * .25) * .9).g;
                s.albedo = lerp(float3(.035, .026, .019), float3(.14, .10, .072), n);
                s.normal = Bump(s.normal, i.positionWS, n, .05);
            }
        }

        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex LitVertex
            #pragma fragment LitFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment DepthFragment
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex LitVertex
            #pragma fragment DepthFragment
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex LitVertex
            #pragma fragment DepthNormalsFragment
            ENDHLSL
        }
    }
}
