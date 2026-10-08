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
                // 拉长的薄雾纹理，打散圆形轮廓；边缘连续归零，不使用硬边烟团。
                p.y += sin(p.x * 4.0 + _Time.y * 0.18) * 0.12;
                float cloud = exp(-(p.x * p.x * 2.4 + p.y * p.y * 4.2));
                float wisps = 0.72 + 0.18 * sin(p.x * 7.0 + p.y * 3.0) + 0.1 * sin(p.y * 11.0 - p.x * 2.0);
                float edge = (1.0 - smoothstep(0.55, 1.0, abs(p.x))) * (1.0 - smoothstep(0.4, 1.0, abs(p.y)));
                return half4(input.color.rgb, input.color.a * cloud * wisps * edge);
            }
            ENDHLSL
        }
    }
}
