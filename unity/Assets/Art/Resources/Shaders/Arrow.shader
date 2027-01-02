Shader "Sam11/Arrow"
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
        #define BRUSH .2
        #include "Passes.hlsl"
        // 화살 하나에 float4 세 개: (쏜 자리, 쏜 시각) (떨어질 자리, 나는 시간) (포물선의 높이, 크기, -, -)

        void Place(Attributes v, uint id, inout Varyings o)
        {
            float4 from = _Items[(_First + id) * 3], to = _Items[(_First + id) * 3 + 1], kind = _Items[(_First + id) * 3 + 2];
            float t = (_Time.y - from.w) / to.w, flight = saturate(t);
            float3 path = to.xyz - from.xyz;
            float arch = length(path.xz) * kind.x;
            float3 p = from.xyz + path * flight + float3(0, arch * 4 * flight * (1 - flight), 0);
            float3 ahead = normalize(path + float3(0, arch * 4 * (1 - 2 * flight), 0));
            float3 side = normalize(cross(float3(0, 1, 0), ahead)), up = cross(ahead, side);
            // 쏘기 전과 땅에 꽂히고 조금 지난 뒤에는 보이지 않는다.
            float shown = t > 0 && _Time.y < from.w + to.w + 2.5 ? kind.y : 0;
            o.positionWS = p + (side * v.positionOS.x + up * v.positionOS.y + ahead * v.positionOS.z) * shown;
            o.normalWS = normalize(side * v.normalOS.x + up * v.normalOS.y + ahead * v.normalOS.z);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            s.albedo = float3(.10, .065, .035);
            s.smoothness = .2;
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
