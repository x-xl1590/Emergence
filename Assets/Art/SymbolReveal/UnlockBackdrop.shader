Shader "Perception/Unlock Backdrop"
{
    Properties
    {
        _Opacity ("透明度", Range(0,1)) = 0
        _Color ("背景颜色", Color) = (0.10, 0.135, 0.145, 1)
        _RevealRadius ("视觉揭幕半径", Float) = -1
        _Aspect ("屏幕宽高比", Float) = 1.77778
        _Effect ("收尾表现", Float) = 0
        _EffectProgress ("收尾进度", Float) = 0
        _EffectCenter ("主角屏幕位置", Vector) = (.5, .5, 0, 0)
        _PulseRadius ("贴身波纹半径", Float) = .05
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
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
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float _Opacity;
                half4 _Color;
                float _RevealRadius, _Aspect, _Effect, _EffectProgress, _PulseRadius;
                float4 _EffectCenter;
            CBUFFER_END
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float edge = smoothstep(.35, 1.3, length(abs(input.uv * 2.0 - 1.0)));
                float opacity = _Opacity;
                if (_RevealRadius >= 0)
                {
                    float distance = length((input.uv - .5) * float2(_Aspect, 1));
                    opacity *= smoothstep(_RevealRadius - .035, _RevealRadius + .035, distance);
                }
                half3 background = _Color.rgb * (1.0 - edge * .28);
                float p = saturate(_EffectProgress);
                float d = length((input.uv - _EffectCenter.xy) * float2(_Aspect, 1));
                float effectAlpha = 0;
                half3 tint = half3(.79, .76, .62);
                if (_Effect > .5 && _Effect < 1.5)
                {
                    // 无方向的短暂声纹只表达觉醒，真实方向由 HearingPresenter 提供。
                    float radius = _PulseRadius * lerp(.35, 1.25, p);
                    effectAlpha = (1 - smoothstep(.001, .003, abs(d - radius))) * sin(p * 3.14159) * (1-p) * .3;
                    tint = half3(.48, .78, .76);
                }
                else if (_Effect > 1.5 && _Effect < 2.5)
                {
                    float radius = _PulseRadius * lerp(.25, 1.1, p);
                    effectAlpha = (1 - smoothstep(.001, .003, abs(d - radius))) * sin(p * 3.14159) * .65;
                }
                else if (_Effect > 2.5)
                {
                    float radius = max(.001, _PulseRadius * lerp(.35, 1.5, p));
                    effectAlpha = exp(-d*d/(radius*radius)*3) * sin(p*3.14159) * (1-p) * .12;
                    tint = half3(.68, .82, .58);
                }
                // 使用直通 Alpha 混合，在透明幕布上画细环，不能重新盖黑世界。
                float alpha = effectAlpha + opacity * (1-effectAlpha);
                half3 color = (tint * effectAlpha + background * opacity * (1-effectAlpha)) / max(.00001, alpha);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
