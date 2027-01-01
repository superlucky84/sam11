Shader "Sam11/Building"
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
        #include "Passes.hlsl"
        void Place(Attributes v, uint id, inout Varyings o)
        {
            o.positionWS = TransformObjectToWorld(v.positionOS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.a = float4(v.uv0, v.uv1.x, v.uv3.x);
            o.b.xyz = v.positionOS;
        }

        // 벽돌 쌓기. 돌려주는 값은 (줄눈이면 0, 벽돌마다 다른 밝기)
        float2 Brick(float2 p, float2 size)
        {
            float2 q = p / size;
            q.x += .5 * fmod(floor(q.y) + 1000, 2);
            float2 f = frac(q), id = floor(q), e = min(f, 1 - f) * size;
            float w = max(fwidth(p.x), fwidth(p.y));
            float fade = saturate(.055 / max(w, 1e-4) - .35);
            return float2(lerp(1, smoothstep(.004, .022 + w, min(e.x, e.y)), fade), lerp(.5, frac(sin(dot(id, float2(12.99, 78.23))) * 43758.5), fade));
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            uint part = (uint)(i.a.z + .5);
            float3 p = i.b.xyz, n = s.normal;
            float2 side = abs(n.x) > abs(n.z) ? p.zy : p.xy;
            if (abs(n.y) > .7) side = p.xz;
            float4 big = Noise(side * .045), small = Noise(side * .31);
            s.occlusion = i.a.w;
            if (part == 0)          // 성벽
            {
                float2 b = Brick(side, float2(.86, .30));
                float3 c = lerp(float3(.215, .187, .145), float3(.355, .315, .250), b.y * .6 + small.g * .5);
                c *= lerp(.52, 1.08, big.r);
                float streak = Noise(float2(side.x * .11, side.y * .012)).r;     // 빗물 자국
                c *= lerp(1, .62, smoothstep(.55, .95, streak) * (1 - abs(n.y)));
                c = lerp(c, float3(.085, .090, .040), smoothstep(2.2, .2, p.y + big.g * 1.4) * .55);
                s.albedo = c * lerp(.66, 1, b.x);
                s.normal = Bump(n, i.positionWS, b.x * .45 + small.g * .6, .035);
            }
            else if (part == 1 || part == 6)        // 기와
            {
                float q = i.a.x / .34, row = i.a.y / .42;
                float fade = saturate(1.25 - fwidth(q) * 1.8), rib = pow(abs(sin(q * 3.14159)), .7), lip = frac(row);
                float3 c = part == 1 ? lerp(float3(.040, .050, .054), float3(.120, .132, .132), small.g) : lerp(float3(.23, .125, .028), float3(.47, .285, .070), small.g);
                c *= lerp(.75, 1.1, big.r);
                c = lerp(c, float3(.085, .095, .055), smoothstep(.62, .92, big.g) * .5);
                s.albedo = c * lerp(.72, lerp(.35, 1.1, rib) * lerp(.7, 1, smoothstep(0, .14, lip)), fade);
                s.normal = Bump(n, i.positionWS, (rib + lip * .3) * fade, .075);
                s.smoothness = part == 1 ? .38 : .55;
            }
            else if (part == 2) { s.albedo = float3(.040, .044, .043) * lerp(.8, 1.4, small.g); s.smoothness = .35; }
            else if (part == 3) { s.albedo = float3(.205, .030, .016) * lerp(.65, 1.1, small.g); s.smoothness = .32; }
            else if (part == 4) { s.albedo = float3(.52, .44, .31) * lerp(.7, 1.05, big.g); }
            else if (part == 5)
            {
                float lattice = step(.16, frac(side.x / .28)) * step(.16, frac(side.y / .28));
                s.albedo = float3(.052, .027, .015) * lerp(1.9, .75, lattice * saturate(1.4 - fwidth(side.x) * 9)); s.smoothness = .28;
            }
            else if (part == 7)
            {
                float2 b = Brick(side, float2(1.3, .62));
                s.albedo = lerp(float3(.27, .245, .20), float3(.42, .385, .32), small.g) * lerp(.55, 1, b.x) * lerp(.8, 1.05, big.r);
            }
            else { s.albedo = float3(.50, .43, .30) * lerp(.72, 1.05, big.g) * lerp(.9, 1, small.g); s.through = .25; }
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
