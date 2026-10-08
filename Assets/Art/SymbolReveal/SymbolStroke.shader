Shader "Perception/Symbol Stroke"
{
    Properties
    {
        [PerRendererData] _MainTex ("图标", 2D) = "white" {}
        _TimeMap ("绘制时间 RG", 2D) = "black" {}
        _Progress ("进度", Range(0,1)) = 0
        _Opacity ("透明度", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_TimeMap); SAMPLER(sampler_TimeMap);
            CBUFFER_START(UnityPerMaterial)
                float _Progress;
                float _Opacity;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                float2 packed = SAMPLE_TEXTURE2D(_TimeMap, sampler_TimeMap, input.uv).rg;
                float time = dot(packed, float2(65280.0, 255.0)) / 65535.0;
                float drawn = smoothstep(time, time + 0.012, _Progress);
                float tip = (1.0 - smoothstep(0.0, 0.035, abs(_Progress-time))) * step(0.001, _Progress) * (1.0-step(0.995, _Progress));
                color.rgb *= 1.0 + tip * 0.35;
                color.a *= drawn * _Opacity;
                return color;
            }
            ENDHLSL
        }
    }
}
