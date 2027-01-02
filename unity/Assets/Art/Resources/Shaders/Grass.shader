Shader "Sam11/Grass"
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
        #define BRUSH 0
        #include "Passes.hlsl"
        // 풀 한 포기에 float4 두 개: (위치, 방향) (크기, 난수, 마른 정도, -)
        float _GrassRange;

        void Place(Attributes v, uint id, inout Varyings o)
        {
            uint k = (_First + id) * 2;
            float4 at = _Items[k], kind = _Items[k + 1];
            float d = distance(at.xyz, _WorldSpaceCameraPos);
            float grow = kind.x * saturate((_GrassRange - d) / (_GrassRange * .25));
            float3 p = Turn(v.positionOS, at.w) * grow;
            float wave = sin(_Time.y * 1.7 + at.x * .22 + at.z * .13) + .5 * sin(_Time.y * 3.3 + at.x * .9);
            p.xz += float2(.10, .05) * (wave * .5 + .6) * v.uv0.x * v.uv0.x * grow;
            o.positionWS = at.xyz + p;
            o.normalWS = normalize(lerp(float3(0, 1, 0), normalize(_WorldSpaceCameraPos - at.xyz), .18));
            o.a = float4(v.uv0, kind.yz);
        }

        void Paint(Varyings i, bool front, inout Look s)
        {
            float3 tip = lerp(float3(.145, .160, .045), float3(.300, .255, .105), i.a.w), root = float3(.045, .055, .016);
            s.albedo = lerp(root, tip * lerp(.75, 1.15, i.a.z), i.a.x);
            s.through = .5; s.smoothness = .2;
            s.occlusion = lerp(.55, 1, i.a.x);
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
