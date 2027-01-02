Shader "Sam11/Soldier"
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
        #define BRUSH .38
        #include "Passes.hlsl"
        // 병사 하나에 float4 세 개: (위치, 방향) (크기, 난수, 동작 첫 줄, 줄 수) (시작 시점, 초당 줄 수, 밝기, 말 색)
        // 초당 줄 수가 음수면 그 시각부터 한 번만 재생하고 마지막 자세로 남았다가 땅에 묻힌다.
        Texture2D<float4> _Bones;
        float3 _Team, _TeamDark;

        float3x4 Bone(uint bone, uint row)
        {
            return float3x4(_Bones.Load(int3(bone * 3, row, 0)), _Bones.Load(int3(bone * 3 + 1, row, 0)), _Bones.Load(int3(bone * 3 + 2, row, 0)));
        }

        void Place(Attributes v, uint id, inout Varyings o)
        {
            uint k = (_First + id) * 3;
            float4 at = _Items[k], kind = _Items[k + 1], motion = _Items[k + 2];
            bool once = motion.y < 0;
            float age = max(0, _Time.y - motion.x);
            float frame = once ? min(age * -motion.y, kind.w - 1.001) : frac(_Time.y * motion.y / kind.w + motion.x) * kind.w;
            uint r0 = (uint)frame, r1 = (r0 + 1) % (uint)kind.w, start = (uint)kind.z;
            if (once) at.y -= saturate((age - 9) / 3) * .7;
            uint a = (uint)(v.uv1.y + .5), b = (uint)(v.uv2.x + .5);
            float3x4 m = lerp(Bone(a, start + r0), Bone(a, start + r1), frac(frame));
            if (v.uv2.y > .01) m = lerp(m, lerp(Bone(b, start + r0), Bone(b, start + r1), frac(frame)), v.uv2.y);
            float3 p = mul(m, float4(v.positionOS, 1)), n = mul((float3x3)m, v.normalOS);
            o.positionWS = at.xyz + Turn(p, at.w) * kind.x;
            o.normalWS = Turn(n, at.w);
            o.a = float4(v.uv0, v.uv1.x, v.uv3.x);
            o.b = float4(kind.y, motion.z, motion.w, v.positionOS.y);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            uint part = (uint)(i.a.z + .5);
            float r = i.b.x;
            s.occlusion = i.a.w * i.a.w;
            if (!front) s.normal = -s.normal;
            if (part == 0)          // 찰갑: 작은 미늘을 줄지어 엮은 갑옷
            {
                float2 q = i.a.xy / float2(.027, .044);
                q.x += .5 * fmod(floor(q.y) + 100, 2);
                float2 f = frac(q);
                float fade = saturate(1.3 - max(fwidth(q.x), fwidth(q.y)) * 1.6);
                float plate = smoothstep(0, .16, f.x) * smoothstep(1, .84, f.x) * smoothstep(0, .2, f.y);
                s.albedo = lerp(float3(.205, .185, .160), float3(.290, .270, .245), r) * lerp(.80, .35 + .65 * plate, fade);
                s.normal = Bump(s.normal, i.positionWS, (f.y * .6 + plate * .4) * fade, .008);
                s.smoothness = .52; s.metallic = .55;
            }
            else if (part == 1) { s.albedo = _Team * lerp(.75, 1.15, frac(r * 7.3)); s.smoothness = .12; }
            else if (part == 2) { s.albedo = lerp(float3(.44, .25, .155), float3(.56, .345, .225), frac(r * 3.7)); s.smoothness = .3; }
            else if (part == 3) { s.albedo = float3(.060, .036, .022); s.smoothness = .35; }
            else if (part == 4) { s.albedo = float3(.155, .083, .037); s.smoothness = .3; }
            else if (part == 5) { s.albedo = float3(.60, .61, .62); s.smoothness = .72; s.metallic = .85; }
            else if (part == 6) { s.albedo = float3(.42, .030, .018); s.smoothness = .15; }
            else if (part == 7)
            {
                float3 coat = i.b.z < .45 ? float3(.085, .036, .017) : i.b.z < .75 ? float3(.16, .075, .032) : i.b.z < .9 ? float3(.028, .020, .016) : float3(.36, .33, .29);
                s.albedo = coat * lerp(.8, 1.15, frac(r * 5.1)) * lerp(.55, 1, smoothstep(.1, .7, i.b.w)); s.smoothness = .38;
            }
            else if (part == 8) { s.albedo = float3(.016, .012, .010); s.smoothness = .3; }
            else { s.albedo = _TeamDark; s.smoothness = .25; }
            s.albedo *= i.b.y;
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
