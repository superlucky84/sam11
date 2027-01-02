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
        #define BRUSH .85
        #include "Passes.hlsl"
        void Place(Attributes v, uint id, inout Varyings o)
        {
            o.positionWS = TransformObjectToWorld(v.positionOS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.a = float4(v.uv0, v.uv1.x, v.uv3.x);
            o.b = float4(v.positionOS, v.uv1.y);
        }

        // 벽돌 쌓기. 돌려주는 값은 (줄눈이면 0, 벽돌마다 다른 밝기)
        float2 Brick(float2 p, float2 size)
        {
            float2 q = p / size;
            q.x += .5 * fmod(floor(q.y) + 1000, 2);
            float2 f = frac(q), id = floor(q), e = min(f, 1 - f) * size;
            float w = max(fwidth(p.x), fwidth(p.y));
            float fade = saturate(.055 / max(w, 1e-4) - .35);
            return float2(lerp(1, smoothstep(.004, .022 + w * .6, min(e.x, e.y)), fade), lerp(.5, frac(sin(dot(id, float2(12.99, 78.23))) * 43758.5), fade));
        }

        float4 _Team;       // 배에 탄 세력의 색 (Troops.cs)

        float Lot(float id) { return frac(sin(id * 12.9898 + 4.1) * 43758.5); }

        // 기와지붕. 골과 줄은 멀어지면 고른 색으로 흐려진다.
        void Tiles(Varyings i, float3 n, float small, float big, float3 dark, float3 light, float smoothness, inout Look s)
        {
            float q = i.a.x / .34, row = i.a.y / .42;
            float fade = saturate(1.25 - fwidth(q) * 1.8), rib = pow(abs(sin(q * 3.14159)), .7), lip = frac(row);
            float3 c = lerp(dark, light, small) * lerp(.75, 1.1, big);
            s.albedo = c * lerp(.72, lerp(.35, 1.1, rib) * lerp(.7, 1, smoothstep(0, .14, lip)), fade);
            s.normal = Bump(n, i.positionWS, (rib + lip * .3) * fade, .075);
            s.smoothness = smoothness;
        }

        // 땅에 가까운 벽은 흙이 튀고 이끼가 낀다.
        float3 Foot(float3 c, float height, float big) { return lerp(c, float3(.125, .105, .060), smoothstep(1.5, .1, height + big * .9) * .5); }

        void Paint(Varyings i, bool front, inout Look s)
        {
            uint part = (uint)(i.a.z + .5);
            float3 p = i.b.xyz, n = s.normal;
            float2 side = abs(n.x) > abs(n.z) ? p.zy : p.xy;
            if (abs(n.y) > .7) side = p.xz;
            float4 big = Noise(side * .045), small = Noise(side * .31);
            float lot = Lot(round(i.b.w));       // 집마다, 밭마다 다른 값
            s.occlusion = part == 16 || part == 22 ? 1 : i.a.w * .64 + .36;
            // 잎, 돛, 깃발은 얇아서 양쪽에서 빛을 받는다.
            if ((part == 8 || part == 17 || part == 23) && dot(n, _WorldSpaceCameraPos - i.positionWS) < 0) s.normal = n = -n;
            if (part == 0)          // 성벽
            {
                float2 b = Brick(side, float2(1.02, .52));
                float3 c = lerp(float3(.205, .184, .150), float3(.360, .328, .272), b.y * .55 + small.g * .45);
                c *= lerp(.52, 1.08, big.r);
                float streak = Noise(float2(side.x * .11, side.y * .012)).r;     // 빗물 자국
                c *= lerp(1, .62, smoothstep(.55, .95, streak) * (1 - abs(n.y)));
                c = lerp(c, float3(.085, .090, .040), smoothstep(2.2, .2, p.y + big.g * 1.4) * .55);
                s.albedo = c * lerp(.66, 1, b.x);
                s.normal = Bump(n, i.positionWS, b.x * .45 + small.g * .6, .035);
            }
            else if (part == 1) Tiles(i, n, small.g, big.r, lerp(float3(.058, .066, .068), float3(.088, .084, .074), lot), lerp(float3(.150, .162, .160), float3(.215, .205, .182), lot), .34, s);
            else if (part == 6) Tiles(i, n, small.g, big.r, float3(.23, .125, .028), float3(.47, .285, .070), .55, s);
            else if (part == 20) Tiles(i, n, small.g, big.r, float3(.150, .036, .018), float3(.300, .085, .042), .36, s);
            else if (part == 2) { s.albedo = float3(.040, .044, .043) * lerp(.8, 1.4, small.g); s.smoothness = .35; }
            else if (part == 3) { s.albedo = float3(.205, .030, .016) * lerp(.65, 1.1, small.g); s.smoothness = .32; }
            else if (part == 4) { s.albedo = Foot(lerp(float3(.50, .41, .28), float3(.56, .50, .38), lot) * lerp(.72, 1.05, big.g), p.y, small.r); }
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
            else if (part == 8) { s.albedo = float3(.50, .43, .30) * lerp(.72, 1.05, big.g) * lerp(.9, 1, small.g); s.through = .25; }
            else if (part == 9 || part == 10)       // 켜켜이 다진 흙벽
            {
                float layer = p.y / .36 + big.g * .8, seam = abs(frac(layer) - .5) * 2;
                float fade = saturate(1.3 - fwidth(layer) * 2.2) * saturate(1.4 - abs(n.y) * 1.6);
                float3 c = part == 9 ? lerp(float3(.330, .225, .105), float3(.520, .385, .205), small.g * .55 + Lot(floor(layer)) * .45)
                                     : lerp(float3(.205, .072, .034), float3(.370, .150, .075), small.g * .55 + Lot(floor(layer)) * .45);
                float gully = Noise(float2(side.x * .16, side.y * .018)).g;      // 빗물이 판 골
                c *= lerp(.72, 1.06, big.r) * lerp(1, .70, smoothstep(.58, .90, gully) * (1 - abs(n.y)));
                s.albedo = lerp(c, c * lerp(.62, 1, smoothstep(.0, .22, 1 - seam)), fade);
                s.normal = Bump(n, i.positionWS, small.g * .7 + gully * .5 - seam * fade * .25, .045);
            }
            else if (part == 11)        // 막돌
            {
                float2 warp = side + (Noise(side * .17).rg - .5) * 1.1, b = Brick(warp, float2(1.05, .52));
                float3 c = lerp(float3(.185, .172, .150), float3(.375, .350, .305), b.y * .7 + small.g * .4) * lerp(.72, 1.08, big.r);
                c = lerp(c, float3(.085, .100, .040), smoothstep(.60, .88, big.b) * .45);
                s.albedo = c * lerp(.50, 1, b.x);
                s.normal = Bump(n, i.positionWS, b.x * .7 + small.g * .6, .060);
            }
            else if (part == 12)        // 흰 회벽
            {
                float streak = Noise(float2(side.x * .15, side.y * .016)).r;
                float3 c = lerp(float3(.545, .520, .460), float3(.700, .680, .625), small.g) * lerp(.84, 1.03, big.r);
                c *= lerp(1, .68, smoothstep(.56, .92, streak) * (1 - abs(n.y)));
                s.albedo = Foot(c, p.y, big.g);
            }
            else if (part == 13)        // 초가
            {
                float straw = Noise(float2(side.x * 1.3 + side.y * .12, side.y * .10)).g;
                s.albedo = lerp(float3(.215, .150, .062), float3(.430, .325, .145), straw * .75 + small.g * .25) * lerp(.78, 1.12, lot);
                s.normal = Bump(n, i.positionWS, straw, .05);
                s.through = .1;
            }
            else if (part == 14) { s.albedo = Foot(lerp(float3(.345, .245, .130), float3(.470, .350, .200), small.g * .6 + lot * .4) * lerp(.80, 1.05, big.r), p.y, small.r); s.normal = Bump(n, i.positionWS, small.g, .03); }
            else if (part == 15 || part == 21)      // 길과 마당
            {
                float3 c = part == 15 ? lerp(float3(.265, .205, .125), float3(.370, .295, .190), small.g) : lerp(float3(.175, .132, .075), float3(.270, .210, .125), small.g);
                s.albedo = c * lerp(.80, 1.08, big.g);
                s.normal = Bump(n, i.positionWS, small.g, .03);
            }
            else if (part == 16 || part == 22)      // 물길, 해자, 논
            {
                float2 flow = i.positionWS.xz * .09;
                float wave = Noise(flow + _Time.y * .012).g + Noise(flow * 1.9 - _Time.y * .017).b;
                s.albedo = float3(.028, .066, .066);
                s.normal = normalize(n + float3(wave - 1, 0, Noise(flow + 7).g - .5) * .05);
                s.smoothness = .90;
                if (part == 22)
                {
                    float row = i.a.x / .42, fade = saturate(1.4 - fwidth(row) * 1.6);
                    float green = lerp(.55, smoothstep(.30, .75, abs(sin(row * 3.14159)) * .7 + small.g * .5), fade) * lerp(.35, 1.05, lot);
                    s.albedo = lerp(s.albedo, lerp(float3(.070, .125, .026), float3(.135, .185, .045), small.g), saturate(green));
                    s.smoothness = lerp(.85, .15, saturate(green));
                }
            }
            else if (part == 17 || part == 24)      // 잎과 풀
            {
                float4 leaf = Noise(p.xz * .55 + p.y * .37);
                float3 c = lerp(float3(.030, .056, .013), float3(.098, .130, .030), leaf.g * .8 + big.r * .3);
                s.albedo = lerp(c, c * float3(1.7, 1.15, .7), lot * lot * .8);
                s.normal = Bump(n, i.positionWS, leaf.g + leaf.b * .5, .14);
                s.through = .35;
            }
            else if (part == 18)        // 밭. 뙈기마다 익은 밀, 푸른 싹, 갈아 놓은 흙이 섞인다.
            {
                float row = i.a.y / .46 + small.b * .30, fade = saturate(1.4 - fwidth(row) * 1.6), ridge = abs(sin(row * 3.14159));
                float3 soil = lerp(float3(.140, .092, .046), float3(.205, .142, .078), small.g);
                float3 crop = lot < .42 ? lerp(float3(.215, .158, .050), float3(.345, .262, .092), small.g * .6 + big.r * .4) : lerp(float3(.085, .118, .026), float3(.165, .190, .050), small.g);
                float grown = lot > .84 ? .12 : lerp(.84, lerp(.62, 1, smoothstep(.10, .75, ridge)), fade) * lerp(.82, 1, small.r);
                s.albedo = lerp(soil, crop, grown) * lerp(.82, 1.08, big.g);
                s.normal = Bump(n, i.positionWS, ridge * fade * .6 + small.g * .8, .05);
                s.through = .1;
            }
            else if (part == 19)        // 바위
            {
                float3 c = lerp(float3(.150, .138, .118), float3(.320, .300, .262), small.g * .6 + big.r * .5);
                c *= lerp(.80, 1.05, Noise(float2(side.x * .06, side.y * .34)).g);
                s.albedo = lerp(c, float3(.100, .118, .040), smoothstep(.45, .85, n.y + (small.r - .5) * .8) * .6);
                s.normal = Bump(n, i.positionWS, small.g + big.b, .10);
            }
            else if (part == 25)        // 배와 병기의 널빤지. 물(높이 -1)에 닿는 곳은 젖어 어둡다.
            {
                float dry = smoothstep(-1.1, -.45, i.positionWS.y);
                float row = i.a.y / .30, plank = floor(row), fade = saturate(1.3 - fwidth(row) * 2);
                float grain = Noise(float2(i.a.x * .09, i.a.y * 1.1)).g, tone = lerp(.5, Lot(plank + 3), fade);
                float3 c = lerp(float3(.120, .072, .036), float3(.270, .180, .100), grain * .6 + tone * .4) * lerp(.8, 1.08, big.r);
                float gap = lerp(1, smoothstep(.0, .16, min(frac(row), 1 - frac(row))), fade);
                c *= lerp(.45, 1, gap) * lerp(.45, 1, dry);
                s.albedo = c;
                s.normal = Bump(n, i.positionWS, gap * .6 + grain * .3, .03);
                s.smoothness = lerp(.55, .12, dry);
            }
            else if (part == 26)        // 세력의 색을 칠한 방패
            {
                float band = smoothstep(.06, .03, abs(frac(p.y * 1.1 + .1) - .5) - .36);
                s.albedo = lerp(_Team.rgb, _Team.rgb * .35, band * .7) * lerp(.7, 1.1, small.g);
                s.smoothness = .3;
            }
            else if (part == 27)        // 병기에 씌운 생가죽. 조각마다 빛깔이 다르고 기운 자국이 있다.
            {
                float2 warp = i.a.xy + (Noise(i.a.xy * .16).rg - .5) * .9, size = float2(1.25, .95);
                float2 b = Brick(warp, size);
                float patch = frac(b.y * 7.3), fur = Noise(float2(i.a.x * .5, i.a.y * .13)).g;
                float3 c = patch < .34 ? float3(.250, .128, .052) : patch < .67 ? float3(.360, .215, .100) : float3(.160, .088, .044);
                c = lerp(c, float3(.400, .320, .225), smoothstep(.62, .80, Noise(i.a.xy * .21 + 3).b) * .6) * lerp(.72, 1.12, fur);
                s.albedo = c * lerp(.42, 1, b.x) * lerp(.86, 1.05, big.r);
                s.normal = Bump(n, i.positionWS, b.x * .6 + fur * .5, .05);
                s.smoothness = .22;
            }
            else            // 저자의 천막과 깃발
            {
                float3 c = lot < .3 ? float3(.330, .050, .028) : lot < .55 ? float3(.400, .255, .070) : lot < .78 ? float3(.060, .120, .185) : float3(.470, .420, .330);
                s.albedo = c * lerp(.75, 1.08, small.g);
                s.through = .35;
            }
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
