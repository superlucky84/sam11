#ifndef SAM11_HEXES
#define SAM11_HEXES
// 칸의 선과 표시. 전장의 땅과 물이 함께 쓰며 값은 HexPaint.cs가 정한다.
Texture2D<float4> _HexPaint;     // 칸마다 (표시 종류, 땅의 상태, 격자를 그릴지, 적 성의 화살이 닿는지)
float4 _HexSize;                 // 한 변, 너비, 높이, 물의 높이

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

// 그 자리에 더할 빛. 표시가 있는 칸은 바탕색(under)을 조금 어둡게 한다.
float3 HexLight(float3 p, float away, inout float3 under)
{
    float3 glow = 0;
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
            glow += float3(.85, .78, .60) * thin * .16 * paint.b * drawn;
            if (paint.a > .5 && drawn > 0)
            {
                // 화살이 닿는 칸은 붉은 빗금을 긋는다. 이동 표시와 겹쳐도 둘 다 보인다.
                float stripe = frac((hex.x + hex.y) * .42), blur = fwidth((hex.x + hex.y) * .42);
                float hatch = smoothstep(.20 + blur, .20 - blur, abs(stripe - .5) * 2) * step(.3, edge);
                glow += float3(1.0, .16, .06) * hatch * .27 * drawn;
            }
            if (mark > .5 && drawn > 0)
            {
                float3 tone = mark < 1.5 ? float3(.16, .50, 1.0) : mark < 2.5 ? float3(1.0, .68, .18) : mark < 3.5 ? float3(1.0, .17, .07) : mark < 4.5 ? float3(.9, .9, .85) : float3(.25, .95, .62);
                float inner = edge - .22;
                float band = smoothstep(.16 + w, .10, abs(inner - .10)) * step(0, inner);
                float haze = exp(-max(0, inner) * 1.15) * step(0, inner);
                glow += tone * (band * .85 + haze * .30 + .045 * step(0, inner)) * drawn;
                under *= lerp(1, .72, step(0, inner) * drawn);
            }
        }
    return glow;
}
#endif
