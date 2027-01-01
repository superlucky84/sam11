Shader "Sam11/Sky"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Common.hlsl"

            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vertex(float3 p : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.dir = p;
                return o;
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir), c = SkyColor(float3(d.x, max(.02, d.y), d.z));
                if (d.y > .01)
                {
                    float2 q = d.xz / (d.y + .18);
                    float n = Noise(q * .045 + _Time.y * .0004).r * .65 + Noise(q * .16 + .3).g * .35;
                    float cloud = smoothstep(.56, .92, n) * smoothstep(.02, .22, d.y);
                    c = lerp(c, lerp(_SkyHorizon, _SkySun + _SkyHorizon * .6, .35) * 1.05, cloud * .55);
                }
                return float4(c, 1);
            }
            ENDHLSL
        }
    }
}
