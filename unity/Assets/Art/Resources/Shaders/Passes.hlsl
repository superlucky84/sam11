#ifndef SAM11_PASSES
#define SAM11_PASSES
// 셰이더마다 Place(정점 위치)와 Paint(표면)만 쓰면 네 가지 패스를 만들어 준다.
// BRUSH는 수묵 화풍에서 이것의 윤곽을 그리는 붓의 굵기다 (Ink.shader). 0이면 선을 긋지 않는다.
#ifndef BRUSH
#define BRUSH 1
#endif
struct Attributes
{
    float3 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 color : COLOR;
    float2 uv0 : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    float2 uv2 : TEXCOORD2;
    float2 uv3 : TEXCOORD3;
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float4 a : TEXCOORD2;
    float4 b : TEXCOORD3;
};

// 인스턴스마다 float4 몇 개를 담는 목록. _First부터 읽는다.
StructuredBuffer<float4> _Items;
uint _First;

float3 Turn(float3 p, float yaw)
{
    float s, c;
    sincos(yaw, s, c);
    return float3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
}

void Place(Attributes v, uint id, inout Varyings o);
void Paint(Varyings i, bool front, inout Look s);

Look Examine(Varyings i, bool front)
{
    Look s;
    s.albedo = 1; s.normal = normalize(i.normalWS); s.smoothness = .1; s.metallic = 0;
    s.occlusion = 1; s.through = 0; s.glow = 0; s.alpha = 1;
    Paint(i, front, s);
    return s;
}

Varyings LitVertex(Attributes v, uint id : SV_InstanceID)
{
    Varyings o = (Varyings)0;
    Place(v, id, o);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    return o;
}

float4 LitFragment(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    Look s = Examine(i, front);
    return float4(Haze(Shine(s, i.positionWS, i.positionCS), i.positionWS), s.alpha);
}

float3 _LightDirection;
Varyings ShadowVertex(Attributes v, uint id : SV_InstanceID)
{
    Varyings o = (Varyings)0;
    Place(v, id, o);
    o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, normalize(o.normalWS), _LightDirection)));
    return o;
}

half4 DepthFragment(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
#ifdef CUTOUT
    clip(Examine(i, front).alpha - .5);
#endif
    return 0;
}

half4 DepthNormalsFragment(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
#ifdef CUTOUT
    clip(Examine(i, front).alpha - .5);
#endif
    return half4(normalize(i.normalWS), 1 - BRUSH);
}
#endif
