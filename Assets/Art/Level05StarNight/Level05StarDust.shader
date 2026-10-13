Shader "Perception/Level05/StarDust"
{
    Properties
    {
        _Tint ("星尘颜色", Color) = (0.8,0.87,1,0.30)
        _Speed ("明灭速度", Range(0.1,2)) = 0.65
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Speed;
            CBUFFER_END
            struct Attributes {float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 phase:TEXCOORD1;};
            struct Varyings {float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half pulse:TEXCOORD1;};
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float t = _Time.y * _Speed + input.phase.x;
                input.positionOS.xy += float2(sin(t*.47),cos(t*.31))*.035;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.pulse = .2 + .8 * pow(.5 + .5*sin(t),2);
                return output;
            }
            half4 Frag(Varyings input):SV_Target
            {
                float2 d = abs(input.uv-.5)*2;
                float core = exp(-dot(d,d)*14);
                float arms = pow(saturate(1-min(d.x,d.y)*13),2)*pow(saturate(1-max(d.x,d.y)),3);
                return half4(_Tint.rgb, saturate(core+arms*.5)*_Tint.a*input.pulse);
            }
            ENDHLSL
        }
    }
}
