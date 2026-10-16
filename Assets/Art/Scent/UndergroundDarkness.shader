Shader "Perception/Underground Darkness"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest Always
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _PlayerCenter;
            float _ClearRadius;
            float _SoftEdge;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 world : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.world = world.xy;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float d = distance(input.world, _PlayerCenter.xy);
                float alpha = smoothstep(_ClearRadius, _ClearRadius + max(.01, _SoftEdge), d);
                return half4(.008, .012, .018, alpha);
            }
            ENDHLSL
        }
    }
}
