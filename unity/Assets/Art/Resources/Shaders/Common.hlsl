#ifndef SAM11_COMMON
#define SAM11_COMMON
// 모든 셰이더가 함께 쓰는 빛, 안개, 무늬. 값은 Mood.cs와 Ground.cs가 정한다.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float3 _SkyTop, _SkyHorizon, _SkySun, _AmbientUp, _AmbientSide, _AmbientDown;
float4 _HazeParams;              // 짙기, 높이에 따른 감소, 시작 거리, 최댓값
float4 _HeightRect;              // 땅의 왼쪽 아래 x·z, 1/너비, 1/깊이
float4 _WorldRect;               // 전국 지도의 서·남·동·북 끝
TEXTURE2D(_Heights); SAMPLER(sampler_Heights);
// 멀리서 볼 때 쓰는 미리 계산한 그림자 (Continent.cs). 1이면 모두 이것을 쓴다.
TEXTURE2D(_FarShade); SAMPLER(sampler_FarShade);
float4 _FarShadeRect;
float _FarShadeUse;
TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
TEXTURE2D(_Bumps); SAMPLER(sampler_Bumps);

float4 Noise(float2 p) { return SAMPLE_TEXTURE2D(_Noise, sampler_Noise, p); }

// 멀수록 무늬를 두 배씩 늘려, 같은 그림이 바둑판처럼 되풀이되어 보이지 않게 한다.
struct Spread { float2 dx, dy; float near, next, mix; };

Spread SpreadAt(float2 xz, float away)
{
    Spread s;
    float level = max(0, log2(away / 260));
    s.dx = ddx(xz);
    s.dy = ddy(xz);
    s.near = exp2(-floor(level));
    s.next = s.near * .5;
    s.mix = smoothstep(.2, .8, frac(level));
    return s;
}

float4 WideNoise(Spread s, float2 xz, float2 rate, float2 shift)
{
    float2 a = rate * s.near, b = rate * s.next;
    float4 near = SAMPLE_TEXTURE2D_GRAD(_Noise, sampler_Noise, xz * a + shift, s.dx * a, s.dy * a);
    if (s.mix <= 0) return near;
    return lerp(near, SAMPLE_TEXTURE2D_GRAD(_Noise, sampler_Noise, xz * b + shift, s.dx * b, s.dy * b), s.mix);
}

float GroundHeight(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_Heights, sampler_Heights, (xz - _HeightRect.xy) * _HeightRect.zw, 0).r; }

float Shadow(Light sun, float3 positionWS)
{
    float shadow = lerp(sun.shadowAttenuation, 1, GetMainLightShadowFade(positionWS));
    if (_FarShadeUse <= 0) return shadow;
    return lerp(shadow, SAMPLE_TEXTURE2D_LOD(_FarShade, sampler_FarShade, (positionWS.xz - _FarShadeRect.xy) * _FarShadeRect.zw, 0).r, _FarShadeUse);
}

float3 SkyColor(float3 dir)
{
    float up = saturate(dir.y);
    float3 c = lerp(_SkyHorizon, _SkyTop, 1 - pow(1 - up, 3.2));
    float s = saturate(dot(dir, _MainLightPosition.xyz));
    return c + _SkySun * (pow(s, 6) * .30 + pow(s, 64) * .5);
}

float3 Haze(float3 color, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float d = length(v);
    float3 dir = v / max(d, .001);
    float low = exp(-max(0, positionWS.y) * _HazeParams.y);
    float f = min(_HazeParams.w, 1 - exp(-max(0, d - _HazeParams.z) * _HazeParams.x * (.35 + .65 * low)));
    // 지도의 끝은 안개에 묻는다. 둥근 덩어리가 보이지 않게 크고 느리게 흔든다.
    float2 edge = min(positionWS.xz - _WorldRect.xy, _WorldRect.zw - positionWS.xz);
    f = max(f, 1 - smoothstep(0, 700, min(edge.x, edge.y) + (Noise(positionWS.xz * .00013).r - .5) * 500));
    return lerp(color, SkyColor(float3(dir.x, max(.02, dir.y), dir.z)), f);
}

// 높이 값만으로 표면을 울퉁불퉁하게 한다(접선이 없어도 된다).
float3 Bump(float3 n, float3 p, float h, float strength)
{
    float3 dx = ddx(p), dy = ddy(p);
    float3 r1 = cross(dy, n), r2 = cross(n, dx);
    float det = dot(dx, r1);
    float3 g = sign(det) * (ddx(h) * r1 + ddy(h) * r2);
    return normalize(max(abs(det), 1e-7) * n - strength * g);
}

struct Look
{
    float3 albedo;
    float3 normal;
    float smoothness;
    float metallic;
    float occlusion;
    float through;       // 빛이 비쳐 드는 정도 (잎, 천)
    float3 glow;
    float alpha;
};

float3 Shine(Look s, float3 positionWS, float4 positionCS)
{
    float3 v = normalize(_WorldSpaceCameraPos - positionWS);
    Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS));
    float shadow = Shadow(sun, positionWS);
    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(positionCS));
    float ndl = dot(s.normal, sun.direction);
    float3 f0 = lerp(.04, s.albedo, s.metallic);
    float3 diffuse = s.albedo * (1 - s.metallic);

    float3 h = normalize(sun.direction + v);
    float rough = max(.045, (1 - s.smoothness) * (1 - s.smoothness)), a2 = rough * rough;
    float ndh = saturate(dot(s.normal, h)), ldh = saturate(dot(sun.direction, h));
    float d = ndh * ndh * (a2 - 1) + 1.00001;
    float spec = a2 / (d * d * max(.1, ldh * ldh) * (rough * 4 + 2));
    float3 direct = (diffuse + spec * f0) * saturate(ndl);
    direct += diffuse * s.through * (saturate(-ndl) * .8 + .25 * pow(saturate(dot(-v, sun.direction)), 4));
    direct *= sun.color * shadow * ao.directAmbientOcclusion;

    float occ = min(s.occlusion, ao.indirectAmbientOcclusion);
    float3 ambient = s.normal.y > 0 ? lerp(_AmbientSide, _AmbientUp, s.normal.y) : lerp(_AmbientSide, _AmbientDown, -s.normal.y);
    float fresnel = pow(1 - saturate(dot(s.normal, v)), 5);
    float3 mirror = SkyColor(reflect(-v, s.normal)) * (f0 + (max(s.smoothness, f0) - f0) * fresnel) * s.smoothness * s.smoothness;
    return direct + (diffuse * ambient + mirror) * occ + s.glow;
}
#endif
