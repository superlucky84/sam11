// 다 그린 화면 위에 붓과 먹으로 덧그린다 (DC-49). 깊이와 면 방향의 그림에서 윤곽을 찾는다.
Shader "Sam11/Ink"
{
    Properties
    {
        _Chroma ("색을 남기는 정도", Float) = .6
        _Wash ("먹의 농담", Float) = 1
        _Stroke ("붓선의 짙기", Float) = 1
        _Wide ("전국 지도를 보는 정도", Float) = 0
        _Reach ("보고 있는 거리(m)", Float) = 120
        _Tone ("가장 어두운 농담, 이보다 밝으면 종이의 빛깔, 중간 밝기의 굽음(작을수록 밝다)", Vector) = (.09, .64, .76, 0)
        _Mist ("먼 곳이 종이로 사라지는 정도", Float) = .78
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        HLSLINCLUDE
            #pragma target 4.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            TEXTURE2D(_Noise);
            float _Chroma, _Wash, _Stroke, _Wide, _Reach, _Mist;
            float3 _Tone;
            #define WATER -1.0

            // 큰 얼룩, 잔 얼룩, 능선, 알갱이
            float4 Grain(float2 p) { return SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, p, 0); }

            // 높이만 필요할 때
            float HeightAt(float2 uv, float raw)
            {
                float4 clip = ComputeClipSpacePosition(uv, raw);
                return dot(UNITY_MATRIX_I_VP[1], clip) / dot(UNITY_MATRIX_I_VP[3], clip);
            }

            float3 WorldAt(float2 uv, float raw) { return ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP); }

            // 땅에 붙은 무늬. 멀어질수록 두 배씩 늘려, 화면에서는 늘 비슷한 굵기로 보인다.
            float4 Stuck(float3 world, float metre, float size)
            {
                float2 p = world.xz + world.y * float2(.61, .79);
                float level = log2(max(metre, 1e-4)), whole = floor(level);
                float scale = exp2(-whole) / size;
                return lerp(Grain(p * scale), Grain(p * scale * .5), smoothstep(.25, .75, level - whole));
            }

            // 네 쪽의 작은 네모 가운데 가장 고른 쪽의 색을 쓴다. 잔무늬가 붓 자국처럼 뭉친다.
            float3 Dab(float2 uv, float2 texel, float angle)
            {
                float2 way;
                sincos(angle, way.y, way.x);
                min16float3 mean[4], square[4];
                [unroll] for (int k = 0; k < 4; k++) mean[k] = square[k] = 0;
                [unroll] for (int y = -2; y <= 2; y++)
                [unroll] for (int x = -2; x <= 2; x++)
                {
                    min16float3 c = sqrt(max(0, SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv + float2(x * way.x - y * way.y, x * way.y + y * way.x) * texel, 0).rgb));
                    min16float3 s = c * c;
                    if (x <= 0 && y <= 0) { mean[0] += c; square[0] += s; }
                    if (x >= 0 && y <= 0) { mean[1] += c; square[1] += s; }
                    if (x <= 0 && y >= 0) { mean[2] += c; square[2] += s; }
                    if (x >= 0 && y >= 0) { mean[3] += c; square[3] += s; }
                }
                float3 sum = 0;
                float total = 0;
                [unroll] for (int q = 0; q < 4; q++)
                {
                    float3 m = mean[q] / 9, v = abs(square[q] / 9 - m * m);
                    float w = 1 / (1e-5 + pow(dot(v, 1) * 40, 3) + 2e-4);
                    sum += m * w;
                    total += w;
                }
                return sum / total;
            }

            float Near(float away) { return saturate(1 - log2(max(away, 20) / 20) / 5); }   // 20m에서 1, 640m에서 0
            float Metre(float away) { return away * 2 / (UNITY_MATRIX_P._m11 == 0 ? 1 : abs(UNITY_MATRIX_P._m11)) * _BlitTexture_TexelSize.y; }   // 한 점의 크기(m)
            float Unit() { return max(1, _BlitTexture_TexelSize.w / 900); }                 // 화면이 크면 붓도 굵다.
        ENDHLSL

        // 붓 자국은 작은 그림에 먼저 만든다. 뭉개진 무늬라 크게 그리지 않아도 되고, 가장 무거운 계산이다.
        Pass
        {
            Name "Dabs"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Dabs

            float4 Dabs(Varyings i) : SV_Target
            {
                float raw = SampleSceneDepth(i.texcoord), away = LinearEyeDepth(raw, _ZBufferParams);
                float turn = raw < 1e-7 ? .5 : Stuck(WorldAt(i.texcoord, raw), Metre(away) * Unit(), 1100).b;
                return float4(Dab(i.texcoord, _BlitTexture_TexelSize.xy * Unit() * lerp(.7, 1.0, Near(away)), turn * 4), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Ink"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment

            TEXTURE2D_X(_InkDabs);

            float4 Fragment(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, pixel = _BlitTexture_TexelSize.xy, at = uv / pixel;
                float unit = Unit();
                float raw = SampleSceneDepth(uv);
                bool sky = raw < 1e-7;
                float away = LinearEyeDepth(raw, _ZBufferParams);
                float3 world = WorldAt(uv, raw);
                float metre = Metre(away);
                float4 blot = sky ? .5 : Stuck(world, metre * unit, 1100), fine = sky ? .5 : Stuck(world, metre * unit, 170);

                // ── 붓선 ──
                float press = .55 + .9 * blot.g;                            // 누르는 힘. 선의 굵기가 고르지 않다.
                float near = Near(away);
                float width = unit * lerp(.8, 2.7, near) * press;
                float2 shaky = uv + (float2(fine.r, blot.r) - .5) * 2.6 * unit * pixel;
                static const float2 ways[4] = { float2(1, 0), float2(0, 1), float2(.7, .7), float2(.7, -.7) };
                float depthEdge = 0, turn = 0, shore = 0, brush = 1, closest = 1e9;
                bool bank = !sky && abs(world.y - WATER) < 4 + metre * 12;      // 물가 가까이
                float mid = 1 / max(.01, LinearEyeDepth(SampleSceneDepth(shaky), _ZBufferParams));
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float2 step = ways[k] * width * pixel;
                    float ra = SampleSceneDepth(shaky + step), rb = SampleSceneDepth(shaky - step);
                    float a = 1 / max(.01, LinearEyeDepth(ra, _ZBufferParams)), b = 1 / max(.01, LinearEyeDepth(rb, _ZBufferParams));
                    // 깊이의 역수는 평평한 면에서 고르게 변하므로, 비스듬한 땅에는 선이 생기지 않는다.
                    depthEdge = max(depthEdge, abs(a + b - 2 * mid) / max(mid, min(a, b)));
                    float4 na = SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_PointClamp, shaky + step, 0);
                    float4 nb = SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_PointClamp, shaky - step, 0);
                    turn = max(turn, 1 - dot(na.xyz, nb.xyz));
                    // 앞에 있는 것의 붓 굵기를 따른다.
                    if (1 / a < closest) { closest = 1 / a; brush = 1 - na.w; }
                    if (1 / b < closest) { closest = 1 / b; brush = 1 - nb.w; }
                    if (k < 2 && bank) shore = max(shore, (HeightAt(shaky + step, ra) - WATER) * (HeightAt(shaky - step, rb) - WATER) < 0 ? 1 : 0);
                }
                // 꺾인 면의 선은 가까이서만 긋는다. 멀리서는 산줄기에만 남긴다.
                float crease = smoothstep(lerp(.35, .12, _Wide), lerp(1.05, .60, _Wide), turn) * (brush > .95 ? max(near, _Wide) : max(near * 1.1 - .1, _Wide * .8 * step(.8, brush)));
                float edge = max(smoothstep(.014, .09, depthEdge), crease * .85);
                edge = max(edge * brush, shore * .75);
                // 갈필: 먹이 마른 자리에서 선이 끊기고 갈라진다.
                float dry = fine.a * .5 + fine.b * .5;
                float ink = smoothstep(.06, .62, edge - dry * lerp(.58, .46, near)) * _Stroke * lerp(.72, 1, near);
                if (sky) ink *= .8;

                // ── 먹의 농담 ──
                // 병사(.38)와 깃발(.7)은 채색하고 붓 자국을 작게 한다. 세력의 색과 깃발의 글자를 알아봐야 한다.
                float own = sky ? 1 : 1 - SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_PointClamp, uv, 0).w;
                float troop = step(abs(own - .38), .04), flag = step(abs(own - .7), .04);
                float3 c;
                [branch] if (troop + flag > 0) c = Dab(uv, pixel * unit * lerp(.7, 1.0, near) * (1 - .5 * troop - .7 * flag), blot.b * 4);
                else c = SAMPLE_TEXTURE2D_X_LOD(_InkDabs, sampler_LinearClamp, uv, 0).rgb;
                float light = dot(c, float3(.30, .59, .11));
                float tone = _Tone.x + .91 * pow(smoothstep(-.02, _Tone.y, light), _Tone.z);   // 밝은 땅은 종이에 가깝게
                // 얕은 물은 먹빛으로, 깊은 물은 종이의 여백으로 남긴다.
                float deep = sky ? 0 : smoothstep(0, 9, WATER - world.y);
                bool wet = !sky && world.y < WATER;
                if (wet) tone = lerp(tone, lerp(.50, .86, deep), .75);
                float steps = 4, level = tone * steps + (blot.r - .5) * .9 + (fine.g - .5) * .22, whole = floor(level), part = level - whole;
                float pooled = (whole + smoothstep(.12, .88, part)) / steps;      // 물이 마르며 생기는 층
                tone = lerp(tone, saturate(pooled), .7 * _Wash);
                tone -= .035 * _Wash * smoothstep(.2, 0, abs(part - .2)) * step(tone, .9);   // 층의 가장자리에 먹이 고인다.
                tone += (fine.a - .5) * .06;
                float3 paper = float3(.955, .915, .825), black = float3(.105, .100, .105);
                float3 painted = lerp(black, paper, saturate(tone));
                // 땅에 그린 칸 표시의 파란색과 붉은색은 남긴다.
                float mark = max(smoothstep(.03, .16, c.b - c.r), smoothstep(.12, .24, c.r - c.g)) * (1 - _Wide) * step(.95, own);
                float keep = lerp(_Chroma, 1.25, max(mark, max(troop, flag)));
                painted += (c - light) * keep;
                if (wet) painted = lerp(painted, painted * float3(.90, .985, 1.03), .8);

                painted = lerp(painted, black * .8, saturate(ink) * .85);
                // 먼 곳은 종이의 여백으로 사라진다.
                float fade = smoothstep(1.5, 4.2, away / max(_Reach, 1) + (blot.r - .5) * .9) * (1 - _Wide) * _Mist;
                painted = lerp(painted, paper * .98, sky ? 0 : fade);
                // ── 종이 결 ── 종이는 화면에 붙어 있다.
                float4 fibre = Grain(at / unit / 610), dust = Grain(at.yx / unit / 250 + .37);
                painted *= 1 - .085 * (fibre.g - .5) - .07 * (dust.a - .5);
                painted = lerp(painted, paper * (.93 + .1 * fibre.r), sky ? .55 : 0);
                return float4(painted * painted, 1);
            }
            ENDHLSL
        }
    }
}
