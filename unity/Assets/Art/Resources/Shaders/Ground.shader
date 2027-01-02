Shader "Sam11/Ground"
{
    Properties
    {
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Back

        HLSLINCLUDE
        #pragma target 4.5
        #include "Common.hlsl"
        #include "Passes.hlsl"
        // 정점 색: 길, 모래, 산, 숲. uv0: 성 안 흙이나 마른 땅, 눈(+)이나 우거진 숲(−)
        Texture2D<float4> _HexPaint;     // 칸마다 (표시 종류, 땅의 상태, 격자를 그릴지, 적 성의 화살이 닿는지)
        float4 _HexSize;                 // 한 변, 너비, 높이, 격자 세기
        // 나라마다 지배하는 땅: 색과 경계까지의 거리. 알파가 0이면 주인이 없다 (Realm.cs)
        TEXTURE2D(_Realm); SAMPLER(sampler_Realm);
        float4 _RealmRect;
        float4 _RealmFade;               // 짙기, 경계선의 너비(m)
        #define REALM_REACH 130

        void Place(Attributes v, uint id, inout Varyings o)
        {
            o.positionWS = TransformObjectToWorld(v.positionOS);
            o.normalWS = v.normalOS;
            o.a = v.color;
            o.b = float4(v.uv0, 0, 0);
        }

        // 헥스의 가운데에서 본 위치와 열·행
        float4 HexAt(float2 xz)
        {
            float2 p = float2(xz.x, -xz.y) / _HexSize.x;
            float r = p.y * 2 / 3, q = p.x * .57735027 - p.y / 3, s = -q - r;
            float3 k = round(float3(q, r, s)), d = abs(k - float3(q, r, s));
            if (d.x > d.y && d.x > d.z) k.x = -k.y - k.z; else if (d.y > d.z) k.y = -k.x - k.z;
            float2 c = float2(1.7320508 * (k.x + k.y * .5), 1.5 * k.y);
            return float4((p - c) * _HexSize.x, k.x + (k.y - fmod(abs(k.y), 2)) * .5, k.y);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            float3 p = i.positionWS;
            float away = distance(p, _WorldSpaceCameraPos);
            Spread flat = SpreadAt(p.xz, away), turned = SpreadAt(float2(p.x * .8 - p.z * .6, p.x * .6 + p.z * .8), away);
            float4 n1 = WideNoise(flat, p.xz, .0062, 0), n2 = WideNoise(flat, p.xz, .041, .37);
            float4 n3 = WideNoise(flat, p.xz, .083, 0) * .5 + WideNoise(turned, float2(p.x * .8 - p.z * .6, p.x * .6 + p.z * .8), .137, .21) * .5;
            n3 = saturate((n3 - .5) * 1.5 + .5);
            float road = i.a.x, sand = i.a.y, mountain = i.a.z, forest = i.a.w;
            float up = s.normal.y;

            float3 grass = lerp(float3(.044, .068, .018), float3(.108, .124, .034), smoothstep(.15, .75, n1.r));
            grass = lerp(grass, float3(.190, .162, .066), smoothstep(.55, 1, n1.g * .6 + n2.r * .5) * .75);
            grass = lerp(grass, float3(.062, .082, .022), smoothstep(.5, .9, n2.g) * .6);
            grass *= lerp(.62, 1.18, n3.g);
            grass = lerp(grass, float3(.060, .052, .022) * lerp(.6, 1.2, n3.g), saturate(forest * 1.1) * .75);

            float2 wall = abs(s.normal.x) > abs(s.normal.z) ? p.zy : p.xy;
            Spread side = SpreadAt(wall, away);
            float4 cliff = WideNoise(side, wall, float2(.035, .010), 0), crack = WideNoise(side, wall, float2(.085, .038), 0);
            float3 rock = lerp(float3(.050, .047, .042), float3(.300, .270, .220), saturate(cliff.r * .55 + crack.g * .5 - .05));
            rock = lerp(rock, float3(.125, .130, .070), smoothstep(.5, .95, n2.r) * .5);
            float steep = smoothstep(.82, .60, up + (n2.g - .5) * .22) * (1 - smoothstep(.15, .5, sand));
            float3 moss = lerp(float3(.040, .056, .018), float3(.095, .100, .035), n2.r) * lerp(.7, 1.1, n3.g);
            float3 c = lerp(lerp(grass, moss, saturate(mountain * 1.5)), rock, steep);

            float3 dirt = lerp(float3(.185, .125, .062), float3(.345, .255, .145), n2.g * .6 + n3.g * .45);
            float track = smoothstep(.12, .82, road + (n2.g - .5) * .30 + (n3.a - .5) * .28);
            c = lerp(c, dirt, track * .92);
            c = lerp(c, lerp(float3(.215, .165, .095), float3(.36, .295, .19), n3.g), smoothstep(.25, .8, i.b.x + (n2.g - .5) * .5) * .9);
            float leafy = smoothstep(.10, .60, -i.b.y + (n2.r - .5) * .6) * (1 - steep * .5);
            c = lerp(c, lerp(float3(.020, .040, .012), float3(.052, .078, .022), n3.r), leafy * .85);
            c = lerp(c, float3(.62, .66, .72), smoothstep(.15, .7, i.b.y + (n2.g - .5) * .3) * smoothstep(.45, .75, up));
            float beach = smoothstep(.30, .80, sand + (n2.g - .5) * .6);
            c = lerp(c, lerp(float3(.25, .195, .115), float3(.43, .36, .235), n3.g), beach * (1 - steep * .7));
            float wet = smoothstep(.55, -.35, p.y - _HexSize.w);
            c *= lerp(1, .42, wet);
            s.smoothness = .06 + wet * .5;
            if (_RealmFade.x > 0)
            {
                float4 realm = SAMPLE_TEXTURE2D(_Realm, sampler_Realm, (p.xz - _RealmRect.xy) * _RealmRect.zw);
                float inside = (realm.a - .1) / .9 * REALM_REACH, width = _RealmFade.y;
                float owned = smoothstep(.045, .09, realm.a) * _RealmFade.x;
                float rim = exp(-max(0, inside) / (width * 4.5));
                float light = dot(c, float3(.35, .50, .15));
                c = lerp(c, realm.rgb * (.20 + 3.6 * light), owned * lerp(.60, .94, rim));
                c = lerp(c, realm.rgb * .10, owned * (1 - smoothstep(width * .7, width * 1.3, inside)) * .9);
            }
            s.albedo = c;

            float near = saturate(1.6 - away / 160);
            float3 b = SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, p.xz * .17).xyz * 2 - 1;
            s.normal = normalize(s.normal + float3(b.x, 0, b.y) * (.30 + .25 * track) * near * (1 - steep));
            // 절벽의 요철은 무늬 그림에서 읽는다. 세로로 길게 늘여 물이 흘러 깎인 결을 낸다.
            float2 chip = SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, wall * float2(.060, .024)).xy * 2 - 1;
            chip += (SAMPLE_TEXTURE2D(_Bumps, sampler_Bumps, wall * float2(.190, .100) + .37).xy * 2 - 1) * .6;
            float3 across = abs(s.normal.x) > abs(s.normal.z) ? float3(0, 0, 1) : float3(1, 0, 0);
            s.normal = normalize(s.normal + (across * chip.x + float3(0, 1, 0) * chip.y * .7) * .85 * steep);
            s.occlusion = lerp(1, lerp(.55, 1, n3.r), .5) * lerp(1, .72, forest);

            // 헥스 선과 칸 표시
            float4 hex = HexAt(p.xz);
            float2 cell = hex.zw;
            if (all(cell > -.5) && cell.x < _HexSize.y - .5 && cell.y < _HexSize.z - .5)
            {
                float2 e = abs(hex.xy);
                float edge = _HexSize.x * .8660254 - max(e.x, e.x * .5 + e.y * .8660254), w = fwidth(edge);
                float4 paint = _HexPaint.Load(int3(round(cell), 0));
                float mark = round(paint.r * 255);
                float thin = smoothstep(.055 + w * 1.1, .02, edge);
                float drawn = saturate(1.6 - away / 620);    // 멀면 선이 번져 땅이 밝아지므로 지운다.
                s.glow += float3(.85, .78, .60) * thin * .16 * paint.b * drawn;
                if (paint.a > .5 && drawn > 0)
                {
                    // 화살이 닿는 칸은 붉은 빗금을 긋는다. 이동 표시와 겹쳐도 둘 다 보인다.
                    float stripe = frac((hex.x + hex.y) * .42), blur = fwidth((hex.x + hex.y) * .42);
                    float hatch = smoothstep(.20 + blur, .20 - blur, abs(stripe - .5) * 2) * step(.3, edge);
                    s.glow += float3(1.0, .16, .06) * hatch * .27 * drawn;
                }
                if (mark > .5 && drawn > 0)
                {
                    float3 tone = mark < 1.5 ? float3(.16, .50, 1.0) : mark < 2.5 ? float3(1.0, .68, .18) : mark < 3.5 ? float3(1.0, .17, .07) : mark < 4.5 ? float3(.9, .9, .85) : float3(.25, .95, .62);
                    float inner = edge - .22;
                    float band = smoothstep(.16 + w, .10, abs(inner - .10)) * step(0, inner);
                    float haze = exp(-max(0, inner) * 1.15) * step(0, inner);
                    s.glow += tone * (band * .85 + haze * .30 + .045 * step(0, inner)) * drawn;
                    s.albedo *= lerp(1, .72, step(0, inner) * drawn);
                }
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
