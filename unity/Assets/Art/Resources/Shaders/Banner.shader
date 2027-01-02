Shader "Sam11/Banner"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #pragma target 4.5
        #include "Common.hlsl"
        #define BRUSH .7
        #include "Passes.hlsl"
        // 깃발 하나에 float4 두 개: (위치, 방향) (크기, 난수, 글자 번호, -)
        TEXTURE2D(_Glyph); SAMPLER(sampler_Glyph);
        float3 _Team;

        void Place(Attributes v, uint id, inout Varyings o)
        {
            uint k = (_First + id) * 2;
            float4 at = _Items[k], kind = _Items[k + 1];
            float3 p = v.positionOS, n = v.normalOS;
            if (v.uv1.x > .5 && v.uv1.x < 1.5)
            {
                float t = _Time.y * 4.2 + kind.y * 30, x = v.uv0.x;
                float w = x * 5.5 + v.uv0.y * 1.6 - t;
                float bend = .16 * x * sin(w) + .10 * x * sin(w * .43 + 1);
                float3 across = v.normalOS;
                p += across * bend;
                p.y -= .10 * x * x * (1 + .5 * sin(t * .3));
                float slope = .16 * x * 5.5 * cos(w);
                n = normalize(across - float3(across.z, 0, -across.x) * slope * .8);
            }
            o.positionWS = at.xyz + Turn(p, at.w) * kind.x;
            o.normalWS = Turn(n, at.w);
            o.a = float4(v.uv0, v.uv1.x, 1);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            uint part = (uint)(i.a.z + .5);
            if (!front) s.normal = -s.normal;
            if (part == 1)
            {
                float2 uv = i.a.xy, e = min(uv, 1 - uv) * float2(1.15, 1.9);
                // 어느 쪽에서 봐도 글자가 바로 읽히게 한다.
                float2 g = (float2(front ? 1 - uv.x : uv.x, uv.y) - .5) * float2(1.15, 1.9) / 1.0 + .5;
                float ink = all(abs(g - .5) < .5) ? SAMPLE_TEXTURE2D(_Glyph, sampler_Glyph, g).r : 0;
                float rim = smoothstep(.035, .045, min(e.x, e.y)) * smoothstep(.095, .085, min(e.x, e.y));
                float weave = Noise(uv * 2.1).a;
                s.albedo = _Team * lerp(.8, 1.1, weave);
                s.albedo = lerp(s.albedo, float3(.62, .43, .14), rim);
                s.albedo = lerp(s.albedo, float3(.80, .74, .60), ink);
                s.through = .7;
            }
            else if (part == 2) { s.albedo = float3(.6, .6, .58); s.metallic = .8; s.smoothness = .7; }
            else { s.albedo = float3(.075, .040, .020); s.smoothness = .3; }
        }

        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            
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
