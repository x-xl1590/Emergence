Shader "Perception/Level01/VisionCG"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _PortraitTex ("Light Burst Original", 2D) = "black" {}
        _HandsDarkTex ("Hands Dark Original", 2D) = "black" {}
        _HandsLightTex ("Hands Light Original", 2D) = "black" {}
        _Color ("UI Tint", Color) = (1,1,1,1)
        _HandsBlend ("Portrait To Hands", Range(0,1)) = 0
        _LightBlend ("Dark To Light Hands", Range(0,1)) = 0
        _Opacity ("CG Opacity", Range(0,1)) = 0
        _Reveal ("Spiral Reveal", Range(0,1)) = 0
        _Aspect ("Viewport Aspect", Float) = 1.7777778
        _BlurRadius ("Side Extension Blur Pixels", Range(0,64)) = 24
        _SubtitleShade ("Soft Lower Shade", Range(0,.5)) = .3
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            Name "Level01VisionCG"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            sampler2D _PortraitTex, _HandsDarkTex, _HandsLightTex;
            float4 _PortraitTex_TexelSize, _HandsDarkTex_TexelSize, _HandsLightTex_TexelSize;
            fixed4 _Color;
            float4 _ClipRect;
            float _HandsBlend, _LightBlend, _Opacity, _Reveal, _Aspect, _BlurRadius, _SubtitleShade;
            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = UnityObjectToClipPos(input.vertex);
                output.localPosition = input.vertex;
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            // 延展背景先取低频mip，再作重叠的五点平滑；中央contain原图采样保持不变。
            float4 Blur13(sampler2D source, float2 uv, float2 stepUV)
            {
                // 需要纹理启用mipmap及Trilinear。默认24px对应LOD约5.585，先消除细线再混合。
                float lod = log2(max(1.0, _BlurRadius * 2.0));
                float2 offset = stepUV * .5;
                float4 value = tex2Dlod(source, float4(saturate(uv), 0, lod)) * .40;
                value += tex2Dlod(source, float4(saturate(uv + float2(offset.x, 0)), 0, lod)) * .15;
                value += tex2Dlod(source, float4(saturate(uv - float2(offset.x, 0)), 0, lod)) * .15;
                value += tex2Dlod(source, float4(saturate(uv + float2(0, offset.y)), 0, lod)) * .15;
                value += tex2Dlod(source, float4(saturate(uv - float2(0, offset.y)), 0, lod)) * .15;
                return value;
            }
            float3 FittedOriginal(sampler2D source, float4 texelSize, float2 uv)
            {
                float viewportAspect = max(_Aspect, .01);
                float imageAspect = max(texelSize.z, 1) / max(texelSize.w, 1);
                float2 containSize = float2(min(1, imageAspect / viewportAspect), min(1, viewportAspect / imageAspect));
                float2 originalUV = (uv - .5) / max(containSize, float2(.001, .001)) + .5;
                float2 inside = step(0, originalUV) * step(originalUV, 1);
                float foregroundMask = inside.x * inside.y;
                float4 foreground = tex2D(source, saturate(originalUV));
                if (foregroundMask > .5 && foreground.a >= .9999) return foreground.rgb;
                // cover只用于低对比延展；中央完整原图以自己的宽高比覆盖它。
                float2 coverScale = float2(min(1, viewportAspect / imageAspect), min(1, imageAspect / viewportAspect));
                float2 coverUV = (uv - .5) * coverScale + .5;
                float4 background = Blur13(source, coverUV, abs(texelSize.xy) * _BlurRadius);
                float edge = 1 - smoothstep(.27, .50, max(abs(uv.x - .5), abs(uv.y - .5) * .6));
                float3 extension = background.rgb * background.a * (.032 + .368 * edge);
                return lerp(extension, foreground.rgb, foregroundMask * foreground.a);
            }
            float SpiralRemaining(float2 uv)
            {
                if (_Reveal <= 0) return 1;
                if (_Reveal >= 1) return 0;
                float progress = saturate(_Reveal);
                float2 centered = (uv - .5) * float2(max(_Aspect, .01), 1);
                float radius = length(centered);
                float angle = radius > .00001 ? atan2(centered.y, centered.x) : 0;
                // 连续的双臂螺旋柔边由中心向外展开，不移动图片本身。
                float spiral = sin(angle * 2 - radius * 12 + progress * 6) * .12 * sin(progress * UNITY_PI);
                float maxRadius = length(float2(max(_Aspect, .01), 1)) * .5;
                float front = lerp(-.12, maxRadius + .20, smoothstep(0, 1, progress));
                return smoothstep(front - .07, front + .07, radius + spiral);
            }
            fixed4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_Opacity <= 0 || _Reveal >= 1) return 0;
                float3 rgb;
                // 均匀分支避免静止阶段仍同时采样三张原图。
                if (_HandsBlend <= 0)
                    rgb = FittedOriginal(_PortraitTex, _PortraitTex_TexelSize, input.uv);
                else
                {
                    float3 hands;
                    if (_LightBlend <= 0)
                        hands = FittedOriginal(_HandsDarkTex, _HandsDarkTex_TexelSize, input.uv);
                    else if (_LightBlend >= 1)
                        hands = FittedOriginal(_HandsLightTex, _HandsLightTex_TexelSize, input.uv);
                    else
                        hands = lerp(FittedOriginal(_HandsDarkTex, _HandsDarkTex_TexelSize, input.uv),
                            FittedOriginal(_HandsLightTex, _HandsLightTex_TexelSize, input.uv), saturate(_LightBlend));
                    rgb = _HandsBlend >= 1 ? hands : lerp(FittedOriginal(_PortraitTex, _PortraitTex_TexelSize, input.uv), hands, saturate(_HandsBlend));
                }
                float lowerShade = (1 - smoothstep(.02, .36, input.uv.y)) * saturate(_SubtitleShade);
                rgb *= 1 - lowerShade;
                fixed4 result = fixed4(rgb, saturate(_Opacity) * SpiralRemaining(input.uv)) * input.color;
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(input.localPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - .001);
                #endif
                return result;
            }
            ENDCG
        }
    }
    FallBack Off
}
