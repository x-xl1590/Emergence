#ifndef PERCEPTION_RAIN_PIPE_SURFACE
#define PERCEPTION_RAIN_PIPE_SURFACE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
TEXTURE2D(_AlphaTex); SAMPLER(sampler_AlphaTex);
CBUFFER_START(UnityPerMaterial)
    half4 _Color, _ShadowColor, _MidColor, _HighlightColor, _AccentColor;
    float _AccentStrength, _PatternScale, _SheenSpeed, _PreviewTime;
CBUFFER_END
half4 _RendererColor;
half _EnableExternalAlpha;
struct Attributes
{
    float3 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};
struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float2 local : TEXCOORD1;
    half4 color : COLOR;
    UNITY_VERTEX_OUTPUT_STEREO
};
Varyings PipeVertex(Attributes v)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.local = v.positionOS.xy;
    #ifdef UNITY_INSTANCING_ENABLED
        v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteFlip);
    #endif
    o.positionCS = TransformObjectToHClip(v.positionOS);
    o.uv = v.uv;
    o.color = v.color * _Color * _RendererColor;
    #ifdef UNITY_INSTANCING_ENABLED
        o.color *= unity_SpriteColor;
    #endif
    return o;
}
half4 PipeFragment(Varyings i) : SV_Target
{
    half4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
    #if defined(ETC1_EXTERNAL_ALPHA)
        source.a = lerp(source.a, SAMPLE_TEXTURE2D(_AlphaTex, sampler_AlphaTex, i.uv).r, _EnableExternalAlpha);
    #endif
    // 原画明暗决定映射，不覆盖黑线、管口和原始高光。
    half gray = dot(source.rgb, half3(0.2126,0.7152,0.0722));
    #if !defined(UNITY_COLORSPACE_GAMMA)
        gray = LinearToSRGB(gray);
    #endif
    half3 color = lerp(_ShadowColor.rgb, _MidColor.rgb, saturate(gray / 0.52));
    color = lerp(color, _HighlightColor.rgb, saturate((gray - 0.52) / 0.45));
    #if PIPE_SURFACE_MODE == 1
        // 局部坐标使旧漆斑跟着钢管移动和旋转，保持大块手绘质感。
        float2 p = i.local * _PatternScale;
        half patch = sin(p.x * 1.7 + sin(p.y * 1.3)) * sin(p.y * 2.3 - p.x * 0.8);
        patch = smoothstep(-0.15, 0.62, patch);
        half body = smoothstep(0.20, 0.48, gray) * (1.0 - smoothstep(0.65,0.9,gray));
        color = lerp(color, _AccentColor.rgb * (0.55 + gray), patch * body * _AccentStrength);
    #elif PIPE_SURFACE_MODE == 2
        // 只在原高光上缓慢冷暖变化，不产生霓虹轮廓或额外光源。
        float clock = _PreviewTime >= 0 ? _PreviewTime : _Time.y;
        half wave = 0.5 + 0.5 * sin(i.local.y * 1.3 - i.local.x * 0.7 + clock * _SheenSpeed);
        half reflection = smoothstep(0.40, 0.80, gray) * wave * _AccentStrength;
        color = lerp(color, _AccentColor.rgb, reflection);
    #endif
    return half4(color * i.color.rgb, source.a * i.color.a);
}
#endif
