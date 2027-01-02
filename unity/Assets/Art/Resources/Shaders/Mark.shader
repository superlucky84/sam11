Shader "Sam11/Mark"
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
        #define BRUSH .6
        #include "Passes.hlsl"
        // 표식 하나에 float4 두 개: (위치, 방향) (크기, 앞뒤 축으로 구른 각도, -, -)
        float3 _Tint;
        float _Glow, _Metal;

        float3 Roll(float3 p, float angle)
        {
            float s, c;
            sincos(angle, s, c);
            return float3(p.x * c - p.y * s, p.x * s + p.y * c, p.z);
        }

        void Place(Attributes v, uint id, inout Varyings o)
        {
            float4 at = _Items[(_First + id) * 2], kind = _Items[(_First + id) * 2 + 1];
            o.positionWS = at.xyz + Turn(Roll(v.positionOS, kind.y), at.w) * kind.x;
            o.normalWS = Turn(Roll(v.normalOS, kind.y), at.w);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            s.albedo = _Tint;
            s.metallic = _Metal;
            s.smoothness = .55;
            s.glow = _Tint * _Glow;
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
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex LitVertex
            #pragma fragment DepthNormalsFragment
            ENDHLSL
        }
    }
}
