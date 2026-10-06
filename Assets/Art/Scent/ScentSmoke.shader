Shader "Perception/Scent Smoke"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                // 柔软的不对称烟团，无需额外图片；边缘归零以隐藏粒子四边形。
                float cloud = exp(-dot(p, p) * 4.5);
                float2 lobe = p - float2(0.28, 0.18);
                cloud += 0.45 * exp(-dot(lobe, lobe) * 10.0);
                float edge = 1.0 - smoothstep(0.6, 1.0, length(p));
                return half4(input.color.rgb, input.color.a * saturate(cloud) * edge);
            }
            ENDHLSL
        }
    }
}
